#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Server.Implementation;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Collision;
using FishNet.Component.Prediction;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Observing;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Observing;
using FishNet.Transporting.Tugboat;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// One scripted fight between players on a real server with no clients, written down: every hit, heal, buff and death in
	/// order, each player's state after every tick, and the bytes each connection was sent. Two runs of the same settings
	/// must write the same <see cref="FightTranscript"/>; a change that keeps the game as it was keeps it too.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The players are made as the connected load test makes its own (a real connection, the race's prefab, input queued as
	/// an owner's), but they are mortal, and what they do is a function of the seed, the copy, the player and the tick alone.
	/// Ticks are stepped one per frame by <see cref="Step"/>, never by the clock.
	/// </para>
	/// <para>
	/// Each copy's record stands alone: copies are compared with their own record, never with each other, and the order of
	/// events between copies is not part of the transcript.
	/// </para>
	/// <para>
	/// Players either fight at random (<see cref="Settings.Radius"/> and what follows it) or go through scripted scenes
	/// whose outcome is known (<see cref="Settings.Drills"/>).
	/// </para>
	/// </remarks>
	public sealed partial class FightReplay
	{
		public sealed class Settings
		{
			public int Copies = 1;
			public int PlayersPerCopy = 2;
			public int Ticks = 300;
			public int Seed = 1;
			/// <summary>How far from the middle the players walk, metres.</summary>
			public float Radius = 10f;
			/// <summary>Ticks between one player's casts: from, and up to but not including.</summary>
			public int CastEveryFrom = 20, CastEveryTo = 60;
			/// <summary>What a player joins and rises with, when above zero: a little, so that some die.</summary>
			public float Health;
			/// <summary>Monsters in each copy, with the brains the live server gives them. They attack the players and are attacked.</summary>
			public int NpcsPerCopy;
			/// <summary>
			/// Who sees whom is settled for everybody on every tick. The server spreads that over all its viewers and objects, so
			/// the tick a monster is first seen on depends on the other copies, and its hit pose starts from that tick.
			/// </summary>
			public bool SeeAtOnce;
			/// <summary>The scene server's own settings: Unity Physics motors, motors stepped in a batch, work on the job workers.</summary>
			public bool Live;
			/// <summary>With <see cref="Live"/>: false keeps the same batches on the main thread.</summary>
			public bool Workers = true;
			/// <summary>
			/// The switches this fight is run with, each at its first value, or at its second with <see cref="SecondValues"/>. Set
			/// before the server starts and again after <see cref="Live"/>'s own; put back by <see cref="Shutdown"/>, however the
			/// fight ended.
			/// </summary>
			public IReadOnlyList<FightSwitch> Switches = Array.Empty<FightSwitch>();
			public bool SecondValues;
			/// <summary>Set by a test to turn a server switch on or off once the server runs and before anyone joins.</summary>
			public Action<NetworkManager> Configure;
			/// <summary>
			/// The players go through these scenes instead of fighting at random, each copy beginning at another one, and
			/// <see cref="Ticks"/> is as long as that takes. Needs <see cref="FightDrill.Team"/> players in each copy.
			/// </summary>
			public IReadOnlyList<FightDrill> Drills;
			/// <summary>
			/// The copies are loaded from one scene file, and have its terrain and baked props, so with <see cref="Live"/> they
			/// share one static collision world as the live server's copies do. Without it each is made empty and has its own.
			/// </summary>
			public bool SharedScenery;
			/// <summary>Packets are compressed before they are sent, as on the live server; what is recorded is what went out.</summary>
			public bool Compress;
			/// <summary>How many of <see cref="NpcsPerCopy"/> ride a loop together instead of standing round the fight.</summary>
			public int PatrolRiders;
			/// <summary>
			/// Something listens to <see cref="IBuffController.OnBuffTick"/>, as a client's buff bar does. No live server has a
			/// listener, and with one the buffs take every step the long way: for comparing the two.
			/// </summary>
			public bool HearBuffTicks;
			/// <summary>When set, the raw bytes sent in this tick are kept.</summary>
			public uint KeepTick = uint.MaxValue;
			/// <summary>When set, the first player loses a tenth of a point of health on this tick: proof that a comparison sees it.</summary>
			public uint NudgeHealthAtTick = uint.MaxValue;
		}

		/* The players' timings are held in seconds, so that the same fight can be run at any tick rate: 3, 6 and 45
		 * ticks at 30 Hz, as they were when they were counted in ticks. */
		private const float InputLeadSeconds = 0.1f;
		private const float ViewOffsetSeconds = 0.2f;
		private const float AimAfterCastSeconds = 0.2f;
		private const float ReviveAfterSeconds = 1.5f;
		private const long FirstCharacterId = -1_000_000_000L;
		private uint InputLeadTicks => SecondsToTicks(InputLeadSeconds);
		/// <summary>How far behind the server the players see: what the server rewinds their hits by.</summary>
		private byte ViewOffsetTicks => (byte)Mathf.Min(255u, SecondsToTicks(ViewOffsetSeconds));
		private uint AimAfterCastTicks => SecondsToTicks(AimAfterCastSeconds);
		private uint ReviveAfterTicks => SecondsToTicks(ReviveAfterSeconds);
		private uint SecondsToTicks(float seconds) => (uint)Mathf.Max(1, Mathf.RoundToInt(seconds * (timeManager != null ? timeManager.TickRate : 30)));
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		private sealed class Player
		{
			/// <summary>Its number on its team; one who came later is numbered after everybody else, as its place in the transcript.</summary>
			public int Copy, Number;
			public NetworkConnection Connection;
			public NetworkObject Instance;
			public IPlayerCharacter Character;
			public ICharacterDamageController Damage;
			public ICharacterAttributeController Attributes;
			public AbilityController Casting;
			public CharacterPredictionController Prediction;
			public ReplicateInjector<CharacterReplicateData> Input;
			public System.Random Script;
			public readonly List<Ability> Attacks = new List<Ability>();
			public int NextAttack;
			public uint NextCastTick, AimUntilTick, RetargetTick, ReviveTick;
			public ICharacter Opponent;
			public Vector3 Target;
			public IBuffController Buffs;
			public Action Interrupted;
			/// <summary>What was seen after the last tick, to tell what changed in the next.</summary>
			public long LastCast;
			public readonly SortedDictionary<int, SeenBuff> SeenBuffs = new SortedDictionary<int, SeenBuff>();
			public readonly List<SeenObject> SeenObjects = new List<SeenObject>();
			public int ObjectsSeen;
			/// <summary>In a drill: the casts asked of it, and where it was put.</summary>
			public readonly List<DrillCast> Casts = new List<DrillCast>();
			public Vector3 Mark;
			public bool OnMark;
		}

		private sealed class Monster
		{
			public int Copy, Number;
			public NPC Npc;
			public AIController Brain;
			public ICharacterDamageController Damage;
			public bool Gone;
		}

		private readonly List<Monster> monsters = new List<Monster>();
		private readonly Dictionary<ICharacter, Monster> monsterByCharacter = new Dictionary<ICharacter, Monster>();
		private AIBrainHost brains;
		private NavMeshDataInstance navMesh;

		private readonly SimServer server = new SimServer();
		private readonly List<Player> players = new List<Player>();
		private readonly Dictionary<ICharacter, Player> byCharacter = new Dictionary<ICharacter, Player>();
		private readonly List<Scene> scenes = new List<Scene>();
		/// <summary>The bodies of players who left, waiting in the pool for another player to take them.</summary>
		private readonly List<NetworkObject> departed = new List<NetworkObject>();
		private readonly FightSwitch.Held switches = new FightSwitch.Held();
		private readonly List<PatrolFormation> patrols = new List<PatrolFormation>();
		private List<RaceTemplate> races;
		private List<AbilityTemplate> roster;
		private int joined;
		/// <summary>Shut down: a scene that finishes loading from now on is not wanted.</summary>
		private bool over;
		private Settings settings;
		private FightTranscript transcript;
		private NetworkManager networkManager;
		private TimeManager timeManager;
		private RecordingTransport transport;
		private FieldInfo elapsedTickTime;
		private MethodInfo tickUpdate, tickLateUpdate;
		private FieldInfo activation, activationSeed, replicateFailed, replicateFailure;

		/// <summary>The finished record; null while the fight runs or when it could not start.</summary>
		public FightTranscript Result { get; private set; }

		/// <summary>Runs the whole fight, one tick a frame, then shuts the server down.</summary>
		public IEnumerator Run(CombatSimManifest manifest, Transform parent, Settings wanted)
		{
			settings = wanted;
			Result = null;
			switches.Keep(wanted.Switches);
			switches.Set(wanted.SecondValues);
			ForgetEarlierFights();
			PinRandomness(wanted.Seed);
			yield return server.Boot(manifest, parent, 0, UseRecordingTransport, StopTheClock);
			networkManager = server.NetworkManager;
			if (networkManager == null)
			{
				yield break;
			}
			transport.KeepTick = wanted.KeepTick;
			// Templates loaded by the boot may have drawn from the generators.
			PinRandomness(wanted.Seed);
			transcript = new FightTranscript(wanted.Copies, wanted.PlayersPerCopy, wanted.NpcsPerCopy, VisitsPerCopy());
			if (wanted.Live)
			{
				UseLiveSettings(wanted.Workers);
				// Some of them may be among the switches.
				switches.Set(wanted.SecondValues);
			}
			if (wanted.SeeAtOnce)
			{
				ObserverStreamingPolicy.SpreadPass = false;
				// Below the least the setter takes: the whole list in one tick.
				typeof(ObserverManager).GetProperty(nameof(ObserverManager.MaximumTimedObserversDuration)).SetValue(networkManager.ObserverManager, 0.001f);
			}
			wanted.Configure?.Invoke(networkManager);
			for (int copy = 0; copy < wanted.Copies; copy++)
			{
				if (wanted.SharedScenery)
				{
					yield return LoadCopy();
				}
				else
				{
					scenes.Add(UnityEngine.SceneManagement.SceneManager.CreateScene($"FightReplay{copy}", new CreateSceneParameters(LocalPhysicsMode.Physics3D)));
				}
				Furnish(scenes[copy]);
			}
			Physics.SyncTransforms();
			yield return null;
			foreach (Scene scene in scenes)
			{
				while (wanted.Live && !MotorCollisionWorlds.Prepare(scene, double.PositiveInfinity))
				{
					yield return null;
				}
			}

			AssertSharedWorld();

			races = PlayableRaces();
			roster = manifest.Roster;
			for (int copy = 0; copy < wanted.Copies; copy++)
			{
				for (int number = 0; number < wanted.PlayersPerCopy; number++)
				{
					float angle = 2f * Mathf.PI * number / wanted.PlayersPerCopy;
					Join(copy, number, OnGround(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (wanted.Radius * 0.6f)));
				}
			}
			if (wanted.NpcsPerCopy > 0)
			{
				BuildNavMesh();
				brains = SimBrains.StartHost(networkManager);
				for (int copy = 0; copy < wanted.Copies; copy++)
				{
					for (int number = 0; number < wanted.NpcsPerCopy; number++)
					{
						AddMonster(manifest.NpcPrefab, copy, number);
					}
				}
			}
			Subscribe(true);
			timeManager.OnPreTick += QueueInputs;
			long workerSteps = MotorStepBatch.ParallelSteps, prepared = TransportManager.OutgoingPrepared;
			int ticks = wanted.Drills != null ? BeginDrills() : wanted.Ticks;
			for (int tick = 0; tick < ticks; tick++)
			{
				yield return null;
				Direct();
				Step();
				RecordState();
			}
			Direct();
			transcript.WorkerSteps = MotorStepBatch.ParallelSteps - workerSteps;
			transcript.PreparedFlushes = TransportManager.OutgoingPrepared - prepared;
			transcript.Sent = transport.Sent;
			transcript.Kept = transport.Kept;
			Result = transcript;
		}

		/// <summary>Undoes everything <see cref="Run"/> made. Safe to call twice, and after a run that failed half way.</summary>
		public void Shutdown()
		{
			over = true;
			try
			{
				Subscribe(false);
				if (timeManager != null)
				{
					timeManager.OnPreTick -= QueueInputs;
				}
				brains?.Stop();
				brains = null;
				monsters.Clear();
				monsterByCharacter.Clear();
				patrols.Clear();
				if (navMesh.valid)
				{
					NavMesh.RemoveNavMeshData(navMesh);
				}
				server.Shutdown();
			}
			finally
			{
				// Whatever else failed, the next test finds the switches as it expects them.
				UsePlainSettings();
				switches.Restore();
				foreach (Player player in players)
				{
					DestroyBody(player.Instance);
				}
				foreach (NetworkObject body in departed)
				{
					DestroyBody(body);
				}
				departed.Clear();
				players.Clear();
				byCharacter.Clear();
				foreach (Scene scene in scenes)
				{
					if (scene.IsValid() && scene.isLoaded)
					{
						UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
					}
				}
				scenes.Clear();
				DestroyScenery();
			}
		}

		private static void DestroyBody(NetworkObject body)
		{
			if (body != null)
			{
				UnityEngine.Object.Destroy(body.gameObject);
			}
		}

		// ── The server ──────────────────────────────────────────────────────────────

		/// <summary>While the network object is inactive: the recording transport in place of the socket, and the live observer rules.</summary>
		private void UseRecordingTransport(GameObject network)
		{
			UnityEngine.Object.DestroyImmediate(network.GetComponent<Tugboat>());
			transport = network.AddComponent<RecordingTransport>();
			var conditions = new List<ObserverCondition>
			{
				Condition("SceneCondition"),
				Condition("ObserverBudgetCondition"),
			};
			ObserverManager observers = network.AddComponent<ObserverManager>();
			HiddenField(typeof(ObserverManager), "_defaultConditions").SetValue(observers, conditions);
		}

		private static ObserverCondition Condition(string type)
		{
			foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:" + type))
			{
				var condition = UnityEditor.AssetDatabase.LoadAssetAtPath<ObserverCondition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
				if (condition != null)
				{
					return condition;
				}
			}
			throw new InvalidOperationException($"No {type} asset was found.");
		}

		/// <summary>Right after the network object wakes: its own loops never run a tick, only <see cref="Step"/> does.</summary>
		private void StopTheClock(GameObject network)
		{
			timeManager = network.GetComponent<TimeManager>();
			foreach (MonoBehaviour behaviour in network.GetComponents<MonoBehaviour>())
			{
				string name = behaviour.GetType().Name;
				if (name == "NetworkReaderLoop" || name == "NetworkWriterLoop")
				{
					behaviour.enabled = false;
				}
			}
			elapsedTickTime = HiddenField(typeof(TimeManager), "_elapsedTickTime");
			tickUpdate = typeof(TimeManager).GetMethod("TickUpdate", Hidden);
			tickLateUpdate = typeof(TimeManager).GetMethod("TickLateUpdate", Hidden);
			// Here as on the live server: after the manager wakes and before the server starts.
			if (settings.Compress && !PacketCompression.TryInstall(network.GetComponent<NetworkManager>()))
			{
				throw new InvalidOperationException("Packet compression could not be installed: no trained tables, or the server had started.");
			}
		}

		/// <summary>Exactly one network tick.</summary>
		private void Step()
		{
			uint before = timeManager.LocalTick;
			long failures = timeManager.PhaseExceptionCount;
			transport.CurrentTick = before;
			elapsedTickTime.SetValue(timeManager, 1.5 * timeManager.TickDelta - Time.unscaledDeltaTime);
			tickUpdate.Invoke(timeManager, null);
			tickLateUpdate.Invoke(timeManager, null);
			if (timeManager.LocalTick != before + 1)
			{
				throw new InvalidOperationException($"One step moved the server from tick {before} to {timeManager.LocalTick}.");
			}
			if (timeManager.PhaseExceptionCount != failures)
			{
				throw new InvalidOperationException($"Tick {before} threw inside the tick loop; the exception is in the log.");
			}
		}

		/// <summary>A private field the replay needs; says which one when it was renamed.</summary>
		private static FieldInfo HiddenField(Type type, string name) =>
			type.GetField(name, Hidden) ?? throw new MissingFieldException(type.Name, name);

		private static Func<PhysicsScene, IMotorCollision> liveCollision;

		/// <summary>What SceneServerSystem turns on when a scene server starts.</summary>
		private void UseLiveSettings(bool workers)
		{
			MotorCollisionWorlds.Enable();
			liveCollision ??= KinematicCharacterMotor.CollisionFactory;
			KinematicCharacterMotor.CollisionFactory = liveCollision;
			MotorStepBatch.Mode = workers ? MotorStepMode.Parallel : MotorStepMode.Batched;
			MotorStepBatch.WhileStepping = () => networkManager.ServerManager.Objects.RunTimedObserversInTick();
			MotorStepBatch.StartEvery = workers ? 64 : 0;
			ReconcileEncodeBatch.StartEvery = workers ? 32 : 0;
			TransportManager.PrepareOutgoingMinimum = workers ? 32 : 0;
			NetworkColliderPostPhysicsList.BatchServerQueries = true;
		}

		private static void UsePlainSettings()
		{
			KinematicCharacterMotor.CollisionFactory = null;
			ObserverStreamingPolicy.SpreadPass = true;
			MotorStepBatch.Mode = MotorStepMode.Inline;
			MotorStepBatch.WhileStepping = null;
			MotorStepBatch.StartEvery = 0;
			ReconcileEncodeBatch.StartEvery = 0;
			TransportManager.PrepareOutgoingMinimum = 0;
			NetworkColliderPostPhysicsList.BatchServerQueries = false;
		}

		private static void CallHidden(Type type, string name) =>
			(type.GetMethod(name, Hidden, null, Type.EmptyTypes, null) ?? throw new MissingMethodException(type.Name, name)).Invoke(null, null);

		/// <summary>
		/// What the server keeps for the whole process, emptied: a live server starts once, but a replay follows another in
		/// the same process, with the same connection ids and a tick that starts again at zero.
		/// </summary>
		private static void ForgetEarlierFights()
		{
			ObserverStreamingRegistry.Clear();
			CallHidden(typeof(ObserverSlots), "ResetAll");
			Type frames = typeof(FishNet.Component.Transforming.NetworkTransform).Assembly.GetType("FishNet.Component.Transforming.NetworkTransformFrames", true);
			CallHidden(frames, "Clear");
			CallHidden(frames, "ClearSlots");
			CallHidden(typeof(LagCompensationRegistry), "Clear");
			CallHidden(typeof(MotorStepBatch), "Clear");
			// The static worlds are kept by scene file: the last fight's was made of a terrain that is gone.
			MotorCollisionWorlds.DisposeAll();
			// Unloads every copy's stand-ins as well.
			CallHidden(typeof(RewoundBodies), "ResetOnLoad");
			CallHidden(typeof(AbilityObject), "ClearDetachedRegistryOnDomainReload");
			AggressionDispatcher.Clear();
			CombatEffectAudience.Clear();
			PredictedCombatEvents.Clear();
			HiddenField(typeof(PhysicsTicker), "tickersMade").SetValue(null, 0u);
			HiddenField(typeof(PhysicsTicker), "lastSyncTick").SetValue(null, uint.MaxValue);
		}

		/// <summary>Every generator a fight draws from that is seeded by the clock, seeded by the replay instead.</summary>
		private static void PinRandomness(int seed)
		{
			HiddenField(typeof(AbilityController), "playerSeedGenerator").SetValue(null, new DeterministicRNG(seed));
			DeterministicRNG.Shared.RestoreState((uint)seed ^ 0x9E3779B9u, 0x243F6A88u, 0x85A308D3u, 0x13198A2Eu);
			HiddenField(typeof(SceneObject), "currentID").SetValue(null, 0L);
			HiddenField(typeof(NPC), "npcSeedGenerator").SetValue(null, new DeterministicRNG(seed));
			HiddenField(typeof(NPCGroup), "nextSequence").SetValue(null, 0u);
			UnityEngine.Random.InitState(seed);
		}

		// ── The copies and the players ──────────────────────────────────────────────

		/// <summary>Every copy's ground, and cover on it, so some shots are stopped and some characters are hidden.</summary>
		private static readonly (string Name, Vector3 Position, Vector3 Size)[] Arena =
		{
			("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 80f)),
			("WallEast", new Vector3(5f, 1f, 2f), new Vector3(0.5f, 2f, 4f)),
			("WallWest", new Vector3(-5f, 1f, -2f), new Vector3(0.5f, 2f, 4f)),
			("Step", new Vector3(0f, 0.1f, 6f), new Vector3(4f, 0.2f, 2f)),
		};

		/// <summary>One mesh for all copies, which stand in the same place, as the live server's stacked scenes do.</summary>
		private void BuildNavMesh()
		{
			var sources = new List<NavMeshBuildSource>();
			foreach ((string _, Vector3 position, Vector3 size) in Boxes())
			{
				sources.Add(new NavMeshBuildSource
				{
					shape = NavMeshBuildSourceShape.Box,
					transform = Matrix4x4.TRS(position, Quaternion.identity, Vector3.one),
					size = size,
				});
			}
			AddTerrainSource(sources);
			NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
				new Bounds(Vector3.zero, new Vector3(90f, 10f, 90f)), Vector3.zero, Quaternion.identity);
			navMesh = NavMesh.AddNavMeshData(data);
		}

		private void AddMonster(GameObject prefab, int copy, int number)
		{
			float angle = 2f * Mathf.PI * (number + 0.5f) / settings.NpcsPerCopy;
			var position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (settings.Radius + 3f);
			bool rides = number >= settings.NpcsPerCopy - settings.PatrolRiders;
			if (rides)
			{
				position = PatrolLoop[0] + new Vector3(0f, 0f, 2f * (settings.NpcsPerCopy - number));
			}
			position = OnGround(position);
			GameObject clone = server.Spawn(prefab, position, Quaternion.LookRotation(new Vector3(-position.x, 0f, -position.z)), scenes[copy],
				go => go.GetComponent<NPC>().SpawnSeedOverride = 1 + settings.Seed * 31 + copy * 1009 + number,
				go =>
				{
					// Before the brain, as every live spawn does: the brain keeps the physics scene it is prepared in.
					UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scenes[copy]);
					Prepare(go.GetComponent<NPC>(), position, 1 + copy * 1009 + number, rides ? PatrolOf(copy) : null);
				});
			var monster = new Monster { Copy = copy, Number = number, Npc = clone.GetComponent<NPC>(), Brain = clone.GetComponent<AIController>() };
			if (!monster.Npc.TryGet(out monster.Damage))
			{
				throw new InvalidOperationException($"{prefab.name} cannot be hurt.");
			}
			monsters.Add(monster);
			monsterByCharacter[monster.Npc] = monster;
		}

		/// <summary>
		/// The live preparation, with the brain's identity taken from the monster's place in the fight. It is otherwise hashed
		/// from Unity's object id, new in every fight, and decides which ticks the brain runs on and when its checks begin.
		/// </summary>
		private void Prepare(NPC npc, Vector3 home, int identity, PatrolFormation patrol)
		{
			if (!npc.TryGetComponent(out AIController brain))
			{
				brain = npc.gameObject.AddComponent<AIController>();
			}
			brain.Host = brains;
			brain.InitializeOnce(npc);
			uint key = AIController.MixIdentity(identity);
			typeof(AIController).GetProperty(nameof(AIController.IdentityKey)).SetValue(brain, key);
			typeof(AIController).GetField("staggerID", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(brain, (int)(key & 0x7FFFFFFFU));
			if (patrol == null)
			{
				brains.Prepare(npc, home);
				return;
			}
			// A settlement's perimeter patrol, as its spawner prepares it.
			brains.Prepare(npc, home, null, PatrolLoop, PatrolWard, patrol);
		}

		/// <summary>What stands in every copy, and what steps its physics.</summary>
		private void Furnish(Scene scene)
		{
			foreach ((string name, Vector3 position, Vector3 size) in Boxes())
			{
				var box = new GameObject(name);
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(box, scene);
				box.transform.position = position;
				box.AddComponent<BoxCollider>().size = size;
			}
			if (settings.SharedScenery)
			{
				AddScenery(scene);
			}
			var ticker = new GameObject("PhysicsTicker");
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ticker, scene);
			ticker.AddComponent<PhysicsTicker>().InitializeOnce(scene.GetPhysicsScene(), timeManager);
		}

		/// <summary>The arena's boxes: without its flat ground where a terrain takes its place, and with the drills' wall where there are drills.</summary>
		private List<(string Name, Vector3 Position, Vector3 Size)> Boxes()
		{
			var boxes = new List<(string, Vector3, Vector3)>(Arena);
			if (settings.SharedScenery)
			{
				boxes.RemoveAt(0);
			}
			if (settings.Drills != null)
			{
				boxes.Add(FightDrill.Wall);
			}
			return boxes;
		}

		private static List<RaceTemplate> PlayableRaces()
		{
			var races = new List<RaceTemplate>();
			foreach (RaceTemplate race in RaceTemplate.GetCache<RaceTemplate>().Values)
			{
				if (race != null && race.Playable && race.Prefab != null)
				{
					races.Add(race);
				}
			}
			races.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
			if (races.Count == 0)
			{
				throw new InvalidOperationException("No playable race has a prefab.");
			}
			return races;
		}

		/// <summary>A new connection and its character, at <paramref name="position"/> in a copy.</summary>
		private Player Join(int copy, int number, Vector3 position)
		{
			int index = joined++;
			Scene scene = scenes[copy];
			int id = transport.Connect();
			transcript.Connections.Add((copy, number));
			NetworkConnection connection = networkManager.ServerManager.Clients[id];
			typeof(FishNet.Managing.Server.ServerManager).GetMethod("ClientAuthenticated", Hidden).Invoke(networkManager.ServerManager, new object[] { connection });
			connection.SetLoadedStartScenesWithoutNotice();
			networkManager.SceneManager.AddConnectionToScene(connection, scene);

			RaceTemplate race = races[number % races.Count];
			var inward = new Vector3(-position.x, 0f, -position.z);
			Quaternion rotation = Quaternion.LookRotation(inward.sqrMagnitude > 0.0001f ? inward : Vector3.forward);
			NetworkObject instance = networkManager.GetPooledInstantiated(race.Prefab, position, rotation, true);
			IPlayerCharacter character = instance.GetComponent<IPlayerCharacter>();
			if (!CharacterLinks.TryCreate(networkManager, FishMMO.Core.SimulationSide.Server, FishMMO.Core.Archetypes.Player, character, out FishMMO.Core.EntityLink link))
			{
				throw new InvalidOperationException("No Core world runs on the server side.");
			}
			((BaseCharacter)character).AttachCoreLink(link);
			character.Motor.SetPositionAndRotationAndVelocity(position, rotation, Vector3.zero);
			character.ID = FirstCharacterId - index;
			character.CharacterName = $"Replay{index}";
			character.CharacterNameLower = character.CharacterName.ToLowerInvariant();
			character.RaceID = race.ID;
			character.SceneName = scene.name;
			character.Flags = 0;
			character.Motor.SetPhysicsScene(scene.GetPhysicsScene());
			character.GameObject.SetActive(true);
			character.EnableFlags(CharacterFlags.IsLoaded);
			networkManager.ServerManager.Spawn(instance, connection, scene);

			var player = new Player
			{
				Copy = copy,
				Number = number,
				Connection = connection,
				Instance = instance,
				Character = character,
				Casting = instance.GetComponent<AbilityController>(),
				Prediction = instance.GetComponent<CharacterPredictionController>(),
				Input = instance.GetComponent<CharacterPredictionController>().CreateReplicateInjector<CharacterReplicateData>(),
				// Its own stream: what one player does never shifts what another does.
				Script = new System.Random(unchecked(settings.Seed * 7919 + copy * 104729 + number * 1299709)),
				Target = position,
			};
			character.TryGet(out player.Damage);
			character.TryGet(out player.Attributes);
			character.TryGet(out player.Buffs);
			if (player.Input == null || player.Damage == null || player.Attributes == null || player.Casting == null || player.Buffs == null)
			{
				throw new InvalidOperationException($"{race.name} has no input queue, damage, attributes, buffs or abilities.");
			}
			replicateFailed ??= HiddenField(typeof(CharacterPredictionController), "replicateFailureLogged");
			replicateFailure ??= HiddenField(typeof(CharacterPredictionController), "replicateFailure");
			activation ??= HiddenField(typeof(AbilityController), "activation");
			activationSeed ??= HiddenField(activation.FieldType, "Seed");
			currentAbility ??= HiddenField(activation.FieldType, "AbilityId");
			endedOnCharacter ??= HiddenField(typeof(AbilityObject), "endedOnCharacter");
			if (character.TryGet(out IAbilityKnowledgeController knowledge))
			{
				foreach (AbilityTemplate template in roster)
				{
					var ability = new Ability((long)template.ID, template);
					knowledge.LearnAbility(ability);
					player.Attacks.Add(ability);
				}
			}
			if (character.TryGet(out IFactionController faction))
			{
				faction.TrySetAggression(true, out _);
			}
			if (settings.Health > 0f)
			{
				player.Damage.ResourceInstance.SetCurrentValue(settings.Health);
			}
			player.NextAttack = index % Math.Max(1, player.Attacks.Count);
			player.NextCastTick = timeManager.LocalTick + (uint)player.Script.Next(5, settings.CastEveryTo);
			players.Add(player);
			byCharacter[character] = player;
			player.Interrupted = () => Note("interrupt", player.Character, null, "");
			player.Casting.OnInterrupt += player.Interrupted;
			return player;
		}

		/// <summary>The character goes back to the pool, as when a player logs out, and its connection closes.</summary>
		private void Leave(Player player)
		{
			transcript.Event(player.Copy, transport.CurrentTick, player.Number, "leave", Name(player.Character));
			departed.Add(player.Instance);
			PersistentPool.Despawn(networkManager, player.Instance);
			player.Casting.OnInterrupt -= player.Interrupted;
			players.Remove(player);
			byCharacter.Remove(player.Character);
			player.Connection.Disconnect(true);
		}

		// ── The script ──────────────────────────────────────────────────────────────

		private void QueueInputs()
		{
			uint tick = timeManager.LocalTick;
			uint inputTick = tick + InputLeadTicks;
			if (tick == settings.NudgeHealthAtTick)
			{
				CharacterResourceAttribute health = players[0].Damage.ResourceInstance;
				health.SetCurrentValue(health.CurrentValue - 0.1f);
			}
			foreach (Player player in players)
			{
				if (player.ReviveTick != 0u && tick >= player.ReviveTick)
				{
					player.ReviveTick = 0u;
					player.Damage.Revive(null, settings.Health > 0f ? Mathf.RoundToInt(settings.Health) : player.Damage.ResourceInstance.FinalValue);
					transcript.Event(player.Copy, tick, player.Number, "rise", $"{player.Copy}.{player.Number}");
				}
				if (settings.Drills != null)
				{
					QueueDrillInput(player, tick, inputTick);
					continue;
				}
				Vector3 position = player.Character.Transform.position;
				Vector3 toTarget = player.Target - position;
				toTarget.y = 0f;
				if (tick >= player.RetargetTick || toTarget.sqrMagnitude < 1f)
				{
					double angle = player.Script.NextDouble() * Math.PI * 2.0, reach = Math.Sqrt(player.Script.NextDouble()) * settings.Radius;
					player.Target = new Vector3((float)(Math.Cos(angle) * reach), 0f, (float)(Math.Sin(angle) * reach));
					player.RetargetTick = tick + (uint)player.Script.Next((int)SecondsToTicks(2f), (int)SecondsToTicks(6f));
					toTarget = player.Target - position;
					toTarget.y = 0f;
				}
				var data = new CharacterReplicateData
				{
					MoveAxisForward = MoveAxisCompression.Decode(MoveAxisCompression.Encode(1f)),
					MoveFlags = 1 << (int)KCCMoveFlags.IsActualData,
					ViewOffsetTicks = ViewOffsetTicks,
					AimDirection = AimDirectionCompression.Quantize(toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.forward),
					ActivationFlags = 1 << (int)AbilityActivationFlags.IsActualData,
				};
				Fight(player, position, tick, ref data);
				Queue(player, data, inputTick);
			}
		}

		private void Queue(Player player, in CharacterReplicateData data, uint inputTick)
		{
			player.Input.Enqueue(data, inputTick);
			player.Connection.LocalTick.Update(timeManager, inputTick, EstimatedTick.OldTickOption.Discard);
			player.Connection.PacketTick.Update(timeManager, inputTick, EstimatedTick.OldTickOption.SetLastRemoteTick);
		}

		private void Fight(Player player, Vector3 position, uint tick, ref CharacterReplicateData data)
		{
			if (player.Attacks.Count > 0 && tick >= player.NextCastTick)
			{
				player.NextCastTick = tick + (uint)player.Script.Next(settings.CastEveryFrom, settings.CastEveryTo);
				player.Opponent = Nearest(player, position);
				Ability attack = player.Attacks[player.NextAttack];
				player.NextAttack = (player.NextAttack + 1) % player.Attacks.Count;
				data.QueuedAbilityID = attack.ID;
				player.AimUntilTick = tick + AimAfterCastTicks + (uint)Mathf.CeilToInt(Mathf.Clamp(attack.ActivationTime, 0f, 3f) * timeManager.TickRate);
				if (player.Attributes.TryGetManaAttribute(out CharacterResourceAttribute mana) && mana.CurrentValue < mana.FinalValue * 0.5f)
				{
					mana.SetCurrentValue(mana.FinalValue);
				}
				transcript.Asked(player.Copy, tick, player.Number, attack.Template.name);
			}
			if (tick >= player.AimUntilTick)
			{
				return;
			}
			// Held for the whole cast, so charged and channeled abilities go on.
			data.ActivationFlags |= 1 << (int)AbilityActivationFlags.IsHeld;
			data.MoveAxisForward = MoveAxisCompression.Decode(MoveAxisCompression.Encode(0f));
			if (player.Opponent != null && !(monsterByCharacter.TryGetValue(player.Opponent, out Monster aimedAt) && aimedAt.Gone))
			{
				Vector3 aim = player.Opponent.Transform.position + Vector3.up - (position + Vector3.up * 1.6f);
				if (aim.sqrMagnitude > 0.0001f)
				{
					data.AimDirection = AimDirectionCompression.Quantize(aim.normalized);
				}
			}
		}

		private ICharacter Nearest(Player player, Vector3 position)
		{
			ICharacter best = null;
			float bestSqr = float.PositiveInfinity;
			foreach (Player other in players)
			{
				if (other.Copy != player.Copy || ReferenceEquals(other, player) || !other.Damage.IsAlive)
				{
					continue;
				}
				float sqr = (other.Character.Transform.position - position).sqrMagnitude;
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					best = other.Character;
				}
			}
			foreach (Monster monster in monsters)
			{
				if (monster.Copy != player.Copy || monster.Gone || !monster.Damage.IsAlive)
				{
					continue;
				}
				float sqr = (monster.Npc.Transform.position - position).sqrMagnitude;
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					best = monster.Npc;
				}
			}
			return best;
		}
	}
}
#endif
