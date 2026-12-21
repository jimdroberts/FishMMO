using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// The weather and clock values through the serializer the network actually uses, and the web
	/// player's graphics API.
	/// </summary>
	/// <remarks>
	/// Every field the server fills must arrive: a storm cell missing its death tick lives forever
	/// on the client, and a clock anchor that loses precision moves the sun.
	/// </remarks>
	[TestFixture]
	public class WeatherWireTests
	{
		private static T RoundTrip<T>(T value) => FishMMO.UnitTests.Harness.WireRoundTrip.RoundTrip(value);

		private static StormCell Cell(ushort id)
		{
			return new StormCell
			{
				ID = id,
				Kind = StormKind.TropicalCyclone,
				Shape = StormCellShape.Eyewall,
				ExtentMeters = 320f,
				Seed = 4000000000u,
				OriginX = 1234.5f,
				OriginZ = -678.25f,
				VelocityX = 3.5f,
				VelocityZ = -1.25f,
				RadiusMeters = 450f,
				PeakIntensity = 0.85f,
				MeanderMeters = 120f,
				MotionSeconds = 1000.25,
				BirthSeconds = 1000.25,
				MatureSeconds = 4000.25,
				DecaySeconds = 40000.25,
				DeathSeconds = 50000.25,
			};
		}

		private static AirOffsetEntry Air()
		{
			return new AirOffsetEntry
			{
				From = new AirOffsets { Temperature = -3.5f, Humidity = 0.1f, Pressure = -0.2f, Instability = 0.05f, Wind = 1.5f, Gravity = -0.25f },
				To = new AirOffsets { Temperature = 12.25f, Humidity = -0.4f, Pressure = 0.6f, Instability = -0.3f, Wind = -4f, Gravity = 2f },
				StartSeconds = 10.5,
				EndSeconds = 910.75,
			};
		}

		[Test]
		public void AStormCellArrivesIntact()
		{
			// A storm cell missing its death tick lives forever on the client.
			LogAssert.AreEqual(Cell(9), RoundTrip(Cell(9)));
			LogAssert.AreEqual(Cell((ushort)(StormSchedule.FirstID + 7)), RoundTrip(Cell((ushort)(StormSchedule.FirstID + 7))));
		}

		[Test]
		public void TheAirArrivesIntact()
		{
			LogAssert.AreEqual(Air(), RoundTrip(Air()));
		}

		[Test]
		public void TheClockAnchorKeepsFullPrecision()
		{
			var anchor = new WorldClockAnchor { Tick = 4000000000u, WorldSeconds = 1234567890.123456789, Verified = true, Rate = 1.0 };
			LogAssert.AreEqual(anchor, RoundTrip(anchor), "WorldSeconds must travel as a double, bit for bit");
			var previous = new WorldClockAnchor { Tick = 3999999999u, WorldSeconds = 1234567889.987654321 };
			LogAssert.AreEqual(previous, RoundTrip(previous));
		}

		[Test]
		public void TheWebPlayerIsWebGPUOnly()
		{
			// The web player is WebGPU only: no WebGL 2 fallback. A browser without
			// WebGPU is not a supported client, so the build carries no GLES 3 player for it.
			GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL);
			LogAssert.IsFalse(PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.WebGL), "the list is explicit, not automatic");
			LogAssert.AreEqual(1, apis.Length, $"WebGPU is the web player's only graphics API: {string.Join(", ", apis)}");
			LogAssert.AreEqual(GraphicsDeviceType.WebGPU, apis[0]);
			LogAssert.IsTrue(System.Array.IndexOf(apis, GraphicsDeviceType.OpenGLES3) < 0, "no WebGL 2 fallback");
		}
	}
}
