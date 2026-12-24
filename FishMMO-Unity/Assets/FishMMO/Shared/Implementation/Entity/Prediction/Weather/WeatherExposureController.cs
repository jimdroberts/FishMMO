using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Client;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;
using Nucleus.Systems;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
using EntityLink = FishMMO.Core.EntityLink;
using WeatherExposureState = FishMMO.Core.WeatherExposureState;
using WeatherExposureStateRules = FishMMO.Core.WeatherExposureStateRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// Turns the weather a character is standing in into buffs — wet, chilled, wind-burnt — and does
	/// it inside the prediction replicate, so the owner sees the state change at the moment it earns
	/// it rather than a round trip later.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Who simulates.</b> The server and the owning client, called by
	/// <see cref="CharacterPredictionController"/> in <see cref="PredictionOrder"/> like every other
	/// controller. An observer never runs it: observer prediction is off on every prefab, and the buffs
	/// it applies reach observers the way all buffs do.
	/// </para>
	/// <para>
	/// <b>Where it lives.</b> On the character's prefab, adding its component
	/// (<see cref="WeatherExposureControllerComponent"/>) to the character's first system, so it is predicted and replayed
	/// with the character. Its network lifecycle comes from the character as a <see cref="CharacterBehaviour"/>'s does
	/// (<see cref="CharacterParts.Forward"/>), with the same proxies onto the character.
	/// </para>
	/// <para>
	/// <b>Why it can be predicted at all.</b> Everything it reads is a pure function of the tick and
	/// the position. The weather timeline is deterministic from its seed and clock anchor, both of
	/// which the client already holds; shelter is a point-in-collider test
	/// (<see cref="WeatherVolume.Contains"/>, and so <c>RegionGeometry.ContainsPoint</c>) rather than
	/// a physics trigger, which matters because triggers poll in <c>OnPostPhysicsSimulation</c>,
	/// outside the replicate, are not rolled back, and re-fire their Enter/Exit on every replay
	///. So the owner can work out the same answer the server will, and a replay of the same
	/// tick gives the same answer again.
	/// </para>
	/// <para>
	/// <b>Which clock.</b> The weather is evaluated at a SYNCHRONISED tick, and the replicate's tick
	/// is the owner's unsynchronised counter: see <see cref="WeatherExposureTick"/>, which is where
	/// that conversion lives and is tested.
	/// </para>
	/// <para>
	/// <b>No new field in the input.</b> Nothing is sent up from the client; the whole step is
	/// derived from the tick, the character's own position and the timeline both sides already have
	///. What does ride the reconcile is the levels, because they are timers — see
	/// <see cref="WeatherExposureControllerComponent.Exposure"/>.
	/// </para>
	/// </remarks>
	[DisallowMultipleComponent]
	public class WeatherExposureController : NucleusBehaviour<WeatherExposureControllerComponent>, ICharacterBehaviour, ICharacterPart, IPredictableController, IPlayerStateStaged
	{
		/// <summary>
		/// After movement (KCCPlayer, <see cref="PredictionOrder.Motor"/>) so the position is this tick's, and before buffs
		/// (BuffController, <see cref="PredictionOrder.Buffs"/>) so a buff applied here is ticked in the same step rather than the
		/// next one.
		/// </summary>
		public int Order => PredictionOrder.WeatherExposure;

		// ── The character (CharacterBehaviour's surface) ───────────────

		/// <summary>Reference to the character this behaviour is attached to.</summary>
		public ICharacter Character { get; protected set; }

		/// <summary>Reference to the player character, if applicable.</summary>
		public IPlayerCharacter PlayerCharacter { get; protected set; }

		/// <summary>True if this behaviour has been initialized for its character.</summary>
		public bool Initialized { get; private set; }

		/// <summary>
		/// Initializes this behaviour for the specified character, registers it, and calls custom initialization.
		/// Only runs once per behaviour instance.
		/// </summary>
		/// <param name="character">The character to initialize for.</param>
		public void InitializeOnce(ICharacter character)
		{
			if (Initialized || character == null)
			{
				return;
			}

			Initialized = true;
			Character = character;
			PlayerCharacter = character as IPlayerCharacter;
			Host = character as BaseCharacter;
			Character.RegisterCharacterBehaviour(this);

			InitializeOnce();
		}

		/// <summary>Called after registration for custom initialization logic. Override in derived classes.</summary>
		public virtual void InitializeOnce() { }

		/// <summary>The character, whose network state the behaviour reads (as a part does).</summary>
		protected BaseCharacter Host { get; private set; }

		protected NetworkSystemObject NetworkObject => Host is not null ? Host.NetworkObject : null;
		protected bool IsOwner => Host is not null && Host.IsOwner;
		protected bool IsServerInitialized => Host is not null && Host.IsServerInitialized;
		protected bool IsServerStarted => Host is not null && Host.IsServerStarted;
		protected bool IsClientInitialized => Host is not null && Host.IsClientInitialized;
		protected bool IsClientStarted => Host is not null && Host.IsClientStarted;
		protected CoreManager NetworkManager => Host is not null ? Host.NetworkManager : null;
		protected bool IsSpawned => Host is not null && Host.IsSpawned;
		protected ClientManager ClientManager => Host is not null ? Host.ClientManager : null;
		protected ServerManager ServerManager => Host is not null ? Host.ServerManager : null;
		protected NetworkLoopManager NetworkLoopManager => Host is not null ? Host.NetworkLoopManager : null;

		/// <summary>The connection that controls the character (<see cref="ICharacter.Owner"/>).</summary>
		protected Connection Owner => Host is not null ? Host.Owner : null;

		/// <summary>
		/// False while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/> takes the
		/// character from the pool: whichever of the character's first-system contributors wakes first rents the system, so
		/// this one holds it unstarted for <see cref="PersistentPool.Spawn"/> as the character does.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Unity Awake callback. Called before InitializeOnce; character reference will not be set yet.
		/// Use for early setup logic.
		/// </summary>
		protected override void Awake()
		{
			base.Awake();
			OnAwake();
		}

		/// <summary>Called before InitializeOnce, character will not be set yet. Override for early setup.</summary>
		public virtual void OnAwake() { }

		/// <summary>Unity OnDestroy callback. Unregisters this behaviour from its character and calls custom cleanup.</summary>
		protected override void OnDestroy()
		{
			base.OnDestroy();
			OnDestroying();
			if (Character != null)
			{
				Character.UnregisterCharacterBehaviour(this);
			}
			Character = null;
			PlayerCharacter = null;
			Host = null;
		}

		/// <summary>Called during OnDestroy for custom cleanup logic. Override in derived classes.</summary>
		public virtual void OnDestroying() { }

		/// <summary>Called after Character.OnStartClient. Use this for local client initialization.</summary>
		public virtual void OnStartCharacter() { }

		/// <summary>Called right before Character.OnStopClient. Use this for local client cleanup.</summary>
		public virtual void OnStopCharacter() { }

		void ICharacterPart.NoteNetworkRole(bool serverStarted) { }

		/// <summary>Both peers: the character's network object started (forwarded by the character).</summary>
		public virtual void OnStartNetwork() { }

		/// <summary>Client: the character started on this client (forwarded by the character, after its own start).</summary>
		public virtual void OnStartClient() { }

		/// <summary>Client: the character is stopping on this client (forwarded before the character's own stop).</summary>
		public virtual void OnStopClient() { }

		/// <summary>Client: the character's controller changed on a client that controls it now or did before.</summary>
		public virtual void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>Server: the character started on the server (forwarded by the character).</summary>
		public virtual void OnStartServer() { }

		/// <summary>Server: the character is stopping on the server (forwarded by the character).</summary>
		public virtual void OnStopServer() { }

		// ── Exposure ────────────────────────────────────────────────────

		[Header("Exposure")]
		[Tooltip("The states this character can be put into by the weather. Empty: the controller does nothing.")]
		public List<WeatherExposureTemplate> States = new List<WeatherExposureTemplate>();

		[Tooltip("States that exist only where two or more of the above do at once: soaked AND chilled is frozen. Evaluated from the levels, so they cost nothing on the wire.")]
		public List<WeatherExposureRecipe> Recipes = new List<WeatherExposureRecipe>();

		[Tooltip("How often the weather is sampled, in seconds. The level is stepped by exactly this much each time, so a slower sample is cheaper without changing how fast a state builds.")]
		[Range(0.1f, 5f)] public float SampleSeconds = 1f;

		[Tooltip("Log every level change. Very noisy; for working on exposure only.")]
		public bool VerboseLogging;

		/// <summary>
		/// The mutable half (the templates hold none): each state's level, which states and recipes hold their buff, and
		/// which states a recipe is holding the buff for, by position in <see cref="OrderedStates"/> and
		/// <see cref="OrderedRecipes"/>. The <see cref="WeatherExposureState"/> on the character's Core entity once it has
		/// one (<see cref="Exposure"/>); this copy only until then.
		/// </summary>
		/// <remarks>
		/// Which recipes hold is derived from the levels, so never sent; which states hold is kept so a buff is applied and
		/// released once, not every tick.
		/// </remarks>
		private WeatherExposureState localExposure;

		/// <summary>The entity whose <see cref="WeatherExposureState"/> was last found, and its store, so the next lookup skips the character.</summary>
		private EntityLink exposureLink;
		private FishMMO.Core.ComponentStore<WeatherExposureState> exposureStore;

		/// <summary>
		/// The exposure state: the <see cref="WeatherExposureState"/> on the character's Core entity when it has one (the
		/// exposure module gives one to every player and NPC), else <see cref="localExposure"/>. Finding the entity's copy
		/// moves the local one onto it.
		/// </summary>
		/// <remarks>
		/// A reference into a component store, which moves when the store grows: take it again after anything that could add
		/// an entity (applying a buff, say), never hold it across one. The arrays it holds are objects and stay where they are,
		/// so a caller takes those once and keeps them.
		/// </remarks>
		private ref WeatherExposureState Exposure
		{
			get
			{
				FishMMO.Core.ComponentStore<WeatherExposureState> store = exposureStore;
				if (store is not null)
				{
					if (exposureLink.World.IsAlive(exposureLink.Entity) && store.TryGetIndex(exposureLink.Entity, out int index))
					{
						return ref store.At(index);
					}
					// The entity ended under the character (its stop or reset): what it held went with it.
					exposureLink = EntityLink.None;
					exposureStore = null;
				}
				return ref FindExposure();
			}
		}

		/// <summary>The entity's exposure when the character now has it (moving <see cref="localExposure"/> onto it), else <see cref="localExposure"/>.</summary>
		private ref WeatherExposureState FindExposure()
		{
			if (Character is IEntityLinked linked)
			{
				EntityLink link = linked.CoreLink;
				if (link.IsValid)
				{
					FishMMO.Core.ComponentStore<WeatherExposureState> store = link.World.Store<WeatherExposureState>();
					if (store.TryGetIndex(link.Entity, out int index))
					{
						exposureLink = link;
						exposureStore = store;
						// The entity's copy starts empty (the archetype's default); everything held here so far is the character's.
						ref WeatherExposureState entityExposure = ref store.At(index);
						entityExposure = localExposure;
						localExposure = default;
						return ref entityExposure;
					}
				}
			}
			return ref localExposure;
		}

		/// <summary><see cref="Exposure"/>, laid out for <see cref="OrderedStates"/> and <see cref="OrderedRecipes"/>.</summary>
		private ref WeatherExposureState LaidOut()
		{
			int stateCount = EnsureOrdered().Count;
			int recipeCount = EnsureRecipes().Count;
			ref WeatherExposureState exposure = ref Exposure;
			WeatherExposureStateRules.LayOutStates(ref exposure, stateCount);
			WeatherExposureStateRules.LayOutRecipes(ref exposure, recipeCount);
			return ref exposure;
		}

		/// <summary>The position of the state with <paramref name="templateID"/> in <see cref="OrderedStates"/>, or -1.</summary>
		private int StateIndex(int templateID)
		{
			List<WeatherExposureTemplate> states = EnsureOrdered();
			for (int i = 0; i < states.Count; i++)
			{
				if (states[i].ID == templateID)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>The position of the recipe with <paramref name="recipeID"/> in <see cref="OrderedRecipes"/>, or -1.</summary>
		private int RecipeIndex(int recipeID)
		{
			List<WeatherExposureRecipe> recipes = EnsureRecipes();
			for (int i = 0; i < recipes.Count; i++)
			{
				if (recipes[i].ID == recipeID)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>Server: the weather tick the last step ran on, and whether one has (views onto <see cref="Exposure"/>).</summary>
		private ref uint lastServerStepTick => ref Exposure.LastServerStepTick;
		private ref bool hasLastServerStepTick => ref Exposure.HasLastServerStep;

		/// <summary>Bound once so evaluating a recipe does not allocate a closure every tick.</summary>
		private Func<WeatherExposureTemplate, float> levelReader;

		/// <summary>Recipes with their nulls and duplicates removed, in a stable order.</summary>
		private List<WeatherExposureRecipe> orderedRecipes;

		/// <summary>Reused so a per-tick snapshot does not allocate.</summary>
		private ExposureReconcileEntry[] snapshot;
		private bool snapshotDirty = true;

		/// <summary>Sorted once on first use; the reconcile array's order must be stable.</summary>
		private List<WeatherExposureTemplate> ordered;

		/// <summary>The level of one state, 0..1 (0 for a state this controller does not have). For the recipes, the UI and tests.</summary>
		public float LevelOf(WeatherExposureTemplate state)
		{
			if (state == null)
			{
				return 0f;
			}
			int index = StateIndex(state.ID);
			return index >= 0 ? LaidOut().Levels[index] : 0f;
		}

		/// <summary>True while the state's buff is held.</summary>
		public bool IsHolding(WeatherExposureTemplate state)
		{
			int index = state != null ? StateIndex(state.ID) : -1;
			return index >= 0 && LaidOut().Held[index];
		}

		/// <summary>True while the recipe is satisfied and holding its buff.</summary>
		public bool IsHolding(WeatherExposureRecipe recipe)
		{
			int index = recipe != null ? RecipeIndex(recipe.ID) : -1;
			return index >= 0 && LaidOut().RecipesHeld[index];
		}

		/// <summary>True while a recipe is holding this state's buff in its place.</summary>
		public bool IsSuppressed(WeatherExposureTemplate state)
		{
			int index = state != null ? StateIndex(state.ID) : -1;
			return index >= 0 && LaidOut().Suppressed[index];
		}

		/// <summary>Every recipe this controller can satisfy, nulls and duplicates removed.</summary>
		public IReadOnlyList<WeatherExposureRecipe> OrderedRecipes => EnsureRecipes();

		private List<WeatherExposureRecipe> EnsureRecipes()
		{
			if (orderedRecipes != null)
			{
				return orderedRecipes;
			}
			orderedRecipes = new List<WeatherExposureRecipe>();
			for (int i = 0; i < Recipes.Count; i++)
			{
				if (Recipes[i] != null && !orderedRecipes.Contains(Recipes[i]))
				{
					EnsureCached(Recipes[i], Recipes[i].name);
					orderedRecipes.Add(Recipes[i]);
				}
			}
			// By ID. Nothing of a recipe goes on the wire, so this is not the serializer's stable
			// order — it is only so two peers evaluate the same recipes in the same sequence, which
			// matters the moment two recipes suppress the same state.
			orderedRecipes.Sort((a, b) => a.ID.CompareTo(b.ID));
			return orderedRecipes;
		}

		/// <summary>Every state this controller can enter, in reconcile order.</summary>
		public IReadOnlyList<WeatherExposureTemplate> OrderedStates => EnsureOrdered();

		private List<WeatherExposureTemplate> EnsureOrdered()
		{
			if (ordered != null)
			{
				return ordered;
			}
			ordered = new List<WeatherExposureTemplate>();
			for (int i = 0; i < States.Count; i++)
			{
				if (States[i] != null && !ordered.Contains(States[i]))
				{
					EnsureCached(States[i], States[i].name);
					ordered.Add(States[i]);
				}
			}
			// By ID, matching every other reconcile array: the list member is written entry by
			// entry over what it holds, so an unstable order would resend every entry every change.
			ordered.Sort((a, b) => a.ID.CompareTo(b.ID));
			return ordered;
		}

		/// <summary>
		/// Gives a template its deterministic ID if nothing has yet.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A cached template's ID comes from <c>AddToCache</c>, which the addressables loader calls on
		/// everything it loads. These templates need not be addressable — the prefab references them
		/// directly, so Unity loads them with it — and an asset that arrives that way has an ID of
		/// ZERO. That is not a harmless zero. Every state would share it, so the reconcile array's
		/// sort would be arbitrary and its entries indistinguishable; and
		/// <see cref="WeatherExposureTemplate.Get{T}"/> could never find one again, so no buff would
		/// survive a reconcile. <see cref="WeatherHost"/> guards its layer templates the same way and
		/// for the same reason.
		/// </para>
		/// <para>
		/// The ID is a hash of the type name and the asset name, so every peer derives the same one
		/// from the same asset without anything being sent.
		/// </para>
		/// </remarks>
		private static void EnsureCached(ICachedObject cached, string assetName)
		{
			if (cached.ID == 0)
			{
				cached.AddToCache(assetName);
			}
		}

		/// <inheritdoc />
		public void PopulateInput(ref CharacterReplicateData input)
		{
			// Nothing. The step needs no client input — see the class remarks.
		}

		/// <inheritdoc />
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)
		{
			List<WeatherExposureTemplate> states = EnsureOrdered();
			if (states.Count == 0 || Character == null)
			{
				// Recipes read state levels and nothing else, so with no states there is nothing for
				// one to be made of either.
				return;
			}

			// The first step after a restore, before anything reads the holds: settled from the restored buffs.
			if (serverHoldsPending)
			{
				ApplyServerHolds();
			}

			// The clock and the role are read once and handed to the tick mapping, which would otherwise read both again.
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			bool isServer = IsServerStarted;
			uint weatherTick = WeatherExposureTick.Resolve(Host, networkLoopManager, isServer, input.GetTick());
			double tickDelta = networkLoopManager is not null ? networkLoopManager.TickDelta() : FishMMO.Core.WeatherExposureRules.DefaultTickDelta;

			// Sampled on a tick boundary derived from the WEATHER tick, so the server and the owner
			// sample on exactly the same ticks and a replay repeats the same ones. A wall clock, or
			// a counter of this controller's own, would drift between the two and put the buff on at
			// a different moment on each. Shifted by this character's phase, which both peers derive
			// from its system id, so a scene's characters do not all sample on one tick.
			uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(SampleSeconds, tickDelta);
			uint phase = FishMMO.Core.WeatherExposureRules.SamplePhase(SamplePhaseKey, interval);
			if (!FishMMO.Core.WeatherExposureRules.IsSampleTick(weatherTick, interval, phase))
			{
				return;
			}
			/* Once per weather tick on the server, whose weather tick is its own clock: when it runs two of the owner's inputs
			 * in one tick (draining a queue left deep by a stall) both read the same tick, and the step ran twice. The owner
			 * maps each input to its own weather tick, so a replay repeats steps on purpose and is not limited. */
			if (isServer)
			{
				if (hasLastServerStepTick && weatherTick == lastServerStepTick)
				{
					return;
				}
				lastServerStepTick = weatherTick;
				hasLastServerStepTick = true;
			}

			float seconds = (float)(interval * tickDelta);
			Step(weatherTick, seconds, input.GetPredictionTick());
		}

		/// <summary>This controller's sleep handle on the batched player step (<see cref="PlayerStateWake"/>).</summary>
		private PlayerStateWake stageWake;

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			stageWake = wake;
		}

		/// <inheritdoc />
		/// <remarks>
		/// <para>
		/// Exposure has nothing for the stage to step: it hands over only the ticks on which <see cref="OnReplicate"/> would do
		/// nothing at all, which is every tick but one in each sample interval. On those, OnReplicate reads the clock, finds
		/// the tick is not a sample tick and returns, touching no state (the once-per-weather-tick guard is past that return,
		/// so it only ever matters on a sample tick). A sample tick is answered false and runs through OnReplicate as before,
		/// on the main thread, because a step reads the scene's weather volumes and applies and removes buffs.
		/// </para>
		/// <para>
		/// Asked only on a dedicated server's live step, where the weather tick is the server's own tick and the input's tick
		/// plays no part (<see cref="WeatherExposureTick"/>), so the answer needs neither the role nor the reconcile pairing.
		/// </para>
		/// <para>
		/// <b>And it sleeps</b> (<see cref="PlayerStateWake"/>), so the ticks between samples cost nothing at all: the
		/// prediction controller does not call it again until the server's next sample tick, on which the schedule of every
		/// sleeping exposure controller wakes it (<see cref="WeatherExposureWakeSchedule"/>, before the players step). The
		/// wake is by the server's own tick, the weather tick, because the input's tick does not keep step with it: a tick
		/// without input repeats the last input's number, so a sleep counted in input ticks would sleep through a sample.
		/// Nothing it keeps is counted in ticks, and nothing from outside changes what a non-sample tick does (it returns
		/// before reading anything), so there is nothing to bring up after a sleep; death, a teleport or a reset are read on
		/// the sample tick itself, as before.
		/// </para>
		/// </remarks>
		public bool HandOffToStage(uint tick, bool created)
		{
			List<WeatherExposureTemplate> states = EnsureOrdered();
			if (states.Count == 0 || Character == null)
			{
				// OnReplicate returns before anything else for these too, on every tick: asleep for good.
				stageWake?.SleepUntil(PlayerStateWake.NoDueTick);
				return true;
			}
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			double tickDelta = networkLoopManager is not null ? networkLoopManager.TickDelta() : FishMMO.Core.WeatherExposureRules.DefaultTickDelta;
			// Asleep from the next tick; this one still runs below when it samples.
			uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(SampleSeconds, tickDelta);
			SleepUntilNextSample(networkLoopManager, interval, FishMMO.Core.WeatherExposureRules.SamplePhase(SamplePhaseKey, interval));
			return SkipsServerTick(networkLoopManager is not null ? networkLoopManager.Tick : WeatherExposureTick.Unset, tickDelta);
		}

		/// <summary>The schedule that wakes this controller on its sample ticks while it sleeps, and the interval it is listed under.</summary>
		private WeatherExposureWakeSchedule wakeSchedule;
		internal uint WakeInterval;
		internal uint WakePhase;
		internal int WakeIndex = -1;

		/// <summary>A key set by tests in place of the object id; negative reads the object's own.</summary>
		private int samplePhaseKeyOverride = -1;

		/// <summary>
		/// What this character's sample phase is taken from (<see cref="FishMMO.Core.WeatherExposureRules.SamplePhase"/>): its
		/// system's id (<see cref="NetworkSystem.Id"/>, the character's first system, which this behaviour is on), the same on
		/// the server and every client; zero while it has none (<see cref="NetworkSystem.UnsetId"/>).
		/// </summary>
		/// <remarks>The id's low 31 bits, so every id reads as a positive key the rule takes a phase from.</remarks>
		internal int SamplePhaseKey
		{
			get
			{
				if (samplePhaseKeyOverride >= 0)
				{
					return samplePhaseKeyOverride;
				}
				NetworkSystem networkSystem = NetworkSystem;
				uint id = networkSystem is not null ? networkSystem.Id : NetworkSystem.UnsetId;
				return id != NetworkSystem.UnsetId ? (int)(id & 0x7FFFFFFFu) : 0;
			}
			set => samplePhaseKeyOverride = value;
		}

		/// <summary>True while the controller sleeps on the batched step (tests).</summary>
		internal bool IsAsleepOnStage => stageWake is not null && stageWake.IsAsleep;

		/// <summary>
		/// Sleeps until the schedule wakes it on the next sample tick of <paramref name="interval"/>; stays awake when there is
		/// no clock to schedule by (it is then called every tick, as before).
		/// </summary>
		private void SleepUntilNextSample(NetworkLoopManager networkLoopManager, uint interval, uint phase)
		{
			if (stageWake is null)
			{
				return;
			}
			// Listed once; again only when the interval or the phase changes (the setting, the tick rate or the system id did).
			if (wakeSchedule is null || interval != WakeInterval || phase != WakePhase || WakeIndex < 0)
			{
				WeatherExposureWakeSchedule schedule = WeatherExposureWakeSchedule.For(networkLoopManager);
				if (schedule is null)
				{
					return;
				}
				LeaveWakeSchedule();
				schedule.Add(this, interval, phase);
				wakeSchedule = schedule;
			}
			stageWake.SleepUntil(PlayerStateWake.NoDueTick);
		}

		/// <summary>Leaves the wake schedule (a reset, a stop).</summary>
		private void LeaveWakeSchedule()
		{
			wakeSchedule?.Remove(this);
			wakeSchedule = null;
		}

		/// <summary>The schedule's wake on a sample tick: called on the next batched step.</summary>
		internal void WakeForSample()
		{
			stageWake?.Wake();
		}

		/// <summary>Something outside the batched step changed the exposure: called on the next batched step.</summary>
		private void WakeFromStage()
		{
			stageWake?.Wake();
		}

		/// <summary>Both peers: the character's network object is stopping (forwarded by the character).</summary>
		public virtual void OnStopNetwork()
		{
			LeaveWakeSchedule();
		}

		/// <summary>
		/// True when a server replicate on <paramref name="serverTick"/> is not a sample tick, so <see cref="OnReplicate"/>
		/// would return without a step. Split out so the decision can be tested without a spawned object.
		/// </summary>
		internal bool SkipsServerTick(uint serverTick, double tickDelta)
		{
			uint weatherTick = FishMMO.Core.WeatherExposureRules.ServerWeatherTick(serverTick);
			uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(SampleSeconds, tickDelta);
			return !FishMMO.Core.WeatherExposureRules.IsSampleTick(weatherTick, interval,
				FishMMO.Core.WeatherExposureRules.SamplePhase(SamplePhaseKey, interval));
		}

		// ── Sampled on the workers (server) ──────────────────────────

		/// <summary>True while this holds a sample worked out on the workers for its next step (<see cref="WeatherExposureWorkers"/>).</summary>
		private bool prefetchHeld;
		/// <summary>The worker pass the held sample came from, and its scene's place in that pass.</summary>
		private int prefetchPass;
		private int prefetchSlot;
		/// <summary>What the held sample was taken for: the weather tick, the scene and the position.</summary>
		private uint prefetchTick;
		private UnityEngine.SceneManagement.Scene prefetchScene;
		private Vector3 prefetchPosition;
		private WeatherReading prefetchReading;
		/// <summary>The character's motor, looked up once: where the motor step has put the character before it is moved there.</summary>
		private KCCPlayer prefetchMotor;
		private bool prefetchMotorLooked;

		/// <summary>
		/// Main thread, after the players' motors have stepped and before their ticks finish: where and in which scene this
		/// character's sample on <paramref name="weatherTick"/> will be taken, if the server's step will take one. False when it
		/// will not sample (not the server, no states, dead, already stepped on this weather tick) or has nothing to sample in.
		/// </summary>
		/// <remarks>
		/// The position is the motor's, which its tick then writes to the transform the step reads; anything that moves the
		/// character in between only makes the step's key differ, and the step then samples as before.
		/// </remarks>
		internal bool TryPrefetchKey(uint weatherTick, out UnityEngine.SceneManagement.Scene scene, out Vector3 position)
		{
			scene = default;
			position = default;
			if (!IsServerStarted || Character == null || EnsureOrdered().Count == 0)
			{
				return false;
			}
			if (hasLastServerStepTick && weatherTick == lastServerStepTick)
			{
				return false;
			}
			if (Character.IsFlagged(CharacterFlags.IsDead))
			{
				return false;
			}
			GameObject gameObject = Character.GameObject;
			if (gameObject == null)
			{
				return false;
			}
			scene = gameObject.scene;
			if (!prefetchMotorLooked)
			{
				prefetchMotor = gameObject.GetComponent<KCCPlayer>();
				prefetchMotorLooked = true;
			}
			position = prefetchMotor != null && prefetchMotor.Motor != null
				? prefetchMotor.Motor.TransientPosition
				: Character.Transform.position;
			return true;
		}

		/// <summary>Main thread: holds a sample worked out on the workers for this character's next step.</summary>
		internal void HoldPrefetch(int pass, int slot, uint weatherTick, UnityEngine.SceneManagement.Scene scene, Vector3 position, in WeatherReading reading)
		{
			prefetchHeld = true;
			prefetchPass = pass;
			prefetchSlot = slot;
			prefetchTick = weatherTick;
			prefetchScene = scene;
			prefetchPosition = position;
			prefetchReading = reading;
		}

		/// <summary>
		/// The held sample, when it is the one this step would take: the same tick, scene and position (to the bit), and nothing
		/// it read has moved since. Always lets go of it. In <see cref="WeatherOnWorkersMode.Check"/> the step's own sample is
		/// taken as well, compared and answered with.
		/// </summary>
		private bool TakePrefetched(UnityEngine.SceneManagement.Scene scene, Vector3 position, uint weatherTick, out WeatherReading reading)
		{
			prefetchHeld = false;
			reading = default;
			bool stands = prefetchTick == weatherTick
				&& prefetchScene == scene
				&& WeatherExposureWorkers.SameBits(prefetchPosition, position)
				&& WeatherExposureWorkers.Stands(prefetchPass, prefetchSlot);
			if (!stands)
			{
				WeatherExposureWorkers.Missed++;
				return false;
			}
			if (WeatherExposureWorkers.Mode == WeatherOnWorkersMode.Check)
			{
				reading = WeatherQuery.Sample(scene, position, weatherTick);
				WeatherExposureWorkers.Checked++;
				if (!WeatherExposureWorkers.SameBits(reading, prefetchReading))
				{
					WeatherExposureWorkers.Disagreed++;
				}
				return true;
			}
			WeatherExposureWorkers.Taken++;
			reading = prefetchReading;
			return true;
		}

		/// <summary>
		/// One exposure step: what the weather is doing here, what that drives each state to, and
		/// which buffs go on or come off as a result.
		/// </summary>
		private void Step(uint weatherTick, float seconds, PredictionTick predictionTick)
		{
			List<WeatherExposureTemplate> states = EnsureOrdered();
			// The array, not the state: it stays put while the buffs below may move the store.
			float[] levels = LaidOut().Levels;
			bool dead = Character.IsFlagged(CharacterFlags.IsDead);

			// A dead character stops gathering exposure but still sheds it, so a corpse is not
			// frozen solid for ever and a raise does not start in a hole.
			WeatherReading sample = default;
			bool sampled = false;
			if (!dead && Character.GameObject != null)
			{
				UnityEngine.SceneManagement.Scene scene = Character.GameObject.scene;
				Vector3 position = Character.Transform.position;
				// The server's sample, worked out on the workers after the motors, when it still stands (WeatherExposureWorkers).
				if (!prefetchHeld || !TakePrefetched(scene, position, weatherTick, out sample))
				{
					sample = WeatherQuery.Sample(scene, position, weatherTick);
				}
				sampled = true;
			}

			float exposure = sampled ? sample.Exposure : 0f;

			/* Three passes, and the order is the point.
			 *
			 * Every level moves first, because a recipe is a verdict on the levels and all of them
			 * have to be this tick's before any verdict is taken. Then the recipes are judged, which
			 * is also what decides which states are having their buff held for them. Only then do
			 * buffs move. Done in one pass instead, a state would apply its own buff and a recipe
			 * would take it straight off again in the same tick — a spurious apply and remove on
			 * every single tick of the combined state, each one a message to every observer. */
			for (int i = 0; i < states.Count; i++)
			{
				WeatherExposureTemplate template = states[i];
				float level = levels[i];
				// The whole sample: the blended channels, the driver's air, the physical temperature
				// and how sheltered this spot is, all from the one reading taken above.
				float drive = sampled ? template.Drive(sample) : 0f;
				float next = template.Step(level, drive, seconds, exposure);

				if (!Mathf.Approximately(next, level))
				{
					levels[i] = next;
					MarkSnapshotDirty();
					if (VerboseLogging)
					{
						Log.Debug("WeatherExposureController", $"{template.DisplayName}: {level:0.000} -> {next:0.000} (drive {drive:0.000}, exposure {exposure:0.00})");
					}
				}
			}

			EvaluateRecipes();

			for (int i = 0; i < states.Count; i++)
			{
				ApplyOrRelease(states[i], i, levels[i], predictionTick);
			}

			List<WeatherExposureRecipe> recipes = EnsureRecipes();
			for (int i = 0; i < recipes.Count; i++)
			{
				ApplyOrReleaseRecipe(recipes[i], i, predictionTick);
			}
		}

		/// <summary>
		/// Decides which recipes hold from the levels as they now stand, and which states are having
		/// their buff held by one.
		/// </summary>
		/// <remarks>
		/// Rebuilt from scratch each time rather than patched, so the suppressed set cannot drift out
		/// of step with the recipes that caused it — a state stops being suppressed the moment the
		/// last recipe using it lets go, with no bookkeeping to forget.
		/// </remarks>
		private void EvaluateRecipes()
		{
			List<WeatherExposureRecipe> recipes = EnsureRecipes();
			ref WeatherExposureState exposure = ref LaidOut();
			bool[] suppressed = exposure.Suppressed;
			bool[] recipesHeld = exposure.RecipesHeld;
			Array.Clear(suppressed, 0, suppressed.Length);
			if (recipes.Count == 0)
			{
				return;
			}

			levelReader ??= LevelOf;

			for (int i = 0; i < recipes.Count; i++)
			{
				WeatherExposureRecipe recipe = recipes[i];
				bool wasHolding = recipesHeld[i];
				bool satisfied = recipe.IsSatisfied(wasHolding, levelReader);

				recipesHeld[i] = satisfied;
				if (satisfied && recipe.SuppressIngredients)
				{
					for (int j = 0; j < recipe.Ingredients.Count; j++)
					{
						WeatherExposureIngredient ingredient = recipe.Ingredients[j];
						// Only a state this controller has: no other has a buff here to hold back.
						int ingredientIndex = ingredient?.State != null ? StateIndex(ingredient.State.ID) : -1;
						if (ingredientIndex >= 0)
						{
							suppressed[ingredientIndex] = true;
						}
					}
				}

				if (VerboseLogging && satisfied != wasHolding)
				{
					Log.Debug("WeatherExposureController", $"recipe {recipe.DisplayName}: {(satisfied ? "held" : "released")}");
				}
			}
		}

		/// <summary>Puts a recipe's buff on while it holds and takes it off when it lets go.</summary>
		/// <remarks>
		/// The hysteresis lives in <see cref="WeatherExposureRecipe.IsSatisfied"/>, which has already
		/// run by the time this is called, so there is only the one verdict to act on here.
		/// </remarks>
		private void ApplyOrReleaseRecipe(WeatherExposureRecipe recipe, int index, PredictionTick predictionTick)
		{
			if (recipe.Buff == null)
			{
				// A recipe with no buff of its own still suppresses, which is enough to be useful: it
				// is how a combined state can simply silence its parts.
				return;
			}

			bool holding = LaidOut().RecipesHeld[index];
			bool applied = Character.TryGet(out ICharacterBuffs buffs) && buffs.HasBuff(recipe.Buff.CachedID);

			if (holding && !applied && buffs != null)
			{
				buffs.ApplyTemplate(recipe.Buff as IBuffTemplateInfo, predictionTick);
			}
			else if (!holding && applied)
			{
				buffs.Remove(recipe.Buff.CachedID);
			}
		}

		/// <summary>
		/// Puts the state's buff on when the level rises past its threshold and takes it off when it
		/// falls past the lower one, and not on any tick between.
		/// </summary>
		/// <remarks>
		/// Two thresholds, deliberately apart: with one, a level sitting on it would apply and remove
		/// the buff on alternate ticks for as long as the weather held there, which is a stream of
		/// observer messages and a flickering icon for weather that is not actually changing.
		/// </remarks>
		private void ApplyOrRelease(WeatherExposureTemplate template, int index, float level, PredictionTick predictionTick)
		{
			if (template.Buff == null)
			{
				// A state with no buff is still tracked: it can be an ingredient in a recipe.
				return;
			}

			// The arrays, taken before any buff call can move the store.
			ref WeatherExposureState exposure = ref LaidOut();
			bool[] held = exposure.Held;
			bool holding = held[index];

			/* A recipe is holding this state's buff in its place: soaked-and-chilled shows as frozen,
			 * not as frozen plus soaked plus chilled. The LEVEL keeps running underneath — the
			 * character is still getting wetter, and still has to dry off — because suppression is
			 * about what is shown and what it does, not about the weather stopping. */
			if (exposure.Suppressed[index])
			{
				if (holding)
				{
					held[index] = false;
					if (Character.TryGet(out ICharacterBuffs owner))
					{
						owner.Remove(template.Buff.CachedID);
					}
				}
				return;
			}

			if (!holding && level >= template.ApplyAt)
			{
				held[index] = true;
				if (Character.TryGet(out ICharacterBuffs buffs))
				{
					// The PREDICTED apply: the tick is already in the replicate domain, which is the
					// domain the buff's own expiry is evaluated against.
					buffs.ApplyTemplate(template.Buff as IBuffTemplateInfo, predictionTick);
				}
			}
			else if (holding && level <= template.ReleaseAt)
			{
				held[index] = false;
				if (Character.TryGet(out ICharacterBuffs buffs))
				{
					buffs.Remove(template.Buff.CachedID);
				}
			}
		}

		/// <summary>Server: the component and snapshot last recorded, so a tick that changed neither reads and writes no member.</summary>
		private WeatherExposureControllerComponent recordedOn;
		private ExposureReconcileEntry[] recordedSnapshot;

		/// <summary>The snapshot <see cref="snapshotChecksum"/> is of: worked out again only when the snapshot is a new array.</summary>
		private ExposureReconcileEntry[] checksumSnapshot;
		private uint snapshotChecksum = ReconcileArrayReuse.EmptyChecksum;

		/// <summary>Server: the snapshot last written to <see cref="WeatherExposureControllerComponent.Exposure"/>.</summary>
		private ExposureReconcileEntry[] writtenSnapshot;

		/// <inheritdoc />
		/// <remarks>
		/// The checksum goes to <see cref="WeatherExposureControllerComponent.ExposureChecksum"/> on both peers, so a wrong
		/// prediction of the levels alone opens a replay; the levels themselves go to
		/// <see cref="WeatherExposureControllerComponent.Exposure"/> on the server only, when the snapshot is a new array.
		/// <see cref="CreateReconcileSnapshot"/> answers the cached snapshot until it is marked dirty, so both are worked out
		/// once per change, not once per tick.
		/// </remarks>
		public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
		{
			ExposureReconcileEntry[] entries = CreateReconcileSnapshot();
			WeatherExposureControllerComponent component = Component;
			if (component is not null && ReferenceEquals(component, recordedOn) && ReferenceEquals(entries, recordedSnapshot))
			{
				return;
			}
			if (!ReferenceEquals(entries, checksumSnapshot))
			{
				snapshotChecksum = ExposureReconcileEntry.Checksum(entries);
				checksumSnapshot = entries;
			}
			if (component is null)
			{
				return;
			}
			// A client records every tick (a replay's ticks each hold their own); the server records only a change.
			if (!IsServerStarted || component.ExposureChecksum.Value != snapshotChecksum)
			{
				component.ExposureChecksum.Value = snapshotChecksum;
			}
			if (IsServerStarted && !ReferenceEquals(entries, writtenSnapshot))
			{
				ReconcileArrayReuse.Write(component.Exposure, entries);
				writtenSnapshot = entries;
			}
			if (IsServerStarted)
			{
				recordedOn = component;
				recordedSnapshot = entries;
			}
		}

		/// <summary>The snapshot no longer matches the levels: built again on the next reconcile.</summary>
		private void MarkSnapshotDirty()
		{
			snapshotDirty = true;
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
		}

		/// <inheritdoc/>
		public bool RunsServerTick => false;

		/// <summary>
		/// The levels as they go on the wire, sorted by template ID and quantised.
		/// </summary>
		/// <remarks>
		/// The cached array is returned unchanged when nothing moved, so <see cref="OnCreateReconcile"/>'s
		/// <c>ReferenceEquals</c> shortcut skips the checksum and the list write entirely — the same trick the buff
		/// and attribute snapshots use.
		/// </remarks>
		public ExposureReconcileEntry[] CreateReconcileSnapshot()
		{
			List<WeatherExposureTemplate> states = EnsureOrdered();
			if (states.Count == 0)
			{
				return null;
			}

			if (!snapshotDirty && snapshot != null)
			{
				return snapshot;
			}

			/* A FRESH array every time, never the last one refilled. OnCreateReconcile keeps the
			 * array it was given last as the one its checksum and list write are of, and shortcuts on
			 * ReferenceEquals, so writing new levels into that same instance would skip both — the
			 * change would never be checked or sent. The buff and attribute snapshots allocate fresh
			 * for the same reason. */
			snapshot = new ExposureReconcileEntry[states.Count];

			float[] levels = LaidOut().Levels;
			for (int i = 0; i < states.Count; i++)
			{
				snapshot[i] = new ExposureReconcileEntry
				{
					TemplateID = states[i].ID,
					Level = ExposureReconcileEntry.Quantise(levels[i]),
				};
			}
			snapshotDirty = false;
			return snapshot;
		}

		/// <summary>
		/// True from a restore until the next step has settled the holds the levels alone could not (<see cref="ApplyServerHolds"/>).
		/// </summary>
		private bool serverHoldsPending;

		/// <inheritdoc />
		/// <remarks>
		/// The levels are the server's of the restored tick (<see cref="WeatherExposureControllerComponent.Exposure"/>). Which
		/// side of a hysteresis band a state or a recipe was on is read from the server's buffs for the same tick, which this
		/// restore cannot see yet: the buffs restore after it (<see cref="PredictionOrder.Buffs"/>), and their list lives in the
		/// buff module. So the levels land now and the holds are settled on the next step (<see cref="ApplyServerHolds"/>),
		/// before anything reads them.
		/// </remarks>
		public void OnReconcile(CharacterReconcileData rd)
		{
			// The owner reconciles its own simulation. A non-owner only does so on a forwarded
			// object, which is the mode where the reconcile is how state reaches observers at all.
			if (!IsOwner && !ObserverSyncMode.ObserversConsumeReconcile(Host))
			{
				return;
			}

			WeatherExposureControllerComponent component = Component;
			if (component is null)
			{
				return;
			}
			// Null when the server's list is empty: nothing to restore, as before.
			ExposureReconcileEntry[] entries = ReconcileArrayReuse.ToArray(component.Exposure.Values);
			RestoreFromReconcile(entries, null);
			serverHoldsPending = entries != null;
		}

		/// <summary>
		/// Settles what a restore could not from the levels alone: which side of its hysteresis band each state in the band
		/// and each recipe was on, read from the buffs, which by the first step after a restore are the server's of the
		/// restored tick. The same answer <see cref="RestoreFromReconcile(ExposureReconcileEntry[], BuffReconcileEntry[])"/>
		/// gives with the server's buff list.
		/// </summary>
		private void ApplyServerHolds()
		{
			serverHoldsPending = false;
			ICharacterBuffs buffs = null;
			if (Character != null && Character.TryGet(out ICharacterBuffs found))
			{
				buffs = found;
			}

			List<WeatherExposureTemplate> states = EnsureOrdered();
			ref WeatherExposureState exposure = ref LaidOut();
			float[] levels = exposure.Levels;
			bool[] held = exposure.Held;
			bool[] recipesHeld = exposure.RecipesHeld;
			for (int i = 0; i < states.Count; i++)
			{
				WeatherExposureTemplate template = states[i];
				float level = levels[i];
				// In the band: held exactly when the server has the buff on. Outside it the restore has settled it from the level.
				if (template.Buff != null && level < template.ApplyAt && level > template.ReleaseAt)
				{
					held[i] = buffs != null && buffs.HasBuff(template.Buff.CachedID);
				}
			}

			// The recipes as the restore judges them with the server's list: held where its buff is on, then judged from the levels.
			Array.Clear(recipesHeld, 0, recipesHeld.Length);
			if (buffs != null)
			{
				List<WeatherExposureRecipe> recipes = EnsureRecipes();
				for (int i = 0; i < recipes.Count; ++i)
				{
					WeatherExposureRecipe recipe = recipes[i];
					if (recipe != null && recipe.Buff != null && buffs.HasBuff(recipe.Buff.CachedID))
					{
						recipesHeld[i] = true;
					}
				}
			}
			EvaluateRecipes();
		}

		/// <summary>Takes the server's levels as the truth, and re-derives which buffs are held.</summary>
		/// <remarks>
		/// The held set is rebuilt from the restored levels rather than carried across the
		/// reconcile, because the levels have just been overwritten: a buff whose level the server
		/// says never reached the threshold must not still be marked as held, or it would never be
		/// applied again. Dequantising here — the same function the server quantised with — leaves
		/// both peers on bit-identical levels, so the replay that follows starts from the server's
		/// state exactly.
		/// </remarks>
		public void RestoreFromReconcile(ExposureReconcileEntry[] entries)
		{
			RestoreFromReconcile(entries, null);
		}

		/// <summary>True when the server's buff list for the corrected tick has <paramref name="templateID"/> on.</summary>
		private static bool ServerHasBuff(BuffReconcileEntry[] serverBuffs, int templateID)
		{
			if (serverBuffs == null)
			{
				return false;
			}
			for (int i = 0; i < serverBuffs.Length; ++i)
			{
				if (serverBuffs[i].TemplateID == templateID)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// <see cref="RestoreFromReconcile(ExposureReconcileEntry[])"/>, with the server's buffs for the same tick: they say
		/// which side of a hysteresis band a state or a recipe was on, which the levels alone cannot.
		/// </summary>
		/// <remarks>
		/// Inside the band (between release and apply) "held" depends on which way the level was travelling. The server's
		/// answer is in the same correction: the buff is on its list or it is not. Without it a state in the band kept
		/// whatever this client last believed, and every recipe was read as NOT held, so a buff the server was holding by
		/// its release margin was taken off by the owner at its next sample, put back by the next correction, and taken
		/// off again by the replay: an icon and an effect flickering once a second.
		/// </remarks>
		public void RestoreFromReconcile(ExposureReconcileEntry[] entries, BuffReconcileEntry[] serverBuffs)
		{
			if (entries == null)
			{
				return;
			}
			WakeFromStage();

			ref WeatherExposureState exposure = ref LaidOut();
			float[] levels = exposure.Levels;
			bool[] held = exposure.Held;
			bool[] recipesHeld = exposure.RecipesHeld;
			for (int i = 0; i < entries.Length; i++)
			{
				ExposureReconcileEntry entry = entries[i];
				float level = ExposureReconcileEntry.Dequantise(entry.Level);
				// Only a state this controller has: the server's character is the same prefab, so it sends no other.
				int index = StateIndex(entry.TemplateID);
				if (index < 0)
				{
					continue;
				}
				levels[index] = level;

				// Re-derive the hold. Between the two thresholds the state is ambiguous — it depends
				// on which way the level was travelling — and the high threshold is the safe reading:
				// a buff that should be on is applied again on the next step, whereas one wrongly
				// believed held would never be re-applied at all.
				WeatherExposureTemplate template = WeatherExposureTemplate.Get<WeatherExposureTemplate>(entry.TemplateID);
				if (template == null)
				{
					continue;
				}
				if (level >= template.ApplyAt)
				{
					held[index] = true;
				}
				else if (level <= template.ReleaseAt)
				{
					held[index] = false;
				}
				else if (serverBuffs != null && template.Buff != null)
				{
					// In the band: held exactly when the server has the buff on.
					held[index] = ServerHasBuff(serverBuffs, template.Buff.CachedID);
				}
			}

			/* And the recipes, from the levels that have just landed. Nothing about a recipe is sent,
			 * because nothing about one needs to be: it is a function of the levels, and the levels
			 * are now the server's. The one thing genuinely not derivable is which side of the
			 * hysteresis band the recipe was on, and that is resolved the same way a single state's
			 * hold is — by reading it as NOT held, so the stricter apply threshold decides. A recipe
			 * that should be on is applied again on the very next step, whereas one wrongly believed
			 * held would never be applied again at all. */
			Array.Clear(recipesHeld, 0, recipesHeld.Length);
			// Held, where the server says so: a recipe whose buff is on the server's list was holding there.
			if (serverBuffs != null)
			{
				List<WeatherExposureRecipe> recipes = EnsureRecipes();
				for (int i = 0; i < recipes.Count; ++i)
				{
					WeatherExposureRecipe recipe = recipes[i];
					if (recipe != null && recipe.Buff != null && ServerHasBuff(serverBuffs, recipe.Buff.CachedID))
					{
						recipesHeld[i] = true;
					}
				}
			}
			EvaluateRecipes();

			MarkSnapshotDirty();
		}

		/// <summary>The character's system unlinked: the behaviour is being reset for reuse from the pool.</summary>
		public virtual void ResetState(bool asServer)
		{
			// Pooled objects are reused for a different character: nothing of the last one's weather
			// may survive into the next. Both copies: the entity's (the character drops its entity right after its parts
			// reset) and anything held here.
			WeatherExposureStateRules.Clear(ref Exposure);
			WeatherExposureStateRules.Clear(ref localExposure);
			exposureLink = EntityLink.None;
			exposureStore = null;
			LeaveWakeSchedule();
			stageWake?.Wake();
			snapshot = null;
			MarkSnapshotDirty();
			recordedOn = null;
			recordedSnapshot = null;
			checksumSnapshot = null;
			snapshotChecksum = ReconcileArrayReuse.EmptyChecksum;
			writtenSnapshot = null;
			serverHoldsPending = false;
			ordered = null;
			orderedRecipes = null;
		}
	}

	/// <summary>
	/// The exposure levels the server reconciled on, for the controlling client only (<see cref="WeatherExposureController"/>):
	/// <see cref="Exposure"/> is the server's snapshot, written on the server alone, and <see cref="ExposureChecksum"/> its
	/// checksum, written on both peers so a wrong prediction of the levels alone opens a replay. On the character's first
	/// system, so it is predicted and replayed with the character. Clients cannot write it.
	/// </summary>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class WeatherExposureControllerComponent : NetworkComponent, IMemberWriteValidator<uint>,
		ICollectionWriteValidator<NetworkListMember<ExposureReconcileEntry>, List<ExposureReconcileEntry>>
	{
		/// <summary>
		/// The server's levels (<see cref="WeatherExposureController.CreateReconcileSnapshot"/>), sorted by template ID: at a
		/// restore, those of the restored tick.
		/// </summary>
		public readonly NetworkListMember<ExposureReconcileEntry> Exposure = new();

		/// <summary><see cref="ExposureReconcileEntry.Checksum"/> of the tick's levels.</summary>
		public readonly NetworkMember<uint> ExposureChecksum = new(role: PredictionRole.Validate);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<ExposureReconcileEntry> networkMember, List<ExposureReconcileEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
