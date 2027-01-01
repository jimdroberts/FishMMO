using System.Collections.Generic;
using System.Linq;
using FishMMO.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>Every garment as it is cut now: worn by its prefab, whole, and no wider than it was drawn.</summary>
	public class ClothGarmentTests
	{
		[Test]
		public void ThereAreGarments() => Assert.IsNotEmpty(ClothGarments.All());

		[Test]
		public void WhatIsWornBeneath_IsCutFirst()
		{
			List<ClothGarment> order = ClothGarments.InOrder(ClothGarments.All());
			for (int i = 0; i < order.Count; i++)
			{
				foreach (GameObject under in order[i].Under)
				{
					Assert.IsNotNull(under, $"{order[i].name} lies over something that is gone");
					Assert.Less(order.FindIndex(g => g.PrefabPath == AssetDatabase.GetAssetPath(under)), i, $"{under.name} is cut after {order[i].name}, which lies over it");
				}
			}
		}

		[Test]
		public void EveryPrefab_WearsTheCutMesh()
		{
			foreach (ClothGarment garment in ClothGarments.All())
			{
				SkinnedMeshRenderer worn = ClothGarment.SkinOf(AssetDatabase.LoadAssetAtPath<GameObject>(garment.PrefabPath)), drawn = ClothGarment.SkinOf(garment.Model);
				Assert.IsNotNull(worn, $"{garment.name}: no prefab, or nothing to draw in it");
				Assert.AreEqual(AssetDatabase.GetAssetPath(garment), AssetDatabase.GetAssetPath(worn.sharedMesh), $"{garment.name} wears another mesh");
				Assert.IsNotNull(worn.sharedMaterial, $"{garment.name} has no material");
				CollectionAssert.AreEqual(ClothGarment.Bones(drawn), ClothGarment.Bones(worn), garment.name);
				CollectionAssert.AreEqual(Shapes(drawn.sharedMesh), Shapes(worn.sharedMesh), $"{garment.name}: a build of the body has no shape of it");
			}
		}

		[Test]
		public void EveryMesh_IsWholeAndHeld()
		{
			foreach (ClothGarment garment in ClothGarments.All())
			{
				Mesh mesh = ClothGarment.SkinOf(AssetDatabase.LoadAssetAtPath<GameObject>(garment.PrefabPath)).sharedMesh, drawn = ClothGarment.SkinOf(garment.Model).sharedMesh;
				Assert.AreEqual(drawn.vertexCount, mesh.vertexCount, garment.name);
				Assert.AreEqual(drawn.triangles.Length, mesh.triangles.Length, garment.name);
				Assert.IsTrue(mesh.vertices.All(v => float.IsFinite(v.x + v.y + v.z)), $"{garment.name}: a vertex is nowhere");
				Assert.IsTrue(mesh.normals.All(n => Mathf.Abs(n.magnitude - 1f) < 0.01f), $"{garment.name}: a normal is not of length one");
				Assert.IsTrue(mesh.boneWeights.All(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) < 0.01f), $"{garment.name}: a vertex is not held whole");
				Assert.LessOrEqual(mesh.bounds.size.y, drawn.bounds.size.y + 0.1f, $"{garment.name} became longer");
				Assert.LessOrEqual(mesh.bounds.size.z, drawn.bounds.size.z + 0.05f, $"{garment.name} became deeper");
			}
		}

		private static string[] Shapes(Mesh mesh) => Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName).ToArray();
	}
}
