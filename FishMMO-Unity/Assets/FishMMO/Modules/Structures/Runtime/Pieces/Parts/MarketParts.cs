using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Market family, 960 to 999. Numbers are stored in designs: append, never renumber.</summary>
	public enum MarketPart
	{
		/// <summary>A strip of flowers in bloom, 2.4 m along x.</summary>
		Flowers = 960,
		/// <summary>A round basket of something. Cloth: washing.</summary>
		Basket = 961,

		// ── Stalls. A trade's things are told apart by the facing: see Trades. ──
		/// <summary>A stall 3 m along x and 1.8 m deep: counter towards +z, its top 0.92 m up, a striped awning. Cloth: a peaked canopy.</summary>
		StallFrame = 962,
		/// <summary>One trade's goods laid out on 2.7 × 0.62 m, the pivot in the middle of the table top.</summary>
		Goods = 963,
		/// <summary>One trade's goods on shelves 1.2 m wide and 1.85 m high, the back at z = 0.</summary>
		TradeShelf = 964,
		/// <summary>One trade's sign, hanging from the pivot. Swings.</summary>
		TradeSign = 965,
		/// <summary>The iron arm a sign hangs from: out of a wall at z = 0, the hook 0.75 m out at the pivot's height.</summary>
		SignArm = 966,
		/// <summary>A pair of scales on a stand, for a table top.</summary>
		Scales = 967,
		/// <summary>A sloping slab of wet stone with the catch on ice and leaves, 2.4 m along x.</summary>
		FishSlab = 968,
		/// <summary>Heaps of spice in bowls and open sacks, 2.4 m along x.</summary>
		SpiceTrays = 969,
		/// <summary>A blanket on the ground with things for sale, 2 × 1.4 m.</summary>
		Blanket = 970,
		/// <summary>A round shade of cloth on a pole, 2.4 m high.</summary>
		Parasol = 971,
		/// <summary>A money changer's table with coins, scales and a strongbox.</summary>
		MoneyTable = 972,

		// ── On wheels. All of them roll along z, their shafts or tongue towards +z. ──
		/// <summary>A two-wheeled cart, resting on its shafts. Thatch: full of hay. Cloth: sacks. Timber: casks.</summary>
		Cart = 973,
		/// <summary>A wagon on four wheels, 3.4 m long. Cloth: hoops and a canvas cover over it.</summary>
		Wagon = 974,
		/// <summary>A house on wheels: painted boards, a barrel roof, a door with steps towards +z.</summary>
		Caravan = 975,
		HandCart = 976,
		/// <summary>A sled with its load tied down.</summary>
		Sled = 977,

		// ── Signs and marks ──
		NoticeBoard = 978,
		/// <summary>A post with arms that point the ways.</summary>
		Signpost = 979,
		Milestone = 980,
		/// <summary>Stones piled by those who passed. Stone: of flat slabs with a bronze token.</summary>
		Cairn = 981,
		/// <summary>A tall pole with a cut sign and a strip of red cloth.</summary>
		MarkerPole = 982,
		/// <summary>A carved hitching post with a horsehair tassel.</summary>
		MarkerPost = 983,
		/// <summary>A birch wand with a rag. Stone: set in a small cairn.</summary>
		MarkerWand = 984,
		/// <summary>An iron basket of burning pine splinters on a stake.</summary>
		PishaStake = 985,

		// ── Shows and sales ──
		/// <summary>A painted backdrop with curtains, 5 m along x and 3.4 m high.</summary>
		Backdrop = 986,
		/// <summary>A puppet player's booth with its little stage.</summary>
		PuppetBooth = 987,
		/// <summary>A tented tub: striped cloth on a ring, one side drawn back.</summary>
		BathBooth = 988,
		/// <summary>A lectern with a gavel and a bell, for a crier or an auctioneer.</summary>
		Lectern = 989,
		/// <summary>A line of little flags 4 m along x, both ends at the pivot's height.</summary>
		Bunting = 990,
		/// <summary>A low platform of planks on trestles, 2 × 2 m, its top at 0.6 m.</summary>
		StageDeck = 991,
		/// <summary>A bare table on trestles, 2.8 × 0.76 m about the pivot, its top at 0.82 m.</summary>
		Trestle = 992,
		/// <summary>A square of canvas 3.4 m wide to stretch over four poles, higher towards +z.</summary>
		Fly = 993,
	}

	internal static partial class MarketParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			Small(list);
			Stalls(list);
			Wares(list);
			Carts(list);
			Marks(list);
			Shows(list);
			WorksRuins.Give(list);
		}

		private static void Small(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(MarketPart.Flowers, Facing.Any, $"Flower Strip {i + 1}", b =>
				{
					Swatch[] blooms = look == 0 ? new[] { Swatch.FlowerPink, Swatch.FlowerWhite } : look == 1 ? new[] { Swatch.FlowerYellow, Swatch.Purple } : new[] { Swatch.Red, Swatch.FlowerWhite };
					int count = b.Fine ? 34 : b.Middling ? 14 : 5;
					// The green they stand in; from far away it is what keeps the blooms from floating.
					b.Use(Surface.Leaves);
					b.Boulder(V(0f, 0f, 0f), V(1.18f, b.Fine ? 0.13f : 0.3f, 0.34f), 0.5f, 4, -0.04f);
					for (int k = 0; k < count; k++)
					{
						Vector3 at = V(-1.15f + 2.3f * (k + b.Random.Value()) / count, 0f, b.Random.Between(-0.32f, 0.32f));
						float h = b.Random.Between(0.22f, 0.5f), size = b.Fine ? b.Random.Between(0.035f, 0.06f) : b.Middling ? 0.09f : 0.16f;
						if (b.Fine)
						{
							b.Use(Swatch.Leaf);
							Vector3 lean = V(b.Random.Between(-0.06f, 0.06f), 0f, b.Random.Between(-0.06f, 0.06f));
							b.Round(at, at + lean + V(0f, h, 0f), 0.006f, 0.004f, 3, false, false);
							FarmParts.Leaf(b, at + V(0.03f, h * 0.35f, 0.02f), 0.1f, b.Random.Between(0f, 360f), 35f);
							at += lean;
						}
						b.Use(blooms[k % 2]);
						b.Lathe(at + V(0f, h - 0.01f, 0f), new[] { new Vector2(size * 0.3f, 0f), new Vector2(size, size * 0.5f), new Vector2(0f, size * 0.35f) }, b.Fine ? 6 : 4);
						if (!b.Fine) continue;
						b.Use(Swatch.Gold);
						b.Lathe(at + V(0f, h + size * 0.16f, 0f), new[] { new Vector2(size * 0.35f, 0f), new Vector2(0f, size * 0.4f) }, 4);
					}
				});
			}
			for (int i = 0; i < 4; i++)
			{
				int look = i;
				list.Add(MarketPart.Basket, i < 3 ? Facing.Any : Facing.Cloth, i < 3 ? $"Basket {i + 1}" : "Basket Of Washing", b =>
				{
					b.Basket(Vector3.zero, 0.27f, look == 3 ? 0.3f : 0.26f, look == 0 ? Swatch.Apple : look == 1 ? Swatch.Bread : look == 2 ? Swatch.Purple : (Swatch?)null, look == 1 ? 0.08f : look == 2 ? 0.03f : 0.05f, look != 3);
					if (look != 3) return;
					foreach (Swatch colour in new[] { Swatch.Linen, Swatch.Blue, Swatch.FlowerWhite })
					{
						b.Use(colour);
						b.Boulder(On(b.Random.Between(0f, 360f), 0.09f, 0.28f), V(0.17f, 0.09f, 0.14f), 0.35f, b.Fine ? 4 : 2);
					}
				});
			}
		}

		// ── Stalls ──

		/// <summary>A length of awning in stripes, each sagging a little between its ropes; a scalloped edge hangs from the front.</summary>
		internal static void Striped(PieceBuilder b, Vector3 leftBack, Vector3 rightBack, Vector3 rightFront, Vector3 leftFront, int stripes, float valance = 0.2f)
		{
			if (!b.Middling) stripes = Math.Max(2, stripes / 3);
			for (int i = 0; i < stripes; i++)
			{
				float t0 = i / (float)stripes, t1 = (i + 1f) / stripes;
				b.Use(i % 2 == 0 ? Surface.Cloth : Surface.Canvas);
				Vector3 a = leftBack + (rightBack - leftBack) * t0, c = leftBack + (rightBack - leftBack) * t1, d = leftFront + (rightFront - leftFront) * t1, e = leftFront + (rightFront - leftFront) * t0;
				b.Sheet(a, c, d, e, V(0f, -0.07f, 0f), 2, 4);
				if (valance <= 0f || !b.Middling) continue;
				b.Sheet((u, v) => e + (d - e) * u + V(0f, -v * valance * (0.62f + 0.38f * (float)Math.Sin(u * Math.PI)), 0.01f), b.Fine ? 4 : 2, 1);
			}
		}

		private static void Stalls(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 2; i++)
			{
				bool peaked = i == 1;
				list.Add(MarketPart.StallFrame, peaked ? Facing.Cloth : Facing.Any, peaked ? "Stall Peaked" : "Stall Frame", b =>
				{
					foreach (float x in new[] { -1.45f, 1.45f })
					{
						b.Pole(V(x, -0.05f, 0.62f), V(x, peaked ? 2.2f : 2.28f, 0.62f), 0.045f, 0.038f, 0.2f, Surface.Timber, 7);
						b.Pole(V(x, -0.05f, -0.85f), V(x, peaked ? 2.2f : 2.72f, -0.85f), 0.045f, 0.038f, 0.2f, Surface.Timber, 7);
						b.Pole(V(x, peaked ? 2.18f : 2.7f, -0.9f), V(x, peaked ? 2.18f : 2.16f, 1.05f), 0.03f, 0.026f, 0f, Surface.Timber, 6);
						b.Wood(x - 0.03f, 0.35f, -0.8f, x + 0.03f, 0.42f, 0.6f, 2);
					}
					b.Pole(V(-1.55f, peaked ? 2.2f : 2.7f, -0.86f), V(1.55f, peaked ? 2.2f : 2.7f, -0.86f), 0.032f, 0.03f, 0.2f, Surface.Timber, 6);
					b.Pole(V(-1.55f, 2.2f, 0.62f), V(1.55f, 2.2f, 0.62f), 0.032f, 0.03f, 0.2f, Surface.Timber, 6);
					// The counter, a plank front, a shelf under it.
					b.Boards(-1.5f, 0f, 1.5f, 0.72f, 0.88f, 0.92f, 0.18f);
					for (int k = 0; k < (b.Fine ? 4 : 1); k++) b.Wood(-1.48f, 0.12f + k * 0.19f, 0.66f, 1.48f, b.Fine ? 0.29f + k * 0.19f : 0.86f, 0.69f, 0, Surface.Board, 0.006f);
					b.Wood(-1.45f, 0.36f, 0.05f, 1.45f, 0.4f, 0.62f, 0);
					foreach (float x in new[] { -1.4f, 0f, 1.4f }) b.Wood(x - 0.035f, 0f, 0.04f, x + 0.035f, 0.88f, 0.11f, 1);
					if (peaked)
					{
						b.Pole(V(-1.5f, 2.95f, -0.1f), V(1.5f, 2.95f, -0.1f), 0.032f, 0.03f, 0.1f, Surface.Timber, 6);
						foreach (float x in new[] { -1.45f, 1.45f }) b.Pole(V(x, 2.18f, -0.1f), V(x, 2.95f, -0.1f), 0.032f, 0.03f, 0f, Surface.Timber, 6);
						Striped(b, V(-1.6f, 2.99f, -0.1f), V(1.6f, 2.99f, -0.1f), V(1.6f, 2.2f, 1.08f), V(-1.6f, 2.2f, 1.08f), 8);
						Striped(b, V(1.6f, 2.99f, -0.1f), V(-1.6f, 2.99f, -0.1f), V(-1.6f, 2.24f, -1.02f), V(1.6f, 2.24f, -1.02f), 8, 0.16f);
					}
					else Striped(b, V(-1.6f, 2.75f, -0.92f), V(1.6f, 2.75f, -0.92f), V(1.6f, 2.18f, 1.08f), V(-1.6f, 2.18f, 1.08f), 9);
					b.Use(Swatch.Rope);
					if (b.Fine) foreach (float x in new[] { -1.45f, 1.45f }) b.RopeLine(V(x, 2.2f, -0.85f), V(x * 1.02f, 0.02f, -1.35f), 0.03f, 0.009f, 3);
					b.SolidBetween(-1.5f, 0f, 0f, 1.5f, 0.92f, 0.72f);
					foreach (float x in new[] { -1.45f, 1.45f }) b.SolidBetween(x - 0.05f, 0f, -0.9f, x + 0.05f, 2.2f, -0.8f);
				});
			}
			list.Add(MarketPart.Scales, Facing.Any, "Scales", b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.16f, 0f, -0.09f, 0.16f, 0.04f, 0.09f, 0.01f);
				b.Use(Swatch.Gold);
				b.Lathe(V(0f, 0.04f, 0f), new[] { new Vector2(0.04f, 0f), new Vector2(0.018f, 0.05f), new Vector2(0.015f, 0.42f), new Vector2(0.03f, 0.45f), new Vector2(0f, 0.5f) }, 8);
				b.Beam(V(-0.27f, 0.49f, 0f), V(0.27f, 0.45f, 0f), 0.014f, 0.022f, Up, 0.003f);
				for (int k = -1; k <= 1; k += 2)
				{
					float y = k < 0 ? 0.16f : 0.12f;
					Vector3 top = V(k * 0.26f, k < 0 ? 0.485f : 0.455f, 0f);
					b.Use(Swatch.Gold);
					b.Lathe(V(k * 0.26f, y, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.08f, 0.012f), new Vector2(0.115f, 0.04f), new Vector2(0.105f, 0.04f), new Vector2(0f, 0.012f) }, 11);
					if (b.Middling) for (int s = 0; s < 3; s++) b.Round(On(s * 120f, 0.11f, y + 0.04f) + V(k * 0.26f, 0f, 0f), top, 0.0035f, 0.0035f, 3, false, false);
				}
				if (!b.Middling) return;
				b.Use(Swatch.Iron);
				for (int k = 0; k < 3; k++) b.Round(V(0.24f + k * 0.03f, 0.13f, -0.02f + k * 0.02f), V(0.24f + k * 0.03f, 0.17f - k * 0.008f, -0.02f + k * 0.02f), 0.02f - k * 0.003f, 0.02f - k * 0.003f, 7);
				b.Use(Swatch.Bread);
				b.Boulder(V(-0.26f, 0.2f, 0f), V(0.07f, 0.045f, 0.06f), 0.3f, 3);
			});
			list.Add(MarketPart.FishSlab, Facing.Any, "Fish Slab", b =>
			{
				for (int k = -1; k <= 1; k += 2) { b.Use(Surface.StoneTrim); b.Worn(k * 0.95f - 0.14f, -0.05f, -0.4f, k * 0.95f + 0.14f, 0.7f, 0.4f, 0.03f, 0.03f); }
				b.Push(V(0f, 0.76f, 0f), V(11f, 0f, 0f));
				b.Use(Surface.StoneTrim);
				b.Box(-1.2f, -0.05f, -0.48f, 1.2f, 0.05f, 0.48f, 0.02f, 0);
				b.Use(Swatch.FlowerWhite);
				b.Drift(-1.1f, -0.42f, 1.1f, 0.42f, 0.045f, 0.05f, b.Fine ? 6 : 3);
				for (int k = 0; k < (b.Middling ? 11 : 4); k++)
				{
					float each = 2f / (b.Middling ? 11f : 4f);
					Fish(b, V(-1f + each * (k + 0.5f), 0.1f, b.Random.Between(-0.05f, 0.05f)), 0.5f + 0.12f * (k % 3), b.Random.Between(-12f, 12f) + (k % 4 == 1 ? 180f : 0f), k % 3 == 1 ? Swatch.Apple : k % 5 == 3 ? Swatch.Blue : Swatch.Steel);
				}
				if (b.Fine) for (int k = 0; k < 8; k++) FarmParts.Leaf(b, V(-1.05f + k * 0.3f, 0.09f, 0.4f), 0.12f, b.Random.Between(-40f, 40f), 10f);
				b.Pop();
				b.Tub(V(1.55f, 0f, 0.15f), 0.27f, 0.32f, 0.4f, Swatch.Water, 0.8f);
				Fish(b, V(1.5f, 0.36f, 0.15f), 0.34f, 30f, Swatch.Steel);
				b.Mark(MarkKind.Drip, V(0f, 0.6f, 0.5f), 0.4f);
				b.SolidBetween(-1.2f, 0f, -0.45f, 1.2f, 0.85f, 0.45f);
				b.Solid(V(1.55f, 0.2f, 0.15f), V(0.5f, 0.4f, 0.5f));
			});
			list.Add(MarketPart.SpiceTrays, Facing.Any, "Spice Trays", b =>
			{
				b.Boards(-1.2f, -0.42f, 1.2f, 0.42f, 0.55f, 0.6f, 0.2f);
				foreach (float x in new[] { -1f, 1f })
				{
					b.Use(Surface.Furniture);
					b.Beam(V(x, 0f, -0.36f), V(x, 0.55f, 0.3f), 0.05f, 0.06f, V(1f, 0f, 0f), 0.01f);
					b.Beam(V(x, 0f, 0.36f), V(x, 0.55f, -0.3f), 0.05f, 0.06f, V(1f, 0f, 0f), 0.01f);
				}
				Swatch[] heaps = { Swatch.Ember, Swatch.FlowerYellow, Swatch.BookRed, Swatch.Leaf, Swatch.Leather, Swatch.Straw, Swatch.Red, Swatch.Soot, Swatch.Bread, Swatch.Purple };
				for (int k = 0; k < 10; k++)
				{
					var at = V(-0.96f + k % 5 * 0.48f, 0.6f, k < 5 ? -0.2f : 0.2f);
					b.Use(k % 2 == 0 ? Swatch.Clay : Swatch.Gold);
					b.Lathe(at, new[] { new Vector2(0.09f, 0f), new Vector2(0.17f, 0.08f), new Vector2(0.18f, 0.1f), new Vector2(0.15f, 0.09f) }, 11);
					b.Use(heaps[k]);
					b.Lathe(at, new[] { new Vector2(0.165f, 0.085f), new Vector2(0.06f, 0.2f), new Vector2(0f, 0.25f) }, 11);
					if (b.Fine && k % 3 == 0) { b.Use(Surface.Furniture); b.Tube(new[] { at + V(0.03f, 0.18f, 0f), at + V(0.12f, 0.27f, 0.05f) }, 0.008f, 4); }
				}
				for (int k = 0; k < 4; k++) b.Sack(V(-0.9f + k * 0.6f, 0f, 0.72f), 0.72f, k * 40f, 0f, true, heaps[(k * 3 + 1) % 10]);
				b.SolidBetween(-1.2f, 0f, -0.42f, 1.2f, 0.7f, 0.9f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(MarketPart.Blanket, Facing.Any, $"Blanket Of Wares {i + 1}", b =>
				{
					b.Use(look == 0 ? Swatch.BookRed : Swatch.BookBlue);
					b.Box(-1f, 0.005f, -0.7f, 1f, 0.02f, 0.7f, 0.004f);
					b.Use(Swatch.Gold);
					foreach (float x in new[] { -0.93f, 0.89f }) b.Box(x, 0.02f, -0.7f, x + 0.04f, 0.024f, 0.7f);
					if (!b.Middling) return;
					b.Use(Swatch.Cream);
					for (int k = 0; k < (b.Fine ? 16 : 6); k++) b.Box(-1.06f, 0.006f, -0.68f + k * 0.088f, -1f, 0.014f, -0.655f + k * 0.088f);
					b.Pot(V(-0.7f, 0.02f, -0.35f), 0.14f, 0.32f, Swatch.Clay, 0.5f);
					b.Pot(V(-0.38f, 0.02f, -0.45f), 0.1f, 0.2f, Swatch.BookBlue, 0.6f);
					b.Pot(V(-0.62f, 0.02f, 0.05f), 0.11f, 0.13f, Swatch.Cream, 0.9f);
					for (int k = 0; k < 6; k++) Ware(b, look == 0 ? 5 : 11, k, V(0.05f + k % 3 * 0.3f, 0.02f, k < 3 ? -0.35f : 0.05f), 1.3f);
					for (int k = 0; k < 4; k++) Ware(b, look == 0 ? 2 : 8, k, V(-0.65f + k * 0.4f, 0.02f, 0.45f), 1f);
				});
			}
			list.Add(MarketPart.Parasol, Facing.Any, "Parasol", b =>
			{
				b.Pole(V(0f, 0f, 0f), V(0f, 2.45f, 0f), 0.03f, 0.024f, 0f, Surface.Furniture, 7);
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.26f, 0f), new Vector2(0.24f, 0.1f), new Vector2(0.06f, 0.13f) }, 10);
				const int ribs = 10;
				for (int k = 0; k < ribs; k++)
				{
					float a0 = k * 360f / ribs, a1 = (k + 1) * 360f / ribs;
					b.Use(k % 2 == 0 ? Surface.Cloth : Surface.ClothTrim);
					Vector3 top = V(0f, 2.42f, 0f), l = On(a0, 1.25f, 1.98f), r = On(a1, 1.25f, 1.98f);
					b.Sheet((u, v) => top + (l + (r - l) * u - top) * v + V(0f, 0.09f * (float)Math.Sin(v * Math.PI) - 0.05f * (float)Math.Sin(u * Math.PI) * v, 0f), 2, 3);
					b.Use(Surface.Furniture);
					if (b.Fine) b.Round(V(0f, 1.75f, 0f), top + (l - top) * 0.55f, 0.007f, 0.007f, 3, false, false);
				}
				b.SolidBetween(-0.05f, 0f, -0.05f, 0.05f, 2.4f, 0.05f);
			});
			list.Add(MarketPart.MoneyTable, Facing.Any, "Money Table", b =>
			{
				b.Wood(-0.85f, 0.74f, -0.42f, 0.85f, 0.8f, 0.42f, 0, Surface.Furniture, 0.015f);
				for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
				{
					b.Use(Surface.Furniture);
					b.Lathe(V(x * 0.74f, 0f, z * 0.33f), new[] { new Vector2(0.03f, 0f), new Vector2(0.05f, 0.1f), new Vector2(0.03f, 0.2f), new Vector2(0.055f, 0.4f), new Vector2(0.03f, 0.6f), new Vector2(0.045f, 0.74f) }, 8);
				}
				b.Use(Swatch.Green);
				b.Box(-0.7f, 0.8f, -0.36f, 0.7f, 0.806f, 0.36f);
				b.SolidBetween(-0.85f, 0f, -0.42f, 0.85f, 0.85f, 0.42f);
				if (!b.Middling) return;
				for (int k = 0; k < (b.Fine ? 15 : 5); k++)
				{
					float h = b.Random.Between(0.03f, 0.12f);
					var at = V(-0.1f + k % 5 * 0.09f, 0.806f, -0.06f + k / 5 * 0.09f);
					b.Use(k % 4 == 1 ? Swatch.Steel : Swatch.Gold);
					b.Round(at, at + V(b.Random.Between(-0.006f, 0.006f), h, 0f), 0.032f, 0.032f, 8, false);
				}
				b.Wood(-0.62f, 0.806f, -0.3f, -0.24f, 0.98f, -0.04f, 0, Surface.Timber);
				b.Use(Swatch.Iron);
				foreach (float x in new[] { -0.55f, -0.33f }) b.Box(x, 0.80f, -0.305f, x + 0.03f, 0.986f, -0.035f, 0.003f);
				b.Box(-0.45f, 0.88f, -0.04f, -0.4f, 0.94f, -0.025f, 0.004f);
				b.Use(Swatch.Paper);
				b.Box(-0.55f, 0.806f, 0.06f, -0.25f, 0.812f, 0.3f);
				b.Use(Swatch.BookRed);
				b.Box(0.42f, 0.806f, 0.08f, 0.66f, 0.85f, 0.3f, 0.008f);
			});
		}

		/// <summary>A fish on its side, its head towards −z.</summary>
		internal static void Fish(PieceBuilder b, Vector3 at, float length, float turn, Swatch skin)
		{
			b.Push(at, V(0f, turn, 0f));
			b.Use(skin);
			float h = length * 0.5f, r = length * 0.13f;
			b.Tube(new[] { V(0f, 0f, -h), V(0f, 0f, -h * 0.82f), V(0f, 0f, -h * 0.4f), V(0f, 0f, h * 0.1f), V(0f, 0f, h * 0.62f), V(0f, 0f, h * 0.76f) }, 1f, b.Fine ? 7 : 4, new[] { r * 0.25f, r * 0.7f, r, r * 0.85f, r * 0.3f, r * 0.2f });
			b.Hexa(new[] { V(-r * 0.2f, -0.004f, h * 0.7f), V(r * 0.2f, -0.004f, h * 0.7f), V(-r * 0.2f, 0.004f, h * 0.7f), V(r * 0.2f, 0.004f, h * 0.7f), V(-r * 1.1f, -0.003f, h * 1.05f), V(r * 1.1f, -0.003f, h * 1.05f), V(-r * 1.1f, 0.003f, h * 1.05f), V(r * 1.1f, 0.003f, h * 1.05f) }, 0f);
			b.Use(Swatch.Soot);
			if (b.Fine) b.Ball(V(0f, r * 0.55f, -h * 0.72f), V(0.009f, 0.006f, 0.009f), 4);
			b.Pop();
		}
	}
}
