using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;

namespace FishMMO.Shared
{
	/// <summary>
	/// The server's players, stepped from one place: one pre-tick and one tick subscription per time manager, a loop over a
	/// dense array, instead of two delegates on the time manager per player.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A player is never skipped (its owner's input must run on its tick), so unlike the NPCs' <see cref="ServerStepSchedule"/>
	/// nobody naps here. What it gives is the shape the batched stages need: every player's tick in one loop, in a stable
	/// order, so the work of all of them can be split into phases (all inputs dequeued, all motors stepped as one batch,
	/// all reconciles built) without each character owning a subscription.
	/// </para>
	/// <para>
	/// Order: members step in the order they joined, which is spawn order, as their own subscriptions did. One that leaves
	/// during the loop is cleared and the array compacted after it, so no member is skipped or stepped twice; one that joins
	/// during the loop first steps next tick.
	/// </para>
	/// <para>
	/// The whole loop is the character-prediction spot of the tick timer (one clock read pair per tick instead of one per
	/// player: the thread CPU clock is a system call).
	/// </para>
	/// </remarks>
	internal interface IPlayerStepped
	{
		/// <summary>The member's place in its schedule, or <see cref="PlayerTickSchedule.Unscheduled"/>.</summary>
		int PlayerScheduleIndex { get; set; }

		/// <summary>Its pre-tick work.</summary>
		void ScheduledPreTick();

		/// <summary>Its tick (up to its motor, when the motors are batched: <see cref="MotorStepBatch"/>).</summary>
		void ScheduledTick();

		/// <summary>
		/// The rest of a tick whose motor was held back for the batch, up to the player-state stage (the controllers ordered
		/// below <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/>); nothing otherwise.
		/// </summary>
		void ScheduledTickFinish();

		/// <summary>
		/// After the player-state stage (<see cref="CoreStages.PlayerState"/>): the controllers from
		/// <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/> on, and the tick's reconcile; nothing when the tick was not held.
		/// </summary>
		void ScheduledTickResume();
	}

	/// <summary>The players' tick schedule; see the type's remarks above.</summary>
	internal sealed class PlayerTickSchedule
	{
		/// <summary><see cref="IPlayerStepped.PlayerScheduleIndex"/> of a member in no schedule.</summary>
		internal const int Unscheduled = -1;

		private const int InitialCapacity = 256;

		/// <summary>The member at <paramref name="index"/> (tests).</summary>
		internal IPlayerStepped this[int index] => members[index];

		private static readonly Dictionary<TimeManager, PlayerTickSchedule> schedules = new Dictionary<TimeManager, PlayerTickSchedule>();

		private IPlayerStepped[] members = new IPlayerStepped[InitialCapacity];
		private int count;
		private int stepping = -1;
		private bool holes;

		/// <summary>Players stepped each tick.</summary>
		public int Count => count;

		/// <summary>The schedule for <paramref name="timeManager"/>, subscribed to its ticks on first use.</summary>
		public static PlayerTickSchedule For(TimeManager timeManager)
		{
			if (timeManager == null)
			{
				return null;
			}
			if (!schedules.TryGetValue(timeManager, out PlayerTickSchedule schedule))
			{
				schedule = new PlayerTickSchedule { timeManager = timeManager };
				schedules[timeManager] = schedule;
				timeManager.OnPreTick += schedule.PreTick;
				timeManager.OnTick += schedule.Tick;
			}
			return schedule;
		}

		/// <summary>Adds a player; it steps from the next tick on.</summary>
		public void Add(IPlayerStepped member)
		{
			if (member == null || member.PlayerScheduleIndex != Unscheduled)
			{
				return;
			}
			if (count == members.Length)
			{
				System.Array.Resize(ref members, members.Length * 2);
			}
			member.PlayerScheduleIndex = count;
			members[count++] = member;
		}

		/// <summary>Removes a player. During a loop its slot is cleared and the array compacted after the loop.</summary>
		public void Remove(IPlayerStepped member)
		{
			if (member == null)
			{
				return;
			}
			int index = member.PlayerScheduleIndex;
			member.PlayerScheduleIndex = Unscheduled;
			if (index < 0 || index >= count || !ReferenceEquals(members[index], member))
			{
				return;
			}
			if (stepping >= 0)
			{
				members[index] = null;
				holes = true;
				return;
			}
			RemoveAt(index);
		}

		/// <summary>Removes the member at <paramref name="index"/>, keeping the others in order.</summary>
		private void RemoveAt(int index)
		{
			for (int i = index + 1; i < count; ++i)
			{
				IPlayerStepped moved = members[i];
				members[i - 1] = moved;
				if (moved != null)
				{
					moved.PlayerScheduleIndex = i - 1;
				}
			}
			members[--count] = null;
		}

		/// <summary>Closes the gaps left by members that left during a loop, keeping order.</summary>
		private void Compact()
		{
			if (!holes)
			{
				return;
			}
			holes = false;
			int write = 0;
			for (int read = 0; read < count; ++read)
			{
				IPlayerStepped member = members[read];
				if (member == null)
				{
					continue;
				}
				members[write] = member;
				member.PlayerScheduleIndex = write;
				++write;
			}
			for (int i = write; i < count; ++i)
			{
				members[i] = null;
			}
			count = write;
		}

