using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FishMMO.Client;
using FishMMO.Shared.Biomes;
using FishMMO.Shared;
using FishMMO.Shared.Weather;
using FishMMO.Water;

namespace FishMMO.TestHarness.World.Editor
{
	/// <summary>
	/// Where a world scene's frame goes: plays the scene (its World Sim bed drives the sky and weather), renders it
	/// from a few viewpoints at the player's resolution, and times it. Each viewpoint gets its frame time (renders
	/// back to back, waited on), and the GPU and CPU time of every profiler marker over a run of natural frames; the
	/// first viewpoint also gets each system switched off in turn, so its cost is the difference.
	/// </summary>
	/// <remarks>
	/// Launched by <c>memory/tools/perfrun.sh</c> as a GUI editor under xvfb (play mode needs presented frames).
	/// Environment: FISHMMO_PERF_OUT (report folder), FISHMMO_SCENE (scene path; Flo Monolith), FISHMMO_PERF_VIEWS
	/// (meadow,fall,overview; also edge, skyline, grass-*, and "at" with FISHMMO_PERF_AT="x,y,z,yaw[,pitch]"), FISHMMO_PERF_VARIANTS ("all", "none" or a comma list), FISHMMO_PERF_RES (2560x1440),
	/// FISHMMO_PERF_SETTLE (seconds before the first measurement; 45). Writes ScenePerf-report.txt and a PNG per view.
	/// </remarks>
	public static class ScenePerfProbe
	{
		private const string StateKey = "FishMMO.ScenePerfProbe.Out";
		private const string DefaultScene = "Assets/Scenes/WorldScene/Arthis/Flo Monolith.unity";
		private const int TimedFrames = 60;
		private const int WaitFrames = 60;
		private const int SampledFrames = 60;

		private static string output;
		private static readonly List<string> report = new List<string>();
		private static readonly List<Step> steps = new List<Step>();
		private static int stepIndex;
		private static int frame;
		private static double settleUntil;
		private static Camera camera;
		private static RenderTexture target;
		private static readonly Dictionary<string, Recorder> recorders = new Dictionary<string, Recorder>();
		private static readonly Dictionary<string, double> gpuSum = new Dictionary<string, double>();
		// FISHMMO_PERF_SERIES=<marker>[|<marker>…]: those markers' GPU time frame by frame, for work that lands on some frames only.
		private static readonly Dictionary<string, List<double>> gpuSeries = new Dictionary<string, List<double>>();
		private static readonly Dictionary<string, double> cpuSum = new Dictionary<string, double>();
		private static int sampled;
		private static float baseMilliseconds;
		private static float baseNatural;
		private static bool weatherApplied;
		private static string weatherName = "scene";

		/// <summary>
		/// FISHMMO_PERF_WEATHER: the weather every measurement is taken in, set through the scene's World Sim bed before the
		/// settle (clear, fair, overcast, rain, mist, storm overhead, storm-far 5 km off); unset, the scene's own.
		/// </summary>
		private static void ApplyWeather()
		{
			string asked = Environment.GetEnvironmentVariable("FISHMMO_PERF_WEATHER");
			WorldSimController controller = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
			if (controller != null && HeldHours.HasValue && string.IsNullOrEmpty(asked))
			{
				// The scene's own (driven) weather at that world hour, before the settle.
				controller.Paused = true;
				controller.JumpToHours(HeldHours.Value);
				controller.ForcePresent();
			}
			if (string.IsNullOrEmpty(asked) || controller == null)
			{
				return;
			}
			weatherName = asked;
			// The hour first, at the one Prepare holds the run at: the air and the storms are set from the clock's
			// moment on, so a clock moved back after them lands before they began and draws the scene's own weather.
			controller.Paused = true;
			if (HeldHours.HasValue)
			{
				controller.JumpToHours(HeldHours.Value);
			}
			else
			{
				controller.JumpTo(HeldTime);
			}
			AirOffsets Air(float humidity = 0f, float pressure = 0f, float instability = 0f, float wind = 0f) =>
				new AirOffsets { Humidity = humidity, Pressure = pressure, Instability = instability, Wind = wind };
			controller.ClearAll(0f);
			controller.FieldDriven = false;
			switch (asked)
			{
				case "clear": controller.SetAir(Air(humidity: -0.4f, pressure: 0.8f), 0f); break;
				case "fair": controller.SetAir(Air(humidity: -0.1f, pressure: 0.2f), 0f); break;
				case "overcast": controller.SetAir(Air(humidity: 0.25f, pressure: -0.1f), 0f); break;
				case "rain": controller.SetAir(Air(humidity: 0.45f, pressure: -0.5f, instability: 0.3f), 0f); break;
				// Near-saturated, settled and calm under a clear sky: the air the ground mist forms in (GroundMist).
				case "mist": controller.SetAir(Air(humidity: 0.35f, pressure: 0.9f, wind: -8f), 0f); break;
				case "storm":
					controller.SetAir(Air(humidity: 0.45f, pressure: -0.5f, instability: 0.3f), 0f);
					controller.SpawnCell(StormKind.Thunderstorm, 0f, 0f, overhead: true);
					break;
				case "storm-far":
				{
					controller.SetAir(Air(humidity: -0.1f, instability: 0.3f), 0f);
					controller.SpawnCell(StormKind.Thunderstorm, 0f, 0f, overhead: true);
					WeatherTimeline timeline = controller.Timeline;
					for (int i = 0; i < timeline.Cells.Count; i++)
					{
						StormCell cell = timeline.Cells[i];
						cell.OriginX += 5000f;
						timeline.UpsertCell(cell);
					}
					break;
				}
			}
			controller.ForcePresent();
		}

		/// <summary>FISHMMO_PERF_HOURS, a world hour outright (a run trace's `hours`), in place of FISHMMO_PERF_TIME.</summary>
		private static double? HeldHours => double.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_HOURS"), System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out double hours) ? hours : (double?)null;

		/// <summary>FISHMMO_PERF_TIME, the local time of day (0..1) every measurement is held at; noon unset.</summary>
		private static double HeldTime => double.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_TIME"), System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out double local) ? local : 0.5;

