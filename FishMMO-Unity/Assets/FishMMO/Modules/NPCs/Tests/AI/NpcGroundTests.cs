using NUnit.Framework;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// An NPC's body stands on the real ground under its NavMesh point, not on the NavMesh's simplified surface, which floats
	/// over dips and sinks into hills.
	/// </summary>
	public class NpcGroundTests
	{
		private GameObject ground;
		private GameObject capsule;

		[TearDown]
		public void TearDown()
		{
			if (ground != null)
			{
				Object.DestroyImmediate(ground);
			}
			if (capsule != null)
			{
				Object.DestroyImmediate(capsule);
			}
		}

		private void MakeGround(float top)
		{
			ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
			ground.layer = 0;
			ground.transform.position = new Vector3(0f, top - 0.5f, 0f);
			ground.transform.localScale = new Vector3(20f, 1f, 20f);
			Physics.SyncTransforms();
		}

		[Test]
		public void TheMask_NeverHoldsTheCharacterLayer()
		{
			int mask = NpcGround.BuildMask(1 << 0 | 1 << 7, 6);
			Assert.AreEqual(1 << 0 | 1 << 7, mask);
			Assert.AreEqual(0, NpcGround.BuildMask(0, 6) & (1 << 6), "With no named solid layers the default layers are read, still without characters.");
			Assert.AreEqual(1 << 0, NpcGround.BuildMask(1 << 0 | 1 << 6, 6));
			Assert.AreEqual(1 << 0, NpcGround.BuildMask(1 << 0, -1), "No Player layer: nothing to take out.");
		}

		[Test]
		public void AHillAboveTheMesh_LiftsTheBody()
		{
			MakeGround(0.8f);
			Vector3 settled = NpcGround.Settle(Physics.defaultPhysicsScene, new Vector3(1f, 0f, 2f));
			Assert.AreEqual(0.8f, settled.y, 1e-3f);
			Assert.AreEqual(1f, settled.x);
			Assert.AreEqual(2f, settled.z);
		}

		[Test]
		public void ADipBelowTheMesh_LowersTheBody()
		{
			MakeGround(-0.9f);
			Vector3 settled = NpcGround.Settle(Physics.defaultPhysicsScene, new Vector3(0f, 0f, 0f));
			Assert.AreEqual(-0.9f, settled.y, 1e-3f);
		}

		[Test]
		public void NoGroundInReach_KeepsTheMeshHeight()
		{
			MakeGround(-5f);
			Vector3 settled = NpcGround.Settle(Physics.defaultPhysicsScene, new Vector3(0f, 0f, 0f));
			Assert.AreEqual(0f, settled.y);
		}

		[Test]
		public void ACharacterOverhead_IsNotGround()
		{
			MakeGround(0f);
			int playerLayer = LayerMask.NameToLayer("Player");
			if (playerLayer < 0)
			{
				Assert.Ignore("This project has no Player layer.");
			}
			capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
			capsule.layer = playerLayer;
			capsule.transform.position = new Vector3(0f, 1.2f, 0f);
			capsule.transform.localScale = new Vector3(1f, 0.25f, 1f);
			Physics.SyncTransforms();

			Vector3 settled = NpcGround.Settle(Physics.defaultPhysicsScene, new Vector3(0f, 0f, 0f));
			Assert.AreEqual(0f, settled.y, 1e-3f);
		}
	}
}
