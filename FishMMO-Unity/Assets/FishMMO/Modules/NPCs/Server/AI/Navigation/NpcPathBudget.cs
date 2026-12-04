namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The NavMesh nodes path searches may visit on one network tick, shared by every search in flight.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A path search is sliced: it visits a number of nodes, stops, and carries on next tick from where it was. The budget
	/// bounds what all of them together cost a tick, so a hundred NPCs choosing destinations on the same tick spread their
	/// searches over the next few ticks instead of spiking one. A request waits as <c>PathPending</c>, as it did on
	/// Unity's agent.
	/// </para>
	/// <para>
	/// Every slice is charged at least one node, even one that reports visiting none (a search that started and ended on
	/// the same polygon), so a tick always ends however many searches finish at once.
	/// </para>
	/// </remarks>
	public struct NpcPathBudget
	{
		/// <summary>Nodes still to be visited this tick.</summary>
		public int Remaining;

		/// <summary>A budget of <paramref name="nodesPerTick"/> for a new tick; at least one node, so searches always advance.</summary>
		public static NpcPathBudget ForTick(int nodesPerTick)
		{
			return new NpcPathBudget { Remaining = nodesPerTick > 0 ? nodesPerTick : 1 };
		}

		/// <summary>True once nothing is left this tick.</summary>
		public bool Exhausted => Remaining <= 0;

		/// <summary>The nodes the next slice may visit: whatever is left.</summary>
		public int Grant() => Remaining > 0 ? Remaining : 0;

		/// <summary>Charges a slice that visited <paramref name="visited"/> nodes: at least one.</summary>
		public void Spend(int visited)
		{
			Remaining -= visited > 1 ? visited : 1;
			if (Remaining < 0)
			{
				Remaining = 0;
			}
		}
	}
}
