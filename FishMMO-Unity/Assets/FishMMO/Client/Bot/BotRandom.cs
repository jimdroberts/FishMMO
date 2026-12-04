namespace FishMMO.Bot
{
	/// <summary>
	/// The bot's random numbers: a small deterministic generator (xorshift64*, seeded through SplitMix64), so a seed
	/// gives the same sequence on every machine and every run. Not UnityEngine.Random, which is shared process state.
	/// </summary>
	/// <remarks>A struct with no allocation; copy it and both copies continue the same sequence independently.</remarks>
	public struct BotRandom
	{
		private ulong state;

		/// <summary>A generator for <paramref name="seed"/>. Every seed, zero included, gives a usable state.</summary>
		public BotRandom(int seed)
		{
			// SplitMix64 spreads close seeds (bot 1, bot 2) into unrelated states and never yields zero here.
			ulong z = (ulong)(uint)seed + 0x9E3779B97F4A7C15UL;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			z ^= z >> 31;
			state = z == 0 ? 0x2545F4914F6CDD1DUL : z;
		}

		/// <summary>The next 32 random bits.</summary>
		public uint NextUInt()
		{
			state ^= state >> 12;
			state ^= state << 25;
			state ^= state >> 27;
			return (uint)((state * 0x2545F4914F6CDD1DUL) >> 32);
		}

		/// <summary>A float in [0, 1).</summary>
		public float NextFloat()
		{
			return (NextUInt() >> 8) * (1f / 16777216f);
		}

		/// <summary>A float in [<paramref name="min"/>, <paramref name="max"/>).</summary>
		public float Range(float min, float max)
		{
			return min + (max - min) * NextFloat();
		}

		/// <summary>An int in [0, <paramref name="count"/>); 0 when the count is not positive.</summary>
		public int Next(int count)
		{
			return count <= 0 ? 0 : (int)(NextUInt() % (uint)count);
		}

		/// <summary>True with probability <paramref name="probability"/>.</summary>
		public bool Chance(float probability)
		{
			return NextFloat() < probability;
		}
	}
}
