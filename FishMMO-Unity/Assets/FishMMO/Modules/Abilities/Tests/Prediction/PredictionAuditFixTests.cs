using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using FishMMO.UnitTests.Harness;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The pure rules added by the eighth prediction audit (the Prediction README lists them): each is the smallest statement
	/// of a fix, tested without a server.
	/// </summary>
	public class PredictionAuditFixTests
	{
		// ── Body heading over the shoulder ────────────────────────────────

		[Test]
		public void TheBodysTurnOverTheShoulder_IsTheSameSmallAngle_AtAnyPitch()
		{
			Vector3 drawn = new Vector3(0f, 1.5f, 0f);
			foreach (float pitch in new[] { 0f, 30f, 60f, 75f, 85f, 89f })
			{
				Quaternion view = Quaternion.Euler(pitch, 0f, 0f);
				Vector3 forward = view * Vector3.forward;
				// Over the shoulder: 0.55 m right, 0.2 m up, 2.5 m back.
				Vector3 camera = drawn + view * new Vector3(0.55f, 0.2f, -2.5f);
				// The crosshair rests on something very near (the ground at the character's feet).
				Vector3 body = AimConvergence.BodyPoint(camera, forward, drawn, 0.5f, drawn);
				Vector3 heading = AimConvergence.BodyHeading(drawn, body, forward);
				float turn = Mathf.Abs(Vector3.SignedAngle(Vector3.forward, heading, Vector3.up));
				// 5.2 degrees wherever the floor applies; at the very limit of the pitch the far end of the ray is all there is (7.2).
				LogAssert.IsTrue(turn < 8f, $"looking {pitch} degrees down the body turns {turn:0.0} degrees off the view; it was 19 at 75 and 45 at 85");
			}
		}

		/// <summary>
		/// The aim is never bent to fit the body's heading: the offset covers the whole circle, so the shot stays on the
		/// crosshair and the body still faces where it should, even when the aim's own heading points backwards.
		/// </summary>
		[Test]
		public void AnAimWhoseHeadingPointsBackwards_StillGivesTheBodyItsOwn_AndIsLeftOnTheCrosshair()
		{
			Vector3 bodyHeading = Vector3.forward;
			// Looking almost straight down, with the eye a few centimetres ahead of where the body is drawn: the aim's
			// ground-plane part points BACKWARDS.
			Vector3 aim = AimDirectionCompression.Quantize(new Vector3(0.01f, -1f, -0.03f).normalized);
			float needed = AimConvergence.HeadingOffsetDegrees(aim, bodyHeading);
			LogAssert.IsTrue(Mathf.Abs(needed) > 135f, $"Sanity: the body is {needed:0} degrees from the aim's heading.");

			short sent = AimConvergence.EncodeHeadingOffset(needed);
			Vector3 forward = AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(aim), sent) * Vector3.forward;
			// The motor takes the heading from the rotation's forward on the ground plane (KCCController.SetInputs).
			float rebuilt = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.up);
			LogAssert.IsTrue(Mathf.Abs(rebuilt) < 0.5f, $"The server rebuilds the body's heading from the aim and the offset ({rebuilt:0.00} degrees off).");

			string player = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			StringAssert.Contains("aimDirection = AimDirectionCompression.Quantize(aim);", player,
				"The aim sent is the crosshair's, never turned to make the body's heading fit: that moved shots 15 to 20 degrees.");
		}

		[Test]
		public void LookingStraightDown_TheAimStillHasItsHeading()
		{
			foreach (float yaw in new[] { 0f, 90f, 200f, 315f })
			{
				foreach (float pitch in new[] { 85f, 88.5f, 89.5f, -88.5f, -89.5f })
				{
					Quaternion view = Quaternion.Euler(pitch, yaw, 0f);
					Quaternion rebuilt = AimDirectionCompression.ToRotation(view * Vector3.forward);
					float off = Vector3.Angle(view * Vector3.right, rebuilt * Vector3.right);
					LogAssert.IsTrue(off < 2f,
						$"pitch {pitch} yaw {yaw}: right is {off:0.0} degrees from the camera's; above 88.2 degrees it was a fixed world axis whichever way the camera faced");
				}
			}
		}

		// ── Where the audit found the gaps ──────────────────────────────

		[Test]
		public void TheFixesAreWiredWhereTheAuditFoundTheGaps()
		{
			string controller = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.cs");
			StringAssert.Contains("endedAbility.DestroyAbilityObjectsBetween(reconcileTick, castEnd);", controller,
				"A cast the server ended early leaves the owner's later projectile flying as a ghost.");
			StringAssert.Contains("localInputFlags.DisableBit(AbilityActivationFlags.IsConsumable);", controller,
				"The consumable flag outlives the id it describes, and every later ability press goes out as a consumable.");

			string ability = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityObject.cs");
			StringAssert.Contains("TruncateLastSweep(hitPoint);", ability, "A recorded step runs on past the wall that ended the object.");
			StringAssert.Contains("if (SceneryBetween(self.scene.GetPhysicsScene(), ClosestPointOnSegment(sweep.From, sweep.To, point), point,", ability,
				"A claim is granted on distance alone, through cover.");
			StringAssert.Contains("DamageMitigation.TryDeflect(victim, headingTransform.forward, normal, mutate: true, out _)", ability,
				"A claim against an ended object skips the victim's parry and shield.");
			StringAssert.Contains("FastForward((uint)(behind - 1));", ability, "A copy first seen in mid-flight steps through every tick it missed.");

			string player = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			StringAssert.Contains("CarryOnBlankTick(kccInput.GetTick());", player, "A rider is left behind by the deck on a tick with no input.");
		}
	}
}
