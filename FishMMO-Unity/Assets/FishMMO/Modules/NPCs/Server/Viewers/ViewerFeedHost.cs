using System.Collections.Generic;
using FishMMO.Shared;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The engine side of <see cref="ViewerFeed"/> for one server: numbers its scene instances (partitions) and refills the
	/// feed from the lag-compensation recording.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One per <see cref="CoreManager"/> and Core world, shared by slot parking and the AI LOD pass, so both use the same
	/// partition numbers and the players are gathered once per tick at most. A scene instance has a partition while
	/// anything uses it (a spawner, a brain): <see cref="Acquire"/> and <see cref="Release"/> count the users, and a
	/// partition nobody uses is skipped by the refresh and given to the next scene that asks.
	/// </para>
	/// </remarks>
	public sealed class ViewerFeedHost
	{
		private static readonly Dictionary<CoreManager, ViewerFeedHost> hosts = new Dictionary<CoreManager, ViewerFeedHost>();

		private readonly CoreManager networkManager;
		private readonly Dictionary<SceneHandle, int> partitionByScene = new Dictionary<SceneHandle, int>();
		private readonly List<Scene> partitionScenes = new List<Scene>();
		private readonly List<int> partitionUsers = new List<int>();
		private readonly Stack<int> freePartitions = new Stack<int>();
		private readonly List<Vector3> positionScratch = new List<Vector3>();
		private long refreshedOn = long.MinValue;

		private ViewerFeedHost(CoreManager networkManager, FishMMO.Core.World world)
		{
			this.networkManager = networkManager;
			World = world;
			Feed = new ViewerFeed();
			world.SetResource(Feed);
		}

		/// <summary>The Core world the feed lives in.</summary>
		public FishMMO.Core.World World { get; }

		/// <summary>The players.</summary>
		public ViewerFeed Feed { get; }

		/// <summary>Partitions handed out so far, used or free: one more than the largest partition number.</summary>
		public int PartitionCount => partitionScenes.Count;

		/// <summary>
		/// The feed host of <paramref name="networkManager"/>'s server for <paramref name="world"/>, made on first use. A
		/// host made for an earlier world (a server that stopped and started again) is replaced.
		/// </summary>
		/// <param name="networkManager">The server.</param>
		/// <param name="world">Its Core world.</param>
		/// <returns>The host.</returns>
		public static ViewerFeedHost GetOrCreate(CoreManager networkManager, FishMMO.Core.World world)
		{
			networkManager = NetworkLanes.Primary(networkManager);
			if (networkManager != null && hosts.TryGetValue(networkManager, out ViewerFeedHost host) && ReferenceEquals(host.World, world))
			{
				return host;
			}
			host = new ViewerFeedHost(networkManager, world);
			if (networkManager != null)
			{
				hosts[networkManager] = host;
			}
			return host;
		}

		/// <summary>The partition of <paramref name="scene"/>, with one more user.</summary>
		/// <param name="scene">A scene instance.</param>
		/// <param name="users">Users to add; 0 numbers the scene without holding it.</param>
		/// <returns>Its partition.</returns>
		public int Acquire(Scene scene, int users = 1)
		{
			if (partitionByScene.TryGetValue(scene.handle, out int partition))
			{
				partitionUsers[partition] += users;
				return partition;
			}
			if (freePartitions.Count > 0)
			{
				partition = freePartitions.Pop();
				partitionScenes[partition] = scene;
				partitionUsers[partition] = users;
			}
			else
			{
				partition = partitionScenes.Count;
				partitionScenes.Add(scene);
				partitionUsers.Add(users);
			}
			partitionByScene[scene.handle] = partition;
			return partition;
		}

		/// <summary>One user of <paramref name="scene"/>'s partition is done; the last frees it.</summary>
		/// <param name="scene">A scene instance.</param>
		public void Release(Scene scene)
		{
			if (!partitionByScene.TryGetValue(scene.handle, out int partition))
			{
				return;
			}
			if (--partitionUsers[partition] > 0)
			{
				return;
			}
			partitionByScene.Remove(scene.handle);
			partitionUsers[partition] = 0;
			freePartitions.Push(partition);
		}

		/// <summary>The scene numbered <paramref name="partition"/>.</summary>
		public Scene SceneOf(int partition) => partition >= 0 && partition < partitionScenes.Count ? partitionScenes[partition] : default;

		/// <summary>How many users hold <paramref name="partition"/>; 0 for a free one.</summary>
		public int UsersOf(int partition) => partition >= 0 && partition < partitionUsers.Count ? partitionUsers[partition] : 0;

		/// <summary>
		/// Refills the feed from the recording, once per network tick at most: a second reader in the same tick reads the
		/// same refresh.
		/// </summary>
		public void RefreshIfStale()
		{
			long stamp = networkManager != null && networkManager.NetworkLoopManager != null ? networkManager.NetworkLoopManager.Tick : Time.frameCount;
			if (stamp == refreshedOn)
			{
				return;
			}
			refreshedOn = stamp;
			Refresh();
		}

		/// <summary>Refills the feed now.</summary>
		public void Refresh()
		{
			Feed.Clear();
			bool known = true;
			for (int p = 0; p < partitionScenes.Count; p++)
			{
				if (partitionUsers[p] <= 0)
				{
					continue;
				}
				positionScratch.Clear();
				if (!LagCompensationRegistry.TryCopyPlayerPositions(partitionScenes[p], positionScratch))
				{
					known = false;
					continue;
				}
				for (int i = 0; i < positionScratch.Count; i++)
				{
					Vector3 at = positionScratch[i];
					Feed.Add(at.x, at.y, at.z, p);
				}
			}
			/* Simulated players run with the wake option count as players here, and only here: they wake and park NPCs
			 * and set brains' tiers as a player would, which is what a load test of NPCs needs (AddedViewers). */
			List<AddedViewers.Viewer> added = AddedViewers.Collect();
			for (int i = 0; i < added.Count; i++)
			{
				AddedViewers.Viewer viewer = added[i];
				if (partitionByScene.TryGetValue(viewer.Scene.handle, out int partition) && partitionUsers[partition] > 0)
				{
					Feed.Add(viewer.Position.x, viewer.Position.y, viewer.Position.z, partition);
				}
			}
			Feed.Known = known;
			Feed.Refreshes++;
		}
	}
}
