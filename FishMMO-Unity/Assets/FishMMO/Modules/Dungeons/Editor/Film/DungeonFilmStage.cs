#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A dungeon standing ready to be filmed, with a camera and the way it goes: the one of an open scene, or one stood up
	/// for it alone. Nothing of it is saved, and everything it changed is as before once it is disposed of.
	/// </summary>
	public sealed class DungeonFilmStage : IDisposable
	{
		/// <summary>How high over the open scene a dungeon stood up for a film is, metres: out of sight of everything there.</summary>
		private const float High = 3000f;

		private const float FieldOfView = 62f;
		/// <summary>The fires' clock at the start: they burn already.</summary>
		private const float ClockFrom = 5f;

		private static readonly (int sky, int equator, int ground)[] Ambient =
		{
			(Shader.PropertyToID("_FishAmbientSky"), Shader.PropertyToID("_FishAmbientEquator"), Shader.PropertyToID("_FishAmbientGround")),
			(Shader.PropertyToID("_FishStandingSky"), Shader.PropertyToID("_FishStandingEquator"), Shader.PropertyToID("_FishStandingGround")),
		};

		private readonly DungeonPreview stood;
		private readonly Camera camera;
		private readonly Light sun;
		private readonly bool lit;
		private DungeonFlightDoors doors;

		public string Title { get; }
		public DungeonBuilding Building { get; }
		public DungeonPlan Plan { get; }
		public CinematicWay Way { get; private set; }
		public List<Vector3> Line { get; private set; }
		public float EndTurn { get; private set; }
		/// <summary>Whether the way glides through a great area instead of walking the dungeon.</summary>
		public bool Glides { get; private set; }

		/// <summary>Whether it is the open scene's own dungeon, with its doors and its land outside.</summary>
		public bool OfScene => stood == null;

		/// <summary>Whether all it was made of is still there: opening a scene takes it away.</summary>
		public bool Stands => Building != null && camera != null;

		/// <summary>The dungeon of an open scene.</summary>
		public DungeonFilmStage(string title, DungeonBuilding building) : this(title, building, null)
		{
		}

		/// <summary>One stood up for the film, which is the stage's from now on.</summary>
		public DungeonFilmStage(string title, DungeonPreview preview) : this(title, null, preview)
		{
		}

		private DungeonFilmStage(string title, DungeonBuilding building, DungeonPreview preview)
		{
			Title = title;
			stood = preview;
			try
			{
				if (preview != null)
				{
					preview.StandToFilm(new Vector3(0f, High, 0f));
					building = preview.Building;
				}
				building.Raise(true);
				Building = building;
				Plan = preview != null ? preview.Plan : DungeonPlanCodec.Read(building.Layout.PlanBytes);
				var host = new GameObject("Film Camera") { hideFlags = HideFlags.HideAndDontSave };
				camera = host.AddComponent<Camera>();
				camera.enabled = false;
				camera.fieldOfView = FieldOfView;
				camera.nearClipPlane = 0.08f;
				camera.farClipPlane = 4000f;
				camera.allowHDR = true;
				camera.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
				camera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
				if (Shader.GetGlobalColor(Ambient[0].sky).maxColorComponent <= 0f)
				{
					// No world is running that would say what light comes from the sky.
					lit = true;
					SetAmbient(new Color(0.42f, 0.55f, 0.78f), new Color(0.5f, 0.53f, 0.56f), new Color(0.24f, 0.22f, 0.19f));
				}
				if (!Array.Exists(UnityEngine.Object.FindObjectsByType<Light>(), light => light.type == LightType.Directional && light.isActiveAndEnabled))
				{
					sun = new GameObject("Film Sun") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
					sun.type = LightType.Directional;
					sun.intensity = 1.6f;
					sun.color = new Color(1f, 0.93f, 0.8f);
					sun.shadows = LightShadows.Soft;
					sun.transform.rotation = Quaternion.Euler(38f, 130f, 0f);
				}
			}
			catch
			{
				Dispose();
				throw;
			}
		}

		/// <summary>The dungeon of a scene that is open, or null.</summary>
		public static DungeonBuilding InScene(string scenePath)
		{
			Scene scene = string.IsNullOrEmpty(scenePath) ? default : SceneManager.GetSceneByPath(scenePath);
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return null;
			}
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == DungeonAssembler.RootName && root.TryGetComponent(out DungeonBuilding building) && building.Layout != null)
				{
					return building;
				}
			}
			return null;
		}

		/// <summary>How large the place is, in words for the edge of a film: its greatest area, if it has one, and the whole of it.</summary>
		public string Measures()
		{
			float cell = DungeonPlan.CellSize * Building.transform.lossyScale.y, storey = DungeonPlan.StoreyHeight * Building.transform.lossyScale.y;
			string whole = $"{Plan.SizeX * cell:0} x {Plan.SizeZ * cell:0} m, {Plan.SizeY * storey:0} m high";
			AreaSurface area = null;
			foreach (AreaSurface each in AreaSurface.Of(Plan))
			{
				area = area == null || each.Space.Floors.Count > area.Space.Floors.Count ? each : area;
			}
			if (area == null)
			{
				return $"{Title}: {whole}";
			}
			int top = area.Bottom;
			for (int z = 0; z < area.CountZ; z++)
			{
				for (int x = 0; x < area.CountX; x++)
				{
					top = Mathf.Max(top, area.Roof(area.FromX + x, area.FromZ + z));
				}
			}
			return $"{area.Design.Name}: {area.CountX * cell:0} m wide, {area.CountZ * cell:0} m deep, {(top - area.Bottom + 1) * storey:0} m high   |   whole dungeon {whole}";
		}

		/// <summary>Works out the way through it.</summary>
		public void PlanWay(DungeonFlightWish wish)
		{
			doors?.Restore();
			float turn = 0f;
			List<Vector3> line = null;
			Way = wish.Open && DungeonFlightPath.HasOpen(Plan) ? (wish.Whole ? DungeonFlightPath.Tour(Building, Plan, wish, out line) : null) ?? DungeonFlightPath.Open(Building, Plan, wish, out line) : null;
			Glides = Way != null;
			Way ??= DungeonFlightPath.Find(Building, Plan, wish, out line, out turn);
			Line = line;
			EndTurn = turn;
			doors = new DungeonFlightDoors(Building, Way);
			shown.Clear();
			if (Glides && wish.Whole && wish.Cuts)
			{
				Cut();
			}
			if (shown.Count == 0)
			{
				shown.Add((0f, Way.Seconds));
			}
		}

		/// <summary>Seconds of a passage that are seen before a hall and after it, the shortest stay in one that is shown, and how long it darkens at a cut.</summary>
		private const float Before = 1.8f, After = 0.7f, Shortest = 4f, Darkens = 0.35f;

		private readonly List<(float from, float to)> shown = new List<(float from, float to)>();

		/// <summary>Works out which stretches of the way go through halls worth seeing.</summary>
		private void Cut()
		{
			const float Step = 0.1f;
			float from = -1f, last = -1f;
			void End()
			{
				if (from >= 0f && last - from >= Shortest)
				{
					float begins = Mathf.Max(0f, from - Before), ends = Mathf.Min(Way.Seconds, last + After);
					if (shown.Count > 0 && begins - shown[shown.Count - 1].to < 1.5f)
					{
						begins = shown[shown.Count - 1].from;
						shown.RemoveAt(shown.Count - 1);
					}
					shown.Add((begins, ends));
				}
				from = -1f;
			}
			for (float t = 0f; t <= Way.Seconds; t += Step)
			{
				Way.Pose(t, out Vector3 at, out Quaternion _);
				Vector3 own = Building.transform.InverseTransformPoint(at);
				var c = new Cell(Mathf.FloorToInt(own.x / DungeonPlan.CellSize), Mathf.FloorToInt(own.y / DungeonPlan.StoreyHeight), Mathf.FloorToInt(own.z / DungeonPlan.CellSize));
				int id = Plan.Inside(c) ? Plan[c].Space : -1;
				bool good = id >= 0 && Plan.Spaces[id].IsRoom && (AreaDesign.Of(Plan, Plan.Spaces[id]) != null || Plan.Spaces[id].Height >= 3 && Plan.Spaces[id].Floors.Count >= 60);
				if (good)
				{
					from = from < 0f ? t : from;
					last = t;
				}
				else if (from >= 0f && t - last > 0.8f)
				{
					End();
				}
			}
			End();
		}

		/// <summary>How long a film of it is, seconds.</summary>
		public float FilmSeconds
		{
			get
			{
				float all = 0f;
				foreach ((float from, float to) in shown)
				{
					all += to - from;
				}
				return all;
			}
		}

		/// <summary>Where on the way a second of the film is, and how bright its picture: dark at a cut.</summary>
		public float OnTheWay(float second, out float bright) => OnTheWay(shown, second, out bright);

		/// <summary>The same for any pieces of a way, one after another.</summary>
		internal static float OnTheWay(IReadOnlyList<(float from, float to)> shown, float second, out float bright)
		{
			bright = 1f;
			for (int i = 0; i < shown.Count; i++)
			{
				(float from, float to) = shown[i];
				if (second <= to - from || i == shown.Count - 1)
				{
					second = Mathf.Min(second, to - from);
					bright = Mathf.Min(i == 0 ? 1f : Mathf.Clamp01(second / Darkens), i == shown.Count - 1 ? 1f : Mathf.Clamp01((to - from - second) / Darkens));
					return from + second;
				}
				second -= to - from;
			}
			return second;
		}

		/// <summary>Draws what is seen so many seconds along the way.</summary>
		public void Draw(float seconds, RenderTexture into)
		{
			float clock = DungeonLighting.FilmClock;
			Way.Pose(seconds, out Vector3 position, out Quaternion rotation);
			camera.transform.SetPositionAndRotation(position, rotation);
			doors.Pose(seconds);
			// All that is seen from there stands in full before the picture is taken.
			Building.Settle(position);
			camera.targetTexture = into;
			DungeonLighting.FilmClock = ClockFrom + seconds;
			try
			{
				camera.Render();
			}
			finally
			{
				DungeonLighting.FilmClock = clock;
				camera.targetTexture = null;
			}
		}

		private static void SetAmbient(Color sky, Color equator, Color ground)
		{
			foreach ((int sky, int equator, int ground) each in Ambient)
			{
				Shader.SetGlobalColor(each.sky, sky);
				Shader.SetGlobalColor(each.equator, equator);
				Shader.SetGlobalColor(each.ground, ground);
			}
		}

		public void Dispose()
		{
			doors?.Restore();
			doors = null;
			if (camera != null)
			{
				UnityEngine.Object.DestroyImmediate(camera.gameObject);
			}
			if (sun != null)
			{
				UnityEngine.Object.DestroyImmediate(sun.gameObject);
			}
			if (lit)
			{
				SetAmbient(Color.clear, Color.clear, Color.clear);
			}
			stood?.Dispose();
		}
	}
}
#endif
