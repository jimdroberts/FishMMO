using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The rules a modelled animal is animated by, apart from any scene: which pose its seen motion calls for, how fast a gait is
	/// played so that planted feet stay planted, and when it feeds.
	/// </summary>
	public static class WildlifePoses
	{
		/// <summary>How many poses there are (<see cref="WildlifePose"/>).</summary>
		public const int Count = 7;

		/// <summary>Slower than this over the ground it stands, metres per second.</summary>
		public const float StandSpeed = 0.15f;

		/// <summary>How far past a threshold the speed goes before the gait changes, as a share of it: no flicker on the line.</summary>
		public const float Hysteresis = 0.1f;

		/// <summary>Seconds it stands watchful before it feeds, and after its last attack or run.</summary>
		public const float WarySeconds = 5f;

		/// <summary>Seconds it feeds, then seconds it stands and looks about.</summary>
		public const float ForageSeconds = 16f, LookSeconds = 8f;

		/// <summary>Metres of step for each radian it turns on the spot.</summary>
		public const float TurnRadius = 0.4f;

		/// <summary>True for the gaits that step over the ground, which share one stride.</summary>
		public static bool Steps(WildlifePose pose)
		{
			return pose == WildlifePose.Walk || pose == WildlifePose.Trot || pose == WildlifePose.Gallop;
		}

		/// <summary>The gait for a ground speed, keeping <paramref name="current"/> near a threshold; Idle when it stands.</summary>
		/// <param name="current">The pose it is in.</param>
		/// <param name="speed">Its speed over the ground, metres per second.</param>
		/// <param name="walkSpeed">The walk's own pace, metres per second.</param>
		/// <param name="trotSpeed">The trot's.</param>
		/// <param name="gallopSpeed">The gallop's.</param>
		public static WildlifePose Gait(WildlifePose current, float speed, float walkSpeed, float trotSpeed, float gallopSpeed)
		{
			if (speed < StandSpeed * (Steps(current) ? 1f : 1f + Hysteresis))
			{
				return WildlifePose.Idle;
			}
			float toTrot = (walkSpeed + trotSpeed) * 0.5f;
			float toGallop = (trotSpeed + gallopSpeed) * 0.5f;
			toTrot *= current == WildlifePose.Trot || current == WildlifePose.Gallop ? 1f - Hysteresis : 1f + Hysteresis;
			toGallop *= current == WildlifePose.Gallop ? 1f - Hysteresis : 1f + Hysteresis;
			return speed < toTrot ? WildlifePose.Walk : speed < toGallop ? WildlifePose.Trot : WildlifePose.Gallop;
		}

		/// <summary>How fast a stepping gait is played so its planted feet keep up with the ground.</summary>
		public static float StepRate(float speed, float naturalSpeed)
		{
			return Mathf.Clamp(speed / Mathf.Max(0.1f, naturalSpeed), 0.3f, 1.8f);
		}

		/// <summary>Whether an animal left in peace is feeding now rather than looking about.</summary>
		/// <param name="calm">Seconds since it last moved fast or fought, standing still.</param>
		/// <param name="offset">Its own place in the round, seconds, so a herd does not lift its heads as one.</param>
		public static bool Forages(float calm, float offset)
		{
			return calm > WarySeconds && Mathf.Repeat(calm - WarySeconds + offset, ForageSeconds + LookSeconds) < ForageSeconds;
		}

		/// <summary>
		/// The speed at which an animal drawn at <paramref name="scale"/> changes gait as the model at its own size does at 1 m/s:
		/// animals of one shape move alike at speeds that go by the square root of their size.
		/// </summary>
		public static float GaitScale(float scale) => Mathf.Sqrt(Mathf.Max(0.01f, scale));

		/// <summary>The lean, degrees nose up, that puts both pairs of feet on the ground.</summary>
		/// <param name="foreHeight">The ground's height under the forefeet, metres.</param>
		/// <param name="hindHeight">The ground's height under the hind feet, metres.</param>
		/// <param name="between">How far apart the pairs stand, metres.</param>
		public static float Lean(float foreHeight, float hindHeight, float between)
		{
			const float Most = 35f;
			return Mathf.Clamp(Mathf.Atan2(foreHeight - hindHeight, Mathf.Max(0.1f, between)) * Mathf.Rad2Deg, -Most, Most);
		}
	}
}

