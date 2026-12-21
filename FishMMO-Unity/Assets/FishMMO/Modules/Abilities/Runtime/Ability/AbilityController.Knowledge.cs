using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Partial class for AbilityController handling ability knowledge management,
	/// including tracking and learning base abilities, ability events, and ability instances.
	/// </summary>
	public partial class AbilityController
	{
		/// <summary>
		/// Event invoked when a new ability is added to the character.
		/// </summary>
		public event Action<Ability> OnAddAbility;

		/// <summary>
		/// Event invoked when a new base ability is learned.
		/// </summary>
		public event Action<BaseAbilityTemplate> OnAddKnownAbility;

		/// <summary>
		/// Event invoked when a new ability event is learned.
		/// </summary>
		public event Action<AbilityEvent> OnAddKnownAbilityEvent;

		/// <inheritdoc />
		public event Action<long> OnRemoveAbility;

		/// <summary>
		/// All known abilities for this character, indexed by ability ID.
		/// </summary>
		/// <remarks>
		/// SECURITY: This dictionary must only be populated via server-authoritative
		/// code paths (the server's own grants, and a client reading <see cref="AbilityControllerComponent.Abilities"/>). All activation methods
		/// (<see cref="Activate"/>, <see cref="CanActivate"/>) gate on membership
		/// in this dictionary, so a desync or bug that adds an unearned ability
		/// would let the character activate it. Ensure no client-only code path
		/// can insert entries.
		/// </remarks>
		public SortedDictionary<long, Ability> KnownAbilities { get; private set; }

		/// <summary>
		/// Reverse index mapping ability template IDs to ability instance IDs.
		/// Enables O(1) <see cref="KnowsLearnedAbility"/> lookups instead of O(n) scans.
		/// </summary>
		private Dictionary<int, long> templateToAbilityID;

		/// <summary>
		/// True when this character has learned something the database has not been told about.
		/// </summary>
		/// <remarks>
		/// Knowledge is the one sub-entity the character save never wrote: it was persisted only by
		/// the paths that grant it, one row at a time, so anything that learned by another route —
		/// a scroll, a lore object — knew it until relog and then did not. The save reads this flag
		/// and clears it once the write lands.
		/// </remarks>
		public bool KnowledgeDirty { get; set; }

		/// <inheritdoc/>
		public long KnowledgeVersion { get; private set; }

		/// <inheritdoc/>
		public uint KnownAbilitiesVersion => knownAbilitiesVersion;

		/// <summary>See <see cref="KnownAbilitiesVersion"/>; raised wherever <see cref="KnownAbilities"/> changes.</summary>
		private uint knownAbilitiesVersion;

		/// <summary>
		/// All known base ability template IDs for this character.
		/// </summary>
		public HashSet<int> KnownBaseAbilities { get; private set; }

		/// <summary>
		/// All known ability event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityEvents { get; private set; }

		/// <summary>
		/// All known OnTick event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityOnTickEvents { get; private set; }

		/// <summary>
		/// All known OnHit event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityOnHitEvents { get; private set; }

		/// <summary>
		/// All known OnPreSpawn event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityOnPreSpawnEvents { get; private set; }

		/// <summary>
		/// All known OnSpawn event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityOnSpawnEvents { get; private set; }

		/// <summary>
		/// All known OnDestroy event template IDs for this character.
		/// </summary>
		public HashSet<int> KnownAbilityOnDestroyEvents { get; private set; }

		/// <summary>
		/// Checks if the controller knows a base ability with the given template ID.
		/// </summary>
		/// <param name="templateID">The base ability template ID to check.</param>
		/// <returns>True if the base ability is known, false otherwise.</returns>
		public bool KnowsAbility(int templateID)
		{
			return KnownBaseAbilities?.Contains(templateID) ?? false;
		}

		/// <summary>
		/// Adds the provided base ability templates to the known base abilities set.
		/// </summary>
		/// <param name="abilityTemplates">List of base ability templates to learn.</param>
		/// <returns>True if any templates were learned, false if input is null.</returns>
		public bool LearnBaseAbilities(List<BaseAbilityTemplate> abilityTemplates = null)
		{
			if (abilityTemplates == null)
			{
				return false;
			}

			for (int i = 0; i < abilityTemplates.Count; ++i)
			{
				LearnBaseAbility(abilityTemplates[i]);
			}
			return true;
		}

		/// <summary>
		/// Adds a single base ability template to the known base abilities set without allocating a list.
		/// </summary>
		/// <param name="template">The base ability template to learn.</param>
		/// <returns>True if the template was learned, false if input is null.</returns>
		public bool LearnBaseAbility(BaseAbilityTemplate template)
		{
			if (template == null)
			{
				return false;
			}

			/* Only when it is NEW. The set add is idempotent, but the event and the dirty mark are
			 * not: a re-learn that raised the event would put a second row in the abilities panel,
			 * and one that marked the character dirty would rewrite the whole knowledge table on
			 * the next save for nothing. */
			if (!KnownBaseAbilities.Add(template.ID))
			{
				return true;
			}

			// Server: the owner's layer carries it to the owner (AbilityControllerOwnerComponent).
			if (base.IsServerStarted && base.Component != null)
			{
				base.Component.KnownBaseAbilities.Add(template.ID);
			}

			KnowledgeDirty = true;
			++KnowledgeVersion;
			OnAddKnownAbility?.Invoke(template);
			return true;
		}

		/// <summary>
		/// Checks if the controller knows the specified ability event by event ID.
		/// </summary>
		/// <param name="eventID">The event template ID to check.</param>
		/// <returns>True if the event is known, false otherwise.</returns>
		public bool KnowsAbilityEvent(int eventID)
		{
			return KnownAbilityEvents?.Contains(eventID) ?? false;
		}

		/// <summary>
		/// Adds the provided ability events to the known event sets, categorizing them by event type.
		/// </summary>
		/// <param name="abilityEvents">List of ability events to learn.</param>
		/// <returns>True if any events were learned, false if input is null.</returns>
		public bool LearnAbilityEvents(List<AbilityEvent> abilityEvents = null)
		{
			if (abilityEvents == null)
			{
				return false;
			}

			foreach (AbilityEvent abilityEvent in abilityEvents)
			{
				LearnAbilityEvent(abilityEvent);
			}
			return true;
		}

		/// <summary>
		/// Adds a single ability event to the known event sets without allocating a list.
		/// </summary>
		/// <param name="abilityEvent">The ability event to learn.</param>
		/// <returns>True if the event was learned, false if input is null.</returns>
		public bool LearnAbilityEvent(AbilityEvent abilityEvent)
		{
			if (abilityEvent == null)
			{
				return false;
			}

			// New only — see LearnBaseAbility for why the event and the dirty mark are gated.
			if (!KnownAbilityEvents.Add(abilityEvent.ID))
			{
				return true;
			}

			// Server: the owner's layer carries it to the owner (AbilityControllerOwnerComponent).
			if (base.IsServerStarted && base.Component != null)
			{
				base.Component.KnownAbilityEvents.Add(abilityEvent.ID);
			}

			CategorizeAbilityEvent(abilityEvent);
			KnowledgeDirty = true;
			++KnowledgeVersion;
			OnAddKnownAbilityEvent?.Invoke(abilityEvent);
			return true;
		}

		/// <summary>
		/// Categorizes a single ability event into the appropriate known event type set for fast lookup.
		/// </summary>
		/// <param name="abilityEvent">The ability event to categorize. Must not be null.</param>
		private void CategorizeAbilityEvent(AbilityEvent abilityEvent)
		{
			switch (abilityEvent)
			{
				case AbilityOnTickEvent _:
					KnownAbilityOnTickEvents.Add(abilityEvent.ID);
					break;
				case AbilityOnHitEvent _:
					KnownAbilityOnHitEvents.Add(abilityEvent.ID);
					break;
				case AbilityOnPreSpawnEvent _:
					KnownAbilityOnPreSpawnEvents.Add(abilityEvent.ID);
					break;
				case AbilityOnSpawnEvent _:
					KnownAbilityOnSpawnEvents.Add(abilityEvent.ID);
					break;
				case AbilityOnDestroyEvent _:
					KnownAbilityOnDestroyEvents.Add(abilityEvent.ID);
					break;
			}
		}

		/// <summary>
		/// Checks if the controller knows an ability instance with the given template ID.
		/// Uses the <see cref="templateToAbilityID"/> reverse index for O(1) lookups.
		/// </summary>
		/// <param name="templateID">The template ID to check.</param>
		/// <returns>True if the ability is known, false otherwise.</returns>
		public bool KnowsLearnedAbility(int templateID)
		{
			return templateToAbilityID != null && templateToAbilityID.ContainsKey(templateID);
		}

		/// <summary>
		/// True when learning <paramref name="abilityID"/> would take <paramref name="character"/> past
		/// <see cref="NpcStorageCaps.MaxAbilities"/>: a character that is not a player, already at the cap, learning an
		/// ability it does not know yet (re-learning a known one replaces it and takes no new slot). Pure.
		/// </summary>
		/// <param name="character">The learner.</param>
		/// <param name="known">Its known abilities, by ability ID.</param>
		/// <param name="abilityID">The ability being learned.</param>
		internal static bool ExceedsNpcAbilityCap(ICharacter character, IDictionary<long, Ability> known, long abilityID)
		{
			return known != null &&
				known.Count >= NpcStorageCaps.MaxAbilities &&
				!known.ContainsKey(abilityID) &&
				NpcStorageCaps.AppliesTo(character);
		}

		/// <summary>
		/// Adds the given ability to the known abilities set, and applies any remaining cooldown if specified.
		/// </summary>
		/// <param name="ability">The ability to learn.</param>
		/// <param name="remainingCooldown">Optional remaining cooldown to apply to the ability.</param>
		/// <remarks>
		/// SECURITY: This method is public because it implements
		/// <see cref="IAbilityKnowledgeController.LearnAbility"/>. All current call sites
		/// are server-authoritative:
		/// <list type="bullet">
		/// <item><description>AbilityController.Networking.cs: ReadAbilities, a client reading the server's <see cref="AbilityControllerComponent.Abilities"/> (server sync).</description></item>
		/// <item><description>NPC.cs — server-side NPC initialisation.</description></item>
		/// <item><description>CharacterSystem.Loading.cs — server-side character loading from DB.</description></item>
		/// <item><description>AbilityCraftingSystem.Craft.cs (the Ability Crafting module) — server-side ability crafting.</description></item>
		/// </list>
		/// If a new call site is added that is reachable from client-controlled input
		/// (e.g., a broadcast handler), it MUST perform its own server-side validation
		/// before calling this method. An attacker with a crafted packet could otherwise
		/// grant themselves arbitrary abilities.
		/// </remarks>
		public void LearnAbility(Ability ability, float remainingCooldown = 0.0f)
		{
			if (ability == null)
			{
				return;
			}
			/* An NPC knows at most NpcStorageCaps.MaxAbilities (the hard cap for fixed-size storage, one cooldown per
			 * ability). Whatever grants more than that — the kit path truncates and warns on its own — is refused here,
			 * once the cap is reached, rather than growing the set. Players are not capped. */
			if (ExceedsNpcAbilityCap(Character, KnownAbilities, ability.ID))
			{
				AbilityGrantsInstaller.WarnOverCapOnce(Character.GameObject != null ? Character.GameObject.name : Character.Name,
					KnownAbilities.Count + 1, NpcStorageCaps.MaxAbilities);
				return;
			}
			KnownAbilities[ability.ID] = ability;
			longestKnownAbilityRangeDirty = true;
			knownAbilityListDirty = true;
			unchecked { knownAbilitiesVersion++; }
			ForgetCastSettings();

			// Update reverse index for O(1) KnowsLearnedAbility lookups.
			if (ability.Template != null)
			{
				templateToAbilityID ??= new Dictionary<int, long>();
				templateToAbilityID[ability.Template.ID] = ability.ID;

				// Server: every reader is told, the owner and its observers alike (AbilityControllerComponent).
				if (base.IsServerStarted && base.Component != null)
				{
					WriteAbility(base.Component, ability);
				}
			}

			// If a cooldown is specified, apply it to the cooldown controller.
			if (remainingCooldown > 0.0f &&
				Character.TryGet(out ICooldownController cooldownController))
			{
				float cooldownReduction = CalculateSpeedReduction(CooldownReductionTemplate);
				float cooldown = ability.Cooldown * cooldownReduction;
				uint currentTick = cooldownController.ResolveAuthoritativeTick(base.NetworkLoopManager.Tick);

				cooldownController.AddCooldown(ability.ID, CooldownInstance.FromRemainingSeconds(
					currentTick, cooldown, remainingCooldown, (float)base.NetworkLoopManager.TickDelta()));
			}
		}

		/// <summary>
		/// Server: states <paramref name="ability"/> in <paramref name="component"/>: its template under its ID in
		/// <see cref="AbilityControllerComponent.Abilities"/>, and an <see cref="AbilityEventEntry"/> per crafted event (its
		/// <see cref="Ability.TypeOverride"/> among them) in <see cref="AbilityControllerComponent.AbilityEvents"/>.
		/// </summary>
		/// <remarks>
		/// The ability's earlier entries are removed first, so a re-learn restates its events rather than adding them twice.
		/// </remarks>
		/// <param name="component">The controller's component.</param>
		/// <param name="ability">The ability learned; its template is set.</param>
		private static void WriteAbility(AbilityControllerComponent component, Ability ability)
		{
			component.Abilities[ability.ID] = ability.Template.ID;

			RemoveAbilityEventEntries(component, ability.ID);
			AbilityEvent[] orderedEvents = ability.OrderedAbilityEvents;
			for (int i = 0; i < orderedEvents.Length; ++i)
			{
				component.AbilityEvents.Add(new AbilityEventEntry
				{
					AbilityID = ability.ID,
					EventID = orderedEvents[i].ID,
				});
			}
			if (ability.TypeOverride != null)
			{
				component.AbilityEvents.Add(new AbilityEventEntry
				{
					AbilityID = ability.ID,
					EventID = ability.TypeOverride.ID,
				});
			}
		}

		/// <summary>
		/// Server: removes every <see cref="AbilityEventEntry"/> of <paramref name="abilityID"/> from
		/// <see cref="AbilityControllerComponent.AbilityEvents"/>.
		/// </summary>
		/// <param name="component">The controller's component.</param>
		/// <param name="abilityID">The ability instance whose entries go.</param>
		private static void RemoveAbilityEventEntries(AbilityControllerComponent component, long abilityID)
		{
			// Backwards, so a removal does not move an entry not yet visited.
			for (int i = component.AbilityEvents.Count - 1; i >= 0; --i)
			{
				if (component.AbilityEvents[i].AbilityID == abilityID)
				{
					component.AbilityEvents.RemoveAt(i);
				}
			}
		}

		/// <summary>
		/// Files an ability this peer was told about because it OBSERVES the caster.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Goes straight into <see cref="KnownAbilities"/>. An observer's copy of a peer's set is
		/// written once by <c>ReadPayload</c> when it starts observing, so without this anything
		/// the caster learned afterwards stayed unknown and every cast of it was dropped by
		/// <c>OnAbilityActivatedBroadcast</c> — invisible for the rest of the session.
		/// <c>AbilityLearnedObserverBroadcast</c> is what closes that gap.
		/// </para>
		/// <para>
		/// <b>This used to land in a separate observer-only dictionary</b> so that
		/// <see cref="CanActivate"/>, which gates on <see cref="KnownAbilities"/>, could keep the
		/// invariant that only server-authoritative paths populate it. A local client is required to
		/// hold an observed character's real state — Inspect and faction/aggro evaluation read it,
		/// not just the renderer — so the parallel set was the wrong shape and is gone. The
		/// invariant is preserved more cheaply by the owner check below.
		/// </para>
		/// <para>
		/// <b>Never applied to our own character.</b> The owner learns through the authoritative
		/// <c>KnownAbilityAddBroadcast</c> family, which is registered for the owner alone. This
		/// message only ever describes somebody else, so refusing it on our own character costs
		/// nothing and means a forged learn can never reach the dictionary an activation is gated
		/// on.
		/// </para>
		/// </remarks>
		/// <param name="abilityID">The ability instance id used by activation broadcasts.</param>
		/// <param name="template">The template the ability was built from.</param>
		/// <param name="abilityEvents">Crafted event ids, or null.</param>
		public void RegisterObservedAbility(long abilityID, AbilityTemplate template, List<int> abilityEvents)
		{
			if (template == null || abilityID == NO_ABILITY || KnownAbilities == null)
			{
				return;
			}

			if (base.IsOwner)
			{
				return;
			}

			// Already known — the payload copy, or an earlier learn, wins.
			if (KnownAbilities.ContainsKey(abilityID))
			{
				return;
			}

			KnownAbilities[abilityID] = new Ability(abilityID, template, abilityEvents);
			/* The reverse index too, exactly as LearnAbility maintains it.
			 *
			 * It was left out on the reasoning that KnowsLearnedAbility only ever gates the local
			 * player, which never reaches this method. But the index is not only read — RemoveAbility
			 * WRITES to it, keyed by template, and an ability that is in KnownAbilities without a
			 * matching entry made those two structures disagree about what a template names. See
			 * RemoveAbility for the removal that used to take the wrong entry out. */
			templateToAbilityID ??= new Dictionary<int, long>();
			templateToAbilityID[template.ID] = abilityID;
			longestKnownAbilityRangeDirty = true;
			knownAbilityListDirty = true;
			unchecked { knownAbilitiesVersion++; }
			ForgetCastSettings();
		}

		/// <summary>
		/// Resolves an ability for the visual reproduction paths (activation and destroy broadcasts).
		/// </summary>
		/// <remarks>
		/// A thin wrapper over <see cref="KnownAbilities"/>, kept as its own method because the call
		/// sites are the VISUAL paths and naming them as such is what stops somebody reaching for this
		/// to decide whether a character may cast. That remains <see cref="CanActivate"/>'s job.
		/// </remarks>
		public bool TryGetAbilityForVisuals(long abilityID, out Ability ability)
		{
			if (KnownAbilities != null && KnownAbilities.TryGetValue(abilityID, out ability))
			{
				return true;
			}
			ability = null;
			return false;
		}

		/// <summary>
		/// Removes the ability with the given reference ID from the known abilities set.
		/// </summary>
		/// <param name="referenceID">The ability reference ID to remove.</param>
		public void RemoveAbility(long referenceID)
		{
			/* The index maps ONE template to ONE ability id, and the last writer wins, so two
			 * abilities built from the same template leave the index naming only the later of them.
			 * Removing the earlier one used to delete the mapping for an ability that is still known,
			 * and KnowsLearnedAbility reported false for something the character still has. Testing
			 * the mapped id first makes the removal precise in that direction.
			 *
			 * The other direction needs a re-point rather than a removal: forgetting the LATER one
			 * would otherwise drop the mapping while the earlier copy is still known, and the craft
			 * and merchant gates — which ask KnowsLearnedAbility — would let a third copy through.
			 * So when the mapped id is the one going, the index is handed to whichever same-template
			 * ability survives, if any. */
			KnownAbilities.TryGetValue(referenceID, out Ability removedAbility);
			longestKnownAbilityRangeDirty = true;
			knownAbilityListDirty = true;
			unchecked { knownAbilitiesVersion++; }
			ForgetCastSettings();
			if (!KnownAbilities.Remove(referenceID))
			{
				// Nothing was bound to that ID; do not raise a removal nobody can act on.
				return;
			}

			// Server: every reader removes it as the member loses it (AbilityControllerComponent).
			if (base.IsServerStarted && base.Component != null)
			{
				AbilityControllerComponent component = base.Component;
				component.Abilities.Remove(referenceID);
				RemoveAbilityEventEntries(component, referenceID);
			}

			if (removedAbility?.Template != null &&
				templateToAbilityID != null &&
				templateToAbilityID.TryGetValue(removedAbility.Template.ID, out long mappedAbilityID) &&
				mappedAbilityID == referenceID)
			{
				int templateID = removedAbility.Template.ID;
				templateToAbilityID.Remove(templateID);
				foreach (Ability survivor in KnownAbilities.Values)
				{
					if (survivor?.Template != null && survivor.Template.ID == templateID)
					{
						templateToAbilityID[templateID] = survivor.ID;
						break;
					}
				}
			}

			OnRemoveAbility?.Invoke(referenceID);
		}
	}
}