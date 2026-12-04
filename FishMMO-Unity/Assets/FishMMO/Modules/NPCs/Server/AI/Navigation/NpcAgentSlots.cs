using System;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// An NPC's claim on a slot in <see cref="NpcMovementSystem"/>. A freed slot's handle goes stale: its generation no
	/// longer matches, so a navigator that outlived its slot reads as having none rather than driving the next occupant.
	/// </summary>
	public readonly struct NpcAgentHandle : IEquatable<NpcAgentHandle>
	{
		/// <summary>The slot's stable id.</summary>
		public readonly int Id;

		/// <summary>The id's generation when it was handed out; zero is never handed out, so a default handle is invalid.</summary>
		public readonly int Generation;

		public NpcAgentHandle(int id, int generation)
		{
			Id = id;
			Generation = generation;
		}

		/// <summary>False for the default handle.</summary>
		public bool IsValid => Generation != 0;

		public bool Equals(NpcAgentHandle other) => Id == other.Id && Generation == other.Generation;

		public override bool Equals(object obj) => obj is NpcAgentHandle other && Equals(other);

		public override int GetHashCode() => (Id * 397) ^ Generation;
	}

	/// <summary>
	/// Stable ids over a dense range: the movement system keeps every live agent's data packed at indices 0 to
	/// <see cref="Count"/> - 1 so its jobs and its transform array walk no holes, while navigators hold ids that survive the
	/// packing.
	/// </summary>
	/// <remarks>
	/// Freeing moves the last dense entry into the freed one (swap-back), and says so, so the system can move that agent's
	/// data and its transform the same way. The arrays grow by doubling when a slot is handed out, never on a tick.
	/// </remarks>
	public sealed class NpcAgentSlots
	{
		private int[] idToDense;
		private int[] generations;
		private int[] denseToId;
		private int[] freeIds;
		private int freeCount;
		private int nextId;

		/// <summary>Live slots.</summary>
		public int Count { get; private set; }

		/// <param name="capacity">Slots to make room for at first.</param>
		public NpcAgentSlots(int capacity)
		{
			capacity = Math.Max(1, capacity);
			idToDense = new int[capacity];
			generations = new int[capacity];
			denseToId = new int[capacity];
			freeIds = new int[capacity];
		}

		/// <summary>Hands out a slot at the end of the dense range.</summary>
		/// <param name="dense">Its dense index: <see cref="Count"/> - 1 after the call.</param>
		public NpcAgentHandle Allocate(out int dense)
		{
			int id;
			if (freeCount > 0)
			{
				id = freeIds[--freeCount];
			}
			else
			{
				id = nextId++;
				if (id >= idToDense.Length)
				{
					int grown = idToDense.Length * 2;
					Array.Resize(ref idToDense, grown);
					Array.Resize(ref generations, grown);
					Array.Resize(ref freeIds, grown);
				}
			}
			dense = Count;
			if (dense >= denseToId.Length)
			{
				Array.Resize(ref denseToId, denseToId.Length * 2);
			}
			Count++;
			generations[id]++;
			if (generations[id] == 0)
			{
				// Wrapped after four billion reuses of one id: skip the never-valid zero.
				generations[id] = 1;
			}
			idToDense[id] = dense;
			denseToId[dense] = id;
			return new NpcAgentHandle(id, generations[id]);
		}

		/// <summary>The dense index of a live handle.</summary>
		/// <returns>False for a stale or default handle.</returns>
		public bool TryGetDense(NpcAgentHandle handle, out int dense)
		{
			int id = handle.Id;
			if (handle.Generation != 0 && (uint)id < (uint)nextId && generations[id] == handle.Generation)
			{
				dense = idToDense[id];
				return dense >= 0;
			}
			dense = -1;
			return false;
		}

		/// <summary>The id at a dense index.</summary>
		public int IdAt(int dense) => denseToId[dense];

		/// <summary>The live handle at a dense index.</summary>
		public NpcAgentHandle HandleAt(int dense)
		{
			int id = denseToId[dense];
			return new NpcAgentHandle(id, generations[id]);
		}

		/// <summary>
		/// Frees a slot, moving the last dense entry into its place.
		/// </summary>
		/// <param name="handle">The slot.</param>
		/// <param name="removed">The dense index freed.</param>
		/// <param name="moved">The dense index whose entry now sits at <paramref name="removed"/>, or -1 when the freed slot was the last.</param>
		/// <returns>False for a stale or default handle: nothing was freed.</returns>
		public bool Free(NpcAgentHandle handle, out int removed, out int moved)
		{
			moved = -1;
			if (!TryGetDense(handle, out removed))
			{
				return false;
			}
			int id = handle.Id;
			int last = Count - 1;
			if (removed != last)
			{
				int lastId = denseToId[last];
				denseToId[removed] = lastId;
				idToDense[lastId] = removed;
				moved = last;
			}
			Count--;
			idToDense[id] = -1;
			// The generation moves on now, so the freed handle is stale before the id is handed out again.
			generations[id]++;
			if (generations[id] == 0)
			{
				generations[id] = 1;
			}
			freeIds[freeCount++] = id;
			return true;
		}
	}
}
