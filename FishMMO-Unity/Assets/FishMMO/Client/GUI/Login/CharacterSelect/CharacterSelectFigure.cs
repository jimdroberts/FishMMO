using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using FishMMO.Shared.Weather;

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
		private CharacterModel character;
		private readonly Transform ahead;
		private CharacterBody body;
		/// <summary>What it wears, once each has loaded, and the slots not shown (<see cref="ShowPieces"/>).</summary>
		private readonly List<(ItemSlot Slot, EquippableItemTemplate Template, GameObject Worn)> pieces = new List<(ItemSlot, EquippableItemTemplate, GameObject)>();
		private int hiddenSlots;
		/// <summary>The body's own weight of each shape a piece has changed.</summary>
		private readonly Dictionary<(SkinnedMeshRenderer, int), float> ownShapes = new Dictionary<(SkinnedMeshRenderer, int), float>();
		/// <summary>Its renderers, looked up again when they change; null until then.</summary>
		private Renderer[] renderers;
		private bool lit;
		private static MaterialPropertyBlock lighting;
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

		/// <summary>Its head, or null until its model is in the scene.</summary>
		public Transform Head { get; private set; }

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
			CarriedSnow.Begin(Root);
			Load();
		}

		/// <summary>
		/// Whether this figure can be the one <paramref name="details"/> describes, so a list that says the same again
		/// keeps it standing. Another height, build or face is only taken on (<see cref="Adopt"/>).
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
			bool shaped = !Details.Features.Equals(details.Features);
			Details = details;
			if (shaped && model != null)
			{
				Shape();
				ApplyPieces();
			}
		}

		/// <summary>Gives the model its character's height, build, skin and face, and fits what it wears to them.</summary>
		private void Shape()
		{
			if (character == null)
			{
				return;
			}
			float before = character.Stature;
			character.Shape(Details.Features, RaceTemplate.Get<RaceTemplate>(Details.RaceTemplateID));
			body?.Resize(character.Stature / before);
			foreach ((ItemSlot _, EquippableItemTemplate template, GameObject worn) in pieces)
			{
				if (worn != null && !EquipmentVisualAttach.IsHeld(template))
				{
					EquipmentVisualAttach.FitArmor(worn.GetComponent<SkinnedMeshRenderer>(), skeletonRoot);
				}
			}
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
				if (a[i].Slot != b[i].Slot || a[i].TemplateID != b[i].TemplateID || a[i].Dye != b[i].Dye)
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
			character = model.GetComponentInChildren<CharacterModel>();
			Shape();
			Animator animator = character != null ? character.GetComponent<Animator>() : model.GetComponentInChildren<Animator>();
			skeletonRoot = animator != null ? animator.transform : model.transform;
			Head = HumanoidBones.Find(animator, skeletonRoot, HumanBodyBones.Head);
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
			Pose(new CharacterMotion { Grounded = true, StillWater = float.NaN }, deltaTime);
		}

		/// <summary>Before the animation is evaluated: moves it as <paramref name="motion"/> says.</summary>
		public void Pose(in CharacterMotion motion, float deltaTime)
		{
			body?.Pose(in motion, deltaTime);
		}

		/// <summary>After the animation has posed it: sets its feet on the ground under them.</summary>
		public void Place(float deltaTime)
		{
			body?.Place(deltaTime);
		}

		/// <summary>The bit that stands for <paramref name="slot"/> in <see cref="ShowPieces"/>.</summary>
		public static int Bit(ItemSlot slot) => 1 << (int)slot;

		/// <summary>Shows what it wears except in the slots whose bits are set; the skin under a piece not shown is there.</summary>
		public void ShowPieces(int hidden)
		{
			if (hidden == hiddenSlots)
			{
				return;
			}
			hiddenSlots = hidden;
			if (model != null)
			{
				ApplyPieces();
				Changed?.Invoke(this);
			}
		}

		/// <summary>
		/// Lights it by <paramref name="light"/> alone in place of the sky's ambient light, or by the sky again for null.
		/// </summary>
		/// <remarks>As light probe coefficients, which every quality level draws; the lower ones draw no lamp's light.</remarks>
		public void LightBy(SphericalHarmonicsL2? light)
		{
			if (model == null || (light == null && !lit))
			{
				return;
			}
			renderers ??= model.GetComponentsInChildren<Renderer>(true);
			lighting ??= new MaterialPropertyBlock();
			lit = light != null;
			if (lit)
			{
				Probe[0] = light.Value;
			}
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
				{
					continue;
				}
				renderer.GetPropertyBlock(lighting);
				if (lit)
				{
					lighting.CopySHCoefficientArraysFrom(Probe);
				}
				renderer.lightProbeUsage = lit ? LightProbeUsage.CustomProvided : LightProbeUsage.BlendProbes;
				renderer.SetPropertyBlock(lighting);
			}
		}

		private static readonly SphericalHarmonicsL2[] Probe = new SphericalHarmonicsL2[1];

		private void Dress()
		{
			if (Details.EquippedItems == null)
			{
				return;   // not sent (an older server): the body as it comes
			}
			foreach (EquippedItemEntry entry in Details.EquippedItems)
			{
				EquippableItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(entry.TemplateID) as EquippableItemTemplate;
				if (template == null || entry.Slot == ItemSlot.LightSource)
				{
					continue;   // nobody stands here with a torch lit
				}
				AssetReference mesh = template.GetEquipmentMesh(0) ?? template.MeshReference;
				if (mesh == null || !mesh.RuntimeKeyIsValid())
				{
					continue;
				}
				ItemSlot slot = entry.Slot;
				int dye = entry.Dye;
				equipmentLoading++;
				Addressables.LoadAssetAsync<GameObject>(mesh.RuntimeKey).Completed += handle => Wear(template, slot, dye, handle);
			}
		}

		private void Wear(EquippableItemTemplate template, ItemSlot slot, int dye, AsyncOperationHandle<GameObject> handle)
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
			if (EquipmentVisualAttach.IsHeld(template))
			{
				GameObject held = EquipmentVisualAttach.AttachWeapon(handle.Result, template, skeletonRoot, out Mesh baked);
				if (baked != null)
				{
					owned.Add(baked);
				}
				if (held != null)
				{
					DyedGear.Show(held.GetComponent<MeshRenderer>(), dye);
					owned.Add(held);
					pieces.Add((slot, template, held));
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
					DyedGear.Show(renderer, dye);
					pieces.Add((slot, template, worn));
				}
				else
				{
					Object.Destroy(worn);
				}
			}
			ApplyPieces();
			Changed?.Invoke(this);
		}

		/// <summary>
		/// Shows the pieces that are to be shown, leaves out the skin they cover, and gives the body the shapes they ask
		/// for, as the live character's does. All of it again each time: a piece taken off gives its skin back.
		/// </summary>
		private void ApplyPieces()
		{
			renderers = null;
			foreach (KeyValuePair<(SkinnedMeshRenderer Part, int Shape), float> own in ownShapes)
			{
				if (own.Key.Part != null)
				{
					own.Key.Part.SetBlendShapeWeight(own.Key.Shape, own.Value);
				}
			}
			int hiddenRegions = 0;
			HandHold left = HandHold.Free, right = HandHold.Free;
			SkinnedMeshRenderer[] parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			foreach ((ItemSlot slot, EquippableItemTemplate template, GameObject worn) in pieces)
			{
				bool shown = (hiddenSlots & Bit(slot)) == 0;
				if (worn != null)
				{
					worn.SetActive(shown);
				}
				if (!shown)
				{
					continue;
				}
				if (EquipmentVisualAttach.IsHeld(template))
				{
					if (EquipmentVisualAttach.InLeftHand(template))
					{
						left = HandHold.Closed;
					}
					else
					{
						right = HandHold.Closed;
					}
					continue;
				}
				if (template.HiddenRegions != null)
				{
					foreach (BodyRegion region in template.HiddenRegions)
					{
						hiddenRegions |= BodyRegionMesh.Bit(region);
					}
				}
				if (template.WornShapes?.Entries == null)
				{
					continue;
				}
				foreach (SkinnedMeshRenderer part in parts)
				{
					foreach (BlendShapeEntry shape in template.WornShapes.Entries)
					{
						int at = part.sharedMesh != null ? part.sharedMesh.GetBlendShapeIndex(shape.Name) : -1;
						if (at >= 0)
						{
							ownShapes.TryAdd((part, at), part.GetBlendShapeWeight(at));
							part.SetBlendShapeWeight(at, shape.Value);
						}
					}
				}
			}
			foreach (BodyRegionMesh mesh in model.GetComponentsInChildren<BodyRegionMesh>(true))
			{
				mesh.SetHidden(hiddenRegions);
			}
			body?.SetHolding(left, right);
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
			character = null;
			Head = null;
			prefab = null;
			skeletonRoot = null;
			renderers = null;
			pieces.Clear();
			ownShapes.Clear();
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
