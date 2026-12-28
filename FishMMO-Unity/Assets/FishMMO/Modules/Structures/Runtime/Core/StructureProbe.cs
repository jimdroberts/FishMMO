using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Pieces as a player's body finds them: what it stands on, what it bumps into, where it can walk, what hangs on
	/// nothing, and where daylight comes in.
	/// </summary>
	internal sealed class StructureProbe
	{
		/// <summary>The grid the body is walked on.</summary>
		public const float Step = 0.2f;

		/// <summary>The body: a little wider than the usual player's capsule, and taller than the largest's.</summary>
		public const float Radius = 0.31f, Tall = 2.15f, StepUp = 0.25f;

		/// <summary>Where the largest player has room to spare.</summary>
		private const float Roomy = 0.38f;

		/// <summary>How far the body may step down.</summary>
		private const float StepDown = 0.45f;

		/// <summary>How far from an edge it keeps.</summary>
		private const float Ledge = 0.14f;

		private struct Solid
		{
			public SolidBox Box;
			public Rotation Turn;
			public StructurePiece Piece;
			public Vector3 Low, High;

			/// <summary>True when its sides run along the building's axes.</summary>
			public bool Square;
		}

		/// <summary>A place the body can stand.</summary>
		public struct Spot
		{
			public Vector3 At;

			/// <summary>True when the body can walk from here back to where it came in.</summary>
			public bool Returns;
		}

		private readonly IList<StructurePiece> pieces;
		private readonly Func<StructurePiece, PieceModel> models;
		private readonly int still;
		private readonly List<Solid> solids = new List<Solid>();
		private readonly Dictionary<(int, int), List<int>> near = new Dictionary<(int, int), List<int>>();

		/// <summary>The height of bare ground at a point: −∞ where there is none.</summary>
		private readonly Func<float, float, float> land;

		private readonly List<StructureMotor.Block> blocks = new List<StructureMotor.Block>();
		private StructureMotor motor;

		/// <summary>A player's own body among the same solids.</summary>
		public StructureMotor Motor => motor ??= new StructureMotor(blocks, near, land);

		public readonly List<Spot> Walked = new List<Spot>();
		private readonly Dictionary<(int, int), List<int>> walkedAt = new Dictionary<(int, int), List<int>>();

		/// <param name="still">How many of the pieces, from the first, stop a body. What moves is only there to look at.</param>
		public StructureProbe(IList<StructurePiece> pieces, Func<StructurePiece, PieceModel> models, Func<float, float, float> land, int still = int.MaxValue)
		{
			this.still = Math.Min(still, pieces.Count);
			this.pieces = pieces;
			this.models = models;
			this.land = land;
			Gather();
		}

		/// <summary>True for leaves that swing out of the way.</summary>
		public static bool IsDoorLeaf(PieceRole role) => role == PieceRole.DoorLeaf || role == PieceRole.InnerDoorLeaf || role == PieceRole.WideDoorLeaf;

		private static int Bin(float v) => (int)Math.Floor(v);

		/// <summary>The box round a placed piece.</summary>
		public static void Bounds(PieceModel model, StructurePiece piece, out Vector3 low, out Vector3 high)
		{
			low = new Vector3(1e9f, 1e9f, 1e9f);
			high = low * -1f;
			model.Extent(out Vector3 a, out Vector3 b);
			for (int i = 0; i < 8; i++)
			{
				Vector3 p = piece.ToBuilding(new Vector3((i & 1) == 0 ? a.x : b.x, (i & 2) == 0 ? a.y : b.y, (i & 4) == 0 ? a.z : b.z));
				low = Vector3.Min(low, p);
				high = Vector3.Max(high, p);
			}
		}

		/// <summary>The box round everything there is to see.</summary>
		public void Size(out Vector3 low, out Vector3 high)
		{
			low = new Vector3(1e9f, 1e9f, 1e9f);
			high = low * -1f;
			foreach (StructurePiece piece in pieces)
			{
				PieceModel model = models(piece);
				if (model == null || model.Empty) continue;
				Bounds(model, piece, out Vector3 a, out Vector3 b);
				low = Vector3.Min(low, a);
				high = Vector3.Max(high, b);
			}
		}

		// ── The body on the solids ──

		private void Gather()
		{
			for (int k = 0; k < still; k++)
			{
				StructurePiece piece = pieces[k];
				PieceModel model = IsDoorLeaf(piece.Role) ? null : models(piece);
				if (model == null) continue;
				float quarter = piece.Yaw / 90f;
				bool square = Math.Abs(quarter - (float)Math.Round(quarter)) < 1e-4f;
				foreach (SolidBox box in model.Solids)
				{
					var solid = new Solid { Box = box, Turn = box.Turn, Piece = piece, Square = square && box.Upright, Low = new Vector3(1e9f, 1e9f, 1e9f), High = new Vector3(-1e9f, -1e9f, -1e9f) };
					Vector3 h = box.Size * 0.5f;
					for (int i = 0; i < 8; i++)
					{
						Vector3 p = piece.ToBuilding(box.Centre + solid.Turn.Apply(new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
						solid.Low = Vector3.Min(solid.Low, p);
						solid.High = Vector3.Max(solid.High, p);
					}
					int index = solids.Count;
					solids.Add(solid);
					blocks.Add(Stood(piece, box, solid));
					for (int x = Bin(solid.Low.x - 0.5f); x <= Bin(solid.High.x + 0.5f); x++)
					{
						for (int z = Bin(solid.Low.z - 0.5f); z <= Bin(solid.High.z + 0.5f); z++)
						{
							if (!near.TryGetValue((x, z), out List<int> list)) near[(x, z)] = list = new List<int>();
							list.Add(index);
						}
					}
				}
			}
		}

		/// <summary>The box as the engine stands it: a stretched piece's leaning box keeps its right angles.</summary>
		private static StructureMotor.Block Stood(StructurePiece piece, SolidBox box, in Solid solid)
		{
			Rotation turn = solid.Turn;
			Vector3 Out(Vector3 v) => StructureMath.Turn(Vector3.Scale(turn.Apply(v), piece.Scale), piece.Yaw);
			Vector3 x = Out(new Vector3(box.Size.x, 0f, 0f)), y = Out(new Vector3(0f, box.Size.y, 0f)), z = Out(new Vector3(0f, 0f, box.Size.z));
			Vector3 forward = StructureMath.Unit(z), right = StructureMath.Unit(Vector3.Cross(y, z));
			return new StructureMotor.Block
			{
				Centre = piece.ToBuilding(box.Centre), Half = new Vector3(StructureMath.Length(x), StructureMath.Length(y), StructureMath.Length(z)) * 0.5f,
				Low = solid.Low, High = solid.High, Turn = new Rotation(right, Vector3.Cross(forward, right), forward),
			};
		}

		/// <summary>A point of the building in a box's own space, scaled lengths and all.</summary>
		private static Vector3 Into(in Solid solid, Vector3 p)
		{
			Vector3 v = StructureMath.Turn(p - solid.Piece.Position, -solid.Piece.Yaw);
			v = new Vector3(v.x / solid.Piece.Scale.x, v.y / solid.Piece.Scale.y, v.z / solid.Piece.Scale.z) - solid.Box.Centre;
			return solid.Turn.Undo(v);
		}

		/// <summary>Where a line straight down first meets a box: its top there, or −∞ beside it.</summary>
		private static float Top(in Solid s, float x, float z)
		{
			if (s.Square) return s.High.y;
			Vector3 a = Into(s, new Vector3(x, 0f, z)), d = Into(s, new Vector3(x, 1f, z)) - a, h = s.Box.Size * 0.5f;
			float low = float.NegativeInfinity, high = float.PositiveInfinity;
			for (int axis = 0; axis < 3; axis++)
			{
				if (Math.Abs(d[axis]) < 1e-5f)
				{
					if (Math.Abs(a[axis]) > h[axis] + 1e-3f) return float.NegativeInfinity;
					continue;
				}
				float t0 = (-h[axis] - a[axis]) / d[axis], t1 = (h[axis] - a[axis]) / d[axis];
				low = Math.Max(low, Math.Min(t0, t1));
				high = Math.Min(high, Math.Max(t0, t1));
			}
			return high < low - 1e-3f ? float.NegativeInfinity : high;
		}

		/// <summary>The highest thing to stand on at a point, no higher than <paramref name="ceiling"/>.</summary>
		public float Ground(float x, float z, float ceiling)
		{
			float best = land(x, z);
			if (best > ceiling) best = float.NegativeInfinity;
			if (!near.TryGetValue((Bin(x), Bin(z)), out List<int> list)) return best;
			foreach (int i in list)
			{
				Solid s = solids[i];
				// Two floors that meet leave no gap, whatever the last digit of their measures says.
				if (x < s.Low.x - 0.001f || x > s.High.x + 0.001f || z < s.Low.z - 0.001f || z > s.High.z + 0.001f || s.Low.y > ceiling) continue;
				float top = Top(s, x, z);
				if (top <= ceiling && top > best) best = top;
			}
			return best;
		}

		/// <summary>True when a body standing at a height touches nothing.</summary>
		public bool Fits(float x, float z, float y, float radius = Radius)
		{
			if (!near.TryGetValue((Bin(x), Bin(z)), out List<int> list)) return true;
			foreach (int i in list)
			{
				Solid s = solids[i];
				if (s.High.y < y + 0.26f || s.Low.y > y + Tall || x < s.Low.x - radius || x > s.High.x + radius || z < s.Low.z - radius || z > s.High.z + radius) continue;
				for (float h = 0.44f; h <= Tall - radius + 0.05f; h += 0.2f)
				{
					Vector3 p = Into(s, new Vector3(x, y + h, z));
					Vector3 half = s.Box.Size * 0.5f, scale = s.Piece.Scale;
					// A turned box in a stretched piece is a rare thing: its lengths are taken as if the stretch came first.
					float dx = Math.Max(0f, Math.Abs(p.x) - half.x) * scale.x, dy = Math.Max(0f, Math.Abs(p.y) - half.y) * scale.y, dz = Math.Max(0f, Math.Abs(p.z) - half.z) * scale.z;
					if (dx * dx + dy * dy + dz * dz < radius * radius) return false;
				}
			}
			return true;
		}

		/// <summary>True when a spot is no ledge: the ground goes on for a hand's length each way, and nobody slips off.</summary>
		private bool Firm(float x, float z, float y)
		{
			for (int i = 0; i < 4; i++)
			{
				if (Ground(x + (i == 0 ? Ledge : i == 1 ? -Ledge : 0f), z + (i == 2 ? Ledge : i == 3 ? -Ledge : 0f), y + 0.3f) < y - StepDown) return false;
			}
			return true;
		}

		/// <summary>From where each spot can be stepped on, and the spots people arrive at.</summary>
		private readonly List<List<int>> back = new List<List<int>>();
		private readonly List<int> starts = new List<int>();

		/// <summary>Walks everywhere a body gets to from the places given, inside a rectangle.</summary>
		/// <returns>False when it cannot even stand at any of them.</returns>
		public bool Walk(IEnumerable<Vector3> from, float x0, float z0, float x1, float z1)
		{
			var numbers = new Dictionary<(int, int, int), int>();
			back.Clear();
			starts.Clear();
			before = beforeRoomy = null;
			var open = new Queue<int>();
			int Visit(int x, int z, float height)
			{
				float px = x * Step, pz = z * Step;
				if (px < x0 || px > x1 || pz < z0 || pz > z1) return -1;
				float y = Ground(px, pz, height + StepUp);
				if (y < height - StepDown) return -1;
				int level = (int)Math.Round(y * 10f);
				if (numbers.TryGetValue((x, z, level), out int known)) return known;
				if (!Fits(px, pz, y) || !Firm(px, pz, y)) return -1;
				int number = Walked.Count;
				numbers[(x, z, level)] = number;
				Walked.Add(new Spot { At = new Vector3(px, y, pz) });
				back.Add(new List<int>(4));
				if (!walkedAt.TryGetValue((Bin(px), Bin(pz)), out List<int> list)) walkedAt[(Bin(px), Bin(pz))] = list = new List<int>();
				list.Add(number);
				open.Enqueue(number);
				return number;
			}
			foreach (Vector3 at in from)
			{
				int start = Visit((int)Math.Round(at.x / Step), (int)Math.Round(at.z / Step), at.y);
				if (start >= 0) starts.Add(start);
			}
			while (open.Count > 0)
			{
				int here = open.Dequeue();
				Vector3 at = Walked[here].At;
				int x = (int)Math.Round(at.x / Step), z = (int)Math.Round(at.z / Step);
				for (int dx = -1; dx <= 1; dx++)
				{
					for (int dz = -1; dz <= 1; dz++)
					{
						if (dx == 0 && dz == 0) continue;
						// Half a step first: a body climbs one stair after another, and squeezes past no corner.
						float mx = at.x + dx * Step * 0.5f, mz = at.z + dz * Step * 0.5f, height = Ground(mx, mz, at.y + StepUp);
						if (height < at.y - StepDown || dx != 0 && dz != 0 && !Fits(mx, mz, height)) continue;
						int next = Visit(x + dx, z + dz, height);
						if (next >= 0) back[next].Add(here);
					}
				}
			}
			foreach (int start in starts) Return(start);
			while (open.Count > 0)
			{
				foreach (int before in back[open.Dequeue()]) Return(before);
			}
			void Return(int spot)
			{
				if (Walked[spot].Returns) return;
				Walked[spot] = new Spot { At = Walked[spot].At, Returns = true };
				open.Enqueue(spot);
			}
			return starts.Count > 0;
		}

		/// <summary>The walked spot nearest a point, within an arm's reach and at its height.</summary>
		/// <returns>0 nobody gets there, 1 there but not back, 2 there and back.</returns>
		public int Reached(Vector3 feet, float reach = 0.6f, float height = 0.3f)
		{
			int best = 0;
			for (int x = Bin(feet.x - reach); x <= Bin(feet.x + reach); x++)
			{
				for (int z = Bin(feet.z - reach); z <= Bin(feet.z + reach); z++)
				{
					if (!walkedAt.TryGetValue((x, z), out List<int> list)) continue;
					foreach (int i in list)
					{
						Vector3 gap = Walked[i].At - feet;
						if (Math.Abs(gap.y) > height || gap.x * gap.x + gap.z * gap.z > reach * reach) continue;
						if (Walked[i].Returns) return 2;
						best = 1;
					}
				}
			}
			return best;
		}

		// ── Ways ──

		private int[] before, beforeRoomy;

		/// <summary>
		/// The shortest way over the grid from the street to the spot nearest a place. It hugs every corner, wall and edge it
		/// passes, so whoever gets through that way gets through any other. Empty when nobody gets there.
		/// </summary>
		/// <param name="roomy">True for a way that keeps off walls and corners wherever there is room, as a large body does.</param>
		public void Way(Vector3 feet, float reach, float height, List<Vector3> way, bool roomy = false)
		{
			way.Clear();
			int[] before = roomy ? beforeRoomy ??= Spread(true) : this.before ??= Spread(false);
			int goal = -1;
			float best = reach * reach;
			for (int x = Bin(feet.x - reach); x <= Bin(feet.x + reach); x++)
			{
				for (int z = Bin(feet.z - reach); z <= Bin(feet.z + reach); z++)
				{
					if (!walkedAt.TryGetValue((x, z), out List<int> list)) continue;
					foreach (int i in list)
					{
						Vector3 gap = Walked[i].At - feet;
						float away = gap.x * gap.x + gap.z * gap.z;
						if (before[i] == -2 || Math.Abs(gap.y) > height || away > best) continue;
						best = away;
						goal = i;
					}
				}
			}
			for (int i = goal; i >= 0; i = before[i]) way.Add(Walked[i].At);
			way.Reverse();
		}

		/// <summary>For every spot the one before it, −1 at the street and −2 where only a slanting step leads.</summary>
		private int[] Spread(bool roomy)
		{
			// A narrow step counts for six: the way goes round by the open floor when that is not much further.
			const int narrow = 6;
			var from = new int[Walked.Count];
			var far = new int[Walked.Count];
			var open = new Queue<int>[narrow + 1];
			for (int i = 0; i <= narrow; i++) open[i] = new Queue<int>();
			for (int i = 0; i < from.Length; i++)
			{
				from[i] = -2;
				far[i] = int.MaxValue;
			}
			foreach (int start in starts)
			{
				if (from[start] == -1) continue;
				from[start] = -1;
				far[start] = 0;
				open[0].Enqueue(start);
			}
			for (int away = 0, empty = 0; empty <= narrow; away++)
			{
				Queue<int> now = open[away % (narrow + 1)];
				empty = now.Count > 0 ? 0 : empty + 1;
				while (now.Count > 0) Leave(now.Dequeue(), away);
			}
			return from;

			void Leave(int here, int away)
			{
				if (far[here] != away) return;
				Vector3 at = Walked[here].At;
				for (int side = 0; side < 4; side++)
				{
					float x = at.x + (side == 0 ? Step : side == 1 ? -Step : 0f), z = at.z + (side == 2 ? Step : side == 3 ? -Step : 0f);
					if (!walkedAt.TryGetValue((Bin(x), Bin(z)), out List<int> list)) continue;
					foreach (int next in list)
					{
						Vector3 to = Walked[next].At;
						if (far[next] <= away + 1 || Math.Abs(to.x - x) > 0.01f || Math.Abs(to.z - z) > 0.01f || Math.Abs(to.y - at.y) > 0.26f) continue;
						int reached = away + (!roomy || Fits(to.x, to.z, to.y, Roomy) ? 1 : narrow);
						if (reached >= far[next]) continue;
						far[next] = reached;
						from[next] = here;
						open[reached % (narrow + 1)].Enqueue(next);
					}
				}
			}
		}

		/// <summary>
		/// Finds what looks solid and is not: stone, timber or metal between two places a player walks across. Whoever sees a
		/// rail leans on it.
		/// </summary>
		/// <param name="found">Told the piece's number and where it was walked through.</param>
		public void Ghosts(Action<int, Vector3> found)
		{
			if (Walked.Count == 0) return;
			var hard = new TriangleSoup();
			for (int i = 0; i < still; i++)
			{
				PieceModel model = IsDoorLeaf(pieces[i].Role) ? null : models(pieces[i]);
				if (model != null) hard.Add(model, pieces[i], i, Hard);
			}
			hard.Sort();
			foreach (Spot spot in Walked)
			{
				Vector3 at = spot.At;
				for (int side = 0; side < 2; side++)
				{
					float x = at.x + (side == 0 ? Step : 0f), z = at.z + (side == 1 ? Step : 0f);
					if (!walkedAt.TryGetValue((Bin(x), Bin(z)), out List<int> list)) continue;
					foreach (int next in list)
					{
						Vector3 to = Walked[next].At;
						if (Math.Abs(to.x - x) > 0.01f || Math.Abs(to.z - z) > 0.01f || Math.Abs(to.y - at.y) > 0.3f) continue;
						// At the hip and at the chest.
						for (float up = 0.65f; up < 1.3f; up += 0.45f)
						{
							Vector3 from = at + new Vector3(0f, up, 0f), along = to - at;
							float length = StructureMath.Length(along);
							int hit = hard.Cast(from, along * (1f / length), length, false, out float away);
							if (hit >= 0) found(hit, from + along * (away / length));
						}
					}
				}
			}
		}

		/// <summary>False for what gives way: cloth, leaves, straw, snow, and the small things on shelves.</summary>
		private static bool Hard(Surface surface)
		{
			switch (surface)
			{
				case Surface.Props:
				case Surface.Thatch:
				case Surface.Reed:
				case Surface.Palm:
				case Surface.Hay:
				case Surface.Leaves:
				case Surface.Moss:
				case Surface.Cloth:
				case Surface.ClothTrim:
				case Surface.Canvas:
				case Surface.Hide:
				case Surface.Rope:
				case Surface.Snow:
				case Surface.Earth:
				case Surface.Glow: return false;
				default: return true;
			}
		}

		// ── Pieces that touch nothing ──

		public struct Placed
		{
			public bool Seen;
			public Vector3 Low, High;

			/// <summary>Its own box seen from above: middle, half sizes, and which way its x runs.</summary>
			public float X, Z, HalfX, HalfZ, Sin, Cos;
		}

		/// <summary>The pieces that hang on nothing: neither on the ground nor on another piece that is held.</summary>
		/// <param name="anchor">What reaches down to this height stands by itself.</param>
		public List<int> Hanging(Func<Vector3, float> anchor, float reach = 0.06f)
		{
			int count = pieces.Count;
			var placed = new Placed[count];
			var bins = new Dictionary<(int, int), List<int>>();
			var held = new bool[count];
			var open = new Queue<int>();
			for (int i = 0; i < count; i++)
			{
				PieceModel model = models(pieces[i]);
				if (model == null || model.Empty)
				{
					held[i] = true;
					continue;
				}
				placed[i] = Place(model, pieces[i]);
				Placed p = placed[i];
				for (int x = Bin(p.Low.x - reach); x <= Bin(p.High.x + reach); x++)
				{
					for (int z = Bin(p.Low.z - reach); z <= Bin(p.High.z + reach); z++)
					{
						if (!bins.TryGetValue((x, z), out List<int> list)) bins[(x, z)] = list = new List<int>();
						list.Add(i);
					}
				}
				if (p.Low.y <= anchor((p.Low + p.High) * 0.5f) + 0.05f)
				{
					held[i] = true;
					open.Enqueue(i);
				}
			}
			while (open.Count > 0)
			{
				Placed p = placed[open.Dequeue()];
				for (int x = Bin(p.Low.x - reach); x <= Bin(p.High.x + reach); x++)
				{
					for (int z = Bin(p.Low.z - reach); z <= Bin(p.High.z + reach); z++)
					{
						if (!bins.TryGetValue((x, z), out List<int> list)) continue;
						foreach (int k in list)
						{
							if (held[k] || !Touch(p, placed[k], reach)) continue;
							held[k] = true;
							open.Enqueue(k);
						}
					}
				}
			}
			var hanging = new List<int>();
			for (int i = 0; i < count; i++)
			{
				if (!held[i]) hanging.Add(i);
			}
			return hanging;
		}

		public static Placed Place(PieceModel model, StructurePiece piece)
		{
			var p = new Placed { Seen = true };
			Bounds(model, piece, out p.Low, out p.High);
			model.Extent(out Vector3 a, out Vector3 b);
			Vector3 middle = piece.ToBuilding((a + b) * 0.5f);
			p.X = middle.x;
			p.Z = middle.z;
			p.HalfX = (b.x - a.x) * 0.5f * Math.Abs(piece.Scale.x);
			p.HalfZ = (b.z - a.z) * 0.5f * Math.Abs(piece.Scale.z);
			StructureMath.SinCos(piece.Yaw, out p.Sin, out p.Cos);
			return p;
		}

		/// <summary>True when two pieces' own boxes come this near.</summary>
		public static bool Touch(in Placed a, in Placed b, float reach)
		{
			if (b.Low.x > a.High.x + reach || b.High.x < a.Low.x - reach || b.Low.y > a.High.y + reach || b.High.y < a.Low.y - reach || b.Low.z > a.High.z + reach || b.High.z < a.Low.z - reach) return false;
			// Seen from above: no line runs between them.
			float dx = b.X - a.X, dz = b.Z - a.Z;
			return !Apart(a, b, dx, dz, a.Cos, -a.Sin, reach) && !Apart(a, b, dx, dz, a.Sin, a.Cos, reach) && !Apart(a, b, dx, dz, b.Cos, -b.Sin, reach) && !Apart(a, b, dx, dz, b.Sin, b.Cos, reach);
		}

		private static bool Apart(in Placed a, in Placed b, float dx, float dz, float x, float z, float reach)
		{
			return Math.Abs(dx * x + dz * z) > Along(a, x, z) + Along(b, x, z) + reach;
		}

		private static float Along(in Placed p, float x, float z) => p.HalfX * Math.Abs(p.Cos * x - p.Sin * z) + p.HalfZ * Math.Abs(p.Sin * x + p.Cos * z);

		// ── Holes ──

		private TriangleSoup faces;

		/// <summary>True when something lies over a point, no more than <paramref name="high"/> metres up.</summary>
		public bool Covered(Vector3 point, float high)
		{
			if (faces == null)
			{
				faces = new TriangleSoup();
				for (int i = 0; i < pieces.Count; i++)
				{
					PieceModel model = models(pieces[i]);
					if (model != null) faces.Add(model, pieces[i], i);
				}
				faces.Sort();
			}
			return faces.Cast(point, new Vector3(0f, 1f, 0f), high, false, out _) >= 0;
		}

		/// <summary>Looks round from every eye point for daylight that comes in by no opening.</summary>
		/// <param name="found">Told the eye's number, how many of 180 looks saw the sky, and where the last one went.</param>
		public void Daylight(IList<Vector3> eyes, Action<int, int, Vector3> found)
		{
			if (eyes.Count == 0) return;
			var soup = new TriangleSoup();
			for (int i = 0; i < pieces.Count; i++)
			{
				PieceModel model = models(pieces[i]);
				if (model == null) continue;
				soup.Add(model, pieces[i], i);
				foreach (SolidBox opening in model.Openings)
				{
					// What is open on purpose counts as shut.
					Vector3 h = opening.Size * 0.5f, c = opening.Centre;
					Rotation turn = opening.Turn;
					StructurePiece piece = pieces[i];
					Vector3 At(float x, float y) => piece.ToBuilding(c + turn.Apply(new Vector3(x, y, 0f)));
					soup.Add(At(-h.x, -h.y), At(-h.x, h.y), At(h.x, h.y), i, true);
					soup.Add(At(-h.x, -h.y), At(h.x, h.y), At(h.x, -h.y), i, true);
				}
			}
			soup.Sort();
			for (int e = 0; e < eyes.Count; e++)
			{
				Vector3 eye = eyes[e];
				int holes = 0;
				Vector3 worst = eye;
				for (int i = 0; i < 180; i++)
				{
					// Spread evenly over the ball, turned a little for every eye, no lower than the floor's far edge.
					double y = -0.25 + 1.25 * (i + 0.5) / 180.0, around = i * 2.39996323 + eye.x * 0.35 + eye.z * 0.65;
					double flat = Math.Sqrt(Math.Max(0.0, 1.0 - y * y));
					var direction = new Vector3((float)(Math.Cos(around) * flat), (float)y, (float)(Math.Sin(around) * flat));
					if (soup.Cast(eye, direction, 80f, true, out _) >= 0) continue;
					// A look that slips exactly between two edges is no gap: one a few millimetres beside it has to get out too.
					if (soup.Cast(eye + new Vector3(0.004f, 0.004f, -0.004f), direction, 80f, true, out _) >= 0) continue;
					holes++;
					worst = eye + direction * 3f;
				}
				if (holes > 0) found(e, holes, worst);
			}
		}
	}
}