#if !UNITY_SERVER
namespace FishMMO.Shared
{
	using UnityEngine.Animations;
	using UnityEngine.Playables;
	using FishMMO.Shared.Weather;

	/// <summary>
	/// A modelled animal drawn under its character: plays its <see cref="WildlifeModel"/>'s clips by what is seen of its motion
	/// (<see cref="WildlifePoses"/>), its attacks and its death, leans it to the ground and fades it in. Clients only.
	/// </summary>
	public sealed class WildlifeFigure
	{
		/// <summary>How quickly one pose gives way to another, per second: gaits, standing poses, and an attack or a fall.</summary>
		private const float GaitRate = 9f, StandRate = 3.5f, StrikeRate = 18f;
		/// <summary>How quickly it leans to the ground, per second.</summary>
		private const float LeanRate = 7f;
		/// <summary>How far above and below its feet the ground is looked for, metres.</summary>
		private const float GroundReach = 1f;
		/// <summary>How much of an attack's end is left to the pose that follows it, seconds.</summary>
		private const float AttackTail = 0.12f;

		private static readonly int VisibleId = Shader.PropertyToID("_FishVisible");
		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		/// <summary>One copy of a model's material for each tint it is drawn in, shared by every animal so tinted.</summary>
		private static readonly System.Collections.Generic.Dictionary<(Material, Color), Material> tinted =
			new System.Collections.Generic.Dictionary<(Material, Color), Material>();

		private readonly WildlifeModel model;
		private readonly Transform root;
		private readonly Renderer[] renderers;
		private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[WildlifePoses.Count];
		private readonly float[] lengths = new float[WildlifePoses.Count];
		private readonly float[] weights = new float[WildlifePoses.Count];
		private readonly float herdOffset;
		/// <summary>How large it is drawn, 1 as its model was made.</summary>
		private readonly float scale;
		private PlayableGraph graph;
		private AnimationMixerPlayable mixer;
		private AnimationLayerMixerPlayable layers;
		private AnimationClipPlayable headAttack;
		private MaterialPropertyBlock block;
		private AvatarMask headMask;
		private WildlifePose pose;
		private float stride;
		private float calm;
		private float attackTime = -1f;
		private float headWeight;
		private float lean;

		/// <summary>The pose it is in or changing to.</summary>
		public WildlifePose Pose => pose;

		/// <summary>How much of <paramref name="of"/> is drawn now, 0 to 1.</summary>
		public float Weight(WildlifePose of) => weights[(int)of];

		/// <summary>How much of an attack is drawn over the neck and head alone, 0 to 1.</summary>
		public float HeadWeight => headWeight;

		/// <summary>The drawn model.</summary>
		public GameObject GameObject => root != null ? root.gameObject : null;

		/// <summary>Whether any camera drew it last frame.</summary>
		public bool Visible
		{
			get
			{
				for (int i = 0; i < renderers.Length; i++)
				{
					if (renderers[i] != null && renderers[i].isVisible)
					{
						return true;
					}
				}
				return false;
			}
		}

