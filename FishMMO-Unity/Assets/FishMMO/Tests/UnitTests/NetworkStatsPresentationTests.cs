using System;
using System.Globalization;
using System.Threading;
using FishMMO.Client;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The rules between Nucleus's traffic counters and the network statistics overlay's text:
	/// units, rounding, what "unknown" looks like, which badge a row wears, what its tooltip
	/// says, and how the sampler smooths and remembers.
	/// </summary>
	/// <remarks>
	/// Every case is a fabricated snapshot with hand-computed expectations, so nothing here needs
	/// a connection or a panel. The mounted panel is covered by <see cref="NetworkStatsPanelTests"/>.
	/// </remarks>
	[TestFixture]
	public class NetworkStatsPresentationTests
	{
		private const string Dash = NetworkStatsPresentation.Unknown;

		// ── Snapshot builders ────────────────────────────────────────────────────────────────

		/// <summary>A snapshot of a connected client: byte totals and a measured link.</summary>
		internal static NetworkStatsSnapshot Connected(double time, long appRecv, long appSent)
		{
			return new NetworkStatsSnapshot
			{
				TimestampSeconds = time,
				AppRecvBytes = appRecv,
				AppSentBytes = appSent,
				HasLink = true,
				RoundTripTimeMilliseconds = 38,
				RoundTripTimeDeviationMilliseconds = 4,
				PacketLossPercentage = 0.2f,
			};
		}

		/// <summary>A snapshot of a client with no measured server connection.</summary>
		internal static NetworkStatsSnapshot NotConnected(double time, long appRecv = 0, long appSent = 0)
		{
			return new NetworkStatsSnapshot
			{
				TimestampSeconds = time,
				AppRecvBytes = appRecv,
				AppSentBytes = appSent,
			};
		}

		private static NetworkStatsReadout ReadoutOf(params NetworkStatsSnapshot[] snapshots)
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			foreach (NetworkStatsSnapshot s in snapshots)
			{
				sampler.Add(in s);
			}
			return sampler.Readout();
		}

		/// <summary>Two connected snapshots a second apart, with round per-second deltas.</summary>
		private static NetworkStatsReadout Steady()
		{
			return ReadoutOf(
				Connected(100.0, 1_000_000, 200_000),
				Connected(101.0, 1_040_000, 208_000));
		}

		// ── Units and rounding ───────────────────────────────────────────────────────────────

		[Test]
		public void ByteRates_UseDecimalUnits_WithThreeSignificantFigures()
		{
			LogAssert.AreEqual("0 B/s", NetworkStatsPresentation.ByteRate(0), "a measured zero is still a zero");
			LogAssert.AreEqual("999 B/s", NetworkStatsPresentation.ByteRate(999.4));
			LogAssert.AreEqual("1.00 kB/s", NetworkStatsPresentation.ByteRate(999.6), "the unit steps up before rounding would print 1000");
			LogAssert.AreEqual("43.1 kB/s", NetworkStatsPresentation.ByteRate(43_100));
			LogAssert.AreEqual("123 kB/s", NetworkStatsPresentation.ByteRate(123_456));
			LogAssert.AreEqual("1.25 MB/s", NetworkStatsPresentation.ByteRate(1_250_000));
			LogAssert.AreEqual("1.02 kB", NetworkStatsPresentation.Bytes(1024), "a kilobyte is a thousand bytes here, not 1024");
			LogAssert.AreEqual("12.4 MB", NetworkStatsPresentation.Bytes(12_400_000));
			LogAssert.AreEqual("0 B", NetworkStatsPresentation.Bytes(0));
		}

		[Test]
		public void BitRates_AreExactlyEightTimesTheByteRate()
		{
			/* Decimal on both sides is what makes this exact: 1 MB/s is 8 Mbps, the way an
			 * internet plan counts. Binary kilobytes would put the two five per cent apart. */
			LogAssert.AreEqual("8.00 Mbps", NetworkStatsPresentation.BitRate(1_000_000));
			LogAssert.AreEqual("345 kbps", NetworkStatsPresentation.BitRate(43_100));
			LogAssert.AreEqual("1.00 Mbps", NetworkStatsPresentation.BitRate(125_000));
			LogAssert.AreEqual("800 bps", NetworkStatsPresentation.BitRate(100));
		}

		[Test]
		public void UnknownValues_ReadAsADash_NeverAsZero()
		{
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.ByteRate(double.NaN), "NaN rate");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.ByteRate(-1), "negative rate");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.ByteRate(double.PositiveInfinity), "infinite rate");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.BitRate(double.NaN), "NaN bit rate");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.Bytes(-1), "a negative total");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.Milliseconds(double.NaN), "round trip");
			LogAssert.AreEqual(Dash, NetworkStatsPresentation.Percent(double.NaN), "loss");
		}

		[Test]
		public void TheOtherFigures_ReadTheWayAPersonWouldSayThem()
		{
			LogAssert.AreEqual("38 ms", NetworkStatsPresentation.Milliseconds(38.4));
			LogAssert.AreEqual("4.3 ms", NetworkStatsPresentation.Milliseconds(4.26));
			LogAssert.AreEqual("0.22%", NetworkStatsPresentation.Percent(0.0022));
			LogAssert.AreEqual("1.5%", NetworkStatsPresentation.Percent(0.015));
			LogAssert.AreEqual("12%", NetworkStatsPresentation.Percent(0.12));
		}

		[Test]
		public void Formatting_IgnoresTheMachinesLocale()
		{
			CultureInfo previous = Thread.CurrentThread.CurrentCulture;
			try
			{
				Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
				LogAssert.AreEqual("43.1 kB/s", NetworkStatsPresentation.ByteRate(43_100), "a comma-decimal machine still reads a point");
				LogAssert.AreEqual("1.5%", NetworkStatsPresentation.Percent(0.015));
			}
			finally
			{
				Thread.CurrentThread.CurrentCulture = previous;
			}
		}

		// ── Badges and figures ───────────────────────────────────────────────────────────────

		[Test]
		public void EveryBadgeState_HasItsOwnWordAndClass()
		{
			var words = new System.Collections.Generic.HashSet<string>();
			var classes = new System.Collections.Generic.HashSet<string>();
			foreach ((bool known, bool pending, bool estimated) in new[] { (true, false, false), (true, false, true), (false, false, false), (false, true, false) })
			{
				words.Add(NetworkStatsPresentation.BadgeText(known, pending, estimated));
				string badgeClass = NetworkStatsPresentation.BadgeClass(known, pending, estimated);
				classes.Add(badgeClass);
				LogAssert.IsTrue(Array.IndexOf(NetworkStatsPresentation.BadgeClasses, badgeClass) >= 0,
					$"{badgeClass} must be one the refresh clears");
			}
			LogAssert.AreEqual(4, words.Count, "no two states may read the same");
			LogAssert.AreEqual(4, classes.Count, "no two states may look the same");
			LogAssert.AreEqual(NetworkStatsPresentation.BadgeClasses.Length, classes.Count, "and the refresh clears exactly those");
			LogAssert.AreEqual("MEASURED", NetworkStatsPresentation.BadgeText(true));
			LogAssert.AreEqual("ESTIMATE", NetworkStatsPresentation.BadgeText(true, estimated: true));
			LogAssert.AreEqual("N/A", NetworkStatsPresentation.BadgeText(false));
		}

		[Test]
		public void BeforeTheFirstSample_EveryRowIsPending_AndShowsNoNumber()
		{
			NetworkStatsReadout empty = NetworkStatsReadout.Empty;
			foreach (NetworkStatsRow row in Enum.GetValues(typeof(NetworkStatsRow)))
			{
				NetworkStatsFigures f = NetworkStatsPresentation.Describe(row, in empty);
				LogAssert.IsTrue(f.Pending, $"{row} is pending");
				LogAssert.AreEqual(Dash, f.Down, $"{row} down");
				LogAssert.AreEqual(Dash, f.Up, $"{row} up");
			}
		}

		[Test]
		public void OneSample_GivesTotals_ButNoRates()
		{
			NetworkStatsReadout one = ReadoutOf(Connected(100.0, 1_000_000, 200_000));
			NetworkStatsFigures app = NetworkStatsPresentation.Describe(NetworkStatsRow.App, in one);
			LogAssert.IsFalse(one.HasRates, "one snapshot is no interval");
			LogAssert.AreEqual(Dash, app.Down, "no rate yet");
			LogAssert.AreEqual("1.00 MB", app.DownTotal, "but the total since launch is known");
			LogAssert.AreEqual("200 kB", app.UpTotal);
		}

		[Test]
		public void ASteadyClient_ShowsTheGameDataRates_AndItsLink()
		{
			NetworkStatsReadout r = Steady();
			LogAssert.IsTrue(r.HasRates, "two snapshots a second apart are an interval");

			NetworkStatsFigures app = NetworkStatsPresentation.Describe(NetworkStatsRow.App, in r);
			LogAssert.IsTrue(app.Known, "app");
			LogAssert.AreEqual("40.0 kB/s", app.Down);
			LogAssert.AreEqual("8.00 kB/s", app.Up);
			LogAssert.AreEqual("1.04 MB", app.DownTotal);
			LogAssert.AreEqual("208 kB", app.UpTotal);

			NetworkStatsFigures link = NetworkStatsPresentation.Describe(NetworkStatsRow.Link, in r);
			LogAssert.IsTrue(link.Known, "link");
			LogAssert.AreEqual("38 ms", link.Down, "round trip");
			LogAssert.AreEqual("0.20%", link.Up, "loss is a percentage already");
			LogAssert.AreEqual("4.0 ms", link.DownTotal, "jitter: how far single round trips stray, known while the link is up");
			LogAssert.AreEqual(Dash, link.UpTotal, "the largest packet is a dash only while it is unknown");

			NetworkStatsPresentation.Headline(in r, out string down, out string up);
			LogAssert.AreEqual("320 kbps", down, "the headline is the game data rate in bits");
			LogAssert.AreEqual("64.0 kbps", up);
		}

		[Test]
		public void AClientThatHasNotConnected_ShowsAZeroRate_AndAnUnknownLink()
		{
			NetworkStatsReadout r = ReadoutOf(NotConnected(10.0), NotConnected(11.0));

			NetworkStatsFigures app = NetworkStatsPresentation.Describe(NetworkStatsRow.App, in r);
			LogAssert.AreEqual("0 B/s", app.Down, "the game data is counted, and it really is zero");
			LogAssert.IsTrue(app.Known);

			NetworkStatsFigures link = NetworkStatsPresentation.Describe(NetworkStatsRow.Link, in r);
			LogAssert.IsFalse(link.Known, "no link");
			LogAssert.IsFalse(link.Pending, "known to be unknown, not waiting");
			LogAssert.AreEqual(Dash, link.Down, "round trip reads unknown");
			LogAssert.AreEqual(Dash, link.Up, "loss reads unknown");
			LogAssert.AreEqual(Dash, link.DownTotal, "jitter reads unknown");
			LogAssert.AreEqual(Dash, link.UpTotal, "and so does the largest packet");
		}

		[Test]
		public void TheLinkRow_GivesTheLargestPacket_OnceTheTransportSaysIt()
		{
			NetworkStatsSnapshot up = Connected(100.0, 1_000, 500);
			up.TransmissionUnitBytes = 1_200;
			NetworkStatsFigures link = NetworkStatsPresentation.Describe(NetworkStatsRow.Link, ReadoutOf(up));
			LogAssert.AreEqual("4.0 ms", link.DownTotal, "jitter");
			LogAssert.AreEqual("1.20 kB", link.UpTotal, "the largest packet, in the table's byte units");

			NetworkStatsSnapshot down = NotConnected(100.0);
			down.TransmissionUnitBytes = 1_200;
			link = NetworkStatsPresentation.Describe(NetworkStatsRow.Link, ReadoutOf(down));
			LogAssert.IsFalse(link.Known, "no link");
			LogAssert.AreEqual(Dash, link.DownTotal, "no jitter without a link");
			LogAssert.AreEqual("1.20 kB", link.UpTotal, "but the transport's setting is known regardless");
		}

		[Test]
		public void TheLinkRow_IsTheLastRow_AfterThePacketRows()
		{
			NetworkStatsRow[] rows = (NetworkStatsRow[])Enum.GetValues(typeof(NetworkStatsRow));
			LogAssert.AreEqual(6, rows.Length, "app, transport, wire, packets, saved and link");
			LogAssert.AreEqual((byte)5, (byte)NetworkStatsRow.Link, "the link row is last");
			LogAssert.AreEqual((byte)0, (byte)NetworkStatsRow.App, "the game data row is first");
		}

		/// <summary>A connected client whose packets pass through the packet transform, which counts and compresses them.</summary>
		private static NetworkStatsSnapshot WithPackets(double time, long packets, long gameBytes, long transportBytes)
		{
			NetworkStatsSnapshot s = Connected(time, gameBytes, gameBytes / 4);
			s.HasPackets = true;
			s.Compressing = true;
			s.DatagramOverheadBytes = 22;
			s.RecvPackets = packets;
			s.SentPackets = packets / 2;
			s.RecvGameBytes = gameBytes;
			s.SentGameBytes = gameBytes / 4;
			s.RecvTransportBytes = transportBytes;
			s.SentTransportBytes = transportBytes / 4;
			return s;
		}

		[Test]
		public void RowsWithoutPacketFigures_ReadNotAvailable()
		{
			/* A client whose packets do not pass through the packet transform has nothing counting them: the
			 * transport, wire, packet and saved rows say so rather than showing zeros. */
			NetworkStatsReadout r = Steady();
			foreach (NetworkStatsRow row in new[] { NetworkStatsRow.Transport, NetworkStatsRow.Wire, NetworkStatsRow.Packets, NetworkStatsRow.Compression })
			{
				NetworkStatsFigures f = NetworkStatsPresentation.Describe(row, in r);
				LogAssert.IsFalse(f.Known, $"{row} has no figures");
				LogAssert.IsFalse(f.Pending, $"{row} is known to have none, not waiting");
				LogAssert.AreEqual("N/A", NetworkStatsPresentation.BadgeText(f.Known, f.Pending, f.Estimated), $"{row} badge");
				LogAssert.AreEqual("netstats-badge--unavailable", NetworkStatsPresentation.BadgeClass(f.Known, f.Pending, f.Estimated), $"{row} badge class");
				LogAssert.AreEqual(Dash, f.Down, $"{row} down");
				LogAssert.AreEqual(Dash, f.Up, $"{row} up");
				LogAssert.AreEqual(Dash, f.DownTotal, $"{row} down total");
				LogAssert.AreEqual(Dash, f.UpTotal, $"{row} up total");
			}
			LogAssert.AreEqual("QUIC", NetworkStatsPresentation.BackendCaption(in r), "and the caption does not claim compression");
		}

		[Test]
		public void ACountedCompressedClient_FillsThePacketRows_AndTheWireIsAnEstimate()
		{
			NetworkStatsReadout r = ReadoutOf(
				WithPackets(100.0, 1_000, 1_000_000, 900_000),
				WithPackets(101.0, 1_020, 1_040_000, 936_000));
			LogAssert.IsTrue(r.HasPacketRates, "two counted snapshots a second apart");

			NetworkStatsFigures transport = NetworkStatsPresentation.Describe(NetworkStatsRow.Transport, in r);
			LogAssert.IsTrue(transport.Known && !transport.Estimated, "the transport bytes are counted");
			LogAssert.AreEqual("36.0 kB/s", transport.Down);
			LogAssert.AreEqual("936 kB", transport.DownTotal);

			NetworkStatsFigures wire = NetworkStatsPresentation.Describe(NetworkStatsRow.Wire, in r);
			LogAssert.IsTrue(wire.Known && wire.Estimated, "the wire is an estimate");
			LogAssert.AreEqual("ESTIMATE", NetworkStatsPresentation.BadgeText(wire.Known, wire.Pending, wire.Estimated));
			LogAssert.AreEqual("netstats-badge--estimated", NetworkStatsPresentation.BadgeClass(wire.Known, wire.Pending, wire.Estimated));
			// 36,000 B + 20 packets x (22 B QUIC + 28 B IPv4/UDP) = 37,000 B/s.
			LogAssert.AreEqual("37.0 kB/s", wire.Down, "the transport's bytes plus each datagram's headers");

			NetworkStatsFigures packets = NetworkStatsPresentation.Describe(NetworkStatsRow.Packets, in r);
			LogAssert.AreEqual("20.0/s", packets.Down);
			LogAssert.AreEqual("1.02k", packets.DownTotal);

			NetworkStatsFigures saved = NetworkStatsPresentation.Describe(NetworkStatsRow.Compression, in r);
			LogAssert.IsTrue(saved.Known, "compressing");
			LogAssert.AreEqual("10%", saved.Down, "(40,000 - 36,000) / 40,000 this second");
			LogAssert.AreEqual("10%", saved.DownTotal, "and since launch");
			LogAssert.AreEqual("QUIC · COMPRESSED", NetworkStatsPresentation.BackendCaption(in r));
		}

		// ── Tooltips ─────────────────────────────────────────────────────────────────────────

		private static TooltipContent Tooltip(NetworkStatsRow row, in NetworkStatsReadout readout)
		{
			TooltipContent content = new TooltipContent();
			NetworkStatsPresentation.BuildTooltip(content, row, in readout);
			return content;
		}

		private static string Text(TooltipContent content) => content.ToRichText();

		[Test]
		public void EveryRow_ExplainsItself_InEveryState()
		{
			NetworkStatsReadout[] states =
			{
				NetworkStatsReadout.Empty,
				Steady(),
				ReadoutOf(NotConnected(10.0), NotConnected(11.0)),
			};
			foreach (NetworkStatsReadout state in states)
			{
				foreach (NetworkStatsRow row in Enum.GetValues(typeof(NetworkStatsRow)))
				{
					TooltipContent content = Tooltip(row, in state);
					LogAssert.AreEqual(NetworkStatsPresentation.RowTitle(row), content.Title, $"{row} is titled");
					LogAssert.IsTrue(content.Rows.Count >= 3, $"{row} says more than its own name");
				}
			}
		}

		[Test]
		public void TheGameDataTooltip_GivesBytesAndBits_AndSaysItIsNotTheWire()
		{
			NetworkStatsReadout r = Steady();
			string text = Text(Tooltip(NetworkStatsRow.App, in r));
			LogAssert.IsTrue(text.Contains("40.0 kB/s") && text.Contains("320 kbps"), "the rate is given in bytes and in bits");
			LogAssert.IsTrue(text.Contains("beneath the transport, which are not counted here"), "the bytes beneath the transport are admitted");
		}

		[Test]
		public void TheLinkTooltip_SaysWhyItHasNoFigures()
		{
			string connected = Text(Tooltip(NetworkStatsRow.Link, Steady()));
			string notConnected = Text(Tooltip(NetworkStatsRow.Link, ReadoutOf(NotConnected(10.0), NotConnected(11.0))));
			LogAssert.IsTrue(connected.Contains("38 ms"), "a measured link gives its round trip");
			LogAssert.IsTrue(notConnected.Contains("not connected"), "an unknown link says why");
		}

		// ── Graph ────────────────────────────────────────────────────────────────────────────

		[Test]
		public void TheGraphScale_IsARoundNumber_AboveThePeak_WithAFloor()
		{
			LogAssert.AreEqual(50_000.0, NetworkStatsPresentation.GraphScale(43_700), "5 x 10^4");
			LogAssert.AreEqual(200_000.0, NetworkStatsPresentation.GraphScale(120_000), "2 x 10^5");
			LogAssert.AreEqual(1_000.0, NetworkStatsPresentation.GraphScale(1_000), "an exact step is its own scale");
			LogAssert.AreEqual(2_000.0, NetworkStatsPresentation.GraphScale(1_001), "just above steps up");
			LogAssert.AreEqual(1_000.0, NetworkStatsPresentation.GraphScale(300), "idle acknowledgements do not fill the graph");
			LogAssert.AreEqual(1_000.0, NetworkStatsPresentation.GraphScale(double.NaN), "an unknown peak uses the floor");
		}

		[Test]
		public void AnUnknownGraphPoint_IsAGap_NotTheBottomOfTheGraph()
		{
			LogAssert.IsTrue(float.IsNaN(NetworkStatsPresentation.GraphY(double.NaN, 1000, 26f)), "NaN is a gap");
			LogAssert.IsTrue(float.IsNaN(NetworkStatsPresentation.GraphY(-1, 1000, 26f)), "-1 is a gap");
			LogAssert.AreEqual(26f, NetworkStatsPresentation.GraphY(0, 1000, 26f), "a measured zero sits on the floor");
			LogAssert.AreEqual(0f, NetworkStatsPresentation.GraphY(1000, 1000, 26f), "the scale is the top");
			LogAssert.AreEqual(13f, NetworkStatsPresentation.GraphY(500, 1000, 26f), "halfway");
			LogAssert.AreEqual(0f, NetworkStatsPresentation.GraphY(5000, 1000, 26f), "above the scale is clamped to the top");
		}

		// ── Sampler ──────────────────────────────────────────────────────────────────────────

		[Test]
		public void TheSmoothedRate_SpansTheOldestSnapshotInsideFiveSeconds()
		{
			/* One kilobyte a second, then a 5 kB spike in the sixth second. The one-second rate at
			 * the end is 1 kB/s; the five-second window from t=2 to t=7 carries the spike:
			 * (12,000 - 2,000) / 5 = 2,000. */
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			long[] app = { 0, 1000, 2000, 3000, 4000, 5000, 11000, 12000 };
			for (int t = 0; t < app.Length; ++t)
			{
				NetworkStatsSnapshot s = Connected(t, app[t], 0);
				sampler.Add(in s);
			}

			LogAssert.AreEqual(NetworkStatsSampler.SnapshotCapacity, sampler.Count, "the window holds six snapshots");
			LogAssert.IsTrue(sampler.TryGetSmoothedRates(out double seconds, out double recv, out double _), "rates exist");
			LogAssert.IsTrue(Math.Abs(seconds - 5.0) < 1e-9, $"a five-second window, got {seconds}");
			LogAssert.IsTrue(Math.Abs(recv - 2000.0) < 1e-9, $"expected 2000 B/s, got {recv}");
		}

		[Test]
		public void AFrameHitchLongerThanTheWindow_StillGivesARate()
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			NetworkStatsSnapshot a = Connected(100.0, 0, 0);
			NetworkStatsSnapshot b = Connected(108.0, 8000, 0);
			sampler.Add(in a);
			sampler.Add(in b);
			LogAssert.IsTrue(sampler.TryGetSmoothedRates(out double _, out double recv, out double _), "the previous snapshot is used");
			LogAssert.IsTrue(Math.Abs(recv - 1000.0) < 1e-9, "over the eight seconds it spans");
		}

		[Test]
		public void SnapshotsThatCannotBelongToOneManager_RestartTheWindow_AndLeaveAGap()
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			NetworkStatsSnapshot a = Connected(1.0, 5000, 0);
			NetworkStatsSnapshot b = Connected(2.0, 6000, 0);
			NetworkStatsSnapshot c = Connected(3.0, 100, 0); // a new network manager counts from zero
			sampler.Add(in a);
			sampler.Add(in b);
			sampler.Add(in c);

			LogAssert.AreEqual(1, sampler.Count, "restarted");
			LogAssert.IsFalse(sampler.Readout().HasRates, "one snapshot is no interval");
			LogAssert.AreEqual(2, sampler.HistoryCount, "one point per second after the first");
			sampler.GetHistory(1, out double down, out double _);
			LogAssert.IsTrue(double.IsNaN(down), "the impossible second is a gap in the graph, not a dip");
			sampler.GetHistory(0, out double first, out double _);
			LogAssert.IsFalse(double.IsNaN(first), "the good second before it is kept");

			NetworkStatsSnapshot d = Connected(4.0, 600, 0);
			sampler.Add(in d);
			LogAssert.IsTrue(sampler.Readout().HasRates, "a second later the rates are back");
		}

		[Test]
		public void TheGraph_RemembersAMinute_OldestFirst()
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			for (int t = 0; t <= 75; ++t)
			{
				// Down per second = t (the total grows by t each second).
				long total = t * (t + 1) / 2;
				NetworkStatsSnapshot s = Connected(t, total, 0);
				sampler.Add(in s);
			}

			LogAssert.AreEqual(NetworkStatsSampler.HistoryCapacity, sampler.HistoryCount, "a minute of points");
			sampler.GetHistory(0, out double oldest, out double _);
			sampler.GetHistory(NetworkStatsSampler.HistoryCapacity - 1, out double newest, out double _);
			LogAssert.AreEqual(16.0, oldest, "points 1..15 have rolled off");
			LogAssert.AreEqual(75.0, newest, "the newest second is last");
			LogAssert.AreEqual(75.0, sampler.HistoryPeak(), "the peak is the largest point held");
		}

		[Test]
		public void TheGraphPeak_IgnoresUnknownSeconds()
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			// No time passes between them: no second can be measured.
			NetworkStatsSnapshot a = NotConnected(1.0), b = NotConnected(1.0), c = NotConnected(1.0);
			sampler.Add(in a);
			sampler.Add(in b);
			sampler.Add(in c);
			LogAssert.AreEqual(2, sampler.HistoryCount, "two points remembered");
			LogAssert.IsTrue(double.IsNaN(sampler.HistoryPeak()), "no known point means no peak, not a peak of zero");
		}

		[Test]
		public void Clear_ForgetsEverything()
		{
			NetworkStatsSampler sampler = new NetworkStatsSampler();
			NetworkStatsSnapshot a = Connected(1.0, 0, 0), b = Connected(2.0, 10, 0);
			sampler.Add(in a);
			sampler.Add(in b);
			sampler.Clear();
			LogAssert.AreEqual(0, sampler.Count, "window cleared");
			LogAssert.AreEqual(0, sampler.HistoryCount, "graph cleared");
			LogAssert.IsFalse(sampler.Readout().HasSnapshot, "nothing to show");
		}

		[Test]
		public void ACaptureWithoutANetworkManager_IsStillASnapshot()
		{
			NetworkStatsSnapshot s = NetworkStatsSnapshot.Capture(null, 12.5);
			LogAssert.AreEqual(12.5, s.TimestampSeconds);
			LogAssert.AreEqual(0L, s.AppSentBytes);
			LogAssert.AreEqual(0L, s.AppRecvBytes);
			LogAssert.IsFalse(s.HasLink, "no manager, no link");
		}
	}
}
