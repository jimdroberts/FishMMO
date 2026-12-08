using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>One clip slot's baked track: every joint's local pose, sampled through the clip.</summary>
	[Serializable]
	public sealed class HitboxClipTrack
	{
		/// <summary>The slot this track was baked for.</summary>
		public HitPoseClip Clip;

		/// <summary>True when the set has its own clip for the slot; false when the body stands another in for it.</summary>
		public bool Own;

		/// <summary>The clip's length, seconds.</summary>
		public float Length;

		/// <summary>Whether the clip loops (a normalised time past one wraps rather than holds).</summary>
		public bool Loop;

		/// <summary>Samples, evenly spaced from the clip's start to its end inclusive.</summary>
		public int Frames;

		/// <summary>
		/// Per frame: every joint's position and rotation relative to its parent joint (seven floats each; the root's in the
		/// model's space), then every hitbox's end point in its start joint's space (three floats each; unused for a hitbox
		/// that ends at a joint). See <see cref="HitboxTrackSet.Stride"/>.
		/// </summary>
		public float[] Data;
	}

	/// <summary>
	/// A humanoid model's hitbox skeleton, baked through every clip its body can play: what lets the server, which has no
	/// skeleton and plays no animation, rebuild where each bone was on any tick from a <see cref="HitPoseKey"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Baked, not evaluated.</b> A dedicated scene server never builds a <see cref="CharacterBody"/> and its builds
	/// carry no animation to build one from. The bake (<c>HitboxTrackBaker</c>, an editor tool and a build step) poses the
	/// model through each clip in the editor, exactly as the body's graph poses it, and keeps only the joints the hitboxes
	/// hang from.
	/// </para>
	/// <para>
	/// <b>Joints, not capsule ends.</b> Each frame keeps the joints' local rotations and offsets, and the capsules are
	/// rebuilt by walking the chain (<see cref="HitboxPoseEvaluator"/>). Blending poses the way the body's graph does needs
	/// that: the graph blends rotations, so a hand crossfading from a run's swing into a jump's raised arms travels an arc.
	/// Blending the capsule ends in straight lines cut across it, a forearm 32 cm off at take-off.
	/// </para>
	/// <para>
	/// <b>No speed or direction grid.</b> The body has no directional blend: it turns the whole model to face its heading
	/// and its speed only reweights idle, walk and run and quickens the run. Both are applied at query time (the root's
	/// recorded rotation, the key's weights and times), so one track per clip covers every speed and heading.
	/// </para>
	/// <para>
	/// <b>Size.</b> Twenty-two joints and thirteen end points are 193 floats (772 bytes) a frame at 30 frames a second of
	/// clip: under a megabyte for a model's 22 slots, held once per model and shared by every character wearing it. Reading
	/// it allocates nothing.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New Hitbox Tracks", menuName = "FishMMO/Character/Hitbox Tracks", order = 2)]
	public class HitboxTrackSet : CachedScriptableObject<HitboxTrackSet>, ICachedObject
	{
		/// <summary>The format the bake writes; a set of another version is ignored rather than misread.</summary>
		public const int CurrentFormat = 2;

		/// <summary>The most hitboxes a set may define (the evaluator's scratch is sized to it, once).</summary>
		public const int MaxHitboxes = 24;

		/// <summary>The most joints a set may keep.</summary>
		public const int MaxJoints = 32;

		/// <summary>Floats per joint per frame: position, then rotation.</summary>
		public const int JointFloats = 7;

		/// <summary>Floats per hitbox end point per frame.</summary>
		public const int EndFloats = 3;

		[Tooltip("The bake format. Written by the bake.")]
		public int Format = CurrentFormat;

		[Tooltip("The model this set was baked from: its Humanoid avatar's name. Characters find their set by it.")]
		public string ModelKey;

		[Tooltip("The set characters whose model is not known use (the races' placeholder model).")]
		public bool DefaultHumanoid;

		[Tooltip("Samples per second the clips were baked at.")]
		public float SampleRate = 30f;

		[Tooltip("The model's standing height at bake, metres.")]
		public float RestHeight = 1.8f;

		[Tooltip("The walk clip's own ground speed on this model, m/s (CharacterBody's walk speed).")]
		public float WalkSpeed = 1.5f;

		[Tooltip("The run clip's own ground speed on this model, m/s.")]
		public float RunSpeed = 4f;

		[Tooltip("The crouched walk's own ground speed on this model, m/s.")]
		public float CrouchWalkSpeed = 1.2f;

		[Tooltip("The joints the hitboxes hang from and their ancestors, parents first.")]
		public HitboxJoint[] Joints = Array.Empty<HitboxJoint>();

		[Tooltip("The hitboxes.")]
		public HitboxDefinition[] Hitboxes = Array.Empty<HitboxDefinition>();

		[Tooltip("One track per clip slot the body can show.")]
		public HitboxClipTrack[] Clips = Array.Empty<HitboxClipTrack>();

		/// <summary>Track index per <see cref="HitPoseClip"/>, -1 for none; built as the set is registered, or on first use.</summary>
		[NonSerialized]
		private int[] trackOf;

		/// <summary>The hitbox indices that are arms, built with <see cref="trackOf"/>.</summary>
		[NonSerialized]
		private int[] armHitboxes;

		/// <summary>Floats per frame: seven per joint, then three per hitbox.</summary>
		public int Stride => Joints.Length * JointFloats + Hitboxes.Length * EndFloats;

		/// <summary>True when the set can be read: the current format, joints and hitboxes within what the evaluator holds.</summary>
		public bool IsUsable => Format == CurrentFormat && Joints != null && Joints.Length > 0 && Joints.Length <= MaxJoints &&
			Hitboxes != null && Hitboxes.Length > 0 && Hitboxes.Length <= MaxHitboxes && Clips != null;

		/// <summary>The hitbox indices the arms layer moves (their start joint is an arm's).</summary>
		public int[] ArmHitboxes
		{
			get
			{
				EnsureIndex();
				return armHitboxes;
			}
		}

		/// <inheritdoc />
		public override void OnLoad(string typeName, string resourceName, int resourceID)
		{
			HitboxTrackLibrary.Register(this);
		}

		/// <inheritdoc />
		public override void OnUnload(string typeName, string resourceName, int resourceID)
		{
			HitboxTrackLibrary.Unregister(this);
		}

		/// <summary>Drops the lookup built from the arrays: call after writing <see cref="Clips"/> or <see cref="Hitboxes"/>.</summary>
		public void Invalidate()
		{
			trackOf = null;
			armHitboxes = null;
		}

		/// <summary>
		/// Builds the lookup over <see cref="Clips"/> and <see cref="Hitboxes"/> when it is not built: called as the set loads
		/// (<see cref="HitboxTrackLibrary.Register"/>), so nothing fills it in the middle of work shared among threads.
		/// </summary>
		internal void EnsureIndex()
		{
			if (trackOf != null)
			{
				return;
			}
			int[] index = new int[(int)HitPoseClip.Count];
			for (int i = 0; i < index.Length; i++)
			{
				index[i] = -1;
			}
			if (Clips != null)
			{
				for (int i = 0; i < Clips.Length; i++)
				{
					HitboxClipTrack track = Clips[i];
					if (track != null && track.Clip > HitPoseClip.None && track.Clip < HitPoseClip.Count && track.Frames >= 1 &&
						track.Data != null && track.Data.Length >= track.Frames * Stride)
					{
						index[(int)track.Clip] = i;
					}
				}
			}
			int arms = 0;
			for (int i = 0; i < Hitboxes.Length; i++)
			{
				if (IsArmHitbox(i))
				{
					arms++;
				}
			}
			int[] armList = new int[arms];
			arms = 0;
			for (int i = 0; i < Hitboxes.Length; i++)
			{
				if (IsArmHitbox(i))
				{
					armList[arms++] = i;
				}
			}
			armHitboxes = armList;
			trackOf = index;
		}

		private bool IsArmHitbox(int i)
		{
			int joint = Hitboxes[i].FromJoint;
			return joint >= 0 && joint < Joints.Length && Joints[joint].Arm;
		}

		/// <summary>The track baked for <paramref name="clip"/>, or null.</summary>
		public HitboxClipTrack Track(HitPoseClip clip)
		{
			EnsureIndex();
			int i = clip > HitPoseClip.None && clip < HitPoseClip.Count ? trackOf[(int)clip] : -1;
			return i >= 0 ? Clips[i] : null;
		}

		/// <summary>True when a track for <paramref name="clip"/> exists and the set has its own clip for it.</summary>
		public bool HasOwn(HitPoseClip clip)
		{
			HitboxClipTrack track = Track(clip);
			return track != null && track.Own;
		}

		/// <summary>The clip's length in seconds (the body's floor of 0.05 s applied), or 0 without a track.</summary>
		public float LengthOf(HitPoseClip clip)
		{
			HitboxClipTrack track = Track(clip);
			return track != null ? Mathf.Max(0.05f, track.Length) : 0f;
		}

		/// <summary>
		/// Where a normalised time falls among a track's frames: the frame before, the one after, and how far between.
		/// </summary>
		/// <remarks>
		/// A looping clip wraps, so the last frame blends back into the first; anything else holds its ends, as the clip
		/// playable does past its length.
		/// </remarks>
		public static void FrameAt(HitboxClipTrack track, float normalisedTime, out int frame0, out int frame1, out float alpha)
		{
			int frames = track.Frames;
			if (frames <= 1)
			{
				frame0 = frame1 = 0;
				alpha = 0f;
				return;
			}
			float u = track.Loop ? Mathf.Repeat(normalisedTime, 1f) : Mathf.Clamp01(normalisedTime);
			float f = u * (frames - 1);
			frame0 = Mathf.Min(frames - 1, Mathf.FloorToInt(f));
			frame1 = Mathf.Min(frames - 1, frame0 + 1);
			alpha = f - frame0;
		}

		/// <summary>
		/// Writes every joint's local pose and every hitbox's end point at <paramref name="normalisedTime"/> through
		/// <paramref name="track"/>, interpolated between the frames either side. Allocates nothing.
		/// </summary>
		public void SampleLocals(HitboxClipTrack track, float normalisedTime, Vector3[] positions, Quaternion[] rotations, Vector3[] ends)
		{
			FrameAt(track, normalisedTime, out int f0, out int f1, out float alpha);
			int stride = Stride;
			float[] data = track.Data;
			int o0 = f0 * stride;
			int o1 = f1 * stride;
			for (int j = 0; j < Joints.Length; j++)
			{
				int k0 = o0 + j * JointFloats;
				int k1 = o1 + j * JointFloats;
				positions[j] = Lerp(data, k0, k1, alpha);
				Quaternion r0 = new Quaternion(data[k0 + 3], data[k0 + 4], data[k0 + 5], data[k0 + 6]);
				Quaternion r1 = new Quaternion(data[k1 + 3], data[k1 + 4], data[k1 + 5], data[k1 + 6]);
				rotations[j] = Quaternion.Slerp(r0, r1, alpha);
			}
			int e0 = o0 + Joints.Length * JointFloats;
			int e1 = o1 + Joints.Length * JointFloats;
			for (int h = 0; h < Hitboxes.Length; h++)
			{
				ends[h] = Lerp(data, e0 + h * EndFloats, e1 + h * EndFloats, alpha);
			}
		}

		private static Vector3 Lerp(float[] data, int k0, int k1, float alpha)
		{
			return new Vector3(
				data[k0] + (data[k1] - data[k0]) * alpha,
				data[k0 + 1] + (data[k1 + 1] - data[k0 + 1]) * alpha,
				data[k0 + 2] + (data[k1 + 2] - data[k0 + 2]) * alpha);
		}
	}
}
