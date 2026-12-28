using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;

namespace FishMMO.Shared.Structures
{
	/// <summary>Camp fires, and what belongs beside them.</summary>
	internal static partial class CampParts
	{
		private static void Hearths(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(CampPart.FireRing, Facing.Any, $"Fire Ring {i + 1}", b =>
				{
					b.Use(Swatch.Earth);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.95f, 0.004f), new Vector2(0.55f, 0.03f), new Vector2(0f, 0.03f) }, 14);
					b.StoneRing(Vector3.zero, 0.62f, look == 1 ? 9 : 12, look == 1 ? 0.17f : 0.13f);
					b.Fire(V(0f, 0.02f, 0f), 0.95f);
					b.Mark(MarkKind.Smoke, V(0f, 1f, 0f), 0.6f);
					// Wood within an arm's reach, a pot or a mug left on a warm stone.
					for (int k = 0; k < (b.Middling ? 5 : 2); k++) b.LogWithEnds(V(1.15f + (k % 2) * 0.05f, 0.06f + k / 3 * 0.1f, -0.42f + (k % 3) * 0.13f), V(1.7f, 0.06f + k / 3 * 0.1f, -0.36f + (k % 3) * 0.13f + b.Random.Between(-0.05f, 0.05f)), 0.05f, 0.045f, 6);
					if (look == 0) { b.Use(Swatch.Iron); b.Lathe(V(-0.62f, 0.17f, 0.28f), new[] { new Vector2(0.09f, 0f), new Vector2(0.12f, 0.07f), new Vector2(0.09f, 0.16f), new Vector2(0.05f, 0.18f), new Vector2(0f, 0.21f) }, 9); }
					if (look == 2) for (int k = 0; k < 3; k++) { Vector3 foot = On(150f + k * 40f, 0.75f, 0f); b.Pole(foot, foot * 0.55f + V(0f, 0.5f, 0f), 0.009f, 0.007f, 0.6f, Surface.Furniture, 4); b.Use(Swatch.Bread); b.Ball(foot * 0.6f + V(0f, 0.46f, 0f), V(0.045f, 0.035f, 0.045f), 6); }
					b.Solid(V(0f, 0.13f, 0f), V(1.1f, 0.26f, 1.1f));
				});
			}
			list.Add(CampPart.HearthRing, Facing.Any, "Slab Hearth", b =>
			{
				b.Use(Surface.Flagstone);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.15f, -0.02f), new Vector2(1.1f, 0.05f), new Vector2(0f, 0.05f) }, 12);
				b.Use(Surface.StoneTrim);
				int slabs = b.Fine ? 9 : 6;
				for (int k = 0; k < slabs; k++)
				{
					b.Push(On(360f * k / slabs + 12f, 0.66f, 0f), V(b.Random.Between(-9f, 3f), 360f * k / slabs + 12f, b.Random.Between(-3f, 3f)));
					float h = b.Random.Between(0.24f, 0.36f), w = 0.215f * 9f / slabs;
					b.Worn(-w, -0.05f, -0.06f, w, h, 0.06f, 0.035f, 0.025f);
					b.Pop();
				}
				b.Fire(V(0f, 0.05f, 0f), 0.9f);
				b.Mark(MarkKind.Smoke, V(0f, 0.95f, 0f), 0.5f);
				b.Cauldron(V(0.78f, 0.24f, 0.5f), 0.16f, Swatch.Water);
				b.Use(Swatch.Iron);
				b.Tube(new[] { V(0.64f, 0.22f, 0.42f), V(0.7f, 0.4f, 0.46f), V(0.86f, 0.4f, 0.55f), V(0.92f, 0.22f, 0.59f) }, 0.009f, 4);
				// Higher than the slabs: nobody steps into the fire.
				b.Solid(V(0f, 0.35f, 0f), V(1.3f, 0.7f, 0.56f));
				b.Solid(V(0f, 0.35f, 0f), V(0.56f, 0.7f, 1.3f));
				b.Solid(V(0f, 0.35f, 0f), V(0.94f, 0.7f, 0.94f));
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.SpitFire, Facing.Any, look == 0 ? "Spit With A Boar" : "Spit With Birds", b =>
				{
					b.Use(Swatch.Earth);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.9f, 0.004f), new Vector2(0.5f, 0.03f), new Vector2(0f, 0.03f) }, 12);
					b.StoneRing(Vector3.zero, 0.58f, 11, 0.12f);
					b.Fire(V(0f, 0.02f, 0f), 0.85f);
					b.Mark(MarkKind.Smoke, V(0f, 1.3f, 0f), 0.6f);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(V(k * 1.02f, -0.1f, 0f), V(k * 0.98f, 0.9f, 0f), 0.04f, 0.032f, 0.4f, Surface.Timber, 6);
						for (int s = -1; s <= 1; s += 2) b.Pole(V(k * 0.98f, 0.88f, 0f), V(k * 0.98f, 1.12f, s * 0.11f), 0.026f, 0.018f, 0.3f, Surface.Timber, 5);
					}
					b.Use(Swatch.Iron);
					b.Tube(new[] { V(-1.2f, 0.98f, 0f), V(1.12f, 0.98f, 0f), V(1.14f, 0.98f, 0f), V(1.15f, 0.8f, 0f), V(1.32f, 0.8f, 0f) }, 0.016f, 5);
					if (look == 0)
					{
						b.Use(Swatch.Leather);
						b.Tube(new[] { V(-0.62f, 0.93f, 0f), V(-0.45f, 0.95f, 0f), V(-0.2f, 0.95f, 0f), V(0.15f, 0.95f, 0f), V(0.42f, 0.96f, 0f), V(0.55f, 0.97f, 0f) }, 1f, 9, new[] { 0.06f, 0.13f, 0.2f, 0.2f, 0.17f, 0.05f });
						foreach (float x in new[] { -0.3f, 0.36f }) for (int s = -1; s <= 1; s += 2) b.Tube(new[] { V(x, 0.86f, s * 0.12f), V(x + 0.04f, 0.72f, s * 0.13f), V(x - 0.03f, 0.63f, s * 0.1f) }, 1f, 5, new[] { 0.065f, 0.04f, 0.022f });
						b.Use(Swatch.Bread);
						b.Ball(V(-0.05f, 1.02f, 0.03f), V(0.3f, 0.13f, 0.14f), 7);
					}
					else for (int k = 0; k < 4; k++)
					{
						b.Use(k % 2 == 0 ? Swatch.Bread : Swatch.Clay);
						b.Ball(V(-0.48f + k * 0.32f, 0.97f, 0f), V(0.12f, 0.1f, 0.1f), 7);
						for (int s = -1; s <= 1; s += 2) b.Round(V(-0.4f + k * 0.32f, 0.94f, s * 0.05f), V(-0.35f + k * 0.32f, 0.84f, s * 0.07f), 0.03f, 0.014f, 5);
					}
					b.SolidBetween(-1.05f, 0f, -0.5f, 1.05f, 1.1f, 0.5f);
				});
			}
			list.Add(CampPart.Tripod, Facing.Any, "Cooking Tripod", b =>
			{
				b.Use(Swatch.Earth);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.85f, 0.004f), new Vector2(0.45f, 0.03f), new Vector2(0f, 0.03f) }, 12);
				b.StoneRing(Vector3.zero, 0.52f, 10, 0.12f);
				b.Fire(V(0f, 0.02f, 0f), 0.75f);
				b.Mark(MarkKind.Smoke, V(0f, 1.2f, 0f), 0.6f);
				for (int k = 0; k < 3; k++) b.Pole(On(k * 120f + 60f, 0.88f, -0.05f), On(k * 120f + 240f, 0.07f, 1.98f), 0.032f, 0.022f, 0.4f, Surface.Timber, 6);
				b.Use(Swatch.Rope);
				b.Round(V(0f, 1.72f, 0f), V(0f, 1.84f, 0f), 0.09f, 0.08f, 8);
				b.Use(Swatch.Iron);
				b.Chain(V(0f, 1.72f, 0f), V(0f, 1.02f, 0f), 0f, 0.09f);
				b.Tube(new[] { V(-0.24f, 0.76f, 0f), V(-0.17f, 0.95f, 0f), V(0f, 1.02f, 0f), V(0.17f, 0.95f, 0f), V(0.24f, 0.76f, 0f) }, 0.011f, 5);
				b.Cauldron(V(0f, 0.78f, 0f), 0.27f);
				b.Pole(V(0.06f, 0.7f, 0.02f), V(0.3f, 1.12f, 0.1f), 0.014f, 0.011f, 0f, Surface.Furniture, 5);
				b.Solid(V(0f, 0.5f, 0f), V(1.0f, 1f, 1.0f));
			});
			list.Add(CampPart.KazanFire, Facing.Any, "Hoofed Brazier", b =>
			{
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.72f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.4f, 0.05f), new Vector2(0.66f, 0.2f), new Vector2(0.74f, 0.4f), new Vector2(0.8f, 0.42f), new Vector2(0.78f, 0.47f), new Vector2(0.68f, 0.46f), new Vector2(0.62f, 0.26f), new Vector2(0f, 0.2f) }, 18, 0f, 360f, 50f);
				for (int k = 0; k < 3; k++)
				{
					float a = k * 120f + 60f;
					// Legs like a horse's, on bronze hooves.
					b.Use(Swatch.Iron);
					b.Tube(new[] { On(a, 0.5f, 0.86f), On(a, 0.68f, 0.7f), On(a, 0.6f, 0.4f), On(a, 0.62f, 0.12f) }, 1f, 7, new[] { 0.08f, 0.085f, 0.045f, 0.04f });
					b.Use(Swatch.Brass);
					b.Round(On(a, 0.63f, 0f), On(a, 0.62f, 0.13f), 0.085f, 0.05f, 8);
					b.Push(On(a + 60f, 0.76f, 1f), V(0f, a + 60f, 0f));
					b.Tube(new[] { V(-0.1f, 0.05f, 0f), V(-0.09f, -0.09f, 0.05f), V(0.09f, -0.09f, 0.05f), V(0.1f, 0.05f, 0f) }, 0.016f, 5);
					b.Pop();
				}
				b.Hoop(V(0f, 0f, 0f), 1.0f, 1.05f, 0.755f, 18);
				BuiltinPieces.Coals(b, V(0f, 1.02f, 0f), 0.45f, 0.62f);
				b.Mark(MarkKind.Fire, V(0f, 1.4f, 0f), 1.3f);
				b.Mark(MarkKind.Embers, V(0f, 1.5f, 0f), 0.8f);
				b.Solid(V(0f, 0.6f, 0f), V(1.05f, 1.2f, 1.05f));
			});
			list.Add(CampPart.Svetets, Facing.Any, "Splinter Light", b =>
			{
				b.Tub(Vector3.zero, 0.26f, 0.3f, 0.2f, Swatch.Water, 0.7f, 0.03f, Surface.Furniture, 12);
				b.Use(Swatch.Iron);
				if (b.Middling) for (int k = 0; k < 3; k++) b.Tube(new[] { On(k * 120f, 0.24f, 0.03f), On(k * 120f, 0.12f, 0.24f), V(0f, 0.42f, 0f) }, 0.014f, 5);
				b.Round(V(0f, 0.4f, 0f), V(0f, 1.28f, 0f), 0.016f, 0.013f, 6);
				// Wrought scrolls, and three clips with burning splinters.
				for (int k = 0; k < 3; k++)
				{
					float a = k * 120f + 30f;
					if (b.Middling) b.Tube(new[] { V(0f, 1.0f, 0f), On(a, 0.11f, 1.06f), On(a, 0.16f, 1.16f), On(a, 0.13f, 1.28f), On(a, 0.07f, 1.27f), On(a, 0.08f, 1.2f) }, 0.009f, 4);
					b.Use(Swatch.Bread);
					Vector3 end = On(a, 0.34f, 1.4f - k * 0.02f);
					b.Round(On(a, 0.06f, 1.27f), end, 0.009f, 0.007f, 4, b.Middling, b.Middling);
					BuiltinPieces.Flame(b, end + V(0f, -0.02f, 0f), 0.032f, 0.15f);
					b.Use(Swatch.Iron);
				}
				b.Mark(MarkKind.Candle, V(0f, 1.55f, 0f), 0.7f);
				b.Solid(V(0f, 0.6f, 0f), V(0.4f, 1.2f, 0.4f));
			});
		}
	}
}
