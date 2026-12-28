using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The great ones: a keep, and castles put together from walls, towers, gatehouses and halls.</summary>
	internal static partial class FortressTypes
	{
		private static void Castles(List<StructureType> list)
		{
			list.Add(new StructureType("fort.keep", "Keep", "The last refuge: stores, hall, chamber and guard one above another behind thick walls, entered by a stair high up.", Keep)
				.InPlaceOf("Keep")
				.Whole("Floors", 4, 6, 0, "Floors under the top. 0 lets the seed choose.")
				.Whole("Breadth", 6, 8, 0, "Cells of 2 m along the front. 0 lets the seed choose.")
				.Choice("Corners", new[] { "Plain", "Turrets", "Round turrets" }, -1, "What stands on its corners.")
				.Tick("Furnished", true, "Stores, tables, beds and arms.")
				.Size(23f, 20f, 35f).Budget(200000, 20).Walked());
			list.Add(new StructureType("fort.castle", "Castle", "Four round towers, four walls, a gatehouse; in the yard a keep, a hall and whatever a garrison needs.", Castle)
				.Whole("Breadth", 40, 54, 0, "Metres from tower to tower, rounded down to an even number. 0 lets the seed choose.")
				.Choice("Heart", new[] { "Keep", "Great hall", "Both" }, -1, "What stands in the yard.")
				.Tick("Moat", false, "Water round it and a bridge to the gate.")
				.Size(76f, 80f, 32f).Budget(480000, 28).Walked());
			list.Add(new StructureType("fort.concentric", "Ringed castle", "One castle inside another: a low wall with half towers, a strip to die in, then the high one.", Ringed)
				.Size(84f, 92f, 30f).Budget(450000, 24).Walked());
			list.Add(new StructureType("fort.motte", "Motte and bailey", "A tower on a mound with a steep stair up to it, and a palisaded yard at its foot.", Motte)
				.Choice("Tower", new[] { "Timber", "Stone" }, -1, "What stands on the mound.")
				.Size(48f, 78f, 40f).Budget(260000, 24).Walked());
			list.Add(new StructureType("fort.palisade", "Palisade fort", "A frontier fort of logs: a walk all round, barracks, stores and a lookout.", LogFort)
				.Whole("Breadth", 28, 40, 0, "Metres from side to side, rounded down to an even number. 0 lets the seed choose.")
				.Size(48f, 48f, 30f).Budget(260000, 22).Walked());
		}

		// ── The keep ──

		private static void Keep(StructureBuild b)
		{
			int floors = b.Whole("Floors"), wide = b.Whole("Breadth");
			const int deep = 6;
			string corners = b.Choice("Corners");
			bool corbels = corners == "Plain";
			var foot = V(0f, Plinth, 0f);
			float x = wide, z = deep, door = -x + 9f;
			int turn = b.Random.Range(2);
			Vector3 top = b.Stack(foot, wide, deep, floors, (i, side) =>
			{
				var row = new char[side % 2 == 0 ? wide : deep];
				for (int n = 0; n < row.Length; n++)
				{
					bool hole = (n + turn + (side & 1)) % 2 == 0;
					// The stair climbs along the back's right end as seen from inside, and the left's first cells.
					bool stair = side == 2 && n >= wide - 3 || side == 3 && n < 3;
					row[n] = !hole ? '#' : i == 0 ? (n % 4 == 0 ? 's' : '#') : stair ? 's' : i == 1 || i == floors - 1 ? 's' : 'w';
				}
				if (i == 1 && side == 0)
				{
					row[3] = '#';
					row[4] = 'D';
					row[5] = '#';
				}
				return new string(row);
			});
			b.Storey = 0;
			b.Course(TowersPart.KeepBatter, TowersPart.KeepBatterCorner, foot, wide, deep, (s, i) => s == 0);
			// Strips of masonry up the corners and the middle of the sides.
			for (int k = -1; k <= 1; k += 2)
			{
				for (int s = -1; s <= 1; s += 2)
				{
					b.Add(TowersPart.Buttress, V(k * (x + Out - 0.03f), 0.3f, s * 1f + (s > 0 ? 1f : -1f)), k * 90f, Facing.Any, V(1f, 1.9f, 0.8f));
				}
			}
			Forestair(b, V(door, Plinth + High, z), Plinth + High);
			b.Goal("the stores", foot + V(x - 2f, 0f, 0.4f));
			b.Goal("the hall", foot + V(x - 3.4f, High, 0.6f));
			b.Goal("the chamber", foot + V(x - 3.4f, High * 2f, 0.6f));
			for (int i = 0; i < floors; i++) b.Closed(foot + V(x - 2.4f, i * High + 1.65f, 0.7f));
			b.Storey = floors;
			Crown(b, top, wide, deep, corbels, corners);
			if (b.Tick("Furnished")) KeepRooms(b, foot, x, z, floors);
			b.Storey = 0;
		}

		/// <summary>A stone stair along a wall up to a door in it, with a landing and a wall round the landing.</summary>
		/// <param name="door">The door's sill, on the line of a thick wall that faces +z.</param>
		private static void Forestair(StructureBuild b, Vector3 door, float rise)
		{
			const float wide = 2f;
			float line = door.z + Out + 1f, run = StructureBuild.StairRun(rise);
			b.Steps(V(door.x - 1f - run, 0f, line), 270f, rise, wide);
			b.Block(V(door.x - 1f, rise - 0.2f, line), 270f, wide, 2f, rise - 0.2f);
			b.Add(PieceRole.Floor, V(door.x, rise, line), 0f, Facing.Stone);
			b.Add(PieceRole.Floor, V(door.x, rise, line - 0.5f), 0f, Facing.Stone, V(1.001f, 1.001f, 0.5f));
			b.Add(PieceRole.Parapet, V(door.x, rise, line + 0.86f), 0f, Facing.Stone);
			b.Add(PieceRole.Parapet, V(door.x + 0.86f, rise, line), 90f, Facing.Stone);
			b.Add(PieceRole.ParapetPost, V(door.x + 0.86f, rise, line + 0.86f), 0f, Facing.Stone);
			b.Add(PieceRole.ParapetPost, V(door.x - 0.86f, rise, line + 0.86f), 270f, Facing.Stone);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, V(door.x + k * 1.15f, rise + 1.75f, door.z + Out + 0.02f));
			b.Goal("the door", V(door.x, rise, line));
		}

		/// <summary>What stands on the last floor of a <see cref="TowersMasonry.Stack"/>: battlements, a house over the stair, turrets.</summary>
		private static void Crown(StructureBuild b, Vector3 top, int wide, int deep, bool corbels, string corners)
		{
			float x = wide, z = deep, reach = TowersMasonry.Reach(corbels), cap = -x + 6f + Out, side = -z + 6f + Out;
			b.Course(corbels ? TowersPart.KeepCorbels : TowersPart.KeepCap, corbels ? TowersPart.KeepCorbelsCorner : TowersPart.KeepCapCorner, top, wide, deep);
			using (b.At(top))
			{
				b.Run(PieceRole.Battlement, V(-x - reach, 0f, z + reach), V(x + reach, 0f, z + reach));
				b.Run(PieceRole.Battlement, V(x + reach, 0f, z + reach), V(x + reach, 0f, -z - reach));
				b.Run(PieceRole.Battlement, V(x + reach, 0f, -z - reach), V(corbels ? -x - reach : cap, 0f, -z - reach));
				b.Run(PieceRole.Battlement, V(-x - reach, 0f, corbels ? -z - reach : side), V(-x - reach, 0f, z + reach));
				b.Add(PieceRole.BattlementCorner, V(-x - reach, 0f, z + reach), 0f);
				b.Add(PieceRole.BattlementCorner, V(x + reach, 0f, z + reach), 90f);
				b.Add(PieceRole.BattlementCorner, V(x + reach, 0f, -z - reach), 180f);
				if (corbels) b.Add(PieceRole.BattlementCorner, V(-x - reach, 0f, -z - reach), 270f);
				b.Goal("the top", V(x - 2.6f, 0f, 0.8f));
				// The house over the stair.
				Vector3 core = V(3f - x, 0f, 3f - z);
				b.ThickRoom(core, 3, 3, "#s#", "##D", "s##", "#s#");
				b.Closed(core + V(0.9f, 1.65f, 0.9f));
				b.Storey++;
				Vector3 roof = core + V(0f, High, 0f);
				if (b.Chance(0.5f))
				{
					b.Cells(PieceRole.Floor, core.x - 3f, core.z - 3f, 3, 3, roof.y, Facing.Stone);
					b.Battlements(roof, 3, 3, false);
					b.FlagAt(roof + V(-2.6f, 0f, -2.6f));
				}
				else
				{
					b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, roof, 3, 3);
					b.Cells(PieceRole.Floor, core.x - 3f, core.z - 3f, 3, 3, roof.y - 0.01f, Facing.Board);
					b.Spire(roof + V(0f, 0.18f, 0f), 4.25f, 3.6f + 2.2f * b.Pitch, 4);
				}
				b.Storey--;
				if (corners == "Round turrets") RoundTurrets();
				else if (corners == "Turrets") SquareTurrets();
				b.Add(PieceRole.Brazier, V(x - 0.7f, 0f, corners == "Turrets" ? 0f : z - 0.7f));

				void RoundTurrets()
				{
					Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
					for (int k = 0; k < 4; k++)
					{
						if (k == 2) continue;
						Vector3 corner = V((k < 2 ? 1f : -1f) * (x + Out - 0.1f), 0f, (k == 0 || k == 3 ? 1f : -1f) * (z + Out - 0.1f));
						b.Add(TowersPart.Bartizan, corner, k * 90f + 45f);
						b.Add(TowersPart.BartizanRoof, corner + V(0f, 2.08f, 0f), k * 90f, cover);
					}
				}

				void SquareTurrets()
				{
					for (int k = 0; k < 4; k++)
					{
						if (k == 2) continue;
						float sx = k < 2 ? 1f : -1f, sz = k == 0 || k == 3 ? 1f : -1f;
						Vector3 at = V(sx * (x - 1f), 0f, sz * (z - 1f));
						b.ThickRoom(at, 1, 1, sz > 0 ? "s" : "#", sx > 0 ? "s" : "#", sz < 0 ? "s" : "#", sx < 0 ? "s" : "#");
						b.Storey++;
						b.Add(PieceRole.Floor, at + V(0f, High, 0f), 0f, Facing.Stone);
						b.Battlements(at + V(0f, High, 0f), 1, 1, false);
						b.Storey--;
					}
				}
			}
		}

		private static void KeepRooms(StructureBuild b, Vector3 foot, float x, float z, int floors)
		{
			const float line = 0.17f;
			// Stores.
			b.Storey = 0;
			using (b.At(foot))
			{
				for (int i = 0; i < 4; i++) b.Add(PieceRole.Barrel, x - 0.55f, 0f, z - 0.6f - i * 0.95f, b.Random.Range(360));
				b.Add(FurniturePart.WineRack, -1.4f, 0f, z - line, 180f);
				b.Add(FurniturePart.Shelving, 1f, 0f, z - line, 180f);
				b.Add(FurniturePart.Shelving, 3.05f, 0f, z - line, 180f);
				b.Add(PieceRole.Crate, x - 0.7f, 0f, -z + 0.8f);
				b.Add(PieceRole.Crate, x - 1.9f, 0f, -z + 0.7f, 90f);
				b.Add(PieceRole.Sacks, x - 0.6f, 0f, -z + 2.2f, 270f);
				b.Add(FurniturePart.WeaponRack, x - 4.2f, 0f, -z + line, 0f, Facing.Timber);
				b.Add(FurniturePart.Shackles, -x + 0.15f, 0f, 2.4f, 90f);
				b.Add(FurniturePart.Cot, -x + 0.75f, 0f, 3.8f, 90f, Facing.Thatch);
				b.Add(PieceRole.Torch, V(x - 0.15f, 1.85f, 0f), 270f);
			}
			// The hall: the fire in the right wall, the lord's chair before the back.
			b.Storey = 1;
			using (b.At(foot + V(0f, High, 0f)))
			{
				b.Add(FurniturePart.Fireplace, x - line, 0f, 0.6f, 270f, Facing.Stone);
				float middle = (x - 1f) * 0.5f + 0.2f;
				b.Add(FurniturePart.Dais, V(middle, 0f, -z + line), 0f, Facing.Any, V(1.25f, 1f, 0.8f));
				b.Add(FurniturePart.Throne, V(middle, 0.36f, -z + 0.35f));
				for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.Standard, middle + k * 2.4f, 0f, -z + 0.6f);
				Board(b, V(middle - 1f, 0f, 0.4f), 90f, true, 1.2f);
				b.Add(FortressPart.ShieldRow, V(-x + 0.14f, 1.9f, 2.6f), 90f);
				b.Add(PieceRole.Bench, -x + line, 0f, 3.8f, 90f);
				b.Add(FurniturePart.WeaponRack, x - 1.4f, 0f, z - line, 180f, Facing.Timber);
				b.Add(PieceRole.Torch, V(-0.4f - 1.4f, 1.85f, z - 0.15f), 180f);
			}
			// The chamber.
			b.Storey = 2;
			using (b.At(foot + V(0f, High * 2f, 0f)))
			{
				b.Add(FurniturePart.DoubleBed, x - 2.4f, 0f, -z + line);
				b.Add(FurniturePart.NightStand, x - 0.6f, 0f, -z + line);
				b.Add(FurniturePart.Rug, x - 2.6f, 0.01f, -1.6f);
				b.Add(PieceRole.Wardrobe, x - line, 0f, -2.4f, 270f);
				b.Add(FurniturePart.Desk, x - line, 0f, 2.6f, 270f);
				b.Add(PieceRole.Chair, x - 1.5f, 0f, 2.6f, 90f);
				b.Add(FurniturePart.Bookcase, 0.4f, 0f, z - line, 180f, Facing.Timber);
				b.Add(FurniturePart.Tapestry, V(-x + 0.16f, 0.4f, 2.6f), 90f);
				b.Add(FurniturePart.ArmourStand, -x + 0.8f, 0f, z - 0.8f, 135f, Facing.Metal);
				b.Add(PieceRole.Chest, -2.4f, 0f, z - line, 180f);
				b.Add(PieceRole.Candle, 2.1f, 0f, z - 0.6f);
			}
			// The guard under the roof.
			for (int i = 3; i < floors; i++)
			{
				b.Storey = i;
				using (b.At(foot + V(0f, High * i, 0f)))
				{
					for (float at = -z + 1.2f; at < z - 1.5f; at += 2.6f) b.Add(FurniturePart.Bunk, x - line, 0f, at, 270f);
					b.Add(FortressPart.SpearRack, 0.8f, 0f, z - line, 180f);
					b.Add(PieceRole.Chest, -2.2f, 0f, z - line, 180f);
					Board(b, V(1.4f, 0f, 1.4f), 0f, false);
					b.Add(PieceRole.Barrel, -x + 0.7f, 0f, z - 0.7f);
				}
			}
		}

		// ── Walls and towers in a ring ──

		/// <summary>A stretch of castle wall from the left to the right as seen from inside.</summary>
		private static void Curtain(StructureBuild b, Vector3 from, Vector3 to, int walk, bool stairs, bool corbels)
		{
			b.Nest("wall.curtain", (from + to) * 0.5f, StructureMath.YawAlong(to - from), 1f, s => s.With("Length", StructureMath.Length(to - from)).With("Walk", walk).With("Stairs", stairs ? 1f : 0f).With("Ends", 0f).With("Shape", 0f).With("Gate", 0f).With("Head", corbels ? 1f : 0f));
		}

		/// <summary>Four corner towers, the walls between them and a gatehouse in the front one.</summary>
		private static void Ward(StructureBuild b, float x, float z, bool wallTowers, int top)
		{
			const int walk = 2;
			const float gap = 4.25f, drum = 10.02f;
			// Roofs on the towers or corbels under the walks: both together are more than a castle can carry.
			bool corbels = b.Chance(0.5f) && top == 0;
			b.Nest("fort.gatehouse", V(0f, 0f, z - 3f), 0f, 1f, s => s.With("Wall doors", 1f).With("Top", top));
			var corners = new[] { V(x, 0f, z), V(x, 0f, -z), V(-x, 0f, -z), V(-x, 0f, z) };
			for (int k = 0; k < 4; k++) b.Nest("tower.corner", corners[k], k * 90f, 1f, s => s.With("Walk", walk).With("Top", top).With("Wall stubs", 0f));
			Curtain(b, V(-x + gap, 0f, z), V(-drum, 0f, z), walk, false, corbels);
			Curtain(b, V(drum, 0f, z), V(x - gap, 0f, z), walk, false, corbels);
			for (int k = 1; k < 4; k++)
			{
				float half = (k == 2 ? x : z) - gap, off = k == 2 ? z : x;
				using (b.At(Vector3.zero, k * 90f))
				{
					if (wallTowers && k == 1)
					{
						const float shoulder = 3f;
						b.Nest("tower.wall", V(0f, 0f, off), 0f, 1f, s => s.With("Walk", walk).With("Top", top).With("Wall stubs", 0f));
						Curtain(b, V(-half, 0f, off), V(-shoulder, 0f, off), walk, false, corbels);
						Curtain(b, V(shoulder, 0f, off), V(half, 0f, off), walk, k == 1, corbels);
					}
					else
					{
						Curtain(b, V(-half, 0f, off), V(half, 0f, off), walk, k == 3, corbels);
						if (wallTowers) HalfTower(b, V(0f, 0f, off + 3.7f), 3.2f, top == 1, 3);
					}
				}
			}
		}

		/// <summary>A well under a little roof.</summary>
		private static void Well(StructureBuild b, Vector3 at, float yaw)
		{
			using (b.At(at, yaw))
			{
				b.RoundRing(V(0f, -2.4f, 0f), 1.05f, PieceRole.RoundWall, Facing.Any, 1.02f);
				b.RoundRing(V(0f, 0.86f, 0f), 1.1f, PieceRole.RoundBand);
				Shelter(b, Vector3.zero, 1, 1, 2.6f, RoofForm.Hip);
				b.Add(FurniturePart.Bucket, 1.4f, 0f, 0.3f);
			}
		}

		private static void Castle(StructureBuild b)
		{
			float half = b.Whole("Breadth") / 2, deep = half + b.Random.Between(-1, 3);
			string heart = b.Choice("Heart");
			int top = b.Random.Range(2);
			bool moat = b.Tick("Moat");
			Ward(b, half, deep, half > 23f && heart != "Both", top);
			float back = -deep + 1f;
			float side = b.Chance(0.5f) ? 1f : -1f;
			if (heart != "Great hall")
			{
				b.Nest("fort.keep", V(heart == "Both" ? side * (half - 9.5f) : -side * (half - 11.6f), 0f, back + 9f), 0f, 1f, s => s.With("Floors", 4f).With("Breadth", 6f));
			}
			if (heart != "Keep")
			{
				float at = -side * (half - 11.2f);
				b.Nest("fort.great-hall", V(at, 0f, back + 11.5f), 0f, 1f, s => s.With("Length", heart == "Both" ? 7f : 8f).With("Feast", heart == "Both" ? 0f : 1f));
			}
			// Lean-tos along the free wall, a well, drill posts.
			float wall = -side * (half - 4.2f);
			if (heart != "Both") b.Nest("fort.barracks", V(side * (half - 7.4f), 0f, 0.5f), side > 0 ? 270f : 90f, 1f, s => s.With("Length", 8f).With("Storeys", 0f));
			Shelter(b, V(wall, 0f, 8f), 3, 2, 2.8f, RoofForm.Gable, 0f, 90f);
			b.Add(PieceRole.HayBale, wall, 0f, 9.4f, 12f);
			b.Add(PieceRole.HayBale, wall + 0.3f, 0f, 6.6f, 80f);
			b.Add(PieceRole.Sacks, wall + side * 0.6f, 0f, 8f, 200f);
			Well(b, V(-side * 5.4f, 0f, 6.4f), 20f);
			for (int i = 0; i < 3; i++) b.Add(FortressPart.Pell, V(side * (3.6f + i * 2f), 0f, deep - 12.5f), b.Random.Range(360));
			b.Add(FortressPart.SpearRack, side * 11f, 0f, deep - 1.9f, 180f);
			b.Goal("the yard", V(0f, 0f, 6f));
			float road = deep + 1f + 6f;
			if (moat) Moat(b, half, deep);
			else b.Street(V(0f, 0f, road));
		}

		/// <summary>Water round a square of walls and a bridge of stone to its gate.</summary>
		private static void Moat(StructureBuild b, float x, float z)
		{
			const float near = 5.6f, broad = 5f, level = -0.9f, bed = 2.6f;
			float x0 = x + near, z0 = z + near, x1 = x0 + broad, z1 = z0 + broad;
			b.Lower(-x1, z0, x1, z1, bed);
			b.Lower(-x1, -z1, x1, -z0, bed);
			b.Lower(x0, -z0, x1, z0, bed);
			b.Lower(-x1, -z0, -x0, z0, bed);
			b.Water(level);
			// Banks of masonry, their tops level with the ground.
			for (int k = 0; k < 4; k++)
			{
				float along = k % 2 == 0 ? x0 : z0, off = k % 2 == 0 ? z0 : x0, wide = k % 2 == 0 ? x1 : z1, far = k % 2 == 0 ? z1 : x1;
				using (b.At(Vector3.zero, k * 90f))
				{
					b.Run(WallsPart.MortaredWall, V(-along, -1.86f, off - 0.3f), V(along, -1.86f, off - 0.3f), 4f);
					b.Run(WallsPart.MortaredWall, V(wide, -1.86f, far + 0.3f), V(-wide, -1.86f, far + 0.3f), 4f);
				}
			}
			b.Add(FortressPart.DrawbridgeDeck, 0f, 0.03f, z0);
			for (int k = -1; k <= 1; k += 2) b.Run(PieceRole.DeckRail, V(k * 1.55f, 0.03f, k > 0 ? z1 : z0), V(k * 1.55f, 0.03f, k > 0 ? z0 : z1));
			b.Goal("the bridge", V(0f, 0.03f, z0 + 2.5f));
			b.Street(V(0f, 0f, z1 + 4f));
		}

		private static void Ringed(StructureBuild b)
		{
			const float x = 20f, z = 20f, strip = 9.5f;
			int top = b.Random.Range(2);
			Ward(b, x, z, false, top);
			b.Nest("fort.war-room", V(-7.5f, 0f, -z + 9f), 25f);
			Shelter(b, V(6f, 0f, -z + 3.4f), 5, 2, 2.8f, RoofForm.Gable);
			b.Add(FurniturePart.Anvil, 4f, 0f, -z + 4f, 30f);
			b.Add(FurniturePart.Workbench, 6f, 0f, -z + 1.6f, 0f, Facing.Metal);
			b.Add(FurniturePart.Grindstone, 8f, 0f, -z + 3.6f, 60f);
			b.Add(FortressPart.SpearRack, 9.4f, 0f, -z + 1.6f);
			for (int i = 0; i < 3; i++) b.Add(FortressPart.Pell, V(4f + i * 2.4f, 0f, 1f + i % 2), i * 71f);
			Well(b, V(-8f, 0f, 6f), 0f);
			Shelter(b, V(x - 4.2f, 0f, 2f), 4, 2, 2.8f, RoofForm.Gable, 0f, 90f);
			b.Goal("the inner yard", V(0f, 0f, 5f));
			// The outer wall, a storey lower, its gate not in line with the inner one.
			float ox = x + strip, oz = z + strip + 1.5f, gate = b.Chance(0.5f) ? 9f : -9f;
			b.Nest("fort.gatehouse-small", V(gate - 3f, 0f, oz - 1f), 0f, 1f, s => s.With("Furnished", 0f));
			for (int k = 0; k < 4; k++)
			{
				float half = k % 2 == 0 ? ox : oz, off = k % 2 == 0 ? oz : ox;
				using (b.At(Vector3.zero, k * 90f))
				{
					if (k == 0)
					{
						Curtain(b, V(-half + 2.2f, 0f, off), V(gate - 8.85f, 0f, off), 1, false, false);
						Curtain(b, V(gate + 2.85f, 0f, off), V(half - 2.2f, 0f, off), 1, false, false);
					}
					else
					{
						Curtain(b, V(-half + 2.2f, 0f, off), V(half - 2.2f, 0f, off), 1, k == 2, false);
						HalfTower(b, V(0f, 0f, off + 3.35f), 3f, false);
					}
					HalfTower(b, V(half, 0f, off), 3.4f, true);
				}
			}
			b.Goal("the strip between", V(-gate, 0f, z + 6.6f));
			b.Street(V(gate, 0f, oz + 8f));
		}

		/// <summary>A solid round tower before a wall, a storey higher than its walk.</summary>
		private static void HalfTower(StructureBuild b, Vector3 at, float r, bool roof, int storeys = 2)
		{
			using (b.At(at))
			{
				b.Storey = 0;
				b.RoundRing(V(0f, Plinth, 0f), r, PieceRole.RoundFoot);
				for (int i = 0; i < storeys; i++)
				{
					b.Storey = i;
					b.RoundRing(V(0f, Plinth + i * High, 0f), r, k => i == storeys - 1 && k % 3 == 0 ? PieceRole.RoundSlit : PieceRole.RoundWall);
				}
				b.Storey = storeys;
				Vector3 top = V(0f, Plinth + storeys * High, 0f);
				if (roof)
				{
					b.RoundRing(top, r * 1.02f, PieceRole.RoundBand);
					b.ConeRoof(top, r, r * (1.2f + 0.5f * b.Pitch));
				}
				else
				{
					b.RoundFloor(top, r, Facing.Stone);
					b.RoundRing(top, r, PieceRole.RoundParapet);
				}
				b.Storey = 0;
			}
		}

		// ── Motte and bailey ──

		private static void Motte(StructureBuild b)
		{
			const float crown = 8f, high = 4.8f;
			bool stone = b.Choice("Tower") == "Stone";
			for (int k = 0; k < 12; k++) b.Add(FortressPart.MotteSide, Vector3.zero, k * 30f);
			// The stair climbs straight up the front of the mound.
			float run = StructureBuild.StairRun(high);
			b.Steps(V(0f, 0f, crown - 0.5f + run), 0f, high, 2.2f);
			using (b.At(V(0f, high, 0f)))
			{
				b.Storey = 1;
				b.Nest(stone ? "tower.square" : "tower.watch-timber", V(0f, 0f, -1.6f), 0f, 1f, s =>
				{
					if (stone) s.With("Floors", 3f).With("Breadth", 0f);
					else s.With("Storeys", 2f);
				});
				// Twelve lengths of palisade round the crown, one left out for the stair.
				const float ring = 7.4f, half = ring * 0.2679f;
				for (int k = 0; k < 12; k++)
				{
					using (b.At(Vector3.zero, k * 30f))
					{
						if (k != 0) b.Run(WallsPart.Palisade, V(-half, 0f, ring), V(half, 0f, ring));
						if (k != 0 && k != 11 || k == 0 || k == 11) b.Add(WallsPart.PalisadePost, half, 0f, ring);
					}
				}
				b.Goal("the crown", V(0f, 0f, 5.4f));
				b.Storey = 0;
			}
			// The bailey before it.
			const float yard = 30f, near = 13f;
			float side = b.Chance(0.5f) ? 1f : -1f, wide = 15f;
			Vector3 a = V(-11.5f, 0f, 6f), c = V(-wide, 0f, near + 4f), d = V(-wide, 0f, near + yard), e = V(wide, 0f, near + yard), f = V(wide, 0f, near + 4f), g = V(11.5f, 0f, 6f);
			// The gate brings its own posts.
			var posts = new HashSet<(float, float)> { (-5f, near + yard), (5f, near + yard) };
			Fence(a, c);
			Fence(c, d);
			Fence(e, f);
			Fence(f, g);
			Fence(d, V(-5f, 0f, near + yard));
			Fence(V(5f, 0f, near + yard), e);
			b.Nest("wall.palisade-gate", V(0f, 0f, near + yard), 0f, 1f, s => s.With("Length", 10f));
			b.Nest("fort.barracks", V(side * (wide - 5.8f), 0f, near + 17f), side > 0 ? 270f : 90f, 1f, s => s.With("Length", 8f).With("Storeys", 0f));
			b.Nest("fort.kennels", V(-side * (wide - 7f), 0f, near + 8f), side > 0 ? 90f : 270f, 1f, null, false);
			Shelter(b, V(-side * (wide - 4f), 0f, near + 21f), 4, 2, 2.6f, RoofForm.Gable, 0f, 90f);
			b.Add(PieceRole.HayBale, -side * (wide - 4f), 0f, near + 22.5f, 20f);
			b.Add(PieceRole.Barrel, -side * (wide - 4.6f), 0f, near + 18.6f);
			b.Add(PieceRole.Crate, -side * (wide - 3.4f), 0f, near + 19f, 15f);
			b.Add(PieceRole.FirePit, -side * 3.2f, 0f, near + 15f);
			b.Add(PieceRole.Bench, -side * 3.2f, 0f, near + 17f, 180f);
			b.Add(FortressPart.Pell, -side * 4.4f, 0f, near + 25f);
			b.Goal("the bailey", V(0f, 0f, near + 14f));
			b.Street(V(0f, 0f, near + yard + 6f));

			void Fence(Vector3 from, Vector3 to)
			{
				b.Run(WallsPart.Palisade, from, to);
				if (posts.Add((from.x, from.z))) b.Add(WallsPart.PalisadePost, from);
				if (posts.Add((to.x, to.z))) b.Add(WallsPart.PalisadePost, to);
			}
		}

		// ── A fort of logs ──

		private static void LogFort(StructureBuild b)
		{
			float half = b.Whole("Breadth") / 2, deep = half + b.Random.Between(0, 3);
			WallsTypes.PalisadeYard(b, half, deep);
			float side = b.Chance(0.5f) ? 1f : -1f;
			// Barracks to one side, stores and a forge to the other, the lookout at the back.
			b.Nest("fort.barracks", V(side * (half - 7f), 0f, -1.5f), side > 0 ? 270f : 90f, 1f, s => s.With("Length", 8f).With("Storeys", half > 17f ? 1f : 0f));
			b.Nest("tower.watch-timber", V(0f, 0f, -deep + 6.4f), 0f, 1f, null, false);
			float far = -side * (half - 5.4f);
			Shelter(b, V(far, 0f, 4.5f), 4, 2, 2.7f, RoofForm.Gable, 0f, 90f);
			using (b.At(V(far, 0f, 4.5f), side > 0 ? 90f : 270f))
			{
				b.Add(FurniturePart.Anvil, 0.4f, 0f, 0.6f, 20f);
				b.Add(FurniturePart.Workbench, 0f, 0f, -1.4f, 0f, Facing.Metal);
				b.Add(FurniturePart.Grindstone, -1.7f, 0f, 0.4f, 80f);
				b.Add(PieceRole.Barrel, 2.6f, 0f, -0.9f);
				b.Add(PieceRole.Crate, 2.7f, 0f, 0.5f, 12f);
				b.Add(FortressPart.SpearRack, -2.6f, 0f, -1.1f);
			}
			if (half > 17f) b.Nest("house.log-cabin", V(-side * (half - 7f), 0f, -6f), side > 0 ? 90f : 270f, 1f, s => s.With("Depth", 4f).With("Storeys", 1f).With("Shape", 0f));
			else
			{
				b.Add(PieceRole.Crate, far, 0f, -4f);
				b.Add(PieceRole.Crate, far + 1.1f, 0f, -4.2f, 30f);
				b.Add(PieceRole.Sacks, far, 0f, -5.4f, 40f);
			}
			b.Add(PieceRole.FirePit, 0f, 0f, 1.2f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Bench, k * 1.9f, 0f, 1.2f, -k * 90f);
			b.FlagAt(V(side * -2.2f, 0f, deep - 7f), 1.4f);
			b.Goal("the yard", V(0f, 0f, 4f));
			b.Street(V(0f, 0f, deep + 6f));
		}
	}
}
