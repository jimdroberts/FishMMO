using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Builds a character's hitbox capsules from a baked <see cref="HitboxTrackSet"/> and a <see cref="HitPoseKey"/>: the
	/// whole-body clips' joint poses blended, the arms clip laid over the arm joints, the chain walked from the hips, and
	/// the capsules read off the joints, in the model's space. Allocates nothing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Blending as the graph blends.</b> The body's graph blends humanoid muscles, which is to say joint rotations; so
	/// this blends each joint's local rotation (a weighted, sign-aligned quaternion sum, normalised) and its local offset,
	/// then walks the chain. A hand crossfading between two clips then sweeps the arc the body draws, rather than the chord
	/// a blend of positions cut across it.
	/// </para>
	/// <para>
	/// <b>The arms layer</b> is the body's avatar mask: an arms clip overrides the arm joints' local poses by the layer's
	/// weight and leaves every other joint to the whole-body clips, so the arms hang from wherever those put the chest.
	/// </para>
	/// </remarks>
	public static class HitboxPoseEvaluator
	{
		/// <summary>The most capsules one evaluation writes: every hitbox, plus the arms again for a punch of unknown side.</summary>
		public const int MaxCapsules = HitboxTrackSet.MaxHitboxes * 2;

		private const int J = HitboxTrackSet.MaxJoints;
		private const int H = HitboxTrackSet.MaxHitboxes;

		// One clip's sample.
		private static readonly Vector3[] samplePositions = new Vector3[J];
		private static readonly Quaternion[] sampleRotations = new Quaternion[J];
		private static readonly Vector3[] sampleEnds = new Vector3[H];

		// The whole-body blend.
		private static readonly Vector3[] positions = new Vector3[J];
		private static readonly Vector4[] rotationSums = new Vector4[J];
		private static readonly Quaternion[] rotations = new Quaternion[J];
		private static readonly Vector3[] ends = new Vector3[H];

		// With the arms laid over it, and walked into the model's space.
		private static readonly Vector3[] layeredPositions = new Vector3[J];
		private static readonly Quaternion[] layeredRotations = new Quaternion[J];
		private static readonly Vector3[] worldPositions = new Vector3[J];
		private static readonly Quaternion[] worldRotations = new Quaternion[J];

		private static readonly HitboxCapsule[] olderPose = new HitboxCapsule[MaxCapsules];

		/// <summary>
		/// Writes the capsules <paramref name="key"/> names into <paramref name="into"/> (at least <see cref="MaxCapsules"/>
		/// long), in model space.
		/// </summary>
		/// <returns>How many capsules were written; zero when the key or the set cannot answer (the whole body decides).</returns>
		public static int Evaluate(HitboxTrackSet set, in HitPoseKey key, HitboxCapsule[] into)
		{
			if (set == null || !set.IsUsable || !key.IsKnown || into == null || into.Length < MaxCapsules)
			{
				return 0;
			}
			HitboxClipTrack first = set.Track(key.Base0);
			if (first == null)
			{
				return 0;
			}
			HitboxClipTrack second = key.Base1 != HitPoseClip.None && key.Weight1 > 0f ? set.Track(key.Base1) : null;
			HitboxClipTrack third = key.Base2 != HitPoseClip.None && key.Weight2 > 0f ? set.Track(key.Base2) : null;
			float w1 = second != null ? key.Weight1 : 0f;
			float w2 = third != null ? key.Weight2 : 0f;
			float w0 = Mathf.Max(0f, 1f - w1 - w2);

			int joints = set.Joints.Length;
			int hitboxes = set.Hitboxes.Length;
			Accumulate(set, first, key.Time0, w0, true);
			if (second != null)
			{
				Accumulate(set, second, key.Time1, w1, false);
			}
			if (third != null)
			{
				Accumulate(set, third, key.Time2, w2, false);
			}
			for (int j = 0; j < joints; j++)
			{
				Vector4 q = rotationSums[j];
				float length = q.magnitude;
				rotations[j] = length > 1e-8f ? new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length) : Quaternion.identity;
			}

			HitboxClipTrack arms = key.Arms != HitPoseClip.None && key.ArmsWeight > 0f ? set.Track(key.Arms) : null;
			LayArms(set, arms, key.ArmsTime, key.ArmsWeight);
			Walk(set);
			int count = 0;
			for (int h = 0; h < hitboxes; h++)
			{
				into[count++] = Capsule(set, h);
			}

			HitboxClipTrack alternate = arms != null && key.ArmsAlternate != HitPoseClip.None ? set.Track(key.ArmsAlternate) : null;
			if (alternate != null)
			{
				// The other hand's punch, from the same body: appended, each still naming its own hitbox.
				LayArms(set, alternate, key.ArmsTime, key.ArmsWeight);
				Walk(set);
				int[] armHitboxes = set.ArmHitboxes;
				for (int i = 0; i < armHitboxes.Length; i++)
				{
					into[count++] = Capsule(set, armHitboxes[i]);
				}
			}
			return count;
		}

		/// <summary>
		/// The capsules between two recorded poses, <paramref name="alpha"/> of the way from <paramref name="older"/> to
		/// <paramref name="newer"/>: how a rewind that lands between two ticks gets the pose in between.
		/// </summary>
		/// <returns>How many capsules were written; zero when either pose is not covered.</returns>
		public static int EvaluateBetween(HitboxTrackSet set, in HitPoseKey older, in HitPoseKey newer, float alpha, HitboxCapsule[] into)
		{
			if (alpha >= 0.999f)
			{
				return Evaluate(set, newer, into);
			}
			int newCount = Evaluate(set, newer, into);
			if (newCount == 0)
			{
				return 0;
			}
			int oldCount = Evaluate(set, older, olderPose);
			if (oldCount == 0)
			{
				return 0;
			}
			if (oldCount != newCount)
			{
				// One of the two carries a second arms pose and the other does not: take the nearer whole.
				if (alpha >= 0.5f)
				{
					return newCount;
				}
				for (int i = 0; i < oldCount; i++)
				{
					into[i] = olderPose[i];
				}
				return oldCount;
			}
			for (int i = 0; i < newCount; i++)
			{
				HitboxCapsule o = olderPose[i];
				HitboxCapsule c = into[i];
				into[i] = new HitboxCapsule(Vector3.Lerp(o.A, c.A, alpha), Vector3.Lerp(o.B, c.B, alpha),
					Mathf.Lerp(o.Radius, c.Radius, alpha), c.Hitbox);
			}
			return newCount;
		}

		/// <summary>Moves <paramref name="count"/> model-space capsules into the world through <paramref name="modelToWorld"/>.</summary>
		/// <param name="radiusScale">The model's uniform scale in the world, which the radii take.</param>
		public static void ToWorld(HitboxCapsule[] capsules, int count, in Matrix4x4 modelToWorld, float radiusScale)
		{
			for (int i = 0; i < count; i++)
			{
				HitboxCapsule c = capsules[i];
				capsules[i] = new HitboxCapsule(modelToWorld.MultiplyPoint3x4(c.A), modelToWorld.MultiplyPoint3x4(c.B),
					c.Radius * radiusScale, c.Hitbox);
			}
		}

		/// <summary>Adds one clip's joint poses and end points, weighted, to the blend (the first starts it).</summary>
		private static void Accumulate(HitboxTrackSet set, HitboxClipTrack track, float time, float weight, bool start)
		{
			set.SampleLocals(track, time, samplePositions, sampleRotations, sampleEnds);
			int joints = set.Joints.Length;
			for (int j = 0; j < joints; j++)
			{
				Quaternion q = sampleRotations[j];
				Vector4 v = new Vector4(q.x, q.y, q.z, q.w);
				if (start)
				{
					positions[j] = samplePositions[j] * weight;
					rotationSums[j] = v * weight;
					// The first clip's rotation is the hemisphere the others are summed in, even at a vanishing weight.
					rotations[j] = q;
				}
				else
				{
					Quaternion reference = rotations[j];
					float dot = reference.x * q.x + reference.y * q.y + reference.z * q.z + reference.w * q.w;
					positions[j] += samplePositions[j] * weight;
					rotationSums[j] += (dot < 0f ? -v : v) * weight;
				}
			}
			int hitboxes = set.Hitboxes.Length;
			for (int h = 0; h < hitboxes; h++)
			{
				ends[h] = start ? sampleEnds[h] * weight : ends[h] + sampleEnds[h] * weight;
			}
		}

		/// <summary>The blended joints, with the arm joints eased toward <paramref name="arms"/>'s pose (none: unchanged).</summary>
		private static void LayArms(HitboxTrackSet set, HitboxClipTrack arms, float time, float weight)
		{
			int joints = set.Joints.Length;
			for (int j = 0; j < joints; j++)
			{
				layeredPositions[j] = positions[j];
				layeredRotations[j] = rotations[j];
			}
			if (arms == null || weight <= 0f)
			{
				return;
			}
			set.SampleLocals(arms, time, samplePositions, sampleRotations, sampleEnds);
			for (int j = 0; j < joints; j++)
			{
				if (set.Joints[j].Arm)
				{
					layeredPositions[j] = Vector3.Lerp(positions[j], samplePositions[j], weight);
					layeredRotations[j] = Quaternion.Slerp(rotations[j], sampleRotations[j], weight);
				}
			}
		}

		/// <summary>Walks the chain from the root: every joint's pose in the model's space.</summary>
		private static void Walk(HitboxTrackSet set)
		{
			int joints = set.Joints.Length;
			for (int j = 0; j < joints; j++)
			{
				int parent = set.Joints[j].Parent;
				if (parent < 0 || parent >= j)
				{
					worldPositions[j] = layeredPositions[j];
					worldRotations[j] = layeredRotations[j];
					continue;
				}
				Quaternion parentRotation = worldRotations[parent];
				worldPositions[j] = worldPositions[parent] + parentRotation * layeredPositions[j];
				worldRotations[j] = parentRotation * layeredRotations[j];
			}
		}

		private static HitboxCapsule Capsule(HitboxTrackSet set, int h)
		{
			HitboxDefinition definition = set.Hitboxes[h];
			Vector3 a = worldPositions[definition.FromJoint];
			Vector3 b = definition.ToJoint >= 0
				? worldPositions[definition.ToJoint]
				: a + worldRotations[definition.FromJoint] * ends[h];
			return new HitboxCapsule(a, b, definition.Radius, h);
		}
	}
}
