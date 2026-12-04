#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// The closed loop a settlement's mounted perimeter patrol rides: a ring of points just outside the settlement's edge, each
	/// stood on the ground by a probe that refuses water, steep ground and blocked spots.
	/// </summary>
	/// <remarks>
	/// <para><b>Pure.</b> The geometry is here and the world is behind <c>probe</c> (x, z → a standing point, or null where
	/// nothing may stand), so the rules are tested without a scene and the cut and the maintenance tool draw the same loop
	/// from the same ground.</para>
	/// <para><b>The ring.</b> Toward each bearing the settlement reaches its outline (<see cref="PointOfInterestOutline"/>,
	/// a circle of its radius when it has none); the loop runs <see cref="EdgeScale"/> of that plus
	/// <see cref="EdgeMarginMetres"/> out, so it hugs a long town as closely as a round one. One point every
	/// <see cref="SpacingMetres"/> round its mean circumference, never fewer than <see cref="MinPoints"/> (a small village
	/// still gets a loop, not a line) nor more than <see cref="MaxPoints"/> (a capital's loop stays cheap to walk).</para>
	/// <para><b>Nudged, then skipped.</b> A point the probe refuses is tried a little further out first (outward keeps it
	/// clear of the town), then a little round either way; one with no standing spot is dropped and the loop closes over the
	/// gap. Fewer than <see cref="MinUsablePoints"/> left is no loop at all: the caller places no patrol and says so.</para>
	/// </remarks>
	public static class PerimeterPatrolRoute
	{
		/// <summary>How far out the loop runs, as a share of the settlement's reach toward each bearing.</summary>
		public const float EdgeScale = 1.15f;

		/// <summary>Metres added past the scaled reach, so even a tiny hamlet's loop stands clear of its walls.</summary>
		public const float EdgeMarginMetres = 5.0f;

		/// <summary>The spacing aimed for between neighbouring points, metres.</summary>
		public const float SpacingMetres = 25.0f;

		/// <summary>The fewest points a loop is drawn with.</summary>
		public const int MinPoints = 8;

		/// <summary>The most points a loop is drawn with.</summary>
		public const int MaxPoints = 16;

		/// <summary>A loop with fewer standing points than this is no loop: no patrol is placed.</summary>
		public const int MinUsablePoints = 4;

		/// <summary>Two neighbouring points closer than this (after nudging) are one: the later is dropped.</summary>
		public const float MergeMetres = 4.0f;

		/// <summary>Metres further out a refused point is tried, in order.</summary>
		private static readonly float[] OutwardNudges = { 0.0f, 3.0f, 6.0f, 10.0f, 15.0f };

		/// <summary>Shares of the step between points a refused point is turned either way, in order.</summary>
		private static readonly float[] TurnNudges = { 0.25f, -0.25f, 0.4f, -0.4f };

		/// <summary>
		/// The loop's radius toward a bearing (radians, 0 north, π/2 east) from the settlement's anchor: its reach that way
		/// scaled by <see cref="EdgeScale"/>, plus <see cref="EdgeMarginMetres"/>.
		/// </summary>
		public static float RingRadius(float[] outline, float radius, float bearing)
		{
			float reach = PointOfInterestOutline.Reach(outline, Mathf.Max(0.0f, radius), Mathf.Sin(bearing), Mathf.Cos(bearing));
			return reach * EdgeScale + EdgeMarginMetres;
		}

		/// <summary>How many points a loop round a footprint is drawn with: one per <see cref="SpacingMetres"/> of its mean circumference, clamped.</summary>
		public static int PointCount(float[] outline, float radius)
		{
			const int samples = 32;
			float sum = 0.0f;
			for (int i = 0; i < samples; i++)
			{
				sum += RingRadius(outline, radius, i * (2.0f * Mathf.PI / samples));
			}
			float circumference = 2.0f * Mathf.PI * (sum / samples);
			return Mathf.Clamp(Mathf.RoundToInt(circumference / SpacingMetres), MinPoints, MaxPoints);
		}

		/// <summary>
		/// The loop's candidate points on the plane (x east, y north), clockwise from north, before the ground is asked.
		/// </summary>
		public static List<Vector2> Candidates(Vector2 centre, float[] outline, float radius)
		{
			int count = PointCount(outline, radius);
			var points = new List<Vector2>(count);
			for (int k = 0; k < count; k++)
			{
				float bearing = k * (2.0f * Mathf.PI / count);
				float r = RingRadius(outline, radius, bearing);
				points.Add(centre + new Vector2(Mathf.Sin(bearing), Mathf.Cos(bearing)) * r);
			}
			return points;
		}

		/// <summary>
		/// The loop, in world space: each candidate stood on the ground by <paramref name="probe"/>, nudged where it is refused
		/// and dropped where nothing nearby stands (see remarks). Empty when fewer than <see cref="MinUsablePoints"/> stand.
		/// </summary>
		/// <param name="centre">The settlement's anchor on the plane (x east, y north).</param>
		/// <param name="outline">Its footprint's outline (<see cref="PointOfInterestOutline"/>); null or empty for a circle.</param>
		/// <param name="radius">Its bounding radius, metres.</param>
		/// <param name="probe">The standing point at (x, z), or null where nothing may stand.</param>
		/// <param name="dropped">How many candidates had no standing spot.</param>
		public static List<Vector3> Build(Vector2 centre, float[] outline, float radius, Func<float, float, Vector3?> probe, out int dropped)
		{
			dropped = 0;
			var route = new List<Vector3>();
			if (probe == null)
			{
				return route;
			}
			int count = PointCount(outline, radius);
			float step = 2.0f * Mathf.PI / count;
			for (int k = 0; k < count; k++)
			{
				float bearing = k * step;
				if (TryStand(centre, outline, radius, bearing, step, probe, out Vector3 at))
				{
					if (route.Count > 0 && Flat(route[route.Count - 1], at) < MergeMetres)
					{
						continue;
					}
					route.Add(at);
				}
				else
				{
					dropped++;
				}
			}
			// The loop closes from the last point back to the first: one that nudged onto the first is the same spot.
			if (route.Count > 1 && Flat(route[route.Count - 1], route[0]) < MergeMetres)
			{
				route.RemoveAt(route.Count - 1);
			}
			if (route.Count < MinUsablePoints)
			{
				route.Clear();
			}
			return route;
		}

		/// <summary>The first standing spot for one bearing: straight out first, then turned a little either way.</summary>
		private static bool TryStand(Vector2 centre, float[] outline, float radius, float bearing, float step, Func<float, float, Vector3?> probe, out Vector3 at)
		{
			if (TryOutward(centre, outline, radius, bearing, probe, out at))
			{
				return true;
			}
			foreach (float turn in TurnNudges)
			{
				if (TryOutward(centre, outline, radius, bearing + turn * step, probe, out at))
				{
					return true;
				}
			}
			return false;
		}

		private static bool TryOutward(Vector2 centre, float[] outline, float radius, float bearing, Func<float, float, Vector3?> probe, out Vector3 at)
		{
			float r = RingRadius(outline, radius, bearing);
			var direction = new Vector2(Mathf.Sin(bearing), Mathf.Cos(bearing));
			foreach (float outward in OutwardNudges)
			{
				Vector2 p = centre + direction * (r + outward);
				Vector3? stood = probe(p.x, p.y);
				if (stood.HasValue)
				{
					at = stood.Value;
					return true;
				}
			}
			at = default;
			return false;
		}

		private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
	}
}
#endif
