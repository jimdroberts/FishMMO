using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands before and beside the way in and tells one entrance from another.</summary>
	internal static partial class EntrancesParts
	{
		private static void Fronts(List<BuiltinPiece> list)
		{
			list.Add(EntrancesPart.PorchFront, Facing.Any, "Entrance Porch", PorchFront);
			list.Add(EntrancesPart.TempleFront, Facing.Any, "Entrance Temple Porch", TempleFront);
			list.Add(EntrancesPart.Turret, Facing.Any, "Entrance Turret", Turret);
			list.Add(EntrancesPart.DwarfFront, Facing.Any, "Entrance Dwarven Front", DwarfFront);
			list.Add(EntrancesPart.DwarfGuard, Facing.Any, "Entrance Dwarven Guard", DwarfGuard);
			list.Add(EntrancesPart.DolmenFront, Facing.Any, "Entrance Dolmen", DolmenFront);
			list.Add(EntrancesPart.KerbStones, Facing.Any, "Entrance Kerb", b => Menhir(b, 0.62f, 1.25f, 0.42f, 3));
			list.Add(EntrancesPart.KerbStones, Facing.Any, "Entrance Kerb Low", b => Menhir(b, 0.72f, 0.95f, 0.45f, 7));
			list.Add(EntrancesPart.Menhir, Facing.Any, "Entrance Menhir", b => Menhir(b, 0.62f, 3.6f, 0.42f, 11));
			list.Add(EntrancesPart.Menhir, Facing.Any, "Entrance Menhir Broad", b => Menhir(b, 0.8f, 3.0f, 0.38f, 17));
			list.Add(EntrancesPart.Menhir, Facing.Any, "Entrance Menhir Leaning", b => Menhir(b, 0.55f, 4.1f, 0.45f, 29));
			list.Add(EntrancesPart.StoneGallery, Facing.Any, "Entrance Stone Gallery", StoneGallery);
			list.Add(EntrancesPart.IceBlades, Facing.Any, "Entrance Ice Blades", b => Cluster(b, Surface.ClearIce, 6, 2.3f, 0.34f));
			list.Add(EntrancesPart.CrystalCluster, Facing.Any, "Entrance Crystal Cluster", b => Cluster(b, Surface.Crystal, 7, 1.5f, 0.2f));
			list.Add(EntrancesPart.RootLimbs, Facing.Any, "Entrance Great Roots", RootLimbs);
			list.Add(EntrancesPart.ThornArch, Facing.Any, "Entrance Thorn Arch", ThornArch);
			list.Add(EntrancesPart.BrokenWing, Facing.Any, "Entrance Broken Wing", BrokenWing);
			list.Add(EntrancesPart.GateLeaf, Facing.Any, "Entrance Gate Leaf", GateLeaf);
			list.Add(EntrancesPart.Urn, Facing.Any, "Entrance Urn", Urn);
			list.Add(EntrancesPart.Banner, Facing.Any, "Entrance Banner", Banner);
		}

		/// <summary>Two pillars and a gabled roof 2.2 m deep before a gate wall.</summary>
		private static void PorchFront(PieceBuilder b)
		{
			const float face = 0.9f, front = 2.9f, x = 2.35f;
			b.Use(Surface.StoneTrim);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * x - 0.42f, -0.4f, front - 0.84f, side * x + 0.42f, 0.55f, front, 0.04f);
				b.Lathe(V(side * x, 0.55f, front - 0.42f), new[] { new Vector2(0.36f, 0f), new Vector2(0.38f, 0.08f), new Vector2(0.28f, 0.2f), new Vector2(0.26f, 2.6f), new Vector2(0.24f, 2.62f), new Vector2(0.32f, 2.72f), new Vector2(0.42f, 3.0f) }, b.Sides(14));
				b.Box(side * x - 0.45f, 3.55f, front - 0.87f, side * x + 0.45f, 3.78f, front + 0.03f, 0.03f);
				// The beam back to the wall, on a corbel there.
				b.Box(side * x - 0.3f, 3.78f, face - 0.05f, side * x + 0.3f, 4.2f, front - 0.1f, 0.03f, 2);
				b.Box(side * x - 0.26f, 3.4f, face - 0.05f, side * x + 0.26f, 3.78f, face + 0.4f, 0.05f);
			}
			b.Box(-x - 0.42f, 3.78f, front - 0.78f, x + 0.42f, 4.28f, front - 0.06f, 0.035f, 0);
			b.Use(Surface.Stone);
			b.Extrude(new[] { new Vector2(-x - 0.4f, 4.28f), new Vector2(x + 0.4f, 4.28f), new Vector2(0f, 6.15f) }, front - 0.7f, front - 0.14f, 0.01f);
			b.Use(Surface.Planks);
			// The underside, so that the roof is not seen through from the door.
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 a = V(side * (x + 0.55f), 4.1f, front - 0.7f), c = V(0f, 6.1f, front - 0.7f), d = V(0f, 6.1f, face), e = V(side * (x + 0.55f), 4.1f, face);
				if (side > 0) b.Quad(a, c, d, e, 2);
				else b.Quad(a, e, d, c, 2);
			}
			b.Use(Surface.StoneTrim);
			int rows = b.Level == 0 ? 7 : b.Level == 1 ? 4 : 1;
			float half = x + 0.75f, eaves = 4.06f, high = 2.2f;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float a = i / (float)rows, c = Math.Min(1f, (i + 1.15f) / rows);
					Slab(b, side, new Vector2(half * (1f - a), eaves + high * a), new Vector2(half * (1f - c), eaves + high * c), 0.03f, rows > 1 ? 0.06f : 0.05f, 0.03f, face - 0.05f, front - 0.05f, 0.02f);
				}
				// A coping up each edge of the slope: from the side the bare ends of the courses look like slats with gaps.
				foreach (float z in new[] { face + 0.1f, front - 0.05f }) b.Beam(V(side * (half + 0.04f), eaves, z), V(0f, eaves + high + 0.04f, z), 0.24f, 0.22f, V(side * high, half, 0f), 0.03f);
			}
			b.Box(-0.13f, eaves + high - 0.08f, face, 0.13f, eaves + high + 0.17f, front + 0.12f, 0.04f, 2);
			b.Push(V(0f, 5.05f, front - 0.14f), V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(0.4f, 0f), new Vector2(0.4f, 0.07f), new Vector2(0.28f, 0.07f), new Vector2(0.24f, 0.02f), new Vector2(0f, 0.02f) }, b.Sides(16));
			b.Pop();
			for (int side = -1; side <= 1; side += 2) b.SolidBetween(side * x - 0.42f, -0.4f, front - 0.84f, side * x + 0.42f, 3.8f, front);
			b.SolidBetween(-half, 3.78f, face, half, 4.6f, front);
			b.SolidBetween(-half * 0.5f, 4.6f, face, half * 0.5f, 5.9f, front);
		}

		/// <summary>Four columns before the wide wall, on whose heads the temple's roof lies.</summary>
		private static void TempleFront(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			foreach (float x in new[] { -4.7f, -2.15f, 2.15f, 4.7f })
			{
				var at = V(x, 0f, 2.75f);
				b.Box(x - 0.55f, -0.02f, 2.2f, x + 0.55f, 0.16f, 3.3f, 0.03f);
				int flutes = b.Sides(20);
				b.Lathe(at, new[] { new Vector2(0.52f, 0.16f), new Vector2(0.52f, 0.3f), new Vector2(0.44f, 0.38f) }, flutes);
				// The shaft: hollowed all round and drawn in towards the top.
				var rings = new List<Vector3[]>();
				float[] ys = { 0.38f, 1.9f, 3.6f, 4.75f }, rs = { 0.43f, 0.425f, 0.39f, 0.35f };
				int points = b.Level == 0 ? 40 : b.Level == 1 ? 16 : 8;
				for (int k = 0; k < 4; k++)
				{
					var ring = new Vector3[points];
					for (int i = 0; i < points; i++)
					{
						double a = Math.PI * 2.0 * i / points;
						float r = rs[k] * (b.Fine && i % 2 == 1 ? 0.92f : 1f);
						ring[i] = at + V((float)Math.Sin(a) * r, ys[k], (float)Math.Cos(a) * r);
					}
					rings.Add(ring);
				}
				b.Loft(rings, false, false, 24f);
				b.Lathe(at, new[] { new Vector2(0.36f, 4.75f), new Vector2(0.38f, 4.85f), new Vector2(0.36f, 4.9f), new Vector2(0.56f, 5.15f), new Vector2(0.58f, 5.22f) }, flutes);
				b.Box(x - 0.62f, 5.22f, 2.13f, x + 0.62f, Top, 3.37f, 0.03f);
				b.SolidBetween(x - 0.45f, 0f, 2.3f, x + 0.45f, Top, 3.2f);
			}
			// The wide wall's own front beside the gate wall.
			b.Use(Surface.Stone);
			for (int side = -1; side <= 1; side += 2)
			{
				Side(b, side * (Wall - 0.02f), side * 4.9f, -0.5f, Top, 0f, Thick, 0f, -1, Faces.Bottom);
				b.SolidBetween(Math.Min(side * Wall, side * 4.9f), -0.5f, 0f, Math.Max(side * Wall, side * 4.9f), Top, Thick);
			}
			b.Use(Surface.StoneTrim);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 4.7f - 0.4f, 0f, Thick - 0.05f, side * 4.7f + 0.4f, Top - 0.35f, Thick + 0.2f, 0.03f);
				b.Box(side * 4.7f - 0.48f, Top - 0.35f, Thick - 0.05f, side * 4.7f + 0.48f, Top, Thick + 0.28f, 0.03f);
			}
		}

		/// <summary>A round turret that flanks a gate, 2.9 m across and 8 m high with its teeth.</summary>
		private static void Turret(PieceBuilder b)
		{
			int sides = b.Sides(24);
			b.Use(Surface.Stone);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.85f, -0.5f), new Vector2(1.72f, 0.3f), new Vector2(1.47f, 1.6f), new Vector2(1.42f, 6.2f) }, sides);
			b.Use(Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.42f, 1.55f), new Vector2(1.56f, 1.58f), new Vector2(1.56f, 1.74f), new Vector2(1.44f, 1.84f) }, sides);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.40f, 5.9f), new Vector2(1.72f, 6.35f), new Vector2(1.76f, 6.4f), new Vector2(1.76f, 6.65f), new Vector2(0f, 6.65f) }, sides);
			b.Use(Surface.Stone);
			if (b.Middling)
			{
				for (int i = 0; i < 8; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 45f, 0f));
					b.Box(-0.7f, 6.65f, 1.38f, 0.7f, 7.15f, 1.68f, 0.02f, 0);
					b.Worn(-0.4f, 7.15f, 1.38f, 0.4f, 7.85f, 1.68f, 0.015f, 0.03f, 0);
					b.Pop();
				}
			}
			else b.Lathe(Vector3.zero, new[] { new Vector2(1.72f, 6.65f), new Vector2(1.72f, 7.5f), new Vector2(1.36f, 7.5f), new Vector2(1.36f, 6.65f) }, sides);
			// Slits, dressed in a paler stone.
			for (int i = -1; b.Middling && i <= 1; i++)
			{
				b.Push(Vector3.zero, V(0f, i * 52f, 0f));
				float y = 3.5f + (i == 0 ? 0f : 0.5f);
				b.Use(Surface.StoneTrim);
				b.Box(-0.26f, y - 0.75f, 1.3f, -0.07f, y + 0.75f, 1.5f, 0.02f);
				b.Box(0.07f, y - 0.75f, 1.3f, 0.26f, y + 0.75f, 1.5f, 0.02f);
				b.Box(-0.26f, y + 0.75f, 1.3f, 0.26f, y + 0.95f, 1.5f, 0.02f);
				b.Box(-0.26f, y - 0.95f, 1.3f, 0.26f, y - 0.75f, 1.5f, 0.02f);
				b.Use(Swatch.Soot);
				b.Box(-0.07f, y - 0.75f, 1.3f, 0.07f, y + 0.75f, 1.452f);
				b.Pop();
			}
			b.Solid(V(0f, 3f, 0f), V(2.7f, 7.2f, 2.7f));
			b.Solid(V(0f, 3f, 0f), V(2.7f, 7.2f, 2.7f), 0f, 45f);
		}

		/// <summary>A gate cut for people who think in squares: steps of stone one inside the other, a heavy lintel, bands of knots.</summary>
		private static void DwarfFront(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			float[] outer = { 5.6f, 4.3f }, inner = { 4.2f, 2.95f }, high = { 7.6f, 6.6f }, under = { 6.35f, 5.35f }, z1 = { 1.7f, 1.35f };
			for (int k = 0; k < 2; k++)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					// Legs that lean in, broad at the foot.
					float a = side * inner[k], c = side * outer[k], up = side * (outer[k] - 0.35f), l0 = Math.Min(a, c), r0 = Math.Max(a, c), l1 = Math.Min(a, up), r1 = Math.Max(a, up);
					b.Hexa(new[] { V(l0, -0.5f, 0f), V(r0, -0.5f, 0f), V(l1, under[k], 0f), V(r1, under[k], 0f), V(l0, -0.5f, z1[k]), V(r0, -0.5f, z1[k]), V(l1, under[k], z1[k] - 0.15f), V(r1, under[k], z1[k] - 0.15f) }, 0.07f, 1);
				}
				float w = outer[k] - 0.2f;
				b.Hexa(new[] { V(-w, under[k], 0f), V(w, under[k], 0f), V(-w + 0.9f, high[k], 0f), V(w - 0.9f, high[k], 0f), V(-w, under[k], z1[k]), V(w, under[k], z1[k]), V(-w + 0.9f, high[k], z1[k] - 0.1f), V(w - 0.9f, high[k], z1[k] - 0.1f) }, 0.07f, 0);
			}
			// The bank leans away behind it.
			Cheeks(b, 5.42f, 4f, 6.6f, 6f, 2.8f);
			b.Use(Surface.StoneTrim);
			// A band of interlaced squares over the lintel and down the inner legs.
			void Knot(float x, float y, float z, float size)
			{
				b.Push(V(x, y, z), V(0f, 0f, 45f));
				float r = size * 0.5f, t = size * 0.13f;
				b.Box(-r, -r, 0f, r, -r + t, 0.07f, 0.012f);
				b.Box(-r, r - t, 0f, r, r, 0.07f, 0.012f);
				b.Box(-r, -r + t, 0f, -r + t, r - t, 0.07f, 0.012f);
				b.Box(r - t, -r + t, 0f, r, r - t, 0.07f, 0.012f);
				b.Box(-t, -t, 0f, t, t, 0.09f, 0.012f);
				b.Pop();
			}
			if (b.Middling)
			{
				for (int i = 0; i < 7; i++) Knot(-2.55f + i * 0.85f, 5.95f, 1.30f, 0.56f);
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 5; i++) Knot(side * 3.55f, 0.75f + i * 0.98f, 1.30f - i * 0.02f, 0.6f);
				}
			}
			b.Box(-4.1f, 5.4f, 1.1f, 4.1f, 5.5f, 1.42f, 0.02f, 0);
			b.Box(-3.9f, 6.4f, 1.1f, 3.9f, 6.5f, 1.4f, 0.02f, 0);
			b.Use(Surface.Gilded);
			// The one thing that shines: a hammer over the door.
			b.Box(-0.09f, 6.62f, 1.55f, 0.09f, 7.25f, 1.72f, 0.02f);
			b.Box(-0.42f, 7.05f, 1.52f, 0.42f, 7.38f, 1.76f, 0.05f);
			for (int side = -1; side <= 1; side += 2) b.SolidBetween(Math.Min(side * 2.95f, side * 5.6f), -0.5f, 0f, Math.Max(side * 2.95f, side * 5.6f), 6.4f, 1.6f);
			b.SolidBetween(-5f, 5.35f, 0f, 5f, 7.4f, 1.6f);
		}

		private static void DwarfGuard(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.75f, -0.4f, -0.7f, 0.75f, 0.55f, 0.7f, 0.05f);
			b.Box(-0.65f, 0.55f, -0.6f, 0.65f, 0.7f, 0.6f, 0.03f);
			b.Use(Surface.Carved);
			b.Push(V(0f, 0.7f, 0f), default, V(1.25f, 1f, 1.2f));
			b.Figure(Vector3.zero, 2.7f, new FigureLook { Arms = FigureArms.SwordDown, Robe = false, Beard = true, Helmet = true, Cloak = true, Build = 1.35f });
			b.Pop();
			b.SolidBetween(-0.75f, -0.4f, -0.7f, 0.75f, 3.2f, 0.7f);
		}

		/// <summary>Great slabs on edge with a capstone, and flat stones built up to the arch between them.</summary>
		private static void DolmenFront(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			b.ArchedWall(-3.6f, 3.6f, 4.3f, Half, Spring, Rise, 0f, 0.55f, false, ArchSteps(b), true);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Worn(side * 2.12f - 0.52f, -0.5f, 0.2f, side * 2.12f + 0.52f, 3.75f + side * 0.08f, 1.25f, 0.09f, 0.12f, 1);
				b.Worn(side * 3.35f - 0.58f, -0.5f, 0.05f, side * 3.35f + 0.58f, 2.95f - side * 0.2f, 0.9f, 0.1f, 0.12f, 1);
				b.Worn(side * 4.55f - 0.55f, -0.5f, -0.25f, side * 4.55f + 0.55f, 2.0f + side * 0.15f, 0.5f, 0.1f, 0.12f, 1);
				// Thin courses fill the gap between the slab and the arch.
				if (!b.Middling) continue;
				for (int i = 0; i < 6; i++)
				{
					float y = 0.02f + i * 0.61f;
					Side(b, side * (Half + 0.012f), side * 1.72f, y, y + 0.57f, 0.35f, 0.98f - 0.05f * (i % 2), 0.05f, 0);
				}
			}
			b.Worn(-3.05f, 3.72f, 0.0f, 3.15f, 4.65f, 1.65f, 0.12f, 0.16f, 0);
			b.Worn(-2.0f, 4.6f, -0.4f, 2.2f, 5.25f, 1.0f, 0.12f, 0.16f, 0);
			b.Use(Surface.Carved);
			// Rings cut into the uprights, older than anybody's memory of what they mean.
			for (int side = -1; b.Fine && side <= 1; side += 2)
			{
				for (int k = 1; k <= 3; k++)
				{
					var ring = new List<Vector3>();
					for (int i = 0; i <= 14; i++)
					{
						double a = Math.PI * 2.0 * i / 14.0;
						ring.Add(V(side * 2.14f + (float)Math.Sin(a) * 0.1f * k, 2.35f + (float)Math.Cos(a) * 0.1f * k, 1.245f));
					}
					b.Tube(ring, 0.018f, 5);
				}
			}
			MouthSolids(b, 3.6f, 4.3f, 0.55f);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Solid(V(side * 2.14f, 1.6f, 0.72f), V(1.05f, 4.2f, 1.05f));
				b.Solid(V(side * 3.4f, 1.2f, 0.45f), V(1.1f, 3.4f, 0.9f));
				b.Solid(V(side * 4.55f, 0.75f, 0.12f), V(1.1f, 2.5f, 0.75f));
			}
			b.SolidBetween(-3f, 3.75f, 0f, 3.1f, 4.6f, 1.6f);
		}

		/// <summary>A standing stone nobody squared: broad, thin, narrowing and a little bent.</summary>
		private static void Menhir(PieceBuilder b, float half, float high, float deep, int seed)
		{
			b.Use(Surface.Rock);
			int rows = b.Level == 0 ? 7 : b.Level == 1 ? 4 : 2, sides = b.Level == 0 ? 14 : b.Level == 1 ? 10 : 6;
			var rings = new List<Vector3[]>();
			for (int j = 0; j <= rows; j++)
			{
				float v = j / (float)rows, y = -0.5f + (high + 0.5f) * v, narrow = 1f - 0.22f * v - (v > 0.82f ? (v - 0.82f) * 1.6f : 0f);
				float bend = (Noise(V(seed, v * 1.7f, 0f), seed) - 0.5f) * 0.5f * v;
				var ring = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					double a = Math.PI * 2.0 * i / sides;
					float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
					var d = V(Math.Sign(s) * (float)Math.Pow(Math.Abs(s), 0.7), 0f, Math.Sign(c) * (float)Math.Pow(Math.Abs(c), 0.7));
					float rough = 0.86f + 0.3f * Noise(V(s * 1.6f, y * 1.1f, c * 1.6f) + V(seed, 0f, 0f), seed);
					ring[i] = V(d.x * half * narrow * rough + bend, y + (v > 0.9f ? s * 0.16f : 0f), d.z * deep * narrow * rough);
				}
				rings.Add(ring);
			}
			b.Loft(rings, false, true, 34f);
			b.SolidBetween(-half * 0.85f, -0.5f, -deep * 0.85f, half * 0.85f, high * 0.95f, deep * 0.85f);
		}

		/// <summary>Pairs of great slabs with a roof of others: a passage of stones over the first stretch of the way in, three stones across the front.</summary>
		private static void StoneGallery(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			b.ArchedWall(-3.0f, 3.0f, 4.5f, Half, Spring, Rise, -0.02f, 0.4f, false, ArchSteps(b), true);
			for (int side = -1; side <= 1; side += 2)
			{
				// The trilithon at the front.
				b.Worn(side * 2.25f - 0.68f, -0.5f, 0.15f, side * 2.25f + 0.68f, 4.35f, 1.35f, 0.1f, 0.14f, 1);
				for (int i = 0; i < 4; i++)
				{
					float z = -0.55f - i * 1.42f, top = 5.15f + b.Random.Between(-0.05f, 0.12f), lean = b.Random.Between(0f, 0.18f);
					float x0 = side * 2.62f, x1 = side * (3.35f + lean);
					b.Worn(Math.Min(x0, x1), -0.5f, z - 0.66f, Math.Max(x0, x1), top, z + 0.66f, 0.07f, 0.12f, 1);
				}
			}
			b.Worn(-3.35f, 4.35f, 0.05f, 3.45f, 5.45f, 1.5f, 0.12f, 0.16f, 0);
			for (int i = 0; i < 3; i++)
			{
				float z = -1.0f - i * 1.95f;
				b.Worn(-3.5f + b.Random.Between(-0.2f, 0.2f), 5.16f, z - 0.94f, 3.5f + b.Random.Between(-0.2f, 0.2f), 5.95f + b.Random.Between(-0.08f, 0.15f), z + 0.94f, 0.1f, 0.16f, 0);
			}
			b.Worn(-3.0f, -0.5f, -6.3f, 3.0f, 5.2f, -5.35f, 0.1f, 0.12f);
			Lining(b, 5.3f);
			MouthSolids(b, 3f, 4.5f, 0.4f);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Solid(V(side * 2.25f, 1.9f, 0.75f), V(1.36f, 5f, 1.2f));
				b.Solid(V(side * 3.05f, 2.3f, -2.75f), V(0.86f, 5.7f, 5.8f));
			}
			b.SolidBetween(-3.3f, 4.4f, 0.05f, 3.4f, 5.4f, 1.5f);
			b.SolidBetween(-3.5f, 5.16f, -5.9f, 3.5f, 5.95f, 0f);
			b.SolidBetween(-3f, -0.5f, -6.3f, 3f, 5.2f, -5.35f);
		}

		private static void Cluster(PieceBuilder b, Surface skin, int count, float tall, float radius)
		{
			b.Use(Surface.Rock);
			b.Boulder(V(0f, 0f, 0f), V(tall * 0.42f, tall * 0.16f, tall * 0.36f), 0.35f, 5, -0.3f);
			b.Use(skin);
			if (!b.Middling) count = count * 2 / 3;
			for (int i = 0; i < count; i++)
			{
				float angle = i == 0 ? 0f : 360f * i / (count - 1), out0 = i == 0 ? 0f : tall * 0.14f, lean = i == 0 ? 4f : b.Random.Between(18f, 38f), a = angle * (float)Math.PI / 180f;
				float size = i == 0 ? 1f : b.Random.Between(0.45f, 0.8f);
				b.Push(V((float)Math.Sin(a) * out0, 0f, (float)Math.Cos(a) * out0), V(0f, angle, 0f));
				Blade(b, Vector3.zero, V(lean, 0f, 0f), tall * size, radius * (0.5f + 0.5f * size));
				b.Pop();
			}
			b.Solid(V(0f, tall * 0.3f, 0f), V(tall * 0.5f, tall * 0.8f, tall * 0.5f));
		}

		/// <summary>The stump of a great tree on top of the mass, its roots hanging down on both sides of the opening and into the ground.</summary>
		private static void RootLimbs(PieceBuilder b)
		{
			b.Use(Surface.Log);
			// The bole, broken off high up, flaring into its roots.
			int sides = b.Sides(18);
			var rings = new List<Vector3[]>();
			float[] ys = { 5.3f, 6.2f, 7.2f, 8.6f, 10.2f }, rs = { 2.9f, 1.95f, 1.5f, 1.35f, 1.25f };
			for (int k = 0; k < ys.Length; k++)
			{
				var ring = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					double a = Math.PI * 2.0 * i / sides;
					float r = rs[k] * (1f + 0.16f * (float)Math.Sin(a * 5.0 + 0.6) * (1f - k * 0.15f) + (Noise(V((float)Math.Sin(a) * 2f, ys[k], (float)Math.Cos(a) * 2f), 61) - 0.5f) * 0.25f);
					float y = ys[k] + (k == ys.Length - 1 ? (Noise(V(i * 1.7f, 0f, 0f), 62) - 0.4f) * 1.6f : 0f);
					ring[i] = V((float)Math.Sin(a) * r + k * 0.09f, y, -2.0f + (float)Math.Cos(a) * r);
				}
				rings.Add(ring);
			}
			b.Loft(rings, false, true, 60f);
			// Roots that run over the brow and down beside the way in. None hangs before the opening lower than a tall head.
			var ways = new[]
			{
				new[] { V(-1.2f, 6.1f, -0.7f), V(-1.9f, 5.6f, 0.8f), V(-2.05f, 4.0f, 1.55f), V(-1.95f, 2.0f, 1.65f), V(-2.4f, 0.4f, 1.9f), V(-3.2f, -0.35f, 2.6f) },
				new[] { V(1.1f, 6.1f, -0.7f), V(1.7f, 5.5f, 0.9f), V(2.15f, 3.8f, 1.5f), V(2.0f, 1.8f, 1.7f), V(2.3f, 0.3f, 2.0f), V(2.7f, -0.35f, 3.0f) },
				new[] { V(-1.9f, 5.9f, -1.0f), V(-3.2f, 5.2f, 0.4f), V(-3.6f, 3.2f, 1.2f), V(-4.1f, 1.2f, 1.5f), V(-4.9f, -0.3f, 1.8f) },
				new[] { V(1.9f, 5.9f, -1.0f), V(3.1f, 5.1f, 0.3f), V(3.8f, 3.0f, 1.0f), V(4.0f, 1.1f, 1.4f), V(4.6f, -0.3f, 2.2f) },
				new[] { V(-2.2f, 5.7f, -2.4f), V(-4.0f, 4.6f, -2.2f), V(-5.0f, 2.2f, -1.6f), V(-5.6f, -0.3f, -1.2f) },
				new[] { V(2.2f, 5.7f, -2.6f), V(4.0f, 4.5f, -2.8f), V(5.0f, 2.1f, -2.6f), V(5.6f, -0.3f, -2.9f) },
				new[] { V(0.1f, 6.2f, -0.5f), V(0.2f, 5.6f, 0.9f), V(-0.8f, 4.6f, 1.45f), V(-1.75f, 3.9f, 1.55f), V(-2.0f, 3.0f, 1.5f) },
				new[] { V(0.5f, 6.0f, -0.4f), V(0.9f, 5.3f, 1.0f), V(1.6f, 4.3f, 1.45f), V(2.2f, 3.3f, 1.4f) },
			};
			float[] thick = { 0.42f, 0.46f, 0.36f, 0.34f, 0.44f, 0.42f, 0.24f, 0.2f };
			for (int w = 0; w < ways.Length; w++)
			{
				if (!b.Middling && w > 5) break;
				List<Vector3> path = Smooth(ways[w], b.Level == 0 ? 5 : b.Level == 1 ? 3 : 1);
				var sizes = new float[path.Count];
				for (int i = 0; i < sizes.Length; i++) sizes[i] = 1.15f - 0.75f * i / (sizes.Length - 1f) + 0.1f * (float)Math.Sin(i * 1.9f);
				b.Tube(path, thick[w], b.Sides(9), sizes);
			}
			// Threads that hang from the brow, short.
			for (int i = 0; b.Fine && i < 11; i++)
			{
				float x = -1.5f + i * 0.3f, y = 4.35f + 0.25f * (float)Math.Cos(x), drop = b.Random.Between(0.35f, 1.0f);
				b.Tube(Smooth(new[] { V(x, y, 1.35f), V(x + b.Random.Between(-0.1f, 0.1f), y - drop * 0.5f, 1.5f), V(x + b.Random.Between(-0.15f, 0.15f), y - drop, 1.45f) }, 3), 0.025f, 4);
			}
			b.SolidBetween(-2.6f, -0.4f, 1.0f, -1.65f, 4.2f, 2.0f);
			b.SolidBetween(1.65f, -0.4f, 1.0f, 2.6f, 4.2f, 2.0f);
			b.SolidBetween(-1.4f, 6.4f, -3.4f, 1.6f, 10f, -0.6f);
		}

		/// <summary>Stems as thick as an arm that grew up on both sides, met over the way and wound about each other.</summary>
		private static void ThornArch(PieceBuilder b)
		{
			b.Use(Surface.Log);
			int stems = b.Level == 0 ? 11 : b.Level == 1 ? 7 : 4;
			for (int s = 0; s < stems; s++)
			{
				float side = s % 2 == 0 ? -1f : 1f, grow = b.Random.Between(0.28f, 0.95f), z = b.Random.Between(0.9f, 1.9f), phase = b.Random.Between(0f, 6f), r = b.Random.Between(0.07f, 0.17f);
				var path = new List<Vector3> { V(side * (Half + grow + 0.4f), -0.3f, z + 0.2f) };
				int steps = b.Level == 0 ? 16 : 9;
				float until = b.Random.Between(0.62f, 0.95f);
				for (int i = 0; i <= steps; i++)
				{
					float t = until * i / steps;
					float up = t * 1.5f;
					// Up the side first, then round the arch.
					Vector2 at, way;
					if (up < 0.5f)
					{
						at = new Vector2(-Half, Spring * up * 2f);
						way = new Vector2(-1f, 0f);
					}
					else at = OnArch(up - 0.5f, Half, Spring, Rise, false, out way);
					float wave = grow + 0.12f * (float)Math.Sin(phase + i * 0.9f);
					at += way * wave;
					path.Add(V(side < 0f ? at.x : -at.x, at.y, z + 0.18f * (float)Math.Cos(phase + i * 0.8f)));
				}
				var sizes = new float[path.Count];
				for (int i = 0; i < sizes.Length; i++) sizes[i] = 1.2f - 0.95f * i / (sizes.Length - 1f);
				b.Tube(path, r, b.Sides(7), sizes);
				if (!b.Fine) continue;
				for (int i = 2; i < path.Count - 1; i++)
				{
					Vector3 out0 = StructureMath.Unit(V(path[i].x * 0.5f, 0.2f, 0.6f + 0.6f * (float)Math.Sin(i * 2.3f + phase)));
					b.Round(path[i], path[i] + out0 * (r * sizes[i] + 0.14f), 0.028f, 0.002f, 4, false, false);
				}
			}
			b.SolidBetween(-2.6f, -0.4f, 0.8f, -1.7f, 3.4f, 1.9f);
			b.SolidBetween(1.7f, -0.4f, 0.8f, 2.6f, 3.4f, 1.9f);
		}

		/// <summary>A stretch of wall that broke down towards +x, 4 m long, its inner end at the pivot.</summary>
		private static void BrokenWing(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			float x = 0f;
			float[] wide = { 0.95f, 0.9f, 0.85f, 0.7f, 0.6f }, high = { 3.0f, 2.35f, 1.7f, 0.95f, 0.45f };
			for (int i = 0; i < 5; i++)
			{
				b.Worn(x, -0.4f, 0.05f, x + wide[i], high[i], 0.85f, 0.05f, 0.04f);
				if (b.Middling) b.Worn(x + 0.1f, high[i], 0.12f, x + wide[i] * 0.6f, high[i] + 0.3f, 0.78f, 0.06f, 0.05f);
				x += wide[i];
			}
			b.SolidBetween(0f, -0.4f, 0f, 1.85f, 2.4f, 0.9f);
			b.SolidBetween(1.85f, -0.4f, 0f, 3.4f, 1.0f, 0.9f);
		}

		/// <summary>One leaf of an iron gate that stands open, hung at the pivot and reaching 1.45 m along +z.</summary>
		private static void GateLeaf(PieceBuilder b)
		{
			b.Use(Surface.Metal);
			b.Box(-0.035f, 0.12f, 0f, 0.035f, 2.75f, 0.07f, 0.01f);
			b.Box(-0.035f, 0.12f, 1.38f, 0.035f, 2.95f, 1.45f, 0.01f);
			foreach (float y in new[] { 0.16f, 1.2f, 2.55f }) b.Box(-0.028f, y, 0.05f, 0.028f, y + 0.07f, 1.4f, 0.01f);
			for (int i = 1; b.Middling && i < 8; i++)
			{
				float z = 0.05f + i * 0.17f, y = 2.75f + 0.2f * i / 8f;
				b.Round(V(0f, 0.18f, z), V(0f, y, z), 0.018f, 0.018f, 6);
				if (b.Fine) b.Round(V(0f, y, z), V(0f, y + 0.16f, z), 0.035f, 0.002f, 6);
			}
			b.SolidBetween(-0.05f, 0f, 0f, 0.05f, 2.9f, 1.45f);
		}

		private static void Urn(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.42f, -0.4f, -0.42f, 0.42f, 0.95f, 0.42f, 0.04f);
			b.Box(-0.5f, 0.95f, -0.5f, 0.5f, 1.08f, 0.5f, 0.03f);
			b.Use(Surface.Carved);
			b.Lathe(V(0f, 1.08f, 0f), new[] { new Vector2(0.2f, 0f), new Vector2(0.11f, 0.12f), new Vector2(0.3f, 0.4f), new Vector2(0.36f, 0.62f), new Vector2(0.2f, 0.8f), new Vector2(0.27f, 0.88f), new Vector2(0.12f, 1.0f), new Vector2(0f, 1.12f) }, b.Sides(14));
			b.SolidBetween(-0.46f, -0.4f, -0.46f, 0.46f, 1.9f, 0.46f);
		}

		/// <summary>A long cloth on a bar, hung at the pivot, its back to z = 0.</summary>
		private static void Banner(PieceBuilder b)
		{
			b.Use(Surface.Metal);
			b.Round(V(-0.5f, 0f, 0.14f), V(0.5f, 0f, 0.14f), 0.025f, 0.025f, 6);
			b.Round(V(-0.4f, 0.02f, 0f), V(-0.4f, 0f, 0.15f), 0.02f, 0.02f, 5);
			b.Round(V(0.4f, 0.02f, 0f), V(0.4f, 0f, 0.15f), 0.02f, 0.02f, 5);
			b.Use(Surface.Cloth);
			b.Cloth((u, v) => V(-0.42f + 0.84f * u, -2.6f * v + (v > 0.99f ? -0.35f * (1f - Math.Abs(u * 2f - 1f)) : 0f), 0.14f + 0.05f * (float)Math.Sin(u * 9f + v * 2f) * v), b.Level == 0 ? 10 : 6, b.Level == 0 ? 8 : 3);
		}
	}
}
