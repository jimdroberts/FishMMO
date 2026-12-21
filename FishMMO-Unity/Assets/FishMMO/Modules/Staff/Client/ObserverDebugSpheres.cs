using System.Collections.Generic;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// Draws the <c>/gm observer</c> debug spheres: one wire sphere (great circles and latitude rings over a faint shell)
	/// per distance the server sent, centred on the local character and following it.
	/// </summary>
	/// <remarks>
	/// Debug only: drawn for the game master who asked, from distances the server read from its own observer conditions
	/// and parking settings. Leaving the scene (or logging out) removes them; run the command again to bring them back.
	/// Uses <c>Sprites/Default</c>, the shader the duel ground and staff test regions already draw with, so nothing new has
	/// to be shipped in the client build.
	/// </remarks>
	public sealed class ObserverDebugSpheres : IClientService
	{
		/// <summary>The service id.</summary>
		public const string ServiceId = "staff.observer-spheres";

		/// <summary>Great circles through the poles, evenly turned.</summary>
		public const int GreatCircles = 8;

		/// <summary>Latitudes of the rings, in degrees.</summary>
		private static readonly float[] Latitudes = { -60f, -30f, 0f, 30f, 60f };

		/// <summary>Points per ring.</summary>
		public const int Segments = 96;

		/// <summary>The shell's opacity: enough to see the surface edge-on, little enough not to tint the view from inside.</summary>
		public const float ShellAlpha = 0.035f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Register()
		{
			ClientServices.Register(ServiceId, () => new ObserverDebugSpheres());
		}

		private CoreManager networkManager;
		private IPlayerCharacter localCharacter;
		private GameObject root;
		private readonly List<Object> owned = new List<Object>();

		/// <inheritdoc />
		public void Initialize(CoreManager manager)
		{
			networkManager = manager;
			networkManager?.MessageManager.RegisterMessageHandler<ObserverDebugBroadcast>(OnObserverDebug);
			IPlayerCharacter.OnStartLocalClient += OnLocalCharacterStarted;
			IPlayerCharacter.OnStopLocalClient += OnLocalCharacterStopped;
		}

		/// <inheritdoc />
		public void Tick(float deltaTime)
		{
			if (root == null)
			{
				return;
			}
			Transform body = localCharacter != null ? localCharacter.Transform : null;
			if (body == null)
			{
				Remove();
				return;
			}
			root.transform.position = body.position;
		}

		/// <inheritdoc />
		public void Clear()
		{
			Remove();
		}

		/// <inheritdoc />
		public void Shutdown()
		{
			networkManager?.MessageManager.UnregisterMessageHandler<ObserverDebugBroadcast>(OnObserverDebug);
			IPlayerCharacter.OnStartLocalClient -= OnLocalCharacterStarted;
			IPlayerCharacter.OnStopLocalClient -= OnLocalCharacterStopped;
			Remove();
			localCharacter = null;
			networkManager = null;
		}

		private void OnLocalCharacterStarted(IPlayerCharacter character) => localCharacter = character;

		private void OnLocalCharacterStopped(IPlayerCharacter character)
		{
			if (ReferenceEquals(localCharacter, character))
			{
				localCharacter = null;
				Remove();
			}
		}

		private void OnObserverDebug(in MessageContext context, ObserverDebugBroadcast msg)
		{
			Remove();
			if (!msg.Show || msg.Radii == null || localCharacter == null || localCharacter.Transform == null)
			{
				return;
			}
			Shader shader = Shader.Find("Sprites/Default");
			if (shader == null)
			{
				FishMMO.Logging.Log.Warning("ObserverDebugSpheres", "Sprites/Default is not in this build; the observer spheres cannot be drawn.");
				return;
			}

			root = new GameObject("Observer Debug Spheres");
			root.transform.position = localCharacter.Transform.position;
			Mesh shell = BuildShellMesh(32, 16);
			owned.Add(shell);
			for (int i = 0; i < msg.Radii.Length; i++)
			{
				Color color = Unpack(msg.Colors != null && i < msg.Colors.Length ? msg.Colors[i] : 0xFFFFFFFFu);
				AddSphere(root.transform, shader, shell, msg.Radii[i], color);
			}
		}

		private void AddSphere(Transform parent, Shader shader, Mesh shell, float radius, Color color)
		{
			if (!(radius > 0f))
			{
				return;
			}
			var sphere = new GameObject($"Sphere {radius:F0} m");
			sphere.transform.SetParent(parent, false);

			Color lineColor = new Color(color.r, color.g, color.b, 0.85f);
			var lineMaterial = new Material(shader) { name = "Observer Sphere Lines", color = lineColor };
			owned.Add(lineMaterial);
			float width = Mathf.Max(0.15f, radius * 0.0025f);

			// Great circles through the poles: ring points (cos a, sin a, 0) turned about the vertical axis.
			for (int g = 0; g < GreatCircles; g++)
			{
				Quaternion turn = Quaternion.Euler(0f, 180f * g / GreatCircles, 0f);
				var points = new Vector3[Segments];
				for (int s = 0; s < Segments; s++)
				{
					float a = 2f * Mathf.PI * s / Segments;
					points[s] = turn * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
				}
				AddRing(sphere.transform, lineMaterial, points, width);
			}
			// Latitude rings, the equator on the ground plane through the character.
			for (int l = 0; l < Latitudes.Length; l++)
			{
				float lat = Latitudes[l] * Mathf.Deg2Rad;
				float y = Mathf.Sin(lat) * radius, r = Mathf.Cos(lat) * radius;
				var points = new Vector3[Segments];
				for (int s = 0; s < Segments; s++)
				{
					float a = 2f * Mathf.PI * s / Segments;
					points[s] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
				}
				AddRing(sphere.transform, lineMaterial, points, Latitudes[l] == 0f ? width * 2f : width);
			}

			var shellObject = new GameObject("Shell");
			shellObject.transform.SetParent(sphere.transform, false);
			shellObject.transform.localScale = Vector3.one * radius;
			shellObject.AddComponent<MeshFilter>().sharedMesh = shell;
			var shellRenderer = shellObject.AddComponent<MeshRenderer>();
			var shellMaterial = new Material(shader) { name = "Observer Sphere Shell", color = new Color(color.r, color.g, color.b, ShellAlpha) };
			owned.Add(shellMaterial);
			shellRenderer.sharedMaterial = shellMaterial;
			shellRenderer.shadowCastingMode = ShadowCastingMode.Off;
			shellRenderer.receiveShadows = false;
		}

		private static void AddRing(Transform parent, Material material, Vector3[] points, float width)
		{
			var child = new GameObject("Ring");
			child.transform.SetParent(parent, false);
			LineRenderer line = child.AddComponent<LineRenderer>();
			line.useWorldSpace = false;
			line.loop = true;
			line.positionCount = points.Length;
			line.SetPositions(points);
			line.widthMultiplier = width;
			line.sharedMaterial = material;
			line.startColor = material.color;
			line.endColor = material.color;
			line.shadowCastingMode = ShadowCastingMode.Off;
			line.receiveShadows = false;
		}

		/// <summary>A unit UV sphere, built here rather than loaded, so no asset is needed.</summary>
		private static Mesh BuildShellMesh(int longitudes, int latitudes)
		{
			var vertices = new List<Vector3>((longitudes + 1) * (latitudes + 1));
			var triangles = new List<int>(longitudes * latitudes * 6);
			for (int la = 0; la <= latitudes; la++)
			{
				float theta = Mathf.PI * la / latitudes;
				for (int lo = 0; lo <= longitudes; lo++)
				{
					float phi = 2f * Mathf.PI * lo / longitudes;
					vertices.Add(new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)));
				}
			}
			for (int la = 0; la < latitudes; la++)
			{
				for (int lo = 0; lo < longitudes; lo++)
				{
					int a = la * (longitudes + 1) + lo, b = a + longitudes + 1;
					triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
					triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
				}
			}
			var mesh = new Mesh { name = "Observer Sphere Shell" };
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			// A sphere around the camera is always on screen; never let it be culled away.
			mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
			return mesh;
		}

		private void Remove()
		{
			if (root != null)
			{
				Object.Destroy(root);
				root = null;
			}
			for (int i = 0; i < owned.Count; i++)
			{
				if (owned[i] != null)
				{
					Object.Destroy(owned[i]);
				}
			}
			owned.Clear();
		}

		/// <summary>Unpacks RGBA with red in the highest byte, as the server packs it.</summary>
		public static Color Unpack(uint packed) =>
			new Color32((byte)(packed >> 24), (byte)(packed >> 16), (byte)(packed >> 8), (byte)packed);
	}
}
