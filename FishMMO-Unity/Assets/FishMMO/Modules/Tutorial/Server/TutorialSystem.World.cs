using System;
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Managers.Core;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	public partial class TutorialSystem
	{
		// ── Enemies ───────────────────────────────────────────────────────────────────────

		private TutorialEncounter EncounterOf(string id)
		{
			return encounters.Find(encounter => encounter != null && string.Equals(encounter.Id, id, StringComparison.Ordinal));
		}

		/// <summary>Stands an enemy at its marker for this player alone.</summary>
		private void Bring(Run run, string id)
		{
			TutorialEncounter encounter = EncounterOf(id);
			TutorialMarker marker = encounter != null ? run.Stage.Find(encounter.Marker) : null;
			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			if (marker == null || networkManager == null)
			{
				Log.Error(LOG, $"The enemy '{id}' of '{run.Tutorial.Title}' has no entry or no marker; the step cannot be done.");
				return;
			}
			bool carriedOff = run.Character.Component<TutorialProgress>().Has(TutorialGrants.Loot);
			Quaternion facing = Quaternion.Euler(0f, marker.Place.eulerAngles.y, 0f);
			if (!RuntimeNpcSpawner.TrySpawn(networkManager, run.Scene, encounter.Entry, marker.Place.position, facing, encounter.Race, encounter.Allegiance,
				out NPC npc, made =>
				{
					PrivateObjects.SetOwner(made.NetworkObject, run.Connection);
					if (carriedOff)
					{
						made.LootTable = encounter.LootAgain;
					}
				}) || npc == null)
			{
				Log.Warning(LOG, $"The enemy '{id}' could not be spawned for {run.CharacterID}; trying again.");
				run.StandAgainAt[id] = Now + standAgainSeconds;
				return;
			}
			run.Enemies[id] = npc;
		}

		/// <summary>Takes an enemy (or its body) out of the world. It stays private until it is gone, so nobody else sees it leave.</summary>
		private static void Dismiss(NPC npc)
		{
			if (npc == null)
			{
				return;
			}
			NetworkSystemObject nob = npc.NetworkObject;
			RuntimeNpcSpawner.DespawnQuietly(npc);
			PrivateObjects.SetOwner(nob, null);
		}

		private static bool TryFindEnemy(Run run, ICharacter character, out string id)
		{
			foreach (KeyValuePair<string, NPC> pair in run.Enemies)
			{
				if (ReferenceEquals(pair.Value, character))
				{
					id = pair.Key;
					return true;
				}
			}
			id = null;
			return false;
		}

		private void OnDamaged(ICharacter attacker, ICharacter victim, int amount, DamageAttributeTemplate damageType)
		{
			if (runs.Count == 0 || attacker == null || victim == null || victim is IPlayerCharacter ||
				!runs.TryGetValue(HarmRule.Principal(attacker).ID, out Run run) || !TryFindEnemy(run, victim, out string id))
			{
				return;
			}
			TutorialStep step = run.Tutorial.StepAt(run.Step);
			if (step != null && step.Goal == TutorialGoal.Hit && string.Equals(step.Encounter, id, StringComparison.Ordinal))
			{
				run.Progress++;
				if (run.Progress < step.Count)
				{
					SendState(run.Connection, run.Character);
				}
			}
		}

		private void OnKilled(ICharacter killer, ICharacter victim)
		{
			if (runs.Count == 0 || victim == null || victim is IPlayerCharacter)
			{
				return;
			}
			foreach (Run run in order)
			{
				if (!TryFindEnemy(run, victim, out string id))
				{
					continue;
				}
				run.Enemies.Remove(id);
				run.Remains.RemoveAll(body => body == null || !body.IsSpawned);
				run.Remains.Add((NPC)victim);
				if (EncounterOf(id)?.ForPractice == true)
				{
					run.StandAgainAt[id] = Now + standAgainSeconds;
				}
				else
				{
					run.Beaten.Add(id);
				}
				return;
			}
		}

		/// <summary>An enemy's last blow was spared. Acted on at the next look: the enemy is still in the middle of its blow.</summary>
		private void OnSpared(ICharacter enemy, ICharacter player)
		{
			if (player != null && runs.TryGetValue(player.ID, out Run run) && TryFindEnemy(run, enemy, out string id))
			{
				run.BackingOff = id;
				run.NextCheckAt = 0d;
			}
		}

		/// <summary>The enemy that nearly won lets go: it is gone, the player gets their breath back, and it stands at its place again a little later.</summary>
		private void BackOff(Run run)
		{
			string id = run.BackingOff;
			if (id == null)
			{
				return;
			}
			run.BackingOff = null;
			if (run.Enemies.TryGetValue(id, out NPC npc))
			{
				run.Enemies.Remove(id);
				Dismiss(npc);
				run.StandAgainAt[id] = Now + standAgainSeconds;
			}
			if (run.Character.TryGet(out ICharacterDamageController damage) && damage.ResourceInstance != null)
			{
				int missing = Mathf.CeilToInt(damage.ResourceInstance.FinalValue * mercyHealth - damage.ResourceInstance.CurrentValue);
				if (missing > 0)
				{
					damage.Heal(null, missing, true);
				}
			}
		}

		private void StandAgain(Run run, double now)
		{
			if (run.StandAgainAt.Count == 0)
			{
				return;
			}
			due.Clear();
			foreach (KeyValuePair<string, double> pair in run.StandAgainAt)
			{
				if (now >= pair.Value)
				{
					due.Add(pair.Key);
				}
			}
			if (due.Count == 0)
			{
				return;
			}
			TutorialRules.EnemiesAt(run.Tutorial, run.Step, wanted);
			foreach (string id in due)
			{
				run.StandAgainAt.Remove(id);
				if (wanted.Contains(id))
				{
					Bring(run, id);
				}
			}
		}

		// ── The item on the ground ────────────────────────────────────────────────────────

		private void LayDown(Run run, BaseItemTemplate item, TutorialMarker marker)
		{
			ClearGroundItem(run);
			if (groundItemPrefab == null ||
				!PersistentPool.TryGetPrefab(groundItemPrefab.PrefabBundleId, groundItemPrefab.PrefabLocalId, out NetworkSystemObject prefab))
			{
				Log.Error(LOG, "The ground item's prefab is not in the network prefab collection; the step cannot be done.");
				return;
			}
			NetworkSystemObject nob = PersistentPool.GetPooledInstantiated(prefab, marker.Place.position, marker.Place.rotation, run.Scene);
			WorldItem lying = nob != null ? nob.GetComponent<WorldItem>() : null;
			if (lying == null)
			{
				Log.Error(LOG, "The ground item could not be made.");
				if (nob != null)
				{
					PersistentPool.StorePooledInstantiated(nob);
				}
				return;
			}
			lying.Template = item;
			lying.Amount = 1;
			lying.Seed = Math.Max(1, DeterministicRNG.Shared.Next(1, int.MaxValue));
			PrivateObjects.SetOwner(nob, run.Connection);
			if (!PersistentPool.Spawn(nob, null, run.Scene))
			{
				PrivateObjects.SetOwner(nob, null);
				PersistentPool.StorePooledInstantiated(nob);
				Log.Error(LOG, "The ground item could not be spawned.");
				return;
			}
			run.GroundItem = lying;
		}

		/// <summary>Takes the item away if it still lies there. Picked up, it despawned by itself and may already be another item.</summary>
		private void ClearGroundItem(Run run)
		{
			WorldItem lying = run.GroundItem;
			run.GroundItem = null;
			if (lying == null || lying.NetworkObject == null || PrivateObjects.OwnerOf(lying.NetworkObject) != run.Connection)
			{
				return;
			}
			if (lying.IsServerStarted)
			{
				PersistentPool.Despawn(lying.NetworkManager, lying.NetworkObject);
			}
			PrivateObjects.SetOwner(lying.NetworkObject, null);
		}
	}
}
