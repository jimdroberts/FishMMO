using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The generator's own random numbers (SplitMix64), so a seed gives the same dungeon on every machine and version of .NET.</summary>
	public sealed class DungeonRandom
	{
		private ulong state;

		public DungeonRandom(ulong seed)
		{
			state = seed;
		}

		/// <summary>A seed for a named part of a dungeon: parts drawn from their own seeds do not move when another part changes.</summary>
		public static ulong Mix(ulong seed, ulong salt)
		{
			ulong z = seed + salt * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			return z ^ (z >> 31);
		}

		public ulong NextULong()
		{
			state += 0x9E3779B97F4A7C15UL;
			ulong z = state;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			return z ^ (z >> 31);
		}

		/// <summary>From 0 up to, not including, 1.</summary>
		public float Value() => (NextULong() >> 40) / 16777216f;

		/// <summary>From <paramref name="min"/> up to, not including, <paramref name="max"/>.</summary>
		public float Range(float min, float max) => min + (max - min) * Value();

		/// <summary>From <paramref name="min"/> to <paramref name="max"/>, both included.</summary>
		public int Range(int min, int max) => max <= min ? min : min + (int)(NextULong() % (ulong)(max - min + 1));

		public bool Chance(float chance) => Value() < chance;

		public T Pick<T>(IReadOnlyList<T> list) => list[Range(0, list.Count - 1)];

		public void Shuffle<T>(IList<T> list)
		{
			for (int i = list.Count - 1; i > 0; i--)
			{
				int j = Range(0, i);
				(list[i], list[j]) = (list[j], list[i]);
			}
		}
	}
}