		/// <summary>
		/// Makes <paramref name="prefab"/> under <paramref name="parent"/>, or returns null (and says why) when it is no animal: no
		/// <see cref="WildlifeModel"/> or no idle.
		/// </summary>
		/// <param name="herdOffset">Where in its feeding it starts, seconds (<see cref="WildlifePoses.Forages"/>).</param>
		/// <param name="scale">How large it is drawn, 1 as its model was made.</param>
		/// <param name="tint">What its colours are multiplied by; null or white as its model was made.</param>
		public static WildlifeFigure Create(GameObject prefab, Transform parent, float herdOffset = 0f, float scale = 1f, Color? tint = null)
		{
			WildlifeModel source = prefab != null ? prefab.GetComponent<WildlifeModel>() : null;
			if (source == null || source.Idle == null)
			{
				Debug.LogWarning($"[WildlifeFigure] '{(prefab != null ? prefab.name : "none")}' is not an animal: it needs a WildlifeModel with an idle.");
				return null;
			}
			GameObject made = Object.Instantiate(prefab, parent, false);
			made.name = "WildlifeBody";
			if (tint.HasValue && tint.Value != Color.white)
			{
				foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterial = Tinted(renderer.sharedMaterial, tint.Value);
				}
			}
			return new WildlifeFigure(made.GetComponent<WildlifeModel>(), herdOffset, Mathf.Max(0.1f, scale));
		}

		/// <summary><paramref name="source"/> with its colours multiplied: made once for each tint, with the source's own shader variant.</summary>
		private static Material Tinted(Material source, Color tint)
		{
			if (source == null)
			{
				return null;
			}
			if (!tinted.TryGetValue((source, tint), out Material made) || made == null)
			{
				made = new Material(source) { name = source.name + " (tinted)", hideFlags = HideFlags.DontSave };
				made.SetColor(BaseColorId, source.GetColor(BaseColorId) * tint);
				tinted[(source, tint)] = made;
			}
			return made;
		}

		private WildlifeFigure(WildlifeModel model, float herdOffset, float scale)
		{
			this.model = model;
			this.herdOffset = herdOffset;
			this.scale = scale;
			root = model.transform;
			root.localScale *= scale;
			renderers = root.GetComponentsInChildren<Renderer>(true);
			// Its sky light from the scene's ambient where the scene has no light probes, as the characters' is (CharacterBody).
			LightProbes probes = LightmapSettings.lightProbes;
			UnityEngine.Rendering.LightProbeUsage usage = probes != null && probes.count > 0
				? UnityEngine.Rendering.LightProbeUsage.BlendProbes
				: UnityEngine.Rendering.LightProbeUsage.Off;
			foreach (Renderer renderer in renderers)
			{
				renderer.lightProbeUsage = usage;
				CarriedSnow.Dress(renderer);
			}

			Animator animator = model.GetComponent<Animator>();
			animator.applyRootMotion = false;
			animator.runtimeAnimatorController = null;
			// Nothing is posed while nobody sees it.
			animator.cullingMode = AnimatorCullingMode.CullCompletely;
			graph = PlayableGraph.Create("Wildlife Figure");
			graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
			mixer = AnimationMixerPlayable.Create(graph, WildlifePoses.Count);
			layers = AnimationLayerMixerPlayable.Create(graph, 2);
			AnimationPlayableOutput.Create(graph, "Wildlife", animator).SetSourcePlayable(layers);
			for (int i = 0; i < WildlifePoses.Count; i++)
			{
				clips[i] = Clip((WildlifePose)i);
				lengths[i] = Mathf.Max(0.1f, clips[i].GetAnimationClip().length);
				graph.Connect(clips[i], 0, mixer, i);
				if (WildlifePoses.Steps((WildlifePose)i) || i == (int)WildlifePose.Attack || i == (int)WildlifePose.Death)
				{
					// Stepped by hand: one stride for the gaits, so a change of gait does not skip a foot; and what plays once.
					clips[i].SetSpeed(0d);
				}
			}
			clips[(int)WildlifePose.Idle].SetTime(Mathf.Repeat(herdOffset, lengths[(int)WildlifePose.Idle]));
			graph.Connect(mixer, 0, layers, 0);
			layers.SetInputWeight(0, 1f);
			headAttack = Clip(WildlifePose.Attack);
			headAttack.SetSpeed(0d);
			graph.Connect(headAttack, 0, layers, 1);
			layers.SetInputWeight(1, 0f);
			headMask = HeadMask();
			layers.SetLayerMaskFromAvatarMask(1, headMask);
			Settle();
			graph.Play();
		}

