using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// On every networked thing of a random dungeon: which piece of a kit it is drawn as. The prefab has no look of its own,
	/// so one door serves every kit; each client hangs its kit's piece under it.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class RandomDungeonPart : MonoBehaviour
	{
		public DungeonRole Role;
		[Tooltip("Which variant of the kit's: a lock's number.")]
		public int Variant;
		[Tooltip("Where the kit's piece hangs. It moves as the thing does.")]
		public Transform Look;

		/// <summary>How much larger than usual a lever or a seal is made at most, however large the dungeon: people use them.</summary>
		public const float MostHandy = 1.4f;

		private static readonly List<RandomDungeonPart> standing = new List<RandomDungeonPart>();

		/// <summary>Every one there is in this process.</summary>
		public static IReadOnlyList<RandomDungeonPart> Standing => standing;

		/// <summary>The kit's piece, once a client has hung it.</summary>
		public GameObject Dressed { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => standing.Clear();

		private void OnEnable()
		{
			standing.Add(this);
			// It has been placed already. Its size has to be right before anything reads its colliders, on a client too, which is
			// told where it stands and not how large it is.
			RandomDungeonHost host = RandomDungeonHost.At(transform.position);
			Fit(host != null ? host.Scale : 1f);
		}

		/// <summary>Whether it is thrown by hand, and not the door itself.</summary>
		private bool IsHandy => Role == DungeonRole.Seal || Role == DungeonRole.Lever;

		/// <summary>How large something for hands is in a dungeon of some scale.</summary>
		public static float Handy(float scale) => Mathf.Min(MostHandy, scale);

		/// <summary>Makes it as large as a dungeon of some scale needs it, and usable from as far off as that calls for: a giant's altar is wide and high.</summary>
		public void Fit(float scale)
		{
			transform.localScale = Vector3.one * (IsHandy ? Handy(scale) : scale);
			if (TryGetComponent(out Switch thrown))
			{
				thrown.InteractionRange = IsHandy ? 1.5f + 1.5f * scale : (Role == DungeonRole.LeafSecret ? 2.6f : 3f) * scale;
			}
		}

		private void OnDisable()
		{
			standing.Remove(this);
			// The next time this object is used it stands in another dungeon.
			if (Dressed != null)
			{
				Destroy(Dressed);
				Dressed = null;
			}
		}

		/// <summary>Hangs a kit's piece here, in the materials the dungeon draws that kit with.</summary>
		public void Dress(DungeonLayout layout, DungeonKit kit)
		{
			if (Dressed != null || kit == null || Look == null)
			{
				return;
			}
			Dressed = Hang(layout, kit, Role, Variant, Look);
			if (Dressed == null)
			{
				// Not asked again every frame.
				Dressed = new GameObject("Nothing");
				Dressed.transform.SetParent(Look, false);
			}
		}

		/// <summary>A copy of a kit's piece under a parent, or null when the kit has none. It is only seen: it stops nobody.</summary>
		public static GameObject Hang(DungeonLayout layout, DungeonKit kit, DungeonRole role, int variant, Transform parent)
		{
			int count = kit.Variants((int)role);
			GameObject prefab = count > 0 ? kit.Prefab((int)role, variant % count) : null;
			if (prefab == null)
			{
				return null;
			}
			GameObject made = Instantiate(prefab, parent, false);
			made.transform.localPosition = Vector3.zero;
			made.transform.localRotation = Quaternion.identity;
			foreach (Collider collider in made.GetComponentsInChildren<Collider>(true))
			{
				collider.enabled = false;
			}
			foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>(true))
			{
				Material[] materials = renderer.sharedMaterials;
				for (int i = 0; i < materials.Length; i++)
				{
					materials[i] = materials[i] != null ? layout.Dress(kit, materials[i]) : null;
				}
				renderer.sharedMaterials = materials;
			}
			return made;
		}
	}
}
