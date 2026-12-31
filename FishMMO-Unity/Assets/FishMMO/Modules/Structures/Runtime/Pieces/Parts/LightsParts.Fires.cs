using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Torches, bowls and pits: open fire.</summary>
	internal static partial class LightsParts
	{
		private static void AddFires(List<BuiltinPiece> list)
		{
			// Torch heads go on a post's top or stand by themselves on a stake driven through a pillar.
			list.Add(LightsPart.TorchHead, Facing.Timber, "Pitch Torch", b =>
			{
				PitchHead(b);
				BigFlame(b, V(0f, 0.36f, 0f), 0.09f, 0.42f);
				b.Mark(MarkKind.Torch, V(0f, 0.58f, 0f), 1.2f);
			});
			list.Add(LightsPart.EmberTorch, Facing.Any, "Ember Torch", b =>
			{
				PitchHead(b);
				b.Mark(MarkKind.Torch, V(0f, 0.58f, 0f), 1.2f);
			});
			list.Add(LightsPart.TorchHead, Facing.Bamboo, "Cane Torch", b =>
			{
				// The cane is split and spread to hold a clay cup.
				b.Use(Surface.Bamboo);
				int laths = b.Fine ? 8 : b.Middling ? 5 : 3;
				for (int i = 0; i < laths; i++) b.Beam(Round(i * 360f / laths, 0.045f, -0.08f), Round(i * 360f / laths, 0.1f, 0.26f), 0.03f, 0.012f, Round(i * 360f / laths, 1f), 0.003f);
				b.Use(Surface.Rope);
				if (b.Middling) foreach (float y in new[] { -0.02f, 0.08f, 0.18f }) Hoop(b, V(0f, y, 0f), 0.062f + 0.13f * (y + 0.02f), 0.011f, 10);
				b.Use(Swatch.Clay);
				b.Lathe(V(0f, 0.12f, 0f), new[] { P(0f, 0f), P(0.05f, 0.01f), P(0.085f, 0.1f), P(0.1f, 0.15f), P(0.085f, 0.15f), P(0f, 0.12f) }, 10);
				BigFlame(b, V(0f, 0.25f, 0f), 0.065f, 0.34f);
				b.Mark(MarkKind.Torch, V(0f, 0.42f, 0f));
			});
			list.Add(LightsPart.TorchHead, Facing.Reed, "Candlenut Torch", b =>
			{
				// Oily kernels skewered on a leaf's midrib burn down one after the other.
				b.Use(Surface.Palm);
				b.Lathe(V(0f, -0.06f, 0f), new[] { P(0.04f, 0f), P(0.065f, 0.12f), P(0.05f, 0.2f), P(0.035f, 0.22f) }, 8, 0f, 360f, 50f);
				if (b.Fine) for (int i = 0; i < 5; i++) Leaf(b, Round(i * 72f, 0.05f, 0.02f), Round(i * 72f, 0.15f, 0.2f), 0.035f);
				b.Use(Swatch.Leather);
				int nuts = b.Fine ? 7 : 3;
				for (int k = 0; k < 3 && b.Middling; k++)
				{
					Vector3 lean = Round(k * 120f, 0.028f);
					b.Tube(new[] { lean + V(0f, 0.08f, 0f), lean * (0.8f + 0.2f * nuts) + V(0f, 0.15f + 0.27f * (nuts - 1f) / nuts, 0f) }, 0.007f, 3);
					for (int i = 0; i < nuts; i++) b.Ball(lean * (1f + 0.2f * i) + V(0f, 0.15f + i * 0.27f / nuts, 0f), V(0.027f, 0.15f / nuts, 0.027f), 6);
				}
				if (!b.Middling) b.Round(V(0f, 0.1f, 0f), V(0f, 0.42f, 0f), 0.05f, 0.05f, 5);
				BigFlame(b, V(0f, 0.38f, 0f), 0.05f, 0.3f);
				b.Mark(MarkKind.Torch, V(0f, 0.52f, 0f), 0.9f);
			});
			list.Add(LightsPart.TorchHead, Facing.Thatch, "Leaf Sheath Torch", b =>
			{
				b.Use(Surface.Palm);
				b.Lathe(V(0f, -0.1f, 0f), new[] { P(0.035f, 0f), P(0.075f, 0.16f), P(0.085f, 0.34f), P(0.05f, 0.45f), P(0f, 0.46f) }, 8, 0f, 360f, 50f);
				Lashing(b, V(0f, 0.02f, 0f), 0.066f, 0.05f);
				Lashing(b, V(0f, 0.17f, 0f), 0.085f, 0.05f);
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, 0.28f, 0f), new[] { P(0.082f, 0f), P(0.07f, 0.06f), P(0f, 0.1f) }, 7);
				BigFlame(b, V(0f, 0.33f, 0f), 0.065f, 0.36f);
				b.Mark(MarkKind.Torch, V(0f, 0.5f, 0f));
			});
			list.Add(LightsPart.TorchHead, Facing.Log, "Bark Torch", b =>
			{
				// Birch bark rolled tight and wedged in a split stake.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.02f, -0.12f, 0f), V(k * 0.055f, 0.14f, 0f), 0.035f, 0.06f, V(0f, 0f, 1f), 0.008f);
				Lashing(b, V(0f, -0.06f, 0f), 0.05f, 0.05f);
				b.Use(Swatch.FlowerWhite);
				b.Push(V(0f, 0.12f, 0f), new Vector3(0f, 0f, 76f));
				b.Round(V(-0.17f, 0f, 0f), V(0.19f, 0f, 0f), 0.05f, 0.056f, 9);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					for (int i = 0; i < 6; i++) b.Round(V(-0.14f + i * 0.045f, 0.03f, 0.035f), V(-0.13f + i * 0.045f, 0f, 0.054f), 0.004f, 0.004f, 3);
				}
				b.Pop();
				BigFlame(b, V(0.045f, 0.3f, 0f), 0.06f, 0.36f);
				b.Mark(MarkKind.Torch, V(0.045f, 0.48f, 0f));
			});
			list.Add(LightsPart.TorchHead, Facing.Metal, "Cresset", b =>
			{
				// A basket of iron straps round burning pine knots.
				Basket(b, 0.1f, 0.2f, 0.36f, b.Fine ? 8 : b.Middling ? 6 : 4, 3);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, -0.1f, 0f), new[] { P(0.055f, 0f), P(0.06f, 0.08f), P(0.1f, 0.105f), P(0f, 0.11f) }, 9);
				Fuel(b, V(0f, 0.12f, 0f), 0.13f, 0.16f);
				BigFlame(b, V(0f, 0.27f, 0f), 0.13f, 0.46f);
				b.Mark(MarkKind.Brazier, V(0f, 0.48f, 0f), 1f);
			});
			list.Add(LightsPart.TorchHead, Facing.Bone, "Splinter Fork", b =>
			{
				// An iron fork that grips resinous splinters.
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, -0.12f, 0f), V(0f, 0.04f, 0f) }, 0.022f, 6);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(0f, 0.02f, 0f), V(k * 0.1f, 0.06f, 0f), V(k * 0.11f, 0.19f, 0f), V(k * 0.05f, 0.25f, 0f) }, 0.012f, 5);
				b.Tube(new[] { V(0f, 0.02f, 0f), V(0f, 0.06f, 0.1f), V(0f, 0.19f, 0.11f), V(0f, 0.24f, 0.05f) }, 0.012f, 5);
				b.Use(Surface.Timber);
				for (int i = 0; i < (b.Fine ? 7 : 3); i++) b.Beam(Round(i * 51f, 0.03f, 0.05f), Round(i * 51f + 30f, 0.07f, 0.42f), 0.02f, 0.016f, V(0f, 0f, 1f), 0.004f);
				BigFlame(b, V(0f, 0.36f, 0f), 0.07f, 0.4f);
				b.Mark(MarkKind.Torch, V(0f, 0.55f, 0f), 1.1f);
			});

			list.Add(LightsPart.WallTorch, Facing.Any, "Ring Torch", b =>
			{
				// Two iron rings on a plate, the torch dropped through them.
				b.Use(Surface.Metal);
				b.Box(-0.055f, -0.26f, 0f, 0.055f, 0.14f, 0.02f, 0.008f, 1, Faces.Back);
				foreach (float y in new[] { -0.17f, 0.05f })
				{
					float z = 0.13f + (y + 0.17f) * 0.14f;
					b.Beam(V(0f, y, 0.01f), V(0f, y, z - 0.035f), 0.02f, 0.02f, up, 0.003f);
					Hoop(b, V(0f, y, z), 0.045f, 0.01f, 10);
				}
				if (b.Fine) foreach (float y in new[] { -0.22f, 0.1f }) b.Ball(V(0f, y, 0.022f), V(0.014f, 0.014f, 0.01f), 6);
				b.Use(Surface.Timber);
				b.Round(V(0f, -0.4f, 0.1f), V(0f, 0.22f, 0.187f), 0.024f, 0.034f, 7);
				b.Use(Swatch.Sack);
				b.Round(V(0f, 0.19f, 0.183f), V(0f, 0.36f, 0.207f), 0.05f, 0.056f, 8);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					for (int i = 0; i < 3; i++) Hoop(b, V(0f, 0.23f + 0.05f * i, 0.189f + 0.007f * i), 0.053f, 0.01f, 9);
				}
				BigFlame(b, V(0f, 0.34f, 0.205f), 0.06f, 0.32f);
				b.Mark(MarkKind.Torch, V(0f, 0.5f, 0.22f));
			});
			list.Add(LightsPart.WallTorch, Facing.Log, "Wedged Splinter", b =>
			{
				// Heartwood split off a pine and wedged in a crack: no iron at all.
				b.Use(Swatch.Soot);
				if (b.Middling) b.Extrude(new[] { P(-0.02f, -0.16f), P(0.03f, -0.1f), P(0.015f, 0.02f), P(0.04f, 0.13f), P(0f, 0.08f), P(-0.02f, 0f) }, 0f, 0.006f, 0f, -1, false);
				b.Use(Surface.Timber);
				b.Beam(V(0f, -0.08f, -0.03f), V(0f, 0.2f, 0.3f), 0.045f, 0.03f, V(0f, 1f, -1f), 0.008f);
				if (b.Middling) b.Beam(V(0.03f, -0.07f, -0.02f), V(0.02f, 0.15f, 0.26f), 0.03f, 0.022f, V(0f, 1f, -1f), 0.006f);
				BigFlame(b, V(0f, 0.18f, 0.29f), 0.045f, 0.27f);
				b.Mark(MarkKind.Torch, V(0f, 0.32f, 0.3f), 0.9f);
			});
			list.Add(LightsPart.WallTorch, Facing.Marble, "Gilded Torch", b =>
			{
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 0f, 0f), new[] { P(0f, -0.24f), P(0.05f, -0.16f), P(0.07f, 0f), P(0.05f, 0.12f), P(0f, 0.18f) }, 9, -90f, 90f, 60f);
				b.Tube(new[] { V(0f, -0.08f, 0.05f), V(0f, -0.13f, 0.12f), V(0f, -0.04f, 0.18f) }, 0.014f, 5);
				b.Lathe(V(0f, -0.3f, 0.18f), new[] { P(0f, 0f), P(0.018f, 0.03f), P(0.022f, 0.3f), P(0.04f, 0.36f), P(0.03f, 0.39f), P(0.075f, 0.48f), P(0.09f, 0.52f), P(0.075f, 0.52f), P(0f, 0.47f) }, 10);
				BigFlame(b, V(0f, 0.2f, 0.18f), 0.06f, 0.3f);
				b.Mark(MarkKind.Torch, V(0f, 0.36f, 0.18f));
			});

			list.Add(LightsPart.FireBowl, Facing.Metal, "Iron Fire Bowl", b =>
			{
				// Three legs that end in claws.
				b.SolidBetween(-0.34f, 0f, -0.34f, 0.34f, 1f, 0.34f);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, 0.66f, 0f), new[] { P(0f, 0f), P(0.16f, 0.03f), P(0.34f, 0.17f), P(0.42f, 0.32f), P(0.46f, 0.34f), P(0.44f, 0.37f), P(0.39f, 0.34f), P(0.3f, 0.2f), P(0f, 0.14f) }, 16);
				for (int i = 0; i < 3; i++)
				{
					float a = i * 120f + 60f;
					var way = new[] { Round(a, 0.5f, 0.015f), Round(a, 0.42f, 0.07f), Round(a, 0.27f, 0.42f), Round(a, 0.37f, 0.84f) };
					b.Tube(b.Fine ? Smooth(way, 3) : new List<Vector3>(way), 0.026f, 6);
					if (b.Fine) b.Ball(Round(a, 0.4f, 0.92f), V(0.035f, 0.035f, 0.035f), 7);
				}
				if (b.Middling) Hoop(b, V(0f, 0.36f, 0f), 0.285f, 0.014f);
				Fuel(b, V(0f, 0.86f, 0f), 0.3f, 0.12f);
				BigFlame(b, V(0f, 0.92f, 0f), 0.24f, 0.6f);
				b.Mark(MarkKind.Brazier, V(0f, 1.2f, 0f), 1.2f);
			});
			list.Add(LightsPart.FireBowl, Facing.Stone, "Stone Fire Bowl", b =>
			{
				b.SolidBetween(-0.32f, 0f, -0.32f, 0.32f, 1f, 0.32f);
				b.Use(Surface.Carved);
				b.Box(-0.3f, 0f, -0.3f, 0.3f, 0.12f, 0.3f, 0.025f, -1, Faces.Bottom);
				b.Lathe(V(0f, 0.12f, 0f), new[] { P(0.22f, 0f), P(0.17f, 0.06f), P(0.14f, 0.32f), P(0.18f, 0.42f), P(0.2f, 0.45f), P(0.4f, 0.66f), P(0.47f, 0.82f), P(0.47f, 0.88f), P(0.39f, 0.88f), P(0.32f, 0.74f), P(0f, 0.7f) }, 14, 0f, 360f, 35f);
				if (b.Fine) for (int i = 0; i < 8; i++) b.Beam(Round(i * 45f, 0.24f, 0.62f), Round(i * 45f, 0.465f, 0.93f), 0.05f, 0.03f, Round(i * 45f, 1f), 0.01f);
				Fuel(b, V(0f, 0.86f, 0f), 0.3f, 0.12f);
				BigFlame(b, V(0f, 0.93f, 0f), 0.24f, 0.6f);
				b.Mark(MarkKind.Brazier, V(0f, 1.22f, 0f), 1.2f);
			});
			list.Add(LightsPart.FireBowl, Facing.Adobe, "Clay Fire Bowl", b =>
			{
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 0.8f, 0.3f);
				b.Use(Surface.Adobe);
				b.Lathe(Vector3.zero, new[] { P(0.3f, 0f), P(0.26f, 0.08f), P(0.17f, 0.28f), P(0.2f, 0.4f), P(0.4f, 0.62f), P(0.46f, 0.76f), P(0.44f, 0.8f), P(0.38f, 0.77f), P(0.3f, 0.65f), P(0f, 0.6f) }, 14, 0f, 360f, 60f);
				if (b.Fine)
				{
					b.Use(Surface.Paint);
					b.Lathe(V(0f, 0.69f, 0f), new[] { P(0.428f, -0.02f), P(0.45f, 0.02f), P(0.462f, 0.05f), P(0.452f, 0.055f) }, 14);
				}
				Fuel(b, V(0f, 0.74f, 0f), 0.28f, 0.1f);
				BigFlame(b, V(0f, 0.8f, 0f), 0.22f, 0.52f);
				b.Mark(MarkKind.Fire, V(0f, 1.05f, 0f), 0.9f);
			});
			list.Add(LightsPart.FireBowl, Facing.Marble, "Tall Fire Dish", b =>
			{
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 1.5f, 0.22f);
				b.Use(Surface.Marble);
				b.Lathe(Vector3.zero, new[] { P(0.27f, 0f), P(0.27f, 0.07f), P(0.17f, 0.12f), P(0.08f, 0.3f), P(0.065f, 0.9f), P(0.11f, 1.05f), P(0.08f, 1.1f), P(0.1f, 1.16f) }, 12, 0f, 360f, 35f);
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 1.14f, 0f), new[] { P(0.08f, 0f), P(0.2f, 0.06f), P(0.36f, 0.2f), P(0.4f, 0.27f), P(0.37f, 0.27f), P(0f, 0.14f) }, 14);
				Fuel(b, V(0f, 1.32f, 0f), 0.24f, 0.08f);
				BigFlame(b, V(0f, 1.37f, 0f), 0.2f, 0.55f);
				b.Mark(MarkKind.Brazier, V(0f, 1.62f, 0f), 1.1f);
			});
			list.Add(LightsPart.FireBowl, Facing.Bone, "Ribbed Fire Bowl", b =>
			{
				b.SolidBetween(-0.32f, 0f, -0.32f, 0.32f, 1f, 0.32f);
				b.Use(Surface.Bone);
				int ribs = b.Fine ? 8 : 5;
				for (int i = 0; i < ribs; i++)
				{
					float a = i * 360f / ribs;
					b.Tube(new[] { Round(a, 0.34f, 0f), Round(a, 0.15f, 0.3f), Round(a, 0.2f, 0.62f), Round(a, 0.44f, 0.88f), Round(a, 0.4f, 1.12f), Round(a, 0.3f, 1.22f) }, 0.036f, 5, new[] { 1.1f, 1f, 1f, 0.95f, 0.6f, 0.12f });
				}
				if (b.Fine) for (int i = 0; i < 3; i++) b.Ball(Round(i * 120f + 20f, 0.2f, 0.09f), V(0.085f, 0.09f, 0.1f), 9);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, 0.6f, 0f), new[] { P(0f, 0f), P(0.17f, 0.03f), P(0.34f, 0.22f), P(0.37f, 0.3f), P(0.33f, 0.29f), P(0f, 0.16f) }, 12);
				Fuel(b, V(0f, 0.82f, 0f), 0.26f, 0.1f);
				BigFlame(b, V(0f, 0.88f, 0f), 0.22f, 0.6f);
				b.Mark(MarkKind.Brazier, V(0f, 1.15f, 0f), 1.2f);
			});

			list.Add(LightsPart.HearthBowl, Facing.Any, "Hearth Bowl", b =>
			{
				// Cut from one soft stone, a zigzag round its belly.
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, 0.3f, 0.28f);
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0.2f, 0f), P(0.22f, 0.04f), P(0.3f, 0.1f), P(0.37f, 0.22f), P(0.38f, 0.31f), P(0.36f, 0.33f), P(0.31f, 0.31f), P(0.25f, 0.2f), P(0f, 0.17f) }, 15, 0f, 360f, 40f);
				if (b.Fine) for (int i = 0; i < 16; i++) b.Beam(Round(i * 22.5f, 0.345f, 0.14f), Round((i + 0.5f) * 22.5f, 0.385f, 0.25f), 0.02f, 0.014f, Round(i * 22.5f, 1f), 0.004f);
				Fuel(b, V(0f, 0.25f, 0f), 0.23f, 0.09f);
				BigFlame(b, V(0f, 0.29f, 0f), 0.18f, 0.48f);
				b.Mark(MarkKind.Fire, V(0f, 0.55f, 0f), 1f);
			});

			list.Add(LightsPart.FireBasket, Facing.Any, "Fire Basket", b =>
			{
				CoalBasket(b);
				BigFlame(b, V(0f, 0.78f, 0f), 0.26f, 0.72f);
				b.Mark(MarkKind.Brazier, V(0f, 1.15f, 0f), 1.4f);
			});
			list.Add(LightsPart.EmberBasket, Facing.Any, "Ember Basket", b =>
			{
				CoalBasket(b);
				b.Mark(MarkKind.Brazier, V(0f, 1.15f, 0f), 1.4f);
			});

			list.Add(LightsPart.FirePit, Facing.Any, "Fire Ring", b =>
			{
				b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 0.3f, 0.55f);
				b.Use(Surface.Rock);
				int stones = b.Fine ? 13 : 8;
				for (int i = 0; i < stones; i++) b.Boulder(Round(i * 360f / stones + b.Random.Between(-5f, 5f), 0.68f, 0.09f), V(0.17f, 0.15f, 0.15f) * b.Random.Between(0.75f, 1.2f), 0.32f, 3);
				Hearthbed(b, 0.62f);
				b.Mark(MarkKind.Fire, V(0f, 0.45f, 0f), 1.1f);
			});
			list.Add(LightsPart.FirePit, Facing.Stone, "Fire Pit Kerbed", b =>
			{
				// Cut kerbstones round a pit, black inside.
				b.SolidBetween(-0.7f, 0f, -0.7f, 0.7f, 0.34f, 0.7f);
				int stones = b.Middling ? 10 : 6;
				b.Use(Surface.Carved);
				for (int i = 0; i < stones; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 360f / stones, 0f));
					float half = 0.86f * (float)Math.Tan(Math.PI / stones) - 0.008f, inner = 0.6f * (float)Math.Tan(Math.PI / stones) - 0.008f, tall = 0.34f + b.Random.Between(-0.015f, 0.015f);
					b.Hexa(new[] { V(-inner, 0f, 0.6f), V(inner, 0f, 0.6f), V(-inner, tall, 0.62f), V(inner, tall, 0.62f), V(-half, 0f, 0.88f), V(half, 0f, 0.88f), V(-half, tall - 0.02f, 0.85f), V(half, tall - 0.02f, 0.85f) }, 0.025f);
					b.Pop();
				}
				b.Push(V(0f, 0.08f, 0f));
				Hearthbed(b, 0.6f);
				b.Pop();
				b.Mark(MarkKind.Fire, V(0f, 0.55f, 0f), 1.3f);
			});
			list.Add(LightsPart.FirePit, Facing.Metal, "Fire Dish", b =>
			{
				b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 0.36f, 0.55f);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, 0.12f, 0f), new[] { P(0f, 0f), P(0.4f, 0.05f), P(0.7f, 0.22f), P(0.74f, 0.23f), P(0.74f, 0.255f), P(0.68f, 0.25f), P(0f, 0.08f) }, 18);
				for (int i = 0; i < 4; i++) b.Tube(new[] { Round(i * 90f + 45f, 0.62f), Round(i * 90f + 45f, 0.46f, 0.2f) }, 0.03f, 5);
				if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.73f, 0.35f, -0.1f), V(k * 0.86f, 0.36f, -0.07f), V(k * 0.86f, 0.36f, 0.07f), V(k * 0.73f, 0.35f, 0.1f) }, 0.018f, 5);
				b.Push(V(0f, 0.18f, 0f));
				Hearthbed(b, 0.5f);
				b.Pop();
				b.Mark(MarkKind.Fire, V(0f, 0.6f, 0f), 1.2f);
			});
			list.Add(LightsPart.FirePit, Facing.Thatch, "Wart Fire", b =>
			{
				// A hill beacon: turf walls on a low cairn round a great fire.
				b.SolidBetween(-1f, 0f, -1f, 1f, 0.95f, 1f);
				Cairn(b, 1.35f, 1.15f, 0f, 0.42f);
				b.Use(Surface.Earth);
				b.Lathe(V(0f, 0.4f, 0f), new[] { P(1.12f, 0f), P(1.08f, 0.34f), P(1.0f, 0.5f), P(0.86f, 0.53f), P(0.78f, 0.45f), P(0.72f, 0.05f), P(0f, 0.02f) }, 16, 0f, 360f, 60f);
				b.Use(Surface.Moss);
				b.Lathe(V(0f, 0.4f, 0f), new[] { P(1.1f, 0.3f), P(1.03f, 0.5f), P(0.9f, 0.565f), P(0.77f, 0.47f) }, 16, 0f, 360f, 60f);
				if (b.Fine) for (int i = 0; i < 12; i++) b.Boulder(Round(i * 30f + b.Random.Between(-9f, 9f), 1f, 0.9f), V(0.15f, 0.07f, 0.13f), 0.4f, 3);
				b.Push(V(0f, 0.44f, 0f), default, V(1.25f, 1.5f, 1.25f));
				Hearthbed(b, 0.55f);
				b.Pop();
				b.Mark(MarkKind.Fire, V(0f, 1.15f, 0f), 2f);
				b.Mark(MarkKind.Smoke, V(0f, 2.1f, 0f), 1.4f);
			});

			list.Add(LightsPart.TrayFire, Facing.Any, "Tray Fire", b =>
			{
				// A painted clay tray on a turned tripod: a hearth to carry from room to room.
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 0.55f, 0.3f);
				b.Use(Surface.Timber);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.38f), Round(i * 120f, 0.14f, 0.26f), Round(i * 120f + 180f, 0.2f, 0.5f) }, 0.024f, 6);
				Lashing(b, V(0f, 0.31f, 0f), 0.07f, 0.06f);
				b.Use(Swatch.Clay);
				b.Lathe(V(0f, 0.45f, 0f), new[] { P(0f, 0f), P(0.28f, 0.03f), P(0.4f, 0.1f), P(0.43f, 0.14f), P(0.4f, 0.145f), P(0f, 0.08f) }, 16);
				if (b.Fine)
				{
					b.Use(Swatch.Cream);
					for (int i = 0; i < 12; i++)
					{
						b.Push(V(0f, 0.45f, 0f), new Vector3(0f, i * 30f, 0f));
						b.Quad(V(-0.04f, 0.138f, 0.33f), V(0f, 0.147f, 0.388f), V(0.04f, 0.138f, 0.33f), V(0f, 0.128f, 0.27f));
						b.Pop();
					}
				}
				Fuel(b, V(0f, 0.57f, 0f), 0.24f, 0.08f);
				BigFlame(b, V(0f, 0.6f, 0f), 0.17f, 0.42f);
				b.Mark(MarkKind.Fire, V(0f, 0.8f, 0f), 0.8f);
			});

			list.Add(LightsPart.Kokeul, Facing.Any, "Kokeul Corner", b =>
			{
				// A fire for light, not for warmth: a clay niche on the wall with a flue up through it.
				b.Use(Surface.Adobe);
				b.Push(V(0f, 0f, 0.19f));
				b.ArchedWall(-0.3f, 0.3f, 0.52f, 0.2f, 0.14f, 0.2f, -0.18f, 0.13f, false, 9);
				b.Pop();
				b.Lathe(V(0f, 0f, 0f), new[] { P(0f, -0.4f), P(0.09f, -0.34f), P(0.27f, -0.07f), P(0.35f, -0.03f), P(0.35f, 0.01f), P(0f, 0.01f) }, 12, -90f, 90f, 60f);
				b.Box(-0.31f, 0.5f, 0f, 0.31f, 0.545f, 0.335f, 0.012f, 0, Faces.Back);
				b.Lathe(V(0f, 0.54f, 0f), new[] { P(0.3f, 0f), P(0.29f, 0.12f), P(0.16f, 0.4f), P(0.13f, 0.95f), P(0f, 0.97f) }, 10, -90f, 90f, 60f);
				b.Box(-0.3f, 0f, 0f, -0.24f, 0.52f, 0.31f, 0f, -1, Faces.Back | Faces.Ends | Faces.Right);
				b.Box(0.24f, 0f, 0f, 0.3f, 0.52f, 0.31f, 0f, -1, Faces.Back | Faces.Ends | Faces.Left);
				b.Use(Swatch.Soot);
				b.Quad(V(0.21f, 0f, 0.02f), V(0.21f, 0.35f, 0.02f), V(-0.21f, 0.35f, 0.02f), V(-0.21f, 0f, 0.02f));
				b.Quad(V(-0.2f, 0.012f, 0.02f), V(-0.2f, 0.012f, 0.3f), V(0.2f, 0.012f, 0.3f), V(0.2f, 0.012f, 0.02f));
				Fuel(b, V(0f, 0.05f, 0.17f), 0.12f, 0.05f);
				BigFlame(b, V(0f, 0.06f, 0.17f), 0.08f, 0.24f);
				b.Mark(MarkKind.Fire, V(0f, 0.18f, 0.2f), 0.6f);
			});
			list.Add(LightsPart.Kokeul, Facing.Adobe, "Kokeul Pillar", b =>
			{
				b.SolidBetween(-0.32f, 0f, -0.3f, 0.32f, 1.7f, 0.3f);
				b.Use(Surface.Adobe);
				b.Lathe(Vector3.zero, new[] { P(0.4f, 0f), P(0.36f, 0.12f), P(0.33f, 0.72f), P(0f, 0.74f) }, 12, 0f, 360f, 60f);
				b.Lathe(Vector3.zero, new[] { P(0.33f, 0.72f), P(0.325f, 1.12f) }, 10, 42f, 318f, 60f);
				b.Lathe(Vector3.zero, new[] { P(0.24f, 1.12f), P(0.24f, 0.72f) }, 10, 42f, 318f, 60f);
				Jamb(b, Vector3.zero, 42f, new[] { P(0.33f, 0.72f), P(0.325f, 1.12f) }, new[] { P(0.24f, 0.72f), P(0.24f, 1.12f) }, true);
				Jamb(b, Vector3.zero, 318f, new[] { P(0.33f, 0.72f), P(0.325f, 1.12f) }, new[] { P(0.24f, 0.72f), P(0.24f, 1.12f) }, false);
				b.Lathe(Vector3.zero, new[] { P(0f, 1.12f), P(0.37f, 1.11f), P(0.36f, 1.2f), P(0.2f, 1.42f), P(0.15f, 1.7f), P(0.09f, 1.7f), P(0.08f, 1.6f), P(0f, 1.6f) }, 12, 0f, 360f, 60f);
				b.Use(Swatch.Soot);
				b.Lathe(Vector3.zero, new[] { P(0.235f, 1.1f), P(0.235f, 0.76f) }, 8, 60f, 300f, 60f);
				Fuel(b, V(0f, 0.78f, 0.02f), 0.13f, 0.05f);
				BigFlame(b, V(0f, 0.79f, 0.02f), 0.09f, 0.26f);
				b.Mark(MarkKind.Fire, V(0f, 0.93f, 0.08f), 0.7f);
				b.Mark(MarkKind.Smoke, V(0f, 1.75f, 0f), 0.4f);
			});

			list.Add(LightsPart.LampPillar, Facing.Any, "Tiered Lamp Pillar", b =>
			{
				// A shaft with ring over ring of stone brackets, a lamp in every one.
				b.SolidBetween(-0.42f, 0f, -0.42f, 0.42f, 0.4f, 0.42f);
				b.SolidBetween(-0.2f, 0.4f, -0.2f, 0.2f, 4f, 0.2f);
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0.55f, 0f), P(0.55f, 0.16f), P(0.44f, 0.2f), P(0.46f, 0.3f), P(0.3f, 0.42f), P(0.22f, 0.46f), P(0.2f, 3.9f), P(0.27f, 3.98f), P(0.27f, 4.06f), P(0.12f, 4.16f), P(0.16f, 4.28f), P(0.05f, 4.46f), P(0f, 4.6f) }, 12, 0f, 360f, 35f);
				int tiers = b.Middling ? 6 : 3;
				for (int t = 0; t < tiers; t++)
				{
					float y = 1.05f + 2.6f * t / (tiers - 1f), reach = 0.62f - 0.045f * t;
					b.Use(Surface.Carved);
					b.Lathe(V(0f, y - 0.1f, 0f), new[] { P(0.2f, 0f), P(0.27f, 0.05f), P(0.27f, 0.09f), P(0.2f, 0.1f) }, 12);
					int arms = b.Fine ? 8 : b.Middling ? 6 : 4;
					for (int i = 0; i < arms; i++)
					{
						float a = i * 360f / arms + (t & 1) * 180f / arms;
						b.Use(Surface.Carved);
						b.Tube(new[] { Round(a, 0.18f, y - 0.12f), Round(a, reach * 0.7f, y - 0.1f), Round(a, reach, y) }, 0.032f, 5, new[] { 1.3f, 1f, 0.8f }, false);
						b.Lathe(Round(a, reach, y - 0.01f), new[] { P(0f, 0f), P(0.05f, 0.01f), P(0.075f, 0.04f), P(0f, 0.03f) }, 7);
						if (b.Fine)
						{
							b.Use(Swatch.Flame);
							b.Lathe(Round(a, reach, y + 0.03f), new[] { P(0.016f, 0f), P(0.018f, 0.025f), P(0f, 0.085f) }, 4);
						}
					}
				}
				b.Mark(MarkKind.Lantern, V(0f, 1.4f, 0.55f), 1.1f);
				b.Mark(MarkKind.Lantern, V(0f, 2.7f, -0.5f), 1.1f);
			});

			list.Add(LightsPart.Hearthwarden, Facing.Any, "Hearthwarden", b =>
			{
				// A squat stone keeper of the fire, hands on its knees, the bowl borne on its head.
				b.SolidBetween(-0.45f, 0f, -0.42f, 0.45f, 1.2f, 0.42f);
				b.Use(Surface.Rock);
				b.Box(-0.52f, 0f, -0.45f, 0.52f, 0.16f, 0.5f, 0.03f, -1, Faces.Bottom);
				var middle = new[] { V(0f, 0.16f, -0.05f), V(0f, 0.3f, -0.04f), V(0f, 0.62f, -0.02f), V(0f, 0.86f, -0.02f), V(0f, 0.95f, 0f) };
				b.Body(middle, new[] { P(0.36f, 0.27f), P(0.39f, 0.29f), P(0.33f, 0.24f), P(0.27f, 0.18f), P(0.12f, 0.11f) }, 12);
				b.Ball(V(0f, 1.05f, 0.03f), V(0.19f, 0.17f, 0.18f), 12);
				for (int k = -1; k <= 1; k += 2)
				{
					// Knees drawn up, arms down over them.
					b.Limb(new[] { V(k * 0.18f, 0.28f, 0.05f), V(k * 0.33f, 0.52f, 0.28f), V(k * 0.24f, 0.2f, 0.36f) }, new[] { 0.14f, 0.115f, 0.08f });
					b.Limb(new[] { V(k * 0.28f, 0.82f, -0.02f), V(k * 0.44f, 0.6f, 0.06f), V(k * 0.33f, 0.54f, 0.32f) }, new[] { 0.095f, 0.075f, 0.06f });
					b.Ball(V(k * 0.23f, 0.2f, 0.42f), V(0.08f, 0.055f, 0.1f), 7);
				}
				if (b.Middling)
				{
					b.Hexa(new[] { V(-0.035f, 1f, 0.17f), V(0.035f, 1f, 0.17f), V(-0.018f, 1.1f, 0.16f), V(0.018f, 1.1f, 0.16f), V(-0.03f, 1.01f, 0.25f), V(0.03f, 1.01f, 0.25f), V(-0.014f, 1.09f, 0.205f), V(0.014f, 1.09f, 0.205f) }, 0.008f);
					b.Box(-0.12f, 1.1f, 0.15f, 0.12f, 1.135f, 0.215f, 0.012f);
					b.Use(Swatch.Soot);
					for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.07f, 1.07f, 0.185f), V(0.026f, 0.016f, 0.02f), 6);
					b.Box(-0.06f, 0.945f, 0.17f, 0.06f, 0.96f, 0.198f, 0.004f);
					b.Use(Surface.Rock);
				}
				b.Lathe(V(0f, 1.18f, 0.01f), new[] { P(0.13f, 0f), P(0.24f, 0.05f), P(0.4f, 0.2f), P(0.41f, 0.26f), P(0.35f, 0.26f), P(0.28f, 0.16f), P(0f, 0.13f) }, 12, 0f, 360f, 40f);
				Fuel(b, V(0f, 1.36f, 0.01f), 0.26f, 0.08f);
				BigFlame(b, V(0f, 1.4f, 0.01f), 0.2f, 0.5f);
				b.Mark(MarkKind.Fire, V(0f, 1.65f, 0.01f), 1f);
			});
		}

		/// <summary>An iron basket on four feet, heaped with burning wood.</summary>
		private static void CoalBasket(PieceBuilder b)
		{
			b.SolidBetween(-0.32f, 0f, -0.32f, 0.32f, 1f, 0.32f);
			b.Push(V(0f, 0.34f, 0f));
			Basket(b, 0.24f, 0.38f, 0.62f, b.Fine ? 12 : b.Middling ? 8 : 5, 3);
			b.Pop();
			b.Use(Surface.Metal);
			b.Lathe(V(0f, 0.31f, 0f), new[] { P(0f, 0f), P(0.26f, 0f), P(0.27f, 0.03f), P(0f, 0.035f) }, 12);
			for (int i = 0; i < 4; i++) b.Tube(new[] { Round(i * 90f + 45f, 0.34f), Round(i * 90f + 45f, 0.25f, 0.33f) }, 0.024f, 5);
			Fuel(b, V(0f, 0.52f, 0f), 0.27f, 0.3f);
		}

		/// <summary>A stick with sacking tied round its head, soaked in pitch.</summary>
		private static void PitchHead(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(0f, -0.05f, 0f), V(0f, 0.26f, 0f), 0.05f, 0.06f, 8);
			b.Use(Swatch.Sack);
			b.Lathe(V(0f, 0.2f, 0f), new[] { P(0.055f, 0f), P(0.09f, 0.04f), P(0.095f, 0.15f), P(0.07f, 0.22f), P(0f, 0.23f) }, 9, 0f, 360f, 60f);
			if (!b.Fine) return;
			b.Use(Swatch.Soot);
			for (int i = 0; i < 4; i++) Hoop(b, V(0f, 0.25f + 0.045f * i, 0f), 0.094f, 0.013f, 10);
		}

		/// <summary>Several tongues of fire that lean on one another.</summary>
		private static void BigFlame(PieceBuilder b, Vector3 at, float radius, float height)
		{
			if (!b.Middling)
			{
				b.Use(Swatch.Flame);
				b.Lathe(at, new[] { P(radius, 0f), P(radius * 0.8f, height * 0.4f), P(0f, height) }, 8);
				return;
			}
			int tongues = b.Fine ? 5 : 3;
			for (int i = 0; i < tongues; i++)
			{
				float a = i * 360f / tongues + b.Random.Between(-20f, 20f), high = height * (i == 0 ? 1f : b.Random.Between(0.55f, 0.85f)), wide = radius * (i == 0 ? 0.62f : 0.42f);
				Vector3 foot = at + Round(a, i == 0 ? 0f : radius * 0.5f), tip = foot + Round(a + 90f, radius * 0.35f, high);
				Vector3 belly = foot + Round(a, radius * 0.12f, high * 0.35f);
				b.Use(i % 3 == 1 ? Swatch.Ember : Swatch.Flame);
				b.Tube(new[] { foot, belly, Vector3.Lerp(belly, tip, 0.55f), tip }, wide, 6, new[] { 0.7f, 1f, 0.55f, 0.03f }, false);
			}
		}

		/// <summary>Split wood and coals heaped in a bowl.</summary>
		private static void Fuel(PieceBuilder b, Vector3 at, float radius, float deep)
		{
			if (!b.Middling) return;
			int coals = b.Fine ? 9 : 4;
			for (int i = 0; i < coals; i++)
			{
				b.Use(i % 3 == 0 ? Swatch.Soot : Swatch.Ember);
				float size = radius * b.Random.Between(0.18f, 0.3f);
				b.Push(at + Round(i * 360f / coals, radius * b.Random.Between(0.3f, 0.85f), b.Random.Between(-0.02f, 0.01f)), new Vector3(b.Random.Between(0f, 80f), b.Random.Between(0f, 90f), 0f));
				b.Box(-size, -size * 0.8f, -size, size, size * 0.8f, size, size * 0.3f);
				b.Pop();
			}
			b.Use(Surface.Log);
			int logs = b.Fine ? 4 : 2;
			for (int i = 0; i < logs; i++)
			{
				float a = i * 180f / logs + b.Random.Between(-15f, 15f);
				b.Round(at + Round(a, radius * 0.85f, 0.01f), at + Round(a + 180f, radius * 0.65f, deep), radius * 0.16f, radius * 0.13f, 6);
			}
		}

		/// <summary>Embers on ash, logs leaned together and a fire on them, from the ground up.</summary>
		private static void Hearthbed(PieceBuilder b, float radius)
		{
			b.Use(Swatch.Soot);
			b.Lathe(Vector3.zero, new[] { P(radius, 0.01f), P(radius * 0.7f, 0.04f), P(0f, 0.07f) }, 12, 0f, 360f, 60f);
			b.Use(Swatch.Ember);
			for (int i = 0; i < (b.Fine ? 10 : 4); i++) b.Boulder(Round(i * 36f * (b.Fine ? 1f : 2.5f), radius * b.Random.Between(0.2f, 0.55f), 0.06f), V(0.07f, 0.05f, 0.06f) * b.Random.Between(0.7f, 1.2f), 0.3f, 2);
			if (b.Middling)
			{
				b.Use(Surface.Log);
				int logs = b.Fine ? 6 : 4;
				for (int i = 0; i < logs; i++)
				{
					float a = i * 360f / logs + b.Random.Between(-12f, 12f);
					b.Round(Round(a, radius * 0.78f, 0.06f), Round(a + 175f, radius * 0.1f, 0.42f), 0.07f, 0.05f, 7);
				}
			}
			BigFlame(b, V(0f, 0.12f, 0f), radius * 0.45f, 0.75f);
		}

		/// <summary>An open basket of flat iron straps, wider at the top.</summary>
		private static void Basket(PieceBuilder b, float foot, float head, float tall, int straps, int hoops)
		{
			b.Use(Surface.Metal);
			for (int i = 0; i < straps; i++)
			{
				float a = i * 360f / straps;
				b.Beam(Round(a, foot, 0f), Round(a, head, tall), 0.026f, 0.011f, Round(a, 1f), 0.003f);
				if (b.Fine) b.Beam(Round(a, head, tall - 0.005f), Round(a, head * 1.12f, tall + 0.055f), 0.022f, 0.01f, Round(a, 1f), 0.003f);
			}
			for (int i = 0; i < (b.Middling ? hoops : 1); i++)
			{
				float t = b.Middling ? (i + 0.6f) / hoops : 0.9f;
				Hoop(b, V(0f, tall * t, 0f), foot + (head - foot) * t + 0.006f, 0.012f, 14);
			}
		}
	}
}