		/// <summary>What each fog was handed this frame: the inputs behind a step's picture.</summary>
		private static string DescribeFog()
		{
			SkySystem sky = UnityEngine.Object.FindAnyObjectByType<SkySystem>();
			Vector4 light = Shader.GetGlobalVector("_FishFogLight");
			string V(string name) { Vector4 v = Shader.GetGlobalVector(name); return $"{name}=({v.x:0.####}, {v.y:0.####}, {v.z:0.####}, {v.w:0.####})"; }
			WorldSimController bed = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
			return $"  clock {(bed != null ? bed.Hours : 0.0):0.000} h; fog: unity {(RenderSettings.fog ? $"{RenderSettings.fogMode} density {RenderSettings.fogDensity:0.######} colour {RenderSettings.fogColor}" : "off")}; " +
				$"sun {Mathf.Asin(Mathf.Clamp(light.y, -1f, 1f)) * Mathf.Rad2Deg:0.0} deg; mist potential {sky?.MistPotential:0.000} best {sky?.MistBestPotential:0.000}; " +
				$"layer drawn by clouds {FogLayerView.DrawnByClouds}, marched {FogLayerView.MarchedThisFrame}; " +
				string.Join(" ", new[] { "_FishFogLayer", "_FishFogShell", "_FishMist", "_FishCloudSub", "_FishCloudRainTint", "_FishFogLightColor", "_FishFogAmbient", "_FishSkyFogColor" }.Select(V));
		}
		private static Action revert, baseAaRevert;
		private static bool CpuProfile => Environment.GetEnvironmentVariable("FISHMMO_PERF_CPU_PROFILE") != "0";
		// Which steps' variants have been captured (FISHMMO_PERF_RENDERDOC_STEPS, a semicolon list; default the first rebase).
		private static readonly HashSet<string> renderDocTaken = new HashSet<string>();

		/// <summary>
		/// Whether a step of this variant should be captured: FISHMMO_PERF_RENDERDOC_STEPS names the variants (semicolon-separated,
		/// "rebase" by default), each captured at its first step, so a variant and its base replay side by side at full clocks.
		/// </summary>
		private static bool RenderDocWanted(string variant)
		{
			if (renderDocTaken.Contains(variant))
			{
				return false;
			}
			string wanted = Environment.GetEnvironmentVariable("FISHMMO_PERF_RENDERDOC_STEPS") ?? "rebase";
			return wanted.Split(';').Any(w => w.Trim() == variant);
		}

		private struct Step
		{
			public string View;
			public string Variant;
			public bool Breakdown;
		}

		public static void Run()
		{
			output = Environment.GetEnvironmentVariable("FISHMMO_PERF_OUT");
			if (string.IsNullOrEmpty(output))
			{
				output = Path.Combine(Path.GetTempPath(), "fishmmo-perf");
			}
			Directory.CreateDirectory(output);
			SessionState.SetString(StateKey, output);
			string scene = Environment.GetEnvironmentVariable("FISHMMO_SCENE");
			EditorSceneManager.OpenScene(string.IsNullOrEmpty(scene) ? DefaultScene : scene, OpenSceneMode.Single);
			// FISHMMO_PERF_BAKE=1: the scene's grass and scatter maps baked first (TerrainDetailBaker, as a cut ends), so play
			// takes its terrains from the bake. The scene is never saved: the bake's holder exists for this run only.
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_BAKE") == "1")
			{
				UnityEngine.SceneManagement.Scene open = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
				var terrains = new List<Terrain>();
				foreach (GameObject root in open.GetRootGameObjects())
				{
					terrains.AddRange(root.GetComponentsInChildren<Terrain>(true));
				}
				var notes = new List<string>();
				TerrainDetailBaker.Bake(open, terrains, notes);
				foreach (string note in notes)
				{
					Debug.Log($"[ScenePerfProbe] Bake: {note}");
				}
			}
			// Client-style copies, in memory only: exercise stored maps with the alphamap fallback removed.
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_STRIP_TERRAIN") == "1")
			{
				var open = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
				TerrainIndexMapBuildGuard.Validate(open, EditorUserBuildSettings.activeBuildTarget);
				var notes = new List<string>();
				int copied = ClientTerrainLayerStripper.Strip(open, notes);
				Debug.Log($"[ScenePerfProbe] Client terrain copies: {copied}. {string.Join(" ", notes)}");
			}
			EditorApplication.playModeStateChanged -= OnPlayMode;
			EditorApplication.playModeStateChanged += OnPlayMode;
			EditorApplication.EnterPlaymode();
		}

		/// <summary>Play mode reloads the domain; the session key carries the run across.</summary>
		[InitializeOnLoadMethod]
		private static void Resume()
		{
			if (string.IsNullOrEmpty(SessionState.GetString(StateKey, string.Empty)))
			{
				return;
			}
			EditorApplication.playModeStateChanged -= OnPlayMode;
			EditorApplication.playModeStateChanged += OnPlayMode;
			if (EditorApplication.isPlaying)
			{
				Begin();
			}
		}

		private static void OnPlayMode(PlayModeStateChange change)
		{
			if (change == PlayModeStateChange.EnteredPlayMode)
			{
				Begin();
			}
		}

		private static void Begin()
		{
			// FISHMMO_PERF_FAMILIES=0: the props' per-family tally off (it formats a string per command drawn, ~0.25 ms of
			// TerrainGpuRenderer.Draws at a 600-command view), for CPU timings of the draws themselves.
			TerrainGpuRenderer.CountFamilies = Environment.GetEnvironmentVariable("FISHMMO_PERF_FAMILIES") != "0";
			// FISHMMO_PERF_RUN_GATHER=0: the props' work gathered by chunk, as before TerrainGpuRenderer.RunGather.
			TerrainGpuRenderer.RunGather = Environment.GetEnvironmentVariable("FISHMMO_PERF_RUN_GATHER") != "0";
			// FISHMMO_PERF_ROCK_DEMAND=0: every rock field drawn, as before RockContactField.DemandOnly; the demand check needs them all.
			RockContactField.DemandOnly = Environment.GetEnvironmentVariable("FISHMMO_PERF_ROCK_DEMAND") != "0";
			// FISHMMO_PERF_UNITY_TERRAIN=1: the whole run with Unity's terrain drawing the ground (TerrainHeightmapSystem off), the
			// before of the client's own heightmap draw at the same views; the `unityterrain` variant is the same A/B within a run.
			TerrainHeightmapSystem.Override = Environment.GetEnvironmentVariable("FISHMMO_PERF_UNITY_TERRAIN") == "1" ? false : (bool?)null;
			// Before anything is measured or its markers listed: the clouds and fog as shipped, whatever the editor's own switches say
			// (FISHMMO_PERF_CLOUDS=0 holds the clouds off instead, to price everything else).
			SkySystem.EditorCloudsOff = CloudsHeldOff;
			SkySystem.EditorFogOff = false;
			output = SessionState.GetString(StateKey, output);
			report.Clear();
			steps.Clear();
			renderDocTaken.Clear();
			weatherApplied = false;
			weatherName = "scene";
			stepIndex = -1;
			frame = 0;
			float settle = float.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_SETTLE"), out float s) ? s : 45f;
			settleUntil = EditorApplication.timeSinceStartup + settle;
			EditorApplication.update -= Pump;
			EditorApplication.update += Pump;
		}

		private static void Pump()
		{
			try
			{
				if (!EditorApplication.isPlaying)
				{
					return;
				}
				if (stepIndex < 0)
				{
					if (!weatherApplied)
					{
						weatherApplied = true;
						ApplyWeather();
					}
					if (EditorApplication.timeSinceStartup < settleUntil)
					{
						return;
					}
					Prepare();
					stepIndex = 0;
					frame = 0;
					Enter(steps[0]);
					return;
				}
				if (FlyPath != null)
				{
					Fly();
					return;
				}
				Step step = steps[stepIndex];
				frame++;
				// FISHMMO_PERF_MOVE (m/s): the camera walks sideways at that speed, turning back every two seconds, as a
				// player walking past sees the sky (a moving camera shortens the clouds' history).
				// FISHMMO_PERF_TURN (degrees a second): the camera turns about the vertical, as a player looking round.
				if (float.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_TURN"), System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out float turn) && turn > 0f)
				{
					camera.transform.Rotate(Vector3.up, turn * Time.deltaTime, Space.World);
				}
				if (float.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_MOVE"), System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out float walk) && walk > 0f)
				{
					float sway = Mathf.Sign(Mathf.Sin((float)EditorApplication.timeSinceStartup * Mathf.PI * 0.5f));
					camera.transform.position += camera.transform.right * (walk * sway * Time.deltaTime);
				}
				if (step.Breakdown && CpuProfile && frame == WaitFrames - SampledFrames / 2)
				{
					// Unity's profiler over the same natural frames: the CPU's time by marker, scripts included.
					ProfilerDriver.ClearAllFrames();
					ProfilerDriver.profileEditor = false;
					ProfilerDriver.enabled = true;
					Profiler.enabled = true;
					WrapHooks();
				}
				if (frame > WaitFrames - SampledFrames / 2 && frame <= WaitFrames - SampledFrames / 2 + SampledFrames)
				{
					Sample();
				}
				// FISHMMO_PERF_RENDERDOC=N (editor launched with -load-renderdoc): N consecutive whole editor frames captured during the
				// first settled rebase, one .rdc each (in /tmp/RenderDoc) — each begun as the last ends, so everything the frames send the
				// GPU is in them, the work outside the camera's markers included. Replay timings run at full clocks; the live natural
				// frames here do not (the GPU idles down to P3 under xvfb).
				if (int.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_RENDERDOC"), out int captures) && captures > 0
					&& RenderDocWanted(step.Variant))
				{
					captures = Mathf.Min(captures, 16);
					int first = WaitFrames - 2 - captures;
					EditorWindow window = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"), false, null, false);
					if (frame > first && frame <= first + captures)
					{
						UnityEditorInternal.RenderDoc.EndCaptureRenderDoc(window);
					}
					if (frame == first)
					{
						report.Add($"renderdoc: loaded {UnityEditorInternal.RenderDoc.IsLoaded()}, capturing {captures} editor frames ({step.View} {step.Variant})");
					}
					if (frame >= first && frame < first + captures)
					{
						UnityEditorInternal.RenderDoc.BeginCaptureRenderDoc(window);
					}
					if (frame == first + captures)
					{
						renderDocTaken.Add(step.Variant);
						report.Add($"renderdoc: captures ended ({step.Variant})");
					}
				}
				// FISHMMO_PERF_LIVE=1: two consecutive natural frames, as the game draws them (a frame at a time, the clock
				// moving), before the timed renders — which run back to back inside one editor frame and so show a history
				// settled as no running game's ever is.
				if (Environment.GetEnvironmentVariable("FISHMMO_PERF_LIVE") == "1" && (frame == WaitFrames - 1 || frame == WaitFrames))
				{
					var live = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
					RenderTexture.active = target;
					live.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
					string liveTag = new string(step.Variant.Select(ch => char.IsLetterOrDigit(ch) || ch == '.' || ch == '=' ? ch : '_').ToArray());
					File.WriteAllBytes(Path.Combine(output, $"perf-{step.View}-{liveTag}-live{(frame == WaitFrames ? "B" : "A")}.png"), live.EncodeToPNG());
					UnityEngine.Object.DestroyImmediate(live);
				}
				if (frame < WaitFrames + SampledFrames / 2)
				{
					return;
				}
				Measure(step);
				revert?.Invoke();
				revert = null;
				stepIndex++;
				frame = 0;
				if (stepIndex >= steps.Count)
				{
					Finish(0);
					return;
				}
				Enter(steps[stepIndex]);
			}
			catch (Exception e)
			{
				report.Add($"FAILED: {e}");
				Finish(1);
			}
		}

		// ── Setting up ──────────────────────────────────────────────

		private static void Prepare()
		{
			WorldSimController controller = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
			camera = controller != null && controller.Camera != null ? controller.Camera : Camera.main;
			if (camera == null)
			{
				throw new InvalidOperationException("no camera in the scene");
			}
			if (controller != null)
			{
				// Noon, the clock held: every viewpoint and variant sees the same sky. FISHMMO_PERF_TIME (local time 0..1)
				// holds another hour instead — a dawn for the ground mist, which needs a low sun.
				controller.Paused = true;
				if (HeldHours.HasValue)
				{
					controller.JumpToHours(HeldHours.Value);
				}
				else
				{
					controller.JumpTo(HeldTime);
				}
				// FISHMMO_PERF_RATE (world seconds per real second): the clock left running at that rate instead, as a
				// player sees it (1) or as the bed's own default runs it (180) — the clouds then drift and change between
				// frames, which a held clock never shows.
				if (double.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_RATE"), System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out double rate) && rate > 0.0)
				{
					controller.RunRate = rate;
					controller.Paused = false;
					report.Add($"clock running at {rate:0.###} world seconds a second");
				}
			}
			string res = Environment.GetEnvironmentVariable("FISHMMO_PERF_RES") ?? "2560x1440";
			string[] wh = res.Split('x');
			target = new RenderTexture(int.Parse(wh[0]), int.Parse(wh[1]), 24, RenderTextureFormat.ARGB32);
			camera.targetTexture = target;
			string baseAa = Environment.GetEnvironmentVariable("FISHMMO_PERF_BASE_AA");
			if (!string.IsNullOrEmpty(baseAa)) baseAaRevert = Apply("aa:" + baseAa);

			var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			report.Add($"scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}, {target.width}x{target.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, " +
				$"pipeline {(pipeline != null ? pipeline.name : "none")} (render scale {pipeline?.renderScale:0.00}, shadow distance {pipeline?.shadowDistance:0}, cascades {pipeline?.shadowCascadeCount}, MSAA {pipeline?.msaaSampleCount}, HDR {pipeline?.supportsHDR}), " +
				$"GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), GPU recorder {(SystemInfo.supportsGpuRecorder ? "yes" : "NO")}");
			report.Add($"camera far {camera.farClipPlane:0}, fov {camera.fieldOfView:0}, lodBias {QualitySettings.lodBias:0.00}; weather {weatherName}");
			report.Add($"render-pipeline hooks: {Hooks()}");
			foreach (Camera c in Resources.FindObjectsOfTypeAll<Camera>())
				report.Add($"camera inventory: {c.name}, type {c.cameraType}, enabled {c.enabled}, active {c.gameObject.activeInHierarchy}, scene {c.gameObject.scene.name}, target {(c.targetTexture != null ? c.targetTexture.width + "x" + c.targetTexture.height : "display")}");
			report.Add(DescribeBackdrop());

			EnableRecorders();

			string views = Environment.GetEnvironmentVariable("FISHMMO_PERF_VIEWS") ?? "meadow,fall,overview";
			string variants = Environment.GetEnvironmentVariable("FISHMMO_PERF_VARIANTS") ?? "all";
			string[] viewList = views.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).ToArray();
			for (int v = 0; v < viewList.Length; v++)
			{
				steps.Add(new Step { View = viewList[v], Variant = "base", Breakdown = true });
				if (v > 0 && Environment.GetEnvironmentVariable("FISHMMO_PERF_VARIANTS_EVERY_VIEW") == "1")
				{
					// Looks, not timings: every view in every variant (the grass angles before and after a change).
					foreach (string variant in Variants(variants))
					{
						steps.Add(new Step { View = viewList[v], Variant = variant, Breakdown = Environment.GetEnvironmentVariable("FISHMMO_PERF_BREAKDOWN_ALL") == "1" });
					}
				}
				if (v == 0)
				{
					// Each variant beside a fresh base: the frame drifts as a run warms up (5–6 ms over a run in a storm), so
					// a variant is only comparable with the base measured just before it.
					// FISHMMO_PERF_BREAKDOWN_ALL=1: every step's GPU-by-marker and CPU tables, so a pair shows which passes moved.
					bool all = Environment.GetEnvironmentVariable("FISHMMO_PERF_BREAKDOWN_ALL") == "1";
					foreach (string variant in Variants(variants))
					{
						steps.Add(new Step { View = viewList[v], Variant = "rebase", Breakdown = all });
						steps.Add(new Step { View = viewList[v], Variant = variant, Breakdown = all });
					}
					// The base again, settled: the first measurement of a run reads high while the scene warms up.
					steps.Add(new Step { View = viewList[v], Variant = "rebase" });
				}
			}
		}

		/// <summary>FISHMMO_PERF_CLOUDS=0: the whole run with the clouds off, as a player with the option off sees it.</summary>
		private static bool CloudsHeldOff => Environment.GetEnvironmentVariable("FISHMMO_PERF_CLOUDS") == "0";

		private static IEnumerable<string> Variants(string asked)
		{
			if (asked == "none")
			{
				yield break;
			}
			if (asked != "all")
			{
				foreach (string v in asked.Split(','))
				{
					yield return v.Trim();
				}
				yield break;
			}
			foreach (ScriptableRendererFeature feature in Features())
			{
				if (feature != null && feature.isActive)
				{
					yield return "feature:" + feature.name;
				}
			}
			foreach (string v in new[] { "godrays", "cloudshadows", "details", "shadows", "post", "scale50", "terrain", "water" })
			{
				yield return v;
			}
		}

		private static List<ScriptableRendererFeature> Features()
		{
			var all = new List<ScriptableRendererFeature>();
			var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			if (pipeline == null)
			{
				return all;
			}
			FieldInfo list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
			if (list?.GetValue(pipeline) is ScriptableRendererData[] data)
			{
				foreach (ScriptableRendererData d in data)
				{
					if (d != null)
					{
						all.AddRange(d.rendererFeatures);
					}
				}
			}
			return all;
		}

		// ── A step ──────────────────────────────────────────────────

		/// <summary>A recorder on every sampler there is now: a command buffer's sample exists only once it has run, so a
		/// system that first ran after the settle would be missing from the tables.</summary>
		private static void EnableRecorders()
		{
			var names = new List<string>();
			Sampler.GetNames(names);
			foreach (string name in names)
			{
				if (recorders.ContainsKey(name))
				{
					continue;
				}
				Recorder recorder = Recorder.Get(name);
				if (recorder != null && recorder.isValid)
				{
					recorder.enabled = true;
					recorders[name] = recorder;
				}
			}
		}

		private static void Enter(Step step)
		{
			EnableRecorders();
			// The editor's cloud switch (CloudToggle) is a person's preference, restored after every domain reload: the
			// probe measures the clouds as shipped, so it is held on here, for this session only (nothing is saved). The fog
			// switch (FogToggle) likewise. FISHMMO_PERF_CLOUDS=0 holds them off for the whole run instead.
			SkySystem.EditorCloudsOff = CloudsHeldOff;
			SkySystem.EditorFogOff = false;
			Place(step.View);
			// A running clock (FISHMMO_PERF_RATE) with a world hour asked for: every step starts from that hour, so each
			// variant sees the same weather go by and the pictures compare.
			WorldSimController clock = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
			if (clock != null && HeldHours.HasValue && !clock.Paused)
			{
				clock.JumpToHours(HeldHours.Value);
			}
			revert = Apply(step.Variant);
			gpuSum.Clear();
			gpuSeries.Clear();
			cpuSum.Clear();
			sampled = 0;
			drawCallsSum = batchesSum = setPassSum = shadowCastersSum = 0;
		}

		private static void Place(string view)
		{
			Vector3 eye, look;
			switch (view)
			{
				case "grass-eye":
				case "grass-back":
				case "grass-third":
				case "grass-high":
				case "grass-top":
					GrassView(view, out eye, out look, out Vector3 up);
					camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, up));
					return;
				case "fall":
					if (Fall(out eye, out look))
					{
						break;
					}
					goto default;
				case "keep-outside":
				case "keep-door":
				case "keep-inside":
				{
					Vector3 anchor = new Vector3(-290.050018f, 163.804184f, -1563.31958f);
					var rooms = new List<SceneRoom>(); SceneSiteEmitters.NearRooms(anchor, 80, 64, rooms);
					var floor = rooms.Where(r => r.Centre.y > anchor.y && r.Centre.y < anchor.y + 7).OrderBy(r => (r.Centre - anchor).sqrMagnitude).ToArray();
					if (floor.Length == 0) { report.Add("keep: no nearby ground-floor rooms"); Place("at"); return; }
					SceneRoom room = floor[0];
					Vector3 outward = anchor - room.Centre; outward.y = 0; outward.Normalize();
					eye = view == "keep-inside" ? new Vector3(room.Centre.x, Mathf.Clamp(anchor.y + 1.7f, room.Centre.y - room.HalfSize.y * .7f, room.Centre.y + room.HalfSize.y * .7f), room.Centre.z)
						: anchor + Vector3.up * 1.7f + (view == "keep-outside" ? outward * 16f : Vector3.zero);
					look = eye - outward * 10;
					report.Add($"keep selected room: centre {room.Centre}, half-size {room.HalfSize}, yaw {room.Yaw}; {view} eye {eye}");
					break;
				}
				case "river":
				{
					var surfaces = UnityEngine.Object.FindObjectsByType<InlandWaterRenderer>(FindObjectsInactive.Exclude)
						.SelectMany(w => w.GetComponentsInChildren<MeshRenderer>())
						.Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == "FishMMO/Water/Inland Water")
						.OrderByDescending(r => r.bounds.size.sqrMagnitude).ToArray();
					if (surfaces.Length == 0) { report.Add("river: no inland surfaces; default fallback"); Place("meadow"); return; }
					look = surfaces[0].bounds.center;
					eye = look + new Vector3(0, 80, -100);
					report.Add($"river: {surfaces[0].name}, centre {look}, {surfaces.Length} surfaces");
					break;
				}
				case "denseprops":
				{
					var cells = new Dictionary<Vector2Int, (Vector3 Sum, int Count)>();
					foreach (SceneProps owner in UnityEngine.Object.FindObjectsByType<SceneProps>(FindObjectsInactive.Exclude))
					foreach (ScenePropSet set in owner.Sets)
					{
						if (set == null) continue;
						foreach (var prop in set.Props)
						{
							if (prop.Prototype < 0 || prop.Prototype >= set.Prototypes.Length) continue;
							var prototype = set.Prototypes[prop.Prototype];
							if (prototype.Prefab == null || !prototype.Prefab.name.StartsWith("Structure", StringComparison.Ordinal)) continue;
							var key = new Vector2Int(Mathf.FloorToInt(prop.Position.x / 16), Mathf.FloorToInt(prop.Position.z / 16));
							cells.TryGetValue(key, out var value); cells[key] = (value.Sum + prop.Position, value.Count + 1);
						}
					}
					if (cells.Count == 0) { report.Add("denseprops: no structure prototypes; meadow fallback"); Place("meadow"); return; }
					var best = cells.OrderByDescending(p => p.Value.Count).ThenBy(p => p.Key.x).ThenBy(p => p.Key.y).First().Value;
					Vector3 centre = best.Sum / best.Count;
					eye = new Vector3(centre.x, GroundAt(centre.x, centre.z) + 2f, centre.z);
					look = eye + Vector3.forward * 10;
					report.Add($"denseprops: {best.Count} structure placements in 16m cell, eye {eye}");
					break;
				}

				case string fixedEye when fixedEye == "at" || (fixedEye.StartsWith("at", StringComparison.Ordinal) && int.TryParse(fixedEye.Substring(2), out _)):
				{
					// FISHMMO_PERF_AT="x,y,z,yaw": a fixed eye (y absolute) looking level along the yaw, e.g. inside a cave chamber,
					// where the ground under the camera is the cave's floor rather than the terrain.
					// Several eyes in one run: a semicolon list, "at0" its first, "at1" its second ("at" the first).
					string[] eyes = (Environment.GetEnvironmentVariable("FISHMMO_PERF_AT") ?? "0,0,0,0").Split(';');
					string[] parts = eyes[view.Length > 2 ? Mathf.Clamp(int.Parse(view.Substring(2)), 0, eyes.Length - 1) : 0].Split(',');
					float F(int i) => parts.Length > i && float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
					// y as "g<metres>" ("g2"): that height above the terrain under the eye instead of an absolute height.
					bool aboveGround = parts.Length > 1 && parts[1].Trim().StartsWith("g");
					if (aboveGround)
					{
						parts[1] = parts[1].Trim().Substring(1);
					}
					eye = new Vector3(F(0), F(1) + (aboveGround ? GroundAt(F(0), F(2)) : 0f), F(2));
					// An optional fifth value pitches the view down (degrees): "x,y,z,yaw,pitch".
					look = eye + Quaternion.Euler(F(4), F(3), 0f) * Vector3.forward * 10f;
					break;
				}
				case "cloud-overview":
				case "cloud-dock":
				case "cloud-gap":
				case "cloud-under":
				case "cloud-edge":
				case "cloud-edge-high":
				case "cloud-edge-low":
				case "cloud-edge-along":
				case "cloud-bridge":
				case "cloud-bridge-side":
					if (CloudView(view, out eye, out look))
					{
						break;
					}
					goto default;
				case "overview":
					eye = new Vector3(0f, GroundAt(0f, 0f) + 350f, -600f);
					look = new Vector3(0f, GroundAt(0f, 0f), 0f);
					break;
				case "edge":
				case "edge-high":
				{
					// On land just inside the scene's edge, looking out over the backdrop: level at a player's eye (edge), or
					// from 150 m up tilted 12 degrees down (edge-high), where the backdrop fills most of the frame.
					Edge(out Vector3 at, out Vector3 outward);
					bool high = view == "edge-high";
					eye = new Vector3(at.x, GroundAt(at.x, at.z) + (high ? 150f : 1.8f), at.z);
					Vector3 dir = high ? Quaternion.AngleAxis(12f, Vector3.Cross(Vector3.up, outward)) * outward : outward + new Vector3(0f, -0.03f, 0f);
					look = eye + dir * 100f;
					break;
				}
				case "skyline":
				case "skyup":
				{
					// The meadow's spot and direction, above the trees: level, half the screen sky (skyline), or tilted 25
					// degrees up into it (skyup) — the clouds' cost follows how much sky is in view, and the meadow's trees
					// hide most of it.
					Place("meadow");
					Vector3 forward = camera.transform.forward;
					forward.y = 0f;
					forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
					Vector3 standing = camera.transform.position + Vector3.up * 30f;
					Vector3 dir = view == "skyup" ? Quaternion.AngleAxis(-25f, Vector3.Cross(Vector3.up, forward)) * forward : forward;
					camera.transform.SetPositionAndRotation(standing, Quaternion.LookRotation(dir, Vector3.up));
					return;
				}
				default:
				{
					// A player standing on open land nearest the middle of the scene (its middle may be sea), looking
					// out level across the longest way over land.
					Vector2 at = Land();
					eye = new Vector3(at.x, GroundAt(at.x, at.y) + 1.8f, at.y);
					Vector3 best = Vector3.forward;
					float longest = -1f;
					for (int k = 0; k < 16; k++)
					{
						float angle = k * Mathf.PI / 8f;
						var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
						float run = 0f;
						while (run < 1500f && GroundAt(at.x + dir.x * (run + 25f), at.y + dir.z * (run + 25f)) > SeaLevel() + 2f)
						{
							run += 25f;
						}
						if (run > longest)
						{
							longest = run;
							best = dir;
						}
					}
					look = eye + (best + new Vector3(0f, -0.03f, 0f)) * 100f;
					break;
				}
			}
			camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
		}

