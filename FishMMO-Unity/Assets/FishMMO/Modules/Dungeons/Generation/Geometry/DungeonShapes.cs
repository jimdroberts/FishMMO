using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What the floors, corners and piers of a plan's rooms amount to, worked out once and then asked by everything that builds,
	/// furnishes, walks or lights it: which walls a slanting or round one stands in for, how high a floor lies along a side,
	/// where a pier goes up to, and which cells nothing may stand in.
	/// </summary>
	/// <remarks>Decisions are in whole cells and quarters of a storey, so they are the same everywhere. It must be made again when the plan changes.</remarks>
	public sealed class DungeonShapes
	{
		private readonly DungeonPlan plan;
		private readonly IDungeonPieceSet set;
		private readonly IDungeonSculptSet sculpts;
		private readonly SculptGround ground;
		/// <summary>The round corner each cell of one belongs to, in every storey it goes up through.</summary>
		private readonly Dictionary<Cell, int> arcs = new Dictionary<Cell, int>();
		private readonly Dictionary<Cell, DungeonLandmark> landmarks = new Dictionary<Cell, DungeonLandmark>();
		/// <summary>The corners of the grid a pier stands on, by the cell whose low corner that is; a tall one in every storey. True for tall ones.</summary>
		private readonly Dictionary<Cell, bool> piers = new Dictionary<Cell, bool>();
		private readonly HashSet<Cell> kept = new HashSet<Cell>();
		/// <summary>Whether each round corner is built round.</summary>
		private readonly bool[] round;

		public DungeonShapes(DungeonPlan plan) : this(plan, null)
		{
		}

		/// <param name="set">The kits it is built from: a corner they have no wall for is built square. Null: they have everything.</param>
		public DungeonShapes(DungeonPlan plan, IDungeonPieceSet set)
		{
			this.plan = plan;
			this.set = set;
			sculpts = set as IDungeonSculptSet;
			ground = set is IDungeonSculptLooks looks ? new SculptGround(plan, looks) : null;
			round = new bool[plan.Arcs.Count];
			for (int i = 0; i < plan.Arcs.Count; i++)
			{
				DungeonArc arc = plan.Arcs[i];
				round[i] = Has(arc.Inner, arc.Radius == 2 ? DungeonRole.RoundWall2 : DungeonRole.RoundWall3);
				for (int y = 0; y < arc.Storeys; y++)
				{
					for (int z = 0; z < arc.Radius; z++)
					{
						for (int x = 0; x < arc.Radius; x++)
						{
							arcs[arc.At(x, z).Up(y)] = i;
						}
					}
				}
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				landmarks[landmark.Cell] = landmark;
				kept.Add(landmark.Cell);
			}
			foreach (DungeonLift lift in DungeonLifts.Of(plan))
			{
				// Nothing where one steps off, and no railing before it.
				kept.Add(lift.Head);
				gates.Add((lift.Foot.Up(lift.Storeys), lift.Side));
				gates.Add((lift.Head, Sides.Back(lift.Side)));
			}
			foreach (DungeonPier pier in plan.Piers)
			{
				int storeys = Storeys(pier);
				for (int y = 0; y < storeys; y++)
				{
					piers[pier.Corner.Up(y)] = !pier.Low;
				}
			}
			foreach (DungeonTrap trap in plan.Traps)
			{
				kept.Add(trap.Cell);
			}
			DungeonSpace first = plan.Spaces.Find(space => space.Role == RoomRole.Start && space.IsRoom && space.Floors.Count > 0);
			if (first != null)
			{
				// Where a group arrives, side by side.
				kept.Add(new DungeonWalk(plan).StandIn(first));
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				kept.Add(hole.Landing);
			}
			foreach (DungeonStair stair in plan.Stairs)
			{
				kept.Add(stair.Foot);
				kept.Add(stair.Head);
			}
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (!DungeonPlan.IsFloor(s.Use))
				{
					continue;
				}
				if (s.Cut != CellCut.None)
				{
					kept.Add(c);
				}
				for (int side = 0; side < 4; side++)
				{
					if (s.Use == CellUse.Step && ((side ^ s.StepSide) & 1) == 0 && plan.Over(c, side, out Cell end))
					{
						kept.Add(end);
					}
					if (s[side] == EdgeKind.Ledge && Lands(c, side, out Cell landing))
					{
						kept.Add(landing);
					}
				}
			}
		}

		/// <summary>Whether a cell is part of a sculpted skin, which stands in for most of its pieces.</summary>
		public bool Sculpted(Cell c) => sculpts != null && plan[c].Use != CellUse.Empty && DungeonSculpt.Covers(plan, c, sculpts.Sculpted(plan.KitAt(c)));

		/// <summary>The rock and ground of a sculpted cell, for what is put into it; null for a cell built from pieces.</summary>
		public SculptGround Rock(Cell c) => ground != null && ground.Covers(c) ? ground : null;

		/// <summary>
		/// Whether a cell's kit has a wall for a corner. A skin takes any shape; the edges of open ground that is built from pieces
		/// are two storeys high and have none.
		/// </summary>
		private bool Has(Cell c, DungeonRole role) => Sculpted(c) || plan.FormAt(c) != SpaceForm.Open && (set == null || set.Variants(plan.KitAt(c), role) > 0);

		/// <summary>Whether nothing may stand in a cell at all: one lands or climbs there, a trap or a landmark has it, or a wall cuts through it.</summary>
		public bool Kept(Cell c) => kept.Contains(c);

		private readonly HashSet<(Cell, int)> gates = new HashSet<(Cell, int)>();

		/// <summary>Whether a railing is left out on a side, where a lift comes up to it.</summary>
		public bool Gate(Cell c, int side) => gates.Contains((c, side));

		/// <summary>
		/// Whether a box on a cell's floor stands in the way to a neighbour with a cut corner: one stands out of the middle there,
		/// so that way runs askew through this cell as well.
		/// </summary>
		public bool Askew(Cell c, Vector3 at, float hx, float hz)
		{
			const float wide = 0.6f;
			for (int side = 0; side < 4; side++)
			{
				Cell n = c.Step(side);
				if (plan[n].Cut == CellCut.None || plan[c][side] != EdgeKind.Open || plan[n].Space != plan[c].Space)
				{
					continue;
				}
				Vector3 here = plan.Stand(c), way = plan.Stand(n) - here;
				for (int i = 0; i <= 20; i++)
				{
					float x = Math.Abs(here.x + way.x * i / 20f - at.x) - hx, z = Math.Abs(here.z + way.z * i / 20f - at.z) - hz;
					if (x < wide && z < wide)
					{
						return true;
					}
				}
			}
			return false;
		}

		public bool LandmarkAt(Cell c, out DungeonLandmark landmark) => landmarks.TryGetValue(c, out landmark);

		// ── Heights ───────────────────────────────────────────────────

		/// <summary>Metres: the middle of a cell's own floor, however far it is raised; a short flight's at its foot.</summary>
		public Vector3 Ground(Cell c) => Ground(plan, c);

		/// <inheritdoc cref="Ground(Cell)"/>
		public static Vector3 Ground(DungeonPlan plan, Cell c)
		{
			Vector3 at = DungeonPlan.World(c);
			at.y += plan[c].Rise * DungeonPlan.Quarter;
			return at;
		}

		/// <summary>
		/// How high what one stands on is along a side of a cell, in quarters over the cell's own storey: the lowest point of it
		/// there. A cell with no floor of its own counts as the storey's.
		/// </summary>
		public int Lowest(Cell c, int side)
		{
			CellState s = plan[c];
			if (s.Use == CellUse.Stair && s.Stair >= 0)
			{
				DungeonStair flight = plan.Stairs[s.Stair];
				int low = flight.Run(1) == c ? 2 : 0;
				return side == flight.Side ? low + 2 : low;
			}
			return !DungeonPlan.IsFloor(s.Use) ? 0 : s.Rise + (s.Use == CellUse.Step && side == s.StepSide ? s.Climb : 0);
		}

		/// <summary>Whether a short flight's flank shows along a side: what is beside it lies lower than its upper end, and is not more of the same flight.</summary>
		public bool FlankShows(Cell step, int side)
		{
			CellState s = plan[step], t = plan[step.Step(side)];
			return !DungeonPlan.SameFlight(s, t) && (t.Use != CellUse.Floor || t.Rise < s.Rise + s.Climb);
		}

		/// <summary>Whether a cell is the top of a short flight that ends on the floor of the storey over it, on that side.</summary>
		public static bool Tops(in CellState s, int side) => s.Use == CellUse.Step && s.StepSide == side && s.Rise + s.Climb == 4;

		/// <summary>Where one lands who steps off a ledge; false from below it.</summary>
		public bool Lands(Cell c, int side, out Cell landing)
		{
			int from = plan.Brink(c, side);
			landing = c.Step(side);
			return from >= 0 && plan.Under(landing, out landing) && landing.Y * 4 + plan[landing].Rise < from;
		}

		// ── Corners ───────────────────────────────────────────────────

		/// <summary>Whether a slanting or round wall is built through a cell, or before it.</summary>
		public bool IsCut(Cell c)
		{
			CellCut cut = plan[c].Cut;
			return cut != CellCut.None && (cut == CellCut.Arc ? arcs.TryGetValue(c, out int arc) && round[arc] : Has(c, DungeonRole.CutWall));
		}

		/// <summary>The round corner a cell belongs to, when it is built.</summary>
		public bool ArcAt(Cell c, out DungeonArc arc)
		{
			bool found = arcs.TryGetValue(c, out int i) && round[i];
			arc = found ? plan.Arcs[i] : default;
			return found;
		}

		/// <summary>Whether a round corner is built round.</summary>
		public bool IsRound(int arc) => round[arc];

		/// <summary>How many quarters of a turn to the right a wall made for the north-east corner has to be turned for another.</summary>
		public static int Turn(CellCut corner) => corner == CellCut.None || corner == CellCut.Arc ? 0 : (int)corner - 1;

		/// <summary>Whether a slanting or round wall stands in for the wall that would be on a side.</summary>
		public bool Replaced(Cell c, int side)
		{
			CellCut cut = plan[c].Cut;
			if (cut == CellCut.None || !IsCut(c))
			{
				return false;
			}
			DungeonArc arc = cut == CellCut.Arc ? plan.Arcs[arcs[c]] : default;
			// The corner lies at the right end of its first side and at the left end of the next.
			int first = Turn(cut == CellCut.Arc ? arc.Corner : cut);
			if (side != first && side != (first + 1 & 3))
			{
				return false;
			}
			// A round one stands in only for those on the far sides of its square.
			return cut != CellCut.Arc || Math.Abs((side & 1) == 1 ? c.X - arc.Inner.X : c.Z - arc.Inner.Z) == arc.Radius - 1;
		}

		/// <summary>Whether a slanting or round wall carries a cell's share of the post on the corner at the right end of a side: at either end of the sides it stands in for.</summary>
		public bool CarriesPost(Cell c, int side) => Replaced(c, side) || Replaced(c, side + 1 & 3);

		/// <summary>Whether an ordinary wall stands on a side: things can hang on it and stand against it. A barred opening is none: a torch would hang on nothing, and a cupboard would hide what it is there to show.</summary>
		public bool Walled(Cell c, int side) => plan[c][side] == EdgeKind.Wall && !Replaced(c, side);

		/// <summary>Whether such a wall goes on up a side, over a cell's own floor, for so many metres.</summary>
		public bool Walled(Cell c, int side, float metres)
		{
			float top = plan[c].Rise * DungeonPlan.Quarter + metres;
			for (int y = 0; y * DungeonPlan.StoreyHeight < top; y++)
			{
				if (plan[c.Up(y)].Space != plan[c].Space || !Walled(c.Up(y), side))
				{
					return false;
				}
			}
			return true;
		}

		// ── Posts and piers ───────────────────────────────────────────

		private static bool Solid(EdgeKind kind) => kind == EdgeKind.Wall || kind == EdgeKind.Window || kind == EdgeKind.Vista || kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret;

		/// <summary>Whether a wall touches the low corner of cell (x, z), so that a post stands there. In the middle of a broken wall none does.</summary>
		public bool PostAt(int x, int y, int z)
		{
			int solids = 0, vistas = 0;
			for (int i = 0; i < 4; i++)
			{
				// The sides that run north, east, south and west from the corner.
				var a = new Cell(i == 1 ? x : x - 1, y, i == 0 ? z : z - 1);
				Cell b = i == 0 || i == 2 ? a.Step(1) : a.Step(0);
				int side = i == 0 || i == 2 ? 1 : 0;
				CellState s = plan[a], t = plan[b];
				EdgeKind kind = s.Use != CellUse.Empty ? s[side] : t.Use != CellUse.Empty ? t[Sides.Back(side)] : EdgeKind.Open;
				if (Solid(kind))
				{
					solids++;
					vistas += kind == EdgeKind.Vista ? 1 : 0;
				}
			}
			return solids > 0 && !(vistas == 2 && solids == 2);
		}

		/// <summary>One of the four cells round the low corner of a cell.</summary>
		public static Cell Round(Cell corner, int k) => new Cell(corner.X - (k & 1), corner.Y, corner.Z - (k >> 1));

		/// <summary>How many storeys a pier goes up: to the ceiling, past the edge of a gallery, and no farther than where a wall takes over from it.</summary>
		public int Storeys(in DungeonPier pier)
		{
			int storeys = 1;
			while (!pier.Low)
			{
				bool open = false;
				for (int k = 0; k < 4; k++)
				{
					Cell c = Round(pier.Corner, k).Up(storeys - 1);
					open |= plan[c].Space == pier.Space && plan[c.Up()].Space == pier.Space && DungeonMesher.OpenAbove(plan, c);
				}
				if (!open || PostAt(pier.Corner.X, pier.Corner.Y + storeys, pier.Corner.Z))
				{
					break;
				}
				storeys++;
			}
			return storeys;
		}

		/// <summary>Whether a pier stands on the corner of a cell towards +X or -X and +Z or -Z.</summary>
		public bool PierBy(Cell c, bool east, bool north, out bool tall) => piers.TryGetValue(new Cell(c.X + (east ? 1 : 0), c.Y, c.Z + (north ? 1 : 0)), out tall);

		/// <summary>Whether a tall pier stands at the right or the left end of a cell's side, looking out.</summary>
		public bool TallPier(Cell c, int side, bool right)
		{
			int along = side + (right ? 1 : 3) & 3;
			return PierBy(c, Sides.X[side] + Sides.X[along] > 0, Sides.Z[side] + Sides.Z[along] > 0, out bool tall) && tall;
		}

		/// <summary>Metres: the corner a pier stands on, at its storey's floor.</summary>
		public static Vector3 Foot(Cell corner) => new Vector3(corner.X * DungeonPlan.CellSize, corner.Y * DungeonPlan.StoreyHeight, corner.Z * DungeonPlan.CellSize);
	}
}
