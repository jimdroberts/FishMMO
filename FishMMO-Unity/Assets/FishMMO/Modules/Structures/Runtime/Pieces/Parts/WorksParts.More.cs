using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>A pump's tower, a rope walk's gear, a bell in its mould.</summary>
	internal static partial class WorksParts
	{
		private static void More(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.Bank, Facing.Any, "Turf Bank", b =>
			{
				int across = b.Fine ? 5 : 2, up = b.Fine ? 3 : 1;
				var net = new Vector3[across + 1, up + 1];
				for (int i = 0; i <= across; i++) for (int k = 0; k <= up; k++)
				{
					// The edges stay where the next bank's are.
					float t = k / (float)up, bulge = i == 0 || i == across || k == 0 || k == up ? 0f : b.Random.Between(-0.06f, 0.1f);
					net[i, k] = V(-1f + 2f * i / across, -1.02f + 1.02f * t + bulge * 0.5f, 0.55f * (1f - t) + bulge);
				}
				b.Use(Surface.Moss);
				b.Net(net, 60f);
				// The ends are closed as far in as a terrace is deep.
				for (int s = -1; s <= 1; s += 2)
				{
					Vector3 foot = V(s, -1.02f, 0.55f), top = V(s, 0f, 0f), low = V(s, -1.02f, 0f), inner = V(s, -1.02f, -2.2f), over = V(s, 0f, -2.2f);
					if (s > 0) { b.Triangle(low, top, foot); b.Quad(inner, over, top, low); }
					else { b.Triangle(foot, top, low); b.Quad(low, top, over, inner); }
				}
				b.SolidBetween(-1f, -1f, -0.6f, 1f, 0f, 0.1f);
				b.SolidBetween(-1f, -1f, 0.1f, 1f, -0.5f, 0.3f);
			});
			list.Add(WorksPart.BankCorner, Facing.Any, "Turf Bank Corner", b =>
			{
				int around = b.Fine ? 6 : b.Middling ? 4 : 2;
				var net = new Vector3[around + 1, 4];
				for (int i = 0; i <= around; i++) for (int k = 0; k < 4; k++)
				{
					float t = k / 3f, r = 0.55f * (1f - t) + (i == 0 || i == around || k == 0 || k == 3 ? 0f : b.Random.Between(-0.03f, 0.05f));
					net[i, k] = On(90f * i / around, r, -1.02f + 1.02f * t);
				}
				b.Use(Surface.Moss);
				b.Net(net, 60f);
				b.SolidBetween(0f, -1f, 0f, 0.25f, -0.3f, 0.25f);
			});
			list.Add(WorksPart.PumpTower, Facing.Any, "Pump Tower", b =>
			{
				const float foot = 1f, head = 0.22f, tall = 5.2f;
				Vector3 Leg(int k, float y) { float r = foot + (head - foot) * y / tall; return V((k == 0 || k == 3 ? -1f : 1f) * r, y, (k < 2 ? 1f : -1f) * r); }
				for (int k = 0; k < 4; k++)
				{
					Vector3 low = Leg(k, 0f);
					b.Use(Surface.StoneTrim);
					b.Worn(low.x - 0.17f, -0.25f, low.z - 0.17f, low.x + 0.17f, 0.14f, low.z + 0.17f, 0.03f, 0.03f);
					b.Use(Surface.Timber);
					b.Beam(Leg(k, 0.05f), Leg(k, tall), 0.12f, 0.12f, V(1f, 0f, 0f), 0.015f);
					int n = (k + 1) % 4;
					// Girts and crossed braces between the legs; the two on the street side leave the pump free.
					foreach (float y in new[] { 1.9f, 3.6f }) b.Beam(Leg(k, y), Leg(n, y), 0.07f, 0.09f, Up, 0.01f);
					if (!b.Middling) continue;
					b.Beam(Leg(k, 1.95f), Leg(n, 3.55f), 0.04f, 0.07f, Up, 0.006f);
					b.Beam(Leg(n, 1.95f), Leg(k, 3.55f), 0.04f, 0.07f, Up, 0.006f);
					if (k != 0) { b.Beam(Leg(k, 0.2f), Leg(n, 1.85f), 0.04f, 0.07f, Up, 0.006f); b.Beam(Leg(n, 0.2f), Leg(k, 1.85f), 0.04f, 0.07f, Up, 0.006f); }
				}
				b.Boards(-0.4f, -0.4f, 0.4f, 0.4f, tall - 0.02f, tall + 0.04f, 0.2f);
				// The head: a bearing block and a tail that keeps the wheel in the wind.
				b.Wood(-0.13f, tall + 0.04f, -0.3f, 0.13f, tall + 0.36f, 0.34f, 2, Surface.Timber, 0.02f);
				b.Use(Surface.Timber);
				b.Round(V(0f, tall + 0.2f, -0.2f), V(0f, tall + 0.2f, 0.55f), 0.07f, 0.07f, 8);
				b.Beam(V(0f, tall + 0.2f, -0.25f), V(0f, tall + 0.34f, -1.75f), 0.06f, 0.08f, Up, 0.01f);
				b.Push(V(0f, tall + 0.34f, -1.7f), V(0f, 90f, 0f));
				b.Use(Surface.Paint);
				b.Extrude(new[] { new Vector2(-0.15f, -0.12f), new Vector2(0.75f, -0.42f), new Vector2(0.62f, 0f), new Vector2(0.75f, 0.42f), new Vector2(-0.15f, 0.12f) }, -0.012f, 0.012f, 0.004f, 0);
				b.Pop();
				// The rod down to the pump, the pump's box and its spout.
				b.Use(Surface.Furniture);
				b.Round(V(0f, 1f, 0f), V(0f, tall, 0f), 0.028f, 0.028f, 6);
				b.Wood(-0.17f, -0.1f, -0.17f, 0.17f, 1.15f, 0.17f, 1, Surface.Timber, 0.02f);
				b.Use(Swatch.Iron);
				if (b.Middling) foreach (float y in new[] { 0.2f, 0.95f }) b.Box(-0.18f, y, -0.18f, 0.18f, y + 0.05f, 0.18f, 0.004f, -1, Faces.Ends);
				b.Use(Surface.Timber);
				b.Hexa(new[] { V(0.1f, 0.68f, -0.08f), V(1.15f, 0.6f, -0.08f), V(0.1f, 0.84f, -0.08f), V(1.15f, 0.76f, -0.08f), V(0.1f, 0.68f, 0.08f), V(1.15f, 0.6f, 0.08f), V(0.1f, 0.84f, 0.08f), V(1.15f, 0.76f, 0.08f) }, 0.01f, 0);
				b.Use(Swatch.Water);
				b.Tube(new[] { V(1.13f, 0.7f, 0f), V(1.24f, 0.62f, 0f), V(1.3f, 0.35f, 0f) }, 1f, 6, new[] { 0.045f, 0.04f, 0.03f });
				b.Solid(V(0f, 1.2f, 0f), V(2.1f, 2.4f, 2.1f));
			});
			list.Add(WorksPart.RopeStrands, Facing.Any, "Rope Strands", b =>
			{
				b.Use(Swatch.Rope);
				for (int k = -1; k <= 1; k++) b.Tube(Hang(V(-1f, 1f, k * 0.13f), V(1f, 1f, k * 0.13f), 0.035f, b.Middling ? 4 : 2), 0.017f, 5);
				b.Wood(-0.035f, 0f, -0.035f, 0.035f, 0.9f, 0.035f, 1);
				b.Wood(-0.04f, 0.88f, -0.26f, 0.04f, 0.95f, 0.26f, 2);
				if (b.Middling) for (int k = 0; k < 4; k++) b.Wood(-0.02f, 0.93f, -0.21f + k * 0.13f, 0.02f, 1.1f, -0.18f + k * 0.13f, 1);
				b.SolidBetween(-1f, 0f, -0.2f, 1f, 1.02f, 0.2f);
			}).Joins = true;
			list.Add(WorksPart.RopeCrank, Facing.Any, "Rope Crank", b =>
			{
				b.Wood(-0.5f, 0f, -0.45f, -0.36f, 1.55f, -0.31f, 1, Surface.Timber, 0.02f);
				b.Wood(-0.5f, 0f, 0.31f, -0.36f, 1.55f, 0.45f, 1, Surface.Timber, 0.02f);
				b.Wood(-0.47f, 0.78f, -0.5f, -0.4f, 1.3f, 0.5f, 2, Surface.Furniture, 0.015f);
				foreach (float z in new[] { -0.38f, 0.38f }) { b.Use(Surface.Timber); b.Beam(V(-0.43f, 1f, z), V(0.55f, 0.02f, z), 0.08f, 0.1f, Up, 0.015f); }
				b.Use(Surface.Furniture);
				b.Push(V(-0.56f, 1.02f, 0f), V(0f, 0f, 90f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0.36f, -0.03f), new Vector2(0.44f, -0.03f), new Vector2(0.44f, 0.03f), new Vector2(0.36f, 0.03f), new Vector2(0.36f, -0.03f) }, 16);
				b.Pop();
				for (int k = 0; k < 3; k++)
				{
					double a = Math.PI * k / 3.0;
					Vector3 o = V(0f, (float)Math.Cos(a) * 0.38f, (float)Math.Sin(a) * 0.38f);
					b.Beam(V(-0.56f, 1.02f, 0f) - o, V(-0.56f, 1.02f, 0f) + o, 0.03f, 0.05f, V(1f, 0f, 0f), 0.005f);
				}
				b.Use(Swatch.Iron);
				b.Round(V(-0.62f, 1.02f, 0f), V(-0.38f, 1.02f, 0f), 0.03f, 0.03f, 7);
				if (b.Middling) for (int k = -1; k <= 1; k++) b.Tube(new[] { V(-0.4f, 1.02f + (k == 0 ? 0.08f : 0f), k * 0.13f), V(-0.2f, 1.02f + (k == 0 ? 0.04f : 0f), k * 0.13f), V(-0.12f, 1f, k * 0.13f), V(0.0f, 1f, k * 0.13f) }, 0.012f, 4);
				b.Tube(new[] { V(-0.62f, 1.02f, 0f), V(-0.68f, 1.02f, 0f), V(-0.68f, 0.72f, 0f), V(-0.82f, 0.72f, 0f) }, 0.016f, 5);
				b.SolidBetween(-0.7f, 0f, -0.48f, -0.3f, 1.55f, 0.48f);
				b.SolidBetween(-0.3f, 0f, -0.43f, 0.5f, 0.6f, 0.43f);
			});
			list.Add(WorksPart.BellMould, Facing.Any, "Bell Mould", b =>
			{
				// A bell stands mouth down on its core; the clay cope still covers its back half.
				b.Use(Surface.Brick);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.95f, 0f), new Vector2(0.95f, 0.22f), new Vector2(0.6f, 0.24f) }, 16);
				var bell = new[] { new Vector2(0.72f, 0.24f), new Vector2(0.7f, 0.34f), new Vector2(0.55f, 0.55f), new Vector2(0.46f, 0.85f), new Vector2(0.42f, 1.12f), new Vector2(0.36f, 1.25f), new Vector2(0.14f, 1.33f), new Vector2(0f, 1.34f) };
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, bell, 20, 0f, 360f, 60f);
				b.Hoop(Vector3.zero, 0.42f, 0.45f, 0.66f, 20);
				b.Hoop(Vector3.zero, 1.05f, 1.09f, 0.44f, 20);
				b.Tube(new[] { V(-0.12f, 1.31f, 0f), V(-0.1f, 1.5f, 0f), V(0.1f, 1.5f, 0f), V(0.12f, 1.31f, 0f) }, 0.035f, 6);
				b.Use(Surface.Adobe);
				var cope = new List<Vector2>();
				foreach (Vector2 p in bell) if (p.y < 1.3f) cope.Add(p + new Vector2(0.2f, 0f));
				for (int k = cope.Count - 1; k >= 0; k--) cope.Add(cope[k] - new Vector2(0.17f, 0f));
				cope.Add(cope[0]);
				b.Turned(Vector3.zero, cope.ToArray(), 12, 0.02f, 105f, 255f, 60f);
				foreach (float a in new[] { 105f, 255f }) for (int k = 0; k + 1 < cope.Count / 2; k++)
				{
					int m = cope.Count - 2 - k;
					Vector3 p0 = On(a, cope[k].x, cope[k].y), p1 = On(a, cope[k + 1].x, cope[k + 1].y), p2 = On(a, cope[m - 1].x, cope[m - 1].y), p3 = On(a, cope[m].x, cope[m].y);
					if (a > 180f) b.Quad(p0, p1, p2, p3); else b.Quad(p3, p2, p1, p0);
				}
				for (int k = 0; k < (b.Middling ? 9 : 3); k++) b.Stone(On(k * 37f - 60f, b.Random.Between(1.1f, 1.35f)), b.Random.Between(0.1f, 0.2f), Surface.Adobe, 2);
				b.Solid(V(0f, 0.7f, 0f), V(1.7f, 1.4f, 1.2f));
				b.Solid(V(0f, 0.7f, 0f), V(1.2f, 1.4f, 1.7f));
			});
			list.Add(WorksPart.BrickRow, Facing.Any, "Brick Row", b =>
			{
				b.Wood(-1.25f, 0f, -0.18f, 1.25f, 0.06f, 0.18f, 0, Surface.Board);
				int rows = b.Fine ? 6 : b.Middling ? 3 : 1, across = b.Fine ? 15 : b.Middling ? 6 : 1;
				float tall = 0.72f / rows;
				b.Use(Swatch.Clay);
				for (int r = 0; r < rows; r++) for (int k = 0; k < across; k++)
				{
					// Every course is turned against the one under it so the wind gets through.
					float x = -1.2f + 2.4f * (k + 0.5f) / across + (b.Fine ? b.Random.Between(-0.008f, 0.008f) : 0f), w = b.Fine ? 0.04f : 1.2f / across;
					b.Push(V(x, 0.06f + r * tall, 0f), V(0f, b.Fine ? (r % 2 == 0 ? 24f : -24f) : 0f, 0f));
					b.Box(-w, 0f, -0.13f, w, tall - 0.004f, 0.13f);
					b.Pop();
				}
				b.Use(Surface.Thatch);
				b.Gabled(-1.32f, 1.32f, 0.24f, 0.79f, 0.17f, Surface.Thatch, 0f, true);
				b.SolidBetween(-1.25f, 0f, -0.2f, 1.25f, 0.95f, 0.2f);
			});
			list.Add(WorksPart.GreatBellows, Facing.Any, "Great Bellows", b =>
			{
				foreach (float x in new[] { -1.05f, 0f, 1.05f }) foreach (float z in new[] { -1.9f, 0.1f })
				{
					b.Wood(x - 0.07f, -0.2f, z - 0.07f, x + 0.07f, z < 0f ? 2.1f : 1.15f, z + 0.07f, 1, Surface.Timber, 0.015f);
				}
				b.Wood(-1.15f, 2.02f, -2f, 1.15f, 2.16f, -1.8f, 0, Surface.Timber, 0.015f);
				b.Wood(-1.15f, 0.55f, 0f, 1.15f, 0.68f, 0.2f, 0, Surface.Timber, 0.015f);
				b.Wood(-1.15f, 0.55f, -2f, 1.15f, 0.68f, -1.8f, 0, Surface.Timber, 0.015f);
				for (int side = -1; side <= 1; side += 2)
				{
					// One is up while the other goes down, so the blast never stops.
					float lift = side > 0 ? 24f : 9f, cx = side * 0.52f;
					b.Push(V(cx, 0.72f, 0.75f));
					var board = new[] { new Vector2(-0.42f, -2.55f), new Vector2(0.42f, -2.55f), new Vector2(0.36f, -0.7f), new Vector2(0.1f, 0f), new Vector2(-0.1f, 0f), new Vector2(-0.36f, -0.7f) };
					Vector3 At(Vector2 p, float tilt) { double a = tilt * Math.PI / 180.0; return V(p.x, 0.06f + (float)Math.Sin(a) * -p.y, (float)Math.Cos(a) * p.y); }
					b.Use(Surface.Hide);
					int folds = b.Fine ? 8 : b.Middling ? 4 : 1;
					for (int k = 0; k < board.Length; k++)
					{
						Vector2 p = board[k], q = board[(k + 1) % board.Length];
						for (int f = 0; f < folds; f++)
						{
							// Leather in folds between the two boards.
							float t0 = lift * f / folds, t1 = lift * (f + 1f) / folds, tm = (t0 + t1) * 0.5f;
							Vector2 pin = p * 0.9f, qin = q * 0.9f;
							if (folds == 1) { b.Quad(At(p, t0), At(p, t1), At(q, t1), At(q, t0)); continue; }
							b.Quad(At(p, t0), At(pin, tm), At(qin, tm), At(q, t0));
							b.Quad(At(pin, tm), At(p, t1), At(q, t1), At(qin, tm));
						}
					}
					b.Use(Surface.Furniture);
					foreach (float tilt in new[] { 0f, lift })
					{
						b.Push(V(0f, 0.06f, 0f), V(tilt, 0f, 0f));
						b.Push(Vector3.zero, V(90f, 0f, 0f));
						b.Extrude(board, tilt > 0f ? -0.05f : 0f, tilt > 0f ? 0f : 0.05f, 0.01f, 1);
						b.Pop();
						b.Pop();
					}
					b.Use(Swatch.Iron);
					b.Round(V(0f, 0.06f, -0.05f), V(-cx * 0.7f, 0.06f, 0.75f), 0.09f, 0.045f, 8);
					b.Use(Swatch.Rope);
					Vector3 top = At(new Vector2(0f, -2.45f), lift);
					b.Round(top, V(0f, 1.34f, -2.65f), 0.014f, 0.014f, 4, false, false);
					b.Pop();
				}
				b.SolidBetween(-1.1f, 0f, -2f, 1.1f, 2f, 0.9f);
			});
		}
	}
}
