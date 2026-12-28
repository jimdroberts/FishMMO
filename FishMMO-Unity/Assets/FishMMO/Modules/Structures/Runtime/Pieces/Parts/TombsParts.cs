using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Tombs family, 740 to 779. Numbers are stored in designs: append, never renumber.</summary>
	public enum TombsPart
	{
		Headstone = 740, HeadstoneTall = 741, Ledger = 742, GraveKerb = 743, FreshGrave = 744, WoodMarker = 745, CairnHeap = 746, Urn = 747, Offerings = 748, DroppedArms = 749,
		Sarcophagus = 750, LidPlain = 751, LidKnight = 752, LidLady = 753, Coffin = 754, BoneHeap = 755, Skeleton = 756, NicheWall = 757, SkullWall = 758, DeadLantern = 759,
		Pyre = 760, Barrow = 761, BarrowFront = 762, KerbStone = 763, ShipOfTheDead = 764, TombDoor = 765, UrnWall = 766, Candles = 767, Shroud = 768, Dome = 769, Coffer = 770, GraveRail = 771,
		SkullPole = 772, BarrowPassage = 773, SkeletonSitting = 774, BonePillar = 775, EarthVault = 776, EarthEnd = 777, SkyBier = 778,
	}

	internal static partial class TombsParts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Stones(list);
			Chambers(list);
			Snapped.Twins(list, first,
				new Enum[] { TombsPart.Ledger, TombsPart.GraveKerb, TombsPart.FreshGrave, TombsPart.CairnHeap, TombsPart.Sarcophagus, TombsPart.Coffin, TombsPart.BoneHeap, TombsPart.Skeleton, TombsPart.SkeletonSitting, TombsPart.Pyre, TombsPart.Barrow, TombsPart.BarrowFront, TombsPart.BarrowPassage, TombsPart.KerbStone, TombsPart.EarthVault, TombsPart.EarthEnd, TombsPart.Coffer, TombsPart.DroppedArms },
				new Enum[] { TombsPart.NicheWall, TombsPart.SkullWall, TombsPart.UrnWall },
				new Enum[] { TombsPart.Offerings, TombsPart.Candles, TombsPart.Shroud });
		}

		private static void Stones(List<BuiltinPiece> list)
		{
			string[] names = { "Headstone Round", "Headstone Shoulders", "Headstone Pointed", "Headstone Sun", "Headstone Rough", "Headstone Scroll" };
			for (int i = 0; i < names.Length; i++)
			{
				int kind = i;
				Action<PieceBuilder> build = b => Headstone(b, kind);
				list.Add(TombsPart.Headstone, Facing.Any, names[i], build).Ruin = b => { build(b); Snapped.Above(b, Snapped.Dice(names[kind]).Between(0.35f, 0.65f), 0.5f, 90f, 0.04f); };
			}
			list.Add(TombsPart.HeadstoneTall, Facing.Any, "Grave Pillar Urn", GravePillar).Ruin = b => { GravePillar(b); Snapped.Above(b, 1.2f, 0.5f, 50f, 0.05f); };
			list.Add(TombsPart.HeadstoneTall, Facing.Any, "Grave Needle", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.42f, -0.05f, -0.42f, 0.42f, 0.22f, 0.42f, 0.02f, 0.03f, 0, Faces.Bottom);
				b.Box(-0.32f, 0.22f, -0.32f, 0.32f, 0.78f, 0.32f, 0.02f, 1, Faces.Bottom, true);
				b.Box(-0.37f, 0.76f, -0.37f, 0.37f, 0.86f, 0.37f, 0.03f, 0, Faces.None, true);
				b.Loft(new List<Vector3[]> { Square(0.23f, 0.86f), Square(0.155f, 2.55f), Square(0.012f, 2.82f) }, false, true, 20f);
				if (b.Fine) MonumentsParts.Letters(b, 0.24f, 0.34f, 0.68f, 0.32f, 0.05f);
				b.SolidBetween(-0.38f, 0f, -0.38f, 0.38f, 2.6f, 0.38f);
			}, 0.7f);
			list.Add(TombsPart.Ledger, Facing.Any, "Grave Slab", b =>
			{
				b.Use(Surface.Carved);
				b.Push(V(0f, 0f, 0f), V(b.Random.Between(-1.5f, 1.5f), 0f, b.Random.Between(-2f, 2f)));
				b.Worn(-0.42f, -0.06f, -1.0f, 0.42f, 0.15f, 1.0f, 0.02f, 0.035f, 2, Faces.Bottom);
				if (b.Middling)
				{
					b.Push(V(0f, 0.15f, 0f), V(-90f, 0f, 0f));
					b.Box(-0.34f, -0.88f, -0.01f, 0.34f, -0.84f, 0.014f, 0.004f, 0, Faces.Back);
					b.Box(-0.34f, 0.84f, -0.01f, 0.34f, 0.88f, 0.014f, 0.004f, 0, Faces.Back);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.32f - 0.02f, -0.84f, -0.01f, k * 0.32f + 0.02f, 0.84f, 0.014f, 0.004f, 1, Faces.Back);
					b.Push(V(0f, 0.50f, -0.004f));
					b.Extrude(MonumentsParts.Star(8, 0.20f, 0.10f), 0f, 0.024f, 0.004f, -1, false);
					b.Pop();
					if (b.Fine) MonumentsParts.Letters(b, 0.25f, -0.70f, 0.18f, 0f, 0.07f);
					b.Pop();
				}
				b.Pop();
				b.SolidBetween(-0.42f, 0f, -1.0f, 0.42f, 0.15f, 1.0f);
			});
			list.Add(TombsPart.GraveKerb, Facing.Any, "Grave Kerb Flowers", b =>
			{
				// The head is at -z, under the stone at the pivot.
				b.Use(Surface.StoneTrim);
				b.Worn(-0.50f, -0.05f, 0.02f, -0.38f, 0.16f, 2.0f, 0.01f, 0.02f, 2, Faces.Bottom);
				b.Worn(0.38f, -0.05f, 0.02f, 0.50f, 0.16f, 2.0f, 0.01f, 0.02f, 2, Faces.Bottom);
				b.Worn(-0.50f, -0.05f, 1.90f, 0.50f, 0.18f, 2.04f, 0.01f, 0.02f, 0, Faces.Bottom);
				b.Use(Surface.Earth);
				b.Push(V(0f, 0.05f, 1.0f));
				b.Drift(-0.40f, -0.95f, 0.40f, 0.95f, 0f, 0.13f, b.Fine ? 5 : 3);
				b.Pop();
				Flowers(b, V(0f, 0.12f, 0.9f), 0.30f, 0.75f, b.Fine ? 14 : 5);
				b.SolidBetween(-0.50f, 0f, 0.02f, 0.50f, 0.17f, 2.04f);
			});
			list.Add(TombsPart.FreshGrave, Facing.Any, "Fresh Grave", b =>
			{
				b.Use(Surface.Earth);
				b.Drift(-0.62f, -0.1f, 0.62f, 2.15f, -0.04f, 0.40f, b.Fine ? 8 : 4);
				StructureRandom random = b.Random;
				for (int i = 0; i < 9 && b.Fine; i++)
				{
					float s = random.Between(0.04f, 0.08f);
					b.Boulder(V(random.Between(-0.5f, 0.5f), 0.06f, random.Between(0f, 2f)), V(s * 1.2f, s, s), 0.4f, 4);
				}
				b.SolidBetween(-0.45f, 0f, 0.15f, 0.45f, 0.24f, 1.85f);
			});
			list.Add(TombsPart.WoodMarker, Facing.Any, "Grave Board", b =>
			{
				// A board under a small gable of two planks.
				b.Push(Vector3.zero, V(b.Random.Between(-4f, 4f), 0f, b.Random.Between(-5f, 5f)));
				b.Use(Surface.Timber);
				b.Box(-0.17f, -0.1f, -0.028f, 0.17f, 0.98f, 0.028f, 0.008f, 1, Faces.Bottom);
				b.Use(Surface.Planks);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(0f, 1.10f, 0f), V(k * 0.30f, 0.90f, 0f), 0.16f, 0.025f, V(k * 0.55f, 0.83f, 0f), 0.006f);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					b.Push(V(0f, 0f, 0.029f));
					MonumentsParts.Runes(b, 0f, 0.35f, 0.85f, 0.16f, b.Random.Range(90), false, 0.018f);
					b.Pop();
				}
				b.Pop();
				b.SolidBetween(-0.17f, 0f, -0.05f, 0.17f, 1f, 0.05f);
			});
			list.Add(TombsPart.WoodMarker, Facing.Any, "Grave Stake Rune", b =>
			{
				b.Push(Vector3.zero, V(b.Random.Between(-6f, 6f), 0f, b.Random.Between(-7f, 7f)));
				b.Use(Surface.Timber);
				b.Loft(new List<Vector3[]> { Square(0.075f, -0.1f), Square(0.07f, 1.05f), Square(0.045f, 1.12f), Square(0.09f, 1.18f), Square(0.09f, 1.34f), Square(0.01f, 1.50f) }, false, true, 25f);
				if (b.Fine)
				{
					b.Use(Swatch.Red);
					b.Push(V(0f, 0f, 0.073f));
					MonumentsParts.Runes(b, 0f, 0.3f, 1.0f, 0.14f, b.Random.Range(90), false, 0.014f);
					b.Pop();
				}
				b.Pop();
				b.SolidBetween(-0.1f, 0f, -0.1f, 0.1f, 1.4f, 0.1f);
			});
			list.Add(TombsPart.CairnHeap, Facing.Any, "Cairn Heap", b =>
			{
				b.Use(Surface.Rock);
				StructureRandom random = b.Random;
				int rows = b.Middling ? 5 : 3;
				for (int row = 0; row < rows; row++)
				{
					float t = row / (float)rows, r = 1.0f * (1f - t * 0.85f), y = 0.95f * t + 0.1f;
					int count = Math.Max(1, (int)Math.Round((b.Fine ? 11 : 6) * (1f - t)));
					for (int i = 0; i < count; i++)
					{
						StructureMath.SinCos(360f * (i + random.Between(-0.2f, 0.2f)) / count + row * 25f, out float s, out float c);
						float size = random.Between(0.20f, 0.30f) * (b.Fine ? 1f : 1.35f);
						b.Boulder(V(s * r * 0.85f, y, c * r * 0.85f), V(size * 1.25f, size * 0.72f, size), 0.28f, b.Fine ? 4 : 3);
					}
				}
				b.Boulder(V(0f, 0.35f, 0f), V(0.75f, 0.55f, 0.75f), 0.2f, 5);
				b.SolidBetween(-0.75f, 0f, -0.75f, 0.75f, 0.75f, 0.75f);
			});
			list.Add(TombsPart.Urn, Facing.Any, "Stone Urn", b =>
			{
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.05f), new Vector2(0.09f, 0.08f), new Vector2(0.075f, 0.12f), new Vector2(0.16f, 0.20f), new Vector2(0.235f, 0.34f), new Vector2(0.24f, 0.42f), new Vector2(0.18f, 0.50f), new Vector2(0.20f, 0.53f), new Vector2(0.20f, 0.56f), new Vector2(0.13f, 0.61f), new Vector2(0.05f, 0.65f), new Vector2(0.06f, 0.70f), new Vector2(0f, 0.75f) }, 16, 0f, 360f, 35f);
				if (b.Fine)
				{
					// A cloth lies over one shoulder of it.
					for (int k = -1; k <= 1; k += 2) b.Tube(Smooth(new[] { V(k * 0.18f, 0.50f, 0f), V(k * 0.30f, 0.46f, 0f), V(k * 0.24f, 0.34f, 0f) }, 3), 0.022f, 5);
				}
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 0.7f, 0.2f);
			});
			list.Add(TombsPart.Offerings, Facing.Any, "Offerings", b =>
			{
				b.Use(Swatch.Clay);
				b.Lathe(V(-0.14f, 0f, 0.02f), new[] { new Vector2(0.05f, 0f), new Vector2(0.10f, 0.05f), new Vector2(0.105f, 0.07f), new Vector2(0.085f, 0.06f), new Vector2(0f, 0.035f) }, 10);
				b.Use(Swatch.Apple);
				for (int i = 0; i < 3 && b.Middling; i++) b.Ball(V(-0.17f + 0.05f * i, 0.07f + 0.02f * (i % 2), 0.01f + 0.02f * i), V(0.03f), 6);
				foreach ((float x, float z, float tall) in new[] { (0.06f, -0.04f, 0.13f), (0.13f, 0.03f, 0.09f), (0.19f, -0.05f, 0.17f) }) Candle(b, V(x, 0f, z), tall);
				Flowers(b, V(0.02f, 0.02f, 0.13f), 0.13f, 0.03f, b.Fine ? 6 : 2);
			});
			list.Add(TombsPart.Candles, Facing.Any, "Candle Group", b =>
			{
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Middling ? 7 : 3); i++) Candle(b, V(random.Between(-0.22f, 0.22f), 0f, random.Between(-0.12f, 0.12f)), random.Between(0.07f, 0.24f), i < 1);
			});
			list.Add(TombsPart.DroppedArms, Facing.Any, "Dropped Arms", b =>
			{
				b.Use(Surface.Metal);
				Gear.Sword(b, V(-0.1f, 0.05f, 0.35f), V(0.5f, -0.02f, -0.86f), V(0f, 1f, 0.1f), 0.85f, 1f);
				b.Use(Surface.Planks);
				Gear.RoundShield(b, V(0.38f, 0.10f, -0.12f), V(-78f, 20f, 0f), 0.36f);
				b.Use(Surface.Metal);
				b.Lathe(V(-0.42f, 0f, -0.22f), new[] { new Vector2(0.15f, 0.02f), new Vector2(0.155f, 0.05f), new Vector2(0.125f, 0.08f), new Vector2(0.115f, 0.16f), new Vector2(0.075f, 0.22f), new Vector2(0f, 0.245f) }, 14);
			});
			list.Add(TombsPart.KerbStone, Facing.Any, "Kerb Stone", b =>
			{
				var s = new Sculptor { Blend = 0.03f, Floor = -0.2f, Wear = 0.035f, WearScale = 3f, Seed = b.Random.Range(900) };
				s.Block(V(0f, 0.32f, 0f), V(0.46f, 0.48f, 0.20f), 0.08f, V(-4f, 0f, b.Random.Between(-4f, 4f)));
				s.Make(b, Surface.Rock, 0.085f, 220, 90, 24);
				b.SolidBetween(-0.45f, 0f, -0.2f, 0.45f, 0.75f, 0.2f);
			});
			list.Add(TombsPart.GraveRail, Facing.Any, "Grave Railing", b =>
			{
				// 2 m of low iron between two posts, the second one belongs to the next length.
				b.Use(Surface.Metal);
				b.Box(-1.03f, -0.05f, -0.03f, -0.97f, 0.86f, 0.03f, 0.008f, 1, Faces.Bottom);
				b.Ball(V(-1f, 0.91f, 0f), V(0.05f), 7);
				foreach (float y in new[] { 0.14f, 0.66f }) b.Box(-1f, y, -0.014f, 1f, y + 0.035f, 0.014f, 0f, 0, Faces.Sides);
				int bars = b.Fine ? 13 : b.Middling ? 7 : 3;
				for (int i = 1; i <= bars; i++)
				{
					float x = -1f + 2f * i / (bars + 1f);
					b.Round(V(x, 0.05f, 0f), V(x, 0.80f, 0f), 0.011f, 0.011f, 4, false, false);
					if (b.Fine) b.Round(V(x, 0.78f, 0f), V(x, 0.90f, 0f), 0.022f, 0.001f, 4, true, false);
				}
				b.SolidBetween(-1f, 0f, -0.04f, 1f, 0.8f, 0.04f);
			});
			list.Add(TombsPart.SkullPole, Facing.Any, "Skull Stake", b =>
			{
				b.Use(Surface.Timber);
				b.Round(V(0f, -0.1f, 0f), V(0.05f, 1.75f, 0f), 0.045f, 0.025f, 7);
				Skull(b, V(0.05f, 1.82f, 0f), V(6f, b.Random.Between(-20f, 20f), 0f), 1.1f);
				b.Use(Surface.Rope);
				b.Lathe(V(0.04f, 1.48f, 0f), new[] { new Vector2(0.03f, 0f), new Vector2(0.055f, 0.02f), new Vector2(0.03f, 0.06f) }, 7);
				b.Use(Surface.Cloth);
				if (b.Middling) b.Cloth(V(-0.02f, 1.5f, 0.05f), V(0.12f, 1.5f, 0.05f), V(0.14f, 1.02f, 0.07f), V(0.02f, 1.10f, 0.07f), V(0f, 0f, 0.03f), 3, 4);
				b.SolidBetween(-0.05f, 0f, -0.05f, 0.09f, 1.7f, 0.05f);
			});
		}

		private static Vector3[] Square(float half, float y)
		{
			float c = half * 0.86f;
			return new[] { V(-c, y, half), V(c, y, half), V(half, y, c), V(half, y, -c), V(c, y, -half), V(-c, y, -half), V(-half, y, -c), V(-half, y, c) };
		}

		internal static void Candle(PieceBuilder b, Vector3 at, float tall, bool mark = true)
		{
			b.Use(Swatch.Wax);
			b.Round(at, at + V(0f, tall, 0f), 0.024f, 0.019f, 7);
			if (b.Fine) b.Lathe(at, new[] { new Vector2(0.042f, 0f), new Vector2(0.030f, 0.012f), new Vector2(0.018f, 0.02f) }, 7);
			b.Use(Swatch.Flame);
			b.Lathe(at + V(0f, tall + 0.006f, 0f), new[] { new Vector2(0.004f, 0f), new Vector2(0.010f, 0.014f), new Vector2(0f, 0.045f) }, 5);
			if (mark) b.Mark(MarkKind.Candle, at + V(0f, tall + 0.03f, 0f), 0.8f);
		}

		internal static void Flowers(PieceBuilder b, Vector3 middle, float x, float z, int count)
		{
			StructureRandom random = b.Random;
			for (int i = 0; i < count; i++)
			{
				Vector3 at = middle + V(random.Between(-x, x), 0f, random.Between(-z, z)), top = at + V(random.Between(-0.04f, 0.04f), random.Between(0.09f, 0.17f), random.Between(-0.04f, 0.04f));
				b.Use(Swatch.Leaf);
				b.Round(at, top, 0.006f, 0.004f, 3, false, false);
				if (b.Fine) b.Triangle(at, at + V(0.05f, 0.07f, 0.02f), at + V(0.01f, 0.06f, 0f));
				b.Use(random.Pick(Swatch.FlowerPink, Swatch.FlowerWhite, Swatch.FlowerYellow, Swatch.FlowerWhite));
				b.Lathe(top, new[] { new Vector2(0.006f, -0.006f), new Vector2(0.034f, 0.014f), new Vector2(0.012f, 0.008f), new Vector2(0f, 0.016f) }, 6);
			}
		}

		private static void Headstone(PieceBuilder b, int kind)
		{
			StructureRandom random = b.Random;
			b.Use(kind == 4 ? Surface.Rock : Surface.Carved);
			b.Push(Vector3.zero, V(random.Between(-5f, 3f), random.Between(-3f, 3f), random.Between(-4f, 4f)));
			if (kind == 4)
			{
				var s = new Sculptor { Blend = 0.03f, Floor = -0.15f, Wear = 0.025f, WearScale = 4f, Seed = 104 };
				s.Block(V(0f, 0.42f, 0f), V(0.30f, 0.58f, 0.10f), 0.05f, V(-3f, 0f, 3f));
				s.Make(b, Surface.Rock, 0.06f, 260, 110, 24);
				b.Use(Swatch.Cream);
				b.Push(V(0f, 0f, 0.115f), V(-3f, 0f, 3f));
				if (b.Fine) MonumentsParts.Runes(b, 0f, 0.28f, 0.85f, 0.17f, 4, false, 0.02f);
				b.Pop();
				b.Pop();
				b.SolidBetween(-0.3f, 0f, -0.1f, 0.3f, 0.95f, 0.1f);
				return;
			}
			var outline = new List<Vector2> { new Vector2(0.30f, -0.12f) };
			int steps = b.Fine ? 12 : b.Middling ? 7 : 3;
			float top = 0.95f;
			switch (kind)
			{
				case 0:
				case 3:
					for (int i = 0; i <= steps; i++)
					{
						StructureMath.SinCos(90f - 180f * i / steps, out float s, out float c);
						outline.Add(new Vector2(s * 0.30f, 0.66f + c * 0.29f));
					}
					break;
				case 1:
					outline.Add(new Vector2(0.30f, 0.70f));
					outline.Add(new Vector2(0.24f, 0.76f));
					for (int i = 0; i <= steps; i++)
					{
						StructureMath.SinCos(90f - 180f * i / steps, out float s, out float c);
						outline.Add(new Vector2(s * 0.19f, 0.77f + c * 0.19f));
					}
					outline.Add(new Vector2(-0.24f, 0.76f));
					outline.Add(new Vector2(-0.30f, 0.70f));
					break;
				case 2:
					outline.Add(new Vector2(0.30f, 0.72f));
					outline.Add(new Vector2(0.17f, 0.90f));
					outline.Add(new Vector2(0f, 1.02f));
					outline.Add(new Vector2(-0.17f, 0.90f));
					outline.Add(new Vector2(-0.30f, 0.72f));
					break;
				default:
					outline.Add(new Vector2(0.27f, 0.62f));
					outline.Add(new Vector2(0.33f, 0.72f));
					outline.Add(new Vector2(0.30f, 0.84f));
					outline.Add(new Vector2(0.16f, 0.86f));
					outline.Add(new Vector2(0.09f, 0.97f));
					outline.Add(new Vector2(-0.09f, 0.97f));
					outline.Add(new Vector2(-0.16f, 0.86f));
					outline.Add(new Vector2(-0.30f, 0.84f));
					outline.Add(new Vector2(-0.33f, 0.72f));
					outline.Add(new Vector2(-0.27f, 0.62f));
					break;
			}
			outline.Add(new Vector2(-0.30f, -0.12f));
			b.Extrude(outline, -0.065f, 0.065f, 0.014f, 1);
			b.Push(V(0f, 0f, 0.065f));
			if (b.Middling)
			{
				switch (kind)
				{
					case 3: // half a sun over a line
						b.Push(V(0f, 0.60f, -0.004f));
						for (int i = -3; i <= 3; i++)
						{
							StructureMath.SinCos(i * 27f, out float s, out float c);
							MonumentsParts.Stroke(b, V(s * 0.11f, c * 0.11f, 0f), V(s * 0.21f, c * 0.21f, 0f), 0.022f, 0.016f);
						}
						b.Ball(V(0f, 0.012f, 0f), V(0.085f, 0.085f, 0.022f), 10);
						MonumentsParts.Stroke(b, V(-0.24f, -0.03f, 0f), V(0.24f, -0.03f, 0f), 0.022f, 0.016f);
						b.Pop();
						break;
					case 1: // a skull with wings
						b.Push(V(0f, 0.78f, 0f));
						b.Ball(V(0f, 0.01f, 0f), V(0.065f, 0.070f, 0.030f), 9);
						b.Box(-0.032f, -0.078f, -0.004f, 0.032f, -0.03f, 0.020f, 0.008f, 1, Faces.Back);
						b.Use(Swatch.Soot);
						for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.025f, 0.004f, 0.024f), V(0.014f, 0.016f, 0.008f), 5);
						b.Use(Surface.Carved);
						for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 3; i++) MonumentsParts.Stroke(b, V(k * 0.07f, 0.02f - 0.022f * i, 0f), V(k * (0.18f - 0.02f * i), 0.03f - 0.045f * i, 0f), 0.022f, 0.012f);
						b.Pop();
						break;
					default:
						b.Push(V(0f, kind == 5 ? 0.80f : 0.76f, -0.002f));
						if (b.Fine) b.Extrude(MonumentsParts.Star(kind == 2 ? 5 : 6, 0.10f, 0.045f), 0f, 0.018f, 0.003f, -1, false);
						b.Pop();
						break;
				}
				if (b.Fine) MonumentsParts.Letters(b, 0.21f, 0.14f, kind == 3 ? 0.52f : 0.62f, 0f, 0.045f);
			}
			b.Pop();
			b.Pop();
			b.SolidBetween(-0.3f, 0f, -0.09f, 0.3f, top, 0.09f);
		}

		private static void GravePillar(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Worn(-0.42f, -0.05f, -0.42f, 0.42f, 0.18f, 0.42f, 0.02f, 0.03f, 0, Faces.Bottom);
			b.Box(-0.30f, 0.18f, -0.30f, 0.30f, 1.25f, 0.30f, 0.02f, 1, Faces.Bottom, true);
			b.Box(-0.36f, 1.23f, -0.36f, 0.36f, 1.36f, 0.36f, 0.035f, 0, Faces.None, true);
			b.Box(-0.22f, 1.36f, -0.22f, 0.22f, 1.44f, 0.22f, 0.02f, 0, Faces.Bottom, true);
			b.Lathe(V(0f, 1.44f, 0f), new[] { new Vector2(0.12f, 0f), new Vector2(0.06f, 0.06f), new Vector2(0.15f, 0.20f), new Vector2(0.19f, 0.36f), new Vector2(0.13f, 0.46f), new Vector2(0.15f, 0.50f), new Vector2(0.08f, 0.56f), new Vector2(0f, 0.66f) }, 14);
			if (b.Middling)
			{
				// A cloth hangs over the urn, a wreath on the front.
				b.Cloth((u, v) =>
				{
					float a = (u - 0.5f) * 170f, r = 0.10f + 0.115f * (float)Math.Sin(Math.Min(1f, v * 1.4f) * 1.571f) + 0.012f * (float)Math.Sin(u * 30f) * v;
					StructureMath.SinCos(a, out float s, out float c);
					return V(s * r, 1.99f - 0.52f * v, c * r);
				}, 12, 6);
				var ring = new List<Vector3>();
				for (int i = 0; i <= 16; i++)
				{
					StructureMath.SinCos(i * 22.5f, out float s, out float c);
					ring.Add(V(s * 0.15f, 0.92f + c * 0.15f, 0.31f));
				}
				b.Tube(ring, 0.030f, 5, null, false);
				if (b.Fine) MonumentsParts.Letters(b, 0.20f, 0.30f, 0.68f, 0.30f, 0.05f);
			}
			b.SolidBetween(-0.38f, 0f, -0.38f, 0.38f, 2.0f, 0.38f);
		}

		/// <summary>A skull, 0.2 high, its middle at the point given.</summary>
		internal static void Skull(PieceBuilder b, Vector3 at, Vector3 turn, float size = 1f, bool cheap = false)
		{
			b.Push(at, turn, V(size));
			b.Use(Surface.Bone);
			b.Ball(V(0f, 0.025f, -0.018f), V(0.072f, 0.074f, 0.092f), cheap ? 7 : 10);
			b.Hexa(new[] { V(-0.040f, -0.082f, 0.005f), V(0.040f, -0.082f, 0.005f), V(-0.056f, 0.01f, 0.0f), V(0.056f, 0.01f, 0.0f), V(-0.028f, -0.082f, 0.068f), V(0.028f, -0.082f, 0.068f), V(-0.050f, 0.01f, 0.070f), V(0.050f, 0.01f, 0.070f) }, 0.008f, 1);
			if (b.Middling)
			{
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.028f, 0.006f, 0.066f), V(0.019f, 0.021f, 0.016f), cheap ? 5 : 7);
				b.Triangle(V(-0.010f, -0.040f, 0.076f), V(0.010f, -0.040f, 0.076f), V(0f, -0.014f, 0.078f));
			}
			b.Pop();
		}

		internal static void LongBone(PieceBuilder b, Vector3 from, Vector3 to, float r = 0.017f)
		{
			b.Use(Surface.Bone);
			b.Round(from, to, r, r, 5, false, false);
			if (!b.Middling) return;
			Vector3 way = StructureMath.Unit(to - from), side = StructureMath.Unit(Vector3.Cross(way, Math.Abs(way.y) > 0.9f ? V(1f, 0f, 0f) : V(0f, 1f, 0f)));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Ball(from + side * (k * r * 0.75f), V(r * 1.35f), 5);
				b.Ball(to + side * (k * r * 0.75f), V(r * 1.35f), 5);
			}
		}
	}
}
