#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How a camera goes through a dungeon.</summary>
	[Serializable]
	public sealed class DungeonFlightWish
	{
		/// <summary>Metres a second where the way is straight.</summary>
		public float Speed = 4.5f;
		/// <summary>The most seconds the way may take; 0 for as long as it takes.</summary>
		public float Longest = 90f;
		/// <summary>How much longer than the shortest way it may be for great rooms beside it: 1 goes straight to the end.</summary>
		public float Detour = 1.6f;
		/// <summary>Whether a dungeon with a great area is flown through there instead of walked, how many metres a second, and how many times round on the way down.</summary>
		public bool Open = true;
		/// <summary>Whether it goes on from there: through every great area, along the passages between, and into the boss's room.</summary>
		public bool Whole = true;
		/// <summary>Whether a film of it leaves out the narrow passages between, but for the last steps before each hall.</summary>
		public bool Cuts = true;
		public float OpenSpeed = 11f;
		public float Turns = 1.25f;
		/// <summary>Degrees it turns round at the end to see the boss's room.</summary>
		public float EndTurn = 200f;
	}

	/// <summary>
	/// Finds a camera's way through a dungeon that stands in a scene: from the entrance to the boss as somebody with every key
	/// walks it, round by the greatest rooms near it, straight across open floors, and clear of the walls.
	/// </summary>
	public static partial class DungeonFlightPath
	{
		/// <summary>How high the eye is, how much room it needs, and how near walls it goes, metres.</summary>
		private const float Eye = 1.95f, Body = 0.42f, Clearance = 0.6f;

		private const float Gap = 0.1f, LongestCut = 28f;
		private const int RoomsTried = 12, CutsTried = 7, Passes = 4;

		private static readonly Collider[] near = new Collider[32];

		/// <summary>The way through a building that stands whole, colliders and all.</summary>
		/// <param name="wish">Its turn at the end is set to the side with more room.</param>
		public static CinematicWay Find(DungeonBuilding building, DungeonPlan plan, DungeonFlightWish wish, out List<Vector3> line, out float turn)
		{
			float scale = building.transform.lossyScale.y;
			PhysicsScene physics = building.gameObject.scene.GetPhysicsScene();
			List<Cell> cells = Cells(plan, wish.Detour);
			var points = new List<Vector3>(cells.Count);
			foreach (Cell c in cells)
			{
				points.Add(building.transform.TransformPoint(DungeonFooting.Standing(plan, c)) + Vector3.up * (Eye * scale));
			}
			List<Collider> off = PassDoors(building);
			try
			{
				Physics.SyncTransforms();
				line = KeepOff(physics, Fine(Shorter(physics, points, scale)), scale);
				turn = wish.EndTurn * Roomier(physics, line);
			}
			finally
			{
				off.ForEach(leaf => leaf.enabled = true);
			}
			return new CinematicWay(line, wish.Speed, scale, wish.Longest, turn);
		}

		/// <summary>The cells walked, one after another.</summary>
		public static List<Cell> Cells(DungeonPlan plan, float detour)
		{
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = -1, OneWaysOpen = true };
			Cell first = walk.StandIn(plan.Spaces[plan.StartSpace]), last = walk.StandIn(plan.Spaces[plan.BossSpace]);
			var known = new Dictionary<(Cell, Cell), List<Cell>>();
			List<Cell> Way(Cell from, Cell to)
			{
				if (!known.TryGetValue((from, to), out List<Cell> way))
				{
					known.Add((from, to), way = walk.Way(from, to, means));
				}
				return way;
			}

			List<Cell> direct = Way(first, last);
			var passed = new HashSet<int>();
			direct.ForEach(c => passed.Add(plan[c].Space));
			var stops = new List<Cell> { first, last };
			int most = Mathf.RoundToInt(direct.Count * Mathf.Max(1f, detour)), length = direct.Count;
			List<DungeonSpace> great = plan.Spaces.FindAll(s => s.IsRoom && !passed.Contains(s.Id) && s.Role != RoomRole.Secret && s.Role != RoomRole.Passage && s.Floors.Count > 0);
			great.Sort((a, b) => a.Floors.Count != b.Floors.Count ? b.Floors.Count.CompareTo(a.Floors.Count) : a.Id.CompareTo(b.Id));
			for (int i = 0; i < great.Count && i < RoomsTried && detour > 1f; i++)
			{
				Cell stop = walk.StandIn(great[i]);
				int best = -1, least = int.MaxValue;
				for (int k = 0; k + 1 < stops.Count; k++)
				{
					List<Cell> there = Way(stops[k], stop), back = Way(stop, stops[k + 1]);
					if (there == null || back == null || there.Count == 0 || back.Count == 0)
					{
						continue;
					}
					int more = there.Count + back.Count - Way(stops[k], stops[k + 1]).Count;
					if (more < least)
					{
						least = more;
						best = k + 1;
					}
				}
				if (best > 0 && length + least <= most)
				{
					stops.Insert(best, stop);
					length += least;
				}
			}
			var cells = new List<Cell> { first };
			for (int i = 0; i + 1 < stops.Count; i++)
			{
				List<Cell> way = Way(stops[i], stops[i + 1]);
				cells.AddRange(way.GetRange(1, way.Count - 1));
			}
			return DungeonFooting.WithFlights(plan, cells);
		}

		/// <summary>Doors open before the camera: their leaves are no walls to it.</summary>
		private static List<Collider> PassDoors(DungeonBuilding building)
		{
			var off = new List<Collider>();
			foreach (GameObject root in building.gameObject.scene.GetRootGameObjects())
			{
				foreach (SwitchTargetMover mover in root.GetComponentsInChildren<SwitchTargetMover>())
				{
					foreach (Collider leaf in mover.Moved.GetComponentsInChildren<Collider>())
					{
						if (leaf.enabled)
						{
							leaf.enabled = false;
							off.Add(leaf);
						}
					}
				}
			}
			return off;
		}

		/// <summary>Straight over open floor where nothing stands in the way.</summary>
		private static List<Vector3> Shorter(PhysicsScene physics, List<Vector3> points, float scale)
		{
			var line = new List<Vector3> { points[0] };
			for (int i = 0; i < points.Count - 1;)
			{
				int next = i + 1;
				for (int k = Mathf.Min(points.Count - 1, i + CutsTried); k > i + 1; k--)
				{
					if (Clear(physics, points[i], points[k], scale))
					{
						next = k;
						break;
					}
				}
				line.Add(points[next]);
				i = next;
			}
			return line;
		}

		private static bool Clear(PhysicsScene physics, Vector3 from, Vector3 to, float scale)
		{
			Vector3 way = to - from;
			float length = way.magnitude;
			if (length < 0.01f || length > LongestCut * scale)
			{
				return length < 0.01f;
			}
			for (int low = 0; low < 2; low++)
			{
				if (physics.SphereCast(from + Vector3.down * (0.85f * low * scale), Body * scale, way / length, out _, length, ~0, QueryTriggerInteraction.Ignore))
				{
					return false;
				}
			}
			// And floor under all of it, neither a pit nor a table.
			int steps = Mathf.CeilToInt(length / (0.8f * scale));
			for (int i = 1; i < steps; i++)
			{
				if (!physics.Raycast(Vector3.Lerp(from, to, i / (float)steps), Vector3.down, out RaycastHit floor, (Eye + 1.1f) * scale, ~0, QueryTriggerInteraction.Ignore)
					|| floor.distance < (Eye - 0.9f) * scale)
				{
					return false;
				}
			}
			return true;
		}

		private static List<Vector3> Fine(List<Vector3> line)
		{
			var fine = new List<Vector3>();
			for (int i = 0; i + 1 < line.Count; i++)
			{
				int steps = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(line[i], line[i + 1]) / Gap));
				for (int k = 0; k < steps; k++)
				{
					fine.Add(Vector3.Lerp(line[i], line[i + 1], k / (float)steps));
				}
			}
			fine.Add(line[line.Count - 1]);
			return fine;
		}

		/// <summary>Rounds the corners off, and pushes it away from whatever it comes too near.</summary>
		private static List<Vector3> KeepOff(PhysicsScene physics, List<Vector3> line, float scale)
		{
			Vector3[] fine = CinematicWay.Smooth(line, 1.5f * scale / Gap);
			var host = new GameObject("Flight Probe") { hideFlags = HideFlags.HideAndDontSave };
			try
			{
				SphereCollider probe = host.AddComponent<SphereCollider>();
				probe.radius = Clearance * scale;
				probe.isTrigger = true;
				for (int pass = 0; pass < Passes; pass++)
				{
					for (int i = 1; i + 1 < fine.Length; i++)
					{
						for (int step = 0; step < 3; step++)
						{
							Vector3 push = Push(physics, probe, fine[i]);
							if (push.sqrMagnitude < 1e-6f)
							{
								break;
							}
							fine[i] += Vector3.ClampMagnitude(push, 0.25f * scale);
						}
					}
					fine = CinematicWay.Smooth(fine, 0.8f * scale / Gap);
				}
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(host);
			}
			return new List<Vector3>(fine);
		}

		private static Vector3 Push(PhysicsScene physics, SphereCollider probe, Vector3 at)
		{
			Vector3 push = Vector3.zero;
			bool rock = false;
			int count = physics.OverlapSphere(at, probe.radius, near, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				if (near[i] is MeshCollider mesh && !mesh.convex)
				{
					rock = true;
				}
				else if (Physics.ComputePenetration(probe, at, Quaternion.identity, near[i], near[i].transform.position, near[i].transform.rotation, out Vector3 way, out float deep))
				{
					push += way * deep;
				}
			}
			return rock ? push + FromRock(physics, at, probe.radius) : push;
		}

		/// <summary>Away from walls that are one mesh, as rays all round find them.</summary>
		private static Vector3 FromRock(PhysicsScene physics, Vector3 at, float reach)
		{
			Vector3 push = Vector3.zero;
			for (int i = 0; i < 18; i++)
			{
				Vector3 way = i == 16 ? Vector3.up : i == 17 ? Vector3.down : Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
				if (physics.Raycast(at, way, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore))
				{
					push -= way * ((reach - hit.distance) * (i < 16 ? 0.35f : 1f));
				}
			}
			return push;
		}

		/// <summary>1 when there is more room to the right of the way's end, -1 for the left.</summary>
		private static float Roomier(PhysicsScene physics, List<Vector3> line)
		{
			Vector3 end = line[line.Count - 1], heading = end - line[Mathf.Max(0, line.Count - 40)];
			heading.y = 0f;
			if (heading.sqrMagnitude < 1e-6f)
			{
				return 1f;
			}
			float right = 0f, left = 0f;
			for (int i = 1; i <= 5; i++)
			{
				right += Far(i * 28f);
				left += Far(i * -28f);
			}
			return right >= left ? 1f : -1f;

			float Far(float degrees) => physics.Raycast(end, Quaternion.Euler(0f, degrees, 0f) * heading.normalized, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 60f;
		}
	}
}
#endif
