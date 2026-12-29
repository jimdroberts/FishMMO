#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The way through a dungeon with a great area: nobody's walk, but a glide from its highest gate out over the drop, round
	// and round it from the top to the floor, between its bridges and isles.
	public static partial class DungeonFlightPath
	{
		/// <summary>How far from anything solid a cell's middle has to be, and how far the line is kept from it, metres.</summary>
		private const float OpenRoom = 1.9f, OpenClearance = 1.5f;

		/// <summary>Metres the line and the view are evened out over.</summary>
		private const float OpenRound = 6.5f, OpenView = 11f;

		/// <summary>Whether a dungeon has a great area to glide through.</summary>
		public static bool HasOpen(DungeonPlan plan) => plan.Spaces.Exists(space => AreaDesign.OfPreset(space.Preset) != null || DungeonAddOn.Look(plan, space) != null);

		/// <summary>The glide through the greatest area of a building that stands whole, colliders and all; null where there is no room for one.</summary>
		public static CinematicWay Open(DungeonBuilding building, DungeonPlan plan, DungeonFlightWish wish, out List<Vector3> line)
		{
			AreaSurface area = null;
			foreach (AreaSurface each in AreaSurface.Of(plan))
			{
				area = area == null || each.Space.Floors.Count > area.Space.Floors.Count ? each : area;
			}
			line = null;
			if (area == null)
			{
				return null;
			}
			GameObject seen = SeenAsSolid(building);
			try
			{
				line = Glided(building, plan, area, wish, out CinematicWay way);
				return way;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(seen);
			}
		}

		/// <summary>Colliders for everything that is drawn: roots, chains and banners stop nobody who walks, but no camera should go through them.</summary>
		private static GameObject SeenAsSolid(DungeonBuilding building)
		{
			var host = new GameObject("Flight Solids") { hideFlags = HideFlags.HideAndDontSave };
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, building.gameObject.scene);
			var leaves = new HashSet<Transform>();
			foreach (GameObject root in building.gameObject.scene.GetRootGameObjects())
			{
				foreach (SwitchTargetMover mover in root.GetComponentsInChildren<SwitchTargetMover>())
				{
					leaves.UnionWith(mover.Moved.GetComponentsInChildren<Transform>());
				}
			}
			foreach (MeshRenderer drawn in building.GetComponentsInChildren<MeshRenderer>())
			{
				if (leaves.Contains(drawn.transform))
				{
					// Doors open before it.
					continue;
				}
				Mesh mesh = drawn.enabled && drawn.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
				if (mesh == null || !mesh.isReadable || Array.Exists(drawn.sharedMaterials, m => m == null || m.renderQueue >= 2500 || !m.shader.name.Contains("Lit")))
				{
					continue;
				}
				var one = new GameObject("Seen") { hideFlags = HideFlags.HideAndDontSave };
				one.transform.SetParent(host.transform, false);
				one.transform.SetPositionAndRotation(drawn.transform.position, drawn.transform.rotation);
				one.transform.localScale = drawn.transform.lossyScale;
				MeshCollider solid = one.AddComponent<MeshCollider>();
				solid.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
				solid.sharedMesh = mesh;
			}
			return host;
		}

		private static List<Vector3> Glided(DungeonBuilding building, DungeonPlan plan, AreaSurface area, DungeonFlightWish wish, out CinematicWay glide)
		{
			glide = null;
			float scale = building.transform.lossyScale.y;
			PhysicsScene physics = building.gameObject.scene.GetPhysicsScene();
			Physics.SyncTransforms();
			var room = new OpenRoomMap(building, plan, area, physics, scale);
			List<int> stops = room.Stops(wish.Turns);
			if (stops.Count < 3)
			{
				return null;
			}
			var cells = new List<Vector3>();
			for (int i = 0; i + 1 < stops.Count; i++)
			{
				List<int> way = room.Way(stops[i], stops[i + 1]);
				if (way == null)
				{
					continue;
				}
				for (int k = cells.Count == 0 ? 0 : 1; k < way.Count; k++)
				{
					cells.Add(room.World(way[k]));
				}
			}
			if (cells.Count < 4)
			{
				return null;
			}
			List<Vector3> fine = Fine(cells), line = null;
			for (int attempt = 0; attempt < 4; attempt++)
			{
				// A long curve can cut through the edge of a floor it should have gone round: then a tighter one.
				line = Through(physics, Round(physics, room, fine, scale, OpenRound / (1 << attempt)), out bool clear);
				if (clear)
				{
					break;
				}
			}
			(float, float) shines = Below(building, area, scale);
			Standing stands = Stands(building, plan, area.Space, scale);
			glide = CinematicWay.Glide(line, Views(physics, line, scale, _ => shines, _ => false, _ => stands), wish.OpenSpeed * scale, OpenView * scale, wish.Longest);
			return line;
		}

		/// <summary>Between which heights in the world lies what is worth looking at in the depth of an area: what shines there, or the walls of its labyrinth; else not numbers.</summary>
		private static (float low, float high) Below(DungeonBuilding building, AreaSurface area, float scale)
		{
			if (area != null && area.Design.Walk == AreaWalk.Labyrinth)
			{
				float floor = building.transform.TransformPoint(Vector3.up * (Storey(area.Space) * DungeonPlan.StoreyHeight)).y;
				return (building.transform.TransformPoint(Vector3.up * area.Height).y, floor + DungeonPlan.StoreyHeight * 5.2f * scale);
			}
			if (area == null || !area.Design.BelowShines)
			{
				return (float.NaN, float.NaN);
			}
			float at = building.transform.TransformPoint(Vector3.up * area.Height).y;
			return (at - 0.75f * scale, at + 0.75f * scale);
		}

		/// <summary>What stands in the middle of a hall, in the world.</summary>
		private struct Standing
		{
			public Vector3 At;
			public float High, Wide;
		}

		/// <summary>The foot of what stands in the middle of a hall, in the world, about how high that is and how far it reaches; nothing where nothing does.</summary>
		private static Standing Stands(DungeonBuilding building, DungeonPlan plan, DungeonSpace space, float scale)
		{
			AreaSurface look = AreaSurface.Furnished(plan).Find(each => each.Space == space);
			AreaWorks works = look != null ? AreaWorks.Of(look) : null;
			if (!(works?.LandmarkAt is Vector3 at))
			{
				return default;
			}
			at = building.transform.TransformPoint(at);
			return new Standing { At = at, High = Mathf.Min(works.LandmarkHigh, 75f) * scale, Wide = works.LandmarkWide * scale };
		}

		/// <summary>How many places of a line are nearer to something solid than so many metres, or inside it: for tests, and to say so.</summary>
		public static int Touches(DungeonBuilding building, IReadOnlyList<Vector3> line, float reach)
		{
			PhysicsScene physics = building.gameObject.scene.GetPhysicsScene();
			int touched = 0;
			for (int i = 0; i < line.Count; i += 5)
			{
				touched += physics.OverlapSphere(line[i], reach, near, ~0, QueryTriggerInteraction.Ignore) > 0 || Inside(physics, line[i], 40f) ? 1 : 0;
			}
			return touched;
		}

		/// <summary>Whether a place is inside rock: its skin is only solid from outside, so from within one sees its back before its face.</summary>
		private static bool Inside(PhysicsScene physics, Vector3 at, float reach)
		{
			bool before = Physics.queriesHitBackfaces;
			int within = 0;
			try
			{
				for (int i = 0; i < 6; i++)
				{
					Vector3 way = i < 4 ? Quaternion.Euler(8f, 37f + i * 90f, 0f) * Vector3.forward : i == 4 ? Vector3.up : Vector3.down;
					Physics.queriesHitBackfaces = true;
					bool any = physics.Raycast(at, way, out RaycastHit first, reach, ~0, QueryTriggerInteraction.Ignore);
					Physics.queriesHitBackfaces = false;
					bool face = physics.Raycast(at, way, out RaycastHit front, reach, ~0, QueryTriggerInteraction.Ignore);
					within += any && (!face || first.distance < front.distance - 0.02f) ? 1 : 0;
				}
			}
			finally
			{
				Physics.queriesHitBackfaces = before;
			}
			return within >= 3;
		}

		/// <summary>
		/// Which way to look from each place of a line: where one sees farthest and widest, rather ahead than back, and never so
		/// that it would have to swing from one side to the other. The best of all ways to do that together, not one place at a time.
		/// </summary>
		/// <param name="shining">By the line's points between which heights in the world lies what is worth looking at below, or not numbers: what shines there, or a labyrinth.</param>
		/// <param name="narrow">By the line's points whether the way leads through a passage there, where all there is to see lies ahead.</param>
		/// <param name="mark">By the line's points the foot of what stands in the middle there, and in W how high that may be; W 0 for nothing.</param>
		private static List<Vector3> Views(PhysicsScene physics, List<Vector3> line, float scale, Func<int, (float low, float high)> shining, Func<int, bool> narrow, Func<int, Standing> mark)
		{
			const int Yaws = 24, Pitches = 5, All = Yaws * Pitches;
			const float Apart = 4f, Far = 110f;
			int step = Mathf.Max(1, Mathf.RoundToInt(Apart * scale / Gap)), count = Mathf.Max(2, (line.Count - 1) / step + 1);
			var ways = new Vector3[All];
			for (int i = 0; i < All; i++)
			{
				ways[i] = Quaternion.Euler(new[] { 28f, 17f, 6f, -7f, 42f }[i / Yaws], i % Yaws * 360f / Yaws, 0f) * Vector3.forward;
			}
			var worth = new float[count, All];
			for (int k = 0; k < count; k++)
			{
				Vector3 at = line[Mathf.Min(line.Count - 1, k * step)], ahead = line[Mathf.Min(line.Count - 1, k * step + step * 3)] - line[Mathf.Max(0, Mathf.Min(line.Count - 1, k * step) - step)];
				ahead.y = 0f;
				(float low, float high) = shining(Mathf.Min(line.Count - 1, k * step));
				Standing stands = mark(Mathf.Min(line.Count - 1, k * step));
				Vector3 toward = new Vector3(stands.At.x, Mathf.Clamp(at.y - 4f * scale, stands.At.y + Mathf.Min(8f * scale, stands.High * 0.4f), stands.At.y + stands.High * 0.7f), stands.At.z) - at;
				bool seenThere = stands.High > 0f && toward.magnitude < (stands.Wide > 0f ? 260f : 130f) * scale && (!physics.Raycast(at, toward, out RaycastHit before, toward.magnitude, ~0, QueryTriggerInteraction.Ignore) || before.distance > toward.magnitude - 0.25f * stands.High - stands.Wide * 1.4f - 4f * scale);
				bool ends = k >= count - 8, within = narrow(Mathf.Min(line.Count - 1, k * step));
				for (int i = 0; i < All; i++)
				{
					Quaternion turn = Quaternion.LookRotation(ways[i]);
					float sum = 0f, nearest = Far, glow = 0f;
					for (int ray = 0; ray < 9; ray++)
					{
						Vector3 way = turn * (Quaternion.Euler((ray / 3 - 1) * 13f, (ray % 3 - 1) * 24f, 0f) * Vector3.forward);
						float seen = physics.Raycast(at, way, out RaycastHit hit, Far * scale, ~0, QueryTriggerInteraction.Ignore) ? hit.distance / scale : Far;
						glow += seen < Far && hit.point.y > low && hit.point.y < high ? 1f : 0f;
						nearest = Mathf.Min(nearest, seen * (ray == 4 ? 1f : 1.6f));
						sum += Mathf.Sqrt(seen) * (ray == 4 ? 2f : 1f);
					}
					float off = ahead.sqrMagnitude < 1e-4f ? 0f : Vector3.Angle(ahead, new Vector3(ways[i].x, 0f, ways[i].z));
					worth[k, i] = sum / 10f + (high - low > 3f * scale ? glow * 0.6f : Mathf.Min(glow, 5f) * 0.45f) - (i < Yaws ? 0.6f : 0f) - (i / Yaws == 4 ? glow > 5f && high - low > 3f * scale ? 1f : 4f : 0f) - Mathf.Max(0f, 14f - nearest) * 0.35f - (within ? Mathf.Max(0f, off - 12f) * 0.3f + (i / Yaws == 2 ? 0f : i / Yaws == 1 ? 1f : 3f) : ends ? 0f : Mathf.Max(0f, off - 35f) * 0.035f) + (seenThere ? (stands.Wide > 0f ? 9f : 4f) * Mathf.Clamp01(1.3f - Vector3.Angle(ways[i], toward) / 32f) : 0f);
				}
			}
			var from = new int[count, All];
			var best = new float[All];
			for (int i = 0; i < All; i++)
			{
				best[i] = worth[0, i];
			}
			for (int k = 1; k < count; k++)
			{
				var now = new float[All];
				for (int i = 0; i < All; i++)
				{
					now[i] = float.MinValue;
					for (int j = 0; j < All; j++)
					{
						float turned = Vector3.Angle(ways[i], ways[j]), all = best[j] - turned * 0.045f - (turned > 32f ? 60f : 0f);
						if (all > now[i])
						{
							now[i] = all;
							from[k, i] = j;
						}
					}
					now[i] += worth[k, i];
				}
				best = now;
			}
			int last = 0;
			for (int i = 1; i < All; i++)
			{
				last = best[i] > best[last] ? i : last;
			}
			var chosen = new Vector3[count];
			for (int k = count - 1; k >= 0; k--)
			{
				chosen[k] = ways[last];
				last = from[k, last];
			}
			var views = new List<Vector3>(line.Count);
			for (int i = 0; i < line.Count; i++)
			{
				float f = Mathf.Min(count - 1.001f, i / (float)step);
				views.Add(Vector3.Slerp(chosen[(int)f], chosen[(int)f + 1], f - (int)f));
			}
			return views;
		}

		/// <summary>
		/// A line without the piece at its beginning or its end that goes through something solid.
		/// </summary>
		/// <param name="clear">False when it goes through something in between as well.</param>
		private static List<Vector3> Through(PhysicsScene physics, List<Vector3> line, out bool clear)
		{
			const int Step = 3;
			int from = 0, to = line.Count - 1, after = Mathf.CeilToInt(2f / Gap);
			clear = true;
			bool before = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				for (int i = 0; i + Step < line.Count; i += Step)
				{
					Vector3 way = line[i + Step] - line[i];
					if (!physics.Raycast(line[i], way, way.magnitude, ~0, QueryTriggerInteraction.Ignore))
					{
						continue;
					}
					if (i < line.Count / 4)
					{
						from = i + Step + after;
					}
					else if (i > line.Count * 4 / 5)
					{
						to = Mathf.Min(to, i - after);
					}
					else
					{
						clear = false;
					}
				}
			}
			finally
			{
				Physics.queriesHitBackfaces = before;
			}
			return line.GetRange(from, to - from + 1);
		}

		/// <summary>One long curve out of the way from cell to cell, kept off whatever it comes too near.</summary>
		private static List<Vector3> Round(PhysicsScene physics, OpenRoomMap room, List<Vector3> fine, float scale, float round)
		{
			Vector3[] even = CinematicWay.Smooth(fine, round * scale / Gap);
			var host = new GameObject("Flight Probe") { hideFlags = HideFlags.HideAndDontSave };
			try
			{
				SphereCollider probe = host.AddComponent<SphereCollider>();
				probe.isTrigger = true;
				for (int pass = 0; pass < 7; pass++)
				{
					probe.radius = OpenClearance * scale * (pass < 4 ? 1.6f : 1.15f);
					// Every fifth place is enough: what is in between goes along when it is evened out.
					var push = new Vector3[even.Length];
					for (int i = 5; i + 5 < even.Length; i += 5)
					{
						Vector3 off = room.Outward(even[i]);
						for (int step = 0; step < 3; step++)
						{
							Vector3 more = Push(physics, probe, even[i] + off);
							if (more.sqrMagnitude < 1e-6f)
							{
								break;
							}
							off += Vector3.ClampMagnitude(more, 0.8f * scale);
						}
						for (int k = 0; k < 5; k++)
						{
							push[i + k] = off;
						}
					}
					push = Widen(push, scale);
					for (int i = 1; i + 1 < even.Length; i++)
					{
						even[i] += push[i];
					}
					even = CinematicWay.Smooth(even, (pass < 4 ? 3.5f : 2f) * scale / Gap);
				}
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(host);
			}
			return new List<Vector3>(even);
		}

		/// <summary>A push in one place moves the line for some metres either side of it as well, so that it bends rather than kinks.</summary>
		private static Vector3[] Widen(Vector3[] push, float scale)
		{
			int reach = Mathf.RoundToInt(5f * scale / Gap);
			var most = new Vector3[push.Length];
			for (int i = 0; i < push.Length; i += 5)
			{
				if (push[i].sqrMagnitude < 1e-6f)
				{
					continue;
				}
				for (int k = Mathf.Max(0, i - reach); k <= Mathf.Min(push.Length - 1, i + reach); k++)
				{
					Vector3 part = push[i] * Mathf.SmoothStep(1f, 0f, Mathf.Abs(k - i) / (float)reach);
					if (part.sqrMagnitude > most[k].sqrMagnitude)
					{
						most[k] = part;
					}
				}
			}
			return CinematicWay.Smooth(most, 1f * scale / Gap);
		}

		/// <summary>The free cells of an area, how much room there is round each, and the ways between them.</summary>
		private sealed class OpenRoomMap
		{
			private const float Cell = DungeonPlan.CellSize;
			private readonly DungeonBuilding building;
			private readonly DungeonPlan plan;
			private readonly DungeonSpace space;
			private readonly int fromX, bottom, fromZ;
			private readonly int sizeX, sizeY, sizeZ;
			/// <summary>Cells to the nearest one that is not free; 0 for such a one.</summary>
			private readonly int[] room;
			private readonly Vector3 middle;

			public OpenRoomMap(DungeonBuilding building, DungeonPlan plan, AreaSurface area, PhysicsScene physics, float scale)
				: this(building, plan, area.Space, (area.FromX, area.Bottom, area.FromZ), (area.CountX, area.Top - area.Bottom + 1, area.CountZ), area.Design.Deadly, physics, scale)
			{
			}

			public OpenRoomMap(DungeonBuilding building, DungeonPlan plan, DungeonSpace space, PhysicsScene physics, float scale)
				: this(building, plan, space, (space.MinX, space.Level, space.MinZ), (space.SizeX, space.Height, space.SizeZ), false, physics, scale)
			{
			}

			private OpenRoomMap(DungeonBuilding building, DungeonPlan plan, DungeonSpace space, (int x, int y, int z) corner, (int x, int y, int z) size, bool deadly, PhysicsScene physics, float scale)
			{
				this.building = building;
				this.plan = plan;
				this.space = space;
				(fromX, bottom, fromZ) = corner;
				(sizeX, sizeY, sizeZ) = size;
				room = new int[sizeX * sizeY * sizeZ];
				middle = building.transform.TransformPoint(new Vector3((fromX + sizeX * 0.5f) * Cell, bottom * Cell, (fromZ + sizeZ * 0.5f) * Cell));
				var edge = new Queue<int>();
				for (int i = 0; i < room.Length; i++)
				{
					Cell c = Of(i);
					bool free = plan.Inside(c) && plan[c].Space == space.Id && plan[c].Use != CellUse.Empty && (c.Y > bottom || !deadly)
						&& physics.OverlapSphere(World(i), OpenRoom * scale, near, ~0, QueryTriggerInteraction.Ignore) == 0 && !Inside(physics, World(i), 40f * scale);
					room[i] = free ? int.MaxValue : 0;
					if (!free)
					{
						edge.Enqueue(i);
					}
				}
				while (edge.Count > 0)
				{
					int from = edge.Dequeue();
					for (int side = 0; side < 6; side++)
					{
						int to = Next(from, side < 2 ? side * 2 - 1 : 0, side >= 2 && side < 4 ? side * 2 - 5 : 0, side >= 4 ? side * 2 - 9 : 0);
						if (to >= 0 && room[to] > room[from] + 1)
						{
							room[to] = room[from] + 1;
							edge.Enqueue(to);
						}
					}
				}
			}

			private Cell Of(int i) => new Cell(fromX + i % sizeX, bottom + i / sizeX % sizeY, fromZ + i / (sizeX * sizeY));

			private int Next(int i, int x, int y, int z)
			{
				int atX = i % sizeX + x, atY = i / sizeX % sizeY + y, atZ = i / (sizeX * sizeY) + z;
				return atX < 0 || atY < 0 || atZ < 0 || atX >= sizeX || atY >= sizeY || atZ >= sizeZ ? -1 : (atZ * sizeY + atY) * sizeX + atX;
			}

			public Vector3 World(int i) => building.transform.TransformPoint(DungeonPlan.World(Of(i)) + Vector3.up * (DungeonPlan.StoreyHeight * 0.5f));

			/// <summary>Towards more room, where a place has little.</summary>
			public Vector3 Outward(Vector3 world)
			{
				Vector3 at = building.transform.InverseTransformPoint(world);
				int x = Mathf.FloorToInt(at.x / Cell) - fromX, y = Mathf.FloorToInt(at.y / Cell) - bottom, z = Mathf.FloorToInt(at.z / Cell) - fromZ;
				if (x < 0 || y < 0 || z < 0 || x >= sizeX || y >= sizeY || z >= sizeZ)
				{
					return Vector3.zero;
				}
				int here = (z * sizeY + y) * sizeX + x;
				if (room[here] > 0)
				{
					return Vector3.zero;
				}
				int best = -1;
				float least = float.MaxValue;
				for (int k = -2; k <= 2; k++)
				{
					for (int j = -2; j <= 2; j++)
					{
						for (int i = -2; i <= 2; i++)
						{
							int to = Next(here, i, j, k);
							if (to >= 0 && room[to] > 0 && (World(to) - world).sqrMagnitude < least)
							{
								least = (World(to) - world).sqrMagnitude;
								best = to;
							}
						}
					}
				}
				return best < 0 ? Vector3.zero : (World(best) - world) * 0.4f;
			}

			/// <summary>Where it goes by: in front of the highest gate, then round and down, and out over the floor at the end.</summary>
			public List<int> Stops(float turns)
			{
				var stops = new List<int>();
				HashSet<int> whole = Largest();
				Cell gate = default;
				float best = float.MinValue;
				int inward = 0;
				foreach (Cell c in space.Floors)
				{
					for (int side = 0; side < 4; side++)
					{
						EdgeKind edge = plan[c][side];
						if (edge != EdgeKind.Arch && edge != EdgeKind.Locked && edge != EdgeKind.OneWay)
						{
							continue;
						}
						Vector3 flat = Flat(building.transform.TransformPoint(plan.Stand(c)) - middle);
						float worth = c.Y * 40f + flat.magnitude;
						if (worth > best)
						{
							best = worth;
							gate = c;
							inward = (side + 2) & 3;
						}
					}
				}
				int first = Nearest(whole, building.transform.TransformPoint(plan.Stand(gate) + Vector3.up * 2.2f + Sides.Out(inward) * 4f), 0f);
				if (first < 0)
				{
					return stops;
				}
				stops.Add(first);
				Vector3 start = Flat(World(first) - middle);
				float angle = Mathf.Atan2(start.z, start.x), wideX = sizeX * Cell * 0.5f * building.transform.lossyScale.x, wideZ = sizeZ * Cell * 0.5f * building.transform.lossyScale.z;
				float from = World(first).y, to = middle.y + (sizeY > 12 ? 9f : 6f) * building.transform.lossyScale.y;
				int count = Mathf.Max(5, Mathf.RoundToInt(turns * 5f));
				for (int i = 1; i <= count; i++)
				{
					float share = i / (float)count, round = angle + share * turns * 2f * Mathf.PI;
					// Wide, then through the middle's neighbourhood, then wide again: near things and far ones by turns.
					float out_ = Wide ? 0.82f + 0.06f * Mathf.Cos(i * 2.2f) : 0.56f + 0.16f * Mathf.Cos(i * 2.2f);
					var want = new Vector3(middle.x + Mathf.Cos(round) * wideX * out_, Mathf.Lerp(from, to, Mathf.Pow(share, 0.85f)), middle.z + Mathf.Sin(round) * wideZ * out_);
					int stop = Nearest(whole, want, 9f);
					if (stop >= 0 && stop != stops[stops.Count - 1])
					{
						stops.Add(stop);
					}
				}
				return stops;
			}

			/// <summary>Whether a building fills the middle of it, so that one goes round near the walls.</summary>
			public bool Wide;

			/// <summary>Where it goes by from one gate of it to another: round and down, past as much of it as there is time for.</summary>
			/// <param name="before">The cell one comes from.</param>
			/// <param name="ends">Whether it comes to rest in there instead of going out by the other gate.</param>
			public List<int> Between(Cell into, Cell before, Cell away, float turns, bool ends)
			{
				var stops = new List<int>();
				HashSet<int> whole = Largest();
				Vector3 inward = Flat(building.transform.TransformPoint(plan.Stand(into)) - building.transform.TransformPoint(plan.Stand(before))).normalized;
				float size = building.transform.lossyScale.y;
				int first = Nearest(whole, building.transform.TransformPoint(plan.Stand(into)) + Vector3.up * (2.2f * size) + inward * (5f * size), 0f);
				if (first < 0)
				{
					return stops;
				}
				stops.Add(first);
				Vector3 start = Flat(World(first) - middle), goal = building.transform.TransformPoint(plan.Stand(away)) + Vector3.up * (2.2f * size);
				float angle = Mathf.Atan2(start.z, start.x), wideX = sizeX * Cell * 0.5f * building.transform.lossyScale.x, wideZ = sizeZ * Cell * 0.5f * building.transform.lossyScale.z;
				float from = World(first).y, low = middle.y + (sizeY > 12 ? 9f : sizeY > 5 ? 6f : 2.5f) * size, to = Mathf.Min(from, ends ? low : Mathf.Max(low, goal.y + 3f * size));
				// The way round that ends nearer to the gate one goes out by, and as much more of a turn as that takes.
				float way = 1f, round = turns * 2f * Mathf.PI;
				if (!ends)
				{
					Vector3 end = Flat(goal - middle);
					float off = Mathf.Repeat(Mathf.Atan2(end.z, end.x) - angle, 2f * Mathf.PI), whole1 = Mathf.Max(1, Mathf.RoundToInt(turns)) * 2f * Mathf.PI;
					way = off <= Mathf.PI ? 1f : -1f;
					round = whole1 - 2f * Mathf.PI + (way > 0f ? off : 2f * Mathf.PI - off) + (turns < 1f || off > 0.8f && off < 5.4f ? 0f : 2f * Mathf.PI * 0.5f);
				}
				int count = Mathf.Max(3, Mathf.RoundToInt(round / (2f * Mathf.PI) * 5f));
				for (int i = 1; i <= count; i++)
				{
					float share = i / (float)count, now = angle + share * round * way;
					float out_ = Wide ? 0.82f + 0.06f * Mathf.Cos(i * 2.2f) : 0.56f + 0.16f * Mathf.Cos(i * 2.2f);
					var want = new Vector3(middle.x + Mathf.Cos(now) * wideX * out_, Mathf.Lerp(from, to, Mathf.Pow(share, 0.85f)), middle.z + Mathf.Sin(now) * wideZ * out_);
					int stop = Nearest(whole, want, 9f * Mathf.Min(1f, sizeX / 20f));
					if (stop >= 0 && stop != stops[stops.Count - 1])
					{
						stops.Add(stop);
					}
				}
				int last = ends ? -1 : Nearest(whole, goal, 0f);
				if (last >= 0 && last != stops[stops.Count - 1])
				{
					stops.Add(last);
				}
				return stops;
			}

			/// <summary>The free cell nearest to a place of the plan with some room round it, -1 for none.</summary>
			public int Over(Vector3? place) => place is Vector3 at ? Nearest(Largest(), building.transform.TransformPoint(at), 3f) : -1;

			/// <summary>The free cell nearest to a place, one with room round it counting as nearer by so many metres a cell.</summary>
			private int Nearest(HashSet<int> of, Vector3 world, float forRoom)
			{
				int best = -1;
				float least = float.MaxValue;
				foreach (int i in of)
				{
					float far = Vector3.Distance(World(i), world) - forRoom * Mathf.Min(3, room[i]);
					if (far < least || far == least && i < best)
					{
						least = far;
						best = i;
					}
				}
				return best;
			}

			/// <summary>The free cells that hang together, most of them.</summary>
			private HashSet<int> Largest()
			{
				var known = new HashSet<int>();
				var largest = new HashSet<int>();
				var open = new Queue<int>();
				for (int i = 0; i < room.Length; i++)
				{
					if (room[i] == 0 || !known.Add(i))
					{
						continue;
					}
					var some = new HashSet<int> { i };
					open.Enqueue(i);
					while (open.Count > 0)
					{
						int from = open.Dequeue();
						for (int side = 0; side < 6; side++)
						{
							int next = Next(from, side < 2 ? side * 2 - 1 : 0, side >= 2 && side < 4 ? side * 2 - 5 : 0, side >= 4 ? side * 2 - 9 : 0);
							if (next >= 0 && room[next] > 0 && known.Add(next))
							{
								some.Add(next);
								open.Enqueue(next);
							}
						}
					}
					largest = some.Count > largest.Count ? some : largest;
				}
				return largest;
			}

			/// <summary>From one free cell to another, rather through the open than along a wall.</summary>
			public List<int> Way(int from, int to)
			{
				var cost = new Dictionary<int, float> { [from] = 0f };
				var back = new Dictionary<int, int>();
				var open = new SortedSet<(float, int)> { (0f, from) };
				Vector3 end = World(to);
				while (open.Count > 0)
				{
					(float, int) least = open.Min;
					open.Remove(least);
					int at = least.Item2;
					if (at == to)
					{
						var way = new List<int> { to };
						while (at != from)
						{
							way.Add(at = back[at]);
						}
						way.Reverse();
						return way;
					}
					for (int k = 0; k < 27; k++)
					{
						int x = k % 3 - 1, y = k / 3 % 3 - 1, z = k / 9 - 1, next = k == 13 ? -1 : Next(at, x, y, z);
						if (next < 0 || room[next] == 0 || x != 0 && room[Next(at, x, 0, 0)] == 0 || y != 0 && room[Next(at, 0, y, 0)] == 0 || z != 0 && room[Next(at, 0, 0, z)] == 0)
						{
							continue;
						}
						float step = Mathf.Sqrt(x * x + z * z + y * y * 1.7f) * (room[next] == 1 ? 5f : room[next] == 2 ? 2f : room[next] == 3 ? 1.2f : 1f), all = cost[at] + step;
						if (!cost.TryGetValue(next, out float known) || all < known - 1e-4f)
						{
							cost[next] = all;
							back[next] = at;
							open.Add((all + Vector3.Distance(World(next), end) / Cell, next));
						}
					}
				}
				return null;
			}

			private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
		}
	}
}
#endif
