using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Hanging bridges: rope, liana, living root and chain. Both ends hang at y = 0.</summary>
	internal static partial class BridgesParts
	{
		private static void AddRope(List<BuiltinPiece> list)
		{
			list.Add(BridgesPart.RopeSpan12, Facing.Any, "Rope Span 12", b => RopeSpan(b, 12f, RopeSag12)).Ruin = b => RopeFallen(b, 12f);
			list.Add(BridgesPart.RopeSpan22, Facing.Any, "Rope Span 22", b => RopeSpan(b, 22f, RopeSag22)).Ruin = b => RopeFallen(b, 22f);
			list.Add(BridgesPart.RopeSpan36, Facing.Any, "Rope Span 36", b => RopeSpan(b, 36f, RopeSag36)).Ruin = b => RopeFallen(b, 36f);
			list.Add(BridgesPart.RopePosts, Facing.Any, "Rope Posts", RopePosts);
			list.Add(BridgesPart.LianaSpan, Facing.Any, "Liana Span", LianaSpan);
			list.Add(BridgesPart.LianaRoot, Facing.Any, "Liana Root", LianaRoot);
			list.Add(BridgesPart.RootBridge, Facing.Any, "Living Root Bridge", RootBridge);
			list.Add(BridgesPart.ChainSpan16, Facing.Any, "Chain Span 16", b => ChainSpan(b, 16f));
			list.Add(BridgesPart.ChainSpan28, Facing.Any, "Chain Span 28", b => ChainSpan(b, 28f));
			list.Add(BridgesPart.ChainTower, Facing.Any, "Chain Tower", ChainTower);
		}

		/// <summary>How far the middle of each rope span hangs below its ends.</summary>
		internal const float RopeSag12 = 0.6f, RopeSag22 = 1.25f, RopeSag36 = 2.2f;

		private static Func<float, float> Sagging(float length, float sag) => x =>
		{
			float t = 2f * x / length;
			return -sag * (1f - t * t);
		};

		/// <summary>A rope along a curve; its points are few where nobody looks closely.</summary>
		private static void Line3(PieceBuilder b, Func<float, Vector3> at, float x0, float x1, float radius, int steps, int sides = 6, bool bark = false)
		{
			steps = b.Fine ? steps : b.Middling ? Math.Max(3, steps / 2) : Math.Max(3, steps / 4);
			var path = new List<Vector3>();
			for (int i = 0; i <= steps; i++) path.Add(at(Mix(x0, x1, i / (float)steps)));
			if (bark) Bough(b, path, radius, b.Fine ? sides : 4);
			else b.Tube(path, radius, b.Fine ? sides : 4);
		}

		/// <summary>Treads on two ropes, two hand ropes, hangers between them laced crosswise.</summary>
		private static void RopeSpan(PieceBuilder b, float length, float sag)
		{
			float half = length * 0.5f;
			Func<float, float> way = Sagging(length, sag);
			int steps = (int)length;
			const float wide = 0.62f, out1 = 0.80f, high = 1.05f;
			// The hand ropes hang a little less than the way.
			float Hand(float x) => way(x) * 0.94f + high + 0.12f * (x / half) * (x / half);
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1; side += 2)
			{
				float s = side;
				Line3(b, x => V(x, way(x) - 0.075f, s * 0.5f), -half, half, 0.042f, steps);
				Line3(b, x => V(x, Hand(x), s * out1), -half, half, 0.036f, steps);
				if (!b.Middling) continue;
				Line3(b, x => V(x, (way(x) + Hand(x)) * 0.5f, s * (out1 - 0.05f)), -half, half, 0.018f, steps, 5);
				float each = b.Fine ? 0.8f : 1.6f;
				int hangers = (int)Math.Round(length / each);
				for (int i = 0; i < hangers; i++)
				{
					float x = -half + length * (i + 0.5f) / hangers;
					Vector3 low = V(x, way(x) - 0.06f, s * (wide + 0.02f)), top = V(x, Hand(x), s * out1);
					b.Round(low, top, 0.014f, 0.014f, 4, false, false);
					if (!b.Fine) continue;
					b.Round(top + V(-0.05f, 0f), top + V(0.05f, 0f), 0.05f, 0.05f, 6);
					float n = x + length / hangers;
					if (n < half) b.Round(low, V(n, Hand(n), s * out1), 0.009f, 0.009f, 3, false, false);
				}
			}
			if (!b.Middling) Strip(b, Line(way, -half, half, Math.Max(4, steps / 3)), -wide, wide, -0.06f, 0f);
			else
			{
				b.Use(Surface.Planks);
				int treads = (int)Math.Round(length / (b.Fine ? 0.31f : 0.62f));
				for (int i = 0; i < treads; i++)
				{
					// Worn, askew, some of them narrower than they were.
					float a = -half + length * i / treads, c = -half + length * (i + 1) / treads, gap = b.Random.Between(0.02f, 0.05f), skew = b.Random.Between(-0.03f, 0.03f), l = wide + b.Random.Between(-0.05f, 0.09f), r = wide + b.Random.Between(-0.05f, 0.09f);
					float ya = way(a + gap), yc = way(c - gap), tip = b.Random.Between(-0.015f, 0.015f);
					b.Hexa(new[]
					{
						V(a + gap + skew, ya - 0.045f + tip, -l), V(c - gap + skew, yc - 0.045f + tip, -l), V(a + gap + skew, ya + tip, -l), V(c - gap + skew, yc + tip, -l),
						V(a + gap - skew, ya - 0.045f - tip, r), V(c - gap - skew, yc - 0.045f - tip, r), V(a + gap - skew, ya - tip, r), V(c - gap - skew, yc - tip, r),
					}, 0f, 2, PieceBuilder.Faces.None, true);
				}
			}
			Way(b, way, -half, half, wide + 0.1f, 0.12f, 1.5f);
			for (int side = -1; side <= 1; side += 2) Way(b, way, -half, half, 0.05f, high + 0.1f, 2f, side * out1, high);
		}

		/// <summary>The ropes parted: what is left of the way hangs down from both ends.</summary>
		private static void RopeFallen(PieceBuilder b, float length)
		{
			float drop = Math.Min(length * 0.42f, 7f);
			for (int k = -1; k <= 1; k += 2)
			{
				float edge = k * length * 0.5f;
				Func<float, Vector3> fall = t => V(edge - k * (0.55f * (float)Math.Sin(Math.Min(1f, t * 2.2f) * Math.PI * 0.5) + 0.25f * t), -drop * t * t * (0.75f + 0.25f * t) - 0.02f, 0f);
				b.Use(Surface.Rope);
				for (int side = -1; side <= 1; side += 2)
				{
					float s = side;
					Line3(b, t => fall(t) + V(0f, 0f, s * 0.5f), 0f, 1f, 0.042f, 9);
					Line3(b, t => fall(t * 0.92f) + V(-k * 0.25f, 0.9f * (1f - t), s * (0.8f - 0.3f * t)), 0f, 1f, 0.034f, 9);
				}
				b.Use(Surface.Planks);
				int treads = (int)(drop / (b.Fine ? 0.36f : 0.72f));
				for (int i = 0; i < treads && b.Middling; i++)
				{
					if (b.Random.Chance(0.3f)) continue;
					Vector3 p = fall((i + 0.7f) / (treads + 1f));
					b.Push(p, V(b.Random.Between(-9f, 9f), 0f, b.Random.Between(55f, 95f)));
					b.Box(-0.13f, -0.02f, -0.62f, 0.13f, 0.025f, 0.62f, 0f, 2);
					b.Pop();
				}
			}
		}

		/// <summary>The end of a rope bridge: two stout posts at the pivot with a tie over the way, ropes back to stakes 2.2 m behind (−x), a sill to step on.</summary>
		private static void RopePosts(PieceBuilder b)
		{
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Log);
				b.Round(V(-0.05f, -0.7f, side * 0.92f), V(0f, 2.05f + 0.1f * side, side * 0.9f), 0.15f, 0.12f, b.Sides(10));
				b.Round(V(-2.0f, 0.55f, side * 1.42f), V(-2.35f, -0.4f, side * 1.5f), 0.07f, 0.055f, b.Sides(7));
				b.Use(Surface.Rope);
				b.Round(V(0f, 0.93f, side * 0.91f), V(0f, 1.19f, side * 0.905f), 0.165f, 0.16f, b.Sides(9));
				b.Round(V(-0.04f, -0.16f, side * 0.92f), V(-0.04f, 0.05f, side * 0.92f), 0.175f, 0.17f, b.Sides(9));
				b.RopeLine(V(0f, 1.1f, side * 0.9f), V(-2.06f, 0.38f, side * 1.43f), 0.05f, 0.034f, b.Fine ? 6 : 2);
				b.RopeLine(V(0f, -0.06f, side * 0.9f), V(-2.12f, 0.2f, side * 1.44f), 0.03f, 0.034f, 3);
				if (b.Middling) b.Round(V(-2.04f, 0.42f, side * 1.43f), V(-2.12f, 0.2f, side * 1.45f), 0.095f, 0.095f, 7);
				b.SolidBetween(-0.17f, -0.7f, side * 0.92f - 0.14f, 0.12f, 2f, side * 0.92f + 0.14f);
				b.SolidBetween(-2.3f, 0f, side * 1.46f - 0.09f, -1.95f, 0.6f, side * 1.46f + 0.09f);
			}
			b.Use(Surface.Planks);
			for (int i = 0; i < 3; i++) b.Box(-0.95f + i * 0.33f, -0.07f, -0.74f, -0.63f + i * 0.33f, -0.002f * i, 0.74f, 0.012f, 2);
			b.Use(Surface.Log);
			b.Round(V(-0.5f, -0.16f, -1.15f), V(-0.5f, -0.16f, 1.15f), 0.1f, 0.095f, b.Sides(8));
			b.SolidBetween(-0.95f, -0.3f, -0.76f, 0.05f, 0f, 0.76f);
		}

		/// <summary>Leaves that hang from a point, three or four small ones.</summary>
		private static void Sprig(PieceBuilder b, Vector3 at, float size)
		{
			b.Use(Surface.Leaves);
			int leaves = b.Fine ? 4 : 2;
			for (int i = 0; i < leaves; i++)
			{
				Vector3 d = StructureMath.Turn(V(0f, -0.55f, 0.8f), b.Random.Between(0f, 360f)) * size, w = StructureMath.Turn(V(0.32f * size, 0f), b.Random.Between(0f, 360f)), tip = at + d;
				b.Quad(at, at + d * 0.5f + w, tip, at + d * 0.5f - w, 1);
				b.Quad(at, at + d * 0.5f - w, tip, at + d * 0.5f + w, 1);
			}
		}

		/// <summary>Three or four strands that wind round one another along a curve.</summary>
		private static void Twisted(PieceBuilder b, Func<float, Vector3> at, float x0, float x1, int strands, float apart, float radius, float turns, int steps, float phase = 0f)
		{
			for (int k = 0; k < strands; k++)
			{
				float own = phase + k / (float)strands, r = radius * (1f - 0.22f * k / strands);
				Line3(b, x =>
				{
					double a = Tau * (own + turns * (x - x0) / (x1 - x0));
					float loose = apart * (0.8f + 0.5f * PieceBuilder.Noise(V(x * 0.7f, own * 9f), 5));
					return at(x) + V(0f, (float)Math.Sin(a) * loose, (float)Math.Cos(a) * loose);
				}, x0, x1, r, steps, 6, true);
			}
		}

		/// <summary>10 m slung from twisted lianas: branches for treads, leaves and loose ends that hang down.</summary>
		private static void LianaSpan(PieceBuilder b)
		{
			const float half = 5f, sag = 0.75f;
			Func<float, float> way = Sagging(10f, sag);
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2)
			{
				float s = side;
				Twisted(b, x => V(x, way(x) - 0.1f, s * 0.5f), -half, half, b.Middling ? 3 : 1, 0.055f, 0.055f, 4f, 22, 0.2f);
				Twisted(b, x => V(x, way(x) * 0.9f + 1.0f + 0.15f * x * x / 25f, s * 0.86f), -half, half, b.Middling ? 3 : 1, 0.045f, 0.045f, 5f, 22, 0.6f);
				if (!b.Middling) continue;
				for (int i = 0; i < 12; i++)
				{
					// Side vines wander from hand to foot.
					float x = -4.6f + i * 0.82f + b.Random.Between(-0.15f, 0.15f), n = x + b.Random.Between(-0.45f, 0.45f);
					Vector3 top = V(x, way(x) * 0.9f + 1.02f, s * 0.86f), low = V(Math.Max(-4.9f, Math.Min(4.9f, n)), way(n) - 0.1f, s * 0.58f);
					b.Tube(new List<Vector3> { top, (top + low) * 0.5f + V(0f, -0.05f, s * 0.07f), low }, b.Random.Between(0.014f, 0.026f), 4);
				}
			}
			int treads = b.Fine ? 40 : b.Middling ? 20 : 10;
			for (int i = 0; i < treads; i++)
			{
				float x = -half + 10f * (i + 0.5f) / treads, y = way(x), r = b.Random.Between(0.045f, 0.075f), skew = b.Random.Between(-0.12f, 0.12f);
				b.Use(Surface.Log);
				b.Round(V(x - skew, y - 0.055f, -0.68f - b.Random.Between(0f, 0.15f)), V(x + skew, y - 0.055f, 0.68f + b.Random.Between(0f, 0.15f)), r, r * 0.85f, b.Fine ? 6 : 4);
			}
			b.Use(Surface.Wattle);
			Strip(b, Line(way, -half, half, b.Fine ? 16 : 6), -0.46f, 0.46f, -0.045f, -0.012f);
			for (int i = 0; i < 26 && b.Middling; i++)
			{
				float x = b.Random.Between(-4.8f, 4.8f), s = b.Random.Chance(0.5f) ? 1f : -1f;
				bool high = b.Random.Chance(0.6f);
				Vector3 at = high ? V(x, way(x) * 0.9f + 0.98f, s * 0.9f) : V(x, way(x) - 0.15f, s * 0.56f);
				if (i % 4 == 0)
				{
					// A loose end.
					float drop = b.Random.Between(0.5f, 1.5f);
					b.Use(Surface.Log);
					Vector3 end = V(x + 0.1f, way(x) - 0.15f - drop, s * 0.62f);
					b.Tube(new List<Vector3> { V(x, way(x) - 0.12f, s * 0.56f), (V(x, way(x) - 0.12f, s * 0.56f) + end) * 0.5f + V(0.06f, 0f), end }, 0.016f, 4);
					at = end;
				}
				Sprig(b, at, b.Random.Between(0.2f, 0.34f));
			}
			Way(b, way, -half, half, 0.68f, 0.14f, 1.25f);
			for (int side = -1; side <= 1; side += 2) Way(b, way, -half, half, 0.06f, 1.1f, 2f, side * 0.86f, 1f);
		}

		/// <summary>Two old roots that rise beside the way at the pivot and close over it; the lianas grow out of them. They reach back 2 m (−x).</summary>
		private static void LianaRoot(PieceBuilder b)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Log);
				float s = side;
				int steps = b.Fine ? 4 : 2;
				List<Vector3> main = PieceBuilder.Smooth(new[] { V(-1.9f, -0.5f, s * 1.75f), V(-0.8f, 0.25f, s * 1.45f), V(-0.1f, 1.1f, s * 1.12f), V(-0.05f, 2.1f, s * 0.98f), V(-0.15f, 2.75f, s * 0.35f), V(-0.2f, 2.85f, s * -0.35f) }, steps);
				Bough(b, main, 1f, b.Sides(9), Taper(main.Count, 0.26f, 0.08f));
				List<Vector3> second = PieceBuilder.Smooth(new[] { V(0.05f, -0.8f, s * 1.5f), V(-0.02f, 0.1f, s * 1.22f), V(0.0f, 1.0f, s * 1.0f), V(0.12f, 1.9f, s * 1.18f), V(0.1f, 2.6f, s * 0.75f) }, steps);
				Bough(b, second, 1f, b.Sides(8), Taper(second.Count, 0.17f, 0.07f));
				List<Vector3> third = PieceBuilder.Smooth(new[] { V(-1.2f, -0.3f, s * 1.05f), V(-0.5f, -0.05f, s * 0.95f), V(0.1f, -0.1f, s * 0.6f), V(0.3f, -0.25f, s * 0.45f) }, steps);
				Bough(b, third, 1f, b.Sides(7), Taper(third.Count, 0.14f, 0.07f));
				for (int i = 0; i < 6 && b.Middling; i++)
				{
					float z = s * (0.15f + 0.16f * i), drop = b.Random.Between(0.25f, 0.55f);
					Vector3 top = V(-0.15f, 2.72f - 0.03f * i * i * 0.5f, z);
					b.Use(Surface.Log);
					Bough(b, new List<Vector3> { top, top + V(0.03f, -drop * 0.5f), top + V(0f, -drop) }, 0.013f, 4);
					Sprig(b, top + V(0f, -drop * 0.6f), 0.24f);
					Sprig(b, top + V(0f, 0.05f), 0.32f);
				}
				b.SolidBetween(-0.3f, -0.6f, s > 0 ? 0.92f : -1.32f, 0.16f, 2.2f, s > 0 ? 1.32f : -0.92f);
				b.SolidBetween(-1.9f, -0.5f, s > 0 ? 1.2f : -1.9f, -0.3f, 0.7f, s > 0 ? 1.9f : -1.2f);
			}
			b.Use(Surface.Wattle);
			b.Box(-1.1f, -0.06f, -0.62f, 0.1f, 0f, 0.62f, 0.02f, 2);
			b.SolidBetween(-1.1f, -0.3f, -0.9f, 0.1f, 0f, 0.9f);
		}

		private static float[] Taper(int count, float from, float to)
		{
			var sizes = new float[count];
			for (int i = 0; i < count; i++) sizes[i] = Mix(from, to, i / (count - 1f));
			return sizes;
		}

		/// <summary>12 m grown, not built: roots led across from both banks, a floor of roots and earth, woven sides.</summary>
		private static void RootBridge(PieceBuilder b)
		{
			const float half = 6f;
			Func<float, float> way = x => 0.42f * (1f - x * x / 36f);
			int steps = b.Fine ? 20 : 8;
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2)
			{
				float s = side;
				Twisted(b, x => V(x, way(x) - 0.22f - 0.25f * x * x / 36f, s * (0.78f + 0.35f * (float)Math.Pow(Math.Abs(x) / half, 3))), -half, half, b.Middling ? 4 : 2, 0.10f, 0.11f, 2.5f, 20, 0.1f);
				Twisted(b, x => V(x, way(x) + 0.95f - 0.12f * (float)Math.Cos(x * 0.9f), s * (0.98f + 0.5f * (float)Math.Pow(Math.Abs(x) / half, 4))), -half, half, b.Middling ? 3 : 1, 0.06f, 0.065f, 3f, 20, 0.5f);
				if (!b.Middling) continue;
				Twisted(b, x => V(x, way(x) + 0.45f + 0.07f * (float)Math.Sin(x * 1.3f), s * 0.94f), -half, half, 2, 0.04f, 0.035f, 3f, 16, 0.8f);
				int ties = b.Fine ? 19 : 9;
				for (int i = 0; i < ties; i++)
				{
					float x = -5.6f + 11.2f * i / (ties - 1f), n = x + b.Random.Between(-0.5f, 0.5f);
					Bough(b, new List<Vector3> { V(x, way(x) - 0.2f, s * 0.86f), V((x + n) * 0.5f, way(x) + 0.4f, s * 1.0f), V(n, way(n) + 0.96f, s * 0.98f) }, b.Random.Between(0.025f, 0.05f), 5);
				}
			}
			// The floor: roots side by side, trodden earth and moss between them.
			int roots = b.Fine ? 9 : b.Middling ? 5 : 0;
			for (int i = 0; i < roots; i++)
			{
				float z = Mix(-0.72f, 0.72f, i / (roots - 1f)), own = i * 1.7f;
				Line3(b, x => V(x, way(x) - 0.075f, z + 0.06f * (float)Math.Sin(x * 0.8f + own)), -half, half, 0.085f, 14, 6, true);
			}
			b.Use(Surface.Earth);
			Strip(b, Line(way, -half, half, steps), -0.8f, 0.8f, -0.12f, -0.012f, 50f);
			b.Use(Surface.Log);
			// Feet that hold on to the bank.
			for (int e = -1; e <= 1; e += 2)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					List<Vector3> foot = PieceBuilder.Smooth(new[] { V(e * 3.4f, -0.05f, side * 0.72f), V(e * 4.7f, -0.7f, side * 0.95f), V(e * 5.8f, -1.6f, side * 1.3f), V(e * 6.3f, -2.6f, side * 1.4f) }, b.Fine ? 3 : 1);
					Bough(b, foot, 1f, b.Sides(8), Taper(foot.Count, 0.10f, 0.22f));
					List<Vector3> post = PieceBuilder.Smooth(new[] { V(e * 5.6f, -0.6f, side * 1.75f), V(e * 5.9f, 0.4f, side * 1.5f), V(e * 5.75f, 1.2f, side * 1.42f), V(e * 5.2f, 1.45f, side * 1.05f) }, b.Fine ? 3 : 1);
					Bough(b, post, 1f, b.Sides(8), Taper(post.Count, 0.24f, 0.07f));
					b.SolidBetween(e * 5.85f - 0.2f, -0.6f, side * 1.5f - 0.2f, e * 5.85f + 0.2f, 1.3f, side * 1.5f + 0.2f);
				}
			}
			for (int i = 0; i < 30 && b.Middling; i++)
			{
				float x = b.Random.Between(-5.7f, 5.7f), s = b.Random.Chance(0.5f) ? 1f : -1f;
				bool low = b.Random.Chance(0.4f);
				Sprig(b, V(x, way(x) + (low ? -0.3f : 0.95f), s * (low ? 0.95f : 1.05f)), b.Random.Between(0.2f, 0.36f));
			}
			b.Use(Surface.Moss);
			for (int i = 0; i < 6 && b.Fine; i++)
			{
				float x = -4.6f + i * 1.8f, s = i % 2 == 0 ? 1f : -1f;
				b.Ball(V(x, way(x) - 0.05f, s * 0.74f), V(0.32f, 0.07f, 0.16f), 8);
			}
			Way(b, way, -half, half, 0.86f, 0.3f, 1.5f);
			for (int side = -1; side <= 1; side += 2) Way(b, way, -half, half, 0.08f, 1.2f, 2f, side * 0.98f, 1f);
		}

		/// <summary>A flat road under two great chains that hang from towers 4.4 m over its ends; hangers every 2 m, chains for a rail.</summary>
		private static void ChainSpan(PieceBuilder b, float length)
		{
			float half = length * 0.5f, camber = length * 0.012f;
			Func<float, float> way = x => camber * (1f - x * x / (half * half));
			float Main(float x) => 1.3f + camber + (4.4f - 1.3f - camber) * x * x / (half * half);
			Boards(b, way, -half, half, 1.12f, 0.3f, 0.07f, 0.04f);
			b.Use(Surface.Timber);
			int steps = (int)(length / 2f);
			for (int side = -1; side <= 1; side += 2) Strip(b, Line(way, -half, half, steps), side * 0.95f - 0.09f, side * 0.95f + 0.09f, -0.3f, -0.07f);
			for (int i = 1; i < steps; i++)
			{
				float x = -half + 2f * i, y = way(x);
				b.Use(Surface.Timber);
				b.Box(x - 0.1f, y - 0.42f, -1.42f, x + 0.1f, y - 0.26f, 1.42f, 0.02f, 2);
				b.Use(Swatch.Iron);
				for (int side = -1; side <= 1; side += 2)
				{
					Vector3 low = V(x, y - 0.42f, side * 1.3f), top = V(x, Main(x), side * 1.3f);
					b.Round(low, top, 0.018f, 0.018f, b.Fine ? 6 : 4, false, false);
					if (b.Fine) b.Round(top + V(0f, -0.16f), top + V(0f, 0.09f), 0.055f, 0.045f, 7);
					b.Box(x - 0.05f, y - 0.47f, side * 1.3f - 0.05f, x + 0.05f, y - 0.24f, side * 1.3f + 0.05f, 0.01f, 1);
				}
			}
			b.Use(Swatch.Iron);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < steps; i++)
				{
					float a = -half + 2f * i, c = a + 2f;
					Vector3 p = V(a, Main(a), side * 1.3f), q = V(c, Main(c), side * 1.3f);
					EyeBars(b, p, q, i % 2 == 0);
					Vector3 ra = V(a, way(a) + 0.95f, side * 1.3f), rc = V(c, way(c) + 0.95f, side * 1.3f);
					if (b.Fine) b.Chain(ra, rc, 0.08f, 0.26f);
					else if (b.Middling) b.Round(ra, rc, 0.02f, 0.02f, 4, false, false);
					if (b.Middling) b.Round(ra + V(0f, -0.42f), rc + V(0f, -0.42f), 0.016f, 0.016f, 5, false, false);
				}
				Way(b, way, -half, half, 0.06f, 1.2f, 4f, side * 1.3f, 1f);
			}
			Way(b, way, -half, half, 1.22f, 0.3f, 4f);
		}

		/// <summary>One link of a great chain as bridges wear it: flat bars with an eye at each end, a pin through where they meet.</summary>
		/// <param name="outer">Links lie outside and inside by turns.</param>
		private static void EyeBars(PieceBuilder b, Vector3 from, Vector3 to, bool outer)
		{
			b.Use(Swatch.Iron);
			if (!b.Middling)
			{
				b.Beam(from, to, 0.1f, 0.1f, Up, 0f);
				return;
			}
			float off = outer ? 0.075f : 0.035f;
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 o = V(0f, 0f, side * off);
				b.Beam(from + o, to + o, 0.028f, 0.11f, Up, 0f);
				if (!b.Fine) continue;
				foreach (Vector3 eye in new[] { from, to }) b.Round(eye + V(0f, 0f, side * off - 0.016f), eye + V(0f, 0f, side * off + 0.016f), 0.1f, 0.1f, 10);
			}
			if (b.Fine) b.Round(from + V(0f, 0f, -0.12f), from + V(0f, 0f, 0.12f), 0.035f, 0.035f, 7);
		}

		/// <summary>A gate of squared stone at the head of a chain bridge: a way 2.4 m wide under an arch, saddles for the chains on top, which run down behind it into the ground.</summary>
		private static void ChainTower(PieceBuilder b)
		{
			const float deep = 0.75f, wide = 2.15f, high = 4.25f;
			b.Push(V(-deep, 0f), V(0f, 90f, 0f));
			b.Use(Surface.Stone);
			b.ArchedWall(-wide, wide, high, 1.2f, 1.9f, 0.95f, -deep, deep, false, b.Fine ? 12 : 6, true);
			b.Use(Surface.StoneTrim);
			b.ArchStones(1.2f, 1.9f, 0.95f, 0.36f, -deep - 0.05f, deep + 0.05f, b.Fine ? 13 : 7);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side > 0 ? 1.12f : -wide - 0.12f, -0.6f, -deep - 0.12f, side > 0 ? wide + 0.12f : -1.12f, 0.45f, deep + 0.12f, 0.03f, 0);
				for (int i = 0; i < 5 && b.Middling; i++)
				{
					// Quoins up both edges.
					float y = 0.5f + i * 0.72f, reach = i % 2 == 0 ? 0.48f : 0.3f;
					b.Box(side > 0 ? wide - reach : -wide - 0.04f, y, -deep - 0.04f, side > 0 ? wide + 0.04f : -wide + reach, y + 0.66f, deep + 0.04f, 0.02f, 0);
				}
				b.SolidBetween(side > 0 ? 1.18f : -wide - 0.1f, -0.6f, -deep - 0.1f, side > 0 ? wide + 0.1f : -1.18f, high, deep + 0.1f);
			}
			b.Box(-wide - 0.16f, high - 0.02f, -deep - 0.16f, wide + 0.16f, high + 0.2f, deep + 0.16f, 0.04f, 0);
			for (int i = 0; i < 4; i++)
			{
				float x = Mix(-wide + 0.25f, wide - 0.25f, i / 3f);
				if (i == 0 || i == 3) continue;
				b.Box(x - 0.34f, high + 0.18f, -deep, x + 0.34f, high + 0.72f, deep, 0.04f, 1);
			}
			b.SolidBetween(-1.25f, 2.9f, -deep, 1.25f, high, deep);
			b.Pop();
			b.Use(Swatch.Iron);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(-1.35f, high + 0.12f, side * 1.3f - 0.13f, -0.15f, high + 0.34f, side * 1.3f + 0.13f, 0.03f, 0);
				Vector3 top = V(0f, 4.4f, side * 1.3f), back = V(-1.5f, 4.38f, side * 1.3f), ground = V(-5.2f, -0.05f, side * 1.75f);
				EyeBars(b, back, top, true);
				for (int i = 0; i < 3; i++) EyeBars(b, back + (ground - back) * (i / 3f), back + (ground - back) * ((i + 1f) / 3f), i % 2 == 1);
				b.Use(Surface.Stone);
				b.Box(-5.7f, -0.5f, side * 1.75f - 0.45f, -4.75f, 0.32f, side * 1.75f + 0.45f, 0.06f, 0);
				b.SolidBetween(-5.7f, -0.5f, side * 1.75f - 0.45f, -4.75f, 0.32f, side * 1.75f + 0.45f);
				b.SolidBetween(-5.2f, 0f, side * 1.65f - 0.2f, -3.3f, 2.1f, side * 1.65f + 0.2f);
				b.Use(Swatch.Iron);
			}
			b.Use(Surface.Flagstone);
			b.Box(-1.62f, -0.14f, -1.2f, 0.02f, 0f, 1.2f, 0.01f, 0);
			b.SolidBetween(-1.62f, -0.3f, -1.2f, 0.02f, 0f, 1.2f);
		}
	}
}
