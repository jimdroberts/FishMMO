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

		/// <summary>
		/// The scene it stands in now, whose copy it is grouped with (<see cref="PlayerCopy"/>); an invalid scene puts it with
		/// the players of no copy. Main thread.
		/// </summary>
		UnityEngine.SceneManagement.Scene StepScene => default;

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

		/// <summary>
		/// After every player's <see cref="ScheduledTickResume"/>, when reconciles are held
		/// (<see cref="CharacterPredictionController.HoldReconciles"/>): writes the one this tick built. Main thread.
		/// </summary>
		void ScheduledTickSend() { }

		/// <summary>
		/// False only when <see cref="ScheduledTickFinish"/> would do nothing now: asked right after the member's tick, while it
		/// is at hand, so a walk from the schedule's rows (<see cref="PlayerWalk.Rows"/>) can pass over it. True by default.
		/// </summary>
		bool HasTickToFinish => true;

		/// <summary>As <see cref="HasTickToFinish"/>, for <see cref="ScheduledTickResume"/>; asked right after the finishing pass.</summary>
		bool HasTickToResume => true;
	}

	/// <summary>The order each phase of the players' tick walks them in (<see cref="PlayerWalk.Order"/>).</summary>
	public enum PlayerWalkOrder
	{
		/// <summary>The order they joined in, whatever copy each is in.</summary>
		Joined = 0,
		/// <summary>
		/// One scene copy after another (<see cref="SceneCopy.Number"/>), each copy's players in the order they joined: the
		/// order the copies' work has when it runs side by side.
		/// </summary>
		ByCopy = 1,
	}

	/// <summary>How the players' tick walks use the schedule's own rows (<see cref="PlayerWalk.Rows"/>).</summary>
	public enum PlayerTickRowsMode
	{
		/// <summary>Every phase calls every player through <see cref="IPlayerStepped"/>.</summary>
		Off = 0,
		/// <summary>
		/// The pre-tick is worked out from the schedule's rows without calling the players; the other phases call each player
		/// directly, and the finishing and resuming passes call only those their rows say have work.
		/// </summary>
		On = 1,
		/// <summary>
		/// As <see cref="Off"/>, with the rows kept and asked beside it: every answer they would have given is compared with
		/// what the players did (<see cref="PlayerWalk.RowsChecked"/>, <see cref="PlayerWalk.RowsDisagreed"/>).
		/// </summary>
		Check = 2,
	}

	/// <summary>How the server walks its players each tick.</summary>
	public static class PlayerWalk
	{
		/// <summary>
		/// The order the phases walk the players in: the order they joined unless the server says otherwise. Inside one copy
		/// it is the same either way; between copies, only what reaches outside a copy can tell.
		/// </summary>
		public static PlayerWalkOrder Order = PlayerWalkOrder.Joined;

		/// <summary>
		/// Whether the walks use the schedule's rows (<see cref="PlayerTickRowsMode"/>); off unless the server says otherwise.
		/// Read once at the start of each pre-tick and each tick.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why.</b> At two thousand players every walk paid for reaching each player again: its object, then its network
		/// object, then its clock, each a cache miss, before any work. The pre-tick did nothing else; the finishing and resuming
		/// passes called players with nothing held.
		/// </para>
		/// <para>
		/// <b>What it changes: nothing a player or a connection can see.</b> The pre-tick's three values are worked out from
		/// the owner the schedule keeps for each player and written to the player in the same order, with the same answer
		/// (<see cref="CharacterPredictionController.TryResolveServerPlayerPendingTick"/>; only on a dedicated server, in join
		/// order, otherwise the players' own pre-ticks run). A pass is left out only for a player whose own state, read right
		/// after its previous pass, said that pass would return at once; every other is called as before, in the same order.
		/// A held tick clears the mark on its player-state step at the place it found the step when it set the mark, while the
		/// store has kept its shape, instead of looking the step up again through the character's link.
		/// </para>
		/// <para>
		/// <b>What it rests on.</b> Only a player's own tick holds its motor and only its own finishing pass leaves the rest of
		/// its tick pending, so the marks read from its state then cannot miss work; a player's owner changes only through its
		/// network object's ownership change, which tells the schedule (<see cref="PlayerTickSchedule.NoteOwner"/>).
		/// <see cref="PlayerTickRowsMode.Check"/> compares every one of these answers through a run.
		/// </para>
		/// </remarks>
		public static PlayerTickRowsMode Rows = PlayerTickRowsMode.Off;

		/// <summary>
		/// <see cref="PlayerTickRowsMode.Check"/>: answers compared (a pre-tick worked out from the rows, or a pass the rows would
		/// have left out), and those that differed from what the player did. Main thread.
		/// </summary>
		public static long RowsChecked, RowsDisagreed;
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

		/* The schedule's rows, by place, kept beside members (moved, grown and cleared with them, whatever the mode). */
		/// <summary>Each member as a prediction controller, or null (a test's member): the direct calls of <see cref="PlayerWalk.Rows"/>.</summary>
		private CharacterPredictionController[] players = new CharacterPredictionController[InitialCapacity];
		/// <summary>Each player's owner, as its network object holds it: kept up to date by <see cref="NoteOwner"/>.</summary>
		private FishNet.Connection.NetworkConnection[] owners = new FishNet.Connection.NetworkConnection[InitialCapacity];
		/// <summary>The passes each member may have work in (<see cref="FinishWork"/>, <see cref="ResumeWork"/>).</summary>
		private byte[] work = new byte[InitialCapacity];

		private const byte FinishWork = 1, ResumeWork = 2, AllWork = FinishWork | ResumeWork;

		/// <summary>The rows mode of the tick under way (read once at its start).</summary>
		private PlayerTickRowsMode rows;
		/// <summary>True while the last tick kept the work marks; a tick that starts using them without it marks everyone.</summary>
		private bool workKept;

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
				System.Array.Resize(ref players, members.Length);
				System.Array.Resize(ref owners, members.Length);
				System.Array.Resize(ref work, members.Length);
			}
			member.PlayerScheduleIndex = count;
			CharacterPredictionController player = member as CharacterPredictionController;
			players[count] = player;
			owners[count] = player is not null ? player.ScheduleOwner : null;
			// Every pass until its own state says otherwise.
			work[count] = AllWork;
			members[count++] = member;
		}

		/// <summary>
		/// Keeps the owner of <paramref name="player"/> its rows hold up to date: called by the player whenever its network
		/// object changes owner on the server (main thread).
		/// </summary>
		internal void NoteOwner(CharacterPredictionController player)
		{
			int index = player is not null ? ((IPlayerStepped)player).PlayerScheduleIndex : Unscheduled;
			if (index >= 0 && index < count && ReferenceEquals(members[index], player))
			{
				owners[index] = player.ScheduleOwner;
			}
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
				players[index] = null;
				owners[index] = null;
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
				players[i - 1] = players[i];
				owners[i - 1] = owners[i];
				work[i - 1] = work[i];
				if (moved != null)
				{
					moved.PlayerScheduleIndex = i - 1;
				}
			}
			members[--count] = null;
			players[count] = null;
			owners[count] = null;
		}

		/// <summary>The players grouped by scene copy; gathered only when something walks them by copy.</summary>
		private readonly PlayerCopyGroups groups = new PlayerCopyGroups();

		/// <summary>The groups as last gathered (tests).</summary>
		internal PlayerCopyGroups Groups => groups;

		/// <summary>
		/// Groups the players below <paramref name="end"/> by the copy each stands in now, gaps left out, each copy's players in
		/// the order they joined (main thread).
		/// </summary>
		internal PlayerCopyGroups GatherCopies(int end)
		{
			groups.Gather(members, end);
			return groups;
		}

		/// <summary>The parts of the players' tick, each walked over every player before the next begins.</summary>
		private enum Phase : byte { PreTick, Tick, Finish, Resume, Send }

		/// <summary>
		/// Walks one phase over the players below <paramref name="end"/>. One that leaves during the walk is not stepped after
		/// it, one that joins waits for the next tick, and one that changes copy during it is stepped once, where the walk's
		/// start found it.
		/// </summary>
		private void Walk(Phase phase, int end)
		{
			if (rows != PlayerTickRowsMode.Off && phase != Phase.PreTick)
			{
				WalkRows(phase, end);
				return;
			}
			if (PlayerWalk.Order == PlayerWalkOrder.Joined)
			{
				for (stepping = 0; stepping < end; ++stepping)
				{
					Step(phase, members[stepping]);
				}
				return;
			}
			// Marked before the gathering: a member leaving from here on leaves a gap, so the places gathered stay true.
			stepping = 0;
			List<PlayerCopy> copies = GatherCopies(end).Copies;
			for (int c = 0; c < copies.Count; ++c)
			{
				PlayerCopy copy = copies[c];
				for (int i = 0; i < copy.Count; ++i)
				{
					// By its place, not the player gathered: one that left meanwhile has cleared it.
					Step(phase, members[copy.PlaceOf(i)]);
				}
			}
		}

		/// <summary>One player's part of a phase; its fault costs the others nothing.</summary>
		private static void Step(Phase phase, IPlayerStepped member)
		{
			if (member == null)
			{
				return;
			}
			try
			{
				switch (phase)
				{
					case Phase.PreTick:
						member.ScheduledPreTick();
						break;
					case Phase.Tick:
						member.ScheduledTick();
						break;
					case Phase.Finish:
						member.ScheduledTickFinish();
						break;
					case Phase.Resume:
						member.ScheduledTickResume();
						break;
					case Phase.Send:
						member.ScheduledTickSend();
						break;
				}
			}
			catch (Exception ex)
			{
				ReportFailure(member, ex);
			}
		}

		// ───── The schedule's rows (PlayerWalk.Rows) ─────────────────────────

		/// <summary>
		/// True when this pre-tick may be worked out from the rows: a schedule on a dedicated server's clock (no client of its
		/// own started, so no player is the server's own), walking in join order.
		/// </summary>
		private bool PreTickFromRows()
		{
			TimeManager clock = timeManager;
			return clock is not null && PlayerWalk.Order == PlayerWalkOrder.Joined && clock.NetworkManager is not null &&
				!clock.NetworkManager.IsClientStarted;
		}

		/// <summary>
		/// Every player's pre-tick, worked out from its row: the server's tick and, from the owner the row keeps, the pending
		/// replicate tick (<see cref="CharacterPredictionController.TryResolveServerPlayerPendingTick"/>), written to the player in
		/// join order. A member that is not a prediction controller takes its own pre-tick. <paramref name="check"/>: each
		/// player takes its own pre-tick as before, and the rows' answer, worked out just before it, is compared with it.
		/// </summary>
		private void PreTickRows(int end, bool check)
		{
			TimeManager clock = timeManager;
			uint localTick = clock.LocalTick;
			for (stepping = 0; stepping < end; ++stepping)
			{
				CharacterPredictionController player = players[stepping];
				if (player is null)
				{
					Step(Phase.PreTick, members[stepping]);
					continue;
				}
				try
				{
					if (!CharacterPredictionController.TryResolveServerPlayerPendingTick(owners[stepping], clock, localTick, out uint pending))
					{
						// An owner whose replicate tick is not known yet: the tick after the player's last, which only it holds.
						pending = CharacterPredictionController.NextReplicateTick(player.CurrentReplicateTickSnapshot);
					}
					if (check)
					{
						player.StepScheduledPreTick();
						PlayerWalk.RowsChecked++;
						if (player.CurrentLocalTickSnapshot != localTick ||
							player.CurrentReplicateTickSnapshot != TimeManager.UNSET_TICK ||
							player.PendingReplicateTickSnapshot != pending)
						{
							PlayerWalk.RowsDisagreed++;
						}
					}
					else
					{
						player.ApplyScheduledPreTick(localTick, pending);
					}
				}
				catch (Exception ex)
				{
					ReportFailure(player, ex);
				}
			}
		}

		/// <summary>
		/// Takes the rows mode for the tick about to run. Marks every member for every pass when the marks were not kept
		/// through the tick before (the first tick with rows on), so none is passed over on marks nobody wrote.
		/// </summary>
		private void BeginRows(PlayerTickRowsMode mode)
		{
			rows = mode;
			if (mode == PlayerTickRowsMode.Off)
			{
				workKept = false;
				return;
			}
			if (!workKept)
			{
				for (int i = 0; i < count; ++i)
				{
					work[i] = AllWork;
				}
				workKept = true;
			}
		}

		/// <summary>
		/// <see cref="Walk"/> with the rows: in the same order, each member by its place (<see cref="StepAt"/>).
		/// </summary>
		private void WalkRows(Phase phase, int end)
		{
			if (PlayerWalk.Order == PlayerWalkOrder.Joined)
			{
				for (stepping = 0; stepping < end; ++stepping)
				{
					StepAt(phase, stepping);
				}
				return;
			}
			stepping = 0;
			List<PlayerCopy> copies = GatherCopies(end).Copies;
			for (int c = 0; c < copies.Count; ++c)
			{
				PlayerCopy copy = copies[c];
				for (int i = 0; i < copy.Count; ++i)
				{
					StepAt(phase, copy.PlaceOf(i));
				}
			}
		}

		/// <summary>The work mark a phase reads (0: the phase calls every member).</summary>
		private static byte WorkOf(Phase phase)
		{
			return phase == Phase.Finish ? FinishWork : phase == Phase.Resume ? ResumeWork : (byte)0;
		}

		/// <summary>
		/// The member at <paramref name="place"/>'s part of a phase, with the rows: passed over in a finishing or resuming pass
		/// its mark says has nothing for it (<see cref="PlayerTickRowsMode.On"/>), called directly when it is a prediction
		/// controller; then the mark of its next pass is set from its own state, read while it is at hand.
		/// <see cref="PlayerTickRowsMode.Check"/> calls everyone through the interface, as with the rows off, and counts a
		/// member that had work in a pass its mark would have left out.
		/// </summary>
		private void StepAt(Phase phase, int place)
		{
			IPlayerStepped member = members[place];
			if (member == null)
			{
				return;
			}
			bool check = rows == PlayerTickRowsMode.Check;
			byte mark = WorkOf(phase);
			if (mark != 0)
			{
				if ((work[place] & mark) == 0)
				{
					if (!check)
					{
						return;
					}
					PlayerWalk.RowsChecked++;
					if (phase == Phase.Finish ? member.HasTickToFinish : member.HasTickToResume)
					{
						PlayerWalk.RowsDisagreed++;
					}
				}
				work[place] &= (byte)~mark;
			}
			CharacterPredictionController player = players[place];
			if (player is not null && !check)
			{
				StepDirect(phase, player);
			}
			else
			{
				Step(phase, member);
			}
			// The member may have left during its own step (its slot is cleared then): nothing more to mark.
			if (!ReferenceEquals(members[place], member))
			{
				return;
			}
			if (phase == Phase.Tick)
			{
				if (player is not null ? player.HasHeldMotor : member.HasTickToFinish)
				{
					work[place] |= FinishWork;
				}
			}
			else if (phase == Phase.Finish)
			{
				if (player is not null ? player.IsTickHeld : member.HasTickToResume)
				{
					work[place] |= ResumeWork;
				}
			}
		}

		/// <summary><see cref="Step"/> for a prediction controller, called directly rather than through the interface.</summary>
		private static void StepDirect(Phase phase, CharacterPredictionController player)
		{
			try
			{
				switch (phase)
				{
					case Phase.PreTick:
						player.StepScheduledPreTick();
						break;
					case Phase.Tick:
						player.StepScheduledTick();
						break;
					case Phase.Finish:
						player.StepScheduledFinish();
						break;
					case Phase.Resume:
						player.StepScheduledResume();
						break;
					case Phase.Send:
						player.StepScheduledSend();
						break;
				}
			}
			catch (Exception ex)
			{
				ReportFailure(player, ex);
			}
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
				players[write] = players[read];
				owners[write] = owners[read];
				work[write] = work[read];
				member.PlayerScheduleIndex = write;
				++write;
			}
			for (int i = write; i < count; ++i)
			{
				members[i] = null;
				players[i] = null;
				owners[i] = null;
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
			PlayerTickRowsMode mode = PlayerWalk.Rows;
			if (mode != PlayerTickRowsMode.Off && PreTickFromRows())
			{
				PreTickRows(count, mode == PlayerTickRowsMode.Check);
			}
			else
			{
				Walk(Phase.PreTick, count);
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
			BeginRows(PlayerWalk.Rows);
			try
			{
				// Batched: every tick up to its motor, then every motor, then the rest of every tick (MotorStepBatch).
				MotorStepBatch.Collecting = batched;
				int end = count;
				Walk(Phase.Tick, end);
				MotorStepBatch.Collecting = false;
				if (batched)
				{
					StepMotors();
					// The weather exposure samples due this tick, on the workers while the players stand where their motors put them (off unless the server says otherwise).
					WeatherExposureWorkers.AfterMotors(timeManager);
					TickPhaseClock.Stamp finishStart = TickPhaseClock.Now();
					/* Every held tick up to the player-state stage, the stage once for all of them (its systems step each
					 * batched player's state together, on the workers), then the rest of every held tick. Each player's own
					 * controllers still run in their order; across players, everyone's state steps before anyone's
					 * abilities (an attacker acts after its victim's regeneration, as already happened for half the pairs). */
					Walk(Phase.Finish, end);
					RunPlayerStateStage();
					// What can be worked out copy by copy before anyone acts (PlayerCopyPasses); nothing unless registered.
					if (PlayerCopyPasses.Count > 0)
					{
						PlayerCopyPasses.Run(GatherCopies(end));
					}
					bool holdReconciles = CharacterPredictionController.HoldReconciles;
					Walk(Phase.Resume, end);
					// Asked again, so a reconcile held by a setting changed meanwhile is still written.
					if (holdReconciles || CharacterPredictionController.HoldReconciles)
					{
						Walk(Phase.Send, end);
					}
					TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterFinish, finishStart);
				}
			}
			finally
			{
				MotorStepBatch.Clear();
				stepping = -1;
				Compact();
				groups.Forget();
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterPrediction, start);
				// After the spot: the shadow's batches are a check, not part of stepping players.
				KinematicCharacterController.MotorQueryShadow.EndTick();
			}
		}
	}
}
