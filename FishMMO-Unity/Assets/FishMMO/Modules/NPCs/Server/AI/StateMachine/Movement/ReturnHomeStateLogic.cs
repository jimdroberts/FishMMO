namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What a return home does with this update's movement progress.</summary>
	public enum ReturnHomeStep : byte
	{
		/// <summary>Still walking: nothing to do.</summary>
		Walk,

		/// <summary>Home: the evade ends, the threat table empties, the NPC goes back to its calm states.</summary>
		Complete,

		/// <summary>Stuck: recover, escalating to a warp with home as the fallback.</summary>
		Recover,

		/// <summary>No path: ask again, and warp home when home is not on the NavMesh.</summary>
		Reissue,
	}

	/// <summary>
	/// <see cref="AIStateKind.ReturnHome"/> as data: walk (or warp) home at run speed. Whether the walk is an evade and
	/// whether it heals belong to the leash that sent it, which the brain holds, not this state (see
	/// <see cref="ReturnHomeState"/>). Tuning from the asset; no per-NPC scratch.
	/// </summary>
	public static class ReturnHomeStateLogic
	{
		/// <summary>Drops the target, runs, and heads for home itself (or a point around it when home will not sample).</summary>
		public static void Enter(AIController controller, ReturnHomeState settings)
		{
			controller.Target = null;
			controller.LookTarget = null;
			controller.Navigator.Speed = controller.RunSpeed;
			controller.Resume();

			/* Home itself rather than a random point near it: a sample that failed used to leave the NPC pathless while
			 * every arrival check said it had arrived. The arrival radius brings the spread back without that risk. */
			if (controller.TryMoveTo(controller.Home, throttle: false) == AIMovementResult.Failed &&
				settings.HomeArrivalRadius > 0f)
			{
				controller.SetRandomHomeDestination(settings.HomeArrivalRadius);
			}
		}

		/// <summary>Back to walking speed.</summary>
		public static void Exit(AIController controller, ReturnHomeState settings)
		{
			controller.Navigator.Speed = controller.WalkSpeed;
		}

		/// <summary>Walks home; arrives, recovers from being stuck, or warps when home cannot be pathed to.</summary>
		public static void Update(AIController controller, ReturnHomeState settings, float deltaTime)
		{
			/* A pet's home is its owner, so this doubles as "catch up with the player": repathing every update tracks a
			 * moving anchor, and for a stationary home the throttle makes it a no-op. */
			if (controller.OwningPet != null)
			{
				controller.TryMoveTo(controller.Home);
			}

			switch (Decide(controller.GetMovementProgress(deltaTime, settings.HomeArrivalRadius)))
			{
				case ReturnHomeStep.Complete:
					controller.CompleteReturnHome();
					return;

				case ReturnHomeStep.Recover:
					/* Returning home is the one movement an NPC must not fail: it pulls a leashed mob out of terrain it
					 * should never have been in. */
					controller.TryRecoverFromStuck(controller.Home);
					return;

				case ReturnHomeStep.Reissue:
					if (controller.TryMoveTo(controller.Home, throttle: false) == AIMovementResult.Failed)
					{
						// Home is not on the NavMesh. Warping is the only way back.
						controller.WarpTo(controller.Home);
						controller.CompleteReturnHome();
					}
					return;
			}
		}

		/// <summary>The step for a movement progress.</summary>
		public static ReturnHomeStep Decide(AIMovementProgress progress)
		{
			switch (progress)
			{
				case AIMovementProgress.Arrived: return ReturnHomeStep.Complete;
				case AIMovementProgress.Stuck: return ReturnHomeStep.Recover;
				case AIMovementProgress.Idle: return ReturnHomeStep.Reissue;
				default: return ReturnHomeStep.Walk;
			}
		}
	}
}
