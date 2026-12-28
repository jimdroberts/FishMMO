using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands on the line between two cells of a storey.</summary>
	public enum EdgeKind : byte
	{
		None = 0,
		Wall = 1,
		Window = 2,
		Door = 3,
		/// <summary>One half of a doorway two cells wide; the piece stands on the first half.</summary>
		WideDoor = 4,
		ShopWindow = 5,
		Slit = 6,
		Lookout = 7,
		TallWindow = 8,
		/// <summary>A door onto a balcony.</summary>
		BalconyDoor = 9,
		Inner = 20,
		InnerDoor = 21,
		InnerArch = 22,
	}

	/// <summary>A cell of a storey.</summary>
	public readonly struct PlanCell : IEquatable<PlanCell>
	{
		public readonly int X;
		public readonly int Z;

		public PlanCell(int x, int z)
		{
			X = x;
			Z = z;
		}

		public PlanCell Next(Side side, int steps = 1) => new PlanCell(X + StructureMath.Dx(side) * steps, Z + StructureMath.Dz(side) * steps);
		public bool Equals(PlanCell other) => X == other.X && Z == other.Z;
		public override bool Equals(object obj) => obj is PlanCell other && Equals(other);
		public override int GetHashCode() => X * 397 ^ Z;
		public override string ToString() => $"({X},{Z})";
	}

	/// <summary>One side of one cell.</summary>
	public readonly struct PlanEdge
	{
		public readonly int Storey;
		public readonly PlanCell Cell;
		public readonly Side Side;

		public PlanEdge(int storey, PlanCell cell, Side side)
		{
			Storey = storey;
			Cell = cell;
			Side = side;
		}

		public override string ToString() => $"storey {Storey} {Cell} {Side}";
	}

	/// <summary>A room: a set of cells on one storey.</summary>
	public sealed class RoomPlan
	{
		public int Id;
		public RoomKind Kind;
		public int Storey;
		public readonly List<PlanCell> Cells = new List<PlanCell>();

		/// <summary>The wall its fireplace stands against, when it has one.</summary>
		public PlanEdge? Hearth;
	}

	/// <summary>A flight of stairs up from a storey.</summary>
	public sealed class StairPlan
	{
		public int Storey;

		/// <summary>The cell the climb starts in.</summary>
		public PlanCell Foot;

		/// <summary>The way the climb starts.</summary>
		public Side Up;

		/// <summary>True for a flight that turns back on itself over a half landing (2 × 2 cells); else one straight flight (2 cells).</summary>
		public bool Turns;

		/// <summary>The side the second half lies on, when it turns.</summary>
		public Side TurnTo;

		public PlanCell Entry => Foot.Next(StructureMath.Opposite(Up));
		public PlanCell Exit => Turns ? Foot.Next(TurnTo).Next(StructureMath.Opposite(Up)) : Foot.Next(Up, 2);

		/// <summary>The cells the stairs fill, and the floor above leaves open.</summary>
		public IEnumerable<PlanCell> Cells
		{
			get
			{
				yield return Foot;
				yield return Foot.Next(Up);
				if (Turns)
				{
					yield return Foot.Next(TurnTo).Next(Up);
					yield return Foot.Next(TurnTo);
				}
			}
		}

		public bool Covers(PlanCell cell)
		{
			foreach (PlanCell c in Cells)
			{
				if (c.Equals(cell)) return true;
			}
			return false;
		}
	}

	/// <summary>A stair along the outside of a wall, from the ground up to a flat roof.</summary>
	public sealed class RoofStairPlan
	{
		/// <summary>How far it reaches out of the middle of the wall, and how wide a step is.</summary>
		public const float Reach = 1.32f, Wide = 1.1f;

		/// <summary>The landing at its top, along the wall.</summary>
		public const float Landing = 1.2f;

		/// <summary>The cell it ends beside: there the parapet is open.</summary>
		public PlanCell Top;

		/// <summary>The wall it stands against, and the way it climbs.</summary>
		public Side Side, Up;

		/// <summary>True for the walls it stands before.</summary>
		public bool Covers(PlanCell cell, Side side)
		{
			for (int i = 0; i < 4 && side == Side; i++)
			{
				if (Top.Next(StructureMath.Opposite(Up), i).Equals(cell)) return true;
			}
			return false;
		}
	}

	/// <summary>A rectangular part of the building under one roof.</summary>
	public sealed class WingPlan
	{
		public int X, Z, Width, Depth;

		/// <summary>Storeys above ground.</summary>
		public int Storeys;

		/// <summary>True when the wing is one tall room with no floors between.</summary>
		public bool Tall;

		/// <summary>True when the roof timbers show: no ceiling under the roof.</summary>
		public bool OpenRafters;

		public RoofForm Roof = RoofForm.Gable;

		/// <summary>True when the ridge runs along x.</summary>
		public bool RidgeAlongX;

		/// <summary>Metres up for each metre in.</summary>
		public float Pitch;

		/// <summary>What the walls are faced with when it is not the storey's own choice.</summary>
		public Facing Walls = Facing.Any;

		public bool Contains(int x, int z) => x >= X && z >= Z && x < X + Width && z < Z + Depth;
	}

	/// <summary>One floor of the building.</summary>
	public sealed class StoreyPlan
	{
		/// <summary>Room id per cell, −1 outside.</summary>
		public readonly int[,] Room;

		/// <summary>Lines between cells along z: [x, z] lies between cells (x, z−1) and (x, z).</summary>
		public readonly EdgeKind[,] AcrossZ;

		/// <summary>Lines between cells along x: [x, z] lies between cells (x−1, z) and (x, z).</summary>
		public readonly EdgeKind[,] AcrossX;

		public StoreyPlan(int width, int depth)
		{
			Room = new int[width, depth];
			for (int x = 0; x < width; x++)
			{
				for (int z = 0; z < depth; z++)
				{
					Room[x, z] = -1;
				}
			}
			AcrossZ = new EdgeKind[width, depth + 1];
			AcrossX = new EdgeKind[width + 1, depth];
		}
	}

	/// <summary>
	/// A building on paper: rooms on a grid of 2 m cells, what stands on the lines between them, the stairs, the wings and
	/// their roofs. The street is towards +z.
	/// </summary>
	public sealed class StructurePlan
	{
		public StructureSpec Spec;
		public int Width;
		public int Depth;

		/// <summary>The index of the storey at street level: 1 when there is a cellar, else 0.</summary>
		public int Ground;

		public readonly List<StoreyPlan> Storeys = new List<StoreyPlan>();
		public readonly List<RoomPlan> Rooms = new List<RoomPlan>();
		public readonly List<WingPlan> Wings = new List<WingPlan>();
		public readonly List<StairPlan> Stairs = new List<StairPlan>();

		/// <summary>Walls a chimney climbs outside of; each from its storey to the roof.</summary>
		public readonly List<PlanEdge> Chimneys = new List<PlanEdge>();

		public PlanEdge Entry;
		public EntryForm EntryForm;

		/// <summary>The first and last cell column of a veranda along the front.</summary>
		public int VerandaFrom, VerandaTo;

		public PlanEdge? BackDoor;
		public PlanEdge? Balcony;

		/// <summary>The door from an upper floor out onto the flat roof of a lower wing.</summary>
		public PlanEdge? RoofDoor;

		/// <summary>The stair outside up to the flat roof of a house with one floor.</summary>
		public RoofStairPlan RoofStair;

		/// <summary>
		/// The corners of everything that stands out of the walls: eaves, porch, steps, chimneys, balcony. The middle of this
		/// box, not of the outline, belongs in the middle of the lot.
		/// </summary>
		public Vector2 LowCorner, HighCorner;

		/// <summary>How high a platform stands, metres: one wooden half flight, and too low for anybody to walk in under it.</summary>
		public const float PlatformHeight = StructureMeasures.Storey * 0.5f;

		/// <summary>
		/// Where the joints of the platform's boards run along x (or z): a metre more than the house on the sides, two before
		/// a door, all else on the plan's own grid.
		/// </summary>
		public List<float> PlatformLines(bool alongX)
		{
			int cells = alongX ? Width : Depth;
			var lines = new List<float> { -cells - (alongX || BackDoor == null ? 1f : 2f) };
			for (int i = 0; i <= cells; i++) lines.Add(i * StructureMeasures.Cell - cells);
			lines.Add(cells + (alongX ? 1f : 2f));
			return lines;
		}

		/// <summary>The middle of the ground the building takes, metres from the middle of its outline.</summary>
		public Vector3 Middle => new Vector3((LowCorner.x + HighCorner.x) * 0.5f, 0f, (LowCorner.y + HighCorner.y) * 0.5f);

		/// <summary>Works out <see cref="LowCorner"/> and <see cref="HighCorner"/>.</summary>
		public void Measure()
		{
			float low_x = -Width, low_z = -Depth, high_x = Width, high_z = Depth;
			void Out(PlanEdge edge, float reach, float half)
			{
				Vector3 line = EdgeCentre(edge.Cell, edge.Side), direction = StructureMath.Direction(edge.Side), along = StructureMath.Direction(StructureMath.Clockwise(edge.Side)) * half;
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 p = line + direction * reach + along * k;
					low_x = Math.Min(low_x, p.x);
					high_x = Math.Max(high_x, p.x);
					low_z = Math.Min(low_z, p.z);
					high_z = Math.Max(high_z, p.z);
				}
			}
			const float eave = StructureMeasures.Overhang + 0.12f;
			low_x -= eave;
			low_z -= eave;
			high_x += eave;
			high_z += eave;
			Out(Entry, EntryForm == EntryForm.Porch || EntryForm == EntryForm.Veranda ? 2.7f : EntryForm == EntryForm.Canopy ? 1.25f : 0.9f, 1.3f);
			if (BackDoor != null) Out(BackDoor.Value, 0.9f, 1f);
			if (Balcony != null) Out(Balcony.Value, 1.48f, 1f);
			foreach (PlanEdge chimney in Chimneys) Out(chimney, 0.95f, 0.8f);
			if (RoofStair != null)
			{
				Out(new PlanEdge(Ground, RoofStair.Top, RoofStair.Side), RoofStairPlan.Reach, 1f);
				Out(new PlanEdge(Ground, RoofStair.Top.Next(StructureMath.Opposite(RoofStair.Up), 2), RoofStair.Side), RoofStairPlan.Reach, 1.6f);
			}
			if (Spec.Platform)
			{
				// The stair up to it stands before the entry.
				List<float> across = PlatformLines(true), along = PlatformLines(false);
				low_x = across[0] - 0.1f;
				high_x = across[across.Count - 1] + 0.1f;
				low_z = along[0] - 0.1f;
				high_z = along[along.Count - 1] + StructureMeasures.Cell + 0.1f;
			}
			LowCorner = new Vector2(low_x, low_z);
			HighCorner = new Vector2(high_x, high_z);
		}

		public bool Inside(int storey, int x, int z)
		{
			return storey >= 0 && storey < Storeys.Count && x >= 0 && z >= 0 && x < Width && z < Depth && Storeys[storey].Room[x, z] >= 0;
		}

		public bool Inside(int storey, PlanCell cell) => Inside(storey, cell.X, cell.Z);

		public RoomPlan RoomAt(int storey, PlanCell cell) => Inside(storey, cell) ? Rooms[Storeys[storey].Room[cell.X, cell.Z]] : null;

		public EdgeKind Edge(int storey, PlanCell cell, Side side)
		{
			StoreyPlan s = Storeys[storey];
			switch (side)
			{
				case Side.Front: return s.AcrossZ[cell.X, cell.Z + 1];
				case Side.Back: return s.AcrossZ[cell.X, cell.Z];
				case Side.Right: return s.AcrossX[cell.X + 1, cell.Z];
				default: return s.AcrossX[cell.X, cell.Z];
			}
		}

		public EdgeKind Edge(PlanEdge edge) => Edge(edge.Storey, edge.Cell, edge.Side);

		public void SetEdge(PlanEdge edge, EdgeKind kind)
		{
			StoreyPlan s = Storeys[edge.Storey];
			switch (edge.Side)
			{
				case Side.Front: s.AcrossZ[edge.Cell.X, edge.Cell.Z + 1] = kind; break;
				case Side.Back: s.AcrossZ[edge.Cell.X, edge.Cell.Z] = kind; break;
				case Side.Right: s.AcrossX[edge.Cell.X + 1, edge.Cell.Z] = kind; break;
				default: s.AcrossX[edge.Cell.X, edge.Cell.Z] = kind; break;
			}
		}

		/// <summary>The height of a storey's floor over the street.</summary>
		public float FloorHeight(int storey) => StructureMeasures.Plinth + (storey - Ground) * StructureMeasures.Storey;

		/// <summary>The middle of a cell at street level.</summary>
		public Vector3 CellCentre(PlanCell cell)
		{
			return new Vector3((cell.X + 0.5f) * StructureMeasures.Cell - Width, 0f, (cell.Z + 0.5f) * StructureMeasures.Cell - Depth);
		}

		/// <summary>The middle of a cell's side at street level.</summary>
		public Vector3 EdgeCentre(PlanCell cell, Side side) => CellCentre(cell) + StructureMath.Direction(side) * (StructureMeasures.Cell * 0.5f);

		public WingPlan WingAt(int x, int z)
		{
			foreach (WingPlan wing in Wings)
			{
				if (wing.Contains(x, z)) return wing;
			}
			return null;
		}

		public StairPlan StairFrom(int storey)
		{
			foreach (StairPlan stair in Stairs)
			{
				if (stair.Storey == storey) return stair;
			}
			return null;
		}

		/// <summary>True where the stairs up from this storey stand.</summary>
		public bool IsStair(int storey, PlanCell cell) => StairFrom(storey)?.Covers(cell) ?? false;

		/// <summary>True where this storey's floor is left open for the stairs from below.</summary>
		public bool IsWell(int storey, PlanCell cell) => StairFrom(storey - 1)?.Covers(cell) ?? false;

		/// <summary>True where a player can stand on this storey's own floor.</summary>
		public bool IsFloor(int storey, PlanCell cell)
		{
			RoomPlan room = RoomAt(storey, cell);
			return room != null && room.Kind != RoomKind.Void && !IsStair(storey, cell) && !IsWell(storey, cell);
		}

		public static bool IsPassage(EdgeKind kind) => kind == EdgeKind.None || kind == EdgeKind.InnerDoor || kind == EdgeKind.InnerArch;

		public static bool IsOuter(EdgeKind kind) => kind >= EdgeKind.Wall && kind <= EdgeKind.BalconyDoor;

		/// <summary>Every floor cell a player who walks in at the front door can get to.</summary>
		public HashSet<(int Storey, PlanCell Cell)> Reachable()
		{
			var seen = new HashSet<(int, PlanCell)>();
			var open = new Queue<(int Storey, PlanCell Cell)>();
			void Visit(int storey, PlanCell cell)
			{
				if (IsFloor(storey, cell) && seen.Add((storey, cell)))
				{
					open.Enqueue((storey, cell));
				}
			}
			Visit(Entry.Storey, Entry.Cell);
			while (open.Count > 0)
			{
				(int storey, PlanCell cell) = open.Dequeue();
				for (int i = 0; i < 4; i++)
				{
					Side side = (Side)i;
					if (IsPassage(Edge(storey, cell, side)))
					{
						Visit(storey, cell.Next(side));
					}
				}
				foreach (StairPlan stair in Stairs)
				{
					if (stair.Storey == storey && stair.Entry.Equals(cell) && Edge(storey, cell, stair.Up) == EdgeKind.None)
					{
						Visit(storey + 1, stair.Exit);
					}
					else if (stair.Storey == storey - 1 && stair.Exit.Equals(cell)
						&& Edge(storey, cell, stair.Turns ? stair.Up : StructureMath.Opposite(stair.Up)) == EdgeKind.None)
					{
						Visit(storey - 1, stair.Entry);
					}
				}
			}
			return seen;
		}

		/// <summary>The plan drawn as text, one storey after another, the street at the bottom: for tests and logs.</summary>
		public override string ToString()
		{
			var text = new System.Text.StringBuilder();
			for (int s = 0; s < Storeys.Count; s++)
			{
				text.Append("storey ").Append(s).Append('\n');
				for (int z = 0; z <= Depth; z++)
				{
					for (int x = 0; x < Width; x++)
					{
						text.Append('+').Append(Mark(Storeys[s].AcrossZ[x, z], true));
					}
					text.Append("+\n");
					if (z == Depth) break;
					for (int x = 0; x <= Width; x++)
					{
						text.Append(Mark(Storeys[s].AcrossX[x, z], false));
						if (x == Width) break;
						var cell = new PlanCell(x, z);
						RoomPlan room = RoomAt(s, cell);
						string label = room == null ? "   " : room.Kind.ToString().Substring(0, 3);
						if (IsStair(s, cell)) label = StairFrom(s).Foot.Equals(cell) ? "^^^" : "###";
						else if (IsWell(s, cell)) label = "...";
						text.Append(label);
					}
					text.Append('\n');
				}
			}
			return text.ToString();
		}

		private static string Mark(EdgeKind kind, bool wide)
		{
			switch (kind)
			{
				case EdgeKind.None: return wide ? "   " : " ";
				case EdgeKind.Wall: return wide ? "===" : "#";
				case EdgeKind.Inner: return wide ? "---" : "|";
				case EdgeKind.InnerDoor: return wide ? "- -" : ":";
				case EdgeKind.InnerArch: return wide ? "- -" : ":";
				case EdgeKind.Door:
				case EdgeKind.WideDoor:
				case EdgeKind.BalconyDoor: return wide ? "=D=" : "D";
				default: return wide ? "=o=" : "o";
			}
		}
	}
}
