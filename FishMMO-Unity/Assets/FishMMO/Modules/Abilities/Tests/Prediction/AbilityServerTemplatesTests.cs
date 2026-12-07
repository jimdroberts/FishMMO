using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What a server copies for an ability object simulates exactly as the prefab does: the same shape swept with, the same
	/// colliders to be touched, at the same poses. Only what draws is left out.
	/// </summary>
	[TestFixture]
	public class AbilityServerTemplatesTests
	{
		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			AbilityServerTemplates.Clear();
			foreach (GameObject go in made)
			{
				Object.DestroyImmediate(go);
			}
			made.Clear();
		}

		private GameObject Copy(GameObject source)
		{
			GameObject go = Object.Instantiate(source, new Vector3(3f, 4f, 5f), Quaternion.Euler(10f, 20f, 30f));
			made.Add(go);
			go.SetActive(true);
			return go;
		}

		private static string Describe(Collider collider, Transform root)
		{
			Matrix4x4 m = root.worldToLocalMatrix * collider.transform.localToWorldMatrix;
			string pose = string.Join(",", Enumerable.Range(0, 16).Select(i => m[i].ToString("F3")));
			string shape = collider switch
			{
				BoxCollider box => $"{box.center:F3} {box.size:F3}",
				SphereCollider sphere => $"{sphere.center:F3} {sphere.radius:F3}",
				CapsuleCollider capsule => $"{capsule.center:F3} {capsule.radius:F3} {capsule.height:F3} {capsule.direction}",
				MeshCollider mesh => mesh.sharedMesh != null ? mesh.sharedMesh.name : "none",
				_ => string.Empty,
			};
			return $"{collider.GetType().Name} layer {collider.gameObject.layer} trigger {collider.isTrigger} enabled {collider.enabled} {shape} at {pose}".Replace("-0.000", "0.000");
		}

		private static List<string> Touchable(GameObject root) =>
			root.GetComponentsInChildren<Collider>(false).Select(c => Describe(c, root.transform)).ToList();

		[Test]
		public void EveryShippedAbilityObject_SimulatesTheSame_WithoutItsVisuals()
		{
			var prefabs = new HashSet<GameObject>();
			foreach (string guid in AssetDatabase.FindAssets("t:AbilityTemplate"))
			{
				AbilityTemplate template = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (template != null && template.AbilityObjectPrefab != null)
				{
					prefabs.Add(template.AbilityObjectPrefab);
				}
			}
			Assert.Greater(prefabs.Count, 5, "the shipped ability objects were found");

			foreach (GameObject prefab in prefabs)
			{
				GameObject template = AbilityServerTemplates.TemplateOf(prefab);
				Assert.IsFalse(template.activeSelf, prefab.name);
				Assert.AreSame(template, AbilityServerTemplates.TemplateOf(prefab), "made once");

				GameObject whole = Copy(prefab);
				GameObject bare = Copy(template);
				CollectionAssert.AreEqual(Touchable(whole), Touchable(bare), prefab.name + ": the colliders that can be touched");
				Collider wholeShape = whole.GetComponentInChildren<Collider>(true), bareShape = bare.GetComponentInChildren<Collider>(true);
				Assert.AreEqual(wholeShape != null, bareShape != null, prefab.name);
				if (wholeShape != null)
				{
					Assert.AreEqual(Describe(wholeShape, whole.transform), Describe(bareShape, bare.transform), prefab.name + ": the shape it sweeps with");
				}
				Assert.AreEqual(whole.GetComponent<Rigidbody>() != null, bare.GetComponent<Rigidbody>() != null, prefab.name);
				Assert.AreEqual(whole.GetComponent<AbilityObject>() != null, bare.GetComponent<AbilityObject>() != null, prefab.name);
				Assert.AreEqual(whole.layer, bare.layer, prefab.name);
				Assert.AreEqual(whole.transform.localScale, bare.transform.localScale, prefab.name);

				Assert.IsEmpty(bare.GetComponentsInChildren<ParticleSystem>(true), prefab.name + ": no particles");
				Assert.IsEmpty(bare.GetComponentsInChildren<Renderer>(true), prefab.name + ": no renderers");
				// The prefab itself is untouched.
				Assert.AreEqual(prefab.GetComponentsInChildren<Component>(true).Length, whole.GetComponentsInChildren<Component>(true).Length);
			}
		}

		private sealed class SomeScript : MonoBehaviour { }

		[Test]
		public void WhatTheSimulationCanMeet_IsKept()
		{
			var prefab = new GameObject("object");
			made.Add(prefab);
			prefab.AddComponent<MeshRenderer>();
			Transform Child(string name, Transform parent)
			{
				Transform child = new GameObject(name).transform;
				child.SetParent(parent, false);
				return child;
			}
			Transform visuals = Child("visuals", prefab.transform);
			visuals.gameObject.AddComponent<ParticleSystem>();
			Child("spark", visuals).gameObject.AddComponent<MeshRenderer>();
			Transform hitbox = Child("hitbox", Child("arm", prefab.transform));
			hitbox.gameObject.AddComponent<BoxCollider>();
			hitbox.gameObject.AddComponent<MeshRenderer>();
			Transform scripted = Child("scripted", prefab.transform);
			scripted.gameObject.AddComponent<SomeScript>();
			scripted.gameObject.AddComponent<MeshRenderer>();
			Transform off = Child("off", prefab.transform);
			off.gameObject.AddComponent<SphereCollider>();
			off.gameObject.SetActive(false);

			Transform template = AbilityServerTemplates.TemplateOf(prefab).transform;
			Assert.IsNull(template.Find("visuals"), "draws only");
			Assert.IsNull(template.Find("off"), "never active, so never touched");
			Assert.IsNotNull(template.Find("arm/hitbox").GetComponent<BoxCollider>());
			Assert.IsTrue(template.Find("arm/hitbox").GetComponent<MeshRenderer>() == null);
			Assert.IsNotNull(template.Find("scripted").GetComponent<MeshRenderer>(), "a script may need what is beside it");
			Assert.IsTrue(template.GetComponent<MeshRenderer>() == null);
		}
	}
}
