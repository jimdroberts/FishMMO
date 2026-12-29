using System;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Measures the ground a structure would stand on.
	/// </summary>
	public static class PlotGround
	{
		/// <summary>The furthest two measured points of a footprint may be apart, in metres.</summary>
		public const float SampleSpacing = 2.5f;

		/// <summary>How far above and below the plot's volume ground is looked for, in metres.</summary>
		private const float ProbeMargin = 1f;

		/// <summary>What one probe can hit at once: everything stacked over one point of a plot.</summary>
		private static readonly RaycastHit[] hits = new RaycastHit[32];

		private static int groundMask;

		/// <summary>The layers that count as ground: what players walk on, and never a player.</summary>
		public static int GroundMask
		{
			get
			{
				if (groundMask == 0)
				{
					groundMask = LayerMask.GetMask("Default", "Ground") & ~LayerMask.GetMask("Player");
				}
				return groundMask;
			}
		}

		/// <summary>
		/// Finds the lowest and the highest ground under a footprint, probed at its corners, along its edges and across its
		/// middle no more than <see cref="SampleSpacing"/> apart.
		/// </summary>
		/// <param name="physics">The physics scene of the copy of the scene the plot is in: copies are stacked.</param>
		/// <param name="footprint">The structure's volume; only its extent over the ground is used.</param>
		/// <param name="plot">The plot's volume, which says how high and how low ground may be.</param>
		/// <param name="lowest">The lowest ground found.</param>
		/// <param name="highest">The highest ground found.</param>
		/// <returns>False when any point has no ground within the plot's height.</returns>
		public static bool TryMeasure(PhysicsScene physics, Bounds footprint, Bounds plot, out float lowest, out float highest)
		{
			lowest = float.PositiveInfinity;
			highest = float.NegativeInfinity;

			int across = Mathf.Max(1, Mathf.CeilToInt(footprint.size.x / SampleSpacing));
			int along = Mathf.Max(1, Mathf.CeilToInt(footprint.size.z / SampleSpacing));
			for (int x = 0; x <= across; x++)
			{
				for (int z = 0; z <= along; z++)
				{
					var point = new Vector3(
						Mathf.Lerp(footprint.min.x, footprint.max.x, x / (float)across),
						plot.max.y,
						Mathf.Lerp(footprint.min.z, footprint.max.z, z / (float)along));
					if (!TryFindGround(physics, point, plot, out float height))
					{
						return false;
					}
					lowest = Mathf.Min(lowest, height);
					highest = Mathf.Max(highest, height);
				}
			}
			return true;
		}

		/// <summary>
		/// The highest ground under one point of a plot. Deed posts and anything alive are looked through.
		/// </summary>
		/// <param name="physics">The physics scene of the plot's copy of the scene.</param>
		/// <param name="point">The point; its own height does not matter.</param>
		/// <param name="plot">The plot's volume.</param>
		/// <param name="height">The ground's height.</param>
		/// <param name="top">Where to look down from, or nothing for just above the plot. Lower to look under a roof's edge.</param>
		public static bool TryFindGround(PhysicsScene physics, Vector3 point, Bounds plot, out float height, float? top = null)
		{
			height = 0f;
			var from = new Vector3(point.x, top ?? plot.max.y + ProbeMargin, point.z);
			float reach = from.y - plot.min.y + ProbeMargin;
			int count = physics.Raycast(from, Vector3.down, hits, reach, GroundMask, QueryTriggerInteraction.Ignore);
			bool found = false;
			for (int i = 0; i < count; i++)
			{
				if (IsGround(hits[i].collider) && (!found || hits[i].point.y > height))
				{
					height = hits[i].point.y;
					found = true;
				}
			}
			Array.Clear(hits, 0, count);
			return found;
		}

		/// <summary>
		/// False for a deed post and for anything alive. Whoever stands on the plot is moved out of a new structure's way, so
		/// they must not make its ground uneven.
		/// </summary>
		private static bool IsGround(Collider collider)
		{
			return collider != null &&
				   collider.GetComponentInParent<PlotFoundation>() == null &&
				   collider.GetComponentInParent<ICharacter>() == null;
		}
	}
}
