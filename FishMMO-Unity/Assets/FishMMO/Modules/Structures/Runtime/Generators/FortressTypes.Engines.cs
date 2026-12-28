using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Engines, each with what its crew needs beside it. They shoot towards +z.</summary>
	internal static partial class FortressTypes
	{
		private static void Engines(List<StructureType> list)
		{
			list.Add(new StructureType("fort.trebuchet", "Trebuchet", "The great engine of a siege: a beam as long as a mast, a box of rocks on its short end, stones ready beside it.", Trebuchet)
				.Choice("Beam", new[] { "Drawn", "After the shot" }, -1, "Held down and loaded, or standing up with the sling hanging from it.")
				.Tick("Camp", true, "Stones, barrels, tools and a screen for its crew.")
				.Size(16f, 17f, 12.5f).Budget(45000));
			list.Add(new StructureType("fort.mangonel", "Mangonels", "Low engines on wheels that throw a stone the size of a head.", b => Battery(b, FortressPart.Mangonel, 3.6f))
				.Whole("Count", 1, 4, 0, "How many stand in the row. 0 lets the seed choose.")
				.Tick("Screens", true, "Mantlets and earth-filled baskets in front of them.")
				.Size(18f, 11f, 4f).Budget(70000));
			list.Add(new StructureType("fort.ballista", "Ballistas", "Great crossbows on stands, with bolts at hand.", b => Battery(b, FortressPart.Ballista, 3.4f))
				.Whole("Count", 1, 4, 0, "How many stand in the row. 0 lets the seed choose.")
				.Tick("Screens", true, "Mantlets and earth-filled baskets in front of them.")
				.Size(18f, 11f, 4f).Budget(70000));
			list.Add(new StructureType("fort.ram", "Battering ram", "An iron head on a hanging tree trunk, under a shed on wheels that keeps the arrows off.", Ram)
				.Tick("Swinging", true, "The ram swings. Off when nobody is at it.")
				.Size(7f, 10f, 4.5f).Budget(20000));
			list.Add(new StructureType("fort.siege-tower", "Siege tower", "A tower on wheels, hung with wet hides, stairs inside and a bridge to let down on the wall.", SiegeTower)
				.Whole("Floors", 2, 4, 0, "Storeys up to the bridge. 0 lets the seed choose.")
				.Choice("Top", new[] { "Roof", "Archers' platform" }, -1, "What is over the bridge.")
				.Size(8f, 9.5f, 21f).Budget(70000).Walked());
		}

		private static void Trebuchet(StructureBuild b)
		{
			bool shot = b.Choice("Beam") == "After the shot";
			b.Add(FortressPart.TrebuchetFrame, Vector3.zero);
			b.Add(FortressPart.TrebuchetArm, V(0f, 5f, 0f), 0f, shot ? Facing.Board : Facing.Timber);
			if (!b.Tick("Camp")) return;
			float side = b.Chance(0.5f) ? 1f : -1f;
			b.Add(FortressPart.StoneShot, side * 3.6f, 0f, -2.6f, b.Random.Range(360));
			b.Add(FortressPart.StoneShot, side * 3.9f, 0f, -4.3f, b.Random.Range(360));
			if (b.Chance(0.6f)) b.Add(FortressPart.StoneShot, side * 5.2f, 0f, -3.4f, b.Random.Range(360));
			b.Add(WallsPart.Mantlet, side * -2.1f, 0f, 6.2f, side * -7f);
			b.Add(WallsPart.Mantlet, side * 0.6f, 0f, 6.8f, side * 3f);
			if (b.Chance(0.6f)) b.Add(WallsPart.Mantlet, side * 3.3f, 0f, 6.3f, side * 12f);
			b.Add(PieceRole.Barrel, side * -3.7f, 0f, -3.2f, b.Random.Range(360));
			b.Add(PieceRole.Barrel, side * -4.4f, 0f, -2.6f, b.Random.Range(360));
			b.Add(PieceRole.Crate, side * -3.9f, 0f, -4.3f, b.Random.Range(30) - 15f);
			b.Add(PieceRole.Timbers, side * -5.2f, 0f, 1.2f, 80f + b.Random.Range(20));
			b.Add(FortressPart.Standard, side * -2.6f, 0f, 4.6f, 180f);
			// A spare wheel stands against the crate, sunk a little into the ground.
			b.Add(FortressPart.SiegeWheel, side * -3.9f, -0.1f, -4.92f, 90f + b.Random.Between(-6f, 6f));
		}

		/// <summary>Engines in a row, stones or bolts beside each, screens before them.</summary>
		private static void Battery(StructureBuild b, FortressPart engine, float apart)
		{
			int count = b.Whole("Count");
			bool bolts = engine == FortressPart.Ballista;
			for (int i = 0; i < count; i++)
			{
				float x = (i - (count - 1) * 0.5f) * apart + b.Random.Between(-0.15f, 0.15f), z = b.Random.Between(-0.3f, 0.3f);
				b.Add(engine, V(x, 0f, z), b.Random.Between(-7f, 7f));
				float side = x + apart * 0.5f;
				if (bolts)
				{
					b.Add(FortressPart.ArrowBin, side, 0f, z - 0.9f, b.Random.Range(360));
					if (b.Chance(0.5f)) b.Add(PieceRole.Crate, side - 0.1f, 0f, z - 1.9f, b.Random.Range(40) - 20f);
				}
				else b.Add(FortressPart.StoneShot, side, 0f, z - 2.1f, b.Random.Range(360));
				if (!b.Tick("Screens")) continue;
				b.Add(WallsPart.Mantlet, side - 0.1f, 0f, 3.1f + b.Random.Between(-0.2f, 0.2f), b.Random.Between(-6f, 6f));
			}
			float end = (count * 0.5f) * apart;
			if (b.Tick("Screens")) b.Add(WallsPart.Mantlet, -end, 0f, 3.1f, b.Random.Between(-10f, 4f));
			b.Add(PieceRole.Barrel, -end - 0.3f, 0f, -1.6f);
			b.Add(PieceRole.Bench, -end * 0.4f, 0f, -3.4f, 180f + b.Random.Between(-8f, 8f));
			b.Add(FortressPart.Standard, -end - 0.4f, 0f, 1.4f, 180f + b.Random.Between(-20f, 20f));
			if (b.Chance(0.6f)) b.Add(PieceRole.Brazier, end * 0.6f + 0.6f, 0f, -3.3f);
		}

		private static void Ram(StructureBuild b)
		{
			b.Add(FortressPart.RamShed, Vector3.zero);
			var hook = V(0f, 3.25f, 0f);
			if (b.Tick("Swinging")) b.Swaying(FortressPart.RamLog, hook, 0f, 9f, V(1f, 0f, 0f), 0.35f);
			else b.Add(FortressPart.RamLog, hook);
			b.Add(PieceRole.Barrel, 2.5f, 0f, -2.4f);
			if (b.Chance(0.5f)) b.Add(PieceRole.Barrel, 2.7f, 0f, -3.1f);
			if (b.Chance(0.5f)) b.Add(PieceRole.Sacks, -2.6f, 0f, -2.7f, 30f);
			b.Add(WallsPart.Mantlet, b.Chance(0.5f) ? 2.3f : -2.3f, 0f, 3.6f, b.Random.Between(-8f, 8f));
		}

		private static void SiegeTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			var foot = V(0f, Plinth, 0f);
			// The carriage: a frame of beams between four wheels a side.
			for (int k = -1; k <= 1; k += 2)
			{
				foreach (float z in new[] { -1.45f, 1.45f }) b.Add(FortressPart.SiegeWheel, k * 2.32f, 0f, z);
			}
			b.Add(PieceRole.WoodSteps, V(-1f, Plinth, -1.8f), 180f);
			for (int i = 0; i <= floors; i++)
			{
				b.Storey = i;
				Vector3 floor = foot + V(0f, i * High, 0f);
				// The stairs start round the front, so that the back stays open to come in by.
				bool turned = i % 2 == 0, top = i == floors;
				b.StairFloor(floor, 2, i == 0 ? 0 : turned ? 1 : 2, Facing.Board, !top);
				if (!top) b.DogLeg(floor, 2, turned, true);
				float to = top ? b.Choice("Top") == "Roof" ? 1f : 0.42f : 1f;
				var full = V(1f, to, 1f);
				using (b.At(floor))
				{
					for (int k = 0; k < 4; k++)
					{
						float x = k < 2 ? 2f : -2f, z = k == 0 || k == 3 ? 2f : -2f;
						b.Add(PieceRole.DeckPost, x, 0f, z, k * 90f, Facing.Any, V(1.5f, (High + 0.01f) * (top && to < 1f ? 0.42f : 1f) / 2.62f, 1.5f));
					}
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(FortressPart.HidePanel, V(k * 2f, 0f, 1f), k * 90f, Facing.Any, full);
						b.Add(FortressPart.HidePanel, V(k * 2f, 0f, -1f), k * 90f, Facing.Any, full);
					}
					if (!top)
					{
						b.Add(FortressPart.HidePanel, V(-1f, 0f, 2f), 0f);
						b.Add(FortressPart.HidePanel, V(1f, 0f, 2f), 0f);
						if (i > 0) b.Add(PieceRole.DeckRail, V(0f, 0f, -2f), 180f, Facing.Any, V(1.95f, 1.05f, 1f));
						continue;
					}
					// The bridge goes out through the front, between two narrow panels.
					for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.HidePanel, V(k * 1.5f, 0f, 2f), 0f, Facing.Any, V(0.5f, to, 1f));
					b.Add(PieceRole.DeckRail, V(0f, 0f, -2f), 180f, Facing.Any, V(1.95f, 1.05f, 1f));
					b.Add(FortressPart.SiegeBridge, V(0f, 0f, 2.05f));
					b.Goal("the top", V(0f, 0f, 0.6f));
					b.Goal("the bridge", V(0f, 0f, 3.6f), 0.7f);
				}
			}
			b.Storey = floors + 1;
			Vector3 over = foot + V(0f, floors * High, 0f);
			if (b.Choice("Top") == "Roof") b.Roof(over + V(0f, High, 0f), 2, 2, RoofForm.Hip, 1.1f, Facing.Shingle);
			else
			{
				for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.DeckPost, over + V(k * 1f, 0f, 2f), 0f, Facing.Any, V(1.1f, 1.08f, 1.1f));
				b.FlagAt(over + V(1.75f, 0f, -1.7f), 0.8f);
			}
		}
	}
}
