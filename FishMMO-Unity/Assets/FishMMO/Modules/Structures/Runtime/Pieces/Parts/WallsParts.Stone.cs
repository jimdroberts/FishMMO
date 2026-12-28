using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Walls a farmer or a mason builds: stone laid dry, in mortar and on edge, brick, snow, earth.</summary>
	internal static partial class WallsParts
	{
		private static void Stone(List<BuiltinPiece> list)
		{
			for (int n = 1; n <= 3; n++) Panel(list, WallsPart.DrystoneWall, "Drystone Wall " + n, b => Drystone(b, null)).Ruin = b =>
			{
				float low = b.Random.Between(-0.5f, 0.5f);
				Drystone(b, x => 0.35f + 0.85f * Math.Min(1f, Math.Abs(x - low) * 1.1f));
				Fallen(b, 14, Surface.Rock);
			};
			list.Add(WallsPart.DrystoneCheek, Facing.Any, "Drystone Cheek", b =>
			{
				b.Use(Surface.Rock);
				if (b.Level > 0)
				{
					b.Box(-0.33f, -0.3f, -0.36f, 0.33f, 1.42f, 0.36f, 0f, 0, Faces.Bottom);
					b.SolidBetween(-0.32f, 0f, -0.35f, 0.32f, 1.42f, 0.35f);
					return;
				}
				float y = -0.3f;
				for (int i = 0; i < 11; i++)
				{
					float high = b.Random.Between(0.12f, 0.17f), a = 0.33f - i * 0.004f + b.Random.Between(-0.015f, 0.02f), c = 0.36f - i * 0.005f + b.Random.Between(-0.015f, 0.02f);
					// Long stones cross the short pairs below them.
					if (i % 2 == 0) b.Box(-a, y, -c, a, y + high - 0.008f, c, 0.022f, 0, Faces.None, true);
					else for (int k = -1; k <= 1; k += 2) b.Box(k < 0 ? -a : 0.01f, y, -c, k < 0 ? -0.01f : a, y + high - 0.008f, c, 0.022f, 0, Faces.None, true);
					y += high;
				}
				b.Box(-0.39f, y, -0.42f, 0.39f, y + 0.09f, 0.42f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(-0.33f, 0f, -0.36f, 0.33f, y + 0.09f, 0.36f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.MortaredWall, "Mortared Wall " + n, Mortared);
			list.Add(WallsPart.MortaredPier, Facing.Any, "Mortared Pier", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.33f, -0.5f, -0.33f, 0.33f, 1.72f, 0.33f, 0.012f, -1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Box(-0.37f, -0.5f, -0.37f, 0.37f, 0.16f, 0.37f, 0.02f, -1, Faces.Bottom);
				Cap(b, 0.42f, 1.72f, 0.12f, 0.24f);
				b.SolidBetween(-0.33f, 0f, -0.33f, 0.33f, 1.85f, 0.33f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.BrickWall, "Garden Brick Wall " + n, BrickPanel);
			list.Add(WallsPart.BrickPier, Facing.Any, "Garden Brick Pier", b =>
			{
				b.Use(Surface.Brick);
				b.Box(-0.29f, 0.3f, -0.29f, 0.29f, 1.98f, 0.29f, 0.008f, -1, Faces.Ends);
				b.Box(-0.35f, -0.5f, -0.35f, 0.35f, 0.3f, 0.35f, 0.008f, -1, Faces.Bottom);
				if (b.Middling) b.Box(-0.33f, 1.74f, -0.33f, 0.33f, 1.88f, 0.33f, 0.006f, -1);
				b.Use(Surface.StoneTrim);
				Cap(b, 0.38f, 1.98f, 0.09f, 0.1f);
				if (b.Middling)
				{
					b.Lathe(new Vector3(0f, 2.1f, 0f), new[] { new Vector2(0.16f, 0f), new Vector2(0.09f, 0.08f), new Vector2(0.09f, 0.12f) }, b.Sides(12));
					b.Ball(new Vector3(0f, 2.38f, 0f), new Vector3(0.19f, 0.19f, 0.19f), 12);
				}
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 2.1f, 0.3f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.SlabWall, "Slab Wall " + n, b =>
			{
				// Flagstones on edge, sunk into the ground and leaned on each other.
				b.Use(Surface.Carved);
				float x = -1f;
				while (x < 0.99f)
				{
					float w = b.Random.Between(0.42f, 0.72f), to = 1f - x - w < 0.4f ? 1f : x + w, high = b.Random.Between(0.98f, 1.4f), slope = b.Random.Between(-0.1f, 0.1f), thick = b.Random.Between(0.05f, 0.075f), lean = b.Random.Between(-0.05f, 0.05f), z = b.Random.Between(-0.03f, 0.03f), notch = b.Random.Between(0.04f, 0.16f);
					float l = x <= -1f ? x : x + 0.008f, r = to >= 1f ? to : to - 0.008f;
					if (!b.Fine) b.Hexa(Slab(l, r, -0.4f, high - slope, high + slope, z - thick, z + thick, lean), 0f, 1, Faces.Bottom);
					else
					{
						b.Push(new Vector3(0f, 0f, z), new Vector3(lean * 40f, 0f, 0f));
						b.Extrude(new[] { new Vector2(l, -0.4f), new Vector2(r, -0.4f), new Vector2(r, high + slope - notch), new Vector2(r - (r - l) * 0.18f, high + slope), new Vector2(l + (r - l) * 0.3f, high - slope * 0.4f), new Vector2(l, high - slope - notch * 0.5f) }, -thick, thick, 0.018f, 1);
						b.Pop();
					}
					x = to;
				}
				b.SolidBetween(-1f, 0f, -0.1f, 1f, 1.2f, 0.1f);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.SnowWall, "Snow Wall " + n, b =>
			{
				b.Use(Surface.Snow);
				int rows = 3;
				for (int row = 0; row < rows; row++)
				{
					float y0 = row == 0 ? -0.3f : row * 0.46f, y1 = (row + 1) * 0.46f, half = 0.40f - row * 0.05f, x = -1f;
					while (x < 0.99f)
					{
						float w = b.Random.Between(0.55f, 0.85f) * (x <= -1f && row % 2 == 1 ? 0.6f : 1f), to = 1f - x - w < 0.35f ? 1f : x + w, o = b.Random.Between(-0.02f, 0.03f);
						b.Box(x, y0 + (row > 0 ? 0.008f : 0f), -half - o, to, y1, half + o, b.Fine ? 0.055f : 0f, -1, Faces.Bottom);
						x = to;
					}
				}
				// Wind has laid a soft ridge on top and drifts at the foot.
				Drift(b, 1.36f, 0.30f, 0.20f, 0f);
				Drift(b, -0.05f, 0.5f, 0.30f, 0.32f);
				b.SolidBetween(-1f, 0f, -0.4f, 1f, 1.45f, 0.4f);
			});
			list.Add(WallsPart.SnowPost, Facing.Any, "Snow Post", b =>
			{
				b.Use(Surface.Snow);
				for (int i = 0; i < 4; i++)
				{
					float half = 0.46f - i * 0.045f;
					b.Push(Vector3.zero, new Vector3(0f, i * 7f - 9f, 0f));
					b.Box(-half, i == 0 ? -0.3f : i * 0.45f, -half, half, (i + 1) * 0.45f - 0.01f, half, b.Fine ? 0.07f : 0f, -1, Faces.Bottom);
					b.Pop();
				}
				b.Use(Surface.ClearIce);
				b.Lathe(new Vector3(0f, 1.76f, 0f), new[] { new Vector2(0.24f, 0f), new Vector2(0.26f, 0.16f), new Vector2(0.14f, 0.42f), new Vector2(0f, 0.68f) }, 6, 0f, 360f, 5f);
				b.SolidBetween(-0.4f, 0f, -0.4f, 0.4f, 1.85f, 0.4f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.ClearanceRow, "Clearance Row " + n, b =>
			{
				// What a hundred years of ploughing turned up, thrown to the field's edge and grown over.
				Mound(b, Surface.Moss, 1.05f, 0.62f, 0.18f, 0.12f);
				b.Use(Surface.Rock);
				int stones = b.Fine ? 17 : b.Middling ? 9 : 4;
				for (int i = 0; i < stones; i++)
				{
					float s = b.Random.Between(0.16f, 0.38f), z = b.Random.Between(-0.7f, 0.7f), x = -0.85f + 1.7f * i / (stones - 1f);
					float y = 0.62f * (1f - z * z / 1.1f) - 0.02f;
					b.Boulder(new Vector3(x * (1f - s * 0.4f), y, z), new Vector3(s * b.Random.Between(0.9f, 1.3f), s * 0.72f, s), 0.45f, 3, 0f);
				}
				b.SolidBetween(-1f, 0f, -0.6f, 1f, 0.8f, 0.6f);
			}).Breaks = false;
			Panel(list, WallsPart.EarthBank, "Earth Bank", b =>
			{
				Mound(b, Surface.Moss, 2.5f, 1.9f, 0.55f, 0.05f);
				b.Solid(new Vector3(0f, 0.65f, 0f), new Vector3(2f, 1.3f, 2.9f));
				b.SolidBetween(-1f, 1.3f, -0.75f, 1f, 1.9f, 0.75f);
			}).Breaks = false;
			list.Add(WallsPart.EarthMound, Facing.Any, "Earth Mound", b =>
			{
				b.Use(Surface.Moss);
				int around = b.Sides(24);
				Vector2[] half = Profile(2.5f, 1.9f, 0.55f, b.Fine ? 8 : 4);
				var net = new Vector3[half.Length, around + 1];
				for (int i = 0; i < half.Length; i++)
				{
					for (int k = 0; k <= around; k++) net[i, k] = On(360f * k / around, half[i].x, half[i].y);
				}
				b.Net(net, 60f, true);
				b.SolidBetween(-1.45f, 0f, -1.45f, 1.45f, 1.3f, 1.45f);
				b.SolidBetween(-0.7f, 1.3f, -0.7f, 0.7f, 1.9f, 0.7f);
			});
			list.Add(WallsPart.StoneStile, Facing.Any, "Stone Stile", b =>
			{
				// Long stones built through the wall stand out on both sides as steps.
				b.Use(Surface.Rock);
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 5; i++)
					{
						float y = 0.2f + i * 0.2f, z = 1.87f - i * 0.29f, near = 0.18f;
						b.Box(-0.45f + b.Random.Between(-0.03f, 0.03f), y - 0.12f, side > 0 ? near : -z, 0.45f + b.Random.Between(-0.03f, 0.03f), y, side > 0 ? z : -near, 0.025f, 0, Faces.None, true);
						b.SolidBetween(-0.45f, y - 0.2f, side > 0 ? near : -z, 0.45f, y, side > 0 ? z : -near);
						if (i > 0) b.Box(-0.34f, y - 0.2f, side > 0 ? near : -z + 0.12f, 0.34f, y - 0.12f, side > 0 ? z - 0.12f : -near, 0.02f, 0, Faces.Ends, true);
					}
				}
				b.Box(-0.45f, 1.0f, -0.42f, 0.45f, 1.2f, 0.42f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(-0.45f, 0f, -0.42f, 0.45f, 1.2f, 0.42f);
				// Two uprights to hold on to.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Hexa(Slab(k * 0.62f - 0.1f, k * 0.62f + 0.1f, -0.3f, 1.85f, 1.78f, -0.17f, 0.17f, 0f), 0.03f, 1, Faces.Bottom);
					b.SolidBetween(k * 0.62f - 0.1f, 0f, -0.17f, k * 0.62f + 0.1f, 1.8f, 0.17f);
				}
			});
		}

		/// <summary>An upright slab with a sloping head.</summary>
		private static Vector3[] Slab(float x0, float x1, float y0, float left, float right, float z0, float z1, float lean) => new[]
		{
			new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x0, left, z0 + lean), new Vector3(x1, right, z0 + lean),
			new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x0, left, z1 + lean), new Vector3(x1, right, z1 + lean),
		};

		/// <summary>A square cap with a low pyramid on it.</summary>
		private static void Cap(PieceBuilder b, float half, float y, float thick, float rise)
		{
			b.Box(-half, y, -half, half, y + thick, half, 0.02f, 0, Faces.None, true);
			for (int k = 0; k < 4; k++)
			{
				b.Push(new Vector3(0f, y + thick, 0f), new Vector3(0f, k * 90f, 0f));
				b.Triangle(new Vector3(-half + 0.02f, 0f, half - 0.02f), new Vector3(half - 0.02f, 0f, half - 0.02f), new Vector3(0f, rise, 0f));
				b.Pop();
			}
		}

		private static void Drystone(PieceBuilder b, Func<float, float> top)
		{
			const float high = 1.1f, foot = 0.34f, head = 0.21f;
			if (b.Fine) Stones(b, -1f, 1f, -0.3f, high, foot, head, 7, 0.2f, 0.42f, Surface.Rock, top);
			else if (top == null)
			{
				b.Use(Surface.Stone);
				Battered(b, -1f, 1f, -0.3f, high, foot, head, 0f, Faces.Bottom);
			}
			else
			{
				b.Use(Surface.Stone);
				for (int i = 0; i < 4; i++) Battered(b, -1f + i * 0.5f, -0.5f + i * 0.5f, -0.3f, Math.Min(high, top(-0.75f + i * 0.5f)), foot, head + 0.05f, 0f, Faces.Bottom);
			}
			b.SolidBetween(-1f, 0f, -0.3f, 1f, top == null ? 1.32f : 0.7f, 0.3f);
			// Copestones on edge: their weight holds the rest.
			b.Use(Surface.Rock);
			float x = -1f;
			while (x < 0.99f)
			{
				float w = b.Fine ? b.Random.Between(0.11f, 0.2f) : b.Middling ? 0.5f : 2f, to = 1f - x - w < 0.1f ? 1f : x + w, tall = b.Random.Between(0.19f, 0.29f), half = head + b.Random.Between(0.0f, 0.05f);
				if (top == null || top((x + to) * 0.5f) > high)
				{
					b.Hexa(new[]
					{
						new Vector3(x, high - 0.01f, -half), new Vector3(to, high - 0.01f, -half), new Vector3(x + 0.004f, high + tall * 0.8f, -half * 0.8f), new Vector3(to - 0.012f, high + tall * 0.75f, -half * 0.8f),
						new Vector3(x, high - 0.01f, half), new Vector3(to, high - 0.01f, half), new Vector3(x + 0.004f, high + tall, half * 0.75f), new Vector3(to - 0.012f, high + tall * 0.95f, half * 0.75f),
					}, b.Fine ? 0.018f : 0f, 1, Faces.Bottom);
				}
				x = to;
			}
		}

		private static void Mortared(PieceBuilder b)
		{
			const float half = 0.24f, high = 1.42f;
			b.Use(Surface.Stone);
			b.Box(-1f, 0.12f, -half, 1f, high, half, 0f, -1, Faces.Ends);
			b.Use(Surface.StoneTrim);
			Battered(b, -1f, 1f, -0.5f, 0.12f, half + 0.05f, half + 0.05f, 0f, Faces.Ends | Faces.Sides);
			for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(-1f, 0.12f, k * (half + 0.05f)), new Vector3(1f, 0.12f, k * (half + 0.05f)), new Vector3(1f, 0.17f, k * half), new Vector3(-1f, 0.17f, k * half), new Vector3(0f, 1f, k), 0);
			// Coping with a ridge, in stones of about a metre.
			int stones = b.Fine ? 3 : 1;
			float x = -1f;
			for (int i = 0; i < stones; i++)
			{
				float to = i == stones - 1 ? 1f : x + 2f / stones + b.Random.Between(-0.08f, 0.08f), o = half + 0.08f;
				Battered(b, x, to, high, high + 0.10f, o, o, 0.014f, Faces.None);
				Battered(b, x, to, high + 0.10f, high + 0.24f, o - 0.02f, 0.06f, 0.012f, Faces.Bottom);
				x = to;
			}
			b.SolidBetween(-1f, 0f, -half, 1f, high + 0.2f, half);
			if (!b.Fine) return;
			// Stones that were left proud for ties, and a drain.
			b.Use(Surface.Carved);
			for (int i = 0; i < 3; i++)
			{
				float cx = b.Random.Between(-0.8f, 0.8f), cy = b.Random.Between(0.35f, 1.2f);
				b.Box(cx - 0.14f, cy - 0.07f, -half - 0.018f, cx + 0.14f, cy + 0.07f, half + 0.018f, 0.015f, 0, Faces.None, true);
			}
		}

		private static void BrickPanel(PieceBuilder b)
		{
			const float half = 0.13f, rib = 0.17f, high = 1.55f;
			b.Use(Surface.Brick);
			b.Box(-1f, 0.28f, -half, 1f, high, half, 0f, -1, Faces.Ends);
			b.Box(-1f, -0.5f, -0.22f, 1f, 0.22f, 0.22f, 0f, -1, Faces.Ends);
			for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(-1f, 0.22f, k * 0.22f), new Vector3(1f, 0.22f, k * 0.22f), new Vector3(1f, 0.28f, k * half), new Vector3(-1f, 0.28f, k * half), new Vector3(0f, 1f, k), 0);
			if (b.Middling)
			{
				// Panels between flat ribs, and a frieze under the coping.
				b.Box(-1f, high - 0.22f, -rib, 1f, high, rib, 0f, -1, Faces.Sides | Faces.Top);
				foreach (float at in new[] { -0.92f, 0f, 0.92f }) b.Box(at - 0.08f, 0.24f, -rib, at + 0.08f, high - 0.2f, rib, 0f, -1, Faces.Ends);
				if (b.Fine) for (int i = 0; i < 10; i++) b.Box(-0.95f + i * 0.2f, high - 0.3f, -rib + 0.004f, -0.85f + i * 0.2f, high - 0.22f, rib - 0.004f, 0f, -1, Faces.Top);
			}
			b.Use(Surface.StoneTrim);
			int stones = b.Fine ? 2 : 1;
			for (int i = 0; i < stones; i++)
			{
				float x0 = -1f + 2f * i / stones, x1 = -1f + 2f * (i + 1) / stones;
				Battered(b, x0, x1, high, high + 0.06f, 0.24f, 0.24f, 0.01f);
				Battered(b, x0, x1, high + 0.06f, high + 0.15f, 0.23f, 0.09f, 0.012f, Faces.Bottom);
			}
			b.SolidBetween(-1f, 0f, -0.2f, 1f, high + 0.12f, 0.2f);
		}

		/// <summary>Half a bank's outline from its middle to its foot.</summary>
		private static Vector2[] Profile(float half, float high, float crown, int steps)
		{
			var points = new Vector2[steps + 2];
			points[0] = new Vector2(0.001f, high);
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps, ease = t * t * (3f - 2f * t);
				points[i + 1] = new Vector2(crown + (half - crown) * t, high * (1f - ease) - (i == steps ? 0.25f : 0f));
			}
			return points;
		}

		/// <summary>A bank 2 m long with the same outline at both ends and a rough back.</summary>
		private static void Mound(PieceBuilder b, Surface surface, float half, float high, float crown, float rough)
		{
			b.Use(surface);
			Vector2[] side = Profile(half, high, crown, b.Fine ? 8 : b.Middling ? 4 : 2);
			int along = b.Fine ? 6 : 1, n = side.Length;
			var net = new Vector3[along + 1, n * 2 - 1];
			for (int i = 0; i <= along; i++)
			{
				float x = -1f + 2f * i / along, free = 1f - x * x;
				for (int k = 0; k < n * 2 - 1; k++)
				{
					int at = Math.Abs(k - (n - 1));
					float z = k < n - 1 ? -side[at].x : side[at].x, bump = free * rough * (Noise(new Vector3(x * 1.7f, z * 1.4f, 3f), 17) - 0.45f) * 2f;
					net[i, k] = new Vector3(x, side[at].y + (at == n - 1 ? 0f : bump), at == 0 ? 0f : z);
				}
			}
			// Along x, then along +z: the light has to come from above.
			b.Net(Flip(net), 60f);
		}

		private static Vector3[,] Flip(Vector3[,] net)
		{
			int w = net.GetLength(0), h = net.GetLength(1);
			var turned = new Vector3[h, w];
			for (int i = 0; i < w; i++) for (int k = 0; k < h; k++) turned[k, i] = net[i, k];
			return turned;
		}

		private static void Drift(PieceBuilder b, float y, float half, float high, float z)
		{
			for (int side = z > 0f ? -1 : 1; side <= 1; side += 2)
			{
				int along = b.Fine ? 5 : 1, across = b.Fine ? 6 : 3;
				var net = new Vector3[across + 1, along + 1];
				for (int i = 0; i <= along; i++)
				{
					float x = -1f + 2f * i / along, free = 1f - x * x;
					for (int k = 0; k <= across; k++)
					{
						float t = -1f + 2f * k / across, up = (float)Math.Cos(t * Math.PI * 0.5) * high * (1f + free * 0.35f * (Noise(new Vector3(x * 2f, side, y), 5) - 0.5f));
						net[k, i] = new Vector3(x, y + up, side * z + t * half);
					}
				}
				b.Net(net, 70f);
			}
		}
	}
}
