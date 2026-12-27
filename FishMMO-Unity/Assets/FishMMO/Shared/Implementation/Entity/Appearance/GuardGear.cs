using FishMMO.Shared.Core;
using UnityEngine;
#if !UNITY_SERVER
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace FishMMO.Shared
{
	/// <summary>
	/// What a guard has in hand: a torch held up from dusk to dawn, put away for a weapon while it fights.
	/// </summary>
	/// <remarks>
	/// Every client works it out for itself, from the light of the sky and from the guard's own state (after an enemy, fighting, dead), which
	/// it is told already: nothing on the wire, and nothing at all on a server.
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class GuardGear : MonoBehaviour
	{
		[Tooltip("Held up burning while it is dark and the guard is not fighting.")]
		public LightSourceTemplate Light;

		[Tooltip("In its hand while the guard fights.")]
		public EquippableItemTemplate Weapon;

		[Tooltip("The hand the light is held in.")]
		public LightHand LightHand = LightHand.Left;

#if !UNITY_SERVER
		private static readonly int NightLightsId = Shader.PropertyToID("_FishNightLights");
		/// <summary>Seconds between looks at what it should hold.</summary>
		private const float Interval = 0.25f;

		/// <summary>One thing it can hold, loaded and put in its hand when wanted.</summary>
		private struct Held
		{
			public AsyncOperationHandle<GameObject> Handle;
			public GameObject Instance;
			public Mesh Baked;
			public bool Wanted;

			public void Release()
			{
				Wanted = false;
				if (Instance != null)
				{
					Destroy(Instance);
					Instance = null;
				}
				if (Baked != null)
				{
					Destroy(Baked);
					Baked = null;
				}
				if (Handle.IsValid())
				{
					Addressables.Release(Handle);
				}
				Handle = default;
			}
		}

		private Held light, weapon;
		private ICharacter character;
		private CharacterAnimationController body;
		private CharacterModel model;
		private float next;
		private bool dark;

		private void Awake()
		{
			character = GetComponent<ICharacter>();
			body = GetComponent<CharacterAnimationController>();
		}

		private void OnEnable()
		{
			// No two guards look at the same moment.
			next = Time.time + Random.value * Interval;
		}

		private void OnDisable()
		{
			PutDown();
		}

		private void PutDown()
		{
			light.Release();
			weapon.Release();
			model = null;
			if (body != null)
			{
				body.SetHolding(HandHold.Free, HandHold.Free);
			}
		}

		private void Update()
		{
			if (Time.time < next)
			{
				return;
			}
			next = Time.time + Interval;
			if (character == null || body == null || character.MeshRoot == null)
			{
				return;
			}
			CharacterModel now = CharacterAnimationController.FindLiveModel(character.MeshRoot);
			if (now != model)
			{
				PutDown();
				model = now;
			}
			if (model == null)
			{
				return;
			}
			float night = Shader.GetGlobalFloat(NightLightsId);
			// Apart, so a sky that wavers at dusk does not have it fumbling.
			dark = night > (dark ? 0.25f : 0.4f);
			Wants(character.IsFlagged(CharacterFlags.IsDead), Fighting(), dark, out bool torch, out bool armed);
			bool lightLeft = LightHand == LightHand.Left, weaponLeft = Weapon != null && EquipmentVisualAttach.InLeftHand(Weapon);
			torch = Hold(ref light, Light, torch, lightLeft);
			armed = Hold(ref weapon, Weapon, armed, weaponLeft);
			body.SetHolding(
				torch && lightLeft ? HandHold.Raised : armed && weaponLeft ? HandHold.Closed : HandHold.Free,
				torch && !lightLeft ? HandHold.Raised : armed && !weaponLeft ? HandHold.Closed : HandHold.Free);
		}

		/// <summary>True from the moment it sets off after an enemy until the fight is over.</summary>
		private bool Fighting() => character.IsFlagged(CharacterFlags.IsInCombat) ||
			(character.TryGet(out ICharacterDamageController damage) && damage.IsEngaged);

		/// <summary>Loads and puts a thing in its hand, or puts it away; true while it is there.</summary>
		private bool Hold(ref Held held, EquippableItemTemplate item, bool wanted, bool left)
		{
			AssetReference mesh = item != null ? item.GetEquipmentMesh(model.Gender, 0) : null;
			if (!wanted || mesh == null)
			{
				if (held.Wanted)
				{
					held.Release();
				}
				return false;
			}
			if (!held.Wanted)
			{
				held.Wanted = true;
				held.Handle = Addressables.LoadAssetAsync<GameObject>(mesh.RuntimeKey);
			}
			if (held.Instance == null && held.Handle.IsValid() && held.Handle.IsDone && held.Handle.Status == AsyncOperationStatus.Succeeded)
			{
				held.Instance = EquipmentVisualAttach.AttachHeld(held.Handle.Result, item, model.transform, left, out held.Baked);
				if (held.Instance != null && item is LightSourceTemplate lit)
				{
					HeldLight.Attach(held.Instance, lit, body, character.MeshRoot.parent != null ? character.MeshRoot.parent : transform, own: false);
				}
			}
			return held.Instance != null;
		}
#endif

		/// <summary>What a guard should have in hand: a weapon in a fight, else a light in the dark, and nothing when dead.</summary>
		public static void Wants(bool dead, bool fighting, bool dark, out bool light, out bool weapon)
		{
			weapon = !dead && fighting;
			light = !dead && !fighting && dark;
		}
	}
}
