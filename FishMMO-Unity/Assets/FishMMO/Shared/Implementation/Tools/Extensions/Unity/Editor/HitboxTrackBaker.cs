#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FishMMO.Shared
{
	/// <summary>
	/// Bakes every humanoid model's per-bone hitboxes through every clip its body can play, into a
	/// <see cref="HitboxTrackSet"/> the scene server reads without a skeleton.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Posed as the body poses it.</b> Each clip slot is resolved by the body's own rule
	/// (<see cref="CharacterBody.ResolveInputClip"/>, stand-ins included) and played through a PlayableGraph on the model's
	/// Animator, the path <see cref="CharacterBody"/> plays it by, so the retargeting, the foot IK and the avatar are the
	/// same ones a client shows. Every frame keeps each hitbox's two axis ends and the arms anchor, in the model's space.
	/// </para>
	/// <para>
	/// <b>Which models.</b> Every prefab with a <see cref="CharacterModel"/> under <see cref="ModelSearchRoots"/> or named by
	/// a race; the one a race wears as its placeholder model is flagged the default humanoid (the set a player's server-side
	/// character uses, its model being a client-side load).
	/// </para>
	/// <para>
	/// Run from the dashboard, on every build (<see cref="HitboxTrackBuildStep"/>), or headless:
	/// <c>-executeMethod FishMMO.Shared.HitboxTrackBaker.BakeAllBatch</c>. Sets are written to <see cref="OutputFolder"/>
	/// and registered in the shared static Addressables group, which the scene server and the client both load at boot.
	/// </para>
	/// </remarks>
	public static class HitboxTrackBaker
	{
		/// <summary>Where the baked sets are written.</summary>
		public const string OutputFolder = "Assets/FishMMO/Templates/Entity/Hitboxes";

		/// <summary>Samples per second of clip.</summary>
		public const float SampleRate = 30f;

		/// <summary>
		/// Where character model prefabs live (<c>HumanoidModelBuilder</c> makes them there). Searched instead of every
		/// prefab in the project, which a build would pay for on every run; the races' own model references are added to it.
		/// </summary>
		public static readonly string[] ModelSearchRoots = { "Assets/Prefabs/Client/Models" };

		/// <summary>The group and label the sets are registered under (loaded at boot by the server and the client).</summary>
		public const string Group = Constants.SharedStaticLabel;

		/// <summary>One hitbox's recipe: bones, and its radius and reach as shares of the model's standing height.</summary>
		private readonly struct Recipe
		{
			public readonly string Name;
			public readonly HumanBodyBones From, To, Back;
			public readonly float Extension, Radius;
			public readonly bool Arm;

			public Recipe(string name, HumanBodyBones from, HumanBodyBones to, float radius, bool arm = false,
				HumanBodyBones back = HumanBodyBones.LastBone, float extension = 0f)
			{
				Name = name;
				From = from;
				To = to;
				Back = back;
				Radius = radius;
				Extension = extension;
				Arm = arm;
			}
		}

		/// <summary>
		/// The humanoid hitboxes, radii as shares of standing height (about the humanoid's flesh round each bone): a head,
		/// the chest and the pelvis, both arms in two pieces, both legs in two and the feet. Thirteen in all.
		/// </summary>
		private static readonly Recipe[] Recipes =
		{
			new Recipe("Head", HumanBodyBones.Head, HumanBodyBones.LastBone, 0.06f, back: HumanBodyBones.Neck, extension: 0.11f),
			new Recipe("Chest", HumanBodyBones.Spine, HumanBodyBones.Neck, 0.085f),
			new Recipe("Pelvis", HumanBodyBones.Hips, HumanBodyBones.Spine, 0.08f),
			new Recipe("Left upper arm", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.03f, true),
			new Recipe("Left forearm", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.025f, true),
			new Recipe("Right upper arm", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.03f, true),
			new Recipe("Right forearm", HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.025f, true),
			new Recipe("Left thigh", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.045f),
			new Recipe("Left shin", HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.035f),
			new Recipe("Left foot", HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, 0.025f),
			new Recipe("Right thigh", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.045f),
			new Recipe("Right shin", HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.035f),
			new Recipe("Right foot", HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 0.025f),
		};

		/// <summary>
		/// How thick the shared female body is round the bone a hitbox starts at, beside the male one the radii above are
		/// for. Measured on the two models, which stand equally tall.
		/// </summary>
		private static float FemaleGirth(HumanBodyBones from)
		{
			switch (from)
			{
				case HumanBodyBones.Head:
				case HumanBodyBones.LeftLowerLeg:
				case HumanBodyBones.RightLowerLeg:
					return 0.88f;
				case HumanBodyBones.Hips:
					return 0.87f;
				case HumanBodyBones.Spine:
					return 0.83f;
				case HumanBodyBones.LeftUpperArm:
				case HumanBodyBones.RightUpperArm:
					return 0.73f;
				case HumanBodyBones.LeftLowerArm:
				case HumanBodyBones.RightLowerArm:
					return 0.76f;
				case HumanBodyBones.LeftUpperLeg:
				case HumanBodyBones.RightUpperLeg:
					return 0.93f;
				case HumanBodyBones.LeftFoot:
				case HumanBodyBones.RightFoot:
					return 0.8f;
				default:
					return 1f;
			}
		}

		/// <summary>
		/// The bones a hitbox skeleton keeps, parents before children: the spine and head, each arm from its shoulder to its
		/// hand, each leg from its thigh to its toes. A bone a model does not map is left out and its children hang from the
		/// nearest one kept.
		/// </summary>
		private static readonly HumanBodyBones[] JointCandidates =
		{
			HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
			HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
			HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
			HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
			HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
		};

		/// <summary>The bones the body's arms layer poses: its avatar mask's arms (shoulder to hand).</summary>
		private static bool IsArmBone(HumanBodyBones bone)
		{
			switch (bone)
			{
				case HumanBodyBones.LeftShoulder:
				case HumanBodyBones.LeftUpperArm:
				case HumanBodyBones.LeftLowerArm:
				case HumanBodyBones.LeftHand:
				case HumanBodyBones.RightShoulder:
				case HumanBodyBones.RightUpperArm:
				case HumanBodyBones.RightLowerArm:
				case HumanBodyBones.RightHand:
					return true;
				default:
					return false;
			}
		}

		/// <summary>A model's hitboxes resolved to its bones: what the bake and the gate test both measure from.</summary>
		public sealed class Rig
		{
			/// <summary>The definitions written into the set.</summary>
			public HitboxDefinition[] Definitions;

			/// <summary>Per definition: its start bone, its end bone (or null), and the bone behind (for an extension).</summary>
			public Transform[] From, To, Back;

			/// <summary>The joints kept, parents first, as written into the set.</summary>
			public HitboxJoint[] Joints;

			/// <summary>Per joint, its bone.</summary>
			public Transform[] JointBones;

			/// <summary>The model's root, whose space everything is measured in.</summary>
			public Transform Model;

			/// <summary>The model's standing height, metres.</summary>
			public float RestHeight;

			/// <summary>Hitbox <paramref name="index"/>'s axis ends in the model's space as the bones stand now.</summary>
			public void Capsule(int index, out Vector3 a, out Vector3 b)
			{
				Vector3 from = From[index].position;
				Vector3 to;
				if (To[index] != null)
				{
					to = To[index].position;
				}
				else
				{
					Vector3 along = Back[index] != null ? from - Back[index].position : Model.up;
					to = from + (along.sqrMagnitude > 1e-8f ? along.normalized : Model.up) * Definitions[index].Extension;
				}
				a = Model.InverseTransformPoint(from);
				b = Model.InverseTransformPoint(to);
			}
		}

		/// <summary>Resolves the recipes on <paramref name="animator"/>'s bones; a recipe whose bones the avatar lacks is left out.</summary>
		public static Rig Resolve(Animator animator)
		{
			Transform model = animator.transform;
			float restHeight = CharacterBody.RestExtent(model, out float bottom, out float top) ? top - bottom : CharacterBody.CapsuleHeight;
			bool female = animator.avatar != null && animator.avatar.name == HitboxTrackLibrary.FemaleBody;
			var definitions = new List<HitboxDefinition>();
			var from = new List<Transform>();
			var to = new List<Transform>();
			var back = new List<Transform>();
			foreach (Recipe recipe in Recipes)
			{
				Transform start = HumanoidBones.Find(animator, model, recipe.From);
				Transform end = recipe.To != HumanBodyBones.LastBone ? HumanoidBones.Find(animator, model, recipe.To) : null;
				Transform behind = recipe.Back != HumanBodyBones.LastBone ? HumanoidBones.Find(animator, model, recipe.Back) : null;
				HumanBodyBones toBone = recipe.To;
				float extension = recipe.Extension;
				if (recipe.To == HumanBodyBones.Neck && end == null)
				{
					// The neck is optional in a humanoid: the chest then reaches the head.
					end = HumanoidBones.Find(animator, model, HumanBodyBones.Head);
					toBone = HumanBodyBones.Head;
				}
				if (start == null || (recipe.To != HumanBodyBones.LastBone && end == null))
				{
					continue;
				}
				if (recipe.To == HumanBodyBones.LastBone && behind == null)
				{
					behind = start.parent;
				}
				definitions.Add(new HitboxDefinition
				{
					Name = recipe.Name,
					From = recipe.From,
					To = end != null ? toBone : HumanBodyBones.LastBone,
					Back = recipe.Back,
					Extension = extension * restHeight,
					Radius = recipe.Radius * restHeight * (female ? FemaleGirth(recipe.From) : 1f),
					Arm = recipe.Arm,
				});
				from.Add(start);
				to.Add(end);
				back.Add(behind);
			}
			// The joints: every candidate the avatar maps, parents first, each parented to its nearest kept ancestor.
			var joints = new List<HitboxJoint>();
			var jointBones = new List<Transform>();
			foreach (HumanBodyBones bone in JointCandidates)
			{
				Transform found = HumanoidBones.Find(animator, model, bone);
				if (found == null)
				{
					continue;
				}
				int parent = -1;
				for (Transform up = found.parent; up != null && up != model && parent < 0; up = up.parent)
				{
					parent = jointBones.IndexOf(up);
				}
				joints.Add(new HitboxJoint { Bone = bone, Parent = parent, Arm = IsArmBone(bone) });
				jointBones.Add(found);
			}
			for (int i = 0; i < definitions.Count; i++)
			{
				HitboxDefinition definition = definitions[i];
				definition.FromJoint = jointBones.IndexOf(from[i]);
				definition.ToJoint = to[i] != null ? jointBones.IndexOf(to[i]) : -1;
				definitions[i] = definition;
			}
			return new Rig
			{
				Definitions = definitions.ToArray(),
				From = from.ToArray(),
				To = to.ToArray(),
				Back = back.ToArray(),
				Joints = joints.ToArray(),
				JointBones = jointBones.ToArray(),
				Model = model,
				RestHeight = restHeight,
			};
		}

		// ── Baking ──

		/// <summary>Bakes every <see cref="CharacterModel"/> prefab (<see cref="ModelSearchRoots"/>, and the races' models) and registers the sets.</summary>
		/// <param name="problems">Receives what could not be baked.</param>
		/// <returns>The number of sets written.</returns>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Bake Hitbox Tracks", Section = "Prediction Wiring", Order = 2, Tooltip = "Bakes every humanoid model's per-bone hitboxes through every clip its body plays (lag-compensated per-bone hits).")]
		public static int BakeAll()
		{
			return BakeAll(null);
		}

		/// <inheritdoc cref="BakeAll()"/>
		public static int BakeAll(List<string> problems)
		{
			string defaultModelGuid = DefaultModelGuid();
			var guids = new List<string>(AssetDatabase.FindAssets("t:Prefab", ModelSearchRoots));
			foreach (string raceModel in RaceModelGuids())
			{
				if (!guids.Contains(raceModel))
				{
					guids.Add(raceModel);
				}
			}
			int written = 0;
			foreach (string guid in guids)
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
				{
					continue;
				}
				GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
				if (prefab == null || prefab.GetComponent<CharacterModel>() == null)
				{
					continue;
				}
				// A race's look on a body moves as that body does and is found by its avatar: the body's own set serves it.
				GameObject body = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
				if (body != null && body.GetComponent<CharacterModel>() != null)
				{
					continue;
				}
				try
				{
					HitboxTrackSet baked = Bake(prefab, out string problem);
					if (baked == null)
					{
						problems?.Add($"{path}: {problem}");
						continue;
					}
					baked.DefaultHumanoid = guid == defaultModelGuid;
					foreach (HitboxClipTrack track in baked.Clips)
					{
						Debug.Log($"[Hitbox bake] {prefab.name} {track.Clip}: {track.Frames} frames over {track.Length:F2} s, capsule ends travel up to {Motion(baked, track) * 100f:F1} cm.");
					}
					Save(baked, prefab.name);
					written++;
				}
				catch (Exception ex)
				{
					problems?.Add($"{path}: {ex.Message}");
				}
			}
			AssetDatabase.SaveAssets();
			return written;
		}

		/// <summary>Batch entry: bakes everything, logs what it did, and exits non-zero on a problem.</summary>
		public static void BakeAllBatch()
		{
			var problems = new List<string>();
			int written = BakeAll(problems);
			foreach (string problem in problems)
			{
				Debug.LogError("[Hitbox bake] " + problem);
			}
			Debug.Log($"[Hitbox bake] wrote {written} set(s) to {OutputFolder}.");
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(problems.Count == 0 && written > 0 ? 0 : 1);
			}
		}

		/// <summary>
		/// Bakes one model prefab into a new, unsaved set (null, and why, when it cannot: no Humanoid avatar or no clips).
		/// </summary>
		public static HitboxTrackSet Bake(GameObject modelPrefab, out string problem)
		{
			problem = null;
			CharacterModel marker = modelPrefab != null ? modelPrefab.GetComponent<CharacterModel>() : null;
			if (marker == null || marker.Animations == null || marker.Animations.Idle == null)
			{
				problem = "no CharacterModel with an animation set (and an idle)";
				return null;
			}
			GameObject instance = UnityEngine.Object.Instantiate(modelPrefab);
			instance.hideFlags = HideFlags.HideAndDontSave;
			try
			{
				instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
				instance.transform.localScale = Vector3.one;
				Animator animator = instance.GetComponent<Animator>();
				if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
				{
					problem = "no valid Humanoid avatar";
					return null;
				}
				animator.applyRootMotion = false;
				animator.runtimeAnimatorController = null;
				/* Always animate. The model imports culling its bone updates while none of its renderers is seen, and in the
				 * editor with no camera on it (a build step, a batch run, a test) none ever is: the graph evaluated and the
				 * bones never moved, so every frame of every clip baked the rest pose. */
				animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
				Rig rig = Resolve(animator);
				if (rig.Definitions.Length == 0 || rig.Joints.Length == 0 || rig.Joints.Length > HitboxTrackSet.MaxJoints)
				{
					problem = "the avatar maps none of the hitbox bones";
					return null;
				}
				CharacterAnimationSet set = marker.Animations;
				HitboxTrackSet baked = ScriptableObject.CreateInstance<HitboxTrackSet>();
				baked.Format = HitboxTrackSet.CurrentFormat;
				baked.ModelKey = animator.avatar.name;
				baked.SampleRate = SampleRate;
				baked.RestHeight = rig.RestHeight;
				baked.Joints = rig.Joints;
				baked.Hitboxes = rig.Definitions;

				var tracks = new List<HitboxClipTrack>();
				for (int input = 0; input < CharacterBody.Inputs; input++)
				{
					AnimationClip clip = CharacterBody.ResolveInputClip(set, input, out bool own);
					tracks.Add(BakeClip(animator, rig, clip, CharacterBody.ClipOfInput(input), own));
				}
				for (int input = 0; input < CharacterBody.ArmInputs; input++)
				{
					AnimationClip clip = CharacterBody.ResolveArmsClip(set, input);
					if (clip != null)
					{
						tracks.Add(BakeClip(animator, rig, clip, CharacterBody.ClipOfArmsInput(input), true));
					}
				}
				baked.Clips = tracks.ToArray();
				baked.Invalidate();

				/* A bake that did not animate is refused, not shipped: rest-pose tracks would decide hits against a figure
				 * standing still whatever the character does. The walk and run cycles always move the feet. */
				foreach (HitPoseClip gait in new[] { HitPoseClip.Walk, HitPoseClip.Run })
				{
					HitboxClipTrack track = tracks.Find(t => t.Clip == gait);
					float motion = track != null && track.Own ? Motion(baked, track) : float.MaxValue;
					if (motion < MinimumGaitMotion)
					{
						problem = $"the {gait} clip did not pose the model (its capsules moved {motion * 100f:F2} cm over the cycle); nothing was baked";
						UnityEngine.Object.DestroyImmediate(baked);
						return null;
					}
				}

				// The gait speeds as the body measures them (CharacterBody's constructor), on this model's human scale.
				float scale = animator.humanScale;
				baked.WalkSpeed = CharacterBody.NaturalSpeed(set.Walk, scale, 1.5f);
				baked.RunSpeed = Mathf.Max(CharacterBody.NaturalSpeed(set.Run, scale, 4f), baked.WalkSpeed + 0.5f);
				baked.CrouchWalkSpeed = CharacterBody.NaturalSpeed(set.CrouchWalk != null ? set.CrouchWalk : set.Walk, scale, 1.2f);
				baked.Invalidate();
				return baked;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(instance);
			}
		}

		/// <summary>The least a gait clip's capsule ends must travel over its cycle for the bake to count as animated, metres.</summary>
		public const float MinimumGaitMotion = 0.05f;

		/// <summary>
		/// How far the farthest-travelling capsule end of a track moves from where it is on the first frame, at any frame,
		/// metres, evaluated as the server evaluates it: zero for a track baked from a rig that never moved.
		/// </summary>
		public static float Motion(HitboxTrackSet set, HitboxClipTrack track)
		{
			if (set == null || track == null || track.Frames < 2)
			{
				return 0f;
			}
			var start = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			var frame = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			// Frame times as sampled, held clear of a looping clip's wrap (its last frame is its first).
			float span = track.Frames - 1;
			int count = HitboxPoseEvaluator.Evaluate(set, new HitPoseKey { Base0 = track.Clip, Time0 = 0f }, start);
			float worst = 0f;
			for (int f = 1; f < track.Frames; f++)
			{
				float time = Mathf.Min(f / span, 0.9999f);
				HitboxPoseEvaluator.Evaluate(set, new HitPoseKey { Base0 = track.Clip, Time0 = time }, frame);
				for (int i = 0; i < count; i++)
				{
					worst = Mathf.Max(worst, Mathf.Max((frame[i].A - start[i].A).magnitude, (frame[i].B - start[i].B).magnitude));
				}
			}
			return worst;
		}

		/// <summary>Samples one clip through a graph of its own, as the body's mixer would play it at full weight.</summary>
		private static HitboxClipTrack BakeClip(Animator animator, Rig rig, AnimationClip clip, HitPoseClip slot, bool own)
		{
			float length = Mathf.Max(0.05f, clip.length);
			int frames = Mathf.Max(2, Mathf.CeilToInt(length * SampleRate) + 1);
			int joints = rig.Joints.Length;
			int hitboxes = rig.Definitions.Length;
			int stride = joints * HitboxTrackSet.JointFloats + hitboxes * HitboxTrackSet.EndFloats;
			float[] data = new float[frames * stride];
			Quaternion modelRotation = rig.Model.rotation;

			PlayableGraph graph = PlayableGraph.Create("Hitbox bake");
			try
			{
				graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
				AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
				playable.SetSpeed(0d);
				AnimationPlayableOutput.Create(graph, "Bake", animator).SetSourcePlayable(playable);
				for (int f = 0; f < frames; f++)
				{
					playable.SetTime(length * f / (frames - 1));
					graph.Evaluate(0f);
					int o = f * stride;
					for (int j = 0; j < joints; j++)
					{
						Transform bone = rig.JointBones[j];
						int parent = rig.Joints[j].Parent;
						Vector3 position;
						Quaternion rotation;
						if (parent < 0)
						{
							position = rig.Model.InverseTransformPoint(bone.position);
							rotation = Quaternion.Inverse(modelRotation) * bone.rotation;
						}
						else
						{
							Transform up = rig.JointBones[parent];
							Quaternion inverse = Quaternion.Inverse(up.rotation);
							position = inverse * (bone.position - up.position);
							rotation = inverse * bone.rotation;
						}
						// In the model's units: a scaled model bakes as one of scale one (the binding scales it back).
						if (parent >= 0)
						{
							position /= Mathf.Max(1e-6f, rig.Model.lossyScale.y);
						}
						int k = o + j * HitboxTrackSet.JointFloats;
						Write(data, k, position);
						data[k + 3] = rotation.x;
						data[k + 4] = rotation.y;
						data[k + 5] = rotation.z;
						data[k + 6] = rotation.w;
					}
					int e = o + joints * HitboxTrackSet.JointFloats;
					for (int h = 0; h < hitboxes; h++)
					{
						if (rig.To[h] != null)
						{
							continue;
						}
						// A capsule past its last bone: its end, in that bone's own space.
						rig.Capsule(h, out Vector3 a, out Vector3 b);
						Transform from = rig.From[h];
						Vector3 endWorld = rig.Model.TransformPoint(b);
						Vector3 local = Quaternion.Inverse(from.rotation) * (endWorld - from.position) / Mathf.Max(1e-6f, rig.Model.lossyScale.y);
						Write(data, e + h * HitboxTrackSet.EndFloats, local);
					}
				}
			}
			finally
			{
				graph.Destroy();
			}
			return new HitboxClipTrack
			{
				Clip = slot,
				Own = own,
				Length = clip.length,
				Loop = clip.isLooping,
				Frames = frames,
				Data = data,
			};
		}

		private static void Write(float[] data, int at, Vector3 value)
		{
			data[at] = value.x;
			data[at + 1] = value.y;
			data[at + 2] = value.z;
		}

		/// <summary>Every model prefab a race names (its placeholder and its gendered models), by GUID.</summary>
		private static IEnumerable<string> RaceModelGuids()
		{
			foreach (string guid in AssetDatabase.FindAssets("t:RaceTemplate"))
			{
				RaceTemplate race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (race == null)
				{
					continue;
				}
				if (race.PlaceholderModel != null && !string.IsNullOrEmpty(race.PlaceholderModel.AssetGUID))
				{
					yield return race.PlaceholderModel.AssetGUID;
				}
				if (race.GenderedModels == null)
				{
					continue;
				}
				foreach (GenderedRaceModelSet models in race.GenderedModels)
				{
					if (models?.ModelReferences == null)
					{
						continue;
					}
					foreach (UnityEngine.AddressableAssets.AssetReference reference in models.ModelReferences)
					{
						if (reference != null && !string.IsNullOrEmpty(reference.AssetGUID))
						{
							yield return reference.AssetGUID;
						}
					}
				}
			}
		}

		/// <summary>The model prefab the races wear as their placeholder, by GUID (the default humanoid).</summary>
		private static string DefaultModelGuid()
		{
			foreach (string guid in AssetDatabase.FindAssets("t:RaceTemplate"))
			{
				RaceTemplate race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (race != null && race.PlaceholderModel != null && !string.IsNullOrEmpty(race.PlaceholderModel.AssetGUID))
				{
					return race.PlaceholderModel.AssetGUID;
				}
			}
			return null;
		}

		// ── Saving ──

		/// <summary>Writes a baked set over the model's asset (keeping its GUID), and registers it.</summary>
		private static void Save(HitboxTrackSet baked, string modelName)
		{
			EnsureFolder(OutputFolder);
			string path = $"{OutputFolder}/{modelName} Hitboxes.asset";
			HitboxTrackSet existing = AssetDatabase.LoadAssetAtPath<HitboxTrackSet>(path);
			if (existing == null)
			{
				baked.name = $"{modelName} Hitboxes";
				AssetDatabase.CreateAsset(baked, path);
			}
			else
			{
				EditorUtility.CopySerialized(baked, existing);
				existing.name = $"{modelName} Hitboxes";
				existing.Invalidate();
				EditorUtility.SetDirty(existing);
				UnityEngine.Object.DestroyImmediate(baked);
			}
			Register(path);
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			int slash = folder.LastIndexOf('/');
			string parent = folder.Substring(0, slash);
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
		}

		/// <summary>
		/// Puts the set in the shared static group with its label (what <c>AddressableCachedScriptableObjectEditor</c> does
		/// when a template is inspected), addressed by its name: the server and the client both load that label at boot.
		/// </summary>
		private static void Register(string assetPath)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				Debug.LogWarning($"[Hitbox bake] No Addressables settings; '{assetPath}' was not registered.");
				return;
			}
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			AddressableAssetGroup group = settings.FindGroup(Group);
			if (group == null || string.IsNullOrEmpty(guid))
			{
				Debug.LogWarning($"[Hitbox bake] No '{Group}' group; '{assetPath}' was not registered.");
				return;
			}
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			bool changed = false;
			if (entry == null || entry.parentGroup != group)
			{
				entry = settings.CreateOrMoveEntry(guid, group, false, false);
				changed = true;
			}
			if (entry == null)
			{
				return;
			}
			string address = System.IO.Path.GetFileNameWithoutExtension(assetPath);
			if (entry.address != address)
			{
				entry.SetAddress(address, false);
				changed = true;
			}
			if (!entry.labels.Contains(Group))
			{
				entry.SetLabel(Group, true, true, false);
				changed = true;
			}
			if (changed)
			{
				settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryModified, entry, true);
			}
		}
	}
}
#endif
