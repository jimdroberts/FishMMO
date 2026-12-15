using System;
using System.Collections.Generic;
using System.Globalization;
using FishNet.Object;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;

[assembly: FishMMO.Server.Implementation.World.SceneServer.OperatorCommandProvider(typeof(FishMMO.Server.Implementation.World.SceneServer.FactionOperatorCommands))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm faction</c> reads standings (one faction, who a character fights for, the relation between two factions);
	/// <c>/admin faction</c> also sets, adds to and resets a player's earned standings. Added to the operator sets by the
	/// Factions module, so the Staff module names nothing of factions.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The character acted on is the caller's selected target (the target frame the client reports, verified on receipt by
	/// <c>CharacterSystem</c>) when it is a character in the caller's scene, else the caller. A leading <c>me</c> forces the
	/// caller, so an administrator can change their own standings without clearing the frame first.
	/// </para>
	/// <para>
	/// Changes go through the controller (<see cref="IFactionController.SetFaction"/>, <see cref="IFactionStandings.Add"/>),
	/// so they are saved and sent to the owner and observers as any earned change is. Players only: an NPC's standings are
	/// its faction's relations and the controller refuses to move them; a pet's are a copy of its owner's.
	/// </para>
	/// </remarks>
	public sealed class FactionOperatorCommands : OperatorCommandProvider
	{
		/// <summary>Longest reply line.</summary>
		private const int LineLength = 120;

		/// <summary>Earned rows <c>faction who</c> lists.</summary>
		private const int WhoRows = 5;

		/// <summary>Names an ambiguous reply offers.</summary>
		private const int MaxCandidates = 6;

		/// <summary>Names <c>faction list</c> shows.</summary>
		private const int MaxListed = 60;

		/// <summary>Largest change <c>faction add</c> accepts: enough to cross the whole range.</summary>
		private const int MaxDelta = FactionTemplate.Maximum - FactionTemplate.Minimum;

		private static readonly string[] GameMasterHelp =
		{
			"Acts on your selected target, or you; 'me' first acts on you (faction me who).",
			"faction <name> - standing with a faction: earned or derived, level, and the own faction's relation to it",
			"faction who - own, baseline and race faction, allegiance, and the top earned standings",
			"faction relation <a> <b> - the relation between two factions, and each one's strongest allies and enemies",
			"faction list - every faction's name (a unique start of one is enough anywhere a name is asked)",
		};

		private static readonly string[] AdministratorHelp =
		{
			GameMasterHelp[0], GameMasterHelp[1], GameMasterHelp[2], GameMasterHelp[3], GameMasterHelp[4],
			"faction set <name> <value> - sets a player's standing (-10000..10000; neutral within 2500 of 0)",
			"faction add <name> <delta> - adds to it (from the earned standing, else the derived one)",
			"faction reset [name] - sets earned standings (all, or one) back to their derived values",
		};

		/// <inheritdoc />
		public override IEnumerable<OperatorCommand> GameMasterCommands(IOperatorCommandHost host)
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "faction", Aliases = new[] { "factions", "standing" }, Category = "Players",
					Summary = "Shows your target's (or your) faction standings, and relations between factions. /gm faction help lists the actions.",
					Arguments = "action:Choice=show,who,relation,list,help?;rest:Text?",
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
					Name = "faction", Aliases = new[] { "factions", "standing" }, Category = "Character",
					Summary = "Shows, sets, adds to or resets your target's (or your) faction standings. /admin faction help lists the actions.",
					Arguments = "action:Choice=show,who,relation,list,set,add,reset,help?;rest:Text?",
					Destructive = true,
					Run = (character, arguments) => Run(host, character, arguments, administrator: true),
				},
			};
		}

		#region Dispatch

		private static void Run(IOperatorCommandHost host, IPlayerCharacter caller, string arguments, bool administrator)
		{
			if (caller == null)
			{
				return;
			}
			string first = OperatorCommandParsing.SplitFirstWord(arguments, out string rest);
			bool self = IsSelfWord(first);
			if (self)
			{
				first = OperatorCommandParsing.SplitFirstWord(rest, out rest);
			}
			string action = first.ToLowerInvariant();
			string command = administrator ? "/admin faction" : "/gm faction";

			switch (action)
			{
				case "":
				case "help":
					host.ReplyLines(caller, administrator ? AdministratorHelp : GameMasterHelp);
					return;
				case "list":
					ListFactions(host, caller);
					return;
				case "relation":
				case "rel":
					Relation(host, caller, rest, command);
					return;
			}

			ICharacter target = self ? caller : ResolveTarget(caller);
			if (!target.TryGet(out IFactionStandings standings))
			{
				host.Reply(caller, $"{NameOf(target)} has no faction standings.");
				return;
			}

			switch (action)
			{
				case "who":
					Who(host, caller, target, standings);
					return;
				case "show":
					Show(host, caller, target, standings, rest, command);
					return;
				case "set":
				case "add":
				case "reset":
					if (!administrator)
					{
						host.Reply(caller, $"Changing standings is /admin faction {action}.");
						return;
					}
					if (!MayChange(host, caller, target))
					{
						return;
					}
					if (action == "reset")
					{
						Reset(host, caller, target, standings, rest, command);
					}
					else
					{
						Change(host, caller, target, standings, rest, command, absolute: action == "set");
					}
					return;
				default:
					// No action word: the whole text (its first word included) names the faction.
					Show(host, caller, target, standings, self ? first + " " + rest : arguments, command);
					return;
			}
		}

		/// <summary>The words that make a command act on the caller whatever is targeted.</summary>
		private static bool IsSelfWord(string word)
		{
			return string.Equals(word, "me", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(word, "self", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// The caller's selected target when it is a character in the caller's scene, else the caller. The frame id was
		/// verified when the client reported it; the lookup is repeated because the character may have gone since.
		/// </summary>
		private static ICharacter ResolveTarget(IPlayerCharacter caller)
		{
			if (caller.TryGet(out ITargetController targets) && targets.HasClientSelectedTarget)
			{
				int id = targets.ClientSelectedTargetObjectId;
				NetworkObject callerObject = caller.NetworkObject;
				if (id != 0 &&
					callerObject != null &&
					callerObject.NetworkManager != null &&
					caller.GameObject != null &&
					callerObject.NetworkManager.ServerManager.Objects.Spawned.TryGetValue(id, out NetworkObject targetObject) &&
					targetObject != null &&
					targetObject.gameObject.scene == caller.GameObject.scene)
				{
					ICharacter character = targetObject.GetComponent<ICharacter>();
					if (character != null)
					{
						return character;
					}
				}
			}
			return caller;
		}

		/// <summary>
		/// Whether the caller may change <paramref name="target"/>'s standings: a player (the controller refuses an NPC's,
		/// a pet holds its owner's), and one below the caller's access level unless it is the caller.
		/// </summary>
		private static bool MayChange(IOperatorCommandHost host, IPlayerCharacter caller, ICharacter target)
		{
			if (!(target is IPlayerCharacter player))
			{
				host.Reply(caller, $"{NameOf(target)} is not a player. An NPC's standings are its faction's relations, never stored; a pet holds its owner's.");
				return false;
			}
			if (player.ID != caller.ID && player.AccessLevel >= caller.AccessLevel)
			{
				host.Reply(caller, "That character is at or above your access level.");
				return false;
			}
			return true;
		}

		#endregion

		#region Reports

		/// <summary><c>faction &lt;name&gt;</c>: one standing, where it comes from, and the own faction's relation to it.</summary>
		private static void Show(IOperatorCommandHost host, IPlayerCharacter caller, ICharacter target, IFactionStandings standings, string text, string command)
		{
			if (!TryFindFaction(host, caller, text, command, out FactionTemplate faction))
			{
				return;
			}
			int standing = standings.GetStanding(faction);
			FactionTemplate baseline = standings.BaselineFaction;
			int derived = FactionRelations.BaselineStanding(baseline, faction);
			string source;
			if (standings.Factions.TryGetValue(faction.ID, out Faction earned) && earned != null)
			{
				source = earned.Value == derived ? "earned row, equal to derived" : $"earned; derived {derived}";
			}
			else
			{
				source = $"derived from {NameOf(baseline)}";
			}
			if (TryGetGroup(standings, faction, out FactionGroupStanding group))
			{
				source += $"; {Signed(group.Value)} with all of {faction.Kin.Name}{(group.Pending != 0 ? $", {Signed(group.Pending)} when the fight ends" : string.Empty)}";
			}

			var lines = new List<string>(2)
			{
				$"{NameOf(target)} with {faction.Name}: {standing} {Level(standing)} ({source}).",
			};
			FactionTemplate own = standings.OwnFaction;
			if (own == null)
			{
				lines.Add($"{NameOf(target)} has no faction of its own.");
			}
			else
			{
				int relation = FactionRelations.Score(own, faction);
				lines.Add($"Relation {own.Name} / {faction.Name}: {relation} {Level(relation)}{(ReferenceEquals(own, faction) ? " (its own)" : string.Empty)}.");
			}
			host.ReplyLines(caller, lines);
		}

		/// <summary><c>faction who</c>: whom the character fights for, whose relations it starts from, and what it has earned.</summary>
		private static void Who(IOperatorCommandHost host, IPlayerCharacter caller, ICharacter target, IFactionStandings standings)
		{
			string kind = target is IPlayerCharacter ? "player" : standings.HasOwnStandings ? "pet" : "NPC";
			FactionTemplate own = standings.OwnFaction;
			FactionTemplate baseline = standings.BaselineFaction;
			FactionTemplate race = FactionTemplate.InitialFor(standings.RaceTemplate);
			FactionTemplate allegiance = standings.AllegianceTemplate as FactionTemplate;

			var lines = new List<string>(2)
			{
				OperatorCommandParsing.Truncate(
					$"{NameOf(target)} ({kind}{(ReferenceEquals(target, caller) ? ", you" : string.Empty)}): own {NameOf(own)}, baseline {NameOf(baseline)}, " +
					$"race faction {NameOf(race)}, allegiance {(allegiance != null ? allegiance.Name : "none")}.", LineLength),
			};

			if (!standings.HasOwnStandings)
			{
				lines.Add($"Every standing is derived from {NameOf(baseline)}: an NPC earns none.");
				host.ReplyLines(caller, lines);
				return;
			}

			var rows = new List<(FactionTemplate Faction, int Value, int Earned)>(standings.Factions.Count);
			foreach (Faction row in standings.Factions.Values)
			{
				if (row?.Template == null)
				{
					continue;
				}
				rows.Add((row.Template, row.Value, row.Value - FactionRelations.BaselineStanding(baseline, row.Template)));
			}
			var groups = new List<string>();
			if (standings.GroupStandings != null)
			{
				foreach (FactionGroupStanding group in standings.GroupStandings.Values)
				{
					if (group.Value != 0 || group.Pending != 0)
					{
						groups.Add($"{group.Group.Name} {Signed(group.Value)}{(group.Pending != 0 ? $" ({Signed(group.Pending)} held)" : string.Empty)}");
					}
				}
			}
			if (groups.Count > 0)
			{
				lines.AddRange(OperatorCommandParsing.PackLines(groups, $"By battle, whole groups ({groups.Count}): ", ", ", LineLength));
			}
			if (rows.Count == 0 && groups.Count == 0)
			{
				lines.Add($"Nothing earned: every standing is derived from {NameOf(baseline)}.");
				host.ReplyLines(caller, lines);
				return;
			}

			if (rows.Count == 0)
			{
				host.ReplyLines(caller, lines);
				return;
			}

			// Furthest from derived first: what the character has done, not what it was born to.
			rows.Sort((a, b) => Math.Abs(b.Earned) != Math.Abs(a.Earned)
				? Math.Abs(b.Earned).CompareTo(Math.Abs(a.Earned))
				: string.CompareOrdinal(a.Faction.Name, b.Faction.Name));
			var items = new List<string>(WhoRows + 1);
			for (int i = 0; i < rows.Count && i < WhoRows; ++i)
			{
				items.Add($"{rows[i].Faction.Name} {rows[i].Value} ({Signed(rows[i].Earned)})");
			}
			if (rows.Count > WhoRows)
			{
				items.Add($"+{rows.Count - WhoRows} more");
			}
			lines.AddRange(OperatorCommandParsing.PackLines(items, $"Earned ({rows.Count}): ", ", ", LineLength));
			host.ReplyLines(caller, lines);
		}

		/// <summary><c>faction relation &lt;a&gt; &lt;b&gt;</c>: the derived relation, and each one's strongest allies and enemies.</summary>
		private static void Relation(IOperatorCommandHost host, IPlayerCharacter caller, string text, string command)
		{
			if (FactionRelations.All.Count == 0)
			{
				host.Reply(caller, "No factions are loaded on this server.");
				return;
			}
			if (!SplitTwoNames(text, IsUniqueFactionName, out string firstText, out string secondText))
			{
				host.Reply(caller, "Those words split into two factions more than one way. Put a comma between the two names.");
				return;
			}
			if (secondText.Length == 0)
			{
				host.Reply(caller, $"Usage: {command} relation <faction> <faction> (a comma between them if a name is several words).");
				return;
			}
			if (!TryFindFaction(host, caller, firstText, command, out FactionTemplate a) ||
				!TryFindFaction(host, caller, secondText, command, out FactionTemplate b))
			{
				return;
			}

			int score = FactionRelations.Score(a, b);
			var lines = new List<string>
			{
				$"{a.Name} / {b.Name}: {score} {Level(score)}{(ReferenceEquals(a, b) ? " (one faction)" : string.Empty)}.",
			};
			AddStrongest(lines, a);
			if (!ReferenceEquals(a, b))
			{
				AddStrongest(lines, b);
			}
			host.ReplyLines(caller, lines);
		}

		/// <summary>A faction's strongest allies and enemies (<see cref="FactionRelations.StrongestAllies"/>), with their scores.</summary>
		private static void AddStrongest(List<string> lines, FactionTemplate faction)
		{
			lines.AddRange(OperatorCommandParsing.PackLines(Scored(faction, FactionRelations.StrongestAllies(faction)), $"{faction.Name} allies: ", ", ", LineLength));
			lines.AddRange(OperatorCommandParsing.PackLines(Scored(faction, FactionRelations.StrongestEnemies(faction)), $"{faction.Name} enemies: ", ", ", LineLength));
		}

		private static List<string> Scored(FactionTemplate from, IReadOnlyList<FactionTemplate> others)
		{
			var items = new List<string>(others.Count == 0 ? 1 : others.Count);
			foreach (FactionTemplate other in others)
			{
				items.Add($"{other.Name} {FactionRelations.Score(from, other)}");
			}
			if (items.Count == 0)
			{
				items.Add("none");
			}
			return items;
		}

		/// <summary><c>faction list</c>: every loaded faction's name, in the display order.</summary>
		private static void ListFactions(IOperatorCommandHost host, IPlayerCharacter caller)
		{
			IReadOnlyList<FactionTemplate> all = FactionRelations.All;
			if (all.Count == 0)
			{
				host.Reply(caller, "No factions are loaded on this server.");
				return;
			}
			var names = new List<string>(Math.Min(all.Count, MaxListed) + 1);
			for (int i = 0; i < all.Count && i < MaxListed; ++i)
			{
				names.Add(all[i].Name);
			}
			if (all.Count > MaxListed)
			{
				names.Add($"+{all.Count - MaxListed} more");
			}
			host.ReplyLines(caller, OperatorCommandParsing.PackLines(names, $"Factions ({all.Count}): ", ", ", LineLength));
		}

		#endregion

		#region Changes

		/// <summary><c>faction set</c> / <c>faction add</c>: through the controller, so the change is saved and sent.</summary>
		private static void Change(IOperatorCommandHost host, IPlayerCharacter caller, ICharacter target, IFactionStandings standings,
			string text, string command, bool absolute)
		{
			string verb = absolute ? "set" : "add";
			if (!TrySplitAmount(text, out string name, out long amount))
			{
				host.Reply(caller, $"Usage: {command} {verb} <faction> <{(absolute ? "value" : "delta")}>.");
				return;
			}
			if (!TryFindFaction(host, caller, name, command, out FactionTemplate faction))
			{
				return;
			}

			int before = standings.GetStanding(faction);
			bool clamped;
			if (absolute)
			{
				int value = ClampStanding(amount, out clamped);
				standings.SetFaction(faction.ID, value);
			}
			else
			{
				int delta = (int)Math.Max(-MaxDelta, Math.Min(MaxDelta, amount));
				if (delta == 0)
				{
					host.Reply(caller, "Nothing to add.");
					return;
				}
				standings.Add(faction, delta);
				clamped = before + (long)delta != standings.GetStanding(faction);
			}
			int after = standings.GetStanding(faction);

			Log.Warning("FactionOperatorCommands",
				$"Administrator '{caller.Account}' {(absolute ? "set" : "moved")} '{NameOf(target)}' (id {target.ID}) standing with {faction.Name} from {before} to {after}.");
			host.Reply(caller, $"{NameOf(target)} with {faction.Name}: {before} to {after} {Level(after)}" +
				(clamped ? $" (held to {FactionTemplate.Minimum}..{FactionTemplate.Maximum})." : "."));
		}

		/// <summary>
		/// <c>faction reset [name]</c>: earned standings back to what the baseline faction's relations give. The rows stay,
		/// holding the derived value: the controller has no way to drop one, and a dropped row would come back from the
		/// database at the next login.
		/// </summary>
		private static void Reset(IOperatorCommandHost host, IPlayerCharacter caller, ICharacter target, IFactionStandings standings,
			string text, string command)
		{
			FactionTemplate baseline = standings.BaselineFaction;
			if (!string.IsNullOrWhiteSpace(text))
			{
				if (!TryFindFaction(host, caller, text, command, out FactionTemplate faction))
				{
					return;
				}
				int derived = FactionRelations.BaselineStanding(baseline, faction);
				if (!standings.Factions.ContainsKey(faction.ID) && !TryGetGroup(standings, faction, out _))
				{
					host.Reply(caller, $"{NameOf(target)} has earned nothing with {faction.Name}; it is derived ({derived}).");
					return;
				}
				int before = standings.GetStanding(faction);
				if (before != derived)
				{
					standings.SetFaction(faction.ID, derived);
				}
				Log.Warning("FactionOperatorCommands",
					$"Administrator '{caller.Account}' reset '{NameOf(target)}' (id {target.ID}) standing with {faction.Name} from {before} to {derived}.");
				host.Reply(caller, $"{NameOf(target)} with {faction.Name}: {before} to {derived} {Level(derived)} (derived).");
				return;
			}

			// The whole groups first: the rows are set to what is derived with nothing on top.
			int groups = 0;
			if (standings.GroupStandings != null)
			{
				foreach (FactionGroupStanding group in new List<FactionGroupStanding>(standings.GroupStandings.Values))
				{
					if (group.Value != 0 || group.Pending != 0)
					{
						standings.SetGroupStanding(group.Group, 0);
						++groups;
					}
				}
			}

			// Keys first: SetFaction writes into the rows being walked.
			var ids = new List<int>(standings.Factions.Keys);
			int changed = 0;
			foreach (int id in ids)
			{
				if (!standings.Factions.TryGetValue(id, out Faction row) || row?.Template == null)
				{
					continue;
				}
				int derived = FactionRelations.BaselineStanding(baseline, row.Template);
				if (row.Value != derived)
				{
					standings.SetFaction(id, derived);
					++changed;
				}
			}
			Log.Warning("FactionOperatorCommands",
				$"Administrator '{caller.Account}' reset {changed} standings and {groups} groups of '{NameOf(target)}' (id {target.ID}) to derived.");
			host.Reply(caller, ids.Count == 0 && groups == 0
				? $"{NameOf(target)} has earned nothing; every standing is derived."
				: $"{NameOf(target)}: {changed} of {ids.Count} earned standings set back to derived{(groups > 0 ? $", {groups} whole groups cleared" : string.Empty)}.");
		}

		/// <summary>What kills have done to the character's name with the faction's group, when they have done anything.</summary>
		private static bool TryGetGroup(IFactionStandings standings, FactionTemplate faction, out FactionGroupStanding group)
		{
			group = null;
			return standings.GroupStandings != null && faction.Kin != null &&
				standings.GroupStandings.TryGetValue(faction.Kin.ID, out group) && (group.Value != 0 || group.Pending != 0);
		}

		#endregion

		#region Names and numbers

		/// <summary>How a typed name matched a list of names.</summary>
		public enum NameMatch
		{
			/// <summary>Nothing matched.</summary>
			None,

			/// <summary>Exactly one matched; it is the only candidate.</summary>
			Unique,

			/// <summary>Several matched at the best tier; they are the candidates.</summary>
			Ambiguous,
		}

		/// <summary>
		/// Matches a typed name against <paramref name="items"/>, case-insensitively and ignoring extra spaces and
		/// surrounding quotes: an exact name first, else the start of a name, else the start of any later word of a name
		/// ("horde" for "Orc Horde"). The first tier with a match decides.
		/// </summary>
		/// <param name="items">What to match against.</param>
		/// <param name="nameOf">An item's name.</param>
		/// <param name="typed">The typed text.</param>
		/// <param name="candidates">Cleared, then filled with the matches of the deciding tier.</param>
		public static NameMatch MatchName<T>(IReadOnlyList<T> items, Func<T, string> nameOf, string typed, List<T> candidates)
		{
			candidates.Clear();
			string wanted = Normalise(typed);
			if (wanted.Length == 0 || items == null)
			{
				return NameMatch.None;
			}
			for (int tier = 0; tier < 3; ++tier)
			{
				for (int i = 0; i < items.Count; ++i)
				{
					string name = Normalise(nameOf(items[i]));
					if (name.Length > 0 && Matches(name, wanted, tier))
					{
						candidates.Add(items[i]);
					}
				}
				if (candidates.Count > 0)
				{
					return candidates.Count == 1 ? NameMatch.Unique : NameMatch.Ambiguous;
				}
			}
			return NameMatch.None;
		}

		private static bool Matches(string name, string wanted, int tier)
		{
			switch (tier)
			{
				case 0:
					return string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase);
				case 1:
					return name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase);
				default:
					for (int space = name.IndexOf(' '); space >= 0; space = name.IndexOf(' ', space + 1))
					{
						if (name.Length - (space + 1) >= wanted.Length &&
							string.Compare(name, space + 1, wanted, 0, wanted.Length, StringComparison.OrdinalIgnoreCase) == 0)
						{
							return true;
						}
					}
					return false;
			}
		}

		/// <summary>The text trimmed, without surrounding double quotes, its words joined by single spaces.</summary>
		public static string Normalise(string text)
		{
			text = (text ?? string.Empty).Trim().Trim('"');
			return string.Join(" ", text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
		}

		/// <summary>
		/// Splits text naming two things whose names may be several words: at a comma if there is one; after a quoted first
		/// name if it starts with one; else at the one word boundary where both sides are names (<paramref name="isUniqueName"/>).
		/// When no boundary works, the first word and the rest, so the lookup can say which one is unknown.
		/// </summary>
		/// <param name="text">The text, such as <c>kingdom of men orc horde</c>.</param>
		/// <param name="isUniqueName">Whether some words name exactly one thing.</param>
		/// <param name="first">The first name's text.</param>
		/// <param name="second">The second name's text; empty when only one word was given.</param>
		/// <returns>False when the words split into two names more than one way.</returns>
		public static bool SplitTwoNames(string text, Func<string, bool> isUniqueName, out string first, out string second)
		{
			text = (text ?? string.Empty).Trim();
			int comma = text.IndexOf(',');
			if (comma >= 0)
			{
				first = Normalise(text.Substring(0, comma));
				second = Normalise(text.Substring(comma + 1));
				return true;
			}
			if (text.Length > 1 && text[0] == '"')
			{
				int close = text.IndexOf('"', 1);
				if (close > 0)
				{
					first = Normalise(text.Substring(1, close - 1));
					second = Normalise(text.Substring(close + 1));
					return true;
				}
			}

			string[] words = Normalise(text).Split(' ');
			first = string.Empty;
			second = string.Empty;
			int splits = 0;
			for (int k = 1; k < words.Length; ++k)
			{
				string left = string.Join(" ", words, 0, k);
				string right = string.Join(" ", words, k, words.Length - k);
				if (isUniqueName(left) && isUniqueName(right))
				{
					if (++splits > 1)
					{
						return false;
					}
					first = left;
					second = right;
				}
			}
			if (splits == 0)
			{
				first = OperatorCommandParsing.SplitFirstWord(text, out second);
				first = Normalise(first);
				second = Normalise(second);
			}
			return true;
		}

		/// <summary>
		/// Splits a name and a whole number, the number last (<c>orc horde 5000</c>) or first (<c>-300 orc horde</c>).
		/// </summary>
		/// <returns>False when there is no number at either end, or no name beside it.</returns>
		public static bool TrySplitAmount(string text, out string name, out long amount)
		{
			name = string.Empty;
			amount = 0;
			string[] words = Normalise(text).Split(' ');
			if (words.Length < 2)
			{
				return false;
			}
			if (TryParseWhole(words[words.Length - 1], out amount))
			{
				name = string.Join(" ", words, 0, words.Length - 1);
				return true;
			}
			if (TryParseWhole(words[0], out amount))
			{
				name = string.Join(" ", words, 1, words.Length - 1);
				return true;
			}
			return false;
		}

		private static bool TryParseWhole(string word, out long value)
		{
			return long.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
		}

		/// <summary>A standing within <see cref="FactionTemplate.Minimum"/>..<see cref="FactionTemplate.Maximum"/>.</summary>
		public static int ClampStanding(long value, out bool clamped)
		{
			long held = Math.Max(FactionTemplate.Minimum, Math.Min(FactionTemplate.Maximum, value));
			clamped = held != value;
			return (int)held;
		}

		private static bool IsUniqueFactionName(string text)
		{
			return MatchName(FactionRelations.All, f => f.Name, text, new List<FactionTemplate>(2)) == NameMatch.Unique;
		}

		/// <summary>Finds a loaded faction by a typed name (see <see cref="MatchName"/>), answering the caller when it cannot.</summary>
		private static bool TryFindFaction(IOperatorCommandHost host, IPlayerCharacter caller, string typed, string command, out FactionTemplate faction)
		{
			faction = null;
			IReadOnlyList<FactionTemplate> all = FactionRelations.All;
			if (all.Count == 0)
			{
				host.Reply(caller, "No factions are loaded on this server.");
				return false;
			}
			string shown = OperatorCommandParsing.Truncate(Normalise(typed), 32);
			if (shown.Length == 0)
			{
				host.Reply(caller, $"Name a faction. {command} list names them.");
				return false;
			}
			var found = new List<FactionTemplate>(MaxCandidates);
			switch (MatchName(all, f => f.Name, typed, found))
			{
				case NameMatch.Unique:
					faction = found[0];
					return true;
				case NameMatch.Ambiguous:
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
					host.Reply(caller, $"No faction named '{shown}'. {command} list names them.");
					return false;
			}
		}

		private static string Level(int standing)
		{
			return FactionRelations.LevelForScore(standing).ToString();
		}

		private static string Signed(int value)
		{
			return value > 0 ? "+" + value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);
		}

		private static string NameOf(FactionTemplate faction)
		{
			return faction != null ? faction.Name : "none";
		}

		private static string NameOf(ICharacter character)
		{
			return character is IPlayerCharacter player ? player.CharacterName : character?.Name ?? "?";
		}

		#endregion
	}
}
