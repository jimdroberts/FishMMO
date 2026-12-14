using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Database.Data;
using FishMMO.Server.Core;
using FishMMO.Server.Core.Collections;
using FishMMO.Server.Core.World.WorldServer;

namespace FishMMO.Server.Implementation.World.WorldServer
{
	/// <summary>
	/// Runtime data container for WorldSceneSystem state.
	/// Stores mutable state separate from the system logic.
	/// </summary>
	public class WorldSceneSystemRuntimeData : RuntimeDataContainer, IWorldSceneSystemRuntimeData
	{
		/// <summary>
		/// Atomic flag indicating whether queue processing is active.
		/// Used with Interlocked operations to prevent concurrent queue processing.
		/// </summary>
		private int isProcessingQueue;

		/// <summary>
		/// Atomically attempts to begin queue processing.
		/// </summary>
		/// <returns><c>true</c> if processing was started; otherwise <c>false</c>.</returns>
		public bool TryBeginProcessing()
		{
			return Interlocked.CompareExchange(ref isProcessingQueue, 1, 0) == 0;
		}

		/// <summary>
		/// Atomically ends queue processing.
		/// </summary>
		public void EndProcessing()
		{
			Interlocked.Exchange(ref isProcessingQueue, 0);
		}
		/// <summary>
		/// Rate in seconds at which the wait queue is processed.
		/// </summary>
		public float WaitQueueRateSeconds { get; set; }
		/// <summary>
		/// Time remaining until the next waiting queue sweep.
		/// </summary>
		public float NextWaitingQueueSweep { get; set; }
		/// <summary>
		/// Time remaining until the next debounce entry cleanup sweep.
		/// </summary>
		public float NextDebounceCleanup { get; set; }

		/// <summary>
		/// Per-account debounce tracker for world-scene instance lookups.
		/// </summary>
		public ExpiringKeyTracker<string> InstanceLookupDebounce { get; set; }

		/// <summary>
		/// When each client entered a world-scene waiting queue, on <see cref="MonotonicClock"/>.
		/// The queue TTL is measured from it.
		/// </summary>
		/// <remarks>
		/// A duration, so not the wall clock: on <c>DateTime.UtcNow</c> a host clock stepped forward
		/// aged every waiting connection at once and the next purge sweep emptied the queue.
		/// </remarks>
		public Dictionary<int, double> WaitingQueueEnteredAtByClientId { get; set; }

		/// <summary>
		/// Cache of <c>FetchAvailableAsync</c> results keyed by scene name.
		/// Entries expire after a configurable TTL to reduce database polling.
		/// </summary>
		public TimedCache<string, IReadOnlyList<SceneData>> AvailableSceneCache { get; set; }

		/// <summary>
		/// Cache of scene server addresses keyed by scene server ID.
		/// Addresses change infrequently, so a longer TTL is appropriate.
		/// </summary>
		public TimedCache<long, ushort> SceneServerAddressCache { get; set; }

		/// <summary>
		/// Characters each scene server last reported (its pulse), read with its address. Lets a pass that found the address
		/// cached still apply the per-server player cap; at most one address-cache lifetime old.
		/// </summary>
		public System.Collections.Concurrent.ConcurrentDictionary<long, int> SceneServerCharacters { get; } = new System.Collections.Concurrent.ConcurrentDictionary<long, int>();

		/// <summary>
		/// Whether each scene server last reported its admission closed (its load brake), read with its address and kept
		/// beside <see cref="SceneServerCharacters"/> for the same reason. A server not in here is open.
		/// </summary>
		public System.Collections.Concurrent.ConcurrentDictionary<long, bool> SceneServerAdmissionClosed { get; } = new System.Collections.Concurrent.ConcurrentDictionary<long, bool>();

		/// <summary>
		/// Cached total character count across all scenes for this world server.
		/// Used by <c>UpdateConnectionCountAsync</c> to avoid re-fetching all scene rows every cycle.
		/// </summary>
		public int CachedSceneCharacterCount { get; set; }

		/// <summary>
		/// When <see cref="CachedSceneCharacterCount"/> was last read, on <see cref="MonotonicClock"/>;
		/// negative infinity when it never has been.
		/// </summary>
		public double CachedSceneCharacterCountAt { get; set; }

		/// <summary>
		/// Reference to the world server authenticator for login/authentication events.
		/// </summary>
		public WorldServerAuthenticator LoginAuthenticator { get; set; }

		/// <summary>
		/// Time remaining until the next wait queue update.
		/// </summary>
		public float NextWaitQueueUpdate { get; set; }

		/// <summary>
		/// Time remaining until the next scene-routing queue position broadcast.
		/// </summary>
		public float NextQueuePositionUpdate { get; set; }

		/// <summary>
		/// Initializes the runtime data once. Called when the data container is first set up.
		/// </summary>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			EndProcessing();
			WaitQueueRateSeconds = 2.0f;
			NextWaitingQueueSweep = 0.0f;
			NextDebounceCleanup = 0.0f;
			LoginAuthenticator = null;
			NextWaitQueueUpdate = 0.0f;
			NextQueuePositionUpdate = 0.0f;
			InstanceLookupDebounce = new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);
			WaitingQueueEnteredAtByClientId = new Dictionary<int, double>();
			AvailableSceneCache = new TimedCache<string, IReadOnlyList<SceneData>>(StringComparer.OrdinalIgnoreCase);
			SceneServerAddressCache = new TimedCache<long, ushort>();
			CachedSceneCharacterCount = 0;
			CachedSceneCharacterCountAt = double.NegativeInfinity;
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <summary>
		/// Clears the runtime data. Called when resetting state between sessions.
		/// </summary>
		public override void Clear()
		{
			EndProcessing();
			WaitQueueRateSeconds = 2.0f;
			NextWaitingQueueSweep = 0.0f;
			NextDebounceCleanup = 0.0f;
			LoginAuthenticator = null;
			NextWaitQueueUpdate = 0.0f;
			NextQueuePositionUpdate = 0.0f;
			InstanceLookupDebounce?.Clear();
			WaitingQueueEnteredAtByClientId?.Clear();
			AvailableSceneCache?.Clear();
			SceneServerAddressCache?.Clear();
			CachedSceneCharacterCount = 0;
			CachedSceneCharacterCountAt = double.NegativeInfinity;
		}

		/// <summary>
		/// Deinitializes the runtime data. Called when shutting down the server.
		/// </summary>
		protected override void OnDeinitialize()
		{
			Clear();
			InstanceLookupDebounce = null;
			WaitingQueueEnteredAtByClientId = null;
			AvailableSceneCache?.Clear();
			AvailableSceneCache = null;
			SceneServerAddressCache?.Clear();
			SceneServerAddressCache = null;
		}
	}
}