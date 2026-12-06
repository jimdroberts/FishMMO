using System;

namespace FishMMO.Core
{
	/// <summary>
	/// One fixed block of memory that every <see cref="Table"/> of a <see cref="TableStorage"/> carves its columns from.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The arena is sized once, when the storage is made, from baked numbers (see <see cref="TableStorage.BytesFor"/>), and
	/// never grows. A table that does not fit is refused and counted in <see cref="RefusedAllocations"/> rather than
	/// growing the block, so the memory a world's tables use is known before it loads and cannot drift during play.
	/// </para>
	/// <para>
	/// Column offsets are aligned to <see cref="Alignment"/> bytes so a column can be read as a span of its component type.
	/// </para>
	/// </remarks>
	public sealed class ComponentArena
	{
		/// <summary>The byte alignment of every allocation.</summary>
		public const int Alignment = 16;

		private readonly byte[] bytes;
		private int used;

		/// <summary>Makes an arena of exactly <paramref name="capacityBytes"/> bytes.</summary>
		/// <param name="capacityBytes">The arena's fixed size.</param>
		public ComponentArena(int capacityBytes)
		{
			if (capacityBytes < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacityBytes), "An arena cannot have a negative size.");
			}
			bytes = new byte[capacityBytes];
		}

		/// <summary>The arena's fixed size, in bytes.</summary>
		public int CapacityBytes => bytes.Length;

		/// <summary>Bytes handed out so far, alignment padding included.</summary>
		public int UsedBytes => used;

		/// <summary>Allocations refused because they did not fit.</summary>
		public int RefusedAllocations { get; private set; }

		/// <summary>The size an allocation of <paramref name="size"/> bytes takes once rounded up to the alignment.</summary>
		/// <param name="size">The requested size, in bytes.</param>
		/// <returns>The aligned size.</returns>
		public static int Aligned(int size) => (size + Alignment - 1) & ~(Alignment - 1);

		/// <summary>Hands out <paramref name="size"/> bytes at an aligned offset, or refuses when they do not fit.</summary>
		/// <param name="size">Bytes wanted.</param>
		/// <param name="offset">The offset of the allocation, or -1 when refused.</param>
		/// <returns>True when the bytes were allocated.</returns>
		public bool TryAllocate(int size, out int offset)
		{
			long start = Aligned(used);
			if (size < 0 || start + size > bytes.Length)
			{
				RefusedAllocations++;
				offset = -1;
				return false;
			}
			offset = (int)start;
			used = (int)(start + size);
			return true;
		}

		/// <summary>Counts a refusal decided by the caller before allocating (a table that would not fit whole).</summary>
		internal void CountRefusal() => RefusedAllocations++;

		/// <summary>A view of part of the arena.</summary>
		internal Span<byte> Slice(int offset, int length) => new Span<byte>(bytes, offset, length);

		/// <summary>
		/// The arena's bytes, for an engine adapter that pins them once to hand columns to native jobs
		/// (<see cref="Table.ColumnByteOffset{T}(int)"/>). The array is never replaced, so a pin taken once stays valid for
		/// the arena's life. Code in Core reads columns as spans instead.
		/// </summary>
		public byte[] Backing => bytes;
	}
}
