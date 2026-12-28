using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Open ships of one deck, sailed and rowed: longships, traders, galleys and their stranger sisters.</summary>
	internal static partial class ShipsTypes
	{
		private static void AddNorthern(List<StructureType> list)
		{
			list.Add(new StructureType("ship.longship", "Longship", "A lean ship of raiders: clinker planks, a dragon at the bow, a striped sail, shields along the rail.", LongshipType)
				.In("cold", "coast", "sea", "ice", "temperate").InPlaceOf("Longship", "BeachedLongship").Size(27f, 16f, 15f).Budget(110000, 12).Walked()
				.Choice("State", States, 0, StateTip).Choice("Sail", Sails, -1, SailTip).Tick("Shields", true, "Painted shields along the rail.").Tick("Oars", true, "Oars out and in the water, when it is afloat with no wind.").Tick("Tent", false, "A sleeping tent over the middle, the sail stowed."));
			list.Add(new StructureType("ship.knarr", "Knarr", "The broad trader of the cold seas: a deck at both ends, cargo stacked amidships.", KnarrType)
				.In("cold", "coast", "sea", "ice", "temperate").Size(23f, 17f, 14f).Budget(80000, 12).Walked()
				.Choice("State", States, 0, StateTip).Choice("Sail", Sails, -1, SailTip).Tick("Cargo", true, "Barrels, sacks and crates in the hold."));
			list.Add(new StructureType("ship.galley", "War galley", "A long low warship with a bank of oars on each side, a bronze ram and a platform for fighters at both ends.", GalleyType)
				.In("desert", "coast", "sea", "temperate").Size(41f, 17f, 17f).Budget(120000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Oars", true, "Oars out over the water.").Tick("Armed", true, "Bolt throwers on the platforms."));
			list.Add(new StructureType("ship.swan", "Swan ship", "A white ship of the elves with folded wings along its sides and a swan's neck at the bow.", SwanType)
				.In("magic", "coast", "temperate").Size(18f, 9f, 15f).Budget(60000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Lanterns", true, "Lamps at the bow and the stern."));
			list.Add(new StructureType("ship.sledge", "Ice ship", "A hull on iron-shod runners that sails over frozen seas.", SledgeType)
				.In("ice", "cold").Size(18f, 14f, 14f).Budget(60000, 12).Walked()
				.Choice("Sail", Sails, -1, SailTip).Tick("Cargo", true, "Furs, crates and barrels on deck."));
			list.Add(new StructureType("ship.bone", "Bone ship", "Somebody closed the ribs of a sea beast with hide and sails it; its skull looks ahead.", BoneType)
				.In("death", "cursed", "ice", "volcanic", "swamp").Size(22f, 10f, 14f).Budget(60000, 12).Walked()
				.Choice("Sail", Sails, -1, SailTip).Tick("Lanterns", true, "Lamps at the stern."));
		}

		private static void LongshipType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Longship;
			int state = b.Whole("State"), sail = SailOf(b);
			bool tent = b.Tick("Tent"), shields = b.Tick("Shields"), striped = b.Chance(0.75f);
			float y = Lay(b, ShipsPart.LongshipHull, l, state, 0.32f);
			if (state == Wrecked)
			{
				if (shields) for (int i = 0; i < 2; i++) b.Add(ShipsPart.Shield, -3.5f + i * 5.3f, 0.05f, 2.5f + i * 0.3f, 10f + 30f * i, scale: V(1f, 1f, 1f));
				b.Add(ShipsPart.Oar, 3.2f, 0.03f, 3f, 70f, scale: V(1f, 0.05f, 1f));
				return;
			}
			const float deck = ShipsParts.LongshipFloor, gate = -2.4f;
			if (tent) sail = SailFurled;
			using (b.At(0f, y, 0f))
			{
				Vector3 bow = l.At(1f, 1f), stern = l.At(-1f, 1f);
				b.Add(b.Chance(0.7f) ? ShipsPart.DragonHead : ShipsPart.SpiralHead, bow.x - 0.02f, bow.y + 0.02f, 0f);
				b.Add(ShipsPart.SpiralHead, stern.x + 0.02f, stern.y + 0.02f, 0f, 180f);
				Mast(b, 0f, deck + 0.18f, 10.2f);
				float drop = tent ? 0f : 5.6f, brace = b.Random.Between(-22f, 22f);
				Square(b, 0f, tent ? 3.9f : 8.6f, 8f, drop, sail, striped, brace, tent ? (Vector3?)null : V(-6.4f, 1.15f, 1.15f));
				Shrouds(b, 0f, l.SheerAt(0f).y, 9.0f, l.SheerAt(0f).z, 0.8f);
				Stay(b, V(bow.x - 0.6f, bow.y - 0.3f), V(0.1f, 9.4f));
				Stay(b, V(stern.x + 0.6f, stern.y - 0.3f), V(-0.1f, 9.4f));
				Streamer(b, 0f, 9.95f, 8f);
				b.Add(ShipsPart.SteeringOar, -7.2f, l.SheerAt(-7.2f).y + 0.05f, l.SheerAt(-7.2f).z + 0.08f);
				bool rowed = b.Tick("Oars") && state == Floating && sail != SailSet;
				float stroke = b.Random.Between(-16f, 16f);
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 12; i++)
					{
						float x = -5.22f + i * 0.95f, z = l.HalfAt(x, 0.62f);
						// Nobody rows where the ends draw in: the way to the end decks runs there.
						if (rowed && i > 0 && i < 11) b.Add(ShipsPart.Oar, x, 0.62f, side * z, (side > 0 ? 0f : 180f) + side * stroke, scale: V(1f, 0.93f, 0.86f));
						if (!shields || side > 0 && Math.Abs(x + 0.47f - gate) < 0.9f && state == Beached) continue;
						Vector3 rail = l.SheerAt(x + 0.47f);
						Vector3 next = l.SheerAt(x + 0.6f);
						float turn = StructureMath.YawTowards(V(-(next.z - rail.z), 0f, 0.13f));
						b.Add(ShipsPart.Shield, x + 0.47f, rail.y - 0.12f, side * (rail.z + 0.06f), side > 0 ? turn : 180f - turn);
					}
				}
				if (!rowed) foreach (float z in new[] { -1.0f, 1.0f }) b.Add(ShipsPart.OarPair, 3.4f, deck + 0.42f, z, 0f, scale: V(1.5f, 1f, 1f));
				if (tent) b.Add(ShipsPart.TiltFrame, 0.5f, deck, 0f, scale: V(1.2f, 1.05f, 1.05f));
				b.Add(ShipsPart.RopeCoil, 6.6f, 0.62f, 0f, b.Random.Between(0f, 360f), scale: V(0.8f, 0.8f, 0.8f));
				b.Add(PieceRole.Chest, -6.6f, 0.62f, -0.3f, 90f, scale: V(0.8f, 0.8f, 0.8f));
				b.Add(PieceRole.Barrel, 1.35f, deck, 0.75f, scale: V(0.7f, 0.7f, 0.7f));
				b.Add(ShipsPart.Anchor, 6.2f, 1.75f, l.HalfAt(6.2f, 1f) + 0.16f, 90f, scale: V(0.6f, 0.6f, 0.6f));
				b.Goal("the middle", V(-1.45f, deck, 0f), 0.6f);
				b.Goal("the fore deck", V(6.6f, 0.62f, 0f), 0.8f);
				b.Goal("the steering place", V(-6.5f, 0.62f, 0f), 0.9f);
				if (state == Beached) Board(b, gate, l.SheerAt(gate).z + 0.14f, l.SheerAt(gate).y + 0.06f, deck, -y);
				else b.Street(V(-1.45f, deck, 0f));
			}
		}

		private static void KnarrType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Knarr;
			int state = b.Whole("State"), sail = SailOf(b);
			float y = Lay(b, ShipsPart.KnarrHull, l, state, 0.32f);
			if (state == Wrecked)
			{
				b.Add(PieceRole.Barrel, -2.6f, 0f, 3.4f, 40f);
				b.Add(PieceRole.Crate, 1.7f, 0f, 3.7f, 20f);
				return;
			}
			const float hold = ShipsParts.KnarrFloor, deck = ShipsParts.KnarrDeck;
			using (b.At(0f, y, 0f))
			{
				Vector3 bow = l.At(1f, 1f), stern = l.At(-1f, 1f);
				if (b.Chance(0.5f)) b.Add(ShipsPart.SpiralHead, bow.x, bow.y + 0.2f, 0f, 0f, scale: V(0.8f, 0.8f, 0.9f));
				Mast(b, 0f, hold + 0.25f, 10.4f);
				Square(b, 0f, 9f, 7.6f, 5.6f, sail, b.Chance(0.5f), b.Random.Between(-20f, 20f), V(-5.2f, 1.7f, 1.6f), 10.4f);
				Shrouds(b, 0f, l.SheerAt(0f).y, 9.2f, l.SheerAt(0f).z);
				Stay(b, V(bow.x - 0.5f, bow.y - 0.2f), V(0.1f, 9.7f));
				Stay(b, V(stern.x + 0.5f, stern.y - 0.2f), V(-0.1f, 9.7f));
				Streamer(b, 0f, 10.15f, 8f);
				b.Add(ShipsPart.SteeringOar, -5.7f, l.SheerAt(-5.7f).y + 0.05f, l.SheerAt(-5.7f).z + 0.08f, 0f, scale: V(1f, 1.05f, 1f));
				b.Add(ShipsPart.Anchor, 5.2f, 2.2f, l.HalfAt(5.2f, 1.4f) + 0.16f, 90f, scale: V(0.75f, 0.75f, 0.75f));
				b.Add(ShipsPart.RopeCoil, 5f, deck, -0.3f, b.Random.Between(0f, 360f));
				// From the after deck down into the hold, along the −z side.
				StairTo(b, V(-3.0f, deck, -0.95f), 90f, deck - hold);
				if (b.Tick("Cargo"))
				{
					Cargo(b, -2.4f, hold, 1.45f, 2, 0.95f);
					Cargo(b, 0.95f, hold, 1.5f, 2, 0.95f);
					Cargo(b, 0.6f, hold, -1.55f, 1, 0.85f);
				}
				b.Goal("the hold", V(-0.9f, hold, 0.4f), 0.7f);
				b.Goal("the fore deck", V(4.2f, deck, 0.3f), 0.8f);
				b.Goal("the after deck", V(-4.4f, deck, 0.2f), 0.8f);
				// And up again to the fore deck.
				StairTo(b, V(3.0f, deck, -0.55f), -90f, deck - hold);
				if (state == Beached) Board(b, -4.2f, l.SheerAt(-4.2f).z + 0.16f, l.SheerAt(-4.2f).y + 0.06f, deck, -y);
				else b.Street(V(-4.4f, deck, 0.2f));
			}
		}

		private static void GalleyType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Galley;
			int state = b.Whole("State") == 0 ? Floating : Wrecked, sail = SailOf(b);
			Lay(b, ShipsPart.GalleyHull, l, state);
			if (state == Wrecked) return;
			const float deck = ShipsParts.GalleyDeck;
			float stroke = b.Random.Between(-18f, 18f);
			if (b.Tick("Oars"))
			{
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 20; i++) b.Add(ShipsPart.Oar, -10.2f + i * 1.06f + 0.05f, 1.62f, side * 3.02f, (side > 0 ? 0f : 180f) + side * stroke, scale: V(1f, 1.75f, 1.22f));
				}
			}
			Mast(b, 1.2f, deck, 13.6f);
			Mast(b, 9.6f, deck, 9.8f);
			bool lateen = b.Chance(0.5f);
			if (lateen)
			{
				Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 1.2f, 9.6f, 1.6f, sail, 10f);
				Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 9.6f, 7.3f, 1.05f, sail, 10f);
			}
			else
			{
				float brace = b.Random.Between(-18f, 18f);
				Square(b, 1.2f, 11.6f, 10f, 6.6f, sail, b.Chance(0.6f), brace, V(-9f, 2.1f, 1.9f));
				Square(b, 9.6f, 8.6f, 5f, 3.8f, sail, false, brace * 0.7f, null, 9.8f);
			}
			Shrouds(b, 1.2f, l.SheerAt(1.2f).y, 12.2f, l.SheerAt(1.2f).z);
			Shrouds(b, 9.6f, l.SheerAt(9.6f).y, 8.8f, l.SheerAt(9.6f).z, 0.7f);
			Stay(b, V(9.7f, 9.2f), V(1.2f, 12.9f));
			Stay(b, V(l.At(1f, 1f).x - 0.4f, l.Sheer(1f)), V(9.6f, 9.4f));
			Streamer(b, 1.2f, 13.3f, 8f, 1.2f);
			Streamer(b, 9.6f, 9.6f, 14f, 0.8f);
			Vector3 stern = l.At(-1f, 1f);
			b.Add(ShipsPart.SpiralHead, stern.x, stern.y + 0.55f, 0f, 180f, scale: V(1.5f, 1.5f, 1.6f));
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 at = l.SheerAt(-13.4f);
				b.Add(ShipsPart.SteeringOar, -13.4f, at.y + 0.02f, side * (at.z + 0.08f), side > 0 ? 0f : 180f, scale: V(side > 0 ? 1.2f : 1.2f, 1.3f, 1.1f));
			}
			if (b.Tick("Armed"))
			{
				b.Add(ShipsPart.Ballista, 12.6f, deck + 0.4f, 0f, 90f, scale: V(0.8f, 0.9f, 0.9f));
			}
			b.Add(ShipsPart.SternLantern, -14.3f, deck + 0.4f, 0f);
			b.Add(PieceRole.Bench, -13.6f, deck + 0.4f, -0.85f, 0f, scale: V(0.8f, 0.9f, 0.9f));
			b.Goal("the gangway", V(-3f, deck, 0f), 0.6f);
			b.Goal("the fore platform", V(11.5f, deck + 0.4f, 0f), 0.7f);
			b.Goal("the after platform", V(-12.6f, deck + 0.4f, 0f), 0.8f);
			b.Street(V(-3f, deck, 0f));
		}

		private static void SwanType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Swan;
			int state = b.Whole("State") == 0 ? Floating : Wrecked, sail = SailOf(b);
			Lay(b, ShipsPart.SwanHull, l, state);
			if (state == Wrecked) return;
			const float deck = ShipsParts.SwanDeck;
			Vector3 bow = l.At(1f, 1f), stern = l.At(-1f, 1f);
			b.Add(ShipsPart.SwanHead, bow.x + 0.02f, bow.y + 0.15f, 0f, 0f, scale: V(1.25f, 1.25f, 1.25f));
			b.Add(ShipsPart.SpiralHead, stern.x, stern.y + 0.2f, 0f, 180f, scale: V(1.1f, 1.3f, 1f));
			Mast(b, 0.7f, deck, 10.2f, 0.75f);
			if (b.Chance(0.6f)) Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 0.7f, 7.0f, 1.3f, sail, 12f);
			else Square(b, 0.7f, 8.9f, 5.2f, 6f, sail, false, b.Random.Between(-20f, 20f), V(-4.8f, 1.4f, 1.1f), 10.2f);
			Shrouds(b, 0.7f, l.SheerAt(0.7f).y, 9f, l.SheerAt(0.7f).z, 0.7f);
			Stay(b, V(bow.x - 0.7f, bow.y - 0.45f), V(0.75f, 9.5f));
			Stay(b, V(stern.x + 0.8f, stern.y - 0.6f), V(0.65f, 9.5f));
			Streamer(b, 0.7f, 9.95f, 8f);
			b.Add(ShipsPart.SteeringOar, -5.1f, l.SheerAt(-5.1f).y + 0.05f, l.SheerAt(-5.1f).z + 0.08f);
			b.Add(PieceRole.Bench, -2.6f, deck, -1.15f, 0f, scale: V(0.9f, 0.9f, 0.9f));
			b.Add(PieceRole.Bench, -2.6f, deck, 1.15f, 180f, scale: V(0.9f, 0.9f, 0.9f));
			b.Add(PieceRole.Rug, -1.6f, deck, 0f, 0f, scale: V(0.9f, 1f, 0.7f));
			if (b.Tick("Lanterns"))
			{
				b.Add(ShipsPart.SternLantern, -5.3f, 0.62f, 0f);
				b.Add(ShipsPart.SternLantern, 4.9f, 0.62f, 0f, 0f, scale: V(0.8f, 0.8f, 0.8f));
			}
			b.Goal("the deck", V(-1.4f, deck, 0f), 0.6f);
			b.Goal("the fore deck", V(4.3f, 0.62f, 0f), 0.9f);
			b.Goal("the steering place", V(-4.4f, 0.62f, 0f), 0.9f);
			b.Street(V(-1.4f, deck, 0f));
		}

		private static void SledgeType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Sledge;
			int sail = SailOf(b);
			const float deck = ShipsParts.SledgeDeck;
			b.Add(ShipsPart.SledgeHull, 0f, 0f, 0f);
			Mast(b, 1.0f, deck, 11.6f);
			Square(b, 1.0f, 10.4f, 6.2f, 5.8f, sail, b.Chance(0.6f), b.Random.Between(-20f, 20f), V(-4.8f, 2.8f, 1.2f), 11.6f);
			Shrouds(b, 1.0f, l.SheerAt(1f).y, 10.3f, l.SheerAt(1f).z, 0.8f);
			Stay(b, V(l.At(1f, 1f).x - 0.3f, l.Sheer(1f)), V(1f, 10.8f));
			Streamer(b, 1.0f, 11.3f, 8f);
			if (b.Chance(0.6f)) b.Add(ShipsPart.DragonHead, l.At(1f, 1f).x, l.Sheer(1f) + 0.12f, 0f, 0f, scale: V(0.85f, 0.85f, 0.85f));
			// It steers with a skate at the stern.
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.9f).x - 0.08f, 2.45f, 0f, scale: V(1f, 1.01f, 1f));
			b.Add(ShipsPart.SternLantern, -5.7f, deck, 0.7f);
			if (b.Tick("Cargo"))
			{
				Cargo(b, -3.2f, deck, -1.05f, 3, 0.85f);
				b.Add(PieceRole.Crate, 3.3f, deck, 0.4f, 12f, scale: V(0.8f, 0.8f, 0.8f));
			}
			b.Add(ShipsPart.RopeCoil, 4.0f, deck, -0.1f, 30f, scale: V(0.8f, 0.8f, 0.8f));
			b.Add(ShipsPart.Anchor, 3.9f, 2.7f, l.HalfAt(3.9f, 2.2f) + 0.15f, 90f, scale: V(0.6f, 0.6f, 0.6f));
			b.Goal("the deck", V(-0.8f, deck, 0f), 0.6f);
			b.Goal("the steering place", V(-4.6f, deck, 0f), 0.8f);
			const float gate = -1.7f;
			Board(b, gate, l.SheerAt(gate).z + 0.14f, l.SheerAt(gate).y + 0.06f, deck, 0f);
		}

		private static void BoneType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Leviathan;
			int sail = SailOf(b);
			const float deck = ShipsParts.BoneDeck;
			Lay(b, ShipsPart.BoneHull, l, Floating);
			Mast(b, 0.4f, deck, 10.4f, 0.8f);
			Square(b, 0.4f, 9.2f, 6.6f, 6f, sail, false, b.Random.Between(-20f, 20f), V(-5f, 1.3f, 1.1f), 10.4f);
			Shrouds(b, 0.4f, l.SheerAt(0.4f).y, 9.2f, l.SheerAt(0.4f).z, 0.8f);
			Stay(b, V(l.At(1f, 1f).x - 0.4f, l.Sheer(1f) + 0.1f), V(0.4f, 9.7f));
			Stay(b, V(l.At(-1f, 1f).x + 0.5f, l.Sheer(-1f) - 0.1f), V(0.4f, 9.7f));
			b.Add(ShipsPart.CrowsNest, 0.4f, 9.35f, 0f, scale: V(0.8f, 0.8f, 0.8f));
			b.Add(ShipsPart.SteeringOar, -5.0f, l.SheerAt(-5f).y + 0.05f, l.SheerAt(-5f).z + 0.1f);
			if (b.Tick("Lanterns")) foreach (float z in new[] { -0.8f, 0.8f }) b.Add(ShipsPart.SternLantern, -4.6f, deck, z);
			b.Add(PieceRole.Chest, -3.3f, deck, -0.9f, 0f);
			b.Add(PieceRole.Barrel, 2.3f, deck, 1.0f);
			b.Add(PieceRole.Barrel, 2.95f, deck, 0.7f, 50f, scale: V(0.85f, 0.85f, 0.85f));
			b.Add(ShipsPart.RopeCoil, 3.6f, deck, -0.4f, 70f);
			b.Goal("the deck", V(-1f, deck, 0f), 0.6f);
			b.Goal("the steering place", V(-4.2f, deck, 0f), 0.8f);
			b.Street(V(-1f, deck, 0f));
		}
	}
}
