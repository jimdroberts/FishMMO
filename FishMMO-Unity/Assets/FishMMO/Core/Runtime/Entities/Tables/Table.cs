using System;
using System.Runtime.InteropServices;

namespace FishMMO.Core
{
	/// <summary>
	/// The entities that hold exactly one set of components (a <see cref="TableSignature"/>) in one partition, stored as
	/// one column per component in a <see cref="ComponentArena"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A system reads a table as plain spans: <see cref="Column{T}(int)"/> returns every row's component of one block side
	/// by side, so a loop over a <see cref="Query"/>'s tables touches only the columns it names, with no per-entity lookup
	/// and no check for a missing component. An entity that lacks a component the query needs is in another table, so the
	/// loop never sees it.
	/// </para>
	/// <para>
	/// <b>Two kinds.</b> A <em>fixed</em> table (<see cref="TableStorage.TryCreateTable"/>) reserves all its rows when it is
	/// made, as one block. A <em>block</em> table (<see cref="TableStorage.TryCreateBlockTable"/>) is a list of equal
	/// blocks of <see cref="RowsPerBlock"/> rows taken from a shared <see cref="BlockPool"/> as rows arrive and given back
	/// as soon as the last block empties, so a table with no rows costs no arena memory at all. Both are read the same way,
	/// block by block:
	/// </para>
	/// <code>
	/// for (int b = 0; b &lt; table.BlockCount; b++)
	/// {
	///     ReadOnlySpan&lt;Entity&gt; rows = table.EntitiesIn(b);
	///     Span&lt;Timer&gt; timers = table.Column&lt;Timer&gt;(b);
	///     for (int i = 0; i &lt; rows.Length; i++) { ... }
	/// }
	/// </code>
	/// <para>
	/// A fixed table also offers the whole-table <see cref="Column{T}()"/> and <see cref="Entities"/>; a block table refuses
	/// them, because its rows are not contiguous.
	/// </para>
	/// <para>
	/// Rows are dense across blocks: removing a row moves the last row into the hole. A row's number is
	/// <c>block * RowsPerBlock + slot</c>. Structural changes (adding, moving, removing rows) go through
	/// <see cref="TableStorage"/>, which keeps every entity's location current.
	/// </para>
	/// </remarks>
	public sealed class Table
	{
		/// <summary>The size of one stored entity, in bytes.</summary>
		internal static readonly int EntitySize = MemoryMarshal.AsBytes(new ReadOnlySpan<Entity>(new Entity[1])).Length;

		private readonly ComponentArena arena;
		private readonly BlockPool pool;

		// Where each block starts in the arena. A fixed table has one block at 0, and its offsets below are absolute.
		private readonly int[] blockBase;
		private int blocksHeld;

		// Offsets within a block.
		private readonly int entitiesOffset;

		// Indexed by component id; -1 where this table has no such column.
		private readonly int[] columnOffsetById;
		private readonly int[] columnSizeById;

		internal Table(TableSignature signature, int partition, int capacity, int index, ComponentArena arena, int entitiesOffset, int[] columnOffsetById, int[] columnSizeById)
		{
			Signature = signature;
			Partition = partition;
			Capacity = capacity;
			RowsPerBlock = Math.Max(1, capacity);
			Index = index;
			this.arena = arena;
			this.entitiesOffset = entitiesOffset;
			this.columnOffsetById = columnOffsetById;
			this.columnSizeById = columnSizeById;
			blockBase = new int[1];
			blocksHeld = 1;
		}

		internal Table(TableSignature signature, int partition, int index, BlockPool pool, int rowsPerBlock, int entitiesOffset, int[] columnOffsetById, int[] columnSizeById)
		{
			Signature = signature;
			Partition = partition;
			RowsPerBlock = rowsPerBlock;
			Capacity = rowsPerBlock * pool.BlockCount;
			Index = index;
			this.pool = pool;
			arena = pool.Arena;
			this.entitiesOffset = entitiesOffset;
			this.columnOffsetById = columnOffsetById;
			this.columnSizeById = columnSizeById;
			// Sized once for the whole pool, so holding more blocks never allocates.
			blockBase = new int[pool.BlockCount];
			blocksHeld = 0;
		}

