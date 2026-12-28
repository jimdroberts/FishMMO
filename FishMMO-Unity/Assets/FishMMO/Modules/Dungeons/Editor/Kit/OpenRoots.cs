#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Round wood that bends: roots, boughs, logs, and whatever else is a tube along a line.</summary>
	internal static class OpenRoots
	{
		/// <summary>
		/// A tube along points, as thick at each as told. Its grain runs along it.
		/// </summary>
		/// <param name="ended">Closes both its ends.</param>
		internal static void Along(Mason m, DungeonSurface surface, IReadOnlyList<Vector3> points, IReadOnlyList<float> thick, int sides, bool ended = false)
		{
			int n = points.Count;
			if (m.Far)
			{
				sides = Mathf.Min(sides, 3);
			}
			var side = new Vector3[n];
			var over = new Vector3[n];
			var on = new Vector3[n];
			Vector3 last = Vector3.zero;
			for (int i = 0; i < n; i++)
			{
				Vector3 way = (points[Mathf.Min(n - 1, i + 1)] - points[Mathf.Max(0, i - 1)]).normalized;
				// Carried on from ring to ring, so the tube does not twist.
				Vector3 pick = last.sqrMagnitude > 0.1f ? last : Mathf.Abs(way.y) < 0.8f ? Vector3.up : Vector3.right;
				Vector3 a = (pick - way * Vector3.Dot(pick, way)).normalized;
				side[i] = a;
				over[i] = Vector3.Cross(way, a);
				on[i] = way;
				last = a;
			}
			DungeonMeshPart part = m.Piece.Part(surface);
			int first = part.Positions.Count;
			float far = 0f, round = 0f;
			foreach (float r in thick)
			{
				round = Mathf.Max(round, r);
			}
			round *= 2f * Mathf.PI / sides;
			for (int i = 0; i < n; i++)
			{
				far += i > 0 ? (points[i] - points[i - 1]).magnitude : 0f;
				for (int k = 0; k <= sides; k++)
				{
					float a = k * Mathf.PI * 2f / sides;
					Vector3 normal = side[i] * Mathf.Cos(a) + over[i] * Mathf.Sin(a), along = m.Way(on[i].x, on[i].y, on[i].z), n3 = m.Way(normal.x, normal.y, normal.z);
					// Wood has its grain along the texture's length.
					int v = part.Vertex(m.At(points[i] + normal * thick[i]), n3, along, Vector3.Cross(n3, along));
					part.Uv[v] = new Vector2(far, k * round);
					m.Piece.Keep(part, v);
				}
			}
			for (int i = 0; i + 1 < n; i++)
			{
				for (int k = 0; k < sides; k++)
				{
					int a = first + i * (sides + 1) + k, b = a + 1, c = b + sides + 1, d = c - 1;
					Vector3 away = part.Normals[a] + part.Normals[b];
					part.Triangle(a, b, c, away);
					part.Triangle(a, c, d, away);
				}
			}
			for (int end = 0; end < 2 && ended; end++)
			{
				int i = end == 0 ? 0 : n - 1;
				var ring = new Vector3[sides];
				for (int k = 0; k < sides; k++)
				{
					float a = k * Mathf.PI * 2f / sides;
					ring[k] = points[i] + (side[i] * Mathf.Cos(a) + over[i] * Mathf.Sin(a)) * thick[i];
				}
				m.Facet(surface, end == 0 ? -on[i] : on[i], side[i], ring);
			}
		}
	}
}
#endif
