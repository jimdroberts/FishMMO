using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Small boats: rowed, paddled, poled, and the working boats of a coast or a river.</summary>
	internal static partial class ShipsTypes
	{
		private static void AddBoats(List<StructureType> list)
		{
			list.Add(new StructureType("ship.rowboat", "Rowboat", "A small clinker boat with two pairs of oars; a stump mast and a lugsail when it goes farther out.", RowboatType)
				.InPlaceOf("Rowboat").Size(8f, 6f, 6f).Budget(16000, 10)
				.Choice("State", States, 0, StateTip).Choice("Rig", new[] { "Oars", "Sail" }, -1, "Rowed only, or with a small mast and sail.").Tick("Gear", true, "A net, a coil of rope, an anchor in the bow."));
			list.Add(new StructureType("ship.canoe", "Bark canoe", "A light canoe of bark or hide sewn over split ribs.", CanoeType)
				.In("temperate", "cold", "jungle", "swamp", "mountain", "steppe").Size(7f, 4f, 2f).Budget(9000, 6)
				.Choice("State", new[] { "Afloat", "On trestles" }, 0, "On the water, or upright on two low trestles.").Tick("Load", true, "Paddles, a pack, a rolled hide."));
			list.Add(new StructureType("ship.outrigger", "Outrigger canoe", "A dugout with a float on two arms, a mast and a claw of a sail.", OutriggerType)
				.In("jungle", "coast", "sea", "swamp").Size(11f, 8f, 8f).Budget(14000, 8)
				.Choice("State", new[] { "Afloat", "Beached" }, 0, "On the water, or drawn up on the sand.").Choice("Sail", Sails, -1, SailTip));
			list.Add(new StructureType("ship.coracle", "Coracle", "A round bowl of hide over wicker, for one, with a paddle.", CoracleType)
				.In("temperate", "coast", "swamp", "mountain").Size(4.5f, 4.5f, 2f).Budget(6000, 6)
				.Whole("Boats", 1, 3, 0, "How many lie together. 0 lets the seed choose.").Choice("State", new[] { "Afloat", "On land" }, 0, "On the water, or set down on the bank."));
			list.Add(new StructureType("ship.punt", "Punt", "A flat river boat, square at both ends, pushed along with a pole.", PuntType)
				.In("temperate", "swamp", "desert").Size(10f, 4f, 3.5f).Budget(9000, 8)
				.Choice("Load", new[] { "Empty", "Hay", "Passengers' tilt", "Barrels" }, -1, "What it carries.").Choice("State", new[] { "Afloat", "Beached" }, 0, "On the water, or on the bank."));
			list.Add(new StructureType("ship.raft", "Raft", "Logs lashed side by side with a deck of boards, a shelter and a sweep to steer.", RaftType)
				.Size(8f, 6f, 6.5f).Budget(14000, 9).Walked()
				.Tick("Shelter", true, "A bent-withy tilt over the middle.").Choice("Sail", Sails, 2, SailTip).Choice("State", new[] { "Afloat", "Beached" }, 0, "On the water, or on the bank."));
			list.Add(new StructureType("ship.reed", "Reed boat", "Bundles of reed bound tight, its ends drawn up into horns.", ReedType)
				.In("desert", "swamp", "jungle", "steppe").Size(10f, 5f, 8f).Budget(14000, 8)
				.Choice("Sail", Sails, -1, SailTip).Choice("State", new[] { "Afloat", "Beached" }, 0, "On the water, or on the bank."));
			list.Add(new StructureType("ship.fishing", "Fishing boat", "A beamy boat that works the coast: half a deck, a hold for the catch, nets, a brown sail.", FishingType)
				.InPlaceOf("FishingBoat").Size(15f, 12f, 12f).Budget(38000, 12).Walked()
				.Choice("State", States, 0, StateTip).Choice("Sail", Sails, -1, SailTip).Tick("Cuddy", true, "A little cabin aft.").Tick("Nets", true, "Nets hung to dry and heaped on deck."));
			list.Add(new StructureType("ship.barge", "River barge", "A long flat barge with an open hold, a cabin at the stern and boards to walk round it.", BargeType)
				.In("temperate", "swamp", "desert", "steppe").Size(23f, 9f, 10f).Budget(45000, 12).Walked()
				.Choice("Load", new[] { "Empty", "Barrels and crates", "Hay", "Logs" }, -1, "What lies in the hold.").Tick("Mast", false, "A mast with a square sail that can be let down for bridges.").Tick("Gangplank", false, "A plank down to a quay 0.9 m over the water."));
			list.Add(new StructureType("ship.houseboat", "Houseboat", "A barge somebody lives on: two cabins, flower boxes, washing, a stove that smokes.", HouseboatType)
				.In("temperate", "swamp", "coast", "jungle").Size(23f, 9f, 8f).Budget(50000, 12).Walked()
				.Tick("Awning", true, "A sailcloth roof over the sitting place on the fore deck.").Tick("Gangplank", false, "A plank down to a quay 0.9 m over the water."));
			list.Add(new StructureType("ship.ferry", "Rope ferry", "A flat ferry that is hauled along a rope: carts drive on at one end and off at the other.", FerryType)
				.In("temperate", "steppe", "swamp", "mountain").Size(14f, 7f, 5f).Budget(24000, 10).Walked()
				.Tick("Loaded", true, "Goods and hay on deck.").Tick("Bell", true, "A bell to call the ferry with."));
		}

		private static void RowboatType(StructureBuild b)
		{
			int state = b.Whole("State");
			float y = Lay(b, ShipsPart.RowboatHull, ShipsParts.Rowboat, state);
			if (state == Wrecked)
			{
				b.Add(ShipsPart.Oar, 1.4f, 0.03f, 1.3f, 62f, scale: V(1f, 0.05f, 0.7f));
				return;
			}
			using (b.At(0f, y, 0f))
			{
				bool sail = b.Whole("Rig") == 1;
				if (state == Beached || sail)
				{
					b.Add(ShipsPart.OarPair, -0.15f, 0.34f, 0.32f, 2f, scale: V(0.85f, 1f, 1f));
				}
				else
				{
					// The oars rest in their crutches, blades just in the water.
					float turn = b.Random.Between(-14f, 14f);
					for (int side = -1; side <= 1; side += 2) b.Add(ShipsPart.Oar, 0.42f, 0.56f, side * 0.76f, (side > 0 ? 0f : 180f) + side * turn, scale: V(0.8f, 0.66f, 0.6f));
				}
				if (sail)
				{
					Mast(b, 0.95f, -0.08f, 3.9f, 0.42f);
					Square(b, 0.82f, 3.45f, 2.5f, 2.3f, b.Chance(0.7f) ? SailSet : SailFurled, b.Chance(0.4f), -38f, null, 3.9f);
					b.Add(ShipsPart.Rudder, -2.27f, 0.35f, 0f, scale: V(0.45f, 0.28f, 0.5f));
				}
				if (!b.Tick("Gear")) return;
				b.Add(ShipsPart.RopeCoil, 1.45f, 0.24f, 0.02f, b.Random.Between(0f, 360f), scale: V(0.55f, 0.55f, 0.55f));
				if (b.Chance(0.6f)) b.Add(ShipsPart.HeapedNet, -1.5f, 0.1f, 0f, 90f, scale: V(0.55f, 0.6f, 0.6f));
				if (state == Beached) b.Add(ShipsPart.Anchor, 3.0f, 0.62f - y, 0.7f, 30f, scale: V(0.42f, 0.42f, 0.42f));
			}
		}

		private static void CanoeType(StructureBuild b)
		{
			bool land = b.Whole("State") == 1;
			float y = 0f;
			if (land)
			{
				y = 0.56f;
				foreach (float x in new[] { -1.3f, 1.3f }) b.Add(PieceRole.Stool, x, 0f, 0f, 90f, scale: V(1.3f, 1f, 0.9f));
				b.Add(ShipsPart.CanoeHull, 0f, y, 0f);
			}
			else y = Lay(b, ShipsPart.CanoeHull, ShipsParts.Canoe, Floating);
			if (!b.Tick("Load")) return;
			using (b.At(0f, y, 0f))
			{
				b.Add(ShipsPart.Paddle, -0.2f, 0.30f, 0.12f, 4f);
				b.Add(ShipsPart.Paddle, 0.35f, 0.30f, -0.13f, 183f);
				if (b.Chance(0.75f)) b.Add(PieceRole.Sacks, b.Random.Between(-0.15f, 0.15f), 0.03f, 0f, 90f, scale: V(0.55f, 0.5f, 0.55f));
				if (b.Chance(0.5f)) b.Add(ShipsPart.RopeCoil, 1.05f, 0.03f, 0f, 40f, scale: V(0.4f, 0.4f, 0.4f));
			}
		}

		private static void OutriggerType(StructureBuild b)
		{
			int state = b.Whole("State"), sail = SailOf(b);
			float y = Lay(b, ShipsPart.DugoutHull, ShipsParts.Dugout, state);
			using (b.At(0f, y, 0f))
			{
				// On the sand the float's own bow rests on a log.
				b.Add(ShipsPart.Outrigger, 0f, 0f, 0f);
				if (state == Beached) foreach (float x in new[] { -1.6f, 1.6f }) b.Add(ShipsPart.KeelBlock, x, -y, 2.1f, 90f, scale: V(1f, (y - 0.12f) / 0.3f, 0.5f));
				if (sail != NoSail)
				{
					Mast(b, 0.45f, 0.1f, 4.9f, 0.42f);
					Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 0.45f, 3.6f, 0.72f, sail, 12f);
					Stay(b, V(3.5f, 0.75f), V(0.45f, 4.6f));
					Stay(b, V(-3.3f, 0.7f), V(0.45f, 4.6f));
					Stay(b, V(1.4f, 0.4f, 1.5f), V(0.45f, 4.5f));
				}
				b.Add(ShipsPart.Paddle, -1.5f, 0.27f, 0.1f, 3f);
				b.Add(ShipsPart.Paddle, 1.5f, 0.27f, -0.08f, 176f);
				if (b.Chance(0.6f)) b.Add(ShipsPart.HeapedNet, -1.5f, 0.03f, 0f, 90f, scale: V(0.42f, 0.5f, 0.6f));
			}
		}

		private static void CoracleType(StructureBuild b)
		{
			int count = b.Whole("Boats");
			bool land = b.Whole("State") == 1;
			if (count == 0) count = 1 + b.Random.Range(3);
			if (!land)
			{
				b.Water(0f);
				b.Afloat();
			}
			float y = land ? 0.12f : 0f, start = b.Random.Between(0f, 360f);
			for (int i = 0; i < count; i++)
			{
				float size = b.Random.Between(0.92f, 1.08f);
				Vector3 at = count == 1 ? V(0f, y * size) : StructureMath.Turn(V(0f, y * size, 1.05f), start + i * 360f / count);
				using (b.At(at, b.Random.Between(0f, 360f), size))
				{
					b.Add(ShipsPart.CoracleHull, 0f, 0f, 0f);
					b.Add(ShipsPart.Paddle, 0.05f, 0.26f, 0.18f, b.Random.Between(-25f, 25f), scale: V(0.8f, 0.9f, 0.9f));
					if (b.Chance(0.4f)) b.Add(PieceRole.Sacks, 0.38f, 0.035f, -0.05f, 90f, scale: V(0.4f, 0.4f, 0.4f));
				}
			}
		}

		private static void PuntType(StructureBuild b)
		{
			int state = b.Whole("State");
			float y = Lay(b, ShipsPart.PuntHull, ShipsParts.Punt, state);
			using (b.At(0f, y, 0f))
			{
				b.Add(ShipsPart.OarPair, 0.2f, 0.2f, -0.4f, 0f, scale: V(1.35f, 1f, 0.6f));
				switch (b.Whole("Load"))
				{
					case 1:
						b.Add(PieceRole.HayBale, -0.45f, 0.03f, 0f, 90f, scale: V(0.9f, 0.9f, 0.9f));
						b.Add(PieceRole.HayBale, 1.1f, 0.03f, 0f, 90f, scale: V(0.9f, 0.8f, 0.9f));
						break;
					case 2:
						b.Add(ShipsPart.TiltFrame, 0.3f, 0.26f, 0f, scale: V(0.72f, 0.75f, 0.47f));
						b.Add(PieceRole.Rug, 0.3f, 0.035f, 0f, scale: V(0.9f, 1f, 0.55f));
						break;
					case 3:
						foreach (float x in new[] { -1.8f, -0.4f, 1.1f }) b.Add(PieceRole.Barrel, x, 0.03f, 0f, x * 90f, scale: V(0.85f, 0.85f, 0.85f));
						break;
				}
			}
		}

		private static void RaftType(StructureBuild b)
		{
			bool afloat = b.Whole("State") == 0;
			if (afloat)
			{
				b.Water(0f);
				b.Afloat();
			}
			int sail = SailOf(b);
			using (b.At(0f, afloat ? 0f : 0.15f, 0f))
			{
				b.Add(ShipsPart.RaftHull, 0f, 0f, 0f);
				if (sail != NoSail)
				{
					Mast(b, 1.35f, 0.3f, 5.6f, 0.5f);
					Square(b, 1.35f, 4.9f, 3.4f, 2.8f, sail, b.Chance(0.5f), 10f, V(-1.9f, 0.3f, 1.4f), 5.6f);
					Stay(b, V(2.5f, 0.2f, -1f), V(1.35f, 5.3f));
					Stay(b, V(2.5f, 0.2f, 1f), V(1.35f, 5.3f));
				}
				if (b.Tick("Shelter")) b.Add(ShipsPart.TiltFrame, -0.35f, 0.36f, 0f, scale: V(0.52f, 0.95f, 0.72f));
				// The sweep on its crutch over the stern.
				b.Add(ShipsPart.Oar, -2.35f, 0.62f, 0.25f, -90f, scale: V(1.2f, 0.8f, 0.7f));
				b.Add(PieceRole.CornerPost, -2.35f, 0.15f, 0.25f, 0f, Facing.Timber, V(0.35f, 0.15f, 0.35f));
				b.Add(PieceRole.Barrel, 1.9f, 0.2f, -0.75f, scale: V(0.8f, 0.8f, 0.8f));
				b.Add(PieceRole.Crate, 1.95f, 0.2f, 0.72f, 8f, scale: V(0.75f, 0.75f, 0.75f));
				b.Goal("the deck", V(1f, 0.365f, 0f), 0.5f);
				if (afloat) b.Street(V(1f, 0.365f, 0.6f));
				else b.Add(ShipsPart.KeelBlock, 0.8f, -0.15f, 1.78f, 90f, scale: V(1.3f, 0.6f, 1.3f));
			}
		}

		private static void ReedType(StructureBuild b)
		{
			bool afloat = b.Whole("State") == 0;
			if (afloat)
			{
				b.Water(0f);
				b.Afloat();
			}
			using (b.At(0f, afloat ? 0f : 0.37f, 0f))
			{
				int sail = SailOf(b);
				b.Add(ShipsPart.ReedHull, 0f, 0f, 0f);
				if (sail != NoSail)
				{
					Mast(b, 0.7f, 0.2f, 5.8f, 0.48f);
					Square(b, 0.7f, 5.2f, 3.0f, 3.2f, sail, b.Chance(0.6f), 12f, V(-2.6f, 0.55f, 0.5f), 5.8f);
					Stay(b, V(3.2f, 0.75f), V(0.7f, 5.5f));
				}
				b.Add(ShipsPart.SteeringOar, -2.3f, 0.6f, 0.62f, scale: V(0.8f, 0.6f, 0.8f));
				b.Add(ShipsPart.Paddle, 0.2f, 0.42f, -0.35f, 2f);
				if (b.Chance(0.6f)) b.Add(PieceRole.Sacks, -0.9f, 0.3f, 0f, 90f, scale: V(0.7f, 0.7f, 0.7f));
				if (b.Chance(0.5f)) b.Add(ShipsPart.HeapedNet, 1.7f, 0.34f, 0f, 90f, scale: V(0.6f, 0.7f, 0.6f));
			}
		}

		private static void FishingType(StructureBuild b)
		{
			ShipLines l = ShipsParts.Fishing;
			int state = b.Whole("State"), sail = SailOf(b);
			float y = Lay(b, ShipsPart.FishingHull, l, state, 0.3f, 4);
			if (state == Wrecked)
			{
				b.Add(ShipsPart.HeapedNet, -1.2f, 0f, 2.6f, 24f);
				b.Add(ShipsPart.Anchor, 5.6f, 0.95f, 1.1f, 50f, scale: V(0.62f, 0.62f, 0.62f));
				return;
			}
			const float deck = ShipsParts.FishingDeck;
			bool striped = b.Chance(0.35f);
			using (b.At(0f, y, 0f))
			{
				Mast(b, 1.55f, ShipsParts.FishingFore - 0.5f, 9.2f);
				Shrouds(b, 1.5f, l.SheerAt(1.3f).y + 0.1f, 7.7f, l.SheerAt(1.3f).z, 0.7f);
				Stay(b, V(4.85f, l.Sheer(1f) + 0.1f), V(1.6f, 8.3f));
				if (b.Chance(0.5f)) Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 1.55f, 6.7f, 1.12f, sail, 14f);
				else Square(b, 1.55f, 7.4f, 5.4f, 4.7f, sail, striped, b.Random.Between(-24f, -10f), V(-4.2f, 1.1f, 1.1f));
				Streamer(b, 1.58f, 9.0f, 20f, 0.6f);
				b.Add(ShipsPart.Rudder, l.At(-1f, 0.9f).x - 0.05f, l.Sheer(-1f) + 0.05f, 0f, scale: V(0.9f, 0.78f, 1f));
				if (b.Tick("Cuddy")) b.Add(ShipsPart.DeckHouse, -2.55f, deck, 0f, scale: V(0.8f, 0.93f, 0.82f));
				else b.Add(PieceRole.Bench, -2.9f, deck, 0f, 90f, scale: V(0.9f, 0.9f, 0.9f));
				b.Add(ShipsPart.Anchor, 3.95f, 1.5f, l.HalfAt(3.95f, 1.0f) + 0.12f, 90f, scale: V(0.62f, 0.62f, 0.62f));
				b.Add(ShipsPart.RopeCoil, 2.9f, ShipsParts.FishingFore, -0.3f, 200f, scale: V(0.75f, 0.75f, 0.75f));
				if (b.Tick("Nets")) b.Add(ShipsPart.HeapedNet, -0.7f, deck, -0.85f, 5f, scale: V(0.9f, 1f, 0.8f));
				b.Add(PieceRole.Barrel, 0.55f, deck, -0.95f, scale: V(0.75f, 0.75f, 0.75f));
				b.Add(PieceRole.Crate, -0.3f, deck, 0.95f, 5f, scale: V(0.6f, 0.45f, 0.6f));
				b.Goal("the deck", V(-0.4f, deck, 0.1f), 0.6f);
				const float gate = 0.6f;
				float rail = l.SheerAt(gate).y + 0.05f;
				if (state == Beached) Board(b, gate, l.SheerAt(gate).z + 0.12f, rail, deck, -y);
				else b.Street(V(-0.4f, deck, 0.1f));
			}
		}

		/// <summary>A barge's hull, its rudder and the way aboard.</summary>
		private static void BargeBelow(StructureBuild b, float gate = 5.6f)
		{
			ShipLines l = ShipsParts.Barge;
			Lay(b, ShipsPart.BargeHull, l, Floating);
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.9f).x - 0.05f, ShipsParts.BargeDeck + 0.35f, 0f, scale: V(1.3f, 0.7f, 1.1f));
			b.Add(ShipsPart.RopeCoil, 7.0f, ShipsParts.BargeDeck, 0f, b.Random.Between(0f, 360f));
			b.Add(ShipsPart.Anchor, 6.9f, 1.5f, l.HalfAt(6.9f, 0.7f) + 0.25f, 90f, scale: V(0.7f, 0.7f, 0.7f));
			if (b.Tick("Gangplank"))
			{
				// A short plank, for the quay is nearly level with the deck.
				Board(b, gate, l.SheerAt(gate).z + 0.1f, l.SheerAt(gate).y + 0.08f, ShipsParts.BargeDeck, 0.9f, true);
			}
			else b.Street(V(6.0f, ShipsParts.BargeDeck, 0f));
			b.Goal("the fore deck", V(5.9f, ShipsParts.BargeDeck, 0f), 0.7f);
			b.Goal("the after deck", V(-7.3f, ShipsParts.BargeDeck, 0f), 0.8f);
		}

		private static void BargeType(StructureBuild b)
		{
			const float deck = ShipsParts.BargeDeck, hold = ShipsParts.BargeHold;
			BargeBelow(b);
			b.Add(ShipsPart.DeckHouse, -5.55f, deck, 0f, 180f, scale: V(0.95f, 1f, 1.1f));
			switch (b.Whole("Load"))
			{
				case 1:
					for (int row = -1; row <= 1; row++) Cargo(b, -3.7f + 0.2f * row, hold, row * 0.95f, 9, 0.92f);
					break;
				case 2:
					for (int i = 0; i < 10; i++) b.Add(PieceRole.HayBale, -3.2f + (i % 5) * 1.75f, hold, i < 5 ? -0.68f : 0.68f, b.Random.Between(-4f, 4f));
					for (int i = 0; i < 4; i++) b.Add(PieceRole.HayBale, -2.3f + i * 1.75f, hold + 0.7f, b.Random.Between(-0.15f, 0.15f), b.Random.Between(-5f, 5f));
					break;
				case 3:
					for (int i = 0; i < 4; i++) b.Add(PieceRole.Timbers, -2.6f + i * 1.9f, hold, 0f, 90f * (i % 2 * 2));
					break;
			}
			if (b.Tick("Mast"))
			{
				Mast(b, 5.4f, deck, 8.6f);
				Square(b, 5.4f, 7.9f, 5f, 5f, b.Chance(0.6f) ? SailFurled : SailSet, b.Chance(0.4f), 12f, V(1f, 0.95f, 2.25f), 8.6f);
				Shrouds(b, 5.4f, 1f, 7.6f, 2.1f, 0.6f);
			}
			else b.Add(ShipsPart.Capstan, 5.35f, deck, 0f, 20f, scale: V(0.7f, 0.8f, 0.7f));
		}

		private static void HouseboatType(StructureBuild b)
		{
			const float deck = ShipsParts.BargeDeck;
			BargeBelow(b, 5.3f);
			// Two cabins stand over the hold, joined by a landing.
			b.Add(ShipsPart.DeckHouse, -2.45f, deck, 0f, 180f, scale: V(1.55f, 1.08f, 1.45f));
			b.Add(ShipsPart.DeckHouse, 2.6f, deck, 0f, 0f, scale: V(1.75f, 1.12f, 1.45f));
			b.Cells(PieceRole.Deck, 0f, 0f, 1, 1, deck);
			for (int side = -1; side <= 1; side += 2)
			{
				float yaw = side > 0 ? 0f : 180f;
				b.Add(PieceRole.FlowerBox, 2.6f, deck + 0.95f, side * 1.47f, yaw, scale: V(0.8f, 0.8f, 0.8f));
				if (b.Chance(0.6f)) b.Add(PieceRole.FlowerBox, -2.45f, deck + 0.92f, side * 1.47f, yaw, scale: V(0.8f, 0.8f, 0.8f));
			}
			if (b.Tick("Awning")) b.Add(ShipsPart.TiltFrame, 6.62f, deck, 0f, 0f, scale: V(0.4f, 1.08f, 0.95f));
			b.Add(PieceRole.Bench, 6.6f, deck, -0.95f, 0f, scale: V(0.7f, 0.9f, 0.9f));
			b.Add(PieceRole.Barrel, -5.0f, deck, 1.3f);
			b.Add(PieceRole.Crate, -5.1f, deck, -1.3f, 10f, scale: V(0.8f, 0.8f, 0.8f));
			b.Add(PieceRole.Stool, 7.3f, deck, 0.55f, 20f);
			b.Add(ShipsPart.SternLantern, -7.75f, deck, 0.9f);
			b.Goal("the cabin door", V(-4.9f, deck, 0f), 0.8f);
		}

		private static void FerryType(StructureBuild b)
		{
			b.Water(0f);
			b.Afloat();
			const float deck = ShipsParts.FerryDeck;
			b.Add(ShipsPart.FerryHull, 0f, 0f, 0f);
			// Loading flaps at both ends; the rope it runs on reaches off to the banks.
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(ShipsPart.Gangplank, k * 6.35f, 0.32f, 0f, k * 90f, scale: V(4.2f, 0.18f, 0.35f));
				Stay(b, V(k * 6.9f, 1.5f, -2.52f), V(k * 4.3f, 1.62f, -2.52f));
			}
			Stay(b, V(-4.3f, 1.6f, -2.52f), V(4.3f, 1.64f, -2.52f));
			if (b.Tick("Bell"))
			{
				b.Add(PieceRole.CornerPost, 4.3f, deck, 2.15f, 0f, Facing.Timber, V(0.8f, 0.72f, 0.8f));
				b.Add(PieceRole.Bell, 4.3f, deck + 2.3f, 2.15f, 90f, scale: V(0.6f, 0.6f, 0.6f));
			}
			b.Add(ShipsPart.OarPair, 0f, deck, 1.85f, 0f, scale: V(1.3f, 1f, 1f));
			b.Add(ShipsPart.RopeCoil, -4.1f, deck, 1.6f, b.Random.Between(0f, 360f));
			if (b.Tick("Loaded"))
			{
				Cargo(b, -2.6f, deck, -1.45f, 3 + b.Random.Range(4), 0.95f);
				if (b.Chance(0.6f)) b.Add(PieceRole.HayBale, 1.9f, deck, 1.2f, 4f);
			}
			b.Add(ShipsPart.SternLantern, -4.3f, deck, 2.15f);
			b.Street(V(5.6f, deck, 0f));
			b.Goal("the deck", V(0f, deck, 0.2f), 0.6f);
			b.Goal("the far end", V(-4.7f, deck, 0f), 0.6f);
		}
	}
}
