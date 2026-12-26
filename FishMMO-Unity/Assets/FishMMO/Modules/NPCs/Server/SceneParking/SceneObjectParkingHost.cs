using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using FishMMO.Core;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>
	/// Keeps network objects placed in world scenes out of the server's world while no player is near: deactivated on the
	/// server where they stand, still spawned, kept as a Core row, and activated again before a player can reach them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it is for.</b> A world scene carries a few hundred network objects placed in it, mostly doors. They are all
	/// spawned as the scene loads and stay spawned, and a door's mover runs an <c>Update</c> every frame and a tick pose
	/// every tick, with nobody within kilometres. A parked object runs none of that on the server.
	/// </para>
	/// <para>
	/// <b>Which objects.</b> Only one every behaviour on which has agreed to it (<see cref="IParkableSceneBehaviour"/>; the
	/// <see cref="NetworkSystemObject"/> marker and its <see cref="NetworkInterestObject"/> aside), spawned, not global, not
	/// nested and holding no network objects (<see cref="SceneObjectParkingRules.Classify"/>). In the world scenes that is the
	/// doors; regions, housing plots, dungeon entrances and waypoints stay in the world (see the verdicts).
	/// </para>
	/// <para>
	/// <b>How.</b> Parking deactivates the object's GameObject on the server and leaves its systems started: a scene object
	/// is never despawned or culled to park it. So a parked object stays spawned for every client in its scene, and stays
	/// started for any player within the reach of <see cref="SceneObjectInterest"/>. At rest it
	/// changes nothing, so it sends nothing, and each client keeps showing it as it stood.
	/// Deactivating drops its behaviours' frame steps, tick poses and loop steps (their <c>OnDisable</c>);
	/// activating it again puts them back. Nothing is reset: the behaviours' fields
	/// and the component members stay as they were. The state a late arrival needs is still captured into the parked row and
	/// checked as the object wakes, counted when it had to be put back.
	/// </para>
	/// <para>
	/// <b>When.</b> In grid cells, not metres, of <see cref="SceneObjectParkingSettings.GridCellSize"/>
	/// (<see cref="SceneObjectParkingRules"/>). One wakes a full cell of lead before a player can reach it and parks after a
	/// while with no player near (<see cref="SceneObjectParkingSettings"/>). The players come from the shared
	/// <see cref="ViewerFeed"/>, the same refresh slot parking and the AI LOD pass read.
	/// </para>
	/// <para>
	/// Clients are not told an object parked: every client in the scene keeps every door active (at rest, they sleep), and
	/// the object's interest conditions still run for each of them.
	/// </para>
	/// <para>
	/// Fixed memory: the two tables, the cell indexes and the per-slot arrays are sized once from the slot capacity. An
	/// object past it is refused and counted, and stays in the world as before.
	/// </para>
	/// </remarks>
	public sealed class SceneObjectParkingHost
	{
		/// <summary>The most scene-placed objects (parked and live together) per server process.</summary>
		public const int DefaultSlotCapacity = 8192;

		/// <summary>The most parkable behaviours one object may have (a door has three).</summary>
		public const int MaxBehavioursPerObject = 8;

		private static readonly Dictionary<CoreManager, SceneObjectParkingHost> hosts = new Dictionary<CoreManager, SceneObjectParkingHost>();

		/// <summary>The running host for <paramref name="networkManager"/>'s server, if parking started.</summary>
		/// <param name="networkManager">The server.</param>
		/// <param name="host">The host, or null.</param>
		/// <returns>True when it runs there.</returns>
		public static bool TryGet(CoreManager networkManager, out SceneObjectParkingHost host)
		{
			host = null;
			return networkManager != null && hosts.TryGetValue(NetworkLanes.Primary(networkManager), out host) && host.Enabled;
		}

		/// <summary>One scene instance whose objects were looked at.</summary>
		private sealed class SceneEntry
		{
			public Scene Scene;
			public int Partition = -1;
		}

		private readonly CoreManager networkManager;
		private readonly int slotCapacity;
		private FishMMO.Core.World world;
		private TableStorage tables;
		private Table parkedTable, liveTable;
		private ViewerFeedHost viewers;
		private bool begun;
		private bool startFailed;

		// Per slot: the object, its parkable behaviours (a fixed stride), its partition.
		private NetworkSystemObject[] objects;
		private IParkableSceneBehaviour[] behaviours;
		private int[] behaviourCounts;
		private int[] partitions;
		private SceneObjectSlots slots;

		private readonly Dictionary<SceneHandle, SceneEntry> scenes = new Dictionary<SceneHandle, SceneEntry>();
		private readonly List<Scene> pendingScenes = new List<Scene>();

		/// <summary>The frame each pending scene was queued on: it is looked at only from the frame after next, once the server has started its objects.</summary>
		private readonly List<int> pendingSince = new List<int>();

		// Scene-load scratch, reused.
		private readonly List<GameObject> rootScratch = new List<GameObject>();
		private readonly List<NetworkSystemObject> objectScratch = new List<NetworkSystemObject>();
		private readonly List<NetworkSystemObject> sceneObjectScratch = new List<NetworkSystemObject>();
		private readonly List<MonoBehaviour> behaviourScratch = new List<MonoBehaviour>();
		private readonly IParkableSceneBehaviour[] parkableScratch = new IParkableSceneBehaviour[MaxBehavioursPerObject];
		private readonly int[] verdictCounts = new int[Enum.GetValues(typeof(SceneObjectVerdict)).Length];

		// Summary bookkeeping: values at the last summary, and this host's own main-thread time since.
		private float summaryElapsed;
		private long lastRegistered, lastWakes, lastParks, lastBusy, lastWakesRefused, lastSlotsRefused, lastRestores, lastLost;
		private int lastParked = -1, lastLive = -1;
		private long hostTicks, hostWorstTicks;
		private int hostFrames;
		private readonly StringBuilder summary = new StringBuilder(512);
		private int[] parkedPerPartition = new int[8];
		private int[] livePerPartition = new int[8];
		private float sinceLastPass;
		private long drainedPass = -1;
		private int wakeCursor;
		private int parkCursor;

		/// <summary>Makes the host for <paramref name="networkManager"/>'s server; call <see cref="Begin"/> to start it.</summary>
		/// <param name="networkManager">The server whose Core world holds the rows.</param>
		/// <param name="slotCapacity">The most objects at once.</param>
		/// <param name="settings">The reach and timings; the defaults when null.</param>
		public SceneObjectParkingHost(CoreManager networkManager, int slotCapacity = DefaultSlotCapacity, SceneObjectParkingSettings settings = null)
		{
			this.networkManager = networkManager;
			this.slotCapacity = Math.Max(1, slotCapacity);
			Settings = settings ?? new SceneObjectParkingSettings();
			SceneObjectParkingRules.Sanitize(Settings);
		}

		/// <summary>The reach and timings.</summary>
		public SceneObjectParkingSettings Settings { get; }

		/// <summary>True once the tables are made and parking runs.</summary>
		public bool Enabled { get; private set; }

		/// <summary>The state shared with <see cref="SceneObjectProximitySystem"/>, or null before parking starts.</summary>
		public SceneObjectParkingState State { get; private set; }

		/// <summary>The most objects spawned per frame from the wake queue, nearest first.</summary>
		public int WakesPerFrame = 16;

		/// <summary>
		/// Main-thread time spent waking per frame, in milliseconds: each wake activates the object, running its behaviours'
		/// <c>OnEnable</c>. At least one wake runs every frame, so the queue always moves.
		/// </summary>
		public float WakeBudgetMilliseconds = 1f;

		/// <summary>The most objects deactivated per frame from the park queue.</summary>
		public int ParksPerFrame = 16;

		/// <summary>
		/// Main-thread time spent parking per frame, in milliseconds: each park deactivates the object, running its behaviours'
		/// <c>OnDisable</c>. A town's doors reach their park delay together once its players leave. At least one park runs every
		/// frame, so the queue always moves.
		/// </summary>
		public float ParkBudgetMilliseconds = 1f;

		/// <summary>Seconds between summary lines in the server log (only written when something changed).</summary>
		public float SummaryIntervalSeconds = 60f;

		/// <summary>Scene-placed objects taken into parking so far.</summary>
		public long Registered { get; private set; }

		/// <summary>Objects woken so far.</summary>
		public long Wakes { get; private set; }

		/// <summary>Objects parked so far.</summary>
		public long Parks { get; private set; }

		/// <summary>Park requests refused because something on the object was not at rest (a door mid-swing).</summary>
		public long ParksRefusedBusy { get; private set; }

		/// <summary>Wakes refused because the live table was full or the object did not come back active; it stays parked.</summary>
		public long WakesRefused { get; private set; }

		/// <summary>
		/// Parkable objects refused a slot (every slot or live row in use, or more parkable behaviours than a slot keeps);
		/// they stay in the world.
		/// </summary>
		public long SlotsRefused => slots != null ? slots.Refused : 0;

		/// <summary>Wakes whose object no longer matched its parked row and was put back to it. Expected to stay 0.</summary>
		public long StateRestores { get; private set; }

		/// <summary>
		/// Slots dropped because their object was destroyed, despawned, or activated or deactivated by something else, behind
		/// parking's back.
		/// </summary>
		public long Lost { get; private set; }

		/// <summary>Objects parked now.</summary>
		public int ParkedCount => Enabled ? parkedTable.Count : 0;

		/// <summary>Objects in the world now.</summary>
		public int LiveCount => Enabled ? liveTable.Count : 0;

		/// <summary>The two tables (parked, live).</summary>
		/// <returns>Their signatures, in that order.</returns>
		public static TableSignature[] TableSignatures()
		{
			TableSignature placed = TableSignature.Empty.With<SceneObjectSlot>().With<SceneObjectCell>();
			return new[] { placed.With<ParkedSceneObject>(), placed.With<LiveSceneObject>() };
		}

		/// <summary>
		/// Reserves the two tables at the default capacity in the server world's arena, beside slot parking and the AI LOD
		/// tiers. Called by the NPCs module's server half.
		/// </summary>
		/// <param name="builder">The server install.</param>
		public static void ReserveTables(ModuleBuilder builder)
		{
			TableSignature[] signatures = TableSignatures();
			builder.ReserveTable(signatures[0], DefaultSlotCapacity, SimulationSide.Server);
			builder.ReserveTable(signatures[1], DefaultSlotCapacity, SimulationSide.Server);
		}

		/// <summary>
		/// Starts following scene loads and unloads. Parking itself starts once the server's Core world exists (the network
		/// server has started); <see cref="Tick"/> keeps trying until then, and scenes seen before that wait for it.
		/// </summary>
		public void Begin()
		{
			if (begun || networkManager == null)
			{
				return;
			}
			begun = true;
			// The server's scene opens and closes come through NetworkScenes.
			NetworkScenes.SceneOpened += OnLoadEnd;
			NetworkScenes.SceneClosed += OnUnloadEnd;
			TryStart();
		}

		/// <summary>Stops following scenes and stops parking. Parked objects are activated again first, so nothing is left out of the world.</summary>
		public void End()
		{
			if (!begun)
			{
				return;
			}
			begun = false;
			NetworkScenes.SceneOpened -= OnLoadEnd;
			NetworkScenes.SceneClosed -= OnUnloadEnd;
			pendingScenes.Clear();
			pendingSince.Clear();
			if (!Enabled)
			{
				return;
			}
			// Back into the world: a server that keeps running without parking must not keep doors it can never wake.
			bool isServerStarted = networkManager != null && networkManager.TransportManager.IsServerStarted;
			for (int slot = 0; slot < slotCapacity; slot++)
			{
				if (slots.IsInUse(slot) && State.Parked.Contains(slot) && objects[slot] != null && !objects[slot].gameObject.activeSelf)
				{
					// The restore tells observers, so only while the server runs; activating needs no network.
					if (isServerStarted)
					{
						RestoreCarrierState(slot, State.SlotEntities[slot]);
					}
					TryActivate(objects[slot]);
				}
			}
			for (int slot = 0; slot < slotCapacity; slot++)
			{
				FreeSlot(slot);
			}
			foreach (SceneEntry entry in scenes.Values)
			{
				if (entry.Partition >= 0)
				{
					viewers.Release(entry.Scene);
				}
			}
			scenes.Clear();
			Enabled = false;
			if (hosts.TryGetValue(networkManager, out SceneObjectParkingHost current) && ReferenceEquals(current, this))
			{
				hosts.Remove(networkManager);
			}
		}

		private bool TryStart()
		{
			if (Enabled)
			{
				return true;
			}
			if (startFailed || networkManager == null || !networkManager.TransportManager.IsServerStarted)
			{
				return false;
			}
			if (!CoreWorldHost.TryGetOrStart(networkManager, SimulationSide.Server, out CoreWorldHost core))
			{
				return false;
			}
			world = core.World;
			TableSignature[] signatures = TableSignatures();
			if (world.Tables == null)
			{
				world.CreateTables(TableStorage.BytesFor(signatures[0], slotCapacity) + TableStorage.BytesFor(signatures[1], slotCapacity), 2 * slotCapacity);
			}
			tables = world.Tables;
			if (!MakeOrFind(signatures[0], out parkedTable) || !MakeOrFind(signatures[1], out liveTable))
			{
				Log.Warning("SceneObjectParkingHost", "The Core world's tables have no room for scene objects; every scene-placed object stays in the world.");
				startFailed = true;
				return false;
			}

			viewers = ViewerFeedHost.GetOrCreate(networkManager, world);
			State = new SceneObjectParkingState(Settings, liveTable, slotCapacity, ViewerFeed.DefaultCapacity, viewers.Feed);
			world.SetResource(State);
			core.Scheduler.GetOrAdd<SceneObjectProximitySystem>();

			objects = new NetworkSystemObject[slotCapacity];
			behaviours = new IParkableSceneBehaviour[slotCapacity * MaxBehavioursPerObject];
			behaviourCounts = new int[slotCapacity];
			partitions = new int[slotCapacity];
			slots = new SceneObjectSlots(slotCapacity);
			Enabled = true;
			hosts[networkManager] = this;
			Log.Info("SceneObjectParkingHost",
				$"Scene object parking on: {slotCapacity} slots; scene-placed objects wake {Settings.WakeCells} observer cells " +
				$"({Settings.GridCellSize} m) from a player and park beyond {Settings.ParkCells} after {Settings.ParkDelaySeconds:F0} s with nobody near.");

			// Scenes loaded before parking could start (or before it followed loads) join now.
			for (int i = 0; i < UnitySceneManager.sceneCount; i++)
			{
				QueueScene(UnitySceneManager.GetSceneAt(i));
			}
			return true;
		}

		private bool MakeOrFind(TableSignature signature, out Table table) =>
			tables.TryGetTable(signature, 0, out table) || tables.TryCreateTable(signature, 0, slotCapacity, out table);

		/// <summary>
		/// Starts a pass on the next tick instead of at the end of the interval: a player just arrived (a login, a portal, a
		/// teleport), and the objects around them should start waking now.
		/// </summary>
		public void RequestPassSoon()
		{
			if (Enabled)
			{
				sinceLastPass = Settings.PassIntervalSeconds;
			}
		}

		/// <summary>
		/// Every frame: takes in scenes that finished loading, hands the system a fresh pass when one is due, and carries out
		/// the last pass's wakes and parks under the per-frame budgets.
		/// </summary>
		/// <param name="deltaTime">Seconds since the previous call.</param>
		public void Tick(float deltaTime)
		{
			if (!begun || (!Enabled && !TryStart()))
			{
				return;
			}
			long started = Stopwatch.GetTimestamp();
			// One scene a frame: looking over a scene's objects is a few hundred component searches.
			if (pendingScenes.Count > 0 && !world.IsTicking && Time.frameCount > pendingSince[0] + 1)
			{
				Scene scene = pendingScenes[0];
				pendingScenes.RemoveAt(0);
				pendingSince.RemoveAt(0);
				RegisterScene(scene);
			}
			sinceLastPass += deltaTime;
			if (!State.PassDue && sinceLastPass >= Settings.PassIntervalSeconds)
			{
				FeedPass();
			}
			if (!world.IsTicking)
			{
				Drain();
			}
			long spent = Stopwatch.GetTimestamp() - started;
			hostTicks += spent;
			hostFrames++;
			if (spent > hostWorstTicks)
			{
				hostWorstTicks = spent;
			}
			summaryElapsed += deltaTime;
			if (summaryElapsed >= SummaryIntervalSeconds)
			{
				LogSummary();
			}
		}

		private void FeedPass()
		{
			// Shared with slot parking and the AI LOD pass: refilled here unless it already was this tick.
			viewers.RefreshIfStale();
			State.PassSeconds = sinceLastPass;
			sinceLastPass = 0f;
			State.PassDue = true;
		}

		/// <summary>The server opened a scene (<see cref="NetworkScenes.SceneOpened"/>).</summary>
		private void OnLoadEnd(Scene scene, uint sceneHandle)
		{
			QueueScene(scene);
		}

		private void QueueScene(Scene scene)
		{
			pendingScenes.Add(scene);
			pendingSince.Add(Time.frameCount);
		}

		/// <summary>The server closed a scene (<c>NetworkScenes.SceneClosed</c>): the scene is gone, so only its handle is read.</summary>
		private void OnUnloadEnd(Scene scene, uint sceneHandle)
		{
			ForgetScene(scene.handle);
		}

		/// <summary>
		/// Looks over every network object placed in a loaded scene and takes the parkable ones in, live, with one log line
		/// saying what was found.
		/// </summary>
		private void RegisterScene(Scene scene)
		{
			if (!Enabled || !scene.IsValid() || !scene.isLoaded || scenes.ContainsKey(scene.handle))
			{
				return;
			}
			var entry = new SceneEntry { Scene = scene };
			scenes[scene.handle] = entry;

			rootScratch.Clear();
			scene.GetRootGameObjects(rootScratch);
			sceneObjectScratch.Clear();
			for (int r = 0; r < rootScratch.Count; r++)
			{
				objectScratch.Clear();
				rootScratch[r].GetComponentsInChildren(true, objectScratch);
				sceneObjectScratch.AddRange(objectScratch);
			}
			Array.Clear(verdictCounts, 0, verdictCounts.Length);
			int taken = 0;
			for (int i = 0; i < sceneObjectScratch.Count; i++)
			{
				NetworkSystemObject networkObject = sceneObjectScratch[i];
				if (networkObject == null)
				{
					continue;
				}
				SceneObjectVerdict verdict = Inspect(networkObject, out int parkable);
				verdictCounts[(int)verdict]++;
				if (verdict != SceneObjectVerdict.Parkable)
				{
					continue;
				}
				if (entry.Partition < 0)
				{
					entry.Partition = viewers.Acquire(scene);
				}
				if (AllocateLive(networkObject, entry.Partition, parkable))
				{
					taken++;
				}
			}
			Registered += taken;
			if (sceneObjectScratch.Count > 0)
			{
				LogRegistration(scene, entry.Partition, sceneObjectScratch.Count, taken);
			}
			rootScratch.Clear();
			objectScratch.Clear();
			sceneObjectScratch.Clear();
			behaviourScratch.Clear();
		}

		/// <summary>What is on <paramref name="networkObject"/>, judged by the rules; fills the parkable scratch.</summary>
		/// <remarks>
		/// <see cref="SceneObjectTraits.IgnoresManagerConditions"/> is never set here: a parked object stays streamed
		/// whatever its conditions say.
		/// </remarks>
		private SceneObjectVerdict Inspect(NetworkSystemObject networkObject, out int parkable)
		{
			Transform parent = networkObject.transform.parent;
			SceneObjectTraits traits = new SceneObjectTraits
			{
				IsSceneObject = networkObject.IsSceneObject,
				IsSpawned = IsSpawned(networkObject),
				IsGlobal = networkObject.IsGlobal,
				IsNested = parent != null && parent.GetComponentInParent<NetworkSystemObject>(true) != null,
			};
			parkable = 0;
			behaviourScratch.Clear();
			networkObject.GetComponentsInChildren(true, behaviourScratch);
			for (int i = 0; i < behaviourScratch.Count; i++)
			{
				MonoBehaviour behaviour = behaviourScratch[i];
				if (behaviour == null)
				{
					continue;
				}
				if (behaviour is NetworkSystemObject other)
				{
					traits.HoldsNetworkObjects |= !ReferenceEquals(other, networkObject);
					continue;
				}
				if (behaviour is NetworkInterestObject)
				{
					continue;
				}
				traits.Behaviours++;
				if (behaviour is IParkableSceneBehaviour willing)
				{
					if (traits.Parkable < MaxBehavioursPerObject)
					{
						parkableScratch[traits.Parkable] = willing;
					}
					traits.Parkable++;
				}
			}
			SceneObjectVerdict verdict = SceneObjectParkingRules.Classify(traits, MaxBehavioursPerObject);
			if (verdict == SceneObjectVerdict.TooManyBehaviours)
			{
				slots.CountRefusal();
			}
			parkable = Math.Min(traits.Parkable, MaxBehavioursPerObject);
			return verdict;
		}

		private void LogRegistration(Scene scene, int partition, int found, int taken)
		{
			var line = new StringBuilder(256);
			line.Append("Scene object parking: ").Append(scene.name).Append(" #").Append(partition)
				.Append(": ").Append(taken).Append(" of ").Append(found).Append(" network objects may park");
			for (int v = 1; v < verdictCounts.Length; v++)
			{
				if (verdictCounts[v] > 0)
				{
					line.Append(", ").Append(verdictCounts[v]).Append(' ').Append(((SceneObjectVerdict)v).ToString());
				}
			}
			int refused = verdictCounts[(int)SceneObjectVerdict.Parkable] - taken;
			if (refused > 0)
			{
				line.Append(", ").Append(refused).Append(" refused a slot (capacity ").Append(slotCapacity).Append(')');
			}
			Log.Info("SceneObjectParkingHost", line.ToString());
		}

		private bool AllocateLive(NetworkSystemObject networkObject, int partition, int parkable)
		{
			// Tables never change mid-phase.
			if (world.IsTicking || liveTable.Count >= liveTable.Capacity)
			{
				slots.CountRefusal();
				return false;
			}
			int slot = slots.Take();
			if (slot < 0)
			{
				return false;
			}
			Entity entity = world.Create();
			if (!tables.Insert(entity, liveTable))
			{
				world.Destroy(entity);
				slots.Return(slot);
				slots.CountRefusal();
				return false;
			}
			Vector3 at = networkObject.transform.position;
			int cx = SceneObjectParkingRules.GridCell(at.x, Settings.GridCellSize);
			int cz = SceneObjectParkingRules.GridCell(at.z, Settings.GridCellSize);
			tables.Get<SceneObjectSlot>(entity) = new SceneObjectSlot { Id = slot, Partition = partition };
			tables.Get<SceneObjectCell>(entity) = new SceneObjectCell { X = cx, Z = cz };
			tables.Get<LiveSceneObject>(entity) = default;
			State.SlotEntities[slot] = entity;
			State.Live.Set(slot, cx, cz, partition);
			objects[slot] = networkObject;
			partitions[slot] = partition;
			behaviourCounts[slot] = parkable;
			Array.Copy(parkableScratch, 0, behaviours, slot * MaxBehavioursPerObject, parkable);
			Array.Clear(parkableScratch, 0, parkableScratch.Length);
			return true;
		}

		private void FreeSlot(int slot)
		{
			if (!slots.Return(slot))
			{
				return;
			}
			State.Parked.Remove(slot);
			State.Live.Remove(slot);
			objects[slot] = null;
			Array.Clear(behaviours, slot * MaxBehavioursPerObject, MaxBehavioursPerObject);
			behaviourCounts[slot] = 0;
			Entity entity = State.SlotEntities[slot];
			State.SlotEntities[slot] = Entity.Null;
			if (world.IsTicking)
			{
				world.Commands.Destroy(entity);
			}
			else
			{
				world.Destroy(entity);
			}
		}

		/// <summary>Drops every slot of a scene instance that unloaded; its objects went with it.</summary>
		private void ForgetScene(SceneHandle handle)
		{
			for (int i = pendingScenes.Count - 1; i >= 0; i--)
			{
				if (pendingScenes[i].handle == handle)
				{
					pendingScenes.RemoveAt(i);
					pendingSince.RemoveAt(i);
				}
			}
			if (!scenes.TryGetValue(handle, out SceneEntry entry))
			{
				return;
			}
			scenes.Remove(handle);
			if (!Enabled || entry.Partition < 0)
			{
				return;
			}
			for (int slot = 0; slot < slotCapacity; slot++)
			{
				if (slots.IsInUse(slot) && partitions[slot] == entry.Partition)
				{
					FreeSlot(slot);
				}
			}
			viewers.Release(entry.Scene);
		}

		/// <summary>On a frame between updates: more of the last pass's wakes and parks, within the frame's budgets.</summary>
		public void DrainBetweenPasses()
		{
			if (!Enabled || world.IsTicking ||
				(State.Passes == drainedPass && wakeCursor >= State.WakeCount && parkCursor >= State.ParkCount))
			{
				return;
			}
			long started = Stopwatch.GetTimestamp();
			Drain();
			long spent = Stopwatch.GetTimestamp() - started;
			hostTicks += spent;
			hostFrames++;
			if (spent > hostWorstTicks)
			{
				hostWorstTicks = spent;
			}
		}

		private void Drain()
		{
			if (State.Passes != drainedPass)
			{
				drainedPass = State.Passes;
				wakeCursor = 0;
				parkCursor = 0;
			}
			long now = Stopwatch.GetTimestamp();
			FrameBudget wakeBudget = new FrameBudget(WakesPerFrame, FrameBudget.TicksFor(WakeBudgetMilliseconds), now);
			while (wakeCursor < State.WakeCount && wakeBudget.MayStart(now))
			{
				if (TryWake(State.WakeQueue[wakeCursor++]))
				{
					wakeBudget.Spent();
				}
				now = Stopwatch.GetTimestamp();
			}
			FrameBudget parkBudget = new FrameBudget(ParksPerFrame, FrameBudget.TicksFor(ParkBudgetMilliseconds), now);
			while (parkCursor < State.ParkCount && parkBudget.MayStart(now))
			{
				if (TryPark(State.ParkQueue[parkCursor++]))
				{
					parkBudget.Spent();
				}
				now = Stopwatch.GetTimestamp();
			}
		}

		private bool TryWake(SceneObjectWake wake)
		{
			int slot = wake.Slot;
			if (!slots.IsInUse(slot) || State.SlotEntities[slot] != wake.Entity ||
				!tables.TryGetLocation(wake.Entity, out Table table, out _) || table != parkedTable)
			{
				return false;
			}
			NetworkSystemObject networkObject = objects[slot];
			if (networkObject == null || !IsSpawned(networkObject) || networkObject.gameObject.activeSelf)
			{
				/* Destroyed or despawned without its scene's unload reaching us, or activated by something else: no longer
				 * parking's to wake. */
				Lost++;
				FreeSlot(slot);
				return false;
			}
			if (liveTable.Count >= liveTable.Capacity)
			{
				WakesRefused++;
				return false;
			}
			RestoreCarrierState(slot, wake.Entity);
			if (!TryActivate(networkObject))
			{
				WakesRefused++;
				return false;
			}
			State.Parked.Remove(slot);
			tables.Move(wake.Entity, liveTable);
			tables.Get<LiveSceneObject>(wake.Entity) = default;
			SceneObjectCell cell = tables.Get<SceneObjectCell>(wake.Entity);
			State.Live.Set(slot, cell.X, cell.Z, partitions[slot]);
			Wakes++;
			return true;
		}

		private void RestoreCarrierState(int slot, Entity entity)
		{
			if (!tables.TryGetLocation(entity, out Table table, out int row) || table != parkedTable)
			{
				return;
			}
			ParkedSceneObject parked = table.Column<ParkedSceneObject>()[row];
			if (parked.Carrier < 0 || parked.Carrier >= behaviourCounts[slot])
			{
				return;
			}
			IParkableSceneBehaviour carrier = behaviours[slot * MaxBehavioursPerObject + parked.Carrier];
			if (carrier != null && carrier.RestoreParkedState(parked.State))
			{
				StateRestores++;
			}
		}

		private bool TryPark(Entity entity)
		{
			if (!tables.TryGetLocation(entity, out Table table, out int row) || table != liveTable)
			{
				return false;
			}
			int slot = table.Column<SceneObjectSlot>()[row].Id;
			if (!slots.IsInUse(slot) || State.SlotEntities[slot] != entity)
			{
				return false;
			}
			NetworkSystemObject networkObject = objects[slot];
			if (networkObject == null || !IsSpawned(networkObject) || !networkObject.gameObject.activeSelf)
			{
				// Destroyed, or despawned or deactivated by something else: parking must never wake what another system took away.
				Lost++;
				FreeSlot(slot);
				return false;
			}
			int first = slot * MaxBehavioursPerObject;
			int count = behaviourCounts[slot];
			for (int i = 0; i < count; i++)
			{
				IParkableSceneBehaviour behaviour = behaviours[first + i];
				if (behaviour != null && !behaviour.CanPark)
				{
					// Not at rest: look again only after another full delay with nobody near.
					table.Column<LiveSceneObject>()[row].FarSeconds = 0f;
					ParksRefusedBusy++;
					return false;
				}
			}
			ParkedSceneObject parked = new ParkedSceneObject { Carrier = -1 };
			for (int i = 0; i < count; i++)
			{
				IParkableSceneBehaviour behaviour = behaviours[first + i];
				if (behaviour != null && behaviour.TryCaptureParkedState(out parked.State))
				{
					parked.Carrier = i;
					break;
				}
			}
			if (!TryDeactivate(networkObject))
			{
				return false;
			}
			State.Live.Remove(slot);
			tables.Move(entity, parkedTable);
			tables.Get<ParkedSceneObject>(entity) = parked;
			SceneObjectCell cell = tables.Get<SceneObjectCell>(entity);
			State.Parked.Set(slot, cell.X, cell.Z, partitions[slot]);
			Parks++;
			return true;
		}

		/// <summary>
		/// Whether the object is spawned on the server: its first system started, or its start accepted for the next tick (its
		/// scene may open a tick before its start runs).
		/// </summary>
		/// <param name="networkObject">The object.</param>
		/// <returns>True while it is spawned, parked or not.</returns>
		private static bool IsSpawned(NetworkSystemObject networkObject) =>
			networkObject.FirstSystem != null && networkObject.FirstSystem.State is NetworkSystemState.Starting or NetworkSystemState.Started;

		/// <summary>
		/// Wakes a parked object: activates its GameObject on the server, so its behaviours' <c>OnEnable</c> put their frame
		/// steps, tick poses and loop steps back. Its systems stayed started and streamed while it was parked.
		/// </summary>
		/// <param name="networkObject">The parked object.</param>
		/// <returns>True when it is active now.</returns>
		private static bool TryActivate(NetworkSystemObject networkObject)
		{
			try
			{
				networkObject.gameObject.SetActive(true);
			}
			catch (Exception ex)
			{
				Log.Warning("SceneObjectParkingHost", $"Waking '{networkObject.name}' failed; it stays parked: {ex.Message}");
				return false;
			}
			return networkObject.gameObject.activeSelf;
		}

		/// <summary>
		/// Parks an object: deactivates its GameObject on the server where it stands, and leaves its systems
		/// started: a parked scene object is never despawned.
		/// </summary>
		/// <param name="networkObject">The live object.</param>
		/// <returns>True when it is inactive now.</returns>
		private static bool TryDeactivate(NetworkSystemObject networkObject)
		{
			try
			{
				networkObject.gameObject.SetActive(false);
			}
			catch (Exception ex)
			{
				Log.Warning("SceneObjectParkingHost", $"Parking '{networkObject.name}' failed; it stays in the world: {ex.Message}");
				return false;
			}
			return !networkObject.gameObject.activeSelf;
		}

		/// <summary>
		/// Writes one summary line when anything changed since the last one: totals, per-scene counts, what happened in the
		/// interval, and this host's own main-thread time.
		/// </summary>
		private void LogSummary()
		{
			int parkedNow = ParkedCount, liveNow = LiveCount;
			bool changed = parkedNow != lastParked || liveNow != lastLive || Registered != lastRegistered || Wakes != lastWakes ||
				Parks != lastParks || ParksRefusedBusy != lastBusy || WakesRefused != lastWakesRefused ||
				SlotsRefused != lastSlotsRefused || StateRestores != lastRestores || Lost != lastLost;
			if (changed)
			{
				double msPerTick = 1000.0 / Stopwatch.Frequency;
				summary.Clear();
				summary.Append("Scene object parking: parked ").Append(parkedNow).Append(", live ").Append(liveNow)
					.Append('/').Append(slotCapacity)
					.Append(" | last ").Append(summaryElapsed.ToString("F0")).Append(" s: taken in ").Append(Registered - lastRegistered)
					.Append(", woke ").Append(Wakes - lastWakes).Append(", parked ").Append(Parks - lastParks)
					.Append(", busy ").Append(ParksRefusedBusy - lastBusy)
					.Append(", wake refused ").Append(WakesRefused - lastWakesRefused)
					.Append(", slot refused ").Append(SlotsRefused - lastSlotsRefused)
					.Append(", state restored ").Append(StateRestores - lastRestores)
					.Append(", lost ").Append(Lost - lastLost)
					.Append(" | queues wake ").Append(State.WakeCount).Append(" park ").Append(State.ParkCount)
					.Append(" | host ").Append((hostFrames > 0 ? hostTicks * msPerTick / hostFrames : 0.0).ToString("F3"))
					.Append(" ms/frame avg, ").Append((hostWorstTicks * msPerTick).ToString("F2")).Append(" ms worst");
				AppendPerScene();
				Log.Info("SceneObjectParkingHost", summary.ToString());
			}
			lastParked = parkedNow;
			lastLive = liveNow;
			lastRegistered = Registered;
			lastWakes = Wakes;
			lastParks = Parks;
			lastBusy = ParksRefusedBusy;
			lastWakesRefused = WakesRefused;
			lastSlotsRefused = SlotsRefused;
			lastRestores = StateRestores;
			lastLost = Lost;
			hostTicks = 0;
			hostWorstTicks = 0;
			hostFrames = 0;
			summaryElapsed = 0f;
		}

		private void AppendPerScene()
		{
			int partitionCount = viewers.PartitionCount;
			if (parkedPerPartition.Length < partitionCount)
			{
				parkedPerPartition = new int[partitionCount];
				livePerPartition = new int[partitionCount];
			}
			Array.Clear(parkedPerPartition, 0, partitionCount);
			Array.Clear(livePerPartition, 0, partitionCount);
			CountPerPartition(parkedTable, parkedPerPartition);
			CountPerPartition(liveTable, livePerPartition);
			for (int p = 0; p < partitionCount; p++)
			{
				if (parkedPerPartition[p] + livePerPartition[p] <= 0)
				{
					continue;
				}
				Scene scene = viewers.SceneOf(p);
				summary.Append(" | ").Append(scene.IsValid() ? scene.name : "?").Append(" #").Append(p)
					.Append(": parked ").Append(parkedPerPartition[p]).Append(", live ").Append(livePerPartition[p]);
			}
		}

		private static void CountPerPartition(Table table, int[] counts)
		{
			Span<SceneObjectSlot> slots = table.Column<SceneObjectSlot>();
			for (int i = 0; i < slots.Length; i++)
			{
				int partition = slots[i].Partition;
				if (partition >= 0 && partition < counts.Length)
				{
					counts[partition]++;
				}
			}
		}
	}
}
