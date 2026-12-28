using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Carved animals, riders and what they stand on.</summary>
	internal static partial class MonumentsParts
	{
		/// <summary>How high every pedestal is: a statue put on one stands here.</summary>
		public const float PlinthHigh = 1.2f;

		private static void Creatures(List<BuiltinPiece> list)
		{
			list.Add(MonumentsPart.PlinthSquare, Facing.Any, "Pedestal Panelled", b => SquarePlinth(b, 0.60f, 0.60f, true)).Ruin = b => { SquarePlinth(b, 0.60f, 0.60f, true); Snapped.Above(b, 0.9f, 0.35f, 40f, 0.06f); };
			list.Add(MonumentsPart.PlinthSquare, Facing.Any, "Pedestal Plain", b => SquarePlinth(b, 0.58f, 0.58f, false), 0.6f).Ruin = b => { SquarePlinth(b, 0.58f, 0.58f, false); Snapped.Above(b, 0.85f, 0.4f, 200f, 0.06f); };
			list.Add(MonumentsPart.PlinthRound, Facing.Any, "Pedestal Round", RoundPlinth).Ruin = b => { RoundPlinth(b); Snapped.Above(b, 0.85f, 0.4f, 110f, 0.06f); };
			list.Add(MonumentsPart.PlinthRough, Facing.Any, "Pedestal Rock", b =>
			{
				var s = new Sculptor { Blend = 0.05f, Floor = -0.12f, Wear = 0.045f, WearScale = 2.6f, Seed = b.Random.Range(900) };
				StructureRandom random = b.Random;
				s.Block(new Vector3(0f, 0.55f, 0f), new Vector3(0.62f, 0.62f, 0.58f), 0.10f, new Vector3(0f, random.Between(-20f, 20f), 0f));
				s.Block(new Vector3(0.34f, 0.24f, 0.22f), new Vector3(0.48f, 0.42f, 0.44f), 0.08f, new Vector3(6f, 24f, -5f));
				s.Block(new Vector3(-0.38f, 0.18f, -0.10f), new Vector3(0.46f, 0.40f, 0.52f), 0.08f, new Vector3(-5f, 12f, 7f));
				s.Block(new Vector3(0f, 1.72f, 0f), new Vector3(2f, 0.52f, 2f), 0.01f, default, 0.03f, true);
				s.Make(b, Surface.Rock, 0.075f, 900, 360, 90);
				b.SolidBetween(-0.7f, 0f, -0.6f, 0.7f, PlinthHigh, 0.6f);
			});
			list.Add(MonumentsPart.PlinthLong, Facing.Any, "Pedestal Long", b => SquarePlinth(b, 0.68f, 1.42f, true)).Ruin = b => { SquarePlinth(b, 0.68f, 1.42f, true); Snapped.Above(b, 0.85f, 0.25f, 20f, 0.06f); };

			Carving(list, MonumentsPart.StatueLion, "Statue Lion Lying", 0.40f, 1.0f, 1.35f, b => LionOf(b, false, 14f, 1.0f));
			Carving(list, MonumentsPart.StatueLionSitting, "Statue Lion Sitting", 0.44f, 0.60f, 1.55f, b => LionOf(b, true, 0f, 1.05f));
			Carving(list, MonumentsPart.StatueGriffin, "Statue Griffin", 0.46f, 0.66f, 1.8f, b =>
			{
				var s = new Sculptor { Blend = 0.03f, Floor = 0f, Wear = 0.003f, Seed = 3 };
				s.At(default, default, 1.05f);
				Beasts.Lion(s, true, 0f, false, false, 1f);
				s.At(new Vector3(0f, 1.30f, 0.32f), default, 1.15f);
				Beasts.HawkHead(s);
				s.End();
				s.End();
				s.Make(b, Surface.Carved, 0.026f, 5000, 1500, 260);
				for (int k = -1; k <= 1; k += 2) Gear.Wing(b, new Vector3(k * 0.13f, 0.92f, -0.02f), k, 1.35f, 0.08f, -0.55f);
			});
			Carving(list, MonumentsPart.StatueDragon, "Statue Dragon", 0.62f, 0.85f, 2.7f, b => DragonOf(b, false));
			Carving(list, MonumentsPart.StatueDragon, "Statue Dragon Roaring", 0.62f, 0.85f, 2.7f, b => DragonOf(b, true));
			Carving(list, MonumentsPart.StatueHorse, "Statue Horse", 0.40f, 1.15f, 2.1f, b => HorseOf(b, false));
			Carving(list, MonumentsPart.StatueRider, "Statue Rider", 0.40f, 1.15f, 2.6f, b => HorseOf(b, true));
			Carving(list, MonumentsPart.StatueStag, "Statue Stag", 0.38f, 1.05f, 2.2f, b =>
			{
				var s = new Sculptor { Blend = 0.03f, Floor = 0f, Seed = 9 };
				Beasts.Horse(s, false, true);
				s.Make(b, Surface.Carved, 0.030f, 5200, 1500, 260);
				for (int k = -1; k <= 1; k += 2) Beasts.Antler(b, k, 1f);
			});
			Carving(list, MonumentsPart.StatueEnthroned, "Statue King Enthroned", 0.58f, 0.70f, 2.4f, b => Enthroned(b, false));
			Carving(list, MonumentsPart.StatueEnthroned, "Statue Queen Enthroned", 0.58f, 0.70f, 2.4f, b => Enthroned(b, true));
		}

		private static void Carving(List<BuiltinPiece> list, MonumentsPart part, string name, float half, float deep, float tall, Action<PieceBuilder> build)
		{
			void All(PieceBuilder b)
			{
				b.Use(Surface.Carved);
				b.Worn(-half, -0.09f, -deep, half, 0.015f, deep, 0.012f, 0.02f, 0, Faces.Bottom);
				build(b);
				b.Model.Solids.Clear();
				b.SolidBetween(-half * 0.8f, 0f, -deep * 0.8f, half * 0.8f, tall, deep * 0.8f);
			}
			list.Add(part, Facing.Any, name, All).Ruin = b =>
			{
				All(b);
				StructureRandom dice = Snapped.Dice(name);
				Snapped.Above(b, tall * dice.Between(0.56f, 0.76f), dice.Between(0.1f, 0.45f), dice.Between(0f, 360f), 0.05f);
			};
		}

		private static void SquarePlinth(PieceBuilder b, float x, float z, bool panels)
		{
			b.Use(Surface.Carved);
			// A little into what it stands on: worn corners draw in, and a big one would show the gap.
			b.Worn(-x, -0.04f, -z, x, 0.20f, z, 0.015f, 0.025f, 0, Faces.Bottom);
			b.Box(-x * 0.93f, 0.20f, -z * 0.96f, x * 0.93f, 0.29f, z * 0.96f, 0.035f, 0, Faces.Bottom, true);
			b.Box(-x * 0.83f, 0.28f, -z * 0.90f, x * 0.83f, 1.02f, z * 0.90f, 0.015f, 0, Faces.Bottom, true);
			b.Box(-x * 0.90f, 1.00f, -z * 0.94f, x * 0.90f, 1.07f, z * 0.94f, 0.025f, 0, Faces.None, true);
			b.Box(-x * 0.98f, 1.07f, -z * 0.98f, x * 0.98f, PlinthHigh, z * 0.98f, 0.022f, 0, Faces.None, true);
			if (panels && b.Middling)
			{
				for (int side = 0; side < 4; side++)
				{
					bool along = side % 2 == 1;
					float half = (along ? z * 0.90f : x * 0.83f) - 0.07f, out_ = along ? x * 0.83f : z * 0.90f;
					b.Push(Vector3.zero, new Vector3(0f, side * 90f, 0f));
					// A raised frame, and on the front what it says.
					b.Box(-half, 0.36f, out_ - 0.02f, half, 0.41f, out_ + 0.018f, 0.008f, 0, Faces.Back);
					b.Box(-half, 0.89f, out_ - 0.02f, half, 0.94f, out_ + 0.018f, 0.008f, 0, Faces.Back);
					for (int k = -1; k <= 1; k += 2) b.Box(k * half - (k > 0 ? 0.05f : 0f), 0.41f, out_ - 0.02f, k * half + (k > 0 ? 0f : 0.05f), 0.89f, out_ + 0.018f, 0.008f, 1, Faces.Back);
					if (side == 0 && b.Fine) Letters(b, half - 0.10f, 0.50f, 0.82f, out_);
					b.Pop();
				}
			}
			b.SolidBetween(-x, 0f, -z, x, PlinthHigh, z);
		}

		/// <summary>Lines of cut letters on a face at z: strokes nobody can read, but anybody takes for writing.</summary>
		internal static void Letters(PieceBuilder b, float half, float y0, float y1, float z, float tall = 0.055f)
		{
			StructureRandom random = b.Random;
			int rows = (int)Math.Max(1, Math.Round((y1 - y0) / (tall * 1.75f)));
			for (int row = 0; row < rows; row++)
			{
				float y = y1 - (row + 0.5f) * (y1 - y0) / rows - tall * 0.5f, x = -half + (row == rows - 1 ? half * 0.3f : random.Between(0f, 0.04f)), end = half - (row == rows - 1 ? half * 0.3f : random.Between(0f, 0.08f));
				while (x < end)
				{
					float w = tall * random.Between(0.45f, 0.75f), t = tall * 0.16f;
					int kind = random.Range(5);
					b.Box(x, y, z - 0.01f, x + t, y + tall, z + 0.007f, 0f, 1, Faces.Back);
					if (kind != 0) b.Box(x + t, y + (kind == 1 ? 0f : tall - t), z - 0.01f, x + w, y + (kind == 1 ? t : tall), z + 0.007f, 0f, 0, Faces.Back);
					if (kind == 2 || kind == 3) b.Box(x + w - t, y, z - 0.01f, x + w, y + tall - t, z + 0.007f, 0f, 1, Faces.Back);
					if (kind >= 3) b.Box(x + t, y + tall * 0.42f, z - 0.01f, x + w - t, y + tall * 0.42f + t, z + 0.007f, 0f, 0, Faces.Back);
					x += w + tall * (random.Chance(0.2f) ? 0.7f : 0.22f);
				}
			}
		}

		private static void RoundPlinth(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.66f, 0f), new Vector2(0.66f, 0.16f), new Vector2(0.64f, 0.18f), new Vector2(0.60f, 0.19f), new Vector2(0.61f, 0.23f), new Vector2(0.58f, 0.27f), new Vector2(0.53f, 0.29f), new Vector2(0.50f, 0.33f), new Vector2(0.49f, 0.98f), new Vector2(0.52f, 1.00f), new Vector2(0.55f, 1.04f), new Vector2(0.60f, 1.08f), new Vector2(0.62f, 1.10f), new Vector2(0.62f, PlinthHigh - 0.02f), new Vector2(0.60f, PlinthHigh), new Vector2(0f, PlinthHigh) }, 24, 0f, 360f, 32f);
			if (b.Middling)
			{
				// Swags of cloth from ring to ring round the drum.
				for (int i = 0; i < 6; i++)
				{
					StructureMath.SinCos(i * 60f, out float s0, out float c0);
					StructureMath.SinCos(i * 60f + 30f, out float s1, out float c1);
					StructureMath.SinCos(i * 60f + 60f, out float s2, out float c2);
					var from = new Vector3(s0 * 0.505f, 0.86f, c0 * 0.505f);
					var to = new Vector3(s2 * 0.505f, 0.86f, c2 * 0.505f);
					b.Tube(Smooth(new[] { from, new Vector3(s1 * 0.515f, 0.62f, c1 * 0.515f), to }, b.Fine ? 5 : 2), 0.034f, 6, null, false);
					b.Ball(from, new Vector3(0.042f, 0.042f, 0.042f), 7);
				}
			}
			b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, PlinthHigh, 0.55f);
		}

		private static void LionOf(PieceBuilder b, bool sits, float look, float size)
		{
			var s = new Sculptor { Blend = 0.03f, Floor = 0f, Wear = 0.003f, Seed = sits ? 2 : 1 };
			s.At(default, default, size);
			Beasts.Lion(s, sits, look);
			s.End();
			s.Make(b, Surface.Carved, 0.026f, 6200, 1700, 280);
		}

		private static void DragonOf(PieceBuilder b, bool roars)
		{
			var s = new Sculptor { Blend = 0.03f, Floor = 0f, Seed = roars ? 5 : 4 };
			Beasts.Dragon(s, roars);
			s.Make(b, Surface.Carved, 0.032f, 6400, 1900, 340);
			b.Use(Surface.Carved);
			for (int k = -1; k <= 1; k += 2) Beasts.DragonWing(b, new Vector3(k * 0.17f, 1.42f, -0.10f), k, 1.12f, roars ? 0.75f : 0.2f);
		}

		private static void HorseOf(PieceBuilder b, bool rider)
		{
			var s = new Sculptor { Blend = 0.03f, Floor = 0f, Seed = 6 };
			Beasts.Horse(s);
			if (rider)
			{
				// The cloth under the saddle, and the saddle's two bows.
				s.Field(new Vector3(0f, 1.25f, -0.05f), 0.7f, p =>
				{
					float body = (new Vector3(p.x / 0.292f, (p.y - 1.22f) / 0.317f, (p.z - 0.02f) / 0.66f).magnitude - 1f) * 0.29f;
					return Math.Max(body, Math.Max(Math.Abs(p.z + 0.05f) - 0.34f, 0.98f + 0.02f * (float)Math.Sin(p.z * 40f) - p.y));
				}, 0.004f);
				s.Curve(new[] { new Vector3(-0.17f, 1.44f, 0.20f), new Vector3(0f, 1.62f, 0.17f), new Vector3(0.17f, 1.44f, 0.20f) }, new[] { 0.030f, 0.035f, 0.030f }, 4, 0.02f);
				s.Curve(new[] { new Vector3(-0.19f, 1.44f, -0.28f), new Vector3(0f, 1.68f, -0.32f), new Vector3(0.19f, 1.44f, -0.28f) }, new[] { 0.030f, 0.040f, 0.030f }, 4, 0.02f);
			}
			s.Make(b, Surface.Carved, 0.029f, rider ? 4300 : 5600, rider ? 1300 : 1700, 240);
			// The post of rock a stone horse needs under its belly, or its legs would never carry it.
			b.Use(Surface.Carved);
			var stump = new Sculptor { Blend = 0.04f, Floor = 0f, Wear = 0.03f, Seed = 8 };
			stump.Bone(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 1.02f, 0.02f), 0.16f, 0.11f);
			stump.Egg(new Vector3(0.06f, 0.05f, -0.10f), new Vector3(0.24f, 0.18f, 0.30f));
			stump.Make(b, Surface.Carved, 0.045f, 260, 90, 24);
			if (!rider) return;
			var look = new StatueLook { Pose = StatuePose.SwordHigh, Seat = StatueSeat.Horse, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.5f, Robe = false, Armour = true, Cloak = false, Build = 1.05f, Seed = 25, Detail = 0.62f };
			var seat = new Vector3(0f, 0.66f, -0.06f);
			Statues.Person(b, Surface.Carved, look, seat, 0f, 1f);
			b.Use(Surface.Carved);
			Gear.Sword(b, Statues.Held(look, 1) + seat, new Vector3(-0.35f, 0.94f, 0f), new Vector3(0f, 0f, 1f), 0.85f, 1f);
			Vector3 hand = Statues.Held(look, -1) + seat;
			for (int k = -1; k <= 1; k += 2) b.Tube(Hang(new Vector3(k * 0.065f, 1.70f, 1.32f), hand, 0.10f, b.Fine ? 6 : 3), 0.012f, 5);
			b.Tube(new[] { new Vector3(-0.066f, 1.74f, 1.31f), new Vector3(0f, 1.80f, 1.37f), new Vector3(0.066f, 1.74f, 1.31f) }, 0.014f, 5);
		}

		private static void Enthroned(PieceBuilder b, bool woman)
		{
			var look = new StatueLook { Pose = woman ? StatuePose.Offering : StatuePose.Staff, Seat = StatueSeat.Throne, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = woman ? 0f : 0.8f, Woman = woman, Cloak = false, Mantle = true, Build = woman ? 1f : 1.05f, Seed = woman ? 27 : 26 };
			var seat = new Vector3(0f, -0.42f * 1.2f + 0.12f, 0f);
			Statues.Person(b, Surface.Carved, look, seat, 0f, 1.2f);
			b.Use(Surface.Carved);
			b.Box(-0.40f, 0f, 0.18f, 0.40f, 0.13f, 0.68f, 0.02f, 0, Faces.Bottom, true);
			b.Box(-0.42f, 0f, -0.42f, 0.42f, 0.56f, 0.20f, 0.02f, 1, Faces.Bottom, true);
			b.Box(-0.42f, 0.5f, -0.44f, 0.42f, 1.62f, -0.27f, 0.025f, 1, Faces.None, true);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(k * 0.46f - 0.07f, 0f, -0.46f, k * 0.46f + 0.07f, 1.72f, -0.25f, 0.025f, 1, Faces.Bottom, true);
				b.Ball(new Vector3(k * 0.46f, 1.80f, -0.355f), new Vector3(0.09f, 0.10f, 0.09f), 10);
				b.Box(k * 0.46f - 0.06f, 0f, 0.14f, k * 0.46f + 0.06f, 0.78f, 0.26f, 0.02f, 1, Faces.Bottom, true);
				b.Box(k * 0.46f - 0.075f, 0.78f, -0.28f, k * 0.46f + 0.075f, 0.86f, 0.30f, 0.025f, 2, Faces.None, true);
			}
			var crest = new List<Vector2> { new Vector2(-0.42f, 1.60f), new Vector2(0.42f, 1.60f), new Vector2(0.36f, 1.72f), new Vector2(0.18f, 1.80f), new Vector2(0f, 2.05f), new Vector2(-0.18f, 1.80f), new Vector2(-0.36f, 1.72f) };
			crest.Reverse();
			b.Push(new Vector3(0f, 0f, -0.35f));
			b.Extrude(crest, -0.06f, 0.06f, 0.015f, 1);
			b.Pop();
			if (!woman)
			{
				Vector3 hand = Statues.Held(look, 1) * 1.2f + seat;
				Gear.Staff(b, new Vector3(hand.x, 0.02f, hand.z), 1.95f, 1, 1.1f);
			}
		}
	}
}
