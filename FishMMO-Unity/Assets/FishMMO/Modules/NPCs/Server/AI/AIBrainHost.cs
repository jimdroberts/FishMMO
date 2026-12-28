using System;
using System.Collections.Generic;
using FishMMO.Core;
using Nucleus.Managers.Core;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.NetworkLoop;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Attaches, drives and detaches the server-side brain of every NPC spawned under one
	/// <see cref="CoreManager"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why a host.</b> NPC prefabs are shared with clients and carry no AI. The server adds an
	/// <see cref="AIController"/> the first time it spawns an NPC, keeps it for the life of the
	/// pooled instance, and gives it the archetype the <see cref="AIBrainCatalogue"/> (or the
	/// spawner) names on every spawn. One network-tick subscription drives every brain rather than
	/// one per NPC.
	/// </para>
	/// <para>
	/// <b>Two ways in.</b> A spawn path that places the NPC — a spawner, the pet system — calls
	/// <see cref="Prepare"/> before <c>PersistentPool.Spawn</c>, so the agent is warped onto the mesh
	/// while the object is active and in its final scene. Anything else that spawns an NPC (a boss
	/// calling in adds, a harness) is caught by <see cref="NPC.OnServerSpawned"/> and prepared where
	/// it stands.
	/// </para>
	/// <para>
	/// <b>Packs tick here too.</b> An <see cref="NPCGroup"/> is handed to the host of its first
	/// member and ticked after the brains on every network tick, gating itself onto the same AI
	/// tick and its members' LOD tiers; it has no <c>Update</c> of its own.
	/// </para>
	/// <para>
	/// <b>Brains are rows.</b> Once the server's Core world exists, every brain the host drives is a
	/// Core entity in one of the brain tables (<see cref="BrainTables"/>: one per tier and state kind,
	/// over one block pool), and the tier and the state are the table.
	/// <see cref="AiLodSystem"/> decides the tiers for all of them in one pass every half second from
	/// the shared <see cref="ViewerFeed"/>; this host is the engine side. Each network tick it walks
	/// the tier tables instead of a list of brains: a body steps unless it rests, and a brain thinks
	/// only on the ticks its tier and stagger make due (<see cref="BrainSchedule"/>), so a resting or
	/// waiting brain costs a few column reads and is never touched. The think itself runs as phase
	/// systems over the due rows (AIBrainHost.States.cs, states as data in the AI README). A brain keeps no counters and no
	/// LOD look of its own while it has a row. Rows are added, moved and removed between walks, never
	/// during one, and through the Core command buffer while the Core world ticks.
	/// </para>
	/// <para>
	/// Without a Core world (a bare harness host) or past the table capacity, a brain is ticked as
	/// before, with its own scheduling (<see cref="AIController.Tick"/>).
	/// </para>
	/// <para>
	/// A plain class rather than a server behaviour so a simulation can host brains on a bare
	/// server; <see cref="AISystem"/> is the production wrapper.
	/// </para>
	/// </remarks>
	public sealed partial class AIBrainHost : INetworkLoopStepCallback
	{
		/// <summary>
		/// Running hosts by network manager.
		/// </summary>
		private static readonly Dictionary<CoreManager, AIBrainHost> hosts = new Dictionary<CoreManager, AIBrainHost>();

		/// <summary>
		/// The network manager whose NPCs this host drives.
		/// </summary>
		public CoreManager NetworkManager { get; }

		/// <summary>
		/// Which brain each NPC prefab runs. Null leaves every NPC without an archetype unless its
		/// spawner names one.
		/// </summary>
		public AIBrainCatalogue Catalogue { get; set; }

		/// <summary>
		/// True between <see cref="Start"/> and <see cref="Stop"/>.
		/// </summary>
		public bool Running { get; private set; }

		/// <summary>
		/// Failures in a row, with no completed brain run between them, after which a brain is
		/// taken off the tick.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Thirty: one second of body steps at the project's 30 Hz network tick, or four seconds of
		/// Active-tier brain runs. Every transient cause seen so far — a target despawned mid-tick,
		/// a scene unloading under the agent — clears on the very next run, and any run that
		/// completes resets the count, so thirty straight failures is a brain that is broken, not
		/// unlucky: an archetype with a null slot, a state that throws on entry. Carrying on would
		/// burn the tick on it for the rest of the NPC's life and leave it half-updated each time.
		/// </para>
		/// <para>
		/// Counted in failures rather than seconds so the threshold means the same thing at every
		/// LOD tier; a Far-tier brain that runs once a second takes proportionally longer to trip.
		/// </para>
		/// </remarks>
		public const int MaxConsecutiveTickFaults = 30;

		/// <summary>
		/// The most brains scheduled on the Core tier tables per server process (see
		/// <see cref="BrainTables.DefaultCapacity"/>). A brain past it is ticked with its own scheduling.
		/// </summary>
		public const int BrainCapacity = BrainTables.DefaultCapacity;

		/// <summary>
		/// Brains ticking with their own scheduling: every brain while there is no Core world, and
		/// any past the table capacity.
		/// </summary>
		private readonly List<AIController> legacy = new List<AIController>();

		/// <summary>
		/// Where a ticking brain sits in the host's lists, for swap-removal.
		/// </summary>
		private struct Membership
		{
			/// <summary>Index in <see cref="legacy"/>, or -1 for a brain with a tier row.</summary>
			public int Slot;

			/// <summary>The physics scene whose body grid holds the brain's NPC.</summary>
			public PhysicsScene Scene;

			/// <summary>Index in that scene's <see cref="SceneBodies.Members"/>.</summary>
			public int SceneSlot;

			/// <summary>The brain's tier row, or <see cref="Entity.Null"/>.</summary>
			public Entity Row;

			/// <summary>The viewer feed partition of the brain's scene the row holds, or -1.</summary>
			public int Partition;

			/// <summary>True while the row waits to be made or refreshed after a walk or a Core tick.</summary>
			public bool PendingRow;
		}

		// --- Core scheduling (null until the server's Core world is attached) ---

		private FishMMO.Core.World world;
		private TableStorage tables;
		private AiLodState lod;

		/// <summary>Configuration key: the most brains run at the Active rate at once (<see cref="AiLodPassSettings.MaxActive"/>).</summary>
		public const string MaxActiveBrainsKey = "NpcMaxActiveBrains";

		/// <summary>The Active cap the next started host uses; set from the configuration by the AI system.</summary>
		public static int MaxActiveBrains = AiLodPassSettings.DefaultMaxActive;
		private ViewerFeedHost viewers;
		private AIController[] brainsByIndex;
		private Entity[] entityByIndex;
		private int[] freeIndices;
		private int freeIndexCount;
		private bool schedulerRefused;
		private bool capacityWarned;

		/// <summary>
		/// True while rows must not change at once: during a tier walk and while tier changes are
		/// applied. Row changes then wait for <see cref="AfterDeferral"/>.
		/// </summary>
		private bool deferRows;

		/// <summary>Row entities to destroy once the walk that untracked their brains ends.</summary>
		private readonly List<Entity> destroyAfterWalk = new List<Entity>();

		/// <summary>Brains whose rows wait to be made or refreshed.</summary>
		private readonly List<AIController> pendingRows = new List<AIController>();

		/// <summary>Copy of <see cref="pendingRows"/> (or of <see cref="legacy"/> on attach) walked while rows are made.</summary>
		private readonly List<AIController> rowScratch = new List<AIController>();

		/// <summary>Brains found destroyed by a position refresh, untracked once it ends.</summary>
		private readonly List<AIController> destroyedInRefresh = new List<AIController>();

		/// <summary>Seconds since the last LOD pass was fed; starts due, so the first pass follows the attach.</summary>
		private float sinceLastPass = float.MaxValue;

		/// <summary>
		/// Each ticking brain's place in <see cref="legacy"/> or the tier tables, and in its scene's member list.
		/// </summary>
		private readonly Dictionary<AIController, Membership> slots = new Dictionary<AIController, Membership>(KeyComparers.For<AIController>());

		/// <summary>
		/// The NPC bodies of one physics scene and the grid separation reads them from.
		/// </summary>
		private sealed class SceneBodies
		{
			/// <summary>Every ticking brain whose NPC stands in this scene.</summary>
			public readonly List<AIController> Members = new List<AIController>();

			/// <summary>Their positions as of <see cref="BuiltAtTick"/>.</summary>
			public readonly AIBodyGrid Grid = new AIBodyGrid();

			/// <summary>The host tick the grid was last filled on; -1 for never.</summary>
			public int BuiltAtTick = -1;
		}

		/// <summary>
		/// Body grids by physics scene. See <see cref="GetBodyGrid"/>.
		/// </summary>
		private readonly Dictionary<PhysicsScene, SceneBodies> bodiesByScene = new Dictionary<PhysicsScene, SceneBodies>(KeyComparers.For<PhysicsScene>());

		/// <summary>
		/// Every collider on every ticking NPC, to the brain that drives it.
		/// </summary>
		/// <remarks>
		/// Lets the enemy sweep resolve an NPC it overlapped with one dictionary read instead of a
		/// rigidbody read and an interface component lookup. NPCs share the character layer with
		/// players, so in a camp most of what a sweep touches is other NPCs.
		/// </remarks>
		private readonly Dictionary<Collider, AIController> brainsByCollider = new Dictionary<Collider, AIController>(KeyComparers.For<Collider>());

		/// <summary>
		/// Fault logs for brains whose tick has thrown, created on first failure. Empty while every
		/// brain is healthy, so the per-tick path pays only a count read.
		/// </summary>
		private readonly Dictionary<AIController, RepeatingFaultLog> faults = new Dictionary<AIController, RepeatingFaultLog>();

		/// <summary>
		/// Network ticks this host has run. Marks when each scene's body grid was last filled.
		/// </summary>
		private int tickCount;

		/// <summary>
		/// Copy of <see cref="legacy"/> walked by the tick, so a brain that despawns an NPC (its own,
		/// or another's) mid-tick cannot corrupt the walk.
		/// </summary>
		private readonly List<AIController> tickSnapshot = new List<AIController>();

		/// <summary>
		/// The network loop manager registered with, kept so the registration is released from the same one.
		/// </summary>
		private NetworkLoopManager networkLoopManager;

		/// <summary>
		/// Seconds per network tick.
		/// </summary>
		private float tickDelta = 1f / 30f;

		/// <summary>
		/// Number of brains currently ticking. Diagnostics and tests.
		/// </summary>
		public int Count => slots.Count;

		/// <summary>True once the host schedules brains on the Core tier tables.</summary>
		public bool Scheduled => lod != null;

		/// <summary>Brains with a tier row. Diagnostics and tests.</summary>
		public int ScheduledCount
		{
			get
			{
				if (lod == null)
				{
					return 0;
				}
				return lod.Tables.Count;
			}
		}

		/// <summary>Brains ticked with their own scheduling. Diagnostics and tests.</summary>
		public int LegacyCount => legacy.Count;

		/// <summary>The LOD state shared with <see cref="AiLodSystem"/>, or null before the Core world is attached.</summary>
		public AiLodState Lod => lod;

		/// <summary>
		/// Packs this host ticks. A pack joins when its first member does and leaves when it is
		/// released.
		/// </summary>
		private readonly List<NPCGroup> groups = new List<NPCGroup>();

		/// <summary>
		/// Copy of <see cref="groups"/> walked by the tick, so a pack released mid-tick cannot
		/// corrupt the walk.
		/// </summary>
		private readonly List<NPCGroup> groupSnapshot = new List<NPCGroup>();

		/// <summary>
		/// Network ticks per pack AI tick: the brains' default rate, resolved against this host's
		/// network tick, so a pack thinks on the cadence its members do.
		/// </summary>
		private int groupTicksPerAiUpdate = AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, 1f / 30f);

		/// <summary>
		/// Number of packs currently ticking. Diagnostics and tests.
		/// </summary>
		public int GroupCount => groups.Count;

		/// <summary>
		/// The batched NPC movement this host's brains are stepped by, or null while the NavMeshAgent crowd moves them
		/// (<see cref="NpcNavigation.UseNavWorld"/> off, or the host not started). Made in <see cref="Start"/>, run once per
		/// network tick after the brains (<see cref="OnTick"/>), disposed in <see cref="Stop"/>.
		/// </summary>
		internal NpcMovementSystem Movement => movement;

		private NpcMovementSystem movement;

		/// <summary>
		/// The settlements' town watch: wards, their guards, and who they are after. Brains join their ward when
		/// <see cref="Prepare"/> hands them one, and the watch's once-a-second pass runs on this host's tick.
		/// </summary>
		public TownWatch Watch { get; } = new TownWatch();

		/// <summary>
		/// Creates a host. Nothing happens until <see cref="Start"/>.
		/// </summary>
		/// <param name="networkManager">The network manager whose NPCs this host drives.</param>
		/// <param name="catalogue">Which brain each NPC prefab runs.</param>
		public AIBrainHost(CoreManager networkManager, AIBrainCatalogue catalogue)
		{
			NetworkManager = networkManager;
			Catalogue = catalogue;
		}

		/// <summary>
		/// The running host for <paramref name="networkManager"/>, if there is one.
		/// </summary>
		public static bool TryGet(CoreManager networkManager, out AIBrainHost host)
		{
			host = null;
			return networkManager != null && hosts.TryGetValue(NetworkLanes.Primary(networkManager), out host);
		}

		/// <summary>
		/// Starts hosting: follows NPC spawns and the network tick.
		/// </summary>
		public void Start()
		{
			if (Running || NetworkManager == null)
			{
				return;
			}

			if (hosts.TryGetValue(NetworkManager, out AIBrainHost existing) && existing != this)
			{
				Log.Warning("AIBrainHost", "A brain host is already running for this network manager; the new one replaces it.");
				existing.Stop();
			}
			hosts[NetworkManager] = this;

			networkLoopManager = NetworkManager.NetworkLoopManager;
			if (networkLoopManager != null)
			{
				tickDelta = (float)networkLoopManager.TickDelta();
				NetworkLanes.Register(networkLoopManager, this);
			}
			groupTicksPerAiUpdate = AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, tickDelta);

			/* NPC movement for this process: the batched movement system unless the configuration fell back to the
			 * NavMeshAgent crowd. Brains take a slot in it as they are prepared. */
			NpcNavigation.LogChoiceOnce(tickDelta);
			if (NpcNavigation.UseNavWorld && movement == null)
			{
				movement = new NpcMovementSystem(tickDelta, NpcNavigation.ResolvePathNodesPerTick(tickDelta));
			}

			NPC.OnServerSpawned += OnNPCSpawned;
			NPC.OnServerDespawned += OnNPCDespawned;

			/* Pets are linked to their owners through a shared-code event; the dispatcher must be
			 * listening before the first pet can be summoned. */
			AggressionDispatcher.EnsurePetLinksTracked();

			Running = true;
		}

		/// <summary>
		/// Stops hosting. Brains stay on their NPCs but no longer tick.
		/// </summary>
		public void Stop()
		{
			if (!Running)
			{
				return;
			}
			Running = false;

			NPC.OnServerSpawned -= OnNPCSpawned;
			NPC.OnServerDespawned -= OnNPCDespawned;

			if (networkLoopManager != null)
			{
				NetworkLanes.Unregister(networkLoopManager, this);
				networkLoopManager = null;
			}
			Watch.Clear();

			DetachScheduler();

			/* The slots go with the system: a brain left on an NPC reads its navigator as gone until a later host
			 * prepares it again and binds it there (AIController.BindMovement). */
			movement?.Dispose();
			movement = null;

			legacy.Clear();
			slots.Clear();
			tickSnapshot.Clear();
			bodiesByScene.Clear();
			brainsByCollider.Clear();
			faults.Clear();

			// The packs stay with their members but no longer tick; a later host re-adopts none.
			for (int i = 0; i < groups.Count; ++i)
			{
				groups[i].Host = null;
				groups[i].HostSlot = -1;
			}
			groups.Clear();
			groupSnapshot.Clear();

			if (NetworkManager != null &&
				hosts.TryGetValue(NetworkManager, out AIBrainHost current) &&
				current == this)
			{
				hosts.Remove(NetworkManager);
			}
		}

		/// <summary>
		/// Gives <paramref name="npc"/> its brain for this spawn and starts it ticking.
		/// </summary>
		/// <remarks>
		/// Call after the NPC is active and in its final scene, and before
		/// <c>PersistentPool.Spawn</c>: initialising warps the agent onto the NavMesh at
		/// <paramref name="home"/> and enters the archetype's first state, both of which need a live
		/// agent. Safe to call again for the same spawn; the latest call wins.
		/// </remarks>
		/// <param name="npc">The NPC being spawned.</param>
		/// <param name="home">Where it leashes and wanders around.</param>
		/// <param name="archetypeOverride">A spawner's archetype for this placement, or null for the prefab's.</param>
		/// <param name="waypoints">Optional patrol route (a perimeter patrol's loop: <c>SpawnerDefinition.PatrolRoute</c>).</param>
		/// <param name="ward">The settlement this NPC belongs to and its duty there, or null (<c>SpawnerDefinition.Ward</c>).</param>
		/// <param name="staysIn">The box it may not leave (<see cref="AIController.StaysIn"/>), or null.</param>
		/// <returns>The brain, or null when <paramref name="npc"/> is null.</returns>
		/// <remarks>
		/// The mount is not a parameter: a buff template in this signature would make every caller's assembly reference the
		/// Buffs module just to call it. The spawner sets <see cref="AIController.RideMount"/> after this, before the spawn.
		/// </remarks>
		public AIController Prepare(NPC npc, Vector3 home, AIArchetypeTemplate archetypeOverride = null, Vector3[] waypoints = null,
			NPCWardSettings ward = null, PatrolFormation formation = null, Bounds? staysIn = null)
		{
			if (npc == null)
			{
				return null;
			}

			AIController brain = npc.GetComponent<AIController>();
			if (brain == null)
			{
				brain = npc.gameObject.AddComponent<AIController>();
			}

			// The host first: binding creates the navigator, which takes this host's movement choice.
			brain.Host = this;
			brain.InitializeOnce(npc);
			brain.BindMovement(movement);

			/* A new life is a new chance. A brain quarantined in its last life (see
			 * MaxConsecutiveTickFaults) may be given a different archetype this time, and one that
			 * failed only transiently must not carry the count into it. */
			brain.Quarantined = false;
			faults.Remove(brain);

			brain.StartTicking(tickDelta);

			AIBrainCatalogue.Entry entry = null;
			if (Catalogue != null)
			{
				Catalogue.TryGetEntry(npc.NetworkObject, out entry);
			}

			/* A settlement's guards and patrols run the town guard brain, unless their spawn entry names one of its own: the
			 * guard prefabs share the plain melee brain with every monster, and the watch's behaviour (answering alarms,
			 * rescuing with a taunt) lives in that brain's attacking state. */
			bool wardEnabled = ward != null && ward.Enabled;
			AIArchetypeTemplate archetype = TownWatchRules.ChooseArchetype(archetypeOverride,
				wardEnabled ? ward.Duty : NPCWardDuty.None, Catalogue != null ? Catalogue.TownGuardArchetype : null, entry?.Archetype);
			if (archetype == null)
			{
				Log.Warning("AIBrainHost", $"{npc.gameObject.name} has no brain: its prefab is not in the AI brain catalogue and its spawner names no archetype.");
			}
			brain.Archetype = archetype;
			brain.BossScript = entry?.BossScript;

			/* The brain's kit (a town guard's Provoke) joins the spawn kit, which the spawner has just rebuilt from the prefab
			 * and the NPC learns in OnStartServer, after this. Kept under the storage cap; the skip is logged, not silent. */
			if (archetype != null && archetype.KitAbilities != null && archetype.KitAbilities.Count > 0)
			{
				npc.Abilities ??= new List<CachedScriptableObject>();
				int skipped = TownWatchRules.AddKitAbilities(npc.Abilities, archetype.KitAbilities, NpcStorageCaps.MaxAbilities);
				if (skipped > 0)
				{
					Log.Warning("AIBrainHost", $"{npc.gameObject.name}: {skipped} of brain '{archetype.name}''s kit abilities left out; its kit is already at {NpcStorageCaps.MaxAbilities}.");
				}
			}

			/* Riding (AIController.Mount): cleared every life, so a pooled body never keeps a mount its new entry does not
			 * name; the spawner sets this life's after this call. */
			brain.RideMount = null;
			// Before Initialize, whose first state may set off at once.
			brain.StaysIn = staysIn;

			brain.Prepared = true;
			brain.enabled = true;

			// A new life carries no raid order, whatever the pooled body's last one was (AIController.Raid).
			brain.ResetRaidOrderForPool();

			// Its town before Initialize, which enters the first state: a perimeter patrol starts on its loop.
			brain.JoinWard(Watch, wardEnabled ? ward : null);
			// Its patrol too, before the first state: a rider joining a patrol already out rides to its slot, not the loop.
			brain.JoinFormation(waypoints != null ? formation : null);
			brain.Initialize(home, waypoints);

			// After Initialize, which enters the initial state the leash period belongs to.
			brain.SeedTimerPhases();

			// Measured now, so a new life starts at the tier its surroundings call for rather than Active.
			brain.SettleLodTier();

			Track(brain);
			return brain;
		}

		/// <summary>
		/// Prepares any NPC that its spawn path did not, where it stands.
		/// </summary>
		private void OnNPCSpawned(NPC npc)
		{
			if (!Owns(npc))
			{
				return;
			}

			AIController brain = npc.GetComponent<AIController>();
			if (brain != null && brain.Prepared)
			{
				Track(brain);
				return;
			}

			Prepare(npc, npc.Transform != null ? npc.Transform.position : npc.transform.position);
		}

		/// <summary>
		/// Stops and resets an NPC's brain as it leaves the world.
		/// </summary>
		private void OnNPCDespawned(NPC npc)
		{
			if (!Owns(npc))
			{
				return;
			}

			RetireBrain(npc.GetComponent<AIController>());
		}

		/// <summary>
		/// Takes a brain off the tick and resets it for the pool: what a despawn does, for an NPC
		/// that is going back into the pool without one.
		/// </summary>
		/// <remarks>
		/// A spawn rolled back before the network spawn stores its instance straight back in the
		/// pool, and an object that was never spawned raises no despawn — so the brain
		/// prepared for it stayed on the tick, stepping an inactive pooled body, until it faulted
		/// its way into quarantine. The rollbacks call this instead. Safe for a brain not on the
		/// tick.
		/// </remarks>
		/// <param name="brain">The brain, or null.</param>
		internal void RetireBrain(AIController brain)
		{
			if (brain == null)
			{
				return;
			}

			Untrack(brain);
			brain.ResetForPool();
		}

		/// <summary>
		/// Retires the brain of an instance going back into the pool unspawned, through the host
		/// running for <paramref name="networkManager"/>, or directly when none is.
		/// </summary>
		/// <param name="networkManager">The network manager whose host prepared the brain.</param>
		/// <param name="instance">The pooled instance; one with no brain is left alone.</param>
		public static void RetireBrainOf(CoreManager networkManager, NetworkSystemObject instance)
		{
			AIController brain = instance != null ? instance.GetComponent<AIController>() : null;
			if (brain == null)
			{
				return;
			}

			if (TryGet(networkManager, out AIBrainHost host))
			{
				host.RetireBrain(brain);
			}
			else
			{
				brain.ResetForPool();
			}
		}

		/// <summary>
		/// Starts ticking a pack. Called by <see cref="NPCGroup.AddMember"/> for its first member.
		/// </summary>
		/// <param name="group">The pack.</param>
		internal void AddGroup(NPCGroup group)
		{
			if (group == null || group.Released || group.Host == this)
			{
				return;
			}

			// A pack answers to one host; one handed over (a harness restarting its host) moves.
			group.Host?.RemoveGroup(group);

			group.Host = this;
			group.HostSlot = groups.Count;
			groups.Add(group);
		}

		/// <summary>
		/// Stops ticking a pack, swapping the last one into its slot. Called when it is released.
		/// </summary>
		/// <param name="group">The pack.</param>
		internal void RemoveGroup(NPCGroup group)
		{
			if (group == null || group.Host != this)
			{
				return;
			}

			int slot = group.HostSlot;
			if (slot < 0 || slot >= groups.Count || !ReferenceEquals(groups[slot], group))
			{
				// Out of step with the record; fall back to a search rather than remove the wrong one.
				slot = groups.IndexOf(group);
			}
			if (slot >= 0)
			{
				int last = groups.Count - 1;
				NPCGroup moved = groups[last];
				groups[slot] = moved;
				moved.HostSlot = slot;
				groups.RemoveAt(last);
			}

			group.Host = null;
			group.HostSlot = -1;
		}

		/// <summary>
		/// True when <paramref name="npc"/> is spawned under this host's network manager.
		/// </summary>
		private bool Owns(NPC npc)
		{
			return npc != null && npc.NetworkManager == NetworkManager;
		}

		/// <summary>
		/// Adds a brain to the tick, once, and its NPC to its scene's bodies.
		/// </summary>
		/// <remarks>
		/// A brain already ticking is re-filed if its physics scene has changed since it was
		/// tracked — preparing again for the same spawn is allowed, and the latest call wins — and its
		/// tier row is refreshed (archetype, tier and scene may all have changed).
		/// </remarks>
		private void Track(AIController brain)
		{
			if (slots.TryGetValue(brain, out Membership existing))
			{
				if (existing.Scene != brain.PhysicsScene)
				{
					RemoveFromScene(brain, existing);
					existing.Scene = brain.PhysicsScene;
					existing.SceneSlot = AddToScene(brain, existing.Scene);
					slots[brain] = existing;
				}
				if (lod != null && existing.Slot < 0)
				{
					RequestRow(brain);
				}
				return;
			}

			Membership membership = new Membership
			{
				Slot = -1,
				Scene = brain.PhysicsScene,
				Row = Entity.Null,
				Partition = -1,
			};
			membership.SceneSlot = AddToScene(brain, membership.Scene);
			slots[brain] = membership;

			Collider[] colliders = brain.BodyColliders;
			if (colliders != null)
			{
				for (int i = 0; i < colliders.Length; ++i)
				{
					if (colliders[i] != null)
					{
						brainsByCollider[colliders[i]] = brain;
					}
				}
			}

			if (lod != null)
			{
				RequestRow(brain);
			}
			else
			{
				AddLegacy(brain);
			}
		}

		/// <summary>
		/// Removes a brain from the tick: its tier row (or its place in the legacy list), its NPC
		/// from its scene's bodies, and its colliders from the collider map.
		/// </summary>
		private void Untrack(AIController brain)
		{
			if (!slots.TryGetValue(brain, out Membership membership))
			{
				return;
			}

			RemoveLegacy(brain);
			ReleaseRow(brain);
			membership = slots[brain];

			RemoveFromScene(brain, membership);
			slots.Remove(brain);
			faults.Remove(brain);

			// Out of the movement system: a pooled body takes no slot, and a slot is handed out again at the next Prepare.
			if (!ReferenceEquals(brain, null))
			{
				brain.ReleaseMovementSlot();
			}

			/* By reference: a brain destroyed with its scene still holds its collider array, and a
			 * destroyed collider still finds its own entry, because a Unity object's hash and
			 * equality are its instance ID. */
			Collider[] colliders = brain.BodyColliders;
			if (colliders != null)
			{
				for (int i = 0; i < colliders.Length; ++i)
				{
					if (!ReferenceEquals(colliders[i], null) &&
						brainsByCollider.TryGetValue(colliders[i], out AIController owner) &&
						ReferenceEquals(owner, brain))
					{
						brainsByCollider.Remove(colliders[i]);
					}
				}
			}
		}

		private void AddLegacy(AIController brain)
		{
			Membership membership = slots[brain];
			if (membership.Slot >= 0)
			{
				return;
			}
			membership.Slot = legacy.Count;
			legacy.Add(brain);
			slots[brain] = membership;
		}

		/// <summary>Takes a brain out of the legacy list by swapping the last one into its slot.</summary>
		private void RemoveLegacy(AIController brain)
		{
			Membership membership = slots[brain];
			int slot = membership.Slot;
			if (slot < 0)
			{
				return;
			}
			if (slot >= legacy.Count || !ReferenceEquals(legacy[slot], brain))
			{
				// Out of step with the record; fall back to a search rather than remove the wrong one.
				slot = legacy.IndexOf(brain);
			}
			if (slot >= 0)
			{
				int last = legacy.Count - 1;
				AIController moved = legacy[last];
				legacy[slot] = moved;
				legacy.RemoveAt(last);
				if (!ReferenceEquals(moved, brain) && slots.TryGetValue(moved, out Membership movedMembership))
				{
					movedMembership.Slot = slot;
					slots[moved] = movedMembership;
				}
			}
			membership.Slot = -1;
			slots[brain] = membership;
		}

		// --- Core scheduling ----------------------------------------------------------------------

		/// <summary>
		/// Attaches the server's Core world once it exists: finds the tier tables, shares the viewer
		/// feed with slot parking, and puts <see cref="AiLodSystem"/> on the schedule. Tried on each
		/// tick until it succeeds, or once for good when the world's tables have no room.
		/// </summary>
		private void TryAttachScheduler()
		{
			if (NetworkManager == null ||
				!CoreWorldHost.TryGetOrStart(NetworkManager, FishMMO.Core.SimulationSide.Server, out CoreWorldHost core) ||
				core.World.IsTicking)
			{
				return;
			}
			ViewerFeedHost feedHost = ViewerFeedHost.GetOrCreate(NetworkManager, core.World);
			if (!AttachScheduler(core.World, feedHost.Feed, feedHost, BrainCapacity))
			{
				schedulerRefused = true;
				Log.Warning("AIBrainHost", "The Core world's tables have no room for the brain tiers; every brain schedules itself.");
				return;
			}
			core.Scheduler.GetOrAdd<AiLodSystem>();
		}

		/// <summary>
		/// Schedules this host's brains on <paramref name="coreWorld"/>'s tier tables, making them when
		/// the world has no tables yet, and gives every brain already tracked its row. Internal so a
		/// test can attach a bare world.
		/// </summary>
		/// <param name="coreWorld">The Core world.</param>
		/// <param name="feed">The players.</param>
		/// <param name="feedHost">The engine side of the feed, for partitions and refreshes; null in tests (every brain in partition 0).</param>
		/// <param name="capacity">Brains the tables hold.</param>
		/// <returns>False when the world's tables have no room for the tiers.</returns>
		internal bool AttachScheduler(FishMMO.Core.World coreWorld, ViewerFeed feed, ViewerFeedHost feedHost, int capacity)
		{
			if (lod != null)
			{
				return true;
			}
			if (coreWorld == null || coreWorld.IsTicking || !BrainTables.TryMakeOrFind(coreWorld, capacity, out BrainTableSet brainTables))
			{
				return false;
			}
			world = coreWorld;
			tables = coreWorld.Tables;
			viewers = feedHost;
			lod = new AiLodState(new AiLodPassSettings { ViewDistanceSqr = AIController.ViewDistance * AIController.ViewDistance, MaxActive = MaxActiveBrains }, brainTables, feed, capacity);
			coreWorld.SetResource(lod);
			brainsByIndex = new AIController[capacity];
			entityByIndex = new Entity[capacity];
			freeIndices = new int[capacity];
			for (int i = 0; i < capacity; i++)
			{
				freeIndices[i] = capacity - 1 - i;
			}
			freeIndexCount = capacity;
			sinceLastPass = float.MaxValue;

			// Brains tracked before the world existed get their rows now.
			rowScratch.Clear();
			rowScratch.AddRange(legacy);
			for (int i = 0; i < rowScratch.Count; i++)
			{
				BuildRow(rowScratch[i]);
			}
			rowScratch.Clear();
			return true;
		}

		/// <summary>Gives back every row and stops scheduling on the Core world.</summary>
		private void DetachScheduler()
		{
			if (lod == null)
			{
				return;
			}
			deferRows = false;
			List<AIController> tracked = new List<AIController>(slots.Keys);
			for (int i = 0; i < tracked.Count; i++)
			{
				ReleaseRow(tracked[i]);
			}
			for (int i = 0; i < destroyAfterWalk.Count; i++)
			{
				world.Destroy(destroyAfterWalk[i]);
			}
			destroyAfterWalk.Clear();
			pendingRows.Clear();
			stateMoves.Clear();
			lod.PassDue = false;
			lod.Changes.Clear();
			lod = null;
			world = null;
			tables = null;
			viewers = null;
			brainsByIndex = null;
			entityByIndex = null;
			freeIndices = null;
			freeIndexCount = 0;
			schedulerRefused = false;
		}

		/// <summary>Makes or refreshes a brain's row now, or after the walk or Core tick that is under way.</summary>
		private void RequestRow(AIController brain)
		{
			if (deferRows || world.IsTicking)
			{
				Membership membership = slots[brain];
				if (!membership.PendingRow)
				{
					membership.PendingRow = true;
					slots[brain] = membership;
					pendingRows.Add(brain);
				}
				return;
			}
			BuildRow(brain);
		}

		/// <summary>
		/// Gives a tracked brain its row in the table of its current tier, with its bands, cadence,
		/// position and agent state; or, for one that has a row, rewrites those and moves the row to
		/// the brain's tier. A brain past the capacity goes on with its own scheduling.
		/// </summary>
		private void BuildRow(AIController brain)
		{
			if (!slots.TryGetValue(brain, out Membership membership))
			{
				return;
			}
			membership.PendingRow = false;
			slots[brain] = membership;

			// The table of the brain's tier and its current state: both are membership (BrainTables).
			Table home = lod.Tables.TableFor((BrainTier)brain.CurrentLodTier, brain.CurrentStateKind);
			if (!membership.Row.IsNull && tables.TryGetLocation(membership.Row, out Table current, out _))
			{
				membership.Partition = PartitionFor(brain, membership.Partition);
				slots[brain] = membership;
				WriteRow(brain, membership.Row, membership.Partition);
				tables.Get<BrainState>(membership.Row).MovePending = 0;
				if (!ReferenceEquals(current, home) && !tables.Move(membership.Row, home))
				{
					NoteRefusedMove();
				}
				return;
			}

			int index = freeIndexCount > 0 ? freeIndices[--freeIndexCount] : -1;
			Entity row = index >= 0 ? world.Create() : Entity.Null;
			if (index < 0 || !tables.Insert(row, home))
			{
				if (index >= 0)
				{
					world.Destroy(row);
					freeIndices[freeIndexCount++] = index;
				}
				if (!capacityWarned)
				{
					capacityWarned = true;
					Log.Warning("AIBrainHost", $"The brain tier tables are full ({BrainCapacity} brains); further brains schedule themselves.");
				}
				AddLegacy(brain);
				return;
			}

			// The brain's own data into the row before the brain is pointed at it: from here on it reads the row.
			brain.CopyDataInto(tables, row);
			tables.Get<BrainState>(row).MovePending = 0;
			brain.BrainIndex = index;
			brainsByIndex[index] = brain;
			entityByIndex[index] = row;
			membership = slots[brain];
			membership.Row = row;
			membership.Partition = PartitionFor(brain, -1);
			slots[brain] = membership;
			WriteRow(brain, row, membership.Partition);
			RemoveLegacy(brain);
		}

		/// <summary>The partition of the brain's scene, holding it, and letting go of <paramref name="held"/> when it differs.</summary>
		private int PartitionFor(AIController brain, int held)
		{
			if (viewers == null)
			{
				return 0;
			}
			UnityEngine.SceneManagement.Scene scene = brain.gameObject.scene;
			if (held >= 0 && viewers.SceneOf(held) == scene)
			{
				return held;
			}
			if (held >= 0)
			{
				viewers.Release(viewers.SceneOf(held));
			}
			return viewers.Acquire(scene);
		}

		/// <summary>Writes a row's components from its brain.</summary>
		private void WriteRow(AIController brain, Entity row, int partition)
		{
			Vector3 at = BodyPosition(brain);
			AILodSettings settings = brain.LodSettings;
			tables.Get<BrainRef>(row) = new BrainRef { Index = brain.BrainIndex };
			tables.Get<BrainPosition>(row) = new BrainPosition { X = at.x, Y = at.y, Z = at.z, Partition = partition };
			tables.Get<BrainLod>(row) = new BrainLod { NearestSqr = float.PositiveInfinity, Measured = 0 };
			tables.Get<BrainLodBands>(row) = BandsFor(brain, settings);
			tables.Get<BrainCadence>(row) = settings != null
				? BrainSchedule.CadenceOf(brain.StaggerID, brain.TicksPerAiUpdate,
					settings.GetTickInterval(AILodTier.Active), settings.GetTickInterval(AILodTier.Nearby), settings.GetTickInterval(AILodTier.Far))
				: BrainSchedule.CadenceOf(brain.StaggerID, brain.TicksPerAiUpdate, 1, 1, 1);
			tables.Get<BrainBody>(row) = new BrainBody { AgentParked = brain.IsAgentParked ? (byte)1 : (byte)0 };
		}

		/// <summary>
		/// A brain's LOD bands: its settings' (every band infinite without, so always Active), with the Nearby and Far bands
		/// opened to infinity while it carries a raid order or is somebody's companion, so the LOD pass never puts it below
		/// Nearby (<see cref="RaidOrderRules.ClampTier"/>, <see cref="AIController.ClampCompanionTier"/>).
		/// </summary>
		internal static BrainLodBands BandsFor(AIController brain, AILodSettings settings)
		{
			BrainLodBands bands = settings != null
				? new BrainLodBands { ActiveSqr = settings.ActiveDistanceSqr, NearbySqr = settings.NearbyDistanceSqr, FarSqr = settings.FarDistanceSqr }
				: new BrainLodBands { ActiveSqr = float.PositiveInfinity, NearbySqr = float.PositiveInfinity, FarSqr = float.PositiveInfinity };
			if (brain != null && (brain.RaidOrder != RaidOrder.None || brain.IsCompanion))
			{
				bands.NearbySqr = float.PositiveInfinity;
				bands.FarSqr = float.PositiveInfinity;
			}
			return bands;
		}

		/// <summary>
		/// A brain's raid order began or ended (<see cref="AIController.RaidOrder"/>): its row's LOD bands are written again,
		/// so the next LOD pass moves it to the tier the order allows. A brain with no row clamps its own tier. Called by the
		/// brain itself; rare (a raid's dozen NPCs).
		/// </summary>
		/// <param name="brain">The brain.</param>
		internal void NoteRaidOrderChanged(AIController brain)
		{
			if (lod == null || brain == null || brainsByIndex == null)
			{
				return;
			}
			int index = brain.BrainIndex;
			if ((uint)index >= (uint)brainsByIndex.Length || !ReferenceEquals(brainsByIndex[index], brain))
			{
				return;
			}
			if (tables.TryGetLocation(entityByIndex[index], out Table table, out int row) && table.Has<BrainLodBands>())
			{
				table.Cell<BrainLodBands>(row) = BandsFor(brain, brain.LodSettings);
			}
		}

		/// <summary>Gives back a brain's row, index and partition, now or after the walk or Core tick under way.</summary>
		private void ReleaseRow(AIController brain)
		{
			if (!slots.TryGetValue(brain, out Membership membership))
			{
				return;
			}
			if (!membership.Row.IsNull && world != null)
			{
				// The row's data back into the brain, which reads its own copy once it has no row.
				if (ReferenceEquals(BrainAt(brain.BrainIndex, membership.Row), brain))
				{
					brain.CopyDataFrom(tables, membership.Row);
				}
				if (world.IsTicking)
				{
					world.Commands.Destroy(membership.Row);
				}
				else if (deferRows)
				{
					destroyAfterWalk.Add(membership.Row);
				}
				else
				{
					world.Destroy(membership.Row);
				}
			}
			int index = brain.BrainIndex;
			if (brainsByIndex != null && (uint)index < (uint)brainsByIndex.Length && ReferenceEquals(brainsByIndex[index], brain))
			{
				brainsByIndex[index] = null;
				entityByIndex[index] = Entity.Null;
				lod.Forget(index);
				freeIndices[freeIndexCount++] = index;
			}
			brain.BrainIndex = -1;
			if (membership.Partition >= 0 && viewers != null)
			{
				viewers.Release(viewers.SceneOf(membership.Partition));
			}
			membership.Row = Entity.Null;
			membership.Partition = -1;
			membership.PendingRow = false;
			slots[brain] = membership;
		}

		/// <summary>The brain that row <paramref name="row"/> stands for, or null when the row is stale.</summary>
		private AIController BrainAt(int index, Entity row)
		{
			return (uint)index < (uint)brainsByIndex.Length && entityByIndex[index] == row ? brainsByIndex[index] : null;
		}

		private static Vector3 BodyPosition(AIController brain)
		{
			ICharacter character = brain.Character;
			Transform body = character != null ? character.Transform : null;
			return body != null ? body.position : brain.transform.position;
		}

		/// <summary>
		/// Mirrors a brain's agent parking into its row, so the tier walk can pass over a resting body
		/// whose agent is out of the crowd without touching the brain. Called by the brain itself.
		/// </summary>
		/// <param name="brain">The brain.</param>
		/// <param name="parked">Whether its agent is parked now.</param>
		internal void NoteAgentParked(AIController brain, bool parked)
		{
			if (lod == null || brain == null)
			{
				return;
			}
			int index = brain.BrainIndex;
			if ((uint)index >= (uint)brainsByIndex.Length || !ReferenceEquals(brainsByIndex[index], brain))
			{
				return;
			}
			if (tables.TryGetLocation(entityByIndex[index], out Table table, out int row) && table.Has<BrainBody>())
			{
				table.Cell<BrainBody>(row).AgentParked = parked ? (byte)1 : (byte)0;
			}
		}

		/// <summary>Ends a deferral: destroys the rows of brains untracked during it, then makes the rows asked for.</summary>
		private void AfterDeferral()
		{
			for (int i = 0; i < destroyAfterWalk.Count; i++)
			{
				world.Destroy(destroyAfterWalk[i]);
			}
			destroyAfterWalk.Clear();
			FlushPendingRows();
		}

		/// <summary>Makes the rows that waited for a walk or a Core tick to end.</summary>
		internal void FlushPendingRows()
		{
			if (pendingRows.Count == 0 || deferRows || world.IsTicking)
			{
				return;
			}
			rowScratch.Clear();
			rowScratch.AddRange(pendingRows);
			pendingRows.Clear();
			for (int i = 0; i < rowScratch.Count; i++)
			{
				AIController brain = rowScratch[i];
				if (slots.TryGetValue(brain, out Membership membership) && membership.PendingRow)
				{
					BuildRow(brain);
				}
			}
			rowScratch.Clear();
		}

		/// <summary>
		/// Runs each brain's own transition for the tier the LOD pass moved its row to: the agent back
		/// in the crowd, the leash reset rules, the separation push dropped. The row's table is the
		/// truth, so a change the brain has since overtaken (a new life settled its own tier) is
		/// applied as the row stands now. A brain not running (a corpse, a quarantined brain) keeps
		/// its tier, as its own tick would have.
		/// </summary>
		internal void ApplyTierChanges()
		{
			List<BrainTierChange> changes = lod.Changes;
			if (changes.Count == 0)
			{
				return;
			}
			deferRows = true;
			try
			{
				for (int i = 0; i < changes.Count; i++)
				{
					BrainTierChange change = changes[i];
					AIController brain = BrainAt(change.Index, change.Entity);
					if (ReferenceEquals(brain, null))
					{
						continue;
					}
					if (brain == null)
					{
						Untrack(brain);
						continue;
					}
					if (!brain.IsRunning || !tables.TryGetLocation(change.Entity, out Table table, out _))
					{
						continue;
					}
					int tier = lod.TierOf(table);
					if (tier < 0 || (int)brain.CurrentLodTier == tier)
					{
						continue;
					}
					try
					{
						brain.ApplyLodTier((AILodTier)tier);
					}
					catch (Exception ex)
					{
						ReportFault(brain, ex);
					}
				}
			}
			finally
			{
				changes.Clear();
				deferRows = false;
				AfterDeferral();
			}
		}

		/// <summary>
		/// Every pass interval: refreshes the shared players and every row's position, and tells
		/// <see cref="AiLodSystem"/> a pass is due. A brain found destroyed outright (its scene
		/// unloaded) is untracked here, so a resting one the walk never touches is dropped too.
		/// </summary>
		private void FeedPassIfDue()
		{
			sinceLastPass += tickDelta;
			if (lod.PassDue || sinceLastPass < lod.Settings.PassIntervalSeconds)
			{
				return;
			}
			sinceLastPass = 0f;
			viewers?.RefreshIfStale();

			deferRows = true;
			try
			{
				Table[] all = lod.Tables.All;
				for (int t = 0; t < all.Length; t++)
				{
					Table table = all[t];
					for (int b = 0; b < table.BlockCount; b++)
					{
						ReadOnlySpan<Entity> rows = table.EntitiesIn(b);
						Span<BrainRef> refs = table.Column<BrainRef>(b);
						Span<BrainPosition> positions = table.Column<BrainPosition>(b);
						for (int i = 0; i < rows.Length; i++)
						{
							AIController brain = BrainAt(refs[i].Index, rows[i]);
							if (ReferenceEquals(brain, null))
							{
								continue;
							}
							if (brain == null)
							{
								destroyedInRefresh.Add(brain);
								continue;
							}
							Vector3 at = BodyPosition(brain);
							positions[i].X = at.x;
							positions[i].Y = at.y;
							positions[i].Z = at.z;
						}
					}
				}
				for (int i = 0; i < destroyedInRefresh.Count; i++)
				{
					Untrack(destroyedInRefresh[i]);
				}
			}
			finally
			{
				destroyedInRefresh.Clear();
				deferRows = false;
				AfterDeferral();
			}
			lod.PassDue = true;
		}

		/// <summary>
		/// Files a brain's NPC under a physics scene's bodies.
		/// </summary>
		/// <returns>Its index in that scene's member list.</returns>
		private int AddToScene(AIController brain, PhysicsScene scene)
		{
			if (!bodiesByScene.TryGetValue(scene, out SceneBodies bodies))
			{
				bodies = new SceneBodies();
				bodiesByScene[scene] = bodies;
			}
			bodies.Members.Add(brain);
			bodies.BuiltAtTick = -1;
			return bodies.Members.Count - 1;
		}

		/// <summary>
		/// Takes a brain's NPC out of its scene's bodies by swapping the last member into its
		/// place, and drops the scene's entry once it holds nobody — a stacked instance that has
		/// unloaded never comes back under the same physics scene.
		/// </summary>
		private void RemoveFromScene(AIController brain, Membership membership)
		{
			if (!bodiesByScene.TryGetValue(membership.Scene, out SceneBodies bodies))
			{
				return;
			}

			List<AIController> members = bodies.Members;
			int slot = membership.SceneSlot;
			if (slot < 0 || slot >= members.Count || !ReferenceEquals(members[slot], brain))
			{
				// Out of step with the record; fall back to a search rather than remove the wrong one.
				slot = members.IndexOf(brain);
				if (slot < 0)
				{
					return;
				}
			}

			int last = members.Count - 1;
			AIController moved = members[last];
			members[slot] = moved;
			members.RemoveAt(last);
			if (!ReferenceEquals(moved, brain) && slots.TryGetValue(moved, out Membership movedMembership))
			{
				movedMembership.SceneSlot = slot;
				slots[moved] = movedMembership;
			}
			bodies.BuiltAtTick = -1;

			if (members.Count == 0)
			{
				bodiesByScene.Remove(membership.Scene);
			}
		}

		/// <summary>
		/// The NPC bodies standing in <paramref name="scene"/> this network tick, or null when the
		/// host drives no NPC there.
		/// </summary>
		/// <remarks>
		/// Filled on the first request in each tick and shared by every request after it, so a
		/// scene nobody is separating in costs nothing and a crowded one costs one pass over its
		/// NPCs however many of them ask. Positions are read as the pass finds them: brains earlier
		/// in the tick have already stepped, which is fresher than the physics broadphase the
		/// overlap it replaced was reading.
		/// </remarks>
		/// <param name="scene">The physics scene.</param>
		/// <returns>The scene's grid, or null.</returns>
		internal AIBodyGrid GetBodyGrid(PhysicsScene scene)
		{
			if (!bodiesByScene.TryGetValue(scene, out SceneBodies bodies))
			{
				return null;
			}

			if (bodies.BuiltAtTick != tickCount)
			{
				bodies.BuiltAtTick = tickCount;
				bodies.Grid.Clear();

				List<AIController> members = bodies.Members;
				for (int i = 0; i < members.Count; ++i)
				{
					AIController member = members[i];
					/* Every NPC body that can stand beside one that separates, corpses included: the
					 * overlap this replaced returned any NPC collider on the layer, and a corpse keeps
					 * its collider. A quarantined brain's NPC still stands where it stopped.
					 *
					 * Not a Dormant one. Only the Active and Nearby tiers separate, near a player;
					 * Dormant means nobody is even within the Far band, so a Dormant body is never
					 * beside one that asks. Reading every dormant NPC's transform each tick (thousands
					 * on a loaded scene) was most of this pass. The tier is a field, checked before
					 * anything native is touched. */
					if (ReferenceEquals(member, null) || member.CurrentLodTier == AILodTier.Dormant)
					{
						continue;
					}
					if (member == null || !member.gameObject.activeInHierarchy)
					{
						continue;
					}
					ICharacter character = member.Character;
					if (character == null || character.Transform == null)
					{
						continue;
					}
					bodies.Grid.Add(character.Transform.position, member.IdentityKey);
				}
			}

			return bodies.Grid;
		}

		/// <summary>
		/// The ticking brain that drives the NPC <paramref name="collider"/> belongs to.
		/// </summary>
		/// <param name="collider">A collider a physics query returned.</param>
		/// <param name="brain">The brain, when the collider is on an NPC this host drives.</param>
		/// <returns>True when one was found.</returns>
		internal bool TryGetBrain(Collider collider, out AIController brain)
		{
			brain = null;
			return !ReferenceEquals(collider, null) && brainsByCollider.TryGetValue(collider, out brain) && brain != null;
		}

		/// <summary>
		/// Records a brain's failure and, once it has failed
		/// <see cref="MaxConsecutiveTickFaults"/> times in a row, takes it off the tick.
		/// </summary>
		/// <remarks>
		/// Logged through a <see cref="RepeatingFaultLog"/> per brain: the first failure in full,
		/// identical repeats as periodic counts. Isolating each brain was right — one broken brain
		/// must not stop every other NPC — but isolation alone turned a deterministic throw into a
		/// full stack trace every tick: fifty NPCs sharing a broken archetype wrote fifteen hundred
		/// a second. The quarantine line is written once and names the NPC, its archetype and its
		/// scene, so the log says why an NPC stopped thinking.
		/// </remarks>
		/// <param name="brain">The brain that threw.</param>
		/// <param name="ex">What it threw.</param>
		private void ReportFault(AIController brain, System.Exception ex)
		{
			if (!faults.TryGetValue(brain, out RepeatingFaultLog log))
			{
				log = new RepeatingFaultLog("AIBrainHost", $"Brain on {DescribeBrain(brain)}");
				faults[brain] = log;
			}
			log.Report(ex, Time.realtimeSinceStartupAsDouble);

			if (!ShouldQuarantine(log.ConsecutiveFailures))
			{
				return;
			}

			string description = DescribeBrain(brain);
			Untrack(brain);
			brain.Quarantine();

			Log.Error("AIBrainHost",
				$"Stopped the brain on {description} after {MaxConsecutiveTickFaults} consecutive failures. " +
				$"This NPC will not move or fight again until it respawns. Last failure: {ex}");
		}

		/// <summary>
		/// Whether a brain with this many failures in a row is taken off the tick. Pure, so the
		/// threshold can be pinned.
		/// </summary>
		/// <param name="consecutiveFailures">Failures since the brain last completed a run.</param>
		/// <returns>True to quarantine.</returns>
		public static bool ShouldQuarantine(int consecutiveFailures)
		{
			return consecutiveFailures >= MaxConsecutiveTickFaults;
		}

		/// <summary>
		/// Names a brain's NPC, archetype and scene for a log line.
		/// </summary>
		private static string DescribeBrain(AIController brain)
		{
			string name = brain != null ? brain.gameObject.name : "<destroyed>";
			string archetype = brain != null && brain.Archetype != null ? brain.Archetype.name : "none";
			string scene = brain != null ? brain.gameObject.scene.name : "?";
			long id = brain != null && brain.Character != null ? brain.Character.ID : 0;
			return $"'{name}' (ID {id}, archetype '{archetype}', scene '{scene}')";
		}

		/// <inheritdoc/>
		/// <remarks>The tick step: the brains think before the step's physics and movement prediction.</remarks>
		NetworkLoopSteps INetworkLoopStepCallback.GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

		/// <inheritdoc/>
		void INetworkLoopStepCallback.OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => OnTick();

		/// <summary>
		/// Runs one network tick of every brain: the tier walk for brains with a row, then the brains
		/// that schedule themselves, then the packs.
		/// </summary>
		private void OnTick()
		{
			++tickCount;
			long tickStart = AIBrainHostTimings.Now;

			if (lod == null && !schedulerRefused)
			{
				TryAttachScheduler();
			}
			if (lod != null)
			{
				FlushPendingRows();
				// Rows whose state changed since the last tick (outside it) move to their state's table first.
				FlushStateMoves();
				ApplyTierChanges();
				FeedPassIfDue();
				long walkStart = AIBrainHostTimings.Now;
				WalkTiers();
				timings.AddWalk(AIBrainHostTimings.Now - walkStart);
			}

			if (legacy.Count > 0)
			{
				long selfStart = AIBrainHostTimings.Now;
				int selfCount = legacy.Count;
				tickSnapshot.Clear();
				tickSnapshot.AddRange(legacy);

				for (int i = 0; i < tickSnapshot.Count; ++i)
				{
					AIController brain = tickSnapshot[i];

					/* Reference check first, then Unity's liveness check: an NPC destroyed outright
					 * (scene unload) never raised a despawn, and its brain is dropped here. */
					if (ReferenceEquals(brain, null) || brain == null)
					{
						if (!ReferenceEquals(brain, null))
						{
							Untrack(brain);
						}
						continue;
					}

					// Despawned earlier in this same tick by another brain's actions.
					if (!slots.ContainsKey(brain))
					{
						continue;
					}

					try
					{
						/* Only a completed run proves the brain healthy. A throw inside the pipeline
						 * recurs once per run, and the body-only ticks between runs must not reset the
						 * count, or a deterministic fault would never add up to a quarantine. */
						if (brain.Tick() && faults.Count > 0 && faults.TryGetValue(brain, out RepeatingFaultLog healed))
						{
							healed.ReportSuccess();
						}
					}
					catch (System.Exception ex)
					{
						// One broken brain must not stop every other NPC in the process.
						ReportFault(brain, ex);
					}
				}

				tickSnapshot.Clear();
				timings.AddSelfScheduled(AIBrainHostTimings.Now - selfStart, selfCount);
			}

			/* Every body the brains stepped this tick moves now, in one batch: paths, steering, the NavMesh move, the ground
			 * and the transform writes (NpcMovementSystem). After the walk and the self-scheduled brains, which only
			 * handed it their inputs, and before the packs, which read where their members stand. */
			if (movement != null)
			{
				long moveStart = AIBrainHostTimings.Now;
				try
				{
					movement.Tick();
				}
				catch (Exception ex)
				{
					movementFaults ??= new RepeatingFaultLog("AIBrainHost", "NPC movement system");
					movementFaults.Report(ex, Time.realtimeSinceStartupAsDouble);
				}
				timings.AddMovement(AIBrainHostTimings.Now - moveStart, movement.LastSteppedCount, movement.LastMovedCount);
			}

			// The town watch's bookkeeping: a float add per tick, a pass a second over the wards that are after somebody.
			Watch.Tick(tickDelta);

			long packStart = AIBrainHostTimings.Now;
			TickGroups();
			long tickEnd = AIBrainHostTimings.Now;
			timings.AddPacks(tickEnd - packStart);
			timings.AddHostTick(tickEnd - tickStart);
			if (timings.Advance(tickDelta))
			{
				LogTimings();
			}
		}

		/// <summary>Logs a throwing movement tick in full once and then as periodic counts, as a brain's faults are.</summary>
		private RepeatingFaultLog movementFaults;

		/// <summary>Main-thread time of this host's ticks, logged once a minute (<see cref="AIBrainHostTimings"/>).</summary>
		private readonly AIBrainHostTimings timings = new AIBrainHostTimings();

		/// <summary>Rows per tier table, reused by the summary.</summary>
		private readonly int[] tierRowCounts = new int[4];

		private void LogTimings()
		{
			int[] tiers = null;
			if (lod != null)
			{
				for (int t = 0; t < tierRowCounts.Length; t++)
				{
					tierRowCounts[t] = lod.Tables.CountIn((BrainTier)t);
				}
				tiers = tierRowCounts;
				timings.ActiveCapped = lod.CappedLastPass;
			}
			timings.Paths = movement != null ? movement.TakePathCounts() : default;
			string summary = timings.Summarize(tiers, legacy.Count);
			if (summary != null)
			{
				Log.Info("AIBrainHost", summary);
			}
		}

		/// <summary>
		/// Runs one network tick of the host as the time manager would: tests drive a host that has
		/// no network manager this way.
		/// </summary>
		internal void TickOnce() => OnTick();

		/// <summary>
		/// Runs one network tick of every pack, after the brains have run theirs.
		/// </summary>
		/// <remarks>
		/// After, so a pack evaluates what its members did this tick. Each pack gates itself onto
		/// its own AI tick and its members' LOD (<see cref="NPCGroup.Tick"/>), so most calls return
		/// on a counter. A pack that throws is reported through its own
		/// <see cref="RepeatingFaultLog"/> and the rest carry on; unlike a brain it is not
		/// quarantined, because nothing it computes is needed for its members to keep fighting.
		/// </remarks>
		private void TickGroups()
		{
			if (groups.Count == 0)
			{
				return;
			}

			groupSnapshot.Clear();
			groupSnapshot.AddRange(groups);

			for (int i = 0; i < groupSnapshot.Count; ++i)
			{
				NPCGroup group = groupSnapshot[i];

				// Released earlier in this same walk, or by a brain's actions this tick.
				if (group.Released || group.Host != this)
				{
					continue;
				}

				try
				{
					if (group.Tick(tickDelta, groupTicksPerAiUpdate))
					{
						group.Faults?.ReportSuccess();
					}
				}
				catch (System.Exception ex)
				{
					group.Faults ??= new RepeatingFaultLog("AIBrainHost", $"Pack of {group.MemberCount} ({group.Tactic})");
					group.Faults.Report(ex, Time.realtimeSinceStartupAsDouble);
				}
			}

			groupSnapshot.Clear();
		}
	}
}
