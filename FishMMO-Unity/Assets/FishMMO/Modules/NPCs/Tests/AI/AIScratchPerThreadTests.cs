using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// What the NPCs' decisions and their threat keep in static fields no longer mixes when scene copies are worked on
	/// several threads: the behaviour trees' depth is each thread's own, and the threat index takes first hits and deaths
	/// from several copies at once and ends as one thread would have left it.
	/// </summary>
	[TestFixture]
	public class AIScratchPerThreadTests
	{
		/// <summary>Reaches the depth accounting the composite nodes use.</summary>
		private abstract class DepthProbe : AIBehaviorNode
		{
			public static bool Descend() => TryDescend();
			public static void Climb() => Ascend();
		}

		[SetUp]
		public void SetUp() => AggressionDispatcher.Clear();

		[TearDown]
		public void TearDown()
		{
			AggressionDispatcher.Clear();
			AIBehaviorNode.BeginEvaluation();
		}

		private static void RunOnThreads(int threads, Action<int> work)
		{
			var faults = new Exception[threads];
			var running = new Thread[threads];
			using (var start = new Barrier(threads))
			{
				for (int t = 0; t < threads; t++)
				{
					int index = t;
					running[t] = new Thread(() =>
					{
						try
						{
							start.SignalAndWait();
							work(index);
						}
						catch (Exception ex)
						{
							faults[index] = ex;
						}
					});
					running[t].Start();
				}
				foreach (Thread thread in running)
				{
					thread.Join();
				}
			}
			foreach (Exception fault in faults)
			{
				Assert.IsNull(fault, fault?.ToString());
			}
		}

		[Test]
		public void ATreesDepthIsItsThreadsOwn()
		{
			AIBehaviorNode.BeginEvaluation();
			for (int i = 0; i < AIBehaviorNode.MAX_EVALUATION_DEPTH - 1; i++)
			{
				Assert.IsTrue(DepthProbe.Descend());
			}
			RunOnThreads(2, _ =>
			{
				AIBehaviorNode.BeginEvaluation();
				for (int i = 0; i < AIBehaviorNode.MAX_EVALUATION_DEPTH; i++)
				{
					Assert.IsTrue(DepthProbe.Descend(), "the other threads' trees do not count here");
				}
				AIBehaviorNode.EndEvaluation();
			});
			Assert.IsTrue(DepthProbe.Descend(), "one level was left on this thread, and still is");
			Assert.IsFalse(AIBehaviorNode.DepthExceeded);
			DepthProbe.Climb();
			AIBehaviorNode.EndEvaluation();
		}

		private const int Copies = 4;
		private const int NpcsPerCopy = 12;
		private const int PlayersPerCopy = 10;

		private static long PlayerId(int copy, int player) => 1000L * (copy + 1) + player;

		private static List<AggressionState> MakeNpcs()
		{
			var npcs = new List<AggressionState>();
			for (int i = 0; i < Copies * NpcsPerCopy; i++)
			{
				npcs.Add(new AggressionState(new StubCharacter { ID = 90000 + i }));
			}
			return npcs;
		}

		/// <summary>One copy's fight: its NPCs are hit by its players, forget some of them, and are hit again.</summary>
		private static void Fight(List<AggressionState> npcs, int copy)
		{
			var random = new System.Random(copy);
			for (int round = 0; round < 400; round++)
			{
				AggressionState npc = npcs[copy * NpcsPerCopy + random.Next(NpcsPerCopy)];
				long player = PlayerId(copy, random.Next(PlayersPerCopy));
				if (random.Next(3) == 0)
				{
					npc.Controller.RemoveEntry(player);
				}
				else
				{
					npc.Controller.RecordDamage(player, 1 + random.Next(20));
				}
			}
		}

		/// <summary>For each player, the NPCs the index lists, in its order, by their place.</summary>
		private static List<string> Index(List<AggressionState> npcs)
		{
			var lines = new List<string>();
			var found = new List<AggressionState>();
			for (int copy = 0; copy < Copies; copy++)
			{
				for (int player = 0; player < PlayersPerCopy; player++)
				{
					found.Clear();
					AggressionDispatcher.CollectTrackers(PlayerId(copy, player), found);
					lines.Add(PlayerId(copy, player) + ": " + string.Join(",", found.ConvertAll(npc => npcs.IndexOf(npc))));
				}
			}
			return lines;
		}

		[Test]
		public void CopiesFightingOnSeveralThreadsLeaveTheThreatIndexOneThreadWouldHave()
		{
			List<AggressionState> alone = MakeNpcs();
			for (int copy = 0; copy < Copies; copy++)
			{
				Fight(alone, copy);
			}
			List<string> expected = Index(alone);
			Assert.IsTrue(expected.Exists(line => line.Contains(",")), "somebody is fought by several NPCs, or this proves nothing");

			for (int attempt = 0; attempt < 5; attempt++)
			{
				AggressionDispatcher.Clear();
				List<AggressionState> together = MakeNpcs();
				RunOnThreads(Copies, copy => Fight(together, copy));
				Assert.AreEqual(expected, Index(together), "the same NPCs in the same order, so heals and deaths reach them in it");
				for (int i = 0; i < together.Count; i++)
				{
					for (int player = 0; player < PlayersPerCopy; player++)
					{
						long id = PlayerId(i / NpcsPerCopy, player);
						Assert.AreEqual(alone[i].Controller.GetPoints(id), together[i].Controller.GetPoints(id), "threat of NPC " + i);
					}
				}
			}
		}
	}
}
