using System;
using System.Collections.Generic;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.RaidOperatorCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm raid</c> lists the raids this server runs, the camps of the caller's scene and the raid log;
	/// <c>/admin raid</c> also starts and stops a raid and sets a camp's strength. Added to the operator sets by the
	/// Settlements module.
	/// </summary>
	/// <remarks>
	/// Towns are named as in <c>/gm town</c> (their name now or as cut; <c>here</c> is the one the caller stands in); camps by
	/// their name as cut. A staff start ignores the camp's strength and whether anyone watches, but still needs a camp that
	/// can raid (or, for a ruin, a settling town) and the claim; it musters in the caller's copy.
	/// </remarks>
	public sealed class RaidOperatorCommands : OperatorCommandProvider
	{
		/// <summary>The sub-command's word.</summary>
		public const string CommandName = "raid";

		/// <summary>The category both sets file it under (it changes the world, not a player).</summary>
		public const string CommandCategory = "World";

		/// <summary>Longest reply line.</summary>
		private const int LineLength = 120;

		/// <summary>Names an ambiguous reply offers.</summary>
		private const int MaxCandidates = 6;

		/// <summary>Rows <c>raid log</c> shows.</summary>
		private const int LogRows = 8;

		private static readonly string[] GameMasterHelp =
		{
			"raid list — the raids this server runs: town, raiders, phase, hold and time left",
			"raid camps — this scene's camps: whom they raid for, their strength, the town they would raid",
			"raid log [town] — this scene's raid log (one town's when named), newest first",
		};

		private static readonly string[] AdministratorHelp =
		{
			GameMasterHelp[0], GameMasterHelp[1], GameMasterHelp[2],
			"raid start <town>[, camp] — a raid now in your copy (a ruin: its resettlement), whatever the strength",
			"raid stop <town> — the raid on it ends, its raiders vanish (cancelled)",
			"raid camp <camp> <0-1000> — sets a camp's strength (1000 raids at the next check when watched)",
		};

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = CommandName, Aliases = new[] { "raids" }, Category = CommandCategory,
					Summary = "Lists this server's raids, this scene's camps, or the raid log. /gm raid help lists the actions.",
					Arguments = "action:Choice=list,camps,log,help?;rest:Text?",
					Run = (character, arguments) => Run(host, character, arguments, administrator: false),
				},
			};
		}

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> AdministratorCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = CommandName, Aliases = new[] { "raids" }, Category = CommandCategory,
					Summary = "Starts or stops a raid on a town, or sets a camp's strength. /admin raid help lists the actions.",
					Arguments = "action:Choice=list,camps,log,start,stop,camp,help?;rest:Text?",
					Destructive = true,
					Run = (character, arguments) => Run(host, character, arguments, administrator: true),
				},
			};
		}

		/// <summary>The actions only <c>/admin raid</c> carries out.</summary>
		public static bool IsAdministratorAction(string action)
		{
			switch ((action ?? string.Empty).ToLowerInvariant())
			{
				case "start":
				case "stop":
				case "camp":
					return true;
				default:
					return false;
			}
		}

		#region Dispatch

		private static void Run(IOperatorCommandHost host, IPlayerCharacter caller, string arguments, bool administrator)
		{
			if (caller == null)
			{
				return;
			}
			string action = OperatorCommandParsing.SplitFirstWord(arguments, out string rest).ToLowerInvariant();
			string command = administrator ? "/admin raid" : "/gm raid";
			if (action.Length == 0 || action == "help")
			{
				host.ReplyLines(caller, administrator ? AdministratorHelp : GameMasterHelp);
				return;
			}
			if (IsAdministratorAction(action) && !administrator)
			{
				host.Reply(caller, $"That is /admin raid {action}.");
				return;
			}
			RaidSystem raids = RaidSystem.Current;
			SettlementSystem settlements = SettlementSystem.Current;
			if (raids == null || settlements == null)
			{
				host.Reply(caller, "Raids are not running on this server.");
				return;
			}
			if (action == "list")
			{
				List(host, caller, raids);
				return;
			}
			if (!settlements.TryGetCallerCopy(caller, out SettlementCopy copy, out string error))
			{
				host.Reply(caller, error);
				return;
			}
			switch (action)
			{
				case "camps":
					Camps(host, caller, raids, copy);
					return;
				case "log":
					RaidLog(host, caller, raids, copy, rest, command);
					return;
				case "start":
					Start(host, caller, raids, copy, rest, command);
					return;
				case "stop":
					Stop(host, caller, raids, copy, rest, command);
					return;
				case "camp":
					SetCamp(host, caller, raids, copy, rest, command);
					return;
				default:
					host.Reply(caller, $"Unknown action '{OperatorCommandParsing.Truncate(action, 24)}'. {command} help lists them.");
					return;
			}
		}

		#endregion

		#region Reports

		/// <summary><c>raid list</c>: every raid this server runs.</summary>
		private static void List(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system)
		{
			IReadOnlyList<ActiveRaid> raids = system.Raids;
			if (raids.Count == 0)
			{
				host.Reply(caller, "No raid is running on this server.");
				return;
			}
			double now = Time.realtimeSinceStartupAsDouble;
			var lines = new List<string>(raids.Count);
			for (int i = 0; i < raids.Count; ++i)
			{
				ActiveRaid raid = raids[i];
				string line = raid.ID <= 0
					? $"{raid.TownName} by {raid.RaiderName}: claiming"
					: RaidServerRules.ListLine(raid.TownName, raid.RaiderName, raid.Kind, raid.Phase, RaidRules.HoldPercent(raid.Held),
						raid.SecondsLeft(now), raid.Raiders.Count);
				lines.Add(OperatorCommandParsing.Truncate($"{line} [{raid.Copy?.Name}]", LineLength));
			}
			host.ReplyLines(caller, lines);
		}

		/// <summary><c>raid camps</c>: the caller's scene's camps, their side, strength and target.</summary>
		private static void Camps(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system, SettlementCopy copy)
		{
			IReadOnlyList<RaidCamp> camps = system.CampsOf(copy);
			if (camps == null)
			{
				host.Reply(caller, "This copy's camps are not known yet (its spawners are still starting).");
				return;
			}
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			string sceneName = copy.Name;
			var items = new List<string>(camps.Count);
			for (int i = 0; i < camps.Count; ++i)
			{
				RaidCamp camp = camps[i];
				if (!camp.CanRaid)
				{
					items.Add($"{camp.Site.Name} (no raiders)");
					continue;
				}
				bool known = system.TryCurrentStrength(copy.WorldServerID, sceneName, camp.Site.SiteId, out int strength);
				string target = null;
				ActiveRaid raiding = system.RaidFrom(copy.WorldServerID, sceneName, camp.Site.SiteId);
				if (raiding != null)
				{
					target = $"raiding {raiding.TownName}";
				}
				else if (RaidRules.TryPickTarget(camp.Site, camp.Faction, sites, s => SettlementStates.ConditionOf(sceneName, s),
					s => SettlementStates.HolderFaction(sceneName, s), out SettlementSite town))
				{
					target = SettlementStates.NameOf(sceneName, town);
				}
				items.Add(RaidServerRules.CampLine(camp.Site.Name, camp.Faction.Name, strength, known, target));
			}
			if (items.Count == 0)
			{
				host.Reply(caller, "This scene has no camps with spawners.");
				return;
			}
			host.ReplyLines(caller, OperatorCommandParsing.PackLines(items, $"Camps in {sceneName} ({items.Count}): ", "; ", LineLength));
		}

		/// <summary><c>raid log [town]</c>: the scene's raid log, newest first.</summary>
		private static void RaidLog(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system, SettlementCopy copy, string text, string command)
		{
			int siteId = -1;
			if (!string.IsNullOrWhiteSpace(text))
			{
				if (!TryFindTown(host, caller, copy, text, command, out SettlementSite site))
				{
					return;
				}
				siteId = site.SiteId;
			}
			if (!system.TryGetRaidService(out IRaidService service))
			{
				host.Reply(caller, "The raid records are unavailable.");
				return;
			}
			// Names are read here, on the main thread; the worker only formats.
			var townNames = new Dictionary<int, string>();
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			for (int i = 0; i < sites.Count; ++i)
			{
				if (sites[i] != null)
				{
					townNames[sites[i].SiteId] = SettlementStates.NameOf(copy.Name, sites[i]);
				}
			}
			var factionNames = new Dictionary<int, string>();
			IReadOnlyList<FactionTemplate> factions = FactionRelations.All;
			for (int i = 0; factions != null && i < factions.Count; ++i)
			{
				if (factions[i] != null)
				{
					factionNames[factions[i].ID] = factions[i].Name;
				}
			}
			long world = copy.WorldServerID;
			string sceneName = copy.Name;
			host.RunOperatorLines(caller, async () =>
			{
				SettlementStore.Read<IReadOnlyList<RaidLogData>> read = await RaidStore.HistoryAsync(service, world, sceneName, siteId, LogRows);
				if (!read.Ok)
				{
					return new[] { "The raid log could not be read." };
				}
				if (read.Data.Count == 0)
				{
					return new[] { siteId < 0 ? "No raids recorded in this scene." : "No raids recorded on that town." };
				}
				var lines = new List<string>(read.Data.Count);
				foreach (RaidLogData row in read.Data)
				{
					string town = townNames.TryGetValue(row.TargetSiteID, out string t) ? t : $"site {row.TargetSiteID}";
					string raiders = factionNames.TryGetValue(row.RaiderFactionID, out string f) ? f : "unknown raiders";
					lines.Add(OperatorCommandParsing.Truncate(RaidServerRules.LogLine(row.StartedAt, town, (RaidKind)row.Kind, raiders,
						(RaidOutcome)row.Outcome, row.Raiders, row.RaidersKilled, row.DefendersKilled, row.PlayersInvolved, row.Note), LineLength));
				}
				return lines;
			});
		}

		#endregion

		#region Changes

		/// <summary><c>raid start &lt;town&gt;[, camp]</c>: a raid (or a ruin's resettlement) now, in the caller's copy.</summary>
		private static void Start(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system, SettlementCopy copy, string text, string command)
		{
			string townText = text;
			string campText = string.Empty;
			if (!IsTownText(copy, caller, text))
			{
				if (!SettlementCommandText.SplitTwoNames(text, t => IsTownText(copy, caller, t), t => IsCampText(copy, t), out townText, out campText))
				{
					host.Reply(caller, "Those words split into a town and a camp more than one way. Put a comma between them.");
					return;
				}
			}
			if (!TryFindTown(host, caller, copy, townText, command, out SettlementSite town))
			{
				return;
			}
			CampSite camp = null;
			if (!string.IsNullOrWhiteSpace(campText) && !TryFindCamp(host, caller, copy, campText, command, out camp))
			{
				return;
			}
			string account = caller.Account;
			string actor = caller.CharacterName;
			string refusal = system.StartByStaff(copy, town, camp, message => host.Reply(caller, OperatorCommandParsing.Truncate(message, LineLength)));
			if (refusal != null)
			{
				host.Reply(caller, OperatorCommandParsing.Truncate(refusal, LineLength));
				return;
			}
			Log.Warning("RaidOperatorCommands", $"Staff '{account}' ({actor}) started a raid on {copy.Name} site {town.SiteId}" +
				(camp != null ? $" from camp {camp.SiteId}." : "."));
			host.Reply(caller, OperatorCommandParsing.Truncate($"Claiming {SettlementStates.NameOf(copy.Name, town)} for a raid...", LineLength));
		}

		/// <summary><c>raid stop &lt;town&gt;</c>: the raid on it is cancelled.</summary>
		private static void Stop(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system, SettlementCopy copy, string text, string command)
		{
			if (!TryFindTown(host, caller, copy, text, command, out SettlementSite town))
			{
				return;
			}
			string account = caller.Account;
			string refusal = system.StopByStaff(copy, town, message => host.Reply(caller, OperatorCommandParsing.Truncate(message, LineLength)));
			if (refusal != null)
			{
				host.Reply(caller, OperatorCommandParsing.Truncate(refusal, LineLength));
				return;
			}
			Log.Warning("RaidOperatorCommands", $"Staff '{account}' ({caller.CharacterName}) stopped the raid on {copy.Name} site {town.SiteId}.");
		}

		/// <summary><c>raid camp &lt;camp&gt; &lt;strength&gt;</c>: sets a camp's strength (written within a flush).</summary>
		private static void SetCamp(IOperatorCommandHost host, IPlayerCharacter caller, RaidSystem system, SettlementCopy copy, string text, string command)
		{
			if (!RaidServerRules.TrySplitTrailingWord(text, out string campText, out string strengthText))
			{
				host.Reply(caller, $"Usage: {command} camp <camp> <0-{RaidRules.MaxStrength}>.");
				return;
			}
			if (!RaidServerRules.TryParseStrength(strengthText, out int strength, out string error))
			{
				host.Reply(caller, error);
				return;
			}
			if (!TryFindCamp(host, caller, copy, campText, command, out CampSite camp))
			{
				return;
			}
			system.SetStrength(copy.WorldServerID, copy.Name, camp.SiteId, strength);
			Log.Warning("RaidOperatorCommands", $"Staff '{caller.Account}' ({caller.CharacterName}) set camp {copy.Name} site {camp.SiteId} to strength {strength}.");
			host.Reply(caller, OperatorCommandParsing.Truncate($"{camp.Name} is now at strength {strength}/{RaidRules.MaxStrength} (saved within {RaidRules.PressureFlushSeconds:0} s).", LineLength));
		}

		#endregion

		#region Names

		/// <summary>Whether text names exactly one settlement of the copy (or is <c>here</c> where the caller stands in one).</summary>
		private static bool IsTownText(SettlementCopy copy, IPlayerCharacter caller, string text)
		{
			if (SettlementCommandText.IsHere(text))
			{
				return caller?.Transform != null && SettlementSystem.TryFindContaining(copy, caller.Transform.position, out _);
			}
			return MatchTown(copy, text, new List<SettlementSite>(2)) == SettlementCommandText.NameMatch.Unique;
		}

		private static bool IsCampText(SettlementCopy copy, string text)
		{
			return SettlementCommandText.MatchName(CampsOf(copy), c => c?.Name, text, new List<CampSite>(2)) == SettlementCommandText.NameMatch.Unique;
		}

		private static IReadOnlyList<CampSite> CampsOf(SettlementCopy copy)
		{
			return CampRegistry.Sites(SettlementRegistry.HandleOf(copy.Scene));
		}

		/// <summary>Matches a town by its current name, else by the name it was cut with.</summary>
		private static SettlementCommandText.NameMatch MatchTown(SettlementCopy copy, string text, List<SettlementSite> found)
		{
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			SettlementCommandText.NameMatch match = SettlementCommandText.MatchName(sites, s => s != null ? SettlementStates.NameOf(copy.Name, s) : null, text, found);
			if (match == SettlementCommandText.NameMatch.None)
			{
				match = SettlementCommandText.MatchName(sites, s => s?.OriginalName, text, found);
			}
			return match;
		}

		/// <summary>Finds a town by typed text (empty or <c>here</c>: the one the caller stands in), answering when it cannot.</summary>
		private static bool TryFindTown(IOperatorCommandHost host, IPlayerCharacter caller, SettlementCopy copy, string text, string command, out SettlementSite site)
		{
			site = null;
			string wanted = SettlementCommandText.Normalise(text);
			if (wanted.Length == 0 || SettlementCommandText.IsHere(wanted))
			{
				Transform transform = caller.Transform;
				if (transform != null && SettlementSystem.TryFindContaining(copy, transform.position, out site) && site != null)
				{
					return true;
				}
				host.Reply(caller, "You are not in a settlement. Name one; /gm town list names them.");
				return false;
			}
			var found = new List<SettlementSite>(MaxCandidates);
			string shown = OperatorCommandParsing.Truncate(wanted, 32);
			switch (MatchTown(copy, wanted, found))
			{
				case SettlementCommandText.NameMatch.Unique:
					site = found[0];
					return true;
				case SettlementCommandText.NameMatch.Ambiguous:
					host.Reply(caller, OperatorCommandParsing.Truncate($"'{shown}' could be: {Candidates(found, s => SettlementStates.NameOf(copy.Name, s))}.", LineLength));
					return false;
				default:
					host.Reply(caller, $"No settlement named '{shown}' in this scene. /gm town list names them.");
					return false;
			}
		}

		/// <summary>Finds a camp of the copy by its name as cut, answering when it cannot.</summary>
		private static bool TryFindCamp(IOperatorCommandHost host, IPlayerCharacter caller, SettlementCopy copy, string text, string command, out CampSite camp)
		{
			camp = null;
			string wanted = SettlementCommandText.Normalise(text);
			string shown = OperatorCommandParsing.Truncate(wanted, 32);
			var found = new List<CampSite>(MaxCandidates);
			switch (SettlementCommandText.MatchName(CampsOf(copy), c => c?.Name, wanted, found))
			{
				case SettlementCommandText.NameMatch.Unique:
					camp = found[0];
					return true;
				case SettlementCommandText.NameMatch.Ambiguous:
					host.Reply(caller, OperatorCommandParsing.Truncate($"'{shown}' could be: {Candidates(found, c => c.Name)}.", LineLength));
					return false;
				default:
					host.Reply(caller, $"No camp named '{shown}' in this scene. {command} camps names them.");
					return false;
			}
		}

		private static string Candidates<T>(List<T> found, Func<T, string> nameOf)
		{
			var names = new List<string>(MaxCandidates + 1);
			for (int i = 0; i < found.Count && i < MaxCandidates; ++i)
			{
				names.Add(nameOf(found[i]));
			}
			if (found.Count > MaxCandidates)
			{
				names.Add($"+{found.Count - MaxCandidates} more");
			}
			return string.Join(", ", names);
		}

		#endregion
	}
}
