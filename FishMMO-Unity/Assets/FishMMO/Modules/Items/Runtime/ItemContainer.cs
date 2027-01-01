using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Serializers;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// An item container whose slots the owner alone receives (<see cref="ItemContainerComponent"/>): the inventory, the bank
	/// and every other container that adds nothing to them.
	/// </summary>
	public abstract class ItemContainer : ItemContainer<ItemContainerComponent>
	{
	}

	/// <summary>
	/// Abstract base class for item containers, providing slot and item management for inventories, equipment, banks, etc.
	/// Implements IItemContainer and is a character part (the Items module adds it to every player).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>State.</b> The slots are members of the part's component (<see cref="ItemContainerComponent.Slots"/>, owner only),
	/// written by the server from the write primitives themselves (<see cref="SetItemSlot"/>, <see cref="SwapItemSlots(int, int, out Item, out Item)"/>
	/// and the merge in <see cref="TryAddItem"/>), so every mutation the server makes reaches the owner without a message of its
	/// own; an item that changed in place (its amount, its identity) is set into its slot again. The owner's client puts what
	/// arrives into its slots (<see cref="ReadSlots"/>); the whole container on a spawn, the changed slots afterwards.
	/// </para>
	/// </remarks>
	/// <typeparam name="TComponent">The part's component: <see cref="ItemContainerComponent"/>, or a layer over it.</typeparam>
	public abstract class ItemContainer<TComponent> : CharacterPart<TComponent>, IItemContainer where TComponent : ItemContainerComponent, new()
	{
		/* A part (the Items module): the character adds it as it wakes, so the module's removal leaves the player prefabs whole.
		 * Unity's Awake still sizes the container (CharacterPart's OnAwake), before the character hands it over, as it did on the
		 * prefab. */

		/// <summary>
		/// Internal list of items stored in this container.
		/// </summary>
		private readonly List<Item> items = new List<Item>();

		/// <summary>
		/// Client: slots whose server contents arrived while the slot was locked here, read again as the lock is released.
		/// </summary>
		private HashSet<int> refusedReadSlots;

		/// <summary>
		/// Client: items a read took out of a slot, by identity, so a later slot of the same read that names one puts the same
		/// instance there (a swap, a move) instead of a copy.
		/// </summary>
		private readonly Dictionary<long, Item> readDisplacedItems = new Dictionary<long, Item>();

		/// <summary>
		/// Set of slot indices currently locked by active operations (e.g., consumable activation).
		/// Locked slots cannot be swapped, removed, or transferred.
		/// </summary>
		private HashSet<int> lockedSlots;

		/// <summary>
		/// Event triggered when an item slot is updated (item added, removed, or changed).
		/// </summary>
		public event Action<IItemContainer, Item, int> OnSlotUpdated;

		/// <summary>
		/// Event triggered when a slot's lock state changes.
		/// Parameters: container, slot index, isLocked.
		/// </summary>
		public event Action<IItemContainer, int, bool> OnSlotLockChanged;

		/// <summary>
		/// Gets the list of items contained in this container.
		/// </summary>
		public List<Item> Items { get { return items; } } // Note: returns mutable list reference. Only server broadcast handlers should modify.

		/// <summary>
		/// Called when the container is being destroyed. Clears event handlers and locks.
		/// </summary>
		public override void OnDestroying()
		{
			DropSubscribersAndLocks();
		}

		/// <summary>
		/// Drops the per-spawn container state before the object returns to the pool.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The locks are the reason this exists.</b> A slot is locked for the duration of an
		/// operation — a consumable activation, an equip round trip — and unlocked when that
		/// operation resolves. A despawn mid-flight resolves nothing, so the lock was still set
		/// when the object went into the pool, and <c>OnDestroying</c> was the only thing that
		/// cleared it: a path a pooled object never takes. The next character to occupy the slot
		/// inherited a permanently locked inventory slot, which
		/// <see cref="IsSlotLocked(int)"/> makes unswappable, unremovable and untransferable for
		/// the rest of that character's session, with nothing in the UI to explain it.
		/// </para>
		/// <para>
		/// The subscriber lists go with them. Both events are held by client panels bound to the
		/// character that is being torn down; leaving them attached to a recycled container would
		/// drive the previous occupant's UI from the next occupant's slot writes.
		/// </para>
		/// <para>
		/// Items are deliberately NOT cleared here. Each concrete container clears its own in its
		/// <c>ResetState</c>, and <c>EquipmentController</c> has to run work either side of that
		/// call — see its override for why the order there cannot be inverted.
		/// </para>
		/// </remarks>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			DropSubscribersAndLocks();
		}

		/// <summary>
		/// Shared teardown for <see cref="ResetState(bool)"/> (pool) and
		/// <see cref="OnDestroying"/> (destroy).
		/// </summary>
		private void DropSubscribersAndLocks()
		{
			OnSlotUpdated = null;
			OnSlotLockChanged = null;
			lockedSlots?.Clear();
			refusedReadSlots?.Clear();
			readDisplacedItems.Clear();
		}

		/// <summary>
		/// Determines if the container can be manipulated (e.g., items moved or swapped).
		/// </summary>
		/// <remarks>
		/// Answers only whether there is anything here to manipulate. It used to refuse while the
		/// character was dead as well, and because every mutation consulted it — including the ones
		/// a client applies on the server's authority — a dead character's containers refused the
		/// server's own updates and drifted from it. Whether the character may ORIGINATE a request
		/// is the requester's question, and <see cref="CharacterStateValidation.CanAct(ICharacter)"/>
		/// is the one rule for it: the server's handlers ask it before touching a container and the
		/// client asks it before queueing a request.
		/// </remarks>
		/// <returns>True if manipulation is allowed, false otherwise.</returns>
		public virtual bool CanManipulate()
		{
			return Items.Count > 0;
		}

		/// <summary>
		/// Checks if the item slot exists (is within valid range).
		/// </summary>
		/// <param name="slot">The slot index to check.</param>
		/// <returns>True if the slot is valid, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsValidSlot(int slot)
		{
			return slot > -1 &&
				  slot < Items.Count;
		}

		/// <summary>
		/// Checks if the specified slot is empty (contains no item).
		/// </summary>
		/// <param name="slot">The slot index to check.</param>
		/// <returns>True if the slot is empty, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsSlotEmpty(int slot)
		{
			return IsValidSlot(slot) &&
				   Items[slot] == null;
		}

		/// <summary>
		/// Attempts to get the item in the specified slot. Returns false if the item doesn't exist.
		/// </summary>
		/// <param name="slot">The slot index to retrieve.</param>
		/// <param name="item">The item found in the slot, or null if not found.</param>
		/// <returns>True if an item was found, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetItem(int slot, out Item item)
		{
			if (IsValidSlot(slot))
			{
				item = Items[slot];
				return item != null;
			}
			item = null;
			return false;
		}

		/// <summary>
		/// Checks if the container contains an item with the specified template.
		/// </summary>
		/// <param name="itemTemplate">The item template to search for.</param>
		/// <returns>True if the item is found, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool ContainsItem(BaseItemTemplate itemTemplate)
		{
			for (int i = 0; i < Items.Count; ++i)
			{
				Item item = Items[i];
				// Empty slots are stored as nulls, so this has to be guarded — the sibling
				// GetItemCount below always did, and the Interactable Container's copy does too.
				if (item != null && item.Template.ID == itemTemplate.ID)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Gets the count of items matching the specified template, including stack sizes.
		/// </summary>
		/// <param name="itemTemplate">The item template to count.</param>
		/// <returns>The number of items matching the template.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public int GetItemCount(BaseItemTemplate itemTemplate)
		{
			int count = 0;
			for (int i = 0; i < Items.Count; ++i)
			{
				Item item = Items[i];
				if (item != null && item.Template.ID == itemTemplate.ID)
				{
					if (item.IsStackable)
					{
						count += (int)item.Stackable.Amount;
					}
					else
					{
						count += 1;
					}
				}
			}
			return count;
		}

		/// <summary>
		/// Adds slots to the container, optionally initializing with a list of items.
		/// </summary>
		/// <param name="items">The initial items to add (can be null).</param>
		/// <param name="amount">The number of slots to add.</param>
		public void AddSlots(List<Item> items, int amount)
		{
			if (items != null)
			{
				for (int i = 0; i < items.Count; ++i)
				{
					this.Items.Add(items[i]);
				}
				return;
			}
			for (int i = 0; i < amount; ++i)
			{
				this.Items.Add(null);
			}
		}

		/// <summary>
		/// Clears all items from the container, destroying each item and setting slots to null.
		/// </summary>
		public void Clear()
		{
			for (int i = 0; i < items.Count; ++i)
			{
				Item item = items[i];
				if (item == null)
				{
					continue;
				}
				item.Destroy();
				items[i] = null;
			}
		}

		/// <summary>
		/// Checks if the container has at least one free slot.
		/// </summary>
		/// <returns>True if a free slot exists, false otherwise.</returns>
		public bool HasFreeSlot()
		{
			for (int i = 0; i < Items.Count; ++i)
			{
				if (IsSlotEmpty(i))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Gets the number of free slots in the container.
		/// </summary>
		/// <returns>The number of free slots.</returns>
		public int FreeSlots()
		{
			int count = 0;
			for (int i = 0; i < Items.Count; ++i)
			{
				if (IsSlotEmpty(i))
				{
					++count;
				}
			}
			return count;
		}

		/// <summary>
		/// Gets the number of filled slots in the container.
		/// </summary>
		/// <returns>The number of filled slots.</returns>
		public int FilledSlots()
		{
			int count = 0;
			for (int i = 0; i < Items.Count; ++i)
			{
				if (!IsSlotEmpty(i))
				{
					++count;
				}
			}
			return count;
		}

		/// <summary>
		/// Determines if the specified item can be added to the container, considering stack sizes and slot availability.
		/// </summary>
		/// <param name="item">The item to check.</param>
		/// <returns>True if the item can be added, false otherwise.</returns>
		public bool CanAddItem(Item item)
		{
			if (!CanManipulate())
			{
				return false;
			}

			// Cannot add an item with a stack size of 0; a 0 stack size means the item doesn't exist.
			if (item == null) return false;

			uint amountRemaining = item.IsStackable ? item.Stackable.Amount : 1;
			for (int i = 0; i < Items.Count; ++i)
			{
				// A locked slot is mid-operation (a consumable is being activated out of it) and
				// must not be counted as available capacity — otherwise CanAddItem promises room
				// that TryAddItem then refuses to use, and the caller sees a silent failure.
				if (IsSlotLocked(i))
				{
					continue;
				}

				// If we find an empty slot, we return instantly.
				if (IsSlotEmpty(i))
				{
					return true;
				}

				// If we find another item of the same type and its stack is not full.
				if (Items[i].IsStackable &&
					!Items[i].Stackable.IsStackFull &&
					Items[i].IsMatch(item))
				{
					// Saturating: consume as much of the outstanding amount as this stack can take.
					// RemainingCapacity clamps at zero, so a stack already sitting above MaxStackSize
					// (a template whose cap was lowered, or an older overflowed row) contributes
					// nothing instead of underflowing into ~4 billion free space.
					amountRemaining -= Math.Min(amountRemaining, Items[i].Stackable.RemainingCapacity);
				}

				if (amountRemaining < 1) return true;
			}
			return false;
		}

		/// <summary>
		/// Attempts to add an item to the container. Returns true if the entire stack size of the item has been successfully added.
		/// All modified items are returned.
		/// Handles stacking logic and slot assignment.
		/// </summary>
		/// <param name="item">The item to add.</param>
		/// <param name="modifiedItems">The list of items modified during the operation.</param>
		/// <returns>True if the item was successfully added, false otherwise.</returns>
		public bool TryAddItem(Item item, out List<Item> modifiedItems)
		{
			modifiedItems = new List<Item>();

			// Ensure we can add the entire item to the container.
			if (!CanAddItem(item))
			{
				return false;
			}

			if (item.IsStackable)
			{
				uint amount = item.Stackable.Amount;
				for (int i = 0; i < Items.Count; ++i)
				{
					// Search for items of the same type so we can stack it.
					// Never merge into a locked slot: the item in it is being consumed.
					if (Items[i] != null &&
						!IsSlotLocked(i) &&
						Items[i].IsStackable &&
						Items[i].Stackable.AddToStack(item))
					{
						// Set the remaining amount to the item's stack size.
						amount = item.Stackable.Amount;

						// The slot that actually changed is the one holding the merged stack.
						modifiedItems.Add(Items[i]);

						/* Report the item that is now IN the slot, not the donor. Subscribers repaint
						 * slot i from this argument, so passing the donor painted the leftover — or,
						 * once the donor is empty, nothing at all. */
						WriteSlot(i);
						OnSlotUpdated?.Invoke(this, Items[i], i);
					}

					// We added the item to the container.
					if (amount < 1) return true;
				}
			}

			/* The donor joins the modified list ONLY once it has a slot of its own, below. Every
			 * caller turns this list straight into persistence rows and set-slot broadcasts, and
			 * the donor's Slot is -1 until it is placed — so adding it after a partial merge, as
			 * this used to, wrote a (slot = -1, amount = whatever was left) row whenever the
			 * leftover then merged into a SECOND stack, and wrote the donor twice whenever the
			 * leftover went into an empty slot instead. The stacks it merged into are already
			 * listed; a donor that never gets a slot has no row to write. */
			for (int i = 0; i < Items.Count; ++i)
			{
				// Find the first slot to put the remaining item in.
				if (IsSlotEmpty(i))
				{
					// SetItemSlot can now refuse (locked slot), so the result is checked rather
					// than presumed: keep looking instead of reporting a placement that did not
					// happen and dropping the item on the floor.
					if (!SetItemSlot(item, i))
					{
						continue;
					}

					// Add the modified item to the list.
					modifiedItems.Add(item);

					// Successfully added the entire item.
					return true;
				}
			}
			// We should never reach this...
			// Should probably throw an exception instead of just returning false.
			// If we get here then we have a race condition for some reason.
			return false;
		}

		/// <summary>
		/// Sets the item in the specified slot. Previous item will be lost if not referenced elsewhere.
		/// </summary>
		/// <remarks>
		/// Refuses a locked slot. This is the write primitive every other mutation funnels through,
		/// and it was the one that did not check the lock — so a cross-container move could overwrite
		/// a slot whose item was mid-consumption, and the activation would then complete against an
		/// item that had already gone somewhere else. RemoveItem and SwapItemSlots check the lock
		/// themselves before calling in here, so this guard is redundant for them by design.
		/// <para>
		/// The item already in a locked slot may be set into it again: that moves nothing, and is how a change made to the
		/// item in place (its amount, its identity) is stated again (<see cref="WriteSlot"/>) and repainted.
		/// </para>
		/// <para>
		/// Callers MUST check the return value. It is a genuine refusal, not a formality.
		/// </para>
		/// </remarks>
		/// <param name="item">The item to set.</param>
		/// <param name="slot">The slot index to set the item in.</param>
		/// <returns>True if the item was successfully set, false otherwise.</returns>
		public bool SetItemSlot(Item item, int slot)
		{
			if (!IsValidSlot(slot) ||
				(IsSlotLocked(slot) && !ReferenceEquals(Items[slot], item)))
			{
				// Setting the slot failed.
				return false;
			}

			Items[slot] = item;
			if (item != null)
			{
				item.Slot = slot;
			}
			WriteSlot(slot);
			OnSlotUpdated?.Invoke(this, item, slot);
			return true;
		}

		/// <summary>
		/// Swaps items between two slots.
		/// </summary>
		/// <param name="from">The source slot index.</param>
		/// <param name="to">The destination slot index.</param>
		/// <returns>True if the swap was successful, false otherwise.</returns>
		public bool SwapItemSlots(int from, int to)
		{
			return SwapItemSlots(from, to, out Item fromItem, out Item toItem);
		}

		/// <summary>
		/// Swaps items between two slots and returns the items that were swapped.
		/// Fails if either slot is locked.
		/// </summary>
		/// <param name="from">The source slot index.</param>
		/// <param name="to">The destination slot index.</param>
		/// <param name="fromItem">The item originally in the source slot.</param>
		/// <param name="toItem">The item originally in the destination slot.</param>
		/// <returns>True if the swap was successful, false otherwise.</returns>
		public bool SwapItemSlots(int from, int to, out Item fromItem, out Item toItem)
		{
			if (!CanManipulate() ||
				from < 0 ||
				to < 0 ||
				from >= Items.Count ||
				to >= Items.Count ||
				IsSlotLocked(from) ||
				IsSlotLocked(to))
			{
				fromItem = null;
				toItem = null;

				// Swapping the items failed.
				return false;
			}

			fromItem = Items[from];
			toItem = Items[to];

			Items[from] = toItem;
			if (toItem != null)
			{
				toItem.Slot = from;
			}

			Items[to] = fromItem;
			if (fromItem != null)
			{
				fromItem.Slot = to;
			}

			WriteSlot(from);
			WriteSlot(to);
			OnSlotUpdated?.Invoke(this, toItem, from);
			OnSlotUpdated?.Invoke(this, fromItem, to);
			return true;
		}

		/// <summary>
		/// Removes an item from the specified slot and returns it. Returns null if the slot was empty.
		/// Fails if the slot is locked.
		/// </summary>
		/// <param name="slot">The slot index to remove the item from.</param>
		/// <returns>The item that was removed, or null if no item was present.</returns>
		public Item RemoveItem(int slot)
		{
			if (!CanManipulate() ||
				!IsValidSlot(slot) ||
				IsSlotLocked(slot))
			{
				return null;
			}

			Item item = Items[slot];
			if (item == null)
			{
				return null;
			}
			item.Slot = -1;
			SetItemSlot(null, slot);
			return item;
		}

		/// <summary>
		/// Returns true if the specified slot is currently locked.
		/// Locked slots cannot be swapped, removed, or transferred until unlocked.
		/// </summary>
		/// <param name="slot">The slot index to check.</param>
		/// <returns>True if the slot is locked, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsSlotLocked(int slot)
		{
			return lockedSlots != null && lockedSlots.Contains(slot);
		}

		/// <summary>
		/// Locks the specified slot, preventing it from being swapped, removed, or transferred.
		/// </summary>
		/// <param name="slot">The slot index to lock.</param>
		public void LockSlot(int slot)
		{
			if (!IsValidSlot(slot))
			{
				return;
			}
			if (lockedSlots == null)
			{
				lockedSlots = new HashSet<int>();
			}
			if (lockedSlots.Add(slot))
			{
				OnSlotLockChanged?.Invoke(this, slot, true);
			}
		}

		/// <summary>
		/// Unlocks the specified slot, allowing normal manipulation again.
		/// </summary>
		/// <param name="slot">The slot index to unlock.</param>
		public void UnlockSlot(int slot)
		{
			if (lockedSlots != null && lockedSlots.Remove(slot))
			{
				OnSlotLockChanged?.Invoke(this, slot, false);

				// Contents the server sent while the lock refused them go in now.
				if (refusedReadSlots != null && refusedReadSlots.Remove(slot))
				{
					ReadSlot(slot);
				}
			}
		}

		// ── Network state ───────────────────────────────────────────────

		/// <summary>
		/// Server: the opening contents of the slots, which the spawn carries. The character forwards its server start, after
		/// this part's own system has linked; a container the load filled before then is written whole here.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();

			for (int i = 0; i < Items.Count; ++i)
			{
				WriteSlot(i);
			}
		}

		/// <summary>
		/// Server: writes what one slot holds to the component (<see cref="ItemContainerComponent.Slots"/>), or that it is empty.
		/// Called by every write primitive; nothing on any other peer.
		/// </summary>
		/// <remarks>
		/// An equal write is discarded by the member, so setting an unchanged item again sends nothing. An item with no
		/// template has nothing a client could build, so its slot reads as empty.
		/// </remarks>
		/// <param name="slot">The slot written.</param>
		protected virtual void WriteSlot(int slot)
		{
			TComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || !IsValidSlot(slot))
			{
				return;
			}

			Item item = Items[slot];
			if (item == null || item.Template == null)
			{
				component.Slots.Remove(slot);
				return;
			}

			component.Slots[slot] = new ItemContainerSlotData()
			{
				InstanceID = item.ID,
				TemplateID = item.Template.ID,
				Seed = item.IsGenerated ? item.Generator.Seed : 0,
				StackSize = item.IsStackable ? item.Stackable.Amount : 0,
				Dye = item.Dye,
			};
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also puts in what the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			ReadSlots(isSpawn: true);
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The character hands the container over. The part's system can link before the character does, when the container
		/// has no character yet, so what the spawn carried is put in here as well. Overrides call base.
		/// </summary>
		public override void InitializeOnce()
		{
			base.InitializeOnce();
			ReadSlots(isSpawn: true);
		}

		/// <summary>
		/// A client reacts to the slots arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a change the
		/// server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			if (base.Component != null && base.IsStarted(NetworkRole.Server))
			{
				ReadInput(base.Component);
				return;
			}
			ReadSlots(memberFlags == ulong.MaxValue);
		}

		/// <summary>Server: the character's own client sent input this part's component carries.</summary>
		protected virtual void ReadInput(TComponent component) { }

		/// <summary>
		/// True on a client whose container is ready for what the server sends: linked, sized and handed over by its
		/// character. False on the server, a host included, whose container is the one the members are written from.
		/// </summary>
		protected bool ReadsSlots =>
			base.Component != null &&
			Initialized &&
			Items.Count > 0 &&
			!base.IsStarted(NetworkRole.Server) &&
			base.IsStarted(NetworkRole.Client);

		/// <summary>Client: puts the slots the server sent into the container.</summary>
		/// <param name="isSpawn">True for the spawn (or the link), which carries every slot.</param>
		private void ReadSlots(bool isSpawn)
		{
			if (!ReadsSlots)
			{
				return;
			}
			ReadSlots(base.Component, isSpawn);
		}

		/// <summary>
		/// Client: puts the slots the server sent into the container: every slot on a spawn and on a whole-state read (a
		/// recovery, or the owner starting to receive the layer), only the slots that changed otherwise.
		/// </summary>
		/// <remarks>
		/// Only the changed slots, and not the whole container, so a slot this client has moved ahead of the server (an equip
		/// it predicted) is not put back by a change to another one; the server's change for that slot settles it when it
		/// comes.
		/// </remarks>
		/// <param name="component">The part's component.</param>
		/// <param name="isSpawn">True for the spawn (or the link), which carries every slot.</param>
		protected virtual void ReadSlots(TComponent component, bool isSpawn)
		{
			IReadOnlyList<NetworkDictionaryChange<int, ItemContainerSlotData>> changes = component.Slots.Changes;
			bool isWhole = isSpawn || changes.Count == 0;
			for (int i = 0; !isWhole && i < changes.Count; ++i)
			{
				isWhole = changes[i].Operation == NetworkDictionaryOperation.Clear;
			}

			readDisplacedItems.Clear();
			if (isWhole)
			{
				for (int i = 0; i < Items.Count; ++i)
				{
					ReadSlot(component, i);
				}
			}
			else
			{
				for (int i = 0; i < changes.Count; ++i)
				{
					ReadSlot(component, changes[i].Key);
				}
			}
			readDisplacedItems.Clear();
		}

		/// <summary>
		/// Client: puts what the server holds in one slot into it again, whatever this client did to it since: a correction
		/// (a consumable use the server refused), or a slot whose contents a lock refused.
		/// </summary>
		/// <param name="slot">The slot read.</param>
		public void ReadSlot(int slot)
		{
			if (!ReadsSlots)
			{
				return;
			}
			readDisplacedItems.Clear();
			ReadSlot(base.Component, slot);
			readDisplacedItems.Clear();
		}

		/// <summary>
		/// Client: puts what the component says one slot holds into it, keeping the instance already here when the server's
		/// is the same item (same identity and template), so its amount changes in place and nothing holding it goes stale.
		/// </summary>
		/// <remarks>
		/// An item the server has in this slot but this client has in another slot of this container is moved, not copied:
		/// the server holds one instance in one slot, so the other copy is where this client put it. A slot locked here keeps
		/// what it holds until the lock is released (<see cref="UnlockSlot"/>), as a set refused by a lock always has.
		/// </remarks>
		private void ReadSlot(TComponent component, int slot)
		{
			if (!IsValidSlot(slot))
			{
				return;
			}

			Item current = Items[slot];
			if (!component.Slots.TryGetValue(slot, out ItemContainerSlotData data))
			{
				if (current == null)
				{
					return;
				}
				if (IsSlotLocked(slot))
				{
					(refusedReadSlots ??= new HashSet<int>()).Add(slot);
					return;
				}
				current.Slot = -1;
				SetItemSlot(null, slot);
				if (current.ID != 0)
				{
					readDisplacedItems[current.ID] = current;
				}
				return;
			}

			bool isSameItem = current != null &&
				data.InstanceID != 0 &&
				current.ID == data.InstanceID &&
				current.Template != null &&
				current.Template.ID == data.TemplateID;
			if (!isSameItem && IsSlotLocked(slot))
			{
				(refusedReadSlots ??= new HashSet<int>()).Add(slot);
				return;
			}

			Item item = isSameItem ? current : TakeReadItem(slot, data);
			if (item == null)
			{
				return;
			}
			if (item.IsStackable && data.StackSize > 0)
			{
				item.Stackable.Amount = data.StackSize;
			}
			item.SetDye(data.Dye);
			if (!isSameItem && current != null && current.ID != 0)
			{
				current.Slot = -1;
				readDisplacedItems[current.ID] = current;
			}
			SetItemSlot(item, slot);
		}

		/// <summary>
		/// Client: the instance the server's slot names: one this read already took out of a slot, one sitting in another slot
		/// of this container, or a new one.
		/// </summary>
		/// <returns>The item, or null when the template is unknown here.</returns>
		private Item TakeReadItem(int slot, ItemContainerSlotData data)
		{
			long instanceID = data.InstanceID;
			Item item = null;
			if (instanceID != 0)
			{
				if (readDisplacedItems.TryGetValue(instanceID, out item))
				{
					readDisplacedItems.Remove(instanceID);
				}
				else
				{
					for (int i = 0; i < Items.Count; ++i)
					{
						Item other = Items[i];
						if (i != slot && other != null && other.ID == instanceID)
						{
							if (!IsSlotLocked(i))
							{
								SetItemSlot(null, i);
								item = other;
							}
							break;
						}
					}
				}
			}
			if (item != null && item.Template != null && item.Template.ID == data.TemplateID)
			{
				return item;
			}

			/* Resolved before the item is built: Item's constructor reads its template unconditionally, so an unknown id
			 * would throw out of the read. Templates are registered before anything spawns, so a miss is a template that
			 * failed to load; the slot is left as it is. */
			BaseItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(data.TemplateID);
			if (template == null)
			{
				Log.Error("ItemContainer", $"No BaseItemTemplate is registered for id {data.TemplateID} (slot {slot}); the slot is left as it is.");
				return null;
			}
			return new Item(instanceID, data.Seed, template, data.StackSize, data.Dye);
		}
	}

	/// <summary>
	/// What one slot of an item container holds, as the owner receives it (<see cref="ItemContainerComponent.Slots"/>).
	/// </summary>
	[NetworkType]
	public struct ItemContainerSlotData
	{
		/// <summary>Unique instance ID of the item; 0 until the database has issued one.</summary>
		public long InstanceID;
		/// <summary>Template ID of the item type.</summary>
		public int TemplateID;
		/// <summary>Seed value for item randomization or uniqueness.</summary>
		public int Seed;
		/// <summary>Stack size of the item; 0 for an item that does not stack.</summary>
		public uint StackSize;
		/// <summary>The colour the item is dyed (<see cref="ItemDye"/>); 0 for its own colours.</summary>
		public int Dye;
	}

	/// <summary>
	/// An item container's slots, which only the owner (the controlling client) receives: the slot index to what it holds,
	/// an empty slot absent. Written by the server alone; replaces the set, set-multiple, remove and swap acknowledgement
	/// messages the owner was sent, and the login sync.
	/// </summary>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class ItemContainerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<int, ItemContainerSlotData>, Dictionary<int, ItemContainerSlotData>>
	{
		/// <summary>The slots that hold an item, by slot index.</summary>
		public readonly NetworkDictionaryMember<int, ItemContainerSlotData> Slots = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the part that owns the component.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <summary>The server alone writes the slots: a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, ItemContainerSlotData> networkMember, Dictionary<int, ItemContainerSlotData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}