using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Doors at rest cost a frame nothing: a mover is stepped only while something is under way, and everything that can
	/// change what it draws wakes it.
	/// </summary>
	[TestFixture]
	public class SwitchMoverFramesTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in made)
			{
				if (go != null)
				{
					Call(go.GetComponent<SwitchTargetMover>(), "OnDisable");
					Object.DestroyImmediate(go);
				}
			}
			made.Clear();
			Assert.AreEqual(0, SwitchMoverFrames.AwakeCount, "a disabled mover leaves the list");
		}

		private static void Call(SwitchTargetMover mover, string method) =>
			typeof(SwitchTargetMover).GetMethod(method, Hidden).Invoke(mover, null);

		private static void Frame() => typeof(SwitchMoverFrames).GetMethod("StepAll", Hidden).Invoke(null, null);

		private static bool IsAwake(SwitchTargetMover mover) =>
			(int)typeof(SwitchTargetMover).GetField("FrameSlot", Hidden).GetValue(mover) >= 0;

		/// <summary>A door that opens by moving one metre up, at once. Edit mode runs no Awake or OnEnable: they are called here.</summary>
		private SwitchTargetMover Door(bool enable = true)
		{
			var go = new GameObject("door");
			made.Add(go);
			var mover = go.AddComponent<SwitchTargetMover>();
			typeof(SwitchTargetMover).GetField("travelSeconds", Hidden).SetValue(mover, 0f);
			typeof(SwitchTargetMover).GetField("openPositionOffset", Hidden).SetValue(mover, Vector3.up);
			Call(mover, "Awake");
			if (enable)
			{
				Call(mover, "OnEnable");
			}
			return mover;
		}

		/// <summary>Creatures are told of a door as it shuts and as it opens, and where it stands shut however it was turned.</summary>
		[Test]
		public void AShutDoor_IsInTheWay_AndAnOpenOneIsNot([Values(false, true)] bool bridge)
		{
			var go = new GameObject("door");
			made.Add(go);
			go.transform.SetPositionAndRotation(new Vector3(900f, 0f, 900f), Quaternion.Euler(0f, 90f, 0f));
			BoxCollider leaf = go.AddComponent<BoxCollider>();
			leaf.center = new Vector3(0f, 1.5f, 0f);
			leaf.size = new Vector3(2f, 3f, 0.2f);
			var mover = go.AddComponent<SwitchTargetMover>();
			void Set(string field, object value) => typeof(SwitchTargetMover).GetField(field, Hidden).SetValue(mover, value);
			Set("travelSeconds", 0f);
			Set("openRotationOffset", bridge ? new Vector3(90f, 0f, 0f) : new Vector3(0f, 90f, 0f));
			Set("solidWhenClosed", new Collider[] { leaf });
			Set("solidWhenOpenToo", bridge);
			Vector3 eye = new Vector3(897f, 1.5f, 900.4f), beyond = new Vector3(903f, 1.5f, 900.4f);
			PhysicsScene here = go.scene.GetPhysicsScene();
			Call(mover, "Awake");
			Call(mover, "OnEnable");
			Assert.AreEqual(!bridge, ShutDoors.Between(here, eye, beyond), "shut; past a raised bridge one can see");
			Unity.Mathematics.float3 step = new Vector3(903f, 0f, 900.4f);
			Assert.IsTrue(ShutDoors.Leaves[0].Holds(new Vector3(897f, 0f, 900.4f), ref step, 0.4f, 1.8f), "nobody walks through");
			mover.SnapTo(true);
			Assert.AreEqual(0, ShutDoors.Leaves.Count, "open");
			mover.SnapTo(false);
			Assert.AreEqual(1, ShutDoors.Leaves.Count, "shut again");
			Call(mover, "OnDisable");
			Assert.AreEqual(1, ShutDoors.Leaves.Count, "parked, as shut as before");
			Object.DestroyImmediate(go);
			made.Remove(go);
			var other = new GameObject("other door");
			ShutDoors.Shut(other, new DoorLeaf[0]);
			Assert.AreEqual(0, ShutDoors.Leaves.Count, "gone");
			ShutDoors.Open(other);
			Object.DestroyImmediate(other);
		}

		[Test]
		public void ADoorAtRest_LeavesTheFrameList()
		{
			SwitchTargetMover door = Door();
			Assert.IsTrue(IsAwake(door), "looked at once after it is enabled");
			Frame();
			Assert.IsFalse(IsAwake(door));
			Assert.AreEqual(0, SwitchMoverFrames.AwakeCount);
		}

		[Test]
		public void EveryChange_WakesIt_AndItIsDrawn()
		{
			SwitchTargetMover door = Door();
			Frame();

			door.Activate(null);
			Assert.IsTrue(IsAwake(door), "activated");
			Frame();
			Assert.AreEqual(1f, door.transform.localPosition.y, 1e-5f);
			Assert.IsFalse(IsAwake(door));

			door.Deactivate(null);
			Assert.IsTrue(IsAwake(door), "deactivated");
			Frame();
			Assert.AreEqual(0f, door.transform.localPosition.y, 1e-5f);

			door.SetState(true, 100u, 0f, 0u);
			Assert.IsTrue(IsAwake(door), "told its state");
			Frame();
			Assert.AreEqual(1f, door.transform.localPosition.y, 1e-5f);

			door.SnapTo(false);
			Assert.IsTrue(IsAwake(door), "snapped");
			Frame();
			Assert.AreEqual(0f, door.transform.localPosition.y, 1e-5f);
			Assert.IsFalse(IsAwake(door));
		}

		private const double Delta = 1.0 / 30.0;

		/// <summary>One tick's poses: on a server, which only goes forward, or on a client, which may replay.</summary>
		private static void Tick(uint tick, bool server) =>
			typeof(TickPoser).GetMethod("PoseAll", Hidden, null, new[] { typeof(uint), typeof(double), typeof(bool) }, null)
				.Invoke(null, new object[] { tick, Delta, server });

		private static bool IsPosed(SwitchTargetMover mover) =>
			((List<ITickPosed>)typeof(TickPoser).GetField("all", Hidden).GetValue(null)).Contains(mover);

		/// <summary>A server stops posing a door that rests, and poses it again from the tick after anything changes it.</summary>
		[Test]
		public void AServer_PosesADoorOnlyWhileItsStateIsChanging()
		{
			SwitchTargetMover door = Door();
			Assert.IsTrue(IsPosed(door));
			Tick(10u, true);
			Assert.IsFalse(IsPosed(door), "shut since before anyone watched");

			door.SetState(true, 20u, 0f, 0u);
			Assert.IsTrue(IsPosed(door), "opened");
			Tick(19u, true);
			Assert.IsTrue(IsPosed(door), "the change is still ahead of this tick");
			Tick(20u, true);
			Assert.IsFalse(IsPosed(door), "open and at rest: an open door blocks nothing");

			door.SetState(false, 30u, 1f, 0u);
			Tick(30u, true);
			Assert.IsTrue(IsPosed(door), "shut, but not yet found clear");
			door.SetState(false, 30u, 1f, 33u);
			Tick(32u, true);
			Assert.IsTrue(IsPosed(door), "solid only from the next tick");
			Tick(33u, true);
			Assert.IsFalse(IsPosed(door));

			door.SnapTo(true);
			Assert.IsTrue(IsPosed(door), "snapped");
		}

		/// <summary>A client replays earlier ticks, so it keeps every door; and a process that was a server takes its resting ones back.</summary>
		[Test]
		public void AClient_PosesEveryDoorEveryTick()
		{
			SwitchTargetMover door = Door();
			Tick(10u, false);
			Tick(11u, false);
			Assert.IsTrue(IsPosed(door));

			Tick(12u, true);
			Assert.IsFalse(IsPosed(door));
			Tick(13u, false);
			Assert.IsTrue(IsPosed(door));
		}

		[Test]
		public void AReplayOfEarlierTicks_WakesASleepingDoor_AndTheNextFramePutsItBack()
		{
			SwitchTargetMover door = Door();
			door.SetState(true, 100u, 0f, 0u);
			Frame();
			Assert.IsFalse(IsAwake(door), "open and at rest");

			// A reconcile replays tick 50, before the door opened: it stands shut and solid for that tick.
			Assert.IsTrue(door.PoseForTick(50u, 1.0 / 30.0));
			Assert.AreEqual(0f, door.transform.localPosition.y, 1e-5f);
			Assert.IsTrue(IsAwake(door));
			// The live tick again: an open door blocks nothing, so its drawn pose is left to the frame.
			door.PoseForTick(200u, 1.0 / 30.0);
			Frame();
			Assert.AreEqual(1f, door.transform.localPosition.y, 1e-5f, "left drawn shut by the replay");
			Assert.IsFalse(IsAwake(door));
		}

		[Test]
		public void ADisabledDoor_IsNeverListed_AndIsLookedAtWhenEnabled()
		{
			SwitchTargetMover door = Door(enable: false);
			door.Activate(null);
			Assert.IsFalse(IsAwake(door));
			Call(door, "OnEnable");
			Assert.IsTrue(IsAwake(door));
			Frame();
			Assert.AreEqual(1f, door.transform.localPosition.y, 1e-5f);
		}

		[Test]
		public void LeavingTheList_KeepsTheOthersOnIt()
		{
			SwitchTargetMover first = Door();
			SwitchTargetMover second = Door();
			SwitchTargetMover third = Door();
			Assert.AreEqual(3, SwitchMoverFrames.AwakeCount);

			Call(first, "OnDisable");
			Assert.AreEqual(2, SwitchMoverFrames.AwakeCount);
			Assert.IsFalse(IsAwake(first));
			Assert.IsTrue(IsAwake(second));
			Assert.IsTrue(IsAwake(third));

			// The last one took the first one's slot: it must still be found by it.
			Call(third, "OnDisable");
			Assert.AreEqual(1, SwitchMoverFrames.AwakeCount);
			Assert.IsTrue(IsAwake(second));
			Frame();
			Assert.AreEqual(0, SwitchMoverFrames.AwakeCount);
		}

		[Test]
		public void AMover_HasNoUpdateOfItsOwn()
		{
			foreach (string message in new[] { "Update", "LateUpdate", "FixedUpdate" })
			{
				Assert.IsNull(typeof(SwitchTargetMover).GetMethod(message, Hidden | BindingFlags.Public), message + " runs for every door, every frame");
			}
		}
	}
}
