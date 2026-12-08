using System.Collections;
using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests.PlayMode
{
	/// <summary>
	/// The prop collider streamer: colliders round a focus appear at once, none far from it, and moving the focus
	/// empties the cells it left (back to the pool) and fills the ones it reached.
	/// </summary>
	public class PropColliderStreamerPlayModeTests
	{
		/// <summary>
		/// Far from the origin, on whole cells: harness tests earlier in a run leave characters near the origin, and each is a
		/// focus whose own collision would hold this test's cells.
		/// </summary>
		private static readonly Vector3 Far = new Vector3(4096f, 0f, 4096f);

		private GameObject owner, focus;
		private ScenePropCollisionSet set;
		private Mesh cube;

		[SetUp]
		public void SetUp()
		{
			// A unit cube for the collision mesh, and one prop every 32 m along x out to 1 km.
			GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
			cube = primitive.GetComponent<MeshFilter>().sharedMesh;
			Object.DestroyImmediate(primitive);
			set = ScriptableObject.CreateInstance<ScenePropCollisionSet>();
			set.Source = "Test";
			set.Prototypes = new[] { new ScenePropCollisionSet.Prototype { Mesh = cube, Layer = 0 } };
			var instances = new List<ScenePropCollisionSet.Instance>();
			for (int i = 0; i < 32; i++)
			{
				instances.Add(new ScenePropCollisionSet.Instance { Prototype = 0, Position = Far + new Vector3(i * 32f + 16f, 0f, 16f), Rotation = Quaternion.identity, Scale = Vector3.one * 2f });
			}
			set.Instances = instances.ToArray();
			owner = new GameObject("Prop Colliders");
			owner.SetActive(false);
			owner.AddComponent<ScenePropColliders>().Sets.Add(set);
			owner.SetActive(true);
			focus = new GameObject("Focus");
		}

		[TearDown]
		public void TearDown()
		{
			PropColliderStreamer.RemoveFocus(focus.transform);
			Object.DestroyImmediate(owner);
			Object.DestroyImmediate(focus);
			Object.DestroyImmediate(set);
		}

		private static int CollidersNear(Vector3 at, float radius)
		{
			return Physics.OverlapSphere(at, radius).Length;
		}

		[UnityTest]
		public IEnumerator CollidersFollowTheFocus()
		{
			focus.transform.position = Far + new Vector3(16f, 0f, 16f);
			PropColliderStreamer.AddFocus(focus.transform, 100f);
			// The cells right round it are filled at once, before any frame.
			Assert.That(CollidersNear(Far + new Vector3(16f, 0f, 16f), 2f), Is.EqualTo(1), "the prop at the focus collides immediately");
			yield return new WaitForSeconds(PropColliderStreamer.TickSeconds * 3f);
			Assert.That(CollidersNear(Far + new Vector3(80f, 0f, 16f), 2f), Is.EqualTo(1), "props within the radius collide");
			Assert.That(CollidersNear(Far + new Vector3(496f, 0f, 16f), 2f), Is.EqualTo(0), "props far away do not exist in physics");
			int placed = PropColliderStreamer.ActiveCount;
			Assert.That(placed, Is.InRange(3, 6), "only the cells within 100 m");

			// Move half a kilometre: the old cells empty, the new ones fill.
			focus.transform.position = Far + new Vector3(496f, 0f, 16f);
			yield return new WaitForSeconds(PropColliderStreamer.TickSeconds * 3f);
			Assert.That(CollidersNear(Far + new Vector3(496f, 0f, 16f), 2f), Is.EqualTo(1));
			Assert.That(CollidersNear(Far + new Vector3(16f, 0f, 16f), 2f), Is.EqualTo(0), "left behind, back in the pool");
			Assert.That(PropColliderStreamer.ActiveCount, Is.InRange(5, 9));
		}

		/// <summary>A second loaded copy of the scene: the same baked sets, its own physics.</summary>
		private GameObject CopyOf(out Scene scene)
		{
			scene = SceneManager.CreateScene("Copy " + System.Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
			var copy = new GameObject("Prop Colliders");
			SceneManager.MoveGameObjectToScene(copy, scene);
			copy.SetActive(false);
			copy.AddComponent<ScenePropColliders>().Sets.Add(set);
			copy.SetActive(true);
			return copy;
		}

		private static int CollidersNear(Scene scene, Vector3 at, float radius)
		{
			return scene.GetPhysicsScene().OverlapSphere(at, radius, new Collider[8], ~0, QueryTriggerInteraction.UseGlobal);
		}

		[UnityTest]
		public IEnumerator CopiesOfASceneShareTheirCollisionAndKeepTheirOwnColliders()
		{
			Vector3 at = Far + new Vector3(16f, 0f, 16f);
			int layouts = PropColliderStreamer.LayoutCount, baked = PropColliderStreamer.BakedCount;
			GameObject other = CopyOf(out Scene copy);
			var visitor = new GameObject("Visitor");
			visitor.transform.position = at;
			SceneManager.MoveGameObjectToScene(visitor, copy);
			Assert.That(PropColliderStreamer.LayoutCount, Is.EqualTo(layouts), "the copy uses the layout of the one already loaded");

			focus.transform.position = at;
			PropColliderStreamer.AddFocus(focus.transform, 40f);
			int one = PropColliderStreamer.BakedCount - baked;
			Assert.That(one, Is.GreaterThan(0));
			Assert.That(CollidersNear(copy, at, 2f), Is.EqualTo(0), "nobody is in the copy yet");
			PropColliderStreamer.AddFocus(visitor.transform, 40f);
			Assert.That(CollidersNear(copy, at, 2f), Is.EqualTo(1), "its own collider, at once");
			Assert.That(PropColliderStreamer.BakedCount - baked, Is.EqualTo(one), "cooked once for both");

			// The first leaves: the copy's collision stands.
			PropColliderStreamer.RemoveFocus(focus.transform);
			yield return new WaitForSeconds(PropColliderStreamer.TickSeconds * 3f);
			Assert.That(CollidersNear(at, 2f), Is.EqualTo(0));
			Assert.That(CollidersNear(copy, at, 2f), Is.EqualTo(1));

			// The scene the collision was first read for unloads: still nothing changes in the copy.
			Object.DestroyImmediate(owner);
			Assert.That(CollidersNear(copy, at, 2f), Is.EqualTo(1));
			visitor.transform.position = Far + new Vector3(496f, 0f, 16f);
			yield return new WaitForSeconds(PropColliderStreamer.TickSeconds * 3f);
			Assert.That(CollidersNear(copy, Far + new Vector3(496f, 0f, 16f), 2f), Is.EqualTo(1), "and it goes on streaming");
			Assert.That(CollidersNear(copy, at, 2f), Is.EqualTo(0));

			PropColliderStreamer.RemoveFocus(visitor.transform);
			Object.DestroyImmediate(other);
			Assert.That(PropColliderStreamer.LayoutCount, Is.EqualTo(layouts - 1), "the last copy takes the layout with it");
			yield return SceneManager.UnloadSceneAsync(copy);
		}

		[UnityTest]
		public IEnumerator PropsInAnyOrderFillTheSameChunks()
		{
			// The bake writes props chunk by chunk; a set that does not (alternating ends, with a prop of no mesh between) is the same scenery.
			ScenePropCollisionSet.Instance[] sorted = set.Instances;
			var mixed = new List<ScenePropCollisionSet.Instance>();
			for (int i = 0; i < sorted.Length / 2; i++)
			{
				mixed.Add(sorted[i]);
				mixed.Add(new ScenePropCollisionSet.Instance { Prototype = 7, Position = sorted[i].Position, Rotation = Quaternion.identity, Scale = Vector3.one });
				mixed.Add(sorted[sorted.Length - 1 - i]);
			}
			Object.DestroyImmediate(owner);
			set.Instances = mixed.ToArray();
			owner = new GameObject("Prop Colliders");
			owner.SetActive(false);
			owner.AddComponent<ScenePropColliders>().Sets.Add(set);
			owner.SetActive(true);
			focus.transform.position = Far + new Vector3(16f, 0f, 16f);
			PropColliderStreamer.AddFocus(focus.transform, 2000f);
			yield return new WaitForSeconds(PropColliderStreamer.TickSeconds * 6f);
			for (int i = 0; i < sorted.Length; i++)
			{
				Assert.That(CollidersNear(sorted[i].Position, 2f), Is.EqualTo(1), "prop " + i);
			}
		}
	}
}
