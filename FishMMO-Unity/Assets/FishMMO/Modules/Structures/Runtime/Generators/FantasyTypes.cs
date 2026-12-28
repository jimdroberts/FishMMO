using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Buildings no mason of ours ever drew: halls of ice, bone and basalt, spires of elves and liches, houses in mushrooms and
	/// on legs, floating shrines, golems and rings of runes.
	/// </summary>
	internal static partial class FantasyTypes
	{
		internal static void Add(List<StructureType> list)
		{
			AddHalls(list);
			AddSpires(list);
			AddHouses(list);
			AddWonders(list);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static Vector3 All(float size) => new Vector3(size, size, size);
		private static Vector3 Turned(float degrees, float radius, float y = 0f) => StructureMath.Turn(new Vector3(0f, y, radius), degrees);
		private static readonly Vector3 upright = new Vector3(0f, 1f, 0f);

		private static StructureType Furnished(this StructureType type) => type.Tick("Furnished", true, "What stands in it.");

		// ── Halls of slices ──

		/// <summary>How thick the end wall of a hall is.</summary>
		private static float Thick(Facing make)
		{
			switch (make)
			{
				case Facing.Bone: return 0.2f;
				case Facing.Timber: return 0.35f;
				case Facing.Brick: return 0.9f;
				case Facing.Thatch: return 0.35f;
				case Facing.Board: return 0.14f;
				default: return 0.6f;
			}
		}

		/// <summary>How high the ridge is inside, over the floor.</summary>
		private static float Ridge(Facing make)
		{
			switch (make)
			{
				case Facing.Ice: return 5.85f;
				case Facing.Stone: return 6.3f;
				case Facing.Bone: return 5.2f;
				case Facing.Brick: return 4.6f;
				case Facing.Coral: return 5.45f;
				default: return 9.2f;
			}
		}

		/// <summary>
		/// A hall about its middle, long along z, the way in towards +z: as many bays of 2 m as asked, both ends, steps up to it
		/// and a goal at either end.
		/// </summary>
		/// <param name="through">A second way in where the back would be.</param>
		private static void Hall(StructureBuild b, Facing make, int bays, float y, bool steps = true, bool through = false, float wide = 1.9f)
		{
			for (int i = 0; i < bays; i++) b.Add(FantasyPart.HallBay, V(0f, y, bays - 1f - 2f * i), b.Random.Range(2) * 180f, make);
			b.Add(FantasyPart.HallFront, V(0f, y, bays), 0f, make);
			if (through) b.Add(FantasyPart.HallFront, V(0f, y, -bays), 180f, make);
			else b.Add(FantasyPart.HallBack, V(0f, y, -bays), 0f, make);
			if (steps) b.Steps(V(0f, 0f, bays + Thick(make) + StructureBuild.StairRun(y)), 0f, y, wide);
			b.Goal("the way in", V(0f, y, bays - 0.8f));
			b.Goal("the far end", V(0f, y, -bays + 3.4f), 1f);
		}

		/// <summary>Something with its back to a side wall of a hall, looking across it.</summary>
		private static void Along(StructureBuild b, string type, int side, Facing make, float y, float z, Action<StructureSpec> set = null, float off = 0.42f)
			=> b.Nest(type, V(side * (FantasyParts.HallHalf(make) - off), y, z), -90f * side, 1f, set, false);

		private static void Lit(StructureBuild b, Facing light, Facing make, int bays, float y)
		{
			// A hook under the ridge at every third bay or so.
			int count = Math.Max(1, bays / 3);
			for (int i = 0; i < count; i++) b.Add(FantasyPart.HallLight, V(0f, y + Ridge(make) - 0.02f, bays - 2f * bays * (i + 0.5f) / count), 0f, light, new Vector3(1.2f, make == Facing.Marble || make == Facing.Metal ? 1.35f : make == Facing.Brick ? 0.55f : 0.85f, 1.2f));
		}

		private static void AddHalls(List<StructureType> list)
		{
			list.Add(new StructureType("fantasy.ice-block-hall", "Ice block hall", "A frost giant's longhouse of blocks cut from a glacier, ribs of mammoth ivory inside, a fire that never quite warms it.", IceBlockHall)
				.In("ice", "northern", "mountain").InPlaceOf("IceBlockHall").Size(15f, 32f, 11f).Budget(130000, 20).Walked().Furnished()
				.Whole("Bays", 5, 10, 0, "How long it is, in bays of 2 m. 0 lets the seed choose.").Tick("Tusks", true, "Arches of tusks before the door."));
			list.Add(new StructureType("fantasy.ice-spire-hall", "Ice spire hall", "A king's hall of ice between towers that end in needles, the greatest one behind the throne.", IceSpireHall)
				.In("ice", "northern", "mountain").InPlaceOf("IceSpireHall").Size(24f, 40f, 26f).Budget(150000, 18).Walked().Furnished()
				.Whole("Bays", 6, 10, 0, "How long it is, in bays of 2 m. 0 lets the seed choose.").Whole("Storeys", 2, 4, 0, "How high the corner towers are. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.basalt-hall", "Basalt hall", "A fire giant's long house: columns of the cooled mountain, slabs for a roof, embers in the cracks.", BasaltHall)
				.In("volcanic", "blight", "mountain").InPlaceOf("BasaltHall").Size(17f, 30f, 13f).Budget(130000, 18).Walked().Furnished()
				.Whole("Bays", 4, 9, 0, "How long it is, in bays of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.golem-forge", "Golem forge", "Where they are made. One stands finished at the end of the hall, and one didn't get up again.", GolemForge)
				.In("volcanic", "mountain", "ice").Size(17f, 30f, 13f).Budget(140000, 18).Walked().Furnished()
				.Whole("Bays", 5, 8, 0, "How long it is, in bays of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.bone-hall", "Bone hall", "The ribs of something vast with hide stretched over them, and its skull over the door.", BoneHall)
				.In("blight", "steppe", "desert", "ice").Size(13f, 28f, 10f).Budget(130000, 18).Walked().Furnished()
				.Whole("Bays", 4, 9, 0, "How long the beast was, in ribs 2 m apart. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.orc-hall", "Orc hall", "A warlord's hall of whole logs and hides behind its totems, tusks over the gate.", OrcHall)
				.In("steppe", "swamp", "mountain", "temperate").Size(16f, 32f, 11f).Budget(130000, 18).Walked().Furnished()
				.Whole("Bays", 4, 9, 0, "How long it is, in bays of 2 m. 0 lets the seed choose.").Whole("Totems", 0, 3, 2, "Pairs of totems before it."));
			list.Add(new StructureType("fantasy.giant-hall", "Giant's hall", "A house of people three times our size: we walk under the table.", GiantHall)
				.In("northern", "mountain", "ice", "volcanic", "temperate").Size(24f, 36f, 20f).Budget(130000, 18).Walked().Furnished()
				.Whole("Bays", 4, 6, 0, "How long it is, in bays of 3.6 m. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.dwarf-hall", "Dwarf hall", "A square and coffered hall inside its own hill, gold in every fret.", DwarfHall)
				.In("mountain", "northern", "temperate", "volcanic").Size(24f, 40f, 11f).Budget(140000, 18).Walked().Furnished()
				.Whole("Bays", 5, 10, 0, "How deep it runs, in bays of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.dwarf-gate", "Dwarf gate", "The gate of a hold in the living rock, a road of pillars before it, a guard room behind.", DwarfGate)
				.In("mountain", "northern", "ice", "volcanic").Size(24f, 32f, 11f).Budget(110000, 14).Walked().Furnished()
				.Whole("Pillars", 1, 4, 0, "Pairs of pillars along the road. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.coral-palace", "Coral palace", "A palace that grew rather than was built, a shell over its door, lit by what lives on the walls.", CoralPalace)
				.In("coastal", "jungle", "elven").Size(26f, 36f, 22f).Budget(150000, 18).Walked().Furnished()
				.Whole("Bays", 4, 8, 0, "How long it is, in bays of 2 m. 0 lets the seed choose.").Whole("Towers", 1, 2, 0, "Pairs of towers beside it. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.vampire-manor", "Vampire manor", "Pointed, black and well kept. The windows glow, nobody casts a shadow on them.", VampireManor)
				.In("blight", "swamp", "mountain", "northern").Size(24f, 36f, 32f).Budget(170000, 20).Walked().Furnished()
				.Whole("Bays", 5, 8, 0, "How long the hall is, in bays of 2 m. 0 lets the seed choose.").Whole("Storeys", 2, 4, 0, "How high its towers are. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.elven-hall", "Elven hall", "White stone drawn up like two hands at prayer, trees on either side of it.", ElvenHall)
				.In("elven", "temperate", "mountain").Size(32f, 34f, 15f).Budget(150000, 21).Walked().Furnished()
				.Whole("Bays", 4, 9, 0, "How long it is, in bays of 2 m. 0 lets the seed choose.").Tick("Gardens", true, "Pools of light and mushrooms along its sides."));
			list.Add(new StructureType("fantasy.mage-academy", "Mage academy", "A hall of lessons, a tower of studies behind it, and something in the last room that nobody signed for.", MageAcademy)
				.In("elven", "temperate", "mediterranean", "mountain").Size(24f, 40f, 36f).Budget(230000, 20).Walked().Furnished()
				.Whole("Bays", 5, 8, 0, "How long the hall is, in bays of 2 m. 0 lets the seed choose.").Whole("Floors", 3, 5, 0, "Floors in the tower. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.necromancer-keep", "Necromancer's keep", "A dark hall with a darker tower at its end. What's on the spikes was asked to leave.", NecromancerKeep)
				.In("blight", "swamp", "volcanic").Size(28f, 42f, 34f).Budget(230000, 20).Walked().Furnished()
				.Whole("Bays", 4, 7, 0, "How long the hall is, in bays of 2 m. 0 lets the seed choose.").Whole("Floors", 3, 5, 0, "Floors in the tower. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.goblin-shanty", "Goblin shanty", "Huts of whatever floated by, leaning on one another round a fire.", GoblinShanty)
				.In("swamp", "jungle", "temperate", "coastal").Size(22f, 22f, 7f).Budget(110000, 19).Walked().Furnished()
				.Whole("Huts", 1, 5, 0, "How many of them. 0 lets the seed choose."));
			list.Add(new StructureType("fantasy.hill-house", "Hill house", "A round door in a green bank, a kettle on, and everything a size too comfortable.", HillHouse)
				.In("temperate", "northern", "mediterranean", "steppe").Size(16f, 20f, 7f).Budget(100000, 18).Walked().Furnished()
				.Whole("Bays", 3, 6, 0, "How far it runs into the hill, in bays of 2 m. 0 lets the seed choose."));
		}

		private static void Feast(StructureBuild b, Facing make, int bays, float y, int laid = -1)
		{
			// Two rows of tables with a way between them, clear of both doors.
			int rows = Math.Max(1, (bays - 3) / 2);
			for (int i = 0; i < rows; i++) for (int k = -1; k <= 1; k += 2)
				b.Nest("furniture.table", V(k * 2.05f, y, bays - 3.6f - 3.4f * i), 90f, 1f, s => s.With("Length", 1f).With("Seats", 2f).With("Laid", laid), false);
		}

		private static void IceBlockHall(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Ice, bays, y);
			if (b.Tick("Tusks")) for (int i = 0; i < 2; i++) b.Add(FantasyPart.IceTusks, V(0f, 0f, bays + 3.2f + 2.4f * i), 0f, Facing.Any, All(1.05f - 0.12f * i));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FantasyPart.Shards, V(k * 5.2f, 0f, bays + 1.2f), 40f * k, Facing.Ice, All(b.Random.Between(0.8f, 1.2f)));
				b.Add(FantasyPart.Shards, V(k * 5.7f, 0f, -bays - 0.6f), 90f, Facing.Ice, All(b.Random.Between(0.7f, 1f)));
			}
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.throne", V(0f, y, -bays + 0.4f), 0f, 0.85f, null, false);
			b.Nest("lights.fire-pit", V(0f, y, 0f), 0f, 0.8f, s => s.With("Seats", 0f).With("Form", 0f), false);
			Feast(b, Facing.Ice, bays, y);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.spirit-bowl", V(k * 3f, y, -bays + 1.4f), 0f, 1f, null, false);
			Along(b, "furniture.weapon-rack", 1, Facing.Ice, y, bays - 2f, s => s.With("Count", 1f).With("Form", 0f), 0.75f);
		}

		private static void IceSpireHall(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays"), storeys = b.Whole("Storeys");
			Hall(b, Facing.Ice, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				Turret(b, V(k * 6.9f, 0f, bays - 1.4f), 2.1f, storeys, Facing.Ice, Facing.Ice, 0.55f);
				Turret(b, V(k * 6.9f, 0f, -bays + 1.4f), 1.8f, storeys - 1, Facing.Ice, Facing.Ice, 0.5f);
				b.Add(FantasyPart.Shards, V(k * 3.4f, 0f, bays + 2f), 70f * k, Facing.Ice, All(0.9f));
			}
			b.Add(FantasyPart.Needle, V(0f, 0f, -bays - 3.4f), b.Random.Range(6) * 60f, Facing.Ice, All(1.45f + 0.15f * storeys));
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.throne", V(0f, y, -bays + 0.4f), 0f, 0.9f, null, false);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Nest("lights.crystals", V(k * 3.1f, y, -bays + 1.3f), 0f, 0.75f, s => s.With("Form", 0f), false);
				for (int i = 0; i < (bays - 3) / 2; i++) b.Nest("lights.spirit-bowl", V(k * 2.9f, y, bays - 3f - 4f * i), 0f, 1f, null, false);
			}
			b.Add(FantasyPart.RuneMonolith, V(-3.1f, y, bays - 1f), 90f, Facing.Ice, All(0.55f));
			b.Add(FantasyPart.RuneMonolith, V(3.1f, y, bays - 1f), 90f, Facing.Ice, All(0.55f));
		}

		private static void BasaltHall(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Stone, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FantasyPart.Shards, V(k * 5.6f, 0f, bays + 1.6f), b.Random.Range(6) * 60f, Facing.Stone, All(b.Random.Between(0.8f, 1.2f)));
				b.Nest("lights.fire-bowl", V(k * 2.9f, 0f, bays + 2.3f), 0f, 1.25f, s => s.With("Form", 1f), false);
			}
			if (!b.Tick("Furnished")) return;
			Lit(b, Facing.Metal, Facing.Stone, bays, y);
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.82f, null, false);
			b.Nest("furniture.anvil", V(-1.9f, y, bays - 3f), 40f, 1.1f, null, false);
			Along(b, "furniture.weapon-rack", 1, Facing.Stone, y, bays - 4f, s => s.With("Count", 1f).With("Form", 0f), 0.95f);
			Along(b, "furniture.barrels", -1, Facing.Stone, y, bays - 6f, s => s.With("Count", 2f), 1.3f);
			if (bays > 5) for (int k = -1; k <= 1; k += 2) b.Nest("lights.fire-bowl", V(k * 2.3f, y, -bays + 4f), 0f, 1f, s => s.With("Form", 1f), false);
		}

		private static void GolemForge(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays");
			bool cold = b.Is("ice");
			Facing golem = cold ? Facing.Ice : b.Is("volcanic") ? Facing.Stone : Facing.Any;
			Hall(b, Facing.Stone, bays, y);
			for (int k = -1; k <= 1; k += 2) b.Add(FantasyPart.Golem, V(k * 4.4f, 0f, bays + 2.6f), -8f * k, golem, All(1.05f));
			b.Add(FantasyPart.Golem, V(0f, y, -bays + 1.2f), 0f, golem, All(1.12f));
			b.Goal("before the golem", V(0f, y, -bays + 3.6f), 0.8f);
			if (!b.Tick("Furnished")) return;
			Lit(b, Facing.Metal, Facing.Stone, bays, y);
			b.Nest("furniture.fireplace", V(-3.2f, y, -1f), 90f, 1.1f, null, false);
			b.Nest("furniture.anvil", V(-1.3f, y, 1f), 70f, 1.3f, null, false);
			b.Nest("furniture.workbench", V(2.8f, y, 1f), -90f, 1f, s => s.With("With", 0f), false);
			b.Nest("furniture.enchanting-table", V(2f, y, -bays + 4.6f), -60f, 1f, null, false);
			// The one that didn't get up again.
			b.Add(PieceRole.RubbleHeap, V(2.4f, y, bays - 2.3f), 30f, Facing.Any, All(0.7f));
		}

		private static void BoneHall(StructureBuild b)
		{
			const float y = 0.2f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Bone, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < 2; i++) b.Add(FantasyPart.SkullSpike, V(k * (2f + 0.5f * i), 0f, bays + 1.8f + 1.6f * i), b.Random.Between(-20f, 20f));
				b.Nest("lights.fire-bowl", V(k * 3.4f, 0f, bays + 1.5f), 0f, 1f, s => s.With("Form", 4f), false);
			}
			// The tail trails out behind.
			for (int i = 0; i < 4; i++) b.Add(FantasyPart.IceTusks, V(0.3f * i, 0f, -bays - 1.4f - 1.5f * i), 0f, Facing.Any, All(0.72f - 0.14f * i));
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.8f, null, false);
			b.Nest("lights.fire-pit", V(0f, y, 0f), 0f, 0.75f, s => s.With("Seats", 0f).With("Form", 0f), false);
			for (int k = -1; k <= 1; k += 2) b.Nest("furniture.cushion-circle", V(k * 2f, y, bays - 3f), 0f, 0.55f, null, false);
			Along(b, "furniture.weapon-rack", 1, Facing.Bone, y, -bays + 4f, s => s.With("Count", 1f).With("Form", 0f), 0.6f);
			b.Nest("furniture.cauldron", V(-2.2f, y, -bays + 4.2f), 0f, 1.1f, null, false);
		}

		private static void OrcHall(StructureBuild b)
		{
			const float y = 0.2f;
			int bays = b.Whole("Bays"), totems = b.Whole("Totems");
			Hall(b, Facing.Timber, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < totems; i++) b.Add(FantasyPart.OrcTotem, V(k * 2.8f, 0f, bays + 2f + 2.6f * i), -6f * k, Facing.Any, All(1.05f - 0.1f * i));
				b.Nest("lights.fire-basket", V(k * 1.9f, 0f, bays + 1.7f), 0f, 1f, null, false);
				for (int i = 0; i < 3; i++) b.Add(FantasyPart.SkullSpike, V(k * (4.4f + 0.7f * i), 0f, bays + 1.3f + 0.5f * i), b.Random.Between(-30f, 30f), Facing.Any, All(b.Random.Between(0.85f, 1.1f)));
			}
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.85f, null, false);
			b.Nest("lights.fire-pit", V(0f, y, 0f), 0f, 0.8f, s => s.With("Seats", 0f).With("Form", 0f), false);
			Feast(b, Facing.Timber, bays, y, 3);
			Along(b, "furniture.weapon-rack", 1, Facing.Timber, y, -bays + 4.4f, s => s.With("Count", 1f).With("Form", 0f), 0.7f);
			Along(b, "furniture.barrels", -1, Facing.Timber, y, -bays + 4.6f, s => s.With("Count", 3f), 1.2f);
		}

		private static void GiantHall(StructureBuild b)
		{
			const float y = 0.4f, size = 1.8f;
			int bays = b.Whole("Bays");
			Facing make = b.Is("ice") ? Facing.Ice : b.Is("volcanic") ? Facing.Stone : Facing.Timber;
			float front = bays * size, half = FantasyParts.HallHalf(make) * size;
			using (b.At(V(0f, y, 0f), 0f, size))
			{
				Hall(b, make, bays, 0f, false);
				if (b.Tick("Furnished"))
				{
					// Their table, their chairs, their hearth.
					b.Nest("furniture.table", V(-1.75f, 0f, 0.2f), 90f, 1.15f, s => s.With("Length", 1f).With("Seats", 3f), false);
					b.Nest("furniture.fireplace", V(0f, 0f, -bays + 0.05f), 0f, 1.25f, s => s.With("Logs", 0f), false);
					b.Nest("furniture.bed", V(2.3f, 0f, -bays + 0.4f), 0f, 0.95f, s => s.With("Rank", 1f), false);
					b.Nest("furniture.barrels", V(2.7f, 0f, bays - 2.2f), 0f, 1f, s => s.With("Count", 3f), false);
				}
			}
			b.Steps(V(0f, 0f, front + Thick(make) * size + StructureBuild.StairRun(y)), 0f, y, 3.4f);
			b.Goal("under the table", V(half * 0.12f, y, 0.5f), 1f);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.fire-basket", V(k * 3.4f, 0f, front + 2.4f), 0f, 1.4f, null, false);
		}

		private static void DwarfHall(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Brick, bays, y, true, false, 2.4f);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.fire-bowl", V(k * 1.95f, 0f, bays + 2.2f), 0f, 1.1f, s => s.With("Form", 1f), false);
			if (!b.Tick("Furnished")) return;
			Lit(b, Facing.Metal, Facing.Brick, bays, y);
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.8f, null, false);
			Feast(b, Facing.Brick, bays, y, 2);
			for (int k = -1; k <= 1; k += 2) b.Nest("furniture.hoard", V(k * 2.7f, y, -bays + 3f), 40f * k, 0.6f, s => s.With("Heaps", 1f), false);
			Along(b, "furniture.barrels", -1, Facing.Brick, y, bays - 2f, s => s.With("Count", 3f), 1.2f);
			Along(b, "furniture.armour-stand", 1, Facing.Brick, y, bays - 2f, s => s.With("Count", 1f), 0.8f);
		}

		private static void DwarfGate(StructureBuild b)
		{
			const float y = 0.4f;
			const int bays = 3;
			int pillars = b.Whole("Pillars");
			using (b.At(0f, 0f, -2f * pillars))
			{
				Hall(b, Facing.Brick, bays, y, true, false, 2.6f);
				for (int i = 0; i < pillars; i++) for (int k = -1; k <= 1; k += 2)
				{
					b.Add(FantasyPart.DwarfPillar, V(k * 3.1f, 0f, bays + 4f + 3.4f * i));
					b.Nest("lights.fire-bowl", V(k * 3.1f, 4.4f, bays + 4f + 3.4f * i), 0f, 0.8f, s => s.With("Form", 1f), false);
				}
				if (!b.Tick("Furnished")) return;
				b.Nest("furniture.guard-corner", V(-1.2f, y, -bays + 1.2f), 0f, 0.9f, null, false);
				Along(b, "furniture.weapon-rack", 1, Facing.Brick, y, 0.9f, s => s.With("Count", 1f).With("Form", 0f), 0.75f);
				Lit(b, Facing.Metal, Facing.Brick, bays, y);
			}
		}

		private static void CoralPalace(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays"), towers = b.Whole("Towers");
			Hall(b, Facing.Coral, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < towers; i++) Turret(b, V(k * 7.1f, 0f, bays - 2f - 6.4f * i), 2.5f - 0.3f * i, 2 + (i == 0 ? b.Random.Range(2) : 1), Facing.Coral, Facing.Coral, 0.72f);
				b.Nest("lights.crystals", V(k * 3f, 0f, bays + 2.4f), 0f, 0.8f, s => s.With("Form", 0f), false);
			}
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.85f, null, false);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Nest("furniture.pots", V(k * 3f, y, bays - 2f), 0f, 0.9f, s => s.With("Count", 3f), false);
				b.Nest("furniture.divan", V(k * 3f, y, 0f), -90f * k, 0.9f, null, false);
			}
			b.Nest("furniture.hoard", V(-2.4f, y, -bays + 3.2f), 30f, 0.6f, s => s.With("Heaps", 1f), false);
		}

		private static void VampireManor(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays"), storeys = b.Whole("Storeys");
			Hall(b, Facing.Metal, bays, y);
			for (int k = -1; k <= 1; k += 2)
			{
				Turret(b, V(k * 6.7f, 0f, bays - 1.6f), 2.2f, storeys, Facing.Metal, Facing.Stone, 0.75f);
				if (storeys > 2) Turret(b, V(k * 6.5f, 0f, -bays + 2f), 1.8f, storeys - 1, Facing.Metal, Facing.Stone, 0.62f);
				b.Nest("lights.fire-basket", V(k * 2.4f, 0f, bays + 2.4f), 0f, 1f, null, false);
			}
			if (!b.Tick("Furnished")) return;
			Lit(b, Facing.Metal, Facing.Metal, bays, y);
			b.Nest("furniture.rug", V(0f, y, 0.5f), 90f, 1f, null, false);
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.8f, null, false);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < Math.Min(3, bays / 2); i++) b.Add(FantasyPart.Coffin, V(k * 2.7f, y, -bays + 5f + 3.2f * i), -90f * k);
				b.Nest("lights.candelabrum", V(k * 2.9f, y, bays - 1.4f), 0f, 1f, s => s.With("Form", 0f), false);
				b.Nest("lights.candelabrum", V(k * 3.1f, y, -bays + 1.2f), 0f, 1f, s => s.With("Form", 0f), false);
			}
			b.Nest("furniture.organ", V(-3.4f, y, -bays + 2.6f), 90f, 0.7f, null, false);
		}

		private static void ElvenHall(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Marble, bays, y);
			if (b.Tick("Gardens")) for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FantasyPart.RootTree, V(k * 8.4f, 0f, bays - 2.4f), b.Random.Range(8) * 45f, Facing.Any, All(0.8f));
				if (bays > 5) b.Add(FantasyPart.RootTree, V(k * 8.6f, 0f, -bays + 3f), b.Random.Range(8) * 45f, Facing.Any, All(0.7f));
				b.Nest("lights.crystals", V(k * 3.2f, 0f, bays + 2.2f), 0f, 0.7f, s => s.With("Form", 0f), false);
			}
			if (!b.Tick("Furnished")) return;
			Lit(b, Facing.Marble, Facing.Marble, bays, y);
			b.Nest("furniture.throne", V(0f, y, -bays + 0.3f), 0f, 0.85f, null, false);
			Feast(b, Facing.Marble, bays, y, 2);
			Along(b, "furniture.harp", 1, Facing.Marble, y, -bays + 4f, null, 1f);
		}

		private static void Lessons(StructureBuild b, Facing make, int bays, float y)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < (bays - 2) / 2; i++) b.Nest("furniture.bookcase", V(k * 3.55f, y, bays - 3f - 4f * i), -90f * k, 1f, s => s.With("Length", 1f).With("Form", 0f).With("Both sides", 0f), false);
				for (int i = 0; i < (bays - 3) / 2; i++) b.Nest("furniture.desk", V(k * 1.7f, y, bays - 4.2f - 3f * i), 180f, 0.95f, null, false);
			}
		}

		private static void MageAcademy(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays"), floors = b.Whole("Floors");
			float r = SpireTop / (float)Math.Pow(FantasyParts.SpireTaper, floors), back = -(float)Math.Round((bays + 0.6f + r * 0.93f) * 5f) * 0.2f, on = (float)Math.Round(r * 5f) * 0.2f;
			using (b.At(0f, 0f, on))
			{
				Hall(b, Facing.Marble, bays, y, true, true);
				Climbable(b, V(0f, y, back), floors, SpireTop, b.Is("elven") ? Facing.Marble : Facing.Crystal, b.Is("elven") ? Facing.Bamboo : Facing.Crystal, b.Tick("Furnished") ? 1 : 0, false);
				for (int k = -1; k <= 1; k += 2)
				{
					Turret(b, V(k * 6.6f, 0f, bays - 1.4f), 1.9f, 2, Facing.Marble, Facing.Marble, 0.6f);
					b.Add(FantasyPart.RuneMonolith, V(k * 3.2f, 0f, bays + 2.8f), 0f, Facing.Marble, All(0.75f));
				}
				if (!b.Tick("Furnished")) return;
				Lit(b, Facing.Marble, Facing.Marble, bays, y);
				Lessons(b, Facing.Marble, bays, y);
				b.Nest("furniture.orrery", V(-2.6f, y, -bays + 1.6f), 0f, 0.9f, null, false);
				b.Nest("furniture.globe", V(2.7f, y, -bays + 1.4f), 0f, 1f, null, false);
			}
		}

		private static void NecromancerKeep(StructureBuild b)
		{
			const float y = 0.4f;
			int bays = b.Whole("Bays"), floors = b.Whole("Floors");
			float r = SpireTop / (float)Math.Pow(FantasyParts.SpireTaper, floors), back = -(float)Math.Round((bays + 0.6f + r * 0.93f) * 5f) * 0.2f, on = (float)Math.Round(r * 5f) * 0.2f;
			using (b.At(0f, 0f, on))
			{
				Hall(b, Facing.Metal, bays, y, true, true);
				Climbable(b, V(0f, y, back), floors, SpireTop, Facing.Metal, Facing.Metal, b.Tick("Furnished") ? 2 : 0, false);
				foreach (float a in new[] { 72f, 120f, 180f, 240f, 288f }) b.Add(FantasyPart.SpireHorn, V(0f, 0f, back) + Turned(a, r * 0.97f), a, b.Is("volcanic") ? Facing.Metal : Facing.Bone, V(1f, 1.05f, 1f));
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < 4; i++) b.Add(FantasyPart.SkullSpike, V(k * (2.2f + 0.5f * i), 0f, bays + 2.2f + 1.3f * i), b.Random.Between(-25f, 25f), Facing.Any, All(b.Random.Between(0.85f, 1.1f)));
					b.Add(FantasyPart.Shards, V(k * 6.6f, 0f, bays - 1f), b.Random.Range(6) * 60f, Facing.Stone, All(1.1f));
				}
				if (!b.Tick("Furnished")) return;
				Lit(b, Facing.Metal, Facing.Metal, bays, y);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < Math.Max(1, (bays - 2) / 2); i++) b.Add(FantasyPart.Coffin, V(k * 2.7f, y, bays - 3f - 3.4f * i), -90f * k);
					b.Nest("lights.spirit-bowl", V(k * 2.6f, y, -bays + 1.3f), 0f, 1f, null, false);
				}
			}
		}

		private static void GoblinShanty(StructureBuild b)
		{
			const float y = 0.2f;
			int huts = b.Whole("Huts");
			bool full = b.Tick("Furnished");
			// Round the fire, their doors to it; a lone one stands in the middle.
			for (int i = 0; i < huts; i++)
			{
				float a = huts == 1 ? 180f : 180f + (i - (huts - 1) * 0.5f) * (huts > 3 ? 68f : 76f);
				int bays = 2 + (i == huts / 2 ? 1 : b.Random.Range(2));
				float far = huts == 1 ? 0f : 3.6f + bays + b.Random.Between(0f, 0.5f);
				using (b.At(Turned(a, far), a + 180f + (huts == 1 ? 0f : b.Random.Between(-7f, 7f))))
				{
					for (int j = 0; j < bays; j++) b.Add(FantasyPart.HallBay, V(0f, y, bays - 1f - 2f * j), 0f, Facing.Board);
					b.Add(FantasyPart.HallFront, V(0f, y, bays), 0f, Facing.Board);
					b.Add(FantasyPart.HallBack, V(0f, y, -bays), 0f, Facing.Board);
					b.Steps(V(0f, 0f, bays + 0.14f + StructureBuild.StairRun(y)), 0f, y, 1.1f);
					b.Goal($"hut {i + 1}", V(0f, y, bays - 1f), 0.6f);
					if (!full) continue;
					b.Nest("furniture.cot", V(-1.15f, y, -bays + 0.2f), 0f, 0.85f, null, false);
					b.Nest(i % 2 == 0 ? "furniture.sacks" : "furniture.pots", V(1f, y, -bays + 0.9f), 0f, 0.55f, null, false);
				}
			}
			if (huts == 1) return;
			b.Nest("lights.fire-pit", V(0f, 0f, 0f), 0f, 0.8f, null, false);
			b.Nest("furniture.cauldron", V(0.4f, 0f, 3f), 0f, 1.1f, s => s.With("Form", 0f), false);
			for (int k = -1; k <= 1; k += 2) b.Add(FantasyPart.SkullSpike, V(k * 1.9f, 0f, 4.4f), 10f * k, Facing.Any, All(0.9f));
		}

		private static void HillHouse(StructureBuild b)
		{
			const float y = 0.2f;
			int bays = b.Whole("Bays");
			Hall(b, Facing.Thatch, bays, y, true, false, 1.5f);
			b.Nest("lights.wayside-lantern", V(1.6f, 0f, bays + 1.6f), 0f, 1f, null, false);
			b.Nest("furniture.bench", V(-2.5f, 0f, bays + 0.75f), 0f, 0.95f, null, false);
			b.Nest("furniture.pots", V(2.6f, 0f, bays + 0.95f), 0f, 0.6f, s => s.With("Count", 2f), false);
			if (!b.Tick("Furnished")) return;
			b.Nest("furniture.fireplace", V(0f, y, -bays + 0.02f), 0f, 0.8f, s => s.With("Logs", 0f), false);
			for (int k = -1; k <= 1; k += 2) b.Nest("furniture.chair", V(k * 1f, y, -bays + 2f), 155f * k, 1f, null, false);
			Along(b, "furniture.bookcase", 1, Facing.Thatch, y, bays - 2.6f, s => s.With("Length", 1f).With("Form", 1f).With("Both sides", 0f), 0.2f);
			Along(b, "furniture.store-shelves", -1, Facing.Thatch, y, -bays + 1.5f, s => s.With("Length", 1f), 0.45f);
			b.Nest("furniture.table", V(-1.2f, y, bays - 2.2f), 90f, 0.8f, s => s.With("Length", 1f).With("Seats", 1f), false);
			if (bays > 4) b.Nest("furniture.bed", V(1.35f, y, 0.2f), -90f, 0.7f, s => s.With("Rank", 1f), false);
			b.Nest("furniture.rug", V(0f, y, -bays + 2.2f), 90f, 0.5f, null, false);
		}
	}
}
