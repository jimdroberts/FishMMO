using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using NUnit.Framework;

namespace FishMMO.UnitTests.AI
{
	/// <summary>A stopping spawner frees the slots it holds, all of them and nobody else's.</summary>
	public class SlotOwnersTests
	{
		[Test]
		public void AnyOrderOfChanges_LeavesEachOwnerItsOwnSlots()
		{
			const int Slots = 200, Owners = 40;
			var random = new Random(7);
			var owners = new SlotOwners(Slots);
			var expected = new int[Slots];
			Array.Fill(expected, -1);
			for (int step = 0; step < 20000; step++)
			{
				int slot = random.Next(Slots);
				if (random.Next(3) == 0)
				{
					owners.Remove(slot);
					expected[slot] = -1;
				}
				else
				{
					int owner = random.Next(Owners);
					owners.Add(owner, slot);
					expected[slot] = owner;
				}
			}
			for (int owner = 0; owner < Owners; owner++)
			{
				var held = new List<int>();
				for (int slot = owners.First(owner); slot >= 0; slot = owners.First(owner))
				{
					held.Add(slot);
					owners.Remove(slot);
				}
				CollectionAssert.AreEquivalent(Enumerable.Range(0, Slots).Where(s => expected[s] == owner), held, $"owner {owner}");
			}
		}

		[Test]
		public void AnOwnerNeverSeen_HasNothing()
		{
			var owners = new SlotOwners(4);
			Assert.AreEqual(-1, owners.First(0));
			Assert.AreEqual(-1, owners.First(1000));
			Assert.AreEqual(-1, owners.First(-1));
			owners.Add(-1, 2);
			owners.Remove(2);
			Assert.AreEqual(-1, owners.First(-1));
		}
	}
}
