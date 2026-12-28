using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Walks a body along a way through the built collision, a hand's breadth at a time: that there is a floor under every
	/// step, that no step is higher than a character takes, and that the body fits. It finds what a plan cannot show — a
	/// ramp that misses its floor, an arch too narrow, a post in the way — without a scene or an engine.
	/// </summary>
	public sealed class DungeonFooting
	{
		/// <summary>The widest and tallest player, and the highest step a character takes.</summary>
		public const float BodyRadius = 0.36f, BodyHeight = 2.2f, StepHeight = 0.25f;
		private const float GridMetres = 1.25f;

		private readonly float radius, height, step;

		private struct Face
		{
			public Vector3 A, B, C, Normal, Min, Max;
		}

		private readonly List<Face> faces = new List<Face>();
		private readonly Dictionary<(int, int), List<int>> grid = new Dictionary<(int, int), List<int>>();

		/// <summary>For the usual body in a dungeon of the usual size.</summary>
		public DungeonFooting(DungeonMesh mesh) : this(mesh, BodyRadius, BodyHeight, StepHeight)
		{
		}

		/// <summary>For a body of any size. All in the plan's metres: in a dungeon built larger, the body divided by its scale.</summary>
		public DungeonFooting(DungeonMesh mesh, float radius, float height, float step)
		{
			this.radius = radius;
			this.height = height;
			this.step = step;
			float margin = radius + 0.04f;
			foreach (DungeonCollision part in mesh.Collision)
			{
				for (int i = 0; i < part.Triangles.Count; i += 3)
				{
					Vector3 a = part.Positions[part.Triangles[i]], b = part.Positions[part.Triangles[i + 1]], c = part.Positions[part.Triangles[i + 2]];
					Vector3 normal = Vector3.Cross(b - a, c - a);
					if (normal.sqrMagnitude < 1e-10f)
					{
						continue;
					}
					var face = new Face { A = a, B = b, C = c, Normal = normal.normalized, Min = Vector3.Min(a, Vector3.Min(b, c)), Max = Vector3.Max(a, Vector3.Max(b, c)) };
					int index = faces.Count;
					faces.Add(face);
					for (int z = Mathf.FloorToInt((face.Min.z - margin) / GridMetres); z <= Mathf.FloorToInt((face.Max.z + margin) / GridMetres); z++)
					{
						for (int x = Mathf.FloorToInt((face.Min.x - margin) / GridMetres); x <= Mathf.FloorToInt((face.Max.x + margin) / GridMetres); x++)
						{
							if (!grid.TryGetValue((x, z), out List<int> list))
							{
								grid.Add((x, z), list = new List<int>());
							}
							list.Add(index);
						}
					}
				}
			}
		}

		/// <summary>The highest floor at or under a height, or negative infinity.</summary>
		public float FloorUnder(Vector3 from)
		{
			float best = float.NegativeInfinity;
			if (!grid.TryGetValue((Mathf.FloorToInt(from.x / GridMetres), Mathf.FloorToInt(from.z / GridMetres)), out List<int> list))
			{
				return best;
			}
			foreach (int index in list)
			{
				Face f = faces[index];
				if (f.Normal.y < 0.3f || f.Min.y > from.y)
				{
					continue;
				}
				// The plane's height here, if the point is over the triangle.
				if (Over(f, from.x, from.z))
				{
					float y = f.A.y - ((from.x - f.A.x) * f.Normal.x + (from.z - f.A.z) * f.Normal.z) / f.Normal.y;
					if (y <= from.y && y > best)
					{
						best = y;
					}
				}
			}
			return best;
		}

		private static bool Over(in Face f, float x, float z)
		{
			float Side(Vector3 p, Vector3 q) => (q.x - p.x) * (z - p.z) - (q.z - p.z) * (x - p.x);
			float a = Side(f.A, f.B), b = Side(f.B, f.C), c = Side(f.C, f.A);
			const float slack = 1e-3f;
			return a >= -slack && b >= -slack && c >= -slack || a <= slack && b <= slack && c <= slack;
		}

		/// <summary>Whether a body standing at a point touches nothing but the floor.</summary>
		public bool Fits(Vector3 feet, out Vector3 against)
		{
			against = default;
			if (!grid.TryGetValue((Mathf.FloorToInt(feet.x / GridMetres), Mathf.FloorToInt(feet.z / GridMetres)), out List<int> list))
			{
				return true;
			}
			// The upright capsule's middle line, from over a step to its crown.
			Vector3 low = feet + Vector3.up * (Mathf.Min(step + radius + 0.05f, height - radius)), high = feet + Vector3.up * (height - radius);
			foreach (int index in list)
			{
				Face f = faces[index];
				if (f.Min.y > high.y + radius || f.Max.y < low.y - radius || f.Normal.y > 0.5f)
				{
					continue;
				}
				for (int i = 0; i <= 4; i++)
				{
					Vector3 p = Vector3.Lerp(low, high, i / 4f);
					Vector3 q = Closest(p, f);
					if ((q - p).sqrMagnitude < radius * radius)
					{
						against = q;
						return false;
					}
				}
			}
			return true;
		}

		private static Vector3 Closest(Vector3 p, in Face f)
		{
			Vector3 ab = f.B - f.A, ac = f.C - f.A, ap = p - f.A;
			float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
			if (d1 <= 0f && d2 <= 0f) return f.A;
			Vector3 bp = p - f.B;
			float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
			if (d3 >= 0f && d4 <= d3) return f.B;
			float vc = d1 * d4 - d3 * d2;
			if (vc <= 0f && d1 >= 0f && d3 <= 0f) return f.A + ab * (d1 / (d1 - d3));
			Vector3 cp = p - f.C;
			float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
			if (d6 >= 0f && d5 <= d6) return f.C;
			float vb = d5 * d2 - d1 * d6;
			if (vb <= 0f && d2 >= 0f && d6 <= 0f) return f.A + ac * (d2 / (d2 - d6));
			float va = d3 * d6 - d5 * d4;
			if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return f.B + (f.C - f.B) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
			float denominator = 1f / (va + vb + vc);
			return f.A + ab * (vb * denominator) + ac * (vc * denominator);
		}

		/// <summary>A way of floor cells with the cells of every flight and broken floor on it put in between.</summary>
		public static List<Cell> WithFlights(DungeonPlan plan, IReadOnlyList<Cell> way)
		{
			var full = new List<Cell>(way.Count);
			for (int i = 0; i < way.Count; i++)
			{
				if (i > 0)
				{
					foreach (DungeonStair flight in plan.Stairs)
					{
						if (flight.Foot == way[i - 1] && flight.Head == way[i])
						{
							full.Add(flight.Run(0));
							full.Add(flight.Run(1));
							break;
						}
						if (flight.Head == way[i - 1] && flight.Foot == way[i])
						{
							full.Add(flight.Run(1));
							full.Add(flight.Run(0));
							break;
						}
					}
					foreach (DungeonHole hole in plan.Holes)
					{
						if (hole.Landing == way[i] && way[i - 1].Y == hole.Top.Y && way[i].Y < way[i - 1].Y)
						{
							full.Add(hole.Top);
							break;
						}
					}
				}
				full.Add(way[i]);
			}
			return full;
		}

		/// <summary>Walks a way of cells (<see cref="WithFlights"/>). Returns null when it can be walked, or what stops it, in plain words with the place.</summary>
		public string Walk(DungeonPlan plan, IReadOnlyList<Cell> way)
		{
			if (way.Count == 0)
			{
				return "There is no way to walk.";
			}
			Vector3 feet = Standing(plan, way[0]);
			for (int i = 1; i < way.Count; i++)
			{
				Vector3 to = Standing(plan, way[i]);
				if (plan[way[i]].Use == CellUse.Hole)
				{
					// To its rim, and over.
					Vector3 rim = to + (feet - to).normalized * (DungeonMesher.HoleRadius + 0.6f);
					float edge = FloorUnder(rim + Vector3.up * (step + 0.01f));
					if (Mathf.Abs(edge - to.y) > step)
					{
						return $"No rim to stand on at the hole in {way[i]}.";
					}
					feet = to;
					continue;
				}
				bool falls = plan[way[i - 1]].Use == CellUse.Hole && way[i].Y < way[i - 1].Y;
				if (falls)
				{
					string stuck = Fall(plan, way[i - 1], way[i]);
					if (stuck != null)
					{
						return stuck;
					}
					feet = to;
					continue;
				}
				string stopped = null;
				if (LedgeTo(plan, way[i - 1], way[i], out int side))
				{
					stopped = Off(plan, way[i - 1], side, ref feet, to);
				}
				stopped ??= Go(ref feet, to);
				if (stopped != null)
				{
					return $"{stopped} Between {way[i - 1]} and {way[i]}.";
				}
				if (Mathf.Abs(feet.y - to.y) > 0.3f)
				{
					return $"Ends at height {feet.y:0.00} instead of {to.y:0.00} in {way[i]}.";
				}
			}
			return null;
		}

		/// <summary>Walks straight on to a place, up and down with the floor. Null when it can, or what stops it.</summary>
		private string Go(ref Vector3 feet, Vector3 to)
		{
			var flat = new Vector3(to.x - feet.x, 0f, to.z - feet.z);
			int strides = Mathf.CeilToInt(flat.magnitude / (step * 0.5f));
			for (int k = 0; k < strides; k++)
			{
				Vector3 next = feet + flat / strides;
				float floor = FloorUnder(next + Vector3.up * (step + 0.01f));
				if (float.IsNegativeInfinity(floor) || floor < feet.y - step)
				{
					return $"No floor at {next:0.00} (found {floor:0.00}).";
				}
				next.y = floor;
				if (!Fits(next, out Vector3 against))
				{
					return $"Something at {against:0.00} is in the way at {next:0.00}.";
				}
				feet = next;
			}
			return null;
		}

		/// <summary>Whether a way goes off a ledge from one cell to the next, and by which side.</summary>
		private static bool LedgeTo(DungeonPlan plan, Cell from, Cell to, out int side)
		{
			for (side = 0; side < 4; side++)
			{
				Cell n = from.Step(side);
				if (n.X == to.X && n.Z == to.Z && plan[from][side] == EdgeKind.Ledge)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Walks to the edge of a raised floor and steps off it: down past whatever its front is made of, on to a floor that is clear.</summary>
		private string Off(DungeonPlan plan, Cell from, int side, ref Vector3 feet, Vector3 to)
		{
			Vector3 outward = Sides.Out(side), brink = Standing(plan, from);
			// Straight at the edge from where it stands, so that it comes off square.
			float ahead = Vector3.Dot(DungeonPlan.World(from) - brink, outward) + DungeonPlan.CellSize * 0.5f;
			string stuck = Go(ref feet, brink + outward * (ahead - 0.05f));
			if (stuck != null)
			{
				return stuck;
			}
			float top = feet.y;
			Vector3 edge = feet;
			// The brim of a cave's floor hangs out a little, and whoever runs off it comes down a little farther out.
			for (float over = 0f; over < 1.5f; over += 0.2f)
			{
				feet = edge + outward * (0.05f + radius + 0.1f + over);
				float floor = FloorUnder(feet + Vector3.up * (step + 0.01f));
				if (floor > top - step || floor < to.y - DungeonPlan.StoreyHeight * 0.5f)
				{
					stuck = $"Off the ledge at {feet:0.00} there is a floor at {floor:0.00} instead of near {to.y:0.00}.";
					continue;
				}
				stuck = null;
				for (float y = top; y > floor && stuck == null; y -= 0.25f)
				{
					stuck = Fits(new Vector3(feet.x, y, feet.z), out Vector3 against) ? null : $"The fall off the ledge at {feet:0.00} is blocked at {against:0.00}.";
				}
				feet.y = floor;
				stuck ??= Fits(feet, out Vector3 under) ? null : $"Off the ledge it lands on something at {under:0.00}.";
				if (stuck == null)
				{
					return null;
				}
			}
			return stuck;
		}

		/// <summary>
		/// Whether a body gets from a place to where one stands in every one of some cells, by any way over level floor and up and
		/// down short flights. Null when it does, or what stops it.
		/// </summary>
		/// <param name="plan">What the cells are of.</param>
		public string Roam(DungeonPlan plan, Vector3 from, IReadOnlyList<Cell> to)
		{
			const float pace = 0.5f;
			// A short flight rises a quarter of a metre in one pace at the most.
			float climb = Mathf.Max(step, pace * 0.5f + 0.02f);
			if (!Fits(from, out Vector3 against))
			{
				return $"Something at {against:0.00} is in the way where it stands, at {from:0.00}.";
			}
			int far = 0;
			foreach (Cell c in to)
			{
				Vector3 off = Standing(plan, c) - from;
				far = Mathf.Max(far, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.z)) / pace) + 1);
			}
			int wide = far * 2 + 1;
			var seen = new bool[wide * wide];
			var open = new Queue<int>();
			seen[far * wide + far] = true;
			open.Enqueue(far * wide + far);
			var free = new bool[wide * wide];
			var height = new float[wide * wide];
			height[far * wide + far] = from.y;
			while (open.Count > 0)
			{
				int here = open.Dequeue(), x = here % wide, z = here / wide;
				free[here] = true;
				for (int side = 0; side < 4; side++)
				{
					int nx = x + Sides.X[side], nz = z + Sides.Z[side], next = nz * wide + nx;
					if (nx < 0 || nz < 0 || nx >= wide || nz >= wide || seen[next])
					{
						continue;
					}
					Vector3 at = from + new Vector3((nx - far) * pace, 0f, (nz - far) * pace);
					at.y = height[here];
					float floor = FloorUnder(at + Vector3.up * (climb + 0.01f));
					if (floor < at.y - climb)
					{
						// Over an edge: it may still come there from below.
						continue;
					}
					seen[next] = true;
					at.y = floor;
					if (Fits(at, out _))
					{
						height[next] = floor;
						open.Enqueue(next);
					}
				}
			}
			foreach (Cell c in to)
			{
				Vector3 stand = Standing(plan, c), off = (stand - from) / pace;
				int node = (Mathf.RoundToInt(off.z) + far) * wide + Mathf.RoundToInt(off.x) + far;
				if (!free[node] || Mathf.Abs(height[node] - stand.y) > climb * 2f)
				{
					return Fits(stand, out against) ? $"It cannot get to {c}." : $"It cannot get to {c}: something at {against:0.00} is in the way.";
				}
			}
			return null;
		}

		/// <summary>Where a body stands in a cell: half way up a flight's cells, clear of a wall that cuts through it.</summary>
		public static Vector3 Standing(DungeonPlan plan, Cell c)
		{
			CellState s = plan[c];
			if (s.Use != CellUse.Stair)
			{
				return plan.Stand(c);
			}
			Vector3 at = DungeonPlan.World(c);
			at.y += plan.Stairs[s.Stair].Run(0) == c ? 1.25f : 3.75f;
			return at;
		}

		/// <summary>Drops a body through a broken floor.</summary>
		public string Fall(DungeonPlan plan, Cell from, Cell to)
		{
			Vector3 top = DungeonPlan.World(from), end = Standing(plan, to);
			for (float y = top.y; y > end.y; y -= 0.25f)
			{
				if (!Fits(new Vector3(top.x, y, top.z), out Vector3 against))
				{
					return $"The hole in {from} is blocked at {against:0.00}.";
				}
			}
			float floor = FloorUnder(top + Vector3.up * 0.2f);
			return Mathf.Abs(floor - end.y) > 0.3f ? $"The hole in {from} lands at height {floor:0.00} instead of {end.y:0.00}." : null;
		}
	}
}
