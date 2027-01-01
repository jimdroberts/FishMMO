#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The dungeon designs in the project: finding them, making, copying, renaming and deleting them.</summary>
	public static class DungeonDesignLibrary
	{
		/// <summary>Where new designs are saved.</summary>
		public const string Folder = DungeonSceneBaker.DesignsFolder;
		/// <summary>What a design is called until it is given a name.</summary>
		public const string NewName = "New dungeon";

		/// <summary>Every design, by name.</summary>
		public static List<DungeonDesign> All()
		{
			List<DungeonDesign> designs = DungeonPlaces.Designs();
			designs.RemoveAll(d => d == null);
			designs.Sort((a, b) => EditorUtility.NaturalCompare(Title(a), Title(b)));
			return designs;
		}

		/// <summary>The name to show for a design.</summary>
		public static string Title(DungeonDesign design)
		{
			return !string.IsNullOrWhiteSpace(design.DisplayName) ? design.DisplayName : !string.IsNullOrWhiteSpace(design.SceneName) ? design.SceneName : design.name;
		}

		/// <summary>Where a design's dungeon is, in a line.</summary>
		public static string PlaceWords(DungeonDesign design)
		{
			if (!string.IsNullOrEmpty(design.HostScene))
			{
				return "Entrance in " + design.HostScene;
			}
			return design.Body != null
				? $"{design.Body.ResolvedName}, {Degrees(design.Latitude, "N", "S")} {Degrees(design.Longitude, "E", "W")}"
				: "No entrance yet";
		}

		/// <summary>"12.4° N".</summary>
		public static string Degrees(double value, string positive, string negative)
		{
			return $"{Math.Abs(value).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}° {(value < 0 ? negative : positive)}";
		}

		/// <summary>Whether a design still has the name it was made with, so picking a place may name it.</summary>
		public static bool IsUnnamed(DungeonDesign design)
		{
			return string.IsNullOrWhiteSpace(design.DisplayName) || design.DisplayName.StartsWith(NewName, StringComparison.Ordinal);
		}

		/// <summary>A seed nobody chose. Short enough to read out and type in.</summary>
		public static long RandomSeed(long not = 0)
		{
			long seed;
			do
			{
				seed = Math.Abs((long)Guid.NewGuid().GetHashCode()) % 1000000L + 1L;
			}
			while (seed == not);
			return seed;
		}

		/// <summary>A new design with the classic numbers and a random seed, saved in <see cref="Folder"/>.</summary>
		public static DungeonDesign Create(string folder = Folder)
		{
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.Settings = DungeonRoomSets.Give(DungeonPresets.Classic.Make());
			design.Seed = RandomSeed();
			return Save(design, NewName, folder);
		}

		/// <summary>A new design that is one of a land's ready-made dungeons.</summary>
		public static DungeonDesign Create(SuitePreset preset, string folder = Folder)
		{
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.Seed = RandomSeed();
			Take(design, preset, true);
			DungeonWho.Settle(design, preset, null);
			return Save(design, NewName, folder);
		}

		/// <summary>
		/// Gives a design a ready-made dungeon: all of it, or with <paramref name="whole"/> off only what it is built from and
		/// what its rooms were for.
		/// </summary>
		public static void Take(DungeonDesign design, SuitePreset preset, bool whole)
		{
			DungeonSettings made = preset.MakeSettings();
			if (whole)
			{
				// The rooms somebody drew for this dungeon, and said of it, stay with it.
				List<string> had = design.Settings?.OwnRooms;
				design.Settings = made;
				if (had != null && had.Count > 0)
				{
					made.OwnRooms = new List<string>(had);
				}
				else
				{
					DungeonRoomSets.Give(made);
				}
			}
			else
			{
				design.Settings.Mix = made.Mix;
				design.Settings.Uses = made.Uses;
			}
			if (string.IsNullOrWhiteSpace(design.Description))
			{
				design.Description = preset.About;
			}
		}

		/// <summary>
		/// Gives a design the dungeon of its entrance's land, unless somebody chose what it is built from. One that has no kits
		/// yet keeps the shape somebody gave it.
		/// </summary>
		/// <param name="land">The dungeon that belongs there, or null.</param>
		/// <param name="before">The one that belonged to the entrance it had before, or null: a design that still is that one follows its entrance.</param>
		/// <returns>Whether it took it.</returns>
		public static bool TakeLand(DungeonDesign design, DungeonLandChoice land, SuitePreset before)
		{
			bool follows = before != null && Same(design.Settings, before.MakeSettings());
			SuitePreset preset = land?.Preset;
			if (preset == null || !follows && design.Settings.Mix != null && design.Settings.Mix.Any)
			{
				return false;
			}
			if (follows && design.Description == before.About)
			{
				design.Description = string.Empty;
			}
			DungeonSettings had = design.Settings;
			bool whole = follows || DungeonPresets.Classic.Matches(had) || Same(had, new DungeonSettings());
			Take(design, preset, whole);
			if (whole && land.Seed != 0)
			{
				// The world's cut draws the entrance for this very dungeon.
				design.Seed = (long)land.Seed;
			}
			if (!follows && had.Fits + had.BossFits > 0f)
			{
				// Somebody said already for whom it is.
				design.Settings.Fits = had.Fits;
				design.Settings.FitsWide = had.FitsWide;
				design.Settings.BossFits = had.BossFits;
			}
			return true;
		}

		/// <summary>
		/// The plan of a design as its scene is built, the start room opened towards its entrance. Looking writes nothing to the
		/// design: which entrance it is, is settled when it is built.
		/// </summary>
		public static DungeonPlan PlanOf(DungeonDesign design)
		{
			DungeonDesign copy = UnityEngine.Object.Instantiate(design);
			copy.hideFlags = HideFlags.HideAndDontSave;
			try
			{
				DungeonPlan plan = copy.Generate();
				DungeonWayIn.Open(copy, plan, null);
				return plan;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(copy);
			}
		}

		/// <summary>Whether two dungeons were asked for alike, whichever rooms were drawn for them.</summary>
		private static bool Same(DungeonSettings a, DungeonSettings b)
		{
			(a, b) = (a.Clone(), b.Clone());
			a.OwnRooms = b.OwnRooms = new List<string>();
			return JsonUtility.ToJson(a) == JsonUtility.ToJson(b);
		}

		/// <summary>
		/// A new design for an entrance: the dungeon of its land, with those who live there, linked and named. Null when nothing
		/// says what land it is.
		/// </summary>
		public static DungeonDesign ForEntrance(DungeonPlace place, DungeonPageServices services, List<string> notes, string folder = Folder)
		{
			DungeonLandChoice choice = services.Choose(place);
			if (choice?.Preset == null)
			{
				notes?.Add($"{place}: nothing says what land it is in.");
				return null;
			}
			DungeonDesign design = Create(choice.Preset, folder);
			if (choice.Seed != 0)
			{
				design.Seed = (long)choice.Seed;
			}
			services.Settle(design, choice.Preset, notes);
			DungeonPlaces.Assign(design, place);
			// Nobody chose this number: one whose start room looks out over the land it stands in is better.
			DungeonWayIn.FindSeed(design);
			string name = services.SuggestName(place);
			if (!string.IsNullOrEmpty(name))
			{
				Name(design, name);
				MatchFile(design);
			}
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssetIfDirty(design);
			return design;
		}

		/// <summary>A copy of a design with a seed of its own; it has no place and no scene yet.</summary>
		public static DungeonDesign Copy(DungeonDesign from)
		{
			DungeonDesign copy = UnityEngine.Object.Instantiate(from);
			copy.Template = null;
			copy.Entry = null;
			copy.ScenePath = string.Empty;
			// Another number, other rooms: nothing changed by hand in this one is in that one.
			copy.Hand = new DungeonHandBook();
			copy.HostScene = string.Empty;
			copy.HostSite = string.Empty;
			copy.EntranceFace = string.Empty;
			copy.EntranceSeed = 0;
			copy.Seed = RandomSeed(from.Seed);
			string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(from))?.Replace('\\', '/');
			return Save(copy, NewName + " like " + Title(from), string.IsNullOrEmpty(folder) ? Folder : folder);
		}

		internal static DungeonDesign Save(DungeonDesign design, string name, string folder)
		{
			EnsureFolder(folder);
			string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{FileName(name)}.asset");
			name = Path.GetFileNameWithoutExtension(path);
			design.name = name;
			design.DisplayName = name;
			design.SceneName = name;
			AssetDatabase.CreateAsset(design, path);
			return design;
		}

		/// <summary>
		/// Names a dungeon. Until its scene is built the scene and the design's file take the name too; after that the scene keeps
		/// its own, as the world and the database know it by that.
		/// </summary>
		public static void Name(DungeonDesign design, string name)
		{
			name = (name ?? string.Empty).Trim();
			design.DisplayName = name;
			if (DungeonPlaces.Made(design) || name.Length == 0)
			{
				return;
			}
			design.SceneName = FileName(name);
		}

		/// <summary>Gives the design's file its scene's name, when that is free.</summary>
		public static void MatchFile(DungeonDesign design)
		{
			string path = AssetDatabase.GetAssetPath(design);
			string wanted = FileName(design.SceneName);
			if (string.IsNullOrEmpty(path) || wanted.Length == 0 || Path.GetFileNameWithoutExtension(path) == wanted)
			{
				return;
			}
			string to = $"{Path.GetDirectoryName(path)?.Replace('\\', '/')}/{wanted}.asset";
			if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(to, AssetPathToGUIDOptions.OnlyExistingAssets)))
			{
				AssetDatabase.RenameAsset(path, wanted);
			}
		}

		/// <summary>A name as a file and a scene can have it.</summary>
		public static string FileName(string name)
		{
			var clean = new StringBuilder();
			foreach (char c in (name ?? string.Empty).Trim())
			{
				bool good = char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '\'';
				clean.Append(good ? c : ' ');
			}
			return System.Text.RegularExpressions.Regex.Replace(clean.ToString(), " +", " ").Trim();
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}
	}
}
#endif
