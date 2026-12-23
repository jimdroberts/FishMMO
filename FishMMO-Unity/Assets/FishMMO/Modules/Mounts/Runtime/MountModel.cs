using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Marks a modelled mount's prefab root (the GameObject with its <see cref="Animator"/>) and names the clips it is animated
	/// with, where its rider sits and where its feet stand. <see cref="MountController"/> makes one under the rider and plays it
	/// through a <see cref="MountFigure"/>. A mount without a model is drawn as its procedural body instead.
	/// </summary>
	/// <remarks>
	/// The model stands with its feet on its origin's plane, facing +Z, with a Generic avatar and no controller. Every clip loops
	/// and keeps the root still: the rider moves the mount.
	/// </remarks>
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Animator))]
	public sealed class MountModel : MonoBehaviour
	{
		[Tooltip("The bone the rider's hips sit on.")]
		public Transform Saddle;

		[Header("On the ground")]
		public AnimationClip Idle;
		public AnimationClip Walk;
		public AnimationClip Trot;
		public AnimationClip Gallop;

		[Tooltip("The ground speed the walk's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float WalkSpeed = 2.1f;

		[Tooltip("The ground speed the trot's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float TrotSpeed = 5.6f;

		[Tooltip("The ground speed the gallop's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float GallopSpeed = 8.4f;

		[Tooltip("How far ahead of the model's origin the forefeet stand, metres: with the hind feet, what it leans to a slope by.")]
		public float ForeFeet = 2.6f;

		[Tooltip("How far ahead of the model's origin the hind feet stand, metres.")]
		public float HindFeet = 0.5f;

		[Header("In the air")]
		[Tooltip("Level flight, beating.")]
		public AnimationClip Fly;
		[Tooltip("Standing in the air, or climbing steeply.")]
		public AnimationClip Hover;
		[Tooltip("Wings held out: sinking, and between spells of beating in level flight.")]
		public AnimationClip Glide;

		/// <summary>The clip played for <paramref name="gait"/>, or null when the model has none.</summary>
		public AnimationClip ClipFor(MountGait gait)
		{
			switch (gait)
			{
				case MountGait.Idle: return Idle;
				case MountGait.Walk: return Walk;
				case MountGait.Trot: return Trot;
				case MountGait.Gallop: return Gallop;
				case MountGait.Fly: return Fly;
				case MountGait.Hover: return Hover;
				case MountGait.Glide: return Glide;
				default: return null;
			}
		}
	}

	/// <summary>What a modelled mount is doing: one clip each (<see cref="MountModel.ClipFor"/>).</summary>
	public enum MountGait
	{
		Idle,
		Walk,
		Trot,
		Gallop,
		Fly,
		Hover,
		Glide,
	}
}
