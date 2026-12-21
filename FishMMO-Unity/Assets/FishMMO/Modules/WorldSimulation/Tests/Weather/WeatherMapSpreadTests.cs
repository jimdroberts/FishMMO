using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Client;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// The storms' map where no compute kernel runs (the web client): drawn a few rows a frame, and only ever shown whole.
	/// </summary>
	[TestFixture]
	public class WeatherMapSpreadTests
	{
		private const double TickDelta = 1.0 / 30.0;
		private const float Frame = 1f / 60f;
		private bool compute;

		[SetUp]
		public void SetUp()
		{
			compute = FishCloudsFeature.AllowCompute;
			FishCloudsFeature.AllowCompute = false;
			WeatherMap.SetCellAirScene(null, default);
		}

		[TearDown]
		public void TearDown()
		{
			FishCloudsFeature.AllowCompute = compute;
		}

		private static WeatherSample StormyAir()
		{
			PlanetAir planet = PlanetAir.Earthlike;
			var air = new WeatherAir { Humidity = 0.75f, Pressure = -0.4f, Instability = 0.5f, Wind = new Vector2(4f, 3f), LocalTime01 = 0.6f };
			AirColumn column = AirColumn.Of(planet, 293f, air.Humidity, air.Pressure, air.Instability);
			return new WeatherSample { Planet = planet, OpenAir = air, Air = air, OpenColumn = column, Column = column, Temperature = 0.6f };
		}

		private static StormCell Cell(ushort id, StormKind kind, Vector2 at, float radius, float extent)
		{
			return new StormCell
			{
				ID = id, Kind = kind, Shape = StormPhysics.ShapeOf(kind), OriginX = at.x, OriginZ = at.y,
				VelocityX = 9f, VelocityZ = 5f, MotionSeconds = 10 * TickDelta,
				RadiusMeters = radius, ExtentMeters = extent, PeakIntensity = 1f,
				DecaySeconds = 1000000 * TickDelta, DeathSeconds = 1000001 * TickDelta,
			};
		}

		private static WeatherTimeline Storms()
		{
			var timeline = new WeatherTimeline { SceneMode = WeatherSceneMode.Own, TickDelta = TickDelta, LatitudeDegrees = 35f };
			timeline.Cells.Add(Cell(1, StormKind.Supercell, new Vector2(1500f, -800f), 4000f, 4000f));
			timeline.Cells.Add(Cell(2, StormKind.Supercell, new Vector2(-21000f, 14000f), 5000f, 5000f));
			return timeline;
		}

		private static ushort[] Raw(Texture texture) => ((Texture2D)texture).GetRawTextureData<ushort>().ToArray();

		private static int Finish(WeatherMap map, WeatherTimeline timeline, Vector3 viewer, uint tick, int most = 20000)
		{
			int frames = 0;
			do
			{
				map.Update(timeline, viewer, tick, StormyAir(), Frame, 1e6f);
				frames++;
			}
			while (map.Building && frames < most);
			LogAssert.IsTrue(frames < most, "the build finishes");
			return frames;
		}

		[Test]
		public void AMapDrawnOverManyFramesIsTheMapDrawnAtOnce()
		{
			WeatherTimeline timeline = Storms();
			var whole = new WeatherMap();
			var spread = new WeatherMap();
			try
			{
				var watch = Stopwatch.StartNew();
				whole.Build(timeline, Vector3.zero, 10, StormyAir());
				double ms = watch.Elapsed.TotalMilliseconds;
				LogAssert.IsFalse(whole.Building, "asked for whole, it is drawn whole");
				int frames = Finish(spread, timeline, Vector3.zero, 10);
				TestContext.WriteLine($"[WeatherMap] both cascades at once {ms:0.0} ms, spread over {frames} frames");
				LogAssert.IsTrue(frames > 3, $"over several frames: {frames}");
				CollectionAssert.AreEqual(Raw(whole.Texture), Raw(spread.Texture), "the fine map");
				CollectionAssert.AreEqual(Raw(whole.FarTexture), Raw(spread.FarTexture), "the coarse map");
				LogAssert.AreEqual(whole.Area, spread.Area, "in the same place");
				LogAssert.AreEqual(whole.FarArea, spread.FarArea, "and the coarse one");
				LogAssert.IsTrue(whole.StormExtremes.Any, "the storms have cloud");
				LogAssert.AreEqual(whole.StormExtremes, spread.StormExtremes, "reaching as high and as low");

				// And it is the storms' own cloud, texel by texel, as one point asked for alone answers.
				var alone = new StormFrames(StormyAir());
				ushort[] far = Raw(spread.FarTexture);
				float texel = WeatherMap.FarSizeMeters / WeatherMap.FarResolution;
				int cloudy = 0;
				for (int y = 3; y < WeatherMap.FarResolution; y += 13)
				{
					for (int x = 3; x < WeatherMap.FarResolution; x += 13)
					{
						Vector2 corner = spread.FarArea.min;
						var p = new Vector3(corner.x + (x + 0.5f) * texel, 0f, corner.y + (y + 0.5f) * texel);
						Color expected = WeatherMap.Sample(timeline, alone, p, 10);
						int i = (y * WeatherMap.FarResolution + x) * 4;
						LogAssert.IsTrue(Mathf.Abs(expected.g - Mathf.HalfToFloat(far[i + 1])) < 1e-3f, $"anvil at {x}, {y}");
						cloudy += expected.g > 0f ? 1 : 0;
					}
				}
				LogAssert.IsTrue(cloudy > 10, $"and there was an anvil to compare: {cloudy}");
			}
			finally
			{
				whole.Dispose();
				spread.Dispose();
			}
		}

		[Test]
		public void TheSkyReadsTheLastWholeMapUntilTheNextIsDone()
		{
			WeatherTimeline timeline = Storms();
			var map = new WeatherMap();
			try
			{
				map.Build(timeline, Vector3.zero, 10, StormyAir());
				Texture shown = map.FarTexture;
				ushort[] before = Raw(shown);
				Rect area = map.FarArea;

				timeline.Cells.Add(Cell(3, StormKind.Supercell, new Vector2(9000f, 26000f), 5000f, 5000f));
				int held = 0;
				for (int frame = 0; frame < 20000; frame++)
				{
					map.Update(timeline, new Vector3(900f, 0f, 0f), 400, StormyAir(), Frame, 1e6f);
					if (map.FarTexture != shown)
					{
						break;
					}
					held++;
					if (held == 3)
					{
						CollectionAssert.AreEqual(before, Raw(map.FarTexture), "what is shown is not drawn over");
						LogAssert.AreEqual(area, map.FarArea, "nor moved");
					}
				}
				LogAssert.IsTrue(held >= 3, $"the old map stays up meanwhile: {held} frames");
				LogAssert.IsTrue(map.FarTexture != shown, "and then the new one replaces it");
				CollectionAssert.AreNotEqual(before, Raw(map.FarTexture), "with the new storm on it");

				// Storms gone: the rows they were on are cleared, in both pairs of textures.
				timeline.Cells.Clear();
				for (int turn = 0; turn < 2; turn++)
				{
					map.Invalidate();
					Finish(map, timeline, Vector3.zero, 900);
					CollectionAssert.AreEqual(new ushort[before.Length], Raw(map.FarTexture), $"no storms, nothing on it: {turn}");
				}
				LogAssert.IsFalse(map.StormExtremes.Any, "and no cloud of theirs anywhere");
			}
			finally
			{
				map.Dispose();
			}
		}

		[Test]
		public void StormsThatChangeEveryFrameDoNotKeepAMapFromBeingFinished()
		{
			WeatherTimeline timeline = Storms();
			var map = new WeatherMap();
			try
			{
				map.Build(timeline, Vector3.zero, 10, StormyAir());
				Texture shown = map.FarTexture;
				int frame = 0;
				for (; frame < 20000 && map.FarTexture == shown; frame++)
				{
					StormCell cell = timeline.Cells[0];
					cell.OriginX += 1f;
					timeline.Cells[0] = cell;
					map.Update(timeline, Vector3.zero, (uint)(10 + frame), StormyAir(), Frame, 0.35f);
				}
				LogAssert.IsTrue(map.FarTexture != shown, $"finished after {frame} frames");
			}
			finally
			{
				map.Dispose();
			}
		}
	}
}