		/// <summary>
		/// A cloud world's views (SceneCloudWorld): the whole archipelago from high off its corner (cloud-overview), on the
		/// city island looking out along a landing stage (cloud-dock), from the city's edge across to its nearest island
		/// (cloud-gap), and from beside the city's underside, just above the deck, looking up at it (cloud-under). False
		/// when the scene is not a cloud world.
		/// </summary>
		private static bool CloudView(string view, out Vector3 eye, out Vector3 look)
		{
			eye = look = default;
			SceneCloudWorld world = SceneCloudWorld.First;
			if (world == null || world.Islands.Length == 0)
			{
				return false;
			}
			SceneCloudWorld.Island city = world.Islands[0];
			switch (view)
			{
				case "cloud-overview":
				{
					float span = 0f;
					foreach (SceneCloudWorld.Island island in world.Islands)
					{
						span = Mathf.Max(span, Mathf.Abs(island.Centre.x) + island.Radius, Mathf.Abs(island.Centre.z) + island.Radius);
					}
					eye = new Vector3(-span * 1.5f, world.IslandCeiling + span * 0.6f, -span * 1.5f);
					look = new Vector3(0f, 0.5f * (world.IslandFloor + world.IslandCeiling) - span * 0.15f, 0f);
					return true;
				}
				case "cloud-dock":
				{
					if (world.Docks.Length == 0)
					{
						return false;
					}
					SceneCloudWorld.Dock dock = world.Docks[0];
					Vector3 back = dock.Position - dock.Outward * 22f;
					eye = new Vector3(back.x, GroundAt(back.x, back.z) + 1.8f, back.z);
					look = dock.Position + dock.Outward * 80f - Vector3.up * 12f;
					return true;
				}
				case "cloud-gap":
				{
					if (world.Islands.Length < 2)
					{
						return false;
					}
					int nearest = 1;
					for (int i = 2; i < world.Islands.Length; i++)
					{
						if (Vector3.Distance(world.Islands[i].Centre, city.Centre) - world.Islands[i].Radius
							< Vector3.Distance(world.Islands[nearest].Centre, city.Centre) - world.Islands[nearest].Radius)
						{
							nearest = i;
						}
					}
					SceneCloudWorld.Island other = world.Islands[nearest];
					Vector3 toward = other.Centre - city.Centre;
					toward.y = 0f;
					toward.Normalize();
					Vector3 at = city.Centre + toward * Mathf.Max(5f, city.Radius * 0.7f);
					eye = new Vector3(at.x, GroundAt(at.x, at.z) + 1.8f, at.z);
					look = other.Centre - Vector3.up * 6f;
					return true;
				}
				case "cloud-bridge":
				case "cloud-bridge-side":
				{
					// A bridge (FISHMMO_PERF_BRIDGE, the first by default): from its landing at a walker's eye along it, or from
					// the side where its walk runs out over the rim.
					if (world.Bridges == null || world.Bridges.Length == 0)
					{
						return false;
					}
					int which = int.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_BRIDGE"), out int w) ? Mathf.Clamp(w, 0, world.Bridges.Length - 1) : 0;
					SceneCloudWorld.Crossing bridge = world.Bridges[which];
					var along = new Vector3(bridge.To.x - bridge.From.x, 0f, bridge.To.z - bridge.From.z).normalized;
					var across = new Vector3(-along.z, 0f, along.x);
					if (view == "cloud-bridge")
					{
						eye = bridge.From - along * 3f + Vector3.up * 1.7f;
						look = bridge.To + Vector3.up * 0.5f;
					}
					else
					{
						Vector3 at = bridge.From + along * 4f;
						eye = at + across * 7f + along * 1f + Vector3.up * 0.6f;
						look = at;
					}
					return true;
				}
				case "cloud-edge":
				case "cloud-edge-high":
				case "cloud-edge-low":
				case "cloud-edge-along":
				{
					/* Close on where the city's turf meets its rock, found from the terrain's own holes (the turf's last solid
					 * point out along a bearing, FISHMMO_PERF_EDGE_BEARING degrees, 20 by default): level with the turf 7 m
					 * off (edge), 4 m over it looking down (high), 1.2 m under it looking up (low), or along the edge 10 m
					 * to one side at the turf's height (along). */
					float bearing = float.TryParse(Environment.GetEnvironmentVariable("FISHMMO_PERF_EDGE_BEARING"), System.Globalization.NumberStyles.Float,
						System.Globalization.CultureInfo.InvariantCulture, out float b) ? b : 20f;
					var outward = new Vector3(Mathf.Cos(bearing * Mathf.Deg2Rad), 0f, Mathf.Sin(bearing * Mathf.Deg2Rad));
					Vector3 at = city.Centre;
					for (float d = city.Radius + 4f; d > 2f; d -= 0.05f)
					{
						Vector3 p = city.Centre + outward * d;
						if (IsTurf(p.x, p.z))
						{
							at = p;
							break;
						}
					}
					float turf = GroundAt(at.x - outward.x * 4f, at.z - outward.z * 4f);
					at.y = turf;
					var side = new Vector3(-outward.z, 0f, outward.x);
					switch (view)
					{
						case "cloud-edge-high":
							eye = at + outward * 6f + Vector3.up * 4f;
							look = at - outward * 1f;
							break;
						case "cloud-edge-low":
							eye = at + outward * 6f - Vector3.up * 1.2f;
							look = at - outward * 1f + Vector3.up * 0.3f;
							break;
						case "cloud-edge-along":
							eye = at + side * 10f + outward * 1.5f + Vector3.up * 0.3f;
							look = at - side * 4f;
							break;
						default:
							eye = at + outward * 7f + Vector3.up * 0.4f;
							look = at - outward * 1f;
							break;
					}
					Debug.Log($"[ScenePerfProbe] {view}: the turf's edge at {at} (bearing {bearing:0}°), eye {eye}.");
					return true;
				}
				default:
				{
					float depth = city.Centre.y - city.Keel;
					var side = new Vector3(city.Radius * 2.2f, 0f, city.Radius * 0.6f);
					eye = new Vector3(city.Centre.x + side.x, Mathf.Max(world.DeckTop + 25f, city.Keel + depth * 0.3f), city.Centre.z + side.z);
					look = new Vector3(city.Centre.x, city.Centre.y - depth * 0.45f, city.Centre.z);
					return true;
				}
			}
		}

		/// <summary>In front of the scene's biggest fall, as a player would stand to look at it.</summary>
		private static bool Fall(out Vector3 eye, out Vector3 look)
		{
			eye = look = default;
			SceneWaterBodies bodies = UnityEngine.Object.FindAnyObjectByType<SceneWaterBodies>();
			if (bodies == null || bodies.Hydrology == null)
			{
				return false;
			}
			List<InlandWaterRenderer.Fall> falls = InlandWaterRenderer.FindFalls(bodies.Hydrology, 1.5f);
			if (falls.Count == 0)
			{
				return false;
			}
			InlandWaterRenderer.Fall f = falls.OrderByDescending(x => x.Drop).First();
			Vector3 down = f.FootPoint - f.LipPoint;
			down.y = 0f;
			down = down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.forward;
			float back = Mathf.Max(18f, f.Drop * 1.8f + f.Width * 1.5f);
			Vector3 at = f.FootPoint + down * back;
			eye = new Vector3(at.x, Mathf.Max(GroundAt(at.x, at.z) + 1.8f, f.FootPoint.y + 1.8f), at.z);
			look = Vector3.Lerp(f.LipPoint, f.FootPoint, 0.5f);
			return true;
		}

		private static (Vector3 At, Vector3 Out)? edgeSpot;

