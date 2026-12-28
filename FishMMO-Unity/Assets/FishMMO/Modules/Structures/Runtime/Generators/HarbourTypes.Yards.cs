using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Where boats are built, mended, hauled out and unloaded.</summary>
	internal static partial class HarbourTypes
	{
		private static void AddYards(List<StructureType> list)
		{
			list.Add(new StructureType("harbour.slipway", "Slipway", "A paved ramp with timber ways into the water, a cradle on it and a windlass to haul boats out.", Slipway)
				.InPlaceOf("Slipway").Size(14f, 24f, 8f).Budget(70000, 12).Walked()
				.Choice("Boat", new[] { "None", "Rowboat", "Fishing boat" }, -1, "What stands on the cradle.").Tick("Windlass", true, "The winch at its head."));
			list.Add(new StructureType("harbour.boat-shed", "Boat shed", "A long shed with its own slip: boats slide in from the water and winter under the roof.", BoatShed)
				.In("temperate", "coast", "cold", "sea", "swamp", "mountain").Size(20f, 26f, 11f).Budget(150000, 12).Walked()
				.Whole("Bays", 5, 7, 0, "Its length in stretches of 2 m. 0 lets the seed choose.").Choice("Boat", new[] { "None", "Rowboat", "Fishing boat" }, -1, "What stands on the slip."));
			list.Add(new StructureType("harbour.crane", "Quay crane", "A jib crane on a stone foot, swung by hand and wound by two people.", Crane)
				.Size(12f, 12f, 8f).Budget(16000, 8)
				.Number("Turn", -180f, 180f, 180f, "Where its jib points, degrees; 180 is out over the water.").Choice("Load", new[] { "Crate", "Sacks", "Barrel", "Nothing" }, -1, "What hangs from it."));
			list.Add(new StructureType("harbour.tread-crane", "Treadwheel crane", "The great crane of a rich port: a house on a turning foot, two wheels that people walk in, a jib that lifts masts and millstones.", TreadCraneType)
				.In("temperate", "coast", "sea", "cold", "desert").Size(20f, 20f, 14f).Budget(60000, 10)
				.Number("Turn", -180f, 180f, 180f, "Where its jib points, degrees; 180 is out over the water.").Tick("Working", false, "The wheels turn."));
			list.Add(new StructureType("harbour.dry-dock", "Dry dock", "A stepped stone basin shut off from the sea by a gate, a ship on blocks inside.", DryDock)
				.In("temperate", "coast", "sea", "desert", "mountain").Size(24f, 48f, 26f).Budget(330000, 12).Walked()
				.Choice("Ship", new[] { "None", "Knarr", "Cog" }, -1, "What is being mended.").Tick("Gear", true, "Scaffolds, barrels of tar, tools."));
			list.Add(new StructureType("harbour.stocks", "Shipyard stocks", "A ship being built: keel, frames and the first planks, scaffolds on both sides, timber lying ready.", Stocks)
				.In("temperate", "coast", "sea", "cold", "swamp", "jungle").Size(30f, 18f, 9f).Budget(120000, 11).Walked()
				.Choice("Work", new[] { "Frames up", "Half planked" }, -1, "How far they have come.").Tick("Scaffolds", true, "Scaffolds along both sides."));
			list.Add(new StructureType("harbour.warehouse", "Harbour warehouse", "A tall narrow store with a loading door on every floor and a hoist under the gable.", Warehouse)
				.In("temperate", "coast", "sea", "cold", "desert").Size(11f, 18f, 24f).Budget(260000, 12).Walked()
				.Whole("Floors", 2, 4, 0, "Floors under the roof. 0 lets the seed choose.").Tick("Goods", true, "Barrels, sacks and crates inside."));
		}

		/// <summary>A slip from the origin down towards −z, 6 m a stretch.</summary>
		private static void Ways(StructureBuild b, int stretches)
		{
			for (int i = 0; i < stretches; i++) b.Add(HarbourPart.SlipWays, 0f, -1.5f * i, -6f * i);
		}

		/// <summary>A cradle on a slip at a distance from its head, and the boat in it with its bow up the slip.</summary>
		private static void InCradle(StructureBuild b, float z, int boat)
		{
			bool big = boat == 2;
			float wide = big ? 1.35f : 1f;
			b.Add(HarbourPart.SlipCradle, 0f, z * 0.25f, z, scale: V(wide, 1f, big ? 1.5f : 1f));
			if (boat == 0) return;
			float draft = big ? ShipsParts.Fishing.Draft : ShipsParts.Rowboat.Draft;
			using (b.At(0f, z * 0.25f + 0.79f + draft, z, -90f))
			{
				b.Add(big ? ShipsPart.FishingHull : ShipsPart.RowboatHull, 0f, 0f, 0f);
				if (big) b.Add(ShipsPart.Rudder, -4.72f, 0.55f, 0f, scale: V(0.7f, 0.55f, 0.8f));
				else b.Add(ShipsPart.OarPair, -0.15f, 0.34f, 0.32f, 2f, scale: V(0.85f, 1f, 1f));
			}
		}

		private static void Slipway(StructureBuild b)
		{
			int boat = b.Whole("Boat");
			if (boat < 0) boat = b.Random.Range(3);
			b.Lower(-2.02f, -6.8f, 2.02f, 0f, 1.5f);
			b.Lower(-6f, -14f, 6f, -6f, 3f);
			b.Lower(-6f, -6f, -2.02f, -3f, 1.6f);
			b.Lower(2.02f, -6f, 6f, -3f, 1.6f);
			b.Water(-1.15f);
			b.Street(V(2.4f, 0f, 6.6f));
			Ways(b, 2);
			for (int side = -1; side <= 1; side += 2)
			{
				// Low walls hold the ground back beside the ramp, a block at their ends.
				b.Add(HarbourPart.QuayWall, side * 2.1f, 0.02f, -1.4f, side * -90f, scale: V(0.7f, 0.6f, 0.8f));
				b.Add(HarbourPart.QuayBlock, side * 2.5f, 0.02f, -2.9f, scale: V(0.5f, 0.6f, 0.5f));
			}
			b.Goal("the head of the slip", V(boat == 2 ? 1.5f : 1.3f, 0f, 0.4f), 0.6f);
			if (boat != 2) b.Goal("the water's edge", V(1.35f, -0.95f, -3.9f), 0.7f);
			float at = boat == 2 ? -0.9f : -1.6f;
			InCradle(b, at, boat);
			if (b.Tick("Windlass"))
			{
				float z = boat == 2 ? 5.4f : 3.2f;
				b.Add(HarbourPart.Windlass, 0f, 0f, z);
				Line(b, V(-0.1f, 0.6f, z - 0.2f), V(0f, at * 0.25f + 0.62f, at + (boat == 2 ? 2.3f : 1.55f)));
			}
			b.Add(HarbourPart.MooringPile, 2.5f, 0f, -2.9f, 0f, scale: V(1f, 0.5f, 1f));
			b.Add(HarbourPart.MooringPile, -2.5f, 0f, -2.9f, 120f, scale: V(1f, 0.5f, 1f));
			for (int i = 0; i < 3; i++) if (b.Chance(0.6f)) Goods(b, (b.Chance(0.5f) ? 1f : -1f) * b.Random.Between(3f, 3.8f), 0f, 0.3f + i * 1.1f);
			if (b.Chance(0.6f)) b.Add(ShipsPart.Anchor, 3.4f, 1.0f, -0.6f, 30f, scale: V(0.7f, 0.66f, 0.7f));
		}

		private static void BoatShed(StructureBuild b)
		{
			int bays = Whole(b, "Bays", 5, 6), boat = b.Whole("Boat");
			if (boat < 0) boat = b.Random.Range(3);
			float deep = bays * 2f, head = -deep + 7f;
			b.Lower(-2.02f, -deep - 0.8f, 2.02f, head, 1.75f);
			b.Lower(-8f, -deep - 7f, 8f, -deep, 3f);
			b.Water(-1.15f);
			b.Street(V(0f, 0f, 2.4f));
			// The slip begins inside and goes on under the gates.
			using (b.At(0f, 0f, head)) Ways(b, 2);
			for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 2; i++) b.Add(HarbourPart.QuayWall, side * 2.1f, 0f, head - 1.75f - 3.5f * i, side * -90f, scale: V(0.875f, 0.7f, 0.8f));
			for (int i = 0; i < 2; i++) b.Add(HarbourPart.QuayWall, (i * 2 - 1) * 6f, 0.02f, -deep - 0.1f, 180f, scale: V(0.99f, 1f, 0.8f));
			for (int side = -1; side <= 1; side += 2) b.Add(HarbourPart.QuayBlock, side * 3.05f, 0.0f, -deep + 0.45f, scale: V(0.96f, 1f, 0.6f));
			string sides = "";
			for (int i = 0; i < bays; i++) sides += i % 2 == 1 && boat != 2 ? "o" : "#";
			b.Walls(V(-4f, 0f, 0f), V(4f, 0f, 0f), "#WW#");
			b.Walls(V(4f, 0f, 0f), V(4f, 0f, -deep), sides);
			b.Walls(V(-4f, 0f, -deep), V(-4f, 0f, 0f), sides);
			for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.CornerPost, side * 4f, 0f, 0f, side > 0 ? 0f : 270f, b.Walling);
			b.Add(HarbourPart.ShedFront, 0f, 0f, -deep, 180f);
			b.Roof(V(0f, StructureBuild.High, -deep * 0.5f), 4, bays, boat == 2 || b.Ground != b.Upper ? RoofForm.Hip : RoofForm.Gable, b.Pitch, Facing.Any, false);
			b.Goal("the shed", V(2.9f, 0f, -deep * 0.5f), 0.7f);
			if (boat == 0) b.Goal("the slip", V(1.3f, -0.45f, head - 1.8f), 0.7f);
			using (b.At(0f, 0f, head)) InCradle(b, boat == 2 ? -2.4f : -1.8f, boat);
			if (deep > 11f || boat != 2) b.Add(HarbourPart.Windlass, 0f, 0f, head + 1.6f, scale: V(0.9f, 0.95f, 0.8f));
			// What a boat's keeper keeps, along the walls.
			b.Add(PieceRole.KitchenBench, -3.45f, 0f, -deep * 0.5f, 90f);
			b.Add(HarbourPart.Floats, -3.84f, 2.1f, -deep * 0.5f - 1.6f, 90f);
			b.Add(PieceRole.WallLantern, 3.84f, 1.9f, -deep * 0.25f, -90f);
			for (int i = 0; i < 3; i++) if (b.Chance(0.75f)) Goods(b, 3.4f, 0f, -deep * 0.5f - 1.3f - i * 0.95f, -90f, false);
			if (b.Chance(0.6f)) b.Add(HarbourPart.FishBasket, -3.35f, 0f, -1.2f, 80f);
		}

		private static void Crane(StructureBuild b)
		{
			const float foot = 0.3f;
			b.Add(HarbourPart.CraneBase, 0f, 0f, 0f, scale: V(0.85f, foot / 0.8f, 0.85f));
			using (b.At(0f, foot, 0f, b.Number("Turn")))
			{
				b.Add(HarbourPart.CraneJib, 0f, 0f, 0f);
				int load = b.Whole("Load");
				if (load < 0) load = b.Random.Range(4);
				if (load < 3) Hang(b, HarbourParts.CraneHook, load);
			}
		}

		/// <summary>Cargo on a hook, moving a little.</summary>
		private static void Hang(StructureBuild b, Vector3 hook, int load) => b.Swaying(load == 0 ? ShipsPart.SlingCrate : load == 1 ? ShipsPart.SlingSacks : ShipsPart.SlingBarrel, hook, b.Random.Between(-20f, 20f), 1.6f, V(1f, 0f, 0f), 0.25f);

		private static void TreadCraneType(StructureBuild b)
		{
			const float foot = 0.45f;
			float turn = b.Number("Turn");
			b.Add(HarbourPart.CraneBase, 0f, 0f, 0f, scale: V(1.5f, foot / 0.8f, 1.5f));
			using (b.At(0f, foot, 0f, turn))
			{
				b.Add(HarbourPart.TreadCrane, 0f, 0f, 0f);
				Hang(b, HarbourParts.TreadHook, b.Random.Range(3));
				for (int side = -1; side <= 1; side += 2)
				{
					Vector3 axle = V(side * HarbourParts.TreadSide, HarbourParts.TreadAxle, -0.35f);
					if (b.Tick("Working")) b.Turning(HarbourPart.TreadWheel, axle, 0f, V(1f, 0f, 0f), 16f);
					else b.Add(HarbourPart.TreadWheel, axle);
				}
			}
		}

		private static void DryDock(StructureBuild b)
		{
			int ship = b.Whole("Ship");
			if (ship < 0) ship = 1 + b.Random.Range(2);
			const float half = 7f, depth = 3.6f, step = 1.5f;
			int parts = ship == 2 ? 8 : 6;
			float length = parts * 4f, floor = half - step;
			b.Lower(-half, -length, half, 0f, depth);
			// The way out to the sea. The dock itself is pumped dry.
			b.Lower(-4f, -length - 6f, 4f, -length + 0.8f, depth);
			b.Street(V(0f, 0f, 2.6f));
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < parts; i++) b.Add(HarbourPart.DockSide, side * half, 0.02f, -4f * i - 2f, -side * 90f);
				// Piers that the gate leans on, and the quay to both sides of it.
				b.Add(HarbourPart.QuayBlock, side * (4f + (half - 4f + 0.75f) * 0.5f), 0.02f, -length - 0.5f, scale: V((half - 4f + 0.75f) * 0.5f, depth / 3f + 0.02f, 0.9f));
			}
			for (int i = 0; i < 3; i++) b.Add(HarbourPart.DockSide, (i - 1) * 4.2f, 0.02f, 0f, 180f, scale: V(1.05f, 1f, 1f));
			int across = 6;
			float cell = floor * 2f / across, deep = (length - step) / Math.Max(1, (int)((length - step) / 2f));
			for (int i = 0; i < across; i++) for (int k = 0; k * deep < length - step - 0.1f; k++) b.Add(PieceRole.Floor, -floor + cell * (i + 0.5f), -depth + 0.02f, -step - deep * (k + 0.5f), 0f, Facing.Stone, V(cell / 2f, 1f, deep / 2f));
			b.Add(HarbourPart.DockGate, 0f, -depth, -length - 0.35f, 0f, scale: V(1.01f, 0.98f, 1f));
			b.Goal("the floor of the dock", V(floor - 0.9f, -depth + 0.02f, -length * 0.5f), 0.7f);
			b.Goal("the gate", V(0f, 0.05f, -length - 0.4f), 0.8f);
			// The stair comes down beside the bow.
			b.Steps(V(-half + 3.0f, -depth, -StructureBuild.StairRun(depth) - 0.02f), 180f, depth, 1.3f, true);
			if (ship > 0)
			{
				b.Nest(ship == 1 ? "ship.knarr" : "ship.cog", V(0f, -depth + 0.02f, -length * 0.5f - 1.2f), -90f, 1f, s => s.With("State", 1f).With("Sail", 2f), false);
			}
			else
			{
				for (int i = 0; i < 7; i++) b.Add(ShipsPart.KeelBlock, 0f, -depth + 0.02f, -4f - i * (length - 8f) / 6f, 90f, scale: V(1.2f, 1.6f, 1.2f));
			}
			if (!b.Tick("Gear")) return;
			for (int i = 0; i < 3; i++) Goods(b, half - 2.2f - 0.1f, -depth + 0.02f, -5f - i * 1.1f, -90f, false);
			b.Add(PieceRole.Timbers, half + 1.4f, 0f, -length * 0.4f, 90f);
			for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 2; i++) b.Add(HarbourPart.IronBollard, side * (half + 0.55f), 0f, -length * (0.3f + 0.4f * i));
			b.Add(HarbourPart.Windlass, 0f, 0f, 1.6f, 0f);
		}

		private static void Stocks(StructureBuild b)
		{
			int work = b.Whole("Work");
			if (work < 0) work = b.Random.Range(2);
			const float blocks = 0.75f;
			ShipLines l = ShipsParts.Knarr;
			b.Street(V(0f, 0f, 7f));
			b.Add(work == 0 ? HarbourPart.StocksHull : HarbourPart.StocksHullPlanked, 0f, blocks, 0f);
			for (int i = 0; i < 6; i++) b.Add(ShipsPart.KeelBlock, -5f + i * 2f, 0f, 0f, b.Random.Between(-5f, 5f), scale: V(1f, blocks / 0.3f, 1f));
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < 4; i++)
				{
					float x = -4.2f + i * 2.8f, y = -l.Draft + l.Depth * 0.5f, z = l.HalfAt(x, y);
					b.Add(ShipsPart.Shore, x, 0f, side * z, side > 0 ? 0f : 180f, scale: V(1f, (y + l.Draft + blocks) / 1.05f, 0.95f));
				}
				if (!b.Tick("Scaffolds")) continue;
				int bays = side > 0 ? 2 : 3;
				for (int i = 0; i < bays; i++) b.Add(HarbourPart.Scaffold, (i - (bays - 1) * 0.5f) * 4.05f, 0f, side * 3.35f, side > 0 ? 0f : 180f);
				b.Add(PieceRole.Ladder, side * (bays * 2.02f + 0.1f), 0f, side * 3.9f, side * 90f, scale: V(1f, 0.72f, 1f));
			}
			b.Goal("the stem", V(l.Length * 0.5f + 1.2f, 0f, 0f), 0.8f);
			// Timber, tools and the stove that steams the planks.
			b.Add(PieceRole.Timbers, -3.4f, 0f, 6.6f, 4f);
			b.Add(PieceRole.Timbers, 3.2f, 0f, -6.6f, -6f);
			b.Add(PieceRole.KitchenBench, 6.6f, 0f, 4.6f, -140f);
			b.Add(PieceRole.FirePit, -9.4f, 0f, 3.4f);
			for (int i = 0; i < 3; i++) b.Add(PieceRole.Barrel, -8.2f + 0.8f * i, 0f, 5.2f + (i % 2) * 0.35f, b.Random.Between(0f, 360f));
			b.Add(ShipsPart.RopeCoil, 7.6f, 0f, -2.6f, 0f);
			b.Add(ShipsPart.Anchor, 9.2f, 1.2f, 1.6f, 60f, scale: V(0.85f, 0.8f, 0.85f));
		}

		private static void Warehouse(StructureBuild b)
		{
			int floors = Whole(b, "Floors", 2, 3);
			const int wide = 3, deep = 5;
			const float x = wide, z = deep, high = StructureBuild.High;
			// Rubble brings its own stone. Barrels, crates and shutters are long carried off, so a ruin wears no more than a store in use.
			bool ruin = b.Spec.Decay > 0.15f;
			char window = ruin ? 's' : 'o';
			b.Street(V(0f, 0f, z + 3f));
			b.Goal("the ground floor", V(1f, 0f, 0f), 0.8f);
			for (int f = 0; f < floors; f++)
			{
				float y = f * high;
				b.Storey = f;
				// A ruin has lost its doors: a leaf would outlive the wall it hung in.
				string front = f == 0 ? "sDs" : b.Chance(0.5f) ? "oDo" : "#D#";
				if (ruin)
				{
					front = front.Replace('D', '.').Replace('o', window);
					b.Add(PieceRole.WallDoor, V(0f, y, z), 0f, f == 0 ? b.Ground : b.Upper);
				}
				string sides = f == 0 ? "#s#s#" : $"#{window}#{window}#", back = f == 0 ? "s#s" : $"{window}#{window}";
				b.Room(V(0f, y), wide, deep, front, sides, back, sides, f == 0 ? b.Ground : b.Upper, false, false, false, f == 0);
				if (f == 0) b.Floor(-x, -z, wide, deep, 0.02f, Facing.Board);
				if (f > 0)
				{
					b.Floor(-x, -z, wide, deep, y, Facing.Board, (i, k) => i == 0 && (k == 2 || k == 3));
					for (int k = 0; k < 2; k++) b.Add(PieceRole.Rail, -1f, y, k * 2f, 90f);
					// A bar across the loading door: it leads nowhere but down.
					b.Add(PieceRole.Rail, 0f, y, z - 0.3f, 0f, scale: V(0.62f, 1f, 1f));
				}
				if (f + 1 < floors)
				{
					// The stair climbs along the left wall under the opening of the floor above.
					const float run = 4.1f;
					for (int k = 0; k < 3; k++) b.Add(ShipsPart.ShipStair, -x + 0.95f, y + high * k / 3f, -1.02f + run * (3 - k) / 3f, scale: V(1f, high / 3f, run / 3f / 1.1f));
					b.Goal("floor " + (f + 2), V(1f, y + high, 0f), 0.9f);
				}
				if (!b.Tick("Goods")) continue;
				if (ruin)
				{
					for (int k = 0; k < 4; k++) if (b.Chance(0.6f)) b.Add(PieceRole.Sacks, x - 0.75f, y, -z + 1.2f + k * 1.35f, b.Random.Between(-110f, -70f));
					continue;
				}
				for (int k = 0; k < 4; k++)
				{
					if (b.Chance(0.85f)) Goods(b, x - 0.75f, y, -z + 1.2f + k * 1.35f, -90f, false);
					if (k < 2 && b.Chance(0.6f)) Goods(b, x - 1.75f, y, -z + 1.0f + k * 1.1f, -90f, false);
				}
				for (int k = 0; k < 2; k++) if (b.Chance(0.7f)) Goods(b, -x + 0.8f + k, y, -z + 0.8f, 0f, false);
			}
			b.Storey = floors - 1;
			float top = floors * high;
			b.Roof(V(0f, top), wide, deep, RoofForm.Gable, Math.Max(1f, b.Pitch), Facing.Any, false);
			b.Add(HarbourPart.HoistBeam, 0f, top + 0.75f, z + 0.1f);
			Hang(b, V(0f, top + 0.75f, z + 0.1f) + HarbourParts.HoistHook, 1 + b.Random.Range(2));
			b.Storey = 0;
			if (ruin) return;
			b.Add(PieceRole.WallLantern, -1.4f, 2.1f, z + 0.16f);
			b.Add(PieceRole.WallLantern, 1.4f, 2.1f, z + 0.16f);
			if (b.Chance(0.8f)) b.Add(PieceRole.Barrel, x - 0.6f, 0f, z + 0.65f);
			if (b.Chance(0.6f)) b.Add(PieceRole.Crate, x - 1.5f, 0f, z + 0.7f, 8f);
		}
	}
}
