using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The shapes and pacing of a patrol formation, as pure functions (pinned by <c>PatrolFormationRulesTests</c>). Slots are
	/// in the leader's frame: x to the leader's right, y ahead of it, in metres; the leader itself stands at the origin.
	/// </summary>
	/// <remarks>
	/// By how many ride together: one alone; two abreast; three a wedge (the leader at the point); four a diamond (a wedge
	/// with a rider at the tail); five to seven a widening V; beyond that the V's arms are full and the rest ride two by two
	/// behind it.
	/// </remarks>
	public static class PatrolFormationRules
	{
		/// <summary>Side-to-side gap between riders, metres (centre to centre).</summary>
		public const float MountedLateralMetres = 3.2f;

		/// <summary>Gap between ranks of riders, metres: a horse is longer than it is wide.</summary>
		public const float MountedDepthMetres = 4.0f;

		/// <summary>Side-to-side gap between guards on foot, metres.</summary>
		public const float FootLateralMetres = 1.8f;

		/// <summary>Gap between ranks of guards on foot, metres.</summary>
		public const float FootDepthMetres = 2.0f;

		/// <summary>Ranks in the V before the rest fall in two by two behind it.</summary>
		public const int MaxVeeRanks = 3;

		/// <summary>Degrees a second the formation's facing may turn: the outer riders swing round a corner at a walk.</summary>
		public const float TurnDegreesPerSecond = 40f;

		/// <summary>Seconds of the leader's motion a follower aims ahead of its slot, so it rides alongside rather than arriving.</summary>
		public const float LeadSeconds = 1.0f;

		/// <summary>Within this many metres of its slot a follower rides at the leader's pace.</summary>
		public const float InSlotMetres = 0.75f;

		/// <summary>Metres behind its slot at which a follower reaches its full run.</summary>
		public const float FullCatchUpMetres = 8f;

		/// <summary>Metres ahead of its slot at which a follower has slowed to <see cref="MinFollowerPace"/>.</summary>
		public const float FullHoldBackMetres = 4f;

		/// <summary>The slowest a follower ahead of its slot rides, as a fraction of the leader's pace.</summary>
		public const float MinFollowerPace = 0.4f;

		/// <summary>Metres a follower may lag before the leader starts to slow for it.</summary>
		public const float LeaderWaitsFromMetres = 5f;

		/// <summary>Metres of lag at which the leader has slowed to <see cref="MinLeaderPace"/>.</summary>
		public const float LeaderSlowestAtMetres = 15f;

		/// <summary>The slowest the leader rides while it waits for the formation, as a fraction of its walk.</summary>
		public const float MinLeaderPace = 0.6f;

		/// <summary>A follower further than this from its slot is lost (cut off, stuck): the leader does not wait for it.</summary>
		public const float LostMetres = 40f;

		/// <summary>The gaps between riders: wider and deeper mounted.</summary>
		/// <param name="mounted">Whether the leader rides.</param>
		/// <param name="lateral">Side-to-side gap.</param>
		/// <param name="depth">Gap between ranks.</param>
		public static void Spacing(bool mounted, out float lateral, out float depth)
		{
			lateral = mounted ? MountedLateralMetres : FootLateralMetres;
			depth = mounted ? MountedDepthMetres : FootDepthMetres;
		}

		/// <summary>
		/// Fills <paramref name="slots"/> with the followers' slots for a formation of <paramref name="count"/> (leader
		/// included), in the leader's frame. Ordered left to right within a rank, front rank first.
		/// </summary>
		/// <param name="count">Members riding together, the leader included.</param>
		/// <param name="lateral">Side-to-side gap.</param>
		/// <param name="depth">Gap between ranks.</param>
		/// <param name="slots">Cleared, then filled with <paramref name="count"/> - 1 slots.</param>
		public static void Slots(int count, float lateral, float depth, List<Vector2> slots)
		{
			slots.Clear();
			int followers = count - 1;
			if (followers <= 0)
			{
				return;
			}
			if (followers == 1)
			{
				// Two abreast.
				slots.Add(new Vector2(lateral, 0f));
				return;
			}
			if (followers == 3)
			{
				// Diamond: a wedge with a rider at the tail.
				slots.Add(new Vector2(-lateral, -depth));
				slots.Add(new Vector2(lateral, -depth));
				slots.Add(new Vector2(0f, -2f * depth));
				return;
			}

			// A wedge, widening into a V rank by rank; past its last rank, two by two behind it.
			int veeSlots = 2 * MaxVeeRanks;
			for (int k = 0; k < followers; ++k)
			{
				if (k < veeSlots)
				{
					int rank = k / 2 + 1;
					float side = (k & 1) == 0 ? -1f : 1f;
					slots.Add(new Vector2(side * rank * lateral, -rank * depth));
				}
				else
				{
					int extra = k - veeSlots;
					int rank = MaxVeeRanks + extra / 2 + 1;
					float side = (extra & 1) == 0 ? -0.5f : 0.5f;
					slots.Add(new Vector2(side * lateral, -rank * depth));
				}
			}
		}

		/// <summary>A slot in the leader's frame as a world offset, for a flat facing <paramref name="forward"/> (unit length).</summary>
		public static Vector3 ToWorld(Vector2 slot, Vector3 forward)
		{
			Vector3 right = new Vector3(forward.z, 0f, -forward.x);
			return right * slot.x + forward * slot.y;
		}

		/// <summary>
		/// A follower's pace from where it is against its slot: the leader's pace in its slot, faster up to its run when behind,
		/// slower down to <see cref="MinFollowerPace"/> of the leader's when ahead.
		/// </summary>
		/// <param name="leaderPace">The leader's pace (metres a second).</param>
		/// <param name="runPace">The follower's run (metres a second).</param>
		/// <param name="behindMetres">How far the slot lies ahead of the follower along the formation's facing (negative: the follower is ahead of it).</param>
		/// <param name="distanceMetres">Straight-line distance to the slot.</param>
		public static float FollowerPace(float leaderPace, float runPace, float behindMetres, float distanceMetres)
		{
			if (distanceMetres <= InSlotMetres)
			{
				return leaderPace;
			}
			if (behindMetres < -InSlotMetres)
			{
				float hold = Mathf.Clamp01((-behindMetres - InSlotMetres) / (FullHoldBackMetres - InSlotMetres));
				return leaderPace * Mathf.Lerp(1f, MinFollowerPace, hold);
			}
			// Behind, or off to one side: closing the gap.
			float gap = Mathf.Max(behindMetres, distanceMetres * 0.5f);
			float hurry = Mathf.Clamp01((gap - InSlotMetres) / (FullCatchUpMetres - InSlotMetres));
			return Mathf.Lerp(leaderPace, Mathf.Max(leaderPace, runPace), hurry);
		}

		/// <summary>The leader's pace as a fraction of its walk, slowing while its furthest (not lost) follower lags.</summary>
		/// <param name="worstLagMetres">The furthest any follower within <see cref="LostMetres"/> is from its slot.</param>
		public static float LeaderPace(float worstLagMetres)
		{
			float wait = Mathf.Clamp01((worstLagMetres - LeaderWaitsFromMetres) / (LeaderSlowestAtMetres - LeaderWaitsFromMetres));
			return Mathf.Lerp(1f, MinLeaderPace, wait);
		}

		/// <summary>
		/// Pairs followers with slots without crossing: both sorted left to right (followers by where they stand across the
		/// leader's facing, slots by their x, front rank first on ties), then matched in order.
		/// </summary>
		/// <param name="followerLateral">Each follower's offset to the leader's right, metres.</param>
		/// <param name="slots">The slots, as many as followers.</param>
		/// <param name="assignment">Filled: the slot index each follower takes.</param>
		/// <param name="scratchA">Scratch, reused.</param>
		/// <param name="scratchB">Scratch, reused.</param>
		public static void Assign(List<float> followerLateral, List<Vector2> slots, List<int> assignment, List<int> scratchA, List<int> scratchB)
		{
			int n = followerLateral.Count;
			assignment.Clear();
			scratchA.Clear();
			scratchB.Clear();
			for (int i = 0; i < n; ++i)
			{
				assignment.Add(i < slots.Count ? i : -1);
				scratchA.Add(i);
				scratchB.Add(i);
			}
			if (slots.Count < n)
			{
				return;
			}
			// Insertion sorts: a patrol is a handful of riders.
			for (int i = 1; i < n; ++i)
			{
				int a = scratchA[i];
				int j = i - 1;
				while (j >= 0 && followerLateral[scratchA[j]] > followerLateral[a])
				{
					scratchA[j + 1] = scratchA[j];
					--j;
				}
				scratchA[j + 1] = a;

				int b = scratchB[i];
				j = i - 1;
				while (j >= 0 && SlotAfter(slots[scratchB[j]], slots[b]))
				{
					scratchB[j + 1] = scratchB[j];
					--j;
				}
				scratchB[j + 1] = b;
			}
			for (int i = 0; i < n; ++i)
			{
				assignment[scratchA[i]] = scratchB[i];
			}
		}

		/// <summary>Left to right, then front to back.</summary>
		private static bool SlotAfter(Vector2 a, Vector2 b)
		{
			if (!Mathf.Approximately(a.x, b.x))
			{
				return a.x > b.x;
			}
			return a.y < b.y;
		}
	}
}
