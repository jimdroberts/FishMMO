using System.Collections.Generic;
using FishMMO.Bot;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The race and starting location a bot's character is created with: named ones win, otherwise the seed chooses over
	/// sorted options, so the choice does not depend on the order templates loaded in.
	/// </summary>
	[TestFixture]
	public class BotCharacterPlanTests
	{
		private static BotRaceOption Race(int id, string name, params string[] spawners)
		{
			var race = new BotRaceOption { RaceTemplateID = id, Name = name };
			foreach (string spawner in spawners)
			{
				race.Spawns.Add(new BotSpawnOption { SceneName = "Scene " + spawner, SpawnerName = spawner });
			}
			return race;
		}

		private static List<BotRaceOption> Races() => new List<BotRaceOption>
		{
			Race(30, "Elf", "Grove", "Harbour"),
			Race(10, "Human", "Gate", "Harbour", "Mill"),
			Race(20, "Dwarf"),
		};

		[Test]
		public void TheSameSeed_ChoosesTheSame_WhateverTheOrder()
		{
			List<BotRaceOption> forward = Races();
			List<BotRaceOption> backward = Races();
			backward.Reverse();
			backward[0].Spawns.Reverse();
			var genders = new HashSet<CharacterGender>();
			for (int seed = 0; seed < 50; ++seed)
			{
				LogAssert.IsTrue(BotCharacterPlan.TryChoose(forward, null, null, seed, out BotCharacterChoice a, out string error), error);
				LogAssert.IsTrue(BotCharacterPlan.TryChoose(backward, null, null, seed, out BotCharacterChoice b, out error), error);
				LogAssert.AreEqual(a.RaceTemplateID, b.RaceTemplateID, $"seed {seed}: race");
				LogAssert.AreEqual(a.Spawn.SpawnerName, b.Spawn.SpawnerName, $"seed {seed}: start");
				LogAssert.AreNotEqual(20, a.RaceTemplateID, "a race with nowhere to start is never chosen");
				LogAssert.AreEqual(0, a.ModelIndex);
				LogAssert.AreEqual(a.Gender, b.Gender, $"seed {seed}: gender");
				LogAssert.IsTrue(a.Gender == CharacterGender.Male || a.Gender == CharacterGender.Female, "the server refuses any other");
				LogAssert.AreEqual(a.Features, b.Features, $"seed {seed}: body and face");
				LogAssert.IsTrue(a.Features.IsValid, "the server refuses any other");
				genders.Add(a.Gender);
			}
			LogAssert.AreEqual(2, genders.Count, "both are drawn");
		}

		[Test]
		public void NamedChoices_Win_AndAreCaseInsensitive()
		{
			LogAssert.IsTrue(BotCharacterPlan.TryChoose(Races(), "human", "mill", 3, out BotCharacterChoice choice, out string error), error);
			LogAssert.AreEqual(10, choice.RaceTemplateID);
			LogAssert.AreEqual("Mill", choice.Spawn.SpawnerName);
			LogAssert.AreEqual("Scene Mill", choice.Spawn.SceneName);
		}

		[Test]
		public void ImpossibleChoices_SayWhy()
		{
			LogAssert.IsFalse(BotCharacterPlan.TryChoose(Races(), "Dwarf", null, 1, out _, out string error), "no start for that race");
			LogAssert.IsFalse(string.IsNullOrEmpty(error));
			LogAssert.IsFalse(BotCharacterPlan.TryChoose(Races(), "Elf", "Mill", 1, out _, out error), "a start the race may not use");
			LogAssert.IsFalse(BotCharacterPlan.TryChoose(new List<BotRaceOption>(), null, null, 1, out _, out error), "nothing loaded");
			LogAssert.IsFalse(BotCharacterPlan.TryChoose(null, null, null, 1, out _, out error));
		}
	}
}
