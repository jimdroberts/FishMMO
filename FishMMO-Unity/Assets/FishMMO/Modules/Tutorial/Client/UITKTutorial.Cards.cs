using System.Collections.Generic;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>The cards: those a step asks to be read, and the short explanations of the open world.</summary>
	public partial class UITKTutorial
	{
		/// <summary>Seconds a card stays at least, so that a key held for something else does not turn it.</summary>
		private const float CardSeconds = 0.8f;

		/// <summary>Seconds a tip stays when nobody clicks it away.</summary>
		private const float TipSeconds = 18f;

		private VisualElement card, cardText;
		private Label cardTitle, cardCount;
		private Button cardNext;
		private readonly List<TutorialCard> cards = new List<TutorialCard>();
		private int cardIndex;
		private float cardSince;
		/// <summary>The bit of the tip shown, or -1 for the cards of a step.</summary>
		private int tipShown = -1;
		private float tipCheckAt;

		/// <summary>What the card shown wants lit; null when none is shown or it wants nothing.</summary>
		private string CardHighlight => cards.Count > 0 && !string.IsNullOrEmpty(cards[cardIndex].Highlight) ? cards[cardIndex].Highlight : null;

		private void StartCards(VisualElement root)
		{
			card = root.Q("tutorial-card");
			cardTitle = root.Q<Label>("tutorial-card-title");
			cardText = root.Q("tutorial-card-text");
			cardCount = root.Q<Label>("tutorial-card-count");
			cardNext = root.Q<Button>("tutorial-card-next");
			if (cardNext != null)
			{
				cardNext.clicked += NextCard;
			}
		}

		private void ReadCards(IReadOnlyList<TutorialCard> which, int tip = -1)
		{
			cards.Clear();
			foreach (TutorialCard one in which)
			{
				if (one != null)
				{
					cards.Add(one);
				}
			}
			cardIndex = 0;
			tipShown = tip;
			cardSince = Time.unscaledTime;
			RedrawCard();
			if (cards.Count == 0 && tip < 0)
			{
				Report();
			}
		}

		private void RedrawCard()
		{
			if (card == null || cards.Count == 0)
			{
				return;
			}
			TutorialCard shown = cards[cardIndex];
			cardTitle.text = shown.Title;
			Write(cardText, shown.Text);
			cardCount.text = cards.Count > 1 ? $"{cardIndex + 1} of {cards.Count}" : string.Empty;
			cardNext.text = tipShown >= 0 ? "Got it" : $"Next ({TutorialText.KeyName("Jump")})";
			card.EnableInClassList("tutorial-card--tip", tipShown >= 0);
		}

		private void NextCard()
		{
			if (cards.Count == 0)
			{
				return;
			}
			cardSince = Time.unscaledTime;
			if (++cardIndex < cards.Count)
			{
				RedrawCard();
				return;
			}
			int tip = tipShown;
			ForgetCards();
			if (tip < 0 && Step != null && step.Goal == TutorialGoal.ReadCards)
			{
				Report();
			}
		}

		private void ForgetCards()
		{
			cards.Clear();
			cardIndex = 0;
			tipShown = -1;
			card?.AddToClassList(CSS_HIDDEN);
		}

		/// <summary>The cards of a step go with it; a tip stays.</summary>
		private void DropStepCards()
		{
			if (tipShown < 0)
			{
				ForgetCards();
			}
		}

		private void TickCards()
		{
			bool shown = cards.Count > 0 && film == null && !FilmAwaited;
			card?.EnableInClassList(CSS_HIDDEN, !shown);
			if (!shown)
			{
				return;
			}
			float age = Time.unscaledTime - cardSince;
			if (tipShown >= 0)
			{
				if (age > TipSeconds)
				{
					NextCard();
				}
				return;
			}
			InputAction jump = PlayerInputController.Controls?.asset.FindAction("Player/Jump");
			if (age > CardSeconds && jump != null && jump.WasPressedThisFrame() && !UIManager.InputControlHasFocus())
			{
				NextCard();
			}
		}

		// ── Tips in the open world ────────────────────────────────────────────

		private void TickTips()
		{
			if (state != TutorialState.Done || cards.Count > 0 || Time.unscaledTime < tipCheckAt)
			{
				return;
			}
			tipCheckAt = Time.unscaledTime + 0.4f;
			if (!ClientSettings.GetGameplayToggle(ClientSettings.ShowTipsKey) || FilmAwaited)
			{
				return;
			}
			if (!Seen(TutorialGuide.WelcomeBit))
			{
				ShowTip(TutorialGuide.WelcomeBit, Welcome);
				return;
			}
			foreach (TutorialGuide.Tip tip in TutorialGuide.Tips)
			{
				if (!Seen(tip.Bit) && (tip.Window != null ? IsOpen(tip.Window) : tip.When != null && tip.When(Character)))
				{
					ShowTip(tip.Bit, new[] { new TutorialCard { Title = tip.Title, Text = tip.Text } });
					return;
				}
			}
		}

		private static readonly TutorialCard[] Welcome =
		{
			new TutorialCard
			{
				Title = "Welcome. The world is yours.",
				Text = "Three things to begin with: see what the merchant sells, look at the map with [WorldMap], and follow the road out of town. " +
					"[Menu] has a field guide with every window and its key.",
			},
		};

		private bool Seen(byte bit) => (tipsSeen & (1L << bit)) != 0;

		private void ShowTip(byte bit, IReadOnlyList<TutorialCard> which)
		{
			tipsSeen |= 1L << bit;
			ReadCards(which, bit);
			Client.Broadcast(new TutorialTipSeenBroadcast { Tip = bit }, Channel.Reliable);
		}
	}
}
