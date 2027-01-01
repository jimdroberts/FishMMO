using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Systems;
using Nucleus.Integrations.Unity.Systems;
using NUnit.Framework;
using UnityEngine;
using FishMMO.UnitTests.Harness;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The predicted equipment's audit pins (the combat audit and its follow-ups, the observer synchronisation
	/// proofs, the prediction audit regressions), moved out of the core prediction fixtures with the controller (the Items
	/// module). The core fixtures keep the attribute, buff, cooldown and motor halves.
	/// </summary>
	[TestFixture]
	public class EquipmentPredictionAuditTests
	{
		private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (UnityEngine.Object asset in assets)
			{
				if (asset is ICachedObject cached) cached.RemoveFromCache();
				UnityEngine.Object.DestroyImmediate(asset);
			}
			assets.Clear();
			foreach (GameObject go in gameObjects)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
			gameObjects.Clear();
		}

		#region The observed slots (combat audit F2; prediction audit regressions)

		/// <summary>
		/// An observed slot must not run the item's attribute apply; the owner's equip must.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <c>Equip</c> raises <c>OnEquip</c>, which runs <c>ItemGenerator.ApplyAttributes</c> — and an observer's copy of
		/// the character's attributes already carries the server's TOTAL <c>ExternalModifier</c>, which by construction
		/// contains every equipped item. Applying the bonuses again on an observer is the double-apply
		/// <c>ApplyObservedSlot</c> exists to avoid, and the rule <c>SimulatesEquipmentEffects</c> states.
		/// </para>
		/// <para>
		/// The probe is <c>ICharacter.TryGet</c>, which <c>ApplyAttributes</c> calls unconditionally before it looks at
		/// anything else. Both characters receive the same generated item in the same slot, so the only difference
		/// between them is the one call the equip handler makes.
		/// </para>
		/// </remarks>
		[Test]
		public void ObservedEquipment_PointsTheItemAtTheCharacter_WithoutApplyingItsBonuses()
		{
			GameObject observerHost = new GameObject("F2_ObserverReceiver");
			FixArmorTemplate template = ScriptableObject.CreateInstance<FixArmorTemplate>();

			try
			{
				template.name = "F2_GeneratedArmor";
				template.Slot = ItemSlot.Chest;
				// Generated, so the item wires ItemEquippable_OnEquip -> Generator.ApplyAttributes.
				// That handler is the entire difference between the two paths.
				template.Generate = true;
				/* Explicitly empty rather than left null. Unity serialises an authored asset's list
				 * as empty, never null, so ItemGenerator.AddAdditionalTemplateAttributes iterates it
				 * unguarded — a CreateInstance template would otherwise NRE inside the constructor
				 * for a reason that has nothing to do with what is being tested. */
				template.Attributes = new System.Collections.Generic.List<ItemAttributeTemplate>();
				template.RandomAttributeDatabases = new ItemAttributeTemplateDatabase[0];
				template.AddToCache(template.name);

				// The owner's route: a real equip of the same generated item.
				CountingCharacter owner = new CountingCharacter();
				Item ownerItem = new Item(0L, seed: 12345, template, 1u);
				LogAssert.IsTrue(ownerItem.IsGenerated, "The probe needs a generated item — that is what wires OnEquip.");
				LogAssert.IsTrue(ownerItem.IsEquippable, "...and an equippable one.");
				ownerItem.Equippable.Equip(owner);
				int ownerCalls = owner.AttributeControllerLookups;

				// The observer's route: the slot as the observers' layer carries it.
				CountingCharacter observer = new CountingCharacter();
				EquipmentController receiver = observerHost.AddComponent<EquipmentController>();
				receiver.OnAwake();
				receiver.InitializeOnce(observer);
				observer.AttributeControllerLookups = 0;
				receiver.ApplyObservedSlot((int)ItemSlot.Chest, template.ID, 12345);
				int observerCalls = observer.AttributeControllerLookups;

				Item observerItem = receiver.Items[(int)ItemSlot.Chest];
				LogAssert.IsNotNull(observerItem, "The observer must end up holding the item — it needs the mesh.");
				LogAssert.IsNotNull(observerItem.Equippable.Character,
					"The observer's item must still be POINTED at the character. ItemGenerator.SetAttribute " +
					"reads Equippable.Character to decide whether a later change has anywhere to go, so " +
					"suppressing the bonuses must not also drop the owner link.");

				LogAssert.IsTrue(ownerCalls > 0, "The owner's equip must run the attribute apply, or the probe proves nothing.");
				LogAssert.AreEqual(0, observerCalls,
					$"The owner ran the attribute apply and the observer must not: owner made {ownerCalls} " +
					$"controller lookups, observer {observerCalls}. A lookup means the observer is " +
					"calling Equip for real and applying item bonuses on top of the server total.");
			}
			finally
			{
				template.RemoveFromCache();
				UnityEngine.Object.DestroyImmediate(template);
				UnityEngine.Object.DestroyImmediate(observerHost);
			}
		}
		/// <summary>
		/// Item templates are immutable assets registered before anything spawns, so an id with no
		/// template means the state is corrupt — and <c>new Item(...)</c> dereferences <c>Template</c>
		/// in its constructor. An observed slot naming such a template must be dropped, not thrown out of
		/// the read that installs every other slot.
		/// </summary>
		[Test]
		public void ObservedSlot_WithAnUnresolvableTemplate_DoesNotThrow_AndStaysEmpty()
		{
			GameObject go = new GameObject("EquipmentObservedProbe");
			try
			{
				EquipmentController equipment = go.AddComponent<EquipmentController>();
				equipment.OnAwake();
				equipment.InitializeOnce(new MockCharacter());

				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
				try
				{
					Assert.DoesNotThrow(() => equipment.ApplyObservedSlot(3, int.MaxValue, 1234),
						"An unresolvable item template must not throw out of an observed slot read.");
				}
				finally
				{
					UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
				}

				LogAssert.IsFalse(equipment.TryGetItem(3, out Item held) && held != null,
					"A slot naming an unknown template must be left empty.");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}
		#endregion

		#region The observer route (observer synchronisation proofs; prediction audit regressions)

		/// <summary>
		/// An observed slot reaches an observer, fills the slot with the template and seed a mesh is chosen from, and an
		/// emptied slot clears it.
		/// </summary>
		[Test]
		public void Equipment_SlotChangesReachTheObserver_AndClearAgain()
		{
			EquipmentController observer = MakeEquipmentController("ObserverEquipment");

			BaseItemTemplate template = MakeItemTemplate("ProofSword");

			/* Seed 0: the probe template is not marked Generate, so the Item it produces has no
			 * ItemGenerator and reports its seed as 0. ApplyObservedSlot's idempotence test reads
			 * `current.IsGenerated ? current.Generator.Seed : 0`, so a non-zero seed here would
			 * never match and every re-apply would rebuild — an artefact of the probe, not of the
			 * production path. That the seed FIELD survives the wire is asserted separately. */
			EquipmentObservedSlotData received = WireRoundTrip.RoundTrip(new EquipmentObservedSlotData
			{
				TemplateID = template.ID,
				Seed = 0,
			});

			// The seed is what picks a generated item's appearance; prove it crosses the wire.
			EquipmentObservedSlotData seeded = WireRoundTrip.RoundTrip(new EquipmentObservedSlotData
			{
				TemplateID = template.ID, Seed = 4242,
			});
			LogAssert.AreEqual(4242, seeded.Seed, "The generation seed must survive the wire.");
			LogAssert.AreEqual(template.ID, seeded.TemplateID, "The template id must survive the wire.");

			ApplyObservedSlot(observer, ItemSlot.Primary, received);

			LogAssert.IsTrue(observer.TryGetItem((int)ItemSlot.Primary, out Item equipped),
				"The observer's slot must be filled once the slot arrives.");
			LogAssert.IsNotNull(equipped, "The slot must hold a real item.");
			LogAssert.AreEqual(template.ID, equipped.Template.ID,
				"The template is what EquipmentVisualController picks a mesh from; it must arrive.");

			// Applying the identical slot again must be a no-op, which is what makes the spawn
			// state and a later change that restates it safe to apply in either order.
			Item first = equipped;
			ApplyObservedSlot(observer, ItemSlot.Primary, received);
			observer.TryGetItem((int)ItemSlot.Primary, out Item second);
			LogAssert.AreSame(first, second,
				"Re-applying the same template and seed must not rebuild the item, or the visual " +
				"controller would redraw on every duplicate.");

			// Emptying the slot: the server removes its entry from the observers' layer.
			ApplyObservedSlot(observer, ItemSlot.Primary, null);

			observer.TryGetItem((int)ItemSlot.Primary, out Item afterClear);
			LogAssert.IsNull(afterClear, "An emptied slot must clear the observer's slot.");
		}
		/// <summary>
		/// The same double-count on the observer route: watching a peer equip a generated item used
		/// to add that item's bonuses to the observer's copy of the peer's sheet, on top of the
		/// authoritative total the server already broadcasts.
		/// </summary>
		[Test]
		public void ObservedEquipSlot_DoesNotApplyAttributeModifiersLocally()
		{
			GameObject go = new GameObject("ObservedEquipProbe");
			List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
			try
			{
				MockCharacter character = new MockCharacter();
				CharacterAttributeController attributes = go.AddComponent<CharacterAttributeController>();
				attributes.InitializeOnce(character);

				CharacterAttributeTemplate attributeTemplate = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
				attributeTemplate.name = "Audit_Observed_Armor"; attributeTemplate.InitialValue = 10;
				attributeTemplate.AddToCache(attributeTemplate.name); assets.Add(attributeTemplate);
				CharacterAttribute armor = new CharacterAttribute(attributes, attributeTemplate.ID, 10, 0);
				attributes.AddAttribute(armor);

				// What the server's authoritative attribute broadcast installed, gear included.
				armor.SetModifier(40);

				EquipmentController equipment = go.AddComponent<EquipmentController>();
				equipment.InitializeOnce(character);

				MethodInfo applyObserved = typeof(EquipmentController).GetMethod("ApplyObservedSlot", Any);
				LogAssert.IsTrue(applyObserved != null, "EquipmentController must expose ApplyObservedSlot.");
				// Template id 0 clears the slot; an unknown id is refused before any equip. Either
				// way the observer path must leave the attribute sheet exactly as broadcast.
				applyObserved.Invoke(equipment, new object[] { 0, 0, 0, ItemDye.None });

				LogAssert.AreEqual(40, armor.ExternalModifier,
					"An observed equipment change must not recompute another character's attributes locally.");

				string source = ProjectFiles.ReadAllText(Path.Combine(Application.dataPath,
					"FishMMO/Modules/Items/Runtime/EquipmentController.cs"));
				int start = source.IndexOf("internal void ApplyObservedSlot", StringComparison.Ordinal);
				int end = source.IndexOf("// ── Owner acknowledgements", start, StringComparison.Ordinal);
				LogAssert.IsTrue(start >= 0 && end > start, "ApplyObservedSlot must be locatable.");
				string body = source.Substring(start, end - start);
				LogAssert.IsTrue(body.Contains("SetEquippedCharacterSilently"),
					"The observer path must equip silently — Equip() runs ItemGenerator.ApplyAttributes.");
				LogAssert.IsFalse(body.Contains("Equippable.Equip(Character)"),
					"The observer path must not call the attribute-applying Equip.");
				LogAssert.IsFalse(body.Contains("DetachFromSlot(current, (byte)slot);"),
					"The observer path's detach must be silent too, or it subtracts what it never added.");
			}
			finally
			{
				foreach (UnityEngine.Object asset in assets) UnityEngine.Object.DestroyImmediate(asset);
				UnityEngine.Object.DestroyImmediate(go);
			}
		}
		/// <summary>
		/// <c>EquipmentController</c> no longer carries its own copy of the recipient collection.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The copy was line-for-line identical to <see cref="ObserverBroadcastScope"/>, which is the
		/// one place that documents why the copy is mandatory at all:
		/// <c>ServerManager.BroadcastExcept</c> calls <c>Remove</c> on the set it is handed, so
		/// passing <c>NetworkObject.Observers</c> to it does not exclude the owner for one message —
		/// it permanently drops the owner from that object's observer set.
		/// </para>
		/// <para>
		/// A second implementation of a rule that subtle is how the next one gets it wrong. The copy
		/// also never cleared its static set after a send, so it retained a connection reference per
		/// observer between equipment pushes.
		/// </para>
		/// </remarks>
		[Test]
		public void EquipmentController_DoesNotReimplementTheObserverBroadcastScope()
		{
			LogAssert.IsNull(
				typeof(EquipmentController).GetMethod("CollectObserverRecipients", Any),
				"Equipment must broadcast through ObserverBroadcastScope. A private copy of the " +
				"BroadcastExcept rule is how the owner gets dropped from an observer set.");

			LogAssert.IsNull(
				typeof(EquipmentController).GetField("observerRecipients", Any),
				"...and its scratch recipient set goes with it; the shared one clears itself after " +
				"each send, this one did not.");
		}
		/// <summary>
		/// The equipment's reconcile opens with the non-owner guard (ObserverSyncMode): with two writers a phantom item sits in
		/// one slot. The core's <c>ModeGuards_EveryReconcileConsumerConsultsObserverSyncMode</c> pins the core controllers.
		/// </summary>
		[Test]
		public void ModeGuard_TheEquipmentReconcileConsultsObserverSyncMode()
		{
			string source = ProjectFiles.ReadAllText(Path.Combine(Application.dataPath, "FishMMO/Modules/Items/Runtime/EquipmentController.cs"));
			int reconcile = source.IndexOf("public void OnReconcile(", StringComparison.Ordinal);
			LogAssert.IsTrue(reconcile >= 0, "EquipmentController must implement OnReconcile.");
			int open = source.IndexOf('{', reconcile);
			int depth = 0, end = open;
			for (int i = open; i < source.Length; i++)
			{
				if (source[i] == '{') depth++;
				else if (source[i] == '}' && --depth == 0) { end = i; break; }
			}
			string body = source.Substring(open, end - open);
			int guard = body.IndexOf("if (!base.IsOwner)", StringComparison.Ordinal);
			int restore = body.IndexOf("RestoreFromReconcile(", StringComparison.Ordinal);
			LogAssert.IsTrue(guard >= 0 && restore > guard,
				"EquipmentController.OnReconcile must open with the non-owner guard — two writers put a phantom item in one slot. " +
				"The sockets it restores from are the owner's alone, so no observer reconciles them, forwarded or not.");
		}

		/// <summary>
		/// Equipment teardown does not reverse bonuses on a peer that never applied them.
		/// </summary>
		/// <remarks>
		/// <c>Item.Destroy</c> unequips before detaching its handlers — deliberately, so a real
		/// unequip cannot orphan its modifiers — and <c>SetEquippedCharacterSilently</c> re-attaches
		/// <c>OnUnequip</c> after suppressing only the equip half. So an observer's
		/// <c>ResetState</c> ran <c>ItemGenerator.RemoveAttributes</c> for gear whose bonuses the
		/// server had already accounted for in the broadcast <c>ExternalModifier</c>.
		/// </remarks>
		[Test]
		public void EquipmentResetState_DoesNotReverseModifiersOnATrackingOnlyPeer()
		{
			string source = ProjectFiles.ReadAllText(Path.Combine(Application.dataPath,
				"FishMMO/Modules/Items/Runtime/EquipmentController.cs"));

			LogAssert.IsTrue(source.Contains("SimulatesEquipmentEffects"),
				"EquipmentController must express whether this peer applied its items' modifiers.");

			Match reset = Regex.Match(source,
				@"public override void ResetState\(bool asServer\)\s*\{(?<body>.*?)\n\t\t\}", RegexOptions.Singleline);
			LogAssert.IsTrue(reset.Success, "ResetState must be findable to check its gating.");

			string body = reset.Groups["body"].Value;
			int silent = body.IndexOf("ClearEquippedCharacterSilently", StringComparison.Ordinal);
			int clear = body.IndexOf("Clear();", StringComparison.Ordinal);

			LogAssert.IsTrue(silent >= 0,
				"ResetState must detach a non-simulating peer's items before Clear(), or Item.Destroy " +
				"raises OnUnequip and subtracts bonuses this peer never added.");
			LogAssert.IsTrue(clear > silent,
				"The silent detach must come BEFORE Clear(); afterwards the items are already destroyed " +
				"and the modifiers already gone.");
		}
		/// <summary>
		/// The attribute reconcile runs after the equipment's: equipping during reconcile runs ItemGenerator.ApplyAttributes →
		/// AddModifier, which the attribute snapshot must land on top of rather than under (the core pins the buffs' half).
		/// </summary>
		[Test]
		public void AttributeReconcile_RunsAfterEquipment()
		{
			int attributes = OrderOf<CharacterAttributeController>();
			int equipment = OrderOf<EquipmentController>();
			LogAssert.IsTrue(attributes > equipment,
				$"CharacterAttributeController.Order ({attributes}) must exceed EquipmentController.Order ({equipment}): " +
				"equipping during reconcile runs ItemGenerator.ApplyAttributes → AddModifier, which the " +
				"attribute snapshot must land on top of rather than under.");
		}

		#endregion

		#region Helpers

		private EquipmentController MakeEquipmentController(string name)
		{
			GameObject go = new GameObject(name);
			gameObjects.Add(go);
			EquipmentController controller = go.AddComponent<EquipmentController>();
			controller.OnAwake();
			controller.InitializeOnce(new MockCharacter(9));
			return controller;
		}
		/// <summary>What an observer does with one slot of the observers' layer: a present entry is applied, an absent one empties the slot.</summary>
		private static void ApplyObservedSlot(EquipmentController controller, ItemSlot slot, EquipmentObservedSlotData? data)
		{
			controller.ApplyObservedSlot((int)slot, data?.TemplateID ?? 0, data?.Seed ?? 0);
		}
		private BaseItemTemplate MakeItemTemplate(string name)
		{
			ProofItemTemplate t = ScriptableObject.CreateInstance<ProofItemTemplate>();
			t.name = name;
			t.AddToCache(t.name);
			assets.Add(t);
			return t;
		}
		/// <summary>Reads a controller's pipeline order without a live NetworkManager (an instance on a throwaway object).</summary>
		private static int OrderOf<T>() where T : MonoBehaviour, IPredictableController
		{
			GameObject go = new GameObject("OrderProbe_" + typeof(T).Name);
			try
			{
				return go.AddComponent<T>().Order;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		/// <summary>An equippable, generatable template with nothing else on it.</summary>
		private sealed class FixArmorTemplate : EquippableItemTemplate { }
		private sealed class ProofItemTemplate : BaseItemTemplate { }
		/// <summary>
		/// Counts requests for the attribute controller, which is the first thing
		/// <c>ItemGenerator.ApplyAttributes</c> does and therefore the cheapest evidence that it ran.
		/// </summary>
		private sealed class CountingCharacter : ICharacter
		{
			public int AttributeControllerLookups;

			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
			{
				if (typeof(T) == typeof(ICharacterAttributeController))
				{
					++AttributeControllerLookups;
				}
				control = null;
				return false;
			}

			public long ID { get; set; } = 1L;
			public string Name => "F2Character";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Connection Owner => null;
			public NetworkSystemObject NetworkObject => null;
			public NetworkSystem NetworkSystem => null;
			public System.Collections.Generic.HashSet<Connection> Observers { get; }
				= new System.Collections.Generic.HashSet<Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			/// <inheritdoc/>
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void Invoke(System.Collections.Generic.List<Trigger> triggers, EventData eventData) { }
		}
		private sealed class MockCharacter : ICharacter
		{
			public MockCharacter(long id = 77) => ID = id;
			public long ID { get; set; }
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
			public int Flags { get; set; }
			/// <inheritdoc/>
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour b) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour b) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}

		#endregion
	}
}
