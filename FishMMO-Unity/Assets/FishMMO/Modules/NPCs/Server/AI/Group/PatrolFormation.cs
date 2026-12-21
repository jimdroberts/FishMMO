using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// One perimeter patrol riding together: a leader rides the loop, the rest hold slots around it that turn with it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Owned by the spawner</b> whose loop the patrol rides (<c>SpawnerRuntime</c>): every NPC it spawns joins
	/// (<see cref="AIController.JoinFormation"/>) and leaves when it leaves the world. Before this every rider walked the
	/// loop alone from the same spawn point, so the patrol rode nose to tail in single file.
	/// </para>
	/// <para>
	/// <b>Who rides in it is who is patrolling.</b> A member fighting, walking back to the loop or dead is not in it; the
	/// shape (<see cref="PatrolFormationRules.Slots"/>) follows how many are, so a wedge of three that loses one to a fight
	/// closes up to a pair and opens out again when it returns. The leader is sticky: it keeps the lead while it patrols,
	/// and when it leaves, the first member that joined takes over the loop where the leader was heading.
	/// </para>
	/// <para>
	/// Computed on demand by the members' patrol updates, at most once a server tick for the facing and the lag, both by the
	/// server's tick count and not the engine's clock; a handful of riders, no allocation.
	/// </para>
	/// </remarks>
	public sealed class PatrolFormation
	{
		private readonly List<AIController> members = new List<AIController>(4);
		private readonly List<AIController> riding = new List<AIController>(4);
		private readonly List<AIController> scratchRiding = new List<AIController>(4);
		private readonly List<Vector2> slotOf = new List<Vector2>(4);
		private readonly List<Vector2> slots = new List<Vector2>(4);
		private readonly List<float> lateral = new List<float>(4);
		private readonly List<int> assignment = new List<int>(4);
		private readonly List<int> sortA = new List<int>(4);
		private readonly List<int> sortB = new List<int>(4);

		private AIController leader;
		private AIController routeLeader;
		private bool assignedMounted;
		private Vector3 heading;
		private bool hasHeading;
		private uint headingTick;
		private uint tickUpdated;
		private bool updatedOnce;

		/// <summary>The loop index the leader is riding toward: where a new leader takes over. -1 before anyone has led.</summary>
		public int RouteIndex { get; private set; } = -1;

		/// <summary>The furthest any follower (not lost) is from its slot this tick, metres.</summary>
		public float WorstLagMetres { get; private set; }

		/// <summary>How many are patrolling together, the leader included.</summary>
		public int RidingCount
		{
			get
			{
				Refresh();
				return riding.Count;
			}
		}

		/// <summary>Adds <paramref name="brain"/> (the end of the line: it follows until it is the first left).</summary>
		internal void Join(AIController brain)
		{
			if (brain != null && !members.Contains(brain))
			{
				members.Add(brain);
			}
		}

		/// <summary>Removes <paramref name="brain"/>.</summary>
		internal void Leave(AIController brain)
		{
			members.Remove(brain);
			if (ReferenceEquals(leader, brain))
			{
				leader = null;
			}
			if (ReferenceEquals(routeLeader, brain))
			{
				routeLeader = null;
			}
			int at = riding.IndexOf(brain);
			if (at >= 0)
			{
				// Forces a fresh shape on the next refresh.
				riding.Clear();
				slotOf.Clear();
			}
		}

		/// <summary>Whether a member other than <paramref name="brain"/> leads the patrol right now.</summary>
		internal bool HasLeaderOtherThan(AIController brain)
		{
			Refresh();
			return leader != null && !ReferenceEquals(leader, brain);
		}

		/// <summary>
		/// The leader reports in from its patrol update. True when it has just taken the lead: it should ride on toward
		/// <see cref="RouteIndex"/> (when that is set) rather than wherever it was going.
		/// </summary>
		internal bool TakeLead(AIController brain)
		{
			if (ReferenceEquals(routeLeader, brain))
			{
				return false;
			}
			routeLeader = brain;
			return true;
		}

		/// <summary>The leader is riding toward loop point <paramref name="index"/>.</summary>
		internal void NoteRoute(int index)
		{
			RouteIndex = index;
		}

		/// <summary>
		/// Where <paramref name="follower"/> should ride: its slot in the world, the formation's facing, and its leader.
		/// False for the leader, a member riding alone, or one not patrolling.
		/// </summary>
		internal bool TryGetSlot(AIController follower, out Vector3 slot, out Vector3 forward, out AIController lead)
		{
			Refresh();
			slot = default;
			forward = heading;
			lead = leader;
			if (leader == null || ReferenceEquals(leader, follower) || !hasHeading)
			{
				return false;
			}
			int at = riding.IndexOf(follower);
			if (at < 0)
			{
				return false;
			}
			slot = leader.Character.Transform.position + PatrolFormationRules.ToWorld(slotOf[at], heading);
			return true;
		}

		/// <summary>Brings the riding set, the leader, the slots, the facing and the lag up to date.</summary>
		private void Refresh()
		{
			scratchRiding.Clear();
			for (int i = 0; i < members.Count; ++i)
			{
				AIController m = members[i];
				if (IsRiding(m))
				{
					scratchRiding.Add(m);
				}
			}

			bool changed = scratchRiding.Count != riding.Count;
			for (int i = 0; !changed && i < riding.Count; ++i)
			{
				changed = !ReferenceEquals(scratchRiding[i], riding[i]);
			}

			// Sticky: the leader keeps the lead while it patrols; otherwise the first that joined.
			bool leaderChanged = false;
			if (leader == null || !scratchRiding.Contains(leader))
			{
				leader = scratchRiding.Count > 0 ? scratchRiding[0] : null;
				leaderChanged = true;
				hasHeading = false;
			}
			if (leader == null)
			{
				riding.Clear();
				slotOf.Clear();
				WorstLagMetres = 0f;
				return;
			}

			Nucleus.Managers.NetworkLoop.NetworkLoopManager clock = leader.NetworkLoopManager;
			uint tick = clock != null ? clock.Tick : 0u;
			bool due = !updatedOnce || tick != tickUpdated;
			if (due || leaderChanged)
			{
				UpdateHeading(tick, clock != null ? (float)clock.TickDelta() : 0f);
			}

			bool mounted = leader.IsMounted;
			if (changed || leaderChanged || mounted != assignedMounted || slotOf.Count != riding.Count)
			{
				riding.Clear();
				riding.AddRange(scratchRiding);
				Reassign(mounted);
			}

			if (due)
			{
				updatedOnce = true;
				tickUpdated = tick;
				UpdateLag();
			}
		}

		/// <summary>Whether <paramref name="m"/> is out on the loop with the patrol now.</summary>
		private static bool IsRiding(AIController m)
		{
			return m != null && m.isActiveAndEnabled && m.Prepared && m.Character != null && m.PatrolState != null &&
				ReferenceEquals(m.CurrentState, m.PatrolState);
		}

		/// <summary>Turns the facing toward the leader's motion (or toward its next loop point while it stands), at most <see cref="PatrolFormationRules.TurnDegreesPerSecond"/>.</summary>
		private void UpdateHeading(uint tick, float tickSeconds)
		{
			Vector3 at = leader.Character.Transform.position;
			Vector3 target = leader.Navigator != null ? leader.Navigator.Velocity : Vector3.zero;
			target.y = 0f;
			if (target.sqrMagnitude < 0.09f)
			{
				Vector3[] route = leader.Waypoints;
				int index = leader.CurrentWaypointIndex;
				target = route != null && index >= 0 && index < route.Length ? route[index] - at : Vector3.zero;
				target.y = 0f;
			}
			if (target.sqrMagnitude < 0.0001f)
			{
				if (!hasHeading)
				{
					Vector3 facing = leader.Character.Transform.forward;
					facing.y = 0f;
					target = facing.sqrMagnitude > 0.0001f ? facing : Vector3.forward;
				}
				else
				{
					headingTick = tick;
					return;
				}
			}
			target.Normalize();

			if (!hasHeading)
			{
				heading = target;
				hasHeading = true;
			}
			else
			{
				float dt = Mathf.Clamp((tick - headingTick) * tickSeconds, 0f, 1f);
				heading = Vector3.RotateTowards(heading, target, PatrolFormationRules.TurnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
				heading.y = 0f;
				heading.Normalize();
			}
			headingTick = tick;
		}

		/// <summary>Lays out the shape for the riders now, and gives each follower the slot on its side.</summary>
		private void Reassign(bool mounted)
		{
			assignedMounted = mounted;
			PatrolFormationRules.Spacing(mounted, out float lateralGap, out float depthGap);
			PatrolFormationRules.Slots(riding.Count, lateralGap, depthGap, slots);

			Vector3 leaderAt = leader.Character.Transform.position;
			Vector3 right = new Vector3(heading.z, 0f, -heading.x);

			/* A pair rides abreast on the side away from the town: the loop runs just outside the settlement's edge, and the
			 * inner side is its walls and buildings. The loop turns one way all round, so the side holds. */
			TownWard ward = leader.Ward;
			if (riding.Count == 2 && ward != null && slots.Count == 1 && Vector3.Dot(leaderAt - ward.Centre, right) < 0f)
			{
				slots[0] = new Vector2(-slots[0].x, slots[0].y);
			}

			lateral.Clear();
			for (int i = 0; i < riding.Count; ++i)
			{
				AIController m = riding[i];
				if (ReferenceEquals(m, leader))
				{
					continue;
				}
				lateral.Add(Vector3.Dot(m.Character.Transform.position - leaderAt, right));
			}
			PatrolFormationRules.Assign(lateral, slots, assignment, sortA, sortB);

			slotOf.Clear();
			int follower = 0;
			for (int i = 0; i < riding.Count; ++i)
			{
				if (ReferenceEquals(riding[i], leader))
				{
					slotOf.Add(Vector2.zero);
					continue;
				}
				int s = assignment[follower++];
				slotOf.Add(s >= 0 && s < slots.Count ? slots[s] : Vector2.zero);
			}
		}

		/// <summary>The furthest a follower within <see cref="PatrolFormationRules.LostMetres"/> is from its slot.</summary>
		private void UpdateLag()
		{
			float worst = 0f;
			Vector3 leaderAt = leader.Character.Transform.position;
			for (int i = 0; i < riding.Count; ++i)
			{
				AIController m = riding[i];
				if (ReferenceEquals(m, leader) || i >= slotOf.Count)
				{
					continue;
				}
				Vector3 off = leaderAt + PatrolFormationRules.ToWorld(slotOf[i], heading) - m.Character.Transform.position;
				off.y = 0f;
				float d = off.magnitude;
				if (d <= PatrolFormationRules.LostMetres && d > worst)
				{
					worst = d;
				}
			}
			WorstLagMetres = worst;
		}
	}
}
