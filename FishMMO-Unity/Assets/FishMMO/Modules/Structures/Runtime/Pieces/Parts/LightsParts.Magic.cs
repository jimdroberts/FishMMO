using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Light that is no fire, and lines of little lanterns.</summary>
	internal static partial class LightsParts
	{
		private static void AddMagic(List<BuiltinPiece> list)
		{
			list.Add(LightsPart.Mushrooms, Facing.Any, "Glowcap Troop", b =>
			{
				for (int i = 0; i < (b.Middling ? 9 : 4); i++)
				{
					float r = 0.05f + 0.045f * i, size = b.Random.Between(0.35f, 1f) * (1.15f - 0.05f * i);
					Mushroom(b, Round(i * 137.5f, r), 0.42f * size, 0.13f * size, false);
				}
				if (b.Fine)
				{
					b.Use(Surface.Moss);
					b.Drift(-0.42f, -0.4f, 0.42f, 0.42f, -0.02f, 0.05f, 5);
				}
				b.Mark(MarkKind.Magic, V(0f, 0.4f, 0f), 1f);
			});
			list.Add(LightsPart.Mushrooms, Facing.Log, "Glowcap Giant", b =>
			{
				// As tall as a tree sapling, a lamp by itself.
				b.SolidBetween(-0.16f, 0f, -0.16f, 0.16f, 2f, 0.16f);
				Mushroom(b, Vector3.zero, 2.3f, 0.75f, true);
				Mushroom(b, V(0.48f, 0f, 0.2f), 1.1f, 0.36f, true);
				if (b.Middling) Mushroom(b, V(-0.3f, 0f, 0.36f), 0.55f, 0.2f, false);
				if (b.Fine) Mushroom(b, V(-0.36f, 0f, -0.24f), 0.34f, 0.13f, false);
				b.Mark(MarkKind.Magic, V(0f, 1.8f, 0f), 1.8f);
			});
			list.Add(LightsPart.Mushrooms, Facing.Stone, "Glowcap Shelf", b =>
			{
				// Brackets one above the other on a wall at z = 0.
				for (int i = 0; i < (b.Middling ? 6 : 3); i++)
				{
					float half = b.Random.Between(0.13f, 0.26f), x = b.Random.Between(-0.16f, 0.16f), y = -0.4f + 0.16f * i;
					b.Use(Swatch.Clay);
					b.Lathe(V(x, y, 0f), new[] { P(half, 0f), P(half * 0.95f, 0.035f), P(half * 0.5f, 0.075f), P(0f, 0.09f) }, 10, -90f, 90f, 60f);
					b.Use(Surface.Glow);
					b.Lathe(V(x, y, 0f), new[] { P(0f, -0.045f), P(half * 0.7f, -0.02f), P(half * 0.995f, 0f) }, 10, -90f, 90f, 60f);
				}
				b.Mark(MarkKind.Magic, V(0f, 0f, 0.3f), 1f);
			});

			list.Add(LightsPart.Crystals, Facing.Any, "Crystal Cluster", b =>
			{
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 0.8f, 0.3f);
				b.Use(Surface.Rock);
				b.Boulder(V(0f, 0.02f, 0f), V(0.46f, 0.2f, 0.42f), 0.35f, 5);
				b.Use(Surface.Crystal);
				for (int i = 0; i < (b.Fine ? 9 : b.Middling ? 6 : 3); i++)
				{
					float a = i * 137.5f, lean = 0.1f + 0.05f * i, tall = (1.25f - 0.1f * i) * b.Random.Between(0.85f, 1.1f);
					Shard(b, Round(a, 0.04f * i, 0.05f), Round(a, 0.04f * i + lean, 0.05f + tall), 0.105f - 0.006f * i);
				}
				b.Mark(MarkKind.Magic, V(0f, 0.7f, 0f), 1.3f);
			});
			list.Add(LightsPart.Crystals, Facing.Stone, "Crystal Spire", b =>
			{
				b.SolidBetween(-0.4f, 0f, -0.4f, 0.4f, 2.2f, 0.4f);
				b.Use(Surface.Rock);
				for (int i = 0; i < 5; i++) b.Boulder(Round(i * 72f, 0.42f, 0.05f), V(0.3f, 0.24f, 0.26f) * b.Random.Between(0.8f, 1.15f), 0.35f, 4);
				b.Use(Surface.Crystal);
				Shard(b, V(0f, 0f, 0f), V(0.12f, 2.9f, -0.05f), 0.32f);
				Shard(b, V(0.22f, 0f, 0.12f), V(0.75f, 1.75f, 0.35f), 0.2f);
				Shard(b, V(-0.24f, 0f, 0.06f), V(-0.62f, 1.5f, 0.3f), 0.19f);
				if (b.Middling)
				{
					Shard(b, V(0.02f, 0f, -0.26f), V(0.1f, 1.2f, -0.7f), 0.16f);
					Shard(b, V(0.05f, 0f, 0.3f), V(0.02f, 0.85f, 0.68f), 0.12f);
				}
				b.Mark(MarkKind.Magic, V(0f, 1.4f, 0f), 2f);
			});

			list.Add(LightsPart.CrystalHead, Facing.Any, "Cradled Crystal", b =>
			{
				// Four iron claws that close on a crystal.
				b.Use(Surface.Metal);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.11f, 0f), P(0.1f, 0.035f), P(0.05f, 0.06f), P(0f, 0.06f) }, 10);
				for (int i = 0; i < 4; i++) b.Tube(new[] { Round(i * 90f, 0.06f, 0.03f), Round(i * 90f, 0.17f, 0.14f), Round(i * 90f, 0.15f, 0.33f), Round(i * 90f, 0.1f, 0.4f) }, 0.014f, 5, new[] { 1.2f, 1f, 0.8f, 0.4f });
				b.Use(Surface.Crystal);
				b.Lathe(V(0f, 0.05f, 0f), new[] { P(0f, 0f), P(0.11f, 0.17f), P(0.095f, 0.36f), P(0f, 0.58f) }, 6, 0f, 360f, 10f);
				if (b.Fine)
				{
					Shard(b, V(0.04f, 0.1f, 0.03f), V(0.13f, 0.4f, 0.09f), 0.045f);
					Shard(b, V(-0.05f, 0.1f, -0.02f), V(-0.12f, 0.46f, -0.05f), 0.04f);
				}
				b.Mark(MarkKind.Magic, V(0f, 0.32f, 0f), 1.1f);
			});

			list.Add(LightsPart.WizardLight, Facing.Any, "Hovering Orb", b =>
			{
				// Pivot at the middle of the orb: nothing holds it.
				b.Use(Surface.Glow);
				b.Ball(Vector3.zero, V(0.13f, 0.13f, 0.13f), 14);
				b.Mark(MarkKind.Magic, Vector3.zero, 1.2f);
			});
			list.Add(LightsPart.WizardLight, Facing.Metal, "Orb Ring", b =>
			{
				// A ring of runes to turn about an orb.
				b.Use(Surface.Gilded);
				b.Lathe(Vector3.zero, new[] { P(0.27f, -0.025f), P(0.29f, -0.03f), P(0.29f, 0.03f), P(0.27f, 0.025f), P(0.27f, -0.025f) }, 20);
				if (!b.Fine) return;
				b.Use(Surface.Glow);
				for (int i = 0; i < 12; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 30f, 0f));
					b.Box(-0.008f, -0.017f, 0.285f, 0.008f, 0.017f, 0.2925f);
					if ((i & 1) == 0) b.Box(-0.024f, 0.003f, 0.284f, 0.024f, 0.012f, 0.2915f);
					b.Pop();
				}
			});
			list.Add(LightsPart.WizardLight, Facing.Stone, "Rune Disc", b =>
			{
				// What it hovers over: a disc let into the floor, runes cut round its rim.
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0.42f, 0f), P(0.42f, 0.05f), P(0.38f, 0.08f), P(0f, 0.08f) }, 18);
				b.Use(Surface.Glow);
				b.Lathe(V(0f, 0.081f, 0f), new[] { P(0.31f, 0f), P(0.29f, 0.001f) }, 18);
				if (!b.Fine) return;
				for (int i = 0; i < 9; i++)
				{
					b.Push(V(0f, 0.081f, 0f), new Vector3(0f, i * 40f, 0f));
					b.Quad(V(-0.008f, 0f, 0.325f), V(-0.008f, 0f, 0.37f), V(0.008f, 0f, 0.37f), V(0.008f, 0f, 0.325f));
					b.Quad(V(-0.025f, 0f, 0.34f), V(-0.025f, 0f, 0.35f), V(0.025f, 0f, 0.35f), V(0.025f, 0f, 0.34f));
					b.Pop();
				}
			});

			list.Add(LightsPart.SpiritLamp, Facing.Any, "Spirit Bowl", b =>
			{
				// Ghost flames over a bronze bowl; they give no warmth.
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 0.9f, 0.22f);
				b.Use(Surface.Copper);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.3f, 0.01f), Round(i * 120f, 0.14f, 0.4f), Round(i * 120f, 0.24f, 0.78f) }, 0.02f, 5);
				b.Lathe(V(0f, 0.68f, 0f), new[] { P(0f, 0f), P(0.13f, 0.02f), P(0.28f, 0.14f), P(0.32f, 0.23f), P(0.28f, 0.22f), P(0f, 0.1f) }, 14);
				b.Use(Surface.Glow);
				for (int i = 0; i < (b.Middling ? 5 : 1); i++)
				{
					float r = i == 0 ? 0f : 0.15f, tall = i == 0 ? 0.62f : 0.32f + 0.05f * i;
					Vector3 foot = Round(i * 72f, r, 0.8f);
					b.Tube(new[] { foot, foot + Round(i * 72f, 0.04f, tall * 0.3f), foot + Round(i * 72f + 120f, 0.05f, tall * 0.65f), foot + Round(i * 72f + 200f, 0.03f, tall) }, i == 0 ? 0.1f : 0.055f, 6, new[] { 0.7f, 1f, 0.5f, 0.03f }, false);
				}
				b.Mark(MarkKind.Magic, V(0f, 1.1f, 0f), 1.4f);
			});
			list.Add(LightsPart.SpiritLamp, Facing.Crystal, "Wisps", b =>
			{
				// Three lost lights that keep each other company; the pivot is under them on the ground.
				b.Use(Surface.Glow);
				for (int i = 0; i < 3; i++)
				{
					Vector3 at = Round(i * 120f, 0.32f, 0.75f + 0.33f * i);
					float size = 0.075f - 0.013f * i;
					b.Ball(at, V(size, size, size), 9);
					if (b.Middling) b.Tube(new[] { at + V(0f, -size * 0.6f, 0f), at + Round(i * 120f + 100f, 0.07f, -0.16f), at + Round(i * 120f + 40f, 0.05f, -0.34f) }, size * 0.6f, 5, new[] { 1f, 0.5f, 0.05f }, false);
				}
				b.Mark(MarkKind.Magic, V(0f, 1f, 0f), 1.3f);
			});

			list.Add(LightsPart.SunLens, Facing.Any, "Sun Lens", b =>
			{
				// A lens in a ring drinks the day and gives it back after sunset.
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.12f, 0f), P(0.1f, 0.03f), P(0.03f, 0.06f), P(0.025f, 0.12f), P(0f, 0.12f) }, 10);
				b.Push(V(0f, 0.36f, 0f), new Vector3(90f - 18f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { P(0.225f, -0.025f), P(0.255f, -0.025f), P(0.255f, 0.025f), P(0.225f, 0.025f), P(0.225f, -0.025f) }, 20);
				b.Use(Swatch.Flame);
				b.Lathe(Vector3.zero, new[] { P(0f, -0.07f), P(0.13f, -0.045f), P(0.225f, 0f), P(0.13f, 0.045f), P(0f, 0.07f) }, 18, 0f, 360f, 60f);
				b.Pop();
				b.Use(Swatch.Brass);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(0f, 0.08f, 0f), V(k * 0.17f, 0.11f, 0f), V(k * 0.28f, 0.22f, 0f), V(k * 0.27f, 0.36f, 0f) }, 0.014f, 5);
				if (b.Fine) for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.28f, 0.36f, 0f), V(0.026f, 0.026f, 0.026f), 7);
				b.Mark(MarkKind.Magic, V(0f, 0.36f, 0.08f), 1.1f, new Color32(255, 200, 110, 255));
			});

			list.Add(LightsPart.Garland, Facing.Bamboo, "Lantern Garland Paper", b => Garland(b, true)).Joins = true;
			list.Add(LightsPart.Garland, Facing.Metal, "Lantern Garland Lamps", b => Garland(b, false)).Joins = true;

			list.Add(LightsPart.Weed, Facing.Any, "Post Weed", b =>
			{
				if (!b.Middling) return;
				b.Use(Swatch.Moss);
				b.Lathe(Vector3.zero, new[] { P(0.13f, 0f), P(0.14f, 0.12f), P(0.115f, 0.42f), P(0.09f, 0.6f), P(0.05f, 0.63f), P(0f, 0.635f) }, 7, 0f, 360f, 60f);
				b.Use(Swatch.Moss);
				for (int i = 0; i < (b.Fine ? 11 : 5); i++)
				{
					float a = i * 97f, top = b.Random.Between(0.7f, 1.9f), drop = b.Random.Between(0.25f, 0.6f);
					b.Tube(new[] { Round(a, 0.09f, top), Round(a + 14f, 0.115f, top - drop * 0.5f), Round(a - 8f, 0.13f, top - drop) }, 0.017f, 3, new[] { 1f, 0.9f, 0.15f });
				}
			});
		}

		/// <summary>A stalk, a cap, and gills that shine.</summary>
		private static void Mushroom(PieceBuilder b, Vector3 foot, float tall, float cap, bool ring)
		{
			Vector3 lean = Round(b.Random.Between(0f, 360f), tall * 0.08f), head = foot + lean + V(0f, tall - cap * 0.55f, 0f);
			b.Use(Swatch.Cream);
			b.Tube(new[] { foot, foot + lean * 0.2f + V(0f, tall * 0.3f, 0f), foot + lean * 0.75f + V(0f, tall * 0.65f, 0f), head + V(0f, cap * 0.1f, 0f) }, cap * 0.2f, 7, new[] { 1.5f, 1f, 0.85f, 1f }, false);
			if (ring && b.Fine) b.Lathe(foot + lean * 0.75f + V(0f, tall * 0.62f, 0f), new[] { P(cap * 0.32f, 0f), P(cap * 0.17f, cap * 0.12f) }, 9);
			b.Use(Surface.Paint);
			b.Lathe(head, new[] { P(cap, 0f), P(cap * 0.98f, cap * 0.12f), P(cap * 0.78f, cap * 0.38f), P(cap * 0.4f, cap * 0.55f), P(0f, cap * 0.6f) }, 12, 0f, 360f, 60f);
			b.Use(Surface.Glow);
			b.Lathe(head, new[] { P(cap * 0.16f, cap * 0.1f), P(cap * 0.985f, 0f) }, 12);
			if (!b.Fine || cap < 0.09f) return;
			for (int i = 0; i < 6; i++) b.Ball(head + Round(i * 60f + 20f, cap * 0.68f, cap * 0.44f), V(cap * 0.09f, cap * 0.05f, cap * 0.09f), 5);
		}

		/// <summary>A six-sided crystal from its root to its point.</summary>
		private static void Shard(PieceBuilder b, Vector3 from, Vector3 to, float radius)
		{
			Vector3 along = to - from;
			int sides = b.Middling ? 6 : 4;
			var outline = new Vector2[sides];
			for (int i = 0; i < sides; i++)
			{
				StructureMath.SinCos(360f * i / sides, out float s, out float c);
				outline[i] = P(s, c) * (radius * ((i & 1) == 0 ? 1f : 0.82f));
			}
			b.Sweep(new[] { from, from + along * 0.72f, to }, outline, V(0f, 0f, 1f), new[] { 0.85f, 1f, 0.02f }, true, 10f);
		}

		/// <summary>Four metres of line, its sag the same at both ends so the next length runs on.</summary>
		private static void Garland(PieceBuilder b, bool paper)
		{
			b.RopeLine(V(-2f, 0f, 0f), V(2f, 0f, 0f), 0.45f, 0.01f, 12);
			var colours = new[] { Swatch.Red, Swatch.Flame, Swatch.Green, Swatch.Flame, Swatch.Blue };
			for (int i = 0; i < 6; i++)
			{
				float t = (i + 0.5f) / 6f;
				Vector3 at = V(-2f + 4f * t, -1.8f * t * (1f - t), 0f);
				if (b.Fine)
				{
					b.Use(Surface.Rope);
					b.Tube(new[] { at, at + V(0f, -0.06f, 0f) }, 0.004f, 3);
				}
				if (paper)
				{
					b.Use(Swatch.Flame);
					b.Lathe(at + V(0f, -0.25f, 0f), new[] { P(0.045f, 0f), P(0.095f, 0.06f), P(0.095f, 0.13f), P(0.045f, 0.19f) }, 9, 0f, 360f, 60f);
					if (!b.Middling) continue;
					b.Use(colours[i % colours.Length]);
					b.Lathe(at + V(0f, -0.27f, 0f), new[] { P(0f, 0f), P(0.05f, 0.005f), P(0.055f, 0.03f), P(0f, 0.03f) }, 9);
					b.Lathe(at + V(0f, -0.075f, 0f), new[] { P(0f, 0f), P(0.055f, 0f), P(0.05f, 0.025f), P(0f, 0.03f) }, 9);
					if (b.Fine) Hoop(b, at + V(0f, -0.155f, 0f), 0.099f, 0.006f, 10);
				}
				else
				{
					b.Use(Swatch.Flame);
					b.Round(at + V(0f, -0.2f, 0f), at + V(0f, -0.09f, 0f), 0.035f, 0.045f, 6);
					if (!b.Middling) continue;
					b.Use(Swatch.Iron);
					b.Lathe(at + V(0f, -0.09f, 0f), new[] { P(0.065f, 0f), P(0.055f, 0.012f), P(0.012f, 0.045f), P(0f, 0.045f) }, 6);
					b.Lathe(at + V(0f, -0.22f, 0f), new[] { P(0f, 0f), P(0.045f, 0f), P(0.05f, 0.02f), P(0f, 0.022f) }, 6);
				}
			}
			b.Mark(MarkKind.Lantern, V(0f, -0.6f, 0f), 1.5f);
		}
	}
}
