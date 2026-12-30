using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Weather;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>Snow lies on ground that can hold it and lets go of the steep: one rule for the terrain, the grass and the camera.</summary>
	[TestFixture]
	public class SnowSlopeTests
	{
		private const string Include = "Assets/FishMMO/Shaders/Surface/FishSnowSlope.hlsl";
		private const string Surface = "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl";
		private const string Grass = "Assets/FishMMO/Modules/Terrain/Shaders/FishGrassBlades.compute";

		private static float Up(float degrees) => Mathf.Cos(degrees * Mathf.Deg2Rad);

		private static float Define(string name)
		{
			Match match = Regex.Match(ProjectFiles.ReadAllText(Include), @"#define\s+" + name + @"\s+([0-9.]+)");
			Assert.IsTrue(match.Success, $"{name} is gone from {Include}");
			return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
		}

		[Test]
		public void TheShaderAndTheCSharp_ShareTheSlopes()
		{
			Assert.AreEqual(SnowSlopeShape.LiftFull, Define("FISH_SNOW_LIFT_FULL"), 1e-6f);
			Assert.AreEqual(SnowSlopeShape.LiftBare, Define("FISH_SNOW_LIFT_BARE"), 1e-6f);
		}

		[Test]
		public void Snow_StandsWholeOnWalkableGroundAndNotAtAllOnACrag()
		{
			Assert.AreEqual(1f, SnowSlopeShape.LiftHold(Up(0f)));
			Assert.AreEqual(1f, SnowSlopeShape.LiftHold(Up(25f)), "a hillside");
			Assert.AreEqual(0f, SnowSlopeShape.LiftHold(Up(51f)), "a crag");
			Assert.AreEqual(0f, SnowSlopeShape.LiftHold(Up(90f)), "a wall");
			Assert.AreEqual(0f, SnowSlopeShape.LiftHold(-1f), "the underside of an overhang");
			float before = 1f;
			for (float degrees = 25f; degrees <= 52f; degrees += 1f)
			{
				float hold = SnowSlopeShape.LiftHold(Up(degrees));
				Assert.LessOrEqual(hold, before, $"never more at {degrees}° than on gentler ground");
				before = hold;
			}
		}

		[Test]
		public void PaintedSnow_LetsGoWhereFallenSnowDoes_AndIceClings()
		{
			Assert.AreEqual(1f, SnowSlopeShape.PaintHold(30f));
			Assert.AreEqual(0f, SnowSlopeShape.PaintHold(50f));
			Assert.AreEqual(0f, SnowSlopeShape.LiftHold(Up(SnowSlopeShape.PaintBare)), 1e-2f, "nothing stands where nothing is painted");
			Assert.IsTrue(SnowSlopeShape.Sheds("Ground_SnowKatabatic") && SnowSlopeShape.Sheds("Ground_FrostSurfaceHoar"));
			Assert.IsFalse(SnowSlopeShape.Sheds("Ground_IceBlueField") || SnowSlopeShape.Sheds("Ground_PathSnow") || SnowSlopeShape.Sheds(null));
		}

		[Test]
		public void ADeeperCover_ClingsToSteeperGround()
		{
			float dust = Define("FISH_SNOW_DUST_UP"), deep = Define("FISH_SNOW_DEEP_UP"), pack = Define("FISH_SNOW_PACK_UP");
			Assert.Greater(dust, deep, "a dusting lets go first");
			Assert.Greater(pack, 0f, "the high pack clings longest");
			Assert.Less(deep - pack, SnowSlopeShape.LiftBare, "where the deepest snow stands over the ground, the ground is white");
		}

		[Test]
		public void TheTerrainAndTheGrass_AskTheSameRule()
		{
			Assert.IsTrue(ProjectFiles.ReadAllText(Surface).Contains("FishSnowLiftHold("), "the terrain's lift");
			Assert.IsTrue(ProjectFiles.ReadAllText(Grass).Contains("FishSnowLiftHold("), "what the grass is buried under");
		}
	}
}
