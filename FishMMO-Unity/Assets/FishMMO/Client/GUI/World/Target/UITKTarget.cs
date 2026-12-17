using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit target frame: two cards side by side. The HOVER card follows the pointer, as
	/// the frame always has; the PINNED card holds a character the player chose to track and stays
	/// up until they release it — the pin key is a strict toggle — or until the pin stops being
	/// honourable, which is the target dying, despawning or leaving range, or the player holding
	/// it dying. Each card shows its target's
	/// name (faction-coloured), a health bar, its faction standing, and strips of the
	/// buffs and debuffs the SERVER has chosen to show observers. The overhead 3D label, outline
	/// and faction colouring are rendering-agnostic and driven from here rather than from the
	/// visual tree.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Two cards, one panel.</b> Action combat does not want a sticky target: abilities go
	/// where the player aims, and the hover frame is the readout for that. What players asked
	/// for is a way to keep ONE opponent's health and debuffs on screen while the pointer sweeps
	/// across everyone else in the fight — so the pin is a second card, not a change to the
	/// first. Nothing gameplay-authoritative reads either card. The two never show the same
	/// character: when the pointer rests on the pinned character the hover card stands down,
	/// because two identical cards say nothing that one does not.
	/// </para>
	/// <para>
	/// <b>Change-driven.</b> <c>TargetController</c> re-raises <c>OnUpdateTarget</c> twenty times a
	/// second for as long as the pointer rests on something, and this panel treated every one of
	/// them as a brand-new target: seven <c>GetComponent</c> calls, two or three string
	/// concatenations, a full reconcile of the buff strip and — worst — a destroy/recreate cycle of
	/// the overhead 3D label, twenty times a second, for a target that had not changed. Everything
	/// that depends only on WHICH target is resolved once, on the change; the update path only
	/// re-reads the values that actually move. The pinned card gets no update event at all, so
	/// its health is re-read from <see cref="OnTick"/> — an integer comparison per frame.
	/// </para>
	/// <para>
	/// <b>Model / view split.</b> The displayed values live in each card's fields; the elements
	/// belong to one visual tree and are rebuilt from those fields in <c>OnAfterShow</c> /
	/// <c>OnAfterStarting</c>. When hiding disabled the <c>UIDocument</c>, every show re-cloned
	/// the UXML, so a frame that wrote its content before <c>Show()</c> came back blank. The tree
	/// persists across hide/show now; the fields still let a genuinely replaced tree be refilled.
	/// </para>
	/// </remarks>
	public class UITKTarget : UITKCharacterControl
	{
		/// <summary>Draw order tier for this panel. See <see cref="UITKPanelLayer"/>.</summary>
		protected override UITKPanelLayer Layer => UITKPanelLayer.Hud;

		/// <summary>Name of the card that follows the pointer.</summary>
		private const string HOVER_CARD_NAME = "target-card-hover";

		/// <summary>Name of the card that holds the pinned character.</summary>
		private const string PINNED_CARD_NAME = "target-card-pinned";

		/// <summary>Name of a card's target name label element.</summary>
		private const string NAME_LABEL_NAME = "target-name";

		/// <summary>Name of a card's standing mark element.</summary>
		private const string MARK_NAME = "target-mark";

		/// <summary>USS modifier classes carrying each standing mark's art (<c>UITarget.uss</c>), indexed by <see cref="NameplateMark"/>.</summary>
		private static readonly string[] MarkClasses = { null, "target-mark--hostile", "target-mark--neutral", "target-mark--friendly" };

		/// <summary>Seconds between re-reads of the framed characters' standing, the nameplate sweep's cadence.</summary>
		private const float STANDING_REFRESH_SECONDS = 0.2f;

		/// <summary>Name of a card's target faction badge element.</summary>
		private const string FACTION_LABEL_NAME = "target-faction";

		/// <summary>Name of a card's line saying why the target is an ally, neutral or an enemy.</summary>
		private const string REASON_LABEL_NAME = "target-reason";

		/// <summary>Name of a card's target health fill element.</summary>
		private const string HEALTH_FILL_NAME = "target-health-fill";

		/// <summary>Name of a card's target health bar container element.</summary>
		private const string HEALTH_BAR_NAME = "target-health";

		/// <summary>Name of a card's target health value label element.</summary>
		private const string HEALTH_TEXT_NAME = "target-health-text";

		/// <summary>Name of the container that holds a card's buff icons.</summary>
		private const string BUFF_LIST_NAME = "target-buff-list";

		/// <summary>Name of the container that holds a card's debuff icons.</summary>
		private const string DEBUFF_LIST_NAME = "target-debuff-list";

		/// <summary>USS class applied to each generated target buff group root.</summary>
		private const string GROUP_CLASS = "buff-group";

		/// <summary>USS class applied to a debuff group root.</summary>
		private const string GROUP_DEBUFF_CLASS = "buff-group--debuff";

		/// <summary>USS class applied to each target buff group's icon.</summary>
		private const string GROUP_ICON_CLASS = "buff-group__icon";

		/// <summary>USS class applied to each target buff group's depleting fill.</summary>
		private const string GROUP_FILL_CLASS = "buff-group__fill";

		/// <summary>USS class applied to each target buff group's stack label.</summary>
		private const string GROUP_LABEL_CLASS = "buff-group__label";

		/// <summary>Name of the shared tooltip overlay registered with the UIManager.</summary>
		private const string TOOLTIP_NAME = "UITooltip";

		/// <summary>
		/// The health attribute template ID used to identify the target's health resource.
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int HealthAttributeID;

		/// <summary>
		/// Visual elements backing a single target buff icon. Pooled — never destroyed on a target
		/// swap, only detached and re-bound. The pool is shared by both cards.
		/// </summary>
		private sealed class BuffIcon
		{
			/// <summary>Root container for the buff group.</summary>
			public VisualElement Root;
			/// <summary>Depleting duration fill element.</summary>
			public VisualElement Fill;
			/// <summary>Icon element.</summary>
			public VisualElement Icon;
			/// <summary>Stack count label.</summary>
			public Label Label;
			/// <summary>The template this icon is currently bound to.</summary>
			public IBuffTemplateInfo Template;
			/// <summary>True while this icon carries the debuff modifier class.</summary>
			public bool IsDebuff;
		}

		/// <summary>
		/// One card of the frame: the elements it draws into, the target it has resolved, and the
		/// values it shows. The hover and pinned cards are two instances of this with different
		/// drivers; everything that renders a card is written once against it.
		/// </summary>
		private sealed class TargetCard
		{
			/// <summary>Name of the card's root element in the UXML.</summary>
			public readonly string RootName;

			public TargetCard(string rootName)
			{
				RootName = rootName;
			}

			#region Elements (belong to the current visual tree)

			/// <summary>The card's root element.</summary>
			public VisualElement Root;
			/// <summary>Cached reference to the name label element.</summary>
			public Label NameLabel;
			/// <summary>Cached reference to the faction badge element.</summary>
			public Label FactionLabel;
			/// <summary>Cached reference to the line saying why the target stands as it does.</summary>
			public Label ReasonLabel;
			/// <summary>Cached reference to the standing mark element.</summary>
			public VisualElement MarkElement;
			/// <summary>Cached reference to the health fill element.</summary>
			public VisualElement HealthFill;
			/// <summary>Cached reference to the health bar container element.</summary>
			public VisualElement HealthBar;
			/// <summary>Cached reference to the health value label element.</summary>
			public Label HealthText;
			/// <summary>Cached reference to the buff list container element.</summary>
			public VisualElement BuffList;
			/// <summary>Cached reference to the debuff list container element.</summary>
			public VisualElement DebuffList;

			#endregion

			#region Resolved target (recomputed only when the target actually changes)

			/// <summary>The transform this card frames.</summary>
			public Transform Target;
			/// <summary>The framed target's attribute controller, or null.</summary>
			public ICharacterAttributeController Attributes;
			/// <summary>The framed target's buff controller, or null.</summary>
			public ICharacterBuffs Buffs;
			/// <summary>The framed target's character component, or null.</summary>
			public ICharacter Character;
			/// <summary>The framed target's interactable component, or null.</summary>
			public IInteractable Interactable;

			#endregion

			#region Displayed values (model)

			/// <summary>The target's display name without the health annotation.</summary>
			public string DisplayName = string.Empty;
			/// <summary>The colour the name is drawn in, from faction standing.</summary>
			public Color DisplayColor = Color.white;
			/// <summary>The faction standing badge text, or empty when unknown.</summary>
			public string DisplayFaction = string.Empty;
			/// <summary>Why the target stands as it does; <see cref="DisplayReason"/> is rebuilt only when this changes.</summary>
			public AllianceReason Reason;
			/// <summary>The reason in words, or empty when there is none to give.</summary>
			public string DisplayReason = string.Empty;
			/// <summary>The standing mark (swords, lozenge, shield), drawn in <see cref="DisplayColor"/>.</summary>
			public NameplateMark DisplayMark;
			/// <summary>True when the target has a health resource to show.</summary>
			public bool HasHealth;
			/// <summary>The health bar fill fraction.</summary>
			public float HealthFraction;
			/// <summary>The health value text, e.g. "412/900".</summary>
			public string HealthValueText = string.Empty;

			/// <summary>
			/// The last health numbers rendered, so the string is only rebuilt when they change.
			/// </summary>
			/// <remarks>
			/// The old frame rebuilt <c>"{CurrentValue}/{FinalValue}"</c> and appended it to the
			/// name every update tick — two to three string allocations twenty times a second per
			/// hovered target, all of them identical to the last set.
			/// </remarks>
			public int LastHealthCurrent = int.MinValue;
			/// <summary>The last maximum health rendered.</summary>
			public int LastHealthMax = int.MinValue;

			#endregion

			#region Buff strip

			/// <summary>Icons currently attached to the buff strip.</summary>
			public readonly List<BuffIcon> ActiveBuffIcons = new List<BuffIcon>();
			/// <summary>Icons currently attached to the debuff strip.</summary>
			public readonly List<BuffIcon> ActiveDebuffIcons = new List<BuffIcon>();

			/// <summary>
			/// The observed buff list this card last rendered, kept so a target swap can be drawn
			/// after a tree rebuild without waiting for the next server push.
			/// </summary>
			public readonly List<ObservedBuffEntry> ObservedBuffModel = new List<ObservedBuffEntry>();

			/// <summary>Unscaled time the observed list was captured, for the local countdown.</summary>
			public float ObservedBuffCaptureTime;

			#endregion

			/// <summary>
			/// The overhead plate this card raised, so releasing the card can take it down again.
			/// </summary>
			/// <remarks>
			/// Held rather than re-resolved on release, because the release path runs for targets
			/// that have already been destroyed — the card must be able to put down what it picked
			/// up without asking the target anything.
			/// </remarks>
			public Nameplate OverheadNameplate;

			/// <summary>
			/// True while a target is resolved. Reference identity on purpose: a target that was
			/// destroyed rather than released still counts until the card is released, so the
			/// release path runs exactly once for it.
			/// </summary>
			public bool HasTarget => !ReferenceEquals(Target, null);

			/// <summary>Queries this card's elements from the panel's current tree.</summary>
			/// <param name="panelRoot">The panel's root element.</param>
			public void QueryElements(VisualElement panelRoot)
			{
				Root = panelRoot?.Q(RootName);
				NameLabel = Root?.Q<Label>(NAME_LABEL_NAME);
				FactionLabel = Root?.Q<Label>(FACTION_LABEL_NAME);
				ReasonLabel = Root?.Q<Label>(REASON_LABEL_NAME);
				MarkElement = Root?.Q(MARK_NAME);
				HealthFill = Root?.Q(HEALTH_FILL_NAME);
				HealthBar = Root?.Q(HEALTH_BAR_NAME);
				HealthText = Root?.Q<Label>(HEALTH_TEXT_NAME);
				BuffList = Root?.Q(BUFF_LIST_NAME);
				DebuffList = Root?.Q(DEBUFF_LIST_NAME);
			}

			/// <summary>Drops the resolved target and every displayed value.</summary>
			public void ClearModel()
			{
				Target = null;
				Attributes = null;
				Buffs = null;
				Character = null;
				Interactable = null;

				DisplayName = string.Empty;
				DisplayFaction = string.Empty;
				Reason = default;
				DisplayReason = string.Empty;
				DisplayColor = Color.white;
				DisplayMark = NameplateMark.None;
				HasHealth = false;
				HealthFraction = 0.0f;
				HealthValueText = string.Empty;
				LastHealthCurrent = int.MinValue;
				LastHealthMax = int.MinValue;

				ObservedBuffModel.Clear();
			}
		}

		/// <summary>The card that follows the pointer.</summary>
		private readonly TargetCard hoverCard = new TargetCard(HOVER_CARD_NAME);

		/// <summary>The "Highlight Interactables" gameplay option, cached; refreshed when gameplay settings change.</summary>
		private bool highlightInteractables = true;

		/// <summary>
		/// The card that holds the pinned character. Which card is which is carried by the
		/// instance and its UXML name, so no flag has to be threaded through the shared drawing
		/// code — and none is: the pinned card is only ever presented from
		/// <see cref="TargetController_OnPinTarget"/>, so "has a target" and "is a pin" cannot
		/// disagree.
		/// </summary>
		private readonly TargetCard pinnedCard = new TargetCard(PINNED_CARD_NAME);

		/// <summary>Unscaled time of the next standing re-read; see <see cref="OnTick"/>.</summary>
		private float nextStandingRefreshTime;

		/// <summary>Detached icons available for reuse by either card.</summary>
		private readonly List<BuffIcon> iconPool = new List<BuffIcon>();

		/// <summary>
		/// Queries both cards' elements and subscribes to the observed-buff push.
		/// </summary>
		/// <remarks>
		/// Re-runs if the tree is ever replaced. The pooled icons then belong to the tree that was just
		/// replaced, so the pool is dropped rather than reused; the static subscription is removed
		/// before it is added so rebuilds cannot stack handlers.
		/// </remarks>
		public override void OnStarting()
		{
			hoverCard.ActiveBuffIcons.Clear();
			hoverCard.ActiveDebuffIcons.Clear();
			pinnedCard.ActiveBuffIcons.Clear();
			pinnedCard.ActiveDebuffIcons.Clear();
			iconPool.Clear();

			VisualElement root = Root;
			hoverCard.QueryElements(root);
			pinnedCard.QueryElements(root);

			ICharacterBuffs.OnObservedBuffsChanged -= BuffController_OnObservedBuffsChanged;
			ICharacterBuffs.OnObservedBuffsChanged += BuffController_OnObservedBuffsChanged;

			highlightInteractables = ClientSettings.GetGameplayToggle(ClientSettings.HighlightInteractablesKey);
			ClientSettings.OnGameplayChanged -= ClientSettings_OnGameplayChanged;
			ClientSettings.OnGameplayChanged += ClientSettings_OnGameplayChanged;
		}

		/// <summary>
		/// Releases the observed-buff subscription and the overhead nameplates.
		/// </summary>
		public override void OnDestroying()
		{
			ICharacterBuffs.OnObservedBuffsChanged -= BuffController_OnObservedBuffsChanged;
			ClientSettings.OnGameplayChanged -= ClientSettings_OnGameplayChanged;
			TargetOutline.Clear();

			ReleaseOverheadNameplate(hoverCard);
			ReleaseOverheadNameplate(pinnedCard);

			base.OnDestroying();
		}

		/// <summary>
		/// Unsubscribes from the target controller before a character is set.
		/// </summary>
		/// <remarks>
		/// Pairs with <see cref="OnPostSetCharacter"/> so the two can be run back to back without
		/// subscribing twice. That happens whenever this panel's visual tree is rebuilt and its
		/// state has to be re-applied — the unsubscribe already existed for the unset path, but
		/// re-applying the same character never went through it.
		/// </remarks>
		public override void OnPreSetCharacter()
		{
			if (Character != null &&
				Character.TryGet(out ITargetController targetController))
			{
				Unsubscribe(targetController);
			}
		}

		/// <summary>
		/// Subscribes to the target controller after the character is set.
		/// </summary>
		public override void OnPostSetCharacter()
		{
			base.OnPostSetCharacter();

			if (Character.TryGet(out ITargetController targetController))
			{
				Subscribe(targetController);
			}
		}

		/// <summary>
		/// Unsubscribes from the target controller and releases both cards.
		/// </summary>
		public override void OnPreUnsetCharacter()
		{
			base.OnPreUnsetCharacter();

			if (Character != null &&
				Character.TryGet(out ITargetController targetController))
			{
				Unsubscribe(targetController);
			}

			ReleaseCard(hoverCard, null);
			ReleaseCard(pinnedCard, null);
		}

		/// <inheritdoc />
		public override void OnQuitToLogin()
		{
			ReleaseCard(hoverCard, null);
			ReleaseCard(pinnedCard, null);

			base.OnQuitToLogin();
		}

		/// <summary>Attaches every handler this panel needs on the controller.</summary>
		private void Subscribe(ITargetController targetController)
		{
			targetController.OnChangeTarget += TargetController_OnChangeTarget;
			targetController.OnUpdateTarget += TargetController_OnUpdateTarget;
			targetController.OnClearTarget += TargetController_OnClearTarget;
			targetController.OnPinTarget += TargetController_OnPinTarget;
			targetController.OnUnpinTarget += TargetController_OnUnpinTarget;
		}

		/// <summary>Detaches every handler <see cref="Subscribe"/> attached.</summary>
		private void Unsubscribe(ITargetController targetController)
		{
			targetController.OnChangeTarget -= TargetController_OnChangeTarget;
			targetController.OnUpdateTarget -= TargetController_OnUpdateTarget;
			targetController.OnClearTarget -= TargetController_OnClearTarget;
			targetController.OnPinTarget -= TargetController_OnPinTarget;
			targetController.OnUnpinTarget -= TargetController_OnUnpinTarget;
		}

		/// <inheritdoc />
		protected override void OnAfterShow()
		{
			ApplyTargetState();
		}

		/// <inheritdoc />
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();

			ApplyTargetState();
		}

		/// <summary>
		/// Re-reads the pinned card's health and animates both cards' remaining-duration fills.
		/// </summary>
		/// <remarks>
		/// The pinned card has no update event: the controller only re-reports what the pointer
		/// is on. Its health is therefore polled here, and <see cref="RefreshHealth"/> makes that
		/// two integer comparisons per frame until a number actually moves. The buff countdown is
		/// local for both cards — the server pushes an observed-buff list only when the SET
		/// changes, so the entries carry the seconds remaining at send time and this subtracts
		/// the time elapsed since. Skipped entirely when nothing is on screen.
		/// </remarks>
		protected override void OnTick()
		{
			if (!Visible)
			{
				return;
			}

			if (pinnedCard.HasTarget && RefreshHealth(pinnedCard))
			{
				ApplyHealthElements(pinnedCard);
			}

			/* Standing moves while a card is up — the framed player flips aggression, an arena seats
			 * teams, a faction turns — and a pin can stay up for a whole fight. Re-read at the
			 * nameplate sweep's cadence so the card's colour and mark never lag the plate's. */
			if (Time.unscaledTime >= nextStandingRefreshTime)
			{
				nextStandingRefreshTime = Time.unscaledTime + STANDING_REFRESH_SECONDS;
				if (hoverCard.HasTarget && RefreshStanding(hoverCard))
				{
					ApplyStandingElements(hoverCard);
				}
				if (pinnedCard.HasTarget && RefreshStanding(pinnedCard))
				{
					ApplyStandingElements(pinnedCard);
				}
			}

			TickBuffFills(hoverCard);
			TickBuffFills(pinnedCard);
		}

		/// <summary>Advances one card's depleting buff fills.</summary>
		/// <param name="card">The card whose strips to animate.</param>
		private static void TickBuffFills(TargetCard card)
		{
			if (card.ObservedBuffModel.Count == 0)
			{
				return;
			}

			float elapsed = Time.unscaledTime - card.ObservedBuffCaptureTime;

			for (int i = 0; i < card.ObservedBuffModel.Count; ++i)
			{
				ObservedBuffEntry entry = card.ObservedBuffModel[i];
				if (entry.TotalSeconds <= 0.0f)
				{
					continue;
				}

				float remaining = entry.RemainingSeconds - elapsed;
				float fraction = Mathf.Clamp01(remaining / entry.TotalSeconds);

				BuffIcon icon = FindIcon(card, entry.TemplateID);
				if (icon?.Fill != null)
				{
					icon.Fill.style.height = Length.Percent(fraction * 100.0f);
				}
			}
		}

		#region Hover card drivers

		/// <summary>
		/// Frames a newly hovered target in the hover card.
		/// </summary>
		/// <param name="target">The new target transform.</param>
		public void TargetController_OnChangeTarget(Transform target)
		{
			if (target == null || UIManager.ControlHasFocus())
			{
				ReleaseCard(hoverCard, null);
				return;
			}

			/* The pinned card already frames this character. The hover card stands down rather
			 * than duplicating it: the controller's clear event for the previous hover target has
			 * already run, so there is nothing to take down but the card itself. */
			if (ReferenceEquals(target, pinnedCard.Target))
			{
				ReleaseCard(hoverCard, hoverCard.Target);
				UpdateHighlight(target, pinnedCard.Interactable);
				return;
			}

			if (!ResolveCard(hoverCard, target))
			{
				TargetOutline.Clear();
				return;
			}

			PresentCard(hoverCard);
			UpdateOverheadNameplate(hoverCard);
			UpdateHighlight(target, hoverCard.Interactable);
		}

		/// <summary>
		/// Handles a hover update — the same target, re-reported on the controller's poll.
		/// </summary>
		/// <param name="target">The target transform.</param>
		/// <remarks>
		/// This used to call straight into <see cref="TargetController_OnChangeTarget"/>, treating
		/// twenty polls a second as twenty target changes. It now only re-reads what moves.
		/// </remarks>
		public void TargetController_OnUpdateTarget(Transform target)
		{
			if (target == null || UIManager.ControlHasFocus())
			{
				ReleaseCard(hoverCard, null);
				return;
			}

			if (ReferenceEquals(target, pinnedCard.Target))
			{
				// Resting on the pinned character: its card is the pinned one.
				if (hoverCard.HasTarget)
				{
					ReleaseCard(hoverCard, hoverCard.Target);
					UpdateHighlight(target, pinnedCard.Interactable);
				}
				return;
			}

			if (!ReferenceEquals(target, hoverCard.Target))
			{
				// The controller reported an update for something we have not resolved yet —
				// including the character that was pinned a moment ago and has just been released.
				TargetController_OnChangeTarget(target);
				return;
			}

			if (RefreshHealth(hoverCard))
			{
				ApplyHealthElements(hoverCard);
			}
		}

		/// <summary>
		/// Releases the hover card when the pointer leaves its target.
		/// </summary>
		/// <param name="lastTarget">The previous target transform, if any.</param>
		public void TargetController_OnClearTarget(Transform lastTarget = null)
		{
			ReleaseCard(hoverCard, lastTarget);
		}

		/// <summary>
		/// Outlines the aimed-at object when it is interactable and the gameplay option is on; otherwise
		/// outlines nothing.
		/// </summary>
		/// <param name="target">What the pointer rests on.</param>
		/// <param name="interactable">Its interactable, as the card resolved it (the interact key's rule).</param>
		/// <remarks>
		/// The outline follows the aim only, never the pin: releasing the hover card clears it, and
		/// the pinned character keeps no outline once the pointer leaves it.
		/// </remarks>
		private void UpdateHighlight(Transform target, IInteractable interactable)
		{
			if (highlightInteractables && target != null && interactable != null)
			{
				TargetOutline.Show(target);
			}
			else
			{
				TargetOutline.Clear();
			}
		}

		/// <summary>Re-reads the highlight option, and applies it to what the pointer rests on now.</summary>
		private void ClientSettings_OnGameplayChanged()
		{
			highlightInteractables = ClientSettings.GetGameplayToggle(ClientSettings.HighlightInteractablesKey);
			if (hoverCard.HasTarget)
			{
				UpdateHighlight(hoverCard.Target, hoverCard.Interactable);
			}
			else if (!highlightInteractables)
			{
				TargetOutline.Clear();
			}
		}

		#endregion

		#region Pinned card drivers

		/// <summary>
		/// Frames a newly pinned character in the pinned card.
		/// </summary>
		/// <param name="target">The pinned transform.</param>
		private void TargetController_OnPinTarget(Transform target)
		{
			if (target == null)
			{
				return;
			}

			if (!ResolveCard(pinnedCard, target))
			{
				return;
			}

			/* The player pinned the character the hover card was showing — the usual case, since
			 * the key pins whatever is under the pointer. The hover card hands over rather than
			 * duplicating; resolved into the pinned card FIRST so the release below sees the
			 * character as still framed and leaves its nameplate up. */
			if (ReferenceEquals(hoverCard.Target, target))
			{
				ReleaseCard(hoverCard, target);
			}

			PresentCard(pinnedCard);

			/* The same call the hover path uses, so a pinned target gets a plate whatever it is.
			 * This used to raise a CHARACTER's plate only, which meant pinning a crate took the
			 * caption the hover card had raised over it straight back down again. */
			UpdateOverheadNameplate(pinnedCard);
		}

		/// <summary>
		/// Releases the pinned card. The pointer may still be resting on the character that was
		/// just released; the hover card stood down while it was pinned, and the controller's
		/// next update re-frames it there.
		/// </summary>
		/// <param name="lastTarget">The released transform, or null when it was destroyed.</param>
		private void TargetController_OnUnpinTarget(Transform lastTarget)
		{
			ReleaseCard(pinnedCard, lastTarget);
		}

		#endregion

		/// <summary>
		/// Re-renders the observed buff strips when the server pushes a new list for a framed
		/// character.
		/// </summary>
		/// <param name="buffController">The controller whose observed list changed.</param>
		private void BuffController_OnObservedBuffsChanged(ICharacterBuffs buffController)
		{
			/* Static event: fires for every character on the client. Only the framed ones matter.
			 * This is the same class of bug the local buff strips had — an unscoped static buff
			 * event painting every character's buffs onto one panel. */
			if (buffController == null)
			{
				return;
			}

			if (ReferenceEquals(buffController, hoverCard.Buffs))
			{
				CaptureObservedBuffs(hoverCard);
				ApplyBuffElements(hoverCard);
			}
			if (ReferenceEquals(buffController, pinnedCard.Buffs))
			{
				CaptureObservedBuffs(pinnedCard);
				ApplyBuffElements(pinnedCard);
			}
		}

		/// <summary>
		/// Resolves a target into a card: the components that decide what the card can show,
		/// the name and faction colour, the first health read and the buff capture.
		/// </summary>
		/// <param name="card">The card to fill.</param>
		/// <param name="target">The transform to frame.</param>
		/// <returns>False when the target is nothing a card can describe; the card is untouched.</returns>
		private bool ResolveCard(TargetCard card, Transform target)
		{
			/* Resolved ONCE per target. Seven GetComponent calls is a fine price for a target
			 * change and an absurd one twenty times a second, which is what the update path used
			 * to pay by routing straight back into this method. */
			ICharacterAttributeController characterAttributeController = target.GetComponent<ICharacterAttributeController>();
			ICharacterBuffs buffController = target.GetComponent<ICharacterBuffs>();
			/* Resolved through the shared rule, not a raw GetComponent. The target frame and the
			 * interact key have to agree about which component the player is looking at: a dead
			 * merchant carries both a Merchant and the NPC that is its own corpse, and
			 * PlayerInputController already resolves that pair through InteractableResolver. With
			 * a raw GetComponent here the frame could name and describe the shop while pressing
			 * the key looted the body. */
			IInteractable interactable = InteractableResolver.Resolve(target.gameObject);
			ICharacter character = target.GetComponent<ICharacter>();
			SceneTeleporter teleporter = target.GetComponent<SceneTeleporter>();
			SceneObjectNamer sceneObjectNamer = target.GetComponent<SceneObjectNamer>();

			if (interactable == null &&
				character == null &&
				teleporter == null &&
				characterAttributeController == null &&
				sceneObjectNamer == null)
			{
				return false;
			}

			card.Target = target;
			card.Attributes = characterAttributeController;
			card.Buffs = buffController;
			card.Character = character;
			card.Interactable = interactable;

			RefreshStanding(card);

			card.DisplayName = interactable != null
				? interactable.Name
				: target.name.Replace("(Clone)", string.Empty);

			/* Whether a health bar is shown follows from whether the target actually has a health
			 * resource, rather than from what kind of thing it is. A portal or a signpost is
			 * worth targeting and naming but has no health to show, and an empty bar reads as a
			 * dead one. Anything that does gain health later — a destructible structure, a siege
			 * engine — starts showing a bar the moment it has the attribute, with no change
			 * here. */
			card.LastHealthCurrent = int.MinValue;
			card.LastHealthMax = int.MinValue;
			RefreshHealth(card);

			CaptureObservedBuffs(card);
			return true;
		}

		/// <summary>
		/// Puts a freshly resolved card on screen.
		/// </summary>
		/// <param name="card">The card that was just resolved.</param>
		/// <remarks>
		/// Show() used to re-clone the tree, so the card's state had to be written AFTER it; it no
		/// longer does, but OnAfterShow still writes both cards on every open, and ApplyCardState
		/// covers the already-visible case.
		/// </remarks>
		private void PresentCard(TargetCard card)
		{
			if (!Visible)
			{
				Show();
			}
			else
			{
				ApplyCardState(card);
			}
		}

		/// <summary>
		/// Copies a framed character's server-filtered buff list into the card's model.
		/// </summary>
		/// <param name="card">The card to capture into.</param>
		private void CaptureObservedBuffs(TargetCard card)
		{
			card.ObservedBuffModel.Clear();
			card.ObservedBuffCaptureTime = Time.unscaledTime;

			/* Built from the target's real buff container. Every peer now holds the same entries —
			 * an observer materialises them from the server's message and counts them down from its
			 * own TimeManager — so there is no separate display list to read, and the remaining
			 * seconds below are computed against THIS client's tick rather than re-based by however
			 * long ago a message arrived. */
			if (card.Buffs == null)
			{
				return;
			}

			card.Buffs.CaptureObserved(card.ObservedBuffModel);
		}

		/// <summary>
		/// Re-reads a card's standing — colour, mark, badge and reason — reporting whether any of it changed.
		/// </summary>
		/// <param name="card">The card to refresh.</param>
		/// <returns>True if anything needs repainting.</returns>
		/// <remarks>
		/// Answered by <see cref="ClientNameplateDisplay.Standing"/>, the rule the overhead plates use, so the card and
		/// the plate over the same character always agree. The badge names the DISPLAYED standing for the same reason: it
		/// used to name the faction table's answer, so a stranger with aggression on was drawn red under a "Neutral"
		/// badge. The player's own card carries no badge; its colour and mark already say whether their aggression is on.
		/// The reason is the same answer's (<see cref="IFactionController.GetAllianceReason"/>), so it always explains the
		/// badge beside it. Wildlife has none: its badge already says what it is.
		/// </remarks>
		private bool RefreshStanding(TargetCard card)
		{
			Color color = Color.white;
			NameplateMark mark = NameplateMark.None;
			string faction = string.Empty;
			AllianceReason reason = default;

			if (card.Character != null && Character != null)
			{
				mark = ClientNameplateDisplay.Standing(Character, card.Character, out color);

				WildlifeRole wild = WildlifeRules.RoleOf(card.Character);
				if (wild != WildlifeRole.None)
				{
					// Not a faction: a wild animal, which anyone may hunt.
					faction = wild == WildlifeRole.Predator ? "Predator" : "Wildlife";
				}
				else if (!ReferenceEquals(card.Character, Character) &&
					Character.TryGet(out IFactionController factionController) &&
					card.Character.TryGet(out IFactionController targetFactionController))
				{
					reason = factionController.GetAllianceReason(targetFactionController);
					faction = BadgeText(reason);
				}
			}

			if (color == card.DisplayColor && mark == card.DisplayMark && faction == card.DisplayFaction &&
				reason.Equals(card.Reason))
			{
				return false;
			}

			card.DisplayColor = color;
			card.DisplayMark = mark;
			card.DisplayFaction = faction;
			if (!reason.Equals(card.Reason))
			{
				card.Reason = reason;
				card.DisplayReason = ReasonText(reason);
			}
			return true;
		}

		/// <summary>
		/// Why a target stands as it does, in words; empty when there is nothing to name.
		/// </summary>
		/// <remarks>
		/// A standing is printed as the Reputation window prints it, so an NPC's number can be looked up there. A player's is
		/// how the two players' sides stand: the factions each has come to stand with, whatever race they began as.
		/// An NPC that attacks on sight does so whatever the standing, so goodwill with its people is left out: a positive
		/// number beside "Enemy" reads as a mistake. Hostility is shown, since it is a second reason.
		/// </remarks>
		public static string ReasonText(in AllianceReason reason)
		{
			switch (reason.Cause)
			{
				case AllianceCause.Arena:
					return reason.Level == FactionAllianceLevel.Enemy ? "Arena opponent" : "Arena: not an opponent right now";
				case AllianceCause.Duel:
					return reason.Level == FactionAllianceLevel.Enemy ? "Your duel opponent" : "Your duel is about to start";
				case AllianceCause.AggressionOn:
					return "Their aggression is on";
				case AllianceCause.AttacksOnSight:
					return string.IsNullOrEmpty(reason.FactionName) || reason.Standing >= 0
						? "Attacks on sight"
						: $"Attacks on sight. {StandingText(reason)}";
				case AllianceCause.Companion:
					return "Your companion";
				case AllianceCause.Party:
					return "In your party";
				case AllianceCause.Guild:
					return "In your guild";
				case AllianceCause.Standing:
					return string.IsNullOrEmpty(reason.FactionName) ? string.Empty : StandingText(reason);
				case AllianceCause.Side:
					return $"Sides with {(string.IsNullOrEmpty(reason.FactionName) ? "no one" : reason.FactionName)} ({SignedStanding(reason.Standing)} to you)";
				default:
					return string.Empty;
			}
		}

		/// <summary>"Your standing with Elves: -4,200".</summary>
		private static string StandingText(in AllianceReason reason)
		{
			return $"Your standing with {reason.FactionName}: {SignedStanding(reason.Standing)}";
		}

		/// <summary>"+6,850", "-9,200" or "0".</summary>
		private static string SignedStanding(int standing)
		{
			return standing.ToString("+#,0;-#,0;0", System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>The badge text for a standing; constant strings, because the refresh runs five times a second.</summary>
		/// <remarks>
		/// Standing above the neutral band reads "Friendly", not "Ally": it is goodwill, and the rules on who may heal or
		/// harm whom do not change with it. "Ally" is kept for a side the rules know: party, guild, companion, arena team.
		/// </remarks>
		public static string BadgeText(in AllianceReason reason)
		{
			switch (reason.Level)
			{
				case FactionAllianceLevel.Ally:
					return reason.Cause == AllianceCause.Standing || reason.Cause == AllianceCause.Side ? "Friendly" : "Ally";
				case FactionAllianceLevel.Neutral:
					return "Neutral";
				case FactionAllianceLevel.Enemy:
					return "Enemy";
				default:
					return reason.Level.ToString();
			}
		}

		/// <summary>
		/// Re-reads a card's health, reporting whether the displayed numbers changed.
		/// </summary>
		/// <param name="card">The card to refresh.</param>
		/// <returns>True if anything needs repainting.</returns>
		private bool RefreshHealth(TargetCard card)
		{
			CharacterResourceAttribute resource = default;
			bool nowHasHealth = card.Attributes != null &&
				card.Attributes.TryGetResourceAttribute(HealthAttributeID, out resource);

			if (!nowHasHealth)
			{
				bool changed = card.HasHealth;
				card.HasHealth = false;
				card.HealthFraction = 0.0f;
				card.HealthValueText = string.Empty;
				card.LastHealthCurrent = int.MinValue;
				card.LastHealthMax = int.MinValue;
				return changed;
			}

			int current = Mathf.RoundToInt(resource.CurrentValue);
			int max = resource.FinalValue;

			if (card.HasHealth && current == card.LastHealthCurrent && max == card.LastHealthMax)
			{
				return false;
			}

			card.HasHealth = true;
			card.LastHealthCurrent = current;
			card.LastHealthMax = max;
			card.HealthFraction = max > 0 ? Mathf.Clamp01(resource.CurrentValue / resource.FinalValueAsFloat) : 0.0f;
			card.HealthValueText = current + "/" + max;
			return true;
		}

		/// <summary>
		/// Writes both cards' tracked state into the current visual tree.
		/// </summary>
		/// <remarks>
		/// Called from <see cref="OnAfterShow"/> and <see cref="OnAfterStarting"/>.
		/// <c>OnAfterShow</c> runs on every open; <c>OnAfterStarting</c> runs once when the tree
		/// first exists and again only if it is genuinely replaced, when both fire. Writing the
		/// same state twice is harmless.
		/// </remarks>
		private void ApplyTargetState()
		{
			ApplyCardState(hoverCard);
			ApplyCardState(pinnedCard);
		}

		/// <summary>
		/// Writes one card's tracked state into its elements, and shows or hides the card by
		/// whether it frames anything.
		/// </summary>
		/// <param name="card">The card to paint.</param>
		private void ApplyCardState(TargetCard card)
		{
			if (card.Root != null)
			{
				card.Root.style.display = card.HasTarget ? DisplayStyle.Flex : DisplayStyle.None;
			}

			if (!card.HasTarget)
			{
				return;
			}

			if (card.NameLabel != null)
			{
				card.NameLabel.text = card.DisplayName;
			}

			ApplyStandingElements(card);
			ApplyHealthElements(card);
			ApplyBuffElements(card);
		}

		/// <summary>
		/// Writes a card's standing — name colour, mark, badge and faction name — into its elements.
		/// </summary>
		/// <param name="card">The card to paint.</param>
		private static void ApplyStandingElements(TargetCard card)
		{
			if (card.NameLabel != null)
			{
				card.NameLabel.style.color = card.DisplayColor;
			}

			if (card.MarkElement != null)
			{
				for (int i = 1; i < MarkClasses.Length; ++i)
				{
					card.MarkElement.EnableInClassList(MarkClasses[i], (int)card.DisplayMark == i);
				}
				card.MarkElement.style.unityBackgroundImageTintColor = card.DisplayColor;
				card.MarkElement.style.display = card.DisplayMark != NameplateMark.None
					? DisplayStyle.Flex
					: DisplayStyle.None;
			}

			if (card.FactionLabel != null)
			{
				card.FactionLabel.text = card.DisplayFaction;
				card.FactionLabel.style.display = string.IsNullOrEmpty(card.DisplayFaction)
					? DisplayStyle.None
					: DisplayStyle.Flex;
			}

			if (card.ReasonLabel != null)
			{
				card.ReasonLabel.text = card.DisplayReason;
				card.ReasonLabel.style.display = string.IsNullOrEmpty(card.DisplayReason)
					? DisplayStyle.None
					: DisplayStyle.Flex;
			}
		}

		/// <summary>
		/// Writes a card's tracked health values into its health elements.
		/// </summary>
		/// <param name="card">The card to paint.</param>
		private static void ApplyHealthElements(TargetCard card)
		{
			if (card.HealthBar != null)
			{
				card.HealthBar.style.display = card.HasHealth ? DisplayStyle.Flex : DisplayStyle.None;
			}
			if (card.HealthFill != null)
			{
				card.HealthFill.style.width = Length.Percent(Mathf.Clamp01(card.HealthFraction) * 100.0f);
			}
			if (card.HealthText != null)
			{
				// Was declared in the UXML and never written; the numbers were concatenated onto
				// the name label instead, which is what made the name allocate every tick.
				card.HealthText.text = card.HealthValueText;
			}
		}

		/// <summary>
		/// Reconciles a card's pooled buff/debuff icons with its observed-buff model.
		/// </summary>
		/// <param name="card">The card to paint.</param>
		/// <remarks>
		/// Icons are POOLED, and the pool is shared by both cards. A target swap detaches the
		/// icons the previous target was using and re-binds them, so switching targets in a
		/// crowded fight allocates nothing: no <c>VisualElement</c>, no callback closure, no
		/// style object. Only a pair of targets carrying more buffs than any pair so far grows the
		/// pool.
		/// </remarks>
		private void ApplyBuffElements(TargetCard card)
		{
			if (card.BuffList == null || card.DebuffList == null)
			{
				return;
			}

			ReleaseIcons(card.ActiveBuffIcons);
			ReleaseIcons(card.ActiveDebuffIcons);

			float elapsed = Time.unscaledTime - card.ObservedBuffCaptureTime;

			for (int i = 0; i < card.ObservedBuffModel.Count; ++i)
			{
				ObservedBuffEntry entry = card.ObservedBuffModel[i];

				// The Buffs module's template, read through the core view.
				if (!CachedScriptableObject.TryGetByID(entry.TemplateID, out CachedScriptableObject cached) ||
					!(cached is IBuffTemplateInfo template))
				{
					continue;
				}

				float fraction = entry.TotalSeconds > 0.0f
					? Mathf.Clamp01((entry.RemainingSeconds - elapsed) / entry.TotalSeconds)
					: 1.0f;

				BuffIcon icon = RentIcon();
				BindIcon(icon, template, entry.Stacks, fraction);

				if (template.IsDebuff)
				{
					card.DebuffList.Add(icon.Root);
					card.ActiveDebuffIcons.Add(icon);
				}
				else
				{
					card.BuffList.Add(icon.Root);
					card.ActiveBuffIcons.Add(icon);
				}
			}

			card.BuffList.style.display = card.ActiveBuffIcons.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
			card.DebuffList.style.display = card.ActiveDebuffIcons.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
		}

		/// <summary>
		/// Finds a card's rendered icon for a template ID, or null.
		/// </summary>
		/// <param name="card">The card whose strips to search.</param>
		/// <param name="templateID">The buff template ID.</param>
		private static BuffIcon FindIcon(TargetCard card, int templateID)
		{
			for (int i = 0; i < card.ActiveBuffIcons.Count; ++i)
			{
				if (card.ActiveBuffIcons[i].Template != null && card.ActiveBuffIcons[i].Template.ID == templateID)
				{
					return card.ActiveBuffIcons[i];
				}
			}
			for (int i = 0; i < card.ActiveDebuffIcons.Count; ++i)
			{
				if (card.ActiveDebuffIcons[i].Template != null && card.ActiveDebuffIcons[i].Template.ID == templateID)
				{
					return card.ActiveDebuffIcons[i];
				}
			}
			return null;
		}

		/// <summary>
		/// Detaches every icon in a list and returns them to the pool.
		/// </summary>
		/// <param name="icons">The icons to release.</param>
		private void ReleaseIcons(List<BuffIcon> icons)
		{
			for (int i = 0; i < icons.Count; ++i)
			{
				BuffIcon icon = icons[i];
				icon.Root?.RemoveFromHierarchy();
				icon.Template = null;
				iconPool.Add(icon);
			}
			icons.Clear();
		}

		/// <summary>
		/// Takes an icon from the pool, creating one only if the pool is empty.
		/// </summary>
		private BuffIcon RentIcon()
		{
			int last = iconPool.Count - 1;
			if (last >= 0)
			{
				BuffIcon pooled = iconPool[last];
				iconPool.RemoveAt(last);
				return pooled;
			}
			return CreateIcon();
		}

		/// <summary>
		/// Builds the visual elements for one pooled buff icon.
		/// </summary>
		/// <returns>The new icon.</returns>
		/// <remarks>
		/// The hover callbacks are registered ONCE, here, and read the icon's current template at
		/// invocation time. Registering them per bind would attach a new closure on every target
		/// swap and leak one handler per swap onto an element that is never destroyed.
		/// </remarks>
		private BuffIcon CreateIcon()
		{
			VisualElement groupRoot = new VisualElement();
			groupRoot.AddToClassList(GROUP_CLASS);

			VisualElement fill = new VisualElement();
			fill.AddToClassList(GROUP_FILL_CLASS);
			groupRoot.Add(fill);

			VisualElement iconElement = new VisualElement();
			iconElement.AddToClassList(GROUP_ICON_CLASS);
			groupRoot.Add(iconElement);

			Label label = new Label(string.Empty);
			label.AddToClassList(GROUP_LABEL_CLASS);
			label.pickingMode = PickingMode.Ignore;
			groupRoot.Add(label);

			BuffIcon icon = new BuffIcon
			{
				Root = groupRoot,
				Fill = fill,
				Icon = iconElement,
				Label = label,
			};

			groupRoot.RegisterCallback<PointerEnterEvent>(evt => OnIconPointerEnter(icon));
			groupRoot.RegisterCallback<PointerLeaveEvent>(evt => OnIconPointerLeave(icon));

			return icon;
		}

		/// <summary>
		/// Binds a pooled icon to a template, stack count and duration fraction.
		/// </summary>
		/// <param name="icon">The icon to bind.</param>
		/// <param name="template">The buff template.</param>
		/// <param name="stacks">Stack count above the base application.</param>
		/// <param name="fraction">Remaining duration fraction (0-1).</param>
		private static void BindIcon(BuffIcon icon, IBuffTemplateInfo template, int stacks, float fraction)
		{
			icon.Template = template;

			if (icon.IsDebuff != template.IsDebuff)
			{
				icon.IsDebuff = template.IsDebuff;
				icon.Root.EnableInClassList(GROUP_DEBUFF_CLASS, template.IsDebuff);
			}

			if (icon.Icon != null)
			{
				icon.Icon.style.backgroundImage = template.Icon != null
					? new StyleBackground(template.Icon)
					: new StyleBackground();
			}
			if (icon.Fill != null)
			{
				icon.Fill.style.height = Length.Percent(Mathf.Clamp01(fraction) * 100.0f);
			}
			if (icon.Label != null)
			{
				// Stacks counts applications ABOVE the base one, so one application shows nothing.
				icon.Label.text = stacks > 0 ? (stacks + 1).ToString() : string.Empty;
			}
		}

		/// <summary>
		/// Opens the buff tooltip for a hovered target buff icon.
		/// </summary>
		/// <param name="icon">The hovered icon.</param>
		private void OnIconPointerEnter(BuffIcon icon)
		{
			TooltipContent content = BuildIconTooltip(icon);
			if (content == null || !UIManager.TryGetTK(TOOLTIP_NAME, out UITKTooltip tooltip))
			{
				return;
			}
			tooltip.Open(content, icon.Root);

			/* Time Left counts down while the pointer rests on the icon, from the same locally counted-down
			 * observed entries the fills use; four times a second, only while this icon still owns the tooltip. */
			iconHoverRefresh?.Pause();
			iconHoverRefresh = icon.Root.schedule.Execute(() =>
			{
				if (UIManager.TryGetTK(TOOLTIP_NAME, out UITKTooltip open))
				{
					TooltipContent live = BuildIconTooltip(icon);
					if (live != null)
					{
						open.RefreshLive(icon.Root, live);
					}
				}
			}).Every(IconHoverRefreshMilliseconds);
		}

		/// <summary>How often an open target buff tooltip is rewritten while hovered, milliseconds.</summary>
		private const long IconHoverRefreshMilliseconds = 250;

		/// <summary>The hovered target buff icon's tooltip refresh, paused when the pointer leaves.</summary>
		private IVisualElementScheduledItem iconHoverRefresh;

		/// <summary>A target buff icon's tooltip: the template, and the time left as this client counts it down.</summary>
		private TooltipContent BuildIconTooltip(BuffIcon icon)
		{
			if (!(icon?.Template is ITooltip source))
			{
				return null;
			}
			TooltipContent content = source.BuildContent();
			TargetCard card = CardOf(icon);
			if (card != null && !icon.Template.IsPermanent)
			{
				float elapsed = Time.unscaledTime - card.ObservedBuffCaptureTime;
				for (int i = 0; i < card.ObservedBuffModel.Count; ++i)
				{
					ObservedBuffEntry entry = card.ObservedBuffModel[i];
					if (entry.TemplateID != icon.Template.ID || entry.TotalSeconds <= 0.0f)
					{
						continue;
					}
					float remaining = entry.RemainingSeconds - elapsed;
					if (remaining > 0.0f)
					{
						content.AddStat("Time Left", $"{remaining:0.#}s", TooltipPriority.LiveState);
					}
					break;
				}
			}
			return content;
		}

		/// <summary>The card an icon sits in (icons are pooled and carry no card), or null.</summary>
		private TargetCard CardOf(BuffIcon icon)
		{
			if (hoverCard?.Root != null && hoverCard.Root.Contains(icon.Root))
			{
				return hoverCard;
			}
			if (pinnedCard?.Root != null && pinnedCard.Root.Contains(icon.Root))
			{
				return pinnedCard;
			}
			return null;
		}

		/// <summary>
		/// Closes the buff tooltip for a target buff icon.
		/// </summary>
		/// <param name="icon">The icon the pointer left.</param>
		private void OnIconPointerLeave(BuffIcon icon)
		{
			iconHoverRefresh?.Pause();
			iconHoverRefresh = null;
			if (UIManager.TryGetTK(TOOLTIP_NAME, out UITKTooltip tooltip))
			{
				tooltip.HideFor(icon.Root);
			}
		}

		/// <summary>
		/// Drops a card's framed target, releases its overhead labels, and hides the card — or
		/// the whole frame, when the other card is empty too.
		/// </summary>
		/// <param name="card">The card to release.</param>
		/// <param name="lastTarget">The previous target transform, if it is still alive.</param>
		/// <remarks>
		/// <para>
		/// <paramref name="lastTarget"/> is tested with Unity's overloaded <c>!=</c>, which reports
		/// a destroyed object as null — so a target that died rather than being deselected takes
		/// the null path and no <c>GetComponent</c> is attempted on a destroyed object. The card
		/// comes down either way, which is the whole point: it used to stay on the corpse.
		/// </para>
		/// <para>
		/// A character the OTHER card still frames keeps its nameplate and outline: the pointer
		/// leaving the pinned character must not take down labels the pin is holding up, and
		/// releasing a pin while the pointer rests on that character must not either.
		/// </para>
		/// </remarks>
		private void ReleaseCard(TargetCard card, Transform lastTarget)
		{
			if (ReferenceEquals(card, hoverCard))
			{
				TargetOutline.Clear();
			}

			if (lastTarget != null)
			{
				TargetCard other = ReferenceEquals(card, hoverCard) ? pinnedCard : hoverCard;
				bool framedElsewhere = ReferenceEquals(other.Target, lastTarget);

				if (!framedElsewhere)
				{
					ICharacter character = lastTarget.GetComponent<ICharacter>();
					if (character != null)
					{
						/* One rule for "does this nameplate stay up when it stops being the
						 * target", shared with the sweep that puts nameplates up in the first
						 * place. It used to be answered here alone — own character, own pet —
						 * and once NPCs in range kept theirs too, answering it in two places meant
						 * an untargeted NPC beside the player blinked off for a sweep before
						 * coming back. */
						if (!ClientNameplateDisplay.ShouldStayVisible(character) &&
							character.CharacterNameplate != null)
						{
							character.CharacterNameplate.Visible = false;
						}
					}
				}
			}

			/* The original returned EARLY when the last target was the local player or their own
			 * pet, so the overhead label was never released and the frame never hid — it just
			 * stopped updating. Keeping the nameplate visible and taking down the card are
			 * separate decisions; only the first one depends on who the target was. */
			ReleaseOverheadNameplate(card);

			card.ClearModel();
			ReleaseIcons(card.ActiveBuffIcons);
			ReleaseIcons(card.ActiveDebuffIcons);

			if (!hoverCard.HasTarget && !pinnedCard.HasTarget)
			{
				Hide();
				return;
			}

			if (Visible)
			{
				ApplyCardState(card);
			}
		}

		/// <summary>
		/// Takes down the plate this card raised over a non-character target.
		/// </summary>
		/// <param name="card">The card whose plate to release.</param>
		/// <remarks>
		/// Only plates the card raised itself are taken down. A CHARACTER's plate is released
		/// through <see cref="ClientNameplateDisplay.ShouldStayVisible"/> in
		/// <see cref="ReleaseCard"/> instead, because the range sweep may want it left up — an
		/// interactable's plate has no such second owner, so untargeting is the whole rule.
		/// </remarks>
		private static void ReleaseOverheadNameplate(TargetCard card)
		{
			if (card.OverheadNameplate != null)
			{
				card.OverheadNameplate.Visible = false;
				card.OverheadNameplate = null;
			}
		}

		/// <summary>
		/// Raises a character's authored nameplate, in the frame's faction colour.
		/// </summary>
		/// <param name="character">The character, or null for nothing.</param>
		/// <param name="color">The faction standing colour the plate is tinted with.</param>
		private static void ShowCharacterNameplate(ICharacter character, Color color)
		{
			Nameplate plate = character?.CharacterNameplate;
			if (plate == null)
			{
				return;
			}

			plate.AllianceTint = color;
			plate.Visible = true;
		}

		/// <summary>
		/// Raises the overhead nameplate for a card's target: a character's own plate in its
		/// faction colour, or a plate over an interactable.
		/// </summary>
		/// <param name="card">The card whose target to label.</param>
		/// <remarks>
		/// Only reached from the CHANGE path. The plate over an interactable is built once and
		/// then belongs to the interactable, so hovering the same crate twice reuses it; the
		/// update path used to run this twenty times a second and destroy and rebuild a pooled
		/// label object every time.
		/// </remarks>
		private void UpdateOverheadNameplate(TargetCard card)
		{
			ReleaseOverheadNameplate(card);

			Transform target = card.Target;
			if (target == null)
			{
				return;
			}

			if (card.Character != null)
			{
				// The card's standing was resolved by the plates' own rule, so the plate keeps the colour the sweep gives it.
				ShowCharacterNameplate(card.Character, card.DisplayColor);
			}
			else if (card.Interactable is Interactable interactable)
			{
				/* Built on demand and kept by the interactable, so the rows it authored — its name
				 * and what it is — are written once at Awake rather than reassembled into a string
				 * here on every hover. Nothing to raise for an interactable with no plate to hang:
				 * EnsureNameplate only fails when the object is already gone. */
				Nameplate plate = interactable.EnsureNameplate();
				if (plate != null)
				{
					plate.Visible = true;
					card.OverheadNameplate = plate;
				}
			}
		}
	}
}
