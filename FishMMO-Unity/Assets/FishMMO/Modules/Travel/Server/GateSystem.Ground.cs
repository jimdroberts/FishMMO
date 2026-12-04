using KinematicCharacterController;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Seating the Gate portal: on stable ground in front of the caster, never in the air, on water, up a cliff face or
	/// through a wall.
	/// </summary>
	/// <remarks>
	/// Every query runs against the caster's motor's own <see cref="KinematicCharacterMotor.PhysicsScene"/>, layers and capsule
	/// (as <see cref="StandingSpot"/>): scene stacking loads several copies of a scene at once, and "stable ground" must mean
	/// what it means to the character controller that has to walk into the portal.
	/// </remarks>
	public partial class GateSystem
	{
		/// <summary>What the caster is told when there is no ground in front of it for a portal.</summary>
		public const string NoGroundText = "There is no firm ground in front of you for a gate.";

		/// <summary>Height above the caster's feet the search looks out from, metres: over a knee-high step, under a lintel.</summary>
		private const float PortalLookHeight = 1.0f;

		/// <summary>How far above <see cref="PortalLookHeight"/> each spot's downward search starts, metres (less under a roof).</summary>
		private const float PortalSearchAbove = 3.0f;

		/// <summary>How far below the caster's feet the ground may lie, metres: a caster in the air still opens it on the ground.</summary>
		private const float PortalSearchBelow = 50.0f;

		/// <summary>Kept clear of a roof the search starts under, metres.</summary>
		private const float PortalRoofGap = 0.1f;

		/// <summary>Raised off the ground so the capsule test does not start inside it.</summary>
		private const float PortalFootingLift = 0.05f;

		private static readonly MotorOverlap[] portalOverlapBuffer = new MotorOverlap[8];

		/// <summary>
		/// Where the caster's portal stands: the first spot, from the template's distance in toward the caster
		/// (<see cref="GateRules.PortalSearchDistance"/>), that the caster can see from chest height and that has stable,
		/// gentle ground under it with room for a character. False when none of them does.
		/// </summary>
		private static bool TryFindPortalFooting(IPlayerCharacter caster, in GateSettings settings, out Vector3 footing, out float yaw)
		{
			footing = default;
			yaw = 0.0f;
			KinematicCharacterMotor motor = caster.Motor;
			Transform transform = caster.Transform;
			if (motor == null || transform == null)
			{
				return false;
			}

			yaw = transform.eulerAngles.y;
			PhysicsScene physics = motor.PhysicsScene;
			int solid = motor.CollidableLayers.value;
			int stable = motor.StableGroundLayers.value;
			Vector3 feet = transform.position;
			Vector3 heading = GateRules.Heading(yaw);
			Quaternion facing = Quaternion.Euler(0.0f, yaw + 180.0f, 0.0f);

			// Look out from chest height, and start each downward search below any roof over the caster's head, so a gate
			// cast indoors is not seated on the roof.
			Vector3 eye = feet + Vector3.up * PortalLookHeight;
			float above = PortalSearchAbove;
			if (physics.Raycast(eye, Vector3.up, out RaycastHit roof, PortalSearchAbove, solid, QueryTriggerInteraction.Ignore))
			{
				above = Mathf.Max(0.0f, roof.distance - PortalRoofGap);
			}
			float drop = PortalLookHeight + above + PortalSearchBelow;

			for (int step = 0; step < GateRules.PortalSearchSteps; ++step)
			{
				float distance = GateRules.PortalSearchDistance(step, settings.ForwardDistance, settings.Radius);
				Vector3 top = eye + heading * distance + Vector3.up * above;

				// Nothing solid between the caster and the top of the search: the portal does not open behind a wall.
				Vector3 sight = top - eye;
				if (physics.Raycast(eye, sight.normalized, out _, sight.magnitude, solid, QueryTriggerInteraction.Ignore))
				{
					continue;
				}

				// The first solid thing below must be ground the character may stand on: not water, not a cliff face.
				if (!physics.Raycast(top, Vector3.down, out RaycastHit ground, drop, solid, QueryTriggerInteraction.Ignore) ||
					(stable & (1 << ground.collider.gameObject.layer)) == 0 ||
					Vector3.Angle(Vector3.up, ground.normal) > motor.MaxStableSlopeAngle)
				{
					continue;
				}

				// Room for a character on it, so a traveller can walk in rather than the portal standing inside a tree or a table.
				Vector3 candidate = ground.point + Vector3.up * PortalFootingLift;
				if (motor.CharacterCollisionsOverlap(candidate, facing, portalOverlapBuffer) > 0)
				{
					continue;
				}

				footing = ground.point;
				return true;
			}
			return false;
		}
	}
}
