using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Connection;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishNetSceneManager = FishNet.Managing.Scened.SceneManager;

[assembly: FishMMO.Server.Implementation.ModuleServerSystem(typeof(FishMMO.Server.Implementation.World.SceneServer.SettlementSystem),
	FishMMO.Server.Implementation.ModuleServerSystemAttribute.SceneServer)]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// One loaded copy of a world scene, as settlement control sees it.
	/// </summary>
	internal sealed class SettlementCopy
	{
		/// <summary>The scene instance.</summary>
		public Scene Scene;

		/// <summary>Its name: the key settlement state is shared under, by every copy on every server.</summary>
		public string Name;

		/// <summary>The world it belongs to, once the scene server has recorded the instance; 0 until then.</summary>
		public long WorldServerID;

		/// <summary>Whether it has any settlement at all (most dungeons and interiors have none, and are left alone).</summary>
		public bool HasSites;
	}

	/// <summary>
	/// Settlement control on the scene server: who holds each town of every loaded world scene, shared by all its stacked
	/// copies and every scene server of the world through the database (<c>world_settlements</c>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Load.</b> Each copy of a scene is scanned into <see cref="SettlementRegistry"/> as it loads. The first copy of a
	/// scene name in a world reads that scene's rows (<see cref="SettlementStore.FetchForScenesAsync"/>) and applies them
	/// to <see cref="SettlementStates"/>, which is keyed by scene name and so serves every copy.
	/// </para>
	/// <para>
	/// <b>Later copies.</b> A copy of a scene whose state is already held needs nothing: its spawners ask the installed
	/// resolver (<see cref="SpawnerSiteOverrides.Resolver"/>) at every spawn, so its people come out as the current holder
	/// from the first spawn, and every client that joins it is sent the scene's full set. A copy loading while the first
	/// read is still out is refreshed with the others when the read lands.
	/// </para>
	/// <para>
	/// <b>Sync.</b> Every <see cref="PollIntervalSeconds"/> each world's loaded scene names are polled for rows changed
	/// since the last poll (database clock, less a commit margin, as housing's plot poll does), and a row is applied only
	/// when its revision is newer than the one applied. A staff change is applied here as soon as its write returns; other
	/// servers see it at their next poll.
	/// </para>
	/// <para>
	/// <b>A change.</b> <see cref="SettlementStates.OnChanged"/> refreshes the site's people in every loaded copy of the
	/// scene (<see cref="SpawnerHost.RefreshSite"/>: no loot, no kill credit, parked slots too; an NPC in a fight simply
	/// leaves it), clears its town watch's wanted list, and sends the new state to the clients in those copies.
	/// </para>
	/// <para>
	/// <b>Cost.</b> Nothing per network tick: two timers count down per frame, and the queue drains only what workers
	/// handed back.
	/// </para>
	/// </remarks>
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public partial class SettlementSystem : ServerBehaviour
	{
		/// <summary>Seconds between polls for settlements changed by another scene server.</summary>
		public const float PollIntervalSeconds = 10f;

		/// <summary>How far before the last poll's database time the next one starts reading, for writes committed late.</summary>
		public const float CommitMarginSeconds = 10f;

		/// <summary>Seconds between housekeeping passes: copies waiting for their world, reads to retry.</summary>
		public const float HousekeepingSeconds = 1f;

		/// <summary>Seconds before a failed read of a scene's settlements is tried again.</summary>
		public const float FetchRetrySeconds = 30f;

		/// <summary>Most queued main-thread actions run per frame.</summary>
		private const int MaxMainThreadActionsPerFrame = 16;

		/// <summary>One world's scenes on this server, and its poll window.</summary>
		private sealed class WorldScenes
		{
			/// <summary>Loaded copies per scene name.</summary>
			public readonly Dictionary<string, int> Copies = new Dictionary<string, int>(StringComparer.Ordinal);

			/// <summary>Scene names whose rows have been read.</summary>
			public readonly HashSet<string> Fetched = new HashSet<string>(StringComparer.Ordinal);

			/// <summary>Scene names with a read out.</summary>
			public readonly HashSet<string> Fetching = new HashSet<string>(StringComparer.Ordinal);

			/// <summary>When a scene name whose read failed may be read again (<see cref="Time.realtimeSinceStartupAsDouble"/>).</summary>
			public readonly Dictionary<string, double> RetryAt = new Dictionary<string, double>(StringComparer.Ordinal);

			/// <summary>Whether a poll has completed since the window last restarted.</summary>
			public bool HasWatermark;

			/// <summary>The database time of the last complete poll.</summary>
			public DateTime Watermark;

			/// <summary>Bumped when the window restarts (a scene name newly read), so an older poll cannot move it.</summary>
			public int Epoch;

			/// <summary>A poll of this world is out.</summary>
			public bool PollInFlight;
		}

		/// <summary>The running system, for the staff commands. Null when none runs.</summary>
		internal static SettlementSystem Current { get; private set; }

		private readonly Dictionary<SceneHandle, SettlementCopy> copies = new Dictionary<SceneHandle, SettlementCopy>();
		private readonly List<SettlementCopy> unresolved = new List<SettlementCopy>();
		private readonly Dictionary<long, WorldScenes> worlds = new Dictionary<long, WorldScenes>();

		/// <summary>The revision applied per (world, scene, site): a row is applied only when newer.</summary>
		private readonly Dictionary<(long World, string Scene, int Site), int> appliedRevisions = new Dictionary<(long, string, int), int>();

		/// <summary>When the row applied per (world, scene, site) was written (database clock; a local write's own time).</summary>
		private readonly Dictionary<(long World, string Scene, int Site), DateTime> appliedUpdatedAt = new Dictionary<(long, string, int), DateTime>();

		private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
		private readonly List<string> nameScratch = new List<string>();

		private FishNetSceneManager sceneManager;
		private ICharacterSystem<NetworkConnection, Scene> characterSystem;
		private SpawnerSystem spawnerSystem;
		private Func<Scene, int, SiteSpawnOverride> installedResolver;
		private float pollCountdown;
		private float housekeepingCountdown;
		private bool warnedNoService;
		private bool installedPlaceNames;

		/// <inheritdoc />
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error("SettlementSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindServer;
			}
			sceneManager = Server.NetworkWrapper?.NetworkManager?.SceneManager;
			if (sceneManager == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServerManager;
			}
			sceneManager.OnLoadEnd += SceneManager_OnLoadEnd;
			sceneManager.OnUnloadEnd += SceneManager_OnUnloadEnd;

			if (Server.BehaviourRegistry.TryGet(out characterSystem) && characterSystem != null)
			{
				characterSystem.OnSpawnCharacter += CharacterSystem_OnSpawnCharacter;
			}
			else
			{
				Log.Warning("SettlementSystem", "No character system: clients joining a scene are not sent its settlements.");
			}
			if (!TryGetDbService(out ISettlementService _))
			{
				Log.Warning("SettlementSystem", "ISettlementService unavailable: every settlement stays held by its original race.");
			}

			SettlementStates.OnChanged += SettlementStates_OnChanged;
			/* Server-side names (the discovery toast) read a town's present name through the same seam the client's map
			 * does. A pure function of the shared state, so an editor host sharing it with its client is fine. */
			if (PlaceNameOverrides.Source == null)
			{
				PlaceNameOverrides.Source = SettlementPlaceNames.TryResolve;
				installedPlaceNames = true;
			}
			installedResolver = ResolveSpawnOverride;
			SpawnerSiteOverrides.Resolver = installedResolver;

			// A random phase, so the world's scene servers do not all poll in the same second.
			pollCountdown = UnityEngine.Random.Range(1f, PollIntervalSeconds);
			housekeepingCountdown = HousekeepingSeconds;
			Current = this;
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <inheritdoc />
		public override void OnDeinitialize()
		{
			if (sceneManager != null)
			{
				sceneManager.OnLoadEnd -= SceneManager_OnLoadEnd;
				sceneManager.OnUnloadEnd -= SceneManager_OnUnloadEnd;
				sceneManager = null;
			}
			if (characterSystem != null)
			{
				characterSystem.OnSpawnCharacter -= CharacterSystem_OnSpawnCharacter;
				characterSystem = null;
			}
			SettlementStates.OnChanged -= SettlementStates_OnChanged;
			if (installedPlaceNames && PlaceNameOverrides.Source == (PlaceNameOverrides.Resolver)SettlementPlaceNames.TryResolve)
			{
				PlaceNameOverrides.Source = null;
			}
			installedPlaceNames = false;
			if (installedResolver != null && SpawnerSiteOverrides.Resolver == installedResolver)
			{
				SpawnerSiteOverrides.Resolver = null;
			}
			installedResolver = null;

			foreach (SettlementCopy copy in copies.Values)
			{
				SettlementRegistry.Unregister(copy.Scene);
				CampRegistry.Unregister(copy.Scene);
			}
			copies.Clear();
			unresolved.Clear();
			worlds.Clear();
			appliedRevisions.Clear();
			appliedUpdatedAt.Clear();
			while (mainThread.TryDequeue(out _))
			{
			}
			spawnerSystem = null;
			warnedNoService = false;
			SettlementStates.ResetAll();
			if (ReferenceEquals(Current, this))
			{
				Current = null;
			}
		}

		/// <inheritdoc />
		protected override void OnUpdate(float deltaTime)
		{
			for (int i = 0; i < MaxMainThreadActionsPerFrame && mainThread.TryDequeue(out Action action); ++i)
			{
				try
				{
					action();
				}
				catch (Exception ex)
				{
					Log.Error("SettlementSystem", $"Main-thread work failed: {ex}");
				}
			}

			housekeepingCountdown -= deltaTime;
			if (housekeepingCountdown <= 0f)
			{
				housekeepingCountdown = HousekeepingSeconds;
				Housekeeping();
			}

			pollCountdown -= deltaTime;
			if (pollCountdown <= 0f)
			{
				pollCountdown = PollIntervalSeconds;
				PollAll();
			}
		}

		// ── Copies ──────────────────────────────────────────────────────────────────────

		private void SceneManager_OnLoadEnd(SceneLoadEndEventArgs args)
		{
			if (!args.QueueData.AsServer || args.LoadedScenes == null)
			{
				return;
			}
			for (int i = 0; i < args.LoadedScenes.Length; ++i)
			{
				AddCopy(args.LoadedScenes[i]);
			}
		}

		private void SceneManager_OnUnloadEnd(SceneUnloadEndEventArgs args)
		{
			if (!args.QueueData.AsServer || args.UnloadedScenesV2 == null)
			{
				return;
			}
			for (int i = 0; i < args.UnloadedScenesV2.Count; ++i)
			{
				RemoveCopy(SceneHandle.FromRawData(args.UnloadedScenesV2[i].Handle));
			}
		}

		/// <summary>Scans a loaded copy's settlements and, once its world is known, reads its scene's state if no copy has.</summary>
		private void AddCopy(Scene scene)
		{
			if (!scene.IsValid())
			{
				return;
			}
			// Unity reuses handles: whatever is filed under this one belongs to a scene that has gone.
			RemoveCopy(scene.handle);

			SettlementRegistry.Register(scene);
			// The hostile sites too, for the raid director (RaidSystem): a camp raids the settlements of its own scene.
			CampRegistry.Register(scene);
			IReadOnlyList<SettlementSite> sites = SettlementRegistry.Sites(SettlementRegistry.HandleOf(scene));
			var copy = new SettlementCopy
			{
				Scene = scene,
				Name = scene.name,
				HasSites = sites != null && sites.Count > 0,
			};
			copies[scene.handle] = copy;
			if (copy.HasSites && !TryResolveCopy(copy))
			{
				// The scene server records the instance in its own load handler, maybe after this one: retried each second.
				unresolved.Add(copy);
			}
		}

		private void RemoveCopy(SceneHandle handle)
		{
			if (!copies.Remove(handle, out SettlementCopy copy))
			{
				return;
			}
			unresolved.Remove(copy);
			SettlementRegistry.Unregister(copy.Scene);
			CampRegistry.Unregister(copy.Scene);
			CopyRemoved?.Invoke(copy);
			if (copy.WorldServerID <= 0 || !worlds.TryGetValue(copy.WorldServerID, out WorldScenes world) ||
				!world.Copies.TryGetValue(copy.Name, out int count))
			{
				return;
			}
			if (count > 1)
			{
				world.Copies[copy.Name] = count - 1;
				return;
			}
			/* The last copy of the scene name went: its state stays in memory (cheap) but is no longer polled, so a copy
			 * loading later reads the scene afresh rather than trusting what may have changed meanwhile. */
			world.Copies.Remove(copy.Name);
			world.Fetched.Remove(copy.Name);
			world.RetryAt.Remove(copy.Name);
		}

		/// <summary>Finds a copy's world and starts the first read of its scene name; false while the world is not known yet.</summary>
		private bool TryResolveCopy(SettlementCopy copy)
		{
			if (!TryResolveWorld(copy.Scene.handle, out long worldServerID))
			{
				return false;
			}
			copy.WorldServerID = worldServerID;
			WorldScenes world = WorldFor(worldServerID);
			world.Copies[copy.Name] = world.Copies.TryGetValue(copy.Name, out int count) ? count + 1 : 1;
			if (!world.Fetched.Contains(copy.Name) && !world.Fetching.Contains(copy.Name))
			{
				BeginFetch(worldServerID, world, copy.Name);
			}
			return true;
		}

		private WorldScenes WorldFor(long worldServerID)
		{
			if (!worlds.TryGetValue(worldServerID, out WorldScenes world))
			{
				world = new WorldScenes();
				worlds.Add(worldServerID, world);
			}
			return world;
		}

		/// <summary>The world server behind a loaded scene handle, from the scene server's instance records.</summary>
		private bool TryResolveWorld(SceneHandle handle, out long worldServerID)
		{
			worldServerID = 0;
			if (Server?.DataContainerRegistry == null ||
				!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out ISceneInstanceMappingData mapping) ||
				mapping.SceneInstanceByHandle == null ||
				!mapping.SceneInstanceByHandle.TryGetValue(handle, out ISceneInstanceDetails details) ||
				details == null)
			{
				return false;
			}
			worldServerID = details.WorldServerID;
			return worldServerID > 0;
		}

		/// <summary>Once a second: copies still waiting for their world, and reads due a retry.</summary>
		private void Housekeeping()
		{
			for (int i = unresolved.Count - 1; i >= 0; --i)
			{
				SettlementCopy copy = unresolved[i];
				if (!copy.Scene.IsValid() || !copy.Scene.isLoaded || TryResolveCopy(copy))
				{
					unresolved.RemoveAt(i);
				}
			}

			double now = Time.realtimeSinceStartupAsDouble;
			foreach (KeyValuePair<long, WorldScenes> pair in worlds)
			{
				WorldScenes world = pair.Value;
				if (world.RetryAt.Count == 0)
				{
					continue;
				}
				nameScratch.Clear();
				foreach (KeyValuePair<string, double> retry in world.RetryAt)
				{
					if (now >= retry.Value)
					{
						nameScratch.Add(retry.Key);
					}
				}
				for (int i = 0; i < nameScratch.Count; ++i)
				{
					world.RetryAt.Remove(nameScratch[i]);
					if (world.Copies.ContainsKey(nameScratch[i]) && !world.Fetched.Contains(nameScratch[i]) && !world.Fetching.Contains(nameScratch[i]))
					{
						BeginFetch(pair.Key, world, nameScratch[i]);
					}
				}
				nameScratch.Clear();
			}
		}

		// ── Reads ───────────────────────────────────────────────────────────────────────

		private bool TryGetService(out ISettlementService service)
		{
			if (TryGetDbService(out service) && service != null)
			{
				return true;
			}
			if (!warnedNoService)
			{
				warnedNoService = true;
				Log.Warning("SettlementSystem", "ISettlementService unavailable: settlement state is not read or polled.");
			}
			return false;
		}

		/// <summary>Reads every row of one scene name in one world, then applies them on the main thread.</summary>
		private void BeginFetch(long worldServerID, WorldScenes world, string sceneName)
		{
			if (!TryGetService(out ISettlementService service))
			{
				world.RetryAt[sceneName] = Time.realtimeSinceStartupAsDouble + FetchRetrySeconds;
				return;
			}
			world.Fetching.Add(sceneName);
			string[] names = { sceneName };
			bool queued = TryEnqueueAsyncWork(async () =>
			{
				SettlementStore.Read<IReadOnlyList<SettlementData>> read;
				try
				{
					read = await SettlementStore.FetchForScenesAsync(service, worldServerID, names);
				}
				catch (Exception ex)
				{
					read = new SettlementStore.Read<IReadOnlyList<SettlementData>>(false, Array.Empty<SettlementData>(), ex.Message);
				}
				mainThread.Enqueue(() => FinishFetch(worldServerID, sceneName, read));
			});
			if (!queued)
			{
				world.Fetching.Remove(sceneName);
				world.RetryAt[sceneName] = Time.realtimeSinceStartupAsDouble + HousekeepingSeconds * 5f;
			}
		}

		private void FinishFetch(long worldServerID, string sceneName, SettlementStore.Read<IReadOnlyList<SettlementData>> read)
		{
			WorldScenes world = WorldFor(worldServerID);
			world.Fetching.Remove(sceneName);
			if (!read.Ok)
			{
				Log.Error("SettlementSystem", $"Reading the settlements of {sceneName} (world {worldServerID}) failed; retrying in {FetchRetrySeconds:0} s: {read.Error}");
				world.RetryAt[sceneName] = Time.realtimeSinceStartupAsDouble + FetchRetrySeconds;
				return;
			}
			if (!world.Copies.ContainsKey(sceneName))
			{
				// Every copy unloaded while the read was out.
				return;
			}
			world.Fetched.Add(sceneName);
			/* The read was taken at a moment the running poll window knows nothing about: the window starts over, so a
			 * change landing between this read and the window's start is still seen. */
			world.HasWatermark = false;
			world.Epoch++;
			int applied = ApplyRows(read.Data);
			Log.Debug("SettlementSystem", $"{sceneName} (world {worldServerID}): {read.Data.Count} settlement row(s) read, {applied} applied.");
		}

		/// <summary>Polls every world's loaded scene names for rows changed elsewhere.</summary>
		private void PollAll()
		{
			if (worlds.Count == 0)
			{
				return;
			}
			ISettlementService service = null;
			foreach (KeyValuePair<long, WorldScenes> pair in worlds)
			{
				WorldScenes world = pair.Value;
				if (world.PollInFlight || world.Fetched.Count == 0)
				{
					continue;
				}
				if (service == null && !TryGetService(out service))
				{
					return;
				}
				long worldServerID = pair.Key;
				var names = new List<string>(world.Fetched);
				DateTime since = world.HasWatermark
					? SettlementPollWindow.Since(world.Watermark, CommitMarginSeconds)
					: DateTime.MinValue;
				int epoch = world.Epoch;
				ISettlementService pollService = service;
				world.PollInFlight = true;
				bool queued = TryEnqueueAsyncWork(async () =>
				{
					SettlementStore.Read<SettlementPollData> read;
					try
					{
						read = await SettlementStore.FetchChangedSinceAsync(pollService, worldServerID, names, since);
					}
					catch (Exception ex)
					{
						read = new SettlementStore.Read<SettlementPollData>(false, default, ex.Message);
					}
					mainThread.Enqueue(() => FinishPoll(worldServerID, epoch, read));
				});
				if (!queued)
				{
					world.PollInFlight = false;
				}
			}
		}

		private void FinishPoll(long worldServerID, int epoch, SettlementStore.Read<SettlementPollData> read)
		{
			if (!worlds.TryGetValue(worldServerID, out WorldScenes world))
			{
				return;
			}
			world.PollInFlight = false;
			if (!read.Ok)
			{
				Log.Warning("SettlementSystem", $"Settlement poll for world {worldServerID} failed; the next poll reads this window again: {read.Error}");
				return;
			}
			int applied = ApplyRows(read.Data.Settlements);
			if (applied > 0)
			{
				Log.Debug("SettlementSystem", $"Applied {applied} settlement change(s) from elsewhere in world {worldServerID}.");
			}
			if (epoch == world.Epoch && (!world.HasWatermark || read.Data.AsOfUtc > world.Watermark))
			{
				world.Watermark = read.Data.AsOfUtc;
				world.HasWatermark = true;
			}
		}

		// ── Applying ────────────────────────────────────────────────────────────────────

		private int ApplyRows(IReadOnlyList<SettlementData> rows)
		{
			int applied = 0;
			for (int i = 0; rows != null && i < rows.Count; ++i)
			{
				if (ApplyRow(rows[i]))
				{
					++applied;
				}
			}
			return applied;
		}

		/// <summary>
		/// Applies one row when its revision is news, exactly as the database holds it (a restore too: Held, race 0, no name,
		/// which reads as no override). Main thread. The change itself is carried out by <see cref="SettlementStates_OnChanged"/>.
		/// </summary>
		private bool ApplyRow(SettlementData row)
		{
			if (string.IsNullOrEmpty(row.SceneName))
			{
				return false;
			}
			var key = (row.WorldServerID, row.SceneName, row.SiteID);
			bool has = appliedRevisions.TryGetValue(key, out int revision);
			if (!SettlementOverrideRules.IsNewer(has, revision, row.Revision))
			{
				return false;
			}
			appliedRevisions[key] = row.Revision;
			appliedUpdatedAt[key] = row.UpdatedAt;
			return SettlementStates.Apply(row.SceneName, SettlementStore.ToState(row));
		}

		/// <summary>The revision last applied for a settlement, or 0.</summary>
		internal int AppliedRevision(long worldServerID, string sceneName, int siteId)
		{
			return appliedRevisions.TryGetValue((worldServerID, sceneName, siteId), out int revision) ? revision : 0;
		}

		/// <summary>Hands a row written elsewhere in this process (a staff change) to the main thread to apply. Any thread.</summary>
		internal void EnqueueApply(SettlementData row)
		{
			mainThread.Enqueue(() => ApplyRow(row));
		}

		/// <summary>
		/// A settlement changed: its people are refreshed in every loaded copy of the scene, and the clients in those copies
		/// are sent the new state.
		/// </summary>
		private void SettlementStates_OnChanged(string sceneName, int siteId)
		{
			SpawnerSiteOverrides.Invalidate();
			if (string.IsNullOrEmpty(sceneName))
			{
				return;
			}
			SpawnerHost host = SpawnerHostOrNull();
			SettlementStatesBroadcast message = default;
			bool built = false;
			foreach (SettlementCopy copy in copies.Values)
			{
				if (!copy.HasSites || !string.Equals(copy.Name, sceneName, StringComparison.Ordinal) ||
					!copy.Scene.IsValid() || !copy.Scene.isLoaded)
				{
					continue;
				}
				host?.RefreshSite(copy.Scene, siteId);

				if (Server?.NetworkWrapper == null ||
					!Server.NetworkWrapper.TryGetSceneConnections(copy.Scene, out HashSet<NetworkConnection> connections) ||
					connections.Count == 0)
				{
					continue;
				}
				if (!built)
				{
					message = DeltaFor(copy, siteId);
					built = true;
				}
				foreach (NetworkConnection conn in connections)
				{
					if (conn != null && conn.IsActive)
					{
						Server.NetworkWrapper.Broadcast(conn, message, true, Channel.Reliable);
					}
				}
			}
		}

		internal SpawnerHost SpawnerHostOrNull()
		{
			if (spawnerSystem == null && Server?.BehaviourRegistry != null)
			{
				Server.BehaviourRegistry.TryGet(out spawnerSystem);
			}
			return spawnerSystem != null ? spawnerSystem.Host : null;
		}

		/// <summary>
		/// One settlement's state for the clients: its override, or a Held state (no name, no race) that tells them to drop
		/// theirs.
		/// </summary>
		private SettlementStatesBroadcast DeltaFor(SettlementCopy copy, int siteId)
		{
			if (!SettlementStates.TryGetOverride(copy.Name, siteId, out SettlementState state))
			{
				state = new SettlementState
				{
					SiteId = siteId,
					Condition = SettlementCondition.Held,
					HolderRaceID = 0,
					Name = null,
					Revision = AppliedRevision(copy.WorldServerID, copy.Name, siteId),
				};
			}
			return new SettlementStatesBroadcast
			{
				SceneName = copy.Name,
				States = new List<SettlementState>(1) { state },
				Replace = false,
			};
		}

		/// <summary>A client's character entered a copy: it is sent the scene's whole set, replacing whatever it held.</summary>
		private void CharacterSystem_OnSpawnCharacter(NetworkConnection conn, IPlayerCharacter character, Scene scene)
		{
			if (conn == null || !conn.IsActive || Server?.NetworkWrapper == null ||
				!copies.TryGetValue(scene.handle, out SettlementCopy copy) || !copy.HasSites)
			{
				return;
			}
			Server.NetworkWrapper.Broadcast(conn, FullSetFor(copy), true, Channel.Reliable);
		}

		/// <summary>Every override of a copy's scene, as a replacing set (empty when every town is held as cut).</summary>
		private static SettlementStatesBroadcast FullSetFor(SettlementCopy copy)
		{
			var states = new List<SettlementState>();
			SettlementStates.CopyTo(copy.Name, states);
			return new SettlementStatesBroadcast
			{
				SceneName = copy.Name,
				States = states,
				Replace = true,
			};
		}

		// ── The spawners' resolver ──────────────────────────────────────────────────────

		/// <summary>
		/// What site <paramref name="siteId"/>'s current holder changes about its people in <paramref name="scene"/>: asked by a
		/// town-people spawner when the overrides' version has moved. Nothing for a scene or site this system does not know
		/// (a site that is not a settlement, a keep with a watch, a scene still loading).
		/// </summary>
		private SiteSpawnOverride ResolveSpawnOverride(Scene scene, int siteId)
		{
			if (!copies.TryGetValue(scene.handle, out SettlementCopy copy) || !copy.HasSites ||
				!SettlementRegistry.TryGet(SettlementRegistry.HandleOf(scene), siteId, out SettlementSite site))
			{
				return default;
			}
			SettlementCondition condition = SettlementStates.ConditionOf(copy.Name, site);
			switch (condition)
			{
				case SettlementCondition.Occupied:
					return SettlementOverrideRules.ForSpawn(condition, SettlementStates.HolderRace(copy.Name, site));
				case SettlementCondition.Sacked:
					// A ruin's squatters (the raiders who sacked it) keep a garrison there; nobody else lives in it.
					SettlementStates.TryGetOverride(copy.Name, siteId, out SettlementState state);
					return SettlementOverrideRules.ForSpawn(condition, null, SettlementStates.SquatterRace(copy.Name, site),
						SettlementStates.FactionByID(state.HolderFactionID));
				default:
					return default;
			}
		}
	}

	/// <summary>Where a settlement poll's window starts.</summary>
	public static class SettlementPollWindow
	{
		/// <summary>The last complete poll's database time less <paramref name="marginSeconds"/>, never below the minimum.</summary>
		public static DateTime Since(DateTime watermark, float marginSeconds)
		{
			TimeSpan margin = TimeSpan.FromSeconds(Math.Max(0f, marginSeconds));
			return watermark - DateTime.MinValue > margin ? watermark - margin : DateTime.MinValue;
		}
	}
}