		/// <summary>The components every row holds.</summary>
		public TableSignature Signature { get; }

		/// <summary>The partition the table belongs to, such as a scene instance; tables of one signature are kept apart by it.</summary>
		public int Partition { get; }

		/// <summary>
		/// The most rows the table can hold: a fixed table's reservation, or for a block table the rows its pool could give
		/// it if it held every block.
		/// </summary>
		public int Capacity { get; }

		/// <summary>The table's position in its storage.</summary>
		public int Index { get; }

		/// <summary>Rows in use.</summary>
		public int Count { get; private set; }

		/// <summary>True for a block table, whose rows live in blocks taken from <see cref="Pool"/>.</summary>
		public bool IsBlockTable => pool != null;

		/// <summary>The pool a block table takes its blocks from; null for a fixed table.</summary>
		public BlockPool Pool => pool;

		/// <summary>Rows one block holds; a fixed table is one block of <see cref="Capacity"/> rows.</summary>
		public int RowsPerBlock { get; }

		/// <summary>
		/// Blocks to loop over: those a block table holds now (none when it is empty), or 1 for a fixed table.
		/// </summary>
		public int BlockCount => blocksHeld;

		/// <summary>Rows in use in <paramref name="block"/>: full blocks but the last.</summary>
		/// <param name="block">A block below <see cref="BlockCount"/>.</param>
		/// <returns>Its row count.</returns>
		public int RowsIn(int block)
		{
			if ((uint)block >= (uint)blocksHeld)
			{
				return 0;
			}
			int rest = Count - block * RowsPerBlock;
			return rest < RowsPerBlock ? rest : RowsPerBlock;
		}

		/// <summary>The entity in each used row of <paramref name="block"/>.</summary>
		/// <param name="block">A block below <see cref="BlockCount"/>.</param>
		/// <returns>The block's entities, as long as <see cref="RowsIn"/>.</returns>
		public ReadOnlySpan<Entity> EntitiesIn(int block)
		{
			int rows = RowsIn(block);
			if (rows == 0)
			{
				return ReadOnlySpan<Entity>.Empty;
			}
			return MemoryMarshal.Cast<byte, Entity>(arena.Slice(blockBase[block] + entitiesOffset, RowsPerBlock * EntitySize)).Slice(0, rows);
		}

		/// <summary>Every used row's <typeparamref name="T"/> in <paramref name="block"/>, in row order.</summary>
		/// <typeparam name="T">A component the table holds.</typeparam>
		/// <param name="block">A block below <see cref="BlockCount"/>.</param>
		/// <returns>The block's column, as long as <see cref="RowsIn"/>.</returns>
		/// <exception cref="InvalidOperationException">The table holds no <typeparamref name="T"/>.</exception>
		public Span<T> Column<T>(int block) where T : unmanaged
		{
			int offset = RequireOffset<T>();
			int rows = RowsIn(block);
			if (rows == 0)
			{
				return Span<T>.Empty;
			}
			return MemoryMarshal.Cast<byte, T>(arena.Slice(blockBase[block] + offset, RowsPerBlock * ComponentLayout<T>.Size)).Slice(0, rows);
		}

		/// <summary>The entity in each row of a fixed table.</summary>
		/// <exception cref="InvalidOperationException">This is a block table: read it block by block (<see cref="EntitiesIn"/>).</exception>
		public ReadOnlySpan<Entity> Entities
		{
			get
			{
				ThrowIfBlockTable();
				return EntitiesIn(0);
			}
		}

		/// <summary>Every row's <typeparamref name="T"/> in a fixed table, in row order.</summary>
		/// <typeparam name="T">A component the table holds.</typeparam>
		/// <returns>The column, as long as <see cref="Count"/>.</returns>
		/// <exception cref="InvalidOperationException">The table holds no <typeparamref name="T"/>, or it is a block table
		/// (read it block by block: <see cref="Column{T}(int)"/>).</exception>
		public Span<T> Column<T>() where T : unmanaged
		{
			ThrowIfBlockTable();
			RequireOffset<T>();
			return Column<T>(0);
		}

