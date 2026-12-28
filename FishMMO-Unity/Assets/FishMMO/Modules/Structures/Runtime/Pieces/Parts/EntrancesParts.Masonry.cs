using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What hands built round the way in: walls with the opening, the walls and roofs behind them.</summary>
	internal static partial class EntrancesParts
	{
		/// <summary>Half the width of a gate wall and of the walls behind it, their height, and the gate wall's thickness.</summary>
		private const float Wall = 3.25f, Top = 5.45f, Thick = 0.9f;

		private static void Masonry(List<BuiltinPiece> list)
		{
			list.Add(EntrancesPart.GateWall, Facing.Any, "Entrance Gate Wall", GateWall);
			list.Add(EntrancesPart.GateTimber, Facing.Any, "Entrance Mine Frame", GateTimber);
			list.Add(EntrancesPart.GateIron, Facing.Any, "Entrance Iron Frame", GateIron);
			list.Add(EntrancesPart.GateIce, Facing.Any, "Entrance Ice Gate", GateIce);
			list.Add(EntrancesPart.GateRuined, Facing.Any, "Entrance Ruined Gate", GateRuined);
			list.Add(EntrancesPart.Cella, Facing.Any, "Entrance Cella", b => Cella(b, Wall, Surface.Stone, Surface.StoneTrim));
			list.Add(EntrancesPart.CellaWide, Facing.Any, "Entrance Cella Wide", b => Cella(b, 4.9f, Surface.Stone, Surface.StoneTrim));
			list.Add(EntrancesPart.CellaIron, Facing.Any, "Entrance Iron Barrel", CellaIron);
			list.Add(EntrancesPart.IronBlock, Facing.Any, "Entrance Iron Block", b =>
			{
				b.Use(Surface.Metal);
				Cheeks(b, 3.55f, 2.6f, 5.75f, 5.15f, 2.6f);
			});
			list.Add(EntrancesPart.CellaIce, Facing.Any, "Entrance Ice Cella", b => Cella(b, Wall, Surface.Ice, Surface.ClearIce));
			list.Add(EntrancesPart.GableRoof, Facing.Any, "Entrance Stone Roof", GableRoof);
			list.Add(EntrancesPart.TempleRoof, Facing.Any, "Entrance Temple Roof", TempleRoof);
			list.Add(EntrancesPart.Battlements, Facing.Any, "Entrance Battlements", Battlements);
			list.Add(EntrancesPart.CryptRoof, Facing.Any, "Entrance Crypt Roof", CryptRoof);
			list.Add(EntrancesPart.TowerRing, Facing.Any, "Entrance Tower Stump", TowerRing);
		}

		/// <summary>A box between two values of x on one side of the middle.</summary>
		private static void Side(PieceBuilder b, float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0f, int grain = -1, Faces skip = Faces.None)
		{
			b.Box(Math.Min(x0, x1), y0, z0, Math.Max(x0, x1), y1, z1, bevel, grain, skip);
		}

		/// <summary>Dressed blocks up a corner, long and short in turn, a finger's breadth proud of the wall.</summary>
		private static void Quoins(PieceBuilder b, float x, float y0, float y1, float z0, float z1, float inward)
		{
			if (!b.Middling)
			{
				Side(b, x, x + inward * 0.45f, y0, y1, z0, z1);
				return;
			}
			int count = Math.Max(1, (int)Math.Round((y1 - y0) / 0.42f));
			float each = (y1 - y0) / count;
			for (int i = 0; i < count; i++)
			{
				float wide = (i % 2 == 0 ? 0.62f : 0.38f) + b.Random.Between(-0.03f, 0.03f);
				Side(b, x, x + inward * wide, y0 + i * each + 0.008f, y0 + (i + 1) * each - 0.008f, z0, z1 + b.Random.Between(0f, 0.02f), 0.025f, 0);
			}
		}

		/// <summary>The round of wedge stones about the opening, its edge a hair wider than the wall's own.</summary>
		private static void Voussoirs(PieceBuilder b, float z0, float z1, float reach, int stones = 13)
		{
			const float edge = Half + 0.012f;
			b.ArchStones(edge, Spring, Rise + 0.012f, reach, z0, z1, stones, false, 0.025f);
			float each = Spring / 7f;
			for (int side = -1; side <= 1; side += 2)
			{
				if (!b.Middling)
				{
					Side(b, side * edge, side * (Half + reach), 0f, Spring, z0, z1);
					continue;
				}
				for (int i = 0; i < 7; i++)
				{
					Side(b, side * edge, side * (Half + reach + (i % 2 == 0 ? 0.16f : 0f)), i * each + 0.008f, (i + 1) * each - 0.008f, z0, z1 + b.Random.Between(0f, 0.015f), 0.025f, 0);
				}
			}
		}

		private static void GateWall(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			b.ArchedWall(-Wall, Wall, Top, Half, Spring, Rise, 0f, Thick, false, ArchSteps(b), true);
			for (int side = -1; side <= 1; side += 2)
			{
				// The part under the ground, so that no light shows beneath on a slope.
				Side(b, side * Half, side * Wall, -0.5f, 0f, 0f, Thick, 0f, -1, Faces.Top);
			}
			b.Use(Surface.StoneTrim);
			Voussoirs(b, Thick - 0.25f, Thick + 0.09f, 0.42f);
			for (int side = -1; side <= 1; side += 2)
			{
				Quoins(b, side * (Wall + 0.03f), 0.45f, Top - 0.3f, 0.1f, Thick + 0.04f, -side);
				Side(b, side * (Half + 0.62f), side * (Wall + 0.1f), -0.4f, 0.45f, 0f, Thick + 0.12f, 0.03f, 0);
				if (b.Fine) Side(b, side * (Half + 0.42f), side * (Wall + 0.06f), 2.86f, 2.98f, Thick - 0.1f, Thick + 0.07f, 0.02f, 0);
			}
			b.Box(-Wall - 0.1f, Top - 0.28f, -0.02f, Wall + 0.1f, Top - 0.06f, Thick + 0.14f, 0.04f, 0);
			MouthSolids(b, Wall, Top, Thick);
		}

		private static void GateTimber(PieceBuilder b)
		{
			// Boards behind the frame, cut out on the arch, then the heavy set of two legs, a cap and its struts.
			b.Use(Surface.Board);
			b.ArchedWall(-Wall, Wall, Top + 0.25f, Half, Spring, Rise, 0f, 0.16f, false, ArchSteps(b), true);
			// The bank leans away from the frame: boards run back into it, or one looked past the frame into a hollow hill.
			Cheeks(b, 3.55f, 2.6f, 5.75f, 5.15f, 2.6f);
			b.Use(Surface.Log);
			int sides = b.Sides(10);
			// Over the cap too poles hold back what lies on the roof.
			for (int k = 0; k < 2; k++) b.Round(V(-Wall - 0.35f + k * 0.2f, 4.98f + k * 0.46f, 0.2f), V(Wall + 0.45f - k * 0.3f, 5.0f + k * 0.45f, 0.18f), 0.25f, 0.23f, sides);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Round(V(side * 1.78f, -0.4f, 0.42f), V(side * 1.76f, 3.95f, 0.42f), 0.25f, 0.22f, sides);
				b.Round(V(side * 1.80f, -0.4f, 1.55f), V(side * 1.78f, 3.95f, 1.55f), 0.23f, 0.21f, sides);
				b.Round(V(side * 1.72f, 3.1f, 0.95f), V(side * 1.05f, 4.02f, 0.95f), 0.11f, 0.11f, b.Sides(8));
				// Poles laid one on the other hold the ground back beside the frame.
				for (int k = 0; k < 9; k++)
				{
					float y = 0.24f + k * 0.5f, r = 0.25f + b.Random.Between(-0.02f, 0.02f);
					b.Round(V(side * 1.95f, y, 0.42f + b.Random.Between(-0.03f, 0.03f)), V(side * (Wall + 0.55f + b.Random.Between(0f, 0.4f)), y, 0.2f), r, r * 0.94f, sides);
				}
				b.Round(V(side * 2.95f, -0.4f, 0.80f), V(side * 2.9f, 4.4f, 0.72f), 0.17f, 0.15f, sides);
			}
			b.Round(V(-2.6f, 4.18f, 0.44f), V(2.65f, 4.20f, 0.44f), 0.27f, 0.25f, sides);
			b.Round(V(-2.5f, 4.16f, 1.55f), V(2.45f, 4.18f, 1.55f), 0.25f, 0.24f, sides);
			for (int k = -2; k <= 2; k++) b.Round(V(k * 0.95f + 0.05f, 4.55f, -0.1f), V(k * 0.95f, 4.52f, 1.95f), 0.15f, 0.14f, b.Sides(8));
			if (b.Middling)
			{
				b.Use(Swatch.Iron);
				for (int side = -1; side <= 1; side += 2)
				{
					b.Box(side * 1.76f - 0.27f, 3.62f, 0.60f, side * 1.76f + 0.27f, 3.72f, 0.70f, 0.01f);
					b.Box(side * 1.78f - 0.26f, 3.62f, 1.72f, side * 1.78f + 0.26f, 3.72f, 1.80f, 0.01f);
				}
			}
			MouthSolids(b, Wall + 0.4f, Top - 0.6f, 0.75f);
			b.SolidBetween(-2.05f, -0.4f, 1.3f, -1.55f, 4f, 1.8f);
			b.SolidBetween(1.55f, -0.4f, 1.3f, 2.05f, 4f, 1.8f);
		}

		private static void GateIron(PieceBuilder b)
		{
			b.Use(Surface.Metal);
			b.ArchedWall(-Wall, Wall, Top, Half, Spring, Rise, 0f, 0.55f, false, ArchSteps(b), true);
			// Three rings one before the other, each wider, lead in to the opening and carry the load.
			for (int ring = 0; ring < 3; ring++)
			{
				float grow = 0.02f + ring * 0.26f, z1 = 0.72f + ring * 0.28f;
				b.ArchStones(Half + grow, Spring, Rise + grow, 0.24f, z1 - 0.6f, z1, 9, false, 0.03f);
				for (int side = -1; side <= 1; side += 2) Side(b, side * (Half + grow), side * (Half + grow + 0.24f), -0.4f, Spring, z1 - 0.6f, z1, 0.03f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 2.95f - 0.2f, -0.4f, 0.4f, side * 2.95f + 0.2f, Top + 0.1f, 0.95f, 0.04f);
				b.Box(side * 2.6f - 0.3f, 1.5f, 0.5f, side * 2.6f + 0.3f, 1.66f, 0.72f, 0.02f);
				b.Box(side * 2.6f - 0.3f, 3.3f, 0.5f, side * 2.6f + 0.3f, 3.46f, 0.72f, 0.02f);
			}
			b.Box(-Wall - 0.1f, Top - 0.45f, 0.3f, Wall + 0.1f, Top - 0.1f, 0.9f, 0.04f);
			if (b.Fine)
			{
				for (int i = 0; i <= 14; i++)
				{
					Vector2 at = OnArch(i / 14f, Half + 0.66f, Spring, Rise + 0.66f, false, out _);
					b.Ball(V(at.x, at.y, 1.28f), V(0.05f, 0.05f, 0.035f), 6);
				}
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 8; i++) b.Ball(V(side * (Half + 0.66f), 0.2f + i * 0.36f, 1.28f), V(0.05f, 0.05f, 0.035f), 6);
				}
				for (int i = 0; i < 12; i++) b.Ball(V(-2.75f + i * 0.5f, Top - 0.28f, 0.9f), V(0.05f, 0.05f, 0.035f), 6);
			}
			MouthSolids(b, Wall, Top, 1.2f);
		}

		private static void GateIce(PieceBuilder b)
		{
			b.Use(Surface.Ice);
			b.ArchedWall(-Wall, Wall, Top, Half, Spring, Rise, 0f, Thick, false, ArchSteps(b), true);
			b.Use(Surface.ClearIce);
			// Bundled columns to each side, an arch that rises out of them to a point, and spires over all.
			float[] xs = { 1.75f, 2.08f, 2.45f }, rs = { 0.17f, 0.24f, 0.18f }, tops = { 4.2f, 4.9f, 4.4f };
			for (int side = -1; side <= 1; side += 2)
			{
				for (int k = 0; k < 3; k++)
				{
					float r = rs[k], foot = r + 0.07f, h = tops[k];
					b.Lathe(V(side * xs[k], -0.4f, Thick + 0.12f + (k == 1 ? 0.14f : 0f)), new[] { new Vector2(foot, 0f), new Vector2(foot, 0.75f), new Vector2(r, 0.95f), new Vector2(r * 0.86f, h), new Vector2(r + 0.12f, h + 0.3f), new Vector2(0f, h + 1.5f) }, b.Sides(10));
				}
				b.Lathe(V(side * 3.2f, -0.4f, 0.55f), new[] { new Vector2(0.55f, 0f), new Vector2(0.5f, 5.4f), new Vector2(0.66f, 5.75f), new Vector2(0.36f, 6.4f), new Vector2(0f, 9.0f) }, b.Sides(8), 0f, 360f, 20f);
			}
			b.ArchStones(Half + 0.45f, Spring + 0.2f, 2.35f, 0.3f, Thick - 0.1f, Thick + 0.32f, 11, true, 0.03f);
			b.Lathe(V(0f, 5.5f, Thick + 0.1f), new[] { new Vector2(0.3f, 0f), new Vector2(0.42f, 0.35f), new Vector2(0.2f, 0.8f), new Vector2(0f, 2.6f) }, b.Sides(8), 0f, 360f, 20f);
			MouthSolids(b, Wall + 0.4f, Top, Thick + 0.35f);
		}

		private static void GateRuined(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			b.ArchedWall(-2.35f, 2.35f, 4.35f, Half, Spring, Rise, 0f, Thick, false, ArchSteps(b), true);
			// What still stands of the courses above, stepped down to both sides.
			float[] ledge = { 4.35f, 4.72f, 5.06f, 5.4f }, left = { -1.85f, -1.3f, -0.45f }, right = { 1.9f, 1.55f, 0.95f };
			for (int i = 0; i < 3; i++) b.Worn(left[i], ledge[i], 0.04f, right[i], ledge[i + 1], Thick - 0.05f, 0.05f, 0.04f, 0);
			b.Worn(-3.25f, -0.4f, 0f, -2.35f, 3.1f, Thick, 0.05f, 0.04f);
			b.Worn(-2.95f, 3.1f, 0.05f, -2.35f, 3.75f, Thick - 0.05f, 0.06f, 0.04f);
			b.Worn(2.35f, -0.4f, 0f, 3.25f, 2.3f, Thick, 0.06f, 0.04f);
			b.Worn(2.35f, 2.3f, 0.05f, 2.8f, 3.3f, Thick - 0.05f, 0.06f, 0.04f);
			b.Use(Surface.StoneTrim);
			Voussoirs(b, Thick - 0.25f, Thick + 0.09f, 0.42f);
			MouthSolids(b, 2.35f, 4.35f, Thick);
			b.SolidBetween(-3.25f, -0.4f, 0f, -2.35f, 3.1f, Thick);
			b.SolidBetween(2.35f, -0.4f, 0f, 3.25f, 2.3f, Thick);
		}

		private static void Cella(PieceBuilder b, float half, Surface skin, Surface trim)
		{
			float inside = EntranceFaces.WayHalf + 0.05f, deep = EntranceFaces.WayLong + 0.15f, back = deep + 0.6f;
			b.Use(skin);
			for (int side = -1; side <= 1; side += 2) Side(b, side * inside, side * half, -0.5f, Top, -back, 0f, 0f, -1, Faces.Bottom);
			b.Box(-inside, -0.5f, -back, inside, Top, -deep, 0f, -1, Faces.Bottom);
			b.Box(-inside, EntranceFaces.WayHigh + 0.08f, -deep, inside, Top, 0f);
			b.Use(trim);
			for (int side = -1; side <= 1; side += 2)
			{
				// Shallow piers down each side with sloped heads, a plinth and a course under the roof.
				for (int i = 0; i < 3; i++)
				{
					float z = -0.75f - i * 2.15f, x0 = side * (half - 0.05f), x1 = side * (half + 0.24f), tip = side * (half + 0.02f);
					Side(b, x0, x1, -0.4f, Top - 0.7f, z - 0.36f, z + 0.36f, 0.035f, 0);
					if (!b.Middling) continue;
					float l = Math.Min(x0, x1), r = Math.Max(x0, x1), tl = Math.Min(x0, tip), tr = Math.Max(x0, tip), low = Top - 0.7f, high = Top - 0.4f;
					b.Hexa(new[] { V(l, low, z - 0.36f), V(r, low, z - 0.36f), V(tl, high, z - 0.36f), V(tr, high, z - 0.36f), V(l, low, z + 0.36f), V(r, low, z + 0.36f), V(tl, high, z + 0.36f), V(tr, high, z + 0.36f) }, 0.02f);
				}
				Side(b, side * (half - 0.05f), side * (half + 0.12f), -0.4f, 0.45f, -back - 0.12f, 0f, 0.03f, 2);
				Side(b, side * (half - 0.05f), side * (half + 0.1f), Top - 0.28f, Top - 0.06f, -back - 0.1f, 0f, 0.03f, 2);
			}
			b.Box(-half - 0.12f, -0.4f, -back - 0.12f, half + 0.12f, 0.45f, -back + 0.05f, 0.03f, 0);
			b.Box(-half - 0.1f, Top - 0.28f, -back - 0.1f, half + 0.1f, Top - 0.06f, -back + 0.05f, 0.03f, 0);
			b.SolidBetween(-half - 0.1f, -0.5f, -back, -inside, Top, 0f);
			b.SolidBetween(inside, -0.5f, -back, half + 0.1f, Top, 0f);
			b.SolidBetween(-inside, -0.5f, -back, inside, Top, -deep);
			b.SolidBetween(-inside, EntranceFaces.WayHigh + 0.08f, -deep, inside, Top, 0f);
		}

		private static void CellaIron(PieceBuilder b)
		{
			const float back = 5.8f;
			b.Use(Surface.Metal);
			int steps = b.Sides(24);
			Vector3 At(float t, float grow, float z)
			{
				// A flattened barrel that clears the corners of the way in.
				double a = Math.PI * (1.0 - t);
				float c = (float)Math.Cos(a), s = Math.Max(0f, (float)Math.Sin(a));
				return V((3.25f + grow) * Math.Sign(c) * (float)Math.Pow(Math.Abs(c), 0.5), t <= 0f || t >= 1f ? -0.5f : (5.75f + grow) * (float)Math.Pow(s, 0.5), z);
			}
			var skin = new Vector3[steps + 1, 2];
			var end = new Vector3[steps + 1, 2];
			for (int i = 0; i <= steps; i++)
			{
				skin[i, 0] = At(i / (float)steps, 0f, 0.1f);
				skin[i, 1] = end[i, 0] = At(i / (float)steps, 0f, -back);
				end[i, 1] = V(0f, 0.5f, -back);
			}
			b.Net(skin, 50f);
			b.Net(end);
			// It stands higher than the plate before it, so its front is closed as far down as the plate covers.
			var brow = new Vector3[steps + 1, 2];
			for (int i = 0; i <= steps; i++)
			{
				brow[i, 0] = V(skin[i, 0].x * 0.82f, skin[i, 0].y * 0.82f, 0.1f);
				brow[i, 1] = skin[i, 0];
			}
			b.Net(brow);
			for (int k = 0; k < 5; k++)
			{
				var rib = new List<Vector3>();
				for (int i = 0; i <= steps; i++) rib.Add(At(i / (float)steps, 0.06f, -0.3f - k * 1.3f));
				b.Sweep(rib, new[] { new Vector2(-0.13f, -0.1f), new Vector2(0.13f, -0.1f), new Vector2(0.13f, 0.1f), new Vector2(-0.13f, 0.1f) }, V(0f, 0f, 1f));
			}
			Lining(b, 5.3f);
			b.SolidBetween(-3.4f, -0.5f, -back, -2.55f, 5f, 0f);
			b.SolidBetween(2.55f, -0.5f, -back, 3.4f, 5f, 0f);
			b.SolidBetween(-3f, 5.1f, -back, 3f, 5.75f, 0f);
			b.SolidBetween(-3f, -0.5f, -back, 3f, 5.2f, -5.3f);
		}

		/// <summary>One side of a roof between two heights of its slope, from z0 to z1. Both sides are laid out as Hexa counts corners.</summary>
		private static void Slab(PieceBuilder b, int side, Vector2 low, Vector2 up, float under, float lowThick, float upThick, float z0, float z1, float bevel)
		{
			var corners = new Vector3[8];
			for (int k = 0; k < 2; k++)
			{
				float z = k == 0 ? z0 : z1;
				Vector3 lo = V(side * low.x, low.y - under, z), lt = V(side * low.x, low.y + lowThick, z), uo = V(side * up.x, up.y - under, z), ut = V(side * up.x, up.y + upThick, z);
				corners[k * 4] = side < 0 ? lo : uo;
				corners[k * 4 + 1] = side < 0 ? uo : lo;
				corners[k * 4 + 2] = side < 0 ? lt : ut;
				corners[k * 4 + 3] = side < 0 ? ut : lt;
			}
			b.Hexa(corners, bevel, 2);
		}

		/// <summary>Slabs of stone laid as a steep roof over a cella, each over the edge of the one below, with a coped gable before them.</summary>
		private static void GableRoof(PieceBuilder b)
		{
			float half = Wall + 0.35f, high = 2.9f, z0 = -6.05f, z1 = 0.95f;
			int rows = b.Level == 0 ? 9 : b.Level == 1 ? 6 : 1;
			b.Use(Surface.Stone);
			b.Extrude(new[] { new Vector2(-Wall, 0f), new Vector2(Wall, 0f), new Vector2(0f, high - 0.35f) }, z0 + 0.2f, z1 - 0.1f);
			b.Use(Surface.StoneTrim);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float a = i / (float)rows, c = Math.Min(1f, (i + 1.15f) / rows);
					Slab(b, side, new Vector2(half * (1f - a), high * a), new Vector2(half * (1f - c), high * c), 0.03f, rows > 1 ? 0.11f : 0.06f, 0.03f, z0, z1 - 0.32f, 0.02f);
				}
				b.Beam(V(side * (half + 0.02f), 0.05f, z1 - 0.15f), V(0f, high + 0.12f, z1 - 0.15f), 0.42f, 0.24f, V(side * high, half, 0f), 0.03f);
				b.Box(side * half - 0.28f, -0.3f, z1 - 0.4f, side * half + 0.28f, 0.28f, z1 + 0.1f, 0.04f);
			}
			b.Box(-0.16f, high - 0.12f, z0, 0.16f, high + 0.12f, z1 - 0.3f, 0.05f, 2);
			b.Lathe(V(0f, high + 0.15f, z1 - 0.15f), new[] { new Vector2(0.24f, 0f), new Vector2(0.24f, 0.16f), new Vector2(0.12f, 0.28f), new Vector2(0.2f, 0.5f), new Vector2(0f, 0.95f) }, b.Sides(8));
			b.SolidBetween(-half, 0f, z0, half, high * 0.45f, z1);
			b.SolidBetween(-half * 0.5f, high * 0.45f, z0, half * 0.5f, high * 0.9f, z1);
		}

		/// <summary>A low roof over the wide cella and the porch before it, with its two pediments.</summary>
		private static void TempleRoof(PieceBuilder b)
		{
			float half = 5.75f, high = 2.05f, z0 = -6.1f, z1 = 3.55f, eaves = 1.24f;
			b.Use(Surface.StoneTrim);
			// The entablature: a beam, a frieze with raised blocks, and the cornice.
			b.Box(-5.35f, 0f, z0 + 0.25f, 5.35f, 0.5f, z1 - 0.3f, 0.03f, 0);
			b.Box(-5.28f, 0.5f, z0 + 0.32f, 5.28f, 1.0f, z1 - 0.37f, 0f, 0);
			b.Box(-half, 1.0f, z0, half, eaves, z1, 0.04f, 0);
			if (b.Middling)
			{
				for (int i = 0; i <= 10; i++) b.Box(-5.2f + i, 0.52f, z1 - 0.4f, -4.8f + i, 1.0f, z1 - 0.3f, 0.02f);
				for (int i = 0; i <= 8; i++)
				{
					float z = z0 + 0.6f + i * 1.02f;
					for (int side = -1; side <= 1; side += 2) b.Box(side * 5.31f - 0.05f, 0.52f, z - 0.2f, side * 5.31f + 0.05f, 1.0f, z + 0.2f, 0.02f);
				}
			}
			b.Use(Surface.Stone);
			b.Extrude(new[] { new Vector2(-half + 0.35f, eaves), new Vector2(half - 0.35f, eaves), new Vector2(0f, eaves + high - 0.15f) }, z0 + 0.35f, z1 - 0.38f);
			b.Use(Surface.StoneTrim);
			for (int side = -1; side <= 1; side += 2)
			{
				Slab(b, side, new Vector2(half, eaves), new Vector2(0f, eaves + high), 0.02f, 0.1f, 0.1f, z0 + 0.1f, z1 - 0.1f, 0f);
				foreach (float z in new[] { z1 - 0.2f, z0 + 0.2f }) b.Beam(V(side * half, eaves, z), V(0f, eaves + high, z), 0.4f, 0.3f, V(side * high, half, 0f), 0.03f);
				for (int i = 1; b.Middling && i < 12; i++)
				{
					float z = z0 + 0.3f + i * (z1 - z0 - 0.6f) / 12f;
					b.Beam(V(side * half, eaves + 0.1f, z), V(0f, eaves + 0.1f + high, z), 0.09f, 0.1f, V(side * high, half, 0f), 0f);
				}
				b.Lathe(V(side * (half - 0.2f), eaves, z1 - 0.25f), new[] { new Vector2(0.26f, 0f), new Vector2(0.2f, 0.35f), new Vector2(0.3f, 0.65f), new Vector2(0f, 1.05f) }, b.Sides(8));
			}
			b.Lathe(V(0f, eaves + high, z1 - 0.25f), new[] { new Vector2(0.3f, 0f), new Vector2(0.22f, 0.35f), new Vector2(0.36f, 0.75f), new Vector2(0f, 1.3f) }, b.Sides(8));
			// A disc in the pediment, for whoever is worshipped here.
			b.Push(V(0f, 1.95f, z1 - 0.38f), V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(0.52f, 0f), new Vector2(0.52f, 0.1f), new Vector2(0.4f, 0.1f), new Vector2(0.36f, 0.05f), new Vector2(0.18f, 0.05f), new Vector2(0f, 0.16f) }, b.Sides(20));
			b.Pop();
			b.SolidBetween(-half, 0f, z0, half, eaves, z1);
			b.SolidBetween(-half * 0.55f, eaves, z0, half * 0.55f, eaves + high * 0.6f, z1);
		}

		/// <summary>The top of a gatehouse: a floor on corbels and teeth all round.</summary>
		private static void Battlements(PieceBuilder b)
		{
			float x = Wall + 0.32f, z0 = -6.1f, z1 = 1.3f;
			b.Use(Surface.StoneTrim);
			b.Box(-x, 0f, z0, x, 0.3f, z1, 0.03f, 0);
			b.Use(Surface.Stone);
			void Teeth(bool across, float line, float from, float to)
			{
				int count = Math.Max(2, (int)Math.Round((to - from) / 1.15f));
				float each = (to - from) / count, l = line - 0.19f, r = line + 0.19f;
				if (across) b.Box(from, 0.3f, l, to, 0.95f, r, 0.02f, 0);
				else b.Box(l, 0.3f, from, r, 0.95f, to, 0.02f, 2);
				for (int i = 0; i < count; i++)
				{
					float a = from + each * (i + 0.18f), c = from + each * (i + 0.82f);
					if (across) b.Worn(a, 0.95f, l, c, 1.65f, r, 0.015f, 0.03f, 0);
					else b.Worn(l, 0.95f, a, r, 1.65f, c, 0.015f, 0.03f, 2);
				}
			}
			Teeth(true, z1 - 0.2f, -x, x);
			Teeth(true, z0 + 0.2f, -x, x);
			Teeth(false, -x + 0.2f, z0 + 0.4f, z1 - 0.4f);
			Teeth(false, x - 0.2f, z0 + 0.4f, z1 - 0.4f);
			b.Use(Surface.StoneTrim);
			for (int i = 0; b.Middling && i < 9; i++)
			{
				float at = -Wall + 0.2f + i * (Wall * 2f - 0.4f) / 8f, l = at - 0.14f, r = at + 0.14f;
				b.Hexa(new[] { V(l, -0.6f, 0.86f), V(r, -0.6f, 0.86f), V(l, 0f, 0.86f), V(r, 0f, 0.86f), V(l, -0.42f, 0.98f), V(r, -0.42f, 0.98f), V(l, 0f, z1 - 0.05f), V(r, 0f, z1 - 0.05f) }, 0.025f);
			}
			b.SolidBetween(-x, 0f, z0, x, 0.95f, z1);
		}

		/// <summary>Slabs set back one on the other like a stepped lid, a stone chest on top.</summary>
		private static void CryptRoof(PieceBuilder b)
		{
			const float mid = -2.5f;
			float[] half = { 3.65f, 3.05f, 2.4f, 1.6f }, deep = { 3.75f, 3.1f, 2.45f, 1.75f }, at = { 0f, 0.36f, 0.78f, 1.2f, 1.62f };
			b.Use(Surface.StoneTrim);
			for (int i = 0; i < 4; i++) b.Worn(-half[i], at[i], mid - deep[i], half[i], at[i + 1], mid + deep[i], 0.03f, 0.05f, 0);
			b.Use(Surface.Carved);
			b.Worn(-0.62f, 1.62f, mid - 1.2f, 0.62f, 2.3f, mid + 1.2f, 0.02f, 0.05f, 2);
			b.Extrude(new[] { new Vector2(-0.75f, 2.3f), new Vector2(0.75f, 2.3f), new Vector2(0.62f, 2.5f), new Vector2(0f, 2.85f), new Vector2(-0.62f, 2.5f) }, mid - 1.35f, mid + 1.35f, 0.02f);
			b.SolidBetween(-3.6f, 0f, mid - 3.7f, 3.6f, 0.8f, mid + 3.7f);
			b.SolidBetween(-2.2f, 0.8f, mid - 2.3f, 2.2f, 2.2f, mid + 2.3f);
		}

		/// <summary>What is left of a round tower about the first stretch of the way in, open towards the front.</summary>
		private static void TowerRing(PieceBuilder b)
		{
			const float outer = 4.95f, inner = 4.05f, middle = -2.6f, gap = 34f, foot = 0.18f, turn = (float)Math.PI / 180f;
			int steps = b.Level == 0 ? 40 : b.Level == 1 ? 24 : 12;
			float each = (360f - 2f * gap) / steps;
			float Head(int i)
			{
				if (i < 0 || i >= steps) return -0.5f;
				// Highest at the back left, broken down towards the front right.
				float angle = gap + each * (i + 0.5f);
				float h = 7.4f + 1.9f * (float)Math.Cos(angle * turn - 3.7f) + (Noise(V(angle * 0.055f, 0.4f, 0f), 83) - 0.5f) * 2.2f;
				return (float)Math.Round(Math.Max(5.5f, h) / 0.36f) * 0.36f;
			}
			Vector3 On(float angle, float r, float y) => V((float)Math.Sin(angle * turn) * r, y, middle + (float)Math.Cos(angle * turn) * r);
			// How far out the leaning outside of a stretch as high as h is at a height.
			float Out(float y, float h) => outer + foot * (h - y) / (h + 0.5f);
			Vector2 Uv(float angle, float y) => new Vector2(angle * turn * outer, y);
			for (int i = 0; i < steps; i++)
			{
				float a = gap + each * i, c = a + each, h = Head(i), before = Head(i - 1), after = Head(i + 1);
				b.Use(Surface.Stone);
				// The outside leans in a little; the angle runs from the front over +x to the back.
				b.Quad(On(c, outer + foot, -0.5f), On(c, outer, h), On(a, outer, h), On(a, outer + foot, -0.5f), Uv(c, -0.5f), Uv(c, h), Uv(a, h), Uv(a, -0.5f));
				b.Quad(On(a, inner, -0.5f), On(a, inner, h), On(c, inner, h), On(c, inner, -0.5f), Uv(a, -0.5f), Uv(a, h), Uv(c, h), Uv(c, -0.5f));
				b.Quad(On(c, outer, h), On(c, inner, h), On(a, inner, h), On(a, outer, h), -1);
				if (before < h) b.Quad(On(a, Out(before, h), before), On(a, outer, h), On(a, inner, h), On(a, inner, before), -1);
				if (after < h) b.Quad(On(c, inner, after), On(c, inner, h), On(c, outer, h), On(c, Out(after, h), after), -1);
				if (!b.Middling) continue;
				b.Use(Surface.StoneTrim);
				b.Quad(On(c, outer + 0.14f, 4.9f), On(c, outer + 0.14f, 5.15f), On(a, outer + 0.14f, 5.15f), On(a, outer + 0.14f, 4.9f), -1);
				b.Quad(On(c, outer + 0.14f, 5.15f), On(c, outer - 0.1f, 5.24f), On(a, outer - 0.1f, 5.24f), On(a, outer + 0.14f, 5.15f), -1);
				b.Quad(On(a, outer + 0.14f, 4.9f), On(a, outer - 0.1f, 4.84f), On(c, outer - 0.1f, 4.84f), On(c, outer + 0.14f, 4.9f), -1);
			}
			// The upper floor fell in: earth and stones lie on the vault that still covers the way, highest against the wall.
			b.Use(Surface.Rock);
			int round = b.Level == 0 ? 28 : 14, rings = b.Level == 0 ? 6 : 3;
			var floor = new Vector3[rings + 1, round + 1];
			for (int i = 0; i <= rings; i++)
			{
				for (int j = 0; j <= round; j++)
				{
					Vector3 p = On(360f * (j % round) / round, (inner + 0.2f) * i / rings, 0f);
					p.z = Math.Min(p.z, -0.1f);
					float off = (p.x * p.x + (p.z - middle) * (p.z - middle)) / (inner * inner);
					p.y = 5.3f + 0.55f * off * (p.z < middle ? 1f : 0.35f) + (Noise(V(p.x * 0.9f, 0.3f, p.z * 0.9f), 84) - 0.5f) * 0.6f * Math.Min(1f, -p.z);
					floor[i, j] = p;
				}
			}
			b.Net(floor, 34f);
			Lining(b, 5.3f);
			for (int i = 0; i < 12; i++)
			{
				float a = gap + (360f - 2f * gap) * (i + 0.5f) / 12f;
				b.Solid(On(a, (outer + inner) * 0.5f, 2.7f), V(2.3f, 6.4f, 0.95f), 0f, a);
			}
			b.SolidBetween(-3.2f, 5.12f, middle - 3.2f, 3.2f, 5.7f, middle + 3.2f);
		}
	}
}
