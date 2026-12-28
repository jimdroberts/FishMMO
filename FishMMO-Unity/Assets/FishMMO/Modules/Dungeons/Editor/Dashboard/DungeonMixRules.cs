#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Changing which kits a dungeon is built from, and saying in plain words what will not come out as asked.</summary>
	public static class DungeonMixRules
	{
		public static readonly IReadOnlyList<MixPlace> Places = (MixPlace[])Enum.GetValues(typeof(MixPlace));

		public static string PlaceWords(MixPlace place)
		{
			switch (place)
			{
				case MixPlace.Start: return "At the entrance";
				case MixPlace.Middle: return "Halfway";
				case MixPlace.End: return "Round the boss";
				case MixPlace.Deep: return "On the lowest floors";
				case MixPlace.High: return "On the highest floors";
				case MixPlace.Secret: return "In hidden rooms only";
				default: return "Anywhere";
			}
		}

		/// <summary>
		/// Adds a kit with as much of the dungeon as the others have on average, and lets the way pass through it. Returns why it
		/// could not, or null.
		/// </summary>
		public static string Add(DungeonSettings settings, string address, IReadOnlyList<SpaceForm> forms)
		{
			DungeonMix mix = settings.Mix ??= new DungeonMix();
			mix.Kits ??= new List<DungeonMixKit>();
			if (mix.Kits.Count >= DungeonMix.MostKits)
			{
				return $"A dungeon can have {DungeonMix.MostKits} kits and no more.";
			}
			float share = 0f;
			foreach (DungeonMixKit kit in mix.Kits)
			{
				share += kit?.Share ?? 0f;
			}
			share = mix.Kits.Count > 0 ? Mathf.Clamp(Mathf.Round(share / mix.Kits.Count * 20f) / 20f, 0.05f, 1f) : 1f;
			mix.Kits.Add(new DungeonMixKit { Kit = address, Share = share, Forms = new List<SpaceForm>(forms) });
			mix.Changes = Mathf.Clamp(Mathf.Max(mix.Changes, mix.Kits.Count - 1), 0, DungeonMix.MostChanges);
			return null;
		}

		public static void Remove(DungeonMix mix, int line)
		{
			mix.Kits.RemoveAt(line);
			if (mix.Kits.Count <= 1)
			{
				mix.Changes = 0;
			}
		}

		/// <summary>Turns one kind of space of a line on or off; the last one stays on.</summary>
		public static void SetForm(DungeonMixKit kit, SpaceForm form, bool on)
		{
			kit.Forms ??= new List<SpaceForm>();
			if (on && !kit.Forms.Contains(form))
			{
				kit.Forms.Add(form);
				kit.Forms.Sort();
			}
			else if (!on && kit.Forms.Count > 1)
			{
				kit.Forms.Remove(form);
			}
		}

		/// <summary>How much of the dungeon each line makes, in hundredths of the whole; they add up to 100 or are all 0.</summary>
		public static int[] Percent(DungeonMix mix)
		{
			int count = mix?.Kits?.Count ?? 0;
			var percent = new int[count];
			float whole = 0f;
			for (int i = 0; i < count; i++)
			{
				whole += Share(mix, i);
			}
			if (whole <= 0f)
			{
				return percent;
			}
			int left = 100, most = 0;
			for (int i = 0; i < count; i++)
			{
				percent[i] = Mathf.RoundToInt(Share(mix, i) / whole * 100f);
				left -= percent[i];
				most = percent[i] > percent[most] ? i : most;
			}
			percent[most] += left;
			return percent;
		}

		private static float Share(DungeonMix mix, int line) => mix.Kits[line] != null ? Mathf.Clamp01(mix.Kits[line].Share) : 0f;

		/// <summary>What will not come out as asked, whatever the seed, a plain sentence each.</summary>
		public static List<string> Problems(DungeonSettings settings)
		{
			var problems = new List<string>();
			DungeonMix mix = settings.Mix;
			if (mix == null || !mix.Any)
			{
				return problems;
			}
			bool any = false, roofed = false, way = false;
			var at = new Dictionary<MixPlace, List<string>>();
			for (int i = 0; i < mix.Kits.Count; i++)
			{
				DungeonMixKit kit = mix.Kits[i];
				if (kit == null || kit.Share <= 0f)
				{
					continue;
				}
				any = true;
				way |= kit.Where != MixPlace.Secret;
				roofed |= kit.Where != MixPlace.Secret && (kit.Forms == null || kit.Forms.Count == 0 || kit.Forms.Exists(f => f != SpaceForm.Open));
				string name = DungeonKitBook.Name(mix.NameOf(i));
				if (string.IsNullOrEmpty(kit.Kit))
				{
					problems.Add($"Line {i + 1} has no kit yet.");
				}
				if (!at.TryGetValue(kit.Where, out List<string> there))
				{
					at.Add(kit.Where, there = new List<string>());
				}
				if (!there.Contains(name))
				{
					there.Add(name);
				}
			}
			if (!any)
			{
				problems.Add("Every kit is at 0, so nothing is left to build with.");
				return problems;
			}
			if (!way)
			{
				problems.Add("Every kit is for hidden rooms only. Give one of them another place.");
			}
			else if (!roofed)
			{
				problems.Add("All of these are open air. Add a built one or a cave: the passages need a roof.");
			}
			foreach (MixPlace place in new[] { MixPlace.Start, MixPlace.End })
			{
				if (at.TryGetValue(place, out List<string> several) && several.Count > 1)
				{
					problems.Add($"Only one kit can be {PlaceWords(place).ToLowerInvariant()}: {string.Join(" and ", several)} both ask for it.");
				}
			}
			if (at.ContainsKey(MixPlace.Secret) && settings.SecretRooms == 0)
			{
				problems.Add("A kit is for hidden rooms, and there are none. Ask for some under All settings.");
			}
			if (at.ContainsKey(MixPlace.End) && settings.Floors > 1)
			{
				MixPlace same = settings.Direction == DungeonDirection.Down ? MixPlace.Deep : settings.Direction == DungeonDirection.Up ? MixPlace.High : MixPlace.Anywhere;
				if (same != MixPlace.Anywhere && at.TryGetValue(same, out List<string> beaten))
				{
					problems.Add($"The boss is {PlaceWords(same).ToLowerInvariant()}, and the kit round the boss comes first: {string.Join(" and ", beaten)} may find no room there.");
				}
			}
			if ((at.ContainsKey(MixPlace.Deep) || at.ContainsKey(MixPlace.High)) && settings.Floors == 1)
			{
				problems.Add("With one floor there is no lowest or highest one.");
			}
			return problems;
		}

		/// <summary>How much of a plan each of its kits makes, counted in floor cells, by the kit's number.</summary>
		public static int[] Laid(DungeonPlan plan, int kits)
		{
			var cells = new int[Mathf.Max(1, kits)];
			foreach (DungeonSpace space in plan.Spaces)
			{
				foreach (Cell cell in space.Floors)
				{
					int kit = plan.KitAt(cell);
					if (kit >= 0 && kit < cells.Length)
					{
						cells[kit]++;
					}
				}
			}
			return cells;
		}
	}
}
#endif