		/// <summary>Players whose step threw, since the process started. One player's fault costs the others nothing.</summary>
		public static long Failures;

		/// <summary>
		/// Counts a failed step and logs the 1st, 2nd, 4th ... 4096th, then every 65536th: a fault every player hits
		/// every tick stays readable. Counted, not timed: the prediction path reads no wall clock.
		/// </summary>
		private static void ReportFailure(IPlayerStepped member, Exception exception)
		{
			long n = ++Failures;
			bool log = n <= 4096 ? (n & (n - 1)) == 0 : (n & 0xFFFF) == 0;
			if (!log)
			{
				return;
			}
			string name = member is UnityEngine.Object unityObject && unityObject != null ? unityObject.name : member?.GetType().Name ?? "?";
			FishMMO.Logging.Log.Error("PlayerTickSchedule", $"A player's step threw ({Failures} so far); the others stepped. {name}: {exception}");
		}

		/// <summary>A schedule driven by hand (tests); <see cref="For"/> gives the time manager's.</summary>
		internal PlayerTickSchedule() { }

		/// <summary>The time manager this schedule ticks on; null for a schedule a test made.</summary>
		private TimeManager timeManager;

		/// <summary>
		/// Runs the player-state stage (<see cref="CoreStages.PlayerState"/>) in the server's Core world, between the two
		/// halves of every held tick. Nothing when there is no world (a test's schedule, or none started).
		/// </summary>
		private void RunPlayerStateStage()
		{
			if (timeManager is null || !CoreWorldHost.TryGet(timeManager.NetworkManager, out CoreWorldHost host))
			{
				return;
			}
			host.RunStage(CoreStages.PlayerState);
		}

		internal void PreTick()
		{
			int end = count;
			for (stepping = 0; stepping < end; ++stepping)
			{
				IPlayerStepped member = members[stepping];
				if (member != null)
				{
					try
					{
						member.ScheduledPreTick();
					}
					catch (Exception ex)
					{
						ReportFailure(member, ex);
					}
				}
			}
			stepping = -1;
			Compact();
		}

		/// <summary>Steps the motors held back this tick, timed as the motor spot of the tick.</summary>
		private static void StepMotors()
		{
			if (MotorStepBatch.Count == 0)
			{
				return;
			}
			long start = TickPhaseClock.NowWall();
			try
			{
				MotorStepBatch.StepAll();
			}
			finally
			{
				TickPhaseClock.AddSpotWall(TickPhaseClock.Spot.Motor, start);
			}
		}

		/// <summary>Ticks this schedule has stepped: picks the ticks the motor's batch shadow checks.</summary>
		private uint ticksStepped;

		internal void Tick()
		{
			TickPhaseClock.Stamp start = TickPhaseClock.Now();
			// Records the players' motor queries on the ticks the batch shadow checks (off unless the server turns it on).
			KinematicCharacterController.MotorQueryShadow.BeginTick(ticksStepped++);
			// A collision backend that mirrors moving colliders refreshes its world on the first query of a new tick.
			KinematicCharacterController.MotorCollisionTick.Current++;
			bool batched = MotorStepBatch.Mode != MotorStepMode.Inline;
			try
			{
				// Batched: every tick up to its motor, then every motor, then the rest of every tick (MotorStepBatch).
				MotorStepBatch.Collecting = batched;
				int end = count;
				for (stepping = 0; stepping < end; ++stepping)
				{
					IPlayerStepped member = members[stepping];
					if (member != null)
					{
						try
						{
							member.ScheduledTick();
						}
						catch (Exception ex)
						{
							ReportFailure(member, ex);
						}
					}
				}
				MotorStepBatch.Collecting = false;
				if (batched)
				{
					StepMotors();
					TickPhaseClock.Stamp finishStart = TickPhaseClock.Now();
					/* Every held tick up to the player-state stage, the stage once for all of them (its systems step each
					 * batched player's state together, on the workers), then the rest of every held tick. Each player's own
					 * controllers still run in their order; across players, everyone's state steps before anyone's
					 * abilities (an attacker acts after its victim's regeneration, as already happened for half the pairs). */
					for (stepping = 0; stepping < end; ++stepping)
					{
						IPlayerStepped member = members[stepping];
						if (member != null)
						{
							try
							{
								member.ScheduledTickFinish();
							}
							catch (Exception ex)
							{
								ReportFailure(member, ex);
							}
						}
					}
					RunPlayerStateStage();
					for (stepping = 0; stepping < end; ++stepping)
					{
						IPlayerStepped member = members[stepping];
						if (member != null)
						{
							try
							{
								member.ScheduledTickResume();
							}
							catch (Exception ex)
							{
								ReportFailure(member, ex);
							}
						}
					}
					TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterFinish, finishStart);
				}
			}
			finally
			{
				MotorStepBatch.Clear();
				stepping = -1;
				Compact();
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterPrediction, start);
				// After the spot: the shadow's batches are a check, not part of stepping players.
				KinematicCharacterController.MotorQueryShadow.EndTick();
			}
		}
	}
}
