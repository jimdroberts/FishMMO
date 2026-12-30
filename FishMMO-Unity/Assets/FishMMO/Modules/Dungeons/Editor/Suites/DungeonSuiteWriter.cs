#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FishMMO.Shared.Biomes;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Brings a suite's asset up to the lists, entry by entry: what somebody changed, added or deleted by hand stays as it is,
	/// everything else follows (<see cref="BiomeEntryMarks"/>).
	/// </summary>
	public static class DungeonSuiteWriter
	{
		private const string KitList = "kits", PresetList = "presets", Texts = "texts", AboutText = "about";

		/// <summary>Writes the suite into the asset. True when anything in it changed.</summary>
		/// <param name="kept">Filled with what was left as somebody made it; may be null.</param>
		public static bool Write(BiomeSuite from, DungeonSuite to, List<string> kept = null)
		{
			bool wrote = to.Biome != from.Biome;
			to.Biome = from.Biome;

			Dictionary<string, string> texts = to.Marks(Texts);
			texts.TryGetValue(AboutText, out string mark);
			if (to.About != from.About && (string.IsNullOrEmpty(to.About) && mark == null || to.About == mark))
			{
				to.About = from.About;
				wrote = true;
			}
			else if (to.About != from.About)
			{
				kept?.Add($"{from.Biome}: its description");
			}
			if (to.About == from.About && mark != from.About)
			{
				texts[AboutText] = from.About;
				to.SetMarks(Texts, texts);
				wrote = true;
			}

			var presets = new List<SuitePreset>();
			foreach (SuitePreset preset in from.Presets)
			{
				// The asset's own copies: an edit in the inspector must not reach the lists.
				presets.Add(preset.Clone());
			}
			wrote |= Merge(to, KitList, to.Kits, from.Kits(), kit => kit?.Kit, Print, kept);
			wrote |= Merge(to, PresetList, to.Presets, presets, preset => preset?.Name, Print, kept);
			return wrote;
		}

		private static bool Merge<T>(DungeonSuite to, string list, List<T> entries, List<T> wanted, System.Func<T, string> id, System.Func<T, string> print, List<string> kept)
		{
			Dictionary<string, string> marks = to.Marks(list);
			BiomeEntryMarks.Outcome outcome = BiomeEntryMarks.Merge(entries, wanted, id, print, marks);
			if (outcome.Wrote)
			{
				to.SetMarks(list, marks);
			}
			foreach (BiomeEntryMarks.Change change in outcome.Changes)
			{
				if (change.Step == BiomeEntryMarks.Step.KeptEdited || change.Step == BiomeEntryMarks.Step.KeptDeleted)
				{
					kept?.Add($"{to.Biome}: {change.Id} {(change.Step == BiomeEntryMarks.Step.KeptEdited ? "was edited" : "was deleted")}");
				}
			}
			return outcome.Wrote;
		}

		/// <summary>Everything about a kit's entry that the lists decide.</summary>
		public static string Print(SuiteKit kit)
		{
			return Line(kit.Kit, kit.Name, kit.Form, kit.Weight, kit.Share, kit.Where);
		}

		/// <summary>Everything about a preset that the lists decide.</summary>
		public static string Print(SuitePreset preset)
		{
			DungeonSettings s = preset.Settings ?? new DungeonSettings();
			var text = new StringBuilder(Line(preset.Name, preset.About, preset.Size, preset.Weight, preset.Boss, Join(preset.Races), Join(preset.Uses), Layout(s), s.Ruin, s.Fits, s.FitsWide, s.BossFits, s.Mix?.Changes ?? 0));
			// Only what differs from the usual, so that a preset written before there were styles still reads as nobody's edit.
			var usual = new DungeonSettings();
			if (s.Style != usual.Style)
			{
				text.Append("|style ").Append(s.Style);
			}
			if (s.Presets != usual.Presets || s.Passages != usual.Passages)
			{
				text.Append("|rooms ").Append(Line(s.Presets, s.Passages));
			}
			if (s.Flood != usual.Flood)
			{
				text.Append("|flood ").Append(Line(s.Flood, s.FloodBreathable));
			}
			if (s.Lifts != usual.Lifts)
			{
				text.Append("|lifts ").Append(Line(s.Lifts));
			}
			if (s.Moving != usual.Moving)
			{
				text.Append("|moving ").Append(Line(s.Moving));
			}
			if (s.Cavern != usual.Cavern)
			{
				text.Append("|cavern ").Append(Line(s.Cavern));
			}
			if (s.Areas != usual.Areas)
			{
				text.Append("|areas ").Append(Line(s.Areas, Join(s.AreaKinds)));
			}
			if (s.Links != usual.Links || s.LinkKinds != null && s.LinkKinds.Count > 0)
			{
				text.Append("|links ").Append(Line(s.Links, Join(s.LinkKinds)));
			}
			foreach (string room in s.OwnRooms ?? new List<string>())
			{
				text.Append("|room ").Append(room);
			}
			foreach (DungeonMixKit kit in s.Mix?.Kits ?? new List<DungeonMixKit>())
			{
				text.Append('|').Append(kit == null ? "-" : Line(kit.Kit, kit.Share, kit.Where, Join(kit.Forms)));
			}
			return text.ToString();
		}

		/// <summary>The numbers that make a layout, without its look: two dungeons with the same are the same dungeon in other colours.</summary>
		public static string Layout(DungeonSettings s)
		{
			return Line(s.MainRooms, s.SideRooms, s.Floors, s.Direction, s.LockedDoors, s.SecretRooms, s.Loops, s.Shortcuts, s.Holes, s.MiniBosses, s.Vistas, s.Traps, s.RoomScale, s.ShortWays);
		}

		private static string Join<T>(List<T> list) => list == null ? string.Empty : string.Join(",", list);

		private static string Line(params object[] parts)
		{
			var text = new StringBuilder();
			foreach (object part in parts)
			{
				text.Append(text.Length == 0 ? string.Empty : "·");
				text.Append(part is float number ? number.ToString("R", CultureInfo.InvariantCulture) : System.Convert.ToString(part, CultureInfo.InvariantCulture));
			}
			return text.ToString();
		}
	}
}
#endif
