using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Pyramids, sphinxes, colossi and what the ice holds; then fountains, poles and other things of a village green.</summary>
	internal static partial class MonumentsTypes
	{
		private static void GreatTypes(List<StructureType> list)
		{
			list.Add(new StructureType("monument.pyramid", "Pyramid", "A pyramid 18 m wide with the temple of the dead before it, a causeway and two obelisks.", Pyramid)
				.In("desert", "savanna", "jungle").InPlaceOf("Pyramid").Size(27f, 48f, 13f).Budget(90000, 14)
				.Choice("Faces", new[] { "Smooth casing", "Bare courses", "One side stripped" }, -1, "Whether the casing still lies on it.")
				.Tick("Temple", true, "The temple and the causeway before it.")
				.Tick("Obelisks", true, "Two obelisks before the temple."));
			list.Add(new StructureType("monument.step-pyramid", "Step pyramid", "Five tiers with a steep stair up the front to a shrine on the summit.", StepPyramid)
				.In("jungle", "desert", "savanna").InPlaceOf("StepPyramid").Size(27f, 36f, 21f).Budget(130000, 15).Walked()
				.Whole("Tiers", 3, 5, 0, "2.2 m each. 0 lets the seed choose.")
				.Choice("Summit", new[] { "Shrine", "Fire", "Open altar" }, -1, "What waits at the top.")
				.Tick("Fires", true, "Fire bowls beside the stair."));
			list.Add(new StructureType("monument.sphinx", "Sphinx", "A lion 16 m long with the head of a king or of a hawk, a stone between its paws.", b =>
			{
				b.Add(b.Choice("Head") == "King" ? MonumentsPart.SphinxKing : MonumentsPart.SphinxHawk, Vector3.zero);
				b.Add(MonumentsPart.StepSquare, V(0f, 0f, 5.6f), 0f, Facing.Any, V(0.75f, 1f, 0.9f));
				if (b.Tick("Stone")) b.Add(MonumentsPart.Stele, V(0f, 0.2f, 5.25f), 0f, Facing.Any, V(0.85f));
				b.Add(PieceRole.Brazier, V(-0.42f, 0.2f, 6.2f), 0f, Facing.Any, V(0.5f));
				b.Add(PieceRole.Brazier, V(0.42f, 0.2f, 6.2f), 0f, Facing.Any, V(0.5f));
			}).In("desert", "savanna").InPlaceOf("Sphinx").Size(8f, 17f, 10f).Budget(20000, 6)
				.Choice("Head", new[] { "King", "Hawk" }, -1, "Whose head it wears.").Tick("Stone", true, "An inscribed stone between the paws."));
			list.Add(new StructureType("monument.colossus", "Colossus", "A figure 9 m tall that is seen from far off: a knight who leans on a sword, or a king with a staff.", b =>
			{
				float y = Stage(b, Vector3.zero, 2.6f, 2 + b.Random.Range(3), 0.5f);
				b.Add(MonumentsPart.PlinthSquare, V(0f, y, 0f), 0f, Facing.Any, V(3.6f, 1.4f, 3.6f));
				b.Add(MonumentsPart.Colossus, V(0f, y + 1.68f, 0f));
			}).Size(10f, 10f, 17f).Budget(16000, 4));
			list.Add(new StructureType("monument.colossus-feet", "Feet of a colossus", "Two vast legs of stone without a trunk; the face lies near them, half sunk.", b =>
			{
				b.Add(MonumentsPart.PlinthSquare, V(0f, -0.35f, 0f), 0f, Facing.Any, V(4.2f, 1.1f, 4.2f));
				b.Add(MonumentsPart.ColossusFeet, V(0.1f, 0.96f, -0.3f));
				if (b.Tick("Head")) b.Add(MonumentsPart.GiantHead, V(b.Random.Between(-1f, 1f), -0.1f, 5.6f), b.Random.Between(-30f, 30f));
				for (int i = 0; i < 4; i++) b.Add(PieceRole.Rubble, StructureMath.Turn(V(0f, 0f, 3.6f), 100f + i * 50f + b.Random.Between(-12f, 12f)), i * 77f);
			}).Size(13f, 18f, 8f).Budget(16000, 6).Tick("Head", true, "The head lies before the feet."));
			list.Add(new StructureType("monument.giant-head", "Fallen giant head", "The head of a statue as big as a house, on its cheek in the ground.", b =>
			{
				b.Add(MonumentsPart.GiantHead, V(0f, b.Random.Between(-0.35f, 0.05f), 0f), 0f, Facing.Any, V(b.Number("Size")));
				for (int i = 0; i < 3; i++) b.Add(PieceRole.Rubble, StructureMath.Turn(V(0f, 0f, 2.8f * b.Number("Size")), 60f + i * 95f + b.Random.Between(-20f, 20f)), i * 66f);
			}).Size(11f, 11f, 6f).Budget(9000, 4).Number("Size", 0.7f, 1.4f, 0f, "How big. 0 lets the seed choose."));
			list.Add(new StructureType("monument.watchers", "Watchers", "Long-faced heads in a row that look out over the land.", b =>
			{
				int count = b.Whole("Heads");
				if (count > 1)
				{
					for (int i = 0; i < count; i++) b.Add(MonumentsPart.StepSquare, V((i - (count - 1) * 0.5f) * 2.6f, 0f, 0f), 0f, Facing.Any, V(1.3f, 1.6f, 1.0f));
				}
				for (int i = 0; i < count; i++) b.Add(MonumentsPart.GiantHeadTall, V((i - (count - 1) * 0.5f) * 2.6f, count > 1 ? 0.32f : 0f, 0f), b.Random.Between(-6f, 6f), Facing.Any, V(b.Random.Between(0.85f, 1.12f), b.Random.Between(0.82f, 1.15f), 1f));
			}).In("coast", "steppe", "volcanic").Size(16f, 4f, 7f).Budget(22000, 4).Whole("Heads", 1, 5, 0, "How many stand in the row."));
			list.Add(new StructureType("monument.frozen-soldier", "Frozen soldier", "Somebody in armour whom the ice took on their feet.", b =>
			{
				b.Add(MonumentsPart.FrozenSoldier, Vector3.zero, b.Random.Between(-20f, 20f));
				if (b.Chance(0.5f)) b.Add(TombsPart.DroppedArms, V(b.Random.Between(-0.8f, 0.8f), 0f, 1.1f), b.Random.Between(0f, 360f));
			}).In("ice").InPlaceOf("FrozenSoldier").Wears("ice").Size(4f, 4f, 4f).Budget(10000, 7));
			list.Add(new StructureType("monument.ice-dragon", "Dragon in the ice", "A dragon the glacier closed over while it struggled free.", b => b.Add(MonumentsPart.IceDragon, Vector3.zero, 0f, Facing.Any, V(b.Number("Size"))))
				.In("ice").InPlaceOf("IceEncasedDragon").Wears("ice").Size(20f, 16f, 12f).Budget(16000, 5).Number("Size", 0.8f, 1.25f, 0f, "1 is 12 m of ice. 0 lets the seed choose."));
		}

		private static void Pyramid(StructureBuild b)
		{
			string faces = b.Choice("Faces");
			int bare = faces == "One side stripped" ? 1 + b.Random.Range(3) : -1;
			for (int i = 0; i < 4; i++) b.Add(faces == "Bare courses" || i == bare ? MonumentsPart.PyramidSide : MonumentsPart.PyramidCasing, Vector3.zero, i * 90f);
			for (int i = 0; i < 4; i++) b.Add(MonumentsPart.StepSquare, StructureMath.Turn(V(0f, -0.02f, 9.2f), i * 90f), i * 90f, Facing.Any, V(9.9f, 1f, 0.7f));
			if (b.Tick("Temple"))
			{
				// Low and flat, two columns in its porch, a door that is only a shadow: the way in was walled up.
				using (b.At(V(0f, 0f, 12.6f)))
				{
					b.Room(V(0f, 0f, 0f), 4, 3, "#D##", "#s#", null, "#s#", b.Ground, true);
					b.FlatRoof(V(0f, 0.4f + 3.2f, 0f), 4, 3);
					b.Steps(V(-1f, 0f, 3.2f + 0.6f + 0.6f), 0f, 0.4f, 1.8f);
				}
				for (int i = 0; i < 8; i++)
				{
					b.Add(MonumentsPart.StepSquare, V(-1f, -0.02f, 18.2f + i * 2f), 0f, Facing.Any, V(1.5f, 0.6f, 1f));
					if (i % 2 == 1) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.ParapetPost, V(-1f + k * 1.75f, 0f, 18.2f + i * 2f), 0f, Facing.Any, V(0.9f, 0.7f, 0.9f));
				}
			}
			if (b.Tick("Obelisks")) for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.Obelisk, V(-1f + k * 3.6f, 0f, 18.6f), 0f, Facing.Any, V(0.72f));
		}

		private static void StepPyramid(StructureBuild b)
		{
			int tiers = b.Whole("Tiers");
			const float high = MonumentsParts.TierHigh, in_ = 1.4f;
			// The summit is 6 m wide whatever the number of tiers.
			float half = 3f + in_ * (tiers - 1), stairs = 3f;
			for (int t = 0; t < tiers; t++)
			{
				float h = half - in_ * t, y = t * high;
				b.Storey = t;
				using (b.At(V(0f, y, 0f)))
				{
					for (int side = 0; side < 4; side++)
					{
						Vector3 a = StructureMath.Turn(V(-h + 0.6f, 0f, h), side * 90f), c = StructureMath.Turn(V(h - 0.6f, 0f, h), side * 90f);
						b.Run(MonumentsPart.TierWall, a, c, 2f);
						b.Add(MonumentsPart.TierCorner, StructureMath.Turn(V(h, 0f, h), side * 90f), side * 90f);
					}
					// The terrace: slabs along the four sides, the middle only on the summit.
					float slab = t == tiers - 1 ? h - 0.25f : 0f;
					if (slab > 0f) b.Add(MonumentsPart.StepSquare, V(0f, high - 0.195f, 0f), 0f, Facing.Any, V(slab, 1f, slab));
					else for (int side = 0; side < 4; side++) b.Add(MonumentsPart.StepSquare, StructureMath.Turn(V(side % 2 == 0 ? 0f : 0f, high - 0.195f - 0.002f * (side % 2), h - 1.15f), side * 90f), side * 90f, Facing.Any, V(h - 0.25f, 1f, 0.90f));
				}
			}
			b.Storey = 0;
			float top = tiers * high, run = StructureBuild.StairRun(top);
			// The stair climbs straight over the tiers; the terraces run into its cheeks.
			float edge = half - in_ * (tiers - 1) - 0.18f, foot = edge + run;
			b.Steps(V(0f, 0f, foot), 0f, top, stairs);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int t = 0; t < tiers; t++)
				{
					float z = foot - (t + 0.5f) * high * 1.5f, y = t * high;
					// Blocks that step up beside the stair and carry fires.
					b.Add(PieceRole.StairFill, V(k * (stairs * 0.5f + 0.36f), y + high * 0.98f, z + high * 0.75f), 0f, Facing.Any, V(0.34f, (y + high * 0.98f) / 0.8f, high * 1.5f / 1.2f));
					b.Add(MonumentsPart.StepSquare, V(k * (stairs * 0.5f + 0.36f), y + high * 0.98f - 0.12f, z), 0f, Facing.Any, V(0.38f, 0.7f, high * 0.75f + 0.04f));
					if (b.Tick("Fires") && t < tiers - 1) b.Add(PieceRole.Brazier, V(k * (stairs * 0.5f + 0.36f), y + high * 0.98f + 0.02f, z + 0.4f), 0f, Facing.Any, V(0.6f));
				}
			}
			switch (b.Choice("Summit"))
			{
				case "Shrine":
					using (b.At(V(0f, top, -0.6f)))
					{
						b.Room(Vector3.zero, 2, 2, "#D", "##", "##", "##", b.Ground, false, false);
						b.FlatRoof(V(0f, 3.2f, 0f), 2, 2);
						b.Add(SacredPart.AltarStone, V(0f, 0f, -1.2f), 0f, Facing.Any, V(0.8f));
					}
					b.Goal("the shrine", V(1f, top, 0.2f));
					break;
				case "Fire":
					b.Add(MonumentsPart.StepSquare, V(0f, top, -0.4f), 0f, Facing.Any, V(1.0f, 1.8f, 1.0f));
					b.Add(MonumentsPart.BeaconBasket, V(0f, top + 0.36f, -0.4f));
					break;
				default:
					b.Add(MonumentsPart.StepSquare, V(0f, top, -0.8f), 0f, Facing.Any, V(1.6f, 1f, 1.0f));
					b.Add(SacredPart.AltarStone, V(0f, top + 0.2f, -0.8f));
					for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.Stele, V(k * 2.0f, top, -1.9f), 0f, Facing.Any, V(0.75f));
					break;
			}
			b.Goal("the summit", V(0f, top, edge - 0.5f));
			b.Street(V(0f, 0f, foot + 1.5f));
		}

		// ── The village green ──

		private static void Greens(List<StructureType> list)
		{
			list.Add(new StructureType("monument.fountain", "Tiered fountain", "A basin to sit on and bowls one above another that spill into each other.", Fountain)
				.Size(8f, 8f, 7f).Budget(16000, 6)
				.Whole("Bowls", 1, 3, 0, "Bowls one above another. 0 lets the seed choose.")
				.Choice("On top", new[] { "Water jet", "Goddess", "Griffin" }, -1, "What crowns it.")
				.Tick("Step", true, "A round step about the basin."));
			list.Add(new StructureType("monument.fountain-statue", "Statue fountain", "A great figure amid the water, jets round its feet.", StatueFountain)
				.Size(9f, 9f, 8f).Budget(24000, 6)
				.Choice("Who", new[] { "God", "Goddess", "Dragon", "Horse", "Warrior" }, -1, "Who stands in the water.")
				.Whole("Jets", 0, 6, 4, "Jets round the pedestal."));
			list.Add(new StructureType("monument.fountain-wall", "Wall fountain", "A lion's mask in a carved slab that fills a trough: the drinking place of a street.", b =>
			{
				b.Add(MonumentsPart.FountainWall, V(0f, 0f, -0.4f));
				b.Cells(PieceRole.PathStone, 0f, 1.4f, 2, 1, 0f);
				if (b.Chance(0.6f)) b.Add(PieceRole.Bench, V(1.75f, 0f, -0.2f), b.Random.Between(-4f, 4f), Facing.Any, V(0.8f, 1f, 1f));
			}).Size(6f, 5f, 3f).Budget(6000, 9));
			list.Add(new StructureType("monument.sundial", "Sundial", "A brass dial on a stone baluster.", b =>
			{
				float y = Stage(b, Vector3.zero, 0.62f, b.Whole("Steps"), 0.4f, b.Chance(0.5f));
				b.Add(MonumentsPart.Sundial, V(0f, y, 0f), 0f, Facing.Any, V(b.Random.Between(0.95f, 1.12f)));
			}).Size(4f, 4f, 3f).Budget(3500, 4).Whole("Steps", 1, 3, 0, "Steps round it."));
			list.Add(new StructureType("monument.maypole", "Maypole", "A painted pole on a mound of turf, wreaths and ribbons on it.", b =>
			{
				b.Add(MonumentsPart.TurfRing, Vector3.zero);
				b.Add(MonumentsPart.MaypolePole, V(0f, 0.05f, 0f));
				// Ribbons do not outlast the first winter.
				int ribbons = b.Spec.Decay > 0.3f ? 0 : b.Whole("Ribbons");
				for (int i = 0; i < ribbons; i++)
				{
					float a = 360f * i / ribbons + 12f;
					b.Swaying(MonumentsPart.MaypoleRibbon, StructureMath.Turn(V(0f, 7.52f, 0.74f), a), a, 1.2f, V(0f, 0f, 1f), 0.18f);
				}
			}).InPlaceOf("Maypole").Size(9f, 9f, 10f).Budget(7000, 9).Whole("Ribbons", 4, 10, 8, "Ribbons pegged out round it."));
			list.Add(new StructureType("monument.banner-pole", "Banner pole", "A pole with a long banner that carries a sun.", b =>
			{
				int poles = b.Whole("Poles");
				for (int i = 0; i < poles; i++)
				{
					var at = V((i - (poles - 1) * 0.5f) * 2.2f, 0f, 0f);
					b.Add(MonumentsPart.BannerPole, at);
					b.Swaying(MonumentsPart.LongBanner, at + V(0f, 5.88f, 0.08f), 0f, 3f, V(1f, 0f, 0f), 0.22f);
				}
			}).InPlaceOf("BannerPole").Size(9f, 2f, 8f).Budget(9000, 9).Whole("Poles", 1, 4, 1, "Poles in a row."));
			list.Add(new StructureType("monument.crescent-standard", "Crescent standard", "A tall pole with a shining crescent and tassels of horsehair.", b => b.Add(MonumentsPart.CrescentPole, Vector3.zero, b.Random.Between(-15f, 15f), Facing.Any, V(1f, b.Number("Height") / 8.2f, 1f)))
				.In("steppe", "desert").InPlaceOf("CrescentStandard").Size(2f, 2f, 10f).Budget(3000, 7).Number("Height", 6.5f, 9.5f, 0f, "Metres. 0 lets the seed choose."));
			list.Add(new StructureType("monument.totem", "Totem pole", "Faces one above another in one great trunk, painted, a bird with open wings on top.", Totem)
				.In("forest", "cold", "coast").Size(5f, 3f, 9f).Budget(18000, 5)
				.Whole("Faces", 1, 5, 0, "Faces one above another. 0 lets the seed choose.")
				.Tick("Bird", true, "A bird with open wings on top."));
			list.Add(new StructureType("monument.beacon", "Fire beacon", "A basket of burning wood on a stack of stone, seen from the next hill.", Beacon)
				.InPlaceOf("Beacon").Size(8f, 9f, 8f).Budget(24000, 9).Walked()
				.Whole("Height", 0, 3, -1, "Steps of 0.8 m the fire stands up on."));
			list.Add(new StructureType("monument.kola-spike", "Soapstone lamp", "A soapstone cup of burning fat that hangs on an iron spike stuck in the ground.", b => b.Add(MonumentsPart.KolaSpike, Vector3.zero, b.Random.Range(8) * 45f, Facing.Any, V(b.Random.Between(0.9f, 1.15f))))
				.In("cold", "ice").InPlaceOf("KolaSpike").Size(2f, 2f, 2f).Budget(1500, 3));
		}

		private static void Fountain(StructureBuild b)
		{
			float y = b.Tick("Step") ? Stage(b, Vector3.zero, 3.05f, 1, 0.4f, true) : 0f;
			b.Add(MonumentsPart.FountainBasin, V(0f, y, 0f));
			int bowls = b.Whole("Bowls");
			float top = y + 0.05f, size = bowls == 1 ? 1.25f : 1.45f;
			for (int i = 0; i < bowls; i++)
			{
				b.Add(MonumentsPart.FountainBowl, V(0f, top, 0f), i * 22.5f, Facing.Any, V(size));
				top += 1.10f * size;
				size *= 0.62f;
			}
			switch (b.Choice("On top"))
			{
				case "Goddess": b.Add(MonumentsPart.StatueGoddess, V(0f, top + 0.05f, 0f), 0f, Facing.Any, V(0.55f)); break;
				case "Griffin": b.Add(MonumentsPart.StatueGriffin, V(0f, top + 0.05f, 0f), 0f, Facing.Any, V(0.55f)); break;
				default: b.Add(MonumentsPart.FountainJet, V(0f, top, 0f), 0f, Facing.Any, V(bowls == 1 ? 1f : 0.55f + 0.15f * (3 - bowls))); break;
			}
		}

		private static void StatueFountain(StructureBuild b)
		{
			float y = Stage(b, Vector3.zero, 3.1f, 2, 0.4f, true);
			b.Add(MonumentsPart.FountainBasin, V(0f, y, 0f), 0f, Facing.Any, V(1.12f, 1.1f, 1.12f));
			string who = b.Choice("Who");
			bool long_ = who == "Horse";
			b.Add(long_ ? MonumentsPart.PlinthLong : who == "Dragon" ? MonumentsPart.PlinthRough : MonumentsPart.PlinthRound, V(0f, y + 0.1f, 0f), 0f, Facing.Any, V(who == "Dragon" ? 1.35f : 1.1f));
			float top = y + 0.1f + MonumentsParts.PlinthHigh * (who == "Dragon" ? 1.35f : 1.1f) + 0.07f;
			b.Add(who == "God" ? MonumentsPart.StatueGod : who == "Goddess" ? MonumentsPart.StatueGoddess : who == "Dragon" ? MonumentsPart.StatueDragon : who == "Horse" ? MonumentsPart.StatueHorse : MonumentsPart.StatueWarrior, V(0f, top, 0f), 0f, Facing.Any, V(1.1f));
			int jets = b.Whole("Jets");
			for (int i = 0; i < jets; i++) b.Add(MonumentsPart.FountainJet, StructureMath.Turn(V(0f, y + 0.44f, 1.75f), 360f * (i + 0.5f) / jets), i * 40f, Facing.Any, V(0.42f, 0.8f, 0.42f));
		}

		private static void Totem(StructureBuild b)
		{
			int faces = b.Whole("Faces");
			b.Add(PieceRole.Rubble, V(0f, -0.05f, 0f), b.Random.Range(4) * 90f, Facing.Any, V(0.8f, 0.5f, 0.8f));
			float size = 1.25f;
			for (int i = 0; i < faces; i++)
			{
				b.Storey = i;
				b.Add(MonumentsPart.TotemFace, V(0f, i * MonumentsParts.TotemHigh * size, 0f), 0f, Facing.Any, V(size));
			}
			if (b.Tick("Bird")) b.Add(MonumentsPart.TotemTop, V(0f, faces * MonumentsParts.TotemHigh * size, 0f), 0f, Facing.Any, V(size));
		}

		private static void Beacon(StructureBuild b)
		{
			int rise = b.Whole("Height");
			float y = rise * 0.8f;
			if (rise > 0)
			{
				b.Add(PieceRole.StairFill, V(0f, y - 0.2f, 1.5f), 0f, Facing.Any, V(1.5f, (y - 0.2f) / 0.8f, 2.5f));
				Vector3 top = b.Steps(V(0f, 0f, 1.45f + StructureBuild.StairRun(y)), 0f, y, 1.4f);
				b.Add(MonumentsPart.StepSquare, V(0f, y - 0.2f, 0f), 0f, Facing.Any, V(1.6f, 1f, 1.6f));
				b.Goal("the fire", V(0f, y, 1.1f));
			}
			else
			{
				b.Add(MonumentsPart.StepSquare, Vector3.zero, 0f, Facing.Any, V(1.6f, 1f, 1.6f));
				y = 0.2f;
				b.Goal("the fire", V(0f, y, 1.2f));
			}
			b.Add(MonumentsPart.BeaconBasket, V(0f, y, -0.35f), b.Random.Range(6) * 60f);
			b.Add(PieceRole.Timbers, V(2.6f, 0f, -0.3f), 90f);
		}
	}
}
