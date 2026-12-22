using System.IO;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A lookup kept per character must let go of one that is destroyed: an entry holds everything the character refers to,
	/// and a scene copy that unloads destroys hundreds at once.
	/// </summary>
	[TestFixture]
	public class DestroyedCharacterCachesTests
	{
		[Test]
		public void ACaster_IsRememberedUntilItIsForgotten()
		{
			GameObject caster = new GameObject("Caster");
			try
			{
				CharacterPositionHistory history = caster.AddComponent<CharacterPositionHistory>();
				int before = RewoundBodies.RememberedCasters;

				LogAssert.IsTrue(RewoundBodies.TryGetHistory(caster.transform, out CharacterPositionHistory found), "it has a history");
				LogAssert.AreSame(history, found, "its own");
				LogAssert.AreEqual(before + 1, RewoundBodies.RememberedCasters, "remembered after the first query");

				RewoundBodies.Forget(caster.transform);
				LogAssert.AreEqual(before, RewoundBodies.RememberedCasters, "gone once forgotten");
			}
			finally
			{
				RewoundBodies.Forget(caster.transform);
				Object.DestroyImmediate(caster);
			}
		}

		/// <summary>Edit mode runs no OnDestroy on these components, so the calls themselves are checked in the source.</summary>
		[Test]
		public void BothLookups_AreToldWhenACharacterIsDestroyed()
		{
			string entity = Path.Combine(Application.dataPath, "FishMMO/Shared/Implementation/Entity");
			// The history is a character behaviour: its teardown is OnDestroying, which the behaviour's OnDestroy calls.
			LogAssert.IsTrue(OnDestroyOf(Path.Combine(entity, "Prediction/LagCompensation/CharacterPositionHistory.cs"), "void OnDestroying()").Contains("RewoundBodies.Forget(transform);"),
				"the history forgets its caster");
			LogAssert.IsTrue(OnDestroyOf(Path.Combine(entity, "BaseCharacter.cs")).Contains("Region.Forget(Collider);"),
				"the character's collider leaves the regions' lookup");
		}

		private static string OnDestroyOf(string path, string signature = "void OnDestroy()")
		{
			string source = File.ReadAllText(path);
			int start = source.IndexOf(signature, System.StringComparison.Ordinal);
			LogAssert.IsTrue(start >= 0, path + " has " + signature);
			return source.Substring(start, Mathf.Min(400, source.Length - start));
		}
	}
}
