using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>The opening film and the crossing.</summary>
	public partial class UITKTutorial
	{
		/// <summary>Seconds the picture takes to come out of black and to go back into it.</summary>
		private const float FadeSeconds = 1.2f;

		/// <summary>Seconds the picture stays black after the crossing at most.</summary>
		private const float LongestBlack = 20f;

		/// <summary>Seconds the loading screen may keep a film waiting before it starts regardless.</summary>
		private const float LongestWait = 30f;

		private VisualElement filmRoot, filmSkip, filmBlack;
		private Label filmTitle, filmLine;
		private TutorialFilm film;
		private bool filmShown;
		/// <summary>When the black after the crossing gives way, should nobody have been sent on by then.</summary>
		private float blackUntil;
		private Vector3 vesselFrom;
		private Quaternion vesselFacing;
		private readonly List<Renderer> hiddenBody = new List<Renderer>();
		private readonly List<(VisualElement Root, StyleFloat Opacity)> dimmed = new List<(VisualElement, StyleFloat)>();

		/// <summary>Whether the step is a film that has not begun: nothing else is shown yet.</summary>
		private bool FilmAwaited => Step != null && !stepDone && film == null && IsFilm(step.Goal);

		private static bool IsFilm(TutorialGoal goal) => goal == TutorialGoal.WatchFilm || goal == TutorialGoal.Leave;

		private void StartFilms(VisualElement root)
		{
			filmRoot = root.Q("tutorial-film");
			filmTitle = root.Q<Label>("tutorial-film-title");
			filmLine = root.Q<Label>("tutorial-film-line");
			filmSkip = root.Q("tutorial-film-skip");
			filmBlack = root.Q("tutorial-film-black");
		}

		private void WriteSkip() => Write(filmSkip, "[CloseLastUI] or [Jump] to skip");

		private void TickFilm()
		{
			if (!IsFilm(step.Goal))
			{
				return;
			}
			bool leaving = step.Goal == TutorialGoal.Leave;
			if (film == null)
			{
				if (stepDone || (Loading && Time.unscaledTime - stepSince < LongestWait))
				{
					return;
				}
				film = TutorialFilm.Begin(leaving ? stage.LeavingShots : stage.OpeningShots, leaving ? stage.LeavingSeconds : stage.OpeningSeconds);
				if (film == null)
				{
					// Nothing to show, or no camera to show it with.
					Report();
					return;
				}
				BeginFilm(leaving);
			}

			film.Advance(Time.unscaledDeltaTime);
			if (leaving)
			{
				Cross(film.Share);
			}
			float black = Mathf.Max(1f - film.Time / FadeSeconds, leaving && film.Share > 0.5f ? 1f - (1f - film.Share) * stage.LeavingSeconds / FadeSeconds : 0f);
			filmBlack.style.opacity = Mathf.Clamp01(black);
			filmTitle.style.opacity = leaving ? 0f : Mathf.Clamp01(Mathf.Min(film.Time - 1f, 5.5f - film.Time));
			filmLine.text = TutorialFilm.LineAt(leaving ? tutorial.LeavingLines : tutorial.OpeningLines, film.Share, out float solid);
			filmLine.style.opacity = solid;

			if (film.Over || SkipPressed())
			{
				Report();
				if (leaving)
				{
					// Black until the crossing is over in truth: the server sends the character on now.
					filmBlack.style.opacity = 1f;
					filmLine.text = string.Empty;
					film.End();
					film = null;
					blackUntil = Time.unscaledTime + LongestBlack;
				}
				else
				{
					EndFilm();
					FaceAsStart();
				}
			}
		}

		private static bool Loading => UIManager.TryGetTK("UILoadingScreen", out UITKLoadingScreen loading) && loading.Visible;

		private bool SkipPressed()
		{
			if (film.Time < 0.6f || UIManager.InputControlHasFocus())
			{
				return false;
			}
			InputActionAsset controls = PlayerInputController.Controls?.asset;
			return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
				(controls?.FindAction("Player/Jump")?.WasPressedThisFrame() ?? false) ||
				(controls?.FindAction("Player/CloseLastUI")?.WasPressedThisFrame() ?? false);
		}

		private void BeginFilm(bool leaving)
		{
			filmShown = true;
			filmRoot.RemoveFromClassList(CSS_HIDDEN);
			filmTitle.text = tutorial.Title;
			WriteSkip();
			DimOthers();
			if (leaving && stage.LeavingVessel != null)
			{
				vesselFrom = stage.LeavingVessel.position;
				vesselFacing = stage.LeavingVessel.rotation;
				figures ??= new TutorialFigures();
				figures.Seat(Character, stage.LeavingSeat);
			}
		}

		/// <summary>Moves the ferry, with the player drawn on it once their figure is there.</summary>
		private void Cross(float share)
		{
			if (stage.LeavingVessel == null || stage.LeavingVesselTo == null)
			{
				return;
			}
			float t = share * share * (3f - 2f * share);
			stage.LeavingVessel.SetPositionAndRotation(Vector3.Lerp(vesselFrom, stage.LeavingVesselTo.position, t),
				Quaternion.Slerp(vesselFacing, stage.LeavingVesselTo.rotation, t));
			if (hiddenBody.Count == 0 && figures != null && figures.Seated && Character.MeshRoot != null)
			{
				foreach (Renderer renderer in Character.MeshRoot.GetComponentsInChildren<Renderer>(true))
				{
					if (!renderer.forceRenderingOff)
					{
						renderer.forceRenderingOff = true;
						hiddenBody.Add(renderer);
					}
				}
			}
		}

		/// <summary>Everything else on the screen is out of the picture while a film plays.</summary>
		private void DimOthers()
		{
			foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
			{
				VisualElement root = document.rootVisualElement;
				if (document == Document || root == null || StaysLit(document.name))
				{
					continue;
				}
				dimmed.Add((root, root.style.opacity));
				root.style.opacity = 0f;
			}
		}

		/// <summary>What must be seen whenever it comes: loading, a question, a lost connection.</summary>
		private static bool StaysLit(string control) => control == "UILoadingScreen" || control == "UIDialogBox" || control == "UIReconnectDisplay";

		/// <summary>Puts everything back as it was before the film.</summary>
		private void EndFilm()
		{
			film?.End();
			film = null;
			if (!filmShown)
			{
				return;
			}
			filmShown = false;
			filmRoot?.AddToClassList(CSS_HIDDEN);
			foreach ((VisualElement root, StyleFloat opacity) in dimmed)
			{
				root.style.opacity = opacity;
			}
			dimmed.Clear();
			foreach (Renderer renderer in hiddenBody)
			{
				if (renderer != null)
				{
					renderer.forceRenderingOff = false;
				}
			}
			hiddenBody.Clear();
			if (stage != null && stage.LeavingVessel != null && step != null && step.Goal == TutorialGoal.Leave)
			{
				stage.LeavingVessel.SetPositionAndRotation(vesselFrom, vesselFacing);
			}
		}

		/// <summary>After the opening the player looks along the way.</summary>
		private void FaceAsStart()
		{
			KCCCamera camera = Character?.KCCPlayer != null ? Character.KCCPlayer.CharacterCamera : null;
			TutorialMarker start = stage != null ? stage.Find(TutorialStage.StartMarker) : null;
			if (camera != null && start != null)
			{
				Vector3 ahead = Vector3.ProjectOnPlane(start.Place.forward, Vector3.up);
				if (ahead.sqrMagnitude > 1e-4f)
				{
					camera.Heading = ahead.normalized;
				}
			}
		}
	}
}
