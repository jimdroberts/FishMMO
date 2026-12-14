using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The errand a raid (or its aftermath) has given an NPC, over whatever its archetype would do by itself
	/// (<see cref="AIController.RaidOrder"/>). None for every other NPC.
	/// </summary>
	public enum RaidOrder : byte
	{
		/// <summary>No order: the archetype's own behaviour.</summary>
		None = 0,

		/// <summary>Walk a route to a town, fighting what it meets on the way (<see cref="AIController.BeginMarch"/>).</summary>
		March = 1,

		/// <summary>Hold the ground around the route's end, fighting there (reached at the end of a march).</summary>
		Hold = 2,

		/// <summary>Walk a route back, fighting only what attacks it (<see cref="AIController.BeginRetreat"/>).</summary>
		Retreat = 3,

		/// <summary>Run to a place, never fighting (<see cref="AIController.BeginFlee"/>).</summary>
		Flee = 4,

		/// <summary>Stand bound where it is: no movement, no fight, nobody's target by choice (<see cref="AIController.BeginCaptive"/>).</summary>
		Captive = 5,
	}

	/// <summary>
	/// The rules of raid orders as pure functions over plain values, so they can be pinned without a scene: what each order
	/// lets an NPC do, how far it may chase, the column a party marches in, and the LOD floor an order holds a brain at.
	/// </summary>
	public static class RaidOrderRules
	{
		/// <summary>How far from where its fight began a marching NPC chases before it breaks off back to the route, metres.</summary>
		public const float MarchChaseMetres = 40f;

		/// <summary>How far past the hold radius a holding NPC chases before it breaks off back to the ground it holds, metres.</summary>
		public const float HoldChaseMarginMetres = 20f;

		/// <summary>How far from where it was attacked a retreating NPC chases before it breaks off back to its way out, metres.</summary>
		public const float RetreatChaseMetres = 25f;

		/// <summary>Seconds between the chase checks of a fighting NPC under an order.</summary>
		public const float ChaseCheckSeconds = 1f;

		/// <summary>Horizontal distance to a route point that counts as reaching it, metres.</summary>
		public const float WaypointArrivalMetres = 3.5f;

		/// <summary>Horizontal distance to a flight's or a retreat's goal that counts as there, metres.</summary>
		public const float GoalArrivalMetres = 3f;

		/// <summary>Sideways spacing of the marching column's files, metres.</summary>
		public const float ColumnSpacingMetres = 2.5f;

		/// <summary>Files in the marching column (the party walks this many abreast).</summary>
		public const int ColumnFiles = 3;

		/// <summary>Route points a marcher may run ahead of its party's slowest marcher before it waits.</summary>
		public const int MaxLegsAhead = 1;

		/// <summary>The longest a marcher waits for its party at one route point, seconds, so a stuck member cannot stall it.</summary>
		public const float MaxWaitSeconds = 15f;

		/// <summary>Failed requests for one route point before the marcher skips to the next.</summary>
		public const int MaxLegFailures = 3;

		/// <summary>The shortest pause at a point of the held ground, seconds.</summary>
		public const float HoldPauseMinSeconds = 2f;

		/// <summary>The longest pause at a point of the held ground, seconds.</summary>
		public const float HoldPauseMaxSeconds = 6f;

		/// <summary>How much of the hold radius a holding NPC wanders over (the rest is room to fight in).</summary>
		public const float HoldWanderFraction = 0.8f;

		/// <summary>Seconds between the updates of the raid states.</summary>
		public const float StateUpdateSeconds = 0.5f;

		/// <summary>Seconds between a captive's updates (it does nothing).</summary>
		public const float CaptiveUpdateSeconds = 2f;

		/// <summary>Whether an NPC under <paramref name="order"/> answers a hit, a pack alert or a taunt by fighting.</summary>
		public static bool AnswersThreat(RaidOrder order)
		{
			return order != RaidOrder.Flee && order != RaidOrder.Captive;
		}

		/// <summary>Whether an NPC under <paramref name="order"/> looks for enemies (the sweep) by itself.</summary>
		public static bool Sweeps(RaidOrder order)
		{
			return order == RaidOrder.None || order == RaidOrder.March || order == RaidOrder.Hold;
		}

		/// <summary>
		/// Whether a transition into a state is kept as asked under <paramref name="order"/>, rather than turned into the
		/// order's own state: no order keeps everything; an order keeps its own raid states and, when the NPC may fight
		/// (<see cref="AnswersThreat"/>), the states of a fight (attacking, and the combat sub-states that keep the target).
		/// Every calm state (idle, wander, patrol, return home, shelter) becomes the order's.
		/// </summary>
		/// <param name="order">The NPC's order.</param>
		/// <param name="isRaidState">True when the state asked for is one of the raid states.</param>
		/// <param name="isCombatState">True when it is an attacking state or a combat sub-state.</param>
		/// <returns>True to keep the transition as asked.</returns>
		public static bool KeepsTransition(RaidOrder order, bool isRaidState, bool isCombatState)
		{
			if (order == RaidOrder.None || isRaidState)
			{
				return true;
			}
			return isCombatState && AnswersThreat(order);
		}

		/// <summary>
		/// How far a fighting NPC under <paramref name="order"/> may be from its anchor (where the fight began; for a hold, the
		/// centre) before it breaks off. Infinity for no order (the archetype's own leash applies) and for orders that never fight.
		/// </summary>
		public static float ChaseRange(RaidOrder order, float holdRadius)
		{
			switch (order)
			{
				case RaidOrder.March: return MarchChaseMetres;
				case RaidOrder.Hold: return Mathf.Max(0f, holdRadius) + HoldChaseMarginMetres;
				case RaidOrder.Retreat: return RetreatChaseMetres;
				default: return float.PositiveInfinity;
			}
		}

		/// <summary>
		/// The LOD tier a brain under <paramref name="order"/> runs at: never below Nearby, so a raid's NPCs keep thinking,
		/// walking and fighting wherever the players are, and the Far and Dormant resets (heal, threat cleared, idle) never
		/// reach them. No order leaves the tier alone.
		/// </summary>
		public static AILodTier ClampTier(RaidOrder order, AILodTier tier)
		{
			if (order == RaidOrder.None || tier <= AILodTier.Nearby)
			{
				return tier;
			}
			return AILodTier.Nearby;
		}

		/// <summary>The sideways offset of file <paramref name="slot"/> of the column, metres (left negative, centre 0, right positive).</summary>
		public static float ColumnOffset(int slot)
		{
			int file = ((slot % ColumnFiles) + ColumnFiles) % ColumnFiles;
			return (file - (ColumnFiles - 1) * 0.5f) * ColumnSpacingMetres;
		}

		/// <summary>
		/// The point a marcher in file <paramref name="slot"/> heads for at route point <paramref name="point"/>, walking from
		/// <paramref name="previous"/>: the point moved sideways across the leg by the file's offset. The last point of the
		/// route is not offset (the party gathers on it).
		/// </summary>
		public static Vector3 FileTarget(Vector3 previous, Vector3 point, int slot, bool last)
		{
			if (last)
			{
				return point;
			}
			Vector3 along = point - previous;
			along.y = 0f;
			float length = along.magnitude;
			if (length < 0.01f)
			{
				return point;
			}
			Vector3 right = new Vector3(along.z / length, 0f, -along.x / length);
			return point + right * ColumnOffset(slot);
		}

		/// <summary>
		/// Whether a marcher at route point <paramref name="ownLeg"/> waits for its party, whose slowest marcher is at
		/// <paramref name="slowestLeg"/>, having waited <paramref name="waitedSeconds"/> at this point already.
		/// </summary>
		public static bool WaitsForParty(int ownLeg, int slowestLeg, float waitedSeconds)
		{
			return ownLeg - slowestLeg > MaxLegsAhead && waitedSeconds < MaxWaitSeconds;
		}

		/// <summary>The squared horizontal distance between two points.</summary>
		public static float FlatSqr(Vector3 a, Vector3 b)
		{
			float dx = a.x - b.x;
			float dz = a.z - b.z;
			return dx * dx + dz * dz;
		}

		/// <summary>
		/// The index of the route point nearest <paramref name="position"/> at or after <paramref name="from"/>, walking on
		/// while the next point is nearer than the current one: where a marcher resumes after a fight carried it along.
		/// </summary>
		public static int ResumeIndex(System.Collections.Generic.List<Vector3> route, int from, Vector3 position)
		{
			if (route == null || route.Count == 0)
			{
				return 0;
			}
			int index = Mathf.Clamp(from, 0, route.Count - 1);
			while (index + 1 < route.Count && FlatSqr(position, route[index + 1]) < FlatSqr(position, route[index]))
			{
				index++;
			}
			return index;
		}

		/// <summary>
		/// The index of the route point nearest <paramref name="position"/> at or before <paramref name="from"/>, walking back
		/// while the previous point is nearer: where a retreat (which walks the route backwards) resumes.
		/// </summary>
		public static int ResumeIndexBackward(System.Collections.Generic.List<Vector3> route, int from, Vector3 position)
		{
			if (route == null || route.Count == 0)
			{
				return 0;
			}
			int index = Mathf.Clamp(from, 0, route.Count - 1);
			while (index - 1 >= 0 && FlatSqr(position, route[index - 1]) < FlatSqr(position, route[index]))
			{
				index--;
			}
			return index;
		}

		/// <summary>The index of the route point nearest <paramref name="position"/>; 0 for an empty route.</summary>
		public static int NearestIndex(System.Collections.Generic.List<Vector3> route, Vector3 position)
		{
			int best = 0;
			float bestSqr = float.PositiveInfinity;
			if (route == null)
			{
				return 0;
			}
			for (int i = 0; i < route.Count; i++)
			{
				float sqr = FlatSqr(position, route[i]);
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					best = i;
				}
			}
			return best;
		}
	}
}
