#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a person wants to know about a plan at a glance: whether it can be played, and its numbers.</summary>
	public sealed class DungeonFacts
	{
		public readonly DungeonReport Report;
		/// <summary>The visit, or null when it cannot be made.</summary>
		public readonly DungeonTour Tour;
		public readonly int Rooms, Floors, Locks, Secrets, Holes, Views, Traps, Stairs, OneWays, Lifts;

		public DungeonFacts(DungeonPlan plan)
		{
			Report = DungeonValidator.Check(plan);
			Tour = DungeonTour.Of(plan);
			Rooms = Report.Rooms;
			Floors = Report.FloorsUsed;
			Stairs = plan.Stairs.Count;
			Holes = plan.Holes.Count;
			Views = plan.Vistas.Count;
			Traps = plan.Traps.Count;
			Lifts = DungeonLifts.Of(plan).Count;
			foreach (DungeonSpace space in plan.Spaces)
			{
				Secrets += space.IsRoom && space.Role == RoomRole.Secret ? 1 : 0;
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				Locks += door.Kind == EdgeKind.Locked ? 1 : 0;
				OneWays += door.Kind == EdgeKind.OneWay ? 1 : 0;
			}
		}

		public bool Ok => Report.Ok && Tour != null;

		/// <summary>The line under the map.</summary>
		public string ResultWords => Ok
			? "Checked: can be walked from the entrance to the boss and back"
			: Report.Errors.Count > 0 ? string.Join("\n", Report.Errors) : "There is no way to the boss and back.";

		/// <summary>The numbers, each with its name.</summary>
		public IEnumerable<(string number, string name)> Numbers()
		{
			yield return (Rooms.ToString(), Plural(Rooms, "room"));
			yield return (Floors.ToString(), Plural(Floors, "floor"));
			yield return (Locks.ToString(), Plural(Locks, "lock"));
			yield return (Secrets.ToString(), Plural(Secrets, "secret"));
			yield return (Holes.ToString(), Plural(Holes, "hole"));
			yield return (Views.ToString(), Plural(Views, "view"));
			yield return (Traps.ToString(), Plural(Traps, "trap"));
			if (Lifts > 0)
			{
				yield return (Lifts.ToString(), Plural(Lifts, "lift"));
			}
			if (Tour != null)
			{
				yield return ($"{Metres(Tour.Metres)} m", "there and back");
				yield return (MinutesWords(Tour.Minutes), "running, no fights");
			}
		}

		/// <summary>A length to the nearest ten metres: more would pretend to know the way exactly.</summary>
		public static string Metres(float metres) => (Mathf.RoundToInt(metres / 10f) * 10).ToString();

		public static string MinutesWords(float minutes)
		{
			int halves = Mathf.Max(1, Mathf.RoundToInt(minutes * 2f));
			return halves == 1 ? "½ min" : halves % 2 == 0 ? $"{halves / 2} min" : $"{halves / 2}½ min";
		}

		public static string Plural(int count, string word) => count == 1 ? word : word + "s";

		/// <summary>
		/// What a floor is called: by how far it is over or under the entrance's, as in a building.
		/// </summary>
		public static string FloorName(DungeonPlan plan, int level)
		{
			int up = level - plan.Spaces[plan.StartSpace].Level;
			return up == 0 ? "Entrance floor" : up > 0 ? $"Floor +{up}" : $"Floor {up}";
		}

		/// <summary>The same inside a sentence.</summary>
		public static string FloorWords(DungeonPlan plan, int level)
		{
			int up = level - plan.Spaces[plan.StartSpace].Level;
			return up == 0 ? "the entrance floor" : up > 0 ? $"floor +{up}" : $"floor {up}";
		}

		/// <summary>The floors that have something to stand on, highest first.</summary>
		public static List<int> Levels(DungeonPlan plan)
		{
			var used = new bool[plan.SizeY];
			foreach (DungeonSpace space in plan.Spaces)
			{
				foreach (Cell c in space.Floors)
				{
					used[c.Y] = true;
				}
			}
			var levels = new List<int>();
			for (int y = plan.SizeY - 1; y >= 0; y--)
			{
				if (used[y])
				{
					levels.Add(y);
				}
			}
			return levels;
		}
	}
}
#endif