		/// <summary>
		/// Where <paramref name="block"/>'s <typeparamref name="T"/> column starts in the arena's bytes
		/// (<see cref="ComponentArena.Backing"/>): rows follow at <see cref="ComponentLayout{T}.Size"/> bytes each, as many as
		/// <see cref="RowsIn"/>. For an engine adapter handing the column to a native job; valid until the table changes
		/// shape (a row added, moved or removed), so take it after the tick's structural changes are applied.
		/// </summary>
		/// <typeparam name="T">A component the table holds.</typeparam>
		/// <param name="block">A block below <see cref="BlockCount"/> (0 for a fixed table).</param>
		/// <returns>The byte offset.</returns>
		/// <exception cref="InvalidOperationException">The table holds no <typeparamref name="T"/>.</exception>
		public int ColumnByteOffset<T>(int block) where T : unmanaged
		{
			int offset = RequireOffset<T>();
			if ((uint)block >= (uint)blocksHeld)
			{
				throw new ArgumentOutOfRangeException(nameof(block));
			}
			return blockBase[block] + offset;
		}

		/// <summary>
		/// Where <paramref name="block"/>'s entity column starts in the arena's bytes (<see cref="ComponentArena.Backing"/>):
		/// one <see cref="Entity"/> per row, <see cref="EntityStride"/> bytes each, as many as <see cref="RowsIn"/>. Valid
		/// while <see cref="ShapeVersion"/> holds, as for <see cref="ColumnByteOffset{T}(int)"/>.
		/// </summary>
		/// <param name="block">A block below <see cref="BlockCount"/> (0 for a fixed table).</param>
		/// <returns>The byte offset.</returns>
		public int EntitiesByteOffset(int block)
		{
			if ((uint)block >= (uint)blocksHeld)
			{
				throw new ArgumentOutOfRangeException(nameof(block));
			}
			return blockBase[block] + entitiesOffset;
		}

		/// <summary>The bytes one row's entity takes in the entity column; a component column's stride is <see cref="ComponentLayout{T}.Size"/>.</summary>
		public static int EntityStride => EntitySize;

		/// <summary>
		/// Rises whenever a row is added or removed (and with it, for a block table, whenever a block is taken or given
		/// back): the column offsets and row counts an adapter took stay valid for as long as it does not change.
		/// </summary>
		public int ShapeVersion { get; private set; }

		/// <summary>The arena this table's rows live in.</summary>
		public ComponentArena Arena => arena;

		/// <summary>True when the table holds <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">The component type.</typeparam>
		/// <returns>Whether every row has it.</returns>
		public bool Has<T>() where T : unmanaged => OffsetOf(ComponentLayout<T>.Id) >= 0;

		/// <summary>Row <paramref name="row"/>'s <typeparamref name="T"/>, by its number across blocks.</summary>
		/// <typeparam name="T">A component the table holds.</typeparam>
		/// <param name="row">A row below <see cref="Count"/>.</param>
		/// <returns>A reference into the arena, valid until the table next changes shape.</returns>
		/// <exception cref="InvalidOperationException">The table holds no <typeparamref name="T"/>.</exception>
		public ref T Cell<T>(int row) where T : unmanaged
		{
			if ((uint)row >= (uint)Count)
			{
				throw new ArgumentOutOfRangeException(nameof(row));
			}
			return ref At<T>(row);
		}

		private int OffsetOf(int id) => id >= 0 && id < columnOffsetById.Length ? columnOffsetById[id] : -1;

		private int RequireOffset<T>() where T : unmanaged
		{
			int offset = OffsetOf(ComponentLayout<T>.Id);
			if (offset < 0)
			{
				throw new InvalidOperationException($"{Signature} holds no {typeof(T).Name}.");
			}
			return offset;
		}

