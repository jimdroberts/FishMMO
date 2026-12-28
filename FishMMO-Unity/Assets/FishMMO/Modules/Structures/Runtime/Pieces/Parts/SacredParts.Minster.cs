using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The bays great churches are built of: 4 m wide, 8 m high, the wall's inner face at z = -0.3 and its outer face at
	/// z = 0.3, outside towards +z. Ruins use the same ones broken.
	/// </summary>
	internal static partial class SacredParts
	{
		internal const float BayWide = 4f, BayHigh = 8f;

		/// <summary>How high the wall over a portal goes: that of a bay at <see cref="AisleScale"/>.</summary>
		internal const float DoorHigh = 5.76f, AisleScale = 0.72f;

		private static void Minster(List<BuiltinPiece> list)
		{
			void Solid(PieceBuilder b) => b.SolidBetween(-2f, 0f, -0.3f, 2f, BayHigh, 0.3f);
			void Courses(PieceBuilder b, bool foot = true)
			{
				b.Use(Surface.StoneTrim);
				if (foot) b.Hexa(new[] { V(-2f, 0f, 0.28f), V(2f, 0f, 0.28f), V(-2f, 0.70f, 0.28f), V(2f, 0.70f, 0.28f), V(-2f, 0f, 0.48f), V(2f, 0f, 0.48f), V(-2f, 0.50f, 0.48f), V(2f, 0.50f, 0.48f) }, 0.015f, 0, Faces.Back | Faces.Bottom | Faces.Left | Faces.Right);
				b.Box(-2f, 7.62f, 0.28f, 2f, 8f, 0.46f, 0.05f, 0, Faces.Back | Faces.Left | Faces.Right);
				if (b.Fine) for (int i = 0; i < 8; i++) b.Box(-1.85f + 0.5f * i, 7.42f, 0.28f, -1.65f + 0.5f * i, 7.64f, 0.42f, 0.03f, 0, Faces.Back | Faces.Top);
			}
			list.Add(SacredPart.MinsterBay, Facing.Any, "Minster Window Bay", b =>
			{
				List<Vector2> arch = Lancet(1.05f, 4.9f, 6.75f, b.Fine ? 9 : b.Middling ? 5 : 3);
				b.Use(Surface.Stone);
				WallHalves(b, 2f, 0f, BayHigh, arch, 2.0f, -0.3f, 0.3f);
				Courses(b);
				b.Box(-1.2f, 1.86f, -0.36f, 1.2f, 2.02f, 0.40f, 0.02f, 0);
				if (b.Middling) ArchTrim(b, arch, 2.0f, 0.30f, 0.09f, true);
				TallLights(b, arch, 2.0f);
				b.Mark(MarkKind.Window, V(0f, 4f, -0.4f), 1.5f);
				Solid(b);
			}).Joining().Ruin = b => BrokenBay(b, true);
			list.Add(SacredPart.MinsterBlind, Facing.Any, "Minster Wall Bay", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-2f, 0f, -0.3f, 2f, BayHigh, 0.3f, 0f, 0, Faces.Bottom | Faces.Left | Faces.Right);
				Courses(b);
				if (b.Middling)
				{
					// A blind arcade along the foot, inside and out.
					for (int side = 0; side < 2; side++)
					{
						b.Push(Vector3.zero, V(0f, side * 180f, 0f));
						for (int i = 0; i < 4; i++)
						{
							b.Push(V(-1.5f + i, 0f, 0f));
							ArchTrim(b, Lancet(0.42f, 1.75f, 2.35f, b.Fine ? 5 : 3), 0.75f, 0.31f, 0.055f);
							b.Pop();
						}
						b.Box(-2f, 2.62f, 0.28f, 2f, 2.78f, 0.38f, 0.02f, 0, Faces.Back | Faces.Left | Faces.Right);
						b.Pop();
					}
				}
				Solid(b);
			}).Joining().Ruin = b => BrokenBay(b, false);
			list.Add(SacredPart.MinsterDoor, Facing.Any, "Minster Portal Bay", b =>
			{
				// The way through is 1.9 m wide and 3.4 m high to the point; steps of the wall lead the eye in.
				List<Vector2> way = Lancet(0.95f, 2.3f, 3.45f, b.Fine ? 9 : 4);
				b.Use(Surface.Stone);
				WallHalves(b, 2f, 0f, DoorHigh, way, 0f, -0.3f, 0.3f);
				int orders = b.Fine ? 4 : b.Middling ? 2 : 1;
				for (int i = 0; i < orders; i++)
				{
					float half = 1.06f + 0.17f * i;
					b.Use(i % 2 == 0 ? Surface.StoneTrim : Surface.Carved);
					ArchTrim(b, Lancet(half, 2.3f, 3.45f + 0.24f * i, b.Fine ? 8 : 4), 0f, 0.32f + 0.12f * i, 0.085f);
				}
				b.Use(Surface.Stone);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 1.62f : -2f, 0f, 0.3f, k > 0 ? 2f : -1.62f, 3.5f, 0.84f, 0.03f, 0, Faces.Bottom | Faces.Back);
				b.Use(Surface.StoneTrim);
				// A steep gable over it.
				b.Extrude(new[] { new Vector2(-2f, 3.5f), new Vector2(-1.55f, 3.5f), new Vector2(-1.2f, 3.9f), new Vector2(0f, 5.05f), new Vector2(1.2f, 3.9f), new Vector2(1.55f, 3.5f), new Vector2(2f, 3.5f), new Vector2(0f, 6.1f) }, 0.30f, 0.84f, 0.03f, 0, false);
				b.Use(Surface.Stone);
				b.Extrude(new[] { new Vector2(-1.5f, 3.6f), new Vector2(-0.6f, 4.0f), new Vector2(0f, 4.35f), new Vector2(0.6f, 4.0f), new Vector2(1.5f, 3.6f), new Vector2(0f, 5.2f) }, 0.30f, 0.50f, 0f, 0, false);
				b.Use(Surface.Gilded);
				Sign(b, V(0f, 4.72f, 0.50f), 0, 0.28f, 0.05f);
				b.Use(Surface.StoneTrim);
				b.Lathe(V(0f, 6.05f, 0.57f), new[] { new Vector2(0.10f, 0f), new Vector2(0.07f, 0.12f), new Vector2(0.18f, 0.24f), new Vector2(0.06f, 0.34f), new Vector2(0.12f, 0.44f), new Vector2(0f, 0.62f) }, 8);
				b.SolidBetween(-2f, 0f, -0.3f, -1.0f, DoorHigh, 0.84f);
				b.SolidBetween(1.0f, 0f, -0.3f, 2f, DoorHigh, 0.84f);
				b.SolidBetween(-1.0f, 3.3f, -0.3f, 1.0f, DoorHigh, 0.84f);
			}).Joining();
			list.Add(SacredPart.MinsterCorner, Facing.Any, "Minster Corner", b =>
			{
				// An eight-sided stair turret at a corner, 9.4 m, with a cap of stone.
				b.Use(Surface.Stone);
				b.Round(V(0f, 0f, 0f), V(0f, 8.4f, 0f), 0.86f, 0.80f, 8, false, false);
				b.Use(Surface.StoneTrim);
				foreach (float y in new[] { 0f, 4.1f, 8.2f }) b.Lathe(V(0f, y, 0f), new[] { new Vector2(0.98f, 0f), new Vector2(0.98f, 0.20f), new Vector2(0.84f, 0.34f) }, 8, 0f, 360f, 15f);
				b.Lathe(V(0f, 8.5f, 0f), new[] { new Vector2(0.90f, 0f), new Vector2(0.44f, 1.1f), new Vector2(0.10f, 2.1f), new Vector2(0f, 2.15f) }, 8, 0f, 360f, 15f);
				b.Lathe(V(0f, 10.55f, 0f), new[] { new Vector2(0.08f, 0f), new Vector2(0.20f, 0.14f), new Vector2(0.08f, 0.26f), new Vector2(0f, 0.55f) }, 8);
				b.SolidBetween(-0.72f, 0f, -0.72f, 0.72f, 9f, 0.72f);
			});
			list.Add(SacredPart.MinsterArcade, Facing.Any, "Minster Arcade", b =>
			{
				// The inner wall between nave and aisle: half a clustered pier at each end, a pointed arch, a row of small arches and a clear window above. 11 m high.
				List<Vector2> arch = Lancet(1.50f, 3.9f, 5.9f, b.Fine ? 9 : b.Middling ? 5 : 3);
				b.Use(Surface.Stone);
				List<Vector2> clear = Lancet(0.75f, 9.4f, 10.35f, b.Fine ? 6 : 3);
				WallHalves(b, 2f, 3.9f, 7.9f, arch, 3.9f, -0.3f, 0.3f);
				WallHalves(b, 2f, 7.9f, 11.4f, clear, 8.3f, -0.3f, 0.3f);
				TallLights(b, clear, 8.3f, false);
				b.Use(Surface.StoneTrim);
				if (b.Middling) ArchTrim(b, arch, 0f, 0.24f, 0.10f, true);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 2f, 0.5f, 0f), V(k * 2f, 3.6f, 0f), 0.38f, 0.38f, 10, false, false);
					for (int i = 0; i < 4 && b.Middling; i++)
					{
						StructureMath.SinCos(45f + i * 90f, out float s, out float c);
						b.Round(V(k * 2f + s * 0.38f, 0.5f, c * 0.38f), V(k * 2f + s * 0.38f, 3.6f, c * 0.38f), 0.095f, 0.095f, 7, false, false);
					}
					b.Lathe(V(k * 2f, 0f, 0f), new[] { new Vector2(0.62f, 0f), new Vector2(0.62f, 0.30f), new Vector2(0.54f, 0.36f), new Vector2(0.54f, 0.46f), new Vector2(0.44f, 0.54f) }, 12, 0f, 360f, 25f);
					b.Lathe(V(k * 2f, 3.5f, 0f), new[] { new Vector2(0.44f, 0f), new Vector2(0.48f, 0.06f), new Vector2(0.46f, 0.12f), new Vector2(0.60f, 0.30f), new Vector2(0.60f, 0.42f), new Vector2(0f, 0.42f) }, 12, 0f, 360f, 25f);
					// The shaft that runs up to the vault, on the nave side.
					b.Round(V(k * 2f, 3.9f, -0.30f), V(k * 2f, 8.4f, -0.30f), 0.13f, 0.13f, 8, false, false);
				}
				for (int side = 0; side < 2; side++)
				{
					float z = side == 0 ? -0.36f : 0.28f;
					b.Box(-2f, 6.30f, z, 2f, 6.42f, z + 0.08f, 0.02f, 0, Faces.Left | Faces.Right);
					b.Box(-2f, 7.80f, z, 2f, 7.92f, z + 0.08f, 0.02f, 0, Faces.Left | Faces.Right);
				}
				if (b.Middling)
				{
					b.Push(Vector3.zero, V(0f, 180f, 0f));
					for (int i = 0; i < 5; i++)
					{
						b.Push(V(-1.6f + 0.8f * i, 0f, 0f));
						ArchTrim(b, Lancet(0.30f, 7.15f, 7.60f, b.Fine ? 4 : 2), 6.42f, 0.33f, 0.05f);
						b.Pop();
					}
					b.Pop();
				}
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 1.56f : -2f, 0f, -0.42f, k > 0 ? 2f : -1.56f, 3.9f, 0.42f);
				b.SolidBetween(-2f, 5.6f, -0.3f, 2f, 11.4f, 0.3f);
			}).Joining();
			list.Add(SacredPart.MinsterButtress, Facing.Any, "Minster Buttress", b =>
			{
				// Against the joint between two bays, its back at z = 0.3; it steps in twice on its way up.
				b.Use(Surface.Stone);
				b.Box(-0.45f, 0f, 0.28f, 0.45f, 3.4f, 1.55f, 0.02f, 0, Faces.Bottom | Faces.Back);
				b.Box(-0.40f, 3.4f, 0.28f, 0.40f, 6.2f, 1.10f, 0.02f, 0, Faces.Bottom | Faces.Back);
				b.Use(Surface.StoneTrim);
				b.Box(-0.52f, 0f, 0.28f, 0.52f, 0.55f, 1.65f, 0.04f, 0, Faces.Bottom | Faces.Back);
				void Slope(float y, float z0, float z1, float half, float rise) => b.Hexa(new[] { V(-half, y, z0), V(half, y, z0), V(-half, y + rise, z0), V(half, y + rise, z0), V(-half, y, z1), V(half, y, z1), V(-half, y + 0.10f, z1), V(half, y + 0.10f, z1) }, 0.015f, 0, Faces.Back);
				Slope(3.38f, 1.05f, 1.62f, 0.50f, 0.62f);
				Slope(6.18f, 0.28f, 1.17f, 0.45f, 1.0f);
				b.SolidBetween(-0.45f, 0f, 0.28f, 0.45f, 3.4f, 1.55f);
				b.SolidBetween(-0.40f, 3.4f, 0.28f, 0.40f, 6.6f, 1.10f);
			}).Joining();
			list.Add(SacredPart.MinsterGable, Facing.Any, "Minster Rose Gable", b =>
			{
				// The end of a nave 8 m wide, standing on two bays: a rose window in a wall 6 m high, then the gable up to 12 m.
				b.Use(Surface.Stone);
				int around = b.Fine ? 14 : b.Middling ? 8 : 4;
				for (int k = -1; k <= 1; k += 2)
				{
					var line = new List<Vector2> { new Vector2(0f, 0f), new Vector2(4.3f, 0f), new Vector2(4.3f, 5.3f), new Vector2(4.0f, 5.64f), new Vector2(0f, 12.04f) };
					for (int i = 0; i <= around; i++)
					{
						StructureMath.SinCos(180f * i / around, out float s, out float c);
						line.Add(new Vector2(s * 2.1f, 3.1f + c * 2.1f));
					}
					if (k < 0)
					{
						for (int i = 0; i < line.Count; i++) line[i] = new Vector2(-line[i].x, line[i].y);
						line.Reverse();
					}
					b.Extrude(line, -0.3f, 0.3f, 0f, 0);
				}
				Rose(b, V(0f, 3.1f, 0f), 2.1f);
				b.Use(Surface.StoneTrim);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 4.42f, 5.10f, 0f), V(0f, 12.26f, 0f), 0.85f, 0.26f, V(-k * 0.85f, 0.53f, 0f), 0.03f);
					for (int i = 1; i < 8 && b.Middling; i++) b.Ball(V(k * 4.42f * (1f - i / 8f), 5.10f + 7.16f * i / 8f, 0f) + V(k * 0.16f, 0.22f, 0f), V(0.12f, 0.17f, 0.12f), 6);
				}
				b.Box(-4.3f, -0.10f, -0.36f, 4.3f, 0.14f, 0.42f, 0.03f, 0, Faces.Bottom);
				b.Lathe(V(0f, 12.25f, 0f), new[] { new Vector2(0.16f, 0f), new Vector2(0.10f, 0.25f), new Vector2(0.30f, 0.50f), new Vector2(0.10f, 0.72f), new Vector2(0.20f, 0.92f), new Vector2(0f, 1.3f) }, 8);
				// Three slim lights above the rose.
				if (b.Middling)
				{
					for (int i = -1; i <= 1; i++)
					{
						b.Push(V(i * 0.62f, 0f, 0f));
						ArchTrim(b, Lancet(0.20f, i == 0 ? 8.6f : 7.9f, i == 0 ? 9.05f : 8.35f, 3), 6.6f, 0.31f, 0.045f);
						b.Pop();
					}
				}
				b.SolidBetween(-4.3f, 0f, -0.3f, 4.3f, 5.7f, 0.3f);
				b.SolidBetween(-2.6f, 5.7f, -0.3f, 2.6f, 8.6f, 0.3f);
			});
			list.Add(SacredPart.MinsterBelfry, Facing.Any, "Belfry Bay", b =>
			{
				// 4 m wide and 6 m high for the top of a tower: a pair of tall louvred openings.
				b.Use(Surface.Stone);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 1f, 0f, 0f));
					List<Vector2> arch = Lancet(0.52f, 3.6f, 4.6f, b.Fine ? 7 : 3);
					b.Use(Surface.Stone);
					WallHalves(b, 1f, 0f, 6f, arch, 1.1f, -0.3f, 0.3f);
					b.Use(Surface.StoneTrim);
					if (b.Middling) ArchTrim(b, arch, 1.1f, 0.30f, 0.07f);
					b.Use(Surface.Planks);
					for (int i = 0; i < (b.Middling ? 8 : 3); i++)
					{
						float n = b.Middling ? 8f : 3f, y = 1.2f + 3.1f * i / n;
						b.Quad(V(-0.52f, y, 0.22f), V(0.52f, y, 0.22f), V(0.52f, y + 3.3f / n, -0.05f), V(-0.52f, y + 3.3f / n, -0.05f));
					}
					b.Pop();
				}
				b.Use(Surface.StoneTrim);
				b.Box(-2.1f, 5.62f, 0.28f, 2.1f, 6f, 0.50f, 0.05f, 0, Faces.Back);
				b.Box(-2.1f, 0f, 0.28f, 2.1f, 0.22f, 0.42f, 0.03f, 0, Faces.Back);
				if (b.Fine) for (int i = 0; i < 8; i++) b.Box(-1.85f + 0.5f * i, 5.42f, 0.28f, -1.65f + 0.5f * i, 5.64f, 0.44f, 0.03f, 0, Faces.Back | Faces.Top);
				b.SolidBetween(-2f, 0f, -0.3f, 2f, 6f, 0.3f);
			}).Joining();
			list.Add(SacredPart.MinsterVault, Facing.Any, "Ribbed Vault", b =>
			{
				// Four pointed cells over a bay 4 m wide (x) and 8 m across (z); springs at the pivot's height, 3.6 m to the crown.
				int n = b.Fine ? 9 : b.Middling ? 5 : 2;
				float High(float x, float z)
				{
					// The higher of two pointed tunnels that cross.
					float Tunnel(float t, float apex) => apex * (float)Math.Sqrt(Math.Max(0f, 1f - Math.Pow(Math.Abs(t), 1.7)));
					return Math.Max(Tunnel(z / 4f, 3.6f), Tunnel(x / 2f, 3.45f));
				}
				b.Use(Surface.Plaster);
				for (int side = 0; side < 4; side++)
				{
					// One quarter, between two diagonals, seen from below.
					var net = new Vector3[2 * n + 1, n + 1];
					for (int i = 0; i <= 2 * n; i++)
					{
						for (int k = 0; k <= n; k++)
						{
							float r = k / (float)n, t = -1f + i / (float)n;
							Vector3 p = StructureMath.Turn(V(t * r, 0f, r), side * 90f);
							float x = p.x * 2f, z = p.z * 4f;
							net[i, k] = V(x, High(x, z), z);
						}
					}
					b.Net(net, 60f, false, true);
				}
				b.Use(Surface.StoneTrim);
				for (int k = -1; k <= 1; k += 2)
				{
					var rib = new List<Vector3>();
					var across = new List<Vector3>();
					for (int i = 0; i <= 4 * n; i++)
					{
						float t = -1f + 2f * i / (4 * n);
						rib.Add(V(t * 2f, High(t * 2f, t * 4f) - 0.04f, k * t * 4f));
						across.Add(V(k * 2f, High(0f, t * 4f) - 0.04f, t * 4f));
					}
					b.Tube(rib, 0.11f, b.Fine ? 6 : 4);
					b.Tube(across, 0.13f, b.Fine ? 6 : 4);
				}
				b.Use(Surface.Gilded);
				b.Ball(V(0f, 3.50f, 0f), V(0.30f, 0.16f, 0.30f), 10);
				b.SolidBetween(-2f, 3.4f, -1.2f, 2f, 3.8f, 1.2f);
			}).Joining();
			list.Add(SacredPart.FlyingButtress, Facing.Any, "Flying Buttress", b =>
			{
				// From the pier at the pivot back to a wall 4.6 m behind it (−z), its foot at the height of the aisle's roof.
				b.Use(Surface.Stone);
				b.Box(-0.42f, 0f, -0.55f, 0.42f, 3.0f, 0.55f, 0.02f, 0, Faces.Bottom);
				int steps = b.Fine ? 8 : 4;
				for (int i = 0; i < steps; i++)
				{
					float t0 = i / (float)steps, t1 = (i + 1f) / steps;
					float Low(float t) => 0.9f + 2.5f * (float)Math.Sqrt(1f - (1f - t) * (1f - t));
					float Up(float t) => 2.35f + 1.75f * t;
					float z0 = -0.5f - 4.0f * t0, z1 = -0.5f - 4.0f * t1;
					b.Hexa(new[] { V(-0.20f, Low(t1), z1), V(0.20f, Low(t1), z1), V(-0.20f, Up(t1), z1), V(0.20f, Up(t1), z1), V(-0.20f, Low(t0), z0), V(0.20f, Low(t0), z0), V(-0.20f, Up(t0), z0), V(0.20f, Up(t0), z0) }, 0f, 0, Faces.Front | Faces.Back);
				}
				b.Use(Surface.StoneTrim);
				b.Beam(V(0f, 2.38f, -0.4f), V(0f, 4.16f, -4.5f), 0.54f, 0.16f, V(0f, 0.92f, 0.4f), 0.03f);
				b.SolidBetween(-0.42f, 0f, -0.55f, 0.42f, 3.0f, 0.55f);
			}).Joining();
			list.Add(SacredPart.Pinnacle, Facing.Any, "Pinnacle", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.30f, 0f, -0.30f, 0.30f, 1.0f, 0.30f, 0.02f, 1, Faces.Bottom);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Extrude(new[] { new Vector2(-0.36f, 0.85f), new Vector2(0.36f, 0.85f), new Vector2(0f, 1.45f) }, 0.10f, 0.35f, 0.015f, 0);
					b.Pop();
				}
				b.Push(Vector3.zero, V(0f, 45f, 0f));
				b.Lathe(V(0f, 1.0f, 0f), new[] { new Vector2(0.38f, 0f), new Vector2(0.06f, 1.75f), new Vector2(0f, 1.76f) }, 4, 0f, 360f, 15f);
				b.Pop();
				if (b.Fine) for (int side = 0; side < 4; side++) for (int i = 0; i < 4; i++) b.Ball(StructureMath.Turn(V(0f, 1.42f + 0.32f * i, 0.32f - 0.058f * i), 45f + side * 90f), V(0.055f, 0.065f, 0.055f), 5);
				b.Lathe(V(0f, 2.70f, 0f), new[] { new Vector2(0.05f, 0f), new Vector2(0.15f, 0.12f), new Vector2(0.05f, 0.22f), new Vector2(0f, 0.40f) }, 7);
				b.SolidBetween(-0.32f, 0f, -0.32f, 0.32f, 1.6f, 0.32f);
			});
			list.Add(SacredPart.Spire, Facing.Any, "Stone Spire", b =>
			{
				// Eight sides on a square 5 m wide, 12 m high, small gabled lights near its foot, a sun at its tip.
				b.Use(Surface.Shingle);
				Vector3[] Eight(float r, float y, float square)
				{
					var ring = new Vector3[8];
					for (int i = 0; i < 8; i++)
					{
						StructureMath.SinCos(i * 45f + 22.5f, out float s, out float c);
						float bend = Math.Max(Math.Abs(s), Math.Abs(c)), o = r / 0.9239f * (1f + square * (0.9239f / bend - 1f));
						ring[i] = V(s * o, y, c * o);
					}
					return ring;
				}
				b.Loft(new List<Vector3[]> { Eight(2.55f, 0f, 1f), Eight(2.05f, 0.9f, 0.3f), Eight(1.65f, 2.2f, 0f), Eight(1.10f, 5.4f, 0f), Eight(0.55f, 8.7f, 0f), Eight(0.06f, 12f, 0f) }, false, true, 15f);
				for (int side = 0; side < 4 && b.Middling; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Use(Surface.StoneTrim);
					b.Box(-0.42f, 1.7f, 0.9f, 0.42f, 2.8f, 1.95f, 0.02f, 0, Faces.Bottom);
					b.Use(Surface.Shingle);
					for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.55f, 2.70f, 1.35f), V(0f, 3.45f, 1.35f), 1.35f, 0.06f, V(-k * 0.8f, 0.6f, 0f), 0.01f);
					b.Use(Surface.StoneTrim);
					b.Extrude(new[] { new Vector2(-0.42f, 2.8f), new Vector2(0.42f, 2.8f), new Vector2(0f, 3.38f) }, 1.2f, 1.95f, 0f, 0);
					b.Use(Swatch.Soot);
					b.Box(-0.20f, 1.95f, 1.94f, 0.20f, 2.75f, 1.965f, 0f, 1);
					b.Pop();
				}
				b.Use(Surface.Gilded);
				b.Ball(V(0f, 12.05f, 0f), V(0.16f, 0.16f, 0.16f), 9);
				b.Round(V(0f, 12.0f, 0f), V(0f, 12.7f, 0f), 0.04f, 0.03f, 6);
				Sun(b, V(0f, 13.05f, 0f), 0.48f);
				b.SolidBetween(-2.2f, 0f, -2.2f, 2.2f, 1f, 2.2f);
				b.SolidBetween(-1.4f, 1f, -1.4f, 1.4f, 4f, 1.4f);
				b.SolidBetween(-0.8f, 4f, -0.8f, 0.8f, 8f, 0.8f);
			});
			list.Add(SacredPart.StaveBay, Facing.Any, "Stave Wall", b =>
			{
				// 2 m of upright planks between sills, 4 m high, a small round light near the top.
				b.Use(Surface.Tarred);
				b.Box(-1f, 0f, -0.14f, 1f, 0.26f, 0.14f, 0.02f, 0, Faces.Bottom | Faces.Left | Faces.Right);
				b.Box(-1f, 3.76f, -0.14f, 1f, 4f, 0.14f, 0.02f, 0, Faces.Left | Faces.Right);
				int planks = b.Middling ? 7 : 1;
				for (int i = 0; i < planks; i++)
				{
					float w = 2f / planks, x = -1f + w * i;
					b.Box(x, 0.24f, -0.06f - 0.015f * (i % 2), x + w - (b.Middling ? 0.006f : 0f), 3.78f, 0.06f + 0.015f * (i % 2), 0.012f, 1, Faces.Ends, true);
				}
				if (b.Middling)
				{
					Hoop(b, V(0f, 3.05f, 0f), 0.16f, 0.035f, 0.11f, 12);
					b.Use(Surface.StainedGlass);
					for (int side = 0; side < 2; side++)
					{
						b.Push(V(0f, 3.05f, 0f), V(90f - 180f * side, 0f, 0f));
						b.Lathe(V(0f, 0.09f, 0f), new[] { new Vector2(0.15f, 0f), new Vector2(0f, 0f) }, 10);
						b.Pop();
					}
				}
				b.SolidBetween(-1f, 0f, -0.14f, 1f, 4f, 0.14f);
			}).Joining();
			list.Add(SacredPart.StaveDoor, Facing.Any, "Stave Portal", b =>
			{
				// 2 m with a way 1.4 m wide and 2.4 m high; beasts wind up its posts.
				b.Use(Surface.Tarred);
				b.Box(-1f, 3.76f, -0.14f, 1f, 4f, 0.14f, 0.02f, 0, Faces.Left | Faces.Right);
				for (int i = 0; i < (b.Middling ? 5 : 1); i++)
				{
					float w = b.Middling ? 0.4f : 2f, x = -1f + w * i;
					b.Box(x, 2.44f, -0.06f - 0.015f * (i % 2), x + w - 0.006f, 3.78f, 0.06f + 0.015f * (i % 2), 0.01f, 1, Faces.None, true);
				}
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.70f : -1f, 0f, -0.17f, k > 0 ? 1f : -0.70f, 2.5f, 0.17f, 0.02f, 1, Faces.Bottom);
				b.Box(-1f, 2.42f, -0.17f, 1f, 2.74f, 0.17f, 0.02f, 0);
				if (b.Fine)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						for (int strand = 0; strand < 2; strand++)
						{
							var path = new List<Vector3>();
							for (int i = 0; i <= 30; i++) path.Add(V(k * 0.85f + 0.085f * (float)Math.Sin(i * 0.62f + strand * 3.14f), 0.12f + 2.45f * i / 30f, 0.18f + 0.02f * (float)Math.Cos(i * 0.62f + strand * 3.14f)));
							b.Tube(path, 0.026f, 5);
						}
						b.Tube(new[] { V(k * 0.85f, 2.55f, 0.18f), V(k * 0.5f, 2.66f, 0.20f), V(k * 0.18f, 2.56f, 0.20f), V(k * 0.10f, 2.66f, 0.20f) }, 0.04f, 6, new[] { 0.8f, 1.1f, 1f, 0.3f });
					}
				}
				b.SolidBetween(-1f, 0f, -0.17f, -0.70f, 4f, 0.17f);
				b.SolidBetween(0.70f, 0f, -0.17f, 1f, 4f, 0.17f);
				b.SolidBetween(-0.7f, 2.42f, -0.17f, 0.7f, 4f, 0.17f);
			}).Joining();
		}

		/// <summary>Coloured glass behind two slim shafts and a ring of stone, in a pointed window.</summary>
		private static void TallLights(PieceBuilder b, List<Vector2> arch, float sill, bool tracery = true)
		{
			float half = arch[0].x, spring = arch[0].y, apex = arch[arch.Count - 1].y;
			b.Use(Surface.StainedGlass);
			var pane = new List<Vector2> { new Vector2(half, sill) };
			pane.AddRange(arch);
			for (int i = arch.Count - 2; i >= 0; i--) pane.Add(new Vector2(-arch[i].x, arch[i].y));
			pane.Add(new Vector2(-half, sill));
			b.Extrude(pane, -0.012f, 0.012f, 0f, 1);
			if (!b.Middling) return;
			b.Use(Surface.StoneTrim);
			b.Box(-0.055f, sill, -0.10f, 0.055f, spring + (apex - spring) * 0.25f, 0.10f, 0.02f, 1, Faces.Ends);
			if (!tracery) return;
			for (int k = -1; k <= 1; k += 2)
			{
				var line = new List<Vector3>();
				List<Vector2> small = Lancet(half * 0.47f, spring - 0.1f, spring + (apex - spring) * 0.42f, b.Fine ? 5 : 3);
				foreach (Vector2 p in small) line.Add(V(k * half * 0.5f + p.x, p.y, 0f));
				for (int i = small.Count - 2; i >= 0; i--) line.Add(V(k * half * 0.5f - small[i].x, small[i].y, 0f));
				b.Tube(line, 0.055f, 5);
			}
			Hoop(b, V(0f, spring + (apex - spring) * 0.55f, 0f), half * 0.34f, 0.045f, 0.09f, b.Fine ? 14 : 8);
			if (!b.Fine) return;
			b.Use(Swatch.Iron);
			for (float y = sill + 0.55f; y < spring - 0.2f; y += 0.55f) b.Box(-half, y - 0.012f, -0.02f, half, y + 0.012f, 0.02f, 0f, 0, Faces.Left | Faces.Right);
		}

		/// <summary>A round window with twelve petals, both faces.</summary>
		internal static void Rose(PieceBuilder b, Vector3 at, float radius, bool glass = true)
		{
			b.Push(at);
			if (glass)
			{
				b.Use(Surface.StainedGlass);
				b.Push(Vector3.zero, V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(radius, 0.012f), new Vector2(0f, 0.012f) }, b.Fine ? 28 : 12);
				b.Pop();
				b.Push(Vector3.zero, V(-90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(radius, 0.012f), new Vector2(0f, 0.012f) }, b.Fine ? 28 : 12);
				b.Pop();
			}
			b.Use(Surface.StoneTrim);
			Hoop(b, Vector3.zero, radius, 0.11f, 0.36f, b.Fine ? 30 : 14);
			if (b.Middling)
			{
				Hoop(b, Vector3.zero, radius * 0.30f, 0.05f, 0.11f, 14);
				int petals = 12;
				for (int i = 0; i < petals; i++)
				{
					StructureMath.SinCos(i * 30f, out float s, out float c);
					b.Beam(V(s, c, 0f) * (radius * 0.30f), V(s, c, 0f) * (radius * 0.74f), 0.16f, 0.075f, V(-c, s, 0f), 0.012f);
					if (!b.Fine) continue;
					StructureMath.SinCos(i * 30f + 15f, out float ms, out float mc);
					Hoop(b, V(ms, mc, 0f) * (radius * 0.80f), radius * 0.165f, 0.032f, 0.075f, 10);
				}
				if (!b.Fine) Hoop(b, Vector3.zero, radius * 0.74f, 0.05f, 0.08f, 14);
				b.Ball(Vector3.zero, V(0.16f, 0.16f, 0.14f), 8);
			}
			b.Pop();
		}

		/// <summary>What the weather and thieves leave of a bay: a jagged stump, higher at one end, with half its window.</summary>
		private static void BrokenBay(PieceBuilder b, bool window)
		{
			b.Use(Surface.Stone);
			StructureRandom random = b.Random;
			var line = new List<Vector2>();
			if (window) line.AddRange(new[] { new Vector2(-2f, 0f), new Vector2(2f, 0f), new Vector2(2f, 1.35f), new Vector2(1.6f, 1.45f), new Vector2(1.4f, 1.9f), new Vector2(0.9f, 1.9f), new Vector2(0.8f, 2.0f), new Vector2(-1.05f, 2.0f), new Vector2(-1.05f, 4.9f), new Vector2(-0.95f, 5.5f), new Vector2(-0.70f, 6.0f), new Vector2(-0.45f, 6.2f), new Vector2(-0.70f, 6.6f), new Vector2(-1.2f, 6.7f), new Vector2(-1.4f, 7.2f), new Vector2(-2f, 7.3f) });
			else line.AddRange(new[] { new Vector2(-2f, 0f), new Vector2(2f, 0f), new Vector2(2f, 2.2f), new Vector2(1.5f, 2.3f), new Vector2(1.3f, 3.0f), new Vector2(0.7f, 3.1f), new Vector2(0.4f, 3.9f), new Vector2(-0.2f, 4.1f), new Vector2(-0.6f, 5.2f), new Vector2(-1.2f, 5.3f), new Vector2(-1.5f, 6.0f), new Vector2(-2f, 6.1f) });
			b.Extrude(line, -0.3f, 0.3f, 0.02f, 0);
			b.Use(Surface.StoneTrim);
			b.Box(-2f, 0f, 0.28f, 2f, 0.55f, 0.46f, 0.03f, 0, Faces.Back | Faces.Bottom | Faces.Left | Faces.Right);
			if (window)
			{
				b.Tube(new[] { V(-1.09f, 2f, 0.30f), V(-1.09f, 4.9f, 0.30f), V(-0.98f, 5.5f, 0.30f), V(-0.72f, 6.02f, 0.30f) }, 0.09f, 6);
				b.Box(-1.1f, 1.88f, -0.36f, 0.6f, 2.02f, 0.40f, 0.02f, 0);
				b.Box(-0.055f, 2f, -0.10f, 0.055f, 3.1f, 0.10f, 0.02f, 1, Faces.Bottom);
			}
			for (int i = 0; i < (b.Middling ? 9 : 3); i++)
			{
				b.Push(V(random.Between(-0.4f, 1.9f), 0.12f, (random.Chance(0.5f) ? 1f : -1f) * random.Between(0.5f, 1.1f)), V(random.Between(-20f, 20f), random.Between(0f, 90f), random.Between(-20f, 20f)));
				float s = random.Between(0.12f, 0.24f);
				b.Use(i % 3 == 0 ? Surface.StoneTrim : Surface.Stone);
				b.Worn(-s * 1.4f, -s, -s, s * 1.4f, s * 0.7f, s, 0.03f, 0.03f, 0);
				b.Pop();
			}
			b.SolidBetween(-2f, 0f, -0.3f, 0.8f, window ? 2f : 3.9f, 0.3f);
			b.SolidBetween(0.8f, 0f, -0.3f, 2f, window ? 1.5f : 2.3f, 0.3f);
			b.SolidBetween(-2f, 2f, -0.3f, window ? -1.05f : -0.6f, window ? 6.6f : 5.2f, 0.3f);
		}
	}
}
