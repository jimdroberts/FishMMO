using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Statues, pillars, obelisks, arches.</summary>
	internal static partial class MonumentsTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Pillars(list);
			StatueTypes(list);
			GreatTypes(list);
			RockTypes(list);
			Greens(list);
		}

		internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		internal static Vector3 V(float s) => new Vector3(s, s, s);

		/// <summary>Square steps round a middle; returns how high the top lies.</summary>
		internal static float Stage(StructureBuild b, Vector3 at, float half, int steps, float each = 0.35f, bool round = false)
		{
			for (int i = 0; i < steps; i++)
			{
				float r = half + each * (steps - 1 - i);
				b.Add(round ? MonumentsPart.StepRound : MonumentsPart.StepSquare, at + V(0f, i * 0.2f, 0f), round ? i * 17f : i % 2 * 90f, Facing.Any, V(r, 1f, r));
			}
			return at.y + steps * 0.2f;
		}

		// ── Pillars ──

		private static readonly string[] Shafts = { "Plain", "Fluted", "Twisted", "Eight sides", "Carved belts", "Serpent" };
		private static readonly MonumentsPart[] ShaftParts = { MonumentsPart.ShaftPlain, MonumentsPart.ShaftFluted, MonumentsPart.ShaftTwisted, MonumentsPart.ShaftEight, MonumentsPart.ShaftCarved, MonumentsPart.ShaftSerpent };
		private static readonly string[] Heads = { "Plain", "Scrolls", "Leaves", "Lotus" };
		private static readonly MonumentsPart[] HeadParts = { MonumentsPart.HeadPlain, MonumentsPart.HeadScroll, MonumentsPart.HeadLeaf, MonumentsPart.HeadLotus };

		/// <summary>A whole column; returns the height of its top.</summary>
		internal static float Pillar(StructureBuild b, Vector3 at, MonumentsPart shaft, MonumentsPart head, float tall = 3f, float thick = 1f, float yaw = 0f)
		{
			float t = thick, y = at.y;
			b.Add(MonumentsPart.ColumnFoot, at, yaw, Facing.Any, V(t));
			y += MonumentsParts.FootHigh * t;
			b.Add(shaft, V(at.x, y, at.z), yaw, Facing.Any, V(t, tall / MonumentsParts.ShaftHigh, t));
			y += tall;
			b.Add(head, V(at.x, y, at.z), yaw, Facing.Any, V(t));
			return y + MonumentsParts.HeadHigh * t;
		}

		private static void Pillars(List<StructureType> list)
		{
			list.Add(new StructureType("monument.column", "Column", "One column on its step, alone in a square or at a crossroads, with something on top or nothing.", Column)
				.InPlaceOf("Column").Size(4f, 4f, 9f).Budget(13000, 5)
				.Choice("Shaft", Shafts, -1, "What the stone is cut into.")
				.Choice("Head", Heads, -1, "The head under the slab.")
				.Choice("On top", new[] { "Nothing", "Stone ball", "Fire bowl", "Eagle" }, -1, "What the column carries.")
				.Number("Height", 2.4f, 4.5f, 0f, "Of the shaft, metres. 0 lets the seed choose."));
			list.Add(new StructureType("monument.victory-column", "Victory column", "A huge column with a war told round it in a ribbon of pictures, a statue high on top.", VictoryColumn)
				.Size(9f, 9f, 22f).Budget(24000, 5)
				.Choice("On top", new[] { "Warrior", "Winged guardian", "King", "Eagle" }, -1, "Who stands on it.")
				.Whole("Steps", 2, 5, 0, "Steps round the foot."));
			list.Add(new StructureType("monument.colonnade", "Colonnade", "A paved walk between columns that carry a stone beam, open to the sky.", Colonnade)
				.Size(9f, 30f, 7f).Budget(155000, 7).Walked()
				.Whole("Bays", 3, 8, 0, "Bays along it, 3 m each.")
				.Choice("Shaft", Shafts, -1, "What the stone is cut into.")
				.Choice("Head", Heads, -1, "The head under the slab.")
				.Tick("Both sides", true, "Columns on both sides of the walk, or on one."));
			list.Add(new StructureType("monument.rotunda", "Rotunda", "Eight columns in a ring under a stone beam, with or without a roof, something precious in its middle.", Rotunda)
				.Size(13f, 13f, 11f).Budget(85000, 8).Walked()
				.Choice("Shaft", Shafts, -1, "What the stone is cut into.")
				.Choice("Middle", new[] { "Statue", "Fire", "Bowl of water", "Sundial" }, -1, "What stands inside.")
				.Tick("Roof", true, "A cone of tiles over the ring."));
			list.Add(new StructureType("monument.arch", "Triumphal arch", "A great arch over a street, carved from top to bottom.", Arch)
				.Size(20f, 7f, 15f).Budget(110000, 6).Walked()
				.Choice("Passages", new[] { "One", "Three" }, -1, "One great passage, or two small ones beside it.")
				.Choice("On top", new[] { "Nothing", "Rider", "Lions", "Eagle" }, -1, "What stands on the attic."));
			list.Add(new StructureType("monument.obelisk", "Obelisk", "A tall needle of one stone, with signs cut down its sides.", ObeliskType)
				.InPlaceOf("Obelisk").Size(8f, 8f, 13f).Budget(14000, 5)
				.Number("Height", 5f, 11f, 0f, "Metres. 0 lets the seed choose.")
				.Tick("Lions", false, "Four small lions lie at the corners."));
			list.Add(new StructureType("monument.stele", "Stele", "An upright slab that tells what happened here.", Stele)
				.Size(4f, 3f, 5f).Budget(5000, 4)
				.Number("Height", 1.6f, 3.6f, 0f, "Metres. 0 lets the seed choose.")
				.Whole("Steps", 0, 2, 0, "Steps under it. 0 lets the seed choose."));
		}

		private static void Column(StructureBuild b)
		{
			float y = Stage(b, Vector3.zero, 0.75f, 1 + b.Random.Range(2));
			float top = Pillar(b, V(0f, y, 0f), ShaftParts[b.Whole("Shaft")], HeadParts[b.Whole("Head")], b.Number("Height"), 1f, b.Random.Range(4) * 90f);
			switch (b.Choice("On top"))
			{
				case "Stone ball": b.Add(TombsPart.Urn, V(0f, top, 0f), 0f, Facing.Any, V(1.25f)); break;
				case "Fire bowl": b.Add(PieceRole.Brazier, V(0f, top, 0f)); break;
				case "Eagle": b.Add(MonumentsPart.Emblem, V(0f, top, 0f), 0f, Facing.Any, V(0.8f)); break;
			}
		}

		private static void VictoryColumn(StructureBuild b)
		{
			float y = Stage(b, Vector3.zero, 2.0f, b.Whole("Steps"), 0.4f);
			const float big = 2.6f;
			b.Add(MonumentsPart.PlinthSquare, V(0f, y, 0f), 0f, Facing.Any, V(2.7f, 1.7f, 2.7f));
			y += MonumentsParts.PlinthHigh * 1.7f;
			b.Add(MonumentsPart.ColumnFoot, V(0f, y, 0f), 0f, Facing.Any, V(big, 1.8f, big));
			y += MonumentsParts.FootHigh * 1.8f;
			b.Add(MonumentsPart.ShaftSpiral, V(0f, y, 0f), b.Random.Range(8) * 45f, Facing.Any, V(big, big, big));
			y += MonumentsParts.ShaftHigh * big;
			b.Add(b.Random.Chance(0.5f) ? MonumentsPart.HeadPlain : MonumentsPart.HeadLeaf, V(0f, y, 0f), 0f, Facing.Any, V(big, big * 0.8f, big));
			y += MonumentsParts.HeadHigh * big * 0.8f;
			b.Add(MonumentsPart.PlinthRound, V(0f, y, 0f), 0f, Facing.Any, V(1.1f, 0.6f, 1.1f));
			y += MonumentsParts.PlinthHigh * 0.6f;
			switch (b.Choice("On top"))
			{
				case "Warrior": b.Add(MonumentsPart.StatueWarrior, V(0f, y, 0f), 0f, Facing.Any, V(1.3f)); break;
				case "Winged guardian": b.Add(MonumentsPart.StatueAngel, V(0f, y, 0f), 0f, Facing.Any, V(1.3f)); break;
				case "King": b.Add(MonumentsPart.StatueKing, V(0f, y, 0f), 0f, Facing.Any, V(1.3f)); break;
				default: b.Add(MonumentsPart.Emblem, V(0f, y, 0f), 0f, Facing.Any, V(1.9f)); break;
			}
		}

		/// <summary>A paved platform 0.4 high: its edge of stone blocks, floor cells inside. Wide and deep are even metres.</summary>
		internal static void Platform(StructureBuild b, Vector3 middle, int wide, int deep, float y = 0f)
		{
			using (b.At(middle + V(0f, y, 0f)))
			{
				float x = wide * 0.5f, z = deep * 0.5f;
				b.Run(MonumentsPart.PlatformEdge, V(-x, 0f, z), V(x, 0f, z));
				b.Run(MonumentsPart.PlatformEdge, V(x, 0f, z), V(x, 0f, -z));
				b.Run(MonumentsPart.PlatformEdge, V(x, 0f, -z), V(-x, 0f, -z));
				b.Run(MonumentsPart.PlatformEdge, V(-x, 0f, -z), V(-x, 0f, z));
				for (int i = 0; i < 4; i++) b.Add(MonumentsPart.PlatformCorner, StructureMath.Turn(i % 2 == 0 ? V(x, 0f, z) : V(z, 0f, x), i * 90f), i * 90f);
				if (wide > 2 && deep > 2) b.Floor(-x, -z, wide / 2, deep / 2, 0.4f, Facing.Stone);
			}
		}

		private static void Colonnade(StructureBuild b)
		{
			int bays = b.Whole("Bays"), length = (int)Math.Ceiling(bays * 3f / 2f) * 2 + 2;
			float bay = (length - 2f) / bays, shaft = 3f;
			bool both = b.Tick("Both sides");
			MonumentsPart part = ShaftParts[b.Whole("Shaft")], head = HeadParts[b.Whole("Head")];
			Platform(b, Vector3.zero, 6, length);
			b.Steps(V(0f, 0f, length * 0.5f + 0.6f), 0f, 0.4f, 2.6f);
			b.Steps(V(0f, 0f, -length * 0.5f - 0.6f), 180f, 0.4f, 2.6f);
			float top = 0f, z0 = (length - 2f) * 0.5f;
			for (int side = -1; side <= 1; side += 2)
			{
				if (!both && side > 0) continue;
				float x = side * 2.2f;
				// Serpents and carved belts are for every second column: a whole row of them would tire the eye.
				for (int i = 0; i <= bays; i++) top = Pillar(b, V(x, 0.4f, z0 - bay * i), i % 2 == 1 && (part == MonumentsPart.ShaftSerpent || part == MonumentsPart.ShaftCarved) ? MonumentsPart.ShaftEight : part, head, shaft, 0.95f, side > 0 ? 90f : -90f);
				Vector3 a = V(x, top, z0), c = V(x, top, -z0);
				b.Run(MonumentsPart.Entablature, side > 0 ? a : c, side > 0 ? c : a);
				b.Add(MonumentsPart.EntablatureEnd, a, 0f);
				b.Add(MonumentsPart.EntablatureEnd, c, 0f);
			}
			if (!both)
			{
				// The open side has seats, and small statues look across the walk.
				for (int i = 0; i <= bays; i += 2) b.Add(MonumentsPart.PlinthSquare, V(2.2f, 0.4f, z0 - bay * i), 270f, Facing.Any, V(0.75f, 0.75f, 0.75f));
				for (int i = 0; i <= bays; i += 2) b.Add(b.Random.Pick(MonumentsPart.StatueGod, MonumentsPart.StatueGoddess, MonumentsPart.StatueSaint, MonumentsPart.Bust), V(2.2f, 0.4f + 0.9f, z0 - bay * i), 270f, Facing.Any, V(0.8f));
			}
			b.Goal("the far end", V(0f, 0.4f, -length * 0.5f + 0.8f));
			b.Goal("the middle", V(0f, 0.4f, 0f));
		}

		private static void Rotunda(StructureBuild b)
		{
			const float r = 3.6f;
			MonumentsPart part = ShaftParts[b.Whole("Shaft")], head = HeadParts[b.Random.Range(4)];
			float y = Stage(b, Vector3.zero, 4.5f, 3, 0.4f, true), top = 0f;
			for (int i = 0; i < 8; i++) top = Pillar(b, StructureMath.Turn(V(0f, y, r), i * 45f + 22.5f), i % 2 == 1 && part == MonumentsPart.ShaftSerpent ? MonumentsPart.ShaftPlain : part, head, 3f, 0.95f, i * 45f + 22.5f);
			// The beam runs from column to column in eight straight lengths; a block covers every mitre.
			for (int i = 0; i < 8; i++)
			{
				Vector3 a = StructureMath.Turn(V(0f, top, r), i * 45f - 22.5f), c = StructureMath.Turn(V(0f, top, r), i * 45f + 22.5f);
				b.Run(MonumentsPart.Entablature, a, c, (c - a).magnitude);
				b.Add(MonumentsPart.EntablatureEnd, c, i * 45f + 22.5f, Facing.Any, V(1f, 1.004f, 1f));
			}
			if (b.Tick("Roof")) b.ConeRoof(V(0f, top + MonumentsParts.BeamHigh - 0.05f, 0f), r + 0.55f, 2.2f + 0.8f * b.Pitch);
			switch (b.Choice("Middle"))
			{
				case "Statue":
					b.Add(MonumentsPart.PlinthRound, V(0f, y, 0f));
					b.Add(b.Random.Pick(MonumentsPart.StatueGod, MonumentsPart.StatueGoddess, MonumentsPart.StatueAngel, MonumentsPart.StatueKing), V(0f, y + MonumentsParts.PlinthHigh, 0f), 0f, Facing.Any, V(0.95f));
					break;
				case "Fire":
					b.Add(MonumentsPart.PlinthRound, V(0f, y, 0f), 0f, Facing.Any, V(1.1f, 0.6f, 1.1f));
					b.Add(PieceRole.Brazier, V(0f, y + 0.72f, 0f), 0f, Facing.Any, V(1.2f));
					break;
				case "Bowl of water": b.Add(MonumentsPart.FountainBowl, V(0f, y, 0f), 0f, Facing.Any, V(0.85f)); break;
				default:
					b.Add(MonumentsPart.StepRound, V(0f, y, 0f), 0f, Facing.Any, V(0.9f, 1f, 0.9f));
					b.Add(MonumentsPart.Sundial, V(0f, y + 0.2f, 0f));
					break;
			}
			b.Goal("inside the ring", V(0f, y, 1.9f));
		}

		private static void Arch(StructureBuild b)
		{
			bool three = b.Choice("Passages") == "Three";
			const float bay = 6.4f, side = 3.6f, pier = 1.2f, tall = 7f;
			b.Add(MonumentsPart.ArchBay, Vector3.zero);
			var piers = new List<float> { bay * 0.5f + pier * 0.5f };
			if (three)
			{
				for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.ArchSide, V(k * (bay * 0.5f + pier + side * 0.5f), 0f, 0f));
				piers.Add(bay * 0.5f + pier + side + pier * 0.5f);
			}
			MonumentsPart shaft = b.Random.Pick(MonumentsPart.ShaftFluted, MonumentsPart.ShaftPlain, MonumentsPart.ShaftTwisted, MonumentsPart.ShaftFluted), head = b.Random.Pick(MonumentsPart.HeadLeaf, MonumentsPart.HeadScroll);
			foreach (float x in piers)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(MonumentsPart.ArchPier, V(k * x, 0f, 0f));
					for (int f = -1; f <= 1; f += 2)
					{
						// The column stands free before the pier and carries a piece of the beam that breaks forward over it.
						float top = Pillar(b, V(k * x, 1.40f, f * 1.86f), shaft, head, tall - 1.40f - 0.88f * 0.9f - 0.02f, 0.9f, f > 0 ? 0f : 180f);
						b.Add(MonumentsPart.EntablatureEnd, V(k * x, top - 0.02f, f * 1.72f), 0f, Facing.Any, V(1f, 1f, 1.05f));
					}
				}
			}
			float half = piers[piers.Count - 1] + pier * 0.5f, attic = tall + 0.72f;
			for (int f = 0; f < 2; f++)
			{
				float z = f == 0 ? 0.98f : -0.98f;
				b.Run(MonumentsPart.Entablature, V(f == 0 ? -half : half, tall - 0.02f, z), V(f == 0 ? half : -half, tall - 0.02f, z));
			}
			for (int k = -1; k <= 1; k += 2) b.Run(MonumentsPart.Entablature, V(k * (half - 0.42f), tall - 0.022f, k * 1.0f), V(k * (half - 0.42f), tall - 0.022f, k * -1.0f), 2f);
			float wide = half * 2f - 0.2f;
			b.Add(MonumentsPart.ArchAttic, V(0f, attic - 0.04f, 0f), 0f, Facing.Any, V(wide / 6.4f, 1f, 1f));
			float roof = attic + 1.74f;
			switch (b.Choice("On top"))
			{
				case "Rider": b.Add(MonumentsPart.StatueRider, V(0f, roof, 0f), 0f, Facing.Any, V(1.15f)); break;
				case "Eagle": b.Add(MonumentsPart.Emblem, V(0f, roof, 0f), 0f, Facing.Any, V(2f)); break;
				case "Lions":
					for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.StatueLion, V(k * (half - 1.4f), roof, 0f), 0f, Facing.Any, V(1.2f));
					break;
			}
			b.Goal("behind the arch", V(0f, 0f, -3.4f));
			b.Street(V(0f, 0f, 5f));
		}

		private static void ObeliskType(StructureBuild b)
		{
			float size = b.Number("Height") / 8.4f, y = Stage(b, Vector3.zero, 1.25f * size, 2 + b.Random.Range(2), 0.4f);
			b.Add(MonumentsPart.Obelisk, V(0f, y, 0f), b.Random.Range(4) * 90f, Facing.Any, V(size));
			if (!b.Tick("Lions")) return;
			for (int i = 0; i < 4; i++) b.Add(MonumentsPart.StatueLion, StructureMath.Turn(V(0f, 0.09f * 0.55f, 1.25f * size + 1.55f), i * 90f), i * 90f, Facing.Any, V(0.55f));
		}

		private static void Stele(StructureBuild b)
		{
			float y = Stage(b, Vector3.zero, 0.95f, Math.Max(1, b.Whole("Steps")), 0.35f), size = b.Number("Height") / 2.5f;
			b.Add(MonumentsPart.Stele, V(0f, y, 0f), 0f, Facing.Any, V(size));
		}
	}
}
