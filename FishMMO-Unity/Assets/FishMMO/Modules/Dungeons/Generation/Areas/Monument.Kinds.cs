using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// The buildings, each from the ground up. Their front is where z is 0.
	internal sealed partial class Monument
	{
		// ── Pyramid ───────────────────────────────────────────────────

		/// <summary>How many cells wide the top of a pyramid is.</summary>
		private const int PyramidTop = 13;

		private static Monument Pyramid(int mostX, int mostZ, int mostUp, int down, DungeonRandom random)
		{
			int terraces = Math.Min((Math.Min(mostX, mostZ) - 2 - PyramidTop) / 4 + 1, (mostUp - 6) / 2);
			if (terraces < 3)
			{
				return null;
			}
			int wide = PyramidTop + 4 * (terraces - 1), top = terraces * 2;
			var m = new Monument(wide + 2, wide + 2, down, top + 6, random);
			int middle = 1 + wide / 2;
			for (int j = 0; j < terraces; j++)
			{
				int a = 1 + 2 * j, b = wide - 2 * j;
				m.Fill(a, a, b, b, 2 * j, 2 * j + 1);
			}
			for (int j = 0; j < terraces; j++)
			{
				int a = 1 + 2 * j, b = wide - 2 * j;
				for (int z = a; z <= b; z++)
				{
					for (int x = a; x <= b; x++)
					{
						if (j == terraces - 1 || x < a + 2 || z < a + 2 || x > b - 2 || z > b - 2)
						{
							m.Set(x, 2 * j + 2, z, Stuff.Floor, true);
						}
					}
				}
			}
			// To and fro up its front, in two flights that part and meet again: each lies along the foot of the terrace it goes up.
			for (int j = 0; j < terraces; j++)
			{
				int lane = 2 * j, y = 2 * j;
				bool parts = (j & 1) == 0;
				for (int hand = -1; hand <= 1; hand += 2)
				{
					int side = parts == hand > 0 ? 1 : 3;
					Cell head = m.Stair(middle + hand * (parts ? 1 : 4), lane, y, side, 2, false, true);
					m.Fill(head.X, lane, head.X, lane, y, y + 1);
					m.Set(head.X, y + 2, lane, Stuff.Floor, true);
				}
			}
			// The shrine, and the stair down from it.
			m.Fill(middle - 2, middle - 2, middle + 2, middle + 3, top, top + 2);
			m.Fill(middle - 1, middle, middle + 1, middle + 2, top + 3, top + 3);
			m.Carve(middle - 1, middle - 1, middle + 1, middle + 1, top, 2);
			m.Carve(middle, middle - 2, middle, middle - 2, top, 1);
			int high = top - 2;
			m.Stair(middle, middle + 4, high, 2, 2, true);
			var hub = new Cell(middle, high, middle + 5);
			m.Set(hub.X, hub.Y, hub.Z, Stuff.Floor);
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Lookout, Cell = new Cell(middle, top, middle - 4) });
			// The floors inside it, from the one under the shrine down to the ground and under that.
			var levels = new List<int>();
			for (int y = high; y > 0; y -= y >= 6 || y == 3 ? 3 : y)
			{
				levels.Add(y);
			}
			levels.Add(0);
			for (int y = -3; y >= 1 - down; y -= 3)
			{
				levels.Add(y);
			}
			Cell above = hub;
			for (int i = 0; i < levels.Count; i++)
			{
				int y = levels[i], reach = PyramidTop / 2 + 2 * (terraces - 1 - Math.Max(0, y + 2) / 2) - 2;
				if (i > 0)
				{
					// The hall of each floor, and a stair to it from the floor over it.
					int half = Math.Min(3, reach - 5);
					if (half >= 1 && m.Solid(middle - half, middle - half, middle + half, middle + half, y, y + 1))
					{
						hub = new Cell(middle, y, middle);
						m.Carve(middle - half, middle - half, middle + half, middle + half, y, 2);
						if (half == 3)
						{
							foreach ((int dx, int dz) in new[] { (-2, -2), (2, -2), (-2, 2), (2, 2) })
							{
								m.Fill(middle + dx, middle + dz, middle + dx, middle + dz, y, y + 1);
							}
						}
						m.Marks.Add(new RoomMark { Kind = i == levels.Count - 1 ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = hub });
					}
					else
					{
						hub = new Cell(middle, y, middle);
						if (m.Is(hub) == Stuff.Mass)
						{
							m.Set(hub.X, hub.Y, hub.Z, Stuff.Floor);
						}
					}
					for (int more = 0; more < (reach > 11 ? 2 : 1); more++)
					{
						m.Descent(hub, above, middle - reach, middle - reach, middle + reach, middle + reach);
					}
				}
				m.Chambers(y, 2, hub, Math.Max(2, reach * reach / 26), middle - reach, middle - reach, middle + reach, middle + reach);
				if (y == 0)
				{
					m.Way(new Cell(middle, 0, 1), 0, hub);
				}
				else if (y > 0 && (y & 1) == 0)
				{
					// Out onto the terrace that lies as high, at the back.
					m.Way(new Cell(middle, y, wide - y), 2, hub);
				}
				above = hub;
			}
			m.Door = new Cell(middle, 0, 0);
			return m;
		}

		/// <summary>A way in from outside: through the wall, and on to a place on that storey.</summary>
		private bool Way(Cell gate, int side, Cell to)
		{
			Part[] before = (Part[])parts.Clone();
			Cell inner = gate.Step(side);
			if (Is(gate) != Stuff.Mass || Is(inner) != Stuff.Mass && Is(inner) != Stuff.Floor)
			{
				return false;
			}
			Set(gate.X, gate.Y, gate.Z, Stuff.Floor);
			if (Is(inner) == Stuff.Mass)
			{
				Set(inner.X, inner.Y, inner.Z, Stuff.Floor);
			}
			if (Passage(inner, to))
			{
				return true;
			}
			Array.Copy(before, parts, parts.Length);
			return false;
		}

		/// <summary>A straight stair through rock from one floor to the next, and the passages to it on both.</summary>
		private bool Descent(Cell low, Cell high, int x0, int z0, int x1, int z1)
		{
			int storeys = high.Y - low.Y;
			for (int tries = 0; tries < 160; tries++)
			{
				int side = random.Range(0, 3), x = random.Range(x0, x1), z = random.Range(z0, z1);
				bool good = true;
				for (int k = -1; k <= storeys * 2 && good; k++)
				{
					int at = k < 0 ? low.Y : low.Y + (k >> 1), cx = x + Sides.X[side] * k, cz = z + Sides.Z[side] * k;
					for (int over = Math.Max(low.Y - 1, -Down) - at; over <= 2 && good; over++)
					{
						for (int across = -1; across <= 1 && good; across++)
						{
							int nx = cx + Sides.X[side + 1 & 3] * across, nz = cz + Sides.Z[side + 1 & 3] * across;
							good = Within(nx, at + over, nz) && Is(nx, at + over, nz) == Stuff.Mass;
						}
					}
				}
				if (!good)
				{
					continue;
				}
				Part[] before = (Part[])parts.Clone();
				Cell head = Stair(x, z, low.Y, side, storeys, true);
				var foot = new Cell(x - Sides.X[side], low.Y, z - Sides.Z[side]);
				Set(head.X, head.Y, head.Z, Stuff.Floor);
				Set(foot.X, foot.Y, foot.Z, Stuff.Floor);
				if (Passage(foot, low) && Passage(head, high))
				{
					return true;
				}
				Array.Copy(before, parts, parts.Length);
			}
			return false;
		}

		// ── Temple ────────────────────────────────────────────────────

		private static Monument Temple(int mostX, int mostZ, int mostUp, int down, DungeonRandom random)
		{
			int wide = Math.Min(25, mostX) - 1 | 1, deep = Math.Min(47, mostZ);
			if (wide < 15 || deep < 29 || mostUp < 12)
			{
				return null;
			}
			int left = deep - 12, court = Math.Max(5, left * 3 / 10) | 1, hall = Math.Max(5, left * 3 / 10) | 1, c = wide / 2;
			// The great gate is as high as there is room for.
			int gate = Math.Min(4, (mostUp - 9) / 2) * 2 + 1;
			var m = new Monument(wide, deep, down, gate + 5, random);
			// All of it stands a storey over the ground.
			m.Fill(0, 2, wide - 1, deep - 1, 0, 0);
			m.Pave(0, 2, wide - 1, deep - 1, 1);
			for (int x = c - 3; x <= c + 3; x++)
			{
				m.Stair(x, 0, 0, 0, 1, false, true);
			}
			// The gate between its towers, a stair in each.
			m.Fill(1, 3, wide - 2, 7, 1, gate - 1);
			m.Pave(1, 3, wide - 2, 7, gate);
			m.Carve(c - 1, 3, c + 1, 7, 1, 3);
			m.Spiral(2, 4, 1, gate - 1, 2);
			m.Spiral(wide - 5, 4, 1, gate - 1, 3);
			// The court: an arcade along both sides, and a walk on top of it.
			int from = 8, to = from + court - 1;
			for (int z = from; z <= to; z++)
			{
				for (int hand = 0; hand < 2; hand++)
				{
					int X(int x) => hand == 0 ? x : wide - 1 - x;
					m.Fill(X(1), z, X(1), z, 1, 4);
					m.Carve(X(2), z, X(2), z, 1, 3);
					m.Fill(X(2), z, X(3), z, 4, 4);
					if ((z - from & 1) == 0)
					{
						m.Fill(X(3), z, X(3), z, 1, 3);
					}
					else
					{
						m.Carve(X(3), z, X(3), z, 1, 3);
					}
					for (int x = 1; x <= 3; x++)
					{
						m.Set(X(x), 5, z, Stuff.Floor);
					}
				}
			}
			foreach (int x in new[] { 2, wide - 3 })
			{
				m.Set(x, 1, 7, Stuff.Floor);
				m.Set(x, 5, 7, Stuff.Floor);
			}
			// The hall of columns: higher over its middle way.
			from = to + 1;
			to = from + hall + 1;
			m.Fill(1, from, wide - 2, deep - 2, 1, 4);
			m.Carve(2, from + 1, wide - 3, to - 1, 1, 3);
			m.Fill(c - 2, from, c + 2, to, 5, 5);
			for (int z = from + 1; z < to; z++)
			{
				for (int x = c - 1; x <= c + 1; x++)
				{
					m.Set(x, 4, z, Stuff.Air);
				}
				for (int x = c + 2; x <= wide - 4 && (z - from & 1) == 0; x += 2)
				{
					m.Fill(x, z, x, z, 1, 3);
					m.Fill(2 * c - x, z, 2 * c - x, z, 1, 3);
				}
			}
			m.Carve(c - 1, from, c + 1, from, 1, 2);
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Foe, Cell = new Cell(c, 1, (from + to) / 2) });
			// The holy of holies, and what the priests kept round it.
			int back = deep - 2 - to, holy = Math.Max(1, Math.Min(2, (back - 5) / 2)), middle = to + 3 + holy;
			m.Carve(c - 2, middle - holy, c + 2, middle + holy, 1, 3);
			var hub = new Cell(c, 1, middle);
			m.Passage(new Cell(c, 1, to - 1), hub);
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Chest, Cell = new Cell(c, 1, middle + holy) });
			if (down >= 4)
			{
				var crypt = new Cell(c, -3, middle);
				m.Carve(c - 2, middle - 1, c + 2, middle + 1, -3, 2);
				bool stairs = m.Descent(crypt, hub, 2, to + 1, wide - 3, deep - 3);
				if (stairs)
				{
					m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Chest, Cell = crypt });
					m.Chambers(-3, 2, crypt, 9, 1, 4, wide - 2, deep - 3);
				}
				else
				{
					m.Fill(c - 2, middle - 1, c + 2, middle + 1, -3, -2);
				}
			}
			m.Chambers(1, 2, hub, 8, 2, to + 1, wide - 3, deep - 3);
			// Over the innermost room a house of its own, higher than all but the gate.
			bool bare = true;
			for (int z = middle - holy - 1; z <= middle + holy + 1; z++)
			{
				for (int x = c - 3; x <= c + 3; x++)
				{
					bare &= m.Is(x, 4, z) == Stuff.Mass && m.Is(x, 5, z) == Stuff.Out;
				}
			}
			if (bare && middle - holy - 1 > to + 1 && middle + holy + 1 < deep - 2)
			{
				m.Fill(c - 3, middle - holy - 1, c + 3, middle + holy + 1, 5, 6);
			}
			// Its roof, but for the high middle of the hall.
			for (int z = from; z <= deep - 2; z++)
			{
				for (int x = 1; x <= wide - 2; x++)
				{
					if (m.Is(x, 5, z) == Stuff.Out)
					{
						m.Set(x, 5, z, Stuff.Floor);
					}
				}
			}
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Lookout, Cell = new Cell(c, gate, 4) });
			m.Door = new Cell(c, 0, -1);
			return m;
		}

		// ── Castle ────────────────────────────────────────────────────

		private static Monument Castle(int mostX, int mostZ, int mostUp, int down, DungeonRandom random)
		{
			int wide = Math.Min(45, mostX) - 1 | 1, deep = Math.Min(49, mostZ) - 1 | 1;
			if (wide < 27 || deep < 31 || mostUp < 16)
			{
				return null;
			}
			const int Walk = 4;
			int floors = Math.Min(5, (mostUp - 4) / 4), c = wide / 2, towers = Math.Min(12, Math.Max(8, floors * 4 - 4));
			var m = new Monument(wide, deep, down, floors * 4 + 4, random);
			int farX = wide - 1, farZ = deep - 1;
			// The curtain, with a walk on top of it from tower to tower.
			foreach (int z in new[] { 3, farZ - 3 })
			{
				m.Fill(5, z, farX - 5, z, 0, Walk - 1);
				m.Pave(5, z, farX - 5, z, Walk);
			}
			foreach (int x in new[] { 3, farX - 3 })
			{
				m.Fill(x, 5, x, farZ - 5, 0, Walk - 1);
				m.Pave(x, 5, x, farZ - 5, Walk);
			}
			for (int k = 0; k < 4; k++)
			{
				bool east = (k & 1) != 0, north = k >= 2;
				int x = east ? farX - 4 : 0, z = north ? farZ - 4 : 0;
				m.Fill(x, z, x + 4, z + 4, 0, towers - 1);
				m.Pave(x, z, x + 4, z + 4, towers);
				// Its landings lie in the corner that looks into the castle.
				m.Spiral(x + 1, z + 1, 0, towers, (east ? 0 : 1) | (north ? 0 : 2));
				int inX = east ? x : x + 4, inZ = north ? z : z + 4, landX = east ? x + 1 : x + 3, landZ = north ? z + 1 : z + 3;
				m.Set(inX, 0, landZ, Stuff.Floor);
				m.Set(inX, 0, inZ, Stuff.Floor);
				m.Set(inX, Walk, landZ, Stuff.Floor);
				m.Set(landX, Walk, inZ, Stuff.Floor);
				m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Lookout, Cell = new Cell(landX, towers, landZ) });
			}
			// The gatehouse: the way in, and a room over it one comes to from the walks.
			m.Fill(c - 4, 1, c + 4, 5, 0, 7);
			m.Carve(c - 1, 1, c + 1, 5, 0, 2);
			m.Carve(c - 3, 2, c + 3, 4, Walk, 2);
			m.Set(c - 4, Walk, 3, Stuff.Floor);
			m.Set(c + 4, Walk, 3, Stuff.Floor);
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Foe, Cell = new Cell(c, Walk, 3) });
			// The keep.
			int half = Math.Min(8, Math.Min(wide / 2 - 8, (deep - 20) / 2)), keepZ = farZ - 6 - half, x0 = c - half, z0 = keepZ - half, x1 = c + half, z1 = keepZ + half, under = down >= 5 ? 4 : 0;
			m.Fill(x0, z0, x1, z1, 0, floors * 4 - 1);
			m.Pave(x0, z0, x1, z1, floors * 4);
			m.Spiral(x0 + 1, z0 + 1, -under, floors * 4 + under, 3);
			var land = new Cell(x0 + 3, 0, z0 + 3);
			for (int f = under > 0 ? -1 : 0; f < floors; f++)
			{
				int y = f * 4;
				// A great hall on every floor, never in the same place.
				int hallX = Math.Max(4, half), hallZ = Math.Max(3, half - 1 + random.Range(0, 2)), fromX = x1 - hallX, fromZ = random.Chance(0.5f) ? z1 - hallZ : z0 + 1;
				hallX = Math.Min(hallX, x1 - fromX);
				var hub = new Cell(fromX + hallX / 2, y, fromZ + hallZ / 2);
				if (f >= 0)
				{
					m.Carve(fromX, fromZ, fromX + hallX - 1, fromZ + hallZ - 1, y, 3);
				}
				else
				{
					// Down there it is cells.
					m.Set(hub.X, hub.Y, hub.Z, Stuff.Floor);
				}
				var on = new Cell(land.X + 1, y, land.Z);
				m.Set(on.X, on.Y, on.Z, Stuff.Floor);
				if (!m.Passage(on, hub))
				{
					on = new Cell(land.X, y, land.Z + 1);
					m.Set(on.X, on.Y, on.Z, Stuff.Floor);
					m.Passage(on, hub);
				}
				m.Marks.Add(new RoomMark { Kind = f == floors - 1 ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = hub });
				m.Chambers(y, f < 0 ? 1 : 2, hub, half + (f < 0 ? 5 : 0), x0 + 1, z0 + 1, x1 - 1, z1 - 1);
				if (f == 0)
				{
					m.Way(new Cell(c, 0, z0), 0, hub);
				}
				else if (y == Walk && m.Way(new Cell(c, y, z1), 2, hub))
				{
					// A bridge to the walk on the curtain behind it.
					for (int z = z1 + 1; z < farZ - 3; z++)
					{
						m.Deck(c, z, y);
					}
				}
			}
			// What the corners of its roof have.
			foreach ((int x, int z) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
			{
				m.Fill(x, z, x, z, floors * 4, floors * 4 + 1);
			}
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Lookout, Cell = new Cell(c, floors * 4, keepZ) });
			// Houses in the yard.
			for (int i = 0, tries = 0; i < 6 && tries < 80; tries++)
			{
				int sx = random.Range(4, 6), sz = random.Range(4, 5), x = random.Range(6, farX - 5 - sx), z = random.Range(7, farZ - 5 - sz);
				bool free = true;
				for (int k = 0; k < (sx + 4) * (sz + 4) && free; k++)
				{
					free = m.Is(x - 2 + k % (sx + 4), 0, z - 2 + k / (sx + 4)) == Stuff.Out && (Math.Abs(x + sx / 2 - c) > sx / 2 + 2 || z > z0);
				}
				if (!free)
				{
					continue;
				}
				m.Fill(x, z, x + sx - 1, z + sz - 1, 0, 2);
				m.Carve(x + 1, z + 1, x + sx - 2, z + sz - 2, 0, 2);
				m.Set(x < c ? x + sx - 1 : x, 0, z + 1, Stuff.Floor);
				m.Marks.Add(new RoomMark { Kind = random.Chance(0.4f) ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = new Cell(x + sx / 2, 0, z + sz / 2) });
				i++;
			}
			m.Door = new Cell(c, 0, 0);
			return m;
		}

		// ── Tower ─────────────────────────────────────────────────────

		private static Monument Tower(int mostX, int mostZ, int mostUp, int down, DungeonRandom random)
		{
			int round = Math.Min(8, (Math.Min(mostX, mostZ) - 7) / 2), floors = Math.Min(14, (mostUp - 7) / 3);
			if (round < 6 || floors < 3)
			{
				return null;
			}
			int size = round * 2 + 7, c = size / 2;
			var m = new Monument(size, size, down, floors * 3 + 7, random);
			// Eight sides, the slanting ones a little shorter.
			int slant = round >= 8 ? 29 : round == 7 ? 30 : 32;
			bool In(int dx, int dz, int r) => Math.Abs(dx) <= r && Math.Abs(dz) <= r && (Math.Abs(dx) + Math.Abs(dz)) * 20 <= r * slant;
			void Each(int r, Action<int, int> do_)
			{
				for (int dz = -r; dz <= r; dz++)
				{
					for (int dx = -r; dx <= r; dx++)
					{
						if (In(dx, dz, r))
						{
							do_(dx, dz);
						}
					}
				}
			}
			int top = floors * 3;
			Each(round, (dx, dz) => m.Fill(c + dx, c + dz, c + dx, c + dz, 0, top - 1));
			int well = round >= 7 ? 2 : 1;
			for (int f = 0; f < floors; f++)
			{
				int y = f * 3;
				bool open = f > 0 && f < floors - 1;
				Each(round - 1, (dx, dz) =>
				{
					bool hole = open && In(dx, dz, well);
					m.Set(c + dx, y, c + dz, hole ? Stuff.Air : Stuff.Floor);
					m.Set(c + dx, y + 1, c + dz, Stuff.Air);
					m.Set(c + dx, y + 2, c + dz, Stuff.Air);
				});
				if (!open)
				{
					// What holds up the floors where the well is not.
					foreach ((int dx, int dz) in new[] { (-3, -2), (3, -2), (-3, 2), (3, 2) })
					{
						m.Fill(c + dx, c + dz, c + dx, c + dz, y, y + 2);
					}
				}
				m.Marks.Add(new RoomMark { Kind = f == floors - 1 ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = new Cell(c + (open ? well + 1 : 0), y, c) });
			}
			Each(round, (dx, dz) => m.Set(c + dx, top, c + dz, Stuff.Floor));
			for (int f = 0; f < floors; f++)
			{
				// From floor to floor along one wall after another.
				int side = f & 3, on = side + 1 & 3, off = round - 2, y = f * 3;
				int x = c + Sides.X[side] * off - Sides.X[on] * 3, z = c + Sides.Z[side] * off - Sides.Z[on] * 3;
				m.Stair(x, z, y, on, 3, true);
				// Behind the stair is rock: nobody looks for a way there.
				for (int k = -4; k <= 3; k++)
				{
					int bx = x + Sides.X[on] * (k + 3) + Sides.X[side], bz = z + Sides.Z[on] * (k + 3) + Sides.Z[side];
					if (k >= -3 && k <= 2 && m.Is(bx, y, bz) == Stuff.Floor)
					{
						m.Fill(bx, bz, bx, bz, y, y + 2);
					}
				}
				if (f == 0)
				{
					continue;
				}
				// A balcony on the other side.
				int out_ = side + 2 & 3, along = out_ + 1 & 3;
				m.Set(c + Sides.X[out_] * round, y, c + Sides.Z[out_] * round, Stuff.Floor);
				for (int far = 1; far <= 2; far++)
				{
					for (int k = -2; k <= 2; k++)
					{
						if (far == 1 || Math.Abs(k) < 2)
						{
							m.Deck(c + Sides.X[out_] * (round + far) + Sides.X[along] * k, c + Sides.Z[out_] * (round + far) + Sides.Z[along] * k, y);
						}
					}
				}
			}
			// The way in, and over all of it a lantern on eight piers.
			m.Carve(c, c - round, c, c - round, 0, 2);
			foreach ((int dx, int dz) in new[] { (-3, -1), (-3, 1), (3, -1), (3, 1), (-1, -3), (1, -3), (-1, 3), (1, 3) })
			{
				if (m.Is(c + dx, top, c + dz) == Stuff.Floor)
				{
					m.Fill(c + dx, c + dz, c + dx, c + dz, top, top + 2);
				}
			}
			Each(3, (dx, dz) =>
			{
				if (m.Is(c + dx, top, c + dz) == Stuff.Floor)
				{
					m.Set(c + dx, top + 1, c + dz, Stuff.Air);
					m.Set(c + dx, top + 2, c + dz, Stuff.Air);
				}
				if (m.Is(c + dx, top, c + dz) != Stuff.Step && m.Is(c + dx, top, c + dz) != Stuff.Air)
				{
					m.Set(c + dx, top + 3, c + dz, Stuff.Mass);
				}
			});
			Each(2, (dx, dz) => m.Fill(c + dx, c + dz, c + dx, c + dz, top + 4, top + 4));
			m.Fill(c, c, c, c, top + 5, top + 6);
			m.Marks.Add(new RoomMark { Kind = RoomMarkKind.Lookout, Cell = new Cell(c, top, c) });
			m.Door = new Cell(c, 0, c - round - 1);
			return m;
		}

		// ── Mushrooms and trees ───────────────────────────────────────

		private struct Stem
		{
			public int X, Z, High, Wide, Mirror;
			/// <summary>The storeys it has a deck on, from the lowest.</summary>
			public List<int> Decks;
		}

		private static Monument Grove(int mostX, int mostZ, int mostUp, int down, DungeonRandom random, bool trees)
		{
			int tall = Math.Min(trees ? 24 : 18, mostUp - (trees ? 8 : 7)) / 2 * 2;
			if (mostX < 24 || mostZ < 24 || tall < 6)
			{
				return null;
			}
			int sizeX = Math.Min(54, mostX), sizeZ = Math.Min(54, mostZ);
			var m = new Monument(sizeX, sizeZ, down, tall + (trees ? 8 : 7), random);
			var stems = new List<Stem>();
			int wanted = Math.Max(3, Math.Min(7, sizeX * sizeZ / 260));
			for (int tries = 0; tries < 600 && stems.Count < wanted; tries++)
			{
				int wide = stems.Count == 0 ? 7 : random.Range(5, 6), x = random.Range(wide + 1, sizeX - wide - 2), z = random.Range(wide + 1, sizeZ - wide - 2);
				if (stems.Count == 0 && Math.Abs(x - sizeX / 2) + Math.Abs(z - sizeZ / 2) > sizeX / 3 || stems.Exists(other => Math.Max(Math.Abs(other.X - x), Math.Abs(other.Z - z)) < other.Wide + wide + 2))
				{
					continue;
				}
				int high = stems.Count == 0 ? tall : Math.Max(4, tall * random.Range(35, 85) / 200 * 2);
				var stem = new Stem { X = x, Z = z, High = high, Wide = wide, Mirror = random.Range(0, 3), Decks = new List<int>() };
				for (int y = random.Range(2, 3) * 2; y <= high - 4; y += random.Range(trees ? 2 : 3, 4) * 2)
				{
					stem.Decks.Add(y);
				}
				stem.Decks.Add(high);
				stems.Add(stem);
			}
			if (stems.Count < 2)
			{
				return null;
			}
			foreach (Stem stem in stems)
			{
				m.Raise(stem, trees);
			}
			for (int i = 1; i < stems.Count; i++)
			{
				// To the nearest of those before it, so that all of them hang together, and now and then to another.
				var near = stems.GetRange(0, i);
				Stem own = stems[i];
				near.Sort((a, b) => Away(a, own) != Away(b, own) ? Away(a, own).CompareTo(Away(b, own)) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
				for (int k = 0; k < Math.Min(2, near.Count); k++)
				{
					m.Bridge(own, near[k]);
				}
			}
			m.Door = new Cell(stems[0].X, 0, stems[0].Z - 4);
			return m;
		}

		private static int Away(in Stem a, in Stem b) => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);

		private void Raise(in Stem stem, bool tree)
		{
			int x = stem.X, z = stem.Z, high = stem.High;
			bool Round(int dx, int dz, int r) => dx * dx + dz * dz <= r * r + r;
			// A stem as wide as a house, with its corners off.
			for (int dz = -2; dz <= 2; dz++)
			{
				for (int dx = -2; dx <= 2; dx++)
				{
					if (Math.Abs(dx) + Math.Abs(dz) < 4)
					{
						Fill(x + dx, z + dz, x + dx, z + dz, 0, high + 2);
					}
				}
			}
			Spiral(x - 1, z - 1, 0, high, stem.Mirror);
			Fill(x - 1, z - 1, x + 1, z + 1, high + 2, high + 2);
			int landX = (stem.Mirror & 1) != 0 ? 1 : -1, landZ = (stem.Mirror & 2) != 0 ? 1 : -1;
			void Doors(int y)
			{
				Set(x + landX * 2, y, z + landZ, Stuff.Floor);
				Set(x + landX, y, z + landZ * 2, Stuff.Floor);
			}
			Doors(0);
			for (int i = 0; i < stem.Decks.Count; i++)
			{
				int y = stem.Decks[i], wide = y == high ? stem.Wide : Math.Max(4, stem.Wide - random.Range(1, 2));
				bool whole = y == high || random.Chance(tree ? 0.75f : 0.4f);
				for (int dz = -wide; dz <= wide; dz++)
				{
					for (int dx = -wide; dx <= wide; dx++)
					{
						// Lower ones do not always go all the way round.
						if (Round(dx, dz, wide) && (whole || dx * landX + dz * landZ > -2) && (dx != 0 || dz != 0))
						{
							Deck(x + dx, z + dz, y);
						}
					}
				}
				Doors(y);
				Marks.Add(new RoomMark { Kind = y == high ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = new Cell(x + landX * 4, y, z + landZ) });
			}
			// Over that comes the cap, or the crown: it is drawn, one does not walk on it.
		}

		/// <summary>A bridge between the two decks of two stems that lie least far apart in height, when one fits.</summary>
		private bool Bridge(in Stem a, in Stem b)
		{
			var pairs = new List<(int, int)>();
			foreach (int one in a.Decks)
			{
				foreach (int other in b.Decks)
				{
					pairs.Add((one, other));
				}
			}
			pairs.Sort((p, q) => Math.Abs(p.Item1 - p.Item2) != Math.Abs(q.Item1 - q.Item2) ? Math.Abs(p.Item1 - p.Item2).CompareTo(Math.Abs(q.Item1 - q.Item2)) : q.CompareTo(p));
			foreach ((int from, int to) in pairs)
			{
				for (int first = 0; first < 2; first++)
				{
					if (Bridge(a, b, from, to, first == 0))
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool Bridge(in Stem a, in Stem b, int from, int to, bool alongX)
		{
			var way = new List<(int x, int z)>();
			int x = a.X, z = a.Z;
			while (x != b.X || z != b.Z)
			{
				if (alongX && x != b.X || z == b.Z)
				{
					x += Math.Sign(b.X - x);
				}
				else
				{
					z += Math.Sign(b.Z - z);
				}
				way.Add((x, z));
			}
			// From the last cell of the one deck to the first of the other.
			int start = way.FindLastIndex(c => Is(c.x, from, c.z) == Stuff.Floor), end = way.FindIndex(Math.Max(0, start + 1), c => Is(c.x, to, c.z) == Stuff.Floor);
			if (start < 0 || end < 0 || end - start < 2)
			{
				return false;
			}
			int steps = Math.Abs(to - from) * 2, sign = Math.Sign(to - from), high = from * 4;
			var laid = new List<(int x, int z, int high, int side)>();
			for (int i = start + 1; i < end; i++)
			{
				(int px, int pz) = way[i - 1];
				(int cx, int cz) = way[i];
				(int nx, int nz) = way[i + 1];
				bool straight = nx - cx == cx - px && nz - cz == cz - pz;
				int side = Array.FindIndex(new[] { 0, 1, 2, 3 }, s => Sides.X[s] == cx - px && Sides.Z[s] == cz - pz);
				if (steps > 0 && straight)
				{
					laid.Add((cx, cz, sign > 0 ? high : high - 2, sign > 0 ? side : Sides.Back(side)));
					high += 2 * sign;
					steps--;
				}
				else
				{
					laid.Add((cx, cz, high, -1));
				}
			}
			if (steps > 0)
			{
				return false;
			}
			foreach ((int cx, int cz, int at, int _) in laid)
			{
				int y = at >> 2;
				for (int k = -2; k <= 2; k++)
				{
					Stuff there = Is(cx, y + k, cz);
					if (there != Stuff.Out && !(k == -2 && there != Stuff.Mass) && !(k != 0 && there == Stuff.Air) && !(y + k <= 0 && there == Stuff.Floor))
					{
						return false;
					}
				}
			}
			foreach ((int cx, int cz, int at, int side) in laid)
			{
				int y = at >> 2;
				Deck(cx, cz, y);
				ref Part part = ref At(cx, y, cz);
				part.Rise = (byte)(at & 3);
				if (side >= 0)
				{
					part.Is = Stuff.Step;
					part.Climb = 2;
					part.Side = (byte)side;
				}
			}
			return true;
		}
	}
}
