using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The way from the entrance to the boss as whoever walks it for the first time should find it: the spaces it goes through
	/// and the openings it goes out by. Light and arches point it out; everything else stays darker.
	/// </summary>
	public sealed class DungeonLead
	{
		private readonly DungeonPlan plan;
		private readonly bool[] on;

		/// <summary>The openings, each from the side one comes to it on, in walking order.</summary>
		public readonly List<(Cell Cell, int Side)> Openings = new List<(Cell, int)>();

		public DungeonLead(DungeonPlan plan)
		{
			this.plan = plan;
			on = new bool[plan.Spaces.Count];
			var rooms = new List<int>();
			for (int index = 0; ; index++)
			{
				int room = plan.Spaces.FindIndex(space => space.IsRoom && space.MainIndex == index);
				if (room < 0)
				{
					break;
				}
				on[room] = true;
				rooms.Add(room);
			}
			// The doors of each space, in the order the plan has them.
			var doors = new List<(DungeonDoor Door, int To)>[plan.Spaces.Count];
			for (int i = 0; i < doors.Length; i++)
			{
				doors[i] = new List<(DungeonDoor, int)>();
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				int a = plan[door.From].Space, b = plan[door.To].Space;
				if (a >= 0 && b >= 0 && a != b && (door.Kind == EdgeKind.Arch || door.Kind == EdgeKind.Locked))
				{
					doors[a].Add((door, b));
					doors[b].Add((door, a));
				}
			}
			for (int i = 0; i + 1 < rooms.Count; i++)
			{
				Join(rooms[i], rooms[i + 1], doors);
			}
		}

		/// <summary>Whether a space is on that way.</summary>
		public bool Leads(int space) => space >= 0 && space < on.Length && on[space];

		/// <summary>The fewest spaces from one room of the way to the next, not through a third.</summary>
		private void Join(int from, int to, List<(DungeonDoor Door, int To)>[] doors)
		{
			var came = new (DungeonDoor Door, int From)[on.Length];
			var queue = new Queue<int>();
			queue.Enqueue(from);
			while (queue.Count > 0 && came[to].Door == null)
			{
				int space = queue.Dequeue();
				foreach ((DungeonDoor door, int next) in doors[space])
				{
					if (next != from && came[next].Door == null && (next == to || !on[next]))
					{
						came[next] = (door, space);
						queue.Enqueue(next);
					}
				}
			}
			if (came[to].Door == null)
			{
				return;
			}
			int first = Openings.Count;
			for (int at = to; at != from; at = came[at].From)
			{
				on[at] = true;
				DungeonDoor door = came[at].Door;
				Openings.Insert(first, plan[door.From].Space == came[at].From ? (door.From, door.Side) : (door.To, Sides.Back(door.Side)));
			}
		}
	}
}
