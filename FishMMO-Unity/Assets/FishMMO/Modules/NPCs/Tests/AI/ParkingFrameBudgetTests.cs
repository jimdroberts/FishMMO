using System.IO;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using NUnit.Framework;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The per-frame allowance both parking hosts drain their wake and park queues through. Parks used to be limited by count
	/// alone, so a crowd leaving a town despawned sixteen NPCs (about a millisecond each) in one frame.
	/// </summary>
	[TestFixture]
	public class ParkingFrameBudgetTests
	{
		[Test]
		public void TheFirstItem_AlwaysRuns_HoweverLateTheFrame()
		{
			var budget = new FrameBudget(maxItems: 16, allowedTicks: 100, now: 0);
			Assert.IsTrue(budget.MayStart(now: 5000), "the queue must move every frame, even when one item is slower than the allowance");
		}

		[Test]
		public void AfterTheFirst_TheTimeAllowanceStopsTheFrame()
		{
			var budget = new FrameBudget(maxItems: 16, allowedTicks: 100, now: 0);
			budget.Spent();
			Assert.IsTrue(budget.MayStart(now: 99), "inside the allowance");
			Assert.IsFalse(budget.MayStart(now: 100), "the allowance is used up");
		}

		[Test]
		public void TheCount_StopsTheFrame_EvenWithTimeLeft()
		{
			var budget = new FrameBudget(maxItems: 2, allowedTicks: long.MaxValue, now: 0);
			budget.Spent();
			Assert.IsTrue(budget.MayStart(now: 1));
			budget.Spent();
			Assert.IsFalse(budget.MayStart(now: 1), "two items is the count");
		}

		[Test]
		public void ItemsWithNothingToDo_DoNotUseTheCount()
		{
			var budget = new FrameBudget(maxItems: 1, allowedTicks: 100, now: 0);
			// Stale queue entries (already woken, slot reused) are skipped without Spent: the frame still gets its real item.
			Assert.IsTrue(budget.MayStart(now: 500), "nothing done yet, so the first real item may still start");
		}

		[Test]
		public void TicksFor_ConvertsMilliseconds()
		{
			Assert.AreEqual(System.Diagnostics.Stopwatch.Frequency / 1000, FrameBudget.TicksFor(1f), 1);
			Assert.AreEqual(0, FrameBudget.TicksFor(0f));
		}

		[Test]
		public void BothHosts_HaveAParkTimeAllowance()
		{
			Assert.That(new SlotParkingHost(null).ParkBudgetMilliseconds, Is.GreaterThan(0f));
			StringAssert.Contains("parkBudget.MayStart", Source("Server/Spawner/Parking/SlotParkingHost.cs"));
			StringAssert.Contains("parkBudget.MayStart", Source("Server/SceneParking/SceneObjectParkingHost.cs"));
			StringAssert.Contains("ParkBudgetMilliseconds", Source("Server/SceneParking/SceneObjectParkingHost.cs"));
		}

		private static string Source(string relative) =>
			File.ReadAllText(Path.Combine("Assets/FishMMO/Modules/NPCs", relative));
	}
}
