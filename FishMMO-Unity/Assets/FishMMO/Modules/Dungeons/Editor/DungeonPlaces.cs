#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.NameGeneration.Editor;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Somewhere on a planet a dungeon can be: an entrance standing in a world scene, or any point of a globe.</summary>
	public sealed class DungeonPlace
	{
		/// <summary>The world scene the entrance is in; empty for a free place.</summary>
		public string HostScene = string.Empty;
		/// <summary>That scene's asset path; empty for a free place.</summary>
		public string HostScenePath = string.Empty;
		/// <summary>The entrance's site there (<see cref="ScenePointOfInterest.Id"/> as text); empty for an entrance a person placed on no site, and for a free place.</summary>
		public string SiteId = string.Empty;
		/// <summary>The site's name as players see it, or the entrance's own.</summary>
		public string Name = string.Empty;
		/// <summary>What kind of site it is: a dungeon door, a crypt, a cave whose cavern holds the gate.</summary>
		public POIType Kind = POIType.DungeonEntrance;
		/// <summary>Where the entrance stands in its scene, metres; y is metres above the body's sea level in a generated scene.</summary>
		public Vector3 Position;
		/// <summary>Which way the entrance faces in its scene, degrees about +y.</summary>
		public float SceneYaw;

		/// <summary>The planet or moon.</summary>
		public WorldBody Body;
		public double Latitude;
		public double Longitude;
		/// <summary>Which way the entrance faces on the planet, degrees clockwise from north.</summary>
		public float HeadingDegrees;
		/// <summary>The atlas radius the host scene was cut at, km; 0 for the body's own.</summary>
		public double RadiusKm;

		/// <summary>The biome there, or null when nothing says.</summary>
		public BiomeTemplate Biome;
		/// <summary>The naming key of the race the site belongs to (its scene record), or empty.</summary>
		public string Race = string.Empty;

		/// <summary>The dungeon scene the entrance leads to now; empty while it leads nowhere.</summary>
		public string LeadsTo = string.Empty;
		/// <summary>The design that has this entrance, or null.</summary>
		public DungeonDesign Design;

		/// <summary>True for a point of the globe with no entrance.</summary>
		public bool IsFree => string.IsNullOrEmpty(HostScene);
		/// <summary>True when neither a design nor the scene gives the entrance a dungeon yet.</summary>
		public bool IsOpen => Design == null && string.IsNullOrEmpty(LeadsTo);
		/// <summary>The biome's display name, or empty.</summary>
		public string BiomeName => Biome != null ? Biome.ResolvedDisplayName : string.Empty;

		public override string ToString() => IsFree
			? $"{(Body != null ? Body.ResolvedName : "?")} {Latitude:0.###}, {Longitude:0.###}"
			: $"{Name} ({HostScene})";
	}

	/// <summary>
	/// Every place on the atlas a dungeon can belong to, and the link between a world scene's entrance and the dungeon behind it.
	/// </summary>
	/// <remarks>
	/// The entrances are read from the scene files as text, without opening a scene: what an entrance is, where it stands and
	/// which dungeon it names are all there, whoever placed it, and a scene is read again only when its file changes. A scene
	/// is opened only to change an entrance (<see cref="Link"/>).
	/// </remarks>
	public static class DungeonPlaces
	{
		// ── Listing ──────────────────────────────────────────────────

		/// <summary>Every dungeon entrance in every world scene, by scene and then by name.</summary>
		public static List<DungeonPlace> Entrances()
		{
			var places = new List<DungeonPlace>();
			List<DungeonDesign> designs = Designs();
			var dungeons = new HashSet<string>(StringComparer.Ordinal);
			foreach (DungeonDesign design in designs)
			{
				if (!string.IsNullOrEmpty(design.SceneName))
				{
					dungeons.Add(design.SceneName);
				}
			}
			foreach (string path in WorldEditorAssets.WorldScenePaths())
			{
				if (!dungeons.Contains(Path.GetFileNameWithoutExtension(path)))
				{
					places.AddRange(EntrancesIn(path, designs));
				}
			}
			return places;
		}

		/// <summary>The dungeon entrances of one world scene, by name; empty for a scene that is not in the project.</summary>
		public static List<DungeonPlace> EntrancesOf(string sceneName)
		{
			string path = SceneWorldSystems.ScenePath(sceneName);
			return path != null ? EntrancesIn(path, Designs()) : new List<DungeonPlace>();
		}

		/// <summary>The entrance a design is linked to, or null: none chosen, or no longer in its scene.</summary>
		public static DungeonPlace Of(DungeonDesign design)
		{
			return design == null || string.IsNullOrEmpty(design.HostScene) ? null : Find(design.HostScene, design.HostSite);
		}

		/// <summary>An entrance by its scene and site, or null.</summary>
		public static DungeonPlace Find(string hostScene, string siteId)
		{
			return EntrancesOf(hostScene).Find(p => p.SiteId == (siteId ?? string.Empty));
		}

		/// <summary>Any point of a globe, with the biome the planet has there.</summary>
		public static DungeonPlace Free(WorldBody body, double latitude, double longitude, float headingDegrees = 0f)
		{
			return new DungeonPlace
			{
				Body = body,
				Latitude = latitude,
				Longitude = AtlasGeometry.WrapLongitude(longitude),
				HeadingDegrees = headingDegrees,
				Biome = BiomeOnPlanet(body, latitude, longitude),
			};
		}

		/// <summary>The biome a design's dungeon is in: at its entrance, or at its place on the globe. Null when it has neither.</summary>
		public static BiomeTemplate BiomeOf(DungeonDesign design)
		{
			return design == null ? null : (Of(design) ?? Free(design.Body, design.Latitude, design.Longitude)).Biome;
		}

		/// <summary>
		/// The kits a dungeon in a biome is built from (<see cref="BiomeBuildings.DungeonMixFor"/>): the biome's suite, which of
		/// it and how much by the seed. Null when the biome has no kit there is, or none with a roof: then one kit does for all.
		/// </summary>
		public static DungeonMix MixFor(BiomeTemplate biome, long seed)
		{
			if (biome == null)
			{
				return null;
			}
			var known = new Dictionary<string, List<SpaceForm>>(StringComparer.Ordinal);
			// By its address, as designs name it, or by the bare name the lands' own kits have.
			string Address(string kit) => DungeonKitBook.IdOf(kit) == kit ? KitRecipe.AddressOf(kit) : kit;
			List<SpaceForm> Forms(string kit)
			{
				string address = Address(kit);
				if (!known.TryGetValue(address, out List<SpaceForm> forms))
				{
					KitRecipe recipe = DungeonKitBook.Recipe(address);
					DungeonKit asset = recipe == null ? RandomDungeonSuites.Kit(address) : null;
					forms = recipe != null ? new List<SpaceForm> { recipe.Form } : asset != null ? new List<SpaceForm>(asset.Forms) : null;
					known.Add(address, forms);
				}
				return forms;
			}
			BiomeDungeonMix chosen = BiomeBuildings.DungeonMixFor(biome, seed, kit => Forms(kit) != null);
			var mix = new DungeonMix { Changes = chosen.Changes };
			bool roofed = false;
			foreach (BiomeDungeonKit kit in chosen.Kits)
			{
				List<SpaceForm> forms = Forms(kit.Kit);
				if (forms != null)
				{
					// The two lists of places are one list, member for member.
					mix.Kits.Add(new DungeonMixKit(Address(kit.Kit), kit.Share, (MixPlace)(byte)kit.Where, forms.ToArray()));
					roofed |= forms.Exists(f => f != SpaceForm.Open);
				}
			}
			return roofed ? mix : null;
		}

		/// <summary>
		/// The plan of a design as it is baked: with the kits it names, or those of the biome it is in when it names none.
		/// </summary>
		public static DungeonPlan Plan(DungeonDesign design)
		{
			if (design.Settings.Mix != null && design.Settings.Mix.Any)
			{
				return design.Generate();
			}
			DungeonMix mix = MixFor(BiomeOf(design), design.Seed);
			if (mix == null)
			{
				return design.Generate();
			}
			DungeonMix own = design.Settings.Mix;
			design.Settings.Mix = mix;
			try
			{
				return design.Generate();
			}
			finally
			{
				design.Settings.Mix = own;
			}
		}

		/// <summary>Every design in the project.</summary>
		public static List<DungeonDesign> Designs() => WorldEditorAssets.FindAll<DungeonDesign>();

		/// <summary>
		/// Gives a design its place: the body, the layer, the coordinates and heading, and the entrance when it has one. The
		/// caller saves the design; the scene's entrance is linked by the bake.
		/// </summary>
		public static void Assign(DungeonDesign design, DungeonPlace place)
		{
			if (design == null || place == null)
			{
				return;
			}
			design.HostScene = place.HostScene;
			design.HostSite = place.SiteId;
			design.Body = place.Body;
			design.Latitude = place.Latitude;
			design.Longitude = place.Longitude;
			design.HeadingDegrees = place.HeadingDegrees;
			design.Layer = WorldEditorAssets.FindFirst<WorldAtlas>()?.DungeonLayerOf(place.Body);
			EditorUtility.SetDirty(design);
		}

		// ── Naming ───────────────────────────────────────────────────

		/// <summary>
		/// A dungeon name in the sounds of the biome at a place, not used by any scene yet; a different one each time. Null
		/// when nothing can name it (no biome with naming data there).
		/// </summary>
		public static string SuggestName(DungeonPlace place)
		{
			if (place == null)
			{
				return null;
			}
			return SuggestName(place.Body, place.Latitude, place.Longitude, place.Biome, place.Race);
		}

		/// <summary>The same for a point of a globe; <paramref name="biome"/> null asks the planet.</summary>
		public static string SuggestName(WorldBody body, double latitude, double longitude, BiomeTemplate biome = null, string race = null)
		{
			NamingTemplateEditorLoader.EnsureLoaded();
			List<string> taken = TakenNames();
			if (biome == null || biome.Naming == null || !biome.Naming.IsUsable)
			{
				biome = BiomeOnPlanet(body, latitude, longitude);
			}
			if (biome == null || biome.Naming == null || !biome.Naming.IsUsable)
			{
				SuggestedSceneName fallback = GeneratedSceneNames.Suggest(body, WorldEditorAssets.FindFirst<WorldAtlas>()?.DungeonLayerOf(body), latitude, longitude, taken);
				return fallback.Problem == null ? fallback.Name : null;
			}
			var generator = new NameGenerator();
			for (int attempt = 0; attempt < 24; attempt++)
			{
				string candidate = generator.Generate(new DungeonRequest { Biome = biome.Key, Race = string.IsNullOrEmpty(race) ? null : race }).Name;
				if (SceneGeneration.NameProblem(candidate, taken) == null)
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>Every scene name in use, and every name a design has claimed without being baked yet.</summary>
		public static List<string> TakenNames(DungeonDesign except = null)
		{
			List<string> names = SceneGenerator.ExistingSceneNames();
			if (except != null)
			{
				// Its own baked scene is not in its own way.
				names.RemoveAll(n => string.Equals(n, except.SceneName, StringComparison.OrdinalIgnoreCase) && Made(except));
			}
			foreach (DungeonDesign design in Designs())
			{
				if (design != except && !string.IsNullOrEmpty(design.SceneName) && !names.Contains(design.SceneName))
				{
					names.Add(design.SceneName);
				}
			}
			return names;
		}

		/// <summary>Why a design cannot use its scene name, or null when it can.</summary>
		public static string NameProblem(DungeonDesign design) => SceneGeneration.NameProblem(design != null ? design.SceneName : null, TakenNames(design));

		/// <summary>True when the scene of the design's name is one the baker made for it.</summary>
		public static bool Made(DungeonDesign design)
		{
			return design != null && !string.IsNullOrEmpty(design.ScenePath) && File.Exists(design.ScenePath)
				&& string.Equals(Path.GetFileNameWithoutExtension(design.ScenePath), design.SceneName, StringComparison.OrdinalIgnoreCase);
		}

		// ── Links ────────────────────────────────────────────────────

		/// <summary>Answers a cut that lays an entrance again which dungeon it leads to, from the designs.</summary>
		[InitializeOnLoadMethod]
		private static void AnswerCuts() => DungeonEntranceFeature.LinkFor = LinkFor;

		/// <summary>The dungeon behind a site's entrance: its scene name and template, or null while no baked design has it.</summary>
		public static (string dungeonName, DungeonTemplate template)? LinkFor(string sceneName, string siteId)
		{
			if (string.IsNullOrEmpty(sceneName) || string.IsNullOrEmpty(siteId))
			{
				return null;
			}
			foreach (DungeonDesign design in Designs())
			{
				// A design never baked has no scene to lead to.
				if (design.HostSite == siteId && design.HostScene == sceneName && design.Template != null)
				{
					return (design.SceneName, design.Template);
				}
			}
			RandomDungeonDesign random = RandomDungeonEntrances.At(sceneName, siteId);
			DungeonTemplate made = random != null ? RandomDungeonBuilder.TemplateOf(random) : null;
			return made != null ? (random.SceneName, made) : null;
		}

		/// <summary>
		/// The same for a random dungeon: its entrance leads to it. Whoever leaves it comes back to where they came in, so its ways out
		/// need no telling. Returns why it could not, or null.
		/// </summary>
		public static string Link(RandomDungeonDesign design, List<string> notes = null)
		{
			DungeonTemplate template = design != null ? RandomDungeonBuilder.TemplateOf(design) : null;
			if (template == null)
			{
				return "Its scene has not been built yet.";
			}
			string problem = string.IsNullOrEmpty(design.HostScene) ? "It belongs to no entrance." : SetEntrance(design.HostScene, design.HostSite, design.SceneName, template, notes);
			AssetDatabase.SaveAssets();
			return problem;
		}

		/// <summary>
		/// Points a world scene's entrance at a design's dungeon and saves the scene; any other entrance that still led to that
		/// dungeon is emptied. Returns why it could not, or null.
		/// </summary>
		public static string Link(DungeonDesign design, List<string> notes = null)
		{
			if (design == null || string.IsNullOrEmpty(design.SceneName))
			{
				return "The design has no scene name.";
			}
			string problem = null;
			if (!string.IsNullOrEmpty(design.HostScene))
			{
				problem = SetEntrance(design.HostScene, design.HostSite, design.SceneName, design.Template, notes);
			}
			foreach (DungeonPlace place in Entrances())
			{
				if (place.LeadsTo == design.SceneName && (place.HostScene != design.HostScene || place.SiteId != (design.HostSite ?? string.Empty)))
				{
					SetEntrance(place.HostScene, place.SiteId, string.Empty, null, notes);
				}
			}
			SetWaysOut(design, problem == null ? WayBack(design) : null, notes);
			AssetDatabase.SaveAssets();
			return problem;
		}

		/// <summary>Empties every entrance that leads to a design's dungeon.</summary>
		public static void Unlink(DungeonDesign design, List<string> notes = null)
		{
			foreach (DungeonPlace place in Entrances())
			{
				if (design != null && !string.IsNullOrEmpty(design.SceneName) && place.LeadsTo == design.SceneName)
				{
					SetEntrance(place.HostScene, place.SiteId, string.Empty, null, notes);
				}
			}
			if (design != null)
			{
				SetWaysOut(design, null, notes);
			}
		}

		/// <summary>Writes one entrance's dungeon into its scene, opening it only when it is not open and only when something changes.</summary>
		private static string SetEntrance(string sceneName, string siteId, string dungeonName, DungeonTemplate template, List<string> notes)
		{
			string path = SceneWorldSystems.ScenePath(sceneName);
			if (path == null)
			{
				return $"There is no world scene called '{sceneName}' in this project, so its entrance was not linked. A cut of it links the entrance.";
			}
			Scene scene = SceneManager.GetSceneByPath(path);
			bool open = scene.IsValid() && scene.isLoaded;
			if (!open)
			{
				if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && !Application.isBatchMode)
				{
					// Nothing can be opened beside an untitled scene.
					if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
					{
						return "Cancelled while saving open scenes; the entrance was not linked.";
					}
				}
				bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
				scene = EditorSceneManager.OpenScene(path, untitled ? OpenSceneMode.Single : OpenSceneMode.Additive);
			}
			try
			{
				DungeonEntrance entrance = null;
				foreach (GameObject root in scene.GetRootGameObjects())
				{
					foreach (DungeonEntrance found in root.GetComponentsInChildren<DungeonEntrance>(true))
					{
						ScenePointOfInterest site = found.GetComponentInParent<ScenePointOfInterest>(true);
						string id = site != null ? site.Id.ToString(CultureInfo.InvariantCulture) : string.Empty;
						if (id == (siteId ?? string.Empty))
						{
							entrance = found;
						}
					}
				}
				if (entrance == null)
				{
					return string.IsNullOrEmpty(siteId)
						? $"'{sceneName}' has no dungeon entrance outside its sites."
						: $"'{sceneName}' no longer has a dungeon entrance at site {siteId}. Choose another entrance.";
				}
				bool arrives = HasArrival(scene, DungeonEntranceFeature.ArrivalId(sceneName, siteId ?? string.Empty));
				// Its architecture shows what is behind it: another first kit, another entrance.
				WorldAtlasScene entry = string.IsNullOrEmpty(dungeonName) ? null : WorldAtlasScene.Find(sceneName);
				Vector3? spot = null;
				bool anew = entry != null && DungeonEntranceFeature.Restand(entrance.gameObject, AtlasPointsOfInterest.Load(entry.Body, sceneName), siteId ?? string.Empty, SceneGenerator.TerrainFolder(entry.Body, sceneName), notes, out spot);
				if (!anew && entrance.DungeonName == dungeonName && entrance.Template == template && (arrives || string.IsNullOrEmpty(dungeonName)))
				{
					return null;
				}
				if (!arrives || anew)
				{
					Physics.SyncTransforms();
					DungeonEntranceFeature.PlaceArrival(entrance.gameObject, sceneName, siteId ?? string.Empty, near => GroundNear(scene, near), spot);
				}
				DungeonEntranceFeature.Link(entrance, dungeonName, template);
				EditorSceneManager.MarkSceneDirty(scene);
				if (!EditorSceneManager.SaveScene(scene))
				{
					return $"'{path}' could not be saved, so its entrance was not linked.";
				}
				notes?.Add(string.IsNullOrEmpty(dungeonName)
					? $"The entrance at '{entrance.transform.parent?.name ?? entrance.name}' in {sceneName} leads nowhere now."
					: $"The entrance at '{entrance.transform.parent?.name ?? entrance.name}' in {sceneName} leads to '{dungeonName}'.");
				return null;
			}
			finally
			{
				if (!open && SceneManager.sceneCount > 1)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}
		}

		private static bool HasArrival(Scene scene, string id)
		{
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (Array.Exists(root.GetComponentsInChildren<TeleporterDestination>(true), d => d.DestinationID == id))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The solid ground of a scene nearest a height: a cavern's floor before the hill over it, and never another open scene's.</summary>
		private static float? GroundNear(Scene scene, Vector3 near)
		{
			float? best = null;
			foreach (RaycastHit hit in Physics.RaycastAll(near + Vector3.up * 3f, Vector3.down, 15f, ~0, QueryTriggerInteraction.Ignore))
			{
				if (hit.collider.gameObject.scene == scene && (best == null || Mathf.Abs(hit.point.y - near.y) < Mathf.Abs(best.Value - near.y)))
				{
					best = hit.point.y;
				}
			}
			return best;
		}

		// ── The way back ─────────────────────────────────────────────

		/// <summary>
		/// Where a design's ways out lead: the <see cref="TeleporterDestination.DestinationID"/> of the spot in front of its
		/// entrance, the same after a re-cut of the host scene. Null for a dungeon with no entrance.
		/// </summary>
		public static string WayBack(DungeonDesign design)
		{
			return design == null || string.IsNullOrEmpty(design.HostScene) ? null : DungeonEntranceFeature.ArrivalId(design.HostScene, design.HostSite ?? string.Empty);
		}

		/// <summary>Points every way out of an open dungeon scene at a destination, or at nothing. Returns how many changed.</summary>
		public static int SetWaysOut(Scene scene, string destinationId)
		{
			int changed = 0;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name != DungeonAssembler.RootName)
				{
					continue;
				}
				foreach (SceneTeleporter way in root.GetComponentsInChildren<SceneTeleporter>(true))
				{
					if (way.name.StartsWith(DungeonAssembler.WayOutName, StringComparison.Ordinal) && (way.DestinationID ?? string.Empty) != (destinationId ?? string.Empty))
					{
						way.DestinationID = destinationId ?? string.Empty;
						EditorUtility.SetDirty(way);
						changed++;
					}
				}
			}
			return changed;
		}

		/// <summary>The same in a design's saved scene, opened only when its ways out lead elsewhere.</summary>
		private static void SetWaysOut(DungeonDesign design, string destinationId, List<string> notes)
		{
			if (!Made(design))
			{
				return;
			}
			Scene scene = SceneManager.GetSceneByPath(design.ScenePath);
			bool open = scene.IsValid() && scene.isLoaded;
			if (!open)
			{
				if (!string.IsNullOrEmpty(destinationId) && File.ReadAllText(design.ScenePath).Contains("DestinationID: " + destinationId))
				{
					return;
				}
				bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
				scene = EditorSceneManager.OpenScene(design.ScenePath, untitled ? OpenSceneMode.Single : OpenSceneMode.Additive);
			}
			int changed = SetWaysOut(scene, destinationId);
			if (changed > 0)
			{
				EditorSceneManager.MarkSceneDirty(scene);
				EditorSceneManager.SaveScene(scene);
				notes?.Add($"{changed} way(s) out of '{Path.GetFileNameWithoutExtension(design.ScenePath)}' {(string.IsNullOrEmpty(destinationId) ? "lead nowhere now" : "lead back to its entrance")}. Rebuild the world scene details for the servers to know.");
			}
			if (!open && SceneManager.sceneCount > 1)
			{
				EditorSceneManager.CloseScene(scene, true);
			}
		}

		// ── Reading the scenes ───────────────────────────────────────

		private sealed class Found
		{
			public string SiteId = string.Empty, Name = string.Empty, Race = string.Empty, LeadsTo = string.Empty, ObjectName = string.Empty;
			public POIType Kind = POIType.DungeonEntrance;
			public Vector3 Position;
			public Quaternion Rotation = Quaternion.identity;
		}

		private static readonly Dictionary<string, (long stamp, List<Found> found)> read = new Dictionary<string, (long, List<Found>)>(StringComparer.Ordinal);

		private static List<DungeonPlace> EntrancesIn(string scenePath, List<DungeonDesign> designs)
		{
			long stamp = File.GetLastWriteTimeUtc(scenePath).Ticks;
			if (!read.TryGetValue(scenePath, out (long stamp, List<Found> found) kept) || kept.stamp != stamp)
			{
				kept = (stamp, Read(scenePath));
				read[scenePath] = kept;
			}
			var places = new List<DungeonPlace>();
			if (kept.found.Count == 0)
			{
				return places;
			}
			string sceneName = Path.GetFileNameWithoutExtension(scenePath);
			WorldAtlasScene entry = WorldAtlasScene.Find(sceneName);
			foreach (Found found in kept.found)
			{
				var place = new DungeonPlace
				{
					HostScene = sceneName,
					HostScenePath = scenePath,
					SiteId = found.SiteId,
					Name = string.IsNullOrEmpty(found.Name) ? found.ObjectName : found.Name,
					Kind = found.Kind,
					Position = found.Position,
					SceneYaw = Mathf.Repeat(found.Rotation.eulerAngles.y, 360f),
					Race = found.Race,
					LeadsTo = found.LeadsTo,
				};
				Locate(place, entry);
				place.Design = designs.Find(d => d.HostScene == sceneName && (d.HostSite ?? string.Empty) == found.SiteId && !string.IsNullOrEmpty(d.HostSite))
					?? (string.IsNullOrEmpty(found.LeadsTo) ? null : designs.Find(d => d.SceneName == found.LeadsTo));
				places.Add(place);
			}
			places.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
			return places;
		}

		/// <summary>Works out a place's body, coordinates, heading and biome from its scene's atlas entry.</summary>
		public static void Locate(DungeonPlace place, WorldAtlasScene entry)
		{
			if (entry == null)
			{
				return;
			}
			place.Body = entry.Body != null ? entry.Body : SceneWorldSystems.HomeWorld();
			place.RadiusKm = entry.CutRadiusKm;
			double radius = entry.CutRadiusKm > 0f ? entry.CutRadiusKm : PlanetSurface.SceneRadiusKm(place.Body);
			AtlasFootprint footprint = AtlasFootprint.Of(entry);
			double x = place.Position.x / 1000.0, z = place.Position.z / 1000.0;
			AtlasGeometry.FromUnit(AtlasGeometry.SceneToUnit(footprint, x, z, radius), out place.Latitude, out place.Longitude);
			// The planet's north lies this far clockwise of the scene's +Z, so a scene yaw is that much less a bearing.
			place.HeadingDegrees = Mathf.Repeat(place.SceneYaw - AtlasGeometry.NorthBearing(footprint, x, z, radius), 360f);
			NamingTemplateEditorLoader.EnsureLoaded();
			place.Biome = entry.BiomeMap != null ? entry.BiomeMap.Sample(place.Position) : null;
			if (place.Biome == null)
			{
				place.Biome = BiomeOnPlanet(place.Body, place.Latitude, place.Longitude);
			}
		}

		private static BiomeTemplate BiomeOnPlanet(WorldBody body, double latitude, double longitude)
		{
			if (body == null)
			{
				return null;
			}
			NamingTemplateEditorLoader.EnsureLoaded();
			return PlanetClimateField.For(SolarSystemProfile.Resolve(body), body).BiomeAt(latitude, longitude, out _);
		}

		/// <summary>One object of a scene file: which fields it has and what they say, as far as an entrance needs them.</summary>
		private struct Node
		{
			public long Owner, Father;
			public Vector3 Position, Scale;
			public Quaternion Rotation;
		}

		/// <summary>
		/// The entrances in a scene file (YAML text): each component with a DungeonName and a Template, its place through its
		/// parents, and the ScenePointOfInterest it hangs under.
		/// </summary>
		private static List<Found> Read(string path)
		{
			var transforms = new Dictionary<long, Node>();
			var transformOf = new Dictionary<long, long>();
			var names = new Dictionary<long, string>();
			var sites = new Dictionary<long, Found>();
			var entrances = new List<(long owner, string leadsTo)>();

			long id = 0, owner = 0;
			string type = null, leadsTo = null;
			var node = new Node();
			Found site = null;
			bool isSite = false, isEntrance = false;
			void Close()
			{
				if (type == "4" || type == "224")
				{
					transforms[id] = node;
					transformOf[node.Owner] = id;
				}
				else if (isSite)
				{
					sites[owner] = site;
				}
				else if (isEntrance)
				{
					entrances.Add((owner, leadsTo));
				}
			}
			foreach (string line in File.ReadLines(path))
			{
				if (line.StartsWith("--- !u!", StringComparison.Ordinal))
				{
					Close();
					string[] head = line.Substring(7).Split(' ');
					type = head[0];
					id = head.Length > 1 && long.TryParse(head[1].TrimStart('&'), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : 0;
					owner = 0;
					leadsTo = null;
					isSite = isEntrance = false;
					site = type == "114" ? new Found() : null;
					node = new Node { Rotation = Quaternion.identity, Scale = Vector3.one };
					continue;
				}
				if (line.Length < 4 || line[0] != ' ' || line[1] != ' ' || line[2] == ' ' || line[2] == '-')
				{
					continue;
				}
				int colon = line.IndexOf(':');
				if (colon < 0)
				{
					continue;
				}
				string key = line.Substring(2, colon - 2), value = line.Substring(colon + 1).Trim();
				if (type == "1")
				{
					if (key == "m_Name")
					{
						names[id] = Text(value);
					}
				}
				else if (type == "4" || type == "224")
				{
					switch (key)
					{
						case "m_GameObject": node.Owner = Reference(value); break;
						case "m_Father": node.Father = Reference(value); break;
						case "m_LocalPosition": node.Position = Vector(value); break;
						case "m_LocalScale": node.Scale = Vector(value); break;
						case "m_LocalRotation":
							Vector4 q = Vector4Of(value);
							node.Rotation = new Quaternion(q.x, q.y, q.z, q.w);
							break;
					}
				}
				else if (type == "114")
				{
					switch (key)
					{
						case "m_GameObject": owner = Reference(value); break;
						case "Id": site.SiteId = value; break;
						case "Kind": site.Kind = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int kind) ? (POIType)kind : POIType.Any; break;
						case "PointName": site.Name = Text(value); break;
						case "Race": site.Race = Text(value); break;
						case "HoldsDungeon": isSite = true; break;
						case "DungeonName": leadsTo = Text(value); break;
						case "Template": isEntrance = leadsTo != null; break;
					}
				}
			}
			Close();

			var found = new List<Found>();
			foreach ((long entranceOwner, string dungeon) in entrances)
			{
				names.TryGetValue(entranceOwner, out string objectName);
				var entrance = new Found { LeadsTo = dungeon, ObjectName = objectName ?? string.Empty };
				if (!transformOf.TryGetValue(entranceOwner, out long at))
				{
					continue;
				}
				Matrix4x4 matrix = Matrix4x4.identity;
				Quaternion rotation = Quaternion.identity;
				for (int depth = 0; at != 0 && depth < 64 && transforms.TryGetValue(at, out Node step); depth++, at = step.Father)
				{
					matrix = Matrix4x4.TRS(step.Position, step.Rotation, step.Scale) * matrix;
					rotation = step.Rotation * rotation;
					if (entrance.SiteId.Length == 0 && sites.TryGetValue(step.Owner, out Found holder))
					{
						entrance.SiteId = holder.SiteId;
						entrance.Name = holder.Name;
						entrance.Kind = holder.Kind;
						entrance.Race = holder.Race;
					}
				}
				entrance.Position = matrix.GetColumn(3);
				entrance.Rotation = rotation;
				found.Add(entrance);
			}
			return found;
		}

		private static string Text(string value)
		{
			if (value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'')
			{
				return value.Substring(1, value.Length - 2).Replace("''", "'");
			}
			if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
			{
				return System.Text.RegularExpressions.Regex.Unescape(value.Substring(1, value.Length - 2));
			}
			return value;
		}

		/// <summary>The file id in <c>{fileID: 123}</c>, 0 for none.</summary>
		private static long Reference(string value)
		{
			int start = value.IndexOf("fileID:", StringComparison.Ordinal);
			if (start < 0)
			{
				return 0;
			}
			start += 7;
			int end = value.IndexOfAny(new[] { ',', '}' }, start);
			return end > start && long.TryParse(value.Substring(start, end - start).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;
		}

		private static Vector3 Vector(string value) => Vector4Of(value);

		/// <summary>The numbers in <c>{x: 1, y: 2, z: 3, w: 4}</c>, in order.</summary>
		private static Vector4 Vector4Of(string value)
		{
			var result = Vector4.zero;
			string[] parts = value.Trim('{', '}').Split(',');
			for (int i = 0; i < parts.Length && i < 4; i++)
			{
				int colon = parts[i].IndexOf(':');
				if (colon >= 0 && float.TryParse(parts[i].Substring(colon + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
				{
					result[i] = number;
				}
			}
			return result;
		}
	}
}
#endif
