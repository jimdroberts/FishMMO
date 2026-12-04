#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Where a Gate Stone stands at its site: the template's spot when nothing laid there is in the way, else the nearest clear
	/// spot round the site. Pure, so the rule can be pinned.
	/// </summary>
	/// <remarks>
	/// The stone sits at the site's middle by default, the open heart of a stone circle or henge. A ley nexus puts its obelisk
	/// there (its centre slot), and a stone in the middle stood inside the obelisk where nobody could see it. Each laid piece
	/// counts as a circle round its pivot that holds its whole footprint; pieces too low to hide the stone (a step, a slab)
	/// are not counted.
	/// </remarks>
	public static class GateStoneSpot
	{
		/// <summary>One piece the stone must keep clear of, in the site's own frame (x right, y ahead), metres.</summary>
		public struct Obstacle
		{
			public Vector2 Centre;
			public float Radius;
		}

		/// <summary>The stone's own radius (the shipped Waypoint.prefab's capsule), metres.</summary>
		public const float StoneRadius = 0.5f;

		/// <summary>Room left between the stone and a piece, so a player can walk round it and see it, metres.</summary>
		public const float Clearance = 0.75f;

		/// <summary>Pieces lower than this hide nothing and do not count, metres.</summary>
		public const float MinimumHeight = 0.5f;

		/// <summary>The first ring searched round the preferred spot, and the step between rings, metres.</summary>
		public const float RingStep = 1.0f;

		/// <summary>Angles tried on each ring, starting behind the site (where a waypoint stands) and alternating either side.</summary>
		public const int AnglesPerRing = 12;

		/// <summary>Whether <paramref name="spot"/> keeps clear of every obstacle.</summary>
		public static bool IsClear(Vector2 spot, IReadOnlyList<Obstacle> obstacles)
		{
			if (obstacles == null)
			{
				return true;
			}
			for (int i = 0; i < obstacles.Count; ++i)
			{
				float keep = obstacles[i].Radius + StoneRadius + Clearance;
				if ((spot - obstacles[i].Centre).sqrMagnitude < keep * keep)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// The spot: <paramref name="preferred"/> when clear, else the first clear spot on rings round the site's middle out to
		/// <paramref name="maxRadius"/>, searched in a fixed order (deterministic). <paramref name="preferred"/> when none is clear.
		/// </summary>
		/// <param name="preferred">The template's spot, in the site's frame.</param>
		/// <param name="obstacles">The laid pieces, in the site's frame.</param>
		/// <param name="maxRadius">How far out to search, metres.</param>
		/// <param name="found">False when nothing was clear and <paramref name="preferred"/> was returned anyway.</param>
		public static Vector2 Choose(Vector2 preferred, IReadOnlyList<Obstacle> obstacles, float maxRadius, out bool found)
		{
			found = true;
			if (IsClear(preferred, obstacles))
			{
				return preferred;
			}
			for (float radius = RingStep; radius <= maxRadius + 0.001f; radius += RingStep)
			{
				for (int k = 0; k < AnglesPerRing; ++k)
				{
					// 0, +1, -1, +2, -2 … steps from straight behind.
					int step = (k + 1) / 2 * ((k & 1) == 1 ? 1 : -1);
					float angle = Mathf.PI + step * (2.0f * Mathf.PI / AnglesPerRing);
					Vector2 spot = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
					if (IsClear(spot, obstacles))
					{
						return spot;
					}
				}
			}
			found = false;
			return preferred;
		}

		/// <summary>
		/// A laid piece as an obstacle in the site's frame, or false when it is too low to hide the stone. The radius holds the
		/// piece's whole footprint round its pivot (the renderers' bounds, scaled).
		/// </summary>
		public static bool TryObstacle(GameObject prefab, Vector3 position, Vector3 scale, Vector3 siteCentre, float siteYaw, out Obstacle obstacle)
		{
			obstacle = default;
			if (prefab == null || !TryFootprint(prefab, out float radius, out float height))
			{
				return false;
			}
			if (height * Mathf.Abs(scale.y) < MinimumHeight)
			{
				return false;
			}
			Vector3 local = Quaternion.Inverse(Quaternion.Euler(0.0f, siteYaw, 0.0f)) * (position - siteCentre);
			obstacle = new Obstacle
			{
				Centre = new Vector2(local.x, local.z),
				Radius = radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)),
			};
			return true;
		}

		private static readonly Dictionary<GameObject, (float radius, float height)> footprints = new Dictionary<GameObject, (float, float)>();

		/// <summary>
		/// A prefab's footprint round its pivot (the farthest corner of any mesh's bounds across the ground) and its height,
		/// unscaled. False when it draws no mesh.
		/// </summary>
		public static bool TryFootprint(GameObject prefab, out float radius, out float height)
		{
			if (footprints.TryGetValue(prefab, out (float radius, float height) cached))
			{
				radius = cached.radius;
				height = cached.height;
				return radius > 0.0f;
			}
			radius = 0.0f;
			float minY = float.MaxValue, maxY = float.MinValue;
			Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
			foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
			{
				Mesh mesh = filter.sharedMesh;
				if (mesh == null)
				{
					continue;
				}
				Matrix4x4 m = toRoot * filter.transform.localToWorldMatrix;
				Bounds b = mesh.bounds;
				for (int corner = 0; corner < 8; ++corner)
				{
					Vector3 p = m.MultiplyPoint3x4(new Vector3(
						(corner & 1) == 0 ? b.min.x : b.max.x,
						(corner & 2) == 0 ? b.min.y : b.max.y,
						(corner & 4) == 0 ? b.min.z : b.max.z));
					radius = Mathf.Max(radius, new Vector2(p.x, p.z).magnitude);
					minY = Mathf.Min(minY, p.y);
					maxY = Mathf.Max(maxY, p.y);
				}
			}
			height = radius > 0.0f ? maxY - minY : 0.0f;
			footprints[prefab] = (radius, height);
			return radius > 0.0f;
		}
	}
}
#endif
