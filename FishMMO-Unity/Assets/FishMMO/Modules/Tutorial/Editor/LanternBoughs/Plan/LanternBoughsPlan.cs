using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>A solid box or post nobody sees: what the drawn boughs, walls and trunks stop a body with.</summary>
	internal struct BoughSolid
	{
		public string Name;
		public Vector3 Centre, Size;

		/// <summary>Degrees about the upright.</summary>
		public float Yaw;

		/// <summary>Stops bodies alone, not sight or spells.</summary>
		public bool Guard;

		/// <summary>Round: <see cref="Size"/>.x across, .y high.</summary>
		public bool Post;
	}

	/// <summary>Where everything of the tutorial happens in the Lantern Boughs.</summary>
	/// <remarks>
	/// The jumps are Harrow's End's: the same run-ups, widths and drops, so that every race learns the same thing and one
	/// check, one bot and one set of steps fits all.
	/// </remarks>
	internal static class LanternBoughsPlan
	{
		/// <summary>The scene's name, and the name of the place a new character is set down at.</summary>
		public const string SceneName = "The Lantern Boughs", StartName = "Tutorial Start";

		public const float Up = LanternBoughsLand.Up;

		/// <summary>Half as wide as a bough's level top, and how far a fall may go before it counts.</summary>
		public const float DeckHalf = 1.9f, FallMetres = 2.5f;

		/// <summary>The boughs and bridges of the run from west to east: where each begins and ends along the way, and how high its top is.</summary>
		public static readonly Vector2[] Decks =
		{
			new Vector2(-121f, -103f), new Vector2(-100.5f, -89.5f), new Vector2(-87f, -78f), new Vector2(-75.5f, -64.5f), new Vector2(-60f, -49f), new Vector2(-44.5f, -35.5f),
		};
		public static readonly float[] DeckHigh = { Up + 14.7f, Up + 14.3f, Up + 13.9f, Up + 13.5f, Up + 13.0f, Up + 12.5f };

		/// <summary>The two knuckles of root that lead down to the hill.</summary>
		public const float UpperFrom = -33.2f, UpperTo = -29.2f, UpperHigh = Up + 9.6f, LowerAt = -26.3f, LowerHalf = 1.5f, LowerHigh = Up + 7.2f;

		/// <summary>The glade, the hollow, the root hall and the moon gate.</summary>
		public const float GladeFrom = -18f, GladeTo = 13f, GladeHalf = 9.4f, HollowFrom = 19f, HollowTo = 45f, HollowHalf = 9f, HallAt = 60f, HallHalf = 9.6f, HallWall = 2.2f, GateAt = 104.7f, GateHigh = Up + 1.3f, WayEnd = 100.6f, PathHalf = 3.6f;

		/// <summary>Half as wide as the hall's two doors, and how high they are.</summary>
		public const float DoorHalf = 2.3f, DoorHigh = 4.6f;

		/// <summary>Where the nine seeds hang: the first, the step to the next, and how high over the ground.</summary>
		public const float SeedsFrom = 0.5f, SeedStep = 1f, SeedsZ = 8.1f, SeedsUp = 2.15f;

		public static readonly List<Spot> Markers = new List<Spot>();
		public static readonly List<Spot> Ledges = new List<Spot>();
		public static readonly List<Vector3> Way = new List<Vector3>();
		public static readonly List<Shot> Opening = new List<Shot>();
		public static readonly List<Shot> Leaving = new List<Shot>();
		public static readonly List<BoughSolid> Solids = new List<BoughSolid>();

		/// <summary>Where the leaf that carries a leaver floats, where it ends in the light, and where somebody stands on it.</summary>
		public static readonly Vector3 LeafAt = new Vector3(97.7f, GateHigh - 0.04f, 0f), LeafTo = new Vector3(GateAt + 0.5f, GateHigh + 1.75f, 0f), Seat = new Vector3(0f, 0.12f, 0f);

		private const float East = 90f, West = 270f;

		public static float Ground(float x, float z) => LanternBoughsLand.Height(x, z);

		public static Vector3 On(float x, float z, float up = 0f) => new Vector3(x, Ground(x, z) + up, z);

		static LanternBoughsPlan()
		{
			Vector3 Deck(int i, float x) => new Vector3(x, DeckHigh[i], 0f);

			Markers.Add(new Spot("Start", Deck(0, -116f), East, 3f));
			Markers.Add(new Spot("RunEnd", Deck(0, -104.4f), East, 2.5f));
			Markers.Add(new Spot("AfterShortGaps", Deck(3, -72f), East, 3f));
			Markers.Add(new Spot("AfterWideGaps", Deck(5, -41.5f), East, 3f));
			Markers.Add(new Spot("Chapel", On(-14f, 0f), East, 3.5f));
			Markers.Add(new Spot("Sword", On(0.9f, -4.3f), 135f, 2.5f));
			Markers.Add(new Spot("Dummy", On(7.6f, -2.8f), West, 3f));
			Markers.Add(new Spot("Banners", On(4.5f, 4.6f), 0f, 3.5f));
			Markers.Add(new Spot("Fold", On(17.8f, 0f), East, 2.5f));
			Markers.Add(new Spot("Scout1", On(26.4f, -3.2f), 115f, 2f));
			Markers.Add(new Spot("Scout2", On(41.6f, 0.8f), 280f, 2f));
			Markers.Add(new Spot("Camp", On(60f, -1f), East, 4f));
			Markers.Add(new Spot("Merchant", On(62.6f, 6.2f), 205f, 4f));
			Markers.Add(new Spot("Crafter", On(62.3f, -5.2f), 330f, 4f));
			Markers.Add(new Spot("Dummy2", On(55.8f, -4.2f), 60f, 3f));
			Markers.Add(new Spot("Bindstone", On(55.6f, 4.6f), 315f, 3f));
			Markers.Add(new Spot("Ferry", new Vector3(97.4f, GateHigh, 0f), East, 2.5f));

			// Where a fallen player starts again: a run-up away from the next gap.
			for (int i = 0; i < Decks.Length; i++) Ledges.Add(new Spot("Bough " + (i + 1), Deck(i, i == 0 ? -112f : Decks[i].x + (Decks[i].y - Decks[i].x) * 0.3f), East, i == 0 ? 10f : (Decks[i].y - Decks[i].x) * 0.3f + 1f));
			Ledges.Add(new Spot("Upper Root", new Vector3((UpperFrom + UpperTo) * 0.5f, UpperHigh, 0f), East, 2.6f));
			Ledges.Add(new Spot("Lower Root", new Vector3(LowerAt - 0.1f, LowerHigh, 0f), East, 2.2f));

			Way.Add(Deck(0, -116f));
			for (int i = 0; i < Decks.Length; i++)
			{
				if (i > 0) Way.Add(Deck(i, Decks[i].x + 0.4f));
				Way.Add(Deck(i, Decks[i].y - 0.4f));
			}
			Way.Add(new Vector3(UpperFrom + 0.6f, UpperHigh, 0f));
			Way.Add(new Vector3(UpperTo - 0.4f, UpperHigh, 0f));
			Way.Add(new Vector3(LowerAt, LowerHigh, 0f));
			foreach (float x in new[] { -22.4f, -16.6f, -5.4f, 5f, 12.6f, 18f, 21f }) Way.Add(On(x, 0f));
			Way.Add(On(33f, -1.2f));
			Way.Add(On(44.6f, 0f));
			Way.Add(On(50.6f, 0f));
			Way.Add(On(58f, -1f));
			foreach (float x in new[] { 68.6f, 78f, 85.4f, 97.4f }) Way.Add(On(x, 0f));

			Solid();
			Films();
		}

		// ── What stops a body ──

		private static void Box(string name, Vector3 centre, Vector3 size, float yaw = 0f, bool guard = false) => Solids.Add(new BoughSolid { Name = name, Centre = centre, Size = size, Yaw = yaw, Guard = guard });

		/// <summary>An upright post: a trunk.</summary>
		public static void Post(string name, float x, float z, float radius, float low, float high) =>
			Solids.Add(new BoughSolid { Name = name, Centre = new Vector3(x, (low + high) * 0.5f, z), Size = new Vector3(radius * 2f, high - low, radius * 2f), Post = true });

		/// <summary>A wall nobody sees, higher than anybody jumps.</summary>
		private static void Guard(string name, float x0, float z0, float x1, float z1, float high = 6f)
		{
			float dx = x1 - x0, dz = z1 - z0, length = (float)Math.Sqrt(dx * dx + dz * dz), low = Math.Min(Ground(x0, z0), Ground(x1, z1)) - 1.5f, top = Math.Max(Ground(x0, z0), Ground(x1, z1)) + high;
			Box(name, new Vector3((x0 + x1) * 0.5f, (low + top) * 0.5f, (z0 + z1) * 0.5f), new Vector3(length + 0.4f, top - low, 0.4f), (float)(-Math.Atan2(dz, dx) * 180.0 / Math.PI), true);
		}

		private static void Solid()
		{
			for (int i = 0; i < Decks.Length; i++) Box("Solid Bough " + (i + 1), new Vector3((Decks[i].x + Decks[i].y) * 0.5f, DeckHigh[i] - 0.4f, 0f), new Vector3(Decks[i].y - Decks[i].x, 0.8f, DeckHalf * 2f));
			Box("Solid Upper Root", new Vector3((UpperFrom + UpperTo) * 0.5f, UpperHigh - 2.5f, 0f), new Vector3(UpperTo - UpperFrom, 5f, 4.4f));
			Box("Solid Lower Root", new Vector3(LowerAt, LowerHigh - 1.5f, 0f), new Vector3(LowerHalf * 2f, 3f, 4f));

			// Both sides of the way down from the boughs, then the glade.
			for (int side = -1; side <= 1; side += 2)
			{
				Guard("Guard Descent", UpperFrom - 1f, side * 3.4f, -24f, side * 4.2f, 9f);
				Guard("Guard Threshold", -24f, side * 4.2f, GladeFrom, side * 5.2f);
				Guard("Guard Glade Corner", GladeFrom, side * 5.2f, GladeFrom + 5f, side * GladeHalf);
				Guard("Guard Glade", GladeFrom + 5f, side * GladeHalf, GladeTo - 3f, side * GladeHalf);
				Guard("Guard Glade End", GladeTo - 3f, side * GladeHalf, GladeTo + 1.5f, side * 2.9f);
				Guard("Guard Gate", GladeTo + 1.5f, side * 2.9f, HollowFrom + 0.5f, side * 2.9f);
				Guard("Guard Hollow West", HollowFrom + 0.5f, side * 2.9f, HollowFrom + 3f, side * HollowHalf);
				Guard("Guard Hollow", HollowFrom + 3f, side * HollowHalf, HollowTo - 3f, side * HollowHalf);
				Guard("Guard Hollow East", HollowTo - 3f, side * HollowHalf, HollowTo, side * 2.9f);
				Guard("Guard Hall Way", HollowTo, side * 2.9f, HallAt - HallHalf - 0.6f, side * 2.9f);
				Guard("Guard Road", HallAt + HallHalf + 0.6f, side * 2.9f, 74f, side * PathHalf);
				Guard("Guard Road", 74f, side * PathHalf, WayEnd, side * PathHalf);
			}
			Guard("Guard Moon Gate", WayEnd, -PathHalf, WayEnd, PathHalf);
			// Nobody climbs back up to the ravine's side.
			// Beside the upper root only: whoever drops into the last gap reaches the ravine's ground.
			for (int side = -1; side <= 1; side += 2) Guard("Guard Ravine", UpperFrom + 0.2f, side * 2.2f, UpperFrom + 0.2f, side * 3.6f, 3.6f);

			// The hall's wall, round but for its doors.
			const int parts = 28;
			for (int i = 0; i < parts; i++)
			{
				double a = (i + 0.5) / parts * Math.PI * 2.0;
				float x = (float)Math.Cos(a), z = (float)Math.Sin(a), radius = HallHalf + HallWall * 0.5f;
				if (Math.Abs(z) * HallHalf < DoorHalf + 0.6f) continue;
				float ground = Along(HallAt);
				Box("Solid Hall", new Vector3(HallAt + x * radius, ground + 5f, z * radius), new Vector3((float)(2.0 * Math.PI * radius / parts) + 0.5f, 14f, HallWall), (float)(90.0 - a * 180.0 / Math.PI));
			}
			for (int end = -1; end <= 1; end += 2)
			{
				float x = HallAt + end * (HallHalf + HallWall * 0.5f), ground = Along(x);
				for (int side = -1; side <= 1; side += 2) Box("Solid Door", new Vector3(x, ground + 3f, side * (DoorHalf + 0.8f)), new Vector3(HallWall + 1f, 8f, 1.3f));
				Box("Solid Lintel", new Vector3(x, ground + DoorHigh + 2.6f, 0f), new Vector3(HallWall, 4.4f, DoorHalf * 2f + 1f));
			}

			// What stands about in the glade and the hall, out of the way.
			Box("Solid Guardian", On(3.4f, -7.2f, 0.6f), new Vector3(7.4f, 1.6f, 1.6f), -6f);
			Box("Solid Herb Table", On(63.2f, 7.4f, 0.45f), new Vector3(2.4f, 0.9f, 0.8f), 25f);
			Post("Solid Pool", 64.2f, -7.0f, 1.15f, Along(64f) - 0.5f, Along(64f) + 0.55f);
			Post("Solid Bindstone", 54.2f, 6.0f, 0.55f, Along(54f) - 0.5f, Along(54f) + 2.2f);
		}

		private static float Along(float x) => LanternBoughsLand.Along(x);

		// ── The films ──

		private static void Films()
		{
			Vector3 V(float x, float y, float z) => new Vector3(x, Up + y, z);
			Opening.Add(new Shot(V(-30f, 18f, -9f), V(-80f, 13f, 2f)));
			Opening.Add(new Shot(V(-58f, 6f, -22f), V(-96f, 10f, 4f)));
			Opening.Add(new Shot(V(-90f, 14f, -24f), V(-108f, -2f, 6f)));
			Opening.Add(new Shot(V(-104f, 11f, -17f), V(-122f, 6f, 2f)));
			Opening.Add(new Shot(V(-104f, 19f, -9f), V(-121f, 17f, 2f)));
			Opening.Add(new Shot(V(-108f, 18.4f, -3.6f), V(-119f, 15.6f, 0f)));
			Opening.Add(new Shot(V(-119.4f, 17f, 0f), V(-110f, 15.4f, 0f)));

			Leaving.Add(new Shot(V(93.4f, 4.4f, 2.6f), V(103f, 3.2f, 0f)));
			Leaving.Add(new Shot(V(96.4f, 3.5f, 3f), V(101f, 2.5f, -0.4f)));
			Leaving.Add(new Shot(V(97.4f, 3.6f, 1.2f), V(103f, 3.6f, 0f)));
			Leaving.Add(new Shot(V(98.4f, 4.0f, 0.2f), V(104f, 4.2f, 0f)));
		}
	}
}
