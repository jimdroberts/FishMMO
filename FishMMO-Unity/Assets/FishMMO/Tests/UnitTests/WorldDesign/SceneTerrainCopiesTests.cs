using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A closing scene frees the terrain objects a build wrote into it (the server's terrain data; the client's terrain data,
	/// texture-less layers and detail bake), and nothing another scene may share.
	/// </summary>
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

		private T Made<T>(T one) where T : Object
		{
			made.Add(one);
			return one;
		}

		private TerrainData Tile(string name, params TerrainLayer[] layers)
		{
			TerrainData data = Made(new TerrainData { name = name });
			if (layers.Length > 0)
			{
				data.terrainLayers = layers;
			}
			Made(Terrain.CreateTerrainGameObject(data));
			return data;
		}

		private TerrainLayer Layer(string name) => Made(new TerrainLayer { name = name });

		private TerrainDetailBake Bake(string name)
		{
			TerrainDetailBake bake = Made(ScriptableObject.CreateInstance<TerrainDetailBake>());
			bake.name = name;
			GameObject holder = Made(new GameObject(SceneTerrainBake.ObjectName));
			holder.AddComponent<SceneTerrainBake>().Bake = bake;
			return bake;
		}

		[Test]
		public void OnlyTheSceneOwnCopies_AreFreed()
		{
			TerrainData own = Tile("Tile 0" + SceneTerrainCopies.ServerSuffix);
			TerrainData shared = Tile("Tile 1");
			Scene scene = SceneManager.GetActiveScene();

			List<Object> owned = SceneTerrainCopies.OwnedBy(scene);
			CollectionAssert.AreEqual(new Object[] { own }, owned);
			Assert.IsNull(SceneTerrainCopies.OwnedBy(default), "another scene's are not this one's");

			SceneTerrainCopies.Free(owned);
			Assert.IsTrue(own == null, "freed");
			Assert.IsTrue(shared != null, "an asset of its own is left alone");
			SceneTerrainCopies.Free(null);
		}

		[Test]
		public void TheClientsCopies_TheirLayers_AndTheBakeThatNamesThem_AreFreed()
		{
			TerrainLayer ownLayer = Layer("Grass" + SceneTerrainCopies.ClientSuffix);
			TerrainLayer sharedLayer = Layer("Rock");
			TerrainData own = Tile("Tile 0" + SceneTerrainCopies.ClientSuffix, ownLayer, sharedLayer);
			// A second tile of the scene with the same layer copy: listed once.
			TerrainData second = Tile("Tile 1" + SceneTerrainCopies.ClientSuffix, ownLayer);
			TerrainData shared = Tile("Tile 2", sharedLayer);
			TerrainDetailBake ownBake = Bake("Bake" + SceneTerrainCopies.ClientSuffix);
			TerrainDetailBake sharedBake = Bake("Bake");

			List<Object> owned = SceneTerrainCopies.OwnedBy(SceneManager.GetActiveScene());
			CollectionAssert.AreEquivalent(new Object[] { own, ownLayer, second, ownBake }, owned);

			SceneTerrainCopies.Free(owned);
			Assert.IsTrue(own == null && second == null && ownLayer == null && ownBake == null, "the build's copies are freed");
			Assert.IsTrue(shared != null && sharedLayer != null && sharedBake != null, "assets of their own are left alone");
		}

		[Test]
		public void AnInactiveTerrain_StillCounts()
		{
			TerrainData own = Tile("Tile 0" + SceneTerrainCopies.ClientSuffix);
			foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				if (terrain.terrainData == own)
				{
					terrain.gameObject.SetActive(false);
				}
			}

			List<Object> owned = SceneTerrainCopies.OwnedBy(SceneManager.GetActiveScene());
			CollectionAssert.AreEqual(new Object[] { own }, owned);
		}

		[Test]
		public void BothStrippers_NameTheirCopiesAsThisFreesThem()
		{
			Assert.IsTrue(SceneTerrainCopies.IsCopyName("Tile" + ServerTerrainStripper.CopySuffix));
			Assert.IsTrue(SceneTerrainCopies.IsCopyName("Tile" + ClientTerrainLayerStripper.CopySuffix));
			Assert.IsFalse(SceneTerrainCopies.IsCopyName("Tile"));
			Assert.IsFalse(SceneTerrainCopies.IsCopyName(null));
		}
	}
}
