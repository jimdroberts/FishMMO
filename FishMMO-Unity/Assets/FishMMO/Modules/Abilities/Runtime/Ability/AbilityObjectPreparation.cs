using System.Collections.Generic;
using Nucleus.Managers.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Fills everything the ability objects' steps otherwise fill on first use: afterwards those lookups are only read, and
	/// may be read from any thread.
	/// </summary>
	public static class AbilityObjectPreparation
	{
		/// <summary>
		/// The layer masks, and each loaded ability's collider and server template. Once the templates are loaded and the server
		/// has started, before the first pass that works scene copies side by side. Main thread only; safe to repeat.
		/// </summary>
		public static void Prepare(CoreManager networkManager)
		{
			AbilityObjectSweep.EnsureLayerMasks();
			var templates = new List<AbilityTemplate>();
			CachedScriptableObject.CollectAll(templates);
			for (int i = 0; i < templates.Count; i++)
			{
				AbilityPrefabColliderCache.Prepare(templates[i]);
				AbilityServerTemplates.Prepare(templates[i].AbilityObjectPrefab, networkManager);
			}
		}

		/// <summary>A scene copy's stand-in bodies, so no query of it makes them. False where none can be made. Main thread only.</summary>
		public static bool Prepare(SceneCopy copy) => RewoundBodies.Prepare(copy);
	}
}
