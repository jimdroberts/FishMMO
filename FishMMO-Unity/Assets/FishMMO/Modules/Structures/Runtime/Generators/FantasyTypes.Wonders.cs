using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Houses in one piece, and the things people walk a day out of their way to see.</summary>
	internal static partial class FantasyTypes
	{
		private static void AddHouses(List<StructureType> list)
		{
			list.Add(new StructureType("fantasy.mushroom-house", "Mushroom house", "Round, dry and warm under one great cap, with a stove pipe out of the top.", MushroomHouse)
				.In("swamp", "elven", "jungle", "temperate").Size(18f, 18f, 9f).Budget(60000, 18).Walked().Furnished()
				.Choice("Cap", new[] { "Red", "Brown", "Violet" }, -1, "The colour of its cap.").Whole("Young", 0, 9, 6, "Mushrooms as tall as people round it."));
			list.Add(new StructureType("fantasy.troll-den", "Troll den", "Boulders too big to move, moved. It smells of what's in the pot.", TrollDen)
				.In("mountain", "northern", "swamp", "temperate").Size(18f, 21f, 8f).Budget(45000, 18).Walked().Furnished());
			list.Add(new StructureType("fantasy.witch-hut", "Hut on legs", "It turns round when it likes to. Today it let the stair down.", WitchHut)
				.In("swamp", "northern", "blight", "temperate").Size(13f, 21f, 12f).Budget(60000, 18).Walked().Furnished().Tick("Garden", true, "What grows under it."));
			list.Add(new StructureType("fantasy.beast-maw", "Beast maw temple", "A stair, a tongue of red stone, and the dark behind the teeth.", BeastMaw)
				.In("jungle", "volcanic", "desert", "blight").InPlaceOf("JaguarMaw").Size(18f, 23f, 9f).Budget(50000, 18).Walked().Furnished());
			list.Add(new StructureType("fantasy.fairy-pavilion", "Fairy pavilion", "Six stems and one flower, open to whoever comes by moonlight.", FairyPavilion)
				.In("elven", "temperate", "jungle").Size(16f, 16f, 8f).Budget(60000, 16).Walked().Whole("Young", 0, 9, 5, "Mushrooms and lights round it."));
			list.Add(new StructureType("fantasy.root-bridge", "Living root bridge", "Taught across the stream by one family over two hundred years, a tree at either end.", RootBridge)
				.In("jungle", "elven", "swamp", "temperate").Size(16f, 31f, 12f).Budget(45000, 12).Walked().Tick("Water", true, "A stream under it.").Tick("Trees", true, "The trees it grows from."));
			list.Add(new StructureType("fantasy.goblin-slab", "Goblins' bridge", "Rough slabs over piers of piled boulders. It has held so far.", GoblinSlab)
				.In("mountain", "swamp", "temperate", "steppe").InPlaceOf("GoblinSlab").Size(4f, 36f, 5f).Budget(70000, 8).Walked().Whole("Slabs", 1, 6, 0, "How many slabs of 4 m. 0 lets the seed choose."));
		}

		private static void AddWonders(List<StructureType> list)
		{
			list.Add(new StructureType("fantasy.dragon-roost", "Dragon roost", "A crag with steps cut round it, and at the top a nest of whole trees.", DragonRoost)
				.In("mountain", "volcanic", "northern", "desert").Size(20f, 20f, 13f).Budget(45000, 14).Walked().Tick("Hoard", true, "What it sleeps on when nobody looks."));
			list.Add(new StructureType("fantasy.floating-shrine", "Floating shrine", "A piece of meadow that left, and the four chains that keep it from going further.", FloatingShrine)
				.In("elven", "mountain", "ice", "temperate").Size(18f, 23f, 13f).Budget(45000, 14).Walked().Whole("Chains", 4, 8, 6, "How many chains hold it."));
			list.Add(new StructureType("fantasy.arcane-sanctum", "Arcane sanctum", "A circle of pillars with rings of runes that never stop turning between them.", ArcaneSanctum)
				.In("elven", "ice", "desert", "mediterranean", "blight").Size(16f, 17f, 9f).Budget(45000, 12).Walked().Whole("Rings", 1, 3, 0, "How many rings turn. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.runic-gate", "Runic gate", "Two standing stones and one across them. The runes are warm on the far side.", RunicGate)
				.In("northern", "mountain", "ice", "elven", "blight").Size(16f, 17f, 7f).Budget(30000, 12).Walked().Tick("Circle", true, "Smaller stones in a ring round it."));
			list.Add(new StructureType("fantasy.rune-circle", "Rune circle", "Tall stones in a ring, awake.", RuneCircle)
				.In("northern", "temperate", "steppe", "ice", "elven").Size(18f, 18f, 7f).Budget(40000, 10).Walked().Whole("Stones", 5, 12, 0, "How many stones. 0 lets the seed choose.").Tick("Lintels", false, "Stones across the tops of them."));
			list.Add(new StructureType("fantasy.ice-spire", "Ice spire", "A needle of ice with its shards about it, or three of them.", b => Needles(b, Facing.Ice))
				.In("ice", "northern", "mountain").InPlaceOf("IceSpire").Size(16f, 16f, 20f).Budget(12000, 6).Whole("Needles", 1, 4, 0, "How many needles. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.crystal-cluster", "Crystal spires", "What grows over a vein of magic if nobody digs there.", b => Needles(b, Facing.Crystal))
				.In("elven", "mountain", "desert", "blight").Size(16f, 16f, 20f).Budget(12000, 6).Whole("Needles", 1, 4, 0, "How many needles. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.golem", "Golem", "It guards something. Nobody remembers what.", b =>
			{
				b.Add(FantasyPart.Golem, 0f, 0f, 0f, 0f, b.Whole("Form") < 0 ? b.Is("ice") ? Facing.Ice : b.Is("volcanic", "blight") ? Facing.Stone : Facing.Any : new[] { Facing.Any, Facing.Stone, Facing.Ice }[b.Whole("Form")], All(b.Number("Scale")));
			}).Size(6f, 4f, 8f).Budget(12000, 6).Choice("Form", new[] { "Field stone", "Basalt", "Ice" }, -1, "What it's made of.").Number("Scale", 0.7f, 1.8f, 1f, "How large."));
			list.Add(new StructureType("fantasy.arcane-focus", "Arcane focus", "An orb in iron claws, or a sun with its worlds, on a carved foot.", b =>
				b.Add(FantasyPart.ArcaneFocus, 0f, 0f, 0f, b.Random.Range(8) * 45f, (b.Whole("Form") < 0 ? b.Random.Range(2) : b.Whole("Form")) == 0 ? Facing.Any : Facing.Metal))
				.InPlaceOf("ArcaneFocus").Size(2f, 2f, 2.8f).Budget(5000, 5).Choice("Form", new[] { "Orb", "Orrery" }, -1, "What it holds."));
			list.Add(new StructureType("fantasy.great-crystal", "Great crystal", "Taller than a player, held up by golden claws.", b => b.Add(FantasyPart.GreatCrystal, 0f, 0f, 0f, 0f, Facing.Any, All(b.Number("Scale"))))
				.Size(4f, 4f, 8f).Budget(4000, 6).Number("Scale", 0.5f, 1.6f, 1f, "How large."));
			list.Add(new StructureType("fantasy.tenamaztli", "Three hearthstones", "Three carved stones, a clay griddle, bread on it.", b => b.Add(FantasyPart.Hearthstones, 0f, 0f, 0f, b.Random.Range(12) * 30f))
				.In("jungle", "desert", "mountain").InPlaceOf("Tenamaztli").Size(2f, 2f, 1f).Budget(4000, 8));
			list.Add(new StructureType("fantasy.orc-totem", "Clan totems", "Three faces, each angrier than the one below.", b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FantasyPart.OrcTotem, V((i - (count - 1) * 0.5f) * 2.9f, 0f, i % 2 == 0 ? 0f : -0.5f), b.Random.Between(-9f, 9f), Facing.Any, All(b.Random.Between(0.82f, 1.1f)));
			}).In("steppe", "swamp", "jungle", "blight").Size(13f, 3f, 6.4f).Budget(20000, 7).Whole("Count", 1, 4, 1, "How many."));
			list.Add(new StructureType("fantasy.skull-spikes", "Skull spikes", "A border, plainly marked.", b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FantasyPart.SkullSpike, V((i - (count - 1) * 0.5f) * 1.1f, 0f, b.Random.Between(-0.35f, 0.35f)), b.Random.Between(-35f, 35f), Facing.Any, All(b.Random.Between(0.8f, 1.15f)));
			}).In("blight", "swamp", "steppe", "volcanic").Size(9f, 2f, 3.6f).Budget(14000, 5).Whole("Count", 1, 7, 3, "How many."));
			list.Add(new StructureType("fantasy.tusk-arch", "Tusk arches", "The way to a hunter's hall, one mammoth after another.", b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FantasyPart.IceTusks, V(b.Random.Between(-0.1f, 0.1f), 0f, (i - (count - 1) * 0.5f) * 2.6f), b.Random.Between(-4f, 4f), Facing.Any, All(b.Random.Between(0.85f, 1.1f)));
			}).In("ice", "northern", "steppe").Size(7f, 14f, 6.4f).Budget(10000, 5).Whole("Count", 1, 5, 1, "How many, one behind another."));
			list.Add(new StructureType("fantasy.giant-mushrooms", "Giant mushrooms", "A wood of them. Mind the spores.", b => Young(b, b.Whole("Count"), 0f, 3.6f, 0f))
				.In("swamp", "elven", "jungle", "blight").Size(10f, 10f, 6.5f).Budget(24000, 7).Whole("Count", 1, 12, 7, "How many."));
			list.Add(new StructureType("fantasy.coffins", "Coffins", "Black stone, gilded, the lids only laid on.", b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FantasyPart.Coffin, (i - (count - 1) * 0.5f) * 1.9f, 0f, 0f, b.Random.Between(-2f, 2f));
			}).In("blight", "swamp", "mountain").Size(9f, 3.2f, 1.2f).Budget(6000, 4).Whole("Count", 1, 4, 1, "How many beside one another."));
		}

		/// <summary>Mushrooms as tall as people, scattered between two distances and clear of the way in.</summary>
		private static void Young(StructureBuild b, int count, float from, float to, float gap)
		{
			var makes = new[] { Facing.Any, Facing.Timber, Facing.Cloth };
			int first = b.Random.Range(3);
			for (int i = 0; i < count; i++)
			{
				float a = gap + (360f - 2f * gap) * ((i * 0.618034f + 0.07f) % 1f), t = (i + 0.5f) / count;
				float far = from + (to - from) * (float)Math.Sqrt(t);
				b.Add(FantasyPart.Mushroom, Turned(a, far), b.Random.Range(24) * 15f, makes[(first + (b.Chance(0.75f) ? 0 : 1)) % 3], All(b.Random.Between(0.5f, 1.8f) * (from > 0f ? 0.65f : 1f)));
			}
		}

		private static void MushroomHouse(StructureBuild b)
		{
			const float y = 0.2f;
			Facing cap = b.Whole("Cap") < 0 ? b.Random.Pick(Facing.Any, Facing.Timber, Facing.Cloth) : new[] { Facing.Any, Facing.Timber, Facing.Cloth }[b.Whole("Cap")];
			b.Add(FantasyPart.MushroomHouse, 0f, y, 0f, 0f, cap);
			b.Steps(V(0f, 0f, 3.35f + StructureBuild.StairRun(y)), 0f, y, 1.4f);
			b.Goal("inside", V(0f, y, 0.4f), 0.7f);
			Young(b, b.Whole("Young"), 5f, 7f, 34f);
			b.Nest("lights.wayside-lantern", V(1.5f, 0f, 4.9f), 0f, 0.9f, null, false);
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.bed", Turned(180f, 2.35f, y), 0f, 0.62f, s => s.With("Rank", 1f).With("Chest", 0f).With("Night stands", 0f).With("Rug", 0f), false);
			b.Nest("furniture.table", V(1.15f, y, -0.1f), 0f, 0.65f, s => s.With("Length", 1f).With("Seats", 1f), false);
			b.Nest("furniture.store-shelves", Turned(270f, 2f, y), 90f, 0.6f, s => s.With("Length", 1f), false);
		}

		private static void TrollDen(StructureBuild b)
		{
			const float y = 0.2f;
			b.Add(FantasyPart.TrollDen, 0f, y, 0f);
			b.Steps(V(0f, 0f, 6.25f + StructureBuild.StairRun(y)), 0f, y, 2.2f);
			b.Goal("inside", V(0f, y, 1f), 0.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(FantasyPart.SkullSpike, V(k * 2.3f, 0f, 7.4f), 15f * k, Facing.Any, All(1.1f));
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.cauldron", V(-1.4f, y, -0.9f), 0f, 1.7f, s => s.With("Form", 1f), false);
			b.Nest("furniture.cot", V(1.7f, y, -2.9f), 0f, 1.3f, s => s.With("Count", 1f), false);
			b.Nest("furniture.barrels", V(-2.7f, y, 1.6f), 0f, 0.9f, s => s.With("Count", 2f), false);
			b.Nest("furniture.hoard", V(2.8f, y, 0.9f), 0f, 0.55f, s => s.With("Heaps", 1f), false);
		}

		private static void WitchHut(StructureBuild b)
		{
			const float y = FantasyParts.HutFloor;
			b.Add(FantasyPart.HutOnLegs, V(0f, 0f, -1f));
			b.Add(FantasyPart.HutStair, V(0f, 0f, 2.5f));
			b.Goal("the hut", V(0f, y, 0f), 0.7f);
			b.Goal("the porch", V(1.4f, y, 1.7f), 0.5f);
			if (b.Tick("Garden"))
			{
				b.Nest("lights.glowcaps", V(-3f, 0f, 1.8f), 0f, 0.8f, null, false);
				b.Nest("furniture.cauldron", V(3.2f, 0f, 3.2f), 0f, 1.1f, s => s.With("Form", 0f), false);
				for (int i = 0; i < 4; i++) b.Add(FantasyPart.Mushroom, V(-3.6f + 0.7f * i, 0f, -3f + 0.8f * (i % 2)), 40f * i, Facing.Cloth, All(b.Random.Between(0.5f, 0.9f)));
				b.Add(FantasyPart.SkullSpike, V(-1.4f, 0f, 7.9f), 12f);
				b.Add(FantasyPart.SkullSpike, V(1.4f, 0f, 7.8f), -9f);
			}
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.herb-shelf", V(0.75f, y, -2.95f), 0f, 0.75f, s => s.With("Baskets", 0f), false);
			b.Nest("furniture.cot", V(-1.35f, y, -2.9f), 0f, 0.75f, s => s.With("Count", 1f), false);
			b.Nest("furniture.cauldron", V(1.3f, y, -1f), 0f, 0.8f, s => s.With("Form", 0f), false);
		}

		private static void BeastMaw(StructureBuild b)
		{
			const float y = 0.4f;
			bool dark = b.Is("volcanic", "blight");
			b.Add(FantasyPart.BeastMaw, V(0f, y, 0f), 0f, dark ? Facing.Stone : Facing.Any);
			b.Steps(V(0f, 0f, 6.55f + StructureBuild.StairRun(y)), 0f, y, 2.4f);
			b.Goal("the altar", V(0f, y, 0.6f), 0.8f);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.fire-bowl", V(k * 2.6f, 0f, 7.6f), 0f, 1.1f, s => s.With("Form", dark ? 1f : 2f), false);
			if (!b.Tick("Furnished")) return;
			b.Add(FantasyPart.ArcaneFocus, V(0f, y, -1.6f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Nest("lights.fire-bowl", V(k * 2.5f, y, -0.6f), 0f, 0.85f, s => s.With("Form", dark ? 1f : 2f), false);
				b.Nest("furniture.pots", V(k * 2.4f, y, 1.6f), 0f, 0.7f, s => s.With("Count", 2f), false);
			}
		}

		private static void FairyPavilion(StructureBuild b)
		{
			const float y = 0.4f;
			b.Add(FantasyPart.PetalRoof, V(0f, y, 0f));
			b.Steps(V(0f, 0f, 3.8f + StructureBuild.StairRun(y)), 0f, y, 1.8f);
			b.Goal("under the flower", V(0f, y, 0f), 0.7f);
			Young(b, b.Whole("Young"), 4.8f, 6.6f, 34f);
			for (int i = 0; i < 3; i++) b.Nest("lights.glowcaps", Turned(90f + 90f * i, 5f), 0f, 0.6f, s => s.With("Patches", 2f), false);
			for (int k = -1; k <= 1; k += 2) b.Nest("furniture.cushion-circle", V(k * 1.6f, y, -1.2f), 30f * k, 0.5f, null, false);
		}

		private static void RootBridge(StructureBuild b)
		{
			b.Add(FantasyPart.RootDeck, Vector3.zero);
			b.Lower(-7.5f, -4.4f, 7.5f, 4.4f, 1.8f);
			if (b.Tick("Water")) b.Water(-0.7f);
			if (b.Tick("Trees")) for (int k = -1; k <= 1; k += 2) b.Add(FantasyPart.RootTree, V(0f, 0f, k * 8.7f), k > 0 ? 0f : 180f, Facing.Any, All(b.Random.Between(0.95f, 1.12f)));
			b.Goal("the middle", V(0f, 1.4f, 0f), 0.6f);
			b.Goal("the far bank", V(0f, 0f, -11f), 0.8f);
			b.Nest("lights.wayside-lantern", V(3.4f, 0f, 9.6f), 0f, 0.9f, null, false);
		}

		private static void GoblinSlab(StructureBuild b)
		{
			int slabs = b.Whole("Slabs");
			for (int i = 0; i < slabs; i++) b.Add(FantasyPart.GoblinSlab, V(0f, 0f, (i - (slabs - 1) * 0.5f) * 4f), b.Random.Range(2) * 180f);
			// The stair of the hut, laid lower: 2.4 m up instead of 3.4.
			for (int k = 0; k < 2; k++) using (b.At(0f, 0f, 0f, 180f * k)) b.Add(FantasyPart.HutStair, V(0f, 0f, 2f * slabs - 0.02f), 0f, Facing.Stone, new Vector3(1.5f, 2.4f / FantasyParts.HutFloor, 0.85f));
			b.Goal("on the slabs", V(0f, 2.4f, 0f), 0.6f);
			b.Goal("the other side", V(0f, 0f, -2f * slabs - 5.4f), 0.8f);
		}

		private static void DragonRoost(StructureBuild b)
		{
			const float high = FantasyParts.CragHigh;
			b.Add(FantasyPart.Crag, Vector3.zero);
			b.RoundSteps(Vector3.zero, FantasyParts.CragWide + 0.55f, high, 5f, true, 1.3f);
			b.Add(FantasyPart.DragonNest, V(-1f, high, -0.9f), b.Random.Range(8) * 45f);
			b.Goal("the nest", Turned(70f, 3.9f, high), 0.7f);
			b.Add(FantasyPart.IceTusks, V(0f, 0f, 9f), 0f, Facing.Any, All(0.9f));
			for (int i = 0; i < 3; i++) b.Add(FantasyPart.SkullSpike, Turned(-16f - 14f * i, 7.8f), b.Random.Between(-40f, 40f));
			if (b.Tick("Hoard")) b.Nest("furniture.hoard", Turned(8f, 3.9f, high), 0f, 0.6f, s => s.With("Heaps", 1f), false);
		}

		private static void FloatingShrine(StructureBuild b)
		{
			const float y = FantasyParts.HutFloor;
			int chains = b.Whole("Chains");
			b.Add(FantasyPart.FloatingRock, V(0f, y, 0f));
			b.Add(FantasyPart.HutStair, V(0f, 0f, 4.85f), 0f, Facing.Stone, new Vector3(1.4f, 1f, 1f));
			for (int i = 0; i < chains; i++)
			{
				float a = 32f + (360f - 64f) * i / (chains - 1);
				b.Add(FantasyPart.Tether, Turned(a, 7f), a);
			}
			for (int i = 0; i < 4; i++) b.Add(FantasyPart.SanctumPillar, Turned(45f + 90f * i, 3.4f, y), 45f * i, Facing.Any, new Vector3(0.75f, 0.8f, 0.75f));
			b.Add(FantasyPart.GreatCrystal, V(0f, y, 0f), 0f, Facing.Any, All(0.8f));
			const float ring = 3.12f / 4f;
			b.Turning(FantasyPart.RuneRing, V(0f, y + 2.9f, 0f), 0f, upright, 9f, Facing.Any, new Vector3(ring, 1f, ring));
			b.Goal("the shrine", V(0f, y, 2.2f), 0.7f);
			b.Goal("behind it", V(0f, y, -2.6f), 0.7f);
		}

		private static void ArcaneSanctum(StructureBuild b)
		{
			const float y = 0.4f, far = 4.6f;
			int rings = b.Whole("Rings");
			b.Add(FantasyPart.SanctumFloor, Vector3.zero);
			for (int i = 0; i < 8; i++) b.Add(FantasyPart.SanctumPillar, Turned(45f * i + 22.5f, far, y), 45f * i + 22.5f);
			b.Add(FantasyPart.GreatCrystal, V(0f, y, 0f));
			// The rings run along the pillars as round a wheel's rim; another hugs the crystal.
			float wide = (far - 0.33f) / 4f;
			b.Turning(FantasyPart.RuneRing, V(0f, y + 3f, 0f), 0f, upright, 11f, Facing.Any, new Vector3(wide, 1f, wide));
			if (rings > 1) b.Turning(FantasyPart.RuneRing, V(0f, y + 4.2f, 0f), 30f, upright, -16f, Facing.Any, new Vector3(wide, 1f, wide));
			if (rings > 2) b.Turning(FantasyPart.RuneRing, V(0f, y + 2.3f, 0f), 0f, upright, 30f, Facing.Any, new Vector3(0.19f, 0.5f, 0.19f));
			b.Goal("the circle", V(0f, y, 2.4f), 0.7f);
			b.Goal("behind the crystal", V(0f, y, -2.4f), 0.7f);
		}

		private static Facing StoneOf(StructureBuild b) => b.Is("ice") ? Facing.Ice : b.Is("elven", "mediterranean") ? Facing.Marble : Facing.Stone;

		private static void RunicGate(StructureBuild b)
		{
			const float y = 0.4f;
			Facing stone = StoneOf(b);
			b.Add(FantasyPart.SanctumFloor, Vector3.zero);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FantasyPart.RuneMonolith, V(k * 2f, y, 0f), 0f, stone);
				b.Nest("lights.spirit-bowl", V(k * 3.4f, y, 1.2f), 0f, 1f, null, false);
			}
			b.Add(FantasyPart.RuneLintel, V(0f, y + 4.55f, 0f), 0f, stone);
			b.Goal("through the gate", V(0f, y, -2f), 0.7f);
			if (!b.Tick("Circle")) return;
			for (int i = 0; i < 6; i++) b.Add(FantasyPart.RuneMonolith, Turned(60f * i + 30f, 5.6f, y - 0.3f), 60f * i + 30f, stone, All(b.Random.Between(0.42f, 0.6f)));
		}

		private static void RuneCircle(StructureBuild b)
		{
			int stones = b.Whole("Stones");
			Facing stone = StoneOf(b);
			float far = Math.Max(4f, stones * 0.66f);
			bool lintels = b.Tick("Lintels");
			for (int i = 0; i < stones; i++)
			{
				float a = 360f * (i + 0.5f) / stones, size = lintels ? 0.9f : b.Random.Between(0.7f, 1.12f);
				b.Add(FantasyPart.RuneMonolith, Turned(a, far), a + (lintels ? 0f : b.Random.Between(-8f, 8f)), stone, new Vector3(0.95f, size, 0.95f));
				if (!lintels) continue;
				float half = far * (float)Math.Tan(Math.PI / stones);
				b.Add(FantasyPart.RuneLintel, Turned(360f * i / stones, far * (float)Math.Cos(Math.PI / stones), 4.6f * 0.9f - 0.05f), 360f * i / stones, stone, new Vector3((half + 0.05f) / 2.95f * 1.02f, 0.7f, 0.9f));
			}
			b.Add(FantasyPart.ArcaneFocus, Vector3.zero);
			b.Goal("the middle", V(0f, 0f, 1.6f), 0.7f);
		}

		private static void Needles(StructureBuild b, Facing make)
		{
			int count = b.Whole("Needles");
			for (int i = 0; i < count; i++)
			{
				float size = i == 0 ? b.Random.Between(1f, 1.5f) : b.Random.Between(0.45f, 0.8f), a = b.Random.Between(0f, 360f) + 120f * i;
				b.Add(FantasyPart.Needle, i == 0 ? Vector3.zero : Turned(a, 3.9f), b.Random.Range(6) * 60f, make, new Vector3(size, size * b.Random.Between(0.9f, 1.15f), size));
			}
			for (int i = 0; i < 4; i++) b.Add(FantasyPart.Shards, Turned(b.Random.Between(0f, 40f) + 90f * i, 5.4f), b.Random.Range(6) * 60f, make, All(b.Random.Between(0.4f, 0.9f)));
		}
	}
}
