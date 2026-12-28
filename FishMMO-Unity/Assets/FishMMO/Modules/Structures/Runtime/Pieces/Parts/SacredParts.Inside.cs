using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands inside a house of the gods, and the walks of a cloister.</summary>
	internal static partial class SacredParts
	{
		private static void Inside(List<BuiltinPiece> list)
		{
			list.Add(SacredPart.Lectern, Facing.Any, "Lectern", b =>
			{
				// An eagle's wings carry the book; the reader stands at -z.
				b.Use(Surface.Timber);
				b.Box(-0.30f, 0f, -0.30f, 0.30f, 0.10f, 0.30f, 0.02f, 0, Faces.Bottom);
				b.Lathe(V(0f, 0.10f, 0f), new[] { new Vector2(0.20f, 0f), new Vector2(0.18f, 0.06f), new Vector2(0.08f, 0.12f), new Vector2(0.065f, 0.40f), new Vector2(0.10f, 0.46f), new Vector2(0.065f, 0.52f), new Vector2(0.06f, 0.86f), new Vector2(0.13f, 0.95f), new Vector2(0f, 0.97f) }, 12, 0f, 360f, 35f);
				b.Push(V(0f, 1.16f, 0f), V(-32f, 0f, 0f));
				b.Box(-0.33f, -0.03f, -0.24f, 0.33f, 0f, 0.24f, 0.01f, 0);
				b.Box(-0.33f, 0f, -0.26f, 0.33f, 0.035f, -0.225f, 0.008f, 0);
				b.Pop();
				if (b.Fine) for (int k = -1; k <= 1; k += 2) Gear.Wing(b, V(k * 0.05f, 1.02f, 0.12f), k, 0.42f, 0.30f, 0.05f);
				b.Push(V(0f, 1.165f, 0f), V(-32f, 0f, 0f));
				Gear.Book(b, V(0f, 0.005f, 0f), 0.9f, true, 180f, 0f);
				b.Pop();
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0.30f, 1.05f, 0.05f), V(0.44f, 1.08f, 0.05f), V(0.44f, 1.20f, 0.05f) }, 0.012f, 5);
				TombsParts.Candle(b, V(0.44f, 1.20f, 0.05f), 0.16f);
				b.SolidBetween(-0.32f, 0f, -0.28f, 0.32f, 1.3f, 0.28f);
			});
			list.Add(SacredPart.Confessional, Facing.Any, "Confessional", b =>
			{
				// A cupboard with two curtained seats and a closed one between; its back to a wall at z = -0.55. 2.4 m wide.
				b.Use(Surface.Furniture);
				b.Box(-1.2f, 0f, -0.55f, 1.2f, 0.14f, 0.45f, 0.015f, 0, Faces.Bottom);
				b.Box(-1.2f, 0.14f, -0.55f, 1.2f, 2.20f, -0.50f, 0f, 1);
				foreach (float x in new[] { -1.17f, -0.40f, 0.40f, 1.17f }) b.Box(x - 0.035f, 0.14f, -0.50f, x + 0.035f, 2.20f, 0.40f, 0.01f, 1, Faces.Bottom, true);
				b.Box(-1.26f, 2.18f, -0.56f, 1.26f, 2.34f, 0.48f, 0.03f, 0, Faces.None, true);
				b.Extrude(new[] { new Vector2(-0.42f, 2.34f), new Vector2(0.42f, 2.34f), new Vector2(0.20f, 2.56f), new Vector2(0f, 2.80f), new Vector2(-0.20f, 2.56f) }, 0.30f, 0.42f, 0.02f, 0);
				b.Box(-0.365f, 0.14f, 0.30f, 0.365f, 1.05f, 0.35f, 0.012f, 1, Faces.Bottom);
				if (b.Middling)
				{
					for (int i = -3; i <= 3; i++) b.Round(V(i * 0.1f, 1.05f, 0.325f), V(i * 0.1f, 2.18f, 0.325f), 0.014f, 0.014f, 5, false, false);
					b.Box(-0.365f, 1.56f, 0.31f, 0.365f, 1.60f, 0.34f, 0f, 0, Faces.Right | Faces.Left);
				}
				b.Box(-0.95f, 0.50f, -0.50f, -0.62f, 0.55f, -0.10f, 0.01f, 0);
				b.Use(Swatch.Gold);
				Sign(b, V(0f, 2.54f, 0.42f), 1, 0.11f, 0.02f);
				b.Use(Swatch.BookRed);
				for (int k = -1; k <= 1; k += 2) b.Cloth((u, v) => V(k * (0.45f + 0.68f * u), 2.14f - 1.88f * v, 0.33f + 0.035f * (float)Math.Sin(u * 31f + v)), b.Fine ? 16 : 6, 3);
				b.SolidBetween(-1.2f, 0f, -0.55f, 1.2f, 2.3f, 0.45f);
			});
			list.Add(SacredPart.HolyFont, Facing.Any, "Font", b =>
			{
				b.Use(Surface.Carved);
				Vector3[] Eight(float r, float y)
				{
					var ring = new Vector3[8];
					for (int i = 0; i < 8; i++)
					{
						StructureMath.SinCos(i * 45f + 22.5f, out float s, out float c);
						ring[i] = V(s * r, y, c * r);
					}
					return ring;
				}
				b.Loft(new List<Vector3[]> { Eight(0.62f, 0f), Eight(0.62f, 0.14f), Eight(0.40f, 0.22f), Eight(0.22f, 0.36f), Eight(0.22f, 0.52f), Eight(0.50f, 0.72f), Eight(0.52f, 1.02f), Eight(0.44f, 1.02f), Eight(0.36f, 0.86f) }, false, false, 15f);
				for (int i = 0; i < 8 && b.Fine; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 45f, 0f));
					Sign(b, V(0f, 0.87f, 0.47f), i, 0.10f, 0.02f);
					b.Pop();
				}
				b.Use(Swatch.Water);
				b.Lathe(V(0f, 0.93f, 0f), new[] { new Vector2(0.41f, 0f), new Vector2(0f, 0f) }, 16);
				b.SolidBetween(-0.5f, 0f, -0.5f, 0.5f, 1.02f, 0.5f);
			});
			list.Add(SacredPart.Rail, Facing.Any, "Altar Rail", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-1f, 0f, -0.12f, 1f, 0.10f, 0.12f, 0.012f, 0, Faces.Bottom);
				b.Box(-1f, 0.72f, -0.11f, 1f, 0.82f, 0.11f, 0.015f, 0);
				for (int i = 0; i < 6; i++) b.Lathe(V(-0.833f + 0.333f * i, 0.10f, 0f), new[] { new Vector2(0.075f, 0f), new Vector2(0.045f, 0.05f), new Vector2(0.075f, 0.20f), new Vector2(0.035f, 0.42f), new Vector2(0.065f, 0.54f), new Vector2(0.075f, 0.62f) }, 9);
				b.SolidBetween(-1f, 0f, -0.12f, 1f, 0.82f, 0.12f);
			}).Joining();
			list.Add(SacredPart.Kneeler, Facing.Any, "Prayer Desk", b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.32f, 0f, -0.42f, 0.32f, 0.12f, 0.30f, 0.012f, 0, Faces.Bottom);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.29f - 0.03f, 0.12f, 0.02f, k * 0.29f + 0.03f, 0.86f, 0.28f, 0.01f, 1, Faces.Bottom);
				b.Box(-0.26f, 0.12f, 0.22f, 0.26f, 0.86f, 0.26f, 0f, 1);
				b.Push(V(0f, 0.90f, 0.13f), V(-20f, 0f, 0f));
				b.Box(-0.35f, -0.02f, -0.20f, 0.35f, 0.02f, 0.20f, 0.012f, 0);
				b.Pop();
				b.Use(Swatch.BookRed);
				b.Box(-0.28f, 0.12f, -0.38f, 0.28f, 0.22f, -0.08f, 0.04f, 0, Faces.Bottom);
				b.SolidBetween(-0.33f, 0f, -0.05f, 0.33f, 0.95f, 0.3f);
			});
			list.Add(SacredPart.PierSquare, Facing.Any, "Ledge", b =>
			{
				b.Use(Surface.Stone);
				b.Worn(-0.35f, 0f, -0.35f, 0.35f, 3.2f, 0.35f, 0.012f, 0.03f, 1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Worn(-0.43f, 0f, -0.43f, 0.43f, 0.22f, 0.43f, 0.01f, 0.03f, 0, Faces.Bottom);
				b.Worn(-0.43f, 3.0f, -0.43f, 0.43f, 3.2f, 0.43f, 0.01f, 0.03f, 0, Faces.None);
				b.SolidBetween(-0.38f, 0f, -0.38f, 0.38f, 3.2f, 0.38f);
			});
			list.Add(SacredPart.CloisterArch, Facing.Any, "Cloister Arch", b =>
			{
				// 2 m of arcade on a low wall: twin shafts at the ends, a cusped arch between, 3.2 m high; the garth is at +z.
				b.Use(Surface.Stone);
				b.Worn(-1f, 0f, -0.20f, 1f, 0.52f, 0.20f, 0.01f, 0.02f, 0, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Box(-1f, 0.50f, -0.25f, 1f, 0.60f, 0.25f, 0.02f, 0);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int z = -1; z <= 1; z += 2) b.Lathe(V(k * 0.86f, 0.60f, z * 0.11f), new[] { new Vector2(0.10f, 0f), new Vector2(0.10f, 0.05f), new Vector2(0.065f, 0.10f), new Vector2(0.065f, 1.18f), new Vector2(0.09f, 1.24f), new Vector2(0.12f, 1.36f), new Vector2(0.12f, 1.42f) }, 10, 0f, 360f, 35f);
				}
				var arch = Lancet(0.76f, 2.02f, 2.78f, b.Fine ? 9 : 4);
				b.Use(Surface.Stone);
				WallHalves(b, 1f, 2.0f, 3.2f, arch, 2.0f, -0.20f, 0.20f);
				b.Use(Surface.StoneTrim);
				if (b.Middling) ArchTrim(b, arch, 0f, 0.20f, 0.05f, true);
				// Two small arches on a middle shaft, a pierced circle over them.
				b.Lathe(V(0f, 0.60f, 0f), new[] { new Vector2(0.09f, 0f), new Vector2(0.09f, 0.05f), new Vector2(0.055f, 0.10f), new Vector2(0.055f, 1.20f), new Vector2(0.09f, 1.32f), new Vector2(0.09f, 1.40f) }, 9, 0f, 360f, 35f);
				if (b.Middling)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						var small = new List<Vector3>();
						foreach (Vector2 p in Lancet(0.36f, 2.0f, 2.36f, 5)) small.Add(V(k * 0.38f + p.x, p.y, 0f));
						for (int i = small.Count - 2; i >= 0; i--) small.Add(V(k * 0.76f - small[i].x, small[i].y, 0f));
						b.Sweep(small, new[] { new Vector2(-0.07f, -0.035f), new Vector2(0.07f, -0.035f), new Vector2(0.07f, 0.035f), new Vector2(-0.07f, 0.035f) }, V(0f, 0f, 1f));
					}
					Hoop(b, V(0f, 2.46f, 0f), 0.17f, 0.035f, 0.06f, b.Fine ? 14 : 8);
				}
				b.SolidBetween(-1f, 0f, -0.22f, 1f, 0.6f, 0.22f);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 0.88f - 0.12f, 0.6f, -0.2f, k * 0.88f + 0.12f, 2.1f, 0.2f);
				b.SolidBetween(-0.08f, 0.6f, -0.08f, 0.08f, 2.1f, 0.08f);
				b.SolidBetween(-1f, 2.6f, -0.2f, 1f, 3.2f, 0.2f);
			}).Joining();
			list.Add(SacredPart.CloisterPost, Facing.Any, "Cloister Pier", b =>
			{
				b.Use(Surface.Stone);
				b.Worn(-0.27f, 0f, -0.27f, 0.27f, 3.2f, 0.27f, 0.01f, 0.03f, 1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Worn(-0.33f, 0f, -0.33f, 0.33f, 0.16f, 0.33f, 0.01f, 0.03f, 0, Faces.Bottom);
				b.Worn(-0.33f, 1.98f, -0.33f, 0.33f, 2.08f, 0.33f, 0.01f, 0.02f, 0);
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, 3.2f, 0.28f);
			});
		}

		// ── Pointed arches ──

		/// <summary>The right half of a pointed arch, from its spring up to the point.</summary>
		internal static List<Vector2> Lancet(float half, float spring, float apex, int steps)
		{
			float h = apex - spring, radius = (half * half + h * h) / (2f * half), centre = half - radius;
			double end = Math.Atan2(h, -centre);
			var points = new List<Vector2>();
			for (int i = 0; i <= steps; i++)
			{
				double a = end * i / steps;
				points.Add(new Vector2(centre + radius * (float)Math.Cos(a), spring + radius * (float)Math.Sin(a)));
			}
			points[steps] = new Vector2(0f, apex);
			return points;
		}

		/// <summary>A wall with a pointed hole, in two halves that meet over the point: x to ±half, from y0 to y1, the sill at the arch's foot or lower.</summary>
		internal static void WallHalves(PieceBuilder b, float half, float y0, float y1, List<Vector2> arch, float sill, float z0, float z1, bool openBelow = false)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				var line = new List<Vector2>();
				bool gap = openBelow || sill <= y0 + 0.001f;
				if (!gap) line.Add(new Vector2(0f, y0));
				else line.Add(new Vector2(arch[0].x, y0));
				line.Add(new Vector2(half, y0));
				line.Add(new Vector2(half, y1));
				line.Add(new Vector2(0f, y1));
				for (int i = arch.Count - 1; i >= 0; i--) line.Add(arch[i]);
				if (!gap)
				{
					line.Add(new Vector2(arch[0].x, sill));
					line.Add(new Vector2(0f, sill));
				}
				else if (Math.Abs(arch[0].y - y0) < 0.001f) line.RemoveAt(line.Count - 1);
				if (k < 0)
				{
					for (int i = 0; i < line.Count; i++) line[i] = new Vector2(-line[i].x, line[i].y);
					line.Reverse();
				}
				b.Extrude(line, z0, z1, 0f, 0);
			}
		}

		/// <summary>A moulding round a pointed arch, on the face at z.</summary>
		internal static void ArchTrim(PieceBuilder b, List<Vector2> arch, float foot, float z, float thick, bool both = false)
		{
			var path = new List<Vector3>();
			if (foot > 0f) path.Add(V(arch[0].x + thick * 0.4f, foot, 0f));
			foreach (Vector2 p in arch) path.Add(V(p.x + thick * 0.4f, p.y + thick * 0.4f, 0f));
			path[path.Count - 1] = V(0f, arch[arch.Count - 1].y + thick * 0.7f, 0f);
			for (int i = path.Count - 2; i >= 0; i--) path.Add(V(-path[i].x, path[i].y, 0f));
			for (int side = 0; side < (both ? 2 : 1); side++)
			{
				var line = new List<Vector3>();
				foreach (Vector3 p in path) line.Add(p + V(0f, 0f, side == 0 ? z : -z));
				b.Tube(line, thick, b.Fine ? 6 : 4);
			}
		}

		/// <summary>A ring of stone that stands upright.</summary>
		internal static void Hoop(PieceBuilder b, Vector3 at, float radius, float thick, float deep, int sides)
		{
			b.Push(at, V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(radius - thick, -deep), new Vector2(radius + thick, -deep), new Vector2(radius + thick, deep), new Vector2(radius - thick, deep), new Vector2(radius - thick, -deep) }, sides, 0f, 360f, 30f);
			b.Pop();
		}
	}
}
