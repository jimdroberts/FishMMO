using System;
using System.Linq;
using FishMMO.Database.Data;
using FishMMO.Server.Core;
using FishMMO.Server.Implementation;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The rules a server's bandwidth sampler files its transport counters by: which minute a
	/// byte lands in, how a minute's running total is rewritten, what a restart does, and the
	/// bucket arithmetic the database side shares.
	/// </summary>
	/// <remarks>
	/// The ledger is pure, so every rule here runs without a network manager or a database. The
	/// SQL that stores and rolls the rows up was validated against a throwaway PostgreSQL; the
	/// pins in <see cref="ServerBandwidthPinsTests"/> keep its shape.
	/// </remarks>
	[TestFixture]
	public class ServerBandwidthLedgerTests
	{
		private static readonly DateTime Noon = new DateTime(2026, 9, 26, 12, 0, 0, DateTimeKind.Utc);

		private static DateTime At(int minute, int second) => Noon.AddMinutes(minute).AddSeconds(second);

		/// <summary>The transport totals at <paramref name="seconds"/>: bytes sent, half as many received.</summary>
		private static ServerBandwidthSnapshot Snap(double seconds, long sent, int sessionsActive = 0, long sessionsOpened = 0)
		{
			return new ServerBandwidthSnapshot
			{
				TimestampSeconds = seconds,
				AppSentBytes = sent,
				AppRecvBytes = sent / 2,
				SessionsActive = sessionsActive,
				SessionsOpened = sessionsOpened,
			};
		}

		// ── Shared constants and bucket arithmetic ─────────────────────────

		[Test]
		public void TheStoredTierNumbers_AreTheServerTypes()
		{
			LogAssert.AreEqual((int)ServerType.Login, ServerBandwidthKind.Login, "login");
			LogAssert.AreEqual((int)ServerType.World, ServerBandwidthKind.World, "world");
			LogAssert.AreEqual((int)ServerType.Scene, ServerBandwidthKind.Scene, "scene");
			LogAssert.AreEqual(ServerBandwidthKind.Login, ServerBandwidthRecorder.KindOf(ServerType.Login), "the recorder maps login");
			LogAssert.AreEqual(ServerBandwidthKind.Scene, ServerBandwidthRecorder.KindOf(ServerType.Scene), "the recorder maps scene");
			LogAssert.AreEqual(0, ServerBandwidthRecorder.KindOf(ServerType.Invalid), "an invalid type records nothing");
		}

		[Test]
		public void TheWireEstimate_UsesTheTransportsHeaderSize()
		{
			LogAssert.AreEqual(28, ServerBandwidthMath.IpV4UdpHeaderBytes, "IPv4 20 + UDP 8 header bytes per datagram");
			LogAssert.AreEqual(1000L + (10L * 28L), ServerBandwidthMath.EstimateWireBytes(1000, 10), "payload + 28 per datagram");
		}

		[Test]
		public void BucketArithmetic_TruncatesAndStitchesOnWholeUnits()
		{
			var t = new DateTime(2026, 9, 26, 12, 34, 56, 789, DateTimeKind.Utc);
			LogAssert.AreEqual(new DateTime(2026, 9, 26, 12, 34, 0, DateTimeKind.Utc), ServerBandwidthMath.FloorToMinute(t), "minute");
			LogAssert.AreEqual(new DateTime(2026, 9, 26, 12, 0, 0, DateTimeKind.Utc), ServerBandwidthMath.FloorToHour(t), "hour");
			LogAssert.AreEqual(new DateTime(2026, 9, 26, 9, 0, 0, DateTimeKind.Utc), ServerBandwidthMath.StitchPoint(t), "the stitch is three whole hours back");
			LogAssert.AreEqual(new DateTime(2026, 8, 27, 12, 0, 0, DateTimeKind.Utc), ServerBandwidthMath.MonthWindowStart(t), "30 days, whole hours");
			LogAssert.AreEqual(new DateTime(2026, 9, 12, 12, 0, 0, DateTimeKind.Utc), ServerBandwidthMath.MinuteRetentionCutoff(t), "14 days, whole hours");
			LogAssert.IsTrue(double.IsNaN(ServerBandwidthMath.PerSecond(100, 0)), "an empty interval has no rate, not a rate of zero");
			LogAssert.AreEqual(50.0, ServerBandwidthMath.PerSecond(3000, 60_000), "bytes over the row's own interval");
		}

		[Test]
		public void TheRollupWindow_ReachesPastTheLatestARetriedMinuteCanLand()
		{
			/* A server re-sends a minute for up to MaxPendingMinutes; if the rollup stopped
			 * re-rolling that minute's hour before the row could arrive, the hour would be short. */
			LogAssert.IsTrue(ServerBandwidthMath.RollupWindowHours * 60 > ServerBandwidthMath.MaxPendingMinutes + 60,
				"the rolling window must cover the retry horizon plus the hour it lands in");
			LogAssert.IsTrue(ServerBandwidthMath.RollupWindowHours > ServerBandwidthMath.StitchHours,
				"the page's hour rows must be re-rolled at least as far back as it reads them");
		}

		// ── The ledger ──────────────────────────────────────────────────────

		[Test]
		public void TheFirstSample_CountsFromTheStart()
		{
			/* Recording starts before the transport opens, with zero totals; the first minute,
			 * every client's handshake, must not be lost to it. */
			var ledger = new ServerBandwidthLedger(Snap(100, 0));
			var outcome = ledger.Record(Snap(160, 5000, sessionsActive: 3), At(1, 5));

			LogAssert.AreEqual(ServerBandwidthSampleOutcome.Recorded, outcome, "recorded");
			var row = ledger.Pending().Single();
			LogAssert.AreEqual(At(1, 0), row.BucketStartUtc, "filed under the database minute it was taken in");
			LogAssert.AreEqual(60_000L, row.IntervalMs, "the interval since recording began");
			LogAssert.AreEqual(5000L, row.AppSentBytes, "application bytes sent");
			LogAssert.AreEqual(2500L, row.AppRecvBytes, "application bytes received");
			LogAssert.AreEqual(3L, row.SessionsActive, "the session gauge");
			LogAssert.AreEqual(0L, row.UdpSentBytes, "nothing on Nucleus counts the UDP payload");
			LogAssert.AreEqual(0L, row.UdpSentDatagrams, "or datagrams");
			LogAssert.AreEqual(0L, row.SessionsOpened, "no connection arrived in the snapshot, so none opened");
			LogAssert.AreEqual(0L, row.ConnectionsRefused, "or refusals");
			LogAssert.AreEqual(0L, row.HandshakeFailures, "or handshake failures");
			LogAssert.IsNull(row.Invalid(), "a recorded row is always writable");
		}

		[Test]
		public void SessionsOpened_IsEachMinutesOwnDelta_OfTheRunningTotal()
		{
			/* The snapshot carries the connections that arrived since recording began; each row holds the ones that
			 * arrived in its minute, so the rows add back up to the running total. */
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 2000, sessionsOpened: 4), At(1, 0));
			ledger.Record(Snap(90, 2500, sessionsOpened: 6), At(2, 0));
			ledger.Record(Snap(119, 3000, sessionsOpened: 9), At(2, 59));
			ledger.Record(Snap(180, 3500, sessionsOpened: 9), At(3, 0));

			var rows = ledger.Pending();
			LogAssert.AreEqual(3, rows.Count, "one row per minute");
			LogAssert.AreEqual(4L, rows[0].SessionsOpened, "the first minute counts from the start");
			LogAssert.AreEqual(5L, rows[1].SessionsOpened, "two samples in one minute: its running total, 9 - 4");
			LogAssert.AreEqual(0L, rows[2].SessionsOpened, "a minute nobody arrived in");
			LogAssert.AreEqual(9L, rows.Sum(r => r.SessionsOpened), "every arrival lands in exactly one minute");
		}

		[Test]
		public void SessionsOpened_NeverGoesNegative()
		{
			// A running total that reads lower (a recorder restarted under the same ledger) files no arrivals, not a negative count.
			var ledger = new ServerBandwidthLedger(Snap(0, 0, sessionsOpened: 10));
			ledger.Record(Snap(60, 2000, sessionsOpened: 3), At(1, 0));
			var row = ledger.Pending().Single();
			LogAssert.AreEqual(0L, row.SessionsOpened, "clamped at zero");
			LogAssert.IsNull(row.Invalid(), "and the row is still writable");
		}

		[Test]
		public void ConsecutiveMinutes_EachHoldTheirOwnInterval_AndTheTotalIsConserved()
		{
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 2000), At(1, 0));
			ledger.Record(Snap(120, 2600), At(2, 0));
			ledger.Record(Snap(180, 9000), At(3, 0));

			var rows = ledger.Pending();
			LogAssert.AreEqual(3, rows.Count, "one row per minute");
			LogAssert.AreEqual(2000L, rows[0].AppSentBytes, "first minute");
			LogAssert.AreEqual(600L, rows[1].AppSentBytes, "second minute: its own delta");
			LogAssert.AreEqual(6400L, rows[2].AppSentBytes, "third minute");
			LogAssert.AreEqual(9000L, rows.Sum(r => r.AppSentBytes), "every byte lands in exactly one minute");
			LogAssert.AreEqual(4500L, rows.Sum(r => r.AppRecvBytes), "both ways");
		}

		[Test]
		public void TwoSamplesInOneMinute_RewriteThatMinutesRunningTotal()
		{
			/* A late frame or a clock step can put two samples in one minute. The row is a SET of
			 * the minute's running total, so the second contains the first and nothing is lost or
			 * counted twice. */
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 2000, sessionsActive: 5), At(1, 0));
			ledger.Record(Snap(119, 3000, sessionsActive: 2), At(1, 59));

			var row = ledger.Pending().Single();
			LogAssert.AreEqual(At(1, 0), row.BucketStartUtc, "one minute");
			LogAssert.AreEqual(3000L, row.AppSentBytes, "the running total, not the second delta");
			LogAssert.AreEqual(119_000L, row.IntervalMs, "the interval covers both samples");
			LogAssert.AreEqual(5L, row.SessionsActive, "the higher gauge of the two");
		}

		[Test]
		public void TheDatabaseClockSteppingBack_NeverReopensAClosedMinute()
		{
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 2000), At(5, 0));
			ledger.Record(Snap(120, 2500), At(3, 30));

			var rows = ledger.Pending();
			LogAssert.AreEqual(1, rows.Count, "no row for the earlier minute");
			LogAssert.AreEqual(At(5, 0), rows[0].BucketStartUtc, "filed under the open minute");
			LogAssert.AreEqual(2500L, rows[0].AppSentBytes, "as its running total");
		}

		[Test]
		public void ASampleWithNoTimePassed_IsDeferred_AndTheNextCoversIt()
		{
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			LogAssert.AreEqual(ServerBandwidthSampleOutcome.Deferred, ledger.Record(Snap(0, 300), At(1, 0)),
				"no time has passed: nothing to file");
			LogAssert.AreEqual(0, ledger.PendingCount, "nothing filed");

			LogAssert.AreEqual(ServerBandwidthSampleOutcome.Recorded, ledger.Record(Snap(120, 1400), At(2, 0)), "time has passed now");
			var row = ledger.Pending().Single();
			LogAssert.AreEqual(1400L, row.AppSentBytes, "the deferred interval is carried, not lost");
			LogAssert.AreEqual(120_000L, row.IntervalMs, "over the whole stretch");
		}

		[Test]
		public void CountersGoingBackwards_Rebaseline_AndTheOldMinuteIsNeverRewritten()
		{
			/* Not one network manager (a new one counts from zero). The interval is unknown and
			 * is not written; the minute that holds traffic against the old baseline is closed, so
			 * nothing measured against the new one is SET over it. */
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 20_000), At(1, 0));
			LogAssert.AreEqual(ServerBandwidthSampleOutcome.Rebaselined, ledger.Record(Snap(90, 70), At(1, 30)), "backwards");
			ledger.Record(Snap(100, 270), At(1, 40));

			var rows = ledger.Pending();
			LogAssert.AreEqual(2, rows.Count, "the old minute and a new one");
			LogAssert.AreEqual(20_000L, rows[0].AppSentBytes, "the old minute keeps what was measured against the old baseline");
			LogAssert.AreEqual(At(2, 0), rows[1].BucketStartUtc, "the next traffic takes the next minute");
			LogAssert.AreEqual(200L, rows[1].AppSentBytes, "measured from the new baseline");
		}

		[Test]
		public void ARestartedProcess_CountsFromZeroInItsOwnLedger()
		{
			/* A restart is a new process: new counters from zero, a new ledger, a new instance id
			 * (the recorder's). Both write the same minute without touching each other's row. */
			var before = new ServerBandwidthLedger(Snap(0, 0));
			before.Record(Snap(30, 1_000_000), At(1, 30));
			var after = new ServerBandwidthLedger(Snap(0, 0));
			after.Record(Snap(20, 3_000), At(1, 50));

			LogAssert.AreEqual(1_000_000L, before.Pending().Single().AppSentBytes, "the old process's last minute");
			LogAssert.AreEqual(3_000L, after.Pending().Single().AppSentBytes, "the new process's first minute, never negative");
			LogAssert.AreEqual(before.Pending().Single().BucketStartUtc, after.Pending().Single().BucketStartUtc, "the same minute, kept apart by instance id");
		}

		[Test]
		public void AcknowledgedMinutes_AreForgotten_UnlessTheyGrewSince()
		{
			var ledger = new ServerBandwidthLedger(Snap(0, 0));
			ledger.Record(Snap(60, 200), At(1, 0));
			ledger.Record(Snap(120, 400), At(2, 0));
			var batch = ledger.Pending();
			ledger.Record(Snap(150, 600), At(2, 30));

			ledger.Acknowledge(batch);
			var left = ledger.Pending();
			LogAssert.AreEqual(1, left.Count, "the unchanged minute is forgotten");
			LogAssert.AreEqual(At(2, 0), left[0].BucketStartUtc, "the minute that grew stays");
			LogAssert.AreEqual(400L, left[0].AppSentBytes, "with its newer running total");
		}

		[Test]
		public void AFailedWrite_KeepsTheMinutes_UpToTheBound_ThenDropsTheOldestVisibly()
		{
			var ledger = new ServerBandwidthLedger(Snap(0, 0), maxPending: 3);
			for (int i = 1; i <= 5; i++)
			{
				ledger.Record(Snap(i * 60, i * 100), At(i, 0));
			}
			var held = ledger.Pending();
			LogAssert.AreEqual(3, held.Count, "at most the bound");
			LogAssert.AreEqual(At(3, 0), held[0].BucketStartUtc, "the oldest went first");
			LogAssert.AreEqual(2L, ledger.DroppedMinutes, "and every drop is counted for the log");
		}

		[Test]
		public void ARowTheDatabaseWouldRefuse_IsRefusedBeforeIt()
		{
			var good = new ServerBandwidthSample { BucketStartUtc = Noon, IntervalMs = 60_000 };
			LogAssert.IsNull(FishMMO.Database.Npgsql.Services.ServerBandwidthService.Validate(ServerBandwidthKind.World, "w1", Guid.NewGuid(), new[] { good }), "a good row");
			LogAssert.IsNotNull(FishMMO.Database.Npgsql.Services.ServerBandwidthService.Validate(ServerBandwidthKind.World, "w1", Guid.NewGuid(), new[] { good, good }), "the same minute twice");
			LogAssert.IsNotNull(FishMMO.Database.Npgsql.Services.ServerBandwidthService.Validate(4, "w1", Guid.NewGuid(), new[] { good }), "not a tier");
			LogAssert.IsNotNull(FishMMO.Database.Npgsql.Services.ServerBandwidthService.Validate(ServerBandwidthKind.World, " ", Guid.NewGuid(), new[] { good }), "no name");
			LogAssert.IsNotNull(FishMMO.Database.Npgsql.Services.ServerBandwidthService.Validate(ServerBandwidthKind.World, "w1", Guid.Empty, new[] { good }), "no instance id");
			var unknown = good;
			unknown.UdpSentBytes = -1;
			LogAssert.IsNotNull(unknown.Invalid(), "an unknown (-1) counter is never stored as a number");
			var partial = good;
			partial.BucketStartUtc = Noon.AddSeconds(5);
			LogAssert.IsNotNull(partial.Invalid(), "a bucket that is not a whole minute");
		}
	}
}
