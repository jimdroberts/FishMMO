using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// How much room a character's chosen body takes (<see cref="CharacterFeatures"/>), beside its race's body as it is
	/// modelled: what its movement capsule and its hitboxes are sized by, on the server and on every client alike.
	/// </summary>
	/// <remarks>
	/// A small or thin character is harder to hit and a big one easier, by as much as they look it. The movement capsule
	/// follows the height exactly but the width only a little (<see cref="Narrowest"/>, <see cref="Widest"/>): what a
	/// character fits through must not depend on how heavy it is. Reach, speed and jump are the same for everybody.
	/// </remarks>
	public readonly struct CharacterBuild
	{
		/// <summary>The movement capsule's least and greatest radius, beside the usual one of the race.</summary>
		public const float Narrowest = 0.9f, Widest = 1.1f;

		/// <summary>How tall the character is, beside the shared body as it is modelled (<see cref="RaceTemplate.Stature"/>).</summary>
		public readonly float Height;

		/// <summary>How wide its movement capsule is, beside the shared body's.</summary>
		public readonly float Width;

		// From none to all of each, 0 to 1.
		private readonly float thin, heavy, muscle;

		public CharacterBuild(in CharacterFeatures features, RaceTemplate race)
		{
			const float most = CharacterFeatures.Most;
			float weight = features[CharacterFeature.Weight] / most;
			thin = Mathf.Max(0f, -weight);
			heavy = Mathf.Max(0f, weight);
			muscle = Mathf.Max(0, features[CharacterFeature.Muscle]) / most;
			Height = race != null ? race.Stature(features[CharacterFeature.Height]) : 1f;
			float usual = race != null ? race.Stature(0) : 1f;
			Width = usual * Mathf.Clamp(Height / usual * (1f - 0.08f * thin + 0.08f * heavy + 0.04f * muscle), Narrowest, Widest);
		}

		/// <summary>
		/// How thick the body is round a hitbox that starts at <paramref name="bone"/>, beside the race's own at the same
		/// height. Measured on the human models' shapes, both sexes together; the head, hands and feet do not change.
		/// </summary>
		public float Girth(HumanBodyBones bone)
		{
			switch (bone)
			{
				case HumanBodyBones.Hips:
					return Girth(-0.12f, 0.31f, 0f);
				case HumanBodyBones.Spine:
					return Girth(-0.06f, 0.25f, 0.05f);
				case HumanBodyBones.LeftUpperArm:
				case HumanBodyBones.RightUpperArm:
					return Girth(-0.20f, 0.29f, 0.31f);
				case HumanBodyBones.LeftLowerArm:
				case HumanBodyBones.RightLowerArm:
					return Girth(-0.20f, 0.23f, 0.22f);
				case HumanBodyBones.LeftUpperLeg:
				case HumanBodyBones.RightUpperLeg:
					return Girth(-0.20f, 0.26f, 0.15f);
				case HumanBodyBones.LeftLowerLeg:
				case HumanBodyBones.RightLowerLeg:
					return Girth(-0.12f, 0.13f, 0.08f);
				default:
					return 1f;
			}
		}

		// The shapes add up on the model, so they do here.
		private float Girth(float whenThin, float whenHeavy, float whenMuscular) =>
			1f + thin * whenThin + heavy * whenHeavy + muscle * whenMuscular;

		/// <summary>Writes the <see cref="Girth(HumanBodyBones)"/> of each of <paramref name="set"/>'s hitboxes.</summary>
		public void Girths(HitboxTrackSet set, float[] into)
		{
			for (int i = 0; i < set.Hitboxes.Length; i++)
			{
				into[i] = Girth(set.Hitboxes[i].From);
			}
		}
	}
}
