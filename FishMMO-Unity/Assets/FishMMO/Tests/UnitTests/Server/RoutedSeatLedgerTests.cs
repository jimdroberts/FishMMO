using System.Collections.Generic;
using FishMMO.Server.Implementation.World.WorldServer;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the seats the world server holds for players on their way to a scene server: limits hold in a login rush, nobody
	/// is counted twice, and a player who never arrives gives the seat back.
	/// </summary>
	[TestFixture]
	public class RoutedSeatLedgerTests
	{
		private const long Scene = 371;
		private const long OtherScene = 372;
		private const long Server = 5;
		private const long OtherServer = 6;
		private const double Hold = 60.0;

		private static List<(long SceneServerID, long SceneID, long CharacterID, int Count)> Claims(
			params (long SceneServerID, long SceneID, long CharacterID, int Count)[] rows)
		{
			return new List<(long, long, long, int)>(rows);
		}

		[Test]
		public void ALoginRush_StopsAtTheLimitWhileTheServerStillReportsNobody()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims(), 0.0, Hold);

			int sent = 0;
			for (int player = 1; player <= 40; ++player)
			{
				if (seats.TryHold(player, "account" + player, Scene, Server, 0, 15, 1.0))
				{
					++sent;
				}
			}

			Assert.AreEqual(15, sent);
			Assert.AreEqual(15, seats.TakenOnServer(Server, 0));
			Assert.AreEqual(15, seats.TakenInScene(Scene, 0));
			Assert.AreEqual(0, seats.TakenOnServer(OtherServer, 0));
		}

		[Test]
		public void AnArrival_MovesFromHeldToClaimed_CountedOnceThroughout()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims((Server, Scene, 0, 4)), 0.0, Hold);
			seats.TryHold(1, "one", Scene, Server, 4, 200, 1.0);
			seats.TryHold(2, "two", Scene, Server, 4, 200, 1.0);
			Assert.AreEqual(6, seats.TakenInScene(Scene, 4));

			// One has arrived, the other has not.
			Assert.AreEqual(0, seats.Settle(Claims((Server, Scene, 0, 4), (Server, Scene, 1, 1)), 3.0, Hold));
			Assert.AreEqual(1, seats.Count);
			Assert.AreEqual(6, seats.TakenInScene(Scene, 4));
			CollectionAssert.AreEqual(new long[] { 2 }, seats.HeldCharacters());

			// The server's report catches up with the first.
			Assert.AreEqual(6, seats.TakenInScene(Scene, 5));
		}

		[Test]
		public void APlayerWhoNeverArrives_GivesTheSeatBackWhenTheHoldRunsOut()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims(), 0.0, Hold);
			seats.TryHold(1, "one", Scene, Server, 0, 200, 10.0);

			Assert.AreEqual(0, seats.Settle(Claims(), 69.0, Hold), "still held");
			Assert.AreEqual(1, seats.TakenInScene(Scene, 0));
			Assert.AreEqual(1, seats.Settle(Claims(), 70.0, Hold), "run out");
			Assert.AreEqual(0, seats.TakenInScene(Scene, 0));
			Assert.AreEqual(0, seats.TakenOnServer(Server, 0));
		}

		[Test]
		public void APlayerBackOnTheWorldServer_GivesTheSeatBackAtOnce()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims(), 0.0, Hold);
			seats.TryHold(1, "One", Scene, Server, 0, 200, 1.0);
			seats.ReleaseAccount("one");
			Assert.AreEqual(0, seats.Count);
			Assert.AreEqual(0, seats.TakenInScene(Scene, 0));
			seats.ReleaseAccount("nobody");
			seats.ReleaseAccount(null);
		}

		[Test]
		public void SentAgain_HoldsOneSeatInTheNewPlace()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims(), 0.0, Hold);
			seats.TryHold(1, "one", Scene, Server, 0, 200, 1.0);
			seats.TryHold(1, "one", OtherScene, OtherServer, 0, 200, 2.0);
			Assert.AreEqual(0, seats.TakenInScene(Scene, 0));
			Assert.AreEqual(1, seats.TakenInScene(OtherScene, 0));

			// Another character of the same account takes the first one's place.
			seats.TryHold(2, "one", Scene, Server, 0, 200, 3.0);
			Assert.AreEqual(1, seats.Count);
			Assert.AreEqual(0, seats.TakenOnServer(OtherServer, 0));
		}

		[Test]
		public void AClaimWhereThePlayerCameFrom_IsNotASecondSeat()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims(), 0.0, Hold);
			seats.TryHold(1, "one", Scene, Server, 0, 200, 1.0);
			seats.Settle(Claims((OtherServer, OtherScene, 1, 1)), 2.0, Hold);
			Assert.AreEqual(1, seats.Count, "it has not arrived");
			Assert.AreEqual(0, seats.TakenInScene(OtherScene, 0));
			Assert.AreEqual(1, seats.TakenInScene(Scene, 0));
		}

		[Test]
		public void APrivateInstance_CountsTowardsItsServerOnly()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims((Server, 0, 0, 3)), 0.0, Hold);
			seats.Hold(1, "one", 0, Server, 1.0);
			Assert.AreEqual(4, seats.TakenOnServer(Server, 3));
			Assert.AreEqual(0, seats.TakenInScene(0, 0));

			seats.Settle(Claims((Server, 0, 0, 3), (Server, 0, 1, 1)), 2.0, Hold);
			Assert.AreEqual(0, seats.Count, "arrived");
			Assert.AreEqual(4, seats.TakenOnServer(Server, 3));
		}

		[Test]
		public void WithoutTheClaims_TheHeldSeatsAreAddedToTheReport()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims((Server, Scene, 0, 10)), 0.0, Hold);
			seats.TryHold(1, "one", Scene, Server, 10, 12, 1.0);
			seats.ForgetClaims();
			Assert.AreEqual(11, seats.TakenInScene(Scene, 10));
			Assert.IsTrue(seats.TryHold(2, "two", Scene, Server, 10, 12, 2.0));
			Assert.IsFalse(seats.TryHold(3, "three", Scene, Server, 10, 12, 2.0));
		}

		[Test]
		public void ReturningToABody_IsNotRefusedByAFullServer()
		{
			var seats = new RoutedSeatLedger();
			seats.Settle(Claims((Server, Scene, 0, 15)), 0.0, Hold);
			Assert.IsFalse(seats.TryHold(1, "one", Scene, Server, 15, 15, 1.0));
			seats.Hold(1, "one", Scene, Server, 1.0);
			Assert.AreEqual(1, seats.Count);
		}
	}
}
