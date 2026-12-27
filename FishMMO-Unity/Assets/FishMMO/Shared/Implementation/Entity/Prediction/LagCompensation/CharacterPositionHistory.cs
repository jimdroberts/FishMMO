using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Managers.Interest;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server-side ring buffer of where a character's collider was on each recent tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why this exists.</b> Hits resolve on the server against current positions, while a client
	/// aims at peers it renders behind the server by its interpolation buffer plus its own latency.
	/// The gap is the peer's speed times that staleness — measured at 0.64&#160;m for a 40&#160;ms
	/// connection and 2.2&#160;m at 300&#160;ms — against ability hitboxes authored at half a metre.
	/// No amount of tuning closes that. The server has to be able to ask "where was this character
	/// when the shooter saw it", and this is what lets it.
	/// </para>
	/// <para>
	/// <b>Server only, by construction.</b> Recording starts in <see cref="OnStartServer"/> and the
	/// recorder's loop callback is never registered on a client. Rewinding is a server-side query against
	/// authoritative history; it is deliberately not part of the deterministic simulation, so it
	/// cannot influence what clients predict and cannot desynchronise them.
	/// </para>
	/// <para>
	/// <b>Cost.</b> One <see cref="Snapshot"/> per tick per character, in a pre-allocated ring — no
	/// per-tick allocation. At the default window that is a fixed 28&#160;bytes times the buffer
	/// length per character, held for the character's lifetime.
	/// </para>
	/// <para>
	/// <b>Per-bone hitboxes.</b> A humanoid with baked tracks also records, on the same tick, the pose its observers'
	/// bodies show (<see cref="CharacterHitboxTracker"/>), so a shot can rebuild its bones where the shooter saw them
	/// (<see cref="HitboxQuery"/>). Only while <see cref="HitboxQuery.PerBoneHits"/> is on.
	/// </para>
	/// </remarks>
	// Sealed: the registry stores it into arrays every tick, and a sealed element type spares each store the runtime type check.
	public sealed class CharacterPositionHistory : CharacterBehaviour, IAfterParallelStep
	{
		/// <summary>One recorded tick.</summary>
		public readonly struct Snapshot
		{
			public readonly uint Tick;
			public readonly Vector3 Position;
			public readonly Quaternion Rotation;

			public Snapshot(uint tick, Vector3 position, Quaternion rotation)
			{
				Tick = tick;
				Position = position;
				Rotation = rotation;
			}
		}

		/// <summary>
		/// The longest client round trip compensated in full, in milliseconds. The recorded window is derived from it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>This is the security parameter.</b> It sets the memory cost and, on its own, the
		/// cheating ceiling: no claim can shoot further into the past than the recording reaches, so
		/// an inflated latency report buys an attacker exactly this much rewind and no more. A claim
		/// beyond it is clamped to it rather than refused — see <see cref="TryResolve(uint, out Snapshot)"/>
		/// for why refusing never actually lowered this ceiling.
		/// </para>
		/// <para>
		/// <b>A round trip, not a window, because the window depends on the tick rate.</b> A shot rewinds by the round trip
		/// plus the ticks a client renders its peers behind (<see cref="LagCompensationTick.SpectatorInterpolationTicks"/>)
		/// plus the wait before the server runs its input (<see cref="LagCompensationTick.InputHoldTicks"/>), and the last two
		/// are counted in ticks, so a fixed window in milliseconds would cover a different round trip at each tick rate.
		/// <see cref="WindowTicks"/> sizes the ring for this round trip at whatever rate the server runs: 500&#160;ms is 25
		/// samples at 30&#160;Hz (833&#160;ms), 20 at 20&#160;Hz (1&#160;s) and 18 at 15&#160;Hz (1.2&#160;s), 28 bytes each.
		/// </para>
		/// <para>
		/// The number to weigh is "how long can a victim have been behind cover and still be shot". Players past it are
		/// compensated as far as the recording reaches rather than being cut off.
		/// </para>
		/// </remarks>
		[Tooltip("The longest client round trip, in milliseconds, compensated in full. The recorded window is sized from it at the server's tick rate (plus the interpolation and queue ticks), and it bounds how far into the past a client can claim to have seen.")]
		[Range(100f, 1000f)]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("maximumRewindMilliseconds")]
		private float maximumRoundTripMilliseconds = 500f;

		/// <summary>The longest client round trip compensated in full, in milliseconds.</summary>
		public float MaximumRoundTripMilliseconds => maximumRoundTripMilliseconds;

		/// <summary>How far back the recording reaches, in milliseconds, at the tick rate it was sized for (0 before then).</summary>
		public float MaximumRewindMilliseconds => buffer != null ? (float)(buffer.Length * recordedTickDelta * 1000d) : 0f;

		/// <summary>The tick length the ring was sized at.</summary>
		private double recordedTickDelta;

		/// <summary>
		/// Samples the ring needs so that a client with a round trip of <paramref name="roundTripMilliseconds"/> is rewound
		/// exactly, at a tick of <paramref name="tickDelta"/> seconds: the deepest rewind such a client asks for is the round
		/// trip plus the interpolation ticks plus the queue (<see cref="LagCompensationTick.ResolveViewOffset"/> and
		/// <c>ResolveAnchor</c>), and a ring of N samples reaches N ticks back, since a query runs before its own tick is
		/// recorded. A round trip that is not a whole number of ticks rewinds to a fraction between two samples, so the round
		/// trip's ticks are rounded up.
		/// </summary>
		public static int WindowTicks(double roundTripMilliseconds, double tickDelta, uint interpolationTicks, uint queueTicks)
		{
			if (tickDelta <= 0d)
			{
				return 2;
			}
			/* Rounded up past float noise only: 500 ms at 20 Hz is exactly 10 ticks, not 11. */
			int roundTripTicks = (int)System.Math.Ceiling(roundTripMilliseconds / 1000d / tickDelta - 1e-6);
			return System.Math.Max(2, roundTripTicks + (int)interpolationTicks + (int)queueTicks);
		}

		[Header("Per-bone hitboxes")]
		[Tooltip("The model this character wears, by its Humanoid avatar's name: which baked hitbox tracks it is hit by. Written by the lag-compensation wiring tool; empty reads the live model, or the default humanoid for a player.")]
		[SerializeField]
		private string hitboxModelKey;

		[Tooltip("The model's position under the MeshRoot.")]
		[SerializeField]
		private Vector3 hitboxModelPosition;

		[Tooltip("The model's rotation under the MeshRoot.")]
		[SerializeField]
		private Quaternion hitboxModelRotation = Quaternion.identity;

		[Tooltip("The model's uniform scale under the MeshRoot.")]
		[SerializeField]
		private float hitboxModelScale = 1f;

		/// <summary>This character's per-bone hitboxes, or null when it has no baked tracks (it is hit whole).</summary>
		private CharacterHitboxTracker hitboxes;

		/// <summary>True once binding has been tried this life, so a character with no tracks does not look every tick.</summary>
		private bool hitboxBindTried;

		/// <summary>This character's per-bone hitboxes, or null when it has none.</summary>
		public CharacterHitboxTracker Hitboxes => hitboxes;

		private Snapshot[] buffer;
		private int writeIndex;
		private int count;

		/// <summary>Records to a block of the ring that shares one box (<see cref="TryGetRecordedBox"/>).</summary>
		private const int BoxBlock = 8;
		/// <summary>The box round each block's records, as written this time round the ring.</summary>
		private Vector3[] blockMin;
		private Vector3[] blockMax;
		/// <summary>The box the block now being written had the time before: some of its records are still in the ring.</summary>
		private Vector3 replacedMin;
		private Vector3 replacedMax;
		/// <summary>
		/// The whole box <see cref="TryGetRecordedBox"/> answers, while <see cref="recordedBoxKnown"/>: grown with each record
		/// inside a block, worked out again from the blocks only when a block starts over (once in <see cref="BoxBlock"/> records).
		/// Minimum and maximum pick one of their inputs, so the order they are taken in changes nothing.
		/// </summary>
		private Vector3 recordedBoxMin;
		private Vector3 recordedBoxMax;
		private bool recordedBoxKnown;

		/// <summary>Empties the ring.</summary>
		private void EmptyRing()
		{
			count = 0;
			writeIndex = 0;
			int blocks = buffer != null ? (buffer.Length + BoxBlock - 1) / BoxBlock : 0;
			if (blockMin == null || blockMin.Length != blocks)
			{
				blockMin = new Vector3[blocks];
				blockMax = new Vector3[blocks];
			}
			for (int i = 0; i < blocks; i++)
			{
				blockMin[i] = Vector3.positiveInfinity;
				blockMax[i] = Vector3.negativeInfinity;
			}
			replacedMin = Vector3.positiveInfinity;
			replacedMax = Vector3.negativeInfinity;
			recordedBoxKnown = false;
		}

		/// <summary>Position and rotation to restore to after a rewind.</summary>
		private Vector3 restorePosition;
		private Quaternion restoreRotation;
		private bool isRewound;

		/// <summary>True after a tick skipped because nobody observed the character; the next recorded tick starts a fresh ring.</summary>
		private bool unobservedGap;

		/// <summary>Scene handle this history is registered under. See <see cref="EnsureSceneRegistration"/>.</summary>
		private SceneHandle registeredSceneHandle;

		/// <summary>True while this character's collider is displaced by a rewind.</summary>
		public bool IsRewound => isRewound;

		/// <summary>True for a player character: always recorded, and what regions wake for (LagCompensationRegistry.AnyPlayerWithin).</summary>
		internal bool IsPlayer { get; private set; }

		/// <summary>The player this history belongs to, looked up once as the server starts it; null for any other character.</summary>
		internal IPlayerCharacter Player { get; private set; }

		/// <summary>This history's place in its recorder's every-member list; -1 when not in it.</summary>
		internal int RecorderAllIndex = -1;

		/// <summary>This history's place in its recorder's recorded list (observed, or a player); -1 when not in it.</summary>
		internal int RecorderRecordedIndex = -1;

		/// <summary>This history's place in the grid it was noted in last (<see cref="LagCompensationRegistry.RecordedGrid.IndexOf"/> checks it still holds).</summary>
		internal int RecordedGridIndex = -1;

		/// <summary>True once a copy's queries have kept this history for its caster (<see cref="RewoundBodies.Forget"/> has something to do).</summary>
		internal bool RememberedAsCaster;

		/// <summary>The shared recorder this history is in, or null.</summary>
		private LagCompensationRegistry.Recorder recorder;

		/// <summary>The main system whose interest moves this history follows (for the recorded list), or null.</summary>
		private NetworkSystem observersHooked;

		/// <summary>
		/// The character's transform, kept from the start: <c>Component.transform</c> is an engine call, and the recording pass
		/// read it for every recorded character every tick (about 1% of the main thread at a thousand players).
		/// </summary>
		private Transform cachedTransform;

		/// <summary>The character's transform, read from the engine once.</summary>
		internal Transform Body => !ReferenceEquals(cachedTransform, null) ? cachedTransform : transform;

		/// <summary>
		/// The physics scene of the scene this history is registered under (<see cref="registeredSceneHandle"/>): what a
		/// player's hit-pose ground probe is cast in. Read from the engine only when the scene changes, instead of three
		/// engine calls (the GameObject, its scene, the scene's physics) per player per tick.
		/// </summary>
		private PhysicsScene registeredPhysicsScene;

		/// <summary>Recorded ticks between two checks that the character still stands in the scene it is registered under.</summary>
		internal const int SceneCheckTicks = 10;

		/// <summary>Recorded ticks until the next <see cref="EnsureSceneRegistration"/>.</summary>
		private int ticksToSceneCheck;

		private static int nextSceneCheckOffset;

		/// <summary>The scene's recorded grid this history was last noted in, kept so a tick's note skips the scene lookup.</summary>
		private LagCompensationRegistry.RecordedGrid recordedGrid;

		/// <summary>The scene <see cref="recordedGrid"/> belongs to.</summary>
		private SceneHandle recordedGridScene;

		/// <summary>The registry's grid generation <see cref="recordedGrid"/> was found in (a cleared registry makes new grids).</summary>
		private int recordedGridGeneration = -1;

		public override void OnStartServer()
		{
			base.OnStartServer();

			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			double tickDelta = networkLoopManager != null ? networkLoopManager.TickDelta() : 1.0 / 30.0;
			recordedTickDelta = tickDelta;
			AllocateBuffer(WindowTicks(maximumRoundTripMilliseconds, tickDelta, LagCompensationTick.SpectatorInterpolationTicks, LagCompensationTick.InputHoldTicks));

			Player = GetComponent<IPlayerCharacter>();
			IsPlayer = Player != null;
			cachedTransform = transform;
			Scene scene = gameObject.scene;
			registeredSceneHandle = scene.handle;
			registeredPhysicsScene = scene.GetPhysicsScene();
			// Characters that start together do not all check on the same tick.
			ticksToSceneCheck = 1 + nextSceneCheckOffset;
			nextSceneCheckOffset = (nextSceneCheckOffset + 1) % SceneCheckTicks;
			recordedGrid = null;
			hitboxBindTried = false;
			LagCompensationRegistry.Register(this);
			ForgetBodyReach();
			KCCController controller = GetComponentInChildren<KCCController>(true);
			if (controller != null)
			{
				controller.PositionHistory = this;
			}

			/* One shared pass per network loop instead of a loop callback per character. A thousand-strong multicast cost a
			 * call and a cache miss for every character every tick even when nearly all of them were out of sight and returned at
			 * once; the pass walks only the characters a client can aim at (observed, and every player, who always observes
			 * itself), and the whole roster only while a synthetic claim (the combat harness's ClaimOverride) aims at anything. */
			if (networkLoopManager != null)
			{
				recorder = LagCompensationRegistry.Recorder.For(networkLoopManager);
				recorder.Add(this);
				// After the character's own handler (it subscribed before forwarding the start), so its observer set is current.
				NetworkSystem system = base.NetworkSystem;
				if (system != null)
				{
					system.InterestChanged += NetworkSystem_InterestChanged;
					observersHooked = system;
				}
				recorder.SetRecorded(this, IsPlayer || IsObserved);
			}
		}

		public override void OnStopServer()
		{
			if (observersHooked != null)
			{
				observersHooked.InterestChanged -= NetworkSystem_InterestChanged;
				observersHooked = null;
			}
			recorder?.Remove(this);
			recorder = null;

			LagCompensationRegistry.Unregister(this);

			/* The ring itself stays: a pooled character is started again with the same rewind window, and AllocateBuffer
			 * reuses an array of the right length instead of making a new one on every spawn. Emptying it is enough, since
			 * every read is bounded by count. */
			EmptyRing();
			ForgetBodyReach();
			isRewound = false;
			unobservedGap = false;
			// The hit-pose row goes back to the shared rows; a pooled character binds a fresh one when it starts again.
			hitboxes?.Release();
			hitboxBindTried = false;
			recordedGrid = null;
			soleCapsule = null;
			soleCapsuleKnown = false;

			base.OnStopServer();
		}

		/// <summary>
		/// Gives the hit-pose row back when the character is destroyed without its server stopping first, and leaves the
		/// casters remembered.
		/// </summary>
		public override void OnDestroying()
		{
			if (RememberedAsCaster)
			{
				RewoundBodies.Forget(transform);
			}
			hitboxes?.Release();
		}

		/// <summary>Whether any connection is streamed the character (<see cref="BaseCharacter.Observers"/>).</summary>
		private bool IsObserved
		{
			get
			{
				BaseCharacter host = base.Host;
				return host is not null && host.Observers.Count > 0;
			}
		}

		/// <summary>Joins the recorded list when the first observer arrives; leaves it (a player never does) when the last goes.</summary>
		private void NetworkSystem_InterestChanged(Connection connection, InterestMembership previousInterestMembership, InterestMembership currentInterestMembership)
		{
			// Interest is resolved for every lane at once, and the recorder's lists are the whole server's.
			if (recorder != null && !NetworkLanes.AfterParallel(this))
			{
				UpdateRecorded();
			}
		}

		/// <inheritdoc/>
		void IAfterParallelStep.AfterParallelStep() => UpdateRecorded();

		private void UpdateRecorded()
		{
			if (recorder == null)
			{
				return;
			}
			bool observed = IsObserved;
			if (!observed)
			{
				// The next recorded tick starts a fresh ring, as RecordTick's own gap check does.
				unobservedGap = true;
			}
			recorder.SetRecorded(this, IsPlayer || observed);
		}

		/// <summary>
		/// Records the character's post-simulation transform for this tick.
		/// </summary>
		/// <remarks>
		/// Recorded after the tick's state flush (the recorder's LateSerialize callback) rather than as the character
		/// simulates: every move of the tick (its input, platforms, the late fixed step, a teleport) has landed by then, and
		/// the tick is still the one the flush carried, so the sample is the pose a client drawing that tick saw.
		/// </remarks>
		internal void RecordTick()
		{
			// Never record while displaced — that would persist a rewound position as if it were
			// real, and every later rewind would compound the error. Checked first because it is
			// the cheapest guard and the only one evaluable without a loop.
			if (isRewound)
			{
				return;
			}
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (buffer == null || networkLoopManager == null)
			{
				return;
			}
			/* Keyed through the shared helper, not NetworkLoopManager.Tick directly. The rewind
			 * side measures its target back from the same call, so the two cannot be edited into
			 * different tick domains — the failure that made every rewind decline silently. */
			RecordPassTick(LagCompensationTick.ServerTickDomain(networkLoopManager), (float)networkLoopManager.TickDelta());
		}

		/// <summary>
		/// The recording pass's form of <see cref="RecordTick"/>: the tick (from the same shared helper) and its length are
		/// read once for the whole pass, since every history in a recorder shares its network loop.
		/// </summary>
		internal void RecordPassTick(uint tick, float tickDelta)
		{
			if (isRewound || buffer == null)
			{
				return;
			}

			/* Nobody observes it, so no client can aim at it: a hit claim names what the shooter saw,
			 * and an empty history already resolves to the present. Thousands of NPCs stand out of
			 * every player's sight on a loaded scene, and recording them all every tick was pure cost.
			 * Coming back into view clears the ring, because a sample from before the gap would be
			 * interpolated straight across it. A synthetic claim (the combat harness's ClaimOverride,
			 * null in production) aims at clientless NPCs, so it keeps every ring recording. */
			if (!IsPlayer && !IsObserved && LagCompensationTick.ClaimOverride == null)
			{
				unobservedGap = true;
				return;
			}
			if (unobservedGap)
			{
				unobservedGap = false;
				EmptyRing();
				// The poses go with the positions: a body seen again is a fresh body to every observer.
				hitboxes?.Reset();
			}

			// Not every tick: finding an object's scene is two engine calls, and nothing moves a live character between scenes.
			if (--ticksToSceneCheck <= 0)
			{
				ticksToSceneCheck = SceneCheckTicks;
				EnsureSceneRegistration();
			}

			/* MOTOR STATE SEAM. The post-tick pose is read from the transform: one engine call per recorded character. A
			 * player's motor also leaves its pose in its Core entity's MotorState component after every step (KCCPlayer, bit
			 * for bit the motor's floats), which could stand in for this read. It does not yet, on purpose: MotorState is the
			 * pose as of the motor's latest step, while the transform also carries a teleport, a reconcile or a carry made
			 * after it, and an NPC has no motor state at all. Switching a player over is exact only once the read is shown to
			 * equal the transform on every recorded tick (an equivalence test over the motor's write points). */
			Transform t = Body;
			t.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
			Record(tick, position, rotation);
			RecordHitPose(tick, position, tickDelta);
			// This tick's scene grid: what ships, regions and bounded rewinds ask instead of reading every transform.
			NoteRecorded(position);
		}

		/// <summary>
		/// Puts this character into its scene's recorded grid (<see cref="LagCompensationRegistry.NoteRecorded"/>) through the
		/// grid it was noted in last time: the scene lookup runs only when the scene or the registry's grids change.
		/// </summary>
		private void NoteRecorded(Vector3 position)
		{
			LagCompensationRegistry.RecordedGrid grid = recordedGrid;
			int generation = LagCompensationRegistry.GridGeneration;
			if (grid is null || recordedGridScene != registeredSceneHandle || recordedGridGeneration != generation)
			{
				grid = LagCompensationRegistry.GridFor(registeredSceneHandle);
				recordedGrid = grid;
				recordedGridScene = registeredSceneHandle;
				recordedGridGeneration = generation;
			}
			grid.Add(this, position, IsPlayer);
		}

		/// <summary>
		/// Re-registers this history when the GameObject has moved to a different Unity scene
		/// since it was registered.
		/// </summary>
		/// <remarks>
		/// The registry buckets by scene handle at registration time because each scene runs its
		/// own PhysicsScene. Every current spawn flow places a character in its final scene before
		/// <c>OnStartServer</c> runs — pets are moved before they are spawned, players
		/// load into their scene first, and cross-scene teleports despawn and respawn — but that
		/// is a property of today's call graph, not of the data structure. A future path that
		/// moves a live spawned character between scenes would leave it rewindable in the wrong
		/// scene's queries and invisible to the right one's. One compare every few ticks makes the
		/// bucket correct again by itself (<see cref="SceneCheckTicks"/>) instead of correct by convention.
		/// </remarks>
		internal void EnsureSceneRegistration()
		{
			// The scene is read from the object.
			Scene scene = gameObject.scene;
			SceneHandle handle = scene.handle;
			if (handle == registeredSceneHandle)
			{
				return;
			}

			// Unregister scans every bucket, so this also heals a registration made under a
			// handle the object no longer occupies.
			LagCompensationRegistry.Unregister(this);
			registeredSceneHandle = handle;
			// The ground probes follow the character into the new scene's physics (read once, here, not every tick).
			registeredPhysicsScene = scene.GetPhysicsScene();
			LagCompensationRegistry.Register(this);
		}

		/// <summary>
		/// Records the pose the character's observers see on <paramref name="tick"/>, beside its position, while per-bone hits
		/// are on (<see cref="HitboxQuery.PerBoneHits"/>). Off, nothing is stepped or written.
		/// </summary>
		private void RecordHitPose(uint tick, Vector3 position, float tickDelta)
		{
			if (!HitboxQuery.PerBoneHits)
			{
				// Switched off: what was held goes stale, so the next switch-on starts from fresh poses.
				if (hitboxes != null && hitboxes.Poses.Count > 0)
				{
					hitboxes.Reset();
				}
				return;
			}
			// Not bound yet, or released when the server stopped and kept for the pooled character's next start: bind (once).
			if ((hitboxes == null || !hitboxes.HoldsRow) && !hitboxBindTried)
			{
				hitboxBindTried = true;
				TryBindHitboxes();
			}
			if (hitboxes == null || !hitboxes.HoldsRow)
			{
				return;
			}
			// In the recorder's pass the twin steps on the job workers with the others (HitPoseBatch); alone, here and now.
			if (LagCompensationRegistry.Recorder.BatchingPoses)
			{
				hitboxes.Prepare(position, in registeredPhysicsScene);
			}
			else
			{
				hitboxes.Record(tick, position, tickDelta);
			}
		}

		/// <summary>
		/// An action this character's observers act out on this tick (a swing, a cast, a guard, a roll, a parry), from the
		/// cast the server broadcasts: the server's side of <c>AbilityController.ActOut</c>.
		/// </summary>
		public void NoteHitPoseAction(HitPoseAction action)
		{
			if (HitboxQuery.PerBoneHits)
			{
				hitboxes?.Act(action);
			}
		}

		/// <summary>
		/// Finds the baked tracks this character wears and where its model sits, and builds its tracker; leaves it without
		/// one (hit whole) when there are none. See <see cref="CharacterHitboxTracker"/> for the order the binding is read in.
		/// </summary>
		internal bool TryBindHitboxes()
		{
			ICharacter character = GetComponent<ICharacter>();
			Transform meshRoot = character != null && character.MeshRoot != null ? character.MeshRoot : transform;
			HitboxTrackSet set = null;
			Vector3 position = Vector3.zero;
			Quaternion rotation = Quaternion.identity;
			float scale = 1f;

			if (!string.IsNullOrEmpty(hitboxModelKey))
			{
				bool female = hitboxModelKey == HitboxTrackLibrary.MaleBody && character is BaseCharacter wearer && wearer.HasFemaleBody;
				set = HitboxTrackLibrary.Resolve(female ? HitboxTrackLibrary.FemaleBody : hitboxModelKey);
				position = hitboxModelPosition;
				rotation = hitboxModelRotation;
				scale = hitboxModelScale;
			}
			else
			{
				CharacterModel live = CharacterAnimationController.FindLiveModel(meshRoot);
				Animator animator = live != null ? live.GetComponent<Animator>() : null;
				if (animator != null && animator.avatar != null)
				{
					set = HitboxTrackLibrary.Resolve(animator.avatar.name);
					Transform model = live.transform;
					position = meshRoot.InverseTransformPoint(model.position);
					rotation = Quaternion.Inverse(meshRoot.rotation) * model.rotation;
					float parent = Mathf.Abs(meshRoot.lossyScale.y);
					// Its own height; the one its player chose is put back below, as where there is no model.
					scale = parent > 1e-6f ? Mathf.Abs(model.lossyScale.y) / (parent * live.Stature) : 1f;
				}
				else if (character is IPlayerCharacter && character.TryGet(out ICharacterAnimationController _))
				{
					// A race model is loaded under the MeshRoot at its origin and scale one, on clients only.
					set = HitboxTrackLibrary.Default;
				}
			}

			if (set == null || !set.IsUsable)
			{
				return false;
			}
			if (character is BaseCharacter sized)
			{
				scale *= sized.BodyScale;
			}
			hitboxes ??= new CharacterHitboxTracker();
			hitboxes.Bind(set, transform, meshRoot, position, rotation, scale, character, Capacity);
			return true;
		}

		/// <summary>
		/// Sets the binding the wiring tool writes onto the prefab: the model's avatar name and its pose under the MeshRoot.
		/// </summary>
		internal void SetHitboxBinding(string modelKey, Vector3 position, Quaternion rotation, float scale)
		{
			hitboxModelKey = modelKey;
			hitboxModelPosition = position;
			hitboxModelRotation = rotation;
			hitboxModelScale = scale;
		}

		/// <summary>The serialized binding's model key, for the wiring tool and tests.</summary>
		internal string HitboxModelKey => hitboxModelKey;

		/// <summary>The serialized binding's model scale: the size the prefab's own model was authored at.</summary>
		internal float HitboxModelScale => hitboxModelScale;

		/// <summary>Writes one snapshot into the ring.</summary>
		/// <remarks>
		/// Split out from <see cref="RecordTick"/> so the ring's wrap and eviction behaviour can be
		/// exercised without standing up a network loop, which is what the history tests do.
		/// </remarks>
		private void Record(uint tick, Vector3 position, Quaternion rotation)
		{
			buffer[writeIndex] = new Snapshot(tick, position, rotation);
			int block = writeIndex / BoxBlock;
			if (writeIndex % BoxBlock == 0)
			{
				replacedMin = blockMin[block];
				replacedMax = blockMax[block];
				blockMin[block] = blockMax[block] = position;
				// A block's old records left the box: worked out again when next asked.
				recordedBoxKnown = false;
			}
			else
			{
				blockMin[block] = Vector3.Min(blockMin[block], position);
				blockMax[block] = Vector3.Max(blockMax[block], position);
				if (recordedBoxKnown)
				{
					recordedBoxMin = Vector3.Min(recordedBoxMin, position);
					recordedBoxMax = Vector3.Max(recordedBoxMax, position);
				}
			}
			writeIndex = (writeIndex + 1) % buffer.Length;
			if (count < buffer.Length)
			{
				count++;
			}
		}

		/// <summary>Sizes the ring and empties it, reusing the existing array when its length already fits. Used by the recording path and by tests.</summary>
		private void AllocateBuffer(int ticks)
		{
			int length = Mathf.Max(2, ticks);
			if (buffer == null || buffer.Length != length)
			{
				buffer = new Snapshot[length];
			}
			EmptyRing();
			isRewound = false;
		}

		/// <summary>
		/// Resolves where this character was at <paramref name="tick"/>, interpolating between the
		/// two recorded ticks that bracket it.
		/// </summary>
		/// <param name="tick">Tick to resolve, in the server's local tick domain.</param>
		/// <param name="snapshot">The resolved transform.</param>
		/// <returns>True when history covers the requested tick.</returns>
		/// <summary>
		/// Resolves the recorded pose at a fractional point in the past.
		/// </summary>
		/// <remarks>
		/// The whole-tick overload below is what actually reads the ring; this blends the two samples
		/// the target sits between. A client's view of a peer comes from interpolation and lands
		/// between ticks, so resolving only on tick boundaries reproduced a pose it never rendered.
		/// With a zero fraction the bounds collapse and this is exactly the whole-tick result.
		/// </remarks>
		/// <param name="target">The point in the past to resolve.</param>
		/// <param name="snapshot">The pose at that point.</param>
		/// <returns>True when both bounding ticks are still held.</returns>
		public bool TryResolve(RewindTarget target, out Snapshot snapshot)
		{
			snapshot = default;
			if (!target.IsValid)
			{
				return false;
			}

			target.GetBounds(out uint olderTick, out uint newerTick, out float alpha);
			if (olderTick == newerTick)
			{
				return TryResolve(newerTick, out snapshot);
			}

			/* Both bounds must be held. Falling back to the newer one alone would silently return a
			 * pose up to a full tick ahead of the target, which is the error this overload exists to
			 * remove. */
			if (!TryResolve(olderTick, out Snapshot older) ||
				!TryResolve(newerTick, out Snapshot newer))
			{
				return false;
			}

			snapshot = new Snapshot(
				newerTick,
				Vector3.Lerp(older.Position, newer.Position, alpha),
				Quaternion.Slerp(older.Rotation, newer.Rotation, alpha));
			return true;
		}

		public bool TryResolve(uint tick, out Snapshot snapshot)
		{
			snapshot = default;
			if (buffer == null || count == 0)
			{
				return false;
			}

			Snapshot newest = buffer[(writeIndex - 1 + buffer.Length) % buffer.Length];
			Snapshot oldest = buffer[(writeIndex - count + buffer.Length) % buffer.Length];

			// Asking for the present or the future resolves to the present; there is nothing to rewind to.
			if (tick >= newest.Tick)
			{
				snapshot = newest;
				return true;
			}

			if (tick < oldest.Tick)
			{
				/* A LITTLE older than the window clamps to the oldest sample; wildly older is still
				 * refused. The two cases are not the same question.
				 *
				 * Clamping the near case, because refusing it was a cliff and not a defence. The
				 * ceiling on how far into the past anybody can shoot is the RECORDING, which is
				 * bounded by maximumRoundTripMilliseconds either way; an attacker reaches that ceiling
				 * by claiming a value just INSIDE the window, which refusal always accepted.
				 * Refusing only rejected claims that overshot, and an overshooting claim buys
				 * strictly less than one sitting at the edge — so it deterred nobody and penalised
				 * exactly one population: honest clients whose real latency exceeds the window. With
				 * the view offset corrected to a full round trip that population starts past
				 * maximumRoundTripMilliseconds, and it got full compensation just inside the window and
				 * none at all just outside it.
				 *
				 * Refusing the far case, because it is not a latency claim at all. The only thing
				 * that produces a tick thousands out is a TICK DOMAIN error — a target built from
				 * the owning client's replicate counter rather than the server's, which is the bug
				 * LagCompensationTick exists to prevent and which History_AndCompensationAnchor_
				 * ShareOneTickDomain pins. Clamping that would hand back a real-looking pose for a
				 * tick nobody recorded and turn a dead subsystem into a silently WRONG one. The two
				 * are separated by orders of magnitude, and the bound is measured from the PRESENT
				 * rather than from the oldest sample so it does not move with the window length.
				 * LagCompensationTick caps a claim at MaximumCompensationTicks and adds a queue depth
				 * of a couple of ticks, so the deepest honest request sits a few tens of ticks behind
				 * the newest sample; a domain error sits the client's entire uptime behind it —
				 * hundreds of thousands. Twice the maximum claim is far above the first and four
				 * orders of magnitude below the second, so nothing here is a tuned threshold. */
				uint age = newest.Tick - tick;
				if (age > LagCompensationTick.MaximumCompensationTicks * 2u)
				{
					return false;
				}
				snapshot = oldest;
				return true;
			}

			for (int i = 1; i < count; i++)
			{
				int newerIdx = (writeIndex - i + buffer.Length) % buffer.Length;
				int olderIdx = (writeIndex - i - 1 + buffer.Length) % buffer.Length;
				Snapshot newer = buffer[newerIdx];
				Snapshot older = buffer[olderIdx];

				if (older.Tick <= tick && tick <= newer.Tick)
				{
					uint span = newer.Tick - older.Tick;
					float alpha = span == 0 ? 0f : (tick - older.Tick) / (float)span;
					snapshot = new Snapshot(
						tick,
						Vector3.Lerp(older.Position, newer.Position, alpha),
						Quaternion.Slerp(older.Rotation, newer.Rotation, alpha));
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Displaces this character's transform to where it was at <paramref name="tick"/>.
		/// </summary>
		/// <returns>True when the character was moved and needs restoring.</returns>
		internal bool Rewind(RewindTarget target)
		{
			if (isRewound)
			{
				return false;
			}
			if (!TryResolve(target, out Snapshot snapshot))
			{
				return false;
			}

			Transform t = transform;
			restorePosition = t.position;
			restoreRotation = t.rotation;

			/* Already where it needs to be; skip the write and the restore bookkeeping. Rotation is
			 * compared as well as position: a character that turned on the spot moves no capsule
			 * centre, but an ability whose shape is a box or a non-upright capsule sweeps a
			 * different volume through it, so treating "did not move" as "nothing to restore" would
			 * quietly leave that one character un-rewound. */
			if ((restorePosition - snapshot.Position).sqrMagnitude < 1e-8f &&
				Quaternion.Angle(restoreRotation, snapshot.Rotation) < 0.01f)
			{
				return false;
			}

			t.SetPositionAndRotation(snapshot.Position, snapshot.Rotation);
			isRewound = true;
			return true;
		}

		/// <summary>Returns this character's transform to its live position.</summary>
		internal void Restore()
		{
			if (!isRewound)
			{
				return;
			}
			transform.SetPositionAndRotation(restorePosition, restoreRotation);
			isRewound = false;
		}

		/// <summary>A box round every position held, and at most the last few let go. False when none is held.</summary>
		/// <remarks>
		/// Every pose this history resolves lies in it: one of the positions held, or a point between two of them. Put together
		/// from the boxes of blocks of the ring, kept as the positions are written, rather than from every position again; and
		/// kept whole between the starts of blocks, so most asks read two vectors.
		/// </remarks>
		internal bool TryGetRecordedBox(out Vector3 min, out Vector3 max)
		{
			min = max = default;
			if (buffer == null || count == 0)
			{
				return false;
			}
			if (!recordedBoxKnown)
			{
				min = replacedMin;
				max = replacedMax;
				for (int i = 0; i < blockMin.Length; i++)
				{
					min = Vector3.Min(min, blockMin[i]);
					max = Vector3.Max(max, blockMax[i]);
				}
				recordedBoxMin = min;
				recordedBoxMax = max;
				recordedBoxKnown = true;
			}
			min = recordedBoxMin;
			max = recordedBoxMax;
			return true;
		}

		private static readonly System.Collections.Generic.List<Collider> colliderBuffer = new System.Collections.Generic.List<Collider>();
		private CapsuleCollider soleCapsule;
		private bool soleCapsuleKnown;

		/// <summary>
		/// The character's body when it is one capsule on its root, as every character is built; null (a true null) when it
		/// is anything else. Found once per life.
		/// </summary>
		internal CapsuleCollider SoleCapsule
		{
			get
			{
				if (!soleCapsuleKnown)
				{
					GetComponentsInChildren(true, colliderBuffer);
					soleCapsule = colliderBuffer.Count == 1 && colliderBuffer[0] is CapsuleCollider capsule && capsule.gameObject == gameObject ? capsule : null;
					colliderBuffer.Clear();
					soleCapsuleKnown = true;
				}
				return soleCapsule;
			}
		}

		/// <summary>How far the body reaches from the character's position, however it is turned; no limit for one that is not a single capsule.</summary>
		/// <remarks>
		/// Worked out again every <see cref="BodyReachUses"/> asks (a tick each) and when the body changes size
		/// (<see cref="ForgetBodyReach"/>): a crowd being shot at asked for everybody's, every tick, and it hardly ever changes.
		/// </remarks>
		internal float BodyReach()
		{
			if (bodyReachUses > 0)
			{
				bodyReachUses--;
				return bodyReach;
			}
			bodyReachUses = BodyReachUses;
			return bodyReach = ResolveBodyReach();
		}

		private const int BodyReachUses = 30;
		private float bodyReach;
		private int bodyReachUses;

		/// <summary>The body changed size: the next <see cref="BodyReach"/> reads it again. Touches no engine object (a crouch calls it from a worker thread).</summary>
		internal void ForgetBodyReach()
		{
			bodyReachUses = 0;
			capsuleKnown = false;
		}

		/// <summary>The body's capsule as plain numbers, about the character's position and before its rotation: kept with <see cref="bodyReach"/>.</summary>
		private Vector3 capsuleCenter, capsuleHalfAxis;
		private float capsuleRadius;
		private bool capsuleKnown;

		/// <summary>
		/// The body's capsule at a pose: the two ends of its middle line, and its radius. False for a body that is not a single
		/// capsule. An engine read only when the size is not held (<see cref="ForgetBodyReach"/>).
		/// </summary>
		internal bool TryGetCapsuleAt(in Snapshot pose, out Vector3 end0, out Vector3 end1, out float radius)
		{
			if (!capsuleKnown)
			{
				ResolveBodyReach();
			}
			Vector3 center = pose.Position + pose.Rotation * capsuleCenter;
			Vector3 along = pose.Rotation * capsuleHalfAxis;
			end0 = center - along;
			end1 = center + along;
			radius = capsuleRadius;
			return capsuleKnown;
		}

		/// <summary>The body's capsule where it was last recorded, as <see cref="TryGetCapsuleAt"/>; false when nothing is recorded.</summary>
		internal bool TryGetRecordedCapsule(out Vector3 end0, out Vector3 end1, out float radius)
		{
			if (buffer == null || count == 0)
			{
				end0 = end1 = default;
				radius = 0f;
				return false;
			}
			return TryGetCapsuleAt(buffer[(writeIndex - 1 + buffer.Length) % buffer.Length], out end0, out end1, out radius);
		}

		private float ResolveBodyReach()
		{
			capsuleKnown = false;
			CapsuleCollider capsule = SoleCapsule;
			if (capsule == null)
			{
				return float.PositiveInfinity;
			}
			RewoundBodies.CapsuleInWorld(capsule, RewoundBodies.ScaleOf(transform), out Vector3 center, out float radius, out float height);
			capsuleCenter = center;
			capsuleRadius = radius;
			int direction = capsule.direction;
			capsuleHalfAxis = (direction == 0 ? Vector3.right : direction == 1 ? Vector3.up : Vector3.forward) * Mathf.Max(0f, height * 0.5f - radius);
			capsuleKnown = true;
			return center.magnitude + Mathf.Max(radius, height * 0.5f);
		}

		/// <summary>Number of ticks currently held, for diagnostics and tests.</summary>
		public int RecordedTicks => count;

		/// <summary>Capacity of the ring, for diagnostics and tests.</summary>
		public int Capacity => buffer?.Length ?? 0;
	}
}
