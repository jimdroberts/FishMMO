using System;
using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// The housing plot panel: what a deed post says when a player walks up to it, and the buttons
	/// for what they may do there. Binds to <c>UIHousingPlot.uxml</c> / <c>UIHousingPlot.uss</c>.
	/// </summary>
	/// <remarks>
	/// <para>Everything shown comes from the server's <see cref="HousingPlotInfoBroadcast"/>; nothing
	/// about ownership is decided here. Buying sends the price the panel showed, so a price changed
	/// under an open panel is refused rather than charged.</para>
	///
	/// <para>Giving land up takes two presses: the first arms the button and says what will happen,
	/// the second within a few seconds sends it. One stray click must not hand a house back.</para>
	/// </remarks>
	public class UITKHousingPlot : UITKCharacterControl
	{
		private const string TITLE_NAME = "header-title";
		private const string CLOSE_BTN_NAME = "close-button";
		private const string SIZE_NAME = "plot-size";
		private const string OWNER_ROW_NAME = "plot-owner-row";
		private const string OWNER_NAME = "plot-owner";
		private const string PRICE_ROW_NAME = "plot-price-row";
		private const string PRICE_NAME = "plot-price";
		private const string RENT_NAME = "plot-rent";
		private const string STATUS_NAME = "plot-status";
		private const string MESSAGE_NAME = "plot-message";
		private const string BUY_NAME = "plot-buy";
		private const string FINISH_NAME = "plot-finish";
		private const string BUILD_NAME = "plot-build";
		private const string REOPEN_NAME = "plot-reopen";
		private const string RELEASE_NAME = "plot-release";
		private const string GATE_RETURN_NAME = "plot-gate-return";
		private const string GUESTS_TOGGLE_NAME = "plot-guests-toggle";
		private const string GUESTS_NAME = "plot-guests";
		private const string GUEST_NAME_FIELD = "plot-guest-name";
		private const string GUEST_GRANT_NAME = "plot-guest-grant";
		private const string GUEST_LIST_NAME = "plot-guest-list";
		private const string GUESTS_EMPTY_NAME = "plot-guests-empty";
		private const string PREPAY_NAME = "plot-prepay";
		private const string PREPAY_LESS_NAME = "plot-prepay-less";
		private const string PREPAY_MORE_NAME = "plot-prepay-more";
		private const string PREPAY_PERIODS_NAME = "plot-prepay-periods";
		private const string PREPAY_PAY_NAME = "plot-prepay-pay";
		private const string CSS_HIDDEN = "plot-hidden";

		/// <summary>The four guest-permission toggles, in <see cref="PlotPermission"/> bit order.</summary>
		private static readonly (string name, PlotPermission flag)[] GuestFlags =
		{
			("plot-guest-enter", PlotPermission.Enter),
			("plot-guest-place", PlotPermission.PlaceItems),
			("plot-guest-remove", PlotPermission.RemoveItems),
			("plot-guest-invite", PlotPermission.InviteFriends),
		};

		/// <summary>Seconds a first press of "Give up land" stays armed.</summary>
		private const float ReleaseArmSeconds = 5f;

		private HousingPlotInfoBroadcast info;
		private bool hasInfo;
		private string message = string.Empty;
		private float releaseArmedFor;
		private int prepayPeriods = 1;
		/// <summary>When the gate that brought this player here closes, in unscaled real time; 0 when none did.</summary>
		private double gateReturnUntil;
		private bool guestsOpen;
		/// <summary>The local character's housing part, whose guest list the window shows.</summary>
		private HousingController housingController;
		private bool clearGuestNameOnSuccess;

		/// <summary>Seconds before a refresh the server refused as too fast is asked for again.</summary>
		private const float RefreshAgainSeconds = 0.6f;

		/// <summary>True while the window itself has asked for the plot again and nothing has come back: its refusal is not news.</summary>
		private bool refreshing;

		/// <summary>Seconds until that refresh is sent again; 0 when it is not to be.</summary>
		private float refreshAgainIn;

		/// <inheritdoc />
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			Button close = root.Q<Button>(CLOSE_BTN_NAME);
			if (close != null)
			{
				close.clicked += Hide;
			}
			Button buy = root.Q<Button>(BUY_NAME);
			if (buy != null)
			{
				buy.clicked += OnBuyClicked;
			}
			Button finish = root.Q<Button>(FINISH_NAME);
			if (finish != null)
			{
				finish.clicked += OnFinishClicked;
			}
			Wire(root, BUILD_NAME, OnBuildClicked);
			Wire(root, REOPEN_NAME, OnReopenClicked);
			Wire(root, GATE_RETURN_NAME, OnGateReturnClicked);
			Button release = root.Q<Button>(RELEASE_NAME);
			if (release != null)
			{
				release.clicked += OnReleaseClicked;
			}
			Wire(root, GUESTS_TOGGLE_NAME, OnGuestsToggled);
			Wire(root, GUEST_GRANT_NAME, OnGrantClicked);
			Wire(root, PREPAY_LESS_NAME, () => StepPrepay(-1));
			Wire(root, PREPAY_MORE_NAME, () => StepPrepay(1));
			Wire(root, PREPAY_PAY_NAME, OnPrepayClicked);
		}

		private static void Wire(VisualElement root, string name, Action action)
		{
			Button button = root.Q<Button>(name);
			if (button != null)
			{
				button.clicked += action;
			}
		}

		/// <inheritdoc />
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyContent();
		}

		/// <inheritdoc />
		protected override void OnAfterShow()
		{
			releaseArmedFor = 0f;
			ApplyContent();
		}

		/// <inheritdoc />
		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<HousingPlotInfoBroadcast>(OnPlotInfo);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<HousingResultBroadcast>(OnHousingResult);
		}

		/// <inheritdoc />
		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<HousingPlotInfoBroadcast>(OnPlotInfo);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<HousingResultBroadcast>(OnHousingResult);
		}

		/// <inheritdoc />
		public override void OnPreSetCharacter()
		{
			UnsubscribeHousing();
		}

		/// <summary>
		/// Follows the new character's guest list (<see cref="HousingController"/>).
		/// </summary>
		public override void OnPostSetCharacter()
		{
			base.OnPostSetCharacter();
			UnsubscribeHousing();
			if (Character != null && Character.TryGet(out housingController))
			{
				housingController.OnHousingChanged += HousingController_OnHousingChanged;
			}
		}

		/// <inheritdoc />
		public override void OnPreUnsetCharacter()
		{
			UnsubscribeHousing();
		}

		private void UnsubscribeHousing()
		{
			if (housingController != null)
			{
				housingController.OnHousingChanged -= HousingController_OnHousingChanged;
			}
			housingController = null;
		}

		private void OnPlotInfo(in MessageContext context, HousingPlotInfoBroadcast msg)
		{
			bool samePlot = hasInfo && info.PlotID == msg.PlotID;
			info = msg;
			hasInfo = true;
			refreshing = false;
			refreshAgainIn = 0f;
			gateReturnUntil = msg.GateReturnSeconds > 0f ? Time.realtimeSinceStartupAsDouble + msg.GateReturnSeconds : 0.0;
			if (!samePlot)
			{
				message = string.Empty;
				releaseArmedFor = 0f;
				prepayPeriods = 1;
				guestsOpen = false;
			}
			prepayPeriods = Mathf.Clamp(prepayPeriods, 1, Mathf.Max(1, msg.PrepayPeriodsAllowed));
			if (!Visible)
			{
				Show();
			}
			else
			{
				ApplyContent();
			}
		}

		private void OnHousingResult(in MessageContext context, HousingResultBroadcast msg)
		{
			// What the build window asked for is its own to show.
			if (msg.Request != HousingRequest.Other)
			{
				return;
			}
			// A deed post's refusal carries plot -1; vault answers carry 0 and belong to the vault window.
			const long PostRefusal = -1;
			bool aboutThisPlot = hasInfo && msg.PlotID == info.PlotID;
			if (msg.PlotID == PostRefusal)
			{
				/* A post that answered with a refusal instead of a description (housing switched
				 * off, land not surveyed yet): open on the reason, or the key press reads as ignored. */
				hasInfo = false;
				message = Describe(msg.Result);
				if (!Visible)
				{
					Show();
				}
				else
				{
					ApplyContent();
				}
				return;
			}
			if (aboutThisPlot && !Visible && msg.Result == HousingResult.GateClosed)
			{
				gateReturnUntil = 0.0;
				Show();
			}
			if (!Visible || !aboutThisPlot)
			{
				return;
			}
			if (refreshing && HousingWords.IsRefusedUnread(msg.Result))
			{
				// The player did nothing here: what their last press came to stays on show, and the plot is asked for a little later.
				refreshAgainIn = RefreshAgainSeconds;
				return;
			}
			message = Describe(msg.Result);
			if (msg.Result == HousingResult.Success && clearGuestNameOnSuccess)
			{
				TextField field = Root?.Q<TextField>(GUEST_NAME_FIELD);
				if (field != null)
				{
					field.SetValueWithoutNotify(string.Empty);
				}
			}
			clearGuestNameOnSuccess = false;
			ApplyContent();
			// Whatever happened may have changed the plot; ask again (the server also re-sends after a purchase).
			if (hasInfo && msg.Result != HousingResult.Disabled && msg.Result != HousingResult.UnknownPlot && !HousingWords.IsRefusedUnread(msg.Result))
			{
				Refresh();
			}
		}

		/// <summary>Asks the server to describe the plot again.</summary>
		private void Refresh()
		{
			refreshing = true;
			refreshAgainIn = 0f;
			Client.Broadcast(new HousingPlotInfoRequestBroadcast { PlotID = info.PlotID }, Channel.Reliable);
		}

		/// <summary>The guest list arrived or changed (<see cref="HousingController.AccessListEntries"/>): drawn again when open.</summary>
		private void HousingController_OnHousingChanged()
		{
			if (Visible && guestsOpen)
			{
				ApplyContent();
			}
		}

		private void OnGuestsToggled()
		{
			if (!hasInfo)
			{
				return;
			}
			guestsOpen = !guestsOpen;
			if (guestsOpen)
			{
				Client.Broadcast(new HousingAccessListRequestBroadcast { PlotID = info.PlotID }, Channel.Reliable);
			}
			ApplyContent();
		}

		private void OnGrantClicked()
		{
			if (!hasInfo || Root == null)
			{
				return;
			}
			TextField field = Root.Q<TextField>(GUEST_NAME_FIELD);
			string name = field != null ? field.value?.Trim() : null;
			if (string.IsNullOrEmpty(name))
			{
				message = "Type the name of the character to give a key to.";
				ApplyContent();
				return;
			}
			int permissions = 0;
			foreach ((string toggleName, PlotPermission flag) in GuestFlags)
			{
				Toggle toggle = Root.Q<Toggle>(toggleName);
				if (toggle != null && toggle.value)
				{
					permissions |= (int)flag;
				}
			}
			if (permissions == 0)
			{
				message = "Tick at least one thing they may do.";
				ApplyContent();
				return;
			}
			clearGuestNameOnSuccess = true;
			message = $"Giving {name} a key...";
			ApplyContent();
			Client.Broadcast(new HousingGrantAccessBroadcast { PlotID = info.PlotID, CharacterID = 0, CharacterName = name, Permissions = permissions }, Channel.Reliable);
		}

		private void Revoke(long characterID, string name)
		{
			if (!hasInfo)
			{
				return;
			}
			message = $"Taking {(string.IsNullOrEmpty(name) ? "their" : name + "'s")} key back...";
			ApplyContent();
			Client.Broadcast(new HousingRevokeAccessBroadcast { PlotID = info.PlotID, CharacterID = characterID }, Channel.Reliable);
		}

		private void StepPrepay(int step)
		{
			if (!hasInfo)
			{
				return;
			}
			prepayPeriods = Mathf.Clamp(prepayPeriods + step, 1, Mathf.Max(1, info.PrepayPeriodsAllowed));
			ApplyContent();
		}

		private void OnPrepayClicked()
		{
			if (!hasInfo || info.PrepayPeriodsAllowed <= 0 || info.RentPerPeriod <= 0)
			{
				return;
			}
			message = "Paying rent...";
			ApplyContent();
			Client.Broadcast(new HousingPrepayRentBroadcast
			{
				PlotID = info.PlotID,
				Periods = prepayPeriods,
				QuotedAmount = prepayPeriods * info.RentPerPeriod,
			}, Channel.Reliable);
		}

		private void OnBuyClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			message = "Buying...";
			ApplyContent();
			Client.Broadcast(new HousingClaimBroadcast { PlotID = info.PlotID, QuotedPrice = info.Price }, Channel.Reliable);
		}

		private void OnFinishClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			Client.Broadcast(new HousingFinishBuildingBroadcast { PlotID = info.PlotID }, Channel.Reliable);
		}

		/// <summary>Over to the build window, which asks the server for the building session.</summary>
		private void OnBuildClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			PlotFoundation foundation = null;
			foreach (PlotFoundation candidate in PlotFoundation.Registry.ForPlot(info.PlotID))
			{
				foundation = candidate;
				break;
			}
			if (foundation == null || !UIManager.TryGetTK(UITKHousingBuild.ControlName, out UITKHousingBuild build))
			{
				message = Describe(HousingResult.UnknownPlot);
				ApplyContent();
				return;
			}
			Hide();
			build.Open(foundation, (PlotPermission)info.Permissions, info.CurrencyTemplateID);
		}

		/// <summary>A finished house back to a building site; the server puts any guests out.</summary>
		private void OnReopenClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			message = "Closing the house to your guests...";
			ApplyContent();
			Client.Broadcast(new HousingReopenBuildingBroadcast { PlotID = info.PlotID }, Channel.Reliable);
		}

		/// <summary>Back through the gate that brought this player here; the server moves them, or says the gate has closed.</summary>
		private void OnGateReturnClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			Client.Broadcast(new HousingGateReturnBroadcast { PlotID = info.PlotID }, Channel.Reliable);
			// The player is about to stand somewhere else; a refusal opens the window again to say why.
			Hide();
		}

		private void OnReleaseClicked()
		{
			if (!hasInfo)
			{
				return;
			}
			if (releaseArmedFor <= 0f)
			{
				releaseArmedFor = ReleaseArmSeconds;
				message = "Press again to give this land up. Anything built on it goes to your house vault.";
				ApplyContent();
				return;
			}
			releaseArmedFor = 0f;
			message = "Giving up the land...";
			ApplyContent();
			Client.Broadcast(new HousingReleaseBroadcast { PlotID = info.PlotID }, Channel.Reliable);
		}

		/// <inheritdoc />
		protected override void OnTick()
		{
			if (Visible && gateReturnUntil > 0.0 && Time.realtimeSinceStartupAsDouble >= gateReturnUntil)
			{
				gateReturnUntil = 0.0;
				ApplyContent();
			}
			if (Visible && refreshAgainIn > 0f)
			{
				refreshAgainIn -= Time.unscaledDeltaTime;
				if (refreshAgainIn <= 0f && hasInfo)
				{
					Refresh();
				}
			}
			if (!Visible || releaseArmedFor <= 0f)
			{
				return;
			}
			releaseArmedFor -= Time.deltaTime;
			if (releaseArmedFor <= 0f)
			{
				ApplyContent();
			}
		}

		private void ApplyContent()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}

			PlotState state = hasInfo ? (PlotState)info.State : PlotState.Empty;
			bool owner = hasInfo && info.Relation == PlotRelation.Owner;
			bool owned = state == PlotState.Building || state == PlotState.Occupied;

			SetText(root, TITLE_NAME, hasInfo ? TitleFor(state, info.OwnerName, owner) : "Plot");
			SetText(root, SIZE_NAME, hasInfo ? $"{info.Width:0} × {info.Depth:0} m" : string.Empty);

			root.Q(OWNER_ROW_NAME)?.EnableInClassList(CSS_HIDDEN, !hasInfo || !owned);
			SetText(root, OWNER_NAME, owner ? "You" : string.IsNullOrEmpty(info.OwnerName) ? "-" : info.OwnerName);

			bool forSale = hasInfo && state.IsClaimable();
			root.Q(PRICE_ROW_NAME)?.EnableInClassList(CSS_HIDDEN, !forSale);
			string currency = CurrencyName();
			SetText(root, PRICE_NAME, hasInfo ? $"{info.Price:N0} {currency}" : string.Empty);
			SetText(root, RENT_NAME, hasInfo ? RentText(currency) : string.Empty);
			SetText(root, STATUS_NAME, hasInfo ? StatusText(state, owner, forSale) : string.Empty);
			SetText(root, MESSAGE_NAME, message);

			Show(root, BUY_NAME, forSale && !info.OwnsLand);
			Show(root, FINISH_NAME, owner && state == PlotState.Building);
			// The owner in either state; a guest who may place or remove things only in a finished house, as the server has it.
			bool mayBuild = hasInfo && ((PlotPermission)info.Permissions & (PlotPermission.PlaceItems | PlotPermission.RemoveItems)) != 0;
			Show(root, BUILD_NAME, owned && (owner || (mayBuild && state == PlotState.Occupied)));
			Show(root, REOPEN_NAME, owner && state == PlotState.Occupied);
			Show(root, RELEASE_NAME, owner && owned);
			Show(root, GATE_RETURN_NAME, hasInfo && gateReturnUntil > 0.0);
			Button release = root.Q<Button>(RELEASE_NAME);
			if (release != null)
			{
				release.text = releaseArmedFor > 0f ? "Confirm give up" : "Give up land";
			}

			bool prepay = owner && owned && info.RentPerPeriod > 0 && info.PrepayPeriodsAllowed > 0;
			Show(root, PREPAY_NAME, prepay);
			if (prepay)
			{
				SetText(root, PREPAY_PERIODS_NAME, prepayPeriods == 1 ? "1 period" : $"{prepayPeriods} periods");
				Button pay = root.Q<Button>(PREPAY_PAY_NAME);
				if (pay != null)
				{
					pay.text = $"Pay {prepayPeriods * info.RentPerPeriod:N0} {currency} ahead";
				}
			}

			bool mayInvite = hasInfo && owned && ((PlotPermission)info.Permissions & PlotPermission.InviteFriends) != 0;
			if (!mayInvite)
			{
				guestsOpen = false;
			}
			Show(root, GUESTS_TOGGLE_NAME, mayInvite);
			Button guestsToggle = root.Q<Button>(GUESTS_TOGGLE_NAME);
			if (guestsToggle != null)
			{
				guestsToggle.text = guestsOpen ? "Hide guests" : "Guests";
			}
			Show(root, GUESTS_NAME, guestsOpen);
			if (guestsOpen)
			{
				FillGuests(root);
			}
		}

		/// <summary>
		/// Rebuilds the guest rows from the last list the server sent (<see cref="HousingController.AccessListEntries"/>),
		/// while it is this plot's: another plot's list reads as one still loading.
		/// </summary>
		private void FillGuests(VisualElement root)
		{
			ScrollView list = root.Q<ScrollView>(GUEST_LIST_NAME);
			if (list == null)
			{
				return;
			}
			list.Clear();
			IReadOnlyList<HousingAccessEntry> guests = hasInfo && housingController != null && housingController.AccessListPlotID == info.PlotID
				? housingController.AccessListEntries
				: null;
			int count = guests != null ? guests.Count : 0;
			SetText(root, GUESTS_EMPTY_NAME, guests == null ? "Loading..." : "Nobody holds a key.");
			Show(root, GUESTS_EMPTY_NAME, count == 0);
			for (int i = 0; i < count; i++)
			{
				HousingAccessEntry entry = guests[i];
				var row = new VisualElement();
				row.AddToClassList("plot-guest-row");
				var name = new Label(string.IsNullOrEmpty(entry.Name) ? $"#{entry.CharacterID}" : entry.Name);
				name.AddToClassList("fish-label");
				name.AddToClassList("plot-guest-row__name");
				var flags = new Label(DescribeFlags((PlotPermission)entry.Permissions));
				flags.AddToClassList("fish-label");
				flags.AddToClassList("fish-label--secondary");
				flags.AddToClassList("plot-guest-row__flags");
				long id = entry.CharacterID;
				string who = entry.Name;
				var revoke = new Button(() => Revoke(id, who)) { text = "Revoke" };
				revoke.AddToClassList("fish-button");
				revoke.AddToClassList("fish-button--danger");
				revoke.AddToClassList("plot-guest-row__revoke");
				row.Add(name);
				row.Add(flags);
				row.Add(revoke);
				list.Add(row);
			}
		}

		private static string DescribeFlags(PlotPermission permissions)
		{
			var parts = new System.Collections.Generic.List<string>(4);
			if ((permissions & PlotPermission.Enter) != 0) parts.Add("enter");
			if ((permissions & PlotPermission.PlaceItems) != 0) parts.Add("place");
			if ((permissions & PlotPermission.RemoveItems) != 0) parts.Add("remove");
			if ((permissions & PlotPermission.InviteFriends) != 0) parts.Add("invite");
			return parts.Count == 0 ? "-" : string.Join(", ", parts);
		}

		private static string TitleFor(PlotState state, string ownerName, bool owner)
		{
			switch (state)
			{
				case PlotState.Building:
					return owner ? "Your building site" : "Building site";
				case PlotState.Occupied:
					return owner ? "Your house" : string.IsNullOrEmpty(ownerName) ? "A house" : ownerName + "'s house";
				case PlotState.Abandoned:
					return "Abandoned house - for sale";
				default:
					return "Plot for sale";
			}
		}

		private string RentText(string currency)
		{
			if (info.RentPerPeriod <= 0)
			{
				return "None";
			}
			return $"{info.RentPerPeriod:N0} {currency} every {Duration(info.RentPeriodHours * 3600.0)}";
		}

		private string StatusText(PlotState state, bool owner, bool forSale)
		{
			if (owner)
			{
				if (info.UnpaidForSeconds > 0.0)
				{
					double left = info.RentGraceHours * 3600.0 - info.UnpaidForSeconds;
					return left > 0.0
						? $"Rent unpaid for {Duration(info.UnpaidForSeconds)}. Pay within {Duration(left)} or the land is taken back."
						: "Rent unpaid past the grace period. The land is about to be taken back.";
				}
				string due = info.RentPerPeriod > 0 && info.RentDueInSeconds != 0.0
					? $"Rent is taken from your purse in {Duration(Math.Max(0.0, info.RentDueInSeconds))}."
					: string.Empty;
				string building = state == PlotState.Building
					? "This is a building site, closed to your guests. Press Build to put a house on it, and Finish building to let them in."
					: "Press Build to add a building or take one down. Close to guests keeps them out until you finish again.";
				return (building + " " + due).Trim();
			}
			if (forSale && info.OwnsLand)
			{
				return "You already own land. One house each.";
			}
			if (forSale && state == PlotState.Abandoned)
			{
				return "Its last owner stopped paying. Whatever stood here went to their vault.";
			}
			if (!forSale && info.Relation == PlotRelation.Guest)
			{
				return state == PlotState.Building
					? "You have a key, but it is closed while its owner is building."
					: "You have a key to this house.";
			}
			return string.Empty;
		}

		private string CurrencyName()
		{
			return HousingWords.Currency(hasInfo ? info.CurrencyTemplateID : 0);
		}

		/// <summary>A duration the way a player reads one: the largest two units.</summary>
		private static string Duration(double seconds)
		{
			var span = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
			if (span.TotalDays >= 1.0)
			{
				return span.Hours > 0 ? $"{(int)span.TotalDays}d {span.Hours}h" : $"{(int)span.TotalDays}d";
			}
			if (span.TotalHours >= 1.0)
			{
				return span.Minutes > 0 ? $"{(int)span.TotalHours}h {span.Minutes}m" : $"{(int)span.TotalHours}h";
			}
			if (span.TotalMinutes >= 1.0)
			{
				return $"{(int)span.TotalMinutes}m";
			}
			return $"{Math.Max(1, (int)span.TotalSeconds)}s";
		}

		private static string Describe(HousingResult result)
		{
			switch (result)
			{
				case HousingResult.PriceChanged: return "The price has changed. Check it and buy again.";
				case HousingResult.TooFar: return "Stand by the deed post to buy.";
				default: return HousingWords.Describe(result);
			}
		}

		private static void SetText(VisualElement root, string name, string text)
		{
			Label label = root.Q<Label>(name);
			if (label != null)
			{
				label.text = text ?? string.Empty;
			}
		}

		private static void Show(VisualElement root, string name, bool shown)
		{
			root.Q(name)?.EnableInClassList(CSS_HIDDEN, !shown);
		}
	}
}
