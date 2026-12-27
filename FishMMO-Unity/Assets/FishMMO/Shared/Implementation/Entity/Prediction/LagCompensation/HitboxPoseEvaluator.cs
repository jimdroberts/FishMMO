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

		/// <summary>
		/// The work of one evaluation, one per thread: a hit in one scene copy may be worked out beside another copy's.
		/// </summary>
		private sealed class Scratch
		{
			// One clip's sample.
			public readonly Vector3[] SamplePositions = new Vector3[J];
			public readonly Quaternion[] SampleRotations = new Quaternion[J];
			public readonly Vector3[] SampleEnds = new Vector3[H];

			// The whole-body blend.
			public readonly Vector3[] Positions = new Vector3[J];
			public readonly Vector4[] RotationSums = new Vector4[J];
			public readonly Quaternion[] Rotations = new Quaternion[J];
			public readonly Vector3[] Ends = new Vector3[H];

			// With the arms laid over it, and walked into the model's space.
			public readonly Vector3[] LayeredPositions = new Vector3[J];
			public readonly Quaternion[] LayeredRotations = new Quaternion[J];
			public readonly Vector3[] WorldPositions = new Vector3[J];
			public readonly Quaternion[] WorldRotations = new Quaternion[J];

			public readonly HitboxCapsule[] OlderPose = new HitboxCapsule[MaxCapsules];
		}

		/// <summary>
		/// Writes the capsules <paramref name="key"/> names into <paramref name="into"/> (at least <see cref="MaxCapsules"/>
		/// long), in model space.
		/// </summary>
		/// <returns>How many capsules were written; zero when the key or the set cannot answer (the whole body decides).</returns>
		public static int Evaluate(HitboxTrackSet set, in HitPoseKey key, HitboxCapsule[] into)
			=> Evaluate(CopyScratch<Scratch>.Value, set, key, into);

		private static int Evaluate(Scratch work, HitboxTrackSet set, in HitPoseKey key, HitboxCapsule[] into)
		{
			Vector4[] rotationSums = work.RotationSums;
			Quaternion[] rotations = work.Rotations;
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
			Accumulate(work, set, first, key.Time0, w0, true);
			if (second != null)
			{
				Accumulate(work, set, second, key.Time1, w1, false);
			}
			if (third != null)
			{
				Accumulate(work, set, third, key.Time2, w2, false);
			}
			for (int j = 0; j < joints; j++)
			{
				Vector4 q = rotationSums[j];
				float length = q.magnitude;
				rotations[j] = length > 1e-8f ? new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length) : Quaternion.identity;
			}

			HitboxClipTrack arms = key.Arms != HitPoseClip.None && key.ArmsWeight > 0f ? set.Track(key.Arms) : null;
			LayArms(work, set, arms, key.ArmsTime, key.ArmsWeight);
			Walk(work, set);
			int count = 0;
			for (int h = 0; h < hitboxes; h++)
			{
				into[count++] = Capsule(work, set, h);
			}

			HitboxClipTrack alternate = arms != null && key.ArmsAlternate != HitPoseClip.None ? set.Track(key.ArmsAlternate) : null;
			if (alternate != null)
			{
				// The other hand's punch, from the same body: appended, each still naming its own hitbox.
				LayArms(work, set, alternate, key.ArmsTime, key.ArmsWeight);
				Walk(work, set);
				int[] armHitboxes = set.ArmHitboxes;
				for (int i = 0; i < armHitboxes.Length; i++)
				{
					into[count++] = Capsule(work, set, armHitboxes[i]);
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
			Scratch work = CopyScratch<Scratch>.Value;
			if (alpha >= 0.999f)
			{
				return Evaluate(work, set, newer, into);
			}
			int newCount = Evaluate(work, set, newer, into);
			if (newCount == 0)
			{
				return 0;
			}
			HitboxCapsule[] olderPose = work.OlderPose;
			int oldCount = Evaluate(work, set, older, olderPose);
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
		/// <param name="girths">How thick each hitbox is beside the baked one (<see cref="CharacterBuild.Girths"/>), or null for as baked.</param>
		public static void ToWorld(HitboxCapsule[] capsules, int count, in Matrix4x4 modelToWorld, float radiusScale, float[] girths = null)
		{
			for (int i = 0; i < count; i++)
			{
				HitboxCapsule c = capsules[i];
				capsules[i] = new HitboxCapsule(modelToWorld.MultiplyPoint3x4(c.A), modelToWorld.MultiplyPoint3x4(c.B),
					c.Radius * (girths != null ? radiusScale * girths[c.Hitbox] : radiusScale), c.Hitbox);
			}
		}

		/// <summary>Adds one clip's joint poses and end points, weighted, to the blend (the first starts it).</summary>
		private static void Accumulate(Scratch work, HitboxTrackSet set, HitboxClipTrack track, float time, float weight, bool start)
		{
			Vector3[] samplePositions = work.SamplePositions;
			Quaternion[] sampleRotations = work.SampleRotations;
			Vector3[] sampleEnds = work.SampleEnds;
			Vector3[] positions = work.Positions;
			Vector4[] rotationSums = work.RotationSums;
			Quaternion[] rotations = work.Rotations;
			Vector3[] ends = work.Ends;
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
		private static void LayArms(Scratch work, HitboxTrackSet set, HitboxClipTrack arms, float time, float weight)
		{
			Vector3[] samplePositions = work.SamplePositions;
			Quaternion[] sampleRotations = work.SampleRotations;
			Vector3[] positions = work.Positions;
			Quaternion[] rotations = work.Rotations;
			Vector3[] layeredPositions = work.LayeredPositions;
			Quaternion[] layeredRotations = work.LayeredRotations;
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
			set.SampleLocals(arms, time, samplePositions, sampleRotations, work.SampleEnds);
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
		private static void Walk(Scratch work, HitboxTrackSet set)
		{
			Vector3[] layeredPositions = work.LayeredPositions;
			Quaternion[] layeredRotations = work.LayeredRotations;
			Vector3[] worldPositions = work.WorldPositions;
			Quaternion[] worldRotations = work.WorldRotations;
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

		private static HitboxCapsule Capsule(Scratch work, HitboxTrackSet set, int h)
		{
			HitboxDefinition definition = set.Hitboxes[h];
			Vector3 a = work.WorldPositions[definition.FromJoint];
			Vector3 b = definition.ToJoint >= 0
				? work.WorldPositions[definition.ToJoint]
				: a + work.WorldRotations[definition.FromJoint] * work.Ends[h];
			return new HitboxCapsule(a, b, definition.Radius, h);
		}
	}
}
