using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FishMMO.Shared
{
	/// <summary>
	/// Manages visual equipment rendering on a character.
	/// Pre-allocates renderers per slot, loads equipment prefabs via Addressables,
	/// extracts meshes and materials, binds skinned meshes to the character skeleton,
	/// and coordinates body region hiding with <see cref="IBodyVisibilityManager"/>.
	///
	/// All rendering operations are client-only, guarded with #if !UNITY_SERVER.
	/// Public API and interface implementations exist unconditionally for server compilation.
	/// </summary>
	public class EquipmentVisualController : CharacterPart, IEquipmentVisualController, IModelReadyHandler
	{
		/// <summary>Templates already reported as having no model, so each is logged once a session.</summary>
		private static readonly HashSet<int> templatesWithoutModel = new HashSet<int>();

		private class SlotRenderer
		{
			/// <summary>The root GameObject for this slot's equipment visuals.</summary>
			public GameObject GameObject;
			/// <summary>The SkinnedMeshRenderer for armor-type equipment items.</summary>
			public SkinnedMeshRenderer SkinnedRenderer;
			/// <summary>The MeshRenderer for weapon-type equipment items.</summary>
			public MeshRenderer MeshRenderer;
			/// <summary>The MeshFilter for weapon-type equipment items.</summary>
			public MeshFilter MeshFilter;
			/// <summary>The equipment slot this renderer is assigned to.</summary>
			public ItemSlot Slot;
			/// <summary>True if this slot has an active equipment visual.</summary>
			public bool IsActive;
			/// <summary>The Addressables async operation handle for the loaded equipment prefab.</summary>
			public AsyncOperationHandle<GameObject> PrefabHandle;
			/// <summary>
			/// A mesh baked from a skinned weapon prefab, owned by this slot. A runtime Mesh is
			/// not freed with the GameObject that displays it, so it is destroyed on release.
			/// </summary>
			public Mesh BakedMesh;
			/// <summary>The instantiated weapon GameObject, if this slot holds a weapon.</summary>
			public GameObject WeaponInstance;
			/// <summary>Whether <see cref="WeaponInstance"/> is in the left hand.</summary>
			public bool InLeftHand;
			/// <summary>The shapes the item worn here gives the body, taken off again with it.</summary>
			public BlendShapeProfile WornShapes;
			/// <summary>The item drawn, or being loaded, here; null for none.</summary>
			public Item Item;
			/// <summary>Incrementing generation counter to reject stale async load completions.</summary>
			public int EquipGeneration;
		}

		private SlotRenderer[] slotRenderers;
		private Transform equipmentRoot;
		private IEquipmentController equipmentController;
		/// <summary>The items the character is seen in instead of its equipment; null where it has none (an NPC).</summary>
		private IAppearanceController appearanceItems;
		/// <summary>Where the gear of a character without an equipment controller comes from (an NPC that wears some).</summary>
		private IWearsGear wearer;
		private IBodyVisibilityManager bodyVisibilityManager;
		private ICharacterAppearanceManager appearanceManager;
		private Transform skeletonRoot;
		private int slotCount;
		private bool modelReady;
		private CharacterAnimationController animationController;

		// ── Overrides from CharacterBehaviour (must exist unconditionally) ──

		/// <summary>Initializes the equipment system: creates EquipmentRoot, pre-allocates renderers, subscribes to equip events.</summary>
		/// <remarks>
		/// From here and not from <see cref="CharacterPart.OnStartCharacter"/>, which only the player's own character runs:
		/// started there, nobody else's equipment was ever drawn.
		/// </remarks>
		public override void OnStartClient()
		{
			base.OnStartClient();
#if !UNITY_SERVER
			if (Character == null) return;

			Character.TryGet(out equipmentController);
			Character.TryGet(out appearanceItems);
			Character.TryGet(out bodyVisibilityManager);
			Character.TryGet(out ICharacterAppearanceManager ami);
			appearanceManager = ami;

			Transform meshRoot = Character.MeshRoot;
			// Fall back to KCC MeshRoot when the serialized MeshRoot is null
			// (e.g. race model not yet bound or prefab missing the reference).
			if (meshRoot == null && Character is IPlayerCharacter pc && pc.CharacterController != null)
				meshRoot = pc.CharacterController.MeshRoot;
			if (meshRoot == null)
			{
				Debug.LogWarning($"[EquipmentVisualController] MeshRoot is null for {Character.GameObject.name}. Appearance will be retried.");
				return;
			}

			GameObject rootGO = new GameObject("EquipmentRoot");
			rootGO.transform.SetParent(meshRoot, false);
			/* Every mesh this controller builds hangs off here and is drawn as part of the
			 * character, so it belongs on the same layer the body models do. A new GameObject
			 * starts on Default regardless of its parent, hence the explicit assignment —
			 * otherwise armor fills would be missing from the equipment preview, which culls to
			 * the character visual layer alone. */
			BaseCharacter.ApplyVisualLayer(rootGO);
			equipmentRoot = rootGO.transform;

			slotCount = System.Enum.GetNames(typeof(ItemSlot)).Length;
			slotRenderers = new SlotRenderer[slotCount];
			for (int i = 0; i < slotCount; i++)
				CreateSlotRenderer((ItemSlot)i);

			if (equipmentController != null)
			{
				equipmentController.OnItemEquipped += OnItemEquipped;
				equipmentController.OnItemUnequipped += OnItemUnequipped;
				equipmentController.OnLightChanged += OnLightChanged;
				equipmentController.OnItemDyed += OnItemDyed;
			}
			else if (Character is IWearsGear gear)
			{
				wearer = gear;
				wearer.OnGearWorn += OnItemEquipped;
				wearer.OnGearTakenOff += OnItemUnequipped;
				wearer.OnGearDyed += OnItemDyed;
			}
			if (appearanceItems != null)
			{
				appearanceItems.OnSlotUpdated += OnAppearanceChanged;
			}

			TryGetComponent(out animationController);
			if (TryRefreshModelState())
			{
				// A model that was ready first has already said so, to nobody.
				RefreshAllEquipment();
			}
#endif
		}

		/// <summary>Unsubscribes from equipment events and releases all slot renderers.</summary>
		public override void OnStopClient()
		{
#if !UNITY_SERVER
			TearDownVisuals();
#endif
			base.OnStopClient();
		}

		/// <summary>Destroys the equipment root GameObject and clears the skeleton bone cache.</summary>
		public override void OnDestroying()
		{
#if !UNITY_SERVER
			TearDownVisuals();
#endif
			base.OnDestroying();
		}

		/// <summary>
		/// Releases every equipment visual before the object returns to the pool.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Neither existing teardown covers a pooled despawn.</b> <see cref="OnDestroying"/> is
		/// the destroy path, which a pooled object never takes, and
		/// <see cref="OnStopClient"/> is a client's stop, not the pool's — so an object recycled for a
		/// different character could keep the previous one's loaded prefabs. Each of those holds an Addressables handle and, for
		/// weapons, an instantiated GameObject parented under a mesh root that is about to be
		/// destroyed: a leak that grows by one handle per equipped slot per reuse and never
		/// returns.
		/// </para>
		/// <para>
		/// The generation counter is bumped as part of releasing. An equip whose Addressables
		/// load is still in flight completes into a callback that tests
		/// <c>EquipGeneration</c> to reject stale results, and without a bump here that test
		/// passes — so a load started by the previous occupant would attach its mesh to the next
		/// one, arriving out of nowhere some frames after the new character spawned.
		/// </para>
		/// </remarks>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

#if !UNITY_SERVER
			TearDownVisuals();
#endif
		}

		// ── IModelReadyHandler (must exist unconditionally) ──

		/// <summary>Called when the character model finishes loading. Re-discovers skeleton and refreshes equipment.</summary>
		public void OnModelReady()
		{
#if !UNITY_SERVER
			if (!TryRefreshModelState()) return;
			RefreshAllEquipment();
#endif
		}

		// ── IEquipmentVisualController (must exist unconditionally) ──

		/// <summary>Re-equips all items from the current equipment state. Used after model load or spawn.</summary>
		public void RefreshAllEquipment()
		{
#if !UNITY_SERVER
			if (!modelReady) return;
			for (int i = 0; i < slotCount; i++)
			{
				if (TryGetDrawn((ItemSlot)i, out Item item))
					EquipItemVisual(item, (ItemSlot)i);
			}
#endif
		}

		// ── Private helpers (client-only, all rendering APIs) ──

#if !UNITY_SERVER
		private bool TryGetWorn(ItemSlot slot, out Item item)
		{
			item = null;
			return equipmentController != null ? equipmentController.TryGetItem((int)slot, out item) : wearer != null && wearer.TryGetSeenGear(slot, out item);
		}

		/// <summary>The appearance item in a slot, seen in place of whatever is equipped there.</summary>
		private bool TryGetAppearance(ItemSlot slot, out Item item)
		{
			item = null;
			return appearanceItems != null && appearanceItems.TryGetItem((int)slot, out item) && item != null;
		}

		/// <summary>
		/// What is seen in a slot: its appearance item, or else what is worn there. A light is seen only while a real one is
		/// worn, whatever it is made to look like.
		/// </summary>
		private bool TryGetDrawn(ItemSlot slot, out Item item)
		{
			if (slot == ItemSlot.LightSource && (!TryGetWorn(slot, out Item real) || real == null))
			{
				item = null;
				return false;
			}
			return TryGetAppearance(slot, out item) || (TryGetWorn(slot, out item) && item != null);
		}

		private bool TryRefreshModelState()
		{
			/* The old skeleton's bone cache is keyed by that root's instance ID, and the only
			 * other eviction is TearDownVisuals, which clears whichever root is held at the time.
			 * A race model reloaded on a live character (OnModelReady fires per instantiation)
			 * replaced this field without clearing the outgoing root, leaving one orphaned bone
			 * map of destroyed Transforms in the static cache per reload, for the session. */
			Transform previousRoot = skeletonRoot;
			/* The model on now: one being replaced is switched off, and not found. BodyVisibilityManager's is the fallback
			 * because it hears of a new model by the same call as this, before or after it. */
			skeletonRoot = null;
			if (Character?.MeshRoot != null)
			{
				Animator animator = Character.MeshRoot.GetComponentInChildren<Animator>();
				if (animator != null) skeletonRoot = animator.transform;
			}
			if (skeletonRoot == null) skeletonRoot = bodyVisibilityManager?.SkeletonRoot;
			if (previousRoot != null && previousRoot != skeletonRoot)
			{
				SkeletonBinder.ClearBoneCache(previousRoot);
			}
			modelReady = skeletonRoot != null;
			return modelReady;
		}

		private void CreateSlotRenderer(ItemSlot slot)
		{
			int index = (int)slot;
			GameObject go = new GameObject($"Equipment_{slot}");
			go.transform.SetParent(equipmentRoot, false);
			BaseCharacter.ApplyVisualLayer(go);
			go.SetActive(false);
			SlotRenderer r = new SlotRenderer { GameObject = go, Slot = slot };
			SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
			smr.enabled = false;
			r.SkinnedRenderer = smr;
			slotRenderers[index] = r;
		}

		private void OnItemEquipped(Item item, ItemSlot slot)
		{
			if (!TryGetAppearance(slot, out Item seen))
			{
				EquipItemVisual(item, slot);
			}
			else if (slot == ItemSlot.LightSource)
			{
				EquipItemVisual(seen, slot);
			}
		}

		private void OnItemUnequipped(Item item, ItemSlot slot)
		{
			// Under an appearance item nothing changes to look at, but a light goes with the real one.
			if (slot == ItemSlot.LightSource || !TryGetAppearance(slot, out _))
			{
				UnequipItemVisual(slot);
			}
		}

		/// <summary>An item changed colour where it is.</summary>
		private void OnItemDyed(Item item, ItemSlot slot)
		{
			int i = (int)slot;
			if (slotRenderers != null && i >= 0 && i < slotRenderers.Length && slotRenderers[i] != null && slotRenderers[i].IsActive && slotRenderers[i].Item == item)
			{
				ShowDye(slotRenderers[i]);
			}
		}

		/// <summary>An appearance slot was filled, emptied, or its item dyed.</summary>
		private void OnAppearanceChanged(IItemContainer container, Item item, int index)
		{
			if (slotRenderers == null || index < 0 || index >= slotRenderers.Length)
			{
				return;
			}
			ItemSlot slot = (ItemSlot)index;
			if (!TryGetDrawn(slot, out Item drawn))
			{
				UnequipItemVisual(slot);
			}
			else if (slotRenderers[index].IsActive && slotRenderers[index].Item == drawn)
			{
				ShowDye(slotRenderers[index]);
			}
			else
			{
				UnequipItemVisual(slot);
				EquipItemVisual(drawn, slot);
			}
		}

		/// <summary>Draws a slot in its item's dye, or in its own colours.</summary>
		private static void ShowDye(SlotRenderer renderer)
		{
			DyedGear.Show(renderer.WeaponInstance != null ? renderer.MeshRenderer : (Renderer)renderer.SkinnedRenderer, renderer.Item != null ? renderer.Item.Dye : ItemDye.None);
		}

		/// <summary>The light was lit, put away, or changed hands: put it where it is now.</summary>
		private void OnLightChanged()
		{
			UnequipItemVisual(ItemSlot.LightSource);
			if (TryGetDrawn(ItemSlot.LightSource, out Item item))
			{
				EquipItemVisual(item, ItemSlot.LightSource);
			}
		}

		/// <summary>
		/// Closes the hands on what is in them. A burning light has its hand to itself: the sword or shield of that hand is
		/// not drawn while it is lit.
		/// </summary>
		private void RefreshHands()
		{
			if (slotRenderers == null)
			{
				return;
			}
			HandHold left = HandHold.Free, right = HandHold.Free;
			GameObject torch = slotRenderers[(int)ItemSlot.LightSource]?.WeaponInstance;
			if (torch != null)
			{
				if (heldLightLeft) left = HandHold.Raised;
				else right = HandHold.Raised;
			}
			for (int i = 0; i < slotRenderers.Length; i++)
			{
				GameObject held = slotRenderers[i]?.WeaponInstance;
				if (held == null || held == torch)
				{
					continue;
				}
				bool inLeft = slotRenderers[i].InLeftHand;
				bool shown = (inLeft ? left : right) != HandHold.Raised;
				held.SetActive(shown);
				if (shown)
				{
					if (inLeft) left = HandHold.Closed;
					else right = HandHold.Closed;
				}
			}
			if (animationController != null)
			{
				animationController.SetHolding(left, right);
			}
		}

		/// <summary>Whether the light drawn now is in the left hand.</summary>
		private bool heldLightLeft;

		private void EquipItemVisual(Item item, ItemSlot slot)
		{
			if (item?.Template == null || !modelReady) return;
			EquippableItemTemplate template = item.Template as EquippableItemTemplate;
			if (template == null) return;

			int index = (int)slot;
			if (index < 0 || index >= slotRenderers.Length) return;
			// Put away, a light is not on the body at all.
			if (slot == ItemSlot.LightSource && (equipmentController == null || equipmentController.Light == LightHand.Away)) return;

			AssetReference assetRef = SelectEquipmentMesh(template, item)
				?? template.MeshReference;

			/* RuntimeKeyIsValid as well as null. A template that simply has no model assigned
			 * still serializes an AssetReference — an object with an empty m_AssetGUID — so it
			 * passes a null check and then throws InvalidKeyException out of LoadAssetAsync
			 * ("No MergeMode is set to merge the multiple keys requested. Keys=", with nothing
			 * after the equals because the key is empty). That surfaces as an unhandled
			 * exception in the player's console on equipping an ordinary item, rather than as
			 * the "no mesh configured" case this warning already exists to describe. */
			if (assetRef == null || !assetRef.RuntimeKeyIsValid())
			{
				/* Not a fault: an item without a model leaves the slot's body showing. Said once per
				 * template, without a stack, since every character who equips it would repeat it. */
				if (templatesWithoutModel.Add(template.ID))
				{
					Log.Debug("EquipmentVisualController", $"'{item.Name}' has no model for slot {slot}; the slot shows the body.");
				}
				return;
			}

			SlotRenderer renderer = slotRenderers[index];
			if (renderer == null) return;

			bodyVisibilityManager?.ShowRegionsForSlot(slot);
			ReleaseSlotRenderer(renderer);
			int equipGen = ++renderer.EquipGeneration;
			renderer.Item = item;

			BodyRegion[] hiddenRegions = template.HiddenRegions;
			bool isHeld = EquipmentVisualAttach.IsHeld(template);

			/* Loaded by key, not through the AssetReference instance. An AssetReference holds ONE
			 * operation: its LoadAssetAsync logs "already been loaded", returns an invalid handle,
			 * and subscribing to that handle throws — so the second character to wear the same
			 * template while the first's load was alive lost its visual, and the template's own
			 * OnLoad (which loads MeshReference itself) made that the FIRST attempt for any item
			 * that falls back to MeshReference. Loading by key gives every equip its own refcounted
			 * handle, which is what ReleaseSlotRenderer already releases. */
			Addressables.LoadAssetAsync<GameObject>(assetRef.RuntimeKey).Completed += (handle) =>
			{
				/* A superseded load still holds an Addressables reference, and nothing else will
				 * ever release it: ReleaseSlotRenderer only knows about the handle that WON. This
				 * path is no longer rare — a predicted equip is restored and re-applied by every
				 * reconcile that predates it, so several loads for one socket can be in flight and
				 * all but the last are superseded. Release here or the refcount only ever climbs. */
				if (renderer.EquipGeneration != equipGen)
				{
					Addressables.Release(handle);
					return;
				}
				if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
				{
					Debug.LogError($"[EquipmentVisualController] Failed to load asset for '{item.Name}'.");
					Addressables.Release(handle);
					return;
				}
				GameObject prefab = handle.Result;

				if (isHeld)
					AttachHeldVisual(prefab, template, renderer);
				else
					AttachArmorVisual(prefab, template, renderer);

				renderer.PrefabHandle = handle;
				ShowDye(renderer);

				if (hiddenRegions != null && hiddenRegions.Length > 0)
					bodyVisibilityManager?.HideRegions(hiddenRegions, slot);

				if (renderer.SkinnedRenderer != null && appearanceManager != null)
				{
					appearanceManager.SyncBlendShapesToEquipment(renderer.SkinnedRenderer);
					appearanceManager.RegisterEquipmentRenderer(renderer.SkinnedRenderer);
				}
				renderer.WornShapes = template.WornShapes;
				SetWornShapes(renderer.WornShapes, true);
				renderer.IsActive = true;
				RefreshHands();
			};
		}

		/// <summary>Gives the body the shapes an item asks of it, or takes them off.</summary>
		private void SetWornShapes(BlendShapeProfile shapes, bool worn)
		{
			if (shapes?.Entries == null || appearanceManager == null) return;
			for (int i = 0; i < shapes.Entries.Length; i++)
			{
				if (!string.IsNullOrEmpty(shapes.Entries[i].Name))
					appearanceManager.SetBlendShape(shapes.Entries[i].Name, worn ? shapes.Entries[i].Value : 0f);
			}
		}

		private static AssetReference SelectEquipmentMesh(EquippableItemTemplate template, Item item)
		{
			if (template.EquipmentMeshes == null || template.EquipmentMeshes.Count == 0) return null;
			if (template.EquipmentMeshes.Count == 1) return template.GetEquipmentMesh(0);

			if (template.ModelPools != null && template.ModelPools.Length > 0 && item.IsGenerated)
			{
				int pi = (int)(item.Generator.Seed % (uint)template.ModelPools.Length);
				return template.GetEquipmentMesh(template.ModelPools[pi] % template.EquipmentMeshes.Count);
			}

			int idx = item.IsGenerated ? (int)(item.Generator.Seed % (uint)template.EquipmentMeshes.Count) : 0;
			return template.GetEquipmentMesh(idx);
		}

		private void AttachArmorVisual(GameObject prefab, EquippableItemTemplate template, SlotRenderer renderer)
		{
			if (renderer.SkinnedRenderer == null) return;
			if (EquipmentVisualAttach.AttachArmor(prefab, renderer.SkinnedRenderer, skeletonRoot))
			{
				renderer.GameObject.SetActive(true);
			}
		}

		private void AttachHeldVisual(GameObject prefab, EquippableItemTemplate template, SlotRenderer renderer)
		{
			// The light given is the real one's, whatever it is made to look like.
			LightSourceTemplate light = renderer.Slot == ItemSlot.LightSource && TryGetWorn(ItemSlot.LightSource, out Item real) ? real?.Template as LightSourceTemplate : null;
			renderer.InLeftHand = light != null ? equipmentController != null && equipmentController.Light == LightHand.Left : EquipmentVisualAttach.InLeftHand(template);
			GameObject weapon = EquipmentVisualAttach.AttachHeld(prefab, template, skeletonRoot, renderer.InLeftHand, out Mesh baked);
			// Owned by the slot so ReleaseSlotRenderer can destroy it; nothing else frees a runtime Mesh.
			renderer.BakedMesh = baked;
			if (weapon == null) return;
			renderer.WeaponInstance = weapon;
			renderer.MeshRenderer = weapon.GetComponent<MeshRenderer>();
			renderer.MeshFilter = weapon.GetComponent<MeshFilter>();
			renderer.GameObject.SetActive(true);
			if (light != null)
			{
				heldLightLeft = renderer.InLeftHand;
				Transform meshRoot = Character.MeshRoot;
				HeldLight.Attach(weapon, light, animationController, meshRoot != null && meshRoot.parent != null ? meshRoot.parent : Character.Transform, base.IsOwner, template as LightSourceTemplate);
			}
		}

		private void UnequipItemVisual(ItemSlot slot)
		{
			int i = (int)slot;
			// slotRenderers is null before the first OnStartClient and again after
			// TearDownVisuals, and unlike EquipItemVisual there is no modelReady test above to
			// have caught it.
			if (slotRenderers == null || i < 0 || i >= slotRenderers.Length || slotRenderers[i] == null) return;
			SlotRenderer r = slotRenderers[i];
			// A load still on its way for what was just taken off must not put it on again.
			++r.EquipGeneration;
			bodyVisibilityManager?.ShowRegionsForSlot(slot);
			if (r.SkinnedRenderer != null && appearanceManager != null)
				appearanceManager.UnregisterEquipmentRenderer(r.SkinnedRenderer);
			ReleaseSlotRenderer(r);
			RefreshHands();
		}

		/// <summary>
		/// Releases every slot renderer, drops the equipment root and the discovered skeleton,
		/// and detaches from the equipment controller. Shared by the pool, stop and destroy
		/// paths.
		/// </summary>
		private void TearDownVisuals()
		{
			if (equipmentController != null)
			{
				equipmentController.OnItemEquipped -= OnItemEquipped;
				equipmentController.OnItemUnequipped -= OnItemUnequipped;
				equipmentController.OnLightChanged -= OnLightChanged;
				equipmentController.OnItemDyed -= OnItemDyed;
			}
			if (appearanceItems != null)
			{
				appearanceItems.OnSlotUpdated -= OnAppearanceChanged;
				appearanceItems = null;
			}
			if (wearer != null)
			{
				wearer.OnGearWorn -= OnItemEquipped;
				wearer.OnGearTakenOff -= OnItemUnequipped;
				wearer.OnGearDyed -= OnItemDyed;
				wearer = null;
			}
			if (slotRenderers != null)
			{
				for (int i = 0; i < slotRenderers.Length; i++)
				{
					SlotRenderer renderer = slotRenderers[i];
					if (renderer == null)
					{
						continue;
					}
					// Invalidate in-flight loads before releasing what they would attach to.
					++renderer.EquipGeneration;
					ReleaseSlotRenderer(renderer);
				}
				slotRenderers = null;
			}
			if (skeletonRoot != null)
			{
				SkeletonBinder.ClearBoneCache(skeletonRoot);
				skeletonRoot = null;
			}
			if (equipmentRoot != null)
			{
				Destroy(equipmentRoot.gameObject);
				equipmentRoot = null;
			}

			/* Rediscovered by OnStartClient on the next spawn. Held references to sibling
			 * behaviours are harmless in themselves, but modelReady must not stay true across a
			 * despawn: RefreshAllEquipment reads it as "the skeleton is live". */
			equipmentController = null;
			bodyVisibilityManager = null;
			appearanceManager = null;
			if (animationController != null)
			{
				animationController.SetHolding(HandHold.Free, HandHold.Free);
				animationController = null;
			}
			modelReady = false;
			slotCount = 0;
		}

		private void ReleaseSlotRenderer(SlotRenderer renderer)
		{
			if (renderer == null) return;
			SetWornShapes(renderer.WornShapes, false);
			renderer.WornShapes = null;
			renderer.Item = null;
			if (renderer.SkinnedRenderer != null)
			{
				renderer.SkinnedRenderer.sharedMesh = null;
				// Renderer.materials requires an array — assigning null throws
				// ArgumentNullException out of Renderer.SetMaterialArray, which aborts the
				// rest of this cleanup (and whatever despawn/disconnect path invoked it)
				// partway through. An empty array is the supported way to clear materials.
				renderer.SkinnedRenderer.materials = System.Array.Empty<Material>();
				renderer.SkinnedRenderer.enabled = false;
			}
			if (renderer.WeaponInstance != null)
			{
				if (Application.isPlaying) Destroy(renderer.WeaponInstance);
				else DestroyImmediate(renderer.WeaponInstance);
				renderer.WeaponInstance = null;
				renderer.MeshRenderer = null;
				renderer.MeshFilter = null;
			}
			if (renderer.BakedMesh != null)
			{
				/* Destroying the weapon GameObject above does not free this: a Mesh created with
				 * new Mesh() is its own native object and lived on after every re-equip and every
				 * pooled despawn — one baked weapon mesh leaked per equip of a skinned weapon. */
				if (Application.isPlaying) Destroy(renderer.BakedMesh);
				else DestroyImmediate(renderer.BakedMesh);
				renderer.BakedMesh = null;
			}
			if (renderer.PrefabHandle.IsValid())
			{
				Addressables.Release(renderer.PrefabHandle);
				renderer.PrefabHandle = default;
			}
			if (renderer.GameObject != null) renderer.GameObject.SetActive(false);
			renderer.IsActive = false;
		}
#endif
	}
}
