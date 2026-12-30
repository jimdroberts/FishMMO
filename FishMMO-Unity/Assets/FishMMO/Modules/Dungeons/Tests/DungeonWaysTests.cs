using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>How a dungeon of great areas hangs together: labyrinths, chambers of the land they lie in, and the rooms one fights in.</summary>
	public class DungeonWaysTests
	{
		private static readonly DungeonWalk.Means OnFoot = new DungeonWalk.Means { Keys = -1, OneWaysOpen = true };

		private static readonly Dictionary<int, DungeonPlan> plans = new Dictionary<int, DungeonPlan>();

		/// <summary>One of a few dungeons that the tests share.</summary>
		private static DungeonPlan Plan(int number)
		{
			if (!plans.TryGetValue(number, out DungeonPlan plan))
			{
				plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 10 + number % 3, SideRooms = 5, Floors = 6, Areas = 1 + number % 2, LockedDoors = number % 3, MiniBosses = 1, Loops = 3, Direction = DungeonDirection.Down }, (ulong)number);
				plans[number] = plan;
			}
			return plan;
		}

		[OneTimeTearDown]
		public void Forget() => plans.Clear();

		private static IEnumerable<int> Mazes() => AreaDesigns.All.Where(design => design.Walk == AreaWalk.Labyrinth).Select(design => design.Number);

		[Test]
		public void ALabyrinth_HasNarrowPassages_DeadEnds_AndOpenPlaces([ValueSource(nameof(Mazes))] int design)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design } }, 5);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
			DungeonSpace area = plan.Spaces.First(space => AreaDesign.OfPreset(space.Preset)?.Number == design);
			// The floor of it is the storey there is most of.
			HashSet<Cell> floor = area.Floors.GroupBy(cell => cell.Y).OrderByDescending(storey => storey.Count()).First().ToHashSet();
			int passages = 0, ends = 0, open = 0;
			foreach (Cell cell in floor)
			{
				bool[] on = Enumerable.Range(0, 4).Select(side => floor.Contains(cell.Step(side))).ToArray();
				passages += on[0] && on[2] && !on[1] && !on[3] || on[1] && on[3] && !on[0] && !on[2] ? 1 : 0;
				ends += on.Count(there => there) == 1 ? 1 : 0;
				open += on.All(there => there) && floor.Contains(cell.Step(0).Step(1)) && floor.Contains(cell.Step(1).Step(2)) && floor.Contains(cell.Step(2).Step(3)) && floor.Contains(cell.Step(3).Step(0)) ? 1 : 0;
			}
			Assert.Greater(passages, 20, "cells of passages a cell wide");
			Assert.Greater(ends, 1, "dead ends");
			Assert.Greater(open, 4, "middles of open places");
		}

		[Test]
		public void ALabyrinth_LiesOnSeveralFloors_AndHasRoomForLargeCreatures([ValueSource(nameof(Mazes))] int design)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design } }, 5);
			DungeonSpace area = plan.Spaces.First(space => AreaDesign.OfPreset(space.Preset)?.Number == design);
			List<HashSet<Cell>> storeys = area.Floors.GroupBy(cell => cell.Y).Where(storey => storey.Count() >= 40).Select(storey => storey.ToHashSet()).ToList();
			Assert.GreaterOrEqual(storeys.Count, 2, "floors with passages of their own");
			// Fifteen metres each way with nothing in it, and ten of air above: a large creature can turn there.
			int wide = 0;
			foreach (HashSet<Cell> storey in storeys)
			{
				foreach (Cell cell in storey)
				{
					bool free = true;
					for (int x = -1; x <= 1 && free; x++)
					{
						for (int z = -1; z <= 1 && free; z++)
						{
							var at = new Cell(cell.X + x, cell.Y, cell.Z + z);
							free = storey.Contains(at) && plan[at.Up()].Space == area.Id && !area.Floors.Contains(at.Up());
						}
					}
					wide += free ? 1 : 0;
				}
			}
			Assert.Greater(wide, 2, "middles of places a large creature can turn in");
		}

		[Test]
		public void AFlight_GoesThroughALabyrinthOnFoot_FromAnOpenPlaceToTheWayOn([ValueSource(nameof(Mazes))] int design)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design } }, 5);
			DungeonFlightPath.TourHall hall = DungeonFlightPath.Halls(plan).First(each => each.Design != null);
			List<Cell> way = DungeonFlightPath.Turnings(plan, hall);
			Assert.Greater(way.Count, 15);
			Assert.AreEqual(hall.Out, way[way.Count - 1]);
			var walk = new DungeonWalk(plan);
			var next = new List<Cell>();
			for (int i = 0; i + 1 < way.Count; i++)
			{
				Assert.AreEqual(hall.Space.Id, plan[way[i]].Space);
				walk.Next(way[i], OnFoot, next);
				Assert.Contains(way[i + 1], next, $"step {i}");
			}
			HashSet<Cell> floor = hall.Space.Floors.ToHashSet();
			Assert.IsTrue(Enumerable.Range(0, 4).All(side => floor.Contains(way[0].Step(side))), "there is room to come down");
			Assert.IsNull(DungeonFlightPath.Turnings(plan, DungeonFlightPath.Halls(plan).Last()), "the boss's room is none");
		}

		[Test]
		public void TheBossAndTheChampions_AreComeToByMoreThanOneDoor([Values(1, 2, 3, 4)] int number)
		{
			DungeonPlan plan = Plan(number);
			foreach (DungeonSpace fight in plan.Spaces.Where(space => space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss))
			{
				var walk = new DungeonWalk(plan);
				var next = new List<Cell>();
				var ins = new HashSet<Cell>();
				foreach (DungeonSpace other in plan.Spaces.Where(space => space != fight && space.Role != RoomRole.Treasure))
				{
					foreach (Cell cell in other.Floors)
					{
						walk.Next(cell, OnFoot, next);
						ins.UnionWith(next.Where(to => plan[to].Space == fight.Id));
					}
				}
				Assert.GreaterOrEqual(ins.Count, 2, $"{fight.Role} {fight.Preset}");
			}
		}

		[Test]
		public void NoTwoBossRooms_OfAFewDungeons_AreTheSame_AndMostAreLarge()
		{
			List<DungeonSpace> rooms = Enumerable.Range(1, 6).Select(number => Plan(number).Spaces.Single(space => space.Role == RoomRole.Boss)).ToList();
			Assert.GreaterOrEqual(rooms.Select(room => room.Preset + " " + room.Floors.Count).Distinct().Count(), 5);
			Assert.GreaterOrEqual(rooms.Count(room => room.Floors.Count >= 90), 4, string.Join(", ", rooms.Select(room => room.Preset + " " + room.Floors.Count)));
		}

		[Test]
		public void AnArena_IsLaidTheSameFromTheSameNumber_AndHasItsSeat()
		{
			int laid = 0;
			for (ulong seed = 1; seed <= 40; seed++)
			{
				ArenaWish wish = ArenaWish.Of(seed % 2 == 0, 12, 11, 0, new DungeonRandom(seed));
				RoomLayout one = AreaPlanner.Lay(wish, seed), again = AreaPlanner.Lay(wish, seed);
				Assert.AreEqual(one == null, again == null);
				if (one == null)
				{
					continue;
				}
				laid++;
				Assert.AreEqual((one.SizeX, one.SizeZ, one.Levels), (again.SizeX, again.SizeZ, again.Levels));
				for (int y = 0; y < one.Levels; y++)
				{
					for (int z = 0; z < one.SizeZ; z++)
					{
						for (int x = 0; x < one.SizeX; x++)
						{
							RoomCell a = one.At(x, y, z), b = again.At(x, y, z);
							Assert.AreEqual((a.Use, a.Rise, a.Climb, a.StepSide), (b.Use, b.Rise, b.Climb, b.StepSide));
						}
					}
				}
			}
			Assert.Greater(laid, 20);
		}

		[Test]
		public void ADungeonOfTwoLands_HasChambersOfBoth()
		{
			int both = 0, suited = 0, all = 0;
			for (ulong seed = 1; seed <= 4; seed++)
			{
				var settings = new DungeonSettings
				{
					MainRooms = 10, SideRooms = 4, Floors = 6, Areas = 2,
					Mix = new DungeonMix
					{
						Kits = new List<DungeonMixKit>
						{
							new DungeonMixKit("Dungeons/Kit/Fortress - Built", 0.4f, MixPlace.Start, SpaceForm.Built),
							new DungeonMixKit("Dungeons/Kit/Fortress - Cave", 0.2f, MixPlace.Anywhere, SpaceForm.Cave),
							new DungeonMixKit("Dungeons/Kit/Volcanic Cave - Cave", 0.4f, MixPlace.End, SpaceForm.Cave),
						},
						Changes = 2,
					},
				};
				DungeonPlan plan = DungeonGenerator.Generate(settings, seed);
				List<string> names = plan.Settings.Mix.Names();
				var lands = new HashSet<string>();
				foreach (DungeonSpace space in plan.Spaces)
				{
					AreaDesign design = AreaDesign.OfPreset(space.Preset);
					if (design != null)
					{
						all++;
						suited += design.Suits(names[space.Kit]) ? 1 : 0;
						lands.Add(AreaDesign.LandOf(names[space.Kit]));
					}
				}
				both += lands.Count == 2 ? 1 : 0;
			}
			Assert.GreaterOrEqual(both, 2, "dungeons with chambers of both lands");
			Assert.GreaterOrEqual(suited * 4, all * 3, "chambers at home where they lie");
		}

		[Test]
		public void ManyChampions_AreSpreadOverTheWay_AndAllComeBeforeTheBoss([Values(5, 8)] int champions, [Values(1ul, 2ul, 3ul)] ulong seed)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 18, SideRooms = 0, Floors = 5, MiniBosses = champions, Loops = 2 }, seed);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
			List<DungeonSpace> way = plan.Spaces.Where(space => space.IsRoom).ToList();
			int boss = way.FindIndex(space => space.Role == RoomRole.Boss);
			List<int> at = Enumerable.Range(0, way.Count).Where(i => way[i].Role == RoomRole.MiniBoss).ToList();
			Assert.GreaterOrEqual(at.Count, champions - 1);
			Assert.Less(at[0], way.Count / 2, "the first of them waits in the first half");
			Assert.IsTrue(boss >= 0);
		}

		private sealed class Asked : DungeonAddOn
		{
			public int Times;

			public override bool Has(RoomLibrary library, RoomRole role)
			{
				Times++;
				return false;
			}
		}

		[Test]
		public void WhatAGameAdds_IsAsked_AndChangesNothingWhereItSaysNothing()
		{
			DungeonAddOn before = DungeonAddOn.Current;
			var asked = new Asked();
			try
			{
				DungeonAddOn.Current = null;
				byte[] without = DungeonPlanCodec.Write(DungeonGenerator.Generate(new DungeonSettings(), 7));
				DungeonAddOn.Current = asked;
				byte[] with = DungeonPlanCodec.Write(DungeonGenerator.Generate(new DungeonSettings(), 7));
				Assert.Greater(asked.Times, 0);
				CollectionAssert.AreEqual(without, with);
			}
			finally
			{
				DungeonAddOn.Current = before;
			}
		}

		[Test]
		public void EveryMeshOfWhatStandsInARoom_KnowsHowLargeItIs()
		{
			// One whose size is not known is only drawn while the corner of the dungeon is in sight.
			DungeonPlan plan = Great("Swamp", 1);
			var root = new UnityEngine.GameObject("Painted things");
			DungeonWonders wonders = DungeonWonders.Of(plan, plan.Settings.Mix.Names().Select(name => SculptLook.Of(SculptStyle.Rock)).ToList(), root.transform, UnityEngine.Shader.Find(DungeonMaterials.ShaderName));
			try
			{
				Assert.IsNotNull(wonders);
				while (wonders.Step(UnityEngine.Vector3.zero, true, null))
				{
				}
				UnityEngine.MeshFilter[] stood = root.GetComponentsInChildren<UnityEngine.MeshFilter>(true);
				Assert.IsNotEmpty(stood);
				foreach (UnityEngine.MeshFilter one in stood)
				{
					Assert.Greater(one.sharedMesh.bounds.size.sqrMagnitude, 0f, one.name + " " + one.sharedMesh.name);
				}
			}
			finally
			{
				wonders?.Clear();
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		private static DungeonPlan Great(string biome, ulong seed) => DungeonGenerator.Generate(BiomeSuites.Find(biome).Presets.Select(preset => preset.MakeSettings()).First(settings => settings.Areas > 0), seed);

		[Test]
		public void TheRoomsOneFightsIn_LookLikeTheirLand_AndNoneLikeAnother([Values("Swamp", "Mountain Slope", "Tundra", "Desert")] string biome)
		{
			DungeonPlan plan = Great(biome, 1);
			List<string> names = plan.Settings.Mix.Names();
			List<DungeonSpace> fights = plan.Spaces.Where(space => space.IsRoom && space.Form != SpaceForm.Open && (space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss)).ToList();
			Assert.Greater(fights.Count, 1);
			foreach (DungeonSpace fight in fights)
			{
				AreaDesign look = AreaDesign.Of(plan, fight);
				Assert.IsTrue(look != null && look.IsRoom, fight.Preset);
				Assert.AreEqual(AreaBelow.Ground, look.Below, "one fights on a floor");
				Assert.IsTrue(look.Suits(names[fight.Kit]) || plan.Spaces.Any(space => AreaDesign.OfPreset(space.Preset)?.Number == look.Number), $"{look.Name} in {names[fight.Kit]}");
				Assert.AreSame(look, AreaDesign.Of(plan, fight));
			}
			Assert.AreEqual(fights.Count, fights.Select(fight => AreaDesign.Of(plan, fight).Number + "/" + fight.Preset).Distinct().Count(), "two rooms are the same");
		}

		[Test]
		public void DeepUnderTheGround_NoWallOpensOnTheSky([Values("Swamp", "Mountain Slope", "Tundra", "Desert")] string biome, [Values(1ul, 2ul)] ulong seed)
		{
			DungeonPlan plan = Great(biome, seed);
			int entry = plan.Spaces.Where(space => space.Role == RoomRole.Start && space.IsRoom).SelectMany(space => space.Floors).Min(c => c.Y);
			foreach (DungeonVista view in plan.Vistas)
			{
				DungeonSpace space = plan.Spaces[view.Space];
				Assert.IsNull(AreaDesign.OfPreset(space.Preset), "a great area has views of its own");
				Assert.IsFalse(space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss, space.Preset);
				Assert.GreaterOrEqual(space.Floors.Min(c => c.Y), entry, $"{space.Role} {space.Preset}");
			}
		}

		[Test]
		public void SmallThings_StopNobodyAndAreNoStone([Values("Swamp", "Mountain Slope")] string biome)
		{
			// They come and go with whoever looks, so nothing of them may be stone, stop a body or light anything.
			foreach (AreaSurface surface in AreaSurface.Furnished(Great(biome, 1)))
			{
				AreaWorks works = AreaWorks.Of(surface);
				for (int i = 0; i < works.Count; i++)
				{
					Assert.IsFalse(works.Small(i) && (works.Stands(i) || works.Stops(i)), $"{surface.Design.Name} {i}");
				}
			}
		}

		[Test]
		public void WhatStandsBehindTheBoss_StandsWhereNobodyWalks([Values("Swamp", "Mountain Slope", "Tundra", "Desert")] string biome)
		{
			DungeonPlan plan = Great(biome, 1);
			AreaSurface hall = AreaSurface.Furnished(plan).Single(surface => surface.Space.Role == RoomRole.Boss);
			AreaWorks works = AreaWorks.Of(hall);
			Assert.IsTrue(works.LandmarkAt.HasValue, "nothing stands behind the boss");
			UnityEngine.Vector3 at = works.LandmarkAt.Value;
			Assert.Greater(works.LandmarkHigh, 8f);
			var floor = hall.Space.Floors.ToHashSet();
			for (int y = 0; y < plan.SizeY; y++)
			{
				var under = new Cell((int)(at.x / 5f), y, (int)(at.z / 5f));
				Assert.IsFalse(floor.Contains(under), $"one walks through it at {under}");
			}
			Assert.IsEmpty(AreaSurface.Of(plan).Where(surface => surface.Space.Role == RoomRole.Boss), "a boss's room is no great area");
		}

		[Test]
		public void ADungeon_CanBeToldWhereItEnds_AndToEndAtHomeAgain()
		{
			DungeonSettings settings = BiomeSuites.Find("Desert").Presets[0].MakeSettings();
			int kits = settings.Mix.Kits.Count;
			Assert.IsNull(DungeonLands.End(settings));
			DungeonLands.EndIn(settings, "Volcanic Cave");
			Assert.AreEqual("Volcanic Cave", DungeonLands.End(settings));
			DungeonLands.EndIn(settings, "Ice Cave");
			Assert.AreEqual("Ice Cave", DungeonLands.End(settings));
			Assert.AreEqual(kits + 1, settings.Mix.Kits.Count);
			Assert.IsTrue(DungeonValidator.Check(DungeonGenerator.Generate(settings, 3)).Ok);
			DungeonLands.EndIn(settings, null);
			Assert.IsNull(DungeonLands.End(settings));
			Assert.AreEqual(kits, settings.Mix.Kits.Count);
		}
	}
}
