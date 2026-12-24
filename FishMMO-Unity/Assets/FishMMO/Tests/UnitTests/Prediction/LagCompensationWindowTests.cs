using System;
using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The recorded window follows the tick rate: a client with a round trip up to
	/// <see cref="CharacterPositionHistory.MaximumRoundTripMilliseconds"/> is rewound exactly at any rate, and one past it is
	/// clamped to the oldest sample.
	/// </summary>
	/// <remarks>
	/// A window fixed in milliseconds covered a 370&#160;ms round trip at 30&#160;Hz and only 300&#160;ms at 20&#160;Hz,
	/// because the interpolation term of a rewind is counted in ticks. These run the production arithmetic end to end (the
	/// client's claim, the server's anchor, the ring sized by <see cref="CharacterPositionHistory.WindowTicks"/>) at each
	/// rate the game may run.
	/// </remarks>
	[TestFixture]
	public class LagCompensationWindowTests
	{
		private const double DesignRoundTripMs = 500d;
		/// <summary>The wait before the server runs an input, which the ring adds to the round trip and the playback delay.</summary>
		private const uint QueueTicks = LagCompensationTick.InputHoldTicks;

		private GameObject go;
		private CharacterPositionHistory history;
		private MethodInfo allocate;
		private MethodInfo record;

		[SetUp]
		public void CreateHistory()
		{
			go = new GameObject("WindowTest");
			go.AddComponent<BoxCollider>();
			history = go.AddComponent<CharacterPositionHistory>();
			Type t = typeof(CharacterPositionHistory);
			allocate = t.GetMethod("AllocateBuffer", BindingFlags.Instance | BindingFlags.NonPublic);
			record = t.GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(allocate, "AllocateBuffer must exist; the ring is allocated through it.");
			LogAssert.IsNotNull(record, "Record must exist; the ring is written through it.");
		}

		[TearDown]
		public void DestroyHistory()
		{
			typeof(LagCompensationRegistry).GetMethod("Clear", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
			if (go != null)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void Window_IsSizedFromTheRoundTripAtEachTickRate()
		{
			uint interpolation = LagCompensationTick.SpectatorInterpolationTicks;
			LogAssert.AreEqual(8 + (int)interpolation + (int)QueueTicks, CharacterPositionHistory.WindowTicks(DesignRoundTripMs, 1d / 15d, interpolation, QueueTicks), "15 Hz: 7.5 ticks of round trip, rounded up, + the buffer + the wait");
			LogAssert.AreEqual(10 + (int)interpolation + (int)QueueTicks, CharacterPositionHistory.WindowTicks(DesignRoundTripMs, 1d / 20d, interpolation, QueueTicks), "20 Hz: 10 + the buffer + the wait");
			LogAssert.AreEqual(15 + (int)interpolation + (int)QueueTicks, CharacterPositionHistory.WindowTicks(DesignRoundTripMs, 1d / 30d, interpolation, QueueTicks), "30 Hz: 15 + the buffer + the wait");
		}

		[TestCase(15)]
		[TestCase(20)]
		[TestCase(30)]
		public void RoundTripsUpToTheDesign_RewindExactly_AndPastIt_Clamp(int tickRate)
		{
			double tickDelta = 1d / tickRate;
			int window = CharacterPositionHistory.WindowTicks(DesignRoundTripMs, tickDelta, LagCompensationTick.SpectatorInterpolationTicks, QueueTicks);
			allocate.Invoke(history, new object[] { window });

			/* One metre per tick, so a resolved z IS the fractional tick it was resolved at. The query runs on the tick after
			 * the newest sample, as a sweep does before its own tick is recorded. */
			const uint newest = 400;
			for (uint tick = 1; tick <= newest; ++tick)
			{
				record.Invoke(history, new object[] { tick, new Vector3(0f, 0f, tick), Quaternion.identity });
			}
			uint anchor = newest + 1;

			foreach (double roundTripMs in new[] { 0d, 50d, 120d, 250d, 333d, 420d, 480d, 499d, 500d })
			{
				CharacterPositionHistory.Snapshot snapshot = Resolve(anchor, roundTripMs, tickDelta, out RewindTarget target);
				double wanted = target.AsFractionalTick;
				LogAssert.IsTrue(Math.Abs(snapshot.Position.z - wanted) < 1e-3,
					$"{tickRate} Hz, {roundTripMs} ms round trip: rewound to {snapshot.Position.z:F3}, wanted tick {wanted:F3} " +
					$"(window {window} samples, oldest {newest - window + 1}): the recording must cover it exactly.");
			}

			// Past the design round trip the recording ends: the answer is the oldest sample, nearer than the claim.
			CharacterPositionHistory.Snapshot past = Resolve(anchor, DesignRoundTripMs + 1000d * tickDelta * 2d, tickDelta, out RewindTarget beyond);
			LogAssert.AreEqual((float)(newest - window + 1), past.Position.z,
				$"{tickRate} Hz: a round trip two ticks past the design resolves to the oldest sample (wanted {beyond.AsFractionalTick:F2}).");
		}

		private CharacterPositionHistory.Snapshot Resolve(uint anchor, double roundTripMs, double tickDelta, out RewindTarget target)
		{
			// A claim is as old as the round trip and the wait on the server make it by the time its input runs.
			LagCompensationTick.ResolveViewOffset(roundTripMs + QueueTicks * tickDelta * 1000d, tickDelta, out byte ticks, out byte fraction);
			LogAssert.IsTrue(LagCompensationTick.ResolveAnchor(anchor, ticks, fraction, out target), "the anchor resolves");
			LogAssert.IsTrue(history.TryResolve(target, out CharacterPositionHistory.Snapshot snapshot), "the history answers");
			return snapshot;
		}
	}
}
