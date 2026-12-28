using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Goods that stand about, and what hangs on walls or dresses a room.</summary>
	internal static partial class FurnitureTypes
	{
		private static void AddGoods(List<StructureType> list)
		{
			list.Add(Type("barrels", "Barrels", "One barrel or a stack of them, standing or lying with a tap.", 5.2f, 2.4f, 2f, Barrels).InPlaceOf("Barrel").Budget(13000, 5)
				.Choice("Form", new[] { "Standing", "Lying with taps" }, -1, "How they're kept.").Whole("Count", 1, 12, 0, "How many. 0 lets the seed choose.").Tick("Stacked", true, "A second layer on the first."));
			list.Add(Type("crates", "Crates", "Crates in a stack, some nailed shut, one open.", 4.2f, 3f, 2.4f, Crates).InPlaceOf("Crate").Budget(28000, 5)
				.Whole("Wide", 1, 5, 0, "Crates beside one another. 0 lets the seed choose.").Whole("High", 1, 3, 0, "The most over one another. 0 lets the seed choose.").Tick("Deep", false, "A second row in front."));
			list.Add(Type("sacks", "Sacks", "Flour, grain and whatever else comes in sacks.", 3.6f, 2.4f, 1.4f, b =>
			{
				int count = b.Whole("Count");
				Vector3[] at = { new Vector3(0f, 0f, 0.38f), new Vector3(0.95f, 0f, 0.42f), new Vector3(-0.95f, 0f, 0.4f), new Vector3(0.55f, 0f, 0.95f), new Vector3(-0.5f, 0f, 1f) };
				Facing[] make = { Facing.Log, Facing.Any, Facing.Timber, Facing.Any, Facing.Timber };
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Sack, at[i], i == 0 ? b.Random.Between(-8f, 8f) : b.Random.Range(24) * 15f, make[i], All(b.Random.Between(0.92f, 1.08f)));
			}).InPlaceOf("Sacks").Whole("Count", 1, 5, 4, "Heaps and single sacks."));
			list.Add(Type("baskets", "Baskets", "Fruit, washing, and what's under the lid.", 2.4f, 1.8f, 0.9f, b =>
			{
				int count = b.Whole("Count");
				Facing[] make = { Facing.Any, Facing.Thatch, Facing.Cloth, Facing.Thatch, Facing.Any };
				int first = b.Random.Range(3);
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Basket, count == 1 ? Vector3.zero : Round(i * 360f / count, 0.3f + 0.07f * count), b.Random.Range(24) * 15f, make[(first + i) % 5], All(b.Random.Between(0.9f, 1.15f)));
			}).Whole("Count", 1, 5, 3, "How many."));
			list.Add(Type("pots", "Pots and jars", "Storage jars, urns, vases and jugs.", 3f, 2.2f, 1.4f, b =>
			{
				int count = b.Whole("Count");
				Facing[] land = b.Is("elven", "mediterranean", "coastal") ? new[] { Facing.Marble, Facing.Adobe, Facing.Stone, Facing.Metal } : b.Is("volcanic", "mountain", "blight") ? new[] { Facing.Stone, Facing.Adobe, Facing.Stone, Facing.Metal } : new[] { Facing.Adobe, Facing.Adobe, Facing.Metal, Facing.Adobe };
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Pot, count == 1 ? Vector3.zero : Round(i * 137.5f, 0.42f * (float)Math.Sqrt(i + 0.4f)), b.Random.Range(24) * 15f, land[(i + b.Random.Range(2)) % 4], All(b.Random.Between(0.75f, 1.2f)));
			}).Whole("Count", 1, 6, 3, "How many."));
			list.Add(Type("pedestal", "Pedestal", "Somebody's head, an urn or a vase, raised to where it's seen.", 1f, 1f, 2.3f, b =>
			{
				b.Add(FurniturePart.Pedestal, 0f, 0f, 0f, 0f, b.Chance(0.5f) ? Facing.Stone : Facing.Marble);
				int on = b.Whole("Carries");
				if (on == 0) b.Add(FurniturePart.Bust, 0f, 1f, 0f, b.Random.Between(-20f, 20f));
				else if (on == 3) b.Add(FurniturePart.Globe, 0f, 1f, 0f, b.Random.Range(24) * 15f, Facing.Marble);
				else b.Add(FurniturePart.Pot, 0f, 1f, 0f, b.Random.Range(24) * 15f, on == 1 ? Facing.Marble : Facing.Stone, All(0.72f));
			}).Choice("Carries", new[] { "Bust", "Vase", "Urn", "Globe" }, -1, "What stands on it."));
			list.Add(Type("buckets", "Buckets", "One bucket, or three left standing.", 1.4f, 1.4f, 0.6f, b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Bucket, count == 1 ? Vector3.zero : Round(i * 120f + 15f, 0.26f), b.Random.Range(24) * 15f);
			}).Whole("Count", 1, 3, 1, "How many."));
			list.Add(Type("stores", "Mixed stores", "The corner of a cellar or a quay: crates, barrels, sacks, a jar.", 4.4f, 3f, 2f, Stores).Budget(18000, 6).Whole("Much", 1, 3, 2, "How full the corner is."));
			list.Add(Type("log-basket", "Log basket", "Split wood in a basket for the hearth.", 0.8f, 0.8f, 0.8f, b => b.Add(FurniturePart.LogBasket, 0f, 0f, 0f, b.Random.Range(24) * 15f)));
			list.Add(Type("planter", "Planter", "Green for a hall, a terrace or a window: a bush, a palm, a box of flowers.", 4.4f, 2.2f, 1.8f, b =>
			{
				Facing make = Make(b, new[] { Facing.Any, Facing.Thatch, Facing.Timber }, () => b.Is("desert", "jungle", "coastal") ? Facing.Thatch : Any(b, Facing.Any, Facing.Timber));
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Planter, (i - (count - 1) * 0.5f) * 1.06f, 0f, 0f, make == Facing.Timber ? 0f : b.Random.Range(24) * 15f, make, All(b.Random.Between(0.94f, 1.06f)));
			}).Budget(5000, 5).Makes("Clipped bush", "Palm", "Flower box").Whole("Count", 1, 3, 1, "How many in a line."));
		}

		private static void Barrels(StructureBuild b)
		{
			int count = b.Whole("Count");
			if (count == 0) count = b.Random.Pick(1, 3, 3, 5, 6);
			if (b.Whole("Form") == 1)
			{
				count = Math.Min(count, 5);
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Barrel, (i - (count - 1) * 0.5f) * 0.86f, 0f, 0.55f, 0f, Facing.Log);
				if (b.Chance(0.6f)) b.Add(FurniturePart.Bucket, (b.Random.Range(count) - (count - 1) * 0.5f) * 0.86f, 0f, 1.22f, 40f, Facing.Any, All(0.8f));
				return;
			}
			const float pitch = 0.69f;
			// The floor first, two rows when there are many, then as many as stand safely on two or four others.
			int floor = b.Tick("Stacked") && count > 2 ? (count * 2 + 2) / 3 : count, rows = floor > 4 ? 2 : 1, wide = (floor + rows - 1) / rows, left = count - floor;
			for (int i = 0; i < floor; i++) b.Add(FurniturePart.Barrel, (i % wide - (wide - 1) * 0.5f) * pitch, 0f, 0.36f + pitch * (i / wide), b.Random.Range(24) * 15f, Facing.Timber);
			for (int i = 0; i < left && i < wide - 1; i++) b.Add(FurniturePart.Barrel, (i + 0.5f - (wide - 1) * 0.5f) * pitch, 0.9f, 0.36f, b.Random.Range(24) * 15f, Facing.Timber);
		}

		private static void Crates(StructureBuild b)
		{
			int wide = b.Whole("Wide"), high = b.Whole("High");
			if (wide == 0) wide = 1 + b.Random.Range(4);
			if (high == 0) high = 1 + b.Random.Range(3);
			for (int row = 0; row < (b.Tick("Deep") ? 2 : 1); row++)
			{
				for (int i = 0; i < wide; i++)
				{
					float x = (i - (wide - 1) * 0.5f) * 0.79f + b.Random.Between(-0.02f, 0.02f), z = 0.42f + 0.84f * row;
					int tall = Math.Max(1, high - row - (i == 0 && wide > 1 ? 0 : b.Random.Range(high)));
					for (int k = 0; k < tall; k++)
					{
						bool top = k == tall - 1;
						Facing make = top && b.Chance(0.3f) ? Facing.Log : b.Chance(0.5f) ? Facing.Board : Facing.Timber;
						b.Add(FurniturePart.Crate, x + b.Random.Between(-0.03f, 0.03f), 0.7f * k, z, b.Random.Between(-7f, 7f) + 90f * b.Random.Range(4), make);
					}
				}
			}
		}

		private static void Stores(StructureBuild b)
		{
			int much = b.Whole("Much");
			bool mirror = b.Chance(0.5f);
			float s = mirror ? -1f : 1f;
			b.Add(FurniturePart.Crate, -1.1f * s, 0f, 0.42f, b.Random.Between(-5f, 5f), Facing.Board);
			b.Add(FurniturePart.Crate, -1.07f * s, 0.7f, 0.41f, b.Random.Between(-9f, 9f), b.Chance(0.5f) ? Facing.Log : Facing.Timber);
			b.Add(FurniturePart.Barrel, -0.28f * s, 0f, 0.4f, b.Random.Range(24) * 15f, Facing.Timber);
			b.Add(FurniturePart.Sack, 0.32f * s, 0f, 0.36f, b.Random.Range(24) * 15f, Facing.Any);
			if (much < 2) return;
			b.Add(FurniturePart.Barrel, 0.95f * s, 0f, 0.4f, b.Random.Range(24) * 15f, Facing.Timber);
			b.Add(FurniturePart.Sack, 0.15f * s, 0f, 1f, b.Random.Range(24) * 15f, Facing.Timber);
			b.Add(FurniturePart.Pot, -0.62f * s, 0f, 1.08f, b.Random.Range(24) * 15f, Facing.Adobe);
			if (much < 3) return;
			b.Add(FurniturePart.Crate, 1.62f * s, 0f, 0.5f, 90f + b.Random.Between(-5f, 5f), Facing.Timber, All(0.85f));
			b.Add(FurniturePart.Basket, 1.05f * s, 0f, 1.05f, b.Random.Range(24) * 15f, Facing.Any);
			b.Add(FurniturePart.Sack, -1.3f * s, 0f, 1.2f, b.Random.Between(-12f, 12f), Facing.Log, All(0.9f));
			b.Add(FurniturePart.Bucket, 1.6f * s, 0f, 1.15f, 0f);
		}

		// ── What hangs on a wall, lies on a floor or stands for show ──

		private static StructureType OnWall(string id, string name, string description, float wide, float deep, float high, float height, Action<StructureBuild> build) =>
			Type(id, name, description, wide, deep, high, b => { b.Afloat(); build(b); }).Number("Height", height * 0.6f, height * 1.4f, height, "How high its middle hangs, in metres.");

		private static void AddWalls(List<StructureType> list)
		{
			list.Add(Type("rug", "Rug", "A woven rug, a round one of rags, or a bear's skin.", 5f, 4.2f, 0.6f, b =>
			{
				Facing make = Make(b, new[] { Facing.Cloth, Facing.Board, Facing.Bone }, () => Rough(b) ? Any(b, Facing.Bone, Facing.Board) : Any(b, Facing.Cloth, Facing.Board));
				float size = b.Number("Scale");
				b.Add(FurniturePart.Rug, 0f, 0f, 0f, 0f, make, make == Facing.Bone ? All(Math.Min(size, 1.3f)) : new Vector3(size, 1f, size));
			}).Makes("Woven", "Round, of rags", "Bear skin").Number("Scale", 0.7f, 2.2f, 1f, "How large."));
			list.Add(OnWall("curtains", "Curtains", "Drawn aside from a window or a doorway.", 3f, 0.5f, 4f, 2.5f, b => b.Add(FurniturePart.Curtain, 0f, 0f, 0f, 0f, Facing.Any, new Vector3(b.Number("Wide") / 2f, b.Number("Height") / 2.5f, 1f))).Number("Wide", 1.2f, 2.4f, 2f, "From side to side."));
			list.Add(OnWall("tapestry", "Tapestry", "A tree and two harts, woven, for a cold wall.", 6.6f, 0.4f, 4f, 1.7f, b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Tapestry, (i - (count - 1) * 0.5f) * 2.1f, b.Number("Height") - 1.6f + (count == 1 ? 0f : 0f), 0f);
			}).Whole("Count", 1, 3, 1, "How many in a row."));
			list.Add(Type("screen", "Folding screen", "Three leaves of painted paper to undress or whisper behind.", 2.2f, 1f, 2f, b => b.Add(FurniturePart.Screen, 0f, 0f, 0f)).In("elven", "jungle", "mountain", "mediterranean"));
			list.Add(Type("standing-mirror", "Standing mirror", "Glass in a frame that tilts.", 1.1f, 0.9f, 2f, b => b.Add(FurniturePart.Mirror, 0f, 0f, 0.02f, 0f, Facing.Timber)));
			list.Add(OnWall("wall-mirror", "Wall mirror", "Glass in a gilded frame.", 1.2f, 0.7f, 3.4f, 1.6f, b => b.Add(FurniturePart.Mirror, 0f, b.Number("Height") - 1.6f, 0f, 0f, Facing.Marble)));
			list.Add(OnWall("painting", "Paintings", "Forebears and far hills, one or a wall of them.", 4.6f, 0.3f, 3.6f, 1.7f, b =>
			{
				int count = b.Whole("Count"), of = b.Whole("Subject");
				for (int i = 0; i < count; i++)
				{
					bool face = of == 0 || of == 2 && i % 2 == 1;
					b.Add(FurniturePart.Painting, (i - (count - 1) * 0.5f) * (of == 0 ? 0.95f : 1.2f), b.Number("Height") - 1.7f, 0f, 0f, face ? Facing.Marble : Facing.Timber);
				}
			}).Whole("Count", 1, 3, 1, "How many beside one another.").Choice("Subject", new[] { "Portraits", "Landscapes", "Both" }, -1, "What's painted."));
			list.Add(OnWall("trophy", "Trophy", "A stag's head, a horned skull, or arms won in a fight.", 1.4f, 0.9f, 3.8f, 1.95f, b =>
				b.Add(FurniturePart.Trophy, 0f, b.Number("Height") - 1.95f, 0f, 0f, Make(b, new[] { Facing.Timber, Facing.Bone, Facing.Metal }, () => b.Is("blight", "volcanic", "desert", "steppe") ? Facing.Bone : Any(b, Facing.Timber, Facing.Metal)))).Makes("Stag's head", "Horned skull", "Shield and swords"));
			list.Add(OnWall("coat-pegs", "Coat pegs", "A cloak, a hat and a satchel by the door.", 1.6f, 0.5f, 2.8f, 1.75f, b => b.Add(FurniturePart.CoatPegs, 0f, b.Number("Height") - 1.75f, 0f)));

			list.Add(Type("weapon-rack", "Weapon rack", "Swords, spears and axes, on a stand or on pegs in the wall.", 5.2f, 0.9f, 2.4f, b =>
			{
				Facing make = b.Whole("Form") == 0 ? Facing.Timber : Facing.Board;
				int count = b.Whole("Count");
				if (make == Facing.Board) b.Afloat();
				for (int i = 0; i < count; i++) b.Add(FurniturePart.WeaponRack, (i - (count - 1) * 0.5f) * 1.62f, 0f, make == Facing.Board ? 0f : 0.05f, 0f, make);
			}).InPlaceOf("WeaponRack").Choice("Form", new[] { "Stand", "On the wall" }, -1, "Where they're kept.").Whole("Count", 1, 3, 1, "How many in a row."));
			list.Add(Type("armour-stand", "Armour stand", "Plate with a great helm, or mail with a shield.", 5.2f, 1.2f, 2.1f, b =>
			{
				Facing make = Make(b, new[] { Facing.Metal, Facing.Cloth }, () => b.Is("northern", "ice", "steppe", "swamp") ? Facing.Cloth : Any(b, Facing.Metal, Facing.Cloth));
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.ArmourStand, (i - (count - 1) * 0.5f) * 1.2f, 0f, 0.45f, b.Random.Between(-6f, 6f), make);
			}).InPlaceOf("ArmourStand").Budget(6000, 6).Makes("Plate", "Mail").Whole("Count", 1, 4, 1, "How many in a row."));
			list.Add(Type("bow-rack", "Bow rack", "Strung bows on pegs, arrows in tubs under them.", 1.7f, 1.2f, 2.2f, b =>
			{
				int form = b.Whole("Form");
				if (form != 1) b.Afloat();
				if (form != 1) b.Add(FurniturePart.BowRack, 0f, 0f, 0f, 0f, Facing.Timber);
				if (form != 0) b.Add(FurniturePart.BowRack, 0f, 0f, form == 2 ? 0.2f : 0f, 0f, Facing.Log);
			}).InPlaceOf("BowRack").Choice("Form", new[] { "Bows", "Arrow tubs", "Both" }, -1, "What's kept there."));
		}
	}
}
