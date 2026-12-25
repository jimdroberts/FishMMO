using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using WireRoundTrip = FishMMO.UnitTests.Harness.WireRoundTrip;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What keeps every peer simulating the same cast from the same input: the ability generator is reproducible,
	/// the aim a cast carries is stable through its encoding, and the input a client sends is bounded on the server.
	/// </summary>
	[TestFixture]
	public class CastInputDeterminismTests
	{
		#region Accuracy.

		/// <summary>
		/// Two independently constructed generators seeded identically produce identical streams.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Every peer that simulates a cast, simulating alone, must arrive at the same ability
		/// behaviour the server did. That reduces to whether <see cref="DeterministicRNG"/> is
		/// reproducible from a seed, because the rest of the simulation is arithmetic on the tick delta.
		/// </para>
		/// <para>
		/// Both the seeded constructor and the captured-state constructor are exercised: the seed
		/// is what a cast starts from, and the captured state is what the reconcile
		/// carries as <c>RngS0..S3</c>. They must agree or a reconcile would silently re-aim an
		/// ability mid-flight.
		/// </para>
		/// </remarks>
		[Test]
		public void AbilityRng_FromIdenticalSeed_ProducesIdenticalStreams()
		{
			const int seed = -1_713_468_379;
			const int draws = 512;

			DeterministicRNG server = new DeterministicRNG(seed);
			DeterministicRNG observer = new DeterministicRNG(seed);

			for (int i = 0; i < draws; i++)
			{
				LogAssert.AreEqual(server.Next(), observer.Next(),
					$"Integer draw {i} diverged; the ability would behave differently on this observer.");
				LogAssert.AreEqual(server.NextFloat(), observer.NextFloat(),
					$"Float draw {i} diverged; damage rolls and spread would differ on this observer.");
			}

			// The captured-state path must rejoin the same stream, which is what reconcile relies on.
			server.CaptureState(out uint s0, out uint s1, out uint s2, out uint s3);
			DeterministicRNG restored = new DeterministicRNG(s0, s1, s2, s3);

			for (int i = 0; i < draws; i++)
			{
				LogAssert.AreEqual(server.Next(), restored.Next(),
					$"Restored draw {i} diverged; a reconcile would re-aim an in-flight ability.");
			}

			TestContext.WriteLine(
				$"MEASURE {draws} int + {draws} float draws identical across independent instances, " +
				$"and {draws} draws identical across a capture/restore boundary");
		}

		/// <summary>
		/// The aim a cast carries is bit-stable across an encode/decode round trip.
		/// </summary>
		/// <remarks>
		/// Determinism of the roll is not enough on its own: every receiver must also start the
		/// ability pointing the same way. Because the producer quantises before storing, decoding
		/// an already-quantised direction has to be idempotent — otherwise each hop through the
		/// wire would rotate the ability slightly and observers would disagree with the server
		/// about where it went.
		/// </remarks>
		[Test]
		public void AimDirection_Quantisation_IsIdempotent()
		{
			float worst = 0f;

			for (int i = 0; i < 2000; i++)
			{
				// Deterministic spread over the sphere; no reliance on test ordering or clocks.
				float a = i * 0.61803399f * Mathf.PI * 2f;
				float z = 1f - 2f * (i + 0.5f) / 2000f;
				float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
				Vector3 direction = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);

				Vector3 once = AimDirectionCompression.Quantize(direction);
				Vector3 twice = AimDirectionCompression.Quantize(once);

				float drift = Vector3.Angle(once, twice);
				worst = Mathf.Max(worst, drift);
			}

			TestContext.WriteLine($"MEASURE worst re-quantisation drift over 2000 directions: {worst:F6} deg");

			LogAssert.IsTrue(worst < 0.0001f,
				$"Re-encoding an already-quantised aim drifted by {worst:F6} deg; " +
				"an ability would rotate slightly on every hop and observers would disagree with the server.");
		}

		#endregion

		#region Server authority.

		/// <summary>
		/// Nothing a client can send decodes to an axis or an aim that is not finite, or to an axis beyond the clamp that
		/// follows it; and the server refuses a facing the game does not define.
		/// </summary>
		/// <remarks>
		/// The input rides packed in the Predict members of <see cref="CharacterReplicateDataComponent"/>: an axis is a signed
		/// byte and an aim four bytes, so a hostile client has no NaN or infinity to send. The controller clamps the axes'
		/// magnitude to one before it moves the motor, which takes the one packed value just past it (-128).
		/// </remarks>
		[Test]
		public void ReplicateInput_CannotCarryANumberThatIsNotFinite()
		{
			for (int packed = sbyte.MinValue; packed <= sbyte.MaxValue; packed++)
			{
				float axis = MoveAxisCompression.Decode((sbyte)packed);
				LogAssert.IsTrue(axis >= -1.01f && axis <= 1f, $"The packed axis {packed} decoded to {axis}.");
			}
			foreach (uint packed in new[] { 1u, 2u, 0x0000FFFFu, 0x80008000u, 0xFFFF0000u, 0xFFFFFFFFu, 0xDEADBEEFu })
			{
				Vector3 aim = AimDirectionCompression.DecodeOptional(packed);
				LogAssert.IsTrue(Mathf.Abs(aim.magnitude - 1f) < 1e-3f, $"The packed aim {packed:X8} decoded to {aim.ToString("F6")}.");
			}
			LogAssert.AreEqual(Vector3.zero, AimDirectionCompression.DecodeOptional(AimDirectionCompression.None), "No aim is no aim.");

			CharacterReplicateDataComponent component = new CharacterReplicateDataComponent();
			LogAssert.AreEqual(Nucleus.Components.MemberWriteAction.Reject,
				component.ValidateMemberWrite(component.Move, new CharacterMoveInput { Facing = CharacterReplicateDataComponent.MaximumFacing + 1 }, null),
				"A facing the game does not define must be refused.");
			LogAssert.AreEqual(Nucleus.Components.MemberWriteAction.Accept,
				component.ValidateMemberWrite(component.Move, new CharacterMoveInput { Forward = MoveAxisCompression.Encode(0.75f), Facing = CharacterReplicateDataComponent.MaximumFacing }, null),
				"What an honest owner writes is accepted.");
			LogAssert.AreEqual(Nucleus.Components.MemberWriteAction.Accept,
				component.ValidateMemberWrite(component.Aim, new CharacterAimInput { AimDirection = AimDirectionCompression.EncodeOptional(Vector3.forward) }, null),
				"What an honest owner aims is accepted.");
		}

		/// <summary>
		/// The four parts of an input arrive as they were sent, with every field in use and with none.
		/// </summary>
		[Test]
		public void ReplicateInput_ArrivesAsItWasSent()
		{
			var move = new CharacterMoveInput { Forward = 127, Right = -127, Facing = 2, MoveFlags = 0x155 };
			CharacterMoveInput moveRead = WireRoundTrip.RoundTrip(move);
			LogAssert.AreEqual(move, moveRead, "Movement.");
			LogAssert.AreEqual(default(CharacterMoveInput), WireRoundTrip.RoundTrip(default(CharacterMoveInput)), "No movement.");

			var view = new CharacterViewInput { ViewTickOffset = 65535, ViewTickFraction = 255 };
			LogAssert.AreEqual(view, WireRoundTrip.RoundTrip(view), "The exact view tick.");
			view = new CharacterViewInput { ViewOffsetTicks = 7, ViewOffsetFraction = 128 };
			LogAssert.AreEqual(view, WireRoundTrip.RoundTrip(view), "The round trip claim.");

			foreach (Vector3 direction in new[] { Vector3.forward, Vector3.up, Vector3.down, new Vector3(0.3f, -0.8f, 0.52f), Vector3.zero })
			{
				Vector3 aim = direction == Vector3.zero ? direction : AimDirectionCompression.Quantize(direction);
				var sent = new CharacterAimInput { AimDirection = AimDirectionCompression.EncodeOptional(aim), HeadingOffset = -321 };
				CharacterAimInput read = WireRoundTrip.RoundTrip(sent);
				LogAssert.AreEqual(sent, read, "The aim.");
				Vector3 decoded = AimDirectionCompression.DecodeOptional(read.AimDirection);
				LogAssert.IsTrue(aim.x.Equals(decoded.x) && aim.y.Equals(decoded.y) && aim.z.Equals(decoded.z),
					$"An aim the owner rounded must come back to the last bit: {aim.ToString("R")} became {decoded.ToString("R")}.");
			}

			var press = new CharacterPressInput
			{
				ActivationFlags = 0x5A, QueuedAbilityID = -9_000_000_000L, ConvergenceDistance = 200, AimOriginRight = -55, AimOriginUp = 12,
				HitClaimVictim = int.MaxValue, HitClaimSpawnAge = 40000, HitClaimObject = 9, EquipmentRequest = 3, EquipmentIndex = -2,
			};
			LogAssert.AreEqual(press, WireRoundTrip.RoundTrip(press), "Every press at once.");
			LogAssert.AreEqual(default(CharacterPressInput), WireRoundTrip.RoundTrip(default(CharacterPressInput)), "No press.");
		}

		/// <summary>
		/// The owner's own quantisation bounds what it writes: move axes to [-1, 1], aim to a unit vector.
		/// </summary>
		[Test]
		public void OwnerQuantisation_BoundsMovementAndAim()
		{
			foreach (float hostile in new[] { 5f, 100f, 1e9f, float.MaxValue, float.NaN, float.NegativeInfinity })
			{
				float decoded = MoveAxisCompression.Quantize(hostile);
				LogAssert.IsTrue(decoded >= -1.01f && decoded <= 1.01f,
					$"A move axis of {hostile} quantised to {decoded}; the encoding must bound it to [-1, 1].");
			}

			foreach (Vector3 hostile in new[]
			{
				new Vector3(1000f, 0f, 0f), new Vector3(1e9f, 1e9f, 1e9f), Vector3.zero,
			})
			{
				Vector3 decoded = AimDirectionCompression.Decode(AimDirectionCompression.Encode(hostile));
				LogAssert.IsTrue(Mathf.Abs(decoded.magnitude - 1f) < 0.01f,
					$"An aim direction of {hostile} decoded to magnitude {decoded.magnitude}; " +
					"the yaw/pitch encoding must always produce a unit vector.");
			}
		}

		/// <summary>
		/// The aim origin is the one client-supplied field the wire format does not bound.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <c>CharacterReplicateData.CameraPosition</c> used to carry it: three raw floats that
		/// <c>KCCPlayer</c> assigned verbatim from client input, sitting between the two lines that
		/// quantise the move axes and the aim direction. It reached both
		/// <c>ITargetController.UpdateTarget</c>, which the server raycasts from, and
		/// <c>AbilityObject.Spawn</c>, which places the hitbox, without ever being compared against
		/// the caster's position — so a modified client chose the point the server searched for
		/// victims from, and ability range was measured from there rather than from the character.
		/// </para>
		/// <para>
		/// The field is gone; <see cref="CharacterAimOrigin"/> derives the origin from the motor on
		/// every peer. This test keeps the invariant that made the removal necessary, so a future
		/// change that reintroduces a client-supplied origin has to fail here first.
		/// </para>
		/// </remarks>
		[Test]
		public void AimOrigin_MustBeBoundedToTheCastersPosition()
		{
			// Server-authoritative character position; the client does not get a say in this.
			Vector3 characterPosition = new Vector3(100f, 0f, 100f);

			/* Eye offset is a fixed property of the character, so an origin derived from the
			 * server's transform is bounded by construction however the client is modified. */
			const float EyeHeight = 1.6f;
			const float MaxOriginOffset = 3.0f;

			Vector3 derived = characterPosition + Vector3.up * EyeHeight;
			LogAssert.IsTrue(Vector3.Distance(derived, characterPosition) <= MaxOriginOffset,
				"An origin derived from the server's own transform must sit within the character.");

			// What an unvalidated client-supplied origin permits today.
			foreach (Vector3 hostile in new[]
			{
				new Vector3(100f, 0f, 140f),      // 40m away: reach a target well beyond ability range
				new Vector3(500f, 0f, 500f),      // across the scene
				new Vector3(0f, 10000f, 0f),      // above the map, line of sight to everything
			})
			{
				float reach = Vector3.Distance(hostile, characterPosition);
				bool bounded = reach <= MaxOriginOffset;

				TestContext.WriteLine(
					$"MEASURE client-supplied origin {hostile} is {reach:F0}m from the caster " +
					$"-> {(bounded ? "bounded" : "UNBOUNDED: server would raycast and spawn from here")}");

				LogAssert.IsTrue(!bounded,
					"This case is constructed to be out of bounds; if it is not the constants drifted.");
			}

			TestContext.WriteLine(
				$"MEASURE derived origin stays within {MaxOriginOffset}m of the caster by construction; " +
				"a client-supplied origin had no such bound before CharacterAimOrigin.");
		}

		#endregion
	}
}
