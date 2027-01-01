using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Messages;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Serializers;
using Nucleus.Systems;
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls the character's equipment slots, handling equip/unequip logic and network synchronization.
	///
	/// Implements <see cref="IPredictableController"/> at Order 93 so equipment participates in the
	/// prediction pipeline: an owner's equip or unequip is INPUT, carried by
	/// <see cref="CharacterReplicateData.EquipmentRequest"/>, applied by both the owner and the
	/// server inside the replicate body for that tick, and confirmed by the reconcile. Equipment-driven
	/// attribute changes therefore land on the same tick on both peers, and the attribute reconcile
	/// (Order 95) never has a socket to correct that the replay would not also have re-applied.
	///
	/// Three network paths feed this container and they must agree with one another:
	/// <list type="bullet">
	/// <item>The container's state (<see cref="EquipmentControllerComponent"/>), which the server writes from every slot
	/// write: the owner's layer (<see cref="ItemContainerComponent.Slots"/>, ids and stacks) is read by the owner on its
	/// spawn only (<see cref="ReadOwnedSlots"/>), the observers' layer
	/// (<see cref="EquipmentControllerComponent.ObservedSlots"/>, template and seed) by everyone else on the spawn and on
	/// every change (<see cref="ReadObservedSlots"/>, <see cref="ApplyObservedSlot"/>).</item>
	/// <item>The owner's replicate input and reconcile snapshot: the input moves items, the
	/// snapshot says which instance sits in each socket (checked through
	/// <see cref="EquipmentControllerOwnerComponent.EquipmentChecksum"/>, restored from the owner's layer), and
	/// <see cref="RestoreFromReconcile"/> settles any disagreement by MOVING the real instance, never by cloning it. A
	/// reconcile that predates a request restores the earlier state and the replay re-applies the request.</item>
	/// <item><see cref="EquipmentUnequipItemBroadcast"/>, which tells the owner where an unequipped item landed.</item>
	/// </list>
	/// </summary>
	public class EquipmentController : ItemContainer<EquipmentControllerComponent>, IEquipmentController, IPredictableController, IPlayerStateStaged
	{
		/// <inheritdoc />
		public event Action<Item, ItemSlot> OnItemEquipped;
		/// <inheritdoc />
		public event Action<Item, ItemSlot> OnItemUnequipped;
		/// <inheritdoc />
		public event Action<EquipmentRequestKind, ItemSlot, InventoryType, int, bool> OnRequestResolved;
		/// <inheritdoc />
		public event Action<IEquipmentController, EquipmentChange> OnServerEquipmentChanged;
		/// <inheritdoc />
		public event Action<Item, ItemSlot> OnItemDyed;
		/// <inheritdoc />
		public event Action OnLightChanged;

		/// <inheritdoc />
		public LightHand Light { get; private set; }

		/// <inheritdoc />
		public void SetLight(LightHand hand)
		{
			// The next tick's input carries it to the server (PopulateInput), which shows it to everyone else.
			ShowLight(hand);
		}

		private void ShowLight(LightHand hand)
		{
			if (Light != hand)
			{
				Light = hand;
				OnLightChanged?.Invoke();
			}
		}

		[Header("ECA - Equipment")]
		[Tooltip("Triggers invoked when this character equips an item.")]
		[SerializeField]
		private List<Trigger> onEquipTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when this character unequips an item.")]
		[SerializeField]
		private List<Trigger> onUnequipTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnEquipTriggers => onEquipTriggers;
		/// <inheritdoc />
		public List<Trigger> OnUnequipTriggers => onUnequipTriggers;

		/// <summary>
		/// Server-side gate consulted before a replicated request is applied: is this character
		/// allowed to act at all, and may it reach the named container right now?
		/// </summary>
		/// <remarks>
		/// Installed by the server's inventory system. It answers the two questions this shared
		/// class cannot — "can the character act" is a server-side validation rule set, and "is a
		/// banker in range" needs the scene object registry. Null on every other peer, and null on
		/// the server means no gate, which is the permissive default a test harness expects.
		/// </remarks>
		public static Func<ICharacter, InventoryType, bool> ServerRequestValidator;

		// ── IPredictableController ──────────────────────────────────────

		/// <summary>
		/// Execution order in the unified prediction pipeline.
		/// Runs after CooldownController (90) and before CharacterAttributeController (95)
		/// so equipment attribute modifiers are settled before the attribute reconcile snapshot.
		/// </summary>
		/// <remarks>
		/// <b>Must stay below <see cref="CharacterAttributeController.Order"/> (95).</b> Restoring an
		/// item restates its own ledger entry through
		/// <c>ItemGenerator.ApplyAttributes</c> → <c>CharacterAttribute.SetSource</c>; the attribute
		/// reconcile then installs the server's total as the residual over whatever those entries sum
		/// to. Raising this above 95 would have that residual computed before this tick's equipment is
		/// settled, so an item equipped on the reconciled tick counts twice. See the remarks on
		/// <see cref="CharacterAttributeController.Order"/>.
		/// </remarks>
		public int Order => PredictionOrder.Equipment;

		/// <summary>
		/// Cached equipment reconcile snapshot, reused across ticks when equipment hasn't changed.
		/// </summary>
		private EquipmentReconcileEntry[] cachedEquipmentSnapshot;
		private bool equipmentSnapshotDirty = true;

		/// <summary>Server: the component and snapshot last recorded, so a tick that changed neither reads and writes no member.</summary>
		private EquipmentControllerComponent recordedOn;
		private EquipmentReconcileEntry[] recordedSnapshot;

		/// <summary>The snapshot <see cref="equipmentChecksum"/> is of: worked out again only when the snapshot is a new array.</summary>
		private EquipmentReconcileEntry[] checksumSnapshot;
		private uint equipmentChecksum = ReconcileArrayReuse.EmptyChecksum;

		/// <summary>
		/// Reusable slot-index set for <see cref="RestoreFromReconcile"/>.
		/// </summary>
		/// <remarks>
		/// Preallocated because reconcile runs on every differing tick on the owner's hottest
		/// path — the same reason the buff and cooldown controllers pool their reconcile sets.
		/// Cleared on entry so it never carries state between calls.
		/// </remarks>
		private readonly HashSet<int> reconcileSlots = new HashSet<int>();

		// ── Owner request queue ─────────────────────────────────────────

		/// <summary>A request waiting for a replicate tick.</summary>
		private struct QueuedRequest
		{
			public EquipmentRequestKind Kind;
			public InventoryType Container;
			public ItemSlot Socket;
			public int Index;
			/// <summary>The item it was made for: what is in its place by the time its turn comes must still be this one.</summary>
			public long ItemID;
		}

		/// <summary>The requests waiting for an input, oldest first; one for a socket at most.</summary>
		private readonly List<QueuedRequest> queuedRequests = new List<QueuedRequest>();

		/// <summary>Owner: the request on its way to the server, and the inputs that carry it.</summary>
		private EquipmentRequestOffer requestOffer;

		/// <summary>The number of the last request acted on; reconciled, so the owner's replay repeats none the server has had.</summary>
		private byte requestTaken;

		/// <summary>The number of the last request whose outcome was told (<see cref="OnRequestResolved"/>) and whose triggers ran.</summary>
		private byte requestAnnounced;

		/// <summary>Server: the <see cref="requestTaken"/> last recorded.</summary>
		private byte recordedTaken;

		/// <summary>
		/// What the owner's prediction did to one socket, so a reconcile that does not yet include
		/// it can put things back exactly where they were.
		/// </summary>
		/// <remarks>
		/// The snapshot names the instance in each socket and nothing else. When it disagrees with a
		/// socket the owner has predicted into, the item has to go SOMEWHERE, and "the first container
		/// with room" is a guess the replay then cannot undo: the replayed request names the index it
		/// took the item from, and if the restore put it elsewhere the replay finds an empty slot.
		/// So the origin is recorded when the prediction is applied and consulted when it is undone.
		/// </remarks>
		private struct PredictedMove
		{
			/// <summary>Replicate tick the move was applied on; a reconcile at or past it settles it.</summary>
			public uint Tick;
			/// <summary>The item that moved.</summary>
			public long ItemID;
			/// <summary>The container on the other side of the move.</summary>
			public InventoryType Container;
			/// <summary>The index in that container: the source of an equip, the landing slot of an unequip.</summary>
			public int Index;
		}

		/// <summary>Sockets the owner has predicted an item INTO, keyed by socket, with where it came from.</summary>
		private readonly Dictionary<byte, PredictedMove> predictedEquips = new Dictionary<byte, PredictedMove>();

		/// <summary>Sockets the owner has predicted an item OUT OF, keyed by socket, with where it went.</summary>
		private readonly Dictionary<byte, PredictedMove> predictedUnequips = new Dictionary<byte, PredictedMove>();

		/// <summary>Sockets whose predicted-move records are due for removal. Pooled for the reconcile path.</summary>
		private readonly List<byte> settledSockets = new List<byte>();

		/// <inheritdoc />
		public void PopulateInput(ref CharacterReplicateData input)
		{
			/* With every tick's input and not once as it changes: a value a client writes once is lost for good when the game
			 * stands still for a few ticks just then, as it does while a map loads. */
			if (base.Component != null && base.IsController(ControllerType.Client) && base.Component.LightInput.Value != (byte)Light)
			{
				base.Component.LightInput.Value = (byte)Light;
			}
			PutRequest(ref input, SendsInput);
		}

		/// <summary>True on the owning client, whose input travels to the server and may be lost on the way.</summary>
		private bool SendsInput => SendsInputForTests || (base.NetworkObject != null && base.IsOwner && !base.IsServerStarted);

		/// <summary>Puts the oldest request that waits on <paramref name="input"/>, or the one already on its way once more.</summary>
		/// <param name="input">The input being written.</param>
		/// <param name="travels">
		/// The input may be lost: the request is numbered and put on the next inputs too (<see cref="EquipmentRequestOffer"/>),
		/// and one that follows closely waits until this one has been on enough of them.
		/// </param>
		private void PutRequest(ref CharacterReplicateData input, bool travels)
		{
			while (queuedRequests.Count > 0 && !(travels && requestOffer.HoldsTheNext))
			{
				QueuedRequest request = queuedRequests[0];
				queuedRequests.RemoveAt(0);

				// RequestEquip/RequestUnequip validated the fields, so the packing cannot fail; it is refused rather than
				// sent malformed, and the panel hears the refusal.
				if (!StillStands(in request) ||
					!EquipmentReplicateInput.TryPack(request.Kind, request.Container, request.Socket, out byte packed))
				{
					OnRequestResolved?.Invoke(request.Kind, request.Socket, request.Container, request.Index, false);
					continue;
				}
				if (!travels)
				{
					input.EquipmentRequest = packed;
					input.EquipmentIndex = (short)request.Index;
					return;
				}
				requestOffer.Begin(packed, request.Index, requestTaken);
				break;
			}
			if (travels)
			{
				requestOffer.TryPut(ref input);
			}
		}

		/// <summary>Whether the item a request was made for is still where it was: the request before it may have moved it.</summary>
		private bool StillStands(in QueuedRequest request)
		{
			IItemContainer source = request.Kind == EquipmentRequestKind.Equip ? ResolveContainer(request.Container) : this;
			int index = request.Kind == EquipmentRequestKind.Equip ? request.Index : (int)request.Socket;
			return source != null && source.TryGetItem(index, out Item item) && item != null && item.ID == request.ItemID;
		}

		/// <inheritdoc />
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)
		{
			/* Created is the engine's discriminator for "this tick carried real input". A tick the
			 * server ran with default data has no request in it by construction, but the guard
			 * states the rule rather than relying on the zero. See CharacterPredictionController. */
			if (!state.ContainsCreated() || input.EquipmentRequest == 0)
			{
				return;
			}

			bool authoritative = IsServerPeer;
			bool owner = base.NetworkObject != null && base.IsOwner;
			if (!authoritative && !owner)
			{
				// Observers do not replicate at all with forwarding off; this is the contract, not a
				// defence against a message that can arrive.
				return;
			}

			ApplyEquipmentInput(ref input, authoritative, owner, state.ContainsReplayed());
		}

		/// <summary>
		/// Applies the equipment request carried by one replicate, on whichever peer this is.
		/// </summary>
		/// <remarks>
		/// Split from <see cref="OnReplicate"/> so the rule can be exercised without a spawned
		/// NetworkObject: the flags that decide the peer's role are passed in rather than read.
		/// </remarks>
		/// <param name="input">The replicate input for this tick.</param>
		/// <param name="authoritative">True on the server.</param>
		/// <param name="owner">True on the owning client.</param>
		/// <param name="replayed">True when this is a replay after a reconcile rather than the first run of the tick.</param>
		/// <returns>True when the request was applied.</returns>
		internal bool ApplyEquipmentInput(ref CharacterReplicateData input, bool authoritative, bool owner, bool replayed)
		{
			if (!EquipmentReplicateInput.TryUnpack(input.EquipmentRequest, out EquipmentRequestKind kind,
					out InventoryType containerType, out ItemSlot socket))
			{
				return false;
			}

			uint tick = input.GetTick();
			EquipmentReplicateInput.UnpackIndex(input.EquipmentIndex, out int index, out byte number);
			bool first = !replayed;
			if (number != 0)
			{
				/* A numbered request is acted on once, refused or not: the inputs after the first repeat it for a server that did
				 * not get the first. Run twice, an equip would take the item it replaced and put that back on. */
				if (number == requestTaken)
				{
					return false;
				}
				requestTaken = number;
				first = first && number != requestAnnounced;
				if (first)
				{
					requestAnnounced = number;
				}
			}
			bool applied = kind == EquipmentRequestKind.Equip
				? ApplyPredictedEquip(containerType, index, socket, tick, authoritative, owner, replayed: !first)
				: ApplyPredictedUnequip(containerType, socket, tick, authoritative, owner, replayed: !first);

			/* The panel that marked its slots as waiting hears the outcome once, on the first run.
			 * A replay re-applies a request the panel already heard about. */
			if (owner && first)
			{
				OnRequestResolved?.Invoke(kind, socket, containerType, kind == EquipmentRequestKind.Equip ? index : -1, applied);
			}
			return applied;
		}

		/// <summary>Runs one replicated equip on this peer.</summary>
		private bool ApplyPredictedEquip(InventoryType containerType, int index, ItemSlot socket, uint tick, bool authoritative, bool owner, bool replayed)
		{
			IItemContainer source = ResolveContainer(containerType);
			if (source == null ||
				!source.TryGetItem(index, out Item item) ||
				item == null ||
				item.ID <= 0)
			{
				/* No identity means the database has not written it yet, and the ledger declines an
				 * id of zero; the item is not usable until its row exists. The panel refuses it too,
				 * so this is a server-side rule stated for a client that did not. */
				return false;
			}

			if (authoritative &&
				ServerRequestValidator != null &&
				!ServerRequestValidator(Character, containerType))
			{
				return false;
			}

			if (!Equip(item, index, source, socket, containerType, raiseTriggers: !replayed))
			{
				return false;
			}

			if (owner && !authoritative)
			{
				predictedEquips[(byte)socket] = new PredictedMove
				{
					Tick = tick,
					ItemID = item.ID,
					Container = containerType,
					Index = index,
				};
			}
			return true;
		}

		/// <summary>Runs one replicated unequip on this peer.</summary>
		private bool ApplyPredictedUnequip(InventoryType containerType, ItemSlot socket, uint tick, bool authoritative, bool owner, bool replayed)
		{
			IItemContainer destination = ResolveContainer(containerType);
			if (destination == null ||
				!TryGetItem((byte)socket, out Item item) ||
				item == null ||
				item.ID <= 0)
			{
				return false;
			}

			if (authoritative &&
				ServerRequestValidator != null &&
				!ServerRequestValidator(Character, containerType))
			{
				return false;
			}

			if (!Unequip(destination, (byte)socket, containerType, out _, raiseTriggers: !replayed))
			{
				return false;
			}

			if (owner && !authoritative)
			{
				predictedUnequips[(byte)socket] = new PredictedMove
				{
					Tick = tick,
					ItemID = item.ID,
					Container = containerType,
					Index = item.Slot,
				};
			}
			return true;
		}

		/// <summary>This controller's sleep handle on the batched player step (<see cref="PlayerStateWake"/>).</summary>
		private PlayerStateWake stageWake;

		/// <summary>True while the controller sleeps on the batched step (tests).</summary>
		internal bool IsAsleepOnStage => stageWake is not null && stageWake.IsAsleep;

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			stageWake = wake;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// <para>
		/// Nothing is handed to the stage: the equipment's replicate reads its input and nothing else, and does nothing at
		/// all unless the input carries an equipment request (<see cref="OnReplicate"/>'s first test). So on a batched step it
		/// sleeps until an input that carries one (<see cref="PlayerStateInputWake.Equipment"/>), which is every tick its
		/// replicate would have run for; this tick's replicate still runs, unless the step had no input, which carries no
		/// request by construction.
		/// </para>
		/// <para>
		/// Nothing it keeps is counted in ticks, so there is no bookkeeping to bring up after a sleep. An equip or unequip from
		/// outside the replicate (an admin, a trade, a death) does not change what the next replicate does either; it wakes
		/// the controller all the same (<see cref="WakeFromStage"/>), so the next batched step looks again rather than trust
		/// the sleep across the change.
		/// </para>
		/// </remarks>
		public bool HandOffToStage(uint tick, bool created)
		{
			stageWake?.SleepUntil(PlayerStateWake.NoDueTick, PlayerStateInputWake.Equipment);
			return !created;
		}

		/// <summary>The equipment changed outside a batched step: the controller is called on the next one.</summary>
		private void WakeFromStage()
		{
			stageWake?.Wake();
		}

		/// <inheritdoc />
		/// <remarks>
		/// Writes the snapshot's checksum to <see cref="EquipmentControllerOwnerComponent.EquipmentChecksum"/> on both peers,
		/// so a wrong prediction of the sockets alone opens a replay. The sockets themselves need no write here: the server's
		/// slot write primitive already puts every one in the owner's layer (<see cref="ItemContainerComponent.Slots"/>),
		/// which is what <see cref="OnReconcile"/> restores from. The snapshot is rebuilt only when marked dirty
		/// (<see cref="MarkEquipmentSnapshotDirty"/>) and the checksum only when the snapshot is a new array.
		/// </remarks>
		public void OnCreateReconcile(ref CharacterReconcileData data)
		{
			// The flag alone, true from the start: with nothing worn the snapshot is null, and was worked out again on every reconcile.
			if (equipmentSnapshotDirty)
			{
				BuildEquipmentSnapshot();
			}
			EquipmentControllerComponent component = base.Component;
			if (component is not null && ReferenceEquals(component, recordedOn) && ReferenceEquals(cachedEquipmentSnapshot, recordedSnapshot) &&
				requestTaken == recordedTaken)
			{
				return;
			}
			if (!ReferenceEquals(cachedEquipmentSnapshot, checksumSnapshot))
			{
				equipmentChecksum = EquipmentReconcileEntry.Checksum(cachedEquipmentSnapshot);
				checksumSnapshot = cachedEquipmentSnapshot;
			}
			if (component != null)
			{
				// A client records every tick (a replay's ticks each hold their own); the server records only a change.
				uint check = WriteTaken(equipmentChecksum, requestTaken);
				if (!base.IsServerStarted || component.EquipmentChecksum.Value != check)
				{
					component.EquipmentChecksum.Value = check;
				}
				if (base.IsServerStarted)
				{
					recordedOn = component;
					recordedSnapshot = cachedEquipmentSnapshot;
					recordedTaken = requestTaken;
				}
			}
		}

		/// <summary>The checksum with the number of the last request acted on in its three lowest bits.</summary>
		internal static uint WriteTaken(uint checksum, byte taken) =>
			(checksum & ~(uint)EquipmentReplicateInput.MaxNumber) | (taken & (uint)EquipmentReplicateInput.MaxNumber);

		/// <summary>The number <see cref="WriteTaken"/> put in <paramref name="check"/>.</summary>
		internal static byte ReadTaken(uint check) => (byte)(check & EquipmentReplicateInput.MaxNumber);

		/// <summary>The equipment snapshot no longer matches the slots: built again on the next reconcile.</summary>
		private void MarkEquipmentSnapshotDirty()
		{
			equipmentSnapshotDirty = true;
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
		}

		/// <inheritdoc/>
		public bool RunsServerTick => false;

		/// <inheritdoc />
		public void OnReconcile(CharacterReconcileData data)
		{
			/* The owner alone reconciles: this is the authority for its own equipment, and the
			 * confirmation of a predicted equip.
			 *
			 * A non-owner never does, forwarded or not: the sockets it would restore from are the owner's layer
			 * (ItemContainerComponent.Slots, ControllerOnly), which an observer never receives, so a restore there would read
			 * every socket as empty and strip the character. See ObserverSyncMode. */
			if (!base.IsOwner)
			{
				return;
			}

			EquipmentControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			// Before the replay: it runs the request again on a later input that carries it, if the server had not had it yet.
			requestTaken = ReadTaken(component.EquipmentChecksum.Value);
			RestoreFromReconcile(ReadServerSockets(component), data.GetTick());
		}

		/// <summary>
		/// The server's sockets as a reconcile snapshot, from the owner's layer (<see cref="ItemContainerComponent.Slots"/>): at
		/// a restore, those of the restored tick. In socket order, as <see cref="BuildEquipmentSnapshot"/> builds them; null
		/// when every socket is empty.
		/// </summary>
		/// <remarks>Allocates the array; a restore is rare.</remarks>
		private EquipmentReconcileEntry[] ReadServerSockets(EquipmentControllerComponent component)
		{
			NetworkDictionaryMember<int, ItemContainerSlotData> slots = component.Slots;
			int count = slots.Count;
			int slotCount = Items != null ? Items.Count : 0;
			if (count == 0 || slotCount == 0)
			{
				return null;
			}

			EquipmentReconcileEntry[] entries = new EquipmentReconcileEntry[count];
			int written = 0;
			for (int slot = 0; slot < slotCount && slot <= byte.MaxValue && written < count; slot++)
			{
				if (slots.TryGetValue(slot, out ItemContainerSlotData data))
				{
					entries[written++] = new EquipmentReconcileEntry
					{
						TemplateID = data.TemplateID,
						Slot = (byte)slot,
						Seed = data.Seed,
						ItemID = data.InstanceID,
						Dye = data.Dye,
					};
				}
			}

			if (written == 0)
			{
				return null;
			}
			if (written < count)
			{
				// A slot this container does not have (the server writes valid ones only): left out, as the restore would.
				Array.Resize(ref entries, written);
			}
			return entries;
		}

		/// <summary>
		/// Builds an <see cref="EquipmentReconcileEntry"/> snapshot from the current filled slots.
		/// </summary>
		private void BuildEquipmentSnapshot()
		{
			int slotCount = Items != null ? Items.Count : 0;
			if (slotCount == 0)
			{
				cachedEquipmentSnapshot = null;
				equipmentSnapshotDirty = false;
				return;
			}

			// Count filled slots
			int filledCount = 0;
			for (int i = 0; i < slotCount; i++)
			{
				if (Items[i] != null)
					filledCount++;
			}

			if (filledCount == 0)
			{
				cachedEquipmentSnapshot = null;
				equipmentSnapshotDirty = false;
				return;
			}

			EquipmentReconcileEntry[] snapshot = new EquipmentReconcileEntry[filledCount];
			int writeIndex = 0;
			for (int i = 0; i < slotCount; i++)
			{
				Item item = Items[i];
				if (item != null)
				{
					snapshot[writeIndex++] = new EquipmentReconcileEntry
					{
						TemplateID = item.Template != null ? item.Template.ID : 0,
						Slot = (byte)i,
						Seed = item.IsGenerated ? item.Generator.Seed : 0,
						ItemID = item.ID,
					};
				}
			}

			cachedEquipmentSnapshot = snapshot;
			equipmentSnapshotDirty = false;
		}

		/// <summary>
		/// Restores equipment state from a reconcile snapshot.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The snapshot is authoritative about WHICH instance sits in each slot, and only about
		/// that. On the owner the instances themselves already exist somewhere on this client — in
		/// the inventory, the bank, or another equipment slot — so a slot that disagrees with the
		/// snapshot is settled by MOVING the real item, never by cloning it. Cloning produced two
		/// live objects with one id: the reconcile's copy in the slot and the original still in the
		/// inventory.
		/// </para>
		/// <para>
		/// <b>A snapshot older than a predicted move is not wrong, it is early.</b> The owner applied
		/// its request on tick T; a snapshot for a tick before T describes the world without it, and
		/// restoring that world is exactly right — the replay that follows re-runs T and applies the
		/// request again. What makes that work is that the restore puts the item back where the
		/// request will look for it: the recorded origin of a predicted equip, the recorded landing
		/// slot of a predicted unequip. A snapshot at or past T is the verdict; its records are
		/// dropped once it has been applied, whether it confirmed the move or refused it.
		/// </para>
		/// <para>
		/// A server that did not get the input of tick T is neither: a later input brings the request again
		/// (<see cref="EquipmentRequestOffer"/>). It is restored like a refusal, the item back at its origin, and the replay of
		/// that later input makes the move, and its record, anew.
		/// </para>
		/// <para>
		/// An item that cannot be found anywhere on this client is still materialised from the
		/// entry, because the alternative — an empty slot the server considers filled — is worse.
		/// It should not happen: every item the owner can hold arrives with its identity.
		/// </para>
		/// </remarks>
		/// <param name="entries">The server's socket contents.</param>
		/// <param name="reconcileTick">The replicate tick the snapshot describes, or <see cref="NetworkLoopManager.UnsetTick"/>.</param>
		internal void RestoreFromReconcile(EquipmentReconcileEntry[] entries, uint reconcileTick)
		{
			WakeFromStage();
			int slotCount = Items != null ? Items.Count : 0;
			if (slotCount == 0) return;

			// Build reconcile state set for fast lookup. Pooled — this runs on every differing
			// reconcile tick on the owner, so a per-call HashSet is garbage at tick rate.
			reconcileSlots.Clear();
			if (entries != null)
			{
				for (int i = 0; i < entries.Length; i++)
				{
					reconcileSlots.Add(entries[i].Slot);
				}
			}

			bool changed = false;

			/* 1. Unequip items in slots that server says are empty.
			 *
			 * Items is read directly rather than through a defensive copy: the slot list is fixed
			 * size (one entry per ItemSlot enum value, never resized), each iteration reads its
			 * slot before the SetItemSlot below mutates it, and SetItemSlot touches only that one
			 * index. */
			for (int i = 0; i < slotCount; i++)
			{
				Item existing = Items[i];
				if (existing != null && !reconcileSlots.Contains(i))
				{
					RemoveFromSlotForReconcile(existing, (byte)i);
					changed = true;
				}
			}

			// 2. Equip items from reconcile that differ from current state
			if (entries != null)
			{
				for (int i = 0; i < entries.Length; i++)
				{
					EquipmentReconcileEntry entry = entries[i];
					int slot = entry.Slot;
					if (slot < 0 || slot >= slotCount) continue;
					Item currentItem = Items[slot];

					// Check if the slot already has the correct item
					if (currentItem != null &&
						currentItem.Template != null &&
						currentItem.Template.ID == entry.TemplateID &&
						currentItem.ID == entry.ItemID)
					{
						continue;
					}

					// Locate the real instance before touching the slot, so a swap between two
					// equipment slots reads both sides before either is written.
					Item realItem = FindOwnedInstance(entry.ItemID, (byte)slot, out IItemContainer sourceContainer, out int sourceIndex);

					// Unequip old item if present. It goes back to its recorded origin when the
					// owner predicted it in, otherwise to wherever the incoming item came from —
					// that is what the server's Equip did — or, when neither is known, to whichever
					// container will take it.
					if (currentItem != null)
					{
						DetachFromSlot(currentItem, (byte)slot);
						if (!TryReturnToPredictedOrigin(currentItem, (byte)slot))
						{
							if (sourceContainer != null && sourceIndex >= 0 && !ReferenceEquals(sourceContainer, this) &&
								sourceContainer.SetItemSlot(currentItem, sourceIndex))
							{
								// Placed at the index the incoming item vacated.
							}
							else
							{
								ReturnToAnyContainer(currentItem, null);
							}
						}
					}

					Item newItem = realItem;
					if (newItem == null)
					{
						Log.Warning("EquipmentController",
							$"Reconcile names item {entry.ItemID} (template {entry.TemplateID}) in socket {slot}, but this client holds no such item; materialising it.");
						newItem = new Item(entry.ItemID, entry.Seed, entry.TemplateID, 1, entry.Dye); // Equipment items are never stackable
					}

					SetItemSlot(newItem, slot);
					if (newItem.IsEquippable)
					{
						newItem.Equippable.Equip(Character);
					}

					OnItemEquipped?.Invoke(newItem, (ItemSlot)slot);
					changed = true;
				}
			}

			DropSettledPredictions(reconcileTick);

			if (changed)
			{
				MarkEquipmentSnapshotDirty();
			}
		}

		/// <summary>
		/// Forgets every predicted move a snapshot at <paramref name="reconcileTick"/> has ruled on.
		/// </summary>
		/// <remarks>
		/// A record whose tick is at or before the snapshot's has been either confirmed or refused;
		/// the tick it belongs to is not replayed after this snapshot, so nothing will consult it
		/// again. Records for later ticks stay, because those ticks ARE about to be replayed.
		/// </remarks>
		private void DropSettledPredictions(uint reconcileTick)
		{
			if (reconcileTick == NetworkLoopManager.UnsetTick)
			{
				return;
			}
			DropSettled(predictedEquips, reconcileTick);
			DropSettled(predictedUnequips, reconcileTick);
		}

		private void DropSettled(Dictionary<byte, PredictedMove> records, uint reconcileTick)
		{
			if (records.Count == 0)
			{
				return;
			}
			settledSockets.Clear();
			foreach (KeyValuePair<byte, PredictedMove> pair in records)
			{
				if (pair.Value.Tick <= reconcileTick)
				{
					settledSockets.Add(pair.Key);
				}
			}
			for (int i = 0; i < settledSockets.Count; ++i)
			{
				records.Remove(settledSockets[i]);
			}
		}

		/// <summary>
		/// Puts an item the owner predicted into <paramref name="socket"/> back at the index it was
		/// taken from, when that index is free.
		/// </summary>
		private bool TryReturnToPredictedOrigin(Item item, byte socket)
		{
			if (!predictedEquips.TryGetValue(socket, out PredictedMove move) || move.ItemID != item.ID)
			{
				return false;
			}
			IItemContainer origin = ResolveContainer(move.Container);
			return origin != null &&
				origin.IsSlotEmpty(move.Index) &&
				origin.SetItemSlot(item, move.Index);
		}

		/// <summary>
		/// Finds the live instance with <paramref name="instanceID"/> on this client and removes it
		/// from wherever it was, ready to be placed in <paramref name="targetSlot"/>.
		/// </summary>
		/// <remarks>
		/// Search order: the recorded landing slot of a predicted unequip out of this socket (exact,
		/// cheapest), the other equipment slots (a two-slot swap), the inventory, then the bank. The
		/// removal is done here rather than by the caller so the source index reported back is
		/// guaranteed vacant.
		/// </remarks>
		private Item FindOwnedInstance(long instanceID, byte targetSlot, out IItemContainer container, out int index)
		{
			container = null;
			index = -1;
			if (instanceID == 0 || Character == null)
			{
				return null;
			}

			// The record of a predicted unequip names exactly where the item went.
			if (predictedUnequips.TryGetValue(targetSlot, out PredictedMove move) && move.ItemID == instanceID)
			{
				IItemContainer named = ResolveContainer(move.Container);
				if (named != null &&
					named.TryGetItem(move.Index, out Item namedItem) &&
					namedItem != null && namedItem.ID == instanceID)
				{
					Item removed = named.RemoveItem(move.Index);
					if (ReferenceEquals(removed, namedItem))
					{
						container = named;
						index = move.Index;
						return removed;
					}
					if (removed != null)
					{
						named.SetItemSlot(removed, move.Index);
					}
				}
			}

			// Another equipment slot (swap between two sockets).
			for (int i = 0; i < Items.Count; i++)
			{
				Item other = Items[i];
				if (i != targetSlot && other != null && other.ID == instanceID)
				{
					DetachFromSlot(other, (byte)i);
					container = this;
					index = i;
					return other;
				}
			}

			if (TryTakeFromContainer(ResolveContainer(InventoryType.Inventory), instanceID, out Item fromInventory, out index))
			{
				container = ResolveContainer(InventoryType.Inventory);
				return fromInventory;
			}
			if (TryTakeFromContainer(ResolveContainer(InventoryType.Bank), instanceID, out Item fromBank, out index))
			{
				container = ResolveContainer(InventoryType.Bank);
				return fromBank;
			}
			return null;
		}

		/// <summary>Removes the item with <paramref name="instanceID"/> from <paramref name="container"/> if present.</summary>
		private static bool TryTakeFromContainer(IItemContainer container, long instanceID, out Item item, out int index)
		{
			item = null;
			index = -1;
			if (container == null || container.Items == null)
			{
				return false;
			}
			List<Item> items = container.Items;
			for (int i = 0; i < items.Count; i++)
			{
				Item candidate = items[i];
				if (candidate != null && candidate.ID == instanceID)
				{
					Item removed = container.RemoveItem(i);
					if (!ReferenceEquals(removed, candidate))
					{
						// Locked slot or refused manipulation: put back whatever came out and
						// report not found; the caller materialises a copy rather than tearing a
						// locked slot open.
						if (removed != null)
						{
							container.SetItemSlot(removed, i);
						}
						return false;
					}
					item = removed;
					index = i;
					return true;
				}
			}
			return false;
		}

		/// <summary>Clears a slot for the reconcile path and returns the item to a container.</summary>
		private void RemoveFromSlotForReconcile(Item item, byte slot)
		{
			DetachFromSlot(item, slot);

			if (TryReturnToPredictedOrigin(item, slot))
			{
				return;
			}

			/* The recorded origin's INDEX was taken, but its CONTAINER is still known, and that is
			 * what the fallback has to use. ReturnToAnyContainer's own order is the inventory
			 * first — right for an item that came out of the inventory, and wrong for one that came
			 * out of the bank, which is how a bank item came to be sitting in the inventory where
			 * the server does not have it and every request naming it is refused. The unequip
			 * correction passes its destination for the same reason; an equip knows where it came
			 * from and must say so. */
			ReturnToAnyContainer(item, PredictedOriginContainer(item, slot));
		}

		/// <summary>
		/// The container a predicted move recorded as this item's origin, or null when no record
		/// names it.
		/// </summary>
		/// <remarks>
		/// Separate from <see cref="TryReturnToPredictedOrigin"/> because the container is known
		/// whether or not the index it names is still free: the index decides where the item can go
		/// back to exactly, the container decides which one must not be passed over.
		/// </remarks>
		private InventoryType? PredictedOriginContainer(Item item, byte socket)
		{
			if (predictedEquips.TryGetValue(socket, out PredictedMove move) && move.ItemID == item.ID)
			{
				return move.Container;
			}
			return null;
		}

		/// <summary>Takes an item out of an equipment slot: modifiers off, slot null, listeners told.</summary>
		/// <param name="item">The item leaving the slot.</param>
		/// <param name="slot">The slot being cleared.</param>
		/// <param name="applyAttributeModifiers">
		/// True to run the normal unequip, which removes the item's generated attribute modifiers.
		/// False to clear the slot without touching attributes — used by the observer path, which
		/// never added them in the first place. See <see cref="ApplyObservedSlot"/>.
		/// </param>
		private void DetachFromSlot(Item item, byte slot, bool applyAttributeModifiers = true)
		{
			if (item.IsEquippable)
			{
				if (applyAttributeModifiers)
				{
					item.Equippable.Unequip();
				}
				else
				{
					ClearEquippedCharacterSilently(item);
				}
			}
			OnItemUnequipped?.Invoke(item, (ItemSlot)slot);
			SetItemSlot(null, slot);
		}

		/// <inheritdoc />
		public void ApplyUnequipDestination(long itemID, InventoryType container, int slot)
		{
			PlaceAtAcknowledgedSlot(itemID, container, slot);
		}

		/// <summary>
		/// Moves an item to the slot the server says it ended up in.
		/// </summary>
		/// <remarks>
		/// The item is found by identity, not by slot, because where this client put it is exactly
		/// what cannot be trusted here: both peers choose the landing slot deterministically from
		/// their own copy of the container, and the copies can differ by a grant that landed on one
		/// side first.
		/// </remarks>
		private void PlaceAtAcknowledgedSlot(long itemID, InventoryType container, int slot)
		{
			if (slot < 0 || itemID == 0)
			{
				return;
			}

			IItemContainer destination = container == InventoryType.Equipment ? null : ResolveContainer(container);
			if (destination == null || !destination.IsValidSlot(slot))
			{
				return;
			}

			// Already where the server put it, which is the common case once both sides agree.
			if (destination.TryGetItem(slot, out Item atDestination) &&
				atDestination != null &&
				atDestination.ID == itemID)
			{
				/* The container's state can put it there before this message arrives (ItemContainer.ReadSlots). A copy this
				 * client's prediction left in the other container is then the stale one: the server holds one instance. */
				IItemContainer other = ResolveContainer(container == InventoryType.Bank ? InventoryType.Inventory : InventoryType.Bank);
				TryTakeByID(other, itemID, out _);
				return;
			}

			if (!TryTakeByID(destination, itemID, out Item item) &&
				!TryTakeByID(ResolveContainer(InventoryType.Inventory), itemID, out item) &&
				!TryTakeByID(ResolveContainer(InventoryType.Bank), itemID, out item))
			{
				Log.Warning("EquipmentController",
					$"Unequip landed in {container} slot {slot}, but item {itemID} " +
					"is not in any container this client knows about.");
				return;
			}

			if (!destination.SetItemSlot(item, slot))
			{
				Log.Warning("EquipmentController",
					$"Could not place item {itemID} at {container} slot {slot}.");
				ReturnToAnyContainer(item, container);
			}
		}

		/// <summary>
		/// Removes an item from a container by identity, wherever it happens to be sitting.
		/// </summary>
		private static bool TryTakeByID(IItemContainer container, long itemID, out Item item)
		{
			item = null;
			if (container == null)
			{
				return false;
			}

			for (int i = 0; i < container.Items.Count; ++i)
			{
				Item candidate = container.Items[i];
				if (candidate != null && candidate.ID == itemID)
				{
					item = container.RemoveItem(i);
					return item != null;
				}
			}

			return false;
		}

		/// <summary>
		/// Places an item that just left an equipment slot into a container: the preferred one
		/// when given and it has room, then the inventory, then the bank.
		/// </summary>
		/// <remarks>
		/// Fails only when every container is full or unavailable. The server cannot have unequipped
		/// into a full container, so that means this client's view is already off — the warning
		/// is the trace for that, and the item is dropped rather than left referencing a slot.
		/// </remarks>
		private void ReturnToAnyContainer(Item item, InventoryType? preferred)
		{
			if (preferred.HasValue && TryReturnTo(ResolveContainer(preferred.Value), item))
			{
				return;
			}
			if (preferred != InventoryType.Inventory && TryReturnTo(ResolveContainer(InventoryType.Inventory), item))
			{
				return;
			}
			if (preferred != InventoryType.Bank && TryReturnTo(ResolveContainer(InventoryType.Bank), item))
			{
				return;
			}
			Log.Warning("EquipmentController",
				$"Reconcile removed item {item.ID} ('{item.Name}') from equipment but no container had room for it; dropping the client copy.");
		}

		private static bool TryReturnTo(IItemContainer container, Item item)
		{
			return container != null &&
				container.CanAddItem(item) &&
				container.TryAddItem(item, out _);
		}

		/// <summary>Resolves the character's container for an <see cref="InventoryType"/>.</summary>
		private IItemContainer ResolveContainer(InventoryType type)
		{
			if (Character == null)
			{
				return null;
			}
			switch (type)
			{
				case InventoryType.Inventory:
					return Character.TryGet(out IInventoryController inventory) ? inventory : null;
				case InventoryType.Bank:
					return Character.TryGet(out IBankController bank) ? bank : null;
				case InventoryType.Equipment:
					return this;
				default:
					return null;
			}
		}

		/// <summary>Names the container a caller handed in, for the persistence row.</summary>
		private InventoryType ClassifyContainer(IItemContainer container)
		{
			if (ReferenceEquals(container, ResolveContainer(InventoryType.Bank)))
			{
				return InventoryType.Bank;
			}
			if (ReferenceEquals(container, this))
			{
				return InventoryType.Equipment;
			}
			return InventoryType.Inventory;
		}

		// ── Owner request API ───────────────────────────────────────────

		/// <summary>
		/// Queues a request, dropping one for the same socket that is still waiting and telling its panel it will not run.
		/// </summary>
		/// <remarks>
		/// A request waits for a tick, or for a few when one was made just before it
		/// (<see cref="EquipmentRequestOffer.LeastInputs"/>). For one socket the last writer wins, which also bounds what can
		/// gather on a controller whose owner is not producing input.
		/// </remarks>
		private void QueueRequest(QueuedRequest request)
		{
			for (int i = queuedRequests.Count - 1; i >= 0; i--)
			{
				QueuedRequest stale = queuedRequests[i];
				if (stale.Socket == request.Socket)
				{
					queuedRequests.RemoveAt(i);
					OnRequestResolved?.Invoke(stale.Kind, stale.Socket, stale.Container, stale.Index, false);
				}
			}
			queuedRequests.Add(request);
		}

		/// <inheritdoc />
		public bool RequestEquip(Item item, int sourceIndex, InventoryType fromContainer, ItemSlot socket)
		{
			if (item == null ||
				item.ID <= 0 ||
				!item.IsEquippable ||
				!(item.Template is EquippableItemTemplate equippable) ||
				equippable.Slot != socket ||
				!IsValidSlot((byte)socket) ||
				IsSlotLocked((byte)socket) ||
				!CanManipulate() ||
				!CharacterStateValidation.CanAct(Character))
			{
				return false;
			}

			IItemContainer source = ResolveContainer(fromContainer);
			if (source == null ||
				ReferenceEquals(source, this) ||
				!source.TryGetItem(sourceIndex, out Item atIndex) ||
				!ReferenceEquals(atIndex, item) ||
				source.IsSlotLocked(sourceIndex))
			{
				return false;
			}

			QueueRequest(new QueuedRequest
			{
				Kind = EquipmentRequestKind.Equip,
				Container = fromContainer,
				Socket = socket,
				Index = sourceIndex,
				ItemID = item.ID,
			});
			return true;
		}

		/// <inheritdoc />
		public bool RequestUnequip(ItemSlot socket, InventoryType toContainer)
		{
			if (toContainer == InventoryType.Equipment ||
				!TryGetItem((byte)socket, out Item item) ||
				item == null ||
				item.ID <= 0 ||
				IsSlotLocked((byte)socket) ||
				!CanManipulate() ||
				!CharacterStateValidation.CanAct(Character))
			{
				return false;
			}

			IItemContainer destination = ResolveContainer(toContainer);
			if (destination == null || !destination.CanAddItem(item))
			{
				return false;
			}

			QueueRequest(new QueuedRequest
			{
				Kind = EquipmentRequestKind.Unequip,
				Container = toContainer,
				Socket = socket,
				Index = -1,
				ItemID = item.ID,
			});
			return true;
		}

		/// <summary>True while a request is waiting for the next replicate. Test seam.</summary>
		internal bool HasQueuedRequest => queuedRequests.Count > 0;

		/// <summary>True while the owner has a predicted move on this socket that no reconcile has ruled on. Test seam.</summary>
		internal bool HasPredictedMove(byte socket)
		{
			return predictedEquips.ContainsKey(socket) || predictedUnequips.ContainsKey(socket);
		}

		/// <inheritdoc />
		public override void OnAwake()
		{
			AddSlots(null, System.Enum.GetNames(typeof(ItemSlot)).Length);

			/* Every write to this container goes through SetItemSlot, and on the server not all of
			 * them go through Equip/Unequip — character loading fills the slots directly. Marking
			 * the snapshot dirty from the write primitive means the reconcile can never carry a
			 * stale snapshot after such a write, whichever path made it. One bool store per slot
			 * write; nothing allocates. */
			OnSlotUpdated += MarkSnapshotDirty;
		}

		private void MarkSnapshotDirty(IItemContainer container, Item item, int slot)
		{
			MarkEquipmentSnapshotDirty();
		}

		/// <summary>
		/// Forces the server role for a controller that has no spawned NetworkObject. Tests only.
		/// </summary>
		internal bool ServerAuthorityForTests;

		/// <summary>Makes a controller with no spawned NetworkObject write its requests as the owning client does. Tests only.</summary>
		internal bool SendsInputForTests;

		/// <summary>True on the server. The one place the role is read for authority decisions.</summary>
		private bool IsServerPeer => ServerAuthorityForTests || (base.NetworkObject != null && base.IsServerStarted);

		/// <summary>
		/// True when this peer applied the attribute modifiers of the items in these slots, and so
		/// is the peer that must reverse them.
		/// </summary>
		/// <remarks>
		/// The server and the owning client equip for real. Everybody else is fed by
		/// <see cref="ApplyObservedSlot"/>, which builds the item and points it at this character
		/// through <see cref="SetEquippedCharacterSilently"/> WITHOUT applying its bonuses — the
		/// server's authoritative <c>ExternalModifier</c> already contains them and arrives in
		/// <c>CharacterAttributesBroadcast</c>. Mirrors <c>BuffController.SimulatesBuffEffects</c>,
		/// which draws the same line for the same reason.
		/// </remarks>
		private bool SimulatesEquipmentEffects =>
			ServerAuthorityForTests || (base.NetworkObject != null && (base.IsServerStarted || base.IsOwner));

		/// <inheritdoc />
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			ownedSlotsRead = false;
			/* The base drops every subscriber, this controller's own among them, and a pooled character never wakes again: without
			 * this the next character's load filled the slots unseen. */
			OnSlotUpdated += MarkSnapshotDirty;

			/* Detach silently first on a peer that never applied these modifiers.
			 *
			 * Clear() destroys each item, and Item.Destroy unequips BEFORE detaching its handlers
			 * (deliberately — that is what stops a real unequip orphaning its modifiers), so
			 * ItemEquippable_OnUnequip runs and ItemGenerator.RemoveAttributes subtracts. On an
			 * observer those bonuses were never added: SetEquippedCharacterSilently suppresses the
			 * OnEquip half and then RE-ATTACHES the handler, leaving the removal half live. The
			 * result was an observed character's sheet dropping by its gear's worth on teardown.
			 * Clearing Character first makes ItemEquippable.Unequip a no-op, so the destroy still
			 * runs and raises nothing. */
			if (!SimulatesEquipmentEffects)
			{
				for (int i = 0; i < Items.Count; ++i)
				{
					Item item = Items[i];
					if (item != null && item.IsEquippable)
					{
						ClearEquippedCharacterSilently(item);
					}
				}
			}

			Clear();
			Light = LightHand.Away;
			WakeFromStage();
			queuedRequests.Clear();
			requestOffer = default;
			requestTaken = 0;
			requestAnnounced = 0;
			recordedTaken = 0;
			predictedEquips.Clear();
			predictedUnequips.Clear();
			OnRequestResolved = null;
			OnServerEquipmentChanged = null;
			MarkEquipmentSnapshotDirty();
			cachedEquipmentSnapshot = null;
			recordedOn = null;
			recordedSnapshot = null;
			checksumSnapshot = null;
			equipmentChecksum = ReconcileArrayReuse.EmptyChecksum;
		}

		// ── Network state ───────────────────────────────────────────────

		/// <summary>
		/// Server: writes the slot to both layers: the owner's (<see cref="ItemContainerComponent.Slots"/>, ids and stacks)
		/// and the observers' (<see cref="EquipmentControllerComponent.ObservedSlots"/>, template and seed: all an observer
		/// uses to choose a mesh, it never holds the item's identity).
		/// </summary>
		/// <remarks>
		/// Called from the slot write primitive, which on the server runs once per real equipment change (inside the
		/// replicate, which the server never replays) and on the load, so every observer is told every change exactly once.
		/// </remarks>
		/// <param name="slot">The slot written.</param>
		protected override void WriteSlot(int slot)
		{
			base.WriteSlot(slot);

			EquipmentControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || !IsValidSlot(slot))
			{
				return;
			}

			Item item = Items[slot];
			if (item == null || item.Template == null)
			{
				component.ObservedSlots.Remove((byte)slot);
				return;
			}

			component.ObservedSlots[(byte)slot] = new EquipmentObservedSlotData()
			{
				TemplateID = item.Template.ID,
				Seed = item.IsGenerated ? item.Generator.Seed : 0,
				Dye = item.Dye,
			};
		}

		/// <summary>
		/// Client: the owner reads its own layer on its spawn alone; the sockets are the reconcile's after that. Everybody else
		/// reads the observers' layer, on the spawn and on every change.
		/// </summary>
		/// <param name="component">The part's component.</param>
		/// <param name="isSpawn">True for the spawn (or the link), which carries every slot.</param>
		protected override void ReadSlots(EquipmentControllerComponent component, bool isSpawn)
		{
			if (base.IsController(ControllerType.Client))
			{
				/* A whole-state read of the owner's layer with no item of the owner's in the sockets is this client starting to
				 * receive that layer (control arrived after the spawn), and is read as the spawn. Any other change is the
				 * reconcile's: putting the server's present in would undo a prediction the server has not run yet.
				 *
				 * Once per control: a read of the checksum alone looks the same (the flags do not tell it from Slots, and Slots
				 * reports no changes either way), and taken as the layer's start it would put back an item the owner predicted out
				 * of the sockets. */
				if (isSpawn || (!ownedSlotsRead && component.Slots.Changes.Count == 0 && !HoldsOwnedItems()))
				{
					ReadOwnedSlots(component);
				}
				ReadOwnedDyes(component);
				return;
			}

			/* Every observer reads this layer, forwarded or not: the reconcile's sockets are the owner's layer
			 * (ItemContainerComponent.Slots, ControllerOnly), which an observer never receives, so OnReconcile is the owner's
			 * alone and this is the observer's one writer. See ObserverSyncMode. */
			ownedSlotsRead = false;
			ReadObservedSlots(component, isSpawn);
			ShowLight((LightHand)component.LightHand.Value);
		}

		/// <summary>
		/// Owner: gives each worn item the dye the server has for it. Only the item the server names is touched, and nothing is
		/// moved: which item is in a socket stays the reconcile's.
		/// </summary>
		private void ReadOwnedDyes(EquipmentControllerComponent component)
		{
			for (int i = 0; i < Items.Count; ++i)
			{
				Item item = Items[i];
				if (item != null && item.ID != 0 &&
					component.Slots.TryGetValue(i, out ItemContainerSlotData data) &&
					data.InstanceID == item.ID &&
					item.SetDye(data.Dye))
				{
					OnItemDyed?.Invoke(item, (ItemSlot)i);
				}
			}
		}

		/// <summary>Server: shows everyone else the hand the character's own client says its light is in.</summary>
		protected override void ReadInput(EquipmentControllerComponent component)
		{
			if (component.LightHand.Value != component.LightInput.Value)
			{
				component.LightHand.Value = component.LightInput.Value;
				ShowLight((LightHand)component.LightInput.Value);
			}
		}

		/// <summary>
		/// Client: true once this client, as the controller, has put its own layer in (<see cref="ReadOwnedSlots"/>); false
		/// while it observes, so the first whole-state read after control arrives is taken as the layer's start.
		/// </summary>
		private bool ownedSlotsRead;

		/// <summary>True when a socket holds one of the owner's items (an identity), not one an observer read built.</summary>
		private bool HoldsOwnedItems()
		{
			for (int i = 0; i < Items.Count; ++i)
			{
				Item item = Items[i];
				if (item != null && item.ID != 0)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Owner: puts its equipment in from its own layer, equipping each item for real (the server and the owner apply the
		/// bonuses; see <see cref="SimulatesEquipmentEffects"/>).
		/// </summary>
		/// <remarks>
		/// Items an observer read built before this client was given control (no identity, no bonuses) are taken out
		/// silently first. A socket that already holds one of the owner's items keeps it: a repeat of the spawn read is a
		/// no-op, and what moves an owned item is the reconcile.
		/// </remarks>
		private void ReadOwnedSlots(EquipmentControllerComponent component)
		{
			ownedSlotsRead = true;
			// The first request must not have the number the server last acted on.
			requestTaken = ReadTaken(component.EquipmentChecksum.Value);
			WakeFromStage();

			for (int i = 0; i < Items.Count; ++i)
			{
				Item observed = Items[i];
				if (observed != null && observed.ID == 0)
				{
					DetachFromSlot(observed, (byte)i, applyAttributeModifiers: false);
				}
			}

			foreach (KeyValuePair<int, ItemContainerSlotData> pair in component.Slots.Values)
			{
				int slot = pair.Key;
				ItemContainerSlotData data = pair.Value;
				if (!IsValidSlot(slot) || Items[slot] != null)
				{
					continue;
				}

				/* Resolve the template BEFORE constructing the item: Item's constructor reads its
				 * template unconditionally, so an id with no template throws. Item templates are
				 * immutable assets registered before anything spawns, so a miss is a template that
				 * failed to load. Say so, and skip the entry: the character appears without that piece. */
				BaseItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(data.TemplateID);
				if (template == null)
				{
					Log.Error("EquipmentController",
						$"ReadOwnedSlots: no BaseItemTemplate is registered for id {data.TemplateID} (slot {slot}). " +
						"Skipping the item; this character will render without it.");
					continue;
				}

				Item item = new Item(data.InstanceID, data.Seed, template, data.StackSize, data.Dye);

				/* A refused slot must not be equipped: that would apply the item's generated
				 * attribute modifiers to the character while the item itself lived in no container,
				 * leaving nothing that could ever unequip it. */
				if (!SetItemSlot(item, slot))
				{
					Log.Error("EquipmentController",
						$"ReadOwnedSlots: slot {slot} was refused for template {data.TemplateID}. " +
						"Skipping the item rather than equipping one no container holds.");
					continue;
				}

				if (item.IsEquippable)
				{
					item.Equippable.Equip(Character);
				}
				OnItemEquipped?.Invoke(item, (ItemSlot)slot);
			}

			MarkEquipmentSnapshotDirty();
		}

		/// <summary>
		/// Observer: puts the sockets in from the observers' layer: every socket on a spawn and on a whole-state read, only
		/// the sockets that changed otherwise. Each goes through <see cref="ApplyObservedSlot"/>, which raises the equip and
		/// unequip events the visual controller redraws from.
		/// </summary>
		private void ReadObservedSlots(EquipmentControllerComponent component, bool isSpawn)
		{
			WakeFromStage();

			NetworkDictionaryMember<byte, EquipmentObservedSlotData> observedSlots = component.ObservedSlots;
			IReadOnlyList<NetworkDictionaryChange<byte, EquipmentObservedSlotData>> changes = observedSlots.Changes;
			bool isWhole = isSpawn || changes.Count == 0;
			for (int i = 0; !isWhole && i < changes.Count; ++i)
			{
				isWhole = changes[i].Operation == NetworkDictionaryOperation.Clear;
			}

			if (isWhole)
			{
				for (int i = 0; i < Items.Count; ++i)
				{
					ReadObservedSlot(observedSlots, i);
				}
			}
			else
			{
				for (int i = 0; i < changes.Count; ++i)
				{
					ReadObservedSlot(observedSlots, changes[i].Key);
				}
			}

			MarkEquipmentSnapshotDirty();
		}

		/// <summary>Observer: puts one socket in from the observers' layer; absent is empty.</summary>
		private void ReadObservedSlot(NetworkDictionaryMember<byte, EquipmentObservedSlotData> observedSlots, int slot)
		{
			if (observedSlots.TryGetValue((byte)slot, out EquipmentObservedSlotData data))
			{
				ApplyObservedSlot(slot, data.TemplateID, data.Seed, data.Dye);
			}
			else
			{
				ApplyObservedSlot(slot, 0, 0);
			}
		}

		/// <summary>
		/// Updates one slot from what the server told this observer, firing the same events an
		/// equip or unequip would so the visual controller redraws.
		/// </summary>
		/// <remarks>
		/// Idempotent by content: the same template and seed already in the slot is a no-op, which
		/// is what makes a repeated read (the link, then the spawn) safe. The item created here has
		/// no instance id — an observer has no use for one, and <see cref="ReadOwnedSlots"/> tells
		/// such an item from the owner's by it.
		/// </remarks>
		/// <param name="slot">Equipment slot index.</param>
		/// <param name="templateID">Template now in the slot, or 0 for empty.</param>
		/// <param name="seed">Generation seed of the item now in the slot.</param>
		/// <param name="dye">The colour the item now in the slot is dyed.</param>
		internal void ApplyObservedSlot(int slot, int templateID, int seed, int dye = ItemDye.None)
		{
			if (!IsValidSlot(slot))
			{
				return;
			}

			Item current = Items[slot];

			if (templateID == 0)
			{
				if (current == null)
				{
					return;
				}
				DetachFromSlot(current, (byte)slot, applyAttributeModifiers: false);
				return;
			}

			if (current != null &&
				current.Template != null &&
				current.Template.ID == templateID &&
				(current.IsGenerated ? current.Generator.Seed : 0) == seed)
			{
				if (current.SetDye(dye))
				{
					OnItemDyed?.Invoke(current, (ItemSlot)slot);
				}
				return;
			}

			BaseItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(templateID);
			if (template == null)
			{
				Log.Warning("EquipmentController",
					$"Observed equipment broadcast named unknown template {templateID} for slot {slot}; clearing the slot.");
				if (current != null)
				{
					DetachFromSlot(current, (byte)slot, applyAttributeModifiers: false);
				}
				return;
			}

			if (current != null)
			{
				DetachFromSlot(current, (byte)slot, applyAttributeModifiers: false);
			}

			Item item = new Item(0, seed, template, 1, dye);
			if (!SetItemSlot(item, slot))
			{
				return;
			}
			if (item.IsEquippable)
			{
				/* Silently: this is another character's sheet, and the server already sends its
				 * authoritative ExternalModifier in CharacterAttributesBroadcast. Calling Equip here
				 * ran ItemGenerator.ApplyAttributes and added the item's bonuses ON TOP of that
				 * total, so a watching client saw the peer's maximum jump on every equip and only
				 * converged when the next attribute diff happened to be non-empty. Equipment-derived
				 * attributes are server-only; the observer's interest in an equip is the mesh. The
				 * matching detach above is silent for the same reason — removing a modifier this
				 * path never added would drift the sheet the other way. */
				SetEquippedCharacterSilently(item);
			}
			OnItemEquipped?.Invoke(item, (ItemSlot)slot);
		}

		// ── Owner acknowledgements ──────────────────────────────────────
		//
		// One message survives the move to predicted equipment: where an unequipped item landed.
		// The socket itself is settled by the reconcile.

#if !UNITY_SERVER
		/// <inheritdoc />
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				enabled = false;
				return;
			}

			NetworkManager.MessageManager.RegisterMessageHandler<EquipmentUnequipItemBroadcast>(OnClientEquipmentUnequipItemBroadcastReceived);
		}

		/// <inheritdoc />
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (base.IsOwner && NetworkManager != null)
			{
				NetworkManager.MessageManager.UnregisterMessageHandler<EquipmentUnequipItemBroadcast>(OnClientEquipmentUnequipItemBroadcastReceived);
			}
		}

		private void OnClientEquipmentUnequipItemBroadcastReceived(in MessageContext context, EquipmentUnequipItemBroadcast msg)
		{
			ApplyUnequipDestination(msg.ItemID, msg.ToInventory, msg.ToSlot);
		}
