using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Where in a dungeon a kit should be found.</summary>
	public enum MixPlace : byte
	{
		Anywhere,
		/// <summary>From the entrance on.</summary>
		Start,
		/// <summary>Halfway to the boss.</summary>
		Middle,
		/// <summary>Round the boss.</summary>
		End,
		/// <summary>On the lowest floors.</summary>
		Deep,
		/// <summary>On the highest floors.</summary>
		High,
		/// <summary>Only behind false walls.</summary>
		Secret,
	}

	/// <summary>One of the kits a dungeon is built from, and how much of it.</summary>
	[Serializable]
	public sealed class DungeonMixKit
	{
		[Tooltip("The kit's name. Lines with the same name share one kit.")]
		public string Kit;
		[Tooltip("How much of the dungeon it makes, next to the other kits. 0 leaves it out.")]
		[Range(0f, 1f)] public float Share = 0.5f;
		[Tooltip("Where it should be found.")]
		public MixPlace Where = MixPlace.Anywhere;
		[Tooltip("The kinds of space it can build: a copy of the kit's own list, so a plan can be made without loading the kit.")]
		public List<SpaceForm> Forms = new List<SpaceForm> { SpaceForm.Built };

		public DungeonMixKit()
		{
		}

		public DungeonMixKit(string kit, float share, MixPlace where, params SpaceForm[] forms)
		{
			Kit = kit;
			Share = share;
			Where = where;
			Forms = new List<SpaceForm>(forms);
		}
	}

	/// <summary>
	/// Which kits a dungeon is built from. The dungeon goes from one to the next in whole stretches: rooms of a kit lie
	/// together, and a corridor between two kits changes halfway along. An empty list is one kit from end to end.
	/// </summary>
	[Serializable]
	public sealed class DungeonMix
	{
		public const int MostKits = 16, MostChanges = 16;

		public List<DungeonMixKit> Kits = new List<DungeonMixKit>();
		[Tooltip("How often the way to the boss goes from one kit to another. Never less often than it takes to show every kit.")]
		[Range(0, MostChanges)] public int Changes;

		public bool Any => Kits != null && Kits.Count > 0;

		/// <summary>The kits' names: a space's <see cref="DungeonSpace.Kit"/> is a place in this list.</summary>
		public List<string> Names()
		{
			var names = new List<string>();
			for (int i = 0; i < (Kits?.Count ?? 0); i++)
			{
				string name = NameOf(i);
				if (!names.Contains(name))
				{
					names.Add(name);
				}
			}
			return names;
		}

		/// <summary>Which of <see cref="Names"/> a line of the list means.</summary>
		public int KitOf(int line) => Names().IndexOf(NameOf(line));

		/// <summary>A line's kit by name; one without a name is a kit of its own.</summary>
		public string NameOf(int line) => string.IsNullOrEmpty(Kits[line]?.Kit) ? "Kit " + (line + 1) : Kits[line].Kit;

		/// <summary>A copy that can be changed without changing this one.</summary>
		public DungeonMix Clone()
		{
			var copy = (DungeonMix)MemberwiseClone();
			copy.Kits = Kits?.ConvertAll(kit => kit == null ? null : new DungeonMixKit { Kit = kit.Kit, Share = kit.Share, Where = kit.Where, Forms = kit.Forms != null ? new List<SpaceForm>(kit.Forms) : null });
			return copy;
		}

		/// <summary>A copy with everything inside what the generator can build.</summary>
		public DungeonMix Clamped()
		{
			var mix = new DungeonMix { Changes = Mathf.Clamp(Changes, 0, MostChanges) };
			for (int i = 0; i < (Kits?.Count ?? 0) && i < MostKits; i++)
			{
				DungeonMixKit kit = Kits[i] ?? new DungeonMixKit { Share = 0f };
				var forms = new List<SpaceForm>();
				for (SpaceForm form = SpaceForm.Built; form <= SpaceForm.Open; form++)
				{
					if (kit.Forms != null && kit.Forms.Contains(form))
					{
						forms.Add(form);
					}
				}
				if (forms.Count == 0)
				{
					forms.Add(SpaceForm.Built);
				}
				mix.Kits.Add(new DungeonMixKit { Kit = kit.Kit, Share = Mathf.Clamp01(kit.Share), Where = kit.Where, Forms = forms });
			}
			return mix;
		}
	}
}
