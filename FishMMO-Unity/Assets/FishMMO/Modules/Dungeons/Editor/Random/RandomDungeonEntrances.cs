#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;
using Debug = UnityEngine.Debug;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Gives the dungeon entrances of cut world scenes their dungeons: for each one that has none a random design that suits its
	/// biome and starts in the kit the entrance wears, with its scene and template, and the link between the two.
	/// </summary>
	/// <remarks>
	/// Safe to run again: an entrance keeps the dungeon it has, and that is built anew. One made for it on the Dungeons page by hand is left alone.
	/// From the command line, with <c>-batchmode -executeMethod FishMMO.Shared.Dungeons.RandomDungeonEntrances.FromCommandLine
	/// -dungeonScenes "One,Two"</c>; <c>-dungeonSeeds</c> also tries each from that many seeds. Lines start "[Entrances]", then OK, FAILED or
	/// NOTE where it is one. The world scene details are not rebuilt by the command line: the re-cut's last steps do it.
	/// </remarks>
	public static class RandomDungeonEntrances
	{
		private const string Log = "[Entrances]";

		public static void FromCommandLine()
		{
			int code = 1;
			try
			{
				var scenes = new List<string>();
				foreach (string part in (Argument("-dungeonScenes") ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
				{
					scenes.Add(part.Trim());
				}
				int.TryParse(Argument("-dungeonSeeds"), out int seeds);
				code = scenes.Count > 0 && Open(scenes, seeds) ? 0 : 2;
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				Debug.Log($"{Log} FAILED {e.GetType().Name}: {e.Message}");
			}
			EditorApplication.Exit(code);
		}

		private static string Argument(string name)
		{
			string[] all = Environment.GetCommandLineArgs();
			int at = Array.IndexOf(all, name);
			return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
		}

		/// <summary>Every entrance of the scenes gets its dungeon. False when one of them still leads nowhere.</summary>
		/// <param name="seeds">How many dungeons of each are then made and walked through; 0 for none.</param>
		/// <param name="report">Gets a line for each entrance, and each thing worth knowing about it.</param>
		/// <param name="going">Told which entrance is next and how much is done; false stops before it.</param>
		public static bool Open(IReadOnlyList<string> scenes, int seeds = 0, List<string> report = null, Func<string, float, bool> going = null)
		{
			bool fine = true, deferred = NetworkedSceneFinish.DeferNetworkContent;
			// Once at the end does for all.
			NetworkedSceneFinish.DeferNetworkContent = true;
			var made = new List<(string name, string path)>();
			try
			{
				foreach (string scene in scenes)
				{
					List<DungeonPlace> places = DungeonPlaces.EntrancesOf(scene);
					Debug.Log($"{Log} {scene}: {places.Count} entrances.");
					int next = 0;
					foreach (DungeonPlace place in places)
					{
						if (going != null && !going(place.Name, next++ / (float)places.Count))
						{
							report?.Add("Stopped. The entrances after this keep what they had.");
							return false;
						}
						var notes = new List<string>();
						var clock = Stopwatch.StartNew();
						string path = null, problem;
						try
						{
							problem = Open(place, notes, out path);
						}
						catch (Exception e)
						{
							Debug.LogException(e);
							problem = e.Message;
						}
						notes.ForEach(note => Debug.Log($"{Log} NOTE {place}: {note}"));
						Debug.Log(problem == null ? $"{Log} OK {place}: {Words(place, path)} {clock.Elapsed.TotalSeconds:0} s." : $"{Log} FAILED {place}: {problem}");
						report?.Add(problem == null ? $"{place.Name} {Words(place, path)}" : $"{place.Name} leads nowhere yet: {problem}");
						notes.ForEach(note => report?.Add($"{place.Name}: {note}"));
						fine &= problem == null;
						if (problem == null && path != null)
						{
							made.Add((place.Name, path));
						}
					}
				}
			}
			finally
			{
				NetworkedSceneFinish.DeferNetworkContent = deferred;
			}
			if (seeds > 0)
			{
				foreach ((string name, string path) in made)
				{
					fine &= RandomDungeonBatch.Seeds(name, path, seeds);
				}
			}
			Debug.Log($"{Log} {(fine ? "OK all of them" : "FAILED, see above")}.");
			return fine;
		}

		/// <summary>One entrance gets its dungeon. Returns why it could not, or null.</summary>
		/// <param name="path">The design's asset; null for an entrance that has an authored dungeon, which is left as it is.</param>
		public static string Open(DungeonPlace place, List<string> notes, out string path)
		{
			path = null;
			if (place == null || string.IsNullOrEmpty(place.HostScene) || string.IsNullOrEmpty(place.SiteId))
			{
				return "It is not at a site of a world scene.";
			}
			if (place.Design != null)
			{
				notes?.Add($"It leads to {place.Design.SceneName}, which was made by hand.");
				return null;
			}
			RandomDungeonDesign design = At(place.HostScene, place.SiteId);
			if (design == null && !string.IsNullOrEmpty(place.LeadsTo))
			{
				notes?.Add($"It leads to {place.LeadsTo} already.");
				return null;
			}
			string biome = place.Biome != null ? place.Biome.name : null;
			if (design == null)
			{
				WorldEditorAssets.EnsureFolder(RandomDungeonBuilder.DesignsFolder);
				design = ScriptableObject.CreateInstance<RandomDungeonDesign>();
				design.SceneName = SceneNameFor(place);
				design.DisplayName = place.Name;
				design.Variants = new List<RandomDungeonVariant>();
				design.SuiteBiome = biome;
				AssetDatabase.CreateAsset(design, AssetDatabase.GenerateUniqueAssetPath($"{RandomDungeonBuilder.DesignsFolder}/{DungeonDesignLibrary.FileName(design.SceneName)}.asset"));
			}
			path = AssetDatabase.GetAssetPath(design);
			string problem = RandomDungeonSuites.ForEntrance(design, biome, place.HostScene, place.SiteId, notes);
			if (problem != null)
			{
				return problem;
			}
			if (string.IsNullOrWhiteSpace(design.Description))
			{
				design.Description = DungeonEntrancePick.For(biome, place.HostScene, place.SiteId)?.Preset.About;
			}
			// Whoever lives there has room, whatever size its people were thought to be.
			design.Variants.ForEach(variant => RandomDungeonWho.Fit(design, variant));
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssetIfDirty(design);
			RandomDungeonBuildResult built = RandomDungeonBuilder.Build(design, false);
			notes?.AddRange(built.Notes);
			if (!built.Success)
			{
				return built.Problem;
			}
			// The scenes that were opened may have unloaded it.
			design = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path);
			DungeonRandomLibrary.Remember(design);
			return DungeonPlaces.Link(design, notes);
		}

		/// <summary>The random design made for an entrance, or null.</summary>
		public static RandomDungeonDesign At(string hostScene, string siteId)
			=> string.IsNullOrEmpty(hostScene) || string.IsNullOrEmpty(siteId) ? null : RandomDungeonBuilder.Designs().Find(design => design.HostScene == hostScene && design.HostSite == siteId);

		/// <summary>Its scene is called what the place is, so that everybody reads one name on the map, at the door and inside.</summary>
		private static string SceneNameFor(DungeonPlace place)
		{
			List<string> taken = DungeonPlaces.TakenNames();
			foreach (RandomDungeonDesign other in RandomDungeonBuilder.Designs())
			{
				taken.Add(other.SceneName);
			}
			string wanted = DungeonDesignLibrary.FileName(place.Name), name = wanted;
			for (int i = 2; SceneGeneration.NameProblem(name, taken) != null && i < 100; i++)
			{
				name = i == 2 ? $"{wanted} Depths" : $"{wanted} Depths {i - 1}";
			}
			return name;
		}

		private static string Words(DungeonPlace place, string path)
		{
			RandomDungeonDesign design = path != null ? AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path) : null;
			if (design == null || design.Variants.Count == 0)
			{
				return "kept.";
			}
			RandomDungeonVariant inside = design.Variants[0];
			DungeonEntrancePick.Choice door = DungeonEntrancePick.For(place.Biome != null ? place.Biome.name : null, place.HostScene, place.SiteId);
			DungeonMixKit first = inside.Settings.Mix.Kits.Find(kit => kit.Where == MixPlace.Start) ?? inside.Settings.Mix.Kits[0];
			bool agree = door.StartKit == first.Kit && door.Biome == design.SuiteBiome;
			return $"leads to '{design.SceneName}': \"{inside.Name}\" of {design.SuiteBiome} (the land there is {(place.Biome != null ? place.Biome.name : "not known")}); door {door.Face} in {door.StartKit}, "
				+ $"inside begins in {first.Kit}{(agree ? string.Empty : ", WHICH DOES NOT MATCH")}; {inside.Kits.Count} kits, {inside.Settings.Floors} floors, {inside.Settings.Areas} great areas, scale {DungeonScale.Of(inside.Settings):0.##}, "
				+ $"{inside.Dwellers.Creatures.Count} creatures, {inside.Dwellers.Champions.Count} champions, {inside.Dwellers.Bosses.Count} bosses.";
		}
	}
}
#endif
