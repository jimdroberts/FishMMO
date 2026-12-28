using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Bridges, causeways and boardwalks. Every one runs along x, its middle at the pivot; the road meets the banks at y = 0,
	/// half the length to each side. Players come from the −x bank.
	/// </summary>
	internal static partial class BridgesTypes
	{
		private const string LengthTip = "From bank to bank, metres. 0 lets the seed choose.", DepthTip = "How far below the banks the bed lies, metres. 0 lets the seed choose.", WaterTip = "Water under it; a dry gap without.";

		internal static void Add(List<StructureType> list)
		{
			AddStone(list);
			AddTimber(list);
			AddHanging(list);
			AddStrange(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);

		/// <summary>The settings every bridge has.</summary>
		private static StructureType Crossing(this StructureType type, float min, float max, float shallow, float deep, bool water = true) => type.Walked()
			.Number("Length", min, max, 0f, LengthTip).Number("Depth", shallow, deep, 0f, DepthTip).Tick("Water", water, WaterTip);

		private static float Length(StructureBuild b, float from, float to)
		{
			float length = b.Number("Length");
			return length > 0.1f ? length : b.Random.Between(from, to);
		}

		private static float Depth(StructureBuild b, float from, float to)
		{
			float depth = b.Number("Depth");
			return depth > 0.1f ? depth : b.Random.Between(from, to);
		}

		/// <summary>Digs what the bridge crosses and says where players come from and where they want to go.</summary>
		private static void Gap(StructureBuild b, float length, float depth, float wide, float water = 0.6f, float outside = 1.6f, bool across = true)
		{
			float half = length * 0.5f;
			b.Lower(-half, -wide * 0.5f, half, wide * 0.5f, depth);
			if (b.Tick("Water")) b.Water(-depth * (1f - water));
			b.Street(V(-half - outside, 0f));
			b.Goal("the near end", V(-half + 0.4f, 0f), 0.8f);
			if (!across) return;
			b.Goal("the far bank", V(half + outside, 0f), 0.8f);
		}

		/// <summary>One part along a stretch of the road, scaled so that both ends are exact.</summary>
		private static void Stretch(StructureBuild b, Enum part, float x0, float x1, float module, float y = 0f, float wide = 1f, Facing facing = Facing.Any)
		{
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / module));
			float each = (x1 - x0) / count;
			for (int i = 0; i < count; i++) b.Add(part, x0 + each * (i + 0.5f), y, 0f, 0f, facing, V(each / module, 1f, wide));
		}

		/// <summary>Supports from under the road down into the bed: one stretched, or several on top of one another when it is deep.</summary>
		private static void Stand(StructureBuild b, Enum part, float x, float top, float bed, float high, float most = 1.7f, float yaw = 0f, float wide = 1f, float along = 1f)
		{
			float rise = top - bed;
			if (rise < 0.15f) return;
			int count = Math.Max(1, (int)Math.Ceiling(rise / (high * most)));
			float each = rise / count;
			for (int i = 0; i < count; i++) b.Add(part, x, top - i * each, 0f, yaw, scale: V(along, each / high, wide));
		}

		/// <summary>Reeds of the bank: stones and a few boulders where the bridge meets it.</summary>
		private static void Banks(StructureBuild b, float half, float wide, float depth, float chance = 0.7f)
		{
			for (int e = -1; e <= 1; e += 2)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					if (b.Chance(chance)) b.Add(PieceRole.RubbleHeap, e * (half - 0.55f), -depth, side * (wide + b.Random.Between(0.5f, 1.1f)), b.Random.Between(0f, 360f), scale: V(1f, 1f, 1f) * b.Random.Between(0.6f, 1.0f));
				}
			}
		}

		// ── Stone ──

		private static void AddStone(List<StructureType> list)
		{
			list.Add(new StructureType("bridge.stone-arch", "Stone bridge", "A bridge of dressed stone: one humped arch over a stream, or a level road on as many arches as the river needs.", StoneArch)
				.InPlaceOf("ArchBridge8", "ArchBridge14", "ArchBridge20", "ArchBridge28").Size(76f, 12f, 14f).Budget(120000, 10).Crossing(6f, 72f, 1.6f, 8f)
				.Choice("Form", new[] { "Humped", "Level, many arches" }, -1, "One rise from bank to bank (up to 34 m), or a level road that climbs at both ends.").Tick("Lamps", false, "Lanterns on posts at both ends.").Tick("Ruined", false, "The middle has fallen in; nobody crosses."));
			list.Add(new StructureType("bridge.packhorse", "Packhorse bridge", "A narrow steep arch of field stone with knee-high parapets, so that loads clear them.", Packhorse)
				.In("temperate", "cold", "mountain", "steppe", "swamp").Size(18f, 8.4f, 6f).Budget(20000, 7).Crossing(8f, 14f, 1.6f, 3f));
			list.Add(new StructureType("bridge.clapper", "Clapper bridge", "Slabs of moor stone laid from pile to pile of flat rocks, older than any road to it.", Clapper)
				.In("temperate", "cold", "mountain", "steppe", "swamp", "ice").Size(34f, 8f, 4f).Budget(45000, 6).Crossing(5f, 30f, 0.7f, 1.8f));
			list.Add(new StructureType("bridge.houses", "Bridge with houses", "A town's bridge: shops and dwellings on both sides of the road, arches below, a gate at one end when the town wants a toll.", Houses)
				.In("temperate", "coast", "desert", "mountain").Size(56f, 23f, 26f).Budget(330000, 12).Walked()
				.Whole("Arches", 3, 6, 0, "How many arches of 8 m carry it. 0 lets the seed choose.").Number("Depth", 3f, 8f, 0f, DepthTip).Tick("Water", true, WaterTip).Tick("Upper floors", true, "A second storey on some of the houses."));
			list.Add(new StructureType("bridge.viaduct", "Viaduct", "A level road high over a valley on two tiers of arches.", Viaduct)
				.In("temperate", "desert", "mountain", "coast").Size(90f, 12f, 30f).Budget(170000, 8).Walked()
				.Whole("Arches", 3, 10, 0, "How many arches of 8 m carry it. 0 lets the seed choose.").Number("Depth", 6f, 26f, 0f, DepthTip).Tick("Water", false, WaterTip));
			list.Add(new StructureType("bridge.aqueduct", "Aqueduct", "A water channel on tall arches with a path along it for those who keep it.", Aqueduct)
				.In("temperate", "desert", "coast").Size(90f, 14f, 30f).Budget(150000, 9).Walked()
				.Whole("Arches", 3, 10, 0, "How many arches of 8 m carry it. 0 lets the seed choose.").Number("Depth", 4f, 24f, 0f, DepthTip).Tick("Broken", false, "One arch is down; the water falls into the valley."));
			list.Add(new StructureType("bridge.causeway", "Causeway", "A paved bank that carries the road through shallow water or marsh, with culverts where the stream wants through.", Causeway)
				.In("temperate", "swamp", "coast", "sea", "desert").Size(66f, 10f, 5f).Budget(90000, 9).Crossing(10f, 60f, 0.8f, 1.2f).Tick("Culverts", true, "Small arches that let the water through.").Tick("Posts", true, "Way marks along the edge."));
			list.Add(new StructureType("bridge.stepping-stones", "Stepping stones", "Flat stones across a shallow stream, one stride apart.", SteppingStones)
				.InPlaceOf("StepStone").Size(24f, 6f, 2f).Budget(30000, 4).Crossing(4f, 20f, 0.3f, 0.6f).Number("Wander", 0f, 1f, -1f, "How far the line of stones strays. Below 0 lets the seed choose."));
			list.Add(new StructureType("bridge.dwarf", "Dwarf bridge", "A broad square-cut road over a chasm, gilded and unafraid, guarded by stone figures at both ends.", Dwarf)
				.In("mountain", "underground", "volcanic", "cold", "deep").Size(72f, 16f, 22f).Budget(200000, 9).Crossing(16f, 56f, 3f, 14f, false).Tick("Gates", true, "Pylons with guardians at both ends.").Tick("Braziers", true, "Fires along the road."));
		}

		private static void StoneArch(StructureBuild b)
		{
			float length = Length(b, 7f, 36f), depth = Depth(b, 1.8f, 3.4f), half = length * 0.5f;
			int form = b.Whole("Form");
			if (form < 0) form = length > 22f && b.Chance(0.5f) ? 1 : 0;
			// A single rise can only be stretched so far, and a level road needs room for its ramps.
			if (length > 34f) form = 1;
			if (length < 21f) form = 0;
			bool ruined = b.Tick("Ruined");
			Gap(b, length, depth, 9f, 0.62f, 1.6f, !ruined);
			if (form == 0)
			{
				BridgesPart part = length < 11f ? BridgesPart.Hump8 : length < 17f ? BridgesPart.Hump14 : length < 24.5f ? BridgesPart.Hump20 : BridgesPart.Hump28;
				float nominal = part == BridgesPart.Hump8 ? 8f : part == BridgesPart.Hump14 ? 14f : part == BridgesPart.Hump20 ? 20f : 28f, foot = part == BridgesPart.Hump8 ? 1.7f : part == BridgesPart.Hump14 ? 2.2f : part == BridgesPart.Hump20 ? 2.6f : 2.8f;
				StoneShapeOf(b, part, length / nominal, foot, depth, ruined);
				if (!ruined) b.Goal("the crown", V(0f, part == BridgesPart.Hump8 ? 0.95f : part == BridgesPart.Hump14 ? 1.6f : part == BridgesPart.Hump20 ? 2.1f : 2.3f), 1.2f);
			}
			else
			{
				int spans = Math.Max(1, (int)Math.Round(length / 8f) - 2), broken = ruined ? spans / 2 : -1;
				float each = length / (spans + 2), s = each / 8f;
				b.Add(BridgesPart.ArchRamp, -half + each * 0.5f, 0f, 0f, 0f, scale: V(s, 1f, 1f));
				b.Add(BridgesPart.ArchRamp, half - each * 0.5f, 0f, 0f, 180f, scale: V(s, 1f, 1f));
				for (int i = 0; i < spans; i++) b.Add(i == broken ? (Enum)Ruin(BridgesPart.ArchSpan) : BridgesPart.ArchSpan, -half + each * (i + 1.5f), 1f, 0f, scale: V(s, 1f, 1f));
				for (int i = 0; i <= spans; i++) Stand(b, BridgesPart.ArchPier, -half + each * (i + 1f), 1f + BridgesParts.SpanFoot + 0.3f, -depth - 0.4f, 2f);
				if (!ruined) b.Goal("the middle", V(0f, 1f), 1.2f);
			}
			if (b.Tick("Lamps"))
			{
				for (int e = -1; e <= 1; e += 2)
				{
					for (int side = -1; side <= 1; side += 2)
					{
						b.Add(BridgesPart.LampPost, e * (half + 0.4f), 0f, side * 1.85f, side > 0 ? 180f : 0f);
					}
				}
			}
			Banks(b, half, 1.7f, depth);
		}

		private static PieceRole Ruin(BridgesPart part) => (PieceRole)((int)part + BuiltinPiece.Broken);

		/// <summary>A humped bridge and whatever has to carry it further down than its own feet reach.</summary>
		private static void StoneShapeOf(StructureBuild b, BridgesPart part, float stretch, float foot, float depth, bool ruined)
		{
			b.Add(ruined ? (Enum)Ruin(part) : part, 0f, 0f, 0f, scale: V(stretch, 1f, 1f));
			if (depth <= foot) return;
			BridgesParts.StoneShape shape = part == BridgesPart.Hump8 ? BridgesParts.Hump8 : part == BridgesPart.Hump14 ? BridgesParts.Hump14 : part == BridgesPart.Hump20 ? BridgesParts.Hump20 : part == BridgesPart.Hump28 ? BridgesParts.Hump28 : BridgesParts.PackhorseShape;
			foreach (Vector2 pier in BridgesParts.Piers(shape))
			{
				float mid = (pier.x + pier.y) * 0.5f * stretch, wide = (pier.y - pier.x) * stretch;
				b.Add(BridgesPart.ArchPier, mid, -foot + 0.15f, 0f, 0f, scale: V((wide + 0.16f) / 1.84f, (depth - foot + 0.35f) / 2f, shape.Wide / 1.6f));
			}
		}

		private static void Packhorse(StructureBuild b)
		{
			float length = Length(b, 8.5f, 12.5f), depth = Depth(b, 1.7f, 2.6f), half = length * 0.5f;
			Gap(b, length, depth, 6f, 0.5f);
			StoneShapeOf(b, BridgesPart.Packhorse, length / 10f, 1.9f, depth, false);
			b.Goal("the crown", V(0f, 1.75f), 0.9f);
			Banks(b, half, 1.0f, depth, 0.9f);
		}

		private static void Clapper(StructureBuild b)
		{
			float length = Length(b, 6f, 18f), depth = Depth(b, 0.8f, 1.3f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.55f);
			int slabs = Math.Max(2, (int)Math.Round((length + 0.6f) / 2.6f));
			float whole = length + 0.6f, each = whole / slabs;
			for (int i = 0; i < slabs; i++)
			{
				float x = -whole * 0.5f + each * (i + 0.5f);
				b.Add(BridgesPart.ClapperSlab, x, 0.06f, b.Random.Between(-0.05f, 0.05f), b.Random.Between(-1.2f, 1.2f), scale: V(each / 2.6f, 1f, 1f));
				if (i > 0) b.Add(BridgesPart.ClapperPier, -whole * 0.5f + each * i, -0.18f, 0f, b.Random.Between(-4f, 4f), scale: V(1f, depth - 0.12f, 1f));
			}
			b.Goal("the middle", V(0f, 0.06f), 0.8f);
			Banks(b, half, 0.7f, depth, 0.5f);
		}

		/// <summary>Arches side by side, wide enough to build on, and what stands on them.</summary>
		private static void Houses(StructureBuild b)
		{
			int arches = b.Whole("Arches");
			if (arches == 0) arches = 3 + b.Random.Range(3);
			const float wide = 13.3f;
			float length = arches * 8f, half = length * 0.5f, depth = Depth(b, 4f, 6f);
			Gap(b, length, depth, 18f, 0.5f, 2f);
			for (int i = 0; i < arches; i++) b.Add(BridgesPart.ArchStreet, -half + 8f * (i + 0.5f), 0f, 0f);
			for (int i = 1; i < arches; i++) Stand(b, BridgesPart.ArchPier, -half + 8f * i, BridgesParts.SpanFoot + 0.3f, -depth - 0.4f, 2f, wide: wide / 3.25f);
			// Nobody builds with clay over a river.
			Facing lower = b.Ground == Facing.Adobe ? Facing.Stone : b.Ground;
			// Lots of 6 m along both sides, some of them open to the view of the river.
			int lots = (int)((length - 1f) / 6f);
			float start = -lots * 3f;
			for (int side = -1; side <= 1; side += 2)
			{
				int open = b.Random.Range(lots);
				for (int i = 0; i < lots; i++)
				{
					float x = start + 6f * (i + 0.5f);
					using (b.At(x, 0f, side * 4.6f, side > 0 ? 180f : 0f))
					{
						if (i == open && lots > 2)
						{
							// A gap between the houses with a parapet and a bench.
							for (int k = -1; k <= 1; k++) b.Add(PieceRole.Parapet, k * 2f, 0f, -1.85f, 180f, scale: V(1f, 1f, 1f));
							b.Add(PieceRole.Bench, 0f, 0f, -1.35f);
							if (b.Chance(0.5f)) b.Add(PieceRole.Barrel, 1.7f, 0f, -1.2f);
							b.Goal("the lookout", V(0f, 0f, 0.4f), 0.8f);
							continue;
						}
						bool shop = b.Chance(0.55f), two = b.Tick("Upper floors") && b.Chance(0.6f);
						int face = b.Random.Range(3);
						string front = shop ? (face == 0 ? "SD" : face == 1 ? "DS" : "Do") : face == 0 ? "oD" : "Do", back = b.Chance(0.5f) ? "oo" : "o#";
						b.Room(V(0f, 0f), 2, 2, front, "##", back, "##", lower, false, false, false, true);
						b.Floor(-2f, -2f, 2, 2, 0.03f, Facing.Board);
						b.Goal(shop ? "a shop" : "a house", V(0f, 0f, 0f), 0.9f);
						b.Closed(V(0.4f, 1.6f, 0.3f));
						if (shop)
						{
							b.Add(PieceRole.Counter, face == 1 ? 0.6f : -0.6f, 0f, -0.9f, 0f);
							b.Add(PieceRole.Shelf, 0f, 0f, -1.75f);
						}
						else
						{
							b.Add(PieceRole.Table, face == 0 ? -0.9f : 0.9f, 0f, -1.05f);
							b.Add(PieceRole.Stool, face == 0 ? 0.2f : -0.2f, 0f, -1.15f);
						}
						float top = StructureBuild.High;
						if (two)
						{
							b.Storey = 1;
							b.Floor(-2f, -2f, 2, 2, top, Facing.Board);
							b.Room(V(0f, top), 2, 2, b.Chance(0.5f) ? "oo" : "o#", "##", "oo", "##", b.Upper, false, false, false);
							top += StructureBuild.High;
						}
						b.Roof(V(0f, top), 2, 2, RoofForm.Gable, b.Pitch, Facing.Any, b.Chance(0.6f));
						b.Storey = 0;
					}
				}
			}
			for (int e = -1; e <= 1; e += 2) for (int side = -1; side <= 1; side += 2) b.Add(BridgesPart.Bollard, e * (half - 0.3f), 0f, side * 2.2f);
			b.Goal("the middle of the road", V(0f, 0f), 1f);
		}

		private static void Viaduct(StructureBuild b)
		{
			int arches = b.Whole("Arches");
			if (arches == 0) arches = 4 + b.Random.Range(5);
			float depth = b.Number("Depth");
			if (depth < 0.1f) depth = b.Random.Between(9f, 20f);
			float half = arches * 4f;
			Gap(b, arches * 8f, depth, 10f, 0.25f);
			for (int i = 0; i < arches; i++) b.Add(BridgesPart.ArchSpan, -half + 8f * (i + 0.5f), 0f, 0f);
			Below(b, arches, depth, BridgesParts.SpanFoot, 1.75f / 1.6f);
			b.Goal("the middle", V(0f, 0f), 1f);
		}

		/// <summary>Tiers of arches and tall piers from the feet of the spans down to the valley floor, which rises towards both ends.</summary>
		private static void Below(StructureBuild b, int arches, float depth, float foot, float wide)
		{
			float half = arches * 4f;
			for (int i = 1; i < arches; i++)
			{
				float y = foot + 0.3f;
				Stand(b, BridgesPart.ArchPier, -half + 8f * i, y, -depth - 0.3f, 2f, 1.6f, 0f, wide, depth < 12f ? 1f : 1.17f);
			}
			// The lower tier only where the valley is deep.
			if (depth < 12f) return;
			for (int i = 0; i < arches; i++) b.Add(BridgesPart.ArchTier, -half + 8f * (i + 0.5f), foot - 1.4f, 0f, scale: V(1f, 1f, 0.94f));
		}

		private static void Aqueduct(StructureBuild b)
		{
			int arches = b.Whole("Arches");
			if (arches == 0) arches = 4 + b.Random.Range(4);
			float depth = b.Number("Depth");
			if (depth < 0.1f) depth = b.Random.Between(6f, 14f);
			bool broken = b.Tick("Broken");
			float half = arches * 4f;
			b.Lower(-half, -6f, half, 6f, depth);
			b.Street(V(-half - 1.4f, 0f, 0.7f));
			b.Goal("the near end", V(-half + 0.6f, 0f, 0.7f), 0.7f);
			int gone = broken ? 1 + b.Random.Range(arches - 1) : -1;
			for (int i = 0; i < arches; i++)
			{
				float x = -half + 8f * (i + 0.5f);
				b.Add(i == gone ? (Enum)Ruin(BridgesPart.AqueductSpan) : BridgesPart.AqueductSpan, x, 0f, 0f);
			}
			Below(b, arches, depth, -5f, 1f);
			if (broken) return;
			b.Goal("the middle", V(0f, 0f, 0.7f), 0.8f);
			b.Goal("the far end", V(half + 1.2f, 0f, 0.7f), 0.8f);
		}

		private static void Causeway(StructureBuild b)
		{
			float length = Length(b, 16f, 40f), depth = Depth(b, 0.85f, 1.15f), half = length * 0.5f;
			Gap(b, length, depth, 8f, 0.7f);
			int parts = Math.Max(2, (int)Math.Round(length / 4f)), culvert = b.Tick("Culverts") ? 2 + b.Random.Range(2) : 0;
			float each = length / parts;
			for (int i = 0; i < parts; i++)
			{
				float x = -half + each * (i + 0.5f);
				if (culvert > 0 && i % 4 == culvert - 1 && i < parts - 1)
				{
					b.Add(BridgesPart.ArchBare, x, 0f, 0f, scale: V(each / 8f, (depth + 0.05f) / 3.2f, 1.82f / 1.6f));
					for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.Coping, x, 0f, side * 1.66f, side > 0 ? 0f : 180f, scale: V(each / 2f, 1f, 1f));
				}
				else b.Add(BridgesPart.Causeway, x, 0f, 0f, i % 2 * 180f, scale: V(each / 4f, (depth + 0.05f) / 1.25f, 1f));
				if (b.Tick("Posts") && i % 2 == 1)
				{
					float side = i % 4 == 1 ? 1f : -1f;
					b.Add(BridgesPart.Bollard, x, 0.02f, side * 1.66f);
				}
			}
			b.Goal("the middle", V(0f, 0f), 1f);
		}

		private static void SteppingStones(StructureBuild b)
		{
			float length = Length(b, 5f, 14f), depth = Depth(b, 0.35f, 0.5f), half = length * 0.5f, wander = b.Number("Wander");
			if (wander < 0f) wander = b.Random.Value();
			b.Lower(-half, -2.6f, half, 2.6f, depth);
			if (b.Tick("Water")) b.Water(Math.Min(-0.28f, -depth * 0.62f));
			b.Street(V(-half - 1.2f, 0f));
			b.Goal("the far bank", V(half + 1.2f, 0f), 0.8f);
			int stones = Math.Max(4, (int)Math.Round((length - 0.68f) / 1.02f) + 1);
			float phase = b.Random.Between(0f, 6f), waves = b.Random.Between(0.7f, 1.5f), top = -0.17f;
			// One stride never leads farther aside than a stone is wide.
			float stray = wander * Math.Min(0.9f, 0.3f * stones / (6.3f * waves));
			for (int i = 0; i < stones; i++)
			{
				// The first and the last lie against the banks.
				float t = i / (stones - 1f), x = -half + 0.34f + (length - 0.68f) * t, z = stray * (float)(Math.Sin(phase + t * Math.PI * 2.0 * waves) - Math.Sin(phase + (t < 0.5f ? 0.0 : 1.0) * Math.PI * 2.0 * waves) * Math.Abs(t * 2f - 1f));
				b.Add(BridgesPart.StepStone, x, top + b.Random.Between(-0.01f, 0.02f), z, b.Random.Between(-16f, 16f), scale: V(b.Random.Between(0.95f, 1.03f), 1f, b.Random.Between(0.95f, 1.15f)));
			}
			for (int i = 0; i < stones / 3; i++) b.Add(PieceRole.Rubble, b.Random.Between(-half + 0.6f, half - 0.6f), -depth, (b.Chance(0.5f) ? 1f : -1f) * b.Random.Between(1.5f, 2.2f), b.Random.Between(0f, 360f), scale: V(0.6f, 0.6f, 0.6f));
			b.Goal("the middle", V(0f, top), 1.3f);
		}

		private static void Dwarf(StructureBuild b)
		{
			float length = Length(b, 22f, 46f), depth = Depth(b, 4.5f, 11f), half = length * 0.5f;
			Gap(b, length, depth, 13f, 0.3f, b.Tick("Gates") ? 3.4f : 1.6f);
			int spans = Math.Max(2, (int)Math.Round(length / 8f));
			float each = length / spans;
			for (int i = 0; i < spans; i++) b.Add(BridgesPart.DwarfSpan, -half + each * (i + 0.5f), 0f, 0f, scale: V(each / 8f, 1f, 1f));
			for (int i = 1; i < spans; i++)
			{
				Stand(b, BridgesPart.DwarfPier, -half + each * i, BridgesParts.SpanFoot, -depth - 0.3f, 2f, 1.4f);
				if (!b.Tick("Braziers") || i % 2 == 0) continue;
				for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.Brazier, -half + each * i, 0.94f, side * 1.93f, scale: V(0.62f, 0.62f, 0.62f));
			}
			if (b.Tick("Gates"))
			{
				b.Add(BridgesPart.DwarfGate, -half - 0.95f, 0f, 0f);
				b.Add(BridgesPart.DwarfGate, half + 0.95f, 0f, 0f, 180f);
			}
			b.Goal("the middle", V(0f, 0f), 1f);
		}
	}
}
