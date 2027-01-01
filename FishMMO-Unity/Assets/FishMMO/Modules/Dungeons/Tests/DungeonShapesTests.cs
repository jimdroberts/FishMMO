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
	/// Rooms of several storeys with everything a preset can hold — raised floors, short flights, ledges, slanting and round
	/// walls, piers, low walls, water, statues — put down between an entrance and a boss, and walked by the largest player.
	/// </summary>
	public class DungeonShapesTests
	{
		/// <summary>Tiers under a gallery, a flight, ledges from a quarter of a storey to a whole one, water, a low wall, piers and a statue.</summary>
		internal const string Tiers = @"room Proving Tiers
role Normal
style Shaft
form Built Cave Open
about Every height there is.
level 1
/..____..\
::::::::..
::::::::..
::::::::::
::::::::::
::::::::::
::::::::::
::::::::::
level 0
/........\
.......^..
.......^..
33ww.....#
33ww......
222.......
222w.~~...
\....~~../
pier 5,4 5,6
pier 2,2 low
low 8,5,e 8,6,e
land Statue 4,1 s 1.5
mark foe 5,3 8,3
mark guard 8,7
mark lookout 5,0,1
mark chest 0,4
";

		/// <summary>Two round corners, two slanting ones, a bridge across and short flights that end on it a storey up.</summary>
		internal const string Rounds = @"room Proving Rounds
role Normal
style Shaft
form Built Cave Open
about Every corner there is.
level 2 air
level 1
::::::::::
::::::::::
::::::::::
::::::::::
..........
::::::::::
::::::::::
::::::::::
::::::::::
level 0
xoo......\
o.........
o.........
..........
..... ....
.....n....
.....2....
.....n...o
\.......oo
land Altar 3,6 n 1
mark key 3,6
mark foe 2,4 7,6
";

		private static readonly PlainPieces Sizes = new PlainPieces();

		// ── A kit ─────────────────────────────────────────────────────

		/// <summary>The usual kit of a form. Roles it has nothing for yet get the plainest solid shape that keeps to the measures.</summary>
		internal static KitPieces Kit(SpaceForm form, Func<DungeonRole, bool> without = null)
		{
			KitPieces usual = KitShelf.Choose(new KitRecipe { Id = "Usual " + form, Form = form, Wear = 0.5f }), kit = new KitPieces(usual.Name, form) { Uses = usual.Uses };
			for (DungeonRole role = 0; role < DungeonRole.Count; role++)
			{
				if (without != null && without(role))
				{
					continue;
				}
				for (int i = 0; i < usual.Of(role).Count; i++)
				{
					kit.Add(usual.Of(role)[i], usual.Weight(role, i));
				}
				KitPiece plain = usual.Of(role).Count == 0 ? Plain(role) : null;
				if (plain != null)
				{
					kit.Add(plain, 1f);
				}
			}
			return kit;
		}

		private static bool IsCorner(DungeonRole role) => role >= DungeonRole.CutWall && role <= DungeonRole.RoundWall3High;

		private static KitPiece Plain(DungeonRole role)
		{
			const float half = DungeonPlan.CellSize * 0.5f, storey = DungeonPlan.StoreyHeight, quarter = DungeonPlan.Quarter;
			var piece = new KitPiece { Role = role, Name = role.ToString() };
			void Box(float x0, float y0, float z0, float x1, float y1, float z1) => piece.Boxes.Add((new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)));
			void Upright(Vector2 a, Vector2 b, float high) => piece.Shell.Quad(new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y), new Vector3(b.x, high, b.y), new Vector3(a.x, high, a.y), new Vector3(-1f, 0f, -1f));
			// Whole and High end under a ceiling, Low and Mid at the next storey.
			float Tall(DungeonRole whole) => (((int)role - (int)whole + 1) & 3) < 2 ? storey - DungeonMesher.Slab : storey;
			if (role >= DungeonRole.CutWall && role <= DungeonRole.CutWallHigh)
			{
				// Its face lies as far before the slant as a wall's before its side.
				const float back = DungeonMesher.HalfWall * 1.41421356f;
				Upright(new Vector2(-half, half - back), new Vector2(half - back, -half), Tall(DungeonRole.CutWall));
				return piece;
			}
			if (role >= DungeonRole.RoundWall2 && role <= DungeonRole.RoundWall3High)
			{
				bool two = role < DungeonRole.RoundWall3;
				float radius = (two ? 2f : 3f) * DungeonPlan.CellSize - DungeonMesher.HalfWall;
				const int sides = 12;
				Vector2 At(int k) => new Vector2(Mathf.Cos(k * Mathf.PI * 0.5f / sides), Mathf.Sin(k * Mathf.PI * 0.5f / sides)) * radius;
				for (int i = 0; i < sides; i++)
				{
					Upright(At(i), At(i + 1), Tall(two ? DungeonRole.RoundWall2 : DungeonRole.RoundWall3));
				}
				return piece;
			}
			if (role >= DungeonRole.Riser1 && role <= DungeonRole.Riser3)
			{
				Box(-half, -quarter * (role - DungeonRole.Riser1 + 1), -0.4f, half, -0.01f, 0f);
				return piece;
			}
			if (role == DungeonRole.Step1 || role == DungeonRole.Step2)
			{
				float up = quarter * (role == DungeonRole.Step1 ? 1f : 2f);
				piece.Shell.Quad(new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(half, up, half * 2f), new Vector3(-half, up, half * 2f), Vector3.up);
				return piece;
			}
			if (role >= DungeonRole.StepFlankLeft1 && role <= DungeonRole.StepFlankRight2)
			{
				int at = role - DungeonRole.StepFlankLeft1;
				float x = (at & 1) == 0 ? -half : half, up = quarter * (at < 2 ? 1f : 2f);
				piece.Shell.Quad(new Vector3(x, 0f, 0f), new Vector3(x, 0f, half * 2f), new Vector3(x, up, half * 2f), new Vector3(x, 0.01f, 0f), new Vector3(x, 0f, 0f));
				return piece;
			}
			if (role >= DungeonRole.Pier && role <= DungeonRole.PierShort)
			{
				const float wide = DungeonMesher.HalfPier;
				Box(-wide, 0f, -wide, wide, role == DungeonRole.PierShort ? DungeonMesher.ShortPier : Tall(DungeonRole.Pier), wide);
				return piece;
			}
			if (role == DungeonRole.LowWall)
			{
				Box(-half, 0f, -DungeonMesher.LowWall * 0.5f, half, DungeonMesher.LowWallHeight, DungeonMesher.LowWall * 0.5f);
				return piece;
			}
			if (role == DungeonRole.LowWallPost)
			{
				Box(-0.3f, 0f, -0.3f, 0.3f, 1.2f, 0.3f);
				return piece;
			}
			if (role == DungeonRole.Window)
			{
				const float wall = DungeonMesher.HalfWall, wide = DungeonMesher.WindowHalfWidth, low = DungeonMesher.WindowLow, high = DungeonMesher.WindowTop;
				Box(-half, 0f, -wall, half, low, wall);
				Box(-half, high, -wall, half, storey, wall);
				Box(-half, low, -wall, -wide, high, wall);
				Box(wide, low, -wall, half, high, wall);
				Box(-wide, low, -0.05f, wide, high, 0.05f);
				return piece;
			}
			if (role == DungeonRole.Pool)
			{
				Box(-half, -DungeonMesher.Slab, -half, half, -0.12f, half);
				return piece;
			}
			if (role == DungeonRole.PoolRim)
			{
				Box(-half, -DungeonMesher.Slab, -0.3f, half, 0f, 0f);
				return piece;
			}
			return null;
		}

		private static KitPieceSet Set(SpaceForm form, Func<DungeonRole, bool> without = null) => new KitPieceSet(new[] { Kit(form, without) }, piece => Sizes.Furnishing(0, piece));

		/// <summary>Kits whose caves and open country are sculpted.</summary>
		private sealed class SculptedSet : IDungeonPieceSet, IDungeonSculptSet
		{
			private readonly KitPieceSet set;
			public SculptedSet(KitPieceSet set) => this.set = set;
			public bool Sculpted(int kit) => true;
			public int Variants(int kit, DungeonRole role) => set.Variants(kit, role);
			public float Weight(int kit, DungeonRole role, int variant) => set.Weight(kit, role, variant);
			public bool Flat(int kit, DungeonRole role, int variant) => set.Flat(kit, role, variant);
			public SpaceForm Form(int kit) => set.Form(kit);
			public DungeonDressing.Measure? Furnishing(int kit, string piece) => set.Furnishing(kit, piece);
			public int FurnishingVariant(int kit, string piece, int variant) => set.FurnishingVariant(kit, piece, variant);
			public IReadOnlyList<string> Uses(int kit) => set.Uses(kit);
			public Color Fire(int kit) => set.Fire(kit);
		}

		// ── A plan ────────────────────────────────────────────────────

		private static RoomPreset Read(string text)
		{
			Assert.IsTrue(RoomPreset.TryParse(text, out RoomPreset preset, out string why), why);
			return preset;
		}

		/// <summary>A plan of three rooms wall to wall: an entrance, the preset, and a boss's room behind it. Null when the preset has no two doors far enough apart for that.</summary>
		internal static DungeonPlan Between(RoomPreset preset, int turn, SpaceForm form)
		{
			RoomLayout layout = preset.Lay(turn, 0, 0);
			const int margin = 6;
			int under = layout.Holes.Exists(hole => hole.Landing.Y < 0) ? 1 : 0;
			var plan = new DungeonPlan(layout.SizeX + margin * 2, layout.Levels + under + 3, layout.SizeZ + margin * 2) { Seed = (ulong)turn + 1, Settings = new DungeonSettings { Vistas = 0 } };
			Cell In(Cell c) => new Cell(margin + c.X, under + c.Y, margin + c.Z);
			DungeonSpace room = Space(plan, RoomRole.Normal, form, new Cell(margin, under, margin), layout.SizeX, layout.SizeZ, layout.Levels);
			room.Preset = preset.Id;
			List<Cell> cells = plan.AllCells().Select(c => new Cell(c.X - margin, c.Y - under, c.Z - margin)).Where(c => layout.Use(c) != CellUse.Empty).ToList();
			foreach (Cell c in cells)
			{
				RoomCell cell = layout.At(c);
				ref CellState s = ref plan.At(In(c));
				s.Space = room.Id;
				s.Use = cell.Use;
				s.Rise = cell.Rise;
				s.Climb = cell.Climb;
				s.StepSide = cell.StepSide;
				s.Cut = cell.Cut;
				s.Wet = cell.Wet;
				s.Rubble = cell.Rubble;
				s.Made = cell.Made;
				if (cell.Use == CellUse.Floor)
				{
					room.Floors.Add(In(c));
				}
			}
			if (form == SpaceForm.Open)
			{
				// Two storeys of cliff over the highest ground.
				room.Height = Math.Max(layout.Levels, cells.Where(c => layout.Use(c) == CellUse.Floor).Max(c => c.Y) + 2);
				foreach (Cell c in cells)
				{
					for (Cell up = c.Up(); up.Y < room.Height && layout.Use(up) == CellUse.Empty; up = up.Up())
					{
						ref CellState s = ref plan.At(In(up));
						s.Space = room.Id;
						s.Use = CellUse.Air;
						s.Cut = plan[In(c)].Cut;
					}
				}
			}
			foreach (RoomStair stair in layout.Stairs)
			{
				var flight = new DungeonStair { Id = plan.Stairs.Count, Space = room.Id, Foot = In(stair.Foot), Side = stair.Side };
				for (int i = 0; i < 2; i++)
				{
					plan.At(flight.Run(i)).Stair = plan.At(flight.Run(i).Up()).Stair = flight.Id;
				}
				plan.Stairs.Add(flight);
			}
			foreach (Cell c in cells.Where(c => c.Y == 0 && under > 0))
			{
				// A cellar for whoever falls out of the room.
				DungeonSpace cellar = plan.Spaces.Count > 1 ? plan.Spaces[1] : Space(plan, RoomRole.Normal, form, new Cell(margin, 0, margin), layout.SizeX, layout.SizeZ, 1);
				Floor(plan, cellar, In(c).Up(-1));
			}
			foreach (DungeonHole hole in layout.Holes)
			{
				plan.Holes.Add(new DungeonHole { Top = In(hole.Top), Landing = In(hole.Landing) });
			}
			foreach (DungeonArc arc in layout.Arcs)
			{
				DungeonArc own = arc;
				own.Inner = In(arc.Inner);
				own.Storeys = Math.Max(own.Storeys, form == SpaceForm.Open ? room.Height - arc.Inner.Y : 0);
				plan.Arcs.Add(own);
			}
			foreach (RoomLow low in layout.Lows)
			{
				plan.SetEdge(In(low.Cell), low.Side, EdgeKind.Low);
			}
			foreach (DungeonLandmark landmark in layout.Landmarks)
			{
				plan.Landmarks.Add(new DungeonLandmark { Space = room.Id, Cell = In(landmark.Cell), Side = landmark.Side, Piece = landmark.Piece, Scale = landmark.Scale });
			}
			foreach (DungeonPier pier in layout.Piers)
			{
				plan.Piers.Add(new DungeonPier { Corner = In(pier.Corner), Space = room.Id, Low = pier.Low });
			}
			foreach (RoomMark mark in layout.Marks)
			{
				plan.RoomMarks.Add(new DungeonRoomMark { Space = room.Id, Cell = In(mark.Cell), Kind = mark.Kind });
			}
			foreach (Cell c in cells.Where(c => layout.Use(c) == CellUse.Floor && layout.At(c).Open).Select(In))
			{
				for (int side = 0; side < 4; side++)
				{
					if (plan[c.Step(side)].Space == room.Id && plan[c][side] == EdgeKind.Undecided && !plan.Over(c, side, out _) && plan[c.Step(side)].Use == CellUse.Air
						&& plan.Under(c.Step(side), out Cell landing) && landing.Y * 4 + plan[landing].Rise < plan.Brink(c, side) && !plan.Landmarks.Exists(l => l.Cell == landing))
					{
						plan.SetEdge(c, side, EdgeKind.Ledge);
					}
				}
			}
			// The entrance and the boss at the two doors that are farthest apart.
			var doors = new List<(Cell At, int Side)>();
			foreach (Cell c in cells)
			{
				for (int side = 0; side < 4; side++)
				{
					if (layout.DoorSide(c, side) && !layout.Landmarks.Exists(l => l.Cell == c) && Before(In(c), side).All(n => plan.IsEmpty(n) && plan.IsEmpty(n.Up())))
					{
						doors.Add((In(c), side));
					}
				}
			}
			(Cell At, int Side) first = default, last = default;
			int far = -1;
			foreach ((Cell At, int Side) a in doors)
			{
				foreach ((Cell At, int Side) b in doors)
				{
					int apart = Math.Abs(a.At.X - b.At.X) + Math.Abs(a.At.Z - b.At.Z) + Math.Abs(a.At.Y - b.At.Y) * 4;
					if (apart > far && !Before(a.At, a.Side).Any(c => Before(b.At, b.Side).Any(n => n.X == c.X && n.Z == c.Z)))
					{
						far = apart;
						first = a;
						last = b;
					}
				}
			}
			if (far < 0)
			{
				return null;
			}
			Join(first, RoomRole.Start);
			Join(last, RoomRole.Boss);
			plan.Resolve();
			return plan;

			// Three by three cells outside a door.
			IEnumerable<Cell> Before(Cell door, int side) => Enumerable.Range(0, 9).Select(i => door.Step(side, 1 + i / 3).Step(side + 1 & 3, i % 3 - 1));

			void Join((Cell At, int Side) door, RoomRole role)
			{
				List<Cell> floors = Before(door.At, door.Side).ToList();
				DungeonSpace space = Space(plan, role, form, new Cell(floors.Min(c => c.X), door.At.Y, floors.Min(c => c.Z)), 3, 3, form == SpaceForm.Open ? 2 : 1);
				foreach (Cell c in floors)
				{
					Floor(plan, space, c);
					if (form == SpaceForm.Open)
					{
						ref CellState s = ref plan.At(c.Up());
						s.Use = CellUse.Air;
						s.Space = space.Id;
					}
				}
				bool start = role == RoomRole.Start;
				plan.StartSpace = start ? space.Id : plan.StartSpace;
				plan.BossSpace = start ? plan.BossSpace : space.Id;
				plan.Doors.Add(new DungeonDoor { From = start ? door.At.Step(door.Side) : door.At, Side = start ? Sides.Back(door.Side) : door.Side, Kind = EdgeKind.Arch });
				plan.SetEdge(door.At, door.Side, EdgeKind.Arch);
			}
		}

		private static DungeonSpace Space(DungeonPlan plan, RoomRole role, SpaceForm form, Cell at, int sizeX, int sizeZ, int height)
		{
			var space = new DungeonSpace { Id = plan.Spaces.Count, IsRoom = true, Role = role, Form = form, OtherForm = form, Level = at.Y, Height = height, MinX = at.X, MinZ = at.Z, SizeX = sizeX, SizeZ = sizeZ, Key = -1 };
			plan.Spaces.Add(space);
			return space;
		}

		private static void Floor(DungeonPlan plan, DungeonSpace space, Cell c)
		{
			ref CellState s = ref plan.At(c);
			s.Use = CellUse.Floor;
			s.Space = space.Id;
			space.Floors.Add(c);
		}

		// ── Walking ───────────────────────────────────────────────────

		/// <summary>Walks the largest player from every floor there is to every next one; says what stops them, what they never come to, and who stands in or over something.</summary>
		internal static List<string> Problems(DungeonBuild build, DungeonMesh solid)
		{
			DungeonPlan plan = build.Plan;
			List<string> problems = DungeonProof.Check(build);
			var walk = new DungeonWalk(plan);
			var feet = new DungeonFooting(solid);
			var all = new DungeonWalk.Means { Keys = -1, Secrets = true, Holes = true, OneWaysOpen = true };
			var next = new List<Cell>();
			HashSet<Cell> reached = walk.Reach(walk.StandIn(plan.Spaces[plan.StartSpace]), all);
			foreach (Cell c in plan.AllCells())
			{
				if (!reached.Contains(c))
				{
					if (DungeonPlan.IsFloor(plan[c].Use) && !walk.IsBlocked(c))
					{
						problems.Add($"Nobody comes to {c}.");
					}
					continue;
				}
				walk.Next(c, all, next);
				foreach (Cell n in next)
				{
					string stuck = feet.Walk(plan, DungeonFooting.WithFlights(plan, new List<Cell> { c, n }));
					if (stuck != null)
					{
						problems.Add(stuck);
					}
				}
			}
			foreach (DungeonMark mark in build.Marks)
			{
				bool stands = mark.Kind == DungeonMarkKind.Enemies || mark.Kind == DungeonMarkKind.Lookout || mark.Kind == DungeonMarkKind.StrongEnemy || mark.Kind == DungeonMarkKind.Boss || mark.Kind == DungeonMarkKind.Arrive;
				if (!stands)
				{
					continue;
				}
				float floor = feet.FloorUnder(mark.Position + Vector3.up * 0.2f);
				if (Mathf.Abs(floor - mark.Position.y) > 0.3f)
				{
					problems.Add($"{mark.Kind} at {mark.Position:0.00} has its floor at {floor:0.00}.");
				}
				else if (mark.Count < 2 && !feet.Fits(new Vector3(mark.Position.x, floor, mark.Position.z), out Vector3 against))
				{
					problems.Add($"{mark.Kind} at {mark.Position:0.00} stands in something at {against:0.00}.");
				}
			}
			return problems;
		}

		private static DungeonBuild Build(string text, int turn, SpaceForm form, KitPieceSet set, out DungeonMesh solid)
		{
			DungeonPlan plan = Between(Read(text), turn, form);
			Assert.IsNotNull(plan, "No two doors to join it by.");
			DungeonBuild build = DungeonPlacer.Place(plan, set);
			solid = DungeonJoin.Of(build, set, false);
			return build;
		}

		[Test]
		public void TheLargestPlayer_WalksEverywhere([Values(SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open)] SpaceForm form, [Values(false, true)] bool square)
		{
			var problems = new List<string>();
			// A kit without corners of its own has square ones.
			KitPieceSet set = Set(form, role => square && IsCorner(role));
			foreach (string text in new[] { Tiers, Rounds })
			{
				for (int turn = 0; turn < 8; turn++)
				{
					DungeonBuild build = Build(text, turn, form, set, out DungeonMesh solid);
					problems.AddRange(Problems(build, solid).Select(p => $"{build.Plan.Spaces[0].Preset}, turn {turn}: {p}"));
				}
			}
			CollectionAssert.IsEmpty(problems);
		}

		/// <summary>The game's own rooms, each turned another way. With FISHMMO_DUNGEON_ROOMS=all every one in every turning and form.</summary>
		[Test]
		public void EveryRoomOfTheGame_CanBeWalked()
		{
			var problems = new List<string>();
			var sets = new Dictionary<SpaceForm, KitPieceSet>();
			bool every = Environment.GetEnvironmentVariable("FISHMMO_DUNGEON_ROOMS") == "all";
			var turnings = new List<(RoomPreset Room, int Turn, SpaceForm Form)>();
			for (int i = 0; i < RoomLibrary.Shared.All.Count; i++)
			{
				RoomPreset room = RoomLibrary.Shared.All[i];
				for (int k = 0; k < (every ? 8 * room.Forms.Count : 1); k++)
				{
					turnings.Add((room, every ? k & 7 : i & 7, room.Forms[(every ? k >> 3 : i) % room.Forms.Count]));
				}
			}
			foreach ((RoomPreset preset, int turn, SpaceForm form) in turnings)
			{
				if (!sets.TryGetValue(form, out KitPieceSet set))
				{
					sets.Add(form, set = Set(form));
				}
				DungeonPlan plan = Between(preset, turn, form);
				if (plan == null)
				{
					// Its doors are too close together for two rooms outside.
					continue;
				}
				DungeonBuild build = DungeonPlacer.Place(plan, set);
				problems.AddRange(Problems(build, DungeonJoin.Of(build, set, false)).Select(p => $"{preset.Id}, turn {turn}, {form}: {p}"));
			}
			CollectionAssert.IsEmpty(problems);
		}

		/// <summary>The walks above would say so if something stood in the way.</summary>
		[Test]
		public void WhatStandsInTheWay_IsNoticed()
		{
			KitPieceSet set = Set(SpaceForm.Built);
			DungeonBuild build = Build(Tiers, 0, SpaceForm.Built, set, out DungeonMesh solid);
			CollectionAssert.IsEmpty(Problems(build, solid));
			DungeonPlan plan = build.Plan;
			Cell ledge = plan.AllCells().First(c => Enumerable.Range(0, 4).Any(side => plan[c][side] == EdgeKind.Ledge && plan[c.Step(side)].Use == CellUse.Air));
			int over = Enumerable.Range(0, 4).First(side => plan[ledge][side] == EdgeKind.Ledge && plan[ledge.Step(side)].Use == CellUse.Air);
			// A slope under the whole of the ledge, for a runner comes down farther out.
			Vector3 fall = DungeonPlan.World(ledge) + Sides.Out(over) * 4.6f + Vector3.down * 2f;
			solid.Solid(0).Quad(fall + new Vector3(-2f, 0f, -2f), fall + new Vector3(2f, 0f, -2f), fall + new Vector3(2f, 1f, 2f), fall + new Vector3(-2f, 1f, 2f), new Vector3(0f, -4f, 1f));
			Assert.That(Problems(build, solid), Has.Some.Contains("ledge"));
		}

		// ── What is built ─────────────────────────────────────────────

		private static List<ModularPiece> At(DungeonBuild build, Vector3 at, DungeonRole first, DungeonRole last) =>
			build.Pieces.Where(p => p.Slot >= (int)first && p.Slot <= (int)last && (p.Position - at).sqrMagnitude < 1e-4f).ToList();

		[Test]
		public void ThePieces_AreWhatThePlanSays([Values(Tiers, Rounds)] string text)
		{
			for (int turn = 0; turn < 8; turn++)
			{
				DungeonBuild build = Build(text, turn, SpaceForm.Built, Set(SpaceForm.Built), out _);
				DungeonPlan plan = build.Plan;
				var shapes = new DungeonShapes(plan);
				foreach (Cell c in plan.AllCells().Where(c => plan[c].Use != CellUse.Empty))
				{
					CellState s = plan[c];
					string where = $"turn {turn}, {c}";
					bool floor = s.Use == CellUse.Floor || s.Use == CellUse.Clipped;
					Assert.AreEqual(floor ? 1 : 0, At(build, shapes.Ground(c), s.Wet && s.Cut == CellCut.None ? DungeonRole.Pool : DungeonRole.Floor, s.Wet && s.Cut == CellCut.None ? DungeonRole.Pool : DungeonRole.Floor).Count, $"{where}: floor");
					Assert.AreEqual(s.Cut != CellCut.None && s.Cut != CellCut.Arc ? 1 : 0, At(build, DungeonPlan.World(c), DungeonRole.CutWall, DungeonRole.CutWallHigh).Count, $"{where}: slanting wall");
					for (int side = 0; side < 4; side++)
					{
						Vector3 middle = DungeonPlan.World(c) + Sides.Out(side) * (DungeonPlan.CellSize * 0.5f);
						int walls = At(build, middle, DungeonRole.Wall, DungeonRole.WallHigh).Count(p => Mathf.RoundToInt(p.Yaw / 90f) == side);
						if (s.Cut != CellCut.None && s[side] == EdgeKind.Wall)
						{
							Assert.AreEqual(shapes.Walled(c, side) ? 1 : 0, walls, $"{where}, side {side}: wall behind a corner");
						}
						if (s[side] == EdgeKind.Ledge)
						{
							Assert.IsFalse(build.Pieces.Any(p => p.Slot == (int)DungeonRole.Railing && Mathf.Abs(p.Position.x - middle.x) < 0.1f && Mathf.Abs(p.Position.z - middle.z) < 0.1f && Mathf.Abs(p.Position.y - middle.y) < 4.9f), $"{where}, side {side}: a railing on a ledge");
						}
						if (!DungeonPlan.IsFloor(s.Use) || s[side] == EdgeKind.Wall || s[side] == EdgeKind.Arch)
						{
							continue;
						}
						int fronts = build.Pieces.Where(p => p.Slot >= (int)DungeonRole.Riser1 && p.Slot <= (int)DungeonRole.Riser3 && Mathf.RoundToInt(p.Yaw / 90f) == side && Mathf.Abs(p.Position.x - middle.x) < 0.1f
							&& Mathf.Abs(p.Position.z - middle.z) < 0.1f && p.Position.y > middle.y + 0.1f && p.Position.y < middle.y + 4.9f).Sum(p => p.Slot - (int)DungeonRole.Riser1 + 1);
						Assert.AreEqual(Mathf.Max(0, shapes.Lowest(c, side) - shapes.Lowest(c.Step(side), Sides.Back(side))), fronts, $"{where}, side {side}: quarters of front");
					}
				}
				foreach (DungeonPier pier in plan.Piers)
				{
					int tall = build.Pieces.Count(p => p.Slot >= (int)DungeonRole.Pier && p.Slot <= (int)DungeonRole.PierHigh && Mathf.Abs(p.Position.x - DungeonShapes.Foot(pier.Corner).x) < 0.1f && Mathf.Abs(p.Position.z - DungeonShapes.Foot(pier.Corner).z) < 0.1f);
					Assert.AreEqual(pier.Low ? 0 : 2, tall, $"turn {turn}: pier at {pier.Corner}");
				}
				Assert.AreEqual(plan.Piers.Count(p => p.Low), build.Pieces.Count(p => p.Slot == (int)DungeonRole.PierShort), "short piers");
				Assert.AreEqual(plan.AllCells().Sum(c => Enumerable.Range(0, 2).Count(side => plan[c][side] == EdgeKind.Low)), build.Pieces.Count(p => p.Slot == (int)DungeonRole.LowWall), "low walls");
				foreach (ModularPiece post in build.Pieces.Where(p => p.Slot == (int)DungeonRole.LowWallPost))
				{
					Cell corner = plan.AllCells().Single(c => (DungeonShapes.Foot(c) - new Vector3(post.Position.x, DungeonShapes.Foot(c).y, post.Position.z)).sqrMagnitude < 0.01f && c.Y == Mathf.FloorToInt((post.Position.y + 0.01f) / DungeonPlan.StoreyHeight));
					Assert.IsTrue(DungeonPlacer.LowWallEnds(plan, corner), $"turn {turn}: a post at {corner}, where no low wall ends or turns");
					Assert.IsFalse(plan.Piers.Any(p => p.Corner == corner), $"turn {turn}: a post inside a pier at {corner}");
				}
				foreach (DungeonArc arc in plan.Arcs)
				{
					DungeonRole whole = arc.Radius == 2 ? DungeonRole.RoundWall2 : DungeonRole.RoundWall3;
					Assert.AreEqual(plan.Arcs.Where(a => a.Radius == arc.Radius).Sum(a => a.Storeys), build.Pieces.Count(p => p.Slot >= (int)whole && p.Slot <= (int)whole + 3), "round walls");
				}
				foreach (DungeonLandmark landmark in plan.Landmarks)
				{
					Assert.AreEqual(1, build.Props.Count(p => p.Piece == landmark.Piece && new Vector2(p.Position.x - DungeonPlan.World(landmark.Cell).x, p.Position.z - DungeonPlan.World(landmark.Cell).z).magnitude < 2.5f), "landmark");
				}
			}
		}

		/// <summary>A sculpted space keeps only the pieces its skin has no part of.</summary>
		[Test]
		public void ASculptedSpace_LeavesItsPiecesToItsSkin()
		{
			DungeonPlan plan = Between(Read(Rounds), 0, SpaceForm.Cave);
			DungeonBuild pieces = DungeonPlacer.Place(plan, Set(SpaceForm.Cave)), sculpted = DungeonPlacer.Place(plan, new SculptedSet(Set(SpaceForm.Cave)));
			Assert.IsTrue(pieces.Pieces.Any(p => p.Slot == (int)DungeonRole.Wall));
			// The way in is outside the plan, and built.
			Assert.IsFalse(sculpted.Pieces.Any(p => DungeonSculpt.Covers((DungeonRole)p.Slot) && plan[new Cell(Mathf.FloorToInt(p.Position.x / 5f), Mathf.FloorToInt(p.Position.y / 5f), Mathf.FloorToInt(p.Position.z / 5f))].Space == 0));
			Assert.AreEqual(pieces.Pieces.Count(p => p.Slot == (int)DungeonRole.ArchReveal), sculpted.Pieces.Count(p => p.Slot == (int)DungeonRole.ArchReveal));
		}

		// ── Who stands where ──────────────────────────────────────────

		[Test]
		public void WhoTheRoomWants_StandsWhereItWantsThem()
		{
			for (int turn = 0; turn < 8; turn++)
			{
				DungeonBuild build = Build(Tiers, turn, SpaceForm.Built, Set(SpaceForm.Built), out _);
				DungeonPlan plan = build.Plan;
				Vector3 lookout = plan.Stand(plan.RoomMarks.Single(m => m.Kind == RoomMarkKind.Lookout).Cell), guard = plan.Stand(plan.RoomMarks.Single(m => m.Kind == RoomMarkKind.Guard).Cell);
				Assert.IsTrue(build.Marks.Any(m => m.Kind == DungeonMarkKind.Lookout && m.Position == lookout && m.Count == 1), $"turn {turn}: lookout");
				Assert.IsTrue(build.Marks.Any(m => m.Kind == DungeonMarkKind.Enemies && m.Position == guard && m.Count == 1), $"turn {turn}: guard");
				foreach (DungeonMark pack in build.Marks.Where(m => m.Kind == DungeonMarkKind.Enemies && m.Count > 1))
				{
					// All of the floor they stand about on is level.
					for (int k = 0; k < 4; k++)
					{
						Vector3 at = pack.Position + new Vector3((k & 1) == 0 ? -1f : 1f, 0f, k < 2 ? -1f : 1f) * 0.45f * Mathf.Min(pack.Area.x, pack.Area.y);
						Assert.AreEqual(pack.Position.y, DungeonFooting.Standing(plan, new Cell(Mathf.FloorToInt(at.x / 5f), Mathf.FloorToInt((at.y + 0.01f) / 5f), Mathf.FloorToInt(at.z / 5f))).y, 0.01f, $"turn {turn}: pack at {pack.Position}");
					}
				}
			}
		}

		[Test]
		public void Light_LeadsToTheBoss()
		{
			for (ulong seed = 0; seed < 12; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
				DungeonBuild build = DungeonPlacer.Place(plan, new PlainPieces());
				var lead = new DungeonLead(plan);
				Assert.IsNotEmpty(lead.Openings);
				foreach ((Cell c, int side) in lead.Openings)
				{
					Vector3 middle = DungeonPlan.World(c) + Sides.Out(side) * 2.5f;
					Assert.AreEqual(2, build.Flames.Count(f => !f.Standing && f.Facing == -Sides.Out(side) && Mathf.Abs(Vector3.Dot(f.Position - middle, Sides.Right(side))) < 2f && Mathf.Abs(Vector3.Dot(f.Position - middle, Sides.Out(side))) < 1.5f && f.Position.y > middle.y && f.Position.y < middle.y + 5f), $"seed {seed}: {c}, side {side}");
				}
			}
		}

		// ── Between two rooms ─────────────────────────────────────────

		/// <summary>Two rooms side by side, four cells by four: a doorway at one end of the wall between them, a barred opening two cells wide at the other.</summary>
		internal static DungeonPlan Barred()
		{
			var plan = new DungeonPlan(12, 3, 8) { Seed = 3, Settings = new DungeonSettings { Vistas = 0 } };
			for (int i = 0; i < 2; i++)
			{
				DungeonSpace room = Space(plan, i == 0 ? RoomRole.Start : RoomRole.Boss, SpaceForm.Built, new Cell(2 + i * 4, 0, 2), 4, 4, 1);
				for (int k = 0; k < 16; k++)
				{
					Floor(plan, room, new Cell(2 + i * 4 + (k & 3), 0, 2 + (k >> 2)));
				}
			}
			plan.StartSpace = 0;
			plan.BossSpace = 1;
			plan.Doors.Add(new DungeonDoor { From = new Cell(5, 0, 2), Side = 1, Kind = EdgeKind.Arch });
			plan.SetEdge(new Cell(5, 0, 2), 1, EdgeKind.Arch);
			plan.SetEdge(new Cell(5, 0, 4), 1, EdgeKind.Window);
			plan.SetEdge(new Cell(5, 0, 5), 1, EdgeKind.Window);
			plan.Resolve();
			return plan;
		}

		[Test]
		public void ABarredOpening_IsLookedThrough_AndNothingMore()
		{
			KitPieceSet set = Set(SpaceForm.Built);
			DungeonPlan plan = Barred();
			DungeonBuild build = DungeonPlacer.Place(plan, set);
			CollectionAssert.IsEmpty(Problems(build, DungeonJoin.Of(build, set, false)));
			Assert.AreEqual(2, build.Pieces.Count(p => p.Slot == (int)DungeonRole.Window));
			for (int z = 4; z < 6; z++)
			{
				var c = new Cell(5, 0, z);
				Vector3 middle = DungeonPlan.World(c) + Sides.Out(1) * 2.5f;
				Assert.AreEqual(1, At(build, middle, DungeonRole.Window, DungeonRole.Window).Count);
				Assert.IsEmpty(At(build, middle, DungeonRole.Wall, DungeonRole.WallHigh), "a wall behind the bars");
				Assert.IsFalse(build.Flames.Any(f => !f.Standing && Mathf.Abs(f.Position.x - middle.x) < 1f && Mathf.Abs(f.Position.z - middle.z) < 2.5f), "a torch on the bars");
				Assert.IsFalse(new DungeonWalk(plan).CanPass(c, 1, DungeonWalk.Means.All));
			}
			var field = new DungeonLightField(plan, new List<DungeonFlame>(), null);
			field.BuildNow();
			// Two metres up through the bars, over the sill onto the floor behind it, and beside the opening.
			Assert.Greater(field.Clear(new Vector3(28f, 2f, 22.5f), new Vector3(33f, 2.4f, 23f)), 0.95f);
			Assert.Less(field.Clear(new Vector3(29f, 0.4f, 22.5f), new Vector3(31f, 0.6f, 22.5f)), 0.05f);
			Assert.Less(field.Clear(new Vector3(29f, 4.2f, 22.5f), new Vector3(31f, 4.2f, 22.5f)), 0.05f);
			Assert.Less(field.Clear(new Vector3(29f, 2f, 24.7f), new Vector3(31f, 2f, 24.7f)), 0.05f);
			// From before the opening the doorway shows less of the boss's room than the opening does.
			var sight = new DungeonSight(plan);
			sight.Look(new Cell(4, 0, 5));
			Assert.IsTrue(sight.Sees(1) && sight.Saw(new Cell(7, 0, 5)), "nothing is drawn behind the bars");
		}

		/// <summary>A kit with no such piece has a wall there, for the light and for the eye as well.</summary>
		[Test]
		public void ABarredOpening_ThatNoKitHas_IsAWall()
		{
			KitPieceSet set = Set(SpaceForm.Built, role => role == DungeonRole.Window);
			DungeonPlan plan = Barred();
			DungeonBuild build = DungeonPlacer.Place(plan, set);
			CollectionAssert.IsEmpty(Problems(build, DungeonJoin.Of(build, set, false)));
			var c = new Cell(5, 0, 5);
			Assert.AreEqual(EdgeKind.Wall, plan[c][1]);
			Assert.AreEqual(2, At(build, DungeonPlan.World(c) + Sides.Out(1) * 2.5f, DungeonRole.Wall, DungeonRole.WallHigh).Count, "one face for each room");
			var field = new DungeonLightField(plan, new List<DungeonFlame>(), null);
			field.BuildNow();
			Assert.AreEqual(0f, field.Clear(new Vector3(28f, 2f, 22.5f), new Vector3(33f, 2.4f, 23f)));
			var sight = new DungeonSight(plan);
			sight.Look(new Cell(5, 0, 5));
			Assert.IsFalse(sight.Saw(new Cell(6, 0, 5)));
		}

		// ── Light and sight ───────────────────────────────────────────
		/// <summary>What stands at a point of a plan, read apart from the code under test: how deep it is in stone, metres, or less than nothing in the open.</summary>
		private static float Depth(DungeonPlan plan, Vector3 v)
		{
			var c = new Cell(Mathf.FloorToInt(v.x / 5f), Mathf.FloorToInt(v.y / 5f), Mathf.FloorToInt(v.z / 5f));
			CellState s = plan[c];
			if (s.Use == CellUse.Empty)
			{
				return plan[c.Up(-1)].Use != CellUse.Empty && plan.FormAt(c.Up(-1)) == SpaceForm.Open ? -1f : 1f;
			}
			float x = v.x - c.X * 5f, y = v.y - c.Y * 5f, z = v.z - c.Z * 5f, deep = -1f;
			if (y > 4.5f && !DungeonMesher.OpenAbove(plan, c) && (plan.FormAt(c) != SpaceForm.Open || plan[c.Up()].Use != CellUse.Empty))
			{
				deep = y - 4.5f;
			}
			if (y > 4.5f && plan[c.Up()].Use == CellUse.Hole)
			{
				deep = new Vector2(x - 2.5f, z - 2.5f).magnitude - 1.7f;
			}
			if (DungeonPlan.IsFloor(s.Use) && s.Rise > 0)
			{
				deep = Mathf.Max(deep, s.Rise * 1.25f - y);
			}
			for (int side = 0; side < 4; side++)
			{
				float off = side == 0 ? 5f - z : side == 1 ? 5f - x : side == 2 ? z : x, along = Mathf.Abs((side & 1) == 0 ? x - 2.5f : z - 2.5f);
				// A door counts as shut: what is asked is whether too little is drawn.
				bool wall = s[side] == EdgeKind.Wall || s[side] == EdgeKind.Locked || s[side] == EdgeKind.OneWay || s[side] == EdgeKind.Secret || s[side] == EdgeKind.Arch && (along > DungeonMesher.ArchHalfWidth || y > DungeonMesher.ArchSpring + DungeonMesher.ArchRise * (1f - along * along / 2.25f));
				wall |= s[side] == EdgeKind.Window && (along > DungeonMesher.WindowHalfWidth || y < DungeonMesher.WindowLow || y > DungeonMesher.WindowTop);
				deep = Mathf.Max(deep, wall ? DungeonMesher.HalfWall - off : -1f);
			}
			foreach (DungeonPier pier in plan.Piers)
			{
				Vector3 foot = DungeonShapes.Foot(pier.Corner);
				if (!pier.Low && v.y >= foot.y)
				{
					deep = Mathf.Max(deep, DungeonMesher.HalfPier - Mathf.Max(Mathf.Abs(v.x - foot.x), Mathf.Abs(v.z - foot.z)));
				}
			}
			return deep;
		}

		/// <summary>The mist is told of flights and raised floors round each cell, and of what stands past an open corner.</summary>
		[Test]
		public void WhatStandsLowDown_IsToldToTheMist()
		{
			int flights = 0, corners = 0, open = 0;
			for (ulong seed = 1; seed <= 6; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
				var field = new DungeonLightField(plan, DungeonPlacer.Place(plan, Set(SpaceForm.Built)).Flames, null);
				field.BuildNow();
				byte[] texels = Lists(field);
				int cells = plan.SizeX * plan.SizeY * plan.SizeZ;
				foreach (Cell c in plan.AllCells())
				{
					if (plan[c].Use == CellUse.Empty)
					{
						continue;
					}
					uint word = Word(texels, cells + (c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X);
					int low = (int)(word >> 20 & 31), past = (int)(word >> 25 & 15);
					Assert.AreEqual(plan[c].Use == CellUse.Stair || plan[c].Use == CellUse.Step, (low & 16) != 0, $"seed {seed} {c}");
					for (int side = 0; side < 4; side++)
					{
						Cell beyond = c.Step(side), corner = beyond.Step((side + 1) & 3);
						bool flight = plan[beyond].Use == CellUse.Stair, behind = plan[corner].Use == CellUse.Stair || plan[corner].Use == CellUse.Empty;
						Assert.IsTrue(!flight || (low & 1 << side) != 0, $"seed {seed} {c}: the flight on side {side}");
						Assert.IsTrue(!behind || (past & 1 << side) != 0, $"seed {seed} {c}: past the corner after side {side}");
						flights += flight ? 1 : 0;
						corners += behind ? 1 : 0;
						open += (past & 1 << side) == 0 ? 1 : 0;
					}
				}
			}
			Assert.Greater(flights, 20);
			Assert.Greater(corners, 100);
			Assert.Greater(open, 100, "mist lies across the open floor of a room");
		}

		private static byte[] Lists(DungeonLightField field)
		{
			using var texels = new Unity.Collections.NativeArray<byte>(DungeonLightField.ListWidth * field.ListHeight * 4, Unity.Collections.Allocator.Temp);
			field.WriteLists(texels);
			return texels.ToArray();
		}

		private static ushort[] Grid(DungeonLightField field)
		{
			using var texels = new Unity.Collections.NativeArray<ushort>(DungeonLightField.GridWidth * field.GridHeight * 4, Unity.Collections.Allocator.Temp);
			field.WriteGrid(texels);
			return texels.ToArray();
		}

		private static uint Word(byte[] texels, int number) => (uint)(texels[number * 4] | texels[number * 4 + 1] << 8 | texels[number * 4 + 2] << 16 | texels[number * 4 + 3] << 24);

		/// <summary>What FishDungeonField.hlsl reads, in its own steps: a node of the grid, from the tile a cell is in.</summary>
		private static Vector4 Node(DungeonPlan plan, byte[] lists, ushort[] grid, Cell cell, int x, int y, int z)
		{
			int cells = plan.SizeX * plan.SizeY * plan.SizeZ, wide = plan.SizeX + 3 >> 2, deep = plan.SizeZ + 3 >> 2;
			uint tile = Word(lists, cells * 2 + ((y >> 1) * deep + (cell.Z >> 2)) * wide + (cell.X >> 2));
			int column = (int)(tile % 100) * 20 + (y & 1) * 10 + x - (cell.X >> 2) * 8 + 1, row = (int)(tile / 100) * 10 + z - (cell.Z >> 2) * 8 + 1, at = (row * DungeonLightField.GridWidth + column) * 4;
			return new Vector4(Mathf.HalfToFloat(grid[at]), Mathf.HalfToFloat(grid[at + 1]), Mathf.HalfToFloat(grid[at + 2]), Mathf.HalfToFloat(grid[at + 3]));
		}

		/// <summary>The two textures hold what the field says, read as the shader reads them, and take little room.</summary>
		[Test]
		public void TheLight_IsReadAsItWasWorkedOut([Values(3ul, 8ul)] ulong seed)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Areas = 1 }, seed);
			var field = new DungeonLightField(plan, DungeonPlacer.Place(plan, Set(SpaceForm.Built)).Flames, null);
			field.BuildNow();
			byte[] lists = Lists(field);
			ushort[] grid = Grid(field);
			int cells = plan.SizeX * plan.SizeY * plan.SizeZ, looked = 0, across = 0, lit = 0, used = plan.AllCells().Count(c => plan[c].Use != CellUse.Empty);
			var random = new DungeonRandom(seed);
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use == CellUse.Empty || random.Range(0, 7) != 0)
				{
					continue;
				}
				// Middle nodes, between the cell's own and, where nothing stands there, on into the next cell.
				for (int k = 0; k < 4; k++)
				{
					float x = random.Range(0, 100) * 0.01f, y = random.Range(0, 100) * 0.01f, z = random.Range(0, 100) * 0.01f;
					bool acrossX = plan[c][x > 0.5f ? 1 : 3] == EdgeKind.Open, acrossZ = plan[c][z > 0.5f ? 0 : 2] == EdgeKind.Open;
					x = acrossX ? x : Mathf.Clamp(x, 0.25f, 0.75f);
					z = acrossZ ? z : Mathf.Clamp(z, 0.25f, 0.75f);
					y = Mathf.Clamp(y, 0.25f, 0.75f);
					Vector4 wanted = field.GridAt((new Vector3(c.X + x, c.Y + y, c.Z + z)) * 5f, c), read = Vector4.zero;
					float gx = (c.X + x) * 2f - 0.5f, gy = (c.Y + y) * 2f - 0.5f, gz = (c.Z + z) * 2f - 0.5f;
					int x0 = Mathf.FloorToInt(gx), y0 = Mathf.FloorToInt(gy + 1e-4f), z0 = Mathf.FloorToInt(gz);
					for (int n = 0; n < 8; n++)
					{
						float share = ((n & 1) != 0 ? gx - x0 : 1f - gx + x0) * ((n & 2) != 0 ? gy - y0 : 1f - gy + y0) * ((n & 4) != 0 ? gz - z0 : 1f - gz + z0);
						read += share > 1e-3f ? Node(plan, lists, grid, c, x0 + (n & 1), y0 + (n >> 1 & 1), z0 + (n >> 2)) * share : Vector4.zero;
					}
					Assert.Less((read - wanted).magnitude, 0.01f + wanted.magnitude * 0.01f, $"{c} at {x} {y} {z}: {read} for {wanted}");
					looked++;
					across += x < 0.25f || x > 0.75f || z < 0.25f || z > 0.75f ? 1 : 0;
				}
				int first = cells * 2 + (plan.SizeX + 3 >> 2) * plan.SizeY * (plan.SizeZ + 3 >> 2) + 3 & ~3, place = (int)(Word(lists, cells + (c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X) & 0xFFFFF);
				if (place > 0)
				{
					// Its strongest light reaches it.
					int at = (first + (place - 1) * 4) * 4, light = (lists[at] | (lists[at + 1] & 127) << 8) - 1;
					Assert.IsTrue(light >= 0 && light < field.Lights.Count, $"{c}: light {light}");
					Vector3 middle = new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f) * 5f;
					Assert.Less((field.Lights[light].Position - middle).magnitude, field.Lights[light].Reach + 4.4f, $"{c}: light {light}");
					lit++;
				}
			}
			Assert.Greater(looked, 500);
			Assert.Greater(across, 100);
			Assert.Greater(lit, 50);
			long bytes = lists.LongLength + grid.LongLength * 2;
			Assert.Less(bytes, cells * 14L + used * 160L + 400000L, $"{bytes / 1048576f:0.0} MB for {cells} cells, {used} in use");
		}

		/// <summary>The last rooms of a dungeon with more fires than a thousand are lit as the first are, and the table holds every fire where the shader looks for it.</summary>
		[Test]
		public void EveryFireOfAGreatDungeon_GivesLight()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Areas = 1 }, 3ul);
			List<DungeonFlame> real = DungeonPlacer.Place(plan, Set(SpaceForm.Built)).Flames;
			var flames = new List<DungeonFlame>();
			// Those of the first rooms over and over, and only then the rest.
			while (flames.Count < 1500)
			{
				flames.AddRange(real.Take(10));
			}
			DungeonFlame last = real[real.Count - 1];
			flames.Add(last);
			var field = new DungeonLightField(plan, flames, null);
			field.BuildNow();
			Assert.AreEqual(flames.Count, field.Lights.Count);
			Assert.Greater(field.LightAt(last.Position + Vector3.down, Vector3.up, out _).magnitude, 0.5f, "the last fire lights nothing");
			var table = new float[DungeonLightField.LightWidth * field.LightHeight * 4];
			field.WriteLights(table);
			int number = flames.Count - 1, at = (number / 256 * 2 * 256 + number % 256) * 4;
			Assert.AreEqual(last.Position.x, table[at], 1e-4f);
			Assert.AreEqual(last.Position.z, table[at + 2], 1e-4f);
			Assert.AreEqual(last.Reach, table[at + 3], 1e-4f);
			Assert.Greater(table[at + 256 * 4], 0f, "its colour");
		}

		/// <summary>A door that opens or shuts changes some pieces of the textures, and they are then as if all had been written again.</summary>
		[Test]
		public void ADoorThatMoves_ChangesOnlyItsPieces()
		{
			int doors = 0;
			long pieces = 0, whole = 0;
			for (ulong seed = 1; seed <= 3; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
				var field = new DungeonLightField(plan, DungeonPlacer.Place(plan, Set(SpaceForm.Built)).Flames, null);
				field.BuildNow();
				Assert.IsTrue(field.Anew);
				byte[] lists = Lists(field);
				ushort[] grid = Grid(field);
				var listPatch = new DungeonLightPatch();
				var gridPatch = new DungeonLightPatch();
				Assert.IsFalse(field.WriteChanges(listPatch, gridPatch), "at first all of it is to be written");
				field.Clean();
				for (int i = 0; i < 12; i++)
				{
					DungeonDoor door = plan.Doors[i % plan.Doors.Count];
					field.SetDoor(door.From, door.Side, i / plan.Doors.Count % 2 == 1 || (i & 1) == 0);
					if (i % 5 == 4)
					{
						field.SetLight(i, (i & 1) == 0);
					}
					if (!field.Changed)
					{
						continue;
					}
					if (field.WriteChanges(listPatch, gridPatch))
					{
						foreach (DungeonLightPatch.Part part in listPatch.Pieces)
						{
							for (int y = 0; y < part.Height; y++)
							{
								System.Array.Copy(listPatch.Texels, ((part.Y + y) * listPatch.Width + part.X) * 4, lists, ((part.ToY + y) * DungeonLightField.ListWidth + part.ToX) * 4, part.Width * 4);
							}
						}
						foreach (DungeonLightPatch.Part part in gridPatch.Pieces)
						{
							for (int y = 0; y < part.Height; y++)
							{
								System.Buffer.BlockCopy(gridPatch.Texels, ((part.Y + y) * gridPatch.Width + part.X) * 8, grid, ((part.ToY + y) * DungeonLightField.GridWidth + part.ToX) * 8, part.Width * 8);
							}
						}
						CollectionAssert.AreEqual(Lists(field), lists, $"seed {seed}, door {i}: the lists");
						CollectionAssert.AreEqual(Grid(field), grid, $"seed {seed}, door {i}: the grid");
						doors++;
						pieces += (listPatch.Width * listPatch.Height + gridPatch.Width * gridPatch.Height * 2L) * 4L;
						whole += lists.Length + grid.Length * 2L;
					}
					else
					{
						lists = Lists(field);
						grid = Grid(field);
					}
					field.Clean();
				}
			}
			Assert.Greater(doors, 10);
			Assert.Less(pieces, whole, "the pieces are more than the whole");
		}

		/// <summary>Light goes where a line goes: past piers and over the edges of tiers, not through them.</summary>
		[Test]
		public void Light_StopsAtPiersAndRaisedFloors()
		{
			int seen = 0, dark = 0, behindPier = 0, behindTier = 0;
			var wrong = new List<string>();
			for (int turn = 0; turn < 8; turn++)
			{
				DungeonPlan plan = Between(Read(Tiers), turn, SpaceForm.Built);
				var field = new DungeonLightField(plan, new List<DungeonFlame>(), null);
				field.BuildNow();
				var random = new DungeonRandom((ulong)turn + 40);
				DungeonSpace room = plan.Spaces[0];
				Vector3 Place()
				{
					while (true)
					{
						var at = new Vector3(random.Range(room.MinX * 5f, (room.MinX + room.SizeX) * 5f), random.Range(0.2f, 9f), random.Range(room.MinZ * 5f, (room.MinZ + room.SizeZ) * 5f));
						if (Depth(plan, at) < 0f)
						{
							return at;
						}
					}
				}
				for (int i = 0; i < 3000; i++)
				{
					Vector3 from = Place(), to = Place();
					float deepest = -1f, clear = field.Clear(from, to), length = (to - from).magnitude;
					Vector3 inside = from;
					for (float d = 0f; d < length; d += 0.04f)
					{
						Vector3 at = Vector3.Lerp(from, to, d / length);
						float deep = Depth(plan, at);
						if (deep > deepest)
						{
							deepest = deep;
							inside = at;
						}
					}
					var cell = new Cell(Mathf.FloorToInt(inside.x / 5f), Mathf.FloorToInt(inside.y / 5f), Mathf.FloorToInt(inside.z / 5f));
					seen += clear > 0.99f ? 1 : 0;
					dark += clear < 0.01f ? 1 : 0;
					if (deepest > 0f && clear < 0.01f)
					{
						bool tier = plan[cell].Rise > 0 && inside.y - cell.Y * 5f < plan[cell].Rise * 1.25f, pier = plan.Piers.Any(p => !p.Low && Mathf.Max(Mathf.Abs(inside.x - p.Corner.X * 5f), Mathf.Abs(inside.z - p.Corner.Z * 5f)) < DungeonMesher.HalfPier);
						behindTier += tier ? 1 : 0;
						behindPier += pier ? 1 : 0;
					}
					// The corner of a pier in the light's own cell, a hand deep, and what softens an edge are let go.
					if (clear > 0.99f && deepest > 0.45f)
					{
						wrong.Add($"turn {turn}: seen from {from:0.00} to {to:0.00} through {deepest:0.00} m at {inside:0.00}");
					}
					if (clear < 0.01f && deepest < 0f)
					{
						wrong.Add($"turn {turn}: dark from {from:0.00} to {to:0.00}, where nothing stands");
					}
				}
			}
			Assert.LessOrEqual(wrong.Count, (seen + dark) / 200, string.Join("\n", wrong.Take(12)));
			Assert.Greater(seen, 2000);
			Assert.Greater(behindPier, 200, "no line met a pier: the test proves nothing");
			Assert.Greater(behindTier, 200, "no line met a tier: the test proves nothing");
		}

		/// <summary>Whatever a line of sight comes to is among what is drawn, from a balcony, over a low wall, down into the open and up again.</summary>
		[Test]
		public void NothingInView_IsLeftOut([Values(SpaceForm.Built, SpaceForm.Open)] SpaceForm form)
		{
			var missed = new List<string>();
			int storeysApart = 0;
			foreach (string text in new[] { Tiers, Rounds, null, "" })
			{
				for (int turn = 0; turn < 4; turn++)
				{
					// Then two rooms with bars between them, and at last whole dungeons.
					DungeonPlan plan = text == "" ? DungeonGenerator.Generate(DungeonProofTests.Settings(turn + 20, form == SpaceForm.Open), (ulong)turn + 20) : text == null ? Barred() : Between(Read(text), turn, form);
					var sight = new DungeonSight(plan);
					var random = new DungeonRandom((ulong)turn + 7);
					List<Cell> used = plan.AllCells().Where(c => plan[c].Use != CellUse.Empty).ToList();
					for (int e = 0; e < 60; e++)
					{
						Cell c = random.Pick(used);
						var eye = new Vector3((c.X + random.Range(0.02f, 0.98f)) * 5f, (c.Y + random.Range(0.02f, 0.88f)) * 5f, (c.Z + random.Range(0.02f, 0.98f)) * 5f);
						if (Depth(plan, eye) > 0f)
						{
							continue;
						}
						sight.Forget();
						sight.Look(c);
						for (int i = 0; i < 250; i++)
						{
							Vector3 way = new Vector3(random.Range(-1f, 1f), random.Range(-0.7f, 0.7f), random.Range(-1f, 1f)).normalized;
							for (float d = 0f; d < 80f; d += 0.09f)
							{
								Vector3 at = eye + way * d;
								var n = new Cell(Mathf.FloorToInt(at.x / 5f), Mathf.FloorToInt(at.y / 5f), Mathf.FloorToInt(at.z / 5f));
								if (Depth(plan, at) > 0f || !plan.Inside(n))
								{
									break;
								}
								if (plan[n].Use == CellUse.Empty)
								{
									continue;
								}
								storeysApart += n.Y != c.Y ? 1 : 0;
								if (!sight.Saw(n) || !sight.Sees(plan[n].Space))
								{
									missed.Add($"{plan.Spaces[0].Preset}, turn {turn}: {n} from {eye:0.00}");
									break;
								}
							}
						}
					}
				}
			}
			CollectionAssert.IsEmpty(missed);
			Assert.Greater(storeysApart, 1000);
		}
	}
}
