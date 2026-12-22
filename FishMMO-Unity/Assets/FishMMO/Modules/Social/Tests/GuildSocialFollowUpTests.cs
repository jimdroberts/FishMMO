using System;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.Server.Implementation.World.SceneServer;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Guild follow-ups to the hot-path fix pass: join triggers only on a real join (O15), the
	/// pump's existence reads (O19), and the rank-ladder publish grouped by rank (O20).
	/// </summary>
	[TestFixture]
	public class GuildSocialFollowUpTests
	{
		private const string GuildSystemPath = "Assets/FishMMO/Modules/Social/Server/GuildSystem.cs";
		private const string GuildAuthorityPath = "Assets/FishMMO/Modules/Social/Server/GuildSystem.Authority.cs";
		private const string GuildControllerPath = "Assets/FishMMO/Modules/Social/Runtime/GuildController.cs";

		// ── O15: join triggers ────────────────────────────────────────────────

		[Test]
		public void AJoinNoticeIsAJoinOnlyForAGuildNotAlreadyHeld()
		{
			LogAssert.IsTrue(GuildController.IsNewMembership(0, 7), "guildless, told of guild 7: a join");
			LogAssert.IsTrue(GuildController.IsNewMembership(3, 7), "in guild 3, told of guild 7: a join");
			LogAssert.IsFalse(GuildController.IsNewMembership(7, 7), "already in guild 7: not a join");
			LogAssert.IsFalse(GuildController.IsNewMembership(0, 0), "no guild announced: not a join");
			LogAssert.IsFalse(GuildController.IsNewMembership(7, 0), "no guild announced: not a join");
		}

		[Test]
		public void ARosterNeverFiresTheJoinTriggers()
		{
			string code = SourceScanPins.ReadCode(GuildControllerPath);
			Func<string, string> check = c =>
			{
				string identity = SourceScanPins.Body(c, "private void ReadIdentity(GuildControllerComponent component, bool isChange)");
				string roster = SourceScanPins.Body(c, "private void ReadMembers(GuildControllerComponent component, bool isChange)");
				if (identity == null || roster == null)
				{
					return "the guild identity or roster read is missing";
				}
				if (roster.Contains("onGuildJoinTriggers"))
				{
					return "a roster's rows fire the join triggers";
				}
				if (!identity.Contains("isChange && IsNewMembership(previousID, value)"))
				{
					return "the join is no longer decided from a change and the guild held BEFORE the ID is overwritten";
				}
				return SourceScanPins.InOrder(identity, "long previousID = readGuildID;", "readGuildID = value;", "IsNewMembership(previousID, value)", "onGuildJoinTriggers");
			};
			SourceScanPins.HoldsAndFires("O15 roster", code, check,
				SourceScanPins.Replace("if (isChange && IsNewMembership(previousID, value))", "if (IsNewMembership(previousID, value))"),
				"every spawn's guild firing the join triggers");
		}

		// ── O19: existence reads ──────────────────────────────────────────────

		[Test]
		public void VanishedGuildsAreThoseAskedAboutAndNotFound()
		{
			var vanished = GuildSystem.VanishedGuilds(new long[] { 1, 2, 3, 0, -4 }, new long[] { 2 });
			LogAssert.AreEqual(2, vanished.Count, "1 and 3; a non-ID is never reported gone");
			LogAssert.IsTrue(vanished.Contains(1) && vanished.Contains(3));
			LogAssert.AreEqual(0, GuildSystem.VanishedGuilds(new long[] { 5 }, new long[] { 5 }).Count, "all present: none gone");
			LogAssert.AreEqual(0, GuildSystem.VanishedGuilds(null, new long[] { 5 }).Count, "nothing asked: none gone");
			LogAssert.AreEqual(1, GuildSystem.VanishedGuilds(new long[] { 5 }, null).Count, "nothing found: everything asked is gone");
		}

		[Test]
		public void ThePumpNoLongerAsksAfterEveryTrackedGuild()
		{
			string code = SourceScanPins.ReadCode(GuildSystemPath);
			Func<string, string> check = c =>
			{
				string pump = SourceScanPins.Body(c, "private async Task FetchAndProcessGuildUpdatesAsync(");
				if (pump == null)
				{
					return "the pump is missing";
				}
				if (pump.Contains("FetchExistingIdsAsync(guildIds)"))
				{
					return "the pump reads existence for every tracked guild on every pass";
				}
				if (!pump.Contains("FetchVanishedGuildsAsync(emptyRosters)"))
				{
					return "the pump no longer checks the guilds whose roster came back empty";
				}
				string loop = pump.Substring(pump.IndexOf("FetchVanishedGuildsAsync(emptyRosters)", StringComparison.Ordinal));
				return SourceScanPins.InOrder(loop, "vanishedGuilds.Contains(guildID)", "FetchOrSeedLadderAsync(");
			};
			SourceScanPins.HoldsAndFires("O19 pump", code, check,
				SourceScanPins.InsertBefore("if (fetchResult.Data.Updates == null || fetchResult.Data.Updates.Count < 1)",
					"_ = TryGetDbService(out IGuildService every) ? every.FetchExistingIdsAsync(guildIds) : null;\n"),
				"an existence read for every tracked guild per pass");
		}

		[Test]
		public void ADisbandElsewhereIsFoundByTheSlowSweep()
		{
			string code = SourceScanPins.ReadCode(GuildSystemPath);
			Func<string, string> check = c =>
			{
				string init = SourceScanPins.Body(c, "public override ServerComponentInitializationStatus InitializeOnce(");
				string deinit = SourceScanPins.Body(c, "public override void OnDeinitialize(");
				string sweep = SourceScanPins.Body(c, "private async Task SweepVanishedGuildsAsync(");
				if (init == null || deinit == null || sweep == null)
				{
					return "the sweep or the lifecycle is missing";
				}
				if (!init.Contains("RegisterPeriodicCallback(guildExistenceSweepSeconds, OnPeriodicGuildExistenceSweep)"))
				{
					return "the sweep is not registered";
				}
				if (!deinit.Contains("UnregisterPeriodicCallback(OnPeriodicGuildExistenceSweep)"))
				{
					return "the sweep is not unregistered";
				}
				string order = SourceScanPins.InOrder(sweep, "FetchExistingIdsAsync(guildIds)", "if (!existing.IsSuccess", "guildExistenceSweepFaults.ReportSuccess()", "VanishedGuilds(", "ClearLocalGuildMembers(");
				if (order != null)
				{
					return order;
				}
				return sweep.Contains("guildExistenceSweepInFlight, 0)") ? null : "the sweep's in-flight flag is never released";
			};
			SourceScanPins.HoldsAndFires("O19 sweep", code, check,
				SourceScanPins.Replace("periodicSystem.RegisterPeriodicCallback(guildExistenceSweepSeconds, OnPeriodicGuildExistenceSweep);", string.Empty),
				"no sweep, so a guild disbanded on another server is never noticed");
		}
	}
}
