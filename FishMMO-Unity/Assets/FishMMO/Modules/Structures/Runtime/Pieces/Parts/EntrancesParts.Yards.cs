using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The ground before an entrance, the pits some go down into, and what lies about.</summary>
	internal static partial class EntrancesParts
	{
		private const float PitTall = 5.6f;

		private static void Yards(List<BuiltinPiece> list)
		{
			list.Add(EntrancesPart.PitGate, Facing.Any, "Entrance Pit Gate", b => PitGate(b, false));
			list.Add(EntrancesPart.PitGateRock, Facing.Any, "Entrance Pit Mouth", b => PitGate(b, true));
			list.Add(EntrancesPart.PitSide, Facing.Any, "Entrance Pit Side", PitSide);
			list.Add(EntrancesPart.PitSideRock, Facing.Any, "Entrance Pit Side Rock", b => PitSideRock(b, 3));
			list.Add(EntrancesPart.PitSideRock, Facing.Any, "Entrance Pit Side Rock Two", b => PitSideRock(b, 8));
			list.Add(EntrancesPart.PitRim, Facing.Any, "Entrance Pit Rim", PitRim);
			list.Add(EntrancesPart.PitRimRock, Facing.Any, "Entrance Pit Rim Rock", b => PitRimRock(b, 4));
			list.Add(EntrancesPart.PitRimRock, Facing.Any, "Entrance Pit Rim Rock Two", b => PitRimRock(b, 9));
			list.Add(EntrancesPart.PitRail, Facing.Any, "Entrance Pit Rail", PitRail);
			list.Add(EntrancesPart.CanopyRoof, Facing.Any, "Entrance Canopy", CanopyRoof);
			list.Add(EntrancesPart.Pavilion, Facing.Any, "Entrance Pavilion", Pavilion);
			list.Add(EntrancesPart.PavedYard, Facing.Any, "Entrance Paving", b => PavedYard(b, 0));
			list.Add(EntrancesPart.PavedYard, Facing.Any, "Entrance Paving Worn", b => PavedYard(b, 1));
			list.Add(EntrancesPart.Platform, Facing.Any, "Entrance Platform", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.5f, -1f, -0.5f, 0.5f, 0f, 0.5f, 0.02f, 0);
				b.SolidBetween(-0.5f, -1f, -0.5f, 0.5f, 0f, 0.5f);
			});
			list.Add(EntrancesPart.BeatenYard, Facing.Any, "Entrance Beaten Ground", BeatenYard);
			list.Add(EntrancesPart.FallenBlocks, Facing.Any, "Entrance Fallen Blocks", b => FallenBlocks(b));
			list.Add(EntrancesPart.FallenBlocks, Facing.Any, "Entrance Fallen Blocks Two", b => FallenBlocks(b));
			list.Add(EntrancesPart.Boulders, Facing.Any, "Entrance Boulders", b => Boulders(b));
			list.Add(EntrancesPart.Boulders, Facing.Any, "Entrance Boulders Two", b => Boulders(b));
			list.Add(EntrancesPart.SnowDrift, Facing.Any, "Entrance Snow", b => Heap(b, Surface.Snow, 0.45f));
			list.Add(EntrancesPart.SandDrift, Facing.Any, "Entrance Sand", b => Heap(b, Surface.Earth, 0.38f));
			list.Add(EntrancesPart.MossDrift, Facing.Any, "Entrance Moss", b => Heap(b, Surface.Moss, 0.16f));
			list.Add(EntrancesPart.MineYard, Facing.Any, "Entrance Mine Yard", MineYard);
			list.Add(EntrancesPart.TideWrack, Facing.Any, "Entrance Tide Wrack", TideWrack);
		}

		private static void PitGate(PieceBuilder b, bool rock)
		{
			const float half = EntranceFaces.PitHalf + 0.5f, high = 5.7f, deep = EntranceFaces.PitWall;
			if (rock)
			{
				// Rock hangs over the mouth and closes against the pit's sides.
				b.Use(Surface.Rock);
				int fine = b.Level == 0 ? 4 : b.Level == 1 ? 2 : 1, rows = b.Level == 0 ? 8 : b.Level == 1 ? 5 : 3;
				List<Vector2> inner = Mouth(fine), lip = Mouth(fine, 0.3f);
				int count = inner.Count;
				float up = high + 0.5f, whole = up * 2f + half * 2f;
				var net = new Vector3[count, rows + 3];
				for (int i = 0; i < count; i++)
				{
					float along = whole * i / (count - 1);
					Vector2 to = along < up ? new Vector2(-half, along - 0.5f) : along < up + half * 2f ? new Vector2(along - up - half, high) : new Vector2(half, high - (along - up - half * 2f));
					net[i, 0] = V(inner[i].x, inner[i].y, 0f);
					net[i, 1] = V((inner[i].x + lip[i].x) * 0.5f, (inner[i].y + lip[i].y) * 0.5f, deep * 0.55f);
					for (int r = 0; r < rows; r++)
					{
						float w = r / (float)(rows - 1);
						Vector2 at = Vector2.Lerp(lip[i], to, w);
						var p = V(at.x, at.y, deep);
						p.z += Math.Min(1f, w * 2f) * (Layers(p, 65, 1.4f, 1.1f) + 0.25f);
						net[i, r + 2] = p;
					}
					// Back under the stones of the rim: from behind one looks down on this edge.
					net[i, rows + 2] = V(to.x, to.y, deep - 0.6f);
				}
				b.Net(net, 34f);
			}
			else
			{
				b.Use(Surface.Stone);
				b.ArchedWall(-half, half, high, Half, Spring, Rise, 0f, deep, false, ArchSteps(b));
				b.Use(Surface.StoneTrim);
				Voussoirs(b, deep - 0.25f, deep + 0.1f, 0.42f);
				b.Box(-half, 4.72f, deep - 0.05f, half, 4.94f, deep + 0.16f, 0.03f, 0);
			}
			MouthSolids(b, half, high, deep);
		}

		private static void PitSide(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			b.Quad(V(0f, -PitTall - 0.3f, -0.5f), V(0f, 0f, -0.5f), V(0f, 0f, 0.5f), V(0f, -PitTall - 0.3f, 0.5f), 2);
			b.SolidBetween(-0.5f, -PitTall - 0.3f, -0.5f, 0f, 0f, 0.5f);
		}

		private static void PitSideRock(PieceBuilder b, int seed)
		{
			b.Use(Surface.Rock);
			int up = b.Level == 0 ? 9 : b.Level == 1 ? 5 : 2, along = b.Level == 0 ? 4 : 2;
			var net = new Vector3[along + 1, up + 1];
			for (int i = 0; i <= along; i++)
			{
				for (int j = 0; j <= up; j++)
				{
					float z = 0.5f - i / (float)along, y = -PitTall - 0.3f + (PitTall + 0.3f) * j / up;
					// Even where two metres meet, whichever of the looks comes next.
					float inner = (float)Math.Sin(i / (double)along * Math.PI);
					net[i, j] = V(Beds(y, 0.93f, 0.5f) - 0.2f + inner * (Noise(V(0.3f, y * 1.3f, seed), seed) - 0.6f) * 0.55f - 0.25f * j / up, y, z);
				}
			}
			b.Net(net, 34f);
			b.SolidBetween(-0.6f, -PitTall - 0.3f, -0.5f, 0.02f, 0f, 0.5f);
		}

		private static void PitRim(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.62f, -0.36f, -0.5f, 0.1f, 0.12f, 0.5f, 0.02f, 2);
			b.Use(Surface.Flagstone);
			b.Hexa(new[] { V(-2.4f, -0.4f, -0.5f), V(-0.6f, -0.4f, -0.5f), V(-2.4f, 0.02f, -0.5f), V(-0.6f, 0.07f, -0.5f), V(-2.4f, -0.4f, 0.5f), V(-0.6f, -0.4f, 0.5f), V(-2.4f, 0.02f, 0.5f), V(-0.6f, 0.07f, 0.5f) }, 0f, 2, Faces.Front | Faces.Back | Faces.Bottom);
			b.SolidBetween(-2.4f, -0.4f, -0.5f, 0.1f, 0.05f, 0.5f);
		}

		private static void PitRimRock(PieceBuilder b, int seed)
		{
			b.Use(Surface.Rock);
			int along = b.Level == 0 ? 4 : 2, across = b.Level == 0 ? 9 : b.Level == 1 ? 5 : 3;
			var net = new Vector3[across + 1, along + 1];
			for (int i = 0; i <= across; i++)
			{
				for (int j = 0; j <= along; j++)
				{
					float u = i / (float)across, x = 0.12f - 2.5f * u, z = 0.5f - j / (float)along, middle = (float)Math.Sin(j / (double)along * Math.PI);
					float swell = (float)Math.Sin(Math.Min(1f, 0.12f + u * 0.95f) * Math.PI);
					float y = -0.25f + 0.52f * swell + middle * (Noise(V(x * 1.4f, z * 1.8f, seed), seed) - 0.4f) * 1.5f * (float)Math.Sin(u * Math.PI);
					// The lip has broken away here and hangs over there, but for where two metres meet.
					x += middle * (0.55f - u) * (Noise(V(z * 1.7f, 0.6f, seed * 3f), seed + 4) - 0.35f) * 1.1f;
					// Nobody walking down beside it hits their head on it.
					net[across - i, j] = V(Math.Min(x, 0.12f), y, z);
				}
			}
			b.Net(net, 34f);
			if (seed > 5)
			{
				if (b.Fine) b.Boulder(V(-0.85f, 0.35f, 0.05f), V(0.42f, 0.4f, 0.36f), 0.4f, 4);
				// Round as it is, it is wider at its foot than at its top.
				b.SolidBetween(-1.25f, 0f, -0.28f, -0.45f, 0.5f, 0.38f);
				b.SolidBetween(-1.1f, 0.5f, -0.18f, -0.6f, 0.72f, 0.28f);
			}
			b.SolidBetween(-2.2f, -0.4f, -0.5f, 0.1f, 0.15f, 0.5f);
			// Its hump, as high as it is in each third.
			for (int k = 0; k < 3; k++)
			{
				float top = 0f, near = net[across * k / 3, 0].x, far = near;
				for (int i = across * k / 3; i <= across * (k + 1) / 3; i++)
				{
					for (int j = 0; j <= along; j++)
					{
						top = Math.Max(top, net[i, j].y);
						near = Math.Min(near, net[i, j].x);
						far = Math.Max(far, net[i, j].x);
					}
				}
				if (top > 0.2f) b.SolidBetween(near, 0f, -0.5f, Math.Min(0.1f, far), top - 0.03f, 0.5f);
			}
		}

		private static void PitRail(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.16f, 0f, -0.5f, 0.16f, 0.16f, 0.5f, 0f, 2, Faces.Bottom);
			b.Box(-0.2f, 0.84f, -0.5f, 0.2f, 1.02f, 0.5f, 0.02f, 2);
			for (int i = 0; i < 2; i++)
			{
				var at = V(0f, 0.16f, -0.25f + i * 0.5f);
				if (b.Middling) b.Lathe(at, new[] { new Vector2(0.1f, 0f), new Vector2(0.06f, 0.1f), new Vector2(0.12f, 0.3f), new Vector2(0.055f, 0.52f), new Vector2(0.1f, 0.68f) }, b.Sides(8));
				else b.Box(-0.08f, 0.16f, at.z - 0.08f, 0.08f, 0.84f, at.z + 0.08f);
			}
			b.SolidBetween(-0.2f, 0f, -0.5f, 0.2f, 1.1f, 0.5f);
		}

		/// <summary>A roof on six posts over a stair: 6 m wide, 9 m long, its middle at the pivot, its posts on the pit's rim.</summary>
		private static void CanopyRoof(PieceBuilder b)
		{
			const float x = 2.95f, z = 3.9f, eaves = 3.3f, high = 1.9f;
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = -1; i <= 1; i++)
				{
					b.Use(Surface.StoneTrim);
					b.Box(side * x - 0.26f, 0f, i * z - 0.26f, side * x + 0.26f, 0.5f, i * z + 0.26f, 0.04f);
					b.Use(Surface.Timber);
					b.Box(side * x - 0.15f, 0.5f, i * z - 0.15f, side * x + 0.15f, eaves, i * z + 0.15f, 0.025f, 1);
					if (!b.Middling) continue;
					b.Beam(V(side * x, 2.45f, i * z), V(side * (x - 0.85f), eaves + 0.06f, i * z), 0.13f, 0.15f, V(side, 1f, 0f), 0.02f);
					foreach (int way in new[] { -1, 1 })
					{
						if (i * way < 1) b.Beam(V(side * x, 2.45f, i * z), V(side * x, eaves + 0.06f, i * z + way * 0.85f), 0.13f, 0.15f, V(0f, 1f, way), 0.02f);
					}
				}
				b.Box(side * x - 0.14f, eaves, -z - 0.6f, side * x + 0.14f, eaves + 0.28f, z + 0.6f, 0.02f, 2);
			}
			for (int i = -1; i <= 1; i++)
			{
				b.Box(-x - 0.35f, eaves + 0.06f, i * z - 0.12f, x + 0.35f, eaves + 0.32f, i * z + 0.12f, 0.02f, 0);
				b.Box(-0.11f, eaves + 0.32f, i * z - 0.1f, 0.11f, eaves + high - 0.1f, i * z + 0.1f, 0.02f, 1);
			}
			b.Box(-0.1f, eaves + high - 0.22f, -z - 0.6f, 0.1f, eaves + high + 0.02f, z + 0.6f, 0.02f, 2);
			int rafters = b.Level == 0 ? 11 : b.Level == 1 ? 6 : 0;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < rafters; i++)
				{
					float at = -z - 0.45f + i * (2f * z + 0.9f) / (rafters - 1);
					b.Beam(V(side * (x + 0.55f), eaves - 0.12f, at), V(0f, eaves + high, at), 0.1f, 0.13f, V(side * high, x, 0f), 0f);
				}
			}
			b.Use(Surface.Shingle);
			int rows = b.Level == 0 ? 11 : b.Level == 1 ? 6 : 1;
			float half = x + 0.65f, low = eaves - 0.08f, rise = high + 0.2f;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float a = i / (float)rows, c = Math.Min(1f, (i + 1.12f) / rows);
					Slab(b, side, new Vector2(half * (1f - a), low + rise * a), new Vector2(half * (1f - c), low + rise * c), 0.01f, rows > 1 ? 0.09f : 0.05f, 0.03f, -z - 0.7f, z + 0.7f, 0f);
				}
			}
			b.Use(Surface.Timber);
			b.Box(-0.12f, low + rise - 0.02f, -z - 0.75f, 0.12f, low + rise + 0.12f, z + 0.75f, 0.03f, 2);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = -1; i <= 1; i++) b.SolidBetween(side * x - 0.24f, 0f, i * z - 0.24f, side * x + 0.24f, eaves, i * z + 0.24f);
			}
			b.SolidBetween(-half, eaves, -z - 0.6f, half, eaves + high, z + 0.6f);
		}

		/// <summary>A little dome on four pillars, 1.7 m square and 3.6 m high.</summary>
		private static void Pavilion(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.85f, -0.4f, -0.85f, 0.85f, 0.3f, 0.85f, 0.04f);
			for (int i = 0; i < 4; i++)
			{
				float x = i % 2 == 0 ? -0.6f : 0.6f, z = i < 2 ? -0.6f : 0.6f;
				b.Lathe(V(x, 0.3f, z), new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.15f), new Vector2(0.1f, 0.25f), new Vector2(0.12f, 0.9f), new Vector2(0.1f, 1.5f), new Vector2(0.18f, 1.65f) }, b.Sides(8));
			}
			b.Box(-0.8f, 1.95f, -0.8f, 0.8f, 2.12f, 0.8f, 0.02f);
			b.Box(-0.98f, 2.12f, -0.98f, 0.98f, 2.22f, 0.98f, 0.03f);
			b.Lathe(V(0f, 2.22f, 0f), new[] { new Vector2(0.72f, 0f), new Vector2(0.76f, 0.18f), new Vector2(0.7f, 0.5f), new Vector2(0.42f, 0.86f), new Vector2(0.1f, 1.02f), new Vector2(0.14f, 1.1f), new Vector2(0.03f, 1.2f), new Vector2(0f, 1.5f) }, b.Sides(16));
			b.SolidBetween(-0.85f, -0.4f, -0.85f, 0.85f, 3f, 0.85f);
		}

		private static void PavedYard(PieceBuilder b, int look)
		{
			b.Use(Surface.Flagstone);
			int columns = b.Middling ? 4 : 1;
			float x = -2f;
			for (int i = 0; i < columns; i++)
			{
				float wide = columns == 1 ? 4f : i == columns - 1 ? 2f - x : 1f + ((i + look) % 2 == 0 ? 0.18f : -0.18f);
				b.Worn(x + 0.012f, -0.3f, -0.488f, x + wide - 0.012f, 0.02f, 0.488f, look == 0 ? 0.006f : 0.014f, 0.02f, 0, Faces.Bottom);
				x += wide;
			}
			b.SolidBetween(-2f, -0.3f, -0.5f, 2f, 0.02f, 0.5f);
		}

		private static void BeatenYard(PieceBuilder b)
		{
			// Steps of living rock worn flat: uneven, but nothing a foot catches on.
			b.Use(Surface.Rock);
			int nx = b.Level == 0 ? 12 : b.Level == 1 ? 6 : 2, nz = b.Level == 0 ? 3 : 1;
			var net = new Vector3[nx + 1, nz + 1];
			for (int i = 0; i <= nx; i++)
			{
				for (int j = 0; j <= nz; j++)
				{
					float x = -2f + 4f * i / nx, z = 0.5f - j / (float)nz;
					bool rim = i == 0 || i == nx;
					net[i, j] = V(x, rim ? -0.12f : 0.02f + (j > 0 && j < nz ? (Noise(V(x * 1.9f, 0f, z * 1.9f), 5) - 0.5f) * 0.04f : 0f), z);
				}
			}
			b.Net(net, 40f);
			b.SolidBetween(-1.9f, -0.3f, -0.5f, 1.9f, 0.02f, 0.5f);
		}

		private static void FallenBlocks(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			int count = b.Level == 0 ? 11 : b.Level == 1 ? 6 : 3;
			for (int i = 0; i < count; i++)
			{
				float near = i < 3 ? 0.5f : 1.3f, w = b.Random.Between(0.22f, 0.42f), h = b.Random.Between(0.14f, 0.24f), d = b.Random.Between(0.16f, 0.28f);
				b.Push(V(b.Random.Between(-near, near), h * 0.7f + (i < 3 ? 0.05f : 0f), b.Random.Between(-near, near) * 0.7f), V(b.Random.Between(-20f, 20f), b.Random.Between(0f, 180f), b.Random.Between(-16f, 16f)));
				b.Worn(-w, -h, -d, w, h, d, 0.03f, 0.03f);
				b.Pop();
			}
			b.Solid(V(0f, 0.15f, 0f), V(1.6f, 0.6f, 1.1f));
		}

		private static void Boulders(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			b.Boulder(V(0f, 0.3f, 0f), V(0.95f, 0.75f, 0.8f), 0.4f, 6, -0.3f);
			b.Boulder(V(1.05f, 0.12f, 0.35f), V(0.5f, 0.42f, 0.55f), 0.4f, 5, -0.3f);
			if (b.Middling) b.Boulder(V(-0.85f, 0.08f, 0.6f), V(0.4f, 0.32f, 0.36f), 0.4f, 4, -0.3f);
			for (int i = 0; b.Fine && i < 5; i++)
			{
				float r = b.Random.Between(0.08f, 0.2f);
				b.Boulder(V(b.Random.Between(-1.5f, 1.6f), r * 0.4f, b.Random.Between(0.7f, 1.4f)), V(r * 1.2f, r, r), 0.4f, 3, -0.1f);
			}
			b.Solid(V(0f, 0.3f, 0f), V(1.5f, 1.3f, 1.25f));
			b.Solid(V(1.05f, 0.1f, 0.35f), V(0.8f, 0.7f, 0.85f));
		}

		/// <summary>What the wind or the damp left against a wall that faces +z: 2.4 m wide, low, thinning out to the front.</summary>
		private static void Heap(PieceBuilder b, Surface skin, float deep)
		{
			b.Use(skin);
			int nx = b.Level == 0 ? 9 : 4, nz = b.Level == 0 ? 5 : 2;
			var net = new Vector3[nx + 1, nz + 1];
			for (int i = 0; i <= nx; i++)
			{
				for (int j = 0; j <= nz; j++)
				{
					float u = i / (float)nx, v = j / (float)nz, x = -1.2f + 2.4f * u, side = (float)Math.Sin(u * Math.PI);
					float z = 1.25f * (1f - v) * (0.55f + 0.45f * side) + 0.1f * (Noise(V(x * 2f, v, 0.3f), 9) - 0.5f);
					net[i, j] = V(x, -0.05f + deep * side * v * (2f - v) * (0.75f + 0.5f * Noise(V(x * 1.4f, 0.2f, z * 1.4f), 14)), z);
				}
			}
			b.Net(net, 80f);
		}

		/// <summary>A track out of the door with a cart on it, spoil and tools beside.</summary>
		private static void MineYard(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			int ties = b.Level == 0 ? 11 : b.Level == 1 ? 6 : 0;
			for (int i = 0; i < ties; i++) b.Worn(-0.62f, -0.06f, 0.1f + i * 0.48f, 0.62f, 0.035f, 0.32f + i * 0.48f, 0.02f, 0.015f, 0);
			b.Use(Surface.Metal);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.4f - 0.03f, 0.03f, 0f, side * 0.4f + 0.03f, 0.1f, 5.4f, 0.008f, 2);
			b.Use(Surface.Rock);
			// The spoil heap, clear of the way.
			b.Boulder(V(3.6f, -0.1f, 3.3f), V(1.35f, 0.95f, 1.25f), 0.3f, 7, -0.3f);
			for (int i = 0; b.Fine && i < 14; i++)
			{
				float a = b.Random.Between(0f, 6.28f), r = b.Random.Between(0.09f, 0.22f), far = b.Random.Between(0.7f, 1.75f);
				b.Boulder(V(3.6f + (float)Math.Cos(a) * far, Math.Max(0.05f, 0.75f - far * 0.42f), 3.3f + (float)Math.Sin(a) * far * 0.9f), V(r * 1.2f, r, r), 0.45f, 3);
			}
			b.Use(Surface.Timber);
			// Props waiting to be set.
			for (int i = 0; b.Middling && i < 5; i++) b.Round(V(-3.4f + i * 0.02f, 0.14f + (i > 2 ? 0.24f : 0f), 1.9f + (i % 3) * 0.27f + (i > 2 ? 0.14f : 0f)), V(-3.3f, 0.14f + (i > 2 ? 0.24f : 0f), 4.5f + (i % 3) * 0.02f + (i % 3) * 0.27f - 0.54f), 0.13f, 0.12f, 8);
			b.SolidBetween(2.6f, -0.2f, 2.3f, 4.6f, 0.75f, 4.3f);
			b.SolidBetween(-3.55f, 0f, 1.8f, -3.15f, 0.4f, 4.5f);
		}

		/// <summary>What the tide leaves: a pool in the rock, weed, a stranded beam.</summary>
		private static void TideWrack(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			b.Boulder(V(0f, -0.12f, 0f), V(1.25f, 0.4f, 0.95f), 0.25f, 6, -0.3f);
			b.Use(Surface.Timber);
			b.Round(V(-1.5f, 0.12f, 0.9f), V(1.2f, 0.34f, 1.35f), 0.13f, 0.08f, b.Sides(8));
			b.Round(V(0.2f, 0.25f, 1.15f), V(0.7f, 0.75f, 0.95f), 0.05f, 0.02f, b.Sides(6));
			b.Use(Surface.Leaves);
			for (int i = 0; b.Middling && i < 6; i++)
			{
				float x = b.Random.Between(-1.1f, 1.1f), z = b.Random.Between(0.7f, 1.3f);
				b.Tube(Smooth(new[] { V(x, 0.2f, z - 0.35f), V(x + 0.1f, 0.1f, z), V(x - 0.05f, 0.03f, z + 0.45f) }, 3), 0.05f, 5, null);
			}
			b.Solid(V(0f, 0f, 0f), V(1.8f, 0.45f, 1.4f));
		}
	}
}
