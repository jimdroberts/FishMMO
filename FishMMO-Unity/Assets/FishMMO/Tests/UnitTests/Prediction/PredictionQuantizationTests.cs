using System;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Correctness coverage for the movement axes' quantisation (<see cref="MoveAxisCompression"/>): the owner
	/// quantises its axes before it simulates with them.
	/// </summary>
	/// <remarks>
	/// A lossy encoding feeding a deterministic simulation needs two things established rather than
	/// assumed: that the loss is inside the bound claimed for it, and that the value a producer
	/// commits to survives an encode and decode untouched.
	/// </remarks>
	[TestFixture]
	public class PredictionQuantizationTests
	{
		private static readonly float[] AxisSamples =
		{
			-1f, -0.9999f, -0.75f, -0.3333f, -0.0079f, 0f, 0.0079f, 0.3333f, 0.5f, 0.75f, 1f,
		};

		// ── Movement axes ────────────────────────────────────────────────────

		[Test]
		public void MoveAxis_QuantizeIsExactlyWhatTheWireCarries()
		{
			foreach (float raw in AxisSamples)
			{
				float committed = MoveAxisCompression.Quantize(raw);
				float afterWire = MoveAxisCompression.Decode(MoveAxisCompression.Encode(committed));

				LogAssert.AreEqual(committed, afterWire,
					$"Quantize must be idempotent through the wire for {raw}; a producer that cannot " +
					"commit to its own value reintroduces owner-versus-peer divergence.");
			}
		}

		[Test]
		public void MoveAxis_StaysWithinItsAdvertisedResolution()
		{
			double worst = 0.0;
			foreach (float raw in AxisSamples)
			{
				worst = Math.Max(worst, Math.Abs(raw - MoveAxisCompression.Quantize(raw)));
			}

			TestContext.WriteLine($"MEASURE move axis quantisation error: {worst:F6} (1/127 step = {1f / 127f:F6})");

			// Half a step is the most a round-to-nearest can be out.
			LogAssert.IsTrue(worst <= (1.0 / 254.0) + 1e-6,
				$"Move axis error reached {worst:F6}, beyond the half-step this encoding allows.");
		}

		[Test]
		public void MoveAxis_OutOfRangeClamps_WithoutFlippingDirection()
		{
			/* An axis outside [-1,1] should saturate, never wrap. Scaling before clamping would let
			 * a modified client send 3.0 and have it cast through the signed byte into a negative
			 * value — the player would move backwards on the server while walking forwards locally,
			 * which is both an exploit and a desync. */
			foreach (float hostile in new[] { 2f, 5f, 300f, -2f, -5f, -300f, float.MaxValue, float.MinValue })
			{
				float decoded = MoveAxisCompression.Quantize(hostile);

				LogAssert.IsTrue(decoded >= -1.0001f && decoded <= 1.0001f,
					$"Out-of-range axis {hostile} must clamp into [-1,1]; got {decoded}.");
				LogAssert.IsTrue(Mathf.Sign(decoded) == Mathf.Sign(hostile),
					$"Out-of-range axis {hostile} wrapped to {decoded} — the sign flipped, which would " +
					"reverse the player's movement direction on the receiving peer.");
			}

			LogAssert.AreEqual(0f, MoveAxisCompression.Quantize(float.NaN),
				"A NaN axis must resolve to zero, not propagate into the motor.");
		}
	}
}
