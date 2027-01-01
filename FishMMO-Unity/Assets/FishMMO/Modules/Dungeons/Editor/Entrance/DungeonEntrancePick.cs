#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Structures;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Which dungeon and which entrance belong to a place in the world. The world's cut asks before there is a dungeon, the
	/// Dungeons page when one is made, so the door and what is behind it agree whichever comes first.
	/// </summary>
	/// <remarks>
	/// The same place gives the same answer on every machine and every run: it is worked out from the scene's name, the site's
	/// number and the biome's suite, with the project's own hash and whole numbers.
	/// </remarks>
	public static class DungeonEntrancePick
	{
		/// <summary>How far from the entrance another biome still counts as next door, metres.</summary>
		private const float NextDoor = 140f;

		private const ulong PresetSalt = 0x50524553UL, FaceSalt = 0x46414345UL, NeighbourSalt = 0x4E454947UL;

		public sealed class Choice
		{
			/// <summary>The biome whose suite it is from: the site's own, or the one that stood in for it (see <see cref="Note"/>).</summary>
			public string Biome;
			/// <summary>The ready-made dungeon. A copy: it can be changed freely.</summary>
			public SuitePreset Preset;
			/// <summary>
			/// The entrance's number, and the dungeon's: made from the preset with this seed the dungeon starts in
			/// <see cref="StartKit"/>, which the entrance wears.
			/// </summary>
			public ulong Seed;
			/// <summary>The structure type of its entrance, "entrance.*".</summary>
			public string Face;

			/// <summary>The address of the kit the dungeon starts in.</summary>
			public string StartKit;
			/// <summary>How much bigger than usual it is built.</summary>
			public float Scale = 1f;
			/// <summary>The biome next door whose kit is found deeper in, or empty.</summary>
			public string Neighbour = string.Empty;
			/// <summary>What a person should know about the choice, in plain words; empty when there is nothing to say.</summary>
			public string Note = string.Empty;
		}

		/// <summary>What the entrance at a site leads to. Null only when there is no suite at all.</summary>
		/// <param name="biome">The biome's asset name there; empty when nobody knows.</param>
		/// <param name="hostScene">The world scene's name.</param>
		/// <param name="siteId">The site's number there as text; empty for an entrance on no site.</param>
		public static Choice For(string biome, string hostScene, string siteId)
		{
			Choice choice = For(biome, hostScene, siteId, null);
			if (choice != null && choice.Face != null)
			{
				// Where the scene is cut its ground is known, and has the last word.
				choice.Face = DungeonEntranceBuilder.FaceAt(hostScene, siteId, choice) ?? choice.Face;
			}
			return choice;
		}

		/// <summary>The same with the ground it stands against, where that is known: an entrance that does not fit it is passed over.</summary>
		/// <param name="near">Biomes next door, by asset name; null looks them up on the scene's map.</param>
		public static Choice For(string biome, string hostScene, string siteId, EntranceGround? ground, IReadOnlyList<string> near = null)
		{
			var choice = new Choice { Biome = biome, Seed = SeedOf(hostScene, siteId) };
			if (string.IsNullOrEmpty(biome) || BiomeSuites.Find(biome) == null && DungeonSuiteBuilder.Load(biome) == null)
			{
				choice.Biome = MostCommon(hostScene);
				choice.Note = string.IsNullOrEmpty(biome)
					? "The biome at this entrance is not known"
					: $"There are no dungeons for the biome {biome} yet";
				if (choice.Biome == null)
				{
					choice.Biome = BiomeSuites.All.Count > 0 ? BiomeSuites.All[(int)(choice.Seed % (ulong)BiomeSuites.All.Count)].Biome : null;
					choice.Note += $", and neither is any other of {Named(hostScene)}. {choice.Biome} was drawn for it: check that it suits the place.";
				}
				else
				{
					choice.Note += $". {choice.Biome} was taken, the most common one in {Named(hostScene)}.";
				}
			}
			List<SuitePreset> presets = PresetsOf(choice.Biome);
			SuitePreset picked = presets == null ? null : DungeonSuite.Pick(presets, DungeonRandom.Mix(choice.Seed, PresetSalt));
			if (picked == null)
			{
				return null;
			}
			choice.Preset = picked.Clone();
			Blend(choice, near ?? NextTo(choice.Biome, hostScene, siteId));
			choice.StartKit = StartKit(choice.Preset.Settings, choice.Seed);
			choice.Scale = DungeonScale.Of(choice.Preset.Settings);
			choice.Face = FaceFor(choice.StartKit, choice.Seed, ground);
			return choice;
		}

		// ── The entrance's kind ──────────────────────────────────────

		/// <summary>The entrances that suit the kit a dungeon starts in, those of its land first: their structure types and their names.</summary>
		public static IReadOnlyList<(string type, string name)> Faces(string startKitAddress)
		{
			Read(startKitAddress, out EntranceForm form, out string words);
			var faces = new List<(string, string)>();
			foreach (EntranceFace face in EntranceFaces.For(form, words))
			{
				faces.Add((face.Type, face.Name));
			}
			return faces;
		}

		/// <summary>
		/// The entrance a number turns into for a kit. The kinds are drawn in one order whatever the ground is, and the first
		/// that fits it is taken: finding out about the ground changes the choice only where it has to.
		/// </summary>
		/// <param name="fits">What else it has to pass, its size for one; null takes any.</param>
		public static string FaceFor(string startKitAddress, ulong seed, EntranceGround? ground = null, Func<EntranceFace, bool> fits = null)
		{
			Read(startKitAddress, out EntranceForm form, out string words);
			List<EntranceFace> left = EntranceFaces.For(form, words);
			ulong roll = DungeonRandom.Mix(seed, FaceSalt);
			while (left.Count > 0)
			{
				int whole = 0;
				foreach (EntranceFace face in left)
				{
					whole += face.Weight;
				}
				int at = (int)(roll % (ulong)whole), next = 0;
				while (at >= left[next].Weight)
				{
					at -= left[next++].Weight;
				}
				// A place in the world has something behind it more often than not.
				if (left[next].Stands(ground ?? EntranceGround.Hill) && (fits == null || fits(left[next])))
				{
					return left[next].Type;
				}
				left.RemoveAt(next);
				roll = DungeonRandom.Mix(roll, FaceSalt);
			}
			return null;
		}

		/// <summary>The kit a dungeon with these settings and this seed starts in: what its entrance wears. Empty when it names none.</summary>
		public static string StartKit(DungeonSettings settings, ulong seed)
		{
			return settings == null ? string.Empty : StartKit(DungeonGenerator.Generate(settings.Clone(), seed));
		}

		/// <summary>The kit a plan starts in, or empty.</summary>
		public static string StartKit(DungeonPlan plan)
		{
			List<string> names = plan?.Settings?.Mix?.Names();
			if (names == null || names.Count == 0 || plan.StartSpace < 0)
			{
				return string.Empty;
			}
			int kit = plan.Spaces[plan.StartSpace].Kit;
			return kit >= 0 && kit < names.Count ? names[kit] : string.Empty;
		}

		/// <summary>What decides which entrances suit a kit: its form, and the shape of its walls and its land in words.</summary>
		private static void Read(string address, out EntranceForm form, out string words)
		{
			KitRecipe recipe = RecipeOf(address);
			form = recipe == null ? EntranceForm.Built : (EntranceForm)(byte)recipe.Form;
			words = recipe == null ? address ?? string.Empty : recipe.Walls + " " + string.Join(" ", recipe.Lands);
		}

		/// <summary>The recipe at a kit's address, or null.</summary>
		public static KitRecipe RecipeOf(string address)
		{
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (KitRecipe recipe in suite.Recipes)
				{
					if (recipe.Address == address || recipe.Id == address)
					{
						return recipe;
					}
				}
			}
			return null;
		}

		// ── The place ────────────────────────────────────────────────

		/// <summary>A number for a site, never 0: 0 means that nobody chose one.</summary>
		public static ulong SeedOf(string hostScene, string siteId)
		{
			ulong hash = 14695981039346656037UL;
			foreach (char c in (hostScene ?? string.Empty) + "\n" + (siteId ?? string.Empty))
			{
				hash = (hash ^ c) * 1099511628211UL;
			}
			// A design keeps its seed as a signed number and shows it: a short one can be read and typed.
			hash = DungeonRandom.Mix(hash, 0UL) >> 24;
			return hash == 0UL ? 1UL : hash;
		}

		private static List<SuitePreset> PresetsOf(string biome)
		{
			if (string.IsNullOrEmpty(biome))
			{
				return null;
			}
			DungeonSuite asset = DungeonSuiteBuilder.Load(biome);
			return asset != null && asset.Presets.Count > 0 ? asset.Presets : BiomeSuites.Find(biome)?.Presets;
		}

		private static string Named(string scene) => string.IsNullOrEmpty(scene) ? "its scene" : scene;

		private static SceneBiomeMap MapOf(string scene)
		{
			WorldAtlasScene entry = string.IsNullOrEmpty(scene) ? null : WorldAtlasScene.Find(scene);
			return entry != null ? entry.BiomeMap : null;
		}

		/// <summary>The biome with a suite that covers most of a scene, or null.</summary>
		public static string MostCommon(string scene)
		{
			SceneBiomeMap map = MapOf(scene);
			if (map == null || map.BiomeIDs == null)
			{
				return null;
			}
			var counts = new SortedDictionary<int, int>();
			foreach (int id in map.BiomeIDs)
			{
				counts.TryGetValue(id, out int count);
				counts[id] = count + 1;
			}
			string best = null;
			int most = 0;
			foreach (KeyValuePair<int, int> pair in counts)
			{
				if (pair.Value > most && BiomeRegistry.TryGetByID(pair.Key, out BiomeTemplate biome) && biome != null && BiomeSuites.Find(biome.name) != null)
				{
					best = biome.name;
					most = pair.Value;
				}
			}
			return best;
		}

		/// <summary>The other biomes round a site, the nearest first.</summary>
		private static List<string> NextTo(string biome, string scene, string siteId)
		{
			var found = new List<string>();
			SceneBiomeMap map = MapOf(scene);
			DungeonPlace place = map == null || string.IsNullOrEmpty(siteId) ? null : DungeonPlaces.Find(scene, siteId);
			return place == null ? found : NextTo(biome, map, place.Position);
		}

		/// <summary>The other biomes round a point of a scene, the nearest first.</summary>
		public static List<string> NextTo(string biome, SceneBiomeMap map, Vector3 at)
		{
			var found = new List<string>();
			for (int ring = 1; map != null && ring <= 5; ring++)
			{
				for (int step = 0; step < 16; step++)
				{
					float angle = step * Mathf.PI / 8f, far = NextDoor * ring / 5f;
					BiomeTemplate there = map.Sample(at + new Vector3(Mathf.Sin(angle) * far, 0f, Mathf.Cos(angle) * far));
					if (there != null && there.name != biome && !found.Contains(there.name) && BiomeSuites.Find(there.name) != null)
					{
						found.Add(there.name);
					}
				}
			}
			return found;
		}

		/// <summary>
		/// Another ready-made dungeon of the choice's biome for the same door, where the one drawn is behind another entrance
		/// already: no two entrances of one land lead to the same halls while the land has others left. The door stays as it is,
		/// so the new dungeon starts in the kit the door wears, which is added to it where it has none.
		/// </summary>
		/// <param name="taken">The names of the ready-made dungeons that other entrances have.</param>
		/// <param name="near">Biomes next door, by asset name; null looks them up on the scene's map.</param>
		/// <returns>Whether the choice changed: not when it was free, nor when every one of the biome is taken.</returns>
		public static bool Another(Choice choice, ICollection<string> taken, string hostScene, string siteId, IReadOnlyList<string> near = null)
		{
			if (choice?.Preset == null || taken == null || !taken.Contains(choice.Preset.Name))
			{
				return false;
			}
			var free = new List<SuitePreset>();
			foreach (SuitePreset preset in PresetsOf(choice.Biome) ?? new List<SuitePreset>())
			{
				if (preset != null && preset.Settings?.Mix != null && !taken.Contains(preset.Name))
				{
					free.Add(preset);
				}
			}
			// The door has the size its first dungeon was built at: one of that size is better behind it.
			List<SuitePreset> alike = free.FindAll(preset => Mathf.Approximately(DungeonScale.Of(preset.Settings), choice.Scale));
			SuitePreset picked = DungeonSuite.Pick(alike.Count > 0 ? alike : free, DungeonRandom.Mix(choice.Seed, PresetSalt));
			if (picked == null)
			{
				return false;
			}
			choice.Preset = picked.Clone();
			choice.Neighbour = string.Empty;
			DungeonMix mix = choice.Preset.Settings.Mix;
			if (!string.IsNullOrEmpty(choice.StartKit) && !mix.Kits.Exists(kit => kit.Kit == choice.StartKit))
			{
				float whole = 0f;
				foreach (DungeonMixKit own in mix.Kits)
				{
					whole += own.Share;
				}
				if (mix.Kits.Count >= DungeonMix.MostKits)
				{
					mix.Kits.RemoveAt(mix.Kits.Count - 1);
				}
				KitRecipe recipe = RecipeOf(choice.StartKit);
				mix.Kits.Add(recipe != null
					? new DungeonMixKit(choice.StartKit, whole * 0.15f, MixPlace.Start, recipe.Form)
					: new DungeonMixKit(choice.StartKit, whole * 0.15f, MixPlace.Start));
				mix.Changes = Math.Min(DungeonMix.MostChanges, mix.Changes + 1);
			}
			Blend(choice, near ?? NextTo(choice.Biome, hostScene, siteId));
			return true;
		}

		/// <summary>Near a border a stretch of what the land next door is made of follows deeper in; never at the door, which is the site's own.</summary>
		private static void Blend(Choice choice, IReadOnlyList<string> near)
		{
			if (near == null || near.Count == 0 || choice.Preset.Settings.Mix == null || choice.Preset.Settings.Mix.Kits.Count >= DungeonMix.MostKits)
			{
				return;
			}
			BiomeSuite other = BiomeSuites.Find(near[0]);
			var kits = new List<KitRecipe>();
			foreach (KitRecipe recipe in other?.Recipes ?? new List<KitRecipe>())
			{
				// Underground nobody comes out under another sky.
				if (recipe.Form != SpaceForm.Open)
				{
					kits.Add(recipe);
				}
			}
			if (kits.Count == 0)
			{
				return;
			}
			KitRecipe kit = kits[(int)(DungeonRandom.Mix(choice.Seed, NeighbourSalt) % (ulong)kits.Count)];
			DungeonMix mix = choice.Preset.Settings.Mix;
			float whole = 0f;
			foreach (DungeonMixKit own in mix.Kits)
			{
				whole += own.Share;
			}
			mix.Kits.Add(new DungeonMixKit(kit.Address, whole * 0.2f, MixPlace.Deep, kit.Form));
			mix.Changes = Math.Min(DungeonMix.MostChanges, mix.Changes + 1);
			choice.Neighbour = other.Biome;
		}
	}
}
#endif
