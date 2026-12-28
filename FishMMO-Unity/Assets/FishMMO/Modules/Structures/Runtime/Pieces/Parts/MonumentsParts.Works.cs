using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What is built rather than carved: fountains, poles, totems, arches, the sides of pyramids.</summary>
	internal static partial class MonumentsParts
	{
		private static void Works(List<BuiltinPiece> list)
		{
			list.Add(MonumentsPart.Sundial, Facing.Any, "Sundial", Sundial);
			list.Add(MonumentsPart.MaypolePole, Facing.Any, "Maypole", Maypole);
			list.Add(MonumentsPart.MaypoleRibbon, Facing.Any, "Maypole Ribbon", MaypoleRibbon);
			list.Add(MonumentsPart.TurfRing, Facing.Any, "Turf Mound", b =>
			{
				// A low round of turf held by a kerb of small stones.
				b.Use(Surface.Moss);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.42f, 0.02f), new Vector2(1.38f, 0.16f), new Vector2(1.1f, 0.25f), new Vector2(0.6f, 0.34f), new Vector2(0f, 0.38f) }, 24, 0f, 360f, 60f);
				b.Use(Surface.Stone);
				StructureRandom random = b.Random;
				int stones = b.Fine ? 26 : b.Middling ? 18 : 8;
				for (int i = 0; i < stones; i++)
				{
					float a = 360f * (i + random.Between(-0.12f, 0.12f)) / stones, wide = 1.45f * 3.1416f / stones * 0.94f;
					b.Push(StructureMath.Turn(V(0f, 0f, 1.45f), a), V(random.Between(-6f, 6f), a, random.Between(-5f, 5f)));
					b.Worn(-wide, -0.06f, -0.09f, wide, random.Between(0.13f, 0.20f), 0.09f, 0.015f, 0.03f, 0, Faces.Bottom);
					b.Pop();
				}
				b.SolidBetween(-1.0f, 0f, -1.0f, 1.0f, 0.2f, 1.0f);
			});
			list.Add(MonumentsPart.BannerPole, Facing.Any, "Banner Pole", b =>
			{
				b.Use(Surface.Timber);
				b.Round(V(0f, 0f, 0f), V(0f, 6.4f, 0f), 0.075f, 0.050f, 10);
				b.Beam(V(-0.62f, 5.9f, 0.075f), V(0.62f, 5.9f, 0.075f), 0.055f, 0.055f, V(0f, 1f, 0f), 0.012f);
				b.Use(Surface.Gilded);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.65f, 5.9f, 0.075f), V(0.055f, 0.055f, 0.055f), 8);
				b.Push(V(0f, 6.62f, 0f));
				b.Extrude(Star(8, 0.26f, 0.13f), -0.018f, 0.018f, 0.006f, 1);
				b.Ball(Vector3.zero, V(0.085f, 0.085f, 0.045f), 10);
				b.Pop();
				b.Lathe(V(0f, 6.32f, 0f), new[] { new Vector2(0.052f, 0f), new Vector2(0.085f, 0.03f), new Vector2(0.050f, 0.07f), new Vector2(0.022f, 0.10f), new Vector2(0f, 0.16f) }, 10);
				b.Use(Surface.Rope);
				for (int k = 0; k < 3 && b.Fine; k++) b.Lathe(V(0f, 5.86f + k * 0.03f, 0f), new[] { new Vector2(0.05f, 0f), new Vector2(0.072f, 0.015f), new Vector2(0.05f, 0.03f) }, 8);
				Socket(b, 0.075f);
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 2.2f, 0.22f);
			});
			list.Add(MonumentsPart.LongBanner, Facing.Any, "Long Banner Swallow Tail", b => LongBanner(b, true));
			list.Add(MonumentsPart.LongBanner, Facing.Any, "Long Banner Straight", b => LongBanner(b, false));
			list.Add(MonumentsPart.CrescentPole, Facing.Any, "Crescent Standard", Crescent);
			list.Add(MonumentsPart.KolaSpike, Facing.Any, "Kola Spike Straight", b => Kola(b, false));
			list.Add(MonumentsPart.KolaSpike, Facing.Any, "Kola Spike Twisted", b => Kola(b, true));

			list.Add(MonumentsPart.TotemFace, Facing.Any, "Totem Bear", b => Totem(b, 0));
			list.Add(MonumentsPart.TotemFace, Facing.Any, "Totem Raven", b => Totem(b, 1));
			list.Add(MonumentsPart.TotemFace, Facing.Any, "Totem Old One", b => Totem(b, 2));
			list.Add(MonumentsPart.TotemFace, Facing.Any, "Totem Frog", b => Totem(b, 3));
			list.Add(MonumentsPart.TotemTop, Facing.Any, "Totem Thunder Bird", TotemBird);

			list.Add(MonumentsPart.FountainBasin, Facing.Any, "Fountain Basin Round", b => Basin(b, 0));
			list.Add(MonumentsPart.FountainBasin, Facing.Any, "Fountain Basin Eight Sided", b => Basin(b, 8));
			list.Add(MonumentsPart.FountainBowl, Facing.Any, "Fountain Bowl", b => Bowl(b, true)).Ruin = b => Bowl(b, false);
			list.Add(MonumentsPart.FountainJet, Facing.Any, "Fountain Jet", Jet);
			list.Add(MonumentsPart.FountainWall, Facing.Any, "Wall Fountain", WallFountain);

			list.Add(MonumentsPart.PyramidSide, Facing.Any, "Pyramid Side Courses", b => PyramidSide(b, false)).Ruin = b => PyramidSide(b, true);
			list.Add(MonumentsPart.PyramidCasing, Facing.Any, "Pyramid Side Smooth", PyramidCasing);
			BuiltinPiece tier = list.Add(MonumentsPart.TierWall, Facing.Any, "Tier Wall Keys", b => Tier(b, 0));
			tier.Joins = true;
			tier.Breaks = true;
			tier = list.Add(MonumentsPart.TierWall, Facing.Any, "Tier Wall Discs", b => Tier(b, 1), 0.7f);
			tier.Joins = true;
			tier.Breaks = true;
			list.Add(MonumentsPart.TierCorner, Facing.Any, "Tier Corner", TierCorner);
			list.Add(MonumentsPart.ArchBay, Facing.Any, "Triumphal Arch Great Bay", b => ArchBay(b, 1.9f, 3.9f, 1.9f, 6.4f, 7.0f)).Ruin = b => { ArchBay(b, 1.9f, 3.9f, 1.9f, 6.4f, 7.0f); Snapped.Above(b, 5.4f, 0.5f, 90f, 0.5f); };
			list.Add(MonumentsPart.ArchSide, Facing.Any, "Triumphal Arch Side Bay", b => ArchBay(b, 0.9f, 2.6f, 0.9f, 3.6f, 7.0f)).Ruin = b => { ArchBay(b, 0.9f, 2.6f, 0.9f, 3.6f, 7.0f); Snapped.Above(b, 4.6f, 0.6f, 270f, 0.4f); };
			list.Add(MonumentsPart.ArchPier, Facing.Any, "Triumphal Arch Pier", ArchPier).Ruin = b => { ArchPier(b); Snapped.Above(b, 4.2f, 0.7f, 120f, 0.4f); };
			list.Add(MonumentsPart.ArchAttic, Facing.Any, "Triumphal Arch Attic", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-3.2f, 0f, -1.35f, 3.2f, 1.5f, 1.35f, 0.02f, 0, Faces.Bottom, true);
				b.Box(-3.3f, 1.5f, -1.5f, 3.3f, 1.78f, 1.5f, 0.06f, 0, Faces.None, true);
				for (int side = 0; side < 2 && b.Middling; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 180f, 0f));
					b.Box(-2.7f, 0.18f, 1.34f, 2.7f, 0.26f, 1.40f, 0.012f, 0, Faces.Back);
					b.Box(-2.7f, 1.24f, 1.34f, 2.7f, 1.32f, 1.40f, 0.012f, 0, Faces.Back);
					if (b.Fine) Letters(b, 2.4f, 0.34f, 1.18f, 1.35f, 0.19f);
					b.Pop();
				}
				b.SolidBetween(-3.2f, 0f, -1.4f, 3.2f, 1.78f, 1.4f);
			});
			list.Add(MonumentsPart.BeaconBasket, Facing.Any, "Beacon Basket", BeaconBasket);
			list.Add(MonumentsPart.Emblem, Facing.Any, "Victory Eagle", Eagle);
			list.Add(MonumentsPart.StepSquare, Facing.Any, "Step Square", b =>
			{
				// 2 m square and 0.2 high, scaled to what stands on it.
				b.Use(Surface.StoneTrim);
				float cut = b.Random.Between(-0.12f, 0.12f), gap = b.Fine ? 0.004f : 0f;
				b.Box(-1f, 0f, cut, cut - gap, 0.2f, 1f, 0.018f, 0, Faces.Bottom, true);
				b.Box(cut, 0f, -cut, 1f, 0.2f, 1f, 0.018f, 2, Faces.Bottom, true);
				b.Box(-1f, 0f, -1f, -cut - gap, 0.2f, cut - gap, 0.018f, 2, Faces.Bottom, true);
				b.Box(-cut, 0f, -1f, 1f, 0.2f, -cut - gap, 0.018f, 0, Faces.Bottom, true);
				b.SolidBetween(-1f, 0f, -1f, 1f, 0.2f, 1f);
			});
			list.Add(MonumentsPart.StepRound, Facing.Any, "Step Round", b =>
			{
				b.Use(Surface.StoneTrim);
				int stones = b.Fine ? 12 : 1;
				for (int i = 0; i < stones; i++) b.RingSlab(1f, 0.55f, 360f * i / stones + (b.Fine ? 0.3f : 0f), 360f * (i + 1) / stones, 0f, 0.2f, b.Fine ? 3 : b.Middling ? 24 : 12, 0.012f);
				b.RingSlab(0.55f, 0f, 0f, 360f, 0f, 0.2f, b.Fine ? 24 : b.Middling ? 16 : 8, 0f);
				for (int i = 0; i < 4; i++) b.Solid(V(0f, 0.1f, 0f), V(1.96f, 0.2f, 0.80f), 0f, i * 45f);
			});
		}

		private static void Socket(PieceBuilder b, float pole)
		{
			b.Use(Surface.Stone);
			b.Worn(-0.24f, -0.05f, -0.24f, 0.24f, 0.26f, 0.24f, 0.02f, 0.04f, 0, Faces.Bottom);
			b.Use(Surface.Metal);
			b.Lathe(V(0f, 0.24f, 0f), new[] { new Vector2(pole + 0.035f, 0f), new Vector2(pole + 0.035f, 0.05f), new Vector2(pole + 0.012f, 0.06f), new Vector2(pole + 0.012f, 0.16f), new Vector2(pole - 0.01f, 0.17f) }, 10);
		}

		private static void Sundial(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Worn(-0.34f, 0f, -0.34f, 0.34f, 0.14f, 0.34f, 0.015f, 0.025f, 0, Faces.Bottom);
			b.Lathe(V(0f, 0.14f, 0f), new[] { new Vector2(0.25f, 0f), new Vector2(0.25f, 0.05f), new Vector2(0.17f, 0.09f), new Vector2(0.14f, 0.13f), new Vector2(0.19f, 0.24f), new Vector2(0.205f, 0.34f), new Vector2(0.17f, 0.46f), new Vector2(0.115f, 0.60f), new Vector2(0.105f, 0.68f), new Vector2(0.15f, 0.73f), new Vector2(0.22f, 0.77f), new Vector2(0.36f, 0.79f), new Vector2(0.37f, 0.86f), new Vector2(0f, 0.86f) }, 20, 0f, 360f, 40f);
			b.Use(Swatch.Brass);
			b.Lathe(V(0f, 1.0f, 0f), new[] { new Vector2(0.31f, 0f), new Vector2(0.31f, 0.012f), new Vector2(0f, 0.012f) }, 24);
			if (b.Middling)
			{
				// The hours, and the gnomon that throws the shadow.
				for (int i = 0; i < 13 && b.Fine; i++)
				{
					float a = -90f + 15f * i;
					b.Push(V(0f, 1.013f, 0f), V(0f, a, 0f));
					b.Box(-0.005f, 0f, 0.21f, 0.005f, 0.006f, i % 3 == 0 ? 0.295f : 0.265f);
					b.Pop();
				}
				b.Push(V(0f, 1.012f, 0f), V(0f, 90f, 0f));
				b.Extrude(new[] { new Vector2(0.20f, 0f), new Vector2(-0.19f, 0.27f), new Vector2(-0.12f, 0.10f), new Vector2(-0.16f, 0f) }, -0.006f, 0.006f, 0f, 1);
				b.Pop();
			}
			b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 1.02f, 0.3f);
		}

		private static void Maypole(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(Vector3.zero, V(0f, 9f, 0f), 0.13f, 0.075f, 12);
			// Two ribbons wound round the pole, and wreaths of leaves that hang at the top.
			for (int k = 0; k < 2 && b.Middling; k++)
			{
				b.Use(k == 0 ? Swatch.Red : Swatch.Cream);
				int steps = b.Fine ? 88 : 40;
				var low = new List<Vector3>();
				var high = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps, y = 0.5f + 8.0f * t, r = 0.13f - 0.055f * y / 9f + 0.006f;
					StructureMath.SinCos(k * 180f + 2160f * t, out float s, out float c);
					low.Add(V(s * r, y, c * r));
					high.Add(V(s * r, y + 0.16f, c * r));
				}
				b.Plank(low, high, 0.004f, false);
			}
			Wreath(b, 7.5f, 0.75f, 0.075f);
			Wreath(b, 8.25f, 0.45f, 0.062f);
			b.Use(Surface.Rope);
			for (int i = 0; i < 4; i++)
			{
				StructureMath.SinCos(i * 90f, out float s, out float c);
				b.Round(V(s * 0.08f, 8.85f, c * 0.08f), V(s * 0.45f, 8.27f, c * 0.45f), 0.010f, 0.010f, 4, false, false);
				b.Round(V(s * 0.45f, 8.23f, c * 0.45f), V(s * 0.74f, 7.54f, c * 0.74f), 0.010f, 0.010f, 4, false, false);
			}
			b.Use(Surface.Gilded);
			b.Lathe(V(0f, 9f, 0f), new[] { new Vector2(0.08f, 0f), new Vector2(0.12f, 0.03f), new Vector2(0.06f, 0.08f), new Vector2(0.10f, 0.15f), new Vector2(0.13f, 0.24f), new Vector2(0.09f, 0.33f), new Vector2(0f, 0.38f) }, 12);
			b.SolidBetween(-0.15f, 0f, -0.15f, 0.15f, 3f, 0.15f);
		}

		private static void Wreath(PieceBuilder b, float y, float radius, float thick)
		{
			b.Use(Surface.Leaves);
			var ring = new List<Vector3>();
			int steps = b.Fine ? 20 : 10;
			var sizes = new List<float>();
			for (int i = 0; i <= steps; i++)
			{
				StructureMath.SinCos(360f * i / steps, out float s, out float c);
				ring.Add(V(s * radius, y, c * radius));
				sizes.Add(i % 2 == 0 || i == steps ? 1f : 1.3f);
			}
			sizes[0] = sizes[steps] = 1f;
			b.Tube(ring, thick, 6, sizes, false);
			if (!b.Fine) return;
			for (int i = 0; i < 12; i++)
			{
				b.Use(i % 3 == 0 ? Swatch.FlowerPink : i % 3 == 1 ? Swatch.FlowerWhite : Swatch.FlowerYellow);
				StructureMath.SinCos(i * 30f + 9f, out float s, out float c);
				b.Ball(V(s * (radius + thick), y + 0.02f * (i % 2), c * (radius + thick)), V(0.045f, 0.045f, 0.045f), 6);
			}
		}

		private static void MaypoleRibbon(PieceBuilder b)
		{
			// From the wreath (its hook is the pivot, 7.5 m up) out to a peg in the grass, 3.1 m further out.
			b.Use(b.Random.Pick(Swatch.Red, Swatch.Blue, Swatch.Cream, Swatch.FlowerYellow, Swatch.Green, Swatch.FlowerPink));
			b.Cloth((u, v) =>
			{
				float z = 3.1f * v, y = -7.35f * v - 0.85f * 4f * v * (1f - v) * 0.5f;
				return V((u - 0.5f) * 0.11f + 0.05f * (float)Math.Sin(v * 9f), y, z + (u - 0.5f) * 0.05f * (float)Math.Sin(v * 14f));
			}, 2, 14);
			b.Use(Surface.Timber);
			b.Round(V(0f, -7.62f, 3.12f), V(0f, -7.20f, 3.10f), 0.018f, 0.024f, 6);
		}

		private static void LongBanner(PieceBuilder b, bool swallow)
		{
			// Hangs from its crossbar: the pivot is the middle of the bar.
			const float wide = 0.52f, tall = 3.4f;
			Vector3 At(float u, float v, float lift)
			{
				float cut = swallow ? 0.45f * (1f - Math.Abs(u * 2f - 1f)) : 0f;
				float y = -0.02f - (tall - cut * v) * v;
				return V((u - 0.5f) * 2f * wide, y, 0.03f + 0.10f * v * (float)Math.Sin(u * 5.2f + v * 3.1f) + lift);
			}
			b.Use(Surface.Cloth);
			b.Cloth((u, v) => At(u, v, 0f), 8, 10);
			b.Use(Surface.ClothTrim);
			b.Cloth((u, v) => At(0.06f + u * 0.10f, 0.02f + v * 0.95f, 0.006f), 1, 10);
			b.Cloth((u, v) => At(0.84f + u * 0.10f, 0.02f + v * 0.95f, 0.006f), 1, 10);
			b.Use(Surface.Gilded);
			if (b.Middling)
			{
				for (int i = 0; i < 8; i++)
				{
					// A sun sewn on: its rays follow the cloth.
					StructureMath.SinCos(i * 45f, out float s, out float c);
					Vector3 At2(float r, float turn)
					{
						StructureMath.SinCos(i * 45f + turn, out float s1, out float c1);
						return At(0.5f + s1 * r / (2f * wide), 0.30f + c1 * r / tall, 0.012f);
					}
					b.Triangle(At2(0.13f, 20f), At2(0.13f, -20f), At2(0.30f, 0f));
				}
				var disc = new Vector3[12];
				for (int i = 0; i < 12; i++)
				{
					StructureMath.SinCos(i * 30f, out float s, out float c);
					disc[i] = At(0.5f + s * 0.12f / (2f * wide), 0.30f + c * 0.12f / tall, 0.012f);
				}
				for (int i = 0; i < 12; i++) b.Triangle(At(0.5f, 0.30f, 0.016f), disc[i], disc[(i + 1) % 12]);
			}
			b.Use(Surface.Rope);
			for (int i = 0; i < 6 && b.Fine; i++) b.Box(-wide + 0.07f + i * 0.176f, -0.05f, -0.045f, -wide + 0.10f + i * 0.176f, 0.04f, 0.045f, 0.006f, 1);
		}

		private static void Crescent(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(Vector3.zero, V(0f, 6.7f, 0f), 0.085f, 0.055f, 10);
			b.Use(Surface.Gilded);
			b.Lathe(V(0f, 6.62f, 0f), new[] { new Vector2(0.055f, 0f), new Vector2(0.11f, 0.03f), new Vector2(0.06f, 0.08f), new Vector2(0.11f, 0.17f), new Vector2(0.15f, 0.28f), new Vector2(0.10f, 0.38f), new Vector2(0.03f, 0.43f), new Vector2(0.03f, 0.52f), new Vector2(0f, 0.53f) }, 14);
			b.Use(Surface.Glow);
			b.Push(V(0f, 7.62f, 0f));
			var moon = new List<Vector2>();
			int steps = b.Fine ? 16 : 7;
			for (int i = 0; i <= steps; i++)
			{
				StructureMath.SinCos(215f - 250f * i / steps - 180f + 90f - 90f, out float s, out float c);
				moon.Add(new Vector2(s * 0.52f, -c * 0.52f));
			}
			for (int i = steps - 1; i > 0; i--)
			{
				StructureMath.SinCos(215f - 250f * i / steps - 180f + 90f - 90f, out float s, out float c);
				moon.Add(new Vector2(s * 0.40f + 0.0f, -c * 0.40f + 0.14f));
			}
			b.Extrude(moon, -0.035f, 0.035f, 0.012f, 1);
			b.Pop();
			b.Mark(MarkKind.Magic, V(0f, 7.6f, 0f), 1.4f);
			// Horsehair tassels on a crossbar.
			b.Use(Surface.Timber);
			b.Beam(V(-0.55f, 6.15f, 0f), V(0.55f, 6.15f, 0f), 0.05f, 0.05f, V(0f, 1f, 0f), 0.012f);
			for (int i = -1; i <= 1; i++)
			{
				if (i == 0) continue;
				b.Use(Swatch.Brass);
				b.Ball(V(i * 0.5f, 6.05f, 0f), V(0.07f, 0.07f, 0.07f), 8);
				b.Use(Swatch.Soot);
				int hairs = b.Fine ? 7 : 3;
				for (int h = 0; h < hairs; h++)
				{
					StructureMath.SinCos(h * 360f / hairs, out float s, out float c);
					b.Tube(new[] { V(i * 0.5f + s * 0.03f, 6.03f, c * 0.03f), V(i * 0.5f + s * 0.07f, 5.65f, c * 0.07f), V(i * 0.5f + s * 0.045f + 0.02f, 5.15f, c * 0.045f) }, 0.036f, 5, new[] { 0.8f, 1.2f, 0.15f });
				}
			}
			b.Use(Surface.ClothTrim);
			b.Lathe(V(0f, 5.95f, 0f), new[] { new Vector2(0.075f, 0f), new Vector2(0.095f, 0.03f), new Vector2(0.095f, 0.15f), new Vector2(0.075f, 0.18f) }, 10);
			Socket(b, 0.085f);
			b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 2.2f, 0.22f);
		}

		private static void Kola(PieceBuilder b, bool twisted)
		{
			b.Use(Surface.Metal);
			int steps = b.Fine ? 14 : 6;
			var path = new List<Vector3> { V(0f, -0.05f, 0f) };
			for (int i = 0; i <= steps; i++) path.Add(V(0f, 0.05f + 1.0f * i / steps, 0f));
			b.Sweep(path, new[] { new Vector2(-0.013f, -0.013f), new Vector2(0.013f, -0.013f), new Vector2(0.013f, 0.013f), new Vector2(-0.013f, 0.013f) }, V(0f, 0f, 1f));
			if (twisted && b.Middling)
			{
				for (int k = 0; k < 2; k++)
				{
					var twist = new List<Vector3>();
					for (int i = 0; i <= steps * 2; i++)
					{
						StructureMath.SinCos(k * 180f + 1080f * i / (steps * 2f), out float s, out float c);
						twist.Add(V(s * 0.018f, 0.25f + 0.55f * i / (steps * 2f), c * 0.018f));
					}
					b.Tube(twist, 0.008f, 4);
				}
			}
			// The crook that carries the cup, and a hook to lift it by.
			b.Tube(b.Fine ? Smooth(new[] { V(0f, 1.03f, 0f), V(0.02f, 1.16f, 0f), V(0.12f, 1.20f, 0f), V(0.17f, 1.10f, 0f) }, 4) : new List<Vector3> { V(0f, 1.03f, 0f), V(0.12f, 1.20f, 0f), V(0.17f, 1.10f, 0f) }, 0.010f, 6);
			b.Tube(new[] { V(0f, 0.92f, 0f), V(0.08f, 0.86f, 0f), V(0.17f, 0.90f, 0f) }, 0.010f, 5);
			b.Use(Surface.Stone);
			b.Lathe(V(0.17f, 0.90f, 0f), new[] { new Vector2(0.03f, 0f), new Vector2(0.075f, 0.02f), new Vector2(0.10f, 0.07f), new Vector2(0.10f, 0.09f), new Vector2(0.082f, 0.09f), new Vector2(0.06f, 0.045f), new Vector2(0f, 0.04f) }, 14);
			b.Use(Swatch.Straw);
			b.Lathe(V(0.17f, 0.97f, 0f), new[] { new Vector2(0.078f, 0f), new Vector2(0f, 0f) }, 10);
			b.Mark(MarkKind.Candle, V(0.17f, 1.02f, 0f), 1f);
		}

		// ── Totems: segments 1.15 m high round a trunk 0.42 thick ──

		public const float TotemHigh = 1.15f;

		private static void Totem(PieceBuilder b, int kind)
		{
			var s = new Sculptor { Blend = 0.025f, Floor = -0.02f, Seed = 80 + kind };
			s.Field(V(0f, 0.575f, 0f), 0.95f, p => Math.Max((float)Math.Sqrt(p.x * p.x + p.z * p.z) - 0.40f - 0.012f * (float)Math.Cos(p.y * 5.4f), Math.Max(-p.y - 0.015f, p.y - 1.165f)));
			var white = new List<(Vector3 At, float R)>();
			for (int k = -1; k <= 1; k += 2)
			{
				float eye = kind == 3 ? 0.88f : 0.76f;
				s.Egg(V(k * 0.185f, eye, 0.375f), V(0.135f, 0.095f, 0.08f), V(0f, k * 24f, k * -10f), 0.02f);
				s.Egg(V(k * 0.190f, eye, 0.435f), V(0.085f, 0.055f, 0.06f), V(0f, k * 24f, k * -10f), 0.008f, true);
				white.Add((V(k * 0.182f, eye, 0.405f), 0.046f));
				s.Curve(new[] { V(k * 0.02f, eye + 0.09f, 0.44f), V(k * 0.18f, eye + 0.145f, 0.42f), V(k * 0.33f, eye + 0.05f, 0.27f) }, new[] { 0.035f, 0.048f, 0.030f }, 4, 0.02f);
				if (kind == 0)
				{
					s.Egg(V(k * 0.27f, 1.07f, 0.20f), V(0.10f, 0.11f, 0.06f), V(0f, k * 30f, 0f), 0.02f);
					s.Egg(V(k * 0.28f, 1.07f, 0.245f), V(0.055f, 0.065f, 0.05f), V(0f, k * 30f, 0f), 0.01f, true);
				}
				if (kind == 2) s.Egg(V(k * 0.40f, 0.70f, 0.04f), V(0.05f, 0.15f, 0.09f), V(0f, k * 10f, 0f), 0.02f);
				// The arms lie on the trunk, the hands on the belly.
				s.Limb(new[] { V(k * 0.40f, 0.42f, 0.05f), V(k * 0.40f, 0.17f, 0.18f), V(k * 0.15f, 0.20f, 0.41f) }, new[] { 0.075f, 0.065f, 0.050f }, 0.02f);
				for (int i = 0; i < 4; i++) s.Bone(V(k * 0.14f, 0.255f - i * 0.036f, 0.43f), V(k * 0.055f, 0.255f - i * 0.036f, 0.435f), 0.017f, 0.013f, 0.006f);
			}
			if (kind == 0)
			{
				s.Egg(V(0f, 0.60f, 0.46f), V(0.16f, 0.11f, 0.17f), default, 0.03f);
				s.Egg(V(0f, 0.655f, 0.61f), V(0.055f, 0.038f, 0.035f), default, 0.01f);
				s.Egg(V(0f, 0.515f, 0.50f), V(0.135f, 0.030f, 0.16f), default, 0.008f, true);
				for (int k = -1; k <= 1; k += 2) s.Bone(V(k * 0.075f, 0.545f, 0.585f), V(k * 0.072f, 0.475f, 0.590f), 0.018f, 0.004f, 0.004f);
			}
			else if (kind == 1)
			{
				s.Curve(new[] { V(0f, 0.72f, 0.42f), V(0f, 0.70f, 0.64f), V(0f, 0.62f, 0.80f), V(0f, 0.50f, 0.82f) }, new[] { 0.095f, 0.085f, 0.055f, 0.012f }, 4, 0.025f);
				s.Curve(new[] { V(0f, 0.60f, 0.42f), V(0f, 0.575f, 0.60f), V(0f, 0.54f, 0.70f) }, new[] { 0.065f, 0.045f, 0.016f }, 3, 0.02f);
			}
			else if (kind == 2)
			{
				s.Limb(new[] { V(0f, 0.83f, 0.43f), V(0f, 0.68f, 0.50f), V(0f, 0.63f, 0.54f) }, new[] { 0.035f, 0.045f, 0.065f }, 0.02f);
				s.Egg(V(0f, 0.49f, 0.42f), V(0.15f, 0.075f, 0.07f), default, 0.02f);
				s.Egg(V(0f, 0.49f, 0.475f), V(0.105f, 0.038f, 0.05f), default, 0.008f, true);
			}
			else
			{
				s.Egg(V(0f, 0.55f, 0.40f), V(0.31f, 0.13f, 0.13f), default, 0.03f);
				s.Curve(new[] { V(-0.30f, 0.585f, 0.33f), V(0f, 0.545f, 0.56f), V(0.30f, 0.585f, 0.33f) }, new[] { 0.014f, 0.018f, 0.014f }, 6, 0.006f, true);
				s.Bone(V(0f, 0.52f, 0.51f), V(0.02f, 0.38f, 0.52f), 0.045f, 0.055f, 0.01f);
			}
			s.Make(b, Surface.Timber, 0.030f, 2300, 750, 150);
			if (b.Middling)
			{
				foreach ((Vector3 at, float r) in white)
				{
					// Painted, not round: a mask looks past whoever stands before it.
					float turn = at.x < 0f ? -22f : 22f;
					b.Push(at + V(0f, 0f, -0.012f), V(4f, turn, at.x < 0f ? 12f : -12f));
					b.Use(Swatch.Cream);
					b.Ball(Vector3.zero, V(r * 1.75f, r * 0.80f, r * 0.50f), 9);
					b.Use(Swatch.Soot);
					b.Ball(V(0f, 0.006f, r * 0.20f), V(r * 0.80f, r * 0.74f, r * 0.42f), 8);
					b.Pop();
					b.Tube(new[] { V(at.x * 0.18f, at.y + 0.105f, 0.480f), V(at.x, at.y + 0.160f, 0.462f), V(at.x * 1.85f, at.y + 0.055f, 0.285f) }, 0.024f, 5, new[] { 0.7f, 1.2f, 0.4f });
				}
				b.Use(Swatch.Red);
				if (kind == 0) b.Tube(new[] { V(-0.13f, 0.50f, 0.52f), V(0f, 0.475f, 0.625f), V(0.13f, 0.50f, 0.52f) }, 0.020f, 5);
				else if (kind == 1) b.Tube(new[] { V(-0.15f, 0.56f, 0.40f), V(0f, 0.500f, 0.47f), V(0.15f, 0.56f, 0.40f) }, 0.020f, 5);
				else if (kind == 3) b.Tube(new[] { V(-0.26f, 0.53f, 0.40f), V(0f, 0.480f, 0.545f), V(0.26f, 0.53f, 0.40f) }, 0.022f, 5);
				else for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(-0.13f, 0.49f + k * 0.05f, 0.455f), V(0f, 0.49f + k * 0.062f, 0.495f), V(0.13f, 0.49f + k * 0.05f, 0.455f) }, 0.018f, 5);
				// Painted bands between one and the next.
				b.Use(kind % 2 == 0 ? Swatch.Red : Swatch.Blue);
				b.Lathe(V(0f, 0.012f, 0f), new[] { new Vector2(0.38f, 0f), new Vector2(0.435f, 0.01f), new Vector2(0.435f, 0.065f), new Vector2(0.38f, 0.075f) }, 18);
				if (kind == 2)
				{
					b.Use(Swatch.Red);
					for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 2; i++) b.Beam(V(k * 0.24f, 0.64f - 0.07f * i, 0.345f), V(k * 0.36f, 0.60f - 0.07f * i, 0.225f), 0.02f, 0.035f, V(0f, 1f, 0f), 0f);
				}
			}
			b.SolidBetween(-0.36f, 0f, -0.36f, 0.36f, TotemHigh, 0.40f);
		}

		private static void TotemBird(PieceBuilder b)
		{
			var s = new Sculptor { Blend = 0.03f, Floor = -0.02f, Seed = 88 };
			s.Egg(V(0f, 0.42f, 0.02f), V(0.33f, 0.46f, 0.30f), V(-8f, 0f, 0f), 0.04f);
			s.At(V(0f, 0.98f, 0.12f), default, 1.7f);
			Beasts.HawkHead(s, false);
			s.End();
			for (int k = -1; k <= 1; k += 2)
			{
				s.Curve(new[] { V(k * 0.08f, 1.16f, 0.0f), V(k * 0.16f, 1.32f, -0.03f), V(k * 0.10f, 1.45f, 0.02f) }, new[] { 0.05f, 0.04f, 0.015f }, 3, 0.02f);
				s.Bone(V(k * 0.14f, 0.05f, 0.18f), V(k * 0.15f, 0.03f, 0.38f), 0.07f, 0.04f, 0.02f);
			}
			for (int i = 0; i < 9; i++) s.Egg(V((i % 3 - 1) * 0.12f, 0.62f - 0.15f * (i / 3), 0.27f), V(0.065f, 0.095f, 0.035f), V(-8f, 0f, 0f), 0.006f);
			s.Make(b, Surface.Timber, 0.034f, 2300, 750, 150);
			for (int k = -1; k <= 1; k += 2)
			{
				// Wings of split boards, painted.
				b.Push(V(k * 0.28f, 0.66f, -0.04f), V(0f, 0f, 0f), V(k, 1f, 1f));
				for (int i = 0; i < 6; i++)
				{
					float t = i / 5f, y = 0.34f - 0.15f * i, reach = 1.30f - 0.13f * i;
					b.Use(i % 3 == 0 ? Surface.Timber : Surface.Planks);
					b.Box(0f, y - 0.08f, -0.03f - 0.012f * i, reach, y + 0.06f, 0.012f - 0.012f * i, 0.012f, 0);
					b.Use(i % 2 == 0 ? Swatch.Red : Swatch.Soot);
					b.Box(reach - 0.24f, y - 0.082f, -0.034f - 0.012f * i, reach + 0.03f, y + 0.062f, 0.017f - 0.012f * i, 0.012f, 0);
				}
				b.Pop();
				b.Use(Swatch.Cream);
				b.Ball(V(k * 0.137f, 1.04f, 0.255f), V(0.030f, 0.034f, 0.034f), 7);
			}
			b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 1.3f, 0.3f);
		}

		// ── Fountains ──

		private static void Basin(PieceBuilder b, int sides)
		{
			// 2.6 m to the outside, a rim to sit on 0.52 high, water at 0.40.
			var profile = new[] { new Vector2(2.60f, 0f), new Vector2(2.60f, 0.10f), new Vector2(2.52f, 0.13f), new Vector2(2.44f, 0.16f), new Vector2(2.44f, 0.36f), new Vector2(2.50f, 0.40f), new Vector2(2.58f, 0.43f), new Vector2(2.58f, 0.50f), new Vector2(2.55f, 0.52f), new Vector2(2.22f, 0.52f), new Vector2(2.18f, 0.49f), new Vector2(2.14f, 0.25f) };
			b.Use(Surface.Carved);
			if (sides == 0) b.Lathe(Vector3.zero, profile, 40, 0f, 360f, 30f);
			else
			{
				// The mean of its two radii stays that of the round one.
				var net = new List<Vector3[]>();
				foreach (Vector2 p in profile)
				{
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++)
					{
						StructureMath.SinCos(360f * i / sides + 22.5f, out float s, out float c);
						ring[i] = V(s * p.x * 1.04f, p.y, c * p.x * 1.04f);
					}
					net.Add(ring);
				}
				b.Loft(net, false, false, 25f);
				for (int i = 0; i < sides && b.Middling; i++)
				{
					// A small pier at every corner, a sun on every side.
					b.Push(Vector3.zero, V(0f, 360f * i / sides + 22.5f, 0f));
					b.Box(-0.13f, 0f, 2.42f, 0.13f, 0.46f, 2.66f, 0.02f, 1, Faces.Bottom);
					b.Pop();
					b.Push(Vector3.zero, V(0f, 360f * i / sides, 0f));
					b.Push(V(0f, 0.26f, 2.335f));
					if (b.Fine) b.Extrude(Star(8, 0.085f, 0.045f), 0f, 0.022f, 0.004f, -1, false);
					b.Pop();
					b.Pop();
				}
			}
			b.Use(Surface.StoneTrim);
			b.Lathe(V(0f, 0.12f, 0f), new[] { new Vector2(2.16f, 0f), new Vector2(0f, 0f) }, sides == 0 ? 24 : 12);
			Pool(b, 0.40f, 2.185f);
			for (int i = 0; i < 8; i++) b.Solid(StructureMath.Turn(V(0f, 0.26f, 2.38f), i * 45f), V(1.98f, 0.52f, 0.42f), 0f, i * 45f);
			b.SolidBetween(-1.6f, 0f, -1.6f, 1.6f, 0.36f, 1.6f);
		}

		/// <summary>Still water with a ring or two on it.</summary>
		internal static void Pool(PieceBuilder b, float y, float radius)
		{
			b.Use(Swatch.Water);
			b.Lathe(V(0f, y, 0f), new[] { new Vector2(radius, 0f), new Vector2(radius * 0.62f, 0.004f), new Vector2(radius * 0.55f, 0f), new Vector2(radius * 0.36f, 0.006f), new Vector2(radius * 0.28f, 0f), new Vector2(0f, 0.004f) }, 24, 0f, 360f, 70f);
		}

		private static void Bowl(PieceBuilder b, bool runs)
		{
			// A baluster 1.15 high that carries a bowl 1.1 in radius; the water runs over its lip in eight places.
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.46f, 0f), new Vector2(0.46f, 0.14f), new Vector2(0.36f, 0.18f), new Vector2(0.24f, 0.26f), new Vector2(0.20f, 0.36f), new Vector2(0.27f, 0.50f), new Vector2(0.28f, 0.62f), new Vector2(0.20f, 0.78f), new Vector2(0.17f, 0.86f), new Vector2(0.30f, 0.92f), new Vector2(0.66f, 1.00f), new Vector2(0.98f, 1.13f), new Vector2(1.10f, 1.26f), new Vector2(1.13f, 1.29f), new Vector2(1.10f, 1.32f), new Vector2(1.02f, 1.30f), new Vector2(0.85f, 1.18f), new Vector2(0.30f, 1.10f), new Vector2(0f, 1.10f) }, 26, 0f, 360f, 40f);
			if (b.Fine)
			{
				for (int i = 0; i < 12; i++)
				{
					// Leaves that hold the bowl from under.
					b.Push(Vector3.zero, V(0f, i * 30f, 0f));
					b.Tube(new[] { V(0f, 0.89f, 0.22f), V(0f, 0.965f, 0.62f), V(0f, 1.10f, 0.97f) }, 0.055f, 5, new[] { 0.7f, 1.1f, 0.4f });
					b.Pop();
				}
			}
			// In a ruin the water has stopped: the bowl stands dry.
			if (runs) Pool(b, 1.285f, 1.04f);
			b.Use(Swatch.Water);
			for (int i = 0; i < 8 && b.Middling && runs; i++)
			{
				b.Push(Vector3.zero, V(0f, i * 45f + 11f, 0f));
				b.Cloth((u, v) => V((u - 0.5f) * (0.20f - 0.10f * v), 1.325f - 0.02f * v - 0.90f * v * v, 1.08f + 0.20f * v + 0.02f * (float)Math.Sin(u * 7f + v * 9f)), b.Fine ? 3 : 1, 5);
				b.Pop();
			}
			if (runs) b.Mark(MarkKind.Drip, V(0f, 1.2f, 1.1f), 1f);
			b.SolidBetween(-0.4f, 0f, -0.4f, 0.4f, 1.3f, 0.4f);
			b.SolidBetween(-1.02f, 1.0f, -0.45f, 1.02f, 1.3f, 0.45f);
			b.SolidBetween(-0.45f, 1.0f, -1.02f, 0.45f, 1.3f, 1.02f);
			b.SolidBetween(-0.78f, 1.0f, -0.78f, 0.78f, 1.3f, 0.78f);
		}

		private static void Jet(PieceBuilder b)
		{
			// Bronze buds that throw water up and out; it falls 1.1 out and 0.5 down.
			b.Use(Surface.Copper);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.16f, 0f), new Vector2(0.10f, 0.05f), new Vector2(0.07f, 0.12f), new Vector2(0.12f, 0.20f), new Vector2(0.10f, 0.30f), new Vector2(0.03f, 0.36f), new Vector2(0f, 0.36f) }, 14);
			b.Use(Swatch.Water);
			b.Round(V(0f, 0.33f, 0f), V(0f, 1.05f, 0f), 0.030f, 0.055f, 7);
			b.Ball(V(0f, 1.07f, 0f), V(0.085f, 0.075f, 0.085f), 8);
			int jets = b.Middling ? 8 : 4;
			for (int i = 0; i < jets; i++)
			{
				b.Push(Vector3.zero, V(0f, 360f * i / jets, 0f));
				int steps = b.Fine ? 9 : 4;
				var path = new List<Vector3>();
				var sizes = new List<float>();
				for (int k = 0; k <= steps; k++)
				{
					float t = k / (float)steps;
					path.Add(V(0f, 0.22f + 1.55f * t - 2.25f * t * t, 0.10f + 0.95f * t));
					sizes.Add(0.7f + 0.8f * t);
				}
				b.Tube(path, 0.016f, 5, sizes);
				b.Pop();
			}
			b.Mark(MarkKind.Drip, V(0f, 0.6f, 0f), 1.3f);
		}

		private static void WallFountain(PieceBuilder b)
		{
			// A slab with a lion's mask that spits into a trough; its back at z = 0.
			b.Use(Surface.Stone);
			b.Box(-1.0f, 0f, 0f, 1.0f, 1.9f, 0.34f, 0.03f, 0, Faces.Bottom);
			b.Use(Surface.Carved);
			b.Box(-1.12f, 0f, -0.05f, 1.12f, 0.24f, 0.42f, 0.03f, 0, Faces.Bottom, true);
			b.Box(-1.12f, 1.82f, -0.06f, 1.12f, 1.98f, 0.46f, 0.04f, 0, Faces.None, true);
			b.Extrude(new[] { new Vector2(-1.02f, 1.98f), new Vector2(1.02f, 1.98f), new Vector2(0.62f, 2.20f), new Vector2(0f, 2.52f), new Vector2(-0.62f, 2.20f) }, 0.02f, 0.36f, 0.03f, 1);
			for (int k = -1; k <= 1; k += 2) b.Box(k * 0.88f - 0.12f, 0.24f, 0.32f, k * 0.88f + 0.12f, 1.82f, 0.42f, 0.02f, 1, Faces.Back, true);
			b.Push(V(0f, 2.19f, 0.355f));
			if (b.Middling) b.Extrude(Star(8, 0.19f, 0.10f), 0f, 0.035f, 0.004f, -1, false);
			b.Pop();
			var mask = new Sculptor { Blend = 0.03f, Seed = 91 };
			mask.At(V(0f, 1.32f, 0.36f), V(12f, 0f, 0f), 1.15f);
			Beasts.LionHead(mask, true);
			mask.End();
			mask.Block(V(0f, 1.3f, 0.05f), V(1f, 1f, 0.24f), 0.01f, default, 0.002f, true);
			mask.Make(b, Surface.Carved, 0.026f, 1800, 500, 90);
			b.Use(Surface.Carved);
			// The trough: a front with a round belly, two cheeks.
			b.Box(-0.95f, 0f, 0.95f, 0.95f, 0.62f, 1.10f, 0.035f, 0, Faces.Bottom, true);
			for (int k = -1; k <= 1; k += 2) b.Box(k * 0.875f - 0.075f, 0f, 0.34f, k * 0.875f + 0.075f, 0.62f, 1.0f, 0.03f, 2, Faces.Bottom, true);
			b.Use(Swatch.Water);
			b.Quad(V(-0.81f, 0.50f, 0.98f), V(0.81f, 0.50f, 0.98f), V(0.81f, 0.50f, 0.33f), V(-0.81f, 0.50f, 0.33f));
			var fall = new List<Vector3>();
			for (int i = 0; i <= 5; i++)
			{
				float t = i / 5f;
				fall.Add(V(0f, 1.20f - 0.70f * t * t, 0.60f + 0.16f * t));
			}
			b.Tube(fall, 0.024f, 6);
			b.Mark(MarkKind.Drip, V(0f, 0.55f, 0.74f), 0.8f);
			b.SolidBetween(-1.1f, 0f, -0.05f, 1.1f, 2.0f, 0.42f);
			b.SolidBetween(-0.95f, 0f, 0.42f, 0.95f, 0.62f, 1.10f);
		}

		// ── Pyramids ──

		public const float PyramidHalf = 9f, PyramidTall = 11.4f;

		/// <summary>One of four sides, its foot along x at z = 9: courses of big blocks that step back to a point 11.4 m up.</summary>
		private static void PyramidSide(PieceBuilder b, bool robbed)
		{
			StructureRandom random = b.Random;
			b.Use(Surface.Stone);
			int courses = b.Fine ? 19 : b.Middling ? 19 : 7;
			float tall = PyramidTall / courses;
			for (int row = 0; row < courses; row++)
			{
				float y0 = row * tall, y1 = y0 + tall, half = PyramidHalf * (1f - y0 / PyramidTall), next = PyramidHalf * (1f - y1 / PyramidTall);
				if (robbed && row > courses * 0.72f && random.Chance(0.6f)) continue;
				if (!b.Fine)
				{
					b.Quad(V(-half, y0, half), V(half, y0, half), V(half, y1, half), V(-half, y1, half), 0);
					b.Quad(V(-half, y1, half), V(half, y1, half), V(next, y1, next), V(-next, y1, next), 0);
					continue;
				}
				// Blocks of different length, some worn back, a few gone. The corners belong to both sides, so the end blocks are always there.
				float x = -half;
				while (x < half - 0.01f)
				{
					float to = Math.Min(half, x + random.Between(1.0f, 2.1f));
					if (half - to < 0.7f) to = half;
					bool end = x <= -half + 0.01f || to >= half - 0.01f;
					float back = end ? 0f : random.Chance(robbed ? 0.22f : 0.07f) ? random.Between(0.12f, 0.35f) : random.Between(0f, 0.05f), low = end ? 0f : random.Between(0f, 0.035f);
					Vector3[] c = Corners(x, y0, next - 0.35f, to - 0.012f, y1 - low, half - back);
					b.Hexa(c, 0.035f, 0, Faces.Back | Faces.Bottom | (end ? Faces.None : Faces.Sides));
					x = to;
				}
			}
			// What stops a body: a slab along the slope.
			float lean = (float)(Math.Atan2(PyramidHalf, PyramidTall) * 180.0 / Math.PI), length = (float)Math.Sqrt(PyramidHalf * PyramidHalf + PyramidTall * PyramidTall);
			for (int i = 0; i < 4; i++)
			{
				float t = (i + 0.5f) / 4f, half = PyramidHalf * (1f - i / 4f);
				b.Solid(V(0f, PyramidTall * t, PyramidHalf * (1f - t) - 0.35f), V(half * 2f, length / 4f + 0.1f, 0.6f), -lean, 0f);
			}
		}

		/// <summary>The same side with its smooth casing on, broken away in places near the foot.</summary>
		private static void PyramidCasing(PieceBuilder b)
		{
			const int rows = 14;
			StructureRandom random = b.Random;
			b.Use(Surface.StoneTrim);
			int count = b.Fine ? rows : 1;
			for (int row = 0; row < count; row++)
			{
				float y0 = PyramidTall * row / count, y1 = PyramidTall * (row + 1) / count, h0 = PyramidHalf * (1f - y0 / PyramidTall), h1 = PyramidHalf * (1f - y1 / PyramidTall);
				if (!b.Fine)
				{
					b.Triangle(V(-h0, y0, h0), V(h0, y0, h0), V(0f, PyramidTall, 0f), 0);
					break;
				}
				int stones = Math.Max(1, (int)Math.Round(h0 * 2f / 1.7f));
				for (int i = 0; i < stones; i++)
				{
					float a = -1f + 2f * i / stones, c = -1f + 2f * (i + 1) / stones;
					float back = i > 0 && i < stones - 1 && row < 3 && random.Chance(0.16f) ? 0.10f : random.Between(0f, 0.012f);
					var in_ = V(0f, 0f, -back);
					const float j = 0.007f;
					b.Quad(V(a * h0 + j, y0 + j, h0) + in_, V(c * h0 - j, y0 + j, h0) + in_, V(c * h1 - j, y1 - j, h1) + in_, V(a * h1 + j, y1 - j, h1) + in_, 0);
				}
			}
			b.Use(Surface.Stone);
			if (b.Fine) b.Triangle(V(-PyramidHalf + 0.1f, 0f, PyramidHalf - 0.13f), V(PyramidHalf - 0.1f, 0f, PyramidHalf - 0.13f), V(0f, PyramidTall - 0.14f, 0f), 0);
			b.Use(Surface.Gilded);
			b.Triangle(V(-0.75f, PyramidTall - 0.92f, 0.75f), V(0.75f, PyramidTall - 0.92f, 0.75f), V(0f, PyramidTall + 0.03f, 0f), 0);
			b.Triangle(V(0.75f, PyramidTall - 0.92f, 0.75f), V(-0.75f, PyramidTall - 0.92f, 0.75f), V(0f, PyramidTall - 0.92f, 0f), 0);
			float lean = (float)(Math.Atan2(PyramidHalf, PyramidTall) * 180.0 / Math.PI), length = (float)Math.Sqrt(PyramidHalf * PyramidHalf + PyramidTall * PyramidTall);
			for (int i = 0; i < 4; i++)
			{
				float t = (i + 0.5f) / 4f, half = PyramidHalf * (1f - i / 4f);
				b.Solid(V(0f, PyramidTall * t, PyramidHalf * (1f - t) - 0.32f), V(half * 2f, length / 4f + 0.1f, 0.6f), -lean, 0f);
			}
		}

		public const float TierHigh = 2.2f;

		/// <summary>2 m of the wall of a step pyramid's tier: a sloping foot, an upright panel in a frame with carving, a lip.</summary>
		private static void Tier(PieceBuilder b, int kind)
		{
			b.Use(Surface.Stone);
			float j = b.Fine ? 0.006f : 0f;
			// The sloping foot stands out 0.45 at the ground.
			b.Hexa(new[] { V(-1f, 0f, -0.8f), V(1f - j, 0f, -0.8f), V(-1f, 1.15f, -0.8f), V(1f - j, 1.15f, -0.8f), V(-1f, 0f, 0f), V(1f - j, 0f, 0f), V(-1f, 1.15f, -0.36f), V(1f - j, 1.15f, -0.36f) }, 0.015f, 0, Faces.Back | Faces.Bottom | Faces.Sides);
			b.Use(Surface.Carved);
			b.Box(-1f, 1.15f, -0.8f, 1f - j, 1.32f, -0.20f, 0.02f, 0, Faces.Back | Faces.Sides, true);
			b.Box(-1f, 1.94f, -0.8f, 1f - j, 2.20f, -0.20f, 0.02f, 0, Faces.Back | Faces.Sides, true);
			b.Use(Surface.Stone);
			b.Box(-1f, 1.32f, -0.8f, 1f, 1.94f, -0.36f, 0f, 0, Faces.Back | Faces.Sides | Faces.Ends);
			if (b.Middling)
			{
				b.Use(Surface.Carved);
				if (kind == 0)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						// A stepped key and its mirror.
						b.Push(V(k * 0.5f, 1.63f, -0.36f), default, V(k, 1f, 1f));
						Stroke(b, V(-0.34f, -0.20f, 0f), V(0.34f, -0.20f, 0f), 0.09f, 0.07f);
						Stroke(b, V(0.30f, -0.16f, 0f), V(0.30f, 0.24f, 0f), 0.09f, 0.07f);
						Stroke(b, V(0.26f, 0.20f, 0f), V(-0.10f, 0.20f, 0f), 0.09f, 0.07f);
						Stroke(b, V(-0.06f, 0.16f, 0f), V(-0.06f, -0.02f, 0f), 0.09f, 0.07f);
						b.Pop();
					}
				}
				else
				{
					for (int k = -1; k <= 1; k++)
					{
						b.Push(V(k * 0.62f, 1.63f, -0.37f), V(90f, 0f, 0f));
						b.Lathe(Vector3.zero, new[] { new Vector2(0.22f, 0f), new Vector2(0.21f, 0.06f), new Vector2(0.12f, 0.065f), new Vector2(0.11f, 0.035f), new Vector2(0f, 0.035f) }, 14);
						b.Pop();
					}
				}
			}
			b.Hexa(new[] { V(-1f, 0f, -0.79f), V(1f, 0f, -0.79f), V(-1f, 0.01f, -0.79f), V(1f, 0.01f, -0.79f), V(-1f, 0f, -0.7f), V(1f, 0f, -0.7f), V(-1f, 0.01f, -0.7f), V(1f, 0.01f, -0.7f) }, 0f, 0, Faces.All);
			b.SolidBetween(-1f, 0f, -0.8f, 1f, TierHigh, -0.18f);
		}

		private static void TierCorner(PieceBuilder b)
		{
			// The corner towards (+x, +z) of two tier walls whose lines meet at the pivot.
			b.Use(Surface.Stone);
			b.Hexa(new[] { V(-0.8f, 0f, -0.8f), V(0f, 0f, -0.8f), V(-0.8f, 1.15f, -0.8f), V(-0.36f, 1.15f, -0.8f), V(-0.8f, 0f, 0f), V(0f, 0f, 0f), V(-0.8f, 1.15f, -0.36f), V(-0.36f, 1.15f, -0.36f) }, 0.015f, 0, Faces.Bottom | Faces.Back | Faces.Left);
			b.Use(Surface.Carved);
			b.Box(-0.9f, 1.14f, -0.9f, -0.19f, 1.33f, -0.19f, 0.025f, 0, Faces.None, true);
			b.Box(-0.86f, 1.32f, -0.86f, -0.27f, 1.95f, -0.27f, 0.02f, 1, Faces.Ends, true);
			b.Box(-0.9f, 1.93f, -0.9f, -0.19f, 2.205f, -0.19f, 0.025f, 0, Faces.None, true);
			b.SolidBetween(-0.8f, 0f, -0.8f, -0.18f, TierHigh, -0.18f);
		}

		// ── Triumphal arch ──

		/// <summary>A bay with a passage, 2.6 deep: from the ground up to a level top.</summary>
		private static void ArchBay(PieceBuilder b, float half, float spring, float rise, float wide, float tall)
		{
			float x = wide * 0.5f;
			const float z = 1.25f;
			b.Use(Surface.StoneTrim);
			for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half : -x, 0f, -z, k > 0 ? x : -half, spring, z, 0.015f, 1, Faces.Ends | (k > 0 ? Faces.Right : Faces.Left));
			b.ArchedWall(-x, x, tall, half, spring, rise, -z, z);
			b.Use(Surface.Carved);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, V(0f, side * 180f, 0f));
				if (b.Middling) b.ArchStones(half, spring, rise, half * 0.22f, z - 0.05f, z + 0.07f, b.Fine ? 15 : 9);
				// The keystone, a figure of victory in each corner over the arch.
				b.Hexa(new[] { V(-0.16f, spring + rise - 0.08f, z), V(0.16f, spring + rise - 0.08f, z), V(-0.26f, spring + rise + half * 0.30f, z), V(0.26f, spring + rise + half * 0.30f, z), V(-0.16f, spring + rise - 0.08f, z + 0.18f), V(0.16f, spring + rise - 0.08f, z + 0.18f), V(-0.26f, spring + rise + half * 0.30f, z + 0.26f), V(0.26f, spring + rise + half * 0.30f, z + 0.26f) }, 0.02f, 1);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k > 0 ? half - 0.02f : -x, spring - 0.26f, z - 0.02f, k > 0 ? x : -half + 0.02f, spring, z + 0.12f, 0.03f, 0, Faces.Back, true);
					b.Box(k > 0 ? half - 0.02f : -x, 0f, z - 0.02f, k > 0 ? x : -half + 0.02f, 0.45f, z + 0.12f, 0.03f, 0, Faces.Back | Faces.Bottom, true);
				}
				if (half > 1.5f && b.Middling)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						// A winged figure that leans along the curve and holds a wreath to the keystone.
						b.Push(V(k * (half + 0.55f), spring + rise * 0.72f, z), V(0f, 0f, k * 38f), V(k, 1f, 1f));
						b.Ball(V(-0.1f, 0.62f, 0.03f), V(0.12f, 0.14f, 0.10f), 9);
						b.Tube(new[] { V(-0.08f, 0.50f, 0.02f), V(0f, 0.10f, 0.05f), V(0.05f, -0.45f, 0.03f), V(0.20f, -0.95f, 0f) }, 0.17f, 8, new[] { 0.6f, 1.0f, 0.95f, 0.55f });
						b.Tube(new[] { V(-0.12f, 0.38f, 0.05f), V(-0.40f, 0.52f, 0.08f), V(-0.62f, 0.78f, 0.05f) }, 0.055f, 6);
						for (int i = 0; i < (b.Fine ? 6 : 3); i++) b.Tube(new[] { V(0.08f, 0.40f, 0f), V(0.42f, 0.55f - 0.12f * i, 0.02f), V(0.62f + 0.02f * i, 0.25f - 0.22f * i, 0f) }, 0.055f, 5, new[] { 0.8f, 1.2f, 0.3f });
						b.Pop();
					}
				}
				if (half < 1.5f && b.Middling)
				{
					// Over the small passage a framed panel and a round shield on it.
					b.Box(-1.35f, 4.35f, z - 0.02f, 1.35f, 4.45f, z + 0.06f, 0.015f, 0, Faces.Back);
					b.Box(-1.35f, 6.45f, z - 0.02f, 1.35f, 6.55f, z + 0.06f, 0.015f, 0, Faces.Back);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 1.30f - 0.05f, 4.45f, z - 0.02f, k * 1.30f + 0.05f, 6.45f, z + 0.06f, 0.015f, 1, Faces.Back);
					Gear.RoundShield(b, V(0f, 5.45f, z + 0.07f), Vector3.zero, 0.66f);
					for (int k = -1; k <= 1; k += 2) Gear.Spear(b, V(k * 1.05f, 4.60f, z + 0.03f), V(-k * 0.95f, 6.35f, z + 0.03f), 1.5f);
				}
				b.Pop();
			}
			if (b.Fine)
			{
				// Coffers in the vault.
				for (int i = 1; i < 6; i++)
				{
					Vector2 p = OnArch(i / 6f, half, spring, rise, false, out Vector2 out_);
					b.Beam(V(p.x, p.y, -z + 0.1f), V(p.x, p.y, z - 0.1f), 0.10f, 0.05f, V(out_.x, out_.y, 0f), 0.01f);
				}
			}
			for (int k = -1; k <= 1; k += 2)
			{
				b.SolidBetween(k > 0 ? half : -x, 0f, -z - 0.1f, k > 0 ? x : -half, tall, z + 0.1f);
				float up = spring + rise * 0.72f;
				b.SolidBetween(k > 0 ? half * 0.62f : -half, up, -z, k > 0 ? half : -half * 0.62f, tall, z);
			}
			b.SolidBetween(-half * 0.62f, spring + rise * 0.96f, -z, half * 0.62f, tall, z);
		}

		private static void ArchPier(PieceBuilder b)
		{
			// The solid between the bays, 1.2 wide, with a relief panel before which a column stands.
			b.Use(Surface.StoneTrim);
			b.Box(-0.6f, 0f, -1.35f, 0.6f, 7f, 1.35f, 0.02f, 1, Faces.Bottom);
			b.Use(Surface.Carved);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, V(0f, side * 180f, 0f));
				b.Box(-0.62f, 0f, 1.3f, 0.62f, 1.35f, 2.35f, 0.03f, 1, Faces.Back | Faces.Bottom, true);
				b.Box(-0.68f, 0f, 1.3f, 0.68f, 0.26f, 2.42f, 0.03f, 0, Faces.Back | Faces.Bottom, true);
				b.Box(-0.68f, 1.22f, 1.3f, 0.68f, 1.42f, 2.42f, 0.03f, 0, Faces.Back, true);
				b.Pop();
			}
			b.SolidBetween(-0.66f, 0f, -2.4f, 0.66f, 1.4f, 2.4f);
			b.SolidBetween(-0.6f, 1.4f, -1.35f, 0.6f, 7f, 1.35f);
		}

		private static void BeaconBasket(PieceBuilder b)
		{
			// An iron basket on three legs, heaped with split wood that burns.
			b.Use(Surface.Metal);
			for (int i = 0; i < 3; i++)
			{
				StructureMath.SinCos(i * 120f + 30f, out float s, out float c);
				b.Beam(V(s * 0.72f, 0f, c * 0.72f), V(s * 0.42f, 1.05f, c * 0.42f), 0.06f, 0.06f, V(0f, 1f, 0f), 0.01f);
				b.Beam(V(s * 0.75f, 0.02f, c * 0.75f), V(s * 0.60f, 0.02f, c * 0.60f), 0.13f, 0.04f, V(0f, 1f, 0f), 0.01f);
			}
			foreach ((float y, float r) in new[] { (0.45f, 0.61f), (1.05f, 0.47f), (1.45f, 0.62f), (1.85f, 0.74f) })
			{
				b.Lathe(V(0f, y, 0f), new[] { new Vector2(r - 0.018f, 0f), new Vector2(r + 0.018f, 0f), new Vector2(r + 0.018f, 0.055f), new Vector2(r - 0.018f, 0.055f), new Vector2(r - 0.018f, 0f) }, 18);
			}
			int bars = b.Fine ? 12 : 8;
			for (int i = 0; i < bars; i++)
			{
				StructureMath.SinCos(i * 360f / bars, out float s, out float c);
				b.Tube(new[] { V(s * 0.18f, 1.02f, c * 0.18f), V(s * 0.47f, 1.08f, c * 0.47f), V(s * 0.74f, 1.90f, c * 0.74f), V(s * 0.79f, 2.02f, c * 0.79f) }, 0.017f, 5);
			}
			b.Use(Surface.Log);
			StructureRandom random = b.Random;
			for (int i = 0; i < (b.Fine ? 13 : 6); i++)
			{
				float a = i * 137f;
				StructureMath.SinCos(a, out float s, out float c);
				b.Round(V(s * 0.45f, 1.18f + 0.05f * (i % 4), c * 0.45f), V(-s * 0.20f + c * 0.2f, 1.75f + random.Between(0f, 0.45f), -c * 0.20f - s * 0.2f), 0.065f, 0.045f, 6);
			}
			b.Use(Swatch.Ember);
			b.Ball(V(0f, 1.32f, 0f), V(0.45f, 0.24f, 0.45f), 10);
			b.Mark(MarkKind.Brazier, V(0f, 1.85f, 0f), 2.2f);
			b.Mark(MarkKind.Smoke, V(0f, 2.6f, 0f), 1.4f);
			b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 2f, 0.55f);
		}

		private static void Eagle(PieceBuilder b)
		{
			var s = new Sculptor { Blend = 0.025f, Floor = -0.03f, Seed = 95 };
			s.Ball(V(0f, 0.16f, 0f), 0.24f, 0.02f);
			s.Egg(V(0f, 0.68f, 0f), V(0.17f, 0.32f, 0.17f), V(-14f, 0f, 0f), 0.03f);
			s.At(V(0f, 1.10f, 0.10f));
			Beasts.HawkHead(s, false);
			s.End();
			for (int k = -1; k <= 1; k += 2)
			{
				s.Bone(V(k * 0.09f, 0.48f, 0.02f), V(k * 0.10f, 0.36f, 0.05f), 0.075f, 0.040f, 0.03f);
				for (int i = -1; i <= 1; i++) s.Curve(new[] { V(k * 0.10f, 0.39f, 0.05f), V(k * 0.10f + i * 0.045f, 0.37f, 0.14f), V(k * 0.10f + i * 0.055f, 0.27f, 0.20f) }, new[] { 0.026f, 0.020f, 0.008f }, 3, 0.008f);
			}
			for (int i = -2; i <= 2; i++) s.Bone(V(i * 0.03f, 0.45f, -0.10f), V(i * 0.075f, 0.12f, -0.30f), 0.045f, 0.030f, 0.012f);
			s.Make(b, Surface.Gilded, 0.026f, 1900, 600, 120);
			b.Use(Surface.Gilded);
			for (int k = -1; k <= 1; k += 2) Gear.Wing(b, V(k * 0.10f, 0.80f, -0.08f), k, 1.15f, 0.75f);
		}
	}
}
