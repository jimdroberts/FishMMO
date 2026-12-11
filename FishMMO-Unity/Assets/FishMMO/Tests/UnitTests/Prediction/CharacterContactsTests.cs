using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Whether keeping characters out of contact pairs (<see cref="CharacterContacts"/>) changes any query's answer: one world,
	/// every query asked with its characters' bodies as made, again with them dropped, and again with them put back, each answer
	/// compared in order with every hit's place, point, normal and distance. Two worlds are never compared: two built alike
	/// were found to answer in different orders and in the last bits of their points with nothing dropped at all.
	/// </summary>
	[TestFixture]
	public class CharacterContactsTests
	{
		private const int Characters = 60;
		private const int Others = 8;
		private const int Steps = 30;
		private const int QueriesPerStep = 40;

		/// <summary>One world: its scene and everything in it, in the order it was made.</summary>
		private sealed class World
		{
			public Scene Scene;
			public PhysicsScene Physics;
			public readonly List<Collider> Shapes = new List<Collider>();
			public readonly List<Transform> Characters = new List<Transform>();
			public readonly List<Rigidbody> Bodies = new List<Rigidbody>();
			public readonly List<Transform> Others = new List<Transform>();

			/// <summary>A collider's place in <see cref="Shapes"/>, the same in both worlds; -1 for none.</summary>
			public int Index(Collider collider) => collider == null ? -1 : Shapes.IndexOf(collider);
		}

		private static World Build()
		{
			var world = new World { Scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene() };
			world.Physics = world.Scene.GetPhysicsScene();
			GameObject Make(string name, int layer, Vector3 position)
			{
				var go = new GameObject(name) { layer = layer };
				SceneManager.MoveGameObjectToScene(go, world.Scene);
				go.transform.position = position;
				return go;
			}
			int ground = LayerMask.NameToLayer("Ground");
			BoxCollider floor = Make("ground", ground >= 0 ? ground : 0, new Vector3(0f, -0.5f, 0f)).AddComponent<BoxCollider>();
			floor.size = new Vector3(100f, 1f, 100f);
			world.Shapes.Add(floor);
			var random = new System.Random(11);
			for (int i = 0; i < 8; i++)
			{
				BoxCollider wall = Make("wall " + i, 0, new Vector3(Next(random, -20f, 20f), 1f, Next(random, -20f, 20f))).AddComponent<BoxCollider>();
				wall.size = new Vector3(Next(random, 0.5f, 4f), 2f, Next(random, 0.5f, 4f));
				world.Shapes.Add(wall);
			}
			for (int i = 0; i < 4; i++)
			{
				BoxCollider volume = Make("volume " + i, 0, new Vector3(Next(random, -15f, 15f), 1f, Next(random, -15f, 15f))).AddComponent<BoxCollider>();
				volume.size = new Vector3(6f, 3f, 6f);
				volume.isTrigger = true;
				world.Shapes.Add(volume);
			}
			for (int i = 0; i < Characters; i++)
			{
				// As a player character: a capsule and a kinematic Rigidbody on its root.
				GameObject character = Make("character " + i, 0, Vector3.zero);
				CapsuleCollider capsule = character.AddComponent<CapsuleCollider>();
				capsule.radius = 0.3f;
				capsule.height = 1.6f;
				capsule.center = new Vector3(0f, 0.8f, 0f);
				Rigidbody body = character.AddComponent<Rigidbody>();
				body.isKinematic = true;
				body.useGravity = false;
				world.Shapes.Add(capsule);
				world.Characters.Add(character.transform);
				world.Bodies.Add(body);
			}
			for (int i = 0; i < Others; i++)
			{
				// As an ability object: a small kinematic body that is not a character.
				GameObject other = Make("other " + i, 0, Vector3.zero);
				world.Shapes.Add(other.AddComponent<SphereCollider>());
				other.AddComponent<Rigidbody>().isKinematic = true;
				world.Others.Add(other.transform);
			}
			return world;
		}

		private static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

		private static Vector3 Point(System.Random random, float reach, float low, float high) =>
			new Vector3(Next(random, -reach, reach), Next(random, low, high), Next(random, -reach, reach));

		private static void Close(World world)
		{
			if (world != null)
			{
				foreach (Rigidbody body in world.Bodies)
				{
					CharacterContacts.Restore(body);
				}
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(world.Scene);
			}
		}

		/// <summary>
		/// Dropping the characters' bodies, which are already in the scene as the switch finds them, and putting them back change
		/// no answer of any query: the same hits in the same order, to the last bit. Asking twice with nothing changed is the control.
		/// </summary>
		[Test]
		public void DroppingAndRestoringBodies_ChangesNoAnswer()
		{
			World world = Build();
			try
			{
				Physics.SyncTransforms();
				if (world.Physics.OverlapSphere(Vector3.zero, 200f, new Collider[256], ~0, QueryTriggerInteraction.Collide) == 0)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}

				var moves = new System.Random(5);
				var asks = new System.Random(7);
				var seeds = new int[QueriesPerStep];
				var made = new string[QueriesPerStep + 1];
				int characterHits = 0;
				for (int step = 0; step < Steps; step++)
				{
					// Most characters crowd the middle, as a fight does.
					for (int i = 0; i < Characters; i++)
					{
						if (step == 0 || moves.Next(3) == 0)
						{
							float reach = i % 4 == 0 ? 25f : 4f;
							world.Characters[i].SetPositionAndRotation(Point(moves, reach, 0f, i % 10 == 0 ? 3f : 0f),
								Quaternion.Euler(0f, Next(moves, 0f, 360f), 0f));
						}
					}
					for (int i = 0; i < Others; i++)
					{
						world.Others[i].position = Point(moves, 6f, 0.2f, 2f);
					}
					Physics.SyncTransforms();
					// The occasional full step a SyncOnly server still takes, where the pairs are made: dropped through every other one.
					bool droppedThroughStep = step % 10 == 9;
					if (step % 5 == 4)
					{
						if (droppedThroughStep)
						{
							DropAll(world);
						}
						world.Physics.Simulate(0.05f);
						if (droppedThroughStep)
						{
							RestoreAll(world);
							Physics.SyncTransforms();
						}
					}
					for (int q = 0; q < QueriesPerStep; q++)
					{
						seeds[q] = asks.Next();
						made[q] = Ask(world, new System.Random(seeds[q]), out int hitCharacters);
						characterHits += hitCharacters;
					}
					made[QueriesPerStep] = AskBatch(world, new System.Random(step));

					AskAgain(world, seeds, made, step, "asked again, nothing changed");
					DropAll(world);
					Physics.SyncTransforms();
					AskAgain(world, seeds, made, step, "the characters dropped");
					RestoreAll(world);
					Physics.SyncTransforms();
					AskAgain(world, seeds, made, step, "the characters put back");
				}
				Assert.Greater(characterHits, Steps * QueriesPerStep / 4, "queries that met characters");
			}
			finally
			{
				Close(world);
			}
		}

		private static void DropAll(World world)
		{
			for (int i = 0; i < world.Bodies.Count; i++)
			{
				CharacterContacts.Drop(world.Bodies[i], world.Shapes[world.Shapes.Count - Others - Characters + i]);
				Assert.AreEqual(CharacterContacts.AllLayers, world.Bodies[i].excludeLayers.value, "dropped");
			}
		}

		private static void RestoreAll(World world)
		{
			foreach (Rigidbody body in world.Bodies)
			{
				CharacterContacts.Restore(body);
				Assert.AreEqual(0, body.excludeLayers.value, "put back as made");
			}
		}

		/// <summary>Every query of the step asked again, and answered as it was first, in order.</summary>
		private static void AskAgain(World world, int[] seeds, string[] made, int step, string state)
		{
			for (int q = 0; q < seeds.Length; q++)
			{
				Assert.AreEqual(made[q], Ask(world, new System.Random(seeds[q]), out _), $"step {step}, query {q}, {state}");
			}
			Assert.AreEqual(made[seeds.Length], AskBatch(world, new System.Random(step)), $"step {step}, batched commands, {state}");
		}

		/// <summary>One random query, written out: every hit's place, point, normal and distance, in the order returned.</summary>
		private static string Ask(World world, System.Random random, out int hitCharacters)
		{
			var text = new System.Text.StringBuilder();
			hitCharacters = 0;
			int kind = random.Next(9);
			int mask = random.Next(4) == 0 ? 1 : ~0;
			QueryTriggerInteraction triggers = random.Next(2) == 0 ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
			Vector3 from = Point(random, 20f, 0.2f, 4f);
			Vector3 direction = (Point(random, 20f, 0f, 2f) - from).normalized;
			if (direction == Vector3.zero)
			{
				direction = Vector3.forward;
			}
			float distance = Next(random, 2f, 40f);
			float radius = Next(random, 0.1f, 2f);
			Vector3 half = new Vector3(Next(random, 0.2f, 3f), Next(random, 0.2f, 2f), Next(random, 0.2f, 3f));
			Quaternion turn = Quaternion.Euler(0f, Next(random, 0f, 360f), 0f);
			var rays = new RaycastHit[128];
			var shapes = new Collider[128];
			int count;
			text.Append(kind).Append(':');
			switch (kind)
			{
				case 0:
					if (world.Physics.Raycast(from, direction, out RaycastHit first, distance, mask, triggers))
					{
						Write(text, world, first, ref hitCharacters);
					}
					return text.ToString();
				case 1:
					count = world.Physics.Raycast(from, direction, rays, distance, mask, triggers);
					break;
				case 2:
					if (world.Physics.SphereCast(from, radius, direction, out RaycastHit sphereFirst, distance, mask, triggers))
					{
						Write(text, world, sphereFirst, ref hitCharacters);
					}
					return text.ToString();
				case 3:
					count = world.Physics.SphereCast(from, radius, direction, rays, distance, mask, triggers);
					break;
				case 4:
					count = world.Physics.CapsuleCast(from, from + Vector3.up * 1.2f, radius, direction, rays, distance, mask, triggers);
					break;
				case 5:
					count = world.Physics.BoxCast(from, half, direction, rays, turn, distance, mask, triggers);
					break;
				case 6:
					count = world.Physics.OverlapSphere(from, radius * 3f, shapes, mask, triggers);
					return Write(text, world, shapes, count, ref hitCharacters);
				case 7:
					count = world.Physics.OverlapBox(from, half * 2f, shapes, turn, mask, triggers);
					return Write(text, world, shapes, count, ref hitCharacters);
				default:
					count = world.Physics.OverlapCapsule(from, from + direction * 3f, radius, shapes, mask, triggers);
					return Write(text, world, shapes, count, ref hitCharacters);
			}
			for (int i = 0; i < count; i++)
			{
				Write(text, world, rays[i], ref hitCharacters);
			}
			return text.ToString();
		}

		/// <summary>A batch of ray and box commands on the job workers, as the server's batched queries ask.</summary>
		private static string AskBatch(World world, System.Random random)
		{
			const int count = 16, maxHits = 8;
			var rays = new NativeArray<RaycastCommand>(count, Allocator.TempJob);
			var rayHits = new NativeArray<RaycastHit>(count * maxHits, Allocator.TempJob);
			var boxes = new NativeArray<OverlapBoxCommand>(count, Allocator.TempJob);
			var boxHits = new NativeArray<ColliderHit>(count * maxHits, Allocator.TempJob);
			try
			{
				var parameters = new QueryParameters(~0, false, QueryTriggerInteraction.Collide, false);
				for (int i = 0; i < count; i++)
				{
					Vector3 from = Point(random, 15f, 0.3f, 2f);
					Vector3 direction = (Point(random, 15f, 0.3f, 2f) - from).normalized;
					rays[i] = new RaycastCommand(world.Physics, from, direction == Vector3.zero ? Vector3.forward : direction, parameters, 30f);
					boxes[i] = new OverlapBoxCommand(world.Physics, from, new Vector3(2f, 1f, 2f), Quaternion.identity, parameters);
				}
				RaycastCommand.ScheduleBatch(rays, rayHits, 1, maxHits).Complete();
				OverlapBoxCommand.ScheduleBatch(boxes, boxHits, 1, maxHits).Complete();
				var text = new System.Text.StringBuilder();
				int ignored = 0;
				for (int i = 0; i < rayHits.Length; i++)
				{
					Write(text, world, rayHits[i], ref ignored);
				}
				for (int i = 0; i < boxHits.Length; i++)
				{
					text.Append(world.Index(boxHits[i].collider)).Append(' ');
				}
				return text.ToString();
			}
			finally
			{
				rays.Dispose();
				rayHits.Dispose();
				boxes.Dispose();
				boxHits.Dispose();
			}
		}

		private static void Write(System.Text.StringBuilder text, World world, RaycastHit hit, ref int hitCharacters)
		{
			int index = world.Index(hit.collider);
			if (index >= world.Shapes.Count - Others - Characters && index < world.Shapes.Count - Others)
			{
				hitCharacters++;
			}
			text.Append(index).Append('@').Append(Bits(hit.point)).Append('/').Append(Bits(hit.normal)).Append('/')
				.Append(System.BitConverter.SingleToInt32Bits(hit.distance)).Append(' ');
		}

		private static string Write(System.Text.StringBuilder text, World world, Collider[] shapes, int count, ref int hitCharacters)
		{
			for (int i = 0; i < count; i++)
			{
				int index = world.Index(shapes[i]);
				if (index >= world.Shapes.Count - Others - Characters && index < world.Shapes.Count - Others)
				{
					hitCharacters++;
				}
				text.Append(index).Append(' ');
			}
			return text.ToString();
		}

		private static string Bits(Vector3 v) =>
			$"{System.BitConverter.SingleToInt32Bits(v.x)},{System.BitConverter.SingleToInt32Bits(v.y)},{System.BitConverter.SingleToInt32Bits(v.z)}";

		/// <summary>A dropped body is put back as it was made; dropping twice or restoring one never dropped does nothing.</summary>
		[Test]
		public void ABody_IsPutBack_AsItWas()
		{
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			int before = CharacterContacts.DroppedCount;
			try
			{
				var go = new GameObject("character");
				SceneManager.MoveGameObjectToScene(go, scene);
				CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
				Rigidbody body = go.AddComponent<Rigidbody>();
				body.isKinematic = true;
				body.excludeLayers = 1 << 4;

				CharacterContacts.Restore(body);
				Assert.AreEqual(1 << 4, body.excludeLayers.value, "never dropped: untouched");
				CharacterContacts.Drop(body, capsule);
				CharacterContacts.Drop(body, capsule);
				Assert.IsTrue(CharacterContacts.IsDropped(body));
				Assert.AreEqual(before + 1, CharacterContacts.DroppedCount, "listed once");
				Assert.AreEqual(CharacterContacts.AllLayers, body.excludeLayers.value);
				CharacterContacts.Restore(body);
				Assert.IsFalse(CharacterContacts.IsDropped(body));
				Assert.AreEqual(before, CharacterContacts.DroppedCount);
				Assert.AreEqual(1 << 4, body.excludeLayers.value, "what it had");
			}
			finally
			{
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}

		/// <summary>
		/// The check finds a dropped character where the sync put it, and counts one whose excluded layers somebody else changed.
		/// Only in Check, and dropping itself waits for a server that reads no trigger callbacks.
		/// </summary>
		[Test]
		public void TheCheck_FindsDroppedCharacters_WhereTheyStand()
		{
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			CharacterContactMode modeBefore = CharacterContacts.Mode;
			bool pollBefore = SceneTeleporter.PollWithoutPhysics;
			var bodies = new List<Rigidbody>();
			try
			{
				SceneTeleporter.PollWithoutPhysics = false;
				CharacterContacts.Mode = CharacterContactMode.Check;
				Assert.IsFalse(CharacterContacts.Dropping, "a server that reads trigger callbacks keeps every pair");
				SceneTeleporter.PollWithoutPhysics = true;
				Assert.IsTrue(CharacterContacts.Dropping);

				for (int i = 0; i < 3; i++)
				{
					var go = new GameObject("character " + i);
					SceneManager.MoveGameObjectToScene(go, scene);
					go.transform.position = new Vector3(i * 0.4f, 0f, 0f);
					CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
					Rigidbody body = go.AddComponent<Rigidbody>();
					body.isKinematic = true;
					CharacterContacts.Drop(body, capsule);
					bodies.Add(body);
				}
				Physics.SyncTransforms();
				if (scene.GetPhysicsScene().OverlapSphere(Vector3.zero, 5f, new Collider[8], ~0, QueryTriggerInteraction.Collide) == 0)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}

				long asked = CharacterContacts.Checked, missed = CharacterContacts.Missed;
				CharacterContacts.CheckSome();
				Assert.GreaterOrEqual(CharacterContacts.Checked - asked, 3L, "every dropped body asked for");
				Assert.AreEqual(0L, CharacterContacts.Missed - missed, "found where they stand");

				bodies[1].excludeLayers = 0;
				asked = CharacterContacts.Checked;
				CharacterContacts.CheckSome();
				Assert.Greater(CharacterContacts.Checked - asked, 0L);
				Assert.Greater(CharacterContacts.Missed - missed, 0L, "changed by somebody else");
			}
			finally
			{
				foreach (Rigidbody body in bodies)
				{
					CharacterContacts.Restore(body);
				}
				CharacterContacts.Mode = modeBefore;
				SceneTeleporter.PollWithoutPhysics = pollBefore;
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}
	}
}
