using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using FishMMO.Core;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Keeps spawner occupants nobody is near out of the world: parked as Core data, spawned when a player comes within
	/// the wake distance, parked again when nobody has been within the park distance for a while and they stand idle.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every occupant of a parking spawner is a slot: one Core entity in one of four tables (parked or live, moving or
	/// static). <see cref="SlotProximitySystem"/> decides from the player positions who wakes and who parks; this host is
	/// the engine side. Once per pass it hands the system the players (from the lag-compensation recording, which records
	/// every player every tick) and the live occupants' positions, and every frame it carries out the system's decisions
	/// under a budget: waking spawns the pooled view through its spawner, parking returns it to the pool.
	/// </para>
	/// <para>
	/// Fixed memory: the tables and grids are sized once from the slot, live and viewer capacities. A slot or a wake past
	/// a capacity is refused and counted; the occupant then stays as it was (spawned, or parked).
	/// </para>
	/// <para>
	/// <b>The live cap is one number for the process.</b> Moving and static occupants have a table each, and each table is
	/// sized for the whole cap, but live occupants of both together stay under it. Instances (dungeons) set their whole
	/// population aside when placement admits them (<see cref="SceneCapacityLedger"/>): an instance's occupants wake within
	/// that reservation whatever else is live, and the open world shares the rest. A new occupant with a player near but no
	/// live room is placed parked instead of spawned, so it wakes from the queue, nearest first, once room comes back.
	/// </para>
	/// </remarks>
	public sealed class SlotParkingHost : ISlotParking
	{
		/// <summary>The most slots (parked and live together) per server process.</summary>
		public const int DefaultSlotCapacity = 200000;

		/// <summary>The most live occupants per server process.</summary>
		public const int DefaultLiveCapacity = 30000;

		/// <summary>The most players a pass looks at.</summary>
		public const int DefaultViewerCapacity = 8192;

		private static readonly Dictionary<CoreManager, SlotParkingHost> hosts = new Dictionary<CoreManager, SlotParkingHost>();

		/// <summary>The running parking host for <paramref name="networkManager"/>'s server, if parking started.</summary>
		/// <param name="networkManager">The server.</param>
		/// <param name="host">The host, or null.</param>
		/// <returns>True when parking runs there.</returns>
		public static bool TryGet(CoreManager networkManager, out SlotParkingHost host)
		{
			host = null;
			return networkManager != null && hosts.TryGetValue(NetworkLanes.Primary(networkManager), out host) && host.Enabled;
		}

		private readonly CoreManager networkManager;
		private int liveCapacity = DefaultLiveCapacity;
		private SceneCapacityLedger capacity = SceneCapacityLedger.Process;

		// Live occupants counted against an instance's reservation, per slot and in total, so the open world's share is the
		// live count less these.
		private bool[] slotLiveReserved;
		private int[] reservedLiveByPartition = new int[8];
		private int reservedLiveInUse;
		private FishMMO.Core.World world;
		private TableStorage tables;
		private Table parkedMoving, parkedStatic, liveMoving, liveStatic;

		private readonly List<SpawnerRuntime> runtimes = new List<SpawnerRuntime>();
		private readonly Stack<int> freeRuntimeIds = new Stack<int>();

		// Scene instances are numbered by the server's shared viewer feed, so the AI LOD pass reads the same partitions.
		private ViewerFeedHost viewers;

		private ISpawnable[] viewBySlot;
		private bool[] slotUsed;
		/// <summary>Each spawner's slots, so one that stops frees its own without a look at every other's.</summary>
		private SlotOwners slotOwners;
		private int[] freeSlots;
		private int freeSlotCount;
		private readonly Dictionary<long, int> slotByView = new Dictionary<long, int>();

		// Summary bookkeeping: values at the last summary, and this host's own main-thread time since.
		private float summaryElapsed;
		private long lastPlacedForCap;
		private long lastPlaced, lastWakes, lastParks, lastBusy, lastWakesRefused, lastSlotsRefused;
		private int lastParked = -1, lastLive = -1;
		private long hostTicks, hostWorstTicks;
		private long slowestWakeTicks, slowestParkTicks;
		private int hostFrames;
		private readonly StringBuilder summary = new StringBuilder(512);
		private int[] parkedPerPartition = new int[8];
		private int[] livePerPartition = new int[8];
		private float sinceLastPass;
		private long drainedPass = -1;
		private int wakeCursor;
		private int parkCursor;

		/// <summary>Makes the host for <paramref name="networkManager"/>'s server; call <see cref="Start"/> before use.</summary>
		/// <param name="networkManager">The server whose Core world holds the slots.</param>
		public SlotParkingHost(CoreManager networkManager)
		{
			this.networkManager = networkManager;
		}

		/// <summary>True once the tables are made and parking runs.</summary>
		public bool Enabled { get; private set; }

		/// <summary>The state shared with <see cref="SlotProximitySystem"/>, or null before <see cref="Start"/>.</summary>
		public SlotParkingState State { get; private set; }

		/// <summary>The most occupants spawned per frame from the wake queue, nearest first.</summary>
		public int WakesPerFrame = 16;

		/// <summary>
		/// Main-thread time spent waking per frame, in milliseconds. A pooled spawn costs about a millisecond (brain, agent,
		/// attributes), so arriving among dozens of sleepers is spread over a few short frames instead of one long one. At
		/// least one wake runs every frame, so the queue always moves.
		/// </summary>
		public float WakeBudgetMilliseconds = 2f;

		/// <summary>The most occupants returned to the pool per frame from the park queue.</summary>
		public int ParksPerFrame = 16;

		/// <summary>
		/// Main-thread time spent parking per frame, in milliseconds. A despawn costs about as much as a spawn (observers told,
		/// brain reset, back to the pool), and parks come in crowds: everything a group of players walked away from reaches its
		/// park delay together. At least one park runs every frame, so the queue always moves.
		/// </summary>
		public float ParkBudgetMilliseconds = 1f;

		/// <summary>Seconds between summary lines in the server log (only written when something changed).</summary>
		public float SummaryIntervalSeconds = 60f;

		/// <summary>
		/// One log line per wake and park, with the occupant, its spawner and where. Off by default: a busy scene wakes and
		/// parks hundreds an hour, and the summary line carries the totals.
		/// </summary>
		public bool LogEachEvent;

		/// <summary>Occupants placed parked to begin with (a population or a respawn with nobody near).</summary>
		public long Placed { get; private set; }

		/// <summary>Slots woken so far.</summary>
		public long Wakes { get; private set; }

		/// <summary>Slots parked so far (not counting the ones placed parked to begin with).</summary>
		public long Parks { get; private set; }

		/// <summary>Park requests refused because the occupant was busy (fighting, casting, charmed, a companion).</summary>
		public long ParksRefusedBusy { get; private set; }

		/// <summary>Wakes refused because the live capacity was reached or the spawn failed.</summary>
		public long WakesRefused { get; private set; }

		/// <summary>New slots refused because every slot was in use.</summary>
		public long SlotsRefused { get; private set; }

		/// <summary>Occupants parked as data now.</summary>
		public int ParkedCount => Enabled ? parkedMoving.Count + parkedStatic.Count : 0;

		/// <summary>Occupants in the world now.</summary>
		public int LiveCount => Enabled ? liveMoving.Count + liveStatic.Count : 0;

		/// <summary>The most live occupants at once, moving and static together.</summary>
		public int LiveCapacity => liveCapacity;

		/// <summary>Live occupants counted against an instance's reservation.</summary>
		public int ReservedLiveInUse => reservedLiveInUse;

		/// <summary>New occupants placed parked although a player was near, because the live cap was reached.</summary>
		public long PlacedParkedForCap { get; private set; }

		/// <summary>
		/// The ledger the instance reservations are read from; <see cref="SceneCapacityLedger.Process"/> unless a test gives
		/// its own. Set before <see cref="Start"/>.
		/// </summary>
		public SceneCapacityLedger Capacity
		{
			get => capacity;
			set => capacity = value ?? SceneCapacityLedger.Process;
		}

		/// <summary>The four slot tables (parked moving, parked static, live moving, live static).</summary>
		/// <returns>Their signatures, in that order.</returns>
		public static TableSignature[] TableSignatures()
		{
			TableSignature parked = TableSignature.Empty.With<SpawnSlot>().With<SlotPosition>();
			TableSignature live = parked.With<LiveSlot>();
			return new[] { parked, parked.With<StaticSlot>(), live, live.With<StaticSlot>() };
		}

		/// <summary>
		/// Reserves the slot tables at the default capacities in the server world's arena, so they and every other server
		/// table user (the AI LOD tiers) fit the one arena the install sizes. Called by the NPCs module's server half.
		/// </summary>
		/// <param name="builder">The server install.</param>
		public static void ReserveTables(ModuleBuilder builder)
		{
			TableSignature[] signatures = TableSignatures();
			builder.ReserveTable(signatures[0], DefaultSlotCapacity, SimulationSide.Server);
			builder.ReserveTable(signatures[1], DefaultSlotCapacity, SimulationSide.Server);
			builder.ReserveTable(signatures[2], DefaultLiveCapacity, SimulationSide.Server);
			builder.ReserveTable(signatures[3], DefaultLiveCapacity, SimulationSide.Server);
		}

		/// <summary>
		/// Finds the slot tables in the server's Core world (the NPCs module reserved them; a world made without that
		/// reservation gets tables sized for slots alone), makes the grids and state, and puts
		/// <see cref="SlotProximitySystem"/> on the server's Core schedule.
		/// </summary>
		/// <param name="slotCapacity">The most slots at once.</param>
		/// <param name="liveCapacity">The most live occupants at once.</param>
		/// <param name="viewerCapacity">The most players a pass looks at.</param>
		/// <param name="settings">The distances and timings; the defaults when null.</param>
		/// <returns>True when parking runs.</returns>
		public bool Start(int slotCapacity = DefaultSlotCapacity, int liveCapacity = DefaultLiveCapacity, int viewerCapacity = DefaultViewerCapacity, SlotParkingSettings settings = null)
		{
			if (Enabled || networkManager == null)
			{
				return Enabled;
			}
			// Before the network server starts there is no Core world yet; the spawner host asks again every tick.
			if (!CoreWorldHost.TryGetOrStart(networkManager, SimulationSide.Server, out CoreWorldHost core))
			{
				return false;
			}
			world = core.World;

			TableSignature[] signatures = TableSignatures();
			TableSignature parked = signatures[0];
			TableSignature parkedStill = signatures[1];
			TableSignature live = signatures[2];
			TableSignature liveStill = signatures[3];

			if (world.Tables == null)
			{
				int bytes = TableStorage.BytesFor(parked, slotCapacity) + TableStorage.BytesFor(parkedStill, slotCapacity) +
					TableStorage.BytesFor(live, liveCapacity) + TableStorage.BytesFor(liveStill, liveCapacity);
				world.CreateTables(bytes, slotCapacity);
			}
			tables = world.Tables;
			if (!MakeOrFind(parked, slotCapacity, out parkedMoving) || !MakeOrFind(parkedStill, slotCapacity, out parkedStatic) ||
				!MakeOrFind(live, liveCapacity, out liveMoving) || !MakeOrFind(liveStill, liveCapacity, out liveStatic))
			{
				Log.Warning("SlotParkingHost", "The Core world's tables have no room for spawn slots; spawners place every occupant in the world.");
				return false;
			}

			viewers = ViewerFeedHost.GetOrCreate(networkManager, world);
			State = new SlotParkingState(settings ?? new SlotParkingSettings(), tables, slotCapacity, viewerCapacity, viewers.Feed);
			world.SetResource(State);
			core.Scheduler.GetOrAdd<SlotProximitySystem>();

			this.liveCapacity = liveCapacity;
			viewBySlot = new ISpawnable[slotCapacity];
			slotUsed = new bool[slotCapacity];
			slotOwners = new SlotOwners(slotCapacity);
			slotLiveReserved = new bool[slotCapacity];
			reservedLiveInUse = 0;
			freeSlots = new int[slotCapacity];
			for (int i = 0; i < slotCapacity; i++)
			{
				freeSlots[i] = slotCapacity - 1 - i;
			}
			freeSlotCount = slotCapacity;
			Enabled = true;
			hosts[networkManager] = this;
			SlotParkingSettings rules = State.Settings;
			Log.Info("SlotParkingHost",
				$"Slot parking on: {slotCapacity} slots, {liveCapacity} live; NPCs wake at {rules.WakeDistance:F0} m and park beyond {rules.ParkDistance:F0} m, " +
				$"static objects at {rules.StaticWakeDistance:F0} m / {rules.StaticParkDistance:F0} m, after {rules.ParkDelaySeconds:F0} s with nobody near.");
			return true;
		}

		/// <summary>Ends every slot and stops parking; occupants already in the world stay there.</summary>
		public void Stop()
		{
			if (!Enabled)
			{
				return;
			}
			for (int slot = 0; slot < slotUsed.Length; slot++)
			{
				if (slotUsed[slot])
				{
					FreeSlot(slot);
				}
			}
			slotByView.Clear();
			for (int i = 0; i < runtimes.Count; i++)
			{
				if (runtimes[i] != null)
				{
					viewers.Release(runtimes[i].Scene);
					runtimes[i].Parking = null;
					runtimes[i].ParkingId = -1;
				}
			}
			runtimes.Clear();
			freeRuntimeIds.Clear();
			Enabled = false;
			if (hosts.TryGetValue(networkManager, out SlotParkingHost current) && ReferenceEquals(current, this))
			{
				hosts.Remove(networkManager);
			}
		}

		private bool MakeOrFind(TableSignature signature, int capacity, out Table table) =>
			tables.TryGetTable(signature, 0, out table) || tables.TryCreateTable(signature, 0, capacity, out table);

		/// <summary>Takes <paramref name="runtime"/> into parking: it gets an id and its scene a partition.</summary>
		/// <param name="runtime">A spawner just made.</param>
		public void Register(SpawnerRuntime runtime)
		{
			if (!Enabled || runtime == null || runtime.ParkingId >= 0)
			{
				return;
			}
			int id;
			if (freeRuntimeIds.Count > 0)
			{
				id = freeRuntimeIds.Pop();
				runtimes[id] = runtime;
			}
			else
			{
				id = runtimes.Count;
				runtimes.Add(runtime);
			}
			runtime.ParkingId = id;
			runtime.Parking = this;
			viewers.Acquire(runtime.Scene);
		}

		/// <inheritdoc />
		public bool Applies(SpawnerRuntime runtime) =>
			Enabled && runtime != null && runtime.ParkingId >= 0 && runtime.Definition.Parking == SpawnerParkingPolicy.Default;

		/// <inheritdoc />
		public bool TryParkNew(SpawnerRuntime runtime, bool isStatic, Vector3 position, out int slotId)
		{
			slotId = -1;
			if (!Applies(runtime))
			{
				return false;
			}
			float wake = isStatic ? State.Settings.StaticWakeDistance : State.Settings.WakeDistance;
			/* A player within the wake distance means it goes straight into the world. With nothing recording on this process
			 * no player exists anywhere on it, so parking is right; that is the empty server loading its scenes. */
			bool parkForCap = false;
			if (LagCompensationRegistry.TryAnyPlayerWithin(runtime.Scene, position, wake, out bool playerNear) && playerNear)
			{
				// Near a player it belongs in the world, unless the live cap is reached: then it waits parked, and the wake
				// queue brings it in nearest first when there is room.
				if (HasLiveRoom(runtime, PartitionOf(runtime.Scene), out _))
				{
					return false;
				}
				parkForCap = true;
			}
			slotId = AllocateSlot(runtime, isStatic, position, parked: true);
			if (slotId < 0)
			{
				return false;
			}
			Placed++;
			if (parkForCap)
			{
				PlacedParkedForCap++;
			}
			return true;
		}

		/// <inheritdoc />
		public void OnLiveSpawned(SpawnerRuntime runtime, ISpawnable view, bool isStatic, Vector3 position)
		{
			if (!Applies(runtime) || view == null || slotByView.ContainsKey(view.ID))
			{
				return;
			}
			int slot = AllocateSlot(runtime, isStatic, position, parked: false);
			if (slot >= 0)
			{
				viewBySlot[slot] = view;
				slotByView[view.ID] = slot;
			}
		}

		/// <inheritdoc />
		public void OnViewGone(SpawnerRuntime runtime, ISpawnable view)
		{
			if (!Enabled || view == null || !slotByView.TryGetValue(view.ID, out int slot))
			{
				return;
			}
			slotByView.Remove(view.ID);
			FreeSlot(slot);
		}

		/// <inheritdoc />
		public void ForgetRuntime(SpawnerRuntime runtime)
		{
			if (!Enabled || runtime == null || runtime.ParkingId < 0)
			{
				return;
			}
			int id = runtime.ParkingId;
			for (int slot = slotOwners.First(id); slot >= 0; slot = slotOwners.First(id))
			{
				ISpawnable view = viewBySlot[slot];
				if (view != null)
				{
					slotByView.Remove(view.ID);
				}
				FreeSlot(slot);
			}
			viewers.Release(runtime.Scene);
			runtimes[id] = null;
			freeRuntimeIds.Push(id);
			runtime.ParkingId = -1;
			runtime.Parking = null;
		}

		/// <summary>
		/// Every frame: hands the system a fresh pass when one is due, and carries out the last pass's wakes and parks
		/// under the per-frame budgets.
		/// </summary>
		/// <param name="deltaTime">Seconds since the previous call.</param>
		public void Tick(float deltaTime)
		{
			if (!Enabled)
			{
				return;
			}
			long started = Stopwatch.GetTimestamp();
			sinceLastPass += deltaTime;
			if (!State.PassDue && sinceLastPass >= State.Settings.PassIntervalSeconds)
			{
				FeedPass();
			}
			Drain();
			long spent = Stopwatch.GetTimestamp() - started;
			hostTicks += spent;
			hostFrames++;
			if (spent > hostWorstTicks)
			{
				hostWorstTicks = spent;
			}

			summaryElapsed += deltaTime;
			if (summaryElapsed >= SummaryIntervalSeconds)
			{
				LogSummary();
			}
		}

		/// <summary>
		/// Writes one summary line when anything changed since the last one: totals, per-scene counts, what happened in the
		/// interval, and this host's own main-thread time.
		/// </summary>
		private void LogSummary()
		{
			int parkedNow = ParkedCount, liveNow = LiveCount;
			bool changed = parkedNow != lastParked || liveNow != lastLive || Placed != lastPlaced || Wakes != lastWakes ||
				Parks != lastParks || ParksRefusedBusy != lastBusy || WakesRefused != lastWakesRefused || SlotsRefused != lastSlotsRefused;
			if (changed)
			{
				double msPerTick = 1000.0 / Stopwatch.Frequency;
				summary.Clear();
				summary.Append("Slot parking: parked ").Append(parkedNow).Append(", live ").Append(liveNow)
					.Append('/').Append(liveCapacity);
				int setAside = capacity.ReservedLiveTotal;
				if (setAside > 0)
				{
					summary.Append(" (instances ").Append(reservedLiveInUse).Append(" of ").Append(setAside).Append(" set aside)");
				}
				summary
					.Append(" | last ").Append(summaryElapsed.ToString("F0")).Append(" s: placed ").Append(Placed - lastPlaced)
					.Append(", woke ").Append(Wakes - lastWakes).Append(", parked ").Append(Parks - lastParks)
					.Append(", busy ").Append(ParksRefusedBusy - lastBusy)
					.Append(", wake refused ").Append(WakesRefused - lastWakesRefused)
					.Append(", slot refused ").Append(SlotsRefused - lastSlotsRefused)
					.Append(", parked at the live cap ").Append(PlacedParkedForCap - lastPlacedForCap)
					.Append(" | queues wake ").Append(State.WakeQueue.Count).Append(" park ").Append(State.ParkQueue.Count)
					.Append(" | host ").Append((hostFrames > 0 ? hostTicks * msPerTick / hostFrames : 0.0).ToString("F3"))
					.Append(" ms/frame avg, ").Append((hostWorstTicks * msPerTick).ToString("F2")).Append(" ms worst")
					.Append(", slowest wake ").Append((slowestWakeTicks * msPerTick).ToString("F2"))
					.Append(" ms, park ").Append((slowestParkTicks * msPerTick).ToString("F2")).Append(" ms");
				AppendPerScene();
				Log.Info("SlotParkingHost", summary.ToString());
			}
			lastParked = parkedNow;
			lastLive = liveNow;
			lastPlaced = Placed;
			lastWakes = Wakes;
			lastParks = Parks;
			lastBusy = ParksRefusedBusy;
			lastWakesRefused = WakesRefused;
			lastSlotsRefused = SlotsRefused;
			lastPlacedForCap = PlacedParkedForCap;
			hostTicks = 0;
			hostWorstTicks = 0;
			slowestWakeTicks = 0;
			slowestParkTicks = 0;
			hostFrames = 0;
			summaryElapsed = 0f;
		}

		private void AppendPerScene()
		{
			int partitions = viewers.PartitionCount;
			if (parkedPerPartition.Length < partitions)
			{
				parkedPerPartition = new int[partitions];
				livePerPartition = new int[partitions];
			}
			System.Array.Clear(parkedPerPartition, 0, partitions);
			System.Array.Clear(livePerPartition, 0, partitions);
			CountPerPartition(parkedMoving, parkedPerPartition);
			CountPerPartition(parkedStatic, parkedPerPartition);
			CountPerPartition(liveMoving, livePerPartition);
			CountPerPartition(liveStatic, livePerPartition);
			for (int p = 0; p < partitions; p++)
			{
				if (viewers.UsersOf(p) <= 0)
				{
					continue;
				}
				Scene scene = viewers.SceneOf(p);
				summary.Append(" | ").Append(scene.IsValid() ? scene.name : "?").Append(" #").Append(p)
					.Append(": parked ").Append(parkedPerPartition[p]).Append(", live ").Append(livePerPartition[p]);
			}
		}

		private static void CountPerPartition(Table table, int[] counts)
		{
			System.Span<SpawnSlot> slots = table.Column<SpawnSlot>();
			for (int i = 0; i < slots.Length; i++)
			{
				int partition = slots[i].Partition;
				if (partition >= 0 && partition < counts.Length)
				{
					counts[partition]++;
				}
			}
		}

		private void LogEvent(string verb, ISpawnable view, SpawnerRuntime runtime, Vector3 position, string why)
		{
			string name = view is Component component && component != null ? component.gameObject.name : "?";
			Log.Debug("SlotParkingHost",
				$"{verb} {name} (spawner '{runtime.Definition.Name}', {runtime.Scene.name}) at ({position.x:F0}, {position.y:F0}, {position.z:F0}): {why}");
		}

		/// <summary>
		/// Starts a pass on the next tick instead of at the end of the interval: a player just arrived (a login, a portal, a
		/// teleport), and the NPCs around them should start waking now rather than up to a pass later.
		/// </summary>
		public void RequestPassSoon()
		{
			if (Enabled && State != null)
			{
				sinceLastPass = State.Settings.PassIntervalSeconds;
			}
		}

		private void FeedPass()
		{
			// Shared with the AI LOD pass: refilled here unless it already was this tick.
			viewers.RefreshIfStale();

			RefreshLivePositions(liveMoving);
			RefreshLivePositions(liveStatic);

			State.PassSeconds = sinceLastPass;
			sinceLastPass = 0f;
			State.PassDue = true;
		}

		private void RefreshLivePositions(Table table)
		{
			System.Span<SpawnSlot> slots = table.Column<SpawnSlot>();
			System.Span<SlotPosition> positions = table.Column<SlotPosition>();
			for (int i = 0; i < slots.Length; i++)
			{
				if (viewBySlot[slots[i].Id] is Component component && component != null)
				{
					Vector3 p = component.transform.position;
					positions[i] = new SlotPosition { X = p.x, Y = p.y, Z = p.z };
				}
			}
		}

		/// <summary>On a frame between updates: more of the last pass's wakes and parks, within the frame's budgets.</summary>
		public void DrainBetweenPasses()
		{
			if (!Enabled || (State.Passes == drainedPass && wakeCursor >= State.WakeQueue.Count && parkCursor >= State.ParkQueue.Count))
			{
				return;
			}
			long started = Stopwatch.GetTimestamp();
			Drain();
			long spent = Stopwatch.GetTimestamp() - started;
			hostTicks += spent;
			hostFrames++;
			if (spent > hostWorstTicks)
			{
				hostWorstTicks = spent;
			}
		}

		private void Drain()
		{
			if (State.Passes != drainedPass)
			{
				drainedPass = State.Passes;
				wakeCursor = 0;
				parkCursor = 0;
			}
			List<WakeRequest> wakes = State.WakeQueue;
			long now = Stopwatch.GetTimestamp();
			FrameBudget wakeBudget = new FrameBudget(WakesPerFrame, FrameBudget.TicksFor(WakeBudgetMilliseconds), now);
			while (wakeCursor < wakes.Count && wakeBudget.MayStart(now))
			{
				WakeRequest request = wakes[wakeCursor++];
				bool woke = TryWake(request.Entity, request.DistanceSquared);
				long end = Stopwatch.GetTimestamp();
				if (woke)
				{
					wakeBudget.Spent();
					if (end - now > slowestWakeTicks)
					{
						slowestWakeTicks = end - now;
					}
				}
				now = end;
			}
			List<Entity> parks = State.ParkQueue;
			FrameBudget parkBudget = new FrameBudget(ParksPerFrame, FrameBudget.TicksFor(ParkBudgetMilliseconds), now);
			while (parkCursor < parks.Count && parkBudget.MayStart(now))
			{
				bool parked = TryPark(parks[parkCursor++]);
				long end = Stopwatch.GetTimestamp();
				if (parked)
				{
					parkBudget.Spent();
					if (end - now > slowestParkTicks)
					{
						slowestParkTicks = end - now;
					}
				}
				now = end;
			}
		}

		private bool TryWake(Entity entity, float nearestSquared)
		{
			if (!tables.TryGetLocation(entity, out Table table, out int row) || (table != parkedMoving && table != parkedStatic))
			{
				return false;
			}
			SpawnSlot slot = table.Column<SpawnSlot>()[row];
			if (State.SlotEntities[slot.Id] != entity)
			{
				return false;
			}
			bool isStatic = table == parkedStatic;
			Table target = isStatic ? liveStatic : liveMoving;
			SpawnerRuntime runtime = RuntimeOf(slot.Spawner);
			if (runtime == null || target.Count >= target.Capacity || !HasLiveRoom(runtime, slot.Partition, out bool reserved))
			{
				// The live cap: nearest first means the farthest stay parked.
				WakesRefused++;
				return false;
			}
			if (!runtime.WakeParked(slot.Id, out ISpawnable view))
			{
				WakesRefused++;
				return false;
			}
			(isStatic ? State.ParkedStatic : State.ParkedMoving).Remove(slot.Id);
			tables.Move(entity, target);
			viewBySlot[slot.Id] = view;
			slotByView[view.ID] = slot.Id;
			CountLive(slot.Id, slot.Partition, reserved);
			Wakes++;
			if (LogEachEvent)
			{
				SlotPosition at = tables.Get<SlotPosition>(entity);
				LogEvent("Woke", view, runtime, new Vector3(at.X, at.Y, at.Z), $"a player {Mathf.Sqrt(nearestSquared):F0} m away");
			}
			return true;
		}

		private bool TryPark(Entity entity)
		{
			if (!tables.TryGetLocation(entity, out Table table, out int row) || (table != liveMoving && table != liveStatic))
			{
				return false;
			}
			SpawnSlot slot = table.Column<SpawnSlot>()[row];
			if (State.SlotEntities[slot.Id] != entity)
			{
				return false;
			}
			ISpawnable view = viewBySlot[slot.Id];
			SpawnerRuntime runtime = RuntimeOf(slot.Spawner);
			if (view == null || runtime == null || !IsIdle(view, runtime))
			{
				// Busy: look again only after another full delay with nobody near.
				table.Column<LiveSlot>()[row].FarSeconds = 0f;
				ParksRefusedBusy++;
				return false;
			}
			float farSeconds = table.Column<LiveSlot>()[row].FarSeconds;
			if (!runtime.ParkLive(view, slot.Id, out Vector3 position))
			{
				return false;
			}
			if (LogEachEvent)
			{
				LogEvent("Parked", view, runtime, position, $"no player within {(table == liveStatic ? State.Settings.StaticParkDistance : State.Settings.ParkDistance):F0} m for {farSeconds:F0} s");
			}
			slotByView.Remove(view.ID);
			viewBySlot[slot.Id] = null;
			UncountLive(slot.Id, slot.Partition);
			bool isStatic = table == liveStatic;
			tables.Move(entity, isStatic ? parkedStatic : parkedMoving);
			tables.Get<SlotPosition>(entity) = new SlotPosition { X = position.x, Y = position.y, Z = position.z };
			(isStatic ? State.ParkedStatic : State.ParkedMoving).Set(slot.Id, position.x, position.z, slot.Partition);
			Parks++;
			return true;
		}

		/// <summary>
		/// Whether an occupant may leave the world: alive, its spawner's, nobody's companion, out of combat, not casting, and
		/// its brain chasing nothing.
		/// </summary>
		internal static bool IsIdle(ISpawnable view, SpawnerRuntime runtime)
		{
			if (!(view is Component component) || component == null || !ReferenceEquals(view.Spawner, runtime))
			{
				return false;
			}
			if (!(view is NPC npc))
			{
				return true;
			}
			if (npc.IsFlagged(CharacterFlags.IsDead) || npc.CompanionOwner != null)
			{
				return false;
			}
			if (npc.TryGet(out ICharacterDamageController damage) && damage.IsInCombat)
			{
				return false;
			}
			if (npc.TryGet(out IAbilityController abilities) && abilities.IsActivating)
			{
				return false;
			}
			AIController brain = npc.GetComponent<AIController>();
			// One on a raid's errand (a captive, a fugitive) is never idle (AIController.Raid).
			return brain == null ||
				(brain.Target == null && brain.RaidOrder == RaidOrder.None && !brain.IsCharmed && brain.OwningPet == null && !brain.IsClimbingLink &&
				 (brain.AggressionState == null || !brain.AggressionState.HasAggression));
		}

		private int AllocateSlot(SpawnerRuntime runtime, bool isStatic, Vector3 position, bool parked)
		{
			// Tables never change mid-phase; a spawn made inside a Core tick simply stays as it was (in the world).
			if (freeSlotCount == 0 || world.IsTicking)
			{
				SlotsRefused++;
				return -1;
			}
			Table table = parked ? (isStatic ? parkedStatic : parkedMoving) : (isStatic ? liveStatic : liveMoving);
			if (table.Count >= table.Capacity)
			{
				SlotsRefused++;
				return -1;
			}
			int partition = PartitionOf(runtime.Scene);
			int slot = freeSlots[--freeSlotCount];
			Entity entity = world.Create();
			if (!tables.Insert(entity, table))
			{
				world.Destroy(entity);
				freeSlots[freeSlotCount++] = slot;
				SlotsRefused++;
				return -1;
			}
			tables.Get<SpawnSlot>(entity) = new SpawnSlot { Id = slot, Spawner = runtime.ParkingId, Partition = partition };
			tables.Get<SlotPosition>(entity) = new SlotPosition { X = position.x, Y = position.y, Z = position.z };
			State.SlotEntities[slot] = entity;
			slotUsed[slot] = true;
			slotOwners.Add(runtime.ParkingId, slot);
			if (parked)
			{
				(isStatic ? State.ParkedStatic : State.ParkedMoving).Set(slot, position.x, position.z, partition);
			}
			else
			{
				// Already in the world: counted whether or not it fits, since refusing it now would only leave it untracked.
				CountLive(slot, partition, capacity.ReservedLiveFor(runtime.Scene.handle) > 0);
			}
			return slot;
		}

		private void FreeSlot(int slot)
		{
			if (!slotUsed[slot])
			{
				return;
			}
			slotUsed[slot] = false;
			slotOwners.Remove(slot);
			Entity freed = State.SlotEntities[slot];
			if (tables.TryGetLocation(freed, out Table freedTable, out int freedRow) && (freedTable == liveMoving || freedTable == liveStatic))
			{
				UncountLive(slot, freedTable.Column<SpawnSlot>()[freedRow].Partition);
			}
			State.ParkedMoving.Remove(slot);
			State.ParkedStatic.Remove(slot);
			viewBySlot[slot] = null;
			Entity entity = State.SlotEntities[slot];
			State.SlotEntities[slot] = Entity.Null;
			// A death resolved inside the Core tick (corpse expiry) cannot change tables mid-phase: defer it.
			if (world.IsTicking)
			{
				world.Commands.Destroy(entity);
			}
			else
			{
				world.Destroy(entity);
			}
			freeSlots[freeSlotCount++] = slot;
		}

		/// <summary>
		/// Whether one more of <paramref name="runtime"/>'s occupants may be live: within its instance's reservation, or
		/// within the open world's share of the live cap (the cap less every instance's reservation).
		/// </summary>
		/// <param name="runtime">The occupant's spawner.</param>
		/// <param name="partition">Its scene instance's partition.</param>
		/// <param name="reserved">Whether it would count against an instance's reservation.</param>
		/// <returns>True when there is room.</returns>
		private bool HasLiveRoom(SpawnerRuntime runtime, int partition, out bool reserved)
		{
			int reservation = capacity.ReservedLiveFor(runtime.Scene.handle);
			reserved = reservation > 0;
			if (reserved)
			{
				return partition >= 0 && ReservedLiveIn(partition) < reservation;
			}
			return LiveRoomRule.OpenWorldHasRoom(LiveCount, reservedLiveInUse, liveCapacity, capacity.ReservedLiveTotal);
		}

		private int ReservedLiveIn(int partition) => partition < reservedLiveByPartition.Length ? reservedLiveByPartition[partition] : 0;

		private void CountLive(int slot, int partition, bool reserved)
		{
			if (!reserved || partition < 0)
			{
				return;
			}
			if (partition >= reservedLiveByPartition.Length)
			{
				System.Array.Resize(ref reservedLiveByPartition, System.Math.Max(partition + 1, reservedLiveByPartition.Length * 2));
			}
			slotLiveReserved[slot] = true;
			reservedLiveByPartition[partition]++;
			reservedLiveInUse++;
		}

		private void UncountLive(int slot, int partition)
		{
			if (!slotLiveReserved[slot])
			{
				return;
			}
			slotLiveReserved[slot] = false;
			reservedLiveInUse--;
			if (partition >= 0 && partition < reservedLiveByPartition.Length)
			{
				reservedLiveByPartition[partition]--;
			}
		}

		private SpawnerRuntime RuntimeOf(int id) => id >= 0 && id < runtimes.Count ? runtimes[id] : null;

		private int PartitionOf(Scene scene) => viewers.Acquire(scene, users: 0);
	}

	/// <summary>The open world's share of the live cap, apart from the host so the arithmetic can be pinned.</summary>
	public static class LiveRoomRule
	{
		/// <summary>
		/// Whether one more open-world occupant may be live: the live occupants not counted against an instance stay under
		/// the cap less what every admitted instance set aside.
		/// </summary>
		/// <param name="live">Live occupants now, every scene.</param>
		/// <param name="reservedInUse">Of those, the ones counted against an instance's reservation.</param>
		/// <param name="liveCap">The process's live cap.</param>
		/// <param name="reservedTotal">What the admitted instances set aside, used or not.</param>
		/// <returns>True when there is room.</returns>
		public static bool OpenWorldHasRoom(int live, int reservedInUse, int liveCap, int reservedTotal)
		{
			return live - reservedInUse < liveCap - reservedTotal;
		}
	}
}
