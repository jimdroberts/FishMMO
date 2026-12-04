using FishMMO.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The brain's per-NPC data, held in its row of the brain tables (states as data) and reached from here as a façade.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Where the data lives.</b> While the brain has a row (<see cref="AIBrainHost"/> gives one to every brain once the
	/// server's Core world exists) its timers, state, movement intent and targeting mirror are components of that row:
	/// <see cref="BrainState"/>, <see cref="BrainTimers"/>, <see cref="BrainBudgets"/>, <see cref="BrainMovement"/> and
	/// <see cref="BrainTargeting"/>. Systems read them as columns; the state logic and every older caller read them
	/// through the properties here, which return references into the row. A brain with no row (no Core world, or past the
	/// table capacity) keeps the same structs in the detached copies below, so the code is one code either way. The host
	/// copies the detached data into a new row and back out of a released one.
	/// </para>
	/// <para>
	/// <b>References into the row are short-lived.</b> A row only moves (a state or tier change) at the host's flush
	/// points between phases, never inside a brain's own call, so a reference taken and used within one statement or one
	/// state update is always good. Never keep one across a host tick.
	/// </para>
	/// </remarks>
	public partial class AIController
	{
		private BrainState detachedState = new BrainState { Settings = -1 };
		private BrainTimers detachedTimers;
		private BrainBudgets detachedBudgets;
		private BrainMovement detachedMovement;
		private BrainTargeting detachedTargeting;

		/// <summary>The brain's state as data: kind, variant, settings index, entry tick and update clock.</summary>
		internal ref BrainState StateData => ref Row(ref detachedState);

		/// <summary>The brain's per-NPC timers.</summary>
		internal ref BrainTimers Timers => ref Row(ref detachedTimers);

		/// <summary>The brain's kiting and retreat allowances.</summary>
		internal ref BrainBudgets Budgets => ref Row(ref detachedBudgets);

		/// <summary>The brain's movement intent: home, waypoint, destination, stuck tracking.</summary>
		internal ref BrainMovement MoveData => ref Row(ref detachedMovement);

		/// <summary>The brain's targeting mirror.</summary>
		internal ref BrainTargeting Targeting => ref Row(ref detachedTargeting);

		/// <summary>The kind of the current state (<see cref="AIStateKind"/>), as its row says.</summary>
		public AIStateKind CurrentStateKind => StateData.Kind;

		/// <summary>The row's <typeparamref name="T"/> while the brain has a row; otherwise the detached copy.</summary>
		private ref T Row<T>(ref T detached) where T : unmanaged
		{
			AIBrainHost host = Host;
			if (host != null && host.TryGetRow(BrainIndex, out Table table, out int row) && table.Has<T>())
			{
				return ref table.Cell<T>(row);
			}
			return ref detached;
		}

		/// <summary>Writes the detached data into a brain's new row.</summary>
		internal void CopyDataInto(TableStorage tables, Entity row)
		{
			tables.Get<BrainState>(row) = detachedState;
			tables.Get<BrainTimers>(row) = detachedTimers;
			tables.Get<BrainBudgets>(row) = detachedBudgets;
			tables.Get<BrainMovement>(row) = detachedMovement;
			tables.Get<BrainTargeting>(row) = detachedTargeting;
		}

		/// <summary>Takes a released row's data back into the detached copies, so a brain that loses its row keeps its state.</summary>
		internal void CopyDataFrom(TableStorage tables, Entity row)
		{
			if (!tables.TryGetLocation(row, out Table table, out int index) || !table.Has<BrainState>())
			{
				return;
			}
			detachedState = table.Cell<BrainState>(index);
			detachedState.MovePending = 0;
			detachedTimers = table.Cell<BrainTimers>(index);
			detachedBudgets = table.Cell<BrainBudgets>(index);
			detachedMovement = table.Cell<BrainMovement>(index);
			detachedTargeting = table.Cell<BrainTargeting>(index);
		}

		/// <summary>
		/// Per-NPC orbit angle (radians) used by <see cref="OrbitState"/>. Kept in the brain's row, not on the shared
		/// asset.
		/// </summary>
		public ref float OrbitAngle => ref Timers.OrbitAngle;

		/// <summary>
		/// Per-NPC rotation index used by <see cref="AIAbilityRotation"/> in Sequence mode: which entry to try next.
		/// </summary>
		public ref int RotationIndex => ref Timers.RotationIndex;

		/// <summary>
		/// Seconds remaining before this NPC may activate another ability.
		/// </summary>
		/// <remarks>
		/// Per NPC, not on the attacking state, because the state is a ScriptableObject shared by every NPC of that
		/// archetype: a timer stored there would be one global pacing clock for the whole population.
		/// </remarks>
		public ref float AttackCooldownTimer => ref Timers.AttackCooldown;

		/// <summary>
		/// Seconds of manoeuvring budget remaining for <see cref="RogueAttackingState"/>'s flanking attempt.
		/// </summary>
		public ref float FlankTimer => ref Timers.Flank;

		/// <summary>
		/// The current state's own countdown: bounded sub-states such as <see cref="OrbitState"/> use it to know when their
		/// manoeuvre is finished, a patrol to count waypoints skipped in a row.
		/// </summary>
		public ref float SubStateTimer => ref Timers.SubState;

		/// <summary>
		/// Seconds a pet has spent unable to reach its owner. Drives the follow state's teleport escape hatch.
		/// </summary>
		public ref float PetStuckTimer => ref Timers.PetStuck;

		/// <summary>Seconds the NPC has spent unable to reach its combat target.</summary>
		public ref float UnreachableTargetTimer => ref Timers.UnreachableTarget;

		/// <summary>
		/// True when the previous combat tick resolved to attacking or holding position rather than moving. Feeds the
		/// range hysteresis in <see cref="AICombatDecision"/>.
		/// </summary>
		public bool WasAttackingLastTick
		{
			get => Timers.WasAttackingLastTick != 0;
			set => Timers.WasAttackingLastTick = value ? (byte)1 : (byte)0;
		}

		/// <summary>Seconds until a healer archetype rescans for wounded allies.</summary>
		public ref float AllyScanTimer => ref Timers.AllyScan;

		/// <summary>Seconds until a pet rescans for friends to heal or buff. See <see cref="PetSupport"/>.</summary>
		public ref float PetSupportScanTimer => ref Timers.PetSupportScan;

		/// <summary>Per-NPC kiting allowance. See <see cref="AIKiteBudget"/>.</summary>
		public ref AIKiteBudget Kite => ref Budgets.Kite;

		/// <summary>
		/// Per-NPC retreat memory: how long it has run, how often, and whether it may run again. See
		/// <see cref="AIRetreatBudget"/>.
		/// </summary>
		/// <remarks>
		/// Per NPC and not on the retreat state asset: that asset is shared by every NPC that flees, so a counter stored on
		/// it would be one counter for the whole server, and it holds authored configuration.
		/// </remarks>
		public ref AIRetreatBudget Retreat => ref Budgets.Retreat;

		/// <summary>The current waypoint index.</summary>
		public int CurrentWaypointIndex
		{
			get => MoveData.WaypointIndex;
			private set => MoveData.WaypointIndex = value;
		}

		/// <summary>The destination most recently accepted by <see cref="TryMoveTo"/>; zero for none.</summary>
		public Vector3 RequestedDestination
		{
			get
			{
				ref BrainMovement move = ref MoveData;
				return new Vector3(move.DestinationX, move.DestinationY, move.DestinationZ);
			}
			private set
			{
				ref BrainMovement move = ref MoveData;
				move.DestinationX = value.x;
				move.DestinationY = value.y;
				move.DestinationZ = value.z;
			}
		}

		/// <summary>The stored home: a spawn point, or where a pet under a Stay order stands. See <see cref="Home"/>.</summary>
		private Vector3 StoredHome
		{
			get
			{
				ref BrainMovement move = ref MoveData;
				return new Vector3(move.HomeX, move.HomeY, move.HomeZ);
			}
			set
			{
				ref BrainMovement move = ref MoveData;
				move.HomeX = value.x;
				move.HomeY = value.y;
				move.HomeZ = value.z;
			}
		}

		private Transform lookTarget;

		/// <summary>
		/// The current look target for the AI (used for facing/rotation). Setting it keeps the row's targeting mirror.
		/// </summary>
		public Transform LookTarget
		{
			get => lookTarget;
			set
			{
				lookTarget = value;
				Targeting.HasLookTarget = !ReferenceEquals(value, null) ? (byte)1 : (byte)0;
			}
		}

		/// <summary>Keeps the row's targeting mirror for a target that changed.</summary>
		private void MirrorTarget(Transform value, long characterId)
		{
			ref BrainTargeting targeting = ref Targeting;
			targeting.HasTarget = !ReferenceEquals(value, null) ? (byte)1 : (byte)0;
			targeting.TargetId = characterId;
		}

		/// <summary>Writes a new state into the brain's data: kind, variant, settings index and entry tick.</summary>
		private void WriteStateData(BaseAIState state)
		{
			int settings = AIStateRegistry.Resolve(state, out AIStateKind kind, out byte variant);
			ref BrainState data = ref StateData;
			data.Kind = kind;
			data.Variant = variant;
			data.Settings = settings;
			data.EnteredTick = AiTickIndex;
		}
	}
}
