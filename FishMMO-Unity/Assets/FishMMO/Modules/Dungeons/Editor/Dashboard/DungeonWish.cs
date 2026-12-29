#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What somebody asks for who makes a new dungeon: a land's ready-made one, and what is to be different about it.</summary>
	public sealed class DungeonWish
	{
		public string Biome;
		public SuitePreset Preset;
		public DungeonStyle Style;
		public DungeonSize Size = DungeonSize.Normal;
		/// <summary>For whom it is; null for those the ready-made one is for.</summary>
		public RaceTemplate Race;
		/// <summary>The entrance it is behind; null to have one looked for.</summary>
		public DungeonPlace Place;

		/// <summary>A ready-made dungeon as it is.</summary>
		public static DungeonWish Of(string biome, SuitePreset preset)
			=> new DungeonWish { Biome = biome, Preset = preset, Style = preset.Settings.Style, Size = preset.Size };

		/// <summary>How many times more rooms the next larger size has.</summary>
		private const float Step = 1.6f;

		/// <summary>What its settings come to, those for whom it is not counted.</summary>
		public DungeonSettings Settings()
		{
			DungeonSettings made = Preset.MakeSettings();
			made.Style = Style;
			Resize(made, Preset.Size, Size);
			return made;
		}

		/// <summary>
		/// Makes a dungeon larger or smaller without making another of it: more or fewer rooms, and of everything else in the same
		/// measure. A step less from a size and a step more again is about the same.
		/// </summary>
		public static void Resize(DungeonSettings s, DungeonSize from, DungeonSize to)
		{
			int steps = (int)to - (int)from;
			if (steps == 0)
			{
				return;
			}
			float times = Mathf.Pow(Step, steps);
			int Scaled(int count, int least, int most) => Mathf.Clamp(Mathf.RoundToInt(count * times), count > 0 ? Mathf.Max(1, least) : least, most);
			s.MainRooms = Scaled(s.MainRooms, 5, 24);
			s.SideRooms = Scaled(s.SideRooms, 0, 24);
			// A floor wants three rooms on the way at least.
			s.Floors = Mathf.Clamp(s.Floors + steps, 1, Mathf.Min(DungeonSettings.MostFloors, Mathf.Max(1, s.MainRooms / 2)));
			// A great chamber wants its height, however small the rest is.
			s.Floors = s.Areas > 0 ? Mathf.Max(s.Floors, DungeonSettings.AreaFloors) : s.Floors;
			s.LockedDoors = Mathf.Clamp(s.LockedDoors > 0 || steps > 0 ? s.LockedDoors + steps : 0, 0, Mathf.Min(4, (s.MainRooms - 2) / 2));
			s.SecretRooms = Scaled(s.SecretRooms, 0, 8);
			s.Loops = Scaled(s.Loops, 0, 8);
			s.Shortcuts = Scaled(s.Shortcuts, 0, 4);
			s.Holes = Scaled(s.Holes, 0, 8);
			s.Lifts = Scaled(s.Lifts, 0, 8);
			s.MiniBosses = Mathf.Clamp(s.MiniBosses > 0 || steps > 0 ? s.MiniBosses + steps : 0, 0, DungeonSettings.MostMiniBosses);
			s.Vistas = Scaled(s.Vistas, 0, 16);
		}
	}
}
#endif
