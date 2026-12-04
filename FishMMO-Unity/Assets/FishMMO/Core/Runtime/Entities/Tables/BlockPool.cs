using System;

namespace FishMMO.Core
{
	/// <summary>
	/// A fixed set of equal-sized blocks carved from a <see cref="ComponentArena"/> once, which block tables
	/// (<see cref="TableStorage.TryCreateBlockTable"/>) take rows from on demand and give back when a block empties.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why blocks.</b> A fixed table reserves its rows up front, so a world that keeps one table per combination of
	/// tags (an AI tier times an AI state, say) pays for every combination at its worst case even though each entity is
	/// in exactly one of them. A block table holds only the blocks its rows fill: many tables share one pool sized for
	/// the entities that exist, not for the tables that might hold them. This is the "archetype blocks in one pool"
	/// layout: a system still loops only over the tables holding every component it needs, block by block.
	/// </para>
	/// <para>
	/// <b>Fixed, like everything else in the arena.</b> The pool is sized once, at install, and never grows. A row that
	/// needs a block when none is free is refused and counted (<see cref="RefusedBlocks"/>, and the storage's
	/// <see cref="TableStorage.RefusedRows"/>), never served by growing memory. Taking and giving back a block is a stack
	/// push or pop: no allocation.
	/// </para>
	/// <para>
	/// Every block is <see cref="BlockBytes"/> long and starts aligned to <see cref="ComponentArena.Alignment"/>. How many
	/// rows a block holds depends on the table's row size (<see cref="RowsPerBlock"/>), so tables of different shapes
	/// share one pool.
	/// </para>
	/// </remarks>
	public sealed class BlockPool
	{
		private readonly int[] free;
		private int freeCount;

		internal BlockPool(string name, int index, ComponentArena arena, int firstOffset, int blockBytes, int blockCount)
		{
			Name = name;
			Index = index;
			Arena = arena;
			BlockBytes = blockBytes;
			BlockCount = blockCount;
			free = new int[blockCount];
			// Pushed high to low, so the first blocks handed out are the lowest in the arena and reuse is last-in first-out.
			for (int i = 0; i < blockCount; i++)
			{
				free[i] = firstOffset + (blockCount - 1 - i) * blockBytes;
			}
			freeCount = blockCount;
		}

		/// <summary>The pool's name, by which a module finds it (<see cref="TableStorage.TryGetBlockPool"/>).</summary>
		public string Name { get; }

		/// <summary>The pool's position in its storage.</summary>
		public int Index { get; }

		/// <summary>The arena the blocks are carved from.</summary>
		internal ComponentArena Arena { get; }

		/// <summary>The size of every block, in bytes (a multiple of the arena alignment).</summary>
		public int BlockBytes { get; }

		/// <summary>The fixed number of blocks.</summary>
		public int BlockCount { get; }

		/// <summary>Blocks held by tables now.</summary>
		public int InUse => BlockCount - freeCount;

		/// <summary>Blocks free now.</summary>
		public int Free => freeCount;

		/// <summary>The most blocks held at once since the pool was made.</summary>
		public int PeakInUse { get; private set; }

		/// <summary>Blocks asked for when none was free.</summary>
		public int RefusedBlocks { get; private set; }

		/// <summary>
		/// The arena bytes a pool of <paramref name="blockCount"/> blocks of <paramref name="blockBytes"/> takes, padding
		/// included: add it to the arena size beside the fixed tables' <see cref="TableStorage.BytesFor"/>.
		/// </summary>
		/// <param name="blockBytes">Bytes per block (rounded up to the alignment).</param>
		/// <param name="blockCount">Blocks.</param>
		/// <returns>The bytes to reserve.</returns>
		public static int BytesFor(int blockBytes, int blockCount)
		{
			return checked(ComponentArena.Aligned(blockBytes) * blockCount + ComponentArena.Alignment);
		}

		/// <summary>
		/// The bytes one block of <paramref name="signature"/> takes at <paramref name="rows"/> rows: the entity column and
		/// one column per component, each aligned.
		/// </summary>
		/// <param name="signature">The table's components.</param>
		/// <param name="rows">Rows per block.</param>
		/// <returns>The block layout's size.</returns>
		public static long LayoutBytes(TableSignature signature, int rows)
		{
			long total = ComponentArena.Aligned(rows * Table.EntitySize);
			ReadOnlySpan<int> ids = signature.Ids;
			for (int i = 0; i < ids.Length; i++)
			{
				total += ComponentArena.Aligned(rows * ComponentSizes.Of(ids[i]));
			}
			return total;
		}

		/// <summary>
		/// The most rows of <paramref name="signature"/> one block of <paramref name="blockBytes"/> holds; 0 when not even
		/// one fits.
		/// </summary>
		/// <param name="signature">The table's components.</param>
		/// <param name="blockBytes">Bytes per block.</param>
		/// <returns>Rows per block.</returns>
		public static int RowsPerBlock(TableSignature signature, int blockBytes)
		{
			if (signature == null || blockBytes <= 0)
			{
				return 0;
			}
			long rowBytes = Table.EntitySize;
			ReadOnlySpan<int> ids = signature.Ids;
			for (int i = 0; i < ids.Length; i++)
			{
				rowBytes += ComponentSizes.Of(ids[i]);
			}
			int rows = (int)(blockBytes / rowBytes);
			// Each column's alignment padding can push the estimate over: step down until the layout fits.
			while (rows > 0 && LayoutBytes(signature, rows) > blockBytes)
			{
				rows--;
			}
			return rows;
		}

		/// <summary>
		/// The blocks a pool needs for <paramref name="rows"/> rows of <paramref name="signature"/> spread over
		/// <paramref name="tables"/> tables: the full blocks, plus one part-filled block per table that may hold rows, plus
		/// one spare so a move can take its new block before the old table gives one back.
		/// </summary>
		/// <param name="signature">The largest row shape that will use the pool.</param>
		/// <param name="blockBytes">Bytes per block.</param>
		/// <param name="rows">The most rows alive at once.</param>
		/// <param name="tables">The tables that may hold rows at once.</param>
		/// <returns>Blocks to reserve; 0 when a row does not fit a block.</returns>
		public static int BlocksFor(TableSignature signature, int blockBytes, int rows, int tables)
		{
			int perBlock = RowsPerBlock(signature, blockBytes);
			if (perBlock <= 0)
			{
				return 0;
			}
			return (rows + perBlock - 1) / perBlock + Math.Max(0, tables) + 1;
		}

		/// <summary>Takes a free block.</summary>
		/// <param name="offset">The block's arena offset, or -1 when none was free.</param>
		/// <returns>True when a block was taken.</returns>
		internal bool TryAcquire(out int offset)
		{
			if (freeCount == 0)
			{
				RefusedBlocks++;
				offset = -1;
				return false;
			}
			offset = free[--freeCount];
			int inUse = BlockCount - freeCount;
			if (inUse > PeakInUse)
			{
				PeakInUse = inUse;
			}
			return true;
		}

		/// <summary>Gives a block back.</summary>
		/// <param name="offset">An offset <see cref="TryAcquire"/> handed out.</param>
		internal void Release(int offset)
		{
			if (freeCount >= free.Length)
			{
				throw new InvalidOperationException($"Block pool {Name} was given back more blocks than it has.");
			}
			free[freeCount++] = offset;
		}

		/// <inheritdoc />
		public override string ToString() => $"BlockPool({Name}, {InUse}/{BlockCount} blocks of {BlockBytes} B)";
	}
}
