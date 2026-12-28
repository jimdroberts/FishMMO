using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Engines to break a castle with, and to hold one.</summary>
	internal static partial class FortressParts
	{
		private static void Engines(List<BuiltinPiece> list)
		{
			list.Add(FortressPart.TrebuchetFrame, Facing.Any, "Trebuchet Frame", b =>
			{
				// It throws towards +z; the axle lies at 5 m, over the middle.
				const float axle = 5f, wide = 1.15f;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * wide - 0.17f, 0f, -4.2f, k * wide + 0.17f, 0.36f, 4.0f, 0.03f, 2);
					b.Beam(V(k * wide, 0.3f, 2.3f), V(k * wide, axle + 0.1f, 0.12f), 0.24f, 0.26f, V(1f, 0f, 0f), 0.03f);
					b.Beam(V(k * wide, 0.3f, -2.3f), V(k * wide, axle + 0.1f, -0.12f), 0.24f, 0.26f, V(1f, 0f, 0f), 0.03f);
					b.Beam(V(k * wide, 0.36f, 0f), V(k * wide, axle - 0.1f, 0f), 0.2f, 0.2f, V(1f, 0f, 0f), 0.02f);
					b.Beam(V(k * (wide + 0.02f), 2.1f, 1.62f), V(k * (wide + 0.02f), 2.1f, -1.62f), 0.12f, 0.2f, V(0f, 1f, 0f));
					// Struts to the side.
					b.Beam(V(k * 2.7f, 0.12f, 0f), V(k * (wide + 0.1f), 3.3f, 0f), 0.18f, 0.18f, V(0f, 0f, 1f));
					b.Box(k > 0 ? wide + 0.1f : -2.9f, 0f, -0.16f, k > 0 ? 2.9f : -wide - 0.1f, 0.28f, 0.16f, 0.03f, 0);
					b.SolidBetween(k * wide - 0.17f, 0f, -4.2f, k * wide + 0.17f, 0.36f, 4f);
					for (int side = -1; side <= 1; side += 2) b.Solid(V(k * wide, 2.6f, side * 1.2f), V(0.26f, 5.3f, 0.3f), side * -25f);
					b.Solid(V(k * wide, 2.6f, 0f), V(0.24f, 5.2f, 0.24f));
					b.Solid(V(k * 1.95f, 0.8f, 0f), V(1.7f, 1.6f, 0.2f));
				}
				foreach (float z in new[] { -3.9f, -2.3f, 2.3f, 3.7f }) b.Box(-wide, 0.04f, z - 0.15f, wide, 0.32f, z + 0.15f, 0.02f, 0);
				// The trough the sling runs in.
				b.Use(Surface.Planks);
				b.Box(-0.42f, 0.32f, -3.8f, 0.42f, 0.38f, 1.6f, 0f, 2);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.42f - 0.03f, 0.32f, -3.8f, k * 0.42f + 0.03f, 0.52f, 1.6f, 0f, 2);
				b.Use(Surface.Log);
				b.Round(V(-1.5f, axle, 0f), V(1.5f, axle, 0f), 0.13f, 0.13f, b.Sides(10));
				b.Round(V(-1.6f, 0.9f, -3.3f), V(1.6f, 0.9f, -3.3f), 0.12f, 0.12f, b.Sides(8));
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * wide - 0.12f, 0.36f, -3.5f, k * wide + 0.12f, 1.1f, -3.1f, 0.03f, 1);
					for (int i = 0; i < 2; i++)
					{
						StructureMath.SinCos(45f + i * 90f, out float s, out float c);
						b.Round(V(k * 1.48f, 0.9f - s * 0.7f, -3.3f - c * 0.7f), V(k * 1.48f, 0.9f + s * 0.7f, -3.3f + c * 0.7f), 0.035f, 0.035f, b.Sides(6));
					}
				}
				b.SolidBetween(-1.6f, 0f, -3.6f, 1.6f, 1.2f, -3f);
				b.Use(Surface.Rope);
				if (b.Middling) b.Round(V(-0.35f, 0.9f, -3.3f), V(0.35f, 0.9f, -3.3f), 0.17f, 0.17f, b.Sides(9));
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1 && b.Fine; k += 2) b.Box(k * wide - 0.16f, axle - 0.22f, -0.2f, k * wide + 0.16f, axle + 0.22f, 0.2f, 0.02f);
			});
			for (int n = 0; n < 2; n++)
			{
				// Drawn down and hooked, or as it stands after a shot.
				bool shot = n == 1;
				list.Add(FortressPart.TrebuchetArm, shot ? Facing.Board : Facing.Timber, shot ? "Trebuchet Arm Shot" : "Trebuchet Arm", b =>
				{
					// The axle at the pivot; the long end towards −z, the weight hanging from the short one.
					float tilt = shot ? 78f : -53f;
					const float back = 1.65f;
					b.Push(Vector3.zero, V(tilt, 0f, 0f));
					b.Use(Surface.Log);
					b.Round(V(0f, 0f, 1.95f), V(0f, 0f, -5.4f), 0.21f, 0.10f, b.Sides(10));
					b.Use(Surface.Rope);
					for (int i = 0; i < (b.Fine ? 5 : 0); i++) b.Round(V(0f, 0f, -0.4f - i * 1.0f), V(0f, 0f, -0.6f - i * 1.0f), 0.215f - i * 0.018f, 0.21f - i * 0.018f, 9);
					b.Use(Surface.Metal);
					b.Round(V(0f, 0f, 1.8f), V(0f, 0f, 2f), 0.23f, 0.23f, b.Sides(10));
					b.Round(V(-0.95f, 0f, back), V(0.95f, 0f, back), 0.06f, 0.06f, b.Sides(8));
					b.Tube(new[] { V(0f, 0f, -5.3f), V(0f, 0.12f, -5.55f), V(0f, 0.3f, -5.6f) }, 0.03f, 5);
					b.Pop();
					StructureMath.SinCos(tilt, out float s, out float c);
					Vector3 hook = V(0f, -s * back, c * back);
					// The box of stones hangs straight, whatever the arm does.
					b.Use(Surface.Timber);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.84f - 0.05f, hook.y - 0.75f, hook.z - 0.09f, k * 0.84f + 0.05f, hook.y + 0.12f, hook.z + 0.09f, 0.015f, 1);
					for (int k = -1; k <= 1; k += 2) for (int side = -1; side <= 1; side += 2) b.Box(k * 0.8f - 0.07f, hook.y - 1.75f, hook.z + side * 0.62f - 0.07f, k * 0.8f + 0.07f, hook.y - 0.62f, hook.z + side * 0.62f + 0.07f, 0.015f, 1);
					b.Use(Surface.Planks);
					float y0 = hook.y - 1.7f, y1 = hook.y - 0.7f;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Box(k * 0.76f - 0.04f, y0, hook.z - 0.6f, k * 0.76f + 0.04f, y1, hook.z + 0.6f, 0f, 2);
						b.Box(-0.76f, y0, hook.z + k * 0.6f - 0.04f, 0.76f, y1, hook.z + k * 0.6f + 0.04f, 0f, 0);
					}
					b.Box(-0.76f, y0, hook.z - 0.6f, 0.76f, y0 + 0.07f, hook.z + 0.6f, 0f, 0);
					b.Use(Surface.Rock);
					b.Box(-0.72f, y1 - 0.3f, hook.z - 0.56f, 0.72f, y1 - 0.12f, hook.z + 0.56f, 0f);
					for (int i = 0; i < (b.Fine ? 9 : 0); i++) b.Boulder(V(-0.5f + i % 3 * 0.5f, y1 - 0.08f, hook.z - 0.38f + i / 3 * 0.38f), V(0.24f, 0.15f, 0.2f), 0.4f, 3);
					b.Use(Surface.Metal);
					if (b.Middling) for (int i = 0; i < 2; i++) b.Box(-0.82f, y0 + 0.14f + i * 0.6f, hook.z - 0.66f, 0.82f, y0 + 0.2f + i * 0.6f, hook.z + 0.66f, 0f, 0, Faces.Top | Faces.Bottom);
					// The sling.
					b.Use(Surface.Rope);
					Vector3 end = V(0f, s * 5.55f, -c * 5.55f);
					if (!shot)
					{
						// Laid along the trough under the arm with a stone in its pouch.
						Vector3 pouch = V(0f, -4.42f, 0.4f);
						for (int k = -1; k <= 1 && b.Middling; k += 2) b.RopeLine(end, pouch + V(k * 0.22f, 0f, -0.2f), 0.03f, 0.018f, 6);
						b.Use(Swatch.Leather);
						b.Lathe(pouch - V(0f, 0.16f, 0f), new[] { P(0f, 0f), P(0.2f, 0.02f), P(0.3f, 0.12f), P(0.29f, 0.14f), P(0f, 0.06f) }, b.Sides(10));
						b.Use(Surface.Carved);
						b.Ball(pouch + V(0f, 0.12f, 0f), V(0.22f, 0.22f, 0.22f), b.Fine ? 10 : 6);
					}
					else if (b.Middling) for (int k = -1; k <= 1; k += 2) b.RopeLine(end, end + V(k * 0.12f, -2.1f + k * 0.3f, -0.55f), 0.05f, 0.018f, 5);
				});
			}
			list.Add(FortressPart.Ballista, Facing.Any, "Ballista", b =>
			{
				b.Use(Surface.Timber);
				// A stand of four legs with a post, and the stock tipped up on it.
				for (int i = 0; i < 4; i++) b.Beam(On(i * 90f + 45f, 0.95f, 0.04f), On(i * 90f + 45f, 0.14f, 0.95f), 0.11f, 0.12f, V(0f, 1f, 0f));
				b.Round(V(0f, 0.3f, 0f), V(0f, 1.1f, 0f), 0.11f, 0.09f, b.Sides(8));
				for (int i = 0; i < 4 && b.Middling; i++) b.Beam(On(i * 90f + 45f, 0.62f, 0.4f), On(i * 90f + 135f, 0.62f, 0.4f), 0.07f, 0.08f, V(0f, 1f, 0f));
				b.Push(V(0f, 1.2f, 0f), V(-9f, 0f, 0f));
				b.Box(-0.13f, -0.09f, -1.5f, 0.13f, 0.09f, 1.15f, 0.02f, 2);
				b.Box(-0.05f, 0.09f, -1.45f, -0.025f, 0.13f, 1.2f, 0f, 2);
				b.Box(0.025f, 0.09f, -1.45f, 0.05f, 0.13f, 1.2f, 0f, 2);
				// The frame that holds the two skeins.
				b.Box(-0.62f, -0.12f, 0.72f, 0.62f, 0.0f, 0.98f, 0.02f, 0);
				b.Box(-0.62f, 0.5f, 0.72f, 0.62f, 0.62f, 0.98f, 0.02f, 0);
				foreach (float x in new[] { -0.58f, -0.2f, 0.2f, 0.58f }) b.Box(x - 0.04f, 0f, 0.74f, x + 0.04f, 0.5f, 0.96f, 0.01f, 1);
				for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(k * 0.39f, 0.25f, 0.85f), V(k * 0.9f, 0.25f, 0.72f), V(k * 1.42f, 0.25f, 0.42f) }, new[] { 0.055f, 0.05f, 0.03f }, b.Sides(8));
				b.Use(Surface.Rope);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.39f, -0.16f, 0.85f), V(k * 0.39f, 0.66f, 0.85f), 0.1f, 0.1f, b.Sides(8));
					b.Round(V(k * 1.4f, 0.25f, 0.42f), V(0f, 0.15f, -0.85f), 0.012f, 0.012f, 4);
				}
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.39f, 0.62f, 0.85f), V(k * 0.39f, 0.7f, 0.85f), 0.13f, 0.13f, b.Sides(8));
					b.Box(k * 0.6f - 0.04f, -0.13f, 0.7f, k * 0.6f + 0.04f, 0.63f, 0.73f, 0f, 1);
				}
				b.Round(V(-0.34f, 0.02f, -1.28f), V(0.34f, 0.02f, -1.28f), 0.05f, 0.05f, b.Sides(8));
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.33f, -0.24f, -1.28f), V(k * 0.33f, 0.28f, -1.28f), 0.02f, 0.02f, 5);
				// The bolt.
				b.Use(Surface.Timber);
				b.Round(V(0f, 0.15f, -0.85f), V(0f, 0.15f, 1.35f), 0.025f, 0.025f, b.Sides(6));
				b.Use(Swatch.Steel);
				b.Round(V(0f, 0.15f, 1.32f), V(0f, 0.15f, 1.62f), 0.06f, 0.002f, 4);
				b.Use(Swatch.Red);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.02f : -0.1f, 0.145f, -0.82f, k > 0 ? 0.1f : -0.02f, 0.155f, -0.5f, 0f);
				b.Pop();
				b.SolidBetween(-0.62f, 0f, -0.62f, 0.62f, 1f, 0.62f);
				b.Solid(V(0f, 1.25f, -0.1f), V(0.4f, 0.5f, 2.6f));
				b.Solid(V(0f, 1.6f, 0.85f), V(1.9f, 0.8f, 0.6f));
			});
			list.Add(FortressPart.Mangonel, Facing.Any, "Mangonel", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.85f - 0.13f, 0.5f, -1.7f, k * 0.85f + 0.13f, 0.82f, 1.7f, 0.03f, 2);
					b.Box(k * 0.85f - 0.11f, 0.8f, 0.35f, k * 0.85f + 0.11f, 2.35f, 0.6f, 0.025f, 1);
					b.Beam(V(k * 0.85f, 0.8f, 1.55f), V(k * 0.85f, 2.0f, 0.58f), 0.14f, 0.15f, V(1f, 0f, 0f));
					b.Beam(V(k * 0.85f, 0.8f, -0.7f), V(k * 0.85f, 1.9f, 0.38f), 0.12f, 0.13f, V(1f, 0f, 0f));
				}
				foreach (float z in new[] { -1.5f, 1.5f }) b.Box(-0.85f, 0.54f, z - 0.11f, 0.85f, 0.78f, z + 0.11f, 0.02f, 0);
				b.Box(-1.05f, 2.2f, 0.33f, 1.05f, 2.45f, 0.62f, 0.03f, 0);
				// Leather and straw where the arm strikes.
				b.Use(Swatch.Leather);
				b.Box(-0.4f, 2.02f, 0.2f, 0.4f, 2.5f, 0.42f, 0.08f);
				b.Use(Surface.Rope);
				b.Round(V(-0.98f, 0.66f, 0.1f), V(0.98f, 0.66f, 0.1f), 0.15f, 0.15f, b.Sides(9));
				if (b.Middling) b.RopeLine(V(0f, 1.35f, -1.05f), V(0f, 0.78f, -1.5f), 0.02f, 0.025f, 3);
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.98f, 0.66f, 0.1f), V(k * 1.06f, 0.66f, 0.1f), 0.2f, 0.2f, b.Sides(10));
				b.Use(Surface.Timber);
				b.Limb(new[] { V(0f, 0.7f, 0.1f), V(0f, 1.15f, -0.75f), V(0f, 1.55f, -1.6f) }, new[] { 0.09f, 0.08f, 0.06f }, b.Sides(8));
				b.Lathe(V(0f, 1.52f, -1.75f), new[] { P(0f, 0f), P(0.22f, 0.04f), P(0.3f, 0.18f), P(0.26f, 0.18f), P(0.18f, 0.08f), P(0f, 0.05f) }, b.Sides(10));
				b.Use(Surface.Rock);
				b.Boulder(V(0f, 1.75f, -1.75f), V(0.2f, 0.19f, 0.2f), 0.3f, b.Fine ? 4 : 3);
				for (int i = 0; i < 4; i++) Wheel(b, V((i % 2 == 0 ? -1f : 1f) * 1.12f, 0.52f, i < 2 ? 1.15f : -1.15f), 0.52f, 0.14f);
				b.SolidBetween(-1.15f, 0f, -1.75f, 1.15f, 1f, 1.75f);
				b.SolidBetween(-1.05f, 1f, -0.2f, 1.05f, 2.45f, 1f);
				b.SolidBetween(-0.3f, 1f, -2f, 0.3f, 1.9f, 0f);
			});
			list.Add(FortressPart.SiegeWheel, Facing.Any, "Siege Wheel", b =>
			{
				Wheel(b, V(0f, 0.75f, 0f), 0.75f, 0.2f);
				b.SolidBetween(-0.12f, 0f, -0.6f, 0.12f, 1.5f, 0.6f);
			});
			list.Add(FortressPart.RamShed, Facing.Any, "Ram Shed", b =>
			{
				// A steep roof on wheels, 5 m long, with wet hides over the planks.
				const float half = 1.35f, end = 2.5f, eaves = 1.75f, ridge = 3.35f;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * half - 0.12f, 0.62f, -end, k * half + 0.12f, 0.86f, end, 0.025f, 2);
					for (int i = 0; i < 3; i++) b.Box(k * half - 0.09f, 0.86f, -end + 0.08f + i * (end - 0.17f), k * half + 0.09f, eaves + 0.15f, -end + 0.26f + i * (end - 0.17f), 0.02f, 1);
					b.Box(k * half - 0.1f, eaves + 0.1f, -end, k * half + 0.1f, eaves + 0.28f, end, 0.02f, 2);
				}
				for (int i = 0; i < 3; i++)
				{
					float z = -end + 0.17f + i * (end - 0.17f);
					for (int k = -1; k <= 1; k += 2) b.Beam(V(k * (half + 0.1f), eaves + 0.1f, z), V(0f, ridge, z), 0.14f, 0.15f, V(0f, 0f, 1f));
					if (i != 1) b.Box(-half, eaves + 0.12f, z - 0.08f, half, eaves + 0.28f, z + 0.08f, 0.02f, 0);
				}
				b.Box(-0.09f, ridge - 0.1f, -end - 0.15f, 0.09f, ridge + 0.08f, end + 0.15f, 0.02f, 2);
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 lift = V(k * 0.13f, 0.09f, 0f), low = V(k * (half + 0.42f), eaves - 0.28f, 0f) + lift, high = V(0f, ridge, 0f) + lift, back = V(0f, 0f, -end - 0.12f), front = V(0f, 0f, end + 0.12f);
					b.Use(Surface.Planks);
					Face(b, low + back, low + front, high + front, high + back, V(-k, -1f, 0f), 2);
					b.Use(Surface.Hide);
					Vector3 skin = V(k * 0.035f, 0.03f, 0f);
					int hides = b.Middling ? 4 : 1;
					for (int i = 0; i < hides; i++)
					{
						float z0 = -end - 0.14f + (end * 2f + 0.28f) * i / hides, z1 = -end - 0.14f + (end * 2f + 0.28f) * (i + 1) / hides, sag = b.Fine ? b.Random.Between(-0.1f, 0.12f) : 0f;
						Vector3 down = V(k * 0.05f, -0.06f, 0f) * (1f + sag * 4f);
						Face(b, low + skin + down + V(0f, 0f, z0 - 0.02f), low + skin + down * 0.6f + V(0f, 0f, z1 + 0.02f), high + skin * (1f + i % 2 * 0.4f) + V(0f, 0f, z1 + 0.02f), high + skin * (1f + i % 2 * 0.4f) + V(0f, 0f, z0 - 0.02f), V(k, 1f, 0f));
					}
				}
				b.Use(Surface.Planks);
				b.Box(-0.2f, ridge + 0.08f, -end - 0.15f, 0.2f, ridge + 0.15f, end + 0.15f, 0.02f, 2);
				b.Use(Surface.Rope);
				for (int side = -1; side <= 1; side += 2) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.12f, ridge - 0.1f, side * 1.5f), V(k * 0.17f, 1.3f, side * 1.5f), 0.025f, 0.025f, 5);
				for (int i = 0; i < 4; i++) Wheel(b, V((i % 2 == 0 ? -1f : 1f) * (half + 0.28f), 0.6f, i < 2 ? 1.6f : -1.6f), 0.6f, 0.15f);
				b.Use(Surface.Log);
				for (int side = -1; side <= 1; side += 2) b.Round(V(-half - 0.3f, 0.6f, side * 1.6f), V(half + 0.3f, 0.6f, side * 1.6f), 0.07f, 0.07f, b.Sides(8));
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * half - 0.35f, 0f, -end, k * half + 0.35f, 2.2f, end);
			});
			list.Add(FortressPart.RamLog, Facing.Any, "Ram", b =>
			{
				// Hangs from the pivot 2 m over it, the head towards +z.
				b.Use(Surface.Log);
				b.Round(V(0f, -2.05f, -2.7f), V(0f, -2.05f, 3.0f), 0.19f, 0.22f, b.Sides(12));
				b.Use(Surface.Metal);
				b.Push(V(0f, -2.05f, 2.9f), V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { P(0.25f, 0f), P(0.27f, 0.3f), P(0.2f, 0.5f), P(0.1f, 0.62f), P(0f, 0.64f) }, b.Sides(10));
				b.Pop();
				for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(k * 0.2f, -1.95f, 3.1f), V(k * 0.38f, -1.86f, 3.05f), V(k * 0.42f, -1.98f, 3.3f), V(k * 0.33f, -2.06f, 3.42f) }, new[] { 0.09f, 0.08f, 0.055f, 0.02f }, b.Sides(7));
				b.Round(V(0f, -2.05f, 1.42f), V(0f, -2.05f, 1.58f), 0.225f, 0.225f, b.Sides(10));
				b.Round(V(0f, -2.05f, -1.58f), V(0f, -2.05f, -1.42f), 0.21f, 0.21f, b.Sides(10));
				b.Use(Surface.Rope);
				for (int i = 0; i < (b.Fine ? 4 : 0); i++) b.Round(V(-0.5f, -2.05f, -2.2f + i * 1.2f), V(0.5f, -2.05f, -2.2f + i * 1.2f), 0.03f, 0.03f, 6);
			});
			Panel(list, FortressPart.HidePanel, "Hide Panel", b =>
			{
				b.Use(Surface.Planks);
				int boards = b.Fine ? 7 : 1;
				for (int i = 0; i < boards; i++) b.Box(-1f + 2f * i / boards + 0.004f * (i > 0 ? 1f : 0f), 0f, -0.07f, -1f + 2f * (i + 1) / boards - 0.004f * (i < boards - 1 ? 1f : 0f), High, -0.01f, 0f, 1, Faces.None, true);
				b.Use(Surface.Hide);
				// Raw hides, nailed on wet and overlapping.
				int across = b.Middling ? 2 : 1, up = b.Middling ? 3 : 1;
				for (int j = 0; j < up; j++)
				{
					for (int i = 0; i < across; i++)
					{
						float x0 = -1f + 2f * i / across, x1 = -1f + 2f * (i + 1) / across, y0 = High * j / up, y1 = High * (j + 1) / up, z = 0.005f + ((i + j) % 2) * 0.012f, rag = b.Fine ? 0.09f : 0f;
						float l = i == 0 ? 0f : 0.05f, r = i == across - 1 ? 0f : 0.05f;
						var outline = b.Fine
							? new[] { P(x0 - l, y0 - (j > 0 ? 0.04f : 0f)), P(x0 + 0.33f, y0 - (j > 0 ? rag : 0f)), P(x0 + 0.62f, y0 - (j > 0 ? 0.02f : 0f)), P(x1 + r, y0 - (j > 0 ? rag * 0.7f : 0f)), P(x1 + r, y1), P(x0 - l, y1) }
							: new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) };
						b.Extrude(outline, -0.01f, z + 0.012f, 0f);
					}
				}
				b.SolidBetween(-1f, 0f, -0.1f, 1f, High, 0.05f);
			});
			list.Add(FortressPart.SiegeBridge, Facing.Any, "Assault Bridge", b =>
			{
				// Let down from a tower's top floor on to a wall, 2.4 m long.
				b.Use(Surface.Planks);
				int boards = b.Fine ? 8 : 1;
				for (int i = 0; i < boards; i++) b.Box(-0.95f, -0.07f, 2.4f * i / boards + 0.005f, 0.95f, 0f, 2.4f * (i + 1) / boards - 0.005f, b.Fine ? 0.01f : 0f, 0, Faces.None, true);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.78f - 0.07f, -0.22f, 0f, k * 0.78f + 0.07f, -0.07f, 2.42f, 0.02f, 2);
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Limb(new[] { V(k * 0.78f, -0.12f, 2.38f), V(k * 0.78f, -0.1f, 2.7f), V(k * 0.78f, -0.3f, 2.84f), V(k * 0.78f, -0.5f, 2.74f) }, new[] { 0.045f, 0.045f, 0.035f, 0.008f }, b.Sides(6));
					b.Round(V(k * 0.88f, 0f, 2.3f), V(k * 0.92f, 2.6f, 0.02f), 0.025f, 0.025f, 4);
				}
				b.SolidBetween(-0.95f, -0.2f, -0.1f, 0.95f, 0f, 2.4f);
			});
			for (int n = 1; n <= 2; n++) list.Add(FortressPart.StoneShot, Facing.Any, "Stone Shot " + n, b =>
			{
				b.Use(Surface.Carved);
				const float r = 0.2f;
				for (int y = 0; y < 3; y++) for (int i = 0; i < 3 - y; i++) for (int k = 0; k < 3 - y; k++)
				{
					if (y == 2 && b.Random.Chance(0.5f)) continue;
					b.Ball(V((i - (2 - y) * 0.5f) * r * 2.02f, r * 0.96f + y * r * 1.42f, (k - (2 - y) * 0.5f) * r * 2.02f), V(r, r, r) * b.Random.Between(0.93f, 1.02f), b.Fine ? 8 : 5);
				}
				b.SolidBetween(-0.6f, 0f, -0.6f, 0.6f, 0.6f, 0.6f);
			});
		}

		/// <summary>A disc wheel of planks with an iron tyre, its axle along x.</summary>
		private static void Wheel(PieceBuilder b, Vector3 hub, float r, float thick)
		{
			b.Push(hub, V(0f, 0f, 90f));
			int sides = b.Sides(16);
			b.Use(Surface.Planks);
			b.Lathe(Vector3.zero, new[] { P(0f, -thick * 0.5f), P(r - 0.05f, -thick * 0.5f), P(r - 0.05f, thick * 0.5f), P(0f, thick * 0.5f) }, sides, 0f, 360f, 30f);
			b.Use(Surface.Metal);
			b.Lathe(Vector3.zero, new[] { P(r - 0.06f, -thick * 0.54f), P(r, -thick * 0.54f), P(r, thick * 0.54f), P(r - 0.06f, thick * 0.54f) }, sides, 0f, 360f, 30f);
			b.Use(Surface.Timber);
			b.Lathe(Vector3.zero, new[] { P(0f, -thick * 0.85f), P(r * 0.2f, -thick * 0.85f), P(r * 0.24f, 0f), P(r * 0.2f, thick * 0.85f), P(0f, thick * 0.85f) }, b.Sides(9), 0f, 360f, 30f);
			if (b.Fine)
			{
				for (int side = -1; side <= 1; side += 2) for (int k = -1; k <= 1; k += 2) b.Box(-r * 0.86f, side > 0 ? thick * 0.5f : -thick * 0.5f - 0.035f, k * r * 0.5f - 0.05f, r * 0.86f, side > 0 ? thick * 0.5f + 0.035f : -thick * 0.5f, k * r * 0.5f + 0.05f, 0.008f, 0);
			}
			b.Pop();
		}
	}
}
