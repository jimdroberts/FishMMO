using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>Buildings that stand in great areas, and the chambers that lead from one room to the next.</summary>
	public class DungeonBuildingTests
	{
		private static readonly Dictionary<int, DungeonPlan> plans = new Dictionary<int, DungeonPlan>();

		private static IEnumerable<int> Buildings() => AreaDesigns.All.Where(design => design.Monument != MonumentKind.None).Select(design => design.Number);

		/// <summary>A dungeon with a building of that design in it: the first of a few seeds that has room for one.</summary>
		private static DungeonPlan Plan(int design)
		{
			if (!plans.TryGetValue(design, out DungeonPlan plan))
			{
				for (ulong seed = 1; seed <= 8; seed++)
				{
					plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { design } }, seed);
					if (Made(plan, design) > 150)
					{
						break;
					}
				}
				plans[design] = plan;
			}
			return plan;
		}

		private static DungeonSpace Hall(DungeonPlan plan, int design) => plan.Spaces.FirstOrDefault(space => AreaDesign.OfPreset(space.Preset)?.Number == design);

		private static int Made(DungeonPlan plan, int design) => Hall(plan, design)?.Floors.Count(cell => plan[cell].Made) ?? 0;

		[OneTimeTearDown]
		public void Forget() => plans.Clear();

		[Test]
		public void EveryKindOfBuilding_IsThere()
		{
			CollectionAssert.AreEquivalent(Enum.GetValues(typeof(MonumentKind)).Cast<MonumentKind>().Where(kind => kind != MonumentKind.None), AreaDesigns.All.Select(design => design.Monument).Where(kind => kind != MonumentKind.None).Distinct());
		}

		[Test]
		public void ABuilding_Stands_AndCanBeWalkedFromTopToBottom([ValueSource(nameof(Buildings))] int design)
		{
			DungeonPlan plan = Plan(design);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
			List<Cell> floors = Hall(plan, design).Floors.Where(cell => plan[cell].Made).ToList();
			Assert.Greater(floors.Count, 150, "floors of the building");
			Assert.Greater(floors.Select(cell => cell.Y).Distinct().Count(), 3, "storeys with floors");
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = -1, Secrets = true, Holes = true, Leaps = true };
			HashSet<Cell> reached = new HashSet<Cell>(walk.Reach(walk.StandIn(plan.Spaces[plan.StartSpace]), means));
			Assert.That(floors.Where(cell => plan[cell].Use == CellUse.Floor && !walk.IsBlocked(cell) && !reached.Contains(cell)), Is.Empty, "floors nobody gets to");
		}

		/// <summary>In every land of its own, whatever the size: a hall made for a building that stands empty is a plain cavern.</summary>
		[Test]
		public void AHallMadeForABuilding_HasIt([ValueSource(nameof(Buildings))] int design)
		{
			var empty = new System.Collections.Concurrent.ConcurrentBag<string>();
			var jobs = AreaDesigns.Get(design).Lands.Take(3).SelectMany(land => new ulong[] { 1, 2 }.Select(seed => (land, seed))).ToList();
			System.Threading.Tasks.Parallel.ForEach(jobs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, job =>
			{
				DungeonSettings settings = BiomeSuites.Find(job.land).Presets.Last().Settings.Clone();
				settings.AreaKinds = new List<int> { design };
				DungeonPlan plan = DungeonGenerator.Generate(settings, job.seed);
				foreach (DungeonSpace hall in plan.Spaces.Where(space => AreaDesign.OfPreset(space.Preset)?.Number == design && !space.Floors.Any(cell => plan[cell].Made)))
				{
					empty.Add($"{job.land} {job.seed}: {hall.SizeX}x{hall.SizeZ}x{hall.Height}");
				}
			});
			Assert.That(empty, Is.Empty);
		}

		[Test]
		public void EveryLandOfADesign_IsABiome()
		{
			Assert.That(AreaDesigns.All.SelectMany(design => design.Lands.Where(land => BiomeSuites.Find(land) == null).Select(land => $"{design.Number} {design.Name}: {land}")), Is.Empty);
		}

		[Test]
		public void ABuilding_ComesOutOfItsBytesAsItWentIn([ValueSource(nameof(Buildings))] int design)
		{
			DungeonPlan plan = Plan(design), read = DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));
			int other = 0;
			foreach (Cell c in plan.AllCells())
			{
				other += plan[c].Use != read[c].Use || plan[c].Made != read[c].Made || plan[c].Rise != read[c].Rise ? 1 : 0;
			}
			Assert.AreEqual(0, other, "cells that read otherwise");
		}

		[Test]
		public void ABuilding_IsDressedAlikeForEverybody([ValueSource(nameof(Buildings))] int design)
		{
			DungeonPlan plan = Plan(design), read = DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));
			AreaWorks one = Works(plan, design), other = Works(read, design);
			Assert.Greater(one.Count, 500);
			Assert.AreEqual(one.Count, other.Count);
			for (int i = 0; i < one.Count; i++)
			{
				Assert.AreEqual(one.NameOf(i), other.NameOf(i), $"thing {i}");
				Assert.AreEqual(one.PlaceOf(i), other.PlaceOf(i), $"thing {i}");
			}
			Assert.IsNotNull(one.LandmarkAt);
		}

		private static AreaWorks Works(DungeonPlan plan, int design) => AreaWorks.Of(AreaSurface.Of(plan).First(area => area.Design.Number == design));

		[Test]
		public void AFlight_GoesThroughSomeOfTheBuildings()
		{
			int through = 0;
			foreach (int design in Buildings())
			{
				DungeonPlan plan = Plan(design);
				DungeonFlightPath.TourHall hall = DungeonFlightPath.Halls(plan).Find(each => each.Design?.Number == design);
				List<Cell> way = hall != null ? DungeonFlightPath.Turnings(plan, hall) : null;
				if (way == null)
				{
					continue;
				}
				through++;
				Assert.AreEqual(hall.Out, way[way.Count - 1]);
				Assert.IsTrue(way.All(cell => plan[cell].Space == hall.Space.Id), "it leaves the hall");
			}
			Assert.GreaterOrEqual(through, 7, "buildings one is taken through");
		}

		// ── Linking chambers ──────────────────────────────────────────

		private static DungeonSettings Linked(float links, params int[] kinds) => new DungeonSettings { MainRooms = 9, SideRooms = 4, Floors = 5, Passages = 1f, Links = links, LinkKinds = kinds.ToList() };

		private static List<LinkKind> Links(DungeonPlan plan) => plan.Spaces.Select(space => LinkChambers.KindOf(space.Preset)).Where(kind => kind != 0).ToList();

		[Test]
		public void EveryLinkingChamber_IsLaidWhenAskedFor_AndNoOtherThen([Values] LinkKind kind)
		{
			int laid = 0;
			for (ulong seed = 1; seed <= 6; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(Linked(1f, (int)kind), seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, $"seed {seed}: " + string.Join("; ", report.Errors));
				List<LinkKind> links = Links(plan);
				laid += links.Count;
				Assert.That(links, Is.All.EqualTo(kind));
			}
			Assert.Greater(laid, 2, LinkChambers.NameOf(kind));
		}

		[Test]
		public void WithoutLinkingChambers_ThereAreNone_AndWithThemThereAreSeveralKinds()
		{
			var kinds = new HashSet<LinkKind>();
			for (ulong seed = 1; seed <= 5; seed++)
			{
				Assert.IsEmpty(Links(DungeonGenerator.Generate(Linked(0f), seed)));
				kinds.UnionWith(Links(DungeonGenerator.Generate(Linked(1f), seed)));
			}
			Assert.Greater(kinds.Count, 4);
		}

		[Test]
		public void LinkingChambers_ArePickedInTheList_AndTakenOutAgain()
		{
			var settings = new DungeonSettings();
			void Pick(string name) => DungeonsPage.LinkEntries(settings, number => DungeonsPage.ToggleLink(settings, number)).First(entry => entry.Name == name).Pick();
			Assert.AreEqual("Any kind of linking chamber", DungeonsPage.LinkWords(settings));
			Assert.AreEqual(Enum.GetValues(typeof(LinkKind)).Length + 1, DungeonsPage.LinkEntries(settings, null).Count);
			Pick(LinkChambers.NameOf(LinkKind.Cloister));
			CollectionAssert.AreEqual(new[] { (int)LinkKind.Cloister }, settings.LinkKinds);
			Assert.AreEqual(LinkChambers.NameOf(LinkKind.Cloister), DungeonsPage.LinkWords(settings));
			DungeonSettings copy = settings.Clone();
			Pick(LinkChambers.NameOf(LinkKind.Cloister) + " (in it)");
			Assert.IsEmpty(settings.LinkKinds);
			Assert.AreEqual(1, copy.LinkKinds.Count, "a copy keeps its own");
		}
	}
}
