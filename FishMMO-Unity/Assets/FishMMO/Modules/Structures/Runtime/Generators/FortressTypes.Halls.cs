using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Where a garrison sleeps, eats, keeps its arms and its prisoners.</summary>
	internal static partial class FortressTypes
	{
		private static void Halls(List<StructureType> list)
		{
			list.Add(new StructureType("fort.barracks", "Barracks", "A long house for soldiers: a mess with a fire below, rows of bunks above, a room of his own for the captain.", Barracks)
				.InPlaceOf("Barracks")
				.Whole("Length", 8, 12, 0, "Cells of 2 m, rounded up to an even number. 0 lets the seed choose.")
				.Choice("Storeys", new[] { "One", "Two" }, -1, "One keeps mess and bunks in one hall.")
				.Tick("Furnished", true, "Bunks, tables, chests and racks.")
				.Size(29f, 13f, 17f).Budget(190000, 20).Walked());
			list.Add(new StructureType("fort.guard-house", "Guard house", "Thick walls, a room for the watch, a lock-up behind bars and a roof to look out from.", GuardHouse)
				.InPlaceOf("GuardHouse")
				.Choice("Top", new[] { "Battlements", "Pointed roof" }, -1, "A walk on the roof, or a roof with a room under it.")
				.Tick("Furnished", true, "What the watch needs.")
				.Size(15f, 13f, 17f).Budget(130000, 16).Walked());
			list.Add(new StructureType("fort.armoury", "Armoury", "A vault of a building with slits for windows and arms from wall to wall.", Armoury)
				.Whole("Length", 5, 8, 0, "Cells of 2 m from side to side. 0 lets the seed choose.")
				.Tick("Workshop", true, "An anvil, a grindstone and a bench at one end.")
				.Size(23f, 14f, 13f).Budget(130000, 16).Walked());
			list.Add(new StructureType("fort.great-hall", "Great hall", "The lord's hall: a throne on a dais, long tables, a fire down the middle, banners and trophies under an open roof.", GreatHall)
				.Whole("Length", 7, 11, 0, "Cells of 2 m from door to throne. 0 lets the seed choose.")
				.Tick("Feast", true, "Tables laid for a feast.")
				.Size(18f, 30f, 21f).Budget(230000, 19).Walked());
			list.Add(new StructureType("fort.prison", "Prison", "Cells on both sides of a passage, straw on the floor, a jailer's desk at the door.", Prison)
				.Whole("Cells", 2, 6, 0, "Cells along each side. 0 lets the seed choose.")
				.Size(23f, 16f, 12f).Budget(130000, 16).Walked());
			list.Add(new StructureType("fort.war-room", "War room", "A round hall with one table in it: the map everybody argues over.", WarRoom)
				.Size(13f, 14f, 13f).Budget(100000, 16).Walked());
			list.Add(new StructureType("fort.checkpoint", "Checkpoint", "A bar across a road, a hut for the watch, stakes to either side.", Checkpoint)
				.Choice("Bar", new[] { "Down", "Raised" }, -1, "Whether the road is open.")
				.Size(20f, 11f, 8f).Budget(60000, 18).Walked());
		}

		/// <summary>A chimney outside a wall, from the ground to over the roof.</summary>
		/// <param name="line">On the line of the wall, at the height of the floor.</param>
		private static void Chimney(StructureBuild b, Vector3 line, float yaw, int storeys, float above)
		{
			int storey = b.Storey;
			b.Add(PieceRole.ChimneyFoot, line, yaw, Facing.Stone);
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = storey + i;
				b.Add(PieceRole.ChimneyBase, line + V(0f, i * High, 0f), yaw, Facing.Stone);
			}
			b.Storey = storey + storeys;
			float top = line.y + storeys * High;
			int shafts = Math.Max(1, (int)Math.Round(above));
			for (int i = 0; i < shafts; i++) b.Add(PieceRole.ChimneyShaft, V(line.x, top + above * i / shafts, line.z), yaw, Facing.Stone, V(1f, above / shafts, 1f));
			b.Add(PieceRole.ChimneyTop, V(line.x, top + above, line.z), yaw, Facing.Stone);
			b.Storey = storey;
		}

		/// <summary>A table with a bench on both sides, its length along x.</summary>
		private static void Board(StructureBuild b, Vector3 middle, float yaw, bool laid, float along = 1f)
		{
			using (b.At(middle, yaw))
			{
				b.Add(FurniturePart.Table, Vector3.zero, 0f, Facing.Timber, V(along, 1f, 1f));
				for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.Bench, V(0f, 0f, k * 0.72f), 0f, Facing.Timber, V(along, 1f, 1f));
				if (laid) b.Add(FurniturePart.TopSet, V(b.Random.Between(-0.35f, 0.35f) * along, 0.76f, 0f), 0f, b.Chance(0.5f) ? Facing.Timber : Facing.Cloth);
			}
		}

		// ── Barracks ──

		private static void Barracks(StructureBuild b)
		{
			int wide = (b.Whole("Length") + 1) / 2 * 2;
			bool two = b.Choice("Storeys") == "Two", full = b.Tick("Furnished");
			float x = wide, z = 4f, room = x - 4f;
			const float line = 0.17f;
			var ground = V(0f, Plinth, 0f);
			b.Foundation(wide, 4, Plinth);
			int door = wide / 2 - 1;
			string Row(char hole, int phase, int at = -1)
			{
				var row = new char[wide];
				for (int i = 0; i < wide; i++) row[i] = i == at ? 'D' : (i + phase) % 2 == 0 ? hole : '#';
				return new string(row);
			}
			// The windows leave out the cells where the stair climbs.
			string back = Row('o', 1);
			b.Room(ground, wide, 4, Row('o', door + 1, door), "#o#o", back, "#o##", b.Ground, false, true, false);
			b.Steps(V(door * 2f - x + 1f, 0f, z + 0.14f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 2f);
			using (b.At(ground)) b.Walls(V(room, 0f, z), V(room, 0f, -z), "|d||");
			b.Goal("the mess", ground + V(-0.6f, 0f, 1.9f));
			b.Goal("the captain's room", ground + V(room + 1.9f, 0f, 0.4f));
			b.Closed(ground + V(-1.1f, 1.65f, 0.9f));
			Vector3 top = ground + V(0f, High, 0f);
			if (two)
			{
				b.Add(PieceRole.StairOpen, ground + V(-2f, 0f, -3.04f), 90f);
				b.Add(PieceRole.StairRail, ground + V(-2f, 0f, -3.04f), 90f);
				b.Storey = 1;
				int from = (int)((x - 6f) * 0.5f);
				b.Room(top, wide, 4, Row('o', 0), "#o#o", Row('o', 1), "#o#o", b.Upper, false, false, false);
				b.Floor(-x, -z, wide, 4, top.y, Facing.Board, (i, k) => k == 0 && (i == from || i == from + 1));
				// Round the well, open where the stair arrives.
				b.Add(PieceRole.Rail, top + V(-5f, 0f, -2f), 0f);
				b.Add(PieceRole.Rail, top + V(-3f, 0f, -2f), 0f);
				b.Add(PieceRole.Rail, top + V(-2f, 0f, -3f), 90f);
				b.Goal("the dormitory", top + V(-0.4f, 0f, 0.2f));
				b.Closed(top + V(0.9f, 1.65f, 0.9f));
				top += V(0f, High, 0f);
			}
			int storeys = two ? 2 : 1;
			b.Storey = storeys;
			for (int i = 1; i < wide; i++) for (int k = 0; k < 4; k++) b.Add(PieceRole.Truss, V(-x + i * 2f, top.y + 0.02f, -z + 1f + k * 2f), 90f);
			b.Roof(top, wide, 4, RoofForm.Any, 0f, Facing.Any, true, two ? b.Upper : b.Ground);
			b.Storey = 0;
			Chimney(b, V(-x, Plinth, 0f), 270f, storeys, 4f * b.Pitch + 1.6f);
			if (!full) return;

			// ── Below ──
			using (b.At(ground))
			{
				b.Add(FurniturePart.Fireplace, -x + line, 0f, 0f, 90f, Facing.Stone);
				int tables = Math.Max(1, (int)((room + x - 6.5f) / 2.4f));
				for (int i = 0; i < (two ? tables : 1); i++) Board(b, V(-x + 3.4f + i * 2.5f, 0f, 0.5f), 90f, i < 2);
				b.Add(FortressPart.SpearRack, room - 1.2f, 0f, -z + line);
				// The foot of the stair stays free.
				if (!two || room > 5f) b.Add(FurniturePart.WeaponRack, room - 3.2f, 0f, -z + line, 0f, Facing.Timber);
				b.Add(PieceRole.Barrel, -x + 0.7f, 0f, z - 0.8f);
				b.Add(PieceRole.KitchenBench, -x + 2.6f, 0f, z - line, 180f);
				b.Add(FortressPart.ShieldRow, V(room - 0.12f, 1.9f, -1.4f), 270f);
				// The captain.
				b.Add(PieceRole.Bed, x - 1.1f, 0f, -z + line);
				b.Add(FurniturePart.ArmourStand, room + 0.7f, 0f, -z + 0.7f, 20f, Facing.Metal);
				b.Add(FurniturePart.MapTable, room + 2.2f, 0f, 2f, 90f, Facing.Timber);
				b.Add(PieceRole.Chair, room + 3.4f, 0f, 2f, 270f);
				b.Add(PieceRole.Chest, x - line, 0f, -0.9f, 270f);
			}
			// ── The bunks ──
			using (b.At(two ? ground + V(0f, High, 0f) : ground))
			{
				b.Storey = two ? 1 : 0;
				float end = two ? x : room;
				for (int i = 0; i < wide; i++)
				{
					float at = -x + 1f + i * 2f;
					if (at > end - 0.6f) break;
					bool stair = at > -7.2f && at < -1.8f;
					if (two)
					{
						if (i % 2 == 1) b.Add(FurniturePart.Bunk, at, 0f, z - line, 180f);
						else b.Add(PieceRole.Chest, at, 0f, z - line, 180f);
						if (stair) continue;
						if (i % 2 == 0) b.Add(FurniturePart.Bunk, at, 0f, -z + line);
						else b.Add(PieceRole.Chest, at, 0f, -z + line);
					}
					else if (i != door && at > -x + 5f)
					{
						if ((i + door) % 2 == 0) b.Add(FurniturePart.Bunk, at, 0f, z - line, 180f);
						if (i % 2 == 0 && at < room - 4.6f) b.Add(FurniturePart.Bunk, at, 0f, -z + line);
					}
				}
				if (two) b.Add(FurniturePart.CoatPegs, x - 0.16f, 0f, 1.1f, 270f);
				b.Storey = 0;
			}
		}

		// ── Guard house ──

		private static void GuardHouse(StructureBuild b)
		{
			bool open = b.Choice("Top") == "Battlements", full = b.Tick("Furnished");
			const int wide = 5, deep = 4;
			var foot = V(0f, Plinth, 0f);
			int turn = b.Random.Range(2);
			b.Steps(V(-2f, 0f, 4f + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, -2f + k * 1.15f, Plinth + 1.75f, 4f + Out + 0.02f);
			Vector3 top = b.Stack(foot, wide, deep, 2, (i, side) => i == 0
				? side == 0 ? "#D#s#" : side == 1 ? "s#s#" : side == 2 ? "s####" : "###s"
				: side == 0 ? turn == 0 ? "#w#w#" : "w##w#" : side == 1 ? "#w#s" : side == 2 ? "#s#s#" : "###w", open);
			float x = wide, z = deep;
			const float line = 0.17f;
			b.Goal("the watch", foot + V(-2.5f, 0f, 2.6f));
			b.Closed(foot + V(-1.2f, 1.65f, 2.2f));
			b.Goal("upstairs", foot + V(1.6f, High, 1.4f));
			b.Closed(foot + V(1.6f, High + 1.65f, 1.4f));
			b.Storey = 0;
			// The lock-up: the two cells to the right, a wall of bars before them.
			using (b.At(foot))
			{
				b.Add(FortressPart.CellBars, 1f, 0f, 3f, 90f);
				b.Add(FortressPart.CellFront, 1f, 0f, 1f, 90f);
				b.Door(FortressPart.CellGate, V(1f, 0f, 1.49f), 90f, 95f);
				b.Add(FortressPart.CellBars, 1f, 0f, -1f, 90f);
				b.Add(FortressPart.CellBars, 1f, 0f, -3f, 90f);
				b.Goal("the lock-up", V(2.6f, 0f, 0.9f));
				b.Add(FurniturePart.Cot, 4.1f, 0f, -3.8f, 0f, Facing.Thatch);
				b.Add(FurniturePart.Shackles, x - 0.15f, 0f, 1f, 270f);
				b.Add(FurniturePart.Bucket, 4.4f, 0f, 3.4f);
				if (full)
				{
					b.Add(PieceRole.Desk, -x + line, 0f, 2.2f, 90f);
					b.Add(PieceRole.Stool, -x + 1.35f, 0f, 2.2f);
					b.Add(FurniturePart.WeaponRack, -0.1f, 0f, z - line, 180f, Facing.Timber);
				}
			}
			b.Storey = 1;
			using (b.At(foot + V(0f, High, 0f)))
			{
				if (full)
				{
					b.Add(FurniturePart.Bunk, x - 0.75f, 0f, -z + line);
					b.Add(FurniturePart.Bunk, x - 2.4f, 0f, -z + line);
					b.Add(PieceRole.Chest, x - line, 0f, -0.7f, 270f);
					Board(b, V(3.1f, 0f, 2.2f), 0f, true);
					b.Add(FortressPart.SpearRack, -1.5f, 0f, z - line, 180f);
					b.Add(PieceRole.Barrel, -x + 0.7f, 0f, z - 0.7f);
				}
			}
			b.Storey = 2;
			if (open)
			{
				b.Battlements(top, wide, deep, true);
				b.Goal("the roof", top + V(1.5f, 0f, 1.5f));
				b.FlagAt(top + V(x - 0.2f, 0f, -z + 0.2f));
				b.Add(PieceRole.Brazier, top + V(x - 1f, 0f, z - 1f));
			}
			else
			{
				b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, top, wide, deep);
				b.Roof(top + V(0f, 0.18f, 0f), wide + 1, deep + 1, RoofForm.Hip, Math.Max(0.9f, b.Pitch), Facing.Any);
			}
		}

		// ── Armoury ──

		private static void Armoury(StructureBuild b)
		{
			int wide = b.Whole("Length");
			const int deep = 4;
			float x = wide, z = deep;
			const float line = 0.17f;
			var foot = V(0f, Plinth, 0f);
			b.FootOf(foot, wide, deep);
			int door = wide / 2;
			float at = -x + 1f + door * 2f;
			var front = new char[wide];
			for (int i = 0; i < wide; i++) front[i] = i == door ? 'D' : Math.Abs(i - door) % 2 == 0 ? 's' : '#';
			var back = new string('s', wide).ToCharArray();
			for (int i = 0; i < wide; i += 2) back[i] = '#';
			b.ThickRoom(foot, wide, deep, new string(front), "s##s", new string(back), "#ss#");
			b.Floor(-x, -z, wide, deep, Plinth, Facing.Stone);
			b.Steps(V(at, 0f, z + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, at + k * 1.15f, Plinth + 1.75f, z + Out + 0.02f);
			// Buttresses where no opening is.
			for (int i = 0; i <= wide; i++)
			{
				float bx = -x + i * 2f;
				if (i % 2 == (door + 1) % 2 && Math.Abs(bx - at) > 1.6f && i > 0 && i < wide) b.Add(TowersPart.Buttress, V(bx, 0.3f, z + Out - 0.03f), 0f, Facing.Any, V(1f, 0.95f, 1f));
				if (i % 2 == 0) b.Add(TowersPart.Buttress, V(bx, 0.3f, -z - Out + 0.03f), 180f, Facing.Any, V(1f, 0.95f, 1f));
			}
			Vector3 top = foot + V(0f, High, 0f);
			b.Storey = 1;
			b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, top, wide, deep);
			for (int i = 1; i < wide; i++) for (int k = 0; k < 4; k++) b.Add(PieceRole.Truss, V(-x + i * 2f, top.y + 0.14f, -z + 1f + k * 2f), 90f);
			b.Roof(top + V(0f, 0.18f, 0f), wide + 1, deep + 1, RoofForm.Hip, Math.Max(0.8f, b.Pitch * 0.9f), Facing.Any, true);
			b.Storey = 0;
			b.Goal("the racks", foot + V(at, 0f, 1.5f));
			b.Goal("the far end", foot + V(x - 1.8f, 0f, 0.1f));
			b.Closed(foot + V(at + 0.4f, 1.65f, 0.4f));
			using (b.At(foot))
			{
				bool shop = b.Tick("Workshop");
				float left = shop ? -x + 4.2f : -x;
				// Along the back: racks, shields over them.
				int n = 0;
				for (float r = left + 1.25f; r < x - 1f; r += 2.05f, n++)
				{
					switch ((n + b.Random.Range(2)) % 3)
					{
						case 0: b.Add(FortressPart.SpearRack, r, 0f, -z + line); break;
						case 1: b.Add(FurniturePart.WeaponRack, r, 0f, -z + line, 0f, Facing.Timber); break;
						default: b.Add(FurniturePart.BowRack, r, 0f, -z + line, 0f, b.Chance(0.5f) ? Facing.Timber : Facing.Log); break;
					}
				}
				// Armour in ranks down the middle, faces to the door.
				for (float r = left + 1.2f; r < x - 0.7f; r += 1.5f)
				{
					if (Math.Abs(r - at) < 1.1f) continue;
					b.Add(FurniturePart.ArmourStand, r, 0f, -1.1f, b.Random.Between(-6f, 6f), b.Chance(0.6f) ? Facing.Metal : Facing.Cloth);
				}
				for (float r = -x + 1.2f; r < x - 0.8f; r += 2f)
				{
					if (Math.Abs(r - at) < 1.7f) continue;
					if (b.Chance(0.5f)) b.Add(FurniturePart.Shelving, r, 0f, z - line, 180f);
					else b.Add(FurniturePart.Crate, r, 0f, z - 0.6f, b.Random.Range(4) * 90f);
				}
				b.Add(FurniturePart.Strongbox, x - line, 0f, 2.2f, 270f);
				for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.ShieldRow, V(x - 0.14f, 1.9f, k * 1.1f - 0.6f), 270f);
				if (!shop) return;
				b.Add(FurniturePart.Workbench, -x + line, 0f, 0.4f, 90f, Facing.Metal);
				b.Add(FurniturePart.ToolRack, -x + 0.15f, 0f, -1.7f, 90f);
				b.Add(FurniturePart.Anvil, -x + 2.2f, 0f, -2.2f, 30f);
				b.Add(FurniturePart.Grindstone, -x + 2.4f, 0f, 1.3f, 100f);
			}
		}

		// ── Great hall ──

		private static void GreatHall(StructureBuild b)
		{
			int deep = b.Whole("Length");
			const int wide = 6;
			bool feast = b.Tick("Feast");
			float x = wide, z = deep;
			const float line = 0.17f;
			var foot = V(0f, Plinth, 0f);
			b.FootOf(foot, wide, deep);
			b.Floor(-x, -z, wide, deep, Plinth, Facing.Stone);
			var low = new char[deep];
			var high = new char[deep];
			for (int i = 0; i < deep; i++)
			{
				low[i] = '#';
				high[i] = i % 2 == 1 ? 'w' : '#';
			}
			b.ThickRoom(foot, wide, deep, "s#GG#s", new string(low), "######", new string(low));
			b.Storey = 1;
			b.BandOf(foot + V(0f, High, 0f), wide, deep);
			b.ThickRoom(foot + V(0f, High, 0f), wide, deep, "w#ww#w", new string(high), "#w##w#", new string(high));
			b.Storey = 0;
			b.Door(WallsPart.TownGateLeaf, foot + V(-1.39f, 0.02f, z + 0.3f), 0f, 88f);
			b.Door(WallsPart.TownGateLeaf, foot + V(1.39f, 0.02f, z + 0.3f), 180f, -88f);
			b.Steps(V(0f, 0f, z + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 4f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(PieceRole.Torch, k * 2.3f, Plinth + 1.95f, z + Out + 0.02f);
				b.Add(PieceRole.Banner, k * 4.2f, Plinth + High + 2.4f, z + Out + 0.1f);
			}
			// Buttresses between the windows carry the roof's push down both walls.
			for (int i = 0; i <= deep; i += 2)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					float at = -z + (i == 0 ? 0.6f : i * 2f - 0f);
					if (at > z - 0.5f) at = z - 0.6f;
					b.Add(TowersPart.Buttress, V(k * (x + Out - 0.03f), 0.3f, at), k * 90f, Facing.Any, V(1.1f, 1.75f, 1.3f));
				}
			}
			Vector3 top = foot + V(0f, High * 2f, 0f);
			b.Storey = 2;
			b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, top, wide, deep);
			float pitch = Math.Max(1f, b.Pitch);
			b.Roof(top + V(0f, 0.18f, 0f), wide + 1, deep + 1, RoofForm.Gable, pitch, Facing.Any, false, Facing.Stone);
			// Open trusses: a tie beam, a king post, two braces.
			for (int i = 1; i < deep; i += 2)
			{
				float at = -z + 1f + i * 2f - 1f;
				for (int k = 0; k < wide; k++) b.Add(PieceRole.Truss, V(-x + 1f + k * 2f, top.y + 0.02f, at), 0f, Facing.Any, V(1f, 1.2f, 1.3f));
				b.Add(PieceRole.DeckPost, V(0f, top.y, at), 90f, Facing.Any, V(1.3f, (x * pitch) / 2.62f, 1.3f));
			}
			b.Storey = 0;
			b.Goal("the hall", foot + V(0f, 0f, z - 1.6f));
			b.Goal("the throne", foot + V(1.1f, 0.36f, -z + 1.9f), 0.7f);
			b.Closed(foot + V(0.6f, 1.65f, 1.1f));
			using (b.At(foot))
			{
				b.Add(FurniturePart.Dais, V(0f, 0f, -z + line), 0f, Facing.Any, V(2f, 1f, 1f));
				b.Add(FurniturePart.Throne, V(0f, 0.36f, -z + 0.35f));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(FurniturePart.Tapestry, V(k * 1.7f, 0.5f, -z + 0.16f), 0f, Facing.Any, V(0.9f, 1f, 1f));
					b.Add(FortressPart.Standard, k * 3.9f, 0f, -z + 0.9f);
					b.Add(FurniturePart.ArmourStand, V(k * 5.1f, 0f, -z + 0.9f), k * -20f, Facing.Metal);
				}
				// The fire down the middle, tables on both sides of it.
				b.Add(PieceRole.FirePit, 0f, 0f, 0.4f);
				if (deep > 8) b.Add(PieceRole.FirePit, 0f, 0f, 4.6f);
				for (float at = -z + 5f; at < z - 3.6f; at += 2.5f)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						Board(b, V(k * 3.2f, 0f, at), 90f, feast, 1.25f);
					}
				}
				for (int i = 0; i < deep; i++)
				{
					float at = -z + 1f + i * 2f;
					for (int k = -1; k <= 1; k += 2)
					{
						if (i % 4 == 1) b.Add(FurniturePart.Trophy, V(k * (x - 0.16f), 0.5f, at), -k * 90f, b.Random.Pick(Facing.Timber, Facing.Metal, Facing.Bone));
						else if (i % 4 == 3) b.Add(FurniturePart.Tapestry, V(k * (x - 0.16f), 0.4f, at), -k * 90f);
						else b.Add(PieceRole.Torch, V(k * (x - 0.15f), 1.85f, at), -k * 90f);
					}
				}
				b.Add(PieceRole.Barrel, -x + 0.7f, 0f, z - 0.8f);
				b.Add(PieceRole.Barrel, -x + 1.5f, 0f, z - 0.7f);
				b.Add(FurniturePart.WeaponRack, x - 1.3f, 0f, z - line, 180f, Facing.Timber);
			}
		}

		// ── Prison ──

		private static void Prison(StructureBuild b)
		{
			int cells = b.Whole("Cells"), wide = cells + 2;
			const int deep = 5;
			float x = wide, z = deep;
			const float line = 0.17f;
			var foot = V(0f, Plinth, 0f);
			b.FootOf(foot, wide, deep);
			b.Floor(-x, -z, wide, deep, Plinth, Facing.Stone);
			string slits = "##" + new string('s', cells);
			b.ThickRoom(foot, wide, deep, "s#" + new string('s', cells), "##s##", new string('s', cells) + "##", "##D##");
			// The door is in the end wall, the passage runs straight on from it.
			b.Steps(V(-x - TowersMasonry.Foot - StructureBuild.StairRun(Plinth), 0f, 0f), 270f, Plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, V(-x - Out - 0.02f, Plinth + 1.75f, k * 1.15f), 270f);
			b.Goal("the jailer", foot + V(-x + 1.6f, 0f, 1.6f));
			b.Goal("the passage", foot + V(x - 1.2f, 0f, 0f));
			b.Closed(foot + V(-x + 2f, 1.65f, 0.4f));
			using (b.At(foot))
			{
				float start = -x + 4f;
				for (int side = -1; side <= 1; side += 2)
				{
					b.Walls(V(start, 0f, side * 1f), V(start, 0f, side * z), "||");
					for (int i = 0; i < cells; i++)
					{
						float at = start + 1f + i * 2f;
						if (i > 0) b.Walls(V(at - 1f, 0f, side * 1f), V(at - 1f, 0f, side * z), "||");
						float yaw = side > 0 ? 180f : 0f;
						b.Add(FortressPart.CellFront, V(at, 0f, side * 1f), yaw);
						bool ajar = b.Chance(0.35f);
						b.Door(FortressPart.CellGate, V(at, 0f, side * 1f) + StructureMath.Turn(V(-0.49f, 0f, 0f), yaw), yaw, ajar ? 95f : 90f);
						if (i == 0 && side > 0) b.Goal("a cell", V(at, 0f, 2.2f), 0.7f);
						if (b.Chance(0.75f)) b.Add(FurniturePart.Cot, V(at - 0.35f, 0f, side * (z - line)), side > 0 ? 180f : 0f, Facing.Thatch);
						if (b.Chance(0.7f)) b.Add(FurniturePart.Bucket, at + 0.62f, 0f, side * (z - 0.5f));
						if (b.Chance(0.5f)) b.Add(FurniturePart.Shackles, V(at + 0.3f, 0f, side * (z - 0.15f)), side > 0 ? 180f : 0f);
					}
				}
				b.Add(PieceRole.Desk, -x + 2.2f, 0f, z - line, 180f);
				b.Add(PieceRole.Stool, -x + 2.2f, 0f, z - 1.5f);
				b.Add(PieceRole.Candle, -x + 0.8f, 0f, z - 0.7f);
				b.Add(FurniturePart.WeaponRack, V(-x + 1.6f, 0f, -z + line), 0f, Facing.Timber);
				b.Add(PieceRole.Chest, -x + line, 0f, -2.8f, 90f);
				b.Add(PieceRole.Torch, V(-x + 3.88f, 1.85f, 1.9f), 270f);
				b.Add(PieceRole.Torch, V(x - 0.15f, 1.85f, -0.1f), 270f);
			}
			Vector3 top = foot + V(0f, High, 0f);
			b.Storey = 1;
			if (b.Is("desert", "mediterranean") || b.Chance(0.4f))
			{
				b.Floor(-x, -z, wide, deep, top.y, Facing.Stone);
				b.Battlements(top, wide, deep, false);
			}
			else
			{
				b.Cells(PieceRole.Ceiling, -x, -z, wide, deep, top.y);
				b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, top, wide, deep);
				b.Roof(top + V(0f, 0.18f, 0f), wide + 1, deep + 1, RoofForm.Hip, Math.Max(0.7f, b.Pitch * 0.8f), Facing.Any);
			}
		}

		// ── War room ──

		private static void WarRoom(StructureBuild b)
		{
			const float r = 4.5f;
			var foot = V(0f, Plinth, 0f);
			b.RoundRing(foot, r, PieceRole.RoundFoot);
			b.Steps(V(0f, 0f, r * 1.07f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			int turn = b.Random.Range(2);
			b.RoundRing(foot, r, k => k == 0 ? PieceRole.RoundDoor : (k + turn) % 2 == 0 ? PieceRole.RoundWindow : PieceRole.RoundWall);
			float wide = r / 3f;
			b.Door(PieceRole.DoorLeaf, foot + V(-StructureMeasures.DoorWidth * 0.5f, 0f, r * 0.9f), 0f, 100f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.WallLantern, foot + StructureMath.Turn(V(0f, 2f, r * 1.01f), k * 20f), k * 20f);
			b.RoundFloor(foot, r, Facing.Stone);
			b.Storey = 1;
			Vector3 top = foot + V(0f, High, 0f);
			b.RoundRing(top, r * 1.02f, PieceRole.RoundBand);
			b.ConeRoof(top, r, r * (0.8f + 0.5f * b.Pitch));
			b.FlagAt(V(r + 1.2f, 0f, r * 0.4f));
			b.Storey = 0;
			b.Goal("the table", foot + V(0f, 0f, 1.5f));
			b.Goal("behind it", foot + V(0.2f, 0f, -1.9f));
			b.Closed(foot + V(1.6f, 1.65f, 0.3f));
			using (b.At(foot))
			{
				const float inside = r * 0.803f;
				b.Add(FurniturePart.Rug, V(0f, 0.005f, 0f), 0f, Facing.Board, V(2f, 1f, 2f));
				b.Add(FurniturePart.MapTable, Vector3.zero, 0f, Facing.Timber, V(1.35f, 1f, 1.5f));
				float a = b.Random.Range(30);
				for (int i = 0; i < 6; i++)
				{
					float at = a + i * 60f;
					Vector3 where = StructureMath.Turn(V(0f, 0f, 1.95f), at);
					if (Math.Abs(where.x) < 0.75f) continue;
					b.Add(FurniturePart.Chair, where, at + 180f + b.Random.Between(-15f, 15f), i % 3 == 0 ? Facing.Board : Facing.Timber);
				}
				void Along(Enum part, float at, float gap = 0.12f, Facing facing = Facing.Any, float y = 0f) => b.Add(part, StructureMath.Turn(V(0f, y, inside - gap), at), at + 180f, facing);
				// Where the wall is blind.
				int blind = turn == 0 ? 1 : 2;
				Along(FurniturePart.Bookcase, blind * 30f + 60f, 0.24f, Facing.Board);
				Along(FurniturePart.ScrollRack, blind * 30f + 120f, 0.24f);
				Along(FurniturePart.ArmourStand, blind * 30f + 180f, 0.5f, Facing.Metal);
				Along(FurniturePart.WeaponRack, blind * 30f + 240f, 0.24f, Facing.Timber);
				for (int k = -1; k <= 1; k += 2) Along(FortressPart.Standard, 180f + k * (turn == 0 ? 28f : 35f), 0.6f);
				Along(PieceRole.Candle, blind * 30f + 90f, 0.6f);
				Along(PieceRole.Candle, blind * 30f + 210f, 0.6f);
			}
		}

		// ── Checkpoint ──

		private static void Checkpoint(StructureBuild b)
		{
			float side = b.Chance(0.5f) ? 1f : -1f;
			bool raised = b.Choice("Bar") == "Raised";
			// The road runs through along z, the bar lies across it, the hut stands beside its post.
			b.Add(FortressPart.RoadBar, side * 2.1f, 0f, 0f, side > 0 ? 180f : 0f, raised ? Facing.Board : Facing.Timber);
			b.Run(WallsPart.StakeHedge, V(-side * 2.7f, 0f, 0f), V(-side * 6.7f, 0f, 0f));
			if (b.Chance(0.6f)) b.Run(WallsPart.StakeHedge, V(-side * 6.9f, 0f, -0.2f), V(-side * 8.6f, 0f, -1.4f));
			using (b.At(V(side * 5.6f, 0f, -0.8f), side > 0 ? 270f : 90f))
			{
				Vector3 floor = V(0f, Plinth, 0f);
				b.Room(floor, 2, 2, side > 0 ? "D#" : "#D", "#o", "##", "o#", b.Walling, true);
				float door = side > 0 ? -1f : 1f;
				b.Add(PieceRole.WoodSteps, V(door, Plinth, 2f + 0.14f));
				b.Add(PieceRole.WallLantern, V(door + (side > 0 ? 1.2f : -1.2f), Plinth + 2f, 2.16f));
				b.Goal("the hut", floor + V(door * 0.4f, 0f, 0.4f));
				b.Closed(floor + V(0.2f, 1.65f, 0.1f));
				b.Add(PieceRole.Desk, floor + V(-door * 1f, 0f, -1.8f));
				b.Add(PieceRole.Stool, floor + V(-door * 1f, 0f, -0.75f));
				b.Add(PieceRole.WeaponRack, floor + V(door * 1.83f, 0f, -0.9f), door > 0 ? 270f : 90f);
				b.Storey = 1;
				b.Roof(floor + V(0f, High, 0f), 2, 2, RoofForm.Any);
				b.Storey = 0;
			}
			b.Add(PieceRole.Brazier, side * 2.9f, 0f, 2.6f);
			b.Add(FortressPart.SpearRack, side * 4.6f, 0f, 2.4f);
			b.Add(FortressPart.Standard, -side * 2.9f, 0f, 1.1f);
			b.Add(PieceRole.Barrel, side * 6.6f, 0f, 2.3f);
			b.Add(PieceRole.Bench, side * 2.75f, 0f, -2.5f, side > 0 ? 270f : 90f);
			b.Street(V(0f, 0f, 4f));
			b.Street(V(0f, 0f, -4f));
		}
	}
}
