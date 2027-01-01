using NUnit.Framework;
using UnityEngine;
using FishMMO.Client;
using FishMMO.Shared.Weather;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>Where snow falls on what moves: under the open sky of a snowing place, and nowhere else.</summary>
	[TestFixture]
	public class SnowfallOnMoversTests
	{
		private GameObject mover;
		private SkyOcclusionMap roofs;
		private int asked;
		private float falling;

		[SetUp]
		public void SetUp()
		{
			mover = new GameObject("Mover");
			CarriedSnow.Begin(mover.transform);
			roofs = new SkyOcclusionMap();
			asked = 0;
			falling = 1f;
		}

		[TearDown]
		public void TearDown()
		{
			roofs.Dispose();
			Object.DestroyImmediate(mover);
			CarriedSnow.Tick(1f, null);
		}

		private SnowfallOnMovers Weather() => new SnowfallOnMovers(_ =>
		{
			asked++;
			return falling;
		});

		private float After(SnowfallOnMovers snow, float seconds, bool known = true)
		{
			for (float t = 0f; t < seconds; t += 0.1f)
			{
				snow.Update(0.1f, known, default, roofs);
			}
			return mover.GetComponent<CarriedSnow>().Amount;
		}

		[Test]
		public void SnowGathersOutside_GoesUnderARoof_AndWhenItStops()
		{
			roofs.Allocate(16, 2f);
			var heights = new float[16 * 16];
			for (int i = 0; i < heights.Length; i++)
			{
				// A roof over the east half, open ground to the west.
				heights[i] = i % 16 >= 8 ? 6f : 0f;
			}
			roofs.Publish(heights, Vector2.zero);
			SnowfallOnMovers snow = Weather();
			mover.transform.position = new Vector3(-6f, 0f, 0f);
			float outside = After(snow, 60f);
			Assert.That(outside, Is.InRange(0.36f, 0.41f));
			mover.transform.position = new Vector3(6f, 0f, 0f);
			float inside = After(snow, 6f);
			Assert.That(inside, Is.LessThan(outside).And.GreaterThan(0.2f), "gradually, not at the door");
			Assert.AreEqual(0f, After(snow, 60f), "none is left indoors");
			mover.transform.position = new Vector3(-6f, 0f, 0f);
			Assert.Greater(After(snow, 20f), 0.05f);
			falling = 0f;
			Assert.AreEqual(0f, After(snow, 60f), "it stopped snowing; what lies on the ground puts none on");
			Assert.Less(asked, 80, "one reading serves a place for a few seconds");
		}

		[Test]
		public void WithNoWeatherKnown_NothingFalls()
		{
			Assert.AreEqual(0f, After(Weather(), 30f, known: false));
			Assert.AreEqual(0, asked);
		}

		[Test]
		public void OnlySnowCounts_AndShelterKeepsItOff()
		{
			WeatherFrame frame = WeatherFrame.Clear;
			frame[WeatherChannel.Precipitation] = 1f;
			frame[WeatherChannel.RainWeight] = 1f;
			frame.DeriveSurfaceRates();
			Assert.AreEqual(0f, SnowfallOnMovers.Falls(frame, 0f), "rain");
			frame = WeatherFrame.Clear;
			frame[WeatherChannel.Precipitation] = 0.8f;
			frame[WeatherChannel.SnowWeight] = 1f;
			frame.DeriveSurfaceRates();
			Assert.AreEqual(0.8f, SnowfallOnMovers.Falls(frame, 0f), 1e-4f, "snow");
			Assert.AreEqual(0f, SnowfallOnMovers.Falls(frame, 1f), "sheltered");
		}
	}
}
