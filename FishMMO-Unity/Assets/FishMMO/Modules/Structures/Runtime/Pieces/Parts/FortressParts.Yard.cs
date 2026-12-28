using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands about in yards, guard rooms and prisons.</summary>
	internal static partial class FortressParts
	{
		private static void Yard(List<BuiltinPiece> list)
		{
			for (int n = 0; n < 2; n++)
			{
				bool armoured = n == 1;
				list.Add(FortressPart.Pell, Facing.Any, armoured ? "Pell In Armour" : "Pell", b =>
				{
					// A post with arms, wound with straw and sacking: something to hit.
					b.Use(Surface.Timber);
					b.Round(V(0f, 0f, 0f), V(0f, 1.95f, 0f), 0.08f, 0.07f, b.Sides(8));
					b.Beam(V(-0.62f, 1.42f, 0f), V(0.62f, 1.46f, 0f), 0.08f, 0.08f, V(0f, 1f, 0f));
					for (int i = 0; i < 4; i++) b.Beam(On(i * 90f + 45f, 0.5f, 0.04f), On(i * 90f + 45f, 0.06f, 0.42f), 0.07f, 0.07f, V(0f, 1f, 0f));
					b.Use(Surface.Hay);
					b.Lathe(V(0f, 0.72f, 0f), new[] { P(0.1f, 0f), P(0.24f, 0.08f), P(0.26f, 0.35f), P(0.29f, 0.62f), P(0.2f, 0.82f), P(0.1f, 0.86f) }, b.Sides(11));
					for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.2f, 1.43f, 0f), V(k * 0.55f, 1.45f, 0f), 0.11f, 0.08f, b.Sides(8));
					b.Use(Surface.Cloth);
					if (!armoured) b.Lathe(V(0f, 0.9f, 0f), new[] { P(0.272f, 0f), P(0.29f, 0.18f), P(0.31f, 0.44f), P(0.2f, 0.66f), P(0f, 0.7f) }, b.Sides(11));
					b.Use(Swatch.Sack);
					b.Ball(V(0f, 1.83f, 0f), V(0.14f, 0.18f, 0.15f), b.Fine ? 10 : 6);
					b.Use(Surface.Rope);
					foreach (float y in new[] { 0.86f, 1.12f }) b.Lathe(V(0f, y, 0f), new[] { P(0.27f, 0f), P(0.31f, 0.02f), P(0.27f, 0.04f) }, b.Sides(10));
					b.Use(Surface.Metal);
					if (armoured)
					{
						b.Lathe(V(0f, 0.95f, 0f), new[] { P(0.26f, 0f), P(0.3f, 0.12f), P(0.34f, 0.4f), P(0.25f, 0.62f), P(0.12f, 0.66f), P(0f, 0.68f) }, b.Sides(12));
						b.Lathe(V(0f, 1.8f, 0f), new[] { P(0.21f, 0f), P(0.17f, 0.02f), P(0.17f, 0.12f), P(0.11f, 0.24f), P(0f, 0.28f) }, b.Sides(12));
					}
					else b.Ball(V(0.58f, 1.3f, 0.07f), V(0.05f, 0.05f, 0.02f), 6);
					// A round shield on its left arm.
					b.Push(V(-0.6f, 1.32f, 0.1f), V(90f, 0f, 0f));
					b.Use(Surface.Planks);
					b.Lathe(Vector3.zero, new[] { P(0f, -0.02f), P(0.3f, -0.02f), P(0.3f, 0.015f), P(0f, 0.04f) }, b.Sides(14));
					b.Use(Surface.Metal);
					b.Lathe(Vector3.zero, new[] { P(0.09f, 0.03f), P(0.07f, 0.07f), P(0f, 0.09f) }, b.Sides(8));
					b.Pop();
					b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 1.9f, 0.3f);
					b.SolidBetween(-0.8f, 0.9f, -0.2f, 0.62f, 1.6f, 0.2f);
				});
			}
			list.Add(FortressPart.QuintainPost, Facing.Any, "Quintain Post", b =>
			{
				b.Use(Surface.Timber);
				b.Round(Vector3.zero, V(0f, 2.28f, 0f), 0.13f, 0.1f, b.Sides(9));
				for (int i = 0; i < 4; i++)
				{
					b.Beam(On(i * 90f, 0.95f, 0.05f), On(i * 90f, 0.1f, 1.0f), 0.1f, 0.1f, V(0f, 1f, 0f));
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					b.Box(-0.07f, 0f, 0f, 0.07f, 0.12f, 1.1f, 0.015f, 2);
					b.Pop();
				}
				b.Use(Surface.Metal);
				b.Round(V(0f, 2.24f, 0f), V(0f, 2.34f, 0f), 0.14f, 0.14f, b.Sides(9));
				b.SolidBetween(-0.4f, 0f, -0.4f, 0.4f, 1f, 0.4f);
				b.SolidBetween(-0.13f, 0f, -0.13f, 0.13f, 2.3f, 0.13f);
			});
			list.Add(FortressPart.QuintainArm, Facing.Any, "Quintain Arm", b =>
			{
				// Turns on the post when the shield is struck, and the sack comes round.
				b.Use(Surface.Timber);
				b.Box(-1.5f, 0f, -0.07f, 1.5f, 0.14f, 0.07f, 0.02f, 0);
				b.Round(V(0f, -0.04f, 0f), V(0f, 0.3f, 0f), 0.09f, 0.07f, b.Sides(8));
				b.Extrude(new[] { P(-1.72f, -0.6f), P(-1.46f, -0.82f), P(-1.2f, -0.6f), P(-1.14f, 0.12f), P(-1.78f, 0.12f) }, 0.07f, 0.12f, 0.015f, 1);
				b.Use(Swatch.Red);
				b.Extrude(new[] { P(-1.66f, -0.56f), P(-1.46f, -0.74f), P(-1.46f, 0.08f), P(-1.72f, 0.08f) }, 0.12f, 0.128f);
				b.Use(Surface.Rope);
				b.Round(V(1.4f, 0.02f, 0f), V(1.4f, -0.55f, 0f), 0.02f, 0.02f, 5);
				b.Use(Swatch.Sack);
				b.Lathe(V(1.4f, -1.12f, 0f), new[] { P(0f, 0f), P(0.17f, 0.04f), P(0.21f, 0.25f), P(0.13f, 0.48f), P(0.05f, 0.56f), P(0.09f, 0.64f), P(0f, 0.6f) }, b.Sides(10));
			});
			list.Add(FortressPart.ArcheryTarget, Facing.Any, "Archery Target", b =>
			{
				const float r = 0.62f, tip = -12f;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.62f, 0f, 0.18f), V(k * 0.1f, 1.98f, -0.12f), 0.07f, 0.08f, V(0f, 0f, 1f));
				b.Beam(V(0f, 0f, -0.95f), V(0f, 1.9f, -0.16f), 0.07f, 0.08f, V(1f, 0f, 0f));
				b.Beam(V(-0.6f, 0.52f, 0.12f), V(0.6f, 0.52f, 0.12f), 0.07f, 0.08f, V(0f, 1f, 0f));
				b.Push(V(0f, 1.2f, 0.12f), V(90f + tip, 0f, 0f));
				int sides = b.Sides(20);
				b.Use(Surface.Hay);
				b.Lathe(Vector3.zero, new[] { P(0f, -0.1f), P(r - 0.05f, -0.1f), P(r, -0.05f), P(r, 0.06f), P(r - 0.05f, 0.1f), P(0f, 0.1f) }, sides);
				b.Use(Surface.Rope);
				for (int i = 0; i < (b.Fine ? 2 : 0); i++) b.Lathe(V(0f, -0.04f + i * 0.07f, 0f), new[] { P(r - 0.01f, -0.02f), P(r + 0.02f, 0f), P(r - 0.01f, 0.02f) }, sides);
				var rings = new[] { (0.52f, Swatch.Linen), (0.40f, Swatch.Blue), (0.27f, Swatch.Red), (0.13f, Swatch.Gold) };
				for (int i = 0; i < rings.Length; i++)
				{
					b.Use(rings[i].Item2);
					b.Lathe(Vector3.zero, new[] { P(rings[i].Item1, 0.1f), P(rings[i].Item1, 0.106f + i * 0.004f), P(0f, 0.106f + i * 0.004f) }, sides, 0f, 360f, 20f);
				}
				for (int i = 0; i < (b.Middling ? 4 : 0); i++)
				{
					Vector3 hit = On(b.Random.Between(0f, 360f), b.Random.Between(0.05f, 0.5f), 0.08f), lean = V(b.Random.Between(-0.05f, 0.05f), 0.62f, b.Random.Between(-0.12f, 0f));
					b.Use(Surface.Timber);
					b.Round(hit, hit + lean, 0.008f, 0.008f, 4);
					b.Use(i % 2 == 0 ? Swatch.Linen : Swatch.Red);
					b.Push(hit + lean * 0.84f, V(0f, i * 40f, 0f));
					for (int k = 0; k < 2; k++) b.Box(k == 0 ? -0.03f : -0.002f, 0f, k == 0 ? -0.002f : -0.03f, k == 0 ? 0.03f : 0.002f, 0.1f, k == 0 ? 0.002f : 0.03f);
					b.Pop();
				}
				b.Pop();
				b.SolidBetween(-0.62f, 0f, -0.5f, 0.62f, 1.8f, 0.3f);
			});
			list.Add(FortressPart.ArrowBin, Facing.Any, "Arrow Bin", b =>
			{
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.2f, 0f), P(0.25f, 0.35f), P(0.24f, 0.72f), P(0.2f, 0.72f), P(0.2f, 0.5f), P(0f, 0.5f) }, b.Sides(12), 0f, 360f, 30f);
				b.Use(Surface.Metal);
				foreach (float y in new[] { 0.12f, 0.58f }) b.Lathe(V(0f, y, 0f), new[] { P(0.22f, 0f), P(0.26f, 0f), P(0.262f, 0.05f), P(0.22f, 0.05f) }, b.Sides(12), 0f, 360f, 30f);
				for (int i = 0; i < (b.Fine ? 12 : b.Middling ? 5 : 0); i++)
				{
					Vector3 foot = On(i * 137f, 0.03f + i * 0.011f, 0.5f), head = On(i * 137f + 20f, 0.06f + i * 0.016f, 1.06f + (i % 3) * 0.05f);
					b.Use(Surface.Timber);
					b.Round(foot, head, 0.008f, 0.008f, 4, false);
					b.Use(i % 3 == 0 ? Swatch.Red : Swatch.Linen);
					b.Push(head - V(0f, 0.12f, 0f), V(0f, i * 31f, 0f));
					b.Box(-0.032f, 0f, -0.002f, 0.032f, 0.11f, 0.002f);
					b.Pop();
				}
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 0.75f, 0.2f);
			});
			list.Add(FortressPart.ShieldRow, Facing.Any, "Shield And Spears", b =>
			{
				// Hangs on a wall, its middle at the pivot, the back at z = 0.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.72f, -0.72f, 0.05f + (k > 0 ? 0.03f : 0f)), V(-k * 0.72f, 0.72f, 0.05f + (k > 0 ? 0.03f : 0f)), 0.018f, 0.018f, b.Sides(6));
				b.Use(Swatch.Steel);
				for (int k = -1; k <= 1; k += 2) b.Round(V(-k * 0.72f, 0.72f, 0.05f + (k > 0 ? 0.03f : 0f)), V(-k * 0.92f, 0.92f, 0.05f + (k > 0 ? 0.03f : 0f)), 0.035f, 0.002f, 4);
				b.Use(Surface.Metal);
				b.Extrude(new[] { P(0f, -0.5f), P(0.24f, -0.24f), P(0.34f, 0.08f), P(0.34f, 0.42f), P(-0.34f, 0.42f), P(-0.34f, 0.08f), P(-0.24f, -0.24f) }, 0.08f, 0.125f, 0.02f);
				b.Use(Surface.Cloth);
				b.Extrude(new[] { P(0f, -0.44f), P(0.2f, -0.21f), P(0.3f, 0.09f), P(0.3f, 0.38f), P(-0.3f, 0.38f), P(-0.3f, 0.09f), P(-0.2f, -0.21f) }, 0.12f, 0.133f);
				b.Use(Surface.Gilded);
				b.Box(-0.04f, -0.36f, 0.132f, 0.04f, 0.38f, 0.145f, 0.004f);
				b.Box(-0.3f, 0.06f, 0.132f, 0.3f, 0.14f, 0.147f, 0.004f);
			});
			list.Add(FortressPart.SpearRack, Facing.Any, "Spear Rack", b =>
			{
				const float half = 0.95f;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * half - 0.05f, 0f, 0.06f, k * half + 0.05f, 1.5f, 0.16f, 0.015f, 1);
					b.Box(k * half - 0.05f, 0f, 0.02f, k * half + 0.05f, 0.09f, 0.6f, 0.015f, 2);
				}
				b.Box(-half, 0.1f, 0.28f, half, 0.2f, 0.52f, 0.015f, 0);
				b.Box(-half, 1.3f, 0.12f, half, 1.4f, 0.26f, 0.015f, 0);
				for (int i = 0; i < 8; i++)
				{
					float x = -0.8f + i * 0.228f, high = b.Random.Between(2.15f, 2.4f);
					b.Use(Surface.Timber);
					b.Round(V(x, 0.2f, 0.42f), V(x, high, 0.2f), 0.018f, 0.016f, b.Sides(6));
					b.Use(Swatch.Steel);
					if (b.Middling) b.Hexa(new[] { V(x - 0.035f, high - 0.02f, 0.19f), V(x + 0.035f, high - 0.02f, 0.19f), V(x - 0.003f, high + 0.24f, 0.18f), V(x + 0.003f, high + 0.24f, 0.18f), V(x - 0.035f, high - 0.02f, 0.21f), V(x + 0.035f, high - 0.02f, 0.21f), V(x - 0.003f, high + 0.24f, 0.19f), V(x + 0.003f, high + 0.24f, 0.19f) });
				}
				b.SolidBetween(-half - 0.05f, 0f, 0.02f, half + 0.05f, 1.6f, 0.55f);
			});

			Panel(list, FortressPart.CellBars, "Cell Bars", b =>
			{
				Bars(b, -1f, 1f);
				b.SolidBetween(-1f, 0f, -0.06f, 1f, High, 0.06f);
			});
			list.Add(FortressPart.CellFront, Facing.Any, "Cell Front", b =>
			{
				Bars(b, -1f, -0.5f);
				Bars(b, 0.5f, 1f);
				b.Use(Surface.Metal);
				b.Box(-0.5f, 2.3f, -0.05f, 0.5f, 2.4f, 0.05f, 0.012f, 0);
				for (int i = 0; i < 5; i++) b.Round(V(-0.4f + i * 0.2f, 2.4f, 0f), V(-0.4f + i * 0.2f, High, 0f), 0.02f, 0.02f, b.Sides(6), false, false);
				b.SolidBetween(-1f, 0f, -0.06f, -0.5f, High, 0.06f);
				b.SolidBetween(0.5f, 0f, -0.06f, 1f, High, 0.06f);
				b.SolidBetween(-0.5f, 2.3f, -0.06f, 0.5f, High, 0.06f);
				b.Opening(-0.5f, 0f, 0.5f, 2.3f);
			}).Joins = true;
			list.Add(FortressPart.CellGate, Facing.Any, "Cell Gate", b =>
			{
				const float wide = 0.98f, high = 2.27f;
				b.Use(Surface.Metal);
				b.Box(0f, 0.04f, -0.03f, 0.06f, high, 0.03f, 0.01f, 1);
				b.Box(wide - 0.06f, 0.04f, -0.03f, wide, high, 0.03f, 0.01f, 1);
				foreach (float y in new[] { 0.04f, 1.05f, high - 0.07f }) b.Box(0.06f, y, -0.03f, wide - 0.06f, y + 0.07f, 0.03f, 0.01f, 0);
				for (int i = 0; i < 5; i++) b.Round(V(0.19f + i * 0.15f, 0.1f, 0f), V(0.19f + i * 0.15f, high - 0.05f, 0f), 0.018f, 0.018f, b.Sides(6), false, false);
				b.Box(wide - 0.24f, 0.98f, -0.06f, wide - 0.02f, 1.22f, 0.06f, 0.012f);
				b.Use(Swatch.Brass);
				b.Ball(V(wide - 0.13f, 1.1f, 0.07f), V(0.03f, 0.03f, 0.015f), 7);
			});
			list.Add(FortressPart.Kennel, Facing.Any, "Kennel", b =>
			{
				// A hut for one dog, its hole towards +z.
				const float half = 0.55f, deep = 0.7f, eaves = 0.72f, ridge = 1.18f;
				b.Use(Surface.Planks);
				b.Box(-half, 0.05f, -deep, -half + 0.04f, eaves, deep, 0f, 2);
				b.Box(half - 0.04f, 0.05f, -deep, half, eaves, deep, 0f, 2);
				b.Extrude(new[] { P(-half, 0.05f), P(half, 0.05f), P(half, eaves), P(0f, ridge), P(-half, eaves) }, -deep, -deep + 0.04f, 0f, 1);
				int cuts = b.Sides(8);
				for (int k = -1; k <= 1; k += 2) b.Extrude(k > 0 ? new[] { P(0.27f, 0.05f), P(half, 0.05f), P(half, eaves), P(0.27f, eaves + 0.22f) } : new[] { P(-half, 0.05f), P(-0.27f, 0.05f), P(-0.27f, eaves + 0.22f), P(-half, eaves) }, deep - 0.04f, deep, 0f, 1);
				var top = new List<Vector2> { P(-0.27f, 0.5f) };
				for (int i = 1; i < cuts; i++) top.Add(P(-0.27f * (float)Math.Cos(Math.PI * i / cuts), 0.5f + 0.24f * (float)Math.Sin(Math.PI * i / cuts)));
				top.Add(P(0.27f, 0.5f));
				top.Add(P(0.27f, eaves + 0.22f));
				top.Add(P(0f, ridge));
				top.Add(P(-0.27f, eaves + 0.22f));
				b.Extrude(top, deep - 0.04f, deep, 0f, 1);
				b.Use(Swatch.Straw);
				b.Box(-half + 0.04f, 0.05f, -deep + 0.04f, half - 0.04f, 0.13f, deep - 0.04f, 0f);
				b.Use(Swatch.Soot);
				b.Box(-0.3f, 0.13f, deep - 0.3f, 0.3f, 0.8f, deep - 0.29f);
				b.Use(Surface.Shingle);
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 a = V(k * (half + 0.14f), eaves - 0.08f, -deep - 0.1f), c = V(0f, ridge + 0.04f, -deep - 0.1f), run = V(0f, 0f, deep * 2f + 0.2f), up = V(0f, 0.05f, 0f);
					Face(b, a + up, a + up + run, c + up + run, c + up, V(k, 1f, 0f));
					Face(b, a, a + run, c + run, c, V(-k, -1f, 0f));
					Face(b, a, a + run, a + up + run, a + up, V(k, 0f, 0f), 0);
					Face(b, a + run, c + run, c + up + run, a + up + run, V(0f, 0f, 1f), 0);
					Face(b, a, c, c + up, a + up, V(0f, 0f, -1f), 0);
				}
				b.Use(Surface.Metal);
				if (b.Middling) b.Chain(V(0.42f, 0.5f, deep), V(0.75f, 0.02f, deep + 0.75f), 0.1f, 0.09f);
				b.SolidBetween(-half, 0f, -deep, half, 1f, deep);
			});
			for (int n = 0; n < 2; n++)
			{
				bool raised = n == 1;
				list.Add(FortressPart.RoadBar, raised ? Facing.Board : Facing.Timber, raised ? "Road Bar Raised" : "Road Bar", b =>
				{
					// A pole on a forked post, a basket of stones on its short end.
					b.Use(Surface.Timber);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Box(-0.09f, 0f, k * 0.16f - 0.05f, 0.09f, 1.3f, k * 0.16f + 0.05f, 0.015f, 1);
						b.Beam(V(0f, 0.04f, k * 0.62f), V(0f, 0.8f, k * 0.2f), 0.08f, 0.08f, V(1f, 0f, 0f));
					}
					if (!raised)
					{
						b.Box(4.05f, 0f, -0.05f, 4.17f, 0.9f, 0.05f, 0.015f, 1);
						for (int k = -1; k <= 1; k += 2) b.Box(4.05f, 0.9f, k * 0.12f - 0.04f, 4.17f, 1.22f, k * 0.12f + 0.04f, 0.01f, 1);
						b.Box(4.05f, 0.82f, -0.16f, 4.17f, 0.94f, 0.16f, 0.01f, 2);
					}
					b.Push(V(0f, 1.05f, 0f), V(0f, 0f, raised ? 62f : 0f));
					b.Use(Surface.Log);
					b.Round(V(-1.1f, 0f, 0f), V(4.4f, 0f, 0f), 0.085f, 0.055f, b.Sides(9));
					b.Use(Swatch.Red);
					for (int i = 0; i < 4; i++) b.Round(V(0.7f + i * 0.95f, 0f, 0f), V(1.15f + i * 0.95f, 0f, 0f), 0.088f - i * 0.005f, 0.084f - i * 0.005f, b.Sides(9), false, false);
					b.Use(Surface.Metal);
					b.Round(V(0f, 0f, -0.24f), V(0f, 0f, 0.24f), 0.03f, 0.03f, b.Sides(6));
					b.Pop();
					Vector3 weight = raised ? V(-0.47f, 0.18f, 0f) : V(-1f, 1.05f, 0f);
					b.Use(Surface.Rope);
					b.Lathe(weight - V(0f, raised ? 0.18f : 0.55f, 0f), new[] { P(0f, 0f), P(0.2f, 0.02f), P(0.27f, 0.22f), P(0.22f, 0.36f), P(0f, 0.34f) }, b.Sides(10));
					if (!raised) for (int k = -1; k <= 1; k += 2) b.Round(weight + V(k * 0.18f, -0.22f, 0f), weight, 0.015f, 0.015f, 4);
					b.SolidBetween(-0.12f, 0f, -0.3f, 0.12f, 1.3f, 0.3f);
					if (!raised) b.SolidBetween(-1.2f, 0f, -0.2f, 4.4f, 1.2f, 0.2f);
					else b.SolidBetween(-0.75f, 0f, -0.25f, 0f, 1f, 0.25f);
				});
			}
			list.Add(FortressPart.Standard, Facing.Any, "Standard", b =>
			{
				b.Use(Surface.Timber);
				for (int i = 0; i < 3; i++) b.Beam(On(i * 120f, 0.4f, 0.03f), On(i * 120f, 0.04f, 0.5f), 0.05f, 0.06f, V(0f, 1f, 0f));
				b.Round(V(0f, 0.1f, 0f), V(0f, 3.0f, 0f), 0.032f, 0.026f, b.Sides(8));
				b.Round(V(-0.46f, 2.78f, 0.03f), V(0.46f, 2.78f, 0.03f), 0.02f, 0.02f, b.Sides(6));
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 2.98f, 0f), new[] { P(0.03f, 0f), P(0.07f, 0.05f), P(0.03f, 0.1f), P(0.08f, 0.2f), P(0f, 0.4f) }, b.Sides(8));
				b.Use(Surface.Cloth);
				b.Cloth((u, v) => V((u - 0.5f) * 0.84f, 2.76f - v * (1.35f + 0.2f * Math.Abs(u - 0.5f) * -2f + 0.2f), 0.05f + 0.05f * v * (float)Math.Sin(u * 9.0 + 1.0)), b.Fine ? 8 : 3, b.Fine ? 6 : 2);
				b.Use(Surface.Gilded);
				if (b.Middling) b.Lathe(V(0f, 2.15f, 0.09f), new[] { P(0.0f, -0.17f), P(0.03f, 0f), P(0f, 0.17f) }, 4);
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1.8f, 0.2f);
			});
		}

		private static void Bars(PieceBuilder b, float x0, float x1)
		{
			b.Use(Surface.Metal);
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / 0.2f));
			for (int i = 0; i < count; i++) b.Round(V(x0 + (i + 0.5f) * (x1 - x0) / count, 0f, 0f), V(x0 + (i + 0.5f) * (x1 - x0) / count, High, 0f), 0.02f, 0.02f, b.Sides(6), false, false);
			foreach (float y in new[] { 0.12f, 1.15f, 2.2f, 3.0f }) b.Box(x0, y, -0.035f, x1, y + 0.08f, 0.035f, 0f, 0, Faces.Sides);
		}
	}
}
