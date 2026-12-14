using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementCommandText"/>: town and race names matched, split and checked the way the town commands read
	/// them.
	/// </summary>
	[TestFixture]
	public class SettlementCommandTextTests
	{
		private static readonly string[] Towns = { "Ashford", "Ash Hollow", "Iron Hill", "Newbridge", "Stonebridge" };
		private static readonly string[] Races = { "Elf", "Wood Elf", "Human", "Hill Dwarf", "Orc" };

		private static SettlementCommandText.NameMatch Match(string[] names, string typed, out List<string> found)
		{
			found = new List<string>();
			return SettlementCommandText.MatchName(names, n => n, typed, found);
		}

		private static bool Unique(string[] names, string typed) => Match(names, typed, out _) == SettlementCommandText.NameMatch.Unique;

		[Test]
		public void AnExactNameWinsOverLongerOnes()
		{
			Assert.AreEqual(SettlementCommandText.NameMatch.Unique, Match(Races, "elf", out List<string> found));
			Assert.AreEqual("Elf", found[0]);
		}

		[Test]
		public void TheStartOfANameOrOfALaterWordMatches()
		{
			Assert.AreEqual(SettlementCommandText.NameMatch.Unique, Match(Towns, "iron", out List<string> found));
			Assert.AreEqual("Iron Hill", found[0]);
			Assert.AreEqual(SettlementCommandText.NameMatch.Unique, Match(Towns, "  \"hollow\" ", out found));
			Assert.AreEqual("Ash Hollow", found[0]);
		}

		[Test]
		public void SeveralAtTheDecidingTierAreAmbiguous()
		{
			Assert.AreEqual(SettlementCommandText.NameMatch.Ambiguous, Match(Towns, "ash", out List<string> found));
			CollectionAssert.AreEquivalent(new[] { "Ashford", "Ash Hollow" }, found);
			Assert.AreEqual(SettlementCommandText.NameMatch.None, Match(Towns, "bridge", out _), "the middle of a word matches nothing");
			Assert.AreEqual(SettlementCommandText.NameMatch.None, Match(Towns, "", out _));
		}

		[Test]
		public void ATownAndARaceSplitWhereBothSidesNameOne()
		{
			Assert.IsTrue(SettlementCommandText.SplitTwoNames("iron hill wood elf", t => Unique(Towns, t), t => Unique(Races, t), out string town, out string race));
			Assert.AreEqual("iron hill", town);
			Assert.AreEqual("wood elf", race);
		}

		[Test]
		public void ACommaOrQuotesMarkTheSplit()
		{
			Assert.IsTrue(SettlementCommandText.SplitTwoNames("ash hollow, hill dwarf", t => false, t => false, out string town, out string race));
			Assert.AreEqual("ash hollow", town);
			Assert.AreEqual("hill dwarf", race);

			Assert.IsTrue(SettlementCommandText.SplitTwoNames("\"Iron Hill\" orc", t => false, t => false, out town, out race));
			Assert.AreEqual("Iron Hill", town);
			Assert.AreEqual("orc", race);
		}

		[Test]
		public void TwoWaysToSplitIsRefused()
		{
			// "a b c" where both "a"/"b c" and "a b"/"c" name one thing each.
			Func<string, bool> any = t => true;
			Assert.IsFalse(SettlementCommandText.SplitTwoNames("a b c", any, any, out _, out _));
		}

		[Test]
		public void NoSplitFallsBackToTheFirstWord()
		{
			Assert.IsTrue(SettlementCommandText.SplitTwoNames("atlantis merfolk", t => false, t => false, out string town, out string race));
			Assert.AreEqual("atlantis", town);
			Assert.AreEqual("merfolk", race);
		}

		[Test]
		public void ARenameTakesTheLongestLeadingTown()
		{
			Assert.IsTrue(SettlementCommandText.SplitLeadingName("iron hill Iron Keep", t => Unique(Towns, t), out string town, out string rest));
			Assert.AreEqual("iron hill", town);
			Assert.AreEqual("Iron Keep", rest);

			Assert.IsTrue(SettlementCommandText.SplitLeadingName("Ash Hollow, Greyhollow", t => false, out town, out rest));
			Assert.AreEqual("Ash Hollow", town);
			Assert.AreEqual("Greyhollow", rest);

			Assert.IsFalse(SettlementCommandText.SplitLeadingName("atlantis Deep", t => Unique(Towns, t), out _, out _));
		}

		[TestCase("here", true)]
		[TestCase(" HERE ", true)]
		[TestCase("hereford", false)]
		[TestCase("", false)]
		public void HereIsTheWordForWhereYouStand(string text, bool expected)
		{
			Assert.AreEqual(expected, SettlementCommandText.IsHere(text));
		}

		[TestCase("grukmar", "Grukmar")]
		[TestCase("  new   ash-ford ", "New Ash-ford")]
		[TestCase("o'brien's rest", "O'brien's Rest")]
		public void ANewNameIsCleaned(string typed, string expected)
		{
			Assert.IsTrue(SettlementCommandText.TryCleanNewName(typed, out string name, out string error), error);
			Assert.AreEqual(expected, name);
		}

		[TestCase("")]
		[TestCase("x")]
		[TestCase("1st Town")]
		[TestCase("Town <b>")]
		[TestCase("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
		public void ABadNameIsRefused(string typed)
		{
			Assert.IsFalse(SettlementCommandText.TryCleanNewName(typed, out _, out string error));
			Assert.IsFalse(string.IsNullOrEmpty(error));
		}
	}
}
