using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What carved people hold, wear and stand beside. The surface is set by whoever calls.</summary>
	internal static class Gear
	{
		private static readonly Vector2[] Edge = { new Vector2(-1f, 0f), new Vector2(0f, 0.30f), new Vector2(1f, 0f), new Vector2(0f, -0.30f) };

		private static Vector3 Across(Vector3 along)
		{
			Vector3 side = Math.Abs(along.y) > 0.8f ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 1f, 0f);
			return StructureMath.Unit(side - along * Vector3.Dot(side, along));
		}

		/// <summary>A sword held at the grip, its blade running along <paramref name="way"/>.</summary>
		/// <param name="flat">The way the flat of the blade looks.</param>
		public static void Sword(PieceBuilder b, Vector3 grip, Vector3 way, Vector3 flat, float length, float size = 1f)
		{
			way = StructureMath.Unit(way);
			flat = StructureMath.Unit(flat - way * Vector3.Dot(flat, way));
			Vector3 side = Vector3.Cross(flat, way), guard = grip + way * (0.075f * size);
			var outline = new Vector2[4];
			for (int i = 0; i < 4; i++) outline[i] = Edge[i] * (0.036f * size);
			b.Sweep(new[] { guard, guard + way * (length * 0.10f), guard + way * (length * 0.86f), guard + way * length }, outline, flat, new[] { 1f, 1f, 0.72f, 0.06f }, true, 20f);
			b.Beam(guard - side * (0.125f * size), guard + side * (0.125f * size), 0.030f * size, 0.036f * size, way, 0.008f * size);
			for (int k = -1; k <= 1; k += 2) b.Ball(guard + side * (k * 0.130f * size), new Vector3(0.023f, 0.023f, 0.023f) * size, 7);
			b.Round(guard, grip - way * (0.10f * size), 0.016f * size, 0.014f * size, 7);
			b.Ball(grip - way * (0.125f * size), new Vector3(0.034f, 0.034f, 0.034f) * size, 9);
		}

		public static void Spear(PieceBuilder b, Vector3 foot, Vector3 head, float size = 1f)
		{
			Vector3 way = StructureMath.Unit(head - foot);
			b.Round(foot, head - way * (0.26f * size), 0.019f * size, 0.017f * size, 8);
			var outline = new Vector2[4];
			for (int i = 0; i < 4; i++) outline[i] = Edge[i] * (0.050f * size);
			Vector3 from = head - way * (0.27f * size);
			b.Sweep(new[] { from, from + way * (0.085f * size), from + way * (0.27f * size) }, outline, new Vector3(0f, 0f, 1f), new[] { 0.35f, 1f, 0.04f }, true, 20f);
			b.Round(from - way * (0.05f * size), from + way * (0.02f * size), 0.026f * size, 0.023f * size, 8);
		}

		/// <summary>A staff with a crook that holds a stone, or with a ring at its top.</summary>
		public static void Staff(PieceBuilder b, Vector3 foot, float tall, int look, float size = 1f)
		{
			float r = 0.022f * size;
			Vector3 top = foot + new Vector3(0f, tall, 0f);
			if (look == 0)
			{
				var path = new List<Vector3> { foot, foot + new Vector3(0.008f, tall * 0.5f, 0f), top };
				for (int i = 1; i <= 8; i++)
				{
					StructureMath.SinCos(i * 34f, out float s, out float c);
					path.Add(top + new Vector3(-(1f - c) * 0.085f, s * 0.085f + 0.02f, 0f) * size);
				}
				b.Tube(path, r, 7);
				b.Ball(top + new Vector3(-0.088f, 0.03f, 0f) * size, new Vector3(0.046f, 0.058f, 0.046f) * size, 8);
			}
			else if (look == 1)
			{
				b.Round(foot, top, r, r * 0.9f, 8);
				b.Lathe(top - new Vector3(0f, 0.04f * size, 0f), new[] { new Vector2(0.8f * r, 0f), new Vector2(2.0f * r, 0.03f * size), new Vector2(1.0f * r, 0.06f * size) }, 10);
				b.Push(top + new Vector3(0f, 0.115f * size, 0f));
				var ring = new List<Vector3>();
				int steps = b.Sides(16);
				for (int i = 0; i <= steps; i++)
				{
					StructureMath.SinCos(360f * i / steps, out float s, out float c);
					ring.Add(new Vector3(s * 0.095f * size, c * 0.095f * size, 0f));
				}
				b.Tube(ring, 0.014f * size, 6, null, false);
				b.Ball(Vector3.zero, new Vector3(0.036f, 0.036f, 0.036f) * size, 8);
				for (int i = 0; i < 8 && b.Fine; i++)
				{
					StructureMath.SinCos(i * 45f, out float s, out float c);
					b.Round(new Vector3(s, c, 0f) * (0.03f * size), new Vector3(s, c, 0f) * (0.09f * size), 0.006f * size, 0.005f * size, 4, false, false);
				}
				b.Pop();
			}
			else
			{
				b.Round(foot, top, r, r * 0.9f, 8);
				b.Ball(top + new Vector3(0f, 0.03f * size, 0f), new Vector3(0.05f, 0.06f, 0.05f) * size, 9);
			}
		}

		/// <summary>A round shield, its face towards the turn given (degrees, x lifts it, y is the yaw).</summary>
		public static void RoundShield(PieceBuilder b, Vector3 at, Vector3 turn, float radius)
		{
			b.Push(at, turn);
			b.Push(Vector3.zero, new Vector3(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.10f * radius), new Vector2(radius * 0.96f, -0.10f * radius), new Vector2(radius, -0.05f * radius), new Vector2(radius, 0.02f * radius), new Vector2(radius * 0.90f, 0.04f * radius), new Vector2(radius * 0.88f, 0.01f * radius), new Vector2(radius * 0.60f, 0.11f * radius), new Vector2(radius * 0.26f, 0.17f * radius), new Vector2(radius * 0.24f, 0.22f * radius), new Vector2(radius * 0.14f, 0.32f * radius), new Vector2(0f, 0.35f * radius) }, 20, 0f, 360f, 30f);
			b.Pop();
			for (int i = 0; i < 8 && b.Fine; i++)
			{
				StructureMath.SinCos(i * 45f, out float s, out float c);
				b.Beam(new Vector3(s * radius * 0.27f, c * radius * 0.27f, radius * 0.17f), new Vector3(s * radius * 0.84f, c * radius * 0.84f, radius * 0.045f), radius * 0.07f, radius * 0.05f, new Vector3(0f, 0f, 1f), 0.004f);
			}
			b.Pop();
		}

		/// <summary>A long shield that comes to a point, a sun on it.</summary>
		public static void LongShield(PieceBuilder b, Vector3 at, Vector3 turn, float tall)
		{
			b.Push(at, turn);
			var outline = new List<Vector2>();
			int steps = b.Fine ? 7 : 3;
			for (int k = 1; k >= -1; k -= 2)
			{
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps;
					if (k < 0) t = 1f - t;
					float y = tall * (0.5f - t), half = tall * 0.30f * (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(t, 2.4)), 0.62);
					if (half < 0.001f && k < 0) continue;
					outline.Add(new Vector2(k * half, y));
				}
			}
			b.Extrude(outline, -0.018f, 0.018f, 0.008f, 1);
			var smaller = new List<Vector2>();
			foreach (Vector2 p in outline) smaller.Add(new Vector2(p.x * 0.80f, p.y * 0.84f + tall * 0.01f));
			b.Extrude(smaller, 0.01f, 0.032f, 0.008f, 1, false);
			if (b.Middling)
			{
				b.Push(new Vector3(0f, tall * 0.14f, 0.030f));
				b.Extrude(MonumentsParts.Star(8, tall * 0.135f, tall * 0.070f), 0f, 0.016f, 0.004f, -1, false);
				b.Pop();
			}
			b.Pop();
		}

		public static void Book(PieceBuilder b, Vector3 at, float size, bool open, float yaw = 0f, float pitch = 35f)
		{
			b.Push(at, new Vector3(pitch, yaw, 0f), new Vector3(size, size, size));
			if (open)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(Vector3.zero, new Vector3(0f, 0f, k * 9f));
					b.Box(k > 0 ? 0f : -0.165f, -0.018f, -0.12f, k > 0 ? 0.165f : 0f, -0.006f, 0.12f, 0.003f);
					b.Box(k > 0 ? 0f : -0.152f, -0.006f, -0.11f, k > 0 ? 0.152f : 0f, 0.020f, 0.11f, 0.007f);
					b.Pop();
				}
			}
			else
			{
				b.Box(-0.09f, -0.026f, -0.12f, 0.09f, 0.026f, 0.12f, 0.006f);
				b.Box(-0.082f, -0.018f, -0.125f, 0.095f, 0.018f, 0.125f, 0.004f);
			}
			b.Pop();
		}

		/// <summary>Half of a pair of feathered wings, folded or spread, from a shoulder blade at the origin towards +x and up.</summary>
		/// <param name="spread">0 hangs closed along the back, 1 stands wide.</param>
		public static void Wing(PieceBuilder b, Vector3 root, int side, float length, float spread, float back = -0.35f)
		{
			// An arm in two bones, feathers in three rows fanned along it.
			b.Push(root, Vector3.zero, new Vector3(side, 1f, 1f));
			float s = length;
			Vector3 P(float x, float y, float z) => new Vector3(x * (0.45f + 0.55f * spread), y, z + back * x * (1.2f - spread)) * s;
			Vector3 elbow = P(0.20f, 0.30f + 0.06f * spread, -0.05f), wrist = P(0.46f, 0.52f - 0.06f * spread, -0.06f), tip = P(0.60f + 0.16f * spread, 0.44f - 0.02f * spread, -0.06f);
			b.Tube(b.Fine ? Smooth(new[] { Vector3.zero, elbow, wrist, tip }, 4) : new List<Vector3> { Vector3.zero, elbow, wrist, tip }, 0.050f * s, 7);
			int rows = b.Fine ? 3 : 1;
			for (int row = rows - 1; row >= 0; row--)
			{
				int feathers = b.Fine ? 13 - row : 7;
				for (int i = 0; i < feathers; i++)
				{
					float t = i / (feathers - 1f), along = t * 3f;
					Vector3 a = along < 1f ? elbow * along : along < 2f ? elbow + (wrist - elbow) * (along - 1f) : wrist + (tip - wrist) * (along - 2f);
					// Near the body they hang straight down; at the tip they follow the arm out.
					float reach = (row == 0 ? 0.50f + 0.42f * t : row == 1 ? 0.33f + 0.20f * t : 0.18f + 0.08f * t) * s, turn = (8f + 62f * t * t * (0.35f + 0.65f * spread)) * (float)Math.PI / 180f;
					var way = new Vector3((float)Math.Sin(turn), -(float)Math.Cos(turn), back * 0.35f * (float)Math.Sin(turn));
					way = StructureMath.Unit(way);
					Vector3 wide = StructureMath.Unit(Vector3.Cross(new Vector3(0f, 0f, 1f), way)) * ((b.Fine ? 0.044f : 0.075f) * s);
					Vector3 lift = new Vector3(0f, 0f, (0.012f + row * 0.016f + 0.003f * (i % 2)) * s);
					Vector3 r = a + lift;
					b.Plank(new List<Vector3> { r - wide * 0.7f, r + way * (reach * 0.55f) - wide, r + way * (reach * 0.90f) - wide * 0.55f, r + way * reach - wide * 0.10f },
						new List<Vector3> { r + wide * 0.7f, r + way * (reach * 0.55f) + wide, r + way * (reach * 0.90f) + wide * 0.55f, r + way * reach + wide * 0.10f }, 0.012f * s);
				}
			}
			b.Pop();
		}
	}
}
