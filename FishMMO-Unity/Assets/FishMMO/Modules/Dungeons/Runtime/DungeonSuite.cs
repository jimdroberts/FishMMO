using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How long a preset's dungeon takes, roughly.</summary>
	public enum DungeonSize : byte
	{
		/// <summary>A quarter of an hour for a few people.</summary>
		Small = 0,
		Normal = 1,
		/// <summary>An evening.</summary>
		Large = 2,
	}

	/// <summary>One of the kits of a biome's suite, by its address: a suite never pulls a kit into memory.</summary>
	[Serializable]
	public sealed class SuiteKit
	{
		[Tooltip("The kit's address, as mixes and biomes name it.")]
		public string Kit;
		[Tooltip("What people read.")]
		public string Name;
		public SpaceForm Form = SpaceForm.Built;
		[Tooltip("How often a dungeon of this biome that is not one of the presets uses it, next to the suite's other kits.")]
		[Min(0f)] public float Weight = 1f;
		[Tooltip("How much of such a dungeon it makes.")]
		[Range(0f, 1f)] public float Share = 0.5f;
		[Tooltip("Where in such a dungeon it is found.")]
		public MixPlace Where = MixPlace.Anywhere;

		public SuiteKit Clone() => (SuiteKit)MemberwiseClone();
	}

	/// <summary>One ready-made dungeon of a biome: a layout, the kits it is built from and who might live in it.</summary>
	[Serializable]
	public sealed class SuitePreset
	{
		public string Name;
		[TextArea(1, 3)] public string About;
		public DungeonSize Size = DungeonSize.Normal;
		[Tooltip("How often it is picked next to the biome's other presets.")]
		[Min(0f)] public float Weight = 1f;
		[Tooltip("The layout, and in its mix the kits it is built from.")]
		public DungeonSettings Settings = new DungeonSettings();
		[Tooltip("Who might live there, by the races' naming keys, the likeliest first. A hint: the design decides.")]
		public List<string> Races = new List<string>();
		[Tooltip("Who might be waiting at the end, by naming key. A hint.")]
		public string Boss;
		[Tooltip("What its rooms were for, where that is not what its kits say.")]
		public List<string> Uses = new List<string>();

		/// <summary>The settings as a copy that shares nothing with the suite, mix included.</summary>
		public DungeonSettings MakeSettings()
		{
			DungeonSettings made = (Settings ?? new DungeonSettings()).Clone();
			var mix = new DungeonMix { Changes = made.Mix?.Changes ?? 0 };
			for (int i = 0; i < (made.Mix?.Kits?.Count ?? 0); i++)
			{
				DungeonMixKit kit = made.Mix.Kits[i];
				if (kit != null)
				{
					mix.Kits.Add(new DungeonMixKit(kit.Kit, kit.Share, kit.Where, kit.Forms?.ToArray() ?? Array.Empty<SpaceForm>()));
				}
			}
			made.Mix = mix;
			made.Uses = new List<string>(Uses ?? new List<string>());
			return made;
		}

		public SuitePreset Clone()
		{
			var copy = (SuitePreset)MemberwiseClone();
			copy.Settings = MakeSettings();
			copy.Races = new List<string>(Races ?? new List<string>());
			copy.Uses = new List<string>(Uses ?? new List<string>());
			return copy;
		}
	}

	/// <summary>
	/// The dungeons of one biome: the kits that belong to its land and the ready-made dungeons built from them. The kits are
	/// named by address and nothing here refers to an asset, so a suite can be loaded for the price of its text.
	/// </summary>
	/// <remarks>
	/// The suites are written by DungeonSuiteBuilder from its own list. A kit or preset edited, added or deleted here stays as
	/// it was left when they are written again; the rest follows the list.
	/// </remarks>
	[CreateAssetMenu(fileName = "New Dungeon Suite", menuName = "FishMMO/World/Dungeon Suite", order = 4)]
	public sealed class DungeonSuite : ScriptableObject
	{
		/// <summary>What the builder last wrote for one entry, so a later run can tell an entry somebody edited from its own.</summary>
		[Serializable]
		public struct Mark
		{
			public string Entry;
			public string Print;
		}

		[Tooltip("The biome's asset name.")]
		public string Biome;
		[TextArea(2, 4)] public string About;
		[Tooltip("The kits that belong to this land: at least one built, one cave and one open.")]
		public List<SuiteKit> Kits = new List<SuiteKit>();
		[Tooltip("The ready-made dungeons.")]
		public List<SuitePreset> Presets = new List<SuitePreset>();

		[SerializeField, HideInInspector] private List<Mark> marks = new List<Mark>();

		/// <summary>The address of a biome's suite.</summary>
		public static string AddressOf(string biome) => "Dungeons/Suite/" + biome;

		public string Address => AddressOf(Biome);

		/// <summary>The preset of that name, or null.</summary>
		public SuitePreset Preset(string name)
		{
			foreach (SuitePreset preset in Presets)
			{
				if (preset != null && string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return preset;
				}
			}
			return null;
		}

		/// <summary>The kit at that address, or null.</summary>
		public SuiteKit Kit(string address)
		{
			foreach (SuiteKit kit in Kits)
			{
				if (kit != null && kit.Kit == address)
				{
					return kit;
				}
			}
			return null;
		}

		/// <summary>The preset a seed turns into: the same on every machine. Null when there is none to pick.</summary>
		public SuitePreset PresetFor(ulong seed) => Pick(Presets, seed);

		/// <summary>The one of some presets a seed turns into, by their weights; null when there is none to pick.</summary>
		public static SuitePreset Pick(IReadOnlyList<SuitePreset> presets, ulong seed)
		{
			// Whole numbers, so that no machine rounds its way to another preset.
			long whole = 0;
			foreach (SuitePreset preset in presets)
			{
				whole += Thousandths(preset);
			}
			if (whole <= 0)
			{
				return null;
			}
			long left = (long)(DungeonRandom.Mix(seed, 0x5355495445UL) % (ulong)whole);
			foreach (SuitePreset preset in presets)
			{
				left -= Thousandths(preset);
				if (left < 0)
				{
					return preset;
				}
			}
			return null;
		}

		private static long Thousandths(SuitePreset preset)
		{
			return preset == null || !(preset.Weight > 0f) ? 0 : Math.Max(1, (long)Math.Round(Math.Min(preset.Weight, 1000f) * 1000.0));
		}

		/// <summary>The builder's marks: entry to what was written.</summary>
		public Dictionary<string, string> Marks(string list)
		{
			var found = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (Mark mark in marks)
			{
				if (mark.Entry != null && mark.Entry.StartsWith(list + "/", StringComparison.Ordinal))
				{
					found[mark.Entry.Substring(list.Length + 1)] = mark.Print;
				}
			}
			return found;
		}

		public void SetMarks(string list, Dictionary<string, string> made)
		{
			marks.RemoveAll(mark => mark.Entry == null || mark.Entry.StartsWith(list + "/", StringComparison.Ordinal));
			var entries = new List<string>(made.Keys);
			entries.Sort(StringComparer.Ordinal);
			foreach (string entry in entries)
			{
				marks.Add(new Mark { Entry = list + "/" + entry, Print = made[entry] });
			}
		}
	}
}
