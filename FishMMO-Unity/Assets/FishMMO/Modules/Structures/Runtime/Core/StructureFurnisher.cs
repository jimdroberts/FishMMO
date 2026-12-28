using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Puts furniture in the rooms by what they are for. Nothing stands in a doorway, on the way to the stairs or, when it is
	/// tall, in front of a window, and after every piece the way between the room's doors is walked again on a fine grid.
	/// </summary>
	public sealed class StructureFurnisher
	{
		private const float WallGap = 0.17f;
		private const float Step = 0.2f;

		/// <summary>The floor a thing takes and how it behaves there.</summary>
		private readonly struct Size
		{
			public readonly float Width, Depth;
			public readonly bool Tall, Flat;

			public Size(float width, float depth, bool tall = false, bool flat = false)
			{
				Width = width;
				Depth = depth;
				Tall = tall;
				Flat = flat;
			}
		}

		private struct Area
		{
			public float X0, Z0, X1, Z1;

			public Area(float x0, float z0, float x1, float z1)
			{
				X0 = Math.Min(x0, x1);
				Z0 = Math.Min(z0, z1);
				X1 = Math.Max(x0, x1);
				Z1 = Math.Max(z0, z1);
			}

			public bool Meets(Area o) => X0 < o.X1 - 1e-3f && o.X0 < X1 - 1e-3f && Z0 < o.Z1 - 1e-3f && o.Z0 < Z1 - 1e-3f;
			public Area Grown(float by) => new Area(X0 - by, Z0 - by, X1 + by, Z1 + by);
		}

		private readonly StructurePlan plan;
		private readonly List<StructurePiece> pieces;

		private RoomPlan room;
		private StructureRandom random;
		private float floor;
		private readonly List<Area> solids = new List<Area>();
		private readonly List<Area> keepClear = new List<Area>();
		private readonly List<Vector3> portals = new List<Vector3>();
		private Area bounds;

		private StructureFurnisher(StructurePlan plan, List<StructurePiece> pieces)
		{
			this.plan = plan;
			this.pieces = pieces;
		}

		/// <summary>Adds the furniture of every room to <paramref name="pieces"/>.</summary>
		public static void Furnish(StructurePlan plan, List<StructurePiece> pieces)
		{
			var furnisher = new StructureFurnisher(plan, pieces);
			foreach (RoomPlan room in plan.Rooms)
			{
				if (room.Kind != RoomKind.Void && room.Kind != RoomKind.Porch) furnisher.Furnish(room);
			}
		}

		private static Size SizeOf(PieceRole role)
		{
			switch (role)
			{
				case PieceRole.Hearth: return new Size(1.96f, 0.95f, true);
				case PieceRole.Bed: return new Size(1.1f, 2.15f);
				case PieceRole.DoubleBed: return new Size(1.75f, 2.15f);
				case PieceRole.Table: return new Size(1.5f, 0.9f);
				case PieceRole.LongTable: return new Size(2.8f, 0.95f);
				case PieceRole.Chair: return new Size(0.48f, 0.48f);
				case PieceRole.Stool: return new Size(0.4f, 0.4f);
				case PieceRole.Bench: return new Size(1.6f, 0.36f);
				case PieceRole.Chest: return new Size(1.06f, 0.6f);
				case PieceRole.Wardrobe: return new Size(1.36f, 0.64f, true);
				case PieceRole.Shelf: return new Size(1.32f, 0.44f, true);
				case PieceRole.Bookcase: return new Size(1.22f, 0.42f, true);
				case PieceRole.Desk: return new Size(1.42f, 0.72f);
				case PieceRole.Counter: return new Size(2.02f, 0.78f);
				case PieceRole.KitchenBench: return new Size(1.82f, 0.67f);
				case PieceRole.Barrel: return new Size(0.62f, 0.62f);
				case PieceRole.Crate: return new Size(0.72f, 0.72f);
				case PieceRole.Sacks: return new Size(0.92f, 0.64f);
				case PieceRole.Rug: return new Size(2.2f, 1.5f, false, true);
				case PieceRole.Pew: return new Size(1.98f, 0.56f);
				case PieceRole.Altar: return new Size(2f, 0.92f);
				case PieceRole.Stall: return new Size(0.16f, 2.62f);
				case PieceRole.HayBale: return new Size(1.24f, 0.84f);
				case PieceRole.FirePit: return new Size(1.6f, 1.6f);
				case PieceRole.Candle: return new Size(0.38f, 0.38f);
				case PieceRole.WeaponRack: return new Size(1.52f, 0.42f, true);
				case PieceRole.Washstand: return new Size(0.82f, 0.52f);
				default: return new Size(1f, 1f);
			}
		}

		// ── A room ──

		private void Furnish(RoomPlan next)
		{
			room = next;
			random = new StructureRandom(plan.Spec.Seed, 9001u + (uint)room.Id * 131u);
			floor = plan.FloorHeight(room.Storey);
			solids.Clear();
			keepClear.Clear();
			portals.Clear();
			Survey();

			if (room.Hearth != null) Fire(room.Hearth.Value);
			int area = room.Cells.Count;
			switch (room.Kind)
			{
				case RoomKind.Living:
					if (room.Hearth == null || random.Chance(0.4f)) Floating(PieceRole.Rug);
					DiningSet(PieceRole.Table, PieceRole.Chair, area > 8 ? 4 : 2);
					Along(PieceRole.Bookcase, area > 5 ? 2 : 1);
					Along(random.Pick(PieceRole.Chest, PieceRole.Bench), 1);
					if (plan.Spec.Purpose == StructurePurpose.Cottage) { Along(PieceRole.KitchenBench, 1); Along(PieceRole.Shelf, 1); }
					Along(PieceRole.Candle, 1);
					break;
				case RoomKind.Kitchen:
					Along(PieceRole.KitchenBench, area > 5 ? 2 : 1);
					DiningSet(PieceRole.Table, PieceRole.Stool, 2);
					Along(PieceRole.Shelf, area > 4 ? 2 : 1);
					Along(PieceRole.Barrel, random.Between(1, 2));
					Along(PieceRole.Sacks, 1);
					break;
				case RoomKind.Dining:
					Floating(PieceRole.Rug);
					DiningSet(PieceRole.LongTable, PieceRole.Chair, 6);
					Along(PieceRole.Shelf, 1);
					Along(PieceRole.Chest, 1);
					Along(PieceRole.Candle, 2);
					break;
				case RoomKind.Pantry:
				case RoomKind.Storage:
					Along(PieceRole.Shelf, area > 3 ? 3 : 1);
					Along(PieceRole.Barrel, random.Between(1, Math.Max(1, area / 2)));
					Along(PieceRole.Crate, random.Between(1, Math.Max(1, area / 2)));
					Along(PieceRole.Sacks, 1);
					break;
				case RoomKind.Bedroom:
					Along(PieceRole.Bed, area >= 6 || plan.Spec.Purpose == StructurePurpose.Tower ? 2 : 1, true);
					Along(random.Chance(0.6f) ? PieceRole.Wardrobe : PieceRole.Chest, 1);
					Along(PieceRole.Chest, 1);
					Along(PieceRole.Washstand, 1);
					Along(PieceRole.Stool, 1);
					break;
				case RoomKind.MasterBedroom:
					Along(PieceRole.DoubleBed, 1);
					Floating(PieceRole.Rug);
					Along(PieceRole.Wardrobe, 1);
					Along(PieceRole.Washstand, 1);
					Along(PieceRole.Chest, 1);
					if (area > 5) { Along(PieceRole.Desk, 1); Along(PieceRole.Bookcase, 1); }
					Along(PieceRole.Candle, 1);
					break;
				case RoomKind.Study:
					Along(PieceRole.Desk, 1);
					Along(PieceRole.Bookcase, area > 3 ? 3 : 1);
					if (area > 3) Floating(PieceRole.Rug);
					Along(PieceRole.Chest, 1);
					Along(PieceRole.Candle, 1);
					break;
				case RoomKind.Hall:
				case RoomKind.Landing:
					Along(PieceRole.Bench, 1);
					Along(random.Pick(PieceRole.Chest, PieceRole.Bookcase), area > 4 ? 2 : 1);
					Along(PieceRole.Candle, 1);
					break;
				case RoomKind.ShopFloor:
					ShopCounter();
					Along(PieceRole.Shelf, area > 8 ? 4 : 3);
					Along(PieceRole.Barrel, 2);
					Along(PieceRole.Crate, 2);
					Along(PieceRole.Sacks, 1);
					break;
				case RoomKind.Taproom:
					ShopCounter();
					DiningSet(PieceRole.LongTable, PieceRole.Bench, 2);
					DiningSet(PieceRole.Table, PieceRole.Stool, 4);
					DiningSet(PieceRole.Table, PieceRole.Stool, 4);
					if (area > 14) DiningSet(PieceRole.Table, PieceRole.Stool, 4);
					Along(PieceRole.Barrel, 3);
					Along(PieceRole.Shelf, 1);
					Along(PieceRole.Bench, 1);
					break;
				case RoomKind.GuardRoom:
					Along(PieceRole.WeaponRack, 1);
					DiningSet(PieceRole.Table, PieceRole.Stool, 2);
					Along(PieceRole.Chest, 1);
					Along(PieceRole.Barrel, 1);
					break;
				case RoomKind.Lookout:
					Along(PieceRole.Crate, 1);
					Along(PieceRole.Stool, 2);
					Along(PieceRole.Barrel, 1);
					break;
				case RoomKind.Barn:
					Stalls();
					Along(PieceRole.HayBale, area > 10 ? 4 : 2);
					Along(PieceRole.Barrel, 2);
					Along(PieceRole.Sacks, 1);
					Along(PieceRole.Crate, 1);
					break;
				case RoomKind.Nave: Pews(); break;
				case RoomKind.GreatHall:
					GreatHall();
					Along(PieceRole.Bed, 2, true);
					Along(PieceRole.Chest, 2);
					Along(PieceRole.WeaponRack, 1);
					Along(PieceRole.Barrel, 2);
					break;
				case RoomKind.Workshop:
					Along(PieceRole.KitchenBench, 1);
					Along(PieceRole.Shelf, 1);
					Along(PieceRole.Crate, 2);
					Along(PieceRole.Barrel, 1);
					Along(PieceRole.Stool, 1);
					break;
				case RoomKind.Cellar:
					Along(PieceRole.Shelf, 2);
					Along(PieceRole.Barrel, 4);
					Along(PieceRole.Crate, 3);
					Along(PieceRole.Sacks, 1);
					break;
			}
		}

		/// <summary>Finds the doorways and stairs of the room and the floor in front of them.</summary>
		private void Survey()
		{
			int s = room.Storey;
			bounds = new Area(float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue);
			bool first = true;
			foreach (PlanCell cell in room.Cells)
			{
				Vector3 c = plan.CellCentre(cell);
				if (first) bounds = new Area(c.x - 1f, c.z - 1f, c.x + 1f, c.z + 1f);
				else bounds = new Area(Math.Min(bounds.X0, c.x - 1f), Math.Min(bounds.Z0, c.z - 1f), Math.Max(bounds.X1, c.x + 1f), Math.Max(bounds.Z1, c.z + 1f));
				first = false;
				if (!plan.IsFloor(s, cell)) continue;
				for (int i = 0; i < 4; i++)
				{
					var side = (Side)i;
					EdgeKind kind = plan.Edge(s, cell, side);
					if (kind == EdgeKind.Door || kind == EdgeKind.InnerDoor || kind == EdgeKind.InnerArch || kind == EdgeKind.BalconyDoor) Doorway(plan.EdgeCentre(cell, side), side, 0.78f, 1.35f);
					else if (kind == EdgeKind.WideDoor) Doorway(plan.EdgeCentre(cell, side), side, 1f, 1.7f);
				}
			}
			foreach (StairPlan stair in plan.Stairs)
			{
				if (stair.Storey == s && room.Cells.Contains(stair.Entry)) Doorway(plan.EdgeCentre(stair.Entry, stair.Up), stair.Up, 0.95f, 1.2f);
				if (stair.Storey == s - 1 && room.Cells.Contains(stair.Exit))
				{
					Side from = stair.Turns ? stair.Up : StructureMath.Opposite(stair.Up);
					Doorway(plan.EdgeCentre(stair.Exit, from), from, 0.95f, 1.2f);
				}
			}
		}

		/// <summary>Keeps the floor in front of an opening on side <paramref name="side"/> of its cell free.</summary>
		private void Doorway(Vector3 at, Side side, float half, float depth)
		{
			Vector3 inward = StructureMath.Direction(side) * -1f;
			Vector3 right = StructureMath.Direction(StructureMath.Clockwise(side));
			Vector3 a = at + right * half, b = at - right * half + inward * depth;
			keepClear.Add(new Area(a.x, a.z, b.x, b.z));
			portals.Add(at + inward * 0.6f);
		}

		// ── Placing ──

		private static Area Footprint(Size size, Vector3 back, float yaw)
		{
			Vector3 a = back + StructureMath.Turn(new Vector3(-size.Width * 0.5f, 0f, 0f), yaw);
			Vector3 b = back + StructureMath.Turn(new Vector3(size.Width * 0.5f, 0f, size.Depth), yaw);
			return new Area(a.x, a.z, b.x, b.z);
		}

		private bool InRoom(Area area, float gap)
		{
			Area wide = area.Grown(gap);
			int x0 = (int)Math.Floor((wide.X0 + plan.Width) * 0.5f + 1e-3f), x1 = (int)Math.Floor((wide.X1 + plan.Width) * 0.5f - 1e-3f);
			int z0 = (int)Math.Floor((wide.Z0 + plan.Depth) * 0.5f + 1e-3f), z1 = (int)Math.Floor((wide.Z1 + plan.Depth) * 0.5f - 1e-3f);
			for (int x = x0; x <= x1; x++)
			{
				for (int z = z0; z <= z1; z++)
				{
					var cell = new PlanCell(x, z);
					if (plan.RoomAt(room.Storey, cell) != room || !plan.IsFloor(room.Storey, cell)) return false;
				}
			}
			return true;
		}

		private bool Free(Area area, bool flat)
		{
			foreach (Area solid in solids)
			{
				if (area.Meets(solid)) return false;
			}
			if (flat)
			{
				// Two rugs in one place would fight for the same surface.
				foreach (StructurePiece piece in pieces)
				{
					if (piece.Storey != room.Storey || !SizeOf(piece.Role).Flat) continue;
					if (area.Meets(Footprint(SizeOf(piece.Role), piece.Position, piece.Yaw))) return false;
				}
				return true;
			}
			foreach (Area clear in keepClear)
			{
				if (area.Meets(clear)) return false;
			}
			return true;
		}

		private void Put(PieceRole role, Vector3 back, float yaw)
		{
			pieces.Add(new StructurePiece(role, Facing.Any, new Vector3(back.x, floor, back.z), yaw, room.Storey));
			Size size = SizeOf(role);
			if (!size.Flat) solids.Add(Footprint(size, back, yaw));
		}

		/// <summary>Takes back what was put after <paramref name="count"/> solids when it cuts the room in two.</summary>
		private bool Keep(int pieceCount, int solidCount)
		{
			if (Walkable()) return true;
			pieces.RemoveRange(pieceCount, pieces.Count - pieceCount);
			solids.RemoveRange(solidCount, solids.Count - solidCount);
			return false;
		}

		/// <summary>True when a player can get from every opening of the room to every other, and to most of its floor.</summary>
		private bool Walkable()
		{
			int nx = (int)Math.Ceiling((bounds.X1 - bounds.X0) / Step), nz = (int)Math.Ceiling((bounds.Z1 - bounds.Z0) / Step);
			var state = new byte[nx * nz];
			int free = 0;
			for (int x = 0; x < nx; x++)
			{
				for (int z = 0; z < nz; z++)
				{
					float px = bounds.X0 + (x + 0.5f) * Step, pz = bounds.Z0 + (z + 0.5f) * Step;
					var body = new Area(px - 0.41f, pz - 0.41f, px + 0.41f, pz + 0.41f);
					if (!InRoom(new Area(px, pz, px, pz), 0.41f + 0.08f)) continue;
					bool hit = false;
					foreach (Area solid in solids) hit |= solid.Meets(body);
					if (hit) continue;
					state[x * nz + z] = 1;
					free++;
				}
			}
			if (free == 0) return solids.Count == 0;
			int start = -1;
			if (portals.Count > 0) start = Nearest(portals[0]);
			if (start < 0) return portals.Count == 0;
			var open = new Queue<int>();
			state[start] = 2;
			open.Enqueue(start);
			int seen = 1;
			while (open.Count > 0)
			{
				int at = open.Dequeue();
				int x = at / nz, z = at % nz;
				if (x > 0) Visit(at - nz);
				if (x < nx - 1) Visit(at + nz);
				if (z > 0) Visit(at - 1);
				if (z < nz - 1) Visit(at + 1);
			}
			void Visit(int at)
			{
				if (state[at] != 1) return;
				state[at] = 2;
				seen++;
				open.Enqueue(at);
			}
			int Nearest(Vector3 p)
			{
				int best = -1;
				float closest = 0.75f;
				for (int i = 0; i < state.Length; i++)
				{
					if (state[i] == 0) continue;
					float dx = bounds.X0 + (i / nz + 0.5f) * Step - p.x, dz = bounds.Z0 + (i % nz + 0.5f) * Step - p.z;
					float d = (float)Math.Sqrt(dx * dx + dz * dz);
					if (d < closest)
					{
						closest = d;
						best = i;
					}
				}
				return best;
			}
			foreach (Vector3 portal in portals)
			{
				int at = Nearest(portal);
				if (at < 0 || state[at] != 2) return false;
			}
			// A sliver behind a chair is nothing; a corner somebody could stand in is.
			return seen >= free - 2 && NoDeadCorner(state, nx, nz);
		}

		/// <summary>True when every cell with floor left to stand on is one the walk got to.</summary>
		private bool NoDeadCorner(byte[] state, int nx, int nz)
		{
			foreach (PlanCell cell in room.Cells)
			{
				if (!plan.IsFloor(room.Storey, cell)) continue;
				Vector3 c = plan.CellCentre(cell);
				int x0 = (int)Math.Round((c.x - 1f - bounds.X0) / Step), z0 = (int)Math.Round((c.z - 1f - bounds.Z0) / Step);
				int standing = 0, reached = 0;
				for (int x = x0; x < Math.Min(nx, x0 + 10); x++)
				{
					for (int z = z0; z < Math.Min(nz, z0 + 10); z++)
					{
						if (state[x * nz + z] == 2)
						{
							reached++;
							continue;
						}
						float px = bounds.X0 + (x + 0.5f) * Step, pz = bounds.Z0 + (z + 0.5f) * Step;
						if (!InRoom(new Area(px, pz, px, pz), 0.42f)) continue;
						var body = new Area(px - 0.17f, pz - 0.17f, px + 0.17f, pz + 0.17f);
						bool hit = false;
						foreach (Area solid in solids) hit |= solid.Meets(body);
						if (!hit) standing++;
					}
				}
				// One or two spots at the very edge are the neighbouring cell's.
				if (reached < 4 && standing > 0) return false;
			}
			return true;
		}

		/// <summary>Stands things with their backs to a wall, corners first.</summary>
		private void Along(PieceRole role, int count, bool sameWall = false)
		{
			Size size = SizeOf(role);
			for (int n = 0; n < count; n++)
			{
				var options = new List<(Vector3 Back, float Yaw, float Score)>();
				foreach (PlanCell cell in room.Cells)
				{
					if (!plan.IsFloor(room.Storey, cell)) continue;
					for (int i = 0; i < 4; i++)
					{
						var side = (Side)i;
						EdgeKind kind = plan.Edge(room.Storey, cell, side);
						if (kind == EdgeKind.None) continue;
						Vector3 right = StructureMath.Direction(StructureMath.Clockwise(side));
						Vector3 inward = StructureMath.Direction(side) * -1f;
						float yaw = StructureMath.Yaw(StructureMath.Opposite(side));
						float reach = size.Width * 0.5f;
						for (float t = -0.8f; t <= 0.81f; t += 0.2f)
						{
							Vector3 back = plan.EdgeCentre(cell, side) + inward * WallGap + right * t;
							Area area = Footprint(size, back, yaw);
							if (!InRoom(area, 0.1f) || !Free(area, false)) continue;
							if (!Backed(back - inward * WallGap, right, reach, side, size.Tall, out bool corner)) continue;
							float score = random.Value() * 1.5f + (corner ? 1f : 0f);
							options.Add((back, yaw, score));
						}
					}
				}
				options.Sort((a, b) => b.Score.CompareTo(a.Score));
				bool placed = false;
				for (int i = 0; i < Math.Min(8, options.Count) && !placed; i++)
				{
					int before = pieces.Count, solid = solids.Count;
					Put(role, options[i].Back, options[i].Yaw);
					if (role == PieceRole.Desk)
					{
						// The chair faces the desk from the room's side.
						Vector3 out_ = StructureMath.Turn(new Vector3(0.1f, 0f, 1.28f), options[i].Yaw);
						Area seat = Footprint(SizeOf(PieceRole.Chair), options[i].Back + out_, options[i].Yaw + 180f);
						if (InRoom(seat, 0.1f) && Free(seat, false)) Put(PieceRole.Chair, options[i].Back + out_, options[i].Yaw + 180f);
					}
					placed = Keep(before, solid);
				}
				if (!placed) return;
			}
		}

		/// <summary>True when there is wall behind the whole width, and no window behind something tall.</summary>
		private bool Backed(Vector3 line, Vector3 right, float reach, Side side, bool tall, out bool corner)
		{
			corner = false;
			for (int k = -1; k <= 1; k++)
			{
				Vector3 p = line + right * (reach * 0.98f * k) - StructureMath.Direction(side) * 0.5f;
				var cell = new PlanCell((int)Math.Floor((p.x + plan.Width) * 0.5f), (int)Math.Floor((p.z + plan.Depth) * 0.5f));
				if (plan.RoomAt(room.Storey, cell) != room) return false;
				EdgeKind kind = plan.Edge(room.Storey, cell, side);
				if (kind == EdgeKind.None) return false;
				if (tall && kind != EdgeKind.Wall && kind != EdgeKind.Inner && kind != EdgeKind.Slit) return false;
				if (k == 0) continue;
				Side end = k > 0 ? StructureMath.Clockwise(side) : StructureMath.Opposite(StructureMath.Clockwise(side));
				Vector3 near = p + right * (k * 0.45f);
				var beyond = new PlanCell((int)Math.Floor((near.x + plan.Width) * 0.5f), (int)Math.Floor((near.z + plan.Depth) * 0.5f));
				if (!beyond.Equals(cell) && plan.Edge(room.Storey, cell, end) != EdgeKind.None) corner = true;
			}
			return true;
		}

		private void Fire(PlanEdge edge)
		{
			Vector3 inward = StructureMath.Direction(edge.Side) * -1f;
			Vector3 back = plan.EdgeCentre(edge.Cell, edge.Side) + inward * (StructureMeasures.WallHalf - 0.01f);
			float yaw = StructureMath.Yaw(StructureMath.Opposite(edge.Side));
			int before = pieces.Count, solid = solids.Count;
			Put(PieceRole.Hearth, back, yaw);
			if (!Keep(before, solid)) return;
			Vector3 right = StructureMath.Direction(StructureMath.Clockwise(edge.Side));
			Vector3 a = back + right * 0.9f + inward * 0.9f, b = back - right * 0.9f + inward * 1.9f;
			keepClear.Add(new Area(a.x, a.z, b.x, b.z));
			// A rug before the fire.
			Vector3 rug = back + inward * 1.1f;
			Area area = Footprint(SizeOf(PieceRole.Rug), rug, yaw);
			if (InRoom(area, 0.1f) && Free(area, true)) Put(PieceRole.Rug, rug, yaw);
		}

		/// <summary>Something that lies in the middle of the floor.</summary>
		private void Floating(PieceRole role)
		{
			foreach ((Vector3 at, float yaw) in Middles(SizeOf(role), 0.25f, SizeOf(role).Flat))
			{
				Vector3 back = at - StructureMath.Turn(new Vector3(0f, 0f, SizeOf(role).Depth * 0.5f), yaw);
				int before = pieces.Count, solid = solids.Count;
				Put(role, back, yaw);
				if (Keep(before, solid)) return;
			}
		}

		/// <summary>The best spots for something free-standing, most central first.</summary>
		private List<(Vector3 At, float Yaw)> Middles(Size size, float margin, bool flat)
		{
			var options = new List<(Vector3 At, float Yaw, float Score)>();
			float mx = (bounds.X0 + bounds.X1) * 0.5f, mz = (bounds.Z0 + bounds.Z1) * 0.5f;
			for (float x = bounds.X0 + 0.5f; x < bounds.X1; x += 0.25f)
			{
				for (float z = bounds.Z0 + 0.5f; z < bounds.Z1; z += 0.25f)
				{
					for (int turn = 0; turn < 2; turn++)
					{
						float w = turn == 0 ? size.Width : size.Depth, d = turn == 0 ? size.Depth : size.Width;
						var area = new Area(x - w * 0.5f, z - d * 0.5f, x + w * 0.5f, z + d * 0.5f);
						if (!InRoom(area, margin) || !Free(area, flat)) continue;
						float score = -Math.Abs(x - mx) - Math.Abs(z - mz) + random.Value() * 0.6f;
						options.Add((new Vector3(x, 0f, z), turn * 90f, score));
					}
				}
			}
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			var best = new List<(Vector3, float)>();
			for (int i = 0; i < options.Count && best.Count < 10; i += 1 + i / 2) best.Add((options[i].At, options[i].Yaw));
			return best;
		}

		/// <summary>A table with seats along its long sides.</summary>
		private void DiningSet(PieceRole table, PieceRole seat, int seats)
		{
			Size top = SizeOf(table), chair = SizeOf(seat);
			float tuck = seat == PieceRole.Bench ? 0.05f : 0.12f;
			var whole = new Size(top.Width, top.Depth + 2f * (chair.Depth - tuck));
			foreach ((Vector3 at, float yaw) in Middles(whole, 0.35f, false))
			{
				int before = pieces.Count, solid = solids.Count;
				Put(table, at - StructureMath.Turn(new Vector3(0f, 0f, top.Depth * 0.5f), yaw), yaw);
				int each = Math.Max(1, seats / 2);
				for (int side = 0; side < 2; side++)
				{
					for (int i = 0; i < each; i++)
					{
						float x = ((i + 0.5f) / each - 0.5f) * (top.Width - 0.2f) + (seat == PieceRole.Bench ? 0f : random.Between(-0.05f, 0.05f));
						// The seat's back is away from the table and its front towards it.
						Vector3 back = new Vector3(side == 0 ? x : -x, 0f, -(top.Depth * 0.5f + chair.Depth - tuck));
						float turn = yaw + side * 180f;
						Put(seat, at + StructureMath.Turn(back, turn), turn);
					}
				}
				if (Keep(before, solid)) return;
			}
		}

		// ── Rooms with a pattern of their own ──

		/// <summary>A counter a step off the wall, with room for somebody behind it.</summary>
		private void ShopCounter()
		{
			Size size = SizeOf(PieceRole.Counter);
			var options = new List<(Vector3 Back, float Yaw, float Score)>();
			Vector3 door = plan.EdgeCentre(plan.Entry.Cell, Side.Front);
			foreach (PlanCell cell in room.Cells)
			{
				if (!plan.IsFloor(room.Storey, cell)) continue;
				for (int i = 0; i < 4; i++)
				{
					var side = (Side)i;
					EdgeKind kind = plan.Edge(room.Storey, cell, side);
					if (kind == EdgeKind.None || side == Side.Front) continue;
					Vector3 inward = StructureMath.Direction(side) * -1f;
					Vector3 back = plan.EdgeCentre(cell, side) + inward * 1.25f;
					float yaw = StructureMath.Yaw(StructureMath.Opposite(side));
					Area area = Footprint(size, back, yaw);
					if (!InRoom(area, 0f) || !Free(area, false)) continue;
					Vector3 gap = back - door;
					options.Add((back, yaw, (float)Math.Sqrt(gap.x * gap.x + gap.z * gap.z) + (side == Side.Back ? 1f : 0f) + random.Value()));
				}
			}
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			for (int i = 0; i < Math.Min(6, options.Count); i++)
			{
				int before = pieces.Count, solid = solids.Count;
				Put(PieceRole.Counter, options[i].Back, options[i].Yaw);
				Vector3 next = options[i].Back + StructureMath.Turn(new Vector3(2f, 0f, 0f), options[i].Yaw);
				Area more = Footprint(size, next, options[i].Yaw);
				if (room.Cells.Count > 8 && InRoom(more, 0f) && Free(more, false)) Put(PieceRole.Counter, next, options[i].Yaw);
				if (Keep(before, solid)) return;
			}
		}

		private void Pews()
		{
			// The altar stands against the far wall, the pews face it down both sides of an aisle.
			float mx = (bounds.X0 + bounds.X1) * 0.5f;
			Put(PieceRole.Altar, new Vector3(mx, 0f, bounds.Z0 + 0.5f), 0f);
			Put(PieceRole.Candle, new Vector3(mx - 1.6f, 0f, bounds.Z0 + 0.6f), 0f);
			Put(PieceRole.Candle, new Vector3(mx + 1.6f, 0f, bounds.Z0 + 0.6f), 0f);
			float half = (bounds.X1 - bounds.X0) * 0.5f;
			for (float z = bounds.Z0 + 3.4f; z < bounds.Z1 - 1.6f; z += 1.35f)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Size size = SizeOf(PieceRole.Pew);
					var back = new Vector3(mx + k * (half + 0.72f) * 0.5f, 0f, z + 0.3f);
					Area area = Footprint(size, back, 180f);
					int before = pieces.Count, solid = solids.Count;
					if (!InRoom(area, 0.1f) || !Free(area, false)) continue;
					Put(PieceRole.Pew, back, 180f);
					Keep(before, solid);
				}
			}
		}

		private void GreatHall()
		{
			float mx = (bounds.X0 + bounds.X1) * 0.5f, mz = (bounds.Z0 + bounds.Z1) * 0.5f;
			Size pit = SizeOf(PieceRole.FirePit);
			for (int i = 0; i < 9; i++)
			{
				float z = mz + ((i + 1) / 2) * 0.5f * ((i & 1) == 0 ? 1f : -1f);
				var back = new Vector3(mx, 0f, z - pit.Depth * 0.5f);
				Area area = Footprint(pit, back, 0f);
				if (!InRoom(area, 0.4f) || !Free(area, false)) continue;
				int before = pieces.Count, solid = solids.Count;
				Put(PieceRole.FirePit, back, 0f);
				if (Keep(before, solid)) break;
			}
			DiningSet(PieceRole.LongTable, PieceRole.Bench, 2);
			DiningSet(PieceRole.LongTable, PieceRole.Bench, 2);
		}

		private void Stalls()
		{
			// Partitions every two metres along one side wall.
			Side side = random.Chance(0.5f) ? Side.Left : Side.Right;
			Vector3 inward = StructureMath.Direction(side) * -1f;
			float yaw = StructureMath.Yaw(StructureMath.Opposite(side));
			foreach (PlanCell cell in room.Cells)
			{
				if (!plan.IsFloor(room.Storey, cell) || plan.Edge(room.Storey, cell, side) == EdgeKind.None || !room.Cells.Contains(cell.Next(Side.Front))) continue;
				Vector3 back = plan.EdgeCentre(cell, side) + inward * WallGap + new Vector3(0f, 0f, 1f);
				Area area = Footprint(SizeOf(PieceRole.Stall), back, yaw);
				if (!InRoom(area, 0.05f) || !Free(area, false)) continue;
				int before = pieces.Count, solid = solids.Count;
				Put(PieceRole.Stall, back, yaw);
				Keep(before, solid);
			}
		}
	}
}
