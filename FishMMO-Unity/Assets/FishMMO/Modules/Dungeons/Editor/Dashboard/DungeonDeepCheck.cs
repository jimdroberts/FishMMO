#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Tries one design's settings with many seeds, a few at a time so the editor never stops, and says how they came out:
	/// whether every one can be played, how long they are, and which wishes there is often no room for.
	/// </summary>
	public sealed class DungeonDeepCheck
	{
		/// <summary>How many seeds a check tries.</summary>
		public const int Count = 100;

		private readonly DungeonSettings settings;
		private readonly ulong seed;
		private readonly Func<DungeonPlan, string> refusal;
		private readonly Dictionary<string, int> unmet = new Dictionary<string, int>();
		private float shortest = float.MaxValue, longest;
		private int fewestRooms = int.MaxValue, mostRooms;

		public int Total { get; }
		public int Done { get; private set; }
		public int Failed { get; private set; }
		public string FirstProblem { get; private set; }
		public bool Finished => Done >= Total;
		public float Progress => (float)Done / Total;

		/// <param name="settings">The settings; a design with no views asks for none.</param>
		/// <param name="seed">Where to start: this one is tried first, then the numbers after it.</param>
		/// <param name="refusal">Lays a plan's real pieces and says why it must not be built, or null; left out, only the plans are walked.</param>
		public DungeonDeepCheck(DungeonSettings settings, long seed, int total = Count, Func<DungeonPlan, string> refusal = null)
		{
			this.refusal = refusal;
			this.settings = settings.Clone();
			this.seed = unchecked((ulong)seed);
			Total = Math.Max(1, total);
		}

		/// <summary>Tries seeds until so many milliseconds have gone, one at least.</summary>
		public void Step(double milliseconds)
		{
			Stopwatch watch = Stopwatch.StartNew();
			while (!Finished)
			{
				Try(unchecked(seed + (ulong)Done));
				Done++;
				if (watch.Elapsed.TotalMilliseconds >= milliseconds)
				{
					return;
				}
			}
		}

		private void Try(ulong number)
		{
			DungeonPlan plan;
			try
			{
				// The generator checks each dungeon before it gives it, and throws when it finds none that can be played.
				plan = DungeonGenerator.Generate(settings, number);
			}
			catch (Exception e)
			{
				Failed++;
				FirstProblem ??= e.Message;
				return;
			}
			DungeonTour tour = DungeonTour.Of(plan);
			if (tour == null)
			{
				Failed++;
				FirstProblem ??= $"Seed {unchecked((long)number)}: there is no way to the boss and back.";
				return;
			}
			string refused;
			try
			{
				refused = refusal?.Invoke(plan);
			}
			catch (Exception e)
			{
				refused = e.Message;
			}
			if (refused != null)
			{
				Failed++;
				FirstProblem ??= $"Seed {unchecked((long)number)}: {refused}";
				return;
			}
			shortest = Mathf.Min(shortest, tour.Minutes);
			longest = Mathf.Max(longest, tour.Minutes);
			int rooms = 0;
			foreach (DungeonSpace space in plan.Spaces)
			{
				rooms += space.IsRoom ? 1 : 0;
			}
			fewestRooms = Math.Min(fewestRooms, rooms);
			mostRooms = Math.Max(mostRooms, rooms);
			foreach (string note in plan.Notes)
			{
				string wish = Regex.Replace(note, @"^\d+ of (?=\d+ )", "0 of ");
				unmet.TryGetValue(wish, out int times);
				unmet[wish] = times + 1;
			}
		}

		/// <summary>A note without its numbers, so the same wish counts as one.</summary>
		public static string Wish(string note) => Regex.Replace(note, @"^\d+ of \d+ ", string.Empty);

		public bool Ok => Failed == 0;

		/// <summary>How it came out, in one or two lines.</summary>
		public string Words()
		{
			if (Done == 0)
			{
				return "Nothing was checked.";
			}
			if (Failed > 0)
			{
				return $"{Failed} of {Done} dungeons with these settings could not be made. Ask for fewer rooms or more floors.\n{FirstProblem}";
			}
			string length = DungeonFacts.MinutesWords(shortest) == DungeonFacts.MinutesWords(longest)
				? $"about {DungeonFacts.MinutesWords(longest)}"
				: $"{DungeonFacts.MinutesWords(shortest)} to {DungeonFacts.MinutesWords(longest)}";
			string rooms = fewestRooms == mostRooms ? mostRooms.ToString() : $"{fewestRooms} to {mostRooms}";
			return $"All {Done} dungeons {(refusal != null ? "laid out piece by piece" : "tried")} with these settings can be walked to the boss and back: {rooms} rooms, {length} of running.";
		}

		/// <summary>Wishes there was no room for in one dungeon of twenty or more, most often first.</summary>
		public List<string> Unmet()
		{
			var list = new List<KeyValuePair<string, int>>(unmet);
			list.Sort((a, b) => b.Value.CompareTo(a.Value));
			var words = new List<string>();
			foreach (KeyValuePair<string, int> wish in list)
			{
				if (wish.Value * 20 < Done)
				{
					break;
				}
				string wanted = Wish(wish.Key);
				words.Add(wanted != wish.Key ? $"In {wish.Value} of {Done}, not all {wanted}" : $"In {wish.Value} of {Done}: {DungeonKitBook.Plain(wish.Key)}");
			}
			return words;
		}
	}
}
#endif
