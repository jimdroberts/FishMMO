using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>Where everything of the tutorial happens at the Black Quarry.</summary>
	internal static class BlackQuarryPlan
	{
		/// <summary>The scene's name, and the name of the place a new character is set down at.</summary>
		public const string SceneName = "The Black Quarry", StartName = "Tutorial Start";

		public static readonly List<Spot> Markers = new List<Spot>();
		public static readonly List<Spot> Ledges = new List<Spot>();
		public static readonly List<Vector3> Way = new List<Vector3>();
		public static readonly List<Shot> Opening = new List<Shot>();
		public static readonly List<Shot> Leaving = new List<Shot>();

		/// <summary>Where the longship ends its crossing, and where somebody stands on it, from its middle.</summary>
		public static readonly Vector3 ShipTo = new Vector3(146f, BlackQuarryLand.Water, 4.05f), Seat = new Vector3(-3.6f, 0.1f, 0f);

		/// <summary>How far a fall may go before it counts: less than from any pillar to the lava, more than any jump goes.</summary>
		public const float FallMetres = 2.5f;

		private const float East = 90f, West = 270f;

		static BlackQuarryPlan()
		{
			Vector3 Deck(float x) => new Vector3(x, BlackQuarrySite.DeckAt(x), 0f);
			Vector3 On(float x, float z, float up = 0f) => new Vector3(x, BlackQuarrySite.Ground(x, z) + up, z);
			Vector2[] decks = BlackQuarrySite.Decks;

			Markers.Add(new Spot("Start", Deck(-116f), East, 3f));
			Markers.Add(new Spot("RunEnd", Deck(-104.4f), East, 2.5f));
			Markers.Add(new Spot("AfterShortGaps", Deck(-72f), East, 3f));
			Markers.Add(new Spot("AfterWideGaps", Deck(-41.5f), East, 3f));
			Markers.Add(new Spot("Chapel", On(-14f, 0f), East, 3.5f));
			Markers.Add(new Spot("Sword", On(0.9f, -4.3f), 135f, 2.5f));
			Markers.Add(new Spot("Dummy", On(7.6f, -2.8f), West, 3f));
			Markers.Add(new Spot("Banners", On(3f, 3f), 0f, 3.5f));
			Markers.Add(new Spot("Fold", On(17.8f, 0f), East, 2.5f));
			Markers.Add(new Spot("Scout1", On(26.4f, -3.2f), 115f, 2f));
			Markers.Add(new Spot("Scout2", On(41.6f, 0.8f), 280f, 2f));
			Markers.Add(new Spot("Camp", On(60f, -1f), East, 4f));
			Markers.Add(new Spot("Merchant", On(62.6f, 6.6f), 205f, 4f));
			Markers.Add(new Spot("Crafter", On(62.3f, -5.2f), 330f, 4f));
			Markers.Add(new Spot("Dummy2", On(55.8f, -4.2f), 60f, 3f));
			Markers.Add(new Spot("Bindstone", On(55.6f, 4.6f), 315f, 3f));
			Markers.Add(new Spot("Ferry", new Vector3(97.4f, BlackQuarrySite.PierHigh, 0f), East, 2.5f));

			// Where a fallen player starts again: a run-up away from the next gap.
			for (int i = 0; i < decks.Length; i++) Ledges.Add(new Spot("Pillar " + (i + 1), Deck(i == 0 ? -112f : decks[i].x + (decks[i].y - decks[i].x) * 0.3f), East, i == 0 ? 10f : (decks[i].y - decks[i].x) * 0.3f + 1f));
			Ledges.Add(new Spot("First Step", new Vector3(BlackQuarrySite.FirstStep, BlackQuarrySite.FirstHigh, 0f), East, 2.6f));
			Ledges.Add(new Spot("Second Step", new Vector3(BlackQuarrySite.SecondStep, BlackQuarrySite.SecondHigh, 0f), East, 2.2f));

			Way.Add(Deck(-116f));
			for (int i = 0; i < decks.Length; i++)
			{
				if (i > 0) Way.Add(Deck(decks[i].x + 0.4f));
				Way.Add(Deck(decks[i].y - 0.4f));
			}
			Way.Add(new Vector3(BlackQuarrySite.FirstStep - 1.4f, BlackQuarrySite.FirstHigh, 0f));
			Way.Add(new Vector3(BlackQuarrySite.FirstStep + 1.6f, BlackQuarrySite.FirstHigh, 0f));
			Way.Add(new Vector3(BlackQuarrySite.SecondStep, BlackQuarrySite.SecondHigh, 0f));
			foreach (float x in new[] { -22.4f, -19.6f, -14f, -5f, 5f, 12.6f, 18f, 21f }) Way.Add(On(x, 0f));
			Way.Add(On(33f, -1.2f));
			Way.Add(On(44.6f, 0f));
			Way.Add(On(50.6f, 0f));
			Way.Add(On(58f, -1f));
			foreach (float x in new[] { 68.6f, 78f, 85.4f }) Way.Add(On(x, 0f));
			Way.Add(new Vector3(87.4f, BlackQuarrySite.PierHigh, 0f));
			Way.Add(new Vector3(97.4f, BlackQuarrySite.PierHigh, 0f));

			// Out of the crater, down the mountain with the lava, over the pit to the chain that breaks.
			float x0 = BlackQuarryLand.PeakX, z0 = BlackQuarryLand.PeakZ;
			Opening.Add(new Shot(new Vector3(x0 + 11f, BlackQuarryLand.PeakHigh + 2.5f, z0 - 9f), new Vector3(x0 - 1f, BlackQuarryLand.CraterLava, z0 + 2f)));
			Opening.Add(new Shot(new Vector3(x0 + 3f, BlackQuarryLand.PeakHigh + 12f, z0 - 27f), new Vector3(x0 - 16f, 62f, z0 - 84f)));
			Opening.Add(new Shot(new Vector3(-64f, 104f, 104f), new Vector3(-80f, 14f, 10f)));
			Opening.Add(new Shot(new Vector3(-88f, 58f, 64f), new Vector3(-92f, 6f, 0f)));
			Opening.Add(new Shot(new Vector3(-96f, 27f, 20f), new Vector3(-116f, 13f, 0f)));
			Opening.Add(new Shot(new Vector3(-106f, 18.4f, 7f), new Vector3(-118f, 14.6f, 0f)));
			Opening.Add(new Shot(new Vector3(-114.4f, 16f, 2.6f), new Vector3(-118.4f, 14.8f, 0f)));
			Opening.Add(new Shot(Deck(-116f) + new Vector3(-3.4f, 2.3f, 0f), Deck(-116f) + new Vector3(6f, 0.7f, 0f)));

			Leaving.Add(new Shot(new Vector3(94f, 4.6f, -3.2f), new Vector3(106f, 1.6f, 4f)));
			Leaving.Add(new Shot(new Vector3(124f, 4.6f, -9f), new Vector3(112f, 3f, 5f)));
			Leaving.Add(new Shot(new Vector3(156f, 4.4f, -8f), new Vector3(90f, 27f, 52f)));
			Leaving.Add(new Shot(new Vector3(133f, 5.2f, 1f), new Vector3(200f, 9f, 6f)));
		}
	}
}
