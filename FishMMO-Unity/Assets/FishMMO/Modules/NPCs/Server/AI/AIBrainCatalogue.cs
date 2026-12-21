using System;
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Which brain each NPC prefab runs.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The server-side half of an NPC. The prefab is shared with clients and carries only the body,
	/// so the brain it is spawned with — its archetype, and a boss script when it is an encounter —
	/// is looked up here, by prefab, when the server spawns it. A spawner may still override the
	/// archetype for one placement.
	/// </para>
	/// <para>
	/// Lives in a server-only addressable group together with every archetype, state, personality
	/// and boss script it references, so none of that reaches a client build.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "AIBrainCatalogue", menuName = "FishMMO/Server/AI/Brain Catalogue", order = 0)]
	public class AIBrainCatalogue : ScriptableObject
	{
		/// <summary>
		/// One NPC prefab's brain.
		/// </summary>
		[Serializable]
		public class Entry
		{
			/// <summary>
			/// The NPC prefab this entry describes.
			/// </summary>
			[Tooltip("The NPC prefab this brain belongs to.")]
			public NetworkSystemObject Prefab;

			/// <summary>
			/// The brain the prefab spawns with unless a spawner overrides it.
			/// </summary>
			[Tooltip("The brain this NPC spawns with unless a spawner overrides it.")]
			public AIArchetypeTemplate Archetype;

			/// <summary>
			/// Optional phased-encounter script. Kept per prefab, not per archetype, because it
			/// describes one encounter rather than a reusable brain.
			/// </summary>
			[Tooltip("Optional boss script for a phased encounter.")]
			public BossScript BossScript;
		}

		/// <summary>
		/// Every NPC prefab's brain. One entry per prefab.
		/// </summary>
		public List<Entry> Entries = new List<Entry>();

		/// <summary>
		/// The brain a settlement's guards and perimeter patrols run (a spawner whose ward duty is Guard or Patrol), in place
		/// of their prefab's entry. A spawn entry's own archetype override still wins. Empty: guards keep their prefab's brain.
		/// </summary>
		[Tooltip("The brain town guards and patrols run (spawners with ward duty Guard or Patrol) instead of their prefab's. A spawn entry's archetype override still wins.")]
		public AIArchetypeTemplate TownGuardArchetype;

		/// <summary>
		/// Entries by prefab key, built on first lookup.
		/// </summary>
		[NonSerialized]
		private Dictionary<ulong, Entry> byPrefab;

		/// <summary>
		/// Entries whose prefab has no prefab id yet, which a lookup can never reach.
		/// </summary>
		public int UnreachableEntryCount { get; private set; }

		/// <summary>
		/// Finds the entry for a spawned NPC, or for an NPC prefab asset.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Keyed by Nucleus's prefab identity, <see cref="NetworkSystemObject.PrefabBundleId"/> with
		/// <see cref="NetworkSystemObject.PrefabLocalId"/>, which a pooled instance carries from the
		/// prefab it was instantiated from. The prefab collection build stamps both on the prefab
		/// asset at edit time; nothing re-assigns them at runtime.
		/// </para>
		/// </remarks>
		/// <param name="networkObject">A spawned NPC or an NPC prefab.</param>
		/// <param name="entry">The entry, when there is one.</param>
		/// <returns>True when the prefab has an entry.</returns>
		public bool TryGetEntry(NetworkSystemObject networkObject, out Entry entry)
		{
			entry = null;
			if (networkObject == null)
			{
				return false;
			}

			if (byPrefab == null)
			{
				Rebuild();
			}
			return byPrefab.TryGetValue(KeyOf(networkObject), out entry);
		}

		/// <summary>
		/// Finds the entry authored for a prefab asset by reference, without relying on its hash.
		/// </summary>
		/// <remarks>
		/// For editor tooling, where a prefab that is not yet in the prefab collection has no prefab
		/// id, or still carries the one of the prefab it was copied from.
		/// </remarks>
		/// <param name="prefab">The prefab asset.</param>
		/// <returns>The entry, or null.</returns>
		public Entry FindByReference(NetworkSystemObject prefab)
		{
			if (prefab == null)
			{
				return null;
			}
			for (int i = 0; i < Entries.Count; ++i)
			{
				Entry candidate = Entries[i];
				if (candidate != null && candidate.Prefab == prefab)
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>
		/// Drops the lookup so the next query rebuilds it from <see cref="Entries"/>.
		/// </summary>
		public void Invalidate()
		{
			byPrefab = null;
		}

		/// <summary>
		/// Builds the lookup. A later entry for the same prefab loses to the first, and says so.
		/// </summary>
		private void Rebuild()
		{
			byPrefab = new Dictionary<ulong, Entry>(Entries.Count);
			UnreachableEntryCount = 0;
			for (int i = 0; i < Entries.Count; ++i)
			{
				Entry candidate = Entries[i];
				if (candidate == null || candidate.Prefab == null)
				{
					continue;
				}

				ulong key = KeyOf(candidate.Prefab);
				if (key == 0)
				{
					// Not in the prefab collection yet; its build assigns the id when it is added.
					UnreachableEntryCount++;
					FishMMO.Logging.Log.Warning("AIBrainCatalogue", $"{candidate.Prefab.name} has no prefab id; it is not in the network prefab collection, so it cannot be spawned or given a brain.");
					continue;
				}
				if (byPrefab.ContainsKey(key))
				{
					FishMMO.Logging.Log.Warning("AIBrainCatalogue", $"{name} lists {candidate.Prefab.name} more than once; the first entry wins.");
					continue;
				}
				byPrefab.Add(key, candidate);
			}
		}

		/// <summary>
		/// The prefab identity of a network object as one number, or 0 when it has no prefab id.
		/// </summary>
		private static ulong KeyOf(NetworkSystemObject networkObject)
		{
			if (networkObject.PrefabLocalId == 0)
			{
				return 0;
			}
			return ((ulong)networkObject.PrefabBundleId << 16) | networkObject.PrefabLocalId;
		}

		private void OnValidate()
		{
			Invalidate();
		}
	}
}
