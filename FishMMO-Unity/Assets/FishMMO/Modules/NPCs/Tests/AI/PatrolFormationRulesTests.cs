using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// A patrol's formation, pinned without a scene: the shape by how many ride together, slots that never overlap or sit on
	/// the leader, followers matched to slots without crossing, and the paces that close the formation up.
	/// </summary>
	public class PatrolFormationRulesTests
	{
		private const float L = PatrolFormationRules.MountedLateralMetres;
		private const float D = PatrolFormationRules.MountedDepthMetres;

		private static List<Vector2> SlotsFor(int count)
		{
			var slots = new List<Vector2>();
			PatrolFormationRules.Slots(count, L, D, slots);
			return slots;
		}

		[Test]
		public void Alone_HasNoSlots()
		{
			Assert.AreEqual(0, SlotsFor(1).Count);
			Assert.AreEqual(0, SlotsFor(0).Count);
		}

		[Test]
		public void Two_RideAbreast()
		{
			List<Vector2> slots = SlotsFor(2);
			Assert.AreEqual(1, slots.Count);
			Assert.AreEqual(new Vector2(L, 0f), slots[0]);
		}

		[Test]
		public void Three_RideInAWedge()
		{
			List<Vector2> slots = SlotsFor(3);
			Assert.AreEqual(2, slots.Count);
			Assert.AreEqual(new Vector2(-L, -D), slots[0]);
			Assert.AreEqual(new Vector2(L, -D), slots[1]);
		}

		[Test]
		public void Four_RideInADiamond()
		{
			List<Vector2> slots = SlotsFor(4);
			Assert.AreEqual(3, slots.Count);
			CollectionAssert.Contains(slots, new Vector2(-L, -D));
			CollectionAssert.Contains(slots, new Vector2(L, -D));
			CollectionAssert.Contains(slots, new Vector2(0f, -2f * D), "the tail rides behind the leader");
		}

		[Test]
		public void FiveToSeven_WidenTheVee_ThenTwoByTwoBehind()
		{
			List<Vector2> five = SlotsFor(5);
			CollectionAssert.Contains(five, new Vector2(-2f * L, -2f * D));
			CollectionAssert.Contains(five, new Vector2(2f * L, -2f * D));

			List<Vector2> nine = SlotsFor(9);
			Assert.AreEqual(8, nine.Count);
			// The V's arms stop at their last rank; the rest ride inside, behind it.
			foreach (Vector2 s in nine)
			{
				Assert.LessOrEqual(Mathf.Abs(s.x), PatrolFormationRules.MaxVeeRanks * L + 0.001f);
			}
			Assert.AreEqual(-(PatrolFormationRules.MaxVeeRanks + 1) * D, nine[6].y, 0.001f);
		}

		[Test]
		public void Slots_NeverOverlapEachOtherOrTheLeader([Values(2, 3, 4, 5, 6, 7, 8, 9, 12)] int count)
		{
			List<Vector2> slots = SlotsFor(count);
			Assert.AreEqual(count - 1, slots.Count);
			float minGap = Mathf.Min(L, D) * 0.99f;
			for (int i = 0; i < slots.Count; ++i)
			{
				Assert.GreaterOrEqual(slots[i].magnitude, minGap, $"slot {i} sits on the leader");
				Assert.LessOrEqual(slots[i].y, 0f, $"slot {i} rides ahead of the leader");
				for (int j = i + 1; j < slots.Count; ++j)
				{
					Assert.GreaterOrEqual((slots[i] - slots[j]).magnitude, PatrolFormationRules.FootLateralMetres, $"slots {i} and {j} overlap");
				}
			}
		}

		[Test]
		public void Spacing_IsWiderMounted()
		{
			PatrolFormationRules.Spacing(true, out float ml, out float md);
			PatrolFormationRules.Spacing(false, out float fl, out float fd);
			Assert.Greater(ml, fl);
			Assert.Greater(md, fd);
		}

		[Test]
		public void ToWorld_TurnsWithTheFacing()
		{
			// Facing +z: right is +x.
			Vector3 a = PatrolFormationRules.ToWorld(new Vector2(2f, -3f), Vector3.forward);
			Assert.AreEqual(2f, a.x, 1e-5f);
			Assert.AreEqual(-3f, a.z, 1e-5f);
			// Facing +x: right is -z.
			Vector3 b = PatrolFormationRules.ToWorld(new Vector2(2f, -3f), Vector3.right);
			Assert.AreEqual(-3f, b.x, 1e-5f);
			Assert.AreEqual(-2f, b.z, 1e-5f);
			Assert.AreEqual(0f, b.y);
		}

		[Test]
		public void Assign_MatchesLeftToRight_WithoutCrossing()
		{
			List<Vector2> slots = SlotsFor(4); // left, right, tail
			var lateral = new List<float> { 5f, -4f, 0.5f }; // right, left, middle
			var assignment = new List<int>();
			PatrolFormationRules.Assign(lateral, slots, assignment, new List<int>(), new List<int>());

			Assert.AreEqual(slots[1], slots[assignment[0]], "the rider on the right takes the right slot");
			Assert.AreEqual(slots[0], slots[assignment[1]], "the rider on the left takes the left slot");
			Assert.AreEqual(slots[2], slots[assignment[2]], "the rider in the middle takes the tail");
		}

		[Test]
		public void Assign_GivesEverySlotOnce([Values(2, 3, 4, 6, 9)] int count)
		{
			List<Vector2> slots = SlotsFor(count);
			var lateral = new List<float>();
			for (int i = 0; i < slots.Count; ++i)
			{
				lateral.Add((i * 7919 % 13) - 6f);
			}
			var assignment = new List<int>();
			PatrolFormationRules.Assign(lateral, slots, assignment, new List<int>(), new List<int>());
			CollectionAssert.AllItemsAreUnique(assignment);
			Assert.AreEqual(slots.Count, assignment.Count);
			foreach (int s in assignment)
			{
				Assert.That(s, Is.InRange(0, slots.Count - 1));
			}
		}

		[Test]
		public void FollowerPace_MatchesTheLeaderInItsSlot()
		{
			Assert.AreEqual(4f, PatrolFormationRules.FollowerPace(4f, 8f, 0.2f, 0.3f));
		}

		[Test]
		public void FollowerPace_HurriesWhenBehind_UpToItsRun()
		{
			float near = PatrolFormationRules.FollowerPace(4f, 8f, 2f, 2f);
			float far = PatrolFormationRules.FollowerPace(4f, 8f, 20f, 20f);
			Assert.Greater(near, 4f);
			Assert.Greater(far, near);
			Assert.AreEqual(8f, far, 1e-4f);
		}

		[Test]
		public void FollowerPace_HoldsBackWhenAhead_NeverStopping()
		{
			float bit = PatrolFormationRules.FollowerPace(4f, 8f, -2f, 2f);
			float lots = PatrolFormationRules.FollowerPace(4f, 8f, -20f, 20f);
			Assert.Less(bit, 4f);
			Assert.Less(lots, bit);
			Assert.AreEqual(4f * PatrolFormationRules.MinFollowerPace, lots, 1e-4f);
		}

		[Test]
		public void FollowerPace_OffToTheSide_ClosesIn()
		{
			Assert.Greater(PatrolFormationRules.FollowerPace(4f, 8f, 0f, 6f), 4f);
		}

		[Test]
		public void LeaderPace_WaitsForStragglers_WithinLimits()
		{
			Assert.AreEqual(1f, PatrolFormationRules.LeaderPace(0f));
			Assert.AreEqual(1f, PatrolFormationRules.LeaderPace(PatrolFormationRules.LeaderWaitsFromMetres));
			float mid = PatrolFormationRules.LeaderPace((PatrolFormationRules.LeaderWaitsFromMetres + PatrolFormationRules.LeaderSlowestAtMetres) * 0.5f);
			Assert.Less(mid, 1f);
			Assert.Greater(mid, PatrolFormationRules.MinLeaderPace);
			Assert.AreEqual(PatrolFormationRules.MinLeaderPace, PatrolFormationRules.LeaderPace(100f), 1e-5f);
		}
	}
}
