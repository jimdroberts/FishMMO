using System;
using UnityEngine.Scripting.APIUpdating;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Per-spawner overrides for an NPC prefab: which attributes it rolls, which brain it runs,
	/// what it knows how to cast, and how big it is.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The point of putting these on the spawner rather than the prefab is that one prefab can then
	/// serve a whole zone's worth of variants. A single "orc" prefab becomes a weak orc in the
	/// starting valley and an elite orc at the dungeon entrance by changing an attribute database
	/// and an archetype here, instead of duplicating the prefab — which matters enormously for the
	/// pooling above, because each duplicate prefab is its own pool bucket and its own fixed slice
	/// of the map's memory budget.
	/// </para>
	/// <para>
	/// Everything but the archetype is applied in <see cref="OnSpawned"/>, which runs after the
	/// object leaves the pool and before <c>ServerManager.Spawn</c> — that is, before
	/// <see cref="NPC.OnStartServer"/> rolls attributes and learns abilities, and before the spawn
	/// payload is written to clients. The archetype goes to the brain host, which prepares the
	/// brain once the NPC is in its scene.
	/// </para>
	/// </remarks>
	[Serializable]
	[MovedFrom(true, sourceNamespace: "FishMMO.Server.Implementation.World.SceneServer.Spawner", sourceAssembly: "FishMMO.Server", sourceClassName: "NPCSpawnableSettings")]
	public class NPCSpawnableSettings : SpawnableSettings
	{
		/// <summary>
		/// Optional attribute database override. When assigned, replaces the NPC prefab's default
		/// <see cref="NPC.AttributeBonuses"/> at spawn time, allowing per-spawner attribute variation.
		/// </summary>
		[Header("Attributes")]
		[Tooltip("Replaces the prefab's attribute database. Leave empty to use the prefab's own.")]
		public NPCAttributeDatabase AttributeBonusOverride;

		/// <summary>
		/// Optional corpse decay duration override. When greater than zero, overrides
		/// the NPC prefab default. Set to 0 to use the prefab default.
		/// </summary>
		[Tooltip("Corpse decay duration in seconds. 0 = use prefab default.")]
		public float CorpseDecayDurationOverride;

		/// <summary>
		/// Optional empty-corpse decay override. When greater than zero, replaces the NPC prefab's
		/// <see cref="NPC.EmptyCorpseDecayDuration"/>. Zero uses the prefab's own value.
		/// </summary>
		/// <remarks>
		/// Useful where a placement's corpse density differs from the creature's norm — a dense
		/// grinding camp wants its emptied bodies gone sooner than the same creature standing
		/// alone on a road.
		/// </remarks>
		[Tooltip("Empty-corpse decay duration in seconds. 0 = use prefab default.")]
		public float EmptyCorpseDecayDurationOverride;

		/// <summary>
		/// Optional loot table override, so the same prefab drops zone-appropriate loot.
		/// </summary>
		/// <remarks>
		/// The counterpart to <see cref="AttributeBonusOverride"/>: a spawner that makes one orc
		/// prefab into an elite is also the spawner that should decide the elite drops elite loot.
		/// Leave empty to use whatever the prefab carries.
		/// </remarks>
		[Tooltip("Replaces the prefab's loot table. Leave empty to use the prefab's own.")]
		public LootTableTemplate LootTableOverride;

		/// <summary>
		/// Optional AI archetype override — the NPC's whole brain in one asset.
		/// </summary>
		/// <remarks>
		/// Lets one prefab be a passive critter at one spawner and an aggressive hunter at another
		/// without touching the prefab. Handed to <see cref="AIBrainHost.Prepare"/> by the spawner;
		/// the brain reads every state and tuning value live from its archetype, so this one field
		/// is the whole override. Empty means the prefab's entry in the brain catalogue.
		/// </remarks>
		[Header("Behaviour")]
		[Tooltip("Replaces the prefab's AI archetype. Leave empty to use the prefab's own.")]
		public AIArchetypeTemplate ArchetypeOverride;

		/// <summary>
		/// Abilities granted in addition to the prefab's own list.
		/// </summary>
		/// <remarks>
		/// Additive rather than replacing, so a spawner can hand an elite variant one extra
		/// signature ability without having to re-list everything the species already knows.
		/// </remarks>
		[Tooltip("Abilities granted on top of the prefab's own list.")]
		public List<AbilityTemplate> AdditionalAbilities = new List<AbilityTemplate>();

		/// <summary>
		/// When true, <see cref="AdditionalAbilities"/> replaces the prefab's list instead of
		/// extending it.
		/// </summary>
		[Tooltip("Replace the prefab's ability list rather than adding to it.")]
		public bool ReplacePrefabAbilities;

		/// <summary>
		/// Optional faction override, so the same prefab can be hostile in one zone and neutral in
		/// another.
		/// </summary>
		[Tooltip("Replaces the prefab's race template / faction source. Leave empty to use the prefab's own.")]
		public RaceTemplate FactionOverride;

		/// <summary>
		/// Optional non-race faction (a Factions module template such as Brigands) the NPC fights for instead of its race.
		/// </summary>
		/// <remarks>
		/// Typed as the core <see cref="CachedScriptableObject"/> so the spawner needs no reference to the Factions
		/// module; the faction controller ignores anything that is not a faction template. The race (above) stays the
		/// model and the name: a human bandit is still drawn as a human, it just sides with the Brigands.
		/// </remarks>
		[Tooltip("A non-race faction (e.g. Brigands) the NPC fights for instead of its race. Leave empty for its race's own.")]
		public CachedScriptableObject Allegiance;

		/// <summary>
		/// The role an NPC from this entry plays in its spawner's pack. Read only when the spawner's
		/// pack is enabled (<see cref="SpawnerDefinition.Pack"/>).
		/// </summary>
		/// <remarks>
		/// DPS by default, the role a pack member had when groups were built by hand: it takes the
		/// pack's focus when choosing a target. A Tank's target becomes that focus; None keeps the
		/// NPC's own targeting while it still answers the pack's alerts. A healer heals through a
		/// healer archetype whatever its role says.
		/// </remarks>
		[Tooltip("This entry's role in the spawner's pack. Only read when the spawner's Pack is enabled.")]
		public NPCGroupRole PackRole = NPCGroupRole.DPS;

		/// <summary>
		/// The mount buff (a mount is a buff) an NPC from this entry rides while it is not fighting: a perimeter patrol's
		/// race-fitting mount. Empty for an NPC on foot.
		/// </summary>
		[Tooltip("The mount buff this NPC rides while not fighting (e.g. a patrol's horse). Empty: on foot.")]
		public BaseBuffTemplate Mount;

		/// <summary>
		/// The box, in the scene's space, an NPC from this entry never leaves: the room of one too large for its doors. Of no
		/// size for one that may go anywhere.
		/// </summary>
		[Tooltip("The box this NPC never leaves, e.g. the room of one too large for its doors. Size 0: it may go anywhere.")]
		public Bounds StaysIn;

		/// <summary>
		/// Run when an NPC from this entry is killed, after the prefab's own: a dungeon's last creature completing the run.
		/// </summary>
		[Tooltip("Triggers run when this NPC is killed, on top of the prefab's own (e.g. completing a dungeon).")]
		public List<Trigger> OnKilledTriggers = new List<Trigger>();

		/// <summary>
		/// Minimum uniform scale applied to the spawned NPC. 0 or 1 leaves the prefab scale alone.
		/// </summary>
		/// <remarks>
		/// Visual variety within one pool bucket. Deliberately uniform: a non-uniform scale would
		/// desynchronise the NavMeshAgent's radius and height from the collider.
		/// </remarks>
		[Header("Appearance")]
		[Tooltip("Minimum uniform scale. 0 or 1 leaves the prefab scale unchanged.")]
		public float MinimumScale = 1f;

		/// <summary>
		/// Maximum uniform scale applied to the spawned NPC.
		/// </summary>
		[Tooltip("Maximum uniform scale. Must be at least the minimum to take effect.")]
		public float MaximumScale = 1f;

		/// <summary>
		/// Injects spawner-specific overrides into the spawned NPC before
		/// <see cref="NPC.OnStartServer"/> runs.
		/// </summary>
		/// <param name="nob">The instantiated network object to configure.</param>
		/// <param name="spawner">The spawner that created this object.</param>
		public override void OnSpawned(NetworkSystemObject nob, SpawnerRuntime spawner)
		{
			NPC npc = nob.GetComponent<NPC>();
			if (npc == null) return;

			/* Every override below resolves to "this spawner's value, or the PREFAB's" — never to
			 * whatever happens to be on the instance.
			 *
			 * Pooled instances are shared between spawners, and an override is a plain field
			 * write that outlives the spawn that made it. A spawner that set an override handed
			 * the instance back to the pool still carrying it, and the next spawner to draw that
			 * instance — one with no override of its own, expecting the prefab default — silently
			 * inherited it. That is how an elite's attribute database, corpse timer and loot table
			 * leak into the ordinary creature that reuses its slot, and it gets worse the busier
			 * the pool is. Reading the defaults back off the prefab makes each spawn independent
			 * of whoever used the object last. */
			NPC prefabNPC = NetworkObject != null ? NetworkObject.GetComponent<NPC>() : null;

			npc.AttributeBonuses = AttributeBonusOverride != null
				? AttributeBonusOverride
				: prefabNPC?.AttributeBonuses;

			npc.CorpseDecayDuration = CorpseDecayDurationOverride > 0f
				? CorpseDecayDurationOverride
				: (prefabNPC != null ? prefabNPC.CorpseDecayDuration : npc.CorpseDecayDuration);

			npc.EmptyCorpseDecayDuration = EmptyCorpseDecayDurationOverride > 0f
				? EmptyCorpseDecayDurationOverride
				: (prefabNPC != null ? prefabNPC.EmptyCorpseDecayDuration : npc.EmptyCorpseDecayDuration);

			npc.LootTable = LootTableOverride != null
				? LootTableOverride
				: prefabNPC?.LootTable;

			ApplyAbilities(npc, prefabNPC);
			ApplyKilledTriggers(npc, prefabNPC);
			ApplyFaction(npc, prefabNPC, spawner);
			ApplyScale(nob);
		}

		/// <summary>
		/// Applies the ability overrides to the NPC's inspector-facing ability list.
		/// </summary>
		/// <remarks>
		/// Mutating <see cref="NPC.Abilities"/> is safe here specifically because the list is a
		/// per-instance field on a pooled object rather than shared prefab state — but a recycled
		/// NPC still carries whatever the previous spawner wrote, so the list is rebuilt from the
		/// settings each time rather than appended to.
		/// </remarks>
		/// <param name="npc">The NPC being configured.</param>
		private void ApplyAbilities(NPC npc, NPC prefabNPC)
		{
			if (npc.Abilities == null)
			{
				npc.Abilities = new List<CachedScriptableObject>();
			}

			/* Rebuilt from the prefab every spawn, for the same reason the scalar overrides above
			 * are. The list is a per-instance field on a pooled object: clearing it only when this
			 * spawner has additions of its own left the previous spawner's additions in place for
			 * any spawner that had none, so a creature could come back knowing an elite's
			 * signature ability. */
			npc.Abilities.Clear();

			if (!ReplacePrefabAbilities &&
				prefabNPC != null &&
				prefabNPC.Abilities != null)
			{
				for (int i = 0; i < prefabNPC.Abilities.Count; ++i)
				{
					CachedScriptableObject template = prefabNPC.Abilities[i];
					if (template != null && !npc.Abilities.Contains(template))
					{
						npc.Abilities.Add(template);
					}
				}
			}

			if (AdditionalAbilities == null || AdditionalAbilities.Count < 1)
			{
				return;
			}

			for (int i = 0; i < AdditionalAbilities.Count; ++i)
			{
				AbilityTemplate template = AdditionalAbilities[i];
				if (template != null && !npc.Abilities.Contains(template))
				{
					npc.Abilities.Add(template);
				}
			}
		}

		/// <summary>
		/// Sets what runs when the NPC is killed: the prefab's own triggers, then this entry's. Rebuilt every spawn, because a
		/// pooled NPC still carries what the last spawner gave it.
		/// </summary>
		private void ApplyKilledTriggers(NPC npc, NPC prefabNPC)
		{
			List<Trigger> triggers = npc.GetComponent<ICharacterDamageController>()?.OnKilledTriggers;
			if (triggers == null)
			{
				return;
			}
			triggers.Clear();
			List<Trigger> own = prefabNPC != null ? prefabNPC.GetComponent<ICharacterDamageController>()?.OnKilledTriggers : null;
			if (own != null)
			{
				triggers.AddRange(own);
			}
			if (OnKilledTriggers != null)
			{
				triggers.AddRange(OnKilledTriggers);
			}
		}

		/// <summary>
		/// Applies the race override (else the prefab's race) and the allegiance.
		/// </summary>
		/// <param name="npc">The NPC being configured.</param>
		/// <param name="prefabNPC">The prefab's NPC, the source of the defaults; null when unknown.</param>
		/// <param name="spawner">The spawner making it, or null (a runtime spawn: <see cref="RuntimeNpcSpawner"/>); its
		/// settlement's holder (<see cref="SpawnerRuntime.SiteOverride"/>) replaces the race when the town is occupied by
		/// another, and the allegiance when squatters of an outlaw faction hold its ruin.</param>
		private void ApplyFaction(NPC npc, NPC prefabNPC, SpawnerRuntime spawner)
		{
			/* The race is the NPC's own (it was the faction controller's). This runs before the spawn, so the
			 * spawn-time setter is the right entry point: the new race travels in the spawn payload, and the Factions
			 * module rebuilds a race-derived standing table from it (NPC.RaceChanged). Without an override the prefab's
			 * race is put back, like every other override here: a pooled instance another spawner made an elf would
			 * otherwise stay an elf, and the race is its side. */
			RaceTemplate race = FactionOverride != null
				? FactionOverride
				: prefabNPC?.RaceTemplate;
			/* A settlement held by another race than it was cut with (occupied): its people spawn as the holder, every entry
			 * of the spawner alike, so the whole town is one race. Only a town-people spawner has an override at all. */
			SiteSpawnOverride site = spawner != null ? spawner.SiteOverride : default;
			RaceTemplate holder = site.Race;
			if (holder != null)
			{
				race = holder;
			}
			if (race != null)
			{
				npc.SetRaceTemplateOnSpawn(race);
			}

			/* Always set, so an entry without one clears whatever the pooled instance last carried. Before the spawn
			 * too: the allegiance travels in the faction controller's spawn payload. A ruin's squatters of an outlaw faction
			 * fight for it whatever their entry says (SiteSpawnOverride.Allegiance). */
			if (npc.TryGet(out IFactionController factionController))
			{
				factionController.SetAllegiance(SpawnerSiteOverrides.AllegianceFor(site.Allegiance, Allegiance));
			}
		}

		/// <summary>
		/// Applies a random uniform scale, keeping the NavMeshAgent's footprint in step with it.
		/// </summary>
		/// <param name="nob">The instantiated network object.</param>
		private void ApplyScale(NetworkSystemObject nob)
		{
			if (MaximumScale <= 0f || MaximumScale < MinimumScale)
			{
				return;
			}

			float minimum = Mathf.Max(MinimumScale, 0.01f);
			float scale = Mathf.Approximately(minimum, MaximumScale)
				? MaximumScale
				: DeterministicRNG.Shared.Range(minimum, MaximumScale);

			// A scale of exactly 1 is the prefab's own; do not disturb it.
			if (Mathf.Approximately(scale, 1f))
			{
				nob.transform.localScale = Vector3.one;
				return;
			}

			nob.transform.localScale = Vector3.one * scale;
		}

		/// <summary>
		/// Resolves the respawn delay range, preferring this spawner's override and falling back
		/// to the NPC prefab's own cadence.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <see cref="SpawnableSettings.MinimumRespawnTime"/> and
		/// <see cref="SpawnableSettings.MaximumRespawnTime"/> are OVERRIDES here, not the values
		/// themselves. Leaving both at zero — which is what an author who has not thought about
		/// respawn timing leaves them at — means "use whatever the prefab says", so a creature
		/// keeps its own cadence at every spawner that can produce it and only differs where
		/// someone deliberately said it should.
		/// </para>
		/// <para>
		/// Zero is the unset marker rather than a separate toggle, matching
		/// <see cref="CorpseDecayDurationOverride"/>. It costs the ability to author a genuinely
		/// instant respawn, which is degenerate for an NPC and was previously the accidental
		/// default for every spawner that left these blank.
		/// </para>
		/// <para>
		/// Only the maximum is tested for "set". A minimum of zero is a legitimate override — "any
		/// time between now and thirty seconds" is a real cadence — whereas a maximum of zero
		/// cannot describe a range at all.
		/// </para>
		/// </remarks>
		/// <param name="minimum">Receives the shortest respawn delay in seconds.</param>
		/// <param name="maximum">Receives the longest respawn delay in seconds.</param>
		public override void ResolveRespawnTimeRange(out float minimum, out float maximum)
		{
			if (MaximumRespawnTime > 0f)
			{
				base.ResolveRespawnTimeRange(out minimum, out maximum);
				return;
			}

			/* Read off the PREFAB, not off any live instance. This is called both when an NPC
			 * despawns and at spawner start-up before anything has been instantiated, so the
			 * prefab is the only source available on both paths — and it is the correct one
			 * regardless, since a pooled instance carries whatever the last spawner to use it
			 * wrote. */
			NPC prefabNPC = NetworkObject != null ? NetworkObject.GetComponent<NPC>() : null;
			if (prefabNPC == null)
			{
				base.ResolveRespawnTimeRange(out minimum, out maximum);
				return;
			}

			minimum = Mathf.Max(0f, prefabNPC.MinimumRespawnTime);
			maximum = Mathf.Max(minimum, prefabNPC.MaximumRespawnTime);
		}

		/// <summary>
		/// Validates the settings, and reports scale ranges that cannot produce a value.
		/// </summary>
		public override void OnValidate()
		{
			base.OnValidate();

			if (CorpseDecayDurationOverride < 0f) CorpseDecayDurationOverride = 0f;
			if (EmptyCorpseDecayDurationOverride < 0f) EmptyCorpseDecayDurationOverride = 0f;
			if (MinimumScale < 0f) MinimumScale = 0f;
			if (MaximumScale < MinimumScale) MaximumScale = MinimumScale;
		}
	}
}
