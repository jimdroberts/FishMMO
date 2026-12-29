using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Teaches creatures about the houses on the plots. A scene's navigation mesh was baked over bare lots, so without this a
	/// creature walks straight at a wall and stops there.
	/// </summary>
	/// <remarks>
	/// <para>For each structure the baked ground under it is cut away, a mesh of its own is made of its floors and stairs off
	/// the main thread, and the two are joined wherever the way between them is open: at the doors. A structure whose mesh or
	/// joins do not come about is simply walked round.</para>
	///
	/// <para>Navigation is one world for the whole process, and copies of a scene lie on top of each other in it. So a
	/// structure is counted by its row, and added once however many copies show it. Two worlds hosted by one process share it
	/// as well, as they share the baked mesh: a creature on one walks round the houses of both.</para>
	/// </remarks>
	public sealed class HousingNavigation
	{
		/// <summary>Fine enough for a doorway and a stair, as a dungeon's is.</summary>
		private const float VoxelMetres = 1f / 6f;

		/// <summary>Threads one build may take while the scenes of this server are being played.</summary>
		private const uint Workers = 2;

		/// <summary>How long the cut in the baked mesh is given to take effect before the joins are looked for, in seconds.</summary>
		private const float SettleSeconds = 1f;

		/// <summary>How far the cut reaches above and below a structure's foot, in metres. Its floors lie higher and are kept.</summary>
		private const float CutAbove = 0.05f, CutBelow = 1.5f;

		/// <summary>How far apart joins are looked for along a wall, and how close together two may be, in metres.</summary>
		private const float JoinSpacing = 0.5f, JoinApart = 1.5f;

		/// <summary>How far outside the walls a join starts, in metres.</summary>
		private const float JoinOutside = 0.8f;

		/// <summary>The most joins one structure gets.</summary>
		private const int MaxJoins = 8;

		/// <summary>The largest step a join may take, in metres.</summary>
		private const float MaxJoinStep = 1f;

		/// <summary>One structure in the navigation world.</summary>
		private sealed class Place
		{
			public long StructureID;
			public int Copies;
			public Bounds Bounds;
			public GameObject Stood;
			public GameObject Cut;
			public NavMeshData Data;
			public NavMeshDataInstance Instance;
			public AsyncOperation Building;
			public float JoinAt;
			public readonly List<NavMeshLinkInstance> Joins = new List<NavMeshLinkInstance>();
		}

		private readonly Dictionary<long, Place> places = new Dictionary<long, Place>();

		/// <summary>Waiting for their mesh. One is built at a time.</summary>
		private readonly Queue<Place> waiting = new Queue<Place>();

		/// <summary>Built, and waiting for the cut to take effect.</summary>
		private readonly List<Place> settling = new List<Place>();

		private Place building;
		private bool subscribed;

		/// <summary>How many structures it knows of.</summary>
		public int Count => places.Count;

		/// <summary>Starts following the structures on every plot of this process.</summary>
		public void Subscribe()
		{
			if (subscribed)
			{
				return;
			}
			subscribed = true;
			PlotFoundation.Registry.OnStructureStood += Add;
			PlotFoundation.Registry.OnStructureGone += Remove;
		}

		/// <summary>Stops, and takes everything out of the navigation world.</summary>
		public void Clear()
		{
			if (subscribed)
			{
				subscribed = false;
				PlotFoundation.Registry.OnStructureStood -= Add;
				PlotFoundation.Registry.OnStructureGone -= Remove;
			}
			foreach (Place place in places.Values)
			{
				Release(place);
			}
			places.Clear();
			waiting.Clear();
			settling.Clear();
			building = null;
		}

		private void Add(PlotFoundation foundation, HousingPlacedStructure placed, GameObject stood)
		{
			if (places.TryGetValue(placed.StructureID, out Place known))
			{
				known.Copies++;
				if (known.Stood == null)
				{
					known.Stood = stood;
				}
				return;
			}
			if (!PlotBuildRules.TryGetBounds(foundation.transform.position, placed, out Bounds bounds))
			{
				return;
			}

			var place = new Place { StructureID = placed.StructureID, Copies = 1, Bounds = bounds, Stood = stood, Cut = CutGround(bounds) };
			places.Add(placed.StructureID, place);
			waiting.Enqueue(place);
		}

		private void Remove(PlotFoundation foundation, long structureID)
		{
			if (!places.TryGetValue(structureID, out Place place) || --place.Copies > 0)
			{
				return;
			}
			places.Remove(structureID);
			settling.Remove(place);
			if (building == place)
			{
				building = null;
			}
			Release(place);
		}

		/// <summary>Moves the work on: starts the next build, puts a finished one in the world, joins one that has settled.</summary>
		public void Tick(float now)
		{
			if (building != null && building.Building != null && building.Building.isDone)
			{
				building.Instance = NavMesh.AddNavMeshData(building.Data);
				if (building.Instance.valid)
				{
					building.JoinAt = now + SettleSeconds;
					settling.Add(building);
				}
				building = null;
			}

			for (int i = settling.Count - 1; i >= 0; --i)
			{
				if (now >= settling[i].JoinAt)
				{
					Join(settling[i]);
					settling.RemoveAt(i);
				}
			}

			while (building == null && waiting.Count > 0)
			{
				Place next = waiting.Dequeue();
				// Taken down again while it waited, or its copy of the scene is gone.
				if (places.TryGetValue(next.StructureID, out Place current) && current == next && next.Stood != null && Begin(next))
				{
					building = next;
				}
			}
		}

		/// <summary>
		/// Cuts the baked mesh under a structure: a flat box that carves it.
		/// </summary>
		private static GameObject CutGround(Bounds bounds)
		{
			var cut = new GameObject("Plot Structure Navigation Cut") { hideFlags = HideFlags.DontSave };
			cut.transform.position = new Vector3(bounds.center.x, bounds.min.y + ((CutAbove - CutBelow) * 0.5f), bounds.center.z);
			var obstacle = cut.AddComponent<NavMeshObstacle>();
			obstacle.shape = NavMeshObstacleShape.Box;
			obstacle.size = new Vector3(bounds.size.x, CutAbove + CutBelow, bounds.size.z);
			obstacle.carving = true;
			obstacle.carveOnlyStationary = false;
			if (Application.isPlaying)
			{
				// It belongs to no copy of the scene: it stays until the last copy showing the structure is gone.
				Object.DontDestroyOnLoad(cut);
			}
			return cut;
		}

		/// <summary>Starts building the mesh of one structure from what bodies walk on and into in it.</summary>
		private static bool Begin(Place place)
		{
			var sources = new List<NavMeshBuildSource>();
			NavMeshBuilder.CollectSources(place.Stood.transform, PlotGround.GroundMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
			if (sources.Count == 0)
			{
				return false;
			}

			NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
			settings.overrideVoxelSize = true;
			settings.voxelSize = VoxelMetres;
			settings.buildHeightMesh = true;
			settings.maxJobWorkers = Workers;

			Vector3 origin = place.Bounds.center;
			place.Data = new NavMeshData(settings.agentTypeID) { position = origin, name = "Plot Structure NavMesh", hideFlags = HideFlags.DontSave };
			// Given relative to the mesh's own position.
			var box = new Bounds(Vector3.zero, place.Bounds.size + new Vector3(2f, 2f, 2f));
			place.Building = NavMeshBuilder.UpdateNavMeshDataAsync(place.Data, settings, sources, box);
			return place.Building != null;
		}

		/// <summary>
		/// Joins a structure's mesh to the ground round it, at every place along its walls where a body can get through.
		/// </summary>
		private static void Join(Place place)
		{
			if (place.Stood == null)
			{
				return;
			}
			PhysicsScene physics = place.Stood.scene.GetPhysicsScene();
			var filter = new NavMeshQueryFilter { agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID, areaMask = NavMesh.AllAreas };
			var joined = new List<Vector3>();
			Bounds bounds = place.Bounds;

			for (int side = 0; side < 4 && joined.Count < MaxJoins; ++side)
			{
				bool alongX = side < 2;
				Vector3 inward = side switch { 0 => Vector3.back, 1 => Vector3.forward, 2 => Vector3.left, _ => Vector3.right };
				float length = alongX ? bounds.size.x : bounds.size.z;
				float half = alongX ? bounds.extents.z : bounds.extents.x;
				Vector3 along = alongX ? Vector3.right : Vector3.forward;
				var middle = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

				for (float at = JoinSpacing; at <= length - JoinSpacing && joined.Count < MaxJoins; at += JoinSpacing)
				{
					Vector3 wall = middle + (along * (at - (length * 0.5f))) - (inward * half);
					if (IsNearAny(joined, wall) ||
						!NavMesh.SamplePosition(wall - (inward * JoinOutside), out NavMeshHit outside, 0.6f, filter) ||
						PlotEviction.IsInsideFootprint(bounds, outside.position))
					{
						continue;
					}
					// From the wall inwards: the first floor there is, past a porch or a veranda's steps.
					for (float depth = 0.4f; depth <= 3f; depth += 0.4f)
					{
						if (NavMesh.SamplePosition(wall + (inward * depth) + (Vector3.up * 0.4f), out NavMeshHit inside, 0.6f, filter) &&
							PlotEviction.IsInsideFootprint(bounds, inside.position) &&
							Mathf.Abs(inside.position.y - outside.position.y) <= MaxJoinStep)
						{
							if (IsOpen(physics, outside.position, inside.position) && TryLink(place, outside.position, inside.position, filter.agentTypeID))
							{
								joined.Add(wall);
							}
							break;
						}
					}
				}
			}
			Log.Debug("HousingNavigation", $"Structure {place.StructureID} is joined to the ground round it in {joined.Count} place(s).");
		}

		private static bool IsNearAny(List<Vector3> points, Vector3 point)
		{
			for (int i = 0; i < points.Count; ++i)
			{
				if ((points[i] - point).sqrMagnitude < JoinApart * JoinApart)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>True when nothing stands between two points at the height of a body's middle and of its chest.</summary>
		private static bool IsOpen(PhysicsScene physics, Vector3 from, Vector3 to)
		{
			float floor = Mathf.Max(from.y, to.y);
			for (int i = 0; i < 2; ++i)
			{
				float height = floor + (i == 0 ? 0.8f : 1.5f);
				var start = new Vector3(from.x, height, from.z);
				Vector3 way = new Vector3(to.x, height, to.z) - start;
				if (physics.SphereCast(start, 0.25f, way.normalized, out _, way.magnitude, PlotGround.GroundMask, QueryTriggerInteraction.Ignore))
				{
					return false;
				}
			}
			return true;
		}

		private static bool TryLink(Place place, Vector3 from, Vector3 to, int agentTypeID)
		{
			NavMeshLinkInstance link = NavMesh.AddLink(new NavMeshLinkData
			{
				startPosition = from,
				endPosition = to,
				width = 0f,
				costModifier = -1f,
				bidirectional = true,
				area = 0,
				agentTypeID = agentTypeID,
			});
			if (!NavMesh.IsLinkValid(link))
			{
				return false;
			}
			place.Joins.Add(link);
			return true;
		}

		/// <summary>Takes one structure out of the navigation world and frees its mesh.</summary>
		private static void Release(Place place)
		{
			foreach (NavMeshLinkInstance link in place.Joins)
			{
				NavMesh.RemoveLink(link);
			}
			place.Joins.Clear();
			if (place.Instance.valid)
			{
				place.Instance.Remove();
			}
			place.Instance = default;
			if (place.Data != null)
			{
				if (place.Building != null && !place.Building.isDone)
				{
					NavMeshBuilder.Cancel(place.Data);
				}
				Destroy(place.Data);
			}
			place.Data = null;
			place.Building = null;
			if (place.Cut != null)
			{
				Destroy(place.Cut);
			}
			place.Cut = null;
		}

		private static void Destroy(Object thing)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(thing);
			}
			else
			{
				Object.DestroyImmediate(thing);
			}
		}
	}
}
