using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Weather;

namespace FishMMO.UnitTests.WorldDesign
{
	/// <summary>
	/// The lakes' cell index in <see cref="SceneWaterBodies"/>: asking only the lakes of a point's cell answers exactly as asking
	/// every lake, whatever the reach, height, overlap or tie between two lakes at one level.
	/// </summary>
	[TestFixture]
	public class LakeIndexTests
	{
		private GameObject host;
		private SceneHydrology hydrology;
		private SceneWaterBodies indexed;
		private SceneWaterBodies everyLake;

		[TearDown]
		public void TearDown()
		{
			if (indexed != null)
			{
				SurfaceWater.Unregister(indexed);
			}
			if (everyLake != null)
			{
				SurfaceWater.Unregister(everyLake);
			}
			Object.DestroyImmediate(host);
			Object.DestroyImmediate(hydrology);
		}

		private void Make(System.Random random, int lakeCount, bool addSea)
		{
			hydrology = ScriptableObject.CreateInstance<SceneHydrology>();
			for (int l = 0; l < lakeCount; l++)
			{
				int width = random.Next(1, 40), height = random.Next(1, 40);
				float cell = random.Next(0, 3) == 0 ? 2f : 4f;
				var origin = new Vector2((float)(random.NextDouble() * 600.0 - 300.0), (float)(random.NextDouble() * 600.0 - 300.0));
				var lake = new SceneHydrology.Lake
				{
					Id = l,
					// Few levels, so lakes tie, and a tie's lava says which answered.
					Level = random.Next(0, 4) * 2f,
					Lava = random.Next(0, 3) == 0,
					Floor = random.Next(0, 2) == 0 ? float.NegativeInfinity : random.Next(-6, 2),
					MaskOrigin = origin,
					MaskCell = cell,
					MaskWidth = width,
					MaskHeight = height,
					// Bounds as generated: round the mask, sometimes a little loose.
					Bounds = new Rect(origin.x - random.Next(0, 3), origin.y - random.Next(0, 3), width * cell + random.Next(0, 3), height * cell + random.Next(0, 3)),
				};
				lake.Mask = new byte[(width * height + 7) / 8];
				for (int bit = 0; bit < width * height; bit++)
				{
					if (random.Next(0, 4) != 0)
					{
						lake.Mask[bit >> 3] |= (byte)(1 << (bit & 7));
					}
				}
				hydrology.Lakes.Add(lake);
			}
			if (addSea)
			{
				// Wider than the index takes: every lake is asked again.
				hydrology.Lakes.Add(new SceneHydrology.Lake { Id = lakeCount, Level = 1f, Bounds = new Rect(-20000f, -20000f, 40000f, 40000f), MaskOrigin = new Vector2(-20000f, -20000f), MaskCell = 4000f, MaskWidth = 10, MaskHeight = 10, Mask = new byte[] { 0xFF, 0xFF, 0x0F, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } });
			}
			host = new GameObject("Lake Index Test");
			indexed = host.AddComponent<SceneWaterBodies>();
			indexed.Hydrology = hydrology;
			indexed.Build();
			everyLake = host.AddComponent<SceneWaterBodies>();
			everyLake.Hydrology = hydrology;
			everyLake.Build();
			everyLake.ForgetLakeIndex();
		}

		[Test]
		public void Indexed_AnswersAsEveryLakeAsked([Values(1, 2, 3)] int seed)
		{
			var random = new System.Random(seed);
			Make(random, 60, false);
			Assert.IsTrue(indexed.LakesIndexed, "the index is built");
			Assert.IsFalse(everyLake.LakesIndexed);
			Compare(random, 40000);
		}

		[Test]
		public void TooWideALake_AsksEveryLake_AndStillAnswersTheSame()
		{
			var random = new System.Random(7);
			Make(random, 20, true);
			Assert.IsFalse(indexed.LakesIndexed, "a sea-sized lake leaves the lakes unindexed");
			Compare(random, 5000);
		}

		[Test]
		public void ALakeAddedWithoutABuild_IsStillAsked()
		{
			var random = new System.Random(11);
			Make(random, 10, false);
			hydrology.Lakes.Add(new SceneHydrology.Lake { Id = 99, Level = 50f, Bounds = new Rect(0f, 0f, 8f, 8f), MaskOrigin = Vector2.zero, MaskCell = 4f, MaskWidth = 2, MaskHeight = 2, Mask = new byte[] { 0x0F } });
			Assert.IsFalse(indexed.LakesIndexed, "the count no longer matches the index");
			Assert.IsTrue(indexed.TryGetSurface(4f, 4f, out float level));
			Assert.AreEqual(50f, level);
		}

		private void Compare(System.Random random, int points)
		{
			float[] reaches = { 0f, 0.5f, 1.3f, SceneWaterBodies.MaxReachMetres, 5f };
			int wet = 0;
			for (int i = 0; i < points; i++)
			{
				float x = (float)(random.NextDouble() * 760.0 - 380.0), z = (float)(random.NextDouble() * 760.0 - 380.0);
				if (random.Next(0, 4) == 0)
				{
					// On an index cell's edge.
					x = Mathf.Round(x / 32f) * 32f;
				}
				float reach = reaches[random.Next(0, reaches.Length)];
				bool a = indexed.TryGetSurfaceNear(x, z, reach, out float levelA, out bool lavaA);
				bool b = everyLake.TryGetSurfaceNear(x, z, reach, out float levelB, out bool lavaB);
				Assert.AreEqual(b, a, $"found at {x},{z} reach {reach}");
				Assert.AreEqual(levelB, levelA, $"level at {x},{z} reach {reach}");
				Assert.AreEqual(lavaB, lavaA, $"lava at {x},{z} reach {reach}");
				float y = random.Next(-8, 10);
				a = indexed.TryGetSurface(x, y, z, out levelA, out lavaA);
				b = everyLake.TryGetSurface(x, y, z, out levelB, out lavaB);
				Assert.AreEqual(b, a, $"found at {x},{y},{z}");
				Assert.AreEqual(levelB, levelA, $"level at {x},{y},{z}");
				Assert.AreEqual(lavaB, lavaA, $"lava at {x},{y},{z}");
				if (b)
				{
					wet++;
				}
			}
			Assert.Greater(wet, points / 20, "enough points were in a lake to compare");
		}
	}
}
