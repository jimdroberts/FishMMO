using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Hearths, furnaces, kilns, ovens and pots.</summary>
	internal static partial class WorksParts
	{
		/// <summary>The dark of a fire hole with coals in it, in the frame of its arch: 0 is the middle of the sill, out is +z.</summary>
		private static void Mouth(PieceBuilder b, float half, float tall, float deep, bool lit = true)
		{
			b.Use(Swatch.Soot);
			if (deep < 0.05f)
			{
				// Too shallow to be a hole: a dark plate that stands a little out of the wall.
				b.Box(-half, 0f, -0.3f, half, tall, 0f, 0f, -1, Faces.Back | Faces.Bottom);
				if (lit) BuiltinPieces.Coals(b, V(0f, 0.04f, 0.01f), half * 0.7f, tall * 0.55f);
				return;
			}
			b.Quad(V(half, 0f, -deep), V(half, tall, -deep), V(-half, tall, -deep), V(-half, 0f, -deep));
			b.Quad(V(-half, 0f, -deep), V(-half, tall, -deep), V(-half, tall, 0f), V(-half, 0f, 0f));
			b.Quad(V(half, 0f, 0f), V(half, tall, 0f), V(half, tall, -deep), V(half, 0f, -deep));
			b.Quad(V(-half, tall, 0f), V(-half, tall, -deep), V(half, tall, -deep), V(half, tall, 0f));
			b.Quad(V(-half, 0.01f, -deep), V(-half, 0.01f, 0f), V(half, 0.01f, 0f), V(half, 0.01f, -deep));
			if (lit) BuiltinPieces.Coals(b, V(0f, 0.04f, -deep * 0.55f), Math.Min(half, deep) * 0.8f, tall * 0.55f);
		}

		private static void Fire(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.Forge, Facing.Any, "Forge", b =>
			{
				// A table of brick with the fire in a hollow, a hood on two posts, the bellows at the side.
				b.Use(Surface.Brick);
				b.Box(-0.85f, 0f, 0.02f, 0.85f, 0.78f, 1.05f, 0.015f, -1, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Worn(-0.92f, 0.76f, 0f, 0.92f, 0.88f, 1.12f, 0.02f, 0.025f);
				b.Use(Swatch.Soot);
				b.Lathe(V(-0.1f, 0.88f, 0.52f), new[] { new Vector2(0.42f, 0f), new Vector2(0.4f, 0.09f), new Vector2(0.3f, 0.1f), new Vector2(0f, 0.04f) }, 10);
				BuiltinPieces.Coals(b, V(-0.1f, 0.96f, 0.52f), 0.24f, 0.32f);
				b.Mark(MarkKind.Fire, V(-0.1f, 1.2f, 0.55f), 0.9f);
				b.Use(Surface.Brick);
				b.Hexa(new[] { V(-0.85f, 1.75f, 0f), V(0.85f, 1.75f, 0f), V(-0.35f, 2.75f, 0f), V(0.35f, 2.75f, 0f), V(-0.85f, 1.75f, 1.02f), V(0.85f, 1.75f, 1.02f), V(-0.35f, 2.75f, 0.55f), V(0.35f, 2.75f, 0.55f) }, 0f, 0, Faces.Top | Faces.Bottom);
				b.Box(-0.35f, 2.75f, 0f, 0.35f, 3.2f, 0.55f, 0f, -1, Faces.Top | Faces.Bottom);
				b.Use(Swatch.Soot);
				b.Quad(V(-0.35f, 3.19f, 0f), V(-0.35f, 3.19f, 0.55f), V(0.35f, 3.19f, 0.55f), V(0.35f, 3.19f, 0f));
				b.Quad(V(-0.8f, 1.78f, 0.96f), V(-0.8f, 1.78f, 0.02f), V(0.8f, 1.78f, 0.02f), V(0.8f, 1.78f, 0.96f));
				b.Use(Swatch.Iron);
				b.Box(-0.9f, 1.68f, 0.98f, 0.9f, 1.76f, 1.06f, 0.01f, 0);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.84f - 0.025f, 0.88f, 0.98f, k * 0.84f + 0.025f, 1.7f, 1.03f, 0.005f, 1);
				// Bellows: two boards, a leather bag in folds, a lever to pull.
				b.Push(V(1.52f, 0.98f, 0.52f), V(0f, -90f, 0f));
				foreach (float y in new[] { -0.17f, 0.17f })
				{
					b.Use(Surface.Furniture);
					b.Push(V(0f, y, 0f), V(-90f + (y > 0f ? 9f : -4f), 0f, 0f));
					b.Extrude(new[] { new Vector2(-0.34f, 0.35f), new Vector2(-0.3f, -0.42f), new Vector2(0.3f, -0.42f), new Vector2(0.34f, 0.35f), new Vector2(0.06f, 0.62f), new Vector2(-0.06f, 0.62f) }, -0.02f, 0.02f, 0.006f, 1);
					b.Pop();
				}
				b.Use(Swatch.Leather);
				b.Hexa(new[] { V(-0.29f, -0.16f, -0.36f), V(0.29f, -0.16f, -0.36f), V(-0.29f, 0.24f, -0.36f), V(0.29f, 0.24f, -0.36f), V(-0.05f, -0.05f, 0.58f), V(0.05f, -0.05f, 0.58f), V(-0.05f, 0.05f, 0.58f), V(0.05f, 0.05f, 0.58f) }, 0.02f);
				b.Use(Swatch.Iron);
				b.Round(V(0f, 0f, 0.55f), V(0f, 0f, 0.8f), 0.04f, 0.025f, 7);
				b.Pop();
				b.Wood(1.2f, 0f, 0.3f, 1.28f, 0.82f, 0.38f, 1);
				b.Wood(1.75f, 0f, 0.3f, 1.83f, 1.9f, 0.38f, 1);
				b.Wood(1.75f, 0f, 0.7f, 1.83f, 0.82f, 0.78f, 1);
				b.Pole(V(1.79f, 1.86f, 0.1f), V(1.72f, 1.7f, 1.25f), 0.03f, 0.024f, 0f, Surface.Furniture, 6);
				b.Use(Swatch.Rope);
				if (b.Fine) b.Round(V(1.79f, 1.84f, 0.42f), V(1.7f, 1.2f, 0.5f), 0.01f, 0.01f, 4, false, false);
				// Irons in the fire.
				b.Use(Swatch.Iron);
				b.Round(V(-0.1f, 0.98f, 0.55f), V(-0.42f, 1.0f, 1.3f), 0.016f, 0.016f, 5);
				b.Round(V(0.02f, 0.98f, 0.55f), V(0.3f, 1.0f, 1.25f), 0.014f, 0.014f, 5);
				b.SolidBetween(-0.92f, 0f, 0f, 0.92f, 3.2f, 1.1f);
				b.SolidBetween(1f, 0f, 0.15f, 1.95f, 1.3f, 0.9f);
			});
			list.Add(WorksPart.Anvil, Facing.Any, "Anvil", b =>
			{
				b.LogWithEnds(V(0f, -0.02f, 0f), V(0f, 0.5f, 0f), 0.29f, 0.27f, 11);
				b.Use(Swatch.Iron);
				b.Hoop(Vector3.zero, 0.36f, 0.42f, 0.297f, 11);
				b.Hexa(new[] { V(-0.2f, 0.5f, -0.13f), V(0.2f, 0.5f, -0.13f), V(-0.11f, 0.64f, -0.07f), V(0.11f, 0.64f, -0.07f), V(-0.2f, 0.5f, 0.13f), V(0.2f, 0.5f, 0.13f), V(-0.11f, 0.64f, 0.07f), V(0.11f, 0.64f, 0.07f) }, 0.015f);
				b.Hexa(new[] { V(-0.12f, 0.63f, -0.07f), V(0.12f, 0.63f, -0.07f), V(-0.26f, 0.8f, -0.08f), V(0.2f, 0.8f, -0.08f), V(-0.12f, 0.63f, 0.07f), V(0.12f, 0.63f, 0.07f), V(-0.26f, 0.8f, 0.08f), V(0.2f, 0.8f, 0.08f) }, 0.012f);
				b.Round(V(0.17f, 0.755f, 0f), V(0.46f, 0.785f, 0f), 0.06f, 0.012f, 8);
				b.Use(Swatch.Ember);
				if (b.Middling) b.Box(-0.2f, 0.8f, -0.02f, 0.02f, 0.825f, 0.03f, 0.005f);
				b.Use(Surface.Furniture);
				b.Round(V(-0.05f, 0.83f, 0.05f), V(0.02f, 0.86f, 0.36f), 0.014f, 0.012f, 6);
				b.Use(Swatch.Iron);
				b.Box(-0.09f, 0.805f, -0.02f, -0.03f, 0.87f, 0.08f, 0.01f);
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.3f, 0.82f, 0.28f);
			});
			list.Add(WorksPart.BlastFurnace, Facing.Any, "Blast Furnace", b =>
			{
				// A stack that leans in, banded with timber, one arch to tap it and one for the blast.
				float Half(float y) => 1.75f - y * 0.115f;
				b.Use(Surface.Stone);
				for (int k = 0; k < 4; k++)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					bool arch = k == 0 || k == 1;
					float h0 = Half(0f), h2 = Half(2.4f), h6 = Half(6f);
					if (arch)
					{
						b.Push(V(0f, 0f, (h0 + h2) * 0.5f - 0.22f), V(-6.5f, 0f, 0f));
						b.ArchedWall(-h2 - 0.12f, h2 + 0.12f, 2.42f, 0.72f, 1.1f, 0.7f, -0.35f, 0.22f, false, 12);
						b.Use(Surface.StoneTrim);
						b.ArchStones(0.72f, 1.1f, 0.7f, 0.26f, -0.1f, 0.27f, 9);
						b.Pop();
						b.Push(V(0f, 0f, h0 - 0.35f));
						if (k == 0)
						{
							Mouth(b, 0.95f, 1.9f, 0.55f, false);
							b.Use(Swatch.Flame);
							b.Box(-0.14f, 0.12f, -0.56f, 0.14f, 0.36f, -0.5f, 0.02f);
							b.Tube(new[] { V(0f, 0.16f, -0.52f), V(0f, 0.09f, -0.25f), V(0f, 0.05f, 0.1f), V(0f, 0.03f, 0.75f) }, 1f, 6, new[] { 0.09f, 0.07f, 0.065f, 0.06f });
							b.Mark(MarkKind.Fire, V(0f, 0.35f, -0.1f), 1.3f);
						}
						else
						{
							Mouth(b, 0.95f, 1.9f, 0.55f, false);
							b.Use(Swatch.Iron);
							b.Round(V(0f, 0.7f, -0.52f), V(0f, 0.75f, 0.7f), 0.08f, 0.16f, 9);
						}
						b.Pop();
						b.Use(Surface.Stone);
					}
					else b.Quad(V(h2, 2.4f, h2), V(-h2, 2.4f, h2), V(-h0, -0.2f, h0), V(h0, -0.2f, h0));
					b.Quad(V(h6, 6f, h6), V(-h6, 6f, h6), V(-h2, 2.4f, h2), V(h2, 2.4f, h2));
					// Corner stones.
					b.Use(Surface.StoneTrim);
					int quoins = b.Fine ? 14 : b.Middling ? 5 : 0;
					for (int q = 0; q < quoins; q++)
					{
						float y = 6f * q / quoins, each = 6f / quoins, h = Half(y + each * 0.5f) + 0.03f, reach = q % 2 == 0 ? 0.42f : 0.28f;
						b.Box(h - reach, y + 0.01f, h - 0.28f - (0.42f - reach), h, y + each - 0.01f, h, 0.02f);
					}
					b.Use(Surface.Stone);
					b.Pop();
				}
				foreach (float y in new[] { 2.75f, 4.6f })
				{
					float h = Half(y) + 0.1f;
					for (int k = 0; k < 4; k++)
					{
						b.Push(Vector3.zero, V(0f, k * 90f, 0f));
						b.Wood(-h - 0.2f, y - 0.1f + k % 2 * 0.03f, h - 0.12f, h + 0.2f, y + 0.12f + k % 2 * 0.03f, h + 0.1f, 0, Surface.Timber, 0.02f);
						b.Pop();
					}
				}
				b.Use(Surface.Brick);
				b.Lathe(V(0f, 5.95f, 0f), new[] { new Vector2(1.15f, 0f), new Vector2(0.8f, 0.1f), new Vector2(0.72f, 0.95f), new Vector2(0.82f, 1f), new Vector2(0.82f, 1.15f), new Vector2(0.55f, 1.15f), new Vector2(0.55f, 0.5f) }, 14);
				b.Use(Swatch.Ember);
				b.Lathe(V(0f, 6.45f, 0f), new[] { new Vector2(0.56f, 0f), new Vector2(0f, 0.12f) }, 10);
				b.Mark(MarkKind.Smoke, V(0f, 7.2f, 0f), 1.6f);
				b.Mark(MarkKind.Embers, V(0f, 7f, 0f), 1f);
				b.Mark(MarkKind.Fire, V(0f, 6.9f, 0f), 1f);
				b.SolidBetween(-1.7f, 0f, -1.7f, 1.7f, 6f, 1.35f);
				b.SolidBetween(-1.7f, 0f, 1.35f, -0.75f, 2.4f, 1.72f);
				b.SolidBetween(0.75f, 0f, 1.35f, 1.7f, 2.4f, 1.72f);
			});
			list.Add(WorksPart.PigBed, Facing.Any, "Pig Bed", b =>
			{
				b.Use(Surface.Earth);
				b.Drift(-1.3f, 0f, 1.3f, 2.6f, 0.02f, 0.07f, 5);
				b.Wood(-1.4f, -0.05f, -0.06f, 1.4f, 0.13f, 0.04f, 0, Surface.Timber);
				b.Wood(-1.4f, -0.05f, 2.56f, 1.4f, 0.13f, 2.66f, 0, Surface.Timber);
				b.Wood(-1.42f, -0.05f, -0.06f, -1.32f, 0.13f, 2.66f, 2, Surface.Timber);
				b.Wood(1.32f, -0.05f, -0.06f, 1.42f, 0.13f, 2.66f, 2, Surface.Timber);
				b.Use(Swatch.Flame);
				b.Box(-0.06f, 0.04f, 0f, 0.06f, 0.1f, 2.4f, 0.015f);
				for (int k = 0; k < 6; k++) for (int s = -1; s <= 1; s += 2)
				{
					b.Use(k < 2 ? Swatch.Iron : k < 4 ? Swatch.Ember : Swatch.Flame);
					float z = 2.25f - k * 0.38f;
					b.Box(s > 0 ? 0.06f : -1.1f, 0.03f, z - 0.08f, s > 0 ? 1.1f : -0.06f, 0.11f, z + 0.08f, 0.025f, 0);
				}
				b.Mark(MarkKind.Embers, V(0f, 0.3f, 1f), 0.8f);
			});
			list.Add(WorksPart.CharcoalClamp, Facing.Any, "Charcoal Clamp", b =>
			{
				// Turf and earth over a stack of billets: smoke comes through where it is thin.
				int seed = b.Random.Range(9999);
				int sides = b.Sides(26), rows = b.Fine ? 8 : 4;
				var net = new Vector3[sides + 1, rows + 1];
				for (int i = 0; i <= sides; i++)
				{
					float a = -360f * (i % sides) / sides;
					for (int k = 0; k <= rows; k++)
					{
						double t = Math.PI * 0.5 * k / rows;
						float r = (float)Math.Pow(Math.Cos(t), 0.8) * 2.5f, y = (float)Math.Sin(t) * 2.1f - 0.08f;
						float off = 1f + (Noise(On(a, r, y) * 1.3f, seed) - 0.5f) * 0.14f;
						net[i, k] = On(a, r * off, k == rows ? 1.98f : y * off);
					}
				}
				b.Use(Surface.Earth);
				b.Net(Turnabout(net), 60f, true);
				b.Use(Surface.Moss);
				for (int k = 0; k < (b.Fine ? 26 : b.Middling ? 10 : 0); k++)
				{
					float a = b.Random.Between(0f, 360f), t = b.Random.Between(0.05f, 1.1f);
					b.Push(On(a, (float)Math.Pow(Math.Cos(t), 0.8) * 2.5f, (float)Math.Sin(t) * 2.08f - 0.02f), V(0f, a, 0f));
					b.Push(Vector3.zero, V(-90f + 90f - t * 57f, 0f, 0f));
					b.Boulder(Vector3.zero, V(b.Random.Between(0.25f, 0.45f), b.Random.Between(0.18f, 0.32f), 0.07f), 0.45f, 2);
					b.Pop();
					b.Pop();
				}
				// The wood shows at the foot where the air gets in.
				for (int k = 0; k < (b.Middling ? 7 : 0); k++)
				{
					float a = k * 51.4f + 12f;
					for (int s = 0; s < (b.Fine ? 5 : 3); s++) b.LogWithEnds(On(a + s * 3.4f - 7f, 1.9f, 0.09f + s % 2 * 0.14f), On(a + s * 3.4f - 7f, 2.62f, 0.07f + s % 2 * 0.14f), 0.065f, 0.06f, 6);
				}
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, 1.9f, 0f), new[] { new Vector2(0.34f, 0f), new Vector2(0.26f, 0.13f), new Vector2(0.15f, 0.13f), new Vector2(0f, 0.02f) }, 9);
				b.Mark(MarkKind.Smoke, V(0f, 2.1f, 0f), 1.3f);
				b.Mark(MarkKind.Smoke, On(60f, 2f, 0.9f), 0.5f);
				b.Mark(MarkKind.Smoke, On(210f, 1.8f, 1.1f), 0.5f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.55f, 0f), V(4.6f, 1.1f, 1.9f), 0f, k * 45f);
				b.Solid(V(0f, 1.4f, 0f), V(2.6f, 1f, 2.6f));
			});
			list.Add(WorksPart.LimeKiln, Facing.Any, "Lime Kiln", b =>
			{
				// A thick round tower the carts tip limestone into from the bank behind.
				b.Use(Surface.Stone);
				int steps = b.Fine ? 12 : 6;
				b.RoundWall(2.3f, 1.1f, 24f, 336f, -0.3f, 3.6f, Surface.Stone, Surface.Brick, null, false, steps * 2);
				b.Push(V(0f, 0f, 1.95f));
				b.Use(Surface.Stone);
				b.ArchedWall(-1.15f, 1.15f, 3.6f, 0.62f, 1.15f, 0.6f, -0.75f, 0.42f, false, 12, true);
				b.Use(Surface.StoneTrim);
				b.ArchStones(0.62f, 1.15f, 0.6f, 0.28f, -0.1f, 0.48f, 9);
				b.Push(V(0f, 0f, -0.2f));
				Mouth(b, 0.7f, 1.78f, 0.6f);
				b.Mark(MarkKind.Fire, V(0f, 0.5f, 0f), 1.2f);
				b.Pop();
				b.Pop();
				b.Use(Surface.StoneTrim);
				int kerb = b.Fine ? 16 : 9;
				for (int k = 0; k < kerb; k++) FarmParts.Kerb(b, k, kerb, 1.05f, 2.38f, 3.55f, 3.75f);
				b.Use(Swatch.Ember);
				b.Lathe(V(0f, 3.25f, 0f), new[] { new Vector2(1.12f, 0f), new Vector2(0f, 0.25f) }, 12);
				b.Use(Swatch.FlowerWhite);
				for (int k = 0; k < (b.Fine ? 14 : 4); k++) b.Boulder(On(b.Random.Between(0f, 360f), b.Random.Between(0.1f, 0.95f), 3.46f), V(0.17f, 0.13f, 0.17f), 0.6f, 2);
				b.Heaped(V(1.5f, 0f, 2.75f), 0.55f, 0.35f, Swatch.FlowerWhite, 0.1f);
				b.Mark(MarkKind.Smoke, V(0f, 3.8f, 0f), 1.4f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 1.8f, -0.1f), V(4.3f, 3.6f, 1.8f), 0f, k * 45f);
			});
			list.Add(WorksPart.BottleKiln, Facing.Any, "Bottle Kiln", b =>
			{
				b.Use(Surface.Brick);
				var side = new[] { new Vector2(2.42f, -0.2f), new Vector2(2.4f, 0.9f), new Vector2(2.42f, 1.9f), new Vector2(2.3f, 2.9f), new Vector2(1.95f, 3.9f), new Vector2(1.35f, 4.9f), new Vector2(0.86f, 5.8f), new Vector2(0.68f, 6.8f), new Vector2(0.72f, 7.3f) };
				b.Turned(Vector3.zero, side, 24, 0.012f, 0f, 360f, 60f);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.72f, 7.3f), new Vector2(0.8f, 7.34f), new Vector2(0.8f, 7.5f), new Vector2(0.56f, 7.5f), new Vector2(0.52f, 6.6f) }, 18);
				b.Use(Swatch.Iron);
				foreach (float y in new[] { 1.6f, 3.2f }) if (b.Middling) b.Lathe(V(0f, y, 0f), new[] { new Vector2(y < 2f ? 2.43f : 2.24f, -0.05f), new Vector2(y < 2f ? 2.46f : 2.26f, -0.03f), new Vector2(y < 2f ? 2.46f : 2.22f, 0.04f), new Vector2(y < 2f ? 2.42f : 2.16f, 0.05f) }, 24);
				// Fire mouths in little buttresses, and the clammed-up door between two of them.
				for (int k = 0; k < 6; k++)
				{
					if (k == 0) continue;
					b.Push(Vector3.zero, V(0f, k * 60f, 0f));
					b.Push(V(0f, 0f, 2.55f));
					b.Use(Surface.Brick);
					b.ArchedWall(-0.52f, 0.52f, 1.05f, 0.27f, 0.42f, 0.26f, -0.3f, 0.2f, false, 8, true);
					b.Use(Surface.StoneTrim);
					b.Worn(-0.58f, 1.03f, -0.3f, 0.58f, 1.14f, 0.26f, 0.02f, 0.02f);
					Mouth(b, 0.3f, 0.7f, 0.22f);
					b.Solid(V(0f, 0.57f, -0.1f), V(1.14f, 1.14f, 0.72f));
					b.Pop();
					b.Pop();
				}
				b.Push(V(0f, 0f, 2.36f));
				b.Use(Surface.Brick);
				b.ArchedWall(-0.75f, 0.75f, 2.25f, 0.5f, 1.4f, 0.5f, -0.2f, 0.17f, false, 10, true);
				b.Use(Surface.Adobe);
				b.Box(-0.52f, 0f, -0.1f, 0.52f, 1.88f, 0.06f, 0.02f);
				b.Pop();
				b.Mark(MarkKind.Fire, On(60f, 2.6f, 0.4f), 0.6f);
				b.Mark(MarkKind.Fire, On(300f, 2.6f, 0.4f), 0.6f);
				b.Mark(MarkKind.Smoke, V(0f, 7.6f, 0f), 1.6f);
				for (int k = 0; k < 6; k++) b.Solid(V(0f, 1.6f, 0f), V(4.78f, 3.2f, 1.45f), 0f, k * 30f);
			});
			list.Add(WorksPart.BrickClamp, Facing.Any, "Brick Clamp", b =>
			{
				// A clamp is its own kiln: courses of raw brick, tunnels of fire under them, clay over all.
				b.Use(Surface.Brick);
				for (int z = -1; z <= 1; z += 2)
				{
					b.Push(V(0f, 0f, z * 1.45f), V(0f, z > 0 ? 0f : 180f, 0f));
					for (int k = 0; k < 3; k++)
					{
						b.Push(V(-1.5f + k * 1.5f, 0f, 0f));
						b.Use(Surface.Brick);
						b.ArchedWall(-0.75f, 0.75f, 1.2f, 0.27f, 0.45f, 0.27f, -0.3f, 0f, true, 8);
						b.Push(V(0f, 0f, -0.05f));
						Mouth(b, 0.3f, 0.75f, 0.5f);
						b.Pop();
						b.Pop();
					}
					b.Pop();
				}
				b.Use(Surface.Brick);
				b.Hexa(new[] { V(-2.25f, 1.2f, -1.45f), V(2.25f, 1.2f, -1.45f), V(-2.05f, 2.3f, -1.25f), V(2.05f, 2.3f, -1.25f), V(-2.25f, 1.2f, 1.45f), V(2.25f, 1.2f, 1.45f), V(-2.05f, 2.3f, 1.25f), V(2.05f, 2.3f, 1.25f) }, 0f, 0, Faces.Bottom);
				b.Quad(V(2.25f, 0f, -1.45f), V(2.25f, 1.2f, -1.45f), V(2.25f, 1.2f, 1.45f), V(2.25f, 0f, 1.45f));
				b.Quad(V(-2.25f, 0f, 1.45f), V(-2.25f, 1.2f, 1.45f), V(-2.25f, 1.2f, -1.45f), V(-2.25f, 0f, -1.45f));
				b.Use(Surface.Adobe);
				b.Drift(-2.1f, -1.3f, 2.1f, 1.3f, 2.28f, 0.14f, 5);
				// Loose bricks waiting on top and beside.
				b.Use(Swatch.Clay);
				for (int k = 0; k < (b.Fine ? 28 : 8); k++)
				{
					int row = k / 7;
					b.Push(V(2.75f + row % 2 * 0.26f, 0.05f + row / 2 * 0.1f, -1.1f + k % 7 * 0.13f), V(0f, b.Random.Between(-4f, 4f), 0f));
					b.Box(-0.12f, -0.045f, -0.055f, 0.12f, 0.045f, 0.055f, 0.008f);
					b.Pop();
				}
				b.Mark(MarkKind.Fire, V(0f, 0.4f, 1.3f), 1f);
				b.Mark(MarkKind.Smoke, V(-1f, 2.4f, 0f), 0.9f);
				b.Mark(MarkKind.Smoke, V(1f, 2.4f, 0.3f), 0.9f);
				b.SolidBetween(-2.25f, 0f, -1.5f, 2.25f, 2.4f, 1.5f);
			});
			list.Add(WorksPart.GlassFurnace, Facing.Any, "Glass Furnace", b =>
			{
				b.Use(Surface.Brick);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.5f, 0f), new Vector2(1.5f, 0.78f), new Vector2(1.35f, 0.8f) }, 20);
				b.Use(Surface.Adobe);
				b.Turned(Vector3.zero, new[] { new Vector2(1.3f, 0.78f), new Vector2(1.36f, 1.2f), new Vector2(1.26f, 1.7f), new Vector2(0.95f, 2.12f), new Vector2(0.45f, 2.38f), new Vector2(0.3f, 2.42f), new Vector2(0.26f, 2.9f), new Vector2(0.2f, 2.9f), new Vector2(0.2f, 2.4f) }, 20, 0.02f, 0f, 360f, 60f);
				for (int k = 0; k < 6; k++)
				{
					// Working holes: white heat behind a clay lip.
					b.Push(Vector3.zero, V(0f, k * 60f, 0f));
					b.Push(V(0f, 1.3f, 1.33f), V(86f, 0f, 0f));
					b.Use(Surface.Adobe);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.26f, -0.06f), new Vector2(0.25f, 0.07f), new Vector2(0.17f, 0.08f), new Vector2(0.17f, -0.02f) }, 10);
					b.Use(Swatch.Flame);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.18f, 0.01f), new Vector2(0f, 0.02f) }, 10);
					b.Pop();
					b.Pop();
				}
				b.Push(V(0f, 0f, 1.51f));
				b.Push(V(0f, 0.05f, 0.02f));
				Mouth(b, 0.24f, 0.5f, 0.02f);
				b.Pop();
				b.Pop();
				b.Mark(MarkKind.Fire, V(0f, 1.35f, 1.6f), 1.1f);
				b.Mark(MarkKind.Fire, V(0f, 1.35f, -1.6f), 1.1f);
				b.Mark(MarkKind.Smoke, V(0f, 3f, 0f), 0.8f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 1.2f, 0f), V(2.9f, 2.4f, 1.2f), 0f, k * 45f);
				// Pipes and irons lean on it, a gather of glass on one.
				b.Use(Swatch.Iron);
				b.Round(V(1.75f, 0f, 1.0f), V(1.05f, 1.75f, 0.75f), 0.014f, 0.014f, 5);
				b.Round(V(1.9f, 0f, 0.75f), V(1.15f, 1.6f, 0.5f), 0.014f, 0.014f, 5);
			});
			list.Add(WorksPart.Oven, Facing.Any, "Bread Oven", b =>
			{
				b.Use(Surface.Brick);
				b.Box(-1.05f, 0f, 0f, 1.05f, 0.85f, 1.45f, 0.015f, -1, Faces.Bottom | Faces.Back);
				b.Use(Swatch.Soot);
				b.Box(-0.55f, 0.03f, 1.3f, 0.55f, 0.62f, 1.455f);
				b.Use(Surface.StoneTrim);
				b.Worn(-1.12f, 0.83f, 0f, 1.12f, 0.95f, 1.62f, 0.02f, 0.025f);
				if (b.Middling) for (int k = 0; k < 7; k++) b.LogWithEnds(V(-0.4f + k % 4 * 0.25f + k / 4 * 0.12f, 0.12f + k / 4 * 0.2f, 1.0f), V(-0.4f + k % 4 * 0.25f + k / 4 * 0.12f, 0.12f + k / 4 * 0.2f, 1.5f), 0.1f, 0.095f, 7);
				b.Use(Surface.Plaster);
				b.Turned(V(0f, 0.94f, 0.68f), new[] { new Vector2(0.95f, 0f), new Vector2(0.92f, 0.35f), new Vector2(0.72f, 0.72f), new Vector2(0.38f, 0.92f), new Vector2(0f, 0.98f) }, 16, 0.02f, 0f, 360f, 70f);
				b.Push(V(0f, 0.94f, 1.38f));
				b.Use(Surface.Brick);
				b.ArchedWall(-0.55f, 0.55f, 0.82f, 0.33f, 0.24f, 0.3f, -0.12f, 0.12f, false, 10, true);
				b.Push(V(0f, 0f, 0.08f));
				Mouth(b, 0.36f, 0.56f, 0.32f);
				b.Pop();
				b.Pop();
				b.Use(Surface.Brick);
				b.Box(-0.42f, 1.7f, 0f, 0.42f, 3.2f, 0.7f, 0.015f, -1, Faces.Back | Faces.Bottom);
				b.Mark(MarkKind.Fire, V(0f, 1.2f, 1.5f), 0.7f);
				b.Use(Surface.Furniture);
				b.Round(V(0.95f, 0f, 1.75f), V(0.8f, 1.9f, 0.9f), 0.016f, 0.016f, 5);
				b.Push(V(0.8f, 1.9f, 0.9f), V(-24f, 4f, 0f));
				b.Extrude(new[] { new Vector2(-0.14f, 0f), new Vector2(0.14f, 0f), new Vector2(0.15f, 0.3f), new Vector2(0f, 0.38f), new Vector2(-0.15f, 0.3f) }, -0.01f, 0.01f);
				b.Pop();
				b.SolidBetween(-1.1f, 0f, 0f, 1.1f, 1.9f, 1.6f);
			});
			list.Add(WorksPart.Copper, Facing.Any, "Copper", b =>
			{
				b.Use(Surface.Brick);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.02f, 0f), new Vector2(1f, 0.95f), new Vector2(0.86f, 1.05f), new Vector2(0.7f, 1.05f) }, 16);
				b.Push(V(0f, 0.05f, 0.98f));
				b.Use(Surface.StoneTrim);
				b.ArchStones(0.24f, 0.25f, 0.22f, 0.13f, -0.06f, 0.07f, 5);
				b.Push(V(0f, 0f, 0.035f));
				Mouth(b, 0.25f, 0.45f, 0.03f);
				b.Pop();
				b.Pop();
				b.Use(Surface.Gilded);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.72f, 0.95f), new Vector2(0.76f, 1.25f), new Vector2(0.8f, 1.32f), new Vector2(0.76f, 1.36f), new Vector2(0.7f, 1.3f), new Vector2(0.68f, 1.12f) }, 18);
				b.Use(Swatch.Bread);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.7f, 1.22f), new Vector2(0f, 1.24f) }, 16);
				if (b.Fine)
				{
					b.Use(Swatch.Cream);
					for (int k = 0; k < 14; k++) b.Ball(On(b.Random.Between(0f, 360f), b.Random.Between(0.1f, 0.62f), 1.24f), V(0.07f, 0.03f, 0.07f), 6);
				}
				b.Pole(V(0.2f, 0.95f, 0.1f), V(-0.85f, 2.05f, -0.35f), 0.022f, 0.02f, 0.1f, Surface.Furniture, 6);
				b.Mark(MarkKind.Fire, V(0f, 0.3f, 1.05f), 0.6f);
				b.Mark(MarkKind.Smoke, V(0f, 1.5f, 0f), 0.6f);
				b.Solid(V(0f, 0.65f, 0f), V(1.95f, 1.3f, 1f));
				b.Solid(V(0f, 0.65f, 0f), V(1f, 1.3f, 1.95f));
			});
			list.Add(WorksPart.Still, Facing.Any, "Pot Still", b =>
			{
				b.Use(Surface.Brick);
				b.Lathe(V(-0.75f, 0f, 0f), new[] { new Vector2(0.72f, 0f), new Vector2(0.7f, 0.55f), new Vector2(0.55f, 0.62f) }, 14);
				b.Push(V(-0.75f, 0.04f, 0.71f));
				Mouth(b, 0.2f, 0.36f, 0.02f);
				b.Pop();
				// The onion, its neck bent over like a swan's, down into the worm tub.
				b.Use(Surface.Gilded);
				b.Lathe(V(-0.75f, 0.55f, 0f), new[] { new Vector2(0.55f, 0f), new Vector2(0.64f, 0.3f), new Vector2(0.6f, 0.62f), new Vector2(0.38f, 0.92f), new Vector2(0.2f, 1.06f), new Vector2(0.19f, 1.2f), new Vector2(0.3f, 1.36f), new Vector2(0.28f, 1.56f), new Vector2(0.13f, 1.74f) }, 16, 0f, 360f, 60f);
				b.Tube(Smooth(new[] { V(-0.75f, 2.2f, 0f), V(-0.72f, 2.62f, 0f), V(-0.4f, 2.8f, 0f), V(0.2f, 2.5f, 0f), V(0.72f, 1.72f, 0f), V(0.8f, 1.2f, 0f) }, 3), 1f, 8, Taper(16, 0.12f, 0.05f));
				if (b.Middling) for (int k = 0; k < 3; k++) b.Hoop(V(-0.75f, 0f, 0f), 0.82f + k * 0.16f, 0.85f + k * 0.16f, k == 2 ? 0.635f : 0.65f, 16);
				b.Tub(V(0.8f, 0f, 0f), 0.55f, 0.62f, 1.35f, Swatch.Water, 0.9f, 0.04f, Surface.Furniture, 16);
				b.Use(Surface.Gilded);
				b.Tube(new[] { V(0.95f, 0.35f, 0.5f), V(0.98f, 0.33f, 0.72f), V(0.98f, 0.24f, 0.76f) }, 0.026f, 6);
				b.Bucket(V(0.98f, 0f, 0.8f), Swatch.Water, 0.4f, 0.6f, 20f);
				b.Mark(MarkKind.Fire, V(-0.75f, 0.25f, 0.8f), 0.5f);
				b.SolidBetween(-1.45f, 0f, -0.65f, -0.1f, 2f, 0.65f);
				b.SolidBetween(0.2f, 0f, -0.6f, 1.4f, 1.35f, 0.6f);
			});
			list.Add(WorksPart.TryPot, Facing.Any, "Try Pot", b =>
			{
				b.Use(Surface.Stone);
				b.Turned(Vector3.zero, new[] { new Vector2(0.98f, -0.1f), new Vector2(0.9f, 0.7f), new Vector2(0.62f, 0.75f) }, 14, 0.04f);
				b.Push(V(0f, 0.02f, 0.94f));
				Mouth(b, 0.24f, 0.42f, 0.03f);
				b.Pop();
				b.Cauldron(V(0f, 1.0f, 0f), 0.68f, Swatch.Cream);
				b.Use(Swatch.Bread);
				for (int k = 0; k < (b.Fine ? 6 : 0); k++) b.Boulder(On(k * 60f, 0.36f, 0.94f), V(0.1f, 0.05f, 0.07f), 0.4f, 2);
				b.Pole(V(0.25f, 0.8f, 0f), V(1.15f, 1.7f, 0.4f), 0.02f, 0.018f, 0f, Surface.Furniture, 5);
				b.Mark(MarkKind.Fire, V(0f, 0.3f, 1f), 0.8f);
				b.Mark(MarkKind.Smoke, V(0f, 1.2f, 0f), 1.1f);
				b.Solid(V(0f, 0.5f, 0f), V(1.8f, 1f, 1f));
				b.Solid(V(0f, 0.5f, 0f), V(1f, 1f, 1.8f));
			});
			list.Add(WorksPart.FatPyre, Facing.Any, "Fat Pyre", b =>
			{
				b.StoneRing(Vector3.zero, 0.95f, 12, 0.24f);
				b.Use(Swatch.Iron);
				for (int k = 0; k < 3; k++)
				{
					float a = k * 120f + 30f;
					b.Round(On(a, 0.62f, -0.05f), On(a, 0.4f, 1.02f), 0.035f, 0.03f, 6);
				}
				b.Lathe(V(0f, 0.9f, 0f), new[] { new Vector2(0.42f, 0f), new Vector2(0.44f, 0.06f), new Vector2(0.4f, 0.06f) }, 12);
				b.Cauldron(V(0f, 1.25f, 0f), 0.52f, Swatch.Cream);
				BuiltinPieces.Flame(b, V(0f, 1.2f, 0f), 0.34f, 1f);
				BuiltinPieces.Flame(b, V(0.18f, 1.2f, 0.12f), 0.2f, 0.7f);
				b.Mark(MarkKind.Fire, V(0f, 1.7f, 0f), 1.8f);
				b.Mark(MarkKind.Smoke, V(0f, 2.3f, 0f), 1.2f);
				b.Solid(V(0f, 0.65f, 0f), V(1f, 1.3f, 1f));
			});
			list.Add(WorksPart.FatPyre, Facing.Stone, "Fat Trough", b =>
			{
				for (int k = 0; k < (b.Middling ? 26 : 9); k++)
				{
					int row = k * 3 / (b.Middling ? 26 : 9);
					b.Stone(V(b.Random.Between(-1.15f, 1.15f) * (1f - row * 0.12f), row * 0.24f + 0.05f, b.Random.Between(-0.45f, 0.45f) * (1f - row * 0.2f)), b.Random.Between(0.24f, 0.36f), Surface.Rock, b.Fine ? 3 : 2);
				}
				b.Push(V(0f, 0.72f, 0f));
				b.Use(Surface.StoneTrim);
				b.Hexa(new[] { V(-1.05f, 0f, -0.26f), V(1.05f, 0f, -0.26f), V(-1.15f, 0.36f, -0.34f), V(1.15f, 0.36f, -0.34f), V(-1.05f, 0f, 0.26f), V(1.05f, 0f, 0.26f), V(-1.15f, 0.36f, 0.34f), V(1.15f, 0.36f, 0.34f) }, 0f, 0, Faces.Top);
				FarmParts.Rim(b, 1.15f, 0.34f, 1.02f, 0.22f, 0.36f, 0.3f);
				b.Use(Swatch.Cream);
				b.Quad(V(-1.02f, 0.305f, -0.22f), V(-1.02f, 0.305f, 0.22f), V(1.02f, 0.305f, 0.22f), V(1.02f, 0.305f, -0.22f));
				for (int k = 0; k < 5; k++) BuiltinPieces.Flame(b, V(-0.8f + k * 0.4f, 0.28f, b.Random.Between(-0.08f, 0.08f)), 0.15f, b.Random.Between(0.45f, 0.8f));
				b.Pop();
				b.Mark(MarkKind.Fire, V(-0.5f, 1.4f, 0f), 1.3f);
				b.Mark(MarkKind.Fire, V(0.5f, 1.4f, 0f), 1.3f);
				b.Mark(MarkKind.Smoke, V(0f, 1.9f, 0f), 1.2f);
				b.SolidBetween(-1.2f, 0f, -0.5f, 1.2f, 1.1f, 0.5f);
			});
		}

		private static float[] Taper(int count, float from, float to)
		{
			var sizes = new float[count];
			for (int i = 0; i < count; i++) sizes[i] = from + (to - from) * i / (count - 1f);
			return sizes;
		}

		/// <summary>The same net run the other way round, so it is lit on its other side.</summary>
		private static Vector3[,] Turnabout(Vector3[,] net) => FarmParts.Backwards(net);
	}
}
