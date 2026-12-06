using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The shared mount check list runs each player on the ticks its own countdown gave.</summary>
	public class PlayerMountChecksTests
	{
		/// <summary>The ticks the old per-player countdown checked on, for a player that joined after <paramref name="joined"/> ticks.</summary>
		private static List<int> Countdown(int joined, int until)
		{
			var ticks = new List<int>();
			int countdown = MountController.ServerStartGraceTicks;
			for (int tick = joined + 1; tick <= until; tick++)
			{
				if (--countdown > 0)
				{
					continue;
				}
				countdown = MountController.ServerCheckTicks;
				ticks.Add(tick);
			}
			return ticks;
		}

		[Test]
		public void EveryPlayer_IsCheckedOnItsCountdownsTicks()
		{
			const int until = 200;
			var list = new PlayerMountChecks();
			int now = 0;
			var checkedOn = new List<List<int>>();
			for (; now < 20; list.Tick())
			{
				var ticks = new List<int>();
				checkedOn.Add(ticks);
				list.Add(() => ticks.Add(now), MountController.ServerStartGraceTicks);
				now++;
			}
			while (now < until)
			{
				now++;
				list.Tick();
			}
			for (int joined = 0; joined < checkedOn.Count; joined++)
			{
				CollectionAssert.AreEqual(Countdown(joined, until), checkedOn[joined], $"Joined after {joined} ticks.");
			}
		}

		[Test]
		public void APlayerThatLeaves_IsNotChecked_AndTheOthersStillAre()
		{
			var list = new PlayerMountChecks();
			var runs = new int[3];
			var entries = new PlayerMountChecks.Entry[3];
			for (int i = 0; i < 3; i++)
			{
				int player = i;
				entries[i] = list.Add(() => runs[player]++, 1);
			}
			PlayerMountChecks.Leave(entries[0]);
			PlayerMountChecks.Leave(entries[0]);
			list.Tick();
			CollectionAssert.AreEqual(new[] { 0, 1, 1 }, runs);
		}

		[Test]
		public void APlayerThatLeavesInItsOwnCheck_LeavesTheOthersTheirs()
		{
			var list = new PlayerMountChecks();
			var runs = new int[3];
			var entries = new PlayerMountChecks.Entry[3];
			for (int i = 0; i < 3; i++)
			{
				int player = i;
				entries[i] = list.Add(() =>
				{
					runs[player]++;
					if (player == 1)
					{
						PlayerMountChecks.Leave(entries[1]);
					}
				}, 1);
			}
			for (int tick = 0; tick <= MountController.ServerCheckTicks; tick++)
			{
				list.Tick();
			}
			CollectionAssert.AreEqual(new[] { 2, 1, 2 }, runs);
		}
	}
}
