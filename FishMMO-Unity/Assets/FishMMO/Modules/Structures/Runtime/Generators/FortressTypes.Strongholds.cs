using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Strongholds that are no castles: a ring of earth and logs, a star of brick, a hold in steps up a mountain.</summary>
	internal static partial class FortressTypes
	{
		private static void Strongholds(List<StructureType> list)
		{
			list.Add(new StructureType("fort.hill", "Hill fort", "A ring of earth with logs on it, a gate of timber, round houses under great thatched cones.", HillFort)
				.Whole("Houses", 3, 6, 0, "Round houses inside. 0 lets the seed choose.")
				.Size(56f, 58f, 16f).Budget(240000, 19).Walked());
			list.Add(new StructureType("fort.star", "Star fort", "Low sloping ramparts of brick with turf on top; four pointed bastions leave no foot of wall unseen.", StarFort)
				.Choice("Middle", new[] { "Barracks", "Great hall", "Open" }, -1, "What stands in the yard.")
				.Size(62f, 62f, 17f).Budget(300000, 24).Walked());
			list.Add(new StructureType("fort.mountain-hold", "Mountain hold", "Three terraces of masonry, each on the shoulders of the last, with one long stair up through their gates to the tower.", MountainHold)
				.Whole("Breadth", 14, 17, 0, "Cells of 2 m from side to side, rounded down to an even number. 0 lets the seed choose.")
				.Size(48f, 54f, 36f).Budget(300000, 24).Walked());
		}

		// ── The ring on the hill ──

		private static void HillFort(StructureBuild b)
		{
			int houses = b.Whole("Houses");
			const int sides = 14;
			float r = houses > 4 ? 23f : 20f, each = 360f / sides, half = r * (float)Math.Tan(Math.PI / sides);
			for (int k = 0; k < sides; k++)
			{
				using (b.At(Vector3.zero, k * each))
				{
					if (k == 0)
					{
						// The way in: the bank stops on both sides of a gate of logs.
						const float gap = 2.6f;
						for (int s = -1; s <= 1; s += 2)
						{
							b.Run(WallsPart.EarthBank, V(s > 0 ? gap + 0.8f : -half, 0f, r), V(s > 0 ? half : -gap - 0.8f, 0f, r), 2f);
							b.Add(WallsPart.EarthMound, s * (gap + 0.8f), 0f, r);
							b.Add(WallsPart.Palisade, V(s * (gap - 0.35f), 0f, r), 0f, Facing.Any, V(0.42f, 1.12f, 1f));
							Logs(s > 0 ? gap : -half, s > 0 ? half : -gap);
						}
						b.Add(WallsPart.PalisadeGate, V(0f, 0f, r), 0f, Facing.Any, V(1f, 1.05f, 1f));
						b.Door(WallsPart.PalisadeGateLeaf, V(-1.38f, 0f, r), 0f, 95f);
						b.Door(WallsPart.PalisadeGateLeaf, V(1.38f, 0f, r), 180f, -95f);
						for (int s = -1; s <= 1; s += 2) b.Add(PieceRole.Torch, V(s * 1.85f, 1.9f, r + 0.22f));
					}
					else
					{
						b.Run(WallsPart.EarthBank, V(-half, 0f, r), V(half, 0f, r));
						Logs(-half, half);
						if (k % 2 == 0) b.Run(WallsPart.StakeHedge, V(-half * 0.8f, 0f, r + 3.4f), V(half * 0.8f, 0f, r + 3.4f));
					}
					b.Add(WallsPart.EarthMound, half, 0f, r);
					b.Add(WallsPart.PalisadePost, V(half, 1.4f, r + 0.1f), 0f, Facing.Any, V(1.1f, 0.75f, 1.1f));
				}
			}
			// A lookout beside the gate, the houses in a ring, the fire in the middle.
			b.Nest("tower.watch-timber", V(r * 0.36f, 0f, r - 7.2f), 180f, 1f, s => s.With("Storeys", 2f).With("Lookout", 0f), false);
			float start = b.Random.Between(-8f, 8f);
			for (int i = 0; i < houses; i++)
			{
				float angle = 75f + start + (i + 0.5f) * 230f / houses;
				bool chief = i == houses / 2;
				float wide = chief ? 4.5f : b.Random.Between(3.3f, 3.9f), from = r - wide - 5.4f;
				using (b.At(StructureMath.Turn(V(0f, 0f, from), angle), angle + 180f + b.Random.Between(-14f, 14f))) RoundHouse(b, wide, chief);
			}
			b.Add(PieceRole.FirePit, 0f, 0f, 0f);
			for (int i = 0; i < 4; i++) b.Add(FurniturePart.Bench, StructureMath.Turn(V(0f, 0f, 2.1f), i * 90f + 20f), i * 90f + 200f, Facing.Log);
			b.Add(FortressPart.Standard, 1.7f, 0f, -1.7f);
			b.Add(PieceRole.HayBale, -r * 0.42f, 0f, r * 0.5f, 30f);
			b.Add(PieceRole.HayBale, -r * 0.42f + 1.3f, 0f, r * 0.54f, 75f);
			b.Add(PieceRole.Barrel, -r * 0.3f, 0f, r * 0.62f);
			b.Goal("the fire", V(0f, 0f, 3.4f));
			b.Goal("inside the gate", V(0f, 0f, r - 3.4f));
			b.Street(V(0f, 0f, r + 6f));

			void Logs(float x0, float x1)
			{
				int count = Math.Max(1, (int)Math.Round((x1 - x0) * 0.5f));
				float one = (x1 - x0) / count;
				for (int i = 0; i < count; i++) b.Add(WallsPart.Palisade, V(x0 + one * (i + 0.5f), 1.4f, r + 0.1f), 0f, Facing.Any, V(one * 0.5f, 0.7f, 1f));
			}
		}

		/// <summary>A low round wall under a thatched cone that comes down almost to the ground.</summary>
		private static void RoundHouse(StructureBuild b, float r, bool chief)
		{
			const float y = 0.02f;
			b.Storey = 0;
			b.RoundRing(V(0f, y, 0f), r, k => k == 0 ? PieceRole.RoundDoor : chief && k % 4 == 2 ? PieceRole.RoundSlit : PieceRole.RoundWall);
			b.RoundFloor(V(0f, y, 0f), r, Facing.Stone);
			b.Closed(V(0.4f, 1.65f, 0.3f));
			b.Goal(chief ? "the chief's house" : "a round house", V(0f, y, 0.9f), 0.9f);
			b.Add(PieceRole.FirePit, V(0f, y, -0.4f), 0f, Facing.Any, V(0.75f, 1f, 0.75f));
			float inside = r * 0.8f;
			for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.Cot, StructureMath.Turn(V(0f, y, inside - 0.35f), 180f + k * 62f), k * 62f + 90f, Facing.Thatch, V(0.85f, 1f, 0.85f));
			b.Add(FurniturePart.Pot, StructureMath.Turn(V(0f, y, inside - 0.5f), 50f), 0f);
			b.Add(PieceRole.Chest, StructureMath.Turn(V(0f, y, inside - 0.15f), 180f), 0f);
			if (chief) for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.Standard, V(k * 1.6f, 0f, r + 0.9f));
			b.Storey = 1;
			// The straw lies on the walls and comes down outside them to just over a head.
			b.ConeRoof(V(0f, High - 0.82f, 0f), r + 0.75f, (r + 0.75f) * 1.12f, Facing.Thatch);
			b.Storey = 0;
		}

		// ── The star ──

		private static void StarFort(StructureBuild b)
		{
			const float s = 17f, inner = 11.5f, neck = 7f, flank = 5f, point = 25.5f, top = 3.2f;
			string middle = b.Choice("Middle");
			// One side: the curtain, the flank of a bastion, its two faces, the next flank; turned four times.
			var trace = new List<Vector3>();
			for (int k = 0; k < 4; k++)
			{
				foreach (Vector3 p in new[] { V(-neck, 0f, s), V(neck, 0f, s), V(neck + 1.2f, 0f, s + flank), V(point, 0f, point), V(s + flank, 0f, neck + 1.2f) }) trace.Add(StructureMath.Turn(p, k * 90f));
			}
			b.Storey = 0;
			for (int i = 0; i < trace.Count; i++)
			{
				Vector3 from = trace[i], to = trace[(i + 1) % trace.Count];
				if (i == 0)
				{
					// The gate stands in the middle of the front.
					b.Run(FortressPart.ScarpWall, from, V(-2f, 0f, s));
					b.Run(FortressPart.ScarpWall, V(2f, 0f, s), to);
				}
				else b.Run(FortressPart.ScarpWall, from, to);
				b.Add(FortressPart.ScarpQuoin, from);
				if (i % 5 == 3)
				{
					// The box on the point looks along both faces.
					b.Storey = 1;
					b.Add(FortressPart.SentryBox, from * (1f + 0.35f / point), i / 5 * 90f + 45f);
					b.Storey = 0;
				}
			}
			// The gate: an arch through the rampart, a passage behind it.
			b.Add(TowersPart.KeepGate, V(0f, 0.02f, s - 0.3f));
			b.Door(WallsPart.TownGateLeaf, V(-1.39f, 0.03f, s - 0.18f), 0f, 86f);
			b.Door(WallsPart.TownGateLeaf, V(1.39f, 0.03f, s - 0.18f), 180f, -86f);
			b.Add(PieceRole.Parapet, V(-1f, 3.3f, s + 0.2f), 0f, Facing.Stone);
			b.Add(PieceRole.Parapet, V(1f, 3.3f, s + 0.2f), 0f, Facing.Stone);
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 a = V(k * 2f, 0f, s - 0.4f), c = V(k * 2f, 0f, inner);
				b.Run(WallsPart.BrickWall, k > 0 ? c : a, k > 0 ? a : c, 2f, Facing.Any);
				b.Walls(k > 0 ? a : c, k > 0 ? c : a, "###", Facing.Brick, false);
				b.Add(PieceRole.Torch, V(k * 1.86f, 1.85f, s - 2.6f), k > 0 ? 270f : 90f);
			}
			b.Goal("the passage", V(0f, 0f, inner + 2f));
			// Turf over the ramparts: squares of 2 m where they fit whole, of 1 m along the edges.
			b.Storey = 1;
			const float reach = 26f;
			for (float x = -reach + 1f; x < reach; x += 2f)
			{
				for (float z = -reach + 1f; z < reach; z += 2f)
				{
					if (Math.Abs(x) < inner - 1f && Math.Abs(z) < inner - 1f && Math.Max(Math.Abs(x), Math.Abs(z)) < inner - 1f) continue;
					int covered = 0;
					for (int i = 0; i < 4; i++) if (Within(x + (i % 2) - 0.5f, z + (i / 2) - 0.5f, -0.45f)) covered++;
					if (covered == 0) continue;
					if (covered == 4)
					{
						b.Add(FortressPart.RampartTop, V(x, top, z), 0f);
						continue;
					}
					for (int i = 0; i < 4; i++)
					{
						float px = x + (i % 2) - 0.5f, pz = z + (i / 2) - 0.5f;
						if (Within(px, pz, -0.45f)) b.Add(FortressPart.RampartTop, V(px, top, pz), 0f, Facing.Any, V(0.5f, 1f, 0.5f));
					}
				}
			}
			// Inside, a wall holds the earth; two stairs climb along it.
			b.Storey = 0;
			for (int k = 0; k < 4; k++)
			{
				using (b.At(Vector3.zero, k * 90f))
				{
					const int cells = 11;
					string row = new string('#', cells);
					if (k == 0) row = "####...####";
					b.Walls(V(inner - 0.5f, 0f, inner), V(-inner + 0.5f, 0f, inner), row, Facing.Brick, false);
					b.Storey = 1;
					b.Run(PieceRole.Coping, V(inner - 0.5f, top - 0.05f, inner), V(-inner + 0.5f, top - 0.05f, inner));
					b.Storey = 0;
				}
			}
			float run = StructureBuild.StairRun(top);
			for (int k = -1; k <= 1; k += 2)
			{
				float line = k * (inner - 1.05f);
				b.Steps(V(line, 0f, -inner + 3.4f + run), 0f, top, 1.8f);
				b.Landing(V(line, top + 0.01f, -inner + 3.42f), 0f, 1.8f, 2.42f, top + 0.01f);
			}
			// An engine in each bastion.
			b.Storey = 1;
			for (int k = 0; k < 4; k++)
			{
				float angle = k * 90f + 45f;
				b.Add(FortressPart.Ballista, StructureMath.Turn(V(0f, top, 26f), angle), angle);
				b.Add(FortressPart.StoneShot, StructureMath.Turn(V(1.8f, top, 24f), angle), angle);
				b.Goal("bastion " + (k + 1), StructureMath.Turn(V(0f, top, 22.5f), angle));
			}
			b.FlagAt(V(inner + 2.5f, top, inner + 2.5f), 1.6f);
			b.Storey = 0;
			if (middle == "Barracks") b.Nest("fort.barracks", V(0f, 0f, -4.4f), 0f, 1f, x => x.With("Length", 8f));
			else if (middle == "Great hall") b.Nest("fort.great-hall", V(0f, 0f, -1.6f), 0f, 1f, x => x.With("Length", 7f).With("Feast", 0f));
			else
			{
				Well(b, V(0f, 0f, 0f), 0f);
				Shelter(b, V(0f, 0f, -7.6f), 5, 2, 2.8f, RoofForm.Gable);
				for (int i = 0; i < 4; i++) b.Add(PieceRole.Crate, V(-3f + i * 1.7f, 0f, -8.2f), i * 13f);
				b.Add(PieceRole.Barrel, 3.6f, 0f, -7.6f);
			}
			b.Goal("the yard", V(-6f, 0f, 8f));
			b.Street(V(0f, 0f, s + 5f));

			bool Within(float x, float z, float margin)
			{
				if (Math.Max(Math.Abs(x), Math.Abs(z)) < inner) return false;
				bool inside = false;
				float near = float.MaxValue;
				for (int i = 0, j = trace.Count - 1; i < trace.Count; j = i++)
				{
					Vector3 p = trace[i], q = trace[j];
					if ((p.z > z) != (q.z > z) && x < (q.x - p.x) * (z - p.z) / (q.z - p.z) + p.x) inside = !inside;
					Vector3 d = q - p, v = V(x, 0f, z) - p;
					float t = Math.Max(0f, Math.Min(1f, (v.x * d.x + v.z * d.z) / (d.x * d.x + d.z * d.z)));
					near = Math.Min(near, StructureMath.Length(v - d * t));
				}
				return inside && near > -margin;
			}
		}

		// ── The mountain hold ──

		private static void MountainHold(StructureBuild b)
		{
			int wide = b.Whole("Breadth") / 2 * 2;
			float x = wide, side = b.Chance(0.5f) ? 1f : -1f;
			const float y0 = 0.02f, y1 = y0 + High, y2 = y1 + High, y3 = y2 + High, za = 20f, zb = 8f, zc = -4f, back = -18f;
			float edge = TowersMasonry.Reach(false);

			// ── The lowest walls, the gate and the court ──
			b.Storey = 0;
			string gate = Flank(wide / 2 - 1, 1) + "GG" + Flank(wide / 2 - 1, 0);
			b.FootOf(V(0f, y0, 1f), wide, 19);
			b.ThickRoom(V(0f, y0, 1f), wide, 19, gate, Flank(6, 0) + new string('#', 13), new string('#', wide), new string('#', 13) + Flank(6, 1));
			GateLeaves(b, 0f, y0, za);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(PieceRole.Torch, V(k * 1.95f, 1.75f, za + Out + 0.02f));
				b.Storey = 1;
				b.Add(PieceRole.Banner, V(k * 3.4f, y1 - 0.35f, za + Out + 0.05f));
				b.Storey = 0;
				HalfTower(b, V(k * (x + 2.7f), 0f, za + 2.7f), 3.4f, true);
			}
			for (int i = 0; i < wide; i++) for (int n = 0; n < 6; n++) b.Add(PieceRole.Floor, V(-x + 1f + i * 2f, y0, za - 1f - n * 2f), 0f, Facing.Stone);
			b.Thick(V(-x, y0, zb), V(x, y0, zb), new string('#', wide));

			// ── The walk round the court lies level with the second terrace ──
			b.Storey = 1;
			for (int i = 0; i < wide; i++)
			{
				b.Add(PieceRole.Floor, V(-x + 1f + i * 2f, y1, za - 1f), 0f, Facing.Stone);
				for (float z = zb - 1f; z > zc; z -= 2f) b.Add(PieceRole.Floor, V(-x + 1f + i * 2f, y1, z), 0f, Facing.Stone);
				for (float z = zc - 1f; z > back; z -= 2f) b.Add(PieceRole.Floor, V(-x + 1f + i * 2f, y2, z), 0f, Facing.Stone);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				b.Storey = 1;
				for (int n = 0; n < 5; n++) b.Add(PieceRole.Floor, V(k * (x - 1f), y1, zb + 1f + n * 2f), 0f, Facing.Stone);
				b.Storey = 2;
				for (int n = 0; n < 6; n++) b.Add(PieceRole.Floor, V(k * (x - 1f), y2, zc + 1f + n * 2f), 0f, Facing.Stone);
				// Rails to the inside, posts under them.
				b.Storey = 1;
				b.Run(PieceRole.Rail, V(k * (x - 2f), y1, zb + Out + 0.1f), V(k * (x - 2f), y1, za - 2f));
				b.Storey = 2;
				b.Run(PieceRole.Rail, V(k * (x - 2f), y2, zc + Out + 0.1f), V(k * (x - 2f), y2, zb));
				b.Run(PieceRole.Rail, V(k * (x - 2f), y2, zb - 0.06f), V(k * x, y2, zb - 0.06f));
				for (int n = 0; n < 3; n++)
				{
					b.Storey = 0;
					b.Add(PieceRole.DeckPost, V(k * (x - 2.1f), y0, za - 2.1f - n * 4f), 180f, Facing.Any, V(1.3f, (High - 0.2f) / 2.62f, 1.3f));
					b.Storey = 1;
					b.Add(PieceRole.DeckPost, V(k * (x - 2.1f), y1, zb - 0.2f - n * 4.6f), 180f, Facing.Any, V(1.3f, (High - 0.2f) / 2.62f, 1.3f));
				}
			}
			b.Storey = 1;
			b.Run(PieceRole.Rail, V(-x + 2f, y1, za - 2f), V(x - 2f, y1, za - 2f));
			Vector3 low = V(0f, y1, 0f);
			b.Run(TowersPart.KeepCap, low + V(-x, 0f, za), low + V(x, 0f, za));
			b.Run(TowersPart.KeepCap, low + V(x, 0f, za), low + V(x, 0f, zb + Out));
			b.Run(TowersPart.KeepCap, low + V(-x, 0f, zb + Out), low + V(-x, 0f, za));
			b.Run(PieceRole.Battlement, low + V(-x - edge, 0f, za + edge), low + V(x + edge, 0f, za + edge));
			b.Run(PieceRole.Battlement, low + V(x + edge, 0f, za + edge), low + V(x + edge, 0f, zb + Out));
			b.Run(PieceRole.Battlement, low + V(-x - edge, 0f, zb + Out), low + V(-x - edge, 0f, za + edge));

			// ── The second terrace and the wall that carries the third ──
			b.Storey = 1;
			b.ThickRoom(V(0f, y1, -5f), wide, 13, "", Flank(6, 1) + new string('#', 7), new string('#', wide), new string('#', 7) + Flank(6, 0));
			b.Run(TowersPart.KeepBand, V(x, y1, zb), V(x, y1, back));
			b.Run(TowersPart.KeepBand, V(-x, y1, back), V(-x, y1, zb));
			b.Run(TowersPart.KeepBand, V(x, y1, back), V(-x, y1, back));
			b.Thick(V(-x, y1, zc), V(x, y1, zc), new string('#', wide));
			Climbing(side * (x - 4f), y0, zb, y1);
			b.Storey = 2;
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 a = V(k * x, y2, k > 0 ? zb : zc), c = V(k * x, y2, k > 0 ? zc : zb), o = V(k * edge, 0f, 0f);
				b.Run(TowersPart.KeepCap, a, c);
				b.Run(PieceRole.Battlement, a + o, c + o);
			}
			Climbing(-side * (x - 4f), y1, zc, y2);

			// ── The upper ward ──
			b.Storey = 2;
			b.ThickRoom(V(0f, y2, -11f), wide, 7, "", Flank(7, 0), Flank(wide, 1), Flank(7, 1));
			b.Run(TowersPart.KeepBand, V(x, y2, zc), V(x, y2, back));
			b.Run(TowersPart.KeepBand, V(-x, y2, back), V(-x, y2, zc));
			b.Run(TowersPart.KeepBand, V(x, y2, back), V(-x, y2, back));
			b.Storey = 3;
			Vector3 high = V(0f, y3, 0f);
			b.Run(TowersPart.KeepCap, high + V(x, 0f, zc), high + V(x, 0f, back));
			b.Run(TowersPart.KeepCap, high + V(x, 0f, back), high + V(-x, 0f, back));
			b.Run(TowersPart.KeepCap, high + V(-x, 0f, back), high + V(-x, 0f, zc));
			b.Run(PieceRole.Battlement, high + V(x + edge, 0f, zc), high + V(x + edge, 0f, back - edge));
			b.Run(PieceRole.Battlement, high + V(x + edge, 0f, back - edge), high + V(-x - edge, 0f, back - edge));
			b.Run(PieceRole.Battlement, high + V(-x - edge, 0f, back - edge), high + V(-x - edge, 0f, zc));
			b.Add(PieceRole.BattlementCorner, high + V(x + edge, 0f, back - edge), 180f);
			b.Add(PieceRole.BattlementCorner, high + V(-x - edge, 0f, back - edge), 270f);
			using (b.At(V(0f, y2, 0f)))
			{
				b.Storey = 2;
				b.Nest("tower.square", V(side * (x - 4.6f), 0f, back + 5.2f), 0f, 1f, s => s.With("Floors", 4f).With("Breadth", 0f));
				b.Nest("fort.barracks", V(-side * (x - 9.6f), 0f, back + 5.1f), 0f, 1f, s => s.With("Length", 8f).With("Storeys", 0f));
			}

			// ── What stands about ──
			b.Storey = 0;
			b.Add(PieceRole.Barrel, V(-side * (x - 0.7f), y0, zb + 1.7f));
			b.Add(PieceRole.Barrel, V(-side * (x - 1.6f), y0, zb + 1.6f));
			b.Add(PieceRole.HayBale, V(-side * (x - 0.9f), y0, zb + 4f), 90f);
			b.Add(FortressPart.SpearRack, V(-side * (x - 0.17f), y0, zb + 7f), side * 90f);
			b.Add(PieceRole.FirePit, V(-side * (x - 6f), y0, zb + 4.4f));
			b.Storey = 1;
			b.Add(PieceRole.Brazier, V(0f, y1, zb - 1.2f));
			for (int i = 0; i < 3; i++) b.Add(FortressPart.Pell, V((i - 1) * 2.4f + side * 2f, y1, zc + 4.2f), i * 47f);
			b.Add(FortressPart.StoneShot, V(side * (x - 3.2f), y1, zc + 2.4f));
			b.Storey = 0;
			b.Goal("the court", V(0f, y0, za - 6f));
			b.Goal("over the gate", V(0f, y1, za - 1f), 0.9f);
			b.Goal("the second terrace", V(0f, y1, 1.6f));
			b.Goal("the upper ward", V(0f, y2, zc - 1.6f));
			b.Street(V(0f, 0f, za + 5f));

			string Flank(int count, int phase)
			{
				var row = new char[count];
				for (int i = 0; i < count; i++) row[i] = (i + phase) % 3 == 1 ? 's' : '#';
				return new string(row);
			}

			// A stair to the edge of a terrace, the battlements along that edge with a gap for it.
			void Climbing(float at, float from, float line, float to)
			{
				const float half = 1.1f;
				int storey = b.Storey;
				b.Steps(V(at, from, line + Out + StructureBuild.StairRun(High)), 0f, High, half * 2f);
				b.Storey = storey;
				for (int n = -1; n <= 1; n += 2) b.Add(TowersPart.FloorPatch, V(at + n * half * 0.5f, to + 0.002f, line + Out * 0.5f), 0f, Facing.Stone, V(half, 1f, Out + 0.02f));
				float x0 = -x + 2f, x1 = x - 2f;
				if (at - half > x0 + 0.2f)
				{
					b.Run(TowersPart.KeepCap, V(x0, to, line), V(at - half, to, line));
					b.Run(PieceRole.Battlement, V(x0, to, line + edge), V(at - half, to, line + edge));
				}
				if (at + half < x1 - 0.2f)
				{
					b.Run(TowersPart.KeepCap, V(at + half, to, line), V(x1, to, line));
					b.Run(PieceRole.Battlement, V(at + half, to, line + edge), V(x1, to, line + edge));
				}
			}
		}
	}
}
