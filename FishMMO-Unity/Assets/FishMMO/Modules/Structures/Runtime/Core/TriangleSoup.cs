using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The faces of a whole building in one searchable heap, for asking what a ray meets first: where daylight gets in, and
	/// which piece lies under the pointer.
	/// </summary>
	public sealed class TriangleSoup
	{
		private struct Face
		{
			public Vector3 A, AB, AC;
			public int Tag;
			public bool TwoSided;
		}

		private struct Node
		{
			public Vector3 Low, High;
			public int Left, First, Count;
		}

		private readonly List<Face> faces = new List<Face>();
		private Node[] nodes;
		private int[] order;
		private int used;

		public int Count => faces.Count;

		public void Add(Vector3 a, Vector3 b, Vector3 c, int tag, bool twoSided = false)
		{
			faces.Add(new Face { A = a, AB = b - a, AC = c - a, Tag = tag, TwoSided = twoSided });
			nodes = null;
		}

		/// <summary>Adds a piece's faces. Glass stops a ray from both sides.</summary>
		/// <param name="only">Which surfaces to take; null takes all.</param>
		public void Add(PieceModel model, StructurePiece piece, int tag, Func<Surface, bool> only = null)
		{
			foreach (KeyValuePair<Surface, MeshPart> pair in model.Parts)
			{
				if (only != null && !only(pair.Key)) continue;
				MeshPart part = pair.Value;
				bool glass = pair.Key == Surface.Glass;
				for (int i = 0; i < part.Triangles.Count; i += 3)
				{
					Add(piece.ToBuilding(part.Positions[part.Triangles[i]]), piece.ToBuilding(part.Positions[part.Triangles[i + 1]]), piece.ToBuilding(part.Positions[part.Triangles[i + 2]]), tag, glass);
				}
			}
		}

		/// <summary>The first face a ray meets.</summary>
		/// <param name="frontOnly">Looks through the backs of faces the way the renderer does.</param>
		/// <returns>The face's tag, or −1.</returns>
		public int Cast(Vector3 origin, Vector3 direction, float limit, bool frontOnly, out float distance)
		{
			distance = limit;
			if (faces.Count == 0) return -1;
			if (nodes == null) Sort();
			int tag = -1;
			float ix = Inverse(direction.x), iy = Inverse(direction.y), iz = Inverse(direction.z);
			int[] stack = Stack();
			int top = 0;
			stack[top++] = 0;
			while (top > 0)
			{
				ref Node node = ref nodes[stack[--top]];
				if (!Meets(ref node, origin, ix, iy, iz, distance)) continue;
				if (node.Count == 0)
				{
					stack[top++] = node.Left;
					stack[top++] = node.Left + 1;
					continue;
				}
				for (int i = node.First; i < node.First + node.Count; i++)
				{
					Face face = faces[order[i]];
					Vector3 p = Vector3.Cross(direction, face.AC);
					float det = Vector3.Dot(face.AB, p);
					// A face seen from its lit side winds clockwise, so its determinant is positive here.
					if (frontOnly && !face.TwoSided ? det < 1e-12f : Math.Abs(det) < 1e-12f) continue;
					float inverse = 1f / det;
					Vector3 s = origin - face.A;
					float u = Vector3.Dot(s, p) * inverse;
					if (u < -1e-5f || u > 1.00001f) continue;
					Vector3 q = Vector3.Cross(s, face.AB);
					float v = Vector3.Dot(direction, q) * inverse;
					if (v < -1e-5f || u + v > 1.00001f) continue;
					float t = Vector3.Dot(face.AC, q) * inverse;
					if (t > 1e-4f && t < distance)
					{
						distance = t;
						tag = face.Tag;
					}
				}
			}
			return tag;
		}

		[ThreadStatic] private static int[] stackOfThread;
		private static int[] Stack() => stackOfThread ?? (stackOfThread = new int[128]);
		private static float Inverse(float v) => 1f / (Math.Abs(v) < 1e-9f ? 1e-9f : v);

		private static bool Meets(ref Node node, Vector3 o, float ix, float iy, float iz, float limit)
		{
			float a = (node.Low.x - o.x) * ix, b = (node.High.x - o.x) * ix;
			float near = Math.Min(a, b), far = Math.Max(a, b);
			a = (node.Low.y - o.y) * iy;
			b = (node.High.y - o.y) * iy;
			near = Math.Max(near, Math.Min(a, b));
			far = Math.Min(far, Math.Max(a, b));
			a = (node.Low.z - o.z) * iz;
			b = (node.High.z - o.z) * iz;
			near = Math.Max(near, Math.Min(a, b));
			far = Math.Min(far, Math.Max(a, b));
			return far + 1e-4f >= Math.Max(near, 0f) && near <= limit;
		}

		/// <summary>Builds the search tree; done by itself on the first cast, and here ahead of casting from several threads.</summary>
		public void Sort()
		{
			int count = faces.Count;
			order = new int[count];
			var centres = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				order[i] = i;
				centres[i] = faces[i].A + (faces[i].AB + faces[i].AC) * (1f / 3f);
			}
			nodes = new Node[Math.Max(2, count * 2)];
			used = 1;
			Split(0, 0, count, centres, 0);
		}

		private void Split(int at, int first, int count, Vector3[] centres, int depth)
		{
			Vector3 low = new Vector3(1e9f, 1e9f, 1e9f), high = low * -1f, from = low, to = high;
			for (int i = first; i < first + count; i++)
			{
				Face f = faces[order[i]];
				Vector3 b = f.A + f.AB, c = f.A + f.AC;
				low = Vector3.Min(low, Vector3.Min(f.A, Vector3.Min(b, c)));
				high = Vector3.Max(high, Vector3.Max(f.A, Vector3.Max(b, c)));
				from = Vector3.Min(from, centres[order[i]]);
				to = Vector3.Max(to, centres[order[i]]);
			}
			nodes[at].Low = low;
			nodes[at].High = high;
			Vector3 size = to - from;
			int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
			if (count <= 6 || depth > 60 || size[axis] < 1e-5f)
			{
				nodes[at].First = first;
				nodes[at].Count = count;
				return;
			}
			float middle = (from[axis] + to[axis]) * 0.5f;
			int split = first;
			for (int i = first; i < first + count; i++)
			{
				if (centres[order[i]][axis] >= middle) continue;
				int swap = order[i];
				order[i] = order[split];
				order[split++] = swap;
			}
			if (split == first || split == first + count) split = first + count / 2;
			int left = used;
			used += 2;
			nodes[at].Left = left;
			Split(left, first, split - first, centres, depth + 1);
			Split(left + 1, split, first + count - split, centres, depth + 1);
		}
	}
}
