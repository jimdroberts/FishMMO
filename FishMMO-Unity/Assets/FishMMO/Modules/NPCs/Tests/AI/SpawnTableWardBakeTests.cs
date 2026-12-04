using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// Pins the town watch through the bake: a spawner's ward (the settlement its NPCs belong to and their duty) and its patrol
	/// loop reach the server's table as copies, and a spawner with neither bakes as it always did.
	/// </summary>
	[TestFixture]
	public class SpawnTableWardBakeTests
	{
		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void DestroyCreated()
		{
			foreach (Object o in created)
			{
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			created.Clear();
		}

		private ObjectSpawner NewAuthoringSpawner(string name)
		{
			var go = new GameObject(name);
			created.Add(go);
			return go.AddComponent<ObjectSpawner>();
		}

		[Test]
		public void ToDefinition_CopiesTheWardAndThePatrolRoute()
		{
			ObjectSpawner spawner = NewAuthoringSpawner("Testford Perimeter Patrol Spawner");
			spawner.Ward = new NPCWardSettings
			{
				Enabled = true,
				WardId = 12,
				WardName = "Testford",
				Centre = new Vector3(10f, 2f, -20f),
				Radius = 45f,
				Duty = NPCWardDuty.Patrol,
			};
			spawner.PatrolRoute = new List<Vector3> { new Vector3(60f, 1f, -20f), new Vector3(10f, 2f, 30f), new Vector3(-40f, 3f, -20f), new Vector3(10f, 1f, -70f) };

			SpawnerDefinition definition = SpawnTableBaker.ToDefinition(spawner, _ => -1);

			Assert.IsTrue(definition.Ward.Enabled);
			Assert.AreEqual(12, definition.Ward.WardId);
			Assert.AreEqual("Testford", definition.Ward.WardName);
			Assert.AreEqual(new Vector3(10f, 2f, -20f), definition.Ward.Centre);
			Assert.AreEqual(45f, definition.Ward.Radius);
			Assert.AreEqual(NPCWardDuty.Patrol, definition.Ward.Duty);
			CollectionAssert.AreEqual(spawner.PatrolRoute, definition.PatrolRoute);

			// Copies: the table must not change when the scene is edited afterwards.
			Assert.AreNotSame(spawner.Ward, definition.Ward);
			Assert.AreNotSame(spawner.PatrolRoute, definition.PatrolRoute);
			spawner.Ward.Duty = NPCWardDuty.Guard;
			spawner.PatrolRoute.Clear();
			Assert.AreEqual(NPCWardDuty.Patrol, definition.Ward.Duty);
			Assert.AreEqual(4, definition.PatrolRoute.Count);
		}

		[Test]
		public void ToDefinition_WithoutAWard_BakesADisabledOneAndNoRoute()
		{
			ObjectSpawner spawner = NewAuthoringSpawner("Wolves");
			spawner.Ward = null;
			spawner.PatrolRoute = null;

			SpawnerDefinition definition = SpawnTableBaker.ToDefinition(spawner, _ => -1);

			Assert.IsNotNull(definition.Ward);
			Assert.IsFalse(definition.Ward.Enabled, "a spawner outside any settlement runs as it always did");
			Assert.AreEqual(NPCWardDuty.None, definition.Ward.Duty);
			Assert.IsNotNull(definition.PatrolRoute);
			Assert.IsEmpty(definition.PatrolRoute);

			Assert.IsFalse(SpawnTableBaker.ToDefinition(NewAuthoringSpawner("Plain"), _ => -1).Ward.Enabled, "the default ward is off");
		}

		[Test]
		public void Validate_FlagsAPatrolWithNoRoute()
		{
			ObjectSpawner spawner = NewAuthoringSpawner("Testford Perimeter Patrol Spawner");
			spawner.tag = ObjectSpawner.EditorOnlyTag;
			spawner.Ward = new NPCWardSettings { Enabled = true, WardId = 1, Duty = NPCWardDuty.Patrol };
			spawner.PatrolRoute = new List<Vector3>();
			var problems = new List<string>();

			SpawnTableBaker.Validate(SceneManager.GetActiveScene(), spawner, problems);

			Assert.IsTrue(problems.Exists(p => p.Contains("no patrol route")), string.Join("\n", problems));

			problems.Clear();
			spawner.PatrolRoute = new List<Vector3> { Vector3.zero, Vector3.forward * 20f, Vector3.right * 20f };
			SpawnTableBaker.Validate(SceneManager.GetActiveScene(), spawner, problems);
			Assert.IsFalse(problems.Exists(p => p.Contains("no patrol route")), string.Join("\n", problems));
		}
	}
}
