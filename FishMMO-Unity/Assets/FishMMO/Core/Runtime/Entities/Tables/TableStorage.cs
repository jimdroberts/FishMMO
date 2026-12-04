using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// A world's tables: fixed-capacity <see cref="Table"/>s carved from one <see cref="ComponentArena"/>, and where each
	/// entity in them lives.
	/// </summary>
	/// <remarks>
	/// <para>
	/// An entity is in at most one table, the one whose <see cref="TableSignature"/> is exactly its set of components (in
	/// its partition). Changing that set is a move to another table: <see cref="Move"/> copies every component the two
	/// tables share and zeroes the ones the new table adds. That is how state is expressed: a parked NPC slot and a live
	/// one are different tables, and a system that needs a live NPC's components never sees a parked one.
	/// </para>
	/// <para>
	/// Inside a tick nothing may change the tables a system is walking, so the immediate operations throw while the world
	/// ticks. Systems use the <c>Queue…</c> forms instead; the world's <see cref="CommandBuffer"/> plays them back between
	/// phases, in the order they were queued, and then applies the queued component values.
	/// </para>
	/// <para>
	/// Every table's memory comes from the arena, sized once from <see cref="BytesFor"/> (fixed tables) and
	/// <see cref="BlockPool.BytesFor"/> (block pools). A table that does not fit, a row added to a full fixed table, and a
	/// row whose block table finds its pool empty are refused and counted; nothing grows during play.
	/// </para>
	/// <para>
	/// <b>Block tables.</b> A block table (<see cref="TryCreateBlockTable"/>) takes fixed-size blocks from a
	/// <see cref="BlockPool"/> as rows arrive and gives the last one back as soon as it empties, so many tables (one per
	/// combination of tags) share memory sized for the rows that exist. Rows, moves and locations work exactly as for a
	/// fixed table, and a move between a fixed table and a block table is allowed.
	/// </para>
	/// </remarks>
	public sealed class TableStorage
	{
		private struct Location
		{
			// Table index + 1; 0 means the entity is in no table.
			public int Table;
			public int Row;
		}

		private enum OpKind
		{
			Insert,
			Move,
			Remove,
		}

		private struct Op
		{
			public OpKind Kind;
			public Entity Entity;
			public Table Table;
		}

		private readonly World world;
		private readonly List<Table> tables = new List<Table>();
		private readonly Dictionary<(TableSignature, int), Table> byKey = new Dictionary<(TableSignature, int), Table>();
		private readonly List<BlockPool> pools = new List<BlockPool>();
		private Location[] locations;
		private readonly List<Op> ops = new List<Op>();
		private IPendingSet[] sets = new IPendingSet[16];
		private readonly List<IPendingSet> dirtySets = new List<IPendingSet>();

		/// <summary>Makes the storage for <paramref name="world"/> over <paramref name="arena"/>.</summary>
		/// <param name="world">The world whose entities the tables hold.</param>
		/// <param name="arena">The fixed memory every table is carved from.</param>
		/// <param name="entityCapacity">How many entity indices to reserve locations for up front.</param>
		public TableStorage(World world, ComponentArena arena, int entityCapacity)
		{
			this.world = world ?? throw new ArgumentNullException(nameof(world));
			Arena = arena ?? throw new ArgumentNullException(nameof(arena));
			locations = new Location[Math.Max(16, entityCapacity)];
		}

		/// <summary>The memory the tables are carved from.</summary>
		public ComponentArena Arena { get; }

		/// <summary>Every table, in the order they were made.</summary>
		public IReadOnlyList<Table> Tables => tables;

		/// <summary>Every block pool, in the order they were made.</summary>
		public IReadOnlyList<BlockPool> Pools => pools;

		/// <summary>Rises whenever a table is made, so a <see cref="Query"/> knows to look again.</summary>
		public int Version { get; private set; }

		/// <summary>Rows refused because their table was full.</summary>
		public int RefusedRows { get; private set; }

		/// <summary>Structural changes waiting for <see cref="Playback"/>.</summary>
		public int PendingCount => ops.Count;

		/// <summary>
		/// The exact arena bytes a table of <paramref name="signature"/> with <paramref name="capacity"/> rows takes, padding
		/// included: sum this over the tables a world will make to size its arena.
		/// </summary>
		/// <param name="signature">The table's components.</param>
		/// <param name="capacity">Its rows.</param>
		/// <returns>The bytes to reserve.</returns>
		public static int BytesFor(TableSignature signature, int capacity)
		{
			long total = ComponentArena.Aligned(capacity * Table.EntitySize);
			ReadOnlySpan<int> ids = signature.Ids;
			for (int i = 0; i < ids.Length; i++)
			{
				total += ComponentArena.Aligned(capacity * ComponentSizes.Of(ids[i]));
			}
			return checked((int)total);
		}

		/// <summary>Makes a table of <paramref name="signature"/> in <paramref name="partition"/>, or refuses when it exists or does not fit.</summary>
		/// <param name="signature">The table's components.</param>
		/// <param name="partition">The partition, such as a scene instance.</param>
		/// <param name="capacity">Its fixed number of rows.</param>
		/// <param name="table">The new table, or null.</param>
		/// <returns>True when the table was made.</returns>
		public bool TryCreateTable(TableSignature signature, int partition, int capacity, out Table table)
		{
			table = null;
			if (signature == null || capacity < 0 || byKey.ContainsKey((signature, partition)))
			{
				return false;
			}
			ReadOnlySpan<int> ids = signature.Ids;
			int maxId = ids.Length > 0 ? ids[ids.Length - 1] : -1;
			int[] offsets = new int[maxId + 1];
			int[] sizes = new int[maxId + 1];
			for (int i = 0; i < offsets.Length; i++)
			{
				offsets[i] = -1;
			}

			// All or nothing: every allocation starts aligned, so the table ends within BytesFor of the aligned start.
			if (ComponentArena.Aligned(Arena.UsedBytes) + (long)BytesFor(signature, capacity) > Arena.CapacityBytes)
			{
				Arena.CountRefusal();
				return false;
			}
			Arena.TryAllocate(capacity * Table.EntitySize, out int entitiesOffset);
			for (int i = 0; i < ids.Length; i++)
			{
				int size = ComponentSizes.Of(ids[i]);
				Arena.TryAllocate(capacity * size, out offsets[ids[i]]);
				sizes[ids[i]] = size;
			}

			table = new Table(signature, partition, capacity, tables.Count, Arena, entitiesOffset, offsets, sizes);
			tables.Add(table);
			byKey[(signature, partition)] = table;
			Version++;
			return true;
		}

		/// <summary>
		/// Carves a pool of <paramref name="blockCount"/> blocks of <paramref name="blockBytes"/> (rounded up to the
		/// alignment) from the arena, all or nothing, for block tables to share. Refused when a pool of that name exists
		/// or the arena has no room.
		/// </summary>
		/// <param name="name">The pool's name.</param>
		/// <param name="blockBytes">Bytes per block.</param>
		/// <param name="blockCount">Blocks.</param>
		/// <param name="pool">The new pool, or null.</param>
		/// <returns>True when the pool was made.</returns>
		public bool TryCreateBlockPool(string name, int blockBytes, int blockCount, out BlockPool pool)
		{
			pool = null;
			if (string.IsNullOrEmpty(name) || blockBytes <= 0 || blockCount <= 0 || TryGetBlockPool(name, out _))
			{
				return false;
			}
			int aligned = ComponentArena.Aligned(blockBytes);
			long bytes = (long)aligned * blockCount;
			if (bytes > int.MaxValue || ComponentArena.Aligned(Arena.UsedBytes) + bytes > Arena.CapacityBytes)
			{
				Arena.CountRefusal();
				return false;
			}
			Arena.TryAllocate((int)bytes, out int first);
			pool = new BlockPool(name, pools.Count, Arena, first, aligned, blockCount);
			pools.Add(pool);
			return true;
		}

		/// <summary>The block pool named <paramref name="name"/>, if it was made.</summary>
		/// <param name="name">The pool's name.</param>
		/// <param name="pool">The pool, or null.</param>
		/// <returns>True when it exists.</returns>
		public bool TryGetBlockPool(string name, out BlockPool pool)
		{
			for (int i = 0; i < pools.Count; i++)
			{
				if (string.Equals(pools[i].Name, name, StringComparison.Ordinal))
				{
					pool = pools[i];
					return true;
				}
			}
			pool = null;
			return false;
		}

		/// <summary>
		/// Makes a block table of <paramref name="signature"/> in <paramref name="partition"/> over <paramref name="pool"/>:
		/// it holds no memory until a row arrives. Refused when the table exists, the pool belongs to another storage, or
		/// one row does not fit a block.
		/// </summary>
		/// <param name="signature">The table's components.</param>
		/// <param name="partition">The partition, such as a scene instance.</param>
		/// <param name="pool">The pool its blocks come from.</param>
		/// <param name="table">The new table, or null.</param>
		/// <returns>True when the table was made.</returns>
		public bool TryCreateBlockTable(TableSignature signature, int partition, BlockPool pool, out Table table)
		{
			table = null;
			if (signature == null || pool == null || !ReferenceEquals(pool.Arena, Arena) || byKey.ContainsKey((signature, partition)))
			{
				return false;
			}
			int rows = BlockPool.RowsPerBlock(signature, pool.BlockBytes);
			if (rows <= 0)
			{
				return false;
			}
			ReadOnlySpan<int> ids = signature.Ids;
			int maxId = ids.Length > 0 ? ids[ids.Length - 1] : -1;
			int[] offsets = new int[maxId + 1];
			int[] sizes = new int[maxId + 1];
			for (int i = 0; i < offsets.Length; i++)
			{
				offsets[i] = -1;
			}
			// The block layout: the entities, then one aligned column per component, all relative to the block's start.
			int at = ComponentArena.Aligned(rows * Table.EntitySize);
			for (int i = 0; i < ids.Length; i++)
			{
				int size = ComponentSizes.Of(ids[i]);
				offsets[ids[i]] = at;
				sizes[ids[i]] = size;
				at += ComponentArena.Aligned(rows * size);
			}

			table = new Table(signature, partition, tables.Count, pool, rows, 0, offsets, sizes);
			tables.Add(table);
			byKey[(signature, partition)] = table;
			Version++;
			return true;
		}

		/// <summary>The table of <paramref name="signature"/> in <paramref name="partition"/>, if it was made.</summary>
		/// <param name="signature">The components.</param>
		/// <param name="partition">The partition.</param>
		/// <param name="table">The table, or null.</param>
		/// <returns>True when it exists.</returns>
		public bool TryGetTable(TableSignature signature, int partition, out Table table) =>
			byKey.TryGetValue((signature, partition), out table);

		/// <summary>Where <paramref name="entity"/> lives.</summary>
		/// <param name="entity">The entity.</param>
		/// <param name="table">Its table, or null.</param>
		/// <param name="row">Its row, or -1.</param>
		/// <returns>True when the entity is alive and in a table.</returns>
		public bool TryGetLocation(Entity entity, out Table table, out int row)
		{
			table = null;
			row = -1;
			if (!world.IsAlive(entity) || entity.Index >= locations.Length)
			{
				return false;
			}
			Location location = locations[entity.Index];
			if (location.Table == 0)
			{
				return false;
			}
			table = tables[location.Table - 1];
			row = location.Row;
			return true;
		}

		/// <summary>The <typeparamref name="T"/> of an entity in a table.</summary>
		/// <typeparam name="T">A component its table holds.</typeparam>
		/// <param name="entity">The entity.</param>
		/// <returns>A reference to the component.</returns>
		/// <exception cref="InvalidOperationException">The entity is in no table, or its table holds no <typeparamref name="T"/>.</exception>
		public ref T Get<T>(Entity entity) where T : unmanaged
		{
			if (!TryGetLocation(entity, out Table table, out int row))
			{
				throw new InvalidOperationException($"{entity} is in no table.");
			}
			return ref table.At<T>(row);
		}

		/// <summary>Puts <paramref name="entity"/>, which must be in no table, into <paramref name="table"/> with its components zeroed.</summary>
		/// <param name="entity">A live entity.</param>
		/// <param name="table">The table.</param>
		/// <returns>False when the entity is dead, already in a table, or the table is full.</returns>
		public bool Insert(Entity entity, Table table)
		{
			ThrowIfTicking();
			return InsertNow(entity, table);
		}

		/// <summary>Moves <paramref name="entity"/> to <paramref name="table"/>, keeping every component the two tables share.</summary>
		/// <param name="entity">An entity in a table.</param>
		/// <param name="table">Where it goes.</param>
		/// <returns>False when the entity is in no table or <paramref name="table"/> is full.</returns>
		public bool Move(Entity entity, Table table)
		{
			ThrowIfTicking();
			return MoveNow(entity, table);
		}

		/// <summary>Takes <paramref name="entity"/> out of its table.</summary>
		/// <param name="entity">The entity.</param>
		/// <returns>True when it was in one.</returns>
		public bool Remove(Entity entity)
		{
			ThrowIfTicking();
			return RemoveNow(entity);
		}

		/// <summary>Queues <see cref="Insert"/> for the next <see cref="Playback"/>.</summary>
		/// <param name="entity">A live entity.</param>
		/// <param name="table">The table.</param>
		public void QueueInsert(Entity entity, Table table) => ops.Add(new Op { Kind = OpKind.Insert, Entity = entity, Table = table });

		/// <summary>Queues <see cref="Move"/> for the next <see cref="Playback"/>.</summary>
		/// <param name="entity">An entity in a table.</param>
		/// <param name="table">Where it goes.</param>
		public void QueueMove(Entity entity, Table table) => ops.Add(new Op { Kind = OpKind.Move, Entity = entity, Table = table });

		/// <summary>Queues <see cref="Remove"/> for the next <see cref="Playback"/>.</summary>
		/// <param name="entity">The entity.</param>
		public void QueueRemove(Entity entity) => ops.Add(new Op { Kind = OpKind.Remove, Entity = entity });

		/// <summary>Queues a component value, written after the queued structural changes (so it lands in the entity's new table).</summary>
		/// <typeparam name="T">The component.</typeparam>
		/// <param name="entity">The entity.</param>
		/// <param name="value">The value.</param>
		public void QueueSet<T>(Entity entity, in T value) where T : unmanaged
		{
			int id = ComponentLayout<T>.Id;
			if (id >= sets.Length)
			{
				Array.Resize(ref sets, Math.Max(sets.Length * 2, id + 1));
			}
			var pending = (PendingSet<T>)sets[id];
			if (pending == null)
			{
				pending = new PendingSet<T>();
				sets[id] = pending;
			}
			if (!pending.Queued)
			{
				pending.Queued = true;
				dirtySets.Add(pending);
			}
			pending.Items.Add((entity, value));
		}

		/// <summary>
		/// Applies the queued structural changes in order, then the queued component values. A change whose entity has
		/// died or that no longer applies is skipped.
		/// </summary>
		public void Playback()
		{
			for (int i = 0; i < ops.Count; i++)
			{
				Op op = ops[i];
				switch (op.Kind)
				{
					case OpKind.Insert:
						InsertNow(op.Entity, op.Table);
						break;
					case OpKind.Move:
						MoveNow(op.Entity, op.Table);
						break;
					default:
						RemoveNow(op.Entity);
						break;
				}
			}
			ops.Clear();
			for (int i = 0; i < dirtySets.Count; i++)
			{
				dirtySets[i].Apply(this);
			}
			dirtySets.Clear();
		}

		/// <summary>Drops <paramref name="entity"/> from its table as the world destroys it.</summary>
		internal void OnDestroyed(Entity entity)
		{
			if (entity.Index < locations.Length && locations[entity.Index].Table != 0)
			{
				RemoveAt(entity.Index);
			}
		}

		private bool InsertNow(Entity entity, Table table)
		{
			if (table == null || !world.IsAlive(entity))
			{
				return false;
			}
			EnsureLocation(entity.Index);
			if (locations[entity.Index].Table != 0)
			{
				return false;
			}
			int row = table.AddRow(entity);
			if (row < 0)
			{
				RefusedRows++;
				return false;
			}
			locations[entity.Index] = new Location { Table = table.Index + 1, Row = row };
			return true;
		}

		private bool MoveNow(Entity entity, Table to)
		{
			if (to == null || !TryGetLocation(entity, out Table from, out int row))
			{
				return false;
			}
			if (ReferenceEquals(from, to))
			{
				return true;
			}
			int toRow = to.AddRow(entity);
			if (toRow < 0)
			{
				RefusedRows++;
				return false;
			}
			from.CopyShared(row, to, toRow);
			RemoveAt(entity.Index);
			locations[entity.Index] = new Location { Table = to.Index + 1, Row = toRow };
			return true;
		}

		private bool RemoveNow(Entity entity)
		{
			if (!TryGetLocation(entity, out _, out _))
			{
				return false;
			}
			RemoveAt(entity.Index);
			return true;
		}

		private void RemoveAt(int entityIndex)
		{
			Location location = locations[entityIndex];
			Table table = tables[location.Table - 1];
			Entity moved = table.RemoveRow(location.Row);
			if (!moved.IsNull)
			{
				locations[moved.Index].Row = location.Row;
			}
			locations[entityIndex] = default;
		}

		private void EnsureLocation(int index)
		{
			if (index >= locations.Length)
			{
				Array.Resize(ref locations, Math.Max(locations.Length * 2, index + 1));
			}
		}

		private void ThrowIfTicking()
		{
			if (world.IsTicking)
			{
				throw new InvalidOperationException("Tables cannot change while the world ticks; use the Queue methods.");
			}
		}

		private interface IPendingSet
		{
			bool Queued { get; set; }
			void Apply(TableStorage storage);
		}

		private sealed class PendingSet<T> : IPendingSet where T : unmanaged
		{
			public readonly List<(Entity Entity, T Value)> Items = new List<(Entity, T)>();
			public bool Queued { get; set; }

			public void Apply(TableStorage storage)
			{
				for (int i = 0; i < Items.Count; i++)
				{
					if (storage.TryGetLocation(Items[i].Entity, out Table table, out int row) && table.Has<T>())
					{
						table.At<T>(row) = Items[i].Value;
					}
				}
				Items.Clear();
				Queued = false;
			}
		}
	}
}
