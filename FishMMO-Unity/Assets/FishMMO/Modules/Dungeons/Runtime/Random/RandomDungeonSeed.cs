using System;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>When a random dungeon changes. Stored by number: append, never renumber.</summary>
	public enum RandomDungeonSeedRule : byte
	{
		/// <summary>Every run is another dungeon.</summary>
		EveryRun = 0,
		/// <summary>Another dungeon each day (UTC), the same one for everybody that day.</summary>
		Daily = 1,
		/// <summary>Always the same dungeon.</summary>
		Fixed = 2,
	}

	/// <summary>
	/// The seed a run of a random dungeon is made from. Only the server picks one, when it opens the instance; a client is told.
	/// </summary>
	public static class RandomDungeonSeed
	{
		private const ulong DaySalt = 0x446179UL, ChoiceSalt = 0x43686F696365UL, NextSalt = 0x4E657874UL;

		/// <param name="own">The design's own number: two designs never share a day's dungeon.</param>
		/// <param name="utcNow">Now, UTC.</param>
		/// <param name="fresh">A number nobody can guess, for a new dungeon every run.</param>
		public static ulong Pick(RandomDungeonSeedRule rule, ulong own, DateTime utcNow, ulong fresh)
		{
			switch (rule)
			{
				case RandomDungeonSeedRule.Fixed:
					return own;
				case RandomDungeonSeedRule.Daily:
					return DungeonRandom.Mix(DungeonRandom.Mix(own, DaySalt), (ulong)(utcNow.Ticks / TimeSpan.TicksPerDay));
				default:
					return DungeonRandom.Mix(own, fresh);
			}
		}

		/// <summary>The seed that decides which of a design's variants a run is.</summary>
		public static ulong ForChoice(ulong seed) => DungeonRandom.Mix(seed, ChoiceSalt);

		/// <summary>The seed to use when one gives no dungeon that can be finished: worked out from it alone.</summary>
		public static ulong Next(ulong seed) => DungeonRandom.Mix(seed, NextSalt);

		/// <summary>A number for a name, the same on every machine (FNV-1a).</summary>
		public static uint Named(string name)
		{
			uint hash = 2166136261u;
			foreach (char c in name ?? string.Empty)
			{
				hash = unchecked((hash ^ c) * 16777619u);
			}
			return hash == 0u ? 1u : hash;
		}
	}
}
