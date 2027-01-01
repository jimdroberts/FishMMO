using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Where a skin ends: the net is cut in the plane of the end, and what is left is sewn onto the end's own line.
	internal sealed partial class SculptNet
	{
		/// <summary>An end of the skin: the line it has to end on, and the net's own edge round it.</summary>
		private sealed class Rim
		{
			public SculptField.Mouth Mouth;
			public Vector3[] Line;
			/// <summary>Pairs of cubes beside one another along the net's edge.</summary>
			public readonly List<(int A, int B)> Edge = new List<(int, int)>();
			/// <summary>In the middle of the way out, a little inside.</summary>
			public Vector3 Middle;
			/// <summary>The open runs on past the end.</summary>
			public bool Leaks;
		}

		/// <summary>Finds every end's edge in the net and leaves out what lies in its plane.</summary>
		private List<Rim> Ends()
		{
			var rims = new List<Rim>();
			var done = new List<(int, int)>();
			foreach (SculptField.Mouth mouth in field.Mouths)
			{
				if (!mouth.Ends || !Holds(mouth))
				{
					continue;
				}
				var cells = new List<Cell> { mouth.Cell };
				if (mouth.Kind == SculptField.MouthKind.Outlook)
				{
					if (done.Contains((mouth.Side, mouth.Run)))
					{
						continue;
					}
					done.Add((mouth.Side, mouth.Run));
					cells.Clear();
					foreach (SculptField.Mouth other in field.Mouths)
					{
						if (other.Kind == mouth.Kind && other.Side == mouth.Side && other.Run == mouth.Run)
						{
							cells.Add(other.Cell);
						}
					}
				}
				var rim = new Rim { Mouth = mouth };
				if (mouth.Side >= 0)
				{
					Side(rim, mouth.Side, cells);
				}
				else
				{
					Round(rim, mouth);
				}
				rim.Line = Line(mouth, cells, out rim.Middle);
				rims.Add(rim);
			}
			return rims;
		}

		private static bool Cuts(float a, float b) => a > 0f != b > 0f;

		/// <summary>The end is the first plane of samples inside a side.</summary>
		private void Side(Rim rim, int side, List<Cell> cells)
		{
			bool alongX = (side & 1) == 0, ahead = side < 2;
			Cell first = cells[0];
			int cell = alongX ? first.Z - origin.Z : first.X - origin.X;
			int plane = cell * n + (ahead ? n : 1), cube = ahead ? plane - 1 : plane, before = ahead ? plane : plane - 1;
			var inside = new HashSet<(int, int)>();
			foreach (Cell c in cells)
			{
				int from = (alongX ? c.X - origin.X : c.Z - origin.Z) * n, foot = (c.Y - origin.Y) * n;
				for (int u = from + 1; u <= from + n; u++)
				{
					for (int v = foot + 1; v <= foot + n; v++)
					{
						inside.Add((u, v));
					}
				}
			}
			int At3(int u, int v, int deep) => alongX ? At(u, v, deep) : At(deep, v, u);
			int startU = (alongX ? first.X - origin.X : first.Z - origin.Z) * n + n / 2, startV = (first.Y - origin.Y) * n + n / 4 + 1;
			Fill(rim, inside, (u, v) => At3(u, v, plane), (u, v) => At3(u, v, cube), (u, v) => At3(u, v, before), alongX ? 1 : 4, 2, alongX ? 4 : 1, startU, startV);
		}

		/// <summary>The end is the plane of samples in the thickness of a floor: the one under it as seen from above, over the roof as seen from below.</summary>
		private void Round(Rim rim, SculptField.Mouth mouth)
		{
			bool under = mouth.Kind == SculptField.MouthKind.Shaft;
			int fromX = (mouth.Cell.X - origin.X) * n, fromZ = (mouth.Cell.Z - origin.Z) * n;
			int plane = under ? (mouth.Cell.Y - origin.Y) * n : (mouth.Cell.Y - origin.Y + 1) * n, cube = under ? plane : plane - 1;
			var inside = new HashSet<(int, int)>();
			for (int k = fromZ + 1; k <= fromZ + n; k++)
			{
				for (int i = fromX + 1; i <= fromX + n; i++)
				{
					inside.Add((i, k));
				}
			}
			Fill(rim, inside, (i, k) => At(i, plane, k), (i, k) => At(i, cube, k), (i, k) => At(i, under ? cube : plane, k), 1, 4, under ? 0 : 2, fromX + n / 2, fromZ + n / 2);
		}

		/// <summary>
		/// Follows the open samples of an end's plane from its middle: round them runs the net's edge. What lies in the plane there
		/// is left out, and what would close it off beyond.
		/// </summary>
		private void Fill(Rim rim, HashSet<(int, int)> inside, Func<int, int, int> sample, Func<int, int, int> cube, Func<int, int, int> before, int lineU, int lineV, int lineOut, int startU, int startV)
		{
			var known = new HashSet<(int, int)> { (startU, startV) };
			var open = new List<(int U, int V)>();
			if (number[sample(startU, startV)] > 0f)
			{
				open.Add((startU, startV));
			}
			for (int at = 0; at < open.Count; at++)
			{
				(int u, int v) = open[at];
				left[before(u, v)] |= (byte)lineOut;
				for (int way = 0; way < 4; way++)
				{
					int du = way == 0 ? 1 : way == 1 ? -1 : 0, dv = way == 2 ? 1 : way == 3 ? -1 : 0, lowU = Math.Min(u, u + du), lowV = Math.Min(v, v + dv);
					left[sample(lowU, lowV)] |= (byte)(way < 2 ? lineU : lineV);
					if (number[sample(u + du, v + dv)] <= 0f)
					{
						rim.Edge.Add(way < 2 ? (cube(lowU, v - 1), cube(lowU, v)) : (cube(u - 1, lowV), cube(u, lowV)));
					}
					else if (!inside.Contains((u + du, v + dv)))
					{
						rim.Leaks = true;
					}
					else if (known.Add((u + du, v + dv)))
					{
						open.Add((u + du, v + dv));
					}
				}
			}
		}

		/// <summary>The line an end is sewn onto; none where nothing is beyond it but the open.</summary>
		private Vector3[] Line(in SculptField.Mouth mouth, List<Cell> cells, out Vector3 middle)
		{
			Vector3 at = mouth.At;
			if (mouth.Side < 0)
			{
				float y = at.y - DungeonMesher.Slab;
				List<Vector2> hole = SculptLines.Hole();
				var round = new Vector3[hole.Count];
				for (int i = 0; i < round.Length; i++)
				{
					round[i] = new Vector3(at.x + hole[i].x, y, at.z + hole[i].y);
				}
				middle = at + Vector3.up * (mouth.Kind == SculptField.MouthKind.Shaft ? 1f : -1.5f);
				return round;
			}
			Vector3 out_ = Sides.Out(mouth.Side), right = Sides.Right(mouth.Side);
			List<Vector2> line;
			float back = W;
			middle = at + Vector3.up * 1.6f - out_ * 1.1f;
			switch (mouth.Kind)
			{
				case SculptField.MouthKind.Arch:
					line = SculptLines.Opening(DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
					break;
				case SculptField.MouthKind.Door:
					line = SculptLines.Opening(DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
					break;
				case SculptField.MouthKind.Throat:
					line = SculptLines.Throat();
					back = 0f;
					break;
				default:
					if (mouth.High > 1000f)
					{
						return null;
					}
					line = Outlook(cells, mouth.Side, at, right, ref middle);
					break;
			}
			var made = new Vector3[line.Count];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = at + right * line[i].x + Vector3.up * line[i].y - out_ * back;
			}
			return made;
		}

		/// <summary>Points from one place to another, about as far apart as the net's.</summary>
		private static void Run(List<Vector2> into, Vector2 from, Vector2 to)
		{
			if (into.Count == 0)
			{
				into.Add(from);
			}
			int parts = Mathf.RoundToInt((to - from).magnitude / 0.62f);
			for (int i = 1; i <= parts; i++)
			{
				into.Add(Vector2.Lerp(from, to, i / (float)parts));
			}
		}

		/// <summary>The edge of a run of broken wall, as high at each of its cells as it is open there.</summary>
		private static List<Vector2> Outlook(List<Cell> cells, int side, Vector3 at, Vector3 right, ref Vector3 middle)
		{
			var lowest = new List<Cell>();
			foreach (Cell c in cells)
			{
				if (!cells.Contains(c.Up(-1)))
				{
					lowest.Add(c);
				}
			}
			float Along(Cell c) => Vector3.Dot(DungeonPlan.World(c) - at, right);
			lowest.Sort((a, b) => Along(a).CompareTo(Along(b)));
			var over = new List<Vector2>();
			var foot = new List<Vector2>();
			float sum = 0f;
			for (int i = 0; i < lowest.Count; i++)
			{
				int up = 1, last = lowest.Count - 1;
				while (cells.Contains(lowest[i].Up(up)))
				{
					up++;
				}
				float floor = lowest[i].Y * Storey - at.y, top = floor + up * Storey - SculptField.Lintel, across = Along(lowest[i]);
				float from = across - Half + (i == 0 ? SculptField.Jamb : 0f), to = across + Half - (i == last ? SculptField.Jamb : 0f);
				sum += across;
				Run(over, i == 0 ? new Vector2(from, floor) : over[over.Count - 1], new Vector2(from, top));
				Run(over, new Vector2(from, top), new Vector2(to, top));
				Run(foot, i == 0 ? new Vector2(from, floor) : foot[foot.Count - 1], new Vector2(from, floor));
				Run(foot, new Vector2(from, floor), new Vector2(to, floor));
				if (i == last)
				{
					Run(over, new Vector2(to, top), new Vector2(to, floor));
				}
			}
			for (int i = foot.Count - 2; i > 0; i--)
			{
				over.Add(foot[i]);
			}
			middle += right * (sum / lowest.Count);
			return over;
		}

		// ── Sewing ────────────────────────────────────────────────────

		private void Sew(Rim rim)
		{
			if (rim.Line == null)
			{
				return;
			}
			List<int> ring = Ring(rim);
			if (rim.Mouth.Kind == SculptField.MouthKind.Shaft && ring != null)
			{
				Lip(rim, ring);
			}
			if (ring == null)
			{
				faults.Add($"The skin has no single edge at the {rim.Mouth.Kind} in {rim.Mouth.Cell}, side {rim.Mouth.Side}, with {n} to a cell ({rim.Edge.Count} lines{(rim.Leaks ? ", and it leaks" : "")}).");
				return;
			}
			int first = points.Count, m = rim.Line.Length, r = ring.Count;
			points.AddRange(rim.Line);
			var line = new List<int>(m);
			for (int i = 0; i < m; i++)
			{
				line.Add(first + i);
			}
			if (Vector3.Dot(Turn(line), Turn(ring)) < 0f)
			{
				ring.Reverse();
			}
			// From the two points that are nearest to one another, always along the shorter way across.
			int start = 0;
			float least = float.MaxValue;
			for (int i = 0; i < r; i++)
			{
				float d = (points[ring[i]] - rim.Line[0]).sqrMagnitude;
				if (d < least)
				{
					least = d;
					start = i;
				}
			}
			int a = 0, b = 0;
			while (a < m || b < r)
			{
				int p = line[a % m], q = ring[(start + b) % r], next = line[(a + 1) % m], other = ring[(start + b + 1) % r];
				if (b >= r || a < m && (points[next] - points[q]).sqrMagnitude <= (points[other] - points[p]).sqrMagnitude)
				{
					Facing(p, next, q, rim.Middle);
					a++;
				}
				else
				{
					Facing(p, other, q, rim.Middle);
					b++;
				}
			}
			if (rim.Mouth.Side >= 0 && rim.Mouth.Kind != SculptField.MouthKind.Throat)
			{
				Sill(rim);
			}
			if (rim.Mouth.Kind == SculptField.MouthKind.Arch || rim.Mouth.Kind == SculptField.MouthKind.Door)
			{
				Jambs(rim);
			}
		}

		/// <summary>The sides and the top of ways through a wall, as deep as its half: four corners each, seen from the way.</summary>
		private readonly List<Vector3> jambs = new List<Vector3>();

		/// <summary>
		/// What stops a body in the thickness of the wall. What is seen there is a piece of the kit, which stops nobody: between two
		/// skins the wall is hollow, and as wide as a player, who would walk into its end and out of the dungeon.
		/// </summary>
		private void Jambs(Rim rim)
		{
			// A little into the other half, which may be another skin's or a built wall.
			Vector3 deep = Sides.Out(rim.Mouth.Side) * (W + 0.02f);
			int m = rim.Line.Length;
			for (int i = 0; i < m; i++)
			{
				Vector3 a = rim.Line[i], b = rim.Line[(i + 1) % m];
				if (Mathf.Max(a.y, b.y) < rim.Mouth.At.y + 0.01f)
				{
					// The floor of it is its sill.
					continue;
				}
				bool turned = Vector3.Dot(Vector3.Cross(b - a, deep), rim.Middle - a) < 0f;
				jambs.Add(turned ? b : a);
				jambs.Add(turned ? a : b);
				jambs.Add((turned ? a : b) + deep);
				jambs.Add((turned ? b : a) + deep);
			}
		}

		/// <summary>Which way round a line of points goes: the direction it is seen from as going round like a clock's hands, as long as the area is large.</summary>
		private Vector3 Turn(List<int> round)
		{
			Vector3 middle = Vector3.zero, sum = Vector3.zero;
			foreach (int i in round)
			{
				middle += points[i];
			}
			middle /= round.Count;
			for (int i = 0; i < round.Count; i++)
			{
				sum += Vector3.Cross(points[round[i]] - middle, points[round[(i + 1) % round.Count]] - middle);
			}
			return sum;
		}

		/// <summary>The floor goes on level to near the edge of a hole, and breaks off there: the skin is sewn onto that edge.</summary>
		private void Lip(Rim rim, List<int> ring)
		{
			Vector3 at = rim.Mouth.At;
			foreach (int i in ring)
			{
				// Level, and outside of that edge.
				float dx = points[i].x - at.x, dz = points[i].z - at.z, away = Mathf.Sqrt(dx * dx + dz * dz), out_ = away < 2.25f ? 2.25f / Mathf.Max(away, 0.1f) : 1f;
				points[i] = new Vector3(at.x + dx * out_, at.y, at.z + dz * out_);
			}
			int m = rim.Line.Length, first = points.Count;
			var edge = new Vector3[m];
			for (int i = 0; i < m; i++)
			{
				Vector3 p = rim.Line[i];
				edge[i] = new Vector3(at.x + (p.x - at.x) * 1.06f, at.y, at.z + (p.z - at.z) * 1.06f);
			}
			points.AddRange(rim.Line);
			points.AddRange(edge);
			for (int i = 0; i < m; i++)
			{
				int next = (i + 1) % m;
				Facing(first + i, first + next, first + m + i, rim.Middle);
				Facing(first + next, first + m + next, first + m + i, rim.Middle);
			}
			rim.Line = edge;
		}

		/// <summary>The ground under a wall's thickness, from the line the skin ends on to the cell's side.</summary>
		private void Sill(Rim rim)
		{
			Vector3 out_ = Sides.Out(rim.Mouth.Side), right = Sides.Right(rim.Mouth.Side);
			float foot = float.MaxValue, from = float.MaxValue, to = float.MinValue;
			foreach (Vector3 p in rim.Line)
			{
				foot = Mathf.Min(foot, p.y);
			}
			foreach (Vector3 p in rim.Line)
			{
				if (p.y < foot + 0.01f)
				{
					from = Mathf.Min(from, Vector3.Dot(p, right));
					to = Mathf.Max(to, Vector3.Dot(p, right));
				}
			}
			// Wider than the way through: its sides are hollowed out behind the line.
			const float wider = 0.42f;
			float plane = Vector3.Dot(rim.Line[0], out_);
			Vector3 P(float along, float deep) => right * along + out_ * (plane + deep) + Vector3.up * foot;
			int a = points.Count;
			points.Add(P(from - wider, 0f));
			points.Add(P(to + wider, 0f));
			points.Add(P(to + wider, W));
			points.Add(P(from - wider, W));
			Facing(a, a + 1, a + 2, points[a] + Vector3.up * 9f);
			Facing(a, a + 2, a + 3, points[a] + Vector3.up * 9f);
		}

		/// <summary>A triangle seen from the side a place is on.</summary>
		private void Facing(int a, int b, int c, Vector3 from)
		{
			Vector3 face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
			if (Vector3.Dot(face, from - (points[a] + points[b] + points[c]) / 3f) < 0f)
			{
				(b, c) = (c, b);
			}
			Three(a, b, c);
		}

		/// <summary>The net's edge as one round of points, or null when it is not just that.</summary>
		private List<int> Ring(Rim rim)
		{
			if (rim.Edge.Count < 3 || rim.Leaks)
			{
				return null;
			}
			var beside = new Dictionary<int, (int A, int B, int Count)>();
			void Link(int from, int to)
			{
				beside.TryGetValue(from, out (int A, int B, int Count) known);
				beside[from] = known.Count == 0 ? (to, -1, 1) : known.Count == 1 ? (known.A, to, 2) : (known.A, known.B, known.Count + 1);
			}
			foreach ((int a, int b) in rim.Edge)
			{
				int p = point[a], q = point[b];
				if (p < 0 || q < 0)
				{
					return null;
				}
				Link(p, q);
				Link(q, p);
			}
			int first = point[rim.Edge[0].A], at = first, last = -1;
			var ring = new List<int>();
			do
			{
				(int A, int B, int Count) known = beside[at];
				if (known.Count != 2 || ring.Count > rim.Edge.Count)
				{
					return null;
				}
				ring.Add(at);
				int next = known.A == last ? known.B : known.A;
				last = at;
				at = next;
			}
			while (at != first);
			return ring.Count == rim.Edge.Count ? ring : null;
		}
	}
}