		private void ThrowIfBlockTable()
		{
			if (pool != null)
			{
				throw new InvalidOperationException($"{this} is a block table; read it block by block.");
			}
		}

		private int BlockOf(int row) => pool != null ? row / RowsPerBlock : 0;

		private int SlotOf(int row) => pool != null ? row % RowsPerBlock : row;

		private Span<byte> EntityBytes(int row) => arena.Slice(blockBase[BlockOf(row)] + entitiesOffset + SlotOf(row) * EntitySize, EntitySize);

		private Span<byte> CellBytes(int id, int row)
		{
			int size = columnSizeById[id];
			return arena.Slice(blockBase[BlockOf(row)] + columnOffsetById[id] + SlotOf(row) * size, size);
		}

		private ref Entity EntityAt(int row) => ref MemoryMarshal.Cast<byte, Entity>(EntityBytes(row))[0];

		/// <summary>Adds a row for <paramref name="entity"/> with every component zeroed.</summary>
		/// <returns>The new row, or -1 when the table is full (a block table: its pool had no free block).</returns>
		internal int AddRow(Entity entity)
		{
			if (pool != null)
			{
				if (Count == blocksHeld * RowsPerBlock)
				{
					if (blocksHeld >= blockBase.Length || !pool.TryAcquire(out int offset))
					{
						return -1;
					}
					blockBase[blocksHeld++] = offset;
				}
			}
			else if (Count >= Capacity)
			{
				return -1;
			}
			int row = Count++;
			ShapeVersion++;
			EntityAt(row) = entity;
			ReadOnlySpan<int> ids = Signature.Ids;
			for (int i = 0; i < ids.Length; i++)
			{
				CellBytes(ids[i], row).Clear();
			}
			return row;
		}

		/// <summary>
		/// Removes <paramref name="row"/>, moving the last row into it. A block table gives its last block back to the pool
		/// as soon as it empties.
		/// </summary>
		/// <returns>The entity that moved into <paramref name="row"/>, or <see cref="Entity.Null"/> when the removed row was last.</returns>
		internal Entity RemoveRow(int row)
		{
			int last = Count - 1;
			Entity moved = Entity.Null;
			if (row != last)
			{
				moved = EntityAt(last);
				EntityAt(row) = moved;
				ReadOnlySpan<int> ids = Signature.Ids;
				for (int i = 0; i < ids.Length; i++)
				{
					CellBytes(ids[i], last).CopyTo(CellBytes(ids[i], row));
				}
			}
			EntityAt(last) = Entity.Null;
			Count = last;
			ShapeVersion++;
			if (pool != null && blocksHeld > 0 && Count == (blocksHeld - 1) * RowsPerBlock)
			{
				pool.Release(blockBase[--blocksHeld]);
				blockBase[blocksHeld] = 0;
			}
			return moved;
		}

		/// <summary>Copies every component both tables hold from <paramref name="row"/> here to <paramref name="toRow"/> in <paramref name="to"/>.</summary>
		internal void CopyShared(int row, Table to, int toRow)
		{
			ReadOnlySpan<int> ids = Signature.Ids;
			for (int i = 0; i < ids.Length; i++)
			{
				int id = ids[i];
				if (to.OffsetOf(id) >= 0)
				{
					CellBytes(id, row).CopyTo(to.CellBytes(id, toRow));
				}
			}
		}

		/// <summary>The row's <typeparamref name="T"/>.</summary>
		internal ref T At<T>(int row) where T : unmanaged
		{
			int id = ComponentLayout<T>.Id;
			if (OffsetOf(id) < 0)
			{
				throw new InvalidOperationException($"{Signature} holds no {typeof(T).Name}.");
			}
			return ref MemoryMarshal.Cast<byte, T>(CellBytes(id, row))[0];
		}

		/// <inheritdoc />
		public override string ToString() => pool != null
			? $"Table({Signature}, partition {Partition}, {Count} rows in {blocksHeld} blocks of {RowsPerBlock})"
			: $"Table({Signature}, partition {Partition}, {Count}/{Capacity})";
	}
}
