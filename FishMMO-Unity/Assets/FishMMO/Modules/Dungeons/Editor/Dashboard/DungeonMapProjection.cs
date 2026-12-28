#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where a place in a plan is on the map, and back: one floor seen from straight above with north up, or every floor at
	/// once, seen from a corner and pulled apart.
	/// </summary>
	public struct DungeonMapProjection
	{
		private const float Slant = 0.8660254f, Tilt = 0.4f;

		/// <summary>Whether every floor is shown at once.</summary>
		public bool Whole;
		/// <summary>Pixels to a cell.</summary>
		public float Zoom;
		public Vector2 Pan;
		public int SizeZ;
		/// <summary>In the whole view, how far one floor is lifted over the next, in cells on the screen.</summary>
		public float Storey;

		public Vector2 Project(float x, float y, float z)
		{
			float down = SizeZ - z;
			Vector2 at = Whole ? new Vector2((x - down) * Slant, (x + down) * Tilt - y * Storey) : new Vector2(x, down);
			return at * Zoom + Pan;
		}

		public Vector2 Project(Vector3 p) => Project(p.x, p.y, p.z);

		/// <summary>The place on floor <paramref name="level"/> under a point of the map: x is east, y is north, in cells.</summary>
		public Vector2 Unproject(Vector2 point, float level)
		{
			Vector2 at = (point - Pan) / Mathf.Max(Zoom, 1e-4f);
			if (!Whole)
			{
				return new Vector2(at.x, SizeZ - at.y);
			}
			float across = at.x / Slant, along = (at.y + level * Storey) / Tilt;
			return new Vector2((along + across) * 0.5f, SizeZ - (along - across) * 0.5f);
		}

		/// <summary>The zoom and pan that show these floors of a plan in an area, with a margin.</summary>
		public static DungeonMapProjection Fit(DungeonPlan plan, bool whole, IReadOnlyList<int> levels, Vector2 area, float margin)
		{
			var fit = new DungeonMapProjection { Whole = whole, Zoom = 1f, SizeZ = plan.SizeZ };
			float left = 0f;
			if (whole)
			{
				// Floors are pulled as far apart as the area's shape has room for. Their names stand at the left.
				float across = plan.SizeX + plan.SizeZ, deep = across * Tilt;
				left = Mathf.Min(NamesWidth, area.x * 0.2f);
				float tall = across * Slant * area.y / Mathf.Max(area.x - left, 1f);
				fit.Storey = Mathf.Max(3f, Mathf.Clamp((tall - deep) / Mathf.Max(1, levels.Count - 1), deep * 0.55f, deep));
			}
			Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
			foreach (Cell c in plan.AllCells())
			{
				// One floor is framed as the whole dungeon is, so going from floor to floor does not move the map.
				if (plan[c].Use == CellUse.Empty || whole && !Contains(levels, c.Y))
				{
					continue;
				}
				for (int corner = 0; corner < 4; corner++)
				{
					Vector2 p = fit.Project(c.X + (corner & 1), c.Y, c.Z + (corner >> 1));
					low = Vector2.Min(low, p);
					high = Vector2.Max(high, p);
				}
			}
			if (low.x > high.x)
			{
				return fit;
			}
			Vector2 size = high - low, room = Vector2.Max(area - new Vector2(margin * 2f + left, margin * 2f), new Vector2(20f, 20f));
			fit.Zoom = Mathf.Clamp(Mathf.Min(room.x / Mathf.Max(size.x, 1f), room.y / Mathf.Max(size.y, 1f)), MinZoom, 40f);
			fit.Pan = new Vector2(area.x + left, area.y) * 0.5f - (low + high) * 0.5f * fit.Zoom;
			return fit;
		}

		/// <summary>Room kept for the floors' names in the whole view, pixels.</summary>
		public const float NamesWidth = 96f;
		public const float MinZoom = 2f, MaxZoom = 120f;

		/// <summary>The same view nearer or farther, with the place under <paramref name="around"/> kept where it is.</summary>
		public DungeonMapProjection Zoomed(float factor, Vector2 around)
		{
			DungeonMapProjection result = this;
			result.Zoom = Mathf.Clamp(Zoom * factor, MinZoom, MaxZoom);
			result.Pan = around - (around - Pan) * (result.Zoom / Zoom);
			return result;
		}

		private static bool Contains(IReadOnlyList<int> levels, int level)
		{
			for (int i = 0; i < levels.Count; i++)
			{
				if (levels[i] == level)
				{
					return true;
				}
			}
			return false;
		}
	}
}
#endif
