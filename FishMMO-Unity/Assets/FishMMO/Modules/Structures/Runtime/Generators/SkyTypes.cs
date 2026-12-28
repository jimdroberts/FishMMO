using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Airships, sky docks and floating things. A ship of the air lies along x with its bow to +x, and its deck is y = 0 (the
	/// cog's is as high as at sea); what stands on the ground has the ground at y = 0.
	/// </summary>
	internal static class SkyTypes
	{
		internal static void Add(List<StructureType> list)
		{
			list.Add(new StructureType("sky.skiff", "Sky skiff", "An open boat for a few people that lift stones or a small gasbag carry, with fans for wings and a sail to steer by.", Skiff)
				.InPlaceOf("SkySkiff").Size(12f, 13f, 12f).Budget(45000, 11)
				.Choice("Lift", new[] { "Lift stones", "Gasbag" }, -1, "Glowing crystals along its sides, or a small bag over it.").Tick("Sail", true, "A mast and a slanting sail; not under a gasbag."));
			list.Add(new StructureType("sky.cog", "Sky cog", "A cog that has left the sea: its hold and castle hang under a great gasbag, fans at its sides, airscrews at the stern.", CogOfTheAir)
				.InPlaceOf("SkyCog").Size(32f, 20f, 21f).Budget(170000, 12).Walked()
				.Tick("Wings", true, "Fans of sailcloth at its sides.").Tick("Lift stones", true, "Crystals along the keel."));
			list.Add(new StructureType("sky.airship", "Airship", "A long gasbag with a slender gondola: a glazed cabin, open decks fore and aft, airscrews on outriggers.", Airship)
				.Size(25f, 14f, 14f).Budget(110000, 12).Walked()
				.Tick("Fins", true, "Fans at the stern of the bag."));
			list.Add(new StructureType("sky.balloon", "Balloon", "A round balloon of dyed gores over a wicker basket, held by ropes, free, or lying on the grass with its air let out.", BalloonType)
				.Size(17f, 17f, 14f).Budget(45000, 11)
				.Choice("State", new[] { "Tethered", "Aloft", "Let down" }, 0, "Tied to stones in the ground, floating free, or lying flat."));
			list.Add(new StructureType("sky.dock", "Sky dock", "A timber tower with a stair, a platform on top and arms that ships of the air lie to.", Dock)
				.InPlaceOf("SkyDock").Size(26f, 28f, 34f).Budget(260000, 12).Walked()
				.Whole("Flights", 2, 6, 0, "Flights of 3 m up to the platform. 0 lets the seed choose.").Whole("Arms", 1, 3, 0, "Mooring arms. 0 lets the seed choose.").Tick("Crane", true, "A crane for cargo.").Tick("Moored", false, "A skiff lies at one of the arms."));
			list.Add(new StructureType("sky.isle", "Floating isle", "A piece of land that never came down, green on top, crystals in its keel.", IsleType)
				.Size(24f, 24f, 16f).Budget(60000, 12).Walked()
				.Choice("On it", new[] { "Nothing", "Mooring arm", "Watch fire" }, -1, "What people have made of it.").Tick("Chains", false, "Chains that hang down to hold it to the ground."));
			list.Add(new StructureType("sky.mast", "Mooring mast", "A slender mast with a cup of brass at its head for an airship's nose, ropes to stones round its foot.", MastType)
				.Size(22f, 22f, 36f).Budget(60000, 8)
				.Whole("Tiers", 2, 7, 0, "How many tiers of 4 m. 0 lets the seed choose."));
			list.Add(new StructureType("sky.rocks", "Mooring rocks", "Floating rocks on chains: ships of the air tie up to them, and nobody has to build a tower.", Rocks)
				.Size(24f, 12f, 16f).Budget(60000, 7)
				.Whole("Count", 1, 5, 0, "How many. 0 lets the seed choose.").Number("High", 3f, 12f, 0f, "How high they float, metres. 0 lets the seed choose."));
			list.Add(new StructureType("sky.vane", "Wind vane", "A pole with a windsock and a turning vane: what a captain looks at before letting go.", Vane)
				.Size(6f, 6f, 10f).Budget(8000, 7)
				.Number("High", 3.5f, 8f, 0f, "Metres. 0 lets the seed choose."));
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);

		private static int Whole(StructureBuild b, string name, int from, int to)
		{
			int value = b.Whole(name);
			return value > 0 ? value : from + b.Random.Range(to - from + 1);
		}

		/// <summary>One taut rope between two points.</summary>
		private static void Line(StructureBuild b, Vector3 a, Vector3 c)
		{
			if (a.y > c.y) (a, c) = (c, a);
			Vector3 d = c - a;
			b.Add(ShipsPart.Stay, a, StructureMath.YawAlong(d), scale: V(Math.Max(0.01f, (float)Math.Sqrt(d.x * d.x + d.z * d.z) / 8f), Math.Max(0.01f, d.y / 8f), 1f));
		}

		/// <summary>A gasbag over a hull and the ropes from its belt down to the rail.</summary>
		private static void Bag(StructureBuild b, float x, float y, float size, ShipLines lines, float lift, float[] at)
		{
			b.Add(SkyPart.Envelope, x, y, 0f, scale: V(size, size, size));
			foreach (float t in at)
			{
				float bag = SkyParts.BagRadius(t) + 0.1f;
				Vector3 belt = V(x + t * 10f * size, y - 0.637f * bag * size, 0.771f * bag * size), rail = lines.SheerAt(Math.Max(-lines.Length * 0.46f, Math.Min(lines.Length * 0.44f, belt.x * 0.72f)));
				for (int side = -1; side <= 1; side += 2) Line(b, V(rail.x, rail.y + lift, side * rail.z), V(belt.x, belt.y, side * belt.z));
			}
		}

		private static void Skiff(StructureBuild b)
		{
			ShipLines l = SkyParts.Skiff;
			int lift = b.Whole("Lift");
			if (lift < 0) lift = b.Random.Range(2);
			b.Afloat();
			b.Add(SkyPart.SkiffHull, 0f, 0f, 0f);
			for (int side = -1; side <= 1; side += 2)
			{
				// Wings low on the sides, beating slowly.
				b.Swaying(SkyPart.Wing, V(-0.2f, 0.18f, side * 0.86f), side > 0 ? 0f : 180f, 7f, V(1f, 0f, 0f), 0.22f, scale: V(side * 0.72f, 0.8f, 0.72f));
			}
			b.Swaying(SkyPart.TailFan, V(-3.05f, 0.25f), 0f, 6f, V(0f, 1f, 0f), 0.2f, scale: V(0.55f, 0.55f, 0.55f));
			if (lift == 0)
			{
				foreach (float x in new[] { -1.75f, 0.35f, 1.75f })
				{
					Vector3 rail = l.SheerAt(x);
					for (int side = -1; side <= 1; side += 2) b.Add(SkyPart.LiftStone, x, rail.y + 0.03f, side * (rail.z - 0.05f), b.Random.Between(0f, 360f), scale: V(0.85f, 0.95f, 0.85f));
				}
				if (b.Tick("Sail"))
				{
					b.Add(ShipsPart.Mast, 0.35f, 0f, 0f, scale: V(0.42f, 0.5f, 0.42f));
					b.Swaying(ShipsPart.LateenSail, V(0.35f, 3.6f), 14f, 1.8f, V(0f, 1f, 0f), 0.16f, scale: V(0.62f, 0.62f, 0.62f));
					Line(b, V(3.1f, 0.95f), V(0.35f, 4.7f));
					Line(b, V(-2.9f, 0.75f), V(0.35f, 4.7f));
				}
			}
			else
			{
				Bag(b, 0f, 5.2f, 0.42f, l, 0f, new[] { -0.48f, 0.04f, 0.55f });
				b.Add(SkyPart.Burner, -0.4f, 2.7f, 0f, scale: V(0.8f, 0.8f, 0.8f));
				for (int side = -1; side <= 1; side += 2) Line(b, V(-0.4f + side * 0.55f, l.SheerAt(0f).y, side * 0.8f), V(-0.4f + side * 0.4f, 2.7f, side * 0.4f));
			}
			b.Add(ShipsPart.RopeCoil, 1.75f, 0f, 0f, scale: V(0.6f, 0.6f, 0.6f));
			if (b.Chance(0.6f)) b.Add(PieceRole.Sacks, -1.6f, 0f, 0.1f, 80f, scale: V(0.6f, 0.6f, 0.6f));
			b.Add(ShipsPart.SternLantern, -2.75f, l.SheerAt(-2.75f).y - 0.25f, 0.3f, scale: V(0.55f, 0.55f, 0.55f));
		}

		private static void CogOfTheAir(StructureBuild b)
		{
			GreatShip g = ShipsParts.Cog;
			ShipLines l = g.Lines;
			b.Afloat();
			b.Add(ShipsPart.CogHull, 0f, 0f, 0f);
			b.Street(V(-2.1f, g.Deck, 0f));
			b.Goal("the main deck", V(5.2f, g.Deck, 0.6f), 0.8f);
			const float cx = -5.7f;
			b.Add(ShipsPart.ShipCastle, cx, g.Deck, 0f, scale: V(1f, 1f, 0.82f));
			ShipsTypes.StairTo(b, V(cx + 2.1f, g.Deck + 2.4f, -1.5f), 90f, 2.4f);
			b.Goal("the castle", V(cx + 0.2f, g.Deck + 2.4f, 0f), 0.9f);
			b.Add(ShipsPart.Wheel, cx + 1.1f, g.Deck + 2.4f, 0.3f);
			b.Add(ShipsPart.SternLantern, cx - 1.85f, g.Deck + 2.4f, -1.5f);
			ShipsTypes.StairTo(b, V(g.Hatch.x + 0.02f, g.Deck, 0f), 90f, g.Deck - g.Lower);
			b.Goal("the hold", V(g.Hatch.y + 0.2f, g.Lower, 0f), 0.7f);
			for (int i = 0; i < 3; i++) b.Add(i == 1 ? PieceRole.Crate : PieceRole.Barrel, -3.2f + i * 0.85f, g.Lower, i % 2 == 0 ? 1.5f : -1.5f, i * 40f);
			for (int i = 0; i < 3; i++) b.Add(i == 1 ? PieceRole.Sacks : PieceRole.Barrel, -3.6f + i * 0.9f, g.Deck, 2.3f, b.Random.Between(0f, 90f));
			b.Add(ShipsPart.Capstan, 6.1f, g.Deck, 0f, 15f);
			b.Add(ShipsPart.RopeCoil, 5.6f, g.Deck, 1.5f, 0f);
			// The bag hangs high enough to stand under on the castle.
			Bag(b, 0f, 12.3f, 1.12f, l, 0f, new[] { -0.72f, -0.48f, -0.22f, 0.04f, 0.3f, 0.55f, 0.78f });
			if (b.Tick("Wings"))
			{
				foreach (float x in new[] { -2.4f, 3.4f })
				{
					float z = l.HalfAt(x, 1.5f);
					for (int side = -1; side <= 1; side += 2) b.Swaying(SkyPart.Wing, V(x, 1.5f, side * (z + 0.1f)), side > 0 ? 0f : 180f, 6f, V(1f, 0f, 0f), 0.16f, scale: V(side * 1.15f, 1.2f, x > 0f ? 0.95f : 1.2f));
				}
			}
			float stern = l.At(-1f, 0.55f).x;
			b.Swaying(SkyPart.TailFan, V(stern - 0.5f, 1.7f), 0f, 5f, V(0f, 1f, 0f), 0.15f, scale: V(1.1f, 1.1f, 1.1f));
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 hub = V(-7.4f, 2.0f, side * (l.HalfAt(-7.2f, 2.0f) + 1.35f));
				b.Add(ShipsPart.Yard, hub.x + 0.45f, hub.y, hub.z - side * 0.7f, 90f, scale: V(0.32f, 1.1f, 1.1f));
				b.Turning(SkyPart.Airscrew, hub, side > 0 ? 180f : 0f, V(1f, 0f, 0f), 140f);
			}
			if (b.Tick("Lift stones"))
			{
				for (int i = 0; i < 4; i++)
				{
					float x = -4.6f + i * 2.9f, y = 0.35f;
					for (int side = -1; side <= 1; side += 2) b.Add(SkyPart.LiftStone, x, y, side * (l.HalfAt(x, y + 0.4f) + 0.2f), i * 50f, scale: V(1f, 1.1f, 1f));
				}
			}
			b.Swaying(ShipsPart.Pennant, V(-11.6f, 12.3f), 180f, 9f, V(0f, 1f, 0f), 0.45f, scale: V(1.2f, 1.2f, 1.2f));
		}

		private static void Airship(StructureBuild b)
		{
			ShipLines l = SkyParts.GondolaLines;
			b.Afloat();
			b.Add(SkyPart.Gondola, 0f, 0f, 0f);
			b.Street(V(3.25f, 0f, 0.6f));
			b.Goal("the fore deck", V(4.2f, 0f, 0f), 0.7f);
			b.Goal("the cabin", V(-0.4f, 0f, 0f), 0.7f);
			b.Goal("the helm", V(-3.6f, 0f, 0f), 0.7f);
			b.Add(ShipsPart.Wheel, -4.6f, 0f, 0f, 180f);
			b.Add(PieceRole.Bench, -0.6f, 0f, -1.5f, scale: V(1.1f, 1f, 0.8f));
			b.Add(PieceRole.Bench, 0.9f, 0f, 1.5f, 180f, scale: V(0.9f, 1f, 0.8f));
			b.Add(PieceRole.Desk, -1.7f, 0f, 1.5f, 180f, scale: V(0.85f, 1f, 0.8f));
			b.Add(PieceRole.Chest, -2.2f, 0f, -1.42f, 0f, scale: V(0.8f, 0.8f, 0.8f));
			b.Add(ShipsPart.SternLantern, 5.1f, 0.3f, 0f, scale: V(0.8f, 0.8f, 0.8f));
			Bag(b, -0.4f, 7.2f, 1.12f, l, 0f, new[] { -0.72f, -0.48f, -0.22f, 0.04f, 0.3f, 0.55f });
			for (int side = -1; side <= 1; side += 2)
			{
				float z = l.SheerAt(-4.3f).z;
				b.Add(ShipsPart.Yard, -4.1f, 0.05f, side * (z + 0.75f), 90f, scale: V(0.32f, 1.1f, 1.1f));
				b.Turning(SkyPart.Airscrew, V(-4.55f, 0.05f, side * (z + 1.5f)), side > 0 ? 180f : 0f, V(1f, 0f, 0f), 160f);
			}
			if (!b.Tick("Fins")) return;
			b.Swaying(SkyPart.TailFan, V(-9.3f, 7.4f), 0f, 5f, V(0f, 1f, 0f), 0.15f, scale: V(0.9f, 1.15f, 0.9f));
			for (int side = -1; side <= 1; side += 2) b.Swaying(SkyPart.Wing, V(-8.6f, 7.2f, side * 1.75f), side > 0 ? 0f : 180f, 3f, V(1f, 0f, 0f), 0.15f, scale: V(side * 0.75f, 0.8f, 0.6f));
		}

		private static void BalloonType(StructureBuild b)
		{
			int state = b.Whole("State");
			if (state == 2)
			{
				b.Add(SkyPart.Basket, 1.6f, 0f, 0f, 20f);
				b.Add(SkyPart.BalloonFlat, 0.6f, 0f, 0f);
				for (int i = 0; i < 3; i++) b.Add(PieceRole.Barrel, 3.2f, 0f, -1.4f + i * 0.75f, i * 40f);
				b.Add(ShipsPart.RopeCoil, 2.4f, 0f, 1.7f, 0f);
				return;
			}
			float up = state == 0 ? 0.9f : 0f;
			if (state == 1) b.Afloat();
			b.Add(SkyPart.Basket, 0f, up, 0f);
			b.Add(SkyPart.Burner, 0f, up + 2.35f, 0f, 45f);
			b.Swaying(SkyPart.Balloon, V(0f, up + 3.35f), b.Random.Between(0f, 360f), 1.2f, V(1f, 0f, 0f), 0.12f);
			if (state == 1) return;
			// Ropes from the corners of the basket's frame out to stones; a step to climb in by.
			for (int k = 0; k < 4; k++)
			{
				Vector3 a = StructureMath.Turn(V(0f, 0f, 6f), 45f + k * 90f), c = V(k == 0 || k == 1 ? 0.62f : -0.62f, up + 2.3f, k == 0 || k == 3 ? 0.62f : -0.62f);
				b.Add(SkyPart.GroundAnchor, a, b.Random.Between(0f, 90f), scale: V(0.8f, 0.8f, 0.8f));
				Line(b, a + V(0f, 0.5f), c);
			}
			b.Add(PieceRole.Crate, 0f, 0f, 1.45f, 4f);
			b.Add(PieceRole.Crate, 0f, 0f, 0f, 0f, scale: V(1.3f, up / 0.8f, 1.3f));
			b.Add(ShipsPart.RopeCoil, 1.5f, 0f, 1.2f, 0f);
		}

		private static void Dock(StructureBuild b)
		{
			int flights = Whole(b, "Flights", 2, 4), arms = Whole(b, "Arms", 1, 3);
			const float rise = 3f, run = 3.75f, laneA = 4.68f, laneB = 5.82f, end = run * 0.5f + 0.75f;
			float high = flights * rise;
			int tiers = Math.Max(1, (int)Math.Round((high - 0.28f) / 4f));
			float each = (high - 0.28f) / tiers;
			for (int i = 0; i < tiers; i++) b.Add(SkyPart.TowerTier, 0f, i * each, 0f, scale: V(1f, each / 4f, 1f));
			for (int i = 0; i < 4; i++) for (int k = 0; k < 4; k++) b.Add(SkyPart.SkyDeck, -3f + 2f * i, high, -3f + 2f * k, 0f);
			// The stair goes to and fro in two lanes before the tower, a landing at every turn.
			float last = 0f;
			for (int i = 0; i < flights; i++)
			{
				float way = i % 2 == 0 ? -1f : 1f, z = i % 2 == 0 ? laneB : laneA;
				b.Add(SkyPart.SkyStair, -way * run * 0.5f, i * rise, z, way < 0f ? 90f : -90f);
				last = way * end;
				b.Add(SkyPart.StairLanding, last, (i + 1) * rise, 5.2f, 0f, scale: V(way, 1f, 1f));
			}
			for (int side = -1; side <= 1; side += 2)
			{
				int top = side < 0 ? (flights % 2 == 1 ? flights : flights - 1) : (flights % 2 == 0 ? flights : flights - 1);
				for (int i = 0; i < top; i++) b.Add(SkyPart.LandingPosts, side * end, (i + 1) * rise, 5.2f, 0f);
			}
			b.Street(V(run * 0.5f + 1.2f, 0f, laneB));
			b.Goal("the platform", V(0f, high, 1f), 0.8f);
			// The arms: to both sides and to the back.
			float[] yaws = { 90f, -90f, 180f };
			bool[] gate = new bool[3];
			int start = b.Random.Range(3);
			for (int i = 0; i < arms; i++) gate[(start + i) % 3] = true;
			for (int k = 0; k < 3; k++)
			{
				using (b.At(0f, high, 0f, yaws[k]))
				{
					if (gate[k])
					{
						b.Add(SkyPart.MooringArm, 1f, 0f, 4f);
						b.Goal("an arm", V(1f, 0f, 8.4f), 0.6f);
						b.Add(HarbourPart.PierLamp, 2.4f, 0f, 3.6f, 0f);
					}
					for (int i = 0; i < 4; i++)
					{
						if (gate[k] && i == 2) continue;
						b.Add(PieceRole.DeckRail, -3f + 2f * i, -0.05f, 3.92f, 0f);
					}
				}
			}
			for (int i = 0; i < 4; i++)
			{
				float x = -3f + 2f * i;
				if (Math.Abs(x - last) < 1.2f) continue;
				b.Add(PieceRole.DeckRail, x, high - 0.05f, 3.92f, 0f);
			}
			// A shelter in the middle of the platform for those who wait.
			using (b.At(0f, high, -0.9f))
			{
				for (int k = 0; k < 4; k++) b.Add(PieceRole.DeckPost, k % 2 == 0 ? -1.85f : 1.85f, 0f, k < 2 ? -1.2f : 1.2f, k < 2 ? 180f : 0f);
				b.Storey = 1;
				b.Roof(V(0f, 2.62f), 2, 1, RoofForm.Hip, b.Pitch * 0.8f, Facing.Any, true);
				b.Storey = 0;
				b.Add(PieceRole.Bench, 0f, 0f, -0.9f);
				b.Add(PieceRole.Barrel, 1.4f, 0f, -0.7f);
			}
			if (b.Tick("Crane")) b.Add(HarbourPart.CraneJib, -last * 0.98f, high, 2.9f, last > 0f ? -40f : 40f, scale: V(0.85f, 0.85f, 0.85f));
			b.Add(ShipsPart.Mast, 3.3f, high, -3.3f, scale: V(0.4f, 0.55f, 0.4f));
			b.Swaying(SkyPart.WindSock, V(3.36f, high + 4.9f, -3.3f), 0f, 14f, V(0f, 1f, 0f), 0.2f);
			b.Turning(SkyPart.WindVane, V(3.3f, high + 5.6f, -3.3f), 0f, V(0f, 1f, 0f), 9f, wind: true);
			if (!b.Tick("Moored")) return;
			for (int k = 0; k < 3; k++)
			{
				if (!gate[k]) continue;
				using (b.At(0f, high, 0f, yaws[k])) b.Nest("sky.skiff", V(-1.9f, 0f, 8.3f), 90f, 1f, null, false);
				break;
			}
		}

		private static void IsleType(StructureBuild b)
		{
			int on = b.Whole("On it");
			if (on < 0) on = b.Random.Range(3);
			b.Afloat();
			b.Add(SkyPart.Isle, 0f, 0f, 0f, b.Random.Between(0f, 360f), scale: V(b.Random.Between(0.95f, 1.12f), b.Random.Between(0.9f, 1.2f), b.Random.Between(0.95f, 1.12f)));
			b.Street(V(0f, 0f, 2.5f));
			b.Goal("the middle", V(0.6f, 0f, 0.8f), 0.7f);
			for (int i = 0; i < 4; i++)
			{
				float a = b.Random.Between(0f, 360f);
				b.Add(PieceRole.Rubble, StructureMath.Turn(V(0f, 0f, b.Random.Between(3.6f, 4.5f)), a), a, scale: V(0.7f, 0.7f, 0.7f));
			}
			if (b.Tick("Chains"))
			{
				for (int k = 0; k < 3; k++) b.Add(ShipsPart.Anchor, StructureMath.Turn(V(0f, -5.1f, 2.0f), k * 120f + 20f), k * 60f);
			}
			if (on == 1)
			{
				b.Add(SkyPart.MooringArm, 0f, 0.12f, 3.6f, 0f);
				b.Goal("the arm", V(0f, 0.12f, 7.8f), 0.6f);
				b.Add(HarbourPart.PierLamp, 1.5f, 0f, 3.4f, 0f);
				b.Add(PieceRole.Barrel, -1.5f, 0f, 3.0f);
				b.Add(PieceRole.Crate, -2.3f, 0f, 2.6f, 20f);
				b.Add(PieceRole.Bench, 1.9f, 0f, -1.6f, 40f);
			}
			else if (on == 2)
			{
				b.Add(HarbourPart.CraneBase, 0f, 0f, -1.2f, scale: V(1.1f, 0.7f, 1.1f));
				b.Add(PieceRole.Brazier, 0f, 0.56f, -1.2f, scale: V(1.3f, 1.3f, 1.3f));
				for (int k = 0; k < 3; k++) b.Add(PieceRole.Bench, V(0f, 0f, -1.2f) + StructureMath.Turn(V(0f, 0f, 2.6f), 70f + k * 110f), 250f + k * 110f);
			}
		}

		private static void MastType(StructureBuild b)
		{
			int tiers = Whole(b, "Tiers", 3, 5);
			float top = tiers * 4f;
			b.Add(HarbourPart.CraneBase, 0f, 0f, 0f, scale: V(1.25f, 0.5f, 1.25f));
			for (int i = 0; i < tiers; i++) b.Add(SkyPart.MastTier, 0f, 0.4f + i * 4f, 0f);
			b.Add(SkyPart.MastHead, 0f, 0.4f + top, 0f, b.Random.Range(4) * 90f);
			b.Turning(SkyPart.WindVane, V(0f, 0.4f + top + 3.62f), 0f, V(0f, 1f, 0f), 8f, scale: V(0.8f, 0.8f, 0.8f), wind: true);
			float out_ = Math.Min(8.6f, 4f + top * 0.25f);
			for (int k = 0; k < 4; k++)
			{
				Vector3 a = StructureMath.Turn(V(0f, 0f, out_), 45f + k * 90f);
				b.Add(SkyPart.GroundAnchor, a, 45f + k * 90f);
				Line(b, a + V(0f, 0.6f), StructureMath.Turn(V(0f, top * 0.98f, 0.8f), 45f + k * 90f));
				if (tiers > 3) Line(b, a * 0.985f + V(0f, 0.45f), StructureMath.Turn(V(0f, top * 0.52f, 0.8f), 45f + k * 90f));
			}
			b.Add(PieceRole.Barrel, 1.7f, 0f, 1.2f);
			b.Add(ShipsPart.RopeCoil, -1.8f, 0f, 1.3f, 0f);
		}

		private static void Rocks(StructureBuild b)
		{
			int count = Whole(b, "Count", 2, 4);
			float high = b.Number("High");
			if (high < 0.1f) high = b.Random.Between(4f, 8f);
			for (int i = 0; i < count; i++)
			{
				float x = (i - (count - 1) * 0.5f) * 4.4f, z = b.Random.Between(-1.6f, 1.6f), y = high * b.Random.Between(0.8f, 1.15f), size = b.Random.Between(0.85f, 1.35f);
				b.Add(SkyPart.GroundAnchor, x, 0f, z, b.Random.Between(0f, 90f));
				b.Add(SkyPart.IsleRock, x, y, z, b.Random.Between(0f, 360f), scale: V(size, size, size));
				b.Add(SkyPart.RockChain, x, 0.6f, z, b.Random.Between(0f, 180f), scale: V(1f, (y - 1.6f * size - 0.5f) / 4f, 1f));
			}
		}

		private static void Vane(StructureBuild b)
		{
			float high = b.Number("High");
			if (high < 0.1f) high = b.Random.Between(4f, 6.5f);
			b.Add(SkyPart.GroundAnchor, 0f, 0f, 0f, 0f, scale: V(0.9f, 0.9f, 0.9f));
			b.Add(ShipsPart.Mast, 0f, 0.3f, 0f, scale: V(0.4f, high / 10.1f, 0.4f));
			b.Turning(SkyPart.WindVane, V(0f, 0.32f + high), 0f, V(0f, 1f, 0f), 10f, wind: true);
			b.Swaying(SkyPart.WindSock, V(0.06f, high - 0.35f), b.Random.Between(-40f, 40f), 16f, V(0f, 1f, 0f), 0.22f);
			if (b.Chance(0.5f)) b.Add(ShipsPart.RopeCoil, 0.9f, 0f, 0.4f, 0f, scale: V(0.8f, 0.8f, 0.8f));
		}
	}
}
