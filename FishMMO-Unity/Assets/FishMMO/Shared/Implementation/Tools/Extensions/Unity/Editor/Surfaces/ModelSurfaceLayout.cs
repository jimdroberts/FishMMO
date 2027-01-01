#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where on a model each texel of its picture lies: which island of the unwrapped surface, where that is on the model and how
	/// large a texel is there. Relief must not cross from one island to its neighbour in the picture, which is elsewhere on the
	/// model, and a grain a few millimetres wide is as wide on every part whatever share of the picture that has.
	/// </summary>
	internal sealed class ModelSurfaceLayout
	{
		public readonly int Width, Height;
		/// <summary>The texel's island, 0 for none.</summary>
		public readonly int[] Island;
		/// <summary>Where it is on the model at rest, metres, and which way it faces.</summary>
		public readonly Vector3[] Place, Facing;
		/// <summary>How far across it and up it is on the model, metres.</summary>
		public readonly Vector2[] Texel;

		public int Islands { get; private set; }

		public ModelSurfaceLayout(int width, int height)
		{
			Width = width;
			Height = height;
			Island = new int[width * height];
			Place = new Vector3[width * height];
			Facing = new Vector3[width * height];
			Texel = new Vector2[width * height];
		}

		/// <summary>For a picture with no model to lie on: one island, a flat metre across.</summary>
		public static ModelSurfaceLayout Flat(int width, int height)
		{
			var layout = new ModelSurfaceLayout(width, height) { Islands = 1 };
			for (int i = 0; i < layout.Island.Length; i++)
			{
				layout.Island[i] = 1;
				layout.Place[i] = new Vector3((i % width + 0.5f) / width, (i / width + 0.5f) / height, 0f);
				layout.Facing[i] = Vector3.back;
				layout.Texel[i] = new Vector2(1f / width, 1f / height);
			}
			return layout;
		}

		/// <summary>Lays a mesh on the picture. <paramref name="toModel"/> takes its vertices to metres.</summary>
		public void Add(Mesh mesh, Matrix4x4 toModel)
		{
			Vector3[] places = mesh.vertices, facings = mesh.normals;
			Vector2[] uvs = mesh.uv;
			if (uvs.Length != places.Length || places.Length == 0)
			{
				return;
			}
			for (int i = 0; i < places.Length; i++)
			{
				places[i] = toModel.MultiplyPoint3x4(places[i]);
			}
			int[] triangles = mesh.triangles;

			// An island is what hangs together in the picture. A vertex is there once for each normal it has: those are one.
			var parent = new int[places.Length];
			var first = new Dictionary<(int, int, int, int, int), int>(places.Length);
			for (int i = 0; i < parent.Length; i++)
			{
				var key = (Mathf.RoundToInt(places[i].x * 20000f), Mathf.RoundToInt(places[i].y * 20000f), Mathf.RoundToInt(places[i].z * 20000f),
					Mathf.RoundToInt(uvs[i].x * 32768f), Mathf.RoundToInt(uvs[i].y * 32768f));
				parent[i] = first.TryGetValue(key, out int same) ? same : i;
				if (parent[i] == i)
				{
					first.Add(key, i);
				}
			}
			int Root(int at)
			{
				while (parent[at] != at)
				{
					parent[at] = parent[parent[at]];
					at = parent[at];
				}
				return at;
			}
			for (int t = 0; t < triangles.Length; t += 3)
			{
				int a = Root(triangles[t]), b = Root(triangles[t + 1]), c = Root(triangles[t + 2]);
				parent[b] = a;
				parent[Root(c)] = a;
			}
			var number = new Dictionary<int, int>();
			for (int t = 0; t < triangles.Length; t += 3)
			{
				int root = Root(triangles[t]);
				if (!number.TryGetValue(root, out int island))
				{
					number.Add(root, island = ++Islands);
				}
				Fill(island, triangles[t], triangles[t + 1], triangles[t + 2], places, facings.Length == places.Length ? facings : null, uvs, toModel);
			}
		}

		private void Fill(int island, int a, int b, int c, Vector3[] places, Vector3[] facings, Vector2[] uvs, Matrix4x4 toModel)
		{
			Vector2 size = new Vector2(Width, Height);
			// A picture repeats past its edge: the triangle is laid where its middle is inside it.
			Vector2 middle = (uvs[a] + uvs[b] + uvs[c]) / 3f, back = new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y));
			Vector2 pa = Vector2.Scale(uvs[a] - back, size), pb = Vector2.Scale(uvs[b] - back, size), pc = Vector2.Scale(uvs[c] - back, size);
			float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
			if (Mathf.Abs(area) < 1e-6f)
			{
				return;
			}
			Vector3 ab = places[b] - places[a], ac = places[c] - places[a];
			Vector3 across = (ab * (pc.y - pa.y) - ac * (pb.y - pa.y)) / area, up = (ac * (pb.x - pa.x) - ab * (pc.x - pa.x)) / area;
			var texel = new Vector2(Mathf.Max(across.magnitude, 1e-6f), Mathf.Max(up.magnitude, 1e-6f));
			Vector3 flat = Vector3.Cross(ab, ac).normalized;
			Vector3 na = facings != null ? toModel.MultiplyVector(facings[a]) : flat, nb = facings != null ? toModel.MultiplyVector(facings[b]) : flat,
				nc = facings != null ? toModel.MultiplyVector(facings[c]) : flat;
			int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)) - 0.5f)), right = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x)) - 0.5f));
			int low = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)) - 0.5f)), high = Mathf.Min(Height - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) - 0.5f));
			// Half a texel over its edges, so a sliver is drawn too and none is left out between two triangles.
			float over = 0.5f * (Mathf.Abs(pb.x - pa.x) + Mathf.Abs(pb.y - pa.y) + Mathf.Abs(pc.x - pa.x) + Mathf.Abs(pc.y - pa.y)) / Mathf.Abs(area);
			over = Mathf.Min(over, 0.5f);
			for (int y = low; y <= high; y++)
			{
				for (int x = left; x <= right; x++)
				{
					var p = new Vector2(x + 0.5f, y + 0.5f);
					float wb = ((p.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (p.y - pa.y)) / area;
					float wc = ((pb.x - pa.x) * (p.y - pa.y) - (p.x - pa.x) * (pb.y - pa.y)) / area;
					float wa = 1f - wb - wc;
					int at = y * Width + x;
					float inside = Mathf.Min(wa, Mathf.Min(wb, wc));
					if (inside < -over || (inside < 0f && Island[at] != 0))
					{
						continue;
					}
					Island[at] = island;
					Place[at] = places[a] * wa + places[b] * wb + places[c] * wc;
					Facing[at] = Vector3.Normalize(na * wa + nb * wb + nc * wc);
					Texel[at] = texel;
				}
			}
		}
	}

	/// <summary>Noise through space, the same wherever it is asked: a grain made of it runs on over an island's edge.</summary>
	internal static class ModelSpaceNoise
	{
		private static float Hash(int x, int y, int z)
		{
			unchecked
			{
				uint h = (uint)x * 73856093u ^ (uint)y * 19349663u ^ (uint)z * 83492791u;
				h = (h ^ h >> 13) * 1274126177u;
				return ((h ^ h >> 16) & 0xFFFFFFu) / 16777215f;
			}
		}

		/// <summary>Smooth, 0 to 1, a cell to every unit.</summary>
		public static float Value(Vector3 p)
		{
			int x = (int)Math.Floor(p.x), y = (int)Math.Floor(p.y), z = (int)Math.Floor(p.z);
			float u = p.x - x, v = p.y - y, w = p.z - z;
			u = u * u * (3f - 2f * u);
			v = v * v * (3f - 2f * v);
			w = w * w * (3f - 2f * w);
			float Row(int b, int c) => Hash(x, b, c) * (1f - u) + Hash(x + 1, b, c) * u;
			return (Row(y, z) * (1f - v) + Row(y + 1, z) * v) * (1f - w) + (Row(y, z + 1) * (1f - v) + Row(y + 1, z + 1) * v) * w;
		}

		/// <summary>Pebbled, as hide is: 1 in the middle of a cell, 0 in the creases between cells.</summary>
		public static float Pebbles(Vector3 p)
		{
			int x = (int)Math.Floor(p.x), y = (int)Math.Floor(p.y), z = (int)Math.Floor(p.z);
			float nearest = 9f, second = 9f;
			for (int k = -1; k <= 1; k++)
			{
				for (int j = -1; j <= 1; j++)
				{
					for (int i = -1; i <= 1; i++)
					{
						int cx = x + i, cy = y + j, cz = z + k;
						float dx = cx + Hash(cx, cy, cz) - p.x, dy = cy + Hash(cx + 57, cy - 13, cz + 5) - p.y, dz = cz + Hash(cx - 31, cy + 71, cz - 19) - p.z;
						float d = dx * dx + dy * dy + dz * dz;
						if (d < nearest)
						{
							second = nearest;
							nearest = d;
						}
						else if (d < second)
						{
							second = d;
						}
					}
				}
			}
			return Mathf.Clamp01(((float)Math.Sqrt(second) - (float)Math.Sqrt(nearest)) * 2.2f);
		}
	}
}
#endif
