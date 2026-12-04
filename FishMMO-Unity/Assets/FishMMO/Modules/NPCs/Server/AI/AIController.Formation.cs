namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A perimeter patrol's formation, as one rider takes part in it (<see cref="PatrolFormation"/>): handed over by the
	/// spawner at spawn (<see cref="AIBrainHost.Prepare"/>) and dropped when the NPC leaves the world.
	/// </summary>
	public partial class AIController
	{
		/// <summary>The patrol this NPC rides with, or null.</summary>
		public PatrolFormation Formation { get; private set; }

		/// <summary>Joins <paramref name="formation"/> for this life, or none when it is null.</summary>
		internal void JoinFormation(PatrolFormation formation)
		{
			LeaveFormation();
			if (formation == null)
			{
				return;
			}
			Formation = formation;
			formation.Join(this);
		}

		/// <summary>Leaves its formation (despawn, pool, destroy).</summary>
		internal void LeaveFormation()
		{
			if (Formation != null)
			{
				Formation.Leave(this);
			}
			Formation = null;
		}

		/// <summary>True while another member leads this NPC's patrol: it rides in its slot rather than on the loop.</summary>
		internal bool FollowsInFormation => Formation != null && Formation.HasLeaderOtherThan(this);

		/// <summary>Rides on toward loop point <paramref name="index"/>: a new leader taking over where the old one was heading.</summary>
		/// <returns>True if the destination was set.</returns>
		internal bool ResumeRouteAt(int index)
		{
			if (Waypoints == null || index < 0 || index >= Waypoints.Length || !AgentIsUsable())
			{
				return false;
			}
			CurrentWaypointIndex = index;
			return TryMoveTo(Waypoints[index], throttle: false) != AIMovementResult.Failed;
		}
	}
}
