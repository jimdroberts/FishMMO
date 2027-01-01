using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Guards the moving-platform prediction contract as it stands after issue #228: the platform
	/// is simulated on every peer and reconciled, its step is deterministic so a reconcile replay
	/// reproduces the server's walk, the motor actually conveys a rider, and the rider consults the
	/// platform's velocity ring only in its own tick domain.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Three platform reports in a week ("standing on platforms but not moving with them",
	/// "falling through the moving platform", "still") came down to two defects this fixture now
	/// pins. The rider was never carried: <c>SetPlatformVelocity</c> fed <c>BaseVelocity</c>, which
	/// the controller overwrites before the move. And the client platform was dead-reckoned
	/// open-loop from a one-shot payload — seeded behind the server and never rolled back — so a
	/// reconcile replay probed a deck up to a round trip away from where the rider stood.
	/// </para>
	/// <para>
	/// The fixture keeps its historical name; the catch-up it was written for is gone, replaced by
	/// the model it should have had: every peer simulating the platform, the server's state reconciling it and replays
	/// stepping it again.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class PlatformCatchUpTests
	{
		private readonly List<GameObject> spawned = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			for (int i = 0; i < spawned.Count; ++i)
			{
				if (spawned[i] != null)
				{
					UnityEngine.Object.DestroyImmediate(spawned[i]);
				}
			}
			spawned.Clear();
		}

		/// <summary>
		/// A twin that starts from the server's tick-W state and steps K more ticks lands exactly
		/// where the server lands after W + K ticks — across several direction reversals. This is
		/// the determinism a reconcile replay relies on: rollback to the server's state, replay the
		/// same steps, arrive at the same deck.
		/// </summary>
		[Test]
		public void SnapshotPlusCatchUp_EqualsTheServersWalk()
		{
			const float tickDelta = 1f / 30f;
			// Long enough to cross multiple corners at the default 4 u/s over 5 u legs.
			const int snapshotTick = 47;
			const int transitTicks = 23;

			KCCPlatform server = MakePlatform("serverPlatform");
			KCCPlatform client = MakePlatform("clientPlatform");

			// The server walks to the snapshot tick...
			for (int i = 0; i < snapshotTick; ++i)
			{
				server.Step(tickDelta);
			}

			// ...the reconcile carries its pose and goal index...
			client.transform.position = server.transform.position;
			SetPrivateField(client, "goalIndex", GetPrivateField<byte>(server, "goalIndex"));

			// ...and both sides then advance the same number of ticks: the server live, the
			// client as replay. The two walks must be the same walk.
			for (int i = 0; i < transitTicks; ++i)
			{
				server.Step(tickDelta);
				client.Step(tickDelta);
			}

			LogAssert.IsTrue((server.transform.position - client.transform.position).sqrMagnitude < 1e-10f,
				"Rollback-then-step must reproduce the server's walk exactly — this is the determinism a " +
				"reconcile replay relies on. A drift here means Step reads something outside (position, " +
				"goalIndex, delta) and the platform phase can never be trusted.");
			LogAssert.AreEqual(GetPrivateField<byte>(server, "goalIndex"), GetPrivateField<byte>(client, "goalIndex"),
				"Including the corner snap: both walks must agree which waypoint they are heading for.");
		}

		/// <summary>
		/// SOURCE — the platform steps on every peer that simulates it, in the network loop's fixed update (so a reconcile
		/// replay steps it again), records each tick's velocity under the tick that ran, and builds its reconcile after the
		/// step: no server-only branch, no payload catch-up, no hand-rolled rollback.
		/// </summary>
		/// <remarks>
		/// Each of those absences is a thing an open-loop client platform needed. Their return would mean the client platform
		/// was no longer reconciled, and a replay would probe a deck up to a round trip away from where the rider stood.
		/// </remarks>
		[Test]
		public void Platform_StepsOnEveryPeerThatSimulatesIt()
		{
			string source = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlatform.cs");
			int step = source.IndexOf("protected override void OnEarlyFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)", System.StringComparison.Ordinal);
			int late = source.IndexOf("protected override void OnLateFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)", step, System.StringComparison.Ordinal);
			LogAssert.IsTrue(step >= 0 && late > step, "The fixed update and the late fixed update must both exist, in that order.");
			string body = source.Substring(step, late - step);

			LogAssert.IsTrue(body.Contains("Step((float)") && body.Contains("RecordTickVelocity(stepDelta.Tick, LastCompletedTickVelocity);"),
				"The fixed update must step the platform and record the velocity under the tick that ran (the replayed tick " +
				"during a replay), so a rider simulating that tick reads the same value.");
			LogAssert.IsFalse(body.Contains("IsServerStarted"),
				"The step must not branch on the server: a client platform stepped only by the server's state is never " +
				"ahead of the rider standing on it.");
			int lateEnd = source.IndexOf("}", source.IndexOf("CreateReconcile();", late, System.StringComparison.Ordinal), System.StringComparison.Ordinal);
			LogAssert.IsTrue(lateEnd > late, "The late fixed update must build the reconcile.");
			LogAssert.IsFalse(source.Contains("ComputeObserverFastForwardTicks") || source.Contains("serverTickAtWrite"),
				"No payload catch-up. The reconcile places the platform; a fast-forward at spawn aligned " +
				"it to the interpolated observer frame, BEHIND the server, the opposite of what a deck " +
				"the owner stands on needs.");
			LogAssert.IsFalse(source.Contains("OnPreReplicateReplay") || source.Contains("TryGetPositionForTick"),
				"No hand-rolled geometry rewind. The reconcile rolls the platform back; a second " +
				"rewind on top of it would fight it.");
		}

		/// <summary>
		/// SOURCE — the motor conveys the platform velocity through KCC's attached-rigidbody seam,
		/// which the controller cannot overwrite, and never through <c>BaseVelocity</c>.
		/// </summary>
		/// <remarks>
		/// The behavioural half lives in <c>PlatformSimPlayModeTests</c> (a rider standing still
		/// on the ferry must move exactly with it); this half names the seam so the reason is
		/// findable from the code. <c>BaseVelocity += _platformVelocity</c> is the exact line that
		/// made every build before issue #228 drop riders off moving decks: UpdateVelocity replaces
		/// BaseVelocity on the same tick, and with the shipped sharpness (10000) the Lerp clamps
		/// to its target and keeps nothing of what was added.
		/// </remarks>
		[Test]
		public void Motor_ConveysPlatformVelocity_WhereTheControllerCannotEraseIt()
		{
			string motor = ReadSource("Assets/KinematicCharacterController/Core/KinematicCharacterMotor.cs");
			LogAssert.IsFalse(motor.Contains("BaseVelocity += _platformVelocity"),
				"The platform velocity must never be added to BaseVelocity: CharacterController.UpdateVelocity " +
				"rewrites BaseVelocity before the move and the carry is lost on the same tick.");
			LogAssert.IsTrue(motor.Contains("_attachedRigidbodyVelocity = platformCarry;") &&
				motor.Contains("InternalCharacterMove(ref _attachedRigidbodyVelocity, deltaTime);"),
				"The carry must ride _attachedRigidbodyVelocity and be moved by InternalCharacterMove — " +
				"the same path KCC uses for a PhysicsMover, applied after UpdateVelocity has run.");
			LogAssert.IsTrue(motor.Contains("platformCarry != Vector3.zero && _attachedRigidbody == null"),
				"A real attached rigidbody must keep precedence; the platform seam fills in only when " +
				"KCC found nothing to attach to.");
		}

		/// <summary>
		/// SOURCE — the rider consults the platform's velocity ring on the client only.
		/// </summary>
		/// <remarks>
		/// The ring is keyed in the client's tick domain (LocalTick live, ClientReplayTick during a
		/// replay). A replicate's tick is the owning client's unsynchronised counter, so on the
		/// server the same lookup against a server-keyed ring is an arbitrary hit or a miss — and
		/// the server never replays, so its live value is the correct one.
		/// </remarks>
		[Test]
		public void Rider_ReadsThePlatformRing_OnlyOnTheClient()
		{
			string player = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			LogAssert.IsTrue((player.Contains("if (base.IsServerStarted ||") || player.Contains("if (isServer ||")) &&
				player.Contains("!currentPlatform.TryGetVelocityForTick(input.GetTick(), out platformVelocity))"),
				"KCCPlayer must take LastCompletedTickVelocity on the server and consult the ring only on " +
				"the client, where the input tick and the ring share a domain.");
		}

		/// <summary>
		/// SOURCE — the platform's rider detection is a solid contact sensor whose contacts set and clear the rider's platform.
		/// </summary>
		/// <remarks>
		/// Riding regression, reported live: players stood on platforms (solid collision fine) while the deck slid out from
		/// under them, because the rider-detection volume never saw them, so SetPlatform never ran and SetPlatformVelocity
		/// stayed zero. The sensor must be wired to the platform's enter and exit handlers; its contact layers must include
		/// the Player layer characters live on (authored on the sensor).
		/// </remarks>
		[Test]
		public void RiderVolume_IsWiredToThePlatform()
		{
			string platformSource = ReadSource(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlatform.cs");
			LogAssert.IsTrue(platformSource.Contains("platformCollider.ContactKind = ContactKind.Solid;"),
				"KCCPlatform.Awake must make its rider volume a solid contact sensor.");
			LogAssert.IsTrue(platformSource.Contains("platformCollider.ContactEntered += PlatformCollider_OnEnter;") &&
				platformSource.Contains("platformCollider.ContactExited += PlatformCollider_OnExit;"),
				"KCCPlatform.Awake must hand its rider volume's contacts to the platform, or riders are never carried.");
		}

		/// <summary>
		/// SOURCE: a player's lifts stand at the tick the server says it runs that input at, live and in a replay, and push it
		/// before its step on both peers (what that gives is measured in the dungeon module's LiftRideTests).
		/// </summary>
		[Test]
		public void Rider_MeetsALift_WhereTheServerHasIt()
		{
			string controller = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs");
			LogAssert.IsTrue(controller.Contains("Component1.TellServerLead(unchecked((uint)-controllerTickOffset));"),
				"The server must tell the player how far its clock is ahead of the input it runs.");
			LogAssert.IsTrue(controller.Contains("if (isOwner && Component1.TryGetServerTick(stepDelta.Tick, out uint runAt))"),
				"The player must take the server's tick from it, live and in a replay, before a replayed step's own remote tick.");
			string player = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			LogAssert.IsTrue(player.Contains("Motor.ShiftStepPose(push);"),
				"A lift must take the body along before the step, on both peers.");
		}

		// ── Helpers ──────────────────────────────────────────────────────────────────

		/// <summary>
		/// A platform with its goals installed directly, sidestepping Awake entirely: edit mode
		/// does not run Awake for plain MonoBehaviours. <c>Step</c> reads only (position, goals, goalIndex, delta),
		/// so identical goal lists on both twins is all the determinism test needs.
		/// </summary>
		private KCCPlatform MakePlatform(string name)
		{
			GameObject go = new GameObject(name);
			spawned.Add(go);
			KCCPlatform platform = go.AddComponent<KCCPlatform>();
			SetPrivateField(platform, "goals", new List<Vector3>
			{
				new Vector3(0f, 0f, 5f),
				new Vector3(0f, 0f, -5f),
			});
			return platform;
		}

		private static void SetPrivateField<T>(object instance, string fieldName, T value)
		{
			FieldInfo field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.IsNotNull(field, $"Private field '{fieldName}' not found on {instance.GetType().Name}.");
			field.SetValue(instance, value);
		}

		private static T GetPrivateField<T>(object instance, string fieldName)
		{
			FieldInfo field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.IsNotNull(field, $"Private field '{fieldName}' not found on {instance.GetType().Name}.");
			return (T)field.GetValue(instance);
		}

		private static string ReadSource(string relativePath)
		{
			string path = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
			LogAssert.IsTrue(ProjectFiles.Exists(path), $"{relativePath} not found at {path}.");
			return ProjectFiles.ReadAllText(path);
		}
	}
}
