using System.Collections.Generic;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// Draws the <c>/gm hitboxes</c> view: every humanoid within <see cref="Reach"/> of the camera gets its baked per-bone
	/// hitboxes drawn as wire capsules, evaluated at the pose its body is showing this frame and placed on its model.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it shows.</b> The same tracks and the same evaluation the server's hits use
	/// (<see cref="HitboxPoseEvaluator"/>), fed what this client's body is actually playing
	/// (<see cref="CharacterAnimationController.TryGetHitPose"/>). Capsules that sit on the limbs through every gait, swing
	/// and roll are tracks that agree with the model; capsules that drift are the bake, the blend or the arms layer
	/// disagreeing with it. Green is a bone the whole-body clips pose; yellow an arm an arms clip is laid over.
	/// </para>
	/// <para>
	/// Debug only: one line mesh rebuilt each frame while shown, drawn with <c>Sprites/Default</c> (already in the build
	/// for the duel ground and the observer spheres).
	/// </para>
	/// </remarks>
	public sealed class HitboxDebugView : IClientService
	{
		/// <summary>The service id.</summary>
		public const string ServiceId = "staff.hitbox-view";

		/// <summary>How far from the camera a humanoid is drawn, metres.</summary>
		public const float Reach = 40f;

		/// <summary>Segments in each end ring of a capsule.</summary>
		public const int RingSegments = 12;

		/// <summary>Segments in each half arc over a capsule's ends.</summary>
		public const int ArcSegments = 6;

		private static readonly Color32 BodyColor = new Color32(80, 255, 120, 255);
		private static readonly Color32 ArmsColor = new Color32(255, 220, 60, 255);

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Register()
		{
			ClientServices.Register(ServiceId, () => new HitboxDebugView());
		}

		private CoreManager networkManager;
		private bool showing;
		private Mesh mesh;
		private Material material;
		private readonly HitboxCapsule[] capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
		private readonly float[] girths = new float[HitboxTrackSet.MaxHitboxes];
		private readonly List<Vector3> vertices = new List<Vector3>(4096);
		private readonly List<Color32> colors = new List<Color32>(4096);
		private readonly List<int> indices = new List<int>(8192);

		/// <summary>How thick the player made each part of its body, as the server's own hitboxes have it.</summary>
		private float[] Girths(PlayerCharacter player, HitboxTrackSet set)
		{
			player.Build.Girths(set, girths);
			return girths;
		}

		/// <inheritdoc />
		public void Initialize(CoreManager manager)
		{
			networkManager = manager;
			networkManager?.MessageManager.RegisterMessageHandler<HitboxDebugBroadcast>(OnHitboxDebug);
		}

		/// <inheritdoc />
		public void Tick(float deltaTime)
		{
			if (!showing || networkManager == null || !networkManager.TransportManager.IsClientStarted)
			{
				return;
			}
			Camera camera = Camera.main;
			if (camera == null || !EnsureResources())
			{
				return;
			}
			Vector3 eye = camera.transform.position;
			vertices.Clear();
			colors.Clear();
			indices.Clear();
			// Every character this client has, from BaseCharacter's own list.
			foreach (ICharacter character in BaseCharacter.ClientCharacters.Values)
			{
				GameObject characterObject = character != null ? character.GameObject : null;
				if (characterObject == null || (characterObject.transform.position - eye).sqrMagnitude > Reach * Reach ||
					!characterObject.TryGetComponent(out CharacterAnimationController animation) ||
					!animation.TryGetHitPose(out HitPoseKey key, out Transform model, out string modelKey))
				{
					continue;
				}
				HitboxTrackSet set = HitboxTrackLibrary.Resolve(modelKey);
				int count = HitboxPoseEvaluator.Evaluate(set, key, capsules);
				if (count == 0)
				{
					continue;
				}
				HitboxPoseEvaluator.ToWorld(capsules, count, model.localToWorldMatrix, Mathf.Abs(model.lossyScale.y), character is PlayerCharacter player ? Girths(player, set) : null);
				bool armsLaid = key.Arms != HitPoseClip.None && key.ArmsWeight > 0.01f;
				for (int i = 0; i < count; i++)
				{
					HitboxCapsule c = capsules[i];
					bool arm = armsLaid && c.Hitbox >= 0 && c.Hitbox < set.Hitboxes.Length && set.Hitboxes[c.Hitbox].Arm;
					AddCapsule(c.A, c.B, c.Radius, arm ? ArmsColor : BodyColor);
				}
			}
			if (indices.Count == 0)
			{
				return;
			}
			mesh.Clear();
			mesh.SetVertices(vertices);
			mesh.SetColors(colors);
			mesh.SetIndices(indices, MeshTopology.Lines, 0, false);
			mesh.bounds = new Bounds(eye, Vector3.one * (Reach * 4f));
			Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
		}

		/// <inheritdoc />
		public void Clear()
		{
			showing = false;
		}

		/// <inheritdoc />
		public void Shutdown()
		{
			networkManager?.MessageManager.UnregisterMessageHandler<HitboxDebugBroadcast>(OnHitboxDebug);
			networkManager = null;
			showing = false;
			if (mesh != null)
			{
				Object.Destroy(mesh);
				mesh = null;
			}
			if (material != null)
			{
				Object.Destroy(material);
				material = null;
			}
		}

		private void OnHitboxDebug(in MessageContext context, HitboxDebugBroadcast msg)
		{
			showing = msg.Show;
		}

		private bool EnsureResources()
		{
			if (mesh != null && material != null)
			{
				return true;
			}
			Shader shader = Shader.Find("Sprites/Default");
			if (shader == null)
			{
				FishMMO.Logging.Log.Warning("HitboxDebugView", "Sprites/Default is not in this build; the hitboxes cannot be drawn.");
				showing = false;
				return false;
			}
			material = new Material(shader) { name = "Hitbox Debug Lines" };
			mesh = new Mesh { name = "Hitbox Debug Lines" };
			mesh.MarkDynamic();
			mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			return true;
		}

		/// <summary>A wire capsule: a ring round each end, four lines down its sides, and two half arcs over each end.</summary>
		private void AddCapsule(Vector3 a, Vector3 b, float radius, Color32 color)
		{
			Vector3 axis = b - a;
			Vector3 u = axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector3.up;
			Vector3 v = Vector3.Cross(u, Mathf.Abs(u.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			Vector3 w = Vector3.Cross(u, v);
			AddRing(a, v, w, radius, color);
			AddRing(b, v, w, radius, color);
			AddLine(a + v * radius, b + v * radius, color);
			AddLine(a - v * radius, b - v * radius, color);
			AddLine(a + w * radius, b + w * radius, color);
			AddLine(a - w * radius, b - w * radius, color);
			AddArc(b, v, u, radius, color);
			AddArc(b, w, u, radius, color);
			AddArc(a, v, -u, radius, color);
			AddArc(a, w, -u, radius, color);
		}

		private void AddRing(Vector3 center, Vector3 v, Vector3 w, float radius, Color32 color)
		{
			Vector3 previous = center + v * radius;
			for (int s = 1; s <= RingSegments; s++)
			{
				float angle = 2f * Mathf.PI * s / RingSegments;
				Vector3 next = center + (v * Mathf.Cos(angle) + w * Mathf.Sin(angle)) * radius;
				AddLine(previous, next, color);
				previous = next;
			}
		}

		private void AddArc(Vector3 center, Vector3 across, Vector3 outward, float radius, Color32 color)
		{
			Vector3 previous = center + across * radius;
			for (int s = 1; s <= ArcSegments; s++)
			{
				float angle = Mathf.PI * s / ArcSegments;
				Vector3 next = center + (across * Mathf.Cos(angle) + outward * Mathf.Sin(angle)) * radius;
				AddLine(previous, next, color);
				previous = next;
			}
		}

		private void AddLine(Vector3 from, Vector3 to, Color32 color)
		{
			indices.Add(vertices.Count);
			vertices.Add(from);
			colors.Add(color);
			indices.Add(vertices.Count);
			vertices.Add(to);
			colors.Add(color);
		}
	}
}
