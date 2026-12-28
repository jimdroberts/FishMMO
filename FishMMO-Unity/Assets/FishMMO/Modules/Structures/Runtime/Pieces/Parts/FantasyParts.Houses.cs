using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Houses in one piece: a mushroom, a troll's den, a hut on legs, a beast's maw, a goblin slab and what stands beside them.</summary>
	internal static partial class FantasyParts
	{
		/// <summary>How high the floor of the hut on legs lies.</summary>
		internal const float HutFloor = 3.4f;

		private static void AddHouses(List<BuiltinPiece> list)
		{
			void House(Facing make, string name, Surface cap, Swatch? colour) => list.Add(FantasyPart.MushroomHouse, make, name, b =>
			{
				var stem = new[] { P(3.5f, -0.5f), P(3.15f, 0.3f), P(2.85f, 1.3f), P(2.75f, 2.4f), P(2.9f, 3.3f) };
				var room = new[] { P(2.6f, 0f), P(2.5f, 1.3f), P(2.45f, 2.4f), P(2.2f, 3.1f), P(1.3f, 3.6f), P(0f, 3.75f) };
				Drum(b, stem, room, 0.72f, 2.3f, Surface.Plaster, Surface.Plaster);
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, new[] { P(2.62f, -0.4f), P(2.62f, 0f), P(0f, 0f) }, b.Sides(20), 0f, 360f, 20f);
				b.SolidBetween(-2.5f, -0.5f, -2.5f, 2.5f, 0f, 2.5f);
				// The cap: gills below, skin above, its rim drooping unevenly.
				b.Use(Surface.Canvas);
				int sides = b.Sides(30);
				b.Lathe(Vector3.zero, new[] { P(2.75f, 3.15f), P(4.1f, 2.85f), P(5.3f, 2.95f) }, sides);
				if (b.Middling) for (int i = 0; i < sides; i++)
				{
					float a = 360f * (i + 0.5f) / sides;
					b.Beam(Round(a, 2.8f, 3.05f), Round(a, 5.15f, 2.85f), 0.035f, 0.22f, up, 0f);
				}
				if (colour != null) b.Use(colour.Value); else b.Use(cap);
				b.Lathe(Vector3.zero, new[] { P(5.3f, 2.93f), P(5.45f, 3.15f), P(5.15f, 3.9f), P(4.2f, 5f), P(2.8f, 5.9f), P(1.3f, 6.45f), P(0f, 6.6f) }, sides, 0f, 360f, 70f);
				b.Use(Swatch.Cream);
				if (b.Middling) for (int i = 0; i < 17; i++)
				{
					float a = 137.5f * i, t = (i + 0.5f) / 17f, r = 0.4f + 4.6f * (float)Math.Sqrt(t);
					float y = CapHeight(r), size = b.Random.Between(0.22f, 0.5f);
					b.Push(Round(a, r, y - 0.04f), new Vector3(0f, a, 0f));
					b.Push(Vector3.zero, new Vector3((float)(Math.Atan2(CapHeight(r - 0.2f) - CapHeight(r + 0.2f), 0.4f) * 180.0 / Math.PI), 0f, 0f));
					b.Lathe(Vector3.zero, new[] { P(size, 0f), P(size * 0.85f, 0.07f), P(size * 0.4f, 0.12f), P(0f, 0.13f) }, 10);
					b.Pop();
					b.Pop();
				}
				// A round oak frame at the door, round windows, a stove pipe out of the cap.
				b.Push(V(0f, 0f, 2.95f));
				b.Use(Surface.Furniture);
				DoorFrame(b, Pointed(0.72f, 1.6f, 2.35f, 5), 0.16f, -0.35f, 0.3f);
				b.Pop();
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 0.72f : -0.92f, 0f, 2.6f, k > 0 ? 0.92f : -0.72f, 2.2f, 3.3f);
				foreach (float a in new[] { 62f, 298f, 180f })
				{
					for (int side = 0; side < 2; side++)
					{
						b.Push(Round(a, side == 0 ? 2.84f : 2.48f, 1.55f), new Vector3(0f, side == 0 ? a : a + 180f, 0f));
						b.Use(Swatch.FlowerYellow);
						b.Extrude(Disc(0f, 0f, 0.4f, b.Sides(16)), -0.05f, 0.06f, 0f, -1, false);
						DoorRing(b, V(0f, 0f, 0.07f), 0.42f, 0.07f);
						b.Beam(V(-0.4f, 0f, 0.07f), V(0.4f, 0f, 0.07f), 0.05f, 0.05f, up, 0f);
						b.Beam(V(0f, -0.4f, 0.07f), V(0f, 0.4f, 0.07f), 0.05f, 0.05f, front, 0f);
						b.Pop();
					}
					b.Mark(MarkKind.Window, Round(a, 3.2f, 1.55f), 0.7f);
				}
				b.Use(Swatch.Clay);
				b.Tube(new[] { V(1.9f, 5.6f, -1.6f), V(2f, 7f, -1.7f), V(2.35f, 7.5f, -1.75f) }, 0.24f, 9);
				b.Lathe(V(2.4f, 7.45f, -1.76f), new[] { P(0.27f, 0f), P(0.36f, 0.1f), P(0.36f, 0.3f), P(0.2f, 0.42f), P(0f, 0.42f) }, 9);
				b.Mark(MarkKind.Smoke, V(2.4f, 8f, -1.76f), 0.7f);
				if (!b.Middling) return;
				b.Use(Surface.Moss);
				for (int i = 0; i < 9; i++) { float a = 35f + 290f * i / 8f; b.Boulder(Round(a, 3.35f, -0.12f), V(0.6f, 0.35f, 0.45f), 0.3f, 4); }
			}).Ruin = b =>
			{
				RingRuin(b, 3f, 2.5f, 17f, -0.5f, 2.3f, Surface.Plaster);
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, new[] { P(2.62f, -0.4f), P(2.62f, 0f), P(0f, 0f) }, b.Sides(20), 0f, 360f, 20f);
				b.SolidBetween(-2.5f, -0.5f, -2.5f, 2.5f, 0f, 2.5f);
				b.SolidBetween(-0.75f, -0.5f, 2.4f, 0.75f, 0f, 3f);
			};
			House(Facing.Any, "Mushroom House Red", Surface.Cloth, Swatch.Red);
			House(Facing.Timber, "Mushroom House Brown", Surface.Hide, null);
			House(Facing.Cloth, "Mushroom House Violet", Surface.Cloth, Swatch.Purple);

			void Mushroom(Facing make, string name, Swatch colour, bool glow) => list.Add(FantasyPart.Mushroom, make, name, b =>
			{
				float lean = b.Random.Between(-0.12f, 0.12f);
				b.Use(Surface.Plaster);
				b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.2f, 0f), V(lean, 0.7f, 0f), V(lean * 0.4f, 1.5f, 0f) }, 4) : new List<Vector3> { V(0f, -0.2f, 0f), V(lean * 0.4f, 1.5f, 0f) }, 0.17f, 9, b.Fine ? new[] { 1.6f, 1.35f, 1.15f, 1.05f, 1f, 0.95f, 0.9f, 0.88f, 0.9f } : null);
				b.Lathe(V(lean * 0.6f, 1.02f, 0f), new[] { P(0.16f, 0.1f), P(0.3f, 0f), P(0.31f, 0.02f), P(0.17f, 0.16f) }, 10);
				b.Push(V(lean * 0.4f, 1.42f, 0f));
				if (glow) b.Use(Surface.Glow); else b.Use(Surface.Canvas);
				b.Lathe(Vector3.zero, new[] { P(0.12f, 0.08f), P(0.85f, 0f) }, b.Sides(16));
				b.Use(colour);
				b.Lathe(Vector3.zero, new[] { P(0.85f, -0.01f), P(0.88f, 0.06f), P(0.74f, 0.32f), P(0.42f, 0.52f), P(0f, 0.6f) }, b.Sides(16), 0f, 360f, 70f);
				b.Use(Swatch.Cream);
				if (b.Fine) for (int i = 0; i < 9; i++) { float t = (i + 0.4f) / 9f; b.Ball(Round(137.5f * i, 0.78f * (float)Math.Sqrt(t), 0.6f - 0.5f * t * t), V(0.08f, 0.035f, 0.08f), 6); }
				b.Pop();
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1.5f, 0.2f);
				if (glow) b.Mark(MarkKind.Magic, V(0f, 1.2f, 0f), 0.7f);
			});
			Mushroom(Facing.Any, "Tall Mushroom Red", Swatch.Red, false);
			Mushroom(Facing.Timber, "Tall Mushroom Brown", Swatch.Leather, false);
			Mushroom(Facing.Cloth, "Tall Mushroom Violet", Swatch.Purple, true);

			list.Add(FantasyPart.TrollDen, Facing.Any, "Troll Den", b =>
			{
				var outer = new[] { P(6.1f, -0.5f), P(5.8f, 0.9f), P(5.5f, 2.5f), P(4.8f, 4.1f), P(3.2f, 5.4f), P(1.2f, 6f), P(0f, 6.1f) };
				var inner = new[] { P(4.3f, 0f), P(4.4f, 0.9f), P(4.2f, 2.5f), P(3.5f, 3.8f), P(2.1f, 4.6f), P(0f, 4.9f) };
				Drum(b, outer, inner, 1.3f, 3f, Surface.Rock, Surface.Rock, 20, 60f, 3.4f);
				b.Use(Surface.Earth);
				b.Lathe(Vector3.zero, new[] { P(4.45f, -0.4f), P(4.45f, 0f), P(0f, 0f) }, b.Sides(18), 0f, 360f, 20f);
				b.SolidBetween(-3.6f, -0.5f, -3.6f, 3.6f, 0f, 3.6f);
				b.SolidBetween(-1.5f, -0.5f, 3.4f, 1.5f, 0f, 4.4f);
				b.Use(Surface.Rock);
				// Boulders heaped over it; two lean together over the way in.
				for (int i = 0; i < 15; i++)
				{
					float a = 38f + 284f * i / 14f + b.Random.Between(-6f, 6f), y = i % 3 * 1.6f + b.Random.Between(-0.2f, 0.5f);
					Vector3 half = V(b.Random.Between(0.9f, 1.7f), b.Random.Between(0.9f, 1.5f), b.Random.Between(0.7f, 1.2f));
					b.Boulder(Round(a, At(outer, y) - 0.25f, y), half, 0.5f, b.Fine ? 6 : 4);
					if (i % 3 < 2) b.Solid(Round(a, At(outer, y) - 0.2f, Math.Max(y, half.y * 0.5f)), V(half.x * 1.9f, half.y * 1.9f, half.z * 2.1f), 0f, a);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.Hexa(new[] { V(k * 1.9f - 0.6f, -0.5f, 4.9f), V(k * 1.9f + 0.6f, -0.5f, 4.9f), V(k * 1.45f - 0.55f, 3.2f, 5f), V(k * 1.45f + 0.55f, 3.2f, 5f), V(k * 1.95f - 0.55f, -0.5f, 6.2f), V(k * 1.95f + 0.55f, -0.5f, 6.2f), V(k * 1.5f - 0.4f, 3.1f, 6f), V(k * 1.5f + 0.4f, 3.1f, 6f) }, 0.12f);
					b.SolidBetween(k > 0 ? 1.3f : -2.4f, 0f, 4.9f, k > 0 ? 2.4f : -1.3f, 3f, 6.2f);
				}
				b.SolidBetween(2.9f, 0f, 3.9f, 4.95f, 1.3f, 6.9f);
				b.Hexa(new[] { V(-2.5f, 3f, 4.7f), V(2.6f, 3.15f, 4.7f), V(-2.1f, 4.1f, 4.6f), V(2.2f, 4f, 4.6f), V(-2.4f, 3.05f, 6.3f), V(2.4f, 3.2f, 6.2f), V(-1.8f, 3.9f, 5.8f), V(1.9f, 3.8f, 5.8f) }, 0.15f);
				b.Use(Surface.Moss);
				b.Boulder(V(0f, 5.95f, 0f), V(2.6f, 0.4f, 2.6f), 0.3f, 6);
				if (b.Middling) for (int i = 0; i < 6; i++) { float a = 50f + 52f * i; b.Boulder(Round(a, 4.5f, 4.45f), V(1.1f, 0.35f, 0.9f), 0.3f, 4); }
				// Ribs and skulls are what it leaves of visitors.
				Skull(b, V(-1.5f, 3.95f, 5.75f), -12f, 2.6f);
				Skull(b, V(1.35f, 4.05f, 5.8f), 16f, 2.2f);
				b.Use(Surface.Bone);
				if (b.Middling) for (int i = 0; i < 4; i++) Horn(b, new[] { V(3.1f + 0.35f * i, -0.2f, 5.9f), V(3.05f + 0.35f * i, 0.75f, 6.2f), V(3.2f + 0.35f * i, 1.2f, 6.75f) }, 0.07f, 5);
			}).Ruin = b =>
			{
				RingRuin(b, 5.7f, 4.35f, 17.5f, -0.5f, 3f, Surface.Rock, 0.8f);
				b.Use(Surface.Earth);
				b.Lathe(Vector3.zero, new[] { P(4.45f, -0.4f), P(4.45f, 0f), P(0f, 0f) }, b.Sides(18), 0f, 360f, 20f);
				b.SolidBetween(-3.6f, -0.5f, -3.6f, 3.6f, 0f, 3.6f);
				b.SolidBetween(-1.5f, -0.5f, 3.4f, 1.5f, 0f, 5f);
			};

			list.Add(FantasyPart.HutOnLegs, Facing.Any, "Hut on Legs", b =>
			{
				float f = HutFloor;
				Legs(b);
				// The hut: crooked logs on a floor that sticks out in front.
				b.Use(Surface.Timber);
				b.Box(-2.4f, f - 0.24f, -2.3f, 2.4f, f, 3.5f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(-2.4f, f - 0.24f, -2.3f, 2.4f, f, 3.5f);
				for (int i = 0; i < 4 && b.Middling; i++) b.Beam(V(-2.55f, f - 0.34f, -1.9f + 1.6f * i), V(2.55f, f - 0.34f, -1.95f + 1.6f * i), 0.2f, 0.2f, up, 0.02f);
				b.Use(Surface.Planks);
				const float wide = 2.15f, high = 2.5f;
				b.Box(-wide, f, -2.15f, -wide + 0.14f, f + high, 2.1f, 0f, 1, Faces.Ends);
				b.Box(wide - 0.14f, f, -2.15f, wide, f + high, 2.1f, 0f, 1, Faces.Ends);
				var gable = new[] { P(-wide, f), P(-0.6f, f), P(-0.62f, f + 2.15f), P(0.62f, f + 2.25f), P(0.6f, f), P(wide, f), P(wide, f + high), P(0f, f + 4.3f), P(-wide, f + high) };
				b.Extrude(gable, 1.96f, 2.1f);
				b.Extrude(new[] { P(-wide, f), P(wide, f), P(wide, f + high), P(0f, f + 4.3f), P(-wide, f + high) }, -2.15f, -2.01f);
				b.SolidBetween(-wide, f, -2.15f, -wide + 0.16f, f + high, 2.1f);
				b.SolidBetween(wide - 0.16f, f, -2.15f, wide, f + high, 2.1f);
				b.SolidBetween(-wide, f, -2.15f, wide, f + high, -2f);
				b.SolidBetween(-wide, f, 1.96f, -0.6f, f + high, 2.1f);
				b.SolidBetween(0.6f, f, 1.96f, wide, f + high, 2.1f);
				b.SolidBetween(-0.6f, f + 2.2f, 1.96f, 0.6f, f + high, 2.1f);
				b.Push(V(0f, f, 2.03f));
				b.Opening(-0.6f, 0f, 0.6f, 2.15f);
				b.Pop();
				b.Use(Surface.Log);
				if (b.Middling) for (int i = 0; i < 7; i++)
				{
					float y = f + 0.17f + 0.35f * i;
					b.Round(V(-wide - 0.04f, y, -2.45f), V(-wide - 0.02f, y + b.Random.Between(-0.04f, 0.04f), 2.4f), 0.17f, 0.16f, 7);
					b.Round(V(wide + 0.04f, y, -2.45f), V(wide + 0.02f, y + b.Random.Between(-0.04f, 0.04f), 2.4f), 0.17f, 0.16f, 7);
				}
				// A roof with a swayed ridge, thatch hanging low.
				b.Use(Surface.Thatch);
				for (int k = -1; k <= 1; k += 2)
				{
					var low = new List<Vector3>();
					var top = new List<Vector3>();
					for (int i = 0; i <= 6; i++)
					{
						float z = (-2.9f + 6f * i / 6f) * k, sag = 0.28f * (float)Math.Sin(i / 6f * Math.PI);
						low.Add(V(k * 2.95f, f + 1.85f + 0.12f * (float)Math.Sin(i * 2.1f), z));
						top.Add(V(0f, f + 4.75f - sag + (z > 0f ? 0.25f * z / 3f : 0f), z));
					}
					b.Plank(low, top, 0.28f);
				}
				b.Use(Surface.Moss);
				if (b.Middling) for (int i = 0; i < 5; i++) { float t = b.Random.Between(0.2f, 0.9f), k = i % 2 == 0 ? 1f : -1f; b.Boulder(V(k * 2.95f * (1f - t), f + 1.9f + 2.8f * t, b.Random.Between(-2f, 2f)), V(0.6f, 0.16f, 0.6f), 0.3f, 4); }
				b.Use(Surface.Bone);
				Horn(b, new[] { V(0f, f + 4.7f, 2.9f), V(0.1f, f + 5.4f, 3.1f), V(0f, f + 6f, 2.7f) }, 0.12f, 6);
				Skull(b, V(0f, f + 3.1f, 2.18f), 0f, 3f);
				// A crooked chimney.
				b.Use(Surface.Rock);
				b.Worn(-2.95f, f + 0.2f, -1.6f, -2.2f, f + 3.6f, -0.6f, 0.08f, 0.05f);
				b.Worn(-2.85f, f + 3.55f, -1.5f, -2.35f, f + 5.4f, -0.75f, 0.08f, 0.05f);
				b.Use(Swatch.Clay);
				b.Lathe(V(-2.6f, f + 5.35f, -1.12f), new[] { P(0.16f, 0f), P(0.2f, 0.4f), P(0f, 0.4f) }, 8);
				b.Mark(MarkKind.Smoke, V(-2.6f, f + 5.9f, -1.12f), 0.8f);
				foreach (float x in new[] { -wide - 0.2f, wide + 0.2f })
				{
					float k = x > 0f ? 1f : -1f;
					for (int side = 0; side < 2; side++)
					{
						b.Push(V(side == 0 ? x : x - k * 0.36f, f + 1.45f, 0.5f), new Vector3(0f, side == 0 ? k * 90f : k * -90f, 0f));
						b.Use(Swatch.FlowerYellow);
						b.Box(-0.38f, -0.36f, -0.02f, 0.38f, 0.36f, 0.03f);
						b.Use(Surface.Timber);
						b.Box(-0.46f, -0.44f, -0.02f, 0.46f, -0.36f, 0.09f, 0.01f, 0);
						b.Box(-0.46f, 0.36f, -0.02f, 0.46f, 0.45f, 0.09f, 0.01f, 0);
						foreach (float u in new[] { -0.42f, 0f, 0.42f }) b.Box(u - 0.035f, -0.4f, -0.02f, u + 0.035f, 0.4f, 0.07f, 0.008f, 1);
						b.Pop();
					}
					b.Mark(MarkKind.Window, V(x + k * 0.3f, f + 1.45f, 0.5f), 0.7f);
				}
				// Rails along the porch, open where the stair comes up.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 2.3f, f + 0.95f, 2.1f), V(k * 2.3f, f + 0.92f, 3.42f), 0.07f, 0.08f, up, 0.01f);
					b.Beam(V(k * 2.3f, f, 3.4f), V(k * 2.3f, f + 1.02f, 3.4f), 0.1f, 0.1f, front, 0.01f);
					b.Beam(V(k * 0.72f, f, 3.4f), V(k * 0.72f, f + 1.02f, 3.4f), 0.1f, 0.1f, front, 0.01f);
					b.Beam(V(k * 2.3f, f + 0.95f, 3.4f), V(k * 0.72f, f + 0.95f, 3.4f), 0.07f, 0.08f, up, 0.01f);
					b.Beam(V(k * 2.3f, f + 0.5f, 3.4f), V(k * 0.72f, f + 0.5f, 3.4f), 0.05f, 0.06f, up, 0.01f);
					b.SolidBetween(k * 2.3f - 0.06f, f, 2.1f, k * 2.3f + 0.06f, f + 1f, 3.5f);
					b.SolidBetween(k > 0 ? 0.67f : -2.35f, f, 3.34f, k > 0 ? 2.35f : -0.67f, f + 1f, 3.46f);
				}
			}).Ruin = b =>
			{
				Legs(b);
				b.Use(Surface.Timber);
				b.Box(-1.7f, HutFloor - 0.24f, -1.2f, 1.9f, HutFloor, 1.1f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(-1.7f, HutFloor - 0.24f, -1.2f, 1.9f, HutFloor, 1.1f);
				for (int i = 0; i < 4; i++) b.Beam(V(-1.5f + 0.9f * i, HutFloor - 0.1f, -1.1f), V(-1.6f + 0.95f * i, HutFloor + b.Random.Between(0.5f, 1.5f), -1.15f), 0.16f, 0.14f, front, 0.015f);
			};

			void Stair(Facing make, string name, Surface body) => list.Add(FantasyPart.HutStair, make, name, b =>
			{
				// 3.4 m up in 17 steps, the foot at +z, the head at z = 0.
				const int steps = 17;
				const float run = 0.3f;
				b.Ramp(0.6f, steps * run + 0.15f, 0f, 0f, HutFloor, 0.25f);
				b.Use(body);
				bool stone = make == Facing.Stone;
				for (int i = 1; i < steps; i++)
				{
					float y = 0.2f * i, z = run * (steps - i);
					if (stone) b.Worn(-0.62f, Math.Max(-0.3f, y - 0.42f), z - 0.02f, 0.62f, y, z + run + 0.03f, 0.02f, 0.02f);
					else b.Box(-0.6f, y - 0.06f, z, 0.6f, y, z + run + 0.03f, 0.012f, 0, Faces.None, true);
				}
				if (stone) return;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.6f, 0.02f, 5.1f), V(k * 0.6f, HutFloor - 0.16f, 0.02f), 0.08f, 0.26f, up, 0.012f);
					for (int i = 0; i < 9; i++) { float z = 5.1f * (i + 0.5f) / 9f, y = (5.1f - z) / 5.1f * HutFloor; b.Solid(V(k * 0.64f, y + 0.42f, z), V(0.08f, 1.15f, 0.62f)); }
					if (!b.Middling) continue;
					foreach (float z in new[] { 4.9f, 2.6f, 0.25f }) { float y = (5.1f - z) / 5.1f * HutFloor; b.Beam(V(k * 0.62f, y - 0.1f, z), V(k * 0.62f, y + 0.95f, z), 0.08f, 0.08f, front, 0.01f); }
					b.RopeLine(V(k * 0.62f, 1.02f, 4.9f), V(k * 0.62f, 2.55f, 2.6f), 0.1f, 0.022f, 6);
					b.RopeLine(V(k * 0.62f, 2.55f, 2.6f), V(k * 0.62f, 4.1f, 0.25f), 0.1f, 0.022f, 6);
				}
			});
			Stair(Facing.Any, "Hut Stair", Surface.Timber);
			Stair(Facing.Stone, "Rough Stair", Surface.Rock);

			void Maw(Facing make, string name, Surface skin, Surface mound) => list.Add(FantasyPart.BeastMaw, make, name, b =>
			{
				// Terraces, one on another, half taken back by the forest.
				var outer = new[] { P(5.95f, -0.5f), P(5.8f, 1.2f), P(5.25f, 1.24f), P(5.15f, 2.45f), P(4.5f, 2.49f), P(4.4f, 3.6f), P(3.5f, 3.64f), P(3.4f, 4.6f), P(2.2f, 4.64f), P(2.1f, 5.4f), P(0f, 5.45f) };
				var inner = new[] { P(4f, 0f), P(4f, 0.9f), P(3.9f, 2.4f), P(3.1f, 3.5f), P(1.6f, 4.3f), P(0f, 4.5f) };
				Drum(b, outer, inner, 1.15f, 2.7f, mound, Surface.Carved, 24, 60f, 3f);
				for (int i = 1; i < 12; i++) b.Solid(Round(30f * i, 5.55f, 0.85f), V(3.2f, 1.9f, 1f), 0f, 30f * i);
				b.Use(Surface.Flagstone);
				b.Lathe(Vector3.zero, new[] { P(4.05f, -0.4f), P(4.05f, 0f), P(0f, 0f) }, b.Sides(20), 0f, 360f, 20f);
				b.SolidBetween(-3.4f, -0.5f, -3.4f, 3.4f, 0f, 3.4f);
				b.SolidBetween(-1.4f, -0.5f, 3f, 1.4f, 0f, 4.2f);
				b.Use(skin);
				// The jaws: a snout over the way in, cheeks beside it, a tongue of stone in front.
				b.Hexa(new[] { V(-2.1f, 2.65f, 4f), V(2.1f, 2.65f, 4f), V(-2f, 4.7f, 3.4f), V(2f, 4.7f, 3.4f), V(-1.35f, 2.75f, 6.6f), V(1.35f, 2.75f, 6.6f), V(-0.95f, 3.75f, 6.5f), V(0.95f, 3.75f, 6.5f) }, 0.18f);
				b.Boulder(V(0f, 3.72f, 6.5f), V(0.62f, 0.36f, 0.36f), 0.12f, 6);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Hexa(new[] { V(k > 0 ? 1.2f : -2.5f, -0.5f, 4f), V(k > 0 ? 2.5f : -1.2f, -0.5f, 4f), V(k > 0 ? 1.25f : -2.3f, 3.2f, 3.8f), V(k > 0 ? 2.3f : -1.25f, 3.2f, 3.8f), V(k > 0 ? 1.3f : -2.1f, -0.5f, 5.9f), V(k > 0 ? 2.1f : -1.3f, -0.5f, 5.9f), V(k > 0 ? 1.35f : -2f, 2.9f, 5.7f), V(k > 0 ? 2f : -1.35f, 2.9f, 5.7f) }, 0.12f);
					b.SolidBetween(k > 0 ? 1.2f : -2.5f, 0f, 4f, k > 0 ? 2.5f : -1.2f, 3f, 5.9f);
					// Ears, brows, whisker pads.
					b.Hexa(new[] { V(k * 2f - 0.55f, 4.4f, 2.9f), V(k * 2f + 0.55f, 4.4f, 2.9f), V(k * 2.35f - 0.12f, 5.9f, 2.8f), V(k * 2.35f + 0.12f, 5.9f, 2.8f), V(k * 2f - 0.55f, 4.3f, 3.6f), V(k * 2f + 0.55f, 4.3f, 3.6f), V(k * 2.35f - 0.1f, 5.85f, 3.1f), V(k * 2.35f + 0.1f, 5.85f, 3.1f) }, 0.1f);
					b.Beam(V(k * 0.35f, 4.25f, 5.0f), V(k * 1.95f, 4.95f, 4.1f), 0.42f, 0.4f, up, 0.1f);
					b.Boulder(V(k * 0.7f, 3.05f, 6.45f), V(0.6f, 0.42f, 0.42f), 0.12f, 6);
				}
				b.Use(Swatch.Ember);
				for (int k = -1; k <= 1; k += 2) { b.Ball(V(k * 1.15f, 4.2f, 4.95f), V(0.34f, 0.24f, 0.24f), 10); b.Mark(MarkKind.Magic, V(k * 1.15f, 4.2f, 5.3f), 0.8f, new Color32(255, 140, 40, 255)); }
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2)
				{
					Horn(b, new[] { V(k * 1.0f, 3f, 6.3f), V(k * 1.05f, 2.4f, 6.45f), V(k * 0.95f, 1.75f, 6.35f) }, 0.2f, 7);
					Horn(b, new[] { V(k * 1.25f, 0.2f, 6f), V(k * 1.28f, 0.85f, 6.1f), V(k * 1.2f, 1.35f, 6f) }, 0.17f, 7);
					if (b.Middling) for (int i = 0; i < 4; i++) Horn(b, new[] { V(k * (1.3f + 0.05f * i), 2.95f, 5.75f - 0.42f * i), V(k * (1.28f + 0.05f * i), 2.65f, 5.75f - 0.42f * i), V(k * (1.24f + 0.05f * i), 2.42f, 5.72f - 0.42f * i) }, 0.09f, 5);
				}
				for (int i = 0; i < 4 && b.Middling; i++) Horn(b, new[] { V(-0.51f + 0.34f * i, 2.8f, 6.45f), V(-0.51f + 0.34f * i, 2.55f, 6.5f), V(-0.5f + 0.34f * i, 2.38f, 6.45f) }, 0.08f, 5);
				b.Use(Surface.Cloth);
				b.Box(-1.05f, -0.1f, 4f, 1.05f, 0.015f, 6.5f, 0.01f);
				b.SolidBetween(-1.3f, -0.5f, 4f, 1.3f, 0f, 6.6f);
				if (!b.Middling) return;
				b.Use(Surface.Moss);
				for (int i = 0; i < 22; i++)
				{
					int step = i % 4;
					float a = b.Random.Between(32f, 328f), r = step == 0 ? 5.5f : step == 1 ? 4.8f : step == 2 ? 3.95f : 2.8f, y = step == 0 ? 1.2f : step == 1 ? 2.45f : step == 2 ? 3.6f : 4.6f;
					b.Push(Round(a, r, y), new Vector3(0f, a, 0f));
					b.Boulder(Vector3.zero, V(b.Random.Between(0.7f, 1.5f), 0.14f, 0.36f), 0.35f, 5);
					// It hangs over the edge.
					if (i % 3 == 0) b.Boulder(V(0f, -0.35f, 0.38f), V(b.Random.Between(0.4f, 0.8f), 0.5f, 0.1f), 0.4f, 4);
					b.Pop();
				}
				b.Use(Surface.Leaves);
				for (int i = 0; i < 9; i++) { float a = 40f + 280f * i / 8f; b.Boulder(Round(a, i % 2 == 0 ? 5.55f : 3.95f, i % 2 == 0 ? 1.45f : 3.85f), V(0.6f, 0.45f, 0.5f), 0.45f, 4); }
			}).Ruin = b =>
			{
				RingRuin(b, 5.4f, 4f, 17f, -0.5f, 2.6f, Surface.Carved, 0.6f);
				b.Use(Surface.Flagstone);
				b.Lathe(Vector3.zero, new[] { P(4.05f, -0.4f), P(4.05f, 0f), P(0f, 0f) }, b.Sides(20), 0f, 360f, 20f);
				b.SolidBetween(-3.4f, -0.5f, -3.4f, 3.4f, 0f, 3.4f);
				b.SolidBetween(-1.4f, -0.5f, 3f, 1.4f, 0f, 5.4f);
				// The lower jaw still stands.
				b.Use(skin);
				for (int k = -1; k <= 1; k += 2) Stump(b, k > 0 ? 1.3f : -2.4f, k > 0 ? 2.4f : -1.3f, 5.1f, 6f, b.Random.Between(0.8f, 2.2f), false);
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2) Horn(b, new[] { V(k * 1.25f, 0f, 6.1f), V(k * 1.28f, 0.85f, 6.2f), V(k * 1.2f, 1.35f, 6.1f) }, 0.17f, 7);
			};
			Maw(Facing.Any, "Beast Maw", Surface.Carved, Surface.Carved);
			Maw(Facing.Stone, "Basalt Maw", Surface.Basalt, Surface.Basalt);

			list.Add(FantasyPart.Hearthstones, Facing.Any, "Hearthstones", b =>
			{
				// Three carved stones round the fire carry the griddle.
				for (int i = 0; i < 3; i++)
				{
					b.Push(Round(120f * i, 0.4f), new Vector3(0f, 120f * i, 0f));
					b.Use(Surface.Carved);
					b.Worn(-0.15f, -0.06f, -0.12f, 0.15f, 0.42f, 0.12f, 0.03f, 0.05f);
					if (b.Middling) { b.Ball(V(0f, 0.27f, 0.12f), V(0.1f, 0.1f, 0.05f), 8); b.Use(Swatch.Soot); for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.04f, 0.29f, 0.165f), V(0.017f, 0.017f, 0.01f), 5); b.Box(-0.05f, 0.21f, 0.155f, 0.05f, 0.226f, 0.172f); }
					b.Pop();
				}
				b.Use(Swatch.Clay);
				b.Lathe(V(0f, 0.42f, 0f), new[] { P(0f, 0f), P(0.48f, 0.02f), P(0.52f, 0.06f), P(0.48f, 0.055f), P(0f, 0.04f) }, b.Sides(20));
				b.Use(Swatch.Bread);
				foreach (Vector3 at in new[] { V(-0.17f, 0.47f, 0.1f), V(0.17f, 0.47f, 0.06f), V(0f, 0.47f, -0.2f) }) b.Lathe(at, new[] { P(0.12f, 0f), P(0.12f, 0.012f), P(0f, 0.016f) }, 11);
				b.Use(Surface.Log);
				for (int i = 0; i < 3; i++) b.Round(Round(60f + 120f * i, 0.75f, 0.04f), Round(60f + 120f * i, 0.08f, 0.1f), 0.045f, 0.04f, 6);
				b.Use(Swatch.Ember);
				b.Boulder(V(0f, 0.03f, 0f), V(0.2f, 0.09f, 0.2f), 0.4f, 4);
				b.Use(Swatch.Flame);
				for (int i = 0; i < 4; i++) b.Lathe(Round(90f * i, 0.09f, 0.06f), new[] { P(0.05f, 0f), P(0.04f, 0.1f), P(0f, 0.28f) }, 5);
				b.Mark(MarkKind.Fire, V(0f, 0.3f, 0f), 0.7f);
				b.SolidBetween(-0.45f, 0f, -0.45f, 0.45f, 0.45f, 0.45f);
			});

			list.Add(FantasyPart.GoblinSlab, Facing.Any, "Goblin Slab", b =>
			{
				// A rough slab over a pier of piled boulders; laid end to end they make a bridge, 4 m each.
				b.Use(Surface.Rock);
				for (int i = 0; i < 9; i++)
				{
					float y = 0.35f + 0.62f * (i / 3), a = 120f * i + 40f * (i / 3);
					b.Boulder(Round(a, 0.55f - 0.1f * (i / 3), y), V(b.Random.Between(0.65f, 0.9f), 0.45f, b.Random.Between(0.65f, 0.9f)), 0.45f, b.Fine ? 6 : 4, i < 3 ? -0.3f : float.NegativeInfinity);
				}
				b.Worn(-1.25f, 2f, -2.02f, 1.25f, 2.4f, 2.02f, 0.09f, 0.08f);
				b.SolidBetween(-1.2f, 2f, -2.02f, 1.2f, 2.4f, 2.02f);
				b.SolidBetween(-0.85f, -0.3f, -0.85f, 0.85f, 2f, 0.85f);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 1.12f, 2.3f, 1.7f), V(k * 1.22f, 3.35f + 0.1f * k, 1.75f), 0.09f, 0.09f, front, 0.01f);
				for (int k = -1; k <= 1; k += 2) b.Solid(V(k * 1.17f, 2.85f, 1.72f), V(0.12f, 1f, 0.12f));
				b.Use(Surface.Bone);
				Skull(b, V(1.22f, 3.5f, 1.76f), 10f, 1.5f);
			}).Ruin = b =>
			{
				b.Use(Surface.Rock);
				for (int i = 0; i < 7; i++) b.Boulder(Round(120f * i + 40f * (i / 3), 0.6f - 0.1f * (i / 3), 0.35f + 0.6f * (i / 3)), V(0.8f, 0.45f, 0.75f), 0.45f, b.Fine ? 6 : 4, i < 3 ? -0.3f : float.NegativeInfinity);
				b.SolidBetween(-0.85f, -0.3f, -0.85f, 0.85f, 1.2f, 0.85f);
			};

			list.Add(FantasyPart.OrcTotem, Facing.Any, "Clan Totem", b =>
			{
				b.Use(Surface.Log);
				b.Round(V(0f, -0.4f, 0f), V(0f, 3.9f, 0f), 0.36f, 0.27f, 9);
				for (int i = 0; i < 3; i++)
				{
					// Three faces, each angrier than the one below.
					float y = 0.75f + 1.15f * i;
					b.Use(Surface.Timber);
					b.Beam(V(-0.33f, y + 0.42f, 0.27f), V(0f, y + 0.3f, 0.36f), 0.12f, 0.14f, up, 0.02f);
					b.Beam(V(0.33f, y + 0.42f, 0.27f), V(0f, y + 0.3f, 0.36f), 0.12f, 0.14f, up, 0.02f);
					b.Box(-0.08f, y - 0.05f, 0.24f, 0.08f, y + 0.24f, 0.46f, 0.03f);
					b.Use(Swatch.Red);
					for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.17f, y + 0.18f, 0.28f), V(0.075f, 0.06f, 0.05f), 7);
					b.Use(Surface.Bone);
					for (int k = -1; k <= 1; k += 2) Horn(b, new[] { V(k * 0.16f, y - 0.24f, 0.27f), V(k * 0.2f, y - 0.12f, 0.4f), V(k * 0.18f, y + 0.08f, 0.42f) }, 0.045f, 5);
				}
				for (int k = -1; k <= 1; k += 2) Horn(b, new[] { V(k * 0.2f, 3.6f, 0f), V(k * 0.95f, 3.8f, 0f), V(k * 1.25f, 4.6f, 0.1f) }, 0.13f, 7);
				Skull(b, V(0f, 4.15f, 0f), 0f, 3.2f);
				b.SolidBetween(-0.32f, 0f, -0.32f, 0.32f, 3.8f, 0.32f);
			});
			list.Add(FantasyPart.DwarfPillar, Facing.Any, "Dwarf Pillar", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.6f, -0.4f, -0.6f, 0.6f, 0.4f, 0.6f, 0.05f);
				b.Lathe(V(0f, 0.4f, 0f), new[] { P(0.56f, 0f), P(0.56f, 0.25f), P(0.42f, 0.4f), P(0.42f, 3.1f), P(0.6f, 3.4f), P(0.6f, 3.7f) }, 8, 22.5f, 382.5f, 20f);
				b.Box(-0.65f, 4.1f, -0.65f, 0.65f, 4.4f, 0.65f, 0.05f);
				b.Use(Swatch.Gold);
				if (b.Middling) for (int i = 0; i < 4; i++) { b.Push(Vector3.zero, new Vector3(0f, 90f * i, 0f)); for (int j = 0; j < 3; j++) Rune(b, V(0f, 1.3f + 0.7f * j, 0.395f), 0.4f, i + j); b.Box(-0.3f, 0.1f, 0.59f, 0.3f, 0.16f, 0.61f); b.Pop(); }
				b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 4f, 0.55f);
			});
		}

		private static void Legs(PieceBuilder b)
		{
			float f = HutFloor;
			// Two scaled legs, the knees turned back, four toes on the ground.
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Hide);
				b.Limb(new[] { V(k * 1.05f, f - 0.1f, 0.1f), V(k * 1.3f, 2.1f, -0.75f) }, new[] { 0.62f, 0.34f }, 10);
				b.Use(Surface.Bone);
				b.Limb(new[] { V(k * 1.3f, 2.15f, -0.75f), V(k * 1.3f, 1.2f, -0.2f), V(k * 1.3f, 0.3f, 0.3f) }, new[] { 0.3f, 0.2f, 0.24f }, 9);
				if (b.Fine) for (int i = 0; i < 6; i++) b.Lathe(V(k * 1.3f, 0.55f + 0.22f * i, 0.17f - 0.13f * i), new[] { P(0.215f, 0f), P(0.25f, 0.05f), P(0.215f, 0.1f) }, 9);
				foreach (float a in new[] { -32f, 0f, 32f, 180f })
				{
					Vector3 at = V(k * 1.3f, 0.28f, 0.3f), to = at + Round(a, a == 180f ? 0.65f : 1.05f, -0.16f);
					b.Limb(new[] { at, (at + to) * 0.5f + V(0f, 0.16f, 0f), to }, new[] { 0.2f, 0.15f, 0.12f }, 7);
					b.Use(Swatch.Soot);
					Horn(b, new[] { to, to + Round(a, 0.2f, 0.02f), to + Round(a, 0.36f, -0.14f) }, 0.09f, 6);
					b.Use(Surface.Bone);
				}
				b.SolidBetween(k * 1.3f - 0.35f, 0f, -0.7f, k * 1.3f + 0.35f, 2f, 0.8f);
			}
		}

		private static float CapHeight(float r)
		{
			var cap = new[] { P(5.15f, 3.9f), P(4.2f, 5f), P(2.8f, 5.9f), P(1.3f, 6.45f), P(0f, 6.6f) };
			return At3(cap, Math.Max(0f, Math.Min(5.14f, r)));
		}
	}
}
