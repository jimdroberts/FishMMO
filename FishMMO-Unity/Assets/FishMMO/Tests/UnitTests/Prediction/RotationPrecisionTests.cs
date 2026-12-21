using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Guards the direction encoding that peers must agree on exactly (<see cref="AimDirectionCompression"/>).
	/// </summary>
	/// <remarks>
	/// The hazard is whether re-encoding an already-decoded value returns the same bits: a producer
	/// that quantises and then simulates with the decoded value must get the same value back from
	/// every later round trip, or each hop moves it.
	/// </remarks>
	[TestFixture]
	public class RotationPrecisionTests
	{
		/// <summary>
		/// Encoding a decoded direction must return the identical bits.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A producer quantises once and then keeps the decoded value, so the decoded value must encode
		/// to the same bits. This used to fail for the 32 pitch indices nearest the two poles, because
		/// <c>Asin</c> is numerically flat there, and for straight up (0,1,0): <c>Cos(pi/2)</c> is a
		/// small NEGATIVE number in float, so the decoded vector pointed a hair backwards and
		/// re-encoded with its yaw rotated half a turn.
		/// </para>
		/// <para>
		/// The poles are the one place the round trip legitimately moves: every yaw describes the
		/// same direction there, so both sides canonicalise it to zero. That canonical form is
		/// itself a fixed point, which is what the invariant needs.
		/// </para>
		/// </remarks>
		[Test]
		public void AimDirection_EncodeOfDecode_IsAFixedPointAcrossTheWholeDomain()
		{
			int[] yaws = { 0, 1, 1234, 16384, 32768, 49152, 65535 };
			foreach (int yaw in yaws)
			{
				for (int pitch = 0; pitch <= 65535; ++pitch)
				{
					AssertFixedPoint(yaw, pitch);
				}
			}

			int[] pitches = { 0, 1, 2, 7, 100, 32768, 65528, 65533, 65534, 65535 };
			foreach (int pitch in pitches)
			{
				for (int yaw = 0; yaw <= 65535; ++yaw)
				{
					AssertFixedPoint(yaw, pitch);
				}
			}
		}

		/// <summary>Asserts one packed value survives a decode/encode round trip.</summary>
		private static void AssertFixedPoint(int yaw, int pitch)
		{
			uint packed = (uint)yaw | ((uint)pitch << 16);
			uint reencoded = AimDirectionCompression.Encode(AimDirectionCompression.Decode(packed));

			// At a pole yaw is meaningless and is canonicalised to zero by both sides.
			uint expected = (pitch == 0 || pitch == 65535) ? ((uint)pitch << 16) : packed;

			Assert.AreEqual(expected, reencoded,
				$"Re-encoding a decoded direction changed it (yaw {yaw}, pitch {pitch}). A quantised value " +
				"is kept and re-encoded on every peer, so this must be a fixed point.");
		}

		/// <summary>Straight up — the value the original bug fired on — is stable.</summary>
		[Test]
		public void AimDirection_FlatGroundNormal_SurvivesRepeatedRoundTrips()
		{
			Vector3 up = new Vector3(0f, 1f, 0f);
			uint first = AimDirectionCompression.Encode(up);

			Vector3 current = up;
			for (int i = 0; i < 16; ++i)
			{
				current = AimDirectionCompression.Quantize(current);
				Assert.AreEqual(first, AimDirectionCompression.Encode(current),
					"Repeated quantisation of straight up must not drift.");
			}

			Assert.AreEqual(0f, current.x, 1e-6f);
			Assert.AreEqual(1f, current.y, 1e-6f);
			Assert.AreEqual(0f, current.z, 1e-6f, "A pole must decode with no horizontal component at all.");
		}

		/// <summary>Quantize is a projection: applying it twice equals applying it once.</summary>
		[Test]
		public void AimDirection_QuantizeIsIdempotentOnArbitraryDirections()
		{
			Vector3[] directions =
			{
				new Vector3(0f, 1f, 0f),
				new Vector3(0f, -1f, 0f),
				new Vector3(1f, 0f, 0f),
				new Vector3(0f, 0f, 1f),
				new Vector3(0.3f, 0.9f, -0.2f),
				new Vector3(-0.7f, -0.7f, 0.1f),
				new Vector3(0.001f, 0.9999f, 0.001f),
			};

			foreach (Vector3 direction in directions)
			{
				Vector3 once = AimDirectionCompression.Quantize(direction);
				Vector3 twice = AimDirectionCompression.Quantize(once);
				Assert.AreEqual(AimDirectionCompression.Encode(once), AimDirectionCompression.Encode(twice),
					$"Quantize must be a projection; {direction} moved on the second application.");
			}
		}
	}
}
