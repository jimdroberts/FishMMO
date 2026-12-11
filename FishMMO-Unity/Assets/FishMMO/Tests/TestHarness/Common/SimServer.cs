using System.Collections;
using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// The shared "a real FishNet server, in this process, with no database and no clients"
	/// bootstrap that every simulation scene stands on.
	/// </summary>
	/// <remarks>
	/// It reproduces exactly the three things production's <c>ServerLauncher</c>/<c>Server</c> do
	/// that spawned characters actually depend on — cache the addressable templates (IDs are
	/// assigned by <c>AddToCache</c> and are 0 without it), initialize KCC, start the server
	/// connection — and nothing else. Everything a real server does beyond that is database or
	/// scene-routing work no simulation needs.
	/// </remarks>
	public sealed class SimServer
	{
		public NetworkManager NetworkManager { get; private set; }

		/// <summary>
		/// Boots the server. Yields until it is started; check <see cref="NetworkManager"/> for
		/// null afterwards, which means the boot failed and said why.
		/// </summary>
		/// <param name="manifest">Supplies the NetworkManager prefab and the mock assets to cache.</param>
		/// <param name="parent">Transform to hang the network object off, for tidy cleanup.</param>
		/// <param name="port">Tugboat listen port. Nothing ever connects; it just has to be free.</param>
		/// <param name="configure">Runs on the network object before it wakes: where a test swaps the transport.</param>
		/// <param name="activated">Runs right after it wakes and before the server starts.</param>
		public IEnumerator Boot(CombatSimManifest manifest, Transform parent, ushort port,
			System.Action<GameObject> configure = null, System.Action<GameObject> activated = null)
		{
			if (manifest == null || manifest.NetworkPrefab == null)
			{
				Debug.LogError("[SimServer] No manifest (or no network prefab in it) — run " +
					"FishMMO Dashboard → Core → Maintenance → Generate Combat Sim first; every sim scene shares that manifest.");
				yield break;
			}

			// 1. Templates: the shipped labels, plus the mock content by hand (it is deliberately
			// not addressable-registered, so it never arrives through the labels).
			AddressableLoadProcessor.OnAddressableLoaded += OnAddressableLoaded;
			AddressableLoadProcessor.EnqueueLoad(new List<string>
			{
				"Server_Static_Permanent",
				Constants.SharedStaticLabel,
			});
			AddressableLoadBatch batch = AddressableLoadProcessor.BeginProcessQueue();
			yield return new WaitUntil(() => batch.IsComplete);
			foreach (ScriptableObject asset in manifest.CacheAssets)
			{
				if (asset is ICachedObject cached)
				{
					cached.AddToCache(asset.name);
				}
			}

			// 2. KCC, exactly as Server.cs does it.
			KinematicCharacterSystem.EnsureCreation();
			KinematicCharacterSystem.Settings.AutoSimulation = false;

			// 3. The server itself, from the generator-authored prefab (saved inactive so the
			// port can be set before Awake).
			GameObject netGo = Object.Instantiate(manifest.NetworkPrefab);
			netGo.name = "SimNetwork";
			netGo.transform.SetParent(parent, false);
			configure?.Invoke(netGo);
			Tugboat tugboat = netGo.GetComponent<Tugboat>();
			if (tugboat != null)
			{
				tugboat.SetPort(port);
			}
			NetworkManager = netGo.GetComponent<NetworkManager>();
			ApplyTickRateOverride(netGo);
			netGo.SetActive(true);
			ApplyReplicateQueueOverride(NetworkManager);
			activated?.Invoke(netGo);
			NetworkManager.ServerManager.StartConnection();
			yield return new WaitUntil(() => NetworkManager.ServerManager.Started);
		}

		/// <summary>
		/// Set to a whole number of ticks per second to run every simulation at that rate instead of the network prefab's,
		/// so one test can be compared at two tick rates. Unset (or not a positive number) keeps the prefab's rate.
		/// </summary>
		public const string TickRateVariable = "FISHMMO_SIM_TICK_RATE";

		/// <summary>The rate <see cref="TickRateVariable"/> asks for, or 0 when it asks for none.</summary>
		public static ushort TickRateOverride =>
			ushort.TryParse(System.Environment.GetEnvironmentVariable(TickRateVariable), out ushort rate) && rate > 0 ? rate : (ushort)0;

		/// <summary>Before the network object wakes: the TimeManager reads its rate then.</summary>
		private static void ApplyTickRateOverride(GameObject netGo)
		{
			ushort rate = TickRateOverride;
			if (rate == 0)
			{
				return;
			}
			FishNet.Managing.Timing.TimeManager timeManager = netGo.GetComponent<FishNet.Managing.Timing.TimeManager>();
			if (timeManager == null)
			{
				Debug.LogError($"[SimServer] {TickRateVariable}={rate} asked for, but the network prefab has no TimeManager.");
				return;
			}
			timeManager.SetTickRate(rate);
			Debug.Log($"[SimServer] tick rate {rate} Hz ({TickRateVariable})");
		}

		/// <summary>
		/// With <see cref="TickRateVariable"/> set: the same half second of queued client input at any rate, as the live
		/// scenes hold it (15 at 30 Hz). After the network object wakes, which is when FishNet adds its PredictionManager.
		/// </summary>
		private static void ApplyReplicateQueueOverride(NetworkManager networkManager)
		{
			ushort rate = TickRateOverride;
			FishNet.Managing.Predicting.PredictionManager prediction = rate == 0 || networkManager == null ? null :
				networkManager.GetComponent<FishNet.Managing.Predicting.PredictionManager>();
			if (prediction == null)
			{
				if (rate != 0)
				{
					Debug.LogWarning($"[SimServer] {TickRateVariable}={rate}: no PredictionManager, the replicate queue keeps its default.");
				}
				return;
			}
			prediction.SetMaximumServerReplicates((byte)Mathf.Clamp(Mathf.RoundToInt(rate * 0.5f), 1, 255));
			Debug.Log($"[SimServer] server replicate queue {prediction.GetMaximumServerReplicates()} ({TickRateVariable}={rate})");
		}

		/// <summary>Every clone <see cref="Spawn"/> made, destroyed by <see cref="Shutdown"/>.</summary>
		private readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();

		public void Shutdown()
		{
			AddressableLoadProcessor.OnAddressableLoaded -= OnAddressableLoaded;
			if (NetworkManager != null)
			{
				if (NetworkManager.ServerManager != null)
				{
					NetworkManager.ServerManager.StopConnection(true);
				}
				/* Everything Spawn made, explicitly. Stopping the server does not destroy them (the
				 * characters are root objects and stayed live, labels and colliders included), so each
				 * sim used to leave its cast standing in the next test's scene: colliders a later
				 * query could hit, and bodies in a later capture. */
				foreach (GameObject clone in spawned)
				{
					if (clone != null)
					{
						Object.Destroy(clone);
					}
				}
				spawned.Clear();
				/* Explicit, not left to hierarchy teardown: the manager prefab sets
				 * _dontDestroyOnLoad false, but if that ever regresses FishNet reparents the GO
				 * out of the harness hierarchy and a "destroyed" harness leaves a live manager
				 * behind — which FishNet then treats as the survivor and destroys the NEXT sim's
				 * manager as a duplicate. */
				Object.Destroy(NetworkManager.gameObject);
				NetworkManager = null;
			}
		}

		private static void OnAddressableLoaded(Object addressable)
		{
			if (addressable is ICachedObject cached)
			{
				cached.AddToCache(addressable.name);
			}
		}

		/// <summary>
		/// Instantiates a character prefab under an inactive parent (so the caller can add or
		/// configure components before <c>BaseCharacter.Awake</c> registers behaviours), then
		/// activates and network-spawns it server-owned, the way the server's spawners do.
		/// </summary>
		/// <param name="prefab">The character prefab.</param>
		/// <param name="position">Spawn position.</param>
		/// <param name="rotation">Spawn rotation.</param>
		/// <param name="scene">Scene to spawn into.</param>
		/// <param name="configure">Runs while the clone is still inactive.</param>
		/// <param name="afterActivate">Runs once active but before the network spawn — where
		/// anything that needs a live component but must precede <c>OnStartServer</c> goes
		/// (preparing the NPC brain, which warps the NavMeshAgent, is the example).</param>
		public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation,
			UnityEngine.SceneManagement.Scene scene, System.Action<GameObject> configure = null,
			System.Action<GameObject> afterActivate = null)
		{
			GameObject staging = new GameObject("Staging");
			staging.SetActive(false);
			GameObject clone = Object.Instantiate(prefab, position, rotation, staging.transform);
			configure?.Invoke(clone);
			clone.transform.SetParent(null, true);
			Object.Destroy(staging);

			afterActivate?.Invoke(clone);

			NetworkObject nob = clone.GetComponent<NetworkObject>();
			NetworkManager.ServerManager.Spawn(nob, null, scene);
			spawned.Add(clone);
			return clone;
		}
	}
}
