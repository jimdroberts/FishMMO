using System;
using System.Collections.Generic;
using FishMMO.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// The settlements of every loaded scene, read from the scene itself: each <see cref="ScenePointOfInterest"/> whose kind
	/// has the <see cref="PointOfInterestTraits.Settlement"/> trait. Built on both peers, per loaded scene (keyed by its
	/// handle, so each stacked copy is registered on its own), and holding nothing that changes: who holds a site now is
	/// <see cref="SettlementStates"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only the generated "Points of Interest" root is searched (a root carrying <see cref="ScenePointOfInterestSettings"/>,
	/// or named <see cref="PointsOfInterestRootName"/>), where the scene generator puts every site; walking a whole world
	/// scene's hierarchy at each copy's load would cost far more and find nothing else. That root is in both builds, server
	/// and client alike, and so are its sites.
	/// </para>
	/// <para>
	/// The site's biome and climate variant (for naming a town anew in its holder's style) are read from the scene's POI
	/// asset (<see cref="ScenePointOfInterestSettings.Points"/>) when the root carries it.
	/// </para>
	/// <para>Main thread only.</para>
	/// </remarks>
	public static class SettlementRegistry
	{
		/// <summary>The name the scene generator gives the root its sites are under.</summary>
		public const string PointsOfInterestRootName = "Points of Interest";

		private sealed class SceneSites
		{
			public string SceneName;
			public readonly List<SettlementSite> Sites = new List<SettlementSite>();
			public readonly Dictionary<int, SettlementSite> ById = new Dictionary<int, SettlementSite>();
		}

		private static readonly Dictionary<int, SceneSites> scenes = new Dictionary<int, SceneSites>();
		private static readonly IReadOnlyList<SettlementSite> none = Array.Empty<SettlementSite>();

		/// <summary>Raised after a scene is registered (its handle).</summary>
		public static event Action<int> OnRegistered;

		/// <summary>Raised after a scene is unregistered (its handle).</summary>
		public static event Action<int> OnUnregistered;

		/// <summary>Forgets everything; for tests and shutdown.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Clear()
		{
			scenes.Clear();
		}

		/// <summary>
		/// Reads a loaded scene's settlements. Registering a scene again reads it again (the old list is replaced), so a
		/// caller that cannot tell whether another already did may simply call it.
		/// </summary>
		public static void Register(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return;
			}
			Register(HandleOf(scene), scene.name, scene.GetRootGameObjects());
		}

		/// <summary>Reads the settlements under the given scene roots; what <see cref="Register(Scene)"/> does with a scene's.</summary>
		internal static void Register(int sceneHandle, string sceneName, IReadOnlyList<GameObject> roots)
		{
			var entry = new SceneSites { SceneName = sceneName ?? string.Empty };
			Scan(roots, entry.Sites);
			foreach (SettlementSite site in entry.Sites)
			{
				entry.ById[site.SiteId] = site;
			}
			scenes[sceneHandle] = entry;
			OnRegistered?.Invoke(sceneHandle);
		}

		/// <summary>Forgets a scene, as it unloads.</summary>
		public static void Unregister(Scene scene) => Unregister(HandleOf(scene));

		/// <summary>The registry's key for a scene: its handle's raw value (a handle no longer converts to an int by itself).</summary>
		public static int HandleOf(Scene scene) => unchecked((int)scene.handle.GetRawData());

		/// <summary>Forgets a scene by its handle.</summary>
		public static void Unregister(int sceneHandle)
		{
			if (scenes.Remove(sceneHandle))
			{
				OnUnregistered?.Invoke(sceneHandle);
			}
		}

		/// <summary>Whether a scene is registered.</summary>
		public static bool IsRegistered(int sceneHandle) => scenes.ContainsKey(sceneHandle);

		/// <summary>The name of a registered scene, or null.</summary>
		public static string SceneNameOf(int sceneHandle) => scenes.TryGetValue(sceneHandle, out SceneSites entry) ? entry.SceneName : null;

		/// <summary>A registered scene's settlements in hierarchy order (the same on every peer); empty when unknown.</summary>
		public static IReadOnlyList<SettlementSite> Sites(int sceneHandle)
			=> scenes.TryGetValue(sceneHandle, out SceneSites entry) ? entry.Sites : none;

		/// <summary>A settlement of a registered scene by its id.</summary>
		public static bool TryGet(int sceneHandle, int siteId, out SettlementSite site)
		{
			site = null;
			return scenes.TryGetValue(sceneHandle, out SceneSites entry) && entry.ById.TryGetValue(siteId, out site);
		}

		/// <summary>
		/// The settlement whose footprint (its radius, across the ground) holds a position; the one with the nearest anchor
		/// when footprints overlap.
		/// </summary>
		public static bool TryFindContaining(int sceneHandle, Vector3 position, out SettlementSite site)
		{
			site = null;
			return scenes.TryGetValue(sceneHandle, out SceneSites entry) && TryFindContaining(entry.Sites, position, out site);
		}

		/// <summary>
		/// The settlements of a scene by its name: those of any registered copy (every copy of a scene holds the same sites).
		/// </summary>
		public static bool TryGetSites(string sceneName, out IReadOnlyList<SettlementSite> sites)
		{
			if (TryGetEntry(sceneName, out SceneSites entry))
			{
				sites = entry.Sites;
				return true;
			}
			sites = none;
			return false;
		}

		/// <summary>A settlement of a scene, named by the scene's name.</summary>
		public static bool TryGet(string sceneName, int siteId, out SettlementSite site)
		{
			site = null;
			return TryGetEntry(sceneName, out SceneSites entry) && entry.ById.TryGetValue(siteId, out site);
		}

		/// <summary><see cref="TryFindContaining(int, Vector3, out SettlementSite)"/> for a scene named by its name.</summary>
		public static bool TryFindContaining(string sceneName, Vector3 position, out SettlementSite site)
		{
			site = null;
			return TryGetEntry(sceneName, out SceneSites entry) && TryFindContaining(entry.Sites, position, out site);
		}

		/// <summary>The settlement of a list whose footprint holds a position, nearest anchor first.</summary>
		public static bool TryFindContaining(IReadOnlyList<SettlementSite> sites, Vector3 position, out SettlementSite site)
		{
			site = null;
			if (sites == null)
			{
				return false;
			}
			float best = float.PositiveInfinity;
			for (int i = 0; i < sites.Count; i++)
			{
				SettlementSite candidate = sites[i];
				if (candidate == null || !candidate.Contains(position))
				{
					continue;
				}
				float distance = candidate.GroundDistanceSquared(position);
				if (distance < best)
				{
					best = distance;
					site = candidate;
				}
			}
			return site != null;
		}

		private static bool TryGetEntry(string sceneName, out SceneSites found)
		{
			found = null;
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			foreach (SceneSites entry in scenes.Values)
			{
				if (string.Equals(entry.SceneName, sceneName, StringComparison.Ordinal))
				{
					found = entry;
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Reads the settlements under the "Points of Interest" roots among <paramref name="roots"/> into
		/// <paramref name="into"/>, in hierarchy order. A site whose id was already read is skipped with a warning.
		/// </summary>
		internal static void Scan(IReadOnlyList<GameObject> roots, List<SettlementSite> into)
		{
			if (roots == null)
			{
				return;
			}
			var seen = new HashSet<int>();
			for (int r = 0; r < roots.Count; r++)
			{
				GameObject root = roots[r];
				if (root == null)
				{
					continue;
				}
				if (!IsPointsOfInterestRoot(root, out ScenePointOfInterestSettings settings))
				{
					continue;
				}
				Dictionary<int, PointOfInterestRecord> records = RecordsOf(settings);
				foreach (ScenePointOfInterest point in root.GetComponentsInChildren<ScenePointOfInterest>(true))
				{
					if (point == null || !PointOfInterestKinds.Info(point.Kind).Has(PointOfInterestTraits.Settlement))
					{
						continue;
					}
					if (!seen.Add(point.Id))
					{
						Log.Warning("SettlementRegistry", $"{root.scene.name}: two settlements share id {(uint)point.Id:x8}; '{point.ResolvedName}' is ignored.");
						continue;
					}
					int biomeID = 0;
					byte variantIndex = 0;
					if (records != null && records.TryGetValue(point.Id, out PointOfInterestRecord record) && record != null)
					{
						biomeID = record.BiomeID;
						variantIndex = record.VariantIndex;
					}
					into.Add(new SettlementSite(point.Id, point.Kind, point.Race, point.ResolvedName, point.transform.position, point.Radius,
						biomeID, variantIndex));
				}
			}
		}

		/// <summary>
		/// Whether a scene root is a generated "Points of Interest" root: one carrying <see cref="ScenePointOfInterestSettings"/>
		/// (handed back, else null), or named <see cref="PointsOfInterestRootName"/>.
		/// </summary>
		internal static bool IsPointsOfInterestRoot(GameObject root, out ScenePointOfInterestSettings settings)
		{
			settings = null;
			if (root == null)
			{
				return false;
			}
			return root.TryGetComponent(out settings) || root.name == PointsOfInterestRootName;
		}

		private static Dictionary<int, PointOfInterestRecord> RecordsOf(ScenePointOfInterestSettings settings)
		{
			if (settings == null || settings.Points == null || settings.Points.Points == null)
			{
				return null;
			}
			var records = new Dictionary<int, PointOfInterestRecord>(settings.Points.Points.Count);
			foreach (PointOfInterestRecord record in settings.Points.Points)
			{
				if (record != null)
				{
					records[record.Id] = record;
				}
			}
			return records;
		}
	}
}
