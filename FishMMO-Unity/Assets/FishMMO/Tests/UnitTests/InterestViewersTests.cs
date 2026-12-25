using FishMMO.Core;
using FishMMO.Shared;
using Nucleus.Connections;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The rule that decides whether a player has an object (<see cref="ClassifiedDistanceInterestCondition"/>): range first,
	/// then the visibility budget, against its own last answer.
	/// </summary>
	[NucleusStandInSession]
	public class InterestViewersTests
	{
		private const float Show = 100f * 100f;
		private const float Hide = 110f * 110f;
		private const float Between = 105f * 105f;
		private const int ObjectId = 77;

		private static ObserverStreamingRegistry.ViewerLookup Unranked() => new ObserverStreamingRegistry.ViewerLookup();

		private static ObserverStreamingRegistry.ViewerLookup RankedAt(int rank, int budget)
		{
			var pairs = new ObserverStreamingRegistry.ViewerPairs { Ranked = true };
			int cell = VisibilityPairRules.ForRanking(pairs.Cells, ObjectId, pairs.Gen);
			pairs.Cells.At(cell).Flags = VisibilityPairRules.Ranked;
			pairs.Cells.At(cell).Rank = rank;
			pairs.Cells.At(cell).Budget = budget;
			return new ObserverStreamingRegistry.ViewerLookup { Pairs = pairs };
		}

		private static bool Shown(float distanceSqr, ObserverStreamingRegistry.ViewerLookup viewer, int? budgeted, bool wasShown) =>
			ClassifiedDistanceInterestCondition.IsShown(distanceSqr, Show, Hide, viewer, budgeted, wasShown);

		[Test]
		public void AnObjectComesInAtTheInnerEdge_AndGoesAtTheOuterOne()
		{
			var viewer = RankedAt(0, 40);
			Assert.IsTrue(Shown(Show, viewer, ObjectId, wasShown: false));
			Assert.IsFalse(Shown(Between, viewer, ObjectId, wasShown: false), "between the edges it is not let in");
			Assert.IsTrue(Shown(Between, viewer, ObjectId, wasShown: true), "but it is not taken away either");
			Assert.IsFalse(Shown(Hide + 1f, viewer, ObjectId, wasShown: true));
		}

		[Test]
		public void SomebodyWhoJustArrived_IsShownEverythingInRange()
		{
			Assert.IsTrue(Shown(Show, Unranked(), ObjectId, wasShown: false), "no ranking yet says nothing against the object");
			Assert.IsTrue(Shown(Between, Unranked(), ObjectId, wasShown: false));
			Assert.IsFalse(Shown(Hide + 1f, Unranked(), ObjectId, wasShown: false), "range still counts");
		}

		[Test]
		public void TheBudgetHasASay_OnlyInRange_AndOnlyForTheObjectsOwnSystem()
		{
			Assert.IsTrue(Shown(0f, RankedAt(3, 4), ObjectId, wasShown: false));
			Assert.IsFalse(Shown(0f, RankedAt(400, 4), ObjectId, wasShown: false), "ranked far outside the budget");
			Assert.IsTrue(Shown(0f, RankedAt(400, 4), null, wasShown: false), "an object's other systems answer by range alone");
			Assert.IsFalse(Shown(Hide + 1f, RankedAt(0, 4), ObjectId, wasShown: true), "the best rank does not reach past the range");
		}

		[Test]
		public void ARuleRemembersItsAnswer_ForEachConnection()
		{
			var shown = new ShownTo();
			foreach (int slot in new[] { 0, 1, 63, 64, 1999, 65535 })
			{
				Assert.IsFalse(shown[slot], $"nothing answered yet for {slot}");
				shown.Set(slot, true);
				Assert.IsTrue(shown[slot]);
			}
			shown.Set(64, false);
			Assert.IsFalse(shown[64]);
			Assert.IsTrue(shown[63], "the neighbour keeps its answer");
			Assert.IsTrue(shown[1999]);
			shown.Set(3000, false);
			Assert.IsFalse(shown[3000]);
		}

		[Test]
		public void ARecordIsReadAgain_ForANewTick_AndForAnotherConnection()
		{
			Connection first = NucleusStandIns.Peer(1);
			Connection second = NucleusStandIns.Peer(2);
			var server = NucleusStandIns.IdleCoreManager();
			Assert.AreNotEqual(InterestViewers.SlotOf(first), InterestViewers.SlotOf(second));

			ref InterestViewers.Viewer viewer = ref InterestViewers.Of(server, first, 5);
			Assert.AreSame(first, viewer.Connection);
			Assert.IsFalse(viewer.Found, "it controls nothing");
			viewer.Found = true;
			Assert.IsTrue(InterestViewers.Of(server, first, 5).Found, "one tick, one read");
			Assert.IsFalse(InterestViewers.Of(server, first, 6).Found);
			Assert.AreSame(second, InterestViewers.Of(server, second, 6).Connection);
			server.Deinitialize();
		}
	}
}
