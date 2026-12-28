using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>One thing about a structure type that can be set: a number, a whole number, a tick or a choice.</summary>
	public sealed class StructureSetting
	{
		public string Name, Tooltip;
		public float Min, Max = 1f;

		/// <summary>What it is when nobody sets it. Below <see cref="Min"/> the seed picks one.</summary>
		public float Default;

		public bool Whole, Tick;

		/// <summary>The names to choose from, or null for a number.</summary>
		public string[] Choices;

		/// <summary>True when the seed picks a value nobody set.</summary>
		public bool Seeded => Default < Min;
	}

	/// <summary>
	/// A kind of thing the module can build: what it is, what about it can be set, and how it is put together from pieces.
	/// </summary>
	/// <remarks>
	/// The identity is stored in designs, prefabs and biomes: never change it. The build function works from the settings, the
	/// style and the seeded random of the <see cref="StructureBuild"/> it is given and from nothing else, so the same choices
	/// give the same building on every machine.
	/// </remarks>
	public sealed class StructureType
	{
		/// <summary>"family.thing", small letters with dashes: tower.round.</summary>
		public readonly string Id;

		public readonly string Name;

		/// <summary>The family's name, filled in by the registry.</summary>
		public string Family { get; internal set; }

		/// <summary>One plain sentence for the person who picks it.</summary>
		public readonly string Description;

		/// <summary>Words for the lands it belongs to: temperate, cold, desert, jungle, swamp, mountain, coast, volcanic, ice, blight, any. Empty suits all.</summary>
		public string[] Lands = Array.Empty<string>();

		/// <summary>The older art this stands in for, by its id.</summary>
		public string[] Replaces = Array.Empty<string>();

		public readonly List<StructureSetting> Settings = new List<StructureSetting>();

		/// <summary>The ground it may take, metres, and how high it may reach.</summary>
		public Vector2 Lot = new Vector2(16f, 16f);
		public float Height = 12f;

		/// <summary>True when a player must be able to walk in or up: the check then wants at least one goal.</summary>
		public bool Walkable;

		/// <summary>The style it wears when none is asked for: the first of its lands, else the temperate one.</summary>
		public string Style = "";

		/// <summary>Colours of its own for when no style is asked for; null takes the style's.</summary>
		public StructurePalette Palette;

		/// <summary>What the nearest level may cost: triangles, and materials in one building.</summary>
		public int Triangles = 120000, Surfaces = 12;

		public Action<StructureBuild> Build;

		public StructureType(string id, string name, string description, Action<StructureBuild> build)
		{
			Id = id;
			Name = name;
			Description = description;
			Build = build;
		}

		// ── Said one after another where a type is listed ──

		/// <summary>A number between two others.</summary>
		public StructureType Number(string name, float min, float max, float value, string tooltip) => With(new StructureSetting { Name = name, Min = min, Max = max, Default = value, Tooltip = tooltip });

		/// <summary>A whole number. A value below <paramref name="min"/> lets the seed choose.</summary>
		public StructureType Whole(string name, int min, int max, int value, string tooltip) => With(new StructureSetting { Name = name, Min = min, Max = max, Default = value, Whole = true, Tooltip = tooltip });

		public StructureType Tick(string name, bool value, string tooltip) => With(new StructureSetting { Name = name, Default = value ? 1f : 0f, Whole = true, Tick = true, Tooltip = tooltip });

		/// <summary>One of several. A value of −1 lets the seed choose.</summary>
		public StructureType Choice(string name, string[] choices, int value, string tooltip) => With(new StructureSetting { Name = name, Max = choices.Length - 1, Default = value, Whole = true, Choices = choices, Tooltip = tooltip });

		public StructureType In(params string[] lands)
		{
			Lands = lands;
			return this;
		}

		public StructureType InPlaceOf(params string[] ids)
		{
			Replaces = ids;
			return this;
		}

		/// <summary>The ground it takes and its height at the most.</summary>
		public StructureType Size(float wide, float deep, float high)
		{
			Lot = new Vector2(wide, deep);
			Height = high;
			return this;
		}

		public StructureType Budget(int triangles, int surfaces = 12)
		{
			Triangles = triangles;
			Surfaces = surfaces;
			return this;
		}

		/// <summary>A player has to be able to walk to every goal the build names, and back.</summary>
		public StructureType Walked()
		{
			Walkable = true;
			return this;
		}

		public StructureType Wears(string style)
		{
			Style = style;
			return this;
		}

		public StructureSetting Setting(string name) => Settings.Find(s => s.Name == name);

		private StructureType With(StructureSetting setting)
		{
			Settings.Add(setting);
			return this;
		}
	}

	/// <summary>Every structure type there is, by family.</summary>
	public static class StructureTypes
	{
		private static List<StructureType> all;
		private static Dictionary<string, StructureType> byId;

		public static IReadOnlyList<StructureType> All
		{
			get
			{
				Read();
				return all;
			}
		}

		/// <summary>The type of an identity, or null.</summary>
		public static StructureType Find(string id)
		{
			Read();
			return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out StructureType type) ? type : null;
		}

		private static readonly object reading = new object();

		private static void Read()
		{
			lock (reading)
			{
				if (byId != null) return;
				var list = new List<StructureType>();
				var ids = new Dictionary<string, StructureType>();
				foreach (StructureFamily family in StructureFamilies.All)
				{
					int from = list.Count;
					family.AddTypes(list);
					for (int i = from; i < list.Count; i++)
					{
						list[i].Family = family.Name;
						if (ids.ContainsKey(list[i].Id)) throw new InvalidOperationException($"Two structure types are called {list[i].Id}.");
						ids[list[i].Id] = list[i];
					}
				}
				all = list;
				byId = ids;
			}
		}
	}
}
