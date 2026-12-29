#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Flies a camera through a dungeon by itself: from its entrance to its boss, past its great rooms. It can be played here,
	/// saved as a film, or put into the dungeon's scene as the game's own cinematic camera.
	/// </summary>
	public sealed class DungeonFilmView : VisualElement
	{
		private const string RigName = "Fly Through", ClientAssembly = "FishMMO.Client", CameraType = "FishMMO.Client.CinematicCamera";
		private const int PictureWidth = 1280, PictureHeight = 720;

		private static readonly (string words, int width)[] Widths = { ("1280 x 720", 1280), ("1920 x 1080", 1920), ("2560 x 1440", 2560) };

		private readonly DungeonsPage page;
		private readonly DungeonFlightWish wish = new DungeonFlightWish();
		private readonly DungeonFilmFormat format = new DungeonFilmFormat();
		private readonly Image picture;
		private readonly Label title, words, state;
		private readonly Slider along;
		private readonly Button plan, play, film, put, own;
		private readonly List<VisualElement> choices = new List<VisualElement>();
		private bool sizeWritten = true;
		private RenderTexture seen;
		private DungeonFilmStage stage;
		private DungeonFilm making;
		private IVisualElementScheduledItem playing;
		private double playedFrom;
		private string takenTitle;
		private Func<DungeonPreview> taken;
		private DungeonDesign shownFor;

		public DungeonFilmView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-columns");
			VisualElement middle = Box(this, "dungeons-middle");
			picture = new Image { scaleMode = ScaleMode.ScaleToFit };
			picture.AddToClassList("dungeons-map");
			middle.Add(picture);
			along = new Slider(0f, 1f) { tooltip = "Where on the way it is." };
			along.RegisterValueChangedCallback(change =>
			{
				Halt();
				Draw(change.newValue);
			});
			middle.Add(along);
			state = Text(middle, string.Empty, "dungeons-small");

			ScrollView right = Scroll(this, "dungeons-right");
			VisualElement which = Section(right, "Which dungeon");
			title = Text(which, string.Empty, "dungeons-result__line");
			words = Text(which, string.Empty, "dungeons-small");
			own = Press(which, "The one under \"My dungeons\"", "Goes back to the dungeon that is open on the page.", () => Take(null, null));

			VisualElement way = Section(right, "The way");
			Number(way, "Speed", "Metres a second where it is straight. It slows down round bends by itself.", 1.5f, 12f, wish.Speed, value => wish.Speed = value);
			Number(way, "Longest, seconds", "It hurries to keep to this. 0: as long as it takes.", 0f, 600f, wish.Longest, value => wish.Longest = Mathf.Round(value));
			Number(way, "Great rooms", "How much longer than the shortest way it may be, to pass great rooms beside it. 1 goes straight to the end.", 1f, 4f, wish.Detour, value => wish.Detour = value);
			Number(way, "Look round at the end", "Degrees it turns in the boss's room.", 0f, 360f, wish.EndTurn, value => wish.EndTurn = Mathf.Round(value));
			var glide = new Toggle("Glide through great areas") { value = wish.Open, tooltip = "A dungeon with a great area is flown through there, from the highest gate round and down. Off: it is walked from its entrance to its end like any other." };
			glide.RegisterValueChangedCallback(change =>
			{
				wish.Open = change.newValue;
				Changed();
			});
			way.Add(glide);
			choices.Add(glide);
			var on = new Toggle("And through all of it") { value = wish.Whole, tooltip = "Goes on from the first great area through the passages to the next one, and into the boss's room. Off: only through the greatest area." };
			on.RegisterValueChangedCallback(change =>
			{
				wish.Whole = change.newValue;
				Changed();
			});
			way.Add(on);
			choices.Add(on);
			Number(way, "Speed there", "Metres a second through a great area.", 3f, 25f, wish.OpenSpeed, value => wish.OpenSpeed = value);
			Number(way, "Times round there", "How often it goes round on the way down.", 0.5f, 3f, wish.Turns, value => wish.Turns = value);
			plan = Press(way, "Find the way", "Stands the dungeon up and works out a way through it.", Plan);
			plan.AddToClassList("dungeons-go");
			play = Press(way, "Play", "Flies through it here.", Play);

			VisualElement save = Section(right, "Film");
			var size = new DropdownField("Picture", new List<string>(Array.ConvertAll(Widths, one => one.words)), Array.FindIndex(Widths, one => one.width == format.Width));
			size.RegisterValueChangedCallback(_ => format.Width = Widths[Mathf.Max(0, size.index)].width);
			save.Add(size);
			choices.Add(size);
			var smooth = new Toggle("60 pictures a second") { value = format.FramesPerSecond == 60, tooltip = "Off: 30, which is drawn in half the time." };
			smooth.RegisterValueChangedCallback(change => format.FramesPerSecond = change.newValue ? 60 : 30);
			save.Add(smooth);
			choices.Add(smooth);
			var most = new IntegerField("Most megabytes") { value = format.MostMegabytes, isDelayed = true, tooltip = "The film is made as good as this size allows." };
			most.RegisterValueChangedCallback(change => most.SetValueWithoutNotify(format.MostMegabytes = Mathf.Clamp(change.newValue, 1, 4000)));
			save.Add(most);
			choices.Add(most);
			var sizes = new Toggle("Write how large it is") { value = sizeWritten, tooltip = "Along the lower edge of the film: the width, depth and height of its greatest area and of the whole dungeon." };
			sizes.RegisterValueChangedCallback(change => sizeWritten = change.newValue);
			save.Add(sizes);
			choices.Add(sizes);
			film = Press(save, "Make a film…", "Saves the way through it as a WebM.", Film);
			film.AddToClassList("dungeons-go");

			VisualElement game = Section(right, "In its scene");
			Text(game, "Puts the game's cinematic camera into the dungeon's own scene, on this way. It flies as the scene is played here in the editor, and its spline can be changed by hand. No build has it.", "dungeons-small");
			put = Press(game, "Put the camera in the scene", "Needs the dungeon's scene to be open.", Put);

			RegisterCallback<AttachToPanelEvent>(_ => AssemblyReloadEvents.beforeAssemblyReload += TakeDown);
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				AssemblyReloadEvents.beforeAssemblyReload -= TakeDown;
				// A film goes on while another part of the page is looked at.
				if (making == null)
				{
					TakeDown();
				}
			});
		}

		private void Number(VisualElement parent, string label, string tip, float least, float most, float now, Action<float> changed)
		{
			var slider = new Slider(label, least, most) { value = now, showInputField = true, tooltip = tip };
			slider.RegisterValueChangedCallback(change =>
			{
				changed(change.newValue);
				Changed();
			});
			parent.Add(slider);
			choices.Add(slider);
		}

		private void Changed()
		{
			if (stage != null && making == null)
			{
				Say("Press \"Find the way\" to see the change.");
			}
		}

		/// <summary>Films another dungeon than the page's own from now on; null for the page's own again.</summary>
		public void Take(string name, Func<DungeonPreview> make)
		{
			if (making != null)
			{
				return;
			}
			TakeDown();
			takenTitle = name;
			taken = make;
			Refresh();
		}

		/// <summary>Shows which dungeon it is, and what can be done.</summary>
		public void Refresh()
		{
			if (making == null && stage != null && (!stage.Stands || taken == null && shownFor != page.Design))
			{
				TakeDown();
			}
			bool any = taken != null || page.Design != null, ready = stage != null && making == null;
			title.text = stage != null ? stage.Title : taken != null ? takenTitle : any ? DungeonDesignLibrary.Title(page.Design) : "No dungeon is open";
			words.text = !any ? "Open or make one under \"My dungeons\" first."
				: stage != null && stage.OfScene || taken == null && DungeonFilmStage.InScene(page.Design.ScenePath) != null ? "Its scene is open: it is filmed there, with its doors and the land outside."
				: "It is stood up for the film alone. Open its built scene first to have its doors and the land outside as well.";
			Show(own, taken != null);
			own.SetEnabled(making == null);
			plan.SetEnabled(any && making == null);
			play.SetEnabled(ready);
			play.text = playing != null ? "Stop" : "Play";
			along.SetEnabled(ready);
			film.SetEnabled(making != null || any);
			film.text = making != null ? "Stop the film" : "Make a film…";
			put.SetEnabled(making == null && taken == null && any && DungeonFilmStage.InScene(page.Design.ScenePath) != null);
			choices.ForEach(choice => choice.SetEnabled(making == null));
		}

		private void Say(string text) => state.text = text;

		/// <summary>Stands the dungeon up, unless it stands, and finds the way. Null when it cannot be, which is said.</summary>
		private bool Ready()
		{
			Halt();
			try
			{
				EditorUtility.DisplayProgressBar("Fly through", "Standing the dungeon up…", 0.3f);
				if (stage != null && (!stage.Stands || taken == null && shownFor != page.Design))
				{
					TakeDown();
				}
				if (stage == null)
				{
					DungeonBuilding building = taken == null ? DungeonFilmStage.InScene(page.Design.ScenePath) : null;
					if (building != null)
					{
						stage = new DungeonFilmStage(DungeonDesignLibrary.Title(page.Design), building);
					}
					else
					{
						string problem = null;
						DungeonPreview preview = taken != null ? taken() : page.Preview(out problem);
						if (preview == null)
						{
							Say(problem);
							return false;
						}
						stage = new DungeonFilmStage(taken != null ? takenTitle : DungeonDesignLibrary.Title(page.Design), preview);
					}
					shownFor = page.Design;
				}
				EditorUtility.DisplayProgressBar("Fly through", "Finding the way…", 0.7f);
				stage.PlanWay(wish);
				return true;
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				TakeDown();
				Say("There is no way to show: " + e.Message);
				return false;
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
		}

		private void Plan()
		{
			if (Ready())
			{
				Say($"{stage.Way.Length:0} metres in {stage.Way.Seconds:0} seconds.");
				along.highValue = stage.Way.Seconds;
				along.SetValueWithoutNotify(0f);
				Draw(0f);
			}
			Refresh();
		}

		private void Draw(float seconds)
		{
			if (stage == null || making != null)
			{
				return;
			}
			if (!stage.Stands)
			{
				TakeDown();
				Refresh();
				return;
			}
			if (seen == null)
			{
				seen = new RenderTexture(PictureWidth, PictureHeight, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
			}
			stage.Draw(seconds, seen);
			picture.image = seen;
			picture.MarkDirtyRepaint();
		}

		// ── Playing ───────────────────────────────────────────────────

		private void Play()
		{
			if (playing != null)
			{
				Halt();
				return;
			}
			float from = along.value >= along.highValue - 0.1f ? 0f : along.value;
			playedFrom = EditorApplication.timeSinceStartup - from;
			playing = schedule.Execute(() =>
			{
				float now = (float)(EditorApplication.timeSinceStartup - playedFrom);
				along.SetValueWithoutNotify(now);
				Draw(now);
				if (now >= along.highValue)
				{
					Halt();
				}
			}).Every(16);
			Refresh();
		}

		private void Halt()
		{
			if (playing != null)
			{
				playing.Pause();
				playing = null;
				Refresh();
			}
		}

		// ── A film ────────────────────────────────────────────────────

		private void Film()
		{
			if (making != null)
			{
				making.Stop();
				return;
			}
			if (!DungeonFilm.HasPacker())
			{
				Say("Films are packed by FFmpeg, which is not installed on this machine. Install it, or add it to the PATH, and restart the editor.");
				return;
			}
			if (!Ready())
			{
				Refresh();
				return;
			}
			string path = EditorUtility.SaveFilePanel("Save the film", string.Empty, DungeonFilmName(stage.Title), "webm");
			if (string.IsNullOrEmpty(path))
			{
				Refresh();
				return;
			}
			format.Caption = sizeWritten ? stage.Measures() : string.Empty;
			making = DungeonFilm.Start(stage, format, path);
			making.Ended += OnFilmEnded;
			if (!making.Running)
			{
				OnFilmEnded(making);
				return;
			}
			IVisualElementScheduledItem telling = null;
			telling = schedule.Execute(() =>
			{
				if (making == null)
				{
					telling.Pause();
					return;
				}
				Say($"{making.Words}, {making.Progress * 100f:0}%. The editor can be used meanwhile, but leave the scenes that are open as they are.");
			}).Every(500);
			Refresh();
		}

		private void OnFilmEnded(DungeonFilm ended)
		{
			if (making == null)
			{
				return;
			}
			making = null;
			if (ended.Problem != null)
			{
				Say("There is no film. " + ended.Problem);
			}
			else
			{
				var file = new FileInfo(ended.Output);
				Say($"Saved: {file.Name}, {file.Length / 1048576f:0.0} MB.");
				EditorUtility.RevealInFinder(ended.Output);
			}
			if (panel == null)
			{
				TakeDown();
			}
			Refresh();
		}

		/// <summary>A dungeon's name as a file's.</summary>
		public static string DungeonFilmName(string title)
		{
			foreach (char wrong in Path.GetInvalidFileNameChars())
			{
				title = title.Replace(wrong, ' ');
			}
			return string.IsNullOrWhiteSpace(title) ? "Dungeon" : title.Trim();
		}

		// ── In the scene ──────────────────────────────────────────────

		private void Put()
		{
			if (!Ready())
			{
				Refresh();
				return;
			}
			if (!stage.OfScene)
			{
				// Its scene was opened since the dungeon was stood up.
				TakeDown();
				if (!Ready())
				{
					Refresh();
					return;
				}
			}
			GameObject rig = PutCamera(stage, wish, out string problem);
			if (rig != null)
			{
				Selection.activeGameObject = rig;
				EditorSceneManager.MarkSceneDirty(rig.scene);
			}
			Say(problem ?? $"\"{RigName}\" is in the scene. Play the scene to see it fly; save the scene to keep it.");
			Refresh();
		}

		/// <summary>Puts the game's cinematic camera on the way, in place of the one put there before; null and why when it cannot be.</summary>
		internal static GameObject PutCamera(DungeonFilmStage stage, DungeonFlightWish wish, out string problem)
		{
			// By name: the client is no part of a server's editor.
			Type type = Type.GetType($"{CameraType}, {ClientAssembly}");
			if (type == null)
			{
				problem = "The game's camera is not part of the project as it is set up now. Switch the build target to a client.";
				return null;
			}
			UnityEngine.SceneManagement.Scene scene = stage.Building.gameObject.scene;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == RigName)
				{
					Undo.DestroyObjectImmediate(root);
				}
			}
			// Left out of every build: it would take the camera of whoever comes into the dungeon.
			var rig = new GameObject(RigName) { tag = "EditorOnly" };
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rig, scene);
			Undo.RegisterCreatedObjectUndo(rig, "Put the camera in the scene");
			var container = rig.AddComponent<SplineContainer>();
			var knots = new List<float3>();
			foreach (Vector3 knot in Knots(stage.Line, 1.5f * stage.Building.transform.lossyScale.y))
			{
				knots.Add(knot);
			}
			container.Spline = new Spline(knots, TangentMode.AutoSmooth);
			var made = new SerializedObject(rig.AddComponent(type));
			made.FindProperty("SplineContainer").objectReferenceValue = container;
			made.FindProperty("SpeedInUnitsPerSecond").floatValue = stage.Glides ? wish.OpenSpeed : wish.Speed;
			made.FindProperty("WayOnly").boolValue = true;
			made.FindProperty("WayFromStart").boolValue = true;
			made.FindProperty("WaySize").floatValue = stage.Building.transform.lossyScale.y;
			made.FindProperty("WayLongest").floatValue = wish.Longest;
			made.FindProperty("WayEndTurn").floatValue = stage.EndTurn;
			made.ApplyModifiedPropertiesWithoutUndo();
			rig.AddComponent<DungeonFlightOpener>();
			problem = null;
			return rig;
		}

		/// <summary>Points of a line so far apart, its ends among them.</summary>
		internal static List<Vector3> Knots(List<Vector3> line, float apart)
		{
			var knots = new List<Vector3> { line[0] };
			for (int i = 1; i + 1 < line.Count; i++)
			{
				if (Vector3.Distance(line[i], knots[knots.Count - 1]) >= apart && Vector3.Distance(line[i], line[line.Count - 1]) >= apart * 0.5f)
				{
					knots.Add(line[i]);
				}
			}
			knots.Add(line[line.Count - 1]);
			return knots;
		}

		private void TakeDown()
		{
			making?.Stop();
			if (playing != null)
			{
				playing.Pause();
				playing = null;
			}
			stage?.Dispose();
			stage = null;
			picture.image = null;
			UnityEngine.Object.DestroyImmediate(seen);
			seen = null;
			Say(string.Empty);
		}
	}
}
#endif
