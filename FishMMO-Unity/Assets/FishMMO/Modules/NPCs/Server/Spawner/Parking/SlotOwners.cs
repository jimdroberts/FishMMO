using System;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Which slots each owner holds, as one linked list per owner over the slots: adding, removing and finding an owner's next
	/// slot cost the same however many slots and owners there are. Allocates only when a new highest owner id appears.
	/// </summary>
	internal sealed class SlotOwners
	{
		private const int None = -1;

		private readonly int[] next;
		private readonly int[] previous;
		private readonly int[] ownerOf;
		private int[] first = Filled(16);

		public SlotOwners(int slots)
		{
			next = Filled(slots);
			previous = Filled(slots);
			ownerOf = Filled(slots);
		}

		/// <summary>One of <paramref name="owner"/>'s slots, the last one added; -1 when it has none.</summary>
		public int First(int owner) => (uint)owner < (uint)first.Length ? first[owner] : None;

		/// <summary>Gives <paramref name="slot"/> to <paramref name="owner"/>, taking it from whoever had it; a negative owner is nobody.</summary>
		public void Add(int owner, int slot)
		{
			Remove(slot);
			if (owner < 0)
			{
				return;
			}
			if (owner >= first.Length)
			{
				int[] grown = Filled(Math.Max(owner + 1, first.Length * 2));
				Array.Copy(first, grown, first.Length);
				first = grown;
			}
			int head = first[owner];
			next[slot] = head;
			if (head != None)
			{
				previous[head] = slot;
			}
			first[owner] = slot;
			ownerOf[slot] = owner;
		}

		/// <summary>Takes <paramref name="slot"/> from its owner; nothing when it has none.</summary>
		public void Remove(int slot)
		{
			int owner = ownerOf[slot];
			if (owner == None)
			{
				return;
			}
			int before = previous[slot], after = next[slot];
			if (before != None)
			{
				next[before] = after;
			}
			else
			{
				first[owner] = after;
			}
			if (after != None)
			{
				previous[after] = before;
			}
			next[slot] = previous[slot] = ownerOf[slot] = None;
		}

		private static int[] Filled(int length)
		{
			var array = new int[length];
			Array.Fill(array, None);
			return array;
		}
	}
}
