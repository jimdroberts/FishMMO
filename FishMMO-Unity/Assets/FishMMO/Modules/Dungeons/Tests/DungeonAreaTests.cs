using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.UnitTests
{
	/// <summary>Great areas: laid from a seed and nothing else, walkable whatever comes of it, and the same for a server and everyone in it.</summary>
	public class DungeonAreaTests
	{
		/// <summary>Of the designs that are everybody's.</summary>
		private static readonly int[] Designs = { 1, 6, 12, 19, 24, 30, 79, 81, 82, 86 };

		private static readonly Dictionary<(int, ulong), DungeonPlan> plans = new Dictionary<(int, ulong), DungeonPlan>();

		private static DungeonPlan Plan(int design, ulong seed, bool anew = false)
		{
			if (anew || !plans.TryGetValue((design, seed), out DungeonPlan plan))
			{
				var kits = new List<DungeonMixKit>
				{
					new DungeonMixKit { Kit = "Cave", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Cave } },
					new DungeonMixKit { Kit = "Built", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Built } },
				};
				plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design }, Mix = new DungeonMix { Kits = kits, Changes = 2 } }, seed);
				plans[(design, seed)] = plan;
			}
			return plan;
		}

		private static AreaSurface Area(DungeonPlan plan)
		{
			List<AreaSurface> areas = AreaSurface.Of(plan);
			Assert.IsNotEmpty(areas, "no great area was laid");
			return areas[0];
		}

		/// <summary>Its rock as numbers, of the first kit it has any of.</summary>
		private static SculptField Rock(DungeonPlan plan, DungeonSpace space, out int kit)
		{
			kit = DungeonSculpt.Kits(plan, space.Id, new[] { true, true }).First();
			return DungeonSculpt.Field(plan, space.Id, kit, SculptLook.Of(SculptStyle.Rock));
		}

		[OneTimeTearDown]
		public void Forget() => plans.Clear();

		[Test]
		public void EveryDesign_IsLaid_AndCanBeWalked([ValueSource(nameof(Designs))] int design, [Values(3UL, 11UL)] ulong seed)
		{
			DungeonPlan plan = Plan(design, seed);
			AreaSurface area = Area(plan);
			Assert.AreEqual(design, area.Design.Number);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
			int storeys = area.Top - area.Bottom + 1;
			Assert.That(storeys * DungeonPlan.StoreyHeight, Is.InRange(30f, 500f), "how high it is");
		}

		/// <summary>One design for every ground plan, every profile and every kind of great way that a design uses.</summary>
		private static IEnumerable<int> Layouts() => AreaDesigns.All.GroupBy(design => design.Plan).Concat<IEnumerable<AreaDesign>>(AreaDesigns.All.GroupBy(design => design.Rise))
			.Concat(AreaDesigns.All.GroupBy(design => design.Walk)).Select(alike => alike.First().Number).Distinct().Except(Designs);

		[Test]
		public void EveryGroundPlan_AndEveryGreatWay_CanBeWalked([ValueSource(nameof(Layouts))] int design)
		{
			DungeonPlan plan = Plan(design, 5);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.That(report.Ok, string.Join(", ", report.Errors));
			Assert.That(plan.Spaces.Any(space => AreaDesign.OfPreset(space.Preset)?.Number == design), "it is not in there");
		}

		[Test]
		public void NoTwoDesigns_AreLaidOutAlike()
		{
			// What tells those with a building in them apart is the building.
			IEnumerable<string> twice = AreaDesigns.All.Where(design => design.Monument == MonumentKind.None).GroupBy(design => (design.Plan, design.Plan == AreaPlan.Own ? design.Hollow : AreaHollow.Cavern, design.Rise, design.Walk))
				.Where(alike => alike.Count() > 1).Select(alike => string.Join(" and ", alike.Select(design => design.Name)));
			Assert.That(twice, Is.Empty);
		}

		[Test]
		public void TheSameSeed_LaysTheSameArea_AndAnotherSeedAnother()
		{
			byte[] one = DungeonPlanCodec.Write(Plan(19, 3)), again = DungeonPlanCodec.Write(Plan(19, 3, true)), other = DungeonPlanCodec.Write(Plan(19, 4));
			CollectionAssert.AreEqual(one, again);
			CollectionAssert.AreNotEqual(one, other);
		}

		[Test]
		public void AnArea_ComesOutOfItsBytesAsItWentIn()
		{
			DungeonPlan plan = Plan(6, 3), read = DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));
			Assert.AreEqual(Area(plan).Design, Area(read).Design);
			foreach (Cell c in plan.AllCells())
			{
				Assert.AreEqual(plan[c].Use, read[c].Use, $"{c.X},{c.Y},{c.Z}");
				Assert.AreEqual(plan[c].Space, read[c].Space, $"{c.X},{c.Y},{c.Z}");
			}
		}

		[Test]
		public void WhereverOneMayLeap_ThereIsAFloorToLandOn_AndNothingInTheWay([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			foreach (Cell c in Area(plan).Space.Floors)
			{
				for (int side = 0; side < 4; side++)
				{
					if (!plan.Leap(c, side, out Cell to))
					{
						continue;
					}
					Assert.AreEqual(CellUse.Floor, plan[to].Use);
					Assert.That(to.Y, Is.InRange(c.Y - 1, c.Y));
					Cell gap = c.Step(side);
					Assert.AreEqual(CellUse.Air, plan[gap].Use, "over the gap");
					if (to.Y < c.Y)
					{
						Assert.AreEqual(CellUse.Air, plan[gap.Up(-1)].Use, "in the gap, as low as one lands");
						Assert.AreNotEqual(CellUse.Empty, plan[to.Up()].Use, "over where one lands");
					}
				}
			}
		}

		private static List<Cell> Marked(DungeonPlan plan, DungeonSpace space, RoomMarkKind kind) => plan.RoomMarks.Where(mark => mark.Space == space.Id && mark.Kind == kind).Select(mark => mark.Cell).ToList();

		[Test]
		public void EveryPrize_CanBeComeTo_AndComeBackFrom_AndEveryViewOnFoot([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			DungeonSpace space = Area(plan).Space;
			var walk = new DungeonWalk(plan);
			Cell start = walk.StandIn(plan.Spaces[plan.StartSpace]);
			var foot = new DungeonWalk.Means { Keys = -1, Secrets = true, OneWaysOpen = true };
			DungeonWalk.Means leaping = foot;
			leaping.Leaps = leaping.Rides = true;
			HashSet<Cell> walked = walk.Reach(start, foot), leapt = walk.Reach(start, leaping), back = walk.CanReturn(start, leapt, leaping);
			foreach (Cell at in Marked(plan, space, RoomMarkKind.Chest))
			{
				Assert.IsTrue(leapt.Contains(at), $"nobody comes to the prize at {at.X},{at.Y},{at.Z}");
				Assert.IsTrue(back.Contains(at), $"nobody comes back from the prize at {at.X},{at.Y},{at.Z}");
			}
			foreach (Cell at in Marked(plan, space, RoomMarkKind.View))
			{
				Assert.IsTrue(walked.Contains(at), $"one has to leap to the view at {at.X},{at.Y},{at.Z}");
			}
		}

		[Test]
		public void MostAreas_HaveACourseOfLeaps_WithAPrizeAtItsEnd_AndAView()
		{
			int courses = 0, views = 0;
			foreach (int design in Designs)
			{
				DungeonPlan plan = Plan(design, 3);
				DungeonSpace space = Area(plan).Space;
				var walk = new DungeonWalk(plan);
				var foot = new DungeonWalk.Means { Keys = -1, Secrets = true, OneWaysOpen = true, Rides = true };
				HashSet<Cell> walked = walk.Reach(walk.StandIn(plan.Spaces[plan.StartSpace]), foot);
				courses += Marked(plan, space, RoomMarkKind.Chest).Exists(at => !walked.Contains(at)) ? 1 : 0;
				views += Marked(plan, space, RoomMarkKind.View).Count > 0 ? 1 : 0;
			}
			Assert.Greater(courses, Designs.Length / 2, "with a prize only leaps lead to");
			Assert.Greater(views, Designs.Length * 2 / 3, "with a place to look out from");
		}

		[Test]
		public void APrizeStands_WhereverOneIsPromised_ButNoMoreThanAHandful([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			DungeonSpace space = Area(plan).Space;
			List<Cell> promised = Marked(plan, space, RoomMarkKind.Chest);
			int stand = DungeonPlacer.Place(plan, new PlainPieces()).Marks.Count(mark => mark.Kind == DungeonMarkKind.Chest && mark.Space == space.Id);
			Assert.That(stand, Is.InRange(Math.Min(promised.Count, 6), 8), $"{promised.Count} were promised");
		}

		/// <summary>Plain pieces, the caves' rock carved in one.</summary>
		private sealed class CarvedCaves : IDungeonPieceSet, IDungeonSculptSet
		{
			private readonly PlainPieces plain = new PlainPieces();

			public bool Sculpted(int kit) => kit == 0;
			public SpaceForm Form(int kit) => kit == 0 ? SpaceForm.Cave : SpaceForm.Built;
			public int Variants(int kit, DungeonRole role) => plain.Variants(kit, role);
			public float Weight(int kit, DungeonRole role, int variant) => plain.Weight(kit, role, variant);
			public bool Flat(int kit, DungeonRole role, int variant) => plain.Flat(kit, role, variant);
			public int FurnishingVariant(int kit, string piece, int variant) => plain.FurnishingVariant(kit, piece, variant);
			public IReadOnlyList<string> Uses(int kit) => plain.Uses(kit);
			public Color Fire(int kit) => plain.Fire(kit);
			public DungeonDressing.Measure? Furnishing(int kit, string piece) => plain.Furnishing(kit, piece);
		}

		[Test]
		public void WhereABuiltRoomOpensOnAGreatArea_ItsWallIsBrokenOut_MoreOftenInARuin()
		{
			var broken = new int[2];
			foreach (int design in Designs)
			{
				DungeonPlan plan = Plan(design, 3);
				float was = plan.Settings.Ruin;
				for (int ruined = 0; ruined < 2; ruined++)
				{
					plan.Settings.Ruin = ruined;
					foreach (ModularPiece piece in DungeonPlacer.Place(plan, new CarvedCaves()).Pieces)
					{
						if (piece.Slot < (int)DungeonRole.Breach || piece.Slot > (int)DungeonRole.BreachHigh)
						{
							continue;
						}
						broken[ruined]++;
						Assert.AreEqual(1, piece.Kit, "it is no built wall");
						int side = Mathf.RoundToInt(piece.Yaw / 90f) & 3;
						Vector3 at = piece.Position - Sides.Out(side) * 0.5f + Vector3.up;
						Cell one = new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt(at.y / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
						Assert.AreEqual(EdgeKind.Arch, plan[one][side], $"no way through at {one.X},{one.Y},{one.Z}");
						Assert.IsNotNull(AreaDesign.OfPreset(plan.Spaces[plan[one.Step(side)].Space].Preset) ?? AreaDesign.OfPreset(plan.Spaces[plan[one].Space].Preset), $"it leads to no great area at {one.X},{one.Y},{one.Z}");
					}
				}
				plan.Settings.Ruin = was;
			}
			Assert.Greater(broken[1], 0, "no wall is broken out");
			Assert.Greater(broken[1], broken[0]);
		}

		[Test]
		public void TheBlocksOfASpace_HaveEachOfItsCellsOnce([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			var sectors = new DungeonSectors(plan);
			foreach (DungeonSpace space in plan.Spaces)
			{
				(int first, int count) = sectors.Of(space.Id);
				foreach (Cell c in plan.AllCells())
				{
					if (plan[c].Space != space.Id)
					{
						continue;
					}
					int found = 0, where = -1;
					for (int i = first; i < first + count; i++)
					{
						DungeonSectors.Sector one = sectors[i];
						if (c.X >= one.From.X && c.X < one.To.X && c.Y >= one.From.Y && c.Y < one.To.Y && c.Z >= one.From.Z && c.Z < one.To.Z)
						{
							found++;
							where = i;
						}
					}
					Assert.AreEqual(1, found, $"{c.X},{c.Y},{c.Z}");
					Assert.AreEqual(where, sectors.Of(space.Id, DungeonPlan.World(c) + Vector3.up * 2f), $"{c.X},{c.Y},{c.Z}");
				}
			}
		}

		[Test]
		public void TheBlocksOfItsRock_CloseUp_WithoutAGapToFallThrough()
		{
			DungeonPlan plan = Plan(1, 3);
			DungeonSpace space = Area(plan).Space;
			SculptField field = Rock(plan, space, out int kit);
			Assert.IsNotNull(field);
			var sectors = new DungeonSectors(plan);
			(int first, int count) = sectors.Of(space.Id);
			Assert.Greater(count, 1, "it is not cut into blocks");
			var open = new Dictionary<(Vector3Int, Vector3Int), int>();
			for (int i = first; i < first + count; i++)
			{
				SculptSkin skin = DungeonSculpt.Make(field, sectors[i], SkinParts.Solid);
				CollectionAssert.IsEmpty(skin.Faults);
				Edges(skin.SolidPositions, skin.SolidTriangles, open);
			}
			var whole = new Dictionary<(Vector3Int, Vector3Int), int>();
			SculptSkin one = DungeonSculpt.Make(plan, space.Id, kit, SculptLook.Of(SculptStyle.Rock), false);
			Edges(one.SolidPositions, one.SolidTriangles, whole);
			// What is open in one piece are its ways out; in blocks it has to be those and no others.
			Assert.AreEqual(whole.Count, open.Count);
		}

		private static void Edges(Vector3[] positions, int[] triangles, Dictionary<(Vector3Int, Vector3Int), int> open)
		{
			Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
			for (int i = 0; i < triangles.Length; i++)
			{
				Vector3Int a = Key(positions[triangles[i]]), b = Key(positions[triangles[i % 3 == 2 ? i - 2 : i + 1]]);
				if (a == b)
				{
					continue;
				}
				if (open.TryGetValue((b, a), out int back))
				{
					if (back == 1)
					{
						open.Remove((b, a));
					}
					else
					{
						open[(b, a)] = back - 1;
					}
				}
				else
				{
					open[(a, b)] = open.TryGetValue((a, b), out int same) ? same + 1 : 1;
				}
			}
		}

		[Test]
		public void ABlockWithNothingOfAKit_IsEmpty_AndNoFault()
		{
			DungeonPlan plan = Plan(1, 3);
			DungeonSpace space = Area(plan).Space;
			SculptField field = Rock(plan, space, out _);
			var far = new DungeonSectors.Sector { Space = space.Id, From = new Cell(plan.SizeX + 200, 0, 0), To = new Cell(plan.SizeX + 208, 8, 8) };
			SculptSkin skin = DungeonSculpt.Make(field, far, SkinParts.All);
			Assert.IsEmpty(skin.SolidTriangles);
			Assert.IsNull(skin.Near);
		}

		[Test]
		public void WhatStandsInAnArea_IsTheSameEverywhere_AndAsSolidForAServer([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			AreaSurface area = Area(plan);
			AreaWorks one = AreaWorks.Of(area), other = AreaWorks.Of(Area(DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan))));
			Assert.Greater(one.Count, 40, "it is bare");
			Assert.AreEqual(one.Count, other.Count);
			var looks = new[] { SculptLook.Of(SculptStyle.Rock), SculptLook.Of(SculptStyle.Rock) };
			AreaRock rock = new AreaRock(plan, area.Space.Id, looks);
			var solid = new WorkMesh(true);
			for (int i = 0; i < one.Count; i++)
			{
				Assert.AreEqual(one.PlaceOf(i), other.PlaceOf(i));
				if (!one.Stops(i))
				{
					continue;
				}
				// A server makes them as from afar, a client as from near by: whoever stands on one stands on the same.
				var served = new WorkMesh(true);
				var seen = new WorkMesh(false);
				one.Make(i, rock, served, null);
				one.Make(i, rock, seen, null);
				CollectionAssert.AreEqual(seen.SolidPositions, served.SolidPositions, $"thing {i}");
				CollectionAssert.AreEqual(seen.SolidTriangles, served.SolidTriangles, $"thing {i}");
				one.Solid(i, rock, solid);
			}
			Assert.That(solid.SolidTriangles.Count / 3, Is.InRange(1, 40000), "what a server holds of all that stands in it");
			var lights = new List<DungeonFlame>();
			var others = new List<DungeonFlame>();
			one.Glows(lights);
			other.Glows(others);
			CollectionAssert.AreEqual(lights.Select(l => l.Position), others.Select(l => l.Position));
			Assert.That(lights.Count, Is.InRange(1, 1000), "how many lights it has");
		}

		[Test]
		public void WhoeverFallsIn_IsKnown_AndHasAPlaceToGoBackTo([ValueSource(nameof(Designs))] int design)
		{
			DungeonPlan plan = Plan(design, 3);
			AreaSurface area = Area(plan);
			// A dungeon stands somewhere in the world, larger or smaller than it was planned.
			Matrix4x4 there = Matrix4x4.TRS(new Vector3(300f, -40f, 120f), Quaternion.identity, Vector3.one * 1.25f);
			List<DungeonPit> pits = DungeonPit.Of(plan, there);
			Assert.AreEqual(area.Design.Deadly ? 1 : 0, pits.Count);
			if (pits.Count == 0)
			{
				return;
			}
			int fallen = 0;
			foreach (Cell c in plan.AllCells())
			{
				Vector3 at = plan.Stand(c);
				if (plan[c].Space == area.Space.Id && plan[c].Use == CellUse.Floor)
				{
					Assert.IsFalse(pits[0].Holds(there.MultiplyPoint3x4(at)), $"one stands in it at {c}");
				}
				if (!area.Open(c.X, c.Z) || c.Y != area.Bottom)
				{
					continue;
				}
				fallen++;
				at.y = area.Height;
				Assert.IsFalse(pits[0].Holds(there.MultiplyPoint3x4(at + Vector3.up)), $"over it at {c}");
				Assert.IsTrue(pits[0].Holds(there.MultiplyPoint3x4(at + Vector3.down)), $"in it at {c}");
				Assert.IsTrue(pits[0].Holds(there.MultiplyPoint3x4(at + Vector3.down * 300f)), $"far under it at {c}");
			}
			Assert.Greater(fallen, 0, "nobody could fall in");
			// A shelf of its wall no way leads back from is as good as fallen in.
			foreach (Cell c in plan.AllCells())
			{
				if (area.IsLost(c))
				{
					Assert.IsTrue(AreaSurface.IsShelf(plan, c), $"the shelf at {c}");
					Assert.IsTrue(pits[0].Holds(there.MultiplyPoint3x4(DungeonPlan.World(c) + Vector3.up * 0.4f)), $"on the shelf at {c}");
					Assert.IsFalse(pits[0].Holds(there.MultiplyPoint3x4(DungeonPlan.World(c) + Vector3.up * 3f)), $"over the shelf at {c}");
				}
			}
			Vector3 shore = there.inverse.MultiplyPoint3x4(pits[0].Shore(there.MultiplyPoint3x4(new Vector3(plan.SizeX * 2.5f, area.Height - 3f, plan.SizeZ * 2.5f))));
			Cell stood = new Cell(Mathf.FloorToInt(shore.x / DungeonPlan.CellSize), Mathf.FloorToInt(shore.y / DungeonPlan.StoreyHeight), Mathf.FloorToInt(shore.z / DungeonPlan.CellSize));
			Assert.IsFalse(pits[0].Holds(there.MultiplyPoint3x4(shore)));
			Assert.AreEqual(CellUse.Floor, plan[stood].Use, "where one is put back");
		}

		[Test]
		public void AShelfOfTheWall_HasAFloor_WhereItIsBuiltFromPieces([Values(9, 25, 10, 5)] int design)
		{
			if (AreaDesigns.All.All(made => made.Number != design))
			{
				Assert.Ignore("not among the designs here");
			}
			int shelves = 0;
			for (ulong seed = 1; seed <= 3; seed++)
			{
				DungeonPlan plan = Plan(design, seed);
				AreaSurface area = Area(plan);
				var laid = new HashSet<Cell>(DungeonPlacer.Place(plan, new PlainPieces()).Pieces.Where(piece => piece.Slot == (int)DungeonRole.Floor)
					.Select(piece => new Cell(Mathf.FloorToInt(piece.Position.x / DungeonPlan.CellSize), Mathf.FloorToInt((piece.Position.y + 0.5f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(piece.Position.z / DungeonPlan.CellSize))));
				foreach (Cell c in plan.AllCells())
				{
					if (plan[c].Space == area.Space.Id && AreaSurface.IsShelf(plan, c))
					{
						shelves += c.Y > area.Bottom ? 1 : 0;
						Assert.AreEqual(c.Y > area.Bottom || !area.Design.Deadly, laid.Contains(c), $"seed {seed}: the shelf at {c}");
					}
				}
			}
			Assert.Greater(shelves, 0, "there was none to look at");
		}

		[Test]
		public void EveryLand_HasAnAreaOfItsOwn_AndADungeonTakesIt()
		{
			foreach (string land in BiomeSuites.All.Select(suite => suite.Biome).Distinct())
			{
				Assert.IsTrue(AreaDesigns.All.Any(design => design.Suits("Dungeons/Kit/" + land + " - Cave")), $"{land} has no great area");
			}
			var settings = new DungeonSettings { MainRooms = 8, SideRooms = 3, Floors = 6, Areas = 1, Mix = new DungeonMix { Kits = new List<DungeonMixKit> { new DungeonMixKit { Kit = "Dungeons/Kit/Glacier - Cave", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Cave } } } } };
			for (ulong seed = 1; seed <= 4; seed++)
			{
				AreaDesign got = DungeonGenerator.Generate(settings, seed).Spaces.Select(space => AreaDesign.OfPreset(space.Preset)).First(design => design != null);
				CollectionAssert.Contains(got.Lands, "Glacier", got.Name);
			}
		}

		[Test]
		public void AGreatArea_HasWallsAndARoof_EvenWhereTheWayToItIsUnderTheSky([Values(1, 79)] int design)
		{
			var kits = new List<DungeonMixKit>
			{
				new DungeonMixKit { Kit = "Cave", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Cave, SpaceForm.Open } },
				new DungeonMixKit { Kit = "Built", Share = 1f, Forms = new List<SpaceForm> { SpaceForm.Built, SpaceForm.Open } },
			};
			int laid = 0, open = 0;
			for (ulong seed = 1; seed <= 8; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design }, Mix = new DungeonMix { Kits = kits, Changes = 2 } }, seed);
				open += plan.Spaces.Count(space => space.Form == SpaceForm.Open);
				foreach (DungeonSpace space in plan.Spaces.Where(space => AreaDesign.OfPreset(space.Preset) != null))
				{
					laid++;
					Assert.AreNotEqual(SpaceForm.Open, space.Form, $"seed {seed}: it has neither walls nor a roof");
				}
			}
			Assert.Greater(laid, 5, "too few areas to say anything");
			Assert.Greater(open, 0, "no way of theirs is under the sky");
		}

		[Test]
		public void AGlide_NeitherJumpsNorJerks()
		{
			var line = new List<Vector3>();
			var views = new List<Vector3>();
			for (int i = 0; i <= 4000; i++)
			{
				float t = i / 4000f * 9f;
				line.Add(new Vector3(Mathf.Cos(t) * 55f, 120f - t * 11f, Mathf.Sin(t) * 40f));
				// What there is to see lies now on one side and now on the other.
				views.Add(Quaternion.Euler(8f, -t * Mathf.Rad2Deg + (i / 700 % 2 == 0 ? 30f : -40f), 0f) * Vector3.forward);
			}
			CinematicWay way = CinematicWay.Glide(line, views, 11f, 11f);
			Assert.Less(way.QuickestTurnSeen(), 30f, "how fast it turns");
			way.Pose(0f, out Vector3 at, out Quaternion look);
			Vector3 before = Vector3.zero;
			for (float t = 1f / 60f; t < way.Seconds; t += 1f / 60f)
			{
				way.Pose(t, out Vector3 now, out Quaternion turned);
				Vector3 speed = (now - at) * 60f;
				Assert.Less(speed.magnitude, 11.6f, $"too fast at {t:0.0} s");
				Assert.Less((speed - before).magnitude * 60f, 14f, $"it jerks at {t:0.0} s");
				Assert.Less(Quaternion.Angle(look, turned) * 60f, 45f, $"it swings at {t:0.0} s");
				before = speed;
				at = now;
				look = turned;
			}
			Assert.Less(Vector3.Distance(at, line[line.Count - 1]), 0.1f, "where it ends");
		}
	}
}
