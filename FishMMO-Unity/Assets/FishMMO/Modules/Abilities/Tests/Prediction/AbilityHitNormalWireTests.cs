using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using WireRoundTrip = FishMMO.UnitTests.Harness.WireRoundTrip;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The hit message's surface normal: one packed word (<see cref="AbilityObjectHitBroadcast.PackedNormal"/>) read and
	/// written through <see cref="AbilityObjectHitBroadcast.Normal"/>, at <see cref="AimDirectionCompression"/>'s resolution.
	/// </summary>
	/// <remarks>Read back through the generated serializers, so the assertions are about what a peer receives.</remarks>
	[TestFixture]
	public class AbilityHitNormalWireTests
	{
		/// <summary>Half a yaw step plus half a pitch step, with float slack: the most a packed direction can be off by.</summary>
		private const float Resolution = 2e-4f;

		private static AbilityObjectHitBroadcast Impact(Vector3 normal)
		{
			return new AbilityObjectHitBroadcast
			{
				CasterObjectID = 7u,
				AbilityID = 31L,
				ContainerID = 1234,
				ObjectID = 2,
				VictimObjectID = 12u,
				Point = new Vector3(1f, 2f, 3f),
				Normal = normal,
			};
		}

		private static void AssertClose(Vector3 expected, Vector3 actual, string what)
		{
			LogAssert.IsTrue(Mathf.Abs(expected.x - actual.x) <= Resolution &&
				Mathf.Abs(expected.y - actual.y) <= Resolution &&
				Mathf.Abs(expected.z - actual.z) <= Resolution,
				$"{what}: sent {expected.ToString("F6")}, read {actual.ToString("F6")}");
		}

		[Test]
		public void AUnitNormal_RoundTrips_WithinTheAimResolution()
		{
			Vector3[] normals =
			{
				Vector3.up,
				Vector3.forward,
				Vector3.back,
				Vector3.left,
				new Vector3(0.3f, 0.8f, -0.52f).normalized,
				new Vector3(-0.7f, -0.1f, 0.7f).normalized,
				new Vector3(0.001f, 0.99999f, 0.002f).normalized,
				new Vector3(-0.2f, -0.97f, 0.1f).normalized,
			};
			foreach (Vector3 normal in normals)
			{
				AbilityObjectHitBroadcast read = WireRoundTrip.RoundTrip(Impact(normal));
				AssertClose(normal, read.Normal, "through the wire");
				LogAssert.AreEqual(AbilityObjectHitBroadcast.EncodeNormal(normal), read.PackedNormal, "the packed word arrives whole");
				AssertClose(AimDirectionCompression.Quantize(normal), read.Normal, "exactly what the aim packer makes of it");
				LogAssert.IsTrue(Mathf.Abs(read.Normal.magnitude - 1f) < 1e-4f, $"a unit normal stays unit ({read.Normal.magnitude})");
			}

			// Need not be normalised: a long normal reads back as its direction.
			AssertClose(Vector3.right, WireRoundTrip.RoundTrip(Impact(Vector3.right * 40f)).Normal, "a scaled normal");
		}

		[Test]
		public void ZeroAndNonFiniteNormals_ComeBackAsZero()
		{
			Vector3[] degenerate =
			{
				Vector3.zero,
				new Vector3(1e-9f, 0f, 0f),
				new Vector3(float.NaN, 1f, 0f),
				new Vector3(0f, float.NaN, 0f),
				new Vector3(float.PositiveInfinity, 0f, 0f),
				new Vector3(0f, 0f, float.NegativeInfinity),
			};
			foreach (Vector3 normal in degenerate)
			{
				AbilityObjectHitBroadcast sent = Impact(normal);
				LogAssert.AreEqual(0u, sent.PackedNormal, $"{normal} packs as no normal");
				AbilityObjectHitBroadcast read = WireRoundTrip.RoundTrip(sent);
				LogAssert.AreEqual(Vector3.zero, read.Normal,
					$"{normal} reads back as zero, not as the packer's fallback direction, so a receiver skips it as the server did");
			}
			LogAssert.AreEqual(Vector3.zero, default(AbilityObjectHitBroadcast).Normal, "a message left at its default has no normal");
		}

		[Test]
		public void StraightDown_StaysStraightDown()
		{
			/* The aim packer writes straight down as 0, the word that means "no normal"; the hit message moves it to
			 * another word so a ceiling's normal is not lost. */
			LogAssert.AreEqual(0u, AimDirectionCompression.Encode(Vector3.down), "the collision the message works around");
			AbilityObjectHitBroadcast sent = Impact(Vector3.down);
			LogAssert.AreNotEqual(0u, sent.PackedNormal, "straight down is a normal, not the absence of one");
			AbilityObjectHitBroadcast read = WireRoundTrip.RoundTrip(sent);
			LogAssert.AreEqual(Vector3.down, read.Normal, "and reads back exactly");

			// Straight up, the flat ground normal, is exact too.
			LogAssert.AreEqual(Vector3.up, WireRoundTrip.RoundTrip(Impact(Vector3.up)).Normal, "straight up reads back exactly");
		}

		[Test]
		public void ADeflection_CarriesNoNormal()
		{
			AbilityObjectHitBroadcast deflected = Impact(new Vector3(0.6f, 0.8f, 0f));
			deflected.Deflected = true;
			deflected.PackedDeflectHeading = 0x1234ABCDu;
			LogAssert.AreNotEqual(0u, deflected.PackedNormal, "the sender set one");

			AbilityObjectHitBroadcast read = WireRoundTrip.RoundTrip(deflected);
			LogAssert.IsTrue(read.Deflected, "the deflect shape survives");
			LogAssert.AreEqual(0u, read.PackedNormal, "the normal is an impact field and is not sent on a deflection");
			LogAssert.AreEqual(Vector3.zero, read.Normal, "so a deflection reads its normal as zero");
			LogAssert.AreEqual(0x1234ABCDu, read.PackedDeflectHeading, "the heading is what a deflection carries");
		}
	}
}
