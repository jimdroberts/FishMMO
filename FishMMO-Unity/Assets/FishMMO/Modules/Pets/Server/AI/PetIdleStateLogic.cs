using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIStateKind.PetIdle"/> as data: a companion's out-of-combat state (heel, hold on a Stay order, support its
	/// side, engage by stance). Tuning from <see cref="PetIdleState"/>; the per-pet clocks live in the brain's row
	/// (<see cref="BrainTimers.SubState"/> is the stance sweep clock, <see cref="BrainTimers.PetStuck"/> the wedge timer),
	/// never on the asset, which every pet using it shares.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Registered for its kind when the Pets module's server half installs (<see cref="PetsServerModule"/>), so the brain
	/// host runs it by kind with no virtual call; the asset's own Enter, Exit and UpdateState forward here too, so both ways
	/// in run one implementation. The decisions (the follow band, the sweep clock, the stuck timer) are pure functions
	/// over plain values below, so they can be pinned without a scene.
	/// </para>
	/// <para>
	/// Anything that companions (a hired mercenary) share with pets reads only <see cref="IAICompanion"/>.
	/// </para>
	/// </remarks>
	public static class PetIdleStateLogic
	{
		/// <summary>What the follow band says to do this update.</summary>
		public enum FollowStep : byte
		{
			/// <summary>Close enough: stop and stand.</summary>
			Hold,

			/// <summary>Outside the band: walk back toward the owner.</summary>
			CatchUp,

			/// <summary>Past the hard leash: teleport to the owner.</summary>
			Teleport,
		}

		/// <summary>The hooks the Pets module registers for <see cref="AIStateKind.PetIdle"/> (delegates made once).</summary>
		public static readonly AIStateHooks Hooks = new AIStateHooks
		{
			Enter = (controller, settings) => Enter(controller, (PetIdleState)settings),
			Exit = (controller, settings) => Exit(controller, (PetIdleState)settings),
			Update = (controller, settings, deltaTime) => Update(controller, (PetIdleState)settings, deltaTime),
		};

		/// <summary>
		/// Prepares the pet to heel: run speed, because it has to be able to catch a sprinting owner, and both of its clocks
		/// cleared so the first update sweeps at once and an old wedge does not carry over.
		/// </summary>
		public static void Enter(AIController controller, PetIdleState settings)
		{
			controller.Navigator.Speed = Constants.Character.RunSpeed;
			controller.Resume();
			controller.SubStateTimer = 0f;
			controller.PetStuckTimer = 0f;
		}

		/// <summary>Nothing to undo: the next state sets its own speed and destination.</summary>
		public static void Exit(AIController controller, PetIdleState settings)
		{
		}

		/// <summary>Heels, holds, supports or engages, depending on the pet's orders and stance.</summary>
		public static void Update(AIController controller, PetIdleState settings, float deltaTime)
		{
			/* Any companion, not only a Pet: a hired mercenary (the Mercenaries module) heels, holds and engages by the
			 * same rules, and nothing below reads more than IAICompanion. */
			IAICompanion pet = controller.OwningPet;
			if (pet == null)
			{
				// Not a pet after all: behave like a plain idle state rather than freezing.
				controller.TransitionToRandomMovementState();
				return;
			}

			// A heal or buff under way: hold still until it goes off.
			controller.Character.TryGet(out IAbilityKnowledgeController abilityController);
			if (PetSupport.IsCasting(abilityController))
			{
				controller.Stop();
				if (abilityController.IsActivating && abilityController.RemainingActivationTime <= 0f)
				{
					abilityController.Release();
				}
				return;
			}
			PetSupport.EndSupportAim(controller);

			/* Left behind: back to its owner before anything else it might do out here. Each step below can end the update, and
			 * a healer's did on every one: its owner was missing a buff, so it set off on foot to cast it, from any distance,
			 * and never came to the teleport. */
			if (TryRejoinOwner(controller, settings, pet))
			{
				return;
			}

			// An explicit attack order (or a stance-driven engage from a previous tick) left a live target behind; go fight it.
			if (TryEngageExistingTarget(controller))
			{
				return;
			}

			if (TryStanceEngagement(controller, settings, deltaTime))
			{
				return;
			}

			// Out of a fight, the pet still looks after its owner, then itself and its friends.
			if (abilityController != null && TrySupport(controller, settings, abilityController, pet, deltaTime))
			{
				return;
			}

			if (pet.MovementOrder == PetMovementOrder.Stay)
			{
				// Holding position: stop, and do not accrue a stuck timer for standing still.
				controller.ClearPath();
				controller.Stop();
				controller.PetStuckTimer = 0f;
				return;
			}

			FollowOwner(controller, settings, pet, deltaTime);
		}

		/// <summary>
		/// Heals or buffs whoever needs it, owner first (<see cref="PetSupport"/>). A pet told to stay casts only on someone
		/// already in reach; it does not walk off its spot to do it.
		/// </summary>
		/// <returns>True when the pet is casting or walking for a friend this update.</returns>
		private static bool TrySupport(AIController controller, PetIdleState settings, IAbilityKnowledgeController abilityController, IAICompanion pet, float deltaTime)
		{
			bool mayMove = pet.MovementOrder != PetMovementOrder.Stay;
			switch (PetSupport.Plan(controller, settings.EnemyLayers, mayMove, out PetSupport.Choice choice))
			{
				case PetSupport.Step.Cast:
					PetSupport.BeginCast(controller, choice);
					if (PetSupport.Activate(controller, abilityController, choice.Ability))
					{
						return true;
					}
					PetSupport.EndSupportAim(controller);
					return false;

				case PetSupport.Step.Moving:
					// Walking to a friend can wedge it as walking to heel can, and ends the same way: beside its owner.
					WatchForWedge(controller, settings, pet, false, FollowDistanceFor(settings.FollowDistance, controller.Navigator.Radius), deltaTime);
					return true;

				default:
					return false;
			}
		}

		/// <summary>Switches to the attacking state when the pet already has a valid live target; drops a dead one.</summary>
		/// <returns>True if the pet entered combat.</returns>
		private static bool TryEngageExistingTarget(AIController controller)
		{
			if (controller.Target == null || controller.AttackingState == null)
			{
				return false;
			}

			ICharacter target = controller.TargetCharacter;
			if (!AITargetSelection.IsValidTarget(target))
			{
				controller.Target = null;
				controller.LookTarget = null;
				return false;
			}

			controller.ChangeState(controller.AttackingState);
			return true;
		}

		/// <summary>
		/// Applies the pet's stance: an aggressive pet hunts on its sweep clock; defensive and passive pets start nothing
		/// here (defensive entry is event-driven, from the owner being attacked).
		/// </summary>
		/// <returns>True if the pet entered combat.</returns>
		private static bool TryStanceEngagement(AIController controller, PetIdleState settings, float deltaTime)
		{
			if (controller.AttackingState == null || !controller.PetStanceAllowsAutoEngage(true))
			{
				return false;
			}

			if (!SweepDue(ref controller.SubStateTimer, deltaTime, settings.AggressiveSweepRate))
			{
				return false;
			}

			// The brain's own buffer: per controller, so filling it allocates nothing and no other pet sees it.
			List<ICharacter> candidates = controller.CombatTargetBuffer;
			candidates.Clear();

			// The attacking state's own detection settings, so an aggressive pet engages at the range it will fight at.
			if (!controller.AttackingState.SweepForEnemies(controller, candidates))
			{
				return false;
			}

			controller.ChangeState(controller.AttackingState, candidates);
			return true;
		}

		/// <summary>The hard leash: a pet too far from its owner to be worth walking back is put beside them, unless it was told to stay.</summary>
		/// <returns>True when the pet was past the leash and this update is spent on it.</returns>
		private static bool TryRejoinOwner(AIController controller, PetIdleState settings, IAICompanion pet)
		{
			if (pet.PetOwner == null || pet.PetOwner.Transform == null)
			{
				return false;
			}

			Vector3 ownerPosition = pet.PetOwner.Transform.position;
			float sqrDistance = (ownerPosition - controller.Character.Transform.position).sqrMagnitude;
			if (!IsLeftBehind(pet.MovementOrder, sqrDistance, settings.TeleportDistance))
			{
				return false;
			}

			TeleportToOwner(controller, settings, ownerPosition);
			return true;
		}

		/// <summary>Whether a pet under <paramref name="order"/> is past the hard leash. One told to stay never is.</summary>
		/// <param name="order">The pet's movement order.</param>
		/// <param name="sqrDistance">Squared metres from pet to owner.</param>
		/// <param name="teleportDistance">The asset's <see cref="PetIdleState.TeleportDistance"/>; 0 or below disables it.</param>
		public static bool IsLeftBehind(PetMovementOrder order, float sqrDistance, float teleportDistance)
		{
			return order != PetMovementOrder.Stay && Decide(sqrDistance, teleportDistance, 0f) == FollowStep.Teleport;
		}

		/// <summary>
		/// Keeps the pet within its follow band of its owner, recovering when it gets wedged. The hard leash has been checked
		/// (<see cref="TryRejoinOwner"/>).
		/// </summary>
		private static void FollowOwner(AIController controller, PetIdleState settings, IAICompanion pet, float deltaTime)
		{
			if (pet.PetOwner == null || pet.PetOwner.Transform == null)
			{
				// Orphaned: the owner despawned. Stand still rather than pathing to a stale point.
				controller.ClearPath();
				controller.Stop();
				return;
			}

			Vector3 ownerPosition = pet.PetOwner.Transform.position;
			Vector3 petPosition = controller.Character.Transform.position;
			float sqrDistance = (ownerPosition - petPosition).sqrMagnitude;
			float radius = controller.Navigator.Radius;
			float followDistance = FollowDistanceFor(settings.FollowDistance, radius);

			if (Decide(sqrDistance, settings.TeleportDistance, followDistance) == FollowStep.Hold)
			{
				controller.ClearPath();
				controller.Stop();
				controller.PetStuckTimer = 0f;
				return;
			}

			controller.Resume();

			/* A point on a sphere around the owner rather than their feet, so the pet settles beside them instead of shoving
			 * into their collider. Closing slightly inside the follow distance is the hysteresis that stops the stop/go
			 * flicker. */
			float standoff = Standoff(followDistance, settings.FollowHysteresis, radius);
			Vector3 heel = Vector3Extensions.GetNearestPositionOnSphere(petPosition, ownerPosition, standoff);

			AIMovementResult result = controller.TryMoveTo(heel);
			WatchForWedge(controller, settings, pet, result == AIMovementResult.Failed, followDistance, deltaTime);
		}

		/// <summary>
		/// Follows up one step of walking, to its owner or to a friend it means to cast on: counts the time it is wedged,
		/// tries to walk it out, and puts it beside its owner when that does not help.
		/// </summary>
		/// <param name="controller">The pet's brain.</param>
		/// <param name="settings">The follow settings.</param>
		/// <param name="pet">The pet.</param>
		/// <param name="requestFailed">True when the move request failed outright.</param>
		/// <param name="tolerance">How near its destination counts as there.</param>
		/// <param name="deltaTime">Seconds the update covers.</param>
		private static void WatchForWedge(AIController controller, PetIdleState settings, IAICompanion pet, bool requestFailed, float tolerance, float deltaTime)
		{
			if (pet.PetOwner == null || pet.PetOwner.Transform == null)
			{
				return;
			}

			Vector3 ownerPosition = pet.PetOwner.Transform.position;
			AIMovementProgress progress = requestFailed
				? AIMovementProgress.Idle
				: controller.GetMovementProgress(deltaTime, tolerance);

			controller.PetStuckTimer = AdvanceStuck(controller.PetStuckTimer, requestFailed, progress,
				controller.LastPathWasPartial, deltaTime, out bool tryRecover);
			if (tryRecover)
			{
				// Try to walk out of it first; teleporting is visible, so it comes last.
				controller.TryRecoverFromStuck(ownerPosition);
			}

			// Soft leash: wedged long enough that walking is not going to resolve it.
			if (StuckTeleports(controller.PetStuckTimer, settings.StuckTeleportSeconds))
			{
				TeleportToOwner(controller, settings, ownerPosition);
			}
		}

		/// <summary>Places the pet beside its owner and clears its navigation state.</summary>
		private static void TeleportToOwner(AIController controller, PetIdleState settings, Vector3 ownerPosition)
		{
			// Beside the owner, not inside them.
			Vector3 arrival = Vector3Extensions.GetNearestPositionOnSphere(
				controller.Character.Transform.position,
				ownerPosition,
				ArrivalRadius(settings.FollowDistance, controller.Navigator.Radius));

			/* Nothing to stand on there: the owner is flying, or out on the water. Warping would throw the body into the air
			 * and the agent would snap it back a tick later, over and over; it waits where it is and comes once they land. */
			if (AIController.TrySampleNavMesh(arrival, out Vector3 ground))
			{
				controller.WarpTo(ground);
			}
			controller.Stop();
			controller.PetStuckTimer = 0f;
		}

		/// <summary>The follow distance in force: the authored one, never less than the agent's own width.</summary>
		/// <param name="followDistance">The asset's <see cref="PetIdleState.FollowDistance"/>.</param>
		/// <param name="agentRadius">The pet's agent radius.</param>
		public static float FollowDistanceFor(float followDistance, float agentRadius)
		{
			return Mathf.Max(followDistance, agentRadius * 2f);
		}

		/// <summary>How close the pet closes when it catches up: inside the follow distance by the hysteresis, never into the owner.</summary>
		/// <param name="followDistance">The follow distance in force (<see cref="FollowDistanceFor"/>).</param>
		/// <param name="hysteresis">The asset's <see cref="PetIdleState.FollowHysteresis"/>.</param>
		/// <param name="agentRadius">The pet's agent radius.</param>
		public static float Standoff(float followDistance, float hysteresis, float agentRadius)
		{
			return Mathf.Max(followDistance - hysteresis, agentRadius * 1.5f);
		}

		/// <summary>How far from its owner a teleported pet lands.</summary>
		/// <param name="followDistance">The asset's <see cref="PetIdleState.FollowDistance"/>.</param>
		/// <param name="agentRadius">The pet's agent radius.</param>
		public static float ArrivalRadius(float followDistance, float agentRadius)
		{
			return Mathf.Max(followDistance * 0.5f, agentRadius * 2f);
		}

		/// <summary>The follow band: teleport past the hard leash (when one is set), hold inside the follow distance, else catch up.</summary>
		/// <param name="sqrDistance">Squared metres from pet to owner.</param>
		/// <param name="teleportDistance">The asset's <see cref="PetIdleState.TeleportDistance"/>; 0 or below disables it.</param>
		/// <param name="followDistance">The follow distance in force (<see cref="FollowDistanceFor"/>).</param>
		public static FollowStep Decide(float sqrDistance, float teleportDistance, float followDistance)
		{
			if (teleportDistance > 0f && sqrDistance > teleportDistance * teleportDistance)
			{
				return FollowStep.Teleport;
			}
			return sqrDistance <= followDistance * followDistance ? FollowStep.Hold : FollowStep.CatchUp;
		}

		/// <summary>
		/// The aggressive stance's sweep clock: counts <paramref name="timer"/> down by <paramref name="deltaTime"/> and, when
		/// it runs out, re-arms it at <paramref name="rate"/> and says a sweep is due.
		/// </summary>
		/// <param name="timer">The clock (the row's <see cref="BrainTimers.SubState"/>).</param>
		/// <param name="deltaTime">Seconds the update covers.</param>
		/// <param name="rate">Seconds between sweeps.</param>
		/// <returns>True when a sweep runs now.</returns>
		public static bool SweepDue(ref float timer, float deltaTime, float rate)
		{
			timer -= deltaTime;
			if (timer > 0f)
			{
				return false;
			}
			timer = rate;
			return true;
		}

		/// <summary>
		/// The wedge timer after one catch-up step. A failed request (nowhere near the owner on the NavMesh), a stuck agent
		/// and a partial path all count as stuck: a partial path means the owner is where the pet cannot walk (across a gap,
		/// up a ledge, behind a door), and walking to the nearest reachable point and standing there is the classic "my pet
		/// is stuck" report. A path still being computed leaves the timer alone; real progress clears it.
		/// </summary>
		/// <param name="stuck">The timer before the step.</param>
		/// <param name="requestFailed">True when the move request failed outright.</param>
		/// <param name="progress">The movement progress (ignored when the request failed).</param>
		/// <param name="pathPartial">True when the last accepted path was partial.</param>
		/// <param name="deltaTime">Seconds the update covers.</param>
		/// <param name="tryRecover">True when the generic stuck recovery should try to walk the pet out.</param>
		/// <returns>The timer after the step.</returns>
		public static float AdvanceStuck(float stuck, bool requestFailed, AIMovementProgress progress, bool pathPartial, float deltaTime, out bool tryRecover)
		{
			tryRecover = false;
			if (requestFailed)
			{
				return stuck + deltaTime;
			}
			if (progress == AIMovementProgress.Stuck || pathPartial)
			{
				tryRecover = true;
				return stuck + deltaTime;
			}
			return progress != AIMovementProgress.Computing ? 0f : stuck;
		}

		/// <summary>Whether a pet wedged for <paramref name="stuck"/> seconds teleports; 0 or below disables it.</summary>
		public static bool StuckTeleports(float stuck, float stuckTeleportSeconds)
		{
			return stuckTeleportSeconds > 0f && stuck >= stuckTeleportSeconds;
		}
	}
}
