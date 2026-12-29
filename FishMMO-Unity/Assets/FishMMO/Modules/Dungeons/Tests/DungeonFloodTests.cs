using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Weather;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Flooded dungeons and other still water: it stands in the rooms and nowhere else, the server and the player work out the
	/// same from the same plan, and one swims in it.
	/// </summary>
	[TestFixture]
	public class DungeonFloodTests
	{
		private readonly List<StillWater> standing = new List<StillWater>();
		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void Clear()
		{
			foreach (StillWater water in standing)
			{
				water.Drain();
			}
			standing.Clear();
			foreach (GameObject one in made)
			{
				if (one != null)
				{
					Object.DestroyImmediate(one);
				}
			}
			made.Clear();
		}

		private static DungeonSettings Deep(float flood) => new DungeonSettings { Floors = 3, Flood = flood, FloodBreathable = true, Mix = null };

		private static Scene Here => SceneManager.GetActiveScene();

		private T Stood<T>(T water) where T : StillWater
		{
			water.Stand(Here);
			standing.Add(water);
			return water;
		}

		[Test]
		public void APlan_KeepsItsWater_AndADryOneCostsNothing()
		{
			DungeonPlan dry = DungeonGenerator.Generate(Deep(0f), 5), wet = DungeonGenerator.Generate(Deep(0.5f), 5);
			byte[] dryBytes = DungeonPlanCodec.Write(dry), wetBytes = DungeonPlanCodec.Write(wet);
			Assert.AreEqual(0f, DungeonPlanCodec.Read(dryBytes).Settings.Flood);
			Assert.AreEqual(0.5f, DungeonPlanCodec.Read(wetBytes).Settings.Flood);
			Assert.IsTrue(DungeonPlanCodec.Read(wetBytes).Settings.FloodBreathable);
			dry.Settings.FloodBreathable = false;
			CollectionAssert.AreEqual(dryBytes, DungeonPlanCodec.Write(dry), "a dry dungeon says nothing of water");
			wet.Settings.FloodBreathable = false;
			Assert.IsFalse(DungeonPlanCodec.Read(DungeonPlanCodec.Write(wet)).Settings.FloodBreathable);
			Assert.IsNull(DungeonFlood.Of(dry, Matrix4x4.identity, DungeonAir.Still));
		}

		[Test]
		public void SuiteWords_FloodADungeon()
		{
			DungeonSettings read = SuitePlans.Read("crypt 8 4 2, flood 0.5, breathless");
			Assert.AreEqual(0.5f, read.Flood);
			Assert.IsFalse(read.FloodBreathable);
			Assert.AreEqual(0f, SuitePlans.Read("crypt 8 4 2").Flood);
		}

		/// <summary>Every room up to the surface is under water, every room over it is dry, and so is the land over the whole.</summary>
		[Test]
		public void Water_StandsInTheLowerRooms_AndNowhereElse([Values(0.3f, 0.6f, 1f)] float flood, [Values(1UL, 2UL, 3UL)] ulong seed)
		{
			DungeonPlan plan = DungeonGenerator.Generate(Deep(flood), seed);
			Matrix4x4 place = Matrix4x4.TRS(new Vector3(120f, -60f, 80f), Quaternion.Euler(0f, 37f, 0f), Vector3.one * 1.5f);
			DungeonFlood water = Stood(DungeonFlood.Of(plan, place, DungeonAir.Still));
			List<Cell> rooms = plan.AllCells().Where(c => plan[c].Use != CellUse.Empty).ToList();
			int low = rooms.Min(c => c.Y), high = rooms.Max(c => c.Y), top = flood >= 1f ? high : DungeonFlood.Storey(flood, low, high);
			int under = 0, over = 0;
			foreach (Cell c in rooms)
			{
				Vector3 stand = plan.Stand(c), feet = place.MultiplyPoint3x4(stand);
				// A dais or a step of the storey the surface lies in may stand waist deep, or out of the water.
				bool dais = c.Y == top && flood < 1f && stand.y > c.Y * DungeonPlan.StoreyHeight + 0.1f;
				Assert.AreEqual(c.Y <= top && (!dais || place.MultiplyPoint3x4(stand + Vector3.up * 1f).y < water.Surface), water.HoldsGrid(stand + Vector3.up * 1f), $"{c.X}, {c.Y}, {c.Z}");
				WaterSample sample = WaterQuery.Sample(Here, feet.x, feet.y, feet.z, 1u);
				float deep = sample.DepthOf(feet.y);
				if (dais)
				{
					Assert.AreEqual(water.Surface - feet.y, deep, 0.01f, "up to where the surface stands");
				}
				else if (c.Y <= top)
				{
					under++;
					Assert.IsTrue(sample.Present && sample.Breathable, "one breathes in it");
					Assert.Greater(deep, 1.5f * 2f, "over a head");
				}
				else
				{
					over++;
					Assert.LessOrEqual(deep, 0f, "dry feet");
				}
				Vector3 land = place.MultiplyPoint3x4(new Vector3(stand.x, (high + 1) * DungeonPlan.StoreyHeight + 0.5f, stand.z));
				Assert.IsFalse(water.Holds(land), "the land over it");
				Assert.IsFalse(SurfaceWater.IsUnder(land), "the land over it, as it is drawn");
			}
			Assert.Greater(under, 0);
			Assert.AreEqual(top == high, over == 0);
			Assert.IsFalse(water.Holds(place.MultiplyPoint3x4(new Vector3(-20f, 1f, -20f))), "beside it");

			var corners = new List<Vector3>();
			var triangles = new List<int>();
			water.Sheet(corners, triangles);
			Assert.AreEqual(flood >= 1f, corners.Count == 0, "a place filled to its roof has no surface");
			Assert.That(corners, Has.All.Matches<Vector3>(p => Mathf.Abs(p.y - water.Surface) < 0.001f));
			for (int i = 0; i < triangles.Count; i += 3)
			{
				Vector3 a = corners[triangles[i]];
				Assert.Greater(Vector3.Cross(corners[triangles[i + 1]] - a, corners[triangles[i + 2]] - a).y, 0f, "faces up");
			}
		}

		[Test]
		public void ABox_HoldsWaterWhereItIs_HoweverItIsTurned()
		{
			WaterFill fill = WaterFill.Plain;
			fill.Below = 1f;
			fill.Current = new Vector2(1.5f, 0f);
			WaterBox box = Stood(new WaterBox(new Vector3(10f, 5f, 20f), new Vector3(20f, 10f, 4f), 90f, fill));
			Assert.AreEqual(9f, box.Surface, 1e-4f);
			Assert.IsTrue(box.Holds(new Vector3(10f, 5f, 29f)), "along its length, turned");
			Assert.IsFalse(box.Holds(new Vector3(19f, 5f, 20f)));
			Assert.IsFalse(box.Holds(new Vector3(10f, 9.5f, 20f)), "over the surface");
			WaterSample sample = WaterQuery.Sample(Here, 10f, 0f, 20f, 1u);
			Assert.AreEqual(9f, sample.Surface, 1e-4f);
			Assert.AreEqual(1.5f, sample.Current.x, 1e-4f);
			Assert.IsFalse(sample.Breathable, "plain water");
			Assert.IsFalse(WaterQuery.Sample(Here, 10f, -8f, 20f, 1u).Present, "a cave under it");
			box.Drain();
			Assert.IsFalse(WaterQuery.Sample(Here, 10f, 0f, 20f, 1u).Present);
		}

		[Test]
		public void ARegionOfWater_FillsItsBox_AndEmptiesIt()
		{
			var host = new GameObject("Region");
			made.Add(host);
			host.SetActive(false);
			host.transform.position = new Vector3(300f, 0f, 0f);
			BoxCollider box = host.AddComponent<BoxCollider>();
			box.size = new Vector3(10f, 6f, 10f);
			Region region = host.AddComponent<Region>();
			region.Collider = box;
			region.Area = RegionArea.Water;
			region.Water.Breathable = true;
			MethodInfo flood = typeof(Region).GetMethod("Flood", BindingFlags.Instance | BindingFlags.NonPublic);
			flood.Invoke(region, new object[] { true });
			WaterSample sample = WaterQuery.Sample(Here, 300f, -2f, 0f, 1u);
			Assert.AreEqual(3f, sample.Surface, 1e-4f);
			Assert.IsTrue(sample.Breathable);
			flood.Invoke(region, new object[] { false });
			Assert.IsFalse(WaterQuery.Sample(Here, 300f, -2f, 0f, 1u).Present);
		}

		/// <summary>The game's own movement in it: a body in deep water swims forward, and one in a dry room walks.</summary>
		[Test]
		public void ABody_Swims([Values(true, false)] bool wet)
		{
			var floor = new GameObject("Floor");
			made.Add(floor);
			floor.transform.position = new Vector3(500f, 0f, 500f);
			BoxCollider box = floor.AddComponent<BoxCollider>();
			box.size = new Vector3(40f, 1f, 40f);
			box.center = new Vector3(0f, -0.5f, 0f);
			if (wet)
			{
				Stood(new WaterBox(new Vector3(500f, 2f, 500f), new Vector3(40f, 5f, 40f), 0f, WaterFill.Plain));
			}
			Physics.SyncTransforms();
			var body = new DungeonBody(new Vector3(500f, 1f, 490f), 0.3f, 1.8f);
			try
			{
				for (int i = 0; i < 60; i++)
				{
					body.Step(new Vector3(500f, 0f, 530f));
				}
				Assert.AreEqual(wet, body.Swimming);
				Assert.Greater(body.Feet.z, 494f, "it gets on");
				Assert.Greater(body.Feet.y, -0.1f, "it is not through the floor");
				Assert.Less(body.Feet.y, 4.5f, "it is not out of the water");
			}
			finally
			{
				body.Remove();
			}
		}

		[TestCase(ShaderCompilerPlatform.Vulkan, BuildTarget.StandaloneLinux64)]
		[TestCase(ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64)]
		[TestCase(ShaderCompilerPlatform.WebGPU, BuildTarget.WebGL)]
		public void ItsShaders_CompileForEveryClient(ShaderCompilerPlatform platform, BuildTarget target)
		{
			Shader surface = Shader.Find("FishMMO/Water/Still");
			Assert.IsNotNull(surface);
			Shader inside = surface.GetDependency("Inside");
			Assert.IsNotNull(inside, "found through the surface's shader");
			Assert.AreSame(surface, Shader.Find("FishMMO/Dungeon Lit").GetDependency("StillWater"), "found through the dungeon's");
			foreach (Shader shader in new[] { surface, inside })
			{
				foreach (string[] keywords in new[] { new string[0], new[] { "_WATER_DEPTH" } })
				{
					foreach (ShaderType stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
					{
						ShaderData.VariantCompileInfo result = ShaderUtil.GetShaderData(shader).GetSubshader(0).GetPass(0).CompileVariant(stage, keywords, platform, target);
						Assert.IsTrue(result.Success, shader.name + "\n" + string.Join("\n", result.Messages.Select(m => $"{m.file}:{m.line} {m.message}")));
					}
				}
			}
		}
	}
}
