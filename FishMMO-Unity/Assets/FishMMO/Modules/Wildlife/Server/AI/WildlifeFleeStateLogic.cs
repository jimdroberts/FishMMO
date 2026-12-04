using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The <see cref="AIAttackVariant.WildlifeFlee"/> variant of <see cref="AIStateKind.Attacking"/> as data: prey's
	/// "attacking" state, which never attacks but runs. Tuning from <see cref="WildlifeFleeState"/> and the NPC's species
	/// (<see cref="WildlifeTemplate"/>); nothing per NPC is kept on the asset.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Registered for its variant when the Wildlife module's server half installs (<see cref="WildlifeServerModule"/>), so
	/// the brain host runs it by kind and variant with no virtual call; the asset's own Enter, Exit, UpdateState and
	/// PickTarget forward here too. The same asset serves as a prey archetype's attacking state and its retreat state, and
	/// both run this, since dispatch follows the asset's kind and variant, not the slot it fills.
	/// </para>
	/// <para>
	/// The attacking family's shared entry and exit (run speed, attack cooldown, kite budget; walk speed, ring slot, target
	/// and cast on a disengage) still run first (<see cref="AttackingStateLogic.EnterCore"/>,
	/// <see cref="AttackingStateLogic.ExitCore"/>), exactly as the subclass's <c>base</c> calls did; so does the end of a
	/// fight (<see cref="AttackingStateLogic.EndCombat"/>).
	/// </para>
	/// </remarks>
	public static class WildlifeFleeStateLogic
	{
		/// <summary>The species-less fallback length of one flight leg, metres.</summary>
		public const float DefaultLegMetres = 14f;

		/// <summary>The floor of the species-less safe distance, metres.</summary>
		public const float MinimumDefaultSafeMetres = 20f;

		/// <summary>
		/// Where the threats stand, filled and read within one <see cref="Flee"/> call. Static, never on the asset: the asset
		/// is shared by every prey of its kind, so per-NPC scratch there is a shared global in disguise. Here it is honestly
		/// one buffer for the single AI thread, cleared at the start of each call and never read after it returns, so no NPC
		/// ever sees another's positions and the steady state allocates nothing.
		/// </summary>
		private static readonly List<Vector3> threatPositions = new List<Vector3>(8);

		/// <summary>The hooks the Wildlife module registers for the variant (delegates made once).</summary>
		public static readonly AIStateHooks Hooks = new AIStateHooks
		{
			Enter = (controller, settings) => Enter(controller, (WildlifeFleeState)settings),
			Exit = (controller, settings) => Exit(controller, (WildlifeFleeState)settings),
			Update = (controller, settings, deltaTime) => Update(controller, (WildlifeFleeState)settings, deltaTime),
			PickTarget = (controller, settings, targets) => PickTarget(controller, (WildlifeFleeState)settings, targets),
		};

		/// <summary>
		/// The attacking family's entry, then turn and run rather than backpedal (see RetreatState.Enter): keep the target,
		/// drop the look target, and set off away from the threat it was just handed; the next update widens that to
		/// everything in sight.
		/// </summary>
		public static void Enter(AIController controller, WildlifeFleeState settings)
		{
			AttackingStateLogic.EnterCore(controller, settings);
			controller.LookTarget = null;
			controller.Resume();
			Flee(controller, null);
		}

		/// <summary>The attacking family's exit: walk speed, and on a disengage the ring slot, target and cast go.</summary>
		public static void Exit(AIController controller, WildlifeFleeState settings)
		{
			AttackingStateLogic.ExitCore(controller, settings);
		}

		/// <summary>The nearest threat is the one to watch; with none, the fight is over.</summary>
		public static void PickTarget(AIController controller, WildlifeFleeState settings, List<ICharacter> targets)
		{
			ICharacter nearest = Nearest(controller, targets, float.PositiveInfinity);
			if (nearest == null)
			{
				AttackingStateLogic.EndCombat(controller);
				return;
			}
			controller.Target = nearest.Transform;
			controller.LookTarget = null;
		}

		/// <summary>
		/// Keeps running while any threat is within the species' safe distance, away from all of them at once; calms down and
		/// settles where it is once nothing is.
		/// </summary>
		public static void Update(AIController controller, WildlifeFleeState settings, float deltaTime)
		{
			if (!controller.Character.TryGet(out ICharacterDamageController damage) || !damage.IsAlive)
			{
				controller.TransitionToIdleState();
				return;
			}

			float safe = SafeMetres(SpeciesOf(controller), settings.DetectionRadius);
			// The brain's own buffer: per controller, so filling it allocates nothing and no other NPC sees it.
			List<ICharacter> threats = controller.CombatTargetBuffer;
			threats.Clear();
			// Everything it can see that it would flee from, plus whatever it is already running from.
			settings.SweepForEnemies(controller, threats);
			ICharacter current = controller.TargetCharacter;
			if (current != null && AITargetSelection.IsValidTarget(current) && !threats.Contains(current))
			{
				threats.Add(current);
			}

			ICharacter nearest = Nearest(controller, threats, safe * safe);
			if (nearest == null)
			{
				Calm(controller, settings);
				return;
			}
			if (!ReferenceEquals(nearest, current))
			{
				controller.Target = nearest.Transform;
			}

			if (NeedsNextLeg(controller.GetMovementProgress(deltaTime)))
			{
				Flee(controller, threats);
			}
		}

		/// <summary>Whether the current leg is over (arrived, never started, or stuck), so the next one is planned.</summary>
		/// <param name="progress">The movement progress this update.</param>
		public static bool NeedsNextLeg(AIMovementProgress progress)
		{
			return progress == AIMovementProgress.Arrived || progress == AIMovementProgress.Idle || progress == AIMovementProgress.Stuck;
		}

		/// <summary>
		/// The safe distance: the species' own, or for a state used without a species half again the detection radius, never
		/// under <see cref="MinimumDefaultSafeMetres"/>.
		/// </summary>
		/// <param name="species">The NPC's species, or null.</param>
		/// <param name="detectionRadius">The state's detection radius.</param>
		public static float SafeMetres(WildlifeTemplate species, float detectionRadius)
		{
			return species != null ? species.SafeMetres : Mathf.Max(detectionRadius * 1.5f, MinimumDefaultSafeMetres);
		}

		/// <summary>The length of one flight leg: the species' own, or <see cref="DefaultLegMetres"/>.</summary>
		/// <param name="species">The NPC's species, or null.</param>
		public static float LegMetres(WildlifeTemplate species)
		{
			return species != null ? species.FleeLegMetres : DefaultLegMetres;
		}

		/// <summary>
		/// The legs a flight tries, in order, given the heading away from every threat: straight away, the two diagonals, then
		/// the two sides, so it never gives up while there is anywhere to go. Unit vectors on the ground plane.
		/// </summary>
		/// <param name="away">The flee heading (<see cref="WildlifeRules.FleeHeading"/>), a unit vector on the ground plane.</param>
		/// <param name="index">0 to <see cref="FleeTries"/> - 1.</param>
		public static Vector3 FleeDirection(Vector3 away, int index)
		{
			Vector3 right = Vector3.Cross(Vector3.up, away);
			switch (index)
			{
				case 0: return away;
				case 1: return (away + right).normalized;
				case 2: return (away - right).normalized;
				case 3: return right;
				default: return -right;
			}
		}

		/// <summary>How many directions a flight tries before the generic stuck recovery (<see cref="FleeDirection"/>).</summary>
		public const int FleeTries = 5;

		/// <summary>Nothing threatening in range: stop running and settle here (a pet's home is its owner, so it keeps that).</summary>
		private static void Calm(AIController controller, WildlifeFleeState settings)
		{
			if (controller.OwningPet == null)
			{
				controller.Home = controller.Character.Transform.position;
			}
			controller.Target = null;
			controller.LookTarget = null;
			controller.ClearPath();
			AttackingStateLogic.EndCombat(controller);
		}

		/// <summary>Sets off on the next leg, away from every threat; tries the sides, then anywhere, when that is blocked.</summary>
		/// <param name="controller">The brain.</param>
		/// <param name="threats">The threats in range, or null for only the current target.</param>
		private static void Flee(AIController controller, List<ICharacter> threats)
		{
			Vector3 position = controller.Character.Transform.position;
			threatPositions.Clear();
			if (threats != null)
			{
				for (int i = 0; i < threats.Count; ++i)
				{
					if (threats[i] != null && threats[i].Transform != null)
					{
						threatPositions.Add(threats[i].Transform.position);
					}
				}
			}
			if (threatPositions.Count == 0 && controller.Target != null)
			{
				threatPositions.Add(controller.Target.position);
			}
			Vector3 away = WildlifeRules.FleeHeading(position, threatPositions, -controller.Character.Transform.forward);
			// Read and done: nothing of this call's positions outlives it.
			threatPositions.Clear();
			float leg = LegMetres(SpeciesOf(controller));

			for (int i = 0; i < FleeTries; ++i)
			{
				if (controller.TryMoveTo(position + FleeDirection(away, i) * leg, throttle: false) != AIMovementResult.Failed)
				{
					return;
				}
			}
			controller.TryRecoverFromStuck(position + away * leg);
		}

		/// <summary>The nearest valid candidate within <paramref name="maxSqr"/> squared metres, or null.</summary>
		private static ICharacter Nearest(AIController controller, List<ICharacter> candidates, float maxSqr)
		{
			if (candidates == null)
			{
				return null;
			}
			Vector3 position = controller.Character.Transform.position;
			ICharacter best = null;
			float bestSqr = maxSqr;
			for (int i = 0; i < candidates.Count; ++i)
			{
				ICharacter candidate = candidates[i];
				if (candidate == null || candidate.Transform == null || !AITargetSelection.IsValidTarget(candidate))
				{
					continue;
				}
				float sqr = (candidate.Transform.position - position).sqrMagnitude;
				if (sqr <= bestSqr)
				{
					bestSqr = sqr;
					best = candidate;
				}
			}
			return best;
		}

		/// <summary>The NPC's species, or null for a state used on an NPC that is not wildlife.</summary>
		private static WildlifeTemplate SpeciesOf(AIController controller)
		{
			return controller.Character is NPC npc ? npc.Wildlife as WildlifeTemplate : null;
		}
	}
}
