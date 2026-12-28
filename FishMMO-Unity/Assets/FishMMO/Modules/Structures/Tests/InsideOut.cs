using System;
using System.Collections.Generic;
using FishMMO.Shared.Structures;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Finds bodies built inside out. The engine does not draw a face from behind, so of such a body one sees the far wall's
	/// inside, lit from the wrong side; a picture that draws both sides does not show it. Only closed bodies are judged: an open
	/// shell may be a pit or a bay that is right to look inwards, so a shell without a lid or a floor needs a look by eye.
	/// </summary>
	internal static class InsideOut
	{
		/// <summary>How much of a closed body's faces may fail to cancel out: a bag has a mouth, but a pit or a niche lacks a whole side.</summary>
		private const float Open = 0.07f;
		private const int Rays = 400;

		private struct Body
		{
			public Vector3 Middle, Sum;
			public float Area, Outward, Reach;
		}

		/// <summary>The share of rays from all round that meet a closed body of the model from behind; 0 when it is built right.</summary>
		public static float Share(PieceModel model)
		{
			var corners = new List<Vector3>();
			foreach (MeshPart part in model.Parts.Values)
			{
				foreach (int i in part.Triangles) corners.Add(part.Positions[i]);
			}
			int count = corners.Count / 3;
			if (count == 0) return 0f;

			// Faces that share a corner are of one body.
			var parent = new List<int>();
			var known = new Dictionary<(int, int, int), int>();
			int Root(int i)
			{
				while (parent[i] != i) i = parent[i] = parent[parent[i]];
				return i;
			}
			int Corner(Vector3 p)
			{
				var key = ((int)Math.Round(p.x * 1000f), (int)Math.Round(p.y * 1000f), (int)Math.Round(p.z * 1000f));
				if (!known.TryGetValue(key, out int index))
				{
					known.Add(key, index = parent.Count);
					parent.Add(index);
				}
				return index;
			}
			var body = new int[count];
			for (int i = 0; i < count; i++)
			{
				int a = Root(Corner(corners[i * 3]));
				parent[Root(Corner(corners[i * 3 + 1]))] = a;
				parent[Root(Corner(corners[i * 3 + 2]))] = a = Root(a);
				body[i] = a;
			}

			var bodies = new Dictionary<int, Body>();
			for (int i = 0; i < count; i++)
			{
				body[i] = Root(body[i]);
				Vector3 face = Face(corners, i);
				float area = Length(face);
				bodies.TryGetValue(body[i], out Body b);
				b.Middle += Centre(corners, i) * area;
				b.Sum += face;
				b.Area += area;
				bodies[body[i]] = b;
			}
			for (int i = 0; i < count; i++)
			{
				Body b = bodies[body[i]];
				if (b.Area <= 0f) continue;
				Vector3 from = Centre(corners, i) - b.Middle * (1f / b.Area), face = Face(corners, i);
				b.Outward += Vector3.Dot(face, from);
				b.Reach += Length(face) * Length(from);
				bodies[body[i]] = b;
			}
			var wrong = new HashSet<int>();
			foreach (KeyValuePair<int, Body> pair in bodies)
			{
				Body b = pair.Value;
				if (b.Outward < -0.25f * b.Reach && Length(b.Sum) < Open * b.Area) wrong.Add(pair.Key);
			}
			if (wrong.Count == 0) return 0f;

			var soup = new TriangleSoup();
			for (int i = 0; i < count; i++) soup.Add(corners[i * 3], corners[i * 3 + 1], corners[i * 3 + 2], i);
			model.Extent(out Vector3 low, out Vector3 high);
			float far = Length(high - low) + 0.1f;

			// The lining of a room or an oven looks inwards by right: it has a wall behind it, an inside out body has nothing.
			var free = new Dictionary<int, float>();
			for (int i = 0; i < count; i++)
			{
				if (!wrong.Contains(body[i])) continue;
				Vector3 face = Face(corners, i);
				float area = Length(face);
				if (area < 1e-7f) continue;
				Vector3 back = face * (-1f / area);
				if (soup.Cast(Centre(corners, i) + back * 0.004f, back, far, false, out _) >= 0) continue;
				free.TryGetValue(body[i], out float sum);
				free[body[i]] = sum + area;
			}
			wrong.RemoveWhere(root => !free.TryGetValue(root, out float sum) || sum < 0.5f * bodies[root].Area);
			if (wrong.Count == 0) return 0f;

			// Only what is met from outside counts.
			var random = new StructureRandom(7);
			int met = 0, behind = 0;
			for (int i = 0; i < Rays; i++)
			{
				var target = new Vector3(random.Between(low.x, high.x), random.Between(low.y, high.y), random.Between(low.z, high.z));
				float y = random.Between(-1f, 1f), flat = (float)Math.Sqrt(1f - y * y);
				double turn = random.Between(0f, 6.2832f);
				var way = new Vector3((float)Math.Cos(turn) * flat, y, (float)Math.Sin(turn) * flat);
				int hit = soup.Cast(target - way * far, way, far * 2f, false, out _);
				if (hit < 0) continue;
				met++;
				if (wrong.Contains(body[hit]) && Vector3.Dot(Face(corners, hit), way) > 0f) behind++;
			}
			return met == 0 ? 0f : behind / (float)met;
		}

		private static Vector3 Face(List<Vector3> corners, int i) => Vector3.Cross(corners[i * 3 + 1] - corners[i * 3], corners[i * 3 + 2] - corners[i * 3]) * 0.5f;
		private static Vector3 Centre(List<Vector3> corners, int i) => (corners[i * 3] + corners[i * 3 + 1] + corners[i * 3 + 2]) * (1f / 3f);
		private static float Length(Vector3 v) => (float)Math.Sqrt(Vector3.Dot(v, v));
	}
}
