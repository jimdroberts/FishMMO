using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Messages;
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controller for managing pet entities attached to a character. Handles pet state, the owner's roster and orders
	/// (<see cref="PetControllerComponent"/>), and event invocation.
	/// </summary>
	/// <remarks>
	/// A pet is server-controlled, so its owner is not its controller and an owner-only layer on the pet would reach nobody.
	/// What the owner's panel shows (which pets are out, their slots, the orders) therefore lives here, on the owner's own
	/// character, whose controller the owner is.
	/// </remarks>
	public class PetController : CharacterPart<PetControllerComponent>, IPetController, IPetRoster
	{
		/// <summary>Backing list for <see cref="Pets"/>, oldest first.</summary>
		private readonly List<Pet> pets = new List<Pet>();

		/// <inheritdoc />
		/// <remarks>
		/// Changes go through <see cref="AddPet"/> and <see cref="RemovePet"/>, which drive the server's damage subscription:
		/// see <see cref="UpdateDamageSubscription"/>.
		/// </remarks>
		/// <inheritdoc />
		int IPetRoster.PetSlotCount => pets.Count;

		/// <inheritdoc />
		IPersistedPet IPetRoster.PetAt(int index) => index >= 0 && index < pets.Count ? pets[index] : null;

		/// <inheritdoc />
		bool IPetRoster.AllPetSlotsTaken => pets.Count >= PetSlotRules.ClampSlots(PetSlots);

		public IReadOnlyList<Pet> Pets => pets;

		/// <summary>
		/// The character attribute that holds the pet slots. Zero: the "Pet Slots" asset (<see cref="PetSlotRules.DefaultAttributeID"/>).
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		[Tooltip("The character attribute that holds this character's pet slots. Empty: the \"Pet Slots\" attribute.")]
		public int PetSlotsTemplateID;

		/// <summary>The template ID <see cref="PetSlots"/> reads.</summary>
		public int PetSlotsAttributeID => PetSlotsTemplateID != 0 ? PetSlotsTemplateID : PetSlotRules.DefaultAttributeID;

		/// <inheritdoc />
		/// <remarks>
		/// Read from the attribute every time, never cached: equipment, buffs and (later) archetypes move it through the
		/// attribute's modifiers, and the saved base value is the character's own.
		/// </remarks>
		public int PetSlots
		{
			get
			{
				CharacterAttribute attribute = null;
				bool has = Character != null &&
					Character.TryGet(out ICharacterAttributeController attributes) &&
					attributes.TryGetAttribute(PetSlotsAttributeID, out attribute);
				return PetSlotRules.SlotsFrom(has, has ? attribute.FinalValue : 0);
			}
		}

		/// <inheritdoc />
		public event Action<IPetController> OnPetSlotsReduced;

		/// <summary>The Pet Slots attribute this controller is listening to on the server, while it has pets.</summary>
		private CharacterAttribute subscribedSlots;

		/// <inheritdoc />
		public bool AddPet(Pet pet)
		{
			if (pet == null || pets.Contains(pet))
			{
				return false;
			}
			pets.Add(pet);
			UpdateDamageSubscription();
			return true;
		}

		/// <inheritdoc />
		/// <remarks>By reference, so a pet whose object Unity has already destroyed can still be unlisted.</remarks>
		public bool RemovePet(Pet pet)
		{
			for (int i = 0; i < pets.Count; ++i)
			{
				if (ReferenceEquals(pets[i], pet))
				{
					pets.RemoveAt(i);
					UpdateDamageSubscription();
					return true;
				}
			}
			return false;
		}

		/// <inheritdoc />
		/// <remarks>The server's roster is emptied with it (<see cref="PetControllerComponent.Pets"/>).</remarks>
		public void ClearPets()
		{
			pets.Clear();
			UpdateDamageSubscription();
			if (TryGetServerComponent(out PetControllerComponent component))
			{
				component.Pets.Clear();
			}
		}

		/// <summary>True when <paramref name="character"/> is one of this controller's pets.</summary>
		private bool IsOurPet(ICharacter character)
		{
			for (int i = 0; i < pets.Count; ++i)
			{
				if (ReferenceEquals(pets[i], character))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// The pets' combat stance as this peer currently understands it.
		/// </summary>
		/// <remarks>
		/// Mirrored here as well as on each pet so the UI has something to bind to
		/// between a pet being dismissed and re-summoned. The server's is also written to the component, which carries it
		/// to the owner (what the stance broadcast did).
		/// </remarks>
		public PetStance Stance
		{
			get { return stance; }
			set
			{
				stance = value;
				if (TryGetServerComponent(out PetControllerComponent component))
				{
					component.Stance.Value = value;
				}
			}
		}

		private PetStance stance = PetStance.Defensive;

		/// <summary>
		/// The pets' movement order as this peer currently understands it.
		/// </summary>
		/// <remarks>The server's is also written to the component (what the movement order broadcast did).</remarks>
		public PetMovementOrder MovementOrder
		{
			get { return movementOrder; }
			set
			{
				movementOrder = value;
				if (TryGetServerComponent(out PetControllerComponent component))
				{
					component.MovementOrder.Value = value;
				}
			}
		}

		private PetMovementOrder movementOrder = PetMovementOrder.Follow;

		/// <inheritdoc />
		/// <remarks>The server's is also written to the component (what the attack priority broadcast confirmed).</remarks>
		public int AttackPriority
		{
			get { return attackPriority; }
			set
			{
				attackPriority = value;
				if (TryGetServerComponent(out PetControllerComponent component))
				{
					component.AttackPriority.Value = value;
				}
			}
		}

		private int attackPriority = PetAttackPriority.Default;

		/// <summary>Server: the component to write, while this peer runs the server and the part's system is linked.</summary>
		private bool TryGetServerComponent(out PetControllerComponent component)
		{
			component = base.Component;
			return component != null && base.IsStarted(NetworkRole.Server);
		}

		/// <inheritdoc />
		public void WritePetAdd(Pet pet)
		{
			if (pet == null || !TryGetServerComponent(out PetControllerComponent component))
			{
				return;
			}
			// The orders ride with it, as they did in the add: written first, so the owner applies them before the pet.
			component.Stance.Value = stance;
			component.MovementOrder.Value = movementOrder;
			component.AttackPriority.Value = attackPriority;
			component.Pets[pet.ID] = (byte)pet.Slot;
		}

		/// <inheritdoc />
		public void WritePetRemove(long petID)
		{
			if (!TryGetServerComponent(out PetControllerComponent component))
			{
				return;
			}
			component.Pets.Remove(petID);
		}

		/// <summary>
		/// Server: writes the orders in force and the roster as the part's system links, so the owner's first read holds them
		/// rather than the members' zero values (a passive stance) or a previous owner's pets (the character is pooled).
		/// </summary>
		protected override void OnSystemLinked()
		{
			if (TryGetServerComponent(out PetControllerComponent component))
			{
				component.Stance.Value = stance;
				component.MovementOrder.Value = movementOrder;
				component.AttackPriority.Value = attackPriority;
				component.Pets.Clear();
				for (int i = 0; i < pets.Count; ++i)
				{
					if (pets[i] != null)
					{
						component.Pets[pets[i].ID] = (byte)pets[i].Slot;
					}
				}
			}
#if !UNITY_SERVER
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (readingPets)
			{
				ReadPets();
			}
#endif
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
#if !UNITY_SERVER
			base.Component.MembersChanged -= OnComponentMembersChanged;
#endif
		}

		[Header("ECA - Pet")]
		[Tooltip("Triggers invoked when a pet is summoned.")]
		[SerializeField]
		private List<Trigger> onPetSummonTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when a pet is dismissed or destroyed.")]
		[SerializeField]
		private List<Trigger> onPetDismissTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnPetSummonTriggers => onPetSummonTriggers;
		/// <inheritdoc />
		public List<Trigger> OnPetDismissTriggers => onPetDismissTriggers;

		/// <summary>
		/// Raised on the server when this controller's owner is damaged by a hostile character.
		/// </summary>
		/// <remarks>
		/// A defensive pet has to know its owner is under attack, and the owner is a player with
		/// no aggression table of its own to read. Subscribing here — one handler per player,
		/// mirroring what the server's <c>AggressionState</c> already does per NPC — is what lets a
		/// defensive pet come to its owner's aid instead of watching.
		/// </remarks>
		public event Action<IPetController, ICharacter> OnOwnerAttacked;

		/// <summary>
		/// True once the server-side damage subscription has been taken, so it is released exactly
		/// once.
		/// </summary>
		private bool subscribedToDamage;

		/// <summary>
		/// Called when the network object starts. The damage subscription is taken lazily, when a
		/// pet actually exists.
		/// </summary>
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();

			UpdateDamageSubscription();
		}

		/// <summary>
		/// Holds the global damage subscription for exactly as long as this controller has a pet.
		/// </summary>
		/// <remarks>
		/// <see cref="ICharacterDamageController.OnDamaged"/> is a single static event raised for
		/// every point of damage dealt anywhere on the server. Subscribing one handler per player
		/// for the whole of that player's session — which is what taking the subscription in
		/// OnStartNetwork amounted to — makes the cost of a single hit proportional to the number
		/// of players logged in, and all but a handful of those handlers exist only to compare
		/// two references and return. On a populated scene server that is millions of delegate
		/// invocations a second spent discovering that nobody cares.
		/// <para>
		/// Scoping it to "has a pet" costs one comparison per assignment and leaves the handler
		/// list the length of the number of players who actually have a pet out.
		/// </para>
		/// </remarks>
		private void UpdateDamageSubscription()
		{
			bool wanted = pets.Count > 0 && base.IsServerStarted;

			UpdateSlotsSubscription(wanted);

			if (wanted == subscribedToDamage)
			{
				return;
			}

			if (wanted)
			{
				ICharacterDamageController.OnDamaged += CharacterDamageController_OnDamaged;
				subscribedToDamage = true;
			}
			else
			{
				ReleaseDamageSubscription();
			}
		}

		/// <summary>
		/// Releases the global damage subscription.
		/// </summary>
		public override void OnStopNetwork()
		{
			ReleaseDamageSubscription();

			base.OnStopNetwork();
		}

		/// <inheritdoc />
		public override void OnDestroying()
		{
			ReleaseDamageSubscription();
			OnOwnerAttacked = null;
			OnPetSlotsReduced = null;

			base.OnDestroying();
		}

		/// <summary>
		/// Drops the global damage subscription if it is held.
		/// </summary>
		private void ReleaseDamageSubscription()
		{
			UpdateSlotsSubscription(false);

			if (!subscribedToDamage)
			{
				return;
			}
			ICharacterDamageController.OnDamaged -= CharacterDamageController_OnDamaged;
			subscribedToDamage = false;
		}

		/// <summary>
		/// Listens to the Pet Slots attribute on the server for as long as there is a pet, so a slot count that falls under
		/// a pet (an item taken off, a buff ending) can dismiss it. Per character, so it costs nothing to anyone else.
		/// </summary>
		private void UpdateSlotsSubscription(bool wanted)
		{
			CharacterAttribute target = null;
			if (wanted && Character != null && Character.TryGet(out ICharacterAttributeController attributes))
			{
				attributes.TryGetAttribute(PetSlotsAttributeID, out target);
			}

			if (ReferenceEquals(target, subscribedSlots))
			{
				return;
			}
			if (subscribedSlots != null)
			{
				subscribedSlots.OnAttributeUpdated -= OnPetSlotsAttributeUpdated;
			}
			subscribedSlots = target;
			if (subscribedSlots != null)
			{
				subscribedSlots.OnAttributeUpdated += OnPetSlotsAttributeUpdated;
			}
		}

		/// <summary>Raises <see cref="OnPetSlotsReduced"/> when the new slot count leaves a pet outside it.</summary>
		private void OnPetSlotsAttributeUpdated(CharacterAttribute attribute)
		{
			int slots = PetSlots;
			for (int i = 0; i < pets.Count; ++i)
			{
				if (pets[i] != null && pets[i].Slot >= slots)
				{
					OnPetSlotsReduced?.Invoke(this);
					return;
				}
			}
		}

		/// <summary>
		/// Forwards "my owner was just hit" to whoever is listening, for defensive pets.
		/// </summary>
		/// <param name="attacker">The character that dealt the damage.</param>
		/// <param name="defender">The character that took the damage.</param>
		/// <param name="amount">Damage dealt.</param>
		/// <param name="damageAttribute">The damage type.</param>
		private void CharacterDamageController_OnDamaged(ICharacter attacker, ICharacter defender, int amount, DamageAttributeTemplate damageAttribute)
		{
			// This is a global event; ignore everything that is not an attack on our character.
			if (defender != Character || attacker == null || attacker == Character)
			{
				return;
			}

			// Never turn a pet on its own owner.
			if (IsOurPet(attacker))
			{
				return;
			}

			OnOwnerAttacked?.Invoke(this, attacker);
		}

		/// <summary>
		/// Resets the controller's state, clearing the pet reference and orders.
		/// </summary>
		/// <param name="asServer">Whether the reset is performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			/* Released explicitly rather than left to the Pet setter. By the time a pooled
			 * character is reset the network object may already have stopped, so
			 * UpdateDamageSubscription's IsServerStarted test would decline to touch a
			 * subscription that is still held — and the handler would outlive the pet, the
			 * character, and this controller's usefulness. */
			pets.Clear();
			ReleaseDamageSubscription();

			stance = PetStance.Defensive;
			movementOrder = PetMovementOrder.Follow;
			attackPriority = PetAttackPriority.Default;
#if !UNITY_SERVER
			readingPets = false;
			readPets.Clear();
			readStance = PetStance.Defensive;
			readMovementOrder = PetMovementOrder.Follow;
			readAttackPriority = PetAttackPriority.Default;
			pendingPetAdds.Clear();
			SceneObject.Registered -= SceneObject_Registered;
#endif
		}

#if !UNITY_SERVER
		/// <summary>Client: true from the owner's character start to its stop, while the roster and orders are read.</summary>
		private bool readingPets;

		/// <summary>
		/// Client: the roster as last read from the component, pet ID to slot. Kept apart from <see cref="pets"/>, which on a
		/// host is the server's own list.
		/// </summary>
		private readonly Dictionary<long, byte> readPets = new Dictionary<long, byte>();

		/// <summary>Client scratch: pets <see cref="ReadPets"/> found gone, or new.</summary>
		private readonly List<long> readScratch = new List<long>();

		/// <summary>Client: the orders as last read from the component.</summary>
		private PetStance readStance = PetStance.Defensive;
		private PetMovementOrder readMovementOrder = PetMovementOrder.Follow;
		private int readAttackPriority = PetAttackPriority.Default;

		/// <summary>
		/// Called when the character starts. Reads the owner's roster and orders from here on (the add, remove, stance,
		/// movement order and attack priority broadcasts' handlers were registered here), and listens for pet events.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (base.IsOwner)
			{
				MessageManager messageManager = NetworkManager != null ? NetworkManager.MessageManager : null;
				if (messageManager != null)
				{
					messageManager.RegisterMessageHandler<PetAttackPriorityBroadcast>(OnClientPetAttackPriorityBroadcastReceived);
					messageManager.RegisterMessageHandler<PetActionBroadcast>(OnClientPetActionBroadcastReceived);
				}
				SceneObject.Registered -= SceneObject_PetRespawned;
				SceneObject.Registered += SceneObject_PetRespawned;

				// Everything read before the UI bound is raised again from the start.
				readingPets = true;
				readPets.Clear();
				readStance = PetStance.Defensive;
				readMovementOrder = PetMovementOrder.Follow;
				readAttackPriority = PetAttackPriority.Default;
				if (base.Component != null)
				{
					ReadPets();
				}
			}
		}

		/// <summary>
		/// Called when the character stops. Stops reading the roster and unregisters the pet event listeners if owner.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			ClearPendingPetAdd();
			if (base.IsOwner)
			{
				MessageManager messageManager = NetworkManager != null ? NetworkManager.MessageManager : null;
				if (messageManager != null)
				{
					messageManager.UnregisterMessageHandler<PetAttackPriorityBroadcast>(OnClientPetAttackPriorityBroadcastReceived);
					messageManager.UnregisterMessageHandler<PetActionBroadcast>(OnClientPetActionBroadcastReceived);
				}
			}
			readingPets = false;
			readPets.Clear();
			SceneObject.Registered -= SceneObject_PetRespawned;
		}

		/// <summary>The owner reacts to the roster or orders arriving or changing; only what was read from the wire is taken.</summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || !readingPets)
			{
				return;
			}
			ReadPets();
		}

		/// <summary>
		/// Client: applies what the component holds that differs from the last read, as the broadcasts it replaces did: the
		/// orders first (the add carried them), then every pet gone (the remove), then every pet new or moved to another slot
		/// (the add).
		/// </summary>
		/// <remarks>
		/// Diffed against what was last read rather than taken from the collection's change list, so a whole-state read, which
		/// carries no change list, is applied the same way.
		/// </remarks>
		private void ReadPets()
		{
			PetControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			PetStance readValueStance = component.Stance.Value;
			if (readValueStance != readStance)
			{
				readStance = readValueStance;
				OnClientPetStance(readValueStance);
			}
			PetMovementOrder readValueMovementOrder = component.MovementOrder.Value;
			if (readValueMovementOrder != readMovementOrder)
			{
				readMovementOrder = readValueMovementOrder;
				OnClientPetMovementOrder(readValueMovementOrder);
			}
			int readValueAttackPriority = component.AttackPriority.Value;
			if (readValueAttackPriority != readAttackPriority)
			{
				readAttackPriority = readValueAttackPriority;
				OnClientPetAttackPriority(readValueAttackPriority);
			}

			IReadOnlyDictionary<long, byte> roster = component.Pets.Values;

			readScratch.Clear();
			foreach (long petID in readPets.Keys)
			{
				if (!roster.ContainsKey(petID))
				{
					readScratch.Add(petID);
				}
			}
			for (int i = 0; i < readScratch.Count; ++i)
			{
				readPets.Remove(readScratch[i]);
				OnClientPetRemove(readScratch[i]);
			}

			readScratch.Clear();
			foreach (KeyValuePair<long, byte> entry in roster)
			{
				if (readPets.TryGetValue(entry.Key, out byte slot) && slot == entry.Value)
				{
					continue;
				}
				readPets[entry.Key] = entry.Value;
				readScratch.Add(entry.Key);
			}
			for (int i = 0; i < readScratch.Count; ++i)
			{
				OnClientPetAdd(readScratch[i]);
			}
			readScratch.Clear();
		}

		/// <summary>
		/// A listed pet's object arriving again on this client: it takes the old object's place in the list, carrying the
		/// slot and orders, and the pet panel rebinds to it (OnPetSummoned).
		/// </summary>
		/// <remarks>
		/// The server can drop a pet from its owner's view (a crowd evicting it from the observer budget, before own pets
		/// were pinned there; or a step out of range) and send it again later. The client then despawns the old object to
		/// the pool and spawns the pet as a new one, but the roster does not change with it, so the list and the panel kept the old
		/// object: its health frozen while the live pet fought on. Registration is the moment the new one has
		/// its ID and payload.
		/// </remarks>
		private void SceneObject_PetRespawned(ISceneObject sceneObject)
		{
			if (sceneObject == null || sceneObject.GameObject == null || pets.Count == 0 ||
				!sceneObject.GameObject.TryGetComponent(out Pet arrived))
			{
				return;
			}
			Pet listed = FindPet(sceneObject.ID);
			if (listed == null || ReferenceEquals(listed, arrived))
			{
				return;
			}
			arrived.Slot = listed.Slot;
			arrived.Stance = listed.Stance;
			arrived.MovementOrder = listed.MovementOrder;
			arrived.AttackPriority = listed.AttackPriority;
			RemovePet(listed);
			AddPet(arrived);
			IPetController.OnPetSummoned?.Invoke(arrived);
		}

		/// <summary>Pets the server announced whose objects have not reached this client yet; see <see cref="OnClientPetAdd"/>.</summary>
		private readonly List<long> pendingPetAdds = new List<long>();

		/// <summary>
		/// A pet joined the owner's roster (what the pet add broadcast did). Lists the pet and invokes the OnPetSummoned event.
		/// </summary>
		/// <remarks>
		/// The pet object may not be here yet. After a scene change the server spawns the pet in the new scene and announces
		/// it at once, but the pet reaches this client through the observer system, which can deliver it a moment later.
		/// The announcement used to be dropped then: the client never learned it had a pet, so the pet panel kept the old
		/// scene's pet and its controls did nothing. It is now held until the pet registers (<see cref="SceneObject.Registered"/>).
		/// Several can wait at once: every pet that was out comes back together.
		/// </remarks>
		/// <param name="petID">The pet's ID, a key of the roster last read.</param>
		private void OnClientPetAdd(long petID)
		{
			/* Only a LIVE object is the pet. A client unregisters a scene object when it is destroyed, not when it is
			 * despawned to the pool, and the server keeps a re-spawned pet's ID — so after any despawn (a scene change, a
			 * dismiss and re-summon, a death, an observer drop) this ID could still name the previous, pooled copy until
			 * the new one arrived and overwrote the entry. That copy was bound: the pet panel drew its frozen health (full)
			 * while the target frame, reading the live pet, showed 70%. A dead copy now waits like a missing
			 * one, for the live object's registration. */
			if (SceneObject.Objects.TryGetValue(petID, out ISceneObject sceneObject) &&
				sceneObject != null && sceneObject.GameObject != null && sceneObject.GameObject.TryGetComponent(out Pet pet) &&
				IsLive(pet))
			{
				RemovePendingPetAdd(petID);
				ApplyPetAdd(petID, pet);
				return;
			}
			RemovePendingPetAdd(petID);
			pendingPetAdds.Add(petID);
			SceneObject.Registered -= SceneObject_Registered;
			SceneObject.Registered += SceneObject_Registered;
		}

		private void SceneObject_Registered(ISceneObject sceneObject)
		{
			if (sceneObject == null || sceneObject.GameObject == null)
			{
				return;
			}
			for (int i = 0; i < pendingPetAdds.Count; ++i)
			{
				if (pendingPetAdds[i] != sceneObject.ID)
				{
					continue;
				}
				if (!sceneObject.GameObject.TryGetComponent(out Pet pet))
				{
					return;
				}
				long petID = pendingPetAdds[i];
				RemovePendingPetAdd(petID);
				ApplyPetAdd(petID, pet);
				return;
			}
		}

		/// <summary>Forgets a held announcement; stops listening for registrations once none is held.</summary>
		private void RemovePendingPetAdd(long id)
		{
			for (int i = pendingPetAdds.Count - 1; i >= 0; --i)
			{
				if (pendingPetAdds[i] == id)
				{
					pendingPetAdds.RemoveAt(i);
				}
			}
			if (pendingPetAdds.Count == 0)
			{
				SceneObject.Registered -= SceneObject_Registered;
			}
		}

		private void ClearPendingPetAdd()
		{
			pendingPetAdds.Clear();
			SceneObject.Registered -= SceneObject_Registered;
		}

		/// <summary>True when <paramref name="pet"/> is a spawned, active object rather than a pooled copy still registered under its ID.</summary>
		private static bool IsLive(Pet pet)
		{
			return pet != null && pet.gameObject.activeInHierarchy && pet.IsSpawned;
		}

		/// <summary>Lists a live pet the roster holds, with its slot and the orders in force (read before it).</summary>
		private void ApplyPetAdd(long petID, Pet pet)
		{
			/* One entry per pet: a stale copy listed under this ID before (see OnClientPetAdd) gives way
			 * to the live object, and the panel's rebind on OnPetSummoned drops its row. */
			for (int i = pets.Count - 1; i >= 0; --i)
			{
				if (pets[i] != null && !ReferenceEquals(pets[i], pet) && pets[i].ID == petID)
				{
					RemovePet(pets[i]);
				}
			}
			AddPet(pet);

			pet.Slot = readPets.TryGetValue(petID, out byte slot) ? slot : 0;
			pet.Stance = stance;
			pet.MovementOrder = movementOrder;
			pet.AttackPriority = attackPriority;

			IPetController.OnPetSummoned?.Invoke(pet);
			Trigger.InvokeAll(onPetSummonTriggers, new PetEventData(Character, pet));
		}

		/// <summary>The listed pet with this ID, or null.</summary>
		public Pet FindPet(long id)
		{
			for (int i = 0; i < pets.Count; ++i)
			{
				if (pets[i] != null && pets[i].ID == id)
				{
					return pets[i];
				}
			}
			return null;
		}

		/// <summary>
		/// A pet left the owner's roster (what the pet remove broadcast did). Unlists it and invokes the OnPetDestroyed event.
		/// </summary>
		/// <param name="petID">The pet's ID.</param>
		private void OnClientPetRemove(long petID)
		{
			RemovePendingPetAdd(petID);
			Pet pet = FindPet(petID);
			if (pet != null)
			{
				RemovePet(pet);
			}
			IPetController.OnPetDestroyed?.Invoke(pet);
			Trigger.InvokeAll(onPetDismissTriggers, new PetEventData(Character, null));
		}

		/// <summary>The first pet, or null: what the order-changed event carries.</summary>
		private Pet FirstPet => pets.Count > 0 ? pets[0] : null;

		/// <summary>
		/// Applies the server's authoritative stance so the UI reflects what the pets are really doing.
		/// </summary>
		/// <param name="value">The stance read from the component.</param>
		private void OnClientPetStance(PetStance value)
		{
			Stance = value;
			for (int i = 0; i < pets.Count; ++i)
			{
				pets[i].Stance = value;
			}
			IPetController.OnPetOrdersChanged?.Invoke(FirstPet);
		}

		/// <summary>Client: one of the owner's pets started doing something (<see cref="PetActionBroadcast"/>): the pet, the action, the target's ID.</summary>
		public static event System.Action<Pet, PetAction, long> OnClientPetAction;

		/// <summary>Client: tells the panel what a pet has just started doing, so the pet can say it in chat.</summary>
		public void OnClientPetActionBroadcastReceived(in MessageContext context, PetActionBroadcast msg)
		{
			Pet pet = FindPet(msg.PetID);
			if (pet == null)
			{
				return;
			}
			OnClientPetAction?.Invoke(pet, (PetAction)msg.Action, msg.TargetID);
		}

		/// <summary>
		/// The server refused an attack priority request: the order in force, which the panel had replaced at once.
		/// </summary>
		public void OnClientPetAttackPriorityBroadcastReceived(in MessageContext context, PetAttackPriorityBroadcast msg)
		{
			OnClientPetAttackPriority(msg.Priority);
		}

		/// <summary>Applies the server's attack priority (read from the component, or restored after a refusal).</summary>
		/// <param name="priority">The packed order.</param>
		private void OnClientPetAttackPriority(int priority)
		{
			AttackPriority = PetAttackPriority.Normalize(priority);
			for (int i = 0; i < pets.Count; ++i)
			{
				pets[i].AttackPriority = AttackPriority;
			}
			IPetController.OnPetOrdersChanged?.Invoke(FirstPet);
		}

		/// <summary>
		/// Applies the server's authoritative movement order.
		/// </summary>
		/// <param name="value">The movement order read from the component.</param>
		private void OnClientPetMovementOrder(PetMovementOrder value)
		{
			MovementOrder = value;
			for (int i = 0; i < pets.Count; ++i)
			{
				pets[i].MovementOrder = value;
			}
			IPetController.OnPetOrdersChanged?.Invoke(FirstPet);
		}
