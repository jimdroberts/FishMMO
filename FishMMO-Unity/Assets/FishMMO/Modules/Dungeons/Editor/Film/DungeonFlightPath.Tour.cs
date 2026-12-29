#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The way through a whole dungeon of great areas: in by the high gate of the first, down through it past its bridges, out by
	// the gate that leads on, along the passage to the next, and so to the boss.
	public static partial class DungeonFlightPath
	{
		/// <summary>A room that is flown through rather than walked, and where one comes in and goes on.</summary>
		public sealed class TourHall
		{
			public DungeonSpace Space;
			/// <summary>The great area it is or the look it has, or null for the boss's room.</summary>
			public AreaDesign Design;
			public Cell In, Out;
			/// <summary>The cells one walks from the hall before, or from just outside the first; its last is <see cref="In"/>.</summary>
			public readonly List<Cell> Before = new List<Cell>();
		}

		/// <summary>The most cells of the way before the first gate that are shown.</summary>
		private const int Approach = 7;

		/// <summary>How fast it goes where there is a ceiling close overhead, metres a second.</summary>
		private const float PassageSpeed = 9f;

		/// <summary>The halls of a dungeon in the order one comes to them, the boss's last, and the ways between.</summary>
		public static List<TourHall> Halls(DungeonPlan plan)
		{
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = -1, OneWaysOpen = true };
			var halls = new List<TourHall>();
			var left = plan.Spaces.FindAll(space => AreaDesign.OfPreset(space.Preset) != null);
			DungeonSpace boss = plan.Spaces[plan.BossSpace];
			var from = new List<Cell> { walk.StandIn(plan.Spaces[plan.StartSpace]) };
			// Without great areas, the chambers of the way to the boss that have looks of their own, one after another.
			bool chambers = left.Count == 0;
			if (chambers)
			{
				left = plan.Spaces.FindAll(space => space.MainIndex >= 0 && space != boss && DungeonAddOn.Look(plan, space) != null);
				left.Sort((a, b) => a.MainIndex.CompareTo(b.MainIndex));
			}
			TourHall last = null;
			while (left.Count > 0 || last?.Space != boss)
			{
				var to = new HashSet<int>();
				left.ForEach(space => to.Add(space.Id));
				if (chambers && left.Count > 1)
				{
					to = new HashSet<int> { left[0].Id };
				}
				if (left.Count == 0)
				{
					to.Add(boss.Id);
				}
				List<Cell> way = last == null ? Shortest(plan, walk, means, from, -1, to) : Onward(plan, walk, means, last, to);
				if (way == null)
				{
					break;
				}
				DungeonSpace space = plan.Spaces[plan[way[way.Count - 1]].Space];
				if (last == null)
				{
					way.RemoveRange(0, Mathf.Max(0, way.Count - 1 - Approach));
				}
				else
				{
					last.Out = way[0];
				}
				var hall = new TourHall { Space = space, Design = AreaDesign.OfPreset(space.Preset) ?? (space != boss ? DungeonAddOn.Look(plan, space) : null), In = way[way.Count - 1], Out = way[way.Count - 1] };
				hall.Before.AddRange(way);
				halls.Add(hall);
				left.Remove(space);
				last = hall;
			}
			return halls;
		}

		/// <summary>The way on from a hall: by the gate furthest down from where one came in, unless that is a long way round.</summary>
		private static List<Cell> Onward(DungeonPlan plan, DungeonWalk walk, in DungeonWalk.Means means, TourHall hall, HashSet<int> to)
		{
			var next = new List<Cell>();
			List<Cell> best = null;
			int least = int.MaxValue;
			foreach (Cell cell in hall.Space.Floors)
			{
				walk.Next(cell, means, next);
				foreach (Cell outside in next.ToArray())
				{
					if (plan[outside].Space == hall.Space.Id || plan[outside].Space < 0)
					{
						continue;
					}
					List<Cell> way = to.Contains(plan[outside].Space) ? new List<Cell> { outside } : Shortest(plan, walk, means, new List<Cell> { outside }, hall.Space.Id, to);
					if (way == null)
					{
						continue;
					}
					int cost = way.Count - 3 * Mathf.Min(16, hall.In.Y - cell.Y) + (way.Count > 45 ? 60 : 0) + (cell == hall.In ? 40 : 0);
					if (cost < least)
					{
						least = cost;
						best = way;
						best.Insert(0, cell);
					}
				}
			}
			return best;
		}

		/// <summary>The shortest walk from any of some cells into any of some spaces, never through one of them; null when there is none.</summary>
		private static List<Cell> Shortest(DungeonPlan plan, DungeonWalk walk, in DungeonWalk.Means means, List<Cell> from, int never, HashSet<int> to)
		{
			var came = new Dictionary<Cell, Cell>();
			var queue = new Queue<Cell>();
			var next = new List<Cell>();
			foreach (Cell cell in from)
			{
				came[cell] = cell;
				queue.Enqueue(cell);
			}
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				if (to.Contains(plan[c].Space))
				{
					var way = new List<Cell> { c };
					while (came[c] != c)
					{
						way.Add(c = came[c]);
					}
					way.Reverse();
					return way;
				}
				walk.Next(c, means, next);
				foreach (Cell n in next)
				{
					if (plan[n].Space != never && !came.ContainsKey(n))
					{
						came[n] = c;
						queue.Enqueue(n);
					}
				}
			}
			return null;
		}

		/// <summary>The flight through all of a building that stands whole, colliders and all; null where there is nothing to fly through.</summary>
		public static CinematicWay Tour(DungeonBuilding building, DungeonPlan plan, DungeonFlightWish wish, out List<Vector3> line)
		{
			line = null;
			float scale = building.transform.lossyScale.y;
			PhysicsScene physics = building.gameObject.scene.GetPhysicsScene();
			List<TourHall> halls = Halls(plan);
			if (!halls.Exists(hall => hall.Design != null))
			{
				return null;
			}
			// The passages first, with nothing solid but what stops who walks.
			var walked = new List<List<Vector3>>();
			var turnings = halls.ConvertAll(hall => Turnings(plan, hall));
			var mazes = new List<List<Vector3>>();
			List<Collider> off = PassDoors(building);
			GameObject seen = null;
			try
			{
				Physics.SyncTransforms();
				foreach (TourHall hall in halls)
				{
					walked.Add(OnFoot(hall.Before));
				}
				foreach (List<Cell> cells in turnings)
				{
					mazes.Add(cells != null ? OnFoot(cells) : null);
				}
				List<Vector3> OnFoot(List<Cell> cells)
				{
					var points = new List<Vector3>();
					foreach (Cell c in DungeonFooting.WithFlights(plan, cells))
					{
						points.Add(building.transform.TransformPoint(DungeonFooting.Standing(plan, c)) + Vector3.up * (Eye * scale));
					}
					return points.Count < 2 ? points : KeepOff(physics, Fine(Shorter(physics, points, scale)), scale);
				}
				seen = SeenAsSolid(building);
				Physics.SyncTransforms();
				var all = new List<Vector3>();
				var speeds = new List<Vector3>();
				var shines = new List<(float low, float high)>();
				var narrow = new List<bool>();
				var marks = new List<Standing>();
				Standing stands = default;
				void Add(List<Vector3> part, float speed, (float low, float high) shine, bool passage, bool corners = false)
				{
					if (part.Count == 0)
					{
						return;
					}
					if (all.Count > 0)
					{
						foreach (Vector3 point in Fine(new List<Vector3> { all[all.Count - 1], part[0] }))
						{
							all.Add(point);
							speeds.Add(new Vector3(speed, corners ? 1f : 0f, 0f));
							shines.Add(shine);
							narrow.Add(passage);
							marks.Add(passage ? default : stands);
						}
					}
					foreach (Vector3 point in part)
					{
						all.Add(point);
						speeds.Add(new Vector3(speed, corners ? 1f : 0f, 0f));
						shines.Add(shine);
						narrow.Add(passage);
						marks.Add(passage ? default : stands);
					}
				}
				Vector3 seat = Vector3.zero;
				for (int i = 0; i < halls.Count; i++)
				{
					TourHall hall = halls[i];
					Add(walked[i], PassageSpeed * scale, (float.NaN, float.NaN), true);
					AreaSurface area = hall.Design != null && !hall.Design.IsRoom ? AreaSurface.Of(plan).Find(each => each.Space == hall.Space) : null;
					bool last = i == halls.Count - 1;
					stands = Stands(building, plan, hall.Space, scale);
					var room = area != null ? new OpenRoomMap(building, plan, area, physics, scale) { Wide = area.Design.Monument != MonumentKind.None } : new OpenRoomMap(building, plan, hall.Space, physics, scale);
					if (hall.Space.Id == plan.BossSpace)
					{
						// With what stands behind it, where something does.
						AreaSurface look = AreaSurface.Furnished(plan).Find(each => each.Space == hall.Space);
						AreaWorks works = look != null ? AreaWorks.Of(look) : null;
						seat = building.transform.TransformPoint(works?.LandmarkAt is Vector3 mark ? mark + Vector3.up * Mathf.Min(6f, works.LandmarkHigh * 0.35f) : plan.Stand(BossCell(plan, hall.Space)) + Vector3.up * 2f);
					}
					List<Vector3> through = Flown(plan, room, physics, hall, turnings[i] != null ? turnings[i][0] : hall.Out, area != null ? wish.Turns : 0.55f, last, scale);
					if (through != null)
					{
						// The wider it is, the quicker: what is far off passes slowly.
						float wide = Mathf.Clamp(Mathf.Min(hall.Space.SizeX, hall.Space.SizeZ) / 30f, 0.6f, 1.3f);
						Add(through, wish.OpenSpeed * wide * scale, Below(building, area, scale), false);
					}
					if (mazes[i] != null)
					{
						// Nothing that is drawn there either: walls let one by where chains and beams do not.
						Add(KeepOff(physics, mazes[i], scale), (hall.Design.Monument != MonumentKind.None ? PassageSpeed : MazeSpeed) * scale, (float.NaN, float.NaN), true, true);
					}
				}
				if (all.Count < 100)
				{
					return null;
				}
				line = Joined(physics, all, scale);
				List<Vector3> views = Views(physics, line, scale, i => shines[i], i => narrow[i], i => marks[i]);
				int sight = Mathf.RoundToInt(MazeSight * scale / Gap);
				for (int i = 0; i < line.Count; i++)
				{
					Vector3 on = line[Mathf.Min(line.Count - 1, i + sight)] - line[i];
					on.y = Mathf.Clamp(on.y, -0.15f * sight * Gap, 0.15f * sight * Gap);
					views[i] = speeds[i].y > 0f && on.sqrMagnitude > 1f ? on.normalized : views[i];
				}
				speeds = new List<Vector3>(CinematicWay.Smooth(speeds, 3f * scale / Gap));
				if (seat != Vector3.zero)
				{
					// The last it looks at is where the boss waits.
					int from = Mathf.Max(0, line.Count - Mathf.RoundToInt(26f * scale / Gap));
					var seats = new List<Vector3>();
					for (int i = from; i < line.Count; i++)
					{
						Vector3 way = seat - line[i];
						// What hangs over him is not looked up at from right below.
						float flat = new Vector2(way.x, way.z).magnitude;
						way.y = Mathf.Clamp(way.y, -0.5f * flat, 0.3f * flat);
						seats.Add(way.sqrMagnitude > 4f ? way.normalized : seats.Count > 0 ? seats[seats.Count - 1] : views[i]);
					}
					CinematicWay.Over(views, from, seats, i => Mathf.SmoothStep(0f, 1f, i / (float)seats.Count * 1.6f));
				}
				return CinematicWay.Glide(line, views, wish.OpenSpeed * 1.3f * scale, OpenView * scale, wish.Longest, speeds);
			}
			finally
			{
				off.ForEach(leaf => leaf.enabled = true);
				if (seen != null)
				{
					UnityEngine.Object.DestroyImmediate(seen);
				}
			}
		}

		/// <summary>Where the boss waits: on the mark for it, or in the middle of the room.</summary>
		private static Cell BossCell(DungeonPlan plan, DungeonSpace space)
		{
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (mark.Space == space.Id && mark.Kind == RoomMarkKind.Boss)
				{
					return mark.Cell;
				}
			}
			Vector3 middle = space.CentreCells;
			Cell best = space.Floors[0];
			float least = float.MaxValue;
			foreach (Cell cell in space.Floors)
			{
				float far = new Vector2(cell.X + 0.5f - middle.x, cell.Z + 0.5f - middle.z).sqrMagnitude;
				if (far < least)
				{
					least = far;
					best = cell;
				}
			}
			return best;
		}

		/// <summary>Through one hall: from its way in, round and down, to a place in it.</summary>
		private static List<Vector3> Flown(DungeonPlan plan, OpenRoomMap room, PhysicsScene physics, TourHall hall, Cell away, float turns, bool ends, float scale)
		{
			List<int> stops = room.Between(hall.In, hall.Before.Count > 1 ? hall.Before[hall.Before.Count - 2] : hall.In, away, turns, ends);
			int heart = hall.Design?.Walk == AreaWalk.Labyrinth ? room.Over(Heart(plan, hall.Space)) : -1;
			if (heart >= 0 && stops.Count > 1)
			{
				stops.Insert(stops.Count - 1, heart);
			}
			var cells = new List<Vector3>();
			for (int i = 0; i + 1 < stops.Count; i++)
			{
				List<int> way = room.Way(stops[i], stops[i + 1]);
				for (int k = cells.Count == 0 ? 0 : 1; way != null && k < way.Count; k++)
				{
					cells.Add(room.World(way[k]));
				}
			}
			if (cells.Count < 3)
			{
				return null;
			}
			List<Vector3> fine = Fine(cells), line = null;
			for (int attempt = 0; attempt < 4; attempt++)
			{
				line = Round(physics, room, fine, scale, OpenRound / (1 << attempt));
				if (Hits(physics, line).Count == 0)
				{
					break;
				}
			}
			return line;
		}

		/// <summary>The parts as one curve. Where rounding a joint off would cut through a wall, it stays as it was there.</summary>
		private static List<Vector3> Joined(PhysicsScene physics, List<Vector3> parts, float scale)
		{
			var line = new List<Vector3>(CinematicWay.Smooth(parts, 2.6f * scale / Gap));
			for (int pass = 0; pass < 4; pass++)
			{
				List<int> hits = Hits(physics, line);
				if (hits.Count == 0)
				{
					break;
				}
				List<Vector3> sharper = new List<Vector3>(CinematicWay.Smooth(parts, (pass == 0 ? 1.3f : pass == 1 ? 0.6f : 0.25f) * scale / Gap));
				var share = new Vector3[line.Count];
				int reach = Mathf.RoundToInt(5f * scale / Gap);
				foreach (int hit in hits)
				{
					for (int k = Mathf.Max(0, hit - reach); k <= Mathf.Min(line.Count - 1, hit + reach); k++)
					{
						share[k].x = Mathf.Max(share[k].x, Mathf.SmoothStep(0f, 1f, 2f - 2f * Mathf.Abs(k - hit) / reach));
					}
				}
				for (int i = 0; i < line.Count; i++)
				{
					line[i] = Vector3.Lerp(line[i], sharper[i], share[i].x);
				}
			}
			return line;
		}

		/// <summary>Where a line goes through something solid, by its points.</summary>
		private static List<int> Hits(PhysicsScene physics, List<Vector3> line)
		{
			const int Step = 3;
			var hits = new List<int>();
			bool before = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				for (int i = 0; i + Step < line.Count; i += Step)
				{
					Vector3 way = line[i + Step] - line[i];
					if (way.sqrMagnitude > 1e-6f && physics.Raycast(line[i], way, way.magnitude, ~0, QueryTriggerInteraction.Ignore))
					{
						hits.Add(i);
					}
				}
			}
			finally
			{
				Physics.queriesHitBackfaces = before;
			}
			return hits;
		}
	}
}
#endif
