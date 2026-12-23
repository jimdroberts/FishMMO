using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The rules a modelled mount is animated by, apart from any scene: which gait its seen motion calls for, how fast that gait
	/// is played so that planted feet stay planted, and how it stands on a slope with its saddle under the rider.
	/// </summary>
	public static class MountGaits
	{
		/// <summary>How many gaits there are (<see cref="MountGait"/>).</summary>
		public const int Count = 7;

		/// <summary>Slower than this over the ground it stands, metres per second.</summary>
		public const float StandSpeed = 0.25f;

		/// <summary>How far past a threshold the speed goes before the gait changes, metres per second: no flicker on the line.</summary>
		public const float Hysteresis = 0.35f;

		/// <summary>Slower than this through the air it hovers, metres per second.</summary>
		public const float HoverSpeed = 4f;

		/// <summary>Sinking faster than this it holds its wings out, metres per second.</summary>
		public const float SinkSpeed = 1.2f;

		/// <summary>Climbing faster than this it beats, whatever its cruise was doing, metres per second.</summary>
		public const float ClimbSpeed = 0.8f;

		/// <summary>Level flight: seconds beating, then seconds gliding.</summary>
		public const float CruiseBeatSeconds = 5.2f, CruiseGlideSeconds = 3.5f;

		/// <summary>The steepest it leans to the ground, degrees.</summary>
		public const float MaxLean = 35f;

		/// <summary>True for the three gaits that step over the ground, which share one stride.</summary>
		public static bool Steps(MountGait gait)
		{
			return gait == MountGait.Walk || gait == MountGait.Trot || gait == MountGait.Gallop;
		}

		/// <summary>The gait for what is seen of the mount's motion, keeping <paramref name="current"/> near a threshold.</summary>
		/// <param name="current">The gait it is in.</param>
		/// <param name="speed">Its speed over the ground, metres per second.</param>
		/// <param name="vertical">How fast it rises, metres per second.</param>
		/// <param name="flying">Whether it is off the ground on its wings.</param>
		/// <param name="cruise">Seconds it has been in level flight.</param>
		/// <param name="walkSpeed">The walk's own pace, metres per second.</param>
		/// <param name="trotSpeed">The trot's.</param>
		/// <param name="gallopSpeed">The gallop's.</param>
		public static MountGait Choose(MountGait current, float speed, float vertical, bool flying, float cruise,
			float walkSpeed, float trotSpeed, float gallopSpeed)
		{
			if (flying)
			{
				bool gliding = current == MountGait.Glide;
				if (vertical < (gliding ? -SinkSpeed * 0.5f : -SinkSpeed))
				{
					return MountGait.Glide;
				}
				if (speed < (current == MountGait.Hover ? HoverSpeed + 1f : HoverSpeed))
				{
					return MountGait.Hover;
				}
				if (vertical > ClimbSpeed)
				{
					return MountGait.Fly;
				}
				return Mathf.Repeat(cruise, CruiseBeatSeconds + CruiseGlideSeconds) < CruiseBeatSeconds ? MountGait.Fly : MountGait.Glide;
			}
			if (speed < (current == MountGait.Idle ? StandSpeed + 0.1f : StandSpeed))
			{
				return MountGait.Idle;
			}
			float toTrot = (walkSpeed + trotSpeed) * 0.5f;
			float toGallop = (trotSpeed + gallopSpeed) * 0.5f;
			toTrot += current == MountGait.Trot || current == MountGait.Gallop ? -Hysteresis : Hysteresis;
			toGallop += current == MountGait.Gallop ? -Hysteresis : Hysteresis;
			return speed < toTrot ? MountGait.Walk : speed < toGallop ? MountGait.Trot : MountGait.Gallop;
		}

		/// <summary>How fast a stepping gait is played so its planted feet keep up with the ground.</summary>
		public static float StepRate(float speed, float naturalSpeed)
		{
			return Mathf.Clamp(speed / Mathf.Max(0.1f, naturalSpeed), 0.35f, 1.8f);
		}

		/// <summary>The lean, degrees nose up, that puts both pairs of feet on the ground.</summary>
		/// <param name="foreHeight">The ground's height under the forefeet, metres.</param>
		/// <param name="hindHeight">The ground's height under the hind feet, metres.</param>
		/// <param name="between">How far apart the pairs stand, metres.</param>
		public static float Lean(float foreHeight, float hindHeight, float between)
		{
			return Mathf.Clamp(Mathf.Atan2(foreHeight - hindHeight, Mathf.Max(0.1f, between)) * Mathf.Rad2Deg, -MaxLean, MaxLean);
		}

		/// <summary>
		/// Where a model leaning <paramref name="lean"/> degrees nose up goes, in the rider's frame: its saddle over the rider's
		/// feet, and the plane it stands on through them.
		/// </summary>
		/// <param name="saddle">The saddle at rest, in the model's own frame.</param>
		/// <param name="lean">Degrees nose up.</param>
		/// <param name="rotation">The model's local rotation.</param>
		public static Vector3 Seat(Vector3 saddle, float lean, out Quaternion rotation)
		{
			rotation = Quaternion.Euler(-lean, 0f, 0f);
			Vector3 at = rotation * saddle;
			return new Vector3(-at.x, -at.z * Mathf.Tan(lean * Mathf.Deg2Rad), -at.z);
		}
	}
}

