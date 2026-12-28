using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	public sealed partial class StructurePlanner
	{
		// ── Walls and the doors between rooms ──

		private void Walls()
		{
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				StoreyPlan storey = plan.Storeys[s];
				for (int x = 0; x < plan.Width; x++)
				{
					for (int z = 0; z <= plan.Depth; z++)
					{
						storey.AcrossZ[x, z] = Between(s, new PlanCell(x, z - 1), new PlanCell(x, z));
					}
				}
				for (int x = 0; x <= plan.Width; x++)
				{
					for (int z = 0; z < plan.Depth; z++)
					{
						storey.AcrossX[x, z] = Between(s, new PlanCell(x - 1, z), new PlanCell(x, z));
					}
				}
			}
		}

		private EdgeKind Between(int storey, PlanCell a, PlanCell b)
		{
			RoomPlan first = plan.RoomAt(storey, a);
			RoomPlan second = plan.RoomAt(storey, b);
			if (first == second) return EdgeKind.None;
			return first == null || second == null ? EdgeKind.Wall : EdgeKind.Inner;
		}

		private bool Connect(out string why)
		{
			why = null;
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				var rooms = new List<RoomPlan>();
				foreach (RoomPlan room in plan.Rooms)
				{
					if (room.Storey == s && room.Kind != RoomKind.Void) rooms.Add(room);
				}
				if (rooms.Count < 2) continue;

				var doorways = new Dictionary<(int, int), List<PlanEdge>>();
				foreach (RoomPlan room in rooms)
				{
					foreach (PlanCell cell in room.Cells)
					{
						if (!plan.IsFloor(s, cell)) continue;
						for (int i = 0; i < 4; i++)
						{
							var side = (Side)i;
							RoomPlan other = plan.RoomAt(s, cell.Next(side));
							if (other == null || other.Id <= room.Id || !plan.IsFloor(s, cell.Next(side))) continue;
							if (!doorways.TryGetValue((room.Id, other.Id), out List<PlanEdge> list))
							{
								doorways[(room.Id, other.Id)] = list = new List<PlanEdge>();
							}
							list.Add(new PlanEdge(s, cell, side));
						}
					}
				}

				var joined = new HashSet<int> { rooms[0].Id };
				while (joined.Count < rooms.Count)
				{
					float cheapest = float.PositiveInfinity;
					(int, int) pick = default;
					foreach (KeyValuePair<(int, int), List<PlanEdge>> pair in doorways)
					{
						if (joined.Contains(pair.Key.Item1) == joined.Contains(pair.Key.Item2)) continue;
						float cost = DoorCost(plan.Rooms[pair.Key.Item1].Kind, plan.Rooms[pair.Key.Item2].Kind) + random.Value() * 0.05f;
						if (cost < cheapest)
						{
							cheapest = cost;
							pick = pair.Key;
						}
					}
					if (float.IsPositiveInfinity(cheapest))
					{
						why = $"a room of storey {s} has no wall for a door";
						return false;
					}
					OpenBetween(pick, doorways[pick]);
					joined.Add(pick.Item1);
					joined.Add(pick.Item2);
				}

				// A second way round makes a house pleasant to walk: living room to kitchen, or dining room to hall.
				foreach (KeyValuePair<(int, int), List<PlanEdge>> pair in doorways)
				{
					RoomKind a = plan.Rooms[pair.Key.Item1].Kind;
					RoomKind b = plan.Rooms[pair.Key.Item2].Kind;
					bool open = false;
					foreach (PlanEdge edge in pair.Value)
					{
						open |= StructurePlan.IsPassage(plan.Edge(edge));
					}
					if (!open && !IsPrivate(a) && !IsPrivate(b) && random.Chance(0.4f)) OpenBetween(pair.Key, pair.Value);
				}
			}
			return true;
		}

		private void OpenBetween((int, int) rooms, List<PlanEdge> doorways)
		{
			RoomKind a = plan.Rooms[rooms.Item1].Kind;
			RoomKind b = plan.Rooms[rooms.Item2].Kind;
			bool open = Is(a, b, RoomKind.Hall, RoomKind.Living) || Is(a, b, RoomKind.Living, RoomKind.Dining) || Is(a, b, RoomKind.Kitchen, RoomKind.Dining)
				|| Is(a, b, RoomKind.Nave, RoomKind.Porch) || Is(a, b, RoomKind.Living, RoomKind.Kitchen);
			bool arch = Is(a, b, RoomKind.Nave, RoomKind.Porch) || (open && random.Chance(0.5f));
			// The middle of the shared wall leaves both corners free for furniture.
			PlanEdge edge = doorways.Count >= 3 ? doorways[doorways.Count / 2] : doorways[random.Range(doorways.Count)];
			if (Is(a, b, RoomKind.Nave, RoomKind.Porch)) edge = doorways[0];
			plan.SetEdge(edge, arch ? EdgeKind.InnerArch : EdgeKind.InnerDoor);
			if (Is(a, b, RoomKind.Nave, RoomKind.Porch) && doorways.Count > 1) plan.SetEdge(doorways[1], EdgeKind.InnerArch);
		}

		// ── The way in ──

		private bool FrontDoor(out string why)
		{
			why = null;
			int g = plan.Ground;
			var options = new List<(PlanEdge Edge, float Score)>();
			WingPlan entryWing = programme.Bell ? plan.Wings[1] : plan.Wings[0];
			for (int x = entryWing.X; x < entryWing.X + entryWing.Width; x++)
			{
				var cell = new PlanCell(x, entryWing.Z + entryWing.Depth - 1);
				if (plan.Inside(g, cell.Next(Side.Front)) || !plan.IsFloor(g, cell)) continue;
				RoomPlan room = plan.RoomAt(g, cell);
				if (!IsHub(room.Kind) && room.Kind != programme.Hub) continue;
				float fromMiddle = Math.Abs(x + 0.5f - (entryWing.X + entryWing.Width * 0.5f));
				float score = -fromMiddle + random.Value() * 1.1f;
				// Walking in straight against a stair's side is mean; walking in to see its foot is grand.
				StairPlan stair = plan.StairFrom(g);
				if (stair != null && stair.Covers(cell.Next(Side.Back))) score -= stair.Foot.Equals(cell.Next(Side.Back)) ? 0f : 1.5f;
				options.Add((new PlanEdge(g, cell, Side.Front), score));
			}
			if (options.Count == 0)
			{
				why = "no front wall for the door";
				return false;
			}
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			plan.Entry = options[0].Edge;
			if (programme.WideDoor)
			{
				// Two cells side by side for a cart.
				PlanCell first = plan.Entry.Cell;
				PlanCell second = first.Next(Side.Right);
				if (!CanWiden(second))
				{
					second = first;
					first = first.Next(Side.Left);
				}
				if (CanWiden(first) && CanWiden(second))
				{
					plan.Entry = new PlanEdge(g, first, Side.Front);
					plan.SetEdge(plan.Entry, EdgeKind.WideDoor);
					plan.SetEdge(new PlanEdge(g, second, Side.Front), EdgeKind.WideDoor);
					plan.EntryForm = EntryForm.Steps;
					return true;
				}
			}
			plan.SetEdge(plan.Entry, EdgeKind.Door);
			return true;

			bool CanWiden(PlanCell cell) => plan.IsFloor(g, cell) && !plan.Inside(g, cell.Next(Side.Front)) && plan.RoomAt(g, cell) == plan.RoomAt(g, plan.Entry.Cell);
		}

		// ── Fireplaces ──

		private void Hearths()
		{
			if (!spec.Chimney) return;
			var wanting = new List<RoomPlan>();
			foreach (RoomPlan room in plan.Rooms)
			{
				if (room.Storey == plan.Ground && HearthRank(room.Kind) > 0) wanting.Add(room);
			}
			wanting.Sort((a, b) => HearthRank(b.Kind) != HearthRank(a.Kind) ? HearthRank(b.Kind).CompareTo(HearthRank(a.Kind)) : a.Id.CompareTo(b.Id));
			int left = programme.MaxHearths;
			foreach (RoomPlan room in wanting)
			{
				if (left <= 0) break;
				if (TryHearth(room)) left--;
			}
		}

		private static int HearthRank(RoomKind kind)
		{
			switch (kind)
			{
				case RoomKind.Taproom: return 5;
				case RoomKind.Living: return 4;
				case RoomKind.Kitchen: return 3;
				case RoomKind.Dining: return 2;
				case RoomKind.ShopFloor: return 1;
				default: return 0;
			}
		}

		private bool TryHearth(RoomPlan room)
		{
			var options = new List<(PlanEdge Edge, float Score)>();
			foreach (PlanCell cell in room.Cells)
			{
				if (!plan.IsFloor(room.Storey, cell)) continue;
				for (int i = 0; i < 4; i++)
				{
					var side = (Side)i;
					if (plan.Edge(room.Storey, cell, side) != EdgeKind.Wall) continue;
					PlanCell beyond = cell.Next(side);
					// The stack climbs outside: nothing may stand there on any storey.
					if (plan.WingAt(beyond.X, beyond.Z) != null) continue;
					WingPlan wing = plan.WingAt(cell.X, cell.Z);
					bool blocked = false;
					for (int s = room.Storey; s < plan.Ground + wing.Storeys; s++)
					{
						blocked |= plan.IsStair(s, cell) || plan.IsWell(s, cell);
					}
					if (blocked) continue;
					// Beside another wing the stack would stand in its eaves.
					Side along = StructureMath.Clockwise(side);
					if (plan.WingAt(beyond.X + StructureMath.Dx(along), beyond.Z + StructureMath.Dz(along)) != null) continue;
					if (plan.WingAt(beyond.X - StructureMath.Dx(along), beyond.Z - StructureMath.Dz(along)) != null) continue;

					bool gable = wing.RidgeAlongX ? side == Side.Left || side == Side.Right : side == Side.Front || side == Side.Back;
					float score = gable ? 3f : 0f;
					if (side == Side.Front) score -= 4f;
					// Opposite a doorway or beside one, a fire would stand in the way.
					for (int k = 0; k < 4; k++)
					{
						if (StructurePlan.IsPassage(plan.Edge(room.Storey, cell, (Side)k)) && plan.Edge(room.Storey, cell, (Side)k) != EdgeKind.None) score -= 1.5f;
					}
					float middle = gable
						? Math.Abs((wing.RidgeAlongX ? cell.Z + 0.5f - wing.Z - wing.Depth * 0.5f : cell.X + 0.5f - wing.X - wing.Width * 0.5f))
						: 0f;
					score -= middle * 0.4f;
					bool taken = false;
					foreach (PlanEdge other in plan.Chimneys)
					{
						taken |= other.Cell.Equals(cell);
					}
					if (!taken) options.Add((new PlanEdge(room.Storey, cell, side), score + random.Value()));
				}
			}
			if (options.Count == 0) return false;
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			PlanEdge edge = options[0].Edge;
			room.Hearth = edge;
			plan.Chimneys.Add(edge);
			// The room above warms itself at the same stack when it is lived in.
			RoomPlan above = plan.RoomAt(edge.Storey + 1, edge.Cell);
			if (above != null && (above.Kind == RoomKind.MasterBedroom || above.Kind == RoomKind.Living) && above.Hearth == null)
			{
				above.Hearth = new PlanEdge(edge.Storey + 1, edge.Cell, edge.Side);
			}
			return true;
		}

		private bool IsChimneyWall(int storey, PlanCell cell, Side side)
		{
			foreach (PlanEdge edge in plan.Chimneys)
			{
				if (edge.Cell.Equals(cell) && edge.Side == side && storey >= edge.Storey) return true;
			}
			return false;
		}

		// ── Porch, back door, balcony ──

		private void Extras()
		{
			int g = plan.Ground;
			if (programme.WideDoor || programme.Bell || spec.Purpose == StructurePurpose.Tower)
			{
				plan.EntryForm = EntryForm.Steps;
			}
			else
			{
				EntryForm form = spec.Entry;
				if (form == EntryForm.Any)
				{
					switch (spec.Purpose)
					{
						case StructurePurpose.Shop: form = EntryForm.Steps; break;
						case StructurePurpose.Cottage: form = random.Pick(EntryForm.Porch, EntryForm.Porch, EntryForm.Canopy, EntryForm.Veranda); break;
						case StructurePurpose.Longhouse: form = EntryForm.Porch; break;
						default: form = random.Pick(EntryForm.Porch, EntryForm.Canopy, EntryForm.Porch, EntryForm.Veranda); break;
					}
				}
				// The platform is the veranda.
				if (spec.Platform && (form == EntryForm.Porch || form == EntryForm.Veranda)) form = EntryForm.Canopy;
				plan.EntryForm = form;
				if (form == EntryForm.Veranda)
				{
					int z = plan.Entry.Cell.Z;
					plan.VerandaFrom = plan.VerandaTo = plan.Entry.Cell.X;
					while (VerandaFits(plan.VerandaFrom - 1, z)) plan.VerandaFrom--;
					while (VerandaFits(plan.VerandaTo + 1, z)) plan.VerandaTo++;
					if (plan.VerandaFrom == plan.VerandaTo) plan.EntryForm = EntryForm.Porch;
				}
			}

			// A back door out of the kitchen or the store, on the yard side.
			if (spec.Purpose == StructurePurpose.House || spec.Purpose == StructurePurpose.Manor || spec.Purpose == StructurePurpose.Inn || spec.Purpose == StructurePurpose.Shop)
			{
				foreach (RoomPlan room in plan.Rooms)
				{
					if (room.Storey != g || plan.BackDoor != null) continue;
					if (room.Kind != RoomKind.Kitchen && room.Kind != RoomKind.Storage && room.Kind != RoomKind.Workshop) continue;
					foreach (PlanCell cell in room.Cells)
					{
						if (!plan.IsFloor(g, cell) || plan.Edge(g, cell, Side.Back) != EdgeKind.Wall || IsChimneyWall(g, cell, Side.Back)) continue;
						if (room.Hearth != null && room.Hearth.Value.Cell.Equals(cell)) continue;
						if (plan.WingAt(cell.X, cell.Z - 1) != null) continue;
						plan.BackDoor = new PlanEdge(g, cell, Side.Back);
						plan.SetEdge(plan.BackDoor.Value, EdgeKind.Door);
						break;
					}
				}
			}

			if (spec.Roof == RoofForm.Flat && !programme.Tall) RoofAccess();
			if (spec.Balcony && !programme.Tall && plan.Storeys.Count > g + 1 && spec.Purpose != StructurePurpose.Tower && random.Chance(spec.Purpose == StructurePurpose.Shop ? 0.5f : 0.7f))
			{
				Balcony();
			}
		}

		/// <summary>A way up to a flat roof: a door onto the lower wing's, or a stair outside where there is one floor.</summary>
		private void RoofAccess()
		{
			var doors = new List<(PlanEdge Edge, float Score)>();
			foreach (RoomPlan room in plan.Rooms)
			{
				if (room.Storey <= plan.Ground || room.Kind == RoomKind.Void) continue;
				foreach (PlanCell cell in room.Cells)
				{
					if (!plan.IsFloor(room.Storey, cell)) continue;
					for (int i = 0; i < 4; i++)
					{
						var side = (Side)i;
						if (plan.Edge(room.Storey, cell, side) != EdgeKind.Wall || IsChimneyWall(room.Storey, cell, side)) continue;
						PlanCell beyond = cell.Next(side);
						WingPlan lower = plan.WingAt(beyond.X, beyond.Z);
						if (lower == null || plan.Ground + lower.Storeys != room.Storey) continue;
						doors.Add((new PlanEdge(room.Storey, cell, side), random.Value() + (room.Kind == RoomKind.Landing ? 3f : room.Kind == RoomKind.Living ? 1f : 0f)));
					}
				}
			}
			if (doors.Count > 0)
			{
				doors.Sort((a, b) => b.Score.CompareTo(a.Score));
				plan.RoofDoor = doors[0].Edge;
				plan.SetEdge(plan.RoofDoor.Value, EdgeKind.BalconyDoor);
				return;
			}
			WingPlan main = plan.Wings[0];
			if (main.Storeys != 1 || programme.Bell) return;
			var stairs = new List<(RoofStairPlan Stair, float Score)>();
			foreach (Side side in new[] { Side.Right, Side.Left, Side.Back })
			{
				for (int turn = 0; turn < 2; turn++)
				{
					Side up = turn == 0 ? StructureMath.Clockwise(side) : StructureMath.Opposite(StructureMath.Clockwise(side));
					bool alongX = side == Side.Back;
					int length = alongX ? main.Width : main.Depth;
					if (length < 3) continue;
					// It ends in the corner of the wing it climbs towards.
					int x = side == Side.Right ? main.X + main.Width - 1 : side == Side.Left ? main.X : up == Side.Right ? main.X + main.Width - 1 : main.X;
					int z = side == Side.Back ? main.Z : up == Side.Front ? main.Z + main.Depth - 1 : main.Z;
					var stair = new RoofStairPlan { Top = new PlanCell(x, z), Side = side, Up = up };
					bool clear = true;
					for (int i = -1; i < 4 && clear; i++)
					{
						PlanCell cell = stair.Top.Next(StructureMath.Opposite(up), i), beyond = cell.Next(side);
						clear &= plan.WingAt(beyond.X, beyond.Z) == null;
						if (i >= 0 && i < 3) clear &= plan.Edge(plan.Ground, cell, side) == EdgeKind.Wall;
						if (i >= 0 && plan.Inside(plan.Ground, cell)) clear &= !IsChimneyWall(plan.Ground, cell, side) && plan.Edge(plan.Ground, cell, side) != EdgeKind.Door;
					}
					// Who comes from the street finds its foot in front of them.
					if (clear) stairs.Add((stair, random.Value() + (up == Side.Back ? 2f : 0f) + (side == Side.Back ? -1f : 0f)));
				}
			}
			if (stairs.Count == 0) return;
			stairs.Sort((a, b) => b.Score.CompareTo(a.Score));
			plan.RoofStair = stairs[0].Stair;
		}

		private bool VerandaFits(int x, int z)
		{
			var cell = new PlanCell(x, z);
			return plan.Inside(plan.Ground, cell) && plan.WingAt(x, z + 1) == null && plan.WingAt(x, z) == plan.WingAt(plan.Entry.Cell.X, z);
		}

		private void Balcony()
		{
			int s = plan.Ground + 1;
			var options = new List<(PlanEdge Edge, float Score)>();
			foreach (RoomPlan room in plan.Rooms)
			{
				if (room.Storey != s || (room.Kind != RoomKind.MasterBedroom && room.Kind != RoomKind.Living && room.Kind != RoomKind.Landing && room.Kind != RoomKind.Bedroom)) continue;
				foreach (PlanCell cell in room.Cells)
				{
					if (!plan.IsFloor(s, cell)) continue;
					for (int i = 0; i < 4; i++)
					{
						var side = (Side)i;
						if (plan.Edge(s, cell, side) != EdgeKind.Wall || IsChimneyWall(s, cell, side)) continue;
						PlanCell beyond = cell.Next(side);
						if (plan.WingAt(beyond.X, beyond.Z) != null) continue;
						Side along = StructureMath.Clockwise(side);
						if (plan.WingAt(beyond.X + StructureMath.Dx(along), beyond.Z + StructureMath.Dz(along)) != null) continue;
						if (plan.WingAt(beyond.X - StructureMath.Dx(along), beyond.Z - StructureMath.Dz(along)) != null) continue;
						bool overEntry = side == Side.Front && cell.X == plan.Entry.Cell.X;
						bool overRoof = side == Side.Front && ((plan.EntryForm == EntryForm.Veranda && cell.X >= plan.VerandaFrom && cell.X <= plan.VerandaTo)
							|| ((plan.EntryForm == EntryForm.Porch || plan.EntryForm == EntryForm.Canopy) && Math.Abs(cell.X - plan.Entry.Cell.X) <= 0));
						if (overRoof) continue;
						float score = side == Side.Front ? 2f : side == Side.Back ? 0.5f : 0f;
						if (overEntry) score += 1.5f;
						if (room.Kind == RoomKind.MasterBedroom || room.Kind == RoomKind.Living) score += 1f;
						options.Add((new PlanEdge(s, cell, side), score + random.Value()));
					}
				}
			}
			if (options.Count == 0) return;
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			plan.Balcony = options[0].Edge;
			plan.SetEdge(plan.Balcony.Value, EdgeKind.BalconyDoor);
		}

		// ── Windows ──

		private void Windows()
		{
			for (int s = plan.Ground; s < plan.Storeys.Count; s++)
			{
				for (int i = 0; i < 4; i++)
				{
					var side = (Side)i;
					foreach (WingPlan wing in plan.Wings)
					{
						if (s - plan.Ground < wing.Storeys) WindowsOf(s, wing, side);
					}
				}
			}
			// Every room somebody lives in gets daylight, whatever the pattern left out.
			foreach (RoomPlan room in plan.Rooms)
			{
				if (!WantsWindow(room.Kind) || room.Storey < plan.Ground) continue;
				bool lit = false;
				PlanEdge? spare = null;
				foreach (PlanCell cell in room.Cells)
				{
					for (int i = 0; i < 4; i++)
					{
						EdgeKind kind = plan.Edge(room.Storey, cell, (Side)i);
						if (kind >= EdgeKind.Window && kind <= EdgeKind.BalconyDoor && kind != EdgeKind.Door) lit = true;
						if (kind == EdgeKind.Wall && TakesWindow(room.Storey, cell, (Side)i)) spare = spare ?? new PlanEdge(room.Storey, cell, (Side)i);
					}
				}
				if (!lit && spare != null) plan.SetEdge(spare.Value, EdgeKind.Window);
			}
		}

		private bool TakesWindow(int storey, PlanCell cell, Side side)
		{
			if (plan.Edge(storey, cell, side) != EdgeKind.Wall || IsChimneyWall(storey, cell, side)) return false;
			if (storey == plan.Ground && plan.RoofStair != null && plan.RoofStair.Covers(cell, side)) return false;
			// Stairs climb past the glass, so no window beside them.
			if (plan.IsStair(storey, cell) || plan.IsWell(storey, cell)) return false;
			// The roof of a lower wing leans against this wall, unless its ridge is well below.
			PlanCell beyond = cell.Next(side);
			WingPlan lower = plan.WingAt(beyond.X, beyond.Z);
			return lower == null || storey - plan.Ground > lower.Storeys || lower.Roof == RoofForm.Flat && storey - plan.Ground == lower.Storeys;
		}

		private void WindowsOf(int storey, WingPlan wing, Side side)
		{
			var run = new List<PlanCell>();
			bool alongX = side == Side.Front || side == Side.Back;
			int count = alongX ? wing.Width : wing.Depth;
			for (int i = 0; i < count; i++)
			{
				run.Add(alongX
					? new PlanCell(wing.X + i, side == Side.Front ? wing.Z + wing.Depth - 1 : wing.Z)
					: new PlanCell(side == Side.Right ? wing.X + wing.Width - 1 : wing.X, wing.Z + i));
			}
			bool front = side == Side.Front;
			float density = Math.Max(0f, Math.Min(1f, spec.Windows)) * (front ? 1.25f : side == Side.Back ? 0.85f : 0.75f);
			int step = density > 0.7f ? 1 : density > 0.35f ? 2 : 3;
			if (density <= 0.02f) return;
			for (int i = 0; i < count; i++)
			{
				PlanCell cell = run[i];
				RoomPlan room = plan.RoomAt(storey, cell);
				if (room == null || !TakesWindow(storey, cell, side)) continue;
				int fromEnd = Math.Min(i, count - 1 - i);
				bool take;
				if (step == 1) take = true;
				else if (count % 2 == 1) take = fromEnd % step == (count / 2 % step);
				else take = count == 2 || fromEnd % step == (step == 2 ? 0 : 1);
				EdgeKind kind = EdgeKind.Window;
				switch (room.Kind)
				{
					case RoomKind.Pantry:
					case RoomKind.Storage: take &= front || (i & 1) == 0; break;
					case RoomKind.ShopFloor: if (front) { take = true; kind = EdgeKind.ShopWindow; } break;
					case RoomKind.Taproom: if (front) take = true; break;
					case RoomKind.GuardRoom:
					case RoomKind.Barn: kind = EdgeKind.Slit; take = room.Kind == RoomKind.Barn ? fromEnd % 2 == 1 : count % 2 == 0 || i == count / 2; break;
					case RoomKind.Lookout: kind = EdgeKind.Lookout; take = true; break;
					case RoomKind.Nave: kind = EdgeKind.TallWindow; take = side == Side.Left || side == Side.Right || (front && fromEnd == 0); break;
					case RoomKind.Porch: take = false; break;
					case RoomKind.Void:
						kind = EdgeKind.Lookout;
						take = storey - plan.Ground == wing.Storeys - 1;
						break;
				}
				if (spec.Purpose == StructurePurpose.Tower && room.Kind == RoomKind.Bedroom)
				{
					kind = EdgeKind.Slit;
					take = i == count / 2 || i == (count - 1) / 2;
				}
				if (take) plan.SetEdge(new PlanEdge(storey, cell, side), kind);
			}
		}
	}
}
