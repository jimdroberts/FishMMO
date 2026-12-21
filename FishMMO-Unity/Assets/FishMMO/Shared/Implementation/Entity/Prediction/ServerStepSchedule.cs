using System;
using System.Collections.Generic;
using FishMMO.Core;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character the server steps from a <see cref="ServerStepSchedule"/> rather than from its own tick subscription.
	/// </summary>
	internal interface IServerStepped
	{
		/// <summary>Where the schedule holds this member: <see cref="ServerStepSchedule.Unscheduled"/>,
		/// <see cref="ServerStepSchedule.Awake"/>, or (zero and up) its timer handle while it sleeps. Written by the schedule
		/// only.</summary>
		int ScheduleSlot { get; set; }

		/// <summary>Index in the awake list while <see cref="ScheduleSlot"/> is <see cref="ServerStepSchedule.Awake"/>.
		/// Written by the schedule only.</summary>
		int AwakeIndex { get; set; }

		/// <summary>The phase of this member's periodic look: a fixed one, so a scene's sleepers spread over every tick.</summary>
		int NapPhase { get; }

		/// <summary>The member's pre-tick work.</summary>
		void ServerPreTick();

		/// <summary>
		/// The member's step. Returns the ticks until it next needs one: 0 or 1 to keep stepping every tick,
		/// <see cref="ServerStepDue.Never"/> when nothing is due, or a delay to sleep through.
		/// </summary>
		uint ServerStep();

		/// <summary>Called when the schedule puts the member to sleep, after its step.</summary>
		void OnNapped();

		/// <summary>Called when the schedule wakes the member: by request, on its due tick, or for its periodic look.</summary>
		void OnWoken();
	}

	/// <summary>
	/// A member whose step can stop at the NPC-state stage (<see cref="CoreStages.NpcState"/>): the first half runs its
	/// controllers up to the stage's point (those ordered below <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/>) and
	/// marks its <see cref="FishMMO.Core.NpcStep"/>; the schedule runs the stage once for every member that stopped there,
	/// then each member's second half.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="IServerStepped.ServerStep"/> stays the whole step in one go, with nothing handed to the stage: the schedule
	/// calls it for a member woken after the stage has run, and the member's own controllers then do all the work.
	/// </para>
	/// <para>
	/// A first half that ends the step (the quiet test skipped it, or nothing was staged) returns false with the step's
	/// answer; one that stops at the stage returns true, and its second half (<see cref="ServerStepFromStage"/>) gives the
	/// answer. A second half with nothing pending (the member left and came back meanwhile) does nothing and returns 0.
	/// </para>
	/// </remarks>
	internal interface IServerStepStaged : IServerStepped
	{
		/// <summary>
		/// The step up to the NPC-state stage. True when the member stopped there (its second half is pending); false when
		/// the step is already whole, with <paramref name="ticksUntilDue"/> what <see cref="IServerStepped.ServerStep"/>
		/// would have returned.
		/// </summary>
		bool ServerStepToStage(out uint ticksUntilDue);

		/// <summary>The rest of the step after the stage. Returns what <see cref="IServerStepped.ServerStep"/> returns.</summary>
		uint ServerStepFromStage();
	}

	/// <summary>
	/// Steps the server's NPCs from one tick subscription, and lets an NPC that has nothing due sleep out of the tick until
	/// the tick it next has work, or until something wakes it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> Every NPC used to hold its own <c>OnPreTick</c> and <c>OnTick</c> subscriptions, so a loaded scene with
	/// nobody in it still called into every NPC twice a tick only to find it idle and unseen. With two world scenes
	/// loaded and empty, that plumbing was most of the scene server's main thread. Then every NPC a player could see was
	/// stepped every tick even when nothing about it changed (standing in town at full health).
	/// </para>
	/// <para>
	/// <b>Sleeping.</b> A step returns how long the member can go without one (<see cref="IServerStepped.ServerStep"/>):
	/// an NPC reports the earliest of its timers (its next buff tick or expiry, its next cooldown expiry, its next
	/// regeneration pulse while a resource is below full, a pending observer push), or nothing at all. A member with two
	/// or more ticks to spare leaves the awake list and sleeps on a Core <see cref="TimerWheel"/> until that tick, seen or
	/// unseen alike. Anything that gives it work (damage, a buff, its brain asking for a cast, an observer arriving) wakes
	/// it at once through <see cref="Wake"/>.
	/// </para>
	/// <para>
	/// <b>The look.</b> No sleep runs past the member's next periodic look, once every <see cref="CheckTicks"/> ticks on its
	/// own phase, also when it has nothing due. The look is the safety net for a change that reached the character
	/// without waking it, as before timers existed; at one step in thirty it costs little next to what it guards, so an
	/// unseen NPC with nothing due keeps it rather than sleeping longer.
	/// </para>
	/// <para>
	/// <b>Membership changes during a pass</b> are safe: the awake list is walked by index, a member that leaves leaves a gap
	/// the walk passes over, and one woken mid-pass is appended and stepped in the same pass.
	/// </para>
	/// <para>
	/// <b>Order.</b> Awake members step in the order they woke. The gaps are closed between passes without moving anyone past
	/// anyone else, so the order within one copy of a scene depends on that copy alone: filling a gap with the last member
	/// would let an NPC falling asleep in one copy reorder the fight in another.
	/// </para>
	/// <para>
	/// <b>The NPC-state stage.</b> While any member can stop at the stage (<see cref="IServerStepStaged"/>), a tick runs in
	/// two passes: every awake member's first half (a staged member up to the stage, any other its whole step), then the
	/// stage once (<see cref="CoreStages.NpcState"/>) when a member stopped there, then the second half of each member that
	/// did, in the same order. Each NPC's own controllers still run in their order around the stage, exactly as a player's
	/// do around the player-state stage; across NPCs, everyone's first half runs before anyone's second (an attacker's cast
	/// lands after its target's movement, as it already did for the half of the pairs stepped in that order). Napping is
	/// decided from the same answer as before, once the step is whole: a member that finished in its first half naps there,
	/// one that stopped at the stage after its second half. A member woken or added after the stage has run steps whole, in
	/// one go, in the same tick, as a member woken mid-pass always did. A member removed between its halves does not get a
	/// second.
	/// </para>
	/// <para>
	/// <b>No allocation per tick.</b> Sleepers sit in arrays indexed by timer handle; the arrays and the wheel grow only when
	/// more members sleep at once than ever before.
	/// </para>
	/// </remarks>
	internal sealed class ServerStepSchedule : INetworkLoopStepCallback
	{
		/// <summary><see cref="IServerStepped.ScheduleSlot"/> of a member not in any schedule.</summary>
		internal const int Unscheduled = -2;

		/// <summary><see cref="IServerStepped.ScheduleSlot"/> of a member stepped every tick.</summary>
		internal const int Awake = -1;

		/// <summary>Ticks between a sleeping member's looks: one second at 30 Hz. No sleep is longer.</summary>
		internal const int CheckTicks = 30;

		/// <summary>The fewest ticks to spare for a member to sleep; one due next tick simply stays awake.</summary>
		internal const uint MinimumSleepTicks = 2;

		/// <summary>Wheel slots: a power of two above <see cref="CheckTicks"/>, so every sleep is one slot visit.</summary>
		private const int WheelSlots = 64;

		private const int InitialCapacity = 256;

		private static readonly Dictionary<NetworkLoopManager, ServerStepSchedule> schedules = new Dictionary<NetworkLoopManager, ServerStepSchedule>();

		/// <summary>The awake members in the order they woke; null where one left since <see cref="CloseGaps"/>.</summary>
		private readonly List<IServerStepped> awake = new List<IServerStepped>();
		private int gaps;
		private readonly Func<uint> tickSource;
		private readonly TimerWheel wheel;
		private readonly List<int> fired = new List<int>(InitialCapacity);
		private readonly List<IServerStepped> woken = new List<IServerStepped>(InitialCapacity);
		private IServerStepped[] sleepers = new IServerStepped[InitialCapacity];
		private int[] freeHandles = new int[InitialCapacity];
		private int freeCount;
		private int handleCount;

		/// <summary>Runs the NPC-state stage once (<see cref="CoreStages.NpcState"/>); null for none (a test's schedule).</summary>
		private readonly Action runStage;

		/// <summary>Members in the schedule that can stop at the stage (<see cref="IServerStepStaged"/>); 0 = the one-pass tick.</summary>
		private int stagedMembers;

		/// <summary>This tick's members that stopped at the stage, in the order they did.</summary>
		private readonly List<IServerStepStaged> atStage = new List<IServerStepStaged>(InitialCapacity);

		/// <summary>Members woken or added after this tick's stage ran: they step whole, after the second halves.</summary>
		private readonly List<IServerStepped> afterStage = new List<IServerStepped>(InitialCapacity);

		/// <summary>True from this tick's stage until its late members have stepped (wakes go to <see cref="afterStage"/>).</summary>
		private bool pastStage;

		/// <summary>NPC-state stage runs since the process started (for reports).</summary>
		public static long StageRuns;

		/// <summary>Of the NPC steps, those that stopped at the stage, since the process started (for reports).</summary>
		public static long StagedSteps;

		/// <summary>Members put to sleep since the process started (for reports).</summary>
		public static long Naps;

		/// <summary>Of <see cref="Naps"/>, those that slept to a timer of their own rather than to the look (for reports).</summary>
		public static long TimedNaps;

		/// <summary>Members woken early by a request since the process started (for reports).</summary>
		public static long Wakes;

		internal ServerStepSchedule(Func<uint> tickSource, Action runStage = null)
		{
			this.tickSource = tickSource;
			this.runStage = runStage;
			wheel = new TimerWheel(WheelSlots, InitialCapacity, tickSource());
		}

		/// <summary>
		/// The schedule for <paramref name="networkLoopManager"/>, registered on its tick steps on first use: the pre-tick on
		/// <see cref="NetworkLoopSteps.EarlyStateUpdate"/> (FishNet's <c>OnPreTick</c>), the tick on
		/// <see cref="NetworkLoopSteps.EarlyFixedUpdate"/> (<c>OnTick</c>).
		/// </summary>
		public static ServerStepSchedule For(NetworkLoopManager networkLoopManager)
		{
			if (networkLoopManager == null)
			{
				return null;
			}
			if (!schedules.TryGetValue(networkLoopManager, out ServerStepSchedule schedule))
			{
				schedule = new ServerStepSchedule(() => networkLoopManager.Tick, () =>
				{
					if (CoreWorldHost.TryGet(networkLoopManager.CoreManager, out CoreWorldHost host))
					{
						host.RunStage(CoreStages.NpcState);
					}
				});
				schedules[networkLoopManager] = schedule;
				networkLoopManager.RegisterNetworkLoopStepCallbacks(schedule);
			}
			return schedule;
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate | NetworkLoopSteps.EarlyFixedUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			if (networkLoopStep == NetworkLoopSteps.EarlyStateUpdate)
			{
				PreTick();
			}
			else if (networkLoopStep == NetworkLoopSteps.EarlyFixedUpdate)
			{
				Tick();
			}
		}

		/// <summary>Members stepped every tick.</summary>
		public int AwakeCount => awake.Count - gaps;

		/// <summary>Members asleep.</summary>
		public int NappingCount => wheel.Count;

		/// <summary>The look bucket a member of <paramref name="phase"/> has: its look falls on ticks equal to it modulo <see cref="CheckTicks"/>.</summary>
		internal static int BucketFor(int phase) => (int)((uint)phase % CheckTicks);

		/// <summary>Ticks after <paramref name="tick"/> to the next look of a member of <paramref name="phase"/>: 1 to <see cref="CheckTicks"/>.</summary>
		internal static uint TicksToLook(uint tick, int phase)
		{
			uint bucket = (uint)BucketFor(phase);
			uint now = tick % CheckTicks;
			uint ahead = (bucket + CheckTicks - now) % CheckTicks;
			return ahead == 0u ? CheckTicks : ahead;
		}

		/// <summary>The tick a member stepped on <paramref name="tick"/> sleeps to: its own due tick, or its look if that is sooner.</summary>
		internal static uint SleepUntil(uint tick, int phase, uint ticksUntilDue, out bool timed)
		{
			uint look = TicksToLook(tick, phase);
			timed = ticksUntilDue < look;
			return tick + (timed ? ticksUntilDue : look);
		}

		/// <summary>The tick <paramref name="member"/> sleeps to, while it sleeps.</summary>
		internal bool TryGetWakeTick(IServerStepped member, out uint tick)
		{
			tick = 0u;
			return member != null && member.ScheduleSlot >= 0 && wheel.TryGetDue(member.ScheduleSlot, out tick);
		}

		/// <summary>Adds a member, awake.</summary>
		public void Add(IServerStepped member)
		{
			if (member == null || member.ScheduleSlot != Unscheduled)
			{
				return;
			}
			if (member is IServerStepStaged)
			{
				++stagedMembers;
			}
			AddAwake(member);
		}

		/// <summary>Removes a member wherever it is.</summary>
		public void Remove(IServerStepped member)
		{
			if (member == null)
			{
				return;
			}
			int slot = member.ScheduleSlot;
			if (slot != Unscheduled && member is IServerStepStaged)
			{
				--stagedMembers;
			}
			if (slot == Awake)
			{
				RemoveAwakeAt(member.AwakeIndex);
			}
			else if (slot >= 0)
			{
				wheel.Cancel(slot);
				ReleaseHandle(slot);
			}
			member.ScheduleSlot = Unscheduled;
		}

		/// <summary>Wakes a sleeping member at once. Returns false when it was not asleep.</summary>
		public bool Wake(IServerStepped member)
		{
			if (member == null || member.ScheduleSlot < 0)
			{
				return false;
			}
			int handle = member.ScheduleSlot;
			wheel.Cancel(handle);
			ReleaseHandle(handle);
			AddAwake(member);
			++Wakes;
			member.OnWoken();
			return true;
		}

		/// <summary>The sleepers due this tick (their own tick, or their look) wake, then every awake member's pre-tick runs.</summary>
		internal void PreTick()
		{
			CloseGaps();
			fired.Clear();
			wheel.Advance(tickSource(), fired);
			woken.Clear();
			for (int i = 0; i < fired.Count; i++)
			{
				int handle = fired[i];
				IServerStepped member = sleepers[handle];
				ReleaseHandle(handle);
				if (member == null)
				{
					continue;
				}
				AddAwake(member);
				woken.Add(member);
			}
			fired.Clear();
			// Woken after all of them are awake: OnWoken may not wake or remove anything here, but stay safe if it does.
			for (int i = 0; i < woken.Count; i++)
			{
				woken[i].OnWoken();
			}
			woken.Clear();

			for (int i = 0; i < awake.Count; i++)
			{
				awake[i]?.ServerPreTick();
			}
		}

		/// <summary>Every awake member steps; one with ticks to spare sleeps until it next has work, or until its look.</summary>
		internal void Tick()
		{
			CloseGaps();
			if (stagedMembers > 0)
			{
				TickStaged();
				return;
			}
			uint tick = tickSource();
			for (int i = 0; i < awake.Count; i++)
			{
				IServerStepped member = awake[i];
				if (member == null)
				{
					continue;
				}
				uint untilDue = member.ServerStep();
				// A member that left during its own step has nothing here to put to sleep.
				if (untilDue >= MinimumSleepTicks && ReferenceEquals(awake[i], member))
				{
					Nap(member, tick, untilDue);
				}
			}
		}

		/// <summary>
		/// The two-pass tick (see the type's remarks): first halves, the NPC-state stage, second halves, then whole steps for
		/// anyone woken after the stage.
		/// </summary>
		private void TickStaged()
		{
			uint tick = tickSource();
			atStage.Clear();
			afterStage.Clear();

			// First halves. Walked by index as the one-pass tick is: gaps are passed over, and a member woken meanwhile is
			// appended and reached in this pass.
			for (int i = 0; i < awake.Count; i++)
			{
				IServerStepped member = awake[i];
				if (member == null)
				{
					continue;
				}
				uint untilDue;
				bool stopped = false;
				if (member is IServerStepStaged staged)
				{
					stopped = staged.ServerStepToStage(out untilDue);
					if (stopped)
					{
						atStage.Add(staged);
					}
				}
				else
				{
					untilDue = member.ServerStep();
				}
				if (!stopped && untilDue >= MinimumSleepTicks && ReferenceEquals(awake[i], member))
				{
					Nap(member, tick, untilDue);
				}
			}

			if (atStage.Count == 0)
			{
				return;
			}

			pastStage = true;
			try
			{
				StagedSteps += atStage.Count;
				++StageRuns;
				runStage?.Invoke();

				// Second halves, in the order the first halves stopped. One that left between its halves gets none.
				for (int k = 0; k < atStage.Count; k++)
				{
					IServerStepStaged member = atStage[k];
					if (member.ScheduleSlot != Awake)
					{
						continue;
					}
					uint untilDue = member.ServerStepFromStage();
					if (member.ScheduleSlot == Awake && untilDue >= MinimumSleepTicks)
					{
						Nap(member, tick, untilDue);
					}
				}

				// Woken or added after the stage: the whole step, in one go, as a member woken mid-pass always got.
				for (int k = 0; k < afterStage.Count; k++)
				{
					IServerStepped member = afterStage[k];
					if (member.ScheduleSlot != Awake)
					{
						continue;
					}
					uint untilDue = member.ServerStep();
					if (member.ScheduleSlot == Awake && untilDue >= MinimumSleepTicks)
					{
						Nap(member, tick, untilDue);
					}
				}
			}
			finally
			{
				pastStage = false;
				atStage.Clear();
				afterStage.Clear();
			}
		}

		/// <summary>Takes an awake member out of the awake list and sleeps it until its due tick or its look.</summary>
		private void Nap(IServerStepped member, uint tick, uint untilDue)
		{
			RemoveAwakeAt(member.AwakeIndex);
			uint wakeTick = SleepUntil(tick, member.NapPhase, untilDue, out bool timed);
			int handle = AcquireHandle();
			sleepers[handle] = member;
			member.ScheduleSlot = handle;
			wheel.Schedule(handle, wakeTick);
			++Naps;
			if (timed)
			{
				++TimedNaps;
			}
			member.OnNapped();
		}

		private int AcquireHandle()
		{
			if (freeCount > 0)
			{
				return freeHandles[--freeCount];
			}
			if (handleCount == sleepers.Length)
			{
				// Only when more members sleep at once than ever before: a warm schedule never grows.
				int size = sleepers.Length * 2;
				Array.Resize(ref sleepers, size);
				Array.Resize(ref freeHandles, size);
				wheel.EnsureCapacity(size);
			}
			return handleCount++;
		}

		private void ReleaseHandle(int handle)
		{
			sleepers[handle] = null;
			freeHandles[freeCount++] = handle;
		}

		private void AddAwake(IServerStepped member)
		{
			member.ScheduleSlot = Awake;
			member.AwakeIndex = awake.Count;
			awake.Add(member);
			if (pastStage)
			{
				afterStage.Add(member);
			}
		}

		private void RemoveAwakeAt(int index)
		{
			if (index < 0 || index >= awake.Count || awake[index] == null)
			{
				return;
			}
			awake[index] = null;
			++gaps;
		}

		/// <summary>Closes the gaps left since the last pass, keeping the order. Never called while the list is walked.</summary>
		private void CloseGaps()
		{
			if (gaps == 0)
			{
				return;
			}
			int to = 0;
			for (int from = 0; from < awake.Count; from++)
			{
				IServerStepped member = awake[from];
				if (member == null)
				{
					continue;
				}
				if (to != from)
				{
					awake[to] = member;
					member.AwakeIndex = to;
				}
				++to;
			}
			awake.RemoveRange(to, awake.Count - to);
			gaps = 0;
		}
	}
}
