using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Towers that carry a light, and the slender ones that people are called from.</summary>
	internal static partial class TowersTypes
	{
		private static void Harbours(List<StructureType> list)
		{
			list.Add(new StructureType("tower.lighthouse", "Lighthouse", "A tapering tower with a stair inside, a gallery round its head and a lamp whose lenses turn.", Lighthouse)
				.InPlaceOf("Lighthouse").Size(15f, 16f, 40f).Budget(90000, 14).Walked()
				.Whole("Floors", 3, 7, 0, "Floors under the lamp. 0 lets the seed choose.")
				.Choice("Skin", new[] { "Stone", "Banded" }, -1, "Bare masonry, or whitewash with painted bands."));
			list.Add(new StructureType("tower.lighthouse-rock", "Lighthouse on a rock", "A lighthouse that stands on a rock in the surf, with steps cut up to its door.", LighthouseRock)
				.In("coast").Size(31f, 31f, 40f).Budget(100000, 15).Walked()
				.Whole("Floors", 3, 5, 0, "Floors under the lamp. 0 lets the seed choose.")
				.Choice("Skin", new[] { "Stone", "Banded" }, -1, "Bare masonry, or whitewash with painted bands."));
			list.Add(new StructureType("tower.pharos", "Great beacon", "An old wonder: a lighthouse in stages, each set back on the one below, with a great open fire on its top.", Pharos)
				.In("coast", "desert", "mediterranean").Size(24f, 20f, 36f).Budget(130000, 14).Walked()
				.Whole("Stages", 1, 2, 0, "Storeys of the broad stage at the foot. 0 lets the seed choose.")
				.Whole("Floors", 2, 4, 0, "Floors of the tower on it. 0 lets the seed choose."));
			list.Add(new StructureType("tower.minaret", "Minaret", "A slender round tower with a winding stair, a balcony high up and an onion dome.", Minaret)
				.In("desert", "mediterranean").Size(8f, 9f, 34f).Budget(70000).Walked()
				.Whole("Turns", 3, 6, 0, "Turns of the stair up to the balcony. 0 lets the seed choose.")
				.Tick("Lower balcony", true, "A second ring of corbels half way up."));
		}

		private static void Lighthouse(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			var foot = new Vector3(0f, Plinth, 0f);
			Facing skin = b.Choice("Skin") == "Banded" ? Facing.Adobe : Facing.Stone;
			const float slim = TowersParts.Taper;
			float Radius(int i) => 3.55f / (float)Math.Pow(slim, floors - 1 - i);
			float low = Radius(0), high = Radius(floors);
			b.RoundRing(foot, low, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, low * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			b.Ring(PieceRole.Torch, foot + new Vector3(0f, 1.75f, 0f), low * 0.985f, 2, -21f, 42f);
			Leaf(b, foot, low, 0);
			int turn = b.Random.Range(4);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, Radius, (i, floor, r) =>
			{
				b.RoundRing(floor, r, k => i == 0 && k == 0 ? TowersPart.TaperDoor : i > 0 && (k + turn + i) % 4 == 0 ? TowersPart.TaperWindow : (Enum)TowersPart.TaperWall, skin);
			});

			// The lamp room stands in the middle of a floor that runs out over the wall as a gallery.
			float s = high / 3f;
			b.RoundFloor(climbed.Top, high * 1.03f, Facing.Stone, climbed.Open);
			b.RoundRing(climbed.Top, high * 1.03f, TowersPart.Gallery);
			b.Goal("the gallery", climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, 2.9f * s), climbed.Lands + 20f), 0.5f);
			Vector3 lamp = climbed.Top + new Vector3(0f, 0.001f, 0f);
			var glass = new Vector3(0.96f * s, 1f, 0.96f * s);
			for (int k = 0; k < 12; k++) b.Add(TowersPart.LampPanes, lamp, k * 30f, Facing.Any, glass);
			b.Turning(TowersPart.LampLens, lamp + new Vector3(0f, 0.3f, 0f), 0f, new Vector3(0f, 1f, 0f), 24f);
			b.Storey = floors + 1;
			var dome = new Vector3(0.62f * s, 0.52f, 0.62f * s);
			for (int k = 0; k < 12; k++) b.Add(TowersPart.Dome, lamp + new Vector3(0f, 2.36f, 0f), k * 30f, Facing.Any, dome);
			b.Add(PieceRole.ConeTip, lamp + new Vector3(0f, 2.36f + 1.5f, 0f), 0f, Facing.Any, new Vector3(0.9f, 0.9f, 0.9f));
		}

		private static void LighthouseRock(StructureBuild b)
		{
			const float high = 3.6f;
			float turn = b.Random.Range(4) * 90f + 45f;
			b.Add(TowersPart.SeaRock, new Vector3(0f, high, 0f), turn, Facing.Any, new Vector3(1.72f, high / 4.2f, 1.72f));
			Vector3 edge = b.Steps(new Vector3(0f, 0f, 6.3f + StructureBuild.StairRun(high)), 0f, high, 2f);
			b.Add(PieceRole.Floor, new Vector3(0f, high, edge.z - 0.7f), 0f, Facing.Stone, new Vector3(1f, 1f, 0.8f));
			int floors = b.Whole("Floors"), skin = b.Choice("Skin") == "Banded" ? 1 : 0;
			b.Nest("tower.lighthouse", new Vector3(0f, high, 0f), 0f, 1f, s => s.With("Floors", floors).With("Skin", skin));
			b.Goal("the rock", new Vector3(3.6f, high, 3.6f), 1f);
		}

		private static void Pharos(StructureBuild b)
		{
			int stages = b.Whole("Stages"), floors = b.Whole("Floors");
			const int cells = 6;
			const float line = cells, face = line + Out;
			float high = stages * High;
			// The broad stage is solid: a stair climbs along its right side.
			for (int i = 0; i < stages; i++)
			{
				b.Storey = i;
				b.ThickRoom(new Vector3(0f, i * High, 0f), cells, cells);
				if (i > 0) b.BandOf(new Vector3(0f, i * High, 0f), cells, cells);
			}
			b.Storey = 0;
			b.Course(TowersPart.KeepBatter, TowersPart.KeepBatterCorner, Vector3.zero, cells, cells, (side, i) => side == 1);
			var top = new Vector3(0f, high, 0f);
			float run = StructureBuild.StairRun(high), end = -line + 2.2f;
			Vector3 landed = b.Steps(new Vector3(face + 1f, 0f, end + run), 0f, high);
			b.Street(new Vector3(face + 1f, 0f, end + run + 1.2f));
			b.Landing(landed, 0f, 2f, 2f, high);
			b.Storey = stages;
			b.Cells(PieceRole.Floor, -line, -line, cells, cells, high, Facing.Stone);
			b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, top, cells, cells);
			float edge = line + TowersMasonry.Reach(false);
			for (int side = 0; side < 4; side++)
			{
				float yaw = side * 90f;
				Vector3 from = StructureMath.Turn(new Vector3(-edge, 0f, edge), yaw), to = StructureMath.Turn(new Vector3(edge, 0f, edge), yaw);
				// Open where the stair comes up.
				if (side == 1) to = new Vector3(edge, 0f, end + 0.05f);
				b.Run(PieceRole.Parapet, top + from, top + to, StructureBuild.Cell, Facing.Stone);
				b.Add(PieceRole.ParapetPost, top + from, 0f, Facing.Any, new Vector3(1.5f, 1.3f, 1.5f));
			}
			b.Add(PieceRole.ParapetPost, top + new Vector3(edge, 0f, end + 0.05f));
			b.Goal("the terrace", top + new Vector3(5f, 0f, 5f));
			b.Goal("the far terrace", top + new Vector3(-5.2f, 0f, -5.2f));
			for (int k = 0; k < 4; k++) if (k != 1) b.Add(PieceRole.Brazier, top + StructureMath.Turn(new Vector3(line - 0.3f, 0f, line - 0.3f), k * 90f));

			using (b.At(top))
			{
				Vector3 head = b.SquareShaft(3, floors, true, stages);
				b.Storey = stages + floors;
				b.Battlements(head, 3, 3, true, false);
				b.Pedestal(head + new Vector3(0f, 0.8f, 0f), 0f, 1.6f, 0.8f);
				b.Add(TowersPart.FireBowl, head + new Vector3(0f, 0.8f, 0f), 45f, Facing.Any, new Vector3(1.15f, 1.2f, 1.15f));
			}
		}

		private static void Minaret(StructureBuild b)
		{
			int turns = b.Whole("Turns");
			const float r = 2.45f, start = 30f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.RoundRing(foot, r * 1.32f, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, r * 1.42f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			// A stouter first storey closes over the shaft with a shoulder.
			b.RoundRing(foot, r * 1.3f, k => k == 0 ? PieceRole.RoundDoor : k % 3 == 0 ? PieceRole.RoundWindow : PieceRole.RoundWall);
			Leaf(b, foot, r * 1.3f, 0);
			var shoulder = new Vector3(r * 1.3f / 3f, 0.3f, r * 1.3f / 3f);
			for (int k = 0; k < 12; k++) b.Add(PieceRole.RoundFoot, foot + new Vector3(0f, High + 0.3f, 0f), k * 30f, Facing.Any, shoulder);
			b.RoundFloor(foot, r * 1.3f, Facing.Stone);
			b.Goal("the way in", foot + new Vector3(0f, 0f, 1.6f), 0.5f);

			// The stair fills the shaft: one turn to a storey.
			int steps = turns * 16;
			float end = start;
			for (int i = 0; i < steps; i++)
			{
				b.Storey = i / 16;
				end = start + i * 22.5f;
				b.Add(PieceRole.SpiralStep, foot + new Vector3(0f, (i + 1) * StructureMeasures.Riser, 0f), end, Facing.Any, new Vector3(1.4f, 1f, 1.4f));
			}
			int lower = b.Tick("Lower balcony") && turns > 3 ? (turns + 1) / 2 : -1;
			for (int i = 0; i < turns; i++)
			{
				b.Storey = i;
				var at = foot + new Vector3(0f, i * High, 0f);
				int off = b.Random.Range(6);
				if (i > 0) b.RoundRing(at, r, k => (k + off) % 6 == 0 && i != lower ? PieceRole.RoundSlit : PieceRole.RoundWall);
				if (i == 0) continue;
				if (i == lower)
				{
					b.RoundRing(at, r, PieceRole.RoundMachicolation);
					b.RoundRing(at, r * 1.1f, PieceRole.RoundFoot, Facing.Any, 0.12f);
					b.RoundRing(at + new Vector3(0f, 0.28f, 0f), r * 1.04f, PieceRole.RoundBand);
				}
				else b.RoundRing(at, r, PieceRole.RoundBand);
			}

			b.Storey = turns;
			Vector3 top = foot + new Vector3(0f, turns * High, 0f);
			for (int i = 0; i < 2; i++) b.Add(PieceRole.RoundFloorCore, top - new Vector3(0f, i * 0.001f, 0f), end + 17f + i * 26f, Facing.Stone, new Vector3(1.32f, 1f, 1.32f));
			// A door stands where the stair lands.
			using (b.At(top, end - 7.5f - 8f))
			{
				b.RoundRing(Vector3.zero, r, PieceRole.RoundMachicolation);
				for (int k = 0; k < 12; k++) b.Add(TowersPart.Gallery, Vector3.zero, k * 30f);
				b.RoundRing(Vector3.zero, r, k => k % 2 == 0 ? PieceRole.RoundDoor : PieceRole.RoundWall);
				for (int k = 0; k < 6; k++) b.Add(TowersPart.FloorPatch, StructureMath.Turn(new Vector3(0f, 0f, k == 1 ? 2.08f : 2.2f), k * 60f), k * 60f, Facing.Stone, new Vector3(1.05f, 0.95f, k == 1 ? 0.62f : 0.4f));
				b.Goal("the balcony", StructureMath.Turn(new Vector3(0f, 0f, 3f), 60f), 0.5f);
				b.Goal("the far side of the balcony", StructureMath.Turn(new Vector3(0f, 0f, 3f), 240f), 0.5f);
			}

			b.Storey = turns + 1;
			Vector3 crown = top + new Vector3(0f, High, 0f);
			b.RoundRing(crown + new Vector3(0f, 0.2f, 0f), r * 1.06f, PieceRole.RoundFoot, Facing.Any, 0.3f);
			b.RoundRing(crown + new Vector3(0f, 0.22f, 0f), r * 1.08f, PieceRole.RoundBand);
			for (int k = 0; k < 12; k++) b.Add(TowersPart.OnionDome, crown + new Vector3(0f, 0.2f, 0f), k * 30f, Facing.Any, new Vector3(1.95f, 1.6f, 1.95f));
			b.Add(PieceRole.ConeTip, crown + new Vector3(0f, 0.2f + 3.6f * 1.6f - 0.1f, 0f), 0f, Facing.Any, new Vector3(0.8f, 1.3f, 0.8f));
		}
	}
}
