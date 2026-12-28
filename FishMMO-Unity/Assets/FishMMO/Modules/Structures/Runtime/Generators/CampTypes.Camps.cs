using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Whole camps: tents about a fire, and everything their people brought.</summary>
	internal static partial class CampTypes
	{
		private static void Camps(List<StructureType> list)
		{
			list.Add(new StructureType("camp.bandits", "Bandit camp", "Lean-tos about a fire, a cage, a chest that belonged to somebody else and one who watches from a deck.", Bandits)
				.Size(18f, 17f, 8f).Budget(70000, 17).Walked().Whole("Shelters", 2, 4, 0, "0 lets the seed choose.")
				.Tick("Lookout", true, "The watcher's deck.").Tick("Cage", true, "A cage for whoever may be worth a ransom."));
			list.Add(new StructureType("camp.army", "Army camp", "Tents in lines with a lane between them, spears stacked, a banner before the captain's pavilion.", Army)
				.Size(25f, 32f, 8f).Budget(140000, 14).Walked().Whole("Tents", 2, 4, 0, "To each side of the lane. 0 lets the seed choose.")
				.Tick("Pavilion", true, "The captain's tent at the head of the lane."));
			list.Add(new StructureType("camp.hunters", "Hunters' camp", "A tent and a lean-to, meat drying, hides on frames, a boar on the spit.", Hunters)
				.In("temperate", "forest", "cold", "mountain", "steppe", "jungle", "swamp", "tundra").Size(14f, 14f, 4f).Budget(50000).Walked());
			list.Add(new StructureType("camp.dig-site", "Dig site", "Squares cut into the ground between cords; under the clay a floor that somebody laid a thousand years ago.", DigSite)
				.InPlaceOf("DigSite").Size(17f, 13f, 4f).Budget(40000).Whole("Trenches", 1, 4, 0, "0 lets the seed choose.").Tick("Canopy", true, "A canvas roof over the best find."));
			list.Add(new StructureType("camp.dig-camp", "Diggers' camp", "A tent for the finds with a table before it, a sieve, tents to sleep in.", DigCamp)
				.InPlaceOf("DigCamp").Size(15f, 14f, 5f).Budget(50000, 15).Walked());
			list.Add(new StructureType("camp.explorers", "Explorers' camp", "A ridge tent, a map held down with a candle, a kettle on, the wagon packed for an early start.", Explorers)
				.Size(15f, 14f, 5f).Budget(50000, 14).Walked());
			list.Add(new StructureType("camp.goblins", "Goblin camp", "Hovels leaning on each other round a stew, a totem, bones, rags on poles. The drum is for when somebody comes.", Goblins)
				.In("swamp", "blight", "forest", "volcanic", "jungle", "temperate", "underground").Size(19f, 18f, 6f).Budget(70000).Walked().Whole("Hovels", 2, 5, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.orc-war-camp", "Orc war camp", "Stakes and a gate of tusks round the chief's tent, a fire to roast an ox on, drums, a cage.", Orcs)
				.In("blight", "volcanic", "steppe", "mountain", "cold", "swamp").Size(25f, 25f, 7f).Budget(150000, 14).Walked().Tick("Palisade", true, "The ring of stakes and its gate."));
			list.Add(new StructureType("camp.riders", "Riders' camp", "Yurts with their doors to the fire, a hoofed brazier, carts, a rack for the herd's hay.", Riders)
				.In("steppe", "desert", "cold", "arid", "mountain").Size(24f, 20f, 5f).Budget(80000).Walked().Whole("Yurts", 2, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.desert", "Desert camp", "Black tents to one side of the fire, carpets, water skins, a heap of saddlebags.", Desert)
				.In("desert", "arid", "mediterranean").Size(27f, 18f, 5f).Budget(60000).Walked().Whole("Tents", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("camp.pilgrims", "Wayside camp", "Two small tents and a fire where the road was longer than the day.", Wayside)
				.Size(11f, 10f, 3f).Budget(20000).Whole("Tents", 1, 3, 0, "0 lets the seed choose."));
		}

		private static void Bandits(StructureBuild b)
		{
			int shelters = b.Whole("Shelters");
			b.Add(CampPart.Tripod, 0f, 0f, 0f, b.Random.Between(0f, 360f));
			for (int i = 0; i < 3; i++) b.Add(CampPart.LogSeat, On(45f + i * 105f, 2f), 225f + i * 105f, Facing.Any, V(0.85f, 1f, 1f));
			for (int i = 0; i < shelters; i++)
			{
				// Backs to the woods, faces to the fire.
				float a = 180f + (i - (shelters - 1) * 0.5f) * 46f, far = b.Random.Between(5.2f, 5.7f);
				bool tent = i % 3 == 1;
				b.Add(tent ? CampPart.TentSmall : CampPart.LeanTo, On(a, far), a + 180f + b.Random.Between(-12f, 12f), tent ? Facing.Any : b.Random.Pick(LeanCovers));
				b.Add(CampPart.Bedroll, On(a, far + (tent ? 0f : 0.65f)), a + (tent ? 180f : 90f), Facing.Any, V(0.8f, 0.9f, 0.9f));
			}
			b.Goal("the fire", On(200f, 3.1f), 0.6f);
			b.Add(PieceRole.Chest, On(262f, 3.6f), 80f);
			b.Add(CampPart.SupplyPile, On(75f, 5.9f), 250f);
			if (b.Tick("Lookout"))
			{
				using (b.At(-6f, 0f, 3.4f, 90f))
				{
					b.Add(CampPart.LookoutDeck, 0f, 0f, 0f);
					b.Add(PieceRole.Ladder, 0f, 0f, -1.85f, 180f);
				}
			}
			if (b.Tick("Cage")) b.Add(CampPart.Cage, 5.8f, 0f, -1.9f, 280f);
			b.Swaying(CampPart.Rag, V(2.6f, 2.55f, 5f), 10f, 5f, null, 0.3f, Facing.Bone, V(0.8f, 0.8f, 1f));
			b.Add(CampPart.SkullPole, 2.6f, 0f, 4.88f, 10f);
			b.Add(CampPart.ArrowTarget, -2.5f, 0f, 6.3f, 200f);
		}

		private static void Army(StructureBuild b)
		{
			int tents = b.Whole("Tents");
			bool chief = b.Tick("Pavilion");
			float front = tents * 5f * 0.5f + (chief ? 2.5f : 0f);
			for (int i = 0; i < tents; i++) for (int k = -1; k <= 1; k += 2)
			{
				float z = front - 2.5f - i * 5f;
				b.Add(CampPart.TentRidge, k * 5.2f, 0f, z, -k * 90f);
				for (int e = -1; e <= 1; e += 2) b.Add(CampPart.Bedroll, k * 5.9f, 0f, z + e * 0.95f, -k * 90f);
				if (i % 2 == 0) b.Add(CampPart.SpearStack, k * 2.4f, 0f, z - 2.4f, b.Random.Between(0f, 360f));
				else b.Add(PieceRole.Brazier, k * 2.3f, 0f, z - 2.4f);
			}
			b.Goal("the lane", V(0f, 0f, front - tents * 5f + 1f), 0.8f);
			// Two poles with the colors where the lane begins.
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(PieceRole.Flagpole, k * 1.7f, 0f, front + 0.4f, 0f, Facing.Any, V(0.9f, 0.9f, 0.9f));
				b.Swaying(PieceRole.Flag, V(k * 1.7f, 3.6f, front + 0.4f), b.Random.Between(-20f, 20f), 7f, V(0f, 1f, 0f), 0.25f, Facing.Any, V(0.9f, 0.9f, 0.9f));
			}
			if (!chief)
			{
				b.Add(CampPart.SupplyPile, 0f, 0f, front - tents * 5f - 1f);
				return;
			}
			using (b.At(0f, 0f, front - tents * 5f - 4f))
			{
				b.Add(CampPart.Pavilion, 0f, 0f, 0f);
				b.Add(CampPart.MapTable, On(180f, 1.75f), 0f);
				b.Add(PieceRole.WeaponRack, On(262f, 2.65f), 82f);
				b.Add(PieceRole.Chest, On(98f, 2.6f), 278f);
				b.Goal("the captain", V(0.9f, 0f, 0.6f), 0.6f);
				b.Swaying(PieceRole.Flag, V(0f, 5.35f, 0f), 30f, 7f, V(0f, 1f, 0f), 0.25f, Facing.Any, V(0.7f, 0.7f, 0.7f));
			}
		}

		private static void Hunters(StructureBuild b)
		{
			b.Add(CampPart.SpitFire, 0f, 0f, 0f, b.Random.Between(-15f, 15f));
			b.Add(CampPart.LogSeat, 0f, 0f, 1.75f, 180f);
			b.Add(CampPart.LogSeat, -0.2f, 0f, -1.75f);
			b.Add(CampPart.TentSmall, On(140f, 4.8f), 320f, b.Is("cold", "ice", "steppe") ? Facing.Bone : Facing.Any);
			b.Add(CampPart.LeanTo, On(205f, 4.9f), 25f, b.Random.Pick(Facing.Any, Facing.Bone));
			b.Add(CampPart.Bedroll, On(205f, 5.55f), 115f);
			b.Add(CampPart.DryingRack, On(275f, 4.7f), 95f);
			b.Add(CampPart.HideFrame, On(318f, 4.9f), 138f);
			b.Add(CampPart.HideFrame, On(63f, 4.9f), 243f);
			b.Add(WorksPart.HideBeam, On(80f, 3.2f), 200f);
			b.Add(CampPart.ArrowTarget, On(30f, 5.7f), 210f);
			b.Add(FarmPart.ChopBlock, On(110f, 3.5f), 40f);
			b.Goal("the fire", V(1.6f, 0f, 0.6f), 0.6f);
		}

		private static void DigSite(StructureBuild b)
		{
			int trenches = b.Whole("Trenches");
			var at = new[] { V(-1.8f, 0f, -1.9f), V(1.8f, 0f, -1.9f), V(1.8f, 0f, 1.7f), V(-1.8f, 0f, 1.7f) };
			int find = b.Random.Range(trenches);
			for (int i = 0; i < trenches; i++)
			{
				b.Add(CampPart.DigTrench, at[i], 0f, i == find ? Facing.Any : i % 2 == 1 ? Facing.Bone : Facing.Any);
				b.Lower(at[i].x - 1.3f, at[i].z - 1.3f, at[i].x + 1.3f, at[i].z + 1.3f, 0.5f);
			}
			if (b.Tick("Canopy"))
			{
				// Four poles and a sheet keep the rain off.
				using (b.At(at[find]))
				{
					for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Add(FarmPart.LinePost, k * 1.62f, 0f, s * 1.62f, 0f, Facing.Any, V(1f, s > 0 ? 1.3f : 1.1f, 1f));
					b.Add(MarketPart.Fly, 0f, 2.42f, 0f);
				}
			}
			b.Add(CampPart.Sieve, 4.9f, 0f, 0.3f, b.Random.Between(0f, 360f));
			b.Add(CampPart.FindsTable, -5f, 0f, -0.8f, 80f);
			b.Add(MarketPart.HandCart, 4.4f, 0f, 3.3f, b.Random.Between(100f, 160f));
			b.Add(WorksPart.SpoilHeap, 5.2f, 0f, -2.8f, 80f, Facing.Any, V(0.9f, 0.8f, 0.9f));
			b.Add(PieceRole.Crate, -4.7f, 0f, 1.6f, 15f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(PieceRole.Barrel, -5.2f, 0f, 2.5f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void DigCamp(StructureBuild b)
		{
			b.Add(CampPart.TentRidge, -3.2f, 0f, -2.4f, 20f);
			b.Add(CampPart.FindsTable, -1.7f, 0f, 1.6f, 15f);
			b.Add(PieceRole.Crate, On(200f, 4.9f), 25f);
			for (int i = 0; i < 2; i++) b.Add(CampPart.TentSmall, 2.4f + i * 2.9f, 0f, -3.2f + i * 1.6f, -20f - i * 25f);
			b.Add(CampPart.FireRing, 1.9f, 0f, 1.1f, b.Random.Between(0f, 360f));
			b.Add(CampPart.LogSeat, 1.9f, 0f, 2.9f, 180f);
			b.Add(CampPart.Sieve, 5.2f, 0f, 2.4f, b.Random.Between(0f, 360f));
			b.Add(CampPart.MapTable, -4.9f, 0f, 2.6f, 60f);
			b.Add(CampPart.SupplyPile, 0f, 0f, -4.4f, b.Random.Between(-10f, 10f));
			b.Goal("the finds tent", On(200f, 3.4f, 0f) + V(-1.6f, 0f, 0.6f), 0.6f);
		}

		private static void Explorers(StructureBuild b)
		{
			b.Add(CampPart.TentRidge, 0.4f, 0f, -3.4f, b.Random.Between(-6f, 6f));
			b.Add(CampPart.Bedroll, -0.5f, 0f, -4.2f);
			b.Add(CampPart.Bedroll, 1.3f, 0f, -4.2f);
			b.Add(CampPart.Tripod, 0f, 0f, 1.2f, b.Random.Between(0f, 360f));
			b.Add(CampPart.LogSeat, -0.4f, 0f, 3.1f, 180f);
			b.Add(CampPart.MapTable, 3.4f, 0f, -0.4f, 285f);
			b.Add(PieceRole.Stool, 4.4f, 0f, 0.2f);
			b.Add(MarketPart.Wagon, -4.9f, 0f, 0.4f, b.Random.Between(-15f, 15f), Facing.Cloth);
			b.Add(PieceRole.Chest, -2.6f, 0f, -1.7f, 30f);
			b.Add(CampPart.SupplyPile, 4f, 0f, 3f, 240f);
			b.Goal("the fire", V(1.5f, 0f, 1.4f), 0.6f);
		}

		private static void Goblins(StructureBuild b)
		{
			int hovels = b.Whole("Hovels");
			b.Add(CampPart.SpitFire, 0f, 0f, 0f, b.Random.Between(0f, 180f));
			for (int i = 0; i < hovels; i++)
			{
				float a = 180f + (i - (hovels - 1) * 0.5f) * 52f + b.Random.Between(-3f, 3f), size = b.Random.Between(0.9f, 1.15f);
				b.Add(CampPart.GoblinHut, On(a, 5.9f + b.Random.Between(0f, 0.4f)), a + 180f + b.Random.Between(-18f, 18f), Facing.Any, V(size, size, size));
			}
			b.Goal("the stew", V(0f, 0f, 1.4f), 0.6f);
			b.Add(CampPart.Totem, On(24f, 5.6f), 24f, Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(CampPart.WarDrum, On(345f, 5f), 0f);
			b.Add(CampPart.BonePile, On(270f, 2.9f), b.Random.Between(0f, 360f));
			b.Add(CampPart.BonePile, On(75f, 3.3f), b.Random.Between(0f, 360f), Facing.Any, V(0.8f, 0.8f, 0.8f));
			foreach (float a in new[] { 318f, 52f })
			{
				b.Add(CampPart.SkullPole, On(a, 6.6f), a);
				b.Swaying(CampPart.Rag, On(a, 6.72f, 1.92f), a, 6f, null, 0.35f, Facing.Bone, V(0.85f, 0.75f, 1f));
			}
			b.Add(CampPart.SpikeBarrier, On(5f, 7.3f), 5f);
			b.Add(PieceRole.Crate, On(100f, 3.4f), 20f, Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void Orcs(StructureBuild b)
		{
			using (b.At(0f, 0f, -4.6f))
			{
				b.Add(CampPart.WarTent, 0f, 0f, 0f);
				b.Add(CampPart.FireRing, 0f, 0f, 0.35f, 90f, Facing.Any, V(0.75f, 0.75f, 0.75f));
				b.Add(PieceRole.Bench, 0f, 0f, -2.25f, 0f, Facing.Any, V(0.75f, 1.1f, 1f));
				b.Add(CampPart.BonePile, 1.6f, 0f, -1.7f, 40f, Facing.Any, V(0.7f, 0.8f, 0.7f));
				b.Goal("the chief", V(0.2f, 0f, -1.1f), 0.6f);
			}
			b.Add(CampPart.SpitFire, 0f, 0f, 2.3f);
			b.Add(CampPart.LogSeat, 1.95f, 0f, 2.4f, 270f);
			b.Add(CampPart.LogSeat, -1.95f, 0f, 2.4f, 90f);
			b.Add(CampPart.WarDrum, 3.6f, 0f, -1.7f);
			b.Add(CampPart.WarDrum, 4.8f, 0f, -1.2f, 40f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(CampPart.Cage, -6.6f, 0f, -0.4f, 80f);
			b.Add(CampPart.SpearStack, 5.6f, 0f, 2.6f);
			b.Add(CampPart.LeanTo, 7.2f, 0f, -3.9f, 290f, Facing.Bone);
			b.Add(CampPart.LeanTo, -6.2f, 0f, -5.4f, 50f, Facing.Bone);
			b.Add(CampPart.Totem, -5.2f, 0f, 5.2f, 20f);
			b.Add(CampPart.BonePile, 4.4f, 0f, 5.2f, b.Random.Between(0f, 360f));
			if (!b.Tick("Palisade")) return;
			// Eight sides of stakes, the gate of tusks in the one to the street.
			const float r = 10.4f, side = 2f * r * 0.41421f;
			b.Street(V(0f, 0f, r + 1.6f));
			for (int i = 0; i < 8; i++) using (b.At(0f, 0f, 0f, i * 45f))
			{
				if (i > 0) { b.Run(CampPart.Palisade, V(-side * 0.5f, 0f, r), V(side * 0.5f, 0f, r), 2f); continue; }
				b.Add(CampPart.PalisadeGate, 0f, 0f, r, 0f, Facing.Bone);
				b.Run(CampPart.Palisade, V(-side * 0.5f, 0f, r), V(-2f, 0f, r), 2f);
				b.Run(CampPart.Palisade, V(2f, 0f, r), V(side * 0.5f, 0f, r), 2f);
			}
		}

		private static void Riders(StructureBuild b)
		{
			int yurts = b.Whole("Yurts");
			b.Add(CampPart.KazanFire, 0f, 0f, 1.5f, b.Random.Between(0f, 120f));
			for (int i = 0; i < yurts; i++)
			{
				float a = 180f + (i - (yurts - 1) * 0.5f) * 62f;
				using (b.At(On(a, 7.4f) + V(0f, 0f, 1.5f), a + 180f))
				{
					b.Add(CampPart.Yurt, 0f, 0f, 0f);
					b.Add(CampPart.HearthRing, 0f, 0f, 0.1f, 0f, Facing.Any, V(0.78f, 0.78f, 0.78f));
					b.Add(CampPart.Bedroll, On(100f, 2f), 10f, Facing.Any, V(1f, 1.2f, 0.95f));
					b.Add(PieceRole.Chest, On(200f, 2.4f), 20f);
					b.Goal("a hearth", V(0f, 0f, 1.45f), 0.4f);
				}
			}
			b.Add(MarketPart.Cart, On(95f, 6.6f), 20f, Facing.Cloth);
			b.Add(MarketPart.Cart, On(268f, 6.4f), 160f, Facing.Thatch);
			for (int i = 0; i < 4; i++) b.Add(MarketPart.MarkerPost, -3f + i * 2f, 0f, 5.2f);
			b.Add(FarmPart.Trough, 1.9f, 0f, 6.3f, 0f, Facing.Board);
			b.Add(CampPart.LogSeat, -1.9f, 0f, 1.5f, 90f);
			b.Add(CampPart.LogSeat, 1.9f, 0f, 1.7f, 270f);
		}

		private static void Desert(StructureBuild b)
		{
			int tents = b.Whole("Tents");
			for (int i = 0; i < tents; i++)
			{
				float x = tents == 1 ? 0f : (i - 0.5f) * 12f;
				using (b.At(x, 0f, -3f, tents == 1 ? 0f : i == 0 ? 14f : -14f))
				{
					b.Add(CampPart.BlackTent, 0f, 0f, 0f);
					b.Add(PieceRole.Chest, 2.4f, 0f, 0.5f, 270f);
					b.Add(PieceRole.Sacks, -2.5f, 0f, 0.9f, 90f);
					b.Goal("a guest's place", V(1.2f, 0f, 0.2f), 0.7f);
				}
			}
			b.Add(CampPart.HearthRing, 0f, 0f, 3.4f, b.Random.Between(0f, 360f));
			for (int k = -1; k <= 1; k += 2) b.Add(MarketPart.Blanket, k * 2.4f, 0f, 3.6f, k * 78f, Facing.Any, V(0.9f, 1f, 0.9f));
			b.Add(CampPart.SupplyPile, -4.6f, 0f, 4.4f, 60f);
			b.Add(FarmPart.Buckets, 3.9f, 0f, 5f, 20f);
			b.Add(WorksPart.PotShelf, 5.4f, 0f, 4.2f, 285f, Facing.Any, V(0.8f, 0.7f, 0.9f));
		}

		private static void Wayside(StructureBuild b)
		{
			int tents = b.Whole("Tents");
			b.Add(CampPart.FireRing, 0f, 0f, 0f, b.Random.Between(0f, 360f));
			for (int i = 0; i < tents; i++)
			{
				float a = 180f + (i - (tents - 1) * 0.5f) * 62f + b.Random.Between(-5f, 5f);
				b.Add(CampPart.TentSmall, On(a, 3.5f), a + 180f, b.Is("cold", "ice", "steppe") ? Facing.Bone : Facing.Any);
			}
			b.Add(CampPart.LogSeat, On(20f, 1.9f), 200f, Facing.Any, V(0.85f, 1f, 1f));
			b.Add(MarketPart.HandCart, On(70f, 3f), b.Random.Between(100f, 200f), Facing.Any, V(0.9f, 0.9f, 0.9f));
			b.Add(FarmPart.Buckets, On(300f, 1.9f), 40f);
		}
	}
}
