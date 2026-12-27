using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Puts one equipment item's visual on a character body: armour bound to the body's skeleton, a weapon held on a
	/// bone. Shared by the live <see cref="EquipmentVisualController"/> and the character select preview, which
	/// dresses a body from item templates alone.
	/// </summary>
	public static class EquipmentVisualAttach
	{
		/// <summary>
		/// Shows <paramref name="prefab"/>'s skinned mesh on <paramref name="target"/>, bound to the body under
		/// <paramref name="skeletonRoot"/>. False (and <paramref name="target"/> left without a mesh) when it cannot be.
		/// </summary>
		public static bool AttachArmor(GameObject prefab, SkinnedMeshRenderer target, Transform skeletonRoot)
		{
			if (target == null || prefab == null)
			{
				return false;
			}
			SkinnedMeshRenderer src = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
			if (src == null) { Debug.LogError($"[EVC] '{prefab.name}' has no SkinnedMeshRenderer."); return false; }
			Mesh m = src.sharedMesh;
			Material[] mats = src.sharedMaterials;
			if (m == null) { Debug.LogError($"[EVC] '{prefab.name}' has no mesh."); return false; }
			if (skeletonRoot != null && src.bones != null && src.bones.Length > 0)
			{
				target.sharedMesh = m;
				target.bones = src.bones;
				if (!SkeletonBinder.BindMeshKeepParent(target, skeletonRoot))
				{
					Debug.LogError($"[EVC] Failed to bind bones for '{prefab.name}'.");
					target.sharedMesh = null;
					return false;
				}
			}
			target.sharedMesh = m;
			target.sharedMaterials = mats;
			/* Bounds are kept in the root bone's space, and a mesh put on a bare renderer brings its own, measured in the
			 * model's: with those a piece was culled while still in the picture. The prefab's own root bone and bounds. */
			Transform root = src.rootBone != null && skeletonRoot != null ? SkeletonBinder.GetBoneTransform(skeletonRoot, src.rootBone.name) : null;
			if (root != null)
			{
				target.rootBone = root;
				target.localBounds = src.localBounds;
			}
			target.enabled = true;
			return true;
		}

		/// <summary>Whether an item is held in a hand rather than worn on the body: a weapon, a shield, a light.</summary>
		public static bool IsHeld(EquippableItemTemplate item)
		{
			return item is WeaponTemplate || item.Slot == ItemSlot.Primary || item.Slot == ItemSlot.Secondary || item.Slot == ItemSlot.LightSource;
		}

		/// <summary>Whether a held item goes in the left hand. A light goes where its bearer says (<see cref="LightHand"/>).</summary>
		public static bool InLeftHand(EquippableItemTemplate item)
		{
			return item is WeaponTemplate weapon && item.Slot != ItemSlot.Secondary ? weapon.AttachBoneName == "LeftHand" : item.Slot == ItemSlot.Secondary;
		}

		/// <summary>How far a shield's face is turned from the back of the hand to ahead of the knuckles, degrees: what the closed
		/// wrist bends back (<see cref="HoldingPose"/>) and a little more, so its back runs clear of the forearm, which
		/// thickens to the elbow.</summary>
		public const float ShieldAhead = 18f;

		/// <summary>A shield's own frame in the held thing's.</summary>
		private static Quaternion ShieldTurn(HandGrip grip) => Quaternion.FromToRotation(Vector3.forward,
			grip.Back * Mathf.Cos(ShieldAhead * Mathf.Deg2Rad) + Vector3.forward * Mathf.Sin(ShieldAhead * Mathf.Deg2Rad));

		/// <summary>Puts a weapon or a shield in its own hand (<see cref="AttachHeld"/>).</summary>
		public static GameObject AttachWeapon(GameObject prefab, EquippableItemTemplate item, Transform skeletonRoot, out Mesh bakedMesh)
		{
			return AttachHeld(prefab, item, skeletonRoot, InLeftHand(item), out bakedMesh);
		}

		/// <summary>
		/// Puts <paramref name="prefab"/>'s mesh in a hand of the body under <paramref name="skeletonRoot"/>, by its grip
		/// (<see cref="HandGrip"/>), at the body's own scale, and returns that new object (null when it cannot). A shield is
		/// turned to face out past the back of the hand. A weapon with a bone of its own that is no hand hangs on that bone.
		/// A skinned one is baked into <paramref name="bakedMesh"/>, which the caller owns and must destroy with the object.
		/// </summary>
		public static GameObject AttachHeld(GameObject prefab, EquippableItemTemplate item, Transform skeletonRoot, bool left, out Mesh bakedMesh)
		{
			bakedMesh = null;
			if (prefab == null || item == null || skeletonRoot == null)
			{
				return null;
			}
			MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>();
			MeshRenderer renderer = prefab.GetComponentInChildren<MeshRenderer>();
			Mesh mesh = null;
			Material[] materials = null;
			if (filter != null && renderer != null)
			{
				mesh = filter.sharedMesh;
				materials = renderer.sharedMaterials;
			}
			else
			{
				SkinnedMeshRenderer skinned = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
				if (skinned != null)
				{
					mesh = bakedMesh = new Mesh();
					skinned.BakeMesh(mesh);
					materials = skinned.sharedMaterials;
				}
			}
			if (mesh == null)
			{
				Debug.LogError($"[EVC] '{prefab.name}' has no mesh to hold.");
				return null;
			}

			string named = item is WeaponTemplate weapon && item.Slot != ItemSlot.LightSource ? weapon.AttachBoneName : null;
			bool inHand = string.IsNullOrEmpty(named) || named == "LeftHand" || named == "RightHand";
			HandGrip grip = inHand ? HandGrip.Of(skeletonRoot.GetComponentInChildren<Animator>(), left) : null;
			Transform bone = grip != null ? grip.Hand : SkeletonBinder.GetBoneTransform(skeletonRoot, inHand ? (left ? "LeftHand" : "RightHand") : named);
			if (bone == null)
			{
				Debug.LogError($"[EVC] No {(inHand ? "hand" : named)} to hold '{item.Name}' by.");
				return null;
			}
			GameObject go = new GameObject($"Held_{item.Name}");
			go.transform.SetParent(bone, false);
			BaseCharacter.ApplyVisualLayer(go);
			if (grip != null)
			{
				bool strapped = item.Slot == ItemSlot.Secondary && !(item is WeaponTemplate);
				go.transform.localPosition = grip.Point;
				go.transform.localRotation = strapped ? grip.Turn * ShieldTurn(grip) : grip.Turn;
				// Metres in the hand of a figure at its own scale, whatever scale its bones were exported at.
				go.transform.localScale = Vector3.one * (skeletonRoot.lossyScale.y / Mathf.Max(1e-5f, bone.lossyScale.y));
			}
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			go.AddComponent<MeshRenderer>().sharedMaterials = materials;
			return go;
		}
	}
}
