using System;
using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The server's NPC step schedule: one subscription steps every awake NPC; one with nothing due sleeps out of the tick
	/// on a Core timer wheel until its own due tick or its look (once every <see cref="ServerStepSchedule.CheckTicks"/>),
	/// whichever is sooner, and a request wakes it at once.
	/// </summary>
	[TestFixture]
	public class ServerStepScheduleTests
	{
		private sealed class Member : IServerStepped
		{
			public int ScheduleSlot { get; set; } = ServerStepSchedule.Unscheduled;
			public int AwakeIndex { get; set; }
			public int NapPhase { get; set; }
			public bool Idle;
			/// <summary>What an idle step reports: ticks until it next needs one.</summary>
			public uint Due = ServerStepDue.Never;
			public int PreTicks, Steps, Naps, Wakes;
			public readonly List<uint> StepTicks = new List<uint>();
			public Func<uint> Clock;
			public Action DuringStep;

			public Action DuringPreTick;

			public void ServerPreTick()
			{
				++PreTicks;
				DuringPreTick?.Invoke();
			}

			public uint ServerStep()
			{
				++Steps;
				if (Clock != null)
				{
					StepTicks.Add(Clock());
				}
				DuringStep?.Invoke();
				return Idle ? Due : 0u;
			}

			public void OnNapped() => ++Naps;
			public void OnWoken() => ++Wakes;
		}

		private uint tick;
		private ServerStepSchedule schedule;

		[SetUp]
		public void SetUp()
		{
			tick = 1000;
			schedule = new ServerStepSchedule(() => tick);
		}

		private void RunTick()
		{
			schedule.PreTick();
			schedule.Tick();
			++tick;
		}

		[Test]
		public void AwakeMembers_PreTickAndStep_EveryTick()
		{
			var a = new Member();
			var b = new Member();
			schedule.Add(a);
			schedule.Add(b);
			for (int i = 0; i < 5; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(5, a.PreTicks);
			LogAssert.AreEqual(5, a.Steps);
			LogAssert.AreEqual(5, b.Steps);
			LogAssert.AreEqual(2, schedule.AwakeCount);
		}

		[Test]
		public void AnIdleMember_Naps_AndIsLookedAtOncePerCycle()
		{
			var idle = new Member { Idle = true, NapPhase = 7 };
			schedule.Add(idle);
			RunTick();
			LogAssert.AreEqual(1, idle.Naps, "it naps after the step that reported it idle");
			LogAssert.AreEqual(0, schedule.AwakeCount);
			LogAssert.AreEqual(1, schedule.NappingCount);

			int stepsBefore = idle.Steps;
			for (int i = 0; i < ServerStepSchedule.CheckTicks * 3; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(stepsBefore + 3, idle.Steps, "one look per cycle, not one per tick");
			LogAssert.AreEqual(1, schedule.NappingCount, "still idle at each look: back to sleep");
		}

		[Test]
		public void TheLook_LandsOnTheMembersOwnPhase_SoNappersSpreadOverTheCycle()
		{
			var members = new List<Member>();
			for (int phase = 0; phase < ServerStepSchedule.CheckTicks; phase++)
			{
				var m = new Member { Idle = true, NapPhase = phase };
				members.Add(m);
				schedule.Add(m);
			}
			RunTick(); // every one naps
			for (int i = 0; i < ServerStepSchedule.CheckTicks; i++)
			{
				int before = 0;
				foreach (Member m in members)
				{
					before += m.Steps;
				}
				RunTick();
				int after = 0;
				foreach (Member m in members)
				{
					after += m.Steps;
				}
				LogAssert.AreEqual(1, after - before, "exactly one napper looked at per tick");
			}
		}

		[Test]
		public void Wake_StepsAMemberAgain_EveryTick()
		{
			var m = new Member { Idle = true, NapPhase = 3 };
			schedule.Add(m);
			RunTick();
			LogAssert.AreEqual(1, schedule.NappingCount);

			m.Idle = false;
			LogAssert.IsTrue(schedule.Wake(m));
			LogAssert.AreEqual(1, m.Wakes);
			LogAssert.IsFalse(schedule.Wake(m), "waking an awake member does nothing");
			int steps = m.Steps;
			for (int i = 0; i < 4; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(steps + 4, m.Steps);
			LogAssert.AreEqual(0, schedule.NappingCount);
		}

		[Test]
		public void AMemberWokenMidPass_StepsInTheSamePass()
		{
			var sleeper = new Member { Idle = true, NapPhase = 20 }; // not the bucket the next tick looks at
			var waker = new Member();
			schedule.Add(sleeper);
			schedule.Add(waker);
			RunTick();
			LogAssert.AreEqual(1, schedule.NappingCount);

			sleeper.Idle = false;
			waker.DuringStep = () => schedule.Wake(sleeper);
			int steps = sleeper.Steps;
			schedule.PreTick();
			schedule.Tick();
			LogAssert.AreEqual(steps + 1, sleeper.Steps, "appended during the pass, and stepped in it");
		}

		[Test]
		public void AMemberLeavingDuringItsOwnStep_DoesNotCostTheNextOneItsStep()
		{
			var a = new Member();
			var b = new Member();
			var c = new Member();
			schedule.Add(a);
			schedule.Add(b);
			schedule.Add(c);
			a.DuringStep = () => schedule.Remove(a);
			schedule.PreTick();
			schedule.Tick();
			LogAssert.AreEqual(1, b.Steps);
			LogAssert.AreEqual(1, c.Steps);
			LogAssert.AreEqual(2, schedule.AwakeCount);
			LogAssert.AreEqual(ServerStepSchedule.Unscheduled, a.ScheduleSlot);
		}

		[Test]
		public void AMemberRemovedDuringThePreTick_DoesNotCostAnotherItsPreTick()
		{
			var first = new Member();
			var second = new Member();
			var third = new Member();
			schedule.Add(first);
			schedule.Add(second);
			schedule.Add(third);
			first.DuringPreTick = () => schedule.Remove(first);
			RunTick();
			LogAssert.AreEqual(1, second.PreTicks);
			LogAssert.AreEqual(1, third.PreTicks);
			LogAssert.AreEqual(2, schedule.AwakeCount);
		}

		/// <summary>The order one copy's members step in, while they sleep, wake and leave: with and without another copy's beside them.</summary>
		[Test]
		public void TheOrderWithinACopy_DoesNotDependOnAnotherCopysMembers()
		{
			List<string> alone = StepOrderOfOneCopy(false);
			List<string> beside = StepOrderOfOneCopy(true);
			Assert.Greater(alone.Count, 1000);
			CollectionAssert.AreEqual(alone, beside);
		}

		private List<string> StepOrderOfOneCopy(bool withAnother)
		{
			SetUp();
			var order = new List<string>();
			var mine = new List<Member>();
			var theirs = new List<Member>();
			var myChoices = new System.Random(5);
			var theirChoices = new System.Random(9);
			for (int i = 0; i < 12; i++)
			{
				int number = i;
				var member = new Member { NapPhase = i * 7 };
				member.DuringStep = () => order.Add($"{tick}:{number}");
				mine.Add(member);
				schedule.Add(member);
				if (withAnother)
				{
					var other = new Member { NapPhase = i * 5 };
					theirs.Add(other);
					schedule.Add(other);
				}
			}
			for (int t = 0; t < 400; t++)
			{
				Stir(mine, myChoices);
				Stir(theirs, theirChoices);
				RunTick();
			}
			return order;
		}

		private void Stir(List<Member> members, System.Random choices)
		{
			foreach (Member member in members)
			{
				switch (choices.Next(12))
				{
					case 0: member.Idle = true; member.Due = (uint)choices.Next(2, 40); break;
					case 1: member.Idle = false; schedule.Wake(member); break;
					case 2: schedule.Remove(member); break;
					case 3: schedule.Add(member); break;
				}
			}
		}

		[Test]
		public void RemovingANapper_TakesItOutOfItsBucket()
		{
			var m = new Member { Idle = true, NapPhase = 2 };
			schedule.Add(m);
			RunTick();
			schedule.Remove(m);
			LogAssert.AreEqual(0, schedule.NappingCount);
			int steps = m.Steps;
			for (int i = 0; i < ServerStepSchedule.CheckTicks * 2; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(steps, m.Steps, "a removed member is never stepped again");
		}

		[Test]
		public void ATimedMember_SleepsUntilItsOwnDueTick_AndStepsOnIt()
		{
			// Phase chosen so the look is far away: the timer, not the look, wakes it.
			uint first = tick;
			var m = new Member { Idle = true, Due = 7, NapPhase = (int)((first + 20u) % ServerStepSchedule.CheckTicks), Clock = () => tick };
			schedule.Add(m);
			RunTick();
			LogAssert.AreEqual(1, schedule.NappingCount);
			LogAssert.IsTrue(schedule.TryGetWakeTick(m, out uint wake));
			LogAssert.AreEqual(first + 7u, wake, "it sleeps to the tick it reported");
			m.Due = ServerStepDue.Never;
			for (int i = 0; i < 10; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(2, m.Steps, "stepped once at the start and once on its due tick, never between");
			LogAssert.AreEqual(first + 7u, m.StepTicks[1]);
		}

		[Test]
		public void ADueTickPastTheLook_WakesAtTheLook()
		{
			uint first = tick;
			var m = new Member { Idle = true, Due = 500, NapPhase = (int)((first + 5u) % ServerStepSchedule.CheckTicks), Clock = () => tick };
			schedule.Add(m);
			RunTick();
			LogAssert.IsTrue(schedule.TryGetWakeTick(m, out uint wake));
			LogAssert.AreEqual(first + 5u, wake, "no sleep runs past the member's look");
			LogAssert.AreEqual(5u, ServerStepSchedule.TicksToLook(first, m.NapPhase));
		}

		[Test]
		public void TheLook_IsOneToCheckTicksAway()
		{
			for (int phase = 0; phase < ServerStepSchedule.CheckTicks; phase++)
			{
				uint ahead = ServerStepSchedule.TicksToLook(tick, phase);
				LogAssert.IsTrue(ahead >= 1u && ahead <= ServerStepSchedule.CheckTicks);
				LogAssert.AreEqual((uint)ServerStepSchedule.BucketFor(phase), (tick + ahead) % ServerStepSchedule.CheckTicks);
			}
		}

		[Test]
		public void AMemberDueNextTick_StaysAwake()
		{
			var m = new Member { Idle = true, Due = 1 };
			schedule.Add(m);
			for (int i = 0; i < 5; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(0, schedule.NappingCount);
			LogAssert.AreEqual(5, m.Steps);
		}

		[Test]
		public void AnEarlyWake_DropsTheTimer()
		{
			var m = new Member { Idle = true, Due = 10, NapPhase = (int)((tick + 25u) % ServerStepSchedule.CheckTicks), Clock = () => tick };
			schedule.Add(m);
			RunTick();
			RunTick();
			LogAssert.IsTrue(schedule.Wake(m));
			m.Idle = false;
			int steps = m.Steps;
			for (int i = 0; i < 12; i++)
			{
				RunTick();
			}
			LogAssert.AreEqual(steps + 12, m.Steps, "awake: once a tick, the old timer does not step it twice");
			LogAssert.IsFalse(schedule.TryGetWakeTick(m, out _));
		}

		[Test]
		public void ManySleepers_GetTheirOwnTicks()
		{
			var members = new List<Member>();
			uint first = tick;
			for (int i = 0; i < 300; i++)
			{
				// More than the schedule's first capacity, so the handle arrays grow once.
				var m = new Member { Idle = true, Due = 2u + (uint)(i % 20), NapPhase = (int)((first + 29u) % ServerStepSchedule.CheckTicks), Clock = () => tick };
				members.Add(m);
				schedule.Add(m);
			}
			RunTick();
			LogAssert.AreEqual(300, schedule.NappingCount);
			for (int i = 0; i < 25; i++)
			{
				RunTick();
			}
			for (int i = 0; i < members.Count; i++)
			{
				LogAssert.AreEqual(first + 2u + (uint)(i % 20), members[i].StepTicks[1], $"member {i}");
			}
		}

		[Test]
		public void AWarmSchedule_WithSleepingAndWakingMembers_AllocatesNothing()
		{
			var members = new List<Member>();
			for (int i = 0; i < 400; i++)
			{
				members.Add(new Member { Idle = true, Due = 2u + (uint)(i % 37), NapPhase = i });
			}
			// Some members wake others mid-pass, as damage or a cast request would.
			for (int i = 0; i < 400; i += 7)
			{
				Member other = members[(i + 3) % 400];
				members[i].DuringStep = () => schedule.Wake(other);
			}
			foreach (Member m in members)
			{
				schedule.Add(m);
			}
			for (int i = 0; i < 200; i++)
			{
				RunTick();
			}
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 200; i++)
			{
				RunTick();
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			LogAssert.AreEqual(0L, bytes, "a warm schedule's ticks allocate nothing, sleeping, waking and timing out alike");
			LogAssert.IsTrue(ServerStepSchedule.Wakes > 0 && schedule.NappingCount > 0, "the run did sleep and wake");
		}
	}
}
