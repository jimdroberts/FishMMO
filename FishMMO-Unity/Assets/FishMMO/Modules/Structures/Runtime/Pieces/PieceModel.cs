using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What a face of a built-in piece is made of. Each is one material, so a baked house draws in as many calls as it uses
	/// surfaces. Numbers are stored in styles: append, never renumber.
	/// </summary>
	public enum Surface : byte
	{
		Plaster = 0,
		Timber = 1,
		Planks = 2,
		Board = 3,
		Stone = 4,
		StoneTrim = 5,
		Flagstone = 6,
		Brick = 7,
		Shingle = 8,
		Thatch = 9,
		Log = 10,
		Paint = 11,
		Glass = 12,
		/// <summary>Small things: every colour they need lies in one picture (<see cref="Swatch"/>).</summary>
		Props = 13,
		Furniture = 14,
		Marble = 15,
		Sandstone = 16,
		/// <summary>Split slate, laid in courses.</summary>
		Slate = 17,
		Ice = 18,
		Adobe = 19,
		/// <summary>Canes running along u.</summary>
		Bamboo = 20,
		/// <summary>Reeds or rushes running along v, bound in bands.</summary>
		Reed = 21,
		Bone = 22,
		/// <summary>Forged iron.</summary>
		Metal = 23,
		Gilded = 24,
		/// <summary>Woven cloth in the palette's first dye.</summary>
		Cloth = 25,
		/// <summary>Woven cloth in the palette's second dye.</summary>
		ClothTrim = 26,
		/// <summary>Laid rope running along u.</summary>
		Rope = 27,
		Moss = 28,
		/// <summary>Shines a little by itself in the palette's glow.</summary>
		Crystal = 29,
		Coral = 30,
		Obsidian = 31,
		/// <summary>Dark volcanic stone in courses.</summary>
		Basalt = 32,
		/// <summary>Round clay tiles, running down the slope along v.</summary>
		RoofTile = 33,
		/// <summary>Snow lying on something.</summary>
		Snow = 34,
		/// <summary>Bare trodden earth, sand or ash, by the palette.</summary>
		Earth = 35,
		/// <summary>Copper gone green.</summary>
		Copper = 36,
		/// <summary>Rock nobody has cut.</summary>
		Rock = 37,
		/// <summary>Shines by itself in the palette's glow: runes, portals, lit panes.</summary>
		Glow = 38,
		StainedGlass = 39,
		/// <summary>Palm leaves or banana leaves laid as a roof, running along v.</summary>
		Palm = 40,
		/// <summary>Ship's planks and tarred timber.</summary>
		Tarred = 41,
		/// <summary>Woven withies or mats.</summary>
		Wattle = 42,
		/// <summary>Hides sewn together.</summary>
		Hide = 43,
		/// <summary>Undyed sailcloth, sewn from panels running along v: sails, tents, awnings.</summary>
		Canvas = 44,
		/// <summary>Fine even stone without joints, in the palette's trim colour: statues, columns, carved work.</summary>
		Carved = 45,
		/// <summary>Clear ice without joints, cracked here and there.</summary>
		ClearIce = 46,
		/// <summary>Loose dried grass, its stalks lying every way.</summary>
		Hay = 47,
		/// <summary>Small leaves close together, in the palette's leaf colour: vines, vegetable rows, brushwood.</summary>
		Leaves = 48,
		/// <summary>The small things of a place nobody lives in: <see cref="Props"/> without its flames and embers. No piece is made with it.</summary>
		PropsCold = 49,
		/// <summary>Every surface at once, for the farthest look: each has its own colour in one small picture (<see cref="PieceFar"/>). No piece is made with it.</summary>
		Far = 50,
	}

	/// <summary>A colour in the props picture, an 8 × 4 sheet.</summary>
	public enum Swatch : byte
	{
		Iron = 0, Brass = 1, Red = 2, Blue = 3, Green = 4, Cream = 5, Straw = 6, Ember = 7,
		Flame = 8, Soot = 9, Leaf = 10, FlowerPink = 11, FlowerWhite = 12, FlowerYellow = 13, Leather = 14, Clay = 15,
		BookRed = 16, BookBlue = 17, BookGreen = 18, Paper = 19, Purple = 20, Wax = 21, Sack = 22, Linen = 23,
		Rope = 24, Water = 25, Bread = 26, Apple = 27, Steel = 28, Gold = 29, Earth = 30, Moss = 31,
	}

	/// <summary>The faces of one surface.</summary>
	public sealed class MeshPart
	{
		public readonly List<Vector3> Positions = new List<Vector3>();
		public readonly List<Vector3> Normals = new List<Vector3>();
		public readonly List<Vector2> Uvs = new List<Vector2>();
		public readonly List<int> Triangles = new List<int>();
	}

	/// <summary>A solid box of a piece, in the piece's own space. A slope tips its far end (−z) up: a ramp under stairs.</summary>
	[Serializable]
	public struct SolidBox
	{
		public Vector3 Centre;
		public Vector3 Size;

		/// <summary>Turn about x, degrees: positive lifts the −z end.</summary>
		public float Tilt;

		/// <summary>Turns about y and z, degrees, in the engine's order: about z, then x, then y.</summary>
		public float Yaw, Roll;

		public SolidBox(Vector3 centre, Vector3 size, float tilt = 0f, float yaw = 0f, float roll = 0f)
		{
			Centre = centre;
			Size = size;
			Tilt = tilt;
			Yaw = yaw;
			Roll = roll;
		}

		/// <summary>True when it stands square in its piece.</summary>
		public bool Upright => Tilt == 0f && Yaw == 0f && Roll == 0f;

		public Rotation Turn => Rotation.Euler(Tilt, Yaw, Roll);
	}

	/// <summary>Something a piece brings to life: a flame, a lamp, smoke.</summary>
	public enum MarkKind : byte
	{
		/// <summary>A lamp or lantern: lit after dark.</summary>
		Lantern = 0,
		/// <summary>An open torch flame.</summary>
		Torch = 1,
		Candle = 2,
		/// <summary>A hearth or camp fire on the ground.</summary>
		Fire = 3,
		/// <summary>A fire in a bowl or basket.</summary>
		Brazier = 4,
		/// <summary>A window with people behind it: warm light after dark.</summary>
		Window = 5,
		/// <summary>A steady light that is no fire: crystals, runes, portals.</summary>
		Magic = 6,
		/// <summary>Smoke out of a chimney, a vent or a kiln.</summary>
		Smoke = 7,
		/// <summary>Sparks from a forge or a great fire.</summary>
		Embers = 8,
		/// <summary>Falling water.</summary>
		Drip = 9,
	}

	/// <summary>A mark in a piece's or a building's own space.</summary>
	[Serializable]
	public struct StructureMark
	{
		public MarkKind Kind;
		public Vector3 Position;

		/// <summary>1 is the usual size of its kind.</summary>
		public float Size;

		/// <summary>The light's colour; no alpha leaves the kind's own.</summary>
		public Color32 Colour;

		public StructureMark(MarkKind kind, Vector3 position, float size = 1f, Color32 colour = default)
		{
			Kind = kind;
			Position = position;
			Size = size;
			Colour = colour;
		}
	}

	/// <summary>A piece's geometry: faces by surface, solid boxes, and the holes left on purpose.</summary>
	public sealed class PieceModel
	{
		public readonly SortedDictionary<Surface, MeshPart> Parts = new SortedDictionary<Surface, MeshPart>();
		public readonly List<SolidBox> Solids = new List<SolidBox>();

		/// <summary>Doorways and open arches, as flat boxes: where daylight is allowed in.</summary>
		public readonly List<SolidBox> Openings = new List<SolidBox>();

		/// <summary>Flames, lamps and smoke the piece brings with it.</summary>
		public readonly List<StructureMark> Marks = new List<StructureMark>();

		/// <summary>True when there is nothing to see: a small thing on a far level.</summary>
		public bool Empty => TriangleCount == 0;

		private bool? magic;

		/// <summary>
		/// True when its magic is of a kind that burns on in a ruin. Eyes and lenses painted as fire go out with the other fires,
		/// and a light without them would come from nowhere.
		/// </summary>
		public bool MagicLasts
		{
			get
			{
				if (magic == null) magic = Parts.ContainsKey(Surface.Glow) || Parts.ContainsKey(Surface.Crystal) || !PaintsFire();
				return magic.Value;
			}
		}

		private bool PaintsFire()
		{
			if (!Parts.TryGetValue(Surface.Props, out MeshPart part)) return false;
			for (int i = 0; i < part.Triangles.Count; i += 3)
			{
				// A swatch has its own square on the sheet of eight by four.
				Vector2 uv = part.Uvs[part.Triangles[i]];
				var worn = (Swatch)((int)(uv.x * 8f) + 8 * (int)((1f - uv.y) * 4f));
				if (worn == Swatch.Flame || worn == Swatch.Ember) return true;
			}
			return false;
		}

		private bool measured;
		private Vector3 low, high;

		/// <summary>The corners of the box round every face. Measured once: ask only when the piece is finished.</summary>
		public void Extent(out Vector3 from, out Vector3 to)
		{
			if (!measured)
			{
				var a = new Vector3(1e9f, 1e9f, 1e9f);
				Vector3 b = a * -1f;
				foreach (MeshPart part in Parts.Values)
				{
					foreach (Vector3 p in part.Positions)
					{
						a = Vector3.Min(a, p);
						b = Vector3.Max(b, p);
					}
				}
				low = a.x > b.x ? Vector3.zero : a;
				high = a.x > b.x ? Vector3.zero : b;
				measured = true;
			}
			from = low;
			to = high;
		}

		public int TriangleCount
		{
			get
			{
				int count = 0;
				foreach (MeshPart part in Parts.Values)
				{
					count += part.Triangles.Count / 3;
				}
				return count;
			}
		}
	}

	/// <summary>Builds the chunky, soft-edged solids the built-in pieces are made of.</summary>
	/// <remarks>
	/// Pure list work, so the pieces can be made and judged without the engine running. Level 0 is what a player stands next
	/// to: edges are bevelled and lit as if rounded. Level 1 drops bevels and small parts, level 2 keeps the outline.
	/// </remarks>
	public sealed partial class PieceBuilder
	{
		[Flags]
		public enum Faces
		{
			None = 0, Right = 1, Left = 2, Top = 4, Bottom = 8, Front = 16, Back = 32,
			Sides = Right | Left, Ends = Top | Bottom, All = 63,
		}

		public readonly PieceModel Model = new PieceModel();
		public readonly int Level;
		private readonly StructureRandom random;

		private Surface surface;
		private Swatch swatch;
		private MeshPart part;

		public PieceBuilder(int level, int seed)
		{
			Level = level;
			random = new StructureRandom(seed, 91u);
		}

		/// <summary>True on the nearest level: small parts belong only there.</summary>
		public bool Fine => Level == 0;

		/// <summary>True on the two nearer levels.</summary>
		public bool Middling => Level <= 1;

		public StructureRandom Random => random;

		public PieceBuilder Use(Surface next)
		{
			surface = next;
			if (!Model.Parts.TryGetValue(next, out part))
			{
				Model.Parts[next] = part = new MeshPart();
			}
			return this;
		}

		public PieceBuilder Use(Swatch next)
		{
			Use(Surface.Props);
			swatch = next;
			return this;
		}

		// ── What a player bumps into ──

		public void Solid(Vector3 centre, Vector3 size, float tilt = 0f, float yaw = 0f)
		{
			if (!moved)
			{
				Model.Solids.Add(new SolidBox(centre, size, tilt, yaw));
				return;
			}
			Vector3 angles = place.Turn.Of(Rotation.Euler(tilt, yaw, 0f)).Angles();
			var grown = new Vector3(size.x * Math.Abs(place.Scale.x), size.y * Math.Abs(place.Scale.y), size.z * Math.Abs(place.Scale.z));
			Model.Solids.Add(new SolidBox(place.Point(centre), grown, Tidy(angles.x), Tidy(angles.y), Tidy(angles.z)));
		}

		private static float Tidy(float angle)
		{
			float whole = (float)Math.Round(angle);
			return Math.Abs(angle - whole) < 1e-3f ? whole : angle;
		}

		/// <summary>A flame, a lamp or smoke that belongs to the piece.</summary>
		public void Mark(MarkKind kind, Vector3 at, float size = 1f, Color32 colour = default) => Model.Marks.Add(new StructureMark(kind, place.Point(at), size, colour));

		// ── Working in a space of its own ──

		private struct Place
		{
			public Vector3 At, Scale;
			public Rotation Turn;
			public Vector3 Point(Vector3 p) => At + Turn.Apply(Vector3.Scale(p, Scale));
		}

		private Place place = new Place { Scale = new Vector3(1f, 1f, 1f), Turn = Rotation.None };
		private bool moved, mirrored;
		private readonly Stack<Place> places = new Stack<Place>();

		/// <summary>
		/// Everything made until the matching <see cref="Pop"/> is stretched, turned (degrees, the engine's order) and moved. A
		/// negative scale mirrors.
		/// </summary>
		public void Push(Vector3 at, Vector3 angles = default, Vector3? scale = null)
		{
			places.Push(place);
			Vector3 s = scale ?? new Vector3(1f, 1f, 1f);
			place = new Place { At = place.Point(at), Turn = place.Turn.Of(Rotation.Euler(angles.x, angles.y, angles.z)), Scale = Vector3.Scale(place.Scale, s) };
			Moved();
		}

		public void Pop()
		{
			place = places.Pop();
			Moved();
		}

		private void Moved()
		{
			moved = places.Count > 0;
			mirrored = place.Scale.x * place.Scale.y * place.Scale.z < 0f;
		}

		private Vector3 Lean(Vector3 normal)
		{
			var stretched = new Vector3(normal.x / place.Scale.x, normal.y / place.Scale.y, normal.z / place.Scale.z);
			return StructureMath.Unit(place.Turn.Apply(stretched));
		}

		public void SolidBetween(float x0, float y0, float z0, float x1, float y1, float z1)
		{
			Solid(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
		}

		/// <summary>A ramp whose top runs from (z0, y0) up to (z1, y1), z1 &lt; z0.</summary>
		public void Ramp(float halfWidth, float z0, float y0, float z1, float y1, float thickness)
		{
			float run = z0 - z1, rise = y1 - y0;
			float length = (float)Math.Sqrt(run * run + rise * rise);
			float tilt = (float)(Math.Atan2(rise, run) * 180.0 / Math.PI);
			// The middle of the top face, then half the thickness straight into the slope.
			var normal = new Vector3(0f, run / length, rise / length);
			var top = new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
			Solid(top - normal * (thickness * 0.5f), new Vector3(halfWidth * 2f, thickness, length), tilt);
		}

		public void Opening(float x0, float y0, float x1, float y1)
		{
			Vector3 angles = place.Turn.Angles();
			Model.Openings.Add(new SolidBox(place.Point(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f)), new Vector3((x1 - x0) * Math.Abs(place.Scale.x), (y1 - y0) * Math.Abs(place.Scale.y), 0.02f), Tidy(angles.x), Tidy(angles.y), Tidy(angles.z)));
		}

		// ── Faces ──

		private Vector2 Map(Vector3 p, Vector3 normal, Vector3 origin, int grain)
		{
			float ax = Math.Abs(normal.x), ay = Math.Abs(normal.y), az = Math.Abs(normal.z);
			Vector3 q = p - origin;
			Vector2 uv;
			if (grain >= 0)
			{
				// Along the grain first, then whichever way is left across the face.
				float along = grain == 0 ? q.x : grain == 1 ? q.y : q.z;
				float across;
				if (grain == 0) across = az >= ay ? q.y : q.z;
				else if (grain == 1) across = az >= ax ? q.x : q.z;
				else across = ay >= ax ? q.x : q.y;
				uv = new Vector2(along, across);
			}
			else if (ay >= ax && ay >= az) uv = new Vector2(q.x, q.z);
			else if (ax >= az) uv = new Vector2(normal.x > 0f ? -q.z : q.z, q.y);
			else uv = new Vector2(normal.z > 0f ? q.x : -q.x, q.y);
			return uv;
		}

		private Vector2 Finish(Vector2 metres)
		{
			if (surface == Surface.Props)
			{
				// Inside the swatch's own square of the sheet, clear of its neighbours.
				float u = Fold(metres.x), v = Fold(metres.y);
				int i = (int)swatch;
				return new Vector2((i % 8 + 0.1f + 0.8f * u) / 8f, 1f - (i / 8 + 0.9f - 0.8f * v) / 4f);
			}
			float size = TileSize(surface);
			return new Vector2(metres.x / size, metres.y / size);
		}

		private static float Fold(float value)
		{
			float f = value - (float)Math.Floor(value * 0.5f) * 2f;
			return f > 1f ? 2f - f : f;
		}

		/// <summary>How many metres one repeat of a surface's picture spans.</summary>
		public static float TileSize(Surface surface) => 2f;

		/// <summary>A flat face with corners in order round it, seen from its lit side clockwise.</summary>
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
		{
			Vector3 normal = Normal(a, b, c);
			if (normal == Vector3.zero) normal = Normal(a, c, d);
			int i = part.Positions.Count;
			Vertex(a, normal, ua);
			Vertex(b, normal, ub);
			Vertex(c, normal, uc);
			Vertex(d, normal, ud);
			Tri(i, i + 1, i + 2);
			Tri(i, i + 2, i + 3);
		}

		/// <summary>A flat face mapped straight on.</summary>
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int grain = -1)
		{
			Vector3 n = Normal(a, b, c);
			if (n == Vector3.zero) n = Normal(a, c, d);
			Quad(a, b, c, d, Map(a, n, Vector3.zero, grain), Map(b, n, Vector3.zero, grain), Map(c, n, Vector3.zero, grain), Map(d, n, Vector3.zero, grain));
		}

		public void Triangle(Vector3 a, Vector3 b, Vector3 c, int grain = -1)
		{
			Vector3 n = Normal(a, b, c);
			int i = part.Positions.Count;
			Vertex(a, n, Map(a, n, Vector3.zero, grain));
			Vertex(b, n, Map(b, n, Vector3.zero, grain));
			Vertex(c, n, Map(c, n, Vector3.zero, grain));
			Tri(i, i + 1, i + 2);
		}

		private static Vector3 Normal(Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 n = Vector3.Cross(b - a, c - a);
			float length = (float)Math.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z);
			return length < 1e-9f ? Vector3.zero : n * (1f / length);
		}

		private void Vertex(Vector3 p, Vector3 n, Vector2 metres)
		{
			part.Positions.Add(moved ? place.Point(p) : p);
			part.Normals.Add(moved ? Lean(n) : n);
			part.Uvs.Add(Finish(metres));
		}

		internal void Tri(int a, int b, int c)
		{
			if (mirrored) Raw(a, c, b);
			else Raw(a, b, c);
		}

		private void Raw(int a, int b, int c)
		{
			Vector3 pa = part.Positions[a], pb = part.Positions[b], pc = part.Positions[c];
			Vector3 cross = Vector3.Cross(pb - pa, pc - pa);
			if (cross.x * cross.x + cross.y * cross.y + cross.z * cross.z < 1e-14f) return;
			part.Triangles.Add(a);
			part.Triangles.Add(b);
			part.Triangles.Add(c);
		}

		/// <summary>A box between two corners. <paramref name="skip"/> leaves out faces nobody can see.</summary>
		public void Box(float x0, float y0, float z0, float x1, float y1, float z1, float bevel = 0f, int grain = -1, Faces skip = Faces.None, bool own = false)
		{
			Block(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
				new Vector3((x1 - x0) * 0.5f, 0f, 0f), new Vector3(0f, (y1 - y0) * 0.5f, 0f), new Vector3(0f, 0f, (z1 - z0) * 0.5f), bevel, grain, skip, own);
		}

		/// <summary>A beam from one point to another, <paramref name="width"/> across and <paramref name="height"/> along <paramref name="up"/>.</summary>
		public void Beam(Vector3 from, Vector3 to, float width, float height, Vector3 up, float bevel = 0.02f, Faces skip = Faces.None)
		{
			Vector3 along = to - from;
			float length = (float)Math.Sqrt(Vector3.Dot(along, along));
			if (length < 1e-4f) return;
			Vector3 z = along * (1f / length);
			Vector3 x = Vector3.Cross(up, z);
			x *= 1f / (float)Math.Sqrt(Vector3.Dot(x, x));
			Vector3 y = Vector3.Cross(z, x);
			Block((from + to) * 0.5f, x * (width * 0.5f), y * (height * 0.5f), z * (length * 0.5f), bevel, 2, skip, true);
		}

		/// <summary>
		/// A solid with soft edges, given by its middle and three half-axes (right-handed as x, y, z are in the engine).
		/// </summary>
		/// <param name="own">Maps the picture from the block's own corner with a random shift, so two beams never match.</param>
		public void Block(Vector3 centre, Vector3 hx, Vector3 hy, Vector3 hz, float bevel, int grain, Faces skip, bool own)
		{
			if (!Fine) bevel = 0f;
			float lx = Length(hx), ly = Length(hy), lz = Length(hz);
			if (lx < 1e-5f || ly < 1e-5f || lz < 1e-5f) return;
			Vector3 ux = hx * (1f / lx), uy = hy * (1f / ly), uz = hz * (1f / lz);
			bevel = Math.Min(bevel, 0.45f * Math.Min(lx, Math.Min(ly, lz)));
			Vector2 shift = own ? new Vector2(random.Range(16) * 0.125f, random.Range(16) * 0.125f) : Vector2.zero;

			// The corner of a face: the point pushed out along one axis and pulled in along the other two.
			Vector3 P(int sx, int sy, int sz, int axis)
			{
				float ax = lx - (axis == 0 ? 0f : bevel), ay = ly - (axis == 1 ? 0f : bevel), az = lz - (axis == 2 ? 0f : bevel);
				return centre + ux * (sx * ax) + uy * (sy * ay) + uz * (sz * az);
			}
			Vector2 Uv(Vector3 p, int axis)
			{
				Vector3 q = p - centre;
				var local = own
					? new Vector3(Vector3.Dot(q, ux), Vector3.Dot(q, uy), Vector3.Dot(q, uz))
					: new Vector3(Vector3.Dot(p, ux), Vector3.Dot(p, uy), Vector3.Dot(p, uz));
				var n = new Vector3(axis == 0 ? 1f : 0f, axis == 1 ? 1f : 0f, axis == 2 ? 1f : 0f);
				return Map(local, n, Vector3.zero, grain) + shift;
			}
			Vector3 Axis(int axis, int sign) => (axis == 0 ? ux : axis == 1 ? uy : uz) * sign;
			bool Skips(int axis, int sign) => (skip & (Faces)(1 << (axis * 2 + (sign > 0 ? 0 : 1)))) != 0;

			void Face(int axis, int sign)
			{
				if (Skips(axis, sign)) return;
				Vector3 n = Axis(axis, sign);
				Vector3 a, b, c, d;
				if (axis == 0)
				{
					a = P(sign, -1, -sign, 0); b = P(sign, 1, -sign, 0); c = P(sign, 1, sign, 0); d = P(sign, -1, sign, 0);
				}
				else if (axis == 1)
				{
					a = P(-1, sign, -sign, 1); b = P(-1, sign, sign, 1); c = P(1, sign, sign, 1); d = P(1, sign, -sign, 1);
				}
				else
				{
					a = P(sign, -1, sign, 2); b = P(sign, 1, sign, 2); c = P(-sign, 1, sign, 2); d = P(-sign, -1, sign, 2);
				}
				int i = part.Positions.Count;
				Vertex(a, n, Uv(a, axis));
				Vertex(b, n, Uv(b, axis));
				Vertex(c, n, Uv(c, axis));
				Vertex(d, n, Uv(d, axis));
				Out(i, i + 1, i + 2, n);
				Out(i, i + 2, i + 3, n);
			}
			void Out(int a, int b, int c, Vector3 n)
			{
				Vector3 cross = Vector3.Cross(part.Positions[b] - part.Positions[a], part.Positions[c] - part.Positions[a]);
				if (Vector3.Dot(cross, moved ? Lean(n) : n) >= 0f) Raw(a, b, c);
				else Raw(a, c, b);
			}

			for (int axis = 0; axis < 3; axis++)
			{
				Face(axis, 1);
				Face(axis, -1);
			}
			if (bevel < 1e-4f) return;

			// Edges: a strip between two faces, lit from one face's normal to the other's, which reads as rounded.
			for (int axis = 0; axis < 3; axis++)
			{
				int u = (axis + 1) % 3, v = (axis + 2) % 3;
				for (int su = -1; su <= 1; su += 2)
				{
					for (int sv = -1; sv <= 1; sv += 2)
					{
						if (Skips(u, su) || Skips(v, sv)) continue;
						int[] s = new int[3];
						s[u] = su;
						s[v] = sv;
						s[axis] = -1;
						Vector3 a = P(s[0], s[1], s[2], u), d = P(s[0], s[1], s[2], v);
						s[axis] = 1;
						Vector3 b = P(s[0], s[1], s[2], u), c = P(s[0], s[1], s[2], v);
						Vector3 nu = Axis(u, su), nv = Axis(v, sv);
						int i = part.Positions.Count;
						Vertex(a, nu, Uv(a, u));
						Vertex(b, nu, Uv(b, u));
						Vertex(c, nv, Uv(c, u));
						Vertex(d, nv, Uv(d, u));
						Out(i, i + 1, i + 2, nu + nv);
						Out(i, i + 2, i + 3, nu + nv);
					}
				}
			}
			for (int sx = -1; sx <= 1; sx += 2)
			{
				for (int sy = -1; sy <= 1; sy += 2)
				{
					for (int sz = -1; sz <= 1; sz += 2)
					{
						if (Skips(0, sx) || Skips(1, sy) || Skips(2, sz)) continue;
						int i = part.Positions.Count;
						Vector3 a = P(sx, sy, sz, 0), b = P(sx, sy, sz, 1), c = P(sx, sy, sz, 2);
						Vertex(a, Axis(0, sx), Uv(a, 0));
						Vertex(b, Axis(1, sy), Uv(b, 0));
						Vertex(c, Axis(2, sz), Uv(c, 0));
						Out(i, i + 1, i + 2, Axis(0, sx) + Axis(1, sy) + Axis(2, sz));
					}
				}
			}
		}

		private static float Length(Vector3 v) => (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);

		/// <summary>A round solid from one point to another, narrowing from one radius to the other.</summary>
		public void Round(Vector3 from, Vector3 to, float r0, float r1, int sides, bool capFrom = true, bool capTo = true)
		{
			if (Level == 1) sides = Math.Max(5, sides * 2 / 3);
			else if (Level >= 2) sides = 4;
			Vector3 axis = to - from;
			float length = Length(axis);
			if (length < 1e-5f) return;
			axis *= 1f / length;
			Vector3 side = Math.Abs(axis.y) > 0.9f ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 1f, 0f);
			Vector3 u = Vector3.Cross(side, axis);
			u *= 1f / Length(u);
			Vector3 v = Vector3.Cross(axis, u);
			float around = 2f * (float)Math.PI * Math.Max(r0, r1);
			float shift = random.Range(16) * 0.125f;
			int start = part.Positions.Count;
			for (int i = 0; i <= sides; i++)
			{
				double angle = 2.0 * Math.PI * i / sides;
				Vector3 n = u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle);
				float across = around * i / sides + shift;
				Vertex(from + n * r0, n, new Vector2(shift, across));
				Vertex(to + n * r1, n, new Vector2(shift + length, across));
			}
			for (int i = 0; i < sides; i++)
			{
				int a = start + i * 2;
				Tri(a, a + 3, a + 1);
				Tri(a, a + 2, a + 3);
			}
			for (int end = 0; end < 2; end++)
			{
				if (end == 0 ? !capFrom : !capTo) continue;
				float r = end == 0 ? r0 : r1;
				if (r < 1e-4f) continue;
				Vector3 centre = end == 0 ? from : to;
				Vector3 n = end == 0 ? axis * -1f : axis;
				int middle = part.Positions.Count;
				Vertex(centre, n, new Vector2(shift, shift));
				for (int i = 0; i <= sides; i++)
				{
					double angle = 2.0 * Math.PI * i / sides;
					float c = (float)Math.Cos(angle) * r, s = (float)Math.Sin(angle) * r;
					Vertex(centre + u * c + v * s, n, new Vector2(shift + c, shift + s));
				}
				for (int i = 0; i < sides; i++)
				{
					if (end == 0) Tri(middle, middle + 2 + i, middle + 1 + i);
					else Tri(middle, middle + 1 + i, middle + 2 + i);
				}
			}
		}
	}
}
