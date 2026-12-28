using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Spires to climb: one part to a storey, a stair along the wall, a crown on the last floor.</summary>
	internal static partial class FantasyTypes
	{
		private static void AddSpires(List<StructureType> list)
		{
			StructureType Spire(string id, string name, string description, Action<StructureBuild> build, int least, int most) =>
				new StructureType("fantasy." + id, name, description, build).Size(18f, 19f, 44f).Budget(130000, 20).Walked()
					.Whole("Floors", least, most, 0, "Floors under the crown. 0 lets the seed choose.").Furnished();

			list.Add(Spire("elven-spire", "Elven spire", "White marble as slender as it dares, a study on every floor and a lantern under a needle of green copper.", ElvenSpire, 3, 7)
				.In("elven", "temperate", "coastal", "mountain").InPlaceOf("ElvenSpire").Choice("Crown", new[] { "Needle", "Leaf dome" }, -1, "What it ends in.").Budget(130000, 22));
			list.Add(Spire("elven-tree-hall", "Tree hall", "Rooms grown in the trunk of one living tree, its crown the last of them.", TreeHall, 2, 5)
				.In("elven", "jungle", "temperate", "swamp").Size(24f, 24f, 30f));
			list.Add(Spire("dark-spire", "Dark spire", "Faceted and black, bound by horned buttresses, with an eye that doesn't close.", DarkSpire, 3, 6)
				.In("blight", "volcanic", "swamp").InPlaceOf("DarkSpire").Choice("Crown", new[] { "Horns round an orb", "Iron spikes" }, -1, "What it ends in."));
			list.Add(Spire("lich-spire", "Lich spire", "The dark spire bound in frost. The skulls on the spikes were the last who knocked.", LichSpire, 3, 6)
				.In("ice", "blight", "northern").InPlaceOf("LichSpire"));
			list.Add(Spire("ice-tower", "Ice tower", "A tower that was poured, not built, and froze on the way up.", IceTower, 2, 5)
				.In("ice", "northern", "mountain"));
			list.Add(Spire("crystal-tower", "Crystal tower", "Grown from one seed crystal. It hums when somebody climbs it.", CrystalTower, 3, 6)
				.In("elven", "ice", "mountain", "desert"));
			list.Add(Spire("coral-tower", "Coral tower", "Portholes, ripples and a dome like an urchin's shell.", CoralTower, 2, 5)
				.In("coastal", "jungle"));
		}

		/// <summary>A tower nobody climbs, for the corners of something larger.</summary>
		/// <param name="tall">How far its crown is stretched upward.</param>
		private static void Turret(StructureBuild b, Vector3 foot, float r, int storeys, Facing make, Facing crown, float tall)
		{
			float wide = r / 3f;
			float turn = b.Random.Range(4) * 90f;
			for (int i = 0; i < storeys; i++) b.Add(FantasyPart.SpireWall, foot + V(0f, -0.15f + 3.2f * i, 0f), turn, make, new Vector3(wide * (float)Math.Pow(FantasyParts.SpireTaper, i), 1f, wide * (float)Math.Pow(FantasyParts.SpireTaper, i)));
			wide *= (float)Math.Pow(FantasyParts.SpireTaper, storeys);
			r = 3f * wide;
			Vector3 top = foot + V(0f, -0.15f + 3.2f * storeys, 0f);
			b.RoundFloor(top, r, Facing.Stone);
			b.Add(FantasyPart.SpireCrown, top, 0f, crown, new Vector3(wide * 1.04f, tall, wide * 1.04f));
		}

		/// <summary>How wide the last floor of a spire is, from the middle: at this one every number of floors leaves room for the stairs and what stands beside them.</summary>
		private const float SpireTop = 3.5f;

		/// <summary>Floors with a stair between them, a crown over the last.</summary>
		/// <param name="furnish">0 nothing, 1 what mages keep, 2 what liches keep, 3 a home.</param>
		internal static void Climbable(StructureBuild b, Vector3 foot, int floors, float high, Facing make, Facing crown, int furnish, bool steps = true, float tall = 1f)
		{
			float Radius(int i) => high / (float)Math.Pow(FantasyParts.SpireTaper, floors - i);
			float low = Radius(0);
			if (steps) b.Steps(V(foot.x, 0f, foot.z + low * 1.02f + StructureBuild.StairRun(foot.y)), 0f, foot.y, 1.8f);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, Radius, (i, floor, r) =>
			{
				b.Add(i == 0 ? FantasyPart.SpireDoor : FantasyPart.SpireWall, floor, i == 0 ? 0f : i * 60f, make, new Vector3(r / 3f, 1f, r / 3f));
				if (i == 0) b.Door(PieceRole.DoorLeaf, floor + V(-StructureMeasures.DoorWidth * 0.5f * r / 3f, 0f, r - 0.3f), 0f, 100f, new Vector3(r / 3f, 1f, 1f));
				if (furnish > 0) Study(b, floor, r, i, furnish);
			}, make == Facing.Log || make == Facing.Coral ? Facing.Board : Facing.Stone);
			float top = Radius(floors);
			b.RoundFloor(climbed.Top, top, make == Facing.Log ? Facing.Board : Facing.Stone, climbed.Open);
			b.Add(FantasyPart.SpireCrown, climbed.Top, 0f, crown, new Vector3(top / 3f, tall, top / 3f));
			b.Goal("the top", climbed.Top + Turned(climbed.Lands + 10f, 0.6f * top), 0.8f);
		}

		/// <summary>Something against the wall where neither this storey's stair nor the one below comes by.</summary>
		private static void Study(StructureBuild b, Vector3 floor, float r, int storey, int kind)
		{
			// Every storey the stair ends beside another twelfth; six to eight further on the wall is free.
			float free = ((6 + 7 * storey) % 12 + 7f) * 30f;
			// The way in keeps its own side free.
			if (storey == 0) free = 270f;
			// Who works here at night has a light on the wall beside it.
			b.Nest(kind == 2 ? "lights.wall-torch" : "lights.sconce", floor + Turned(free - 28f, r * 0.79f), free + 152f, 1f, s =>
			{
				s.With("Height", 1.8f);
				if (kind != 2) s.With("Form", 0f);
			}, false);
			string[] mage = { "furniture.bookcase", "furniture.alchemy-bench", "furniture.desk", "furniture.scroll-rack", "furniture.bed", "furniture.chart-press" };
			string[] lich = { "furniture.weapon-rack", "furniture.alchemy-bench", "furniture.bookcase", "furniture.strongbox", "furniture.scroll-rack", "furniture.desk" };
			string[] home = { "furniture.store-shelves", "furniture.bed", "furniture.desk", "furniture.wardrobe", "furniture.bookcase", "furniture.chest" };
			string type = (kind == 1 ? mage : kind == 2 ? lich : home)[storey % 6];
			float size = type == "furniture.bed" ? 0.62f : 0.72f;
			Vector3 at = floor + Turned(free, r * 0.803f - 0.62f * size - 0.1f);
			b.Nest(type, at, free + 180f, size, s =>
			{
				if (type == "furniture.bookcase" || type == "furniture.store-shelves") s.With("Length", 1f).With("Form", 0f);
				if (type == "furniture.bookcase") s.With("Both sides", 0f);
				if (type == "furniture.weapon-rack") s.With("Count", 1f).With("Form", 0f);
				if (type == "furniture.alchemy-bench") s.With("Shelf", 0f);
				if (type == "furniture.bed") s.With("Rank", 1f).With("Rug", 0f).With("Chest", 0f).With("Night stands", 0f);
				if (type == "furniture.strongbox") s.With("Hoard", 0f);
			}, false);
		}

		private static void ElvenSpire(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			bool leaf = b.Choice("Crown") == "Leaf dome";
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Marble, leaf ? Facing.Bamboo : Facing.Marble, b.Tick("Furnished") ? 1 : 0, true, 1.1f);
			for (int k = 0; k < 4; k++) b.Add(FantasyPart.SpireHorn, Turned(45f + 90f * k, 3.72f), 45f + 90f * k, Facing.Marble, new Vector3(0.75f, 0.85f + 0.05f * floors, 0.8f));
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.crystals", V(k * 1.9f, 0f, 5.4f), 0f, 0.6f, s => s.With("Form", 0f), false);
		}

		private static void TreeHall(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			b.Add(FantasyPart.TreeFoot, V(0f, 0.1f, 0f), 0f, Facing.Any, new Vector3(1.4f, 1.25f, 1.4f));
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Log, Facing.Log, b.Tick("Furnished") ? 3 : 0, true, 1.1f);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.glowcaps", V(k * 3f, 0f, 6.2f), 0f, 0.8f, null, false);
		}

		private static void DarkSpire(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			bool iron = b.Choice("Crown") == "Iron spikes";
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Metal, iron ? Facing.Stone : Facing.Metal, b.Tick("Furnished") ? 2 : 0);
			for (int k = 0; k < 4; k++) b.Add(FantasyPart.SpireHorn, Turned(45f + 90f * k, 4f), 45f + 90f * k, Facing.Metal, new Vector3(1.1f, 0.9f + 0.1f * floors, 1.1f));
			for (int k = 0; k < 5; k++) b.Add(FantasyPart.Shards, Turned(80f + 50f * k, 6.4f), b.Random.Range(6) * 60f, Facing.Stone, All(b.Random.Between(0.6f, 1.1f)));
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.fire-basket", V(k * 2f, 0f, 6.2f), 0f, 1f, null, false);
		}

		private static void LichSpire(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Metal, Facing.Ice, b.Tick("Furnished") ? 2 : 0);
			for (int k = 0; k < 4; k++) b.Add(FantasyPart.SpireHorn, Turned(45f + 90f * k, 4f), 45f + 90f * k, Facing.Ice, new Vector3(1.1f, 0.9f + 0.1f * floors, 1.1f));
			for (int k = 0; k < 8; k++) b.Add(FantasyPart.Shards, Turned(50f + 37f * k, 6.1f + 0.6f * (k % 2)), b.Random.Range(6) * 60f, Facing.Ice, All(b.Random.Between(0.7f, 1.3f)));
			for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 3; i++) b.Add(FantasyPart.SkullSpike, V(k * (1.7f + 0.4f * i), 0f, 5.6f + 1.2f * i), b.Random.Between(-25f, 25f), Facing.Any, All(b.Random.Between(0.85f, 1.1f)));
		}

		private static void IceTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Ice, Facing.Ice, b.Tick("Furnished") ? 3 : 0);
			for (int k = 0; k < 6; k++) b.Add(FantasyPart.Shards, Turned(45f + 54f * k, 5.2f), b.Random.Range(6) * 60f, Facing.Ice, All(b.Random.Between(0.8f, 1.5f)));
		}

		private static void CrystalTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Crystal, Facing.Crystal, b.Tick("Furnished") ? 1 : 0);
			for (int k = 0; k < 7; k++) b.Add(FantasyPart.Shards, Turned(40f + 47f * k, 5.3f), b.Random.Range(6) * 60f, Facing.Crystal, All(b.Random.Between(0.7f, 1.6f)));
		}

		private static void CoralTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			Climbable(b, V(0f, 0.4f, 0f), floors, SpireTop, Facing.Coral, Facing.Coral, b.Tick("Furnished") ? 3 : 0);
			for (int k = 0; k < 2; k++) Turret(b, Turned(130f + 100f * k, 5.6f), 1.7f, Math.Max(1, floors - 2 + k), Facing.Coral, Facing.Coral, 0.55f);
			for (int k = -1; k <= 1; k += 2) b.Nest("lights.crystals", V(k * 1.9f, 0f, 5.8f), 0f, 0.7f, s => s.With("Form", 0f), false);
		}
	}
}
