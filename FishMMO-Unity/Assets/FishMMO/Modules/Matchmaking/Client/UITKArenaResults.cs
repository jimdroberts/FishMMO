using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Nucleus.Managers.Messages;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit arena results screen: who won, the team scores, a pedestal for the three highest
	/// scorers, and every player's line, from <see cref="ArenaResultsBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// The pedestal and the list are ordered by score alone — team and group are not considered —
	/// because the screen is about who did the most, not who won; the banner says who won. Names
	/// arrive through the naming system, so lines show "…" until each name resolves. The screen
	/// closes itself when the server returns everyone to the world, and can be closed early.
	/// </remarks>
	public class UITKArenaResults : UITKCharacterControl
	{
		private const string BANNER_NAME = "results-banner";
		private const string SUBTITLE_NAME = "results-subtitle";
		private const string SCORES_NAME = "results-scores";
		private const string PEDESTAL_NAME = "results-pedestal";
		private const string LIST_NAME = "results-list";
		private const string SCROLL_NAME = "results-scroll";
		private const string RANK_NAME = "results-rank";
		private const string RETURN_NAME = "results-return";
		private const string CLOSE_BUTTON_NAME = "results-close-btn";

		private const string BANNER_WIN_CLASS = "results-banner--win";
		private const string BANNER_LOSS_CLASS = "results-banner--loss";

		protected override UITKPanelLayer Layer => UITKPanelLayer.Popup;

		private Label bannerLabel;
		private Label subtitleLabel;
		private VisualElement scoresRow;
		private VisualElement pedestal;
		private VisualElement list;
		private Label rankLabel;
		private Label returnLabel;

		private ArenaResultsBroadcast results;
		private bool hasResults;
		private float returnAt;

		/// <summary>Name labels awaiting the naming system, by character id.</summary>
		private readonly Dictionary<long, List<Label>> nameLabels = new Dictionary<long, List<Label>>();

		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			bannerLabel = root.Q<Label>(BANNER_NAME);
			subtitleLabel = root.Q<Label>(SUBTITLE_NAME);
			scoresRow = root.Q(SCORES_NAME);
			pedestal = root.Q(PEDESTAL_NAME);
			list = root.Q(LIST_NAME);
			rankLabel = root.Q<Label>(RANK_NAME);
			returnLabel = root.Q<Label>(RETURN_NAME);

			Button close = root.Q<Button>(CLOSE_BUTTON_NAME);
			if (close != null)
			{
				close.clicked += Hide;
			}
		}

		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<ArenaResultsBroadcast>(OnClientArenaResultsBroadcastReceived);
		}

		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<ArenaResultsBroadcast>(OnClientArenaResultsBroadcastReceived);
		}

		private void OnClientArenaResultsBroadcastReceived(in MessageContext context, ArenaResultsBroadcast msg)
		{
			if (Character == null)
			{
				return;
			}

			results = msg;
			hasResults = true;

			ArenaTemplate template = msg.ArenaTemplateID != 0 ? ArenaTemplate.Get<ArenaTemplate>(msg.ArenaTemplateID) : null;
			returnAt = Time.unscaledTime + ResultsSeconds(template);

			ArenaClientEvents.RaiseMatchEnded(msg);

			if (template?.MatchEndTriggers != null && template.MatchEndTriggers.Count > 0)
			{
				Trigger.InvokeAll(template.MatchEndTriggers, new ArenaEventData(Character, ArenaCuePhase.Ended, 0, MyTeam(), msg.WinnerTeam));
			}

			// The scroll position persists with the tree; a new match's results open at the top.
			ScrollView scroll = Root?.Q<ScrollView>(SCROLL_NAME);
			if (scroll != null)
			{
				scroll.scrollOffset = Vector2.zero;
			}

			if (!Visible)
			{
				Show();
				return;
			}
			ApplyResults();
		}

		protected override void OnAfterShow()
		{
			ApplyResults();
		}

		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyResults();
		}

		private void ApplyResults()
		{
			if (!hasResults)
			{
				return;
			}

			nameLabels.Clear();
			ArenaTemplate template = results.ArenaTemplateID != 0 ? ArenaTemplate.Get<ArenaTemplate>(results.ArenaTemplateID) : null;

			if (bannerLabel != null)
			{
				bannerLabel.RemoveFromClassList(BANNER_WIN_CLASS);
				bannerLabel.RemoveFromClassList(BANNER_LOSS_CLASS);
				if (results.WinnerTeam < 0)
				{
					bannerLabel.text = "DRAW";
				}
				else if (results.WinnerTeam == MyTeam())
				{
					bannerLabel.text = "VICTORY";
					bannerLabel.AddToClassList(BANNER_WIN_CLASS);
				}
				else
				{
					bannerLabel.text = "DEFEAT";
					bannerLabel.AddToClassList(BANNER_LOSS_CLASS);
				}
			}

			if (subtitleLabel != null)
			{
				subtitleLabel.text = template != null
					? $"{template.ResolvedDisplayName} · {template.GetFormatName(results.Format)} · {ArenaTemplate.DescribeMode(template.Mode)}"
					: "Arena";
			}

			if (scoresRow != null)
			{
				scoresRow.Clear();
				if (results.TeamScores != null)
				{
					for (int t = 0; t < results.TeamScores.Length; ++t)
					{
						Label score = new Label((t == results.WinnerTeam ? "Winner · " : string.Empty) + $"Team {t + 1}  {results.TeamScores[t]}");
						score.AddToClassList("fish-badge");
						score.AddToClassList("results-score");
						ArenaTeamStyle.Apply(score, template != null ? template.GetTeamColor(t) : ArenaTeamColors.Default(t));
						scoresRow.Add(score);
					}
				}
			}

			BuildPedestal();
			BuildList();

			if (rankLabel != null)
			{
				string rank = results.RankDelta == 0
					? "PvP rank unchanged"
					: (results.RankDelta > 0 ? $"PvP rank +{results.RankDelta}" : $"PvP rank {results.RankDelta}");
				if (results.Ranked)
				{
					string delta = results.RatingDelta > 0 ? $"+{results.RatingDelta}" : results.RatingDelta.ToString();
					string placement = results.PlacementGamesRemaining > 0
						? $" · {results.PlacementGamesRemaining} placement {(results.PlacementGamesRemaining == 1 ? "game" : "games")} left"
						: string.Empty;
					rank = $"{rank}   ·   Rating {results.NewRating} ({delta}){placement}";
				}
				rankLabel.text = rank;
			}

			ApplyReturn();
		}

		/// <summary>Three pedestals: second, first, third, as podiums are drawn.</summary>
		private void BuildPedestal()
		{
			if (pedestal == null)
			{
				return;
			}
			pedestal.Clear();

			ArenaTemplate template = results.ArenaTemplateID != 0 ? ArenaTemplate.Get<ArenaTemplate>(results.ArenaTemplateID) : null;
			List<ArenaMemberEntry> placements = results.Placements ?? new List<ArenaMemberEntry>();
			int[] order = { 1, 0, 2 };
			foreach (int index in order)
			{
				if (index >= placements.Count)
				{
					continue;
				}

				ArenaMemberEntry entry = placements[index];
				VisualElement column = new VisualElement();
				column.AddToClassList("results-podium");
				column.AddToClassList($"results-podium--{index + 1}");

				Label name = new Label("...");
				name.AddToClassList("fish-label");
				name.AddToClassList("results-podium__name");
				name.style.color = template != null ? template.GetTeamColor(entry.Team) : ArenaTeamColors.Default(entry.Team);
				if (entry.CharacterID == Character?.ID) name.AddToClassList("fish-text--bold");
				column.Add(name);
				RequestName(entry.CharacterID, name);

				Label score = new Label(entry.Score.ToString());
				score.AddToClassList("fish-label");
				score.AddToClassList("fish-label--numeric");
				score.AddToClassList("results-podium__score");
				column.Add(score);

				VisualElement block = new VisualElement();
				block.AddToClassList("fish-well");
				block.AddToClassList("results-podium__block");
				Label place = new Label(Ordinal(index + 1));
				place.AddToClassList("fish-label--title");
				block.Add(place);
				column.Add(block);

				pedestal.Add(column);
			}
		}

		private void BuildList()
		{
			if (list == null)
			{
				return;
			}
			list.Clear();

			ArenaTemplate template = results.ArenaTemplateID != 0 ? ArenaTemplate.Get<ArenaTemplate>(results.ArenaTemplateID) : null;
			List<ArenaMemberEntry> placements = results.Placements ?? new List<ArenaMemberEntry>();
			for (int i = 0; i < placements.Count; ++i)
			{
				ArenaMemberEntry entry = placements[i];
				VisualElement row = new VisualElement();
				row.AddToClassList("fish-row");
				row.AddToClassList("results-row");
				if (entry.CharacterID == Character?.ID) row.AddToClassList("fish-row--selected");

				Label place = new Label((i + 1).ToString());
				place.AddToClassList("fish-row__meta");
				place.AddToClassList("results-row__place");
				row.Add(place);

				Label name = new Label("...");
				name.AddToClassList("fish-row__name");
				name.AddToClassList("results-row__name");
				row.Add(name);
				RequestName(entry.CharacterID, name);

				Label team = new Label($"T{entry.Team + 1}");
				team.AddToClassList("fish-row__meta");
				team.AddToClassList("results-row__team");
				team.style.color = template != null ? template.GetTeamColor(entry.Team) : ArenaTeamColors.Default(entry.Team);
				row.Add(team);

				Label kd = new Label($"{entry.Kills} / {entry.Deaths}");
				kd.AddToClassList("fish-row__value");
				kd.AddToClassList("results-row__kd");
				row.Add(kd);

				Label score = new Label(entry.Score.ToString());
				score.AddToClassList("fish-row__value");
				score.AddToClassList("results-row__score");
				row.Add(score);

				list.Add(row);
			}
		}

		/// <summary>Seconds the server keeps this screen up before it returns everyone to the world.</summary>
		/// <remarks>
		/// <b>Not sent.</b> The server times the return as
		/// <c>Math.Max(3, ArenaTemplate.ResultsSeconds)</c>, and falls back to fifteen seconds for a
		/// match with no template — both authored, both reproduced here, so the countdown drawn is
		/// the one the server is actually running rather than a number repeated on the wire.
		/// </remarks>
		private static int ResultsSeconds(ArenaTemplate template)
		{
			return template != null ? Mathf.Max(3, template.ResultsSeconds) : 15;
		}

		/// <summary>The local character's team, read out of the placement rows.</summary>
		/// <remarks>
		/// <b>Not sent.</b> Every seat that receives a result is a seat that finished the match, and
		/// a finished seat has a row in <see cref="ArenaResultsBroadcast.Placements"/> carrying its
		/// character id and its team — so the recipient's own team is already in the message. -1
		/// when there is no row, which draws the same DEFEAT banner a losing team does.
		/// </remarks>
		private int MyTeam()
		{
			if (Character == null || results.Placements == null)
			{
				return -1;
			}
			foreach (ArenaMemberEntry entry in results.Placements)
			{
				if (entry.CharacterID == Character.ID)
				{
					return entry.Team;
				}
			}
			return -1;
		}

		private void RequestName(long characterID, Label label)
		{
			if (!nameLabels.TryGetValue(characterID, out List<Label> labels))
			{
				labels = new List<Label>(2);
				nameLabels[characterID] = labels;
			}
			labels.Add(label);

			ClientNamingSystem.SetName(NamingSystemType.CharacterName, characterID, name =>
			{
				if (nameLabels.TryGetValue(characterID, out List<Label> targets))
				{
					foreach (Label target in targets)
					{
						target.text = string.IsNullOrWhiteSpace(name) ? "Unknown" : name;
					}
				}
			});
		}

		private static string Ordinal(int place)
		{
			switch (place)
			{
				case 1: return "1st";
				case 2: return "2nd";
				case 3: return "3rd";
				default: return place + "th";
			}
		}

		private void ApplyReturn()
		{
			if (returnLabel == null)
			{
				return;
			}
			int seconds = Mathf.Max(0, Mathf.CeilToInt(returnAt - Time.unscaledTime));
			returnLabel.text = $"Returning to the world in {seconds}s";
		}

		protected override void OnTick()
		{
			if (!Visible || !hasResults)
			{
				return;
			}
			ApplyReturn();
			if (Time.unscaledTime >= returnAt + 2.0f)
			{
				// The server has taken everyone home; if this screen is still up, it is stale.
				Hide();
			}
		}

		public override void OnPostUnsetCharacter()
		{
			base.OnPostUnsetCharacter();
			hasResults = false;
			nameLabels.Clear();
			Hide();
		}
	}
}