#if !UNITY_SERVER
namespace FishMMO.Shared
{
	using UnityEngine.Animations;
	using UnityEngine.Playables;

	/// <summary>
	/// A modelled mount drawn under its rider: plays its <see cref="MountModel"/>'s clips by what is seen of its motion
	/// (<see cref="MountGaits"/>), and leans it to the ground. Clients only.
	/// </summary>
	public sealed class MountFigure
	{
		/// <summary>How quickly one gait gives way to another, per second.</summary>
		private const float GaitRate = 9f;
		/// <summary>How quickly it takes to the air, lands and changes its flight, per second.</summary>
		private const float FlightRate = 5f;
		/// <summary>How quickly it leans to the ground, per second.</summary>
		private const float LeanRate = 7f;
		/// <summary>How far above and below the rider's feet the ground is looked for, metres.</summary>
		private const float GroundReach = 2f;

		private readonly MountModel model;
		private readonly Transform root;
		private readonly Vector3 saddleRest;
		private readonly Renderer[] renderers;
		private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[MountGaits.Count];
		private readonly float[] lengths = new float[MountGaits.Count];
		private readonly float[] weights = new float[MountGaits.Count];
		private PlayableGraph graph;
		private AnimationMixerPlayable mixer;
		private MountGait gait;
		private float stride;
		private float cruise;
		private float lean;

		/// <summary>The gait it is in or changing to.</summary>
		public MountGait Gait => gait;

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

		/// <summary>The saddle's height over the rider's feet as the mount stands now, metres.</summary>
		public float SaddleHeight => root.parent != null && model.Saddle != null
			? root.parent.InverseTransformPoint(model.Saddle.position).y
			: saddleRest.y;

		/// <summary>
		/// Makes <paramref name="prefab"/> under <paramref name="parent"/>, its saddle over the parent's origin, or returns null
		/// (and says why) when it is no mount: no <see cref="MountModel"/>, saddle or idle.
		/// </summary>
		public static MountFigure Create(GameObject prefab, Transform parent)
		{
			MountModel source = prefab != null ? prefab.GetComponent<MountModel>() : null;
			if (source == null || source.Saddle == null || source.Idle == null)
			{
				Debug.LogWarning($"[MountFigure] '{(prefab != null ? prefab.name : "none")}' is not a mount: it needs a MountModel with a saddle and an idle.");
				return null;
			}
			GameObject made = Object.Instantiate(prefab, parent, false);
			made.name = "MountBody";
			return new MountFigure(made.GetComponent<MountModel>());
		}

