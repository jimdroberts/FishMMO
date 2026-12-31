using System;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Spawns one NPC from a spawner entry at a position in a scene instance, with no spawner of its own, and takes NPCs
	/// out of the world without a death. Server only, main thread.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The spawner's order, without the spawner.</b> The pooled instance comes out at the position, the entry's
	/// overrides go on (<see cref="NPCSpawnableSettings.OnSpawned"/> with no spawner: attributes, loot, abilities, race,
	/// allegiance, scale), then the caller's race and allegiance over them, all before the network spawn, so they travel
	/// in its payload. It moves into its scene, its brain is prepared there with the position as home and the entry's
	/// archetype (<see cref="AIBrainHost.Prepare"/>), and only then is it spawned. Anything that interrupts that puts the
	/// instance back in the pool, its brain retired, exactly as a boss's add rolls back.
	/// </para>
	/// <para>
	/// <b>No owner.</b> The NPC has no spawner (<see cref="ISpawnable.Spawner"/> is null), so its corpse decays and goes
	/// back to the pool through the spawner-less path and nothing respawns it. Loot and kill credit are the normal NPC
	/// ones. A raid's raiders and anything else a system musters for itself are spawned this way.
	/// </para>
	/// </remarks>
	public static class RuntimeNpcSpawner
	{
		/// <summary>
		/// Spawns one NPC from <paramref name="entry"/> at <paramref name="position"/> in <paramref name="scene"/>.
		/// </summary>
		/// <param name="nm">The server's network manager.</param>
		/// <param name="scene">The scene instance (a loaded copy).</param>
		/// <param name="entry">The spawner entry: prefab and overrides.</param>
		/// <param name="position">Where it stands, and its home.</param>
		/// <param name="rotation">Its facing.</param>
		/// <param name="overrideRace">The race it spawns as instead of the entry's (and the prefab's); null keeps that one.</param>
		/// <param name="allegiance">The faction it fights for instead of the entry's (a Factions module template); null keeps the entry's.</param>
		/// <param name="npc">The NPC spawned, or null.</param>
		/// <param name="beforeSpawn">Run on the finished instance just before it is spawned (to make it one player's, say); null for nothing.</param>
		/// <returns>True when it is in the world.</returns>
		public static bool TrySpawn(CoreManager nm, Scene scene, NPCSpawnableSettings entry, Vector3 position, Quaternion rotation,
			RaceTemplate overrideRace, CachedScriptableObject allegiance, out NPC npc, System.Action<NPC> beforeSpawn = null)
		{
			npc = null;
			if (nm == null || entry == null || entry.NetworkObject == null || !scene.IsValid() || !scene.isLoaded)
			{
				return false;
			}
			NetworkSystemObject prefabObject = entry.NetworkObject;
			if (!PersistentPool.TryGetPrefab(prefabObject.PrefabBundleId, prefabObject.PrefabLocalId, out NetworkSystemObject prefab))
			{
				Log.Warning("RuntimeNpcSpawner", $"Cannot spawn {prefabObject.name}: its prefab (id {prefabObject.PrefabLocalId}) is not in the network prefab collection.");
				return false;
			}

			// Its start is held: what is written before the spawn rides it.
			NetworkSystemObject nob = PersistentPool.GetPooledInstantiated(prefab, position, rotation, scene);
			if (nob == null)
			{
				Log.Warning("RuntimeNpcSpawner", $"The pool returned nothing for {entry.NetworkObject.name}.");
				return false;
			}

			NPC made = null;
			bool completed = false;
			try
			{
				made = nob.GetComponent<NPC>();
				if (made == null)
				{
					Log.Warning("RuntimeNpcSpawner", $"{entry.NetworkObject.name} is not an NPC; nothing was spawned.");
					return false;
				}

				// The entry's overrides, with no spawner (no settlement override applies to a runtime spawn).
				entry.OnSpawned(nob, null);

				// The caller's race and side over the entry's, still before the spawn: both travel in the spawn payload.
				if (overrideRace != null)
				{
					made.SetRaceTemplateOnSpawn(overrideRace);
				}
				if (allegiance != null && made.TryGet(out IFactionController factionController))
				{
					factionController.SetAllegiance(allegiance);
				}

				// Nobody's: a pooled instance may still name the spawner of its last life.
				made.Spawner = null;
				made.PackId = 0;

				// Moved now so the brain below is prepared in its scene; the spawn finds it moved.
				SceneManager.MoveGameObjectToScene(nob.gameObject, scene);

				// After the scene move and before the spawn, as a spawner's NPC: the agent is warped onto the NavMesh here.
				if (AIBrainHost.TryGet(nm, out AIBrainHost host))
				{
					host.Prepare(made, position, entry.ArchetypeOverride);
				}
				else
				{
					Log.Warning("RuntimeNpcSpawner", $"No AI brain host is running; {made.gameObject.name} spawned without a brain.");
				}

				beforeSpawn?.Invoke(made);

				completed = PersistentPool.Spawn(nob, null, scene);
			}
			finally
			{
				if (!completed)
				{
					RollBack(nm, nob);
				}
			}

			if (!completed)
			{
				return false;
			}
			npc = made;
			return true;
		}

		/// <summary>
		/// Takes <paramref name="npc"/> out of the world quietly: no death, no loot, no corpse, no kill credit. One a spawner
		/// still owns goes back through that spawner (its respawn is owed as after any despawn); one with no spawner (a raider,
		/// or a townsperson released from its spawner, <see cref="SpawnerRuntime.Release"/>) goes straight back to the pool.
		/// Its brain is reset by the despawn (its raid order with it).
		/// </summary>
		/// <param name="npc">The NPC; null or one not spawned is ignored.</param>
		public static void DespawnQuietly(NPC npc)
		{
			if (npc == null)
			{
				return;
			}
			NetworkSystemObject nob = npc.NetworkObject;
			if (nob == null || !npc.IsSpawned)
			{
				return;
			}
			if (npc.Spawner is SpawnerRuntime runtime)
			{
				// Off its books, pooled, and its slot owed back: the spawner's own despawn, which kills nothing.
				runtime.Despawn(npc);
				// A spawner that tracked it let it go (its Spawner is cleared) and despawned it.
				if (npc.Spawner == null || !npc.IsSpawned)
				{
					return;
				}
			}
			npc.Spawner = null;
			PersistentPool.Despawn(npc.NetworkManager, nob);
		}

		/// <summary>
		/// Puts an instance whose spawn was interrupted back into the pool, its brain retired. Runs while an exception may be
		/// on its way out, so it throws nothing of its own.
		/// </summary>
		private static void RollBack(CoreManager nm, NetworkSystemObject nob)
		{
			try
			{
				if (nob == null)
				{
					return;
				}
				if (nob.FirstSystem == null || !nob.FirstSystem.IsStarted)
				{
					// Never spawned, so no despawn will reset the brain prepared for it.
					AIBrainHost.RetireBrainOf(nm, nob);
				}
				// A spawned instance is despawned (which resets the brain); one never spawned is destroyed, releasing its held systems.
				PersistentPool.StorePooledInstantiated(nob);
			}
			catch (Exception ex)
			{
				Log.Error("RuntimeNpcSpawner", $"Could not roll back an interrupted spawn of {(nob != null ? nob.name : "an NPC")}: {ex}");
			}
		}
	}
}
