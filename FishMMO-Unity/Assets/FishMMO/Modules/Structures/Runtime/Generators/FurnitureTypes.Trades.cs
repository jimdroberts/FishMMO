using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Trades, learning, kitchens and cells, and corners furnished ready to use.</summary>
	internal static partial class FurnitureTypes
	{
		private static readonly string[] alone = { "The bench", "With tools on the wall", "With tools and a stool" };

		/// <summary>A trade's bench at a wall, with what the trade keeps round it.</summary>
		private static StructureType Bench(string id, string name, string description, FurniturePart part, string[] makes = null, Facing[] facings = null, float wide = 2.6f, bool tools = true, float high = 2.2f)
		{
			StructureType type = Type(id, name, description, wide, 2.1f, high, b =>
			{
				Facing make = facings == null ? Facing.Any : facings[b.Whole("Form")];
				b.Add(part, 0f, 0f, part == FurniturePart.ShavingHorse || part == FurniturePart.DressForm ? 0.8f : make == Facing.Any || part == FurniturePart.Workbench ? 0f : 0.55f, 0f, make);
				int with = tools ? b.Whole("With") : 0;
				if (with > 0)
				{
					b.Afloat();
					b.Add(FurniturePart.ToolRack, 0f, 0f, 0f);
				}
				if (with > 1) b.Add(FurniturePart.Stool, b.Random.Between(-0.3f, 0.3f), 0f, 1.25f, b.Random.Range(24) * 15f, StoolOf(b));
			}).Budget(6000, 6);
			if (makes != null) type.Choice("Form", makes, -1, "Which part of the trade.");
			return tools ? type.Choice("With", alone, 1, "What stands with it. The tools want a wall behind them.") : type;
		}

		private static void AddTrades(List<StructureType> list)
		{
			list.Add(Type("bar-counter", "Bar counter", "A counter with stools before it and casks and shelves behind.", 11f, 3.6f, 2.2f, Bar).InPlaceOf("BarCounter").Budget(38000, 9)
				.Makes("Panelled", "Slab on casks", "Stone, with jars let in").Whole("Length", 1, 5, 2, "In lengths of 2 m.").Tick("Stools", true, "Stools for the drinkers.").Tick("Behind", true, "Shelves and tapped casks behind it."));
			list.Add(Type("counting-table", "Counting table", "Scales, stacks of coin and the day's book, behind a grille or on green cloth.", 2f, 2f, 2.2f, b =>
			{
				b.Add(FurniturePart.CountingTable, 0f, 0f, 0f, 0f, b.Whole("Form") == 0 ? Facing.Timber : Facing.Cloth);
				if (b.Tick("Stool")) b.Add(FurniturePart.Stool, 0.1f, 0f, -0.75f, 20f, Facing.Metal);
			}).InPlaceOf("CountingTable").Choice("Form", new[] { "With a grille", "Open" }, -1, "How far the customers are trusted.").Tick("Stool", true, "A high stool behind it."));
			list.Add(Type("display-case", "Display case", "Rings, a crown and loose stones under bars.", 5f, 0.9f, 1.3f, b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.DisplayCase, (i - (count - 1) * 0.5f) * 1.5f, 0f, 0f);
			}).Budget(6000, 5).Whole("Count", 1, 3, 1, "How many beside one another."));
			list.Add(Bench("workbench", "Workbench", "A joiner's bench with its vice, or a smith's.", FurniturePart.Workbench, new[] { "Joiner", "Smith" }, new[] { Facing.Any, Facing.Metal }).InPlaceOf("Workbench"));
			list.Add(Bench("shaving-horse", "Shaving horse", "Sit astride, foot on the clamp, and draw the knife.", FurniturePart.ShavingHorse, null, null, 2f, false));
			list.Add(Bench("cutting-table", "Cutting table", "Cloth on the table, shears on the cloth, bolts under it.", FurniturePart.CuttingTable, null, null, 2.6f, false).InPlaceOf("CuttingTable"));
			list.Add(Bench("dress-form", "Dress form", "A doublet or a gown waiting for its last fitting.", FurniturePart.DressForm, new[] { "Doublet", "Gown" }, new[] { Facing.Timber, Facing.Cloth }, 1.4f, false).InPlaceOf("DressForm"));
			list.Add(Bench("leather-bench", "Leather bench", "Hide, awls and mallet, or a stitching horse.", FurniturePart.StitchingBench, new[] { "Bench", "Stitching horse" }, new[] { Facing.Any, Facing.Board }).InPlaceOf("StitchingBench"));
			list.Add(Bench("fletching-bench", "Fletching bench", "Shafts, feathers and glue, or a bow on the tillering post.", FurniturePart.FletchingBench, new[] { "Arrows", "Bow" }, new[] { Facing.Any, Facing.Timber }).InPlaceOf("FletchingBench"));
			list.Add(Type("cobbler-bench", "Cobbler's bench", "A boot on the last, or a rack of finished pairs.", 3.4f, 1.4f, 1.6f, b =>
			{
				int form = b.Whole("Form");
				if (form != 1) b.Add(FurniturePart.CobblerBench, form == 2 ? -0.7f : 0f, 0f, form == 2 ? 0.45f : 0f);
				if (form != 0) b.Add(FurniturePart.CobblerBench, form == 2 ? 0.85f : 0f, 0f, 0f, 0f, Facing.Timber);
			}).InPlaceOf("CobblerBench").Budget(7000, 5).Choice("Form", new[] { "Bench", "Rack of boots", "Both" }, -1, "What stands there."));
			list.Add(Type("jeweller-bench", "Jeweller's bench", "Cut out for the body, a skin to catch the gold.", 1.8f, 1.8f, 1.4f, b =>
			{
				b.Add(FurniturePart.JewellerBench, 0f, 0f, 0f);
				if (b.Tick("Stool")) b.Add(FurniturePart.Stool, 0f, 0f, 1.1f, 0f, StoolOf(b));
			}).InPlaceOf("JewellerBench").Tick("Stool", true, "A stool at it."));
			list.Add(Type("potter-wheel", "Potter's wheel", "A kick wheel with a jar half drawn up.", 3f, 1.8f, 1.4f, b =>
			{
				b.Add(FurniturePart.PotterWheel, 0f, 0f, 0.6f);
				if (!b.Tick("Pots")) return;
				b.Add(FurniturePart.Pot, 0.95f, 0f, 0.4f, 0f, Facing.Adobe);
				b.Add(FurniturePart.Pot, 1.15f, 0f, 1f, 70f, Facing.Adobe, All(0.7f));
			}).Tick("Pots", true, "Finished jars beside it."));
			list.Add(Type("grindstone", "Grindstone", "For every edge in the village.", 1.2f, 1.4f, 1.3f, b => b.Add(FurniturePart.Grindstone, 0f, 0f, 0.55f)));
			list.Add(Type("anvil", "Anvil", "On its block, the hammer still on it.", 1.8f, 1.2f, 1.1f, b =>
			{
				b.Add(FurniturePart.Anvil, 0f, 0f, 0.4f, b.Random.Between(-20f, 20f));
				if (b.Tick("Quench")) b.Add(FurniturePart.Bucket, -0.6f, 0f, 0.35f, 30f, Facing.Any, All(1.15f));
			}).Tick("Quench", true, "A bucket to quench in."));
			list.Add(Type("butcher-block", "Butcher's block", "A ham, sausages and the cleaver.", 1.3f, 1f, 1.3f, b => b.Add(FurniturePart.ButcherBlock, 0f, 0f, 0.42f)));
			list.Add(Type("loom", "Loom", "A treadle loom, the cloth already long.", 3.4f, 2.6f, 2.1f, b =>
			{
				b.Add(FurniturePart.Loom, 0f, 0f, 0.85f);
				if (b.Tick("Seat")) b.Add(FurniturePart.Bench, 0f, 0f, 2.05f, 0f, Facing.Timber, new Vector3(0.6f, 1.1f, 1f));
				if (b.Tick("Baskets")) b.Add(FurniturePart.Basket, 1.25f, 0f, 0.9f, 0f, Facing.Cloth);
			}).Budget(5000, 8).Tick("Seat", true, "The weaver's bench.").Tick("Baskets", true, "Yarn in a basket."));
			list.Add(Type("spinning-wheel", "Spinning wheel", "Wool on the distaff, thread on the bobbin.", 1.6f, 2f, 1.5f, b =>
			{
				b.Add(FurniturePart.SpinningWheel, 0f, 0f, 0.4f);
				if (b.Tick("Stool")) b.Add(FurniturePart.Stool, -0.15f, 0f, 1.15f, 30f, Facing.Timber);
			}).Tick("Stool", true, "A stool at it."));
		}

		private static void Bar(StructureBuild b)
		{
			Facing make = Make(b, new[] { Facing.Timber, Facing.Log, Facing.Stone }, () => b.Is("mediterranean", "desert", "volcanic", "mountain") ? Facing.Stone : Rough(b) ? Facing.Log : Facing.Timber);
			int length = b.Whole("Length");
			for (int i = 0; i < length; i++)
			{
				float x = (i - (length - 1) * 0.5f) * 2f;
				b.Add(FurniturePart.BarCounter, x, 0f, 0f, 0f, make);
				if (b.Tick("Stools")) for (int k = -1; k <= 1; k += 2) if (b.Chance(0.85f)) b.Add(FurniturePart.Stool, x + k * 0.5f, 0f, 0.72f + b.Random.Between(0f, 0.12f), b.Random.Range(24) * 15f, Facing.Metal);
				if (b.Chance(0.75f)) b.Add(FurniturePart.TopSet, x + b.Random.Between(-0.4f, 0.4f), 1.082f, 0.02f, b.Chance(0.5f) ? 0f : 180f, b.Chance(0.5f) ? Facing.Metal : Facing.Timber, All(0.8f));
				if (!b.Tick("Behind")) continue;
				if (i % 2 == 0) b.Add(FurniturePart.Shelving, x, 0f, -1.75f);
				else for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.Barrel, x + k * 0.45f, 0f, -1.22f, 0f, Facing.Log);
			}
		}

		// ── Learning and craft of the other kind, music ──

		private static void AddLore(List<StructureType> list)
		{
			list.Add(Type("alchemy-bench", "Alchemy bench", "Flasks, an alembic over its flame, a book; or a brick furnace; or a cauldron.", 2.8f, 2f, 2f, b =>
			{
				int form = b.Whole("Form");
				if (form == 2) b.Add(FurniturePart.Cauldron, 0f, 0f, 0.6f, b.Random.Range(24) * 15f, Facing.Any);
				else b.Add(FurniturePart.AlchemyBench, 0f, 0f, 0f, 0f, form == 0 ? Facing.Any : Facing.Stone);
				if (!b.Tick("Shelf")) return;
				b.Add(FurniturePart.WallShelf, 0f, 1.75f, 0f, 0f, Facing.Stone);
				b.Afloat();
			}).InPlaceOf("AlchemyBench").Budget(6000, 7).Choice("Form", new[] { "Bench", "Furnace", "Cauldron" }, -1, "What's brewed on.").Tick("Shelf", false, "A shelf of potions on the wall behind it."));
			list.Add(Type("cauldron", "Cauldron", "Something green on its own legs, or a stew under three poles.", 1.6f, 1.6f, 1.8f, b => b.Add(FurniturePart.Cauldron, 0f, 0f, 0f, b.Random.Range(24) * 15f, b.Whole("Form") == 0 ? Facing.Any : Facing.Metal))
				.Choice("Form", new[] { "Brew", "Stew pot" }, -1, "What's in it."));
			list.Add(Type("enchanting-table", "Enchanting table", "A circle let into black stone, or a desk of runes round an open book.", 1.9f, 1.4f, 1.6f, b => b.Add(FurniturePart.EnchantingTable, 0f, 0f, 0f, 0f, Make(b, new[] { Facing.Stone, Facing.Timber }, () => Any(b, Facing.Stone, Facing.Timber))))
				.Makes("Stone circle", "Rune desk"));
			list.Add(Type("chart-press", "Chart press", "Charts lying flat in shallow drawers, a globe on top.", 1.7f, 1.3f, 1.6f, b => b.Add(FurniturePart.ChartPress, 0f, 0f, 0.02f)).InPlaceOf("ChartPress"));
			list.Add(Type("globe", "Globe", "The world as far as anybody knows it, on the floor or for a desk.", 1.3f, 1.3f, 1.4f, b => b.Add(FurniturePart.Globe, 0f, 0f, 0f, b.Random.Range(24) * 15f, b.Whole("Form") == 0 ? Facing.Any : Facing.Marble))
				.Choice("Form", new[] { "Floor stand", "For a desk" }, 0, "How large."));
			list.Add(Type("telescope", "Telescope", "Brass on three legs, pointed at the sky.", 1.5f, 1.6f, 2f, b => b.Add(FurniturePart.Telescope, 0f, 0f, 0f, b.Random.Range(8) * 45f)));
			list.Add(Type("orrery", "Orrery", "Worlds on brass rings that turn about a little sun.", 2.6f, 2.6f, 2.8f, b =>
			{
				float size = b.Number("Scale");
				b.Add(FurniturePart.Orrery, 0f, 0f, 0f, 0f, Facing.Any, All(size));
				b.Turning(FurniturePart.Orrery, new Vector3(0f, 1.45f * size, 0f), 0f, new Vector3(0f, 1f, 0f), b.Number("Speed"), Facing.Metal, All(size));
			}).In("elven", "volcanic", "mountain").Number("Scale", 0.7f, 1.5f, 1f, "How large.").Number("Speed", 0f, 60f, 14f, "Degrees in a second."));
			list.Add(Type("hourglass", "Great hourglass", "An hour, or a day, of sand.", 1f, 1f, 1.7f, b => b.Add(FurniturePart.Hourglass, 0f, 0f, 0f, b.Random.Range(24) * 15f, Facing.Any, All(b.Number("Scale")))).Number("Scale", 0.3f, 1.4f, 1f, "How large."));
			list.Add(Type("book-piles", "Piles of books", "Books that found no shelf.", 2.4f, 1.8f, 0.6f, b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.BookPile, count == 1 ? Vector3.zero : Round(i * 137.5f, 0.3f * (float)Math.Sqrt(i + 0.5f)), b.Random.Range(24) * 15f, Facing.Any, All(b.Random.Between(0.9f, 1.2f)));
			}).Whole("Count", 1, 5, 2, "How many."));
			list.Add(Type("harp", "Harp", "A tall harp and the stool to play it from.", 1.4f, 2f, 2f, b =>
			{
				b.Add(FurniturePart.Harp, 0f, 0f, 0.6f, 0f);
				if (b.Tick("Stool")) b.Add(FurniturePart.Stool, 0.1f, 0f, -0.25f, 0f, StoolOf(b));
			}).In("elven", "northern", "temperate").Tick("Stool", true, "A stool at it."));
			list.Add(Type("lute", "Lute", "Left on a stool for whoever plays next.", 0.8f, 0.8f, 1.5f, b => b.Add(FurniturePart.Lute, 0f, 0f, 0f)));
			list.Add(Type("drums", "Drums", "Two laced drums and their sticks.", 1.3f, 1f, 1.1f, b => b.Add(FurniturePart.Drum, 0f, 0f, 0f)));
			list.Add(Type("organ", "Organ", "Pipes to the ceiling, stops, pedals and a bench.", 2.6f, 2.6f, 3.4f, b =>
			{
				b.Add(FurniturePart.Organ, 0f, 0f, 0.02f);
				if (b.Tick("Bench")) b.Add(FurniturePart.Bench, 0f, 0f, 1.3f, 0f, Facing.Timber, new Vector3(0.6f, 1f, 1f));
			}).Budget(6000, 5).Tick("Bench", true, "The player's bench."));
			list.Add(Type("gong", "Gong", "One stroke calls the house to dinner, three to arms.", 2.1f, 0.9f, 2f, b => b.Add(FurniturePart.Gong, 0f, 0f, 0f)).In("jungle", "mountain", "elven", "desert"));
		}

		// ── Kitchens, wash rooms, cells, ways up ──

		private static readonly Facing[] hearths = { Facing.Stone, Facing.Brick, Facing.Marble, Facing.Adobe };

		private static Facing HearthOf(StructureBuild b) => b.Is("desert", "steppe", "jungle") ? Facing.Adobe : b.Is("elven", "mediterranean") ? Facing.Marble : b.Is("temperate", "coastal", "swamp") ? Any(b, Facing.Brick, Facing.Stone) : Facing.Stone;

		private static void AddRooms(List<StructureType> list)
		{
			list.Add(Type("fireplace", "Fireplace", "A hearth against a wall with its fire lit.", 3.6f, 1.8f, 3f, b =>
			{
				b.Add(FurniturePart.Fireplace, 0f, 0f, 0f, 0f, Make(b, hearths, () => HearthOf(b)));
				if (b.Tick("Logs")) b.Add(FurniturePart.LogBasket, 1.4f, 0f, 0.4f, 20f);
			}).InPlaceOf("Hearth").Budget(4000, 8).Makes("Field stone", "Brick", "Marble", "Clay").Tick("Logs", true, "A basket of logs beside it."));
			list.Add(Type("oven", "Oven", "A baker's dome with loaves on the sill, or an iron range.", 2.4f, 1.8f, 3f, b => b.Add(FurniturePart.Oven, 0f, 0f, 0f, 0f, b.Whole("Form") == 0 ? Facing.Brick : Facing.Metal))
				.Choice("Form", new[] { "Baker's oven", "Iron range" }, -1, "What kind."));
			list.Add(Type("kitchen-bench", "Kitchen bench", "Dough, bowls and a sack of flour, pans on the wall over it.", 3.6f, 1f, 2.3f, b =>
			{
				b.Add(FurniturePart.KitchenBench, 0f, 0f, 0.02f);
				if (b.Tick("Pans")) b.Add(FurniturePart.PotRack, 0f, 0f, 0f);
				if (b.Tick("Barrel")) b.Add(FurniturePart.Barrel, 1.25f, 0f, 0.4f, 0f, Facing.Timber);
				if (b.Tick("Pans")) b.Afloat();
			}).Budget(5000, 6).Tick("Pans", true, "Pans and ladles on the wall.").Tick("Barrel", true, "A barrel of water."));
			list.Add(Type("bathtub", "Bath tub", "A cooper's tub, one of beaten metal, or a marble bath.", 3.4f, 2.4f, 1.9f, b =>
			{
				Facing make = Make(b, new[] { Facing.Timber, Facing.Metal, Facing.Marble }, () => b.Is("elven", "mediterranean") ? Facing.Marble : b.Is("desert", "coastal") ? Facing.Metal : Facing.Timber);
				b.Add(FurniturePart.Bathtub, 0f, 0f, 0f, 0f, make);
				if (b.Tick("Screen")) b.Add(FurniturePart.Screen, 0.1f, 0f, -0.95f);
			}).Makes("Wooden tub", "Beaten metal", "Marble").Tick("Screen", false, "A folding screen behind it."));
			list.Add(Type("washstand", "Washstand", "Jug, basin and a towel.", 1.2f, 0.8f, 2.6f, b =>
			{
				b.Add(FurniturePart.Washstand, 0f, 0f, 0.02f);
				if (b.Tick("Mirror")) b.Add(FurniturePart.Mirror, 0f, 0.2f, 0.02f, 0f, Facing.Marble, new Vector3(0.7f, 1f, 1f));
			}).Tick("Mirror", false, "A mirror over it."));

			list.Add(Type("ladder", "Ladder", "Against a wall, a loft or a stack.", 1.3f, 1.4f, 5f, b =>
			{
				float high = b.Number("Height");
				// The rungs stay as far apart as a leg likes them: it is made narrower or wider in height, never much.
				b.Add(FurniturePart.Ladder, 0f, 0f, 0f, 0f, b.Is("jungle", "swamp") ? Facing.Bamboo : Facing.Any, new Vector3(1f, high / 3.35f, Math.Min(1.2f, Math.Max(0.75f, high / 3.35f))));
			}).InPlaceOf("Ladder", "LadderShort").Number("Height", 2.2f, 4.8f, 3.2f, "How high it reaches, in metres."));
			list.Add(Type("rope-ladder", "Rope ladder", "Down from a ship's side, a tree house or a hatch.", 0.8f, 0.6f, 12.4f, b => Rope(b, FurniturePart.RopeLadder, Facing.Any))
				.InPlaceOf("RopeLadder", "RopeLadderShort").Number("Height", 1.5f, 12f, 3f, "How high the hook is over the floor, in metres."));
			list.Add(Type("climbing-rope", "Climbing rope", "A rope with knots, or with loops for the feet.", 0.6f, 0.6f, 12.4f, b => Rope(b, FurniturePart.ClimbRope, b.Whole("Form") == 0 ? Facing.Any : Facing.Cloth))
				.InPlaceOf("ClimbRope").Number("Height", 1.5f, 12f, 3f, "How high the hook is over the floor, in metres.").Choice("Form", new[] { "Knots", "Loops" }, -1, "What the feet find."));
			list.Add(Type("door-leaf", "Door leaf", "A door off its frame: planks on ledges, studded, or plated with iron.", 1.4f, 0.4f, 2.8f, b => b.Add(FurniturePart.DoorLeaf, -0.5f * b.Number("Wide"), 0f, 0f, 0f, Make(b, new[] { Facing.Timber, Facing.Board, Facing.Metal }, () => b.Is("volcanic", "blight") ? Facing.Metal : Any(b, Facing.Timber, Facing.Board)), new Vector3(b.Number("Wide"), b.Number("High") / 2f, 1f)))
				.InPlaceOf("DoorLeaf").Makes("Ledged planks", "Studded oak", "Iron plates").Number("Wide", 0.7f, 1.3f, 1f, "In metres.").Number("High", 1.6f, 2.6f, 2f, "In metres."));

			list.Add(Type("cage", "Cage", "For a prisoner under the ceiling, a beast on the floor, or a songbird.", 2f, 1.6f, 6.4f, b =>
			{
				int form = b.Whole("Form");
				if (form == 1) b.Add(FurniturePart.Cage, 0f, 0f, 0f, 0f, Facing.Timber);
				else if (form == 2) b.Add(FurniturePart.Cage, 0f, 0f, 0f, 0f, Facing.Bamboo);
				else
				{
					b.Afloat();
					float hook = b.Number("Height");
					b.Add(FurniturePart.Cage, 0f, hook, 0f, 0f, Facing.Stone, new Vector3(1f, Math.Max(0.3f, hook - 3.1f), 1f));
					b.Swaying(FurniturePart.Cage, new Vector3(0f, hook - Math.Max(0.3f, hook - 3.1f), 0f), 0f, 4f, null, 0.22f, Facing.Metal);
				}
			}).Choice("Form", new[] { "Hanging cage", "Beast cage", "Bird cage" }, -1, "What it's for.").Number("Height", 2.6f, 6f, 4f, "How high the ceiling hook of the hanging one is, in metres."));
			list.Add(Type("pillory", "Pillory", "Head and hands through the board, for an afternoon.", 1.8f, 1.5f, 1.9f, b => b.Add(FurniturePart.Pillory, 0f, 0f, 0f)).InPlaceOf("Pillory"));
			list.Add(Type("gallows", "Gallows", "Six steps up. The town would rather not look at it.", 3f, 4.4f, 4.2f, b => { b.Add(FurniturePart.Gallows, 0f, 0f, 0f); b.Goal("the deck", new Vector3(0.2f, 1.2f, 0.5f), 0.6f); }).InPlaceOf("Gallows").Walked());
			list.Add(OnWall("shackles", "Shackles", "Irons on a wall, and days scratched beside them.", 2f, 0.4f, 2.6f, 1.72f, b => b.Add(FurniturePart.Shackles, 0f, b.Number("Height") - 1.72f, 0f)));
		}

		private static void Rope(StructureBuild b, FurniturePart part, Facing make)
		{
			b.Afloat();
			float high = b.Number("Height") - 0.08f;
			int parts = (int)Math.Ceiling(high / 3.6f);
			// The last loop ends just over the floor.
			for (int i = 0; i < parts; i++) b.Add(part, 0f, high + 0.08f - high / parts * i, 0f, 0f, make, new Vector3(1f, high / parts / 3.02f, 1f));
		}

		// ── Corners furnished ready to use ──

		private static void AddSets(List<StructureType> list)
		{
			list.Add(Type("hearth-corner", "Hearth corner", "Two chairs, a rug and books before a fire.", 4.4f, 3.8f, 3f, b =>
			{
				b.Add(FurniturePart.Fireplace, 0f, 0f, 0f, 0f, HearthOf(b));
				b.Add(FurniturePart.LogBasket, 1.4f, 0f, 0.4f, 20f);
				b.Add(FurniturePart.Rug, 0f, 0f, 2.1f, 0f, Rough(b) ? Facing.Bone : Facing.Cloth, Rough(b) ? All(1.1f) : new Vector3(1.15f, 1f, 1.2f));
				Facing chair = b.Is("swamp", "ice") ? Facing.Log : b.Is("desert", "steppe") ? Facing.Metal : Any(b, Facing.Cloth, Facing.Board);
				b.Add(FurniturePart.Chair, -1.35f, 0f, 2.55f, 132f, chair);
				b.Add(FurniturePart.Chair, 1.35f, 0f, 2.55f, 228f, chair);
				if (b.Tick("Books")) b.Add(FurniturePart.BookPile, -1.55f, 0f, 1.6f, 60f);
				if (b.Is("elven", "desert", "mediterranean")) return;
				b.Add(FurniturePart.Trophy, 0f, 0.25f, 0.42f, 0f, Any(b, Facing.Timber, Facing.Metal, Facing.Bone));
			}).Budget(10000, 13).Tick("Books", true, "A pile of books by a chair."));
			list.Add(Type("study", "Study", "A desk before a wall of books, a globe, a rug.", 5.4f, 3.8f, 2.6f, b =>
			{
				for (int i = -1; i <= 1; i++) b.Add(FurniturePart.Bookcase, i * 1.3f, 0f, 0.02f, 0f, i == 0 && b.Chance(0.3f) ? Facing.Board : Facing.Timber);
				b.Add(FurniturePart.Rug, 0f, 0f, 2.3f, 0f, Facing.Cloth, new Vector3(1.7f, 1f, 1.7f));
				b.Add(FurniturePart.Desk, 0f, 0f, 2.65f, 180f, Facing.Timber);
				b.Add(FurniturePart.Chair, 0f, 0f, 1.05f, 0f, Facing.Board);
				b.Add(FurniturePart.Globe, 1.75f, 0f, 1.5f, 30f, Facing.Any);
				b.Add(FurniturePart.BookPile, -1.35f, 0f, 1.6f, 10f);
			}).Budget(26000, 7));
			list.Add(Type("reading-corner", "Reading corner", "A low case, a wing chair and a plant.", 3.4f, 2f, 1.7f, b =>
			{
				b.Add(FurniturePart.Bookcase, -0.5f, 0f, 0.02f, 0f, Facing.Board);
				b.Add(FurniturePart.Chair, 0.85f, 0f, 0.35f, -20f, Facing.Cloth);
				b.Add(FurniturePart.BookPile, 0.35f, 0f, 1.15f, 40f);
				b.Add(FurniturePart.Planter, -1.42f, 0f, 0.42f, 0f, Facing.Any, All(0.85f));
			}).Budget(8000, 7));
			list.Add(Type("music-corner", "Music corner", "Harp, lute and drums on a rug, for a hall or an inn.", 4f, 3f, 2f, b =>
			{
				b.Add(FurniturePart.Rug, 0f, 0f, 1.1f, 0f, Any(b, Facing.Cloth, Facing.Board), new Vector3(1.5f, 1f, 1.4f));
				b.Add(FurniturePart.Harp, -0.95f, 0.012f, 1f, -35f);
				b.Add(FurniturePart.Stool, -0.35f, 0.012f, 0.55f, 0f, StoolOf(b));
				b.Add(FurniturePart.Lute, 0.35f, 0.012f, 1.2f, -15f);
				b.Add(FurniturePart.Drum, 1.2f, 0.012f, 0.9f, -25f);
			}).Budget(7000, 7));
			list.Add(Type("witch-corner", "Witch's corner", "A cauldron, herbs, a skull or two and somebody in a cage: only a bird.", 4.6f, 2.6f, 2.3f, b =>
			{
				b.Add(FurniturePart.HerbShelf, -1f, 0f, 0.02f);
				b.Add(FurniturePart.Cauldron, 0.55f, 0f, 1.35f, 0f, Facing.Any);
				b.Add(FurniturePart.Shelving, 0.85f, 0f, 0.02f);
				b.Add(FurniturePart.Cage, 1.85f, 0f, 0.9f, 0f, Facing.Bamboo);
				b.Add(FurniturePart.BookPile, -0.6f, 0f, 1.2f, 25f);
				b.Add(FurniturePart.Basket, -1.6f, 0f, 1f, 0f, Facing.Thatch);
			}).In("swamp", "blight", "temperate", "northern").Budget(11000, 9));
			list.Add(Type("guard-corner", "Guard corner", "Arms on a stand, dice on the table.", 4.8f, 2.8f, 2.2f, b =>
			{
				b.Add(FurniturePart.WeaponRack, -1.3f, 0f, 0.05f, 0f, Facing.Timber);
				b.Add(FurniturePart.ArmourStand, 0.1f, 0f, 0.4f, 0f, Facing.Any);
				b.Add(FurniturePart.Table, 1.3f, 0f, 1.45f, 90f, Facing.Timber, new Vector3(0.75f, 1f, 1f));
				b.Add(FurniturePart.TopSet, 1.3f, 0.762f, 1.45f, 90f, Facing.Metal);
				b.Add(FurniturePart.Stool, 0.6f, 0f, 1.6f, 30f, Facing.Timber);
				b.Add(FurniturePart.Stool, 2.02f, 0f, 1.4f, 75f, Facing.Timber);
				b.Add(FurniturePart.Barrel, 1.3f, 0f, 0.4f, 0f, Facing.Timber);
			}).Budget(8000, 8));
			list.Add(Type("cell", "Cell furnishing", "Straw, a bucket and irons: what's in a dungeon cell.", 3.4f, 2.6f, 2.2f, b =>
			{
				b.Add(FurniturePart.Cot, -0.7f, 0f, 0.1f, b.Random.Between(-6f, 6f), Facing.Thatch);
				b.Add(FurniturePart.Bucket, 1.2f, 0f, 0.35f, 30f);
				b.Afloat();
				b.Add(FurniturePart.Shackles, 0.55f, 0f, 0f);
				if (b.Chance(0.5f)) b.Add(FurniturePart.Stool, 0.85f, 0f, 1.3f, 0f, Facing.Log);
			}).Budget(5000, 6));
		}
	}
}
