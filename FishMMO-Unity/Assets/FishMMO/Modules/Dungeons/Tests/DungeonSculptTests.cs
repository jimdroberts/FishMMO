using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The skins caves and open country are sculpted into: that they end where their openings are, keep to their own cells, can
	/// be walked wherever the plan says so, and come out the same every time.
	/// </summary>
	public class DungeonSculptTests
	{
		/// <summary>Kits whose caves and open country are sculpted.</summary>
		private sealed class Sculpted : IDungeonPieceSet, IDungeonSculptLooks
		{
			private readonly KitPieceSet set;
			private readonly SculptLook[] looks;

			public Sculpted(KitPieceSet set, SculptLook look)
			{
				this.set = set;
				looks = new[] { look };
			}

			bool IDungeonSculptSet.Sculpted(int kit) => looks[kit].On;
			public IReadOnlyList<SculptLook> Sculpts => looks;
			public int Variants(int kit, DungeonRole role) => set.Variants(kit, role);
			public float Weight(int kit, DungeonRole role, int variant) => set.Weight(kit, role, variant);
			public bool Flat(int kit, DungeonRole role, int variant) => set.Flat(kit, role, variant);
			public SpaceForm Form(int kit) => set.Form(kit);
			public DungeonDressing.Measure? Furnishing(int kit, string piece) => set.Furnishing(kit, piece);
			public int FurnishingVariant(int kit, string piece, int variant) => set.FurnishingVariant(kit, piece, variant);
			public IReadOnlyList<string> Uses(int kit) => set.Uses(kit);
			public Color Fire(int kit) => set.Fire(kit);
		}

		private static DungeonPlan Plan(string text, int turn, SpaceForm form)
		{
			Assert.IsTrue(RoomPreset.TryParse(text, out RoomPreset preset, out string why), why);
			DungeonPlan plan = DungeonShapesTests.Between(preset, turn, form);
			Assert.IsNotNull(plan, "No two doors to join it by.");
			return plan;
		}

		private static IEnumerable<(string Room, int Turn)> Rooms()
		{
			for (int turn = 0; turn < 8; turn += 3)
			{
				yield return (DungeonShapesTests.Tiers, turn);
				yield return (DungeonShapesTests.Rounds, turn);
			}
		}

		[Test]
		public void EverySkin_EndsAtItsOpenings_AndKeepsToItsCells([Values(SpaceForm.Cave, SpaceForm.Open)] SpaceForm form, [Values] SculptStyle style)
		{
			var wrong = new List<string>();
			foreach ((string room, int turn) in Rooms().Take(2))
			{
				DungeonPlan plan = Plan(room, turn, form);
				foreach (DungeonSpace space in plan.Spaces)
				{
					SculptSkin skin = DungeonSculpt.Make(plan, space.Id, SculptLook.Of(style));
					wrong.AddRange(skin.Faults);
					int strayed = skin.Near.Positions.Concat(skin.SolidPositions).Count(p => !Near(plan, space.Id, p));
					if (strayed > 0)
					{
						wrong.Add($"{strayed} points of space {space.Id} lie outside its cells.");
					}
				}
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		/// <summary>Whether a point lies in a cell of a space, or in the thickness of a floor under or over one.</summary>
		private static bool Near(DungeonPlan plan, int space, Vector3 p)
		{
			for (int k = 0; k < 8; k++)
			{
				var c = new Cell(Mathf.FloorToInt((p.x + ((k & 1) == 0 ? -0.03f : 0.03f)) / DungeonPlan.CellSize), Mathf.FloorToInt((p.y + ((k & 2) == 0 ? 0.75f : -0.1f)) / DungeonPlan.StoreyHeight),
					Mathf.FloorToInt((p.z + ((k & 4) == 0 ? -0.03f : 0.03f)) / DungeonPlan.CellSize));
				if (plan[c].Space == space && plan[c].Use != CellUse.Empty)
				{
					return true;
				}
			}
			return false;
		}

		[Test]
		public void SculptedRooms_AreWalkedWhereverThePlanSays([Values(SpaceForm.Cave, SpaceForm.Open)] SpaceForm form)
		{
			var wrong = new List<string>();
			int at = 0;
			foreach ((string room, int turn) in Rooms())
			{
				var set = new Sculpted(new KitPieceSet(new[] { DungeonShapesTests.Kit(form) }), SculptLook.Of((SculptStyle)(at++ % Enum.GetValues(typeof(SculptStyle)).Length)));
				DungeonBuild build = DungeonPlacer.Place(Plan(room, turn, form), set);
				DungeonMesh solid = DungeonJoin.Of(build, piece => set.Variants(piece.Kit, (DungeonRole)piece.Slot) > piece.Variant ? DungeonShapesTests.Kit(form).Of((DungeonRole)piece.Slot)[piece.Variant] : null, false);
				DungeonSculpt.AddSolid(solid, set.Sculpts);
				wrong.AddRange(DungeonShapesTests.Problems(build, solid));
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		/// <summary>Rock swells out from its walls: what stands there stands before it, on the ground as it lies.</summary>
		[Test]
		public void WhatStandsInACave_IsNotInTheRock([Values(SpaceForm.Cave, SpaceForm.Open)] SpaceForm form)
		{
			var wrong = new List<string>();
			int stood = 0, torches = 0;
			for (int i = 0; i < 10; i++)
			{
				var settings = new DungeonSettings { MainRooms = 7, SideRooms = 5 };
				settings.Mix.Kits.Add(new DungeonMixKit("A", 1f, MixPlace.Anywhere, form));
				DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)(i + 41));
				SculptLook look = SculptLook.Of((SculptStyle)i);
				var size = new DungeonDressing.Measure { Width = 1.2f, Depth = 0.8f, Height = 1f, Variants = 1, Collides = true };
				var set = new Sculpted(new KitPieceSet(new[] { DungeonShapesTests.Kit(form) }, _ => size), look);
				var ground = new SculptGround(plan, set);
				DungeonBuild build = DungeonPlacer.Place(plan, set);
				wrong.AddRange(DungeonProof.Check(build));
				foreach (DungeonProp prop in build.Props)
				{
					var c = new Cell(Mathf.FloorToInt(prop.Position.x / DungeonPlan.CellSize), Mathf.FloorToInt((prop.Position.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(prop.Position.z / DungeonPlan.CellSize));
					if (!ground.Covers(c) || plan[c].Use != CellUse.Floor)
					{
						continue;
					}
					Vector3 at = prop.Position - DungeonPlan.World(c);
					if (prop.Piece == "WallTorch")
					{
						int side = prop.Facing.z < -0.5f ? 0 : prop.Facing.x < -0.5f ? 1 : prop.Facing.z > 0.5f ? 2 : 3;
						float depth = DungeonPlan.CellSize * 0.5f - Vector3.Dot(at, Sides.Out(side));
						torches++;
						if (ground.Face(c, side, Vector3.Dot(at, Sides.Right(side)), 0f, 1.7f, 1.7f) - depth > 0.3f)
						{
							wrong.Add($"{look.Style}: a torch in {c} hangs inside the rock.");
						}
						continue;
					}
					stood++;
					// Fallen stone may lie half in the rock it fell from.
					float most = prop.Piece == "RubblePile" ? 0.65f : 0.45f, deep = ground.Buried(c, prop.Position, 0f, 0f);
					if (deep > most)
					{
						wrong.Add($"{look.Style}: {prop.Piece} in {c} is {deep:0.00} m deep in the rock.");
					}
				}
			}
			Assert.Greater(stood, 200);
			Assert.Greater(torches, 200);
			// One in a few hundred stands where the ground rises steeply.
			Assert.LessOrEqual(wrong.Count, stood / 100, string.Join("\n", wrong));
		}

		[Test]
		public void TheSamePlan_GivesTheSameSkin_WholeOrInSteps()
		{
			DungeonPlan plan = Plan(DungeonShapesTests.Tiers, 1, SpaceForm.Cave);
			SculptLook look = SculptLook.Of(SculptStyle.Rock);
			SculptSkin one = DungeonSculpt.Make(plan, 0, look), other = null;
			IEnumerator<int> work = DungeonSculpt.Steps(DungeonSculpt.Field(plan, 0, plan.Spaces[0].Kit, look), new DungeonSectors(plan)[0], SkinParts.All, made => other = made);
			while (work.MoveNext())
			{
			}
			CollectionAssert.AreEqual(one.Near.Positions, other.Near.Positions);
			CollectionAssert.AreEqual(one.SolidPositions, other.SolidPositions);
			CollectionAssert.AreEqual(one.SolidTriangles, other.SolidTriangles);
			SculptSkin served = DungeonSculpt.Make(plan, 0, plan.Spaces[0].Kit, look, false);
			CollectionAssert.AreEqual(one.SolidPositions, served.SolidPositions, "A server walks on something else than its players.");
			Assert.IsNull(served.Near);
			Assert.AreEqual(DungeonSculpt.Hash(plan, new[] { look }), DungeonSculpt.Hash(plan, new[] { look }));
			look.Ground = 0.5f;
			Assert.AreNotEqual(DungeonSculpt.Hash(plan, new[] { SculptLook.Of(SculptStyle.Rock) }), DungeonSculpt.Hash(plan, new[] { look }), "Other ground goes unnoticed.");
		}

		/// <summary>What is saved beside a dungeon is what it would have made as it loads, and it can be taken away again.</summary>
		[Test]
		public void SavedSkins_AreTheOnesItMakesItself()
		{
			const string folder = "Assets/DungeonSculptTests";
			UnityEditor.AssetDatabase.DeleteAsset(folder);
			UnityEditor.AssetDatabase.CreateFolder("Assets", "DungeonSculptTests");
			var kit = ScriptableObject.CreateInstance<DungeonKit>();
			try
			{
				kit.Sculpt = SculptLook.Of(SculptStyle.Rock);
				UnityEditor.AssetDatabase.CreateAsset(kit, folder + "/Kit.asset");
				var layout = ScriptableObject.CreateInstance<DungeonLayout>();
				layout.SetKits(new[] { kit });
				layout.PlanBytes = DungeonPlanCodec.Write(Plan(DungeonShapesTests.Tiers, 1, SpaceForm.Cave));
				UnityEditor.AssetDatabase.CreateAsset(layout, folder + "/Layout.asset");

				ModularGrowth own = layout.Growth();
				Assert.IsNotNull(own, "It has nothing to sculpt.");
				Assert.AreEqual(own.Count, DungeonSculptBaker.Bake(layout));
				Assert.IsNotNull(layout.Baked);
				ModularGrowth saved = layout.Growth();
				Assert.AreEqual(own.Count, saved.Count);
				for (int i = 0; i < own.Count; i++)
				{
					Assert.AreEqual(own.Group(i), saved.Group(i));
					List<Vector3> a = new List<Vector3>(), b = new List<Vector3>();
					List<int> c = new List<int>(), d = new List<int>();
					own.Solid(i, a, c);
					saved.Solid(i, b, d);
					CollectionAssert.AreEqual(a, b, "Another ground to walk on.");
					CollectionAssert.AreEqual(c, d);
					List<ModularGrowth.Part> seen = Seen(own, i), kept = Seen(saved, i);
					Assert.AreEqual(seen.Count, kept.Count);
					for (int k = 0; k < seen.Count; k++)
					{
						Assert.AreEqual(seen[k].Level, kept[k].Level);
						CollectionAssert.AreEqual(seen[k].Faces.Positions, kept[k].Faces.Positions);
						CollectionAssert.AreEqual(seen[k].Faces.Tangents, kept[k].Faces.Tangents, "Its pattern would lie elsewhere.");
						CollectionAssert.AreEqual(seen[k].Faces.Shade, kept[k].Faces.Shade);
						CollectionAssert.AreEqual(seen[k].Faces.Triangles.SelectMany(t => t), kept[k].Faces.Triangles.SelectMany(t => t));
					}
				}

				string path = DungeonSculptBaker.Forget(layout);
				Assert.IsTrue(layout.Baked == null);
				Assert.IsNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path));
				Assert.AreEqual(own.Count, layout.Growth().Count);
			}
			finally
			{
				UnityEditor.AssetDatabase.DeleteAsset(folder);
			}
		}

		private static List<ModularGrowth.Part> Seen(ModularGrowth growth, int index)
		{
			var parts = new List<ModularGrowth.Part>();
			for (int level = 0; level < growth.LevelCount; level++)
			{
				for (IEnumerator<int> work = growth.Look(index, level, parts); work.MoveNext();)
				{
				}
			}
			return parts;
		}
	}
}
