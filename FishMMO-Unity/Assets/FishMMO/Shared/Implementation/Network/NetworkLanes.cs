using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using FishMMO.Logging;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Managers.Scenes;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// The CoreManagers a scene server splits its scene copies over, so several threads can write the players' state at once.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each scene copy belongs to one lane, with everyone and everything in it: no lane ever needs another lane's objects to
	/// decide what a player is sent. Only the networking is split. The game itself stays one world on the main thread, and its
	/// schedules run once a tick, on the first lane's loop (<see cref="Clock(NetworkLoopManager)"/>).
	/// </para>
	/// <para>
	/// A process that never calls <see cref="Split"/> (every client, the login and world servers, and a scene server set to one
	/// lane) has no lanes: every member here then answers for the one CoreManager it has.
	/// </para>
	/// <para>
	/// <b>Ids repeat between lanes.</b> Each CoreManager numbers its connections and its systems from 1. A map that holds
	/// connections of the whole server is keyed by <see cref="Key(Connection)"/>, and a system Id is looked up in the
	/// CoreManager of the character or connection it came from.
	/// </para>
	/// <para>
	/// <b>Threads.</b> The steps in <see cref="ParallelSteps"/> run for every lane at once, on worker threads and the main one.
	/// Everything else runs on the main thread, lane after lane.
	/// </para>
	/// </remarks>
	public static class NetworkLanes
	{
		/// <summary>The steps every lane runs at once: reading what clients wrote, and writing what they are sent.</summary>
		public const NetworkLoopSteps ParallelSteps = NetworkLoopSteps.LateStateUpdate | NetworkLoopSteps.LateSerialize;

		/// <summary>The most lanes a server may have.</summary>
		public const int MaximumLanes = 16;

		/// <summary>The bits of <see cref="Key(Connection)"/> below the lane's number: far above any connection Id a server reaches.</summary>
		private const int KeyShift = 24;

		/// <summary>One CoreManager with what the server needs of the object that carries it.</summary>
		public sealed class Lane
		{
			/// <summary>Its place among the lanes; the first is 0.</summary>
			public int Index { get; internal set; }

			/// <summary>The manager component.</summary>
			public UnityCoreManager UnityCoreManager { get; internal set; }

			/// <summary>The lane's CoreManager.</summary>
			public CoreManager CoreManager { get; internal set; }

			/// <summary>The component holding the lane's open scenes.</summary>
			public UnitySceneManager SceneManager { get; internal set; }

			/// <summary>Scenes open in it or on their way in (<see cref="NetworkScenes.OpenSceneAsync"/>).</summary>
			public int Scenes { get; internal set; }
		}

		private static Lane[] lanes = Array.Empty<Lane>();

		/// <summary>The CoreManager of each of <see cref="lanes"/>.</summary>
		private static CoreManager[] managers = Array.Empty<CoreManager>();

		/// <summary>The calling thread's lane number plus one, so an untouched thread reads as the first lane.</summary>
		[ThreadStatic]
		private static int currentPlusOne;

		/// <summary>Names the integration's manager for the calling thread (<c>NucleusUnity.SetCurrentCoreManager</c>).</summary>
		private static Action<CoreManager> setCurrentCoreManager;

		private static int mainThreadId;

		/// <summary>True while the parallel steps run.</summary>
		private static volatile bool inParallelStep;

		/// <summary>True once the scene copies are split over several CoreManagers.</summary>
		public static bool IsSplit { get; private set; }

		/// <summary>How many lanes there are; 1 while the process is not split.</summary>
		public static int Count => IsSplit ? lanes.Length : 1;

		/// <summary>Every lane, empty while the process is not split.</summary>
		public static IReadOnlyList<Lane> All => lanes;

		/// <summary>The lane the calling thread works for.</summary>
		public static int Current => currentPlusOne == 0 ? 0 : currentPlusOne - 1;

		/// <summary>True on the thread the game runs on, and wherever the process is not split.</summary>
		public static bool IsMainThread => !IsSplit || Thread.CurrentThread.ManagedThreadId == mainThreadId;

		/// <summary>True while the lanes are read or written at once. Nothing may change what they share then.</summary>
		public static bool InParallelStep => inParallelStep;

		#region Setting up

		/// <summary>
		/// Whether this build's Nucleus integration can serve several CoreManagers, readied for it when it can.
		/// </summary>
		/// <remarks>
		/// The integration as it ships serves one. The two members needed are looked up by name, so FishMMO builds against
		/// either, and a server on the integration as shipped runs in one lane.
		/// </remarks>
		/// <param name="reason">Why not, when it cannot.</param>
		public static bool TryBeginSessions(out string reason)
		{
			const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
			MethodInfo begin = typeof(NucleusUnity).GetMethod("BeginSessions", flags);
			MethodInfo setCurrent = typeof(NucleusUnity).GetMethod("SetCurrentCoreManager", flags);
			if (begin == null || setCurrent == null || typeof(NucleusUnity).GetMethod("SetDefaultCoreManager", flags) == null)
			{
				reason = "this Nucleus integration serves one CoreManager";
				return false;
			}
			if (!(begin.Invoke(null, null) is bool begun) || !begun)
			{
				reason = "the integration has no CoreManager yet";
				return false;
			}
			setCurrentCoreManager = (Action<CoreManager>)Delegate.CreateDelegate(typeof(Action<CoreManager>), setCurrent);
			FieldInfo spawnPoseReader = typeof(NucleusUnity).GetField("SpawnPoseReader", flags);
			if (spawnPoseReader == null)
			{
				reason = "the integration reads a spawning object's Transform on any thread";
				return false;
			}
			spawnPoseReader.SetValue(null, Delegate.CreateDelegate(spawnPoseReader.FieldType,
				typeof(NetworkLanes).GetMethod(nameof(TryReadSpawnPose), BindingFlags.NonPublic | BindingFlags.Static)));
			reason = null;
			return true;
		}

		/// <summary>
		/// Where an object being spawned for a client stands, while the lanes write at once and no Transform may be read. One the
		/// registry does not have stays where it was linked, which is right for what it does not have: things placed in a scene.
		/// </summary>
		/// <returns>False outside a parallel step: the Transform is read.</returns>
		[UnityEngine.Scripting.Preserve]
		private static bool TryReadSpawnPose(NetworkSystemObject networkObject, ref Vector3 position, ref Quaternion rotation, ref Vector3 scale)
		{
			if (!inParallelStep)
			{
				return false;
			}
			if (ObserverStreamingRegistry.Get(networkObject) is ObserverStreamingEntry entry)
			{
				entry.GetPoseNow(out position, out rotation, out scale);
			}
			return true;
		}

		/// <summary>
		/// Splits the process over <paramref name="unityCoreManagers"/>, the first being the one it started with.
		/// Called once, before any scene is open, after <see cref="TryBeginSessions"/>.
		/// </summary>
		public static void Split(IReadOnlyList<UnityCoreManager> unityCoreManagers)
		{
			if (unityCoreManagers == null || unityCoreManagers.Count < 2)
			{
				return;
			}
			Lane[] made = new Lane[unityCoreManagers.Count];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new Lane
				{
					Index = i,
					UnityCoreManager = unityCoreManagers[i],
					CoreManager = unityCoreManagers[i].CoreManager,
					SceneManager = unityCoreManagers[i].GetComponent<UnitySceneManager>(),
				};
			}
			typeof(NucleusUnity).GetMethod("SetDefaultCoreManager", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { made[0].CoreManager });
			mainThreadId = Thread.CurrentThread.ManagedThreadId;
			FindSharedReceiving();
			Take(made);
			SetCurrentLane(0);
		}

		/// <summary>Test seam: splits over bare CoreManagers, with no Unity component behind them.</summary>
		internal static void SplitForTests(params CoreManager[] coreManagers)
		{
			Lane[] made = new Lane[coreManagers.Length];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new Lane { Index = i, CoreManager = coreManagers[i] };
			}
			mainThreadId = Thread.CurrentThread.ManagedThreadId;
			FindSharedReceiving();
			Take(made);
		}

		private static void Take(Lane[] made)
		{
			managers = Array.ConvertAll(made, lane => lane.CoreManager);
			lanes = made;
			IsSplit = true;
		}

		/// <summary>Forgets the lanes: the server stopped, or a play session began.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Reset()
		{
			IsSplit = false;
			lanes = Array.Empty<Lane>();
			managers = Array.Empty<CoreManager>();
			currentPlusOne = 0;
			setCurrentCoreManager = null;
			startReceivingState = null;
			stopReceivingState = null;
			inParallelStep = false;
			beforeParallel.Clear();
			serialParts.Clear();
			beside.Clear();
			AfterFixedSteps = null;
			BeforeWriting = null;
			foreach (List<IAfterParallelStep> left in afterParallel)
			{
				left.Clear();
			}
			lock (deferred)
			{
				deferred.Clear();
			}
		}

		#endregion

		#region Which lane

		/// <summary>The lane of a CoreManager, or -1 for one that is not a lane (a harness client, a test's).</summary>
		public static int IndexOf(CoreManager coreManager)
		{
			Lane[] all = lanes;
			for (int i = 0; i < all.Length; i++)
			{
				if (ReferenceEquals(all[i].CoreManager, coreManager))
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>The lane of a connection; 0 while the process is not split.</summary>
		public static int LaneOf(Connection connection)
		{
			if (!IsSplit || connection is null)
			{
				return 0;
			}
			int lane = IndexOf(connection.CoreManager);
			return lane < 0 ? 0 : lane;
		}

		/// <summary>The lane whose CoreManager opened a scene.</summary>
		/// <returns>False when no lane did: a scene still loading, or one the process loaded itself, such as the boot scene.</returns>
		public static bool TryGetLane(Scene scene, out int lane)
		{
			lane = 0;
			if (!scene.IsValid())
			{
				return false;
			}
			if (!IsSplit)
			{
				return NetworkScenes.TryGetSceneHandle(scene, out _);
			}
			for (int i = 0; i < lanes.Length; i++)
			{
				if (lanes[i].SceneManager != null && lanes[i].SceneManager.TryGetSceneHandle(scene, out uint sceneHandle) && sceneHandle != NetworkSystem.UnsetSceneHandle)
				{
					lane = i;
					return true;
				}
			}
			return false;
		}

		/// <summary>The network handle of a scene, from whichever lane opened it.</summary>
		internal static bool TryGetSceneHandle(Scene scene, out uint sceneHandle)
		{
			sceneHandle = NetworkSystem.UnsetSceneHandle;
			// A scene no lane opened gets the first lane's answer, the one a server that is not split gives.
			TryGetLane(scene, out int lane);
			return scene.IsValid() && lanes[lane].SceneManager != null && lanes[lane].SceneManager.TryGetSceneHandle(scene, out sceneHandle);
		}

		/// <summary>The CoreManager a scene's objects and players belong to; <paramref name="otherwise"/> when no lane opened it.</summary>
		public static CoreManager ManagerOf(Scene scene, CoreManager otherwise) => IsSplit && TryGetLane(scene, out int lane) ? lanes[lane].CoreManager : otherwise;

		/// <summary>
		/// The CoreManager a scene about to be opened goes to: the lane with the fewest players, and of those the one with the
		/// fewest scenes. <paramref name="otherwise"/> while the process is not split.
		/// </summary>
		public static CoreManager ManagerForNewScene(CoreManager otherwise)
		{
			if (!IsSplit)
			{
				return otherwise;
			}
			Lane best = null;
			int bestPlayers = 0;
			foreach (Lane lane in lanes)
			{
				int players = lane.CoreManager.TransportManager.ActiveConnections.Count;
				// The later of two equals: the first lane's own steps are taken by the main thread alone, so it is filled last.
				if (best == null || players < bestPlayers || (players == bestPlayers && lane.Scenes <= best.Scenes))
				{
					best = lane;
					bestPlayers = players;
				}
			}
			return best.CoreManager;
		}

		/// <summary>Counts a scene into or out of its lane (<see cref="Lane.Scenes"/>).</summary>
		internal static void CountScene(CoreManager coreManager, int change)
		{
			int lane = IndexOf(coreManager);
			if (lane >= 0)
			{
				lanes[lane].Scenes += change;
			}
		}

		/// <summary>The CoreManager the calling thread works for, or <paramref name="otherwise"/> while the process is not split.</summary>
		public static CoreManager CurrentManager(CoreManager otherwise) => IsSplit ? lanes[Current].CoreManager : otherwise;

		/// <summary>The CoreManager of lane <paramref name="lane"/>, or <paramref name="otherwise"/> while the process is not split.</summary>
		public static CoreManager ManagerAt(int lane, CoreManager otherwise) => IsSplit && (uint)lane < (uint)lanes.Length ? lanes[lane].CoreManager : otherwise;

		/// <summary>
		/// The CoreManager the game's own schedules and per-server records hang on: the first lane's for any lane, and any other
		/// CoreManager itself.
		/// </summary>
		public static CoreManager Primary(CoreManager coreManager) => IsSplit && IndexOf(coreManager) > 0 ? lanes[0].CoreManager : coreManager;

		/// <summary>
		/// The loop the game's own schedules run on: the first lane's for any lane's, and any other loop itself.
		/// Every lane is on the same tick.
		/// </summary>
		public static NetworkLoopManager Clock(NetworkLoopManager networkLoopManager)
		{
			if (!IsSplit || networkLoopManager is null)
			{
				return networkLoopManager;
			}
			for (int i = 1; i < lanes.Length; i++)
			{
				if (ReferenceEquals(lanes[i].CoreManager.NetworkLoopManager, networkLoopManager))
				{
					return lanes[0].CoreManager.NetworkLoopManager;
				}
			}
			return networkLoopManager;
		}

		/// <summary>
		/// A connection's Id, made unique over every lane. The Id itself while the process is not split, and for the first lane.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static uint Key(this Connection connection) => IsSplit ? SplitKey(connection) : connection.Id;

		private static uint SplitKey(Connection connection)
		{
			uint id = connection.Id;
			return id == Connection.UnsetId ? id : KeyFor(LaneOf(connection), id);
		}

		/// <summary>The key of connection <paramref name="id"/> in lane <paramref name="lane"/>.</summary>
		public static uint KeyFor(int lane, uint id) => id | ((uint)lane << KeyShift);

		/// <summary>
		/// A started object's system Id, made unique over every lane. The Id itself while the process is not split, and for the first lane.
		/// </summary>
		public static uint Key(this NetworkSystem networkSystem)
		{
			uint id = networkSystem.Id;
			if (!IsSplit || id == NetworkSystem.UnsetId)
			{
				return id;
			}
			int lane = IndexOf(networkSystem.CoreManager);
			return lane <= 0 ? id : KeyFor(lane, id);
		}

		/// <summary>The connection a <see cref="Key(Connection)"/> names.</summary>
		/// <param name="coreManager">The server's CoreManager, asked while the process is not split.</param>
		/// <param name="key">The key.</param>
		/// <param name="connection">The connection.</param>
		public static bool TryGetConnection(CoreManager coreManager, uint key, out Connection connection)
		{
			if (IsSplit)
			{
				int lane = (int)(key >> KeyShift);
				if (lane >= lanes.Length)
				{
					connection = null;
					return false;
				}
				coreManager = lanes[lane].CoreManager;
				key &= (1u << KeyShift) - 1u;
			}
			connection = null;
			return coreManager != null && coreManager.TransportManager.TryGetConnection(key, out connection);
		}

		/// <summary>
		/// Every lane's CoreManager, or only <paramref name="coreManager"/> while the process is not split: what the server
		/// subscribes to or sets up once per CoreManager. Empty for null.
		/// </summary>
		public static IReadOnlyList<CoreManager> Managers(CoreManager coreManager)
		{
			if (IsSplit)
			{
				return managers;
			}
			return coreManager != null ? new[] { coreManager } : Array.Empty<CoreManager>();
		}

		/// <summary>How many clients are connected, over every lane.</summary>
		public static int ConnectionCount(CoreManager coreManager)
		{
			if (!IsSplit)
			{
				return coreManager != null ? coreManager.TransportManager.ActiveConnections.Count : 0;
			}
			int count = 0;
			foreach (Lane lane in lanes)
			{
				count += lane.CoreManager.TransportManager.ActiveConnections.Count;
			}
			return count;
		}

		/// <summary>How many systems are started, over every lane.</summary>
		public static int StartedSystemCount(CoreManager coreManager)
		{
			int count = 0;
			foreach (CoreManager manager in Managers(coreManager))
			{
				count += (int)manager.SystemManager.StartedSystemCount;
			}
			return count;
		}

		/// <summary>Payload bytes the transports were handed since the process started, over every lane.</summary>
		public static long TotalBytesSent(CoreManager coreManager)
		{
			long total = 0;
			foreach (CoreManager manager in Managers(coreManager))
			{
				total += manager.TransportManager.TotalBytesSent;
			}
			return total;
		}

		/// <summary>Payload bytes the transports handed over since the process started, over every lane.</summary>
		public static long TotalBytesReceived(CoreManager coreManager)
		{
			long total = 0;
			foreach (CoreManager manager in Managers(coreManager))
			{
				total += manager.TransportManager.TotalBytesReceived;
			}
			return total;
		}

		/// <summary>Every client connected to any lane.</summary>
		/// <param name="coreManager">The server's CoreManager, asked while the process is not split.</param>
		public static IEnumerable<Connection> Connections(CoreManager coreManager)
		{
			if (!IsSplit)
			{
				return coreManager != null ? coreManager.TransportManager.ActiveConnections : (IEnumerable<Connection>)Array.Empty<Connection>();
			}
			return SplitConnections();
		}

		private static IEnumerable<Connection> SplitConnections()
		{
			foreach (Lane lane in lanes)
			{
				foreach (Connection connection in lane.CoreManager.TransportManager.ActiveConnections)
				{
					yield return connection;
				}
			}
		}

		/// <summary>The recipients of one message in one lane (<see cref="SendMessage"/>).</summary>
		private static readonly HashSet<Connection> laneRecipients = new HashSet<Connection>();

		/// <summary>
		/// Sends one message to clients of any lane, written once for each lane that has any of them. Split servers only;
		/// main thread only.
		/// </summary>
		public static void SendMessage<T>(Channel channel, T message, IReadOnlyCollection<Connection> connections) where T : struct, IMessage
		{
			foreach (Lane lane in lanes)
			{
				laneRecipients.Clear();
				foreach (Connection connection in connections)
				{
					if (connection != null && ReferenceEquals(connection.CoreManager, lane.CoreManager))
					{
						laneRecipients.Add(connection);
					}
				}
				if (laneRecipients.Count > 0)
				{
					lane.CoreManager.ServerManager.SendMessage(channel, message, laneRecipients);
				}
			}
			laneRecipients.Clear();
		}

		#endregion

		#region Working for a lane

		/// <summary>Returns the calling thread to the lane it worked for. See <see cref="Enter(int)"/>.</summary>
		public readonly struct Scope : IDisposable
		{
			private readonly int previousPlusOne;
			private readonly bool entered;

			internal Scope(int previousPlusOne)
			{
				this.previousPlusOne = previousPlusOne;
				entered = true;
			}

			/// <inheritdoc/>
			public void Dispose()
			{
				if (entered)
				{
					SetCurrentLane(previousPlusOne == 0 ? 0 : previousPlusOne - 1);
				}
			}
		}

		/// <summary>
		/// The calling thread works for a lane until the scope is disposed: an object that wakes outside every network scene
		/// (one taken from the pool, before it is moved to its scene) belongs to that lane.
		/// </summary>
		public static Scope Enter(int lane)
		{
			if (!IsSplit)
			{
				return default;
			}
			Scope scope = new Scope(currentPlusOne);
			SetCurrentLane(lane);
			return scope;
		}

		/// <summary>Works for the lane of a scene. The calling thread's lane stays when no lane opened it.</summary>
		public static Scope Enter(Scene scene) => IsSplit && TryGetLane(scene, out int lane) ? Enter(lane) : default;

		/// <summary>Works for the lane of a CoreManager. The calling thread's lane stays when it is not a lane.</summary>
		public static Scope Enter(CoreManager coreManager)
		{
			if (!IsSplit)
			{
				return default;
			}
			int lane = IndexOf(coreManager);
			return lane < 0 ? default : Enter(lane);
		}

		/// <summary>The calling thread works for a lane from here on. Called by the driver; anything else uses <see cref="Enter(int)"/>.</summary>
		public static void SetCurrentLane(int lane)
		{
			currentPlusOne = lane + 1;
			setCurrentCoreManager?.Invoke(lanes[lane].CoreManager);
		}

		#endregion

		#region Schedules

		/// <summary>
		/// The callbacks that take a turn in a step of <see cref="ParallelSteps"/>, in the order they joined.
		/// The driver runs them on the main thread just before that step.
		/// </summary>
		private static readonly List<INetworkLoopStepCallback> beforeParallel = new List<INetworkLoopStepCallback>();

		/// <summary>What joined the loop in place of a callback that also takes a parallel step: its other steps.</summary>
		private static readonly Dictionary<INetworkLoopStepCallback, SerialPart> serialParts = new Dictionary<INetworkLoopStepCallback, SerialPart>();

		/// <summary>A callback without its turns in <see cref="ParallelSteps"/>.</summary>
		private sealed class SerialPart : INetworkLoopStepCallback
		{
			private readonly INetworkLoopStepCallback callback;

			public SerialPart(INetworkLoopStepCallback callback)
			{
				this.callback = callback;
			}

			public NetworkLoopSteps GetNetworkLoopSteps() => callback.GetNetworkLoopSteps() & ~ParallelSteps;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => callback.OnNetworkLoopStep(networkLoopStep, stepDelta);
		}

		/// <summary>
		/// Joins a loop's steps. On a lane the callback joins the clock, and its turns in <see cref="ParallelSteps"/> are taken
		/// on the main thread before the lanes start the step; otherwise this is
		/// <see cref="NetworkLoopManager.RegisterNetworkLoopStepCallbacks"/>.
		/// </summary>
		public static void Register(NetworkLoopManager networkLoopManager, INetworkLoopStepCallback callback)
		{
			NetworkLoopManager clock = Clock(networkLoopManager);
			if (!IsSplit || !ReferenceEquals(clock, lanes[0].CoreManager.NetworkLoopManager) || (callback.GetNetworkLoopSteps() & ParallelSteps) == 0)
			{
				clock.RegisterNetworkLoopStepCallbacks(callback);
				return;
			}
			if (serialParts.ContainsKey(callback))
			{
				return;
			}
			SerialPart serial = new SerialPart(callback);
			serialParts.Add(callback, serial);
			beforeParallel.Add(callback);
			if (serial.GetNetworkLoopSteps() != 0)
			{
				clock.RegisterNetworkLoopStepCallbacks(serial);
			}
		}

		/// <summary>Leaves the steps joined with <see cref="Register"/>.</summary>
		public static void Unregister(NetworkLoopManager networkLoopManager, INetworkLoopStepCallback callback)
		{
			if (networkLoopManager is null)
			{
				return;
			}
			if (IsSplit && serialParts.Remove(callback, out SerialPart serial))
			{
				// Emptied rather than removed: this may be called from a turn of the list itself.
				int index = beforeParallel.IndexOf(callback);
				if (index >= 0)
				{
					beforeParallel[index] = null;
				}
				if (serial.GetNetworkLoopSteps() != 0)
				{
					Clock(networkLoopManager).UnregisterNetworkLoopStepCallbacks(serial);
				}
				return;
			}
			Clock(networkLoopManager).UnregisterNetworkLoopStepCallbacks(callback);
		}

		/// <summary>
		/// Raised on the main thread each tick as the last thing before the lanes write what their players are sent: what the
		/// writing reads of Unity or of the whole server is gathered here. Nobody listens while the process is not split.
		/// </summary>
		public static event Action BeforeWriting;

		/// <summary>Runs the turns of a parallel step that belong on the main thread. Called by the driver before the step.</summary>
		/// <param name="isTickFrame">False on a frame no tick is written on.</param>
		public static void RunBeforeParallel(NetworkLoopSteps networkLoopStep, StepDelta stepDelta, bool isTickFrame)
		{
			bool gaps = false;
			// One that joins during the pass takes its first turn on the next one, as on a loop.
			int count = beforeParallel.Count;
			for (int i = 0; i < count; i++)
			{
				INetworkLoopStepCallback callback = beforeParallel[i];
				if (callback == null)
				{
					gaps = true;
					continue;
				}
				if ((callback.GetNetworkLoopSteps() & networkLoopStep) == 0)
				{
					continue;
				}
				try
				{
					callback.OnNetworkLoopStep(networkLoopStep, stepDelta);
				}
				catch (Exception exception)
				{
					Log.Error("NetworkLanes", $"{callback.GetType().Name} failed in {networkLoopStep}: {exception}");
				}
			}
			if (gaps)
			{
				beforeParallel.RemoveAll(callback => callback == null);
			}
			if (isTickFrame && networkLoopStep == NetworkLoopSteps.LateSerialize)
			{
				try
				{
					BeforeWriting?.Invoke();
				}
				catch (Exception exception)
				{
					Log.Error("NetworkLanes", $"Preparing the lanes' writing failed: {exception}");
				}
			}
		}

		#endregion

		#region Receiving at once

		/// <summary>
		/// Fewer clients than this are read lane after lane on the main thread: waking the other threads would cost more. Below it
		/// their input is read there too.
		/// </summary>
		public static int SharedFrom { get; set; } = 64;

		/// <summary>True while enough clients are connected for the lanes to read what they sent at once.</summary>
		public static bool IsReadingShared => IsSplit && ConnectionCount(null) >= SharedFrom;

		private static Action startReceivingState;
		private static Func<bool> stopReceivingState;

		[ThreadStatic]
		private static bool receivesStateOnly;
		[ThreadStatic]
		private static bool keptEvents;

		/// <summary>
		/// True while the calling thread reads a lane's transports beside the others. A transport then hands over only packets that
		/// run no code of the game: unreliable ones from a client that is already streamed (<see cref="IsPlainState"/>). Everything
		/// else (clients that join or leave, reliable messages) it keeps, and says so with <see cref="NoteKept"/>: the main thread
		/// reads that lane again as soon as the others are done.
		/// </summary>
		public static bool ReceivesStateOnly => receivesStateOnly;

		/// <summary>Whether reading a packet runs no code of the game, so it may be read on any thread.</summary>
		public static bool IsPlainState(Connection connection, Channel channel) =>
			channel == Channel.Unreliable && connection.IsAuthenticated && connection.CanReceiveState;

		/// <summary>
		/// Whether everyone on a lane is streamed and stays. A client that joins or is being removed has the engine raise events as
		/// the lane is read, so its lane is read by the main thread alone.
		/// </summary>
		public static bool IsLaneSettled(int lane)
		{
			foreach (Connection connection in lanes[lane].CoreManager.TransportManager.ActiveConnections)
			{
				if (!connection.IsAuthenticated || !connection.CanReceiveState || connection.IsKickPending)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The transport being read keeps something for the main thread.</summary>
		public static void NoteKept() => keptEvents = true;

		/// <summary>
		/// Finds out once whether the server's transport can be read beside others (an edit of ours, looked up by name). Without it
		/// every lane is read on the main thread.
		/// </summary>
		private static void FindSharedReceiving()
		{
			Type socket = Type.GetType("Nucleus.Integrations.Unity.Transports.QuicServerSocket, Nucleus.Integrations.Unity.Quic");
			MethodInfo start = socket?.GetMethod("StartReceivingState", BindingFlags.Public | BindingFlags.Static);
			MethodInfo stop = socket?.GetMethod("StopReceivingState", BindingFlags.Public | BindingFlags.Static);
			if (start != null && stop != null)
			{
				startReceivingState = (Action)Delegate.CreateDelegate(typeof(Action), start);
				stopReceivingState = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), stop);
			}
		}

		/// <summary>True when the lanes' transports can be read at once.</summary>
		public static bool CanReceiveShared => startReceivingState != null;

		/// <summary>The calling thread is about to read one lane beside the others. Called by the driver.</summary>
		public static void StartReceivingState()
		{
			receivesStateOnly = true;
			keptEvents = false;
			startReceivingState();
		}

		/// <summary>The calling thread has read its lane. Called by the driver.</summary>
		/// <returns>True when something was kept for the main thread.</returns>
		public static bool StopReceivingState()
		{
			receivesStateOnly = false;
			return stopReceivingState() | keptEvents;
		}

		#endregion

		#region Off the main thread

		/// <summary>What the main thread does while the lanes write (<see cref="Beside"/>).</summary>
		private static readonly List<Action> beside = new List<Action>();

		/// <summary>
		/// Leaves <paramref name="work"/> for the main thread to do while the other threads write what the players are sent, in
		/// the parallel step about to start, rather than wait for them. It may read anything, and must write nothing a lane reads.
		/// </summary>
		/// <returns>False with nothing kept while the process is not split: the caller does it at once.</returns>
		public static bool Beside(Action work)
		{
			if (!IsSplit || inParallelStep)
			{
				return false;
			}
			beside.Add(work);
			return true;
		}

		/// <summary>Does what was left by <see cref="Beside"/>. Called by the driver on the main thread, the other threads already at work.</summary>
		public static void RunBeside()
		{
			for (int i = 0; i < beside.Count; i++)
			{
				try
				{
					beside[i]();
				}
				catch (Exception exception)
				{
					Log.Error("NetworkLanes", $"Work beside the lanes failed: {exception}");
				}
			}
			beside.Clear();
		}

		/// <summary>
		/// What every lane does at once after each tick's last fixed step, which itself is taken lane after lane; null for
		/// nothing. The players' states are recorded here (<c>CharacterPredictionController</c>).
		/// </summary>
		public static ILanePass AfterFixedSteps { get; set; }

		private static readonly Queue<Action> deferred = new Queue<Action>();

		/// <summary>What each lane left to do once the step is over (<see cref="AfterParallel"/>).</summary>
		private static readonly List<IAfterParallelStep>[] afterParallel = MakeAfterParallel();

		private static List<IAfterParallelStep>[] MakeAfterParallel()
		{
			List<IAfterParallelStep>[] made = new List<IAfterParallelStep>[MaximumLanes];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new List<IAfterParallelStep>();
			}
			return made;
		}

		/// <summary>
		/// Keeps <paramref name="action"/> for the main thread, to run as soon as the parallel step under way ends.
		/// </summary>
		/// <returns>
		/// False outside a parallel step, with nothing kept: the caller does it at once. Within one even the main thread waits,
		/// since it is working for one lane beside the others.
		/// </returns>
		public static bool Defer(Action action)
		{
			if (!inParallelStep)
			{
				return false;
			}
			lock (deferred)
			{
				deferred.Enqueue(action);
			}
			return true;
		}

		/// <summary>As <see cref="Defer"/>, for something that knows by itself what is left to do, at no allocation.</summary>
		public static bool AfterParallel(IAfterParallelStep work)
		{
			if (!inParallelStep)
			{
				return false;
			}
			afterParallel[Current].Add(work);
			return true;
		}

		/// <summary>Marks the lanes as running at once. Called by the driver.</summary>
		public static void BeginParallel() => inParallelStep = true;

		/// <summary>Marks the lanes as done, then runs what they left for the main thread. Called by the driver.</summary>
		public static void EndParallel()
		{
			inParallelStep = false;
			for (int lane = 0; lane < afterParallel.Length; lane++)
			{
				List<IAfterParallelStep> left = afterParallel[lane];
				for (int i = 0; i < left.Count; i++)
				{
					try
					{
						left[i].AfterParallelStep();
					}
					catch (Exception exception)
					{
						Log.Error("NetworkLanes", $"{left[i].GetType().Name} failed after a parallel step: {exception}");
					}
				}
				left.Clear();
			}
			while (true)
			{
				Action action;
				lock (deferred)
				{
					if (deferred.Count == 0)
					{
						return;
					}
					action = deferred.Dequeue();
				}
				try
				{
					action();
				}
				catch (Exception exception)
				{
					Log.Error("NetworkLanes", $"Work left by a lane failed: {exception}");
				}
			}
		}

		#endregion
	}

	/// <summary>Work split by lane, done by every lane at once between two steps (<see cref="NetworkLanes.AfterFixedSteps"/>).</summary>
	public interface ILanePass
	{
		/// <summary>False when no lane has anything to do, so no thread is woken.</summary>
		bool HasWork { get; }

		/// <summary>One lane's part, on whichever thread took it: as in a parallel step, nothing shared may change.</summary>
		void RunLane(int lane);

		/// <summary>The rest, on the main thread once every lane is done.</summary>
		void Finish();
	}

	/// <summary>Something with work left by a parallel step, done on the main thread as the step ends (<see cref="NetworkLanes.AfterParallel"/>).</summary>
	public interface IAfterParallelStep
	{
		/// <summary>Does the work. May be called more than once for one step.</summary>
		void AfterParallelStep();
	}
}
