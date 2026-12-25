using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// The server's players, batched from one place: their pre-ticks and the batch around their steps, registered once per
	/// network loop, a loop over a dense array. Each player's step itself is Nucleus's fixed update of its system
	/// (<see cref="CharacterPredictionController"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// A player is never skipped (its controlling client's input must run on its tick), so unlike the NPCs'
	/// <see cref="ServerStepSchedule"/> nobody naps here. What it gives is the shape the batched stages need: each player's
	/// own step runs it up to its motor, and the schedule then works the rest of all of them in
	/// phases (all motors stepped as one batch, every held tick up to the player-state stage, the stage once, the rest of
	/// every held tick) before any player records its frame.
	/// </para>
	/// <para>
	/// The loop steps (<see cref="NetworkLoopSteps"/>): the pre-tick on <see cref="NetworkLoopSteps.EarlyStateUpdate"/>; the
	/// batch opened on <see cref="NetworkLoopSteps.EarlyFixedUpdate"/>, before any system's step; its phases on
	/// <see cref="NetworkLoopSteps.LateFixedUpdate"/>, before any system's late step. The players' state is written later
	/// in the tick, not here.
	/// </para>
	/// <para>
	/// Order: the phases walk the members in the order they joined, which is spawn order. One that leaves during a walk is
	/// cleared and the array compacted after it, so no member is skipped or stepped twice; one that joins during a walk is
	/// first walked next phase.
	/// </para>
	/// <para>
	/// From the batch's opening to its close is the character-prediction spot of the tick timer (one clock read pair per
	/// tick instead of one per player: the thread CPU clock is a system call); every system's early step lies inside it.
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

		/// <summary>
		/// The rest of a tick whose motor was held back for the batch, up to the player-state stage (the controllers ordered
		/// below <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/>); nothing otherwise.
		/// </summary>
		void ScheduledTickFinish();

		/// <summary>
		/// After the player-state stage (<see cref="CoreStages.PlayerState"/>): the controllers from
		/// <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/> on; nothing when the tick was not held.
		/// </summary>
		void ScheduledTickResume();

		/// <summary>
		/// False only when <see cref="ScheduledTickFinish"/> would do nothing now, so a walk from the schedule's rows
		/// (<see cref="PlayerWalk.Rows"/>) can pass over it. True by default. A prediction controller is not asked: it tells
		/// the schedule when its step holds its motor (<see cref="PlayerTickSchedule.NoteHeldMotor"/>).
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
		/// Read once at the start of each pre-tick and each batch.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why.</b> At two thousand players every walk paid for reaching each player again: its object, then its network
		/// object, then its clock, each a cache miss, before any work. The pre-tick did nothing else; the finishing and resuming
		/// passes called players with nothing held.
		/// </para>
		/// <para>
		/// <b>What it changes: nothing a player or a connection can see.</b> The pre-tick's three values are worked out from
		/// each player's last replicate tick and written to the player in the same order, with the same answer
		/// (<see cref="CharacterPredictionController.NextReplicateTick"/>; only on a dedicated server, in join order, otherwise
		/// the players' own pre-ticks run). A pass is left out only for a player whose own state said that pass would return at
		/// once; every other is called as before, in the same order. A held tick clears the mark on its player-state step at
		/// the place it found the step when it set the mark, while the store has kept its shape, instead of looking the step up
		/// again through the character's link.
		/// </para>
		/// <para>
		/// <b>What it rests on.</b> Only a player's own step holds its motor, and it tells the schedule when it does
		/// (<see cref="PlayerTickSchedule.NoteHeldMotor"/>); only its own finishing pass leaves the rest of its tick pending,
		/// read from its state right after that pass. So the marks cannot miss work. <see cref="PlayerTickRowsMode.Check"/>
		/// compares every one of these answers through a run.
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
	internal sealed class PlayerTickSchedule : INetworkLoopStepCallback
	{
		/// <summary><see cref="IPlayerStepped.PlayerScheduleIndex"/> of a member in no schedule.</summary>
		internal const int Unscheduled = -1;

		private const int InitialCapacity = 256;

		/// <summary>The member at <paramref name="index"/> (tests).</summary>
		internal IPlayerStepped this[int index] => members[index];

		private static readonly Dictionary<NetworkLoopManager, PlayerTickSchedule> schedules = new Dictionary<NetworkLoopManager, PlayerTickSchedule>();

		private IPlayerStepped[] members = new IPlayerStepped[InitialCapacity];

		/* The schedule's rows, by place, kept beside members (moved, grown and cleared with them, whatever the mode). */
		/// <summary>Each member as a prediction controller, or null (a test's member): the direct calls of <see cref="PlayerWalk.Rows"/>.</summary>
		private CharacterPredictionController[] players = new CharacterPredictionController[InitialCapacity];
		/// <summary>The passes each member may have work in (<see cref="FinishWork"/>, <see cref="ResumeWork"/>).</summary>
		private byte[] work = new byte[InitialCapacity];

		private const byte FinishWork = 1, ResumeWork = 2, AllWork = FinishWork | ResumeWork;

		/// <summary>The rows mode of the batch under way (read once as it opens).</summary>
		private PlayerTickRowsMode rows;
		/// <summary>True while the last tick kept the work marks; a tick that starts using them without it marks everyone.</summary>
		private bool workKept;

		private int count;
		private int stepping = -1;
		private bool holes;

		/// <summary>True from the batch's opening (<see cref="BeginTick"/>) until its close (<see cref="FinishTick"/>).</summary>
		private bool tickOpen;
		/// <summary>When the batch opened, for the character-prediction spot.</summary>
		private TickPhaseClock.Stamp tickStart;

		/// <summary>Players stepped each tick.</summary>
		public int Count => count;

		/// <summary>
		/// The schedule for <paramref name="timeManager"/> (the network loop), registered on its tick steps on first use: the
		/// pre-tick on <see cref="NetworkLoopSteps.EarlyStateUpdate"/>, the batch's opening on
		/// <see cref="NetworkLoopSteps.EarlyFixedUpdate"/> and its phases on <see cref="NetworkLoopSteps.LateFixedUpdate"/>.
		/// </summary>
		public static PlayerTickSchedule For(NetworkLoopManager timeManager)
		{
			timeManager = NetworkLanes.Clock(timeManager);
			if (timeManager == null)
			{
				return null;
			}
			if (!schedules.TryGetValue(timeManager, out PlayerTickSchedule schedule))
			{
				schedule = new PlayerTickSchedule { timeManager = timeManager };
				schedules[timeManager] = schedule;
				NetworkLanes.Register(timeManager, schedule);
			}
			return schedule;
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate | NetworkLoopSteps.EarlyFixedUpdate | NetworkLoopSteps.LateFixedUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			if (networkLoopStep == NetworkLoopSteps.EarlyStateUpdate)
			{
				PreTick();
			}
			else if (networkLoopStep == NetworkLoopSteps.EarlyFixedUpdate)
			{
				BeginTick();
			}
			else if (networkLoopStep == NetworkLoopSteps.LateFixedUpdate)
			{
				FinishTick();
			}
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
				System.Array.Resize(ref work, members.Length);
			}
			member.PlayerScheduleIndex = count;
			players[count] = member as CharacterPredictionController;
			// Every pass until its own state says otherwise.
			work[count] = AllWork;
			members[count++] = member;
		}

		/// <summary>
		/// Marks <paramref name="player"/>'s finishing pass as having work: called by the player as its step holds its motor
		/// for the batch (main thread), so a walk from the rows (<see cref="PlayerWalk.Rows"/>) calls it.
		/// </summary>
		internal void NoteHeldMotor(CharacterPredictionController player)
		{
			int index = player is not null ? ((IPlayerStepped)player).PlayerScheduleIndex : Unscheduled;
			if (index >= 0 && index < count && ReferenceEquals(members[index], player))
			{
				work[index] |= FinishWork;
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
				work[i - 1] = work[i];
				if (moved != null)
				{
					moved.PlayerScheduleIndex = i - 1;
				}
			}
			members[--count] = null;
			players[count] = null;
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

		/// <summary>The schedule's parts of the players' tick, each walked over every player before the next begins.</summary>
		private enum Phase : byte { PreTick, Finish, Resume }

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
					case Phase.Finish:
						member.ScheduledTickFinish();
						break;
					case Phase.Resume:
						member.ScheduledTickResume();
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
			NetworkLoopManager clock = timeManager;
			return clock is not null && PlayerWalk.Order == PlayerWalkOrder.Joined && clock.CoreManager is not null &&
				!clock.CoreManager.TransportManager.IsClientStarted;
		}

		/// <summary>
		/// Every player's pre-tick, worked out from its row: the server's tick and the pending replicate tick, the one after
		/// the player's last (<see cref="CharacterPredictionController.NextReplicateTick"/>: a remote client's tick is only known
		/// at its step), written to the player in join order. A member that is not a prediction controller takes its own
		/// pre-tick. <paramref name="check"/>: each player takes its own pre-tick as before, and the rows' answer, worked out
		/// just before it, is compared with it.
		/// </summary>
		private void PreTickRows(int end, bool check)
		{
			NetworkLoopManager clock = timeManager;
			uint localTick = clock.Tick;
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
					uint pending = CharacterPredictionController.NextReplicateTick(player.CurrentReplicateTickSnapshot);
					if (check)
					{
						player.StepScheduledPreTick();
						PlayerWalk.RowsChecked++;
						if (player.CurrentLocalTickSnapshot != localTick ||
							player.CurrentReplicateTickSnapshot != NetworkLoopManager.UnsetTick ||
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
		/// The member at <paramref name="place"/>'s part of a phase, with the rows: a prediction controller is passed over in a
		/// finishing or resuming pass its mark says has nothing for it (<see cref="PlayerTickRowsMode.On"/>), and called
		/// directly otherwise; then the mark of its next pass is set from its own state, read while it is at hand. Any other
		/// member is called in every pass. <see cref="PlayerTickRowsMode.Check"/> calls everyone through the interface, as with
		/// the rows off, and counts a member that had work in a pass its mark would have left out.
		/// </summary>
		/// <remarks>
		/// The finishing pass's mark is set by the player's own step, which runs between the batch's opening and its
		/// phases (<see cref="NoteHeldMotor"/>); a member that is not a prediction controller has no step that could set it.
		/// </remarks>
		private void StepAt(Phase phase, int place)
		{
			IPlayerStepped member = members[place];
			if (member == null)
			{
				return;
			}
			CharacterPredictionController player = players[place];
			bool check = rows == PlayerTickRowsMode.Check;
			byte mark = WorkOf(phase);
			if (mark != 0 && player is not null)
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
			if (phase == Phase.Finish && player is not null && player.IsTickHeld)
			{
				work[place] |= ResumeWork;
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
					case Phase.Finish:
						player.StepScheduledFinish();
						break;
					case Phase.Resume:
						player.StepScheduledResume();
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
				work[write] = work[read];
				member.PlayerScheduleIndex = write;
				++write;
			}
			for (int i = write; i < count; ++i)
			{
				members[i] = null;
				players[i] = null;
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

		/// <summary>The network loop this schedule ticks on; null for a schedule a test made.</summary>
		private NetworkLoopManager timeManager;

		/// <summary>
		/// Runs the player-state stage (<see cref="CoreStages.PlayerState"/>) in the server's Core world, between the two
		/// halves of every held tick. Nothing when there is no world (a test's schedule, or none started).
		/// </summary>
		private void RunPlayerStateStage()
		{
			if (timeManager is null || !CoreWorldHost.TryGet(timeManager.CoreManager, out CoreWorldHost host))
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

		/// <summary>
		/// Opens the players' batch (<see cref="NetworkLoopSteps.EarlyFixedUpdate"/>, before any system's step): each player's
		/// own step then runs up to its motor and holds the rest (<see cref="MotorStepBatch"/>).
		/// </summary>
		internal void BeginTick()
		{
			tickStart = TickPhaseClock.Now();
			// Records the players' motor queries on the ticks the batch shadow checks (off unless the server turns it on).
			KinematicCharacterController.MotorQueryShadow.BeginTick(ticksStepped++);
			// A collision backend that mirrors moving colliders refreshes its world on the first query of a new tick.
			KinematicCharacterController.MotorCollisionTick.Current++;
			BeginRows(PlayerWalk.Rows);
			tickOpen = true;
		}

		/// <summary>
		/// The batch's phases (<see cref="NetworkLoopSteps.LateFixedUpdate"/>, before any system's late step, so before any
		/// player records its frame): every held motor, then the rest of every held tick; then the batch closes. Nothing when no
		/// batch was opened this tick.
		/// </summary>
		internal void FinishTick()
		{
			if (!tickOpen)
			{
				return;
			}
			tickOpen = false;
			try
			{
				// Batched: every tick up to its motor (the players' own steps), then every motor, then the rest of every tick.
				if (MotorStepBatch.Mode != MotorStepMode.Inline)
				{
					int end = count;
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
					Walk(Phase.Resume, end);
					TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterFinish, finishStart);
				}
			}
			finally
			{
				MotorStepBatch.Clear();
				stepping = -1;
				Compact();
				groups.Forget();
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.CharacterPrediction, tickStart);
				// After the spot: the shadow's batches are a check, not part of stepping players.
				KinematicCharacterController.MotorQueryShadow.EndTick();
			}
		}
	}
}
