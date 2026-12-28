using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Golems, rune stones, floating rocks, crags and nests, petals, roots and orbs.</summary>
	internal static partial class FantasyParts
	{
		/// <summary>The top of a crag, its radius there, and how far out its steps run.</summary>
		internal const float CragHigh = 8f, CragWide = 5.2f;

		private static void AddWonders(List<BuiltinPiece> list)
		{
			void AGolem(Facing make, string name, Surface core, Surface limbs, Swatch heart) => list.Add(FantasyPart.Golem, make, name, b =>
			{
				b.Use(core);
				int fine = b.Fine ? 7 : b.Middling ? 5 : 3;
				void Rock(float x, float y, float z, float w, float h, float d) => b.Boulder(V(x, y, z), V(w, h, d), 0.38f, fine);
				// Boulders for a body, slabs for a brow, fists that reach its knees.
				Rock(0f, 2.55f, 0f, 1.05f, 0.95f, 0.75f);
				Rock(0f, 1.65f, 0f, 0.7f, 0.5f, 0.55f);
				b.Use(limbs);
				Rock(0f, 3.55f, 0.22f, 0.42f, 0.45f, 0.42f);
				b.Worn(-0.42f, 3.68f, 0.3f, 0.42f, 3.86f, 0.72f, 0.03f, 0.04f);
				b.Worn(-0.3f, 3.12f, 0.3f, 0.3f, 3.34f, 0.68f, 0.03f, 0.04f);
				for (int k = -1; k <= 1; k += 2)
				{
					Rock(k * 1.15f, 3.05f, 0f, 0.55f, 0.5f, 0.52f);
					Rock(k * 1.42f, 2.2f, 0.1f, 0.33f, 0.55f, 0.35f);
					Rock(k * 1.45f, 1.35f, 0.28f, 0.38f, 0.55f, 0.4f);
					Rock(k * 1.45f, 0.72f, 0.38f, 0.42f, 0.36f, 0.45f);
					b.Use(core);
					Rock(k * 0.55f, 1.05f, 0f, 0.38f, 0.5f, 0.4f);
					Rock(k * 0.6f, 0.35f, 0.08f, 0.45f, 0.42f, 0.55f);
					b.Use(limbs);
				}
				b.Use(heart);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.17f, 3.55f, 0.62f), V(0.08f, 0.05f, 0.05f), 7);
				b.Ball(V(0f, 2.6f, 0.66f), V(0.22f, 0.22f, 0.12f), 9);
				if (b.Middling) for (int i = 0; i < 5; i++) b.Beam(V(0f, 2.6f, 0.8f), V(0f, 2.6f, 0.74f) + V((float)Math.Sin(i * 1.3f) * 0.6f, (float)Math.Cos(i * 1.3f) * 0.5f, 0f), 0.04f, 0.04f, front, 0f);
				b.Mark(MarkKind.Magic, V(0f, 2.6f, 1f), 1.1f, make == Facing.Stone ? new Color32(255, 130, 40, 255) : default);
				b.SolidBetween(-1f, 0f, -0.55f, 1f, 3.6f, 0.65f);
				b.SolidBetween(-1.85f, 0.35f, -0.1f, -1f, 3f, 0.7f);
				b.SolidBetween(1f, 0.35f, -0.1f, 1.85f, 3f, 0.7f);
			});
			AGolem(Facing.Any, "Stone Golem", Surface.Rock, Surface.Rock, Swatch.Ember);
			AGolem(Facing.Stone, "Basalt Golem", Surface.Rock, Surface.Obsidian, Swatch.Ember);
			AGolem(Facing.Ice, "Ice Golem", Surface.ClearIce, Surface.ClearIce, Swatch.Blue);

			foreach (Facing make in new[] { Facing.Stone, Facing.Marble, Facing.Ice })
			{
				Facing m = make;
				Surface body = m == Facing.Stone ? Surface.Rock : m == Facing.Marble ? Surface.Marble : Surface.ClearIce;
				void Monolith(PieceBuilder b)
				{
					b.Use(body);
					b.Worn(-0.62f, -0.6f, -0.42f, 0.62f, 4.6f, 0.42f, 0.09f, 0.1f);
					b.Use(Surface.Glow);
					for (int side = 0; side < 2; side++)
					{
						b.Push(Vector3.zero, new Vector3(0f, 180f * side, 0f));
						for (int i = 0; i < 5; i++) Rune(b, V(0f, 0.75f + 0.78f * i, 0.41f), 0.52f, i + side * 2);
						b.Pop();
					}
					b.Use(Surface.Moss);
					if (b.Middling && m == Facing.Stone) { b.Boulder(V(0.3f, -0.05f, 0.35f), V(0.55f, 0.3f, 0.4f), 0.3f, 4); b.Boulder(V(-0.2f, 4.55f, 0f), V(0.5f, 0.12f, 0.4f), 0.3f, 4); }
					b.SolidBetween(-0.6f, 0f, -0.42f, 0.6f, 4.6f, 0.42f);
					b.Mark(MarkKind.Magic, V(0f, 2.2f, 0.9f), 1f);
				}
				list.Add(FantasyPart.RuneMonolith, m, m == Facing.Stone ? "Rune Monolith" : m == Facing.Marble ? "White Monolith" : "Ice Monolith", Monolith).Ruin = b => { Monolith(b); Snapped.Above(b, Snapped.Dice($"Monolith {m}").Between(1.2f, 2.8f), 0.5f, 70f, 0.08f); };
				list.Add(FantasyPart.RuneLintel, m, m == Facing.Stone ? "Rune Lintel" : m == Facing.Marble ? "White Lintel" : "Ice Lintel", b =>
				{
					// Over two monoliths 4 m apart, its underside on y = 0.
					b.Use(body);
					b.Worn(-2.95f, -0.06f, -0.5f, 2.95f, 0.85f, 0.5f, 0.09f, 0.1f);
					b.Use(Surface.Glow);
					for (int side = 0; side < 2; side++)
					{
						b.Push(Vector3.zero, new Vector3(0f, 180f * side, 0f));
						for (int i = 0; i < 6; i++) Rune(b, V(-2.1f + 0.84f * i, 0.4f, 0.49f), 0.5f, i * 2 + side);
						b.Pop();
					}
				});
			}
			list.Add(FantasyPart.RuneRing, Facing.Any, "Turning Ring", b =>
			{
				// 4 m out, meant to turn: bands of brass with runes between them.
				b.Use(Surface.Gilded);
				b.RingSlab(4f, 3.86f, 0f, 360f, -0.2f, -0.14f, b.Fine ? 36 : 18, 0.01f);
				b.RingSlab(4f, 3.86f, 0f, 360f, 0.14f, 0.2f, b.Fine ? 36 : 18, 0.01f);
				b.Use(Surface.Glow);
				int runes = b.Fine ? 24 : b.Middling ? 12 : 0;
				for (int i = 0; i < runes; i++) { b.Push(Round(360f * i / runes, 3.92f), new Vector3(0f, 360f * i / runes, 0f)); Rune(b, Vector3.zero, 0.24f, i); b.Pop(); }
				b.Use(Surface.Gilded);
				for (int i = 0; i < 8; i++) b.Beam(Round(45f * i + 7f, 3.93f, -0.16f), Round(45f * i + 7f, 3.93f, 0.16f), 0.07f, 0.07f, front, 0f);
			});
			list.Add(FantasyPart.RuneRing, Facing.Stone, "Turning Stones", b =>
			{
				for (int i = 0; i < 8; i++)
				{
					b.Push(Round(45f * i, 4f), new Vector3(b.Random.Between(-8f, 8f), 45f * i, b.Random.Between(-8f, 8f)));
					b.Use(Surface.Carved);
					b.Worn(-0.34f, -0.5f, -0.12f, 0.34f, 0.5f, 0.12f, 0.03f, 0.05f);
					b.Use(Surface.Glow);
					Rune(b, V(0f, 0f, 0.115f), 0.55f, i);
					b.Pop();
				}
			});
			void Pillar(PieceBuilder b)
			{
				b.Use(Surface.Marble);
				b.Box(-0.55f, -0.4f, -0.55f, 0.55f, 0.35f, 0.55f, 0.04f);
				b.Lathe(V(0f, 0.35f, 0f), new[] { P(0.5f, 0f), P(0.5f, 0.12f), P(0.38f, 0.24f), P(0.32f, 4.2f), P(0.5f, 4.5f), P(0.55f, 4.7f) }, b.Sides(14), 0f, 360f, 30f);
				b.Box(-0.6f, 5.02f, -0.6f, 0.6f, 5.25f, 0.6f, 0.03f);
				b.Use(Surface.Gilded);
				foreach (float y in new[] { 0.62f, 2.4f, 4.4f }) b.Lathe(V(0f, y, 0f), new[] { P(0.37f, 0f), P(0.43f, 0.04f), P(0.43f, 0.14f), P(0.35f, 0.18f) }, b.Sides(14));
				for (int i = 0; i < 4; i++) Horn(b, new[] { Round(90f * i + 45f, 0.5f, 5.2f), Round(90f * i + 45f, 0.62f, 5.7f), Round(90f * i + 45f, 0.34f, 6.15f) }, 0.07f, 6);
				b.Use(Surface.Glow);
				Spike(b, V(0f, 5.75f, 0f), V(0f, 6.75f, 0f), 0.24f);
				Spike(b, V(0f, 5.8f, 0f), V(0f, 5.24f, 0f), 0.24f);
				b.SolidBetween(-0.5f, 0f, -0.5f, 0.5f, 5f, 0.5f);
				b.Mark(MarkKind.Magic, V(0f, 6f, 0f), 1.2f);
			}
			list.Add(FantasyPart.SanctumPillar, Facing.Any, "Sanctum Pillar", Pillar).Ruin = b => { Pillar(b); Snapped.Above(b, Snapped.Dice("Sanctum Pillar").Between(1f, 3.4f), 0.5f, 110f, 0.06f); };

			list.Add(FantasyPart.FloatingRock, Facing.Any, "Floating Rock", b =>
			{
				// Its flat top on y = 0, 5.4 m out; turf above, a torn root of rock below.
				int sides = b.Sides(22);
				float Edge(int i, float y) => 0.97f + 0.24f * Noise(V((float)Math.Sin(i * 6.2831853 / sides) * 2.2f, y, (float)Math.Cos(i * 6.2831853 / sides) * 2.2f), 7);
				var rings = new List<Vector3[]>();
				foreach (Vector2 at in new[] { P(0.25f, -3f), P(1.3f, -2.5f), P(2.7f, -1.9f), P(4.1f, -1.2f), P(5.3f, -0.55f), P(5.5f, -0.2f) })
				{
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++) ring[i] = Round(360f * i / sides, at.x * Edge(i, at.y), at.y);
					rings.Add(ring);
				}
				b.Use(Surface.Rock);
				b.Loft(rings, true, false, 25f);
				var turf = new List<Vector3[]>();
				foreach (Vector2 at in new[] { P(5.5f, -0.2f), P(5.45f, -0.05f), P(5.2f, 0f) })
				{
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++) ring[i] = Round(360f * i / sides, at.x * Edge(i, -0.2f), at.y);
					turf.Add(ring);
				}
				b.Use(Surface.Moss);
				b.Loft(turf, false, true, 60f);
				b.Use(Surface.Rock);
				for (int i = 0; i < 7 && b.Middling; i++) { float a = 51f * i; b.Boulder(Round(a, 2.9f, -1.9f), V(0.8f, 1.1f, 0.8f), 0.5f, 5); }
				b.Use(Surface.Log);
				if (b.Fine) for (int i = 0; i < 6; i++) { float a = 60f * i + 20f; Horn(b, new[] { Round(a, 4.6f, -0.8f), Round(a + 5f, 4.7f, -1.7f), Round(a - 3f, 4.3f, -2.6f) }, 0.07f, 5); }
				b.Use(Surface.Glow);
				Spike(b, V(0f, -2.4f, 0f), V(0f, -3.3f, 0f), 0.3f);
				b.Mark(MarkKind.Magic, V(0f, -3.2f, 0f), 1.4f);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, -0.4f, 0f), V(4.1f, 0.8f, 10f), 0f, 45f * i);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, -1.9f, 0f), V(3.75f, 2.4f, 9.05f), 0f, 45f * i);
			});
			list.Add(FantasyPart.Tether, Facing.Any, "Tether", b =>
			{
				// A chain from a ring stone at the point up to a rock 3 m higher and 2 m further in (-z).
				b.Use(Surface.Rock);
				b.Worn(-0.55f, -0.4f, -0.45f, 0.55f, 0.55f, 0.45f, 0.07f, 0.08f);
				b.SolidBetween(-0.5f, 0f, -0.4f, 0.5f, 0.55f, 0.4f);
				b.Use(Surface.Metal);
				if (b.Middling) b.Chain(V(0f, 0.55f, 0f), V(0f, 3.15f, -2.2f), 0.18f, 0.34f);
				else b.Beam(V(0f, 0.5f, 0f), V(0f, 3.1f, -2.2f), 0.08f, 0.08f, front, 0f);
			});

			list.Add(FantasyPart.Crag, Facing.Any, "Crag", b =>
			{
				int sides = b.Sides(40);
				var rings = new List<Vector3[]>();
				foreach (float y in new[] { -0.6f, 0.9f, 1.9f, 3.1f, 4.2f, 5.4f, 6.3f, 7.3f, CragHigh })
				{
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++)
					{
						float at = 360f * i / sides;
						Vector3 on = Round(at, 1f);
						bool stairs = at < 140f || at > 352f;
						// Cracked into blocks: the noise goes by steps.
						float crack = (float)Math.Round(Noise(V(on.x * 4.2f, y * 0.5f, on.z * 4.2f), 5) * 3f) / 3f;
						ring[i] = Round(at, CragWide * (stairs ? 1f - (y >= CragHigh ? 0.015f : 0.1f) * crack : 1f - 0.06f * crack + 0.14f * Noise(V(on.x * 2f, y * 0.6f, on.z * 2f), 3)) + (y < 0f ? 0.5f : 0f) - (y >= CragHigh ? 0.12f : 0f), y);
					}
					rings.Add(ring);
				}
				b.Use(Surface.Rock);
				b.Loft(rings, false, true, 25f);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, CragHigh * 0.5f - 0.25f, 0f), V(2f * CragWide * 0.41421f, CragHigh + 0.5f, 2f * CragWide * 0.985f), 0f, 45f * i);
				// Crooked teeth along the edge, clear of where the steps come up.
				for (int i = 0; i < 9 && b.Middling; i++) { float a = 165f + 21f * i, size = b.Random.Between(0.45f, 0.9f); b.Boulder(Round(a, 4.75f, CragHigh + size * 0.3f), V(size, size * b.Random.Between(0.8f, 1.7f), size * 0.8f), 0.5f, 5); b.Solid(Round(a, 4.75f, CragHigh + 0.35f), V(size * 1.6f, 0.8f, size * 1.3f), 0f, a); }
				// Under the steps the rock comes out to carry them.
				for (int i = 0; i < 6; i++)
				{
					float a = 38f + 17f * i, under = (a - 5f) / 3.2f * 0.2f - 0.5f, half = under * 0.5f;
					b.Boulder(Round(a, 5.2f, half * 0.8f), V(b.Random.Between(0.7f, 1.1f), half, b.Random.Between(1f, 1.35f)), 0.35f, b.Fine ? 7 : 4, -0.6f);
					b.Solid(Round(a, 5.55f, Math.Min(half, 1.2f) - 0.2f), V(1.9f, Math.Min(half, 1.2f) * 2f, 2.2f), 0f, a);
				}
				// Buttresses of rock on the side away from the steps.
				for (int i = 0; i < 6; i++)
				{
					float a = 175f + 26f * i, tall = b.Random.Between(3.5f, 7.6f);
					b.Boulder(Round(a, 5.4f, tall * 0.42f), V(1.7f, tall * 0.55f, 1.4f), 0.45f, b.Fine ? 8 : 5, -0.6f);
					b.Solid(Round(a, 5.75f, 1.2f), V(3.2f, 2.6f, 3.4f), 0f, a);
				}
				b.Use(Surface.Bone);
				if (b.Middling) for (int i = 0; i < 5; i++) Horn(b, new[] { Round(230f + 9f * i, 7.6f, -0.2f), Round(230f + 9f * i, 7.7f, 0.9f), Round(233f + 9f * i, 8.4f, 1.5f) }, 0.1f, 6);
			});
			list.Add(FantasyPart.DragonNest, Facing.Any, "Dragon Nest", b =>
			{
				// A ring of whole trees, scorched, eggs in the middle.
				b.Use(Surface.Log);
				int logs = b.Fine ? 26 : b.Middling ? 14 : 8;
				for (int i = 0; i < logs; i++)
				{
					float a = 360f * i / logs, y = 0.16f + 0.24f * (i % 3), span = b.Random.Between(26f, 40f), r = 2.35f + 0.22f * (i % 2) - 0.12f * (i % 3);
					b.Round(Round(a - span, r + 0.2f, y + b.Random.Between(-0.08f, 0.1f)), Round(a + span, r + 0.25f, y + b.Random.Between(0f, 0.25f)), 0.15f, 0.08f, 6);
				}
				b.Use(Surface.Thatch);
				b.Lathe(Vector3.zero, new[] { P(2.5f, 0f), P(2.1f, 0.35f), P(1.5f, 0.2f), P(0f, 0.12f) }, b.Sides(18));
				for (int i = 0; i < 3; i++)
				{
					b.Push(Round(120f * i + 15f, 0.55f, 0.14f), new Vector3(b.Random.Between(-14f, 14f), 40f * i, b.Random.Between(-14f, 14f)));
					b.Use(i == 0 ? Swatch.Red : i == 1 ? Swatch.Leather : Swatch.Purple);
					b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.24f, 0.08f), P(0.34f, 0.32f), P(0.27f, 0.68f), P(0.12f, 0.88f), P(0f, 0.93f) }, b.Sides(12));
					if (b.Fine) for (int j = 0; j < 14; j++) { float y = 0.15f + 0.045f * j; b.Ball(Round(137.5f * j, At(new[] { P(0.24f, 0.08f), P(0.34f, 0.32f), P(0.27f, 0.68f), P(0.12f, 0.88f) }, y), y), V(0.06f, 0.07f, 0.06f), 5); }
					b.Pop();
				}
				Skull(b, V(1.7f, 0.5f, 1.3f), 40f, 3f);
				b.Use(Swatch.Gold);
				if (b.Middling) for (int i = 0; i < 24; i++) b.Lathe(Round(b.Random.Between(0f, 360f), b.Random.Between(0.95f, 1.75f), 0.24f), new[] { P(0.05f, 0f), P(0.05f, 0.012f), P(0f, 0.012f) }, 6);
				for (int i = 0; i < 8; i++) b.Solid(Round(45f * i, 2.35f, 0.35f), V(2.05f, 0.7f, 0.55f), 0f, 45f * i);
			});

			list.Add(FantasyPart.PetalRoof, Facing.Any, "Petal Pavilion", b =>
			{
				// Six stems bend together and open into one flower, floor of white stone below.
				b.Use(Surface.Marble);
				b.Lathe(Vector3.zero, new[] { P(3.9f, -0.5f), P(3.9f, -0.12f), P(3.75f, 0f), P(0f, 0f) }, b.Sides(24), 0f, 360f, 20f);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, -0.25f, 0f), V(3.1f, 0.5f, 7.6f), 0f, 45f * i);
				b.Use(Surface.Bamboo);
				for (int i = 0; i < 6; i++)
				{
					float a = 60f * i + 30f;
					Horn(b, new[] { Round(a, 3.3f, -0.1f), Round(a + 3f, 3.45f, 1.5f), Round(a + 6f, 2.9f, 3f), Round(a + 12f, 1.5f, 4.1f), V(0f, 4.5f, 0f) }, 0.13f, 8);
					b.Solid(Round(a, 3.38f, 1.2f), V(0.26f, 2.4f, 0.26f), 0f, a);
					if (!b.Middling) continue;
					// Tendrils curl off the stems.
					Horn(b, new[] { Round(a, 3.4f, 1.1f), Round(a + 9f, 3.6f, 1.5f), Round(a + 13f, 3.45f, 1.9f), Round(a + 9f, 3.4f, 2f) }, 0.035f, 5);
				}
				var colours = new[] { Swatch.FlowerPink, Swatch.FlowerWhite, Swatch.Purple };
				for (int row = 0; row < 2; row++) for (int i = 0; i < 8; i++)
				{
					float a = 45f * i + 22.5f * row, far = row == 0 ? 4.7f : 3.3f, lift = row == 0 ? 0f : 0.5f, half = row == 0 ? 25f : 27f;
					b.Use(colours[row == 0 ? 0 : 1]);
					b.Cloth((u, v) =>
					{
						float wide = (float)Math.Pow(Math.Sin(Math.PI * Math.Min(0.97f, 0.12f + 0.86f * v)), 0.7) * half, r = 0.25f + (far - 0.25f) * v;
						float y = 4.55f + lift - 0.9f * v * v + 1.3f * (float)Math.Pow(v, 6) + 0.22f * (2f * u - 1f) * (2f * u - 1f) * v;
						return Round(a + (u - 0.5f) * 2f * wide, r, y);
					}, b.Fine ? 6 : 3, b.Fine ? 9 : 4);
				}
				b.Use(Swatch.FlowerYellow);
				b.Ball(V(0f, 5.15f, 0f), V(0.55f, 0.35f, 0.55f), b.Sides(12));
				for (int i = 0; i < 9 && b.Middling; i++) { b.Tube(new[] { Round(40f * i, 0.2f, 5.2f), Round(40f * i, 0.5f, 5.9f), Round(40f * i, 0.85f, 6.3f) }, 0.025f, 4); b.Ball(Round(40f * i, 0.87f, 6.32f), V(0.08f, 0.08f, 0.08f), 6); }
				b.Use(Surface.Glow);
				for (int i = 0; i < 6; i++) { float a = 60f * i + 30f; b.Ball(Round(a + 8f, 2.5f, 3.15f), V(0.09f, 0.12f, 0.09f), 7); }
				b.Mark(MarkKind.Magic, V(0f, 3.6f, 0f), 1.4f, new Color32(255, 200, 240, 255));
			}).Ruin = b =>
			{
				b.Use(Surface.Marble);
				b.Lathe(Vector3.zero, new[] { P(3.9f, -0.5f), P(3.9f, -0.12f), P(3.75f, 0f), P(0f, 0f) }, b.Sides(24), 0f, 360f, 20f);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, -0.25f, 0f), V(3.1f, 0.5f, 7.6f), 0f, 45f * i);
				b.Use(Surface.Bamboo);
				for (int i = 0; i < 6; i++)
				{
					float a = 60f * i + 30f, tall = b.Random.Between(0.7f, 2.6f);
					Horn(b, new[] { Round(a, 3.3f, -0.1f), Round(a + 2f, 3.42f, tall * 0.5f), Round(a + 4f, 3.3f, tall) }, 0.13f, 8);
					b.Solid(Round(a, 3.38f, tall * 0.5f), V(0.26f, tall, 0.26f), 0f, a);
				}
			};

			list.Add(FantasyPart.RootDeck, Facing.Any, "Root Walk", b =>
			{
				// Twelve metres along z, a gentle hump: roots wound together, grown over, with railings that still live.
				float Hump(float z) => 1.4f * (1f - z * z / 36f);
				b.Use(Surface.Log);
				for (int i = 0; i < 7; i++)
				{
					float x = -0.9f + 0.3f * i;
					var way = new List<Vector3>();
					for (int j = 0; j <= 8; j++) { float z = -6.4f + 1.6f * j; way.Add(V(x + 0.14f * (float)Math.Sin(j * 1.7f + i * 2f), Hump(Math.Max(-6f, Math.Min(6f, z))) - 0.2f + 0.03f * (float)Math.Sin(j * 2f + i) - (Math.Abs(z) > 6f ? 0.3f : 0f), z)); }
					b.Tube(way, 0.21f, b.Sides(7));
				}
				for (int j = 0; j < 27 && b.Middling; j++)
				{
					float z = -5.85f + 0.45f * j;
					b.Beam(V(-1.1f, Hump(z) - 0.06f + b.Random.Between(-0.015f, 0.01f), z + b.Random.Between(-0.1f, 0.1f)), V(1.1f, Hump(z) - 0.06f, z + b.Random.Between(-0.1f, 0.1f)), 0.34f, 0.1f, up, 0.03f);
				}
				for (int side = 0; side < 2; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, 180f * side, 0f));
					for (int j = 0; j < 4; j++) b.Ramp(1.1f, 6f - 1.5f * j, Hump(6f - 1.5f * j), 4.5f - 1.5f * j, Hump(4.5f - 1.5f * j), 0.3f);
					b.Pop();
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Log);
					var rail = new List<Vector3>();
					for (int j = 0; j <= 8; j++) { float z = -6f + 1.5f * j; rail.Add(V(k * (1.22f + 0.06f * (float)Math.Sin(j * 2.3f)), Hump(z) + (j == 0 || j == 8 ? -0.1f : 1f + 0.06f * (float)Math.Sin(j * 1.9f)), z)); }
					b.Tube(b.Fine ? Smooth(rail, 2) : rail, 0.075f, 6);
					for (int j = 1; j < 8; j++)
					{
						float z = -6f + 1.5f * j;
						Horn(b, new[] { V(k * 1.1f, Hump(z) - 0.25f, z), V(k * 1.3f, Hump(z) + 0.45f, z + 0.15f), V(k * 1.2f, Hump(z) + 1.12f, z - 0.05f) }, 0.07f, 5);
						b.Solid(V(k * 1.2f, Hump(z) + 0.5f, z), V(0.16f, 1.1f, 1.52f));
					}
					// Roots that dive into the banks and hang over the stream.
					for (int j = -1; j <= 1; j += 2) Horn(b, new[] { V(k * 0.9f, Hump(4f) - 0.3f, j * 4f), V(k * 1.3f, 0.2f, j * 5.6f), V(k * 1.7f, -0.8f, j * 7f) }, 0.26f, 7);
					if (b.Fine) for (int j = 0; j < 6; j++) Horn(b, new[] { V(k * 0.8f, Hump(0f) - 0.3f, -2.5f + j), V(k * 0.85f, 0.5f, -2.4f + j), V(k * 0.7f, 0.2f - 0.1f * (j % 3), -2.5f + j) }, 0.045f, 5);
				}
				b.Use(Surface.Moss);
				for (int i = 0; i < 8 && b.Middling; i++) { float z = -5f + 1.4f * i, k = i % 2 == 0 ? 1f : -1f; b.Boulder(V(k * 1.05f, Hump(z) - 0.05f, z), V(0.22f, 0.1f, 0.4f), 0.3f, 4); }
			});
			list.Add(FantasyPart.RootTree, Facing.Any, "Bridge Tree", b =>
			{
				// The two trunks of one tree part round the path, its crown over it.
				b.Use(Surface.Log);
				for (int k = -1; k <= 1; k += 2)
				{
					Horn(b, new[] { V(k * 2.1f, -0.6f, 0f), V(k * 1.85f, 1.4f, 0f), V(k * 1.5f, 3f, 0f), V(k * 0.35f, 4.4f, 0f), V(k * -0.9f, 6.2f, 0.4f * k) }, 0.62f, 10);
					Horn(b, new[] { V(k * 1.5f, 2.9f, 0f), V(k * 2.8f, 4.3f, 0.3f), V(k * 3.9f, 5.2f, 0.2f) }, 0.32f, 7);
					for (int i = 0; i < 4; i++) { float a = 90f * k + (i - 1.5f) * 42f; Horn(b, new[] { V(k * 1.9f, 0.8f, 0f), V(k * 2.1f, 0.3f, 0f) + Round(a, 0.8f), V(k * 2.1f, -0.5f, 0f) + Round(a, 2f) }, 0.28f, 6); }
					b.SolidBetween(k > 0 ? 1.35f : -2.7f, 0f, -0.6f, k > 0 ? 2.7f : -1.35f, 2.6f, 0.6f);
				}
				b.Use(Surface.Leaves);
				int fine = b.Fine ? 7 : b.Middling ? 5 : 3;
				foreach (Vector3 at in new[] { V(0f, 6.7f, 0f), V(3.4f, 5.8f, 0.4f), V(-3.4f, 5.7f, -0.3f), V(0.9f, 5.9f, 2.1f), V(-0.8f, 6f, -2.1f), V(0.3f, 8f, 0.2f) }) b.Boulder(at, V(b.Random.Between(1.9f, 2.6f), b.Random.Between(1.1f, 1.6f), b.Random.Between(1.8f, 2.4f)), 0.42f, fine);
				if (!b.Fine) return;
				for (int i = 0; i < 9; i++) { float x = -3.6f + 0.9f * i; b.Tube(new[] { V(x, 5.2f, 0.7f), V(x + 0.05f, 4.4f, 0.75f), V(x, 3.9f - 0.3f * (i % 3), 0.7f) }, 0.03f, 4); }
			});

			list.Add(FantasyPart.SanctumFloor, Facing.Any, "Sanctum Floor", b =>
			{
				int sides = b.Sides(40);
				b.Use(Surface.Flagstone);
				b.Lathe(Vector3.zero, new[] { P(6.9f, -0.5f), P(6.9f, 0.17f), P(6.87f, 0.2f), P(6.4f, 0.2f), P(6.4f, 0.37f), P(6.36f, 0.4f), P(0f, 0.4f) }, sides, 0f, 360f, 25f);
				b.Use(Surface.Marble);
				b.RingSlab(5.6f, 4.9f, 0f, 360f, 0.39f, 0.412f, sides, 0f);
				b.RingSlab(1.9f, 1.75f, 0f, 360f, 0.39f, 0.412f, sides / 2, 0f);
				b.Use(Surface.Glow);
				for (int i = 0; i < 16 && b.Middling; i++)
				{
					// Runes lying in the ring, read from the middle.
					b.Push(Round(22.5f * i, 5.25f, 0.405f), new Vector3(0f, 22.5f * i, 0f));
					b.Push(Vector3.zero, new Vector3(-90f, 0f, 0f));
					Rune(b, Vector3.zero, 0.42f, i);
					b.Pop();
					b.Pop();
				}
				for (int i = 0; i < 8; i++) b.Beam(Round(45f * i, 1.95f, 0.402f), Round(45f * i, 4.85f, 0.402f), 0.05f, 0.02f, up, 0f);
				for (int i = 0; i < 4; i++)
				{
					b.Solid(V(0f, -0.15f, 0f), V(5.7f, 0.7f, 13.7f), 0f, 45f * i);
					b.Solid(V(0f, 0f, 0f), V(5.3f, 0.8f, 12.7f), 0f, 45f * i);
				}
			});
			list.Add(FantasyPart.GreatCrystal, Facing.Any, "Great Crystal", b =>
			{
				// Taller than a player, held up by four claws over its pedestal.
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(1.1f, -0.2f), P(1.1f, 0.2f), P(0.8f, 0.32f), P(0.7f, 0.75f), P(0.9f, 0.9f), P(0f, 0.9f) }, 8, 22.5f, 382.5f, 20f);
				b.Use(Surface.Gilded);
				for (int i = 0; i < 4; i++) Horn(b, new[] { Round(90f * i, 0.55f, 0.85f), Round(90f * i, 0.95f, 1.3f), Round(90f * i, 1f, 2f), Round(90f * i, 0.72f, 2.6f) }, 0.09f, 7);
				b.Use(Surface.Crystal);
				b.Lathe(Vector3.zero, new[] { P(0f, 0.95f), P(0.72f, 2.2f), P(0.66f, 3.3f), P(0f, 4.6f) }, 6, 0f, 360f, 15f);
				b.Use(Surface.Glow);
				for (int i = 0; i < 3; i++) Spike(b, Round(120f * i, 0.45f, 0.85f), Round(120f * i, 0.8f, 1.7f), 0.13f);
				b.SolidBetween(-0.8f, 0f, -0.8f, 0.8f, 3f, 0.8f);
				b.Mark(MarkKind.Magic, V(0f, 2.6f, 0f), 2.2f);
			});
			list.Add(FantasyPart.Coffin, Facing.Any, "Lord's Coffin", b =>
			{
				Vector2[] Outline(float by) => new[] { P(-0.3f - by, -1.05f - by), P(0.3f + by, -1.05f - by), P(0.46f + by, 0.55f), P(0.3f + by, 1.1f + by), P(-0.3f - by, 1.1f + by), P(-0.46f - by, 0.55f) };
				void Plate(Vector2[] shape, float y0, float y1, float bevel)
				{
					// Drawn standing and laid on its back.
					b.Push(Vector3.zero, new Vector3(-90f, 0f, 0f));
					b.Extrude(shape, y0, y1, bevel);
					b.Pop();
				}
				b.Use(Surface.Obsidian);
				b.Box(-0.7f, -0.05f, -1.3f, 0.7f, 0.18f, 1.3f, 0.03f);
				Plate(Outline(0f), 0.15f, 0.68f, 0.02f);
				Plate(Outline(0.07f), 0.68f, 0.8f, 0.03f);
				b.Use(Surface.Gilded);
				b.Box(-0.04f, 0.8f, -0.75f, 0.04f, 0.825f, 0.7f, 0.008f);
				b.Box(-0.24f, 0.8f, -0.44f, 0.24f, 0.825f, -0.36f, 0.008f);
				for (int k = -1; k <= 1; k += 2) for (int i = -1; i <= 1; i++) b.Ball(V(k * (0.41f - 0.05f * Math.Abs(i)), 0.42f, 0.5f * i), V(0.05f, 0.05f, 0.05f), 7);
				b.SolidBetween(-0.55f, 0f, -1.2f, 0.55f, 0.8f, 1.2f);
			});

			void AHallLight(Facing make, string name, Surface body, bool crystal) => list.Add(FantasyPart.HallLight, make, name, b =>
			{
				b.Use(body);
				if (b.Middling) b.Chain(V(0f, 0.03f, 0f), V(0f, -2.3f, 0f), 0f, 0.2f); else b.Beam(V(0f, 0f, 0f), V(0f, -2.3f, 0f), 0.04f, 0.04f, front, 0f);
				b.Lathe(V(0f, -3.15f, 0f), new[] { P(0f, -0.16f), P(0.12f, 0f), P(0.05f, 0.18f), P(0.05f, 0.7f), P(0.1f, 0.8f), P(0f, 0.88f) }, 8);
				b.RingSlab(0.95f, 0.88f, 0f, 360f, -3.12f, -3.02f, b.Fine ? 24 : 12, 0.01f);
				for (int i = 0; i < 4; i++) { b.Beam(Round(90f * i, 0.05f, -3.05f), Round(90f * i, 0.9f, -3.07f), 0.05f, 0.05f, up, 0f); b.Beam(Round(90f * i + 45f, 0.06f, -2.4f), Round(90f * i + 45f, 0.91f, -3.04f), 0.02f, 0.02f, up, 0f); }
				for (int i = 0; i < 8; i++)
				{
					Vector3 at = Round(45f * i, 0.915f, -3.02f);
					if (crystal) { b.Use(Surface.Glow); b.Lathe(at + V(0f, -0.42f, 0f), new[] { P(0f, 0f), P(0.07f, 0.14f), P(0f, 0.36f) }, 6, 0f, 360f, 15f); continue; }
					b.Use(body);
					b.Lathe(at, new[] { P(0.03f, 0f), P(0.075f, 0.03f), P(0.075f, 0.045f), P(0f, 0.045f) }, 8);
					b.Use(Swatch.Wax);
					b.Round(at + V(0f, 0.04f, 0f), at + V(0f, 0.2f + 0.03f * (i % 3), 0f), 0.028f, 0.026f, 6);
					b.Use(Swatch.Flame);
					b.Lathe(at + V(0f, 0.2f + 0.03f * (i % 3), 0f), new[] { P(0f, 0f), P(0.018f, 0.03f), P(0f, 0.1f) }, 5);
				}
				b.Mark(crystal ? MarkKind.Magic : MarkKind.Candle, V(0f, -2.9f, 0f), 2f);
			});
			AHallLight(Facing.Metal, "Hall Chandelier", Surface.Metal, false);
			AHallLight(Facing.Marble, "Crystal Chandelier", Surface.Gilded, true);

			void Focus(Facing make, string name, bool rings) => list.Add(FantasyPart.ArcaneFocus, make, name, b =>
			{
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0.62f, -0.2f), P(0.62f, 0.16f), P(0.45f, 0.26f), P(0.34f, 0.9f), P(0.5f, 1.05f), P(0.5f, 1.15f), P(0f, 1.15f) }, 8, 22.5f, 382.5f, 20f);
				b.SolidBetween(-0.45f, 0f, -0.45f, 0.45f, 1.15f, 0.45f);
				b.Use(Surface.Glow);
				if (b.Middling) for (int i = 0; i < 4; i++) { b.Push(Vector3.zero, new Vector3(0f, 90f * i, 0f)); Rune(b, V(0f, 0.6f, 0.375f), 0.3f, i); b.Pop(); }
				b.Use(Surface.Metal);
				if (!rings)
				{
					for (int i = 0; i < 4; i++) Horn(b, new[] { Round(90f * i, 0.2f, 1.1f), Round(90f * i, 0.5f, 1.35f), Round(90f * i, 0.52f, 1.75f), Round(90f * i, 0.28f, 2.02f) }, 0.05f, 6);
					b.Use(Surface.Glow);
					b.Ball(V(0f, 1.62f, 0f), V(0.4f, 0.4f, 0.4f), b.Sides(18));
				}
				else
				{
					b.Round(V(0f, 1.1f, 0f), V(0f, 1.5f, 0f), 0.05f, 0.04f, 7);
					b.Use(Surface.Glow);
					b.Ball(V(0f, 1.72f, 0f), V(0.24f, 0.24f, 0.24f), b.Sides(14));
					b.Use(Surface.Metal);
					for (int r = 0; r < 2; r++)
					{
						var ring = new List<Vector3>();
						float size = 0.52f + 0.2f * r, tilt = r == 0 ? 0.4f : -0.55f;
						for (int i = 0; i <= 24; i++) { StructureMath.SinCos(15f * i, out float s, out float c); ring.Add(V(s * size, 1.72f + c * size * (float)Math.Sin(tilt), c * size * (float)Math.Cos(tilt))); }
						b.Tube(ring, 0.022f, 5);
						b.Ball(ring[r == 0 ? 5 : 15], V(0.09f, 0.09f, 0.09f), 8);
					}
					b.Beam(V(0f, 1.48f, 0f), V(0f, 1.95f, -0.48f), 0.03f, 0.03f, up, 0f);
					b.Beam(V(0f, 1.48f, 0f), V(0f, 1.35f, 0.61f), 0.03f, 0.03f, up, 0f);
				}
				b.Mark(MarkKind.Magic, V(0f, 1.7f, 0f), 1.3f);
			});
			Focus(Facing.Any, "Arcane Orb", false);
			Focus(Facing.Metal, "Arcane Orrery", true);
		}
	}
}
