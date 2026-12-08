using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Which cast a refused hit is counted against (<see cref="HarmRule.BeginAttack"/>): the innermost hit under way on the
	/// same thread, the outer one again once that ends, and never one another thread is applying.
	/// </summary>
	[TestFixture]
	public class HarmAttackScopeTests
	{
		/// <summary>Refuses everything and keeps what it was told.</summary>
		private sealed class RefusingRelation : IHarmRelation
		{
			public readonly List<(long Attacker, long Defender, long Cast)> Refused = new List<(long, long, long)>();

			public int Order => int.MinValue;
			public HarmJudgement Judge(ICharacter attacker, ICharacter defender) => HarmJudgement.Refuse;
			public void OnAllowed(ICharacter attacker, ICharacter defender) { }

			public void OnRefusedAttack(ICharacter attacker, ICharacter defender, long castKey, IHarmRelation refusedBy)
			{
				lock (Refused)
				{
					Refused.Add((attacker.ID, defender.ID, castKey));
				}
			}
		}

		private RefusingRelation relation;
		private List<IHarmRelation> installed;

		[SetUp]
		public void SetUp()
		{
			// Only the recording relation: the shipped ones keep counts of their own.
			installed = new List<IHarmRelation>(HarmRule.Relations);
			foreach (IHarmRelation shipped in installed)
			{
				HarmRule.Uninstall(shipped.GetType());
			}
			relation = new RefusingRelation();
			HarmRule.Install(relation);
		}

		[TearDown]
		public void TearDown()
		{
			HarmRule.Uninstall(typeof(RefusingRelation));
			foreach (IHarmRelation shipped in installed)
			{
				HarmRule.Install(shipped);
			}
		}

		[Test]
		public void AReflectedHit_IsItsOwnCast_AndTheOuterCastIsBackAfterIt()
		{
			var caster = new StubCharacter { ID = 1 };
			var struck = new StubCharacter { ID = 2 };
			var bystander = new StubCharacter { ID = 3 };

			HarmRule.AttackScope outside = HarmRule.BeginAttack(100L, struck, splash: false);
			HarmRule.Allows(caster, struck);

			// The struck character's thorns: a hit back at the caster, with a third inside that one.
			HarmRule.AttackScope outer = HarmRule.BeginAttack(200L, caster, splash: false);
			HarmRule.Allows(struck, caster);
			HarmRule.AttackScope middle = HarmRule.BeginAttack(300L, bystander, splash: true);
			HarmRule.Allows(caster, bystander);
			HarmRule.EndAttack(middle);
			HarmRule.Allows(struck, caster);
			HarmRule.EndAttack(outer);

			// The rest of the first hit: its other effects still count for it, and only on the one it struck.
			HarmRule.Allows(caster, struck);
			HarmRule.Allows(caster, bystander);
			HarmRule.EndAttack(outside);
			HarmRule.Allows(caster, struck);

			CollectionAssert.AreEqual(new[] { (1L, 2L, 100L), (2L, 1L, 200L), (2L, 1L, 200L), (1L, 2L, 100L) }, relation.Refused);
		}

		[Test]
		public void TwoThreadsHits_AreCountedAgainstTheirOwnCasts()
		{
			const int rounds = 300;
			var barrier = new Barrier(2);
			var failures = new List<Exception>();

			void Fight(int side)
			{
				try
				{
					var caster = new StubCharacter { ID = side * 10 + 1 };
					var struck = new StubCharacter { ID = side * 10 + 2 };
					for (int i = 0; i < rounds; i++)
					{
						HarmRule.AttackScope previous = HarmRule.BeginAttack(side * 100000L + i, struck, splash: false);
						Meet(barrier);
						HarmRule.Allows(caster, struck);
						Meet(barrier);
						HarmRule.EndAttack(previous);
						Meet(barrier);
						// Nothing is under way on this thread, whatever the other one is doing.
						HarmRule.Allows(caster, struck);
					}
				}
				catch (Exception ex)
				{
					lock (failures)
					{
						failures.Add(ex);
					}
				}
			}

			var first = new Thread(() => Fight(1));
			var second = new Thread(() => Fight(2));
			first.Start();
			second.Start();
			first.Join();
			second.Join();

			CollectionAssert.IsEmpty(failures);
			for (int side = 1; side <= 2; side++)
			{
				var casts = new List<long>();
				foreach ((long attacker, long defender, long cast) in relation.Refused)
				{
					if (attacker == side * 10 + 1)
					{
						Assert.AreEqual(side * 10 + 2, defender);
						casts.Add(cast);
					}
				}
				LogAssert.AreEqual(rounds, casts.Count, $"side {side}: one refusal a cast");
				for (int i = 0; i < rounds; i++)
				{
					Assert.AreEqual(side * 100000L + i, casts[i]);
				}
			}
		}

		/// <summary>Waits for the other thread; a failure there must not hang the run.</summary>
		private static void Meet(Barrier barrier)
		{
			if (!barrier.SignalAndWait(10000))
			{
				throw new TimeoutException("The other thread stopped.");
			}
		}
	}
}
