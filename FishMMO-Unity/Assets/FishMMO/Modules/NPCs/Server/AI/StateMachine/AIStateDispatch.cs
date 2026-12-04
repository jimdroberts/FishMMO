using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>A ported state's Enter or Exit, registered for a kind this assembly does not hold (<see cref="AIStateDispatch.Register"/>).</summary>
	/// <param name="controller">The brain.</param>
	/// <param name="settings">The state asset: its tuning.</param>
	public delegate void AIStateTransitionHook(AIController controller, BaseAIState settings);

	/// <summary>A ported state's update, registered for a kind this assembly does not hold (<see cref="AIStateDispatch.Register"/>).</summary>
	/// <param name="controller">The brain.</param>
	/// <param name="settings">The state asset: its tuning.</param>
	/// <param name="deltaTime">Seconds the update covers.</param>
	public delegate void AIStateUpdateHook(AIController controller, BaseAIState settings, float deltaTime);

	/// <summary>
	/// An attacking variant's target pick among the candidates a sweep or a pack alert handed the brain on entering the
	/// state (<see cref="AIStateDispatch.PickTarget"/>). Optional: without one, the asset's own
	/// <see cref="BaseAttackingState.PickTarget"/> runs.
	/// </summary>
	/// <param name="controller">The brain.</param>
	/// <param name="settings">The state asset: its tuning.</param>
	/// <param name="targets">The candidates.</param>
	public delegate void AIStatePickTargetHook(AIController controller, BaseAIState settings, List<ICharacter> targets);

	/// <summary>The static logic of one ported kind (or one variant of it), registered by the module that owns the state.</summary>
	public struct AIStateHooks
	{
		/// <summary>Runs on entry.</summary>
		public AIStateTransitionHook Enter;

		/// <summary>Runs on exit.</summary>
		public AIStateTransitionHook Exit;

		/// <summary>Runs on each update.</summary>
		public AIStateUpdateHook Update;

		/// <summary>Optional, attacking variants only: picks the target on entry (see <see cref="AIStatePickTargetHook"/>).</summary>
		public AIStatePickTargetHook PickTarget;

		/// <summary>True when every hook is set.</summary>
		public bool IsComplete => Enter != null && Exit != null && Update != null;
	}

	/// <summary>
	/// Runs a state's Enter, Exit and update by its <see cref="AIStateKind"/>: a ported kind through its static logic
	/// (<c>StateMachine/Movement</c>), any other through the adapter, which calls the asset's own virtual methods.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Modules register their own.</b> A state that lives in another assembly (the Pets module's idle; the attacking
	/// variants a module adds) is ported by registering its static functions for its kind, or one variant of it
	/// (<see cref="Register"/>), when its module installs. Registered hooks are tried before the adapter.
	/// </para>
	/// <para>
	/// <b>The adapter is temporary.</b> The attacking family's built-in variants (Base to TownsfolkFlee) run
	/// <see cref="AttackingStateLogic"/>; the module states (pets' idle, the Pets and Wildlife attacking variants until
	/// their modules register them) still keep their logic in their asset's virtual methods. <see cref="AdapterEnter"/>,
	/// <see cref="AdapterExit"/> and <see cref="AdapterUpdate"/> call those, for rows of a kind <see cref="IsPorted"/>
	/// answers false for, or of an attacking variant nobody registered (<see cref="AttackingVariantOnAdapter"/>), so the
	/// game runs at every step of the port. Porting a kind moves its case into the switches below and its type into
	/// <see cref="AIStateRegistry.ResolveKind"/>; once every kind is ported the adapter goes (see the AI README).
	/// </para>
	/// <para>
	/// The asset's own Enter, Exit and UpdateState stay callable (tests and older callers use them): a ported asset's
	/// methods forward to the same static logic, so both ways in run one implementation.
	/// </para>
	/// </remarks>
	public static class AIStateDispatch
	{
		/// <summary>Variants a kind may register hooks for (<see cref="AIAttackVariant"/> fits).</summary>
		public const int VariantSlots = 16;

		// By kind, then kind * VariantSlots + variant: logic a module registered. Filled at install, read on transitions
		// and updates; delegates made once, so a call allocates nothing.
		private static readonly AIStateHooks[] kindHooks = new AIStateHooks[BrainStateTags.Count];
		private static readonly AIStateHooks[] variantHooks = new AIStateHooks[BrainStateTags.Count * VariantSlots];

		/// <summary>
		/// Registers the static logic of a kind whose state lives in another assembly (the Pets module's idle, the
		/// attacking family's variants once ported), for every variant or for one. A variant's hooks win over the kind's;
		/// with neither, the kind runs through the adapter. Call once, when the owning module installs; registering again
		/// replaces.
		/// </summary>
		/// <param name="kind">The kind.</param>
		/// <param name="hooks">Its Enter, Exit and update; all three must be set. An attacking variant may add a target pick.</param>
		/// <param name="variant">One variant (below <see cref="VariantSlots"/>), or -1 for the whole kind.</param>
		/// <returns>
		/// False when the kind is a built-in ported one, the variant is out of range, or a hook is missing; for
		/// <see cref="AIStateKind.Attacking"/>, also for the whole kind and for any built-in variant (Base to TownsfolkFlee):
		/// only a module's own variant (the Pets module's attacking state, the Wildlife module's flee, or a new one) registers.
		/// </returns>
		public static bool Register(AIStateKind kind, AIStateHooks hooks, int variant = -1)
		{
			if (!hooks.IsComplete || (int)kind >= BrainStateTags.Count || kind == AIStateKind.None || IsBuiltIn(kind) || variant >= VariantSlots)
			{
				return false;
			}
			// The attacking kind is built in for its own variants (AttackingStateLogic); a module adds variants of its own.
			if (kind == AIStateKind.Attacking && (variant < 0 || AttackingStateLogic.IsBuiltInVariant((byte)variant)))
			{
				return false;
			}
			if (variant < 0)
			{
				kindHooks[(int)kind] = hooks;
			}
			else
			{
				variantHooks[(int)kind * VariantSlots + variant] = hooks;
			}
			return true;
		}

		/// <summary>Removes what <see cref="Register"/> registered for the kind (or the variant); tests and module unload.</summary>
		public static void Unregister(AIStateKind kind, int variant = -1)
		{
			if ((int)kind >= BrainStateTags.Count)
			{
				return;
			}
			if (variant < 0)
			{
				kindHooks[(int)kind] = default;
			}
			else if (variant < VariantSlots)
			{
				variantHooks[(int)kind * VariantSlots + variant] = default;
			}
		}

		/// <summary>The hooks a module registered for the kind and variant, if any.</summary>
		public static bool TryGetHooks(AIStateKind kind, byte variant, out AIStateHooks hooks)
		{
			int k = (int)kind;
			if ((uint)k < (uint)kindHooks.Length)
			{
				if (variant < VariantSlots)
				{
					hooks = variantHooks[k * VariantSlots + variant];
					if (hooks.Update != null)
					{
						return true;
					}
				}
				hooks = kindHooks[k];
				if (hooks.Update != null)
				{
					return true;
				}
			}
			hooks = default;
			return false;
		}

		/// <summary>True for a kind whose logic lives in this assembly's static functions.</summary>
		public static bool IsBuiltIn(AIStateKind kind)
		{
			return kind >= AIStateKind.Idle && kind <= AIStateKind.SeekShelter;
		}

		/// <summary>
		/// True for a kind whose logic is static functions (built in here, or registered whole by its module), not the
		/// asset's virtual methods. The attacking kind is: its built-in variants run <see cref="AttackingStateLogic"/>; a
		/// module variant runs its registered hooks, or the adapter until its module registers them.
		/// </summary>
		/// <param name="kind">A kind.</param>
		/// <returns>Whether it is ported.</returns>
		public static bool IsPorted(AIStateKind kind)
		{
			return IsBuiltIn(kind) || kind == AIStateKind.Attacking ||
				((uint)kind < (uint)kindHooks.Length && kindHooks[(int)kind].Update != null);
		}

		/// <summary>
		/// True when an attacking row of <paramref name="variant"/> runs through the adapter: a module variant whose module
		/// has not registered its hooks.
		/// </summary>
		public static bool AttackingVariantOnAdapter(byte variant)
		{
			return !AttackingStateLogic.IsBuiltInVariant(variant) && !TryGetHooks(AIStateKind.Attacking, variant, out _);
		}

		/// <summary>Enters <paramref name="state"/> of <paramref name="kind"/> and <paramref name="variant"/>.</summary>
		public static void Enter(AIController controller, BaseAIState state, AIStateKind kind, byte variant)
		{
			switch (kind)
			{
				case AIStateKind.Idle: IdleStateLogic.Enter(controller, (IdleState)state); return;
				case AIStateKind.Wander: WanderStateLogic.Enter(controller, (WanderState)state); return;
				case AIStateKind.Patrol: PatrolStateLogic.Enter(controller, (PatrolState)state); return;
				case AIStateKind.ReturnHome: ReturnHomeStateLogic.Enter(controller, (ReturnHomeState)state); return;
				case AIStateKind.Retreat: RetreatStateLogic.Enter(controller, (RetreatState)state); return;
				case AIStateKind.Orbit: OrbitStateLogic.Enter(controller, (OrbitState)state); return;
				case AIStateKind.GetBehind: GetBehindStateLogic.Enter(controller, (GetBehindState)state); return;
				case AIStateKind.SeekShelter: SeekShelterStateLogic.Enter(controller, (SeekShelterState)state); return;
				case AIStateKind.Attacking when AttackingStateLogic.IsBuiltInVariant(variant):
					AttackingStateLogic.Enter(controller, (BaseAttackingState)state, (AIAttackVariant)variant); return;
				default:
					if (TryGetHooks(kind, variant, out AIStateHooks hooks))
					{
						hooks.Enter(controller, state);
						return;
					}
					AdapterEnter(controller, state);
					return;
			}
		}

		/// <summary>Exits <paramref name="state"/> of <paramref name="kind"/> and <paramref name="variant"/>.</summary>
		public static void Exit(AIController controller, BaseAIState state, AIStateKind kind, byte variant)
		{
			switch (kind)
			{
				case AIStateKind.Idle: IdleStateLogic.Exit(controller, (IdleState)state); return;
				case AIStateKind.Wander: WanderStateLogic.Exit(controller, (WanderState)state); return;
				case AIStateKind.Patrol: PatrolStateLogic.Exit(controller, (PatrolState)state); return;
				case AIStateKind.ReturnHome: ReturnHomeStateLogic.Exit(controller, (ReturnHomeState)state); return;
				case AIStateKind.Retreat: RetreatStateLogic.Exit(controller, (RetreatState)state); return;
				case AIStateKind.Orbit: OrbitStateLogic.Exit(controller, (OrbitState)state); return;
				case AIStateKind.GetBehind: GetBehindStateLogic.Exit(controller, (GetBehindState)state); return;
				case AIStateKind.SeekShelter: SeekShelterStateLogic.Exit(controller, (SeekShelterState)state); return;
				case AIStateKind.Attacking when AttackingStateLogic.IsBuiltInVariant(variant):
					AttackingStateLogic.Exit(controller, (BaseAttackingState)state, (AIAttackVariant)variant); return;
				default:
					if (TryGetHooks(kind, variant, out AIStateHooks hooks))
					{
						hooks.Exit(controller, state);
						return;
					}
					AdapterExit(controller, state);
					return;
			}
		}

		/// <summary>One update of <paramref name="state"/> of <paramref name="kind"/> and <paramref name="variant"/>, covering <paramref name="deltaTime"/>.</summary>
		public static void Update(AIController controller, BaseAIState state, AIStateKind kind, byte variant, float deltaTime)
		{
			switch (kind)
			{
				case AIStateKind.Idle: IdleStateLogic.Update(controller, (IdleState)state, deltaTime); return;
				case AIStateKind.Wander: WanderStateLogic.Update(controller, (WanderState)state, deltaTime); return;
				case AIStateKind.Patrol: PatrolStateLogic.Update(controller, (PatrolState)state, deltaTime); return;
				case AIStateKind.ReturnHome: ReturnHomeStateLogic.Update(controller, (ReturnHomeState)state, deltaTime); return;
				case AIStateKind.Retreat: RetreatStateLogic.Update(controller, (RetreatState)state, deltaTime); return;
				case AIStateKind.Orbit: OrbitStateLogic.Update(controller, (OrbitState)state, deltaTime); return;
				case AIStateKind.GetBehind: GetBehindStateLogic.Update(controller, (GetBehindState)state, deltaTime); return;
				case AIStateKind.SeekShelter: SeekShelterStateLogic.Update(controller, (SeekShelterState)state, deltaTime); return;
				case AIStateKind.Attacking when AttackingStateLogic.IsBuiltInVariant(variant):
					AttackingStateLogic.Update(controller, (BaseAttackingState)state, (AIAttackVariant)variant, deltaTime); return;
				default:
					if (TryGetHooks(kind, variant, out AIStateHooks hooks))
					{
						hooks.Update(controller, state, deltaTime);
						return;
					}
					AdapterUpdate(controller, state, deltaTime);
					return;
			}
		}

		/// <summary>
		/// The target pick on entering an attacking state, among the candidates a sweep or a pack alert found: a built-in
		/// variant's static pick, a module variant's registered pick, else the asset's own
		/// (<see cref="BaseAttackingState.PickTarget"/>: a subclass running as <see cref="AIStateKind.Custom"/>, or a module
		/// variant that registered none).
		/// </summary>
		public static void PickTarget(AIController controller, BaseAttackingState state, AIStateKind kind, byte variant, List<ICharacter> targets)
		{
			if (kind == AIStateKind.Attacking)
			{
				if (AttackingStateLogic.IsBuiltInVariant(variant))
				{
					AttackingStateLogic.PickTarget(controller, state, (AIAttackVariant)variant, targets);
					return;
				}
				if (TryGetHooks(kind, variant, out AIStateHooks hooks) && hooks.PickTarget != null)
				{
					hooks.PickTarget(controller, state, targets);
					return;
				}
			}
			state.PickTarget(controller, targets);
		}

		/// <summary>The adapter's Enter: the asset's own virtual method, for a kind not yet ported.</summary>
		public static void AdapterEnter(AIController controller, BaseAIState state) => state.Enter(controller);

		/// <summary>The adapter's Exit: the asset's own virtual method, for a kind not yet ported.</summary>
		public static void AdapterExit(AIController controller, BaseAIState state) => state.Exit(controller);

		/// <summary>The adapter's update: the asset's own virtual method, for a kind not yet ported.</summary>
		public static void AdapterUpdate(AIController controller, BaseAIState state, float deltaTime) => state.UpdateState(controller, deltaTime);
	}
}
