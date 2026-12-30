using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Turns a plan into pieces of its kits: which prefab stands in which cell, on which side, turned which way; and with them
	/// the fires, the furniture and the places of everything the game runs. The same plan and kits always give the same list, on
	/// a server, in a browser and in the editor.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One rule per side.</b> Everything between two cells comes from the side's <see cref="EdgeKind"/>. Each of the two cells
	/// has its own face of it, from its own kit; what stands in the side itself (an opening's reveal, a beam, a railing) is
	/// placed once, from the first cell's.
	/// </para>
	/// <para>
	/// <b>Frames.</b> A piece on a side stands at the middle of the side at floor level, its Z pointing out of the cell and its
	/// X to the right. A post stands on the corner at the right end of a side, turned as that side, the cell at its -X and -Z.
	/// A piece on a floor or a ceiling stands at the middle of the cell's floor and is never turned, so what is painted on it
	/// runs on into the next cell. A flight's pieces stand where its first step rises, Z ahead.
	/// </para>
	/// <para>
	/// <b>Heights.</b> A floor inside a room can lie some quarters of a storey over its storey's: its own piece stands at that
	/// height, and wherever something lower is beside it a front goes down to that. Walls, posts and piers always start at the
	/// storey's own height, behind the raised floor, so they meet whatever stands beside them.
	/// </para>
	/// <para>
	/// Every pick is drawn from the seed and the place, not from a running number, so a change in one corner of a plan moves
	/// nothing in another. Nothing here touches an asset or keeps anything between calls: several can run at once.
	/// </para>
	/// </remarks>
	public sealed class DungeonPlacer
	{
		private const float Size = DungeonPlan.CellSize, Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight;
		internal static readonly Color Firelight = new Color(1f, 0.62f, 0.3f);

		private readonly DungeonPlan plan;
		private readonly IDungeonPieceSet set;
		private readonly DungeonBuild build;
		private readonly DungeonShapes shapes;
		private readonly float ruin;
		private readonly Dictionary<int, int> bottoms = new Dictionary<int, int>();
		private DungeonDressing dressing;

		private DungeonPlacer(DungeonPlan plan, IDungeonPieceSet set)
		{
			this.plan = plan;
			this.set = set;
			shapes = new DungeonShapes(plan, set);
			build = new DungeonBuild { Plan = plan };
			ruin = plan.Settings != null ? Mathf.Clamp01(plan.Settings.Ruin) : 0.4f;
		}

		public static DungeonBuild Place(DungeonPlan plan, IDungeonPieceSet set)
		{
			DungeonBuild made = null;
			IEnumerator<int> steps = Steps(plan, set, build => made = build);
			while (steps.MoveNext())
			{
			}
			return made;
		}

		/// <summary>The same in steps, for whoever has no other thread and may not stand still that long.</summary>
		/// <param name="done">Given the dungeon with the last step.</param>
		public static IEnumerator<int> Steps(DungeonPlan plan, IDungeonPieceSet set, Action<DungeonBuild> done)
		{
			var placer = new DungeonPlacer(plan, set);
			var stages = new Action[]
			{
				placer.Windows, placer.Pillars, placer.Flames, placer.Glows, placer.Traps, () => placer.dressing = DungeonDressing.Dress(placer.build, set, placer.shapes), placer.Cells, placer.Edges, placer.Corners,
				placer.Piers, placer.LowWallPosts, placer.Seams, placer.Vistas, placer.WayIn, placer.Posts, placer.Flights, placer.Furniture, placer.Growths,
			};
			yield return 0;
			for (int i = 0; i < stages.Length; i++)
			{
				stages[i]();
				yield return i + 1;
			}
			done(placer.build);
		}

		/// <summary>
		/// A corridor by itself, one cell wide and running north from the grid's corner, with an arch at its far end and nothing
		/// in it: what an entrance opens into.
		/// </summary>
		public static DungeonBuild Corridor(int cells, ulong seed, SpaceForm form, IDungeonPieceSet set)
		{
			var plan = new DungeonPlan(1, 1, cells) { Seed = seed, Settings = new DungeonSettings() };
			var space = new DungeonSpace { Form = form, OtherForm = form, SizeX = 1, SizeZ = cells };
			plan.Spaces.Add(space);
			for (int z = 0; z < cells; z++)
			{
				var c = new Cell(0, 0, z);
				ref CellState s = ref plan.At(c);
				s.Use = CellUse.Floor;
				s.Space = 0;
				space.Floors.Add(c);
				if (z + 1 < cells)
				{
					plan.SetEdge(c, 0, EdgeKind.Open);
				}
			}
			plan.SetEdge(new Cell(0, 0, cells - 1), 0, EdgeKind.Arch);
			plan.Resolve();
			var placer = new DungeonPlacer(plan, set);
			placer.Cells();
			placer.Edges();
			placer.Posts();
			return placer.build;
		}

		// ── Picking ───────────────────────────────────────────────────

		/// <summary>A number that is always the same for the same place and purpose.</summary>
		private ulong Draw(int x, int y, int z, int side, int salt)
		{
			unchecked
			{
				ulong place = (ulong)(x * 73856093 ^ y * 19349663 ^ z * 83492791) << 16 ^ (ulong)(side * 4099 + salt * 17);
				return DungeonRandom.Mix(plan.Seed, place);
			}
		}

		private static float Unit(ulong number) => (number >> 40) / 16777216f;

		/// <summary>A variant of a role by weight, or -1 when the kit has none.</summary>
		private int Pick(int kit, DungeonRole role, ulong number, bool flat = false)
		{
			int count = set.Variants(kit, role);
			float total = 0f;
			for (int i = 0; i < count; i++)
			{
				total += !flat || set.Flat(kit, role, i) ? set.Weight(kit, role, i) : 0f;
			}
			if (total <= 0f)
			{
				return count > 0 ? 0 : -1;
			}
			float left = Unit(number) * total;
			int last = 0;
			for (int i = 0; i < count; i++)
			{
				float weight = !flat || set.Flat(kit, role, i) ? set.Weight(kit, role, i) : 0f;
				if (weight <= 0f)
				{
					continue;
				}
				last = i;
				left -= weight;
				if (left < 0f)
				{
					break;
				}
			}
			return last;
		}

		private void Add(int kit, DungeonRole role, int variant, Vector3 at, int side, int group)
		{
			if (variant >= 0)
			{
				build.Pieces.Add(new ModularPiece((int)role, variant, at, 90f * (side & 3), group, kit));
			}
		}

		/// <summary>Places a piece about a cell, its variant drawn from the place.</summary>
		private void Put(Cell c, int kit, DungeonRole role, Vector3 at, int side, bool flat = false)
		{
			if (shapes.Sculpted(c) && DungeonSculpt.Covers(role))
			{
				// Part of the space's skin.
				return;
			}
			int salt = (int)role, y = c.Y;
			if (role >= DungeonRole.Wall && role <= DungeonRole.SecretHigh || role >= DungeonRole.Post && role <= DungeonRole.PostHigh)
			{
				// All the storeys of a wall that runs up through a tall room draw the same number: a pilaster goes on to the ceiling.
				int first = role >= DungeonRole.Post ? (int)DungeonRole.Post : (int)DungeonRole.Wall + (((int)role - (int)DungeonRole.Wall) & ~3);
				int height = salt - first;
				salt = first;
				Cell under = c.Up(-1);
				while (height > 1 && plan.Inside(under) && plan[under].Space == plan[c].Space && plan[under].Use != CellUse.Empty)
				{
					y = under.Y;
					if (Foot(plan[under]))
					{
						break;
					}
					under = under.Up(-1);
				}
			}
			Add(kit, role, Pick(kit, role, Draw(c.X, y, c.Z, side, salt), flat), at, side, plan[c].Space);
		}

		private static Vector3 Middle(Cell c, int side) => DungeonPlan.World(c) + Sides.Out(side) * Half;

		private bool Under(Cell c) => plan.FormAt(c) == SpaceForm.Open;

		/// <summary>Whether nothing is over a cell but the sky: out in the open a gallery or a bridge still has an underside.</summary>
		private bool Sky(Cell c) => Under(c) && plan[c.Up()].Use == CellUse.Empty;

		/// <summary>Whether a wall starts at this storey's floor.</summary>
		private static bool Foot(in CellState s) => s.Use == CellUse.Floor || s.Use == CellUse.Stair || s.Use == CellUse.Hole || s.Use == CellUse.Step || s.Use == CellUse.Clipped;

		/// <summary>Whether a kit has a piece for a role.</summary>
		private bool Has(int kit, DungeonRole role) => set.Variants(kit, role) > 0;

		/// <summary>One of the four heights of a role: Whole, Low, Mid, High.</summary>
		private DungeonRole Tall(DungeonRole whole, Cell c) => Tall(whole, Foot(plan[c]), !DungeonMesher.OpenAbove(plan, c));

		private static DungeonRole Tall(DungeonRole whole, bool foot, bool crown) => whole + (foot ? crown ? 0 : 1 : crown ? 3 : 2);

		private static bool Opening(EdgeKind kind) => kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret;

		/// <summary>Whether a side has a wall of its own from post to post, with an opening or without.</summary>
		private static bool Rock(EdgeKind kind) => kind == EdgeKind.Wall || kind == EdgeKind.Window || Opening(kind);

		private static bool Solid(EdgeKind kind) => Rock(kind) || kind == EdgeKind.Vista;

		// ── Floors and ceilings ───────────────────────────────────────

		private void Cells()
		{
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Use == CellUse.Empty)
				{
					continue;
				}
				int kit = plan.KitAt(c);
				Vector3 at = DungeonPlan.World(c);
				if (s.Use == CellUse.Floor || s.Use == CellUse.Clipped)
				{
					Put(c, kit, Pools(c) ? DungeonRole.Pool : DungeonRole.Floor, shapes.Ground(c), 0);
				}
				else if (s.Use == CellUse.Step)
				{
					Step(c, s, kit);
				}
				else if (s.Use == CellUse.Hole)
				{
					Put(c, kit, DungeonRole.BrokenFloor, at, 0);
				}
				else if (AreaSurface.IsShelf(plan, c) && c.Y > Bottom(s.Space))
				{
					Put(c, kit, DungeonRole.Floor, at, 0);
				}
				if (Sky(c))
				{
					continue;
				}
				if (plan[c.Up()].Use == CellUse.Hole)
				{
					Put(c, kit, DungeonRole.BrokenCeiling, at, 0);
				}
				else if (!DungeonMesher.OpenAbove(plan, c))
				{
					Put(c, kit, DungeonRole.Ceiling, at, 0);
				}
			}
		}

		/// <summary>The lowest storey of a great area, where what lies below is drawn instead of a floor.</summary>
		private int Bottom(int space)
		{
			if (!bottoms.TryGetValue(space, out int low))
			{
				low = int.MaxValue;
				if (AreaDesign.OfPreset(plan.Spaces[space].Preset) != null)
				{
					foreach (Cell c in plan.AllCells())
					{
						if (c.Y < low && plan[c].Space == space && plan[c].Use != CellUse.Empty)
						{
							low = c.Y;
						}
					}
				}
				else if (plan.Spaces[space].Role == RoomRole.Boss || plan.Spaces[space].Role == RoomRole.MiniBoss)
				{
					// What stands behind a boss stands on something.
					low = -1;
				}
				bottoms.Add(space, low);
			}
			return low;
		}

		/// <summary>Whether a cell's floor is laid lower, with water on it. Not under a slanting wall, whose foot would hang over it.</summary>
		private bool Pools(Cell c)
		{
			CellState s = plan[c];
			return s.Wet && s.Use == CellUse.Floor && !shapes.IsCut(c) && Has(plan.KitAt(c), DungeonRole.Pool);
		}

		/// <summary>A short flight a cell long, with the flanks that can be seen.</summary>
		private void Step(Cell c, in CellState s, int kit)
		{
			int side = s.StepSide, second = s.Climb > 1 ? 1 : 0;
			Vector3 at = Middle(c, Sides.Back(side)) + Vector3.up * (s.Rise * DungeonPlan.Quarter);
			Put(c, kit, DungeonRole.Step1 + second, at, side);
			for (int k = 0; k < 2; k++)
			{
				int flank = side + (k == 0 ? 3 : 1) & 3;
				if (!Solid(s[flank]) && shapes.FlankShows(c, flank))
				{
					Put(c, kit, DungeonRole.StepFlankLeft1 + second * 2 + k, at, side);
				}
			}
		}

		// ── Sides ─────────────────────────────────────────────────────

		/// <summary>
		/// Makes a plain wall of every barred opening that cannot be built: light and sight go by the plan, and would go through
		/// the wall that stands there instead.
		/// </summary>
		private void Windows()
		{
			foreach (Cell c in plan.AllCells())
			{
				for (int side = 0; side < 2; side++)
				{
					if (plan[c][side] == EdgeKind.Window && WindowKit(c, side) < 0)
					{
						plan.SetEdge(c, side, EdgeKind.Wall);
					}
				}
			}
		}

		/// <summary>The kit a barred opening is taken from, the same for both of its rooms, or -1 where it cannot be: in the rock or under the sky, behind a slanting wall, beside a flight or a floor that comes up to the sill.</summary>
		private int WindowKit(Cell c, int side)
		{
			Cell n = c.Step(side);
			bool Stands(Cell at, int to)
			{
				CellState s = plan[at];
				return s.Use != CellUse.Empty && s.Use != CellUse.Stair && s.Use != CellUse.Step && plan.FormAt(at) == SpaceForm.Built && !shapes.Replaced(at, to) && shapes.Lowest(at, to) == 0;
			}
			if (!Stands(c, side) || !Stands(n, Sides.Back(side)))
			{
				return -1;
			}
			int kit = plan.KitAt(c), other = plan.KitAt(n);
			return Has(kit, DungeonRole.Window) ? kit : Has(other, DungeonRole.Window) ? other : -1;
		}
		/// <summary>
		/// The front of a raised floor or of the body under a short flight, down to whatever lies lower beside it: in one piece up
		/// to three quarters of a storey, else in two. A floor's own thickness at the storey's height is <see cref="Drop"/>'s.
		/// </summary>
		private void Front(Cell c, in CellState s, int kit, int side, Vector3 at)
		{
			if (!DungeonPlan.IsFloor(s.Use) || Solid(s[side]))
			{
				return;
			}
			int top = shapes.Lowest(c, side), low = shapes.Lowest(c.Step(side), Sides.Back(side));
			while (top > low)
			{
				int high = Mathf.Min(3, top - low);
				Put(c, kit, DungeonRole.Riser1 + (high - 1), at + Vector3.up * (top * DungeonPlan.Quarter), side);
				top -= high;
			}
		}

		/// <summary>What keeps one from a drop a storey deep, or more.</summary>
		private void Rail(Cell c, Cell n, int side)
		{
			bool here = DungeonPlan.IsFloor(plan[c].Use), there = DungeonPlan.IsFloor(plan[n].Use);
			if (here == there)
			{
				// Beside a short flight, where both are floors: too low a drop for a railing, and it would stand in the slope.
				return;
			}
			Cell stand = here ? c : n;
			int facing = here ? side : Sides.Back(side), kit = plan.KitAt(stand);
			CellState s = plan[stand];
			if (shapes.Sculpted(stand) && SculptField.Parapet(AreaDesign.OfPreset(plan.Spaces[s.Space].Preset)))
			{
				// A rib of its own rock.
				return;
			}
			Vector3 at = Middle(stand, facing) + Vector3.up * (shapes.Lowest(stand, facing) * DungeonPlan.Quarter);
			if (s.Use == CellUse.Step && ((facing ^ s.StepSide) & 1) != 0)
			{
				if (s.Climb == 2)
				{
					// As steep as a flight, and as long as half of one.
					Put(stand, kit, facing == (s.StepSide + 3 & 3) ? DungeonRole.StairRailLeft : DungeonRole.StairRailRight, shapes.Ground(stand), s.StepSide);
					return;
				}
				Put(stand, kit, DungeonRole.Railing, at + Vector3.up * DungeonPlan.Quarter, facing);
			}
			Put(stand, kit, DungeonRole.Railing, at, facing);
		}

		private void Edge(Cell c, in CellState s, int side)
		{
			Cell n = c.Step(side);
			CellState t = plan[n];
			bool alone = t.Use == CellUse.Empty;
			// A side between two cells has a face for each of them, and what stands in it once.
			bool first = alone || side < 2;
			int kit = plan.KitAt(c);
			Vector3 at = Middle(c, side);
			EdgeKind kind = s[side];
			Front(c, s, kit, side, at);
			if (Pools(c) && !(Pools(n) && t.Space == s.Space && t.Rise == s.Rise))
			{
				Put(c, kit, DungeonRole.PoolRim, shapes.Ground(c) + Sides.Out(side) * Half, side);
			}
			if (kind == EdgeKind.Wall && (shapes.Replaced(c, side) || DungeonShapes.Tops(s, side)))
			{
				// A slanting or round wall stands before it (Corners), or a short flight fills it to its top.
				return;
			}
			if (kind == EdgeKind.Wall && s.Use == CellUse.Stair && s.Stair >= 0 && plan.Stairs[s.Stair].Run(1) == c && plan.Stairs[s.Stair].Side == side)
			{
				// Buried under the flight, but for the top steps: it would stand up out of them.
				return;
			}
			// Under the sky the edges are two storeys high, from the lowest floor up, and one more where that leaves one over.
			bool open = Under(c);
			DungeonRole cliff = open && Solid(kind) ? Cliff(DungeonRole.OpenWall, y => plan[new Cell(c.X, y, c.Z)].Space == plan[c].Space && Solid(plan[new Cell(c.X, y, c.Z)][side]), y => Opening(plan[new Cell(c.X, y, c.Z)][side]), c.Y) : 0;
			bool faced = !open || cliff != 0;
			if (kind == EdgeKind.Wall && faced)
			{
				// On a raised floor one's head is where a crag leans out over the foot of a cliff.
				Put(c, kit, open ? cliff : Tall(DungeonRole.Wall, c), at, side, dressing != null && dressing.Uses(c, side) || open && s.Rise + s.Climb > 0);
			}
			else if (kind == EdgeKind.Window)
			{
				if (first)
				{
					// One piece for both rooms, a whole storey high: what a ceiling hides of it is not seen.
					Put(c, WindowKit(c, side), DungeonRole.Window, at, side);
				}
			}
			else if (Opening(kind))
			{
				DungeonDoor door = kind == EdgeKind.Arch ? null : plan.DoorAt(c, side);
				bool broken = !open && Breached(c, side);
				if (faced)
				{
					DungeonRole face = kind == EdgeKind.Arch ? DungeonRole.Arch : kind == EdgeKind.Secret ? DungeonRole.Secret : DungeonRole.Door;
					Put(c, kit, open ? Way(kit, kind, cliff == DungeonRole.OpenBank) : Tall(broken ? DungeonRole.Breach : face, c), at, side);
				}
				if (kind == EdgeKind.Locked && door != null)
				{
					int signs = set.Variants(kit, DungeonRole.LockSign);
					Add(kit, DungeonRole.LockSign, signs > 0 ? Mathf.Max(0, door.Lock) % signs : -1, at, side, s.Space);
				}
				if (first)
				{
					if (!broken && !Breached(n, Sides.Back(side)))
					{
						Put(c, kit, kind == EdgeKind.Arch ? DungeonRole.ArchReveal : DungeonRole.DoorReveal, at, side);
					}
					if (door != null)
					{
						Leaf(door);
					}
				}
			}
			else if (kind == EdgeKind.Rail && first && s.Use != CellUse.Stair && t.Use != CellUse.Stair && !shapes.Gate(c, side))
			{
				// On the floor's side of the drop.
				Rail(c, n, side);
			}
			else if (kind == EdgeKind.Low && first)
			{
				bool here = shapes.Lowest(c, side) >= shapes.Lowest(n, Sides.Back(side));
				Cell stand = here ? c : n;
				int facing = here ? side : Sides.Back(side), of = plan.KitAt(stand);
				Put(stand, of, Has(of, DungeonRole.LowWall) ? DungeonRole.LowWall : DungeonRole.Railing, shapes.Ground(stand) + Sides.Out(facing) * Half, facing);
			}
			else if (kind == EdgeKind.Open && first && !alone && !open && s.Space == t.Space && plan.KitAt(n) == kit && plan.FormAt(n) == SpaceForm.Built && plan.FormAt(c) == SpaceForm.Built && !DungeonMesher.OpenAbove(plan, c) && !DungeonMesher.OpenAbove(plan, n))
			{
				Put(c, kit, DungeonRole.Beam, at, side);
				for (int end = 0; end < 2; end++)
				{
					// Out of the post at the right end back along the beam, and out of the left one.
					Vector3 post = at + Sides.Right(side) * (end == 0 ? Half : -Half);
					if (PostAt(post, c.Y))
					{
						Put(c, kit, DungeonRole.BeamBracket, post, end == 0 ? side + 3 : side + 1);
					}
				}
			}
			if (s.Use == CellUse.Air || s.Use == CellUse.StairAir)
			{
				Drop(c, s, n, t, side, at);
			}
		}

		/// <summary>
		/// Whether a built room's or hall's doorway to the ways along a great area's rock is a hole broken through the wall: more often
		/// the more of a ruin the dungeon is. The way through it is the doorway's own.
		/// </summary>
		private bool Breached(Cell c, int side)
		{
			Cell n = c.Step(side);
			if (plan[c][side] != EdgeKind.Arch || plan[c].Use == CellUse.Empty || plan[n].Use == CellUse.Empty || !Breaks(c) || !shapes.Sculpted(n) && !Breaks(n) || !Great(c) && !Great(n))
			{
				return false;
			}
			// Both faces of a wall ask, and are told the same.
			Cell first = side < 2 ? c : n;
			return Draw(first.X, first.Y, first.Z, side & 1, 733) % 100 < (ulong)(40f + 60f * ruin);
		}

		private bool Great(Cell c) => AreaDesign.OfPreset(plan.Spaces[plan[c].Space].Preset) != null;

		/// <summary>Whether a cell's wall is of a kind that can be broken through.</summary>
		private bool Breaks(Cell c) => plan.FormAt(c) == SpaceForm.Built && !shapes.Sculpted(c) && Has(plan.KitAt(c), Tall(DungeonRole.Breach, c));

		/// <summary>A way through a cliff, or through a bank where the kit has one that low.</summary>
		private DungeonRole Way(int kit, EdgeKind kind, bool bank)
		{
			DungeonRole low = kind == EdgeKind.Arch ? DungeonRole.OpenBankArch : DungeonRole.OpenBankDoor;
			return bank && set.Variants(kit, low) > 0 ? low : kind == EdgeKind.Arch ? DungeonRole.OpenArch : DungeonRole.OpenDoor;
		}

		/// <summary>
		/// Which piece of a cliff starts at a storey, if one does: a tall one wherever two storeys are left, or a bank.
		/// <paramref name="stands"/> tells whether the cliff is there at a storey.
		/// </summary>
		/// <param name="opens">Whether there is a way through it at a storey: its piece has to start there, and what is under it ends.</param>
		private static DungeonRole Cliff(DungeonRole tall, Func<int, bool> stands, Func<int, bool> opens, int y)
		{
			int under = 0;
			while (!opens(y - under) && stands(y - under - 1))
			{
				under++;
			}
			return (under & 1) == 1 ? 0 : stands(y + 1) && !opens(y + 1) ? tall : tall == DungeonRole.OpenPost ? DungeonRole.OpenBankPost : DungeonRole.OpenBank;
		}

		private void Edges()
		{
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				for (int side = 0; side < 4 && s.Use != CellUse.Empty; side++)
				{
					Edge(c, s, side);
				}
			}
		}

		/// <summary>The storey's thickness where a tall space opens into a floor beside it, or under a wall that starts a storey up.</summary>
		private void Drop(Cell c, in CellState s, Cell n, in CellState t, int side, Vector3 at)
		{
			if (Solid(s[side]))
			{
				Cell below = c.Up(-1);
				CellState under = plan[below];
				// A window's own wall is thinner than the one over it.
				if (under.Use != CellUse.Empty && (!Solid(under[side]) || under[side] == EdgeKind.Window))
				{
					Put(c, plan.KitAt(c), DungeonRole.WallHem, at, side);
				}
			}
			else if ((DungeonPlan.IsFloor(t.Use) || t.Use == CellUse.Hole || t.Use == CellUse.Stair) && !plan.IsStairWay(c, n) && !DungeonShapes.Tops(plan[c.Up(-1)], side))
			{
				int back = Sides.Back(side);
				Put(n, plan.KitAt(n), DungeonRole.SlabEdge, at, back);
			}
		}

		/// <summary>The door hung in an opening, about its hinge. It opens away from the side it was made from.</summary>
		private void Leaf(DungeonDoor door)
		{
			const float gap = 0.03f;
			float half = DungeonMesher.DoorHalfWidth - gap;
			Vector3 right = Sides.Right(door.Side);
			build.Leaves.Add(new DungeonLeaf
			{
				Door = door,
				Kit = plan.KitAt(door.From),
				Hinge = Middle(door.From, door.Side) - right * half,
				Across = right,
				Outward = Sides.Out(door.Side),
				Width = half * 2f,
				Height = DungeonMesher.DoorSpring + DungeonMesher.DoorRise,
				Thickness = door.Kind == EdgeKind.Secret ? 0.5f : 0.16f,
			});
		}

		/// <summary>The broken end of one kit's stonework inside a corridor: the built kit's, which is the one that broke off.</summary>
		private void Seams()
		{
			foreach (DungeonSeam seam in plan.Seams)
			{
				Cell other = seam.Cell.Step(seam.Side);
				if (plan[seam.Cell].Use == CellUse.Empty || plan[other].Use == CellUse.Empty)
				{
					continue;
				}
				int here = plan.KitAt(seam.Cell), there = plan.KitAt(other);
				bool from = set.Variants(there, DungeonRole.Seam) == 0 || set.Form(here) == SpaceForm.Built || set.Form(there) != SpaceForm.Built;
				Cell c = from ? seam.Cell : other;
				int side = from ? seam.Side : Sides.Back(seam.Side);
				Put(c, from ? here : there, DungeonRole.Seam, Middle(c, side), side);
			}
		}

		// ── Broken outer walls ────────────────────────────────────────

		/// <summary>
		/// A run of outer wall fallen away: stones left standing at its foot, hanging from its ceiling and at its two ends, and
		/// nothing between. An unseen barrier keeps players in.
		/// </summary>
		private void Vistas()
		{
			foreach (DungeonVista vista in plan.Vistas)
			{
				// A tall room is open to its full height: the stones hang from its own ceiling, not from every storey. Where a gallery
				// crosses it, the run is lower there than beside it.
				int last = vista.Cells.Count - 1;
				var high = new int[last + 1];
				for (int k = 0; k <= last; k++)
				{
					high[k] = 1;
					while (plan[vista.Cells[k].Up(high[k])].Space == vista.Space && plan[vista.Cells[k].Up(high[k])][vista.Side] == EdgeKind.Vista)
					{
						high[k]++;
					}
				}
				Vector3 outward = Sides.Out(vista.Side), right = Sides.Right(vista.Side);
				// The wall of its own room that goes on over it, where the opening is not as high as the room.
				bool Walled(int k) => plan[vista.Cells[k].Up(high[k])].Space == vista.Space && plan[vista.Cells[k].Up(high[k])].Use != CellUse.Empty;
				for (int k = 0; k <= last; k++)
				{
					Cell c = vista.Cells[k];
					int kit = plan.KitAt(c);
					bool open = Under(c);
					Vector3 at = Middle(c, vista.Side);
					Put(c, kit, DungeonRole.VistaFoot, at, vista.Side);
					for (int y = 0; y < high[k] && !open; y++)
					{
						Cell up = c.Up(y);
						Vector3 over = at + Vector3.up * (y * Storey);
						bool top = y == high[k] - 1, walled = top && Walled(k), whole = top && !walled;
						if (top)
						{
							// From the ceiling, or a slab higher, from the foot of the wall that goes on over it.
							Put(up, kit, DungeonRole.VistaCrown, walled ? over + Vector3.up * DungeonMesher.Slab : over, vista.Side);
						}
						if (k == 0 || high[k - 1] <= y)
						{
							Put(up, kit, whole ? DungeonRole.VistaEndLeft : DungeonRole.VistaEndLeftMid, over, vista.Side);
						}
						if (k == last || high[k + 1] <= y)
						{
							Put(up, kit, whole ? DungeonRole.VistaEndRight : DungeonRole.VistaEndRightMid, over, vista.Side);
						}
					}
					ulong fallen = Draw(c.X, c.Y, c.Z, vista.Side, 501);
					Vector3 heap = at - outward * (DungeonMesher.HalfWall + 0.65f) + right * (((int)(fallen >> 8 & 31) - 15.5f) * 0.1f);
					Put(c, kit, DungeonRole.Rubble, heap, (int)(fallen & 3));
					float height = high[k] * Storey;
					build.Barriers.Add(new DungeonBarrier
					{
						Centre = at + Vector3.up * (height * 0.5f),
						Size = new Vector3(Mathf.Abs(right.x) * Size + Mathf.Abs(outward.x) * DungeonMesher.HalfWall * 2f, height, Mathf.Abs(right.z) * Size + Mathf.Abs(outward.z) * DungeonMesher.HalfWall * 2f),
					});
				}
			}
		}

		// ── The way in ────────────────────────────────────────────────

		/// <summary>
		/// The first stretch of the way in behind the start room's own arch (<see cref="DungeonGate"/>): a cell's length of
		/// passage made as the room is, and at its far end the same arch once more, with the day behind it. The cell is none of
		/// the plan's. An unseen barrier at its end keeps players in.
		/// </summary>
		private void WayIn()
		{
			DungeonGate? gate = DungeonGate.Of(plan);
			if (gate == null)
			{
				return;
			}
			int side = gate.Value.Side, kit = plan.KitAt(gate.Value.Cell), space = plan.StartSpace;
			bool open = Under(gate.Value.Cell);
			Cell c = gate.Value.Cell.Step(side);
			Vector3 at = DungeonPlan.World(c), end = Middle(c, side), outward = Sides.Out(side), right = Sides.Right(side);
			void Lay(DungeonRole role, Vector3 where, int turn) => Add(kit, role, Pick(kit, role, Draw(c.X, c.Y, c.Z, turn, (int)role)), where, turn, space);
			Lay(DungeonRole.Floor, at, 0);
			Lay(open ? DungeonRole.OpenWall : DungeonRole.Wall, Middle(c, side + 1 & 3), side + 1 & 3);
			Lay(open ? DungeonRole.OpenWall : DungeonRole.Wall, Middle(c, side + 3 & 3), side + 3 & 3);
			if (!open)
			{
				Lay(DungeonRole.Ceiling, at, 0);
				Lay(DungeonRole.Arch, end, side);
				Lay(DungeonRole.ArchReveal, end, side);
				for (int turn = 0; turn < 4 && plan.FormAt(gate.Value.Cell) == SpaceForm.Built; turn++)
				{
					Lay(DungeonRole.Post, Middle(c, turn) + Sides.Right(turn) * Half, turn);
				}
			}
			float high = open ? 2f * Storey : Storey;
			build.Barriers.Add(new DungeonBarrier
			{
				Centre = end + Vector3.up * (high * 0.5f),
				Size = new Vector3(Mathf.Abs(right.x) * Size + Mathf.Abs(outward.x) * DungeonMesher.HalfWall * 2f, high, Mathf.Abs(right.z) * Size + Mathf.Abs(outward.z) * DungeonMesher.HalfWall * 2f),
			});
		}

		// ── Posts and pillars ─────────────────────────────────────────

		private bool PostAt(Vector3 at, int y) => shapes.PostAt(Mathf.RoundToInt(at.x / Size), y, Mathf.RoundToInt(at.z / Size));

		/// <summary>Whether a cell sees a post in its corner at the right end of a side.</summary>
		private bool Shows(Cell c, Vector3 corner, int side)
		{
			CellState s = plan[c];
			if (s.Use == CellUse.Empty || !PostAt(corner, c.Y) || shapes.CarriesPost(c, side))
			{
				return false;
			}
			if (plan.FormAt(c) == SpaceForm.Built)
			{
				return true;
			}
			// Rock runs on over its cell's edges, so a corner only shows where neither side of the cell there is rock.
			// Under the sky the ground behind two that meet has a corner of its own as well.
			bool one = Rock(s[side]), other = Rock(s[side + 1 & 3]);
			return one == other && (!one || Under(c));
		}

		/// <summary>A quarter of each post for every cell round it: each cell sees its own kit's.</summary>
		private void Posts()
		{
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Use == CellUse.Empty)
				{
					continue;
				}
				bool open = Under(c);
				for (int side = 0; side < 4; side++)
				{
					Vector3 corner = Middle(c, side) + Sides.Right(side) * Half;
					int turn = side;
					if (!Shows(c, corner, turn))
					{
						continue;
					}
					// Only the storeys it shows in: under a ledge the same corner may be the middle of a straight wall.
					DungeonRole role = open ? Cliff(DungeonRole.OpenPost, y => plan[new Cell(c.X, y, c.Z)].Space == plan[c].Space && Shows(new Cell(c.X, y, c.Z), corner, turn), y => false, c.Y) : Tall(DungeonRole.Post, c);
					if (role != 0)
					{
						Put(c, plan.KitAt(c), role, corner, side);
					}
				}
			}
		}

		/// <summary>Pillars in the wide rooms, a cell in from the walls.</summary>
		private void Pillars()
		{
			// A boss that would not pass between them has its room without.
			float boss = plan.Settings != null && plan.Settings.BossFits > 0f ? DungeonScale.WidthOf(plan.Settings.BossFits) / DungeonScale.Of(plan.Settings) : 0f;
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (!space.IsRoom || space.Form == SpaceForm.Open || space.Preset != null && plan.Piers.Exists(pier => pier.Space == space.Id) || space.SizeX < 3 || space.SizeZ < 3 || space.Role == RoomRole.Boss && boss > DungeonDressing.Turning)
				{
					continue;
				}
				for (int j = 1; j < space.SizeZ; j++)
				{
					for (int i = 1; i < space.SizeX; i++)
					{
						bool edgeX = i == 1 || i == space.SizeX - 1, edgeZ = j == 1 || j == space.SizeZ - 1;
						// A colonnade down the long sides, corners only in a square room.
						bool wanted = space.SizeX > space.SizeZ ? edgeZ : space.SizeZ > space.SizeX ? edgeX : edgeX && edgeZ;
						if (wanted && AllFloor(space, space.MinX + i, space.Level, space.MinZ + j))
						{
							Pillar(space, space.MinX + i, space.MinZ + j);
						}
					}
				}
			}
		}

		private bool AllFloor(DungeonSpace space, int x, int y, int z)
		{
			for (int k = 0; k < 4; k++)
			{
				var c = new Cell(x - (k & 1), y, z - (k >> 1));
				CellState s = plan[c];
				if (s.Use != CellUse.Floor || s.Cut != CellCut.None || s.Space != space.Id || s.Rise != plan[new Cell(x, y, z)].Rise || shapes.LandmarkAt(c, out _) || Storeys(c) != Storeys(new Cell(x, y, z)))
				{
					return false;
				}
			}
			return !shapes.PostAt(x, y, z);
		}

		/// <summary>How many storeys there are from a floor to the ceiling over it: a cave's nooks can be lower than the cave.</summary>
		private int Storeys(Cell c)
		{
			int storeys = 1;
			while (DungeonMesher.OpenAbove(plan, c.Up(storeys - 1)))
			{
				storeys++;
			}
			return storeys;
		}

		private void Pillar(DungeonSpace space, int x, int z)
		{
			var c = new Cell(x, space.Level, z);
			Vector3 at = DungeonShapes.Foot(c);
			int kit = plan.KitAt(c), side = (int)(Draw(x, c.Y, z, 0, 502) & 3);
			build.Pillars.Add(at);
			if (plan[c].Rise == 0 && Unit(Draw(x, c.Y, z, 0, 503)) < ruin * 0.3f && set.Variants(kit, DungeonRole.PillarBroken) > 0)
			{
				Put(c, kit, DungeonRole.PillarBroken, at, side);
				return;
			}
			Shaft(c, kit, DungeonRole.Pillar, Storeys(c), side, space.Id);
		}

		/// <summary>A pillar or a pier from floor to ceiling: the same variant all the way, where every height has as many.</summary>
		private void Shaft(Cell corner, int kit, DungeonRole whole, int storeys, int side, int space)
		{
			int variant = Pick(kit, whole, Draw(corner.X, corner.Y, corner.Z, 0, 504));
			for (int y = 0; y < storeys; y++)
			{
				DungeonRole role = Tall(whole, y == 0, y == storeys - 1);
				Add(kit, role, variant < set.Variants(kit, role) ? variant : set.Variants(kit, role) - 1, DungeonShapes.Foot(corner) + Vector3.up * (y * Storey), side, space);
			}
		}

		/// <summary>The piers of the rooms' presets. A kit without any has pillars there, and broken ones for the short.</summary>
		private void Piers()
		{
			foreach (DungeonPier pier in plan.Piers)
			{
				Cell c = pier.Corner;
				int kit = plan.KitAt(c), side = (int)(Draw(c.X, c.Y, c.Z, 0, 502) & 3);
				if (!pier.Low)
				{
					Shaft(c, kit, Has(kit, DungeonRole.Pier) ? DungeonRole.Pier : DungeonRole.Pillar, shapes.Storeys(pier), side, pier.Space);
					continue;
				}
				// On the lowest floor that meets there.
				int rise = 4;
				for (int k = 0; k < 4; k++)
				{
					CellState s = plan[DungeonShapes.Round(c, k)];
					rise = DungeonPlan.IsFloor(s.Use) ? Mathf.Min(rise, s.Rise) : rise;
				}
				Put(c, kit, Has(kit, DungeonRole.PierShort) ? DungeonRole.PierShort : DungeonRole.PillarBroken, DungeonShapes.Foot(c) + Vector3.up * ((rise & 3) * DungeonPlan.Quarter), side);
			}
		}

		/// <summary>
		/// A post at every end and corner of the low walls that nothing else closes. One stands only where the floor is as high
		/// all round it: beside a step it would hang over the lower side.
		/// </summary>
		private void LowWallPosts()
		{
			foreach (Cell c in plan.AllCells())
			{
				if (!LowWallEnds(plan, c) || PostAt(DungeonShapes.Foot(c), c.Y) || plan.Piers.Exists(p => p.Corner == c))
				{
					continue;
				}
				Cell stand = c;
				bool even = true, any = false;
				for (int k = 0; k < 4 && even; k++)
				{
					Cell round = DungeonShapes.Round(c, k);
					if (!plan.Inside(round) || !DungeonPlan.IsFloor(plan[round].Use) || plan[round].Use == CellUse.Step)
					{
						even = false;
					}
					else if (!any)
					{
						any = true;
						stand = round;
					}
					else
					{
						even = plan[round].Rise == plan[stand].Rise;
					}
				}
				int kit = any ? plan.KitAt(stand) : 0;
				if (even && Has(kit, DungeonRole.LowWallPost))
				{
					Put(stand, kit, DungeonRole.LowWallPost, DungeonShapes.Foot(c) + Vector3.up * (plan[stand].Rise * DungeonPlan.Quarter), 0);
				}
			}
		}

		/// <summary>Whether low walls end, turn or meet on the low corner of a cell; one that runs straight on does not.</summary>
		public static bool LowWallEnds(DungeonPlan plan, Cell c)
		{
			// The sides that run north, east, south and west from the corner.
			bool Low(Cell cell, int side) => plan.Inside(cell) && plan[cell][side] == EdgeKind.Low;
			Cell west = c.Step(3), south = c.Step(2);
			bool n = Low(c, 3) || Low(west, 1), e = Low(c, 2) || Low(south, 0), s = Low(south, 3) || Low(south.Step(3), 1), w = Low(west, 2) || Low(south.Step(3), 0);
			int count = (n ? 1 : 0) + (e ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0);
			return count > 0 && !(count == 2 && (n && s || e && w));
		}

		// ── Slanting and round walls ──────────────────────────────────

		/// <summary>The walls that cut a room's corners off, a storey at a time.</summary>
		private void Corners()
		{
			foreach (Cell c in plan.AllCells())
			{
				CellCut cut = plan[c].Cut;
				if (cut != CellCut.None && cut != CellCut.Arc && shapes.IsCut(c))
				{
					Put(c, plan.KitAt(c), Tall(DungeonRole.CutWall, c), DungeonPlan.World(c), DungeonShapes.Turn(cut));
				}
			}
			for (int i = 0; i < plan.Arcs.Count; i++)
			{
				DungeonArc arc = plan.Arcs[i];
				if (!shapes.IsRound(i) || shapes.Sculpted(arc.Inner))
				{
					continue;
				}
				int turn = DungeonShapes.Turn(arc.Corner), kit = plan.KitAt(arc.Inner);
				DungeonRole whole = arc.Radius == 2 ? DungeonRole.RoundWall2 : DungeonRole.RoundWall3;
				Vector3 middle = DungeonPlan.World(arc.Inner) - (Sides.Out(turn) + Sides.Right(turn)) * Half;
				ulong pick = Draw(arc.Inner.X, arc.Inner.Y, arc.Inner.Z, turn, (int)whole);
				for (int y = 0; y < arc.Storeys; y++)
				{
					// A foot where any of it stands on a floor, a crown where all of it is under a ceiling.
					bool foot = false, crown = true, any = false;
					for (int k = 0; k < arc.Radius * arc.Radius; k++)
					{
						Cell c = arc.At(k % arc.Radius, k / arc.Radius).Up(y);
						CellState s = plan[c];
						if (s.Use == CellUse.Empty || s.Space != plan[arc.Inner].Space)
						{
							continue;
						}
						any = true;
						foot |= Foot(s) && s.Use != CellUse.Clipped;
						crown &= !DungeonMesher.OpenAbove(plan, c);
					}
					if (any)
					{
						DungeonRole role = Tall(whole, foot, crown);
						Add(kit, role, Pick(kit, role, pick), middle + Vector3.up * (y * Storey), turn, plan[arc.Inner].Space);
					}
				}
			}
		}

		// ── Stairs ────────────────────────────────────────────────────

		/// <summary>A flight people can still climb when the dungeon is built for giants.</summary>
		private DungeonRole Stairs(int kit)
		{
			float scale = DungeonScale.Of(plan.Settings);
			DungeonRole role = scale <= 1.401f ? DungeonRole.Stair : scale <= 1.801f ? DungeonRole.StairPeople18 : scale <= 2.401f ? DungeonRole.StairPeople24 : DungeonRole.StairPeople30;
			return set.Variants(kit, role) > 0 ? role : DungeonRole.Stair;
		}

		private void Flights()
		{
			foreach (DungeonStair flight in plan.Stairs)
			{
				Cell low = flight.Run(0), high = flight.Run(1);
				int side = flight.Side, left = side + 3 & 3, right = side + 1 & 3, kit = plan.KitAt(low);
				Vector3 at = Middle(flight.Foot, side);
				Put(low, kit, Stairs(kit), at, side);
				if (plan[low][left] != EdgeKind.Wall || plan[high][left] != EdgeKind.Wall)
				{
					Put(low, kit, DungeonRole.StairFlankLeft, at, side);
				}
				if (plan[low][right] != EdgeKind.Wall || plan[high][right] != EdgeKind.Wall)
				{
					Put(low, kit, DungeonRole.StairFlankRight, at, side);
				}
				if (plan[high][side] != EdgeKind.Wall)
				{
					Put(low, kit, DungeonRole.StairBack, at, side);
				}
				for (int i = 0; i < 2; i++)
				{
					Cell run = flight.Run(i);
					Vector3 middle = DungeonPlan.World(run) + Vector3.up * (i * Storey * 0.5f);
					if (plan[run][left] == EdgeKind.Rail)
					{
						Put(run, kit, DungeonRole.StairRailLeft, middle, side);
					}
					if (plan[run][right] == EdgeKind.Rail)
					{
						Put(run, kit, DungeonRole.StairRailRight, middle, side);
					}
				}
			}
		}

		// ── Fires ─────────────────────────────────────────────────────

		/// <summary>
		/// Light leads: every opening on the way to the boss has a torch on each side of it, seen as one comes to it, and the
		/// others none; a landmark has two fires before it; the boss's room has the most of all. The walls between have some
		/// everywhere, fewer off that way.
		/// </summary>
		private void Flames()
		{
			var lead = new DungeonLead(plan);
			foreach ((Cell c, int side) in lead.Openings)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Torch(c, side, Sides.Right(side) * (k * TorchAside), 1);
				}
			}
			var fires = new List<Vector3>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				bool boss = space.Role == RoomRole.Boss;
				int every = (space.IsRoom ? 2 : 3) + (lead.Leads(space.Id) || lead.Openings.Count == 0 ? 0 : 1);
				int count = 0, tall = space.IsRoom ? space.Height : 1;
				foreach (Cell c in plan.AllCells())
				{
					CellState s = plan[c];
					if (s.Space != space.Id || s.Use != CellUse.Floor)
					{
						continue;
					}
					for (int k = 0; k < 4; k++)
					{
						// Alternate sides, so a corridor is not lit down one wall.
						int side = k + c.X + c.Z & 3;
						if (!shapes.Walled(c, side, TorchHeight + 0.6f))
						{
							continue;
						}
						if (count++ % every == 0)
						{
							Torch(c, side, Vector3.zero, tall);
						}
						break;
					}
				}
				if (!space.IsRoom)
				{
					continue;
				}
				fires.Clear();
				foreach (DungeonLandmark landmark in plan.Landmarks)
				{
					if (landmark.Space == space.Id)
					{
						Before(landmark, tall, fires);
					}
				}
				if (boss || space.Role == RoomRole.Hub || space.Role == RoomRole.Start || space.Role == RoomRole.MiniBoss)
				{
					Bowls(space, tall, boss ? 6 : 4, fires);
				}
			}
		}

		/// <summary>The light of what is no fire: what lies at the bottom of a great area, and what is under its roof.</summary>
		private void Glows()
		{
			foreach (AreaSurface surface in AreaSurface.Furnished(plan))
			{
				surface.Glows(build.Flames);
			}
		}

		/// <summary>How high a torch hangs, and how far beside the middle of an opening.</summary>
		private const float TorchHeight = 2.15f, TorchAside = 1.8f;

		private void Torch(Cell c, int side, Vector3 aside, int tall)
		{
			Vector3 outward = Sides.Out(side);
			float depth = DungeonMesher.MountDepth(DungeonDressing.Walls(plan, set, c));
			if (shapes.Rock(c) is SculptGround rock)
			{
				depth = Mathf.Min(1.2f, rock.Face(c, side, Vector3.Dot(aside, Sides.Right(side)), 0.1f, TorchHeight - 0.5f, TorchHeight - 0.35f));
			}
			if (plan[c].Made && AreaDesign.Of(plan, plan.Spaces[plan[c].Space]) is AreaDesign design && design.Monument != MonumentKind.None)
			{
				// Before the blocks its walls are faced with (AreaPieces.Ashlar); the lowest of a terrace lean out.
				depth = Mathf.Max(depth, design.Monument == MonumentKind.Pyramid && tall > 2 ? 0.62f : 0.42f);
			}
			build.Flames.Add(new DungeonFlame
			{
				Space = plan[c].Space, Facing = -outward, Colour = Firelight * set.Fire(plan.KitAt(c)), Reach = DungeonFlame.TorchReach + Mathf.Min(3, tall - 1) * 1.8f,
				Position = shapes.Ground(c) + outward * Half + aside - outward * (depth + 0.34f) + Vector3.up * TorchHeight,
			});
		}

		/// <summary>Whether a fire bowl can stand in a corner of a cell (bit 0 east, bit 1 north), off the ways through it.</summary>
		private bool Holds(Cell c, int corner)
		{
			return plan[c].Use == CellUse.Floor && !plan[c].Wet && !shapes.Kept(c) && !shapes.PierBy(c, (corner & 1) != 0, corner >> 1 != 0, out _)
				&& !shapes.Askew(c, Corner(c, corner), 0.6f, 0.6f) && !Swept(Corner(c, corner))
				&& !(shapes.Rock(c)?.Buried(c, Corner(c, corner), 0.4f, 0.4f) > 0.25f);
		}

		private Vector3 Corner(Cell c, int corner) => shapes.Ground(c) + new Vector3((corner & 1) == 0 ? -1.3f : 1.3f, 0f, corner >> 1 == 0 ? -1.3f : 1.3f);

		private List<Vector3> swept;

		/// <summary>Whether a boss larger than the doors comes by a place as it moves about its room: a fire there would be a fence to it.</summary>
		private bool Swept(Vector3 at)
		{
			float half = plan.Settings != null && plan.Settings.BossFits > 0f ? DungeonScale.WidthOf(plan.Settings.BossFits) / DungeonScale.Of(plan.Settings) * 0.5f : 0f;
			if (half <= 0f || plan.BossSpace < 0)
			{
				return false;
			}
			if (swept == null)
			{
				// Where it stands, and half way from each such place to the next.
				swept = new List<Vector3>();
				foreach (Cell c in plan.Spaces[plan.BossSpace].Floors)
				{
					if (!DungeonProof.Trodden(plan, c))
					{
						continue;
					}
					swept.Add(shapes.Ground(c));
					for (int side = 0; side < 2; side++)
					{
						if (plan[c][side] == EdgeKind.Open && DungeonProof.Trodden(plan, c.Step(side)))
						{
							swept.Add(shapes.Ground(c) + Sides.Out(side) * Half);
						}
					}
				}
			}
			// Half a bowl, and a hand's breadth.
			float near = half + 0.6f;
			return swept.Exists(p => Mathf.Abs(p.y - at.y) < 1f && Mathf.Abs(p.x - at.x) < near && Mathf.Abs(p.z - at.z) < near);
		}

		private void Bowl(Cell c, int corner, float reach, List<Vector3> fires)
		{
			Vector3 at = shapes.Ground(c) + new Vector3((corner & 1) == 0 ? -1.3f : 1.3f, 1.15f, corner >> 1 == 0 ? -1.3f : 1.3f);
			at.y += shapes.Rock(c)?.Settle(c, at, DungeonDressing.BowlHalf, DungeonDressing.BowlHalf) ?? 0f;
			fires.Add(at);
			build.Flames.Add(new DungeonFlame { Space = plan[c].Space, Standing = true, Colour = Firelight * set.Fire(plan.KitAt(c)), Reach = reach, Position = at });
		}

		/// <summary>A fire at either hand of a landmark, on the floor before it; or its own, when it is one.</summary>
		private void Before(DungeonLandmark landmark, int tall, List<Vector3> fires)
		{
			if (DungeonLifts.Is(landmark) || DungeonAddOn.IsOwned(plan, landmark))
			{
				return;
			}
			float burns = DungeonDressing.Burns(landmark.Piece);
			if (burns > 0f)
			{
				Vector3 at = shapes.Ground(landmark.Cell) + Vector3.up * (burns * Mathf.Max(0.5f, landmark.Scale));
				fires.Add(at);
				build.Flames.Add(new DungeonFlame { Space = landmark.Space, Standing = true, Colour = Firelight * set.Fire(plan.KitAt(landmark.Cell)), Reach = 14.5f + Mathf.Min(3, tall - 1) * 3.5f, Position = at });
				return;
			}
			int side = landmark.Side & 3;
			Cell front = landmark.Cell.Step(side);
			if (plan[landmark.Cell][side] != EdgeKind.Open || plan[front].Space != landmark.Space || plan[front].Rise != plan[landmark.Cell].Rise)
			{
				return;
			}
			for (int k = 1; k <= 3; k += 2)
			{
				// The corners of the cell before it that are nearest to it.
				int along = side + k & 3;
				int corner = (Sides.X[along] - Sides.X[side] > 0 ? 1 : 0) | (Sides.Z[along] - Sides.Z[side] > 0 ? 2 : 0);
				if (Holds(front, corner))
				{
					Bowl(front, corner, 13f + Mathf.Min(3, tall - 1) * 2.5f, fires);
				}
			}
		}

		/// <summary>
		/// Fire bowls in a grand room: in the corners of a plain one, and in one of a preset wherever there is a place for them,
		/// each as far as can be from the others.
		/// </summary>
		private void Bowls(DungeonSpace space, int tall, int wanted, List<Vector3> fires)
		{
			float reach = 14.5f + Mathf.Min(3, tall - 1) * 3.5f;
			if (space.Preset == null)
			{
				for (int k = 0; k < 4; k++)
				{
					var c = new Cell(space.MinX + (k & 1) * (space.SizeX - 1), space.Level, space.MinZ + (k >> 1) * (space.SizeZ - 1));
					if (plan[c].Space == space.Id && Holds(c, k))
					{
						Bowl(c, k, reach, fires);
					}
				}
				return;
			}
			for (int n = 0; n < wanted; n++)
			{
				Cell best = default;
				int found = -1, farthest = 0;
				foreach (Cell c in space.Floors)
				{
					for (int k = 0; k < 4; k++)
					{
						if (!Holds(c, k))
						{
							continue;
						}
						// Tenths of a metre: whole numbers decide. The first goes as far from the room's middle as there is a place.
						int x = c.X * 50 + ((k & 1) == 0 ? 12 : 38), y = c.Y * 50, z = c.Z * 50 + (k >> 1 == 0 ? 12 : 38), near = int.MaxValue;
						foreach (Vector3 fire in fires)
						{
							near = Mathf.Min(near, Apart(x, y, z, Mathf.RoundToInt(fire.x * 10f), Mathf.RoundToInt(fire.y * 10f), Mathf.RoundToInt(fire.z * 10f)));
						}
						near = fires.Count > 0 ? near : Apart(x, y, z, space.MinX * 50 + space.SizeX * 25, space.Level * 50, space.MinZ * 50 + space.SizeZ * 25);
						if (near > farthest)
						{
							farthest = near;
							best = c;
							found = k;
						}
					}
				}
				// Closer together than two cells they would only be more of the same light.
				if (found < 0 || farthest < 80)
				{
					return;
				}
				Bowl(best, found, reach, fires);
			}
		}

		private static int Apart(int ax, int ay, int az, int bx, int by, int bz) => Mathf.Abs(ax - bx) + Mathf.Abs(ay - by) + Mathf.Abs(az - bz);

		// ── What stands in the rooms ──────────────────────────────────

		private void Traps()
		{
			foreach (DungeonTrap trap in plan.Traps)
			{
				Cell c = trap.Cell;
				int kit = plan.KitAt(c), space = plan[c].Space;
				Vector3 at = shapes.Ground(c);
				Put(c, kit, DungeonRole.TrapFrame, at, 0);
				Put(c, kit, DungeonTraps.Role(trap.Kind), at, (int)(Draw(c.X, c.Y, c.Z, 0, 505) & 3));
				if (trap.Kind == TrapKind.Fire)
				{
					build.Flames.Add(new DungeonFlame { Space = space, Position = at + Vector3.up * 0.45f, Colour = new Color(1f, 0.5f, 0.2f) * set.Fire(kit), Reach = 9f, Trap = true });
				}
				else if (trap.Kind == TrapKind.Darts && trap.Side >= 0 && plan[c][trap.Side] == EdgeKind.Wall)
				{
					Put(c, kit, DungeonRole.TrapDartMouths, Middle(c, trap.Side), trap.Side);
				}
			}
		}

		private void Furniture()
		{
			foreach (DungeonProp prop in build.Props)
			{
				int variant = set.FurnishingVariant(prop.Kit, prop.Piece, prop.Variant);
				if (variant < 0)
				{
					continue;
				}
				// A piece's front is its -Z.
				Vector3 back = -prop.Facing;
				int side = back.z > 0.5f ? 0 : back.x > 0.5f ? 1 : back.z < -0.5f ? 2 : 3;
				var piece = new ModularPiece((int)DungeonRole.Furnishing, variant, prop.Position, 90f * side, prop.Space, prop.Kit) { Scale = Vector3.one * prop.Scale };
				build.Pieces.Add(piece);
			}
		}

		/// <summary>The growths and litter of each kit, where nothing else stands and nobody walks. None of it stops a body.</summary>
		private void Growths()
		{
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Use != CellUse.Floor)
				{
					continue;
				}
				int kit = plan.KitAt(c);
				Vector3 at = shapes.Ground(c);
				if (!Under(c) && !DungeonMesher.OpenAbove(plan, c))
				{
					Grow(c, kit, DungeonRole.CeilingDressing, at, 0, 0);
				}
				bool pool = Pools(c);
				for (int side = 0; side < 4; side++)
				{
					if (shapes.Walled(c, side) && !dressing.Uses(c, side))
					{
						Grow(c, kit, DungeonRole.WallDressing, at + Sides.Out(side) * Half, side, side);
					}
					if (pool)
					{
						continue;
					}
					ulong place = Draw(c.X, c.Y, c.Z, side, 506);
					// One quarter of the cell each, off the ways through it.
					Vector3 spot = at + new Vector3((side & 1) == 0 ? -1.35f : 1.35f, 0f, side >> 1 == 0 ? -1.35f : 1.35f)
						+ new Vector3(((int)(place & 15) - 7.5f) * 0.02f, 0f, ((int)(place >> 4 & 15) - 7.5f) * 0.02f);
					if (dressing.Free(spot, 0.4f, 0.4f, c, true) && Grow(c, kit, DungeonRole.FloorDressing, spot, (int)(place >> 8 & 3), side + 4))
					{
						dressing.Take(spot, 0.4f, 0.4f);
					}
				}
			}
		}

		private bool Grow(Cell c, int kit, DungeonRole role, Vector3 at, int side, int salt)
		{
			int count = set.Variants(kit, role);
			float chance = Unit(Draw(c.X, c.Y, c.Z, salt, (int)role + 1000));
			for (int i = 0; i < count; i++)
			{
				chance -= set.Weight(kit, role, i);
				if (chance < 0f)
				{
					Add(kit, role, i, at, side, plan[c].Space);
					return true;
				}
			}
			return false;
		}
	}
}
