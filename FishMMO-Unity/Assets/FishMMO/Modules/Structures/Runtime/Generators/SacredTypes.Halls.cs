using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Old stones, and houses of gods that are no churches.</summary>
	internal static partial class SacredTypes
	{
		private static void Stones(List<StructureType> list)
		{
			list.Add(new StructureType("sacred.standing-stone", "Standing stone", "One rough stone set upright before anybody wrote anything down, or three together.", b =>
				{
					int count = b.Whole("Stones");
					for (int i = 0; i < count; i++) b.Add(SacredPart.Menhir, count == 1 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, 1.5f), i * 360f / count + 20f), b.Random.Between(0f, 360f), Facing.Any, V(1f) * (i == 0 ? b.Random.Between(0.95f, 1.2f) : b.Random.Between(0.6f, 0.9f)));
					if (b.Chance(0.5f)) b.Add(SacredPart.GroveStone, V(0.9f, 0f, 1.5f), b.Random.Between(0f, 360f), Facing.Any, V(0.7f));
				}).InPlaceOf("StandingStone").Size(6f, 6f, 4.5f).Budget(5000, 4)
				.Whole("Stones", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("sacred.stone-circle", "Stone circle", "A ring of giant stones, some still carrying their lintels, laid out by the sun.", StoneCircle)
				.InPlaceOf("CircleStone").Size(26f, 26f, 6f).Budget(60000, 5).Walked()
				.Whole("Stones", 8, 16, 0, "In the ring. 0 lets the seed choose.")
				.Number("Lintels", 0f, 1f, -1f, "How many pairs still carry one. Below 0 lets the seed choose.")
				.Number("Fallen", 0f, 0.5f, -1f, "How many lie. Below 0 lets the seed choose.")
				.Tick("Altar", true, "A flat stone in the middle."));
			list.Add(new StructureType("sacred.dolmen", "Dolmen", "A roof of one huge stone on a few upright ones: the oldest house there is.", b =>
				{
					b.Add(SacredPart.Dolmen, Vector3.zero, 0f, Facing.Any, V(b.Random.Between(0.95f, 1.3f)));
					for (int i = 0; i < 6; i++) if (b.Random.Chance(0.8f)) b.Add(b.Random.Chance(0.3f) ? SacredPart.Menhir : SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, b.Random.Between(3.2f, 3.9f)), 35f + i * 58f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.45f, 0.8f)));
				}).Size(10f, 10f, 4.5f).Budget(12000, 4));
			list.Add(new StructureType("sacred.rune-stone", "Rune stone", "A dressed stone whose runes still give off light.", b =>
				{
					int count = b.Whole("Stones");
					for (int i = 0; i < count; i++) b.Add(SacredPart.RuneStone, V((i - (count - 1) * 0.5f) * 1.7f, 0f, Math.Abs(i - (count - 1) * 0.5f) * 0.45f), -(i - (count - 1) * 0.5f) * 16f, Facing.Any, V(b.Random.Between(0.9f, 1.15f)));
				}).InPlaceOf("RuneStone").Size(7f, 3f, 3f).Budget(9000, 4)
				.Whole("Stones", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("sacred.grove", "Druid grove", "A ring of old trees and stones round a mossy altar; antlers and rags hang where the wind finds them.", Grove)
				.Size(20f, 20f, 9f).Budget(90000, 12).Walked()
				.Choice("Middle", new[] { "Altar stone", "Pool", "Rune stones", "Fire" }, -1, "What the ring is for."));
			list.Add(new StructureType("sacred.pool", "Sacred pool", "Still water in a rim of cut stone, steps down to it, somebody of marble watching over it.", Pool)
				.Size(14f, 14f, 6f).Budget(60000, 10).Walked()
				.Choice("Keeper", new[] { "Statue", "Lions", "Rune stone" }, -1, "Who watches over it."));
		}

		private static void StoneCircle(StructureBuild b)
		{
			int count = b.Whole("Stones");
			float radius = 1.05f * count * 0.82f, lintels = b.Number("Lintels"), fallen = b.Number("Fallen");
			if (lintels < 0f) lintels = b.Random.Between(0f, 0.8f);
			if (fallen < 0f) fallen = b.Random.Between(0.05f, 0.3f);
			radius = Math.Max(7f, Math.Min(11f, radius));
			// The way in, at the street side, is always open.
			bool gates = b.Chance(0.55f);
			for (int i = 0; i < count; i++)
			{
				float yaw = (i + 0.5f) * 360f / count;
				Vector3 at = StructureMath.Turn(V(0f, 0f, radius), yaw);
				if (gates && lintels > 0.05f && i % 2 == 0 && b.Random.Chance(lintels) && 6.28f * radius / count * 2f > 4.6f)
				{
					b.Add(SacredPart.Trilithon, StructureMath.Turn(V(0f, 0f, radius), yaw + 180f / count), yaw + 180f / count, Facing.Any, V(b.Random.Between(0.9f, 1.02f)));
					i++;
					continue;
				}
				if (b.Random.Chance(fallen))
				{
					b.Add(SacredPart.GroveStone, at, yaw + b.Random.Between(-40f, 40f), Facing.Any, V(b.Random.Between(1.6f, 2.4f), b.Random.Between(1.2f, 1.6f), b.Random.Between(1.3f, 1.7f)));
					continue;
				}
				b.Add(SacredPart.Menhir, at, yaw + b.Random.Between(-8f, 8f), Facing.Any, V(1.15f, b.Random.Between(1f, 1.3f), 1.15f));
			}
			if (radius > 8.4f)
			{
				// The great pairs inside, open towards the rising sun.
				for (int i = 0; i < 3; i++)
				{
					float yaw = 90f + i * 90f;
					b.Add(SacredPart.Trilithon, StructureMath.Turn(V(0f, 0f, radius * 0.48f), yaw), yaw, Facing.Any, V(1.05f, i == 1 ? 1.25f : 1.05f, 1.05f));
				}
			}
			if (b.Tick("Altar")) b.Add(SacredPart.GroveStone, V(0f, 0f, 0f), 8f, Facing.Any, V(2.2f, 1.7f, 1.9f));
			b.Street(V(0f, 0f, radius + 2f));
			b.Goal("In the circle", V(0f, 0f, 2.0f));
		}

		private static void Grove(StructureBuild b)
		{
			int trees = 7;
			for (int i = 0; i < trees; i++)
			{
				if (i == 0) continue;
				float yaw = i * 360f / trees;
				b.Add(SacredPart.RagTree, StructureMath.Turn(V(0f, 0f, 7.2f + b.Random.Between(-0.5f, 0.5f)), yaw), b.Random.Between(0f, 360f), Facing.Any, V(1f) * b.Random.Between(1.2f, 1.7f));
				b.Add(b.Random.Chance(0.35f) ? SacredPart.RuneStone : SacredPart.Menhir, StructureMath.Turn(V(0f, 0f, 5.2f), yaw + 180f / trees), yaw + 180f / trees + 180f, Facing.Any, V(b.Random.Between(0.6f, 0.85f)));
			}
			for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.IdolWood, V(k * 1.9f, 0f, 6.6f), 0f);
			switch (b.Choice("Middle"))
			{
				case "Altar stone":
					b.Add(SacredPart.GroveStone, Vector3.zero, 0f, Facing.Any, V(2.2f, 1.9f, 1.9f));
					Gifts(b, V(0f, 0.85f, 0f), 0.5f, 2);
					break;
				case "Pool":
					b.Add(MonumentsPart.FountainBasin, Vector3.zero, 0f, Facing.Any, V(0.8f));
					break;
				case "Rune stones":
					for (int i = 0; i < 3; i++) b.Add(SacredPart.RuneStone, StructureMath.Turn(V(0f, 0f, 1.0f), 60f + i * 120f), 60f + i * 120f);
					break;
				default:
					b.Add(PieceRole.FirePit, Vector3.zero, 0f, Facing.Any, V(1.3f));
					break;
			}
			for (int i = 0; i < 6; i++) b.Add(SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, 3.3f), 30f + i * 60f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1f)));
			b.Street(V(0f, 0f, 9.5f));
			b.Goal("In the ring", V(0f, 0f, 2.4f));
		}

		private static void Pool(StructureBuild b)
		{
			MonumentsTypes.Platform(b, Vector3.zero, 10, 10);
			b.Steps(V(0f, 0f, 5.6f), 0f, 0.4f, 3f);
			b.Add(MonumentsPart.FountainBasin, V(0f, 0.4f, 0f), 0f, Facing.Any, V(1.15f, 0.8f, 1.15f));
			switch (b.Choice("Keeper"))
			{
				case "Statue":
					b.Add(MonumentsPart.PlinthSquare, V(0f, 0.4f, -3.6f), 0f, Facing.Any, V(1f, 0.7f, 1f));
					b.Add(b.Random.Pick(MonumentsPart.StatueGoddess, MonumentsPart.StatueAngel, MonumentsPart.StatueMourner), V(0f, 0.4f + MonumentsParts.PlinthHigh * 0.7f, -3.6f), 0f, Facing.Any, V(1.1f));
					break;
				case "Lions":
					for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.StatueLionSitting, V(k * 1.6f, 0.4f, -3.8f), 0f, Facing.Any, V(0.8f));
					break;
				default:
					b.Add(SacredPart.RuneStone, V(0f, 0.4f, -3.7f), 0f, Facing.Any, V(1.3f));
					break;
			}
			for (int i = 0; i < 4; i++) MonumentsTypes.Pillar(b, StructureMath.Turn(V(4.2f, 0.4f, 4.2f), i * 90f), MonumentsPart.ShaftFluted, MonumentsPart.HeadScroll, 2.6f + (b.Chance(0.3f) ? 0.5f : 0f), 0.7f);
			b.Street(V(0f, 0f, 8f));
			b.Goal("By the water", V(0f, 0.4f, 3.2f));
			b.Goal("Behind the pool", V(-3.2f, 0.4f, -2.4f));
		}

		// ── Halls ──

		private static void Halls(List<StructureType> list)
		{
			list.Add(new StructureType("sacred.temple", "Temple", "Columns all round, a gable full of figures, and one tall room with a god in it.", Temple)
				.InPlaceOf("TownTemple").Size(20f, 30f, 15f).Budget(260000, 15).Walked()
				.Choice("Columns", new[] { "Plain", "Fluted", "Twisted", "Eight sides", "Carved belts" }, -1, "What the shafts look like.")
				.Whole("Along", 5, 8, 0, "Columns along a side, 3 m apart. 0 lets the seed choose.")
				.Choice("God", new[] { "Bearded god", "Goddess", "Winged guardian", "Dragon", "Sun" }, -1, "Who lives here."));
			list.Add(new StructureType("sacred.pagoda", "Pagoda", "Roof over roof with lifted corners and small bells that ring in any wind.", Pagoda)
				.Size(14f, 14f, 29f).Budget(110000, 14).Walked()
				.Whole("Roofs", 3, 7, 0, "0 lets the seed choose."));
			list.Add(new StructureType("sacred.stupa", "Domed shrine", "A white dome under a golden spire. People walk round it, turn the wheels and tie up flags.", Stupa)
				.Size(20f, 20f, 13f).Budget(110000, 14).Walked()
				.Tick("Wheels", true, "Prayer wheels along the terrace.")
				.Tick("Flags", true, "Strings of flags from the spire."));
			list.Add(new StructureType("sacred.fire-temple", "Fire temple", "Four great arches carry a dome over a fire that has never gone out.", FireTemple)
				.Size(16f, 16f, 11f).Budget(90000, 12).Walked());
			list.Add(new StructureType("sacred.talan", "Tree sanctuary", "A platform high round a tree older than the realm, a stair winding up its trunk, a small shrine among the boughs.", Talan)
				.InPlaceOf("Talan").Size(21f, 21f, 21f).Budget(120000, 17).Walked());
			list.Add(new StructureType("sacred.stave-church", "Stave church", "Dark timber in steep tiers, dragons at the ends of its ridges, the old gods carved round its door.", StaveChurch)
				.Size(16f, 22f, 20f).Budget(150000, 17).Walked());
		}

		private static void Temple(StructureBuild b)
		{
			int along = b.Whole("Along");
			MonumentsPart shaft = new[] { MonumentsPart.ShaftPlain, MonumentsPart.ShaftFluted, MonumentsPart.ShaftTwisted, MonumentsPart.ShaftEight, MonumentsPart.ShaftCarved }[b.Whole("Columns")];
			MonumentsPart head = b.Random.Pick(MonumentsPart.HeadPlain, MonumentsPart.HeadScroll, MonumentsPart.HeadLeaf);
			const float tall = 4.2f, thick = 1.25f;
			// Five columns wide, on a lattice of 3 m; the cella inside is three cells wide.
			const int across = 5;
			float x = (across - 1) * 1.5f, z = (along - 1) * 1.5f;
			int steps = 3;
			float top = steps * 0.4f;
			for (int i = 0; i < steps; i++)
			{
				int grow = (steps - 1 - i) * 1;
				float w = x * 2f + 2.4f + grow, d = z * 2f + 2.4f + grow;
				using (b.At(0f, i * 0.4f, 0f))
				{
					foreach (int k in new[] { -1, 1 })
					{
						b.Run(MonumentsPart.PlatformEdge, V(-k * w * 0.5f, 0f, k * d * 0.5f), V(k * w * 0.5f, 0f, k * d * 0.5f));
						b.Run(MonumentsPart.PlatformEdge, V(k * w * 0.5f, 0f, k * d * 0.5f), V(k * w * 0.5f, 0f, -k * d * 0.5f));
					}
					for (int c = 0; c < 4; c++) b.Add(MonumentsPart.PlatformCorner, c % 2 == 0 ? V(c == 0 ? w * 0.5f : -w * 0.5f, 0f, c == 0 ? d * 0.5f : -d * 0.5f) : V(c == 1 ? w * 0.5f : -w * 0.5f, 0f, c == 1 ? -d * 0.5f : d * 0.5f), c * 90f);
				}
			}
			// The floor, in cells of 2 m stretched to fit.
			float fw = x * 2f + 2.4f, fd = z * 2f + 2.4f;
			int nx = (int)Math.Round(fw / 2f), nz = (int)Math.Round(fd / 2f);
			for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) b.Add(PieceRole.Floor, V((i + 0.5f) * fw / nx - fw * 0.5f, top, (k + 0.5f) * fd / nz - fd * 0.5f), 0f, Facing.Stone, V(fw / nx / 2f, 1f, fd / nz / 2f));
			b.Steps(V(0f, 0f, z + 2.2f + StructureBuild.StairRun(top) - 0.9f), 0f, top, 3.6f);
			float beam = 0f;
			for (int i = 0; i < across; i++) for (int k = -1; k <= 1; k += 2) beam = MonumentsTypes.Pillar(b, V(-x + i * 3f, top, k * z), shaft, head, tall, thick);
			for (int i = 1; i < along - 1; i++) for (int k = -1; k <= 1; k += 2) MonumentsTypes.Pillar(b, V(k * x, top, -z + i * 3f), shaft, head, tall, thick);
			b.Run(MonumentsPart.Entablature, V(-x, beam, z), V(x, beam, z), 3f);
			b.Run(MonumentsPart.Entablature, V(x, beam, z), V(x, beam, -z), 3f);
			b.Run(MonumentsPart.Entablature, V(x, beam, -z), V(-x, beam, -z), 3f);
			b.Run(MonumentsPart.Entablature, V(-x, beam, -z), V(-x, beam, z), 3f);
			for (int c = 0; c < 4; c++) b.Add(MonumentsPart.EntablatureEnd, V(c == 0 || c == 1 ? x : -x, beam, c == 0 || c == 3 ? z : -z), c * 90f);
			float eaves = beam + MonumentsParts.BeamHigh;
			// The roof: its gables are the carved ones.
			int rw = (int)Math.Round((x * 2f + 1f) / 2f), rd = (int)Math.Round((z * 2f + 1f) / 2f);
			b.Roof(V(0f, eaves, 0f), rw + rw % 2, rd, RoofForm.Gable, 0.42f, Facing.Shingle, false, Facing.Stone);
			for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.Pediment, V(0f, eaves, k * (z + 0.35f)), k > 0 ? 0f : 180f, Facing.Any, V((x * 2f + 1.6f) / PedimentWide, (x * 2f + 1.6f) / PedimentWide, 1f));
			// The room of the god.
			int deep = Math.Max(3, (int)((z * 2f - 4f) / 2f));
			float back = -z + 1.7f + deep;
			b.Room(V(0f, top, back), 3, deep, "#D#", new string('#', deep), "###", new string('#', deep), Facing.Stone, false, false);
			b.Storey = 1;
			b.Room(V(0f, top + StructureBuild.High, back), 3, deep, null, Lights(deep), null, Lights(deep), Facing.Stone, false, false);
			b.Storey = 0;
			float end = back - deep + 1.6f;
			b.Add(MonumentsPart.PlinthSquare, V(0f, top, end), 0f, Facing.Any, V(1.25f, 0.8f, 1.05f));
			float stand = top + MonumentsParts.PlinthHigh * 0.8f;
			switch (b.Choice("God"))
			{
				case "Bearded god": b.Add(MonumentsPart.StatueGod, V(0f, stand, end), 0f, Facing.Any, V(1.5f)); break;
				case "Goddess": b.Add(MonumentsPart.StatueGoddess, V(0f, stand, end), 0f, Facing.Any, V(1.5f)); break;
				case "Winged guardian": b.Add(MonumentsPart.StatueAngel, V(0f, stand, end), 0f, Facing.Any, V(1.4f)); break;
				case "Dragon": b.Add(MonumentsPart.StatueDragon, V(0f, stand, end), 0f, Facing.Any, V(0.7f)); break;
				default: b.Add(SacredPart.SunDisc, V(0f, stand + 0.80f, end), 0f, Facing.Any, V(1.6f)); break;
			}
			Altar(b, V(0f, top, end + 1.9f), b.Random.Pick("Slab", "Fire"));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Brazier, V(k * 2.2f, top, end + 1.7f));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Brazier, V(k * 1.5f, top, back + deep + 0.9f));
			b.Street(V(0f, 0f, z + 6f));
			b.Goal("Between the columns", V(-x + 1.3f, top, 0f));
			b.Goal("Before the god", V(-1.6f, top, end + 2.9f));
		}

		internal const float PedimentWide = 6.6f;

		private static string Lights(int count)
		{
			var letters = new char[count];
			for (int i = 0; i < count; i++) letters[i] = i % 2 == 1 ? 's' : '#';
			return new string(letters);
		}

		private static void Pagoda(StructureBuild b)
		{
			int roofs = b.Whole("Roofs");
			MonumentsTypes.Platform(b, Vector3.zero, 10, 10);
			b.Steps(V(0f, 0f, 5.6f), 0f, 0.4f, 2.4f);
			const float up = 0.4f;
			// The ground floor: posts all round, screens on three sides, open to the street.
			for (int i = 0; i < 4; i++)
			{
				b.Add(SacredPart.PavilionPost, StructureMath.Turn(V(3f, up, 3f), i * 90f));
				for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.PavilionPost, StructureMath.Turn(V(k * 1f, up, 3f), i * 90f));
				if (i == 0)
				{
					for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.PavilionScreen, V(k * 2f, up, 3f), 0f);
					continue;
				}
				for (int k = -1; k <= 1; k++) b.Add(SacredPart.PavilionScreen, StructureMath.Turn(V(k * 2f, up, 3f), i * 90f), i * 90f);
			}
			b.Cells(PieceRole.Ceiling, -3f, -3f, 3, 3, up + StructureBuild.High);
			float y = up + StructureBuild.High, scale = 1.72f;
			for (int i = 0; i < roofs; i++)
			{
				b.Add(SacredPart.EaveTier, V(0f, y, 0f), 0f, Facing.Any, V(scale, 1f, scale));
				y += 1.35f;
				if (i == roofs - 1) break;
				scale *= 0.86f;
				b.Add(SacredPart.TierHall, V(0f, y - 0.02f, 0f), 0f, Facing.Any, V(scale, 1f, scale));
				y += 1.98f;
			}
			b.Add(SacredPart.StupaSpire, V(0f, y - 0.35f, 0f), 0f, Facing.Any, V(scale * 0.95f, 0.9f, scale * 0.95f));
			b.Add(SacredPart.TierHall, V(0f, y - 0.9f, 0f), 0f, Facing.Any, V(scale * 0.6f, 0.45f, scale * 0.6f));
			Altar(b, V(0f, up, -1.9f), "Sun");
			b.Add(SacredPart.IncenseBowl, V(0f, up, -0.2f), 0f, Facing.Any, V(0.7f));
			for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Candles, V(k * 2.1f, up, -2.1f));
			for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.StatueLionSitting, V(k * 2.4f, up, 4.2f), 0f, Facing.Any, V(0.62f));
			b.Street(V(0f, 0f, 8f));
			b.Goal("Before the altar", V(1.3f, up, 0.6f));
			b.Goal("Behind the tower", V(0f, up, -4.1f));
		}

		private static void Stupa(StructureBuild b)
		{
			MonumentsTypes.Platform(b, Vector3.zero, 16, 16);
			MonumentsTypes.Platform(b, Vector3.zero, 12, 12, 0.4f);
			for (int i = 0; i < 4; i++)
			{
				Vector3 foot = StructureMath.Turn(V(0f, 0f, 8.6f), i * 90f), next = StructureMath.Turn(V(0f, 0.4f, 6.6f), i * 90f);
				b.Steps(foot, i * 90f, 0.4f, 2.4f);
				b.Steps(next, i * 90f, 0.4f, 2.4f);
				b.Add(PieceRole.Brazier, StructureMath.Turn(V(5.2f, 0.8f, 5.2f), i * 90f));
			}
			b.Add(SacredPart.StupaDome, V(0f, 0.8f, 0f), 0f, Facing.Any, V(1.18f));
			float top = 0.8f + 4.08f * 1.18f;
			b.Add(SacredPart.StupaSpire, V(0f, top, 0f), 0f, Facing.Any, V(1.18f));
			if (b.Tick("Wheels"))
			{
				for (int i = 0; i < 4; i++)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						using (b.At(StructureMath.Turn(V(k * 4.6f, 0.4f, 6.9f), i * 90f), i * 90f))
						{
							b.Add(SacredPart.WheelRail, Vector3.zero, 0f, Facing.Any, V(1f, 0.9f, 0.9f));
							for (int w = -1; w <= 1; w++) b.Turning(SacredPart.PrayerWheel, V(w * 0.6f, 0.62f, 0f), 0f, V(0f, 1f, 0f), b.Random.Chance(0.3f) ? 25f : 0.5f, Facing.Any, V(0.92f));
						}
					}
				}
			}
			if (b.Tick("Flags"))
			{
				for (int i = 0; i < 8; i++)
				{
					float yaw = 22.5f + i * 45f;
					b.Swaying(SacredPart.PrayerFlags, StructureMath.Turn(V(4.4f, 0f, 0f), yaw) + V(0f, top + 3.2f, 0f), yaw, 1.2f, V(1f, 0f, 0f), 0.35f, Facing.Any, V(1.42f, 2.6f, 1f));
				}
			}
			b.Street(V(0f, 0f, 11f));
			b.Goal("On the terrace", V(0f, 0.8f, 5.0f));
			b.Goal("Behind the dome", V(0f, 0.8f, -5.0f));
		}

		private static void FireTemple(StructureBuild b)
		{
			MonumentsTypes.Platform(b, Vector3.zero, 12, 12);
			MonumentsTypes.Platform(b, Vector3.zero, 10, 10, 0.4f);
			for (int i = 0; i < 4; i++)
			{
				b.Steps(StructureMath.Turn(V(0f, 0f, 6.6f), i * 90f), i * 90f, 0.4f, 3f);
				b.Steps(StructureMath.Turn(V(0f, 0.4f, 5.6f), i * 90f), i * 90f, 0.4f, 3f);
				b.Add(PieceRole.Brazier, StructureMath.Turn(V(5.4f, 0.4f, 5.4f), i * 90f));
				// Four thick piers with a pointed arch between them.
				b.Add(SacredPart.PierSquare, StructureMath.Turn(V(3.1f, 0.8f, 3.1f), i * 90f), i * 90f, Facing.Any, V(2.0f, 1.61f, 2.0f));
				b.Add(MonumentsPart.ArchBay, StructureMath.Turn(V(0f, 0.8f, 3.1f), i * 90f), i * 90f, Facing.Any, V(0.78f, 0.736f, 0.6f));
			}
			float y = 0.8f + 5.15f;
			b.FlatRoof(V(0f, y, 0f), 4, 4, false, (i, k) => i > 0 && i < 3 && k > 0 && k < 3, true);
			b.Add(TombsPart.Dome, V(0f, y, 0f), 0f, Facing.Any, V(1.02f, 1.1f, 1.02f));
			b.Add(SacredPart.AltarFire, V(0f, 0.8f, 0f), 0f, Facing.Any, V(1.2f));
			b.Street(V(0f, 0f, 9f));
			b.Goal("Before the fire", V(0f, 0.8f, 1.9f));
			b.Goal("Behind it", V(0f, 0.8f, -4.3f));
		}

		private static void Talan(StructureBuild b)
		{
			b.Add(SacredPart.TalanTrunk, Vector3.zero, b.Random.Between(0f, 360f));
			b.Add(SacredPart.TalanCrown, V(0f, 14f, 0f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(1f, 1.2f)));
			// 26 steps wind up round the trunk; the last one is the edge of the platform, 5.4 m up.
			const float up = 5.4f, middle = 1.98f;
			b.RoundSteps(Vector3.zero, middle, 5.2f, 35f - 26f * StructureBuild.RoundStep(middle), true, 1.5f);
			b.Storey = 1;
			// Five cells by six; three stay open over the last turn of the stair, or a tall player would hit their head.
			b.Floor(-5f, -7f, 5, 6, up, Facing.Board, (i, k) => k == 4 && (i == 1 || i == 2) || k == 3 && i == 1);
			for (int x = -1; x <= 1; x += 2)
			{
				foreach (float z in new[] { -6.7f, -1f, 4.7f })
				{
					b.Add(PieceRole.DeckPost, V(x * 4.7f, 0f, z), x * 90f, Facing.Any, V(1.7f, (up - 0.2f) / 2.62f, 1.7f));
				}
			}
			foreach (float yaw in new[] { 62f, 118f, 152f }) b.Add(SacredPart.CliffTimbers, StructureMath.Turn(V(0f, up - 0.24f, 0.95f), yaw), yaw, Facing.Any, V(1f, 0.8f, 0.9f));
			b.Run(PieceRole.Rail, V(-5f, up, 5f), V(5f, up, 5f));
			b.Run(PieceRole.Rail, V(5f, up, 5f), V(5f, up, -7f));
			b.Run(PieceRole.Rail, V(5f, up, -7f), V(-5f, up, -7f));
			b.Run(PieceRole.Rail, V(-5f, up, -7f), V(-5f, up, 5f));
			b.Run(PieceRole.Rail, V(-3f, up, 3f), V(1f, up, 3f));
			b.Add(PieceRole.Rail, V(-3f, up, 2f), 90f);
			b.Add(PieceRole.Rail, V(-3f, up, 0f), 90f);
			b.Add(PieceRole.Rail, V(-2.1f, up, -1f), 0f, Facing.Any, V(0.9f, 1f, 1f));
			// The hut of whoever keeps the place, its door to the trunk.
			using (b.At(0f, up, -5f))
			{
				b.Room(Vector3.zero, 3, 2, "oD#", "o#", null, "#o", b.Is("jungle", "swamp") ? Facing.Reed : Facing.Board, false, false);
				b.Storey = 2;
				b.Roof(V(0f, StructureBuild.High, 0f), 3, 2, RoofForm.Hip, 1.15f, Facing.Any, true);
				b.Storey = 1;
				b.Add(PieceRole.Rug, V(0f, 0.01f, 0f));
				b.Add(SacredPart.Lectern, V(-2.2f, 0f, -0.9f), 60f);
				b.Add(TombsPart.Candles, V(2.2f, 0f, -1.3f));
			}
			b.Add(SacredPart.RuneStone, V(3.9f, up, -1.6f), -90f, Facing.Any, V(0.8f));
			b.Add(SacredPart.PostShrine, V(-4.2f, up, -1.5f), 90f, Facing.Any, V(0.95f));
			b.Storey = 0;
			for (int i = 0; i < 7; i++) b.Add(SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, 3.9f), 70f + i * 31f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.7f, 1.1f)));
			b.Street(V(0f, 0f, 8f));
			b.Goal("On the platform", V(3.2f, up, 2f));
			b.Goal("In the hut", V(0f, up, -4.6f));
		}

		// ── Lean-to roofs ──

		/// <summary>A slope against a wall: its eaves along the space's x at the point's height, 0.5 m out over +z, climbing towards −z. Lengths and runs are whole metres.</summary>
		internal static void Lean(StructureBuild b, Vector3 foot, float yaw, int length, int run, float pitch, Facing cover)
		{
			cover = b.Style.Covered(cover);
			var scale = V(1f, pitch, 1f);
			using (b.At(foot, yaw))
			{
				for (int i = 0; i < length; i++)
				{
					float x = (i + 0.5f) - length * 0.5f;
					b.Add(PieceRole.RoofEave, V(x, -0.5f * pitch, 0.25f), 0f, cover, scale);
					for (int r = 0; r < run; r++) b.Add(PieceRole.RoofSlope, V(x, r * pitch, -0.5f - r), 0f, cover, scale);
				}
			}
		}

		/// <summary>A skirt of roof all round a tall middle: eaves on a rectangle, whole metres, climbing inward for so many metres.</summary>
		internal static void Skirt(StructureBuild b, Vector3 middle, int wide, int deep, int run, float pitch, Facing cover)
		{
			cover = b.Style.Covered(cover);
			var scale = V(1f, pitch, 1f);
			for (int side = 0; side < 4; side++)
			{
				float half = (side % 2 == 0 ? wide : deep) * 0.5f, reach = (side % 2 == 0 ? deep : wide) * 0.5f;
				using (b.At(middle, side * 90f))
				{
					for (int i = 0; i < half * 2f; i++) b.Add(PieceRole.RoofEave, V(i + 0.5f - half, -0.5f * pitch, reach + 0.25f), 0f, cover, scale);
					b.Add(PieceRole.RoofHipEave, V(half + 0.25f, -0.5f * pitch, reach + 0.25f), 0f, cover, scale);
					for (int r = 0; r < run; r++)
					{
						for (float x = -half + r + 1.5f; x < half - r - 1f; x += 1f) b.Add(PieceRole.RoofSlope, V(x, r * pitch, reach - r - 0.5f), 0f, cover, scale);
						b.Add(PieceRole.RoofHip, V(half - r - 0.5f, r * pitch, reach - r - 0.5f), 0f, cover, scale);
					}
				}
			}
		}

		private static void StaveChurch(StructureBuild b)
		{
			// Aisles 2 m wide run all round a nave of 6 × 10 m whose walls stand on masts and rise out of the aisle's roof.
			const float up = 0.4f, low = 3f, pitch = 1.25f, high = up + low + 2f * pitch;
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			b.Steps(V(0f, 0f, 7.15f + StructureBuild.StairRun(up)), 0f, up, 2f);
			using (b.At(0f, up, 0f)) b.Foundation(5, 7);
			b.Floor(-5f, -7f, 5, 7, up, Facing.Board);
			void Ring(float x, float z, float y, float scale, bool door)
			{
				for (int side = 0; side < 4; side++)
				{
					float half = side % 2 == 0 ? x : z, reach = side % 2 == 0 ? z : x;
					using (b.At(V(0f, y, 0f), side * 90f))
					{
						for (float at = -half + 1f; at < half; at += 2f)
						{
							bool way = door && Math.Abs(at) < 0.1f && (side == 0 || side == 1);
							b.Add(way ? SacredPart.StaveDoor : SacredPart.StaveBay, V(at, 0f, reach), 0f, Facing.Any, V(1f, way ? 1f : scale, 1f));
						}
						b.Add(PieceRole.DeckPost, V(half, 0f, reach), 45f, Facing.Any, V(2.1f, 4f * scale / 2.6f, 2.1f));
					}
				}
			}
			Ring(5f, 7f, up, low / 4f, true);
			b.Steps(V(5.15f + StructureBuild.StairRun(up), 0f, 0f), 90f, up, 2f);
			Skirt(b, V(0f, up + low, 0f), 10, 14, 2, pitch, cover);
			// The doors stand higher than the eaves, each under a gable of its own.
			for (int side = 0; side < 2; side++)
			{
				float reach = side == 0 ? 7f : 5f;
				using (b.At(V(0f, up + 4f - 0.02f, 0f), side * 90f)) b.Roof(V(0f, 0f, reach - 0.4f), 1, 1, RoofForm.Gable, 1.5f, cover, false, Facing.Board);
				b.Add(SacredPart.DragonFinial, StructureMath.Turn(V(0f, up + 5.45f, reach + 0.6f), side * 90f), side * 90f, Facing.Any, V(0.55f));
			}
			// The masts and the high walls on them.
			for (int side = 0; side < 4; side++)
			{
				float half = side % 2 == 0 ? 3f : 5f, reach = side % 2 == 0 ? 5f : 3f;
				for (float at = -half; at < half - 0.1f; at += 2f) b.Add(PieceRole.DeckPost, StructureMath.Turn(V(at, up, reach), side * 90f), side * 90f + 180f, Facing.Any, V(1.6f, (high - up) / 2.6f, 1.6f));
			}
			Ring(3f, 5f, high - 0.35f, 0.62f, false);
			float eaves = high - 0.35f + 4f * 0.62f;
			b.Storey = 1;
			b.Roof(V(0f, eaves, 0f), 3, 5, RoofForm.Gable, 1.7f, cover, false, Facing.Board);
			float ridge = eaves + 3f * 1.7f;
			for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.DragonFinial, V(0f, ridge, k * 5.3f), k > 0 ? 0f : 180f, Facing.Any, V(0.95f));
			// A turret astride the ridge.
			for (int side = 0; side < 4; side++) b.Add(SacredPart.StaveBay, V(0f, ridge - 1.2f, 0f) + StructureMath.Turn(V(0f, 0f, 0.98f), side * 90f), side * 90f, Facing.Any, V(1f, 0.62f, 1f));
			b.Roof(V(0f, ridge + 1.28f, 0f), 1, 1, RoofForm.Hip, 3.2f, cover);
			b.Storey = 0;
			// Inside: benches along the walls, idols and an altar at the far end.
			Altar(b, V(0f, up, -3.6f), b.Random.Pick("Slab", "Fire"));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(SacredPart.IdolWood, V(k * 1.9f, up, -4.1f), -k * 12f, Facing.Any, V(0.95f));
				for (int i = 0; i < 3; i++) b.Add(PieceRole.Pew, V(k * 1.7f, up, 2.7f - i * 1.3f), 180f, Facing.Any, V(0.85f, 1f, 1f));
				b.Add(PieceRole.Brazier, V(k * 2.2f, up, -1.6f), 0f, Facing.Any, V(0.8f));
			}
			b.Street(V(0f, 0f, 10f));
			b.Goal("Before the altar", V(0f, up, -1.9f));
			b.Goal("In the aisle", V(-4f, up, -5.5f));
		}
	}
}
