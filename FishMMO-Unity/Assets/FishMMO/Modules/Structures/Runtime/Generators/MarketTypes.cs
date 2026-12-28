using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Stalls and shops, what stands beside a road, and what comes along it.</summary>
	internal static partial class MarketTypes
	{
		/// <summary>How high the top of a trestle table lies.</summary>
		private const float TrestleTop = 0.82f;

		internal static void Add(List<StructureType> list)
		{
			Stalls(list);
			Wheels(list);
			Marks(list);
			Shows(list);
		}

		private static StructureType Trade(this StructureType type, string tip) => type.Choice("Trade", MarketParts.Trades, -1, tip);

		private static int Trade(StructureBuild b) => Math.Max(0, Array.IndexOf(MarketParts.Trades, b.Choice("Trade")));

		// ── Selling ──

		private static void Stalls(List<StructureType> list)
		{
			list.Add(new StructureType("market.stall", "Market stall", "A counter under a striped awning with one trade's goods on it, crates behind.", Stall)
				.InPlaceOf("MarketStall").Size(6f, 6f, 4f).Budget(14000).Trade("What is sold.")
				.Choice("Top", new[] { "Awning", "Canopy" }, -1, "A sloping awning or a peaked canopy.").Tick("Stores", true, "Crates and baskets round it."));
			list.Add(new StructureType("market.row", "Row of stalls", "Stalls side by side along a lane, no two selling the same, little flags across.", Row)
				.Size(17f, 12f, 5f).Budget(60000).Walked().Whole("Stalls", 2, 4, 0, "To each side of the lane. 0 lets the seed choose.").Tick("Both sides", true, "Stalls to both sides of the lane."));
			list.Add(new StructureType("market.hall", "Market hall", "A great roof on posts over stalls and benches, a small bell on it that opens and closes the market.", Hall)
				.In("temperate", "meadow", "mediterranean", "coast", "cold", "mountain").InPlaceOf("MarketHall").Size(16f, 14f, 14f).Budget(110000, 15).Walked()
				.Whole("Length", 5, 7, 0, "In steps of 2 m. 0 lets the seed choose.").Tick("Stalls", true, "Stalls under the roof."));
			list.Add(new StructureType("market.shop", "Shop", "A house with a wide window to the street, a counter inside it, shelves of one trade's goods and that trade's sign.", Shop)
				.Size(13f, 13f, 15f).Budget(100000, 16).Walked().Trade("Whose shop it is.")
				.Whole("Floors", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("market.goods", "Goods on a table", "One trade's things laid out on a trestle table.", b =>
				{
					b.Add(MarketPart.Trestle, 0f, 0f, 0f);
					b.Add(MarketPart.Goods, 0f, TrestleTop, 0f, 0f, MarketParts.Of(Trade(b)));
				}).InPlaceOf("StallGoods").Size(4f, 2f, 2f).Budget(6000).Trade("What is laid out."));
			list.Add(new StructureType("market.trade-shelf", "Trade shelf", "Shelves with one trade's goods, to stand against a wall.", b => b.Add(MarketPart.TradeShelf, 0f, 0f, 0f, 0f, MarketParts.Of(Trade(b))))
				.InPlaceOf("TradeShelf").Size(2f, 3f, 3f).Budget(5500).Trade("Whose goods."));
			list.Add(new StructureType("market.trade-sign", "Trade sign", "A painted sign on a post, swinging: people who can't read know where to go.", b =>
				{
					b.Add(MarketPart.SignArm, 0f, 0f, 0.05f, 0f, Facing.Board);
					b.Swaying(MarketPart.TradeSign, V(0f, 2.92f, 0.67f), 90f, 5f, null, 0.3f, MarketParts.Of(Trade(b)));
				}).InPlaceOf("TradeSign").Size(4f, 4f, 4f).Budget(2500).Trade("Whose sign."));
			list.Add(new StructureType("market.fish-stall", "Fish stall", "Slabs of wet stone, the catch on ice and leaves, a barrel of eels.", b =>
				{
					Special(b, MarketPart.FishSlab);
					b.Add(PieceRole.Barrel, 1.9f, 0f, 0.3f);
					b.Add(CampPart.DryingRack, -0.2f, 0f, -1.9f, 0f, Facing.Stone, V(0.9f, 0.9f, 0.8f));
				}).In("coast", "temperate", "mediterranean", "cold", "swamp", "jungle").Size(7f, 7f, 4f).Budget(14000));
			list.Add(new StructureType("market.spice-stall", "Spice stall", "Heaps of red, yellow and brown in bowls and open sacks; it is found by the nose.", b =>
				{
					Special(b, MarketPart.SpiceTrays);
					b.Add(PieceRole.Sacks, 2f, 0f, 0.2f, 20f);
					b.Add(WorksPart.PotShelf, 0f, 0f, -1.5f, 0f);
				}).In("desert", "mediterranean", "jungle", "arid", "coast").Size(7f, 6f, 4f).Budget(14000));
			list.Add(new StructureType("market.blankets", "Traders' blankets", "Things for sale on blankets on the ground, a shade on a pole over whoever sells them.", Blankets)
				.Size(10f, 6f, 4f).Budget(14000).Whole("Blankets", 1, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("market.flower-seller", "Flower seller", "Strips of color under a parasol, baskets and a hand cart.", b =>
				{
					b.Add(MarketPart.Flowers, -0.2f, 0f, 0.8f);
					b.Add(MarketPart.Flowers, -0.2f, 0f, 0.2f, 180f);
					b.Add(MarketPart.Parasol, 0.2f, 0f, -0.6f, b.Random.Between(0f, 360f));
					b.Add(MarketPart.HandCart, -2.1f, 0f, -0.5f, b.Random.Between(20f, 60f));
					b.Add(PieceRole.Stool, 1f, 0f, -0.8f);
					b.Add(MarketPart.Basket, 1.5f, 0f, 0.4f);
				}).In("temperate", "meadow", "mediterranean", "elven", "jungle").Size(7f, 5f, 4f).Budget(10000));
			list.Add(new StructureType("market.money-changer", "Money changer", "Coins of nine lands in little stacks, scales, a strongbox with a chain, and a shade so that the sun plays no tricks.", b =>
				{
					b.Add(MarketPart.MoneyTable, 0f, 0f, 0f);
					b.Add(PieceRole.Stool, 0f, 0f, -0.85f);
					b.Add(MarketPart.Parasol, 0.95f, 0f, -0.9f, b.Random.Between(0f, 360f));
					b.Add(PieceRole.Chest, -0.95f, 0f, -0.9f, 15f);
				}).Size(6f, 5f, 4f).Budget(8000));
			list.Add(new StructureType("market.weigh-house", "Public scales", "Great scales under a small roof, open on all sides so that everybody sees the beam.", Weigh)
				.Size(7f, 7f, 7f).Budget(26000).Walked());
			list.Add(new StructureType("market.livestock", "Livestock pens", "Hurdles in squares, straw and troughs: beasts are sold here every other week.", Livestock)
				.Size(14f, 10f, 3f).Budget(50000).Whole("Pens", 2, 6, 0, "In two rows. 0 lets the seed choose."));
		}

		private static void Behind(StructureBuild b)
		{
			b.Add(PieceRole.Crate, -1.05f, 0f, -1.6f, b.Random.Between(-20f, 20f), Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(b.Random.Pick<Enum>(PieceRole.Barrel, PieceRole.Crate, PieceRole.Sacks), 0.7f, 0f, -1.65f, b.Random.Between(-20f, 20f), Facing.Any, V(0.85f, 0.85f, 0.85f));
			if (b.Chance(0.6f)) b.Add(MarketPart.Basket, -1.95f, 0f, 0.8f, b.Random.Between(0f, 360f));
			if (b.Chance(0.6f)) b.Add(MarketPart.Basket, 1.95f, 0f, 0.6f, b.Random.Between(0f, 360f));
		}

		private static void StallAt(StructureBuild b, int trade, bool canopy)
		{
			b.Add(MarketPart.StallFrame, 0f, 0f, 0f, 0f, canopy ? Facing.Cloth : Facing.Any);
			b.Add(MarketPart.Goods, 0f, 0.92f, 0.34f, 0f, MarketParts.Of(trade));
		}

		private static void Stall(StructureBuild b)
		{
			StallAt(b, Trade(b), b.Choice("Top") == "Canopy");
			if (b.Tick("Stores")) Behind(b);
		}

		private static void Special(StructureBuild b, MarketPart goods)
		{
			// Its slab is the counter; posts and cloth stand over it.
			b.Add(goods, 0f, 0f, 0.2f);
			foreach (float x in new[] { -1.45f, 1.45f }) foreach (float z in new[] { -0.8f, 1.3f }) b.Add(FarmPart.LinePost, x, 0f, z, 0f, Facing.Any, V(1f, z > 0f ? 1.1f : 1.3f, 1f));
			b.Add(MarketPart.Fly, 0f, 2.42f, 0.25f, 180f, Facing.Any, V(0.88f, 1f, 0.68f));
			b.Add(MarketPart.Bunting, 0f, 2.12f, 1.36f, 0f, Facing.Any, V(0.73f, 0.6f, 1f));
		}

		private static void Row(StructureBuild b)
		{
			int stalls = b.Whole("Stalls");
			bool both = b.Tick("Both sides");
			int trade = b.Random.Range(MarketParts.Trades.Length);
			for (int side = 0; side < (both ? 2 : 1); side++) for (int i = 0; i < stalls; i++)
			{
				float x = (i - (stalls - 1) * 0.5f) * 3.7f;
				using (b.At(side == 0 ? x : -x, 0f, side == 0 ? -2.7f : 2.7f, side * 180f))
				{
					// Steps of seven through sixteen trades: never the same twice in a row.
					StallAt(b, trade, b.Chance(0.35f));
					trade = (trade + 7) % MarketParts.Trades.Length;
					b.Add(b.Random.Pick<Enum>(PieceRole.Crate, PieceRole.Barrel, PieceRole.Sacks), b.Random.Between(-1f, 1f), 0f, -1.65f, b.Random.Between(-15f, 15f), Facing.Any, V(0.85f, 0.85f, 0.85f));
				}
			}
			b.Goal("the lane", V(0f, 0f, 0f), 0.6f);
			if (!both) return;
			foreach (float x in new[] { -stalls * 0.92f, stalls * 0.92f })
			{
				// Flags across from post to post.
				for (int k = -1; k <= 1; k += 2) b.Add(FarmPart.LinePost, x, 0f, k * 1.72f, 0f, Facing.Any, V(1f, 1.55f, 1f));
				b.Add(MarketPart.Bunting, x, 3.1f, 0f, 90f, Facing.Any, V(0.86f, 1f, 1f));
			}
		}

		private static void Hall(StructureBuild b)
		{
			int length = b.Whole("Length");
			const int deep = 5;
			float x = length;
			b.Shed(length, deep, 3.6f, b.Random.Pick(RoofForm.Hip, RoofForm.Gable), 0f, Facing.Any, true);
			float ridge = 3.6f + deep * b.Pitch;
			if (b.Style.RoofForm != RoofForm.Flat && ridge < 9.5f)
			{
				// The bell rings the market in and out.
				b.Storey = 2;
				using (b.At(0f, ridge - 0.35f, 0f))
				{
					for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Add(FarmPart.LinePost, k * 0.62f, -0.5f, s * 0.62f, 0f, Facing.Any, V(1.2f, 1.15f, 1.2f));
					b.Roof(V(0f, 1.75f, 0f), 1, 1, RoofForm.Hip, 1.1f);
					b.Swaying(PieceRole.Bell, V(0f, 1.55f, 0f), 0f, 6f, null, 0.4f, Facing.Any, V(0.6f, 0.6f, 0.6f));
				}
				b.Storey = 0;
			}
			b.Goal("the middle", V(0f, 0f, 0f), 0.6f);
			b.Add(PieceRole.Bench, -x + 1f, 0f, 0f, 90f);
			b.Add(MarketPart.NoticeBoard, x + 0.4f, 0f, 0f, 90f, Facing.Any, V(0.85f, 0.9f, 1f));
			if (!b.Tick("Stalls")) return;
			int stalls = (length * 2 - 3) / 4, trade = b.Random.Range(MarketParts.Trades.Length);
			for (int side = 0; side < 2; side++) for (int i = 0; i < stalls; i++)
			{
				using (b.At((i - (stalls - 1) * 0.5f) * 4f * (side == 0 ? 1f : -1f), 0f, side == 0 ? -2.9f : 2.9f, side * 180f))
				{
					b.Add(MarketPart.Trestle, 0f, 0f, 0f);
					b.Add(MarketPart.Goods, 0f, TrestleTop, 0f, 0f, MarketParts.Of(trade));
					trade = (trade + 5) % MarketParts.Trades.Length;
					b.Add(b.Random.Pick<Enum>(PieceRole.Crate, PieceRole.Barrel, PieceRole.Sacks), b.Random.Between(-0.8f, 0.8f), 0f, -1.35f, b.Random.Between(-15f, 15f), Facing.Any, V(0.85f, 0.85f, 0.85f));
				}
			}
		}

		private static void Shop(StructureBuild b)
		{
			int trade = Trade(b), floors = b.Whole("Floors");
			const int wide = 4, deep = 4;
			const float x = wide, z = deep;
			const string front = "D#SS";
			b.Room(V(0f, Plinth, 0f), wide, deep, front, "#oo#", "#o##", "####", b.Ground, true, true, floors > 1, floors == 1);
			b.Entries(wide, deep, front);
			for (int f = 1; f < floors; f++)
			{
				b.Storey = f;
				b.Room(V(0f, Plinth + f * High, 0f), wide, deep, "o#oo", "#o##", "#oo#", "##o#", b.Upper, false, false);
			}
			float top = Plinth + floors * High;
			if (b.Style.RoofForm != RoofForm.Flat) b.Ties(wide, deep, top);
			b.Storey = floors;
			b.Roof(V(0f, top, 0f), wide, deep);
			b.Storey = 0;
			b.Run(PieceRole.Awning, V(0f, Plinth, z), V(x, Plinth, z), Cell);
			b.Add(PieceRole.Counter, 1.6f, Plinth, 1.7f);
			b.Add(MarketPart.Goods, 1.6f, Plinth + 1.08f, 2.05f, 0f, MarketParts.Of(trade), V(0.7f, 1f, 0.9f));
			for (int i = 0; i < 3; i++) b.Against(MarketPart.TradeShelf, 3, -2.6f + i * 1.4f, wide, deep, Plinth, 0.18f, MarketParts.Of(trade));
			for (int i = 0; i < 2; i++) b.Against(MarketPart.TradeShelf, 2, -3f + i * 1.4f, wide, deep, Plinth, 0.18f, MarketParts.Of(trade));
			b.Against(WorksPart.Workbench, 2, 2.6f, wide, deep);
			b.Against(PieceRole.Chest, 1, 2.6f, wide, deep);
			b.Add(PieceRole.Stool, 1.6f, Plinth, 0.4f);
			b.Goal("the shop", V(-1.4f, Plinth, 1f), 0.7f);
			b.Goal("behind the counter", V(1.4f, Plinth, -0.6f), 0.7f);
			b.Closed(V(-1f, 1.9f, 0f));
			b.Sign(trade, V(-1.35f, 3.1f, z + 0.16f));
			b.Chimney(V(x, Plinth, -1.4f), 90f, b.Clear(deep), floors);
			b.Add(MarketPart.Basket, -0.9f, 0f, z + 0.6f, b.Random.Between(0f, 360f));
			b.Add(PieceRole.Crate, 0.4f, 0f, z + 0.65f, b.Random.Between(-10f, 10f), Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void Blankets(StructureBuild b)
		{
			int blankets = b.Whole("Blankets");
			for (int i = 0; i < blankets; i++)
			{
				float x = (i - (blankets - 1) * 0.5f) * 2.3f;
				b.Add(MarketPart.Blanket, x, 0f, b.Random.Between(-0.2f, 0.2f), b.Random.Between(-8f, 8f));
				if (i % 2 == 0) b.Add(MarketPart.Parasol, x + 0.5f, 0f, -1.3f, b.Random.Between(0f, 360f));
				b.Add(i % 2 == 0 ? (Enum)PieceRole.Stool : MarketPart.Basket, x - 0.4f, 0f, -1.25f, b.Random.Between(0f, 360f));
			}
		}

		private static void Weigh(StructureBuild b)
		{
			b.Shed(2, 2, 3.2f, RoofForm.Hip, 0.9f, Facing.Any, null, false);
			b.Add(MarketPart.Trestle, 0f, 0f, 0f, 0f, Facing.Any, V(0.55f, 1f, 1f));
			b.Add(MarketPart.Scales, 0f, TrestleTop, 0f, 0f, Facing.Any, V(1.5f, 1.5f, 1.5f));
			b.Add(PieceRole.Sacks, 1.2f, 0f, -1.2f, 30f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(MarketPart.Milestone, 2.5f, 0f, 2.1f, 0f, Facing.Any, V(0.9f, 0.8f, 0.9f));
			b.Goal("the scales", V(0f, 0f, 1.35f), 0.5f);
		}

		private static void Livestock(StructureBuild b)
		{
			int rows = (b.Whole("Pens") + 1) / 2;
			const float each = 4f, deep = 3.6f;
			float x0 = -rows * each * 0.5f;
			for (int i = 0; i <= rows; i++) for (int k = -1; k <= 1; k += 2) b.Run(FarmPart.Hurdle, V(x0 + i * each, 0f, k * deep * (k > 0 ? 1f : 0f)), V(x0 + i * each, 0f, k * deep * (k > 0 ? 0f : 1f)), 2f);
			b.Run(FarmPart.Hurdle, V(x0, 0f, 0f), V(x0 + rows * each, 0f, 0f), 2f);
			for (int i = 0; i < rows; i++) for (int k = -1; k <= 1; k += 2)
			{
				float x = x0 + (i + 0.5f) * each;
				// Half of a pen's front is a gate.
				using (b.At(x, 0f, k * deep, k > 0 ? 0f : 180f))
				{
					b.Run(FarmPart.Hurdle, V(-2f, 0f, 0f), V(-0.35f, 0f, 0f), 2f);
					b.Add(FarmPart.BarGate, 0.85f, 0f, 0f, 0f, Facing.Any, V(1.1f, 1f, 0.9f));
					b.Add(b.Chance(0.5f) ? FarmPart.Trough : FarmPart.Bales, -0.9f, 0f, -2.9f, b.Random.Between(-4f, 4f), Facing.Any, V(0.7f, 0.8f, 0.8f));
				}
			}
			b.Add(MarketPart.Lectern, x0 + rows * each + 0.8f, 0f, deep - 0.4f, 60f);
		}

		// ── On the road ──

		private static readonly string[] Loads = { "Empty", "Hay", "Sacks", "Casks" };
		private static readonly Facing[] LoadCodes = { Facing.Any, Facing.Thatch, Facing.Cloth, Facing.Timber };

		private static void Wheels(List<StructureType> list)
		{
			list.Add(new StructureType("market.cart", "Cart", "Two wheels and a bed, resting on its shafts.", b => b.Add(MarketPart.Cart, 0f, 0f, 0f, b.Random.Between(-4f, 4f), LoadCodes[Math.Max(0, Array.IndexOf(Loads, b.Choice("Load")))]))
				.InPlaceOf("Cart").Size(4f, 6f, 4f).Budget(6000).Choice("Load", Loads, -1, "What it carries."));
			list.Add(new StructureType("market.wagon", "Wagon", "Four wheels, high sides, room for a harvest.", b => b.Add(MarketPart.Wagon, 0f, 0f, 0f, b.Random.Between(-4f, 4f)))
				.Size(4f, 7f, 3f).Budget(7000));
			list.Add(new StructureType("market.covered-wagon", "Covered wagon", "Hoops and canvas over a wagon that is a family's house for a summer.", b =>
				{
					b.Add(MarketPart.Wagon, 0f, 0f, 0f, 0f, Facing.Cloth);
					b.Add(PieceRole.Barrel, 1.5f, 0f, -1.2f, 0f, Facing.Any, V(0.85f, 0.85f, 0.85f));
					if (b.Chance(0.5f)) b.Add(PieceRole.Crate, 1.5f, 0f, 0f, 10f, Facing.Any, V(0.8f, 0.8f, 0.8f));
				}).Size(5f, 7f, 4f).Budget(8000));
			list.Add(new StructureType("market.caravan", "Caravan", "A house on wheels, painted and carved, its steps let down, washing on a line.", Caravan)
				.Size(10f, 9f, 5f).Budget(20000).Tick("Camp", true, "A fire, seats and a line of washing beside it."));
			list.Add(new StructureType("market.wagon-camp", "Wagon camp", "Wagons drawn up in a half ring round a fire, as traders spend their nights.", WagonCamp)
				.Size(17f, 15f, 5f).Budget(50000, 15).Whole("Wagons", 3, 5, 0, "0 lets the seed choose."));
			list.Add(new StructureType("market.hand-cart", "Hand cart", "What one person can push to market.", b =>
				{
					b.Add(MarketPart.HandCart, 0f, 0f, 0f, b.Random.Between(-5f, 5f));
					if (b.Chance(0.5f)) b.Add(MarketPart.Basket, 1f, 0f, 0.3f);
				}).Size(4f, 4f, 2f).Budget(4500));
			list.Add(new StructureType("market.sled", "Sled", "Runners of ash, a load tied down for a long way over snow.", b => b.Add(MarketPart.Sled, 0f, 0f, 0f, b.Random.Between(-5f, 5f)))
				.In("ice", "cold", "tundra", "mountain").Size(2f, 4f, 2f).Budget(3500));
		}

		private static void Caravan(StructureBuild b)
		{
			b.Add(MarketPart.Caravan, 0f, 0f, 0f);
			if (!b.Tick("Camp")) return;
			b.Add(CampPart.FireRing, 2.9f, 0f, 2.3f, b.Random.Between(0f, 360f), Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(CampPart.LogSeat, 2.9f, 0f, 0.6f, 0f, Facing.Any, V(0.8f, 1f, 1f));
			b.Add(PieceRole.Stool, 1.4f, 0f, 3f);
			b.Add(FarmPart.Buckets, -1.6f, 0f, 1.6f, 70f);
			// A line from the caravan's corner to a post.
			b.Add(FarmPart.LinePost, 3.6f, 0f, -2.7f);
			b.Add(FarmPart.LinePost, -0.4f, 0f, -2.7f);
			b.Add(FarmPart.Line, 1.6f, 2f, -2.7f);
			for (int i = 0; i < 3; i++) b.Swaying(FarmPart.Washing, V(0.6f + i * 1f, 1.83f, -2.7f), 0f, 5f, null, 0.25f, Facing.Any, V(0.9f, 0.9f, 1f));
		}

		private static void WagonCamp(StructureBuild b)
		{
			int wagons = b.Whole("Wagons");
			for (int i = 0; i < wagons; i++)
			{
				float a = 180f + (i - (wagons - 1) * 0.5f) * 52f;
				b.Add(i == 1 ? MarketPart.Caravan : MarketPart.Wagon, On(a, 5.1f), a + (i == 1 ? 180f : 90f), i % 2 == 0 ? Facing.Cloth : Facing.Any, i == 1 ? V(0.95f, 0.95f, 0.95f) : (Vector3?)null);
			}
			b.Add(CampPart.Tripod, 0f, 0f, 0f, b.Random.Between(0f, 360f));
			for (int i = 0; i < 3; i++) b.Add(CampPart.LogSeat, On(60f + i * 120f, 1.95f), 240f + i * 120f, Facing.Any, V(0.9f, 1f, 1f));
			b.Add(CampPart.Bedroll, On(140f, 2.9f), 320f);
			b.Add(FarmPart.Trough, On(30f, 5.2f), 120f);
			b.Add(CampPart.SupplyPile, On(320f, 4.6f), 130f);
		}

		// ── Beside the road ──

		private static void Marks(List<StructureType> list)
		{
			list.Add(new StructureType("market.notice-board", "Notice board", "Bounties, lost cats and a decree nobody has read, under a little roof.", b =>
				{
					b.Add(MarketPart.NoticeBoard, 0f, 0f, 0f);
					if (b.Chance(0.5f)) b.Add(PieceRole.Bench, 2f, 0f, 0f, 0f, Facing.Any, V(0.8f, 1f, 1f));
				}).InPlaceOf("NoticeBoard").Size(5f, 4f, 3f).Budget(4500));
			list.Add(new StructureType("market.signpost", "Signpost", "Arms that point the ways, a stone or two at the foot.", b => b.Add(MarketPart.Signpost, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.InPlaceOf("Signpost").Size(4f, 4f, 3f).Budget(3000));
			list.Add(new StructureType("market.milestone", "Milestone", "A cut stone with a number on it that somebody once walked to count.", b =>
				{
					b.Add(MarketPart.Milestone, 0f, 0f, 0f, b.Random.Between(-6f, 6f));
					if (b.Chance(0.5f)) b.Add(PieceRole.PathStone, 0.55f, 0f, 0.35f, 40f, Facing.Any, V(0.5f, 0.8f, 0.5f));
				}).Size(2f, 2f, 2f).Budget(2000));
			list.Add(new StructureType("market.cairn", "Cairn", "Everybody who passes adds a stone.", b => b.Add(MarketPart.Cairn, 0f, 0f, 0f, b.Random.Between(0f, 360f), b.Choice("Form") == "Slabs" ? Facing.Stone : Facing.Any))
				.InPlaceOf("MarkerCairn").Size(4f, 4f, 3f).Budget(3500).Choice("Form", new[] { "Boulders", "Slabs" }, -1, "Round stones, or flat slabs with a token on top."));
			list.Add(new StructureType("market.marker-pole", "Way pole", "Taller than the snow gets, a cut sign on it and a strip of red cloth.", b => b.Add(MarketPart.MarkerPole, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.In("cold", "ice", "steppe", "mountain", "tundra", "swamp").InPlaceOf("MarkerPole").Size(5f, 5f, 5f).Budget(2500));
			list.Add(new StructureType("market.marker-post", "Hitching post", "A carved post with a horsehair tassel: tie up, you are expected.", b => b.Add(MarketPart.MarkerPost, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.In("steppe", "desert", "cold", "meadow").InPlaceOf("MarkerPost").Size(2f, 2f, 2f).Budget(1500));
			list.Add(new StructureType("market.marker-wand", "Way wand", "A peeled birch wand with a rag, standing in the ground or in a few stones: the path goes on.", b => b.Add(MarketPart.MarkerWand, 0f, 0f, 0f, b.Random.Between(0f, 360f), b.Choice("Foot") == "Stones" ? Facing.Stone : Facing.Any))
				.In("ice", "cold", "tundra", "mountain", "swamp").InPlaceOf("MarkerWand").Size(3f, 3f, 3f).Budget(1500).Choice("Foot", new[] { "Ground", "Stones" }, -1, "What it stands in."));
			list.Add(new StructureType("market.splinter-basket", "Splinter basket", "An iron basket of burning pine on a stake: a light on the way.", b => b.Add(MarketPart.PishaStake, 0f, 0f, 0f, b.Random.Between(0f, 360f)))
				.In("mountain", "cold", "temperate", "steppe", "arid").InPlaceOf("PishaStake").Size(3f, 3f, 3f).Budget(1500));
		}

		// ── Shows and sales ──

		private static void Shows(List<StructureType> list)
		{
			list.Add(new StructureType("market.stage", "Festival stage", "A stage of planks before a painted backdrop, flags to both sides, benches for whoever comes early.", Stage)
				.Size(13f, 13f, 6f).Budget(40000).Walked().Whole("Benches", 0, 3, 2, "Rows of benches before it."));
			list.Add(new StructureType("market.puppets", "Puppet booth", "A striped booth with a stage the size of a tea tray, and small benches.", b =>
				{
					b.Add(MarketPart.PuppetBooth, 0f, 0f, 0f);
					for (int i = 0; i < 2; i++) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Bench, k * 0.95f, 0f, 2.1f + i * 0.95f, 180f + b.Random.Between(-5f, 5f), Facing.Any, V(0.85f, 0.75f, 0.85f));
				}).Size(6f, 6f, 4f).Budget(9000));
			list.Add(new StructureType("market.bath-booth", "Bathing booth", "A tub in a tent of striped cloth, a kettle for more hot water, a bench for clothes.", b =>
				{
					b.Add(MarketPart.BathBooth, 0f, 0f, 0f);
					b.Add(CampPart.Tripod, 2.5f, 0f, -0.3f, b.Random.Between(0f, 360f), Facing.Any, V(0.85f, 0.85f, 0.85f));
					b.Add(PieceRole.Bench, -1.9f, 0f, 0.4f, 90f, Facing.Any, V(0.75f, 1f, 1f));
					b.Add(FarmPart.Buckets, 1.5f, 0f, 1.3f, b.Random.Between(0f, 360f));
				}).Size(7f, 5f, 4f).Budget(12000));
			list.Add(new StructureType("market.auction-block", "Auction block", "A deck to show the lot on, a lectern with a gavel, whatever is up next beside it.", Auction)
				.Size(9f, 8f, 4f).Budget(16000).Walked());
		}

		private static void Stage(StructureBuild b)
		{
			int benches = b.Whole("Benches");
			for (int i = 0; i < 3; i++) for (int k = 0; k < 2; k++) b.Add(MarketPart.StageDeck, -2f + i * 2f, 0f, -3f - k * 2f, k * 180f);
			b.Add(MarketPart.Backdrop, 0f, 0.6f, -5.6f, 0f);
			b.Steps(V(3.55f + StructureBuild.StairRun(0.6f) - 0.55f, 0f, -3.2f), 90f, 0.6f, 1.2f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FarmPart.LinePost, k * 3.4f, 0f, -1.7f, 0f, Facing.Any, V(1.2f, 1.75f, 1.2f));
				b.Add(FarmPart.LinePost, k * 5.4f, 0f, 1.6f, 0f, Facing.Any, V(1.2f, 1.75f, 1.2f));
				b.Add(MarketPart.Bunting, V(k * 4.4f, 3.5f, -0.05f), k * -58.8f, Facing.Any, V(0.965f, 1f, 1f));
				b.Add(PieceRole.Torch, k * 3.9f, 0f, -2.4f);
			}
			b.Goal("the stage", V(1.2f, 0.6f, -3.6f), 0.6f);
			for (int i = 0; i < benches; i++) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Bench, k * 1.7f, 0f, 1.1f + i * 1.35f, 180f + k * 6f, Facing.Any, V(1.2f, 1f, 1f));
		}

		private static void Auction(StructureBuild b)
		{
			for (int i = 0; i < 2; i++) b.Add(MarketPart.StageDeck, i * 2f - 1f, 0f, -0.6f, i * 180f);
			b.Steps(V(2f + StructureBuild.StairRun(0.6f), 0f, -0.6f), 90f, 0.6f, 1.2f);
			b.Add(MarketPart.Lectern, -1.4f, 0.6f, -0.7f, 0f);
			b.Goal("the block", V(0.6f, 0.6f, -0.4f), 0.6f);
			b.Add(PieceRole.Crate, -2.9f, 0f, -0.3f, 15f);
			b.Add(PieceRole.Barrel, -2.8f, 0f, -1.4f);
			b.Add(PieceRole.Chest, 0.4f, 0.6f, -1.2f, b.Random.Between(-10f, 10f));
			if (b.Chance(0.6f)) b.Add(PieceRole.WeaponRack, -0.9f, 0f, -2.2f, 180f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Bench, k * 1.4f, 0f, 2.6f, 180f + k * 6f);
		}
	}
}
