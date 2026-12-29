using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What the things that shine by themselves in a great area are made of.</summary>
	public enum GlowKind : byte
	{
		/// <summary>Crystal, ice, glass: clear, with a light in its heart.</summary>
		Crystal,
		/// <summary>Lamps, windows, embers, runes cut in stone: an even light.</summary>
		Lamp,
		/// <summary>What falls: molten rock, water, sand, light. The surface below says which.</summary>
		Fall,
		/// <summary>A beam of light in the air, a ring, a veil: seen through.</summary>
		Beam,
		/// <summary>What does not shine but has a colour of its own: leaves, bone, cloth, gold. Lit like the stone round it.</summary>
		Paint,
	}

	/// <summary>
	/// One mesh of things that shine by themselves. They may turn round a line, rise and sink: the shader moves them by the fires'
	/// clock, so everybody sees them in the same place and nothing is sent.
	/// </summary>
	public sealed class GlowMesh
	{
		public readonly List<Vector3> Positions = new List<Vector3>(), Normals = new List<Vector3>();
		/// <summary>
		/// Linear light, over 1 where it is bright; w how bright its heart is against its rim, or how much of a beam is seen. Of paint
		/// its colour, and w how many metres it sways, or under 0 when it is metal.
		/// </summary>
		public readonly List<Vector4> Colours = new List<Vector4>();
		/// <summary>Metres across and along; for a beam 0..1 across.</summary>
		public readonly List<Vector2> Uv = new List<Vector2>();
		/// <summary>What it turns round, and how fast: whole numbers, 1 a turn in about a hundred seconds.</summary>
		public readonly List<Vector4> Pivots = new List<Vector4>();
		/// <summary>The line it turns round, and how many metres it rises and sinks.</summary>
		public readonly List<Vector4> Axes = new List<Vector4>();
		public readonly List<int> Triangles = new List<int>();

		/// <summary>How what is added next moves.</summary>
		public Vector4 Pivot = Vector4.zero, Axis = new Vector4(0f, 1f, 0f, 0f);
		public Vector4 Colour = Vector4.one;

		/// <summary>Emptied, to be filled again.</summary>
		public void Clear()
		{
			Positions.Clear();
			Normals.Clear();
			Colours.Clear();
			Uv.Clear();
			Pivots.Clear();
			Axes.Clear();
			Triangles.Clear();
			Still();
		}

		/// <summary>Whether a point goes round or up and down.</summary>
		public bool Moves(int point) => Pivots[point].w != 0f || Axes[point].w != 0f;

		public void Still()
		{
			Pivot = Vector4.zero;
			Axis = new Vector4(0f, 1f, 0f, 0f);
		}

		public int Point(Vector3 at, Vector3 normal, Vector2 uv, float bright = 1f)
		{
			Positions.Add(at);
			Normals.Add(normal);
			Uv.Add(uv);
			Colours.Add(new Vector4(Colour.x * bright, Colour.y * bright, Colour.z * bright, Colour.w));
			Pivots.Add(Pivot);
			Axes.Add(Axis);
			return Positions.Count - 1;
		}

		public void Three(int a, int b, int c)
		{
			Triangles.Add(a);
			Triangles.Add(b);
			Triangles.Add(c);
		}

		/// <summary>A flat face that looks away from a point inside.</summary>
		public void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, float low = 1f, float high = 1f)
		{
			Vector3 normal = Vector3.Cross(c - a, d - b);
			if (Vector3.Dot(normal, (a + b + c + d) * 0.25f - inside) < 0f)
			{
				(b, d) = (d, b);
				normal = -normal;
			}
			normal.Normalize();
			int first = Point(a, normal, new Vector2(0f, 0f), low);
			Point(b, normal, new Vector2(1f, 0f), low);
			Point(c, normal, new Vector2(1f, 1f), high);
			Point(d, normal, new Vector2(0f, 1f), high);
			Three(first, first + 1, first + 2);
			Three(first, first + 2, first + 3);
		}

		/// <summary>A six-sided crystal from its foot out, with a point: brightest at its foot.</summary>
		public void Crystal(Vector3 foot, Vector3 way, float high, float wide, float turn, int sides = 6)
		{
			way.Normalize();
			Vector3 side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(way, side), middle = foot + way * (high * 0.5f), tip = foot + way * high;
			float shoulder = high - wide * 1.7f;
			for (int i = 0; i < sides; i++)
			{
				Vector3 Out(int k)
				{
					float a = (turn + 360f * k / sides) * Mathf.Deg2Rad;
					// No crystal is even: every other side is broader.
					return (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * (wide * ((k & 1) == 0 ? 1f : 0.86f));
				}
				Vector3 a = Out(i), b = Out((i + 1) % sides), footA = foot + a * 0.82f, footB = foot + b * 0.82f, headA = foot + way * shoulder + a, headB = foot + way * shoulder + b;
				Four(footA, footB, headB, headA, middle, 1f, 0.42f);
				Vector3 normal = Vector3.Cross(headB - headA, tip - headA).normalized;
				bool turned = Vector3.Dot(normal, headA - middle) < 0f;
				normal = turned ? -normal : normal;
				int first = Point(headA, normal, new Vector2(0f, 0f), 0.5f);
				Point(turned ? tip : headB, normal, new Vector2(1f, 0f), 0.6f);
				Point(turned ? headB : tip, normal, new Vector2(0.5f, 1f), 0.75f);
				Three(first, first + 1, first + 2);
			}
		}

		/// <summary>A round rod through any points, as wide at each as it is said to be.</summary>
		public void Rod(IReadOnlyList<Vector3> line, IReadOnlyList<float> wide, int sides = 5)
		{
			int first = Positions.Count, rings = line.Count;
			Vector3 side = Vector3.zero;
			for (int r = 0; r < rings; r++)
			{
				Vector3 way = (line[Mathf.Min(rings - 1, r + 1)] - line[Mathf.Max(0, r - 1)]).normalized;
				side = r == 0 ? Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized : (side - way * Vector3.Dot(side, way)).normalized;
				Vector3 up = Vector3.Cross(way, side);
				for (int i = 0; i < sides; i++)
				{
					float a = Mathf.PI * 2f * i / sides;
					Vector3 out_ = side * Mathf.Cos(a) + up * Mathf.Sin(a);
					Point(line[r] + out_ * wide[r], out_, new Vector2((float)i / sides, r));
				}
			}
			for (int r = 0; r + 1 < rings; r++)
			{
				for (int i = 0; i < sides; i++)
				{
					int a = first + r * sides + i, b = first + r * sides + (i + 1) % sides;
					Three(a, b, b + sides);
					Three(a, b + sides, a + sides);
				}
			}
		}

		/// <summary>A blade or a leaf: narrow at both ends, bent over by its own weight. <paramref name="sway"/> is how far its tip moves.</summary>
		public void Leaf(Vector3 root, Vector3 way, float length, float wide, float droop, float sway, int parts = 3)
		{
			Vector4 own = Colour;
			Vector3 side = Vector3.Cross(way, Vector3.up);
			side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
			Vector3 at = root;
			int last = -1;
			for (int i = 0; i <= parts; i++)
			{
				float t = (float)i / parts, half = wide * Mathf.Sin(Mathf.PI * Mathf.Clamp(0.12f + 0.88f * t, 0f, 1f)) * 0.5f, bright = 0.55f + 0.45f * t;
				Vector3 normal = Vector3.Cross(side, way).normalized;
				Colour = new Vector4(own.x, own.y, own.z, sway * t * t);
				if (i == parts)
				{
					// Its tip is one point.
					int tip = Point(at, normal, new Vector2(0.5f, t), bright);
					Three(last, last + 1, tip);
					break;
				}
				int a = Point(at - side * half, normal, new Vector2(0f, t), bright), b = Point(at + side * half, normal, new Vector2(1f, t), bright);
				if (last >= 0)
				{
					Three(last, last + 1, b);
					Three(last, b, a);
				}
				last = a;
				at += way * (length / parts);
				way = (way + Vector3.down * (droop / parts)).normalized;
			}
			Colour = own;
		}

		public void Block(Vector3 middle, Vector3 half, Quaternion turn)
		{
			for (int axis = 0; axis < 3; axis++)
			{
				int u = (axis + 1) % 3, v = (axis + 2) % 3;
				for (int way = -1; way <= 1; way += 2)
				{
					Vector3 Corner(float a, float b)
					{
						Vector3 p = Vector3.zero;
						p[axis] = way * half[axis];
						p[u] = a * half[u];
						p[v] = b * half[v];
						return middle + turn * p;
					}
					Four(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), middle);
				}
			}
		}

		public void Ball(Vector3 middle, float wide, int sides = 14)
		{
			int rings = sides / 2, first = Positions.Count;
			for (int r = 0; r <= rings; r++)
			{
				float b = Mathf.PI * r / rings;
				for (int i = 0; i <= sides; i++)
				{
					float a = Mathf.PI * 2f * i / sides;
					var way = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
					Point(middle + way * wide, way, new Vector2((float)i / sides, (float)r / rings));
				}
			}
			for (int r = 0; r < rings; r++)
			{
				for (int i = 0; i < sides; i++)
				{
					int a = first + r * (sides + 1) + i, b = a + 1, c = a + sides + 2, d = a + sides + 1;
					Three(a, b, c);
					Three(a, c, d);
				}
			}
		}

		/// <summary>A hoop round a line: flat bands of light, or of what is cut in it.</summary>
		public void Hoop(Vector3 middle, Quaternion turn, float wide, float broad, float thick, int parts, float gaps = 0f, int seed = 0)
		{
			for (int i = 0; i < parts; i++)
			{
				if (gaps > 0f && SculptNoise.Hash(i, 7, 3, seed) < gaps)
				{
					continue;
				}
				Vector3 Spot(int k, float r, float y)
				{
					float a = Mathf.PI * 2f * k / parts;
					return middle + turn * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
				}
				Vector3 inside = (Spot(i, wide, 0f) + Spot(i + 1, wide, 0f)) * 0.5f;
				float near = wide - broad * 0.5f, far = wide + broad * 0.5f, t = thick * 0.5f;
				Four(Spot(i, near, t), Spot(i, far, t), Spot(i + 1, far, t), Spot(i + 1, near, t), inside);
				Four(Spot(i, near, -t), Spot(i, far, -t), Spot(i + 1, far, -t), Spot(i + 1, near, -t), inside);
				Four(Spot(i, far, -t), Spot(i, far, t), Spot(i + 1, far, t), Spot(i + 1, far, -t), inside);
				Four(Spot(i, near, -t), Spot(i, near, t), Spot(i + 1, near, t), Spot(i + 1, near, -t), inside);
			}
		}

		/// <summary>A beam in the air: sheets through its line that fade towards their edges.</summary>
		public void Beam(Vector3 from, Vector3 to, float narrow, float broad, int sheets)
		{
			Vector3 way = (to - from).normalized, side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(way, side);
			for (int i = 0; i < sheets; i++)
			{
				float a = Mathf.PI * i / sheets;
				Vector3 out_ = side * Mathf.Cos(a) + up * Mathf.Sin(a), normal = Vector3.Cross(out_, way);
				int first = Point(from - out_ * narrow, normal, new Vector2(0f, 0f));
				Point(from + out_ * narrow, normal, new Vector2(1f, 0f));
				Point(to + out_ * broad, normal, new Vector2(1f, 1f));
				Point(to - out_ * broad, normal, new Vector2(0f, 1f));
				Three(first, first + 1, first + 2);
				Three(first, first + 2, first + 3);
			}
		}

		/// <summary>What falls: a sheet that leaves a lip, bends over and goes down, wider the farther it falls.</summary>
		public void Fall(Vector3 lip, Vector3 out_, float down, float wide, int seed)
		{
			Vector3 side = Vector3.Cross(Vector3.up, out_).normalized;
			const int Across = 6;
			int rows = Mathf.Clamp(Mathf.CeilToInt(down / 1.4f), 4, 32), first = Positions.Count;
			for (int r = 0; r <= rows; r++)
			{
				float t = (float)r / rows, fall = t * t * down * 0.35f + t * down * 0.65f, far = Mathf.Min(1.6f, Mathf.Sqrt(fall) * 0.42f), foot = 0.45f * Mathf.Pow(t, 16f);
				for (int i = 0; i <= Across; i++)
				{
					float u = (float)i / Across * 2f - 1f, spread = wide * (0.62f + 0.14f * t + foot + 0.05f * SculptNoise.Flat(r * 0.7f, i * 0.9f, seed));
					// Round in front, like a pipe cut lengthwise.
					Vector3 at = lip + side * (u * spread) + out_ * (far + (0.42f + foot) * wide * (1f - u * u) - 0.14f * wide) + Vector3.down * fall;
					// How far across, and how much of the way down: its edges are torn by these.
					Pivot = new Vector4(u, t, 0f, 0f);
					Point(at, (out_ + side * (u * 0.9f)).normalized, new Vector2(u * spread + seed % 17, fall), 1f);
				}
			}
			Pivot = Vector4.zero;
			for (int r = 0; r < rows; r++)
			{
				for (int i = 0; i < Across; i++)
				{
					int a = first + r * (Across + 1) + i, b = a + 1, c = a + Across + 2, d = a + Across + 1;
					Three(a, b, c);
					Three(a, c, d);
				}
			}
		}
	}
}