		private MountFigure(MountModel model)
		{
			this.model = model;
			root = model.transform;
			// Measured now, while it stands as imported: nothing has played yet.
			saddleRest = root.InverseTransformPoint(model.Saddle.position);
			root.localPosition = MountGaits.Seat(saddleRest, 0f, out Quaternion level);
			root.localRotation = level;
			renderers = root.GetComponentsInChildren<Renderer>(true);
			// Its sky light from the scene's ambient where the scene has no light probes, as the characters' is (CharacterBody).
			LightProbes probes = LightmapSettings.lightProbes;
			UnityEngine.Rendering.LightProbeUsage usage = probes != null && probes.count > 0
				? UnityEngine.Rendering.LightProbeUsage.BlendProbes
				: UnityEngine.Rendering.LightProbeUsage.Off;
			foreach (Renderer renderer in renderers)
			{
				renderer.lightProbeUsage = usage;
			}

			Animator animator = model.GetComponent<Animator>();
			animator.applyRootMotion = false;
			animator.runtimeAnimatorController = null;
			graph = PlayableGraph.Create("Mount Figure");
			graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
			mixer = AnimationMixerPlayable.Create(graph, MountGaits.Count);
			AnimationPlayableOutput.Create(graph, "Mount", animator).SetSourcePlayable(mixer);
			for (int i = 0; i < MountGaits.Count; i++)
			{
				// A clip the model lacks is stood in for by its idle.
				AnimationClip clip = model.ClipFor((MountGait)i);
				clip = clip != null ? clip : model.Idle;
				clips[i] = AnimationClipPlayable.Create(graph, clip);
				clips[i].SetApplyFootIK(false);
				lengths[i] = Mathf.Max(0.1f, clip.length);
				graph.Connect(clips[i], 0, mixer, i);
				if (MountGaits.Steps((MountGait)i))
				{
					// Stepped by hand: one stride for all three, so a change of gait does not skip a foot.
					clips[i].SetSpeed(0d);
				}
			}
			weights[(int)MountGait.Idle] = 1f;
			mixer.SetInputWeight((int)MountGait.Idle, 1f);
			graph.Play();
		}

		/// <summary>One frame: its gait from how it is seen to move.</summary>
		/// <param name="speed">Speed over the ground, metres per second.</param>
		/// <param name="vertical">How fast it rises, metres per second.</param>
		/// <param name="flying">Off the ground on its wings.</param>
		/// <param name="deltaTime">The frame's seconds.</param>
		public void Animate(float speed, float vertical, bool flying, float deltaTime)
		{
			if (!graph.IsValid() || deltaTime <= 0f)
			{
				return;
			}
			cruise = flying && Mathf.Abs(vertical) < MountGaits.ClimbSpeed ? cruise + deltaTime : 0f;
			MountGait was = gait;
			gait = MountGaits.Choose(gait, speed, vertical, flying, cruise, model.WalkSpeed, model.TrotSpeed, model.GallopSpeed);
			bool stepping = MountGaits.Steps(gait);
			if (stepping)
			{
				float natural = gait == MountGait.Walk ? model.WalkSpeed : gait == MountGait.Trot ? model.TrotSpeed : model.GallopSpeed;
				stride = Mathf.Repeat(stride + MountGaits.StepRate(speed, natural) * deltaTime / lengths[(int)gait], 1f);
			}
			else if (!stepping && gait != was && weights[(int)gait] < 0.01f)
			{
				// A beat starts from the top of its stroke.
				clips[(int)gait].SetTime(0d);
			}
			clips[(int)MountGait.Fly].SetSpeed(vertical > MountGaits.ClimbSpeed ? 1.25d : 1d);

			float ease = 1f - Mathf.Exp(-(stepping || gait == MountGait.Idle ? GaitRate : FlightRate) * deltaTime);
			for (int i = 0; i < MountGaits.Count; i++)
			{
				weights[i] = Mathf.Lerp(weights[i], i == (int)gait ? 1f : 0f, ease);
				mixer.SetInputWeight(i, weights[i]);
				if (MountGaits.Steps((MountGait)i))
				{
					clips[i].SetTime(stride * lengths[i]);
				}
			}
		}

		/// <summary>Leans it to the ground under its feet, or level in the air.</summary>
		public void Stand(PhysicsScene physics, int groundMask, bool flying, float deltaTime)
		{
			Transform parent = root.parent;
			if (parent == null)
			{
				return;
			}
			float target = 0f;
			float fore = model.ForeFeet - saddleRest.z;
			float hind = model.HindFeet - saddleRest.z;
			if (!flying && TryGround(physics, groundMask, parent, fore, out float foreHeight) && TryGround(physics, groundMask, parent, hind, out float hindHeight))
			{
				target = MountGaits.Lean(foreHeight, hindHeight, fore - hind);
			}
			lean = Mathf.Lerp(lean, target, 1f - Mathf.Exp(-LeanRate * deltaTime));
			root.localPosition = MountGaits.Seat(saddleRest, lean, out Quaternion rotation);
			root.localRotation = rotation;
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

		/// <summary>Takes it away.</summary>
		public void Dispose()
		{
			if (graph.IsValid())
			{
				graph.Destroy();
			}
			if (root != null)
			{
				if (Application.isPlaying)
				{
					Object.Destroy(root.gameObject);
				}
				else
				{
					Object.DestroyImmediate(root.gameObject);
				}
			}
		}
	}
}
#endif
