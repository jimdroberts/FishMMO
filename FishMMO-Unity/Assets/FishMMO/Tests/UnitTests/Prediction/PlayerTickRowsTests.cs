using System;
using System.Collections.Generic;
using FishMMO.Shared;
using Nucleus.Managers.NetworkLoop;
using NUnit.Framework;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The players' walks from the schedule's rows (<see cref="PlayerWalk.Rows"/>): the same work, in the same order, as the
	/// walks without them; a member that is not a prediction controller (whose own step marks its work) is called in every
	/// pass; the check mode changes nothing. And the last resort for a row's pending tick: the tick after the previous one.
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

			/// <summary>
			/// Its own step (the network loop's fixed update of its system, between the batch's opening and its phases),
			/// holding its motor back for the batch as the prediction controller's replicate does.
			/// </summary>
			public void OwnStep()
			{
				MotorStepBatch.Collecting = MotorStepBatch.Mode != MotorStepMode.Inline;
				try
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
				finally
				{
					MotorStepBatch.Collecting = false;
				}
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
		/// One tick's fixed update: the schedule opens the batch, every player scheduled at its start takes its own step in
		/// join order unless it left meanwhile (the network loop steps each player's system, and a despawned one no more), then
		/// the schedule works the batch's phases.
		/// </summary>
		private static void Tick(PlayerTickSchedule schedule)
		{
			schedule.BeginTick();
			var stepping = new List<Player>();
			for (int i = 0; i < schedule.Count; ++i)
			{
				stepping.Add((Player)schedule[i]);
			}
			foreach (Player player in stepping)
			{
				if (player.PlayerScheduleIndex != PlayerTickSchedule.Unscheduled)
				{
					player.OwnStep();
				}
			}
			schedule.FinishTick();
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
				Tick(schedule);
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
			for (int seed = 1; seed <= 40; seed++)
			{
				List<string> without = Run(PlayerTickRowsMode.Off, seed, 12, out int f0, out int r0);
				List<string> with = Run(PlayerTickRowsMode.On, seed, 12, out int f1, out int r1);
				CollectionAssert.AreEqual(without, with, $"seed {seed}");
				Assert.AreEqual(f0, f1, "a member that is not a prediction controller is called in every finishing pass");
				Assert.AreEqual(r0, r1, "and in every resuming pass");
			}
		}

		/// <summary>The check mode does exactly what the walk without rows does, and finds nothing wrong in an honest run.</summary>
		[Test]
		public void Check_ChangesNothing_AndFindsNothingWrong()
		{
			long wrong = PlayerWalk.RowsDisagreed;
			for (int seed = 1; seed <= 20; seed++)
			{
				List<string> without = Run(PlayerTickRowsMode.Off, seed, 10, out int f0, out int r0);
				List<string> checking = Run(PlayerTickRowsMode.Check, seed, 10, out int f1, out int r1);
				CollectionAssert.AreEqual(without, checking, $"seed {seed}");
				Assert.AreEqual(f0, f1, "every finishing pass is still called");
				Assert.AreEqual(r0, r1, "every resuming pass is still called");
			}
			Assert.AreEqual(wrong, PlayerWalk.RowsDisagreed);
		}

		/// <summary>
		/// A member that is not a prediction controller has no step that marks its work, so the rows call it in every finishing
		/// and resuming pass, with work or without, exactly as the walk without them does.
		/// </summary>
		[Test]
		public void Rows_CallAMemberThatIsNotAPredictionControllerInEveryPass()
		{
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			var still = new Player("still", log) { HasMotor = false };
			var moving = new Player("moving", log);
			schedule.Add(still);
			schedule.Add(moving);
			PlayerWalk.Rows = PlayerTickRowsMode.On;
			Tick(schedule);
			still.FinishCalls = still.ResumeCalls = moving.FinishCalls = moving.ResumeCalls = 0;
			Tick(schedule);
			Assert.AreEqual(1, still.FinishCalls);
			Assert.AreEqual(1, still.ResumeCalls);
			Assert.AreEqual(1, moving.FinishCalls);
			Assert.AreEqual(1, moving.ResumeCalls);
			CollectionAssert.Contains(log, "resume moving", "the held tick was finished and resumed");
			PlayerWalk.Rows = PlayerTickRowsMode.Off;
			Tick(schedule);
			Assert.AreEqual(2, still.FinishCalls, "without the rows every member is called too");
			Assert.AreEqual(2, still.ResumeCalls);
		}

		// ── The pre-tick from a row ─────────────────────────────────────────────

		/// <summary>The last resort: the tick after the previous one, unset after unset, and the wrap as the rule had it.</summary>
		[Test]
		public void NextReplicateTick_IsTheTickAfter()
		{
			Assert.AreEqual(NetworkLoopManager.UnsetTick, CharacterPredictionController.NextReplicateTick(NetworkLoopManager.UnsetTick));
			Assert.AreEqual(8u, CharacterPredictionController.NextReplicateTick(7u));
			Assert.AreEqual(0u, CharacterPredictionController.NextReplicateTick(uint.MaxValue));
		}
	}
}