		/// <summary>A clip of the model's, or its idle for one it lacks.</summary>
		private AnimationClipPlayable Clip(WildlifePose of)
		{
			AnimationClip clip = model.ClipFor(of);
			AnimationClipPlayable made = AnimationClipPlayable.Create(graph, clip != null ? clip : model.Idle);
			made.SetApplyFootIK(false);
			return made;
		}

		/// <summary>The neck and all that hangs from it.</summary>
		private AvatarMask HeadMask()
		{
			Transform[] bones = root.GetComponentsInChildren<Transform>(true);
			var mask = new AvatarMask { transformCount = bones.Length };
			for (int i = 0; i < bones.Length; i++)
			{
				mask.SetTransformPath(i, PathOf(bones[i]));
				mask.SetTransformActive(i, model.Neck != null && bones[i].IsChildOf(model.Neck));
			}
			return mask;
		}

		private string PathOf(Transform bone)
		{
			if (bone == root)
			{
				return string.Empty;
			}
			string path = bone.name;
			for (Transform up = bone.parent; up != null && up != root; up = up.parent)
			{
				path = up.name + "/" + path;
			}
			return path;
		}

		/// <summary>Back to standing at once, as an animal just met: alive, calm, not attacking.</summary>
		public void Settle()
		{
			pose = WildlifePose.Idle;
			stride = calm = headWeight = lean = 0f;
			attackTime = -1f;
			for (int i = 0; i < WildlifePoses.Count; i++)
			{
				weights[i] = i == (int)WildlifePose.Idle ? 1f : 0f;
				mixer.SetInputWeight(i, weights[i]);
			}
			layers.SetInputWeight(1, 0f);
			root.localRotation = Quaternion.identity;
		}

		/// <summary>Strikes; an attack already under way is begun again only once its blow has fallen.</summary>
		public void Strike()
		{
			if (attackTime < 0f || attackTime > lengths[(int)WildlifePose.Attack] * 0.6f)
			{
				attackTime = 0f;
			}
		}

		/// <summary>One frame: its pose from how it is seen to move.</summary>
		/// <param name="speed">Speed over the ground, metres per second.</param>
		/// <param name="turning">How fast it turns, radians per second either way.</param>
		/// <param name="deadFor">Seconds since it fell; negative while it lives.</param>
		/// <param name="deltaTime">The frame's seconds.</param>
		public void Animate(float speed, float turning, float deadFor, float deltaTime)
		{
			if (!graph.IsValid() || deltaTime <= 0f)
			{
				return;
			}
			// An animal turning on the spot steps round.
			float stepped = Mathf.Max(speed, turning * WildlifePoses.TurnRadius * scale);
			WildlifePose gait = WildlifePoses.Gait(pose, stepped / WildlifePoses.GaitScale(scale), model.WalkSpeed, model.TrotSpeed, model.GallopSpeed);
			bool stepping = WildlifePoses.Steps(gait);

			float attackLength = lengths[(int)WildlifePose.Attack];
			if (attackTime >= 0f)
			{
				attackTime += deltaTime;
				if (attackTime >= attackLength || deadFor >= 0f)
				{
					attackTime = -1f;
				}
			}
			bool striking = attackTime >= 0f && attackTime < attackLength - AttackTail;
			if (attackTime >= 0f || deadFor >= 0f || gait == WildlifePose.Trot || gait == WildlifePose.Gallop)
			{
				calm = 0f;
			}
			else if (stepping)
			{
				// A stroll does not alarm it, but it looks about before it feeds again.
				calm = Mathf.Min(calm, WildlifePoses.WarySeconds * 0.6f);
			}
			else
			{
				calm += deltaTime;
			}

			float rate = GaitRate;
			if (deadFor >= 0f)
			{
				pose = WildlifePose.Death;
				rate = StrikeRate;
				clips[(int)WildlifePose.Death].SetTime(Mathf.Min(deadFor, lengths[(int)WildlifePose.Death] - 0.001f));
			}
			else if (stepping)
			{
				pose = gait;
				float natural = gait == WildlifePose.Walk ? model.WalkSpeed : gait == WildlifePose.Trot ? model.TrotSpeed : model.GallopSpeed;
				stride = Mathf.Repeat(stride + WildlifePoses.StepRate(stepped, natural * scale) * deltaTime / lengths[(int)gait], 1f);
			}
			else if (striking)
			{
				pose = WildlifePose.Attack;
				rate = StrikeRate;
			}
			else
			{
				WildlifePose was = pose;
				pose = model.Forage != null && WildlifePoses.Forages(calm, herdOffset) ? WildlifePose.Forage : WildlifePose.Idle;
				rate = was == WildlifePose.Idle || was == WildlifePose.Forage ? StandRate : GaitRate;
				if (pose == WildlifePose.Forage && weights[(int)WildlifePose.Forage] < 0.01f)
				{
					clips[(int)WildlifePose.Forage].SetTime(0d);
				}
			}

			float ease = 1f - Mathf.Exp(-rate * deltaTime);
			for (int i = 0; i < WildlifePoses.Count; i++)
			{
				weights[i] = Mathf.Lerp(weights[i], i == (int)pose ? 1f : 0f, ease);
				mixer.SetInputWeight(i, weights[i]);
				if (WildlifePoses.Steps((WildlifePose)i))
				{
					clips[i].SetTime(stride * lengths[i]);
				}
			}
			// Attacking on the move: the legs keep their gait, the head strikes.
			headWeight = Mathf.Lerp(headWeight, striking && stepping && deadFor < 0f ? 1f : 0f, 1f - Mathf.Exp(-StrikeRate * deltaTime));
			layers.SetInputWeight(1, headWeight);
			double strikeAt = attackTime >= 0f ? attackTime : attackLength - 0.001f;
			clips[(int)WildlifePose.Attack].SetTime(strikeAt);
			headAttack.SetTime(strikeAt);
		}

