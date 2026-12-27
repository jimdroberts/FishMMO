using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Marks a character model prefab's root (the GameObject with its <see cref="Animator"/>) and names the clips it is
	/// animated with. <see cref="CharacterAnimationController"/> finds it under the character's MeshRoot when the model is
	/// ready and builds a <see cref="CharacterBody"/> on it.
	/// </summary>
	/// <remarks>
	/// The model stands with its origin between its feet at the capsule's base, facing +Z, and its Animator carries a
	/// Humanoid avatar and no controller: the body plays the clips itself.
	/// </remarks>
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Animator))]
	public sealed class CharacterModel : MonoBehaviour
	{
		[Tooltip("The clips this model is animated with.")]
		public CharacterAnimationSet Animations;

		[Tooltip("Which body this is: armour is shaped for it.")]
		public CharacterGender Gender;

		[Tooltip("What tells this look from another on the same body (a race's own head and skin): the prefab's name.")]
		public string Look;

		/// <summary>The body's build, by the names its armour has too (<see cref="EquipmentVisualAttach.FitArmor"/>).</summary>
		public const string Thin = "Thin", Heavy = "Heavy", Muscular = "Muscular";

		/// <summary>
		/// The head's shape for each feature of the face, and how much of it the feature's ends give: past these a face
		/// stops looking like anybody's.
		/// </summary>
		private static readonly (CharacterFeature Feature, string Shape, float Less, float More)[] Face =
		{
			(CharacterFeature.NoseLength, "NoseLong", 0.9f, 0.9f),
			(CharacterFeature.NoseWidth, "NoseWide", 0.8f, 0.9f),
			(CharacterFeature.NoseBridge, "NoseHook", 0.5f, 0.9f),
			(CharacterFeature.Jaw, "JawWide", 0.7f, 0.7f),
			(CharacterFeature.Chin, "Chin", 0.8f, 0.9f),
			(CharacterFeature.Cheekbones, "Cheekbones", 0.8f, 0.9f),
			(CharacterFeature.Cheeks, "Cheeks", 0.8f, 0.9f),
			(CharacterFeature.Brow, "Brow", 0.8f, 0.9f),
			(CharacterFeature.Lips, "Lips", 0.8f, 0.9f),
			(CharacterFeature.Ears, "Ears", 0.9f, 0.9f),
			(CharacterFeature.FaceLength, "LongFace", 0.9f, 0.9f),
		};

		/// <summary>The head's shapes the features ask for.</summary>
		public static IEnumerable<string> FaceShapes
		{
			get
			{
				foreach ((CharacterFeature _, string shape, float _, float _) in Face)
				{
					yield return shape;
				}
			}
		}

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), SkinId = Shader.PropertyToID("_FishSkin");

		/// <summary>
		/// Skin materials in another colour, by the one they were made from: shared, so everybody of one colour is drawn
		/// together. There are at most as many as there are steps of the slider for each race's few skins.
		/// </summary>
		private static readonly Dictionary<(Material, Color), Material> tinted = new Dictionary<(Material, Color), Material>();
		private static readonly Dictionary<Material, Material> untinted = new Dictionary<Material, Material>();

		/// <summary>How tall the model is drawn beside its own height: the part of its scale that is its race's height and its player's choice.</summary>
		public float Stature { get; private set; } = 1f;

		/// <summary>
		/// Gives the model the height, build, skin and face of <paramref name="features"/>, whatever it had before. What it
		/// wears is fitted to it after (<see cref="EquipmentVisualAttach.FitArmor"/>).
		/// </summary>
		public void Shape(in CharacterFeatures features, RaceTemplate race)
		{
			Stand(race != null ? race.Stature(features[CharacterFeature.Height]) : 1f);

			BodyRegionMesh region = GetComponentInChildren<BodyRegionMesh>(true);
			SkinnedMeshRenderer body = region != null ? region.Skin : null;
			int weight = features[CharacterFeature.Weight];
			SkinnedMeshRenderer head = Head();
			// The head too: its neck is as thick as the body's where they join.
			foreach (SkinnedMeshRenderer part in new[] { body, head })
			{
				SetShape(part, Thin, Mathf.Max(0, -weight));
				SetShape(part, Heavy, Mathf.Max(0, weight));
				SetShape(part, Muscular, features[CharacterFeature.Muscle]);
			}
			Color skin = race != null ? race.SkinTone(features[CharacterFeature.Skin]) : Color.white;
			Tint(body, skin);

			if (head != null)
			{
				foreach ((CharacterFeature feature, string shape, float less, float more) in Face)
				{
					int step = features[feature];
					SetShape(head, shape, step * (step < 0 ? less : more));
				}
				Tint(head, skin);
			}
		}

		/// <summary>Makes the model stand <paramref name="stature"/> times its own height, whatever it stood before.</summary>
		public void Stand(float stature)
		{
			transform.localScale *= stature / Stature;
			Stature = stature;
		}

		private SkinnedMeshRenderer Head()
		{
			foreach (SkinnedMeshRenderer part in GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				if (part.name == SkeletonBones.BodyHead)
				{
					return part;
				}
			}
			return null;
		}

		private static void SetShape(SkinnedMeshRenderer part, string shape, float weight)
		{
			int at = part != null && part.sharedMesh != null ? part.sharedMesh.GetBlendShapeIndex(shape) : -1;
			if (at >= 0)
			{
				part.SetBlendShapeWeight(at, weight);
			}
		}

		private static void Tint(Renderer part, Color skin)
		{
			if (part == null)
			{
				return;
			}
			Material[] materials = part.sharedMaterials;
			bool changed = false;
			for (int i = 0; i < materials.Length; i++)
			{
				Material material = InTone(materials[i], skin);
				changed |= material != materials[i];
				materials[i] = material;
			}
			if (changed)
			{
				part.sharedMaterials = materials;
			}
		}

		/// <summary><paramref name="material"/>, or the one it was made from, in this skin colour; itself when it is no skin's.</summary>
		private static Material InTone(Material material, Color skin)
		{
			if (material == null)
			{
				return null;
			}
			Material own = untinted.TryGetValue(material, out Material from) && from != null ? from : material;
			if (!own.HasFloat(SkinId) || own.GetFloat(SkinId) < 0.5f || skin == Color.white)
			{
				return own;
			}
			if (tinted.TryGetValue((own, skin), out Material tone) && tone != null)
			{
				return tone;
			}
			tone = new Material(own) { name = own.name, hideFlags = HideFlags.DontSave };
			// Over its own colour, which is what makes the shared body match a race's head.
			tone.SetColor(BaseColorId, own.GetColor(BaseColorId) * skin);
			tinted[(own, skin)] = tone;
			untinted[tone] = own;
			return tone;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ForgetTones()
		{
			foreach (Material tone in tinted.Values)
			{
				if (tone != null)
				{
					DestroyImmediate(tone);
				}
			}
			tinted.Clear();
			untinted.Clear();
		}
	}
}
