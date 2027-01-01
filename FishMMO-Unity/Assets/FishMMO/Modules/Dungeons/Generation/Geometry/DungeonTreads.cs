using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where the steps of a flight are drawn. A flight is solid as a slope through the middle of its steps, and every one of
	/// them ends at a whole number of rises over the floor it begins on, so the slope's height alone says which step is there.
	/// </summary>
	public static class DungeonTreads
	{
		private const float Rise = DungeonPlan.StoreyHeight / DungeonMesher.StepsPerFlight;

		/// <summary>From this scale up a flight has the great steps of those who live there.</summary>
		private const float GreatSteps = 1.401f;

		/// <summary>The step at a point of a flight's slope.</summary>
		/// <param name="point">In the plan's metres.</param>
		/// <param name="normal">Which way the ground faces there: on level ground and on walls there are no steps.</param>
		/// <param name="tread">The step's height, in the plan's metres.</param>
		/// <param name="nose">The height of the line over the steps' front edges.</param>
		public static bool TryAt(DungeonPlan plan, Vector3 point, Vector3 normal, float scale, out float tread, out float nose)
		{
			tread = nose = point.y;
			if (plan == null || scale > GreatSteps || normal.y > 0.985f || normal.y < 0.68f)
			{
				return false;
			}
			const float hair = 0.01f;
			var c = new Cell(Mathf.FloorToInt(point.x / DungeonPlan.CellSize), Mathf.FloorToInt((point.y - hair) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(point.z / DungeonPlan.CellSize));
			CellState s = plan[c];
			float foot, top;
			if (s.Use == CellUse.Stair)
			{
				foot = c.Y * DungeonPlan.StoreyHeight;
				top = foot + DungeonPlan.StoreyHeight;
			}
			// A short flight hacked in rock or laid in open ground is drawn all but as the slope it is.
			else if (s.Use == CellUse.Step && plan.FormAt(c) == SpaceForm.Built)
			{
				foot = (c.Y + s.Rise * 0.25f) * DungeonPlan.StoreyHeight;
				top = foot + s.Climb * 0.25f * DungeonPlan.StoreyHeight;
			}
			else
			{
				return false;
			}
			float over = point.y - foot;
			tread = Mathf.Min(top, foot + Mathf.Max(0f, Mathf.Ceil((over - Rise * 0.5f) / Rise - 0.001f)) * Rise);
			nose = Mathf.Min(top, point.y + Rise * 0.5f);
			return true;
		}
	}
}
