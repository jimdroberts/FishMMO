using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Entrances seen from afar: a cave between two falls, a chapel without a roof, a face cut into the rock.</summary>
	internal static partial class EntrancesParts
	{
		private static void Wonders(List<BuiltinPiece> list)
		{
			list.Add(EntrancesPart.FallShell, Facing.Any, "Entrance Falls", FallShell);
			list.Add(EntrancesPart.ChapelBay, Facing.Any, "Entrance Chapel Bay", ChapelBay);
			list.Add(EntrancesPart.ChapelBroken, Facing.Any, "Entrance Chapel Broken Bay", ChapelBroken);
			list.Add(EntrancesPart.ChapelRib, Facing.Any, "Entrance Chapel Rib", ChapelRib);
			list.Add(EntrancesPart.ChapelGable, Facing.Any, "Entrance Chapel Gable", ChapelGable);
			list.Add(EntrancesPart.FaceShell, Facing.Any, "Entrance Stone Face", FaceShell);
		}

		// ── Between two falls ──

		/// <summary>A rock mouth under an overhang. The stream over it is parted by the block above the way, so whoever goes in stays dry.</summary>
		private static void FallShell(PieceBuilder b)
		{
			Shell(b, new ShellForm
			{
				Wide = 4.9f, High = 7.7f, Lean = -0.7f, Box = 0.46f, Skirt = 0.16f, Crease = 32f, Fine = 5, Flare = 0.3f,
				Rough = p => Layers(p, 63, 1.8f, 1.25f) + Beds(p.y + p.x * 0.1f + Noise(p * 0.35f, 64) * 0.7f, 1.05f, 0.6f) + 0.1f,
			});
			// The block that parts the stream.
			b.Boulder(V(0f, 5.35f, 1.0f), V(1.6f, 1.25f, 1.35f), 0.35f, 7);
			for (int side = -1; side <= 1; side += 2)
			{
				// It springs from between two beds of rock and drops free of the face.
				b.Use(Surface.Rock);
				b.Boulder(V(side * 2.95f, 5.1f, 0.6f), V(1.5f, 0.8f, 1.5f), 0.3f, 6);
				b.Boulder(V(side * 2.9f, 7.15f, 0.2f), V(1.9f, 1.05f, 1.7f), 0.35f, 6);
				Falls(b, side * 2.95f, side < 0 ? 0.95f : 0.8f, 5.95f, 0.3f, 2.2f);
				Pool(b, side * 3.5f, 2.75f);
				if (b.Level < 2) b.Mark(MarkKind.Drip, V(side * 2.95f, 5.6f, 2.3f), 1.5f);
			}
			if (!b.Fine) return;
			// Single threads run off the block before the way.
			b.Use(Swatch.Water);
			for (int i = 0; i < 5; i++)
			{
				float x = -1.05f + i * 0.5f + b.Random.Between(-0.12f, 0.12f), z = 2.05f + b.Random.Between(-0.1f, 0.2f);
				b.Tube(new[] { V(x, 4.7f, z - 0.25f), V(x, 4.2f, z), V(x + 0.02f, 2.4f, z + 0.04f), V(x, 0.05f, z + 0.05f) }, 1f, 3, new[] { 0.03f, 0.02f, 0.014f, 0.01f });
			}
		}

		/// <summary>A sheet of falling water: over a ledge, down in folds, white where it breaks. Seen from both sides.</summary>
		private static void Falls(PieceBuilder b, float middle, float half, float top, float from, float lip)
		{
			int across = b.Fine ? 14 : b.Middling ? 7 : 2, down = b.Fine ? 12 : b.Middling ? 6 : 3;
			var folds = new float[across + 1];
			for (int i = 0; i <= across; i++) folds[i] = b.Random.Between(-0.09f, 0.11f);
			var sheet = new Vector3[across + 1, down + 1];
			for (int i = 0; i <= across; i++)
			{
				float u = i / (float)across * 2f - 1f;
				for (int k = 0; k <= down; k++)
				{
					// The first fifth lies on the ledge, the rest falls and draws together.
					float t = k / (float)down, fall = Math.Max(0f, (t - 0.2f) / 0.8f), run = Math.Min(1f, t / 0.2f);
					float x = middle + u * half * (1f - 0.22f * fall) + folds[i] * 0.5f * fall;
					float y = top - 0.12f * run - (top - 0.1f) * (float)Math.Pow(fall, 1.35);
					float z = from + (lip - from) * run + 0.55f * (float)Math.Sqrt(fall) + folds[i] * (0.3f + fall);
					sheet[i, down - k] = V(x, y, z);
				}
			}
			b.Use(Swatch.Water);
			b.Net(sheet, 60f, false, true);
			if (!b.Middling) return;
			b.Use(Swatch.FlowerWhite);
			for (int k = 0; k < (b.Fine ? 9 : 4); k++)
			{
				float x = middle + b.Random.Between(-0.75f, 0.75f) * half;
				float z = lip + 0.12f, y = top - 0.25f, end = b.Random.Between(0.5f, 3.2f), wide = b.Random.Between(0.02f, 0.05f);
				b.Tube(new[] { V(x, y, z), V(x, y - (y - end) * 0.4f, z + 0.42f), V(x * 0.99f, end, z + 0.6f) }, 1f, 3, new[] { 0.01f, wide, 0.01f });
				b.Boulder(V(x, 0.14f, lip + 0.62f + b.Random.Between(-0.15f, 0.3f)), V(b.Random.Between(0.14f, 0.3f), 0.1f, 0.17f), 0.6f, 2);
			}
		}

		/// <summary>Water standing in a ring of stones at the foot of a fall.</summary>
		private static void Pool(PieceBuilder b, float x, float z)
		{
			const float r = 1.15f;
			int sides = b.Sides(16);
			b.Use(Swatch.Water);
			b.Lathe(V(x, 0f, z), new[] { new Vector2(r + 0.05f, -0.3f), new Vector2(r + 0.05f, 0.1f), new Vector2(r * 0.5f, 0.13f), new Vector2(0f, 0.12f) }, sides, 0f, 360f, 60f);
			b.Use(Surface.Rock);
			int stones = b.Level == 0 ? 10 : b.Level == 1 ? 8 : 6;
			for (int i = 0; i < stones; i++)
			{
				double a = Math.PI * 2.0 * i / stones + 0.2;
				float grow = b.Random.Between(0.85f, 1.2f);
				b.Boulder(V(x + (float)Math.Sin(a) * r, 0.02f, z + (float)Math.Cos(a) * r), V(0.42f, 0.3f, 0.36f) * grow, 0.35f, 4, -0.3f);
			}
		}

		// ── A chapel without a roof ──

		/// <summary>How long a bay of the chapel's wall is at the usual size, half how thick, and where its ribs spring from.</summary>
		internal const float BayLong = 2.6f, BayHalf = 0.34f, RibSpring = 3.2f;

		private const float Sill = 1.3f;

		/// <summary>One bay of a wall along x, its inside towards +z: a pointed window, a buttress outside at its left end, a shaft inside.</summary>
		private static void ChapelBay(PieceBuilder b)
		{
			const float half = BayLong * 0.5f;
			b.Use(Surface.Stone);
			b.Box(-half, -0.5f, -BayHalf, half, Sill, BayHalf, 0f, -1, Faces.Bottom | Faces.Top);
			b.Push(V(0f, Sill, 0f));
			b.Quad(V(-0.44f, 0f, BayHalf), V(0.44f, 0f, BayHalf), V(0.44f, 0f, -BayHalf), V(-0.44f, 0f, -BayHalf));
			b.ArchedWall(-half, half, 2.65f, 0.44f, 1.05f, 0.85f, -BayHalf, BayHalf, true, 12, true);
			b.Use(Surface.StoneTrim);
			b.ArchStones(0.45f, 1.05f, 0.86f, 0.17f, -BayHalf - 0.05f, BayHalf + 0.05f, 9, true, 0.02f);
			for (int side = -1; side <= 1; side += 2) Side(b, side * 0.45f, side * 0.62f, 0f, 1.05f, -BayHalf - 0.05f, BayHalf + 0.05f, 0.02f, 1);
			b.Box(-0.7f, -0.16f, -BayHalf - 0.12f, 0.7f, 0.02f, BayHalf + 0.1f, 0.03f, 0);
			if (b.Middling)
			{
				// The stone bars of the window; the glass is long gone.
				b.Box(-0.05f, 0f, -0.07f, 0.05f, 1.1f, 0.07f, 0.015f, 1);
				b.Beam(V(0f, 1.05f, 0f), V(-0.3f, 1.45f, 0f), 0.09f, 0.12f, V(0f, 0f, 1f), 0.01f);
				b.Beam(V(0f, 1.05f, 0f), V(0.3f, 1.45f, 0f), 0.09f, 0.12f, V(0f, 0f, 1f), 0.01f);
			}
			b.Pop();
			// The courses that are left over the windows, no two of one height.
			b.Use(Surface.Stone);
			float x = -half;
			for (int i = 0; i < 4; i++)
			{
				float wide = BayLong / 4f, high = b.Random.Between(0.12f, 0.62f);
				b.Worn(x, 3.93f, -BayHalf + 0.02f, x + wide, 3.95f + high, BayHalf - 0.02f, 0.04f, 0.04f);
				x += wide;
			}
			Buttress(b, -half, 2.75f);
			Shaft(b, -half, RibSpring);
			b.SolidBetween(-half, -0.5f, -BayHalf, half, Sill, BayHalf);
			b.SolidBetween(-half, Sill, -BayHalf, -0.44f, 3.9f, BayHalf);
			b.SolidBetween(0.44f, Sill, -BayHalf, half, 3.9f, BayHalf);
		}

		/// <summary>The same bay after its window fell out.</summary>
		private static void ChapelBroken(PieceBuilder b)
		{
			const float half = BayLong * 0.5f;
			b.Use(Surface.Stone);
			b.Box(-half, -0.5f, -BayHalf, half, 0.85f, BayHalf, 0f, -1, Faces.Bottom);
			float[] wide = { 0.62f, 0.5f, 0.56f, 0.42f, 0.5f }, high = { 3.35f, 2.3f, 1.35f, 1.15f, 1.9f };
			float x = -half;
			for (int i = 0; i < 5; i++)
			{
				b.Worn(x, 0.85f, -BayHalf, x + wide[i], high[i], BayHalf, 0.04f, 0.04f);
				if (b.Fine) b.Worn(x + 0.08f, high[i], -BayHalf + 0.08f, x + wide[i] * 0.7f, high[i] + 0.24f, BayHalf - 0.08f, 0.05f, 0.04f);
				b.SolidBetween(x, 0.85f, -BayHalf, x + wide[i], high[i], BayHalf);
				x += wide[i];
			}
			Buttress(b, -half, 2.1f);
			Shaft(b, -half, 2.4f);
			b.SolidBetween(-half, -0.5f, -BayHalf, half, 0.85f, BayHalf);
		}

		private static void Buttress(PieceBuilder b, float x, float high)
		{
			b.Use(Surface.StoneTrim);
			b.Box(x - 0.26f, -0.5f, -BayHalf - 0.6f, x + 0.26f, high * 0.55f, -BayHalf + 0.05f, 0.03f, 0, Faces.Bottom);
			b.Box(x - 0.22f, high * 0.55f, -BayHalf - 0.38f, x + 0.22f, high, -BayHalf + 0.05f, 0.03f, 0);
			// Both steps shed the rain.
			for (int i = 0; i < 2; i++)
			{
				float y = i == 0 ? high * 0.55f : high, far = i == 0 ? 0.64f : 0.42f, near = i == 0 ? 0.36f : 0f, w = i == 0 ? 0.29f : 0.25f;
				b.Hexa(new[] { V(x - w, y - 0.02f, -BayHalf - far), V(x + w, y - 0.02f, -BayHalf - far), V(x - w, y + 0.05f, -BayHalf - far), V(x + w, y + 0.05f, -BayHalf - far), V(x - w, y - 0.02f, -BayHalf - near + 0.05f), V(x + w, y - 0.02f, -BayHalf - near + 0.05f), V(x - w, y + 0.36f, -BayHalf - near + 0.05f), V(x + w, y + 0.36f, -BayHalf - near + 0.05f) }, 0.02f);
			}
			b.SolidBetween(x - 0.26f, -0.5f, -BayHalf - 0.6f, x + 0.26f, high, -BayHalf);
		}

		/// <summary>Half a column on the wall that carries a rib.</summary>
		private static void Shaft(PieceBuilder b, float x, float high)
		{
			b.Use(Surface.Carved);
			b.Lathe(V(x, 0f, BayHalf + 0.04f), new[] { new Vector2(0.27f, -0.1f), new Vector2(0.27f, 0.3f), new Vector2(0.17f, 0.42f), new Vector2(0.155f, high - 0.42f), new Vector2(0.2f, high - 0.36f), new Vector2(0.17f, high - 0.3f), new Vector2(0.3f, high - 0.04f), new Vector2(0.3f, high), new Vector2(0f, high) }, b.Sides(12));
		}

		/// <summary>Half the span of a rib between the shafts of both walls, and how far its point rises over where it springs from.</summary>
		private const float RibHalf = 3.55f, RibRise = 4.5f;

		/// <summary>A pointed arch across the chapel, all that is left of its vault.</summary>
		private static void ChapelRib(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.ArchStones(RibHalf, RibSpring, RibRise, 0.36f, -0.2f, 0.2f, b.Level == 0 ? 19 : 13, true, 0.03f);
			if (!b.Middling) return;
			b.ArchStones(RibHalf - 0.1f, RibSpring, RibRise - 0.1f, 0.12f, -0.09f, 0.09f, b.Level == 0 ? 19 : 9, true, 0.03f);
			b.Use(Surface.Carved);
			b.Ball(V(0f, RibSpring + RibRise - 0.08f, 0f), V(0.3f, 0.24f, 0.3f), 12);
		}

		/// <summary>The end wall over the way down: a great window with its bars, the gable over it fallen on one side.</summary>
		private static void ChapelGable(PieceBuilder b)
		{
			const float half = 4.45f, thick = 0.36f, sill = 1.15f, open = 1.15f, spring = 2.0f, rise = 1.65f, eaves = 5.3f;
			b.Use(Surface.Stone);
			b.Box(-half, -0.5f, -thick, half, sill, thick, 0f, -1, Faces.Bottom | Faces.Top);
			b.Push(V(0f, sill, 0f));
			b.Quad(V(-open, 0f, thick), V(open, 0f, thick), V(open, 0f, -thick), V(-open, 0f, -thick));
			b.ArchedWall(-half, half, eaves - sill, open, spring, rise, -thick, thick, true, 16, true);
			b.Use(Surface.StoneTrim);
			b.ArchStones(open + 0.01f, spring, rise + 0.01f, 0.26f, -thick - 0.08f, thick + 0.08f, 15, true, 0.025f);
			for (int side = -1; side <= 1; side += 2) Side(b, side * (open + 0.01f), side * (open + 0.27f), 0f, spring, -thick - 0.08f, thick + 0.08f, 0.025f, 1);
			b.Box(-open - 0.4f, -0.2f, -thick - 0.16f, open + 0.4f, 0.02f, thick + 0.14f, 0.03f, 0);
			if (b.Middling)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					b.Box(side * 0.4f - 0.06f, 0f, -0.09f, side * 0.4f + 0.06f, spring + 0.1f, 0.09f, 0.02f, 1);
					b.Beam(V(side * 0.4f, spring + 0.05f, 0f), V(side * 0.78f, spring + 0.62f, 0f), 0.11f, 0.16f, V(0f, 0f, 1f), 0.015f);
				}
				b.Beam(V(-0.4f, spring + 0.05f, 0f), V(0f, spring + 0.62f, 0f), 0.11f, 0.16f, V(0f, 0f, 1f), 0.015f);
				b.Push(V(0f, spring + 0.9f, 0f), V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0.24f, -0.09f), new Vector2(0.36f, -0.09f), new Vector2(0.36f, 0.09f), new Vector2(0.24f, 0.09f), new Vector2(0.24f, -0.09f) }, b.Sides(16), 0f, 360f, 30f);
				b.Pop();
			}
			b.Pop();
			b.Use(Surface.Stone);
			b.Extrude(new[] { new Vector2(-half, eaves), new Vector2(1.05f, eaves), new Vector2(0.8f, 7.75f), new Vector2(-0.15f, 8.35f) }, -thick, thick, 0.03f);
			float[] wide = { 0.8f, 0.75f, 0.7f, 0.65f }, high = { 1.75f, 1.1f, 0.65f, 0.3f };
			float x = 1.0f;
			for (int i = 0; i < 4; i++)
			{
				b.Worn(x, eaves - 0.02f, -thick + 0.02f, x + wide[i], eaves + high[i], thick - 0.02f, 0.05f, 0.05f);
				x += wide[i];
			}
			b.Use(Surface.StoneTrim);
			b.Beam(V(-half - 0.1f, eaves + 0.02f, 0f), V(-0.12f, 8.45f, 0f), 0.9f, 0.2f, V(-3.1f, 4.3f, 0f), 0.03f);
			for (int side = -1; side <= 1; side += 2) Quoins(b, side * (half + 0.03f), -0.4f, eaves - 0.1f, -thick - 0.04f, thick + 0.04f, -side);
			b.SolidBetween(-half, -0.5f, -thick, half, sill, thick);
			b.SolidBetween(-half, sill, -thick, -open, eaves, thick);
			b.SolidBetween(open, sill, -thick, half, eaves, thick);
			b.SolidBetween(-open, sill + spring + rise, -thick, open, eaves, thick);
			b.SolidBetween(-half * 0.6f, eaves, -thick, 1f, 7f, thick);
		}

		// ── A face in the rock ──

		private const float FaceHalf = 3.75f, FaceHigh = 9.3f;

		private static float Hill(float x, float y, float cx, float cy, float rx, float ry)
		{
			float dx = (x - cx) / rx, dy = (y - cy) / ry;
			return (float)Math.Exp(-(dx * dx + dy * dy));
		}

		private static float Ease(float from, float to, float at)
		{
			float t = Math.Min(1f, Math.Max(0f, (at - from) / (to - from)));
			return t * t * (3f - 2f * t);
		}

		/// <summary>How far the face stands out at a place, metres: brow, sockets, nose, cheeks and the lips round the way in.</summary>
		private static float Relief(float x, float y)
		{
			float a = Math.Abs(x);
			// The skull, rounded to both sides and back over the forehead.
			float z = 1.25f * (float)Math.Sqrt(Math.Max(0f, 1f - a * a / (4.2f * 4.2f))) - 0.75f * Ease(7.6f, FaceHigh, y);
			// How far a place is from the edge of the opening.
			float up = Math.Max(0f, y - Spring), rim = y <= Spring ? a - Half : (float)Math.Sqrt(a * a + up * up * 1.6f) - Half + 0.15f;
			z += 0.42f * (float)Math.Exp(-Math.Pow((rim - 0.42f) / 0.26f, 2.0));
			z -= 0.3f * (float)Math.Exp(-Math.Pow((rim - 0.95f) / 0.2f, 2.0)) * Ease(1.2f, 3.2f, y);
			// The nose: broad and cut off sharp below, narrow between the eyes.
			float along = Ease(4.75f, 4.95f, y) * (1f - Ease(6.7f, 7.5f, y)), slope = (y - 4.9f) / 2.4f;
			z += along * (1.15f - 0.75f * slope) * (float)Math.Exp(-Math.Pow(a / (0.62f - 0.24f * slope), 4.0));
			z += 0.42f * Hill(a, y, 0.62f, 5.12f, 0.3f, 0.3f);
			// Brows that draw down over the nose, and the deep sockets under them.
			float brow = 7.05f + 0.2f * a - 0.05f * a * a;
			z += 0.62f * (float)Math.Exp(-Math.Pow((y - brow) / 0.36f, 2.0)) * (1f - Ease(2.5f, 3.2f, a)) * Ease(0f, 0.5f, a + 0.25f);
			z -= 0.85f * Hill(a, y, 1.45f, 6.32f, 0.85f, 0.5f);
			z += 0.62f * Hill(a, y, 1.45f, 6.28f, 0.52f, 0.32f);
			z += 0.13f * (float)Math.Exp(-Math.Pow((y - 6.55f + 0.35f * (a - 1.45f) * (a - 1.45f)) / 0.1f, 2.0)) * Hill(a, 0f, 1.45f, 0f, 0.6f, 1f);
			// Cheekbones, hollow cheeks, two furrows over the brow.
			z += 0.5f * Hill(a, y, 2.3f, 5.55f, 0.75f, 0.5f) - 0.28f * Hill(a, y, 2.75f, 4.2f, 0.5f, 0.7f);
			z -= 0.09f * ((float)Math.Exp(-Math.Pow((y - 7.95f - 0.06f * a) / 0.07f, 2.0)) + (float)Math.Exp(-Math.Pow((y - 8.3f - 0.05f * a) / 0.07f, 2.0))) * (1f - Ease(1.6f, 2.4f, a));
			// The beard falls in thick locks to both sides of the way.
			float beard = Ease(1.95f, 2.4f, a) * (1f - Ease(3.4f, 4.3f, y));
			return z + beard * (0.2f + 0.17f * (float)Math.Sin(a * 9.5f + 0.9f * (float)Math.Sin(y * 1.7f) + (x > 0f ? 0.5f : 0f)));
		}

		/// <summary>A bearded face ten metres high whose open mouth is the way in, still part of the rock it was cut from.</summary>
		private static void FaceShell(PieceBuilder b)
		{
			int fine = b.Level == 0 ? 10 : b.Level == 1 ? 3 : 1, rows = b.Level == 0 ? 56 : b.Level == 1 ? 16 : 6;
			const float lip = 0.95f;
			List<Vector2> inner = Mouth(fine), outer = Mouth(fine, 0.2f);
			int count = inner.Count;
			Vector2 Round(int i, float wide, float high, float box)
			{
				double angle = Math.PI * (1.0 - i / (double)(count - 1));
				float c = (float)Math.Cos(angle), s = Math.Max(0f, (float)Math.Sin(angle));
				return new Vector2(wide * Math.Sign(c) * (float)Math.Pow(Math.Abs(c), box), i == 0 || i == count - 1 ? -0.6f : high * (float)Math.Pow(s, box));
			}
			Vector3 On(Vector2 at) => V(at.x, at.y, lip + Relief(at.x, at.y) + (Noise(V(at.x, at.y, 0f) * 1.7f, 81) - 0.5f) * 0.14f + (Noise(V(at.x, at.y, 0f) * 5f, 82) - 0.5f) * 0.05f);
			var face = new Vector3[count, rows + 2];
			for (int i = 0; i < count; i++)
			{
				face[i, 0] = V(inner[i].x, inner[i].y, 0f);
				Vector2 to = Round(i, FaceHalf, FaceHigh, 0.62f);
				for (int r = 0; r <= rows; r++)
				{
					Vector2 at = Vector2.Lerp(outer[i], to, r / (float)rows);
					if (i == 0 || i == count - 1) at.y = -0.6f;
					face[i, r + 1] = On(at);
				}
			}
			b.Use(Surface.Carved);
			b.Net(face, 38f);
			// Round it the rock is as it was, and runs back into the hill.
			float Rough(Vector3 p) => Layers(p, 83, 1.9f, 1.2f) + Beds(p.y + p.x * 0.12f, 1.2f, 0.45f) + 0.15f;
			int flank = b.Level == 0 ? 6 : b.Level == 1 ? 4 : 2, body = b.Level == 0 ? 6 : b.Level == 1 ? 4 : 2, back = 2;
			var rock = new Vector3[count, flank + body + back + 1];
			for (int i = 0; i < count; i++)
			{
				rock[i, 0] = face[i, rows + 1];
				Vector2 from = Round(i, FaceHalf, FaceHigh, 0.62f), to = Round(i, 5.5f, 10.2f, 0.52f);
				Vector2 way = Direction(to);
				for (int r = 1; r <= flank; r++)
				{
					float w = r / (float)flank;
					Vector2 at = Vector2.Lerp(from, to, w);
					if (i == 0 || i == count - 1) at.y = -0.6f;
					// A trench is cut round the face, so that it stands free of the rock.
					float z = Mathf.Lerp(rock[i, 0].z, 0.7f, Math.Min(1f, w * 1.6f)) - 0.75f * (float)Math.Sin(Math.Min(1.0, w * 2.4) * Math.PI) - 0.9f * Math.Max(0f, at.y) / 10.2f * w;
					var p = V(at.x, at.y, z);
					rock[i, r] = p + StructureMath.Unit(V(way.x * w, way.y * w, 1.1f - 0.7f * w)) * (Rough(p) * Ease(0f, 0.7f, w));
				}
				for (int r = 1; r <= body; r++)
				{
					float v = r / (float)body;
					var p = V(to.x, to.y, 0.7f - 0.9f * Math.Max(0f, to.y) / 10.2f * (1f - v) - 4.7f * v);
					rock[i, flank + r] = p + V(way.x, way.y, 0f) * Rough(p);
				}
				for (int r = 1; r <= back; r++)
				{
					float v = r / (float)back;
					rock[i, flank + body + r] = V(to.x * (1f - v), i == 0 || i == count - 1 ? -0.6f : to.y * (1f - v), -4f - 0.6f * v);
				}
			}
			b.Use(Surface.Rock);
			b.Net(rock, 34f);
			Lining(b, 3.8f);
			MouthSolids(b, 4.6f, 8.6f, lip + 0.35f);
			b.SolidBetween(-5.3f, -0.5f, -3.9f, -Half - 0.05f, 8f, 0f);
			b.SolidBetween(Half + 0.05f, -0.5f, -3.9f, 5.3f, 8f, 0f);
			b.SolidBetween(-4.4f, EntranceFaces.WayHigh + 0.1f, -3.9f, 4.4f, 9f, 0f);
		}
	}
}
