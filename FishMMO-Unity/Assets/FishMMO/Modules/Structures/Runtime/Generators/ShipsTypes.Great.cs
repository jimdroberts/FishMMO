using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Decked ships with a hold and cabins, and what is left of them on a reef.</summary>
	internal static partial class ShipsTypes
	{
		private static void AddGreat(List<StructureType> list)
		{
			const string plank = "A plank down to a quay 1 m over the water.";
			list.Add(new StructureType("ship.cog", "Cog", "A stout trader of the northern ports: high clinker sides, one great sail, a fighting castle at the stern, a hold below.", CogType)
				.In("temperate", "cold", "coast", "sea").InPlaceOf("Cog").Size(28f, 14f, 20f).Budget(110000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Fore castle", false, "A second castle at the bow.").Tick("Gangplank", false, plank));
			list.Add(new StructureType("ship.carrack", "Carrack", "A big-bellied ocean trader: three masts, a cabin under the quarterdeck, a poop above it, a forecastle, a deep hold.", CarrackType)
				.In("temperate", "coast", "sea", "desert").Size(38f, 16f, 27f).Budget(190000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Armed", false, "Bolt throwers on the decks.").Tick("Gangplank", false, plank));
			list.Add(new StructureType("ship.galleon", "Galleon", "The proudest ship of the coast: a gilded stern with a gallery, a beaked bow, three masts of sails.", GalleonType)
				.In("coast", "sea", "temperate", "jungle").Size(47f, 17f, 31f).Budget(240000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Armed", true, "Bolt throwers on the decks.").Tick("Gangplank", false, plank));
			list.Add(new StructureType("ship.ghost", "Ghost ship", "A galleon that went down and did not stay there: rags for sails, weed on its timbers, lights that burn cold.", GhostType)
				.In("death", "cursed", "swamp", "sea").Size(47f, 17f, 31f).Budget(240000, 12).Walked()
				.Tick("Lights", true, "Pale lights on deck and at the mast tops."));
			list.Add(new StructureType("ship.dhow", "Dhow", "A trader of the warm seas: a long raked bow, a high stern with a cabin, one great slanting sail.", DhowType)
				.In("desert", "jungle", "coast", "sea").Size(27f, 14f, 19f).Budget(100000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Cargo", true, "Jars, sacks and chests on deck.").Tick("Gangplank", false, plank));
			list.Add(new StructureType("ship.junk", "Junk", "A flat-bowed trader with battened sails like fans, painted eyes and a high stern.", JunkType)
				.In("jungle", "coast", "sea", "swamp").Size(27f, 14f, 18f).Budget(110000, 12).Walked()
				.Choice("State", Waters, 0, "Afloat, or a wreck with bare ribs.").Choice("Sail", Sails, -1, SailTip).Tick("Lanterns", true, "Lanterns at the stern and the cabin.").Tick("Gangplank", false, plank));
			list.Add(new StructureType("ship.wreck", "Shipwreck", "A great ship that broke up on the shore: its bow, its stern and the ribs between, with what it carried strewn about.", WreckType)
				.InPlaceOf("Shipwreck").Size(44f, 26f, 13f).Budget(80000, 12)
				.Number("Apart", 0f, 7f, -1f, "How far the sea carried its two ends from each other. Below 0 lets the seed choose.").Choice("Left", new[] { "All of it", "Bow and ribs", "Stern and ribs" }, -1, "What is left of it.").Tick("Cargo", true, "Barrels, chests and spars on the sand."));
		}

		/// <summary>Everything below and above that all decked ships share: stairs to the raised decks, the hold, furniture, a way aboard, goals.</summary>
		private static void Fittings(StructureBuild b, GreatShip g, bool plank)
		{
			ShipLines l = g.Lines;
			b.Goal("the main deck", V(-2.1f, g.Deck, 0f), 0.8f);
			if (g.QuarterY > 0f)
			{
				float z = g.StairZ(g.QuarterX, g.Deck), rise = g.QuarterY - g.Deck, back = g.PoopY > 0f ? g.PoopX : g.SternX;
				for (int side = -1; side <= 1; side += 2) StairTo(b, V(g.QuarterX - 0.04f, g.QuarterY, side * z), 90f, rise);
				b.Goal("the quarterdeck", V(g.QuarterX - 1.4f, g.QuarterY, 0f), 0.8f);
				b.Goal("the cabin", V(g.QuarterX - 1.3f, g.Deck, 0f), 0.6f);
				// The captain's cabin: a table under the windows, a bed, a chest.
				float x = g.SternX;
				b.Add(PieceRole.Desk, x + 1.45f, g.Deck, 0f, 90f);
				b.Add(PieceRole.Candle, x + 1.6f, g.Deck + 0.78f, 0.35f);
				float side1 = Math.Min(l.HalfAt(x + 1.7f, g.Deck + 0.05f), l.HalfAt(x + 3.6f, g.Deck + 0.05f)) - 0.22f;
				b.Add(PieceRole.Bed, x + 2.6f, g.Deck, -side1, 0f);
				b.Add(PieceRole.Chest, x + 2.4f, g.Deck, side1 - 0.05f, 180f);
				if (-g.QuarterX < 8f && back < g.QuarterX - 5f) b.Add(PieceRole.Bookcase, x + 3.7f, g.Deck, side1, 180f, scale: V(0.9f, 0.85f, 1f));
			}
			if (g.PoopY > 0f)
			{
				float z = g.StairZ(g.PoopX, g.QuarterY), rise = g.PoopY - g.QuarterY;
				for (int side = -1; side <= 1; side += 2) StairTo(b, V(g.PoopX - 0.04f, g.PoopY, side * z), 90f, rise);
				b.Goal("the poop", V(g.PoopX - 1.2f, g.PoopY, 0f), 0.8f);
				b.Goal("the upper cabin", V(g.PoopX - 1.1f, g.QuarterY, 0f), 0.6f);
				b.Add(PieceRole.Table, g.SternX + 1.2f, g.QuarterY, 0f, 90f, scale: V(0.9f, 1f, 0.9f));
				b.Add(PieceRole.Chair, g.SternX + 0.5f, g.QuarterY, 0f, 90f);
				b.Add(PieceRole.Candle, g.SternX + 1.2f, g.QuarterY + 0.78f, 0.3f);
			}
			if (g.ForeY > 0f)
			{
				float z = g.StairZ(g.ForeX, g.Deck);
				for (int side = -1; side <= 1; side += 2) StairTo(b, V(g.ForeX + 0.04f, g.ForeY, side * z), -90f, g.ForeY - g.Deck);
				b.Goal("the forecastle", V(g.ForeX + 1.2f, g.ForeY, 0f), 0.8f);
				b.Goal("the crew's room", V(g.ForeX + 1.0f, g.Deck, 0f), 0.6f);
				b.Add(PieceRole.Barrel, g.ForeX + 2.3f, g.Deck, -0.8f, scale: V(0.8f, 0.8f, 0.8f));
				b.Add(PieceRole.Sacks, g.ForeX + 2.3f, g.Deck, 0.8f, -90f, scale: V(0.8f, 0.8f, 0.8f));
			}
			if (g.Hatch.y > g.Hatch.x)
			{
				StairTo(b, V(g.Hatch.x + 0.02f, g.Deck, 0f), 90f, g.Deck - g.Lower);
				b.Goal("the hold", V(g.Hatch.y + 0.2f, g.Lower, 0f), 0.7f);
				float reach = l.Length * 0.30f;
				Stow(b, l, -reach + 0.9f, g.Lower, 1, 7);
				Stow(b, l, -reach + 0.9f, g.Lower, -1, 7);
				for (int i = 0; i < 3; i++) b.Add(PieceRole.Barrel, -reach + 0.7f, g.Lower, -0.75f + i * 0.75f, i * 70f);
				b.Add(ShipsPart.SternLantern, g.Hatch.y + 1.5f, g.Lower, -0.95f, scale: V(0.8f, 0.8f, 0.8f));
				// Guard rails would be in the way of cargo: a coaming and a coil are all there is.
				b.Add(ShipsPart.RopeCoil, g.Hatch.y + 0.55f, g.Deck, 0.9f, 120f);
			}
			const float gate = -0.6f;
			Vector3 rail = l.SheerAt(gate);
			if (plank) Board(b, gate, rail.z + 0.18f, rail.y + 0.09f, g.Deck, 1f, true);
			else b.Street(V(-2.1f, g.Deck, 0f));
			for (int side = -1; side <= 1; side += 2)
			{
				float x = l.Length * 0.36f, y = l.SheerAt(x).y - 0.1f;
				b.Add(ShipsPart.Anchor, x, y, side * (l.HalfAt(x, y - 0.9f) + 0.30f), side * 90f, scale: V(1.15f, 1.15f, 1.15f));
			}
		}

		private static void CogType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Cog;
			ShipLines l = g.Lines;
			int state = b.Whole("State") == 0 ? Floating : Wrecked, sail = SailOf(b);
			Lay(b, ShipsPart.CogHull, l, state);
			if (state == Wrecked) return;
			float brace = b.Random.Between(-18f, 18f);
			const float main = -0.5f;
			Mast(b, main, g.Deck, 18f);
			Square(b, main, 15.4f, 11f, 9.2f, sail, b.Chance(0.6f), brace, V(-7.2f, g.Deck + 3.05f, 2.05f));
			Shrouds(b, main, l.SheerAt(0f).y, 15.9f, l.SheerAt(0f).z, 1.3f);
			Stay(b, V(g.BowX + 2.4f, l.Sheer(1f) + 1.35f), V(main, 16.6f));
			b.Add(ShipsPart.CrowsNest, main, 16.3f, 0f);
			Streamer(b, main, 17.6f, 8f, 1.3f);
			const float cx = -5.7f;
			// The castle stands on the after deck over the tiller, a stair goes up beside it.
			b.Add(ShipsPart.ShipCastle, cx, g.Deck, 0f, scale: V(1f, 1f, 0.82f));
			StairTo(b, V(cx + 2.1f, g.Deck + 2.4f, -1.5f), 90f, 2.4f);
			b.Goal("the castle", V(cx + 0.2f, g.Deck + 2.4f, 0f), 0.9f);
			b.Goal("under the castle", V(cx + 0.6f, g.Deck, 0f), 0.9f);
			b.Add(ShipsPart.Ballista, cx - 0.7f, g.Deck + 2.4f, 0.4f, -90f, scale: V(0.8f, 0.9f, 0.8f));
			b.Add(ShipsPart.SternLantern, cx - 1.85f, g.Deck + 2.4f, -1.5f);
			if (b.Tick("Fore castle"))
			{
				b.Add(ShipsPart.ShipCastle, 6.6f, g.Deck, 0f, 180f, scale: V(0.72f, 1f, 0.7f));
				StairTo(b, V(6.6f - 1.52f, g.Deck + 2.4f, 1.28f), -90f, 2.4f);
				b.Goal("the fore castle", V(6.6f, g.Deck + 2.4f, 0f), 0.8f);
			}
			else b.Add(ShipsPart.Capstan, 6.1f, g.Deck, 0f, 15f);
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.55f).x - 0.3f, l.Sheer(-1f) - 0.5f, 0f, scale: V(1.5f, 1.55f, 1.6f));
			Cargo(b, -3.75f, g.Deck, 2.3f, 3, 0.9f);
			Fittings(b, g, b.Tick("Gangplank"));
		}

		/// <summary>Three masts, the fore and main ones with a course and a topsail each, the mizzen with a slanting sail.</summary>
		private static void ThreeMasts(StructureBuild b, GreatShip g, float fore, float main, float mizzen, float size, int sail, bool rags = false)
		{
			ShipLines l = g.Lines;
			float brace = b.Random.Between(-16f, 16f), up = g.Deck;
			bool striped = !rags && b.Chance(0.35f);
			float mainTop = up + 21.5f * size, foreTop = up + 17f * size, mizzenBase = g.PoopY > 0f && mizzen < g.PoopX ? g.PoopY : g.QuarterY, mizzenTop = up + 14.5f * size;
			PieceRole torn = Wreck(ShipsPart.SquareSail);
			void Course(float x, float y, float wide, float drop, bool stripes)
			{
				if (!rags)
				{
					Square(b, x, y, wide, drop, sail, stripes, brace);
					return;
				}
				float yaw = 90f + brace;
				Vector3 at = V(x + 0.27f, y);
				b.Add(ShipsPart.Yard, at, yaw, scale: V(wide / 6f, 1f, 1f));
				b.Swaying(torn, at + StructureMath.Turn(V(0f, -0.05f, 0.06f), yaw), yaw, 5f, V(1f, 0f, 0f), 0.2f, scale: V(wide / 6.1f, drop / 4.4f, 1f));
			}
			Mast(b, main, up, mainTop);
			Course(main, up + 12.6f * size, 11.5f * size, 7.4f * size, striped);
			Course(main, up + 18.2f * size, 7.6f * size, 4.7f * size, false);
			b.Add(ShipsPart.CrowsNest, main, up + 13.3f * size, 0f, scale: V(1.15f, 1.15f, 1.15f));
			Shrouds(b, main, l.SheerAt(main).y, up + 12.9f * size, l.SheerAt(main).z, 1.5f);
			Mast(b, fore, g.ForeY, foreTop);
			Course(fore, up + 11f * size, 9f * size, 5.6f * size, striped);
			Course(fore, up + 14.9f * size, 6f * size, 3.3f * size, false);
			Shrouds(b, fore, g.ForeY + g.Breast, up + 11.2f * size, g.Half(fore, g.ForeY + g.Breast), 0.9f);
			Mast(b, mizzen, mizzenBase, mizzenTop);
			if (!rags) Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, mizzen, up + 11.8f * size, 1.15f * size, sail, 12f);
			else b.Add(ShipsPart.LateenFurled, mizzen, up + 11.8f * size, 0f, 0f, scale: V(1.1f, 1.1f, 1.1f));
			Shrouds(b, mizzen, mizzenBase + g.Breast, up + 12.6f * size, g.Half(mizzen, mizzenBase + g.Breast), 0.7f);
			float spritY = g.ForeY + 0.35f;
			Vector3 tip = V(g.BowX + g.Sprit.x * 0.92f, spritY + g.Sprit.y * 0.9f);
			Stay(b, tip, V(fore, foreTop - 0.8f));
			Stay(b, V(fore + 0.1f, up + 11.6f * size), V(main, mainTop - 1.2f));
			Stay(b, V(mizzen, mizzenTop - 0.5f), V(main, up + 13.2f * size));
			if (!rags && sail == SailSet)
			{
				Vector3 tack = V(g.BowX + g.Sprit.x * 0.75f, spritY + g.Sprit.y * 0.76f), head = V(fore, foreTop - 1.6f), run = head - tack;
				b.Swaying(ShipsPart.JibSail, tack, 0f, 1.5f, V(0f, 1f, 0f), 0.15f, scale: V(-run.x / 4f * 0.86f, run.y / 6f * 0.86f, 1.2f));
			}
			if (rags) return;
			Streamer(b, main, mainTop - 0.3f, 8f, 1.6f);
			Streamer(b, fore, foreTop - 0.3f, 12f, 1.2f);
			Streamer(b, mizzen, mizzenTop - 0.3f, 6f, 1f);
		}

		private static void CarrackType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Carrack;
			int state = b.Whole("State") == 0 ? Floating : Wrecked;
			Lay(b, ShipsPart.CarrackHull, g.Lines, state);
			if (state == Wrecked) return;
			ThreeMasts(b, g, 8.4f, -0.8f, -6.9f, 1f, SailOf(b));
			Helm(b, g);
			if (b.Tick("Armed"))
			{
				b.Add(ShipsPart.Ballista, 10.3f, g.ForeY, 0f, 90f, scale: V(0.8f, 0.9f, 0.8f));
				b.Add(ShipsPart.Ballista, g.SternX + 1.7f, g.PoopY, 0f, -90f, scale: V(0.9f, 0.9f, 0.9f));
			}
			Fittings(b, g, b.Tick("Gangplank"));
		}

		/// <summary>The wheel before the mizzen, the rudder, lanterns at the stern.</summary>
		private static void Helm(StructureBuild b, GreatShip g)
		{
			ShipLines l = g.Lines;
			b.Add(ShipsPart.Wheel, g.QuarterX - 0.95f, g.QuarterY, 0f, 0f);
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.6f).x - 0.02f, g.Deck - 0.7f, 0f, scale: V(1.5f, (g.Deck - 0.7f + l.Draft) / 2.45f, 2f));
			float top = (g.PoopY > 0f ? g.PoopY : g.QuarterY) + g.Breast + 0.05f, half = g.Half(g.SternX, top) - 0.1f;
			for (int side = -1; side <= 1; side += 2) b.Add(ShipsPart.SternLantern, g.SternX + 0.05f, top, side * half);
			b.Add(ShipsPart.SternLantern, g.SternX - 0.02f, top + 0.35f, 0f, 0f, scale: V(1.3f, 1.3f, 1.3f));
		}

		private static void GalleonType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Galleon;
			int state = b.Whole("State") == 0 ? Floating : Wrecked;
			Lay(b, ShipsPart.GalleonHull, g.Lines, state);
			if (state == Wrecked) return;
			ThreeMasts(b, g, 11.2f, 0.4f, -9.0f, 1.14f, SailOf(b));
			Helm(b, g);
			if (b.Tick("Armed"))
			{
				b.Add(ShipsPart.Ballista, 13.2f, g.ForeY, 0f, 90f, scale: V(0.8f, 0.9f, 0.8f));
				b.Add(ShipsPart.Ballista, g.SternX + 1.9f, g.PoopY, 0f, -90f);
				for (int side = -1; side <= 1; side += 2) b.Add(ShipsPart.Ballista, 3.0f, g.Deck, side * (g.Half(3.0f, g.Deck) - 1.15f), side > 0 ? 0f : 180f, scale: V(0.8f, 1.12f, 0.9f));
			}
			b.Add(ShipsPart.Capstan, 6.6f, g.Deck, 0f, 20f);
			Fittings(b, g, b.Tick("Gangplank"));
		}

		private static void GhostType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Galleon;
			ShipLines l = g.Lines;
			Lay(b, ShipsPart.GhostHull, l, Floating);
			ThreeMasts(b, g, 11.2f, 0.4f, -9.0f, 1.14f, SailSet, true);
			Helm(b, g);
			if (b.Tick("Lights"))
			{
				var pale = new Color32(120, 235, 200, 255);
				foreach (float x in new[] { -13.5f, -3f, 6f, 13.5f }) b.Light(MarkKind.Magic, V(x, (x < -11f ? g.PoopY : x > 9f ? g.ForeY : g.Deck) + 1.6f, 0f), 1.1f, pale);
				b.Light(MarkKind.Magic, V(0.4f, g.Deck + 24.3f, 0f), 0.9f, pale);
				b.Light(MarkKind.Magic, V(11.2f, g.Deck + 19.2f, 0f), 0.7f, pale);
			}
			Fittings(b, g, false);
		}

		private static void DhowType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Dhow;
			ShipLines l = g.Lines;
			int state = b.Whole("State") == 0 ? Floating : Wrecked, sail = SailOf(b);
			Lay(b, ShipsPart.DhowHull, l, state);
			if (state == Wrecked) return;
			Mast(b, 1.2f, g.Deck, 14.5f);
			Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, 1.2f, 10.4f, 1.85f, sail, 10f);
			Mast(b, -5.6f, g.QuarterY, 10.4f, 0.75f);
			Along(b, ShipsPart.LateenSail, ShipsPart.LateenFurled, -5.6f, 8.6f, 0.95f, sail, 10f);
			Shrouds(b, 1.2f, l.SheerAt(1f).y, 12.6f, l.SheerAt(1f).z, 1f);
			Stay(b, V(g.BowX - 0.4f, l.Sheer(1f)), V(1.2f, 13.6f));
			Streamer(b, 1.2f, 14.2f, 8f, 1.2f);
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.6f).x - 0.02f, g.Deck - 0.3f, 0f, scale: V(1.1f, 0.72f, 1.4f));
			b.Add(ShipsPart.SternLantern, g.SternX + 0.05f, g.QuarterY + g.Breast + 0.4f, 0f, 0f, scale: V(1.1f, 1.1f, 1.1f));
			b.Add(PieceRole.Rug, -6.6f, g.QuarterY, 0f, 90f);
			if (b.Tick("Cargo"))
			{
				Stow(b, l, -1.7f, g.Deck, -1, 5);
				Stow(b, l, 2.1f, g.Deck, 1, 3);
			}
			b.Add(ShipsPart.RopeCoil, 4.7f, g.Deck, 0f, 40f);
			Fittings(b, g, b.Tick("Gangplank"));
		}

		private static void JunkType(StructureBuild b)
		{
			GreatShip g = ShipsParts.Junk;
			ShipLines l = g.Lines;
			int state = b.Whole("State") == 0 ? Floating : Wrecked, sail = SailOf(b);
			Lay(b, ShipsPart.JunkHull, l, state);
			if (state == Wrecked) return;
			float lee = b.Random.Between(8f, 26f);
			void Battened(float x, float foot, float size, float up, float extra)
			{
				Mast(b, x, foot, foot + up + 7.4f * size, 0.62f + size * 0.2f);
				if (sail == NoSail) return;
				if (sail == SailSet) b.Swaying(ShipsPart.JunkSail, V(x, foot + up, 0.05f), lee + extra, 2f, V(0f, 1f, 0f), 0.16f, scale: V(size, size, size));
				else b.Add(ShipsPart.JunkSailDown, x, foot + up, 0.05f, 0f, scale: V(size, size, size));
				Streamer(b, x, foot + up + 7.1f * size, 10f, 0.8f);
			}
			Battened(0.3f, g.Deck, 1.6f, 2.2f, 0f);
			Battened(6.4f, g.Deck, 1.0f, 2.3f, -5f);
			Battened(-6.8f, g.QuarterY, 0.78f, 2.1f, 6f);
			b.Add(ShipsPart.Rudder, l.At(-1f, 0.6f).x - 0.02f, g.Deck - 0.3f, 0f, scale: V(1.8f, 0.8f, 1.6f));
			if (b.Tick("Lanterns"))
			{
				float top = g.QuarterY + g.Breast + 0.05f, half = g.Half(g.SternX, top) - 0.1f;
				for (int side = -1; side <= 1; side += 2) b.Add(ShipsPart.SternLantern, g.SternX + 0.05f, top, side * half, 0f, scale: V(1.2f, 1f, 1.2f));
				b.Add(ShipsPart.SternLantern, g.SternX - 0.02f, top + 0.35f, 0f, 0f, scale: V(1.4f, 1.2f, 1.4f));
			}
			b.Add(ShipsPart.Capstan, 8.0f, g.Deck, 0f, 20f, scale: V(0.8f, 0.9f, 0.8f));
			Cargo(b, -3.4f, g.Deck, 0.9f, 1);
			Fittings(b, g, b.Tick("Gangplank"));
		}

		private static void WreckType(StructureBuild b)
		{
			float apart = b.Number("Apart");
			int left = b.Whole("Left");
			if (apart < 0f) apart = b.Random.Between(0.5f, 6f);
			ShipLines l = ShipsParts.Carrack.Lines;
			// It sits as deep in the sand as the tides have dug it in.
			float y = l.Draft - 1.15f;
			if (left != 2) b.Add(ShipsPart.WreckBow, apart * 0.5f + 1.2f, y, b.Random.Between(-1f, 1f), b.Random.Between(-14f, 14f));
			b.Add(ShipsPart.WreckRibs, 0f, 0.35f, 0f, b.Random.Between(-8f, 8f));
			if (left != 1) b.Add(ShipsPart.WreckStern, -apart * 0.5f - 1.2f, y, b.Random.Between(-1.5f, 1.5f), b.Random.Between(-18f, 18f));
			if (!b.Tick("Cargo")) return;
			for (int i = 0; i < 7; i++)
			{
				float x = b.Random.Between(-9f, 9f), z = (i % 2 == 0 ? 1f : -1f) * b.Random.Between(5.4f, 7.6f), yaw = b.Random.Between(0f, 360f);
				b.Add(b.Random.Pick(PieceRole.Barrel, PieceRole.Crate, PieceRole.Chest, PieceRole.Timbers), x, 0f, z, yaw);
			}
			b.Add(ShipsPart.Anchor, 11f, 1.45f, 5.2f, 60f);
			b.Add(ShipsPart.RopeCoil, 7.4f, 0f, 6.6f, 10f);
			b.Add(Wreck(ShipsPart.Mast), -2.5f, 0f, 1.1f, 0f, scale: V(1.3f, 1.2f, 1.3f));
		}
	}
}
