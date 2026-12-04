using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>The AI LOD pass's timing and reach.</summary>
	public sealed class AiLodPassSettings
	{
		/// <summary>Seconds between passes: finer than the two seconds each brain used to wait between its own looks.</summary>
		public float PassIntervalSeconds = 0.5f;

		/// <summary>The brain grid's cell size, in metres.</summary>
		public float CellSize = 100f;

		/// <summary>
		/// Squared distance within which a player may see an NPC (125 m: where observers stop showing characters). A Far
		/// brain nobody is this close to rests; the pass measures at least this far.
		/// </summary>
		public float ViewDistanceSqr = 125f * 125f;

		/// <summary>
		/// The farthest the pass measures, in metres, whatever a band says. A brain whose bands reach past it and that has
		/// no player within it counts as unmeasured (Active) rather than Dormant: beyond the reach "nobody" was not measured.
		/// </summary>
		public float MaxReach = 1000f;

		/// <summary>
		/// The most brains run at the Active rate at once, process-wide: a soft cap set by the tick budget. Past it the
		/// farthest Active brains run at the Nearby rate instead, so the brains players are closest to keep full rate. 0 or
		/// less turns the cap off. Applied only while player positions are known (the honesty rule).
		/// </summary>
		public int MaxActive = DefaultMaxActive;

		/// <summary>The plan's estimate of the full-rate brains one scene server's tick budget carries.</summary>
		public const int DefaultMaxActive = 5000;
	}

	/// <summary>A brain whose tier the pass changed: the host runs the brain's own transition for it on the main thread.</summary>
	public struct BrainTierChange
	{
		/// <summary>The brain's row entity.</summary>
		public Entity Entity;

		/// <summary>The brain's index.</summary>
		public int Index;

		/// <summary>The tier it left.</summary>
		public BrainTier From;

		/// <summary>The tier it moved to.</summary>
		public BrainTier To;
	}

	/// <summary>
	/// The brain tables: one block table per tier and state kind, all over one block pool, and the reservation the NPCs
	/// module makes for them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Layout.</b> A brain row holds the brain components (<see cref="Base"/>: its reference, position, LOD measurement,
	/// bands, cadence and body, plus its state, timers, budgets, movement intent, targeting mirror and this tick's think)
	/// and two tags: its tier (<see cref="TierActive"/>...) and its state kind (<see cref="BrainStateTags"/>). The tier and
	/// the state are table membership, so a tier pass loops over a tier's tables and a state's system over its kind's
	/// tables, and neither ever sees another's rows.
	/// </para>
	/// <para>
	/// <b>One pool, blocks on demand.</b> Four tiers times twelve kinds is 48 tables. Reserved as fixed tables each would
	/// hold every brain at its worst case; as block tables (<see cref="TableStorage.TryCreateBlockTable"/>) they take
	/// <see cref="BlockBytes"/> blocks from one <see cref="BlockPool"/> only as their rows need them, so the pool is sized
	/// for the brains (<see cref="DefaultCapacity"/>) plus one part-filled block per table, not for the tables.
	/// </para>
	/// </remarks>
	public static class BrainTables
	{
		/// <summary>
		/// The most ticking brains per server process: the 30,000 live spawner occupants slot parking allows
		/// (<c>SlotParkingHost.DefaultLiveCapacity</c>) plus room for brains no spawner owns: pets, mercenaries and the adds
		/// bosses call in.
		/// </summary>
		public const int DefaultCapacity = 40000;

		/// <summary>The block pool's name in the world's tables.</summary>
		public const string PoolName = "npcs.server.brains";

		/// <summary>Bytes per block: about 120 brain rows, so a block is a few cache-friendly columns, not a page per brain.</summary>
		public const int BlockBytes = 32 * 1024;

		/// <summary>Tiers.</summary>
		public const int TierCount = 4;

		/// <summary>Tables: every tier times every state kind.</summary>
		public const int TableCount = TierCount * BrainStateTags.Count;

		/// <summary>The components every brain table holds, without its tier and state tags.</summary>
		public static TableSignature Base =>
			TableSignature.Empty.With<BrainRef>().With<BrainPosition>().With<BrainLod>().With<BrainLodBands>().With<BrainCadence>().With<BrainBody>()
				.With<BrainState>().With<BrainTimers>().With<BrainBudgets>().With<BrainMovement>().With<BrainTargeting>().With<BrainThink>();

		/// <summary>The base components plus the tag of <paramref name="tier"/>.</summary>
		public static TableSignature Of(BrainTier tier)
		{
			switch (tier)
			{
				case BrainTier.Active: return Base.With<TierActive>();
				case BrainTier.Nearby: return Base.With<TierNearby>();
				case BrainTier.Far: return Base.With<TierFar>();
				default: return Base.With<TierDormant>();
			}
		}

		/// <summary>The table of <paramref name="tier"/> and <paramref name="kind"/>.</summary>
		public static TableSignature Of(BrainTier tier, AIStateKind kind) => BrainStateTags.With(Of(tier), kind);

		/// <summary>Blocks the pool needs for <paramref name="capacity"/> brains (<see cref="BlockPool.BlocksFor"/>).</summary>
		public static int BlocksFor(int capacity) =>
			BlockPool.BlocksFor(Of(BrainTier.Active, AIStateKind.Custom), BlockBytes, capacity, TableCount);

		/// <summary>The arena bytes the brain pool takes at <paramref name="capacity"/> brains.</summary>
		public static int BytesFor(int capacity) => BlockPool.BytesFor(BlockBytes, BlocksFor(capacity));

		/// <summary>Brain rows one block holds.</summary>
		public static int RowsPerBlock => BlockPool.RowsPerBlock(Of(BrainTier.Active, AIStateKind.Custom), BlockBytes);

		/// <summary>
		/// Reserves the brain pool in the server world's arena. The tables themselves cost nothing until rows arrive, so
		/// the host makes them when it attaches (<see cref="TryMakeOrFind"/>).
		/// </summary>
		/// <param name="builder">The server install.</param>
		/// <param name="capacity">Brains the pool holds.</param>
		public static void Reserve(ModuleBuilder builder, int capacity = DefaultCapacity)
		{
			builder.ReserveBlockPool(PoolName, BlockBytes, BlocksFor(capacity), SimulationSide.Server);
		}

		/// <summary>
		/// The brain tables of <paramref name="world"/>: found, or made over the brain pool. A world made without the
		/// module's reservation gets a pool sized for <paramref name="capacity"/>: in a new arena when it has no tables yet,
		/// otherwise in its arena's free room.
		/// </summary>
		/// <returns>False when the world's tables have no room for the pool or a table.</returns>
		public static bool TryMakeOrFind(FishMMO.Core.World world, int capacity, out BrainTableSet set)
		{
			set = null;
			TableStorage tables = world.Tables ?? world.CreateTables(BytesFor(capacity), capacity);
			if (!tables.TryGetBlockPool(PoolName, out BlockPool pool) &&
				!tables.TryCreateBlockPool(PoolName, BlockBytes, BlocksFor(capacity), out pool))
			{
				return false;
			}
			Table[] all = new Table[TableCount];
			for (int t = 0; t < TierCount; t++)
			{
				for (int k = 0; k < BrainStateTags.Count; k++)
				{
					TableSignature signature = Of((BrainTier)t, (AIStateKind)k);
					if (!tables.TryGetTable(signature, 0, out Table table) && !tables.TryCreateBlockTable(signature, 0, pool, out table))
					{
						return false;
					}
					all[t * BrainStateTags.Count + k] = table;
				}
			}
			set = new BrainTableSet(tables, pool, all);
			return true;
		}
	}

	/// <summary>
	/// A world's brain tables, by tier and state kind, with the reverse lookups the host and the systems need. Made once
	/// when the host attaches; every lookup after that is an array read.
	/// </summary>
	public sealed class BrainTableSet
	{
		private readonly Table[] all;
		private readonly Table[][] byTier;
		private readonly Table[][] byKind;
		private readonly sbyte[] tierByTableIndex;
		private readonly sbyte[] kindByTableIndex;

		internal BrainTableSet(TableStorage storage, BlockPool pool, Table[] all)
		{
			Storage = storage;
			Pool = pool;
			this.all = all;
			int kinds = BrainStateTags.Count;
			byTier = new Table[BrainTables.TierCount][];
			for (int t = 0; t < byTier.Length; t++)
			{
				byTier[t] = new Table[kinds];
				for (int k = 0; k < kinds; k++)
				{
					byTier[t][k] = all[t * kinds + k];
				}
			}
			byKind = new Table[kinds][];
			for (int k = 0; k < kinds; k++)
			{
				byKind[k] = new Table[BrainTables.TierCount];
				for (int t = 0; t < BrainTables.TierCount; t++)
				{
					byKind[k][t] = all[t * kinds + k];
				}
			}
			int maxIndex = 0;
			for (int i = 0; i < all.Length; i++)
			{
				maxIndex = System.Math.Max(maxIndex, all[i].Index);
			}
			tierByTableIndex = new sbyte[maxIndex + 1];
			kindByTableIndex = new sbyte[maxIndex + 1];
			for (int i = 0; i < tierByTableIndex.Length; i++)
			{
				tierByTableIndex[i] = -1;
				kindByTableIndex[i] = -1;
			}
			for (int i = 0; i < all.Length; i++)
			{
				tierByTableIndex[all[i].Index] = (sbyte)(i / kinds);
				kindByTableIndex[all[i].Index] = (sbyte)(i % kinds);
			}
		}

		/// <summary>The storage the tables are in.</summary>
		public TableStorage Storage { get; }

		/// <summary>The pool their blocks come from.</summary>
		public BlockPool Pool { get; }

		/// <summary>Every brain table, tier-major.</summary>
		public Table[] All => all;

		/// <summary>The table of <paramref name="tier"/> and <paramref name="kind"/>.</summary>
		public Table TableFor(BrainTier tier, AIStateKind kind) => all[(int)tier * BrainStateTags.Count + (int)kind];

		/// <summary>The tables of one tier, one per state kind.</summary>
		public Table[] TierTables(BrainTier tier) => byTier[(int)tier];

		/// <summary>The tables of one state kind, one per tier.</summary>
		public Table[] KindTables(AIStateKind kind) => byKind[(int)kind];

		/// <summary>The tier a brain table stands for, or -1 for any other table.</summary>
		public int TierOf(Table table)
		{
			int index = table != null ? table.Index : -1;
			return (uint)index < (uint)tierByTableIndex.Length ? tierByTableIndex[index] : -1;
		}

		/// <summary>The state kind a brain table stands for, or -1 for any other table.</summary>
		public int KindOf(Table table)
		{
			int index = table != null ? table.Index : -1;
			return (uint)index < (uint)kindByTableIndex.Length ? kindByTableIndex[index] : -1;
		}

		/// <summary>Rows in the tables of <paramref name="tier"/>.</summary>
		public int CountIn(BrainTier tier)
		{
			Table[] tables = byTier[(int)tier];
			int count = 0;
			for (int i = 0; i < tables.Length; i++)
			{
				count += tables[i].Count;
			}
			return count;
		}

		/// <summary>Rows in every brain table.</summary>
		public int Count
		{
			get
			{
				int count = 0;
				for (int i = 0; i < all.Length; i++)
				{
					count += all[i].Count;
				}
				return count;
			}
		}
	}

	/// <summary>
	/// Everything the AI LOD pass shares between the brain host (which feeds positions and carries out tier changes) and
	/// <see cref="AiLodSystem"/> (which measures and decides). A world resource.
	/// </summary>
	public sealed class AiLodState
	{
		/// <summary>The pass's timing and reach.</summary>
		public readonly AiLodPassSettings Settings;

		/// <summary>The brain tables, by tier and state kind.</summary>
		public readonly BrainTableSet Tables;

		/// <summary>The players, shared with slot parking.</summary>
		public readonly ViewerFeed Feed;

		/// <summary>Ticking brains on the ground plane, by brain index, layered by partition.</summary>
		public readonly SpatialGrid Brains;

		/// <summary>Per brain index, the squared distance to the nearest player found this pass.</summary>
		internal readonly float[] NearestByIndex;

		/// <summary>Per brain index, where it stood this pass (the grid holds only the ground plane).</summary>
		internal readonly BrainPosition[] PositionByIndex;

		/// <summary>Scratch for grid hits.</summary>
		internal readonly List<int> Hits = new List<int>();

		/// <summary>Brains whose tier changed, appended by each pass and drained (and cleared) by the host.</summary>
		public readonly List<BrainTierChange> Changes = new List<BrainTierChange>();

		/// <summary>Set by the host when it has refreshed the feed and the positions; cleared by the pass.</summary>
		public bool PassDue;

		/// <summary>Passes run.</summary>
		public long Passes;

		/// <summary>Per brain index, the tier this pass resolved before the Active cap.</summary>
		internal readonly BrainTier[] ResolvedByIndex;

		/// <summary>Scratch: the squared distances of this pass's Active brains, for the cap's cut-off.</summary>
		internal readonly float[] ActiveDistances;

		/// <summary>Active brains the last pass ran at the Nearby rate because of <see cref="AiLodPassSettings.MaxActive"/>.</summary>
		public int CappedLastPass;

		/// <summary>Active brains run at the Nearby rate because of the cap, over every pass.</summary>
		public long CappedTotal;

		/// <summary>Makes the state over the brain tables for brain indices below <paramref name="capacity"/>.</summary>
		/// <param name="settings">Timing and reach; the defaults when null.</param>
		/// <param name="tables">The brain tables.</param>
		/// <param name="feed">The players.</param>
		/// <param name="capacity">One more than the largest brain index.</param>
		public AiLodState(AiLodPassSettings settings, BrainTableSet tables, ViewerFeed feed, int capacity)
		{
			Settings = settings ?? new AiLodPassSettings();
			Tables = tables;
			Feed = feed;
			Brains = new SpatialGrid(Settings.CellSize, capacity);
			NearestByIndex = new float[capacity];
			PositionByIndex = new BrainPosition[capacity];
			ResolvedByIndex = new BrainTier[capacity];
			ActiveDistances = new float[capacity];
		}

		/// <summary>The tier a brain table stands for, or -1 for any other table.</summary>
		public int TierOf(Table table) => Tables != null ? Tables.TierOf(table) : -1;

		/// <summary>Takes a brain index that stopped ticking out of the grid.</summary>
		/// <param name="index">The brain index.</param>
		public void Forget(int index) => Brains.Remove(index);
	}
}
