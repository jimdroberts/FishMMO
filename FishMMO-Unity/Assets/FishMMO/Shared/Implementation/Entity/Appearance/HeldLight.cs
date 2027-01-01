#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The light of a torch in a character's hand (<see cref="LightSourceTemplate"/>), on the torch itself: lit and put out
	/// with it, flickering as the wall torches do.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Beside the flame, not in it.</b> The light eases after the flame in the space the character is drawn in, so an arm
	/// that bobs through a run does not swing every shadow in a cave, and it stands a little out from the flame, so the face
	/// and the arm next to it are lit and not burnt white: light falls off with the square of distance.
	/// </para>
	/// <para>
	/// <b>Few at once.</b> The <see cref="MaxLights"/> nearest the camera give light and the rest only their flame, for a
	/// crowd at night would otherwise be as many lights. The player's own is always one of them and the only one that casts
	/// shadows: a shadowed point light draws everything in its reach six times. The web client's default quality draws no
	/// lights but the sun, and there a torch is its flame alone.
	/// </para>
	/// </remarks>
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(200)]
	public sealed class HeldLight : MonoBehaviour
	{
		/// <summary>How many held lights light the world at once.</summary>
		public const int MaxLights = 8;
		/// <summary>Metres from the camera a held light lights the world.</summary>
		public const float Reach = 70f;
		/// <summary>How far the light stands from the flame: up, and away from the bearer, metres.</summary>
		private const float Above = 0.12f, Away = 0.16f;
		/// <summary>How quickly the light follows the flame, per second.</summary>
		private const float FollowRate = 9f;

		private static readonly List<HeldLight> all = new List<HeldLight>();
		private static int rankedFrame = -1;

		private LightSourceTemplate template;
		/// <summary>The light whose model is held, which says where its flame stands.</summary>
		private LightSourceTemplate looks;
		private CharacterAnimationController bearer;
		private Transform frame;
		private Renderer model;
		private Light source;
		private Vector3 held;
		private bool placed;
		private bool own;
		private float phase;
		private float distance;

		/// <summary>Every held light there is, lit or not.</summary>
		public static IReadOnlyList<HeldLight> All => all;

		/// <summary>Whether it burns now: not in the water, on a climb, or on one who is dead or hidden.</summary>
		public bool Lit { get; private set; }

		/// <summary>Whether it has a flame to draw.</summary>
		public bool HasFlame => Lit && template != null && template.Flame;

		/// <summary>Where its flame stands, in the world.</summary>
		public Vector3 Flame => transform.TransformPoint(looks.FlamePoint);

		/// <summary>The bearer's scale: a giant's torch has a giant's flame.</summary>
		public float Scale => transform.lossyScale.y;

		/// <summary>The light itself.</summary>
		public Light Source => source;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			all.Clear();
			rankedFrame = -1;
		}

		/// <summary>Lights <paramref name="torch"/>, a model held in a hand.</summary>
		/// <param name="torch">The held model (<see cref="EquipmentVisualAttach.AttachHeld"/>).</param>
		/// <param name="template">What light it gives.</param>
		/// <param name="bearer">Whose hand it is in; null for a figure with no character, whose light always burns.</param>
		/// <param name="frame">What the bearer is drawn under, which moves with it and not with its arm.</param>
		/// <param name="own">The player's own.</param>
		/// <param name="looks">The light whose model <paramref name="torch"/> is, when it is seen as another than the one that burns.</param>
		public static HeldLight Attach(GameObject torch, LightSourceTemplate template, CharacterAnimationController bearer, Transform frame, bool own, LightSourceTemplate looks = null)
		{
			HeldLight light = torch.AddComponent<HeldLight>();
			light.template = template;
			light.looks = looks != null ? looks : template;
			light.bearer = bearer;
			light.frame = frame != null ? frame : torch.transform.root;
			light.own = own;
			light.model = torch.GetComponent<Renderer>();
			if (light.model != null)
			{
				// Its light stands beside it: its shadow would be a bar across everything on that side.
				light.model.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			var go = new GameObject("Held Light") { hideFlags = HideFlags.DontSave };
			go.transform.SetParent(light.frame, false);
			Light source = go.AddComponent<Light>();
			source.type = LightType.Point;
			source.range = template.Range;
			source.color = template.Colour;
			// The one light the player holds is never the one dropped for a nearer lamp.
			source.renderMode = own ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
			source.shadows = own ? LightShadows.Soft : LightShadows.None;
			source.shadowStrength = 0.9f;
			source.enabled = false;
			light.source = source;
			light.phase = Application.isPlaying ? (int)(light.GetEntityId().GetRawData() & 0xFFFF) * 0.0137f : 0f;
			all.Add(light);
			light.Refresh(0f);
			if (light.Lit && (own || !Application.isPlaying))
			{
				source.enabled = true;
			}
			return light;
		}

		private void OnDestroy()
		{
			all.Remove(this);
			if (source != null)
			{
				if (Application.isPlaying)
				{
					Destroy(source.gameObject);
				}
				else
				{
					DestroyImmediate(source.gameObject);
				}
			}
		}

		private void OnDisable()
		{
			Lit = false;
			if (source != null)
			{
				source.enabled = false;
			}
		}

		private void LateUpdate()
		{
			Refresh(Time.deltaTime);
			if (rankedFrame != Time.frameCount)
			{
				rankedFrame = Time.frameCount;
				Rank();
			}
		}

		/// <summary>Puts the light by its flame and sets how brightly it burns. After the figure is posed.</summary>
		public void Refresh(float deltaTime)
		{
			if (template == null || source == null)
			{
				return;
			}
			Lit = isActiveAndEnabled && (bearer == null || bearer.ShowsHeldLight);
			if (model != null)
			{
				model.enabled = Lit;
			}
			if (!Lit)
			{
				placed = false;
				return;
			}
			Vector3 flame = Flame;
			Vector3 outward = Vector3.ProjectOnPlane(flame - frame.position, frame.up).normalized;
			Vector3 wanted = frame.InverseTransformPoint(flame + (frame.up * Above + outward * Away) * Scale);
			held = placed ? Vector3.Lerp(held, wanted, 1f - Mathf.Exp(-FollowRate * deltaTime)) : wanted;
			placed = true;
			source.transform.localPosition = held;
			float time = Application.isPlaying ? Time.time : 0f;
			// SiteLightPool's torch beat, so a held torch and a wall torch flicker alike.
			source.intensity = template.Intensity * (1f + template.Flicker * (0.09f * Mathf.Sin(time * 9.7f + phase) + 0.045f * Mathf.Sin(time * 15.3f + phase * 1.9f)));
		}

		/// <summary>Gives the lights to the nearest that burn.</summary>
		private static void Rank()
		{
			Camera camera = Camera.main;
			Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
			foreach (HeldLight light in all)
			{
				light.distance = !light.Lit ? float.MaxValue : light.own ? -1f : camera != null ? (light.transform.position - eye).sqrMagnitude : 0f;
			}
			all.Sort(Nearer);
			for (int i = 0; i < all.Count; i++)
			{
				all[i].source.enabled = all[i].Lit && i < MaxLights && all[i].distance < Reach * Reach;
			}
		}

		private static readonly System.Comparison<HeldLight> Nearer = (a, b) => a.distance.CompareTo(b.distance);
	}
}
#endif
