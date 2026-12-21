using System;
using System.Reflection;
using FishMMO.Collision;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The colliders a scene copy's collision world holds are the ones in the scene, though a root that looks unchanged is not
	/// searched at every gathering.
	/// </summary>
	[TestFixture]
	public class SceneCopyCollectTests
	{
		/// <summary>Rebuilds from one gathering to the next.</summary>
		private const int Gathering = 11;

		private Scene scene;
		private IDisposable shapes;
		private SceneCopyCollisionWorld world;

		[SetUp]
		public void SetUp()
		{
			scene = EditorSceneManager.NewPreviewScene();
			const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			Type shapesType = typeof(SceneCopyCollisionWorld).Assembly.GetType("FishMMO.Collision.ShapeCache") ??
				Array.Find(typeof(SceneCopyCollisionWorld).Assembly.GetTypes(), t => t.Name == "ShapeCache");
			shapes = (IDisposable)Activator.CreateInstance(shapesType, true);
			world = (SceneCopyCollisionWorld)Array.Find(typeof(SceneCopyCollisionWorld).GetConstructors(any), c => c.GetParameters().Length == 2)
				.Invoke(new object[] { scene, shapes });
		}

		[TearDown]
		public void TearDown()
		{
			world.Dispose();
			shapes.Dispose();
			EditorSceneManager.ClosePreviewScene(scene);
		}

		private BoxCollider Box(string name, Transform parent = null)
		{
			var go = new GameObject(name);
			if (parent != null)
			{
				go.transform.SetParent(parent, false);
			}
			else
			{
				SceneManager.MoveGameObjectToScene(go, scene);
			}
			return go.AddComponent<BoxCollider>();
		}

		private void Rebuild(int times)
		{
			for (int i = 0; i < times; i++)
			{
				world.Rebuild();
			}
		}

		private bool Holds(Collider collider) => world.SettledColliders.Contains(collider) || world.MovingColliders.Contains(collider);

		/// <summary>A pooled character's motor holds the worlds it last moved in, long after their scene has closed.</summary>
		[Test]
		public void ADisposedWorld_HoldsNoColliderOrObject()
		{
			BoxCollider house = Box("house");
			Box("shed", house.transform);
			BoxCollider cart = Box("cart");
			Rebuild(1);
			cart.transform.position += Vector3.right;
			Rebuild(1);
			Assert.IsTrue(Holds(house) && Holds(cart));

			world.Dispose();
			foreach (FieldInfo field in typeof(SceneCopyCollisionWorld).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				// The scenes are handles: they hold nothing.
				if (field.Name != "scenes" && field.GetValue(world) is System.Collections.ICollection held && !(held is Array))
				{
					Assert.AreEqual(0, held.Count, field.Name);
				}
			}
		}

		[Test]
		public void ObjectsComingAndGoing_AreSeenAtTheNextGathering()
		{
			BoxCollider house = Box("house");
			BoxCollider tower = Box("tower");
			Rebuild(1);
			Assert.IsTrue(Holds(house) && Holds(tower));

			BoxCollider shed = Box("shed", house.transform);
			BoxCollider late = Box("late");
			Rebuild(Gathering);
			Assert.IsTrue(Holds(shed), "a child added under a root already known");
			Assert.IsTrue(Holds(late), "a new root");

			// As many objects under the root as before: the one gone is what tells.
			Object.DestroyImmediate(shed.gameObject);
			BoxCollider barn = Box("barn", house.transform);
			Rebuild(Gathering);
			Assert.IsTrue(Holds(barn), "one swapped for another");
			Assert.AreEqual(4, world.SettledColliders.Count + world.MovingColliders.Count);

			barn.transform.SetParent(tower.transform, false);
			Rebuild(Gathering);
			Assert.IsTrue(Holds(barn), "moved to another root");
			Assert.AreEqual(4, world.SettledColliders.Count + world.MovingColliders.Count, "held once");

			Object.DestroyImmediate(tower.gameObject);
			Rebuild(Gathering);
			Assert.IsFalse(Holds(barn));
			Assert.AreEqual(2, world.SettledColliders.Count + world.MovingColliders.Count, "the house and the late one");
		}

		[Test]
		public void AColliderAddedToAnObjectAlreadyThere_IsSeenWithinAFewGatherings()
		{
			BoxCollider house = Box("house");
			Rebuild(1);
			SphereCollider added = house.gameObject.AddComponent<SphereCollider>();
			Rebuild(Gathering * 7);
			Assert.IsTrue(Holds(added));
			Assert.IsTrue(Holds(house));
		}

		[Test]
		public void AnUnchangedScene_IsHardlySearched_AndItsWorldIsKept()
		{
			const int roots = 12;
			for (int i = 0; i < roots; i++)
			{
				Box("root " + i);
			}
			Rebuild(1);
			Assert.AreEqual(roots, world.RootSearches, "each once to begin with");
			int version = world.WorldsVersion;
			long builds = world.SettledBuilds;

			Rebuild(Gathering * 12);
			Assert.LessOrEqual(world.RootSearches - roots, roots * 3, "twelve gatherings search each root two or three times");
			Assert.AreEqual(builds, world.SettledBuilds);
			Assert.AreEqual(version, world.WorldsVersion, "nothing changed, so nothing was made again");
		}

		[Test]
		public void AColliderSwitchedOffOrMoved_IsSeenAtTheNextCheck()
		{
			BoxCollider house = Box("house");
			BoxCollider door = Box("door", house.transform);
			Rebuild(2);
			// What switches a collider announces it.
			door.isTrigger = true;
			FishMMO.Shared.ColliderSwitches.Note();
			Rebuild(1);
			Assert.IsFalse(Holds(door), "passable at once");
			door.isTrigger = false;
			FishMMO.Shared.ColliderSwitches.Note();
			Rebuild(1);
			Assert.IsTrue(Holds(door), "solid at once");
			door.gameObject.SetActive(false);
			FishMMO.Shared.ColliderSwitches.Note();
			Rebuild(1);
			Assert.IsFalse(Holds(door), "its object switched off");
			house.transform.position = new Vector3(5f, 0f, 0f);
			Rebuild(1);
			Assert.IsTrue(world.MovingColliders.Contains(house), "moved");
		}

		/// <summary>What switches with no announcement (network objects, animated ones, pooled ability objects) is asked every check.</summary>
		[TestCase(typeof(Nucleus.Integrations.Unity.Systems.NetworkSystemObject))]
		[TestCase(typeof(Animator))]
		public void AColliderUnderSomethingThatSwitchesSilently_IsSeenAtTheNextCheck(Type kind)
		{
			Box("house");
			Transform owner = new GameObject("owner").transform;
			SceneManager.MoveGameObjectToScene(owner.gameObject, scene);
			owner.gameObject.AddComponent(kind);
			BoxCollider body = Box("body", owner);
			Rebuild(12);
			Assert.IsTrue(Holds(body));
			for (int i = 0; i < 9; i++)
			{
				owner.gameObject.SetActive(i % 2 != 0);
				Rebuild(1);
				Assert.AreEqual(i % 2 != 0, Holds(body), "switch " + i);
			}
		}

		/// <summary>Everything in the game that switches a scene's colliders says so, or is asked every check.</summary>
		[TestCase("FishMMO/Shared/Implementation/Entity/WorldSceneDetails/PointsOfInterest/FloatingBoats.cs", 2)]
		[TestCase("FishMMO/Shared/Implementation/Entity/ECA/Actions/DestroyObjectAction.cs", 1)]
		[TestCase("FishMMO/Modules/WorldInteractables/Runtime/Switch/SwitchTargetMover.cs", 1)]
		[TestCase("FishMMO/Modules/WorldInteractables/Runtime/Switch/SwitchTargetObject.cs", 1)]
		[TestCase("FishMMO/Modules/WorldSimulation/Runtime/SceneData/WorldDayNightCycle.cs", 1)]
		public void WhatSwitchesColliders_AnnouncesIt(string file, int announcements)
		{
			string path = System.IO.Path.Combine(Application.dataPath, file);
			if (!System.IO.File.Exists(path))
			{
				Assert.Ignore("The module is not in this project.");
			}
			Assert.AreEqual(announcements, System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(path), @"ColliderSwitches\.Note\(\)").Count);
		}

		[Test]
		public void PlainScenerySwitchedOffOrOn_IsSeenWithinAFewChecks()
		{
			Box("house");
			BoxCollider wall = Box("wall");
			Rebuild(12);
			wall.enabled = false;
			Rebuild(8);
			Assert.IsFalse(Holds(wall));
			wall.enabled = true;
			Rebuild(8);
			Assert.IsTrue(Holds(wall));
			wall.gameObject.SetActive(false);
			Rebuild(8);
			Assert.IsFalse(Holds(wall));
			Object.DestroyImmediate(wall.gameObject);
			Rebuild(Gathering);
			Assert.AreEqual(1, world.SettledColliders.Count + world.MovingColliders.Count);
		}
	}
}
