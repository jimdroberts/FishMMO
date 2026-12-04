namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>
	/// The slot ids scene object parking hands out: a fixed stack of free ids, sized once, that refuses and counts past its
	/// capacity instead of growing.
	/// </summary>
	public sealed class SceneObjectSlots
	{
		private readonly int[] free;
		private readonly bool[] inUse;
		private int freeCount;

		/// <summary>Makes <paramref name="capacity"/> slots, all free; the lowest ids are handed out first.</summary>
		/// <param name="capacity">The most slots at once.</param>
		public SceneObjectSlots(int capacity)
		{
			free = new int[capacity];
			inUse = new bool[capacity];
			for (int i = 0; i < capacity; i++)
			{
				free[i] = capacity - 1 - i;
			}
			freeCount = capacity;
		}

		/// <summary>The most slots at once.</summary>
		public int Capacity => free.Length;

		/// <summary>Slots in use now.</summary>
		public int InUse => free.Length - freeCount;

		/// <summary>Slots asked for while every one was in use.</summary>
		public long Refused { get; private set; }

		/// <summary>True when <paramref name="slot"/> is handed out.</summary>
		/// <param name="slot">A slot id.</param>
		/// <returns>Whether it is in use.</returns>
		public bool IsInUse(int slot) => slot >= 0 && slot < inUse.Length && inUse[slot];

		/// <summary>Takes a free slot.</summary>
		/// <returns>Its id, or -1 (counted in <see cref="Refused"/>) when none is free.</returns>
		public int Take()
		{
			if (freeCount == 0)
			{
				Refused++;
				return -1;
			}
			int slot = free[--freeCount];
			inUse[slot] = true;
			return slot;
		}

		/// <summary>Gives a slot back; one not in use is ignored.</summary>
		/// <param name="slot">The slot id.</param>
		/// <returns>True when it was in use.</returns>
		public bool Return(int slot)
		{
			if (!IsInUse(slot))
			{
				return false;
			}
			inUse[slot] = false;
			free[freeCount++] = slot;
			return true;
		}

		/// <summary>Counts a refusal made for another reason (a full table), so every refused object shows in one number.</summary>
		public void CountRefusal() => Refused++;
	}
}
