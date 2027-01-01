using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// The built-in weather presenter: shader globals, fog over the region's fog, wind, the
	/// precipitation field, sky occlusion and the audio loops.
	/// </summary>
	/// <remarks>
	/// Weather arrives ten times a second; this eases toward it every frame so nothing steps.
	/// The look and the budgets come from <see cref="WeatherRenderProfile"/>; with none loaded
	/// the presenter does nothing, and the game runs without weather visuals.
	/// </remarks>
	[AddComponentMenu("")]
	public sealed class WeatherPresentation : MonoBehaviour, IWeatherPresenter
	{
		/// <summary>Seconds for the shown weather to cover most of the way to a new frame.</summary>
		public const float SmoothingSeconds = 0.6f;

		private static WeatherPresentation instance;

		/// <summary>An explicit profile (the test scene); otherwise the loaded one.</summary>
		public WeatherRenderProfile Profile;

		/// <summary>The camera to present for; otherwise <see cref="Camera.main"/>.</summary>
		public Camera TargetCamera;

		private WeatherFrame target = WeatherFrame.Clear;
		private WeatherFrame shown = WeatherFrame.Clear;
		private WeatherContext context;
		private bool hasContext;
		private float time;
		// Made in Awake: these allocate a MaterialPropertyBlock, which Unity refuses inside a
		// MonoBehaviour's constructor (field initialisers run there). The exception is thrown out of
		// the constructor, so the field is left NULL and every later use of it throws instead —
		// which reads as an unrelated NullReferenceException in whatever touched it first.
		private PrecipitationField precipitation;
		private PrecipitationSplashField splashes;
		// What other modules draw with the weather (WeatherOverlays: the Ambient Life module's air motes), made from the
		// registered factories, by id, so one registered later is still made.
		private readonly List<IWeatherOverlay> overlays = new List<IWeatherOverlay>();
		private readonly List<string> overlayIds = new List<string>();
		private SkyOcclusionMap occlusion;
		private WeatherCoverMap coverMap;
		private WeatherAudioPresenter audioPresenter;
		private WaterfallPresenter waterfalls;
		private readonly SnowfallOnMovers snowOnMovers = new SnowfallOnMovers();
		private WindZone wind;

		public static WeatherPresentation Instance => instance;
		/// <summary>A diagnostic switch for the editor's probes: the falling rain, snow and hail not drawn, so a picture shows what is
		/// behind them. Never set by the game; always false in a build.</summary>
		public static bool EditorPrecipitationOff;
		/// <summary>The last context the weather arrived with.</summary>
		public WeatherContext Context => context;
		public bool HasContext => hasContext;
		/// <summary>0..1 lightning flash, set by the sky each frame.</summary>
		public float LightningFlash { get; set; }
		public WeatherFrame Shown => shown;
		public SkyOcclusionMap Occlusion => occlusion;

		/// <summary>0..1: how sheltered the camera is this frame (a roof, a cave, the sea over it), as the weather's sound uses it.</summary>
		public float Shelter { get; private set; }

		/// <summary>The rain's level about its mean at the camera this frame (<see cref="WeatherAudioPresenter.Shower"/>).</summary>
		public float Shower { get; private set; } = 1f;

		/// <summary>Whether the camera is sealed in a cave this frame (<see cref="UndergroundView.Sealed"/>): the weather outside is not heard.</summary>
		public bool Underground { get; private set; }

		/// <summary>Where snow lies and the ground is wet, around the camera.</summary>
		public WeatherCoverMap CoverMap => coverMap;
		public PrecipitationField Precipitation => precipitation;

		/// <summary>Creates the presenter (once) and registers it.</summary>
		public static WeatherPresentation Ensure()
		{
			if (instance != null)
			{
				return instance;
			}
			var go = new GameObject("Weather Presentation");
			DontDestroyOnLoad(go);
			WeatherPresentation presentation = go.AddComponent<WeatherPresentation>();
			// The volcanic plumes the ash falls from, and the fountains over an airless world's vents.
			go.AddComponent<VolcanicPlumePresenter>();
			// The steam off hot ground: fumaroles, hot springs and geysers (GeothermalVents).
			go.AddComponent<GeothermalSteamPresenter>();
			SkySystem.Ensure(go);
			return presentation;
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				Destroy(this);
				return;
			}
			instance = this;
			EnsureParts();
			WeatherClient.RegisterPresenter(this);
			WeatherClient.AudioCue += OnAudioCue;
			RenderPipelineManager.beginCameraRendering += OnBeginCamera;
		}

		/// <summary>
		/// Builds the parts that are not serialized. Also called from Update, because a domain
		/// reload (a script edited while playing) empties them without running Awake again.
		/// </summary>
		private void EnsureParts()
		{
			precipitation = precipitation ?? new PrecipitationField();
			splashes = splashes ?? new PrecipitationSplashField();
			IReadOnlyList<WeatherOverlays.Entry> registered = WeatherOverlays.Entries;
			for (int i = 0; i < registered.Count; i++)
			{
				if (!overlayIds.Contains(registered[i].Id))
				{
					IWeatherOverlay overlay = registered[i].Create();
					if (overlay != null)
					{
						overlays.Add(overlay);
					}
					overlayIds.Add(registered[i].Id);
				}
			}
			occlusion = occlusion ?? new SkyOcclusionMap();
			coverMap = coverMap ?? new WeatherCoverMap();
			audioPresenter = audioPresenter ?? new WeatherAudioPresenter(transform);
			waterfalls = waterfalls ?? new WaterfallPresenter(transform);
			if (wind == null)
			{
				Transform existing = transform.Find("Weather Wind");
				GameObject windObject = existing != null ? existing.gameObject : new GameObject("Weather Wind");
				windObject.transform.SetParent(transform, false);
				// Not ??: a missing component is Unity's "fake null", which ?? treats as a value.
				WindZone found = windObject.GetComponent<WindZone>();
				wind = found != null ? found : windObject.AddComponent<WindZone>();
				wind.mode = WindZoneMode.Directional;
				wind.windMain = 0f;
			}
		}

		private void OnDestroy()
		{
			if (instance != this)
			{
				return;
			}
			WeatherClient.UnregisterPresenter(this);
			WeatherClient.AudioCue -= OnAudioCue;
			RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
			precipitation?.Dispose();
			splashes?.Dispose();
			foreach (IWeatherOverlay overlay in overlays)
			{
				overlay.Dispose();
			}
			overlays.Clear();
			overlayIds.Clear();
			occlusion?.Dispose();
			coverMap?.Dispose();
			audioPresenter?.Dispose();
			waterfalls?.Dispose();
			FogComposer.SetWeather(0f, Color.gray, 0f, 1000f);
			WeatherShaderGlobals.Clear();
			instance = null;
		}

		public void Apply(in WeatherFrame frame, in WeatherContext ctx)
		{
			target = frame;
			context = ctx;
			hasContext = true;
			contextRealtime = Time.realtimeSinceStartupAsDouble;
			// The clock was set, or another scene took over: this weather is shown as it is, on this frame, rather than
			// eased into from the old one over the next second or two (and everything that reads Shown with it).
			if (WeatherClient.Snaps != snappedAt)
			{
				snappedAt = WeatherClient.Snaps;
				shown = frame;
				snapAudio = true;
				Flush();
			}
		}

		private uint snappedAt;
		private bool snapAudio;

		private double contextRealtime;
		private double presentedTickSeconds = double.NaN;
		private double lastTickTarget;
		private double lastTickRealtime = double.NaN;

		/// <summary>
		/// The server tick (fractional) the storm cells are drawn at this frame: the weather's own tick,
		/// carried on between its ten-a-second arrivals at real time and smoothed over the
		/// server tick estimate's corrections (<see cref="WorldMotion.Follow"/>). Cells read at the arrival's tick
		/// stepped ten times a second, a metre and a half at a time. Every player computes the same cell
		/// at the same tick, so this is shared to within the clocks' agreement.
		/// </summary>
		public double PresentTick { get; private set; }

		/// <summary>Moves <see cref="PresentTick"/> on to this frame.</summary>
		private void AdvancePresentTick()
		{
			double now = Time.realtimeSinceStartupAsDouble;
			double real = double.IsNaN(lastTickRealtime) ? 0.0 : Math.Max(0.0, now - lastTickRealtime);
			lastTickRealtime = now;
			if (!hasContext)
			{
				presentedTickSeconds = double.NaN;
				PresentTick = 0.0;
				return;
			}
			double delta = context.Timeline != null && context.Timeline.TickDelta > 0.0 ? context.Timeline.TickDelta : 1.0 / 30.0;
			// The arrival's tick, carried on at real time since it came (at the world's pace).
			double target = context.Tick * delta + (now - contextRealtime) * WorldMotion.Rate;
			presentedTickSeconds = WorldMotion.Follow(presentedTickSeconds, lastTickTarget, target, real);
			lastTickTarget = target;
			PresentTick = presentedTickSeconds / delta;
		}

		public void Reset()
		{
			target = WeatherFrame.Clear;
			shown = WeatherFrame.Clear;
			hasContext = false;
			presentedTickSeconds = double.NaN;
			occlusion?.Invalidate();
			coverMap?.Clear();
			audioPresenter?.Silence();
			FogComposer.SetWeather(0f, Color.gray, 0f, 1000f);
			FogComposer.Reset();
			WeatherShaderGlobals.Clear();
		}

		private void OnAudioCue(WeatherAudioCue cue, float volume)
		{
			audioPresenter?.Play(cue, volume);
		}

		private WeatherRenderProfile ResolveProfile()
		{
			if (Profile == null)
			{
				Profile = WeatherRenderProfile.Active;
			}
			return Profile;
		}

		private void Update()
		{
			Step(Time.deltaTime);
		}

		/// <summary>
		/// Pushes the weather into the globals and the presenters now, instead of on the next frame.
		/// Apply only records what to show; a caller that changes the weather and renders in the same
		/// frame — a probe, or an editor preview — would otherwise render the state before the change.
		/// </summary>
		public void Flush()
		{
			Step(0f);
		}

		// What Step's time goes on, for the profiler (0.8 ms a frame in the editor, with nothing inside it).
		private static readonly Unity.Profiling.ProfilerMarker OcclusionMarker = new Unity.Profiling.ProfilerMarker("Weather.Occlusion");
		private static readonly Unity.Profiling.ProfilerMarker CoverMarker = new Unity.Profiling.ProfilerMarker("Weather.CoverMap");
		private static readonly Unity.Profiling.ProfilerMarker GlobalsMarker = new Unity.Profiling.ProfilerMarker("Weather.Globals");
		private static readonly Unity.Profiling.ProfilerMarker AudioMarker = new Unity.Profiling.ProfilerMarker("Weather.Audio");
		private static readonly Unity.Profiling.ProfilerMarker PrecipitationMarker = new Unity.Profiling.ProfilerMarker("Weather.Precipitation");

		private void Step(float deltaTime)
		{
			EnsureParts();
			// The falls' wet rock and their roar are not weather: they go on whether or not there is a
			// profile to show the weather with, so they are presented ahead of the test for one.
			waterfalls.Update(TargetCamera != null ? TargetCamera : Camera.main, deltaTime);
			WeatherRenderProfile profile = ResolveProfile();
			if (profile == null)
			{
				return;
			}
			float dt = deltaTime;
			// What is falling, the wind in the grass and the trees, the fog banks: all on the world's
			// shared motion clock, so every player sees the same gust at the same moment, and it stops
			// when the world's time does. It was a private float summed from zero — each client's own
			// uptime, and frozen once that float could no longer hold a frame (~36 h at 144 fps).
			// Wrapped in double before a shader's float sees it. The weather itself still eases to its
			// target on the wall clock — held still, a new preset should still appear, just not move — except when
			// the clock is set to another moment, which lands at once (Apply, WeatherClient.Snaps).
			time = WorldMotion.Wrapped(WorldMotion.ShaderWrapSeconds);
			AdvancePresentTick();
			shown = dt > 0f ? WeatherFrame.Lerp(shown, target, 1f - Mathf.Exp(-dt / SmoothingSeconds)) : shown;

			Camera camera = TargetCamera != null ? TargetCamera : Camera.main;
			// The player's Weather Effects level (ClientVisualSettings): a preset's precipitation, splash, mote and shelter budget.
			WeatherTierSettings tier = profile.TierFor(ClientVisualSettings.WeatherTierLevel);

			SkyOcclusionMap.BindWater();
			if (camera != null)
			{
				Scene scene = hasContext && context.Scene.IsValid() ? context.Scene : camera.gameObject.scene;
				PhysicsScene physics = scene.IsValid() ? scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
				OcclusionMarker.Begin();
				occlusion.Update(camera.transform.position, physics, tier, profile.OcclusionLayers);
				OcclusionMarker.End();
			}
			float shelter = hasContext ? context.Shelter : 0f;
			/* Under water is under cover, and all at once: the rain overhead is muffled the moment the
			 * sea closes over the camera. Asked of the moving surface, not the still level, so it
			 * changes on the same frame the underwater view does. */
			if (camera != null && (occlusion.IsCovered(camera.transform.position) || SurfaceWater.IsUnder(camera.transform.position)))
			{
				shelter = Mathf.Max(shelter, 1f);
			}
			Shelter = shelter;
			Underground = camera != null && UndergroundView.Sealed(camera);

			// Where the cover lies, as opposed to how much of it the scene holds: the ground of this moment at each
			// place round the camera, worked out from the world time as every other player's is (GroundCover).
			if (camera != null && hasContext)
			{
				CoverMarker.Begin();
				WeatherTimeline ground = context.Timeline;
				double groundSeconds = ground != null ? ground.WorldSecondsAt(context.Tick) : 0.0;
				coverMap.Update(ground, context.Settings, context.Scene, camera.transform.position, groundSeconds, dt);
				CoverMarker.End();
			}

			snowOnMovers.Update(dt, hasContext, context, occlusion);

			GlobalsMarker.Begin();
			WeatherShaderGlobals.Apply(shown, hasContext ? context.Cover : default, hasContext ? context.Temperature : 0f, shelter, time, LightningFlash,
				hasContext ? context.Substance : null);
			WeatherShaderGlobals.ApplyTier(tier.TerrainSnowDisplacement);
			WeatherFogPresenter.Apply(shown, profile);
			ApplyWind(shown);
			GlobalsMarker.End();
			currentTier = tier;
			AudioMarker.Begin();
			Vector3 ear = camera != null ? camera.transform.position : Vector3.zero;
			Shower = WeatherAudioPresenter.Shower(new Vector2(ear.x, ear.z), WeatherShaderGlobals.SceneWindWay, WeatherShaderGlobals.SceneWindCarried,
				FishMMO.Shared.Celestial.WorldMotion.Seconds);
			audioPresenter.Update(shown, shelter, profile.Audio, dt, snapAudio, Underground ? 0f : 1f, Shower);
			snapAudio = false;
			AudioMarker.End();
		}

		private WeatherTierSettings currentTier;

		/// <summary>
		/// Precipitation is submitted as each camera starts rendering, so any render of the target
		/// camera, including one made by hand, draws it.
		/// </summary>
		private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
		{
			if (Profile == null || currentTier == null || camera == null)
			{
				return;
			}
			Camera wanted = TargetCamera != null ? TargetCamera : Camera.main;
			if (camera != wanted)
			{
				return;
			}
			// Rain used to be scaled by whichever cloud stood overhead. With the clouds a field
			// rather than a list of objects there is nothing to ask; the scene's forecast is what
			// falls, and a shower that follows the cloud above you wants the field sampled on the
			// CPU, which is work for when the cloud system has settled.
			// this.context, not the render callback's parameter of the same name.
			/* Nothing falls through the sea. From under it the rain is up in the air, seen only
			 * through the window overhead, and what it throws up is on the surface, not down here. */
			if (SurfaceWater.IsUnder(camera.transform.position))
			{
				return;
			}
			WeatherSubstance falling = hasContext ? this.context.Substance : null;
			// The hail is as big as the air overhead grows it: the same stone the physics decided
			// hail would land at all by.
			float hailStone = hasContext
				? WeatherPhysics.HailStoneMetres(this.context.Sample.Air, this.context.Sample.Column, this.context.Sample.Planet)
				: 0f;
			PrecipitationMarker.Begin();
			if (!EditorPrecipitationOff)
			{
				precipitation.Render(shown, camera, currentTier, Profile, time, falling, Underfoot(), hailStone);
			}
			// Where it lands. Needs the height map, so it draws nothing until that has been built.
			// The rain's own substance only: a volcano's ash winning the frame's one substance used to
			// stop the rain beside it splashing at all.
			splashes?.Render(shown, camera, currentTier, Profile, time, occlusion != null && occlusion.IsValid,
				hasContext ? this.context.Temperature : 0f, PrecipitationField.SubstanceOf(WeatherChannel.RainWeight, falling));
			PrecipitationMarker.End();
			// What other modules draw with the weather: the air motes (dust, pollen, diamond dust, fireflies, wisps), the moss.
			for (int i = 0; i < overlays.Count; i++)
			{
				overlays[i].Render(camera, currentTier, shown, hasContext, this.context, occlusion);
			}
		}

		/// <summary>
		/// The world the viewer is standing on, whose gravity and air decide how fast things fall:
		/// the sky's, which follows a preview of another body, or else the scene's.
		/// </summary>
		private WorldBody Underfoot()
		{
			CelestialState state = SkySystem.Instance != null ? SkySystem.Instance.State : null;
			if (state != null && state.Observer != null)
			{
				return state.Observer;
			}
			return WorldDayNightCycle.BodyFor(hasContext ? context.Settings : null);
		}

		private void ApplyWind(in WeatherFrame frame)
		{
			float speed = frame[WeatherChannel.WindSpeed];
			float gust = frame[WeatherChannel.WindGust];
			wind.transform.rotation = Quaternion.Euler(0f, frame[WeatherChannel.WindHeading], 0f);
			// Scaled by the world's motion: Unity animates the trees on its own clock, and a wind of
			// nothing is the nearest thing to holding them still. The pace, not the preview's dial alone,
			// so an admin's hold stills them too.
			float motion = WorldMotion.Pace;
			wind.windMain = speed * 2f * motion;
			wind.windTurbulence = gust * 1.5f * motion;
			wind.windPulseMagnitude = gust * motion;
			wind.windPulseFrequency = 0.1f + gust * 0.4f;
		}
	}
}
