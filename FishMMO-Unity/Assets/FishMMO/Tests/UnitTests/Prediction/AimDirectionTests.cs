using System;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Coverage for the aim-direction representation that replaced the replicated camera rotation.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The ability system is deterministic — every peer replays the same inputs and derives the same
	/// ability objects locally — so aim has to be bit-identical everywhere. The owner quantises its
	/// aim before it simulates with it, so the value it commits to is the value every peer decodes.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class AimDirectionTests
	{
		/// <summary>A spread of camera orientations including the awkward ones.</summary>
		private static Quaternion[] SampleCameraRotations()
		{
			return new[]
			{
				Quaternion.identity,
				Quaternion.Euler(0f, 40f, 0f),
				Quaternion.Euler(0f, 41.237f, 0f),
				Quaternion.Euler(12.5f, 217.31f, 0f),
				Quaternion.Euler(-33.7f, 359.9f, 0f),
				Quaternion.Euler(-60f, 180f, 0f),
				Quaternion.Euler(0f, -179.999f, 0f),   // wrap boundary
				Quaternion.Euler(89.5f, 45f, 0f),      // near-vertical
				Quaternion.Euler(-89.5f, 45f, 0f),
			};
		}

		[Test]
		public void Quantize_IsExactlyWhatTheWireCarries()
		{
			double worst = 0.0;
			foreach (Quaternion rotation in SampleCameraRotations())
			{
				Vector3 raw = rotation * Vector3.forward;
				Vector3 quantised = AimDirectionCompression.Quantize(raw);

				// The whole contract: a quantised value survives encode/decode untouched, so the
				// producer can commit to it and every peer reproduces it.
				Vector3 afterWire = AimDirectionCompression.Decode(AimDirectionCompression.Encode(quantised));
				float error = Vector3.Angle(quantised, afterWire);
				worst = Math.Max(worst, error);

				LogAssert.IsTrue(error < 0.0001f,
					$"Quantize must be idempotent through the wire; {rotation.eulerAngles} drifted {error:F6} degrees. " +
					"If this fails the producer cannot commit to the value it sends and determinism is lost.");
				LogAssert.IsTrue(Mathf.Abs(quantised.magnitude - 1f) < 0.001f,
					$"Decoded aim must be a unit vector; got magnitude {quantised.magnitude:F5}.");
			}
			TestContext.WriteLine($"MEASURE quantise idempotence worst error: {worst:F6} degrees");
		}

		[Test]
		public void Quantize_StaysWithinItsAdvertisedResolution()
		{
			double worst = 0.0;
			foreach (Quaternion rotation in SampleCameraRotations())
			{
				Vector3 raw = rotation * Vector3.forward;
				worst = Math.Max(worst, Vector3.Angle(raw, AimDirectionCompression.Quantize(raw)));
			}

			TestContext.WriteLine($"MEASURE quantisation error vs raw aim: {worst:F5} degrees " +
				$"(~{Mathf.Tan((float)worst * Mathf.Deg2Rad) * 50f * 100f:F2}cm lateral at 50m)");

			LogAssert.IsTrue(worst < 0.02f,
				$"Quantisation error reached {worst:F5} degrees, beyond the ~0.0055 degree yaw step this " +
				"representation advertises. Aim precision feeds combat, so a regression here matters.");
		}

		[Test]
		public void DegenerateAim_ResolvesDeterministically_NotToNaN()
		{
			/* A zero-length or non-finite aim is the shape a default-initialised NPC produced before
			 * the aim was replicated — the case that had every client tracing from the world origin
			 * along +Z. It must resolve to something fixed rather than to NaN, because a NaN reaching
			 * a deterministic simulation diverges peers permanently. */
			foreach (Vector3 bad in new[]
			{
				Vector3.zero,
				new Vector3(float.NaN, 0f, 0f),
				new Vector3(float.PositiveInfinity, 1f, 0f),
			})
			{
				Vector3 quantised = AimDirectionCompression.Quantize(bad);
				LogAssert.IsTrue(Mathf.Abs(quantised.magnitude - 1f) < 0.001f,
					$"Degenerate aim {bad} must resolve to a unit vector, got {quantised}.");
				LogAssert.IsTrue(Vector3.Angle(quantised, AimDirectionCompression.FallbackDirection) < 0.01f,
					$"Degenerate aim {bad} must resolve to the documented fallback, got {quantised}.");

				Quaternion rotation = AimDirectionCompression.ToRotation(bad);
				LogAssert.IsFalse(float.IsNaN(rotation.x) || float.IsNaN(rotation.y) ||
					float.IsNaN(rotation.z) || float.IsNaN(rotation.w),
					$"ToRotation({bad}) produced NaN, which would desync every peer that replayed it.");
			}
		}

		[Test]
		public void ToRotation_ReproducesTheAimAsForward_IncludingNearVertical()
		{
			// Movement rebuilds a rotation from the aim to form its planar basis, so forward must
			// come back out intact — including where LookRotation is otherwise degenerate.
			foreach (Vector3 direction in new[]
			{
				Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
				new Vector3(0.3f, 0.7f, -0.6f).normalized,
				Vector3.up, Vector3.down,
			})
			{
				Vector3 quantised = AimDirectionCompression.Quantize(direction);
				Vector3 roundTripped = AimDirectionCompression.ToRotation(quantised) * Vector3.forward;
				float error = Vector3.Angle(quantised, roundTripped);
				LogAssert.IsTrue(error < 0.05f,
					$"ToRotation({direction}) lost the aim: forward came back {error:F5} degrees off.");
			}
		}
	}
}
