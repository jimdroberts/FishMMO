using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Stone, wood and iron shaped out of numbers: what stands in a great area besides its rock. Wears the surfaces of the kit it
	/// stands in, laid on by the place like the rock's, so nothing of it is ever sent.
	/// </summary>
	public sealed class WorkMesh
	{
		public const int Rock = 0, Trim = 1, Ground = 2, Roof = 3, Wood = 4, Iron = 5, Lists = 6;
		/// <summary>What the lists of triangles are made of.</summary>
		public static readonly DungeonSurface[] Surfaces = { DungeonSurface.Wall, DungeonSurface.Trim, DungeonSurface.Floor, DungeonSurface.Ceiling, DungeonSurface.Wood, DungeonSurface.Iron };

		/// <summary>From afar: rounder things get fewer sides, small ones are left out.</summary>
		public bool Far;
		/// <summary>From how far away at least it is drawn, in metres: what is too small to see from there is left out too, and nothing has more sides than show. 0: from anywhere. Never for what stops a body.</summary>
		public float From;
		/// <summary>From how far away at least the coarse version is seen, and the coarsest, in metres.</summary>
		public const float Off = 45f, FarOff = 110f;
		/// <summary>Only ever drawn from afar.</summary>
		public bool Afar => From > 0f;
		/// <summary>Half of what is about two pixels wide from there.</summary>
		private float Speck => From * (0.05f / Off);
		public readonly List<Vector3> Positions = new List<Vector3>(), Normals = new List<Vector3>();
		public readonly List<byte> Shade = new List<byte>();
		public readonly List<int>[] Triangles = new List<int>[Lists];
		/// <summary>What stops a body.</summary>
		public readonly List<Vector3> SolidPositions = new List<Vector3>();
		public readonly List<int> SolidTriangles = new List<int>();

		public WorkMesh(bool far)
		{
			Far = far;
			for (int i = 0; i < Lists; i++)
			{
				Triangles[i] = new List<int>();
			}
		}

		/// <summary>So many sides near by, fewer from afar.</summary>
		public int Round(int sides) => Far ? Math.Max(3, sides * 6 / 10) : sides;

		/// <summary>So many sides for something that wide.</summary>
		private int Round(int sides, float wide)
		{
			if (!Afar)
			{
				return Round(sides);
			}
			// As wide as it looks from there.
			wide *= Off / From;
			return Math.Min(Round(sides), wide < 0.12f ? 3 : wide < 0.4f ? 5 : wide < 1f ? 6 : wide < 2.2f ? 8 : 12);
		}

		internal int Point(Vector3 at, Vector3 normal, float shade)
		{
			Positions.Add(at);
			Normals.Add(normal);
			// A stain, not a shadow: that is for the light to throw.
			Shade.Add((byte)Mathf.Clamp((1f - (1f - shade) * 0.45f) * 255f, 0f, 255f));
			return Positions.Count - 1;
		}

		/// <summary>One flat triangle that faces away from a point inside.</summary>
		public void Three(int list, Vector3 a, Vector3 b, Vector3 c, Vector3 inside, float shade = 1f)
		{
			Vector3 normal = Vector3.Cross(b - a, c - a);
			if (Vector3.Dot(normal, (a + b + c) / 3f - inside) < 0f)
			{
				(b, c) = (c, b);
				normal = -normal;
			}
			if (normal.sqrMagnitude < 1e-10f)
			{
				return;
			}
			normal.Normalize();
			int first = Point(a, normal, shade);
			Point(b, normal, shade);
			Point(c, normal, shade);
			Triangles[list].Add(first);
			Triangles[list].Add(first + 1);
			Triangles[list].Add(first + 2);
		}

		/// <summary>One flat face with four corners in turn that faces away from a point inside.</summary>
		public void Four(int list, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, float low = 1f, float high = 1f)
		{
			Vector3 normal = Vector3.Cross(c - a, d - b);
			if (Vector3.Dot(normal, (a + b + c + d) * 0.25f - inside) < 0f)
			{
				(b, d) = (d, b);
				normal = -normal;
			}
			if (normal.sqrMagnitude < 1e-10f)
			{
				return;
			}
			normal.Normalize();
			float middle = (a.y + b.y + c.y + d.y) * 0.25f;
			int first = Point(a, normal, a.y > middle ? high : low);
			Point(b, normal, b.y > middle ? high : low);
			Point(c, normal, c.y > middle ? high : low);
			Point(d, normal, d.y > middle ? high : low);
			List<int> into = Triangles[list];
			into.Add(first);
			into.Add(first + 1);
			into.Add(first + 2);
			into.Add(first);
			into.Add(first + 2);
			into.Add(first + 3);
		}

		// ── Straight things ───────────────────────────────────────────

		/// <summary>
		/// The face of a block that sits in a wall or a floor: an oblong with its edges cut off slanting, open behind. From afar
		/// there is nothing of it, the wall behind it is enough.
		/// </summary>
		/// <param name="at">Its middle, on the surface it stands out of.</param>
		/// <param name="right">Half of it one way, and <paramref name="up"/> half of it the other.</param>
		public void Boss(int list, Vector3 at, Vector3 right, Vector3 up, Vector3 out_, float cut, float shade = 1f)
		{
			if (Far)
			{
				return;
			}
			float r = right.magnitude, u = up.magnitude;
			cut = Mathf.Min(cut, Mathf.Min(r, u) * 0.4f);
			Vector3 inR = right * ((r - cut) / r), inU = up * ((u - cut) / u), inside = at - out_, top = at + out_;
			Vector3 a = at - right - up, b = at + right - up, c = at + right + up, d = at - right + up;
			Vector3 e = top - inR - inU, f = top + inR - inU, g = top + inR + inU, h = top - inR + inU;
			Four(list, e, f, g, h, inside, shade, shade);
			Four(list, a, b, f, e, inside, shade, shade);
			Four(list, b, c, g, f, inside, shade, shade);
			Four(list, c, d, h, g, inside, shade, shade);
			Four(list, d, a, e, h, inside, shade, shade);
		}


		/// <summary>A block round a middle, turned any way, its edges cut off a little so that they catch the light.</summary>
		public void Block(int list, Vector3 middle, Vector3 half, Quaternion turn, float cut = 0.05f, float low = 0.85f)
		{
			// An edge no broader than a finger shows from no farther than a step or two.
			cut = Far || cut <= 0.0201f ? 0f : Mathf.Min(cut, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.45f);
			if (Afar)
			{
				float most = Mathf.Max(half.x, Mathf.Max(half.y, half.z)), least = Mathf.Min(half.x, Mathf.Min(half.y, half.z));
				if (half.x + half.y + half.z - most - least < Speck || most < Speck * 3f)
				{
					return;
				}
			}
			Vector3 At(float x, float y, float z) => middle + turn * new Vector3(x, y, z);
			for (int axis = 0; axis < 3; axis++)
			{
				int u = (axis + 1) % 3, v = (axis + 2) % 3;
				if (Afar && Mathf.Min(half[u], half[v]) < Speck)
				{
					continue;
				}
				for (int way = -1; way <= 1; way += 2)
				{
					Vector3 Corner(float a, float b)
					{
						Vector3 p = Vector3.zero;
						p[axis] = way * half[axis];
						p[u] = a * (half[u] - cut);
						p[v] = b * (half[v] - cut);
						return At(p.x, p.y, p.z);
					}
					Four(list, Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), middle, low);
				}
				if (cut <= 0.004f)
				{
					continue;
				}
				// The cut edges that run along this axis.
				for (int i = 0; i < 4; i++)
				{
					float a = (i & 1) == 0 ? -1f : 1f, b = i < 2 ? -1f : 1f;
					Vector3 Edge(float along, bool outU)
					{
						Vector3 p = Vector3.zero;
						p[axis] = along * (half[axis] - cut);
						p[u] = a * (half[u] - (outU ? 0f : cut));
						p[v] = b * (half[v] - (outU ? cut : 0f));
						return At(p.x, p.y, p.z);
					}
					Four(list, Edge(-1f, true), Edge(1f, true), Edge(1f, false), Edge(-1f, false), middle, low);
				}
			}
			// And the small face at each corner, where three cut edges meet.
			for (int i = 0; i < 8 && cut > 0.004f; i++)
			{
				float x = (i & 1) == 0 ? -1f : 1f, y = (i & 2) == 0 ? -1f : 1f, z = (i & 4) == 0 ? -1f : 1f;
				Three(list, At(x * half.x, y * (half.y - cut), z * (half.z - cut)), At(x * (half.x - cut), y * half.y, z * (half.z - cut)), At(x * (half.x - cut), y * (half.y - cut), z * half.z), middle, low);
			}
		}

		public void Block(int list, Vector3 middle, Vector3 half, float yaw = 0f, float cut = 0.05f) => Block(list, middle, half, Quaternion.Euler(0f, yaw, 0f), cut);

		/// <summary>An upright post with flat sides, wider or narrower at its head, its top cut off slanting.</summary>
		public void Post(int list, Vector3 foot, float high, float wide, int sides, float yaw, float taper = 1f, float slant = 0f, float low = 0.7f, bool cap = true, bool sole = false)
		{
			Vector3 middle = foot + Vector3.up * (high * 0.5f);
			if (Afar)
			{
				if (high < Speck * 4f)
				{
					return;
				}
				sides = Round(sides, wide);
				cap &= wide * taper > Speck * 3f;
				sole &= wide > Speck * 6f;
			}
			var under = new Vector3[sides];
			var over = new Vector3[sides];
			for (int i = 0; i < sides; i++)
			{
				float a = (yaw + 360f * i / sides) * Mathf.Deg2Rad;
				var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				under[i] = foot + way * wide;
				over[i] = foot + way * (wide * taper) + Vector3.up * (high + slant * wide * way.x);
			}
			for (int i = 0; i < sides; i++)
			{
				int next = (i + 1) % sides;
				Four(list, under[i], under[next], over[next], over[i], middle, low);
			}
			for (int i = 1; i + 1 < sides; i++)
			{
				if (cap)
				{
					Three(list, over[0], over[i], over[i + 1], middle);
				}
				if (sole)
				{
					Three(list, under[0], under[i], under[i + 1], middle, low * 0.6f);
				}
			}
		}

		// ── Round things ──────────────────────────────────────────────

		/// <summary>
		/// A shape turned round a line through any points: a trunk, a root, a horn, a bowl. Its rings are square to the line, and
		/// <paramref name="shape"/> says how much wider or narrower it is round each of them (0..1 along, turns round).
		/// </summary>
		public void Turned(int list, IReadOnlyList<Vector3> line, IReadOnlyList<float> wide, int sides, Func<float, float, float> shape = null, float foot = 0.75f, float head = 1f, bool ends = true) => Turned(list, line, wide, sides, shape, foot, head, ends, 0f);

		/// <summary>The same; with a rise other than 0 the line is upright, may turn back down into the hollow of a bowl, and its skin keeps to one side all along.</summary>
		private void Turned(int list, IReadOnlyList<Vector3> line, IReadOnlyList<float> wide, int sides, Func<float, float, float> shape, float foot, float head, bool ends, float rise)
		{
			int rings = line.Count;
			if (rings < 2)
			{
				return;
			}
			float broad = 0f;
			for (int r = 0; r < rings; r++)
			{
				broad = Mathf.Max(broad, wide[r]);
			}
			sides = Round(sides, broad);
			// Which rings, and where along the line each was.
			int[] kept = null;
			int whole = rings - 1;
			if (Afar)
			{
				if (broad < Speck * 0.6f || broad < Speck * 2f && (line[whole] - line[0]).magnitude < Speck * 6f)
				{
					return;
				}
				kept = Telling(line, wide, Speck + broad * 0.06f);
				rings = kept.Length;
				var fewer = new Vector3[rings];
				var widths = new float[rings];
				for (int r = 0; r < rings; r++)
				{
					fewer[r] = line[kept[r]];
					widths[r] = wide[kept[r]];
				}
				line = fewer;
				wide = widths;
			}
			int first = Positions.Count;
			Vector3 along = rise != 0f ? Vector3.up * rise : (line[1] - line[0]).normalized, side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
			var spots = new Vector3[rings, sides];
			for (int r = 0; r < rings; r++)
			{
				Vector3 way = r == 0 ? line[1] - line[0] : r == rings - 1 ? line[r] - line[r - 1] : line[r + 1] - line[r - 1];
				way = rise == 0f && way.sqrMagnitude > 1e-10f ? way.normalized : along;
				// Turned on from the ring before with as little twist as there can be.
				side = (side - way * Vector3.Dot(side, way)).normalized;
				Vector3 up = Vector3.Cross(way, side);
				for (int i = 0; i < sides; i++)
				{
					float turn = (float)i / sides, a = turn * Mathf.PI * 2f, out_ = wide[r] * (shape != null ? shape((float)(kept != null ? kept[r] : r) / whole, turn) : 1f);
					spots[r, i] = line[r] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * out_;
				}
				along = way;
			}
			for (int r = 0; r < rings; r++)
			{
				float shade = Mathf.Lerp(foot, head, (float)r / (rings - 1));
				for (int i = 0; i < sides; i++)
				{
					Vector3 round = spots[r, (i + 1) % sides] - spots[r, (i + sides - 1) % sides], on = spots[Math.Min(rings - 1, r + 1), i] - spots[Math.Max(0, r - 1), i];
					if (rise != 0f && r > 0 && r < rings - 1)
					{
						// Both of its neighbours say alike how a rim leans, however much longer the one side is than the other.
						on = (spots[r + 1, i] - spots[r, i]).normalized + (spots[r, i] - spots[r - 1, i]).normalized;
					}
					Vector3 normal = Vector3.Cross(round, on);
					if (normal.sqrMagnitude < 1e-12f)
					{
						normal = rise != 0f ? Vector3.up * (r > 0 ? rise : -rise) : r > 0 ? line[r] - line[r - 1] : line[0] - line[1];
					}
					else if (rise == 0f && Vector3.Dot(normal, spots[r, i] - line[r]) < 0f)
					{
						normal = -normal;
					}
					Point(spots[r, i], normal.normalized, shade);
				}
			}
			List<int> into = Triangles[list];
			for (int r = 0; r + 1 < rings; r++)
			{
				for (int i = 0; i < sides; i++)
				{
					int a = first + r * sides + i, b = first + r * sides + (i + 1) % sides, c = b + sides, d = a + sides;
					Vector3 out_ = (Positions[a] + Positions[c]) * 0.5f - (line[r] + line[r + 1]) * 0.5f;
					if (rise == 0f && Vector3.Dot(Vector3.Cross(Positions[c] - Positions[a], Positions[d] - Positions[b]), out_) < 0f)
					{
						(b, d) = (d, b);
					}
					into.Add(a);
					into.Add(b);
					into.Add(c);
					into.Add(a);
					into.Add(c);
					into.Add(d);
				}
			}
			if (!ends)
			{
				return;
			}
			for (int end = 0; end < 2; end++)
			{
				int r = end == 0 ? 0 : rings - 1;
				if (wide[r] < (Afar ? Speck * 4f : 0.02f))
				{
					continue;
				}
				Vector3 inside = rise != 0f ? line[r] + Vector3.up * (end == 0 ? rise : -rise) : line[end == 0 ? 1 : rings - 2];
				for (int i = 1; i + 1 < sides; i++)
				{
					Three(list, spots[r, 0], spots[r, i], spots[r, i + 1], inside, end == 0 ? foot : head);
				}
			}
		}

		/// <summary>The rings without which a turned shape would be another: its ends, and any that lies off the straight way between its neighbours.</summary>
		private static int[] Telling(IReadOnlyList<Vector3> line, IReadOnlyList<float> wide, float off)
		{
			var kept = new SortedSet<int> { 0, line.Count - 1 };
			void Between(int from, int to)
			{
				int most = -1;
				float worst = off;
				Vector3 way = line[to] - line[from];
				float length = way.sqrMagnitude;
				for (int i = from + 1; i < to; i++)
				{
					float t = length > 1e-8f ? Mathf.Clamp01(Vector3.Dot(line[i] - line[from], way) / length) : 0f;
					float apart = Mathf.Max((line[i] - line[from] - way * t).magnitude, Mathf.Abs(wide[i] - Mathf.Lerp(wide[from], wide[to], t)));
					if (apart > worst)
					{
						worst = apart;
						most = i;
					}
				}
				if (most > 0)
				{
					kept.Add(most);
					Between(from, most);
					Between(most, to);
				}
			}
			Between(0, line.Count - 1);
			var made = new int[kept.Count];
			kept.CopyTo(made);
			return made;
		}

		/// <summary>The same round an upright line: pairs of a height over its foot and how wide it is there.</summary>
		public void Lathe(int list, Vector3 foot, int sides, IReadOnlyList<Vector2> profile, Func<float, float, float> shape = null, float low = 0.75f, float squash = 1f, float yaw = 0f)
		{
			int first = Positions.Count;
			var line = new Vector3[profile.Count];
			var wide = new float[profile.Count];
			for (int i = 0; i < line.Length; i++)
			{
				line[i] = Vector3.up * profile[i].x;
				wide[i] = Mathf.Max(0.005f, profile[i].y);
			}
			// What the outline goes round, up on the outside and down on the inside: which way out is.
			float holds = 0f;
			for (int i = 0; i + 1 < line.Length; i++)
			{
				holds += (line[i + 1].y - line[i].y) * (wide[i] * wide[i] + wide[i] * wide[i + 1] + wide[i + 1] * wide[i + 1]);
			}
			Turned(list, line, wide, sides, shape, low, 1f, true, holds < 0f ? -1f : 1f);
			Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
			for (int i = first; i < Positions.Count; i++)
			{
				Vector3 p = Positions[i], n = Normals[i];
				p.z *= squash;
				n.z /= squash;
				Positions[i] = foot + turn * p;
				Normals[i] = (turn * n).normalized;
			}
		}

		/// <summary>A round body whose skin is pushed in and out: a head, a skull. The way out of its middle says how far it goes there.</summary>
		public void Blob(int list, Vector3 middle, Quaternion turn, int sides, Func<Vector3, Vector3> skin, Func<Vector3, float> shade = null)
		{
			float broad = 0f;
			for (int k = 0; Afar && k < 6; k++)
			{
				Vector3 way = Vector3.zero;
				way[k / 2] = (k & 1) == 0 ? 1f : -1f;
				broad = Mathf.Max(broad, skin(way).magnitude);
			}
			if (Afar && broad < Speck)
			{
				return;
			}
			sides = Round(sides, broad);
			int rings = Math.Max(3, sides * 5 / 8), first = Positions.Count;
			var spots = new Vector3[(rings + 1) * sides];
			for (int r = 0; r <= rings; r++)
			{
				float b = Mathf.PI * r / rings;
				for (int i = 0; i < sides; i++)
				{
					float a = Mathf.PI * 2f * i / sides;
					var way = new Vector3(Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Cos(a) * Mathf.Sin(b));
					spots[r * sides + i] = skin(way);
					Point(Vector3.zero, Vector3.zero, shade != null ? shade(way) : 0.8f + 0.2f * way.y);
				}
			}
			for (int r = 0; r <= rings; r++)
			{
				for (int i = 0; i < sides; i++)
				{
					Vector3 round = spots[r * sides + (i + 1) % sides] - spots[r * sides + (i + sides - 1) % sides], down = spots[Math.Min(rings, r + 1) * sides + i] - spots[Math.Max(0, r - 1) * sides + i];
					Vector3 normal = Vector3.Cross(down, round);
					normal = normal.sqrMagnitude < 1e-12f ? (r == 0 ? Vector3.up : Vector3.down) : normal.normalized;
					Positions[first + r * sides + i] = middle + turn * spots[r * sides + i];
					Normals[first + r * sides + i] = turn * normal;
				}
			}
			List<int> into = Triangles[list];
			for (int r = 0; r < rings; r++)
			{
				for (int i = 0; i < sides; i++)
				{
					int a = first + r * sides + i, b = first + r * sides + (i + 1) % sides;
					into.Add(a);
					into.Add(a + sides);
					into.Add(b);
					into.Add(b);
					into.Add(a + sides);
					into.Add(b + sides);
				}
			}
		}

		private static readonly Vector3[] ball = Ball();
		private static readonly int[] ballFaces =
		{
			0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
			3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
		};

		private static Vector3[] Ball()
		{
			float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
			var made = new[]
			{
				new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
				new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
			};
			for (int i = 0; i < made.Length; i++)
			{
				made[i].Normalize();
			}
			return made;
		}

		/// <summary>A broken stone with flat faces: a ball pushed in and out, every face its own.</summary>
		/// <param name="ground">Whether what lies level on top wears the ground.</param>
		/// <param name="small">Whether it is so small that a few faces are enough.</param>
		public void Stone(int list, Vector3 middle, Vector3 half, float yaw, int seed, float broken = 0.35f, bool ground = false, bool small = false)
		{
			if (Afar && Mathf.Max(half.x, Mathf.Max(half.y, half.z)) < Speck * 3f)
			{
				return;
			}
			Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
			Vector3 Out(Vector3 way)
			{
				float push = 1f - broken + 2f * broken * SculptNoise.Solid(way.x * 1.7f + 9f, way.y * 1.7f + 5f, way.z * 1.7f + 2f, seed);
				// Struck off flat here and there.
				push = Mathf.Min(push, 0.92f + 0.25f * SculptNoise.Hash((int)(way.x * 2.4f + 10f), (int)(way.y * 2.4f + 10f), (int)(way.z * 2.4f + 10f), seed));
				return middle + turn * new Vector3(way.x * half.x * push, way.y * half.y * push, way.z * half.z * push);
			}
			void Face(Vector3 a, Vector3 b, Vector3 c)
			{
				Vector3 pa = Out(a), pb = Out(b), pc = Out(c), normal = Vector3.Cross(pb - pa, pc - pa).normalized;
				bool top = ground && Mathf.Abs(normal.y) > 0.72f && (pa.y + pb.y + pc.y) / 3f > middle.y;
				Three(top ? Ground : list, pa, pb, pc, middle, 0.72f + 0.28f * Mathf.Clamp01((pa.y - middle.y) / half.y * 0.5f + 0.6f));
			}
			for (int i = 0; i < ballFaces.Length; i += 3)
			{
				Vector3 a = ball[ballFaces[i]], b = ball[ballFaces[i + 1]], c = ball[ballFaces[i + 2]];
				if (Far || small)
				{
					Face(a, b, c);
					continue;
				}
				Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
				Face(a, ab, ca);
				Face(b, bc, ab);
				Face(c, ca, bc);
				Face(ab, bc, ca);
			}
		}

		/// <summary>As the plain arrays a building joins.</summary>
		public SculptMesh Mesh()
		{
			var made = new SculptMesh { Positions = Positions.ToArray(), Normals = Normals.ToArray(), Tangents = new Vector4[Positions.Count], Uv = new Vector2[Positions.Count], Shade = Shade.ToArray(), Triangles = new int[Lists][] };
			for (int i = 0; i < made.Tangents.Length; i++)
			{
				// No side of its own: the pattern lies by the place, from three ways.
				made.Tangents[i] = new Vector4(1f, 0f, 0f, 0f);
			}
			for (int i = 0; i < Lists; i++)
			{
				made.Triangles[i] = Triangles[i].ToArray();
			}
			return made;
		}

		// ── What stops a body ─────────────────────────────────────────

		/// <summary>An upright post nobody walks through.</summary>
		public void Stop(Vector3 foot, float high, float wide, int sides = 6, float yaw = 0f)
		{
			int first = SolidPositions.Count;
			for (int i = 0; i < sides; i++)
			{
				float a = (yaw + 360f * i / sides) * Mathf.Deg2Rad;
				var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * wide;
				SolidPositions.Add(foot + way);
				SolidPositions.Add(foot + way + Vector3.up * high);
			}
			for (int i = 0; i < sides; i++)
			{
				int a = first + i * 2, b = first + (i + 1) % sides * 2;
				SolidTriangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
				if (i > 0 && i + 1 < sides)
				{
					SolidTriangles.AddRange(new[] { first + 1, b + 1, a + 1 });
				}
			}
		}

		/// <summary>A block nobody walks through. One that <paramref name="stands"/> on something needs no underside.</summary>
		public void Stop(Vector3 middle, Vector3 half, float yaw, bool stands = false)
		{
			Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
			int first = SolidPositions.Count;
			for (int i = 0; i < 8; i++)
			{
				SolidPositions.Add(middle + turn * new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z));
			}
			for (int i = 0; i < blockFaces.Length; i += 3)
			{
				if (!stands || ((blockFaces[i] | blockFaces[i + 1] | blockFaces[i + 2]) & 2) != 0)
				{
					SolidTriangles.Add(first + blockFaces[i]);
					SolidTriangles.Add(first + blockFaces[i + 1]);
					SolidTriangles.Add(first + blockFaces[i + 2]);
				}
			}
		}

		/// <summary>What stops a body in another stops one in this.</summary>
		public void Stop(WorkMesh other)
		{
			int first = SolidPositions.Count;
			SolidPositions.AddRange(other.SolidPositions);
			foreach (int corner in other.SolidTriangles)
			{
				SolidTriangles.Add(first + corner);
			}
		}

		/// <summary>Everything that is seen of another stops a body in this.</summary>
		public void StopAsSeen(WorkMesh other)
		{
			// Faces have corners of their own for the light; one for all of them is enough here.
			var known = new Dictionary<Vector3Int, int>();
			int Corner(Vector3 at)
			{
				var key = new Vector3Int(Mathf.RoundToInt(at.x * 50f), Mathf.RoundToInt(at.y * 50f), Mathf.RoundToInt(at.z * 50f));
				if (!known.TryGetValue(key, out int corner))
				{
					known.Add(key, corner = SolidPositions.Count);
					SolidPositions.Add(at);
				}
				return corner;
			}
			foreach (List<int> list in other.Triangles)
			{
				for (int i = 0; i + 2 < list.Count; i += 3)
				{
					int a = Corner(other.Positions[list[i]]), b = Corner(other.Positions[list[i + 1]]), c = Corner(other.Positions[list[i + 2]]);
					if (a != b && b != c && c != a)
					{
						SolidTriangles.Add(a);
						SolidTriangles.Add(b);
						SolidTriangles.Add(c);
					}
				}
			}
		}

		/// <summary>The foot of another, as high as one jumps and twice again, stops a body in this: a trunk, not its crown.</summary>
		public void StopFoot(WorkMesh other, Vector3 foot)
		{
			const int Sides = 8;
			const float Low = 2.5f, High = 7f, Most = 4f;
			float wide = 0f, top = 0f;
			foreach (Vector3 at in other.Positions)
			{
				float up = at.y - foot.y;
				if (up <= Low)
				{
					wide = Mathf.Max(wide, new Vector2(at.x - foot.x, at.z - foot.z).magnitude);
				}
				top = Mathf.Max(top, up);
			}
			if (wide > 0.1f && top > 0.3f)
			{
				Stop(foot - Vector3.up * 0.5f, Mathf.Min(top, High) + 0.5f, Mathf.Min(wide, Most), Sides);
			}
		}

		private static readonly int[] blockFaces = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5, 2, 6, 7, 2, 7, 3, 0, 1, 5, 0, 5, 4 };
	}
}
