using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// This module's weather worked out off the main thread (<see cref="IWeatherWorkerSampler"/>): exactly the sample
	/// <see cref="WeatherTimelines"/> installs as <see cref="WeatherQuery.Sampler"/>, for a scene made ready on the main thread.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What making a scene ready does.</b> It looks the scene's timeline and settings up as the installed sampler would, and
	/// asks once, on the main thread, everything a sample of the scene works out lazily and keeps: the atlas entry, the scene's
	/// own climate, its placement climate and world conditions, its vents, the biome lists, the shelter index, the bodies' air
	/// and climate tables. A sample on a worker then only reads what is kept (<see cref="WeatherWorkerThread"/> marks it, and
	/// a lazy reader that finds nothing kept throws instead of working it out, which sends the sample back to the main thread).
	/// </para>
	/// <para>
	/// <b>What it refuses.</b> A scene without a timeline or settings, a scene with weather volumes (their shapes are colliders,
	/// the engine's), and a scene not cut from the globe with its ground baked (its ground is read from the terrain, the
	/// engine's). Their samples stay on the main thread, as they were.
	/// </para>
	/// <para>
	/// <b>Off the main thread only in a build.</b> In the editor the samples of a pass run on the main thread (the editor's own
	/// lookups ask the engine on every read); the code is the same, so an editor run still compares the two ways.
	/// </para>
	/// <para>
	/// <b>When a sample still stands.</b> <see cref="Unchanged"/> compares everything a sample read that could move between the
	/// pass and the moment the sample is used: the registries of timelines, settings, atlas entries, volumes and biomes, the
	/// active solar system, the timeline's edits and fields, and the world time of the tick. The atlas entries, bodies and
	/// climate assets themselves are not compared: a running server never edits them.
	/// </para>
	/// </remarks>
	internal sealed class WeatherWorkerSampler : IWeatherWorkerSampler
	{
		/// <summary>The one installed with <see cref="WeatherTimelines"/>.</summary>
		internal static readonly WeatherWorkerSampler Instance = new WeatherWorkerSampler();

		/// <summary>What one prepared scene was made ready with, and what its samples read that could move.</summary>
		private struct Prepared
		{
			public Scene Scene;
			public bool Refused;
			public WeatherTimeline Timeline;
			public WorldSceneSettings Settings;
			public uint Tick;
			public double WorldSeconds;
			public uint Edits;
			public uint Revision;
			public uint Generation;
			public WeatherSceneMode Mode;
			public bool Driver;
			public float Latitude;
			public float Longitude;
			public WorldBody BodyOverride;
			public double TickDelta;
			public double WorldSecondsAtTick;
			public uint WorldSecondsTick;
		}

		private Func<Scene, Vector3, uint, WeatherReading> paired;
		private Prepared[] scenes = new Prepared[4];
		private int sceneCount;

		private int volumesVersion;
		private int timelinesVersion;
		private int atlasVersion;
		private int biomesVersion;
		private int settingsVersion;
		private SolarSystemProfile system;

		private WeatherWorkerSampler() { }

		/// <summary>Pairs this with the sampler it works out off the main thread (<see cref="WeatherTimelines"/>'s install).</summary>
		internal void Pair(Func<Scene, Vector3, uint, WeatherReading> sampler)
		{
			paired = sampler;
		}

		/// <inheritdoc />
		public bool Answers(Func<Scene, Vector3, uint, WeatherReading> sampler)
		{
			return sampler is not null && ReferenceEquals(sampler, paired);
		}

		/// <inheritdoc />
		public bool BeginPass()
		{
			Forget();
			WeatherWorkerThread.Snapshot();
			volumesVersion = WeatherVolumeRegistry.Version;
			timelinesVersion = WeatherTimelines.RegistryVersion;
			atlasVersion = WorldAtlasScene.RegistryVersion;
			biomesVersion = BiomeRegistry.Version;
			settingsVersion = WorldSceneSettings.RegistryVersion;
			system = SolarSystemProfile.Active;
#if UNITY_EDITOR
			// The editor's own lookups (the scene, the atlas entry and the climate read live outside play mode) ask the engine
			// on every read: in the editor the samples run on the main thread, by the same code.
			return false;
#else
			return Application.isPlaying;
#endif
		}

		/// <inheritdoc />
		public int PrepareScene(Scene scene, uint tick)
		{
			for (int i = 0; i < sceneCount; i++)
			{
				if (scenes[i].Scene == scene)
				{
					return scenes[i].Refused || scenes[i].Tick != tick ? -1 : i;
				}
			}
			if (sceneCount == scenes.Length)
			{
				Array.Resize(ref scenes, sceneCount * 2);
			}
			int index = sceneCount++;
			scenes[index] = new Prepared { Scene = scene, Tick = tick, Refused = true };
			if (!Ready(scene, out WeatherTimeline timeline, out WorldSceneSettings settings))
			{
				return -1;
			}
			scenes[index] = Stamp(scene, tick, timeline, settings);
			return index;
		}

		/// <summary>Why the last scene that stayed on the main thread was declined; null when none was.</summary>
		public string LastDecline { get; private set; }

		/// <summary>Makes a scene ready (see the class remarks); false when its samples stay on the main thread.</summary>
		private bool Ready(Scene scene, out WeatherTimeline timeline, out WorldSceneSettings settings)
		{
			settings = null;
			if (!WeatherTimelines.TryGetTimeline(scene, out timeline) || timeline is null
				|| !WorldSceneSettings.TryGetForScene(scene, out settings))
			{
				LastDecline = "no timeline or scene settings";
				return false;
			}
			if (WeatherVolumeRegistry.InScene(scene).Count != 0)
			{
				LastDecline = "weather volumes";
				return false;
			}
			_ = settings.OwnScene;
			_ = settings.SceneName;
			if (!WorldSceneClimates.PrepareForWorkers(settings))
			{
				LastDecline = "climates not ready for workers";
				return false;
			}
			if (settings.Climate() == null)
			{
				_ = ClimateSettings.Default;
			}
			_ = BiomeRegistry.SupportedBiomes;
			_ = BiomeRegistry.Selectable;
			VolcanicVents.Of(settings);
			if (!VolcanicVents.Kept(settings))
			{
				// Asked before the map's biomes loaded: the vents are looked for again on each read until they are found.
				LastDecline = "volcanic vents not kept";
				return false;
			}
			SceneShelterMap shelter = settings.Shelter();
			if (shelter != null)
			{
				shelter.Exposure(Vector3.zero);
			}
			// The bodies a sample reads the air and the climate table of: the weather's, the scene's own and its placement's.
			WorldBody own = SceneTime.BodyOf(settings);
			WorldBody weatherBody = timeline.BodyOverride != null ? timeline.BodyOverride : own;
			WorldBody placed = ScenePlacementClimate.ResolveBody(system, settings.AtlasEntry());
			PrepareBody(weatherBody);
			PrepareBody(own);
			PrepareBody(placed);
			return true;
		}

		private void PrepareBody(WorldBody body)
		{
			if (body == null)
			{
				return;
			}
			PlanetAir.For(system, body);
			PlanetClimateTable.PrepareForWorkers(system, body);
		}

		private static Prepared Stamp(Scene scene, uint tick, WeatherTimeline timeline, WorldSceneSettings settings)
		{
			return new Prepared
			{
				Scene = scene,
				Refused = false,
				Timeline = timeline,
				Settings = settings,
				Tick = tick,
				WorldSeconds = timeline.WorldSecondsAt(tick),
				Edits = timeline.Edits,
				Revision = timeline.Revision,
				Generation = timeline.Generation,
				Mode = timeline.SceneMode,
				Driver = timeline.Driver,
				Latitude = timeline.LatitudeDegrees,
				Longitude = timeline.LongitudeDegrees,
				BodyOverride = timeline.BodyOverride,
				TickDelta = timeline.TickDelta,
				WorldSecondsAtTick = timeline.WorldSecondsAtTick,
				WorldSecondsTick = timeline.WorldSecondsTick,
			};
		}

		/// <inheritdoc />
		public bool TrySample(int scene, Vector3 position, out WeatherReading reading)
		{
			reading = default;
			if ((uint)scene >= (uint)sceneCount || scenes[scene].Refused)
			{
				return false;
			}
			Prepared prepared = scenes[scene];
			WeatherWorkerThread.Enter();
			try
			{
				// What the installed sampler does (WeatherTimelines.SampleFull), with the scene's timeline and settings looked up already.
				reading = WeatherField.Sample(prepared.Timeline, prepared.Settings, prepared.Scene, position, prepared.Tick).Reading;
				return true;
			}
			catch (Exception)
			{
				// Something not made ready, or something that would throw on the main thread too: asked there again.
				reading = default;
				return false;
			}
			finally
			{
				WeatherWorkerThread.Exit();
			}
		}

		/// <inheritdoc />
		public void EndSampling()
		{
			PlanetClimateTable.ForgetPreparedForWorkers();
		}

		/// <inheritdoc />
		public bool Unchanged(int scene)
		{
			if ((uint)scene >= (uint)sceneCount)
			{
				return false;
			}
			ref Prepared p = ref scenes[scene];
			if (p.Refused
				|| volumesVersion != WeatherVolumeRegistry.Version
				|| timelinesVersion != WeatherTimelines.RegistryVersion
				|| atlasVersion != WorldAtlasScene.RegistryVersion
				|| biomesVersion != BiomeRegistry.Version
				|| settingsVersion != WorldSceneSettings.RegistryVersion
				|| !ReferenceEquals(system, SolarSystemProfile.Active))
			{
				return false;
			}
			WeatherTimeline t = p.Timeline;
			return t.Edits == p.Edits
				&& t.Revision == p.Revision
				&& t.Generation == p.Generation
				&& t.SceneMode == p.Mode
				&& t.Driver == p.Driver
				&& BitConverter.SingleToInt32Bits(t.LatitudeDegrees) == BitConverter.SingleToInt32Bits(p.Latitude)
				&& BitConverter.SingleToInt32Bits(t.LongitudeDegrees) == BitConverter.SingleToInt32Bits(p.Longitude)
				&& ReferenceEquals(t.BodyOverride, p.BodyOverride)
				&& BitConverter.DoubleToInt64Bits(t.TickDelta) == BitConverter.DoubleToInt64Bits(p.TickDelta)
				&& BitConverter.DoubleToInt64Bits(t.WorldSecondsAtTick) == BitConverter.DoubleToInt64Bits(p.WorldSecondsAtTick)
				&& t.WorldSecondsTick == p.WorldSecondsTick
				// The world clock: an admin's set or pace moves the time of the same tick.
				&& BitConverter.DoubleToInt64Bits(t.WorldSecondsAt(p.Tick)) == BitConverter.DoubleToInt64Bits(p.WorldSeconds);
		}

		/// <inheritdoc />
		public void Forget()
		{
			Array.Clear(scenes, 0, sceneCount);
			sceneCount = 0;
			system = null;
			PlanetClimateTable.ForgetPreparedForWorkers();
		}
	}
}
