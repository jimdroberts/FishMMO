using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Marks a modelled animal's prefab root (the GameObject with its <see cref="Animator"/>) and names the clips it is animated
	/// with and where its feet stand. <see cref="WildlifeBody"/> makes one under the character's mesh root and plays it through a
	/// <see cref="WildlifeFigure"/>. A species without a model is drawn as its procedural body.
	/// </summary>
	/// <remarks>
	/// The model stands with its feet on its origin's plane, facing +Z, with a Generic avatar and no controller. Its clips keep
	/// the root still: the server moves the animal. All of them loop but <see cref="Attack"/>, which ends where it began, and
	/// <see cref="Death"/>, whose last pose is the carcass.
	/// </remarks>
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Animator))]
	public sealed class WildlifeModel : MonoBehaviour
	{
		[Header("Standing")]
		public AnimationClip Idle;
		[Tooltip("Feeding, with its head down; played by turns with the idle while it is left in peace. Empty for none.")]
		public AnimationClip Forage;

		[Header("Moving")]
		public AnimationClip Walk;
		public AnimationClip Trot;
		public AnimationClip Gallop;

		[Tooltip("The ground speed the walk's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float WalkSpeed = 1.2f;

		[Tooltip("The ground speed the trot's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float TrotSpeed = 3.2f;

		[Tooltip("The ground speed the gallop's planted feet travel at, metres per second.")]
		[Min(0.1f)]
		public float GallopSpeed = 7f;

		[Header("Fighting")]
		public AnimationClip Attack;
		public AnimationClip Death;
		[Tooltip("The first bone of the neck: an attack made on the move is played from here up, over the legs' own gait.")]
		public Transform Neck;

		[Header("Feet")]
		[Tooltip("How far ahead of the model's origin the forefeet stand, metres: with the hind feet, what it leans to a slope by.")]
		public float ForeFeet = 0.4f;
		[Tooltip("How far ahead of the model's origin the hind feet stand, metres.")]
		public float HindFeet = -0.4f;

		/// <summary>The clip played for <paramref name="pose"/>, or null when the model has none.</summary>
		public AnimationClip ClipFor(WildlifePose pose)
		{
			switch (pose)
			{
				case WildlifePose.Idle: return Idle;
				case WildlifePose.Forage: return Forage;
				case WildlifePose.Walk: return Walk;
				case WildlifePose.Trot: return Trot;
				case WildlifePose.Gallop: return Gallop;
				case WildlifePose.Attack: return Attack;
				case WildlifePose.Death: return Death;
				default: return null;
			}
		}
	}

	/// <summary>What a modelled animal is doing: one clip each (<see cref="WildlifeModel.ClipFor"/>).</summary>
	public enum WildlifePose
	{
		Idle,
		Forage,
		Walk,
		Trot,
		Gallop,
		Attack,
		Death,
	}
}
