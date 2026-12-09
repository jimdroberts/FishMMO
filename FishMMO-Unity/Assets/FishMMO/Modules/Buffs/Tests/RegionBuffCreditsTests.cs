using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A region takes off, when a character leaves it, exactly the buffs its <see cref="ApplyRegionBuffAction"/> put on: none
	/// the character already had from elsewhere, none another region put on.
	/// </summary>
	public class RegionBuffCreditsTests
	{
		private GameObject firstHost;
		private GameObject secondHost;
		private Region first;
		private Region second;
		private readonly List<int> taken = new List<int>();

		[SetUp]
		public void SetUp()
		{
			RegionBuffCredits.Clear();
			firstHost = new GameObject("RegionBuffCredits_First");
			secondHost = new GameObject("RegionBuffCredits_Second");
			first = firstHost.AddComponent<Region>();
			second = secondHost.AddComponent<Region>();
		}

		[TearDown]
		public void TearDown()
		{
			RegionBuffCredits.Clear();
			Object.DestroyImmediate(firstHost);
			Object.DestroyImmediate(secondHost);
		}

		[Test]
		public void TheBuffActionRemovesOnExit_ByDefault()
		{
			Assert.IsTrue(new ApplyRegionBuffAction().RemoveOnExit);
		}

		[Test]
		public void ABuffTheCharacterDidNotHold_IsTheRegions()
		{
			Assert.IsTrue(RegionBuffCredits.CreditsApply(first, 10, 77, heldBefore: false));
		}

		[Test]
		public void ABuffAlreadyHeldFromElsewhere_IsNotTheRegions()
		{
			Assert.IsFalse(RegionBuffCredits.CreditsApply(first, 10, 77, heldBefore: true),
				"An ability or item gave it first: leaving the region must not strip it.");
		}

		[Test]
		public void ARestatementOnAStayTick_KeepsTheCredit()
		{
			RegionBuffCredits.Credit(first, 10, 77);
			Assert.IsTrue(RegionBuffCredits.CreditsApply(first, 10, 77, heldBefore: true), "Held because this region put it on.");
		}

		[Test]
		public void LeavingTakesTheCredits_AndForgetsThem()
		{
			RegionBuffCredits.Credit(first, 10, 77);
			RegionBuffCredits.Credit(first, 10, 78);
			RegionBuffCredits.Credit(first, 10, 77);

			Assert.IsTrue(RegionBuffCredits.Take(first, 10, taken));
			CollectionAssert.AreEqual(new[] { 77, 78 }, taken, "Each buff once.");
			Assert.IsFalse(RegionBuffCredits.Take(first, 10, taken), "Gone after the exit.");
			CollectionAssert.IsEmpty(taken);
		}

		[Test]
		public void CreditsAreKeptApart_ByRegionAndByCharacter()
		{
			RegionBuffCredits.Credit(first, 10, 77);
			RegionBuffCredits.Credit(second, 10, 88);
			RegionBuffCredits.Credit(first, 11, 99);

			Assert.IsTrue(RegionBuffCredits.Take(first, 10, taken));
			CollectionAssert.AreEqual(new[] { 77 }, taken, "Leaving the first region takes only its buff.");
			Assert.IsTrue(RegionBuffCredits.IsCredited(second, 10, 88), "The second region's buff stays.");
			Assert.IsTrue(RegionBuffCredits.IsCredited(first, 11, 99), "Another character's stays.");
		}

		[Test]
		public void ARegionGoingAway_ForgetsItsCredits()
		{
			RegionBuffCredits.Credit(first, 10, 77);
			RegionBuffCredits.Forget(first);

			Assert.IsFalse(RegionBuffCredits.IsCredited(first, 10, 77));
			Assert.AreEqual(0, RegionBuffCredits.CountFor(first, 10));
		}

		[Test]
		public void NoRegion_NoCredit()
		{
			Assert.IsFalse(RegionBuffCredits.CreditsApply(null, 10, 77, heldBefore: false));
			RegionBuffCredits.Credit(null, 10, 77);
			Assert.IsFalse(RegionBuffCredits.Take(null, 10, taken));
		}
	}
}
