using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Breaks a whole piece off along a jagged line from side to side, and closes the break with the stuff it is made of. The
	/// same piece always breaks the same way.
	/// </summary>
	internal static class PieceBreaker
	{
		private struct Corner
		{
			public Vector3 P, N;
			public Vector2 U;
		}

		public static PieceModel Break(PieceModel whole, int level, int seed)
		{
			whole.Extent(out Vector3 low, out Vector3 high);
			var broken = new PieceModel();
			float wide = high.x - low.x, tall = high.y - low.y;
			if (wide < 0.01f || tall < 0.01f) return whole;
			var random = new StructureRandom(seed, 613u);
			int columns = Math.Max(2, Math.Min(level == 0 ? 7 : 4, (int)Math.Round(wide / 0.3f)));
			if (wide < 0.6f) columns = 1;
			var edges = new float[columns + 1];
			var tops = new float[columns];
			// High at one end and low at the other: two that stand side by side make a broken-down wall, not a comb.
			bool leftHigh = random.Chance(0.5f);
			for (int i = 0; i <= columns; i++) edges[i] = low.x + wide * (i + (i == 0 || i == columns ? 0f : random.Between(-0.25f, 0.25f))) / columns;
			for (int i = 0; i < columns; i++)
			{
				float t = columns == 1 ? 0.5f : i / (columns - 1f);
				if (leftHigh) t = 1f - t;
				tops[i] = low.y + tall * Math.Min(0.92f, Math.Max(0.12f, 0.22f + 0.55f * t + random.Between(-0.12f, 0.12f)));
			}
			// How thick the break is: that of what stops a body, not of a sill that stands out.
			float back = low.z, front = high.z;
			if (whole.Solids.Count > 0)
			{
				back = float.MaxValue;
				front = float.MinValue;
				foreach (SolidBox box in whole.Solids)
				{
					back = Math.Min(back, box.Centre.z - box.Size.z * 0.5f);
					front = Math.Max(front, box.Centre.z + box.Size.z * 0.5f);
				}
			}
			Surface core = Surface.Stone;
			int most = 0;
			foreach (KeyValuePair<Surface, MeshPart> pair in whole.Parts)
			{
				if (pair.Value.Triangles.Count > most && pair.Key != Surface.Glass && pair.Key != Surface.Props)
				{
					most = pair.Value.Triangles.Count;
					core = pair.Key;
				}
				var part = new MeshPart();
				for (int t = 0; t < pair.Value.Triangles.Count; t += 3)
				{
					if (Below(pair.Value, t, edges, tops))
					{
						Keep(pair.Value, t, part);
						continue;
					}
					for (int i = 0; i < columns; i++) Cut(pair.Value, t, part, i == 0 ? float.NegativeInfinity : edges[i], i == columns - 1 ? float.PositiveInfinity : edges[i + 1], tops[i]);
				}
				if (part.Triangles.Count > 0) broken.Parts[pair.Key] = part;
			}
			// How high each column really stands: a gap between merlons is lower than the break.
			var stands = new float[columns];
			for (int i = 0; i < columns; i++) stands[i] = low.y;
			foreach (MeshPart part in broken.Parts.Values)
			{
				for (int t = 0; t < part.Triangles.Count; t += 3)
				{
					float x = (part.Positions[part.Triangles[t]].x + part.Positions[part.Triangles[t + 1]].x + part.Positions[part.Triangles[t + 2]].x) / 3f;
					int i = 0;
					while (i < columns - 1 && x > edges[i + 1]) i++;
					for (int k = 0; k < 3; k++) stands[i] = Math.Max(stands[i], part.Positions[part.Triangles[t + k]].y);
				}
			}
			var builder = new PieceBuilder(level, seed);
			builder.Use(core);
			for (int i = 0; i < columns; i++)
			{
				float x0 = edges[i], x1 = edges[i + 1], y = stands[i];
				if (y > tops[i] - 0.03f)
				{
					builder.Quad(new Vector3(x0, y, front), new Vector3(x1, y, front), new Vector3(x1, y, back), new Vector3(x0, y, back));
					// Loose stones on the break, some of them tipped.
					for (int k = 0; k < 2 && level == 0; k++)
					{
						float size = Math.Min(0.16f, (x1 - x0) * 0.42f);
						builder.Push(new Vector3(random.Between(x0 + size, x1 - size), y, back + (front - back) * (0.28f + 0.44f * k)), new Vector3(random.Between(-18f, 18f), random.Between(-25f, 25f), random.Between(-18f, 18f)));
						builder.Worn(-size, -size * 0.7f, -size * 0.8f, size, size * random.Between(0.35f, 0.8f), size * 0.8f, 0.05f, 0.025f);
						builder.Pop();
					}
				}
				if (i == columns - 1) continue;
				float next = stands[i + 1];
				if (next < y) builder.Quad(new Vector3(x1, next, back), new Vector3(x1, y, back), new Vector3(x1, y, front), new Vector3(x1, next, front));
				else builder.Quad(new Vector3(x1, y, front), new Vector3(x1, next, front), new Vector3(x1, next, back), new Vector3(x1, y, back));
			}
			if (!broken.Parts.TryGetValue(core, out MeshPart lid)) broken.Parts[core] = lid = new MeshPart();
			MeshPart made = builder.Model.Parts[core];
			int start = lid.Positions.Count;
			lid.Positions.AddRange(made.Positions);
			lid.Normals.AddRange(made.Normals);
			lid.Uvs.AddRange(made.Uvs);
			foreach (int t in made.Triangles) lid.Triangles.Add(start + t);
			foreach (SolidBox box in whole.Solids)
			{
				if (!box.Upright && Math.Abs(box.Tilt) + Math.Abs(box.Roll) > 0.01f) continue;
				float half = box.Size.x * 0.5f;
				for (int i = 0; i < columns; i++)
				{
					float x0 = Math.Max(box.Centre.x - half, i == 0 ? float.NegativeInfinity : edges[i]), x1 = Math.Min(box.Centre.x + half, i == columns - 1 ? float.PositiveInfinity : edges[i + 1]);
					float y0 = box.Centre.y - box.Size.y * 0.5f, y1 = Math.Min(box.Centre.y + box.Size.y * 0.5f, tops[i]);
					if (x1 - x0 < 0.02f || y1 - y0 < 0.05f) continue;
					StructureMath.SinCos(box.Yaw, out float sin, out float cos);
					float along = (x0 + x1) * 0.5f - box.Centre.x;
					broken.Solids.Add(new SolidBox(new Vector3(box.Centre.x + along * cos, (y0 + y1) * 0.5f, box.Centre.z - along * sin), new Vector3(x1 - x0, y1 - y0, box.Size.z), 0f, box.Yaw));
				}
			}
			return broken;
		}

		/// <summary>True for a triangle the break passes over everywhere: it stays as it is, in one piece.</summary>
		private static bool Below(MeshPart from, int triangle, float[] edges, float[] tops)
		{
			float left = float.MaxValue, right = float.MinValue, high = float.MinValue;
			for (int k = 0; k < 3; k++)
			{
				Vector3 p = from.Positions[from.Triangles[triangle + k]];
				left = Math.Min(left, p.x);
				right = Math.Max(right, p.x);
				high = Math.Max(high, p.y);
			}
			for (int i = 0; i < tops.Length; i++)
			{
				if ((i == 0 || right > edges[i]) && (i == tops.Length - 1 || left < edges[i + 1]) && high > tops[i] - 0.03f) return false;
			}
			return true;
		}

		private static void Keep(MeshPart from, int triangle, MeshPart to)
		{
			for (int k = 0; k < 3; k++)
			{
				int i = from.Triangles[triangle + k];
				to.Triangles.Add(to.Positions.Count);
				to.Positions.Add(from.Positions[i]);
				to.Normals.Add(from.Normals[i]);
				to.Uvs.Add(from.Uvs[i]);
			}
		}

		/// <summary>Adds what is left of a triangle between two upright lines and under a height.</summary>
		private static void Cut(MeshPart from, int triangle, MeshPart to, float x0, float x1, float top)
		{
			var shape = new List<Corner>(8);
			for (int k = 0; k < 3; k++)
			{
				int i = from.Triangles[triangle + k];
				shape.Add(new Corner { P = from.Positions[i], N = from.Normals[i], U = from.Uvs[i] });
			}
			shape = Clip(shape, p => p.x - x0);
			shape = Clip(shape, p => x1 - p.x);
			shape = Clip(shape, p => top - p.y);
			if (shape.Count < 3) return;
			int start = to.Positions.Count;
			foreach (Corner c in shape)
			{
				to.Positions.Add(c.P);
				to.Normals.Add(c.N);
				to.Uvs.Add(c.U);
			}
			for (int i = 2; i < shape.Count; i++)
			{
				to.Triangles.Add(start);
				to.Triangles.Add(start + i - 1);
				to.Triangles.Add(start + i);
			}
		}

		private static List<Corner> Clip(List<Corner> shape, Func<Vector3, float> keep)
		{
			var left = new List<Corner>(shape.Count + 1);
			for (int i = 0; i < shape.Count; i++)
			{
				Corner a = shape[i], b = shape[(i + 1) % shape.Count];
				float da = keep(a.P), db = keep(b.P);
				if (float.IsInfinity(da)) da = 1f;
				if (float.IsInfinity(db)) db = 1f;
				if (da >= 0f) left.Add(a);
				if (da >= 0f == db >= 0f) continue;
				float t = da / (da - db);
				left.Add(new Corner { P = a.P + (b.P - a.P) * t, N = StructureMath.Unit(a.N + (b.N - a.N) * t), U = a.U + (b.U - a.U) * t });
			}
			return left;
		}
	}
}
