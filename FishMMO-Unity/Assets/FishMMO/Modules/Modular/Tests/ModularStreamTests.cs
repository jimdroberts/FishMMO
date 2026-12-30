using System.Collections.Generic;
using System.Linq;
using System.Threading;
using FishMMO.Shared.Modular;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>A building too large to hold at once: what is there of it round a player, and what is let go of.</summary>
	[TestFixture]
	public class ModularStreamTests
	{
		private readonly List<Object> made = new List<Object>();
		private readonly List<ModularStream> streams = new List<ModularStream>();
		private RowKit kit;

		[SetUp]
		public void SetUp()
		{
			kit = Keep(ScriptableObject.CreateInstance<RowKit>());
			kit.Stone = Keep(new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "Stone" });
		}

		[TearDown]
		public void TearDown()
		{
			streams.ForEach(stream => stream.Release());
			streams.Clear();
			foreach (Object thing in Enumerable.Reverse(made))
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
			made.Clear();
			ModularPrefab.Forget();
		}

		private T Keep<T>(T thing) where T : Object
		{
			made.Add(thing);
			return thing;
		}

		/// <summary>A hall of many parts in a row, each so long and with so many triangles in full.</summary>
		private RowDesign Row(int parts, float length, int triangles)
		{
			RowDesign design = Keep(ScriptableObject.CreateInstance<RowDesign>());
			design.name = "Row";
			design.Used = new ModularKit[] { kit };
			design.Length = length;
			design.Triangles = triangles;
			design.Lay(parts);
			return design;
		}

		/// <summary>One player's own copy.</summary>
		private sealed class Player
		{
			public ModularStream Stream;
			public Transform Look, Solid;

			public void Settle(Vector3 at)
			{
				var clock = System.Diagnostics.Stopwatch.StartNew();
				while (Stream.Step(at, at, 1000.0))
				{
					Assert.Less(clock.Elapsed.TotalSeconds, 60.0, "it never comes to an end");
					Thread.Sleep(0);
				}
			}

			/// <summary>The parts that are there in full.</summary>
			public int[] Full() => Numbers(Look, " 0");
			/// <summary>The parts that are there as seen from afar.</summary>
			public int[] Afar() => Numbers(Look, " 1");
			public int[] Distant() => Numbers(Look, " 2");
			public int[] Hard() => Numbers(Solid, string.Empty);

			private static int[] Numbers(Transform under, string end) => under.Cast<Transform>().Where(child => child.name.EndsWith(end)).Select(child => int.Parse(child.name.Split(' ')[1])).OrderBy(n => n).ToArray();
		}

		private Player Enter(ModularDesign design)
		{
			var player = new Player { Look = Keep(new GameObject("Look")).transform, Solid = Keep(new GameObject("Solid")).transform };
			player.Stream = new ModularStream(new ModularShape(design), design, player.Look, player.Solid, 0, null);
			streams.Add(player.Stream);
			return player;
		}

		[Test]
		public void OnlyWhatIsNear_IsThereInFull_AndSolid_AndTheRestAsSeenFromAfar()
		{
			Player player = Enter(Row(12, 40f, 200));
			player.Settle(new Vector3(20f, 1f, 5f));
			Assert.IsTrue(player.Stream.Settled);
			Assert.IsTrue(player.Stream.Ready);
			CollectionAssert.AreEqual(new[] { 0, 1 }, player.Full());
			CollectionAssert.AreEqual(new[] { 0, 1, 2 }, player.Hard());
			CollectionAssert.AreEqual(Enumerable.Range(0, 12), player.Afar());
			foreach (Transform part in player.Look)
			{
				int number = int.Parse(part.name.Split(' ')[1]);
				Assert.AreEqual(part.name.EndsWith(" 1") && number < 2, part.GetComponent<Renderer>().forceRenderingOff, part.name + ": no place is drawn twice");
			}
		}

		/// <summary>With three ways of being seen the middle one is there only so far, and one alone is drawn of any part.</summary>
		[Test]
		public void WhatIsFarthest_IsHeldForAll_AndWhatIsBetween_OnlySoFar()
		{
			RowDesign design = Row(12, 40f, 200);
			design.Held = 3;
			Player player = Enter(design);
			for (float x = 20f; x <= 460f; x += 40f)
			{
				player.Settle(new Vector3(x, 1f, 5f));
				float Away(int part) => Mathf.Max(0f, part * 40f - x, x - (part + 1) * 40f);
				int[] middle = player.Afar();
				CollectionAssert.IsSubsetOf(Enumerable.Range(0, 12).Where(part => Away(part) >= ModularStream.Middle), player.Distant(), $"at {x}: what is far is seen all the time");
				Assert.IsTrue(player.Distant().All(part => Away(part) >= ModularStream.FarUnder), $"at {x}: what is covered is not kept: {string.Join(" ", player.Distant())}");
				CollectionAssert.IsSubsetOf(Enumerable.Range(0, 12).Where(part => Away(part) < ModularStream.Middle), middle.Union(player.Full()), $"at {x}");
				Assert.IsTrue(middle.All(part => Away(part) <= ModularStream.MiddleGone), $"at {x}: {string.Join(" ", middle)}");
				Assert.AreEqual(12, player.Look.Cast<Transform>().Select(child => child.name.Split(' ')[1]).Distinct().Count(), $"at {x}: there is something of every part");
				foreach (IGrouping<int, Transform> part in player.Look.Cast<Transform>().GroupBy(child => int.Parse(child.name.Split(' ')[1])))
				{
					Assert.AreEqual(1, part.Count(child => !child.GetComponent<Renderer>().forceRenderingOff), $"at {x}: part {part.Key} is drawn twice, or not at all");
				}
			}
		}

		[Test]
		public void NobodyMayStandAnywhere_BeforeItIsSolid()
		{
			Player player = Enter(Row(12, 40f, 200));
			var at = new Vector3(20f, 1f, 5f);
			while (!player.Stream.Ready)
			{
				Assert.IsTrue(player.Stream.Step(at, at, 0.0), "there is more to do as long as it is not ready");
				Thread.Sleep(0);
			}
			CollectionAssert.IsSubsetOf(new[] { 0, 1 }, player.Hard());
			CollectionAssert.Contains(player.Full(), 0);
		}

		[Test]
		public void WhoWalksThroughIt_AlwaysHasGroundAhead_AndLeavesNothingBehind()
		{
			Player player = Enter(Row(12, 40f, 200));
			for (float x = 0f; x <= 480f; x += 12f)
			{
				player.Settle(new Vector3(x, 1f, 5f));
				float Away(int part) => Mathf.Max(0f, part * 40f - x, x - (part + 1) * 40f);
				int[] hard = player.Hard(), full = player.Full();
				CollectionAssert.IsSubsetOf(Enumerable.Range(0, 12).Where(part => Away(part) < ModularStream.Solid), hard, $"at {x}");
				CollectionAssert.IsSubsetOf(Enumerable.Range(0, 12).Where(part => Away(part) < ModularStream.Near), full, $"at {x}");
				Assert.IsTrue(hard.All(part => Away(part) <= ModularStream.SolidGone), $"at {x}: {string.Join(" ", hard)}");
				Assert.IsTrue(full.All(part => Away(part) <= ModularStream.NearGone), $"at {x}: {string.Join(" ", full)}");
			}
			CollectionAssert.AreEqual(Enumerable.Range(0, 12), player.Afar(), "what is far is seen all the time");
		}

		[Test]
		public void NoMoreIsHeldInFull_ThanTheMostThereMayBe_WhereverOneGoes()
		{
			const int Weight = 200000;
			Player player = Enter(Row(20, 16f, Weight));
			for (int number = 0; number < 20; number++)
			{
				player.Settle(new Vector3(number * 16f + 8f, 1f, 5f));
				(long near, _, _, int parts) = player.Stream.Holds();
				Assert.AreEqual((long)parts * Weight, near, "what is let go of is gone");
				Assert.LessOrEqual(near, ModularStream.MostNearElsewhere * 23L / 20, $"in part {number}");
				CollectionAssert.IsSubsetOf(Enumerable.Range(number - 2, 5).Where(part => part >= 0 && part < 20), player.Full(), "what is close by is there whatever it takes");
			}
			Assert.Greater(7 * Weight, ModularStream.MostNearElsewhere, "or there was nothing to keep down");
		}

		/// <summary>One who walked out of a heavy room nobody sees any more: it is too far off to be shown as from afar and not far enough to be forgotten.</summary>
		[Test]
		public void WhoStandsStill_ComesToRest_ThoughSomethingOutOfSightTakesTheRoom()
		{
			const int Weight = 200000;
			RowDesign design = Row(20, 16f, Weight);
			design.Held = 3;
			for (float off = 46f; off < 96f; off += 6f)
			{
				Player player = Enter(design);
				player.Stream.Patient = false;
				player.Stream.Seen = _ => false;
				player.Stream.MostNear = 6 * Weight + 10000;
				player.Settle(new Vector3(8f, 1f, 5f));
				CollectionAssert.Contains(player.Full(), 0);
				var there = new Vector3(16f + off, 1f, 5f);
				var clock = System.Diagnostics.Stopwatch.StartNew();
				while (player.Stream.Step(there, there, 5.0))
				{
					Assert.Less(clock.Elapsed.TotalSeconds, 10.0, $"{off} m off it is made and let go of for ever: {string.Join(" ", player.Full())}");
				}
				int[] full = player.Full();
				Assert.LessOrEqual(full.Length * (long)Weight, player.Stream.MostNear * 23L / 20, $"{off} m off");
				CollectionAssert.IsSubsetOf(Enumerable.Range(0, 20).Where(part => Mathf.Max(part * 16f - there.x, there.x - (part + 1) * 16f) < 25f), full, $"{off} m off: what is close by is there");
			}
		}

		[Test]
		public void PlayersFarApart_EachHaveTheirOwnPart_AndOneWhoLeavesTakesNothingFromTheOther()
		{
			RowDesign design = Row(30, 40f, 200);
			Player first = Enter(design), last = Enter(design);
			first.Settle(new Vector3(20f, 1f, 5f));
			last.Settle(new Vector3(1180f, 1f, 5f));
			CollectionAssert.AreEqual(new[] { 0, 1, 2 }, first.Hard());
			CollectionAssert.AreEqual(new[] { 27, 28, 29 }, last.Hard());
			CollectionAssert.AreEqual(new[] { 28, 29 }, last.Full());
			first.Stream.Release();
			streams.Remove(first.Stream);
			CollectionAssert.AreEqual(new[] { 27, 28, 29 }, last.Hard());
			foreach (MeshCollider ground in last.Solid.GetComponentsInChildren<MeshCollider>())
			{
				Assert.IsTrue(ground.sharedMesh != null);
			}
			foreach (MeshFilter part in last.Look.GetComponentsInChildren<MeshFilter>())
			{
				Assert.IsTrue(part.sharedMesh != null);
			}
		}

		[Test]
		public void AServersCopy_IsSolidEverywhereAtOnce()
		{
			GameObject host = Keep(new GameObject("Building"));
			ModularBuilding building = host.AddComponent<ModularBuilding>();
			building.Design = Row(30, 40f, 200);
			building.Raise(true);
			MeshCollider[] ground = host.GetComponentsInChildren<MeshCollider>();
			Assert.AreEqual(30, ground.Length);
			for (int part = 0; part < 30; part++)
			{
				var middle = new Vector3(part * 40f + 20f, 0f, 20f);
				Assert.IsTrue(ground.Any(one => one.sharedMesh.bounds.Contains(middle)), $"nothing to stand on in part {part}");
			}
			building.Lower();
			Assert.IsEmpty(host.GetComponentsInChildren<MeshCollider>());
		}

		[Test]
		public void LeavingInTheMiddleOfTheWork_LeavesNoMeshBehind()
		{
			static int Meshes() => Resources.FindObjectsOfTypeAll<Mesh>().Count(mesh => mesh.name.StartsWith("Row"));
			int before = Meshes();
			Player player = Enter(Row(12, 40f, 200));
			var at = new Vector3(20f, 1f, 5f);
			for (int i = 0; i < 12; i++)
			{
				player.Stream.Step(at, at, 0.0);
			}
			player.Stream.Release();
			streams.Remove(player.Stream);
			Assert.AreEqual(before, Meshes());
			Assert.AreEqual(0, player.Look.childCount + player.Solid.childCount);
		}

		private sealed class RowKit : ModularKit
		{
			public Material Stone;

			public override int SlotCount => 0;
			protected override int OwnVariants(int slot) => 0;
			protected override GameObject OwnPrefab(int slot, int variant) => null;
			protected override int OwnSurface(Material material) => material == Stone ? 0 : -1;
			protected override Material OwnMaterial(int surface) => surface == 0 ? Stone : null;
			public override bool IsLoose(int slot) => false;
		}

		private sealed class RowDesign : ModularDesign
		{
			public ModularKit[] Used;
			public float Length;
			public int Triangles;
			public int Held = 2;
			private ModularPart[] parts;

			public void Lay(int count)
			{
				Pack(new ModularPiece[0]);
				parts = Enumerable.Range(0, count).Select(i => new ModularPart { Part = i, Group = i, Box = new Bounds(new Vector3((i + 0.5f) * Length, 5f, 20f), new Vector3(Length, 10f, 40f)) }).ToArray();
			}

			public override IReadOnlyList<ModularKit> Kits => Used;
			public override bool SplitGroups => true;
			public override IReadOnlyList<ModularPart> Parts => parts;
			public override int StreamLevels => Held;
			public override float[] LevelHeights => new[] { 0.4f, 0.01f };
			public override ModularGrowth Sow() => new RowGrowth(this);
		}

		/// <summary>A floor in every part; in full the same one is there over and over, to weigh what it should.</summary>
		private sealed class RowGrowth : ModularGrowth
		{
			private static readonly int[] once = { 0, 1, 2, 2, 1, 3 };
			private readonly RowDesign design;
			private readonly int[] often;

			public RowGrowth(RowDesign design)
			{
				this.design = design;
				often = new int[design.Triangles * 3];
				for (int i = 0; i < often.Length; i++)
				{
					often[i] = once[i % 6];
				}
			}

			public override int Count => design.Parts.Count;
			public override int LevelCount => design.Held;
			public override int Group(int index) => index;
			public override ModularKit Kit(int index) => design.Used[0];
			public override Material Wears(int index, int list) => ((RowKit)design.Used[0]).Stone;

			private Vector3[] Corners(int index)
			{
				float from = index * design.Length, to = from + design.Length;
				return new[] { new Vector3(from, 0f, 0f), new Vector3(from, 0f, 40f), new Vector3(to, 0f, 0f), new Vector3(to, 0f, 40f) };
			}

			public override void Solid(int index, List<Vector3> positions, List<int> triangles)
			{
				int first = positions.Count;
				positions.AddRange(Corners(index));
				triangles.AddRange(once.Select(corner => first + corner));
			}

			public override IEnumerator<int> Look(int index, int level, List<Part> into)
			{
				yield return 0;
				into.Add(new Part { Level = level, Faces = new ModularPrefab.Faces { Positions = Corners(index), Normals = new Vector3[0], Tangents = new Vector4[0], Uv = new Vector2[0], Triangles = new[] { level == 0 ? often : once } } });
			}
		}
	}
}
