using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Gates to elsewhere. Each leaves the game's portal effect room to stand in: 3 m wide, 4 high, 1.5 deep, on the ground or on
	/// the gate's own platform, in the middle of the lot and looking along z.
	/// </summary>
	internal static class PortalsTypes
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<StructureType> list)
		{
			list.Add(new StructureType("portal.arch", "Rune arch", "An arch of dressed stones, a sign burning on every one of them.", b =>
				{
					float y = Low(b);
					b.Add(b.Whole("Head") == 0 ? PortalsPart.RuneArch : PortalsPart.RuneArchPointed, V(0f, y, 0f));
					b.Add(PortalsPart.RuneSlab, V(0f, y, 0f));
					Company(b, y, 3.3f, 1.5f);
					Through(b, y, 4.5f, b.Whole("Steps") == 0 ? 2.4f : 4.5f);
				}).InPlaceOf("PortalArch").Size(12.5f, 11f, 8.5f).Budget(34000, 9).Walked()
				.Choice("Head", new[] { "Round", "Pointed" }, -1, "The arch's form.")
				.Whole("Steps", 0, 3, -1, "Steps all round under it. −1 lets the seed choose.")
				.Choice("Beside it", new[] { "Nothing", "Braziers", "Rune stones", "Guardians" }, -1, "What stands to both sides."));
			list.Add(new StructureType("portal.ring", "Standing ring", "A ring of stone as high as a house on a stepped platform; the light fills it from edge to edge.", b =>
				{
					RingStage(b);
					b.Add(PortalsPart.StoneRing, Vector3.zero);
					b.Add(PortalsPart.RingCradle, V(0f, PortalsParts.RingFloor, 0f));
					if (b.Tick("Dial")) b.Add(PortalsPart.DialStone, V(2.9f, 0f, 5.6f), 205f);
					for (int k = -1; k <= 1 && b.Chance(0.6f); k += 2) b.Add(PieceRole.Brazier, V(k * 4.9f, 0.4f, 3.5f));
					Through(b, PortalsParts.RingFloor, 5.4f);
				}).InPlaceOf("PortalRing").Size(14f, 13f, 7f).Budget(60000, 13).Walked()
				.Tick("Dial", true, "The stone where the way is set."));
			list.Add(new StructureType("portal.gate-of-worlds", "Gate of worlds", "The old travellers' great gate: the ring on a paved court, spires that feed it, watchers to both sides and a stair for processions.", GateOfWorlds)
				.Size(27f, 26f, 11f).Budget(190000, 14).Walked()
				.Choice("Watchers", new[] { "Mages", "Winged guardians", "Dragons" }, -1, "Who stands beside the ring.")
				.Whole("Spires", 2, 6, 0, "Spires round the court. 0 lets the seed choose."));
			list.Add(new StructureType("portal.waygate", "Waygate", "Two horns of rock that lean together over a road, signs on their inner sides. Travellers leave small things here.", b =>
				{
					b.Add(PortalsPart.HornGate, Vector3.zero);
					for (int z = -2; z <= 2; z++) for (int x = 0; x < 2; x++) if (b.Random.Chance(0.88f)) b.Add(PieceRole.PathStone, V(x * 1.05f - 0.52f, 0f, z * 1.05f), 90f * b.Random.Range(4));
					if (b.Tick("Gifts")) SacredTypes.Gifts(b, V(2.7f, 0f, 1.9f), 0.8f, 3);
					if (b.Chance(0.5f)) b.Add(TombsPart.CairnHeap, V(-3.1f, 0f, 1.7f), 0f, Facing.Any, V(0.55f));
					Through(b, 0f, 2.6f);
				}).Size(9f, 7f, 6f).Budget(14000, 10).Walked()
				.Tick("Gifts", true, "Small things left by travellers."));
			list.Add(new StructureType("portal.temple-gate", "Pylon gate", "Two leaning towers of stone and the winged sun over the way between them.", b =>
				{
					b.Add(PortalsPart.PylonGate, Vector3.zero);
					b.Add(PortalsPart.RuneSlab, Vector3.zero, 0f, Facing.Any, V(1.02f, 1f, 1.5f));
					string beside = b.Choice("Before it");
					for (int k = -1; k <= 1; k += 2)
					{
						if (beside == "Lions") b.Add(MonumentsPart.StatueLion, V(k * 2.5f, 0f, 3.0f), 0f, Facing.Any, V(1f));
						else if (beside == "Needles") b.Nest("monument.obelisk", V(k * 2.9f, 0f, 3.6f), 0f, 0.8f, s => s.With("Height", 6f), false);
						else if (beside == "Fire") b.Add(PieceRole.Brazier, V(k * 2.4f, 0f, 2.4f), 0f, Facing.Any, V(1.3f));
					}
					for (int z = 0; z < 4; z++) b.Add(MonumentsPart.StepSquare, V(0f, -0.14f, 1.4f + z * 1.36f), z * 90f, Facing.Any, V(0.66f, 1f, 0.66f));
					Through(b, 0.06f, 6.4f, 3.4f);
				}).In("desert", "savanna", "jungle").Size(9f, 13f, 8f).Budget(40000, 8).Walked()
				.Choice("Before it", new[] { "Nothing", "Lions", "Needles", "Fire" }, -1, "What lines the way in."));
			list.Add(new StructureType("portal.living-gate", "Living gate", "Two trees led together long ago until they grew into one. The way opens under their leaves.", b =>
				{
					b.Add(PortalsPart.LivingArch, Vector3.zero, b.Random.Chance(0.5f) ? 180f : 0f, Facing.Any, V(1f, b.Random.Between(0.95f, 1.1f), 1f));
					if (b.Tick("Grove")) for (int i = 0; i < 6; i++) b.Add(i % 3 == 0 ? SacredPart.GroveStone : CavePart.GlowCaps, StructureMath.Turn(V(0f, 0f, 3.4f), 60f + i * 24f + (i > 2 ? 108f : 0f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.2f)));
					Through(b, 0f, 3f);
				}).Size(9f, 9f, 8f).Budget(31000, 8).Walked()
				.Tick("Grove", true, "Stones and mushrooms round it."));
			list.Add(new StructureType("portal.fairy-ring", "Fairy ring", "Mushrooms in a ring, and a hoop of withies with ribbons in it. Step in and count to three.", b =>
				{
					b.Add(PortalsPart.MushroomRing, Vector3.zero, b.Random.Between(0f, 360f));
					if (b.Tick("Hoop")) b.Add(PortalsPart.TwigHoop, Vector3.zero);
					for (int i = 0; i < 2; i++) b.Add(CavePart.GlowCaps, StructureMath.Turn(V(0f, 0f, 3.3f), 70f + i * 85f), i * 77f, Facing.Any, V(b.Random.Between(0.6f, 0.95f)));
					Through(b, 0.03f, 3.2f);
				}).Size(9f, 9f, 6f).Budget(30000, 8).Walked()
				.Tick("Hoop", true, "The hoop the way opens in. Without it the ring lies open to the sky."));
			list.Add(new StructureType("portal.ice-gate", "Ice gate", "Blades of clear ice crossed over the way, snow blown up against their feet.", b =>
				{
					b.Add(PortalsPart.IceGate, Vector3.zero);
					if (b.Tick("Frozen")) b.Add(MonumentsPart.FrozenSoldier, V(3.6f, 0f, 2.4f), -20f);
					Through(b, 0f, 3.4f);
				}).In("ice", "cold", "northern").Size(11f, 9f, 8f).Budget(16000, 7).Walked()
				.Tick("Frozen", false, "Somebody who was too slow stands beside it."));
			list.Add(new StructureType("portal.fire-gate", "Fire gate", "Columns of black stone burst outward round the way, embers glowing in their joints.", b =>
				{
					b.Add(PortalsPart.FireGate, Vector3.zero);
					for (int k = -1; k <= 1 && b.Tick("Braziers"); k += 2) b.Add(PieceRole.Brazier, V(k * 2.6f, 0f, 2.3f), 0f, Facing.Any, V(1.15f));
					Through(b, 0f, 3.2f);
				}).In("volcanic", "desert").Size(9f, 7f, 7f).Budget(16000, 6).Walked()
				.Tick("Braziers", true, "Two fires before it."));
			list.Add(new StructureType("portal.void-gate", "Void gate", "Splinters of black glass on an iron hoop, chained to two thorned posts so that it stays where it is.", b =>
				{
					b.Add(PortalsPart.VoidGate, Vector3.zero);
					for (int i = 0; i < b.Whole("Claws"); i++) b.Add(PortalsPart.ClawPost, V((i % 2 == 0 ? 1f : -1f) * 3.6f, 0f, i < 2 ? 2.7f : -2.7f), (i % 2 == 0 ? -1f : 1f) * (i < 2 ? 135f : 45f), Facing.Any, V(0.85f));
					Through(b, 0f, 3.6f, 2.4f);
				}).In("blight", "volcanic").Size(11f, 9f, 7f).Budget(26000, 6).Walked()
				.Whole("Claws", 0, 4, -1, "Black claws round it. −1 lets the seed choose."));
			list.Add(new StructureType("portal.bone-gate", "Bone gate", "The ribs of something enormous, its skull still looking over the way in.", b =>
				{
					b.Add(PortalsPart.BoneGate, V(0f, 0f, 0.1f));
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(TombsPart.BoneHeap, V(k * 3.0f, 0f, 1.5f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.2f)));
						if (b.Tick("Stakes")) b.Add(TombsPart.SkullPole, V(k * 2.7f, 0f, 3.1f), -k * 20f, Facing.Any, V(1.1f));
					}
					Through(b, 0f, 3.8f);
				}).In("blight", "steppe", "volcanic").Size(9f, 9f, 7f).Budget(24000, 7).Walked()
				.Tick("Stakes", true, "Skulls on stakes before it."));
			list.Add(new StructureType("portal.sea-gate", "Sea gate", "Coral grown over two rocks into one bow, shells and starfish on it, pearls that shine.", b =>
				{
					b.Add(PortalsPart.SeaGate, Vector3.zero);
					for (int k = -1; k <= 1 && b.Tick("Stones"); k += 2) b.Add(CavePart.Boulder, V(k * 3.5f, -0.1f, -1.4f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.45f, 0.7f)));
					Through(b, 0f, 3f);
				}).In("coastal", "mediterranean").Size(11f, 7f, 7f).Budget(24000, 7).Walked()
				.Tick("Stones", true, "Rocks round its feet."));
			list.Add(new StructureType("portal.geode-gate", "Geode gate", "A great stone broken open: rough outside, all crystal within, and the points look inward.", b =>
				{
					b.Add(PortalsPart.CrystalGate, Vector3.zero);
					for (int i = 0; i < b.Whole("Clusters"); i++) b.Add(CavePart.Crystals, V((i % 2 == 0 ? 1f : -1f) * b.Random.Between(3.2f, 3.8f), 0f, i < 2 ? 1.7f : -1.8f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.7f, 1.1f)));
					Through(b, 0f, 3f);
				}).Size(10f, 8f, 7f).Budget(26000, 5).Walked()
				.Whole("Clusters", 0, 4, -1, "Crystals round it. −1 lets the seed choose."));
			list.Add(new StructureType("portal.moon-gate", "Moon gate", "A round way through a white garden wall under a small roof; by night it leads somewhere else.", b =>
				{
					b.Add(PortalsPart.MoonGate, Vector3.zero);
					for (int z = -2; z <= 2; z++) b.Add(PieceRole.PathStone, V(b.Random.Between(-0.15f, 0.15f), 0f, z * 1.1f), 90f * b.Random.Range(4));
					for (int k = -1; k <= 1 && b.Tick("Planting"); k += 2)
					{
						b.Add(TombsPart.Urn, V(k * 2.55f, 0f, 0.95f), 0f, Facing.Any, V(1.2f));
						b.Add(SacredPart.GroveStone, V(k * 3.6f, 0f, b.Random.Between(-0.8f, 0.9f)), b.Random.Between(0f, 360f), Facing.Any, V(0.9f));
					}
					Through(b, 0f, 2.6f);
				}).Size(10f, 7f, 6f).Budget(14000, 11).Walked()
				.Tick("Planting", true, "Urns and mossy stones beside it."));
			list.Add(new StructureType("portal.mirror", "Mage's mirror", "A mirror for giants in a frame of gilded leaves. There is no glass in it.", b =>
				{
					float y = b.Tick("Dais") ? MonumentsTypes.Stage(b, Vector3.zero, 2.3f, 2, 0.4f, true) : 0f;
					b.Add(PortalsPart.MirrorFrame, V(0f, y, 0f));
					for (int k = -1; k <= 1 && b.Tick("Candles"); k += 2) b.Add(TombsPart.Candles, V(k * 1.75f, y, 0.95f), k * 40f);
					Through(b, y, 3.2f);
				}).Size(7f, 7f, 7f).Budget(22000, 9).Walked()
				.Tick("Dais", true, "Round steps under it.")
				.Tick("Candles", true, "Candles before it."));
			list.Add(new StructureType("portal.clockwork", "Clockwork gate", "A toothed ring of iron and brass, gears turning at its sides, signs on plates riveted to it.", b =>
				{
					RingStage(b);
					b.Add(PortalsPart.GearRing, Vector3.zero);
					for (int k = -1; k <= 1; k += 2) for (int face = -1; face <= 1; face += 2) b.Turning(PortalsPart.Gear, V(k * 3.3f, PortalsParts.RingMiddle - 0.02f, face * 0.46f), face > 0 ? 0f : 180f, V(0f, 0f, 1f), 16f * k * face);
					b.Add(PortalsPart.DialStone, V(2.9f, 0f, 5.6f), 205f);
					Through(b, PortalsParts.RingFloor, 5.4f);
				}).Size(14f, 13f, 7f).Budget(75000, 12).Walked());
			list.Add(new StructureType("portal.summoning-circle", "Summoning circle", "Rings of stone in the floor with burning signs between them, claws or spires round it.", b =>
				{
					b.Add(PortalsPart.FloorCircle, Vector3.zero);
					PortalsPart round = b.Choice("Round it") == "Claws" ? PortalsPart.ClawPost : PortalsPart.StormSpire;
					int count = b.Whole("Posts");
					for (int i = 0; i < count; i++) b.Add(round, StructureMath.Turn(V(0f, 0f, 3.75f), 180f / count + i * 360f / count), 180f / count + i * 360f / count + 180f);
					for (int i = 0; i < count && b.Tick("Candles"); i++) b.Add(TombsPart.Candles, StructureMath.Turn(V(0f, 0f, 2.6f), 180f / count + i * 360f / count), i * 77f, Facing.Any, V(0.9f));
					b.Street(V(0f, 0f, 6f));
					b.Goal("the middle", V(0f, 0.06f, 0f), 0.9f);
				}).Size(10f, 10f, 6f).Budget(30000, 9).Walked()
				.Choice("Round it", new[] { "Claws", "Spires" }, -1, "What stands round the circle.")
				.Whole("Posts", 3, 6, 0, "How many. 0 lets the seed choose.")
				.Tick("Candles", true, "Candles on the outer ring."));
			list.Add(new StructureType("portal.world-well", "World well", "A low rim of stone round a floor that is not there. People step in and are gone.", b =>
				{
					b.Add(MonumentsPart.StepRound, Vector3.zero, 0f, Facing.Any, V(2.9f, 1f, 2.9f));
					b.Add(PortalsPart.WellMouth, V(0f, 0.02f, 0f));
					int count = b.Whole("Stones");
					for (int i = 0; i < count; i++)
					{
						float a = 180f / count + i * 360f / count;
						b.Add(b.Random.Chance(0.4f) ? SacredPart.RuneStone : SacredPart.Menhir, StructureMath.Turn(V(0f, 0f, 4.3f), a), a + 180f, Facing.Any, V(b.Random.Between(0.8f, 1.1f)));
					}
					b.Street(V(0f, 0f, 6.5f));
					b.Goal("the well", V(0f, 0.2f, 0f), 0.9f);
				}).Size(12f, 12f, 5f).Budget(22000, 7).Walked()
				.Whole("Stones", 3, 9, 0, "Standing stones round it. 0 lets the seed choose."));
			list.Add(new StructureType("portal.storm-gate", "Storm gate", "Four spires wound with copper; when they hum the air between them opens.", b =>
				{
					MonumentsTypes.Stage(b, Vector3.zero, 3.4f, 2, 0.4f);
					for (int c = 0; c < 4; c++) b.Add(PortalsPart.StormSpire, V(c < 2 ? 2.55f : -2.55f, 0.4f, c % 2 == 0 ? 1.7f : -1.7f), c * 90f, Facing.Any, V(1f, b.Number("Height") / 4.6f, 1f));
					b.Add(PortalsPart.RuneSlab, V(0f, 0.4f, 0f), 0f, Facing.Any, V(1.05f, 1f, 1.8f));
					Through(b, 0.4f, 4.4f);
				}).Size(9f, 11f, 8f).Budget(22000, 6).Walked()
				.Number("Height", 4.2f, 6.2f, 0f, "Of the spires, metres. 0 lets the seed choose."));
			list.Add(new StructureType("portal.sunken-ring", "Sunken ring", "A great ring that fell half into the ground when its makers were forgotten. Some of its signs still burn.", b =>
				{
					b.Add(PortalsPart.SunkenRing, Vector3.zero);
					for (int i = 0; i < 3; i++) b.Add(PieceRole.Rubble, StructureMath.Turn(V(0f, 0f, 3.9f), 60f + i * 110f), i * 80f, Facing.Stone, V(b.Random.Between(0.6f, 0.9f)));
					if (b.Tick("Cradle")) b.Add(MonumentsPart.FallenHead, V(-3.3f, 0f, 2.5f), 40f);
					Through(b, 0f, 3.2f);
				}).Size(11f, 11f, 6f).Budget(26000, 9).Walked()
				.Tick("Cradle", true, "A piece of what once held it lies beside it."));
		}

		/// <summary>The way runs through the middle: from the street, under the frame and out at the back.</summary>
		private static void Through(StructureBuild b, float y, float far, float behind = 0f)
		{
			b.Street(V(0f, 0f, far + 1.6f));
			b.Goal("the gate", V(0f, y, 0f), 0.9f);
			b.Goal("behind the gate", V(0f, 0f, behind > 0f ? -behind : -far), 1.2f);
		}

		private static float Low(StructureBuild b)
		{
			int steps = b.Whole("Steps");
			return steps == 0 ? 0f : MonumentsTypes.Stage(b, Vector3.zero, 2.75f, steps, 0.4f);
		}

		/// <summary>What stands to both sides of a gate, x out from its middle.</summary>
		private static void Company(StructureBuild b, float y, float x, float z)
		{
			string who = b.Choice("Beside it");
			for (int k = -1; k <= 1; k += 2)
			{
				float out_ = x + b.Whole("Steps") * 0.4f;
				switch (who)
				{
					case "Braziers": b.Add(PieceRole.Brazier, V(k * 1.95f, y, z), 0f, Facing.Any, V(1.05f)); break;
					case "Rune stones": b.Add(SacredPart.RuneStone, V(k * (out_ + 0.6f), 0f, z), -k * 22f, Facing.Any, V(0.95f)); break;
					case "Guardians":
						b.Add(MonumentsPart.PlinthSquare, V(k * (out_ + 0.7f), 0f, z), 0f, Facing.Any, V(0.75f, 0.8f, 0.75f));
						b.Add(MonumentsPart.StatueKnight, V(k * (out_ + 0.7f), MonumentsParts.PlinthHigh * 0.8f, z), 0f, Facing.Any, V(0.9f));
						break;
				}
			}
		}

		/// <summary>Three low terraces, each a step back from the last, and steps up them in front and behind.</summary>
		private static void RingStage(StructureBuild b)
		{
			for (int i = 0; i < 3; i++)
			{
				float y = i * 0.4f, edge = 4f - i;
				MonumentsTypes.Platform(b, V(0f, y, 0f), 12 - i * 2, 8 - i * 2);
				b.Steps(V(0f, y, edge + StructureBuild.StairRun(0.4f)), 0f, 0.4f, 4f);
				b.Steps(V(0f, y, -edge - StructureBuild.StairRun(0.4f)), 180f, 0.4f, 4f);
			}
		}

		private static void GateOfWorlds(StructureBuild b)
		{
			// The court lies 0.4 up, the ring's own steps on it.
			MonumentsTypes.Platform(b, Vector3.zero, 20, 18);
			b.Steps(V(0f, 0f, 9f + StructureBuild.StairRun(0.4f)), 0f, 0.4f, 6f);
			b.Steps(V(0f, 0f, -9f - StructureBuild.StairRun(0.4f)), 180f, 0.4f, 6f);
			using (b.At(0f, 0.4f, 0f))
			{
				RingStage(b);
				b.Add(PortalsPart.StoneRing, Vector3.zero);
				b.Add(PortalsPart.RingCradle, V(0f, PortalsParts.RingFloor, 0f));
				string who = b.Choice("Watchers");
				MonumentsPart statue = who == "Mages" ? MonumentsPart.StatueMage : who == "Dragons" ? MonumentsPart.StatueDragon : MonumentsPart.StatueAngel;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(MonumentsPart.PlinthSquare, V(k * 7.2f, 0f, 0f), 0f, Facing.Any, V(1.5f, 1.4f, 1.5f));
					b.Add(statue, V(k * 7.2f, MonumentsParts.PlinthHigh * 1.4f, 0f), -k * 24f, Facing.Any, V(who == "Dragons" ? 1.25f : 1.9f));
					b.Add(PieceRole.Brazier, V(k * 3.6f, 0f, 7.4f), 0f, Facing.Any, V(1.3f));
					b.Add(PieceRole.Brazier, V(k * 3.6f, 0f, -7.4f), 0f, Facing.Any, V(1.3f));
				}
				int spires = b.Whole("Spires") / 2;
				for (int i = 0; i < spires; i++)
				{
					float z = spires == 1 ? 5.6f : -6.2f + 12.4f * i / (spires - 1f);
					if (System.Math.Abs(z) < 1f) z = 3.4f;
					for (int k = -1; k <= 1; k += 2) b.Add(PortalsPart.StormSpire, V(k * 8.6f, 0f, z), k * 90f, Facing.Any, V(1.15f));
				}
				b.Add(PortalsPart.DialStone, V(2.3f, 0f, 6.6f), 200f);
			}
			b.Street(V(0f, 0f, 12.5f));
			b.Goal("the gate", V(0f, 0.4f + PortalsParts.RingFloor, 0f), 0.9f);
			b.Goal("behind the gate", V(0f, 0f, -11.5f), 1.2f);
		}
	}
}