#endif
	}

	/// <summary>
	/// A player's pets as their owner sees them (<see cref="PetController"/>): which pets are out and in which slot, and the
	/// orders they follow; what the pet add, pet remove and movement order broadcasts, and the stance confirmation, carried.
	/// The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>
	/// On the owner's own character, not on the pets: a pet is server-controlled, so an owner-only layer on it would reach
	/// nobody. The controlling client could otherwise write a member of a system it controls, so every client write is
	/// rejected.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class PetControllerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<long, byte>, Dictionary<long, byte>>,
		IMemberWriteValidator<PetStance>,
		IMemberWriteValidator<PetMovementOrder>,
		IMemberWriteValidator<int>
	{
		/// <summary>The roster: pet ID to the pet slot it holds (<see cref="PetSlotRules"/>).</summary>
		public readonly NetworkDictionaryMember<long, byte> Pets = new();

		/// <summary>The pets' combat stance.</summary>
		public readonly NetworkMember<PetStance> Stance = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The pets' movement order.</summary>
		public readonly NetworkMember<PetMovementOrder> MovementOrder = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The packed attack priority (<see cref="PetAttackPriority"/>).</summary>
		public readonly NetworkMember<int> AttackPriority = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, byte> networkMember, Dictionary<long, byte> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<PetStance> networkMember, PetStance proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<PetMovementOrder> networkMember, PetMovementOrder proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
