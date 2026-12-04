using System.Runtime.CompilerServices;
using Unity.AI.Navigation.LowLevel;
using Unity.Collections;
using Unity.Mathematics;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The pure rules of <see cref="NpcMovementSystem"/>: string-pulling a corridor into corners, steering toward the next
	/// corner, the acceleration limit, the heading turn, and when a body steps onto an off-mesh link.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why these are separate.</b> Every one runs inside the movement system's Burst jobs and is also asserted on its own
	/// by tests that have no NavMesh and no scene. Nothing here touches a managed object, a static field or the NavMesh:
	/// corridor portals are read from arrays the system filled when the path arrived, so a corner costs arithmetic only.
	/// </para>
	/// <para>
	/// <b>Plane.</b> Corners and steering work across the ground (x and z), as Unity's crowd does: a slope must not tilt the
	/// velocity or pitch the body. Heights come from the NavMesh location and then the ground probe.
	/// </para>
	/// </remarks>
	public static class NpcSteering
	{
		/// <summary>Corners kept per agent: enough to steer, to brake for the goal and to measure the distance left.</summary>
		public const int MaxCorners = 4;

		/// <summary>A corner closer than this to the body (metres, across the ground) is already reached and skipped.</summary>
		public const float CornerEpsilon = 0.01f;

		/// <summary>Within this of the goal (metres, plus the stopping distance) the body stands: it has arrived.</summary>
		public const float ArriveEpsilon = 0.01f;

		/// <summary>Slack on stepping onto a link: a body this far short of the link's start still steps onto it this tick.</summary>
		public const float LinkArriveEpsilon = 0.05f;

		/// <summary>
		/// Movement a tick has to show before the body is written: a hundredth of a millimetre, the same bar
		/// <see cref="AIController.NeedsAgentWrite"/> holds the NavMeshAgent path to.
		/// </summary>
		public const float MoveEpsilon = 1e-5f;

		/// <summary>Two points closer than this (squared metres) are the same point to the funnel.</summary>
		private const float SamePointSqr = 1e-6f;

		/// <summary>
		/// Twice the signed area of the triangle a, b, c across the ground, in Detour's sense: positive when c lies to the
		/// right of the line a to b. The funnel narrows its sides by this sign.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static float TriArea2(float3 a, float3 b, float3 c)
		{
			float abx = b.x - a.x;
			float abz = b.z - a.z;
			float acx = c.x - a.x;
			float acz = c.z - a.z;
			return acx * abz - abx * acz;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool SamePoint(float3 a, float3 b) => math.lengthsq(a - b) < SamePointSqr;

		/// <summary>Distance across the ground between two points.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static float GroundDistance(float3 a, float3 b) => math.length(new float2(b.x - a.x, b.z - a.z));

		/// <summary>The middle of a portal: where a link's start or end lies when its portal has a width.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static float3 Midpoint(float3 left, float3 right) => (left + right) * 0.5f;

		/// <summary>
		/// The corners of the shortest way from <paramref name="start"/> through a run of portals to <paramref name="end"/>:
		/// the simple stupid funnel (string pulling), stopping after <paramref name="maxCorners"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Portal <c>i</c> is the edge between corridor nodes <c>i</c> and <c>i + 1</c>, its sides as the NavMesh gives them for
		/// that direction of travel. The start is a portal of zero width before the first and the end one after the last,
		/// so a path with no portals is the straight line to the end.
		/// </para>
		/// <para>
		/// The start is never a corner, and a corner within <see cref="CornerEpsilon"/> of it is skipped: the body is already
		/// there. The scan is capped well beyond what any corridor needs, so degenerate portals cannot hold a job.
		/// </para>
		/// </remarks>
		/// <param name="start">Where the body stands.</param>
		/// <param name="left">Portal left points.</param>
		/// <param name="right">Portal right points.</param>
		/// <param name="first">Index of the first portal to pass.</param>
		/// <param name="count">How many portals to pass.</param>
		/// <param name="end">Where the run ends: the goal, or the start of a link.</param>
		/// <param name="corners">Receives the corners.</param>
		/// <param name="cornerOffset">Where in <paramref name="corners"/> to write the first.</param>
		/// <param name="maxCorners">The most corners to write.</param>
		/// <param name="reachedEnd">True when the last corner written is <paramref name="end"/>.</param>
		/// <returns>The number of corners written.</returns>
		public static int FindCorners(float3 start, NativeArray<float3> left, NativeArray<float3> right, int first, int count,
			float3 end, NativeArray<float3> corners, int cornerOffset, int maxCorners, out bool reachedEnd)
		{
			reachedEnd = false;
			if (maxCorners <= 0)
			{
				return 0;
			}
			if (count < 0)
			{
				count = 0;
			}

			int written = 0;
			float3 apex = start;
			float3 portalLeft = start;
			float3 portalRight = start;
			int apexIndex = -1;
			int leftIndex = -1;
			int rightIndex = -1;
			int guard = (count + 2) * 4 + 8;

			for (int i = 0; i <= count && written < maxCorners && guard-- > 0; i++)
			{
				float3 l;
				float3 r;
				if (i < count)
				{
					l = left[first + i];
					r = right[first + i];
				}
				else
				{
					l = end;
					r = end;
				}

				// The right side: narrow it, or, when it crosses the left, the left is a corner.
				if (TriArea2(apex, portalRight, r) <= 0f)
				{
					if (SamePoint(apex, portalRight) || TriArea2(apex, portalLeft, r) > 0f)
					{
						portalRight = r;
						rightIndex = i;
					}
					else
					{
						apex = portalLeft;
						apexIndex = leftIndex;
						AddCorner(apex, start, corners, cornerOffset, ref written);
						portalLeft = apex;
						portalRight = apex;
						leftIndex = apexIndex;
						rightIndex = apexIndex;
						i = apexIndex;
						continue;
					}
				}

				// The left side, the same way round.
				if (TriArea2(apex, portalLeft, l) >= 0f)
				{
					if (SamePoint(apex, portalLeft) || TriArea2(apex, portalRight, l) < 0f)
					{
						portalLeft = l;
						leftIndex = i;
					}
					else
					{
						apex = portalRight;
						apexIndex = rightIndex;
						AddCorner(apex, start, corners, cornerOffset, ref written);
						portalLeft = apex;
						portalRight = apex;
						leftIndex = apexIndex;
						rightIndex = apexIndex;
						i = apexIndex;
						continue;
					}
				}
			}

			if (written > 0 && SamePoint(corners[cornerOffset + written - 1], end))
			{
				// The funnel closed on the end itself (its last portal is the end), so it is already the last corner.
				reachedEnd = true;
			}
			else if (written < maxCorners)
			{
				// The end is always the last corner, even when it is where the body stands: that is what "arrived" reads.
				corners[cornerOffset + written] = end;
				written++;
				reachedEnd = true;
			}
			return written;
		}

		private static void AddCorner(float3 corner, float3 start, NativeArray<float3> corners, int offset, ref int written)
		{
			if (GroundDistance(start, corner) < CornerEpsilon)
			{
				return;
			}
			if (written > 0 && SamePoint(corners[offset + written - 1], corner))
			{
				return;
			}
			corners[offset + written] = corner;
			written++;
		}

		/// <summary>Length of the way from <paramref name="from"/> through the corners, in metres.</summary>
		public static float CornerPathLength(float3 from, NativeArray<float3> corners, int offset, int count)
		{
			float length = 0f;
			float3 previous = from;
			for (int i = 0; i < count; i++)
			{
				float3 corner = corners[offset + i];
				length += math.distance(previous, corner);
				previous = corner;
			}
			return length;
		}

		/// <summary>
		/// The corridor index of <paramref name="node"/> at or after <paramref name="head"/>, or -1 when the body has left the
		/// corridor (a push off it, or a mesh that changed under it).
		/// </summary>
		public static int FindNode(NativeArray<NavNode> corridor, int offset, int head, int count, NavNode node)
		{
			for (int i = head; i < count; i++)
			{
				if (corridor[offset + i] == node)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>The corridor index of the first link node at or after <paramref name="from"/>, or -1 when there is none.</summary>
		public static int FirstLink(NativeArray<byte> isLink, int offset, int from, int count)
		{
			for (int i = from < 0 ? 0 : from; i < count; i++)
			{
				if (isLink[offset + i] != 0)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>
		/// An agent's corners from where it stands along its corridor (from <see cref="NpcAgentState.CorridorHead"/>): to the
		/// goal, or to the start of the first link ahead, whose two ends are recorded for the brain's walk of it.
		/// </summary>
		/// <param name="s">The agent; its corner count, link and corner flags are written.</param>
		/// <param name="dense">Its dense index, which places its blocks in the arrays.</param>
		/// <param name="maxCorridor">Corridor nodes per agent block.</param>
		/// <param name="left">Portal left points.</param>
		/// <param name="right">Portal right points.</param>
		/// <param name="isLink">Which corridor nodes are links.</param>
		/// <param name="corners">Receives the corners.</param>
		/// <param name="reachedEnd">True when the corners run to the goal or the link.</param>
		/// <param name="remaining">Metres along the corners; infinity without a path.</param>
		public static void PullCorners(ref NpcAgentState s, int dense, int maxCorridor, NativeArray<float3> left, NativeArray<float3> right,
			NativeArray<byte> isLink, NativeArray<float3> corners, out bool reachedEnd, out float remaining)
		{
			reachedEnd = false;
			remaining = float.PositiveInfinity;
			int nodeBase = dense * maxCorridor;
			int cornerBase = dense * MaxCorners;
			if (!s.Has(NpcAgentFlags.HasPath) || s.CorridorCount <= 0)
			{
				s.CornerCount = 0;
				s.LinkIndex = -1;
				s.Set(NpcAgentFlags.CornersReachEnd, false);
				s.Set(NpcAgentFlags.CornersEndAtLink, false);
				return;
			}

			float3 position = s.Location.position;
			int link = FirstLink(isLink, nodeBase, s.CorridorHead + 1, s.CorridorCount);
			float3 end;
			int portals;
			if (link > s.CorridorHead)
			{
				// A link's portal from the polygon before it is its start; from it to the polygon after, its end.
				end = Midpoint(left[nodeBase + link - 1], right[nodeBase + link - 1]);
				portals = link - 1 - s.CorridorHead;
				s.LinkIndex = link;
				s.LinkStart = end;
				s.LinkEnd = link + 1 < s.CorridorCount ? Midpoint(left[nodeBase + link], right[nodeBase + link]) : s.PathEnd;
			}
			else
			{
				end = s.PathEnd;
				portals = s.CorridorCount - 1 - s.CorridorHead;
				s.LinkIndex = -1;
			}

			s.CornerCount = FindCorners(position, left, right, nodeBase + s.CorridorHead, portals, end, corners, cornerBase, MaxCorners, out reachedEnd);
			remaining = CornerPathLength(position, corners, cornerBase, s.CornerCount);
			s.Set(NpcAgentFlags.CornersReachEnd, reachedEnd);
			s.Set(NpcAgentFlags.CornersEndAtLink, reachedEnd && s.LinkIndex >= 0);
		}

		/// <summary>
		/// The velocity a body wants: toward <paramref name="corner"/> across the ground at <paramref name="speed"/>, slowed
		/// near the goal so it can stop there with <paramref name="acceleration"/>, and zero once it is within the stopping
		/// distance.
		/// </summary>
		/// <param name="position">Where the body stands.</param>
		/// <param name="corner">The next corner.</param>
		/// <param name="remaining">Metres left along the corners.</param>
		/// <param name="brake">True when the corners end at the goal (not at a link, nor a truncated corridor's end).</param>
		/// <param name="speed">Top speed, m/s.</param>
		/// <param name="acceleration">The most the velocity changes per second, m/s².</param>
		/// <param name="stoppingDistance">How short of the goal counts as there.</param>
		public static float3 DesiredVelocity(float3 position, float3 corner, float remaining, bool brake, float speed, float acceleration, float stoppingDistance)
		{
			if (brake && HasArrived(remaining, stoppingDistance))
			{
				return float3.zero;
			}
			float3 toward = corner - position;
			toward.y = 0f;
			float length = math.length(toward);
			if (length < 1e-5f)
			{
				return float3.zero;
			}
			float desiredSpeed = math.max(0f, speed);
			if (brake && acceleration > 0f)
			{
				// The speed it can still shed in the distance left: v² = 2as.
				desiredSpeed = math.min(desiredSpeed, math.sqrt(2f * acceleration * math.max(0f, remaining - math.max(0f, stoppingDistance))));
			}
			return toward / length * desiredSpeed;
		}

		/// <summary>Whether a body this far along its corners from the goal has arrived.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool HasArrived(float remaining, float stoppingDistance)
		{
			return remaining <= math.max(stoppingDistance, 0f) + ArriveEpsilon;
		}

		/// <summary>
		/// <paramref name="velocity"/> moved toward <paramref name="desired"/> by at most <paramref name="acceleration"/> ×
		/// <paramref name="tickDelta"/>. No acceleration limit (zero or less) takes the desired velocity at once.
		/// </summary>
		public static float3 Accelerate(float3 velocity, float3 desired, float acceleration, float tickDelta)
		{
			if (acceleration <= 0f || tickDelta <= 0f)
			{
				return desired;
			}
			float3 change = desired - velocity;
			float most = acceleration * tickDelta;
			float length = math.length(change);
			if (length > most)
			{
				change *= most / length;
			}
			return velocity + change;
		}

		/// <summary>A step no longer, across the ground, than <paramref name="most"/>: a body never walks past its goal.</summary>
		public static float3 ClampStep(float3 step, float most)
		{
			most = math.max(0f, most);
			float length = math.length(new float2(step.x, step.z));
			if (length <= most || length < 1e-6f)
			{
				return step;
			}
			return step * (most / length);
		}

		/// <summary>
		/// Whether a body <paramref name="distanceToLink"/> from a link's start, stepping <paramref name="stepLength"/> this
		/// tick, steps onto the link now. It is placed exactly on the start and the link is surfaced to the brain, which walks
		/// it (AIController.Climbing).
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool ReachesLink(float distanceToLink, float stepLength)
		{
			return distanceToLink <= math.max(0f, stepLength) + LinkArriveEpsilon;
		}

		/// <summary>
		/// Whether a tick's step has to be written: the body moves, or something else moved it away from its NavMesh point.
		/// Across the ground only, as <see cref="AIController.NeedsAgentWrite"/>: a swimmer floats over the point it walks.
		/// </summary>
		public static bool NeedsMove(float3 step, float3 agentPosition, float3 bodyPosition)
		{
			return math.abs(step.x) > 0f || math.abs(step.z) > 0f ||
				math.abs(agentPosition.x - bodyPosition.x) > MoveEpsilon ||
				math.abs(agentPosition.z - bodyPosition.z) > MoveEpsilon;
		}

		/// <summary>
		/// <paramref name="from"/> turned toward <paramref name="to"/> by at most <paramref name="maxDegrees"/>: Unity's
		/// <c>Quaternion.RotateTowards</c>, in code a job can run.
		/// </summary>
		public static quaternion RotateTowards(quaternion from, quaternion to, float maxDegrees)
		{
			float dot = math.min(math.abs(math.dot(from.value, to.value)), 1f);
			if (dot > 0.999999f)
			{
				return to;
			}
			float angle = math.degrees(math.acos(dot) * 2f);
			float t = math.min(1f, math.max(0f, maxDegrees) / angle);
			return math.slerp(from, to, t);
		}

		/// <summary>
		/// The heading after one tick of turning toward <paramref name="velocity"/> across the ground at
		/// <paramref name="angularSpeed"/> degrees a second: <see cref="AIController.ResolveTickHeading"/> for the jobs.
		/// Below <see cref="AIController.HEADING_SPEED_THRESHOLD"/> the heading is left alone.
		/// </summary>
		/// <returns>True when the heading changed.</returns>
		public static bool ResolveHeading(quaternion current, float3 velocity, float angularSpeed, float tickDelta, out quaternion result)
		{
			result = current;
			velocity.y = 0f;
			float threshold = AIController.HEADING_SPEED_THRESHOLD;
			if (math.lengthsq(velocity) < threshold * threshold)
			{
				return false;
			}
			quaternion target = quaternion.LookRotationSafe(math.normalize(velocity), new float3(0f, 1f, 0f));
			result = RotateTowards(current, target, math.max(0f, angularSpeed) * tickDelta);
			// Unity's quaternion equality: the same rotation within its dot tolerance.
			return !(math.abs(math.dot(result.value, current.value)) > 0.999999f);
		}
	}
}
