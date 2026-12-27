using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// The flames of the torches in characters' hands (<see cref="HeldLight"/>): the sites' torch flame (FishSiteFlames.shader)
	/// standing on each head, one draw for the nearest <see cref="SiteEmbers.MaxSources"/>. They burn upward however the
	/// torch is held.
	/// </summary>
	/// <remarks>
	/// A draw apart from the sites' (<see cref="SiteEmbers"/>): those are found again only every few metres the camera goes,
	/// and these move every frame.
	/// </remarks>
	public static class HeldFlames
	{
		/// <summary>Metres from the camera a flame is drawn to.</summary>
		private const float Reach = 90f;
		/// <summary>The shader's own kind for a torch's head.</summary>
		private const float TorchKind = 4f;

		private static readonly int NightLightsId = Shader.PropertyToID("_FishNightLights");
		private static readonly int WeatherWindId = Shader.PropertyToID("_FishWeatherWind");
		private static readonly int SourcesId = Shader.PropertyToID("_FlameSources");
		private static readonly int StrengthId = Shader.PropertyToID("_FlameStrength");
		private static readonly int WindId = Shader.PropertyToID("_FlameWind");

		private static readonly List<Vector4> near = new List<Vector4>();
		private static readonly Vector4[] sources = new Vector4[SiteEmbers.MaxSources];
		private static readonly Vector4[] strengths = new Vector4[SiteEmbers.MaxSources];
		private static MaterialPropertyBlock block;
		private static Material material;
		private static Mesh mesh;
		private static bool hooked;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Release();
			hooked = false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Hook()
		{
			if (hooked || !Application.isPlaying)
			{
				return;
			}
			hooked = true;
			RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
			Application.quitting += Shutdown;
		}

		private static void Shutdown()
		{
			RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
			hooked = false;
			Release();
		}

		private static void Release()
		{
			if (material != null)
			{
				Object.DestroyImmediate(material);
				material = null;
			}
			if (mesh != null)
			{
				Object.DestroyImmediate(mesh);
				mesh = null;
			}
		}

		private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			if (HeldLight.All.Count > 0 && (camera.cameraType == CameraType.Game || camera.cameraType == CameraType.SceneView))
			{
				Draw(camera);
			}
		}

		/// <summary>Draws the held flames near a camera, in its next render.</summary>
		public static void Draw(Camera camera)
		{
			// Only where the world is drawn: the portrait of the equipment window has a camera of its own, and no fire.
			if ((camera.cullingMask & 1) == 0)
			{
				return;
			}
			Vector3 eye = camera.transform.position;
			near.Clear();
			IReadOnlyList<HeldLight> all = HeldLight.All;
			for (int i = 0; i < all.Count; i++)
			{
				if (all[i] != null && all[i].HasFlame)
				{
					Vector3 flame = all[i].Flame;
					float away = (flame - eye).sqrMagnitude;
					if (away < Reach * Reach)
					{
						near.Add(new Vector4(flame.x, flame.y, flame.z, away));
					}
				}
			}
			if (near.Count == 0)
			{
				return;
			}
			AmbientLifeRenderProfile profile = AmbientLifeRenderProfile.Active;
			Shader shader = profile != null && profile.SiteFlamesShader != null ? profile.SiteFlamesShader : ShaderLookup.Find(SiteEmbers.FlamesShaderName);
			if (shader == null)
			{
				return;
			}
			if (near.Count > sources.Length)
			{
				near.Sort((a, b) => a.w.CompareTo(b.w));
			}
			var bounds = new Bounds(near[0], Vector3.one);
			for (int i = 0; i < sources.Length; i++)
			{
				if (i >= near.Count)
				{
					sources[i] = strengths[i] = Vector4.zero;
					continue;
				}
				Vector4 at = near[i];
				sources[i] = new Vector4(at.x, at.y, at.z, TorchKind);
				strengths[i] = new Vector4(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Reach * 0.7f, Reach, Mathf.Sqrt(at.w))), 0.8f, 0f, 0f);
				bounds.Encapsulate(new Bounds(at, Vector3.one * 2f));
			}
			if (material == null || material.shader != shader)
			{
				if (material != null)
				{
					Object.DestroyImmediate(material);
				}
				material = new Material(shader) { name = "Held Flames", hideFlags = HideFlags.HideAndDontSave };
			}
			if (mesh == null)
			{
				mesh = PrecipitationField.BuildMesh(SiteEmbers.Flames, 61211);
				mesh.name = "Held Flames";
			}
			// Its own arrays in a property block: the sites' flames, drawn for the same camera, have theirs in the globals.
			block ??= new MaterialPropertyBlock();
			block.SetVectorArray(SourcesId, sources);
			block.SetVectorArray(StrengthId, strengths);
			Vector4 wind = Shader.GetGlobalVector(WeatherWindId);
			float speed = wind.z * 30f * 0.35f;
			material.SetVector(WindId, new Vector4(wind.x * speed, Mathf.Clamp01(Shader.GetGlobalFloat(NightLightsId)), wind.y * speed, 0f));
			var rp = new RenderParams(material)
			{
				camera = camera,
				matProps = block,
				shadowCastingMode = ShadowCastingMode.Off,
				receiveShadows = false,
				layer = camera.gameObject.layer,
				worldBounds = bounds,
			};
			Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
		}
	}
}
