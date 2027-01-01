using System.Collections.Generic;
using System.Reflection;
using System.Text;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A character's parts share its first network system, which holds a limited number of components. A part that finds no
	/// room there takes a system of its own (<see cref="CharacterParts.Attach"/>); one put there anyway is never linked, and
	/// every part of the character then finds its component by type instead of by place. The first system is the one of
	/// whichever script wakes first, so a part's own can be the one everything shared is added to.
	/// </summary>
	public class CharacterSystemRoomTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

		private static readonly PropertyInfo declaredCount = typeof(NucleusBehaviourBase).GetProperty("DeclaredComponentCount", Hidden);
		private static readonly PropertyInfo joinsFirst = typeof(NucleusBehaviourBase).GetProperty("IsFirstSystemContributor", Hidden);

		[Test]
		public void EveryPlayableCharacter_HasRoomInItsSystem_ForEveryPartPutThere()
		{
			Assert.That(declaredCount, Is.Not.Null);
			Assert.That(joinsFirst, Is.Not.Null);
			string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Shared/Entity/PlayableCharacters" });
			Assert.That(prefabs, Is.Not.Empty);
			GameObject asleep = new GameObject("Asleep");
			asleep.SetActive(false);
			int characters = 0;
			try
			{
				foreach (string guid in prefabs)
				{
					GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
					if (prefab == null || prefab.GetComponent<PlayerCharacter>() == null)
					{
						continue;
					}
					++characters;
					GameObject made = Object.Instantiate(prefab, asleep.transform);
					CharacterParts.Attach(made.GetComponent<PlayerCharacter>());

					StringBuilder said = new StringBuilder(prefab.name);
					int total = 0;
					int largestOwn = 0;
					List<NucleusBehaviourBase> behaviours = new List<NucleusBehaviourBase>();
					made.GetComponentsInChildren(true, behaviours);
					foreach (NucleusBehaviourBase behaviour in behaviours)
					{
						int count = System.Convert.ToInt32(declaredCount.GetValue(behaviour));
						if (count == 0)
						{
							continue;
						}
						bool first = (bool)joinsFirst.GetValue(behaviour);
						total += first ? count : 0;
						largestOwn = Mathf.Max(largestOwn, first ? 0 : count);
						said.Append('\n').Append(first ? "shared " : "own    ").Append(count).Append(' ').Append(behaviour.GetType().Name).Append(" on ").Append(behaviour.gameObject.name);
					}
					said.Append("\nshared in all: ").Append(total);
					Assert.That(total + largestOwn, Is.LessThanOrEqualTo(NetworkSystem.MaximumComponentCount), said.ToString());
				}
			}
			finally
			{
				Object.DestroyImmediate(asleep);
			}
			Assert.That(characters, Is.GreaterThan(0));
		}
	}
}