		/// <summary>Leans it to the ground under its feet.</summary>
		public void Stand(PhysicsScene physics, int groundMask, float deltaTime)
		{
			Transform parent = root.parent;
			if (parent == null)
			{
				return;
			}
			float target = 0f;
			float foreFeet = model.ForeFeet * scale, hindFeet = model.HindFeet * scale;
			if (TryGround(physics, groundMask, parent, foreFeet, out float fore) && TryGround(physics, groundMask, parent, hindFeet, out float hind))
			{
				target = WildlifePoses.Lean(fore, hind, foreFeet - hindFeet);
			}
			lean = Mathf.Lerp(lean, target, 1f - Mathf.Exp(-LeanRate * deltaTime));
			root.localRotation = Quaternion.Euler(-lean, 0f, 0f);
		}

		private static bool TryGround(PhysicsScene physics, int groundMask, Transform parent, float ahead, out float height)
		{
			Vector3 from = parent.TransformPoint(new Vector3(0f, GroundReach, ahead));
			if (physics.Raycast(from, Vector3.down, out RaycastHit hit, GroundReach * 2f, groundMask, QueryTriggerInteraction.Ignore))
			{
				height = parent.InverseTransformPoint(hit.point).y;
				return true;
			}
			height = 0f;
			return false;
		}

		/// <summary>Draws <paramref name="visible"/> (0 to 1) of it through the shared screen-door pattern; whole takes the pattern off.</summary>
		public void Appear(float visible)
		{
			block ??= new MaterialPropertyBlock();
			block.SetFloat(VisibleId, Mathf.Clamp01(visible));
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].SetPropertyBlock(visible < 1f ? block : null);
				}
			}
		}

		/// <summary>Takes it away.</summary>
		public void Dispose()
		{
			if (graph.IsValid())
			{
				graph.Destroy();
			}
			Destroy(headMask);
			Destroy(root != null ? root.gameObject : null);
		}

		private static void Destroy(Object made)
		{
			if (made == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Object.Destroy(made);
			}
			else
			{
				Object.DestroyImmediate(made);
			}
		}
	}
}
#endif
