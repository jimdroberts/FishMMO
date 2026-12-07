using System;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the server's CharacterReconcileData writes cost on the wire: full snapshots against deltas, and each delta's
	/// bytes by section. A diagnostic for the scene server's simulate report; counters only, never read by the simulation.
	/// </summary>
	public static class ReconcileWireStats
	{
		/// <summary>The sections of a delta reconcile, in the order they are written.</summary>
		public enum Section
		{
			Header,
			Motor,
			Ability,
			Resources,
			Flags,
			Cooldowns,
			Buffs,
			Rng,
			Attributes,
			Equipment,
			ChargedHold,
			Exposure,
		}

		/// <summary>Number of <see cref="Section"/> values.</summary>
		public const int SectionCount = (int)Section.Exposure + 1;

		/// <summary>One thread's counters: reconciles are encoded on several job workers at once, and each adds to its own.</summary>
		private sealed class Counters
		{
			public long FullCount, FullBytes, DeltaCount, DeltaBytes;
			public readonly long[] SectionBytes = new long[SectionCount];
		}

		[ThreadStatic]
		private static Counters own;
		private static readonly List<Counters> all = new List<Counters>();

		private static Counters Own => own ?? MakeOwn();

		private static Counters MakeOwn()
		{
			var made = new Counters();
			lock (all)
			{
				all.Add(made);
			}
			own = made;
			return made;
		}

		/// <summary>
		/// Above zero while this thread serializes a reconcile for something other than the wire (the quiet-reconcile
		/// comparison), so that write is not counted as sent.
		/// </summary>
		[ThreadStatic]
		public static int NotOnTheWire;

		/// <summary>One full snapshot of <paramref name="bytes"/> bytes was written.</summary>
		public static void AddFull(int bytes)
		{
			if (NotOnTheWire > 0)
			{
				return;
			}
			Counters counters = Own;
			counters.FullCount++;
			counters.FullBytes += bytes;
		}

		/// <summary>One delta of <paramref name="bytes"/> bytes was written.</summary>
		public static void AddDelta(int bytes)
		{
			Counters counters = Own;
			counters.DeltaCount++;
			counters.DeltaBytes += bytes;
		}

		/// <summary><paramref name="bytes"/> of a delta went to <paramref name="section"/>.</summary>
		public static void AddSection(Section section, int bytes)
		{
			Own.SectionBytes[(int)section] += bytes;
		}

		/// <summary>A copy of the counters, to subtract from a later one.</summary>
		public struct Snapshot
		{
			public long FullCount, FullBytes, DeltaCount, DeltaBytes;
			public long[] SectionBytes;
		}

		/// <summary>The counters now.</summary>
		public static Snapshot Take()
		{
			var total = new Snapshot { SectionBytes = new long[SectionCount] };
			lock (all)
			{
				foreach (Counters counters in all)
				{
					total.FullCount += counters.FullCount;
					total.FullBytes += counters.FullBytes;
					total.DeltaCount += counters.DeltaCount;
					total.DeltaBytes += counters.DeltaBytes;
					for (int i = 0; i < SectionCount; ++i)
					{
						total.SectionBytes[i] += counters.SectionBytes[i];
					}
				}
			}
			return total;
		}
	}
}
