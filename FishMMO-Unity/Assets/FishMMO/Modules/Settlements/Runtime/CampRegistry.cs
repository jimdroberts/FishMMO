using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.NameGeneration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// The hostile sites (camps) of every loaded scene, read from the scene itself: each <see cref="ScenePointOfInterest"/>
	/// whose kind has the <see cref="PointOfInterestTraits.Hostile"/> trait (and not the settlement trait). Built on both
	/// peers wherever <see cref="SettlementRegistry"/> is, per loaded scene (keyed by its handle, so each stacked copy is
	/// registered on its own), and holding nothing that changes.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every hostile site is listed. Which of them can RAID is decided on the server from the NPCs its spawners hold
	/// (<see cref="RaidRules.IsRaiderCapable"/>): a wolf den is a camp here but never marches on a town.
	/// </para>
	/// <para>
	/// Only the generated "Points of Interest" root is searched, as <see cref="SettlementRegistry"/> does.
	/// </para>
	/// <para>Main thread only.</para>
	/// </remarks>
	public static class CampRegistry
	{
		private sealed class SceneCamps
		{
			public string SceneName;
			public readonly List<CampSite> Sites = new List<CampSite>();
			public readonly Dictionary<int, CampSite> ById = new Dictionary<int, CampSite>(FishMMO.Core.KeyComparers.Int);
		}

		private static readonly Dictionary<int, SceneCamps> scenes = new Dictionary<int, SceneCamps>(FishMMO.Core.KeyComparers.Int);
		private static readonly IReadOnlyList<CampSite> none = Array.Empty<CampSite>();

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
		/// Reads a loaded scene's camps. Registering a scene again reads it again (the old list is replaced), so a caller
		/// that cannot tell whether another already did may simply call it.
		/// </summary>
		public static void Register(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return;
			}
			Register(SettlementRegistry.HandleOf(scene), scene.name, scene.GetRootGameObjects());
		}

		/// <summary>Reads the camps under the given scene roots; what <see cref="Register(Scene)"/> does with a scene's.</summary>
		internal static void Register(int sceneHandle, string sceneName, IReadOnlyList<GameObject> roots)
		{
			var entry = new SceneCamps { SceneName = sceneName ?? string.Empty };
			Scan(roots, entry.Sites);
			foreach (CampSite site in entry.Sites)
			{
				entry.ById[site.SiteId] = site;
			}
			scenes[sceneHandle] = entry;
			OnRegistered?.Invoke(sceneHandle);
		}

		/// <summary>Forgets a scene, as it unloads.</summary>
		public static void Unregister(Scene scene) => Unregister(SettlementRegistry.HandleOf(scene));

		/// <summary>Forgets a scene by its handle (<see cref="SettlementRegistry.HandleOf"/>).</summary>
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
		public static string SceneNameOf(int sceneHandle) => scenes.TryGetValue(sceneHandle, out SceneCamps entry) ? entry.SceneName : null;

		/// <summary>A registered scene's camps in hierarchy order (the same on every peer); empty when unknown.</summary>
		public static IReadOnlyList<CampSite> Sites(int sceneHandle)
			=> scenes.TryGetValue(sceneHandle, out SceneCamps entry) ? entry.Sites : none;

		/// <summary>A camp of a registered scene by its id.</summary>
		public static bool TryGet(int sceneHandle, int siteId, out CampSite site)
		{
			site = null;
			return scenes.TryGetValue(sceneHandle, out SceneCamps entry) && entry.ById.TryGetValue(siteId, out site);
		}

		/// <summary>The camps of a scene by its name: those of any registered copy (every copy of a scene holds the same sites).</summary>
		public static bool TryGetSites(string sceneName, out IReadOnlyList<CampSite> sites)
		{
			if (TryGetEntry(sceneName, out SceneCamps entry))
			{
				sites = entry.Sites;
				return true;
			}
			sites = none;
			return false;
		}

		/// <summary>A camp of a scene, named by the scene's name.</summary>
		public static bool TryGet(string sceneName, int siteId, out CampSite site)
		{
			site = null;
			return TryGetEntry(sceneName, out SceneCamps entry) && entry.ById.TryGetValue(siteId, out site);
		}

		/// <summary>
		/// The camp of a scene whose name matches (ordinal, case ignored), for staff commands; the first in hierarchy order
		/// when two share a name.
		/// </summary>
		public static bool TryFindByName(string sceneName, string name, out CampSite site)
		{
			site = null;
			if (string.IsNullOrWhiteSpace(name) || !TryGetEntry(sceneName, out SceneCamps entry))
			{
				return false;
			}
			string wanted = name.Trim();
			for (int i = 0; i < entry.Sites.Count; i++)
			{
				if (string.Equals(entry.Sites[i].Name, wanted, StringComparison.OrdinalIgnoreCase))
				{
					site = entry.Sites[i];
					return true;
				}
			}
			return false;
		}

		private static bool TryGetEntry(string sceneName, out SceneCamps found)
		{
			found = null;
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			foreach (SceneCamps entry in scenes.Values)
			{
				if (string.Equals(entry.SceneName, sceneName, StringComparison.Ordinal))
				{
					found = entry;
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a site kind is a camp: hostile, and not a settlement.</summary>
		public static bool IsCampKind(POIType kind)
		{
			PointOfInterestKindInfo info = PointOfInterestKinds.Info(kind);
			return info.Has(PointOfInterestTraits.Hostile) && !info.Has(PointOfInterestTraits.Settlement);
		}

		/// <summary>
		/// Reads the camps under the "Points of Interest" roots among <paramref name="roots"/> into <paramref name="into"/>,
		/// in hierarchy order. A site whose id was already read is skipped with a warning.
		/// </summary>
		internal static void Scan(IReadOnlyList<GameObject> roots, List<CampSite> into)
		{
			if (roots == null)
			{
				return;
			}
			var seen = new HashSet<int>();
			for (int r = 0; r < roots.Count; r++)
			{
				GameObject root = roots[r];
				if (!SettlementRegistry.IsPointsOfInterestRoot(root, out _))
				{
					continue;
				}
				foreach (ScenePointOfInterest point in root.GetComponentsInChildren<ScenePointOfInterest>(true))
				{
					if (point == null || !IsCampKind(point.Kind))
					{
						continue;
					}
					if (!seen.Add(point.Id))
					{
						Log.Warning("CampRegistry", $"{root.scene.name}: two camps share id {(uint)point.Id:x8}; '{point.ResolvedName}' is ignored.");
						continue;
					}
					into.Add(new CampSite(point.Id, point.Kind, point.Race, point.ResolvedName, point.transform.position, point.Radius));
				}
			}
		}
	}
}
