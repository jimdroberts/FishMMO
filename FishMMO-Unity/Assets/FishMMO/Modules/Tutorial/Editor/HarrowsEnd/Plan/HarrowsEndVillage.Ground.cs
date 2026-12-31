using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>The lanes, the chapel and its yard, the fold, the wagons and the pier.</summary>
	internal static partial class HarrowsEndVillage
	{
		/// <summary>The regiments' colours, west to east: five schools of magic, then four of steel.</summary>
		public static readonly (string Name, Color Cloth, Color Trim)[] Banners =
		{
			("Fire", new Color(0.86f, 0.34f, 0.06f), new Color(0.98f, 0.80f, 0.32f)),
			("Frost", new Color(0.42f, 0.70f, 0.90f), new Color(0.94f, 0.97f, 1f)),
			("Nature", new Color(0.18f, 0.46f, 0.18f), new Color(0.80f, 0.88f, 0.46f)),
			("Light", new Color(0.92f, 0.80f, 0.42f), new Color(1f, 0.98f, 0.90f)),
			("Shadow", new Color(0.33f, 0.18f, 0.48f), new Color(0.76f, 0.60f, 0.90f)),
			("Sword", new Color(0.62f, 0.09f, 0.08f), new Color(0.86f, 0.84f, 0.80f)),
			("Shield", new Color(0.62f, 0.09f, 0.08f), new Color(0.86f, 0.68f, 0.28f)),
			("Spear", new Color(0.62f, 0.09f, 0.08f), new Color(0.16f, 0.13f, 0.12f)),
			("Bow", new Color(0.62f, 0.09f, 0.08f), new Color(0.34f, 0.42f, 0.26f)),
		};

		/// <summary>The first banner's middle, and from one to the next, metres along the way.</summary>
		public const float BannerFrom = -1.7f, BannerEach = 1.55f, BannerZ = 8.55f, BannerHigh = 4.25f;

		// ── Along the ground: these are laid in the scene's own metres, so that they follow the land ──

		/// <summary>A wall or a fence along the ground from corner to corner, and above it the end of the way.</summary>
		private static void Line(StructureBuild b, Enum part, float module, Enum post, params float[] corners)
		{
			for (int i = 0; i + 3 < corners.Length; i += 2)
			{
				float x0 = corners[i], z0 = corners[i + 1], x1 = corners[i + 2], z1 = corners[i + 3];
				float length = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
				int count = Math.Max(1, (int)Math.Round(length / module));
				float yaw = StructureMath.YawAlong(new Vector3(x1 - x0, 0f, z1 - z0));
				for (int k = 0; k < count; k++)
				{
					float t = (k + 0.5f) / count, x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t;
					b.Add(part, On(x, z), yaw, Facing.Any, new Vector3(length / (count * module) * 1.01f, 1f, 1f));
					if (post != null && k > 0) b.Add(post, On(x0 + (x1 - x0) * k / count, z0 + (z1 - z0) * k / count), yaw);
				}
				if (post != null)
				{
					if (i == 0) b.Add(post, On(x0, z0), yaw);
					b.Add(post, On(x1, z1), yaw);
				}
			}
		}

		/// <summary>Where fires burn that no building of its own is burning for, and how large: over baskets, torches and heaps.</summary>
		public static readonly Dictionary<Vector3, float> Fires = new Dictionary<Vector3, float>();

		/// <summary>A basket of burning wood by the way; for a building laid in the scene's own metres.</summary>
		private static void Basket(StructureBuild b, float x, float z)
		{
			b.Add(LightsPart.EmberBasket, On(x, z), 0f);
			Fires[On(x, z, 0.72f)] = 0.62f;
		}

		private static void Guards(string name, params float[] corners)
		{
			for (int i = 0; i + 3 < corners.Length; i += 2) Guard(name, corners[i], corners[i + 1], corners[i + 2], corners[i + 3]);
		}

		private static void Lanes()
		{
			(float X, float Z, int Cells, StructureStyleData Style, int Kind)[] rows =
			{
				(-112f, 14.2f, 6, Red, 0), (-96f, 14.4f, 5, Green, 1), (-79f, 14f, 4, Blue, 1), (-64f, 14.6f, 5, Red, 2), (-46f, 14.2f, 4, Green, 1), (-30f, 15.5f, 4, Blue, 0),
				(-110f, -14.2f, 5, Blue, 1), (-93f, -14.4f, 4, Red, 0), (-76f, -14f, 5, Green, 2), (-59f, -14.4f, 5, Blue, 1), (-43f, -14.2f, 4, Red, 1), (-27f, -15.5f, 4, Green, 0),
			};
			for (int i = 0; i < rows.Length; i++)
			{
				(float x, float z, int cells, StructureStyleData style, int kind) = rows[i];
				int seed = 40 + i;
				string name = kind == 2 ? "Burnt House " + (i + 1) : kind == 1 ? "Burning House " + (i + 1) : "Lane House " + (i + 1);
				Put(name, b =>
				{
					if (kind == 2) Ruin(b, cells);
					else House(b, cells, false, kind == 0);
					if (kind == 1) Flames(b, cells);
				}, kind == 0 ? style : Burnt, On(x, z), z > 0f ? 180f : 0f, null, seed);
			}

			// What was dropped and piled up in the lanes under the way: something soft to look down on, and carts that burn.
			Put("Lane Things", b =>
			{
				foreach ((float x, float z, float yaw) in new[] { (-101.6f, 4.9f, 20f), (-88.2f, -5.2f, 200f), (-62f, 5.4f, 70f), (-47f, -5.8f, 250f) }) b.Add(FarmPart.HayMow, On(x, z), yaw, Facing.Any, new Vector3(1.6f, 1f, 1.3f));
				b.Add(MarketPart.Cart, On(-107f, -7.2f), 80f, Facing.Cloth);
				b.Add(MarketPart.Cart, On(-83f, 6.9f), 250f);
				b.Add(MarketPart.HandCart, On(-70f, -6.6f), 140f);
				b.Add(RuinsPart.CharredHeap, On(-62.3f, -0.4f), 30f);
				b.Light(MarkKind.Fire, On(-62.3f, -0.3f, 0.5f), 1.7f);
				Fires[On(-62.3f, -0.3f, 0.25f)] = 0.8f;
				b.Add(RuinsPart.CharredHeap, On(-53f, 7.4f), 110f);
				b.Light(MarkKind.Fire, On(-53f, 7.4f, 0.5f), 1.3f);
				Fires[On(-53f, 7.4f, 0.25f)] = 0.8f;
				b.Add(RuinsPart.Ash, On(-62.3f, 0f), 0f);
				b.Add(PieceRole.Barrel, On(-90f, 6.5f), 0f);
				b.Add(PieceRole.Barrel, On(-91f, 7.1f), 0f);
				b.Add(PieceRole.Crate, On(-58f, -7f), 20f);
				b.Add(PieceRole.Sacks, On(-58.9f, -7.2f), 80f);
				b.Add(FarmPart.Bales, On(-73.7f, 7.2f), 5f);
				b.Add(FarmPart.WellRing, On(-86f, 8.2f), 0f);
				b.Add(FarmPart.WellFrame, On(-86f, 8.2f), 0f);
				foreach ((float x, float z) in new[] { (-120f, 8.4f), (-99.2f, -8.6f), (-71.3f, 8.8f), (-50.6f, -8.8f), (-38f, 8.8f) })
				{
					Basket(b, x, z);
				}
			}, Red, Vector3.zero, 0f, null, 3);

			// Behind the cart shed both lanes are blocked: from here on the only way is the chapel's door.
			Put("Barricades", b =>
			{
				Line(b, WallsPart.Barricade, 2f, null, ShedFrom - 0.3f, -10.4f, ShedFrom - 0.3f, 10.4f);
				Line(b, WallsPart.Wattle, 2f, WallsPart.WattlePost, ShedFrom - 0.3f, 10.4f, -24.6f, 10.4f, ChapelFrom - 0.2f, 4.7f);
				Line(b, WallsPart.Wattle, 2f, WallsPart.WattlePost, ShedFrom - 0.3f, -10.4f, -24.6f, -10.4f, ChapelFrom - 0.2f, -4.7f);
				Basket(b, -20.6f, 4.3f);
				Basket(b, -20.6f, -4.3f);
				b.Add(CampPart.SupplyPile, On(-29f, 8.9f), 185f);
				b.Add(FarmPart.WoodStack, On(-28.4f, -9.4f), 0f);
				b.Add(FarmPart.LogStack, On(-25f, -8.6f), 20f);
			}, Green, Vector3.zero, 0f, null, 4);
			// The shed's own roof stands over the barricade: beside it the way ends higher up.
			float shed = ShedFrom - 0.3f;
			foreach (int side in new[] { -1, 1 })
			{
				Guard("Lane End", shed, side * 2.3f, shed, side * 10.4f, 8f);
				Guards("Lane End", shed, side * 10.4f, -24.6f, side * 10.4f, ChapelFrom, side * 4.6f);
			}
			Guard("Lane End", shed, -2.3f, shed, 2.3f, 3.2f);
		}

		/// <summary>A house the fire has done with: its stone foot, black posts, a chimney, and what still glows.</summary>
		private static void Ruin(StructureBuild b, int cells)
		{
			float x = cells, z = HouseHalf;
			b.Run(RuinsPart.CharredBay, new Vector3(-x, 0f, z), new Vector3(x, 0f, z));
			b.Run(RuinsPart.CharredBay, new Vector3(x, 0f, z), new Vector3(x, 0f, -z));
			b.Run(RuinsPart.CharredBay, new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z));
			b.Run(RuinsPart.CharredBay, new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z));
			b.Add(RuinsPart.ChimneyStack, x - 1.3f, 0f, -1.6f);
			for (int i = 0; i < cells - 1; i++)
			{
				float at = -x + 1.8f + i * 2.05f;
				b.Add(RuinsPart.Ash, at, 0.02f, b.Random.Between(-0.8f, 0.8f), b.Random.Between(0f, 360f));
				if (i % 2 == 0) b.Add(RuinsPart.CharredHeap, at, 0f, b.Random.Between(-1.2f, 1.2f), b.Random.Between(0f, 360f));
			}
			b.Light(MarkKind.Fire, new Vector3(-x + 1.8f, 0.5f, 0.4f), 1.8f);
			b.Light(MarkKind.Fire, new Vector3(1.4f, 0.4f, -0.8f), 1.2f);
			b.Light(MarkKind.Embers, new Vector3(-0.6f, 0.4f, 0.2f), 1.5f);
			b.Smoke(new Vector3(-1f, 1.6f, 0f), 3f);
		}

		/// <summary>Thatch that has caught: flames along the slopes, smoke over the ridge.</summary>
		private static void Flames(StructureBuild b, int cells)
		{
			float eaves = Plinth + StructureMeasures.Storey;
			int many = cells + 2;
			for (int i = 0; i < many; i++)
			{
				float x = -cells + 0.8f + i * (cells * 2f - 1.6f) / (many - 1) + b.Random.Between(-0.4f, 0.4f), up = i % 3 == 0 ? b.Random.Between(0.9f, 1f) : b.Random.Between(0.3f, 0.8f);
				float side = i % 2 == 0 ? 1f : -1f;
				b.Light(MarkKind.Fire, new Vector3(x, eaves + up * HouseHalf * Thatch + 0.25f, side * (1f - up) * HouseHalf), b.Random.Between(1.6f, 2.8f));
			}
			b.Light(MarkKind.Embers, new Vector3(0f, eaves + 2.6f, 0f), 2f);
			b.Smoke(new Vector3(-1.5f, eaves + 3f, 0f), 4f);
			b.Smoke(new Vector3(2f, eaves + 3f, 0f), 3f);
		}

		// ── The militia's chapel ──

		private static void Chapel()
		{
			const float tall = 1.5f;
			float middle = (ChapelFrom + ChapelTo) * 0.5f;
			Put("Militia Chapel", b =>
			{
				const int wide = 7, deep = 4;
				const float x = wide, z = deep;
				using (b.At(0f, Plinth, 0f))
				{
					b.Foundation(wide, deep);
					b.Floor(-x, -z, wide, deep, 0f, Facing.Stone);
					var up = new Vector3(1f, tall, 1f);
					for (int side = -1; side <= 1; side += 2)
					{
						for (int i = 0; i < wide; i++) b.Add(i % 2 == 1 ? PieceRole.WallTallWindow : PieceRole.Wall, new Vector3(-x + 1f + i * 2f, 0f, side * z), side > 0 ? 0f : 180f, Facing.Stone, up);
						// The ends stand open: the doors went for firewood and shields.
						b.Add(PieceRole.WallWideDoor, new Vector3(side * x, 0f, 0f), side * 90f, Facing.Stone, new Vector3(1f, tall, 1f));
						for (int k = -1; k <= 1; k += 2)
						{
							b.Add(PieceRole.Wall, new Vector3(side * x, 0f, k * 3f), side * 90f, Facing.Stone, up);
							b.Add(SacredPart.PierSquare, new Vector3(side * x, 0f, k * z), 0f, Facing.Any, new Vector3(1f, tall, 1f));
							b.Add(LightsPart.WallTorch, new Vector3(side * (x + 0.2f), 2f, k * 1.9f), side * 90f);
							b.Add(LightsPart.WallTorch, new Vector3(-side * (x - 0.2f), 2.1f, k * 2f), side * 90f);
						}
						for (int i = 0; i < 3; i++) b.Add(SacredPart.PierSquare, new Vector3(-4f + i * 4f, 0f, side * (z + 0.32f)), 0f, Facing.Any, new Vector3(0.8f, tall * 0.8f, 0.8f));
						b.Steps(new Vector3(side * (x + 0.75f), -Plinth, 0f), side * 90f, Plinth, 3f);
					}
					b.Storey = 1;
					b.Roof(new Vector3(0f, StructureMeasures.Storey * tall, 0f), wide, deep, RoofForm.Gable, 1.15f, Facing.Shingle, true, Facing.Stone);
					// A little turret with the bell that rang this morning.
					float ridge = StructureMeasures.Storey * tall + 4f * 1.15f;
					using (b.At(-x + 2.2f, ridge - 0.7f, 0f))
					{
						for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.DeckPost, new Vector3(i * 0.8f, 0f, k * 0.8f), k > 0 ? 180f : 0f, Facing.Any, new Vector3(1.1f, 1.1f, 1.1f));
						b.Add(PieceRole.Bell, new Vector3(0f, 2.8f, 0f), 0f, Facing.Any, new Vector3(0.5f, 0.9f, 0.9f));
						b.Roof(new Vector3(0f, 2.8f, 0f), 1, 1, RoofForm.Hip, 1.7f, Facing.Shingle);
					}
					b.Storey = 0;

					// What the militia left: racks half empty, benches pushed to the walls, a map nobody took down.
					b.Add(FurniturePart.WeaponRack, -5f, 0f, z - 0.22f, 180f);
					b.Add(FortressPart.SpearRack, -2.2f, 0f, z - 0.2f, 180f);
					b.Add(FurniturePart.ArmourStand, 0.4f, 0f, z - 0.7f, 200f);
					b.Add(FurniturePart.WeaponRack, 2.8f, 0f, z - 0.22f, 180f);
					b.Add(PieceRole.Pew, -4.6f, 0f, -z + 0.25f, 0f);
					b.Add(PieceRole.Pew, -2.4f, 0f, -z + 0.25f, 0f);
					b.Add(PieceRole.Pew, 1.6f, 0f, -z + 1.2f, 24f);
					b.Add(FurniturePart.MapTable, 4.2f, 0f, -z + 1f, 0f);
					b.Add(PieceRole.Crate, 5.9f, 0f, z - 1f, 100f);
					b.Add(PieceRole.Barrel, 5.8f, 0f, -z + 0.3f, 0f);
					b.Add(FurniturePart.Tapestry, -5.9f, 0.9f, -z + 0.18f, 0f);
					b.Add(PieceRole.Candle, 4.3f, 0.95f, -z + 1f, 0f);
				}
			}, Look(Rgb(0.36f, 0.26f, 0.20f), Rgb(0.95f, 0.91f, 0.82f), Facing.Stone), new Vector3(middle, Ground(middle, 0f), 0f), 0f, null, 9);
			float y = Ground(middle, 0f);
			// Solid, so that the view stays under it.
			Slopes("Chapel Roof", middle, y + Plinth + StructureMeasures.Storey * tall, 15f, 4f, 1.15f);
		}

		private static void Yard()
		{
			StructureStyleData stone = Look(Rgb(0.36f, 0.26f, 0.20f), Rgb(0.95f, 0.91f, 0.82f), Facing.Stone);
			Put("Chapel Yard", b =>
			{
				Line(b, WallsPart.MortaredWall, 2f, null, ChapelTo + 0.2f, YardHalf, YardTo, YardHalf, YardTo, 1.9f);
				Line(b, WallsPart.MortaredWall, 2f, null, ChapelTo + 0.2f, -YardHalf, YardTo, -YardHalf, YardTo, -1.9f);
				foreach (int side in new[] { -1, 1 })
				{
					Line(b, WallsPart.MortaredWall, 2f, null, ChapelTo, side * 4.4f, ChapelTo, side * YardHalf);
					b.Add(WallsPart.MortaredPier, On(ChapelTo, side * YardHalf), 0f);
					b.Add(WallsPart.MortaredPier, On(YardTo, side * YardHalf), 0f);
					b.Add(WallsPart.GatePier, On(YardTo, side * 1.9f), 0f, Facing.Any, new Vector3(0.8f, 0.8f, 0.8f));
					Basket(b, YardTo - 1.4f, side * 3.4f);
				}
				// The rail the regiments' banners hang from.
				float x0 = BannerFrom - 0.9f, x1 = BannerFrom + BannerEach * 8f + 0.9f;
				for (int i = 0; i < 4; i++) b.Add(PieceRole.DeckPost, On(x0 + (x1 - x0) * i / 3f, BannerZ + 0.12f), 180f, Facing.Any, new Vector3(1.2f, 1.72f, 1.2f));
				for (int i = 0; i < 7; i++) b.Add(LightsPart.Lintel, On(x0 + (x1 - x0) * (i + 0.5f) / 7f, BannerZ + 0.06f, BannerHigh), 0f, Facing.Any, new Vector3((x1 - x0) / 14f, 0.9f, 0.8f));
				// The practice ground.
				b.Add(FarmPart.ChopBlock, On(-0.6f, -5.2f), 25f);
				b.Add(FarmPart.WoodStack, On(-2.2f, -8.6f), 0f);
				// The chapel keeps the low sun off the sword: a fire of its own to be found by.
				Basket(b, 2.5f, -5.3f);
				b.Add(FortressPart.ArcheryTarget, On(11.2f, -7.4f), 300f);
				b.Add(FortressPart.Pell, On(8.6f, -7.9f), 10f);
				b.Add(FortressPart.SpearRack, On(3.4f, -8.95f), 0f);
				b.Add(FortressPart.QuintainPost, On(2.2f, -7.2f), 0f);
				b.Add(PieceRole.Barrel, On(11.9f, 7.6f), 0f);
				b.Add(PieceRole.Barrel, On(11.1f, 8.2f), 0f);
				b.Add(PieceRole.Bench, On(6f, -8.6f), 0f);
			}, stone, Vector3.zero, 0f, null, 6);
			for (int i = 0; i < Banners.Length; i++)
			{
				(string name, Color cloth, Color trim) = Banners[i];
				Put("Banner of " + name, b => b.Swaying(MonumentsPart.LongBanner, Vector3.zero, 180f, 2.5f, new Vector3(1f, 0f, 0f), 0.22f), Look(Rgb(0.36f, 0.26f, 0.20f), Color.white, Facing.Stone, 0f, cloth, trim),
					On(BannerFrom + i * BannerEach, BannerZ - 0.12f, BannerHigh), 0f, null, 1, true);
			}
			foreach (int side in new[] { -1, 1 })
			{
				Guards("Yard End", ChapelTo, side * 4f, ChapelTo, side * YardHalf, YardTo, side * YardHalf, YardTo, side * 1.9f);
				// From the yard's gate to the fold's.
				Guards("Fold End", YardTo, side * 1.9f, FoldFrom, side * 1.35f);
			}
		}

		// ── The fold ──

		private static void Fold()
		{
			Put("Sheepfold", b =>
			{
				foreach (int side in new[] { -1, 1 })
				{
					Line(b, WallsPart.DrystoneWall, 2f, null, YardTo + 0.4f, side * 2.2f, FoldFrom, side * 1.6f);
					Line(b, WallsPart.DrystoneWall, 2f, null, FoldFrom, side * 1.35f, FoldFrom, side * FoldHalf, FoldTo, side * FoldHalf, FoldTo, side * 1.6f);
					foreach (float x in new[] { FoldFrom, FoldTo }) b.Add(FarmPart.DryPier, On(x, side * FoldHalf), 0f, Facing.Any, new Vector3(1.1f, 1.15f, 1.1f));
					b.Add(FarmPart.DryPier, On(FoldTo, side * 1.6f), 0f, Facing.Any, new Vector3(1f, 1.15f, 1f));
					Line(b, WallsPart.DrystoneWall, 2f, null, FoldTo, side * 1.6f, RingAt - RingWide + 0.6f, side * 2.8f);
				}
				// Its gate hangs open on the way in.
				b.Add(FarmPart.BarGate, On(FoldFrom, 0f), 270f, Facing.Any, new Vector3(1.2f, 1f, 1f));
				// The shepherd's shelter in one corner, hay and water, and what the raiders have been through already.
				Vector3 shelter = On(39.5f, 7.1f);
				using (b.At(shelter, 180f))
				{
					for (int i = -1; i <= 1; i++)
					{
						b.Add(PieceRole.DeckPost, new Vector3(i * 2.4f, 0f, 1.2f), 180f, Facing.Any, new Vector3(1f, 0.8f, 1f));
						b.Add(PieceRole.DeckPost, new Vector3(i * 2.4f, 0f, -1.3f), 0f, Facing.Any, new Vector3(1f, 0.8f, 1f));
					}
					b.Storey = 1;
					b.Roof(new Vector3(0f, 2.1f, 0f), 3, 2, RoofForm.Gable, 0.7f, Facing.Thatch, true, Facing.Board);
					b.Storey = 0;
					b.Add(FarmPart.HayMow, -1.4f, 0f, -1.2f, 0f);
					b.Add(FarmPart.HayMow, 0.8f, 0f, -1.2f, 0f, Facing.Any, new Vector3(1f, 0.8f, 0.9f));
				}
				b.Add(FarmPart.HayRack, On(24f, 8.35f), 180f);
				b.Add(FarmPart.HayRack, On(30f, -8.4f), 0f);
				b.Add(FarmPart.Trough, On(35f, -7.6f), 95f);
				b.Add(FarmPart.Trough, On(21.6f, -7f), 20f);
				b.Add(PieceRole.Sacks, On(26.9f, -4.9f), 40f);
				b.Add(PieceRole.Sacks, On(27.6f, -4.3f), 130f);
				b.Add(MarketPart.HandCart, On(29.2f, -5.8f), 210f);
				b.Add(FarmPart.Bales, On(32.6f, 3.4f), 65f);
				Basket(b, 43.4f, -6.6f);
				Basket(b, FoldFrom + 1f, 2.8f);
			}, Green, Vector3.zero, 0f, null, 12);
			foreach (int side in new[] { -1, 1 })
			{
				Guards("Fold End", FoldFrom, side * 1.35f, FoldFrom, side * FoldHalf, FoldTo, side * FoldHalf, FoldTo, side * 1.6f, RingAt - RingWide + 0.3f, side * 2.9f);
			}
		}

		// ── The wagons ──

		/// <summary>A point of the ring: degrees from north, running on to the east.</summary>
		private static Vector3 OnRing(float degrees, float radius, float up = 0f)
		{
			double a = degrees * Math.PI / 180.0;
			return On(RingAt + radius * (float)Math.Sin(a), radius * (float)Math.Cos(a), up);
		}

		private static void Ring()
		{
			Put("Wagon Ring", b =>
			{
				(float At, Enum Part, Facing Cover)[] wagons =
				{
					(292f, MarketPart.Wagon, Facing.Cloth), (326f, MarketPart.Wagon, Facing.Any), (2f, MarketPart.Caravan, Facing.Any), (32f, MarketPart.Wagon, Facing.Cloth), (58f, MarketPart.Cart, Facing.Any),
					(122f, MarketPart.Cart, Facing.Cloth), (150f, MarketPart.Wagon, Facing.Any), (178f, MarketPart.Wagon, Facing.Cloth), (214f, MarketPart.Caravan, Facing.Any), (248f, MarketPart.Wagon, Facing.Any),
				};
				foreach ((float at, Enum part, Facing cover) in wagons) b.Add(part, OnRing(at, RingWide), at + 90f, cover);
				foreach (float at in new[] { 309f, 344f, 17f, 45f, 136f, 164f, 196f, 231f }) b.Add(at % 2f < 1f ? CampPart.SupplyPile : (Enum)PieceRole.Barrel, OnRing(at, RingWide + 0.2f), at);
				// The camp's fire, a little off the middle, and logs to sit on.
				Vector3 fire = On(RingAt - 0.6f, 2.6f);
				b.Add(CampPart.Tripod, fire, 40f);
				for (int i = 0; i < 3; i++)
				{
					Vector3 off = StructureMath.Turn(new Vector3(0f, 0f, 2.1f), 290f + i * 70f);
					b.Add(CampPart.LogSeat, On(fire.x + off.x, fire.z + off.z), 290f + i * 70f + 180f);
				}
				// The baker sells what is left.
				b.Add(MarketPart.StallFrame, On(64.6f, 5.6f), 220f, Facing.Cloth);
				using (b.At(On(64.6f, 5.6f), 220f)) b.Add(MarketPart.Goods, new Vector3(0f, 0.92f, 0.34f), 0f, MarketParts.Of(Array.IndexOf(MarketParts.Trades, "Baker")));
				b.Add(FurniturePart.Basket, On(65.6f, 7.0f), 0f);
				b.Add(PieceRole.Sacks, On(66.4f, 4.1f), 250f);
				b.Add(PieceRole.Sacks, On(66.7f, 3.3f), 280f);
				// The hedge mage's table glows; books and jars stand by.
				b.Add(FurniturePart.EnchantingTable, On(64f, -5.4f), 325f, Facing.Any, new Vector3(1.15f, 1f, 1.15f));
				b.Add(FurniturePart.Bookcase, On(65.9f, -5.1f), 305f);
				b.Add(FurniturePart.AlchemyBench, On(63.2f, -7.1f), 350f);
				b.Add(LightsPart.WizardLight, On(65.4f, -6.5f, 2.5f), 0f);
				b.Add(LightsPart.WizardLight, On(62.4f, -6.3f, 2.2f), 0f);
				// A stone older than the village. The real ones wake when they are touched; this one sleeps.
				b.Add(MonumentsPart.Stele, On(54.6f, 5.6f), 135f);
				b.Add(CampPart.Bedroll, On(57.6f, 6.8f), 160f);
				b.Add(CampPart.Bedroll, On(59.4f, 7.1f), 175f);
				Basket(b, 52.6f, 3.3f);
				Basket(b, 67.6f, 3.2f);
				Basket(b, 67.6f, -3.2f);
			}, Red, Vector3.zero, 0f, null, 21);
			// All round, but for the two ways through.
			for (int i = 0; i < 24; i++)
			{
				float a = i * 15f, z = a + 15f;
				if (a >= 255f && z <= 285f || a >= 75f && z <= 105f) continue;
				Vector3 from = OnRing(a, RingWide + 0.1f), to = OnRing(z, RingWide + 0.1f);
				Guard("Ring End", from.x, from.z, to.x, to.z);
			}
		}

		// ── The pier and the ferry ──

		private static void Pier()
		{
			float from = RingAt + RingWide - 0.2f;
			Put("River Road", b =>
			{
				foreach (int side in new[] { -1, 1 })
				{
					Line(b, WallsPart.DrystoneWall, 2f, null, from, side * 2.8f, 78f, side * 3f, PierFrom + 0.4f, side * 2f);
					Basket(b, 77.6f, side * 2.2f);
				}
				b.Add(ShipsPart.RowboatHull, On(84.4f, 7.2f, 0.15f), 62f);
				b.Add(PieceRole.Crate, On(83.4f, 1.35f), 10f);
				b.Add(PieceRole.Barrel, On(82.5f, 1.25f), 0f);
			}, Green, Vector3.zero, 0f, null, 31);
			Put("Pier", b =>
			{
				const int spans = 4;
				float each = (PierTo - PierFrom) / spans;
				for (int i = 0; i < spans; i++) b.Add(HarbourPart.PierSpan, each * (i + 0.5f), 0f, 0f, 90f, Facing.Any, new Vector3(1.12f, 1f, each / 4f));
				for (int i = 1; i <= spans; i++) b.Add(HarbourPart.PierBent, each * i - 0.35f, 0f, 0f, 90f, Facing.Any, new Vector3(1.12f, 1.5f, 1f));
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 6; i++) b.Add(PieceRole.DeckRail, new Vector3(1f + i * 2.05f, 0.16f, side * 1.62f), 0f);
					b.Add(HarbourPart.PierLamp, new Vector3(3.6f, 0f, side * 1.72f), side > 0 ? 180f : 0f);
					b.Add(HarbourPart.PierLamp, new Vector3(12.6f, 0f, side * 1.72f), side > 0 ? 180f : 0f);
					b.Add(HarbourPart.MooringPile, new Vector3(13.6f, 0f, side * 1.75f), side * 90f, Facing.Any, new Vector3(1f, 1.4f, 1f));
				}
			}, Green, new Vector3(PierFrom, PierHigh, 0f), 0f, null, 32);
			// It crosses with whoever stands on it on their own screen: nothing of it is solid.
			Ferry = Put("Last Ferry", b =>
			{
				b.Nest("ship.ferry", Vector3.zero, 0f, 1f, spec => spec.With("Loaded", 1f));
				// Flames and light stay where they were lit, and it sails.
				b.Built.Marks.Clear();
			}, Red, new Vector3(PierTo + 5.5f, HarrowsEndLand.Water, 0f), 0f, null, 33, true);
			foreach (int side in new[] { -1, 1 })
			{
				Guards("Road End", from, side * 2.4f, 78f, side * 3f, PierFrom, side * 1.75f, PierTo, side * 1.75f);
			}
			Guard("Pier End", PierTo + 0.1f, -1.8f, PierTo + 0.1f, 1.8f);
		}

		public static VillageBuilding Ferry { get; private set; }
	}
}
