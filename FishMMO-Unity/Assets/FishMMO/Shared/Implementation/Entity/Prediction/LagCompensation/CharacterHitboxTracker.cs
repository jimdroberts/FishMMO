using System;
using FishMMO.Core;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One character's per-bone hitboxes on the server: which baked tracks it wears and where its model sits, the pose its
	/// observers' bodies show (<see cref="HitPoseModel"/>), and a ring of those poses beside its position history.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Owned by <see cref="CharacterPositionHistory"/></b>, recorded in the same pass and on the same tick, so the bones
	/// of a rewound tick always belong to the root of that tick. Characters nobody observes are not recorded here either.
	/// </para>
	/// <para>
	/// <b>The binding</b> places the baked model under the character: which set (by the model's avatar name) and the model's
	/// pose relative to the character's MeshRoot. It is read, in order, from the history's serialized binding (written onto
	/// the prefab by <c>LagCompensationWiringTool</c>, for builds that carry no model), from a live model under the MeshRoot
	/// (an NPC whose model is part of its prefab, in the editor or any build that keeps it), or, for a player wearing a
	/// humanoid body, the default humanoid set at the MeshRoot (a race model is loaded there at its origin and scale one).
	/// Anything else has no tracks and is hit whole.
	/// </para>
	/// <para>
	/// <b>Cost.</b> Fixed memory: the twin's arrays and the ring, sized once. Per recorded tick: one twin step, and for a
	/// player in the air one ground probe (an observer probes the same ground). Nothing is recorded while per-bone hits are off.
	/// </para>
	/// <para>
	/// <b>Off the main thread.</b> The twin and the ring are a row of <see cref="HitPoseRows"/> (plain data in native
	/// arrays, one slot per tracker). The server's recording pass prepares each tracker on the main thread
	/// (<see cref="Prepare"/>: the footing, death and riding flags as one step input, and a player's ground probe as a
	/// <c>RaycastCommand</c>), then <see cref="HitPoseBatch"/> casts every probe at once and steps every row in one
	/// Burst-compiled parallel job, which works out the smoothed velocity from the position the main thread read.
	/// Every way in that reads or changes the twin or the ring first completes that job
	/// (<see cref="HitPoseBatch.Complete"/>), so nothing ever sees a half-stepped pose.
	/// </para>
	/// <para>
	/// <b>Main-thread glue, kept to reads that can change.</b> What cannot change while the tracker is bound is settled at
	/// <see cref="Bind"/> (the set's usability, the movement and mount parts, the ground mask); the physics scene comes from
	/// the history, which reads it again only when the character's scene changes. Each tick reads only the flags that can
	/// change any tick: footing, death and riding.
	/// </para>
	/// </remarks>
	public sealed class CharacterHitboxTracker
	{
		/// <summary>The ring, as a view of this tracker's row.</summary>
		private readonly HitPoseHistory poses = new HitPoseHistory();

		/// <summary>This tracker's row in <see cref="HitPoseRows"/>, or -1 while it holds none.</summary>
		private int slot = -1;

		/// <summary>True while bound to a usable set with a row: what lets a tick be stepped at all.</summary>
		private bool ready;

		private HitboxTrackSet set;
		private Transform root;
		private Transform meshRoot;
		private Vector3 modelPosition;
		private Quaternion modelRotation = Quaternion.identity;
		private float modelScale = 1f;
		/// <summary>How thick a player made each part of its body; null for everybody else, who are as baked.</summary>
		private float[] girths;

		private ICharacter character;
		private KCCController movement;
		/// <summary>True when <see cref="movement"/> was found at bind (it lives and dies with the character's GameObject).</summary>
		private bool hasMovement;
		private ICharacterMount mount;
		private bool isPlayer;
		private int groundMask;

		/// <summary>An NPC's footing in water, as an observer's body reads it (<see cref="ObservedMotion.Swimming"/>): it has hysteresis.</summary>
		private bool seenSwimming;

		/// <summary>The baked set this character wears.</summary>
		public HitboxTrackSet Set => set;

		/// <summary>The poses recorded, for diagnostics and tests.</summary>
		public HitPoseHistory Poses
		{
			get
			{
				HitPoseBatch.Complete();
				return poses;
			}
		}

		/// <summary>This tracker's row in <see cref="HitPoseRows"/>, or -1: for tests.</summary>
		internal int Slot => slot;

		/// <summary>The twin's key after its last step (unknown before any), for tests.</summary>
		internal HitPoseKey LatestKey
		{
			get
			{
				HitPoseBatch.Complete();
				return slot >= 0 ? HitPoseRows.Twins[slot].Key : HitPoseKey.Unknown;
			}
		}

		/// <summary>
		/// Binds to a set and a model pose (relative to <paramref name="meshRoot"/>, or to <paramref name="root"/> when that
		/// is null), rents its row when it holds none, and sizes the ring.
		/// </summary>
		public void Bind(HitboxTrackSet trackSet, Transform root, Transform meshRoot, Vector3 position, Quaternion rotation, float scale,
			ICharacter owner, int capacity)
		{
			HitPoseBatch.Complete();
			set = trackSet;
			this.root = root;
			this.meshRoot = meshRoot != null ? meshRoot : root;
			modelPosition = position;
			modelRotation = rotation;
			modelScale = scale > 0f ? scale : 1f;
			character = owner;
			isPlayer = owner is IPlayerCharacter;
			if (owner is BaseCharacter body && set != null && set.IsUsable)
			{
				girths ??= new float[HitboxTrackSet.MaxHitboxes];
				body.Build.Girths(set, girths);
			}
			else
			{
				girths = null;
			}
			movement = root != null ? root.GetComponent<KCCController>() : null;
			hasMovement = movement != null;
			mount = null;
			if (owner != null && owner.TryGet(out ICharacterMount found))
			{
				mount = found;
			}
			int solid = LayerMask.GetMask("Default", "Ground");
			groundMask = solid != 0 ? solid : Physics.DefaultRaycastLayers;
			int playerLayer = LayerMask.NameToLayer("Player");
			if (playerLayer >= 0)
			{
				groundMask &= ~(1 << playerLayer);
			}
			if (slot < 0)
			{
				slot = HitPoseRows.Rent();
				poses.Attach(slot);
			}
			bool configured = HitPoseRows.Configure(slot, set, modelScale);
			poses.Allocate(capacity);
			ready = set != null && configured;
			Reset();
		}

		/// <summary>True while the tracker holds a row (bound and not released since): only then is anything stepped or recorded.</summary>
		public bool HoldsRow => slot >= 0;

		/// <summary>
		/// Gives the row back (the character stopped): nothing is stepped, recorded or resolved until it binds again. A
		/// pooled character binds again when its server starts.
		/// </summary>
		public void Release()
		{
			HitPoseBatch.Complete();
			ready = false;
			if (slot >= 0)
			{
				poses.Detach();
				HitPoseRows.Release(slot);
				slot = -1;
			}
			seenSwimming = false;
		}

		/// <summary>Forgets the motion and the poses: a character seen again after a gap starts as a fresh body does.</summary>
		public void Reset()
		{
			HitPoseBatch.Complete();
			if (slot >= 0)
			{
				HitPoseRows.Reset(slot);
			}
			seenSwimming = false;
		}

		/// <summary>An acted-out cast, on the tick the cast broadcast names (the server sends it on this tick).</summary>
		public void Act(HitPoseAction action)
		{
			HitPoseBatch.Complete();
			if (slot >= 0)
			{
				HitPoseRows.Act(slot, action);
			}
		}

		/// <summary>
		/// Steps the twin one tick from where the character now stands and records the pose on <paramref name="tick"/>, here
		/// and now (batching off, and tests): the same step the batch runs, on the main thread.
		/// </summary>
		public void Record(uint tick, Vector3 position, float tickDelta)
		{
			HitPoseBatch.Complete();
			if (!ready || tickDelta <= 0f)
			{
				return;
			}
			byte flags = ReadFlags(position, out bool probe);
			if (probe)
			{
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				PhysicsScene physics = root.gameObject.scene.GetPhysicsScene();
				if (physics.Raycast(position + Vector3.up * ObservedMotion.GroundProbeHeight, Vector3.down,
					ObservedMotion.GroundProbeHeight + ObservedMotion.GroundTolerance, groundMask, QueryTriggerInteraction.Ignore))
				{
					flags |= HitPoseStepInput.Grounded;
				}
			}
			HitPoseRates rates = HitPoseRates.For(tickDelta);
			HitPoseTwinRules.StepRow(HitPoseRows.Twins, HitPoseRows.Lanes, HitPoseRows.Rings, HitPoseRows.RingTicks, HitPoseRows.RingKeys,
				HitPoseRows.RingStride, slot, position, (flags & HitPoseStepInput.Grounded) != 0, (flags & HitPoseStepInput.Swimming) != 0,
				(flags & HitPoseStepInput.Climbing) != 0, (flags & HitPoseStepInput.Dead) != 0, (flags & HitPoseStepInput.Riding) != 0,
				tick, in rates);
		}

		/// <summary>
		/// The main thread's half of <see cref="Record"/> for <see cref="HitPoseBatch"/>: the flags that can change this tick,
		/// as one step input, with a player's ground probe queued as a command instead of cast. The tick and its length are
		/// the pass's (<see cref="HitPoseBatch.Begin"/>). False when there is nothing to step.
		/// </summary>
		/// <param name="position">Where the character stands after this tick's movement.</param>
		/// <param name="physics">The physics scene of the character's scene (the history keeps it per scene).</param>
		internal bool Prepare(Vector3 position, in PhysicsScene physics)
		{
			if (!ready || !HitPoseBatch.IsOpen)
			{
				return false;
			}
			var input = new HitPoseStepInput { Slot = slot, Position = position, Probe = -1 };
			input.Flags = ReadFlags(position, out bool probe);
			if (probe)
			{
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				input.Probe = HitPoseBatch.AddProbe(physics, position + Vector3.up * ObservedMotion.GroundProbeHeight,
					ObservedMotion.GroundProbeHeight + ObservedMotion.GroundTolerance, groundMask);
			}
			HitPoseBatch.Add(in input);
			return true;
		}

		/// <summary>
		/// The flags of this tick's step: footing as an observer's body reads it, death and riding; <paramref name="probe"/> is
		/// true when a player's ground probe still has to settle <see cref="HitPoseStepInput.Grounded"/>.
		/// </summary>
		private byte ReadFlags(Vector3 feet, out bool probe)
		{
			byte flags = ReadFooting(feet, out probe);
			if (character != null && character.IsFlagged(CharacterFlags.IsDead))
			{
				flags |= HitPoseStepInput.Dead;
			}
			if ((hasMovement && movement.IsMounted) || (mount != null && mount.IsMounted))
			{
				flags |= HitPoseStepInput.Riding;
			}
			return flags;
		}

		/// <summary>
		/// Footing as an observer's body reads it (<c>CharacterAnimationController.Observe</c>): what the server tells
		/// observers of a player (swimming, climbing, flying, standing), the ground under its feet otherwise; every NPC stands
		/// unless the water is over it. True in <paramref name="probe"/> when a player's ground probe still has to settle it.
		/// </summary>
		private byte ReadFooting(Vector3 feet, out bool probe)
		{
			probe = false;
			if (isPlayer && hasMovement)
			{
				bool swimming = movement.IsSwimming;
				bool climbing = movement.IsClimbing;
				if (swimming || climbing)
				{
					return (byte)((swimming ? HitPoseStepInput.Swimming : 0) | (climbing ? HitPoseStepInput.Climbing : 0));
				}
				if (movement.IsFlying || movement.StandsOnGround)
				{
					return HitPoseStepInput.Grounded;
				}
				probe = true;
				return 0;
			}
			float still = SurfaceWater.TryGetSurfaceAt(feet.x, feet.z, out float level) ? level : float.NaN;
			seenSwimming = ObservedMotion.Swimming(seenSwimming, still, feet.y, CharacterBody.CapsuleHeight * modelScale);
			return seenSwimming ? HitPoseStepInput.Swimming : HitPoseStepInput.Grounded;
		}

		/// <summary>
		/// The world capsules at <paramref name="target"/> (an invalid target is the present), placed on the character's
		/// transform as it stands now: inside a rewind scope, where it stood at that tick.
		/// </summary>
		/// <returns>False when nothing is recorded or the pose is not covered: the whole body decides.</returns>
		public bool TryGetWorldCapsules(RewindTarget target, HitboxCapsule[] into, out int count)
		{
			HitPoseBatch.Complete();
			count = 0;
			if (set == null || meshRoot == null || !poses.TryResolve(target, out HitPoseKey older, out HitPoseKey newer, out float alpha))
			{
				return false;
			}
			count = HitboxPoseEvaluator.EvaluateBetween(set, older, newer, alpha, into);
			if (count == 0)
			{
				return false;
			}
			Matrix4x4 modelToWorld = meshRoot.localToWorldMatrix * Matrix4x4.TRS(modelPosition, modelRotation, new Vector3(modelScale, modelScale, modelScale));
			HitboxPoseEvaluator.ToWorld(into, count, modelToWorld, modelScale * meshRoot.lossyScale.y, girths);
			return true;
		}
	}

	/// <summary>One character's step in a recording pass: its row, where it stands and the flags of its footing, death and riding.</summary>
	/// <remarks>Byte flags, not bools: the step job is compiled, and plain bytes cross into it unchanged.</remarks>
	public struct HitPoseStepInput
	{
		/// <summary>On the ground (or settled by <see cref="Probe"/>).</summary>
		public const byte Grounded = 1;
		/// <summary>In the water.</summary>
		public const byte Swimming = 2;
		/// <summary>On a ladder or a rope.</summary>
		public const byte Climbing = 4;
		/// <summary>Dead.</summary>
		public const byte Dead = 8;
		/// <summary>Astride a mount.</summary>
		public const byte Riding = 16;

		/// <summary>The character's row in <see cref="HitPoseRows"/>.</summary>
		public int Slot;
		/// <summary>Where it stands after this tick's movement.</summary>
		public Vector3 Position;
		/// <summary>Its ground probe in the batch's answers, or -1 when its footing is already known.</summary>
		public int Probe;
		/// <summary><see cref="Grounded"/>, <see cref="Swimming"/>, <see cref="Climbing"/>, <see cref="Dead"/>, <see cref="Riding"/>.</summary>
		public byte Flags;
	}

	/// <summary>
	/// The recording pass's hit-pose work on the job workers (<see cref="CharacterHitboxTracker.Prepare"/>): every player's
	/// ground probe cast as one batch, then every prepared row of <see cref="HitPoseRows"/> stepped in one Burst-compiled
	/// parallel job.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The probes are cast and finished before <see cref="Schedule"/> returns, so the physics world is only read while the
	/// main thread waits, at the point the probe always ran. A <c>RaycastCommand</c> asks what <c>PhysicsScene.Raycast</c>
	/// did: the same scene, ray, layers and trigger rule; any hit at all means grounded.
	/// </para>
	/// <para>
	/// The steps then run while the main thread goes on with the tick. Each writes only its own row, which nothing else
	/// reads or writes until <see cref="Complete"/>: every tracker and row member that does calls it first, and the recorder
	/// calls it at the next pre-tick, before anything of the next tick runs.
	/// </para>
	/// <para>
	/// <b>Per pass, not per character.</b> The tick, its length and the easing factors that follow from it
	/// (<see cref="HitPoseRates"/>, the exponentials), and the engine's back-face setting for the probes, are read once in
	/// <see cref="Begin"/>; every character's step shares them.
	/// </para>
	/// <para>
	/// <b>Exact.</b> The job is compiled with strict floating point (no reordering, no fused multiply-add) and evaluates no
	/// exponential, so each row steps through exactly the operations the managed twin performs, in the same order:
	/// <c>HitPoseRowEquivalenceTests</c> holds the two to the same bits.
	/// </para>
	/// </remarks>
	public static class HitPoseBatch
	{
		/// <summary>Steps the rows on the job workers; off, each tracker records on the main thread as before.</summary>
		public static bool Parallel = true;

		/// <summary>Rows handed to a worker at a time, and probes per raycast job.</summary>
		public static int JobBatchSize = 16, ProbesPerJob = 32;

		/// <summary>
		/// Batches run, rows stepped in them, and steps that threw. A compiled step cannot throw (plain arithmetic over rows
		/// that exist), so <see cref="Faults"/> stays zero; it is kept for the diagnostics that print it.
		/// </summary>
		public static long Batches, Steps, Faults;

		private static NativeArray<HitPoseStepInput> inputs;
		private static int count;
		private static NativeArray<RaycastCommand> probes;
		private static NativeArray<RaycastHit> hits;
		private static int probeCount;
		private static JobHandle running;
		private static bool scheduled;
		/// <summary>This pass's probes, and whether they may still be casting.</summary>
		private static JobHandle casting;
		private static bool probesOut;

		private static uint passTick;
		private static HitPoseRates passRates;
		private static bool passOpen;
		private static bool hitBackfaces;

		/// <summary>True while a batch's steps may still be running.</summary>
		public static bool Pending => scheduled;

		/// <summary>True between <see cref="Begin"/> and <see cref="Schedule"/> of a pass with a step to take (its length above zero).</summary>
		internal static bool IsOpen => passOpen;

		/// <summary>Rows queued in the open pass.</summary>
		internal static int Queued => count;

		/// <summary>
		/// Opens a pass: the tick every row records on, its length, the easing factors of that length, and the engine's
		/// back-face setting for the ground probes, read once for every character the pass prepares. Main thread.
		/// </summary>
		internal static void Begin(uint tick, float tickDelta)
		{
			Complete();
			passTick = tick;
			passOpen = tickDelta > 0f;
			passRates = passOpen ? HitPoseRates.For(tickDelta) : default;
			hitBackfaces = Physics.queriesHitBackfaces;
		}

		/// <summary>Queues a prepared row for this pass's step.</summary>
		internal static void Add(in HitPoseStepInput input)
		{
			if (!inputs.IsCreated || count == inputs.Length)
			{
				int size = inputs.IsCreated ? inputs.Length * 2 : 256;
				var grown = new NativeArray<HitPoseStepInput>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
				if (inputs.IsCreated)
				{
					NativeArray<HitPoseStepInput>.Copy(inputs, grown, count);
					inputs.Dispose();
				}
				inputs = grown;
			}
			inputs[count++] = input;
		}

		/// <summary>Queues a ground probe straight down from <paramref name="from"/>; its index in the answers.</summary>
		internal static int AddProbe(in PhysicsScene physics, Vector3 from, float distance, int layerMask)
		{
			EnsureProbeRoom();
			probes[probeCount] = new RaycastCommand(physics, from, Vector3.down,
				new QueryParameters(layerMask, false, QueryTriggerInteraction.Ignore, hitBackfaces), distance);
			return probeCount++;
		}

		/// <summary>Makes the probe buffers (the step job reads the answers even when no probe was queued), with room for one more.</summary>
		private static void EnsureProbeRoom()
		{
			if (!probes.IsCreated || probeCount == probes.Length)
			{
				int size = probes.IsCreated ? probes.Length * 2 : 256;
				var grown = new NativeArray<RaycastCommand>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
				if (probes.IsCreated)
				{
					NativeArray<RaycastCommand>.Copy(probes, grown, probeCount);
					probes.Dispose();
					hits.Dispose();
				}
				probes = grown;
				hits = new NativeArray<RaycastHit>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			}
		}

		/// <summary>
		/// Starts this pass's probes on the workers, and the rows' steps behind them. Main thread. The probes read the physics
		/// scenes: whoever calls this calls <see cref="FinishProbes"/> before anything moves, adds or removes a collider.
		/// </summary>
		internal static void Schedule()
		{
			passOpen = false;
			if (count == 0)
			{
				probeCount = 0;
				return;
			}
			Batches++;
			Steps += count;
			if (!hits.IsCreated)
			{
				EnsureProbeRoom();
			}
			casting = default;
			if (probeCount > 0)
			{
				casting = RaycastCommand.ScheduleBatch(probes.GetSubArray(0, probeCount), hits.GetSubArray(0, probeCount),
					Math.Max(1, ProbesPerJob), 1, default(JobHandle));
				probesOut = true;
			}
			running = new StepJob
			{
				Inputs = inputs,
				Probes = hits,
				Twins = HitPoseRows.Twins,
				Lanes = HitPoseRows.Lanes,
				Rings = HitPoseRows.Rings,
				RingTicks = HitPoseRows.RingTicks,
				RingKeys = HitPoseRows.RingKeys,
				RingStride = HitPoseRows.RingStride,
				Tick = passTick,
				Rates = passRates,
			}.Schedule(count, Math.Max(1, JobBatchSize), casting);
			scheduled = true;
			JobHandle.ScheduleBatchedJobs();
		}

		/// <summary>True while a pass's probes may still be casting.</summary>
		internal static bool ProbesOut => probesOut;

		/// <summary>
		/// Waits for the probes of the last <see cref="Schedule"/>, if any are out; the steps run on. From here the physics scenes
		/// may change. Main thread.
		/// </summary>
		internal static void FinishProbes()
		{
			if (!probesOut)
			{
				return;
			}
			probesOut = false;
			casting.Complete();
			casting = default;
		}

		/// <summary>Waits for the running steps, if any, and empties the batch. Main thread; cheap when nothing runs.</summary>
		public static void Complete()
		{
			if (!scheduled)
			{
				return;
			}
			scheduled = false;
			FinishProbes();
			running.Complete();
			running = default;
			count = 0;
			probeCount = 0;
		}

		/// <summary>Finishes any batch and releases the batch's buffers (shutdown and tests); the rows stay.</summary>
		public static void Dispose()
		{
			Complete();
			count = 0;
			probeCount = 0;
			passOpen = false;
			if (probes.IsCreated)
			{
				probes.Dispose();
				hits.Dispose();
			}
			if (inputs.IsCreated)
			{
				inputs.Dispose();
			}
		}

		/// <summary>
		/// Every prepared row's step: the probe's answer, then <see cref="HitPoseTwinRules.StepRow"/>. Compiled with strict
		/// floating point, so it performs exactly the managed twin's operations.
		/// </summary>
		[BurstCompile(FloatPrecision.High, FloatMode.Strict, CompileSynchronously = true)]
		private struct StepJob : IJobParallelFor
		{
			[ReadOnly]
			public NativeArray<HitPoseStepInput> Inputs;

			[ReadOnly]
			public NativeArray<RaycastHit> Probes;

			// Each step writes only its own slot's row, never the row of the index it runs at.
			[NativeDisableParallelForRestriction]
			public NativeArray<HitPoseTwin> Twins;

			[NativeDisableParallelForRestriction]
			public NativeArray<float> Lanes;

			[NativeDisableParallelForRestriction]
			public NativeArray<HitPoseRing> Rings;

			[NativeDisableParallelForRestriction]
			public NativeArray<uint> RingTicks;

			[NativeDisableParallelForRestriction]
			public NativeArray<HitPoseKey> RingKeys;

			public int RingStride;
			public uint Tick;
			public HitPoseRates Rates;

			public void Execute(int index)
			{
				HitPoseStepInput input = Inputs[index];
				int flags = input.Flags;
				bool grounded = (flags & HitPoseStepInput.Grounded) != 0;
				if (input.Probe >= 0)
				{
					grounded = Probes[input.Probe].colliderEntityId != EntityId.None;
				}
				HitPoseTwinRules.StepRow(Twins, Lanes, Rings, RingTicks, RingKeys, RingStride, input.Slot, input.Position, grounded,
					(flags & HitPoseStepInput.Swimming) != 0, (flags & HitPoseStepInput.Climbing) != 0,
					(flags & HitPoseStepInput.Dead) != 0, (flags & HitPoseStepInput.Riding) != 0, Tick, in Rates);
			}
		}
	}
}
