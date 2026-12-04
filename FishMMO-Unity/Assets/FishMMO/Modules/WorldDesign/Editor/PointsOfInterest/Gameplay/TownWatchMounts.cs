#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Which mount a settlement's perimeter patrol rides, by the guards' race: the editable table the town watch reads.
	/// </summary>
	/// <remarks>
	/// <para><b>Resolution.</b> The race's own row (<see cref="ByRace"/>, by naming key: "Wood Elf" is "woodelf") wins, else
	/// its category's (<see cref="ByCategory"/>), else <see cref="DefaultMount"/>, the Horse. A row naming <see cref="OnFoot"/>
	/// rides nothing (a centaur is its own mount).</para>
	/// <para><b>The judgement.</b> Mountain, highland and small folk ride the sure-footed Llama (dwarves, gnomes, goatfolk, the
	/// desert's striders, whose camel it stands in for); swamp, river and amphibious folk the Giant Frog (reedfolk, moorfolk,
	/// lizardfolk, every aquatic race); the big and heavy the Cow, an ox under a giant, an ogre or a minotaur; everyone else,
	/// farm-folk humans and elves first, the Horse. A Dragon is never a patrol's: <see cref="MountFor"/> turns any row naming
	/// it into the Horse.</para>
	/// <para><b>Assets.</b> The mounts are the Mounts module's buffs (its content builder writes them to
	/// <see cref="MountFolder"/>); they are loaded by path as plain assets so World Design takes no dependency on that module.
	/// A missing one leaves the patrol on foot, with a note.</para>
	/// </remarks>
	public static class TownWatchMounts
	{
		/// <summary>Where the Mounts module's content builder writes its mount buffs ("&lt;name&gt;.asset").</summary>
		public const string MountFolder = "Assets/FishMMO/Modules/Mounts/Templates/Mounts";

		/// <summary>What a race with no row of its own rides.</summary>
		public const string DefaultMount = "Horse";

		/// <summary>A row that rides nothing.</summary>
		public const string OnFoot = "";

		/// <summary>The mount no patrol ever rides: a dragon over every town would be a sight, not a watch.</summary>
		public const string ForbiddenMount = "Dragon";

		public const string Cow = "Cow";
		public const string Llama = "Llama";
		public const string Horse = "Horse";
		public const string GiantFrog = "Giant Frog";

		/// <summary>Rows by the race's naming key (lowercase letters only).</summary>
		public static readonly IReadOnlyDictionary<string, string> ByRace = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			// Mountain, highland, underground and small folk: the sure-footed llama.
			{ "dwarf", Llama }, { "duergar", Llama }, { "gnome", Llama }, { "deepgnome", Llama }, { "deepfolk", Llama },
			{ "cragborn", Llama }, { "hillfolk", Llama }, { "halfling", Llama }, { "kobold", Llama }, { "goatfolk", Llama },
			{ "molefolk", Llama }, { "frostkin", Llama }, { "skyfolk", Llama }, { "sandstrider", Llama },
			// Swamp, river and amphibious folk: the giant frog.
			{ "reedfolk", GiantFrog }, { "moorfolk", GiantFrog }, { "boggoblin", GiantFrog }, { "bogtroll", GiantFrog },
			{ "frogfolk", GiantFrog }, { "poisonfrogfolk", GiantFrog }, { "lizardfolk", GiantFrog }, { "serpentfolk", GiantFrog },
			{ "naga", GiantFrog }, { "tidewalker", GiantFrog }, { "troglodyte", GiantFrog }, { "hag", GiantFrog },
			{ "boggiant", GiantFrog }, { "boggart", GiantFrog }, { "dewling", GiantFrog }, { "mireshambler", GiantFrog },
			// The big and heavy: an ox.
			{ "ogre", Cow }, { "troll", Cow }, { "cavetroll", Cow }, { "snowtroll", Cow }, { "bugbear", Cow },
			{ "bearfolk", Cow }, { "boarfolk", Cow }, { "elephantfolk", Cow }, { "minotaur", Cow },
			// Its own mount.
			{ "centaur", OnFoot },
		};

		/// <summary>Rows by the race's category, for a race with no row of its own.</summary>
		public static readonly IReadOnlyDictionary<string, string> ByCategory = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "Aquatic", GiantFrog },
			{ "Giant", Cow },
		};

		/// <summary>
		/// The mount's name for a race (see remarks): its own row, else its category's, else <see cref="DefaultMount"/>;
		/// <see cref="OnFoot"/> for none. Never <see cref="ForbiddenMount"/>.
		/// </summary>
		/// <param name="raceKey">The race's naming key; null or empty for no race.</param>
		/// <param name="category">The race's category; null or empty for none.</param>
		public static string MountFor(string raceKey, string category)
		{
			string mount = DefaultMount;
			if (!string.IsNullOrWhiteSpace(raceKey) && ByRace.TryGetValue(raceKey.Trim(), out string own))
			{
				mount = own;
			}
			else if (!string.IsNullOrWhiteSpace(category) && ByCategory.TryGetValue(category.Trim(), out string family))
			{
				mount = family;
			}
			return string.Equals(mount, ForbiddenMount, StringComparison.OrdinalIgnoreCase) ? DefaultMount : mount ?? OnFoot;
		}

		/// <summary>The mount for a race (<see cref="MountFor(string, string)"/>); the default for none.</summary>
		public static string MountFor(RaceTemplate race) => MountFor(race != null ? race.NamingKey : null, race != null ? race.Category : null);

		/// <summary>The project path of a mount's buff asset.</summary>
		public static string PathOf(string mount) => $"{MountFolder}/{mount}.asset";

		/// <summary>
		/// A mount's buff asset (a <c>BaseBuffTemplate</c>), or null for <see cref="OnFoot"/> and, with a note, for a mount whose
		/// asset is missing or is not a buff.
		/// </summary>
		public static ScriptableObject Load(string mount, List<string> notes = null)
		{
			if (string.IsNullOrEmpty(mount))
			{
				return null;
			}
			string path = PathOf(mount);
			ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) ?? FindByName(mount);
			if (asset == null)
			{
				notes?.Add($"No mount at '{path}' (run the Mounts module's content builder): the patrol rides on foot.");
				return null;
			}
			if (!IsBuff(asset))
			{
				notes?.Add($"'{path}' is not a buff template: the patrol rides on foot.");
				return null;
			}
			return asset;
		}

		/// <summary>
		/// A mount buff named <paramref name="mount"/> wherever it was moved to (a mount buff, by its type's name), the first by
		/// path so the pick is stable; null for none.
		/// </summary>
		private static ScriptableObject FindByName(string mount)
		{
			string[] guids = AssetDatabase.FindAssets($"t:ScriptableObject {mount}");
			var paths = new List<string>();
			foreach (string guid in guids)
			{
				paths.Add(AssetDatabase.GUIDToAssetPath(guid));
			}
			paths.Sort(StringComparer.Ordinal);
			foreach (string path in paths)
			{
				ScriptableObject candidate = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
				if (candidate != null && candidate.name == mount && candidate.GetType().Name == "MountBuffTemplate")
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>Whether an asset is a buff template (BaseBuffTemplate, the type NPCSpawnableSettings.Mount takes), by its type's lineage.</summary>
		public static bool IsBuff(UnityEngine.Object asset)
		{
			for (Type type = asset != null ? asset.GetType() : null; type != null; type = type.BaseType)
			{
				if (type.Name == "BaseBuffTemplate")
				{
					return true;
				}
			}
			return false;
		}
	}
}
#endif
