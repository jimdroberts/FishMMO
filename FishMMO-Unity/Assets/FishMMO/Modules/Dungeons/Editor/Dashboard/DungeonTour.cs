#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The whole visit as one line: from the entrance to each key, on to the boss and back, with its length in metres and what
	/// is reached on the way. The map draws it and walks a dot along it.
	/// </summary>
	public sealed class DungeonTour
	{
		/// <summary>How fast a player runs, metres a second.</summary>
		public const float RunSpeed = DungeonPace.Speed;
		/// <summary>How much larger than usual the dungeon is built.</summary>
		private float scale = 1f;

		/// <summary>Something reached on the way.</summary>
		public readonly struct Stop
		{
			/// <summary>Metres from the entrance.</summary>
			public readonly float At;
			/// <summary>What the walker does from here on.</summary>
			public readonly string Words;

			public Stop(float at, string words)
			{
				At = at;
				Words = words;
			}
		}

		/// <summary>
		/// The line in cells: X east, Y floors, Z north; a cell's middle is at its number plus a half, its floor at the number.
		/// Floors raised within a storey count as that storey's, as the map draws them.
		/// </summary>
		public readonly List<Vector3> Points = new List<Vector3>();
		/// <summary>For each point, metres walked from the entrance.</summary>
		public readonly List<float> Distances = new List<float>();
		public readonly List<Stop> Stops = new List<Stop>();
		/// <summary>Metres to the boss, and there and back.</summary>
		public float MetresToBoss { get; private set; }
		public float Metres => Distances.Count == 0 ? 0f : Distances[Distances.Count - 1];
		/// <summary>Minutes of running, without a fight.</summary>
		public float Minutes => Metres / RunSpeed / 60f;

		/// <summary>The visit of a plan, or null when it cannot be made.</summary>
		public static DungeonTour Of(DungeonPlan plan)
		{
			if (plan == null || plan.StartSpace < 0 || plan.BossSpace < 0)
			{
				return null;
			}
			var walk = new DungeonWalk(plan);
			List<Cell> way = walk.Visit(false, out int bossAt);
			if (way == null)
			{
				return null;
			}
			var keyAt = new Dictionary<Cell, int>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Key >= 0)
				{
					keyAt[walk.StandIn(space)] = space.Key;
				}
			}
			var tour = new DungeonTour { scale = DungeonScale.Of(plan.Settings) };
			int keys = keyAt.Count, held = 0;
			tour.Add(Spot(plan, way[0]));
			tour.Stops.Add(new Stop(0f, keys > 0 ? "Looking for a key" : "On the way to the boss"));
			for (int i = 0; i < way.Count; i++)
			{
				if (i > 0)
				{
					tour.Step(plan, way[i - 1], way[i]);
				}
				if (i == bossAt)
				{
					tour.MetresToBoss = tour.Metres;
					tour.Stops.Add(new Stop(tour.Metres, "Boss reached, walking back"));
				}
				else if (i < bossAt && keyAt.TryGetValue(way[i], out int key))
				{
					keyAt.Remove(way[i]);
					held++;
					tour.Stops.Add(new Stop(tour.Metres, held < keys ? $"Key {key + 1} found, looking for the next" : $"Key {key + 1} found, on the way to the boss"));
				}
			}
			return tour;
		}

		/// <summary>The middle of a cell's floor, in cells.</summary>
		public static Vector3 Middle(Cell c) => new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f);

		/// <summary>Where one stands in a cell, in cells: its middle, or beside the wall that takes its corner off.</summary>
		private static Vector3 Spot(DungeonPlan plan, Cell c)
		{
			Vector3 at = plan.Stand(c);
			return new Vector3(at.x / DungeonPlan.CellSize, c.Y, at.z / DungeonPlan.CellSize);
		}

		private void Step(DungeonPlan plan, Cell a, Cell b)
		{
			if (a.Y != b.Y && Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Z - b.Z) == 1)
			{
				// A short flight that ends a storey up: it lies in the lower cell, and its top is the side between the two.
				Vector3 side = (Middle(a) + Middle(b)) * 0.5f;
				side.y = Mathf.Max(a.Y, b.Y);
				Add(side);
			}
			else if (a.Y != b.Y)
			{
				// A flight: level to its first step, up or down its two cells, level again.
				Vector3 from = Middle(a), to = Middle(b);
				Vector3 along = new Vector3(to.x - from.x, 0f, to.z - from.z).normalized;
				Add(from + along * 0.5f);
				Add(to - along * 0.5f);
			}
			Add(Spot(plan, b));
		}

		private void Add(Vector3 point)
		{
			float at = 0f;
			if (Points.Count > 0)
			{
				Vector3 step = point - Points[Points.Count - 1];
				step.x *= DungeonPlan.CellSize;
				step.y *= DungeonPlan.StoreyHeight;
				step.z *= DungeonPlan.CellSize;
				at = Metres + step.magnitude * scale;
			}
			Points.Add(point);
			Distances.Add(at);
		}

		/// <summary>Where the walker is after so many metres.</summary>
		public Vector3 At(float metres)
		{
			int i = Segment(metres);
			if (i >= Points.Count - 1)
			{
				return Points[Points.Count - 1];
			}
			float length = Distances[i + 1] - Distances[i];
			return length <= 0f ? Points[i] : Vector3.Lerp(Points[i], Points[i + 1], (metres - Distances[i]) / length);
		}

		/// <summary>The last point at or before so many metres.</summary>
		public int Segment(float metres)
		{
			int low = 0, high = Points.Count - 1;
			while (low < high)
			{
				int middle = (low + high + 1) / 2;
				if (Distances[middle] <= metres)
				{
					low = middle;
				}
				else
				{
					high = middle - 1;
				}
			}
			return low;
		}

		/// <summary>What the walker is doing after so many metres.</summary>
		public string WordsAt(float metres)
		{
			string words = string.Empty;
			foreach (Stop stop in Stops)
			{
				if (stop.At <= metres + 0.01f)
				{
					words = stop.Words;
				}
			}
			return words;
		}
	}
}
#endif
