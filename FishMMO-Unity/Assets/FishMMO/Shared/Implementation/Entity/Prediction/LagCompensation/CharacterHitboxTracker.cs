using System;
using System.Threading;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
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
	/// player one ground probe (an observer probes the same ground). Nothing is recorded while per-bone hits are off.
	/// </para>
	/// <para>
	/// <b>Off the main thread.</b> The server's recording pass prepares each tracker on the main thread
	/// (<see cref="Prepare"/>: the footing flags, and a player's ground probe as a <c>RaycastCommand</c>), then
	/// <see cref="HitPoseBatch"/> casts every probe at once on the job workers and steps the twins in a parallel job, each
	/// step working out the smoothed velocity from the position the main thread read.
	/// Every way in that reads or changes the twin or the ring first completes that job
	/// (<see cref="HitPoseBatch.Complete"/>), so nothing ever sees a half-stepped pose.
	/// </para>
	/// </remarks>
	public sealed class CharacterHitboxTracker
	{
		private readonly HitPoseModel model = new HitPoseModel();
		private readonly HitPoseHistory poses = new HitPoseHistory();

		private HitboxTrackSet set;
		private Transform root;
		private Transform meshRoot;
		private Vector3 modelPosition;
		private Quaternion modelRotation = Quaternion.identity;
		private float modelScale = 1f;

		private ICharacter character;
		private KCCController movement;
		private ICharacterMount mount;
		private bool isPlayer;
		private int groundMask;

		private Vector3 lastPosition;
		private bool hasLastPosition;
		private Vector3 velocity;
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

		/// <summary>The twin, for tests.</summary>
		internal HitPoseModel Model
		{
			get
			{
				HitPoseBatch.Complete();
				return model;
			}
		}

		/// <summary>The step prepared on the main thread for <see cref="HitPoseBatch"/>: what <see cref="FinishPending"/> reads.</summary>
		private CharacterMotion pendingMotion;
		private bool pendingDead;
		private bool pendingRiding;
		private uint pendingTick;
		private float pendingDelta;
		private Vector3 pendingPosition;
		/// <summary>The prepared step's ground probe in the batch, or -1 when its footing is already known.</summary>
		private int pendingRay = -1;

		/// <summary>
		/// Binds to a set and a model pose (relative to <paramref name="meshRoot"/>, or to <paramref name="root"/> when that
		/// is null) and sizes the ring.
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
			movement = root != null ? root.GetComponent<KCCController>() : null;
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
			model.Configure(set);
			poses.Allocate(capacity);
			Reset();
		}

		/// <summary>Forgets the motion and the poses: a character seen again after a gap starts as a fresh body does.</summary>
		public void Reset()
		{
			HitPoseBatch.Complete();
			model.Reset();
			poses.Clear();
			hasLastPosition = false;
			velocity = Vector3.zero;
			seenSwimming = false;
		}

		/// <summary>An acted-out cast, on the tick the cast broadcast names (the server sends it on this tick).</summary>
		public void Act(HitPoseAction action)
		{
			HitPoseBatch.Complete();
			model.Act(action);
		}

		/// <summary>Steps the twin one tick from where the character now stands and records the pose on <paramref name="tick"/>.</summary>
		public void Record(uint tick, Vector3 position, float tickDelta)
		{
			HitPoseBatch.Complete();
			if (!TryBeginStep(tick, position, tickDelta, out bool probe, out PhysicsScene physics, out Vector3 from, out float distance))
			{
				return;
			}
			if (probe)
			{
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				pendingMotion.Grounded = physics.Raycast(from, Vector3.down, distance, groundMask, QueryTriggerInteraction.Ignore);
			}
			StepPending();
		}

		/// <summary>
		/// The main thread's half of <see cref="Record"/> for <see cref="HitPoseBatch"/>: everything that reads the character
		/// or the scene, with a player's ground probe queued as a command instead of cast. False when there is nothing to step.
		/// </summary>
		internal bool Prepare(uint tick, Vector3 position, float tickDelta)
		{
			if (!TryBeginStep(tick, position, tickDelta, out bool probe, out PhysicsScene physics, out Vector3 from, out float distance))
			{
				return false;
			}
			pendingRay = -1;
			if (probe)
			{
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				pendingRay = HitPoseBatch.AddProbe(new RaycastCommand(physics, from, Vector3.down,
					new QueryParameters(groundMask, false, QueryTriggerInteraction.Ignore, Physics.queriesHitBackfaces), distance));
			}
			HitPoseBatch.Add(this);
			return true;
		}

		/// <summary>The worker's half: the probe's answer, then the twin's step and the ring. Plain data only.</summary>
		internal void FinishPending(NativeArray<RaycastHit> probes)
		{
			if (pendingRay >= 0)
			{
				pendingMotion.Grounded = probes[pendingRay].colliderEntityId != EntityId.None;
				pendingRay = -1;
			}
			StepPending();
		}

		/// <summary>
		/// Everything before the twin's step that reads the character or the scene: the gates, the flags, and the footing, or the ground
		/// probe that settles it (<paramref name="probe"/>: from <paramref name="from"/> straight down for <paramref name="distance"/>).
		/// </summary>
		private bool TryBeginStep(uint tick, Vector3 position, float tickDelta, out bool probe, out PhysicsScene physics, out Vector3 from, out float distance)
		{
			probe = false;
			physics = default;
			from = default;
			distance = 0f;
			if (set == null || !model.IsConfigured || tickDelta <= 0f)
			{
				return false;
			}
			// The smoothed velocity is the twin's own state, so it is worked out in the step (on a worker, in a batch).
			pendingPosition = position;
			pendingMotion = new CharacterMotion { StillWater = float.NaN };
			probe = ReadFooting(position, ref pendingMotion);
			if (probe)
			{
				physics = root.gameObject.scene.GetPhysicsScene();
				from = position + Vector3.up * ObservedMotion.GroundProbeHeight;
				distance = ObservedMotion.GroundProbeHeight + ObservedMotion.GroundTolerance;
			}
			pendingDead = character != null && character.IsFlagged(CharacterFlags.IsDead);
			pendingRiding = (movement != null && movement.IsMounted) || (mount != null && mount.IsMounted);
			pendingTick = tick;
			pendingDelta = tickDelta;
			return true;
		}

		private void StepPending()
		{
			if (hasLastPosition)
			{
				Vector3 moved = (pendingPosition - lastPosition) / pendingDelta;
				velocity = moved.sqrMagnitude > ObservedMotion.TeleportSpeedSquared
					? Vector3.zero
					: Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-ObservedMotion.VelocityRate * pendingDelta));
			}
			lastPosition = pendingPosition;
			hasLastPosition = true;
			pendingMotion.Velocity = velocity;
			model.Step(in pendingMotion, pendingDead, pendingRiding, pendingDelta);
			poses.Record(pendingTick, model.Key);
		}

		/// <summary>
		/// Footing as an observer's body reads it (<c>CharacterAnimationController.Observe</c>): what the server tells
		/// observers of a player (swimming, climbing, flying), the ground under its feet otherwise; every NPC stands unless
		/// the water is over it.
		/// </summary>
		/// <summary>The footing the twin steps on; true when a player's ground probe still has to settle <c>Grounded</c>.</summary>
		private bool ReadFooting(Vector3 feet, ref CharacterMotion motion)
		{
			if (isPlayer && movement != null)
			{
				motion.Swimming = movement.IsSwimming;
				motion.Climbing = movement.IsClimbing;
				if (motion.Swimming || motion.Climbing)
				{
					motion.Grounded = false;
					return false;
				}
				if (movement.IsFlying)
				{
					motion.Grounded = true;
					return false;
				}
				return true;
			}
			float still = SurfaceWater.TryGetSurfaceAt(feet.x, feet.z, out float level) ? level : float.NaN;
			seenSwimming = ObservedMotion.Swimming(seenSwimming, still, feet.y, CharacterBody.CapsuleHeight);
			motion.Swimming = seenSwimming;
			motion.Grounded = !seenSwimming;
			return false;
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
			HitboxPoseEvaluator.ToWorld(into, count, modelToWorld, modelScale * meshRoot.lossyScale.y);
			return true;
		}
	}

	/// <summary>
	/// The recording pass's hit-pose work on the job workers (<see cref="CharacterHitboxTracker.Prepare"/>): every player's
	/// ground probe cast as one batch, then every twin stepped in parallel.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The probes are cast and finished before <see cref="Schedule"/> returns, so the physics world is only read while the
	/// main thread waits, at the point the probe always ran. A <c>RaycastCommand</c> asks what <c>PhysicsScene.Raycast</c>
	/// did: the same scene, ray, layers and trigger rule; any hit at all means grounded.
	/// </para>
	/// <para>
	/// The steps then run while the main thread goes on with the tick. Each touches only its own tracker's twin and ring,
	/// which nothing else reads or writes until <see cref="Complete"/>: every tracker member that does calls it first, and
	/// the recorder calls it at the next pre-tick, before anything of the next tick runs.
	/// </para>
	/// </remarks>
	public static class HitPoseBatch
	{
		/// <summary>Steps the twins on the job workers; off, each tracker records on the main thread as before.</summary>
		public static bool Parallel = true;

		/// <summary>Trackers handed to a worker at a time, and probes per raycast job.</summary>
		public static int JobBatchSize = 8, ProbesPerJob = 32;

		/// <summary>Batches run, twins stepped in them, and steps that threw (that tracker keeps its last pose).</summary>
		public static long Batches, Steps, Faults;

		private static CharacterHitboxTracker[] trackers = new CharacterHitboxTracker[256];
		private static int count;
		private static NativeArray<RaycastCommand> probes;
		private static NativeArray<RaycastHit> hits;
		private static int probeCount;
		private static JobHandle running;
		private static bool scheduled;

		/// <summary>True while a batch's steps may still be running.</summary>
		public static bool Pending => scheduled;

		/// <summary>Queues a prepared tracker for this pass's step.</summary>
		internal static void Add(CharacterHitboxTracker tracker)
		{
			if (count == trackers.Length)
			{
				Array.Resize(ref trackers, trackers.Length * 2);
			}
			trackers[count++] = tracker;
		}

		/// <summary>Queues a ground probe; its index in the answers.</summary>
		internal static int AddProbe(RaycastCommand command)
		{
			EnsureProbeRoom();
			probes[probeCount] = command;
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

		/// <summary>Casts this pass's probes (waiting for them) and starts the twins' steps on the workers. Main thread.</summary>
		internal static void Schedule()
		{
			if (count == 0)
			{
				return;
			}
			Batches++;
			Steps += count;
			if (probeCount > 0)
			{
				RaycastCommand.ScheduleBatch(probes.GetSubArray(0, probeCount), hits.GetSubArray(0, probeCount),
					Math.Max(1, ProbesPerJob), 1, default(JobHandle)).Complete();
			}
			EnsureProbeRoom();
			running = new StepJob { Probes = hits }.Schedule(count, Math.Max(1, JobBatchSize));
			scheduled = true;
			JobHandle.ScheduleBatchedJobs();
		}

		/// <summary>Waits for the running steps, if any, and empties the batch. Main thread; cheap when nothing runs.</summary>
		public static void Complete()
		{
			if (!scheduled)
			{
				return;
			}
			scheduled = false;
			running.Complete();
			running = default;
			Array.Clear(trackers, 0, count);
			count = 0;
			probeCount = 0;
		}

		/// <summary>Finishes any batch and releases the probe buffers (shutdown and tests).</summary>
		public static void Dispose()
		{
			Complete();
			Array.Clear(trackers, 0, count);
			count = 0;
			probeCount = 0;
			if (probes.IsCreated)
			{
				probes.Dispose();
				hits.Dispose();
			}
		}

		/// <summary>One tracker's step (a managed job: the trackers come from the static list, the answers from its field).</summary>
		private struct StepJob : IJobParallelFor
		{
			[ReadOnly]
			public NativeArray<RaycastHit> Probes;

			public void Execute(int index)
			{
				try
				{
					trackers[index].FinishPending(Probes);
				}
				catch (Exception)
				{
					Interlocked.Increment(ref Faults);
				}
			}
		}
	}
}
