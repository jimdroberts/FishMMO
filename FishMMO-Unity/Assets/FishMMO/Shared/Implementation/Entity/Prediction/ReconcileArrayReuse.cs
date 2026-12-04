using System;
using FishNet.Serializing;

namespace FishMMO.Shared
{
	/// <summary>
	/// Lets a reconcile array reader return the array the server just wrote instead of building an equal copy.
	/// </summary>
	/// <remarks>
	/// <para>
	/// FishNet's delta writer decodes every reconcile it writes and keeps what it decoded as the base for later deltas
	/// (FishNet.Object.Prediction.ReconcileOwnWrite). Each array section of that decode was a new array, made per player per
	/// reconcile, holding exactly the entries of the array that had just been written. While that decode runs, the readers
	/// pass the written array here as <c>match</c>: when the stream decodes to exactly its entries, it is returned and
	/// nothing is allocated. Anything else (a lossy entry, a length change, an out-of-order index) rewinds the reader and
	/// the caller decodes a new array as before, so the result is always what the plain decode would have produced.
	/// </para>
	/// <para>
	/// Returning the written array is safe because a reconcile snapshot array is never changed once made: each controller
	/// builds a new one whenever its state changes and hands out the same untouched array while it does not.
	/// </para>
	/// </remarks>
	public static class ReconcileArrayReuse
	{
		/// <summary>
		/// An index-delta body (header already read): <paramref name="changedCount"/> pairs of a ushort index and an entry,
		/// applied over <paramref name="prev"/>. True, with the reader past the body, when the result is exactly
		/// <paramref name="match"/>; false, with the reader where it was, otherwise.
		/// </summary>
		public static bool TryIndexDelta<T>(Reader reader, T[] prev, T[] match, int changedCount, Func<Reader, T> read)
			where T : struct, IEquatable<T>
		{
			int length = prev?.Length ?? 0;
			if (match == null || length == 0 || match.Length != length)
			{
				return false;
			}

			int start = reader.Position;
			int next = 0;
			for (int c = 0; c < changedCount; c++)
			{
				int index = reader.ReadUInt16();
				T entry = read(reader);
				if (index < next || index >= length || !entry.Equals(match[index]) || !SameRange(prev, match, next, index))
				{
					reader.Position = start;
					return false;
				}
				next = index + 1;
			}
			if (!SameRange(prev, match, next, length))
			{
				reader.Position = start;
				return false;
			}
			return true;
		}

		/// <summary>
		/// A full body of <paramref name="count"/> entries (count already read). True, with the reader past the body, when
		/// it is exactly <paramref name="match"/>; false, with the reader where it was, otherwise.
		/// </summary>
		public static bool TryFull<T>(Reader reader, T[] match, int count, Func<Reader, T> read)
			where T : struct, IEquatable<T>
		{
			if (match == null || count == 0 || match.Length != count)
			{
				return false;
			}

			int start = reader.Position;
			for (int i = 0; i < count; i++)
			{
				if (!read(reader).Equals(match[i]))
				{
					reader.Position = start;
					return false;
				}
			}
			return true;
		}

		private static bool SameRange<T>(T[] a, T[] b, int from, int to) where T : struct, IEquatable<T>
		{
			for (int i = from; i < to; i++)
			{
				if (!a[i].Equals(b[i]))
				{
					return false;
				}
			}
			return true;
		}
	}
}
