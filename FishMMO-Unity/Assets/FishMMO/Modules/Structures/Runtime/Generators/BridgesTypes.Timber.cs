using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Bridges of timber and bamboo.</summary>
	internal static partial class BridgesTypes
	{
		private static void AddTimber(List<StructureType> list)
		{
			list.Add(new StructureType("bridge.trestle", "Trestle bridge", "A plank road on braced timber bents; the deeper the gap, the more storeys they have.", Trestle)
				.InPlaceOf("TrestleSpan", "TrestleBent", "BridgeSpan", "LateriteSpan").Size(66f, 10f, 24f).Budget(170000, 8).Crossing(6f, 60f, 1.5f, 20f).Tick("Lanterns", false, "Lanterns on the posts."));
			list.Add(new StructureType("bridge.covered", "Covered bridge", "A timber bridge with walls and a roof of its own, which keep the rain off its beams.", Covered)
				.In("temperate", "cold", "mountain", "coast").InPlaceOf("CoveredSpan").Size(42f, 10f, 16f).Budget(130000, 10).Crossing(8f, 36f, 1.6f, 9f).Tick("Lanterns", true, "Lanterns inside."));
			list.Add(new StructureType("bridge.log", "Log bridge", "A felled trunk from bank to bank, its top hewn flat, ropes on stakes to hold on to.", LogBridge)
				.In("temperate", "cold", "swamp", "jungle", "mountain").Size(18f, 8f, 6f).Budget(12000, 8).Crossing(4f, 13f, 1f, 4f));
			list.Add(new StructureType("bridge.footbridge", "Footbridge", "A light bowed bridge over a ditch, a mill stream or a town's channel.", Footbridge)
				.InPlaceOf("ChannelBridge").Size(13f, 7f, 4f).Budget(14000, 7).Crossing(3f, 9f, 0.6f, 2.4f));
			list.Add(new StructureType("bridge.cantilever", "Cantilever bridge", "Beams that reach out from both banks, tier over tier, until a short span can close the gap; roofed gates weigh them down.", Cantilever)
				.In("mountain", "cold", "jungle", "temperate").InPlaceOf("CantileverBridge").Size(36f, 11.5f, 20f).Budget(90000, 10).Crossing(12f, 24f, 3.4f, 12f).Tick("Gates", true, "A roofed gate at each end.").Tick("Flags", true, "Strings of small flags."));
			list.Add(new StructureType("bridge.draw", "Drawbridge", "A leaf on a hinge under a gallows of heavy timbers, balanced so that two people can raise it.", Draw)
				.In("temperate", "coast", "mountain", "cold", "swamp").Size(40f, 10f, 18f).Budget(80000, 11).Crossing(12f, 34f, 1.6f, 5f).Tick("Raised", false, "Its leaf stands up and ships go through; nobody crosses."));
			list.Add(new StructureType("bridge.boardwalk", "Boardwalk", "A low walk on stakes over marsh or sand, a rope along each side; it can wander and end in a platform.", Boardwalk)
				.In("swamp", "coast", "jungle", "temperate", "sea").InPlaceOf("BoardwalkSpan", "BoardwalkBent").Size(56f, 44f, 6f).Budget(130000, 9).Crossing(6f, 40f, 0.4f, 2f).Tick("Bends", true, "It turns corners on its way.").Tick("Lookout", false, "A platform with a bench halfway."));
			list.Add(new StructureType("bridge.bamboo", "Bamboo bridge", "Canes, rattan and matting on crossed poles: it creaks, it gives, it holds.", Bamboo)
				.In("jungle", "swamp", "temperate").Size(46f, 8f, 16f).Budget(170000, 6).Crossing(6f, 40f, 1.4f, 12f));
			list.Add(new StructureType("bridge.moon", "Moon bridge", "A garden bridge like half a moon, whose other half lies in the water.", Moon)
				.In("temperate", "jungle", "magic", "coast").Size(16f, 8f, 6f).Budget(20000, 9).Crossing(6.5f, 11f, 0.8f, 1.6f).Tick("Lanterns", true, "Lanterns at both ends."));
			list.Add(new StructureType("bridge.pontoon", "Pontoon bridge", "Boats moored side by side with a road over their decks; an army builds it in a night.", Pontoon)
				.In("temperate", "steppe", "desert", "swamp", "sea").Size(66f, 12f, 4f).Budget(110000, 9).Walked().Number("Length", 9f, 60f, 0f, LengthTip).Tick("Flags", false, "Pennants at both ends."));
			list.Add(new StructureType("bridge.tree-stair", "Tree stair", "Treads that wind up a giant trunk to a landing among the boughs, where a bridge may set off.", TreeStair)
				.In("jungle", "magic", "temperate", "swamp").InPlaceOf("TreeStair").Size(22f, 22f, 26f).Budget(110000, 9).Walked()
				.Number("High", 4f, 16f, 0f, "How high the landing lies, metres. 0 lets the seed choose.").Tick("Bridge", true, "A rope bridge from the landing to a second trunk."));
		}

		private static void Trestle(StructureBuild b)
		{
			float length = Length(b, 10f, 34f), depth = Depth(b, 2.2f, 10f), half = length * 0.5f;
			Gap(b, length, depth, 8f, Math.Min(0.5f, 1.4f / depth));
			int spans = Math.Max(1, (int)Math.Round(length / 4f));
			float each = length / spans;
			Stretch(b, BridgesPart.TrestleSpan, -half, half, 4f);
			for (int i = 0; i <= spans; i++)
			{
				float x = -half + each * i;
				if (i == 0 || i == spans)
				{
					// A sill on the bank.
					b.Add(PieceRole.StepBlock, x + (i == 0 ? 0.3f : -0.3f), -0.42f, 0f, 0f);
					continue;
				}
				Stand(b, BridgesPart.TrestleBent, x, BridgesParts.TrestleCap, -depth - 0.15f, 3f, 1.25f);
			}
			if (b.Tick("Lanterns")) for (int i = 0; i < spans; i += 2) b.Add(PieceRole.WallLantern, -half + each * (i + 0.5f), 1.0f, (i % 4 == 0 ? 1f : -1f) * 1.36f, i % 4 == 0 ? 180f : 0f);
			b.Goal("the middle", V(0f, 0f), 1f);
			Banks(b, half, 2f, depth, 0.5f);
		}

		private static void Covered(StructureBuild b)
		{
			float length = Length(b, 10f, 26f), depth = Depth(b, 2f, 5f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.5f);
			Stretch(b, BridgesPart.CoveredSpan, -half, half, 4f);
			b.Add(BridgesPart.CoveredPortal, half, 0f, 0f);
			b.Add(BridgesPart.CoveredPortal, -half, 0f, 0f, 180f);
			int piers = Math.Max(0, (int)Math.Ceiling(length / 13f) - 1);
			for (int i = 1; i <= piers; i++) Stand(b, BridgesPart.ArchPier, -half + length * i / (piers + 1f), -0.42f, -depth - 0.3f, 2f, 1.6f, 0f, 1.05f);
			for (int e = -1; e <= 1; e += 2) b.Add(BridgesPart.ArchPier, e * (half - 0.6f), -0.42f, 0f, 0f, scale: V(0.7f, (depth - 0.1f) / 2f, 1.1f));
			int spans = Math.Max(1, (int)Math.Round(length / 4f));
			if (b.Tick("Lanterns")) for (int i = 0; i < spans; i += 2) b.Add(PieceRole.WallLantern, -half + length * (i + 0.25f) / spans, 1.75f, (i % 4 == 0 ? 1f : -1f) * 1.48f, i % 4 == 0 ? 180f : 0f);
			if (b.Chance(0.6f)) b.Add(PieceRole.Bench, 0f, 0f, -1.42f, scale: V(0.9f, 1f, 0.7f));
			b.Goal("the middle", V(0f, 0f, 0.2f), 1f);
			Banks(b, half, 2.2f, depth, 0.5f);
		}

		/// <summary>Stone under both ends of a light bridge.</summary>
		private static void Abut(StructureBuild b, float half, float y, float wide)
		{
			b.Add(BridgesPart.Abutment, half, y, 0f, 0f, scale: V(1f, 1f, wide));
			b.Add(BridgesPart.Abutment, -half, y, 0f, 180f, scale: V(1f, 1f, wide));
		}

		private static void LogBridge(StructureBuild b)
		{
			float length = Length(b, 5f, 10f), depth = Depth(b, 1.2f, 3f), half = length * 0.5f;
			Gap(b, length, depth, 6f, 0.4f);
			b.Add(BridgesPart.LogSpan, 0f, 0.05f, 0f, 0f, scale: V((length + 0.5f) / 8f, 1f, 1f));
			Abut(b, half, 0f, 0.9f);
			b.Goal("the middle", V(0f, 0.05f), 0.8f);
			for (int e = -1; e <= 1; e += 2) b.Add(PieceRole.Rubble, e * (half - 0.4f), -depth, e * 0.9f, b.Random.Between(0f, 360f));
		}

		private static void Footbridge(StructureBuild b)
		{
			float length = Length(b, 3.6f, 7.5f), depth = Depth(b, 0.8f, 1.8f), half = length * 0.5f;
			Gap(b, length, depth, 5f, 0.6f);
			float s = (length + 0.3f) / 6f;
			b.Add(BridgesPart.PlankSpan, 0f, 0.04f, 0f, scale: V(s, 1f, 1f));
			Abut(b, half, 0f, 1f);
			if (length > 6.4f) Stand(b, BridgesPart.TrestleBent, 0f, -0.02f, -depth - 0.1f, 3f, 2f, 0f, 0.45f);
			b.Goal("the middle", V(0f, 0.3f), 0.8f);
			if (b.Chance(0.5f)) Banks(b, half, 0.8f, depth, 0.4f);
		}

		private static void Cantilever(StructureBuild b)
		{
			float length = Length(b, 13f, 20f), depth = Depth(b, 4f, 8f), half = length * 0.5f;
			Gap(b, length, depth, 9f, 0.3f, 4.2f);
			// The arms reach a little less than half of the way each.
			float arm = Math.Min(1.35f, (half - 1.4f) / 5f);
			b.Add(BridgesPart.CantileverArm, -half, 0f, 0f, 0f, scale: V(arm, 1f, 1f));
			b.Add(BridgesPart.CantileverArm, half, 0f, 0f, 180f, scale: V(arm, 1f, 1f));
			Stretch(b, BridgesPart.TrestleSpan, -half - 2.4f, half + 2.4f, 4f);
			if (b.Tick("Gates")) for (int e = -1; e <= 1; e += 2) b.Add(BridgesPart.CantileverGate, e * (half + 1.3f), 0f, 0f, 0f, scale: V(1f, 1f, 1.05f));
			if (b.Tick("Flags")) for (int i = 0; i < 6; i++) b.Swaying(PieceRole.Flag, V(-half * 0.8f + i * half * 0.32f, 1.05f, (i % 2 == 0 ? 1f : -1f) * 1.5f), 0f, 8f, V(0f, 1f, 0f), 0.4f, scale: V(0.32f, 0.3f, 0.32f));
			b.Goal("the middle", V(0f, 0f), 1f);
			Banks(b, half, 2.4f, depth, 0.5f);
		}

		private static void Draw(StructureBuild b)
		{
			float length = Length(b, 14f, 26f), depth = Depth(b, 2f, 3.4f), half = length * 0.5f;
			bool raised = b.Tick("Raised");
			Gap(b, length, depth, 9f, 0.6f, 1.6f, !raised);
			// The leaf closes 7 m next to the middle; fixed spans lead up to it.
			float near = -3.5f, far = 3.5f;
			Stretch(b, BridgesPart.TrestleSpan, -half, near, 4f);
			Stretch(b, BridgesPart.TrestleSpan, far, half, 4f);
			void Bents(float x0, float x1)
			{
				int spans = Math.Max(1, (int)Math.Round((x1 - x0) / 4f));
				for (int i = 0; i <= spans; i++)
				{
					float x = x0 + (x1 - x0) * i / spans;
					if (Math.Abs(Math.Abs(x) - half) < 0.1f) continue;
					Stand(b, BridgesPart.TrestleBent, x + (x < 0f ? -0.17f : 0.17f), BridgesParts.TrestleCap, -depth - 0.15f, 3f, 1.3f, 0f, x == near ? 1.12f : 1f);
				}
			}
			Bents(-half, near);
			Bents(far, half);
			b.Add(raised ? BridgesPart.DrawLeafUp : BridgesPart.DrawLeaf, near, 0f, 0f);
			b.Add(raised ? BridgesPart.DrawFrameUp : BridgesPart.DrawFrame, near - 0.2f, 0f, 0f);
			if (raised) b.Goal("the edge", V(near - 1.8f, 0f), 0.8f);
			else b.Goal("the middle", V(0f, 0f), 0.8f);
		}

		private static void Boardwalk(StructureBuild b)
		{
			float length = Length(b, 10f, 26f), depth = Depth(b, 0.5f, 1.2f), half = length * 0.5f;
			bool bends = b.Tick("Bends") && length > 14f, lookout = b.Tick("Lookout");
			const float walk = 0.24f;
			if (b.Tick("Water"))
			{
				b.Lower(-half + 0.05f, -8f, half - 0.05f, 8f, depth);
				b.Water(-0.12f);
			}
			else depth = 0f;
			b.Street(V(-half - 2.2f, 0f));
			float bed = -depth - 0.25f;
			void Bent(float x, float z, float yaw) => b.Add(BridgesPart.BoardwalkBent, x, walk + BridgesParts.BoardwalkCap, z, yaw, scale: V(1f, (walk + BridgesParts.BoardwalkCap - bed) / 2f, 1f));
			// The walk goes from point to point; every corner is a small square landing.
			var points = new List<Vector3> { V(-half, walk) };
			if (bends)
			{
				float z = 0f;
				int turns = lookout ? 1 : 1 + b.Random.Range(2);
				float lane = b.Random.Between(3.5f, 6f) * (b.Chance(0.5f) ? 1f : -1f);
				for (int i = 0; i < turns * 2; i++)
				{
					float x = -half + length * (i + 1f) / (turns * 2 + 1f);
					points.Add(V(x, walk, z));
					z = i % 2 == 0 ? lane : 0f;
					points.Add(V(x, walk, z));
				}
			}
			else if (lookout) points.Add(V(0f, walk));
			points.Add(V(half, walk));
			// One of the landings is made wide enough to sit on.
			int wide = lookout ? points.Count / 2 : -1;
			float Landing(int i) => i == wide ? 1.9f : 0.95f;
			for (int i = 0; i + 1 < points.Count; i++)
			{
				Vector3 a = points[i], c = points[i + 1], d = StructureMath.Unit(c - a);
				if (i > 0) a += d * Landing(i);
				if (i + 2 < points.Count) c -= d * Landing(i + 1);
				float run = StructureMath.Length(c - a), yaw = StructureMath.YawAlong(d);
				int spans = Math.Max(1, (int)Math.Round(run / 4f));
				for (int k = 0; k < spans; k++)
				{
					Vector3 m = a + d * (run * (k + 0.5f) / spans);
					b.Add(BridgesPart.BoardwalkSpan, m, yaw, scale: V(run / spans / 4f, 1f, 1f));
				}
				for (int k = 0; k <= spans; k++)
				{
					Vector3 m = a + d * (run * k / spans);
					if (k == 0 && i > 0 || k == spans && i + 2 < points.Count) continue;
					if (k == 0) m += d * 0.1f;
					if (k == spans) m -= d * 0.1f;
					Bent(m.x, m.z, yaw);
				}
			}
			for (int i = 1; i + 1 < points.Count; i++)
			{
				Vector3 p = points[i];
				if (i == wide)
				{
					float seat = points[i - 1].z < p.z || points[i + 1].z < p.z ? 1f : -1f;
					for (int k = 0; k < 4; k++) b.Add(PieceRole.Deck, p.x + (k % 2 == 0 ? -0.95f : 0.95f), walk, p.z + (k < 2 ? -0.95f : 0.95f), 0f, scale: V(0.95f, 1f, 0.95f));
					for (int k = 0; k < 4; k++) b.Add(BridgesPart.Stake, p.x + (k % 2 == 0 ? -1.82f : 1.82f), walk, p.z + (k < 2 ? -1.82f : 1.82f), k * 90f, scale: V(1.2f, (walk - bed) / 2f, 1.2f));
					b.Add(BridgesPart.Stake, p.x, walk, p.z + seat * 1.82f, 30f, scale: V(1f, (walk - bed) / 2f, 1f));
					b.Add(PieceRole.Bench, p.x, walk, p.z + seat * 1.45f, seat > 0f ? 180f : 0f);
					b.Goal("the lookout", p, 0.8f);
					continue;
				}
				b.Add(PieceRole.Deck, p, 0f, scale: V(0.95f, 1f, 0.95f));
				for (int k = 0; k < 4; k++) b.Add(BridgesPart.Stake, p.x + (k % 2 == 0 ? -0.9f : 0.9f), walk, p.z + (k < 2 ? -0.9f : 0.9f), k * 90f, scale: V(1f, (walk - bed) / 2f, 1f));
			}
			b.Goal("the middle", points[points.Count / 2] + (points.Count > 2 ? V(0f, 0f) : V(-half, 0f)), 1f);
			b.Goal("the far bank", V(half + 2f, 0f), 0.8f);
		}

		private static void Bamboo(StructureBuild b)
		{
			float length = Length(b, 9f, 26f), depth = Depth(b, 1.8f, 6f), half = length * 0.5f;
			Gap(b, length, depth, 7f, Math.Min(0.5f, 1.3f / depth));
			int spans = Math.Max(1, (int)Math.Round(length / 4f));
			Stretch(b, BridgesPart.BambooSpan, -half, half, 4f);
			for (int i = 0; i <= spans; i++)
			{
				float x = -half + length * i / spans, bed = i == 0 || i == spans ? -0.6f : -depth - 0.2f;
				float s = (BridgesParts.BambooCap - bed) / 3f;
				// Longer poles cross wider; their heads keep the height of the rail.
				b.Add(BridgesPart.BambooBent, x + (i == 0 ? 0.25f : i == spans ? -0.25f : 0f), BridgesParts.BambooCap, 0f, 0f, scale: V(1f, Math.Max(0.75f, Math.Min(s, 1.25f)), 1f));
				if (s > 1.25f) Stand(b, BridgesPart.BambooTier, x, BridgesParts.BambooCap - 3.7f, bed, 3f, 1.3f);
			}
			b.Goal("the middle", V(0f, 0f), 1f);
		}

		private static void Moon(StructureBuild b)
		{
			float length = Length(b, 7.5f, 10f), depth = Depth(b, 0.9f, 1.3f), half = length * 0.5f;
			Gap(b, length, depth, 6f, 0.6f);
			b.Add(BridgesPart.MoonBridge, 0f, 0f, 0f, scale: V((length + 0.1f) / 9f, 1f, 1f));
			b.Goal("the crown", V(0f, 2.3f), 0.8f);
			if (b.Tick("Lanterns")) for (int e = -1; e <= 1; e += 2) b.Add(BridgesPart.LampPost, e * (half + 0.45f), 0f, 1.6f, 180f, scale: V(0.9f, 0.9f, 0.9f));
		}

		private static void Pontoon(StructureBuild b)
		{
			float length = Length(b, 15f, 42f), half = length * 0.5f;
			const float depth = 2.6f;
			b.Lower(-half, -6f, half, 6f, depth);
			b.Water(-0.75f);
			b.Street(V(-half - 1.6f, 0f));
			b.Goal("the middle", V(0f, 0f), 1f);
			b.Goal("the far bank", V(half + 1.6f, 0f), 0.8f);
			int spans = Math.Max(3, (int)Math.Round(length / 3f));
			Stretch(b, BridgesPart.PontoonSpan, -half, half, 3f);
			for (int i = 0; i < spans; i++) b.Add(BridgesPart.PontoonBoat, -half + length * (i + 0.5f) / spans, 0f, b.Random.Between(-0.35f, 0.35f), b.Random.Between(-2.5f, 2.5f));
			if (!b.Tick("Flags")) return;
			for (int e = -1; e <= 1; e += 2)
			{
				b.Add(PieceRole.Flagpole, e * (half + 0.5f), 0f, -1.75f, scale: V(0.6f, 0.6f, 0.6f));
				b.Swaying(PieceRole.Flag, V(e * (half + 0.5f), 2.6f, -1.75f), 0f, 8f, V(0f, 1f, 0f), 0.4f, scale: V(0.6f, 0.6f, 0.6f));
			}
		}

		private static void TreeStair(StructureBuild b)
		{
			float high = b.Number("High");
			if (high < 0.1f) high = b.Random.Between(5f, 12f);
			const float turn = BridgesParts.StairTurn, rise = BridgesParts.StairRise;
			bool bridge = b.Tick("Bridge");
			int steps = (int)Math.Round(high / rise), sections = (int)Math.Ceiling((high + 5f) / 4f);
			high = steps * rise;
			float x = bridge ? -5.5f : 0f, last = 0f;
			using (b.At(x, 0f, 0f))
			{
				// The stair goes round against the clock; it ends where the landing begins, whose bridge leaves towards +x.
				float end = 90f + 75f;
				for (int i = 0; i < sections; i++) b.Add(BridgesPart.TreeTrunk, 0f, 4f * i, 0f, i * 97f, scale: V(1f, 1f, 1f));
				b.Add(ConeTop, 0f, 4f * sections, 0f, scale: V(0.33f, 1f, 0.33f));
				for (int i = 1; i <= steps; i++) b.Add(BridgesPart.TreeStep, 0f, i * rise, 0f, end + (steps - i + 0.5f) * turn);
				b.Add(BridgesPart.TreeDeck, 0f, high, 0f, end);
				last = end + (steps + 0.5f) * turn;
				b.Street(StructureMath.Turn(V(0f, 0f, 1.75f), last + 14f));
				b.Goal("the landing", StructureMath.Turn(V(0f, high, 2.4f), end - 75f), 0.7f);
				if (steps > 30) b.Goal("the stair, halfway", StructureMath.Turn(V(0f, steps / 2 * rise, 1.6f), end + (steps - steps / 2 + 0.5f) * turn), 0.4f);
			}
			if (!bridge) return;
			// Over to a second trunk with a landing of its own.
			float a = x + 3.45f, c = 5.5f - 3.45f, length = c - a;
			b.Add(BridgesPart.RopeSpan12, (a + c) * 0.5f, high, 0f, scale: V(length / 12f, 0.35f, 1f));
			using (b.At(5.5f, 0f, 0f, 180f))
			{
				for (int i = 0; i < sections; i++) b.Add(BridgesPart.TreeTrunk, 0f, 4f * i, 0f, 40f + i * 71f, scale: V(0.96f, 1f, 0.96f));
				b.Add(ConeTop, 0f, 4f * sections, 0f, scale: V(0.33f, 1f, 0.33f));
				b.Add(BridgesPart.TreeDeck, 0f, high, 0f, 165f);
			}
			b.Goal("the other tree", V(5.5f - 2.4f, high, 0f), 0.7f);
		}

		/// <summary>What ends the trunk where the building ends; the crown belongs to the land's own trees.</summary>
		private const PieceRole ConeTop = PieceRole.StepBlock;
	}
}
