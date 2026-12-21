using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Asserts that interest management is actually wired up on the character prefabs.
	/// </summary>
	/// <remarks>
	/// Every bandwidth projection assumes a culled visible set. Without interest management the
	/// "visible peers" figure is the whole scene population and the per-client cost stops being
	/// linear in what a player can see and becomes linear in how many players logged in. A
	/// character is culled by the conditions its <c>NetworkInterestObject</c> lists (a classified
	/// distance condition for characters), so a predicted character without one is seen by every
	/// client in its scene.
	/// </remarks>
	[TestFixture]
	public class InterestManagementWiringTests
	{
		private const string EntityRoot = "Assets/Prefabs/Shared/Entity";

		/// <summary>The non-null conditions a prefab's <c>NetworkInterestObject</c> lists, as authored.</summary>
		private static int AuthoredConditionCount(NetworkInterestObject interestObject)
		{
			UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(interestObject);
			UnityEditor.SerializedProperty conditions = serialized.FindProperty("_conditions");
			if (conditions == null || !conditions.isArray)
			{
				return 0;
			}
			int count = 0;
			for (int i = 0; i < conditions.arraySize; ++i)
			{
				if (conditions.GetArrayElementAtIndex(i).managedReferenceValue != null)
				{
					count++;
				}
			}
			return count;
		}

		/// <summary>
		/// Every predicted character prefab is covered by interest management: it carries a
		/// <c>NetworkInterestObject</c> listing at least one condition, and the report says how many
		/// carry a classified distance condition (the one whose range the observer streaming registry
		/// scales with local density).
		/// </summary>
		[Test]
		public void EveryPredictedCharacterPrefab_IsCoveredByInterestManagement()
		{
			string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { EntityRoot });
			LogAssert.IsTrue(guids.Length > 0, $"No prefabs found under {EntityRoot}.");

			List<string> uncovered = new List<string>();
			List<string> covered = new List<string>();

			foreach (string guid in guids)
			{
				string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
				GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				if (prefab == null)
				{
					continue;
				}

				// Only characters that run the prediction pipeline are in scope.
				if (prefab.GetComponent<CharacterPredictionController>() == null)
				{
					continue;
				}

				NetworkInterestObject interestObject = prefab.GetComponent<NetworkInterestObject>();
				if (interestObject != null && AuthoredConditionCount(interestObject) > 0)
				{
					covered.Add(prefab.name);
				}
				else
				{
					uncovered.Add(prefab.name);
				}
			}

			TestContext.WriteLine(
				$"MEASURE predicted character prefabs with their own interest conditions: {covered.Count} " +
				$"({string.Join(", ", covered)})");

			LogAssert.AreEqual(0, uncovered.Count,
				"Predicted character prefabs seen by every client in their scene (no NetworkInterestObject condition): " +
				string.Join(", ", uncovered));
			LogAssert.IsTrue(covered.Count > 0,
				"No predicted character prefabs were found at all — the scan is not reaching them.");
		}

		/// <summary>
		/// <c>BaseCharacter</c> requires its network object marker and the per-observer distance LOD.
		/// </summary>
		/// <remarks>
		/// Asserted through the attribute rather than through the prefabs, because the attribute is
		/// what makes it impossible to author a character without them.
		/// </remarks>
		[Test]
		public void BaseCharacter_RequiresTheDistanceLod_AndTheNetworkObject()
		{
			object[] required = typeof(BaseCharacter).GetCustomAttributes(typeof(RequireComponent), inherit: true);
			bool requiresLod = false;
			bool requiresObject = false;
			foreach (RequireComponent rc in required)
			{
				foreach (System.Type type in new[] { rc.m_Type0, rc.m_Type1, rc.m_Type2 })
				{
					requiresLod |= type == typeof(NetworkTransformDistanceLod);
					requiresObject |= type == typeof(NetworkSystemObject);
				}
			}
			LogAssert.IsTrue(requiresLod,
				"BaseCharacter must [RequireComponent(typeof(NetworkTransformDistanceLod))], so every " +
				"character keeps its authored distance bands.");
			LogAssert.IsTrue(requiresObject,
				"BaseCharacter must [RequireComponent(typeof(NetworkSystemObject))], or a character could be " +
				"authored that is never networked.");
		}

		/// <summary>
		/// Every character prefab carries the distance LOD and the network object marker, matching the attribute.
		/// </summary>
		/// <remarks>
		/// <c>RequireComponent</c> stops a character being authored without them from here on, but it
		/// does not retroactively repair a prefab saved before the attribute existed — so the assets
		/// are checked too.
		/// </remarks>
		[Test]
		public void EveryPredictedCharacterPrefab_CarriesTheDistanceLod()
		{
			string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { EntityRoot });
			List<string> missingLod = new List<string>();
			List<string> missingObject = new List<string>();
			int checkedCount = 0;

			foreach (string guid in guids)
			{
				string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
				GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				if (prefab == null || prefab.GetComponent<BaseCharacter>() == null)
				{
					continue;
				}

				checkedCount++;
				if (prefab.GetComponent<NetworkTransformDistanceLod>() == null)
				{
					missingLod.Add(prefab.name);
				}
				if (prefab.GetComponent<NetworkSystemObject>() == null)
				{
					missingObject.Add(prefab.name);
				}
			}

			TestContext.WriteLine($"MEASURE BaseCharacter prefabs checked: {checkedCount}");
			LogAssert.IsTrue(checkedCount > 0, "No BaseCharacter prefabs were found; the scan is not reaching them.");
			LogAssert.AreEqual(0, missingLod.Count,
				"Character prefabs without a distance LOD: " + string.Join(", ", missingLod));
			LogAssert.AreEqual(0, missingObject.Count,
				"Character prefabs without a NetworkSystemObject: " + string.Join(", ", missingObject));
		}
	}
}
