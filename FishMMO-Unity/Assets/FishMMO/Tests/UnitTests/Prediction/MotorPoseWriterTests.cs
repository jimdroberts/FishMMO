using System;
using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The batch's pose writer (<see cref="MotorPoseWriter"/>, <see cref="MotorStepBatch.BatchPoseWrites"/>): the poses of
	/// the steps the batch stepped reach their transforms in one transform job exactly as the per-player
	/// <c>Transform.SetPositionAndRotation</c> writes them, steps the batch did not step are left alone, and slots stay right
	/// as players come and go.
	/// </summary>
	[TestFixture]
	public class MotorPoseWriterTests
	{
		/// <summary>A held step with a pose to hand over.</summary>
		private sealed class FakeStep : IDeferredMotorStep, IMotorPoseSource
		{
			public bool Held = true;
			public Vector3 Position;
			public Quaternion Rotation;
			public bool Written;

			public int PoseSlot { get; set; } = -1;
			public bool MotorPending => false;
			public void StepDeferredMotor() { }
			public void FinishDeferredMotor() { }
			public bool PrepareParallel() => false;

			public bool TryGetHeldPose(out int slot, out Vector3 position, out Quaternion rotation)
			{
				slot = PoseSlot;
				position = Position;
				rotation = Rotation;
				return Held && slot >= 0;
			}

			public void NotePoseWritten() => Written = true;
		}

		private readonly List<GameObject> objects = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			MotorPoseWriter.Clear();
			MotorStepBatch.BatchPoseWrites = false;
			MotorStepBatch.Mode = MotorStepMode.Inline;
			MotorStepBatch.Clear();
			foreach (GameObject go in objects)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			objects.Clear();
		}

		private Transform Make(string name)
		{
			var go = new GameObject("MotorPoseWriterTests " + name);
			objects.Add(go);
			return go.transform;
		}

		private static Vector3 RandomPosition(Random random) =>
			new Vector3((float)(random.NextDouble() * 2000.0 - 1000.0), (float)(random.NextDouble() * 200.0 - 50.0), (float)(random.NextDouble() * 2000.0 - 1000.0));

		private static Quaternion RandomRotation(Random random) =>
			Quaternion.Euler((float)(random.NextDouble() * 20.0 - 10.0), (float)(random.NextDouble() * 360.0), (float)(random.NextDouble() * 20.0 - 10.0));

		private static void AssertSame(Vector3 expected, Vector3 actual, string message)
		{
			Assert.IsTrue(BitConverter.SingleToInt32Bits(expected.x) == BitConverter.SingleToInt32Bits(actual.x) &&
				BitConverter.SingleToInt32Bits(expected.y) == BitConverter.SingleToInt32Bits(actual.y) &&
				BitConverter.SingleToInt32Bits(expected.z) == BitConverter.SingleToInt32Bits(actual.z),
				$"{message}: {expected:F9} against {actual:F9}");
		}

		private static void AssertSame(Quaternion expected, Quaternion actual, string message)
		{
			Assert.IsTrue(BitConverter.SingleToInt32Bits(expected.x) == BitConverter.SingleToInt32Bits(actual.x) &&
				BitConverter.SingleToInt32Bits(expected.y) == BitConverter.SingleToInt32Bits(actual.y) &&
				BitConverter.SingleToInt32Bits(expected.z) == BitConverter.SingleToInt32Bits(actual.z) &&
				BitConverter.SingleToInt32Bits(expected.w) == BitConverter.SingleToInt32Bits(actual.w),
				$"{message}: {expected:F9} against {actual:F9}");
		}

		[Test]
		public void HeldPoses_ReachTheTransforms_AsTheTransformsOwnWriteLeavesThem()
		{
			var random = new Random(17);
			const int Players = 40;
			var steps = new IDeferredMotorStep[Players];
			var batched = new Transform[Players];
			var direct = new Transform[Players];
			for (int i = 0; i < Players; i++)
			{
				batched[i] = Make("batched " + i);
				direct[i] = Make("direct " + i);
				var step = new FakeStep();
				Assert.AreEqual(i, MotorPoseWriter.Register(step, batched[i]));
				Assert.AreEqual(i, step.PoseSlot, "the owner is told its slot");
				steps[i] = step;
			}
			for (int round = 0; round < 5; round++)
			{
				for (int i = 0; i < Players; i++)
				{
					var step = (FakeStep)steps[i];
					step.Position = RandomPosition(random);
					step.Rotation = RandomRotation(random);
					step.Written = false;
					direct[i].SetPositionAndRotation(step.Position, step.Rotation);
				}
				MotorPoseWriter.WriteHeld(steps, Players);
				for (int i = 0; i < Players; i++)
				{
					Assert.IsTrue(((FakeStep)steps[i]).Written, $"round {round}, player {i}: marked written");
					direct[i].GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
					batched[i].GetPositionAndRotation(out Vector3 batchedPosition, out Quaternion batchedRotation);
					AssertSame(position, batchedPosition, $"round {round}, player {i}: position");
					AssertSame(rotation, batchedRotation, $"round {round}, player {i}: rotation");
					AssertSame(direct[i].localPosition, batched[i].localPosition, $"round {round}, player {i}: local position");
					AssertSame(direct[i].localRotation, batched[i].localRotation, $"round {round}, player {i}: local rotation");
				}
			}
		}

		[Test]
		public void AStepTheBatchDidNotStep_IsLeftAlone()
		{
			Transform held = Make("held"), early = Make("early");
			var heldStep = new FakeStep { Position = new Vector3(1f, 2f, 3f), Rotation = Quaternion.Euler(0f, 45f, 0f) };
			var earlyStep = new FakeStep { Held = false, Position = new Vector3(9f, 9f, 9f), Rotation = Quaternion.Euler(0f, 90f, 0f) };
			MotorPoseWriter.Register(heldStep, held);
			MotorPoseWriter.Register(earlyStep, early);
			early.SetPositionAndRotation(new Vector3(-5f, 0f, -5f), Quaternion.identity);

			MotorPoseWriter.WriteHeld(new IDeferredMotorStep[] { heldStep, earlyStep }, 2);

			AssertSame(heldStep.Position, held.position, "the held step's pose is written");
			Assert.IsTrue(heldStep.Written);
			AssertSame(new Vector3(-5f, 0f, -5f), early.position, "a step finished before the batch keeps its own write");
			Assert.IsFalse(earlyStep.Written, "and is not told the batch wrote it");
		}

		[Test]
		public void ASlotThatLeaves_TakesTheLastOne_AndTheWritesFollow()
		{
			Transform a = Make("a"), b = Make("b"), c = Make("c");
			var stepA = new FakeStep { Position = Vector3.one, Rotation = Quaternion.identity };
			var stepB = new FakeStep { Position = new Vector3(2f, 0f, 0f), Rotation = Quaternion.Euler(0f, 10f, 0f) };
			var stepC = new FakeStep { Position = new Vector3(3f, 0f, 0f), Rotation = Quaternion.Euler(0f, 20f, 0f) };
			MotorPoseWriter.Register(stepA, a);
			MotorPoseWriter.Register(stepB, b);
			MotorPoseWriter.Register(stepC, c);

			MotorPoseWriter.Unregister(stepA.PoseSlot);
			Assert.AreEqual(0, stepC.PoseSlot, "the last slot took the leaver's place");
			Assert.AreEqual(1, stepB.PoseSlot);
			Assert.AreEqual(2, MotorPoseWriter.Count);

			MotorPoseWriter.WriteHeld(new IDeferredMotorStep[] { stepB, stepC }, 2);
			AssertSame(stepB.Position, b.position, "b's pose to b");
			AssertSame(stepC.Position, c.position, "c's pose to c, from its new slot");
			AssertSame(Vector3.zero, a.position, "the leaver is not written");

			// A stale slot (an owner pointing at another's) writes nothing.
			var stale = new FakeStep { PoseSlot = 0, Position = new Vector3(50f, 0f, 0f), Rotation = Quaternion.identity };
			MotorPoseWriter.WriteHeld(new IDeferredMotorStep[] { stale }, 1);
			Assert.IsFalse(stale.Written);
			AssertSame(stepC.Position, c.position, "the slot's owner keeps its pose");

			MotorPoseWriter.Unregister(stepB.PoseSlot);
			MotorPoseWriter.Unregister(stepC.PoseSlot);
			Assert.AreEqual(0, MotorPoseWriter.Count, "every slot given back (the transform array is freed)");
		}

		[Test]
		public void TheBatch_WritesThePoses_OnlyWhenAskedTo()
		{
			Transform t = Make("batch");
			var step = new FakeStep { Position = new Vector3(4f, 5f, 6f), Rotation = Quaternion.Euler(0f, 30f, 0f) };
			MotorPoseWriter.Register(step, t);
			MotorStepBatch.Mode = MotorStepMode.Batched;

			MotorStepBatch.BatchPoseWrites = false;
			MotorStepBatch.Defer(step);
			MotorStepBatch.TakeRequest();
			MotorStepBatch.StepAll();
			MotorStepBatch.Clear();
			Assert.IsFalse(step.Written, "off: each finish writes its own pose");
			AssertSame(Vector3.zero, t.position, "off: the batch writes nothing");

			MotorStepBatch.BatchPoseWrites = true;
			MotorStepBatch.Defer(step);
			MotorStepBatch.TakeRequest();
			MotorStepBatch.StepAll();
			MotorStepBatch.Clear();
			Assert.IsTrue(step.Written, "on: the batch wrote it");
			AssertSame(step.Position, t.position, "on: the pose is on the transform after the batch");
		}
	}
}
