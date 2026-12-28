using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Carved people, about 2.3 m tall, their feet at the pivot on a thin slab of the same stone.</summary>
	internal static partial class MonumentsParts
	{
		private const float Life = 1.28f;

		private static void Persons(List<BuiltinPiece> list)
		{
			Statue(list, MonumentsPart.StatueWarrior, "Statue Warrior", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Shield, Hat = StatueHat.CrestedHelm, Robe = false, Armour = true, Cloak = true, Build = 1.08f, Seed = 11 };
				Person(b, stone, look);
				Vector3 hand = Statues.Held(look, 1) * Life;
				Gear.Spear(b, new Vector3(hand.x, 0.02f, hand.z), new Vector3(hand.x, 2.95f, hand.z), Life);
				Gear.RoundShield(b, Statues.Held(look, -1) * Life + new Vector3(-0.02f, -0.02f, 0.11f), new Vector3(0f, -12f, 0f), 0.42f);
			});
			Statue(list, MonumentsPart.StatueKnight, "Statue Knight", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Helm, Robe = false, Armour = true, Cloak = true, Build = 1.1f, Head = new Vector3(14f, 0f, 0f), Seed = 12 };
				Person(b, stone, look);
				Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * Life);
				Gear.Sword(b, new Vector3(0f, hands.y, hands.z), new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, 1f), hands.y - 0.03f, Life * 1.15f);
			});
			Statue(list, MonumentsPart.StatueWarrior, "Statue Warrior Sword High", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.SwordHigh, Hat = StatueHat.Horned, Hair = StatueHair.Long, Robe = false, Armour = true, Beard = 0.6f, Build = 1.12f, Seed = 13 };
				Person(b, stone, look);
				Gear.Sword(b, Statues.Held(look, 1) * Life, new Vector3(-0.35f, 0.94f, 0f), new Vector3(0f, 0f, 1f), 0.95f, Life * 1.1f);
				Gear.RoundShield(b, Statues.Held(look, -1) * Life + new Vector3(-0.03f, 0f, 0.10f), new Vector3(0f, -20f, 0f), 0.36f);
			}, 0.8f);
			Statue(list, MonumentsPart.StatueMage, "Statue Mage", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Staff, Hat = StatueHat.Pointed, Hair = StatueHair.Long, Beard = 1f, Cloak = true, WideSleeves = true, Seed = 14 };
				Person(b, stone, look);
				Vector3 hand = Statues.Held(look, 1) * Life;
				Gear.Staff(b, new Vector3(hand.x, 0.02f, hand.z), 2.35f, 0, Life);
			});
			Statue(list, MonumentsPart.StatueMage, "Statue Mage Hooded", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Staff, Hat = StatueHat.Hood, Beard = 0.35f, Mantle = true, WideSleeves = true, Head = new Vector3(14f, -8f, 0f), Seed = 15 };
				Person(b, stone, look);
				Vector3 hand = Statues.Held(look, 1) * Life;
				Gear.Staff(b, new Vector3(hand.x, 0.02f, hand.z), 2.25f, 2, Life);
			}, 0.8f);
			Statue(list, MonumentsPart.StatueKing, "Statue King", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.7f, Cloak = true, Mantle = true, Build = 1.06f, Seed = 16 };
				Person(b, stone, look);
				Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * Life);
				Gear.Sword(b, new Vector3(0f, hands.y, hands.z), new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, 1f), hands.y - 0.03f, Life * 1.1f);
			});
			Statue(list, MonumentsPart.StatueQueen, "Statue Queen", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Offering, Hat = StatueHat.Crown, Hair = StatueHair.Long, Woman = true, Cloak = true, Seed = 17 };
				Person(b, stone, look);
				b.Lathe((Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * Life) + new Vector3(0f, 0.00f, 0.03f), new[] { new Vector2(0.03f, 0f), new Vector2(0.09f, 0.02f), new Vector2(0.15f, 0.08f), new Vector2(0.155f, 0.10f), new Vector2(0.13f, 0.09f), new Vector2(0f, 0.065f) }, 14);
			});
			Statue(list, MonumentsPart.StatueGod, "Statue God", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Staff, Hat = StatueHat.Wreath, Hair = StatueHair.Short, Beard = 0.65f, Mantle = true, Bare = true, Build = 1.12f, Seed = 18 };
				Person(b, stone, look);
				Vector3 hand = Statues.Held(look, 1) * Life;
				Gear.Staff(b, new Vector3(hand.x, 0.02f, hand.z), 2.5f, 1, Life);
			});
			Statue(list, MonumentsPart.StatueGoddess, "Statue Goddess", (b, stone) => Person(b, stone, new StatueLook { Pose = StatuePose.Open, Hat = StatueHat.Sunburst, Hair = StatueHair.Long, Woman = true, Mantle = true, Seed = 19 }));
			Statue(list, MonumentsPart.StatueGoddess, "Statue Goddess Diadem", (b, stone) => Person(b, stone, new StatueLook { Pose = StatuePose.HandOnHip, Hat = StatueHat.Diadem, Hair = StatueHair.Bun, Woman = true, Seed = 20 }), 0.8f);
			Statue(list, MonumentsPart.StatueSaint, "Statue Saint", (b, stone) =>
			{
				var look = new StatueLook { Pose = StatuePose.Teaching, Hat = StatueHat.None, Hair = StatueHair.Short, Beard = 0.5f, Mantle = true, WideSleeves = true, Seed = 21 };
				Person(b, stone, look);
				Gear.Book(b, Statues.Held(look, -1) * Life + new Vector3(0.02f, 0.06f, 0.0f), 1.1f, false, 20f, 10f);
			});
			Statue(list, MonumentsPart.StatueSaint, "Statue Saint Praying", (b, stone) => Person(b, stone, new StatueLook { Pose = StatuePose.Praying, Hat = StatueHat.Hood, Woman = true, WideSleeves = true, Head = new Vector3(18f, 0f, 0f), Seed = 22 }), 0.8f);
			Statue(list, MonumentsPart.StatueMourner, "Statue Mourner", (b, stone) => Person(b, stone, new StatueLook { Pose = StatuePose.Weeping, Hat = StatueHat.Hood, Woman = true, WideSleeves = true, Head = new Vector3(32f, 0f, 0f), Seed = 23 }));
			void Guardian(PieceBuilder b, Surface stone, bool wings)
			{
				var look = new StatueLook { Pose = StatuePose.SwordDown, Hair = StatueHair.Long, Woman = true, Hat = StatueHat.Diadem, Head = new Vector3(16f, 0f, 0f), Seed = 24 };
				Person(b, stone, look);
				Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * Life);
				Gear.Sword(b, new Vector3(0f, hands.y, hands.z), new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, 1f), hands.y - 0.03f, Life * 1.1f);
				for (int k = -1; k <= 1 && wings; k += 2) Gear.Wing(b, new Vector3(k * 0.07f, 1.62f, -0.17f), k, 1.75f, 0.25f);
			}
			// The wings are the first to fall.
			Statue(list, MonumentsPart.StatueAngel, "Statue Winged Guardian", (b, stone) => Guardian(b, stone, true), 1f, (b, stone) => Guardian(b, stone, false));
		}

		private static void Person(PieceBuilder b, Surface stone, StatueLook look) => Statues.Person(b, stone, look, Vector3.zero, 0f, Life);

		private static void Statue(List<BuiltinPiece> list, MonumentsPart part, string name, Action<PieceBuilder, Surface> build, float weight = 1f, Action<PieceBuilder, Surface> worn = null)
		{
			list.Add(part, Facing.Any, name, b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.42f, -0.09f, -0.36f, 0.42f, 0.01f, 0.42f, 0.012f, 0.02f, 0, Faces.Bottom);
				build(b, Surface.Carved);
				b.Model.Solids.Clear();
				b.SolidBetween(-0.32f, 0f, -0.26f, 0.32f, 2.3f, 0.34f);
			}, weight).Ruin = b =>
			{
				// The head goes first, then what stands above the knees.
				b.Use(Surface.Carved);
				b.Worn(-0.42f, -0.09f, -0.36f, 0.42f, 0.01f, 0.42f, 0.012f, 0.02f, 0, Faces.Bottom);
				(worn ?? build)(b, Surface.Carved);
				b.Model.Solids.Clear();
				b.SolidBetween(-0.32f, 0f, -0.26f, 0.32f, 2.3f, 0.34f);
				StructureRandom dice = Snapped.Dice(name);
				Snapped.Above(b, dice.Chance(0.55f) ? 1.84f : dice.Between(0.7f, 1.35f), dice.Between(0.1f, 0.6f), dice.Between(0f, 360f), 0.05f);
			};
		}
	}
}
