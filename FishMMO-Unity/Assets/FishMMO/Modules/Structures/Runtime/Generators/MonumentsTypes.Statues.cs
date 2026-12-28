using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Everybody who stands on a pedestal.</summary>
	internal static partial class MonumentsTypes
	{
		private static void StatueTypes(List<StructureType> list)
		{
			void Person(string id, string name, string text, string[] who, MonumentsPart[] parts, params string[] old)
			{
				StructureType type = new StructureType("monument.statue-" + id, name, text, b => Standing(b, parts[who.Length > 1 ? b.Whole("Who") : 0])).InPlaceOf(old).Size(6f, 6f, 8f).Budget(12000, 5);
				if (who.Length > 1) type.Choice("Who", who, -1, "Who is shown.");
				list.Add(type.Choice("Pedestal", new[] { "Square", "Round", "Rock", "Low step" }, -1, "What they stand on.").Whole("Steps", 0, 3, -1, "Steps round the pedestal.").Number("Size", 0.9f, 1.6f, 0f, "1 is a figure 2.3 m tall. 0 lets the seed choose."));
			}
			Person("warrior", "Statue of a warrior", "A warrior or a knight in stone, armed, on a pedestal.", new[] { "Warrior", "Knight" }, new[] { MonumentsPart.StatueWarrior, MonumentsPart.StatueKnight }, "Statue");
			Person("mage", "Statue of a mage", "A mage with staff and robe.", new[] { "Mage" }, new[] { MonumentsPart.StatueMage });
			Person("ruler", "Statue of a ruler", "A crowned king or queen.", new[] { "King", "Queen" }, new[] { MonumentsPart.StatueKing, MonumentsPart.StatueQueen });
			Person("god", "Statue of a god", "One of the gods, robed, with a sign of the sun.", new[] { "God", "Goddess" }, new[] { MonumentsPart.StatueGod, MonumentsPart.StatueGoddess });
			Person("saint", "Statue of a teacher", "A holy person who teaches or prays.", new[] { "Teacher" }, new[] { MonumentsPart.StatueSaint });
			Person("mourner", "Weeping statue", "A hooded figure that hides its face in its hands.", new[] { "Mourner" }, new[] { MonumentsPart.StatueMourner });
			Person("guardian", "Winged guardian", "A winged figure that leans on a sword.", new[] { "Guardian" }, new[] { MonumentsPart.StatueAngel });

			void Beast(string id, string name, string text, MonumentsPart part, float size, float wide, float deep, float tall, bool long_)
			{
				list.Add(new StructureType("monument.statue-" + id, name, text, b => Carved(b, part, long_)).Size(wide, deep, tall).Budget(13000, 5)
					.Whole("Steps", 0, 3, -1, "Steps round the pedestal.")
					.Tick("Pedestal", true, "A high pedestal, or a low step on the ground.")
					.Number("Size", size * 0.8f, size * 1.4f, 0f, "How big. 0 lets the seed choose."));
			}
			Beast("rider", "Rider", "A crowned rider on a pacing horse, the sword raised.", MonumentsPart.StatueRider, 1.1f, 7f, 9f, 8f, true);
			Beast("horse", "Statue of a horse", "A horse with one foreleg raised.", MonumentsPart.StatueHorse, 1f, 7f, 9f, 6f, true);
			Beast("stag", "Statue of a stag", "A stag with a great head of antlers.", MonumentsPart.StatueStag, 1f, 7f, 9f, 7f, true);
			Beast("lion", "Lying lion", "A lion that lies with its paws before it, to guard a stair or a gate.", MonumentsPart.StatueLion, 1.2f, 7f, 9f, 5f, true);
			Beast("lion-sitting", "Sitting lion", "A lion that sits and looks out over the square.", MonumentsPart.StatueLionSitting, 1.2f, 6f, 6f, 6f, false);
			Beast("griffin", "Griffin", "Half lion, half hawk, its wings up.", MonumentsPart.StatueGriffin, 1.2f, 7f, 6f, 6f, false);
			Beast("dragon", "Stone dragon", "A dragon on its haunches, wings half open.", MonumentsPart.StatueDragon, 1f, 9f, 7f, 7f, false);
			Beast("enthroned", "Enthroned ruler", "A king or a queen in stone who sits on a throne.", MonumentsPart.StatueEnthroned, 1.2f, 6f, 6f, 6.5f, false);

			list.Add(new StructureType("monument.plinth", "Empty pedestal", "A pedestal whose statue is gone, or never came.", b =>
			{
				float y = Stage(b, Vector3.zero, 0.85f, b.Whole("Steps"), 0.35f), size = b.Random.Between(0.95f, 1.3f);
				b.Add(b.Choice("Form") == "Round" ? MonumentsPart.PlinthRound : MonumentsPart.PlinthSquare, V(0f, y, 0f), 0f, Facing.Any, V(size, 1f, size));
				if (b.Chance(0.35f)) b.Add(TombsPart.Offerings, V(0.15f, y - 0.2f, 0.85f + 0.18f), 10f);
			}).InPlaceOf("StatuePlinth").Size(4f, 4f, 3f).Budget(5000, 5).Choice("Form", new[] { "Square", "Round" }, -1, "Its form.").Whole("Steps", 1, 3, 0, "Steps round it."));
			list.Add(new StructureType("monument.bust", "Bust", "Head and shoulders of somebody remembered, on a slender pillar.", b =>
			{
				b.Add(MonumentsPart.StepSquare, Vector3.zero, 0f, Facing.Any, V(0.45f, 0.75f, 0.45f));
				float tall = b.Random.Between(0.95f, 1.15f);
				b.Add(b.Chance(0.5f) ? MonumentsPart.PlinthRound : MonumentsPart.PlinthSquare, V(0f, 0.15f, 0f), 0f, Facing.Any, V(0.52f, tall, 0.52f));
				b.Add(MonumentsPart.Bust, V(0f, 0.15f + 1.2f * tall, 0f));
			}).Size(2f, 2f, 3f).Budget(9500, 4));
			list.Add(new StructureType("monument.statue-avenue", "Avenue of statues", "Two rows of statues that watch whoever walks between them.", Avenue)
				.Size(12f, 45f, 7f).Budget(200000, 6).Walked()
				.Whole("Pairs", 3, 6, 0, "Statues on each side.")
				.Choice("Who", new[] { "Warriors", "Rulers", "Lions", "Gods", "Knights and mages" }, -1, "Who stands there.")
				.Tick("Fires", true, "Fire bowls between them."));
		}

		private static float PedestalFor(StructureBuild b, string pedestal, float size, float y)
		{
			switch (pedestal)
			{
				case "Round": b.Add(MonumentsPart.PlinthRound, V(0f, y, 0f), 0f, Facing.Any, V(size * 1.08f, size, size * 1.08f)); return y + MonumentsParts.PlinthHigh * size;
				case "Rock": b.Add(MonumentsPart.PlinthRough, V(0f, y, 0f), 0f, Facing.Any, V(size)); return y + MonumentsParts.PlinthHigh * size;
				case "Low step": b.Add(MonumentsPart.StepSquare, V(0f, y, 0f), 0f, Facing.Any, V(0.62f * size, 1.4f, 0.62f * size)); return y + 0.28f;
				default: b.Add(MonumentsPart.PlinthSquare, V(0f, y, 0f), 0f, Facing.Any, V(size)); return y + MonumentsParts.PlinthHigh * size;
			}
		}

		private static void Standing(StructureBuild b, MonumentsPart who)
		{
			float size = b.Number("Size"), y = Stage(b, Vector3.zero, 0.85f * size, b.Whole("Steps"), 0.35f);
			b.Add(who, V(0f, PedestalFor(b, b.Choice("Pedestal"), size, y) + 0.07f * size, 0f), 0f, Facing.Any, V(size));
			if (b.Whole("Steps") > 0 && b.Chance(0.3f)) b.Add(TombsPart.Offerings, V(b.Random.Between(-0.4f, 0.4f), y - 0.2f, 0.85f * size + 0.18f), 0f, Facing.Any, V(0.9f));
		}

		private static void Carved(StructureBuild b, MonumentsPart what, bool long_)
		{
			float size = b.Number("Size"), deep = long_ ? 1.42f : 0.85f;
			int steps = b.Whole("Steps");
			for (int i = 0; i < steps; i++)
			{
				float more = 0.35f * (steps - 1 - i);
				b.Add(MonumentsPart.StepSquare, V(0f, i * 0.2f, 0f), 0f, Facing.Any, V(0.95f * size + more, 1f, (deep + 0.2f) * size + more));
			}
			float y = steps * 0.2f;
			if (b.Tick("Pedestal"))
			{
				b.Add(long_ ? MonumentsPart.PlinthLong : MonumentsPart.PlinthSquare, V(0f, y, 0f), 0f, Facing.Any, long_ ? V(size) : V(size * 1.35f, size, size * 1.45f));
				y += MonumentsParts.PlinthHigh * size;
			}
			else
			{
				b.Add(MonumentsPart.StepSquare, V(0f, y, 0f), 0f, Facing.Any, V(0.72f * size, 1.3f, deep * 0.95f * size));
				y += 0.26f;
			}
			b.Add(what, V(0f, y + 0.07f * size, 0f), 0f, Facing.Any, V(size));
		}

		private static void Avenue(StructureBuild b)
		{
			int pairs = b.Whole("Pairs");
			float apart = 5.2f, z0 = (pairs - 1) * apart * 0.5f;
			string who = b.Choice("Who");
			b.Cells(PieceRole.PathStone, 0f, 0f, 2, (int)Math.Ceiling(((pairs - 1) * apart + 4f) / 2f), 0f);
			for (int i = 0; i < pairs; i++)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					MonumentsPart part = who == "Warriors" ? MonumentsPart.StatueWarrior : who == "Rulers" ? (k < 0 ? MonumentsPart.StatueKing : MonumentsPart.StatueQueen) : who == "Lions" ? MonumentsPart.StatueLionSitting : who == "Gods" ? (k < 0 ? MonumentsPart.StatueGod : MonumentsPart.StatueGoddess) : i % 2 == 0 ? MonumentsPart.StatueKnight : MonumentsPart.StatueMage;
					var at = V(k * 3.5f, 0f, z0 - i * apart);
					b.Add(MonumentsPart.StepSquare, at, 0f, Facing.Any, V(1.0f, 1f, 1.0f));
					b.Add(MonumentsPart.PlinthSquare, at + V(0f, 0.2f, 0f), -k * 90f, Facing.Any, V(1.15f, 0.9f, 1.15f));
					b.Add(part, at + V(0f, 0.2f + 1.08f + 0.07f, 0f), -k * 90f, Facing.Any, V(1.15f));
					if (b.Tick("Fires") && i < pairs - 1) b.Add(PieceRole.Brazier, at + V(-k * 0.6f, 0f, -apart * 0.5f));
				}
			}
			b.Goal("the end of the avenue", V(0f, 0.1f, -z0 - 1f));
		}
	}
}
