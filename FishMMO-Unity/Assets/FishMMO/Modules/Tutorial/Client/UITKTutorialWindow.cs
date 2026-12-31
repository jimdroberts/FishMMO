using Nucleus.Transports;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// The tutorial's window with the cursor free: the choice of the starting ability, and the field guide. Binds to
	/// <c>UITutorialWindow.uxml</c> / <c>UITutorialWindow.uss</c>.
	/// </summary>
	public class UITKTutorialWindow : UITKCharacterControl
	{
		/// <summary>The control's registered name.</summary>
		public const string ControlName = "UITutorialWindow";

		private const string CSS_HIDDEN = "tutorial-window-hidden";
		private const string CSS_PICKED = "tutorial-option--picked";

		/// <summary>Seconds a pick waits for its answer before it can be made again.</summary>
		private const float AnswerSeconds = 5f;

		private Label title, subtitle;
		private VisualElement choicePage, guidePage;
		private Button choose, later, close;
		private TutorialTemplate tutorial;
		private int picked;
		private bool choosing;
		private bool putOff;
		private float waitUntil;

		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			title = root.Q<Label>("tutorial-window-title");
			subtitle = root.Q<Label>("tutorial-window-subtitle");
			choicePage = root.Q("tutorial-window-choice");
			guidePage = root.Q("tutorial-window-guide");
			choose = root.Q<Button>("tutorial-window-choose");
			later = root.Q<Button>("tutorial-window-later");
			close = root.Q<Button>("tutorial-window-close");
			if (choose != null)
			{
				choose.clicked += Choose;
			}
			if (later != null)
			{
				later.clicked += () =>
				{
					putOff = true;
					Hide();
				};
			}
			if (close != null)
			{
				close.clicked += Hide;
			}
		}

		public override void OnPostUnsetCharacter()
		{
			base.OnPostUnsetCharacter();
			putOff = false;
			CloseChoice();
			Hide();
		}

		// ── The choice ────────────────────────────────────────────────────────

		/// <summary>Shows the starting abilities. <paramref name="mayWait"/>: out in the world the player may put it off.</summary>
		/// <param name="asked">The player asked for it (the game menu), so having put it off does not count.</param>
		public void OpenChoice(TutorialTemplate from, bool mayWait, bool asked = false)
		{
			if (from == null || from.StartingAbilities.Count == 0 || (putOff && !asked))
			{
				return;
			}
			// An answer that did not settle it: pick again.
			waitUntil = 0f;
			if (!choosing || tutorial != from)
			{
				tutorial = from;
				picked = 0;
				BuildChoice();
			}
			choosing = true;
			title.text = "Choose how you fight";
			subtitle.text = mayWait
				? "One of these is yours to begin with, together with a sword. Merchants sell the others."
				: "One of these is yours to begin with, beside your fists. Merchants sell the others.";
			choicePage.RemoveFromClassList(CSS_HIDDEN);
			guidePage.AddToClassList(CSS_HIDDEN);
			choose.RemoveFromClassList(CSS_HIDDEN);
			later.EnableInClassList(CSS_HIDDEN, !mayWait);
			close.AddToClassList(CSS_HIDDEN);
			CloseOnEscape = false;
			Show();
			ShowPicked();
		}

		/// <summary>The choice is made, or there is none.</summary>
		public void CloseChoice()
		{
			if (!choosing)
			{
				return;
			}
			choosing = false;
			putOff = false;
			tutorial = null;
			if (UIManager.TryGetTK("UITooltip", out UITKTooltip tooltip))
			{
				tooltip.Hide();
			}
			Hide();
		}

		private void BuildChoice()
		{
			choicePage.Clear();
			foreach (TutorialAbilityOption option in tutorial.StartingAbilities)
			{
				if (option?.Ability == null)
				{
					continue;
				}
				AbilityTemplate ability = option.Ability;
				var button = new Button { name = $"option-{ability.ID}" };
				button.AddToClassList("tutorial-option");
				button.userData = ability.ID;
				var icon = new VisualElement { pickingMode = PickingMode.Ignore };
				icon.AddToClassList("tutorial-option-icon");
				if (ability.Icon != null)
				{
					icon.style.backgroundImage = new StyleBackground(ability.Icon);
				}
				button.Add(icon);
				var words = new VisualElement { pickingMode = PickingMode.Ignore };
				words.AddToClassList("tutorial-option-words");
				words.Add(Line(ability.Name, "tutorial-option-name"));
				words.Add(Line(option.GoodFor, "tutorial-option-use"));
				button.Add(words);
				button.clicked += () =>
				{
					picked = ability.ID;
					ShowPicked();
				};
				button.RegisterCallback<PointerEnterEvent>(_ =>
				{
					if (UIManager.TryGetTK("UITooltip", out UITKTooltip tooltip))
					{
						tooltip.Open(ability, button);
					}
				});
				button.RegisterCallback<PointerLeaveEvent>(_ =>
				{
					if (UIManager.TryGetTK("UITooltip", out UITKTooltip tooltip))
					{
						tooltip.HideFor(button);
					}
				});
				choicePage.Add(button);
			}
		}

		private static Label Line(string text, string style)
		{
			var label = new Label(text) { pickingMode = PickingMode.Ignore };
			label.AddToClassList(style);
			return label;
		}

		private void ShowPicked()
		{
			foreach (VisualElement option in choicePage.Children())
			{
				option.EnableInClassList(CSS_PICKED, option.userData is int id && id == picked);
			}
			AbilityTemplate ability = picked != 0 ? AbilityTemplate.Get<AbilityTemplate>(picked) : null;
			bool waiting = Time.unscaledTime < waitUntil;
			choose.text = ability != null ? $"Take {ability.Name}" : "Pick one";
			choose.SetEnabled(ability != null && !waiting);
		}

		private void Choose()
		{
			if (picked == 0 || !choosing || Time.unscaledTime < waitUntil)
			{
				return;
			}
			waitUntil = Time.unscaledTime + AnswerSeconds;
			Client.Broadcast(new TutorialChooseAbilityBroadcast { AbilityTemplateID = picked }, Channel.Reliable);
			ShowPicked();
		}

		protected override void OnTick()
		{
			if (choosing && waitUntil > 0f && Time.unscaledTime >= waitUntil)
			{
				waitUntil = 0f;
				ShowPicked();
			}
		}

		// ── The field guide ───────────────────────────────────────────────────

		/// <summary>Shows every window and key, as bound now.</summary>
		public void OpenGuide()
		{
			if (choosing && Visible)
			{
				return;
			}
			title.text = "Field guide";
			subtitle.text = "Every window, and the key that opens it. Options has them all under Key Bindings.";
			guidePage.Clear();
			foreach (TutorialGuide.Entry entry in TutorialGuide.Entries)
			{
				VisualElement row = UITKTutorial.GuideRow(entry, false);
				row.Add(Line(entry.About, "tutorial-guide-about"));
				guidePage.Add(row);
			}
			guidePage.RemoveFromClassList(CSS_HIDDEN);
			choicePage.AddToClassList(CSS_HIDDEN);
			choose.AddToClassList(CSS_HIDDEN);
			later.AddToClassList(CSS_HIDDEN);
			close.RemoveFromClassList(CSS_HIDDEN);
			CloseOnEscape = true;
			Show();
		}
	}
}
