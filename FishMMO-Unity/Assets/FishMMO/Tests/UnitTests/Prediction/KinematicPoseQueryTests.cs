using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The engine behaviour the rewound stand-ins rest on (<c>RewoundBodies</c>): a kinematic body's position written
	/// through its Rigidbody is where the next query finds it, with no <c>Physics.SyncTransforms</c> in between.
	/// </summary>
	public class KinematicPoseQueryTests
	{
		private Scene scene;

		[SetUp]
		public void OpenScene() => scene = EditorSceneManager.NewPreviewScene();

		[TearDown]
		public void CloseScene() => EditorSceneManager.ClosePreviewScene(scene);

		private CapsuleCollider Body(out Rigidbody body)
		{
			var go = new GameObject("Body");
			SceneManager.MoveGameObjectToScene(go, scene);
			body = go.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.interpolation = RigidbodyInterpolation.None;
			return go.AddComponent<CapsuleCollider>();
		}

		[Test]
		public void APositionWrittenThroughTheRigidbody_IsSeenByTheNextQuery_WithoutASync()
		{
			CapsuleCollider capsule = Body(out Rigidbody body);
			Physics.SyncTransforms();
			PhysicsScene physics = scene.GetPhysicsScene();
			var overlaps = new Collider[4];
			var casts = new RaycastHit[4];
			for (int i = 1; i <= 5; i++)
			{
				var at = new Vector3(i * 20f, 3f, -i * 7f);
				Vector3 before = new Vector3((i - 1) * 20f, i > 1 ? 3f : 0f, -(i - 1) * 7f);
				body.position = at;
				body.rotation = Quaternion.Euler(0f, 40f * i, 0f);
				Assert.AreEqual(1, physics.OverlapSphere(at, 0.2f, overlaps, ~0, QueryTriggerInteraction.Ignore), $"Move {i}: overlap at the new place.");
				Assert.AreSame(capsule, overlaps[0]);
				Assert.AreEqual(0, physics.OverlapSphere(before, 0.2f, overlaps, ~0, QueryTriggerInteraction.Ignore), $"Move {i}: nothing at the old place.");
				Assert.AreEqual(1, physics.SphereCast(at + Vector3.left * 5f, 0.1f, Vector3.right, casts, 10f, ~0, QueryTriggerInteraction.Ignore), $"Move {i}: cast.");
				Assert.AreEqual(4.4f, casts[0].distance, 0.01f, $"Move {i}: cast distance.");
				Assert.Less((capsule.bounds.center - at).magnitude, 0.001f, $"Move {i}: bounds follow.");
			}
		}

		[Test]
		public void ACapsulesDimensions_AreSeenByTheNextQuery_WithoutASync()
		{
			CapsuleCollider capsule = Body(out Rigidbody body);
			Physics.SyncTransforms();
			PhysicsScene physics = scene.GetPhysicsScene();
			var casts = new RaycastHit[4];
			capsule.radius = 1f;
			capsule.height = 4f;
			capsule.center = new Vector3(0f, 2f, 0f);
			body.position = new Vector3(50f, 0f, 0f);
			Assert.AreEqual(1, physics.Raycast(new Vector3(40f, 2f, 0f), Vector3.right, casts, 20f, ~0, QueryTriggerInteraction.Ignore));
			Assert.AreEqual(9f, casts[0].distance, 0.01f);
			Assert.AreEqual(1, physics.Raycast(new Vector3(50f, 10f, 0f), Vector3.down, casts, 20f, ~0, QueryTriggerInteraction.Ignore));
			Assert.AreEqual(6f, casts[0].distance, 0.01f);
		}
	}
}
