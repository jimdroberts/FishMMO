using System;
using FishMMO.Server.Implementation;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>The wire totals the simulate report prints: read from whatever transport offers them, headers added.</summary>
	public class TransportWireTotalsTests
	{
		private object before;

		[SetUp]
		public void SetUp()
		{
			before = AppDomain.CurrentDomain.GetData(TransportWireTotals.DataName);
			AppDomain.CurrentDomain.SetData(TransportWireTotals.DataName, null);
		}

		[TearDown]
		public void TearDown()
		{
			AppDomain.CurrentDomain.SetData(TransportWireTotals.DataName, before);
		}

		[Test]
		public void ATransportThatOffersNothing_ReadsAsNotCounted()
		{
			LogAssert.IsFalse(TransportWireTotals.TryRead(out _), "no transport left a reader");
			AppDomain.CurrentDomain.SetData(TransportWireTotals.DataName, (Func<ulong[]>)(() => null));
			LogAssert.IsFalse(TransportWireTotals.TryRead(out _), "a socket that is not running has no totals");
		}

		[Test]
		public void TheTotals_AreReadInOrder()
		{
			AppDomain.CurrentDomain.SetData(TransportWireTotals.DataName, (Func<ulong[]>)(() => new ulong[] { 1, 2, 3, 4, 5 }));
			LogAssert.IsTrue(TransportWireTotals.TryRead(out TransportWireTotals totals), "a reader was left");
			LogAssert.AreEqual(1UL, totals.SentPackets, "packets sent");
			LogAssert.AreEqual(2UL, totals.SentDataPackets, "of them with data");
			LogAssert.AreEqual(3UL, totals.SentBytes, "bytes sent");
			LogAssert.AreEqual(4UL, totals.ReceivedPackets, "packets received");
			LogAssert.AreEqual(5UL, totals.ReceivedBytes, "bytes received");
		}

		[Test]
		public void TheLine_IsPerPlayer_WithHeadersOnEveryPacket()
		{
			// Two players over ten seconds, each sent 20 packets of 72 B and sending 10 of 172 B a second.
			var from = new TransportWireTotals(100, 50, 1000, 100, 1000);
			var to = new TransportWireTotals(100 + 400, 50 + 300, 1000 + 400 * 72, 100 + 200, 1000 + 200 * 172);
			string line = TransportWireTotals.Describe(from, to, 10.0, 2);
			StringAssert.Contains("4.00 kB/s in all", line);
			StringAssert.Contains("out 2.00 kB/s, 20.0 packets/s (15.0 with data, 5.0 only acknowledging)", line);
			StringAssert.Contains("in 2.00 kB/s, 10.0 packets/s", line);
		}

		[Test]
		public void TotalsThatStartedAgain_CountAsNothing()
		{
			string line = TransportWireTotals.Describe(new TransportWireTotals(9, 9, 9, 9, 9), new TransportWireTotals(1, 1, 1, 1, 1), 10.0, 1);
			StringAssert.Contains("0.00 kB/s in all", line);
		}
	}
}
