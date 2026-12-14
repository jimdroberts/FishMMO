using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server's weather exposure samples worked out by the worker side of the weather (<see cref="WeatherWorkerSampler"/>,
	/// <see cref="WeatherExposureWorkers"/>): every reading is the installed sampler's, to the bit, for many places, moments and
	/// timelines of a scene cut from the globe; a scene the workers cannot answer for is refused; and a prepared sample stops
	/// standing as soon as anything it read moves.
	/// </summary>
	/// <remarks>
	/// In the editor the samples of a pass run on the main thread (the sampler says so), by the same code a build runs on the
	/// workers: with the worker mark set, every lazy reader takes what the scene was made ready with.
	/// </remarks>
	public class WeatherOnWorkersTests
	{
		private const string SceneName = "WeatherOnWorkersTests Scene";

		private readonly List<Object> created = new List<Object>();
		private readonly List<WorldAtlasScene> entries = new List<WorldAtlasScene>();
		private readonly List<WorldSceneSettings> listed = new List<WorldSceneSettings>();
		private readonly List<Scene> scenes = new List<Scene>();
		private SolarSystemProfile system;

		[TearDown]
		public void TearDown()
		{
			WorldAtlasScene.KeepEntries = false;
			WeatherField.KeepSkies = false;
			IWeatherWorkerSampler worker = WeatherQuery.WorkerSampler;
			worker?.Forget();
			WeatherExposureWorkers.Release();
			foreach (Scene scene in scenes)
			{
				WeatherTimelines.Unregister(scene);
			}
			foreach (WorldSceneSettings settings in listed)
			{
				if (settings != null)
				{
					Invoke(settings, "OnDisable");
				}
			}
			listed.Clear();
			foreach (WorldAtlasScene entry in entries)
			{
				if (entry != null)
				{
					entry.RemoveFromCache();
				}
			}
			entries.Clear();
			if (system != null)
			{
				system.RemoveFromCache();
				system = null;
			}
			if (biome != null)
			{
				BiomeRegistry.Unregister(biome);
				biome = null;
			}
			foreach (Object item in created)
			{
				if (item != null)
				{
					Object.DestroyImmediate(item);
				}
			}
			created.Clear();
			foreach (Scene scene in scenes)
			{
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
			PlanetAir.ClearCache();
			PlanetClimateTable.ClearCache();
		}

		private static void Invoke(WorldSceneSettings settings, string method)
		{
			typeof(WorldSceneSettings).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(settings, null);
		}

		/// <summary>A one-star system whose home world is Earth-like, and a colder moon-like world beside it, loaded.</summary>
		private WorldBody MakeSystem(out WorldBody cold)
		{
			var star = ScriptableObject.CreateInstance<StarBody>();
			star.Luminosity = 1f;
			star.SkyRadiusKm = 696000f;
			created.Add(star);

			var home = ScriptableObject.CreateInstance<WorldBody>();
			home.Parent = star;
			home.Orbit = new OrbitSettings { Distance = 1f, Eccentricity = 0.0167f, PeriodDays = 365f };
			home.Atmosphere = AtmosphereKind.Standard;
			home.Water = 0.7f;
			home.SkyRadiusKm = PlanetSurface.EarthRadiusKm;
			home.RotationHours = 24f;
			home.AxialTiltDegrees = 23.4f;
			home.TerrainSeed = 4242u;
			created.Add(home);

			cold = ScriptableObject.CreateInstance<WorldBody>();
			cold.Parent = star;
			cold.Orbit = new OrbitSettings { Distance = 1.4f, Eccentricity = 0.05f, PeriodDays = 600f };
			cold.Atmosphere = AtmosphereKind.Thin;
			cold.Water = 0.3f;
			cold.SkyRadiusKm = 3400f;
			cold.RotationHours = 30f;
			cold.AxialTiltDegrees = 12f;
			cold.TerrainSeed = 777u;
			created.Add(cold);

			system = ScriptableObject.CreateInstance<SolarSystemProfile>();
			system.Bodies = new List<CelestialBody> { star, home, cold };
			system.HomeWorld = home;
			created.Add(system);
			system.AddToCache("WeatherOnWorkersTests System");
			return home;
		}

		/// <summary>The one biome every test map is painted with, registered while the test runs.</summary>
		private BiomeTemplate biome;

		/// <summary>
		/// An 8 x 8 map of 100 m cells centred on the scene, painted with one registered biome, with the ground a cut would have
		/// stored. A map whose cells read as no biome is one whose biomes have not loaded yet: its volcanic vents are looked for
		/// again on every read, so the worker pass (rightly) leaves that scene on the main thread.
		/// </summary>
		private SceneBiomeMap MakeMap(bool baked)
		{
			if (biome == null)
			{
				biome = ScriptableObject.CreateInstance<BiomeTemplate>();
				biome.name = "WeatherOnWorkersTests Biome";
				biome.DisplayName = biome.name;
				created.Add(biome);
				BiomeRegistry.Register(biome);
			}
			var ids = new int[8 * 8];
			for (int i = 0; i < ids.Length; i++)
			{
				ids[i] = BiomeRegistry.IDOf(biome);
			}
			var map = ScriptableObject.CreateInstance<SceneBiomeMap>();
			map.name = "WeatherOnWorkersTests Map " + created.Count;
			created.Add(map);
			const int Size = 8;
			var altitudes = new float[Size * Size];
			for (int i = 0; i < altitudes.Length; i++)
			{
				// Whole metres from below the sea to high ground: exact in half precision.
				altitudes[i] = (i * 37 % 23) * 64f - 256f;
			}
			if (baked)
			{
				map.Set(Size, Size, ids, new Vector2(-400f, -400f), new Vector2(800f, 800f), altitudes, 0.5f);
			}
			else
			{
				map.Set(Size, Size, ids, new Vector2(-400f, -400f), new Vector2(800f, 800f));
			}
			return map;
		}

		/// <summary>A scene of its own, named, with settings listed for it and an atlas entry placing it on <paramref name="body"/>.</summary>
		private Scene MakeScene(string name, WorldBody body, bool generated, bool baked)
		{
			Scene scene = EditorSceneManager.NewPreviewScene();
			scenes.Add(scene);
			try
			{
				scene.name = name;
			}
			catch (System.Exception)
			{
				// Left as it is; checked below.
			}
			Assume.That(scene.name, Is.Not.Empty, "the scene needs a name for its atlas entry");

			var go = new GameObject(name + " Settings");
			created.Add(go);
			SceneManager.MoveGameObjectToScene(go, scene);
			WorldSceneSettings settings = go.AddComponent<WorldSceneSettings>();
			// Listed as a loaded scene lists its settings (edit mode does not enable them).
			Invoke(settings, "OnEnable");
			listed.Add(settings);

			var entry = ScriptableObject.CreateInstance<WorldAtlasScene>();
			entry.SceneName = scene.name;
			entry.Placed = true;
			entry.Body = body;
			entry.Latitude = 25.0;
			entry.Longitude = 40.0;
			entry.HeadingDegrees = 30f;
			entry.SizeKm = new Vector2(0.8f, 0.8f);
			entry.CutRadiusKm = generated ? 30f : 0f;
			entry.BiomeMap = MakeMap(baked);
			created.Add(entry);
			entry.AddToCache(scene.name + " entry " + entries.Count);
			entries.Add(entry);
			return scene;
		}

		private static WeatherTimeline Timeline(float latitude, float longitude, bool driver, WorldBody bodyOverride, bool storm)
		{
			var wet = new AirOffsets { Humidity = 0.5f, Instability = 0.4f, Temperature = -1f };
			var timeline = new WeatherTimeline
			{
				SceneName = SceneName,
				Seed = 1234,
				SceneMode = WeatherSceneMode.Own,
				Air = new AirOffsetEntry { From = default, To = wet, StartSeconds = 0, EndSeconds = 7200 },
				Area = new Rect(-400f, -400f, 800f, 800f),
				LatitudeDegrees = latitude,
				LongitudeDegrees = longitude,
				Driver = driver,
				BodyOverride = bodyOverride,
			};
			if (storm)
			{
				timeline.Cells.Add(StormSchedule.NewCell(1, 99u, StormKind.Thunderstorm, new Vector2(-100f, 50f), 2500f, 0f, new Vector2(0.2f, 0.1f),
					4f * 3600f, 0.0));
			}
			return timeline;
		}

		private static IWeatherWorkerSampler Worker()
		{
			IWeatherWorkerSampler worker = WeatherQuery.WorkerSampler;
			Assume.That(worker, Is.Not.Null, "the weather module installs its worker side with its sampler");
			Assume.That(worker.Answers(WeatherQuery.Sampler), Is.True, "and it answers for the sampler installed");
			return worker;
		}

		/// <summary>
		/// Whole readings, to the bit, the main thread's against the worker side's, for many places and moments under several
		/// timelines (its own body and another's, the drifting field on and off, a storm over it), with the atlas and the skies
		/// kept and not, the worker's sample taken before the main thread's and after.
		/// </summary>
		[Test]
		public void AWorkerSample_IsTheInstalledSamplersReading_ToTheBit()
		{
			WorldBody home = MakeSystem(out WorldBody cold);
			Assume.That(SolarSystemProfile.Active, Is.SameAs(system), "no other solar system is loaded");
			Scene scene = MakeScene(SceneName, home, true, true);
			IWeatherWorkerSampler worker = Worker();

			var timelines = new List<WeatherTimeline>
			{
				Timeline(25f, 40f, true, null, true),
				Timeline(25f, 40f, false, null, false),
				Timeline(-35f, 200f, true, cold, true),
			};
			var random = new System.Random(17);
			var different = new HashSet<string>();
			int compared = 0;
			for (int round = 0; round < 4; round++)
			{
				WorldAtlasScene.KeepEntries = (round & 1) != 0;
				WeatherField.KeepSkies = (round & 2) != 0;
				foreach (WeatherTimeline timeline in timelines)
				{
					WeatherTimelines.Register(scene, timeline);
					for (int i = 0; i < 40; i++)
					{
						uint tick = (uint)(random.Next(8) * 40000 + i * 97);
						var position = new Vector3(random.Next(-450, 450), random.Next(-50, 400), random.Next(-450, 450));
						bool workerFirst = (i & 1) == 0;

						WeatherReading main = default;
						if (!workerFirst)
						{
							main = WeatherQuery.Sample(scene, position, tick);
						}
						LogAssert.IsTrue(worker.BeginPass() == false, "in the editor a pass runs on the main thread");
						int slot = worker.PrepareScene(scene, tick);
						LogAssert.IsTrue(slot >= 0, $"a scene cut from the globe with its ground baked is made ready (round {round}, sample {i}): {(worker as WeatherWorkerSampler)?.LastDecline}");
						LogAssert.IsTrue(worker.TrySample(slot, position, out WeatherReading off), $"and its sample is worked out (round {round}, sample {i})");
						worker.EndSampling();
						LogAssert.IsTrue(worker.Unchanged(slot), $"nothing moved since (round {round}, sample {i})");
						if (workerFirst)
						{
							main = WeatherQuery.Sample(scene, position, tick);
						}
						LogAssert.IsTrue(WeatherExposureWorkers.SameBits(main, off),
							$"the same reading to the bit (round {round}, sample {i}): kelvin {main.Kelvin} / {off.Kelvin}, shelter {main.Shelter} / {off.Shelter}");
						different.Add(main.Kelvin + "/" + main.Air.Humidity + "/" + main.Frame[0]);
						compared++;
					}
				}
			}
			worker.Forget();
			LogAssert.AreEqual(4 * 3 * 40, compared);
			LogAssert.IsTrue(different.Count > 50, $"the readings differ, so the comparison is not vacuous ({different.Count})");
		}

		/// <summary>One pass over many positions, as the server runs it: each row its own sample, every one the sampler's.</summary>
		[Test]
		public void APassOverManyPlayers_AnswersEachAsTheSamplerDoes()
		{
			WorldBody home = MakeSystem(out _);
			Assume.That(SolarSystemProfile.Active, Is.SameAs(system), "no other solar system is loaded");
			Scene scene = MakeScene(SceneName, home, true, true);
			WeatherTimelines.Register(scene, Timeline(25f, 40f, true, null, true));
			WorldAtlasScene.KeepEntries = true;
			WeatherField.KeepSkies = true;
			IWeatherWorkerSampler worker = Worker();

			const uint Tick = 123457u;
			const int Players = 200;
			var positions = new Vector3[Players];
			var random = new System.Random(3);
			for (int i = 0; i < Players; i++)
			{
				positions[i] = new Vector3(random.Next(-420, 420) + 0.25f, random.Next(0, 300) + 0.5f, random.Next(-420, 420) + 0.75f);
			}
			var readings = new WeatherReading[Players];
			var answered = new bool[Players];

			worker.BeginPass();
			int slot = worker.PrepareScene(scene, Tick);
			LogAssert.IsTrue(slot >= 0, "made ready");
			LogAssert.AreEqual(slot, worker.PrepareScene(scene, Tick), "a scene asked again in the same pass is the same one");
			FishMMO.Core.InlineJobRunner.Instance.For(Players, 16, (start, end) =>
			{
				for (int i = start; i < end; i++)
				{
					answered[i] = worker.TrySample(slot, positions[i], out readings[i]);
				}
			});
			worker.EndSampling();

			for (int i = 0; i < Players; i++)
			{
				LogAssert.IsTrue(answered[i], $"player {i} answered");
				LogAssert.IsTrue(WeatherExposureWorkers.SameBits(WeatherQuery.Sample(scene, positions[i], Tick), readings[i]), $"player {i}: the sampler's reading");
			}
			LogAssert.IsTrue(worker.Unchanged(slot), "and nothing moved");
			worker.Forget();
			LogAssert.IsFalse(worker.Unchanged(slot), "a forgotten pass stands for nothing");
		}

		/// <summary>What the workers cannot answer for stays on the main thread: no timeline, no settings, no baked ground, not cut.</summary>
		[Test]
		public void AScene_TheWorkersCannotAnswerFor_IsRefused()
		{
			WorldBody home = MakeSystem(out _);
			Assume.That(SolarSystemProfile.Active, Is.SameAs(system), "no other solar system is loaded");
			Scene cut = MakeScene(SceneName + " Cut", home, true, true);
			Scene unbaked = MakeScene(SceneName + " Unbaked", home, true, false);
			Scene handMade = MakeScene(SceneName + " Hand Made", home, false, true);
			Scene bare = EditorSceneManager.NewPreviewScene();
			scenes.Add(bare);
			WeatherTimelines.Register(unbaked, Timeline(25f, 40f, true, null, false));
			WeatherTimelines.Register(handMade, Timeline(25f, 40f, true, null, false));
			WeatherTimelines.Register(bare, Timeline(25f, 40f, true, null, false));
			IWeatherWorkerSampler worker = Worker();

			worker.BeginPass();
			LogAssert.AreEqual(-1, worker.PrepareScene(cut, 10u), "no timeline");
			LogAssert.AreEqual(-1, worker.PrepareScene(bare, 10u), "no settings");
			LogAssert.AreEqual(-1, worker.PrepareScene(unbaked, 10u), "ground from the terrain");
			LogAssert.AreEqual(-1, worker.PrepareScene(handMade, 10u), "not cut from the globe");
			LogAssert.IsFalse(worker.TrySample(-1, Vector3.zero, out _), "a refused scene is never sampled");
			worker.EndSampling();
			worker.Forget();
		}

		/// <summary>A prepared sample stops standing the moment anything it read moves: the timeline, the registries, the clock.</summary>
		[Test]
		public void APreparedSample_StopsStanding_WhenWhatItReadMoves()
		{
			WorldBody home = MakeSystem(out WorldBody cold);
			Assume.That(SolarSystemProfile.Active, Is.SameAs(system), "no other solar system is loaded");
			Scene scene = MakeScene(SceneName, home, true, true);
			WeatherTimeline timeline = Timeline(25f, 40f, true, null, false);
			WeatherTimelines.Register(scene, timeline);
			IWeatherWorkerSampler worker = Worker();

			int Prepare()
			{
				worker.BeginPass();
				int prepared = worker.PrepareScene(scene, 5000u);
				LogAssert.IsTrue(prepared >= 0, "made ready");
				worker.EndSampling();
				LogAssert.IsTrue(worker.Unchanged(prepared), "standing while nothing moved");
				return prepared;
			}

			int slot = Prepare();
			timeline.UpsertCell(StormSchedule.NewCell(2, 5u, StormKind.Thunderstorm, Vector2.zero, 1500f, 0f, Vector2.zero, 3600f, 0.0));
			LogAssert.IsFalse(worker.Unchanged(slot), "a storm started");

			slot = Prepare();
			timeline.ReplaceAir(new AirOffsetEntry { To = new AirOffsets { Humidity = 0.9f }, StartSeconds = 10, EndSeconds = 20 });
			LogAssert.IsFalse(worker.Unchanged(slot), "the air changed");

			slot = Prepare();
			timeline.WorldSecondsAtTick += 60.0;
			LogAssert.IsFalse(worker.Unchanged(slot), "the clock anchor moved");

			slot = Prepare();
			timeline.BodyOverride = cold;
			LogAssert.IsFalse(worker.Unchanged(slot), "the scene stood on another body");
			timeline.BodyOverride = null;

			slot = Prepare();
			WeatherTimelines.Register(scene, timeline);
			LogAssert.IsFalse(worker.Unchanged(slot), "a timeline registered");

			slot = Prepare();
			var other = ScriptableObject.CreateInstance<WorldAtlasScene>();
			other.SceneName = "WeatherOnWorkersTests Elsewhere";
			created.Add(other);
			other.AddToCache(other.SceneName);
			entries.Add(other);
			LogAssert.IsFalse(worker.Unchanged(slot), "an atlas entry loaded");
			worker.Forget();
		}

		/// <summary>The exact comparison the steps use: any bit of any field differs, and the same reading is the same.</summary>
		[Test]
		public void TheBitComparison_SeesEveryField()
		{
			var a = new WeatherReading { Kelvin = 280f, Temperature = 0.1f, Shelter = 0.5f };
			a.Frame[3] = 0.25f;
			a.Background[23] = 0.75f;
			a.Air.Humidity = 0.4f;
			WeatherReading b = a;
			LogAssert.IsTrue(WeatherExposureWorkers.SameBits(a, b), "a copy");
			b.Background[23] = 0.7500001f;
			LogAssert.IsFalse(WeatherExposureWorkers.SameBits(a, b), "the last channel of the background");
			b = a;
			b.Air.Wind = new Vector2(0f, -0f);
			a.Air.Wind = new Vector2(0f, 0f);
			LogAssert.IsFalse(WeatherExposureWorkers.SameBits(a, b), "minus zero is another bit pattern");
			b = a;
			b.Shelter = float.NaN;
			a.Shelter = float.NaN;
			LogAssert.IsTrue(WeatherExposureWorkers.SameBits(a, b), "the same NaN is the same bits");
			LogAssert.IsTrue(WeatherExposureWorkers.SameBits(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 3f)), "a position");
			LogAssert.IsFalse(WeatherExposureWorkers.SameBits(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 3.0000002f)), "a position a bit apart");
		}
	}
}
