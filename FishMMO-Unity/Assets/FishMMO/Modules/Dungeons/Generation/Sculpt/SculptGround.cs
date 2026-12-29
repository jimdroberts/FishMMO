using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where the rock and the ground of a plan's sculpted cells are, for whatever is put into them: how far in from a wall its
	/// face is, how high the ground lies under a box, and how much rock is in the way there. A wall of pieces is where its cell
	/// ends; rock is not.
	/// </summary>
	/// <remarks>All it answers is whole sixty-fourths of a metre, the same on every machine.</remarks>
	public sealed class SculptGround
	{
		/// <summary>How far a piece goes into the rock behind it, so that no gap shows where the rock is uneven.</summary>
		private const float Into = 0.06f;
		/// <summary>How far over its cell's floor and under it something stands at most: any lower, and it would count as in the storey below.</summary>
		private const float Uneven = 0.2f, Lower = 0.08f;

		private readonly DungeonPlan plan;
		private readonly IDungeonSculptLooks looks;
		private readonly Dictionary<(int space, int kit), SculptField> fields = new Dictionary<(int, int), SculptField>();

		public SculptGround(DungeonPlan plan, IDungeonSculptLooks looks)
		{
			this.plan = plan;
			this.looks = looks;
		}

		private SculptField Of(Cell c)
		{
			CellState s = plan[c];
			int kit = plan.KitAt(c);
			if (s.Use == CellUse.Empty || looks.Sculpts == null || kit < 0 || kit >= looks.Sculpts.Count || !DungeonSculpt.Covers(plan, c, looks.Sculpted(kit)))
			{
				return null;
			}
			if (!fields.TryGetValue((s.Space, kit), out SculptField field))
			{
				fields.Add((s.Space, kit), field = DungeonSculpt.Field(plan, s.Space, kit, looks.Sculpts[kit]));
			}
			return field != null && field.Owns(c) ? field : null;
		}

		public bool Covers(Cell c) => Of(c) != null;

		/// <summary>How far in from a cell's side something of a width and height stands or hangs, its middle <paramref name="along"/> to the right of the side's when looking out.</summary>
		public float Face(Cell c, int side, float along, float width, float low, float high)
		{
			SculptField field = Of(c);
			float depth = 0f;
			for (int i = -1; i <= 1; i++)
			{
				float at = Mathf.Clamp(along + i * width * 0.42f, -DungeonPlan.CellSize * 0.5f + 0.02f, DungeonPlan.CellSize * 0.5f - 0.02f);
				depth = Mathf.Max(depth, Mathf.Max(field.WallAt(c, side, at, low), field.WallAt(c, side, at, high)));
			}
			return Mathf.Max(0.06f, depth - Into);
		}

		/// <summary>How far over its cell's floor a box on it stands: on the lowest ground under it, so that no foot of it hangs in the air.</summary>
		public float Settle(Cell c, Vector3 at, float hx, float hz) => Mathf.Clamp(Under(c, at, hx, hz, false), -Lower, Uneven);

		/// <summary>
		/// How far over its cell's floor a body is put down: on the ground under it, never in it. Its foot is round: ground to the
		/// side of its middle lifts it only by as much as it is higher than the foot is there.
		/// </summary>
		public float Over(Cell c, Vector3 at, float round)
		{
			float under = Under(c, at, 0f, 0f, true), found = Mathf.Max(0f, under);
			for (int i = 0; i < Rings.Length; i++)
			{
				(float far, float foot) = Rings[i];
				for (int k = 0; k < 4; k++)
				{
					// Four to a ring, those of the second between those of the first.
					float x = (k & 1) == 0 ? far : -far, z = k >> 1 == 0 ? far : -far;
					Vector3 to = (i & 1) == 0 ? new Vector3(x, 0f, z) * (round * 0.70710678f) : new Vector3(k < 2 ? x : 0f, 0f, k < 2 ? 0f : (k == 2 ? far : -far)) * round;
					float beside = Under(c, at + to, 0f, 0f, true);
					// What rises that steeply is a wall: it pushes a body aside and does not carry it.
					if (beside - under <= far * round * Steepest)
					{
						found = Mathf.Max(found, beside - foot * round);
					}
				}
			}
			return Mathf.Clamp(Mathf.Ceil(found * 64f) / 64f, 0f, 0.5f);
		}

		/// <summary>How much ground one can stand on rises at most to the metre (60 degrees).</summary>
		private const float Steepest = 1.7320508f;

		/// <summary>How far from its middle, and how far over its lowest point, a round foot is, both for one as wide as 1.</summary>
		private static readonly (float far, float foot)[] Rings = { (0.4f, 0.0834849f), (0.6f, 0.2f), (0.8f, 0.4f), (0.95f, 0.6877501f) };

		/// <summary>The most ground over a cell's floor a body is put down on; what is higher is rock that came in from a wall.</summary>
		private const float Standing = 0.35f;

		/// <summary>
		/// The place nearest to one on a cell's floor that no rock is in the way of, under its middle or round it: in from it
		/// towards the cell's middle first, then anywhere in the cell. A body put down in rock falls through it, and one put down
		/// at a wall's foot stands on the slope beside it, over a floor that is much lower.
		/// </summary>
		public Vector3 Free(Cell c, Vector3 at, float round)
		{
			float least = Highest(c, at, round);
			if (least <= Standing)
			{
				return at;
			}
			Vector3 best = at, middle = DungeonPlan.World(c);
			for (int i = 1; i <= 4; i++)
			{
				var to = new Vector3(at.x + (middle.x - at.x) * i * 0.25f, at.y, at.z + (middle.z - at.z) * i * 0.25f);
				float over = Highest(c, to, round);
				if (over <= Standing)
				{
					return to;
				}
				if (over < least)
				{
					least = over;
					best = to;
				}
			}
			float near = float.MaxValue;
			for (int z = -2; z <= 2; z++)
			{
				for (int x = -2; x <= 2; x++)
				{
					var to = new Vector3(middle.x + x * 0.875f, at.y, middle.z + z * 0.875f);
					float over = Highest(c, to, round), far = (to.x - at.x) * (to.x - at.x) + (to.z - at.z) * (to.z - at.z);
					if (over <= Standing ? far < near : near == float.MaxValue && over < least)
					{
						near = over <= Standing ? far : near;
						least = Mathf.Min(least, over);
						best = to;
					}
				}
			}
			return best;
		}

		/// <summary>The highest ground under a round foot and beside it, over its cell's floor.</summary>
		private float Highest(Cell c, Vector3 at, float round)
		{
			float found = Under(c, at, 0f, 0f, true), across = round * 0.70710678f;
			for (int z = -1; z <= 1; z++)
			{
				for (int x = -1; x <= 1; x++)
				{
					if (x != 0 || z != 0)
					{
						float far = x == 0 || z == 0 ? round : across;
						found = Mathf.Max(found, Under(c, at + new Vector3(x * far, 0f, z * far), 0f, 0f, true));
					}
				}
			}
			return found;
		}

		/// <summary>How deep a box on a cell's floor is in the rock at its worst corner.</summary>
		public float Buried(Cell c, Vector3 at, float hx, float hz) => Under(c, at, hx, hz, true);

		private float Under(Cell c, Vector3 at, float hx, float hz, bool most)
		{
			float found = most ? float.MinValue : float.MaxValue;
			for (int i = hx > 0f || hz > 0f ? 0 : 4; i < 5; i++)
			{
				float x = i == 4 ? at.x : at.x + ((i & 1) == 0 ? -hx : hx) * 0.85f, z = i == 4 ? at.z : at.z + (i >> 1 == 0 ? -hz : hz) * 0.85f;
				var under = new Cell(Mathf.FloorToInt(x / DungeonPlan.CellSize), c.Y, Mathf.FloorToInt(z / DungeonPlan.CellSize));
				SculptField field = Of(under);
				if (field == null || plan[under].Use != CellUse.Floor)
				{
					continue;
				}
				float over = field.FloorAt(under, x, z) - under.Y * DungeonPlan.StoreyHeight - plan[c].Rise * DungeonPlan.Quarter;
				found = most ? Math.Max(found, over) : Math.Min(found, over);
			}
			return found == float.MinValue || found == float.MaxValue ? 0f : found;
		}
	}
}
