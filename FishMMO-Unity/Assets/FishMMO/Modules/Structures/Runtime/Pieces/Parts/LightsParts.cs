using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Lights family, 1000 to 1059. Numbers are stored in designs: append, never renumber.</summary>
	/// <remarks>
	/// Lamps are heads and mounts. What hangs has its ring at the pivot; what stands has its foot there. A part's facings are
	/// different makes of one thing: an iron lantern (Metal), a paper one (Bamboo), a horn one (Bone).
	/// </remarks>
	public enum LightsPart
	{
		/// <summary>Stands on the ground, 2.4 m high, level on top.</summary>
		Post = 1000,
		/// <summary>Stands on the ground, 1.1 m high, level on top.</summary>
		Pillar = 1001,
		/// <summary>Goes on a post 0.2 m under its top; the hook hangs 0.52 m out, level with the pivot.</summary>
		Arm = 1002,
		/// <summary>Sits on a wall at z = 0; the hook hangs 0.42 m out, level with the pivot.</summary>
		WallArm = 1003,
		/// <summary>A pole that bends over: the hook is 2.1 m up and 0.45 m out.</summary>
		Crook = 1004,
		/// <summary>Three legs; the hook is 1.55 m up in the middle.</summary>
		Tripod = 1005,
		/// <summary>0.4 m of chain or cord, from the pivot down.</summary>
		Chain = 1006,
		/// <summary>Built out from a wall at z = 0: a lamp stands 0.2 m out, level with the pivot.</summary>
		Niche = 1007,
		/// <summary>A small shelf on a wall: a lamp stands 0.2 m out, level with the pivot.</summary>
		Shelf = 1008,
		/// <summary>Three stone steps 0.22 m high for lamps, narrower as they climb; the back is at z = -0.4.</summary>
		LampSteps = 1009,

		Lantern = 1010,
		Cruse = 1011,
		FatCup = 1012,
		DishLamp = 1013,
		FrogLamp = 1014,
		EmberPan = 1015,
		WheelLamp = 1016,
		Polycandelon = 1017,
		Kandil = 1018,
		Plummet = 1019,
		Bellglow = 1020,
		SunkenCage = 1021,
		OrbCage = 1022,

		OilLamp = 1025,
		HoodLamp = 1026,
		StandingLantern = 1027,
		Nodule = 1028,
		StreetHead = 1029,
		/// <summary>A flagstone box with a shutter of horn: on a wall (Any), or in the head of its own pillar (Stone).</summary>
		HornBole = 1030,
		/// <summary>A fire basket heaped with coals and no flames of its own, for a scene that burns its own over it.</summary>
		EmberBasket = 1031,

		TorchHead = 1032,
		WallTorch = 1033,
		FireBowl = 1034,
		FireBasket = 1035,
		FirePit = 1036,
		TrayFire = 1037,
		Kokeul = 1038,
		LampPillar = 1039,
		Hearthwarden = 1040,
		/// <summary>A low bowl of fire to set on a pillar.</summary>
		HearthBowl = 1041,

		Candelabrum = 1042,
		FloorCandelabrum = 1043,
		Candles = 1044,
		CandleRack = 1045,
		Sconce = 1046,
		Chandelier = 1047,
		/// <summary>A pitch torch with no flame of its own, for a scene that burns its own over it.</summary>
		EmberTorch = 1048,

		Mushrooms = 1049,
		Crystals = 1050,
		CrystalHead = 1051,
		WizardLight = 1052,
		SpiritLamp = 1053,
		SunLens = 1054,

		/// <summary>4 m of a line with small lanterns on it, sagging 0.45 m; its ends are at the pivot's height.</summary>
		Garland = 1056,
		/// <summary>Weed and slime that hang on a post under water or in a bog.</summary>
		Weed = 1057,
		/// <summary>A split log on two blocks to sit on, 1.3 m long along x.</summary>
		LogSeat = 1058,
		/// <summary>2 m of beam along x that lies on posts; its underside is at the pivot.</summary>
		Lintel = 1059,
	}

	internal static partial class LightsParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			AddMounts(list);
			AddHanging(list);
			AddStanding(list);
			AddFires(list);
			AddCandles(list);
			AddMagic(list);
			for (int i = first; i < list.Count; i++) Forsake(list[i]);
		}

		/// <summary>
		/// What time leaves of something as tall as a person's hip or more: it stands askew, one foot in the ground. Lower things
		/// stay as they are, and what hangs falls with what it hung from.
		/// </summary>
		private static void Forsake(BuiltinPiece piece)
		{
			if (piece.Breaks || piece.Ruin != null) return;
			var plain = new PieceBuilder(1, 1);
			piece.Build(plain);
			plain.Model.Extent(out Vector3 low, out Vector3 high);
			if (high.y < 0.6f || low.y > 0.1f) return;
			Action<PieceBuilder> whole = piece.Build;
			// The wider, the less it leans: a hand's width up on one side, as much down on the other.
			float lean = Math.Min(13f, 5f / Math.Max(0.2f, Math.Max(high.x, -low.x)));
			piece.Ruin = b =>
			{
				b.Push(V(0f, -0.04f, 0f), new Vector3(b.Random.Between(-1f, 3f), b.Random.Between(-7f, 7f), (b.Random.Range(2) * 2 - 1) * lean * b.Random.Between(0.6f, 1f)));
				whole(b);
				b.Pop();
				Quench(b);
			};
		}

		// ── What they are all made with ──

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static Vector2 P(float x, float y) => new Vector2(x, y);
		private static readonly Vector3 up = new Vector3(0f, 1f, 0f);

		/// <summary>Points round a level circle, the first again at the end.</summary>
		private static List<Vector3> Circle(Vector3 centre, float radius, int steps)
		{
			var points = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				StructureMath.SinCos(360f * i / steps, out float s, out float c);
				points.Add(centre + new Vector3(s * radius, 0f, c * radius));
			}
			return points;
		}

		/// <summary>A place on a level circle: 0 degrees is +z, 90 is +x.</summary>
		private static Vector3 Round(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		/// <summary>A level hoop of bar.</summary>
		private static void Hoop(PieceBuilder b, Vector3 centre, float radius, float thick, int steps = 14) => b.Tube(Circle(centre, radius, Math.Max(5, b.Sides(steps))), thick, 5);

		/// <summary>The upright ring a lamp hangs by, its top at the point.</summary>
		private static void Eye(PieceBuilder b, Vector3 top, float radius = 0.028f)
		{
			if (b.Fine) b.Tube(PieceBuilder.Arc(top - new Vector3(0f, radius, 0f), radius, 0f, 360f, 8), radius * 0.25f, 4);
			// A bar in its place farther off, or the lamp hangs on nothing.
			else b.Tube(new[] { top, top - new Vector3(0f, radius * 2f, 0f) }, radius * 0.3f, 4);
		}

		/// <summary>An iron S that carries a lamp: from the point above to the one below.</summary>
		private static void Hook(PieceBuilder b, Vector3 from, Vector3 to)
		{
			if (!b.Middling) return;
			b.Use(Surface.Metal);
			b.Tube(new[] { from, Vector3.Lerp(from, to, 0.55f) + new Vector3(0f, 0f, -0.012f), to + new Vector3(0f, -0.012f, 0.014f), to + new Vector3(0f, 0.012f, 0.032f) }, 0.009f, 5);
		}

		/// <summary>
		/// Closes the thickness of a shell turned only part of the way round. Outer and inner profile have the same number of
		/// points, both from the bottom up; <paramref name="first"/> is true where the turning began.
		/// </summary>
		private static void Jamb(PieceBuilder b, Vector3 centre, float degrees, Vector2[] outer, Vector2[] inner, bool first)
		{
			for (int i = 0; i + 1 < outer.Length; i++)
			{
				Vector3 o0 = centre + Round(degrees, outer[i].x, outer[i].y), o1 = centre + Round(degrees, outer[i + 1].x, outer[i + 1].y);
				Vector3 i0 = centre + Round(degrees, inner[i].x, inner[i].y), i1 = centre + Round(degrees, inner[i + 1].x, inner[i + 1].y);
				if (first) b.Quad(o0, o1, i1, i0);
				else b.Quad(i0, i1, o1, o0);
			}
		}

		/// <summary>Takes the flames off again: nobody has lit this for years.</summary>
		private static void Quench(PieceBuilder b)
		{
			if (!b.Model.Parts.TryGetValue(Surface.Props, out MeshPart part)) return;
			// A swatch has its own square on the sheet of eight by four.
			var kept = new List<int>(part.Triangles.Count);
			for (int i = 0; i < part.Triangles.Count; i += 3)
			{
				Vector2 uv = part.Uvs[part.Triangles[i]];
				var worn = (Swatch)((int)(uv.x * 8f) + 8 * (int)((1f - uv.y) * 4f));
				if (worn == Swatch.Flame || worn == Swatch.Ember) continue;
				for (int k = 0; k < 3; k++) kept.Add(part.Triangles[i + k]);
			}
			part.Triangles.Clear();
			part.Triangles.AddRange(kept);
			if (kept.Count == 0) b.Model.Parts.Remove(Surface.Props);
		}

		/// <summary>A candle with run wax and its flame.</summary>
		private static void Candle(PieceBuilder b, Vector3 foot, float tall, float radius = 0.022f)
		{
			b.Use(Swatch.Wax);
			b.Round(foot, foot + new Vector3(0f, tall, 0f), radius * 1.08f, radius, 7, false);
			if (b.Fine)
			{
				float turn = b.Random.Between(0f, 360f), run = b.Random.Between(0.3f, 0.75f);
				Vector3 side = Round(turn, radius * 0.9f);
				b.Round(foot + side + new Vector3(0f, tall * run, 0f), foot + side + new Vector3(0f, tall * 0.99f, 0f), radius * 0.42f, radius * 0.3f, 4);
			}
			Spark(b, foot + new Vector3(0f, tall, 0f), radius * 0.62f, radius * 3.2f);
		}

		/// <summary>A small flame on a wick that lies in a spout.</summary>
		private static void Wick(PieceBuilder b, Vector3 at, float size = 1f)
		{
			Spark(b, at, 0.014f * size, 0.065f * size);
		}

		/// <summary>A small flame, a mere point of light far off: a lamp that goes out as one walks away looks broken.</summary>
		private static void Spark(PieceBuilder b, Vector3 at, float radius, float height)
		{
			if (b.Middling)
			{
				BuiltinPieces.Flame(b, at, radius, height);
				return;
			}
			b.Use(Swatch.Flame);
			b.Round(at, at + new Vector3(0f, height, 0f), radius * 1.3f, 0.001f, 4, false);
		}

		/// <summary>A twist of rope round an upright pole.</summary>
		private static void Lashing(PieceBuilder b, Vector3 centre, float radius, float tall)
		{
			if (!b.Fine) return;
			b.Use(Surface.Rope);
			int turns = Math.Max(2, (int)(tall / 0.028f));
			for (int i = 0; i < turns; i++) Hoop(b, centre + new Vector3(0f, tall * ((i + 0.5f) / turns - 0.5f), 0f), radius, 0.014f, 8);
		}

		/// <summary>A flat spiral in the plane x = 0 that starts at a point: wrought iron's own handwriting.</summary>
		private static void Scroll(PieceBuilder b, Vector3 centre, float radius, float fromDegrees, float turns, float thick)
		{
			var path = new List<Vector3>();
			var sizes = new List<float>();
			int steps = b.Fine ? (int)(Math.Abs(turns) * 11f) + 3 : 6;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps, r = radius * (1f - 0.82f * t);
				StructureMath.SinCos(fromDegrees + 360f * turns * t, out float s, out float c);
				path.Add(centre + new Vector3(0f, c * r, s * r));
				sizes.Add(1f - 0.35f * t);
			}
			b.Tube(path, thick, 5, sizes);
		}

		/// <summary>Uneven stones laid on one another round a middle, wide at the foot: a dry cairn.</summary>
		private static void Cairn(PieceBuilder b, float foot, float head, float y0, float y1, Surface stone = Surface.Rock)
		{
			b.Use(stone);
			if (!b.Middling)
			{
				b.Lathe(Vector3.zero, new[] { P(foot, y0), P(head, y1), P(0f, y1) }, 12);
				return;
			}
			float y = y0;
			int row = 0;
			while (y < y1 - 0.02f)
			{
				float t = (y - y0) / (y1 - y0), r = foot + (head - foot) * t, tall = Math.Min(y1 - y, b.Random.Between(0.11f, 0.17f));
				if (y1 - y - tall < 0.07f) tall = y1 - y;
				int count = Math.Max(4, (int)(r * 6.3f / 0.24f));
				if (!b.Fine) count = Math.Max(4, count * 2 / 3);
				for (int i = 0; i < count; i++)
				{
					float half = r * 3.3f / count * b.Random.Between(0.92f, 1.12f);
					b.Push(Vector3.zero, new Vector3(0f, 360f * (i + 0.5f * (row & 1)) / count + b.Random.Between(-5f, 5f), 0f));
					b.Worn(-half, y, r * 0.35f, half, y + tall, r + b.Random.Between(-0.02f, 0.03f), 0.035f, 0.025f);
					b.Pop();
				}
				y += tall;
				row++;
			}
		}

		/// <summary>Flat slabs laid on one another, each a little off the last.</summary>
		private static void Slabs(PieceBuilder b, float half0, float half1, float y0, float y1, int count, Surface stone = Surface.Carved)
		{
			b.Use(stone);
			if (!b.Middling) count = 1;
			float y = y0;
			for (int i = 0; i < count; i++)
			{
				float t = count > 1 ? i / (count - 1f) : 0.5f, half = half0 + (half1 - half0) * t, next = i == count - 1 ? y1 : y0 + (y1 - y0) * (i + 1f + b.Random.Between(-0.18f, 0.18f)) / count;
				b.Push(new Vector3(b.Random.Between(-0.012f, 0.012f), 0f, b.Random.Between(-0.012f, 0.012f)), new Vector3(0f, count > 1 ? b.Random.Between(-7f, 7f) : 0f, 0f));
				b.Worn(-half, y, -half, half, next, half, 0.02f, 0.016f);
				b.Pop();
				y = next;
			}
		}
	}
}
