using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Tombs people can walk into.</summary>
	internal static partial class TombsTypes
	{
		private static void Houses(List<StructureType> list)
		{
			list.Add(new StructureType("tomb.barrow", "Barrow", "A green hill with a stone door in its side and a chamber of the old dead behind it.", Barrow)
				.Size(17f, 18f, 5f).Budget(60000, 15).Walked()
				.Choice("Within", new[] { "Stone coffin", "Bones", "Hoard" }, -1, "What lies in the chamber.")
				.Tick("Kerb", true, "Standing stones round its foot."));
			list.Add(new StructureType("tomb.mausoleum", "Mausoleum", "A small temple for one family: columns before the door, coffins in the walls, a dome.", Mausoleum)
				.InPlaceOf("Mausoleum").Size(13f, 15f, 12f).Budget(110000, 14).Walked()
				.Choice("Roof", new[] { "Dome", "Gable" }, -1, "What covers it.")
				.Choice("Lid", new[] { "Plain", "Knight", "Lady" }, -1, "Who lies in the middle."));
			list.Add(new StructureType("tomb.chapel", "Crypt chapel", "A narrow stone chapel among the graves, its walls full of the dead and one candle always burning.", Chapel)
				.Size(9f, 15f, 13f).Budget(110000, 15).Walked()
				.Whole("Length", 3, 5, 0, "Cells of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("tomb.king", "Tomb of a king", "A block of stone as high as a keep, columns round its upper floor, a stepped roof, and the king riding on top.", KingsTomb)
				.Size(22f, 25f, 26f).Budget(240000, 15).Walked()
				.Tick("Hoard", true, "Chests and arms round the coffin.")
				.Choice("On top", new[] { "Rider", "Lions", "Winged guardian" }, -1, "Who watches from the roof."));
			list.Add(new StructureType("tomb.catacomb", "Catacomb hall", "A long vault half in the earth, the dead on shelves to both sides, three high.", Catacomb)
				.Size(13f, 27f, 7f).Budget(180000, 14).Walked()
				.Whole("Length", 4, 8, 0, "Lengths of 2 m. 0 lets the seed choose.")
				.Choice("Walls", new[] { "Niches", "Skulls", "Urns" }, -1, "How the dead are kept."));
			list.Add(new StructureType("tomb.ossuary", "Ossuary", "A house whose inner walls are bones, laid neatly by people with a lot of time.", Ossuary)
				.Size(11f, 13f, 12f).Budget(160000, 16).Walked());
		}

		private static void Lamp(StructureBuild b, Vector3 at, float yaw) => b.Add(PieceRole.Torch, at, yaw);

		private static void Barrow(StructureBuild b)
		{
			b.Add(TombsPart.BarrowPassage, Vector3.zero);
			b.Add(TombsPart.BarrowFront, V(0f, 0f, 3.95f));
			// The forecourt is cut into the hill; dry walls hold the earth back, lower and lower.
			for (int k = -1; k <= 1; k += 2)
			{
				float[] tall = { 0.62f, 0.42f, 0.2f };
				for (int i = 0; i < 3; i++) b.Add(PieceRole.Wall, V(k * 1.55f, -0.1f, 4.55f + i * 0.98f), -k * 90f + 180f, Facing.Stone, V(0.49f, tall[i], 1.2f));
				b.Add(PieceRole.Wall, V(k * 1.32f, 0f, 2.95f), k * 90f, Facing.Stone, V(0.95f, 0.80f, 1f));
			}
			// The chamber: 4 m square under slabs.
			b.Floor(-2f, -2f, 2, 2, 0.02f, Facing.Stone);
			b.Add(PieceRole.Floor, V(0f, 0.02f, 3f), 0f, Facing.Stone, V(1.25f, 1f, 1f));
			for (int side = 1; side < 4; side++) for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.NicheWall, StructureMath.Turn(V(k * 1f, 0f, 2.0f), side * 90f), side * 90f + 180f, Facing.Any, V(1f, 0.8f, 0.55f));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Wall, V(k * 1.62f, 0f, 2.12f), 0f, Facing.Stone, V(0.38f, 0.80f, 1f));
			b.Add(MonumentsPart.StepSquare, V(0f, 2.5f, 0f), 0f, Facing.Any, V(2.45f, 1.2f, 2.45f));
			b.Add(MonumentsPart.StepSquare, V(0f, 2.5f, 3.05f), 0f, Facing.Any, V(1.5f, 1.2f, 0.9f));
			switch (b.Choice("Within"))
			{
				case "Stone coffin": Chest(b, V(0f, 0.02f, -0.75f), b.Random.Pick("Plain", "Pushed aside"), 90f); break;
				case "Bones":
					b.Add(TombsPart.BoneHeap, V(-0.9f, 0.02f, -1.2f), 0f, Facing.Any, V(1.2f));
					b.Add(TombsPart.Skeleton, V(0.75f, 0.02f, -0.9f), 40f);
					if (b.Chance(0.6f)) b.Add(TombsPart.SkeletonSitting, V(-1.62f, 0.02f, 0.1f), 90f);
					break;
				default:
					b.Add(TombsPart.Coffer, V(-0.7f, 0.02f, -1.4f), 10f);
					b.Add(TombsPart.Coffer, V(0.5f, 0.02f, -1.45f), -14f);
					b.Add(TombsPart.DroppedArms, V(-0.1f, 0.02f, -0.6f));
					break;
			}
			b.Add(TombsPart.Candles, V(1.45f, 0.02f, 1.3f));
			b.Add(TombsPart.Candles, V(-1.45f, 0.02f, 1.2f), 80f);
			if (b.Tick("Kerb")) for (int i = 1; i < 22; i++) b.Add(TombsPart.KerbStone, StructureMath.Turn(V(0f, -0.05f, 7.15f), 10f + i * 340f / 22f), 10f + i * 340f / 22f, Facing.Any, V(1.3f, b.Random.Between(0.7f, 1.15f), 1f));
			for (int k = -1; k <= 1; k += 2) b.Add(b.Random.Chance(0.3f) ? SacredPart.RuneStone : SacredPart.Menhir, V(k * 2.6f, 0f, 7.7f), -k * 14f, Facing.Any, V(0.72f));
			b.Street(V(0f, 0f, 10f));
			b.Goal("In the chamber", V(0f, 0.02f, 0.6f));
		}

		private static void Mausoleum(StructureBuild b)
		{
			const float up = 0.8f;
			MonumentsTypes.Platform(b, V(0f, 0f, 0.4f), 10, 12);
			MonumentsTypes.Platform(b, V(0f, 0f, 0.4f), 8, 10, 0.4f);
			b.Steps(V(0f, 0f, 7.0f), 0f, 0.4f, 3f);
			b.Steps(V(0f, 0.4f, 6.0f), 0f, 0.4f, 3f);
			using (b.At(0f, up, -0.9f))
			{
				b.Room(Vector3.zero, 3, 3, "#D#", "#s#", "###", "#s#", Facing.Stone, false, false);
				Chest(b, V(0f, 0f, -0.6f), b.Choice("Lid"));
				for (int side = 1; side < 4; side += 2) for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.NicheWall, StructureMath.Turn(V(k * 1.7f, 0f, 2.36f), side * 90f), side * 90f + 180f, Facing.Any, V(0.55f, 0.95f, 0.42f));
				b.Add(TombsPart.NicheWall, V(0f, 0f, -2.36f), 0f, Facing.Any, V(1f, 0.95f, 0.42f));
				b.Add(TombsPart.Candles, V(-1.4f, 0f, 1.6f));
				b.Add(TombsPart.Candles, V(1.4f, 0f, 1.6f), 90f);
				b.Add(TombsPart.Urn, V(1.5f, 0f, -1.8f));
			}
			// The porch: four columns.
			float top = 0f;
			for (int i = 0; i < 4; i++) top = MonumentsTypes.Pillar(b, V(-3f + i * 2f, up, 4.3f), b.Chance(0.5f) ? MonumentsPart.ShaftFluted : MonumentsPart.ShaftPlain, MonumentsPart.HeadScroll, 2.35f, 0.96f);
			b.Run(MonumentsPart.Architrave, V(-3f, top - 0.02f, 4.3f), V(3f, top - 0.02f, 4.3f));
			for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.Architrave, V(k * 3f, top - 0.02f, 3.3f), 90f, Facing.Any, V(1.0f, 0.98f, 0.98f));
			float eaves = up + StructureBuild.High;
			b.Storey = 1;
			if (b.Choice("Roof") == "Dome")
			{
				b.FlatRoof(V(0f, eaves, -0.9f), 3, 3, false, null, true);
				b.Add(TombsPart.Dome, V(0f, eaves + 0.02f, -0.9f), 0f, Facing.Any, V(0.86f, 1.1f, 0.86f));
				b.Add(MonumentsPart.StepSquare, V(0f, top + 0.55f, 3.45f), 0f, Facing.Any, V(3.6f, 1.1f, 1.35f));
				b.Add(MonumentsPart.Pediment, V(0f, top + 0.76f, 4.4f), 0f, Facing.Any, V(1.1f, 1.1f, 1f));
			}
			else
			{
				b.Roof(V(0f, top + 0.58f, 0.6f), 4, 5, RoofForm.Gable, 0.5f, Facing.Shingle, false, Facing.Stone);
				b.Add(PieceRole.Ceiling, V(0f, eaves, -0.9f), 0f, Facing.Any, V(3f, 1f, 3f));
			}
			b.Storey = 0;
			for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Urn, V(k * 3.4f, 0.8f, 4.9f), 0f, Facing.Any, V(1.05f));
			b.Street(V(0f, 0f, 10f));
			b.Goal("By the coffin", V(-1.2f, up, 0.6f));
		}

		private static void Chapel(StructureBuild b)
		{
			const float up = 0.4f;
			int length = b.Whole("Length");
			b.Steps(V(0f, 0f, length + 0.2f + StructureBuild.StairRun(up)), 0f, up, 2f);
			using (b.At(0f, up, 0f))
			{
				string side = new string('T', length).Remove(0, 1).Insert(0, "#");
				b.Room(Vector3.zero, 3, length, "#D#", side, "#T#", side, Facing.Stone, true);
				for (int i = 0; i <= length; i++) for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.MinsterButtress, V(k * 2.95f, -0.4f, length - i * 2f), k * 90f, Facing.Any, V(0.62f, 0.45f, 0.55f));
				b.Storey = 1;
				b.Roof(V(0f, StructureBuild.High, 0f), 3, length, RoofForm.Gable, 1.6f, Facing.Shingle, false, Facing.Stone);
				// A bell in a small gable of its own.
				b.Add(SacredPart.Pinnacle, V(0f, StructureBuild.High + 4.9f, length + 0.1f), 0f, Facing.Any, V(0.75f));
				b.Storey = 0;
				Chest(b, V(0f, 0f, -length + 2.2f), b.Random.Pick("Knight", "Lady", "Plain"));
				SacredTypes.Altar(b, V(0f, 0f, -length + 0.62f), "Slab");
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(TombsPart.Headstone, V(k * 2.5f, 0f, -length + 0.45f), 0f, Facing.Any, V(1.1f));
					b.Add(TombsPart.Ledger, V(k * 1.7f, 0f, length - 2.6f));
					b.Add(TombsPart.Candles, V(k * 1.25f, 0f, -length + 1.2f), k * 40f);
				}
			}
			for (int k = -1; k <= 1; k += 2) Grave(b, V(k * 3.4f, 0f, length + 0.2f), "Headstone", 0f);
			b.Street(V(0f, 0f, length + 4f));
			b.Goal("Before the coffin", V(0f, up, 0.6f - length + 3.6f));
		}

		private static void KingsTomb(StructureBuild b)
		{
			const float up = 0.4f, tall = 6.4f;
			MonumentsTypes.Platform(b, Vector3.zero, 18, 18);
			b.Steps(V(0f, 0f, 9.6f), 0f, 0.4f, 4f);
			using (b.At(0f, up, 0f))
			{
				// The block: 14 m square outside, a tall chamber within.
				b.Room(Vector3.zero, 7, 7, "###D###", null, null, null, Facing.Stone, false, false);
				b.Storey = 1;
				b.Room(V(0f, StructureBuild.High, 0f), 7, 7, "#s###s#", "#s###s#", null, "#s###s#", Facing.Stone, false, false);
				b.Storey = 0;
				for (int side = 0; side < 4; side++)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(SacredPart.PierSquare, StructureMath.Turn(V(k * 7.05f, 0f, 7.05f), side * 90f), side * 90f, Facing.Any, V(1.1f, tall / 3.2f, 1.1f));
						break;
					}
					b.Run(MonumentsPart.Architrave, StructureMath.Turn(V(-7f, tall, 7.1f), side * 90f), StructureMath.Turn(V(7f, tall, 7.1f), side * 90f));
					for (int k = -1; k <= 1; k += 2) if (side != 0) b.Add(MonumentsPart.ReliefKing, StructureMath.Turn(V(k * 3.4f, 0f, 7.12f), side * 90f), side * 90f, Facing.Any, V(0.42f, 0.42f, 0.35f));
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(MonumentsPart.PlinthSquare, V(k * 2.4f, 0f, 8.0f), 0f, Facing.Any, V(0.85f, 0.8f, 0.85f));
					b.Add(MonumentsPart.StatueKnight, V(k * 2.4f, MonumentsParts.PlinthHigh * 0.8f, 8.0f), 0f, Facing.Any, V(1.15f));
				}
				// The chamber.
				for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z++) MonumentsTypes.Pillar(b, V(x * 3.4f, 0f, z * 4f), MonumentsPart.ShaftCarved, MonumentsPart.HeadPlain, tall - 0.88f * 1.25f - 0.04f, 1.25f);
				float stand = MonumentsTypes.Stage(b, V(0f, 0f, -2.4f), 1.6f, 3, 0.45f);
				Chest(b, V(0f, stand, -2.4f), "Knight");
				b.Add(MonumentsPart.StatueEnthroned, V(0f, 0f, -5.6f), 0f, Facing.Any, V(1f));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(PieceRole.Brazier, V(k * 2.6f, 0f, 0.4f));
					b.Add(PieceRole.Banner, V(k * 3.0f, 4.6f, -6.83f));
					if (!b.Tick("Hoard")) continue;
					b.Add(TombsPart.Coffer, V(k * 5.4f, 0f, -5.6f), -k * 30f, Facing.Any, V(1.2f));
					b.Add(TombsPart.DroppedArms, V(k * 5.2f, 0f, -4.2f), k * 50f);
					b.Add(TombsPart.Urn, V(k * 6.0f, 0f, -3.0f));
					b.Add(PieceRole.Chest, V(k * 6.5f, 0f, -1.2f), -k * 90f);
				}
				// Columns round the upper floor, and a roof in steps over them.
				b.Storey = 2;
				b.Cells(PieceRole.FlatRoof, -7f, -7f, 7, 7, tall + 0.58f, Facing.Stone);
				float y = tall + 0.58f, beam = 0f;
				b.Add(PieceRole.Wall, V(0f, y, 4.2f), 0f, Facing.Stone, V(4.2f, 1.25f, 1f));
				for (int side = 1; side < 4; side++) b.Add(PieceRole.Wall, StructureMath.Turn(V(0f, y, 4.2f), side * 90f), side * 90f, Facing.Stone, V(4.2f, 1.25f, 1f));
				for (int side = 0; side < 4; side++) for (int i = 0; i < 4; i++) beam = MonumentsTypes.Pillar(b, StructureMath.Turn(V(-6f + i * 3f, y, 6f), side * 90f), MonumentsPart.ShaftFluted, MonumentsPart.HeadScroll, 3.1f, 1.05f);
				for (int side = 0; side < 4; side++)
				{
					b.Run(MonumentsPart.Entablature, StructureMath.Turn(V(-6f, beam, 6f), side * 90f), StructureMath.Turn(V(6f, beam, 6f), side * 90f), 3f);
					b.Add(MonumentsPart.EntablatureEnd, StructureMath.Turn(V(6f, beam, 6f), side * 90f), side * 90f);
				}
				float roof = beam + MonumentsParts.BeamHigh;
				for (int i = 0; i < 11; i++) b.Add(MonumentsPart.StepSquare, V(0f, roof + i * 0.4f, 0f), i % 2 * 90f, Facing.Any, V(6.4f - i * 0.46f, 2f, 6.4f - i * 0.46f));
				float crown = roof + 4.4f;
				switch (b.Choice("On top"))
				{
					case "Rider": b.Add(MonumentsPart.StatueRider, V(0f, crown, 0f), 0f, Facing.Any, V(1.15f)); break;
					case "Lions": for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.StatueLionSitting, V(k * 0.75f, crown, 0f), k * 18f, Facing.Any, V(0.85f)); break;
					default: b.Add(MonumentsPart.StatueAngel, V(0f, crown, 0f), 0f, Facing.Any, V(1.5f)); break;
				}
				b.Storey = 0;
			}
			b.Street(V(0f, 0f, 13f));
			b.Goal("Before the coffin", V(0f, up, 1.2f));
		}

		private static void Catacomb(StructureBuild b)
		{
			int length = b.Whole("Length");
			string kind = b.Choice("Walls");
			TombsPart lining = kind == "Skulls" ? TombsPart.SkullWall : kind == "Urns" ? TombsPart.UrnWall : TombsPart.NicheWall;
			// A gallery 4 m wide; its shell is plain stone with earth on it.
			b.Floor(-2f, -length, 2, length, 0.02f, Facing.Stone);
			for (int i = 0; i < length; i++)
			{
				float z = length - 1f - i * 2f;
				for (int k = -1; k <= 1; k += 2) b.Add(b.Random.Chance(0.2f) && kind == "Niches" ? TombsPart.SkullWall : lining, V(k * 2f, 0f, z), -k * 90f);
				if (i > 0) b.Add(PieceRole.InnerArch, V(0f, 0f, length - i * 2f), 0f, Facing.Any, V(2f, 1f, 1.1f));
			}
			for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.SkullWall, V(k * 1f, 0f, -length), 0f);
			for (int k = -1; k <= 1; k += 2) b.Run(PieceRole.Wall, V(k * 2.95f, 0f, k * length), V(k * 2.95f, 0f, -k * length), 2f, Facing.Stone);
			b.Run(PieceRole.Wall, V(3f, 0f, -length - 0.62f), V(-3f, 0f, -length - 0.62f), 2f, Facing.Stone);
			b.Walls(V(-3f, 0f, length), V(3f, 0f, length), "#D#", Facing.Stone);
			for (int c = 0; c < 4; c++) b.Add(SacredPart.PierSquare, V(c < 2 ? 3.0f : -3.0f, 0f, c % 2 == 0 ? length : -length - 0.62f), 0f, Facing.Any, V(1f, 1.05f, 1f));
			b.Storey = 1;
			b.Cells(PieceRole.FlatRoof, -3f, -length - 1f, 3, length + 1, StructureBuild.High + 0.12f, Facing.Stone);
			b.Storey = 0;
			// Earth heaped against it, and grass over the roof.
			b.Run(TombsPart.EarthVault, V(0f, 0f, length - 0.1f), V(0f, 0f, -length - 0.7f));
			b.Add(TombsPart.EarthEnd, V(0f, 0f, -length - 0.7f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(PieceRole.Wall, V(k * 3.95f, -0.05f, length + 0.02f), 0f, Facing.Stone, V(0.95f, 0.86f, 0.9f));
				b.Add(PieceRole.Wall, V(k * 5.35f, -0.05f, length + 0.02f), 0f, Facing.Stone, V(0.45f, 0.45f, 0.86f));
			}
			b.Add(MonumentsPart.Pediment, V(0f, StructureBuild.High + 0.12f, length + 0.05f), 0f, Facing.Any, V(1.05f, 1.1f, 1f));
			b.Add(TombsPart.BoneHeap, V(-1.35f, 0.02f, -length + 0.7f), 30f, Facing.Any, V(0.7f));
			Chest(b, V(0f, 0.02f, -length + 2.2f), b.Random.Pick("Plain", "Pushed aside"));
			for (int i = 0; i < length; i += 2) b.Add(TombsPart.Candles, V((i % 4 == 0 ? 1f : -1f) * 1.6f, 0.02f, length - 1.4f - i * 2f), i * 50f);
			for (int k = -1; k <= 1; k += 2) Lamp(b, V(k * 1.25f, 1.7f, length + 0.2f), 0f);
			b.Street(V(0f, 0f, length + 4f));
			b.Goal("At the far end", V(-1.2f, 0.02f, -length + 3.8f));
		}

		private static void Ossuary(StructureBuild b)
		{
			const float up = 0.4f;
			b.Steps(V(0f, 0f, 4.2f + StructureBuild.StairRun(up)), 0f, up, 2f);
			using (b.At(0f, up, 0f))
			{
				b.Room(Vector3.zero, 4, 4, "s#Ds", "#TT#", "#TT#", "#TT#", Facing.Stone, true);
				for (int side = 0; side < 4; side++)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						if (side == 0 && k > 0) continue;
						b.Add(TombsPart.SkullWall, StructureMath.Turn(V(k * 2.95f, 0f, 3.45f), side * 90f), side * 90f + 180f, Facing.Any, V(0.5f, 0.98f, 0.8f));
					}
				}
				// Four pillars of bones carry the roof.
				for (int i = 0; i < 4; i++) b.Add(TombsPart.BonePillar, StructureMath.Turn(V(1.7f, 0f, 1.7f), i * 90f), i * 90f, Facing.Any, V(1f, 0.98f, 1f));
				b.Add(SacredPart.AltarBlood, V(0f, 0f, -2.6f));
				b.Add(TombsPart.BoneHeap, V(2.6f, 0f, -2.6f), 20f, Facing.Any, V(1.1f));
				b.Add(TombsPart.BoneHeap, V(-2.7f, 0f, -2.5f), 200f, Facing.Any, V(1.0f));
				b.Add(TombsPart.Candles, V(1.2f, 0f, -2.0f));
				b.Add(TombsPart.Candles, V(-1.2f, 0f, -2.0f), 60f);
				b.Storey = 1;
				b.Roof(V(0f, StructureBuild.High, 0f), 4, 4, RoofForm.Hip, 1.25f, Facing.Shingle);
				b.Add(PieceRole.RoofFinial, V(0f, StructureBuild.High + 4f * 1.25f, 0f), 0f, Facing.Any, V(1.4f));
				b.Storey = 0;
			}
			for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.SkullPole, V(k * 1.9f + 1f, 0f, 5.0f), -k * 15f);
			b.Street(V(0f, 0f, 8f));
			b.Goal("Among the pillars", V(0f, up, -0.6f));
		}
	}
}
