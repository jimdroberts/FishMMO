using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The clips a humanoid body plays, by the slot <see cref="CharacterBody"/> plays them in: the seventeen whole-body
	/// inputs first, in the body's own input order, then the five arms-only clips.
	/// </summary>
	/// <remarks>
	/// A slot, not an asset: a slot whose clip a set leaves out is baked from the clip the body stands in for it
	/// (<see cref="CharacterBody.ResolveInputClip"/>), so a track exists for every slot the body can show. The numbers are
	/// persisted in baked <see cref="HitboxTrackSet"/> assets; add new slots at the end.
	/// </remarks>
	public enum HitPoseClip : byte
	{
		None = 0,
		Idle = 1,
		Walk = 2,
		Run = 3,
		JumpUp = 4,
		MidAir = 5,
		Fall = 6,
		CrouchIdle = 7,
		CrouchWalk = 8,
		Tread = 9,
		SwimSurface = 10,
		SwimUnder = 11,
		Climb = 12,
		SitGround = 13,
		SitSeat = 14,
		Roll = 15,
		Death = 16,
		Ride = 17,
		PunchRight = 18,
		PunchLeft = 19,
		Cast = 20,
		Block = 21,
		Deflect = 22,
		Count = 23,
	}

	/// <summary>What a character's arms or whole body was told to act out, as a cast every observer sees tells it.</summary>
	/// <remarks>
	/// The server's side of <c>AbilityController.ActOut</c>: the same ability types map to the same actions, so the pose the
	/// server records is the one each observer's body plays from the cast broadcast it already receives.
	/// </remarks>
	public enum HitPoseAction : byte
	{
		None = 0,
		Attack = 1,
		Cast = 2,
		Block = 3,
		Unblock = 4,
		Roll = 5,
		Deflect = 6,
	}

	/// <summary>Whether a per-bone test could answer, and what it answered.</summary>
	public enum HitboxTestResult : byte
	{
		/// <summary>No per-bone answer: switched off, no baked tracks, or a pose the tracks do not cover. Whole-body decides.</summary>
		NoTracks = 0,
		/// <summary>The shape crossed the whole-body collider but no bone: not a hit.</summary>
		Miss = 1,
		/// <summary>The shape crossed a bone.</summary>
		Hit = 2,
	}

	/// <summary>One joint of a baked skeleton: the humanoid bone it is, its parent joint, and whether the arms layer poses it.</summary>
	/// <remarks>
	/// Only the joints the hitboxes hang from and their ancestors are kept, parents before children. A joint's parent is
	/// its nearest kept ancestor; the root (the hips) has none and is stored in the model's space.
	/// </remarks>
	[Serializable]
	public struct HitboxJoint
	{
		/// <summary>The humanoid bone.</summary>
		public HumanBodyBones Bone;

		/// <summary>The parent joint's index, or -1 for the root.</summary>
		public int Parent;

		/// <summary>True for a joint the arms layer's avatar mask covers (shoulders, arms, hands).</summary>
		public bool Arm;
	}

	/// <summary>One hitbox of a humanoid: a capsule between two bones (or past the last one), and how fat it is.</summary>
	/// <remarks>
	/// Only the bake reads the bones; what the server reads is the capsule each frame produced. The radius is authored
	/// (as a share of the model's standing height), not measured: a mesh's thickness round a bone is not in its skeleton.
	/// </remarks>
	[Serializable]
	public struct HitboxDefinition
	{
		/// <summary>A short name, for logs and the debug view.</summary>
		public string Name;

		/// <summary>The bone the capsule starts at.</summary>
		public HumanBodyBones From;

		/// <summary>The bone the capsule ends at, or <see cref="HumanBodyBones.LastBone"/> to extend past <see cref="From"/>.</summary>
		public HumanBodyBones To;

		/// <summary>With no <see cref="To"/>: the bone behind <see cref="From"/>, whose direction the capsule carries on.</summary>
		public HumanBodyBones Back;

		/// <summary>With no <see cref="To"/>: how far past <see cref="From"/> the capsule reaches, metres on the baked model.</summary>
		public float Extension;

		/// <summary>The capsule's radius, metres on the baked model.</summary>
		public float Radius;

		/// <summary>True for a bone the arms layer poses (its avatar mask's arms): an arms clip moves it over the legs' clip.</summary>
		public bool Arm;

		/// <summary>The joint the capsule starts at.</summary>
		public int FromJoint;

		/// <summary>The joint the capsule ends at, or -1 when it ends at a baked point past <see cref="FromJoint"/>.</summary>
		public int ToJoint;
	}

	/// <summary>A capsule: the segment <see cref="A"/> to <see cref="B"/>, grown by <see cref="Radius"/>.</summary>
	/// <remarks>
	/// <see cref="Hitbox"/> names the definition it stands for, so the extra arm capsules a punch of unknown side adds
	/// (<see cref="HitPoseKey.ArmsAlternate"/>) still report the bone they belong to.
	/// </remarks>
	public struct HitboxCapsule
	{
		public Vector3 A;
		public Vector3 B;
		public float Radius;
		public int Hitbox;

		public HitboxCapsule(Vector3 a, Vector3 b, float radius, int hitbox)
		{
			A = a;
			B = b;
			Radius = radius;
			Hitbox = hitbox;
		}
	}

	/// <summary>
	/// What a humanoid body is showing on one tick, as the clips it blends: what the server records per tick so a shot can
	/// rebuild the character's bones at the moment the shooter saw it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Three whole-body clips and one arms clip.</b> <see cref="CharacterBody"/> blends up to seventeen inputs, but at most
	/// three carry real weight at once: two in a steady gait (walk and run), three through a crossfade such as running into
	/// a jump (the walk and the run fading, the rise coming in). The three heaviest are kept and renormalised; what a fourth
	/// would add is the last few percent of a crossfade. The arms layer solos one clip.
	/// </para>
	/// <para>
	/// Times are normalised (0 to 1 over the clip's length), so the key is independent of the bake's sample rate. A key whose
	/// <see cref="Base0"/> is <see cref="HitPoseClip.None"/> names a pose the tracks do not cover (swimming, climbing,
	/// sitting, riding, dead: the body is lifted, tilted or seated by more than its clips) and the whole-body collider
	/// decides instead.
	/// </para>
	/// </remarks>
	public struct HitPoseKey
	{
		/// <summary>The heaviest whole-body clip, or None when the pose is not covered.</summary>
		public HitPoseClip Base0;
		/// <summary>Normalised time of <see cref="Base0"/>.</summary>
		public float Time0;
		/// <summary>The second whole-body clip, or None.</summary>
		public HitPoseClip Base1;
		/// <summary>Normalised time of <see cref="Base1"/>.</summary>
		public float Time1;
		/// <summary>The weight of <see cref="Base1"/>; <see cref="Base0"/> has what the other two leave.</summary>
		public float Weight1;
		/// <summary>The third whole-body clip, or None.</summary>
		public HitPoseClip Base2;
		/// <summary>Normalised time of <see cref="Base2"/>.</summary>
		public float Time2;
		/// <summary>The weight of <see cref="Base2"/>.</summary>
		public float Weight2;
		/// <summary>The arms layer's clip, or None.</summary>
		public HitPoseClip Arms;
		/// <summary>Normalised time of <see cref="Arms"/>.</summary>
		public float ArmsTime;
		/// <summary>How much the arms layer overrides the arms, 0 to 1.</summary>
		public float ArmsWeight;
		/// <summary>
		/// The other punch, when which hand an observer swings is not known: each observer alternates its own, from the first
		/// punch it saw. Both arms poses are tested, and either counts.
		/// </summary>
		public HitPoseClip ArmsAlternate;

		/// <summary>True when the key names a pose the tracks cover.</summary>
		public bool IsKnown => Base0 != HitPoseClip.None;

		/// <summary>A key naming nothing: the whole body decides.</summary>
		public static HitPoseKey Unknown => default;
	}

	/// <summary>A per-bone hit: which hitbox, how far along the shape's path, where and facing which way.</summary>
	public struct HitboxHit
	{
		/// <summary>Index into the track set's <see cref="HitboxTrackSet.Hitboxes"/>.</summary>
		public int Hitbox;
		/// <summary>The bone the hitbox starts at.</summary>
		public HumanBodyBones Bone;
		/// <summary>Distance along the ray or sweep.</summary>
		public float Distance;
		/// <summary>World point of impact on the (grown) capsule.</summary>
		public Vector3 Point;
		/// <summary>Outward normal at <see cref="Point"/>.</summary>
		public Vector3 Normal;
	}
}
