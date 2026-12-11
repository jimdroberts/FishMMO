using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Connection;
using FishNet.Managing.Timing;
using NUnit.Framework;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The players' walks from the schedule's rows (<see cref="PlayerWalk.Rows"/>): the same work, in the same order, as the
	/// walks without them, with the finishing and resuming passes leaving out only members with nothing to do; the check mode
	/// changes nothing and counts a pass the rows would have left out wrongly. And the pre-tick's pending tick worked out from
	/// a row: the same answer as the player's own rule on a dedicated server.
	/// </summary>
	[TestFixture]
	public class PlayerTickRowsTests
	{
		/// <summary>A member whose passes do work only when its own state says so, and log only that work.</summary>
		private sealed class Player : IPlayerStepped, IDeferredMotorStep
		{
			public readonly string Name;
			public readonly List<string> Log;
			public int PlayerScheduleIndex { get; set; } = PlayerTickSchedule.Unscheduled;
			/// <summary>Holds its motor back when the schedule collects.</summary>
			public bool HasMotor = true;
			/// <summary>Run inside its tick, after its motor is held (another player's work reaching it, a second input).</summary>
			public Action DuringTick;
			/// <summary>Calls of each pass, worked or not.</summary>
			public int FinishCalls, ResumeCalls;
			public bool Held, Stepped, ResumePending;

			public Player(string name, List<string> log)
			{
				Name = name;
				Log = log;
			}

			public bool HasTickToFinish => Held;
			public bool HasTickToResume => ResumePending;

			public void ScheduledPreTick()
			{
				Log.Add("pre " + Name);
			}

			public void ScheduledTick()
			{
				Log.Add("tick " + Name);
				if (HasMotor && MotorStepBatch.Collecting)
				{
					Held = true;
					MotorStepBatch.Defer(this);
					MotorStepBatch.TakeRequest();
				}
				DuringTick?.Invoke();
			}

			public void ScheduledTickFinish()
			{
				++FinishCalls;
				if (Held)
				{
					FinishDeferredMotor();
					ResumePending = true;
				}
			}

			public void ScheduledTickResume()
			{
				++ResumeCalls;
				if (ResumePending)
				{
					ResumePending = false;
					Log.Add("resume " + Name);
				}
			}

			public void ScheduledTickSend()
			{
				Log.Add("send " + Name);
			}

			public bool MotorPending => Held && !Stepped;
			public bool PrepareParallel() => true;

			public void StepDeferredMotor()
			{
				Stepped = true;
				Log.Add("motor " + Name);
			}

			public void FinishDeferredMotor()
			{
				if (!Held)
				{
					return;
				}
				if (!Stepped)
				{
					StepDeferredMotor();
				}
				Held = Stepped = false;
				Log.Add("finish " + Name);
			}
		}

		[SetUp]
		public void SetUp()
		{
			MotorStepBatch.Mode = MotorStepMode.Batched;
			PlayerWalk.Rows = PlayerTickRowsMode.Off;
			PlayerWalk.Order = PlayerWalkOrder.Joined;
		}

		[TearDown]
		public void TearDown()
		{
			MotorStepBatch.Mode = MotorStepMode.Inline;
			MotorStepBatch.Clear();
			PlayerWalk.Rows = PlayerTickRowsMode.Off;
			PlayerWalk.Order = PlayerWalkOrder.Joined;
		}

		/// <summary>
		/// One seeded run of <paramref name="ticks"/> ticks with <paramref name="mode"/>: players with and without motors, some
		/// finishing their motor early (a second input), some leaving and joining mid-tick, the mode switched off and on again
		/// partway. Returns the work done, in order, and the finishing and resuming calls made.
		/// </summary>
		private static List<string> Run(PlayerTickRowsMode mode, int seed, int ticks, out int finishCalls, out int resumeCalls)
		{
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			var random = new Random(seed);
			var players = new List<Player>();
			int made = 0;
			Player Make()
			{
				var player = new Player("p" + made++, log) { HasMotor = random.Next(3) != 0 };
				players.Add(player);
				schedule.Add(player);
				return player;
			}
			for (int i = 0; i < 12; i++)
			{
				Make();
			}
			for (int tick = 0; tick < ticks; tick++)
			{
				// Switched off for a tick partway: the marks are not kept then, and the next tick with rows marks everyone.
				PlayerWalk.Rows = tick == ticks / 2 ? PlayerTickRowsMode.Off : mode;
				foreach (Player player in players)
				{
					player.DuringTick = null;
				}
				int a = random.Next(players.Count), b = random.Next(players.Count), c = random.Next(players.Count);
				Player early = players[a];
				// A second input the same tick: its motor finishes inside its own tick.
				early.DuringTick = () => early.FinishDeferredMotor();
				if (b != a)
				{
					players[b].DuringTick = () => schedule.Remove(players[c]);
				}
				if (random.Next(4) == 0)
				{
					players[c].DuringTick = () => Make();
				}
				if (random.Next(6) == 0)
				{
					schedule.Add(players[random.Next(players.Count)]);
				}
				log.Add("-- tick " + tick);
				schedule.PreTick();
				schedule.Tick();
			}
			finishCalls = resumeCalls = 0;
			foreach (Player player in players)
			{
				finishCalls += player.FinishCalls;
				resumeCalls += player.ResumeCalls;
			}
			return log;
		}

		/// <summary>The work done, and its order, are the same with the rows and without, in many seeded runs.</summary>
		[Test]
		public void Rows_DoTheSameWork_InTheSameOrder([Values(PlayerWalkOrder.Joined, PlayerWalkOrder.ByCopy)] PlayerWalkOrder order)
		{
			PlayerWalk.Order = order;
			int finishWithout = 0, finishWith = 0;
			for (int seed = 1; seed <= 40; seed++)
			{
				List<string> without = Run(PlayerTickRowsMode.Off, seed, 12, out int f0, out _);
				List<string> with = Run(PlayerTickRowsMode.On, seed, 12, out int f1, out _);
				CollectionAssert.AreEqual(without, with, $"seed {seed}");
				finishWithout += f0;
				finishWith += f1;
			}
			Assert.Less(finishWith, finishWithout, "the rows left out finishing passes with nothing to do");
		}

		/// <summary>The check mode does exactly what the walk without rows does, and finds nothing wrong in an honest run.</summary>
		[Test]
		public void Check_ChangesNothing_AndFindsNothingWrong()
		{
			long wrong = PlayerWalk.RowsDisagreed, checkedBefore = PlayerWalk.RowsChecked;
			for (int seed = 1; seed <= 20; seed++)
			{
				List<string> without = Run(PlayerTickRowsMode.Off, seed, 10, out int f0, out int r0);
				List<string> checking = Run(PlayerTickRowsMode.Check, seed, 10, out int f1, out int r1);
				CollectionAssert.AreEqual(without, checking, $"seed {seed}");
				Assert.AreEqual(f0, f1, "every finishing pass is still called");
				Assert.AreEqual(r0, r1, "every resuming pass is still called");
			}
			Assert.AreEqual(wrong, PlayerWalk.RowsDisagreed);
			Assert.Greater(PlayerWalk.RowsChecked, checkedBefore, "passes the rows would have left out were compared");
		}

		/// <summary>A member with no motor is not called in the finishing or resuming pass with the rows; it is without them.</summary>
		[Test]
		public void Rows_PassOverAMemberWithNothingToDo()
		{
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			var still = new Player("still", log) { HasMotor = false };
			var moving = new Player("moving", log);
			schedule.Add(still);
			schedule.Add(moving);
			PlayerWalk.Rows = PlayerTickRowsMode.On;
			// The first tick with rows calls everyone once (nothing is known of them yet); from the second, only those with work.
			schedule.Tick();
			still.FinishCalls = still.ResumeCalls = moving.FinishCalls = moving.ResumeCalls = 0;
			schedule.Tick();
			Assert.AreEqual(0, still.FinishCalls);
			Assert.AreEqual(0, still.ResumeCalls);
			Assert.AreEqual(1, moving.FinishCalls);
			Assert.AreEqual(1, moving.ResumeCalls);
			PlayerWalk.Rows = PlayerTickRowsMode.Off;
			schedule.Tick();
			Assert.AreEqual(1, still.FinishCalls, "without the rows every member is called");
			Assert.AreEqual(1, still.ResumeCalls);
		}

		/// <summary>
		/// The rows' one assumption: a member's finishing work is decided by its own tick. Work handed to a member by another
		/// player's tick, after its own, would be passed over; the check counts exactly that, and the walk still does it.
		/// </summary>
		[Test]
		public void Check_CountsWorkTheRowsWouldLeaveOut()
		{
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			var first = new Player("first", log) { HasMotor = false };
			var second = new Player("second", log) { HasMotor = false };
			schedule.Add(first);
			schedule.Add(second);
			PlayerWalk.Rows = PlayerTickRowsMode.Check;
			schedule.Tick();
			long wrong = PlayerWalk.RowsDisagreed;
			second.DuringTick = () => first.Held = true;
			schedule.Tick();
			Assert.AreEqual(wrong + 1, PlayerWalk.RowsDisagreed, "the pass the rows would have left out is counted");
			CollectionAssert.Contains(log, "finish first", "and the check mode still does it");
		}

		// ── The pre-tick from a row ─────────────────────────────────────────────

		/// <summary>The player's own rule (CharacterPredictionController.ResolvePendingReplicateTick), written out.</summary>
		private static uint OwnRule(bool isOwner, bool isServerInitialized, bool serverDriven, bool serverStarted, NetworkConnection owner,
			uint localTick, uint previous)
		{
			bool isController = isOwner || (isServerInitialized && !owner.IsValid);
			if (isController || (serverDriven && serverStarted))
			{
				return localTick;
			}
			// An owner whose replicate tick is known is the other answer; these owners have none (it needs a running clock).
			if (owner.IsValid && !owner.ReplicateTick.IsUnset)
			{
				Assert.Fail("an owner with a known replicate tick is not made here");
			}
			return previous != TimeManager.UNSET_TICK ? unchecked(previous + 1u) : TimeManager.UNSET_TICK;
		}

		/// <summary>The row's answer as the schedule takes it.</summary>
		private static uint RowRule(NetworkConnection owner, uint localTick, uint previous)
		{
			return CharacterPredictionController.TryResolveServerPlayerPendingTick(owner, null, localTick, out uint pending)
				? pending
				: CharacterPredictionController.NextReplicateTick(previous);
		}

		/// <summary>
		/// On a dedicated server (not the owner's peer, server-initialised, not server-driven) the row's answer is the player's
		/// own, for owners live and gone and previous ticks unset, ordinary and at the wrap.
		/// </summary>
		[Test]
		public void PendingTick_FromARow_IsThePlayersOwn()
		{
			var random = new Random(7);
			uint[] edges = { TimeManager.UNSET_TICK, 1u, 2u, 1000u, uint.MaxValue - 1u, uint.MaxValue };
			for (int i = 0; i < 2000; i++)
			{
				var owner = new NetworkConnection { ClientId = random.Next(3) == 0 ? -1 : random.Next(0, 5000) };
				uint localTick = i < edges.Length ? edges[i] : (uint)random.Next(1, int.MaxValue);
				uint previous = edges[random.Next(edges.Length)];
				if (random.Next(2) == 0)
				{
					previous = (uint)random.Next();
				}
				uint expected = OwnRule(false, true, false, true, owner, localTick, previous);
				Assert.AreEqual(expected, RowRule(owner, localTick, previous), $"owner {owner.ClientId}, local {localTick}, previous {previous}");
			}
		}

		/// <summary>The last resort: the tick after the previous one, unset after unset, and the wrap as the rule had it.</summary>
		[Test]
		public void NextReplicateTick_IsTheTickAfter()
		{
			Assert.AreEqual(TimeManager.UNSET_TICK, CharacterPredictionController.NextReplicateTick(TimeManager.UNSET_TICK));
			Assert.AreEqual(8u, CharacterPredictionController.NextReplicateTick(7u));
			Assert.AreEqual(0u, CharacterPredictionController.NextReplicateTick(uint.MaxValue));
		}

		/// <summary>A gone owner (no live connection): the server controls the player, so its pending tick is the server's own.</summary>
		[Test]
		public void PendingTick_WithNoLiveOwner_IsTheServersTick()
		{
			var gone = new NetworkConnection { ClientId = -1 };
			Assert.IsTrue(CharacterPredictionController.TryResolveServerPlayerPendingTick(gone, null, 4321u, out uint pending));
			Assert.AreEqual(4321u, pending);
			var live = new NetworkConnection { ClientId = 3 };
			Assert.IsFalse(CharacterPredictionController.TryResolveServerPlayerPendingTick(live, null, 4321u, out _),
				"a live owner whose replicate tick is unknown leaves it to the player's previous tick");
		}
	}
}