		/// <summary>
		/// The land point 40 m inside the scene's terrain edge nearest the middle of an edge, and the way out across it.
		/// </summary>
		private static void Edge(out Vector3 at, out Vector3 outward)
		{
			if (edgeSpot.HasValue)
			{
				at = edgeSpot.Value.At;
				outward = edgeSpot.Value.Out;
				return;
			}
			float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
			foreach (Terrain terrain in Terrain.activeTerrains)
			{
				Vector3 p = terrain.transform.position, size = terrain.terrainData.size;
				minX = Mathf.Min(minX, p.x);
				minZ = Mathf.Min(minZ, p.z);
				maxX = Mathf.Max(maxX, p.x + size.x);
				maxZ = Mathf.Max(maxZ, p.z + size.z);
			}
			const float inset = 40f;
			float sea = SeaLevel();
			at = new Vector3((minX + maxX) * 0.5f, 0f, maxZ - inset);
			outward = Vector3.forward;
			float nearest = float.MaxValue;
			// North, south, east, west: a point on each edge's inset line, walked out from the edge's middle.
			var edges = new (Vector3 Mid, Vector3 Along, float Half, Vector3 Out)[]
			{
				(new Vector3((minX + maxX) * 0.5f, 0f, maxZ - inset), Vector3.right, (maxX - minX) * 0.5f - inset, Vector3.forward),
				(new Vector3((minX + maxX) * 0.5f, 0f, minZ + inset), Vector3.right, (maxX - minX) * 0.5f - inset, Vector3.back),
				(new Vector3(maxX - inset, 0f, (minZ + maxZ) * 0.5f), Vector3.forward, (maxZ - minZ) * 0.5f - inset, Vector3.right),
				(new Vector3(minX + inset, 0f, (minZ + maxZ) * 0.5f), Vector3.forward, (maxZ - minZ) * 0.5f - inset, Vector3.left),
			};
			foreach (var e in edges)
			{
				for (float d = 0f; d < e.Half && d < nearest; d += 50f)
				{
					foreach (float sign in new[] { 1f, -1f })
					{
						Vector3 p = e.Mid + e.Along * (d * sign);
						if (GroundAt(p.x, p.z) > sea + 2f)
						{
							nearest = d;
							at = p;
							outward = e.Out;
							break;
						}
					}
				}
			}
			edgeSpot = (at, outward);
			report.Add($"edge view at ({at.x:0}, {at.z:0}), looking ({outward.x:0}, {outward.z:0}), {(nearest < float.MaxValue ? $"{nearest:0} m from the edge's middle" : "NO land on any edge")}");
		}

		/// <summary>Every renderer under the scene's backdrops: the ground rings, or (water) only the lakes and rivers drawn on them.</summary>
		private static List<Renderer> BackdropRenderers(bool water)
		{
			var found = new List<Renderer>();
			foreach (SceneBackdrop backdrop in UnityEngine.Object.FindObjectsByType<SceneBackdrop>(FindObjectsInactive.Exclude))
			{
				foreach (Renderer r in backdrop.GetComponentsInChildren<Renderer>())
				{
					// The rings are named "Ring <n> <side>" by SceneBackdropBuilder; everything else under it is water.
					if (r.enabled && (!water || !r.name.StartsWith("Ring ", StringComparison.Ordinal)))
					{
						found.Add(r);
					}
				}
			}
			return found;
		}

		/// <summary>What the backdrop draws, for the report: meshes, vertices, triangles and shaders, ground and water apart.</summary>
		private static string DescribeBackdrop()
		{
			List<Renderer> all = BackdropRenderers(false);
			if (all.Count == 0)
			{
				return "backdrop: none in this scene";
			}
			var sb = new StringBuilder("backdrop:");
			foreach (var group in all.GroupBy(r => r.name.StartsWith("Ring ", StringComparison.Ordinal) ? "ground" : "water"))
			{
				long verts = 0, tris = 0;
				foreach (Renderer r in group)
				{
					Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
					if (mesh != null)
					{
						verts += mesh.vertexCount;
						for (int s = 0; s < mesh.subMeshCount; s++)
						{
							tris += mesh.GetIndexCount(s) / 3;
						}
					}
				}
				string shaders = string.Join("/", group.Select(r => r.sharedMaterial != null ? r.sharedMaterial.shader.name : "none").Distinct());
				sb.Append($" {group.Key} {group.Count()} meshes, {verts:N0} verts, {tris:N0} tris ({shaders});");
			}
			return sb.ToString();
		}

		private static float SeaLevel() => SurfaceWater.TryGetLevel(out float sea) ? sea : 0f;

		private static Vector2? grassSpot;
		private static Vector3 grassDirection;

		/// <summary>
		/// The grass views, round the densest blade grass near the scene's middle: a player's eye (1.7 m, level), a
		/// third-person camera (about 3 m up, 20 degrees down), a high oblique (25 m up, 45 degrees) and straight down from 8 m.
		/// </summary>
		private static void GrassView(string view, out Vector3 eye, out Vector3 look, out Vector3 up)
		{
			Vector2 at2 = GrassSpot();
			Vector3 dir = grassDirection;
			float ground = GroundAt(at2.x, at2.y);
			var at = new Vector3(at2.x, ground, at2.y);
			up = Vector3.up;
			switch (view)
			{
				case "grass-eye":
					eye = at + Vector3.up * 1.7f;
					look = eye + (dir + Vector3.down * 0.05f) * 50f;
					break;
				case "grass-back":
					// The same eye turned round: at Flo Monolith grass-eye stands in a bush, which fills most of its frame.
					eye = at + Vector3.up * 1.7f;
					look = eye + (-dir + Vector3.down * 0.05f) * 50f;
					break;
				case "grass-third":
					eye = at - dir * 6f;
					eye.y = GroundAt(eye.x, eye.z) + 3.2f;
					look = at + dir * 4f + Vector3.up * 0.4f;
					look.y = GroundAt(look.x, look.z) + 0.4f;
					break;
				case "grass-high":
					eye = at - dir * 25f;
					eye.y = ground + 25f;
					look = at;
					break;
				default:
					eye = at + Vector3.up * 8f;
					look = at;
					up = dir;
					break;
			}
		}

		/// <summary>The densest blade grass (Detail_Grass* detail layers, summed over 9 x 9 cells) on a 25 m grid within 800 m of the middle, on gentle land.</summary>
		private static Vector2 GrassSpot()
		{
			if (grassSpot.HasValue)
			{
				return grassSpot.Value;
			}
			float sea = SeaLevel();
			Vector2 best = Land();
			float bestScore = -1f;
			for (float z = -800f; z <= 800f; z += 25f)
			{
				for (float x = -800f; x <= 800f; x += 25f)
				{
					float h = GroundAt(x, z);
					float slope = Mathf.Max(Mathf.Abs(GroundAt(x + 4f, z) - h), Mathf.Abs(GroundAt(x, z + 4f) - h)) / 4f;
					if (h < sea + 3f || slope > 0.2f)
					{
						continue;
					}
					float score = GrassAt(x, z) - Mathf.Sqrt(x * x + z * z) * 0.01f;
					if (score > bestScore)
					{
						bestScore = score;
						best = new Vector2(x, z);
					}
				}
			}
			// Look along the grass that runs furthest from there.
			float longest = -1f;
			grassDirection = Vector3.forward;
			for (int k = 0; k < 16; k++)
			{
				float angle = k * Mathf.PI / 8f;
				var d = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
				float run = 0f;
				while (run < 400f && GrassAt(best.x + d.x * (run + 10f), best.y + d.z * (run + 10f)) > 0f)
				{
					run += 10f;
				}
				if (run > longest)
				{
					longest = run;
					grassDirection = d;
				}
			}
			grassSpot = best;
			report.Add($"grass views round ({best.x:0}, {best.y:0}), grass score {bestScore:0}, looking ({grassDirection.x:0.00}, {grassDirection.z:0.00}) along {longest:0} m of grass");
			return best;
		}

		private static float GrassAt(float x, float z)
		{
			foreach (Terrain terrain in Terrain.activeTerrains)
			{
				TerrainData data = terrain.terrainData;
				Vector3 p = terrain.transform.position, size = data.size;
				if (x < p.x || z < p.z || x > p.x + size.x || z > p.z + size.z)
				{
					continue;
				}
				int res = data.detailResolution;
				int cx = Mathf.Clamp(Mathf.FloorToInt((x - p.x) / size.x * res) - 4, 0, Mathf.Max(0, res - 9));
				int cz = Mathf.Clamp(Mathf.FloorToInt((z - p.z) / size.z * res) - 4, 0, Mathf.Max(0, res - 9));
				DetailPrototype[] prototypes = data.detailPrototypes;
				float sum = 0f;
				for (int i = 0; i < prototypes.Length; i++)
				{
					GameObject prefab = prototypes[i]?.prototype;
					if (prefab == null || !prefab.name.StartsWith("Detail_Grass", StringComparison.Ordinal))
					{
						continue;
					}
					int[,] cells = data.GetDetailLayer(cx, cz, Mathf.Min(9, res), Mathf.Min(9, res), i);
					foreach (int c in cells)
					{
						sum += c;
					}
				}
				return sum;
			}
			return 0f;
		}

		/// <summary>The open land nearest the scene's middle: 10 m or more above the sea and gentle (under 15°).</summary>
		private static Vector2 Land()
		{
			float sea = SeaLevel();
			for (float r = 0f; r < 3000f; r += 25f)
			{
				int around = Mathf.Max(1, Mathf.CeilToInt(2f * Mathf.PI * r / 25f));
				for (int k = 0; k < around; k++)
				{
					float angle = k * 2f * Mathf.PI / around;
					float x = Mathf.Sin(angle) * r, z = Mathf.Cos(angle) * r;
					float h = GroundAt(x, z);
					float slope = Mathf.Max(Mathf.Abs(GroundAt(x + 4f, z) - h), Mathf.Abs(GroundAt(x, z + 4f) - h)) / 4f;
					if (h > sea + 10f && slope < 0.27f)
					{
						return new Vector2(x, z);
					}
				}
			}
			return Vector2.zero;
		}

		private static readonly Dictionary<TerrainData, bool[,]> turfMasks = new Dictionary<TerrainData, bool[,]>();

		/// <summary>True where a terrain has solid turf at (x, z): its hole mask, cell by cell, as the cut wrote it.</summary>
		private static bool IsTurf(float x, float z)
		{
			foreach (Terrain terrain in Terrain.activeTerrains)
			{
				TerrainData data = terrain.terrainData;
				Vector3 p = terrain.transform.position, size = data.size;
				if (x < p.x || z < p.z || x > p.x + size.x || z > p.z + size.z)
				{
					continue;
				}
				if (!turfMasks.TryGetValue(data, out bool[,] mask))
				{
					int res = data.holesResolution;
					mask = data.GetHoles(0, 0, res, res);
					turfMasks[data] = mask;
				}
				int n = mask.GetLength(0);
				int cx = Mathf.Clamp((int)((x - p.x) / size.x * n), 0, n - 1), cz = Mathf.Clamp((int)((z - p.z) / size.z * n), 0, n - 1);
				return mask[cz, cx];
			}
			return false;
		}

		/// <summary>
		/// FISHMMO_PERF_FLY="x,z;x,z;…": instead of the timed views, the camera flies the polyline at FISHMMO_PERF_FLY_HEIGHT
		/// metres over the ground (8), looking along its way and FISHMMO_PERF_FLY_PITCH degrees down (12), over
		/// FISHMMO_PERF_FLY_FRAMES natural frames (360), and writes each as fly/frame_NNNN.png for a fly-through video. It first
		/// holds the opening pose for FlyWarmFrames, so the streamed terrains, grass and scatter are taken on before frame one.
		/// </summary>
		private static List<Vector2> FlyPath
		{
			get
			{
				if (flyParsed)
				{
					return flyPath;
				}
				flyParsed = true;
				string spec = Environment.GetEnvironmentVariable("FISHMMO_PERF_FLY");
				if (string.IsNullOrEmpty(spec))
				{
					return null;
				}
				var points = new List<Vector2>();
				foreach (string pair in spec.Split(';'))
				{
					string[] xz = pair.Split(',');
					if (xz.Length == 2 && float.TryParse(xz[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
						&& float.TryParse(xz[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
					{
						points.Add(new Vector2(x, z));
					}
				}
				flyPath = points.Count >= 2 ? points : null;
				return flyPath;
			}
		}

		private const int FlyWarmFrames = 240;
		private static bool flyParsed;
		private static List<Vector2> flyPath;
		private static float flyHeight;

		private static float FlyFloat(string name, float fallback)
			=> float.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

		/// <summary>The point <paramref name="distance"/> metres along the fly path, and the way it heads there.</summary>
		private static Vector2 FlyAlong(float distance, out Vector2 heading)
		{
			List<Vector2> path = FlyPath;
			for (int i = 0; i + 1 < path.Count; i++)
			{
				float length = Vector2.Distance(path[i], path[i + 1]);
				if (distance <= length || i + 2 == path.Count)
				{
					heading = (path[i + 1] - path[i]).normalized;
					return Vector2.Lerp(path[i], path[i + 1], length > 0f ? Mathf.Clamp01(distance / length) : 0f);
				}
				distance -= length;
			}
			heading = Vector2.up;
			return path[0];
		}

		private static void Fly()
		{
			List<Vector2> path = FlyPath;
			int frames = Mathf.Max(2, (int)FlyFloat("FISHMMO_PERF_FLY_FRAMES", 360f));
			float height = FlyFloat("FISHMMO_PERF_FLY_HEIGHT", 8f), pitch = FlyFloat("FISHMMO_PERF_FLY_PITCH", 12f);
			float total = 0f;
			for (int i = 0; i + 1 < path.Count; i++)
			{
				total += Vector2.Distance(path[i], path[i + 1]);
			}
			int shot = frame - FlyWarmFrames;
			Vector2 at = FlyAlong(total * Mathf.Clamp01(shot / (float)(frames - 1)), out Vector2 heading);
			// Over the ground ahead as well as below, eased, so the camera neither dips into a rise nor jumps at each step.
			Vector2 ahead = at + heading * 6f;
			float ground = Mathf.Max(GroundAt(at.x, at.y), GroundAt(ahead.x, ahead.y)) + height;
			flyHeight = frame == 0 ? ground : Mathf.Lerp(flyHeight, ground, 0.12f);
			camera.transform.position = new Vector3(at.x, flyHeight, at.y);
			camera.transform.rotation = Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.y)) * Quaternion.Euler(pitch, 0f, 0f);
			if (shot >= 0)
			{
				string folder = Path.Combine(output, "fly");
				Directory.CreateDirectory(folder);
				var still = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
				RenderTexture.active = target;
				still.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
				File.WriteAllBytes(Path.Combine(folder, $"frame_{shot:D4}.png"), still.EncodeToPNG());
				UnityEngine.Object.DestroyImmediate(still);
			}
			if (shot == 0)
			{
				report.Add($"fly: {path.Count} points, {total:F0} m over {frames} frames at {height:F1} m, pitch {pitch:F0}°");
				report.Add($"fly: {DetailScatterSystem.Describe()}");
			}
			frame++;
			if (shot >= frames - 1)
			{
				Finish(0);
			}
		}

		private static float GroundAt(float x, float z)
		{
			foreach (Terrain terrain in Terrain.activeTerrains)
			{
				Vector3 p = terrain.transform.position, size = terrain.terrainData.size;
				if (x >= p.x && z >= p.z && x <= p.x + size.x && z <= p.z + size.z)
				{
					return terrain.SampleHeight(new Vector3(x, 0f, z)) + p.y;
				}
			}
			return 0f;
		}

		/// <summary>Runs <paramref name="act"/> as every camera begins to render; returns what stops it.</summary>
		private static Action BeforeEachCamera(Action act)
		{
			bool fogWas = RenderSettings.fog;
			Action<ScriptableRenderContext, Camera> hook = (_, _) => act();
			RenderPipelineManager.beginCameraRendering += hook;
			return () =>
			{
				RenderPipelineManager.beginCameraRendering -= hook;
				RenderSettings.fog = fogWas;
			};
		}

		/// <summary>Switches one system off; returns what switches it back on.</summary>
		private static Action Apply(string variant)
		{
			// Several at once: "a+b".
			if (variant.Contains('+'))
			{
				var undo = variant.Split('+').Select(part => Apply(part.Trim())).Where(a => a != null).ToList();
				return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i](); };
			}
			if (variant.StartsWith("cloud:"))
			{
				return Cloud(variant.Substring("cloud:".Length));
			}
			if (variant.StartsWith("hook:"))
			{
				return Unhook(variant.Substring("hook:".Length));
			}
			if (variant.StartsWith("backdropfade:"))
			{
				// "backdropfade:<from>:<to>": the distances (m) the backdrop's arrays fade over (FishMMO/Backdrop Ground's
				// _FishBackdropDetail), on its shared material for this step; 0:0 draws the colour bake alone.
				string[] parts = variant.Substring("backdropfade:".Length).Split(':');
				var vector = new Vector4(float.Parse(parts[0]), float.Parse(parts[1]), 0f, 0f);
				var changed = new List<(Material Material, Vector4 Was)>();
				foreach (Renderer r in BackdropRenderers(false))
				{
					Material m = r.sharedMaterial;
					if (m != null && m.HasProperty("_FishBackdropDetail") && !changed.Exists(c => c.Material == m))
					{
						changed.Add((m, m.GetVector("_FishBackdropDetail")));
						m.SetVector("_FishBackdropDetail", vector);
					}
				}
				return () => changed.ForEach(c => c.Material.SetVector("_FishBackdropDetail", c.Was));
			}
			if (variant.StartsWith("grassdist="))
			{
				// The grass distance, metres, over the player's setting (ClientGrassSettings, default 200).
				float was = GrassBladeSystem.DistanceOverride;
				GrassBladeSystem.DistanceOverride = float.Parse(variant.Substring("grassdist=".Length), System.Globalization.CultureInfo.InvariantCulture);
				return () => GrassBladeSystem.DistanceOverride = was;
			}
			if (variant == "noangular")
			{
				// Candidacy against the far plane's one margin again (TerrainGpuRenderer.AngularMargins off): the empty draws it removes.
				TerrainGpuRenderer.AngularMargins = false;
				return () => TerrainGpuRenderer.AngularMargins = true;
			}
			if (variant == "noexact")
			{
				// Small runs' levels from the run's box again (TerrainGpuRenderer.ExactRunLevels off): the empty draws it removes.
				TerrainGpuRenderer.ExactRunLevels = false;
				return () => TerrainGpuRenderer.ExactRunLevels = true;
			}
			if (variant == "nohiz")
			{
				// The depth pyramid's occlusion off (FishDepthPyramid.Enabled): the empty draws Hi-Z alone makes.
				bool was = FishDepthPyramid.Enabled;
				FishDepthPyramid.Enabled = false;
				return () => FishDepthPyramid.Enabled = was;
			}
			if (variant == "cache")
			{
				// The cached main-light shadows on (CachedMainLightShadows): the static casters leave URP's culling.
				bool was = CachedMainLightShadows.Enabled;
				CachedMainLightShadows.Enabled = true;
				return () => CachedMainLightShadows.Enabled = was;
			}
			if (variant == "cachenothing")
			{
				// The cache's passes on but drawing no casters, URP keeping the static casters (CachedMainLightShadows.DebugDrawNothing).
				bool was = CachedMainLightShadows.Enabled;
				CachedMainLightShadows.Enabled = true;
				CachedMainLightShadows.DebugDrawNothing = true;
				return () => { CachedMainLightShadows.Enabled = was; CachedMainLightShadows.DebugDrawNothing = false; };
			}
			if (variant == "nojoin")
			{
				// The props' camera parts drawn one a command again (TerrainGpuRenderer.JoinSlotParts off; relaid out next camera).
				TerrainGpuRenderer.JoinSlotParts = false;
				return () => TerrainGpuRenderer.JoinSlotParts = true;
			}
			if (variant == "noearly")
			{
				// The grass kernel's exact early exits off (GrassBladeRenderer.EarlyExits): its blade counts must not change.
				GrassBladeRenderer.EarlyExits = false;
				return () => GrassBladeRenderer.EarlyExits = true;
			}
			if (variant == "grassstats")
			{
				// The generate kernel's exit counters on (GrassBladeRenderer.RejectStats): the grass line says where candidates end.
				GrassBladeRenderer.RejectStats = true;
				return () => GrassBladeRenderer.RejectStats = false;
			}
			if (variant == "grasshide")
			{
				// The blades generated as ever but not drawn: the generation's cost apart from the drawing's.
				GrassBladeRenderer.HideDraws = true;
				return () => GrassBladeRenderer.HideDraws = false;
			}
			if (variant.StartsWith("grassset:"))
			{
				// `grassset:<name>:Field=value;Field=value`: several fields of the grass profile at once, to compare whole looks.
				var undo = new List<Action>();
				foreach (string one in variant.Substring(variant.IndexOf(':', "grassset:".Length) + 1).Split(';'))
				{
					undo.Add(Apply("grass:" + one));
				}
				return () => undo.ForEach(restore => restore?.Invoke());
			}
			if (variant.StartsWith("grass:") || variant.StartsWith("grassrings="))
			{
				// The grass profile, live (restored after): `grass:Field=value` sets a number field of GrassBladeSettings,
				// `grassrings=k` scales every ring's blades per square metre by k (fewer blades, same reach).
				GrassBladeSettings g = TerrainRenderProfile.Active != null ? TerrainRenderProfile.Active.Grass : null;
				if (g == null)
				{
					return () => { };
				}
				if (variant.StartsWith("grassrings="))
				{
					float k = float.Parse(variant.Substring("grassrings=".Length), System.Globalization.CultureInfo.InvariantCulture);
					Vector2[] rings = g.Rings;
					g.Rings = rings.Select(r => new Vector2(r.x, r.y * k)).ToArray();
					return () => g.Rings = rings;
				}
				string[] kv = variant.Substring("grass:".Length).Split('=');
				FieldInfo field = typeof(GrassBladeSettings).GetField(kv[0]);
				if (field == null)
				{
					return null;
				}
				object was = field.GetValue(g);
				object value = field.FieldType == typeof(int) ? (object)int.Parse(kv[1]) : float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
				field.SetValue(g, value);
				return () => field.SetValue(g, was);
			}
			if (variant.StartsWith("shadowdist=") || variant.StartsWith("cascades=") || variant.StartsWith("shadowres=") || variant.StartsWith("stp="))
			{
				// The pipeline asset, live (restored after): main-light shadow distance (m), cascade count, shadow map
				// resolution, or render scale with the STP upscaler.
				var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
				string number = variant.Substring(variant.IndexOf('=') + 1);
				if (variant.StartsWith("shadowdist="))
				{
					float was = asset.shadowDistance;
					asset.shadowDistance = float.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
					return () => asset.shadowDistance = was;
				}
				if (variant.StartsWith("cascades="))
				{
					int was = asset.shadowCascadeCount;
					asset.shadowCascadeCount = int.Parse(number);
					return () => asset.shadowCascadeCount = was;
				}
				if (variant.StartsWith("shadowres="))
				{
					int was = asset.mainLightShadowmapResolution;
					asset.mainLightShadowmapResolution = int.Parse(number);
					return () => asset.mainLightShadowmapResolution = was;
				}
				float scaleWas = asset.renderScale;
				UpscalingFilterSelection filterWas = asset.upscalingFilter;
				asset.renderScale = float.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
				asset.upscalingFilter = UpscalingFilterSelection.STP;
				return () =>
				{
					asset.renderScale = scaleWas;
					asset.upscalingFilter = filterWas;
				};
			}
			if (variant.StartsWith("aa:"))
			{
				// aa:<samples>:<scale>: a spatial MSAA comparison. URP takes samples from a camera's
				// target texture when present, so changing the pipeline asset alone would silently test 1x.
				string[] values = variant.Split(':');
				int samples = int.Parse(values[1]);
				float scale = float.Parse(values[2], System.Globalization.CultureInfo.InvariantCulture);
				var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
				var data = camera.GetUniversalAdditionalCameraData();
				float scaleWas = asset.renderScale;
				int samplesWas = asset.msaaSampleCount, targetWas = target.antiAliasing;
				var filterWas = asset.upscalingFilter;
				var aaWas = data.antialiasing;
				bool allowWas = camera.allowMSAA;
				asset.renderScale = scale;
				asset.msaaSampleCount = samples;
				asset.upscalingFilter = UpscalingFilterSelection.Linear;
				data.antialiasing = AntialiasingMode.None;
				camera.allowMSAA = true;
				if (RenderTexture.active == target) RenderTexture.active = null;
				target.Release();
				target.antiAliasing = samples;
				target.Create();
				report.Add($"  AA comparison: MSAA {samples}, scale {scale:0.00}, target samples {target.antiAliasing}, camera AA {data.antialiasing}");
				return () =>
				{
					asset.renderScale = scaleWas;
					asset.msaaSampleCount = samplesWas;
					asset.upscalingFilter = filterWas;
					data.antialiasing = aaWas;
					camera.allowMSAA = allowWas;
					if (RenderTexture.active == target) RenderTexture.active = null;
					target.Release();
					target.antiAliasing = targetWas;
					target.Create();
				};
			}
			if (variant.StartsWith("batchgap="))
			{
				// TerrainGpuRenderer.BatchGap held at a number: one call bridging that many unwanted commands of its batch.
				int was = TerrainGpuRenderer.BatchGap;
				TerrainGpuRenderer.BatchGap = int.Parse(variant.Substring("batchgap=".Length));
				return () => TerrainGpuRenderer.BatchGap = was;
			}
			if (variant.StartsWith("quality:"))
			{
				int was = QualitySettings.GetQualityLevel();
				QualitySettings.SetQualityLevel(int.Parse(variant.Substring("quality:".Length)), true);
				return () => QualitySettings.SetQualityLevel(was, true);
			}
			var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			if (variant == "before-frames")
			{
				// The look formerly's frame changes: native resolution, MSAA 4x, no STP, the clouds marched in full to 20 km.
				var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
				float scaleWas = asset.renderScale;
				UpscalingFilterSelection filterWas = asset.upscalingFilter;
				int msaaWas = asset.msaaSampleCount;
				asset.renderScale = 1f;
				asset.upscalingFilter = UpscalingFilterSelection.Auto;
				asset.msaaSampleCount = 4;
				Action clouds = Apply("cloud:fullmarch=20000");
				return () =>
				{
					clouds?.Invoke();
					asset.renderScale = scaleWas;
					asset.upscalingFilter = filterWas;
					asset.msaaSampleCount = msaaWas;
				};
			}
			if (variant.StartsWith("far:"))
			{
				// The camera's far plane held at a distance (SceneBackdrop raises it to its FarPlaneMetres, 20 km, while loaded).
				float far = float.Parse(variant.Substring("far:".Length), System.Globalization.CultureInfo.InvariantCulture);
				float farWas = camera.farClipPlane;
				Action restore = BeforeEachCamera(() => camera.farClipPlane = far);
				return () => { restore(); camera.farClipPlane = farWas; };
			}
			if (variant.StartsWith("feature:"))
			{
				string name = variant.Substring("feature:".Length);
				var off = Features().Where(f => f != null && f.name == name && f.isActive).ToList();
				off.ForEach(f => f.SetActive(false));
				return () => off.ForEach(f => f.SetActive(true));
			}
			switch (variant)
			{
				case "grassflat":
				case "grassold":
				{
					// The grass as it was: "grassflat" without the top-down lay-over and edge-on thickening,
					// "grassold" also with the old rings and metre-only widening.
					GrassBladeSettings g = TerrainRenderProfile.Active != null ? TerrainRenderProfile.Active.Grass : null;
					if (g == null)
					{
						return () => { };
					}
					float lay = g.TopDownLayDegrees, thicken = g.EdgeOnThicken, exponent = g.WidenExponent, widen = g.MaxWiden, pixels = g.MaxBladePixels;
					Vector2[] rings = g.Rings;
					int cap = g.BladeCap;
					g.TopDownLayDegrees = 0f;
					g.EdgeOnThicken = 0f;
					if (variant == "grassold")
					{
						g.WidenExponent = 0.5f;
						g.MaxWiden = 6f;
						g.MaxBladePixels = 8f;
						g.Rings = new[] { new Vector2(8f, 1600f), new Vector2(20f, 480f), new Vector2(50f, 110f), new Vector2(120f, 22f), new Vector2(300f, 4.5f) };
						g.BladeCap = 2500000;
					}
					return () =>
					{
						g.TopDownLayDegrees = lay;
						g.EdgeOnThicken = thicken;
						g.WidenExponent = exponent;
						g.MaxWiden = widen;
						g.MaxBladePixels = pixels;
						g.Rings = rings;
						g.BladeCap = cap;
					};
				}
				case "scattercullingoff":
				{
					bool was = DetailScatterRenderer.CullInstances;
					DetailScatterRenderer.CullInstances = false;
					return () => DetailScatterRenderer.CullInstances = was;
				}
				case "allgrasschannels":
				{
					bool was = GrassBladeRenderer.UseActiveChannels;
					GrassBladeRenderer.UseActiveChannels = false;
					return () => GrassBladeRenderer.UseActiveChannels = was;
				}
				case "cpugather":
					GrassBladeRenderer.GpuGather = false;
					return () => GrassBladeRenderer.GpuGather = true;
				case "nocavegate":
					// The underground gate off: clouds and fog drawn in a sealed cave as before it (UndergroundView.Enabled).
					UndergroundView.Enabled = false;
					return () => UndergroundView.Enabled = true;
				case "regather":
					GrassBladeRenderer.AlwaysRegather = true;
					return () => GrassBladeRenderer.AlwaysRegather = false;
				case "scatterregen":
					// The detail scatter generated on every render, as before its reuse (DetailScatterRenderer.RegatherMetres).
					DetailScatterRenderer.AlwaysRegenerate = true;
					return () => DetailScatterRenderer.AlwaysRegenerate = false;
				case "godrays":
					SkySystem.DrawGodRays = false;
					return () => SkySystem.DrawGodRays = true;
				case "cloudshadows":
					SkySystem.DrawCloudShadows = false;
					return () => SkySystem.DrawCloudShadows = true;
				case "whiterain":
					// The march's rain hang lit as rain's whatever falls (WeatherFogPresenter.FallingTint off).
					return BeforeEachCamera(() => Shader.SetGlobalVector("_FishCloudRainTint", new Vector4(1f, 1f, 1f, 1f)));
				case "regionfog":
				{
					// A region's fog as a swamp would have it, drawn by the volumetric fog layer (FogLayerView.WithRegion).
					FogState was = FogComposer.Base;
					FogComposer.SetRegionFog(new FogState { Enabled = true, Mode = FogMode.Exponential, Density = 0.02f, Depth = 40f });
					return () => FogComposer.Base = was;
				}
				case "fog":
					// Every fog at once (FogToggle): the layer's passes, the ground mist and the distance fog.
					SkySystem.EditorFogOff = true;
					return () => SkySystem.EditorFogOff = false;
				// One fog at a time, each taken out just before every camera renders (SkySystem and FogComposer publish them
				// once a frame in Update, so this runs after them and nothing of the game's own changes):
				case "unityfog":
					// Unity's distance fog (RenderSettings.fog, FogComposer): the MixFog every surface shader applies.
					return BeforeEachCamera(() => RenderSettings.fog = false);
				case "foglayer":
					// The weather's fog layer, as the cloud march walks it (FogLayerView: _FishFogLayer, _FishFogShell).
					return BeforeEachCamera(() =>
					{
						Shader.SetGlobalVector("_FishFogLayer", Vector4.zero);
						Shader.SetGlobalVector("_FishFogShell", Vector4.zero);
					});
				case "mist":
					// The ground mist (SkySystem.PublishMist, FishMist.hlsl).
					return BeforeEachCamera(() => Shader.SetGlobalVector("_FishMist", Vector4.zero));
				case "rainhaze":
					// The rain haze hanging under wet cloud columns (_FishCloudSub).
					return BeforeEachCamera(() => Shader.SetGlobalVector("_FishCloudSub", Vector4.zero));
				case "cloudhaze":
					// The aerial perspective on the clouds themselves (_FishCloudHaze: its distance pushed out of reach).
					return BeforeEachCamera(() =>
					{
						Vector4 haze = Shader.GetGlobalVector("_FishCloudHaze");
						Shader.SetGlobalVector("_FishCloudHaze", new Vector4(haze.x, haze.y, haze.z, 1e9f));
					});
				case "skyfog":
					// The sky's own horizon blend toward the fog colour (_FishSkyFogColor.a).
					return BeforeEachCamera(() =>
					{
						Vector4 fog = Shader.GetGlobalVector("_FishSkyFogColor");
						Shader.SetGlobalVector("_FishSkyFogColor", new Vector4(fog.x, fog.y, fog.z, 0f));
					});
				case "precip":
					// The falling rain, snow and hail not drawn (WeatherPresentation.EditorPrecipitationOff); splashes stay.
					WeatherPresentation.EditorPrecipitationOff = true;
					return () => WeatherPresentation.EditorPrecipitationOff = false;
				case "clouds":
					// The cloud march off (the editor's cloud switch): the height fog and the froxel volume then draw the
					// fog layer in its place, and the mist and rain haze, which live only in the march, go with it.
					SkySystem.EditorCloudsOff = true;
					return () => SkySystem.EditorCloudsOff = CloudsHeldOff;
				// FORCED conditions, for pictures of a layer the probe's weather does not raise by itself (labelled as such):
				case "forcefog":
				{
					// A moderate calm fog (channel 0.4, ~200 m visibility, 60 m deep) published as the game would publish it, with a
					// shell from the highest terrain.
					float highest = Terrain.activeTerrains.Length > 0 ? Terrain.activeTerrains.Max(t => t.GetPosition().y + t.terrainData.size.y) : 200f;
					return BeforeEachCamera(() =>
					{
						// FogLayerView.Of takes the depth from the frame's own air (FogLayer.In), which is 0 when the weather made no
						// fog: built here with a 60 m radiation fog's depth instead, everything else as Of builds it.
						const float depth = 60f;
						var view = new FogLayerView
						{
							Extinction = AirPhysics.FogExtinction(0.4f),
							Depth = depth,
							Lift = 0f,
							TopSoftness = Mathf.Max(0.5f, depth * FogLayerView.TopShare(depth, 0f, 0f)),
							Patchiness = Mathf.Lerp(0.9f, 0.35f, 0.4f),
							WindSpeed = FogLayerView.DriftWind(1f, depth, 0f),
						};
						FogLayerView.ReplaceCurrent(view);
						Vector2 shell = view.Shell(highest, highest);
						Shader.SetGlobalVector("_FishFogLayer", new Vector4(view.Extinction, view.Depth, view.Lift, view.TopSoftness));
						// w as SkySystem published it: the steepest the ground rises, for the march's leaps over the fog's top.
						Shader.SetGlobalVector("_FishFogShell", new Vector4(shell.x, shell.y, 1f, Shader.GetGlobalVector("_FishFogShell").w));
					});
				}
				case "forcemist":
					// Ground mist as ready as open ground gets: 0.8 K short of saturation, unstirred, a calm clear night's cooling.
					return BeforeEachCamera(() => Shader.SetGlobalVector("_FishMist", new Vector4(0.8f, 1f, 1f, 300f)));
				case "cloudfix":
					// The four diagnostics the profile asset holds away from their defaults, put back to them together.
					return Apply("cloud:clip=1.25+cloud:blur=3+cloud:maxod=0.35+cloud:lightphase=0");
				case "details":
					TerrainInstancingShared.SetDrawsDetails(camera, false);
					return () => TerrainInstancingShared.SetDrawsDetails(camera, true);
				case "shadows":
				{
					float was = pipeline.shadowDistance;
					pipeline.shadowDistance = 0f;
					return () => pipeline.shadowDistance = was;
				}
				case "post":
				{
					var data = camera.GetUniversalAdditionalCameraData();
					bool was = data.renderPostProcessing;
					data.renderPostProcessing = false;
					return () => data.renderPostProcessing = was;
				}
				case "dither":
				{
					// The camera's final dither on (as ClientCameraSettings sets it on the game's camera).
					var data = camera.GetUniversalAdditionalCameraData();
					bool was = data.dithering;
					data.dithering = true;
					return () => data.dithering = was;
				}
				case "falls":
				{
					// Every waterfall's curtain and spray (InlandWaterRenderer's "Fall"/"Spray" children).
					var on = new List<Renderer>();
					foreach (InlandWaterRenderer inland in UnityEngine.Object.FindObjectsByType<InlandWaterRenderer>(FindObjectsInactive.Exclude))
					{
						foreach (Renderer part in inland.GetComponentsInChildren<Renderer>())
						{
							if (part.enabled && (part.name.StartsWith("Fall ") || part.name.StartsWith("Spray ")))
							{
								on.Add(part);
							}
						}
					}
					on.ForEach(r => r.enabled = false);
					return () => on.ForEach(r => r.enabled = true);
				}
				case "vegold":
					Shader.SetGlobalFloat("_FishVegetationDiag", 1f);
					return () => Shader.SetGlobalFloat("_FishVegetationDiag", 0f);
				case "vegtrace":
					Shader.SetGlobalFloat("_FishVegContactAlways", 1f);
					return () => Shader.SetGlobalFloat("_FishVegContactAlways", 0f);
				case "nocascadecull":
					// Every tree drawn into every shadow cascade again (ShadowCascadeCulling).
					ShadowCascadeCulling.Enabled = false;
					return () => ShadowCascadeCulling.Enabled = true;
				case "vegplantconst":
					// Every per-plant value as a constant (FishVegetationPasses.hlsl _FishVegPlantConst): the most a per-instance
					// precompute of them could save. Draws every plant alike.
					Shader.SetGlobalFloat("_FishVegPlantConst", 1f);
					return () => Shader.SetGlobalFloat("_FishVegPlantConst", 0f);
				case "castercullall":
					Shader.SetGlobalFloat("_FishCasterCullAll", 1f);
					return () => Shader.SetGlobalFloat("_FishCasterCullAll", 0f);
				case "noprime":
					// The trees' alpha-tested lit pass drawn alone again, writing its own depth (TerrainGpuRenderer.PrimeAlphaTested).
					TerrainGpuRenderer.PrimeAlphaTested = false;
					return () => TerrainGpuRenderer.PrimeAlphaTested = true;
				case "nobatch":
					// One indirect call a command again, not one a material over a merged mesh (TerrainGpuRenderer.BatchDraws).
					TerrainGpuRenderer.BatchDraws = false;
					return () => TerrainGpuRenderer.BatchDraws = true;
				case "nolooks":
					// Every prop drawn through its own material again, not through its look family's (TerrainGpuRenderer.LookArrays); same textures.
					TerrainGpuRenderer.LookArrays = false;
					return () => TerrainGpuRenderer.LookArrays = true;
				case "nogeometrycull":
				{
					bool was = TerrainGpuRenderer.CullLightGeometry; TerrainGpuRenderer.CullLightGeometry = false;
					return () => TerrainGpuRenderer.CullLightGeometry = was;
				}
				case "nosunroute":
				{
					bool was = DirectionalShadowDraws.Enabled; DirectionalShadowDraws.Enabled = false;
					return () => DirectionalShadowDraws.Enabled = was;
				}
				case "nolightparts":
				{
					bool was = TerrainGpuRenderer.CullLightParts; TerrainGpuRenderer.CullLightParts = false;
					return () => TerrainGpuRenderer.CullLightParts = was;
				}
				case "nolightcull":
				{
					bool was = TerrainGpuRenderer.CullLightCommands;
					TerrainGpuRenderer.CullLightCommands = false;
					return () => TerrainGpuRenderer.CullLightCommands = was;
				}
				case "nobrg":
					// The GPU-driven props and trees through RenderMeshIndirect again, not the BatchRendererGroup (TerrainGpuRenderer.UseBrg).
					TerrainGpuRenderer.UseBrg = false;
					return () => TerrainGpuRenderer.UseBrg = true;
				case "batchgap2":
				{
					// Batched calls bridging up to two unwanted commands (TerrainGpuRenderer.BatchGap): fewer calls, more empty draws.
					int was = TerrainGpuRenderer.BatchGap;
					TerrainGpuRenderer.BatchGap = 2;
					return () => TerrainGpuRenderer.BatchGap = was;
				}
				case "noocclusion":
					FishDepthPyramid.Enabled = false;
					return () => FishDepthPyramid.Enabled = true;
				case "notrails":
				{
					// The trail map off (GroundTrailMap): every reader early-outs on its validity, so this prices the reads.
					TerrainRenderProfile profile = TerrainRenderProfile.Active;
					if (profile == null)
					{
						return null;
					}
					bool was = profile.GroundTrails;
					profile.GroundTrails = false;
					return () => profile.GroundTrails = was;
				}
				case "deepsnow":
				{
					// White ground with a metre of deep snow past the blanket, held (pair with nobury to price the grass cut).
					WorldSimController sim = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
					if (sim == null)
					{
						return null;
					}
					sim.CoverOverride = new WeatherCover { Snow = 1f };
					sim.HoldDeepSnow(1f);
					return () => sim.ResetCover();
				}
				case "nobury":
					// Buried grass generated and drawn again (FishGrassBlades.compute GrassBuried off).
					GrassBladeRenderer.CullBuried = false;
					return () => GrassBladeRenderer.CullBuried = true;
				case "nocamera":
					// The editor's own GPU time alone in the natural frames (the timed renders still draw the camera).
					camera.enabled = false;
					return () => camera.enabled = true;
				case "depthprime":
				{
					// Depth priming forced on every renderer (URP leaves it off under MSAA: pair it with msaa1).
					var changed = new List<(UniversalRendererData Data, DepthPrimingMode Was)>();
					FieldInfo list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
					if (list?.GetValue(pipeline) is ScriptableRendererData[] all)
					{
						foreach (ScriptableRendererData d in all)
						{
							if (d is UniversalRendererData universal)
							{
								changed.Add((universal, universal.depthPrimingMode));
								universal.depthPrimingMode = DepthPrimingMode.Forced;
							}
						}
					}
					return () => changed.ForEach(c => c.Data.depthPrimingMode = c.Was);
				}
				case "msaa2":
				{
					int was = pipeline.msaaSampleCount;
					pipeline.msaaSampleCount = 2;
					return () => pipeline.msaaSampleCount = was;
				}
				case "ssaoafter":
				{
					// URP's SSAO applied after the opaques (no depth prepass needed for it). Its settings are internal.
					var changed = new List<(object Settings, FieldInfo Field, object Was)>();
					foreach (ScriptableRendererFeature feature in Features())
					{
						if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
						{
							continue;
						}
						object settings = feature.GetType().GetField("m_Settings", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(feature);
						FieldInfo after = settings?.GetType().GetField("AfterOpaque", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
						if (after != null)
						{
							changed.Add((settings, after, after.GetValue(settings)));
							after.SetValue(settings, true);
						}
					}
					return () => changed.ForEach(c => c.Field.SetValue(c.Settings, c.Was));
				}
				case "msaa1":
				{
					int was = pipeline.msaaSampleCount;
					pipeline.msaaSampleCount = 1;
					return () => pipeline.msaaSampleCount = was;
				}
				case "scale50":
				{
					float was = pipeline.renderScale;
					pipeline.renderScale = 0.5f;
					return () => pipeline.renderScale = was;
				}
				case "unityterrain":
				{
					// The ground drawn by Unity's terrain instead of the client's own heightmap draw (TerrainHeightmapSystem): the A/B.
					bool? was = TerrainHeightmapSystem.Override;
					TerrainHeightmapSystem.Override = false;
					return () => TerrainHeightmapSystem.Override = was;
				}
				case "terrain":
				{
					var on = Terrain.activeTerrains.Where(t => t.enabled).ToList();
					on.ForEach(t => t.enabled = false);
					return () => on.ForEach(t => t.enabled = true);
				}
				case "backdrop":
				case "backdropwater":
				{
					// The renderers only: SceneBackdrop itself stays on, so the camera's far plane it raised (and everything
					// else drawn to that distance) is unchanged and the difference is the backdrop's own draws.
					List<Renderer> on = BackdropRenderers(variant == "backdropwater");
					on.ForEach(r => r.enabled = false);
					return () => on.ForEach(r => r.enabled = true);
				}
				case "water":
				{
					var on = new List<Behaviour>();
					on.AddRange(UnityEngine.Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Exclude));
					on.AddRange(UnityEngine.Object.FindObjectsByType<InlandWaterRenderer>(FindObjectsInactive.Exclude));
					on.AddRange(UnityEngine.Object.FindObjectsByType<WaterShore>(FindObjectsInactive.Exclude));
					on = on.Where(b => b.enabled).ToList();
					on.ForEach(b => b.enabled = false);
					return () => on.ForEach(b => b.enabled = true);
				}
				case "waterblocks":
				{
					// The inland water as it was drawn before its surfaces had copies of their own: each lake, river,
					// curtain and spray back on its shared material with its numbers on a property block (outside the SRP Batcher).
					var put = new List<(MeshRenderer Renderer, Material Copy)>();
					foreach (InlandWaterRenderer inland in UnityEngine.Object.FindObjectsByType<InlandWaterRenderer>(FindObjectsInactive.Exclude))
					{
						foreach (MeshRenderer part in inland.GetComponentsInChildren<MeshRenderer>())
						{
							Material copy = part.sharedMaterial;
							Material source = copy == null ? null
								: copy.shader == inland.Material?.shader ? inland.Material
								: copy.shader == inland.FallMaterial?.shader ? inland.FallMaterial
								: copy.shader == inland.SprayMaterial?.shader ? inland.SprayMaterial : null;
							if (source == null || copy == source)
							{
								continue;
							}
							var block = new MaterialPropertyBlock();
							bool surface = source == inland.Material, curtain = source == inland.FallMaterial;
							var vectors = new List<string>();
							if (surface)
							{
								vectors.AddRange(new[] { "_RiverFlowInfo", "_RiverFall0", "_RiverFall1", "_RiverFall2", "_RiverFall3" });
								vectors.AddRange(Enumerable.Range(0, 15).Select(i => "_InlandLook" + i));
							}
							else
							{
								vectors.AddRange(curtain ? new[] { "_FallWater", "_FallFoam", "_FallAbsorb" } : new[] { "_FallSpray", "_FallMist", "_FallPath", "_FallOrigin" });
							}
							foreach (string name in vectors)
							{
								block.SetVector(name, copy.GetVector(name));
							}
							string[] floats = surface ? new[] { "_RiverFallCount", "_InlandLookOn" } : curtain ? new[] { "_FallLookOn" } : new[] { "_FallLookOn", "_FallMistNoiseCells" };
							foreach (string name in floats)
							{
								block.SetFloat(name, copy.GetFloat(name));
							}
							string[] textures = surface ? new[] { "_RiverFlowField" } : curtain ? new[] { "_FoamTexture", "_NormalMap" } : new[] { "_FallPathTex", "_FallMistNoise" };
							foreach (string name in textures)
							{
								if (copy.GetTexture(name) is Texture texture && texture != null) block.SetTexture(name, texture);
							}
							part.sharedMaterial = source;
							part.SetPropertyBlock(block);
							put.Add((part, copy));
						}
					}
					report.Add($"waterblocks: {put.Count} inland surfaces back on blocks");
					return () => put.ForEach(p => { p.Renderer.SetPropertyBlock(null); p.Renderer.sharedMaterial = p.Copy; });
				}
				case "walker":
				case "walkghost":
				case "walkerstill":
				{
					// The bed's walker (V): "walker" walks it with the camera following behind; "walkghost" puts the camera where
					// that follow puts it and takes the walker away again (the same view without it); "walkerstill" stands the
					// walker 6 m ahead of the camera, which stays where the view put it (the walker alone, same view as the base).
					WorldSimCamera controls = camera.GetComponent<WorldSimCamera>();
					if (controls == null)
					{
						report.Add($"{variant}: the camera has no WorldSimCamera");
						return null;
					}
					Vector3 eyeWas = camera.transform.position;
					Quaternion lookWas = camera.transform.rotation;
					if (variant == "walkerstill")
					{
						WorldSimWalker still = WorldSimWalker.Create(controls);
						still.PlaceAt(eyeWas + Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 6f + Vector3.down * 2f);
						return () => UnityEngine.Object.Destroy(still.gameObject);
					}
					controls.Face(camera.transform.forward);
					controls.SetWalking(true);
					if (variant == "walkghost")
					{
						controls.SetWalking(false);
					}
					return () =>
					{
						controls.SetWalking(false);
						camera.transform.SetPositionAndRotation(eyeWas, lookWas);
					};
				}
				case "sitenoshadows":
				{
					var lights = Resources.FindObjectsOfTypeAll<Light>().Where(l => l.gameObject.scene.IsValid() && l.name.StartsWith("Site Light ", StringComparison.Ordinal)).ToArray();
					var shadows = lights.Select(l => l.shadows).ToArray();
					Action stop = BeforeEachCamera(() => { foreach (Light light in lights) if (light != null) light.shadows = LightShadows.None; });
					return () => { stop(); for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].shadows = shadows[i]; };
				}
				case "torchnoshadows":
				{
					Light torch = Resources.FindObjectsOfTypeAll<Light>().FirstOrDefault(l => l.gameObject.scene.IsValid() && l.name == "World Sim Torch");
					if (torch == null) return null;
					LightShadows was = torch.shadows;
					torch.shadows = LightShadows.None;
					return () => { if (torch != null) torch.shadows = was; };
				}
				case "torch":
				{
					// After a walker variant ("walker+torch"): the walker's torch (F) lit, the same call the key makes.
					WorldSimCamera holder = camera.GetComponent<WorldSimCamera>();
					System.Reflection.MethodInfo toggle = typeof(WorldSimCamera).GetMethod("ToggleTorch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
					if (holder == null || toggle == null)
					{
						report.Add("torch: no WorldSimCamera or ToggleTorch");
						return null;
					}
					toggle.Invoke(holder, null);
					return () => toggle.Invoke(holder, null);
				}
				case "nobody":
				case "nofocus":
				case "noglass":
				{
					// After a walker variant ("walker+nobody"): its figure hidden, its prop-collider focus dropped, or the
					// boundary glass off, to find which part of it costs what.
					WorldSimWalker walking = UnityEngine.Object.FindAnyObjectByType<WorldSimWalker>();
					if (variant == "noglass")
					{
						ClientBoundaryWarning.Enabled = false;
						return () => ClientBoundaryWarning.Enabled = true;
					}
					if (walking == null)
					{
						report.Add($"{variant}: no walker");
						return null;
					}
					if (variant == "nofocus")
					{
						PropColliderStreamer.RemoveFocus(walking.transform);
						return null;
					}
					Transform figure = walking.transform.Find("Body");
					figure?.gameObject.SetActive(false);
					return () =>
					{
						if (figure != null)
						{
							figure.gameObject.SetActive(true);
						}
					};
				}
				default:
					return null;
			}
		}

		/// <summary>
		/// Takes a system's handlers off the render pipeline's frame and camera events (RenderPipelineManager's
		/// begin/end callbacks), by the name of the type that declares them (closures nested in it included): its whole
		/// per-camera work, compute dispatches without markers and the draws it submits, is then missing from the frame.
		/// Returns what puts them back.
		/// </summary>
		private static Action Unhook(string system)
		{
			var removed = new List<(FieldInfo field, Delegate handler)>();
			foreach (FieldInfo field in typeof(RenderPipelineManager).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
			{
				if (!typeof(Delegate).IsAssignableFrom(field.FieldType) || !(field.GetValue(null) is Delegate current))
				{
					continue;
				}
				foreach (Delegate handler in current.GetInvocationList())
				{
					Type declaring = handler.Method.DeclaringType;
					string name = declaring != null ? declaring.FullName ?? declaring.Name : "";
					if (name.Contains(system))
					{
						field.SetValue(null, Delegate.Remove((Delegate)field.GetValue(null), handler));
						removed.Add((field, handler));
					}
				}
			}
			if (removed.Count == 0)
			{
				report.Add($"  (no render-pipeline handler declared by a type named like '{system}')");
			}
			return () =>
			{
				foreach ((FieldInfo field, Delegate handler) in removed)
				{
					field.SetValue(null, Delegate.Combine((Delegate)field.GetValue(null), handler));
				}
			};
		}

		private static readonly List<(FieldInfo field, Delegate original)> wrappedHooks = new List<(FieldInfo, Delegate)>();

		/// <summary>
		/// For the profiled frames: every camera and context handler on the render pipeline's events wrapped in a
		/// profiler marker named for the system that declared it ("Hook.GrassBladeSystem.beginCameraRendering"), so the
		/// CPU table can tell them apart (Unity marks only their sum). The originals go back before any variant runs.
		/// </summary>
		private static void WrapHooks()
		{
			wrappedHooks.Clear();
			foreach (FieldInfo field in typeof(RenderPipelineManager).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
			{
				if (!(field.GetValue(null) is Delegate current))
				{
					continue;
				}
				Delegate wrapped = null;
				foreach (Delegate handler in current.GetInvocationList())
				{
					Type t = handler.Method.DeclaringType;
					while (t != null && t.IsNested && t.Name.StartsWith("<"))
					{
						t = t.DeclaringType;
					}
					var marker = new Unity.Profiling.ProfilerMarker($"Hook.{t?.Name}.{field.Name}");
					Delegate one = handler;
					if (handler is Action<ScriptableRenderContext, Camera> perCamera)
					{
						one = (Action<ScriptableRenderContext, Camera>)((c, cam) => { marker.Begin(); try { perCamera(c, cam); } finally { marker.End(); } });
					}
					else if (handler is Action<ScriptableRenderContext, List<Camera>> perContext)
					{
						one = (Action<ScriptableRenderContext, List<Camera>>)((c, cams) => { marker.Begin(); try { perContext(c, cams); } finally { marker.End(); } });
					}
					wrapped = Delegate.Combine(wrapped, one);
				}
				wrappedHooks.Add((field, current));
				field.SetValue(null, wrapped);
			}
		}

		private static void UnwrapHooks()
		{
			foreach ((FieldInfo field, Delegate original) in wrappedHooks)
			{
				field.SetValue(null, original);
			}
			wrappedHooks.Clear();
		}

		/// <summary>The declaring types of every render-pipeline event handler now subscribed, for the report.</summary>
		private static string Hooks()
		{
			var names = new SortedSet<string>();
			foreach (FieldInfo field in typeof(RenderPipelineManager).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
			{
				if (typeof(Delegate).IsAssignableFrom(field.FieldType) && field.GetValue(null) is Delegate current)
				{
					foreach (Delegate handler in current.GetInvocationList())
					{
						Type t = handler.Method.DeclaringType;
						while (t != null && t.IsNested && t.Name.StartsWith("<"))
						{
							t = t.DeclaringType;
						}
						names.Add($"{field.Name}:{t?.Name}");
					}
				}
			}
			return string.Join(", ", names);
		}

		/// <summary>
		/// One of the clouds' own settings changed on the live render profile, in memory (put back afterwards, never
		/// saved): res=× (march resolution), steps=× (march steps), light=n (light-march steps), lightmarch=0,
		/// maxdist=metres, stepscale=×, detail=0…1 (the tier's), growth=0 (no distance step growth), exit=0.001…0.5,
		/// clip=γ (history clip), historyclip=0, blur=pixels, maxod=τ (max step optical depth), lightphase=0 stratified / 1 fixed.
		/// legacy=1 (the march as before the cuts: pixel cone, probe field reuse, far-depth skip all off),
		/// oldcadence=1 (imposter rows, light volume bands and cloud-shadow redraws per frame, as before).
		/// The far imposter: imposter=0/1, imposterstart=metres, impostersize=texels, imposterrefresh=frames, impostersecs=seconds,
		/// imposterkeep=0.05…1, imposterblend=metres (soft hand-over), imposterstep=× (its march's steps), impostermove=metres
		/// (camera travel a sweep before it is hurried), imposterhurry=× (most it is hurried), impostersplita / impostersplitb=×
		/// (its layers' starts), imposterharmonic=0/1 (layer depths at harmonic means), imposteroffview=n (sweeps between marches
		/// off the view).
		/// </summary>
		private static Action Cloud(string setting)
		{
			SkySystem sky = UnityEngine.Object.FindAnyObjectByType<SkySystem>();
			WeatherRenderProfile profile = sky != null ? sky.Profile : null;
			if (profile == null)
			{
				report.Add($"  (no sky profile for cloud:{setting})");
				return null;
			}
			string[] kv = setting.Split('=');
			float value = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
			WeatherTierSettings tier = profile.TierFor(QualitySettings.GetQualityLevel());
			VolumetricCloudSettings clouds = profile.Clouds;
			VolumetricCloudDiagnostics d = clouds.Diagnostics;
			switch (kv[0])
			{
				case "res": { float was = tier.CloudResolution; tier.CloudResolution = Mathf.Clamp(was * value, 0.05f, 1f); return () => tier.CloudResolution = was; }
				case "steps": { int was = tier.CloudSteps; tier.CloudSteps = Mathf.Max(4, Mathf.RoundToInt(was * value)); return () => tier.CloudSteps = was; }
				case "detail": { float was = tier.CloudDetail; tier.CloudDetail = value; return () => tier.CloudDetail = was; }
				case "imposterstart": { float was = clouds.FarImposterStartMetres; clouds.FarImposterStartMetres = value; return () => clouds.FarImposterStartMetres = was; }
				case "nearevery": { int was = clouds.NearMarchEvery; clouds.NearMarchEvery = (int)value; return () => clouds.NearMarchEvery = was; }
				case "imposter": { bool was = FishCloudsFeature.FarImposterEnabled; FishCloudsFeature.FarImposterEnabled = value > 0.5f; return () => FishCloudsFeature.FarImposterEnabled = was; }
				case "imposterrefresh": { int was = clouds.FarImposterRefreshFrames; clouds.FarImposterRefreshFrames = (int)value; return () => clouds.FarImposterRefreshFrames = was; }
				case "impostersize": { int was = clouds.FarImposterSize; clouds.FarImposterSize = (int)value; return () => clouds.FarImposterSize = was; }
				case "impostersecs": { float was = clouds.FarImposterRefreshSeconds; clouds.FarImposterRefreshSeconds = value; return () => clouds.FarImposterRefreshSeconds = was; }
				case "imposterkeep": { float was = clouds.FarImposterKeep; clouds.FarImposterKeep = value; return () => clouds.FarImposterKeep = was; }
				case "imposterblend": { float was = clouds.FarImposterBlendMetres; clouds.FarImposterBlendMetres = value; return () => clouds.FarImposterBlendMetres = was; }
				case "imposterstep": { float was = clouds.FarImposterStepScale; clouds.FarImposterStepScale = value; return () => clouds.FarImposterStepScale = was; }
				case "impostermove": { float was = clouds.FarImposterMoveMetres; clouds.FarImposterMoveMetres = value; return () => clouds.FarImposterMoveMetres = was; }
				case "imposterhurry": { float was = FishCloudsFeature.ImposterMaxHurry; FishCloudsFeature.ImposterMaxHurry = value; return () => FishCloudsFeature.ImposterMaxHurry = was; }
				case "impostersplita": { float was = FishCloudsFeature.ImposterSplitA; FishCloudsFeature.ImposterSplitA = value; return () => FishCloudsFeature.ImposterSplitA = was; }
				case "impostersplitb": { float was = FishCloudsFeature.ImposterSplitB; FishCloudsFeature.ImposterSplitB = value; return () => FishCloudsFeature.ImposterSplitB = was; }
				case "imposterharmonic": { bool was = FishCloudsFeature.ImposterHarmonicDepths; FishCloudsFeature.ImposterHarmonicDepths = value > 0.5f; return () => FishCloudsFeature.ImposterHarmonicDepths = was; }
				case "imposteroffview": { int was = FishCloudsFeature.ImposterOffViewEvery; FishCloudsFeature.ImposterOffViewEvery = Mathf.Max(1, (int)value); return () => FishCloudsFeature.ImposterOffViewEvery = was; }
				case "fullmarch": { float was = clouds.FullMarchMetres; clouds.FullMarchMetres = value; return () => clouds.FullMarchMetres = was; }
				case "nearstep": { float was = d.NearStepScale; d.NearStepScale = value; return () => d.NearStepScale = was; }
				case "rayjitter": { bool was = d.RayJitter; d.RayJitter = value > 0.5f; return () => d.RayJitter = was; }
				case "temporal": { CloudTemporalOverride was = d.Temporal; d.Temporal = value > 0.5f ? CloudTemporalOverride.On : CloudTemporalOverride.Off; return () => d.Temporal = was; }
				case "economy": { bool was = d.DenseCloudEconomy; d.DenseCloudEconomy = value > 0.5f; return () => d.DenseCloudEconomy = was; }
				case "edgelight": { bool was = d.LitCloudEdges; d.LitCloudEdges = value > 0.5f; return () => d.LitCloudEdges = was; }
				case "distgrid": { bool was = d.DistanceGrid; d.DistanceGrid = value > 0.5f; return () => d.DistanceGrid = was; }
				case "fogleap": { bool was = d.FogLeaps; d.FogLeaps = value > 0.5f; return () => d.FogLeaps = was; }
				case "clip": { float was = d.ClipGamma; d.ClipGamma = value; return () => d.ClipGamma = was; }
				case "historyclip": { bool was = d.HistoryClip; d.HistoryClip = value > 0.5f; return () => d.HistoryClip = was; }
				case "blur": { float was = d.BlurPixels; d.BlurPixels = value; return () => d.BlurPixels = was; }
				case "maxod": { float was = d.MaxStepOpticalDepth; d.MaxStepOpticalDepth = value; return () => d.MaxStepOpticalDepth = was; }
				case "lightphase": { CloudLightMarchPhase was = d.LightMarchPhase; d.LightMarchPhase = (CloudLightMarchPhase)(int)value; return () => d.LightMarchPhase = was; }
				case "light": { int was = clouds.LightSteps; clouds.LightSteps = Mathf.Max(1, (int)value); return () => clouds.LightSteps = was; }
				case "maxdist": { float was = clouds.MaxDistance; clouds.MaxDistance = value; return () => clouds.MaxDistance = was; }
				case "lightmarch": { bool was = d.LightMarch; d.LightMarch = value > 0.5f; return () => d.LightMarch = was; }
				case "maxmarch": { float was = d.MaxMarchDistance; d.MaxMarchDistance = value; return () => d.MaxMarchDistance = was; }
				case "stepscale": { float was = d.StepScale; d.StepScale = value; return () => d.StepScale = was; }
				case "growth": { bool was = d.DistanceStepGrowth; d.DistanceStepGrowth = value > 0.5f; return () => d.DistanceStepGrowth = was; }
				case "exit": { float was = d.EarlyExit; d.EarlyExit = value; return () => d.EarlyExit = was; }
				case "legacy": { Shader.SetGlobalFloat("_FishCloudLegacy", value); return () => Shader.SetGlobalFloat("_FishCloudLegacy", 0f); }
				case "oldcadence":
				{
					float imposter = clouds.FarImposterRefreshSeconds, build = CloudLightVolume.BuildSeconds, drift = CloudShadowPresenter.DriftRedrawSeconds;
					clouds.FarImposterRefreshSeconds = 0f;
					CloudLightVolume.BuildSeconds = 0f;
					CloudShadowPresenter.DriftRedrawSeconds = 0f;
					return () => { clouds.FarImposterRefreshSeconds = imposter; CloudLightVolume.BuildSeconds = build; CloudShadowPresenter.DriftRedrawSeconds = drift; };
				}
				case "fieldskip": { Shader.SetGlobalFloat("_FishCloudFieldSkip", value); return () => Shader.SetGlobalFloat("_FishCloudFieldSkip", 0f); }
				case "instep": { float was = d.InCloudStepShare; d.InCloudStepShare = value; return () => d.InCloudStepShare = was; }
				case "wetinstep": { float was = d.WetInCloudStepShare; d.WetInCloudStepShare = value; return () => d.WetInCloudStepShare = was; }
				case "farside": { bool was = d.FarSideFollowsLight; d.FarSideFollowsLight = value > 0.5f; return () => d.FarSideFollowsLight = was; }
				case "multiple": { float was = d.MultipleScattering; d.MultipleScattering = value; return () => d.MultipleScattering = was; }
				case "skylight": { float was = d.SkyAmbient; d.SkyAmbient = value; return () => d.SkyAmbient = was; }
				case "groundlight": { float was = d.GroundBounce; d.GroundBounce = value; return () => d.GroundBounce = was; }
				case "spike": { bool was = d.DropletSpike; d.DropletSpike = value > 0.5f; return () => d.DropletSpike = was; }
				case "evenreach": { bool was = d.EvenLightReach; d.EvenLightReach = value > 0.5f; return () => d.EvenLightReach = was; }
				case "pixelphase": { bool was = d.PerPixelLightPhase; d.PerPixelLightPhase = value > 0.5f; return () => d.PerPixelLightPhase = was; }
				case "front": { float was = d.FrontStepShare; d.FrontStepShare = value; return () => d.FrontStepShare = was; }
				case "fieldreuse": { Shader.SetGlobalFloat("_FishCloudFieldReuse", value); return () => Shader.SetGlobalFloat("_FishCloudFieldReuse", 0f); }
				case "tail": { int was = clouds.FarTailSteps; clouds.FarTailSteps = (int)value; return () => clouds.FarTailSteps = was; }
				case "splita": { float was = FishCloudsFeature.FarSplitA; FishCloudsFeature.FarSplitA = value; return () => FishCloudsFeature.FarSplitA = was; }
				case "splitb": { float was = FishCloudsFeature.FarSplitB; FishCloudsFeature.FarSplitB = value; return () => FishCloudsFeature.FarSplitB = was; }
				case "farslice": { int was = FishCloudsFeature.FarSliceOverride; FishCloudsFeature.FarSliceOverride = (int)value; return () => FishCloudsFeature.FarSliceOverride = was; }
				case "farband": { float was = clouds.FarBandMetres; clouds.FarBandMetres = value; return () => clouds.FarBandMetres = was; }
				case "tiles": { bool was = CloudFieldTiles.Enabled; CloudFieldTiles.Enabled = value > 0.5f; return () => CloudFieldTiles.Enabled = was; }
				case "lightvol": { bool was = CloudLightVolume.Enabled; CloudLightVolume.Enabled = value > 0.5f; return () => CloudLightVolume.Enabled = was; }
				case "depthvol": { bool was = d.LightDepthVolume; d.LightDepthVolume = value > 0.5f; return () => d.LightDepthVolume = was; }
				case "debug": { CloudDebugView was = d.DebugView; d.DebugView = (CloudDebugView)(int)value; return () => d.DebugView = was; }
				default:
					report.Add($"  (unknown cloud setting {kv[0]})");
					return null;
			}
		}

		/// <summary>
		/// Where the GPU-driven draws come from, as Unity counts them: each command is a draw in its pass, a shadow caster's in
		/// every cascade. Props and terrain details by view (lit, depth prime, shadow) and the props by art family.
		/// </summary>
		/// <summary>
		/// The generated surface families' textures loaded now: the look arrays (LookArray_*, ProceduralArtLookArrays) and any single
		/// maps of those families still loaded (Structure_*, RockSurface_*, IceSurface_*), each with its runtime memory. Read once per
		/// report.
		/// </summary>
		private static string SurfaceTexturesLoaded()
		{
			int arrays = 0, singles = 0;
			long arrayBytes = 0, singleBytes = 0;
			foreach (Texture t in Resources.FindObjectsOfTypeAll<Texture>())
			{
				if (t == null || string.IsNullOrEmpty(t.name))
				{
					continue;
				}
				if (t is Texture2DArray && t.name.StartsWith("LookArray_", StringComparison.Ordinal))
				{
					arrays++;
					arrayBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
				}
				else if (t is Texture2D && (t.name.StartsWith("Structure_", StringComparison.Ordinal) || t.name.StartsWith("RockSurface_", StringComparison.Ordinal)
					|| t.name.StartsWith("IceSurface_", StringComparison.Ordinal)))
				{
					singles++;
					singleBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
				}
			}
			return $"surface textures loaded: {arrays} look arrays {arrayBytes / (1024.0 * 1024.0):0.0} MB, {singles} single maps {singleBytes / (1024.0 * 1024.0):0.0} MB";
		}

		private static string PointShadowCandidates()
		{
			Light point = Resources.FindObjectsOfTypeAll<Light>()
				.Where(l => l.gameObject.scene.IsValid() && l.isActiveAndEnabled && l.type == LightType.Point && l.shadows != LightShadows.None)
				.OrderBy(l => Vector3.SqrMagnitude(l.transform.position - camera.transform.position)).FirstOrDefault();
			if (point == null) return "point shadow candidates: no shadowed point light";
			var families = new Dictionary<string, int>();
			int renderers = 0, slots = 0, faceDraws = 0;
			Vector3[] directions = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
			var planes = new Plane[6][];
			for (int i = 0; i < 6; i++)
			{
				Quaternion rotation = Quaternion.LookRotation(directions[i], Mathf.Abs(directions[i].y) > .9f ? Vector3.forward : Vector3.up);
				var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(point.transform.position, rotation, Vector3.one).inverse;
				planes[i] = GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(92, 1, .05f, point.range) * view);
			}
			foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
			{
				if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.shadowCastingMode == ShadowCastingMode.Off ||
					(point.cullingMask & (1 << renderer.gameObject.layer)) == 0 || renderer.bounds.SqrDistance(point.transform.position) > point.range * point.range) continue;
				int n = renderer.sharedMaterials.Count(m => m != null && m.FindPass("ShadowCaster") >= 0);
				if (n == 0) continue;
				renderers++; slots += n;
				int faces = planes.Count(p => GeometryUtility.TestPlanesAABB(p, renderer.bounds));
				faceDraws += faces * n;
				string key = renderer.name + " / " + renderer.sharedMaterial?.shader?.name;
				families.TryGetValue(key, out int count); families[key] = count + faces * n;
			}
			return $"point shadow candidates '{point.name}' range {point.range}: {renderers} ordinary renderers, {slots} slots, ~{faceDraws} face draws (conservative bounds): " +
				string.Join("; ", families.OrderByDescending(p => p.Value).Take(12).Select(p => p.Key + "=" + p.Value));
		}

		/// <summary>
		/// TerrainGpuRenderer.RunGather against the chunk gather, at this view in this frame: renders with it off, then on, and
		/// compares every command's instance count. Exact means every command that drew anything off is still submitted on,
		/// with the same count. A main-view instance whose sphere met the view while its grown box did not would show as a
		/// count change in the main view (drawing no pixel either way); any loss is listed.
		/// </summary>
		/// <summary>
		/// Every shape counted as built for two frames (RockContactField.ListEveryShape: the gather then lists every rock
		/// reaching the grid, whether its field is drawn or not), the grid gathered at this camera and read back: every
		/// shape it lists must be one the demand wants, or drawing only the wanted fields changes the image.
		/// </summary>
		/// <summary>
		/// The grass kernel's early exits off, on, off (GrassBladeRenderer.EarlyExits), the world held still, each a few
		/// frames rendered and then every slot's blades fingerprinted: on must equal off, and off must equal itself (the
		/// occlusion reads the last frame's depth, so the frames are rendered until it settles).
		/// </summary>
		private static string GrassEarlyCheck()
		{
			if (camera == null)
			{
				return "no camera";
			}
			WorldSimController world = UnityEngine.Object.FindAnyObjectByType<WorldSimController>();
			bool paused = world != null && world.Paused;
			if (world != null)
			{
				world.Paused = true;
			}
			bool was = GrassBladeRenderer.EarlyExits;
			string Take(bool on)
			{
				GrassBladeRenderer.EarlyExits = on;
				for (int i = 0; i < 4; i++)
				{
					camera.Render();
				}
				return GrassBladeSystem.Fingerprint();
			}
			string off = Take(false), on = Take(true), offAgain = Take(false);
			GrassBladeRenderer.EarlyExits = was;
			if (world != null)
			{
				world.Paused = paused;
			}
			string verdict = off != offAgain ? "UNSTABLE (off differs from off)" : on == off ? "IDENTICAL" : "DIFFERENT";
			return $"{verdict}; off: {off} on: {on} off again: {offAgain}";
		}

		private static string RockDemandCheck()
		{
			if (camera == null)
			{
				return "no camera";
			}
			RockContactField.ListEveryShape = true;
			try
			{
				camera.Render();
				camera.Render();
				return $"{RockContactField.CheckDemand()} (camera {camera.transform.position}, main {(Camera.main == camera ? "yes" : "NO")})";
			}
			finally
			{
				RockContactField.ListEveryShape = false;
			}
		}

		private static string RunGatherCheck() => SwitchCheck(() => TerrainGpuRenderer.RunGather, on => TerrainGpuRenderer.RunGather = on);

		/// <summary>
		/// A props switch that must draw the same instances (off, on, off; per command): RunGather, ExactRunLevels. Six renders,
		/// never a loop (editor-probe-oom).
		/// </summary>
		private static string SwitchCheck(Func<bool> get, Action<bool> set)
		{
			TerrainGpuRenderer props = CliffRockInstancing.Gpu;
			if (props == null || camera == null)
			{
				return "no props renderer";
			}
			bool was = get();
			(bool[] Wanted, int[] View, uint[] Instances)? Capture(bool on)
			{
				set(on);
				camera.Render();
				camera.Render();
				return props.CaptureCommands();
			}
			var off = Capture(false);
			var on = Capture(true);
			var offAgain = Capture(false);
			set(was);
			if (off == null || on == null || offAgain == null || off.Value.Instances.Length != on.Value.Instances.Length || off.Value.Instances.Length != offAgain.Value.Instances.Length)
			{
				return "capture failed or the layout changed";
			}
			var a = off.Value;
			var b = on.Value;
			int[] wantedOff = new int[2], wantedOn = new int[2], lostCommands = new int[2], changed = new int[2], drift = new int[2];
			long[] lostInstances = new long[2], instancesOff = new long[2], instancesOn = new long[2];
			var lost = new List<string>();
			for (int c = 0; c < a.Instances.Length; c++)
			{
				int v = a.View[c];
				// Frame-to-frame noise in the reference: off twice should agree.
				drift[v] += a.Instances[c] != offAgain.Value.Instances[c] ? 1 : 0;
				wantedOff[v] += a.Wanted[c] ? 1 : 0;
				wantedOn[v] += b.Wanted[c] ? 1 : 0;
				uint drawnOff = a.Wanted[c] ? a.Instances[c] : 0u;
				uint drawnOn = b.Wanted[c] ? b.Instances[c] : 0u;
				instancesOff[v] += drawnOff;
				instancesOn[v] += drawnOn;
				if (drawnOff > 0 && !b.Wanted[c])
				{
					lostCommands[v]++;
					lostInstances[v] += drawnOff;
					if (lost.Count < 8) lost.Add($"{(v == 0 ? "main" : "shadow")} #{c} {drawnOff}");
				}
				else if (drawnOff != drawnOn)
				{
					changed[v]++;
				}
			}
			return $"main wanted {wantedOff[0]} -> {wantedOn[0]}, instances {instancesOff[0]} -> {instancesOn[0]}, lost {lostCommands[0]} ({lostInstances[0]} inst), changed {changed[0]}, off-vs-off drift {drift[0]}; " +
				$"shadow wanted {wantedOff[1]} -> {wantedOn[1]}, instances {instancesOff[1]} -> {instancesOn[1]}, lost {lostCommands[1]} ({lostInstances[1]} inst), changed {changed[1]}, off-vs-off drift {drift[1]}" +
				(lost.Count > 0 ? "; lost: " + string.Join(", ", lost) : "");
		}

		private static string DrawSources()
		{
			int cascades = (GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.shadowCascadeCount ?? 1;
			var sb = new StringBuilder();
			void Renderer(string name, TerrainGpuRenderer g)
			{
				if (g == null)
				{
					return;
				}
				int total = g.LastMainCommands + g.LastPrimeCommands + g.LastShadowCommands * cascades;
				sb.Append($"{name} {total} (lit {g.LastMainCommands}, prime {g.LastPrimeCommands}, shadow {g.LastShadowCommands} × {cascades}); ");
			}
			Renderer("props", CliffRockInstancing.Gpu);
			DetailScatterRenderer scatter = DetailScatterSystem.Renderer;
			if (scatter != null)
			{
				int lit = DetailScatterSystem.LastDrawCount - scatter.LastShadowDraws;
				sb.Append($"scatter {lit + scatter.LastShadowDraws * cascades} (lit {lit}, shadow {scatter.LastShadowDraws} × {cascades}); ");
			}
			sb.Append($"grass {GrassBladeSystem.LastDrawCount}");
			TerrainGpuRenderer props = CliffRockInstancing.Gpu;
			if (props != null && props.LastFamilies.Count > 0)
			{
				sb.Append("; props by family (lit/prime/shadow):");
				foreach (KeyValuePair<string, Vector3Int> f in props.LastFamilies.OrderByDescending(f => f.Value.x + f.Value.y + f.Value.z * cascades))
				{
					sb.Append($" {f.Key} {f.Value.x}/{f.Value.y}/{f.Value.z}");
				}
			}
			return sb.ToString();
		}

		// ── Measuring ──────────────────────────────────────────────

		/// <summary>One natural frame's time per marker (the recorders hold the frame before).</summary>
		private static long drawCallsSum, batchesSum, setPassSum, shadowCastersSum;

		private static void Sample()
		{
			sampled++;
			// The editor's frame statistics, as the Game view's Stats panel shows them.
			drawCallsSum += UnityStats.drawCalls;
			batchesSum += UnityStats.instancedBatches;
			setPassSum += UnityStats.setPassCalls;
			shadowCastersSum += UnityStats.shadowCasters;
			foreach (KeyValuePair<string, Recorder> pair in recorders)
			{
				Recorder r = pair.Value;
				if (r.gpuSampleBlockCount > 0)
				{
					gpuSum[pair.Key] = (gpuSum.TryGetValue(pair.Key, out double g) ? g : 0.0) + r.gpuElapsedNanoseconds;
					string series = Environment.GetEnvironmentVariable("FISHMMO_PERF_SERIES");
					if (!string.IsNullOrEmpty(series) && Array.IndexOf(series.Split('|'), pair.Key) >= 0)
					{
						if (!gpuSeries.TryGetValue(pair.Key, out List<double> list))
						{
							gpuSeries[pair.Key] = list = new List<double>();
						}
						list.Add(r.gpuElapsedNanoseconds / 1e6);
					}
				}
				if (r.sampleBlockCount > 0)
				{
					cpuSum[pair.Key] = (cpuSum.TryGetValue(pair.Key, out double c) ? c : 0.0) + r.elapsedNanoseconds;
				}
			}
		}

		private static void Measure(Step step)
		{
			List<string> cpu = null;
			if (step.Breakdown && CpuProfile)
			{
				UnwrapHooks();
				cpu = CpuTable();
				ProfilerDriver.enabled = false;
				Profiler.enabled = false;
			}
			// Renders back to back, the GPU waited on before and after: the frame's whole cost, CPU or GPU, whichever is longer.
			var sync = new Texture2D(1, 1, TextureFormat.RGBA32, false);
			RenderTexture.active = target;
			sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
			GrassBladeRenderer.ResetTimes();
			var watch = System.Diagnostics.Stopwatch.StartNew();
			double submit = 0.0;
			for (int i = 0; i < TimedFrames; i++)
			{
				var one = System.Diagnostics.Stopwatch.StartNew();
				camera.Render();
				submit += one.Elapsed.TotalMilliseconds;
			}
			RenderTexture.active = target;
			sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
			watch.Stop();
			UnityEngine.Object.DestroyImmediate(sync);
			float ms = (float)(watch.Elapsed.TotalMilliseconds / TimedFrames);
			if ((step.Variant == "base" || step.Variant == "rebase") && step.View == steps[0].View)
			{
				baseMilliseconds = ms;
			}
			// The natural frames' own GPU time: every system's once-a-frame work counted once, as a player's frame has it
			// (the timed renders share one editor frame, so work a system does once per frame number is spread over all
			// sixty of them). It includes the editor's own drawing, the same in every variant: compare differences.
			int n = Mathf.Max(1, sampled);
			float natural = (float)((gpuSum.TryGetValue("FrameTime.GPU", out double g) ? g : 0.0) / n / 1e6);
			float cameraGpu = (float)((gpuSum.TryGetValue("UniversalRenderPipeline.RenderSingleCameraInternal: Main Camera", out double c) ? c : 0.0) / n / 1e6);
			if ((step.Variant == "base" || step.Variant == "rebase") && step.View == steps[0].View)
			{
				baseNatural = natural;
			}
			string delta = step.Variant == "base" || step.Variant == "rebase" ? "" : $" (saves {baseMilliseconds - ms:+0.00;-0.00} ms timed, {baseNatural - natural:+0.00;-0.00} ms natural)";
			report.Add($"{step.View} {step.Variant}: natural GPU frame {natural:0.00} ms (camera {cameraGpu:0.00}); timed {ms:0.00} ms ({1000f / ms:0} fps), CPU in Render() {submit / TimedFrames:0.00} ms{delta}");
			{
				// The cloud passes by themselves (natural frames), and what resolution the march really ran at: a variant
				// that moves the resolution must be seen to have moved it.
				int frames = Mathf.Max(1, sampled);
				string passes = string.Join(", ", gpuSum.Where(p => p.Key.StartsWith("Fish Clouds"))
					.OrderByDescending(p => p.Value)
					.Select(p => $"{p.Key.Substring("Fish Clouds".Length).Trim(' ', '(', ')')} {p.Value / frames / 1e6:0.00}"));
				SkySystem sky = SkySystem.Instance;
				float resolution = sky != null ? sky.CloudTier.Resolution : 0f;
				report.Add($"  clouds: {(passes.Length > 0 ? passes : "no passes")} ms; march {resolution:0.000} of the screen, {FishCloudsFeature.PixelsPerMarchedTexel:0.0} rebuilt px a texel");
			}
			{
				// The field's tiles: whether the march reads them, and what is in them (a tile of zeros was never drawn).
				Vector4 tilesOn = Shader.GetGlobalVector("_FishCloudFieldTiles");
				string Mean(string name)
				{
					var tile = Shader.GetGlobalTexture(name) as RenderTexture;
					if (tile == null)
					{
						return "none";
					}
					var read = new Texture2D(tile.width, tile.height, TextureFormat.RGBAFloat, false, true);
					RenderTexture before = RenderTexture.active;
					RenderTexture.active = tile;
					read.ReadPixels(new Rect(0, 0, tile.width, tile.height), 0, 0);
					RenderTexture.active = before;
					Color[] texels = read.GetPixels();
					UnityEngine.Object.DestroyImmediate(read);
					double total = 0.0;
					float most = 0f;
					foreach (Color texel in texels)
					{
						total += texel.r;
						most = Mathf.Max(most, texel.r);
					}
					return $"{tile.width}² mean {total / texels.Length:0.000} max {most:0.000}";
				}
				report.Add($"  cloud field tiles: {(tilesOn.x > 0.5f ? "on" : "off")}; tower {Mean("_FishCloudTowerTile")}; formation {Mean("_FishCloudMesoTile")}");
				// The light volume the cloud march's long light segments read: whether it is published, and what is in it.
				Vector4 on = Shader.GetGlobalVector("_FishCloudLightVolumeC");
				var volume = Shader.GetGlobalTexture("_FishCloudLightVolume") as RenderTexture;
				if (on.x > 0.5f && volume != null)
				{
					var read = new Texture2D(volume.width, volume.height, TextureFormat.RGBAFloat, false, true);
					RenderTexture was = RenderTexture.active;
					RenderTexture.active = volume;
					read.ReadPixels(new Rect(0, 0, volume.width, volume.height), 0, 0);
					RenderTexture.active = was;
					Color[] texels = read.GetPixels();
					UnityEngine.Object.DestroyImmediate(read);
					double sum = 0.0, depthSum = 0.0;
					float max = 0f, depthMax = 0f;
					int cloudy = 0;
					foreach (Color texel in texels)
					{
						sum += texel.r;
						max = Mathf.Max(max, texel.r);
						cloudy += texel.r > 1e-5f ? 1 : 0;
						depthSum += texel.g;
						depthMax = Mathf.Max(depthMax, texel.g);
					}
					Vector4 a = Shader.GetGlobalVector("_FishCloudLightVolumeA"), b = Shader.GetGlobalVector("_FishCloudLightVolumeB");
					string depths = on.y > 0.5f ? $"light depth over {CloudLightVolume.NearMetres:0}–{on.z:0} m mean {depthSum / texels.Length:0.000}, max {depthMax:0.00}" : "no light depths";
					report.Add($"  cloud light volume: on, texel {a.z:0} m, slice {b.y:0} m from {b.x:0} m; density mean {sum / texels.Length:0.000000}, max {max:0.0000}, {100.0 * cloudy / texels.Length:0.0}% cloudy; {depths}");
				}
				else
				{
					report.Add($"  cloud light volume: off (C.x {on.x:0}, texture {(volume != null ? "set" : "none")})");
				}
			}
			report.Add(DescribeFog());
			report.Add($"  props drawn: {CliffRockInstancing.DescribeDraws()}");
			report.Add($"  props wanted: {CliffRockInstancing.DescribeWanted()}");
			report.Add($"  shadow cache: {CachedMainLightShadows.Describe()}");
			{
				var urpAsset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
				report.Add($"  sun shadow splits: the batch group's culling saw {TerrainGpuRenderer.LastSunShadowSplits}; URP cascades {(urpAsset != null ? urpAsset.shadowCascadeCount : -1)}; QualitySettings.shadowCascades {QualitySettings.shadowCascades}");
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_RUN_GATHER_CHECK") == "1")
			{
				report.Add($"  run gather check: {RunGatherCheck()}");
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_SHADOW_TRACE") == "1" && CliffRockInstancing.Gpu != null && camera != null)
			{
				report.Add($"  shadow trace: {CliffRockInstancing.Gpu.DescribeShadowTrace(camera, "Structure", 80f)}");
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_ANGULAR_CHECK") == "1")
			{
				report.Add($"  angular margins check: {SwitchCheck(() => TerrainGpuRenderer.AngularMargins, on => TerrainGpuRenderer.AngularMargins = on)}");
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_EXACT_LEVELS_CHECK") == "1")
			{
				report.Add($"  exact levels check: {SwitchCheck(() => TerrainGpuRenderer.ExactRunLevels, on => TerrainGpuRenderer.ExactRunLevels = on)}");
			}
			report.Add($"  {RockContactField.Describe()}");
			report.Add($"  grass: {GrassBladeSystem.Describe()}");
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_GRASS_EARLY_CHECK") == "1")
			{
				report.Add($"  grass early-exit check: {GrassEarlyCheck()}");
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_PERF_ROCK_DEMAND_CHECK") == "1")
			{
				report.Add($"  rock demand check: {RockDemandCheck()}");
			}
			foreach (KeyValuePair<string, Func<string>> moduleReport in RenderReports.All)
			{
				report.Add($"  {moduleReport.Key}: {moduleReport.Value()}");
			}
			report.Add($"  shadow cascades: {ShadowCascadeCulling.LastReport}");
			report.Add($"  {TerrainHeightmapSystem.Report}");
			report.Add($"  frame stats (mean of {sampled} natural frames): draw calls {drawCallsSum / (double)Math.Max(1, sampled):0}, instanced batches {batchesSum / (double)Math.Max(1, sampled):0}, set-pass calls {setPassSum / (double)Math.Max(1, sampled):0}, shadow casters {shadowCastersSum / (double)Math.Max(1, sampled):0}");
			report.Add($"  props commands drawn: {CliffRockInstancing.LastCommandCount}");
			if (CliffRockInstancing.Gpu != null)
			{
				TerrainGpuRenderer props = CliffRockInstancing.Gpu;
				report.Add($"  props look families: {(TerrainGpuRenderer.LookArrays ? "on" : "off")}, {props.LookCount} looks in {props.LookFamilyCount} families, {props.LookTableBytes / 1024.0:0.0} KB of tables");
				report.Add($"  props BatchRendererGroup: {(props.BrgActive ? "on" : TerrainGpuRenderer.BrgSupported ? "off" : "off (unsupported here)")}, {props.BrgMeshCount} meshes, {props.BrgMaterialCount} materials registered, {props.BrgBytes / (1024.0 * 1024.0):0.0} MB of batch buffers; last camera {props.LastBrgCameraCommands} commands, last light {props.LastBrgLightCommands}/{props.LastBrgLightCommandsBeforeCull} commands, split draws {props.LastBrgLightFacesAfterCull}/{props.LastBrgLightFacesBeforeCull}; all {props.CameraLightCallbacks} light callbacks {props.CameraLightFacesAfterCull}/{props.CameraLightFacesBeforeCull} split draws");
			}
			report.Add("  " + SurfaceTexturesLoaded());
			report.Add("  draw sources: " + DrawSources());
			if (CliffRockInstancing.Gpu != null) report.Add($"  static shadow hierarchy: {CliffRockInstancing.Gpu.ShadowHierarchyBytes / 1048576.0:0.00} MiB retained node payload");
			report.Add("  " + PointShadowCandidates());
			report.Add($"  indoor factor {IndoorRooms.IndoorAt(camera.transform.position):0.000}; eye {camera.transform.position}");
			foreach (Light light in Resources.FindObjectsOfTypeAll<Light>().Where(l => l.gameObject.scene.IsValid() && l.isActiveAndEnabled && l.type != LightType.Directional).OrderBy(l => Vector3.SqrMagnitude(l.transform.position - camera.transform.position)))
				report.Add($"  local light {light.name}: {light.type}, shadows {light.shadows}, range {light.range:0.0}, intensity {light.intensity:0.00}, position {light.transform.position}, distance {Vector3.Distance(light.transform.position, camera.transform.position):0.0}");

			var tiles = Terrain.activeTerrains.Where(t => t.gameObject.scene == camera.gameObject.scene).ToArray();
			report.Add($"  terrain stored-map check: {tiles.Length} tiles, {tiles.Count(t => t.terrainData.alphamapTextureCount == 0)} without alphamaps, {tiles.Count(t => TerrainArrayBinder.IndexMapOf(t) != null)} with bound index textures");

			foreach (string name in new[] { "FishMMO/Water/Inland Water", "FishMMO/Water/Waterfall", "FishMMO/Water/Waterfall Spray" })
			{
				Shader shader = Shader.Find(name);
				if (shader == null) continue;
				var flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
				var codeMethod = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", flags);
				var reasonMethod = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", flags);
				int code = (int)codeMethod.Invoke(null, new object[] { shader, 0 });
				report.Add($"  water shader {name}: SRP code {code}, {reasonMethod.Invoke(null, new object[] { shader, 0, code })}");
			}

			report.Add($"  indirect draws a camera: props {CliffRockInstancing.LastDrawCount}, trees {TerrainTreeInstancing.LastDrawCount}, scatter {DetailScatterSystem.LastDrawCount}, grass {GrassBladeSystem.LastDrawCount}");
			if (GrassBladeRenderer.TimedCalls > 0)
			{
				float calls = GrassBladeRenderer.TimedCalls;
				report.Add($"  grass per render: atlas {GrassBladeRenderer.TimeAtlas / calls:0.000} ms, gather {GrassBladeRenderer.TimeGather / calls:0.000} ms, record {GrassBladeRenderer.TimeRecord / calls:0.000} ms, draws {GrassBladeRenderer.TimeDraws / calls:0.000} ms; {GrassBladeRenderer.TimedTiles} tiles, {GrassBladeRenderer.TimedItems} items ({calls / TimedFrames:0.0} calls a render; {(GrassBladeRenderer.GpuGather ? "GPU" : "CPU")} gather)");
			}

			{
				// What the variant looks like (after the timed renders, so a temporal history has settled).
				var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
				RenderTexture.active = target;
				image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
				string tag = new string((step.Variant).Select(ch => char.IsLetterOrDigit(ch) || ch == '.' || ch == '=' ? ch : '_').ToArray());
				// A long combination (every hook at once) overflows the file name limit and failed the run: cut it, kept apart by its hash.
				if (tag.Length > 96)
				{
					tag = tag.Substring(0, 80) + "_" + ((uint)step.Variant.GetHashCode()).ToString("x8");
				}
				File.WriteAllBytes(Path.Combine(output, $"perf-{step.View}-{tag}.png"), image.EncodeToPNG());
				if (Environment.GetEnvironmentVariable("FISHMMO_PERF_NEXT") == "1")
				{
					// One more frame, for how much the picture changes from frame to frame (temporal shimmer).
					camera.Render();
					RenderTexture.active = target;
					image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
					File.WriteAllBytes(Path.Combine(output, $"perf-{step.View}-{tag}-next.png"), image.EncodeToPNG());
				}
				UnityEngine.Object.DestroyImmediate(image);
			}
			if (step.Breakdown)
			{
				int frames = Mathf.Max(1, sampled);
				report.Add($"  GPU by marker (mean of {frames} natural frames; nested markers overlap their parents):");
				foreach (KeyValuePair<string, double> pair in gpuSum.OrderByDescending(p => p.Value).Take(45))
				{
					report.Add($"    {pair.Value / frames / 1e6:0.000} ms  {pair.Key}");
				}
				if (cpu != null) report.AddRange(cpu);
			}
			foreach (KeyValuePair<string, List<double>> pair in gpuSeries)
			{
				List<double> sorted = pair.Value.OrderBy(v => v).ToList();
				report.Add($"  GPU series {pair.Key}: min {sorted[0]:0.000} median {sorted[sorted.Count / 2]:0.000} max {sorted[sorted.Count - 1]:0.000} ms over {sorted.Count} frames: "
					+ string.Join(" ", pair.Value.Select(v => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))));
			}
			File.WriteAllLines(Path.Combine(output, "ScenePerf-report.txt"), report);
		}

		/// <summary>
		/// The recorded natural frames' CPU time, flattened: main-thread self time per marker per frame (and calls), the
		/// render thread's after it. Draws and dispatches are keyed by the marker that called them.
		/// </summary>
		private static List<string> CpuTable()
		{
			var lines = new List<string>();
			int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
			if (first < 0 || last < first)
			{
				lines.Add("  (no profiler frames)");
				return lines;
			}
			var mainSelf = new Dictionary<string, double>();
			var mainCalls = new Dictionary<string, double>();
			var renderSelf = new Dictionary<string, double>();
			var children = new List<int>();
			var stack = new Stack<(int id, string parent)>();
			int frames = 0;
			double frameMs = 0.0;
			for (int f = first + (last - first) / 4; f <= last; f++)
			{
				using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
				{
					if (view == null || !view.valid)
					{
						continue;
					}
					frames++;
					frameMs += view.frameTimeMs;
					Flatten(view, mainSelf, mainCalls, children, stack);
				}
				int renderThread = RenderThreadIndex(f);
				if (renderThread > 0)
				{
					using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, renderThread, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
					{
						if (view != null && view.valid)
						{
							Flatten(view, renderSelf, null, children, stack);
						}
					}
				}
			}
			if (frames == 0)
			{
				lines.Add("  (no valid profiler frames)");
				return lines;
			}
			lines.Add($"  CPU main thread, {frames} profiled frames of {frameMs / frames:0.0} ms (self ms a frame, calls a frame):");
			foreach (KeyValuePair<string, double> item in mainSelf.OrderByDescending(p => p.Value).Take(45))
			{
				double calls = mainCalls.TryGetValue(item.Key, out double c) ? c / frames : 0.0;
				lines.Add($"    {item.Value / frames,8:0.000}  {calls,7:0.#}  {item.Key}");
			}
			lines.Add("  CPU render thread:");
			foreach (KeyValuePair<string, double> item in renderSelf.OrderByDescending(p => p.Value).Take(15))
			{
				lines.Add($"    {item.Value / frames,8:0.000}  {item.Key}");
			}
			return lines;
		}

		/// <summary>Markers that say what was done but not for whom, keyed by the marker that called them.</summary>
		private static readonly HashSet<string> Generic = new HashSet<string>
		{
			"Graphics.DrawProcedural", "Graphics.Blit", "Render.Mesh", "DrawBuffersBatchMode", "RenderLoop.Draw",
			"Graphics.DrawMesh", "Graphics.DrawMeshInstanced", "Graphics.DrawProceduralIndirect", "ComputeShader.Dispatch",
			"GC.Alloc", "Graphics.RenderMeshIndirect", "Graphics.RenderMeshInstanced", "GraphicsBuffer.SetData", "Texture2D.Apply",
		};

		private static void Flatten(HierarchyFrameDataView view, Dictionary<string, double> self, Dictionary<string, double> calls, List<int> children, Stack<(int id, string parent)> stack)
		{
			stack.Clear();
			int root = view.GetRootItemID();
			stack.Push((root, "(root)"));
			while (stack.Count > 0)
			{
				(int id, string parent) = stack.Pop();
				string name = id == root ? "(root)" : view.GetItemName(id);
				if (id != root)
				{
					string key = Generic.Contains(name) ? $"{parent} > {name}" : name;
					self.TryGetValue(key, out double ms);
					self[key] = ms + view.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnSelfTime);
					if (calls != null)
					{
						calls.TryGetValue(key, out double n);
						calls[key] = n + view.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnCalls);
					}
				}
				view.GetItemChildren(id, children);
				for (int i = 0; i < children.Count; i++)
				{
					stack.Push((children[i], name));
				}
			}
		}

		private static int RenderThreadIndex(int frame)
		{
			for (int thread = 1; thread < 64; thread++)
			{
				using (RawFrameDataView raw = ProfilerDriver.GetRawFrameDataView(frame, thread))
				{
					if (raw == null || !raw.valid)
					{
						return -1;
					}
					if (raw.threadName == "Render Thread")
					{
						return thread;
					}
				}
			}
			return -1;
		}

		private static void Finish(int code)
		{
			EditorApplication.update -= Pump;
			SessionState.EraseString(StateKey);
			revert?.Invoke();
			revert = null;
			baseAaRevert?.Invoke();
			baseAaRevert = null;
			if (camera != null)
			{
				camera.targetTexture = null;
			}
			File.WriteAllLines(Path.Combine(output ?? ".", "ScenePerf-report.txt"), report.Append(code == 0 ? "DONE" : "FAILED").ToList());
			EditorAutomation.Finish(code);
		}
	}
}
