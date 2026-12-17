using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// Tells the player how their standings moved: a toast with the most important part as the fight ends, and a system line in
	/// chat with the rest, which stays to be read later.
	/// </summary>
	public static class StandingsNotice
	{
		/// <summary>How many changes the toast names.</summary>
		public const int ToastShifts = 3;

		/// <summary>How many changes the chat line names.</summary>
		public const int ChatShifts = 10;

		/// <summary>How many factions that changed sides a line names.</summary>
		public const int NamedCrossings = 3;

		/// <summary>Shows a report; an empty one shows nothing.</summary>
		public static void Show(StandingsReport report)
		{
			if (report == null || report.IsEmpty)
			{
				return;
			}
			bool toasted = UIManager.TryGetTK(ChatWindow.ToastPanelName, out UITKToast toast);
			if (toasted)
			{
				// A null line (only sides changed) shows nothing.
				toast.Show(ShiftLine(report, ToastShifts), ToastSeverity.Info);
			}
			// Without a chat window a system line is shown as a toast itself: not twice.
			bool chat = ChatWindow.Current != null || !toasted;
			if (chat)
			{
				ChatWindow.ShowSystem(ShiftLine(report, ChatShifts));
			}
			foreach (FactionAllianceLevel level in new[] { FactionAllianceLevel.Enemy, FactionAllianceLevel.Neutral, FactionAllianceLevel.Ally })
			{
				string line = CrossingLine(report, level);
				if (line == null)
				{
					continue;
				}
				if (toasted)
				{
					toast.Show(line, level == FactionAllianceLevel.Enemy ? ToastSeverity.Warning
						: level == FactionAllianceLevel.Ally ? ToastSeverity.Success : ToastSeverity.Info);
				}
				if (chat)
				{
					ChatWindow.ShowSystem(line);
				}
			}
		}

		/// <summary>"Standing changed: Goblin Warrens -40, Realms of Men +25, and 4 more." Null when nothing moved.</summary>
		public static string ShiftLine(StandingsReport report, int most)
		{
			if (report.Shifts.Count == 0)
			{
				return null;
			}
			var line = new StringBuilder("Standing changed: ");
			int named = Math.Min(most, report.Shifts.Count);
			for (int i = 0; i < named; i++)
			{
				StandingShift shift = report.Shifts[i];
				// A plain hyphen: the browser's font has no minus sign.
				line.Append(i > 0 ? ", " : "").Append(shift.Name).Append(shift.Change > 0 ? " +" : " ").Append(shift.Change);
			}
			return Finish(line, report.Shifts.Count - named);
		}

		/// <summary>"Now hostile to you: Goblin, Hobgoblin, Kobold, and 2 more." Null when no faction became that.</summary>
		public static string CrossingLine(StandingsReport report, FactionAllianceLevel level)
		{
			var names = new List<string>();
			foreach (StandingCrossing crossing in report.Crossings)
			{
				if (crossing.Level == level && crossing.Faction != null)
				{
					names.Add(crossing.Faction.Name);
				}
			}
			if (names.Count == 0)
			{
				return null;
			}
			int named = Math.Min(NamedCrossings, names.Count);
			var line = new StringBuilder(level == FactionAllianceLevel.Enemy ? "Now hostile to you: "
				: level == FactionAllianceLevel.Ally ? "Now allied with you: " : "Now neutral to you: ");
			line.Append(string.Join(", ", names.GetRange(0, named)));
			return Finish(line, names.Count - named);
		}

		private static string Finish(StringBuilder line, int more)
		{
			return line.Append(more > 0 ? $", and {more} more." : ".").ToString();
		}
	}
}
