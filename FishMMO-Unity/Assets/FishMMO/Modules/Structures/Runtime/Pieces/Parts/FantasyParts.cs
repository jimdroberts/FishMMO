using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Fantasy family, 1160 to 1259. Numbers are stored in designs: append, never renumber.</summary>
	/// <remarks>
	/// Halls are put together from slices: a front with the way in, as many bays of 2 m as wanted, a back. Every make of slice
	/// (its facing) has its own width inside, see <see cref="FantasyParts.HallHalf"/>. Spires are put together from storeys of
	/// 3.2 m, 3 m out to the outside of their wall like the shared round towers, so that the shared round floors and stairs fit.
	/// </remarks>
	public enum FantasyPart
	{
		/// <summary>2 m of a hall along z, its floor on y = 0.</summary>
		HallBay = 1160,
		/// <summary>The end wall with the way in: from z = 0 out towards +z.</summary>
		HallFront = 1161,
		/// <summary>The end wall without one: from z = 0 out towards −z.</summary>
		HallBack = 1162,
		SpireDoor = 1163,
		SpireWall = 1164,
		/// <summary>What stands on the last floor of a spire, 3 m out.</summary>
		SpireCrown = 1165,
		/// <summary>10 m of a buttress that ends in a horn; its back at the wall, z = 0.</summary>
		SpireHorn = 1166,
		TreeFoot = 1167,
		/// <summary>Spikes of ice or crystal round their middle.</summary>
		Shards = 1168,
		Needle = 1169,
		SkullSpike = 1170,
		IceTusks = 1171,
		MushroomHouse = 1172,
		Mushroom = 1173,
		TrollDen = 1174,
		HutOnLegs = 1175,
		HutStair = 1176,
		BeastMaw = 1177,
		Hearthstones = 1178,
		Golem = 1179,
		GoblinSlab = 1180,
		RuneMonolith = 1181,
		RuneLintel = 1182,
		RuneRing = 1183,
		SanctumPillar = 1184,
		FloatingRock = 1185,
		Tether = 1186,
		Crag = 1187,
		DragonNest = 1188,
		PetalRoof = 1189,
		RootDeck = 1190,
		RootTree = 1191,
		ArcaneFocus = 1192,
		OrcTotem = 1193,
		DwarfPillar = 1194,
		/// <summary>A lidded box of black stone, long enough for a tall lord.</summary>
		Coffin = 1195,
		/// <summary>A round floor of steps with a circle of runes let into it, 6.5 m out, 0.4 m high.</summary>
		SanctumFloor = 1196,
		GreatCrystal = 1197,
		/// <summary>Light for a high hall: a chain of 3 m from the hook on y = 0, a ring of candles or drops of crystal under it.</summary>
		HallLight = 1198,
	}

	internal static partial class FantasyParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			AddHalls(list);
			AddSpires(list);
			AddHouses(list);
			AddWonders(list);
			// Totems, golems and the like have no ruin of their own: they sink and lean as old furniture does.
			for (int i = first; i < list.Count; i++) FurnitureParts.Forsake(list[i]);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static Vector2 P(float x, float y) => new Vector2(x, y);
		private static readonly Vector3 up = new Vector3(0f, 1f, 0f);
		private static readonly Vector3 front = new Vector3(0f, 0f, 1f);

		private static Vector3 Round(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		private static Vector2[] Backwards(Vector2[] points)
		{
			var turned = (Vector2[])points.Clone();
			Array.Reverse(turned);
			return turned;
		}

		// ── Slices of a hall ──

		/// <summary>The right half of an outline from its foot to the ridge, and the left one back down.</summary>
		private static Vector2[] Both(Vector2[] half)
		{
			var all = new List<Vector2>(half);
			for (int i = half.Length - 1; i >= 0; i--) if (half[i].x > 0.001f) all.Add(P(-half[i].x, half[i].y));
			return all.ToArray();
		}

		/// <summary>The skin of a slice: from outside, or from inside when asked.</summary>
		private static void Skin(PieceBuilder b, Vector2[] half, float z0, float z1, bool inside, float crease = 35f)
		{
			Vector2[] all = Both(half);
			var net = new Vector3[2, all.Length];
			for (int j = 0; j < all.Length; j++)
			{
				net[inside ? 1 : 0, j] = V(all[j].x, all[j].y, z1);
				net[inside ? 0 : 1, j] = V(all[j].x, all[j].y, z0);
			}
			b.Net(net, crease);
		}

		/// <summary>An end wall: the outline filled but for the way in, whose points run from its left foot over its head to its right one.</summary>
		private static void EndWall(PieceBuilder b, Vector2[] half, Vector2[] door, float z0, float z1, float bevel = 0.02f)
		{
			var outline = new List<Vector2>(Both(half));
			if (door != null)
			{
				outline.Add(P(door[0].x, half[0].y));
				outline.AddRange(door);
				outline.Add(P(door[door.Length - 1].x, half[0].y));
			}
			b.Extrude(outline, z0, z1, bevel);
		}

		/// <summary>What stops a body at an end wall, and the hole in it.</summary>
		private static void EndSolids(PieceBuilder b, float wide, float high, float doorHalf, float doorHigh, float z0, float z1)
		{
			if (doorHalf <= 0f)
			{
				b.SolidBetween(-wide, -0.5f, z0, wide, high, z1);
				return;
			}
			b.SolidBetween(-wide, -0.5f, z0, -doorHalf, high, z1);
			b.SolidBetween(doorHalf, -0.5f, z0, wide, high, z1);
			b.SolidBetween(-doorHalf, doorHigh, z0, doorHalf, high, z1);
			b.SolidBetween(-doorHalf, -0.5f, z0, doorHalf, 0f, z1);
			b.Opening(-doorHalf, 0f, doorHalf, doorHigh);
		}

		/// <summary>A pointed way in, from the left foot over the head to the right one.</summary>
		private static Vector2[] Pointed(float half, float spring, float top, int steps = 4)
		{
			var points = new List<Vector2> { P(-half, 0f) };
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				points.Add(P(-half * (float)Math.Cos(t * Math.PI * 0.5) * (1f - 0.12f * t), spring + (top - spring) * (float)Math.Pow(Math.Sin(t * Math.PI * 0.5), 1.25)));
			}
			for (int i = points.Count - 2; i >= 0; i--) points.Add(P(-points[i].x, points[i].y));
			return points.ToArray();
		}

		private static Vector2[] Square(float half, float top) => new[] { P(-half, 0f), P(-half, top), P(half, top), P(half, 0f) };

		/// <summary>The band round a way in, as deep as asked, standing out of the wall.</summary>
		private static void DoorFrame(PieceBuilder b, Vector2[] door, float wide, float z0, float z1)
		{
			for (int i = 0; i + 1 < door.Length; i++)
			{
				Vector2 a = door[i], c = door[i + 1];
				Vector2 Out(int k)
				{
					Vector2 before = door[Math.Max(0, k - 1)], after = door[Math.Min(door.Length - 1, k + 1)], along = after - before;
					float length = (float)Math.Sqrt(along.x * along.x + along.y * along.y);
					return door[k] + new Vector2(-along.y, along.x) * (wide / length);
				}
				Vector2 d = Out(i), e = Out(i + 1);
				if (i == 0) d = P(d.x, a.y);
				if (i + 2 == door.Length) e = P(e.x, c.y);
				// Corners in the order of Hexa: x, then y, then z.
				b.Hexa(new[] { V(d.x, d.y, z0), V(a.x, a.y, z0), V(e.x, e.y, z0), V(c.x, c.y, z0), V(d.x, d.y, z1), V(a.x, a.y, z1), V(e.x, e.y, z1), V(c.x, c.y, z1) }, b.Fine ? 0.012f : 0f);
			}
		}

		// ── Round rooms with a way in towards +z ──

		private static float At(Vector2[] profile, float y)
		{
			for (int i = 0; i + 1 < profile.Length; i++)
			{
				if (y >= profile[i].y && y <= profile[i + 1].y)
				{
					float t = profile[i + 1].y - profile[i].y < 0.0001f ? 0f : (y - profile[i].y) / (profile[i + 1].y - profile[i].y);
					return profile[i].x + (profile[i + 1].x - profile[i].x) * t;
				}
			}
			return profile[profile.Length - 1].x;
		}

		private static Vector2[] Part(Vector2[] profile, float y, bool above)
		{
			var points = new List<Vector2>();
			if (above) points.Add(P(At(profile, y), y));
			foreach (Vector2 p in profile) if (above ? p.y > y + 0.001f : p.y < y - 0.001f) points.Add(p);
			if (!above) points.Add(P(At(profile, y), y));
			return points.ToArray();
		}

		/// <summary>
		/// A wall all round with a way in: both skins (each profile runs from the bottom to the top), the sides and the head of
		/// the way in, and what stops a body.
		/// </summary>
		/// <param name="doorHalf">Half the width of the way in where the wall is outermost.</param>
		private static void Drum(PieceBuilder b, Vector2[] outer, Vector2[] inner, float doorHalf, float doorHigh, Surface outside, Surface inside, int sides = 24, float crease = 40f, float solidHigh = 2.6f)
		{
			float hip = 0.9f, ro = At(outer, hip), ri = At(inner, hip);
			float a = (float)(Math.Asin(doorHalf / ri) * 180.0 / Math.PI);
			b.Use(outside);
			if (doorHalf > 0f) b.Lathe(Vector3.zero, Part(outer, doorHigh, false), sides, a, 360f - a, crease);
			b.Lathe(Vector3.zero, doorHalf > 0f ? Part(outer, doorHigh, true) : outer, sides, 0f, 360f, crease);
			b.Use(inside);
			if (doorHalf > 0f) b.Lathe(Vector3.zero, Backwards(Part(inner, doorHigh, false)), sides, a, 360f - a, crease);
			b.Lathe(Vector3.zero, Backwards(doorHalf > 0f ? Part(inner, doorHigh, true) : inner), sides, 0f, 360f, crease);
			if (doorHalf > 0f)
			{
				b.Use(outside);
				float from = Math.Max(outer[0].y, inner[0].y);
				const int rows = 5;
				for (int i = 0; i < rows; i++)
				{
					float y0 = from + (doorHigh - from) * i / rows, y1 = from + (doorHigh - from) * (i + 1) / rows;
					// Seen from the way in: the side at +x looks towards -x.
					b.Quad(Round(a, At(inner, y0), y0), Round(a, At(outer, y0), y0), Round(a, At(outer, y1), y1), Round(a, At(inner, y1), y1));
					b.Quad(Round(-a, At(outer, y0), y0), Round(-a, At(inner, y0), y0), Round(-a, At(inner, y1), y1), Round(-a, At(outer, y1), y1));
				}
				// The ring over the door has flat sides: its underside follows them, or a slit of sky shows at the corners.
				float side = 360f / sides, near = (float)Math.Cos(side * Math.PI / 360.0);
				float On(float at, float r) => r * near / (float)Math.Cos(((at % side + side) % side - side * 0.5f) * Math.PI / 180.0);
				for (int i = 0; i < 4; i++)
				{
					float d0 = -a + a * 0.5f * i, d1 = d0 + a * 0.5f, o = At(outer, doorHigh), n = At(inner, doorHigh);
					b.Quad(Round(d0, On(d0, n), doorHigh), Round(d1, On(d1, n), doorHigh), Round(d1, On(d1, o), doorHigh), Round(d0, On(d0, o), doorHigh));
				}
				b.Push(V(0f, 0f, (ro + ri) * 0.5f));
				b.Opening(-doorHalf, 0f, doorHalf, doorHigh);
				b.Pop();
				if (outer[0].y < -0.01f)
				{
					b.Box(-doorHalf - 0.08f, outer[0].y, ri - 0.35f, doorHalf + 0.08f, 0f, ro - 0.02f, 0f, -1, Faces.Bottom);
					b.SolidBetween(-doorHalf - 0.08f, outer[0].y, ri - 0.35f, doorHalf + 0.08f, 0f, ro);
				}
			}
			const int boxes = 14;
			float start = doorHalf > 0f ? a : 0f, each = (360f - 2f * start) / boxes, middle = (ro + ri) * 0.5f;
			for (int i = 0; i < boxes; i++)
			{
				float at = start + each * (i + 0.5f);
				b.Solid(Round(at, middle, solidHigh * 0.5f - 0.1f), V(2f * ri * (float)Math.Tan(each * 0.5f * Math.PI / 180.0) + 0.02f, solidHigh + 0.2f, ro - ri), 0f, at);
			}
			if (doorHalf > 0f && solidHigh > doorHigh + 0.05f) b.SolidBetween(-doorHalf, doorHigh, ri, doorHalf, solidHigh, ro);
		}

		// ── Things that grow and glow ──

		/// <summary>A faceted spike of ice or crystal.</summary>
		private static void Spike(PieceBuilder b, Vector3 foot, Vector3 tip, float r, int sides = 6)
		{
			Vector3 along = tip - foot;
			var outline = new Vector2[sides];
			for (int i = 0; i < sides; i++) { StructureMath.SinCos(360f * i / sides, out float s, out float c); outline[i] = P(s * r, c * r); }
			b.Sweep(new[] { foot, foot + along * 0.62f, tip }, outline, Math.Abs(along.y) > 0.7f * StructureMath.Length(along) ? front : up, new[] { 1f, 0.72f, 0.02f }, true, 15f);
		}

		/// <summary>A few strokes that read as a rune on a face that looks towards +z.</summary>
		private static void Rune(PieceBuilder b, Vector3 at, float size, int which)
		{
			void Stroke(float x0, float y0, float x1, float y1) => b.Beam(at + V(x0, y0, 0f) * size, at + V(x1, y1, 0f) * size, size * 0.12f, 0.02f, front, 0f);
			Stroke(0f, -0.5f, 0f, 0.5f);
			switch (which % 6)
			{
				case 0: Stroke(0f, 0.5f, 0.35f, 0.2f); Stroke(0f, 0.15f, 0.35f, -0.15f); break;
				case 1: Stroke(-0.3f, 0.3f, 0.3f, 0.1f); break;
				case 2: Stroke(0f, 0f, 0.35f, 0.45f); Stroke(0f, 0f, 0.35f, -0.45f); break;
				case 3: Stroke(0f, 0.5f, -0.3f, 0.2f); Stroke(0f, 0.5f, 0.3f, 0.2f); break;
				case 4: Stroke(0f, 0.4f, 0.3f, 0.15f); Stroke(0.3f, 0.15f, 0f, -0.1f); Stroke(0f, -0.1f, 0.3f, -0.5f); break;
				default: Stroke(-0.35f, 0.4f, 0.35f, -0.4f); Stroke(0.35f, 0.4f, -0.35f, -0.4f); break;
			}
		}

		private static void Skull(PieceBuilder b, Vector3 at, float yaw, float size)
		{
			b.Push(at, new Vector3(0f, yaw, 0f), V(size, size, size));
			b.Use(Surface.Bone);
			b.Ball(V(0f, 0.02f, -0.01f), V(0.07f, 0.075f, 0.085f), 9);
			b.Box(-0.038f, -0.08f, 0f, 0.038f, -0.015f, 0.075f, 0.014f);
			b.Use(Swatch.Soot);
			for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.029f, 0.005f, 0.064f), V(0.018f, 0.018f, 0.014f), 6);
			b.Use(Surface.Bone);
			b.Pop();
		}

		/// <summary>A tusk or a horn: a tube through the points that ends in a point.</summary>
		private static void Horn(PieceBuilder b, Vector3[] through, float r, int sides = 8)
		{
			List<Vector3> path = b.Fine ? Smooth(through, 4) : b.Middling ? Smooth(through, 2) : new List<Vector3>(through);
			var sizes = new float[path.Count];
			for (int i = 0; i < sizes.Length; i++) { float t = i / (sizes.Length - 1f); sizes[i] = Math.Max(0.03f, 1f - t * t * 0.97f); }
			b.Tube(path, r, b.Sides(sides), sizes);
		}
	}
}
