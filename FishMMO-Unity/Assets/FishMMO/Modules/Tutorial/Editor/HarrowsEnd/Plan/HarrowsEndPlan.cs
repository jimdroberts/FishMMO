using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>A place of the tutorial: feet on the ground, and the way somebody there looks.</summary>
	internal struct Spot
	{
		public string Id;
		public Vector3 At;

		/// <summary>Degrees from north (+z) over east (+x).</summary>
		public float Yaw;
		public float Radius;

		public Spot(string id, Vector3 at, float yaw, float radius)
		{
			Id = id;
			At = at;
			Yaw = yaw;
			Radius = radius;
		}
	}

	/// <summary>A camera's place and what it looks at.</summary>
	internal struct Shot
	{
		public Vector3 Eye, At;

		public Shot(Vector3 eye, Vector3 at)
		{
			Eye = eye;
			At = at;
		}
	}

	/// <summary>Where everything of the tutorial happens at Harrow's End.</summary>
	internal static class HarrowsEndPlan
	{
		/// <summary>The scene's name, and the name of the place a new character is set down at.</summary>
		public const string SceneName = "Harrow's End", StartName = "Tutorial Start";

		public static readonly List<Spot> Markers = new List<Spot>();
		public static readonly List<Spot> Ledges = new List<Spot>();
		public static readonly List<Vector3> Way = new List<Vector3>();
		public static readonly List<Shot> Opening = new List<Shot>();
		public static readonly List<Shot> Leaving = new List<Shot>();

		/// <summary>Where the ferry ends its crossing, and where somebody stands on it, from its middle.</summary>
		public static readonly Vector3 FerryTo = new Vector3(141f, HarrowsEndLand.Water, 0f), Seat = new Vector3(-1.6f, 0.56f, 0f);

		/// <summary>How far a fall may go before it counts: less than from any ridge to the lane, more than any jump goes.</summary>
		public const float FallMetres = 2.5f;

		private const float East = 90f, West = 270f;

		static HarrowsEndPlan()
		{
			Vector3 Deck(float x) => new Vector3(x, HarrowsEndVillage.Ground(Middle(x), 0f) + HarrowsEndVillage.DeckHigh, 0f);
			Vector3 On(float x, float z, float up = 0f) => new Vector3(x, HarrowsEndVillage.Ground(x, z) + up, z);
			float floor = HarrowsEndVillage.Ground((HarrowsEndVillage.ChapelFrom + HarrowsEndVillage.ChapelTo) * 0.5f, 0f) + 0.4f;
			Vector2[] decks = HarrowsEndVillage.Decks;

			Markers.Add(new Spot("Start", Deck(-116f), East, 3f));
			Markers.Add(new Spot("RunEnd", Deck(-104.4f), East, 2.5f));
			Markers.Add(new Spot("AfterShortGaps", Deck(-72f), East, 3f));
			Markers.Add(new Spot("AfterWideGaps", Deck(-41.5f), East, 3f));
			Markers.Add(new Spot("Chapel", new Vector3(-14f, floor, 0f), East, 3.5f));
			Markers.Add(new Spot("Sword", On(0.9f, -4.3f), 135f, 2.5f));
			Markers.Add(new Spot("Dummy", On(7.6f, -2.8f), West, 3f));
			Markers.Add(new Spot("Banners", On(4.5f, 4.6f), 0f, 3.5f));
			Markers.Add(new Spot("Fold", On(17.8f, 0f), East, 2.5f));
			Markers.Add(new Spot("Scout1", On(26.4f, -3.2f), 115f, 2f));
			Markers.Add(new Spot("Scout2", On(41.6f, 0.8f), 280f, 2f));
			Markers.Add(new Spot("Camp", On(60f, -1f), East, 4f));
			Markers.Add(new Spot("Merchant", On(62.6f, 6.6f), 205f, 4f));
			Markers.Add(new Spot("Crafter", On(62.3f, -5.2f), 330f, 4f));
			Markers.Add(new Spot("Dummy2", On(55.8f, -4.2f), 60f, 3f));
			Markers.Add(new Spot("Bindstone", On(55.6f, 4.6f), 315f, 3f));
			Markers.Add(new Spot("Ferry", new Vector3(97.4f, HarrowsEndVillage.PierHigh, 0f), East, 2.5f));

			// Where a fallen player starts again: a run-up away from the next gap.
			for (int i = 0; i < decks.Length; i++) Ledges.Add(new Spot("Roof " + (i + 1), Deck(i == 0 ? -112f : decks[i].x + (decks[i].y - decks[i].x) * 0.3f), East, i == 0 ? 10f : (decks[i].y - decks[i].x) * 0.3f + 1f));
			float shed = HarrowsEndVillage.Ground(-31f, 0f) + HarrowsEndVillage.ShedHigh;
			Ledges.Add(new Spot("Shed", new Vector3((HarrowsEndVillage.ShedFrom + HarrowsEndVillage.ShedTo) * 0.5f, shed, 0f), East, 2.6f));
			Ledges.Add(new Spot("Cart", On(HarrowsEndVillage.CartAt - 0.1f, 0f, HarrowsEndVillage.CartHigh), East, 2.2f));

			Way.Add(Deck(-116f));
			for (int i = 0; i < decks.Length; i++)
			{
				if (i > 0) Way.Add(Deck(decks[i].x + 0.4f));
				Way.Add(Deck(decks[i].y - 0.4f));
			}
			Way.Add(new Vector3(HarrowsEndVillage.ShedFrom + 0.6f, shed, 0f));
			Way.Add(new Vector3(HarrowsEndVillage.ShedTo - 0.4f, shed, 0f));
			Way.Add(On(HarrowsEndVillage.CartAt, 0f, HarrowsEndVillage.CartHigh));
			Way.Add(On(-22.4f, 0f));
			Way.Add(On(-19.6f, 0f));
			Way.Add(new Vector3(-16.6f, floor, 0f));
			Way.Add(new Vector3(-5.4f, floor, 0f));
			Way.Add(On(-2f, 0f));
			foreach (float x in new[] { 5f, 12.6f, 18f, 21f }) Way.Add(On(x, 0f));
			Way.Add(On(33f, -1.2f));
			Way.Add(On(44.6f, 0f));
			Way.Add(On(50.6f, 0f));
			Way.Add(On(58f, -1f));
			Way.Add(On(68.6f, 0f));
			Way.Add(On(78f, 0f));
			Way.Add(On(85.4f, 0f));
			Way.Add(new Vector3(87.4f, HarrowsEndVillage.PierHigh, 0f));
			Way.Add(new Vector3(97.4f, HarrowsEndVillage.PierHigh, 0f));

			Vector2 mill = HarrowsEndVillage.MillAt;
			Opening.Add(new Shot(On(-66f, 62f, 1.6f), On(-20f, 10f, 5f)));
			Opening.Add(new Shot(On(-96f, 46f, 7f), On(-104f, 0f, 7f)));
			Opening.Add(new Shot(On(-186f, 13f, 4.5f), On(-150f, -4f, 2f)));
			Opening.Add(new Shot(On(-176f, -6f, 7f), On(mill.x, mill.y, 13f)));
			Opening.Add(new Shot(On(-138f, -4f, 19f), On(-104f, 0f, 4f)));
			Opening.Add(new Shot(On(-96f, 6f, 15f), On(-120f, 0f, 8f)));
			Opening.Add(new Shot(On(-111f, 3.4f, 10.4f), On(-120f, 0f, 8.2f)));
			Opening.Add(new Shot(Deck(-116f) + new Vector3(-3.4f, 2.3f, 0f), Deck(-116f) + new Vector3(6f, 0.7f, 0f)));

			Leaving.Add(new Shot(new Vector3(95.5f, 4.6f, 3.4f), new Vector3(106f, 1.6f, 0f)));
			Leaving.Add(new Shot(new Vector3(124f, 5f, 11f), new Vector3(112f, 2f, 0f)));
			Leaving.Add(new Shot(new Vector3(141f, 6f, 7f), new Vector3(60f, 9f, -4f)));
			Leaving.Add(new Shot(new Vector3(131f, 5.4f, -3f), new Vector3(200f, 24f, 14f)));

			float Middle(float x)
			{
				foreach (Vector2 deck in decks) if (x >= deck.x - 0.1f && x <= deck.y + 0.1f) return deck.x <= -121f ? -111.5f : (deck.x + deck.y) * 0.5f;
				throw new ArgumentException($"There is no roof at {x} m.");
			}
		}
	}
}
