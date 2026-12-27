using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An equipment request survives inputs that never reach the server: the owner puts it on several in a row under one number
	/// (<see cref="EquipmentRequestOffer"/>), and the server, and the owner's own replay, act on a number once.
	/// </summary>
	[TestFixture]
	public class EquipmentRequestOfferTests
	{
		private const uint FirstTick = 100u;

		private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
		private EquippableItemTemplate sword;
		private EquippableItemTemplate helm;

		[SetUp]
		public void SetUp()
		{
			EquipmentController.ServerRequestValidator = null;
			sword = MakeTemplate("RequestOffer_Sword", ItemSlot.Primary);
			helm = MakeTemplate("RequestOffer_Helm", ItemSlot.Head);
		}

		[TearDown]
		public void TearDown()
		{
			EquipmentController.ServerRequestValidator = null;
			foreach (UnityEngine.Object one in made)
			{
				UnityEngine.Object.DestroyImmediate(one);
			}
			made.Clear();
		}

		// ── The number ─────────────────────────────────────────────────────

		[Test]
		public void TheNumber_TravelsInTheIndex_AndLeavesAnUnnumberedOneAlone()
		{
			for (int index = -1; index < 200; ++index)
			{
				for (byte number = 0; number <= EquipmentReplicateInput.MaxNumber; ++number)
				{
					short packed = EquipmentReplicateInput.PackIndex(index, number);
					EquipmentReplicateInput.UnpackIndex(packed, out int readIndex, out byte readNumber);
					LogAssert.IsTrue(readIndex == index && readNumber == number, $"index {index}, number {number}");
					LogAssert.IsTrue(number != 0 || packed == index, "without a number the index is itself");
				}
			}
			byte next = 0;
			for (int i = 0; i < 20; ++i)
			{
				byte after = EquipmentReplicateInput.NextNumber(next);
				LogAssert.IsTrue(after != 0 && after != next && after <= EquipmentReplicateInput.MaxNumber, "never none, never the last one's");
				next = after;
			}
			for (byte number = 0; number <= EquipmentReplicateInput.MaxNumber; ++number)
			{
				uint check = EquipmentController.WriteTaken(0xDEADBEEFu, number);
				LogAssert.AreEqual(number, EquipmentController.ReadTaken(check), "the check says which request was taken");
				LogAssert.AreEqual(0xDEADBEEFu >> 3, check >> 3, "and the rest of it is the checksum's");
			}
		}

		[Test]
		public void ARequest_IsOnSixInputsUnderOneNumber_AndTheNextWaitsForFour()
		{
			Peer owner = new Peer(this, isServer: false);
			LogAssert.IsTrue(owner.Request(1, 3, ItemSlot.Primary), "the sword");
			CharacterReplicateData first = owner.Write(FirstTick);
			LogAssert.IsTrue(owner.Request(2, 4, ItemSlot.Head), "the helm, right after it");
			EquipmentReplicateInput.UnpackIndex(first.EquipmentIndex, out int index, out byte number);
			LogAssert.IsTrue(index == 3 && number != 0, "numbered");
			for (uint i = 1; i < 14; ++i)
			{
				CharacterReplicateData input = owner.Write(FirstTick + i);
				EquipmentReplicateInput.UnpackIndex(input.EquipmentIndex, out int at, out byte its);
				if (i < EquipmentRequestOffer.LeastInputs)
				{
					LogAssert.IsTrue(at == 3 && its == number, $"input {i} repeats the sword");
				}
				else if (i < EquipmentRequestOffer.LeastInputs + EquipmentRequestOffer.TicksOffered)
				{
					LogAssert.IsTrue(at == 4 && its != 0 && its != number, $"input {i} asks for the helm under another number");
				}
				else
				{
					LogAssert.AreEqual((byte)0, input.EquipmentRequest, $"input {i} asks for nothing");
				}
			}
		}

		[Test]
		public void ARequestWhoseItemHasGone_IsNotSent()
		{
			Peer owner = new Peer(this, isServer: false);
			int refused = 0;
			owner.Equipment.OnRequestResolved += (kind, socket, container, at, applied) => refused += applied ? 0 : 1;
			LogAssert.IsTrue(owner.Request(1, 3, ItemSlot.Primary), "queued");
			owner.Inventory.RemoveItem(3);
			LogAssert.AreEqual((byte)0, owner.Write(FirstTick).EquipmentRequest, "nothing is asked for");
			LogAssert.AreEqual(1, refused, "and the panel is told");
		}

		// ── Loss ───────────────────────────────────────────────────────────

		/// <summary>
		/// The whole exchange, for every way of losing the request's inputs: the server's state comes back late, the owner restores
		/// it where it differs from its own and replays. Both end with the sword worn and the old one in the slot it came from,
		/// and the server has made the change once.
		/// </summary>
		[Test]
		public void AnEquip_ReachesTheServer_WhicheverInputsAreLost([Values(1, 3, 7)] int delay)
		{
			for (int lost = 0; lost < 64; ++lost)
			{
				var link = new Link(this, delay, lost);
				LogAssert.IsTrue(link.Owner.Request(1, 3, ItemSlot.Primary), "asked");
				link.Run(30);
				bool heard = lost != 63;
				string what = $"lost {Convert.ToString(lost, 2)}, {delay} ticks late";
				LogAssert.AreEqual(heard ? 1 : 0, link.ServerChanges, $"{what}: the server acts once, if any input came");
				link.AssertAgree(what);
				LogAssert.AreEqual(heard ? 1L : 9L, link.Server.Worn(ItemSlot.Primary), $"{what}: what is worn");
				LogAssert.AreEqual(heard ? 9L : 1L, link.Server.Carried(3), $"{what}: what is in the slot it came from");
				LogAssert.AreEqual(1, link.Resolved, $"{what}: the panel is told once");
			}
		}

		[Test]
		public void AnUnequip_ReachesTheServer_WhicheverInputsAreLost([Values(1, 3, 7)] int delay)
		{
			for (int lost = 0; lost < 63; ++lost)
			{
				var link = new Link(this, delay, lost);
				LogAssert.IsTrue(link.Owner.Equipment.RequestUnequip(ItemSlot.Primary, InventoryType.Inventory), "asked");
				link.Run(30);
				string what = $"lost {Convert.ToString(lost, 2)}, {delay} ticks late";
				LogAssert.AreEqual(1, link.ServerChanges, $"{what}: the server acts once");
				link.AssertAgree(what);
				LogAssert.AreEqual(0L, link.Server.Worn(ItemSlot.Primary), $"{what}: nothing is worn");
			}
		}

		/// <summary>Two requests a tick apart, with up to three inputs in a row lost anywhere: neither is lost.</summary>
		[Test]
		public void TwoRequestsInARow_BothReachTheServer([Values(1, 3, 7)] int delay, [Values(1, 2, 3)] int gap)
		{
			for (int start = 0; start < 12; ++start)
			{
				var link = new Link(this, delay, ((1 << gap) - 1) << start);
				LogAssert.IsTrue(link.Owner.Request(1, 3, ItemSlot.Primary), "the sword");
				link.Run(1);
				LogAssert.IsTrue(link.Owner.Request(2, 4, ItemSlot.Head), "the helm");
				link.Run(40);
				string what = $"{gap} inputs lost from {start}, {delay} ticks late";
				LogAssert.AreEqual(2, link.ServerChanges, $"{what}: the server acts on both, once each");
				link.AssertAgree(what);
				LogAssert.IsTrue(link.Server.Worn(ItemSlot.Primary) == 1L && link.Server.Worn(ItemSlot.Head) == 2L, $"{what}: both are worn");
			}
		}

		[Test]
		public void ARefusedRequest_IsRefusedOnce_AndTheItemGoesBack()
		{
			var link = new Link(this, 3, 0b11);
			int asked = 0;
			EquipmentController.ServerRequestValidator = (character, container) => ++asked < 0;
			LogAssert.IsTrue(link.Owner.Request(1, 3, ItemSlot.Primary), "asked");
			link.Run(30);
			LogAssert.AreEqual(1, asked, "the repeats of a refused request are not asked about again");
			link.AssertAgree("refused");
			LogAssert.AreEqual(9L, link.Owner.Worn(ItemSlot.Primary), "the old sword is back on");
			LogAssert.AreEqual(1L, link.Owner.Carried(3), "and the new one where it was");
		}

		// ── Two peers ──────────────────────────────────────────────────────

		/// <summary>One peer's copy of a character: a sword worn, another in slot 3 and a helm in slot 4.</summary>
		private sealed class Peer
		{
			public readonly EquipmentController Equipment;
			public readonly InventoryController Inventory;
			private readonly bool isServer;

			public Peer(EquipmentRequestOfferTests test, bool isServer)
			{
				this.isServer = isServer;
				var character = new MockCharacter();
				var go = new GameObject("RequestOfferPeer");
				test.made.Add(go);
				Inventory = go.AddComponent<InventoryController>();
				Inventory.OnAwake();
				Inventory.InitializeOnce(character);
				character.Register<IInventoryController>(Inventory);
				Equipment = go.AddComponent<EquipmentController>();
				Equipment.OnAwake();
				Equipment.InitializeOnce(character);
				character.Register<IEquipmentController>(Equipment);
				Equipment.ServerAuthorityForTests = isServer;
				Equipment.SendsInputForTests = !isServer;

				var old = new Item(9L, 0, test.sword, 1);
				LogAssert.IsTrue(Equipment.SetItemSlot(old, (int)ItemSlot.Primary), "the old sword");
				old.Equippable.Equip(character);
				LogAssert.IsTrue(Inventory.SetItemSlot(new Item(1L, 0, test.sword, 1), 3), "the new sword");
				LogAssert.IsTrue(Inventory.SetItemSlot(new Item(2L, 0, test.helm, 1), 4), "the helm");
			}

			public bool Request(long id, int slot, ItemSlot socket) =>
				Inventory.TryGetItem(slot, out Item item) && item.ID == id && Equipment.RequestEquip(item, slot, InventoryType.Inventory, socket);

			public CharacterReplicateData Write(uint tick)
			{
				CharacterReplicateData input = default;
				Equipment.PopulateInput(ref input);
				input.SetTick(tick);
				return input;
			}

			public void Step(CharacterReplicateData input, bool replayed)
			{
				if (input.EquipmentRequest != 0)
				{
					Equipment.ApplyEquipmentInput(ref input, isServer, !isServer, replayed);
				}
			}

			public long Worn(ItemSlot socket) => Equipment.TryGetItem((int)socket, out Item item) && item != null ? item.ID : 0L;

			public long Carried(int slot) => Inventory.TryGetItem(slot, out Item item) && item != null ? item.ID : 0L;

			public State Now()
			{
				var worn = new List<EquipmentReconcileEntry>();
				for (int i = 0; i < Equipment.Items.Count; ++i)
				{
					Item item = Equipment.Items[i];
					if (item != null)
					{
						worn.Add(new EquipmentReconcileEntry { TemplateID = item.Template.ID, Slot = (byte)i, Seed = 0, ItemID = item.ID });
					}
				}
				EquipmentReconcileEntry[] entries = worn.Count == 0 ? null : worn.ToArray();
				return new State
				{
					Entries = entries,
					Check = EquipmentController.WriteTaken(EquipmentReconcileEntry.Checksum(entries), (byte)Taken.GetValue(Equipment)),
				};
			}

			public void Restore(State state, uint tick)
			{
				Taken.SetValue(Equipment, EquipmentController.ReadTaken(state.Check));
				Equipment.RestoreFromReconcile(state.Entries, tick);
			}

			private static readonly FieldInfo Taken = typeof(EquipmentController).GetField("requestTaken", BindingFlags.Instance | BindingFlags.NonPublic);
		}

		private struct State
		{
			public EquipmentReconcileEntry[] Entries;
			public uint Check;
		}

		/// <summary>An owner and a server: inputs marked lost are never run by the server, whose state comes back late.</summary>
		private sealed class Link
		{
			public readonly Peer Owner;
			public readonly Peer Server;
			public int ServerChanges;
			public int Resolved;

			private readonly int delay;
			private readonly int lost;
			private readonly List<CharacterReplicateData> inputs = new List<CharacterReplicateData>();
			private readonly List<State> owned = new List<State>();
			private readonly List<State> served = new List<State>();

			public Link(EquipmentRequestOfferTests test, int delay, int lost)
			{
				this.delay = delay;
				this.lost = lost;
				Owner = new Peer(test, isServer: false);
				Server = new Peer(test, isServer: true);
				Server.Equipment.OnServerEquipmentChanged += (equipment, change) => ServerChanges++;
				Owner.Equipment.OnRequestResolved += (kind, socket, container, index, applied) => Resolved++;
			}

			public void Run(int ticks)
			{
				for (int end = inputs.Count + ticks; inputs.Count < end;)
				{
					int at = inputs.Count;
					CharacterReplicateData input = Owner.Write(FirstTick + (uint)at);
					inputs.Add(input);
					Owner.Step(input, replayed: false);
					owned.Add(Owner.Now());
					if (at >= 31 || (lost & (1 << at)) == 0)
					{
						Server.Step(input, replayed: false);
					}
					served.Add(Server.Now());

					int answered = at - delay;
					if (answered < 0 || owned[answered].Check == served[answered].Check)
					{
						continue;
					}
					Owner.Restore(served[answered], FirstTick + (uint)answered);
					owned[answered] = served[answered];
					for (int i = answered + 1; i <= at; ++i)
					{
						Owner.Step(inputs[i], replayed: true);
						owned[i] = Owner.Now();
					}
				}
			}

			public void AssertAgree(string what)
			{
				LogAssert.AreEqual(Server.Now().Check, Owner.Now().Check, $"{what}: both wear the same");
				for (int i = 0; i < Server.Inventory.Items.Count; ++i)
				{
					LogAssert.AreEqual(Server.Carried(i), Owner.Carried(i), $"{what}: both carry the same in slot {i}");
				}
			}
		}

		private EquippableItemTemplate MakeTemplate(string name, ItemSlot slot)
		{
			var template = ScriptableObject.CreateInstance<RequestOfferTemplate>();
			template.name = name;
			template.Slot = slot;
			template.MaxStackSize = 1;
			template.AddToCache(template.name);
			made.Add(template);
			return template;
		}

		private sealed class RequestOfferTemplate : EquippableItemTemplate { }

		private sealed class MockCharacter : ICharacter
		{
			private readonly Dictionary<Type, ICharacterBehaviour> behaviours = new Dictionary<Type, ICharacterBehaviour>();

			public void Register<T>(T behaviour) where T : class, ICharacterBehaviour => behaviours[typeof(T)] = behaviour;

			public long ID { get; set; } = 42L;
			public string Name => "MockCharacter";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Connection Owner => null;
			public NetworkSystemObject NetworkObject => null;
			public NetworkSystem NetworkSystem => null;
			public HashSet<Connection> Observers { get; } = new HashSet<Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; } = 1 << (int)CharacterFlags.IsLoaded;
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= 1 << (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(1 << (int)flags);
			public bool IsFlagged(CharacterFlags flags) => (Flags & (1 << (int)flags)) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour b) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour b) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
			{
				control = behaviours.TryGetValue(typeof(T), out ICharacterBehaviour found) ? found as T : null;
				return control != null;
			}
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}
	}
}
