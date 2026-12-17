using System.Collections.Generic;
using FishMMO.Database.Data;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A plot as its owner's home: which plot it is, where a traveller to it lands, and what the scene details cache keeps of it.
	/// </summary>
	[TestFixture]
	public class PlotHomeTests
	{
		private const long World = 3;

		private static PlotData Plot(long id, long world, string scene, string key, PlotState state) =>
			new PlotData(id, world, scene, key, 42, 0, null, state: (int)state);

		[Test]
		public void AHome_IsLandHeldOnTheCharactersOwnWorld()
		{
			var owned = new List<PlotData>()
			{
				Plot(1, World + 1, "Elsewhere", "lot_1_1", PlotState.Occupied),
				Plot(2, World, "Vale", "lot_2_2", PlotState.Abandoned),
				Plot(9, World, "Vale", "lot_9_9", PlotState.Building),
				Plot(5, World, "Vale", " LOT_5_5 ", PlotState.Occupied),
			};
			LogAssert.IsTrue(HousingSystem.TryPickHome(owned, World, out CharacterHome home));
			LogAssert.AreEqual("Vale", home.SceneName);
			LogAssert.AreEqual("lot_5_5", home.PlotKey, "the lowest plot held, by its canonical key");

			LogAssert.IsTrue(HousingSystem.TryPickHome(owned.GetRange(2, 1), World, out _), "a building site is a home too");
			LogAssert.IsFalse(HousingSystem.TryPickHome(owned.GetRange(0, 2), World, out _), "another world's land and lost land are not");
			LogAssert.IsFalse(HousingSystem.TryPickHome(new List<PlotData>(), World, out _));
		}

		[TestCase(0f)]
		[TestCase(90f)]
		[TestCase(180f)]
		[TestCase(270f)]
		[TestCase(35f)]
		public void ATraveller_LandsInFrontOfThePost_OffTheLand_FacingIt(float streetYaw)
		{
			Vector3 street = Quaternion.Euler(0f, streetYaw, 0f) * Vector3.forward;
			var land = new Bounds(new Vector3(100f, 20f, -50f), new Vector3(16f, 12f, 24f));
			// The post as the world tools set it: a metre in from the street's edge (and, hand placed, anywhere on the land).
			foreach (float fromCentre in new[] { 0f, 5f, 7f })
			{
				Vector3 post = new Vector3(100f, 14f, -50f) + street * fromCentre;
				Vector3 arrival = PlotArrival.InFrontOf(land, post, street, out float yaw);

				LogAssert.AreEqual(post.y, arrival.y, "level with the post");
				LogAssert.IsTrue(Vector3.Dot((arrival - post).normalized, street) > 0.999f, "straight out to the street");
				Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
				LogAssert.IsTrue(Vector3.Dot(facing, -street) > 0.999f, $"looking back at the post: {yaw}");
				for (int slot = 0; slot < 36; slot++)
				{
					Vector3 spot = arrival + Quaternion.Euler(0f, slot * 10f, 0f) * Vector3.forward * 1.6f;
					LogAssert.IsFalse(land.Contains(new Vector3(spot.x, land.center.y, spot.z)), $"a party's whole ring is off the land (post {fromCentre} m out, slot {slot})");
				}
			}
		}

		[Test]
		public void TheDetailsCache_HarvestsItsOwnScenesPlots_OnTheGround_SortedByKey()
		{
			Scene scene = EditorSceneManager.NewPreviewScene();
			Scene other = EditorSceneManager.NewPreviewScene();
			TerrainData ground = null;
			try
			{
				ground = new TerrainData() { heightmapResolution = 33, size = new Vector3(200f, 50f, 200f) };
				GameObject terrain = Terrain.CreateTerrainGameObject(ground);
				terrain.transform.position = new Vector3(0f, 7f, 0f);
				SceneManager.MoveGameObjectToScene(terrain, scene);

				Lay(scene, "lot_b", new Vector3(60f, 9f, 60f));
				Lay(scene, "lot_a", new Vector3(120f, 9f, 60f));
				Lay(scene, "", new Vector3(20f, 9f, 60f));
				Lay(other, "lot_other", new Vector3(60f, 9f, 60f));

				List<ScenePlotDetails> plots = WorldSceneDetailsCacheReader.HarvestPlots(scene);
				LogAssert.AreEqual(2, plots.Count, "its own plots, and none without a key");
				LogAssert.AreEqual("lot_a", plots[0].Key);
				LogAssert.AreEqual("lot_b", plots[1].Key);
				LogAssert.AreEqual(new Vector3(60f, 9f, 60f), plots[1].Position, "the post where it stands");
				LogAssert.IsTrue(plots[1].ArrivalPosition.z > 60f + 8f, "in front of it, past the edge");
				LogAssert.IsTrue(Mathf.Abs(plots[1].ArrivalPosition.y - 7f) < 0.5f, $"on the ground, not at the post's height: {plots[1].ArrivalPosition.y}");
			}
			finally
			{
				EditorSceneManager.ClosePreviewScene(scene);
				EditorSceneManager.ClosePreviewScene(other);
				if (ground != null)
				{
					Object.DestroyImmediate(ground);
				}
			}
		}

		private static void Lay(Scene scene, string key, Vector3 post)
		{
			var go = new GameObject("Plot " + key);
			SceneManager.MoveGameObjectToScene(go, scene);
			go.transform.position = post;
			go.AddComponent<PlotFoundation>().EditorConfigure(key, 0, new Vector2(16f, 16f), 12f, Vector3.zero);
		}
	}
}
