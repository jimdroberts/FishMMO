using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	public sealed partial class StructurePlanner
	{
		private const int Cuts = 260;

		/// <summary>A piece of floor while the rooms are being cut.</summary>
		private readonly struct Patch
		{
			public readonly int X, Z, W, D;

			public Patch(int x, int z, int w, int d)
			{
				X = x;
				Z = z;
				W = w;
				D = d;
			}

			public int Area => W * D;
			public bool Contains(PlanCell c) => c.X >= X && c.Z >= Z && c.X < X + W && c.Z < Z + D;
		}

		/// <summary>The share of a floor a room likes, for judging a cut.</summary>
		private static float Share(RoomKind kind)
		{
			switch (kind)
			{
				case RoomKind.Hall: return 0.24f;
				case RoomKind.Landing: return 0.22f;
				case RoomKind.Living: return 0.34f;
				case RoomKind.GreatHall:
				case RoomKind.Taproom:
				case RoomKind.Barn:
				case RoomKind.ShopFloor: return 0.6f;
				case RoomKind.Kitchen: return 0.24f;
				case RoomKind.Dining: return 0.26f;
				case RoomKind.MasterBedroom: return 0.32f;
				case RoomKind.Bedroom: return 0.24f;
				case RoomKind.Study:
				case RoomKind.Workshop: return 0.18f;
				case RoomKind.Storage: return 0.18f;
				case RoomKind.Pantry: return 0.1f;
				default: return 0.5f;
			}
		}

		/// <summary>The fewest cells along a room's shorter side.</summary>
		private static int LeastSide(RoomKind kind)
		{
			switch (kind)
			{
				case RoomKind.Pantry:
				case RoomKind.Storage:
				case RoomKind.Hall:
				case RoomKind.Landing:
				case RoomKind.Study: return 1;
				default: return 2;
			}
		}

		/// <summary>True for rooms nobody should have to walk through to reach another.</summary>
		private static bool IsPrivate(RoomKind kind)
		{
			return kind == RoomKind.Bedroom || kind == RoomKind.MasterBedroom || kind == RoomKind.Pantry || kind == RoomKind.Storage || kind == RoomKind.Study;
		}

		private static bool WantsWindow(RoomKind kind) => kind != RoomKind.Pantry && kind != RoomKind.Storage && kind != RoomKind.Cellar && kind != RoomKind.Void;

		/// <summary>How gladly two rooms share a door: low is better; a bedroom behind a bedroom is a last resort.</summary>
		private static float DoorCost(RoomKind a, RoomKind b)
		{
			if (a > b) (a, b) = (b, a);
			bool hub = IsHub(a) || IsHub(b);
			if (hub) return b == RoomKind.Pantry || a == RoomKind.Pantry ? 1.5f : 1f;
			if (Is(a, b, RoomKind.Kitchen, RoomKind.Pantry)) return 0.4f;
			if (Is(a, b, RoomKind.Kitchen, RoomKind.Dining)) return 0.5f;
			if (Is(a, b, RoomKind.Kitchen, RoomKind.Living)) return 0.9f;
			if (Is(a, b, RoomKind.Living, RoomKind.Dining)) return 0.8f;
			if (Is(a, b, RoomKind.Living, RoomKind.Study)) return 1.2f;
			if (IsPrivate(a) && IsPrivate(b)) return 9f;
			if (IsPrivate(a) || IsPrivate(b)) return 2.5f;
			return 1.4f;
		}

		private static bool Is(RoomKind a, RoomKind b, RoomKind first, RoomKind second) => (a == first && b == second) || (a == second && b == first);

		private static bool IsHub(RoomKind kind)
		{
			switch (kind)
			{
				case RoomKind.Hall:
				case RoomKind.Landing:
				case RoomKind.ShopFloor:
				case RoomKind.Taproom:
				case RoomKind.GreatHall:
				case RoomKind.Barn:
				case RoomKind.GuardRoom:
				case RoomKind.Nave:
				case RoomKind.Porch: return true;
				default: return false;
			}
		}

		private bool Rooms(out string why)
		{
			why = null;
			WingPlan main = plan.Wings[0];
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				int above = s - plan.Ground;
				for (int w = 0; w < plan.Wings.Count; w++)
				{
					WingPlan wing = plan.Wings[w];
					bool cellar = above < 0;
					if (cellar && w > 0) continue;
					if (above >= wing.Storeys) continue;
					var patch = new Patch(wing.X, wing.Z, wing.Width, wing.Depth);

					if (cellar)
					{
						Lay(s, new List<Patch> { patch }, new List<RoomKind> { RoomKind.Cellar }, 0);
						continue;
					}
					if (wing.Tall)
					{
						RoomKind kind = above > 0 ? RoomKind.Void : w == 0 ? programme.Hub : RoomKind.Porch;
						Lay(s, new List<Patch> { patch }, new List<RoomKind> { kind }, 0);
						continue;
					}
					if (w > 0)
					{
						List<RoomKind> list = above == 0 ? programme.WingGround : programme.WingUpper;
						RoomKind kind = list.Count > 0 ? list[(w - 1) % list.Count] : RoomKind.Storage;
						Lay(s, new List<Patch> { patch }, new List<RoomKind> { kind }, 0);
						continue;
					}

					RoomKind hub = above == 0 ? programme.Hub : programme.UpperHub;
					var wanted = new List<RoomKind>(above == 0 ? programme.Ground : programme.Upper[above - 1]);
					if (wanted.Count == 1 && wanted[0] == RoomKind.Lookout)
					{
						Lay(s, new List<Patch> { patch }, wanted, 0);
						continue;
					}
					if (spec.Purpose == StructurePurpose.Tower && above > 0 && patch.Area < 12)
					{
						// A tower this slim has one room to a floor.
						Lay(s, new List<Patch> { patch }, new List<RoomKind> { RoomKind.Bedroom }, 0);
						continue;
					}
					bool laid = false;
					while (!laid)
					{
						laid = CutRooms(s, patch, hub, wanted);
						if (laid) break;
						if (wanted.Count <= (hub == RoomKind.Living || spec.Purpose != StructurePurpose.Cottage ? 1 : 0))
						{
							why = $"the rooms of storey {s} do not fit";
							return false;
						}
						// The last on the list is the one a small house can do without.
						wanted.RemoveAt(wanted.Count - 1);
					}
				}
			}
			return true;
		}

		private void Lay(int storey, List<Patch> patches, List<RoomKind> kinds, int extraHubPatch)
		{
			var rooms = new RoomPlan[kinds.Count];
			for (int i = 0; i < patches.Count; i++)
			{
				int k = i < kinds.Count ? i : extraHubPatch;
				RoomPlan room = rooms[k];
				if (room == null)
				{
					room = new RoomPlan { Id = plan.Rooms.Count, Kind = kinds[k], Storey = storey };
					rooms[k] = room;
					plan.Rooms.Add(room);
				}
				Patch p = patches[i];
				for (int x = p.X; x < p.X + p.W; x++)
				{
					for (int z = p.Z; z < p.Z + p.D; z++)
					{
						room.Cells.Add(new PlanCell(x, z));
						plan.Storeys[storey].Room[x, z] = room.Id;
					}
				}
			}
		}

		/// <summary>Tries many ways to cut the floor and keeps the one that lives best.</summary>
		private bool CutRooms(int storey, Patch floor, RoomKind hub, List<RoomKind> others)
		{
			var must = new List<PlanCell>();
			StairPlan up = plan.StairFrom(storey);
			StairPlan down = plan.StairFrom(storey - 1);
			if (up != null)
			{
				must.AddRange(up.Cells);
				must.Add(up.Entry);
			}
			if (down != null)
			{
				must.AddRange(down.Cells);
				must.Add(down.Exit);
			}

			var patches = new List<Patch>();
			var kinds = new List<RoomKind>();
			List<Patch> best = null;
			List<RoomKind> bestKinds = null;
			float bestScore = float.NegativeInfinity;
			bool ground = storey == plan.Ground;

			for (int cut = 0; cut < Cuts; cut++)
			{
				patches.Clear();
				kinds.Clear();
				// Half the tries give the hub a second patch, so a hall may turn a corner.
				bool bent = others.Count > 0 && cut % 2 == 1;
				int parts = others.Count + 1 + (bent ? 1 : 0);
				if (floor.Area < parts) continue;
				Split(floor, parts, patches);

				// The patch with the stairs, or a front one when there are none, is the hub.
				int hubPatch = -1;
				if (must.Count > 0)
				{
					for (int i = 0; i < patches.Count && hubPatch < 0; i++)
					{
						if (patches[i].Contains(must[0])) hubPatch = i;
					}
				}
				else
				{
					int offset = random.Range(patches.Count);
					for (int i = 0; i < patches.Count && hubPatch < 0; i++)
					{
						int k = (i + offset) % patches.Count;
						if (patches[k].Z + patches[k].D == floor.Z + floor.D) hubPatch = k;
					}
				}
				Move(patches, hubPatch, 0);
				if (bent)
				{
					int offset = random.Range(patches.Count - 1);
					int second = -1;
					for (int i = 0; i < patches.Count - 1 && second < 0; i++)
					{
						int k = 1 + (i + offset) % (patches.Count - 1);
						if (Touch(patches[0], patches[k])) second = k;
					}
					if (second < 0) continue;
					Move(patches, second, patches.Count - 1);
				}

				bool whole = true;
				foreach (PlanCell cell in must)
				{
					whole &= patches[0].Contains(cell) || (bent && patches[patches.Count - 1].Contains(cell));
				}
				if (!whole) continue;

				kinds.Add(hub);
				kinds.AddRange(others);
				for (int i = kinds.Count - 1; i > 1; i--)
				{
					int j = 1 + random.Range(i);
					(kinds[i], kinds[j]) = (kinds[j], kinds[i]);
				}

				float score = Judge(storey, floor, patches, kinds, bent, must, ground);
				if (score > bestScore)
				{
					bestScore = score;
					best = new List<Patch>(patches);
					bestKinds = new List<RoomKind>(kinds);
				}
			}
			if (best == null || float.IsNegativeInfinity(bestScore)) return false;
			Lay(storey, best, bestKinds, 0);
			return true;
		}

		private static void Move(List<Patch> list, int from, int to)
		{
			Patch p = list[from];
			list.RemoveAt(from);
			list.Insert(to, p);
		}

		private static bool Touch(Patch a, Patch b)
		{
			bool x = a.X < b.X + b.W && b.X < a.X + a.W;
			bool z = a.Z < b.Z + b.D && b.Z < a.Z + a.D;
			return (x && (a.Z + a.D == b.Z || b.Z + b.D == a.Z)) || (z && (a.X + a.W == b.X || b.X + b.W == a.X));
		}

		private void Split(Patch p, int parts, List<Patch> into)
		{
			if (parts <= 1)
			{
				into.Add(p);
				return;
			}
			bool alongX = p.W > p.D ? random.Chance(0.78f) : p.W < p.D ? random.Chance(0.22f) : random.Chance(0.5f);
			if (p.W < 2) alongX = false;
			if (p.D < 2) alongX = true;
			int length = alongX ? p.W : p.D;
			int across = alongX ? p.D : p.W;
			int at = random.Between(1, length - 1);
			int firstArea = at * across;
			int secondArea = (length - at) * across;
			int first = (int)Math.Round(parts * firstArea / (float)(firstArea + secondArea) + random.Between(-0.45f, 0.45f));
			first = Math.Max(1, Math.Min(parts - 1, first));
			first = Math.Max(first, parts - secondArea);
			first = Math.Min(first, firstArea);
			if (alongX)
			{
				Split(new Patch(p.X, p.Z, at, p.D), first, into);
				Split(new Patch(p.X + at, p.Z, p.W - at, p.D), parts - first, into);
			}
			else
			{
				Split(new Patch(p.X, p.Z, p.W, at), first, into);
				Split(new Patch(p.X, p.Z + at, p.W, p.D - at), parts - first, into);
			}
		}

		// Scratch for judging, sized to the largest floor.
		private readonly int[,] judged = new int[32, 32];
		private readonly bool[,] standable = new bool[32, 32];

		private float Judge(int storey, Patch floor, List<Patch> patches, List<RoomKind> kinds, bool bent, List<PlanCell> must, bool ground)
		{
			StairPlan up = plan.StairFrom(storey);
			StairPlan down = plan.StairFrom(storey - 1);
			int rooms = kinds.Count;
			for (int i = 0; i < patches.Count; i++)
			{
				Patch p = patches[i];
				int id = i < rooms ? i : 0;
				for (int x = p.X; x < p.X + p.W; x++)
				{
					for (int z = p.Z; z < p.Z + p.D; z++)
					{
						judged[x, z] = id;
						var cell = new PlanCell(x, z);
						standable[x, z] = !(up != null && up.Covers(cell)) && !(down != null && down.Covers(cell));
					}
				}
			}

			float score = random.Value() * 0.8f;
			float total = 0f;
			for (int i = 0; i < rooms; i++)
			{
				total += Share(kinds[i]);
			}
			int stairs = must.Count > 0 ? (up != null && down != null ? 4 : (up ?? down).Turns ? 4 : 2) : 0;

			for (int i = 0; i < rooms; i++)
			{
				Patch p = patches[i];
				int area = p.Area + (i == 0 && bent ? patches[patches.Count - 1].Area - 0 : 0) - (i == 0 ? stairs : 0);
				int shorter = Math.Min(p.W, p.D);
				int longer = Math.Max(p.W, p.D);
				if (i > 0 && shorter < LeastSide(kinds[i])) return float.NegativeInfinity;
				if (i > 0 && longer < 2 && kinds[i] != RoomKind.Pantry && kinds[i] != RoomKind.Storage) return float.NegativeInfinity;
				if (i == 0 && LeastSide(kinds[0]) > 1 && shorter < 2 && !bent) return float.NegativeInfinity;
				float want = Share(kinds[i]) / total;
				float has = area / (float)(floor.Area - stairs);
				score -= 5f * Math.Abs(has - want) / want;
				if (longer > shorter * 2 && i > 0) score -= 1.5f * (longer / (float)shorter - 2f);

				bool outside = false;
				for (int x = p.X; x < p.X + p.W && !outside; x++)
				{
					for (int z = p.Z; z < p.Z + p.D && !outside; z++)
					{
						outside = OutsideNear(storey, x, z);
					}
				}
				if (!outside && WantsWindow(kinds[i]) && i > 0) return float.NegativeInfinity;

				float middle = (p.Z + p.D * 0.5f - floor.Z) / floor.D;
				if (kinds[i] == RoomKind.Kitchen || kinds[i] == RoomKind.Pantry || kinds[i] == RoomKind.Storage) score += 1.2f * (1f - middle);
				if (kinds[i] == RoomKind.Living || kinds[i] == RoomKind.MasterBedroom) score += 0.8f * middle;
			}

			// The hub must hang together around the stairs, and at street level reach a front wall.
			if (!HubHolds(floor, up, down)) return float.NegativeInfinity;
			if (ground)
			{
				bool front = false;
				for (int x = floor.X; x < floor.X + floor.W; x++)
				{
					int z = floor.Z + floor.D - 1;
					front |= judged[x, z] == 0 && standable[x, z] && plan.WingAt(x, z + 1) == null;
				}
				if (!front && !programme.Bell) return float.NegativeInfinity;
			}

			// Join the rooms up by their cheapest doors; what cannot be joined cannot be lived in.
			var joined = new bool[rooms];
			joined[0] = true;
			for (int step = 1; step < rooms; step++)
			{
				float cheapest = float.PositiveInfinity;
				int next = -1;
				for (int a = 0; a < rooms; a++)
				{
					if (!joined[a]) continue;
					for (int b = 0; b < rooms; b++)
					{
						if (joined[b] || !SharesDoorway(floor, a, b)) continue;
						float cost = DoorCost(kinds[a], kinds[b]);
						if (cost < cheapest)
						{
							cheapest = cost;
							next = b;
						}
					}
				}
				if (next < 0) return float.NegativeInfinity;
				joined[next] = true;
				score -= cheapest * 1.4f;
			}
			// A wing needs a way in that is not through a bedroom.
			foreach (WingPlan wing in plan.Wings)
			{
				if (wing == plan.Wings[0] || storey - plan.Ground >= wing.Storeys) continue;
				float cheapest = float.PositiveInfinity;
				for (int x = floor.X; x < floor.X + floor.W; x++)
				{
					int z = wing.Z > floor.Z ? floor.Z + floor.D - 1 : floor.Z;
					if (x < wing.X || x >= wing.X + wing.Width || !standable[x, z]) continue;
					cheapest = Math.Min(cheapest, IsPrivate(kinds[judged[x, z]]) ? 6f : 1f);
				}
				if (float.IsPositiveInfinity(cheapest)) return float.NegativeInfinity;
				score -= cheapest;
			}
			return score;
		}

		private bool OutsideNear(int storey, int x, int z)
		{
			for (int i = 0; i < 4; i++)
			{
				int nx = x + StructureMath.Dx((Side)i);
				int nz = z + StructureMath.Dz((Side)i);
				WingPlan wing = plan.WingAt(nx, nz);
				if (wing == null || storey - plan.Ground >= wing.Storeys) return true;
			}
			return false;
		}

		private bool SharesDoorway(Patch floor, int a, int b)
		{
			for (int x = floor.X; x < floor.X + floor.W; x++)
			{
				for (int z = floor.Z; z < floor.Z + floor.D; z++)
				{
					if (!standable[x, z] || judged[x, z] != a) continue;
					for (int i = 0; i < 4; i++)
					{
						int nx = x + StructureMath.Dx((Side)i);
						int nz = z + StructureMath.Dz((Side)i);
						if (nx < floor.X || nz < floor.Z || nx >= floor.X + floor.W || nz >= floor.Z + floor.D) continue;
						if (standable[nx, nz] && judged[nx, nz] == b) return true;
					}
				}
			}
			return false;
		}

		private bool HubHolds(Patch floor, StairPlan up, StairPlan down)
		{
			int count = 0;
			PlanCell start = default;
			for (int x = floor.X; x < floor.X + floor.W; x++)
			{
				for (int z = floor.Z; z < floor.Z + floor.D; z++)
				{
					if (judged[x, z] != 0 || !standable[x, z]) continue;
					if (count++ == 0) start = new PlanCell(x, z);
				}
			}
			if (count == 0) return false;
			if (up != null && !standable[up.Entry.X, up.Entry.Z]) return false;
			if (down != null && !standable[down.Exit.X, down.Exit.Z]) return false;
			var open = new Stack<PlanCell>();
			var seen = new HashSet<PlanCell> { start };
			open.Push(start);
			while (open.Count > 0)
			{
				PlanCell cell = open.Pop();
				for (int i = 0; i < 4; i++)
				{
					PlanCell next = cell.Next((Side)i);
					if (next.X < floor.X || next.Z < floor.Z || next.X >= floor.X + floor.W || next.Z >= floor.Z + floor.D) continue;
					if (judged[next.X, next.Z] == 0 && standable[next.X, next.Z] && seen.Add(next)) open.Push(next);
				}
			}
			return seen.Count == count;
		}
	}
}
