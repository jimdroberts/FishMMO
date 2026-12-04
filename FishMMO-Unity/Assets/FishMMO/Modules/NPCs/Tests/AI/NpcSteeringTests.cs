using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The pure rules of the batched NPC movement system (<see cref="NpcSteering"/>, <see cref="NpcPathBudget"/>,
	/// <see cref="NpcAgentSlots"/>): corner pulling, steering, the heading turn, link entry, the search budget and slot
	/// handling, each without a NavMesh.
	/// </summary>
	/// <remarks>
	/// Portals follow Detour's sides: walking toward +z, the right side is +x.
	/// </remarks>
	[TestFixture]
	public class NpcSteeringTests
	{
		private const float TickDelta = 1f / 30f;

		private NativeArray<float3> left;
		private NativeArray<float3> right;
		private NativeArray<float3> corners;

		[SetUp]
		public void SetUp()
		{
			left = new NativeArray<float3>(16, Allocator.Temp);
			right = new NativeArray<float3>(16, Allocator.Temp);
			corners = new NativeArray<float3>(NpcSteering.MaxCorners * 2, Allocator.Temp);
		}

		[TearDown]
		public void TearDown()
		{
			left.Dispose();
			right.Dispose();
			corners.Dispose();
		}

		private void Portal(int index, float3 l, float3 r)
		{
			left[index] = l;
			right[index] = r;
		}

		// --- Corners -------------------------------------------------------------------------------

		[Test]
		public void NoPortals_IsTheStraightLineToTheEnd()
		{
			float3 end = new float3(3f, 0f, 4f);
			int count = NpcSteering.FindCorners(float3.zero, left, right, 0, 0, end, corners, 0, NpcSteering.MaxCorners, out bool reachedEnd);

			Assert.That(count, Is.EqualTo(1));
			Assert.That(reachedEnd, Is.True);
			Assert.That(math.distance(corners[0], end), Is.LessThan(1e-5f));
		}

		[Test]
		public void AStraightCorridor_HasOnlyTheEndForACorner()
		{
			for (int i = 0; i < 4; i++)
			{
				Portal(i, new float3(-1f, 0f, 2f * (i + 1)), new float3(1f, 0f, 2f * (i + 1)));
			}
			float3 end = new float3(0.3f, 0f, 10f);

			int count = NpcSteering.FindCorners(float3.zero, left, right, 0, 4, end, corners, 0, NpcSteering.MaxCorners, out bool reachedEnd);

			Assert.That(count, Is.EqualTo(1), "nothing in the way: no corner but the goal");
			Assert.That(reachedEnd, Is.True);
		}

		[Test]
		public void ALeftTurn_CutsTheInnerCorner()
		{
			// North two portals, then west through two more, around an inner corner at (-1, 4).
			Portal(0, new float3(-1f, 0f, 2f), new float3(1f, 0f, 2f));
			Portal(1, new float3(-1f, 0f, 4f), new float3(1f, 0f, 4f));
			Portal(2, new float3(-1f, 0f, 4f), new float3(-1f, 0f, 6f));
			Portal(3, new float3(-3f, 0f, 4f), new float3(-3f, 0f, 6f));
			float3 end = new float3(-4f, 0f, 5f);

			int count = NpcSteering.FindCorners(float3.zero, left, right, 0, 4, end, corners, 0, NpcSteering.MaxCorners, out bool reachedEnd);

			Assert.That(count, Is.EqualTo(2));
			Assert.That(math.distance(corners[0], new float3(-1f, 0f, 4f)), Is.LessThan(1e-5f), "the corner hugged is the inner one");
			Assert.That(math.distance(corners[1], end), Is.LessThan(1e-5f));
			Assert.That(reachedEnd, Is.True);
		}

		[Test]
		public void TheCornerLimit_LeavesTheEndUnreached()
		{
			Portal(0, new float3(-1f, 0f, 2f), new float3(1f, 0f, 2f));
			Portal(1, new float3(-1f, 0f, 4f), new float3(1f, 0f, 4f));
			Portal(2, new float3(-1f, 0f, 4f), new float3(-1f, 0f, 6f));
			Portal(3, new float3(-3f, 0f, 4f), new float3(-3f, 0f, 6f));

			int count = NpcSteering.FindCorners(float3.zero, left, right, 0, 4, new float3(-4f, 0f, 5f), corners, 0, 1, out bool reachedEnd);

			Assert.That(count, Is.EqualTo(1));
			Assert.That(reachedEnd, Is.False, "the goal lies past the corners held: the distance left is unknown");
		}

		[Test]
		public void CornersAreWrittenAtTheAgentsOffset()
		{
			float3 end = new float3(1f, 0f, 1f);
			int count = NpcSteering.FindCorners(float3.zero, left, right, 0, 0, end, corners, NpcSteering.MaxCorners, NpcSteering.MaxCorners, out _);

			Assert.That(count, Is.EqualTo(1));
			Assert.That(math.distance(corners[NpcSteering.MaxCorners], end), Is.LessThan(1e-5f));
			Assert.That(math.lengthsq(corners[0]), Is.EqualTo(0f), "another agent's block is untouched");
		}

		[Test]
		public void CornerPathLength_RunsThroughEveryCorner()
		{
			corners[0] = new float3(3f, 0f, 4f);
			corners[1] = new float3(3f, 0f, 10f);
			Assert.That(NpcSteering.CornerPathLength(float3.zero, corners, 0, 2), Is.EqualTo(11f).Within(1e-4f));
			Assert.That(NpcSteering.CornerPathLength(float3.zero, corners, 0, 0), Is.EqualTo(0f));
		}

		// --- Links ---------------------------------------------------------------------------------

		[Test]
		public void FirstLink_IsTheFirstLinkNodeAhead()
		{
			NativeArray<byte> isLink = new NativeArray<byte>(8, Allocator.Temp);
			try
			{
				Assert.That(NpcSteering.FirstLink(isLink, 0, 0, 8), Is.EqualTo(-1));
				isLink[5] = 1;
				isLink[2] = 1;
				Assert.That(NpcSteering.FirstLink(isLink, 0, 0, 8), Is.EqualTo(2));
				Assert.That(NpcSteering.FirstLink(isLink, 0, 3, 8), Is.EqualTo(5), "one already behind the body is not ahead");
				Assert.That(NpcSteering.FirstLink(isLink, 4, 0, 4), Is.EqualTo(1), "read in the agent's own block");
			}
			finally
			{
				isLink.Dispose();
			}
		}

		[Test]
		public void PullCorners_StopsAtALinksStart_AndRecordsItsEnds()
		{
			// Corridor: polygon 0, polygon 1, link 2, polygon 3. Portal 1 is the link's start, portal 2 its end.
			NativeArray<byte> isLink = new NativeArray<byte>(8, Allocator.Temp);
			try
			{
				isLink[2] = 1;
				Portal(0, new float3(-1f, 0f, 2f), new float3(1f, 0f, 2f));
				Portal(1, new float3(0f, 0f, 4f), new float3(0f, 0f, 4f));
				Portal(2, new float3(0f, 3f, 6f), new float3(0f, 3f, 6f));
				NpcAgentState s = new NpcAgentState
				{
					CorridorHead = 0,
					CorridorCount = 4,
					PathEnd = new float3(0f, 3f, 9f),
					Flags = NpcAgentFlags.HasPath,
				};

				NpcSteering.PullCorners(ref s, 0, 8, left, right, isLink, corners, out bool reachedEnd, out float remaining);

				Assert.That(reachedEnd, Is.True);
				Assert.That(s.Has(NpcAgentFlags.CornersEndAtLink), Is.True);
				Assert.That(s.LinkIndex, Is.EqualTo(2));
				Assert.That(math.distance(s.LinkStart, new float3(0f, 0f, 4f)), Is.LessThan(1e-5f));
				Assert.That(math.distance(s.LinkEnd, new float3(0f, 3f, 6f)), Is.LessThan(1e-5f));
				Assert.That(math.distance(corners[s.CornerCount - 1], s.LinkStart), Is.LessThan(1e-5f), "the corners end at the link, not past it");
				Assert.That(remaining, Is.EqualTo(4f).Within(1e-4f));
			}
			finally
			{
				isLink.Dispose();
			}
		}

		[Test]
		public void ReachesLink_WithinOneStepAndTheSlack()
		{
			Assert.That(NpcSteering.ReachesLink(0.2f, 0.2f), Is.True);
			Assert.That(NpcSteering.ReachesLink(0.2f + NpcSteering.LinkArriveEpsilon * 0.5f, 0.2f), Is.True);
			Assert.That(NpcSteering.ReachesLink(0.5f, 0.2f), Is.False, "too far to step onto it this tick");
			Assert.That(NpcSteering.ReachesLink(0f, 0f), Is.True, "standing on it already");
		}

		// --- Steering ------------------------------------------------------------------------------

		[Test]
		public void DesiredVelocity_IsTopSpeedTowardTheCornerAcrossTheGround()
		{
			float3 desired = NpcSteering.DesiredVelocity(float3.zero, new float3(0f, 5f, 10f), 20f, brake: true, 4f, 8f, 0f);

			Assert.That(desired.y, Is.EqualTo(0f), "a slope does not tilt the walk");
			Assert.That(math.length(desired), Is.EqualTo(4f).Within(1e-4f));
			Assert.That(desired.z, Is.GreaterThan(0f));
		}

		[Test]
		public void DesiredVelocity_BrakesForTheGoal_AndStopsWithinTheStoppingDistance()
		{
			float3 near = NpcSteering.DesiredVelocity(float3.zero, new float3(0f, 0f, 0.5f), 0.5f, brake: true, 6f, 8f, 0f);
			Assert.That(math.length(near), Is.EqualTo(math.sqrt(2f * 8f * 0.5f)).Within(1e-4f), "slow enough to stop in the half metre left");

			float3 corner = NpcSteering.DesiredVelocity(float3.zero, new float3(0f, 0f, 0.5f), 0.5f, brake: false, 6f, 8f, 0f);
			Assert.That(math.length(corner), Is.EqualTo(6f).Within(1e-4f), "no braking for a link or a corridor that goes on");

			float3 there = NpcSteering.DesiredVelocity(float3.zero, new float3(0f, 0f, 0.4f), 0.4f, brake: true, 6f, 8f, 0.5f);
			Assert.That(math.lengthsq(there), Is.EqualTo(0f), "within the stopping distance it wants to stand");
		}

		[Test]
		public void Accelerate_IsBoundedPerTick_AndInstantWithNoLimit()
		{
			float3 velocity = NpcSteering.Accelerate(float3.zero, new float3(0f, 0f, 6f), 8f, TickDelta);
			Assert.That(math.length(velocity), Is.EqualTo(8f * TickDelta).Within(1e-5f));

			float3 reached = NpcSteering.Accelerate(new float3(0f, 0f, 5.9f), new float3(0f, 0f, 6f), 8f, TickDelta);
			Assert.That(reached.z, Is.EqualTo(6f).Within(1e-5f), "within one tick's change it lands exactly");

			Assert.That(NpcSteering.Accelerate(float3.zero, new float3(1f, 0f, 0f), 0f, TickDelta).x, Is.EqualTo(1f));
		}

		[Test]
		public void ClampStep_NeverWalksPastTheGoal()
		{
			float3 step = NpcSteering.ClampStep(new float3(0f, 0f, 0.2f), 0.05f);
			Assert.That(step.z, Is.EqualTo(0.05f).Within(1e-6f));
			Assert.That(NpcSteering.ClampStep(new float3(0.1f, 0f, 0f), 1f).x, Is.EqualTo(0.1f), "a short step is left alone");
			Assert.That(math.lengthsq(NpcSteering.ClampStep(new float3(0.1f, 0f, 0f), -1f)), Is.EqualTo(0f), "past it already: no step");
		}

		[Test]
		public void HasArrived_IsTheStoppingDistancePlusTheSlack()
		{
			Assert.That(NpcSteering.HasArrived(0f, 0f), Is.True);
			Assert.That(NpcSteering.HasArrived(0.5f, 0.5f), Is.True);
			Assert.That(NpcSteering.HasArrived(0.6f, 0.5f), Is.False);
		}

		[Test]
		public void NeedsMove_MatchesTheAgentPathsRule()
		{
			float3 at = new float3(1f, 2f, 3f);
			Assert.That(NpcSteering.NeedsMove(float3.zero, at, at), Is.False, "standing where its point is: nothing to write");
			Assert.That(NpcSteering.NeedsMove(new float3(0.01f, 0f, 0f), at, at), Is.True);
			Assert.That(NpcSteering.NeedsMove(float3.zero, at, at + new float3(0f, 0f, 0.1f)), Is.True, "moved by something else: put back");
			Assert.That(NpcSteering.NeedsMove(float3.zero, at, at + new float3(0f, 0.7f, 0f)), Is.False, "a swimmer floating over its point");
		}

		// --- Heading -------------------------------------------------------------------------------

		[Test]
		public void RotateTowards_MatchesUnity()
		{
			Quaternion from = Quaternion.Euler(0f, 10f, 0f);
			Quaternion to = Quaternion.Euler(0f, 130f, 0f);
			foreach (float step in new[] { 0f, 5f, 45f, 119f, 200f })
			{
				Quaternion expected = Quaternion.RotateTowards(from, to, step);
				Quaternion actual = NpcSteering.RotateTowards(from, to, step);
				Assert.That(Quaternion.Angle(expected, actual), Is.LessThan(0.01f), $"turning at most {step} degrees");
			}
		}

		[Test]
		public void ResolveHeading_MatchesTheAgentPathsTurn()
		{
			Quaternion current = Quaternion.Euler(0f, 0f, 0f);
			Vector3[] velocities =
			{
				new Vector3(3f, 0f, 0f),
				new Vector3(-2f, 5f, -2f),
				new Vector3(0f, 0f, 4f),
				new Vector3(0.01f, 0f, 0f),
			};
			foreach (Vector3 velocity in velocities)
			{
				bool expectedChanged = AIController.ResolveTickHeading(current, velocity, 120f, TickDelta, out Quaternion expected);
				bool changed = NpcSteering.ResolveHeading(current, velocity, 120f, TickDelta, out quaternion actual);

				Assert.That(changed, Is.EqualTo(expectedChanged), $"velocity {velocity}");
				Assert.That(Quaternion.Angle(expected, actual), Is.LessThan(0.01f), $"velocity {velocity}");
			}
		}

		// --- Search budget -------------------------------------------------------------------------

		[Test]
		public void PathBudget_ChargesEverySliceAtLeastOneNode()
		{
			NpcPathBudget budget = NpcPathBudget.ForTick(3);
			Assert.That(budget.Grant(), Is.EqualTo(3));
			budget.Spend(0);
			Assert.That(budget.Remaining, Is.EqualTo(2), "a slice that visited nothing still costs one, so the tick ends");
			budget.Spend(10);
			Assert.That(budget.Exhausted, Is.True);
			Assert.That(budget.Grant(), Is.EqualTo(0));
			Assert.That(budget.Remaining, Is.EqualTo(0), "overspent, not negative");

			Assert.That(NpcPathBudget.ForTick(0).Remaining, Is.EqualTo(1), "a budget of nothing still lets searches advance");
		}

		// --- Slots ---------------------------------------------------------------------------------

		[Test]
		public void Slots_StayDense_AndFreeingMovesTheLastIntoTheGap()
		{
			NpcAgentSlots slots = new NpcAgentSlots(2);
			NpcAgentHandle a = slots.Allocate(out int da);
			NpcAgentHandle b = slots.Allocate(out int db);
			NpcAgentHandle c = slots.Allocate(out int dc);
			Assert.That(new[] { da, db, dc }, Is.EqualTo(new[] { 0, 1, 2 }), "handed out packed, and grown past the first capacity");

			Assert.That(slots.Free(a, out int removed, out int moved), Is.True);
			Assert.That(removed, Is.EqualTo(0));
			Assert.That(moved, Is.EqualTo(2), "the last slot fills the gap");
			Assert.That(slots.TryGetDense(c, out int cNow) && cNow == 0, Is.True);
			Assert.That(slots.TryGetDense(b, out int bNow) && bNow == 1, Is.True);
			Assert.That(slots.Count, Is.EqualTo(2));

			Assert.That(slots.Free(c, out removed, out moved), Is.True);
			Assert.That(moved, Is.EqualTo(1));
			Assert.That(slots.Free(b, out _, out moved), Is.True);
			Assert.That(moved, Is.EqualTo(-1), "the last one leaves nothing to move");
		}

		[Test]
		public void Slots_AFreedHandleGoesStale_EvenWhenItsIdIsHandedOutAgain()
		{
			NpcAgentSlots slots = new NpcAgentSlots(4);
			NpcAgentHandle first = slots.Allocate(out _);
			slots.Free(first, out _, out _);
			NpcAgentHandle second = slots.Allocate(out _);

			Assert.That(second.Id, Is.EqualTo(first.Id), "the id is reused");
			Assert.That(slots.TryGetDense(first, out _), Is.False, "the old holder no longer reaches it");
			Assert.That(slots.TryGetDense(second, out _), Is.True);
			Assert.That(slots.Free(first, out _, out _), Is.False, "nor frees it");
			Assert.That(slots.TryGetDense(default, out _), Is.False, "the default handle is never valid");
		}
	}
}
