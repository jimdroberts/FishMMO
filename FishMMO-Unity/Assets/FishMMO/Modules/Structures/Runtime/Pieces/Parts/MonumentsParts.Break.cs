using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Snaps something carved of one block: across at a slant, with a rough face where it broke. For columns, obelisks and
	/// statues, where the general breaker's steps would look like masonry.
	/// </summary>
	internal static class Snapped
	{
		private struct Corner
		{
			public Vector3 P, N;
			public Vector2 U;
		}

		private static Vector3 V(float s) => new Vector3(s, s, s);

		/// <summary>
		/// Gives every part added since <paramref name="from"/> that has none a ruin of its own: what is not named here snaps
		/// across its middle. Without one a part is gone as soon as decay reaches its top, and a statue is all top.
		/// </summary>
		/// <param name="lasting">Rock, earth, what grows and what lies broken already: it stays as it is.</param>
		/// <param name="walls">Laid side by side: these break along a stepped line, as walls do.</param>
		/// <param name="gone">Hung up or light: nothing of it is left.</param>
		public static void Twins(List<BuiltinPiece> list, int from, Enum[] lasting, Enum[] walls, Enum[] gone)
		{
			bool In(Enum[] some, PieceRole role) => Array.Exists(some, e => Convert.ToInt32(e) == (int)role);
			for (int i = from; i < list.Count; i++)
			{
				BuiltinPiece piece = list[i];
				if (piece.Breaks || piece.Ruin != null || In(gone, piece.Role)) continue;
				if (In(walls, piece.Role)) piece.Breaks = true;
				else if (In(lasting, piece.Role)) piece.Ruin = piece.Build;
				else
				{
					Action<PieceBuilder> whole = piece.Build;
					int number = (int)piece.Role + i;
					piece.Ruin = b =>
					{
						whole(b);
						// Measured here: the model's own measure may be taken only once, when the piece is finished.
						Vector3 low = V(1e9f), high = V(-1e9f);
						foreach (MeshPart part in b.Model.Parts.Values)
						{
							foreach (Vector3 p in part.Positions)
							{
								low = Vector3.Min(low, p);
								high = Vector3.Max(high, p);
							}
						}
						float tall = high.y - low.y, wide = Math.Max(high.x - low.x, high.z - low.z);
						// Low things keep their shape: a stump of a font or a kerb is only a stone.
						if (tall < 0.6f) return;
						Above(b, low.y + tall * (0.48f + 0.05f * (number % 5)), Math.Min(0.5f, 0.3f * tall / Math.Max(0.1f, wide)), number * 67f % 360f, Math.Min(0.4f, 0.05f * tall));
					};
				}
			}
		}

		/// <summary>
		/// Where a break lies is drawn from the part's name, not from the piece's own random numbers: how many of those the
		/// build has used differs between the levels of detail, and a ruin must not grow or shrink as one walks up to it.
		/// </summary>
		public static StructureRandom Dice(string name)
		{
			uint hash = 2166136261u;
			foreach (char c in name) hash = (hash ^ c) * 16777619u;
			return new StructureRandom((int)hash, 47u);
		}

		/// <summary>Takes away everything above the break.</summary>
		/// <param name="height">Of the break on the axis.</param>
		/// <param name="slope">How much it rises for each metre towards <paramref name="yaw"/>.</param>
		/// <param name="rough">How far the broken face stands up and dips, metres.</param>
		public static void Above(PieceBuilder b, float height, float slope = 0.5f, float yaw = 30f, float rough = 0.05f)
		{
			StructureMath.SinCos(yaw, out float sx, out float cz);
			int seed = (int)(Math.Abs(height) * 100f + yaw + 360f) % 1000;
			float Line(Vector3 p) => height + slope * (p.x * sx + p.z * cz) + rough * PieceBuilder.Noise(new Vector3(p.x * 5f, 0f, p.z * 5f), seed);
			var parts = new List<KeyValuePair<Surface, MeshPart>>(b.Model.Parts);
			foreach (KeyValuePair<Surface, MeshPart> pair in parts)
			{
				MeshPart from = pair.Value, to = new MeshPart();
				var rim = new List<Vector3>();
				for (int t = 0; t < from.Triangles.Count; t += 3) Cut(from, t, to, Line, rim);
				Cap(to, rim, rough, seed, b.Level);
				if (to.Triangles.Count > 0) b.Model.Parts[pair.Key] = to;
				else b.Model.Parts.Remove(pair.Key);
			}
			Loose(b.Model);
			for (int i = b.Model.Solids.Count - 1; i >= 0; i--)
			{
				SolidBox box = b.Model.Solids[i];
				float low = box.Centre.y - box.Size.y * 0.5f, high = Math.Min(box.Centre.y + box.Size.y * 0.5f, Line(box.Centre) + 0.02f);
				if (high < low + 0.05f)
				{
					b.Model.Solids.RemoveAt(i);
					continue;
				}
				box.Centre.y = (low + high) * 0.5f;
				box.Size.y = high - low;
				b.Model.Solids[i] = box;
			}
		}

		/// <summary>Takes away what hangs in the air after the break: the end of a drooping tail whose root is gone.</summary>
		private static void Loose(PieceModel model)
		{
			const float cell = 0.12f;
			var number = new Dictionary<(int, int, int), int>();
			var where = new List<(int, int, int)>();
			var root = new List<int>();
			var least = new List<float>();
			int Root(int i)
			{
				while (root[i] != i) i = root[i] = root[root[i]];
				return i;
			}
			void Join(int i, int j)
			{
				i = Root(i);
				j = Root(j);
				if (i == j) return;
				root[j] = i;
				least[i] = Math.Min(least[i], least[j]);
			}
			int At(Vector3 p)
			{
				var key = ((int)Math.Floor(p.x / cell), (int)Math.Floor(p.y / cell), (int)Math.Floor(p.z / cell));
				if (!number.TryGetValue(key, out int i))
				{
					number[key] = i = where.Count;
					where.Add(key);
					root.Add(i);
					least.Add(p.y);
				}
				least[Root(i)] = Math.Min(least[Root(i)], p.y);
				return i;
			}
			float ground = float.MaxValue;
			foreach (MeshPart part in model.Parts.Values)
			{
				for (int t = 0; t < part.Triangles.Count; t += 3)
				{
					Vector3 a = part.Positions[part.Triangles[t]], u = part.Positions[part.Triangles[t + 1]] - a, v = part.Positions[part.Triangles[t + 2]] - a;
					int steps = Math.Min(60, 1 + (int)(Math.Max(StructureMath.Length(u), Math.Max(StructureMath.Length(v), StructureMath.Length(v - u))) / cell));
					int first = At(a);
					for (int i = 0; i <= steps; i++)
					{
						for (int j = 0; i + j <= steps; j++)
						{
							Vector3 p = a + u * ((float)i / steps) + v * ((float)j / steps);
							Join(first, At(p));
							ground = Math.Min(ground, p.y);
						}
					}
				}
			}
			for (int i = 0; i < where.Count; i++)
			{
				(int x, int y, int z) = where[i];
				for (int k = 0; k < 27; k++)
				{
					if (number.TryGetValue((x + k % 3 - 1, y + k / 3 % 3 - 1, z + k / 9 - 1), out int j)) Join(i, j);
				}
			}
			foreach (Surface surface in new List<Surface>(model.Parts.Keys))
			{
				MeshPart part = model.Parts[surface];
				var kept = new List<int>(part.Triangles.Count);
				for (int t = 0; t < part.Triangles.Count; t += 3)
				{
					if (least[Root(At(part.Positions[part.Triangles[t]]))] > ground + 0.25f) continue;
					for (int i = 0; i < 3; i++) kept.Add(part.Triangles[t + i]);
				}
				if (kept.Count == part.Triangles.Count) continue;
				if (kept.Count == 0)
				{
					model.Parts.Remove(surface);
					continue;
				}
				// Only the corners still in use: the piece is measured by them.
				var left = new MeshPart();
				var now = new Dictionary<int, int>();
				foreach (int k in kept)
				{
					if (!now.TryGetValue(k, out int at))
					{
						now[k] = at = left.Positions.Count;
						left.Positions.Add(part.Positions[k]);
						left.Normals.Add(part.Normals[k]);
						left.Uvs.Add(part.Uvs[k]);
					}
					left.Triangles.Add(at);
				}
				model.Parts[surface] = left;
			}
		}

		private static void Cut(MeshPart from, int t, MeshPart to, Func<Vector3, float> line, List<Vector3> rim)
		{
			var kept = new List<Corner>(4);
			var edge = new List<Vector3>(2);
			var corner = new Corner[3];
			var over = new float[3];
			for (int i = 0; i < 3; i++)
			{
				int k = from.Triangles[t + i];
				corner[i] = new Corner { P = from.Positions[k], N = from.Normals[k], U = from.Uvs[k] };
				over[i] = corner[i].P.y - line(corner[i].P);
			}
			for (int i = 0; i < 3; i++)
			{
				int j = (i + 1) % 3;
				if (over[i] <= 0f) kept.Add(corner[i]);
				if (over[i] <= 0f == over[j] <= 0f) continue;
				float s = over[i] / (over[i] - over[j]);
				var c = new Corner { P = corner[i].P + (corner[j].P - corner[i].P) * s, N = StructureMath.Unit(corner[i].N + (corner[j].N - corner[i].N) * s), U = corner[i].U + (corner[j].U - corner[i].U) * s };
				kept.Add(c);
				// The rim runs the way the cap above it needs.
				if (over[i] <= 0f) edge.Add(c.P);
				else edge.Insert(0, c.P);
			}
			if (kept.Count < 3) return;
			int first = to.Positions.Count;
			foreach (Corner c in kept)
			{
				to.Positions.Add(c.P);
				to.Normals.Add(c.N);
				to.Uvs.Add(c.U);
			}
			for (int i = 2; i < kept.Count; i++)
			{
				to.Triangles.Add(first);
				to.Triangles.Add(first + i - 1);
				to.Triangles.Add(first + i);
			}
			if (edge.Count == 2) rim.AddRange(edge);
		}

		private static void Cap(MeshPart to, List<Vector3> rim, float rough, int seed, int level)
		{
			if (rim.Count < 6) return;
			// Separate things that were cut at once (two legs, a spear beside them) are closed each round its own middle.
			var group = new int[rim.Count / 2];
			for (int i = 0; i < group.Length; i++) group[i] = i;
			int Root(int i)
			{
				while (group[i] != i) i = group[i];
				return i;
			}
			for (int i = 0; i < group.Length; i++)
			{
				for (int j = i + 1; j < group.Length; j++)
				{
					if (Near(rim[i * 2], rim[j * 2 + 1]) || Near(rim[i * 2 + 1], rim[j * 2]) || Near(rim[i * 2], rim[j * 2]) || Near(rim[i * 2 + 1], rim[j * 2 + 1])) group[Root(j)] = Root(i);
				}
			}
			for (int g = 0; g < group.Length; g++)
			{
				if (Root(g) != g) continue;
				Vector3 middle = default;
				float all = 0f;
				for (int i = 0; i < group.Length; i++)
				{
					if (Root(i) != g) continue;
					float length = (rim[i * 2] - rim[i * 2 + 1]).magnitude;
					middle += (rim[i * 2] + rim[i * 2 + 1]) * (0.5f * length);
					all += length;
				}
				if (all < 0.001f) continue;
				middle = middle * (1f / all);
				Vector3 Bumped(Vector3 p, float t)
				{
					p = middle + (p - middle) * t;
					p.y += rough * 1.6f * PieceBuilder.Noise(p * 9f, seed + 5) * (1f - t * 0.4f);
					return p;
				}
				for (int i = 0; i < group.Length; i++)
				{
					if (Root(i) != g) continue;
					Vector3 a = rim[i * 2], c = rim[i * 2 + 1];
					if (level > 1)
					{
						Face(to, a, c, middle);
						continue;
					}
					Vector3 a1 = Bumped(a, 0.62f), c1 = Bumped(c, 0.62f), m = Bumped(middle, 0f);
					Face(to, a, c, c1);
					Face(to, a, c1, a1);
					Face(to, a1, c1, m);
				}
			}
		}

		private static bool Near(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-7f;

		private static void Face(MeshPart to, Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 n = Vector3.Cross(b - a, c - a);
			if (n.sqrMagnitude < 1e-12f) return;
			n = StructureMath.Unit(n);
			int first = to.Positions.Count;
			foreach (Vector3 p in new[] { a, b, c })
			{
				to.Positions.Add(p);
				to.Normals.Add(n);
				to.Uvs.Add(new Vector2(p.x * 0.5f, p.z * 0.5f));
				to.Triangles.Add(first++);
			}
		}
	}
}
