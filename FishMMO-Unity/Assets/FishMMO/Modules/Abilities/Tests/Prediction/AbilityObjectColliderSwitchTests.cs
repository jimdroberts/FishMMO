using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Ability objects are pooled: their colliders go on and off with every cast, announced to nobody, so the character
	/// motors' copy of the world asks them every check (<see cref="ColliderSwitches"/>).
	/// </summary>
	[TestFixture]
	public class AbilityObjectColliderSwitchTests
	{
		[Test]
		public void AnAbilityObjectsCollider_IsAskedEveryCheck()
		{
			var go = new GameObject("ability object");
			var plain = new GameObject("wall");
			try
			{
				go.AddComponent<AbilityObject>();
				var child = new GameObject("collider");
				child.transform.SetParent(go.transform, false);
				Assert.IsTrue(ColliderSwitches.MayBeSwitchedSilently(child.AddComponent<SphereCollider>()));
				Assert.IsFalse(ColliderSwitches.MayBeSwitchedSilently(plain.AddComponent<BoxCollider>()));
			}
			finally
			{
				Object.DestroyImmediate(go);
				Object.DestroyImmediate(plain);
			}
		}
	}
}
