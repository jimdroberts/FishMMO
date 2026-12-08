using System.Collections;
using FishMMO.Shared;
using FishMMO.TestHarness;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests.PlayMode
{
	/// <summary>
	/// The same scripted fight run twice: every hit, heal, buff, death, position and byte sent must be the same. What any
	/// change to how the server works through a fight is judged by.
	/// </summary>
	public class FightReplayPlayModeTests
	{
		private GameObject host;
		private FightReplay replay;

		[UnityTearDown]
		public IEnumerator TearDownHost()
		{
			yield return End();
		}

		private IEnumerator End()
		{
			replay?.Shutdown();
			replay = null;
			if (host != null)
			{
				Object.Destroy(host);
				host = null;
			}
			yield return null;
			yield return null;
		}

		private IEnumerator Fight(FightReplay.Settings settings, System.Action<FightTranscript> done)
		{
			var manifest = UnityEditor.AssetDatabase.LoadAssetAtPath<CombatSimManifest>("Assets/FishMMO/Tests/TestHarness/Combat/CombatSimManifest.asset");
			Assert.IsNotNull(manifest, "the combat simulation's manifest");
			host = new GameObject("FightReplayUnderTest");
			replay = new FightReplay();
			yield return replay.Run(manifest, host.transform, settings);
			Assert.IsNotNull(replay.Result, "the fight did not finish");
			done(replay.Result);
			yield return End();
		}

		private IEnumerator Twice(FightReplay.Settings settings)
		{
			FightTranscript first = null, second = null;
			yield return Fight(settings, t => first = t);
			Debug.Log($"[FightReplay] {settings.Copies} x {settings.PlayersPerCopy}: {first}");
			yield return Fight(settings, t => second = t);
			string difference = first.FirstDifference(second);
			Assert.IsNull(difference, difference);
			Assert.Greater(first.Count("damage"), 0, "nobody was hurt: " + first.EventList(0, 80));
		}

		[UnityTest]
		[Timeout(600000)]
		public IEnumerator TwoPlayers_TheSameFightTwice_IsTheSame()
		{
			yield return Twice(new FightReplay.Settings { Copies = 1, PlayersPerCopy = 2, Ticks = 900, Radius = 4f });
		}

		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator ThreeCopiesOfSixteen_TheSameFightTwice_IsTheSame()
		{
			yield return Twice(new FightReplay.Settings { Copies = 3, PlayersPerCopy = 16, Ticks = 900 });
		}

		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator ThreeCopiesOfForty_TheSameFightTwice_IsTheSame()
		{
			yield return Twice(new FightReplay.Settings { Copies = 3, PlayersPerCopy = 40, Ticks = 900, Radius = 15f });
		}

		private static FightReplay.Settings ToTheDeath() =>
			new FightReplay.Settings { Copies = 3, PlayersPerCopy = 40, Ticks = 900, Radius = 12f, Health = 12f, Live = true };

		/// <summary>With the live server's settings and players who die and rise again.</summary>
		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator LiveSettings_ToTheDeath_TheSameFightTwice_IsTheSame()
		{
			FightTranscript first = null, second = null;
			yield return Fight(ToTheDeath(), t => first = t);
			Debug.Log($"[FightReplay] live, to the death: {first}");
			yield return Fight(ToTheDeath(), t => second = t);
			string difference = first.FirstDifference(second);
			Assert.IsNull(difference, difference);
			Assert.Greater(first.Count("kill"), 0, "nobody died");
			Assert.Greater(first.Count("rise"), 0, "nobody rose again");
		}

		private static FightReplay.Settings WithMonsters(int copies) =>
			new FightReplay.Settings { Copies = copies, PlayersPerCopy = 16, NpcsPerCopy = 12, Ticks = 900, Radius = 12f, Health = 40f, Live = true };

		/// <summary>A fight with monsters that stood idle, or that nobody fought, would prove nothing.</summary>
		private static void AssertMonstersFought(FightTranscript fight)
		{
			int hurt = 0, hit = 0;
			foreach ((uint _, string text) in fight.Events[0])
			{
				// "damage defender attacker amount type"
				string[] words = text.Split(' ');
				if (words[0] == "damage")
				{
					hurt += words[1].Contains("npc") ? 1 : 0;
					hit += words[2].Contains("npc") ? 1 : 0;
				}
			}
			Debug.Log($"[FightReplay] monsters of copy 0: hurt {hurt} times, hit {hit} times");
			Assert.Greater(hurt, 0, "no monster was hurt");
			Assert.Greater(hit, 0, "no monster hurt anyone");
			float moved = (fight.States[0][16][0].Position - fight.States[0][16][120].Position).magnitude;
			Assert.Greater(moved, 0.5f, "the first monster never moved");
		}

		/// <summary>Players and monsters, with the live server's settings and brains.</summary>
		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator PlayersAndMonsters_TheSameFightTwice_IsTheSame()
		{
			FightTranscript first = null, second = null;
			yield return Fight(WithMonsters(3), t => first = t);
			Debug.Log($"[FightReplay] with monsters: {first}");
			yield return Fight(WithMonsters(3), t => second = t);
			string difference = first.FirstDifference(second);
			Assert.IsNull(difference, difference);
			AssertMonstersFought(first);
		}

		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator PlayersAndMonsters_WorkersOrMainThread_IsTheSame()
		{
			FightTranscript workers = null, main = null;
			FightReplay.Settings settings = WithMonsters(3);
			settings.Configure = _ => MotorStepBatch.WhileStepping = null;
			yield return Fight(settings, t => workers = t);
			settings.Workers = false;
			yield return Fight(settings, t => main = t);
			string difference = workers.FirstDifference(main);
			Assert.IsNull(difference, difference);
			Assert.Greater(workers.WorkerSteps, 10000L, "the workers stepped the motors");
			AssertMonstersFought(workers);
		}

		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator PlayersAndMonsters_ACopyAlone_FightsAsItDoesBesideTwoOthers()
		{
			for (int seed = 1; seed <= 3; seed++)
			{
				FightTranscript alone = null, beside = null;
				FightReplay.Settings settings = WithMonsters(1);
				settings.Seed = seed * 17;
				settings.SeeAtOnce = true;
				yield return Fight(settings, t => alone = t);
				settings.Copies = 3;
				yield return Fight(settings, t => beside = t);
				string difference = alone.FirstDifference(beside, 0, false);
				Assert.IsNull(difference, $"seed {settings.Seed}: {difference}");
				AssertMonstersFought(alone);
			}
		}

		/// <summary>The same work on the job workers and on the main thread: the same fight, and the same bytes.</summary>
		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator LiveSettings_WorkersOrMainThread_IsTheSame()
		{
			FightTranscript workers = null, main = null;
			FightReplay.Settings settings = ToTheDeath();
			// The timed observer pass runs inside a worker batch and after a main thread one: here after both, or a spawn is a tick apart.
			settings.Configure = _ => MotorStepBatch.WhileStepping = null;
			yield return Fight(settings, t => workers = t);
			settings.Workers = false;
			yield return Fight(settings, t => main = t);
			Assert.Greater(workers.WorkerSteps, 100000L, "the workers stepped the motors");
			Assert.AreEqual(0L, main.WorkerSteps, "the main thread stepped the motors");
			string difference = workers.FirstDifference(main);
			Assert.IsNull(difference, difference);
		}

		/// <summary>What happens in one copy of a scene does not depend on how many others run beside it.</summary>
		/// <remarks>
		/// Not what is sent: the visibility pass is spread over every viewer in the process, so who is ranked on which tick
		/// depends on the other copies.
		/// </remarks>
		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator ACopyAlone_FightsAsItDoesBesideTwoOthers()
		{
			FightTranscript alone = null, beside = null;
			yield return Fight(new FightReplay.Settings { Copies = 1, PlayersPerCopy = 16, Ticks = 900 }, t => alone = t);
			yield return Fight(new FightReplay.Settings { Copies = 3, PlayersPerCopy = 16, Ticks = 900 }, t => beside = t);
			string difference = alone.FirstDifference(beside, 0, false);
			Assert.IsNull(difference, difference);
		}

		/// <summary>The comparison itself: one player a tenth of a point of health short for one tick must show.</summary>
		[UnityTest]
		[Timeout(600000)]
		public IEnumerator ATinyChange_IsFound()
		{
			var settings = new FightReplay.Settings { Copies = 1, PlayersPerCopy = 2, Ticks = 200, Radius = 4f };
			FightTranscript plain = null, changed = null;
			yield return Fight(settings, t => plain = t);
			settings.NudgeHealthAtTick = 120u;
			yield return Fight(settings, t => changed = t);
			string difference = plain.FirstDifference(changed);
			Assert.IsNotNull(difference, "a changed fight passed as the same");
			StringAssert.Contains("player 0", difference);
		}
	}
}
