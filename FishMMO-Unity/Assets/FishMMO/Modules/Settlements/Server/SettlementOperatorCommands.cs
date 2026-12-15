using System;
using System.Collections.Generic;
using System.Globalization;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.SettlementOperatorCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm town</c> lists the settlements of the caller's scene and describes one (holder, condition, history);
	/// <c>/admin town</c> also hands one to another race, sacks, restores or renames it. Added to the operator sets by the
	/// Settlements module.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A town is named as it is now called, or as it was cut, the way the faction commands match names (exact, else the
	/// start of a name, else the start of a later word); <c>here</c> is the settlement the caller stands in. Two names in one
	/// line (a town and a race) split at a comma, after a quoted first name, or at the one boundary where both sides name
	/// one thing.
	/// </para>
	/// <para>
	/// A change is written with its history (cause "staff", actor the caller's character), applied on this server as soon
	/// as the write returns, and picked up by the world's other scene servers at their next poll. A capital never changes
	/// hands: occupy and sack refuse it.
	/// </para>
	/// </remarks>
	public sealed class SettlementOperatorCommands : OperatorCommandProvider
	{
		/// <summary>The sub-command's word.</summary>
		public const string CommandName = "town";

		/// <summary>The category both sets file it under (never Economy or Character: it changes the world, not a player).</summary>
		public const string CommandCategory = "World";

		/// <summary>Longest reply line.</summary>
		private const int LineLength = 120;

		/// <summary>Names an ambiguous reply offers.</summary>
		private const int MaxCandidates = 6;

		/// <summary>History rows <c>town info</c> shows.</summary>
		private const int HistoryRows = 4;

		private static readonly string[] GameMasterHelp =
		{
			"A town is named as it is called now or as it was cut; 'here' is the one you stand in.",
			"town list - this scene's settlements, who holds each and in what condition",
			"town info [town] - one settlement: holder, condition, how it was cut, and its recent history",
		};

		private static readonly string[] AdministratorHelp =
		{
			GameMasterHelp[0], GameMasterHelp[1], GameMasterHelp[2],
			"town occupy <town> <race> - the race takes it: its people respawn as that race, renamed in its style",
			"town sack <town> - its people are driven out; nobody spawns there until it is restored or occupied",
			"town restore <town> - back to the race it was cut with, under its old name",
			"town rename <town>, <new name> - a new name, the holder unchanged. Capitals never change hands.",
		};

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = CommandName, Aliases = new[] { "towns", "settlement" }, Category = CommandCategory,
					Summary = "Lists this scene's settlements and who holds them, or describes one. /gm town help lists the actions.",
					Arguments = "action:Choice=list,info,help?;rest:Text?",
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
					Name = CommandName, Aliases = new[] { "towns", "settlement" }, Category = CommandCategory,
					Summary = "Hands a settlement to another race, sacks, restores or renames it (never a capital). /admin town help lists the actions.",
					Arguments = "action:Choice=list,info,occupy,sack,restore,rename,help?;rest:Text?",
					Destructive = true,
					Run = (character, arguments) => Run(host, character, arguments, administrator: true),
				},
			};
		}

		/// <summary>The actions only <c>/admin town</c> carries out.</summary>
		public static bool IsAdministratorAction(string action)
		{
			switch ((action ?? string.Empty).ToLowerInvariant())
			{
				case "occupy":
				case "sack":
				case "restore":
				case "rename":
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
			string command = administrator ? "/admin town" : "/gm town";
			if (action.Length == 0 || action == "help")
			{
				host.ReplyLines(caller, administrator ? AdministratorHelp : GameMasterHelp);
				return;
			}

			SettlementSystem system = SettlementSystem.Current;
			if (system == null)
			{
				host.Reply(caller, "Settlement control is not running on this server.");
				return;
			}
			if (!system.TryGetCallerCopy(caller, out SettlementCopy copy, out string error))
			{
				host.Reply(caller, error);
				return;
			}

			if (IsAdministratorAction(action) && !administrator)
			{
				host.Reply(caller, $"Changing a settlement is /admin town {action}.");
				return;
			}

			switch (action)
			{
				case "list":
					List(host, caller, copy);
					return;
				case "info":
					Info(host, caller, system, copy, rest, command);
					return;
				case "occupy":
					Occupy(host, caller, system, copy, rest, command);
					return;
				case "sack":
					Sack(host, caller, system, copy, rest, command);
					return;
				case "restore":
					Restore(host, caller, system, copy, rest, command);
					return;
				case "rename":
					Rename(host, caller, system, copy, rest, command);
					return;
				default:
					// No action word: the whole text names the town.
					Info(host, caller, system, copy, arguments, command);
					return;
			}
		}

		#endregion

		#region Reports

		/// <summary><c>town list</c>: every settlement of the scene, as it stands.</summary>
		private static void List(IOperatorCommandHost host, IPlayerCharacter caller, SettlementCopy copy)
		{
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			var items = new List<string>(sites.Count);
			for (int i = 0; i < sites.Count; ++i)
			{
				if (sites[i] != null)
				{
					items.Add($"{NameOf(copy, sites[i])} ({Holding(copy, sites[i])})");
				}
			}
			if (items.Count == 0)
			{
				host.Reply(caller, "This scene has no settlements.");
				return;
			}
			host.ReplyLines(caller, OperatorCommandParsing.PackLines(items, $"Settlements in {copy.Name} ({items.Count}): ", ", ", LineLength));
		}

		/// <summary><c>town info</c>: one settlement as it stands and how it was cut, then its latest history rows.</summary>
		private static void Info(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, string text, string command)
		{
			if (!TryFindTown(host, caller, copy, text, command, out SettlementSite site))
			{
				return;
			}
			string name = NameOf(copy, site);
			var lines = new List<string>(3 + HistoryRows)
			{
				OperatorCommandParsing.Truncate($"{name} ({KindName(site)}{(site.IsCapital ? ", capital" : string.Empty)}, site {site.SiteId}): {Holding(copy, site)}.", LineLength),
				OperatorCommandParsing.Truncate($"Cut as {site.OriginalName}, held by {OriginalRaceName(site)}; radius {site.Radius.ToString("0", CultureInfo.InvariantCulture)} m; revision {system.AppliedRevision(copy.WorldServerID, copy.Name, site.SiteId)}.", LineLength),
			};
			if (!system.TryGetSettlementService(out ISettlementService service))
			{
				host.ReplyLines(caller, lines);
				return;
			}

			// Read on the worker; the race names it may need are gathered here, on the main thread.
			Dictionary<int, string> raceNames = RaceNamesById();
			long world = copy.WorldServerID;
			string sceneName = copy.Name;
			int siteId = site.SiteId;
			host.RunOperatorLines(caller, async () =>
			{
				SettlementStore.Read<IReadOnlyList<SettlementHistoryData>> read = await SettlementStore.HistoryAsync(service, world, sceneName, siteId, HistoryRows);
				if (!read.Ok)
				{
					lines.Add("History could not be read.");
					return lines;
				}
				if (read.Data.Count == 0)
				{
					lines.Add("No changes recorded.");
					return lines;
				}
				foreach (SettlementHistoryData row in read.Data)
				{
					lines.Add(OperatorCommandParsing.Truncate(
						$"{row.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} {row.Cause} {row.Actor}: " +
						$"{Describe(row.FromCondition, row.FromRaceID, raceNames)} to {Describe(row.ToCondition, row.ToRaceID, raceNames)}" +
						(string.IsNullOrEmpty(row.Name) ? "." : $" as {row.Name}."), LineLength));
				}
				return lines;
			});
		}

		#endregion

		#region Changes

		/// <summary><c>town occupy &lt;town&gt; &lt;race&gt;</c>: the race takes the town, renamed in its naming style.</summary>
		private static void Occupy(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, string text, string command)
		{
			List<RaceTemplate> races = LoadedRaces();
			if (!SettlementCommandText.SplitTwoNames(text, t => IsTownText(copy, caller, t), t => IsUniqueRace(races, t), out string townText, out string raceText))
			{
				host.Reply(caller, "Those words split into a town and a race more than one way. Put a comma between them.");
				return;
			}
			if (raceText.Length == 0)
			{
				host.Reply(caller, $"Usage: {command} occupy <town> <race> (a comma between them if a name is several words).");
				return;
			}
			if (!TryFindTown(host, caller, copy, townText, command, out SettlementSite site) ||
				!TryFindRace(host, caller, races, raceText, out RaceTemplate race))
			{
				return;
			}
			string name = NameOf(copy, site);
			CurrentOf(copy, site, out SettlementCondition condition, out int holderId);
			string refusal = SettlementOverrideRules.Refusal(site, name, SettlementOverrideRules.StaffChange.Occupy, condition);
			if (refusal != null)
			{
				host.Reply(caller, refusal);
				return;
			}
			if (race.ID == OriginalRaceId(site))
			{
				host.Reply(caller, $"The {race.Name} cut {name}; {command} restore gives it back to them.");
				return;
			}
			if (condition == SettlementCondition.Occupied && holderId == race.ID)
			{
				host.Reply(caller, $"The {race.Name} already hold {name}.");
				return;
			}
			int nextRevision = system.AppliedRevision(copy.WorldServerID, copy.Name, site.SiteId) + 1;
			string newName = SettlementNaming.NameFor(site, race, nextRevision);
			Write(host, caller, system, copy, site, SettlementCondition.Occupied, race.ID, newName,
				$"{name} is now held by the {race.Name}" + (string.IsNullOrEmpty(newName) ? "." : $" as {newName}."));
		}

		/// <summary><c>town sack &lt;town&gt;</c>: its people are driven out, its name kept.</summary>
		private static void Sack(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, string text, string command)
		{
			if (!TryFindTown(host, caller, copy, text, command, out SettlementSite site))
			{
				return;
			}
			string name = NameOf(copy, site);
			CurrentOf(copy, site, out SettlementCondition condition, out _);
			string refusal = SettlementOverrideRules.Refusal(site, name, SettlementOverrideRules.StaffChange.Sack, condition);
			if (refusal != null)
			{
				host.Reply(caller, refusal);
				return;
			}
			string keptName = SettlementStates.TryGetOverride(copy.Name, site.SiteId, out SettlementState state) ? state.Name : null;
			Write(host, caller, system, copy, site, SettlementCondition.Sacked, 0, keptName, $"{name} is sacked: nobody lives there now.");
		}

		/// <summary><c>town restore &lt;town&gt;</c>: back to the race it was cut with, under its old name.</summary>
		private static void Restore(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, string text, string command)
		{
			if (!TryFindTown(host, caller, copy, text, command, out SettlementSite site))
			{
				return;
			}
			string name = NameOf(copy, site);
			if (!SettlementStates.TryGetOverride(copy.Name, site.SiteId, out SettlementState current) || current.IsRestore)
			{
				host.Reply(caller, $"{name} is already held as it was cut.");
				return;
			}
			Write(host, caller, system, copy, site, SettlementCondition.Held, 0, null, $"{name} is restored: {site.OriginalName}, held by {OriginalRaceName(site)}.");
		}

		/// <summary><c>town rename &lt;town&gt;, &lt;new name&gt;</c>: a new name, the holder and condition unchanged.</summary>
		private static void Rename(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, string text, string command)
		{
			string townText;
			string newText;
			string first = OperatorCommandParsing.SplitFirstWord(text, out string afterFirst);
			if (SettlementCommandText.IsHere(first))
			{
				townText = first;
				newText = afterFirst.TrimStart(',', ' ');
			}
			else if (!SettlementCommandText.SplitLeadingName(text, t => IsTownText(copy, caller, t), out townText, out newText))
			{
				host.Reply(caller, $"Usage: {command} rename <town>, <new name>.");
				return;
			}
			if (!TryFindTown(host, caller, copy, townText, command, out SettlementSite site))
			{
				return;
			}
			if (!SettlementCommandText.TryCleanNewName(newText, out string newName, out string error))
			{
				host.Reply(caller, error);
				return;
			}
			string name = NameOf(copy, site);
			CurrentOf(copy, site, out SettlementCondition condition, out int holderId);
			string refusal = SettlementOverrideRules.Refusal(site, name, SettlementOverrideRules.StaffChange.Rename, condition);
			if (refusal != null)
			{
				host.Reply(caller, refusal);
				return;
			}
			if (string.Equals(newName, name, StringComparison.Ordinal))
			{
				host.Reply(caller, $"{name} is already called that.");
				return;
			}
			// Held under its cut name is no override at all: that is a restore.
			string stored = condition == SettlementCondition.Held && string.Equals(newName, site.OriginalName, StringComparison.Ordinal) ? null : newName;
			Write(host, caller, system, copy, site, condition, condition == SettlementCondition.Occupied ? holderId : 0, stored, $"{name} is now called {newName}.");
		}

		/// <summary>
		/// Writes a change with its history, then applies it here once the write returns (the other servers poll it). The
		/// reply says what happened, or why nothing did.
		/// </summary>
		private static void Write(IOperatorCommandHost host, IPlayerCharacter caller, SettlementSystem system, SettlementCopy copy, SettlementSite site,
			SettlementCondition condition, int holderRaceId, string name, string done)
		{
			if (!system.TryGetSettlementService(out ISettlementService service))
			{
				host.Reply(caller, "The settlement records are unavailable; nothing changed.");
				return;
			}
			long world = copy.WorldServerID;
			string sceneName = copy.Name;
			int siteId = site.SiteId;
			int originalRaceId = OriginalRaceId(site);
			string actor = caller.CharacterName ?? string.Empty;
			string account = caller.Account;
			host.RunOperatorLines(caller, async () =>
			{
				SettlementStore.Read<int> read = await SettlementStore.SetAsync(service, world, sceneName, siteId, condition, holderRaceId, name, actor, originalRaceId);
				if (!read.Ok)
				{
					Log.Warning("SettlementOperatorCommands", $"Staff change of {sceneName} site {siteId} by '{account}' failed: {read.Error}");
					return new[] { "Nothing changed: the write failed." };
				}
				system.EnqueueApply(SettlementStore.RowFor(world, sceneName, siteId, condition,
					condition == SettlementCondition.Occupied ? holderRaceId : 0, name, actor, read.Data, DateTime.UtcNow));
				Log.Warning("SettlementOperatorCommands",
					$"Staff '{account}' ({actor}) set {sceneName} site {siteId} to {condition} (race {holderRaceId}, name '{name}'), revision {read.Data}.");
				return new[] { OperatorCommandParsing.Truncate(done, LineLength) };
			});
		}

		#endregion

		#region Names

		/// <summary>The town's name as it is called now.</summary>
		private static string NameOf(SettlementCopy copy, SettlementSite site)
		{
			string name = SettlementStates.NameOf(copy.Name, site);
			return string.IsNullOrEmpty(name) ? site.OriginalName : name;
		}

		/// <summary>"held by the Elf (as cut)", "occupied by the Orc", "sacked".</summary>
		private static string Holding(SettlementCopy copy, SettlementSite site)
		{
			switch (SettlementStates.ConditionOf(copy.Name, site))
			{
				case SettlementCondition.Occupied:
					RaceTemplate holder = SettlementStates.HolderRace(copy.Name, site);
					return $"occupied by the {(holder != null ? holder.Name : "?")}";
				case SettlementCondition.Sacked:
					RaceTemplate squatters = SettlementStates.SquatterRace(copy.Name, site);
					return squatters != null ? $"sacked, the {squatters.Name} squat there" : "sacked";
				default:
					return $"held by {OriginalRaceName(site)}";
			}
		}

		private static void CurrentOf(SettlementCopy copy, SettlementSite site, out SettlementCondition condition, out int holderId)
		{
			if (SettlementStates.TryGetOverride(copy.Name, site.SiteId, out SettlementState state))
			{
				condition = state.Condition;
				holderId = state.HolderRaceID;
				return;
			}
			condition = SettlementCondition.Held;
			holderId = 0;
		}

		private static string KindName(SettlementSite site)
		{
			return PointOfInterestKinds.Info(site.Kind).DisplayName;
		}

		/// <summary>The race a settlement was cut with (by its race key); null when it has none or it is not loaded.</summary>
		private static RaceTemplate OriginalRace(SettlementSite site)
		{
			return string.IsNullOrEmpty(site?.OriginalRaceKey) ? null : SettlementStates.RaceByKey(site.OriginalRaceKey);
		}

		private static int OriginalRaceId(SettlementSite site)
		{
			RaceTemplate race = OriginalRace(site);
			return race != null ? race.ID : 0;
		}

		private static string OriginalRaceName(SettlementSite site)
		{
			RaceTemplate race = OriginalRace(site);
			return race != null ? $"the {race.Name}" : string.IsNullOrEmpty(site?.OriginalRaceKey) ? "nobody in particular" : site.OriginalRaceKey;
		}

		private static string Describe(byte condition, int raceId, Dictionary<int, string> raceNames)
		{
			switch (condition)
			{
				case SettlementData.ConditionOccupied:
					return $"Occupied ({(raceNames.TryGetValue(raceId, out string race) ? race : raceId.ToString(CultureInfo.InvariantCulture))})";
				case SettlementData.ConditionSacked:
					return "Sacked";
				default:
					return "Held";
			}
		}

		private static Dictionary<int, string> RaceNamesById()
		{
			var names = new Dictionary<int, string>();
			foreach (RaceTemplate race in RaceTemplate.Loaded)
			{
				if (race != null)
				{
					names[race.ID] = race.Name;
				}
			}
			return names;
		}

		private static List<RaceTemplate> LoadedRaces()
		{
			var races = new List<RaceTemplate>(RaceTemplate.Loaded.Count);
			foreach (RaceTemplate race in RaceTemplate.Loaded)
			{
				if (race != null)
				{
					races.Add(race);
				}
			}
			races.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
			return races;
		}

		private static bool IsUniqueRace(List<RaceTemplate> races, string text)
		{
			return SettlementCommandText.MatchName(races, r => r.Name, text, new List<RaceTemplate>(2)) == SettlementCommandText.NameMatch.Unique;
		}

		/// <summary>Whether text names exactly one settlement of the copy (or is <c>here</c> where the caller stands in one).</summary>
		private static bool IsTownText(SettlementCopy copy, IPlayerCharacter caller, string text)
		{
			if (SettlementCommandText.IsHere(text))
			{
				return caller?.Transform != null && SettlementSystem.TryFindContaining(copy, caller.Transform.position, out _);
			}
			return MatchTown(copy, text, new List<SettlementSite>(2)) == SettlementCommandText.NameMatch.Unique;
		}

		/// <summary>Matches a town by its current name, else by the name it was cut with.</summary>
		private static SettlementCommandText.NameMatch MatchTown(SettlementCopy copy, string text, List<SettlementSite> found)
		{
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			SettlementCommandText.NameMatch match = SettlementCommandText.MatchName(sites, s => s != null ? NameOf(copy, s) : null, text, found);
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
				host.Reply(caller, $"You are not in a settlement. Name one; {command} list names them.");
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
					var names = new List<string>(MaxCandidates + 1);
					for (int i = 0; i < found.Count && i < MaxCandidates; ++i)
					{
						names.Add(NameOf(copy, found[i]));
					}
					if (found.Count > MaxCandidates)
					{
						names.Add($"+{found.Count - MaxCandidates} more");
					}
					host.Reply(caller, OperatorCommandParsing.Truncate($"'{shown}' could be: {string.Join(", ", names)}.", LineLength));
					return false;
				default:
					host.Reply(caller, $"No settlement named '{shown}' in this scene. {command} list names them.");
					return false;
			}
		}

		/// <summary>Finds a loaded race by typed name, answering when it cannot.</summary>
		private static bool TryFindRace(IOperatorCommandHost host, IPlayerCharacter caller, List<RaceTemplate> races, string text, out RaceTemplate race)
		{
			race = null;
			string shown = OperatorCommandParsing.Truncate(SettlementCommandText.Normalise(text), 32);
			var found = new List<RaceTemplate>(MaxCandidates);
			switch (SettlementCommandText.MatchName(races, r => r.Name, text, found))
			{
				case SettlementCommandText.NameMatch.Unique:
					race = found[0];
					return true;
				case SettlementCommandText.NameMatch.Ambiguous:
					var names = new List<string>(MaxCandidates + 1);
					for (int i = 0; i < found.Count && i < MaxCandidates; ++i)
					{
						names.Add(found[i].Name);
					}
					if (found.Count > MaxCandidates)
					{
						names.Add($"+{found.Count - MaxCandidates} more");
					}
					host.Reply(caller, OperatorCommandParsing.Truncate($"'{shown}' could be: {string.Join(", ", names)}.", LineLength));
					return false;
				default:
					host.Reply(caller, $"No race named '{shown}' is loaded.");
					return false;
			}
		}

		#endregion
	}
}
