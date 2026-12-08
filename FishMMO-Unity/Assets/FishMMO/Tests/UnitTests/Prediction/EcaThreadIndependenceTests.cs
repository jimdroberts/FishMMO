using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The scratch behind selections, forks and orderings belongs to the run that took it: a run inside another does not
	/// disturb the outer one, and two threads using one asset at the same time each get what they would get alone.
	/// </summary>
	[TestFixture]
	public class EcaThreadIndependenceTests
	{
		private const int Threads = 4;
		private const int Rounds = 20000;

		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void DestroyMade()
		{
			foreach (GameObject go in made)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
			made.Clear();
		}

		private GameObject Make(string name)
		{
			var go = new GameObject(name);
			made.Add(go);
			return go;
		}

		/// <summary>Runs <paramref name="work"/> on several threads at once and fails with the first thing any of them found wrong.</summary>
		private static void AtOnce(Func<int, string> work)
		{
			var wrong = new string[Threads];
			var threads = new Thread[Threads];
			using (var start = new Barrier(Threads))
			{
				for (int t = 0; t < Threads; t++)
				{
					int me = t;
					threads[t] = new Thread(() =>
					{
						try
						{
							start.SignalAndWait();
							wrong[me] = work(me);
						}
						catch (Exception e)
						{
							wrong[me] = e.ToString();
						}
					});
					threads[t].Start();
				}
				foreach (Thread thread in threads)
				{
					thread.Join();
				}
			}
			foreach (string found in wrong)
			{
				Assert.IsNull(found);
			}
		}

		/// <summary>One asset for everybody, selecting by who the event's initiator is, through the selectors' own scratch.</summary>
		private sealed class ByInitiator : TargetSelector
		{
			public GameObject[][] Targets;

			public override IEnumerable<GameObject> SelectTargets(EventData eventData)
			{
				foreach (GameObject target in Targets[(int)eventData.Initiator.ID])
				{
					yield return target;
				}
			}

			public override bool TryFillTargets(EventData eventData, List<GameObject> into)
			{
				GameObject[] mine = Targets[(int)eventData.Initiator.ID];
				List<GameObject> candidates = Scratch<GameObject>.RentList();
				HashSet<GameObject> seen = Scratch<GameObject>.RentSet();
				GameObject[] buffer = Scratch<GameObject>.RentArray(mine.Length);
				try
				{
					if (candidates.Count != 0 || seen.Count != 0)
					{
						throw new InvalidOperationException("scratch handed out with something still in it");
					}
					Array.Copy(mine, buffer, mine.Length);
					for (int i = 0; i < mine.Length; i++)
					{
						if (seen.Add(buffer[i]))
						{
							candidates.Add(buffer[i]);
						}
					}
					into.AddRange(candidates);
				}
				finally
				{
					Scratch<GameObject>.Return(buffer);
					Scratch<GameObject>.Return(seen);
					Scratch<GameObject>.Return(candidates);
				}
				return true;
			}
		}

		private ByInitiator SelectorFor(int initiators, int each)
		{
			var selector = new ByInitiator { Targets = new GameObject[initiators][] };
			for (int i = 0; i < initiators; i++)
			{
				selector.Targets[i] = new GameObject[each];
				for (int k = 0; k < each; k++)
				{
					selector.Targets[i][k] = Make($"Target {i}.{k}");
				}
			}
			return selector;
		}

		/// <summary>What a walk visits while another walk of the same selector runs inside each of its steps.</summary>
		private static string WalkInsideWalk(ByInitiator selector, EventData outer, EventData inner, List<GameObject> visited)
		{
			visited.Clear();
			foreach (GameObject target in TargetWalk.Of(selector, outer))
			{
				int step = 0;
				GameObject[] expected = selector.Targets[(int)inner.Initiator.ID];
				foreach (GameObject nested in TargetWalk.Of(selector, inner))
				{
					if (!ReferenceEquals(nested, expected[step++]))
					{
						return "the inner walk visited somebody else's target";
					}
				}
				if (step != expected.Length)
				{
					return $"the inner walk visited {step} of {expected.Length}";
				}
				visited.Add(target);
			}
			GameObject[] mine = selector.Targets[(int)outer.Initiator.ID];
			if (visited.Count != mine.Length)
			{
				return $"the outer walk visited {visited.Count} of {mine.Length}";
			}
			for (int i = 0; i < mine.Length; i++)
			{
				if (!ReferenceEquals(visited[i], mine[i]))
				{
					return $"the outer walk's target {i} changed under it";
				}
			}
			return null;
		}

		[Test]
		public void AWalkInsideAWalk_LeavesTheOuterOnesTargetsAlone()
		{
			ByInitiator selector = SelectorFor(2, 5);
			Assert.IsNull(WalkInsideWalk(selector, new EventData(new StubCharacter { ID = 0 }), new EventData(new StubCharacter { ID = 1 }), new List<GameObject>()));
		}

		[Test]
		public void OneSelectorOnSeveralThreads_GivesEachItsOwnTargets()
		{
			ByInitiator selector = SelectorFor(Threads * 2, 6);
			AtOnce(me =>
			{
				var outer = new EventData(new StubCharacter { ID = me });
				var inner = new EventData(new StubCharacter { ID = Threads + me });
				var visited = new List<GameObject>();
				for (int n = 0; n < Rounds; n++)
				{
					string wrong = WalkInsideWalk(selector, outer, inner, visited);
					if (wrong != null)
					{
						return $"round {n}: {wrong}";
					}
				}
				return null;
			});
		}

		/// <summary>Forks three deep, each with its own target, checked after the deeper ones have come and gone.</summary>
		private static string ForksInsideForks(EventData parent, StubCharacter a, StubCharacter b, StubCharacter c)
		{
			EventData first = parent.RentFork(null, a);
			EventData second = first.RentFork(null, b);
			EventData third = second.RentFork(null, c);
			bool apart = !ReferenceEquals(first, second) && !ReferenceEquals(second, third) && !ReferenceEquals(first, third);
			bool deepest = ReferenceEquals(third.TargetCharacter, c) && ReferenceEquals(third.Initiator, parent.Initiator);
			EventData.ReturnFork(third);
			bool middle = ReferenceEquals(second.TargetCharacter, b);
			EventData.ReturnFork(second);
			bool outer = ReferenceEquals(first.TargetCharacter, a) && ReferenceEquals(first.Initiator, parent.Initiator);
			EventData.ReturnFork(first);
			return apart && deepest && middle && outer ? null : "a fork was shared with another";
		}

		[Test]
		public void ForksOnSeveralThreads_AreNeverShared()
		{
			// One long-lived event each, as a controller keeps, and one all of them fork from.
			AtOnce(me =>
			{
				var parent = new EventData(new StubCharacter { ID = me });
				var a = new StubCharacter { ID = 100 + me };
				var b = new StubCharacter { ID = 200 + me };
				var c = new StubCharacter { ID = 300 + me };
				for (int n = 0; n < Rounds; n++)
				{
					string wrong = ForksInsideForks(parent, a, b, c);
					if (wrong != null)
					{
						return $"round {n}: {wrong}";
					}
				}
				return null;
			});
		}

		[Test]
		public void AnEventForkedOnOneThread_ForksSafelyOnAnother()
		{
			// The same parents move from thread to thread, as a character's reused event does between one tick and the next.
			var parents = new EventData[Threads];
			for (int i = 0; i < Threads; i++)
			{
				parents[i] = new EventData(new StubCharacter { ID = i });
				Assert.IsNull(ForksInsideForks(parents[i], new StubCharacter(), new StubCharacter(), new StubCharacter()));
			}
			for (int shift = 0; shift < 8; shift++)
			{
				int by = shift;
				AtOnce(me =>
				{
					EventData parent = parents[(me + by) % Threads];
					for (int n = 0; n < Rounds / 8; n++)
					{
						string wrong = ForksInsideForks(parent, new StubCharacter(), new StubCharacter(), new StubCharacter());
						if (wrong != null)
						{
							return $"shift {by}, round {n}: {wrong}";
						}
					}
					return null;
				});
			}
		}

		[Test]
		public void RayHitsSortedOnSeveralThreads_ComeOutAsTheyDoAlone()
		{
			// No colliders, so nothing here asks the engine anything: distance and the buffer's order decide.
			AtOnce(me =>
			{
				var random = new System.Random(me * 7919 + 1);
				for (int n = 0; n < Rounds / 4; n++)
				{
					int count = 2 + random.Next(me == 0 ? 70 : 20);
					var hits = new SceneRayHit[count];
					for (int i = 0; i < count; i++)
					{
						hits[i].Distance = random.Next(12) * 0.5f;
						hits[i].Point = new Vector3(i, 0f, 0f);
					}
					SceneRayHit[] expected = (SceneRayHit[])hits.Clone();
					Array.Sort(expected, (x, y) => x.Distance != y.Distance ? x.Distance.CompareTo(y.Distance) : x.Point.x.CompareTo(y.Point.x));
					TargetOrdering.SortRaycastHits(hits, count);
					for (int i = 0; i < count; i++)
					{
						if (hits[i].Distance != expected[i].Distance || hits[i].Point.x != expected[i].Point.x)
						{
							return $"round {n}: hit {i} of {count} is out of order";
						}
					}
				}
				return null;
			});
		}

		[Test]
		public void SparesBelongToTheirThread()
		{
			Stack<List<GameObject>> here = ThreadSpares<List<GameObject>>.Here;
			Assert.AreSame(here, ThreadSpares<List<GameObject>>.Here);
			Stack<List<GameObject>> there = null;
			var other = new Thread(() => there = ThreadSpares<List<GameObject>>.Here);
			other.Start();
			other.Join();
			Assert.IsNotNull(there);
			Assert.AreNotSame(here, there);
		}
	}
}
