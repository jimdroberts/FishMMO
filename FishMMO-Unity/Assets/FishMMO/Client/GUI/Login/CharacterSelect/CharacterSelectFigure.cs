using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FishMMO.Client
{
	/// <summary>
	/// One character standing on the character select screen: its race's chosen model, idling, dressed in what it is
	/// wearing (<see cref="CharacterDetails.EquippedItems"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Display only: the body is the race's model prefab, never the networked character, so nothing on it simulates or
	/// talks to a server. It is animated by a <see cref="CharacterBody"/> as a character in the world is (the models carry
	/// no animator controller, so one without a body stands in its bind pose, arms out). Equipment goes on through
	/// <see cref="EquipmentVisualAttach"/>, the same steps the live <see cref="EquipmentVisualController"/> uses, with each
	/// item's first model (the screen has templates, not the rolled items that pick among a template's models).
	/// </para>
	/// <para>
	/// The model arrives when it has loaded, but is only put in the scene by <see cref="Build"/>, so the stand can build one
	/// a frame rather than a whole account's in the frame their shared model arrives.
	/// </para>
	/// </remarks>
	internal sealed class CharacterSelectFigure
	{
		/// <summary>The height taken for a figure whose model has not arrived.</summary>
		private const float DefaultHeight = 1.75f;

		/// <summary>
		/// The grass each figure presses down, as the radius of a body standing there: a patch under it, and one towards the
		/// viewer, where knee-high grass would hide its legs.
		/// </summary>
		private const float TrampleRadius = 1.2f, TrampleAhead = 1.7f, TrampleAheadRadius = 1.5f;

		/// <summary>How far apart in the idle two neighbours are, seconds, so a row of one race does not breathe as one.</summary>
		private const float IdleStagger = 1.37f;

		private readonly int index;
		private readonly List<AsyncOperationHandle<GameObject>> equipmentHandles = new List<AsyncOperationHandle<GameObject>>();
		private readonly List<Object> owned = new List<Object>();
		private GameObject prefab;
		private GameObject model;
		private Transform skeletonRoot;
		private readonly Transform ahead;
		private CharacterBody body;
		private CharacterGender gender;
		private int hiddenRegions;
		private bool disposed;
		private bool failed;
		private int equipmentLoading;

		/// <summary>The character this stands for.</summary>
		public CharacterDetails Details { get; private set; }

		/// <summary>Where it stands: feet on the ground, facing the viewer.</summary>
		public Transform Root { get; }

		/// <summary>Its height, metres.</summary>
		public float Height => body != null && body.RestHeight > 0.1f ? body.RestHeight : DefaultHeight;

		/// <summary>Its model has loaded and waits for <see cref="Build"/>.</summary>
		public bool ReadyToBuild => prefab != null && model == null && !disposed;

		/// <summary>Its model is in the scene, wearing what it wears, or never will be.</summary>
		public bool Settled => failed || (model != null && equipmentLoading == 0);

		/// <summary>Raised when its renderers change: the model built, a piece of equipment put on.</summary>
		public event System.Action<CharacterSelectFigure> Changed;

		public CharacterSelectFigure(CharacterDetails details, int index, Transform parent)
		{
			Details = details;
			this.index = index;
			var root = new GameObject($"Character: {details.CharacterName}");
			Root = root.transform;
			Root.SetParent(parent, false);
			ahead = new GameObject("Trodden grass").transform;
			ahead.SetParent(Root, false);
			ahead.localPosition = Vector3.forward * TrampleAhead;
			TrailBodies.Add(Root, TrampleRadius);
			TrailBodies.Add(ahead, TrampleAheadRadius);
			Load();
		}

		/// <summary>
		/// Whether this figure already looks as <paramref name="details"/> describes, so a list that says the same again
		/// keeps it standing.
		/// </summary>
		public bool Shows(CharacterDetails details)
		{
			return details != null && Details.CharacterName == details.CharacterName &&
				Details.RaceTemplateID == details.RaceTemplateID && Details.Gender == details.Gender && Details.ModelIndex == details.ModelIndex &&
				SameEquipment(Details.EquippedItems, details.EquippedItems);
		}

		/// <summary>Takes a newer description of the same character (see <see cref="Shows"/>).</summary>
		public void Adopt(CharacterDetails details)
		{
			Details = details;
		}

		private static bool SameEquipment(List<EquippedItemEntry> a, List<EquippedItemEntry> b)
		{
			int count = a?.Count ?? 0;
			if (count != (b?.Count ?? 0))
			{
				return false;
			}
			for (int i = 0; i < count; i++)
			{
				if (a[i].Slot != b[i].Slot || a[i].TemplateID != b[i].TemplateID)
				{
					return false;
				}
			}
			return true;
		}

		private void Load()
		{
			RaceTemplate race = RaceTemplate.Get<RaceTemplate>(Details.RaceTemplateID);
			AssetReference reference = race != null ? race.GetModelReference(Details.Gender, Details.ModelIndex) : null;
			if (reference == null || !reference.RuntimeKeyIsValid())
			{
				Debug.LogWarning($"[Character select] No model for '{Details.CharacterName}' (race {Details.RaceTemplateID}, {Details.Gender}, model {Details.ModelIndex}).");
				failed = true;
				return;
			}
			AddressableLoadProcessor.LoadPrefabAsync(reference, loaded =>
			{
				prefab = loaded;
				failed = loaded == null;
			});
		}

		/// <summary>Puts the loaded model in the scene, animates it and starts dressing it.</summary>
		public void Build()
		{
			if (!ReadyToBuild || Root == null)
			{
				return;
			}
			model = Object.Instantiate(prefab, Root.position, Root.rotation, Root);
			CharacterModel character = model.GetComponentInChildren<CharacterModel>();
			Animator animator = character != null ? character.GetComponent<Animator>() : model.GetComponentInChildren<Animator>();
			skeletonRoot = animator != null ? animator.transform : model.transform;
			gender = character != null ? character.Gender : CharacterGender.Unspecified;
			if (animator != null && character != null)
			{
				animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
				body = CharacterBody.Create(animator, character.Animations, Details.CharacterName);
				body?.SetIdleTime(index * IdleStagger);
			}
			Dress();
			Changed?.Invoke(this);
		}

		/// <summary>Before the animation is evaluated: stands it, still, on the ground.</summary>
		public void Pose(float deltaTime)
		{
			if (body == null)
			{
				return;
			}
			var motion = new CharacterMotion { Grounded = true, StillWater = float.NaN };
			body.Pose(in motion, deltaTime);
		}

		/// <summary>After the animation has posed it: sets its feet on the ground under them.</summary>
		public void Place(float deltaTime)
		{
			body?.Place(deltaTime);
		}

		private void Dress()
		{
			if (Details.EquippedItems == null)
			{
				return;   // not sent (an older server): the body as it comes
			}
			foreach (EquippedItemEntry entry in Details.EquippedItems)
			{
				EquippableItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(entry.TemplateID) as EquippableItemTemplate;
				if (template == null)
				{
					continue;
				}
				AssetReference mesh = template.GetEquipmentMesh(gender, 0) ?? template.MeshReference;
				if (mesh == null || !mesh.RuntimeKeyIsValid())
				{
					continue;
				}
				ItemSlot slot = entry.Slot;
				equipmentLoading++;
				Addressables.LoadAssetAsync<GameObject>(mesh.RuntimeKey).Completed += handle => Wear(template, slot, handle);
			}
		}

		private void Wear(EquippableItemTemplate template, ItemSlot slot, AsyncOperationHandle<GameObject> handle)
		{
			equipmentLoading--;
			if (disposed || model == null)
			{
				Addressables.Release(handle);
				return;
			}
			equipmentHandles.Add(handle);
			if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
			{
				return;
			}
			if (template is WeaponTemplate weapon)
			{
				GameObject held = EquipmentVisualAttach.AttachWeapon(handle.Result, weapon, skeletonRoot, out Mesh baked);
				if (baked != null)
				{
					owned.Add(baked);
				}
				if (held != null)
				{
					owned.Add(held);
				}
			}
			else
			{
				var worn = new GameObject($"Equipment_{slot}");
				worn.transform.SetParent(model.transform, false);
				SkinnedMeshRenderer renderer = worn.AddComponent<SkinnedMeshRenderer>();
				BaseCharacter.ApplyVisualLayer(worn);
				if (EquipmentVisualAttach.AttachArmor(handle.Result, renderer, skeletonRoot))
				{
					Cover(template);
				}
				else
				{
					Object.Destroy(worn);
				}
			}
			Changed?.Invoke(this);
		}

		/// <summary>Leaves out the skin an item covers, and gives the body the shapes it asks for, as the live character's does.</summary>
		private void Cover(EquippableItemTemplate template)
		{
			if (template.HiddenRegions != null)
			{
				foreach (BodyRegion region in template.HiddenRegions)
				{
					hiddenRegions |= BodyRegionMesh.Bit(region);
				}
				foreach (BodyRegionMesh mesh in model.GetComponentsInChildren<BodyRegionMesh>())
				{
					mesh.SetHidden(hiddenRegions);
				}
			}
			if (template.WornShapes?.Entries == null)
			{
				return;
			}
			foreach (SkinnedMeshRenderer part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
			{
				foreach (BlendShapeEntry shape in template.WornShapes.Entries)
				{
					int at = part.sharedMesh != null ? part.sharedMesh.GetBlendShapeIndex(shape.Name) : -1;
					if (at >= 0)
					{
						part.SetBlendShapeWeight(at, shape.Value);
					}
				}
			}
		}

		/// <summary>Takes it out of the scene and lets go of what it loaded.</summary>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			Changed = null;
			body?.Dispose();
			body = null;
			if (Root != null)
			{
				TrailBodies.Remove(Root);
				TrailBodies.Remove(ahead);
				Object.Destroy(Root.gameObject);
			}
			model = null;
			prefab = null;
			skeletonRoot = null;
			foreach (Object o in owned)
			{
				if (o != null)
				{
					Object.Destroy(o);
				}
			}
			owned.Clear();
			foreach (AsyncOperationHandle<GameObject> handle in equipmentHandles)
			{
				if (handle.IsValid())
				{
					Addressables.Release(handle);
				}
			}
			equipmentHandles.Clear();
		}
	}
}
