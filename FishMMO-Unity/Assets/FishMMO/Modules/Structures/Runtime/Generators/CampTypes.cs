using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Tents, camp fires, shelters and digs.</summary>
	internal static partial class CampTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Tents(list);
			Things(list);
			Camps(list);
		}

		// ── One tent ──

		private static void Tents(List<StructureType> list)
		{
			list.Add(new StructureType("camp.tent-small", "Small tent", "Two crossed sticks at each end and a cloth between them: a night's sleep out of the rain.", b => One(b, CampPart.TentSmall, b.Choice("Cover") == "Skins" ? Facing.Bone : Facing.Any))
				.InPlaceOf("TentSmall").Size(4f, 5f, 2f).Budget(5000).Choice("Cover", new[] { "Cloth", "Skins" }, -1, "What it is made of."));
			list.Add(new StructureType("camp.tent-ridge", "Ridge tent", "A tent one can stand up in, beds along both sides, its flaps tied back.", RidgeTent)
				.InPlaceOf("TentMedium").Size(7f, 9f, 4f).Budget(12000).Walked().Tick("Furnished", true, "Beds, a chest and a lantern inside."));
			list.Add(new StructureType("camp.tent-bell", "Bell tent", "Round, on one pole; eight sleep in it with their feet to the middle.", BellTent)
				.Size(9f, 9f, 5f).Budget(14000).Walked().Tick("Furnished", true, "Beds round the pole and arms leaning on it."));
			list.Add(new StructureType("camp.pavilion", "Pavilion", "A lord's tent, striped and scalloped, a pennant on its pole: a table with maps, a bed with a carpet before it.", Pavilion)
				.InPlaceOf("TentLarge").Size(11f, 11f, 8f).Budget(22000).Walked()
				.Choice("Used by", new[] { "A commander", "A healer", "Feasting guests" }, -1, "What stands in it."));
			list.Add(new StructureType("camp.yurt", "Yurt", "Felt over a lattice, a painted door, a hearth under the open crown. Two hours to put up, warm for a winter.", Yurt)
				.In("steppe", "cold", "desert", "mountain", "arid").Size(10f, 9f, 5f).Budget(20000).Walked());
			list.Add(new StructureType("camp.tipi", "Tipi", "Painted hides on a cone of long poles, its smoke flaps turned from the wind.", Tipi)
				.In("steppe", "temperate", "meadow", "cold", "forest").Size(7f, 7f, 6f).Budget(8000).Tick("Yard", true, "A drying rack and a hide frame beside it."));
			list.Add(new StructureType("camp.black-tent", "Black tent", "Long strips of goat hair on nine poles, low against the wind, its whole front open to guests.", BlackTent)
				.In("desert", "arid", "steppe", "mediterranean").Size(12f, 11f, 4f).Budget(16000).Walked());
			list.Add(new StructureType("camp.war-tent", "War chief's tent", "Hides on bent poles between two great tusks. Inside: a seat of bones, a fire, a map scratched on skin.", WarTent)
				.In("blight", "volcanic", "steppe", "mountain", "cold", "swamp").Size(9f, 9f, 7f).Budget(22000).Walked());
			list.Add(new StructureType("camp.lean-to", "Lean-to", "A slanting roof of boughs, hides, canvas or thatch, a fire before it that warms the sleeper.", LeanTo)
				.InPlaceOf("LeanTo").Size(5f, 6f, 3f).Budget(8000)
				.Choice("Cover", new[] { "Boughs", "Hides", "Canvas", "Thatch" }, -1, "What it is made of.").Tick("Fire", true, "A fire before it."));
			list.Add(new StructureType("camp.bark-shelter", "Bark shelter", "Saplings bent into a vault and shingled with bark.", BarkShelter)
				.In("temperate", "forest", "swamp", "jungle", "cold", "elven").Size(7f, 8f, 3f).Budget(12000).Walked());
			list.Add(new StructureType("camp.pole-hut", "Pole hut", "A cone of poles packed with turf: burners, herders and hermits live in such.", PoleHut)
				.In("temperate", "forest", "cold", "mountain", "highland").Size(7f, 7f, 4f).Budget(9000));
			list.Add(new StructureType("camp.snow-house", "Snow house", "A dome of cut snow with a window of clear ice.", SnowHouse)
				.In("ice", "cold", "tundra").Size(8f, 8f, 3f).Budget(9000).Wears("ice"));
		}

		private static void One(StructureBuild b, Enum part, Facing facing)
		{
			b.Add(part, 0f, 0f, 0f, 0f, facing);
			if (b.Chance(0.5f)) b.Add(PieceRole.Sacks, 1.35f, 0f, 0.4f, 80f, Facing.Any, V(0.6f, 0.6f, 0.6f));
		}

		private static void RidgeTent(StructureBuild b)
		{
			b.Add(CampPart.TentRidge, 0f, 0f, 0f);
			if (!b.Tick("Furnished")) return;
			b.Add(CampPart.Bedroll, -0.95f, 0f, -0.75f);
			b.Add(CampPart.Bedroll, 0.95f, 0f, -0.75f);
			b.Add(PieceRole.Chest, 0f, 0f, -1.6f);
			b.Goal("the beds", V(0.35f, 0f, -0.4f), 0.5f);
			b.Add(PieceRole.Crate, 2.2f, 0f, 1.2f, b.Random.Between(0f, 40f), Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void BellTent(StructureBuild b)
		{
			b.Add(CampPart.TentBell, 0f, 0f, 0f);
			if (!b.Tick("Furnished")) return;
			for (int i = 0; i < 5; i++) b.Add(CampPart.Bedroll, On(80f + i * 50f, 1.62f), 80f + i * 50f + 180f, Facing.Any, V(0.85f, 1f, 0.95f));
			b.Goal("the middle", V(0.45f, 0f, 0.35f), 0.5f);
			b.Add(PieceRole.Barrel, 3.2f, 0f, 2f, 0f, Facing.Any, V(0.9f, 0.9f, 0.9f));
		}

		private static void Pavilion(StructureBuild b)
		{
			b.Add(CampPart.Pavilion, 0f, 0f, 0f);
			b.Swaying(PieceRole.Banner, V(0f, 6.9f, 0f), 0f, 5f, null, 0.3f, Facing.Any, V(0.5f, 0.6f, 0.5f));
			switch (b.Choice("Used by"))
			{
				case "A healer":
					for (int i = 0; i < 3; i++) b.Add(CampPart.Bedroll, On(110f + i * 50f, 2f), 290f + i * 50f);
					b.Add(WorksPart.AlchemyBench, On(255f, 2.85f), 75f, Facing.Any, V(0.85f, 0.95f, 0.85f));
					b.Add(PieceRole.Barrel, On(65f, 2.7f), 0f);
					break;
				case "Feasting guests":
					b.Add(PieceRole.LongTable, On(150f, 1.55f), 60f, Facing.Any, V(0.8f, 1f, 1f));
					b.Add(PieceRole.Bench, On(150f, 2.5f), 330f, Facing.Any, V(0.9f, 1f, 1f));
					b.Add(PieceRole.Barrel, On(255f, 2.6f), 0f);
					b.Add(PieceRole.Barrel, On(275f, 2.65f), 40f);
					b.Add(PieceRole.Bench, On(222f, 2.5f), 42f, Facing.Any, V(0.8f, 1f, 1f));
					break;
				default:
					b.Add(CampPart.MapTable, On(270f, 1.65f), 90f);
					b.Add(PieceRole.Chest, On(180f, 2.55f), 0f);
					b.Add(CampPart.Bedroll, On(125f, 1.85f), 300f, Facing.Any, V(1.1f, 1.2f, 1f));
					b.Add(PieceRole.WeaponRack, On(70f, 2.65f), 250f);
					b.Add(PieceRole.Stool, On(225f, 2f), 0f);
					break;
			}
			b.Goal("the pole", V(0.4f, 0f, 0.75f), 0.6f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 1.75f, 0f, 4.1f);
		}

		private static void Yurt(StructureBuild b)
		{
			b.Add(CampPart.Yurt, 0f, 0f, 0f);
			b.Add(CampPart.HearthRing, 0f, 0f, 0.1f, b.Random.Between(0f, 360f), Facing.Any, V(0.78f, 0.78f, 0.78f));
			b.Add(CampPart.Bedroll, On(100f, 2f), 10f, Facing.Any, V(1f, 1.2f, 0.95f));
			b.Add(CampPart.Bedroll, On(260f, 2f), 350f, Facing.Any, V(1f, 1.2f, 0.95f));
			b.Add(PieceRole.Chest, On(180f, 2.45f), 0f);
			b.Add(PieceRole.Chest, On(214f, 2.4f), 34f, Facing.Any, V(0.9f, 0.9f, 0.9f));
			b.Add(PieceRole.Barrel, On(62f, 2.45f), 0f, Facing.Any, V(0.75f, 0.8f, 0.75f));
			b.Goal("the hearth", V(0f, 0f, 1.45f), 0.4f);
			b.Goal("the back", V(0.4f, 0f, -1.4f), 0.6f);
			if (b.Chance(0.6f)) b.Add(MarketPart.Cart, 4f, 0f, 0.6f, b.Random.Between(-20f, 20f), Facing.Cloth, V(0.8f, 0.8f, 0.8f));
			b.Add(MarketPart.MarkerPost, -2.6f, 0f, 3.5f);
		}

		private static void Tipi(StructureBuild b)
		{
			b.Add(CampPart.Tipi, 0f, 0f, 0f, b.Random.Between(-15f, 15f));
			if (!b.Tick("Yard")) return;
			b.Add(CampPart.HideFrame, 2.7f, 0f, 2f, 215f + b.Random.Between(-15f, 15f), Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(MarketPart.Basket, -1.9f, 0f, 2.3f);
		}

		private static void BlackTent(StructureBuild b)
		{
			b.Add(CampPart.BlackTent, 0f, 0f, 0f);
			b.Add(PieceRole.Chest, 2.4f, 0f, 0.5f, 270f);
			b.Add(PieceRole.Sacks, -2.5f, 0f, 0.9f, 90f);
			b.Goal("the guests' side", V(1.2f, 0f, 0.2f), 0.7f);
			b.Add(CampPart.HearthRing, -1.1f, 0f, 3.8f, b.Random.Between(0f, 360f), Facing.Any, V(0.75f, 0.75f, 0.75f));
			b.Add(FarmPart.Buckets, -3.2f, 0f, 3.5f, 30f);
		}

		private static void WarTent(StructureBuild b)
		{
			b.Add(CampPart.WarTent, 0f, 0f, 0f);
			b.Add(CampPart.FireRing, 0f, 0f, 0.35f, 90f, Facing.Any, V(0.75f, 0.75f, 0.75f));
			b.Add(PieceRole.Bench, 0f, 0f, -2.25f, 0f, Facing.Any, V(0.75f, 1.1f, 1f));
			b.Add(CampPart.BonePile, 1.6f, 0f, -1.7f, 40f, Facing.Any, V(0.7f, 0.8f, 0.7f));
			b.Add(CampPart.WarDrum, -1.75f, 0f, -1.35f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(CampPart.Bedroll, On(270f, 2.15f), 350f, Facing.Any, V(0.9f, 1f, 0.8f));
			b.Goal("the chief", V(0.2f, 0f, -1.1f), 0.6f);
			b.Swaying(CampPart.Rag, V(1.95f, 2.25f, 3.75f), 30f, 5f, null, 0.3f, Facing.Bone, V(0.8f, 0.7f, 1f));
			b.Add(CampPart.SkullPole, 1.95f, 0f, 3.65f, 25f);
		}

		private static readonly Facing[] LeanCovers = { Facing.Any, Facing.Bone, Facing.Cloth, Facing.Thatch };

		private static Facing LeanCover(StructureBuild b) => LeanCovers[Math.Max(0, Array.IndexOf(new[] { "Boughs", "Hides", "Canvas", "Thatch" }, b.Choice("Cover")))];

		private static void LeanTo(StructureBuild b)
		{
			b.Add(CampPart.LeanTo, 0f, 0f, 0f, 0f, LeanCover(b));
			b.Add(CampPart.Bedroll, 0f, 0f, -0.65f, 90f);
			if (b.Tick("Fire")) b.Add(CampPart.FireRing, 0.2f, 0f, 1.75f, b.Random.Between(-30f, 30f), Facing.Any, V(0.85f, 0.85f, 0.85f));
		}

		private static void BarkShelter(StructureBuild b)
		{
			b.Add(CampPart.BarkShelter, 0f, 0f, 0f);
			b.Add(CampPart.Bedroll, 0.8f, 0f, -0.5f);
			b.Add(MarketPart.Basket, -0.9f, 0f, -1.25f);
			b.Goal("the bed", V(-0.1f, 0f, -0.3f), 0.5f);
			b.Add(CampPart.HearthRing, -1.8f, 0f, 3f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void PoleHut(StructureBuild b)
		{
			b.Add(CampPart.PoleHut, 0f, 0f, 0f, b.Random.Between(-10f, 10f));
			b.Add(FarmPart.ChopBlock, 1.9f, 0f, 2.3f, b.Random.Between(0f, 90f));
			b.Add(CampPart.LogSeat, -1.8f, 0f, 2.5f, b.Random.Between(-30f, 0f), Facing.Any, V(0.8f, 1f, 1f));
		}

		private static void SnowHouse(StructureBuild b)
		{
			b.Add(CampPart.Igloo, 0f, 0f, 0f);
			b.Add(MarketPart.Sled, -2.7f, 0f, 2.2f, b.Random.Between(-30f, 10f));
			if (b.Chance(0.6f)) b.Add(CampPart.DryingRack, 2.6f, 0f, 2.2f, 60f, Facing.Stone, V(0.8f, 0.8f, 0.8f));
		}

		// ── Fires and gear ──

		private static void Things(List<StructureType> list)
		{
			list.Add(new StructureType("camp.fire", "Camp fire", "A ring of stones with a fire in it, logs to sit on.", CampFire)
				.InPlaceOf("CampfireRing").Size(6f, 6f, 2f).Budget(6000).Whole("Seats", 0, 4, -1, "Logs round the fire. -1 lets the seed choose."));
			list.Add(new StructureType("camp.hearth-ring", "Slab hearth", "Flat stones on edge round a hearth that many have used, a kettle warming beside the flames.", b => b.Add(CampPart.HearthRing, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.InPlaceOf("HearthRing").Size(4f, 4f, 2f).Budget(3000));
			list.Add(new StructureType("camp.cooking-fire", "Spit roast", "Supper turning over the coals, a bench and a table for whoever cuts it up.", SpitRoast)
				.InPlaceOf("CookingFire").Size(6f, 5f, 2f).Budget(6000));
			list.Add(new StructureType("camp.cooking-tripod", "Cooking tripod", "Three poles, a chain and a kettle of something that has been on since morning.", b =>
				{
					b.Add(CampPart.Tripod, 0f, 0f, 0f, b.Random.Between(0f, 360f));
					b.Add(PieceRole.Stool, 1.3f, 0f, 0.4f, 60f);
					if (b.Chance(0.5f)) b.Add(PieceRole.Sacks, -1.35f, 0f, -0.3f, 90f, Facing.Any, V(0.7f, 0.7f, 0.7f));
				}).InPlaceOf("CookingTripod").Size(5f, 4f, 3f).Budget(5000));
			list.Add(new StructureType("camp.kazan-fire", "Hoofed brazier", "A bowl of iron on three horse's legs, as riders carry with them from camp to camp.", b => b.Add(CampPart.KazanFire, 0f, 0f, 0f, b.Random.Between(0f, 120f)))
				.In("steppe", "desert", "mountain", "volcanic").InPlaceOf("KazanFire").Size(3f, 3f, 3f).Budget(4000));
			list.Add(new StructureType("camp.splinter-light", "Splinter light", "Burning slivers of birch in an iron clip, a trough of water under them for the embers.", b => b.Add(CampPart.Svetets, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.In("cold", "ice", "forest", "temperate").InPlaceOf("Svetets").Size(2f, 2f, 2f).Budget(1500));
			list.Add(new StructureType("camp.hide-rack", "Hide rack", "Skins laced into frames, scraped and left to the wind.", HideRack)
				.InPlaceOf("HideRack").Size(8f, 5f, 3f).Budget(8000).Whole("Frames", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.drying-rack", "Drying rack", "Strips of meat or split fish on poles, above a smoulder that keeps the flies away.", DryingRack)
				.InPlaceOf("DryingRack").Size(7f, 5f, 3f).Budget(9000).Choice("Catch", new[] { "Meat", "Fish" }, -1, "What hangs on it.").Whole("Racks", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.bedroll", "Bedroll", "Somebody slept here, and not long ago.", b => b.Add(CampPart.Bedroll, 0f, 0f, 0f, b.Random.Between(-8f, 8f)))
				.InPlaceOf("Bedroll").Size(3f, 3f, 1f).Budget(1500));
			list.Add(new StructureType("camp.cage", "Prisoner cage", "Poles lashed into a cage, straw on its floor, a bucket.", Cage)
				.Size(6f, 5f, 4f).Budget(8000).Whole("Cages", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.supply-dump", "Supply dump", "Chests, sacks and casks under canvas, tied down for the night.", SupplyDump)
				.Size(9f, 7f, 3f).Budget(14000).Whole("Piles", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.archery-butts", "Archery butts", "Straw targets on easels, a rope to shoot from, a barrel of arrows.", Butts)
				.Size(10f, 14f, 3f).Budget(9000).Whole("Targets", 2, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.lookout", "Lookout", "Four legs, a deck and a ladder: whoever has the watch sees riders an hour before they come.", Lookout)
				.Size(5f, 8f, 9f).Budget(8000).Walked().Tick("Roof", true, "A small roof over the deck."));
			list.Add(new StructureType("camp.palisade", "Palisade corner", "Sharpened logs along two sides, a walk of planks behind them to see over the points.", Palisade)
				.Size(15f, 15f, 5f).Budget(30000).Whole("Length", 3, 6, 0, "Lengths of 2 m to each side. 0 lets the seed choose."));
			list.Add(new StructureType("camp.palisade-gate", "Palisade gate", "A gate of split logs in a wall of stakes, a barrier drawn aside before it.", PalisadeGate)
				.Size(17f, 8f, 6f).Budget(26000).Walked()
				.Choice("Form", new[] { "Soldiers'", "Raiders'" }, -1, "Whose gate it is: with cloth, or with tusks and skulls."));
			list.Add(new StructureType("camp.totem", "War totem", "A trunk hacked into three faces, bones and drums at its foot.", Totem)
				.In("blight", "swamp", "jungle", "volcanic", "steppe", "cold").Size(8f, 6f, 5f).Budget(12000));
			list.Add(new StructureType("camp.goblin-hovel", "Goblin hovel", "Mud, sticks and stolen boards under a hat of thatch that has slipped.", b =>
				{
					b.Add(CampPart.GoblinHut, 0f, 0f, 0f);
					b.Add(CampPart.BonePile, 2.2f, 0f, 1.9f, b.Random.Between(0f, 360f), Facing.Any, V(0.7f, 0.7f, 0.7f));
					if (b.Chance(0.6f)) b.Add(CampPart.SkullPole, -1.7f, 0f, 2.3f, 0f, Facing.Any, V(0.8f, 0.75f, 0.8f));
				}).In("swamp", "blight", "forest", "temperate", "volcanic", "jungle").Size(8f, 7f, 5f).Budget(9000));
		}

		private static void CampFire(StructureBuild b)
		{
			int seats = b.Whole("Seats");
			if (seats < 0) seats = b.Random.Range(5);
			b.Add(CampPart.FireRing, 0f, 0f, 0f, b.Random.Between(0f, 360f));
			float start = b.Random.Between(0f, 360f);
			for (int i = 0; i < seats; i++)
			{
				float a = start + i * 360f / Math.Max(3, seats) + b.Random.Between(-8f, 8f);
				b.Add(CampPart.LogSeat, On(a, 1.95f), a + 180f, Facing.Any, V(0.85f, 1f, 1f));
			}
		}

		private static void SpitRoast(StructureBuild b)
		{
			b.Add(CampPart.SpitFire, 0f, 0f, 0f);
			b.Add(PieceRole.Table, 0.3f, 0f, -1.8f, b.Random.Between(-8f, 8f), Facing.Any, V(0.85f, 1f, 0.85f));
			b.Add(CampPart.LogSeat, -0.2f, 0f, 1.6f, 180f + b.Random.Between(-10f, 10f));
			if (b.Chance(0.6f)) b.Add(PieceRole.Barrel, -1.7f, 0f, -1.4f, 0f, Facing.Any, V(0.85f, 0.85f, 0.85f));
		}

		private static void HideRack(StructureBuild b)
		{
			int frames = b.Whole("Frames");
			for (int i = 0; i < frames; i++)
			{
				float at = i - (frames - 1) * 0.5f;
				b.Add(CampPart.HideFrame, at * 2.25f, 0f, -Math.Abs(at) * -0.35f, -at * 16f + b.Random.Between(-5f, 5f));
			}
			if (b.Chance(0.5f)) b.Add(WorksPart.HideBeam, 0.4f, 0f, 1.6f, 25f);
		}

		private static void DryingRack(StructureBuild b)
		{
			int racks = b.Whole("Racks");
			Facing catches = b.Choice("Catch") == "Fish" ? Facing.Stone : Facing.Any;
			for (int i = 0; i < racks; i++) b.Add(CampPart.DryingRack, racks == 1 ? 0f : (i - 0.5f) * 3.1f, 0f, i * 0.4f, b.Random.Between(-6f, 6f), catches);
			b.Add(MarketPart.Basket, racks == 1 ? 0.6f : 0f, 0f, 1.5f);
		}

		private static void Cage(StructureBuild b)
		{
			int cages = b.Whole("Cages");
			for (int i = 0; i < cages; i++) b.Add(CampPart.Cage, (i - (cages - 1) * 0.5f) * 2.6f, 0f, 0f, b.Random.Between(-5f, 5f));
			b.Add(PieceRole.Stool, cages * 1.3f - 0.2f, 0f, 1.9f);
		}

		private static void SupplyDump(StructureBuild b)
		{
			int piles = b.Whole("Piles");
			for (int i = 0; i < piles; i++) b.Add(CampPart.SupplyPile, i == 2 ? 0.3f : (i - (piles > 1 ? 0.5f : 0f)) * 3f, 0f, i == 2 ? 2f : 0f, b.Random.Between(-9f, 9f) + (i == 1 ? 180f : 0f));
			b.Add(PieceRole.Barrel, piles > 1 ? 3.4f : 1.8f, 0f, 0.7f);
			b.Add(PieceRole.Crate, piles > 1 ? -3.6f : -2f, 0f, 0.5f, 15f);
			if (piles == 3) b.Add(MarketPart.HandCart, 2.9f, 0f, 2.4f, 60f);
		}

		private static void Butts(StructureBuild b)
		{
			int targets = b.Whole("Targets");
			for (int i = 0; i < targets; i++) b.Add(CampPart.ArrowTarget, (i - (targets - 1) * 0.5f) * 2.1f, 0f, -5f, b.Random.Between(-5f, 5f));
			b.Run(PieceRole.Fence, V(-targets * 0.9f, 0f, 5f), V(targets * 0.9f, 0f, 5f), Cell, Facing.Any, PieceRole.FencePost, PieceRole.FencePost);
			b.Add(PieceRole.WeaponRack, targets * 0.9f + 1f, 0f, 5.2f, 200f);
		}

		private static void Lookout(StructureBuild b)
		{
			b.Add(CampPart.LookoutDeck, 0f, 0f, 0f);
			// A steep stair of logs up the open side.
			b.Add(PieceRole.StairOpen, 0f, 0f, -5.25f, 180f, Facing.Any, V(0.55f, 1f, 1f));
			b.Storey = 1;
			b.Goal("the deck", V(0f, 3.2f, 0f), 0.6f);
			if (b.Tick("Roof")) using (b.At(0f, 3.2f, 0f))
			{
				for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Add(FarmPart.LinePost, k * 1.12f, 0f, s * 1.12f, 0f, Facing.Any, V(1f, 1.15f, 1f));
				b.Roof(V(0f, 2.34f, 0f), 1, 1, RoofForm.Hip, 0.8f, Facing.Thatch);
			}
			b.Storey = 0;
			b.Add(PieceRole.Barrel, 2f, 0f, 0.4f, 0f, Facing.Any, V(0.85f, 0.85f, 0.85f));
		}

		private static void Palisade(StructureBuild b)
		{
			int length = b.Whole("Length");
			float reach = length * 2f, half = length - 0.5f;
			using (b.At(-half, 0f, half))
			{
				b.Run(CampPart.Palisade, V(0f, 0f, 0f), V(reach, 0f, 0f), 2f);
				b.Run(CampPart.Palisade, V(0f, 0f, -reach), V(0f, 0f, 0f), 2f);
				b.Add(CampPart.SpearStack, 2.4f, 0f, -2.4f);
				b.Add(CampPart.SpikeBarrier, reach * 0.5f, 0f, 1.5f, b.Random.Between(-8f, 8f));
				if (b.Chance(0.5f)) b.Add(CampPart.SupplyPile, reach - 2f, 0f, -1.2f, 180f);
			}
		}

		private static void PalisadeGate(StructureBuild b)
		{
			bool wild = b.Choice("Form") == "Raiders'";
			b.Add(CampPart.PalisadeGate, 0f, 0f, 0f, 0f, wild ? Facing.Bone : Facing.Any);
			b.Run(CampPart.Palisade, V(-8f, 0f, 0f), V(-2f, 0f, 0f), 2f);
			b.Run(CampPart.Palisade, V(2f, 0f, 0f), V(8f, 0f, 0f), 2f);
			b.Goal("inside", V(0f, 0f, -2.4f), 0.7f);
			b.Street(V(0f, 0f, 3.2f));
			b.Add(CampPart.SpikeBarrier, 3.6f, 0f, 2.2f, 25f);
			b.Add(CampPart.SpikeBarrier, -3.9f, 0f, 2f, -20f);
			if (wild) { b.Add(CampPart.SkullPole, -6.4f, 0f, 1f); b.Add(CampPart.SkullPole, 6.4f, 0f, 1f); }
			else for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 2.3f, 0f, 0.95f);
		}

		private static void Totem(StructureBuild b)
		{
			b.Add(CampPart.Totem, 0f, 0f, -0.6f, b.Random.Between(-8f, 8f));
			b.Add(CampPart.BonePile, 0.2f, 0f, 1f, b.Random.Between(0f, 360f), Facing.Any, V(0.9f, 1f, 0.9f));
			b.Add(CampPart.WarDrum, -1.9f, 0f, 0.4f, b.Random.Between(0f, 360f));
			if (b.Chance(0.7f)) b.Add(CampPart.WarDrum, 2f, 0f, 0.2f, b.Random.Between(0f, 360f), Facing.Any, V(0.75f, 0.75f, 0.75f));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 3f, 0f, 1.2f);
		}
	}
}
