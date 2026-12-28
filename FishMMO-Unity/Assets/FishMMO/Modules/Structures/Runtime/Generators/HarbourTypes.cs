using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Piers, slipways, cranes, boat sheds. The land lies towards +z and the water towards −z; the edge between them runs along
	/// x through the pivot. The ground of the land is y = 0.
	/// </summary>
	internal static partial class HarbourTypes
	{
		private const string LengthTip = "Metres. 0 lets the seed choose.";

		internal static void Add(List<StructureType> list)
		{
			AddWalks(list);
			AddYards(list);
			AddGear(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);

		private static float Number(StructureBuild b, string name, float from, float to)
		{
			float value = b.Number(name);
			return value > 0.1f ? value : b.Random.Between(from, to);
		}

		private static int Whole(StructureBuild b, string name, int from, int to)
		{
			int value = b.Whole(name);
			return value > 0 ? value : from + b.Random.Range(to - from + 1);
		}

		/// <summary>One taut rope between two points.</summary>
		private static void Line(StructureBuild b, Vector3 a, Vector3 c)
		{
			if (a.y > c.y) (a, c) = (c, a);
			Vector3 d = c - a;
			b.Add(ShipsPart.Stay, a, StructureMath.YawAlong(d), scale: V(Math.Max(0.01f, (float)Math.Sqrt(d.x * d.x + d.z * d.z) / 8f), Math.Max(0.01f, d.y / 8f), 1f));
		}

		/// <summary>What lies about on a quay.</summary>
		/// <param name="wet">Baskets of fish and lobster pots among it.</param>
		private static void Goods(StructureBuild b, float x, float y, float z, float yaw = 0f, bool wet = true)
		{
			int kind = b.Random.Range(7);
			if (!wet && kind > 1) kind = kind == 2 ? 0 : kind == 3 ? 1 : 5;
			switch (kind)
			{
				case 0: b.Add(PieceRole.Crate, x, y, z, yaw + b.Random.Between(-14f, 14f)); break;
				case 1: b.Add(PieceRole.Sacks, x, y, z, yaw + b.Random.Between(-20f, 20f)); break;
				case 2: b.Add(HarbourPart.FishBasket, x, y, z, b.Random.Between(0f, 360f)); break;
				case 3: b.Add(ShipsPart.RopeCoil, x, y, z, b.Random.Between(0f, 360f)); break;
				case 4: b.Add(HarbourPart.LobsterPot, x, y, z, yaw + b.Random.Between(-30f, 30f)); break;
				default: b.Add(PieceRole.Barrel, x, y, z, b.Random.Between(0f, 360f)); break;
			}
		}

		// ── To walk out on ──

		private static void AddWalks(List<StructureType> list)
		{
			list.Add(new StructureType("harbour.pier", "Pier", "A timber pier on piles, with bollards, ladders and what the last boat left on it.", Pier)
				.InPlaceOf("Pier").Size(24f, 56f, 10f).Budget(150000, 11).Walked()
				.Number("Length", 6f, 44f, 0f, "How far it reaches out, metres. 0 lets the seed choose.").Number("Width", 1.8f, 4.5f, 0f, "Metres. 0 lets the seed choose.").Number("Depth", 1.8f, 6f, 3f, "How deep the bed lies under the land, metres.")
				.Choice("Head", new[] { "Plain", "Crossbar" }, -1, "It just ends, or ends in a crossbar to lie alongside.").Tick("Lamps", true, "Lanterns on posts.").Tick("Goods", true, "Barrels, baskets, coils of rope."));
			list.Add(new StructureType("harbour.mole", "Stone mole", "A paved stone arm that shelters the harbour, a small light on its round head.", Mole)
				.In("temperate", "coast", "sea", "cold", "desert", "mountain").Size(18f, 62f, 13f).Budget(180000, 11).Walked()
				.Number("Length", 8f, 48f, 0f, LengthTip).Choice("Rocks", new[] { "None", "One side", "Both sides" }, -1, "Boulders piled against it where the waves come from.").Tick("Light", true, "A small lighthouse on the head.").Tick("Steps", true, "Steps down to a landing by the water."));
			list.Add(new StructureType("harbour.breakwater", "Breakwater", "A ridge of quarried boulders in the sea, a beacon at its end.", Breakwater)
				.In("coast", "sea", "cold", "ice", "temperate", "volcanic").Size(60f, 14f, 9f).Budget(90000, 6)
				.Number("Length", 8f, 52f, 0f, LengthTip).Tick("Beacon", true, "An iron-shod post with a lantern at the outer end."));
			list.Add(new StructureType("harbour.quay", "Quay", "A quay wall of big blocks with mooring rings, bollards, a ladder and steps down to the boats.", Quay)
				.Size(52f, 10f, 8f).Budget(170000, 12).Walked()
				.Number("Length", 8f, 48f, 0f, LengthTip).Tick("Steps", true, "Steps along the wall down to a landing by the water.").Tick("Lamps", true, "Lanterns on posts.").Tick("Goods", true, "Barrels, crates, baskets."));
			list.Add(new StructureType("harbour.sea-steps", "Sea steps", "A landing cut into the rock of the shore, with steps down to where a boat can touch.", SeaSteps)
				.In("coast", "sea", "cold", "mountain", "volcanic", "ice").Size(20f, 10f, 7f).Budget(60000, 10).Walked()
				.Whole("Wide", 2, 4, 0, "How many stretches of 4 m of rock. 0 lets the seed choose.").Tick("Lamp", true, "A lantern at the top."));
			list.Add(new StructureType("harbour.lock", "Canal lock", "Two pairs of gates between stone walls; boats climb from one water to the next, and people cross over the gates.", Lock)
				.In("temperate", "swamp", "desert").Size(52f, 22f, 8f).Budget(160000, 11).Walked()
				.Number("Length", 12f, 26f, 0f, "The chamber between the gates, metres. 0 lets the seed choose.").Tick("Boat", true, "A punt or a barge in the chamber."));
		}

		/// <summary>A straight run of pier along −z of the present space, its near end at the origin.</summary>
		private static void PierRun(StructureBuild b, float length, float wide, float depth, bool nearBent)
		{
			int spans = Math.Max(1, (int)Math.Round(length / 4f));
			float each = length / spans, x = wide / 3f;
			for (int i = 0; i < spans; i++) b.Add(HarbourPart.PierSpan, 0f, 0f, -each * (i + 0.5f), 0f, scale: V(x, 1f, each / 4f));
			for (int i = nearBent ? 0 : 1; i <= spans; i++) b.Add(HarbourPart.PierBent, 0f, 0f, -each * i + (i == 0 ? -0.25f : i == spans ? 0.25f : 0f), 0f, scale: V(x, (depth + 0.4f) / 4f, 1f));
		}

		private const float PierDeck = 0.12f;

		private static void Pier(StructureBuild b)
		{
			float length = Number(b, "Length", 10f, 26f), wide = Number(b, "Width", 2.2f, 3.6f), depth = b.Number("Depth"), water = -Math.Min(1.1f, depth * 0.45f);
			int head = b.Whole("Head");
			if (head < 0) head = b.Random.Range(2);
			b.Lower(-9f, -length - 7f, 9f, 0f, depth);
			b.Water(water);
			b.Street(V(0f, 0f, 2.6f));
			using (b.At(0f, PierDeck, 0.8f)) PierRun(b, length + 0.8f, wide, depth, false);
			b.Goal("the end of the pier", V(0f, PierDeck, -length + 0.7f), 0.7f);
			float half = wide * 0.5f, end = -length;
			if (head == 1)
			{
				using (b.At(5f, PierDeck, -length - 1.1f, 90f)) PierRun(b, 10f, 2.2f, depth, true);
				b.Goal("the crossbar", V(3.6f, PierDeck, -length - 1.1f), 0.7f);
				end = -length - 2.2f;
			}
			float reach = (depth + 0.3f) / 4f;
			int posts = Math.Max(1, (int)(length / 5f));
			for (int i = 0; i < posts; i++)
			{
				float z = -length * (i + 0.75f) / posts + 0.4f;
				for (int side = -1; side <= 1; side += 2)
				{
					if (b.Chance(0.25f)) continue;
					b.Add(HarbourPart.MooringPile, side * (half + 0.2f), PierDeck, z, b.Random.Between(0f, 360f), scale: V(1f, reach, 1f));
				}
			}
			if (head == 1) for (int side = -1; side <= 1; side += 2) b.Add(HarbourPart.MooringPile, side * 4.6f, PierDeck, end - 0.2f, b.Random.Between(0f, 360f), scale: V(1.15f, reach, 1.15f));
			if (b.Chance(0.8f)) b.Add(HarbourPart.PierLadder, head == 1 ? 1.4f : 0f, PierDeck, end, 180f, scale: V(1f, Math.Min(1f, depth / 3f), 1f));
			if (b.Tick("Lamps"))
			{
				int lamps = Math.Max(1, (int)(length / 9f));
				for (int i = 0; i < lamps; i++) b.Add(HarbourPart.PierLamp, (i % 2 == 0 ? 1f : -1f) * (half - 0.32f), PierDeck, -length * (i + 0.45f) / lamps, i % 2 == 0 ? 90f : -90f);
			}
			if (!b.Tick("Goods")) return;
			// Along one edge, so that the way stays free.
			if (wide > 2.6f)
			{
				float at = -2f;
				while (at > -length + 2f)
				{
					if (b.Chance(0.4f)) Goods(b, -half + 0.52f, PierDeck, at, 90f);
					at -= b.Random.Between(1.2f, 2.6f);
				}
			}
			if (head == 1) for (int i = 0; i < 2; i++) Goods(b, -4.2f + i * 0.9f, PierDeck, -length - 0.6f);
			if (b.Chance(0.7f)) b.Add(HarbourPart.Gull, (b.Chance(0.5f) ? 1f : -1f) * (half - 0.1f), PierDeck + 0.17f, -length * b.Random.Between(0.3f, 0.6f) + 0.5f, b.Random.Between(0f, 360f));
		}

		private static void Mole(StructureBuild b)
		{
			float length = Number(b, "Length", 12f, 32f);
			const float depth = 3f, water = -1.15f;
			int rocks = b.Whole("Rocks"), spans = Math.Max(2, (int)Math.Round(length / 4f));
			if (rocks < 0) rocks = b.Random.Range(3);
			float each = length / spans, weather = b.Chance(0.5f) ? 1f : -1f;
			b.Lower(-7.5f, -length - 7f, 7.5f, 0f, depth);
			b.Water(water);
			b.Street(V(0f, 0f, 2f));
			for (int i = 0; i < spans; i++)
			{
				float z = -each * (i + 0.5f);
				b.Add(HarbourPart.MoleSpan, 0f, 0f, z, i % 2 * 180f, scale: V(1f, 1f, each / 4f));
				for (int side = -1; side <= 1; side += 2)
				{
					if (rocks == 0 || rocks == 1 && side != weather) continue;
					b.Add(HarbourPart.ArmourRocks, side * 1.95f, 0f, z, side * 90f, scale: V(each / 4f, 1f, 1f));
				}
			}
			b.Add(HarbourPart.MoleHead, 0f, 0f, -length - 2.2f);
			if (rocks > 0)
			{
				for (int k = 0; k < 5; k++)
				{
					float a = 180f + weather * (k * 40f - (rocks == 2 ? 80f : 10f));
					if (rocks == 1 && k > 3) continue;
					b.Add(HarbourPart.ArmourRocks, V(0f, 0f, -length - 2.2f) + StructureMath.Turn(V(0f, 0f, 2.95f), a), a, scale: V(0.66f, 1f, 0.9f));
				}
			}
			bool light = b.Tick("Light");
			if (light) b.Add(HarbourPart.HarbourLight, 0f, 0f, -length - 2.9f);
			else b.Add(HarbourPart.IronBollard, 0f, 0f, -length - 2.6f);
			b.Goal("the head", V(1.55f, 0f, -length - 1.4f), 0.6f);
			for (int i = 1; i < spans; i++) b.Add(HarbourPart.IronBollard, -weather * 1.28f, 0f, -each * i, b.Random.Between(0f, 360f), scale: V(0.9f, 0.9f, 0.9f));
			if (b.Tick("Steps") && rocks < 2 && length > 11f)
			{
				float side = -weather, z = -length * 0.5f - (spans % 2 == 0 ? 1.6f : 0f);
				using (b.At(side * 1.7f, 0f, z, side * 90f)) Landing(b, b.Chance(0.5f) ? 1f : -1f, depth);
			}
			if (b.Chance(0.6f)) b.Add(HarbourPart.Gull, weather * 1.5f, 0.03f, -length * 0.7f, b.Random.Between(0f, 360f));
		}

		/// <summary>
		/// Steps down along a wall to a landing by the water: the wall's edge at the origin along x, the water on +z. They set
		/// off from a block level with the edge, towards +x (way 1) or −x (way −1).
		/// </summary>
		private static void Landing(StructureBuild b, float way, float depth)
		{
			const float wide = 1.3f, mid = wide * 0.5f, low = -1.0f;
			float foot = 0.75f + StructureBuild.StairRun(-low);
			b.Add(HarbourPart.QuayBlock, 0f, 0f, mid, scale: V(0.75f, depth / 3f, mid));
			b.Steps(V(way * foot, low, mid), way * 90f, -low, wide, true);
			b.Add(HarbourPart.QuayBlock, way * (0.75f + foot + 1.7f) * 0.5f, low, mid, scale: V((foot + 1.7f - 0.75f) * 0.5f, (depth + low) / 3f, mid));
			// A rail on the wall above the steps.
			b.Add(PieceRole.DeckRail, way * 1.6f, -0.05f, -0.32f, 0f, scale: V(0.85f, 1f, 1f));
			b.Goal("the landing", V(way * (foot + 0.8f), low, mid), 0.6f);
			b.Add(HarbourPart.MooringPile, way * (foot + 1.75f), low, mid + 0.4f, 0f, scale: V(0.9f, (depth + low) / 4f, 0.9f));
		}

		private static void Breakwater(StructureBuild b)
		{
			float length = Number(b, "Length", 14f, 32f), half = length * 0.5f;
			int spans = Math.Max(2, (int)Math.Round(length / 3.2f));
			float each = length / spans;
			b.Lower(-half - 3f, -6f, half + 3f, 6f, 3f);
			b.Water(-1.1f);
			for (int i = 0; i < spans; i++)
			{
				float x = -half + each * (i + 0.5f), wander = b.Random.Between(-0.25f, 0.25f);
				for (int side = -1; side <= 1; side += 2) b.Add(HarbourPart.ArmourRocks, x + side * 0.4f, b.Random.Between(0.3f, 0.55f), wander + side * 0.35f, side > 0 ? 0f : 180f, scale: V(each / 3.6f, 1f, 1f));
			}
			for (int e = -1; e <= 1; e += 2) b.Add(HarbourPart.ArmourRocks, e * (half - 0.4f), 0.1f, 0f, e * 90f, scale: V(0.8f, 0.95f, 0.8f));
			if (b.Tick("Beacon"))
			{
				b.Add(HarbourPart.CraneBase, half - 1.1f, -0.55f, 0f, scale: V(0.85f, 1.25f, 0.85f));
				b.Add(HarbourPart.PierLamp, half - 1.1f, 0.45f, 0f, 90f, scale: V(1.3f, 1.3f, 1.3f));
			}
			if (b.Tick("Beacon") && b.Chance(0.6f)) b.Add(HarbourPart.Gull, half - 1.1f, 0.45f, 0.55f, b.Random.Between(0f, 360f));
		}

		private static void Quay(StructureBuild b)
		{
			float length = Number(b, "Length", 14f, 30f), half = length * 0.5f;
			const float depth = 3f;
			b.Lower(-half - 1f, -5f, half + 1f, 0f, depth);
			b.Water(-1.15f);
			b.Street(V(0f, 0f, 4.4f));
			b.Goal("the edge", V(0f, 0.02f, -0.1f), 0.8f);
			int walls = Math.Max(2, (int)Math.Round(length / 4f)), cells = Math.Max(4, (int)Math.Round(length / 2f));
			float each = length / walls, cell = length / cells;
			for (int i = 0; i < walls; i++) b.Add(HarbourPart.QuayWall, -half + each * (i + 0.5f), 0.02f, -0.12f, 180f, scale: V(each / 4f, 1f, 1f));
			for (int i = 0; i < cells; i++) b.Add(PieceRole.Floor, -half + cell * (i + 0.5f), 0.015f, 1.58f, 0f, Facing.Stone, V(cell / 2f, 1f, 1f));
			for (int e = -1; e <= 1; e += 2) b.Add(HarbourPart.QuayBlock, e * (half - 0.45f), 0.02f, 0.61f, scale: V(0.5f, 1f, 0.72f));
			float steps = b.Tick("Steps") ? (b.Chance(0.5f) ? 1f : -1f) : 0f, from = 0f;
			if (steps != 0f)
			{
				// Turned round to run the other way along the wall.
				from = steps * (half - 4.2f);
				using (b.At(from, 0.02f, -0.17f, 180f)) Landing(b, steps, depth);
			}
			for (int i = 1; i < walls; i++)
			{
				float x = -half + each * i;
				if (steps != 0f && Math.Abs(x - from) < 1.1f) continue;
				b.Add(HarbourPart.IronBollard, x, 0.02f, 0.42f, b.Random.Between(0f, 360f));
			}
			if (b.Tick("Lamps"))
			{
				int lamps = Math.Max(1, (int)(length / 10f));
				for (int i = 0; i < lamps; i++) b.Add(BridgesPart.LampPost, -half + length * (i + 0.5f) / lamps + each * 0.5f * (lamps % 2 == walls % 2 ? 0f : 1f) * 0.5f, 0f, 2.2f, 180f);
			}
			float ladder = -steps * (half - each * 0.5f);
			if (steps == 0f) ladder = half - each * 0.5f;
			b.Add(HarbourPart.PierLadder, ladder, 0f, -0.18f, 180f);
			if (!b.Tick("Goods")) return;
			for (float x = -half + 1.2f; x < half - 1f; x += b.Random.Between(0.9f, 2.8f))
			{
				if (Math.Abs(x) < 1.4f) continue;
				Goods(b, x, 0.02f, b.Random.Between(1.55f, 1.8f));
			}
			if (b.Chance(0.7f)) b.Add(HarbourPart.Gull, b.Random.Between(-half * 0.6f, half * 0.6f), 0.02f, 0.1f, b.Random.Between(0f, 360f));
		}

		private static void SeaSteps(StructureBuild b)
		{
			int wide = Whole(b, "Wide", 2, 3);
			float half = wide * 2f, at = (b.Chance(0.5f) ? 1f : -1f) * (half - 2f);
			b.Lower(-half - 1f, -6f, half + 1f, 0f, 3f);
			b.Water(-1.35f);
			b.Street(V(0f, 0f, 2.4f));
			for (int i = 0; i < wide; i++) b.Add(HarbourPart.SeaRock, -half + 4f * i + 2f, 0.02f, -0.2f, 180f, scale: V(1.03f, 1f, 1f));
			// The landing is a shelf of the same rock, a metre lower.
			const float low = -1.0f;
			float way = at > 0f ? -1f : 1f, foot = StructureBuild.StairRun(-low);
			b.Steps(V(at + way * foot, low, -1.35f), way * 90f, -low, 1.4f, true);
			b.Add(HarbourPart.QuayBlock, at - way * 0.6f, 0.0f, -1.2f, scale: V(0.62f, 1f, 0.85f));
			b.Add(HarbourPart.SeaRock, at + way * 2.2f, low, -1.9f, 180f, scale: V(1.15f, 0.68f, 0.9f));
			b.Goal("the landing", V(at + way * (foot + 0.9f), low, -1.35f), 0.6f);
			b.Add(HarbourPart.MooringPile, at + way * (foot + 2.2f), low, -1.1f, 0f, scale: V(0.9f, 0.4f, 0.9f));
			if (b.Tick("Lamp")) b.Add(BridgesPart.LampPost, at - way * 0.4f, 0f, 1.0f, 180f);
			for (int i = 0; i < 2; i++) if (b.Chance(0.6f)) Goods(b, -at * 0.6f + i * 0.9f, 0.02f, 0.7f);
			if (b.Chance(0.6f)) b.Add(HarbourPart.Gull, -at * 0.4f, 0.02f, -0.15f, b.Random.Between(90f, 270f));
		}

		private static void Lock(StructureBuild b)
		{
			float length = Number(b, "Length", 14f, 22f), half = length * 0.5f, whole = half + 7f;
			const float side = 3f, depth = 4f, leaf = 3.4f;
			b.Lower(-whole, -side, whole, side, depth);
			b.Water(-1.5f);
			b.Street(V(0f, 0f, 8f));
			b.Goal("the near side", V(0f, 0.02f, 4f), 0.8f);
			b.Goal("the far side", V(0f, 0.02f, -4.6f), 0.8f);
			int walls = (int)Math.Round(whole * 2f / 4f);
			float each = whole * 2f / walls;
			for (int i = 0; i < walls; i++)
			{
				float x = -whole + each * (i + 0.5f);
				b.Add(HarbourPart.QuayWall, x, 0.02f, side - 0.08f, 180f, scale: V(each / 4f, 1.34f, 1f));
				b.Add(HarbourPart.QuayWall, x, 0.02f, -side + 0.08f, 0f, scale: V(each / 4f, 1.34f, 1f));
			}
			// Both leaves lean against the higher water; a little more than half the width each, so they meet in a wedge.
			float lean = (float)(Math.Asin((side + 0.02f) / leaf) * 180.0 / Math.PI);
			for (int e = -1; e <= 1; e += 2)
			{
				float x = e * half - 0.8f;
				b.Add(HarbourPart.LockGate, x, 0.12f, side + 0.02f, lean, scale: V(1f, 1.02f, 1f));
				b.Add(HarbourPart.LockGate, x, 0.12f, -side - 0.02f, -lean, scale: V(1f, 1.02f, -1f));
			}
			for (int e = -1; e <= 1; e += 2)
			{
				b.Add(HarbourPart.IronBollard, e * (half - 3.6f), 0.02f, side + 0.5f);
				b.Add(HarbourPart.IronBollard, e * (half - 3.6f), 0.02f, -side - 0.5f);
			}
			b.Add(BridgesPart.LampPost, 0f, 0f, side + 1.5f, 180f);
			b.Add(HarbourPart.PierLadder, 1.6f, 0.02f, side - 0.15f, 180f, scale: V(1f, 1.2f, 1f));
			if (b.Tick("Boat"))
			{
				bool punt = length < 13.5f || b.Chance(0.4f);
				if (punt) b.Nest("ship.punt", V(0f, -1.5f, b.Random.Between(-0.8f, 0.8f)), b.Chance(0.5f) ? 0f : 180f, 1f, s => s.With("State", 0f), false);
				else b.Nest("ship.barge", V(0f, -1.5f), 0f, Math.Min(0.8f, (length - 3f) / 19f), s => s.With("Gangplank", 0f).With("Mast", 0f), false);
			}
		}
	}
}
