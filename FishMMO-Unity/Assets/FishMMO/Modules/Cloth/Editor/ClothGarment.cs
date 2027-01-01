using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// A garment whose shape is not the one its model has: which model, and how it is cut. It lies beside the garment's prefab under
	/// the same name and carries the mesh made of it; the model itself stays as it was drawn, so that several garments can be cut
	/// from one, with one picture and one material.
	/// </summary>
	/// <remarks>Of the editor only: a build takes the mesh, which the prefab draws, and nothing else of it.</remarks>
	[PreferBinarySerialization]
	[CreateAssetMenu(menuName = "FishMMO/Cloth/Garment", fileName = "New Garment")]
	public sealed class ClothGarment : ScriptableObject
	{
		[Tooltip("The model it is cut from.")]
		public GameObject Model;
		[Tooltip("The prefab whose material it has; none for its own.")]
		public GameObject LooksLike;
		public ClothShape Shape = ClothShape.AsDrawn;
		[Tooltip("How far the arms hung down when the model was drawn over them, degrees from straight out to the sides.")]
		[Range(0f, 90f)] public float ArmsDown = 74f;
		[Tooltip("How much wider than what is under it the hem may be, metres (Wrap and Skirt).")]
		[Range(0f, 0.8f)] public float Ease = 0.14f;
		[Tooltip("What it is worn over: these and the body.")]
		public GameObject[] Under = new GameObject[0];

		/// <summary>The prefab it is worn as, beside it.</summary>
		internal string PrefabPath => System.IO.Path.ChangeExtension(AssetDatabase.GetAssetPath(this), ".prefab");

		internal static SkinnedMeshRenderer SkinOf(GameObject prefab) => prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;

		internal static string[] Bones(SkinnedMeshRenderer skin) => skin.bones.Select(b => b.name).ToArray();

		/// <summary>Cuts it and gives it to its prefab, which is made where there is none.</summary>
		/// <returns>What is wrong, or null.</returns>
		public string Make(SkinnedMeshRenderer male, SkinnedMeshRenderer female)
		{
			SkinnedMeshRenderer drawn = SkinOf(Model);
			if (drawn == null || drawn.sharedMesh == null)
			{
				return $"{name}: its model has no skinned mesh";
			}
			Mesh made = Copy(drawn.sharedMesh);
			made.name = name;
			string[] bones = Bones(drawn);
			var under = Under.Select(SkinOf).Where(s => s != null).Select(s => (s.sharedMesh, Bones(s))).ToArray();
			ClothCut.To(made, bones, Shape, ArmsDown, Ease, under, (male.sharedMesh, Bones(male)), (female.sharedMesh, Bones(female)));
			string path = AssetDatabase.GetAssetPath(this);
			Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
			if (mesh == null)
			{
				AssetDatabase.AddObjectToAsset(mesh = made, this);
			}
			else
			{
				// The same object: its prefab keeps it.
				EditorUtility.CopySerialized(made, mesh);
				DestroyImmediate(made);
			}
			var kept = new SerializedObject(mesh);
			kept.FindProperty("m_IsReadable").boolValue = false;
			kept.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(mesh);
			AssetDatabase.SaveAssetIfDirty(this);

			string at = PrefabPath;
			if (AssetDatabase.LoadAssetAtPath<GameObject>(at) == null && LooksLike != null)
			{
				AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(LooksLike), at);
			}
			bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(at) != null;
			GameObject root = exists ? PrefabUtility.LoadPrefabContents(at) : (GameObject)PrefabUtility.InstantiatePrefab(Model);
			try
			{
				root.name = name;
				var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
				skin.sharedMesh = mesh;
				skin.localBounds = drawn.localBounds;
				if (SkinOf(LooksLike) is { } like)
				{
					skin.sharedMaterials = like.sharedMaterials;
				}
				PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
				PrefabUtility.SaveAsPrefabAsset(root, at);
			}
			finally
			{
				if (exists)
				{
					PrefabUtility.UnloadPrefabContents(root);
				}
				else
				{
					DestroyImmediate(root);
				}
			}
			return null;
		}

		private static Mesh Copy(Mesh of)
		{
			var mesh = new Mesh { indexFormat = of.indexFormat, vertices = of.vertices, normals = of.normals, tangents = of.tangents, uv = of.uv, colors = of.colors, boneWeights = of.boneWeights, bindposes = of.bindposes, subMeshCount = of.subMeshCount };
			for (int s = 0; s < of.subMeshCount; s++)
			{
				mesh.SetTriangles(of.GetTriangles(s), s);
			}
			Vector3[] add = new Vector3[of.vertexCount];
			for (int s = 0; s < of.blendShapeCount; s++)
			{
				of.GetBlendShapeFrameVertices(s, of.GetBlendShapeFrameCount(s) - 1, add, null, null);
				mesh.AddBlendShapeFrame(of.GetBlendShapeName(s), 100f, add, null, null);
			}
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
