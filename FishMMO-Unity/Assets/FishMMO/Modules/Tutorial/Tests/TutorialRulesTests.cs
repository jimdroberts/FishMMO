using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>What a player goes on with, is owed and is lent: the tutorial's decisions without a scene.</summary>
	[TestFixture]
	public class TutorialRulesTests
	{
		private TutorialTemplate tutorial;

		[SetUp]
		public void SetUp()
		{
			tutorial = ScriptableObject.CreateInstance<TutorialTemplate>();
			tutorial.Steps = new List<TutorialStep>
			{
				new TutorialStep { Id = "film", Goal = TutorialGoal.WatchFilm },
				new TutorialStep { Id = "sword", Goal = TutorialGoal.HaveItem, Checkpoint = true },
				new TutorialStep { Id = "choose", Goal = TutorialGoal.ChooseAbility },
				new TutorialStep { Id = "bar", Goal = TutorialGoal.AbilityOnBar, Brings = { "Straw" } },
				new TutorialStep { Id = "practise", Goal = TutorialGoal.Hit, Encounter = "Straw" },
				new TutorialStep { Id = "fight", Goal = TutorialGoal.Defeat, Encounter = "Scout", Brings = { "Scout" }, Checkpoint = true },
				new TutorialStep { Id = "leave", Goal = TutorialGoal.Leave },
			};
		}

		[TearDown]
		public void TearDown() => Object.DestroyImmediate(tutorial);

		private List<string> EnemiesAt(string step)
		{
			var enemies = new List<string>();
			TutorialRules.EnemiesAt(tutorial, tutorial.IndexOf(step), enemies);
			return enemies;
		}

		[Test]
		public void AnEnemyStandsThere_FromTheStepThatBringsIt_UntilItIsMet()
		{
			CollectionAssert.IsEmpty(EnemiesAt("choose"), "Nobody is there before the step that brings them.");
			CollectionAssert.AreEqual(new[] { "Straw" }, EnemiesAt("bar"));
			CollectionAssert.AreEqual(new[] { "Straw" }, EnemiesAt("practise"));
			CollectionAssert.AreEqual(new[] { "Scout" }, EnemiesAt("fight"), "The straw figure is no longer needed.");
			CollectionAssert.IsEmpty(EnemiesAt("leave"), "A beaten enemy does not come back for a player who returns.");
		}

		[TestCase("sword", false)]
		[TestCase("choose", true)]
		[TestCase("bar", true)]
		[TestCase("practise", true)]
		[TestCase("fight", false)]
		public void AnAbilityIsPicked_FromTheChoiceUntilItIsPractised(string step, bool may)
		{
			Assert.AreEqual(may, TutorialRules.MayChooseAt(tutorial, tutorial.IndexOf(step)));
		}

		[Test]
		public void ATutorialWithoutAChoice_OffersNone()
		{
			tutorial.Steps.RemoveAt(tutorial.IndexOf("choose"));
			Assert.IsFalse(TutorialRules.MayChooseAt(tutorial, 3));
		}

		[Test]
		public void LeavingEarly_OwesWhatWasNotHandedOut()
		{
			Assert.AreEqual(TutorialState.ChoiceOwed, TutorialRules.StateOnLeaving(TutorialGrants.None));
			Assert.AreEqual(TutorialState.ChoiceOwed, TutorialRules.StateOnLeaving(TutorialGrants.Weapon), "The sword without an ability.");
			Assert.AreEqual(TutorialState.Done, TutorialRules.StateOnLeaving(TutorialGrants.Weapon | TutorialGrants.Ability | TutorialGrants.Loot));
		}

		[Test]
		public void CoinsAreLentOnce_AndOnlyWhatIsMissing()
		{
			Assert.AreEqual(7L, TutorialRules.Loan(3, 10, TutorialGrants.None, TutorialGrants.PotionMoney));
			Assert.AreEqual(0L, TutorialRules.Loan(10, 10, TutorialGrants.None, TutorialGrants.PotionMoney), "Enough of their own.");
			Assert.AreEqual(0L, TutorialRules.Loan(0, 10, TutorialGrants.PotionMoney, TutorialGrants.PotionMoney), "Lent already.");
			Assert.AreEqual(10L, TutorialRules.Loan(0, 10, TutorialGrants.PotionMoney, TutorialGrants.EffectMoney), "Another thing to buy.");
		}

		[TestCase(0, 0)]
		[TestCase(1, 1)]
		[TestCase(4, 1)]
		[TestCase(5, 5)]
		[TestCase(99, 5)]
		[TestCase(-3, 0)]
		public void AReturningPlayer_GoesOnFromTheLastCheckpoint(int step, int from)
		{
			Assert.AreEqual(from, tutorial.CheckpointFor(step));
		}
	}
}
