using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The kits' pieces: that each fits its slot, that whole dungeons of them have no gaps and can be walked by everybody they
	/// were made for, and that a prefab which does not fit is told what is wrong with it.
	/// </summary>
	[TestFixture]
	public class DungeonKitTests
	{
		private static KitPieces Usual(SpaceForm form) => KitShelf.Choose(new KitRecipe { Id = "Usual " + form, Form = form, Wear = 0.5f });

		/// <summary>Furniture as sizes only.</summary>
		private static readonly PlainPieces Sizes = new PlainPieces();

		private static KitPieceSet Set(params SpaceForm[] forms) => new KitPieceSet(forms.Select(Usual).ToArray(), piece => Sizes.Furnishing(0, piece));

		[Test]
		public void EveryShape_FitsItsSlot([Values(SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open)] SpaceForm form)
		{
			var problems = new List<string>();
			foreach (KitPiece piece in KitShelf.Of(form))
			{
				problems.AddRange(DungeonFit.Check(piece).Take(2));
			}
			CollectionAssert.IsEmpty(problems);
		}

		/// <summary>Slanting and round walls, raised floors, short flights, low walls and pools beside every wall, post and floor of their kit.</summary>
		[Test]
		public void RoomPieces_MeetWhatStandsBesideThem([Values(SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open)] SpaceForm form, [Values(false, true)] bool far)
		{
			var problems = new List<string>();
			foreach (KitShape shape in KitShelf.Of(form).Where(p => p.Role == DungeonRole.Riser1).Select(p => p.Shape).Distinct())
			{
				KitPieces kit = KitShelf.Choose(new KitRecipe { Id = $"{form} {shape}", Form = form, Walls = shape, Ceilings = shape, Floors = shape, Pillars = shape, Wear = 0.5f });
				problems.AddRange(DungeonFit.Joints(kit, far).Take(4));
			}
			CollectionAssert.IsEmpty(problems);
		}

		[Test]
		public void EveryRecipe_HasAPieceForEveryRole()
		{
			var problems = new List<string>();
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				KitPieces kit = KitShelf.Choose(recipe);
				problems.AddRange(DungeonFit.Needed(kit.Form).Where(role => kit.Of(role).Count == 0).Select(role => $"{recipe.Address}: nothing for {role}"));
			}
			CollectionAssert.IsEmpty(problems);
			CollectionAssert.AllItemsAreUnique(KitRecipes.All.Select(r => r.Address));
		}

		[Test]
		public void WholeDungeons_HaveNoGaps([Values(false, true)] bool far)
		{
			var problems = new List<string>();
			KitPieceSet plain = Set(SpaceForm.Built), mixed = Set(SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open);
			// Far versions are seen from far: fewer do.
			for (int i = 0; i < (far ? 8 : 24); i++)
			{
				bool mix = i % 2 == 1;
				DungeonBuild build = DungeonPlacer.Place(DungeonGenerator.Generate(DungeonProofTests.Settings(i, mix), (ulong)i), mix ? mixed : plain);
				problems.AddRange(DungeonFit.Whole(build, mix ? mixed : plain, far, 4).Select(p => $"{i}: {p}"));
			}
			CollectionAssert.IsEmpty(problems);
		}

		/// <summary>Everybody a dungeon is made for walks it: people as they are, the largest body, and a boss larger than the doors in its room.</summary>
		[Test]
		public void EverySize_WalksWhatWasBuiltForIt([Values(0f, 3.2f, 5.6f, 8f)] float fits, [Values(0f, 12f)] float boss)
		{
			KitPieceSet set = Set(SpaceForm.Built);
			var problems = new List<string>();
			for (int i = 0; i < 6; i++)
			{
				DungeonSettings settings = DungeonProofTests.Settings(i, false);
				settings.Fits = fits;
				settings.BossFits = boss;
				DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)i);
				DungeonBuild build = DungeonPlacer.Place(plan, set);
				DungeonMesh solid = DungeonJoin.Of(build, set, false);
				float scale = DungeonScale.Of(plan.Settings), step = DungeonFooting.StepHeight / scale;
				List<Cell> way = DungeonFooting.WithFlights(plan, new DungeonWalk(plan).Visit(false, out _));
				Say("a player", new DungeonFooting(solid, DungeonFooting.BodyRadius / scale, DungeonFooting.BodyHeight / scale, step).Walk(plan, way));
				if (fits > 0f)
				{
					Say("the largest", new DungeonFooting(solid, DungeonScale.WidthOf(fits) * 0.5f / scale, fits / scale, step).Walk(plan, way));
				}
				Say("the boss", DungeonProof.Boss(build, solid));

				void Say(string who, string stuck)
				{
					if (stuck != null)
					{
						problems.Add($"{i}, {who}: {stuck}");
					}
				}
			}
			CollectionAssert.IsEmpty(problems);
		}

		[Test]
		public void AListOfPieces_ReadsBackAsItWas_AndIsSmall()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), 1);
			List<ModularPiece> pieces = DungeonPlacer.Place(plan, Set(SpaceForm.Built)).Pieces;
			byte[] packed = ModularPacking.Write(pieces);
			CollectionAssert.AreEquivalent(pieces.Select(Said), ModularPacking.Read(packed).Select(Said));
			CollectionAssert.AreEqual(packed, ModularPacking.Write(ModularPacking.Read(packed)), "written again it is the same");
			int floors = plan.Spaces.Sum(s => s.Floors.Count);
			TestContext.WriteLine($"{floors} cells, {pieces.Count} pieces: {packed.Length} bytes, and {DungeonPlanCodec.Write(plan).Length} for the plan");
			Assert.Less(packed.Length, pieces.Count * 4);
		}

		private static string Said(ModularPiece p) => $"{p.Kit} {p.Slot} {p.Variant} {p.Group} {Mathf.RoundToInt(p.Position.x * 1000f)} {Mathf.RoundToInt(p.Position.y * 1000f)} {Mathf.RoundToInt(p.Position.z * 1000f)} {p.Yaw:0} {p.Scale:0.00}";

		// ── What does not fit ─────────────────────────────────────────

		[Test]
		public void APrefabThatDoesNotFit_IsToldWhy()
		{
			var made = new List<GameObject>();
			try
			{
				GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
				made.Add(block);
				block.transform.localScale = new Vector3(3f, 4.5f, 0.6f);
				List<string> small = DungeonKitBuilder.Fit(null, DungeonRole.Wall, block);
				Assert.That(small, Has.Some.Contains("short of its neighbour"), string.Join("\n", small));

				block.transform.localScale = new Vector3(5f, 4.5f, 0.6f);
				var holder = new GameObject("Arch");
				made.Add(holder);
				block.transform.SetParent(holder.transform, false);
				block.transform.localPosition = new Vector3(0f, 2.25f, 0f);
				List<string> shut = DungeonKitBuilder.Fit(null, DungeonRole.Arch, holder);
				Assert.That(shut, Has.Some.Contains("in its opening"), string.Join("\n", shut));

				Object.DestroyImmediate(block.GetComponent<Collider>());
				List<string> bodiless = DungeonKitBuilder.Fit(null, DungeonRole.Wall, holder);
				Assert.That(bodiless, Has.Some.Contains("needs a collider"), string.Join("\n", bodiless));
				Assert.That(DungeonKitBuilder.Fit(null, DungeonRole.Wall, null), Is.Not.Empty);
			}
			finally
			{
				foreach (GameObject thing in made)
				{
					if (thing != null)
					{
						Object.DestroyImmediate(thing);
					}
				}
			}
		}
	}
}
