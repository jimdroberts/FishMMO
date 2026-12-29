using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>What the Dungeons page works out before it draws: presets, the walked way, the words on the map, the numbers.</summary>
	public class DungeonMapTests
	{
		private static DungeonPlan Plan(ulong seed = 7) => DungeonGenerator.Generate(new DungeonSettings(), seed);

		[Test]
		public void EveryPreset_MakesDungeonsThatCanBeWalked([Values(0, 1, 2, 3, 4, 5)] int index)
		{
			DungeonPreset preset = DungeonPresets.All[index];
			var check = new DungeonDeepCheck(preset.Make(), 1, 25);
			check.Step(double.MaxValue);
			Assert.IsTrue(check.Finished);
			Assert.AreEqual(0, check.Failed, $"{preset.Name}: {check.FirstProblem}");
		}

		[Test]
		public void APreset_IsKnownAgain_UntilANumberIsChanged()
		{
			foreach (DungeonPreset preset in DungeonPresets.All)
			{
				DungeonSettings settings = preset.Make(new DungeonSettings { Ruin = 0.9f });
				Assert.AreSame(preset, DungeonPresets.Of(settings), preset.Name);
				Assert.AreEqual(0.9f, settings.Ruin, "ruin is part of the look, not of the shape");
				settings.SideRooms++;
				Assert.IsNull(DungeonPresets.Of(settings), preset.Name);
			}
			Assert.AreEqual(DungeonPresets.All.Count, DungeonPresets.All.Select(p => p.Name).Distinct().Count());
		}

		[Test]
		public void MakingAPreset_LeavesThePresetAlone()
		{
			DungeonPresets.Classic.Make().MainRooms = 24;
			Assert.AreNotEqual(24, DungeonPresets.Classic.Make().MainRooms);
		}

		[Test]
		public void TheTour_GoesFromTheEntranceToTheBossAndBack()
		{
			for (ulong seed = 1; seed <= 20; seed++)
			{
				DungeonPlan plan = Plan(seed);
				DungeonReport report = DungeonValidator.Check(plan);
				DungeonTour tour = DungeonTour.Of(plan);
				Assert.IsNotNull(tour);
				Vector3 start = DungeonTour.Middle(new DungeonWalk(plan).StandIn(plan.Spaces[plan.StartSpace]));
				Vector3 boss = DungeonTour.Middle(new DungeonWalk(plan).StandIn(plan.Spaces[plan.BossSpace]));
				Assert.AreEqual(start, tour.Points[0]);
				Assert.AreEqual(start, tour.Points[tour.Points.Count - 1]);
				Assert.Less((tour.At(tour.MetresToBoss) - boss).magnitude, 0.01f);
				// No step is shorter than a cell, and a flight is counted as three.
				Assert.GreaterOrEqual(tour.Metres + 0.1f, (report.WayIn + report.WayBack) * DungeonPlan.CellSize);
				int locks = plan.Doors.Count(d => d.Kind == EdgeKind.Locked);
				Assert.AreEqual(locks, tour.Stops.Count(s => s.Words.StartsWith("Key")), "every key is fetched on the way");
				Assert.AreEqual("Boss reached, walking back", tour.WordsAt(tour.Metres));
			}
		}

		[Test]
		public void TheTour_OnlyRisesAndFallsOnStairsAndSteps()
		{
			for (ulong seed = 1; seed <= 30; seed++)
			{
				DungeonPlan plan = Plan(seed);
				DungeonTour tour = DungeonTour.Of(plan);
				for (int i = 1; i < tour.Points.Count; i++)
				{
					Vector3 a = tour.Points[i - 1], b = tour.Points[i];
					Assert.GreaterOrEqual(tour.Distances[i], tour.Distances[i - 1]);
					if (!Mathf.Approximately(a.y, b.y))
					{
						var middle = (a + b) * 0.5f;
						var cell = new Cell(Mathf.FloorToInt(middle.x + (b.x - a.x) * 0.1f), Mathf.FloorToInt(Mathf.Min(a.y, b.y)), Mathf.FloorToInt(middle.z + (b.z - a.z) * 0.1f));
						Assert.IsTrue(plan[cell].Use == CellUse.Stair || plan[cell].Use == CellUse.Step, $"seed {seed}, at {cell}: {plan[cell].Use}");
					}
				}
			}
		}

		[Test]
		public void PointingAtADoorNamesIt_AndAtTheMiddleOfTheCellTheRoom()
		{
			for (ulong seed = 1; seed <= 12; seed++)
			{
				DungeonPlan plan = Plan(seed);
				var model = new DungeonMapModel(plan);
				foreach (DungeonDoor door in plan.Doors)
				{
					Vector3 at = DungeonTour.Middle(door.From) + Sides.Out(door.Side) * 0.45f;
					string words = model.Hit(door.From.Y, at.x, at.z).Words;
					Vector3 beyond = DungeonTour.Middle(door.From) + Sides.Out(door.Side) * 0.55f;
					Assert.AreEqual(words, model.Hit(door.From.Y, beyond.x, beyond.z).Words, "the same door from both sides");
					switch (door.Kind)
					{
						case EdgeKind.Locked:
							StringAssert.StartsWith($"Locked door {door.Lock + 1}", words);
							StringAssert.Contains(model.KeyRoom(door.Lock).Label, words);
							break;
						case EdgeKind.OneWay:
							StringAssert.Contains(DungeonMapModel.SideWords(Sides.Back(door.Side)), words);
							break;
						case EdgeKind.Secret:
							StringAssert.Contains("hidden", words);
							break;
						case EdgeKind.Arch:
							Assert.AreEqual("Doorway", words);
							break;
					}
				}
				foreach (DungeonSpace space in plan.Spaces)
				{
					Cell c = new DungeonWalk(plan).StandIn(space);
					DungeonMapHit hit = model.Hit(c.Y, c.X + 0.5f, c.Z + 0.5f);
					Assert.IsTrue(hit.Any);
					Assert.AreEqual(space.Id, hit.Space);
				}
			}
		}

		[Test]
		public void StairsAndHoles_LeadToTheirOtherEnd()
		{
			int holes = 0;
			for (ulong seed = 1; seed <= 12; seed++)
			{
				DungeonPlan plan = Plan(seed);
				var model = new DungeonMapModel(plan);
				foreach (DungeonStair stair in plan.Stairs)
				{
					Cell low = stair.Run(0), high = stair.Run(1).Up();
					DungeonMapHit up = model.Hit(low.Y, low.X + 0.5f, low.Z + 0.5f), down = model.Hit(high.Y, high.X + 0.5f, high.Z + 0.5f);
					Assert.AreEqual(stair.Head.Y, up.GoesTo);
					Assert.AreEqual(stair.Foot.Y, down.GoesTo);
					StringAssert.StartsWith("Stairs up", up.Words);
					StringAssert.StartsWith("Stairs down", down.Words);
				}
				foreach (DungeonHole hole in plan.Holes)
				{
					holes++;
					Assert.AreEqual(hole.Landing.Y, model.Hit(hole.Top.Y, hole.Top.X + 0.5f, hole.Top.Z + 0.5f).GoesTo);
				}
			}
			Assert.Greater(holes, 0);
		}

		[Test]
		public void OverRock_NothingIsSaid()
		{
			DungeonPlan plan = Plan();
			var model = new DungeonMapModel(plan);
			Assert.IsFalse(model.Hit(0, 0.5f, 0.5f).Any, "the grid has an empty cell all round");
			Assert.IsFalse(model.Hit(0, -40f, 900f).Any);
		}

		[Test]
		public void TheLines_CoverEverySideOnce()
		{
			DungeonPlan plan = Plan(3);
			var model = new DungeonMapModel(plan);
			for (int y = 0; y < plan.SizeY; y++)
			{
				var wanted = new Dictionary<EdgeKind, int>();
				int slanting = 0;
				for (int z = 0; z < plan.SizeZ; z++)
				{
					for (int x = 0; x < plan.SizeX; x++)
					{
						var c = new Cell(x, y, z);
						slanting += plan[c].Use != CellUse.Empty && plan[c].Cut != CellCut.None && plan[c].Cut != CellCut.Arc ? 1 : 0;
						for (int side = 2; side < 4; side++)
						{
							// Every side is some cell's south or west one: the grid has an empty cell all round.
							EdgeKind kind = plan[c].Use != CellUse.Empty ? plan[c][side] : plan[c.Step(side)].Use != CellUse.Empty ? plan[c.Step(side)][Sides.Back(side)] : EdgeKind.Open;
							// The wall of a corner taken off runs aslant or round instead; only the room next door still shows its own.
							if (kind == EdgeKind.Wall && (BehindTheCut(plan, c, side) || BehindTheCut(plan, c.Step(side), Sides.Back(side))))
							{
								continue;
							}
							wanted.TryGetValue(kind, out int count);
							wanted[kind] = count + 1;
						}
					}
				}
				foreach (EdgeKind kind in new[] { EdgeKind.Wall, EdgeKind.Rail, EdgeKind.Vista, EdgeKind.Arch, EdgeKind.Locked, EdgeKind.OneWay, EdgeKind.Secret })
				{
					wanted.TryGetValue(kind, out int count);
					float drawn = model.Floors[y].Lines.Where(l => l.Kind == kind && (l.X0 == l.X1 || l.Z0 == l.Z1)).Sum(l => Mathf.Abs(l.X1 - l.X0) + Mathf.Abs(l.Z1 - l.Z0));
					Assert.AreEqual(count, drawn, 0.01f, $"{kind} on floor {y}");
				}
				Assert.AreEqual(slanting, model.Floors[y].Lines.Count(l => l.X0 != l.X1 && l.Z0 != l.Z1), $"corners cut off on floor {y}");
			}
		}

		/// <summary>Whether only rock lies past this side, on the half of the cell its cut corner took away.</summary>
		private static bool BehindTheCut(DungeonPlan plan, Cell c, int side)
		{
			if (plan[c].Use == CellUse.Empty || plan[c.Step(side)].Use != CellUse.Empty)
			{
				return false;
			}
			switch (plan[c].Cut)
			{
				case CellCut.NorthEast: return side == 0 || side == 1;
				case CellCut.SouthEast: return side == 2 || side == 1;
				case CellCut.SouthWest: return side == 2 || side == 3;
				case CellCut.NorthWest: return side == 0 || side == 3;
				// A round wall takes the whole of the cells it passes, and those behind it.
				case CellCut.Arc: return true;
				default: return plan[c].Use == CellUse.Clipped;
			}
		}

		[Test]
		public void TheProjection_GoesThereAndBack([Values(false, true)] bool whole)
		{
			DungeonPlan plan = Plan();
			var model = new DungeonMapModel(plan);
			DungeonMapProjection view = DungeonMapProjection.Fit(plan, whole, model.Levels, new Vector2(500f, 380f), 20f);
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use != CellUse.Floor)
				{
					continue;
				}
				Vector2 on = view.Project(c.X + 0.25f, c.Y, c.Z + 0.75f), back = view.Unproject(on, c.Y);
				Assert.AreEqual(c.X + 0.25f, back.x, 0.01f);
				Assert.AreEqual(c.Z + 0.75f, back.y, 0.01f);
				Assert.IsTrue(on.x > 0f && on.y > 0f && on.x < 500f && on.y < 380f, "the whole map fits");
			}
			Vector2 point = new Vector2(123f, 77f);
			Vector2 before = view.Unproject(point, 1f), after = view.Zoomed(2.5f, point).Unproject(point, 1f);
			Assert.Less((before - after).magnitude, 0.01f, "zooming keeps the place under the pointer");
		}

		[Test]
		public void TheNumbers_AreThePlans()
		{
			DungeonPlan plan = Plan();
			var facts = new DungeonFacts(plan);
			Assert.IsTrue(facts.Ok);
			StringAssert.StartsWith("Checked", facts.ResultWords);
			Assert.AreEqual(plan.Spaces.Count(s => s.IsRoom), facts.Rooms);
			Assert.AreEqual(plan.Doors.Count(d => d.Kind == EdgeKind.Locked), facts.Locks);
			Assert.AreEqual(plan.Spaces.Count(s => s.IsRoom && s.Role == RoomRole.Secret), facts.Secrets);
			Assert.AreEqual(facts.Tour.Metres / 4f / 60f, facts.Tour.Minutes, 0.001f);
			Assert.AreEqual(facts.Floors, DungeonFacts.Levels(plan).Count);
			Assert.AreEqual("Entrance floor", DungeonFacts.FloorName(plan, plan.Spaces[plan.StartSpace].Level));
		}

		[Test]
		public void Minutes_AreSaidInHalves()
		{
			Assert.AreEqual("½ min", DungeonFacts.MinutesWords(0.1f));
			Assert.AreEqual("2 min", DungeonFacts.MinutesWords(2.1f));
			Assert.AreEqual("3½ min", DungeonFacts.MinutesWords(3.4f));
		}

		[Test]
		public void TheDeepCheck_WorksInSlices_AndStartsWithTheSeedShown()
		{
			var check = new DungeonDeepCheck(DungeonPresets.SmallCrypt.Make(), 42, 10);
			check.Step(0.0);
			Assert.AreEqual(1, check.Done);
			while (!check.Finished)
			{
				check.Step(5.0);
			}
			Assert.AreEqual(10, check.Done);
			Assert.IsTrue(check.Ok);
			StringAssert.StartsWith("All 10 dungeons", check.Words());
			Assert.AreEqual("side rooms fitted.", DungeonDeepCheck.Wish("3 of 6 side rooms fitted."));
		}
	}

	/// <summary>Dungeons of several kits, caves and open ground, and plans as bytes.</summary>
	public class DungeonMixTests
	{
		private static readonly SpaceForm[][] FormSets =
		{
			new[] { SpaceForm.Built }, new[] { SpaceForm.Cave }, new[] { SpaceForm.Open }, new[] { SpaceForm.Built, SpaceForm.Open },
			new[] { SpaceForm.Cave, SpaceForm.Open }, new[] { SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open },
		};

		/// <summary>Settings and a mix drawn at random, for a seed.</summary>
		private static DungeonSettings Any(int seed)
		{
			var random = new DungeonRandom((ulong)seed * 131 + 9);
			var settings = new DungeonSettings
			{
				MainRooms = random.Range(4, 20), SideRooms = random.Range(0, 16), Floors = random.Range(1, 6), Direction = (DungeonDirection)random.Range(0, 2),
				LockedDoors = random.Range(0, 4), SecretRooms = random.Range(0, 6), Holes = random.Range(0, 6), Traps = random.Value(), RoomScale = random.Range(0.7f, 1.5f),
			};
			settings.Mix.Changes = random.Range(0, 6);
			for (int i = 0, count = random.Range(1, 5); i < count; i++)
			{
				settings.Mix.Kits.Add(new DungeonMixKit("Kit " + (char)('A' + i), random.Range(0.1f, 1f), (MixPlace)random.Range(0, 6), FormSets[random.Range(0, FormSets.Length - 1)]));
			}
			return settings;
		}

		private static DungeonSettings With(int changes, params DungeonMixKit[] kits)
		{
			var settings = new DungeonSettings();
			settings.Mix.Changes = changes;
			settings.Mix.Kits.AddRange(kits);
			return settings;
		}

		[Test]
		public void WithoutAMix_ItIsOneKitThroughout_AndTheSameWithNone()
		{
			for (ulong seed = 0; seed < 20; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
				Assert.IsTrue(plan.Spaces.All(s => s.Kit == 0 && s.Form == SpaceForm.Built));
				Assert.AreEqual(0, plan.Seams.Count + plan.OtherKits.Count);
				Assert.AreEqual(DungeonPlanCodec.Hash(plan), DungeonPlanCodec.Hash(DungeonGenerator.Generate(new DungeonSettings { Mix = null }, seed)));
			}
		}

		[Test]
		public void AnyMix_CanBeWalked_AndEveryKitIsUsedOrExcused()
		{
			for (int seed = 0; seed < 200; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(Any(seed), (ulong)seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, $"seed {seed}: {report.Errors.FirstOrDefault()}");
				Assert.IsNotNull(new DungeonWalk(plan).Visit(false, out _), $"seed {seed}");
				List<string> names = plan.Settings.Mix.Names();
				for (int kit = 0; kit < names.Count; kit++)
				{
					Assert.IsTrue(plan.Spaces.Any(s => s.Kit == kit) || plan.Notes.Any(n => n.Contains(names[kit])), $"seed {seed}: {names[kit]} is nowhere, and nobody says so");
				}
			}
		}

		[Test]
		public void KitsLieWhereTheyAreAskedFor()
		{
			DungeonSettings settings = With(0, new DungeonMixKit("Ice", 0.4f, MixPlace.End, SpaceForm.Cave), new DungeonMixKit("Stone", 0.6f, MixPlace.Start, SpaceForm.Built),
				new DungeonMixKit("Vault", 0.2f, MixPlace.Secret, SpaceForm.Built));
			for (ulong seed = 0; seed < 40; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(settings, seed);
				Assert.AreEqual(1, plan.Spaces[plan.StartSpace].Kit);
				Assert.AreEqual(0, plan.Spaces[plan.BossSpace].Kit);
				Assert.IsTrue(plan.Spaces.Where(s => s.IsRoom).All(s => s.Role == RoomRole.Secret == (s.Kit == 2)));
				// One change on the way: stone, then ice, and never stone again.
				List<int> way = plan.Spaces.Where(s => s.MainIndex >= 0).OrderBy(s => s.MainIndex).Select(s => s.Kit).ToList();
				CollectionAssert.AreEqual(way.OrderByDescending(k => k).ToList(), way);
			}
		}

		[Test]
		public void AWholeDungeonUnderTheSky_HoldsEveryRoomOfTheMainWay()
		{
			DungeonSettings settings = With(0, new DungeonMixKit("Snow", 1f, MixPlace.Anywhere, SpaceForm.Cave, SpaceForm.Open));
			var roles = new HashSet<RoomRole>();
			int terraces = 0;
			for (ulong seed = 0; seed < 120; seed++)
			{
				if (seed == 60)
				{
					// Then without drawn rooms: only plain ones are laid out as terraces.
					settings.Presets = 0f;
				}
				DungeonPlan plan = DungeonGenerator.Generate(settings, seed);
				foreach (DungeonSpace space in plan.Spaces.Where(s => s.Form == SpaceForm.Open))
				{
					roles.Add(space.Role);
					terraces += space.Shape == RoomShape.Gallery ? 1 : 0;
					Assert.GreaterOrEqual(space.Height, 2);
					if (space.Preset != null)
					{
						// Drawn as its author wanted it, with bridges over it if there are any.
						continue;
					}
					Assert.That(space.SizeX, Is.InRange(6, 12));
					Assert.That(space.SizeZ, Is.InRange(6, 12));
					foreach (Cell c in space.Floors)
					{
						for (int y = c.Y + 1; y < plan.SizeY; y++)
						{
							Assert.That(plan[new Cell(c.X, y, c.Z)].Use, Is.EqualTo(CellUse.Air).Or.EqualTo(CellUse.Empty), $"seed {seed}: over {c}");
						}
					}
				}
				Assert.IsFalse(plan.Traps.Any(t => t.Kind == TrapKind.Falling && plan.SpaceAt(t.Cell).Form == SpaceForm.Open), "nothing falls out of the sky");
			}
			CollectionAssert.IsSupersetOf(roles, new[] { RoomRole.Start, RoomRole.Hub, RoomRole.MiniBoss, RoomRole.Boss });
			Assert.Greater(terraces, 0);
		}

		[Test]
		public void Caves_AreNotRectangles()
		{
			DungeonSettings settings = With(0, new DungeonMixKit("Rock", 1f, MixPlace.Anywhere, SpaceForm.Cave));
			int rooms = 0, square = 0;
			for (ulong seed = 0; seed < 30; seed++)
			{
				foreach (DungeonSpace room in DungeonGenerator.Generate(settings, seed).Spaces.Where(s => s.IsRoom && s.SizeX * s.SizeZ >= 9))
				{
					Assert.AreEqual(SpaceForm.Cave, room.Form);
					rooms++;
					square += room.Floors.Count(c => c.Y == room.Level) == room.SizeX * room.SizeZ ? 1 : 0;
				}
			}
			Assert.Less(square * 20, rooms);
		}

		[Test]
		public void TheCheck_FindsAMissingSeam_AndSomethingInTheSky()
		{
			DungeonSettings settings = With(4, new DungeonMixKit("Stone", 0.5f, MixPlace.Start, SpaceForm.Built), new DungeonMixKit("Snow", 0.5f, MixPlace.Anywhere, SpaceForm.Cave, SpaceForm.Open));
			int seams = 0, skies = 0;
			for (ulong seed = 0; seed < 10; seed++)
			{
				byte[] bytes = DungeonPlanCodec.Write(DungeonGenerator.Generate(settings, seed));
				DungeonPlan plan = DungeonPlanCodec.Read(bytes);
				if (plan.Seams.Count > 0)
				{
					seams++;
					plan.Seams.RemoveAt(0);
					Assert.IsFalse(DungeonValidator.Check(plan).Ok);
				}
				plan = DungeonPlanCodec.Read(bytes);
				DungeonSpace open = plan.Spaces.FirstOrDefault(s => s.Form == SpaceForm.Open);
				if (open != null)
				{
					skies++;
					plan.At(open.Floors[0].Up()) = new CellState { Space = -1, Stair = -1 };
					Assert.IsFalse(DungeonValidator.Check(plan).Ok);
				}
			}
			Assert.Greater(seams, 0);
			Assert.Greater(skies, 0);
		}

		[Test]
		public void APlanReadBack_IsThePlanWritten()
		{
			for (int seed = 0; seed < 150; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(seed % 3 == 0 ? new DungeonSettings() : Any(seed), (ulong)seed);
				byte[] bytes = DungeonPlanCodec.Write(plan);
				DungeonPlan back = DungeonPlanCodec.Read(bytes);
				AssertSame(plan, back, $"seed {seed}");
				Assert.AreEqual(DungeonPlanCodec.Hash(plan), DungeonPlanCodec.Hash(back));
				if (seed % 3 == 0)
				{
					Assert.Less(bytes.Length, 5120);
				}
			}
		}

		internal static void AssertSame(DungeonPlan a, DungeonPlan b, string at)
		{
			Assert.AreEqual((a.SizeX, a.SizeY, a.SizeZ, a.Seed, a.StartSpace, a.BossSpace), (b.SizeX, b.SizeY, b.SizeZ, b.Seed, b.StartSpace, b.BossSpace), at);
			foreach (Cell c in a.AllCells())
			{
				CellState s = a[c], t = b[c];
				if (s.Use != t.Use || s.Space != t.Space || s.Stair != t.Stair || s.North != t.North || s.East != t.East || s.South != t.South || s.West != t.West
					|| a.KitAt(c) != b.KitAt(c) || a.FormAt(c) != b.FormAt(c)
					|| (s.Rise, s.Climb, s.StepSide, s.Cut, s.Wet, s.Rubble, s.Made) != (t.Rise, t.Climb, t.StepSide, t.Cut, t.Wet, t.Rubble, t.Made))
				{
					Assert.Fail($"{at}: the cell at {c} differs");
				}
			}
			CollectionAssert.AreEqual(a.Spaces.Select(Words).ToList(), b.Spaces.Select(Words).ToList(), at);
			for (int i = 0; i < a.Spaces.Count; i++)
			{
				CollectionAssert.AreEqual(a.Spaces[i].Floors, b.Spaces[i].Floors, at);
			}
			CollectionAssert.AreEqual(a.Stairs.Select(s => (s.Id, s.Space, s.Foot, s.Side)).ToList(), b.Stairs.Select(s => (s.Id, s.Space, s.Foot, s.Side)).ToList(), at);
			CollectionAssert.AreEqual(a.Doors.Select(d => (d.Kind, d.From, d.Side, d.Lock)).ToList(), b.Doors.Select(d => (d.Kind, d.From, d.Side, d.Lock)).ToList(), at);
			CollectionAssert.AreEqual(a.Holes.Select(h => (h.Top, h.Landing)).ToList(), b.Holes.Select(h => (h.Top, h.Landing)).ToList(), at);
			CollectionAssert.AreEqual(a.Traps.Select(t => (t.Kind, t.Cell, t.Side)).ToList(), b.Traps.Select(t => (t.Kind, t.Cell, t.Side)).ToList(), at);
			CollectionAssert.AreEqual(a.Seams.Select(s => (s.Cell, s.Side)).ToList(), b.Seams.Select(s => (s.Cell, s.Side)).ToList(), at);
			CollectionAssert.AreEqual(a.Vistas.Select(v => (v.Space, v.Side, v.Cells.Count)).ToList(), b.Vistas.Select(v => (v.Space, v.Side, v.Cells.Count)).ToList(), at);
			CollectionAssert.AreEqual(a.Vistas.SelectMany(v => v.Cells).ToList(), b.Vistas.SelectMany(v => v.Cells).ToList(), at);
			CollectionAssert.AreEqual(a.Arcs.Select(r => (r.Inner, r.Radius, r.Corner, r.Storeys)).ToList(), b.Arcs.Select(r => (r.Inner, r.Radius, r.Corner, r.Storeys)).ToList(), at);
			CollectionAssert.AreEqual(a.Piers.Select(r => (r.Corner, r.Space, r.Low)).ToList(), b.Piers.Select(r => (r.Corner, r.Space, r.Low)).ToList(), at);
			CollectionAssert.AreEqual(a.Landmarks.Select(r => (r.Space, r.Cell, r.Side, r.Piece, r.Scale)).ToList(), b.Landmarks.Select(r => (r.Space, r.Cell, r.Side, r.Piece, r.Scale)).ToList(), at);
			CollectionAssert.AreEqual(a.RoomMarks.Select(r => (r.Space, r.Cell, r.Kind)).ToList(), b.RoomMarks.Select(r => (r.Space, r.Cell, r.Kind)).ToList(), at);
			Assert.AreEqual(a.OtherKits.Count, b.OtherKits.Count, at);
			Assert.AreEqual(JsonUtility.ToJson(a.Settings), JsonUtility.ToJson(b.Settings), at);
		}

		private static string Words(DungeonSpace s)
		{
			return $"{s.Id} {s.IsRoom} {s.Role} {s.Shape} {s.Zone} {s.MainIndex} {s.Level} {s.Height} {s.MinX} {s.MinZ} {s.SizeX} {s.SizeZ} {s.Key} {s.Label} {s.Form} {s.OtherForm} {s.Kit} {s.Depth} {s.Preset} {s.Turn}";
		}

		[Test]
		public void BrokenBytes_AreRefused_AndNothingElseGoesWrong()
		{
			byte[] whole = DungeonPlanCodec.Write(DungeonGenerator.Generate(Any(4), 4));
			var random = new DungeonRandom(1);
			for (int i = 0; i < 400; i++)
			{
				var bytes = (byte[])whole.Clone();
				if (i % 4 == 0)
				{
					Array.Resize(ref bytes, random.Range(0, bytes.Length - 1));
					Assert.Throws<FormatException>(() => DungeonPlanCodec.Read(bytes));
					continue;
				}
				bytes[random.Range(0, bytes.Length - 1)] ^= (byte)random.Range(1, 255);
				try
				{
					DungeonPlanCodec.Read(bytes);
				}
				catch (FormatException)
				{
				}
			}
		}

		/// <summary>A server and a client lay dungeons on worker threads, sometimes two at once.</summary>
		[Test]
		public void ManyThreadsAtOnce_LayTheSameDungeons()
		{
			const int seeds = 50, workers = 4;
			DungeonPlan Lay(int seed) => DungeonGenerator.Generate(seed % 3 == 0 ? new DungeonSettings() : Any(seed), (ulong)seed);
			ulong[] alone = Enumerable.Range(0, seeds).Select(seed => DungeonPlanCodec.Hash(Lay(seed))).ToArray();
			var found = new ulong[workers][];
			var errors = new Exception[workers];
			var threads = new Thread[workers];
			for (int i = 0; i < workers; i++)
			{
				int worker = i;
				found[worker] = new ulong[seeds];
				threads[worker] = new Thread(() =>
				{
					try
					{
						for (int k = 0; k < seeds; k++)
						{
							// Each begins elsewhere, so that different dungeons are laid side by side.
							int seed = (k + worker * 13) % seeds;
							byte[] bytes = DungeonPlanCodec.Write(Lay(seed));
							DungeonPlan back = DungeonPlanCodec.Read(bytes);
							found[worker][seed] = DungeonValidator.Check(back).Ok ? DungeonPlanCodec.Hash(back) : 0;
						}
					}
					catch (Exception e)
					{
						errors[worker] = e;
					}
				});
				threads[worker].Start();
			}
			foreach (Thread thread in threads)
			{
				thread.Join();
			}
			for (int i = 0; i < workers; i++)
			{
				Assert.IsNull(errors[i], $"{errors[i]}");
				CollectionAssert.AreEqual(alone, found[i]);
			}
		}
	}

	/// <summary>Dungeons laid after a flow, of rooms drawn from presets.</summary>
	public class DungeonFlowTests
	{
		private static readonly DungeonStyle[] styles =
		{
			DungeonStyle.Undercroft, DungeonStyle.Monument, DungeonStyle.Shaft, DungeonStyle.Cavern, DungeonStyle.Rift, DungeonStyle.Drowned, DungeonStyle.Fortress,
			DungeonStyle.Court, DungeonStyle.Works, DungeonStyle.Vault,
		};

		private static DungeonSettings Of(DungeonStyle style, SpaceForm form = SpaceForm.Built)
		{
			var settings = new DungeonSettings { Style = style };
			if (form != SpaceForm.Built)
			{
				settings.Mix.Kits.Add(new DungeonMixKit("Rock", 1f, MixPlace.Anywhere, form));
			}
			return settings;
		}

		private static DungeonPlan Copy(DungeonPlan plan) => DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));

		/// <summary>A dungeon of rooms from presets that has what is asked for.</summary>
		private static DungeonPlan Find(Func<DungeonPlan, bool> has)
		{
			for (ulong seed = 0; seed < 60; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(Of(styles[seed % (ulong)styles.Length]), seed);
				if (has(plan))
				{
					return plan;
				}
			}
			Assert.Fail("not one dungeon in sixty has it");
			return null;
		}

		private static void AssertFound(DungeonPlan plan, string words)
		{
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Errors.Any(e => e.Contains(words)), $"expected \"{words}\", got: {string.Join(" ", report.Errors)}");
		}

		[Test]
		public void EveryStyle_InEveryForm_CanBeWalked_AndIsReadBack([ValueSource(nameof(styles))] DungeonStyle style, [Values] SpaceForm form)
		{
			for (ulong seed = 0; seed < 12; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(Of(style, form), seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, $"seed {seed}: {report.Errors.FirstOrDefault()}");
				DungeonPlan back = Copy(plan);
				DungeonMixTests.AssertSame(plan, back, $"seed {seed}");
				Assert.AreEqual(DungeonPlanCodec.Hash(plan), DungeonPlanCodec.Hash(back));
			}
		}

		[Test]
		public void MostRooms_AreDrawn_AndNeighboursAreNotTheSameRoom()
		{
			int rooms = 0, drawn = 0, doors = 0, same = 0;
			foreach (DungeonStyle style in styles)
			{
				for (ulong seed = 0; seed < 6; seed++)
				{
					DungeonPlan plan = DungeonGenerator.Generate(Of(style), seed);
					rooms += plan.Spaces.Count(s => s.IsRoom && s.Role != RoomRole.Secret);
					drawn += plan.Spaces.Count(s => s.Preset != null);
					Assert.IsTrue(plan.Spaces.All(s => s.Preset != null == (s.Shape == RoomShape.Preset)));
					foreach (DungeonDoor door in plan.Doors)
					{
						string from = plan.SpaceAt(door.From).Preset;
						doors++;
						same += from != null && from == plan.SpaceAt(door.To).Preset ? 1 : 0;
					}
				}
			}
			Assert.Greater(drawn * 100, rooms * 70, $"{drawn} of {rooms}");
			Assert.Less(same * 100, doors * 2, $"{same} of {doors}");
		}

		[Test]
		public void BehindTheBoss_LiesWhatItGuarded_AndAWayHome()
		{
			int all = 0, rewards = 0;
			foreach (DungeonStyle style in styles)
			{
				for (ulong seed = 0; seed < 6; seed++)
				{
					DungeonPlan plan = DungeonGenerator.Generate(Of(style), seed);
					all++;
					// Next to it, or at the end of a corridor of its own.
					var next = new HashSet<int> { plan.BossSpace };
					for (int i = 0; i < 2; i++)
					{
						foreach (DungeonDoor door in plan.Doors)
						{
							int a = plan[door.From].Space, b = plan[door.To].Space;
							bool Through(int s) => next.Contains(s) && (s == plan.BossSpace || !plan.Spaces[s].IsRoom);
							if (Through(a) || Through(b))
							{
								next.Add(a);
								next.Add(b);
							}
						}
					}
					rewards += next.Any(s => plan.Spaces[s].Role == RoomRole.Treasure) ? 1 : 0;
					var walk = new DungeonWalk(plan);
					Cell boss = walk.StandIn(plan.Spaces[plan.BossSpace]);
					var ends = plan.Spaces.Where(s => s.Role == RoomRole.Hub || s.Role == RoomRole.Start);
					int home = ends.Min(s => walk.Way(boss, walk.StandIn(s), new DungeonWalk.Means { Keys = ~0 }).Count);
					Assert.LessOrEqual(home, 90, $"{style} {seed}: a long walk home");
				}
			}
			Assert.Greater(rewards * 100, all * 80, $"{rewards} of {all}");
		}

		[Test]
		public void WithoutPresets_ItIsWhatItAlwaysWas()
		{
			var hash = 0UL;
			for (ulong seed = 0; seed < 10; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Presets = 0f, Floors = 3, Style = styles[seed] }, seed);
				Assert.IsTrue(plan.Spaces.All(s => s.Preset == null));
				Assert.AreEqual(0, plan.Arcs.Count + plan.Piers.Count + plan.Landmarks.Count + plan.RoomMarks.Count);
				foreach (Cell c in plan.AllCells())
				{
					CellState s = plan[c];
					hash = DungeonRandom.Mix(hash, (ulong)(((int)s.Use * 16 + (int)s.North) * 16 + (int)s.East) * 4096 + (ulong)(s.Space + 1));
				}
			}
			Assert.AreEqual(6917369407837964355UL, hash);
		}

		[Test]
		public void OwnRooms_AreUsed_AndABrokenOneIsLeftOut()
		{
			DungeonSettings settings = Of(DungeonStyle.Shaft);
			settings.OwnRooms.Add("room My Hall\nrole Boss\nstyle Shaft\nform Built\nweight 100\nlevel 1\n:::::\n:::::\n:::::\n:::::\n:::::\nlevel 0\n.....\n.....\n.....\n.....\n.....\n");
			settings.OwnRooms.Add("room Nothing\nthis is no room");
			int mine = 0;
			for (ulong seed = 0; seed < 30; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(settings, seed);
				Assert.IsTrue(DungeonValidator.Check(plan).Ok);
				mine += plan.Spaces[plan.BossSpace].Preset == "My Hall" ? 1 : 0;
			}
			// The rooms laid for this dungeon alone take their share as well.
			Assert.Greater(mine, 15);
		}

		[Test]
		public void ABossRoom_HasNoPierTheBossCannotPass()
		{
			for (ulong seed = 0; seed < 30; seed++)
			{
				DungeonSettings settings = Of(styles[seed % (ulong)styles.Length]);
				settings.BossFits = 5f;
				DungeonPlan plan = DungeonGenerator.Generate(settings, seed);
				DungeonSpace boss = plan.Spaces[plan.BossSpace];
				bool holds = DungeonBodies.Across(plan, boss, DungeonScale.BossStoreys(5f, 1f)) >= DungeonScale.BossCells(5f, 1f);
				Assert.IsTrue(holds || plan.Notes.Any(n => n.Contains("for a boss")), $"seed {seed}: too small, and nobody says so");
				if (holds)
				{
					Assert.AreNotEqual(DungeonStay.TooBig, DungeonBodies.Check(plan, boss, 5f, 0f, 1f), $"seed {seed}");
				}
			}
		}

		[Test]
		public void TheCheck_FindsRaisedFloorsThatDoNotMeet()
		{
			DungeonPlan stepped = Find(p => p.AllCells().Any(c => p[c].Use == CellUse.Step)), plan;
			bool named = false;
			foreach (Cell step in stepped.AllCells().Where(c => stepped[c].Use == CellUse.Step))
			{
				// Some are found by another fault first, such as a way that ends there: refused they all are.
				plan = Copy(stepped);
				plan.At(step).Climb = 3;
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsFalse(report.Ok, $"{step}");
				named |= report.Errors.Any(e => e.Contains("height nothing is made for"));
			}
			Assert.IsTrue(named, "one of them is said to be of a height nothing is made for");
			plan = Copy(plan = Find(p => p.AllCells().Any(c => p[c].Rise > 0 && p[c].Use == CellUse.Floor)));
			Cell raised = plan.AllCells().First(c => plan[c].Rise > 0 && plan[c].Use == CellUse.Floor);
			plan.At(raised).Rise = 0;
			Assert.IsFalse(DungeonValidator.Check(plan).Ok);
		}

		[Test]
		public void TheCheck_FindsABrokenCorner_AndABrokenRoundWall()
		{
			bool Slant(DungeonPlan p, Cell c) => p[c].Cut != CellCut.None && p[c].Cut != CellCut.Arc && p[c].Use == CellUse.Floor;
			DungeonPlan plan = Copy(Find(p => p.AllCells().Any(c => Slant(p, c))));
			Cell cut = plan.AllCells().First(c => Slant(plan, c));
			plan.At(cut).Cut = (CellCut)(((int)plan[cut].Cut - 1 + 2) % 4 + 1);
			AssertFound(plan, "slanting wall");
			plan = Copy(Find(p => p.Arcs.Count > 0));
			plan.Arcs.RemoveAt(0);
			Assert.IsFalse(DungeonValidator.Check(plan).Ok);
		}

		[Test]
		public void TheCheck_FindsAStatueInADoorway_AndAPierInAWall()
		{
			DungeonPlan plan = Copy(Find(p => p.Landmarks.Count > 0));
			DungeonDoor door = plan.Doors.First(d => plan.SpaceAt(d.From).IsRoom);
			DungeonLandmark statue = plan.Landmarks[0];
			plan.Landmarks[0] = new DungeonLandmark { Space = plan[door.From].Space, Cell = door.From, Side = statue.Side, Piece = statue.Piece, Scale = statue.Scale };
			AssertFound(plan, "stands in the way");
			plan = Copy(plan);
			plan.Landmarks.Clear();
			plan.Piers.Add(new DungeonPier { Corner = plan.Spaces[plan.StartSpace].Floors[0], Space = plan.BossSpace });
			AssertFound(plan, "no room for it");
		}

		[Test]
		public void AWindow_LooksIntoAnotherRoom_AndIsNoWay()
		{
			bool Window(DungeonPlan p, Cell c) => p[c].North == EdgeKind.Window || p[c].East == EdgeKind.Window;
			DungeonPlan plan = Copy(Find(p => p.AllCells().Any(c => Window(p, c))));
			Cell at = plan.AllCells().First(c => Window(plan, c));
			int side = plan[at].North == EdgeKind.Window ? 0 : 1;
			Cell far = at.Step(side);
			Assert.AreNotEqual(plan[at].Space, plan[far].Space);
			Assert.IsTrue(plan.SpaceAt(at).IsRoom && plan.SpaceAt(far).IsRoom);
			if (plan[at].Use == CellUse.Floor && plan[far].Use == CellUse.Floor)
			{
				Assert.Greater(new DungeonWalk(plan).Way(at, far, new DungeonWalk.Means { Keys = ~0, Secrets = true }).Count, 2, "one walks round");
			}
			DungeonDoor door = plan.Doors[0];
			plan.SetEdge(door.From, (door.Side + 1) & 3, EdgeKind.Window);
			AssertFound(plan, "The window at");
		}

		[Test]
		public void Ledges_AreJumpedDown_AndNeverWalkedUp()
		{
			// A ledge is on both faces of a side: this is the upper one, where one stands to jump.
			int Edge(DungeonPlan p, Cell c)
			{
				for (int s = 0; s < 4 && p[c].Use == CellUse.Floor; s++)
				{
					if (p[c][s] == EdgeKind.Ledge && p.Under(c.Step(s), out Cell low) && low.Y * 4 + p[low].Rise < p.Brink(c, s))
					{
						return s;
					}
				}
				return -1;
			}
			DungeonPlan plan = Find(p => p.AllCells().Any(c => Edge(p, c) >= 0));
			var walk = new DungeonWalk(plan);
			Cell top = plan.AllCells().First(c => Edge(plan, c) >= 0);
			int side = Edge(plan, top);
			Assert.IsTrue(plan.Under(top.Step(side), out Cell foot));
			Assert.IsTrue(walk.Reach(top, new DungeonWalk.Means { Holes = true, Keys = ~0 }).Contains(foot));
			List<Cell> down = walk.Way(top, foot, new DungeonWalk.Means { Holes = true, Keys = ~0 }), up = walk.Way(foot, top, new DungeonWalk.Means { Holes = true, Keys = ~0 });
			Assert.AreEqual(2, down.Count, "one step off it");
			Assert.Greater(up.Count, 2, "and round by the stairs");
		}

		[Test]
		public void AnEarlierVersion_IsRefused()
		{
			byte[] bytes = DungeonPlanCodec.Write(DungeonGenerator.Generate(Of(DungeonStyle.Shaft), 3));
			bytes[0]--;
			StringAssert.Contains("another version", Assert.Throws<FormatException>(() => DungeonPlanCodec.Read(bytes)).Message);
		}
	}

	/// <summary>Dungeons built larger for large creatures, and how long they are to walk.</summary>
	public class DungeonSizeTests
	{
		private static DungeonSettings Sized(int seed)
		{
			var random = new DungeonRandom((ulong)seed * 977 + 3);
			var settings = new DungeonSettings
			{
				MainRooms = random.Range(4, 24), SideRooms = random.Range(0, 16), Floors = random.Range(1, 6), Direction = (DungeonDirection)random.Range(0, 2),
				LockedDoors = random.Range(0, 4), RoomScale = random.Range(0.7f, 1.5f), Fits = random.Range(0f, 8f), FitsWide = random.Chance(0.3f) ? random.Range(0f, 4f) : 0f,
				BossFits = random.Range(0f, 8f), ShortWays = random.Chance(0.4f) ? random.Value() : 0f,
			};
			if (seed % 2 == 0)
			{
				settings.Mix.Kits.Add(new DungeonMixKit("Stone", 0.5f, MixPlace.Start, SpaceForm.Built));
				settings.Mix.Kits.Add(new DungeonMixKit("Ice", 0.5f, MixPlace.Anywhere, SpaceForm.Cave, SpaceForm.Open));
			}
			return settings;
		}

		[Test]
		public void OrdinaryBodies_NeedNoLargerDungeon()
		{
			Assert.AreEqual(1f, DungeonScale.Of(new DungeonSettings()));
			Assert.AreEqual(1f, DungeonScale.Of(null));
			Assert.AreEqual(1f, DungeonScale.For(2.2f));
			Assert.AreEqual(1f, DungeonScale.For(float.NaN, -1f));
			Assert.Greater(DungeonScale.For(3f), 1f);
			// A dragon is no taller than a troll, and much wider.
			Assert.Greater(DungeonScale.For(3.5f, 3.5f), DungeonScale.For(3.5f));
		}

		[Test]
		public void TheScale_IsTheLeastThatLetsABodyThrough()
		{
			for (int height = 20; height <= 80; height++)
			{
				float scale = DungeonScale.For(height / 10f);
				Assert.LessOrEqual(scale, DungeonScale.Most);
				Assert.IsTrue(DungeonScale.Passes(EdgeKind.Locked, height / 10f, 0f, scale), $"{height / 10f} m at {scale}");
				Assert.GreaterOrEqual(DungeonScale.Tallest(scale), height / 10f);
				Assert.IsTrue(scale <= 1f || !DungeonScale.Passes(EdgeKind.Locked, height / 10f, 0f, scale - 0.05f), $"{height / 10f} m would pass at less than {scale}");
			}
			for (int step = 20; step <= 60; step++)
			{
				float scale = step / 20f;
				Assert.AreEqual(scale, DungeonScale.For(DungeonScale.Tallest(scale), 0.1f), "there and back, by height");
				Assert.AreEqual(scale, DungeonScale.For(0.1f, DungeonScale.Widest(scale)), "there and back, by width");
			}
		}

		[Test]
		public void ABoss_FitsItsRoom_OrANoteSaysWhyNot()
		{
			for (int seed = 0; seed < 150; seed++)
			{
				DungeonSettings settings = Sized(seed);
				DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, $"seed {seed}: {report.Errors.FirstOrDefault()}");
				float scale = DungeonScale.Of(settings);
				DungeonSpace room = plan.Spaces[plan.BossSpace];
				bool wide = DungeonBodies.Across(plan, room, DungeonScale.BossStoreys(settings.BossFits, scale)) >= DungeonScale.BossCells(settings.BossFits, scale);
				Assert.AreEqual(wide, !plan.Notes.Any(n => n.Contains("for a boss")), $"seed {seed}: {settings.BossFits} m");
				if (wide)
				{
					Assert.AreNotEqual(DungeonStay.TooBig, DungeonBodies.Check(plan, room, settings.BossFits, 0f, scale), $"seed {seed}");
				}
			}
		}

		[Test]
		public void TheBodyADungeonFits_ComesToEverySpaceThatIsNotHidden()
		{
			for (int seed = 0; seed < 60; seed++)
			{
				DungeonSettings settings = Sized(seed);
				DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)seed);
				float scale = DungeonScale.Of(settings);
				List<int> roams = DungeonBodies.Roams(plan, plan.Spaces[plan.StartSpace], settings.Fits, settings.FitsWide, scale);
				foreach (DungeonSpace space in plan.Spaces)
				{
					Assert.IsTrue(DungeonBodies.Fits(plan, space, settings.Fits, settings.FitsWide, scale, out Cell at), $"seed {seed}: {space.Label}");
					Assert.AreEqual(space.Id, plan[at].Space);
					Assert.IsTrue(space.IsRoom && space.Role == RoomRole.Secret || roams.Contains(space.Id), $"seed {seed}: {space.Label}");
				}
			}
		}

		[Test]
		public void ACreatureLargerThanTheDoors_IsKeptInItsRoom_AndAHugeOneFitsNowhereIndoors()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { BossFits = 6f }, 3);
			DungeonSpace boss = plan.Spaces[plan.BossSpace], start = plan.Spaces.First(s => s.IsRoom && s.Height == 1 && s.Role != RoomRole.Secret && s.Floors.Count > 5);
			Assert.AreEqual(DungeonStay.KeptIn, DungeonBodies.Check(plan, boss, 6f, 0f, 1f));
			Assert.AreEqual(DungeonStay.TooBig, DungeonBodies.Check(plan, start, 6f, 0f, 1f));
			Assert.AreEqual(DungeonStay.Roams, DungeonBodies.Check(plan, start, 1.8f, 0f, 1f));
			Assert.Less(DungeonBodies.Ceiling(plan, start.Floors[0], 1f), 5f);
			Assert.AreEqual(1, DungeonBodies.Roams(plan, boss, 6f, 0f, 1f).Count);
		}

		[Test]
		public void SizesAreReadBack_AndCostNothingWhenThereAreNone()
		{
			DungeonSettings settings = Sized(1);
			DungeonPlan plan = DungeonGenerator.Generate(settings, 1), back = DungeonPlanCodec.Read(DungeonPlanCodec.Write(plan));
			Assert.AreEqual((settings.Fits, settings.FitsWide, settings.BossFits, settings.ShortWays), (back.Settings.Fits, back.Settings.FitsWide, back.Settings.BossFits, back.Settings.ShortWays));
			Assert.AreEqual(DungeonScale.Of(settings), DungeonScale.Of(back.Settings));
			plan = DungeonGenerator.Generate(new DungeonSettings(), 1);
			int usual = DungeonPlanCodec.Write(plan).Length;
			plan.Settings.Fits = 4f;
			Assert.AreEqual(usual + 16, DungeonPlanCodec.Write(plan).Length);
		}

		[Test]
		public void ALargerDungeon_IsALongerWalk_AndCanBeCutToATime()
		{
			DungeonPace usual = DungeonPace.Estimate(new DungeonSettings()), large = DungeonPace.Estimate(new DungeonSettings { Fits = 6f });
			Assert.AreEqual(DungeonScale.For(6f), large.Metres / usual.Metres, 0.01f);
			// Rooms differ more than corridors do: only over many dungeons does it show.
			const int many = 60;
			Assert.Less(DungeonPace.Estimate(new DungeonSettings { ShortWays = 1f }, 1, many).Metres, DungeonPace.Estimate(new DungeonSettings(), 1, many).Metres * 0.96f);
			float wanted = large.Minutes * 0.5f;
			DungeonSettings cut = DungeonPace.Adjust(new DungeonSettings { Fits = 6f }, wanted, 1, out DungeonPace pace);
			Assert.AreEqual(wanted, pace.Minutes, wanted * 0.15f);
			Assert.AreEqual(6f, cut.Fits);
		}
	}
}