#endif

		/// <inheritdoc />
		public void Activate(int index)
		{
			if (!CharacterStateValidation.CanAct(Character))
			{
				return;
			}
			if (TryGetItem(index, out Item item))
			{
				Log.Debug("EquipmentController", $"Using item in slot[{index}]");
			}
		}

		/// <inheritdoc />
		public bool Equip(Item item, int inventoryIndex, IItemContainer container, ItemSlot toSlot)
		{
			return Equip(item, inventoryIndex, container, toSlot, ClassifyContainer(container), raiseTriggers: true);
		}

		/// <summary>
		/// Equips an item, applying its attribute modifiers on this peer.
		/// </summary>
		/// <param name="raiseTriggers">
		/// False during a replay: the ECA triggers already fired when the tick first ran, and a
		/// replay re-applies the state without re-announcing it.
		/// </param>
		private bool Equip(Item item, int inventoryIndex, IItemContainer container, ItemSlot toSlot, InventoryType containerType, bool raiseTriggers)
		{
			WakeFromStage();
			if (item == null ||
				!item.IsEquippable ||
				!CanManipulate())
			{
				return false;
			}

			EquippableItemTemplate equippable = item.Template as EquippableItemTemplate;
			if (equippable == null || toSlot != equippable.Slot)
			{
				return false;
			}

			byte slotIndex = (byte)toSlot;

			// Already in place: a reconcile or an earlier run of this tick did this. Reporting
			// success keeps the caller from treating an idempotent repeat as a refusal.
			if (TryGetItem(slotIndex, out Item alreadyEquipped) && ReferenceEquals(alreadyEquipped, item))
			{
				return true;
			}

			Item displaced = null;
			if (container != null)
			{
				/* The source slot must hold the item being equipped. Callers pass the pair they
				 * read, but a request that has been queued for a tick, or an ECA action built from
				 * stale event data, can name an index something else has since moved into — and the
				 * swap branch below would overwrite that something with the previously equipped item,
				 * leaving `item` still in its own slot AND in the socket. */
				if (!container.TryGetItem(inventoryIndex, out Item atIndex) || !ReferenceEquals(atIndex, item))
				{
					return false;
				}

				if (TryGetItem(slotIndex, out Item previousItem) &&
					previousItem.IsEquippable)
				{
					previousItem.Equippable.Unequip();

					if (!container.SetItemSlot(previousItem, inventoryIndex))
					{
						previousItem.Equippable.Equip(Character);
						return false;
					}
					displaced = previousItem;
				}
				else
				{
					// RemoveItem returns null when the slot is locked, out of range, already empty,
					// or the container refuses manipulation. The result used to be discarded and the
					// equip proceeded regardless, leaving the SAME Item instance referenced by both
					// the source slot and the equipment slot: two live references, two persistence
					// rows, one duplicated item after the next login.
					Item removed = container.RemoveItem(inventoryIndex);
					if (!ReferenceEquals(removed, item))
					{
						// Put back whatever we took and refuse the equip. Nothing has been mutated
						// on this side yet, so this leaves both containers exactly as we found them.
						if (removed != null)
						{
							container.SetItemSlot(removed, inventoryIndex);
						}
						return false;
					}
				}
			}

			if (!SetItemSlot(item, slotIndex))
			{
				/* Put the containers back the way they were: the socket refused (locked), and the
				 * source slot is now empty or holds the displaced item. */
				if (container != null)
				{
					if (displaced != null)
					{
						container.SetItemSlot(item, inventoryIndex);
						SetItemSlot(displaced, slotIndex);
						displaced.Equippable.Equip(Character);
					}
					else
					{
						container.SetItemSlot(item, inventoryIndex);
					}
				}
				return false;
			}

			if (item.IsEquippable)
			{
				item.Equippable.Equip(Character);
			}

			MarkEquipmentSnapshotDirty();
			if (raiseTriggers)
			{
				Trigger.InvokeAll(onEquipTriggers, new EquipItemEventData(Character, item, toSlot));
			}
			OnItemEquipped?.Invoke(item, toSlot);

			if (IsServerPeer)
			{
				OnServerEquipmentChanged?.Invoke(this, EquipmentChange.ForEquip(item, toSlot, container, containerType, inventoryIndex, displaced));
			}
			return true;
		}

		/// <inheritdoc />
		public bool Unequip(IItemContainer container, byte slot, out List<Item> modifiedItems)
		{
			return Unequip(container, slot, ClassifyContainer(container), out modifiedItems, raiseTriggers: true);
		}

		/// <summary>
		/// Unequips an item, removing its attribute modifiers on this peer.
		/// </summary>
		private bool Unequip(IItemContainer container, byte slot, InventoryType containerType, out List<Item> modifiedItems, bool raiseTriggers)
		{
			WakeFromStage();
			if (!CanManipulate() ||
				!TryGetItem(slot, out Item item) ||
				container == null ||
				ReferenceEquals(container, this) ||
				!container.CanAddItem(item))
			{
				modifiedItems = null;
				return false;
			}

			if (!container.TryAddItem(item, out modifiedItems))
			{
				return false;
			}

			if (item.IsEquippable)
			{
				item.Equippable.Unequip();
			}

			SetItemSlot(null, slot);

			MarkEquipmentSnapshotDirty();
			if (raiseTriggers)
			{
				Trigger.InvokeAll(onUnequipTriggers, new EquipItemEventData(Character, item, (ItemSlot)slot));
			}
			OnItemUnequipped?.Invoke(item, (ItemSlot)slot);

			if (IsServerPeer)
			{
				OnServerEquipmentChanged?.Invoke(this, EquipmentChange.ForUnequip(item, (ItemSlot)slot, container, containerType, item.Slot, modifiedItems));
			}
			return true;
		}

		/// <summary>
		/// Points an item's <see cref="ItemEquippable.Character"/> at this character without
		/// applying its generated attribute modifiers.
		/// </summary>
		/// <remarks>
		/// The observer paths must not apply modifiers — the server's authoritative total already
		/// contains them — but they must still record the owner, because
		/// <c>ItemGenerator.SetAttribute</c> reads <c>Equippable.Character</c> to decide whether a
		/// later attribute change has a character to propagate to. <see cref="ItemEquippable.Character"/>
		/// is only writable through <see cref="ItemEquippable.Equip"/>, which raises <c>OnEquip</c>;
		/// the item's own attribute handler is the only subscriber and is only attached to generated
		/// items, so it is detached around the call and restored afterwards. Not generated means no
		/// handler and nothing to detach.
		/// </remarks>
		private void SetEquippedCharacterSilently(Item item)
		{
			if (item == null || item.Equippable == null)
			{
				return;
			}
			if (item.IsGenerated)
			{
				item.Equippable.OnUnequip -= item.ItemEquippable_OnUnequip;
				item.Equippable.OnEquip -= item.ItemEquippable_OnEquip;
			}
			try
			{
				// Character is null on an unspawned controller; ItemEquippable.Equip(null) is a no-op.
				item.Equippable.Equip(Character);
			}
			finally
			{
				if (item.IsGenerated)
				{
					item.Equippable.OnEquip += item.ItemEquippable_OnEquip;
					item.Equippable.OnUnequip += item.ItemEquippable_OnUnequip;
				}
			}
		}

		/// <summary>Clears an item's <see cref="ItemEquippable.Character"/> without removing modifiers.</summary>
		private static void ClearEquippedCharacterSilently(Item item)
		{
			if (item == null || item.Equippable == null || item.Equippable.Character == null)
			{
				return;
			}
			if (item.IsGenerated)
			{
				item.Equippable.OnUnequip -= item.ItemEquippable_OnUnequip;
			}
			try
			{
				item.Equippable.Unequip();
			}
			finally
			{
				if (item.IsGenerated)
				{
					item.Equippable.OnUnequip += item.ItemEquippable_OnUnequip;
				}
			}
		}
	}

	/// <summary>
	/// What one equipment slot holds, as an observer receives it (<see cref="EquipmentControllerComponent.ObservedSlots"/>):
	/// the template and seed that choose a mesh, and its dye.
	/// </summary>
	[NetworkType]
	public struct EquipmentObservedSlotData
	{
		/// <summary>Template in the slot.</summary>
		public int TemplateID;
		/// <summary>Generation seed of the item in the slot (0 when not generated).</summary>
		public int Seed;
		/// <summary>The colour the item is dyed (<see cref="ItemDye"/>); 0 for its own colours.</summary>
		public int Dye;
	}

	/// <summary>
	/// The owner's prediction check of the equipment: <see cref="EquipmentChecksum"/>, the checksum of the sockets
	/// (<see cref="EquipmentReconcileEntry.Checksum"/>), written on both peers every recorded tick so a wrong prediction of the
	/// sockets alone opens a replay. The sockets themselves are restored from the layer below
	/// (<see cref="ItemContainerComponent.Slots"/>). Clients cannot write it.
	/// </summary>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class EquipmentControllerOwnerComponent : ItemContainerComponent, IMemberWriteValidator<uint>, IMemberWriteValidator<byte>
	{
		/// <summary>
		/// <see cref="EquipmentReconcileEntry.Checksum"/> of the tick's sockets, with the number of the last equipment request
		/// acted on in its three lowest bits (<see cref="EquipmentController.WriteTaken"/>).
		/// </summary>
		public readonly NetworkMember<uint> EquipmentChecksum = new(role: PredictionRole.Validate);

		/// <summary>
		/// Which hand holds its light burning (<see cref="FishMMO.Shared.LightHand"/>), as its own client says with every tick's
		/// input. How the player wants to be seen; it shows nothing without an item in the light socket.
		/// </summary>
		public readonly NetworkMember<byte> LightInput = new(role: PredictionRole.Predict);

		/// <summary>Only the input is the client's to write, and anything that is no hand is refused.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) =>
			networkMember.Role == PredictionRole.Predict && proposedValue <= (byte)LightHand.Left ? MemberWriteAction.Accept : MemberWriteAction.Reject;

		/// <summary>Every peer works the checksum out for itself: a client's write is rejected.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// The equipment's state: the owner's layers (<see cref="ItemContainerComponent.Slots"/>,
	/// <see cref="EquipmentControllerOwnerComponent.EquipmentChecksum"/>) and, in this layer, what every other observer sees of
	/// each slot (<see cref="ObservedSlots"/>), written by the server alone, and of its light (<see cref="LightHand"/>). Replaces the spawn payload and the observed-slot message.
	/// </summary>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class EquipmentControllerComponent : EquipmentControllerOwnerComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<byte, EquipmentObservedSlotData>, Dictionary<byte, EquipmentObservedSlotData>>
	{
		/// <summary>The slots that hold an item, by slot index (a byte cast of <see cref="ItemSlot"/>).</summary>
		public readonly NetworkDictionaryMember<byte, EquipmentObservedSlotData> ObservedSlots = new();

		/// <summary>Which hand holds its light burning: <see cref="EquipmentControllerOwnerComponent.LightInput"/>, put here by the server.</summary>
		public readonly NetworkMember<byte> LightHand = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server alone writes the slots: a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<byte, EquipmentObservedSlotData> networkMember, Dictionary<byte, EquipmentObservedSlotData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
