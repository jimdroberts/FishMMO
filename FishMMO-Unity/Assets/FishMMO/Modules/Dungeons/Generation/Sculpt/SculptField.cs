using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The hollow of a space as a number for every place: metres into the open, below nothing in the rock. Its skin runs where
	/// the number is nothing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>From the inside of the cells.</b> Rock stands in from every closed side by a depth that winds, swells and breaks; it
	/// never lies back over the side. So the skin cannot come into another space, and the light, which knows only the cells,
	/// is right on it.
	/// </para>
	/// <para>
	/// <b>Ground is a height.</b> Every floor is its plan's height with a little unrest, none of it at doors, flights and
	/// railings. What the walls, roof and ground make together is rounded where they meet.
	/// </para>
	/// <para>
	/// <b>The way is kept free.</b> Along the way between any two cells one can walk between, a hollow as wide and high as a door is taken out of
	/// whatever rock there is.
	/// </para>
	/// </remarks>
	public sealed partial class SculptField
	{
		internal const float Size = DungeonPlan.CellSize, Storey = DungeonPlan.StoreyHeight, Half = Size * 0.5f;
		/// <summary>How far to either side of the way, and over it, nothing stands.</summary>
		private const float WayWide = 1.35f, WayHigh = 3.15f;
		private const float Far = 1e6f, Deepest = 0.17f;
		/// <summary>How much rock is left at the ends of a broken wall, and over it: what is torn there is pieces, and hides the line.</summary>
		internal const float Jamb = 0.45f, Lintel = 0.62f;

		internal enum MouthKind : byte
		{
			Arch,
			Door,
			/// <summary>Where a corridor's other kit begins.</summary>
			Throat,
			/// <summary>A broken outer wall.</summary>
			Outlook,
			/// <summary>A broken floor under one's feet, and one overhead.</summary>
			Shaft,
			Shaft_,
		}

		/// <summary>A place where the skin ends on something that is not its own.</summary>
		internal struct Mouth
		{
			public MouthKind Kind;
			/// <summary>The cell it is in, and for one in a side, which.</summary>
			public Cell Cell;
			public int Side;
			/// <summary>In the plane of the side at the ground, or the middle of a round.</summary>
			public Vector3 At;
			/// <summary>How far it goes to the left and to the right, and up: only for an outlook.</summary>
			public float Left, Right, High;
			/// <summary>Whether the skin ends there. At a broken floor inside one room it does so from both sides.</summary>
			public bool Ends;
			/// <summary>Which run of a broken wall it is part of.</summary>
			public int Run;
		}

		/// <summary>A stretch of a column of cells that is open from its floor to its roof.</summary>
		private struct Span
		{
			public int Low, High;
			public bool Sky;
			/// <summary>The highest a roof may be, and whether there is only rock over it.</summary>
			public float Top;
			public bool Slab;
			public CellUse Use;
			public float Base, Rise;
			public byte Side;
			public bool Wet;
		}

		private struct Line
		{
			public float Ax, Az, Bx, Bz;
		}

		/// <summary>How far the rock stands in round a way through. On a coarse net it has to be thicker to be found.</summary>
		internal float Collar = 0.52f;

		/// <summary>How far the face of a wall that hands made stands into its cell, and that of a step up to a higher floor.</summary>
		internal const float MadeOut = 0.28f, MadeEdge = 0.06f;

		internal readonly DungeonPlan Plan;
		internal readonly int Space, Kit;
		internal readonly SculptLook Look;
		internal readonly bool Sky;
		internal readonly List<Mouth> Mouths = new List<Mouth>();
		/// <summary>The lowest cell of the block it is worked out in, and how many cells that has each way.</summary>
		internal Cell Low;
		internal int CountX, CountY, CountZ;
		/// <summary>One past its highest cell each way.</summary>
		internal Cell High => Low.Offset(CountX, CountY, CountZ);

		private readonly bool room;
		/// <summary>The design of the great area it is the rock of, or null for a room or a corridor.</summary>
		private readonly AreaDesign area;
		private readonly int seed;
		private bool[] own;
		/// <summary>The cells of a great area somebody can be in or lean out into, null where that is all of them.</summary>
		private bool[] reached;
		private Span[][] spans;
		private int[][] near;
		private Line[][] ways, flats, shores, lows;

		internal bool Empty => own == null;

		internal SculptField(DungeonPlan plan, int space, int kit, in SculptLook look)
		{
			Plan = plan;
			Space = space;
			Kit = kit;
			Look = look;
			room = plan.Spaces[space].IsRoom;
			area = AreaDesign.OfPreset(plan.Spaces[space].Preset);
			seed = SeedOf(plan, space, kit);
			int maxX = -1, maxY = -1, maxZ = -1, minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
			var mine = new List<Cell>();
			for (int y = 0; y < plan.SizeY; y++)
			{
				for (int z = 0; z < plan.SizeZ; z++)
				{
					for (int x = 0; x < plan.SizeX; x++)
					{
						var c = new Cell(x, y, z);
						if (!Mine(c))
						{
							continue;
						}
						mine.Add(c);
						minX = Math.Min(minX, x);
						minY = Math.Min(minY, y);
						minZ = Math.Min(minZ, z);
						maxX = Math.Max(maxX, x);
						maxY = Math.Max(maxY, y);
						maxZ = Math.Max(maxZ, z);
						Sky |= plan.FormAt(c) == SpaceForm.Open;
					}
				}
			}
			if (mine.Count == 0)
			{
				return;
			}
			Low = new Cell(minX, minY, minZ);
			CountX = maxX - minX + 1;
			CountY = maxY - minY + 1;
			CountZ = maxZ - minZ + 1;
			own = new bool[CountX * CountY * CountZ];
			foreach (Cell c in mine)
			{
				own[Index(c)] = true;
			}
			Stand();
			foreach (Cell c in mine)
			{
				Open(c);
			}
			Runs();
			Gather(mine);
			Tune();
			if (area != null)
			{
				Reach();
			}
		}

		/// <summary>How far from a floor one still gets, in cells to the side and storeys up.</summary>
		private const int Aside = 2, Above = 2;

		private void Reach()
		{
			reached = new bool[own.Length];
			for (int z = 0; z < CountZ; z++)
			{
				for (int x = 0; x < CountX; x++)
				{
					foreach (Span span in spans[z * CountX + x] ?? Array.Empty<Span>())
					{
						if (span.Use == CellUse.Air || span.Use == CellUse.StairAir)
						{
							continue;
						}
						for (int y = Math.Max(0, span.Low - Low.Y - 1); y <= Math.Min(CountY - 1, span.Low - Low.Y + Above); y++)
						{
							for (int w = Math.Max(0, z - Aside); w <= Math.Min(CountZ - 1, z + Aside); w++)
							{
								for (int u = Math.Max(0, x - Aside); u <= Math.Min(CountX - 1, x + Aside); u++)
								{
									reached[(y * CountZ + w) * CountX + u] = true;
								}
							}
						}
					}
				}
			}
		}

		/// <summary>Whether a body can get to one of these cells, the last ones included, other than by falling past.</summary>
		internal bool Reached(Cell from, Cell to)
		{
			if (reached == null)
			{
				return true;
			}
			for (int y = Math.Max(0, from.Y - Low.Y); y <= Math.Min(CountY - 1, to.Y - Low.Y); y++)
			{
				for (int z = Math.Max(0, from.Z - Low.Z); z <= Math.Min(CountZ - 1, to.Z - Low.Z); z++)
				{
					for (int x = Math.Max(0, from.X - Low.X); x <= Math.Min(CountX - 1, to.X - Low.X); x++)
					{
						if (reached[(y * CountZ + z) * CountX + x])
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		/// <summary>Whole numbers to a metre, for the ground.</summary>
		internal const int Units = 64;

		internal static int SeedOf(DungeonPlan plan, int space, int kit) => (int)(DungeonRandom.Mix(plan.Seed, (ulong)(space * 131 + kit * 7 + 77)) & 0xFFFFF);

		/// <summary>How far the ground lies over or under the plan's where nothing keeps it level, in 65536ths of a metre.</summary>
		internal static int Unrest(int x, int z, int seed) => (int)(((long)SculptNoise.Whole(x, z, 305, seed + 2) - 32768) * 44 / 100 + ((long)SculptNoise.Whole(x, z, 116, seed + 3) - 32768) * 16 / 100);

		/// <summary>To whole 256ths of a metre.</summary>
		internal static float Cut(float height) => Mathf.RoundToInt(height * 256f) * (1f / 256f);

		private bool Mine(Cell c)
		{
			CellState s = Plan[c];
			return s.Space == Space && s.Use != CellUse.Empty && Plan.KitAt(c) == Kit && Plan.FormAt(c) != SpaceForm.Built;
		}

		private int Index(Cell c) => ((c.Y - Low.Y) * CountZ + c.Z - Low.Z) * CountX + c.X - Low.X;

		private bool Within(int x, int z) => x >= Low.X && z >= Low.Z && x < Low.X + CountX && z < Low.Z + CountZ;

		internal bool Owns(Cell c) => Within(c.X, c.Z) && c.Y >= Low.Y && c.Y < Low.Y + CountY && own[Index(c)];

		/// <summary>Widens a block of cells until every way out it has a part of is wholly inside, and all of a broken wall: each has one edge, to be found as a whole.</summary>
		internal void Hold(ref Cell from, ref Cell to)
		{
			bool more = true;
			while (more)
			{
				more = false;
				foreach (Mouth mouth in Mouths)
				{
					if (!mouth.Ends || !In(mouth.Cell, from, to))
					{
						continue;
					}
					foreach (Mouth other in Mouths)
					{
						bool same = other.Cell == mouth.Cell && other.Kind == mouth.Kind || mouth.Kind == MouthKind.Outlook && other.Kind == mouth.Kind && other.Side == mouth.Side && other.Run == mouth.Run;
						if (same && !In(other.Cell, from.Offset(1, 1, 1), to.Offset(-1, -1, -1)))
						{
							Cell c = other.Cell;
							from = new Cell(Math.Min(from.X, c.X - 1), Math.Min(from.Y, c.Y - 1), Math.Min(from.Z, c.Z - 1));
							to = new Cell(Math.Max(to.X, c.X + 2), Math.Max(to.Y, c.Y + 2), Math.Max(to.Z, c.Z + 2));
							more = true;
						}
					}
				}
			}

			static bool In(Cell c, Cell low, Cell high) => c.X >= low.X && c.Y >= low.Y && c.Z >= low.Z && c.X < high.X && c.Y < high.Y && c.Z < high.Z;
		}

		/// <summary>Whether a cell is the open sky over the highest of a column's own.</summary>
		internal bool Under(Cell c)
		{
			Span[] column = Has(c.X, c.Z) ? spans[Column(c.X, c.Z)] : null;
			return column != null && column[column.Length - 1].Sky && column[column.Length - 1].High == c.Y - 1;
		}

		/// <summary>Whether a cell's wall ends at one of its sides, and does not go on or turn there.</summary>
		private bool Ends(Cell cell, int side, int turn)
		{
			Cell beside = cell.Step(turn);
			return Owns(beside) && !Closed(Plan[cell][turn]) && !Closed(Plan[beside][side]);
		}

		/// <summary>Over what height open country elsewhere may see this one's rock from behind.</summary>
		internal float Seen()
		{
			int lowest = int.MaxValue;
			foreach (DungeonSpace space in Plan.Spaces)
			{
				foreach (Cell c in space.Floors)
				{
					if (c.Y < lowest && !Owns(c) && Plan.FormAt(c) == SpaceForm.Open)
					{
						lowest = c.Y;
					}
				}
			}
			return lowest == int.MaxValue ? Far : lowest * Storey + 4f;
		}

		private int Column(int x, int z) => (z - Low.Z) * CountX + x - Low.X;

		// ── What a plan says, read once ───────────────────────────────

		private void Stand()
		{
			spans = new Span[CountX * CountZ][];
			var column = new List<Span>();
			for (int z = Low.Z; z < Low.Z + CountZ; z++)
			{
				for (int x = Low.X; x < Low.X + CountX; x++)
				{
					column.Clear();
					for (int y = Low.Y; y < Low.Y + CountY; y++)
					{
						var c = new Cell(x, y, z);
						if (!Owns(c))
						{
							continue;
						}
						CellState s = Plan[c];
						var span = new Span { Low = y, High = y, Use = s.Use, Base = y * Storey + s.Rise * DungeonPlan.Quarter, Rise = s.Climb * DungeonPlan.Quarter, Side = s.StepSide, Wet = s.Wet };
						if (s.Use == CellUse.Stair && s.Stair >= 0)
						{
							DungeonStair flight = Plan.Stairs[s.Stair];
							bool second = flight.Run(1) == c;
							span.Side = (byte)flight.Side;
							span.Rise = Storey * 0.5f;
							span.Base = y * Storey + (second ? Storey * 0.5f : 0f);
						}
						while (Owns(c.Up(span.High - y + 1)) && (Plan[c.Up(span.High - y + 1)].Use is CellUse up && (up == CellUse.Air || up == CellUse.StairAir)))
						{
							span.High++;
						}
						Cell over = c.Up(span.High - y + 1);
						bool rock = Plan[over].Use == CellUse.Empty;
						span.Sky = rock && Plan.FormAt(c) == SpaceForm.Open;
						span.Slab = !rock;
						span.Top = (span.High + 1) * Storey - (rock ? 0.08f : 0.62f);
						column.Add(span);
						y = span.High;
					}
					spans[Column(x, z)] = column.Count > 0 ? column.ToArray() : null;
				}
			}
		}

		private static bool Closed(EdgeKind kind) => kind == EdgeKind.Wall || kind == EdgeKind.Vista || kind == EdgeKind.Window || Way(kind);

		private static bool Way(EdgeKind kind) => kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret;

		/// <summary>Finds what a cell's sides open to.</summary>
		private void Open(Cell c)
		{
			CellState s = Plan[c];
			for (int side = 0; side < 4; side++)
			{
				EdgeKind kind = s[side];
				Cell n = c.Step(side);
				Vector3 at = DungeonPlan.World(c) + Sides.Out(side) * Half;
				if (Way(kind))
				{
					Mouths.Add(new Mouth { Kind = kind == EdgeKind.Arch ? MouthKind.Arch : MouthKind.Door, Cell = c, Side = side, At = at, Ends = true });
				}
				else if (kind == EdgeKind.Vista)
				{
					Mouths.Add(new Mouth { Kind = MouthKind.Outlook, Cell = c, Side = side, At = at, Ends = true, Run = -1 });
				}
				else if (!Closed(kind) && !Owns(n) && Plan[n].Use != CellUse.Empty)
				{
					// Another kit's part of a corridor, or another corridor that runs into it.
					Mouths.Add(new Mouth { Kind = MouthKind.Throat, Cell = c, Side = side, At = at, Ends = true });
				}
			}
			if (s.Use == CellUse.Hole)
			{
				Mouths.Add(new Mouth { Kind = MouthKind.Shaft, Cell = c, Side = -1, At = DungeonPlan.World(c), Ends = true });
			}
			if (Plan[c.Up()].Use == CellUse.Hole)
			{
				Mouths.Add(new Mouth { Kind = MouthKind.Shaft_, Cell = c, Side = -1, At = DungeonPlan.World(c.Up()), Ends = true });
			}
		}

		/// <summary>Joins the sides of a broken wall that lie beside one another to one opening.</summary>
		private void Runs()
		{
			int runs = 0;
			for (int i = 0; i < Mouths.Count; i++)
			{
				Mouth m = Mouths[i];
				if (m.Kind != MouthKind.Outlook)
				{
					continue;
				}
				bool Looks(Cell c) => Owns(c) && Plan[c][m.Side] == EdgeKind.Vista;
				int left = m.Side + 3 & 3, right = m.Side + 1 & 3;
				int High(Cell c)
				{
					int storeys = 0;
					while (Looks(c.Up(storeys)))
					{
						storeys++;
					}
					return storeys;
				}
				// As far as it is open as high as here: to the rock at the run's end, or to where the edge comes down.
				int up = High(m.Cell);
				float Reach(int way)
				{
					int k = 1;
					while (High(m.Cell.Step(way, k)) >= up)
					{
						k++;
					}
					return k * Size - Half - (Looks(m.Cell.Step(way, k)) ? 0f : Jamb);
				}
				m.Left = Reach(left);
				m.Right = Reach(right);
				m.High = Plan.FormAt(m.Cell) == SpaceForm.Open ? Far : up * Storey - Lintel;
				if (m.Run < 0)
				{
					// Its cells, storeys and all, from the first one met.
					int run = runs++;
					var open = new List<Cell> { m.Cell };
					for (int k = 0; k < open.Count; k++)
					{
						for (int way = 0; way < 4; way++)
						{
							Cell n = way == 0 ? open[k].Step(left) : way == 1 ? open[k].Step(right) : open[k].Up(way == 2 ? 1 : -1);
							if (Looks(n) && !open.Contains(n))
							{
								open.Add(n);
							}
						}
					}
					for (int k = 0; k < Mouths.Count; k++)
					{
						Mouth other = Mouths[k];
						if (other.Kind == MouthKind.Outlook && other.Side == m.Side && open.Contains(other.Cell))
						{
							other.Run = run;
							Mouths[k] = other;
						}
					}
					m.Run = run;
				}
				Mouths[i] = m;
			}
		}

		/// <summary>Sorts mouths, ways and level places to the cells they matter in.</summary>
		private void Gather(List<Cell> mine)
		{
			int cells = own.Length;
			var mouthsAt = new List<int>[cells];
			var waysAt = new List<Line>[cells];
			var flatsAt = new List<Line>[cells];
			var shoresAt = new List<Line>[cells];
			var lowsAt = new List<Line>[cells];
			void Put<T>(List<T>[] into, Cell c, T what)
			{
				for (int j = -1; j <= 1; j++)
				{
					for (int i = -1; i <= 1; i++)
					{
						var n = new Cell(c.X + i, c.Y, c.Z + j);
						if (Owns(n))
						{
							(into[Index(n)] ??= new List<T>()).Add(what);
						}
					}
				}
			}
			for (int i = 0; i < Mouths.Count; i++)
			{
				Mouth m = Mouths[i];
				if (m.Side >= 0)
				{
					Put(mouthsAt, m.Cell, i);
				}
				else
				{
					Put(mouthsAt, m.Cell, i);
					Put(flatsAt, m.Cell, new Line { Ax = m.At.x - 1f, Az = m.At.z, Bx = m.At.x + 1f, Bz = m.At.z });
				}
			}
			foreach (Mouth m in Mouths)
			{
				if (m.Kind == MouthKind.Shaft_ && Plan.Under(m.Cell, out Cell landing) && Owns(landing))
				{
					// Whoever falls through comes down free, and gets away from there.
					Vector3 to = Plan.Stand(landing);
					Put(waysAt, landing, new Line { Ax = m.At.x, Az = m.At.z, Bx = to.x, Bz = to.z });
				}
			}
			foreach (Cell c in mine)
			{
				CellState s = Plan[c];
				if (!DungeonPlan.IsFloor(s.Use) && s.Use != CellUse.Stair && s.Use != CellUse.Hole)
				{
					continue;
				}
				Vector3 from = Plan.Stand(c);
				Vector3 middle = DungeonPlan.World(c);
				bool alone = true;
				for (int side = 0; side < 4; side++)
				{
					EdgeKind kind = s[side];
					Cell n = c.Step(side);
					Vector3 out_ = Sides.Out(side), right = Sides.Right(side), edge = middle + out_ * Half;
					var along = new Line { Ax = edge.x - right.x * Half, Az = edge.z - right.z * Half, Bx = edge.x + right.x * Half, Bz = edge.z + right.z * Half };
					bool foot = Plan.IsStairWay(c, n), head = foot && s.Use != CellUse.Stair && Plan[n].Use == CellUse.StairAir;
					if (Way(kind) || kind == EdgeKind.Vista || kind == EdgeKind.Rail || kind == EdgeKind.Low || foot || !Closed(kind) && Plan[n].Use != CellUse.Empty && !Owns(n))
					{
						Put(flatsAt, c, along);
					}
					else if (!s.Made && Owns(n) && Plan[n].Made)
					{
						// Up to what is level.
						Put(flatsAt, c, along);
					}
					if (kind == EdgeKind.Low || kind == EdgeKind.Rail && Parapet(area))
					{
						Put(lowsAt, c, along);
					}
					if (s.Wet && !Closed(kind) && !Plan[n].Wet)
					{
						Put(shoresAt, c, along);
					}
					Vector3 to;
					if (Way(kind) || !Closed(kind) && !Owns(n) && Plan[n].Use != CellUse.Empty)
					{
						to = edge;
					}
					else if (s.Use == CellUse.Stair || foot)
					{
						// Up a flight along its middle.
						if (((s.Use == CellUse.Stair ? Plan.Stairs[s.Stair].Side : side) ^ side) % 2 != 0)
						{
							continue;
						}
						to = edge;
					}
					else if (Plan.Over(c, side, out Cell next) && Owns(next) && !Closed(Plan.Way(c, side)))
					{
						to = Plan.Stand(next);
					}
					else if (kind == EdgeKind.Ledge)
					{
						// Straight at its edge, and a little beyond, where whoever steps off it comes down.
						to = edge + from - middle;
						to = ((side & 1) == 0 ? new Vector3(to.x, 0f, edge.z) : new Vector3(edge.x, 0f, to.z)) + out_ * 1.4f;
						if (Plan.Under(n, out Cell landing) && landing.Y != c.Y)
						{
							// Only out there: under the ledge itself is rock.
							Put(waysAt, new Cell(c.X, landing.Y, c.Z), new Line { Ax = to.x, Az = to.z, Bx = to.x, Bz = to.z });
						}
					}
					else if (Plan[n].Use == CellUse.Hole && Owns(n) && kind == EdgeKind.Open)
					{
						to = Plan.Stand(n);
					}
					else
					{
						continue;
					}
					alone = false;
					Put(waysAt, c, new Line { Ax = from.x, Az = from.z, Bx = to.x, Bz = to.z });
				}
				if (alone)
				{
					Put(waysAt, c, new Line { Ax = from.x, Az = from.z, Bx = from.x, Bz = from.z });
				}
			}
			foreach (DungeonTrap trap in Plan.Traps)
			{
				if (Owns(trap.Cell))
				{
					Vector3 at = DungeonPlan.World(trap.Cell);
					Put(flatsAt, trap.Cell, new Line { Ax = at.x - 0.8f, Az = at.z, Bx = at.x + 0.8f, Bz = at.z });
				}
			}
			near = Pack(mouthsAt);
			ways = Pack(waysAt);
			flats = Pack(flatsAt);
			shores = Pack(shoresAt);
			lows = Pack(lowsAt);
		}

		private static T[][] Pack<T>(List<T>[] lists)
		{
			var packed = new T[lists.Length][];
			for (int i = 0; i < lists.Length; i++)
			{
				packed[i] = lists[i] != null ? lists[i].ToArray() : Array.Empty<T>();
			}
			return packed;
		}

		private static float Away(in Line l, float x, float z)
		{
			float dx = l.Bx - l.Ax, dz = l.Bz - l.Az, long_ = dx * dx + dz * dz, t = long_ > 0f ? ((x - l.Ax) * dx + (z - l.Az) * dz) / long_ : 0f;
			t = t < 0f ? 0f : t > 1f ? 1f : t;
			dx = l.Ax + dx * t - x;
			dz = l.Az + dz * t - z;
			return dx * dx + dz * dz;
		}

		// ── One column of the air ─────────────────────────────────────

		/// <summary>Everything about a place on the map that does not change with its height.</summary>
		internal struct Post
		{
			public float X, Z;
			/// <summary>The cell it is reckoned to belong to, though it may lie a little outside of it.</summary>
			public int Cx, Cz;
			internal int Column;
			/// <summary>How far it is to the cell's four sides.</summary>
			public float N, E, S, W;
			/// <summary>How the walls wind here: east and north of where they should stand.</summary>
			public float BendX, BendZ;
			/// <summary>What is known of each open stretch of its column; laid out when it is first asked for.</summary>
			internal Laid[] Laids;
		}

		/// <summary>The same for one storey of it.</summary>
		internal struct Laid
		{
			internal bool Known;
			internal int Cell;
			public float Floor, Roof, Way, Still, Even;
		}

		internal bool Has(int cx, int cz) => Within(cx, cz) && spans[Column(cx, cz)] != null;

		/// <summary>Works out a place's column as one of a cell's own, though it may lie outside of it.</summary>
		internal void Prepare(float x, float z, int cx, int cz, out Post p)
		{
			p = default;
			p.X = x;
			p.Z = z;
			p.Cx = cx;
			p.Cz = cz;
			p.Column = Column(cx, cz);
			p.W = x - cx * Size;
			p.E = Size - p.W;
			p.S = z - cz * Size;
			p.N = Size - p.S;
			p.BendX = (SculptNoise.Flat(x * bendEvery + 3.1f, z * bendEvery + 7.7f, seed) * 2f - 1f) * bend;
			p.BendZ = (SculptNoise.Flat(x * bendEvery + 13.1f, z * bendEvery + 1.7f, seed + 1) * 2f - 1f) * bend;
			int stretches = spans[p.Column].Length;
			turn = (turn + 1) % laids.Length;
			if (laids[turn] == null || laids[turn].Length < stretches)
			{
				laids[turn] = new Laid[Math.Max(4, stretches)];
			}
			p.Laids = laids[turn];
			for (int i = 0; i < stretches; i++)
			{
				p.Laids[i].Known = false;
			}
		}

		/// <summary>Room for what is laid out at a place, used in turn: no more than so many places are ever held at once.</summary>
		private Laid[][] laids = new Laid[16][];
		private int turn;

		/// <summary>The same rock for somebody else to work with at the same time: only the notes made while reading it are its own.</summary>
		public SculptField Twin()
		{
			var twin = (SculptField)MemberwiseClone();
			twin.laids = new Laid[laids.Length][];
			twin.Collar = 0.52f;
			return twin;
		}

		private ref Laid LaidAt(in Post p, int stretch)
		{
			ref Laid at = ref p.Laids[stretch];
			if (!at.Known)
			{
				at.Known = true;
				LayOut(p.X, p.Z, p, spans[p.Column][stretch], ref at);
			}
			return ref at;
		}

		private void LayOut(float x, float z, in Post p, in Span span, ref Laid at)
		{
			int cell = Index(new Cell(p.Cx, span.Low, p.Cz));
			at.Cell = cell;
			float level = 1e6f;
			foreach (Line line in flats[cell])
			{
				level = Mathf.Min(level, Away(line, x, z));
			}
			at.Still = Plan.At(new Cell(p.Cx, span.Low, p.Cz)).Made ? 0f : SculptNoise.Smooth(0.75f, 2.3f, Mathf.Sqrt(level));
			at.Even = 1f;
			// Cut to four millimetres, so that a server and a player's machine stand on the same ground.
			float rest = Unrest(Mathf.RoundToInt(x * Units), Mathf.RoundToInt(z * Units), seed) * (1f / 65536f);
			rest *= unrest * at.Still;
			if (shores[cell].Length > 0)
			{
				float shore = 81f;
				foreach (Line line in shores[cell])
				{
					shore = Mathf.Min(shore, Away(line, x, z));
				}
				// The water's edge winds in and out of its cells' own; where they end, the ground is out of it.
				shore = Mathf.Sqrt(shore);
				float deep = span.Wet ? SculptNoise.Smooth(0.1f, 1.2f, shore - 1.5f * SculptNoise.Flat(x * 0.33f, z * 0.33f, seed + 38)) : 0f;
				float dry = SculptNoise.Smooth(3f, 1f, shore) * (1f - deep);
				rest += (Mathf.Max(rest, 0f) - rest) * dry;
				rest += ((rest * 0.35f - 0.2f) * at.Still - rest) * deep;
			}
			else if (span.Wet)
			{
				rest = (rest * 0.35f - 0.2f) * at.Still;
			}
			// Never more than a step from where the plan has it.
			at.Floor = Ground(span, x, z, p.Cx, p.Cz) + Cut(span.Use == CellUse.Step ? Mathf.Clamp(rest, -0.08f, 0.08f) : Mathf.Clamp(rest, -Deepest, Deepest));
			float way = 1e6f;
			foreach (Line line in ways[cell])
			{
				way = Mathf.Min(way, Away(line, x, z));
			}
			at.Way = WayWide - Mathf.Sqrt(way);
			if (span.Sky)
			{
				at.Roof = Far;
				return;
			}
			int storeys = span.High - span.Low + 1;
			at.Roof = span.Top - Hang(x, z, storeys);
			if (Plan.At(new Cell(p.Cx, span.Slab ? span.High + 1 : span.High, p.Cz)).Made)
			{
				// A ceiling somebody laid.
				at.Roof = span.Top;
				at.Even = 0.02f;
			}
			else if (area != null)
			{
				at.Roof = span.Slab ? Underside(x, z, p, span, at) : Vault(x, z, p, span, at);
			}
			float least = span.High * Storey + 3.3f;
			if (storeys > 1 && at.Roof < least && area == null)
			{
				// Room to step off a ledge of the highest storey.
				at.Roof += (least - at.Roof) * SculptNoise.Smooth(-0.9f, 0.2f, at.Way);
			}
			if (span.Slab)
			{
				// As thick as a net needs it to find a floor's two sides.
				at.Roof = Mathf.Min(at.Roof, (span.High + 1) * Storey - Collar - 0.1f);
			}
			foreach (int k in near[Index(new Cell(p.Cx, span.High, p.Cz))])
			{
				Mouth m = Mouths[k];
				if (m.Kind == MouthKind.Throat && m.Cell.Y == span.High)
				{
					Across(m, x, z, out float across, out float in_);
					if (Mathf.Abs(across) < Half + 0.01f)
					{
						float far = SculptNoise.Smooth(0.35f, 2f, in_);
						at.Roof = span.High * Storey + SculptLines.Roof(across) + (at.Roof - span.High * Storey - SculptLines.Roof(across)) * far;
						at.Even = Mathf.Min(at.Even, far);
					}
				}
				else if (m.Kind == MouthKind.Shaft_)
				{
					float dx = x - m.At.x, dz = z - m.At.z, far = SculptNoise.Smooth(3.3f, 4.6f, Mathf.Sqrt(dx * dx + dz * dz));
					at.Roof = Mathf.Min(at.Roof, m.At.y - 0.82f + (at.Roof - m.At.y + 0.82f) * far);
				}
			}
			if (at.Roof < at.Floor + 0.4f)
			{
				at.Roof = at.Floor + 0.4f;
			}
		}

		/// <summary>The plan's own height of the ground.</summary>
		private static float Ground(in Span span, float x, float z, int cx, int cz)
		{
			if (span.Use != CellUse.Step && span.Use != CellUse.Stair)
			{
				return span.Base;
			}
			float along = (span.Side & 1) == 0 ? z / Size - cz : x / Size - cx;
			along = Mathf.Clamp01(span.Side < 2 ? along : 1f - along);
			if (span.Use == CellUse.Step)
			{
				return span.Base + span.Rise * along;
			}
			// Under a flight, where it is not seen: the steps are pieces and lie on it.
			bool first = span.Base < span.Low * Storey + 1f;
			float up = span.Base + span.Rise * along;
			return first ? Mathf.Max(span.Low * Storey, up - 0.3f) : Mathf.Min(span.Base + span.Rise, up - 0.3f + 0.3f * SculptNoise.Smooth(0.93f, 1f, along));
		}

		/// <summary>Where a place lies before a side: to the right as seen looking out, and in from it.</summary>
		private static void Across(in Mouth m, float x, float z, out float across, out float in_)
		{
			float dx = x - m.At.x, dz = z - m.At.z;
			switch (m.Side)
			{
				case 0: across = dx; in_ = -dz; break;
				case 1: across = -dz; in_ = -dx; break;
				case 2: across = -dx; in_ = dz; break;
				default: across = dz; in_ = dx; break;
			}
		}

		// ── The number itself ─────────────────────────────────────────

		/// <summary>The span of a column a height lies in, or the nearest to it.</summary>
		private static int Pick(Span[] column, float y)
		{
			int best = 0;
			float least = float.MaxValue;
			for (int i = 0; i < column.Length; i++)
			{
				float over = y - (column[i].High + 1) * Storey, under = column[i].Base - y, off = column[i].Sky ? under : Mathf.Max(over, under);
				if (off < least)
				{
					least = off;
					best = i;
				}
				else if (under > least)
				{
					// They go up from the lowest: the rest are farther still.
					break;
				}
			}
			return best;
		}

		/// <summary>The height of the ground under, or a little over, a height at a prepared place, before rock lies up against anything.</summary>
		internal float Lies(in Post p, float y)
		{
			return LaidAt(p, Pick(spans[p.Column], y)).Floor;
		}

		/// <summary>Metres into the open at a height over a prepared place.</summary>
		internal float At(in Post p, float y)
		{
			Span[] column = spans[p.Column];
			int pick = Pick(column, y);
			Laid at = LaidAt(p, pick);
			ref Span span = ref column[pick];
			int storey = Mathf.Clamp(Mathf.FloorToInt(y / Storey), span.Low, span.High);
			var cell = new Cell(p.Cx, storey, p.Cz);
			int cellAt = Index(cell);
			ref CellState state = ref Plan.At(cell);
			int[] mouths = near[cellAt];

			// Walls. How far each closed side's rock stands in, and a ledge's.
			float walls = Far, ledges = Far, open = Far;
			float over = y - at.Floor, here = Ground(span, p.X, p.Z, p.Cx, p.Cz);
			float lean = Lean(p.X, y, p.Z, over, span.Sky);
			Rock rock = default;
			float keep = Far;
			bool cut = false;
			int shut = 0;
			for (int side = 0; side < 4; side++)
			{
				float e = side == 0 ? p.N : side == 1 ? p.E : side == 2 ? p.S : p.W;
				if (e > 4.6f)
				{
					continue;
				}
				EdgeKind kind = state[side];
				int nx = p.Cx + Sides.X[side], nz = p.Cz + Sides.Z[side];
				bool closed = Closed(kind);
				Span[] beside = Within(nx, nz) ? spans[Column(nx, nz)] : null;
				float brink = 0f;
				bool ledge = false;
				if (beside != null)
				{
					// The floor beside it, if that is what ends the wall.
					Span next = beside[Pick(beside, y)];
					float nextFloor = next.Use == CellUse.Step || next.Use == CellUse.Stair ? Ground(next, p.X, p.Z, nx, nz) : next.Base;
					// Under a floor a storey up there is only the rock it lies on: a short flight may end there.
					bool lies = !closed || kind == EdgeKind.Wall && next.Low > storey && span.Use == CellUse.Step;
					if (lies && (closed || nextFloor > here + 0.3f))
					{
						ledge = true;
						brink = nextFloor;
					}
					if (lies && !next.Sky && !closed && y > next.Top - 0.4f - Storey * 0.12f && next.Top < span.Top - 1f)
					{
						// The roof over there is lower.
						float hang = y - (next.Top - 0.35f), in_ = e - 0.04f - (0.21f + lean * 0.4f) * SculptNoise.Smooth(0.3f, -0.9f, at.Way);
						open = Mathf.Min(open, hang >= 0f ? in_ : in_ <= 0f ? -hang : Mathf.Sqrt(in_ * in_ + hang * hang));
					}
				}
				else if (!closed && !Owns(new Cell(nx, storey, nz)) && Plan[new Cell(nx, storey, nz)].Use != CellUse.Empty)
				{
					// Another kit's part of the same corridor, or another corridor.
					continue;
				}
				else if (!closed)
				{
					closed = true;
				}
				if (ledge)
				{
					float out_ = e - (state.Made ? MadeEdge : Brow(p, at.Way, y, brink - here, brink)), high = y - brink;
					ledges = Mathf.Min(ledges, high < 0f ? out_ < 0f ? Mathf.Max(out_, high) : out_ : out_ <= 0f ? high : Mathf.Sqrt(out_ * out_ + high * high));
					continue;
				}
				if (!closed)
				{
					continue;
				}
				if (!cut)
				{
					cut = true;
					rock = Cut(p, y, over, span.Sky);
				}
				shut |= 1 << side;
				if (state.Made)
				{
					// Dressed stone: as straight as the plan has it.
					walls = Mathf.Min(walls, e - MadeOut);
					continue;
				}
				bool thin = Owns(new Cell(nx, storey, nz));
				float deep = Deep(p, rock, Sides.X[side], Sides.Z[side], over, lean, thin);
				if (Ends(cell, side, side + 1 & 3) && Ends(cell, side, side + 3 & 3))
				{
					// A pillar as wide as the cell: round, and not a box.
					float along = (side & 1) == 0 ? (p.W - p.E) * 0.5f : (p.S - p.N) * 0.5f;
					deep += 0.6f * (1f - along * along / (Half * Half));
				}
				if (deep > 0.2f)
				{
					// Under an edge one steps off there is no shelf to land on.
					deep += (0.2f - deep) * SculptNoise.Smooth(-0.2f, 0.6f, at.Way);
				}
				float under = (storey + 1) * Storey - y;
				var above = new Cell(nx, storey + 1, nz);
				if (under < 1.8f && !span.Sky && Owns(above) && Plan[above][side + 2 & 3] == EdgeKind.Ledge)
				{
					// The rock right under a brink ends in it, and not in a shelf before it.
					deep = Mathf.Min(deep, 0.04f + 1.6f * SculptNoise.Smooth(0.3f, 1.8f, under));
				}
				float crest = Far;
				// At a way through, the depth its frame and what hangs beside it need.
				foreach (int k in mouths)
				{
					Mouth m = Mouths[k];
					if (m.Side != side || m.Cell.Y != storey || Mathf.Abs(e - Before(m, p)) > 0.01f)
					{
						continue;
					}
					Across(m, p.X, p.Z, out float across, out _);
					float wide = m.Kind == MouthKind.Arch ? 1.95f : m.Kind == MouthKind.Door ? 2.05f : Half + 0.1f, off = SculptNoise.Smooth(wide, wide + 1.3f, Mathf.Abs(across));
					deep = Collar + (deep - Collar) * off;
					// And a whole storey of rock over it.
					crest = Mathf.Min(crest, 0.2f + 2f * Mathf.Max(0f, Mathf.Abs(across) - Half - 0.2f));
					if (Mathf.Abs(across) < Half + 0.8f)
					{
						// So that there is rock all round it for the net to find.
						deep = Mathf.Max(deep, Collar - 0.1f);
					}
				}
				if (span.Sky && thin)
				{
					// No fence, but a ridge with ground on both sides.
					deep = Mathf.Max(deep, 1.3f);
				}
				if (span.Sky)
				{
					// Under the sky the rock has a top. On the cell's side it is where the land outside begins.
					float top = (span.High + 1) * Storey - 0.12f - Mathf.Min(Crest(p, side, e), crest), high = y - top, out_ = e - deep;
					walls = Mathf.Min(walls, SculptNoise.Most(out_, high, crest < 1f ? 0.4f : 1.8f));
					continue;
				}
				walls = SculptNoise.Least(walls, e - deep, round);
			}
			if (lows[cellAt].Length > 0)
			{
				// Cover: a rib of rock, or a bank, one looks over.
				float beside = 81f;
				foreach (Line line in lows[cellAt])
				{
					beside = Mathf.Min(beside, Away(line, p.X, p.Z));
				}
				if (beside < 4f)
				{
					float wide = 0.8f + 0.3f * SculptNoise.Flat(p.X * 0.6f, p.Z * 0.6f, seed + 39), tall = 0.85f + 0.4f * SculptNoise.Flat(p.X * 0.45f, p.Z * 0.45f, seed + 40);
					ledges = Mathf.Min(ledges, SculptNoise.Most(Mathf.Sqrt(beside) - wide, over - tall, 0.3f));
				}
			}
			// Corners of rock that stand into it.
			for (int side = 0; side < 4; side++)
			{
				int turn = side + 1 & 3;
				if ((shut & (1 << side | 1 << turn)) != 0)
				{
					continue;
				}
				float a = side == 0 ? p.N : side == 1 ? p.E : side == 2 ? p.S : p.W, b = turn == 0 ? p.N : turn == 1 ? p.E : turn == 2 ? p.S : p.W;
				if (a > 3.4f || b > 3.4f)
				{
					continue;
				}
				Corner(p, span, cell, side, turn, a, b, y, over, lean, at.Way, ref walls, ref ledges);
			}
			if (state.Cut != CellCut.None)
			{
				if (!cut)
				{
					rock = Cut(p, y, over, span.Sky);
				}
				float slant = Slant(p, cell, state.Cut) - (0.22f + 0.6f * lean + rock.Out * 0.55f);
				if (span.Sky)
				{
					float high = y - ((span.High + 1) * Storey - 0.12f - Crest(p, 0, Mathf.Min(Mathf.Min(p.N, p.S), Mathf.Min(p.E, p.W))));
					walls = Mathf.Min(walls, SculptNoise.Most(slant, high, 1.8f));
				}
				else
				{
					walls = SculptNoise.Least(walls, slant, round * 0.6f);
				}
			}
			// Together with the roof, and the way through both kept free.
			float air = SculptNoise.Least(SculptNoise.Least(walls, open, 0.5f), at.Roof - y, vault * at.Even);
			float way = Mathf.Min(at.Way, WayHigh - over);
			float before = Far;
			foreach (int k in mouths)
			{
				Mouth m = Mouths[k];
				if (m.Side < 0 || m.Cell.Y != storey && !(m.Kind == MouthKind.Outlook))
				{
					continue;
				}
				Across(m, p.X, p.Z, out float across, out float in_);
				float beside = Mathf.Abs(across) - Half;
				if (beside < 0.6f)
				{
					before = Mathf.Min(before, in_);
				}
				if (m.Kind == MouthKind.Throat && m.Cell == cell)
				{
					// Between two of them in sides that meet stands a corner of rock.
					keep = Mathf.Min(keep, Mathf.Max(Half - Collar + 0.1f - Mathf.Abs(across), in_ - Collar + 0.1f));
				}
				if (beside > 0f && m.Kind != MouthKind.Outlook && !Joined(m, across))
				{
					// A pillar on the corner of the mouth's cell: nothing beside it may open into its plane.
					keep = Mathf.Min(keep, Mathf.Max(beside - 0.7f, Mathf.Max(in_ - Collar + 0.1f, -0.4f - in_)));
				}
			}
			if (way > -0.6f)
			{
				// Near a way through it is that which says how wide and high.
				way -= 1.6f * (1f - SculptNoise.Smooth(0.4f, 0.9f, before));
				air = SculptNoise.Most(air, way, 0.5f);
			}
			foreach (int k in mouths)
			{
				Mouth m = Mouths[k];
				if (m.Side >= 0 && m.Cell.Y == storey)
				{
					air = Mathf.Max(air, Through(m, p, y));
				}
			}
			air = Mathf.Min(air, keep);
			// On the ground.
			float ground = SculptNoise.Least(ledges, over, 0.3f * at.Still);
			float number = SculptNoise.Least(air, ground, bank * at.Still * at.Even * (1f - 0.85f * SculptNoise.Smooth(0f, 1.1f, at.Way)));
			foreach (int k in mouths)
			{
				Mouth m = Mouths[k];
				if (m.Side < 0)
				{
					float dx = p.X - m.At.x, dz = p.Z - m.At.z, up = y - m.At.y;
					float shaft = (Collar > 0.6f ? 1.92f : 2.05f) - Mathf.Sqrt(dx * dx + dz * dz);
					// Through the storey's thickness, and a little into both rooms.
					shaft = Mathf.Min(shaft, Mathf.Min(0.6f - up, up + 1.4f));
					number = Mathf.Max(number, shaft);
				}
			}
			return number;
		}

		/// <summary>Whether there is another way out in the same line right beside one: they share the rock between them.</summary>
		private bool Joined(in Mouth m, float across)
		{
			Cell next = m.Cell.Step(across > 0f ? m.Side + 1 & 3 : m.Side + 3 & 3);
			return Owns(next) && Way(Plan[next][m.Side]);
		}

		private static float Before(in Mouth m, in Post p)
		{
			Across(m, p.X, p.Z, out _, out float in_);
			return in_;
		}

		/// <summary>The hollow of a way through a wall, and of its flare into the room.</summary>
		private float Through(in Mouth m, in Post p, float y)
		{
			Across(m, p.X, p.Z, out float across, out float in_);
			float up = y - m.At.y, out_ = Mathf.Abs(across), free;
			if (m.Kind == MouthKind.Outlook)
			{
				// Smaller on a coarse net, so that a way through the next side keeps its own rock.
				free = Mathf.Min(Mathf.Min(across + m.Left, m.Right - across), m.High - up) - Mathf.Max(0f, Collar - 0.1f - Jamb);
				return Mathf.Min(free, 1.6f - in_);
			}
			if (m.Kind == MouthKind.Throat)
			{
				return Mathf.Min(Mathf.Min(1.45f - out_, 3.2f - up), 1.6f - in_);
			}
			bool arch = m.Kind == MouthKind.Arch;
			float half = arch ? DungeonMesher.ArchHalfWidth : DungeonMesher.DoorHalfWidth, spring = arch ? DungeonMesher.ArchSpring : DungeonMesher.DoorSpring, rise = arch ? DungeonMesher.ArchRise : DungeonMesher.DoorRise;
			float flare = in_ > 0.32f ? 0.5f * (in_ - 0.32f) : 0f;
			// Not as wide as to come through the next side.
			flare = Mathf.Min(flare, 1.8f - half);
			free = Mathf.Min(half + flare - out_, SculptLines.Arch(out_, half + flare, spring, rise + flare * 0.4f) - up) + 0.04f;
			return Mathf.Min(free, 1.5f * (2.2f - in_));
		}

		/// <summary>What stands on the corner between two sides that are both open: rock, or a higher floor.</summary>
		private void Corner(in Post p, in Span span, Cell cell, int side, int turn, float a, float b, float y, float over, float lean, float down, ref float walls, ref float ledges)
		{
			Cell one = cell.Step(side), other = cell.Step(turn), far = one.Step(turn);
			bool closed = Owns(one) && Closed(Plan[one][turn]) || Owns(other) && Closed(Plan[other][side]);
			Span[] column = Within(far.X, far.Z) ? spans[Column(far.X, far.Z)] : null;
			float brink = 0f, here = Ground(span, p.X, p.Z, p.Cx, p.Cz);
			bool ledge = false;
			if (column != null)
			{
				Span next = column[Pick(column, y)];
				float floor = Ground(next, p.X, p.Z, far.X, far.Z);
				ledge = floor > here + 0.3f && (!closed || y > floor - 0.01f || next.Low > span.Low);
				brink = floor;
				if (!ledge && !closed)
				{
					return;
				}
			}
			if (ledge)
			{
				float high = y - brink, brow = Plan.At(cell).Made ? MadeEdge : Brow(p, down, y, brink - here, brink), da = Mathf.Max(0f, a - brow), db = Mathf.Max(0f, b - brow), out_ = Mathf.Sqrt(da * da + db * db);
				if (out_ <= 0f)
				{
					out_ = Mathf.Max(a - brow, b - brow);
				}
				ledges = Mathf.Min(ledges, high < 0f ? out_ < 0f ? Mathf.Max(out_, high) : out_ : out_ <= 0f ? high : Mathf.Sqrt(out_ * out_ + high * high));
				return;
			}
			if (span.Sky && column == null)
			{
				float at = Mathf.Sqrt(a * a + b * b) - (0.5f + 0.5f * lean), high = y - ((span.High + 1) * Storey - 0.12f - Crest(p, side, Mathf.Min(a, b)));
				walls = Mathf.Min(walls, SculptNoise.Most(at, high, 1.2f));
				return;
			}
			if (Plan.At(cell).Made)
			{
				float da = Mathf.Max(0f, a - MadeOut), db = Mathf.Max(0f, b - MadeOut), away_ = Mathf.Sqrt(da * da + db * db);
				walls = Mathf.Min(walls, away_ > 0f ? away_ : Mathf.Max(a, b) - MadeOut);
				return;
			}
			Rock rock = Cut(p, y, over, span.Sky);
			// The same depth as the walls that end there, wherever one looks at it from: it goes round the corner without a step.
			float away = Mathf.Sqrt(a * a + b * b) + 1e-4f, east = (Sides.X[side] * a + Sides.X[turn] * b) / away, north = (Sides.Z[side] * a + Sides.Z[turn] * b) / away;
			walls = SculptNoise.Least(walls, away - Deep(p, rock, east, north, over, lean, closed && column != null), 0.4f);
		}

		/// <summary>How far it is to the wall that cuts a cell's corner off, or to a round one.</summary>
		private float Slant(in Post p, Cell c, CellCut cut)
		{
			if (cut != CellCut.Arc)
			{
				float a = cut == CellCut.NorthEast || cut == CellCut.SouthEast ? p.E : p.W, b = cut == CellCut.NorthEast || cut == CellCut.NorthWest ? p.N : p.S;
				return (a + b - Size) * 0.70710678f;
			}
			foreach (DungeonArc arc in Plan.Arcs)
			{
				int alongX = Math.Abs(c.X - arc.Inner.X), alongZ = Math.Abs(c.Z - arc.Inner.Z);
				if (c.Y < arc.Inner.Y || c.Y >= arc.Inner.Y + arc.Storeys || alongX >= arc.Radius || alongZ >= arc.Radius || !(arc.At(alongX, alongZ) is Cell at && at.X == c.X && at.Z == c.Z))
				{
					continue;
				}
				bool east = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast, north = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest;
				float dx = p.X - (arc.Inner.X + (east ? 0 : 1)) * Size, dz = p.Z - (arc.Inner.Z + (north ? 0 : 1)) * Size;
				return arc.Radius * Size - Mathf.Sqrt(dx * dx + dz * dz);
			}
			return Far;
		}

		// ── For whoever stands something on it ────────────────────────

		/// <summary>The height of the ground in a cell's storey, by the plan and the unrest of the skin: what a chest or a statue stands on.</summary>
		public float FloorAt(Cell c, float x, float z)
		{
			if (!Owns(c))
			{
				return c.Y * Storey;
			}
			Prepare(x, z, c.X, c.Z, out Post p);
			for (int i = 0; i < spans[p.Column].Length; i++)
			{
				Laid at = LaidAt(p, i);
				Span span = spans[p.Column][i];
				if (c.Y >= span.Low && c.Y <= span.High)
				{
					float y = at.Floor;
					// Rock lies up against the walls.
					for (int k = 0; k < 12 && At(p, y + 0.02f) < 0f; k++)
					{
						y += 0.1f;
					}
					return Even(y);
				}
			}
			return c.Y * Storey;
		}

		/// <summary>
		/// How far in from a cell's side the rock's face is at a height over the plan's floor, <paramref name="along"/> metres to the
		/// right of the side's middle when looking out: where a torch hangs, and where furniture may start.
		/// </summary>
		public float WallAt(Cell c, int side, float along, float height)
		{
			if (!Owns(c))
			{
				return DungeonMesher.MountDepth(SpaceForm.Cave);
			}
			CellState s = Plan[c];
			Vector3 at = DungeonPlan.World(c) + Sides.Out(side) * Half + Sides.Right(side) * along;
			float y = c.Y * Storey + s.Rise * DungeonPlan.Quarter + height, last = 0f, before = 0f;
			for (float in_ = 0.06f; in_ < Size - 0.05f; in_ += 0.12f)
			{
				Vector3 q = at - Sides.Out(side) * in_;
				Prepare(q.x, q.z, c.X, c.Z, out Post p);
				float number = At(p, y);
				if (number > 0f)
				{
					return Even(last < 0f ? before + (in_ - before) * (-last / (number - last)) : in_);
				}
				last = number;
				before = in_;
			}
			return Half;
		}

		/// <summary>Cut to whole sixty-fourths, so a server and a browser that disagree in the last bit put things in the same place.</summary>
		private static float Even(float v) => Mathf.Floor(v * 64f + 0.5f) / 64f;
	}
}
