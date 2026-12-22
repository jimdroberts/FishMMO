using System;
using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>What one scene, from its baked data, takes from a scene server's fixed capacities while it is loaded.</summary>
	public readonly struct SceneCapacityClaim
	{
		/// <summary>Spawner occupant slots (parked and live together) its spawn table holds.</summary>
		public readonly int SpawnSlots;

		/// <summary>Network objects placed in the scene itself, each counted in the process's object budget while the scene is loaded.</summary>
		public readonly int SceneObjects;

		/// <summary>Live NPCs set aside for it alone: an instance's whole population, so its NPCs always wake.</summary>
		public readonly int ReservedLive;

		public SceneCapacityClaim(int spawnSlots, int sceneObjects, int reservedLive)
		{
			SpawnSlots = Math.Max(0, spawnSlots);
			SceneObjects = Math.Max(0, sceneObjects);
			ReservedLive = Math.Max(0, reservedLive);
		}
	}

	/// <summary>
	/// The process-wide account of what the scenes a scene server hosts take from its fixed capacities: spawner slots, the
	/// object budget of scene-placed objects, and the live NPCs instances set aside. Placement asks it before claiming
	/// another scene; slot parking asks it whose NPCs may wake.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why before the claim.</b> A scene server takes work by claiming the oldest pending scene row
	/// (<c>ISceneService.DequeueAsync</c>, a take-the-oldest that records this server on the row). It cannot choose which
	/// scene it gets, and a claimed row cannot be handed back without looking like a load this server failed. So the
	/// question asked is whether every capacity still has room for the <em>largest</em> scene it could be handed; when one
	/// does not, the server claims nothing and the row waits in the queue for a server with room — the same as the
	/// placement policy's hard caps. Each claim is recorded the moment the row is taken, so a pulse that claims several
	/// asks again after each one.
	/// </para>
	/// <para>
	/// <b>Instances.</b> An instance (any scene loaded as other than the open world) sets aside its whole population from
	/// the live budget, at most <see cref="InstanceReserveCap"/> (the most slots a dungeon may bake with), so once it is
	/// admitted its NPCs always wake however crowded the open world is. The open world shares what is left; its wakes stay
	/// nearest first, so it is the farthest open-world NPCs that stay parked.
	/// </para>
	/// <para>
	/// <b>Where the numbers come from.</b> Modules that bake per-scene data report each scene's claim at start-up
	/// (<see cref="SetSceneClaim"/>); a scene nothing reported claims nothing. Every member is safe to call from the
	/// placement pulse's thread as well as the main thread, and none allocates after start-up except the first record of a
	/// scene id.
	/// </para>
	/// </remarks>
	public sealed class SceneCapacityLedger
	{
		/// <summary>Spawner slots, parked and live together, per process (the slot parking tables' size).</summary>
		public const int DefaultSpawnSlotBudget = 200000;

		/// <summary>Live NPCs per process.</summary>
		public const int DefaultLiveBudget = 30000;

		/// <summary>
		/// Objects left for scene-placed objects: the 65,534 a process's objects are budgeted within, less 5,000 players, 10,000
		/// player-owned objects, 8,000 transient objects and the 30,000 live NPCs.
		/// </summary>
		public const int DefaultSceneObjectBudget = 65534 - 5000 - 10000 - 8000 - 30000;

		/// <summary>The most live NPCs one instance sets aside: the slot limit a dungeon's spawn table is baked under.</summary>
		public const int InstanceReserveCap = 256;

		/// <summary>
		/// Seconds a recorded claim survives without the scene showing up as hosted or pending: long enough for a claimed row
		/// to reach the main thread and start loading.
		/// </summary>
		public const double UnconfirmedGraceSeconds = 60.0;

		/// <summary>The ledger of this process: one scene server per process.</summary>
		public static SceneCapacityLedger Process { get; } = new SceneCapacityLedger();

		private struct Entry
		{
			public SceneCapacityClaim Claim;
			public SceneHandle SceneHandle;
			public bool Bound;
			public double RecordedAt;
		}

		private readonly object gate = new object();
		private readonly Dictionary<string, SceneCapacityClaim> claimsByName = new Dictionary<string, SceneCapacityClaim>(StringComparer.Ordinal);
		private readonly Dictionary<long, Entry> admitted = new Dictionary<long, Entry>();
		private readonly Dictionary<SceneHandle, int> reservedByHandle = new Dictionary<SceneHandle, int>();
		private readonly List<long> sweep = new List<long>();

		private int largestSpawnSlots;
		private int largestSceneObjects;
		private int largestReserve;

		private int spawnSlotsUsed;
		private int sceneObjectsUsed;
		private int reservedLive;

		/// <summary>Spawner slots the process may hold.</summary>
		public int SpawnSlotBudget { get; set; } = DefaultSpawnSlotBudget;

		/// <summary>Live NPCs the process may hold.</summary>
		public int LiveBudget { get; set; } = DefaultLiveBudget;

		/// <summary>Object ids the process may give scene-placed objects.</summary>
		public int SceneObjectBudget { get; set; } = DefaultSceneObjectBudget;

		/// <summary>Pulses that claimed nothing because a capacity had no room for the largest scene.</summary>
		public long PulsesRefused { get; private set; }

		/// <summary>Spawner slots the admitted scenes hold.</summary>
		public int SpawnSlotsUsed { get { lock (gate) { return spawnSlotsUsed; } } }

		/// <summary>Object ids the admitted scenes' placed objects hold.</summary>
		public int SceneObjectsUsed { get { lock (gate) { return sceneObjectsUsed; } } }

		/// <summary>Live NPCs the admitted instances set aside.</summary>
		public int ReservedLiveTotal { get { lock (gate) { return reservedLive; } } }

		/// <summary>Scenes admitted and not yet released.</summary>
		public int AdmittedCount { get { lock (gate) { return admitted.Count; } } }

		/// <summary>
		/// Applies a named configuration value. Unknown keys are ignored. The same shape as
		/// <see cref="SceneServerPlacementPolicy.ApplySetting"/>.
		/// </summary>
		/// <param name="key">Configuration key.</param>
		/// <param name="value">Value to apply.</param>
		/// <returns>True when the key was recognised and applied.</returns>
		public bool ApplySetting(string key, int value)
		{
			switch (key)
			{
				case "CapacitySpawnSlots":
					SpawnSlotBudget = Math.Max(0, value);
					return true;
				case "CapacityLiveNpcs":
					LiveBudget = Math.Max(0, value);
					return true;
				case "CapacitySceneObjects":
					SceneObjectBudget = Math.Max(0, value);
					return true;
				default:
					return false;
			}
		}

		/// <summary>Records what <paramref name="sceneName"/> claims while loaded, from data baked for it.</summary>
		/// <param name="sceneName">The scene's name, as scene rows name it.</param>
		/// <param name="spawnSlots">Spawner slots its spawn table holds.</param>
		/// <param name="sceneObjects">Network objects placed in the scene.</param>
		public void SetSceneClaim(string sceneName, int spawnSlots, int sceneObjects)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return;
			}
			lock (gate)
			{
				claimsByName[sceneName] = new SceneCapacityClaim(spawnSlots, sceneObjects, 0);
				largestSpawnSlots = 0;
				largestSceneObjects = 0;
				foreach (SceneCapacityClaim claim in claimsByName.Values)
				{
					largestSpawnSlots = Math.Max(largestSpawnSlots, claim.SpawnSlots);
					largestSceneObjects = Math.Max(largestSceneObjects, claim.SceneObjects);
				}
				largestReserve = Math.Min(largestSpawnSlots, InstanceReserveCap);
			}
		}

		/// <summary>What <paramref name="sceneName"/> loaded as <paramref name="sceneType"/> claims; nothing when unreported.</summary>
		/// <param name="sceneName">The scene's name.</param>
		/// <param name="sceneType">How it is loaded: the open world, or an instance.</param>
		/// <returns>The claim.</returns>
		public SceneCapacityClaim ClaimFor(string sceneName, SceneType sceneType)
		{
			lock (gate)
			{
				return ClaimForLocked(sceneName, sceneType);
			}
		}

		private SceneCapacityClaim ClaimForLocked(string sceneName, SceneType sceneType)
		{
			if (string.IsNullOrEmpty(sceneName) || !claimsByName.TryGetValue(sceneName, out SceneCapacityClaim baked))
			{
				return default;
			}
			int reserve = IsInstance(sceneType) ? Math.Min(baked.SpawnSlots, InstanceReserveCap) : 0;
			return new SceneCapacityClaim(baked.SpawnSlots, baked.SceneObjects, reserve);
		}

		/// <summary>Whether a scene loaded as <paramref name="sceneType"/> is an instance, which sets its population aside.</summary>
		public static bool IsInstance(SceneType sceneType) => sceneType != SceneType.OpenWorld && sceneType != SceneType.Unknown;

		/// <summary>
		/// Whether every capacity has room for the largest reported scene, loaded as an instance: the question placement asks
		/// before it claims a row whose scene it cannot know in advance. Counts a refusal when the answer is no.
		/// </summary>
		/// <param name="refusal">Which capacity is short, for the log; null when there is room.</param>
		/// <returns>True when any scene would fit.</returns>
		public bool HasRoomForAnyScene(out string refusal)
		{
			lock (gate)
			{
				refusal = ShortOf(largestSpawnSlots, largestSceneObjects, largestReserve);
				if (refusal != null)
				{
					PulsesRefused++;
					return false;
				}
				return true;
			}
		}

		/// <summary>Which capacity a claim of these sizes would overrun, or null when it fits. Caller holds the gate.</summary>
		private string ShortOf(int slots, int objects, int reserve)
		{
			if (spawnSlotsUsed + slots > SpawnSlotBudget)
			{
				return "spawn slots";
			}
			if (sceneObjectsUsed + objects > SceneObjectBudget)
			{
				return "scene object ids";
			}
			if (reservedLive + reserve > LiveBudget)
			{
				return "live NPCs set aside for instances";
			}
			return null;
		}

		/// <summary>
		/// Records the claim of a scene row just taken. Called for every row this server claims, so the next room check sees
		/// it; a second record of the same id is ignored.
		/// </summary>
		/// <param name="sceneId">The scene row's id.</param>
		/// <param name="sceneName">Its scene.</param>
		/// <param name="sceneType">How it is loaded.</param>
		/// <param name="now">Monotonic seconds, for the unconfirmed-claim grace.</param>
		/// <returns>True when it fit; false when it overran a capacity (it is recorded either way: the scene loads).</returns>
		public bool Admit(long sceneId, string sceneName, SceneType sceneType, double now)
		{
			lock (gate)
			{
				if (admitted.ContainsKey(sceneId))
				{
					return true;
				}
				SceneCapacityClaim claim = ClaimForLocked(sceneName, sceneType);
				bool fits = ShortOf(claim.SpawnSlots, claim.SceneObjects, claim.ReservedLive) == null;
				admitted[sceneId] = new Entry { Claim = claim, RecordedAt = now };
				spawnSlotsUsed += claim.SpawnSlots;
				sceneObjectsUsed += claim.SceneObjects;
				reservedLive += claim.ReservedLive;
				return fits;
			}
		}

		/// <summary>Ties an admitted scene row to the Unity scene it loaded as, so its set-aside live NPCs can be found by scene.</summary>
		/// <param name="sceneId">The scene row's id.</param>
		/// <param name="sceneHandle">The loaded scene's handle.</param>
		public void Bind(long sceneId, SceneHandle sceneHandle)
		{
			lock (gate)
			{
				if (!admitted.TryGetValue(sceneId, out Entry entry))
				{
					return;
				}
				if (entry.Bound)
				{
					reservedByHandle.Remove(entry.SceneHandle);
				}
				entry.SceneHandle = sceneHandle;
				entry.Bound = true;
				admitted[sceneId] = entry;
				if (entry.Claim.ReservedLive > 0)
				{
					reservedByHandle[sceneHandle] = entry.Claim.ReservedLive;
				}
			}
		}

		/// <summary>Returns an admitted scene's claim, when it unloads or its load fails.</summary>
		/// <param name="sceneId">The scene row's id.</param>
		public void Release(long sceneId)
		{
			lock (gate)
			{
				ReleaseLocked(sceneId);
			}
		}

		private void ReleaseLocked(long sceneId)
		{
			if (!admitted.TryGetValue(sceneId, out Entry entry))
			{
				return;
			}
			admitted.Remove(sceneId);
			spawnSlotsUsed -= entry.Claim.SpawnSlots;
			sceneObjectsUsed -= entry.Claim.SceneObjects;
			reservedLive -= entry.Claim.ReservedLive;
			if (entry.Bound)
			{
				reservedByHandle.Remove(entry.SceneHandle);
			}
		}

		/// <summary>
		/// Releases every claim whose scene is neither hosted nor pending any more and is older than the grace: the backstop
		/// for an unload or failure path that did not release its own.
		/// </summary>
		/// <param name="isStillHere">Whether a scene row id is hosted or pending on this server.</param>
		/// <param name="now">Monotonic seconds.</param>
		/// <returns>How many were released.</returns>
		public int ReleaseUnconfirmed(Func<long, bool> isStillHere, double now)
		{
			lock (gate)
			{
				sweep.Clear();
				foreach (KeyValuePair<long, Entry> pair in admitted)
				{
					if (now - pair.Value.RecordedAt >= UnconfirmedGraceSeconds && !isStillHere(pair.Key))
					{
						sweep.Add(pair.Key);
					}
				}
				for (int i = 0; i < sweep.Count; i++)
				{
					ReleaseLocked(sweep[i]);
				}
				return sweep.Count;
			}
		}

		/// <summary>Live NPCs set aside for the scene with <paramref name="sceneHandle"/>; 0 for the open world.</summary>
		/// <param name="sceneHandle">A loaded scene's handle.</param>
		/// <returns>Its reservation.</returns>
		public int ReservedLiveFor(SceneHandle sceneHandle)
		{
			lock (gate)
			{
				return reservedByHandle.TryGetValue(sceneHandle, out int reserved) ? reserved : 0;
			}
		}

		/// <summary>Forgets every admitted scene (server shutdown). Reported claims stay.</summary>
		public void ClearAdmitted()
		{
			lock (gate)
			{
				admitted.Clear();
				reservedByHandle.Clear();
				spawnSlotsUsed = 0;
				sceneObjectsUsed = 0;
				reservedLive = 0;
			}
		}

		/// <summary>One line for the log: what is used of each capacity.</summary>
		public string Describe()
		{
			lock (gate)
			{
				return $"{admitted.Count} scene(s) admitted: spawn slots {spawnSlotsUsed}/{SpawnSlotBudget}, scene object ids {sceneObjectsUsed}/{SceneObjectBudget}, " +
					$"live NPCs set aside {reservedLive}/{LiveBudget}; largest scene {largestSpawnSlots} slots, {largestSceneObjects} objects";
			}
		}
	}
}
