using System;
using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>That room presets are read as they are drawn, that a bad one is refused with a reason, and that every room of the game's own can be walked and fought in.</summary>
	public class DungeonRoomPresetTests
	{
		private const string Tower = @"room Test Tower
role Boss MiniBoss
style Vault Court
form Built Cave
weight 2.5
about First line.
about Second line.
level 1
/..\
....
 :::
 :::
::::
level 0


^.2.
^.n.
....
stretch x 1 0-2
pier 2,1,1 low
low 1,0,s,1
land Altar 3,2 w 1.5
mark boss 1,4
mark lookout 1,1,1
";

		private static RoomPreset Read(string text)
		{
			Assert.IsTrue(RoomPreset.TryParse(text, out RoomPreset room, out string why), why);
			return room;
		}

		private static string Refused(string maps)
		{
			Assert.IsFalse(RoomPreset.TryParse("room Test\n" + maps, out RoomPreset room, out string why), "This room should have been refused:\n" + maps);
			Assert.IsNull(room);
			StringAssert.StartsWith("Test: ", why);
			return why;
		}

		[Test]
		public void EverythingIsReadFromTheText()
		{
			RoomPreset room = Read(Tower);
			Assert.AreEqual("Test Tower", room.Id);
			Assert.AreEqual("First line. Second line.", room.About);
			CollectionAssert.AreEqual(new[] { RoomRole.Boss, RoomRole.MiniBoss }, room.Roles);
			CollectionAssert.AreEqual(new[] { DungeonStyle.Vault, DungeonStyle.Court }, room.Styles);
			CollectionAssert.AreEqual(new[] { SpaceForm.Built, SpaceForm.Cave }, room.Forms);
			Assert.AreEqual(2.5f, room.Weight);
			Assert.AreEqual((4, 5, 2, 2, 0), (room.SizeX, room.SizeZ, room.Levels, room.MostX, room.MostZ));

			RoomLayout layout = room.Lay(0, 0, 0);
			Assert.AreEqual(1, layout.Stairs.Count);
			Assert.AreEqual(new Cell(0, 0, 0), layout.Stairs[0].Foot);
			Assert.AreEqual(new Cell(0, 1, 3), layout.Stairs[0].Head);
			Assert.AreEqual(CellUse.Stair, layout.Use(new Cell(0, 0, 1)));
			Assert.AreEqual(CellUse.StairAir, layout.Use(new Cell(0, 1, 1)), "The air over a stair makes itself.");
			Assert.AreEqual(2, layout.At(2, 0, 2).Rise);
			RoomCell step = layout.At(2, 0, 1);
			Assert.AreEqual((CellUse.Step, 0, 2, 0), (step.Use, (int)step.Rise, (int)step.Climb, (int)step.StepSide));
			Assert.AreEqual(CellCut.NorthWest, layout.At(0, 1, 4).Cut);
			Assert.AreEqual(CellCut.NorthEast, layout.At(3, 1, 4).Cut);
			Assert.AreEqual(new Cell(2, 1, 4), layout.Piers[0].Corner);
			Assert.IsTrue(layout.Piers[0].Low);
			Assert.AreEqual((new Cell(1, 1, 4), 2), (layout.Lows[0].Cell, layout.Lows[0].Side));
			Assert.AreEqual(("Altar", new Cell(3, 0, 2), 3, 1.5f), (layout.Landmarks[0].Piece, layout.Landmarks[0].Cell, layout.Landmarks[0].Side, layout.Landmarks[0].Scale));
			Assert.AreEqual((RoomMarkKind.Boss, new Cell(1, 0, 0)), (layout.Marks[0].Kind, layout.Marks[0].Cell));
			Assert.AreEqual((RoomMarkKind.Lookout, new Cell(1, 1, 3)), (layout.Marks[1].Kind, layout.Marks[1].Cell));
		}

		[Test]
		public void RoundCornersAreFoundAndGoOnUp()
		{
			RoomLayout layout = Read("room R\nlevel 0\nxoo.oox\no.....o\no.....o\n.......\noo...oo\noo...oo\nlevel 1 air\n").Lay(0, 0, 0);
			Assert.AreEqual(4, layout.Arcs.Count);
			var radii = new List<int>();
			foreach (DungeonArc arc in layout.Arcs)
			{
				radii.Add(arc.Radius);
				Assert.AreEqual(2, arc.Storeys);
				Cell far = arc.At(arc.Radius - 1, arc.Radius - 1);
				Assert.IsTrue(far.X == 0 || far.X == 6);
				Assert.IsTrue(far.Z == 0 || far.Z == 5);
			}
			radii.Sort();
			CollectionAssert.AreEqual(new[] { 2, 2, 3, 3 }, radii);
			Assert.AreEqual(CellUse.Clipped, layout.Use(new Cell(0, 0, 5)));
			Assert.AreEqual(CellCut.Arc, layout.At(1, 0, 5).Cut);
			Assert.AreEqual(CellCut.None, layout.At(1, 0, 4).Cut, "The round wall does not come near this one.");
		}

		[Test]
		public void DoorsGoWhereTheyAreDrawnAndElseWhereTheyFit()
		{
			RoomLayout named = Read("room R\nlevel 0\n.D.\n...\n.E.\n").Lay(0, 0, 0);
			Assert.IsTrue(named.DoorSide(new Cell(1, 0, 2), 0));
			Assert.IsFalse(named.DoorSide(new Cell(0, 0, 2), 0), "Other places are named.");
			Assert.IsFalse(named.DoorSide(new Cell(1, 0, 0), 2), "The way out is no way in.");
			Assert.IsTrue(named.ExitSide(new Cell(1, 0, 0), 2));

			RoomLayout free = Read("room R\nlevel 0\n/.2\n..n\n...\nlevel 1 air\n").Lay(0, 0, 0);
			Assert.IsFalse(free.DoorSide(new Cell(0, 0, 2), 0), "A cut cell.");
			Assert.IsTrue(free.DoorSide(new Cell(1, 0, 2), 0));
			Assert.IsFalse(free.DoorSide(new Cell(2, 0, 2), 0), "A raised cell.");
			Assert.IsFalse(free.DoorSide(new Cell(2, 0, 1), 1), "A step.");
			Assert.IsFalse(free.DoorSide(new Cell(1, 0, 0), 0), "The room goes on there.");
			Assert.IsTrue(free.DoorSide(new Cell(1, 0, 0), 2));
		}

		[Test]
		public void NoDoorIsPutWhereNoCorridorCanCome()
		{
			RoomPreset ring = Read("room R\nlevel 0\n.....\n.. ..\n.. ..\n.....\n");
			for (int turn = 0; turn < 8; turn++)
			{
				RoomLayout layout = ring.Lay(turn, 0, 0);
				Cell beside = new Cell(1, 0, 1), rock = (turn & 1) == 0 ? new Cell(2, 0, 1) : new Cell(1, 0, 2);
				int toRock = (turn & 1) == 0 ? 1 : 0;
				Assert.AreEqual(rock, beside.Step(toRock));
				Assert.IsTrue(layout.Outer(beside, toRock));
				Assert.IsFalse(layout.DoorSide(beside, toRock), "The room goes all round that rock.");
				Assert.IsTrue(layout.DoorSide(new Cell(1, 0, 0), 2));
			}
			// Open to one side it is a bay, and a corridor can come into it.
			Assert.IsTrue(Read("room R\nlevel 0\n.....\n.. ..\n.. ..\n").Lay(0, 0, 0).DoorSide(new Cell(1, 0, 1), 1));
		}

		[TestCase("level 0\n...\n.>.\n", "level 0, column 1, row 1: a flight of stairs is two cells long")]
		[TestCase("level 0\n.\n\n >>\nlevel 1\n\n\n   .\n", "column 1, row 2: the stairs have no foot")]
		[TestCase("level 0\n.>>.\n", "column 2, row 0: the stairs have no head")]
		[TestCase("level 0\n.>>\nlevel 1\n ...\n", "level 1, column 1, row 0: there are stairs under this cell")]
		[TestCase("level 0\n.\ne2\nlevel 1 air\n", "column 0, row 1: the step has no foot")]
		[TestCase("level 0\n.e\nlevel 1 air\n", "column 1, row 0: the step has no head")]
		[TestCase("level 0\n.e.\nlevel 1 air\n", "the step leads nowhere")]
		[TestCase("level 0\n.e3\nlevel 1 air\n", "the step climbs 3 quarters")]
		[TestCase("level 0\n.1\n", "level 0, column 1, row 0: a raised floor needs open air")]
		[TestCase("level 0\n..\nlevel 1\n:::\n", "level 1, column 2, row 0: air with nothing of the room under it")]
		[TestCase("level 0\n/..\n", "level 0, column 0, row 0: a cut corner")]
		[TestCase("level 0\n\\..\n...\n", "a cut corner \"\\\" lies between exactly two sides")]
		[TestCase("level 0\noo.\no..\n.o.\n", "is part of no round corner")]
		[TestCase("level 0\nxo.\no..\n...\n", "three by three cells")]
		[TestCase("level 0\n...\n.E.\n...\n", "column 1, row 1: a door is drawn here")]
		[TestCase("level 0\n.....\n.. ..\n.D...\n.....\n", "column 1, row 2: a door is drawn here")]
		[TestCase("level 0\n/\\\n\\/\n", "no door can be put anywhere")]
		[TestCase("level 0\n ..\nlevel 1\n!..\n", "the hole has no floor of the room under it")]
		[TestCase("level 0\n...\nlevel 1\n:::\n   ..\n", "cannot be come to on foot")]
		[TestCase("level 0\n..?\n", "level 0, column 2, row 0: \"?\" means nothing on a map")]
		[TestCase("level 0\n..\nlevel 2\n::\n", "level 1 is missing")]
		[TestCase("level 0\n..\nlevel 0\n..\n", "drawn twice")]
		[TestCase("level 0\n\n", "level 0 has no map")]
		[TestCase("level x\n..\n", "is no level")]
		[TestCase("...\n", "belongs to nothing")]
		[TestCase("role King\nlevel 0\n..\n", "there is no role \"King\"")]
		[TestCase("style 3\nlevel 0\n..\n", "there is no style \"3\"")]
		[TestCase("weight much\nlevel 0\n..\n", "a weight is a number")]
		[TestCase("level 0\n...\n...\npier 0,1\n", "the pier at column 0, row 1 must have a floor on all four sides")]
		[TestCase("level 0\n...\n...\npier 7,1\n", "the pier at column 7, row 1 is not on the map")]
		[TestCase("level 0\noo..\no...\n....\npier 1,1\n", "stands in the middle of a round corner")]
		[TestCase("level 0\n...\nlow 1,0,n\n", "the low wall at column 1, row 0")]
		[TestCase("level 0\n...\nlow 1,0\n", "is no place for a low wall")]
		[TestCase("level 0\nD..\nland Altar 0,0 s 1\n", "stands in a doorway")]
		[TestCase("level 0\n...\nland Altar\n", "cannot be read")]
		[TestCase("level 0\n...\nland Altar 1,0 s 1\n", "cannot be come to on foot")]
		[TestCase("level 0\n...\nmark king 1,0\n", "cannot be read")]
		[TestCase("level 0\n...\n. .\nmark foe 1,1\n", "is on no floor")]
		[TestCase("level 0\n/..\n...\nstretch x 0 0-2\n", "column 0 cannot be stretched")]
		[TestCase("level 0\n...\nstretch x 1 2-1\n", "cannot be read")]
		[TestCase("level 0\n...\nstretch x 1 0-20\n", "the most there is")]
		public void ABadRoomIsRefusedWithTheReason(string maps, string reason)
		{
			StringAssert.Contains(reason, Refused(maps));
		}

		[Test]
		public void AWayDownWithNoneBackIsRefused()
		{
			// A ledge above a floor with no stair and no door.
			StringAssert.Contains("none back on foot", Refused("level 1\nD_:\n  :\nlevel 0\n  .\n  .\n"));
			Read("room R\nlevel 1\nD_:\n  :\n  :\n: :\nlevel 0\n  .\n^ .\n^ .\n...\n");
		}

		[Test]
		public void PlacesAreNamedAsTheyAreInTheText()
		{
			// Two empty columns and a row in front: the room is moved, the words are not.
			StringAssert.Contains("level 0, column 4, row 2", Refused("level 0\n\n  ...\n  ..1\n"));
		}

		[Test]
		public void TurningAndMirroringMoveEverythingTogether()
		{
			RoomPreset room = Read(Tower);
			RoomLayout first = room.Lay(0, 1, 0);
			Assert.AreEqual((5, 5), (first.SizeX, first.SizeZ));
			RoomLayout right = room.Lay(1, 1, 0);
			for (int y = 0; y < 2; y++)
			{
				for (int z = 0; z < 5; z++)
				{
					for (int x = 0; x < 5; x++)
					{
						// To the right: what was in the north is in the east.
						Assert.AreEqual(first.At(x, y, z).Use, right.At(z, y, 4 - x).Use);
						Assert.AreEqual(first.At(x, y, z).Rise, right.At(z, y, 4 - x).Rise);
					}
				}
			}
			Assert.AreEqual(1, right.Stairs[0].Side);
			Assert.AreEqual(CellCut.NorthEast, right.At(4, 1, 4).Cut);
			RoomLayout mirrored = room.Lay(4, 1, 0);
			Assert.AreEqual(first.At(0, 0, 1).Use, mirrored.At(4, 0, 1).Use);
			Assert.AreEqual(0, mirrored.Stairs[0].Side);
			Assert.AreEqual(1, mirrored.Landmarks[0].Side, "What looked west looks east.");
		}

		[Test]
		public void AStretchedRoomGrowsWhereItSays()
		{
			RoomPreset room = Read("room R\nlevel 0\n/.\\\n...\n.D.\nstretch x 1 1-3\nstretch z 1 0-2\nmark foe 1,1\npier 2,2\n");
			Assert.AreEqual((4, 3, 2, 2), (room.SizeX, room.SizeZ, room.MostX, room.MostZ));
			RoomLayout large = room.Lay(0, 99, 99);
			Assert.AreEqual((6, 5), (large.SizeX, large.SizeZ));
			Assert.AreEqual(new Cell(2, 0, 2), large.Marks[0].Cell, "The middle one.");
			Assert.AreEqual(new Cell(5, 0, 1), large.Piers[0].Corner);
			int doors = 0;
			for (int x = 0; x < 6; x++)
			{
				doors += large.DoorSide(new Cell(x, 0, 0), 2) ? 1 : 0;
			}
			Assert.AreEqual(4, doors);
			Assert.AreEqual((4, 3), (room.Lay(0, -5, 0).SizeX, room.Lay(0, 0, 0).SizeZ));
		}

		[Test]
		public void WhatIsWrittenReadsTheSame()
		{
			AssertSame(Read(Tower));
			foreach (RoomPreset room in RoomLibrary.Shared.All)
			{
				AssertSame(room);
			}
		}

		private static void AssertSame(RoomPreset room)
		{
			string text = room.Write();
			RoomPreset again = Read(text);
			Assert.AreEqual(text, again.Write(), room.Id);
			Assert.AreEqual(room.Id, again.Id);
			CollectionAssert.AreEqual(room.Roles, again.Roles);
			for (int turn = 0; turn < 8; turn++)
			{
				AssertSame(room.Id, room.Lay(turn, 1, 1), again.Lay(turn, 1, 1));
			}
		}

		private static void AssertSame(string id, RoomLayout a, RoomLayout b)
		{
			Assert.AreEqual((a.SizeX, a.SizeZ, a.Levels), (b.SizeX, b.SizeZ, b.Levels), id);
			for (int y = 0; y < a.Levels; y++)
			{
				for (int z = 0; z < a.SizeZ; z++)
				{
					for (int x = 0; x < a.SizeX; x++)
					{
						Assert.AreEqual(a.At(x, y, z), b.At(x, y, z), id);
					}
				}
			}
			CollectionAssert.AreEqual(a.Stairs, b.Stairs, id);
			CollectionAssert.AreEqual(a.Arcs, b.Arcs, id);
			CollectionAssert.AreEqual(a.Piers, b.Piers, id);
			CollectionAssert.AreEqual(a.Lows, b.Lows, id);
			CollectionAssert.AreEqual(a.Marks, b.Marks, id);
		}

		[Test]
		public void SeveralRoomsAreReadAndTheBadOnesNamed()
		{
			var problems = new List<string>();
			List<RoomPreset> rooms = RoomPreset.ParseAll("room One\nlevel 0\n..\n\nroom Two\nlevel 0\n.1\nroom Three\nlevel 0\n..\n", problems);
			Assert.AreEqual(2, rooms.Count);
			Assert.AreEqual(1, problems.Count);
			StringAssert.StartsWith("Two: ", problems[0]);
		}

		[Test]
		public void ADesignsOwnRoomsTakeTheirPlaceAndItsOrdersAreHeard()
		{
			RoomLibrary shared = RoomLibrary.Shared;
			Assert.AreSame(shared, shared.With(null));
			Assert.AreSame(shared, shared.With(new List<string>()));
			RoomPreset taken = shared.All[0], kept = shared.All[1], likely = shared.All[2];
			RoomLibrary own = shared.With(new List<string>
			{
				"room " + taken.Id.ToUpperInvariant() + "\nrole Rest\nlevel 0\n...\n",
				"room Mine\nrole Rest\nstyle Vault\nlevel 0\n...\n",
				"room " + kept.Id + "\nweight 0\n",
				"room " + likely.Id + "\nweight 3",
				"room Nobody Knows\nweight 2\n",
			});
			Assert.AreEqual(shared.All.Count + 1, own.All.Count);
			Assert.AreEqual(1, own.Get(taken.Id).SizeZ, "It takes the place of the one of that name.");
			Assert.IsNotNull(own.Get("mine"));
			Assert.AreEqual(0f, own.Get(kept.Id).Weight);
			Assert.AreEqual(likely.Weight * 3f, own.Get(likely.Id).Weight, 0.001f);
			Assert.AreEqual(likely.Weight, shared.Get(likely.Id).Weight, "The game's own are left alone.");
			Assert.AreEqual(1, own.Problems.Count);
			StringAssert.Contains("Nobody Knows", own.Problems[0]);
			var some = new List<RoomPreset>();
			foreach (RoomRole role in kept.Roles)
			{
				own.For(role, kept.Styles[0], kept.Forms[0], some);
				Assert.IsFalse(some.Exists(room => room.Id == kept.Id));
			}
		}

		[Test]
		public void EveryRoomOfTheGameIsSound()
		{
			RoomLibrary library = RoomLibrary.Shared;
			CollectionAssert.IsEmpty(library.Problems);
			var pieces = new List<string>(DungeonDressing.Pieces);
			var wrong = new List<string>();
			foreach (RoomPreset room in library.All)
			{
				if (room.About.Length == 0)
				{
					wrong.Add(room.Id + ": nothing is said about it.");
				}
				for (int extra = 0; extra < 4; extra++)
				{
					int x = (extra & 1) * room.MostX, z = (extra >> 1) * room.MostZ;
					RoomFigures figures = DungeonShapeMetrics.Of(room.Lay(0, x, z));
					var advice = new List<RoomAdvice>();
					foreach (RoomRole role in room.Roles)
					{
						DungeonShapeMetrics.Advise(figures, role, advice);
					}
					foreach (RoomAdvice one in advice)
					{
						if (one.Rule || one.Unfair)
						{
							wrong.Add($"{room.Id}, {x} and {z} larger: {one.Text}");
						}
					}
					for (int turn = 1; turn < 8; turn++)
					{
						RoomLayout layout = room.Lay(turn, x, z);
						RoomFigures turned = DungeonShapeMetrics.Of(layout);
						if ((figures.FloorCells, figures.FightCells, figures.Loops, figures.WideLoops, figures.Chokes, figures.WaysIn, figures.Silhouette)
							!= (turned.FloorCells, turned.FightCells, turned.Loops, turned.WideLoops, turned.Chokes, turned.WaysIn, turned.Silhouette))
						{
							wrong.Add($"{room.Id}, turned {turn}: it is not the same room any more.");
						}
						foreach (DungeonPier pier in layout.Piers)
						{
							for (int n = 0; n < 4; n++)
							{
								if (layout.Use(new Cell(pier.Corner.X - (n & 1), pier.Corner.Y, pier.Corner.Z - (n >> 1))) != CellUse.Floor)
								{
									wrong.Add($"{room.Id}, turned {turn}: a pier stands off the floor.");
								}
							}
						}
						foreach (RoomStair stair in layout.Stairs)
						{
							if (layout.Use(stair.Foot) != CellUse.Floor || layout.Use(stair.Head) != CellUse.Floor || layout.Use(stair.Run(1).Up()) != CellUse.StairAir)
							{
								wrong.Add($"{room.Id}, turned {turn}: a stair has lost its ends.");
							}
						}
					}
				}
				foreach (DungeonLandmark land in room.Lay(0, 0, 0).Landmarks)
				{
					if (!pieces.Contains(land.Piece))
					{
						wrong.Add($"{room.Id}: no kit is asked for a \"{land.Piece}\".");
					}
				}
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		[Test]
		public void EveryStyleHasRoomsForEveryUse()
		{
			var some = new List<RoomPreset>();
			foreach (DungeonStyle style in Enum.GetValues(typeof(DungeonStyle)))
			{
				foreach (SpaceForm form in Enum.GetValues(typeof(SpaceForm)))
				{
					foreach (RoomRole role in Enum.GetValues(typeof(RoomRole)))
					{
						RoomLibrary.Shared.For(role, style, form, some);
						Assert.IsNotEmpty(some, $"There is no {role} room for {style} that can be made {form}.");
					}
				}
			}
		}

		[Test]
		public void FewOfTheOrdinaryRoomsArePlainBoxes()
		{
			int rooms = 0, boxes = 0;
			foreach (RoomPreset room in RoomLibrary.Shared.All)
			{
				if (room.Suits(RoomRole.Normal) || room.Suits(RoomRole.Hub))
				{
					rooms++;
					boxes += DungeonShapeMetrics.Of(room).Rectangle ? 1 : 0;
				}
			}
			Assert.Less(boxes, rooms * 0.35f, $"{boxes} of {rooms}");
		}
	}
}
