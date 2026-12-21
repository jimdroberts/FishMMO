using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Connection;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The spread visibility pass: its first tick prepares every occupied scene and later ticks each rank a share of the
	/// viewers, so the pass no longer lands in one long frame. What readers see must not change because of it.
	/// </summary>
	public partial class ObserverInterestBoundaryTests
	{
		/// <summary>
		/// The AI reads the nearest player distance at any tick, so a pass half done must still answer with the last
		/// whole pass's measurement, never with a value only some viewers have measured (or "nobody near" in between).
		/// </summary>
		[Test]
		public void SpreadPass_PublishesNearestViewerDistances_OnlyWhenItEnds()
		{
			NetworkObject near = MakeObject("SpreadViewerNear", Vector3.zero, 6000);
			SetField(near, "_owner", new NetworkConnection { ClientId = 51 });
			MakeViewer(ObserverStreamingRegistry.Register(near, new MockCharacter(1)));
			NetworkObject far = MakeObject("SpreadViewerFar", new Vector3(90f, 0f, 0f), 6001);
			SetField(far, "_owner", new NetworkConnection { ClientId = 52 });
			MakeViewer(ObserverStreamingRegistry.Register(far, new MockCharacter(2)));
			NetworkObject monster = MakeObject("SpreadMonster", new Vector3(30f, 0f, 0f), 6002);
			ObserverStreamingRegistry.Register(monster, new MockCharacter(20));

			ObserverStreamingRegistry.RunPass();
			LogAssert.IsTrue(ObserverStreamingRegistry.TryGetNearestViewerDistance(monster, out float first), "A whole pass measured it.");
			LogAssert.IsTrue(Mathf.Abs(first - 30f) < 0.01f, $"The nearest player is 30 m away; got {first}.");
			LogAssert.AreEqual(2, ObserverStreamingRegistry.LastPassViewers, "Both players were ranked.");

			// The near player walks off: the next pass's answer is 50 m.
			near.transform.position = new Vector3(-20f, 0f, 0f);

			LogAssert.IsFalse(ObserverStreamingRegistry.StepSpreadPass(1), "Two viewers, one a step: the pass is not done.");
			LogAssert.IsTrue(ObserverStreamingRegistry.PassUnderWay, "...and stays under way.");
			LogAssert.IsTrue(ObserverStreamingRegistry.TryGetNearestViewerDistance(monster, out float during),
				"Half way through, the object still has a measurement.");
			LogAssert.IsTrue(Mathf.Abs(during - 30f) < 0.01f,
				$"...the last whole pass's, not one viewer's half of this one; got {during}.");

			LogAssert.IsTrue(ObserverStreamingRegistry.StepSpreadPass(1), "The second viewer ends the pass.");
			LogAssert.IsFalse(ObserverStreamingRegistry.PassUnderWay, "...and it is over.");
			LogAssert.IsTrue(ObserverStreamingRegistry.TryGetNearestViewerDistance(monster, out float after), "Measured.");
			LogAssert.IsTrue(Mathf.Abs(after - 50f) < 0.01f, $"The finished pass publishes the new distance; got {after}.");
			LogAssert.AreEqual(2, ObserverStreamingRegistry.LastPassViewers, "Its counts are published whole too.");
		}

		/// <summary>
		/// Intervals are no longer wiped for everyone at the start of a pass: each viewer's ranking clears the ones its
		/// last ranking set, and a viewer gone from the pass has its cleared when the pass ends. So they never pile up
		/// over passes, and none outlives its viewer.
		/// </summary>
		[Test]
		public void SpreadPass_ThrottlesLikeAWholePass_AndAGoneViewerLeavesNoInterval()
		{
			int budget = ObserverStreamingPolicy.EngagedFullRateBudget;
			LogAssert.IsTrue(budget > 0 && ObserverStreamingPolicy.EngagedOverflowInterval > 1, "The test needs a budget that throttles.");
			float engagementRange = ObserverStreamingPolicy.ResolveEngagementRange(0f);
			float engagementSqr = engagementRange * engagementRange;
			const int overflowCount = 3;

			NetworkConnection viewerConnection = new NetworkConnection { ClientId = 61 };
			NetworkObject viewerObject = MakeObject("SpreadThrottleViewer", Vector3.zero, 7000);
			SetField(viewerObject, "_owner", viewerConnection);
			MakeViewer(ObserverStreamingRegistry.Register(viewerObject, new MockCharacter(1)));

			List<ObserverStreamingEntry> observed = new List<ObserverStreamingEntry>();
			for (int i = 0; i < budget + overflowCount; ++i)
			{
				float distance = 2f + i * 0.5f;
				LogAssert.IsTrue(distance < engagementRange, "Every character in this test must be engaged.");
				NetworkObject nob = MakeObject($"SpreadEngaged{i}", new Vector3(distance, 0f, 0f), 7100 + i);
				NetworkTransformDistanceLod lod = nob.gameObject.AddComponent<NetworkTransformDistanceLod>();
				ObserverStreamingEntry entry = ObserverStreamingRegistry.Register(nob, new MockCharacter(10 + i));
				lod.BandObserver(viewerConnection, distance * distance, engagementSqr);
				observed.Add(entry);
			}

			ObserverStreamingRegistry.RunPass();
			LogAssert.AreEqual(overflowCount, Limited(observed), "A whole pass throttles everything past the budget.");

			for (int pass = 0; pass < 3; ++pass)
			{
				LogAssert.IsTrue(ObserverStreamingRegistry.StepSpreadPass(1), "One viewer: each step is a whole pass.");
				LogAssert.AreEqual(overflowCount, Limited(observed),
					"A spread pass throttles the same pairs, and passes after it neither pile intervals up nor lose them.");
				LogAssert.AreEqual(overflowCount, ObserverStreamingRegistry.LastPassLimitedPairs, "...and counts them the same.");
			}

			ObserverStreamingRegistry.Unregister(viewerObject);
			ObserverStreamingRegistry.StepSpreadPass(1);
			LogAssert.AreEqual(0, Limited(observed),
				"The pass that no longer finds the viewer clears every interval its rankings set.");
		}

		/// <summary>
		/// Viewers ranked on the job workers decide exactly what they decide on the main thread: the same ranks, standings,
		/// send intervals, counts and nearest-player distances. Each ranking only reads what nothing writes during the batch,
		/// and what viewers share is applied after, in the order they were taken.
		/// </summary>
		[Test]
		public void ParallelRanking_DecidesExactlyWhatTheMainThreadDecides()
		{
			bool parallelWas = ObserverStreamingPolicy.ParallelRanking;
			int minimumWas = ObserverStreamingPolicy.ParallelRankingMinimumViewers;
			try
			{
				const int viewerCount = 16;
				List<NetworkConnection> viewers = new List<NetworkConnection>();
				List<ObserverStreamingEntry> entries = new List<ObserverStreamingEntry>();
				List<NetworkObject> objects = new List<NetworkObject>();
				for (int v = 0; v < viewerCount; ++v)
				{
					NetworkConnection connection = new NetworkConnection { ClientId = 300 + v };
					NetworkObject nob = MakeObject($"ParallelViewer{v}", new Vector3((v % 4) * 6f, 0f, (v / 4) * 6f), 8000 + v);
					SetField(nob, "_owner", connection);
					ObserverStreamingEntry entry = ObserverStreamingRegistry.Register(nob, new MockCharacter(100 + v));
					MakeViewer(entry);
					viewers.Add(connection);
					entries.Add(entry);
					objects.Add(nob);
				}
				// A crowd around them, near and far, so ranking caps, budgets and limits.
				for (int i = 0; i < 90; ++i)
				{
					float angle = i * 0.7f;
					float radius = 3f + (i % 30) * 1.5f;
					NetworkObject nob = MakeObject($"ParallelCrowd{i}", new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius), 8100 + i);
					entries.Add(ObserverStreamingRegistry.Register(nob, new MockCharacter(1000 + i)));
					objects.Add(nob);
				}

				ObserverStreamingPolicy.ParallelRanking = false;
				ObserverStreamingRegistry.RunPass();
				// A second pass, so every entry has a previous position: the pass compared next has the same inputs.
				ObserverStreamingRegistry.RunPass();
				string onMain = Decisions(entries, viewers, objects);
				LogAssert.IsTrue(ObserverStreamingRegistry.LastPassLimitedPairs > 0, "The crowd is big enough that ranking limits something.");

				ObserverStreamingPolicy.ParallelRanking = true;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = 1;
				long before = ObserverStreamingRegistry.ParallelRankedViewers;
				long faultsBefore = ObserverStreamingRegistry.RankFaults;
				ObserverStreamingRegistry.RunPass();
				LogAssert.AreEqual((long)viewerCount, ObserverStreamingRegistry.ParallelRankedViewers - before,
					"Every viewer was ranked by the job (this needs the editor's job workers).");
				LogAssert.AreEqual(faultsBefore, ObserverStreamingRegistry.RankFaults, "No ranking threw.");
				LogAssert.AreEqual(onMain, Decisions(entries, viewers, objects), "...and the job decided exactly what the main thread did.");
			}
			finally
			{
				ObserverStreamingPolicy.ParallelRanking = parallelWas;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = minimumWas;
			}
		}

		/// <summary>
		/// The work that runs beside the ranking (the lag-compensation recording) is done exactly once on every tick, whichever of
		/// the two has its turn first in the post tick, whether or not the workers rank, and on the ticks with nothing to rank.
		/// </summary>
		[TestCase(true, true)]
		[TestCase(true, false)]
		[TestCase(false, true)]
		[TestCase(false, false)]
		public void TheWorkBesideTheRanking_RunsOnceEveryTick(bool companionsTurnFirst, bool parallel)
		{
			bool parallelWas = ObserverStreamingPolicy.ParallelRanking;
			int minimumWas = ObserverStreamingPolicy.ParallelRankingMinimumViewers;
			FishNet.Managing.Timing.TimeManager clock = MakeClock(out FishNet.Managing.Timing.TimeManager otherClock);
			try
			{
				ObserverStreamingPolicy.ParallelRanking = parallel;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = 1;
				uint tick = 100;
				SetField(clock, "_localTick", tick);
				uint workedOn = 0;
				int worked = 0;
				// What the work leaves on the workers (its ground probes) is waited for before anything else has its turn.
				bool jobsOut = false;
				System.Action work = () =>
				{
					if (workedOn != clock.LocalTick)
					{
						workedOn = clock.LocalTick;
						worked++;
						jobsOut = true;
					}
				};
				System.Action finish = () => jobsOut = false;
				System.Action turn = () =>
				{
					if (!ObserverStreamingRegistry.RunsCompanionLater(clock))
					{
						work();
						finish();
					}
				};
				ObserverStreamingRegistry.SetCompanion(clock, work, finish);
				LogAssert.IsFalse(ObserverStreamingRegistry.RunsCompanionLater(clock), "With nothing registered there is no later turn.");
				if (companionsTurnFirst)
				{
					clock.OnPostTick += turn;
				}
				List<NetworkObject> viewers = new List<NetworkObject>();
				for (int v = 0; v < 12; ++v)
				{
					NetworkObject nob = MakeObject($"CompanionViewer{v}", new Vector3(v * 3f, 0f, 0f), 9000 + v);
					SetAutoProperty(nob, "TimeManager", clock);
					SetField(nob, "_owner", new NetworkConnection { ClientId = 400 + v });
					MakeViewer(ObserverStreamingRegistry.Register(nob, new MockCharacter(500 + v)));
					viewers.Add(nob);
				}
				LogAssert.IsFalse(ObserverStreamingRegistry.RunsCompanionLater(clock),
					"Registered in the middle of a tick, the ranking's first turn is the next tick's.");
				if (!companionsTurnFirst)
				{
					clock.OnPostTick += turn;
				}

				long overlapsBefore = ObserverStreamingRegistry.CompanionOverlaps;
				const int ticks = 60;
				for (int i = 1; i <= ticks; ++i)
				{
					SetField(clock, "_localTick", ++tick);
					LogAssert.IsFalse(ObserverStreamingRegistry.RunsCompanionLater(otherClock), "Another server's tick is not this one's.");
					PostTick(clock);
					LogAssert.AreEqual(i, worked, "Done by the end of every post tick, once.");
					LogAssert.IsFalse(jobsOut, "...and whatever it left running is finished.");
					LogAssert.IsFalse(ObserverStreamingRegistry.RunsCompanionLater(clock), "The ranking has had its turn.");
				}
				long overlaps = ObserverStreamingRegistry.CompanionOverlaps - overlapsBefore;
				LogAssert.AreEqual(parallel, overlaps > 0, $"It runs beside the workers when they rank; {overlaps} times.");

				// The last character leaves between the two turns: the work left to the ranking is still done.
				System.Action leave = () => viewers.ForEach(ObserverStreamingRegistry.Unregister);
				clock.OnPostTick += leave;
				SetField(clock, "_localTick", ++tick);
				PostTick(clock);
				SetField(clock, "_localTick", ++tick);
				clock.OnPostTick -= leave;
				PostTick(clock);
				LogAssert.AreEqual(ticks + 2, worked, "...also on the tick the registry empties and the ones after it.");
				LogAssert.IsFalse(jobsOut, "...with nothing left running.");
			}
			finally
			{
				ObserverStreamingRegistry.SetCompanion(null, null);
				ObserverStreamingPolicy.ParallelRanking = parallelWas;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = minimumWas;
			}
		}

		/// <summary>The characters all leave after the recorder has left its work to the ranking, and before the ranking's turn.</summary>
		[Test]
		public void TheWorkBesideTheRanking_IsDone_WhenTheRegistryEmptiesBeforeItsTurn()
		{
			FishNet.Managing.Timing.TimeManager clock = MakeClock(out _);
			try
			{
				SetField(clock, "_localTick", 10u);
				int worked = 0, left = 0;
				NetworkObject nob = null;
				ObserverStreamingRegistry.SetCompanion(clock, () => worked++);
				clock.OnPostTick += () =>
				{
					if (ObserverStreamingRegistry.RunsCompanionLater(clock))
					{
						left++;
						ObserverStreamingRegistry.Unregister(nob);
					}
				};
				nob = MakeObject("CompanionLeaver", Vector3.zero, 9100);
				SetAutoProperty(nob, "TimeManager", clock);
				ObserverStreamingRegistry.Register(nob, new MockCharacter(600));
				SetField(clock, "_localTick", 11u);
				PostTick(clock);
				LogAssert.AreEqual(1, left, "The work was left to the ranking's turn.");
				LogAssert.AreEqual(1, worked, "...which did it although nothing is registered any more.");
			}
			finally
			{
				ObserverStreamingRegistry.SetCompanion(null, null);
			}
		}

		/// <summary>
		/// The distance condition asks a connection's only object without enumerating its set. Same answers as for a connection
		/// that also owns something out of reach, which takes the long way: inside, outside, and in the band between.
		/// </summary>
		[Test]
		public void TheDistanceCondition_AnswersAlike_ForOneObjectAndForSeveral()
		{
			NetworkObject target = MakeObject("DistanceTarget", Vector3.zero, 9200);
			NetworkObject alone = MakeObject("DistanceAlone", Vector3.zero, 9201);
			NetworkObject together = MakeObject("DistanceTogether", Vector3.zero, 9202);
			NetworkObject elsewhere = MakeObject("DistanceElsewhere", new Vector3(9000f, 0f, 0f), 9203);
			NetworkConnection one = new NetworkConnection { ClientId = 700 };
			NetworkConnection several = new NetworkConnection { ClientId = 701 };
			NetworkConnection none = new NetworkConnection { ClientId = 702 };
			one.Objects.Add(alone);
			one.SetFirstObject(alone);
			several.Objects.Add(elsewhere);
			several.Objects.Add(together);
			several.SetFirstObject(elsewhere);
			var condition = ScriptableObject.CreateInstance<FishNet.Component.Observing.DistanceCondition>();
			try
			{
				condition.Initialize(target);
				condition.SetMaximumDistance(50f);
				int seen = 0, hidden = 0;
				for (float x = 0f; x <= 70f; x += 0.5f)
				{
					alone.transform.position = together.transform.position = new Vector3(x, 3f, -x * 0.25f);
					for (int added = 0; added < 2; ++added)
					{
						bool first = condition.ConditionMet(one, added == 1, out bool skippedOne);
						bool second = condition.ConditionMet(several, added == 1, out bool skippedSeveral);
						LogAssert.AreEqual(second, first, $"{x} m, currently seen {added == 1}");
						LogAssert.IsFalse(skippedOne || skippedSeveral, "Both were processed.");
						seen += first ? 1 : 0;
						hidden += first ? 0 : 1;
					}
				}
				LogAssert.IsTrue(seen > 0 && hidden > 0, $"Both answers came up ({seen} seen, {hidden} hidden).");
				LogAssert.IsFalse(condition.ConditionMet(none, true, out _), "A connection with nothing of its own sees nothing.");
			}
			finally
			{
				Object.DestroyImmediate(condition);
			}
		}

		/// <summary>A TimeManager whose tick the test sets (no server runs, so LocalTick is its own field), and another.</summary>
		private FishNet.Managing.Timing.TimeManager MakeClock(out FishNet.Managing.Timing.TimeManager other)
		{
			FishNet.Managing.NetworkManager manager = (FishNet.Managing.NetworkManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.NetworkManager));
			SetAutoProperty(manager, "ServerManager", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FishNet.Managing.Server.ServerManager)));
			FishNet.Managing.Timing.TimeManager Make(string name)
			{
				GameObject go = new GameObject(name);
				created.Add(go);
				FishNet.Managing.Timing.TimeManager clock = go.AddComponent<FishNet.Managing.Timing.TimeManager>();
				SetAutoProperty(clock, "NetworkManager", manager);
				return clock;
			}
			other = Make("OtherClock");
			return Make("Clock");
		}

		private static void PostTick(FishNet.Managing.Timing.TimeManager clock)
		{
			System.Reflection.FieldInfo field = typeof(FishNet.Managing.Timing.TimeManager).GetField("OnPostTick",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			LogAssert.IsNotNull(field, "TimeManager.OnPostTick must exist.");
			((System.Action)field.GetValue(clock))?.Invoke();
		}

		/// <summary>Everything a pass decided, per (viewer, object) pair and in all, as one comparable text.</summary>
		private static string Decisions(List<ObserverStreamingEntry> entries, List<NetworkConnection> viewers, List<NetworkObject> objects)
		{
			System.Text.StringBuilder text = new System.Text.StringBuilder();
			text.Append($"limited {ObserverStreamingRegistry.LastPassLimitedPairs} excluded {ObserverStreamingRegistry.LastPassBudgetExcluded} " +
				$"pinned {ObserverStreamingRegistry.LastPassPinned} evicted {ObserverStreamingRegistry.LastPassByteEvicted} " +
				$"slowed {ObserverStreamingRegistry.LastPassByteSlowed} viewers {ObserverStreamingRegistry.LastPassViewers}\n");
			for (int o = 0; o < objects.Count; ++o)
			{
				ObserverStreamingRegistry.TryGetNearestViewerDistance(objects[o], out float nearest);
				text.Append($"{objects[o].ObjectId} nearest {nearest:R}:");
				for (int v = 0; v < viewers.Count; ++v)
				{
					NetworkConnection viewer = viewers[v];
					bool within = ObserverStreamingRegistry.IsWithinVisibilityBudgetRanked(viewer.ClientId, objects[o].ObjectId, false, out bool ranked);
					ObserverStreamingRegistry.TryGetStanding(viewer.ClientId, objects[o].ObjectId, out float standing);
					text.Append($" [{entries[o].GetInterval(viewer)} {entries[o].GetIntervalOrigin(viewer)} {within} {ranked} {standing:R}]");
				}
				text.Append('\n');
			}
			for (int v = 0; v < viewers.Count; ++v)
			{
				text.Append(ObserverStreamingRegistry.IsViewerNearCombat((uint)viewers[v].ClientId) ? 'C' : '-');
			}
			return text.ToString();
		}

		private static int Limited(List<ObserverStreamingEntry> entries)
		{
			int limited = 0;
			for (int i = 0; i < entries.Count; ++i)
			{
				limited += entries[i].LimitedObserverCount;
			}
			return limited;
		}
	}
}
