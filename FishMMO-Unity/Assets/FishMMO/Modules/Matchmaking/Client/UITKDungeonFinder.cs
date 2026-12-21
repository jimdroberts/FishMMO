using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Nucleus.Managers.Messages;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit dungeon finder: describes a dungeon, offers its difficulties, lists the runs
	/// currently open at the chosen one, and lets the player join one or start their own.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The panel holds no authority.</b> It draws what the server told it and every control it
	/// offers is a request the server re-validates from scratch — which difficulties exist, whether
	/// a run may be joined, whether the player is allowed to open another. Nothing here is a
	/// permission; a drawn button is at most a prediction that a request will be accepted.
	/// </para>
	/// <para>
	/// <b>It never polls.</b> A list is asked for when the panel opens, when the difficulty tab
	/// changes, and when Refresh is pressed, and at no other time. A finder that refreshed on a
	/// timer would turn every open panel on the shard into standing database load for a list
	/// nobody is necessarily reading.
	/// </para>
	/// <para>
	/// <b>It is also the group finder's window.</b> Find Group queues the player for the selected
	/// difficulty and the panel stays open, showing the wait in a strip above the list while
	/// everything else keeps working — browsing, Refresh, Join and Open are all still there.
	/// Closing the panel leaves the queue, and the server drops a waiter who walks away from the
	/// entrance, so a player is only ever moved into a dungeon they are standing at with the
	/// window open. The wait is drawn from <see cref="GroupFinderStatusBroadcast"/> alone; the
	/// panel never assumes it is queued because a button was pressed.
	/// </para>
	/// </remarks>
	public class UITKDungeonFinder : UITKCharacterControl
	{
		private const string SUBTITLE_NAME = "dungeonfinder-subtitle";
		private const string IMAGE_NAME = "dungeonfinder-image";
		private const string IMAGE_LABEL_NAME = "dungeonfinder-image-label";
		private const string DUNGEON_NAME_NAME = "dungeonfinder-name";
		private const string DESCRIPTION_NAME = "dungeonfinder-description";
		private const string TABS_NAME = "dungeonfinder-tabs";
		private const string RULES_NAME = "dungeonfinder-rules";
		private const string RULES_TEXT_NAME = "dungeonfinder-rules-text";
		private const string LIST_NAME = "dungeonfinder-list";
		private const string STATUS_NAME = "dungeonfinder-status";
		private const string PUBLIC_TOGGLE_NAME = "dungeonfinder-public";
		private const string QUEUE_NAME = "dungeonfinder-queue";
		private const string QUEUE_TEXT_NAME = "dungeonfinder-queue-text";
		private const string REFRESH_BUTTON_NAME = "dungeonfinder-refresh-btn";
		private const string FIND_GROUP_BUTTON_NAME = "dungeonfinder-findgroup-btn";
		private const string START_BUTTON_NAME = "dungeonfinder-start-btn";
		private const string CLOSE_BUTTON_NAME = "dungeonfinder-close-btn";

		private const string TAB_CLASS = "fish-tab";
		private const string TAB_LAYOUT_CLASS = "dungeonfinder-tab";
		private const string TAB_ACTIVE_CLASS = "fish-tab--active";
		private const string TABS_SINGLE_CLASS = "dungeonfinder-tabs--single";
		private const string RULES_EMPTY_CLASS = "dungeonfinder-rules--empty";
		private const string ROW_CLASS = "fish-row";
		private const string ROW_LAYOUT_CLASS = "dungeonfinder-row";
		private const string ROW_OWN_CLASS = "dungeonfinder-row--own";
		private const string QUEUE_HIDDEN_CLASS = "dungeonfinder-queue--hidden";
		private const string QUEUE_MATCHED_CLASS = "dungeonfinder-queue--matched";

		/// <summary>Draw order tier for this panel. See <see cref="UITKPanelLayer"/>.</summary>
		protected override UITKPanelLayer Layer => UITKPanelLayer.Window;

		/// <summary>
		/// How long the panel disables Refresh after asking for a list.
		/// </summary>
		/// <remarks>
		/// Matched to the server's own debounce on the same request, so a player pressing the
		/// button as fast as they can is stopped by a greyed-out control rather than by a silent
		/// refusal. The server's limit is the one that is enforced; this one exists so it is never
		/// reached in ordinary use.
		/// </remarks>
		private const float RefreshCooldownSeconds = 2.0f;

		/// <summary>
		/// How long the panel waits for a list before saying the request went unanswered.
		/// </summary>
		private const float RequestTimeoutSeconds = 8.0f;

		/// <summary>
		/// How long Find Group / Leave Queue stays disabled after being pressed, so a slow reply is
		/// not met with a second request the server's ingress guard would drop.
		/// </summary>
		private const float FindGroupCooldownSeconds = 2.0f;

		private Label subtitleLabel;
		private VisualElement dungeonImage;
		private Label imagePlaceholderLabel;
		private Label dungeonNameLabel;
		private Label descriptionLabel;
		private VisualElement tabStrip;
		private VisualElement rulesBox;
		private Label rulesLabel;
		private VisualElement listContainer;
		private Label statusLabel;
		private Toggle publicToggle;
		private VisualElement queueBox;
		private Label queueLabel;
		private Button refreshButton;
		private Button findGroupButton;
		private Button startButton;

		/// <summary>Entrance the panel is currently describing. 0 when it has none.</summary>
		private long currentInteractableID;

		/// <summary>Dungeon template resolved from the open message, or null when unset.</summary>
		private DungeonTemplate currentTemplate;

		/// <summary>Difficulty tab currently selected.</summary>
		private int selectedDifficulty;

		/// <summary>Instances last received, for the difficulty in <see cref="listedDifficulty"/>.</summary>
		private readonly List<DungeonInstanceEntry> listedInstances = new List<DungeonInstanceEntry>();

		/// <summary>Difficulty the list in <see cref="listedInstances"/> belongs to.</summary>
		private int listedDifficulty = -1;

		/// <summary>True while a list request is outstanding.</summary>
		private bool awaitingList;

		/// <summary>Unscaled time at which an outstanding request is given up on.</summary>
		private float requestTimeoutAt;

		/// <summary>Unscaled time before which Refresh stays disabled.</summary>
		private float refreshAllowedAt;

		/// <summary>Message shown in place of the list, when there is one.</summary>
		private string statusText;

		/// <summary>
		/// The server's last word on the group finder queue. Default when not queued.
		/// </summary>
		/// <remarks>
		/// Server state mirrored, never inferred: it is set only from
		/// <see cref="GroupFinderStatusBroadcast"/>, so a refused request never leaves the panel
		/// claiming to be queued, and a match that arrives from another server's pump is shown
		/// the moment this server relays it.
		/// </remarks>
		private GroupFinderStatusBroadcast queueStatus;

		/// <summary>Whether the server says this character is in the group finder queue.</summary>
		private bool IsQueued => queueStatus.State != GroupFinderState.None;

		/// <summary>Unscaled time before which Find Group / Leave Queue stays disabled.</summary>
		private float findGroupAllowedAt;

		/// <summary>
		/// Queries the elements and wires the controls that do not depend on a dungeon.
		/// </summary>
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}

			subtitleLabel = root.Q<Label>(SUBTITLE_NAME);
			dungeonImage = root.Q(IMAGE_NAME);
			imagePlaceholderLabel = root.Q<Label>(IMAGE_LABEL_NAME);
			dungeonNameLabel = root.Q<Label>(DUNGEON_NAME_NAME);
			descriptionLabel = root.Q<Label>(DESCRIPTION_NAME);
			tabStrip = root.Q(TABS_NAME);
			rulesBox = root.Q(RULES_NAME);
			rulesLabel = root.Q<Label>(RULES_TEXT_NAME);
			listContainer = root.Q(LIST_NAME);
			statusLabel = root.Q<Label>(STATUS_NAME);
			publicToggle = root.Q<Toggle>(PUBLIC_TOGGLE_NAME);
			queueBox = root.Q(QUEUE_NAME);
			queueLabel = root.Q<Label>(QUEUE_TEXT_NAME);

			refreshButton = root.Q<Button>(REFRESH_BUTTON_NAME);
			if (refreshButton != null)
			{
				refreshButton.clicked += OnClick_Refresh;
			}

			findGroupButton = root.Q<Button>(FIND_GROUP_BUTTON_NAME);
			if (findGroupButton != null)
			{
				findGroupButton.clicked += OnClick_FindGroup;
			}

			startButton = root.Q<Button>(START_BUTTON_NAME);
			if (startButton != null)
			{
				startButton.clicked += OnClick_Start;
			}

			Button closeButton = root.Q<Button>(CLOSE_BUTTON_NAME);
			if (closeButton != null)
			{
				closeButton.clicked += Hide;
			}
		}

		/// <summary>
		/// Registers the server's messages when the client is set.
		/// </summary>
		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<DungeonFinderBroadcast>(OnClientDungeonFinderBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<DungeonFinderListResultBroadcast>(OnClientDungeonFinderListResultBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<GroupFinderStatusBroadcast>(OnClientGroupFinderStatusBroadcastReceived);
		}

		/// <summary>
		/// Unregisters the server's messages when the client is unset.
		/// </summary>
		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<DungeonFinderBroadcast>(OnClientDungeonFinderBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<DungeonFinderListResultBroadcast>(OnClientDungeonFinderListResultBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<GroupFinderStatusBroadcast>(OnClientGroupFinderStatusBroadcastReceived);
		}

		/// <summary>
		/// Opens the panel for one dungeon entrance.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The entrance and the dungeon it leads to.</param>
		private void OnClientDungeonFinderBroadcastReceived(in MessageContext context, DungeonFinderBroadcast msg)
		{
			if (Character == null)
			{
				Hide();
				return;
			}

			currentInteractableID = msg.InteractableID;
			currentTemplate = msg.DungeonTemplateID != 0
				? DungeonTemplate.Get<DungeonTemplate>(msg.DungeonTemplateID)
				: null;

			if (msg.DungeonTemplateID != 0 && currentTemplate == null)
			{
				/* The entrance names a template this client cannot resolve — an asset that failed
				 * to load, or a build mismatch. The panel still works: an unconfigured dungeon has
				 * exactly one difficulty and the list below is the server's answer either way. */
				Log.Debug("UITKDungeonFinder", $"Unknown dungeon template {msg.DungeonTemplateID}; showing the dungeon without its description.");
			}

			/* Reset to the first difficulty on every open rather than remembering the last one.
			 *
			 * The panel is opened by walking up to an entrance, and index 2 of one dungeon has
			 * nothing to do with index 2 of another — carrying a selection across would silently
			 * preselect Hardcore at a dungeon whose Hardcore is a different proposition entirely.
			 *
			 * Except while queued. Interacting with the entrance again with the panel already open
			 * re-sends this message, and the tab the player is queued on is the one they want to
			 * keep looking at. A queued player cannot be at a different entrance: the server drops
			 * a waiter who walks away from the one they queued at. */
			if (!IsQueued)
			{
				selectedDifficulty = 0;
				publicToggle?.SetValueWithoutNotify(false);
			}
			ClearList();

			/* Show first, then render: Show() calls OnAfterShow, which does the writing, so a
			 * closed panel renders once rather than twice. */
			Show();

			// Already visible: Show is a no-op and OnAfterShow never ran, so render directly.
			ApplyDungeon();
			RequestList(force: true);
		}

		/// <summary>
		/// Draws the pending dungeon into the tree the player will actually see.
		/// </summary>
		protected override void OnAfterShow()
		{
			ApplyDungeon();
		}

		/// <summary>
		/// Draws the pending dungeon once the tree exists, and again if it is rebuilt.
		/// </summary>
		/// <remarks>
		/// <c>OnAfterShow</c> covers every open; this covers a tree genuinely replaced while the
		/// panel is up. <c>OnAfterStarting</c> alone runs once at startup and would miss every
		/// later open.
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyDungeon();
		}

		/// <summary>
		/// Writes the dungeon's identity, artwork, tabs, rules and list onto the live elements.
		/// </summary>
		private void ApplyDungeon()
		{
			string dungeonName = currentTemplate != null ? currentTemplate.ResolvedDisplayName : null;

			if (subtitleLabel != null)
			{
				subtitleLabel.text = string.IsNullOrEmpty(dungeonName) ? "Select a dungeon" : dungeonName;
			}
			if (dungeonNameLabel != null)
			{
				dungeonNameLabel.text = dungeonName ?? string.Empty;
			}
			if (descriptionLabel != null)
			{
				descriptionLabel.text = currentTemplate != null && !string.IsNullOrWhiteSpace(currentTemplate.Description)
					? currentTemplate.Description
					: string.Empty;
			}

			if (dungeonImage != null)
			{
				Sprite icon = currentTemplate != null ? currentTemplate.Icon : null;

				/* The null case writes an empty background rather than skipping the assignment.
				 * Leaving the previous sprite in place is what made a cleared panel still show the
				 * last dungeon's artwork under a new name, and it also held a reference to that
				 * sprite for as long as the element lived. */
				dungeonImage.style.backgroundImage = icon != null
					? new StyleBackground(icon)
					: new StyleBackground();

				if (imagePlaceholderLabel != null)
				{
					imagePlaceholderLabel.style.display = icon != null ? DisplayStyle.None : DisplayStyle.Flex;
				}
			}

			BuildTabs();
			ApplyRules();
			ApplyQueue();
			ApplyList();
			ApplyControls();
		}

		/// <summary>
		/// Writes the group finder's state into the strip above the list, or hides the strip.
		/// </summary>
		/// <remarks>
		/// The strip is the whole of the queue's UI. It says what is being waited for, how far
		/// along the wait is, and the two conditions for staying in it — stay at the entrance,
		/// keep the window open — because both are enforced by the server and a player who did not
		/// know would experience them as being thrown out of line for no reason.
		/// </remarks>
		private void ApplyQueue()
		{
			if (queueBox == null || queueLabel == null)
			{
				return;
			}

			if (!IsQueued)
			{
				queueBox.AddToClassList(QUEUE_HIDDEN_CLASS);
				queueBox.RemoveFromClassList(QUEUE_MATCHED_CLASS);
				queueLabel.text = string.Empty;
				return;
			}

			queueBox.RemoveFromClassList(QUEUE_HIDDEN_CLASS);

			bool matched = queueStatus.State == GroupFinderState.Matched;
			if (matched)
			{
				queueBox.AddToClassList(QUEUE_MATCHED_CLASS);
				queueLabel.text = "Group found! Entering the dungeon...";
				return;
			}

			queueBox.RemoveFromClassList(QUEUE_MATCHED_CLASS);

			string what = DescribeQueuedDungeon();
			string progress = queueStatus.GroupSize > 0
				? $" - {Mathf.Clamp(queueStatus.WaitingCount, 0, queueStatus.GroupSize)}/{queueStatus.GroupSize} ready"
				: string.Empty;
			queueLabel.text = $"Finding a group for {what}{progress}.\nStay at the entrance and keep this window open, or you will leave the queue.";
		}

		/// <summary>
		/// Names the dungeon and difficulty being waited for, from the template when it resolves.
		/// </summary>
		private string DescribeQueuedDungeon()
		{
			DungeonTemplate template = queueStatus.DungeonTemplateID != 0
				? DungeonTemplate.Get<DungeonTemplate>(queueStatus.DungeonTemplateID)
				: null;

			/* The scene name used to travel beside the template id as a fallback name. It was the
			 * template's own authored DungeonSceneName, so a client that cannot resolve the
			 * template cannot have been shipped the scene either — the generic word is the honest
			 * answer, and the string is off the wire. */
			string name = template != null ? template.ResolvedDisplayName : "this dungeon";

			if (template != null && template.DifficultyCount > 1)
			{
				string difficulty = template.GetDifficultyName(queueStatus.Difficulty);
				if (!string.IsNullOrEmpty(difficulty))
				{
					return $"{name} ({difficulty})";
				}
			}

			return name;
		}

		/// <summary>
		/// Rebuilds the difficulty tabs from the dungeon's own list.
		/// </summary>
		/// <remarks>
		/// One tab per declared difficulty, in the dungeon's order, and no tabs at all when a
		/// dungeon offers a single way to play it — a lone tab is a control that cannot be used
		/// and reads as though something failed to load.
		/// </remarks>
		private void BuildTabs()
		{
			if (tabStrip == null)
			{
				return;
			}

			tabStrip.Clear();

			int count = currentTemplate != null ? currentTemplate.DifficultyCount : 1;
			if (count < 2)
			{
				tabStrip.AddToClassList(TABS_SINGLE_CLASS);
				return;
			}

			tabStrip.RemoveFromClassList(TABS_SINGLE_CLASS);

			for (int i = 0; i < count; ++i)
			{
				int difficulty = i;
				Button tab = new Button(() => OnClick_Difficulty(difficulty))
				{
					text = currentTemplate.GetDifficultyName(i),
				};
				tab.AddToClassList(TAB_CLASS);
				tab.AddToClassList(TAB_LAYOUT_CLASS);
				if (i == selectedDifficulty)
				{
					tab.AddToClassList(TAB_ACTIVE_CLASS);
				}
				tabStrip.Add(tab);
			}
		}

		/// <summary>
		/// Writes the selected difficulty's rules into the panel.
		/// </summary>
		/// <remarks>
		/// Generated from the difficulty's own values rather than from a hand-written blurb, so
		/// the panel can never describe a ruleset the server is not enforcing. A difficulty that
		/// changes nothing produces no text and the box is hidden — an empty well headed "rules"
		/// invites the player to look for something that is not there.
		/// </remarks>
		private void ApplyRules()
		{
			if (rulesBox == null || rulesLabel == null)
			{
				return;
			}

			string text = string.Empty;
			if (currentTemplate != null)
			{
				DungeonDifficultyDefinition difficulty = currentTemplate.GetDifficulty(selectedDifficulty);
				if (difficulty != null)
				{
					string summary = difficulty.BuildRulesSummary();
					string flavour = difficulty.Description;

					if (!string.IsNullOrWhiteSpace(flavour) && !string.IsNullOrEmpty(summary))
					{
						text = flavour.Trim() + "\n\n" + summary;
					}
					else if (!string.IsNullOrWhiteSpace(flavour))
					{
						text = flavour.Trim();
					}
					else
					{
						text = summary;
					}
				}
			}

			rulesLabel.text = text;
			if (string.IsNullOrEmpty(text))
			{
				rulesBox.AddToClassList(RULES_EMPTY_CLASS);
			}
			else
			{
				rulesBox.RemoveFromClassList(RULES_EMPTY_CLASS);
			}
		}

		/// <summary>
		/// Rebuilds the instance rows from the last list the server sent.
		/// </summary>
		private void ApplyList()
		{
			if (listContainer == null)
			{
				return;
			}

			listContainer.Clear();

			bool listMatchesTab = listedDifficulty == selectedDifficulty;

			if (listMatchesTab)
			{
				for (int i = 0; i < listedInstances.Count; ++i)
				{
					listContainer.Add(BuildRow(listedInstances[i]));
				}
			}

			if (statusLabel != null)
			{
				string text = ResolveStatusText(listMatchesTab);
				statusLabel.text = text ?? string.Empty;
				statusLabel.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
			}
		}

		/// <summary>
		/// What to show in place of the list, or null when the rows speak for themselves.
		/// </summary>
		private string ResolveStatusText(bool listMatchesTab)
		{
			if (awaitingList)
			{
				return "Looking for open dungeons...";
			}

			if (!listMatchesTab)
			{
				return "Press Refresh to see what is open.";
			}

			if (!string.IsNullOrEmpty(statusText))
			{
				return statusText;
			}

			return listedInstances.Count > 0
				? null
				: "No one has this dungeon open. Start one and others can join you.";
		}

		/// <summary>
		/// Builds one instance row.
		/// </summary>
		/// <remarks>
		/// The Join control is drawn for every listed run, including one that is still loading:
		/// the server queues a joiner into a loading instance rather than refusing them, and the
		/// window in which a run is loading is exactly when a straggler is most likely to be
		/// looking for it.
		/// </remarks>
		private VisualElement BuildRow(DungeonInstanceEntry entry)
		{
			VisualElement row = new VisualElement();
			row.AddToClassList(ROW_CLASS);
			row.AddToClassList(ROW_LAYOUT_CLASS);
			if (entry.IsOwnParty)
			{
				row.AddToClassList(ROW_OWN_CLASS);
			}

			Label leader = new Label(string.IsNullOrEmpty(entry.LeaderName)
				? "An unnamed group"
				: entry.LeaderName + "'s group");
			leader.AddToClassList("fish-row__name");
			leader.AddToClassList("dungeonfinder-row__leader");
			row.Add(leader);

			Label size = new Label(entry.MaxMembers > 0
				? $"{entry.MemberCount}/{entry.MaxMembers}"
				: entry.MemberCount.ToString());
			size.AddToClassList("fish-row__value");
			size.AddToClassList("dungeonfinder-row__size");
			row.Add(size);

			Label status = new Label(entry.IsLoading ? "Loading" : "Open");
			status.AddToClassList("fish-row__meta");
			status.AddToClassList("dungeonfinder-row__status");
			row.Add(status);

			long instanceID = entry.InstanceID;
			Button join = new Button(() => OnClick_Join(instanceID))
			{
				text = entry.IsOwnParty ? "Enter" : "Join",
			};
			join.AddToClassList("fish-button");
			join.AddToClassList("dungeonfinder-row__action");
			// Once a group has formed the transfer is coming; a second one would race it.
			join.SetEnabled(queueStatus.State != GroupFinderState.Matched);
			row.Add(join);

			return row;
		}

		/// <summary>
		/// Enables or disables the footer controls for the panel's current state.
		/// </summary>
		private void ApplyControls()
		{
			if (refreshButton != null)
			{
				refreshButton.SetEnabled(!awaitingList && Time.unscaledTime >= refreshAllowedAt);
			}

			bool matched = queueStatus.State == GroupFinderState.Matched;

			if (startButton != null)
			{
				// Once a group has formed the transfer is coming; opening a run would race it.
				startButton.SetEnabled(currentInteractableID != 0 && !matched);
			}

			if (findGroupButton != null)
			{
				/* One button, two jobs: it queues, and while queued it leaves. Disabled once the
				 * group has formed, because leaving is no longer possible — the server would
				 * refuse it — and disabled for a moment after each press so a slow reply is not
				 * met with a duplicate the server's ingress guard would drop. */
				findGroupButton.text = IsQueued ? "Leave Queue" : "Find Group";

				bool cooledDown = Time.unscaledTime >= findGroupAllowedAt;
				bool usable = IsQueued
					? !matched
					: currentInteractableID != 0 && IsGroupFinderOffered();
				findGroupButton.SetEnabled(cooledDown && usable);
			}

			if (publicToggle != null)
			{
				publicToggle.SetEnabled(currentInteractableID != 0 && !matched);
			}
		}

		/// <summary>
		/// Re-enables Refresh once its cooldown expires, and gives up on a request that went
		/// unanswered.
		/// </summary>
		/// <remarks>
		/// The timeout is what stops an unanswered request leaving the panel saying "Looking for
		/// open dungeons…" for as long as it stays open. Every server exit does reply, so reaching
		/// this means a dropped message or a disconnect — and in both cases the honest thing is to
		/// hand the player Refresh back rather than a spinner that will never stop.
		/// </remarks>
		protected override void OnTick()
		{
			if (!Visible)
			{
				return;
			}

			if (awaitingList && Time.unscaledTime >= requestTimeoutAt)
			{
				awaitingList = false;
				statusText = "The dungeon list did not arrive. Try Refresh.";
				ApplyList();
			}

			// Also re-enables Find Group / Leave Queue once its cooldown expires.
			ApplyControls();
		}

		/// <summary>
		/// Switches difficulty tab and asks for that difficulty's list.
		/// </summary>
		/// <remarks>
		/// The list is requested per difficulty rather than fetched wholesale, which is why the
		/// tabs exist at all: a shard may have many open runs of a popular dungeon and only the
		/// ones at the difficulty being looked at are worth sending.
		/// </remarks>
		private void OnClick_Difficulty(int difficulty)
		{
			if (difficulty == selectedDifficulty)
			{
				return;
			}

			selectedDifficulty = difficulty;

			/* The rows on screen belong to the previous tab, and leaving them under the new one
			 * would offer runs at a difficulty the player did not choose. Cleared immediately;
			 * ApplyList then says to press Refresh until an answer for this tab arrives. */
			listedInstances.Clear();
			listedDifficulty = -1;
			statusText = null;

			BuildTabs();
			ApplyRules();
			ApplyList();
			RequestList(force: false);
		}

		/// <summary>
		/// Asks the server for the current difficulty's list.
		/// </summary>
		/// <param name="force">
		/// True to bypass the panel's own cooldown, for the request that accompanies an open or a
		/// tab change. Those are not repeatable by holding a button down, and making the player
		/// wait out a cooldown they did not cause would leave a panel that opened empty.
		/// </param>
		private void RequestList(bool force)
		{
			if (currentInteractableID == 0 || awaitingList)
			{
				return;
			}

			if (!force && Time.unscaledTime < refreshAllowedAt)
			{
				return;
			}

			awaitingList = true;
			statusText = null;
			requestTimeoutAt = Time.unscaledTime + RequestTimeoutSeconds;
			refreshAllowedAt = Time.unscaledTime + RefreshCooldownSeconds;

			ApplyList();
			ApplyControls();

			Client.Broadcast(new DungeonFinderListBroadcast()
			{
				InteractableID = currentInteractableID,
				Difficulty = selectedDifficulty,
			});
		}

		/// <summary>
		/// Receives a list of joinable instances.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The instances, and why there are none when there are none.</param>
		private void OnClientDungeonFinderListResultBroadcastReceived(in MessageContext context, DungeonFinderListResultBroadcast msg)
		{
			/* A reply for an entrance or a tab the player has since left is discarded.
			 *
			 * Both are reachable in ordinary play — walk away and open another entrance, or click
			 * a second tab while the first is still in flight — and drawing a late reply would
			 * silently present another dungeon's runs, or another difficulty's, under the heading
			 * the player is actually looking at. */
			if (msg.InteractableID != currentInteractableID ||
				msg.Difficulty != selectedDifficulty)
			{
				return;
			}

			awaitingList = false;
			listedInstances.Clear();
			listedDifficulty = selectedDifficulty;
			statusText = DescribeListFailure(msg.Reason);

			if (msg.Instances != null)
			{
				listedInstances.AddRange(msg.Instances);
			}

			if (msg.Reason == DungeonListFailureReason.OnCooldown)
			{
				/* Refused for asking too soon, so nothing was read and the rows in the message are
				 * empty. The previous list is still the current one as far as the server is
				 * concerned — but this panel has already cleared it, so it says so rather than
				 * showing "nobody has this open", which would be a claim the server did not make. */
				refreshAllowedAt = Time.unscaledTime + RefreshCooldownSeconds;
			}

			ApplyList();
			ApplyControls();
		}

		/// <summary>
		/// Turns a refusal into something worth reading, or null when the list is simply the answer.
		/// </summary>
		private static string DescribeListFailure(DungeonListFailureReason reason)
		{
			switch (reason)
			{
				case DungeonListFailureReason.NoEntrance:
					return "You are too far from the dungeon entrance.";
				case DungeonListFailureReason.UnknownDifficulty:
					return "This dungeon does not offer that difficulty.";
				case DungeonListFailureReason.OnCooldown:
					return "Checking again too quickly. Try Refresh in a moment.";
				case DungeonListFailureReason.ServerError:
					return "The dungeon list could not be read. Try Refresh.";
				default:
					return null;
			}
		}

		/// <summary>
		/// Asks for a fresh list.
		/// </summary>
		public void OnClick_Refresh()
		{
			RequestList(force: false);
		}

		/// <summary>
		/// Asks to open a new instance at the selected difficulty, and closes the panel.
		/// </summary>
		/// <remarks>
		/// <para><b>One request per opening.</b> The request is answered by a disconnect-and-
		/// reroute that takes a database round trip to arrange — so there is a window, seconds
		/// long on a loaded server, in which the player sees nothing happen and clicks again. The
		/// server's ingress guard debounces those, but it debounces them into
		/// <c>SceneTransferRefusalReason.OnCooldown</c>, so the reward for an impatient second
		/// click would be "You are travelling too often" on top of a request that was already
		/// succeeding. Clearing the entrance and closing removes the second click rather than
		/// punishing it.</para>
		/// <para>Closing loses nothing: the entrance re-sends <see cref="DungeonFinderBroadcast"/>
		/// on the next interaction, which reopens the panel with fresh data. Nothing is armed
		/// server-side by having the panel open, and nothing is left armed by closing it — the
		/// request only exists once this method has sent it, and from that point it is the
		/// server's, cancelled only by its own refusal.</para>
		/// </remarks>
		public void OnClick_Start()
		{
			if (currentInteractableID == 0)
			{
				return;
			}

			long requestedID = currentInteractableID;
			int difficulty = selectedDifficulty;
			bool isPublic = publicToggle == null || publicToggle.value;

			ClearDungeon();
			Hide();

			Client.Broadcast(new DungeonFinderCreateBroadcast()
			{
				InteractableID = requestedID,
				Difficulty = difficulty,
				IsPrivate = !isPublic,
			});
		}

		/// <summary>
		/// Whether the selected difficulty offers Find Group, as far as this client can tell.
		/// </summary>
		/// <remarks>
		/// Only the author's on/off switch is read here. The rest of
		/// <see cref="GroupFinderRules.ResolveGroupSize"/> needs the scene's capacity, which the
		/// server has and the client does not, so a difficulty this enables can still be refused
		/// as unavailable by the server — a dungeon that seats one, say. A dungeon with no template
		/// has no ruleset for the finder to serve, and the server refuses it for the same reason.
		/// </remarks>
		private bool IsGroupFinderOffered()
		{
			if (currentTemplate == null)
			{
				return false;
			}

			DungeonDifficultyDefinition difficulty = currentTemplate.GetDifficulty(selectedDifficulty);
			return difficulty != null && difficulty.GroupFinderEnabled;
		}

		/// <summary>
		/// Asks the group finder to find the player a group at the selected difficulty — or, while
		/// queued, asks to leave the queue. The panel stays open either way.
		/// </summary>
		/// <remarks>
		/// Unlike Open and Join, the answer is not a transfer but a status, and the panel is where
		/// that status is shown. Staying open is also the rule: closing the window leaves the
		/// queue, so a player waiting for a group is a player with the finder on screen. The
		/// button is disabled briefly after each press rather than the panel closing, which is
		/// how a duplicate click is prevented here.
		/// </remarks>
		private void OnClick_FindGroup()
		{
			findGroupAllowedAt = Time.unscaledTime + FindGroupCooldownSeconds;
			ApplyControls();

			if (IsQueued)
			{
				if (queueStatus.State == GroupFinderState.Waiting)
				{
					Client.Broadcast(new GroupFinderLeaveBroadcast());
				}
				return;
			}

			if (currentInteractableID == 0)
			{
				return;
			}

			Client.Broadcast(new GroupFinderQueueBroadcast()
			{
				InteractableID = currentInteractableID,
				Difficulty = selectedDifficulty,
			});
		}

		/// <summary>
		/// Applies the server's latest word on where the character stands with the group finder.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The status.</param>
		private void OnClientGroupFinderStatusBroadcastReceived(in MessageContext context, GroupFinderStatusBroadcast msg)
		{
			// The arena board draws the arena queue. A character is in one queue at most.
			if (msg.Kind != SceneType.Group)
			{
				return;
			}

			if (msg.State == GroupFinderState.None)
			{
				/* Out of the queue, for whatever reason. The strip goes away, and the reason —
				 * when there is one worth reading — is spoken through the toast, because the panel
				 * may already be closed: leaving by closing it is the ordinary way out. */
				queueStatus = default;
				AnnounceQueueReason(msg.Reason);
			}
			else
			{
				queueStatus = msg;

				/* Ordinarily the panel is open — queuing is done from it. A match can still arrive
				 * with it closed: a Leave sent in the same instant the group formed is refused, and
				 * the player should see why they are about to be moved. */
				if (!Visible)
				{
					Show();
					return;
				}
			}

			ApplyQueue();
			ApplyList();
			ApplyControls();
		}

		/// <summary>
		/// Speaks a reason the character is no longer queued, when it is worth speaking.
		/// </summary>
		private static void AnnounceQueueReason(GroupFinderRefusalReason reason)
		{
			string text = DescribeQueueReason(reason, out ToastSeverity severity);
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			if (UIManager.TryGetTK("UIToast", out UITKToast toast))
			{
				toast.Show(text, severity);
			}
		}

		/// <summary>
		/// Turns a group finder refusal into something a player can act on, or null when there is
		/// nothing to say.
		/// </summary>
		private static string DescribeQueueReason(GroupFinderRefusalReason reason, out ToastSeverity severity)
		{
			severity = ToastSeverity.Info;
			switch (reason)
			{
				case GroupFinderRefusalReason.NoEntrance:
					severity = ToastSeverity.Warning;
					return "You are too far from the dungeon entrance.";
				case GroupFinderRefusalReason.UnknownDifficulty:
					severity = ToastSeverity.Warning;
					return "This dungeon does not offer that difficulty.";
				case GroupFinderRefusalReason.NotAvailable:
					severity = ToastSeverity.Warning;
					return "Find Group is not available for this dungeon at that difficulty.";
				case GroupFinderRefusalReason.InInstance:
					severity = ToastSeverity.Warning;
					return "You are already inside a dungeon.";
				case GroupFinderRefusalReason.InParty:
					severity = ToastSeverity.Warning;
					return "Leave your party to use Find Group, or have your leader open the dungeon to others and the finder will fill it.";
				case GroupFinderRefusalReason.HoldsInstance:
					severity = ToastSeverity.Warning;
					return "You already have a dungeon open. Finish or close it before finding a group.";
				case GroupFinderRefusalReason.OnCooldown:
					return "Asking too quickly. Try again in a moment.";
				case GroupFinderRefusalReason.ServerError:
					severity = ToastSeverity.Error;
					return "The group finder could not take your request. Please try again.";
				case GroupFinderRefusalReason.Left:
					return "You left the group finder queue.";
				case GroupFinderRefusalReason.JoinedParty:
					return "Left the group finder: you joined a party.";
				case GroupFinderRefusalReason.EnteredInstance:
					return "Left the group finder: you entered a dungeon.";
				case GroupFinderRefusalReason.LeftEntrance:
					severity = ToastSeverity.Warning;
					return "You walked away from the entrance and left the group finder queue.";
				case GroupFinderRefusalReason.GroupLeftWithoutYou:
					severity = ToastSeverity.Warning;
					return "Your group could not wait any longer and went on without you.";
				case GroupFinderRefusalReason.Removed:
					severity = ToastSeverity.Warning;
					return "You are no longer in the group finder queue. Queue again at the entrance.";
				default:
					return null;
			}
		}

		/// <summary>
		/// Leaves the group finder queue when the panel closes, then closes.
		/// </summary>
		/// <remarks>
		/// Closing the window is the ordinary way to stop waiting, and it must mean that: a queue
		/// that outlived its window would move a player who had put the finder away and gone to do
		/// something else. Only a waiting entry is left — a matched one cannot be, and the server
		/// would refuse — and the local state is cleared at once rather than on the reply, so a
		/// panel reopened in the next second does not draw a wait the player just ended.
		/// </remarks>
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			if (IsQueued)
			{
				bool wasWaiting = queueStatus.State == GroupFinderState.Waiting;
				queueStatus = default;

				if (wasWaiting && Client != null && Client.NetworkManager != null && Client.NetworkManager.TransportManager.IsClientStarted)
				{
					Client.Broadcast(new GroupFinderLeaveBroadcast());
				}
			}

			base.Hide(overrideIsAlwaysOpen);
		}

		/// <summary>
		/// Asks to join one of the listed instances, and closes the panel.
		/// </summary>
		/// <remarks>
		/// Closes for the same reason opening a new one does — the answer is a transfer, not a UI
		/// update — and because joining another group's run also joins their party, which is not
		/// something to leave a second button live for.
		/// </remarks>
		private void OnClick_Join(long instanceID)
		{
			if (currentInteractableID == 0 || instanceID <= 0)
			{
				return;
			}

			long requestedID = currentInteractableID;

			ClearDungeon();
			Hide();

			Client.Broadcast(new DungeonFinderJoinBroadcast()
			{
				InteractableID = requestedID,
				InstanceID = instanceID,
			});
		}

		/// <summary>
		/// Drops the listed instances without forgetting which dungeon is being shown.
		/// </summary>
		private void ClearList()
		{
			listedInstances.Clear();
			listedDifficulty = -1;
			awaitingList = false;
			statusText = null;
		}

		/// <summary>
		/// Drops the pending dungeon so a stale entrance cannot be re-sent.
		/// </summary>
		private void ClearDungeon()
		{
			currentInteractableID = 0;
			currentTemplate = null;
			selectedDifficulty = 0;
			/* The toggle persists with the tree. A group opened to strangers at one entrance must not
			 * silently stay open at the next. */
			publicToggle?.SetValueWithoutNotify(false);
			ClearList();
		}

		/// <summary>
		/// Drops the pending dungeon when the character goes away.
		/// </summary>
		/// <remarks>
		/// <c>currentInteractableID</c> is a scene-object handle belonging to the scene the
		/// previous character was standing in. Carrying it across a character switch or a scene
		/// transfer meant a reopened panel showed the old dungeon and its buttons sent an ID that
		/// means something different — or nothing — on the new server. The server validates the
		/// handle against the character's own scene and refuses, so this was never exploitable; it
		/// was a panel showing one dungeon and a button asking for another.
		/// </remarks>
		public override void OnPostUnsetCharacter()
		{
			base.OnPostUnsetCharacter();
			// The server drops the queue row on disconnect; nothing to send, only to forget.
			queueStatus = default;
			ClearDungeon();
			ApplyDungeon();
		}
	}
}
