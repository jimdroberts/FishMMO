using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Stakes and gates, and what goblins and orcs put up.</summary>
	internal static partial class CampParts
	{
		/// <summary>A log on end, hewn to a point.</summary>
		private static void Stake(PieceBuilder b, Vector3 foot, float high, float r, float leanX = 0f, float leanZ = 0f)
		{
			b.Use(Surface.Timber);
			var top = foot + V(leanX, high, leanZ);
			b.Round(foot + V(0f, -0.15f, 0f), top, r, r * 0.92f, b.Fine ? 8 : 6, false, false);
			b.Use(Swatch.Bread);
			b.Round(top, top + V(leanX * 0.1f, r * 2.6f, leanZ * 0.1f), r * 0.92f, 0.012f, b.Fine ? 8 : 6, false, true);
		}

		private static void Wild(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				list.Add(CampPart.Palisade, Facing.Any, $"Palisade {i + 1}", b =>
				{
					const int logs = 8;
					for (int k = 0; k < logs; k++)
					{
						// Every second one stands a little back, so that the ends of two lengths meet without a gap.
						float at = -1f + (k + 0.5f) * 2f / logs, r = b.Random.Between(0.125f, 0.14f);
						Stake(b, V(at, 0f, b.Random.Between(-0.02f, 0.02f)), b.Random.Between(2.35f, 2.75f), r, k == 0 || k == logs - 1 ? 0f : b.Random.Between(-0.03f, 0.03f));
					}
					foreach (float y in new[] { 0.8f, 1.9f }) { b.Use(Surface.Timber); b.Round(V(-1f, y, -0.17f), V(1f, y, -0.17f), 0.06f, 0.06f, 6); }
					b.Use(Swatch.Rope);
					if (b.Fine) foreach (float y in new[] { 0.8f, 1.9f }) foreach (float x in new[] { -0.62f, 0.38f }) b.Round(V(x - 0.045f, y, -0.12f), V(x + 0.045f, y, -0.12f), 0.15f, 0.15f, 7);
					b.Use(Surface.Earth);
					if (b.Middling) b.Boulder(V(0f, -0.05f, 0.12f), V(1.05f, 0.16f, 0.35f), 0.2f, 4, 0f);
					else b.Quad(V(1f, 0f, 0.42f), V(1f, 0.1f, 0.12f), V(-1f, 0.1f, 0.12f), V(-1f, 0f, 0.42f));
					b.SolidBetween(-1f, 0f, -0.2f, 1f, 2.7f, 0.15f);
				}).Joins = true;
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.PalisadeGate, look == 0 ? Facing.Any : Facing.Bone, look == 0 ? "Palisade Gate" : "Tusk Gate", b =>
				{
					const float half = 1.25f, high = 3.2f;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(V(k * (half + 0.2f), -0.2f, 0f), V(k * (half + 0.2f), high + 0.55f, 0f), 0.19f, 0.16f, 0.2f, Surface.Timber, 9);
						Stake(b, V(k * (half + 0.56f), 0f, 0f), 2.7f, 0.15f);
						// A leaf of split logs, folded back.
						b.Push(V(k * (half + 0.02f), 0f, -0.12f), V(0f, k > 0 ? -80f : 80f, 0f));
						for (int e = 0; e < 5; e++) b.Wood(k > 0 ? -1.2f + e * 0.24f : e * 0.24f, 0.08f, -0.05f, k > 0 ? -0.97f + e * 0.24f : 0.23f + e * 0.24f, 2.3f + 0.12f * (float)Math.Sin(e * 2.1f + k), 0.04f, 1, Surface.Timber, 0.02f);
						foreach (float y in new[] { 0.5f, 1.75f }) b.Wood(k > 0 ? -1.18f : 0.02f, y, 0.04f, k > 0 ? -0.02f : 1.18f, y + 0.14f, 0.1f, 0, Surface.Timber, 0.015f);
						b.SolidBetween(k > 0 ? -1.2f : 0f, 0f, -0.05f, k > 0 ? 0f : 1.2f, 2.3f, 0.1f);
						b.Pop();
						b.SolidBetween(k > 0 ? half + 0.02f : -2f, 0f, -0.18f, k > 0 ? 2f : -half - 0.02f, 3f, 0.18f);
						if (look == 1)
						{
							b.Use(Surface.Bone);
							b.Tube(Smooth(new[] { V(k * (half + 0.45f), 0f, 0.35f), V(k * (half + 0.75f), 1.4f, 0.75f), V(k * (half + 0.4f), 2.7f, 0.8f), V(k * (half - 0.35f), 3.5f, 0.55f) }, 2), 1f, 7, Taper(b, 7, 0.17f, 0.02f));
							b.SolidBetween(k > 0 ? half + 0.3f : -half - 0.95f, 0f, 0.15f, k > 0 ? half + 0.95f : -half - 0.3f, 2.2f, 0.95f);
						}

						if (b.Fine) { b.Use(Swatch.Rope); b.Round(V(k * (half + 0.2f), high - 0.12f, 0f), V(k * (half + 0.2f), high + 0.3f, 0f), 0.215f, 0.21f, 9); }
					}
					b.Pole(V(-half - 0.75f, high + 0.09f, 0.06f), V(half + 0.75f, high + 0.12f, 0.06f), 0.14f, 0.13f, 0.25f, Surface.Timber, 8);
					if (look == 1) { b.Skull(V(0f, high + 0.2f, 0.25f), 0f, 3f, true); foreach (float x in new[] { -0.95f, 0.95f }) b.Skull(V(x, high + 0.02f, 0.22f), x * -10f, 1.2f); }
					else for (int k = -1; k <= 1; k += 2) { b.Use(Surface.ClothTrim); b.Sheet((u, v) => V(k * (0.55f + 0.5f * u), high - 0.02f - (0.8f + 0.12f * (float)Math.Abs(Math.Sin(u * 6.28f))) * v, 0.2f + 0.03f * (float)Math.Sin(v * 6f + u * 3f)), 4, 4); }
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.SkullPole, Facing.Any, $"Skull Pole {i + 1}", b =>
				{
					b.Pole(V(0f, -0.2f, 0f), V(0.04f, 2.6f, 0f), 0.05f, 0.035f, 0.7f);
					b.Skull(V(0.04f, 2.68f, 0.03f), b.Random.Between(-12f, 12f), look == 0 ? 2f : 1.3f, look == 0);
					if (look == 1) for (int k = 0; k < 2; k++) b.Skull(V(0.03f, 2.3f - k * 0.27f, 0.07f), b.Random.Between(-40f, 40f), 1.1f);
					b.Pole(V(-0.36f, 1.95f, 0.05f), V(0.4f, 2.02f, 0.05f), 0.022f, 0.018f, 0.6f, Surface.Timber, 5);
					b.Use(Swatch.BookRed);
					b.Sheet((u, v) => V(-0.3f + 0.22f * u + 0.05f * v, 1.96f - (0.55f + 0.1f * (float)Math.Sin(u * 9f)) * v, 0.07f + 0.03f * (float)Math.Sin(v * 5f)), 2, 3);
					b.Use(Swatch.FlowerWhite);
					for (int k = 0; k < 3; k++) b.Tube(new[] { V(0.24f + k * 0.05f, 1.99f, 0.06f), V(0.25f + k * 0.06f, 1.78f, 0.08f), V(0.22f + k * 0.08f, 1.6f, 0.08f) }, 1f, 4, new[] { 0.006f, 0.03f, 0.004f });
					b.StoneRing(Vector3.zero, 0.26f, 6, 0.12f);
					b.Solid(V(0f, 1f, 0f), V(0.24f, 2f, 0.24f));
				});
			}
			list.Add(CampPart.SpikeBarrier, Facing.Any, "Spike Barrier", b =>
			{
				b.Pole(V(-1.25f, 0.62f, 0f), V(1.25f, 0.62f, 0f), 0.09f, 0.08f, 0.2f);
				int pairs = b.Fine ? 7 : b.Middling ? 4 : 3;
				for (int k = 0; k < pairs; k++) for (int s = -1; s <= 1; s += 2)
				{
					float x = -1.08f + 2.16f * k / (pairs - 1f) + s * 0.05f;
					Vector3 low = V(x, 0f, s * 0.62f), top = V(x + b.Random.Between(-0.05f, 0.05f), 1.3f, -s * 0.7f), way = StructureMath.Unit(top - low);
					b.Use(Surface.Timber);
					b.Round(low, top, 0.045f, 0.04f, 6);
					b.Use(Swatch.Bread);
					b.Round(top, top + way * 0.22f, 0.04f, 0.004f, 6, false, false);
				}
				b.SolidBetween(-1.2f, 0f, -0.6f, 1.2f, 1.3f, 0.6f);
			});
			list.Add(CampPart.Totem, Facing.Any, "Hewn Totem", b =>
			{
				b.Use(Surface.Timber);
				b.Turned(Vector3.zero, new[] { new Vector2(0.46f, -0.2f), new Vector2(0.4f, 0.4f), new Vector2(0.42f, 1.1f), new Vector2(0.35f, 1.2f), new Vector2(0.4f, 1.3f), new Vector2(0.4f, 2.2f), new Vector2(0.33f, 2.3f), new Vector2(0.38f, 2.4f), new Vector2(0.36f, 3.3f), new Vector2(0.2f, 3.55f), new Vector2(0f, 3.6f) }, 12, 0.06f);
				for (int k = 0; k < 3; k++)
				{
					// Three faces over each other, each angrier than the last.
					float y = 0.75f + k * 1.05f, z = 0.37f - k * 0.02f;
					b.Use(Surface.Timber);
					b.Hexa(new[] { V(-0.32f, y + 0.27f, z - 0.12f), V(0.32f, y + 0.27f, z - 0.12f), V(-0.34f, y + 0.4f, z - 0.12f), V(0.34f, y + 0.4f, z - 0.12f), V(-0.27f, y + 0.18f, z + 0.13f), V(0.27f, y + 0.18f, z + 0.13f), V(-0.3f, y + 0.36f, z + 0.09f), V(0.3f, y + 0.36f, z + 0.09f) }, 0.02f);
					b.Hexa(new[] { V(-0.09f, y - 0.06f, z - 0.05f), V(0.09f, y - 0.06f, z - 0.05f), V(-0.045f, y + 0.26f, z - 0.05f), V(0.045f, y + 0.26f, z - 0.05f), V(-0.08f, y - 0.04f, z + 0.17f), V(0.08f, y - 0.04f, z + 0.17f), V(-0.035f, y + 0.24f, z + 0.08f), V(0.035f, y + 0.24f, z + 0.08f) }, 0.015f);
					b.Use(k == 1 ? Swatch.FlowerYellow : Swatch.Ember);
					for (int s = -1; s <= 1; s += 2) b.Ball(V(s * 0.17f, y + 0.12f, z + 0.03f), V(0.065f, 0.05f, 0.04f), 7);
					b.Use(Swatch.BookRed);
					b.Box(-0.24f, y - 0.24f, z - 0.08f, 0.24f, y - 0.11f, z + 0.05f, 0.03f);
					b.Use(Surface.Bone);
					if (b.Middling) for (int s = -1; s <= 1; s += 2) b.Tube(new[] { V(s * 0.17f, y - 0.22f, z + 0.03f), V(s * 0.2f, y - 0.08f, z + 0.12f), V(s * 0.19f, y + 0.08f, z + 0.11f) }, 1f, 6, new[] { 0.045f, 0.035f, 0.004f });
					for (int s = 0; s < (b.Fine ? 4 : 0); s++) b.Hexa(new[] { V(-0.12f + s * 0.07f, y - 0.19f, z + 0.03f), V(-0.09f + s * 0.07f, y - 0.19f, z + 0.03f), V(-0.13f + s * 0.07f, y - 0.11f, z + 0.03f), V(-0.08f + s * 0.07f, y - 0.11f, z + 0.03f), V(-0.12f + s * 0.07f, y - 0.19f, z + 0.065f), V(-0.09f + s * 0.07f, y - 0.19f, z + 0.065f), V(-0.13f + s * 0.07f, y - 0.11f, z + 0.065f), V(-0.08f + s * 0.07f, y - 0.11f, z + 0.065f) }, 0f);
				}
				b.Use(Surface.Bone);
				for (int s = -1; s <= 1; s += 2) b.Tube(new[] { V(s * 0.25f, 3.3f, 0f), V(s * 0.62f, 3.42f, 0.03f), V(s * 0.85f, 3.75f, 0.08f), V(s * 0.8f, 4.1f, 0.14f) }, 1f, 7, new[] { 0.12f, 0.1f, 0.06f, 0.005f });
				b.StoneRing(Vector3.zero, 0.55f, 9, 0.16f);
				b.Solid(V(0f, 1.8f, 0f), V(0.75f, 3.6f, 0.75f));
			});
			list.Add(CampPart.WarDrum, Facing.Any, "War Drum", b =>
			{
				b.Use(Surface.Timber);
				b.Turned(Vector3.zero, new[] { new Vector2(0.42f, 0f), new Vector2(0.55f, 0.25f), new Vector2(0.6f, 0.75f), new Vector2(0.62f, 1.05f) }, 14, 0.02f);
				b.Use(Surface.Hide);
				b.Lathe(V(0f, 1.05f, 0f), new[] { new Vector2(0.65f, -0.18f), new Vector2(0.65f, 0f), new Vector2(0.6f, 0.03f), new Vector2(0f, 0.02f) }, 14, 0f, 360f, 40f);
				b.Use(Swatch.Leather);
				int laces = b.Fine ? 12 : 6;
				for (int k = 0; k < laces; k++) for (int s = -1; s <= 1; s += 2) b.Round(On(360f * k / laces, 0.66f, 0.92f), On(360f * (k + s * 0.5f) / laces, 0.53f, 0.2f), 0.012f, 0.012f, 3, false, false);
				b.Use(Swatch.BookRed);
				b.Lathe(V(0f, 1.078f, 0f), new[] { new Vector2(0.34f, 0f), new Vector2(0.27f, 0f) }, 14);
				b.Use(Surface.Bone);
				if (b.Middling) for (int k = 0; k < 7; k++) { Vector3 at = On(k * 51f, 0.67f, 0.9f); b.Round(at, at + V(0f, -0.13f, 0f) + On(k * 51f, 0.03f), 0.022f, 0.002f, 5); }
				for (int k = 0; k < 2; k++)
				{
					b.Bone(V(-0.4f + k * 0.12f, 1.12f, -0.3f + k * 0.2f), V(0.25f + k * 0.1f, 1.13f, 0.1f + k * 0.25f), 0.02f);
					b.Use(Swatch.Sack);
					b.Ball(V(0.27f + k * 0.1f, 1.15f, 0.11f + k * 0.25f), V(0.085f, 0.075f, 0.08f), 7);
				}
				b.Solid(V(0f, 0.55f, 0f), V(1.05f, 1.1f, 1.05f));
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.GoblinHut, Facing.Any, $"Goblin Hovel {i + 1}", b =>
				{
					const float r = 1.7f;
					float lean = look == 0 ? 0.22f : -0.18f;
					b.Use(Surface.Earth);
					b.Turned(Vector3.zero, new[] { new Vector2(r + 0.12f, -0.1f), new Vector2(r, 0.45f), new Vector2(r - 0.1f, 1.15f), new Vector2(r - 0.42f, 1.55f) }, 14, 0.09f, 26f, 334f);
					// A hat of thatch, sticks and hides that has slipped.
					b.Push(V(0f, 1.3f, 0f), V(0f, 0f, look == 0 ? -7f : 8f));
					b.Use(look == 0 ? Surface.Thatch : Surface.Hide);
					b.Turned(Vector3.zero, new[] { new Vector2(r + 0.05f, -0.06f), new Vector2(r + 0.24f, 0.02f), new Vector2(r * 0.62f, 0.75f), new Vector2(0.38f, 1.4f), new Vector2(0.2f, 1.75f), new Vector2(0f, 1.8f) }, 14, 0.09f);
					b.Use(Surface.Timber);
					for (int k = 0; k < (b.Middling ? 9 : 4); k++) { float a = k * 40f + 14f; b.Pole(On(a, r + 0.3f, 0.0f), On(a + 180f, 0.16f, 2f + b.Random.Between(-0.1f, 0.3f)), 0.035f, 0.022f, 0.7f, Surface.Timber, 5); }
					b.Use(Swatch.Leather);
					b.Sheet((u, v) => { float a = 60f + 55f * u, y = 1.05f - 0.8f * v; return On(a, (r + 0.24f) * (1f - y / 1.9f) + 0.17f, y + 0.06f); }, 4, 3);
					b.Pop();
					// The way in: a hole between two crooked posts and a door that was somebody else's.
					for (int k = -1; k <= 1; k += 2) b.Pole(V(k * 0.6f, -0.1f, r - 0.05f), V(k * 0.5f + lean * 0.4f, 1.5f, r - 0.15f), 0.07f, 0.055f, 0.8f, Surface.Timber, 6);
					b.Pole(V(-0.8f + lean * 0.4f, 1.42f, r - 0.02f), V(0.78f + lean * 0.4f, 1.5f, r - 0.02f), 0.06f, 0.05f, 0.7f, Surface.Timber, 6);
					b.Use(Swatch.Soot);
					b.Quad(V(0.98f, 0f, r - 0.45f), V(0.9f, 1.7f, r - 0.45f), V(-0.9f, 1.7f, r - 0.45f), V(-0.98f, 0f, r - 0.45f));
					b.Push(V(-0.55f, 0f, r + 0.02f), V(0f, -38f, 4f));
					for (int k = 0; k < 3; k++) b.Wood(-0.62f + k * 0.21f, 0.02f, -0.02f, -0.43f + k * 0.21f, 1.2f + (k % 2) * 0.12f, 0.02f, 1, Surface.Board);
					b.Pop();
					b.Skull(V(lean * 0.4f, 1.62f, r + 0.05f), 0f, 1.4f, look == 0);
					for (int k = 0; k < (b.Middling ? 3 : 0); k++) b.Bone(On(40f + k * 25f, r + 0.4f, 0.03f), On(50f + k * 25f, r + 0.55f, 0.04f));
					b.Mark(MarkKind.Smoke, V(0f, 3.2f, 0f), 0.35f);
					for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.8f, 0f), V(1.5f, 1.6f, r * 2.1f), 0f, k * 45f);
				});
			}
			list.Add(CampPart.LookoutDeck, Facing.Any, "Lookout Deck", b =>
			{
				const float x = 1.2f, y = 3.2f;
				for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2)
				{
					b.Pole(V(k * (x + 0.28f), -0.2f, s * (x + 0.28f)), V(k * (x - 0.05f), y + 1.05f, s * (x - 0.05f)), 0.1f, 0.075f, 0.25f);
					b.Solid(V(k * (x + 0.13f), y * 0.5f, s * (x + 0.13f)), V(0.24f, y, 0.24f));
				}
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Pole(V(-x - 0.18f, y - 0.2f, x + 0.03f), V(x + 0.18f, y - 0.2f, x + 0.03f), 0.075f, 0.07f, 0.2f);
					if (side != 2)
					{
						b.Pole(V(-x - 0.1f, 0.7f, x + 0.18f), V(x + 0.1f, 2.5f, x + 0.07f), 0.05f, 0.045f, 0.3f, Surface.Timber, 6);
						b.Solid(V(0f, 1.6f, x + 0.12f), V(0.16f, 0.16f, 3.1f), -34.7f, 90f);
					}
					if (side != 2)
					{
						foreach (float up in new[] { 0.5f, 0.98f }) b.Pole(V(-x, y + up, x - 0.03f), V(x, y + up, x - 0.03f), 0.04f, 0.036f, 0.35f, Surface.Timber, 6);
						b.SolidBetween(-x, y, x - 0.1f, x, y + 1f, x + 0.04f);
					}
					b.Use(Swatch.Rope);
					if (b.Fine) b.Round(V(x + 0.02f, y - 0.32f, x + 0.02f), V(x + 0.02f, y - 0.06f, x + 0.02f), 0.13f, 0.13f, 7);
					b.Pop();
				}
				int logs = b.Fine ? 13 : 7;
				for (int k = 0; k < logs; k++)
				{
					float at = -x + 2f * x * (k + 0.5f) / logs, half = x / logs;
					b.Wood(at - half + 0.005f, y - 0.13f, -x - 0.05f, at + half - 0.005f, y, x + 0.05f, 2, Surface.Timber, 0.02f);
				}
				b.SolidBetween(-x, y - 0.15f, -x - 0.05f, x, y, x + 0.05f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(CampPart.Rag, look == 2 ? Facing.Bone : Facing.Any, look == 2 ? "Clan Rag" : $"Camp Banner {i + 1}", b =>
				{
					b.Pole(V(-0.5f, 0f, 0f), V(0.5f, 0f, 0f), 0.022f, 0.02f, 0.2f, Surface.Timber, 5);
					if (look == 2) b.Use(Swatch.BookRed); else b.Use(look == 0 ? Surface.Cloth : Surface.ClothTrim);
					float Wave(float x, float y) => 0.035f * (float)Math.Sin(-y * 3.4f + x * 2.5f) * -y;
					b.Sheet((u, v) => { float x = -0.4f + 0.8f * u, y = 0.01f - v * (look == 2 ? 1.25f + 0.4f * (float)Math.Abs(Math.Sin(u * 8.3f)) : look == 0 ? 1.7f - 0.4f * (1f - (float)Math.Abs(u * 2f - 1f)) : 1.3f + 0.4f * (1f - (float)Math.Abs(u * 2f - 1f))); return V(x, y, Wave(x, y)); }, 8, 8);
					if (look == 2) b.Use(Swatch.Soot); else b.Use(look == 0 ? Surface.ClothTrim : Surface.Cloth);
					for (int s = -1; s <= 1; s += 2) for (int m = 0; m < (look == 2 ? 3 : 1); m++)
					{
						float x = look == 2 ? (m - 1) * 0.17f : 0f, w = look == 2 ? 0.045f : 0.13f;
						Vector3 On(float px, float py) => V(px, py, Wave(px, py) + s * 0.014f);
						Vector3 a = On(x - w, -0.6f), c = On(x + w, -0.6f), top = On(x + (look == 2 ? 0.06f : 0f), -0.35f), low = On(x - (look == 2 ? 0.06f : 0f), look == 2 ? -0.95f : -0.88f);
						b.Triangle(a, c, top); b.Triangle(c, a, low); b.Triangle(c, a, top); b.Triangle(a, c, low);
					}
				});
			}
			list.Add(CampPart.BonePile, Facing.Any, "Bone Pile", b =>
			{
				b.Use(Surface.Earth);
				b.Boulder(V(0f, -0.02f, 0f), V(0.85f, 0.12f, 0.65f), 0.3f, 4, 0f);
				for (int k = 0; k < (b.Fine ? 14 : b.Middling ? 7 : 3); k++)
				{
					float a = b.Random.Between(0f, 360f);
					Vector3 at = On(b.Random.Between(0f, 360f), b.Random.Between(0.05f, 0.55f), 0.1f + b.Random.Between(0f, 0.16f));
					b.Bone(at, at + On(a, b.Random.Between(0.22f, 0.42f), b.Random.Between(-0.04f, 0.1f)), b.Random.Between(0.016f, 0.026f));
				}
				for (int k = 0; k < (b.Middling ? 5 : 2); k++) for (int s = -1; s <= 1; s += 2)
				{
					b.Use(Surface.Bone);
					Vector3 spine = V(-0.35f + k * 0.17f, 0.1f, -0.25f);
					b.Tube(new[] { spine, spine + V(0.02f, 0.28f, s * 0.17f), spine + V(0.05f, 0.46f, s * 0.12f) }, 1f, 5, new[] { 0.022f, 0.02f, 0.006f });
				}
				b.Skull(V(0.52f, 0.2f, 0.25f), 40f, 1.7f, true);
				b.Skull(V(-0.45f, 0.18f, 0.4f), -20f, 1.1f);
				b.Skull(V(0.05f, 0.27f, 0.32f), 10f, 1.1f);
				b.Solid(V(0f, 0.2f, 0f), V(1.1f, 0.4f, 0.8f));
			});
		}
	}
}
