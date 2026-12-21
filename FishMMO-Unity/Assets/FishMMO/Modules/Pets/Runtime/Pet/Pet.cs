using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents a pet NPC, including owner, abilities, orders, and network payload logic.
	/// </summary>
	public class Pet : NPC, IPersistedPet, IAICompanion
	{
		/// <summary>
		/// Event triggered when a pet's owner ID is read from the network payload.
		/// </summary>
		public static Action<long, Pet> OnReadID;

		/// <summary>
		/// The template defining this pet's abilities and behavior.
		/// </summary>
		public PetAbilityTemplate PetAbilityTemplate;

		/// <summary>
		/// Raised whenever a pet's <see cref="PetOwner"/> changes; the owner is null when the link
		/// is cleared.
		/// </summary>
		/// <remarks>
		/// The server's threat dispatcher listens so that threat against either member of the pair
		/// is threat against both. It lives in the server assembly, which shared code cannot call.
		/// </remarks>
		public static event Action<Pet, ICharacter> OnPetOwnerChanged;

		/// <summary>
		/// The character that owns this pet.
		/// </summary>
		/// <remarks>
		/// Setting it also declares the pair to the server's threat dispatcher (through
		/// <see cref="OnPetOwnerChanged"/>), so that from then on threat against either is threat
		/// against both: hit the owner and the pet answers, hit the pet and the owner answers.
		/// Clearing it (dismissal, death, pool reset) removes the link again. Any owner qualifies;
		/// an NPC handed a pet gets the same rule.
		/// </remarks>
		/// <inheritdoc />
		/// <remarks>A pet fights for its owner (<see cref="PetOwner"/>): the core's companion seam.</remarks>
		public override ICharacter CompanionOwner => PetOwner;

		public ICharacter PetOwner
		{
			get
			{
#if !UNITY_SERVER
				/* Clients: only the server ever assigned this (PetSystem), so on every client a pet had no owner.
				 * HarmRule.Principal(pet) then answered the pet itself, the companion relation could not see an owner and
				 * its own pet as one side, and with aggression on the owner's client predicted hits on its own pet that
				 * the server refused. The owner's ID is in the spawn payload; the owner may spawn after the
				 * pet, so it is resolved here, lazily, and re-checked so a pooled object reused as somebody else is
				 * never kept. */
				if (payloadOwnerID != 0 && (petOwner == null || petOwner.ID != payloadOwnerID))
				{
					petOwner = BaseCharacter.ClientCharacters.TryGetValue(payloadOwnerID, out ICharacter owner) && !ReferenceEquals(owner, this)
						? owner
						: null;
				}
#endif
				return petOwner;
			}
			set
			{
				if (ReferenceEquals(petOwner, value))
				{
					return;
				}

				petOwner = value;
				// Spawn state: the owner's ID travels with the pet (CharacterComponent.OwnerID).
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.OwnerID.Value = value != null ? value.ID : 0;
				}
				OnPetOwnerChanged?.Invoke(this, value);
				AICompanions.RaiseOwnerChanged(this, value);
			}
		}

		/// <summary>Backing field for <see cref="PetOwner"/>.</summary>
		private ICharacter petOwner;

		/// <summary>Clients: the owner's character ID from the spawn payload, which <see cref="PetOwner"/> resolves; 0 for none.</summary>
		private long payloadOwnerID;

		/// <summary>Server: whether this life is counted against the process's player-owned cap (<see cref="ServerObjectCaps"/>).</summary>
		private FishMMO.Core.CapMembership playerOwnedCap;

		/// <summary>
		/// The packed order the attack command tries its target choices in; see
		/// <see cref="PetAttackPriority"/>. Held on the pet as well as the owner's controller so
		/// the server reads it from the creature it is commanding.
		/// </summary>
		public int AttackPriority = PetAttackPriority.Default;

		/// <summary>
		/// How willing this pet is to start a fight on its own.
		/// </summary>
		/// <remarks>
		/// Server-authoritative, and owner-scoped: the owning client learns it from
		/// <see cref="PetControllerComponent"/> on its own character, never from the spawn
		/// payload, and never sets it locally — so a modified client cannot put its pet into a
		/// stance the server disagrees with, and an onlooker is not told what orders somebody
		/// else's pet is under.
		/// </remarks>
		public PetStance Stance { get; set; } = PetStance.Defensive;

		/// <summary>
		/// Whether the pet is heeling or holding position.
		/// </summary>
		/// <remarks>
		/// Owner-scoped for the same reason as <see cref="Stance"/>; see
		/// <see cref="WritePayload"/>.
		/// </remarks>
		public PetMovementOrder MovementOrder { get; set; } = PetMovementOrder.Follow;

		/// <summary>
		/// Which of its owner's pet slots this pet holds, for as long as it is out; the database stores the pet under it.
		/// See <see cref="PetSlotRules"/>. The server assigns it; the owner learns it from the roster (<see cref="PetControllerComponent.Pets"/>).
		/// </summary>
		/// <inheritdoc />
		int IPersistedPet.PersistedTemplateID => PetAbilityTemplate != null ? PetAbilityTemplate.ID : 0;

		/// <inheritdoc />
		IReadOnlyList<int> IPersistedPet.PersistedAbilityIDs => PetAbilityIDs;

		public int Slot { get; set; }

		/// <summary>
		/// The list of ability template IDs that this pet has learned.
		/// The name avoids shadowing <see cref="NPC.Abilities"/> (List&lt;AbilityTemplate&gt;).
		/// </summary>
		public List<int> PetAbilityIDs { get; set; }

		/// <summary>
		/// Attribute values restored from the database, applied at spawn.
		/// </summary>
		/// <remarks>
		/// Staged rather than applied directly for the same reason <see cref="PetAbilityIDs"/> is:
		/// the pet system fills this in before <c>ServerManager.Spawn</c>, and the values can only
		/// be written once <see cref="NPC.OnStartServer"/> has built the attribute controller and
		/// rolled the prefab's own bonuses over it. See <see cref="ApplyPersistedState"/>.
		/// </remarks>
		public List<PetPersistedAttribute> PersistedAttributes { get; set; }

		/// <summary>
		/// Buffs restored from the database, applied at spawn.
		/// </summary>
		public List<PetPersistedBuff> PersistedBuffs { get; set; }

		/// <summary>
		/// Called when the pet is awakened. Initializes the abilities list.
		/// </summary>
		public override void OnAwake()
		{
			base.OnAwake();

			if (PetAbilityIDs == null)
			{
				PetAbilityIDs = new List<int>();
			}
		}

		/// <summary>
		/// Server spawn. Runs after <see cref="NPC.OnStartServer"/> has taught the prefab's own
		/// ability list, and adds anything restored from the database on top.
		/// </summary>
		/// <remarks>
		/// This is the last point at which restored state can be written and still reach clients
		/// in the spawn payload. FishNet invokes the start callbacks during
		/// <c>SpawnWithoutChecks</c> and only writes each observer's payload afterwards, in the
		/// observer rebuild — so anything applied here is serialised, and anything applied after
		/// <c>ServerManager.Spawn</c> returns is not.
		/// </remarks>
		public override void OnStartServer()
		{
			base.OnStartServer();
			// Rented held: the start runs again when the system starts, after the pet system set the owner and the persisted state.
			if (base.IsServerStartHeld)
			{
				return;
			}

			/* Counted here, in the pet's own start, rather than where the pet system spawns it: the stop below is the one
			 * place every way out (a dismissal, a death, the owner leaving, a scene unloading, the pool) passes, and the
			 * count is only trustworthy if its start and stop are symmetrical. The pet system asked for room before
			 * spawning (PetSystem.SpawnAndInitializePet). */
			if (PetOwner is IPlayerCharacter)
			{
				ServerObjectCaps.PlayerOwnedStarted(ref playerOwnedCap);
			}

			LearnPersistedAbilities();
			ApplyPersistedState();
		}

		/// <summary>
		/// Server stop: every way a pet leaves the server (dismissed, killed, its owner gone, its scene unloaded, the
		/// server stopping) ends here, so this is where it stops counting against the player-owned cap.
		/// </summary>
		public override void OnStopServer()
		{
			ServerObjectCaps.PlayerOwnedStopped(ref playerOwnedCap);

			base.OnStopServer();
		}

		/// <summary>
		/// Writes restored attribute values and buffs onto this pet's controllers.
		/// </summary>
		/// <remarks>
		/// Attributes before buffs, matching the order the owner's own state is restored in:
		/// a buff's modifiers are re-applied by <see cref="IBuffController.Apply(Buff, bool)"/>
		/// on top of the base values, so writing the base values second would double-count them.
		/// </remarks>
		private void ApplyPersistedState()
		{
			if (!base.IsServerStarted)
			{
				return;
			}

			ApplyPersistedAttributes();
			ApplyPersistedBuffs();
		}

		/// <summary>
		/// Restores saved attribute values, distinguishing resources by template rather than by
		/// whether their current value happens to be non-zero.
		/// </summary>
		private void ApplyPersistedAttributes()
		{
			if (PersistedAttributes == null ||
				PersistedAttributes.Count < 1 ||
				!this.TryGet(out ICharacterAttributeController attributeController))
			{
				return;
			}

			for (int i = 0; i < PersistedAttributes.Count; ++i)
			{
				PetPersistedAttribute attribute = PersistedAttributes[i];

				/* Asked of the template, never inferred from CurrentValue. A resource sitting at
				 * zero — a pet dismissed at death's door, an empty mana pool — is still a
				 * resource, and filing it as a plain attribute strands the real resource
				 * unrestored while planting a bogus base attribute in its place. */
				CharacterAttributeTemplate template = CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(attribute.TemplateID);
				if (template == null)
				{
					Log.Warning("Pet", $"{gameObject.name} has a persisted attribute template {attribute.TemplateID}, which no longer exists. Skipping.");
					continue;
				}

				if (template.IsResourceAttribute)
				{
					attributeController.SetResourceAttribute(attribute.TemplateID, attribute.Value, attribute.CurrentValue, null);
				}
				else
				{
					attributeController.SetAttribute(attribute.TemplateID, attribute.Value);
				}
			}
		}

		/// <summary>
		/// Rebuilds saved buffs, converting the persisted remaining seconds back into absolute
		/// ticks against this server's clock.
		/// </summary>
		private void ApplyPersistedBuffs()
		{
			if (PersistedBuffs == null ||
				PersistedBuffs.Count < 1 ||
				!this.TryGet(out IBuffController buffController))
			{
				return;
			}

			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (networkLoopManager == null)
			{
				return;
			}

			float tickDelta = (float)networkLoopManager.TickDelta();
			if (tickDelta <= 0f)
			{
				return;
			}

			uint currentTick = buffController.ResolveAuthoritativeTick(networkLoopManager.Tick);

			for (int i = 0; i < PersistedBuffs.Count; ++i)
			{
				PetPersistedBuff persisted = PersistedBuffs[i];

				// At least one tick in the future: a buff restored with an expiry already behind
				// the clock is removed on the very tick it is applied, which reads as the buff
				// simply not surviving the despawn at all.
				uint expiryTick = currentTick + (uint)Math.Max(1.0, Math.Ceiling(persisted.RemainingTime / tickDelta));
				uint nextTickTick = currentTick + (uint)Math.Max(1.0, Math.Ceiling(persisted.TickTime / tickDelta));

				buffController.Apply(new Buff(persisted.TemplateID, expiryTick, nextTickTick, tickDelta, persisted.Stacks, persisted.TickCount));
			}
		}

		/// <summary>
		/// Resets the pet's state, clearing owner, orders, and abilities.
		/// </summary>
		/// <param name="asServer">Whether the reset is performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			payloadOwnerID = 0;
			PetOwner = null;
			PetAbilityTemplate = null;
			Stance = PetStance.Defensive;
			MovementOrder = PetMovementOrder.Follow;
			AttackPriority = PetAttackPriority.Default;
			Slot = 0;

			/* Replace rather than Clear. PetAbilityIDs is assigned by reference when a pet is
			 * restored from the database, so clearing it here would empty the caller's list too —
			 * including the copy the persistence path is about to write back. */
			PetAbilityIDs = new List<int>();

			// Restore payloads are per-spawn. Left in place they would be re-applied to whatever
			// pet next occupies this pool slot.
			PersistedAttributes = null;
			PersistedBuffs = null;
		}

		/// <summary>
		/// Reads the pet's spawn state: the owner's character ID (<see cref="CharacterComponent.OwnerID"/>) and nothing else.
		/// </summary>
		/// <remarks>
		/// See <see cref="WritePayload"/> for why the orders are not here.
		/// </remarks>
		public override void ReadPayload()
		{
			base.ReadPayload();
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			long ownerID = component.OwnerID.Value;
			payloadOwnerID = ownerID;

			// Notify listeners that the owner ID has been read for this pet.
			OnReadID?.Invoke(ownerID, this);
		}

		/// <summary>
		/// Writes the pet's spawn state: the owner's character ID (<see cref="CharacterComponent.OwnerID"/>).
		/// </summary>
		/// <remarks>
		/// <para>
		/// The owner ID genuinely belongs to every observer — <c>Client.OnPetReadId</c> resolves it
		/// to a name for the possessive line on the pet's nameplate, which everyone sees.
		/// </para>
		/// <para>
		/// <see cref="Stance"/> and <see cref="MovementOrder"/> are NOT written. They are the
		/// owner's private command state and no non-owner path reads them; the owner receives both
		/// — plus <see cref="AttackPriority"/>, which was never in the payload at all — from
		/// <see cref="PetControllerComponent"/> on its own character, which the pet system writes
		/// immediately after <c>PersistentPool.Spawn</c> on both spawn paths (a fresh summon and the
		/// database load a relog goes through). That roster is also what lists the pet in
		/// <c>PetController.Pets</c>, so it is already load-bearing: without it the pet UI never binds,
		/// and with it the two bytes here were only ever overwritten by the same values a moment later.
		/// </para>
		/// </remarks>
		public override void WritePayload()
		{
			base.WritePayload();
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			// PetOwner can legitimately be null (no owner yet, or the owner despawned); 0 lets the
			// client resolve "no owner". The owner's setter keeps the member current afterwards.
			component.OwnerID.Value = PetOwner != null ? PetOwner.ID : 0;
		}

		/// <summary>
		/// Returns the pet to the pool immediately, skipping the corpse decay timer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A pet's lifetime is tied to its owner rather than to a spawner, so
		/// it skips the corpse timer and despawns through the network manager directly.
		/// <see cref="NPC.ReturnToPool"/> routes through the spawner, which a pet does not have,
		/// so the previous implementation called it and silently did nothing.
		/// </para>
		/// <para>
		/// A genuine <c>override</c>, not the <c>new</c> it used to be. Method hiding only applies
		/// when the caller's static type is <see cref="Pet"/>; anything holding the pet as an
		/// <see cref="NPC"/> or an <see cref="ISpawnable"/> — which is how the spawner and several
		/// death paths see it — would silently get the NPC corpse behaviour instead, leaving the
		/// pet parked in the world as an immortal, AI-disabled corpse that nothing ever collects.
		/// </para>
		/// <para>
		/// Pooled out of the world scene (<see cref="PersistentPool"/>), as the NPC fallback and loot
		/// are: FishNet leaves a despawned object where it was, and a pet pooled inside an instance
		/// scene died with it when the instance unloaded, while the pool still counted it.
		/// </para>
		/// </remarks>
		public override void Despawn()
		{
			if (NetworkObject != null && base.IsSpawned && base.IsServerStarted)
			{
				PersistentPool.Despawn(NetworkManager, NetworkObject);
				return;
			}

			ReturnToPool();
		}

		/// <summary>
		/// Records the ability template IDs this pet should know.
		/// </summary>
		/// <remarks>
		/// Only records them. Call <see cref="LearnPersistedAbilities"/> to actually teach them to
		/// the ability controller — which is the step that was missing entirely: pet ability IDs
		/// were loaded from the database, held on this list, and saved back out without ever
		/// reaching an <see cref="IAbilityKnowledgeController"/>, so every pet spawned with an empty
		/// spellbook and could never attack.
		/// </remarks>
		/// <param name="abilities">List of ability template IDs to learn.</param>
		public void LearnAbilities(List<int> abilities)
		{
			if (abilities == null)
			{
				return;
			}

			PetAbilityIDs.Clear();
			PetAbilityIDs.AddRange(abilities);

			LearnPersistedAbilities();
		}

		/// <summary>
		/// Teaches every template ID in <see cref="PetAbilityIDs"/> to the pet's ability
		/// controller, skipping any it already knows.
		/// </summary>
		/// <remarks>
		/// Server-only in effect: the controller is populated authoritatively and replicated, the
		/// same way <see cref="NPC"/> teaches its inspector-configured list.
		/// </remarks>
		public void LearnPersistedAbilities()
		{
			if (!base.IsServerStarted)
			{
				return;
			}
			if (PetAbilityIDs == null || PetAbilityIDs.Count < 1)
			{
				return;
			}
			if (!this.TryGet(out IAbilityKnowledgeController abilityController))
			{
				return;
			}
			TeachAbilities(PetAbilityIDs, abilityController, gameObject.name);
		}

		/// <summary>
		/// Teaches the abilities behind <paramref name="templateIDs"/> to <paramref name="abilityController"/>, skipping
		/// empty entries, abilities it already knows and templates that no longer exist.
		/// </summary>
		/// <param name="templateIDs">Ability template IDs.</param>
		/// <param name="abilityController">The controller that learns them.</param>
		/// <param name="petName">The pet's name, for the warning about a missing template.</param>
		public static void TeachAbilities(List<int> templateIDs, IAbilityKnowledgeController abilityController, string petName)
		{
			for (int i = 0; i < templateIDs.Count; ++i)
			{
				int templateID = templateIDs[i];
				// Only zero means "none": template IDs are hashes, and about half of them are negative.
				if (templateID == 0)
				{
					continue;
				}

				if (abilityController.KnownAbilities.ContainsKey(templateID))
				{
					continue;
				}

				AbilityTemplate template = AbilityTemplate.Get<AbilityTemplate>(templateID);
				if (template == null)
				{
					Log.Warning("Pet", $"{petName} has persisted ability template {templateID}, which no longer exists. Skipping.");
					continue;
				}

				// Template ID doubles as the instance ID, matching how NPC learns its abilities.
				abilityController.LearnAbility(new Ability(templateID, template));
			}
		}

		/// <summary>
		/// Records the abilities the pet currently knows into <see cref="PetAbilityIDs"/> so they
		/// survive a despawn / re-summon cycle.
		/// </summary>
		/// <remarks>
		/// Called by the pet system before persisting. Without it, abilities granted at summon
		/// time from the <see cref="PetAbilityTemplate"/> were never written to the database and a
		/// re-logged pet came back empty.
		/// </remarks>
		public void CaptureKnownAbilities()
		{
			if (!this.TryGet(out IAbilityKnowledgeController abilityController))
			{
				return;
			}

			PetAbilityIDs.Clear();
			foreach (KeyValuePair<long, Ability> pair in abilityController.KnownAbilities)
			{
				Ability ability = pair.Value;
				if (ability != null && ability.Template != null)
				{
					PetAbilityIDs.Add(ability.Template.ID);
				}
			}
		}
	}
}
