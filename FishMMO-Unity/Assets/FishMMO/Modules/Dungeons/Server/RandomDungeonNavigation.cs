using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// The navigation mesh of a dungeon made at run time, from the boxes and faces its players stand on. Built off the main
	/// thread; in the world only while the dungeon is.
	/// </summary>
	/// <remarks>
	/// Doors are left out, as an authored dungeon's are: creatures know the way through one, and the door stops them.
	/// </remarks>
	public sealed class RandomDungeonNavigation
	{
		/// <summary>As an authored dungeon's: fine enough for a doorway and a stair, coarser in one built larger, and never coarser than the second.</summary>
		public const float VoxelMetres = 1f / 6f, CoarsestVoxel = 0.3f;
		/// <summary>Threads the build may take while other scenes of this server are being played.</summary>
		private const uint Workers = 2;

		private NavMeshData data;
		private NavMeshDataInstance instance;
		private AsyncOperation building;

		public bool Ready => building != null && building.isDone;
		public bool InWorld => instance.valid;

		/// <summary>How much memory the mesh takes, as the engine counts it.</summary>
		internal double Bytes => data != null ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(data) : 0.0;

		public static List<NavMeshBuildSource> Sources(ModularShape shape, Vector3 origin, float scale)
		{
			Matrix4x4 place = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * scale);
			var sources = new List<NavMeshBuildSource>(shape.Blocks.Count + shape.Slopes.Count + shape.Shells.Count);
			foreach (ModularShape.Block block in shape.Blocks)
			{
				sources.Add(Box(place.MultiplyPoint3x4((block.Low + block.High) * 0.5f), Quaternion.identity, (block.High - block.Low) * scale));
			}
			foreach (ModularShape.Slope slope in shape.Slopes)
			{
				sources.Add(Box(place.MultiplyPoint3x4(slope.Centre), slope.Turn, slope.Size * scale));
			}
			foreach (Mesh shell in shape.Shells)
			{
				sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = shell, transform = place });
			}
			return sources;
		}

		/// <summary>A dungeon's own sources, and its lifts' places left out: creatures walk round one, or they would stand in it as it rises.</summary>
		private static List<NavMeshBuildSource> Sources(RandomDungeonHost host)
		{
			List<NavMeshBuildSource> sources = Sources(host.Building.Shape, host.Origin, host.Scale);
			foreach (DungeonLift lift in DungeonLifts.Of(host.Dungeon.Plan))
			{
				Vector3 size = new Vector3(DungeonLifts.Width, 2f, DungeonLifts.Width) * host.Scale;
				sources.Add(new NavMeshBuildSource
				{
					shape = NavMeshBuildSourceShape.ModifierBox, transform = Matrix4x4.TRS(host.World(lift.Rest), Quaternion.identity, Vector3.one), size = size,
					area = NavMesh.GetAreaFromName("Not Walkable"),
				});
			}
			return sources;
		}

		private static NavMeshBuildSource Box(Vector3 middle, Quaternion turn, Vector3 size)
		{
			return new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = Matrix4x4.TRS(middle, turn, Vector3.one), size = size };
		}

		/// <summary>
		/// The body the mesh is made for, as an authored dungeon's is: the largest that has to walk everywhere, and nothing for a
		/// dungeon of the usual size, whose agent does. Its radius leaves a strip of a few voxels in the middle of the narrowest
		/// way, and its height ends under the spring of the arches, or the voxels would close the doors.
		/// </summary>
		internal static (float radius, float height, float voxel) Walker(DungeonSettings settings)
		{
			float scale = DungeonScale.Of(settings), voxel = Mathf.Min(CoarsestVoxel, VoxelMetres * scale);
			if (settings == null || settings.Fits <= 0f && settings.FitsWide <= 0f)
			{
				return (0f, 0f, voxel);
			}
			float radius = Mathf.Min(DungeonScale.WidthOf(settings.Fits, settings.FitsWide) * 0.5f, DungeonMesher.WayHalfWidth * scale - 3f * voxel);
			return (radius, Mathf.Min(settings.Fits, DungeonMesher.DoorSpring * scale - 2f * voxel), voxel);
		}

		public static NavMeshBuildSettings Settings(DungeonSettings dungeon)
		{
			(float radius, float height, float voxel) = Walker(dungeon);
			NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
			settings.agentRadius = Mathf.Max(settings.agentRadius, radius);
			settings.agentHeight = Mathf.Max(settings.agentHeight, height);
			settings.overrideVoxelSize = true;
			settings.voxelSize = voxel;
			settings.buildHeightMesh = true;
			settings.maxJobWorkers = Workers;
			return settings;
		}

		/// <summary>Starts building; <see cref="Ready"/> says when it is done.</summary>
		public void Begin(RandomDungeonHost host)
		{
			NavMeshBuildSettings settings = Start(host, out Bounds box);
			building = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, Sources(host), box);
		}

		private NavMeshBuildSettings Start(RandomDungeonHost host, out Bounds box)
		{
			Remove();
			NavMeshBuildSettings settings = Settings(host.Dungeon.Plan.Settings);
			data = new NavMeshData(settings.agentTypeID) { position = host.Origin, name = "Random Dungeon NavMesh", hideFlags = HideFlags.DontSave };
			box = host.Dungeon.Bounds;
			box.Expand(2f * host.Scale);
			return settings;
		}

		/// <summary>Builds it at once, for a caller that has nothing else to do.</summary>
		internal bool Now(RandomDungeonHost host)
		{
			NavMeshBuildSettings settings = Start(host, out Bounds box);
			return NavMeshBuilder.UpdateNavMeshData(data, settings, Sources(host), box) && Add();
		}

		/// <summary>Puts the finished mesh in the world.</summary>
		public bool Add()
		{
			instance = NavMesh.AddNavMeshData(data);
			return instance.valid;
		}

		/// <summary>Takes it out of the world and frees it.</summary>
		public void Remove()
		{
			if (instance.valid)
			{
				instance.Remove();
			}
			instance = default;
			if (data != null)
			{
				if (building != null && !building.isDone)
				{
					NavMeshBuilder.Cancel(data);
				}
				if (Application.isPlaying)
				{
					Object.Destroy(data);
				}
				else
				{
					Object.DestroyImmediate(data);
				}
			}
			data = null;
			building = null;
		}
	}
}
