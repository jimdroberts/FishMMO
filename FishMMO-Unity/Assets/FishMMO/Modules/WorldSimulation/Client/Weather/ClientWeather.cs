using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// The client's mirror of its scene's weather timeline, on the world clock (<see cref="ClientWorldClock"/>, core).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nothing here predicts or decides anything. The server's clock object carries the anchor and
	/// the scene's timeline object the timeline (<see cref="WeatherTimelineState"/>); this evaluates
	/// them against the server tick Nucleus already keeps in step, writes
	/// the scene's climate offsets exactly as the server does, works out the scene's own storms and
	/// its ground from the world time as the server does (<see cref="StormSchedule"/>,
	/// <see cref="SceneCover"/>), and hands the weather at the camera to the presenters.
	/// </para>
	/// <para>
	/// <b>A set of the clock lands at once.</b> When the world clock is set to another moment
	/// (<see cref="WorldClock.Jumps"/>), the climate, the storms, the ground and the weather at the
	/// camera are all worked out for the new moment on that frame, and the presenters are told to
	/// show it rather than ease toward it (<see cref="WeatherClient.Snap"/>).
	/// </para>
	/// <para>
	/// A timeline is taken only for a scene this client has loaded, so it is never held for a scene still loading. The
	/// whole timeline arriving again replaces it as a join does.
	/// </para>
	/// </remarks>
	public class ClientWeather : IClientService
	{
		/// <summary>The weather's id among the client's services.</summary>
		public const string ServiceId = "world-simulation.weather";

		/// <summary>Registers the weather as a client service (<see cref="ClientServices"/>), at load.</summary>
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install()
		{
			ClientServices.Register(ServiceId, () => new ClientWeather());
		}

		private const float PresentInterval = 0.1f;
		private const float ClimateInterval = 1f;

		private CoreManager networkManager;
		private readonly WeatherTimeline timeline = new WeatherTimeline();
		private Scene scene;
		private WorldSceneSettings settings;
		private bool hasTimeline;
		private float presentTimer;
		private float climateTimer;
		private readonly System.Collections.Generic.List<StormCell> newCells = new System.Collections.Generic.List<StormCell>();
		private readonly SceneCover cover = new SceneCover();
		private uint seenJumps;

		public WeatherTimeline Timeline => hasTimeline ? timeline : null;

		public void Initialize(CoreManager manager)
		{
			networkManager = manager;
			if (networkManager == null)
			{
				return;
			}
			WeatherTimelineState.Received += WeatherTimelineState_Received;
			SceneManager.sceneLoaded += OnSceneLoaded;
			WeatherPresentation.Ensure();
			// A backdrop that finished loading before this was set up.
			for (int i = 0; i < SceneManager.sceneCount && !hasTimeline; i++)
			{
				Scene loaded = SceneManager.GetSceneAt(i);
				if (loaded.isLoaded)
				{
					OnSceneLoaded(loaded, LoadSceneMode.Additive);
				}
			}
		}

		public void Shutdown()
		{
			WeatherTimelineState.Received -= WeatherTimelineState_Received;
			SceneManager.sceneLoaded -= OnSceneLoaded;
			Clear();
			if (WeatherPresentation.Instance != null)
			{
				Object.Destroy(WeatherPresentation.Instance.gameObject);
			}
			networkManager = null;
		}

		/// <summary>
		/// Forgets the scene's weather (a scene change or a new scene server): the next scene's timeline object brings its
		/// own when the client holds the scene.
		/// </summary>
		public void Clear()
		{
			if (hasTimeline)
			{
				WeatherTimelines.Unregister(scene);
			}
			hasTimeline = false;
			settings = null;
			scene = default;
			WeatherClient.ResetPresenters();
		}

		/// <summary>
		/// A scene's timeline object arrived (<see cref="ulong.MaxValue"/>: the whole timeline) or changed (the members that
		/// did): the whole replaces this client's timeline, a change is applied to it as the delta was.
		/// </summary>
		private void WeatherTimelineState_Received(WeatherTimelineState state, ulong memberFlags)
		{
			if (state == null || !state.TryGetScene(out Scene target) || !target.isLoaded)
			{
				return;
			}
			if (memberFlags == ulong.MaxValue)
			{
				/* The whole timeline can arrive more than once: the same scene at the same revision has nothing new (the
				 * revision moves with every batch of edits), and replacing it would snap the presenters for nothing. */
				if (hasTimeline && scene.handle == target.handle && timeline.Revision == state.Revision)
				{
					return;
				}
				SwitchScene(target);
				state.ReadTimeline(timeline, target.name);
				AdoptTimeline();
				return;
			}
			if (!hasTimeline || scene.handle != target.handle)
			{
				return;
			}
			// Only cells this client has never seen are new; the rest are edits and retirements.
			newCells.Clear();
			bool directorChanged = state.ReadChanges(timeline, memberFlags, newCells);
			foreach (StormCell cell in newCells)
			{
				WeatherEvents.RaiseCellSpawned(scene, cell);
			}
			if (directorChanged)
			{
				// The scene's own storms started or stopped: on this frame, as on the server's pass.
				PresentStorms(announce: false);
			}
			WeatherEvents.RaiseTimelineChanged(scene, timeline);
		}

		/// <summary>The weather of a backdrop the client loads on its own (the login screen's world).</summary>
		private void OnSceneLoaded(Scene loaded, LoadSceneMode mode)
		{
			if (!hasTimeline && WorldSceneSettings.TryGetForScene(loaded, out WorldSceneSettings loadedSettings)
				&& loadedSettings.ClientBackdrop)
			{
				ApplyBackdropTimeline(loaded, loadedSettings);
			}
		}

		/// <summary>
		/// The weather of a backdrop only the client draws (the login screen's world), which no server hosts and so no
		/// server sends a timeline for: the one a server would make for it, worked out here. The weather is a function of
		/// the scene's seed and the world clock, so it is the same weather a server would have sent, with no hand-started
		/// storms. A world's own timeline replaces it on entering the game.
		/// </summary>
		private void ApplyBackdropTimeline(Scene target, WorldSceneSettings backdrop)
		{
			if (networkManager == null)
			{
				return;
			}
			WeatherSceneMode sceneMode = WeatherField.ResolveMode(backdrop, target.name);
			uint seed = unchecked((uint)target.name.GetDeterministicHashCode() ^ WeatherDriver.WorldSeed);
			var local = new WeatherTimeline
			{
				SceneName = target.name,
				Seed = seed,
				SceneMode = sceneMode,
				TickDelta = networkManager.NetworkLoopManager.TickDelta(),
			};
			local.Area = SceneCoverSampling.TryGetArea(backdrop, target, out Rect area) ? area : default;
			local.Director = backdrop.WeatherDirector() && sceneMode == WeatherSceneMode.Own;
			local.LatitudeDegrees = backdrop.Latitude();
			local.LongitudeDegrees = backdrop.Longitude();
			local.Driver = sceneMode == WeatherSceneMode.Own;
			// Read from the world clock when a server has anchored it, else this machine's (the sky's own fallback).
			local.WorldSecondsTick = CurrentTick();
			local.WorldSecondsAtTick = (WorldClock.Shared.HasAnchor ? WorldClock.Shared.WorldHoursAt(PreciseTick()) : WorldTime.UnanchoredHours()) * 3600.0;
			SwitchScene(target);
			timeline.Apply(local);
			AdoptTimeline();
		}

		/// <summary>The scene the timeline about to be read whole is of: another scene's weather is let go of first.</summary>
		private void SwitchScene(Scene target)
		{
			if (hasTimeline && scene.handle != target.handle)
			{
				WeatherTimelines.Unregister(scene);
				WeatherClient.ResetPresenters();
			}
			scene = target;
			WorldSceneSettings.TryGetForScene(scene, out settings);
		}

		/// <summary>Shows a timeline just read whole: its climate, storms and ground now, snapped rather than eased into.</summary>
		private void AdoptTimeline()
		{
			timeline.TickDelta = networkManager != null ? networkManager.NetworkLoopManager.TickDelta() : timeline.TickDelta;
			hasTimeline = true;
			WeatherTimelines.Register(scene, timeline);
			ApplyClimate();
			PresentStorms(announce: false);
			UpdateCover();
			WeatherEvents.RaiseTimelineChanged(scene, timeline);
			// A new scene's weather is shown as it is, not eased into from the last one's.
			ForceStep(snap: true);
			Log.Info("ClientWeather", $"Weather for {scene.name}: revision {timeline.Revision}, {timeline.SceneMode}, {timeline.Cells.Count} cell(s), director {(timeline.Director ? "on" : "off")}; world clock {(WorldClock.Shared.HasAnchor ? "anchored" : "NOT anchored (this machine's clock)")}.");
		}

		/// <summary>The scene's own ground figure now, worked out from the world time over its cover points as the server's is.</summary>
		private void UpdateCover()
		{
			if (scene.IsValid())
			{
				cover.Update(timeline, settings, scene, timeline.WorldSecondsAt(PreciseTick()));
			}
		}

		/// <summary>The scene's own storms of this moment into the timeline, as the server's pass puts them there.</summary>
		private void PresentStorms(bool announce)
		{
			if (!scene.IsValid())
			{
				return;
			}
			newCells.Clear();
			if (StormSchedule.Present(timeline, settings, scene, timeline.WorldSecondsAt(PreciseTick()), announce ? newCells : null))
			{
				foreach (StormCell cell in newCells)
				{
					WeatherEvents.RaiseCellSpawned(scene, cell);
				}
				WeatherEvents.RaiseTimelineChanged(scene, timeline);
			}
		}

		private double PreciseTick()
		{
			if (networkManager == null)
			{
				return 0.0;
			}
			return networkManager.TryGetDrawnServerTick(out double tick) ? tick : networkManager.NetworkLoopManager.DrawnTick();
		}

		/// <summary>The server's tick as this client estimates it, or the local tick before there is an estimate (the login backdrop).</summary>
		private uint CurrentTick()
		{
			if (networkManager == null)
			{
				return 0u;
			}
			return networkManager.TryGetServerTick(out uint tick) ? tick : networkManager.NetworkLoopManager.Tick;
		}

		private static Vector3 ViewerPosition()
		{
			Camera camera = Camera.main;
			return camera != null ? camera.transform.position : Vector3.zero;
		}

		/// <summary>The scene's runtime climate: the warmth added to its air plus its body's season, as the server computes it.</summary>
		private void ApplyClimate()
		{
			if (settings == null)
			{
				return;
			}
			uint tick = CurrentTick();
			// The one sum the server, this client and the bed all make (SceneClimate), of this moment.
			SceneClimate.Apply(settings, timeline, timeline.WorldSecondsAt(tick));
			// The season for foliage: from the place's own climate on the same clock, and the humidity swing the climate uses.
			if (WorldClock.Shared.HasAnchor
				&& SceneClimate.Foliage(settings, WorldClock.Shared.WorldHoursAt(tick), out SceneClimate.FoliageState season, timeline))
			{
				WeatherShaderGlobals.ApplySeason(season, settings.RuntimeHumidityOffset());
			}
			else
			{
				WeatherShaderGlobals.ClearSeason();
			}
		}

		public void Tick(float deltaTime)
		{
			if (!hasTimeline || !scene.IsValid())
			{
				return;
			}
			// The clock was set to another moment: everything of the new moment now, shown as it is.
			uint jumps = WorldClock.Shared.Jumps;
			if (jumps != seenJumps)
			{
				seenJumps = jumps;
				ForceStep(snap: true);
				return;
			}
			climateTimer -= deltaTime;
			if (climateTimer <= 0f)
			{
				climateTimer = ClimateInterval;
				timeline.Prune(CurrentTick());
				ApplyClimate();
			}
			presentTimer -= deltaTime;
			if (presentTimer > 0f)
			{
				return;
			}
			presentTimer = PresentInterval;
			Present();
		}

		/// <summary>
		/// Works the climate, the storms, the ground and the weather at the camera out now, off their timers; with
		/// <paramref name="snap"/>, the presenters show it at once instead of easing toward it.
		/// </summary>
		private void ForceStep(bool snap)
		{
			if (!hasTimeline || !scene.IsValid() || networkManager == null)
			{
				return;
			}
			climateTimer = ClimateInterval;
			presentTimer = PresentInterval;
			timeline.Prune(CurrentTick());
			ApplyClimate();
			if (snap)
			{
				WeatherClient.Snap();
			}
			Present();
		}

		private void Present()
		{
			PresentStorms(announce: true);
			UpdateCover();

			uint tick = CurrentTick();
			Vector3 viewer = ViewerPosition();
			WeatherSample sample = WeatherField.Sample(timeline, settings, scene, viewer, tick);
			double preciseTick = PreciseTick();
			// The sky's own clock: the server's when anchored, else this machine's (the login backdrop, between servers).
			double hours = WorldClock.Shared.HasAnchor ? WorldClock.Shared.WorldHoursAt(preciseTick) : WorldTime.UnanchoredHours();
			var context = new WeatherContext
			{
				Scene = scene,
				Settings = settings,
				Timeline = timeline,
				ViewerPosition = viewer,
				Tick = preciseTick,
				WorldHours = hours,
				LocalTime01 = SceneTime.LocalTime01(settings, hours),
				IsDaylight = SceneTime.IsDaylight(settings, hours),
				Cover = timeline.Cover,
				Background = sample.Background,
				Sample = sample,
				Shelter = sample.Shelter,
				Temperature = sample.Temperature,
				Substance = sample.Substance,
			};
			WeatherClient.Present(sample.Frame, context);
		}
	}
}
