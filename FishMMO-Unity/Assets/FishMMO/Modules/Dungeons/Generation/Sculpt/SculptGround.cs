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

		/// <summary>How far over its cell's floor a body is put down: over the highest ground under it, never in it.</summary>
		public float Over(Cell c, Vector3 at, float round) => Mathf.Clamp(Under(c, at, round, round, true), 0f, 0.5f);

		/// <summary>How deep a box on a cell's floor is in the rock at its worst corner.</summary>
		public float Buried(Cell c, Vector3 at, float hx, float hz) => Under(c, at, hx, hz, true);

		private float Under(Cell c, Vector3 at, float hx, float hz, bool most)
		{
			float found = most ? float.MinValue : float.MaxValue;
			for (int i = 0; i < 5; i++)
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
