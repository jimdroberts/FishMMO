using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// The tutorial on the player's side: the instruction, what lights up, the arrow to the next place, the films, the cards,
	/// and later the short explanations in the open world. Binds to <c>UITutorial.uxml</c> / <c>UITutorial.uss</c>.
	/// </summary>
	/// <remarks>
	/// The server says which step the player is at (<see cref="TutorialStateBroadcast"/>) and judges it; this window only
	/// shows it, and reports the few things that are its word: a film over, windows opened, cards read. The ability choice
	/// and the field guide are a window of their own (<see cref="UITKTutorialWindow"/>), because they free the cursor.
	/// </remarks>
	public partial class UITKTutorial : UITKCharacterControl
	{
		/// <summary>The control's registered name.</summary>
		public const string ControlName = "UITutorial";

		private const string CSS_HIDDEN = "tutorial-hidden";

		/// <summary>Seconds between asking where the character stands, until the server has answered.</summary>
		private const float AskAgainSeconds = 3f;

		/// <summary>Seconds after which a report the server has not acted on is made again.</summary>
		private const float ReportAgainSeconds = 2f;

		protected override UITKPanelLayer Layer => UITKPanelLayer.Hud;

		private VisualElement frames, pointer, bar, textRow, hintRow, list, pips;
		private Label pointerDistance, shoutLabel;

		private float askAgainAt;
		private bool answered;
		private TutorialState state;
		private TutorialTemplate tutorial;
		private TutorialStage stage;
		private int stepIndex = -1;
		private TutorialStep step;
		private float stepSince;
		private int progress;
		private long tipsSeen;
		private bool stepDone;
		private float reportAgainAt;
		private readonly HashSet<string> opened = new HashSet<string>();
		private readonly HashSet<string> wasOpen = new HashSet<string>();
		/// <summary>Whether the windows of this step have been looked at once.</summary>
		private bool seenStep;
		private TutorialFigures figures;
		private GameObject ring;
		private float nextShoutAt;
		private int shoutIndex;
		private bool wasGamepad;

		/// <summary>Where the character stands with its tutorial, as last heard.</summary>
		public TutorialState State => state;

		public TutorialTemplate Tutorial => tutorial;

		/// <summary>The step to do; null when none is.</summary>
		public TutorialStep Step => state == TutorialState.Playing ? step : null;

		public int StepIndex => stepIndex;

		/// <summary>Whether a film is playing.</summary>
		public bool InFilm => film != null;

		// ── Lifecycle ─────────────────────────────────────────────────────────

		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			frames = root.Q("tutorial-frames");
			pointer = root.Q("tutorial-pointer");
			pointerDistance = root.Q<Label>("tutorial-pointer-distance");
			bar = root.Q("tutorial-bar");
			textRow = root.Q("tutorial-text");
			hintRow = root.Q("tutorial-hint");
			list = root.Q("tutorial-list");
			pips = root.Q("tutorial-pips");
			shoutLabel = root.Q<Label>("tutorial-shout");
			StartCards(root);
			StartFilms(root);
		}

		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<TutorialStateBroadcast>(OnState);
			PlayerInputController.OnBindingsChanged += Redraw;
		}

		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<TutorialStateBroadcast>(OnState);
			PlayerInputController.OnBindingsChanged -= Redraw;
		}

		public override void OnPostSetCharacter()
		{
			base.OnPostSetCharacter();
			answered = false;
			askAgainAt = 0f;
		}

		public override void OnPostUnsetCharacter()
		{
			base.OnPostUnsetCharacter();
			Forget();
			Hide();
		}

		public override void OnDestroying()
		{
			PlayerInputController.OnBindingsChanged -= Redraw;
			Forget();
			base.OnDestroying();
		}

		/// <summary>Lets go of everything drawn and held: the character is gone.</summary>
		private void Forget()
		{
			EndFilm();
			ForgetCards();
			LeaveStep();
			figures?.Dispose();
			figures = null;
			state = TutorialState.None;
			tutorial = null;
			stage = null;
			stepIndex = -1;
			step = null;
			wasOpen.Clear();
			TutorialClient.ShowMenuEntries(false, false);
			if (UIManager.TryGetTK(UITKTutorialWindow.ControlName, out UITKTutorialWindow window))
			{
				window.CloseChoice();
			}
		}

		// ── What the server says ──────────────────────────────────────────────

		private void OnState(in MessageContext context, TutorialStateBroadcast msg)
		{
			if (Character == null)
			{
				return;
			}
			answered = true;
			state = msg.State;
			tipsSeen = msg.TipsSeen;
			tutorial = TutorialTemplate.Get<TutorialTemplate>(msg.TemplateID);
			progress = msg.Progress;
			Show();

			int index = state == TutorialState.Playing ? msg.Step : -1;
			if (index != stepIndex)
			{
				LeaveStep();
				stepIndex = index;
				step = tutorial != null ? tutorial.StepAt(index) : null;
				if (step != null)
				{
					BeginStep();
				}
			}
			TutorialClient.ShowMenuEntries(state == TutorialState.Playing, OwesChoice);
			if (UIManager.TryGetTK(UITKTutorialWindow.ControlName, out UITKTutorialWindow window))
			{
				if (OwesChoice)
				{
					window.OpenChoice(tutorial, state == TutorialState.ChoiceOwed);
				}
				else
				{
					window.CloseChoice();
				}
			}
			Redraw();
		}

		/// <summary>Whether a starting ability is to be picked now.</summary>
		public bool OwesChoice => tutorial != null && (state == TutorialState.ChoiceOwed || (Step != null && Step.Goal == TutorialGoal.ChooseAbility));

		private void BeginStep()
		{
			stepSince = Time.unscaledTime;
			stepDone = false;
			opened.Clear();
			seenStep = false;
			if (step.Goal == TutorialGoal.ReadCards)
			{
				ReadCards(step.Cards);
			}
			if (step.Phase > 1)
			{
				figures?.SendAway();
			}
		}

		private void LeaveStep()
		{
			TutorialGroundRing.Remove(ref ring);
			DropStepCards();
			shoutLabel?.AddToClassList(CSS_HIDDEN);
		}

		/// <summary>Tells the server that what is this client's word is done.</summary>
		private void Report()
		{
			stepDone = true;
			reportAgainAt = Time.unscaledTime + ReportAgainSeconds;
			Client.Broadcast(new TutorialReportBroadcast { Step = stepIndex, Report = TutorialReport.StepDone }, Channel.Reliable);
		}

		// ── Every frame ───────────────────────────────────────────────────────

		protected override void OnTick()
		{
			if (Character == null || Client == null)
			{
				return;
			}
			float now = Time.unscaledTime;
			if (!answered && now >= askAgainAt)
			{
				askAgainAt = now + AskAgainSeconds;
				Client.Broadcast(new TutorialReadyBroadcast(), Channel.Reliable);
			}
			if (!answered)
			{
				return;
			}
			if (stepDone && step != null && now >= reportAgainAt)
			{
				Report();
			}

			if (state == TutorialState.Playing && stage == null)
			{
				stage = TutorialStage.In(Character.GameObject.scene);
			}
			if (step != null && stage != null)
			{
				TickFilm();
				TickFigures();
				TickRing();
			}
			if (film == null && filmShown && now >= blackUntil)
			{
				EndFilm();
			}
			if (film == null)
			{
				TickWindows();
				TickTips();
			}
			TickCards();
			TickBar(now);
			TickPointer();
			TickFrames();
		}

		private void LateUpdate()
		{
			figures?.LateTick(Time.deltaTime);
		}

		private void TickBar(float now)
		{
			bool shown = Step != null && film == null && !FilmAwaited && step.Goal != TutorialGoal.ReadCards && !string.IsNullOrEmpty(step.Text);
			bar?.EnableInClassList(CSS_HIDDEN, !shown);
			if (!shown)
			{
				return;
			}
			hintRow?.EnableInClassList(CSS_HIDDEN, string.IsNullOrEmpty(step.Hint) || now - stepSince < step.HintSeconds);
			if (wasGamepad != TutorialText.UsesGamepad)
			{
				Redraw();
			}
		}

		/// <summary>Writes the instruction anew: the step changed, a key was bound to something else, another device is used.</summary>
		private void Redraw()
		{
			wasGamepad = TutorialText.UsesGamepad;
			if (Step == null)
			{
				bar?.AddToClassList(CSS_HIDDEN);
				return;
			}
			Write(textRow, step.Count > 1 && step.Goal == TutorialGoal.Hit ? $"{step.Text} {Mathf.Min(progress, step.Count)} of {step.Count}." : step.Text);
			Write(hintRow, step.Hint);
			WriteList();
			WritePips();
			RedrawCard();
			WriteSkip();
		}

		/// <summary>Fills <paramref name="row"/> with the words and keys of <paramref name="text"/>.</summary>
		internal static void Write(VisualElement row, string text)
		{
			if (row == null)
			{
				return;
			}
			row.Clear();
			foreach (TutorialText.Piece piece in TutorialText.Split(text, TutorialText.KeyName))
			{
				var label = new Label(piece.Text) { pickingMode = PickingMode.Ignore };
				label.AddToClassList(piece.IsKey ? "tutorial-key" : "tutorial-word");
				if (piece.Joined && !piece.IsKey)
				{
					label.AddToClassList("tutorial-word--joined");
				}
				row.Add(label);
			}
		}

		private void WritePips()
		{
			if (pips == null)
			{
				return;
			}
			pips.Clear();
			for (int phase = 1; phase <= 5; ++phase)
			{
				var pip = new VisualElement { pickingMode = PickingMode.Ignore };
				pip.AddToClassList("tutorial-pip");
				pip.EnableInClassList("tutorial-pip--done", phase < step.Phase);
				pip.EnableInClassList("tutorial-pip--now", phase == step.Phase);
				pips.Add(pip);
			}
		}

		// ── Windows to open ───────────────────────────────────────────────────

		private void WriteList()
		{
			if (list == null)
			{
				return;
			}
			list.Clear();
			bool shown = step.Goal == TutorialGoal.OpenWindows && step.Windows.Count > 2;
			list.EnableInClassList(CSS_HIDDEN, !shown);
			if (!shown)
			{
				return;
			}
			foreach (TutorialGuide.Entry entry in TutorialGuide.Entries)
			{
				if (entry.Window != null && step.Windows.Contains(entry.Window))
				{
					list.Add(GuideRow(entry, opened.Contains(entry.Window)));
				}
			}
		}

		/// <summary>A key and what it opens.</summary>
		internal static VisualElement GuideRow(TutorialGuide.Entry entry, bool done)
		{
			var row = new VisualElement { pickingMode = PickingMode.Ignore };
			row.AddToClassList("tutorial-list-row");
			row.EnableInClassList("tutorial-list-row--done", done);
			var key = new Label(TutorialText.KeyName(entry.Action)) { pickingMode = PickingMode.Ignore };
			key.AddToClassList("tutorial-key");
			row.Add(key);
			var name = new Label(entry.Name) { pickingMode = PickingMode.Ignore };
			name.AddToClassList("tutorial-word");
			row.Add(name);
			return row;
		}

		/// <summary>Notes the windows that were opened since the last look, for the step and for the tips.</summary>
		private void TickWindows()
		{
			if (Step != null && step.Goal == TutorialGoal.OpenWindows && !stepDone)
			{
				bool changed = false;
				foreach (string window in step.Windows)
				{
					bool open = IsOpen(window);
					// One already open counts, but not the small map, which nearly always is: that one is to be pressed.
					if (window == "UIMinimap" ? seenStep && open != wasOpen.Contains(window) : open)
					{
						changed |= opened.Add(window);
					}
					Note(window, open);
				}
				seenStep = true;
				if (changed)
				{
					WriteList();
				}
				if (opened.Count >= Mathf.Min(step.Count, step.Windows.Count))
				{
					Report();
				}
			}
		}

		private void Note(string window, bool open)
		{
			if (open)
			{
				wasOpen.Add(window);
			}
			else
			{
				wasOpen.Remove(window);
			}
		}

		private static bool IsOpen(string window)
		{
			return UIManager.TryGetTK(window, out UITKControl control) && control.Visible;
		}

		// ── Where to go ───────────────────────────────────────────────────────

		private void TickPointer()
		{
			if (pointer == null)
			{
				return;
			}
			TutorialMarker marker = Step != null && stage != null && film == null && !FilmAwaited && !stepDone ? stage.Find(step.Marker) : null;
			Camera camera = marker != null ? Camera.main : null;
			IPanel panel = Root?.panel;
			if (camera == null || panel == null)
			{
				pointer.AddToClassList(CSS_HIDDEN);
				return;
			}
			Vector3 place = marker.Place.position + Vector3.up * 2.2f;
			Vector3 from = Character.Transform.position;
			float distance = Vector2.Distance(new Vector2(place.x, place.z), new Vector2(from.x, from.z));
			if (distance < Mathf.Min(marker.Radius, 2f))
			{
				pointer.AddToClassList(CSS_HIDDEN);
				return;
			}
			Vector2 at = OnScreen(camera, place, new Vector2(Screen.width, Screen.height));
			Vector2 inPanel = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(at.x, Screen.height - at.y));
			pointer.RemoveFromClassList(CSS_HIDDEN);
			pointer.style.left = inPanel.x;
			pointer.style.top = inPanel.y;
			if (pointerDistance != null)
			{
				string text = $"{Mathf.RoundToInt(distance)} m";
				if (pointerDistance.text != text)
				{
					pointerDistance.text = text;
				}
			}
		}

		/// <summary>Where a place is on the screen, held inside its edges; one behind the camera goes to the nearer side.</summary>
		private static Vector2 OnScreen(Camera camera, Vector3 place, Vector2 size)
		{
			Vector3 at = camera.WorldToScreenPoint(place);
			Vector2 margin = new Vector2(size.x * 0.06f, size.y * 0.2f);
			if (at.z < 0.1f)
			{
				float side = camera.transform.InverseTransformPoint(place).x;
				return new Vector2(side >= 0f ? size.x - margin.x : margin.x, size.y * 0.45f);
			}
			return new Vector2(Mathf.Clamp(at.x, margin.x, size.x - margin.x), Mathf.Clamp(at.y, margin.y, size.y - margin.y));
		}

		// ── What lights up ────────────────────────────────────────────────────

		private static readonly Dictionary<string, string> PartNames = new Dictionary<string, string>
		{
			{ "health", "UIHealthBar" },
			{ "mana", "UIManaBar" },
			{ "stamina", "UIStaminaBar" },
			{ "hotbar", "UIHotkeyBar" },
			{ "minimap", "UIMinimap" },
			{ "chat", "UIChat" },
		};

		private string lit = string.Empty;
		private string[] litParts = System.Array.Empty<string>();

		private void TickFrames()
		{
			if (frames == null)
			{
				return;
			}
			string wanted = film != null || FilmAwaited ? string.Empty : CardHighlight ?? Step?.Highlight ?? string.Empty;
			if (wanted != lit)
			{
				lit = wanted;
				litParts = wanted.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
				frames.Clear();
				foreach (string _ in litParts)
				{
					var made = new VisualElement { pickingMode = PickingMode.Ignore };
					made.AddToClassList("tutorial-frame");
					frames.Add(made);
				}
			}
			float glow = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
			for (int i = 0; i < litParts.Length; ++i)
			{
				VisualElement frame = frames[i];
				bool found = TryFindPart(litParts[i].Trim(), out Rect rect);
				frame.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
				if (found)
				{
					frame.style.left = rect.x - 5f;
					frame.style.top = rect.y - 5f;
					frame.style.width = rect.width + 10f;
					frame.style.height = rect.height + 10f;
					frame.style.opacity = glow;
				}
			}
		}

		/// <summary>The place of a part of the screen on the panel all windows share.</summary>
		private static bool TryFindPart(string part, out Rect rect)
		{
			rect = default;
			if (!PartNames.TryGetValue(part, out string name))
			{
				name = part;
			}
			if (!UIManager.TryGetTK(name, out UITKControl control) || !control.Visible || control.Document == null)
			{
				return false;
			}
			VisualElement root = control.Document.rootVisualElement;
			if (root == null)
			{
				return false;
			}
			foreach (VisualElement child in root.Children())
			{
				Rect bound = child.worldBound;
				if (child.resolvedStyle.display == DisplayStyle.None || float.IsNaN(bound.width) || bound.width < 8f || bound.height < 4f)
				{
					continue;
				}
				rect = rect.width <= 0f ? bound : Rect.MinMaxRect(Mathf.Min(rect.xMin, bound.xMin), Mathf.Min(rect.yMin, bound.yMin),
					Mathf.Max(rect.xMax, bound.xMax), Mathf.Max(rect.yMax, bound.yMax));
			}
			return rect.width > 0f;
		}

		// ── Who runs after the player ─────────────────────────────────────────

		private void TickFigures()
		{
			if (step.Phase == 1 && figures == null && tutorial.Chasers.Count > 0 && stage.Way.Count > 1)
			{
				figures = new TutorialFigures();
				figures.Bring(tutorial.Chasers);
			}
			if (figures == null)
			{
				return;
			}
			if (step.Phase == 1 && film == null && !FilmAwaited)
			{
				figures.Chase(stage.Way, Character.Transform.position, Time.deltaTime);
				Shout();
			}
			figures.Tick(Time.deltaTime);
		}

		private void Shout()
		{
			float now = Time.unscaledTime;
			if (shoutLabel == null || tutorial.Shouts.Count == 0 || now < nextShoutAt)
			{
				return;
			}
			bool say = shoutLabel.ClassListContains(CSS_HIDDEN);
			if (say)
			{
				shoutLabel.text = tutorial.Shouts[shoutIndex++ % tutorial.Shouts.Count];
			}
			shoutLabel.EnableInClassList(CSS_HIDDEN, !say);
			nextShoutAt = now + (say ? 3f : 3.5f);
		}

		private void TickRing()
		{
			if (step.Ring > 0f && ring == null && film == null)
			{
				TutorialMarker marker = stage.Find(step.Marker);
				if (marker != null)
				{
					ring = TutorialGroundRing.Create(marker.Place, step.Ring);
				}
			}
		}

		// ── Leaving early ─────────────────────────────────────────────────────

		/// <summary>Asks whether to leave the tutorial, and tells the server.</summary>
		public void AskToLeave()
		{
			if (Step == null || !UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialog))
			{
				return;
			}
			dialog.Open("Leave the tutorial? You go straight to your starting location and cannot come back here. " +
				"If you have no sword and ability yet, you get them there.",
				() => Client.Broadcast(new TutorialLeaveBroadcast(), Channel.Reliable), null, "Leave", "Stay");
		}
	}
}
