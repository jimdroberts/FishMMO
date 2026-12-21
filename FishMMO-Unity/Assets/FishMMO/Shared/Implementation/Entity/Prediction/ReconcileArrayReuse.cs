using System.Collections.Generic;
using Nucleus.Components;

namespace FishMMO.Shared
{
	/// <summary>
	/// A part's reconcile array (buffs, equipment, attributes, exposure, cooldowns) as Nucleus carries it: written by the server
	/// into a ControllerOnly list member, reusing every entry the member already holds, and checked on both peers through a
	/// Validate checksum of the array.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The array is not a Validate member itself. The part keeps it in a list member the server alone writes
	/// (<see cref="Write{T}"/>), which the owner reads back when a restore lands (<see cref="ToArray{T}"/>): at a restore the
	/// list holds the server's values of the restored tick. Beside it, a <c>NetworkMember&lt;uint&gt;</c> with <c>PredictionRole.Validate</c> holds the
	/// checksum of the array, written on both peers from <see cref="IPredictableController.OnCreateReconcile"/>, so a wrong
	/// prediction of the array alone still opens a replay.
	/// </para>
	/// <para>
	/// Each entry type sums its own fields (its <c>Checksum</c>) through <see cref="Mix(uint, int)"/>: FNV-1a over every field, a
	/// byte at a time, the same on every peer and every platform (no <c>GetHashCode</c>). An empty or missing array is 0.
	/// </para>
	/// </remarks>
	public static class ReconcileArrayReuse
	{
		/// <summary>The checksum of an empty or missing array.</summary>
		public const uint EmptyChecksum = 0u;

		/// <summary>FNV-1a's offset basis: where the checksum of an array of at least one entry starts.</summary>
		public const uint ChecksumBasis = 2166136261u;

		/// <summary>FNV-1a's prime.</summary>
		private const uint ChecksumPrime = 16777619u;

		/// <summary>
		/// Server: makes <paramref name="member"/> hold <paramref name="entries"/> (null is empty), each entry overwritten where it
		/// stands, the shortfall appended and the surplus removed. The member discards an entry equal to the one it holds, so an
		/// unchanged array sends nothing and a changed one sends only the entries that moved.
		/// </summary>
		/// <param name="member">The part's ControllerOnly list member.</param>
		/// <param name="entries">The array the part's reconcile holds now.</param>
		public static void Write<T>(NetworkListMember<T> member, T[] entries)
		{
			int count = entries != null ? entries.Length : 0;
			for (int i = 0; i < count; i++)
			{
				if (i < member.Count)
				{
					member[i] = entries[i];
				}
				else
				{
					member.Add(entries[i]);
				}
			}
			for (int i = member.Count - 1; i >= count; i--)
			{
				member.RemoveAt(i);
			}
		}

		/// <summary>
		/// Client: the list member's entries as the array a restore applies, or null when it holds none (what the old wire decode
		/// produced for an empty array). A new array each call: restores are rare, and the part keeps it as its snapshot.
		/// </summary>
		/// <param name="values">The list member's <c>Values</c>.</param>
		public static T[] ToArray<T>(IReadOnlyList<T> values)
		{
			int count = values != null ? values.Count : 0;
			if (count == 0)
			{
				return null;
			}
			T[] entries = new T[count];
			for (int i = 0; i < count; i++)
			{
				entries[i] = values[i];
			}
			return entries;
		}

		/// <summary>Mixes one field into a checksum: its four bytes, lowest first (FNV-1a).</summary>
		/// <param name="checksum">The checksum so far (<see cref="ChecksumBasis"/> for the first field).</param>
		/// <param name="value">The field.</param>
		public static uint Mix(uint checksum, int value)
		{
			unchecked
			{
				uint bits = (uint)value;
				checksum = (checksum ^ (bits & 0xFFu)) * ChecksumPrime;
				checksum = (checksum ^ ((bits >> 8) & 0xFFu)) * ChecksumPrime;
				checksum = (checksum ^ ((bits >> 16) & 0xFFu)) * ChecksumPrime;
				checksum = (checksum ^ (bits >> 24)) * ChecksumPrime;
				return checksum;
			}
		}

		/// <summary><see cref="Mix(uint, int)"/> for an unsigned field.</summary>
		public static uint Mix(uint checksum, uint value) => Mix(checksum, unchecked((int)value));

		/// <summary><see cref="Mix(uint, int)"/> for a long field: its low half, then its high half.</summary>
		public static uint Mix(uint checksum, long value) => Mix(Mix(checksum, unchecked((int)value)), unchecked((int)(value >> 32)));
	}
}
