using System;
using System.Collections;
using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.TestHarness;
using FishNet.Managing.Transporting;
using FishNet.Object.Prediction;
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
				UnityEngine.Object.Destroy(host);
				host = null;
			}
			yield return null;
			yield return null;
		}

		private static CombatSimManifest Manifest()
		{
			var manifest = UnityEditor.AssetDatabase.LoadAssetAtPath<CombatSimManifest>("Assets/FishMMO/Tests/TestHarness/Combat/CombatSimManifest.asset");
			Assert.IsNotNull(manifest, "the combat simulation's manifest");
			return manifest;
		}

		private IEnumerator Fight(FightReplay.Settings settings, Action<FightTranscript> done)
		{
			CombatSimManifest manifest = Manifest();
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

		/// <summary>
		/// The fight to the death timed in seconds rather than ticks, at three seeds (or FISHMMO_FIGHT_SEEDS): run once as it is and once with
		/// <see cref="SimServer.TickRateVariable"/> set to compare what a tick rate does to the fighting. Asserts only that
		/// blows landed; the counts are written to the log.
		/// </summary>
		[UnityTest]
		[Timeout(1800000)]
		public IEnumerator LiveSettings_ToTheDeath_ThirtySeconds_CountsLogged()
		{
			int rate = SimServer.TickRateOverride != 0 ? SimServer.TickRateOverride : 30;
			// FISHMMO_FIGHT_SEEDS runs more of them, for a closer comparison.
			int seeds = int.TryParse(Environment.GetEnvironmentVariable("FISHMMO_FIGHT_SEEDS"), out int asked) && asked > 0 ? asked : 3;
			for (int seed = 1; seed <= seeds; seed++)
			{
				FightReplay.Settings settings = ToTheDeath();
				settings.Seed = seed;
				settings.Ticks = 30 * rate;
				// 0.67 to 2 seconds between one player's casts, as 20 to 60 ticks are at 30 Hz.
				settings.CastEveryFrom = Mathf.RoundToInt(rate * 2f / 3f);
				settings.CastEveryTo = 2 * rate;
				host = new GameObject("FightReplayUnderTest");
				replay = new FightReplay();
				yield return replay.Run(Manifest(), host.transform, settings);
				FightTranscript fight = replay.Result;
				Assert.IsNotNull(fight, "the fight did not finish");
				var swings = new System.Text.StringBuilder();
				foreach (FightReplay.MeleeSwing swing in replay.Swings)
				{
					swings.Append($"\n[Swing] {rate} {seed} {swing.Ability.Replace(' ', '_')} {swing.Distance:F3} {swing.DistanceAtEnd:F3} {swing.Angle:F1} {swing.End.Replace(' ', '_')}");
				}
				int swingCount = replay.Swings.Count;
				// Metres a player covers on the ground per second, over every recorded tick: walking and standing alike.
				double metres = 0d;
				long steps = 0;
				foreach (List<FightTranscript.PlayerState>[] copy in fight.States)
				{
					foreach (List<FightTranscript.PlayerState> states in copy)
					{
						for (int i = 1; states != null && i < states.Count; i++)
						{
							Vector3 step = states[i].Position - states[i - 1].Position;
							step.y = 0f;
							// A rise or a change of copy moves a player far in one tick: not walking.
							if (step.sqrMagnitude < 1f)
							{
								metres += step.magnitude;
								steps++;
							}
						}
					}
				}
				Debug.Log($"[FightReplay] {rate} Hz, seed {seed}, ground speed {(steps > 0 ? metres / steps * rate : 0d):F3} m/s over {steps} steps");
				yield return End();
				Debug.Log($"[FightReplay] {rate} Hz, seed {seed}, {swingCount} swings:{swings}");
				Debug.Log($"[FightReplay] {rate} Hz, seed {seed}, 30 s to the death: {fight}");
				Debug.Log($"[FightReplay] {rate} Hz, seed {seed}, by ability:{ByAbility(fight)}");
				Assert.Greater(fight.Count("damage"), 0, "nobody was hurt");
			}
		}

		private static readonly System.Text.RegularExpressions.Regex AbilityName =
			new System.Text.RegularExpressions.Regex(@"^\S+ (.+?) #\d+");

		/// <summary>How each ability's objects ended, over every copy: "ability|kind count" lines.</summary>
		private static string ByAbility(FightTranscript fight)
		{
			string[] kinds = { "launch", "fork", "strike", "scenery", "flew past", "shielded", "removed" };
			var counts = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
			foreach (List<FightTranscript.Record> events in fight.Events)
			{
				foreach (FightTranscript.Record record in events)
				{
					int kind = Array.IndexOf(kinds, record.Kind);
					if (kind < 0 || record.Text == null)
					{
						continue;
					}
					System.Text.RegularExpressions.Match match = AbilityName.Match(record.Text);
					if (!match.Success)
					{
						continue;
					}
					if (!counts.TryGetValue(match.Groups[1].Value, out int[] row))
					{
						counts[match.Groups[1].Value] = row = new int[kinds.Length];
					}
					row[kind]++;
				}
			}
			var text = new System.Text.StringBuilder();
			foreach (KeyValuePair<string, int[]> entry in counts)
			{
				text.Append($"\n    {entry.Key}|");
				for (int i = 0; i < kinds.Length; i++)
				{
					text.Append($"{kinds[i]} {entry.Value[i]};");
				}
			}
			return text.ToString();
		}

		private static FightReplay.Settings WithMonsters(int copies) =>
			new FightReplay.Settings { Copies = copies, PlayersPerCopy = 16, NpcsPerCopy = 12, Ticks = 900, Radius = 12f, Health = 40f, Live = true };

		/// <summary>A fight with monsters that stood idle, or that nobody fought, would prove nothing.</summary>
		private static void AssertMonstersFought(FightTranscript fight)
		{
			int hurt = 0, hit = 0;
			foreach (FightTranscript.Record record in fight.Events[0])
			{
				if (record.Kind == "damage")
				{
					// "defender attacker amount type"
					string[] words = record.Text.Split(' ');
					hurt += words[0].Contains("npc") ? 1 : 0;
					hit += words[1].Contains("npc") ? 1 : 0;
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
			StringAssert.Contains("First difference: tick 120, copy 0, player 0, health", difference);
		}

		// ── Scripted scenes ─────────────────────────────────────────────────────────

		/// <summary>The drills as the live server would run them: live settings, copies of one scene file, compressed packets.</summary>
		private static FightReplay.Settings Drills(FightDrill[] drills, int copies) => new FightReplay.Settings
		{
			Copies = copies,
			PlayersPerCopy = FightDrill.Team,
			Drills = drills,
			Live = true,
			SharedScenery = true,
			Compress = true,
		};

		/// <summary>Everything the scripts say must happen happened, in every copy or not at all; and what else did is written to the log.</summary>
		private static void AssertDrillsDidTheirPart(FightTranscript fight, FightDrill[] drills, int copies)
		{
			var text = new System.Text.StringBuilder("[FightReplay] counted, not asserted:");
			var failed = new System.Text.StringBuilder();
			foreach (FightDrill drill in drills)
			{
				foreach (string kind in drill.Counted)
				{
					text.Append($"\n    {drill.Name}: {kind} {fight.Count(drill.Name + "/" + kind)}");
				}
				bool held = true;
				foreach (FightDrill.Expectation expected in drill.Expected)
				{
					int count = fight.Count(drill.Name + "/" + expected.Kind);
					bool enough = count >= expected.Least * copies, few = expected.Most == int.MaxValue || count <= expected.Most * copies;
					if (!enough || !few)
					{
						held = false;
						string most = expected.Most == int.MaxValue ? "" : $" and at most {expected.Most * copies}";
						failed.Append($"{drill.Name}: {count} of \"{expected.Kind}\" in {copies} copies, not at least {expected.Least * copies}{most}.\n");
					}
				}
				if (!held)
				{
					failed.Append($"  What happened in it in copy 0:{fight.DrillList(0, drill.Name)}\n");
				}
			}
			Debug.Log(text.ToString());
			Assert.AreEqual(0, failed.Length, failed.ToString());
		}

		/// <summary>One copy, once: the scripts do what they say. The quickest look at every ability the other tests rely on.</summary>
		[UnityTest]
		[Timeout(600000)]
		public IEnumerator Drills_EachDoesItsPart()
		{
			FightDrill[] drills = FightDrill.All();
			FightTranscript fight = null;
			yield return Fight(Drills(drills, 1), t => fight = t);
			Debug.Log($"[FightReplay] drills: {fight}");
			AssertDrillsDidTheirPart(fight, drills, 1);
			Assert.AreEqual(1, fight.Count("leave") - fight.Count("goings/leave"), "the visitor went again");
			Assert.AreEqual(1, fight.Count("join") - fight.Count("goings/join"), "the player who changed copy came in to the next");
		}

		/// <summary>Three copies of one scene file, each at another drill, with players leaving, coming back and changing copy.</summary>
		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator Drills_TheSameTwice_IsTheSame()
		{
			FightDrill[] drills = FightDrill.All();
			FightTranscript first = null, second = null;
			yield return Fight(Drills(drills, 3), t => first = t);
			Debug.Log($"[FightReplay] drills in three copies: {first}");
			yield return Fight(Drills(drills, 3), t => second = t);
			string difference = first.FirstDifference(second);
			Assert.IsNull(difference, difference);
			AssertDrillsDidTheirPart(first, drills, 3);
		}

		/// <summary>
		/// The live server has nothing listening to the buffs' ticks, and then skips the steps in which no buff has anything to
		/// do. With a listener it takes every one of them: the same buffs, and the same bytes.
		/// </summary>
		[UnityTest]
		[Timeout(600000)]
		public IEnumerator BuffTicks_HeardOrNot_IsTheSame()
		{
			FightDrill[] drills = FightDrill.WithBuffs();
			FightReplay.Settings settings = Drills(drills, 2);
			FightTranscript quiet = null, heard = null;
			yield return Fight(settings, t => quiet = t);
			settings.HearBuffTicks = true;
			yield return Fight(settings, t => heard = t);
			string difference = quiet.FirstDifference(heard);
			Assert.IsNull(difference, difference);
			AssertDrillsDidTheirPart(quiet, drills, 2);
		}

		// ── Monsters and a patrol on shared ground ──────────────────────────────────

		private const int Riders = 3;

		private static FightReplay.Settings WithPatrol()
		{
			FightReplay.Settings settings = WithMonsters(3);
			settings.NpcsPerCopy += Riders;
			settings.PatrolRiders = Riders;
			settings.SharedScenery = true;
			settings.Compress = true;
			return settings;
		}

		/// <summary>Monsters, hills, baked props and a perimeter patrol in copies that share one static collision world.</summary>
		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator MonstersAndAPatrol_OnSharedGround_TheSameFightTwice_IsTheSame()
		{
			FightTranscript first = null, second = null;
			yield return Fight(WithPatrol(), t => first = t);
			Debug.Log($"[FightReplay] with a patrol, on shared ground: {first}");
			yield return Fight(WithPatrol(), t => second = t);
			string difference = first.FirstDifference(second);
			Assert.IsNull(difference, difference);
			Assert.Greater(first.Count("patrol steps"), 0, "nobody patrolled");
			Assert.Greater(first.Count("damage"), 0, "nobody was hurt");
		}

		// ── Switches that must change nothing ───────────────────────────────────────

		/// <summary>
		/// Every way of doing the same work that can be turned on and off, by name: one line each. The same fights are run with
		/// the first values and with the second, and must come out the same to the last byte.
		/// </summary>
		/// <remarks>A switch this assembly cannot name: <c>FightSwitch.Hidden("Namespace.Type", "Member", false, true)</c>.</remarks>
		private static readonly Dictionary<string, Func<FightSwitch[]>> Switches = new Dictionary<string, Func<FightSwitch[]>>
		{
			["StandInBodies"] = () => new[] { FightSwitch.Of("RewoundBodies.Enabled", () => RewoundBodies.Enabled, on => RewoundBodies.Enabled = on, true, false) },
			["JobWorkers"] = () => new[]
			{
				FightSwitch.Of("MotorStepBatch.Mode", () => MotorStepBatch.Mode, mode => MotorStepBatch.Mode = mode, MotorStepMode.Parallel, MotorStepMode.Batched),
				FightSwitch.Of("MotorStepBatch.StartEvery", () => MotorStepBatch.StartEvery, every => MotorStepBatch.StartEvery = every, 4, 0),
				FightSwitch.Of("ReconcileEncodeBatch.StartEvery", () => ReconcileEncodeBatch.StartEvery, every => ReconcileEncodeBatch.StartEvery = every, 4, 0),
				FightSwitch.Of("TransportManager.PrepareOutgoingMinimum", () => TransportManager.PrepareOutgoingMinimum, least => TransportManager.PrepareOutgoingMinimum = least, 1, 0),
			},
			["CastsCounted"] = () => new[] { SplitCasts() },
			["CastsPlannedAhead"] = () => new[]
			{
				SplitCasts(),
				FightSwitch.Of("AbilityPlanPass.Enabled", () => AbilityPlanPass.Enabled, on => AbilityPlanPass.Enabled = on, false, true),
				OnWorkers(),
				FightSwitch.Of("PlayerCopyPasses.ParallelMinimum", () => PlayerCopyPasses.ParallelMinimum, least => PlayerCopyPasses.ParallelMinimum = least, 32, 1),
			},
			["SweepsAskedFirst"] = () => new[]
			{
				FightSwitch.Of("AbilityObjectSweep.Pretest", () => AbilityObjectSweep.Pretest, mode => AbilityObjectSweep.Pretest = mode, AbilitySweepPretest.Off, AbilitySweepPretest.On),
			},
			["SweepStandInsMet"] = () => new[]
			{
				FightSwitch.Of("RewoundBodies.SweepStandIns", () => RewoundBodies.SweepStandIns, mode => RewoundBodies.SweepStandIns = mode, SweepStandInMode.All, SweepStandInMode.MeetOnly),
			},
			["PlayersByCopy"] = () => new[] { FightSwitch.Of("PlayerWalk.Order", () => PlayerWalk.Order, order => PlayerWalk.Order = order, PlayerWalkOrder.Joined, PlayerWalkOrder.ByCopy) },
			["PlayerTickRows"] = () => new[] { PlayerRows(PlayerTickRowsMode.On) },
			["PlayerTickRowsByCopy"] = () => new[]
			{
				PlayerRows(PlayerTickRowsMode.On),
				FightSwitch.Of("PlayerWalk.Order", () => PlayerWalk.Order, order => PlayerWalk.Order = order, PlayerWalkOrder.ByCopy, PlayerWalkOrder.ByCopy),
			},
			["ReconcilesHeld"] = () => new[]
			{
				FightSwitch.Of("CharacterPredictionController.HoldReconciles", () => CharacterPredictionController.HoldReconciles, on => CharacterPredictionController.HoldReconciles = on, false, true),
			},
			["FramesEncodedOnWorkers"] = () => new[]
			{
				FightSwitch.Of("NetworkTransformFrames.EncodeOnWorkers", () => FishNet.Component.Transforming.NetworkTransformFrames.EncodeOnWorkers,
					on => FishNet.Component.Transforming.NetworkTransformFrames.EncodeOnWorkers = on, false, true),
				FightSwitch.Of("NetworkTransformFrames.EncodeMinimumConnections", () => FishNet.Component.Transforming.NetworkTransformFrames.EncodeMinimumConnections,
					least => FishNet.Component.Transforming.NetworkTransformFrames.EncodeMinimumConnections = least, 1, 1),
			},
			["TimedObserversReadOnce"] = () => new[]
			{
				FightSwitch.Of("ServerObjects.CacheTimedPassReads", () => FishNet.Managing.Server.ServerObjects.CacheTimedPassReads,
					on => FishNet.Managing.Server.ServerObjects.CacheTimedPassReads = on, false, true),
			},
			["RankingSetsIntervals"] = () => new[]
			{
				FightSwitch.Of("ObserverStreamingRegistry.ApplyLimitsOnWorkers", () => ObserverStreamingRegistry.ApplyLimitsOnWorkers,
					on => ObserverStreamingRegistry.ApplyLimitsOnWorkers = on, false, true),
				FightSwitch.Of("ObserverStreamingPolicy.ParallelRankingMinimumViewers", () => ObserverStreamingPolicy.ParallelRankingMinimumViewers,
					least => ObserverStreamingPolicy.ParallelRankingMinimumViewers = least, 1, 1),
			},
			["ResourcePushesWait"] = () => new[]
			{
				FightSwitch.Of("CharacterAttributeController.HeldResourcePushes", () => CharacterAttributeController.HeldResourcePushes,
					mode => CharacterAttributeController.HeldResourcePushes = mode, HeldResourcePushMode.EveryTick, HeldResourcePushMode.Wait),
			},
			["StatesToWrittenOnly"] = () => new[] { StatesToWrittenOnly() },
			["ReconcilePartsKept"] = () => new[] { ReconcilePartsKept() },
			["ReportsWhileOneMayRide"] = () => new[] { ReportsWhileOneMayRide() },
			["ResourceScansCutShort"] = () => new[] { ResourceScansCutShort() },
			["ReconcileRows"] = () => new[] { StatesToWrittenOnly(), ReconcilePartsKept(), ReportsWhileOneMayRide(), ResourceScansCutShort() },
			["CombatTicksPosted"] = () => new[] { CombatTicks(CombatTickRun.CopiesOnMain) },
			["CombatTicksOnWorkers"] = () => new[] { CombatTicks(CombatTickRun.CopiesOnWorkers) },
			// Both fights step physics as the live server does; only there are characters kept out of contact pairs.
			["CharacterContactsDropped"] = () => new[] { FightReplay.SyncOnlyPhysics(), CharacterContactsAre(CharacterContactMode.Dropped) },
			["RepeatedRegionHits"] = () => new[] { RepeatedRegionHits(FishNet.Component.Prediction.NetworkCollider.RepeatedHitsMode.On) },
			// The players' weather exposure samples worked out on the workers after the motors (a fight with no weather declines them all).
			["WeatherOnWorkers"] = () => new[] { WeatherSampledOnWorkers(WeatherOnWorkersMode.On) },
			[KernelCheckRow] = () => new[]
			{
				FightSwitch.Of("MotorStepBatch.Mode", () => MotorStepBatch.Mode, mode => MotorStepBatch.Mode = mode, MotorStepMode.Parallel, MotorStepMode.Parallel),
				FightSwitch.Of("MotorKernelBatch.Mode", () => MotorKernelBatch.Mode, mode => MotorKernelBatch.Mode = mode, MotorKernelMode.Off, MotorKernelMode.Check),
			},
		};

		private static FightSwitch CharacterContactsAre(CharacterContactMode second) => FightSwitch.Of("CharacterContacts.Mode",
			() => CharacterContacts.Mode, mode => CharacterContacts.Mode = mode, CharacterContactMode.Kept, second);

		private static FightSwitch RepeatedRegionHits(FishNet.Component.Prediction.NetworkCollider.RepeatedHitsMode second) =>
			FightSwitch.Of("NetworkCollider.RepeatedHits", () => FishNet.Component.Prediction.NetworkCollider.RepeatedHits,
				mode => FishNet.Component.Prediction.NetworkCollider.RepeatedHits = mode, FishNet.Component.Prediction.NetworkCollider.RepeatedHitsMode.Off, second);

		/// <summary>
		/// Characters kept out of contact pairs are found where they stand by every query a check asks through a whole fight
		/// on the live server's physics step, and a region's overlap kept without reading its hits is kept by the full check too.
		/// </summary>
		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator CharactersOutOfContactPairs_AreFound_ThroughAFight()
		{
			long asked = CharacterContacts.Checked, missed = CharacterContacts.Missed;
			long regions = FishNet.Component.Prediction.NetworkCollider.RepeatedHitsChecked;
			long regionsWrong = FishNet.Component.Prediction.NetworkCollider.RepeatedHitsWrong;
			FightReplay.Settings settings = Drills(FightDrill.All(), 3);
			settings.Switches = new[]
			{
				FightReplay.SyncOnlyPhysics(),
				FightSwitch.Of("CharacterContacts.Mode", () => CharacterContacts.Mode, mode => CharacterContacts.Mode = mode, CharacterContactMode.Check, CharacterContactMode.Check),
				RepeatedRegionHits(FishNet.Component.Prediction.NetworkCollider.RepeatedHitsMode.Check),
			};
			yield return Fight(settings, _ => { });
			Assert.AreEqual(0L, CharacterContacts.Missed - missed, "characters a query did not find where they stood");
			Assert.Greater(CharacterContacts.Checked - asked, 100L, "characters asked for");
			Assert.AreEqual(0L, FishNet.Component.Prediction.NetworkCollider.RepeatedHitsWrong - regionsWrong, "region sets the ids said would stay that the full check did not keep");
			Debug.Log($"[FightReplay] region overlaps that found what they found the tick before: {FishNet.Component.Prediction.NetworkCollider.RepeatedHitsChecked - regions}");
		}

		private static FightSwitch StatesToWrittenOnly() => FightSwitch.Of("PredictionManager.SendWrittenStatesOnly",
			() => FishNet.Managing.Predicting.PredictionManager.SendWrittenStatesOnly,
			on => FishNet.Managing.Predicting.PredictionManager.SendWrittenStatesOnly = on, false, true);

		private static FightSwitch ReconcilePartsKept() => FightSwitch.Of("CharacterPredictionController.ReconcileParts",
			() => CharacterPredictionController.ReconcileParts, mode => CharacterPredictionController.ReconcileParts = mode,
			KeptReconcileParts.Off, KeptReconcileParts.On);

		private static FightSwitch ReportsWhileOneMayRide() => FightSwitch.Of("CharacterPredictionController.ReconcileReports",
			() => CharacterPredictionController.ReconcileReports, asking => CharacterPredictionController.ReconcileReports = asking,
			ReconcileReportAsking.EveryTick, ReconcileReportAsking.WhileOneMayRide);

		private static FightSwitch ResourceScansCutShort() => FightSwitch.Of("CharacterAttributeController.ResourceScanQuickOut",
			() => CharacterAttributeController.ResourceScanQuickOut, mode => CharacterAttributeController.ResourceScanQuickOut = mode,
			ResourceScanQuickOutMode.Off, ResourceScanQuickOutMode.On);

		private static FightSwitch WeatherSampledOnWorkers(WeatherOnWorkersMode second) => FightSwitch.Of("WeatherExposureWorkers.Mode",
			() => WeatherExposureWorkers.Mode, mode => WeatherExposureWorkers.Mode = mode, WeatherOnWorkersMode.Off, second);

		private static FightSwitch PlayerRows(PlayerTickRowsMode second) => FightSwitch.Of("PlayerWalk.Rows", () => PlayerWalk.Rows,
			mode => PlayerWalk.Rows = mode, PlayerTickRowsMode.Off, second);

		private static FightSwitch SplitCasts() => FightSwitch.Of("AbilityController.StepSplit", () => AbilityController.StepSplit,
			split => AbilityController.StepSplit = split, AbilityStepSplit.Off, AbilityStepSplit.On);

		private static FightSwitch OnWorkers() => FightSwitch.Of("PlayerCopyPasses.Mode", () => PlayerCopyPasses.Mode,
			mode => PlayerCopyPasses.Mode = mode, CopyPassMode.Main, CopyPassMode.Parallel);

		private static FightSwitch CombatTicks(CombatTickRun second) => FightSwitch.Of("CharacterDamageController.CombatTickRun",
			() => CharacterDamageController.CombatTickRun, run => CharacterDamageController.CombatTickRun = run, CombatTickRun.Direct, second);

		/// <summary>
		/// The checks the switched parts carry themselves: the old way decides, the new one is worked out beside it, and not one
		/// answer may differ over a whole fight.
		/// </summary>
		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator TheNewWaysAgree_WithTheOld_ThroughAFight()
		{
			long parts = CharacterPredictionController.ReconcilePartsChecked, partsWrong = CharacterPredictionController.ReconcilePartsDisagreed;
			long reports = CharacterPredictionController.ReconcileReportsChecked, reportsMissed = CharacterPredictionController.ReconcileReportsMissed;
			long scans = CharacterAttributeController.ResourceScanQuickOutsChecked, scansWrong = CharacterAttributeController.ResourceScanQuickOutDisagreements;
			long steps = AbilityController.StepsCounted, stepsWrong = AbilityController.StepsDisagreed;
			long pushes = CharacterAttributeController.HeldPushesChecked, pushesWrong = CharacterAttributeController.HeldPushDisagreements;
			long reconciles = CharacterPredictionController.HeldReconcilesChecked, reconcilesWrong = CharacterPredictionController.HeldReconcilesChanged;
			long rowsChecked = PlayerWalk.RowsChecked, rowsWrong = PlayerWalk.RowsDisagreed;
			long weatherChecked = WeatherExposureWorkers.Checked, weatherWrong = WeatherExposureWorkers.Disagreed;
			AbilityObject.PretestCounts(out long passedOver, out _, out long sweepsWrong);
			long farStandIns = RewoundBodies.SweepStandInsChecked, farStandInsMet = RewoundBodies.SweepStandInsWrong;
			FightDrill[] drills = FightDrill.All();
			FightReplay.Settings settings = Drills(drills, 3);
			settings.Switches = new[]
			{
				FightSwitch.Of("AbilityObjectSweep.Pretest", () => AbilityObjectSweep.Pretest, mode => AbilityObjectSweep.Pretest = mode, AbilitySweepPretest.Check, AbilitySweepPretest.Check),
				FightSwitch.Of("RewoundBodies.SweepStandIns", () => RewoundBodies.SweepStandIns, mode => RewoundBodies.SweepStandIns = mode, SweepStandInMode.Check, SweepStandInMode.Check),
				FightSwitch.Of("AbilityController.StepSplit", () => AbilityController.StepSplit, split => AbilityController.StepSplit = split, AbilityStepSplit.Check, AbilityStepSplit.Check),
				FightSwitch.Of("CharacterAttributeController.HeldResourcePushes", () => CharacterAttributeController.HeldResourcePushes,
					mode => CharacterAttributeController.HeldResourcePushes = mode, HeldResourcePushMode.Check, HeldResourcePushMode.Check),
				FightSwitch.Of("CharacterPredictionController.HoldReconciles", () => CharacterPredictionController.HoldReconciles, on => CharacterPredictionController.HoldReconciles = on, true, true),
				FightSwitch.Of("CharacterPredictionController.CheckHeldReconciles", () => CharacterPredictionController.CheckHeldReconciles, on => CharacterPredictionController.CheckHeldReconciles = on, true, true),
				FightSwitch.Of("PlayerWalk.Rows", () => PlayerWalk.Rows, mode => PlayerWalk.Rows = mode, PlayerTickRowsMode.Check, PlayerTickRowsMode.Check),
				FightSwitch.Of("CharacterPredictionController.ReconcileParts", () => CharacterPredictionController.ReconcileParts,
					mode => CharacterPredictionController.ReconcileParts = mode, KeptReconcileParts.Check, KeptReconcileParts.Check),
				FightSwitch.Of("CharacterPredictionController.ReconcileReports", () => CharacterPredictionController.ReconcileReports,
					asking => CharacterPredictionController.ReconcileReports = asking, ReconcileReportAsking.Check, ReconcileReportAsking.Check),
				FightSwitch.Of("CharacterAttributeController.ResourceScanQuickOut", () => CharacterAttributeController.ResourceScanQuickOut,
					mode => CharacterAttributeController.ResourceScanQuickOut = mode, ResourceScanQuickOutMode.Check, ResourceScanQuickOutMode.Check),
				FightSwitch.Of("WeatherExposureWorkers.Mode", () => WeatherExposureWorkers.Mode, mode => WeatherExposureWorkers.Mode = mode,
					WeatherOnWorkersMode.Check, WeatherOnWorkersMode.Check),
			};
			yield return Fight(settings, _ => { });
			Assert.AreEqual(0L, AbilityController.StepsDisagreed - stepsWrong, "cast steps counted wrongly");
			Assert.AreEqual(0L, CharacterAttributeController.HeldPushDisagreements - pushesWrong, "resource pushes that would have been left out wrongly");
			Assert.AreEqual(0L, CharacterPredictionController.HeldReconcilesChanged - reconcilesWrong, "reconciles changed while held");
			Assert.AreEqual(0L, PlayerWalk.RowsDisagreed - rowsWrong, "players' pre-ticks or passes the schedule's rows would have got wrong");
			Assert.AreEqual(0L, CharacterPredictionController.ReconcilePartsDisagreed - partsWrong, "reconciles from kept parts that differ from the full build");
			Assert.AreEqual(0L, CharacterPredictionController.ReconcileReportsMissed - reportsMissed, "one-shot reports the asks left out would have missed");
			Assert.AreEqual(0L, CharacterAttributeController.ResourceScanQuickOutDisagreements - scansWrong, "resource scans cut short that would have done more");
			AbilityObject.PretestCounts(out long passedOverNow, out _, out long sweepsWrongNow);
			Assert.AreEqual(0L, sweepsWrongNow - sweepsWrong, "sweeps that hit something the test before them passed over");
			Assert.Greater(passedOverNow - passedOver, 10L, "sweeps the test passed over");
			Assert.AreEqual(0L, RewoundBodies.SweepStandInsWrong - farStandInsMet, "stand-ins a step met that the test of who it can meet would have left out");
			Assert.Greater(RewoundBodies.SweepStandInsChecked - farStandIns, 10L, "stand-ins the test of who a step can meet would have left out");
			Assert.Greater(AbilityController.StepsCounted - steps, 100L, "cast steps compared");
			Assert.Greater(CharacterAttributeController.HeldPushesChecked - pushes, 10L, "held pushes compared");
			Assert.Greater(CharacterPredictionController.HeldReconcilesChecked - reconciles, 100L, "held reconciles compared");
			Assert.Greater(PlayerWalk.RowsChecked - rowsChecked, 100L, "pre-ticks worked out from the schedule's rows and compared");
			Assert.Greater(CharacterPredictionController.ReconcilePartsChecked - parts, 100L, "reconciles built both ways");
			Assert.Greater(CharacterPredictionController.ReconcileReportsChecked - reports, 100L, "report asks that would have been left out");
			Debug.Log($"[FightReplay] resource scans that would have been cut short: {CharacterAttributeController.ResourceScanQuickOutsChecked - scans}");
			// Not asserted above zero: the fights have no world weather, so the worker side declines every scene.
			Assert.AreEqual(0L, WeatherExposureWorkers.Disagreed - weatherWrong, "weather exposure samples worked out on the workers that differ from the step's own");
			Debug.Log($"[FightReplay] weather exposure samples worked out on the workers and compared: {WeatherExposureWorkers.Checked - weatherChecked}");
		}

		private static string[] SwitchNames()
		{
			var names = new string[Switches.Count];
			Switches.Keys.CopyTo(names, 0);
			return names;
		}

		/// <summary>
		/// Switches whose two ways differ in the last digits. Without stand-ins a character is moved into the past and back, which
		/// rounds where it stands, and a hit's point is measured on the moved body: everything that happens is still the same,
		/// on the same tick, and everybody stands within a tenth of a millimetre; what is sent is not compared.
		/// Moving somebody also told physics where everybody is now, in every copy, and a monster's swing, which is not judged in
		/// the past, then met them there and not where the tick found them. Both fights are told once a tick, before the walk.
		/// </summary>
		private static readonly HashSet<string> Rounded = new HashSet<string> { "StandInBodies" };

		/// <summary>
		/// The compiled motor step, checked: every step the compiled step takes is undone and stepped again by the managed motor,
		/// whose answer is kept, so the fight must come out the same to the last byte as with the compiled step off, and the
		/// compiled step must have taken a fair share of the steps.
		/// </summary>
		/// <remarks>
		/// Not the compiled answers kept (<see cref="MotorKernelMode.On"/>): in the editor the managed motor runs on Mono, which
		/// may keep a float sum or product in more precision than a float holds where the compiled step and the server's IL2CPP
		/// build round each one, and over a whole fight that drift grows past any small rounding. How often the two answers
		/// differed is written to the log, not asserted: the server's own check, built with IL2CPP, is where they must agree to
		/// the bit.
		/// </remarks>
		private const string KernelCheckRow = "MotorKernelCheck";

		/// <summary>The compiled motor step took at least a third of the motor steps of the checked fight.</summary>
		private static void AssertTheKernelTookItsShare()
		{
			Debug.Log($"[FightReplay] {MotorKernelBatch.Describe()}");
			long compiled = MotorKernelBatch.Checked;
			Assert.Greater(compiled, 100L, $"steps the compiled step took and the managed motor checked ({MotorKernelBatch.Describe()})");
			Assert.Greater(compiled * 2, MotorKernelBatch.ManagedSteps, $"the compiled step took at least a third of the steps ({MotorKernelBatch.Describe()})");
		}

		/// <summary>The same fight with every switch at its first value and then at its second.</summary>
		private IEnumerator EitherWay(FightReplay.Settings settings, string name, Action<FightTranscript, FightTranscript> both)
		{
			FightTranscript first = null, second = null;
			FightSwitch[] switches = Switches[name]();
			bool rounded = Rounded.Contains(name);
			settings.Switches = switches;
			// The timed observer pass runs inside a worker batch and after a main thread one: here after both, or a spawn is a tick apart.
			settings.Configure = manager =>
			{
				MotorStepBatch.WhileStepping = null;
				if (rounded)
				{
					// Before the ability objects are walked, in both fights.
					manager.TimeManager.OnLateTick += Physics.SyncTransforms;
				}
			};
			settings.SecondValues = false;
			yield return Fight(settings, t => first = t);
			MotorKernelBatch.ResetCounts();
			settings.SecondValues = true;
			yield return Fight(settings, t => second = t);
			string difference = first.FirstDifference(second, bytes: !rounded, within: rounded ? 1e-4f : 0f);
			Assert.IsNull(difference, $"{string.Join("; ", (object[])switches)}\n{difference}");
			if (name == KernelCheckRow)
			{
				AssertTheKernelTookItsShare();
			}
			both(first, second);
		}

		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator ASwitch_ChangesNothing_InTheDrills([ValueSource(nameof(SwitchNames))] string name)
		{
			FightDrill[] drills = FightDrill.All();
			yield return EitherWay(Drills(drills, 3), name, (first, second) =>
			{
				AssertDrillsDidTheirPart(first, drills, 3);
				if (name == "JobWorkers")
				{
					Assert.Greater(first.WorkerSteps, 0L, "the workers stepped the motors");
					Assert.AreEqual(0L, second.WorkerSteps, "the main thread stepped the motors");
					Assert.Greater(first.PreparedFlushes, 0L, "the workers compressed the packets");
					Assert.AreEqual(0L, second.PreparedFlushes, "the main thread compressed the packets");
				}
			});
		}

		[UnityTest]
		[Timeout(1200000)]
		public IEnumerator ASwitch_ChangesNothing_AmongMonsters([ValueSource(nameof(SwitchNames))] string name)
		{
			yield return EitherWay(WithPatrol(), name, (first, _) => Assert.Greater(first.Count("damage"), 0, "nobody was hurt"));
		}

		/// <summary>A fight that is broken off leaves the switches as it found them.</summary>
		[UnityTest]
		[Timeout(600000)]
		public IEnumerator SwitchesArePutBack_WhenAFightFails()
		{
			bool standIns = RewoundBodies.Enabled;
			MotorStepMode mode = MotorStepBatch.Mode;
			bool setDuring = false;
			var settings = new FightReplay.Settings
			{
				Live = true,
				Switches = new[]
				{
					FightSwitch.Of("RewoundBodies.Enabled", () => RewoundBodies.Enabled, on => RewoundBodies.Enabled = on, !standIns, standIns),
					FightSwitch.Hidden("FishMMO.Shared.MotorStepBatch", "Mode", MotorStepMode.Batched, MotorStepMode.Inline),
				},
				Configure = _ =>
				{
					setDuring = RewoundBodies.Enabled == !standIns && MotorStepBatch.Mode == MotorStepMode.Batched;
					throw new InvalidOperationException("broken off");
				},
			};
			host = new GameObject("FightReplayUnderTest");
			replay = new FightReplay();
			IEnumerator run = replay.Run(Manifest(), host.transform, settings);
			bool threw = false;
			while (!threw)
			{
				try
				{
					if (!run.MoveNext())
					{
						break;
					}
				}
				catch (InvalidOperationException exception)
				{
					Assert.AreEqual("broken off", exception.Message);
					threw = true;
				}
				yield return threw ? null : run.Current;
			}
			yield return End();
			Assert.IsTrue(threw, "the fight was meant to fail");
			Assert.IsTrue(setDuring, "the switches were set for the fight, after the live settings");
			Assert.AreEqual(standIns, RewoundBodies.Enabled);
			Assert.AreEqual(mode, MotorStepBatch.Mode);
		}
	}
}
