using System;
using System.IO;
using System.Reflection;
using FishNet.Managing.Timing;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Two guards in FishNet's send path and tick loop, after a scene server stopped ticking for every player: a segment
	/// a few bytes under the MTU overflowed one connection's send buffer, the exception escaped the observer pass in
	/// OnUpdate every frame, and the tick (which runs after OnUpdate) never ran again.
	/// </summary>
	[TestFixture]
	public class TickLoopGuardTests
	{
		private const string FishNetRuntime = "Assets/Plugins/FishNet/Runtime/";

		/// <summary>
		/// A bundle buffer holds the MTU less its 4-byte tick header. This is the space the split threshold and the
		/// bundle's fit check must agree on: a segment of the full MTU does not fit an empty buffer.
		/// </summary>
		[Test]
		public void AnEmptyBundleBuffer_HoldsTheMtuLessItsTickHeader()
		{
			Type byteBuffer = typeof(TimeManager).Assembly.GetType("FishNet.Connection.ByteBuffer", true);
			object buffer = Activator.CreateInstance(byteBuffer, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { 1024, 4 }, null);
			int remaining = (int)byteBuffer.GetProperty("Remaining", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(buffer);
			Assert.AreEqual(1020, remaining);
			byteBuffer.GetMethod("Dispose").Invoke(buffer, null);
		}

		[Test]
		public void SegmentsAreSplitPastTheBufferSpace_NotPastTheMtu()
		{
			string transport = File.ReadAllText(FishNetRuntime + "Managing/Transporting/TransportManager.cs");
			StringAssert.Contains("if (segmentCount <= lowestMTU - UNPACKED_TICK_LENGTH)", transport,
				"a segment within the tick header's bytes of the MTU is split, not written whole");
		}

		[Test]
		public void ABundleChecksTheFitBeforeCopying_AndTheConnectionIsDroppedWhenItCannot()
		{
			string bundle = File.ReadAllText(FishNetRuntime + "Connection/Buffer.cs");
			int check = bundle.IndexOf("if (needed > ba.Remaining)", StringComparison.Ordinal);
			int copy = bundle.IndexOf("ba.CopySegment(tick, markTicks, segment);", StringComparison.Ordinal);
			Assert.That(check, Is.GreaterThan(0), "the exact fit is checked, for an empty buffer too");
			Assert.That(copy, Is.GreaterThan(check), "before the copy");
			StringAssert.Contains("internal bool Write(", bundle, "the caller is told when a segment was dropped");

			string connection = File.ReadAllText(FishNetRuntime + "Connection/NetworkConnection.Buffer.cs");
			StringAssert.Contains("if (!_toClientBundles[channel].Write(segment, forceNewBuffer, orderType))", connection);
			StringAssert.Contains("Disconnect(false);", connection, "a connection missing reliable data is dropped, not left out of step");
		}

		/// <summary>Every phase of the tick loop catches and reports, so one fault cannot stop the tick.</summary>
		[Test]
		public void EveryTickLoopPhase_CatchesAndCarriesOn()
		{
			string timeManager = File.ReadAllText(FishNetRuntime + "Managing/Timing/TimeManager.cs");
			foreach (TickPhaseClock.Phase phase in Enum.GetValues(typeof(TickPhaseClock.Phase)))
			{
				StringAssert.Contains($"catch (Exception ex) {{ ReportPhaseException(TickPhaseClock.Phase.{phase}, ex); }}", timeManager,
					$"{phase} is guarded");
			}
			StringAssert.Contains("PHASE_EXCEPTION_LOG_INTERVAL", timeManager, "logging is rate limited, the count kept");
		}
	}
}
