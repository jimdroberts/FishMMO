using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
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
		public HitPoseHistory Poses => poses;

		/// <summary>The twin, for tests.</summary>
		internal HitPoseModel Model => model;

		/// <summary>
		/// Binds to a set and a model pose (relative to <paramref name="meshRoot"/>, or to <paramref name="root"/> when that
		/// is null) and sizes the ring.
		/// </summary>
		public void Bind(HitboxTrackSet trackSet, Transform root, Transform meshRoot, Vector3 position, Quaternion rotation, float scale,
			ICharacter owner, int capacity)
		{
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
			model.Reset();
			poses.Clear();
			hasLastPosition = false;
			velocity = Vector3.zero;
			seenSwimming = false;
		}

		/// <summary>An acted-out cast, on the tick the cast broadcast names (the server sends it on this tick).</summary>
		public void Act(HitPoseAction action)
		{
			model.Act(action);
		}

		/// <summary>Steps the twin one tick from where the character now stands and records the pose on <paramref name="tick"/>.</summary>
		public void Record(uint tick, Vector3 position, float tickDelta)
		{
			if (set == null || !model.IsConfigured || tickDelta <= 0f)
			{
				return;
			}
			if (hasLastPosition)
			{
				Vector3 moved = (position - lastPosition) / tickDelta;
				velocity = moved.sqrMagnitude > ObservedMotion.TeleportSpeedSquared
					? Vector3.zero
					: Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-ObservedMotion.VelocityRate * tickDelta));
			}
			lastPosition = position;
			hasLastPosition = true;

			var motion = new CharacterMotion { Velocity = velocity, StillWater = float.NaN };
			ReadFooting(position, ref motion);
			bool dead = character != null && character.IsFlagged(CharacterFlags.IsDead);
			bool riding = (movement != null && movement.IsMounted) || (mount != null && mount.IsMounted);
			model.Step(in motion, dead, riding, tickDelta);
			poses.Record(tick, model.Key);
		}

		/// <summary>
		/// Footing as an observer's body reads it (<c>CharacterAnimationController.Observe</c>): what the server tells
		/// observers of a player (swimming, climbing, flying), the ground under its feet otherwise; every NPC stands unless
		/// the water is over it.
		/// </summary>
		private void ReadFooting(Vector3 feet, ref CharacterMotion motion)
		{
			if (isPlayer && movement != null)
			{
				motion.Swimming = movement.IsSwimming;
				motion.Climbing = movement.IsClimbing;
				if (motion.Swimming || motion.Climbing)
				{
					motion.Grounded = false;
					return;
				}
				if (movement.IsFlying)
				{
					motion.Grounded = true;
					return;
				}
				PhysicsScene physics = root.gameObject.scene.GetPhysicsScene();
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				motion.Grounded = physics.Raycast(feet + Vector3.up * ObservedMotion.GroundProbeHeight, Vector3.down,
					ObservedMotion.GroundProbeHeight + ObservedMotion.GroundTolerance, groundMask, QueryTriggerInteraction.Ignore);
				return;
			}
			float still = SurfaceWater.TryGetSurfaceAt(feet.x, feet.z, out float level) ? level : float.NaN;
			seenSwimming = ObservedMotion.Swimming(seenSwimming, still, feet.y, CharacterBody.CapsuleHeight);
			motion.Swimming = seenSwimming;
			motion.Grounded = !seenSwimming;
		}

		/// <summary>
		/// The world capsules at <paramref name="target"/> (an invalid target is the present), placed on the character's
		/// transform as it stands now: inside a rewind scope, where it stood at that tick.
		/// </summary>
		/// <returns>False when nothing is recorded or the pose is not covered: the whole body decides.</returns>
		public bool TryGetWorldCapsules(RewindTarget target, HitboxCapsule[] into, out int count)
		{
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
}
