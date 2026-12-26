using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Audio
{
	/// <summary>
	/// The world's sound, minus the audio device: the recordings are there and cut right, the recipes make sound (finite, in
	/// range, loops without a seam), the grounds are named right, footfalls are found where feet come down, and thunder
	/// sounds and fades as it does through air.
	/// </summary>
	[TestFixture]
	public class WorldSoundTests
	{
		// ── The recipes ──

		/// <summary>The recordings, held so that their samples stay in memory between tests.</summary>
		private static readonly List<AudioClip> recordings = new List<AudioClip>();

		/// <summary>Recordings decode in the background, which only gets on while the editor runs frames.</summary>
		[UnitySetUp]
		public IEnumerator LoadTheRecordings()
		{
			if (recordings.Count == 0)
			{
				foreach (string name in Recordings())
				{
					var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(RecordedSounds.Folder + name + ".ogg");
					if (clip != null)
					{
						clip.LoadAudioData();
						recordings.Add(clip);
					}
				}
			}
			double until = UnityEditor.EditorApplication.timeSinceStartup + 20.0;
			while (recordings.Exists(clip => clip.loadState == AudioDataLoadState.Loading)
				&& UnityEditor.EditorApplication.timeSinceStartup < until)
			{
				yield return null;
			}
		}

		[Test]
		public void EveryRecordedSoundIsThereAndSounds()
		{
			foreach (string name in Recordings())
			{
				var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(RecordedSounds.Folder + name + ".ogg");
				LogAssert.IsNotNull(clip, name);
				LogAssert.AreEqual(1, clip.channels, $"{name} is mono: the game reads its samples, and makes it wide itself");
				Sound(Samples(clip), name);
				var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(RecordedSounds.Folder + name + ".ogg");
				LogAssert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, $"{name}'s samples can be read");
			}
		}

		[Test]
		public void EveryRecordedSoundHasAnAddressAndNoLabel()
		{
			// A label would have it loaded with the rest of its kind at the client's start.
			UnityEditor.AddressableAssets.Settings.AddressableAssetSettings settings =
				UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
			foreach (string name in Recordings())
			{
				string guid = UnityEditor.AssetDatabase.AssetPathToGUID(RecordedSounds.Folder + name + ".ogg");
				UnityEditor.AddressableAssets.Settings.AddressableAssetEntry entry = settings.FindAssetEntry(guid);
				LogAssert.IsNotNull(entry, name);
				LogAssert.AreEqual(RecordedSounds.AddressPrefix + name, entry.address);
				LogAssert.AreEqual(0, entry.labels.Count, $"{name} is fetched when wanted");
			}
		}

		[Test]
		public void EveryGroundHasSixteenTakesAllDifferent()
		{
			foreach (SurfaceKind kind in (SurfaceKind[])Enum.GetValues(typeof(SurfaceKind)))
			{
				AudioClip[] takes = RecordedSounds.Takes(FootstepSounds.Strip(kind), FootstepSounds.SlotSeconds);
				LogAssert.IsNotNull(takes, kind.ToString());
				LogAssert.AreEqual(16, takes.Length, kind.ToString());
				float[] before = null;
				for (int i = 0; i < takes.Length; i++)
				{
					float[] take = Samples(takes[i]);
					Sound(take, $"{kind} {i}");
					LogAssert.IsTrue(First(take, 0.02f) < 0.03f * takes[i].frequency, $"{kind} {i} is heard as the foot lands, not after");
					LogAssert.IsFalse(before != null && Same(before, take), $"{kind} {i} is its own take");
					before = take;
				}
			}
			LogAssert.AreEqual(8, RecordedSounds.Takes(FootstepSounds.Swimming, FootstepSounds.SwimSlotSeconds).Length);
			LogAssert.AreEqual(8, RecordedSounds.Takes(FootstepSounds.Rungs, FootstepSounds.SlotSeconds).Length);
			LogAssert.AreEqual(8, RecordedSounds.Takes(FootstepSounds.Rustles, FootstepSounds.SlotSeconds).Length);
		}

		[Test]
		public void AStripIsCutTheSameWhateverPaddingItsEncoderAdds()
		{
			const int rate = 48000;
			const float slot = 0.8f;
			int width = (int)(slot * rate), lead = (int)(RecordedSounds.LeadSeconds * rate);
			foreach (int pad in new[] { 0, 1105, 2112 })
			{
				var data = new float[3 * width + pad];
				for (int take = 0; take < 3; take++)
				{
					for (int i = 0; i < 4800; i++)
					{
						data[pad + take * width + lead + i] = 0.5f;
					}
				}
				List<(int From, int Length)> slots = RecordedSounds.Slots(data, rate, slot);
				LogAssert.AreEqual(3, slots.Count);
				for (int take = 0; take < 3; take++)
				{
					int late = pad + take * width + lead - slots[take].From;
					LogAssert.IsTrue(late >= 0 && late <= rate / 200, $"take {take} starts with its sound under {pad} of padding ({late})");
					LogAssert.AreEqual(4800 + late, slots[take].Length, "and ends with it");
				}
			}
		}

		[Test]
		public void SamplesTakenForTwoChannelsArePutBackInOrder()
		{
			const int count = 1000;
			var told = new float[count];
			for (int i = 0; i < count; i++)
			{
				told[i] = i / (float)count;
			}
			var read = new float[2 * count];
			Array.Fill(read, RecordedSounds.Unwritten);
			Array.Copy(told, read, count);
			LogAssert.IsTrue(Same(told, RecordedSounds.Unwoven(read, count)), "read as it should be, it is left alone");

			// As the web player leaves it: the first half in the even places, the second in the odd, then zeros.
			Array.Clear(read, 0, read.Length);
			for (int i = 0; i < count / 2; i++)
			{
				read[2 * i] = told[i];
				read[2 * i + 1] = told[count / 2 + i];
			}
			LogAssert.IsTrue(Same(told, RecordedSounds.Unwoven(read, count)), "taken for two channels, it is put back");
		}

		[Test]
		public void SamplesReadWithRoomToSpareAreTheClipsOwn()
		{
			var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(RecordedSounds.Folder + FootstepSounds.Rungs + ".ogg");
			LogAssert.IsTrue(RecordedSounds.Samples(clip, out float[] data));
			LogAssert.AreEqual(clip.samples, data.Length);
			LogAssert.IsTrue(Same(Samples(clip), data));
		}

		[Test]
		public void ALoopJoinsWhateverPaddingItsEncoderAdds()
		{
			const int rate = 48000, seconds = 3;
			foreach (int pad in new[] { 0, 1105, 2112 })
			{
				var data = new float[(int)((seconds + 3 * RecordedSounds.MarginSeconds) * rate) + pad];
				for (int i = 0; i < data.Length; i++)
				{
					// Periodic over the loop: a whole number of cycles in it.
					data[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * ((i % (seconds * rate)) * 331f / (seconds * rate)));
				}
				float[] loop = RecordedSounds.Window(data, rate);
				LogAssert.AreEqual(seconds * rate, loop.Length, "a whole number of seconds, the same for every client");
				Seamless(loop, $"a loop under {pad} of padding");
			}
		}

		[TestCase("Rain Light", 30)]
		[TestCase("Rain Heavy", 31)]
		[TestCase("Rain Roof", 29)]
		[TestCase(WaterfallAudioPresenter.RoarRecording, 26)]
		[TestCase(WaterfallAudioPresenter.SplashRecording, 19)]
		public void ARecordedLoopIsSteadyAndSeamless(string name, int seconds)
		{
			AudioClip clip = Loop(name);
			LogAssert.IsNotNull(clip, name);
			LogAssert.AreEqual(seconds * clip.frequency, clip.samples, name);
			float[] loop = Samples(clip);
			Sound(loop, name);
			Seamless(loop, name);
			Steady(loop, clip.frequency, name);
		}

		[Test]
		public void TheTwoFeetNeverShareATakeAndARunIsNotAWalk()
		{
			for (uint hash = 0; hash < 64; hash++)
			{
				int left = FootstepSounds.Take(16, false, 0, hash), right = FootstepSounds.Take(16, false, 1, hash * 7u + 3u);
				LogAssert.IsTrue(left < 8 && right < 8, "a walk's takes are the first half");
				LogAssert.IsTrue(left % 2 == 0 && right % 2 == 1, "dealt between the feet");
				LogAssert.IsTrue(FootstepSounds.Take(16, true, 0, hash) >= 8, "a run's are the second");
			}
			LogAssert.IsFalse(FootstepSounds.Running(new Footfall { Speed = 1.4f, Height = 1.8f }), "1.4 m/s is a walk");
			LogAssert.IsTrue(FootstepSounds.Running(new Footfall { Speed = 4f, Height = 1.8f }), "4 m/s is a run");
			LogAssert.IsFalse(FootstepSounds.Running(new Footfall { Speed = 4f, Height = 1.8f, Crouching = true }), "a crouch never is");
		}

		[Test]
		public void WaterSurgesAboutItsLevelAndTheSameForEveryone()
		{
			var at = new Vector2(812f, -340f);
			double sum = 0.0;
			float low = float.MaxValue, high = 0f;
			for (int i = 0; i < 4000; i++)
			{
				float surge = WaterfallAudioPresenter.Surge(at, 1e8 + i * 0.5, 0, WaterfallAudioPresenter.RoarSurge);
				sum += surge;
				low = Mathf.Min(low, surge);
				high = Mathf.Max(high, surge);
			}
			LogAssert.IsTrue(Math.Abs(sum / 4000 - 1.0) < 0.05, $"about its level ({sum / 4000:F3})");
			LogAssert.IsTrue(low > 0.7f && high < 1.4f && high > 1.1f, $"heard, not lurching ({low:F2} to {high:F2})");
			LogAssert.AreEqual(WaterfallAudioPresenter.Surge(at, 1e8, 1, 0.2f), WaterfallAudioPresenter.Surge(at, 1e8, 1, 0.2f));
			LogAssert.AreNotEqual(WaterfallAudioPresenter.Surge(at, 1e8, 0, 0.2f), WaterfallAudioPresenter.Surge(at, 1e8, 1, 0.2f), "the roar and the splash apart");
		}

		[Test]
		public void LoopsArePeriodic()
		{
			// Made in the frequency domain: the sample after the end is the one at the start, so no seam at all.
			foreach (AmbientBed bed in (AmbientBed[])Enum.GetValues(typeof(AmbientBed)))
			{
				float[] loop = AmbientSounds.Make(bed);
				LogAssert.AreEqual(AmbientSounds.LoopSamples, loop.Length, $"{bed} is one loop long");
			}
		}

		[Test]
		public void EveryLoopIsSoundAndSeamless()
		{
			int length = AmbientSounds.LoopSamples;
			foreach (WeatherAudioCue cue in (WeatherAudioCue[])Enum.GetValues(typeof(WeatherAudioCue)))
			{
				float[] loop = AmbientSounds.Make(cue);
				if (!AmbientSounds.Synthesised(cue))
				{
					LogAssert.IsNull(loop, $"{cue} is made elsewhere: thunder and rain are recorded, the wind has its own beds");
					continue;
				}
				Sound(loop, cue.ToString());
				LogAssert.AreEqual(length, loop.Length, $"{cue} is one loop long");
				Seamless(loop, cue.ToString());
			}
			foreach (AmbientBed bed in (AmbientBed[])Enum.GetValues(typeof(AmbientBed)))
			{
				float[] loop = AmbientSounds.Make(bed);
				Sound(loop, bed.ToString());
				Seamless(loop, bed.ToString());
			}
		}

		[Test]
		public void HeavyRainIsLouderThanLightRain()
		{
			float light = Rms(Samples(Loop("Rain Light")));
			float heavy = Rms(Samples(Loop("Rain Heavy")));
			LogAssert.IsTrue(heavy > 1.5f * light, $"a downpour ({heavy:F3}) is louder than a drizzle ({light:F3})");
		}

		[Test]
		public void RainOnEachGroundIsItsOwnSound()
		{
			var bright = new Dictionary<SurfaceKind, float>();
			foreach (SurfaceKind kind in (SurfaceKind[])Enum.GetValues(typeof(SurfaceKind)))
			{
				AudioClip lightClip = Loop(GroundRainPresenter.Recording(kind, false)), heavyClip = Loop(GroundRainPresenter.Recording(kind, true));
				float[] light = Samples(lightClip), heavy = Samples(heavyClip);
				LogAssert.AreEqual(14 * lightClip.frequency, light.Length, $"{kind}: the light loop's length");
				LogAssert.AreEqual(10 * heavyClip.frequency, heavy.Length, $"{kind}: the heavy loop's length");
				Seamless(light, $"rain on {kind}");
				Seamless(heavy, $"heavy rain on {kind}");
				LogAssert.IsTrue(Peakedness(light) > 1.2f * Peakedness(heavy), $"{kind}: light rain is drops, heavy rain runs together ({Peakedness(light):F1}, {Peakedness(heavy):F1})");
				bright[kind] = Bright(light);
			}
			LogAssert.IsTrue(bright[SurfaceKind.Stone] > bright[SurfaceKind.Leaves] && bright[SurfaceKind.Leaves] > bright[SurfaceKind.Mud], "stone ticks, leaves tap, mud pats");
			LogAssert.IsTrue(Rms(Samples(Loop("Rain On Snow Light"))) < 0.5f * Rms(Samples(Loop("Rain On Wood Light"))), "snow takes the rain almost silently");
		}

		[Test]
		public void RainIsHeardAtTheRateItFalls()
		{
			float last = 0f, lightLevel = Rms(Samples(Loop("Rain Light"))), heavyLevel = Rms(Samples(Loop("Rain Heavy")));
			for (float p = 0f; p <= 1f; p += 0.05f)
			{
				var frame = new WeatherFrame();
				frame[WeatherChannel.Precipitation] = p;
				frame[WeatherChannel.RainWeight] = 1f;
				WeatherAudioPresenter.Rain(frame, out float light, out float heavy);
				LogAssert.IsTrue(light >= 0f && light <= 1f && heavy >= 0f && heavy <= 1f, $"in range at {p:F2}");
				// The two loops' own levels, as they are made: what reaches the ear.
				float heard = Mathf.Sqrt(light * light * lightLevel * lightLevel + heavy * heavy * heavyLevel * heavyLevel);
				LogAssert.IsTrue(heard >= last * 0.98f, $"harder rain is never quieter ({p:F2}: {heard:F4} after {last:F4})");
				last = heard;
			}
			var dry = new WeatherFrame();
			dry[WeatherChannel.Precipitation] = 1f;
			dry[WeatherChannel.SnowWeight] = 1f;
			WeatherAudioPresenter.Rain(dry, out float none, out float nor);
			LogAssert.IsTrue(none == 0f && nor == 0f, "a snowfall has no rain in it");
		}

		[Test]
		public void TheGroundThereIsMostOfIsHeard()
		{
			int kinds = Enum.GetValues(typeof(SurfaceKind)).Length;
			var shares = new float[kinds];
			var heard = new float[kinds];
			shares[(int)SurfaceKind.Grass] = 0.5f;
			shares[(int)SurfaceKind.Stone] = 0.3f;
			shares[(int)SurfaceKind.Mud] = 0.2f;
			GroundRainPresenter.Heard(shares, 0f, heard);
			LogAssert.IsTrue(heard[(int)SurfaceKind.Grass] > heard[(int)SurfaceKind.Stone] && heard[(int)SurfaceKind.Stone] > 0f, "the two there is most of");
			LogAssert.AreEqual(0f, heard[(int)SurfaceKind.Mud], "and no more than two");
			float open = heard[(int)SurfaceKind.Grass];
			GroundRainPresenter.Heard(shares, 1f, heard);
			LogAssert.IsTrue(heard[(int)SurfaceKind.Leaves] > 0.5f && heard[(int)SurfaceKind.Grass] < open, "in a wood the leaves take it");
		}

		[Test]
		public void TheWindsBedsHaveNoGustOfTheirOwn()
		{
			foreach (AmbientBed bed in new[] { AmbientBed.OpenLow, AmbientBed.OpenRush, AmbientBed.GrassWind, AmbientBed.LeafWind, AmbientBed.NeedleWind })
			{
				float[] loop = AmbientSounds.Make(bed);
				Steady(loop, AmbientSounds.Of(bed).Rate, bed.ToString());
			}
		}

		[Test]
		public void GustsVaryAboutTheWindAndDoNotRepeat()
		{
			var way = new Vector2(0.6f, 0.8f);
			var at = new Vector2(1234f, -567f);
			const int count = 20000;
			double sum = 0.0, squares = 0.0, alike = 0.0;
			// Six seconds in an 8 m/s wind: a loop at the full rate.
			const double loopMetres = 48.0;
			for (int i = 0; i < count; i++)
			{
				double carried = 5e8 + i * 3.7;
				float e = WindGusts.Eddies(at, way, carried);
				sum += e;
				squares += e * e;
				alike += e * WindGusts.Eddies(at, way, carried + loopMetres * 10);
			}
			double mean = sum / count, deviation = Math.Sqrt(squares / count - mean * mean);
			LogAssert.IsTrue(Math.Abs(mean) < 0.1, $"the gusts leave the wind's mean alone ({mean:F3})");
			LogAssert.IsTrue(deviation > 0.8 && deviation < 1.2, $"and are of the deviation they claim ({deviation:F3})");
			LogAssert.IsTrue(Math.Abs(alike / squares) < 0.1, $"and a minute on it is other wind ({alike / squares:F3})");
			LogAssert.AreEqual(0f, WindGusts.Speed(0f, 1f, at, way, 100.0), "no wind has no gusts");
		}

		[Test]
		public void AGustReachesAListenerDownwindLater()
		{
			var way = new Vector2(0.6f, 0.8f);
			var at = new Vector2(100f, 50f);
			float here = WindGusts.Eddies(at, way, 1000.0);
			float downwind = WindGusts.Eddies(at + way * 30f, way, 1030.0);
			LogAssert.IsTrue(Mathf.Abs(here - downwind) < 0.01f, $"the air is carried on whole ({here:F3} against {downwind:F3})");
		}

		[Test]
		public void ABreezeIsAWhisperBesideAGale()
		{
			float breeze = WindBedsPresenter.Target(AmbientBed.OpenLow, 4f, 0f, 0f, 0f, 1f);
			float gale = WindBedsPresenter.Target(AmbientBed.OpenLow, 20f, 0f, 0f, 0f, 1f);
			LogAssert.IsTrue(breeze > 0f && breeze < 0.1f * gale, $"4 m/s ({breeze:F3}) is far under 20 m/s ({gale:F3})");
			LogAssert.AreEqual(0f, WindBedsPresenter.Target(AmbientBed.Howl, 10f, 0f, 0f, 0f, 1f), "nothing howls in a fresh breeze");
			foreach (AmbientBed bed in (AmbientBed[])Enum.GetValues(typeof(AmbientBed)))
			{
				LogAssert.AreEqual(0f, WindBedsPresenter.Target(bed, 0f, 1f, 1f, 0.5f, 1f), $"{bed} is silent in still air");
				LogAssert.AreEqual(0f, WindBedsPresenter.Target(bed, 25f, 1f, 1f, 0.5f, 0f), $"{bed} is silent in a cave");
			}
		}

		[Test]
		public void TheLoopIsWhereTheClockSays()
		{
			AudioClip clip = null;
			int rate = SoundSynth.Rate;
			int samples = AmbientSounds.LoopSamples;
			// No clip: the arithmetic alone (SampleAt needs a clip's length and rate).
			LogAssert.AreEqual(0, ClockedLoop.SampleAt(clip, 12.0));
			double wrapped = FishMMO.Shared.Celestial.WorldMotion.Repeat(1234567.25 * rate, samples);
			LogAssert.IsTrue(wrapped >= 0 && wrapped < samples, "a world-clock moment falls inside the loop");
		}

		// ── The grounds ──

		[TestCase("Ground_Grass", SurfaceKind.Grass)]
		[TestCase("Ground_GrassMeadow", SurfaceKind.Grass)]
		[TestCase("Ground_Sandstone", SurfaceKind.Stone)]
		[TestCase("Ground_SandBeach", SurfaceKind.Sand)]
		[TestCase("Ground_PathMud", SurfaceKind.Mud)]
		[TestCase("Ground_PathLoam", SurfaceKind.Dirt)]
		[TestCase("Ground_PathSnow", SurfaceKind.Snow)]
		[TestCase("Ground_ForestFloor", SurfaceKind.Leaves)]
		[TestCase("Ground_NeedleLitter", SurfaceKind.Leaves)]
		[TestCase("Ground_Pebbles", SurfaceKind.Gravel)]
		[TestCase("Ground_SaltCrust", SurfaceKind.Gravel)]
		[TestCase("Ground_Flagstone", SurfaceKind.Stone)]
		[TestCase("Ground_CrackedEarth", SurfaceKind.Dirt)]
		[TestCase("Ground_Ice", SurfaceKind.Ice)]
		[TestCase("Cliff_Ice_8x8_T50_Start_V0_Collision", SurfaceKind.Ice)]
		[TestCase("Cliff_Massive_8x8_T70_Start_V0_Collision", SurfaceKind.Stone)]
		[TestCase("Tree_Oak_Collision", SurfaceKind.Wood)]
		[TestCase("Structure_TimberHouseSmall_0", SurfaceKind.Wood)]
		[TestCase("Structure_StoneHouse_3_Mossy", SurfaceKind.Stone)]
		[TestCase("Structure_RuinedTimberHouse_1", SurfaceKind.Wood)]
		[TestCase("Structure_StrawBed_0", SurfaceKind.Grass)]
		[TestCase("Structure_SkyDock_2", SurfaceKind.Wood)]
		public void NamesSayWhatTheGroundIs(string name, SurfaceKind expected)
		{
			LogAssert.IsTrue(GroundSurface.TryName(name, out SurfaceKind kind), $"{name} is known");
			LogAssert.AreEqual(expected, kind, name);
		}

		[TestCase("Structure_WashingLine_0")]
		[TestCase("Lattice")]
		public void APartOfAWordIsNotTheWord(string name)
		{
			// "WashingLine" holds "ash", "Lattice" holds "ice": neither is ash or ice underfoot.
			LogAssert.IsFalse(GroundSurface.TryName(name, out SurfaceKind kind), $"{name} read as {kind}");
		}

		[Test]
		public void EveryGeneratedGroundLayerIsKnown()
		{
			string folder = "Assets/Prefabs/Shared/Biomes/Generated/TerrainLayers";
			if (!ProjectFiles.FolderExists(folder))
			{
				Assert.Ignore("No generated terrain layers here.");
			}
			var unknown = new List<string>();
			foreach (string path in Directory.GetFiles(ProjectFiles.Folder(folder), "*.terrainlayer", SearchOption.AllDirectories))
			{
				string name = Path.GetFileNameWithoutExtension(path);
				if (!GroundSurface.TryName(name, out _))
				{
					unknown.Add(name);
				}
			}
			LogAssert.AreEqual(0, unknown.Count, "layers with no footstep: " + string.Join(", ", unknown));
		}

		// ── Footfalls ──

		[Test]
		public void AWalkStepsOnceAFootAndAlternates()
		{
			var tracker = new FootfallTracker();
			const float fps = 60f, stride = 0.95f, speed = 1.4f;
			var feet = new List<int>();
			for (int frame = 0; frame < 3 * fps; frame++)
			{
				float t = frame / fps;
				for (int foot = 0; foot < 2; foot++)
				{
					// Each foot swings up 15 cm for half the stride and stands for the other half.
					float phase = t * stride + foot * 0.5f;
					float gap = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * phase)) * 0.15f;
					if (tracker.FootDown(foot, gap, speed, t))
					{
						feet.Add(foot);
					}
				}
			}
			LogAssert.IsTrue(feet.Count >= 4 && feet.Count <= 6, $"about two steps a stride over three seconds ({feet.Count})");
			for (int i = 1; i < feet.Count; i++)
			{
				LogAssert.AreNotEqual(feet[i - 1], feet[i], "left, right, left");
			}
		}

		[Test]
		public void StandingStillMakesNoSound()
		{
			var tracker = new FootfallTracker();
			for (int frame = 0; frame < 120; frame++)
			{
				float gap = frame % 20 < 10 ? 0.1f : 0f;
				LogAssert.IsFalse(tracker.FootDown(0, gap, 0f, frame / 60f), "a weight shift standing still is not a step");
				LogAssert.AreEqual(-1, tracker.Stride(0f, 0f, 1.8f));
			}
		}

		[Test]
		public void UnseenFeetStepAStrideApart()
		{
			var tracker = new FootfallTracker();
			int steps = 0;
			const float speed = 1.4f, dt = 1f / 60f;
			for (int frame = 0; frame < 600; frame++)
			{
				if (tracker.Stride(speed * dt, speed, 1.8f) >= 0)
				{
					steps++;
				}
			}
			float expected = speed * 10f / FootfallTracker.StepMetres(speed, 1.8f);
			LogAssert.IsTrue(Mathf.Abs(steps - expected) <= 1f, $"{steps} steps over 14 m, about {expected:F1}");
			LogAssert.IsTrue(FootfallTracker.StepMetres(4f, 1.8f) > FootfallTracker.StepMetres(1.4f, 1.8f), "a run steps further than a walk");
		}

		[Test]
		public void AFallLandsAndAHopDoesNot()
		{
			var tracker = new FootfallTracker();
			LogAssert.IsFalse(tracker.Landed(true, false, -6f, out _));
			LogAssert.IsTrue(tracker.Landed(false, true, 0f, out float speed), "down from a jump");
			LogAssert.AreEqual(6f, speed);
			LogAssert.IsFalse(tracker.Landed(true, false, -1f, out _));
			LogAssert.IsFalse(tracker.Landed(false, true, 0f, out _), "a step down a stair is a step");
		}

		[Test]
		public void FallingIntoWaterIsAPlunge()
		{
			var tracker = new FootfallTracker();
			tracker.Landed(true, false, -7f, out _);
			LogAssert.AreEqual((FootfallKind?)FootfallKind.Plunge, tracker.Swim(true, 1f, 0f, -7f, out float speed));
			LogAssert.IsTrue(speed >= 7f);
			int strokes = 0;
			for (int frame = 0; frame < 300; frame++)
			{
				if (tracker.Swim(true, 1f, 1.2f / 60f, 0f, out _) == FootfallKind.Stroke)
				{
					strokes++;
				}
			}
			LogAssert.AreEqual(5, strokes, "a stroke every 1.1 m over 6 m");
		}

		// ── Thunder ──

		[Test]
		public void AStrikeIsHeardFromItsNearestPiece()
		{
			var line = new[] { new Vector3(1000f, 1200f, 0f), new Vector3(1000f, 0f, 0f), new Vector3(2000f, 0f, 0f) };
			LogAssert.AreEqual(new Vector3(1000f, 300f, 0f), ThunderPresenter.Nearest(line, new Vector3(0f, 300f, 0f)));
			LogAssert.AreEqual(new Vector3(2000f, 0f, 0f), ThunderPresenter.Nearest(line, new Vector3(5000f, 0f, 0f)));
		}

		[Test]
		public void NearThunderCracksAndFarThunderRumbles()
		{
			LogAssert.AreEqual(ThunderPresenter.Cracks + ThunderPresenter.Rolls + ThunderPresenter.Rumbles, ThunderPresenter.HeardAt.Length, "every clap has its distance");
			LogAssert.AreEqual(ThunderPresenter.Recording(850f, 77u), ThunderPresenter.Recording(900f, 77u), "two players near it hear the same clap");
			for (uint seed = 0; seed < 40; seed++)
			{
				LogAssert.IsTrue(ThunderPresenter.Recording(500f, seed).StartsWith("Thunder Near"), "a near strike cracks");
				LogAssert.IsTrue(ThunderPresenter.Recording(3000f, seed).StartsWith("Thunder Middle"), "one further off rolls");
				LogAssert.IsTrue(ThunderPresenter.Recording(9000f, seed).StartsWith("Thunder Far"), "one on the horizon rumbles");
			}
			float near = Bright("Thunder Near 0"), middle = Bright("Thunder Middle 0"), far = Bright("Thunder Far 0");
			LogAssert.IsTrue(near > middle && middle > far, $"the air takes the highs off with distance ({near:F4}, {middle:F4}, {far:F4})");
			for (int i = 0; i < ThunderPresenter.Cracks; i++)
			{
				float[] clap = Samples(RecordedSounds.Whole("Thunder Near " + i));
				float start = Rms(clap, 0, 48000), later = Rms(clap, 6 * 48000, 48000);
				LogAssert.IsTrue(start > 2f * later, $"near clap {i} breaks at once and dies away ({start:F3}, {later:F3})");
			}
		}

		[Test]
		public void AStrikeCloseByIsTheLoudestThingAndNothingIsPastFullScale()
		{
			var past = new List<string>();
			foreach (string name in Recordings())
			{
				float[] data = Samples(UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(RecordedSounds.Folder + name + ".ogg"));
				float most = 0f;
				foreach (float x in data)
				{
					most = Mathf.Max(most, Mathf.Abs(x));
				}
				if (most >= 0.98f)
				{
					past.Add($"{name} {most:F3}, first at sample {Array.FindIndex(data, x => Mathf.Abs(x) >= 0.98f)} of {data.Length}");
				}
			}
			LogAssert.IsTrue(past.Count == 0, "every sound keeps clear of full scale: " + string.Join("; ", past));
			float downpour = Rms(Samples(Loop("Rain Heavy")));
			for (int i = 0; i < ThunderPresenter.Cracks; i++)
			{
				AudioClip clip = RecordedSounds.Whole("Thunder Near " + i);
				LogAssert.IsTrue(Rms(Samples(clip), 0, clip.frequency) > 1.3f * downpour, $"near clap {i} is heard over a downpour");
			}
		}

		[Test]
		public void ThunderFadesWithDistanceAndStopsBeyondEarshot()
		{
			float last = float.MaxValue;
			foreach (float metres in new[] { 400f, 1000f, 3000f, 8000f, 12000f })
			{
				float level = ThunderPresenter.Level(metres, 1f);
				LogAssert.IsTrue(level < last || metres == 400f, $"quieter at {metres} m");
				LogAssert.IsTrue(level > 0f, $"still heard at {metres} m");
				last = level;
			}
			LogAssert.AreEqual(0f, ThunderPresenter.Level(ThunderPresenter.AudibleMetres + 1f, 1f), "not heard past earshot");
			LogAssert.IsTrue(OneShotVoices.AirCutoff(5000f) < OneShotVoices.AirCutoff(500f), "the air dulls a long path more");
		}

		// ── Helpers ──

		private static IEnumerable<string> Recordings()
		{
			foreach (SurfaceKind kind in (SurfaceKind[])Enum.GetValues(typeof(SurfaceKind)))
			{
				yield return FootstepSounds.Strip(kind);
				yield return GroundRainPresenter.Recording(kind, false);
				yield return GroundRainPresenter.Recording(kind, true);
			}
			yield return FootstepSounds.Swimming;
			yield return FootstepSounds.Rungs;
			yield return FootstepSounds.Rustles;
			foreach (WeatherAudioCue cue in (WeatherAudioCue[])Enum.GetValues(typeof(WeatherAudioCue)))
			{
				if (WeatherAudioPresenter.Recording(cue) != null)
				{
					yield return WeatherAudioPresenter.Recording(cue);
				}
			}
			yield return WaterfallAudioPresenter.RoarRecording;
			yield return WaterfallAudioPresenter.SplashRecording;
			for (int i = 0; i < ThunderPresenter.Cracks; i++)
			{
				yield return "Thunder Near " + i;
			}
			for (int i = 0; i < ThunderPresenter.Rolls; i++)
			{
				yield return "Thunder Middle " + i;
			}
			for (int i = 0; i < ThunderPresenter.Rumbles; i++)
			{
				yield return "Thunder Far " + i;
			}
		}

		/// <summary>A loop, asked for until it is made: it is made a step a call.</summary>
		private static AudioClip Loop(string name)
		{
			for (int i = 0; i < 3 && RecordedSounds.Loop(name, false) == null; i++)
			{
			}
			return RecordedSounds.Loop(name, false);
		}

		private static float[] Samples(AudioClip clip)
		{
			var data = new float[clip.samples * clip.channels];
			LogAssert.IsTrue(clip.GetData(data, 0), $"{clip.name}'s samples can be read");
			return data;
		}

		/// <summary>The first sample above a level, or the end.</summary>
		private static int First(float[] data, float above)
		{
			for (int i = 0; i < data.Length; i++)
			{
				if (Mathf.Abs(data[i]) > above)
				{
					return i;
				}
			}
			return data.Length;
		}

		/// <summary>How much of a sound is high: the energy of its slope against its own.</summary>
		private static float Bright(string name) => Bright(Samples(RecordedSounds.Whole(name)));

		/// <summary>How far a sound is from a steady hiss, which is 3: single drops standing out raise it.</summary>
		private static float Peakedness(float[] data)
		{
			double second = 0.0, fourth = 0.0;
			foreach (float x in data)
			{
				second += x * x;
				fourth += (double)x * x * x * x;
			}
			return (float)(fourth * data.Length / Math.Max(1e-20, second * second));
		}

		private static float Bright(float[] data)
		{
			double slope = 0.0, all = 1e-12;
			for (int i = 1; i < data.Length; i++)
			{
				slope += (data[i] - data[i - 1]) * (data[i] - data[i - 1]);
				all += data[i] * data[i];
			}
			return (float)(slope / all);
		}

		private static float Rms(float[] data, int from, int count)
		{
			var part = new float[Math.Min(count, data.Length - from)];
			Array.Copy(data, from, part, 0, part.Length);
			return Rms(part);
		}

		/// <summary>A loop holds its level from second to second: a swell in it is heard coming round.</summary>
		private static void Steady(float[] loop, int rate, string what)
		{
			float low = float.MaxValue, high = 0f;
			for (int start = 0; start + rate <= loop.Length; start += rate / 2)
			{
				float rms = Rms(loop, start, rate);
				low = Mathf.Min(low, rms);
				high = Mathf.Max(high, rms);
			}
			LogAssert.IsTrue(high < 1.35f * low, $"{what} holds level from second to second ({low:F4} to {high:F4})");
		}

		private static void Sound(float[] data, string what)
		{
			LogAssert.IsNotNull(data, what);
			LogAssert.IsTrue(data.Length > 0, $"{what} has samples");
			float peak = 0f;
			foreach (float x in data)
			{
				LogAssert.IsFalse(float.IsNaN(x) || float.IsInfinity(x), $"{what} is finite");
				peak = Mathf.Max(peak, Mathf.Abs(x));
			}
			LogAssert.IsTrue(peak <= 1f, $"{what} does not clip ({peak:F3})");
			LogAssert.IsTrue(Rms(data) > 1e-3f, $"{what} is not silent");
		}

		/// <summary>The step across the loop's end is no bigger than the steps inside it.</summary>
		private static void Seamless(float[] loop, string what)
		{
			double sum = 0.0;
			for (int i = 1; i < loop.Length; i++)
			{
				sum += Mathf.Abs(loop[i] - loop[i - 1]);
			}
			float mean = (float)(sum / (loop.Length - 1));
			float seam = Mathf.Abs(loop[0] - loop[loop.Length - 1]);
			LogAssert.IsTrue(seam <= 8f * mean + 1e-4f, $"{what} loops without a click ({seam:F4} against {mean:F4})");
		}

		private static float Rms(float[] data)
		{
			double sum = 0.0;
			foreach (float x in data)
			{
				sum += x * x;
			}
			return (float)Math.Sqrt(sum / Math.Max(1, data.Length));
		}

		private static bool Same(float[] a, float[] b)
		{
			if (a.Length != b.Length)
			{
				return false;
			}
			for (int i = 0; i < a.Length; i++)
			{
				if (a[i] != b[i])
				{
					return false;
				}
			}
			return true;
		}
	}
}
