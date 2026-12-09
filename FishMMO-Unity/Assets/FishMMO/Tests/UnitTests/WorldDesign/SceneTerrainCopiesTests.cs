using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>A closing scene frees the terrain data the server build wrote into it, and nothing another scene may share.</summary>
	public class SceneTerrainCopiesTests
	{
		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object one in made)
			{
				if (one != null)
				{
					Object.DestroyImmediate(one);
				}
			}
			made.Clear();
		}

		private TerrainData Tile(string name)
		{
			var data = new TerrainData { name = name };
			made.Add(data);
			made.Add(Terrain.CreateTerrainGameObject(data));
			return data;
		}

		[Test]
		public void OnlyTheSceneOwnCopies_AreFreed()
		{
			TerrainData own = Tile("Tile 0" + SceneTerrainCopies.ServerSuffix);
			TerrainData shared = Tile("Tile 1");
			Scene scene = SceneManager.GetActiveScene();

			List<TerrainData> owned = SceneTerrainCopies.OwnedBy(scene);
			CollectionAssert.AreEqual(new[] { own }, owned);
			Assert.IsNull(SceneTerrainCopies.OwnedBy(default), "another scene's are not this one's");

			SceneTerrainCopies.Free(owned);
			Assert.IsTrue(own == null, "freed");
			Assert.IsTrue(shared != null, "an asset of its own is left alone");
			SceneTerrainCopies.Free(null);
		}
	}
}
