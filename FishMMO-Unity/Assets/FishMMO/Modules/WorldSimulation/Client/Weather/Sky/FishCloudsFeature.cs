using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using FishMMO.Shared.Weather;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// Draws the volumetric clouds: a raymarch at a fraction of the screen, rebuilt against the frames
	/// before it, then composited over the sky and behind the world.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The clouds are a volume, not a picture painted on the sky. Everything about their shape,
	/// place and lighting comes from the globals <see cref="SkySystem"/> sets each frame, so this
	/// feature only has to march them: it owns the buffers and the order, nothing else.
	/// </para>
	/// <para>
	/// One system on every tier, scaled: the resolution, the number of steps, the detail, the
	/// temporal blend and how finely the result is rebuilt all come from the quality tier, so a browser
	/// and a desktop draw the same sky at different costs. The pass asks for the depth texture itself,
	/// so no pipeline asset has to be changed for it.
	/// </para>
	/// <para>
	/// The march's resolution is what it costs, not what it shows. Each frame its rays look through
	/// a different one of sixteen places inside their texels, and the steadying — a temporal upsampler
	/// (FishCloudResolve.hlsl: a tent over the texels' true places, the history carried with each
	/// cloud's own band drift, variance-clipped to this frame's neighbourhood, a moving average over
	/// sixteen frames) — averages those places into the rebuilt buffer, so the march's grid never shows.
	/// The march writes a second, small target for it: each texel's mean cloud distance and its bands'
	/// mean wind gain (<see cref="CloudPass.MotionFormat"/>). What the steadying costs is memory: each
	/// camera keeps two half-float buffers of clouds and two of weights at the rebuilt size — twenty
	/// bytes a pixel, about 41 MB at 1920×1080 and 74 MB at 2560×1440, which is also where it stops
	/// growing (<see cref="CloudPass.MaxHistoryPixels"/>).
	/// </para>
	/// <para>
	/// <b>Where the GPU time goes, and the two ways the steadying runs.</b> The steadying reads 34
	/// textures for every pixel it rebuilds whatever the tier, which on the cheapest tier costs about as
	/// much as the march it steadies. Where the platform runs compute kernels well
	/// (<see cref="ComputeResolveSupported"/>) it runs as <c>FishCloudResolve.compute</c>, which loads
	/// the marched texels an 8×8 group of pixels shares once into groupshared memory (about 8 reads a
	/// pixel instead of 34) and writes clear air outright where nothing but clear air was marched; the
	/// same arithmetic stays as pass 1 of the cloud shader for everywhere else. Both skip a pixel whose
	/// own ray ends below the lowest cloud there can be. And a tier may rebuild at less than the
	/// screen (<see cref="WeatherTierSettings.CloudHistoryScale"/>): Performant does, at about two thirds, and the
	/// composite's depth-weighted taps bring it the rest of the way.
	/// </para>
	/// </remarks>
	[System.Serializable]
	public class FishCloudsFeature : ModuleRenderFeature
	{
		public const string ShaderName = "Hidden/FishMMO/Weather/Clouds";
		/// <summary>The Scene view's march, as a share of the tier's across: half, a quarter of the rays.</summary>
		public const float SceneViewShare = 0.5f;

		// The composite's softening (an edge-aware Gaussian over the rebuilt buffer, in screen pixels) is
		// the profile's now: VolumetricCloudDiagnostics.BlurPixels (5), and the player's ClientCloudSettings.Blur — see its remarks.

		public const string ResolveComputeName = "FishCloudResolve";
		public const string WeatherMapComputeName = "FishWeatherMap";

		[Tooltip("The cloud shader's material. Left empty, the feature finds the shader itself.")]
		public Material CloudMaterial;

		[Tooltip("The steadying as a compute kernel (FishCloudResolve.compute). Left empty, the feature finds it by name in the editor; a build needs it assigned. Without it the shader's own pass does the same work.")]
		public ComputeShader ResolveCompute;

		[Tooltip("The storms' weather map laid down on the GPU (FishWeatherMap.compute). Left empty, the feature finds it by name in the editor; a build needs it assigned. Without it the map is rasterised on the CPU.")]
		public ComputeShader WeatherMapCompute;

		private CloudPass pass;

		/// <summary>
		/// Lets the compute kernels run where the platform supports them. A switch for the probes, which
		/// render the same frame both ways to compare them; nothing in the game turns it off.
		/// </summary>
		public static bool AllowCompute = true;

		/// <summary>
		/// Lets the compute kernels run on WebGPU. Off until a WebGPU build has been seen to draw them.
		/// </summary>
		/// <remarks>
		/// WebGPU compiles a kernel through GLSL to WGSL, where a storage texture has to name its texel
		/// format and may only be written, not read, unless it is one of the 32-bit single-channel
		/// formats. These kernels only write their targets and read everything else as ordinary
		/// textures, and they write the same float4-into-half-float targets the froxel fog already does
		/// (FishVolumetricFog.compute) — so if the fog draws on WebGPU these will too. Until that has
		/// been seen on a WebGPU build the fragment pass and the CPU raster, which are known to work
		/// there, do the job: a slower sky is better than none on the platform the game is first for.
		/// </remarks>
		public static bool ComputeOnWebGPU = false;

		/// <summary>
		/// The storms' weather-map kernel, for <see cref="WeatherMap"/>; null where it cannot run, and
		/// the map is rasterised on the CPU.
		/// </summary>
		public static ComputeShader WeatherMapShader => ComputeAllowed ? weatherMapShader : null;
		private static ComputeShader weatherMapShader;

		/// <summary>
		/// Whether this machine runs these compute kernels at all: compute shaders, a graphics API they are
		/// proven on, and half-float targets a kernel can write.
		/// </summary>
		/// <remarks>
		/// OpenGL and OpenGL ES are left to the fragment pass: WebGL has no compute at all, and GLES's
		/// image formats are fixed at compile time from the declared type, which for a float4 is 32-bit —
		/// not the half-float targets these write. Nothing this project ships runs compute on either.
		/// </remarks>
		public static bool ComputeAllowed
		{
			get
			{
				if (!AllowCompute || !SystemInfo.supportsComputeShaders)
				{
					return false;
				}
				switch (SystemInfo.graphicsDeviceType)
				{
					case GraphicsDeviceType.OpenGLCore:
					case GraphicsDeviceType.OpenGLES3:
					case GraphicsDeviceType.Null:
						return false;
					case GraphicsDeviceType.WebGPU:
						if (!ComputeOnWebGPU)
						{
							return false;
						}
						break;
				}
				return SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.LoadStore);
			}
		}

		/// <summary>Whether the steadying runs as a compute kernel on this machine (<see cref="ComputeAllowed"/>, and a weight format it can write).</summary>
		public static bool ComputeResolveSupported => ComputeAllowed && CloudPass.WeightFormat(true) != GraphicsFormat.None;

		/// <summary>
		/// The cloud buffer the last frame ended with: rgb scattered light, a transmittance (1 clear
		/// sky, 0 solid cloud), at the rebuilt resolution. A game camera's, when one has drawn —
		/// in the editor the Scene view draws too, and it is the game's sky that is being measured.
		/// The probe reads coverage off this instead of guessing it from pixel colours, which glare
		/// and sunlit tops both fool.
		/// </summary>
		public static Texture LastCloudBuffer => lastPass != null ? lastPass.LastBuffer : null;
		private static CloudPass lastPass;

		/// <summary>Whether the last frame's steadying ran as the compute kernel, for the probes to report.</summary>
		public static bool LastResolvedByCompute => lastPass != null && lastPass.LastByCompute;

		/// <summary>
		/// How far the light shafts reach across the frame, in screen heights (the gather's <c>_FishGodRayParams.z</c>). An
		/// eclipse's rays belong around the body, not across the whole sky, so they reach a shorter way — what they rake
		/// around is the silhouette itself.
		/// </summary>
		public static float GodRayReach(SkySystem sky) => sky.GodRayEclipse > 0.02f ? 0.35f : 0.9f;

		/// <summary>
		/// Whether the light shafts' gather (FishClouds pass 4, CloudGodRays) can find anything at any pixel of the frame.
		/// It returns nothing where the light stands behind the camera (clip w ≤ 0), where the light stands so far outside
		/// the frame that its fade (<c>framed</c>, gone at 0.6 of a screen height) is spent, and where a pixel is farther
		/// from the light than the reach (<c>spread</c> ≥ 1) — and no pixel is nearer the light than the frame's nearest
		/// edge. With nothing gathered the composite (pass 5) writes (0, 0, 0, 1) through Blend One SrcAlpha, Zero One:
		/// the frame unchanged. So when this is false neither pass is drawn, and the frame is the same.
		/// </summary>
		/// <remarks>
		/// Worked out as the shader works it, with room to spare: the GPU's floats need not land where these do at the
		/// edge, so the light must be clearly behind (w under −1000 of the 10⁶ m point the shader projects) or clearly
		/// outside the fade or the reach (by 2 % and a hundredth of a screen) before the passes are left out.
		/// <paramref name="aspect"/> is the narrowest the shader may take the frame to be: a narrower one brings the
		/// light nearer, so it only ever draws more.
		/// </remarks>
		public static bool GodRaysReachFrame(Matrix4x4 viewProjection, Vector3 camera, Vector3 toLight, float reach, float aspect)
		{
			var far = new Vector4(camera.x + toLight.x * 1e6f, camera.y + toLight.y * 1e6f, camera.z + toLight.z * 1e6f, 1f);
			Vector4 clip = viewProjection * far;
			if (clip.w < -1000f)
			{
				return false;
			}
			if (clip.w <= 1000f)
			{
				// Near the edge of behind: whatever the GPU's sign, the light is a thousand screens out, but leave it be.
				return true;
			}
			float lx = clip.x / clip.w * 0.5f + 0.5f;
			float ly = clip.y / clip.w * 0.5f + 0.5f;
			float outX = Mathf.Max(0f, Mathf.Max(-lx, lx - 1f)) * Mathf.Max(0f, aspect);
			float outY = Mathf.Max(0f, Mathf.Max(-ly, ly - 1f));
			float outside = Mathf.Sqrt(outX * outX + outY * outY);
			float gone = Mathf.Min(0.6f, reach) * 1.02f + 0.01f;
			return outside < gone;
		}

		/// <summary>
		/// The reconstruction options under trial (issue #238: "the towers look very spotty"), all off
		/// by default, and off is the rendering exactly as it was. Set by the probes from
		/// <c>FISHMMO_CLOUD_OPTIONS</c> so each can be rendered alone and together; nothing in the game
		/// sets it, and product code reads no environment. See <see cref="CloudOptions"/>.
		/// </summary>
		public static CloudOptions Options;

		/// <summary>
		/// Option B's narrow kernel's width, in pixels of the rebuilt buffer, which its halo was measured
		/// from (<see cref="CloudOptions.BlurSigma2"/>). Option B is no longer read by the steadying.
		/// </summary>
		public const float SampleSigmaPixels = 0.55f;

		/// <summary>Places inside a texel the march cycles through.</summary>
		public const int SubPixelPlaces = 16;

		/// <summary>
		/// The fewest frames a settled pixel averages over (<c>_FishCloudTemporal.x</c>): its moving average
		/// takes each new frame as one part in this many (α = 1/16). A whole cycle of the
		/// <see cref="SubPixelPlaces"/> places, so they average into the picture rather than shimmer through
		/// it, and with them the rays' phases (<see cref="CloudOptions.JitterPhase"/>). MEASURED on a CPU
		/// copy (four pixels a texel, noise of 0.03 on every ray, 128 frames): 0.0038 of it left. The
		/// profile's <c>TemporalBlend</c> may ask for longer (a blend b is b / (1 − b) frames), never shorter.
		/// </summary>
		public const float SettledFrames = SubPixelPlaces;

		/// <summary>The places a side: a texel's <see cref="SubPixelPlaces"/> places are its four-by-four cells.</summary>
		public const int SubPixelSide = 4;

		/// <summary>
		/// Which of the <see cref="SubPixelPlaces"/> places inside its texel the march looks through on
		/// <paramref name="frame"/>, 0-based (<see cref="SubPixelPlace"/> says where it is), the order
		/// turned on by one every 64 frames (the ray jitter's own period) so a place never keeps the same
		/// few ray phases.
		/// </summary>
		public static int SubPixelSlot(int frame) => (frame + frame / 64) % SubPixelPlaces;

		/// <summary>
		/// The 4 × 4 Bayer (ordered-dither) matrix: the frame, within a cycle, on which each cell of a texel
		/// is looked through, row by row (Bayer, "An optimum method for two-level rendition of
		/// continuous-tone pictures", 1973). Consecutive frames land as far apart as a four-by-four grid
		/// allows — the first four on the four corners of a two-by-two, the next four between them — so
		/// any run of frames after a reset is already spread over the texel. It is the order Horizon Zero
		/// Dawn's clouds update one pixel in sixteen by (Schneider, "The Real-time Volumetric Cloudscapes of
		/// Horizon Zero Dawn", SIGGRAPH 2015).
		/// </summary>
		private static readonly int[] BayerFrames = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

		/// <summary>
		/// Where place <paramref name="slot"/> is inside its texel, in texels either side of the middle
		/// (-0.5..0.5): the middle of the four-by-four cell the Bayer order gives that frame of the cycle.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The cells' middles: a stratified cover of the texel, one place in each sixteenth, so the
		/// steadying's tent averaged over one cycle is the tent convolved with the sky and nothing of the
		/// grid is left. On a tier that rebuilds at four pixels a texel
		/// (<see cref="CloudTierSettings.AutoPixelsPerTexel"/>) they are also the texel's sixteen pixels'
		/// middles, so every pixel is looked through once a cycle by the ray a full-resolution march
		/// would cast for it. The sixteen Halton (2, 3) places used formerly left two pixels of
		/// every sixteen never looked through (two others twice).
		/// </para>
		/// <para>
		/// Where a texel spans fewer pixels (3⅓ on High, where the rebuild meets the screen), the cells are
		/// narrower than a pixel and every pixel still holds at least one of them.
		/// </para>
		/// </remarks>
		public static Vector2 SubPixelPlace(int slot)
		{
			int cell = System.Array.IndexOf(BayerFrames, ((slot % SubPixelPlaces) + SubPixelPlaces) % SubPixelPlaces);
			int x = cell % SubPixelSide;
			int y = cell / SubPixelSide;
			return new Vector2((x + 0.5f) / SubPixelSide - 0.5f, (y + 0.5f) / SubPixelSide - 0.5f);
		}

		/// <summary>
		/// Marched texels across <paramref name="rebuilt"/> pixels for a tier that asked for
		/// <paramref name="asked"/>: never fewer than one for every <see cref="SubPixelSide"/> pixels, so
		/// each pixel holds a place of its own (<see cref="SubPixelPlace"/>), and never fewer than 16.
		/// </summary>
		public static int MarchTexelsFor(int rebuilt, int asked) =>
			Mathf.Max(Mathf.Max(16, asked), (rebuilt + SubPixelSide - 1) / SubPixelSide);

		/// <summary>
		/// Rebuilt pixels to a marched texel on the last game camera drawn: 4 on a tier that leaves the
		/// rebuild to the renderer. Option C's floor is in marched texels while the march's detail cone is
		/// now a rebuilt pixel's (<see cref="CloudOptions.DetailConeShare"/>), and this converts one to the
		/// other. Before any camera has drawn, the renderer's own choice.
		/// </summary>
		public static float PixelsPerMarchedTexel { get; private set; } = CloudTierSettings.AutoPixelsPerTexel;

		public override void Create()
		{
			pass = new CloudPass
			{
				// After the skybox and the opaque world, before transparents: the clouds sit behind
				// anything on the ground and in front of the sky.
				renderPassEvent = RenderPassEvent.BeforeRenderingTransparents,
			};
			pass.ConfigureInput(ScriptableRenderPassInput.Depth);
			ResolveCompute = FindCompute(ResolveCompute, ResolveComputeName);
			WeatherMapCompute = FindCompute(WeatherMapCompute, WeatherMapComputeName);
			if (WeatherMapCompute != null)
			{
				weatherMapShader = WeatherMapCompute;
			}
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			// The world's shared passes (depth pyramid, cascade culling, light table, shadow cache) are FishWorldPassesFeature's,
			// on every renderer; this feature draws the clouds only.
			Material material = Resolve();
			if (material == null || !SkySystem.CloudsReady || !SkySystem.DrawClouds)
			{
				return;
			}
			if (renderingData.cameraData.cameraType != CameraType.Game && renderingData.cameraData.cameraType != CameraType.SceneView)
			{
				return;
			}
			// The Scene view draws the clouds only with its Fog effect on, as URP's own fog does: in play
			// mode a visible Scene view repaints every frame, and it was paying for the whole march a
			// second time behind the game view.
			if (renderingData.cameraData.cameraType == CameraType.SceneView && !CoreUtils.IsSceneViewFogEnabled(renderingData.cameraData.camera))
			{
				return;
			}
			/* Under the sea nothing of the sky reaches the eye (the water's own volume draws what is above): the whole
			 * march was being paid for behind it, 27 ms of a 42 ms frame at 2560×1440 on High (ScenePerfProbe). */
			if (SurfaceWater.IsUnder(renderingData.cameraData.camera.transform.position))
			{
				return;
			}
			pass.Setup(material, ResolveCompute);
			lastPass = pass;
			renderer.EnqueuePass(pass);
		}

		private Material Resolve()
		{
			if (CloudMaterial != null)
			{
				return CloudMaterial;
			}
			Shader shader = ShaderLookup.Find(ShaderName);
			if (shader == null)
			{
				return null;
			}
			CloudMaterial = CoreUtils.CreateEngineMaterial(shader);
			return CloudMaterial;
		}

		/// <summary>A compute shader as assigned, or found by name in the editor; a build must have it assigned.</summary>
		private static ComputeShader FindCompute(ComputeShader assigned, string name)
		{
			if (assigned != null)
			{
				return assigned;
			}
			#if UNITY_EDITOR
			foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"{name} t:ComputeShader"))
			{
				string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
				if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
				{
					return UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(path);
				}
			}
			#endif
			return null;
		}

		protected override void Dispose(bool disposing)
		{
			pass?.Dispose();
			pass = null;
		}

		/// <summary>
		/// Height above the sea over a curved world of this radius, m: FishCloudAltitude's form
		/// (FishCloudVolume.hlsl), which never subtracts two planet-sized numbers —
		/// |p − c|² − R² = p·p + 2R·p.y, and h = that / (R + √(R² + that)).
		/// </summary>
		public static double AltitudeOver(Vector3 position, double radius)
		{
			double over = (double)position.x * position.x + (double)position.y * position.y + (double)position.z * position.z
				+ 2.0 * radius * position.y;
			return over / (radius + System.Math.Sqrt(System.Math.Max(0.0, radius * radius + over)));
		}

		/// <summary>The march, the steadying and the composite, in one pass object.</summary>
		/// <summary>Probe: the far band always marches this slice (0-3), to time each; -1 as shipped, in turn.</summary>
		public static int FarSliceOverride = -1;
		/// <summary>Where the far band's second and third slices begin, as multiples of its start (the probe tunes them).</summary>
		public static float FarSplitA = 1.5f, FarSplitB = 2.4f;

		/// <summary>The far imposter (VolumetricCloudSettings.FarImposter) for this session; the probe turns it off for A/Bs.</summary>
		public static bool FarImposterEnabled = true;

		/// <summary>Where the imposter's second and third layers begin, as multiples of its start (the probe tunes them).</summary>
		public static float ImposterSplitA = 1.8f, ImposterSplitB = 3.0f;

		/// <summary>
		/// Whether each of the imposter's first two layers is reprojected at the harmonic mean of its ends rather than its
		/// middle (the probe's A/B). A cloud d metres off seen from a camera that has moved Δ since the panorama's moment is
		/// turned by Δ/d, and the layer turns all of its cloud by Δ/D: the harmonic mean evens the worst error between the
		/// layer's near and far ends (for a layer from 1 to 1.8 times its start, ±0.22 Δ/start against +0.29 at the middle),
		/// which is what limits how near the imposter can begin while the camera moves.
		/// </summary>
		public static bool ImposterHarmonicDepths = false;

		/// <summary>How many sweeps apart the imposter marches the directions off the view (1: every sweep; 4 as shipped).
		/// Carried between marches, a direction's cloud is reprojected at its layer's one distance every sweep, so what the
		/// camera turns to after flying straight has gathered that many sweeps' parallax.</summary>
		public static int ImposterOffViewEvery = 4;

		/// <summary>The most a moving camera hurries the imposter's refresh (FarImposterMoveMetres): this many sweeps in the time of one.</summary>
		public static float ImposterMaxHurry = 4f;

		/// <summary>
		/// Where a cloud ray's full march ends and the far tail begins, metres: the profile's Full March Metres, never
		/// nearer than 1 km past the far band's second slice (<paramref name="band"/> × FarSplitB). Not the camera's far
		/// plane, which the scene backdrop raises to 20 km to draw the horizon ring.
		/// </summary>
		public static float FullMarchFor(SkySystem sky, float band) => Mathf.Max(band * FarSplitB + 1000f, sky.CloudFullMarchMetres);

		private sealed class CloudPass : ScriptableRenderPass
		{
			private const string MarchName = "Fish Clouds (march)";
			private const string FarBandName = "Fish Clouds (far band)";
			/// <summary>The far band's slices by distance, one marched a frame.</summary>
			public const int FarSlices = 4;
			/// <summary>Off: one band, the whole ray marched every frame (the probe's A/B).</summary>
			public static bool FarBandEnabled = true;
			private const string ImposterRefreshName = "Fish Clouds (far imposter refresh)";
			private const string ImposterName = "Fish Clouds (far imposter)";

			private const string TemporalName = "Fish Clouds (steady)";
			private const string TemporalComputeName = "Fish Clouds (steady, compute)";
			private const string CompositeName = "Fish Clouds (composite)";
			private const string RayName = "Fish Clouds (god rays)";
			private const string RayCompositeName = "Fish Clouds (god rays composite)";

			/// <summary>
			/// The most pixels a camera's rebuilt clouds are kept at. Up to 2560×1440 that is the
			/// screen itself; past it (a 4K display) the buffer is scaled down to this many and the
			/// composite scales it back up with its depth-weighted taps. Twenty bytes a pixel is 74 MB
			/// here and would be 166 MB at 3840×2160, for detail a march at a fraction of the
			/// screen does not have in the first place.
			/// </summary>
			public const int MaxHistoryPixels = 2560 * 1440;

			/// <summary>
			/// How far, in metres, a camera may move in one frame before its history is thrown away.
			/// Further than that it has been put somewhere, not moved there — a teleport, a cut, a
			/// probe setting up its next shot — and what the last frame saw is somewhere else's sky.
			/// Turning needs no such rule: a turned camera's history is carried across exactly, and
			/// what comes into view is new to it either way.
			/// </summary>
			private const float CutDistance = 100f;

			/// <summary>
			/// How far, in metres, the air may carry the clouds in one frame before the history is
			/// thrown away. The World Sim bed's fast clock moves them a kilometre and a half a second;
			/// further than this in a frame is the clock being set, not run, and the history is of
			/// another sky.
			/// </summary>
			private const float MaxDriftStep = 20000f;

			/// <summary>
			/// Seconds a camera may go undrawn before its buffers are let go. Generous on purpose: in
			/// the editor the Scene view draws only when something changes, and each time its history
			/// is let go it has to build up again.
			/// </summary>
			private const float ForgetAfterSeconds = 120f;

			/// <summary>Places inside a texel the march cycles through.</summary>
			private const int SubPixelCycle = SubPixelPlaces;

			private static readonly int InverseVPId = Shader.PropertyToID("_FishCloudInverseVP");
			private static readonly int PreviousVPId = Shader.PropertyToID("_FishCloudPreviousVP");
			private static readonly int MarchParamsId = Shader.PropertyToID("_FishCloudMarchParams");
			private static readonly int FarTailId = Shader.PropertyToID("_FishCloudFarTail");
			private static readonly int LodParamsId = Shader.PropertyToID("_FishCloudLodParams");
			/// <summary>The imposter panorama's texel as an angle: √(4π) / size radians (an octahedral sphere's mean texel), its march's pixel cone.</summary>
			private static readonly int ImposterConeId = Shader.PropertyToID("_FishCloudImposterCone");
			private static readonly int TemporalId = Shader.PropertyToID("_FishCloudTemporal");
			private static readonly int JitterId = Shader.PropertyToID("_FishCloudJitter");
			private static readonly int UpsampleId = Shader.PropertyToID("_FishCloudUpsample");
			private static readonly int MotionId = Shader.PropertyToID("_FishCloudMotion");
			private static readonly int CompositeId = Shader.PropertyToID("_FishCloudComposite");
			private static readonly int CurrentId = Shader.PropertyToID("_FishCloudCurrent");
			private static readonly int CurrentMotionId = Shader.PropertyToID("_FishCloudCurrentMotion");
			private static readonly int HistoryId = Shader.PropertyToID("_FishCloudHistory");
			private static readonly int HistoryWeightId = Shader.PropertyToID("_FishCloudHistoryWeight");
			private static readonly int BufferId = Shader.PropertyToID("_FishCloudBuffer");
			private static readonly int CompositeMotionId = Shader.PropertyToID("_FishCloudCompositeMotion");
			/// <summary>The march's last distances, kept past the frame's passes for the water (FishWaterFog.hlsl).</summary>
			private static readonly int DistanceId = Shader.PropertyToID("_FishCloudDistance");
			private static readonly int ScreenId = Shader.PropertyToID("_FishCloudScreen");
			private static readonly int BufferTexelId = Shader.PropertyToID("_FishCloudBufferTexel");
			private static readonly int RaySourceId = Shader.PropertyToID("_FishGodRaySource");
			private static readonly int RayBufferId = Shader.PropertyToID("_FishGodRayBuffer");
			private static readonly int RayCloudsId = Shader.PropertyToID("_FishGodRayClouds");
			private static readonly int RayDirId = Shader.PropertyToID("_FishGodRayDir");
			private static readonly int RayParamsId = Shader.PropertyToID("_FishGodRayParams");
			private static readonly int RayColorId = Shader.PropertyToID("_FishGodRayColor");
			private static readonly int RayMaskId = Shader.PropertyToID("_FishGodRayMask");
			private static readonly int RayVPId = Shader.PropertyToID("_FishGodRayVP");
			private static readonly int RayAirId = Shader.PropertyToID("_FishGodRayAir");
			private static readonly int RayLaneId = Shader.PropertyToID("_FishGodRayLane");
			private static readonly int ResolveShellId = Shader.PropertyToID("_FishCloudResolveShell");
			private static readonly int ResolveCameraId = Shader.PropertyToID("_FishCloudResolveCamera");
			private static readonly int ResolveForwardId = Shader.PropertyToID("_FishCloudResolveForward");
			private static readonly int ResolveDepthSizeId = Shader.PropertyToID("_FishCloudResolveDepth");
			private static readonly int ResolveZId = Shader.PropertyToID("_FishCloudResolveZ");
			private static readonly int ResolveDepthId = Shader.PropertyToID("_FishCloudDepth");
			private static readonly int ResolvedId = Shader.PropertyToID("_FishCloudResolved");
			private static readonly int ResolvedWeightId = Shader.PropertyToID("_FishCloudResolvedWeight");
			private static readonly int CloudLayerId = Shader.PropertyToID("_FishCloudLayer");
			private static readonly int OptionsId = Shader.PropertyToID("_FishCloudOptions");
			private static readonly int FarBandId = Shader.PropertyToID("_FishCloudFarBand");
			private static readonly int NearId = Shader.PropertyToID("_FishCloudNear");
			private static readonly int NearMotionId = Shader.PropertyToID("_FishCloudNearMotion");
			private static readonly int FarBoundsId = Shader.PropertyToID("_FishCloudFarBounds");
			private static readonly int ImposterId = Shader.PropertyToID("_FishCloudImposter");
			private static readonly int ImposterBoundsId = Shader.PropertyToID("_FishCloudImposterBounds");
			private static readonly int ImposterViewId = Shader.PropertyToID("_FishCloudImposterView");
			private static readonly int NearReuseId = Shader.PropertyToID("_FishCloudNearReuse");
			private static readonly int ImposterFrontId = Shader.PropertyToID("_FishCloudImposterFront");
			private static readonly int ImposterFrontMotionId = Shader.PropertyToID("_FishCloudImposterFrontMotion");
			private static readonly int NearPrevVPId = Shader.PropertyToID("_FishCloudNearPrevVP");
			private static readonly int NearPrevJitterId = Shader.PropertyToID("_FishCloudNearPrevJitter");
			private static readonly int NearPrevId = Shader.PropertyToID("_FishCloudNearPrev");
			private static readonly int NearPrevMotionId = Shader.PropertyToID("_FishCloudNearPrevMotion");
			private static readonly int[] ImposterLayerIds = { Shader.PropertyToID("_FishCloudImposterNear"), Shader.PropertyToID("_FishCloudImposterMid"),
				Shader.PropertyToID("_FishCloudImposterFar"), Shader.PropertyToID("_FishCloudImposterThrough") };
			private static readonly int[] ImposterOldLayerIds = { Shader.PropertyToID("_FishCloudImposterOldNear"), Shader.PropertyToID("_FishCloudImposterOldMid"),
				Shader.PropertyToID("_FishCloudImposterOldFar"), Shader.PropertyToID("_FishCloudImposterOldThrough") };
			private static readonly int[] ImposterSourceIds = { Shader.PropertyToID("_FishCloudImposterSrcNear"), Shader.PropertyToID("_FishCloudImposterSrcMid"),
				Shader.PropertyToID("_FishCloudImposterSrcFar"), Shader.PropertyToID("_FishCloudImposterSrcThrough") };
			private static readonly int ImposterDepthsId = Shader.PropertyToID("_FishCloudImposterDepths");
			private static readonly int ImposterWarpId = Shader.PropertyToID("_FishCloudImposterWarp");
			private static readonly int ImposterCarryId = Shader.PropertyToID("_FishCloudImposterCarry");
			/// <summary>The soft hand-over from the near band to the imposter (FarImposterBlendMetres): x its start, y its end (m), z 1 when pass 0 hands over this frame.</summary>
			private static readonly int HandoverId = Shader.PropertyToID("_FishCloudHandover");
			private static readonly int ImposterShiftId = Shader.PropertyToID("_FishCloudImposterShift");
			private static readonly int ImposterOldShiftId = Shader.PropertyToID("_FishCloudImposterOldShift");
			private static readonly int FarValidId = Shader.PropertyToID("_FishCloudFarValid");
			private static readonly int FarViewProjectionId = Shader.PropertyToID("_FishCloudFarVP");
			private static readonly int[] FarSliceIds = { Shader.PropertyToID("_FishCloudFar0"), Shader.PropertyToID("_FishCloudFar1"), Shader.PropertyToID("_FishCloudFar2"), Shader.PropertyToID("_FishCloudFar3") };
			private static readonly int[] FarSliceInfoIds = { Shader.PropertyToID("_FishCloudFarInfo0"), Shader.PropertyToID("_FishCloudFarInfo1"), Shader.PropertyToID("_FishCloudFarInfo2"), Shader.PropertyToID("_FishCloudFarInfo3") };
			private static readonly int FramePhaseId = Shader.PropertyToID("_FishCloudFramePhase");
			private static readonly int PhaseStateId = Shader.PropertyToID("_FishCloudPhaseState");
			private static readonly int BlueNoiseId = Shader.PropertyToID("_FishCloudBlueNoise");

			/// <summary>
			/// URP's 64 × 64 blue noise, which the rays' phase is drawn from (FishCloudRayPhase, FishCloudPhase.hlsl);
			/// null outside URP, where the phase falls back to interleaved gradient noise.
			/// </summary>
			private static Texture2D BlueNoise =>
				GraphicsSettings.TryGetRenderPipelineSettings<UniversalRenderPipelineRuntimeTextures>(out var textures) ? textures.blueNoise64LTex : null;

			/// <summary>The kernel's thread group, a side: FISH_RESOLVE_GROUP in FishCloudResolve.compute.</summary>
			private const int ResolveGroup = 8;

			private Material material;
			private ComputeShader resolveCompute;
			private int resolveKernel = -1;
			private ComputeShader kernelOf;

			/// <summary>
			/// Each camera's own history. One shared between them — as there used to be — is
			/// reprojected with the other camera's matrices whenever the editor's Scene and Game views
			/// both draw, and reallocated every frame when they differ in size; the old steadying got
			/// away with that, being a light blend, but a history that holds the detail itself never
			/// settles on either.
			/// </summary>
			private readonly Dictionary<Camera, CloudHistory> histories = new Dictionary<Camera, CloudHistory>();
			/// <summary>Cameras whose clouds were not drawn on a frame because the view was sealed (UndergroundView).</summary>
			private readonly HashSet<Camera> gapped = new HashSet<Camera>();
			private readonly List<Camera> forgotten = new List<Camera>();
			private CloudHistory lastDrawn;
			private CloudHistory lastGameDrawn;

			/// <summary>The buffer the last frame's composite was drawn from; a game camera's when there is one.</summary>
			public Texture LastBuffer => lastGameDrawn?.Latest ?? lastDrawn?.Latest;

			/// <summary>Whether the last frame's steadying ran as the compute kernel.</summary>
			public bool LastByCompute { get; private set; }

			public void Setup(Material cloudMaterial, ComputeShader resolve)
			{
				material = cloudMaterial;
				if (resolve != kernelOf)
				{
					kernelOf = resolve;
					// A kernel that failed to build still loads, without its kernel: the pass then does
					// the work rather than this throwing every frame.
					resolveCompute = resolve != null && resolve.HasKernel("Resolve") ? resolve : null;
					resolveKernel = resolveCompute != null ? resolveCompute.FindKernel("Resolve") : -1;
				}
			}

			/// <summary>Whether this pass can run the steadying as its kernel on this machine.</summary>
			private bool KernelReady => resolveKernel >= 0 && ComputeResolveSupported;

			/// <summary>
			/// The format of the march's second target, each texel's motion (<c>_FishCloudCurrentMotion</c>:
			/// its mean cloud distance in km and its bands' mean wind gain): two half floats where the
			/// platform can draw into them, else two floats, else four half floats.
			/// </summary>
			public static GraphicsFormat MotionFormat()
			{
				// What the machine can draw never changes while it runs: asked once (the candidate arrays and the support
				// queries were garbage on every frame the pass recorded).
				if (!motionFormat.HasValue)
				{
					motionFormat = ChooseMotionFormat();
				}
				return motionFormat.Value;
			}

			private static GraphicsFormat? motionFormat, weightFormat, weightFormatWritable;
			private static readonly GraphicsFormat[] MotionCandidates = { GraphicsFormat.R16G16_SFloat, GraphicsFormat.R32G32_SFloat };
			private static readonly GraphicsFormat[] WeightCandidates = { GraphicsFormat.R16_SFloat, GraphicsFormat.R32_SFloat, GraphicsFormat.R16G16B16A16_SFloat };

			private static GraphicsFormat ChooseMotionFormat()
			{
				foreach (GraphicsFormat format in MotionCandidates)
				{
					if (SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render))
					{
						return format;
					}
				}
				return GraphicsFormat.R16G16B16A16_SFloat;
			}

			/// <summary>
			/// The format of a history's weights: a single half-float channel where the platform can
			/// draw into one (and, for the kernel, write one), else a single float, else the clouds' own
			/// format at four times the size. <see cref="GraphicsFormat.None"/> when the kernel can write
			/// none of them.
			/// </summary>
			/// <remarks>
			/// Half floats and not bytes: a byte could not hold the small steps a pixel's weight grows
			/// by between samples, and would round them away.
			/// </remarks>
			public static GraphicsFormat WeightFormat(bool randomWrite)
			{
				if (randomWrite)
				{
					if (!weightFormatWritable.HasValue)
					{
						weightFormatWritable = ChooseWeightFormat(true);
					}
					return weightFormatWritable.Value;
				}
				if (!weightFormat.HasValue)
				{
					weightFormat = ChooseWeightFormat(false);
				}
				return weightFormat.Value;
			}

			private static GraphicsFormat ChooseWeightFormat(bool randomWrite)
			{
				foreach (GraphicsFormat format in WeightCandidates)
				{
					if (SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render)
						&& (!randomWrite || SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore)))
					{
						return format;
					}
				}
				return randomWrite ? GraphicsFormat.None : GraphicsFormat.R16G16B16A16_SFloat;
			}

			public void Dispose()
			{
				foreach (CloudHistory history in histories.Values)
				{
					history.Release();
				}
				histories.Clear();
				lastDrawn = null;
				lastGameDrawn = null;
			}

			private class ImposterData
			{
				public Material Material;
				public int Pass;
				public Rect Viewport;
				public TextureHandle Near, NearMotion;
				/// <summary>The build: the newest whole panorama it carries from (null while the first is filled). The
				/// combine: the newer panorama, then the older.</summary>
				public TextureHandle[] Layers, OldLayers;
			}

			/// <summary>How far the low clouds drifted from <paramref name="from"/> to <paramref name="to"/>, the short way round the drift's wrap.</summary>
			private static Vector2 DriftBetween(Vector2 to, Vector2 from)
			{
				Vector2 step = to - from;
				float wrap = (float)WeatherDriver.DriftWrapMetres;
				step.x -= Mathf.Round(step.x / wrap) * wrap;
				step.y -= Mathf.Round(step.y / wrap) * wrap;
				return step;
			}

			/// <summary>
			/// What to add to a panorama's point (a direction times its layer's distance) to find, at the moment
			/// <paramref name="then"/> was begun, the cloud that stands there at <paramref name="now"/>'s: back along the
			/// low clouds' wind since, plus how far the camera has gone. The imposter's layers ride that wind (gain 1), as
			/// the steadying reprojects them.
			/// </summary>
			private static Vector3 ImposterShift(Vector3 cameraNow, Vector2 driftNow, Vector3 cameraThen, Vector2 driftThen)
			{
				Vector2 drifted = DriftBetween(driftNow, driftThen);
				return cameraNow - cameraThen - new Vector3(drifted.x, 0f, drifted.y);
			}

			private class MarchData
			{
				public Material Material;
				public int Pass;
				public TextureHandle[] FarSlices;
				public TextureHandle[] FarSliceInfos;
				public int Marching;
				public TextureHandle Source;
				public TextureHandle Motion;
				public TextureHandle History;
				public TextureHandle HistoryWeight;
				public TextureHandle Clouds;
			}

			/// <summary>What the steadying kernel is handed: a kernel sees no material, and no camera globals.</summary>
			private class ResolveData
			{
				public ComputeShader Compute;
				public int Kernel;
				public TextureHandle Current, CurrentMotion, History, HistoryWeight, Depth, Clouds, Weight;
				public Matrix4x4 InverseViewProjection, PreviousViewProjection;
				public Vector4 Temporal, Motion, Jitter, Upsample, Shell, Camera, Forward, DepthSize, ZBuffer, Options;
				public int GroupsX, GroupsY;
			}

			#if UNITY_EDITOR
			/// <summary>The passes that fill the cloud buffer and lay it over the frame.</summary>
			private static readonly string[] BufferPassNames =
				{ "CloudMarch", "CloudTemporal", "CloudComposite", "CloudFarBand", "CloudFarImposterUpdate", "CloudFarImposter" };
			private static double nextCompileRequest;

			/// <summary>
			/// Whether every pass that fills the cloud buffer has compiled. The editor compiles shaders in the
			/// background, and a pass still compiling draws nothing, so the buffer kept whatever its target held —
			/// zeros in a new one, which read as "nothing gets through": the water and the sky bodies lay the buffer
			/// over themselves and turned black while the march compiled. Until all of them are ready
			/// the clouds are left out and nothing is published, so everything reads a frame without clouds (and the
			/// fog falls back to the height and froxel passes). The ones not compiled are asked for here, every two
			/// seconds, since nothing draws them meanwhile.
			/// </summary>
			private static bool BufferPassesCompiled(Material material)
			{
				double now = UnityEditor.EditorApplication.timeSinceStartup;
				bool request = now >= nextCompileRequest;
				bool ready = true;
				foreach (string name in BufferPassNames)
				{
					int pass = material.FindPass(name);
					if (pass < 0 || UnityEditor.ShaderUtil.IsPassCompiled(material, pass))
					{
						continue;
					}
					ready = false;
					if (request)
					{
						UnityEditor.ShaderUtil.CompilePass(material, pass, false);
					}
				}
				if (request && !ready)
				{
					nextCompileRequest = now + 2.0;
				}
				return ready;
			}
			#endif

			// The far passes' indices, looked up by name once for a material and its shader (FindPass compares strings).
			private Material passesOf;
			private Shader passesShader;
			private int passesCount = -1;
			private int farBandPass = -1, imposterUpdatePass = -1, imposterDrawPass = -1;

			private void FindPasses()
			{
				Shader shader = material.shader;
				int count = material.passCount;
				if (passesOf == material && passesShader == shader && passesCount == count)
				{
					return;
				}
				passesOf = material;
				passesShader = shader;
				passesCount = count;
				farBandPass = material.FindPass("CloudFarBand");
				imposterUpdatePass = material.FindPass("CloudFarImposterUpdate");
				imposterDrawPass = material.FindPass("CloudFarImposter");
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
			{
				if (material == null || !SkySystem.CloudsReady)
				{
					return;
				}
				#if UNITY_EDITOR
				if (!BufferPassesCompiled(material))
				{
					return;
				}
				#endif
				UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
				UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
				if (resourceData.isActiveTargetBackBuffer)
				{
					return;
				}
				SkySystem sky = SkySystem.Instance;
				CloudTierSettings tier = sky.CloudTier;
				// The profile's diagnostic switches for the reconstruction, live (the tier's Temporal has
				// already been overridden by them in SkySystem); all at their defaults, as shipped.
				VolumetricCloudDiagnostics diagnostics = sky.CloudDiagnostics ?? new VolumetricCloudDiagnostics();

				int screenWidth = cameraData.cameraTargetDescriptor.width;
				int screenHeight = cameraData.cameraTargetDescriptor.height;
				// The Scene view is for placing things, not judging the sky: a quarter of the rays.
				bool sceneView = cameraData.cameraType == CameraType.SceneView;
				float marchShare = sceneView ? tier.Resolution * SceneViewShare : tier.Resolution;
				float historyShare = sceneView
					? CloudTierSettings.HistoryScaleFor(tier.HistoryScale > 0f ? tier.HistoryScale * SceneViewShare : 0f, marchShare)
					: tier.EffectiveHistoryScale;
				int width = Mathf.Max(16, Mathf.RoundToInt(screenWidth * marchShare));
				int height = Mathf.Max(16, Mathf.RoundToInt(screenHeight * marchShare));
				// The rebuilt clouds are the tier's share of the screen (CloudTierSettings.HistoryScaleFor)
				// unless the screen is past the cap.
				float shrink = Mathf.Min(historyShare, Mathf.Sqrt(MaxHistoryPixels / Mathf.Max(1f, (float)screenWidth * screenHeight)));
				int outputWidth = Mathf.Max(16, Mathf.RoundToInt(screenWidth * shrink));
				int outputHeight = Mathf.Max(16, Mathf.RoundToInt(screenHeight * shrink));
				bool screenSized = outputWidth == screenWidth && outputHeight == screenHeight;
				// Never more than four rebuilt pixels to a marched texel across (SubPixelSide): the
				// sixteen places are a texel's four-by-four cells, and a texel spread wider than four
				// pixels would leave some pixels no place of their own, looked through never. Rounding is
				// all this ever moves on a tier that leaves the rebuild to the renderer (a texel a side at
				// most: 1306 pixels over 326 texels becomes over 327).
				width = MarchTexelsFor(outputWidth, width);
				height = MarchTexelsFor(outputHeight, height);
				if (cameraData.cameraType == CameraType.Game)
				{
					PixelsPerMarchedTexel = Mathf.Max(1f, (float)outputHeight / height);
				}

				// The kernel where it can run: it needs the depth to hand over, and its groupshared
				// block is sized for a rebuilt buffer no coarser than the march — past the cap on a very
				// large screen (above about 5K on High) the march outgrows it, and the pass takes over.
				bool randomWrite = KernelReady;
				bool byCompute = randomWrite && resourceData.cameraDepthTexture.IsValid()
					&& width <= outputWidth && height <= outputHeight;

				/* Sealed in a cave (UndergroundView): the march, the steadying and the composite would be faded to nothing at
				 * every pixel, so none is drawn and nothing of the camera's history is touched — it is started afresh when the
				 * view opens. The light shafts take no such fade and are drawn as ever, the clouds' buffer stood in for: the
				 * gather reads it only at the sky, and a sealed view has none. */
				if (cameraData.cameraType == CameraType.Game && UndergroundView.Sealed(cameraData.camera))
				{
					gapped.Add(cameraData.camera);
					Matrix4x4 sealedViewProjection = GL.GetGPUProjectionMatrix(cameraData.camera.projectionMatrix, true) * cameraData.GetViewMatrix();
					if (GodRaysDrawn(sky, cameraData, sealedViewProjection, screenWidth, screenHeight, width, height))
					{
						DrawGodRays(renderGraph, resourceData, sky, renderGraph.defaultResources.whiteTexture, sealedViewProjection, width / 2, height / 2);
					}
					return;
				}

				float now = Time.realtimeSinceStartup;
				Forget(now);
				CloudHistory state = HistoryFor(cameraData.camera, outputWidth, outputHeight, randomWrite);
				state.LastDrawn = now;
				byCompute &= state.RandomWrite;
				if (gapped.Remove(cameraData.camera))
				{
					// Not drawn while the view was sealed: what the history holds is of then, and is not carried on.
					state.Valid = false;
					state.NearValid = false;
					state.FarValid = Vector4.zero;
				}

				Matrix4x4 view = cameraData.GetViewMatrix();
				// The camera's own projection, never URP's jittered one (GetProjectionMatrix carries the
				// pipeline's temporal antialiasing offset when the player picks TAA): the clouds have their own
				// sub-texel places (SubPixel) and history, and carried from one jittered matrix to the next their
				// history would be fetched off by the pipeline's offset every frame, shaking the sky.
				Matrix4x4 projection = GL.GetGPUProjectionMatrix(cameraData.camera.projectionMatrix, true);
				Matrix4x4 viewProjection = projection * view;
				Vector3 position = cameraData.worldSpaceCameraPos;
				// How far the air carried the low clouds since this camera last drew: the drift is
				// worked out from the world clock and wrapped to fit a float, so the step is taken
				// across the wrap the short way round.
				Vector2 drift = sky.CloudDrift;
				Vector2 driftStep = drift - state.PreviousDrift;
				float wrap = (float)WeatherDriver.DriftWrapMetres;
				driftStep.x -= Mathf.Round(driftStep.x / wrap) * wrap;
				driftStep.y -= Mathf.Round(driftStep.y / wrap) * wrap;
				// The weather snapped to another moment (a set of the clock): what the history holds is of the old one,
				// however little the air drifted between them, so it is cut and the new moment drawn fresh.
				bool snapped = state.Snaps != WeatherClient.Snaps;
				state.Snaps = WeatherClient.Snaps;
				bool cut = state.Valid
					&& (snapped || (position - state.PreviousPosition).sqrMagnitude > CutDistance * CutDistance
						|| driftStep.sqrMagnitude > MaxDriftStep * MaxDriftStep);
				bool temporal = tier.Temporal && state.Valid && !cut;
				if (!temporal)
				{
					driftStep = Vector2.zero;
				}

				material.SetMatrix(InverseVPId, viewProjection.inverse);
				material.SetMatrix(PreviousVPId, state.PreviousViewProjection);
				// The frame, wrapped. It feeds the jitter as a float multiplied by 5.6 and added to a pixel
				// coordinate: left to count for ever it passes a million inside an hour, where a float no
				// longer tells one pixel from the next, and the jitter every ray's phase depends on goes
				// coarse the longer the game has been running. Sixty-four frames is the noise's own period.
				material.SetVector(MarchParamsId, new Vector4(tier.Steps, tier.Detail, state.Frame % 64, sky.CloudFarDistance));
				// Past the full march (FullMarchMetres) a ray has a few steps left to reach its end (FarTailSteps). It was the
				// camera's far plane: raised to 20 km by the scene backdrop, the clouds out to there were marched in full.
				material.SetVector(FarTailId, new Vector4(Mathf.Max(1000f, sky.CloudFullMarchMetres), sky.CloudFarTailSteps, 0f, 0f));
				// How wide one ray's cone opens, in metres per metre of distance. The projection's
				// [1][1] is 1/tan(halfFov), so 2/(m11 * rows) is the height of one of `rows` pixels a
				// metre in front of the camera. It has to be worked out here and nowhere else: this is
				// the only place that knows how the screen is divided.
				//
				// The REBUILT pixel's cone, not the marched texel's. Each ray is cast through one
				// place — the middle of one rebuilt pixel (SubPixel) — and is a point sample of the sky
				// there; the steadying averages sixteen such places a texel, which is supersampling, and
				// its tent is the only low-pass the picture should get. So what a ray stands for is that
				// pixel's cone, exactly as a ray of a full-resolution march does. Taken at the marched texel (as it was) the
				// cone was four times too wide on Balanced, and the march drew a different cloud than
				// the full-resolution march of the same sky: the eddies' finer octaves dropped
				// (FishCloudDetailResolved), every edge's ramp four times as wide (FishCloudEdgeRampWidth),
				// a coarser mip. MEASURED on the probe (clouds-from-above, Balanced, 1600 × 900): the
				// deck read 0.729 against the full-resolution march's 0.663 (sRGB) over a flat patch, and
				// the image's "any cloud" cover 82 % against 56 % — in the upscale with the steadying off
				// as much as with it on, so it was the march and not the steadying that drew them.
				float m11 = Mathf.Abs(cameraData.GetProjectionMatrix().m11);
				float spread = m11 > 1e-4f ? 2f / (m11 * outputHeight) : 0f;
				Shader.SetGlobalVector(LodParamsId, new Vector4(spread, 4f, 1f, sky.CloudFarDistance));

				// Where inside its texel each ray looks this frame. Only while the frames are being
				// accumulated: with the steadying off a moving grid would only make the sky swim.
				Vector2 offset = tier.Temporal ? SubPixel(state.Frame) : Vector2.zero;
				var jitter = new Vector4(offset.x, offset.y, width, height);
				material.SetVector(JitterId, jitter);
				// How many frames a settled pixel averages over (SettledFrames, or longer if the tier's
				// blend asks). What keeps a moving cloud from trailing through them is the reprojection,
				// which follows the camera and each texel's own band drift (the low clouds' step below,
				// times the band's wind gain the march hands back), and past it the variance clip, which
				// reins in whatever moved some other way.
				float blend = Mathf.Clamp(tier.TemporalBlend, 0f, 0.98f);
				// The history's length is the diagnostics' History Frames (SettledFrames, 16, as shipped); z the
				// variance clip's width as its difference from FISH_RESOLVE_GAMMA (0 as shipped), w 1 with the
				// clip off (FishCloudResolve.hlsl).
				float settledFrames = Mathf.Clamp(diagnostics.HistoryFrames, 1, 64);
				var temporalParams = new Vector4(Mathf.Max(settledFrames, blend / (1f - blend)), temporal ? 1f : 0f,
					Mathf.Clamp(diagnostics.ClipGamma, 0.25f, 4f) - VolumetricCloudDiagnostics.DefaultClipGamma, diagnostics.HistoryClip ? 0f : 1f);
				var motion = new Vector4(driftStep.x, driftStep.y, 0f, 0f);
				material.SetVector(TemporalId, temporalParams);
				material.SetVector(MotionId, motion);
				// With the steadying off, w is 0 and the rebuild is only the tent upscale of this frame
				// (FishCloudResolve): there is no history to average, only an upscale to do well. z is how big
				// a change a hard clip must be before a pixel's history is let go of (the diagnostics' History
				// Reset Change, 0.1 as shipped).
				var upsample = new Vector4(outputWidth, outputHeight, Mathf.Clamp(diagnostics.HistoryResetChange, 0f, 0.5f), tier.Temporal ? 1f : 0f);
				material.SetVector(UpsampleId, upsample);
				// The softening is the player's (ClientCloudSettings.Blur, the options' Cloud Softening) unless the profile's Blur
				// Pixels has been moved off its default, which is the inspector or a probe asking for another.
				float softening = Mathf.Approximately(diagnostics.BlurPixels, VolumetricCloudDiagnostics.DefaultBlurPixels) ? ClientCloudSettings.Blur : diagnostics.BlurPixels;
				material.SetVector(CompositeId, new Vector4(1f / outputWidth, 1f / outputHeight, screenSized ? 1f : 0f, Mathf.Max(0f, softening)));
				Vector4 shell = ResolveShell(position);
				material.SetVector(ResolveShellId, shell);
				// The options under trial: the rays' phase for the march, A's kernel for the steadying.
				Vector4 options = Options.ShaderVector(state.Frame);
				// The diagnostics' Decorrelated Ray Phase off: the old order, neighbouring places nearly in phase.
				if (!diagnostics.DecorrelatedRayPhase)
				{
					options.w = CloudOptions.JitterPhaseLegacy(state.Frame);
				}
				// The diagnostics' B-spline kernel is option A's, asked for from the inspector.
				if (diagnostics.Kernel == CloudReconstructionKernel.BSpline)
				{
					options.x = 1f;
				}
				material.SetVector(OptionsId, options);
				material.SetFloat(FramePhaseId, Mathf.Repeat(state.Frame * 0.6180340f, 1f));
				// The rays' phase (FishCloudPhase.hlsl): a blue-noise value fixed to each texel, turned on by the
				// frame's place-ordered phase — the same one the light march's seed turns by.
				Texture2D blueNoise = BlueNoise;
				if (blueNoise != null)
				{
					material.SetTexture(BlueNoiseId, blueNoise);
				}
				material.SetVector(PhaseStateId, new Vector4(Mathf.Max(0, state.Frame) % 4096, options.w, blueNoise != null ? 1f : 0f, 0f));

				var marchDesc = new TextureDesc(width, height)
				{
					colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
					name = "FishCloudsMarch",
					clearBuffer = false,
					filterMode = FilterMode.Bilinear,
					wrapMode = TextureWrapMode.Clamp,
				};
				// At a quarter rate the march is kept for the next frame, which carries three texels in four on from it.
				bool nearQuarter = sky.CloudNearMarchEvery >= 4;
				TextureHandle nearPrev = TextureHandle.nullHandle, nearPrevMotion = TextureHandle.nullHandle;
				if (nearQuarter && !state.NearFits(width, height))
				{
					state.AllocateNear(width, height);
				}
				TextureHandle marched = nearQuarter ? renderGraph.ImportTexture(state.NearMarch[state.NearIndex]) : renderGraph.CreateTexture(marchDesc);
				material.SetVector(NearReuseId, new Vector4(nearQuarter && state.NearValid && !cut && temporal ? 1f : 0f, state.Frame % 4, 0f, 0f));
				if (nearQuarter)
				{
					nearPrev = renderGraph.ImportTexture(state.NearMarch[1 - state.NearIndex]);
					nearPrevMotion = renderGraph.ImportTexture(state.NearMarchMotion[1 - state.NearIndex]);
					material.SetMatrix(NearPrevVPId, state.NearPrevVP);
					material.SetVector(NearPrevJitterId, new Vector4(state.NearPrevJitter.x, state.NearPrevJitter.y, 0f, 0f));
				}
				var motionDesc = new TextureDesc(width, height)
				{
					colorFormat = MotionFormat(),
					name = "FishCloudsMarchMotion",
					clearBuffer = false,
					filterMode = FilterMode.Point,
					wrapMode = TextureWrapMode.Clamp,
				};
				// The far band (CloudFarBand) begins here, metres; 0: one band.
				FindPasses();
				int farPass = farBandPass;
				float band = FarBandEnabled && farPass >= 0 ? Mathf.Max(0f, sky.CloudFarBandMetres) : 0f;
				// The march's last distances (near and far together) are kept past the frame's passes and published beside the
				// clouds (_FishCloudDistance), for the water: it lays the clouds over itself after the composite and puts what is
				// falling in front of them as the composite does (FishWaterFog.hlsl). At a quarter rate with no far band that is
				// the near march's own kept target; otherwise one the camera keeps for it.
				bool nearIsLast = nearQuarter && band <= 0f;
				if (!nearIsLast && !state.DistanceFits(width, height))
				{
					state.AllocateDistance(width, height);
				}
				RTHandle keptDistance = nearIsLast ? state.NearMarchMotion[state.NearIndex] : state.Distance;
				TextureHandle marchedMotion = nearQuarter ? renderGraph.ImportTexture(state.NearMarchMotion[state.NearIndex])
					: band > 0f ? renderGraph.CreateTexture(motionDesc) : renderGraph.ImportTexture(state.Distance);
				TextureHandle historyRead = renderGraph.ImportTexture(state.Clouds[state.Index]);
				TextureHandle historyWrite = renderGraph.ImportTexture(state.Clouds[1 - state.Index]);
				TextureHandle weightRead = renderGraph.ImportTexture(state.Weight[state.Index]);
				TextureHandle weightWrite = renderGraph.ImportTexture(state.Weight[1 - state.Index]);

				int marching = FarSliceOverride >= 0 ? FarSliceOverride % FarSlices : state.Frame % FarSlices;
				// The far imposter: refreshed a band of rows a frame, and drawn in place of the far band once it has been filled.
				int imposterRefreshPass = imposterUpdatePass;
				int imposterPass = imposterDrawPass;
				bool imposterOn = band > 0f && FarImposterEnabled && sky.CloudFarImposter && imposterRefreshPass >= 0 && imposterPass >= 0;
				bool imposterShown = false;
				int imposterRowStart = 0, imposterRows = 0, imposterSize = 0;
				// Where the imposter takes over: the far band's start, or further out, the far band then marching the clouds
				// between (FarImposterStartMetres).
				float imposterStart = imposterOn ? Mathf.Max(band, sky.CloudFarImposterStartMetres) : 0f;
				if (imposterOn)
				{
					imposterSize = sky.CloudFarImposterSize;
					Shader.SetGlobalFloat(ImposterConeId, 3.5449077f / Mathf.Max(1, imposterSize));
					if (state.ImposterSize != imposterSize || state.Imposter[0][0] == null)
					{
						state.AllocateImposter(imposterSize);
					}
					// A jump (a teleport, the clock moved): what it holds is of another place or hour; refilled from scratch,
					// the far band standing in meanwhile.
					if (cut)
					{
						state.ResetImposter();
					}
					// Its layers laid out afresh (where it begins, where its layers split, the hand-over's width): what the
					// panoramas hold was marched between other distances, and is refilled rather than shown at the new ones.
					var layout = new Vector4(imposterStart, ImposterSplitA, ImposterSplitB, imposterStart <= band + 1f ? sky.CloudFarImposterBlendMetres : 0f);
					if (state.ImposterLayout != layout)
					{
						state.ImposterLayout = layout;
						state.ResetImposter();
					}
					imposterShown = state.ImposterFilled;
					// Hurried while the camera moves (FarImposterMoveMetres): what the imposter shows is reprojected from where the
					// camera stood when its panorama was begun, at each layer's one distance, so its parallax error grows with how
					// far the camera has gone since — and the nearer it begins, the faster. A sweep is shortened so the camera
					// goes no further than that in one (to at most ImposterMaxHurry sweeps in one's time), and a refresh replaces
					// more of what a texel held, which is older still.
					float frameSeconds = Mathf.Min(Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.25f);
					float hurry = 1f, moveNeed = 0f;
					if (sky.CloudFarImposterMoveMetres > 0f)
					{
						float speed = state.ImposterPositionKnown && !cut ? (position - state.ImposterLastPosition).magnitude / frameSeconds : 0f;
						// Eased over about a quarter of a second, so one long frame or a snap of the camera does not set it.
						state.ImposterSpeed = Mathf.Lerp(state.ImposterSpeed, speed, 1f - Mathf.Exp(-frameSeconds / 0.25f));
						float sweepSeconds = sky.CloudFarImposterRefreshSeconds > 0f ? sky.CloudFarImposterRefreshSeconds
							: Mathf.Max(1, sky.CloudFarImposterRefreshFrames) * frameSeconds;
						moveNeed = state.ImposterSpeed * sweepSeconds / sky.CloudFarImposterMoveMetres;
						hurry = Mathf.Clamp(moveNeed, 1f, Mathf.Max(1f, ImposterMaxHurry));
					}
					state.ImposterLastPosition = position;
					state.ImposterPositionKnown = true;
					int perFrame;
					if (sky.CloudFarImposterRefreshSeconds > 0f)
					{
						// By time: the rows this frame's share of the refresh period comes to, the fraction carried on.
						state.ImposterRowCarry += imposterSize * frameSeconds * hurry / sky.CloudFarImposterRefreshSeconds;
						perFrame = Mathf.Max(1, (int)state.ImposterRowCarry);
						state.ImposterRowCarry = Mathf.Max(0f, state.ImposterRowCarry - perFrame);
					}
					else
					{
						perFrame = Mathf.CeilToInt(imposterSize * hurry / Mathf.Max(1, sky.CloudFarImposterRefreshFrames));
					}
					if (!state.ImposterFilled)
					{
						perFrame *= 2;
					}
					imposterRowStart = state.ImposterRow;
					imposterRows = Mathf.Min(perFrame, imposterSize - imposterRowStart);
					int build = state.ImposterBuild, newest = state.ImposterNewest, older = state.ImposterOlder;
					// A panorama is of the moment it was begun: where the camera stood and how far the wind had carried the
					// clouds. Every band of its rows is marched toward where that moment's clouds have gone since.
					if (imposterRowStart == 0)
					{
						state.ImposterCamera[build] = position;
						state.ImposterDrift[build] = drift;
					}
					float keep = state.ImposterFilled ? sky.CloudFarImposterKeep : 1f;
					// Moving faster than the sweep can follow, what a texel held is carried from further back: less of it is kept,
					// none once the camera would go twice FarImposterMoveMetres in a sweep.
					keep = Mathf.Lerp(keep, 1f, Mathf.Clamp01(moveNeed - 1f));
					material.SetVector(ImposterId, new Vector4(imposterSize, imposterRowStart, keep, state.ImposterCycle % 4096));
					float splitA = Mathf.Max(1.05f, ImposterSplitA), splitB = Mathf.Max(splitA + 0.05f, ImposterSplitB);
					// Where the clouds stop being drawn: the last layer's far end, for its depth here and its share in pass 12.
					float drawn = Mathf.Max(imposterStart * splitB + 1000f, sky.CloudFarDistance > 1f ? sky.CloudFarDistance : 44000f);
					material.SetVector(ImposterBoundsId, new Vector4(imposterStart, imposterStart * splitA, imposterStart * splitB, drawn));
					// Each layer's distance, for turning a shift in metres into one of direction: the middles of the first two
					// (or their harmonic means, ImposterHarmonicDepths), and of the last (to where the clouds stop being drawn)
					// the geometric middle, the clouds there being mostly at its near end. w the build's own step count
					// (FarImposterStepScale; 0: the tier's).
					float depth0 = ImposterHarmonicDepths ? imposterStart * 2f * splitA / (1f + splitA) : imposterStart * (1f + splitA) * 0.5f;
					float depth1 = ImposterHarmonicDepths ? imposterStart * 2f * splitA * splitB / (splitA + splitB) : imposterStart * (splitA + splitB) * 0.5f;
					float stepScale = sky.CloudFarImposterStepScale;
					float imposterSteps = Mathf.Approximately(stepScale, 1f) ? 0f : Mathf.Max(4f, Mathf.Round(tier.Steps * stepScale));
					material.SetVector(ImposterDepthsId, new Vector4(depth0, depth1, Mathf.Sqrt(imposterStart * splitB * drawn), imposterSteps));
					// The build marches now toward its moment's clouds, and carries from the newest whole panorama's; w how many
					// sweeps apart the directions off the view are marched.
					Vector3 warp = -ImposterShift(position, drift, state.ImposterCamera[build], state.ImposterDrift[build]);
					material.SetVector(ImposterWarpId, new Vector4(warp.x, warp.y, warp.z, Mathf.Clamp(ImposterOffViewEvery, 1, 16)));
					Vector3 carry = newest >= 0
						? ImposterShift(state.ImposterCamera[build], state.ImposterDrift[build], state.ImposterCamera[newest], state.ImposterDrift[newest])
						: Vector3.zero;
					material.SetVector(ImposterCarryId, new Vector4(carry.x, carry.y, carry.z, newest >= 0 ? 1f : 0f));
					// On screen: the newer whole panorama faded in over the older as the next is built (by the end of this
					// frame's rows), so at the moment the build is finished and becomes the newer, what is shown is unchanged.
					if (newest >= 0)
					{
						Vector3 shift = ImposterShift(position, drift, state.ImposterCamera[newest], state.ImposterDrift[newest]);
						float fade = older >= 0 ? Mathf.Clamp01((imposterRowStart + imposterRows) / (float)imposterSize) : 1f;
						material.SetVector(ImposterShiftId, new Vector4(shift.x, shift.y, shift.z, fade));
						Vector3 oldShift = older >= 0
							? ImposterShift(position, drift, state.ImposterCamera[older], state.ImposterDrift[older])
							: shift;
						material.SetVector(ImposterOldShiftId, new Vector4(oldShift.x, oldShift.y, oldShift.z, 0f));
					}
					// The view, widened by 15 degrees, for which directions are refreshed every sweep (all of them while filling).
					Camera viewCamera = cameraData.camera;
					float halfHeight = Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
					float halfDiagonal = Mathf.Atan(halfHeight * Mathf.Sqrt(1f + viewCamera.aspect * viewCamera.aspect)) + 15f * Mathf.Deg2Rad;
					Vector3 forward = viewCamera.transform.forward;
					material.SetVector(ImposterViewId, new Vector4(forward.x, forward.y, forward.z,
						state.ImposterFilled ? Mathf.Cos(Mathf.Min(Mathf.PI, halfDiagonal)) : -2f));
				}
				// The far band marches on screen unless the imposter has it all; with the imposter starting further out, the far
				// band marches only up to there and the imposter is laid behind it.
				bool farBandBefore = imposterShown && imposterStart > band + 1f;
				bool runFarBand = band > 0f && (!imposterShown || farBandBefore);
				// The soft hand-over (FarImposterBlendMetres): only where the imposter begins at the far band's start, straight
				// behind the near band. The build always lays its first layer out for it, so the panorama is ready when it is
				// first shown; the near band hands over only while one is shown, and marches to the band's start as before
				// while the far band stands in.
				float handover = imposterOn && imposterStart <= band + 1f
					? Mathf.Min(Mathf.Max(0f, sky.CloudFarImposterBlendMetres), imposterStart * (Mathf.Max(1.05f, ImposterSplitA) - 1f)) : 0f;
				material.SetVector(HandoverId, handover > 1f
					? new Vector4(imposterStart, imposterStart + handover, imposterShown ? 1f : 0f, 0f) : Vector4.zero);
				if (band > 0f)
				{
					if (state.FarBeforeImposter != farBandBefore)
					{
						// Its slices mean other distances now: nothing kept may be fetched back.
						state.FarValid = Vector4.zero;
						state.FarBeforeImposter = farBandBefore;
					}
					if (!state.FarFits(width, height))
					{
						state.AllocateFar(width, height);
					}
					if (cut)
					{
						state.FarValid = Vector4.zero;
					}
					// The slices: from the band's start to 1.5 times it, to 2.4 times it, to the full march's end, and past it
					// to the ray's end (the far tail's few steps) — about even in a fair sky (ScenePerfProbe `cloud:farslice`).
					float farPlane = FullMarchFor(sky, band);
					material.SetVector(FarBandId, new Vector4(band, FarSlices, marching, 0f));
					if (farBandBefore)
					{
						// Four even slices between the band's start and the imposter's, the last ending there (w).
						float span = imposterStart - band;
						material.SetVector(FarBoundsId, new Vector4(band + span * 0.25f, band + span * 0.5f, band + span * 0.75f, imposterStart));
					}
					else
					{
						material.SetVector(FarBoundsId, new Vector4(band * FarSplitA, band * FarSplitB, farPlane, 0f));
					}
					Vector4 valid = state.FarValid;
					valid[marching] = 0f;
					material.SetVector(FarValidId, valid);
					material.SetMatrixArray(FarViewProjectionId, state.FarViewProjection);
				}
				else
				{
					material.SetVector(FarBandId, Vector4.zero);
				}

				// 1. March the volume at the tier's resolution: the clouds, and each texel's motion (with a far band,
				// the near band only).
				using (var builder = renderGraph.AddRasterRenderPass<MarchData>(MarchName, out MarchData data))
				{
					data.Material = material;
					data.Pass = 0;
					data.Source = nearPrev;
					data.Motion = nearPrevMotion;
					builder.SetRenderAttachment(marched, 0);
					builder.SetRenderAttachment(marchedMotion, 1);
					if (nearQuarter)
					{
						builder.UseTexture(nearPrev, AccessFlags.Read);
						builder.UseTexture(nearPrevMotion, AccessFlags.Read);
					}
					builder.UseAllGlobalTextures(true);
					if (resourceData.cameraDepthTexture.IsValid())
					{
						builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
					}
					builder.AllowPassCulling(false);
					builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
					{
						if (d.Source.IsValid())
						{
							d.Material.SetTexture(NearPrevId, d.Source);
							d.Material.SetTexture(NearPrevMotionId, d.Motion);
						}
						Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
					});
				}

				// 1b. The far band behind the near: a quarter of its texels marched past FarBandMetres (by eight-by-eight
				// blocks), the rest carried on from the frame before, none behind a near band that is already opaque; it
				// writes near and far together, which the steadying reads in place of the march.
				if (band > 0f)
				{
					TextureHandle near = marched, nearMotion = marchedMotion;
					marchDesc.name = "FishCloudsMarchWithFar";
					motionDesc.name = "FishCloudsMarchMotionWithFar";
					marched = renderGraph.CreateTexture(marchDesc);
					// The last distances: kept for the water (keptDistance).
					marchedMotion = renderGraph.ImportTexture(state.Distance);
					TextureHandle[] imposterNewer = null, imposterOlder = null;
					if (imposterOn)
					{
						// Each panorama's handles in an array of its own kept with the camera's history (one per panorama, so the
						// newer and the older are never one array unless they are one panorama), filled afresh every frame.
						TextureHandle[] building = state.ImposterHandles[state.ImposterBuild];
						TextureHandle[] source = null;
						for (int i = 0; i < building.Length; i++)
						{
							building[i] = renderGraph.ImportTexture(state.Imposter[state.ImposterBuild][i]);
						}
						if (state.ImposterNewest >= 0)
						{
							imposterNewer = state.ImposterHandles[state.ImposterNewest];
							for (int i = 0; i < imposterNewer.Length; i++)
							{
								imposterNewer[i] = renderGraph.ImportTexture(state.Imposter[state.ImposterNewest][i]);
							}
							source = imposterNewer;
							imposterOlder = imposterNewer;
							if (state.ImposterOlder >= 0)
							{
								imposterOlder = state.ImposterHandles[state.ImposterOlder];
								for (int i = 0; i < imposterOlder.Length; i++)
								{
									imposterOlder[i] = renderGraph.ImportTexture(state.Imposter[state.ImposterOlder][i]);
								}
							}
						}
						// 1a. A band of the next panorama's rows: marched and blended with what the newest whole one holds there,
						// or carried over from it, each moved with the wind.
						using (var builder = renderGraph.AddRasterRenderPass<ImposterData>(ImposterRefreshName, out ImposterData data))
						{
							data.Material = material;
							data.Pass = imposterRefreshPass;
							data.Viewport = new Rect(0f, imposterRowStart, imposterSize, imposterRows);
							data.Layers = source;
							for (int i = 0; i < building.Length; i++)
							{
								builder.SetRenderAttachment(building[i], i, AccessFlags.Write);
							}
							if (source != null)
							{
								for (int i = 0; i < source.Length; i++)
								{
									builder.UseTexture(source[i], AccessFlags.Read);
								}
							}
							builder.UseAllGlobalTextures(true);
							builder.AllowPassCulling(false);
							builder.SetRenderFunc((ImposterData d, RasterGraphContext context) =>
							{
								if (d.Layers != null)
								{
									for (int i = 0; i < d.Layers.Length; i++)
									{
										d.Material.SetTexture(ImposterSourceIds[i], d.Layers[i]);
									}
								}
								context.cmd.SetViewport(d.Viewport);
								context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1);
							});
						}
					}
					// With the imposter behind it, the far band writes to a texture of its own, which the imposter is laid behind.
					TextureHandle farOut = marched, farOutMotion = marchedMotion;
					if (runFarBand && imposterShown)
					{
						marchDesc.name = "FishCloudsMarchToImposter";
						motionDesc.name = "FishCloudsMarchMotionToImposter";
						farOut = renderGraph.CreateTexture(marchDesc);
						farOutMotion = renderGraph.CreateTexture(motionDesc);
					}
					TextureHandle[] slices = state.FarHandles;
					TextureHandle[] sliceInfos = state.FarInfoHandles;
					for (int i = 0; i < FarSlices && runFarBand; i++)
					{
						slices[i] = renderGraph.ImportTexture(state.Far[i]);
						sliceInfos[i] = renderGraph.ImportTexture(state.FarInfo[i]);
					}
					if (runFarBand)
					using (var builder = renderGraph.AddRasterRenderPass<MarchData>(FarBandName, out MarchData data))
					{
						data.Material = material;
						data.Pass = farPass;
						data.Source = near;
						data.Motion = nearMotion;
						data.FarSlices = slices;
						data.FarSliceInfos = sliceInfos;
						data.Marching = marching;
						builder.SetRenderAttachment(farOut, 0);
						builder.SetRenderAttachment(farOutMotion, 1);
						builder.SetRenderAttachment(slices[marching], 2);
						builder.SetRenderAttachment(sliceInfos[marching], 3);
						builder.UseTexture(near, AccessFlags.Read);
						builder.UseTexture(nearMotion, AccessFlags.Read);
						for (int i = 0; i < FarSlices; i++)
						{
							if (i != marching)
							{
								builder.UseTexture(slices[i], AccessFlags.Read);
								builder.UseTexture(sliceInfos[i], AccessFlags.Read);
							}
						}
						builder.UseAllGlobalTextures(true);
						if (resourceData.cameraDepthTexture.IsValid())
						{
							builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
						}
						builder.AllowPassCulling(false);
						builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
						{
							d.Material.SetTexture(NearId, d.Source);
							d.Material.SetTexture(NearMotionId, d.Motion);
							for (int i = 0; i < FarSlices; i++)
							{
								// The shader never fetches the marching slice, but WebGPU validates all
								// bound resources, including branches not taken. Replace its stale
								// previous-frame binding with declared read-only inputs so the MRT
								// outputs are never simultaneously bound as sampled textures.
								d.Material.SetTexture(FarSliceIds[i], i == d.Marching ? d.Source : d.FarSlices[i]);
								d.Material.SetTexture(FarSliceInfoIds[i], i == d.Marching ? d.Motion : d.FarSliceInfos[i]);
							}
							Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
						});
					}
					if (imposterShown)
					{
						// 1c. The far clouds read off the imposter, behind the near band (and the far band, when it ends where the
						// imposter begins).
						using (var builder = renderGraph.AddRasterRenderPass<ImposterData>(ImposterName, out ImposterData data))
						{
							data.Material = material;
							data.Pass = imposterPass;
							data.Near = runFarBand ? farOut : near;
							data.NearMotion = runFarBand ? farOutMotion : nearMotion;
							data.Layers = imposterNewer;
							data.OldLayers = imposterOlder;
							builder.SetRenderAttachment(marched, 0);
							builder.SetRenderAttachment(marchedMotion, 1);
							builder.UseTexture(data.Near, AccessFlags.Read);
							builder.UseTexture(data.NearMotion, AccessFlags.Read);
							for (int i = 0; i < imposterNewer.Length; i++)
							{
								builder.UseTexture(imposterNewer[i], AccessFlags.Read);
								// With one whole panorama it is both: declared once.
								if (imposterOlder != imposterNewer)
								{
									builder.UseTexture(imposterOlder[i], AccessFlags.Read);
								}
							}
							builder.UseAllGlobalTextures(true);
							if (resourceData.cameraDepthTexture.IsValid())
							{
								builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
							}
							builder.AllowPassCulling(false);
							builder.SetRenderFunc((ImposterData d, RasterGraphContext context) =>
							{
								d.Material.SetTexture(ImposterFrontId, d.Near);
								d.Material.SetTexture(ImposterFrontMotionId, d.NearMotion);
								for (int i = 0; i < d.Layers.Length; i++)
								{
									d.Material.SetTexture(ImposterLayerIds[i], d.Layers[i]);
									d.Material.SetTexture(ImposterOldLayerIds[i], d.OldLayers[i]);
								}
								Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
							});
						}
					}
				}

				// 2. Rebuild it at the buffer's resolution with the frames before it: this frame's tent
				// estimate, blended into the history carried with each cloud's own drift and clipped to
				// this frame's neighbourhood. Runs with the steadying off too — then it is only the
				// upscale — so the composite and everything reading the published buffer see one
				// resolution whatever the tier.
				// The kernel where it runs, the shader's pass 1 everywhere else: the same arithmetic.
				if (byCompute)
				{
					using (var builder = renderGraph.AddComputePass<ResolveData>(TemporalComputeName, out ResolveData data))
					{
						data.Compute = resolveCompute;
						data.Kernel = resolveKernel;
						data.Current = marched;
						data.CurrentMotion = marchedMotion;
						data.History = historyRead;
						data.HistoryWeight = weightRead;
						data.Depth = resourceData.cameraDepthTexture;
						data.Clouds = historyWrite;
						data.Weight = weightWrite;
						data.InverseViewProjection = viewProjection.inverse;
						data.PreviousViewProjection = state.PreviousViewProjection;
						data.Temporal = temporalParams;
						data.Motion = motion;
						data.Jitter = jitter;
						data.Upsample = upsample;
						data.Shell = shell;
						data.Options = options;
						data.Camera = new Vector4(position.x, position.y, position.z, 0f);
						// The fragment pass's -UNITY_MATRIX_V[2]: the view matrix's third row is the
						// camera's back.
						Vector4 back = view.GetRow(2);
						data.Forward = new Vector4(-back.x, -back.y, -back.z, 0f);
						data.DepthSize = new Vector4(screenWidth, screenHeight, 0f, 0f);
						data.ZBuffer = ZBufferParams(cameraData.camera);
						data.GroupsX = (outputWidth + ResolveGroup - 1) / ResolveGroup;
						data.GroupsY = (outputHeight + ResolveGroup - 1) / ResolveGroup;
						builder.UseTexture(marched, AccessFlags.Read);
						builder.UseTexture(marchedMotion, AccessFlags.Read);
						builder.UseTexture(historyRead, AccessFlags.Read);
						builder.UseTexture(weightRead, AccessFlags.Read);
						builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
						builder.UseTexture(historyWrite, AccessFlags.Write);
						builder.UseTexture(weightWrite, AccessFlags.Write);
						builder.AllowPassCulling(false);
						builder.SetRenderFunc((ResolveData d, ComputeGraphContext context) =>
						{
							ComputeCommandBuffer cmd = context.cmd;
							cmd.SetComputeMatrixParam(d.Compute, InverseVPId, d.InverseViewProjection);
							cmd.SetComputeMatrixParam(d.Compute, PreviousVPId, d.PreviousViewProjection);
							cmd.SetComputeVectorParam(d.Compute, TemporalId, d.Temporal);
							cmd.SetComputeVectorParam(d.Compute, MotionId, d.Motion);
							cmd.SetComputeVectorParam(d.Compute, JitterId, d.Jitter);
							cmd.SetComputeVectorParam(d.Compute, UpsampleId, d.Upsample);
							cmd.SetComputeVectorParam(d.Compute, ResolveShellId, d.Shell);
							cmd.SetComputeVectorParam(d.Compute, OptionsId, d.Options);
							cmd.SetComputeVectorParam(d.Compute, ResolveCameraId, d.Camera);
							cmd.SetComputeVectorParam(d.Compute, ResolveForwardId, d.Forward);
							cmd.SetComputeVectorParam(d.Compute, ResolveDepthSizeId, d.DepthSize);
							cmd.SetComputeVectorParam(d.Compute, ResolveZId, d.ZBuffer);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, CurrentId, d.Current);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, CurrentMotionId, d.CurrentMotion);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, HistoryId, d.History);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, HistoryWeightId, d.HistoryWeight);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, ResolveDepthId, d.Depth);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, ResolvedId, d.Clouds);
							cmd.SetComputeTextureParam(d.Compute, d.Kernel, ResolvedWeightId, d.Weight);
							cmd.DispatchComputeChecked(d.Compute, d.Kernel, d.GroupsX, d.GroupsY, 1);
						});
					}
				}
				else
				{
					using (var builder = renderGraph.AddRasterRenderPass<MarchData>(TemporalName, out MarchData data))
					{
						data.Material = material;
						data.Pass = 1;
						data.Source = marched;
						data.Motion = marchedMotion;
						data.History = historyRead;
						data.HistoryWeight = weightRead;
						builder.SetRenderAttachment(historyWrite, 0);
						builder.SetRenderAttachment(weightWrite, 1);
						builder.UseTexture(marched, AccessFlags.Read);
						builder.UseTexture(marchedMotion, AccessFlags.Read);
						builder.UseTexture(historyRead, AccessFlags.Read);
						builder.UseTexture(weightRead, AccessFlags.Read);
						// Depth, to keep each pixel to the samples that looked at what it looks at and to
						// carry the world's pixels by their own distance. Asked for, like every pass that
						// reads it: undeclared, it reads as the near plane.
						builder.UseAllGlobalTextures(true);
						if (resourceData.cameraDepthTexture.IsValid())
						{
							builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
						}
						builder.AllowPassCulling(false);
						builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
						{
							d.Material.SetTexture(CurrentId, d.Source);
							d.Material.SetTexture(CurrentMotionId, d.Motion);
							d.Material.SetTexture(HistoryId, d.History);
							d.Material.SetTexture(HistoryWeightId, d.HistoryWeight);
							Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
						});
					}
				}
				LastByCompute = byCompute;
				TextureHandle steadied = historyWrite;

				// 3. Composite: scattered light added, what is behind kept by the transmittance.
				using (var builder = renderGraph.AddRasterRenderPass<MarchData>(CompositeName, out MarchData data))
				{
					data.Material = material;
					data.Pass = 2;
					data.Source = steadied;
					// The march's distances, for how much of what is falling stands in front of the cloud laid over
					// the world (FishClouds.shader pass 2, FishCloudFallingInFront).
					data.Motion = marchedMotion;
					builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
					builder.UseTexture(steadied, AccessFlags.Read);
					builder.UseTexture(marchedMotion, AccessFlags.Read);
					// Only a buffer smaller than the screen (a tier that rebuilds at less than the
					// screen, or a screen past the cap) needs the depth here, to know which of its four
					// taps belong to this pixel — but it has to be asked for all the same. A pass that samples a texture it never declared gets whatever happens to be
					// bound — in reversed Z an undeclared depth reads as the near plane, which is not a
					// wrong answer so much as a confident one.
					builder.UseAllGlobalTextures(true);
					if (resourceData.cameraDepthTexture.IsValid())
					{
						builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
					}
					builder.AllowPassCulling(false);
					builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
					{
						d.Material.SetTexture(BufferId, d.Source);
						d.Material.SetTexture(CompositeMotionId, d.Motion);
						Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
					});
				}

				// 4. God rays: shafts from the sun, or from around a body eclipsing it. The clouds
				// are already in the frame, so they cast the shafts they should. Gathered at half the
				// march's size as before: the rebuilt clouds are sharper than a shaft needs.
				/* Not from under the water (the sky's glow showed on things under the sea): the shafts rake
				 * out from the sun across the frame, and under the surface the water's own pass (FishMMO/Water/Underwater)
				 * draws the sun's shafts as the water bends and scatters them. */
				/* Nor when the gather would find nothing anywhere in the frame (GodRaysReachFrame): the light behind the camera, or
				 * so far outside the frame that its fade or its reach ends before the frame's nearest edge. */
				if (GodRaysDrawn(sky, cameraData, viewProjection, screenWidth, screenHeight, width, height))
				{
					DrawGodRays(renderGraph, resourceData, sky, steadied, viewProjection, width / 2, height / 2);
				}

				// The sky bodies are drawn in the transparent queue, which runs after this composite,
				// so a moon or a planet is otherwise painted over the cloud that should be in front
				// of it. They read this buffer's transmittance to put themselves back behind it — and
				// so does the water, which is transparent too and otherwise cut the clouds off from
				// above (FishWaterFog.hlsl).
				//
				// Published here, on the CPU, and not with SetGlobalTexture inside the composite
				// pass: binding a graph-managed target as a global from within a raster pass upsets
				// RenderGraph's tracking of it and the whole frame comes out empty. The steadied
				// result lives in an imported RTHandle, which is a plain texture the rest of the
				// frame can read, so hand that over directly. Published with the steadying off as
				// well now: the rebuild writes the same buffer either way.
				RTHandle written = state.Clouds[1 - state.Index];
				bool published = written != null && written.rt != null;
				if (published)
				{
					Shader.SetGlobalTexture(BufferId, written.rt);
					/* Its texel size too, for the water, which lays these clouds back over itself with the
					 * composite's own depth-weighted taps (FishWaterFog.hlsl): a global texture's
					 * _TexelSize is not something to rely on being filled. The rebuilt buffer's, not the
					 * march's: at the screen's size those taps land half a pixel either side, which is
					 * one pixel read four times. */
					Shader.SetGlobalVector(BufferTexelId, new Vector4(1f / outputWidth, 1f / outputHeight, outputWidth, outputHeight));
				}
				// SkySystem clears this each frame before anything renders; raising it here is what
				// says the buffer above is real. Left at zero, the bodies do not attenuate at all,
				// which is the right way to fail: an unbound buffer samples as zero and would
				// otherwise read as "fully occluded" and empty the sky.
				// And the march's distances beside it (keptDistance), y 1 while they are this frame's: without them the water
				// leaves what is falling where its own fog put it.
				bool distancePublished = published && keptDistance != null && keptDistance.rt != null;
				if (distancePublished)
				{
					Shader.SetGlobalTexture(DistanceId, keptDistance.rt);
				}
				Shader.SetGlobalVector(ScreenId, new Vector4(published ? 1f : 0f, distancePublished ? 1f : 0f, 0f, 0f));

				state.PreviousViewProjection = viewProjection;
				state.PreviousPosition = position;
				state.PreviousDrift = drift;
				state.Valid = tier.Temporal;
				state.Index = 1 - state.Index;
				if (runFarBand)
				{
					state.FarViewProjection[marching] = viewProjection;
					state.FarValid[marching] = 1f;
				}
				else
				{
					// Not drawn this frame (no band, or the imposter stood in): nothing of it may be carried on later.
					state.FarValid = Vector4.zero;
				}
				if (nearQuarter)
				{
					state.NearPrevVP = viewProjection;
					state.NearPrevJitter = new Vector2(jitter.x, jitter.y);
					state.NearIndex = 1 - state.NearIndex;
					state.NearValid = true;
				}
				else
				{
					state.NearValid = false;
				}
				if (imposterOn)
				{
					state.ImposterRow += imposterRows;
					if (state.ImposterRow >= imposterSize)
					{
						state.ImposterRow = 0;
						state.CompleteImposter();
						state.ImposterCycle++;
					}
				}
				// Wrapped at a whole number of every cycle that reads it — the jitter's 64, the places'
				// 16, and the 64 x 16 over which SubPixel turns their order — so wrapping skips nothing.
				state.Frame = (state.Frame + 1) % (64 * SubPixelCycle);
				lastDrawn = state;
				if (cameraData.cameraType == CameraType.Game)
				{
					lastGameDrawn = state;
				}
			}

			/// <summary>
			/// Where inside its texel the march looks on a frame, in texels either side of the middle:
			/// <see cref="SubPixelPlace"/> of the frame's place.
			/// </summary>
			private static Vector2 SubPixel(int frame) => SubPixelPlace(SubPixelSlot(frame));

			/// <summary>
			/// A camera's history, made the right size. A new one, or one whose size has changed, is
			/// not valid until it has been drawn once: the first frame after it is built from this
			/// frame alone.
			/// </summary>
			private CloudHistory HistoryFor(Camera camera, int width, int height, bool randomWrite)
			{
				if (!histories.TryGetValue(camera, out CloudHistory state))
				{
					state = new CloudHistory();
					histories.Add(camera, state);
				}
				if (!state.Fits(width, height, randomWrite))
				{
					state.Allocate(width, height, randomWrite);
				}
				return state;
			}

			/// <summary>
			/// The shell floor the steadying may take as "no cloud below here", for this camera:
			/// x the floor (m), y the world's radius (m), z 1 when the camera stands below the floor and
			/// the skip applies at all (<c>FishResolveBelowClouds</c>).
			/// </summary>
			/// <remarks>
			/// The same figures the march runs from — SkySystem's <c>_FishCloudLayer</c>, already widened
			/// down to the lowest storm floor and to the ground whenever there is fog or rain haze to draw
			/// — so the skip can never disagree with what the march would have found. The camera's height
			/// is worked out here in double, over the same curved world.
			/// </remarks>
			private static Vector4 ResolveShell(Vector3 camera)
			{
				Vector4 layer = Shader.GetGlobalVector(CloudLayerId);
				bool drawn = layer.z > 0f && layer.y > layer.x;
				double radius = System.Math.Max(1000.0, layer.z);
				bool below = drawn && AltitudeOver(camera, radius) < layer.x - 1.0;
				return new Vector4(layer.x, (float)radius, below ? 1f : 0f, 0f);
			}

			/// <summary>
			/// This camera's <c>_ZBufferParams</c>, for the kernel, which is handed no camera globals: URP's
			/// own (ScriptableRenderer.SetPerCameraShaderVariables), so the kernel linearises depth to the
			/// same numbers the pass does.
			/// </summary>
			private static Vector4 ZBufferParams(Camera camera)
			{
				float near = camera.nearClipPlane;
				float far = camera.farClipPlane;
				float invNear = Mathf.Approximately(near, 0f) ? 0f : 1f / near;
				float invFar = Mathf.Approximately(far, 0f) ? 0f : 1f / far;
				float zc0 = 1f - far * invNear;
				float zc1 = far * invNear;
				var zBuffer = new Vector4(zc0, zc1, zc0 * invFar, zc1 * invFar);
				if (SystemInfo.usesReversedZBuffer)
				{
					zBuffer.y += zBuffer.x;
					zBuffer.x = -zBuffer.x;
					zBuffer.w += zBuffer.z;
					zBuffer.z = -zBuffer.z;
				}
				return zBuffer;
			}

			/// <summary>Lets go of the buffers of cameras that are gone, or have not drawn for a while.</summary>
			private void Forget(float now)
			{
				foreach (KeyValuePair<Camera, CloudHistory> entry in histories)
				{
					if (entry.Key == null || now - entry.Value.LastDrawn > ForgetAfterSeconds)
					{
						forgotten.Add(entry.Key);
					}
				}
				if (forgotten.Count == 0)
				{
					return;
				}
				foreach (Camera camera in forgotten)
				{
					CloudHistory state = histories[camera];
					state.Release();
					histories.Remove(camera);
					gapped.Remove(camera);
					if (lastDrawn == state)
					{
						lastDrawn = null;
					}
					if (lastGameDrawn == state)
					{
						lastGameDrawn = null;
					}
				}
				forgotten.Clear();
			}

			/// <summary>
			/// Gathers the light still reaching the camera from around the sun into shafts, and adds
			/// them to the frame.
			/// </summary>
			/// <remarks>
			/// A shaft is air lit by the sun beside air that is not. The gather finds, for each pixel,
			/// how much of the way to the light is open — cloud blocks by how little it lets through,
			/// the world only from far enough off to be a ridge — and the composite both lights the
			/// open air and darkens the shadowed lane beside it. How much there is to light is the
			/// medium: haze, mist and rain, with a small floor. During an eclipse the light comes from
			/// the ring around the body covering the sun, which is where the rays should rake out from.
			/// </remarks>
			/// <summary>
			/// Whether the light shafts are drawn for this camera: asked for, not from under the water, and with anything for the
			/// gather to find in the frame (<see cref="GodRaysReachFrame"/>, at the narrowest the frame may be taken to be).
			/// </summary>
			private static bool GodRaysDrawn(SkySystem sky, UniversalCameraData cameraData, Matrix4x4 viewProjection, int screenWidth, int screenHeight,
				int width, int height)
			{
				if (!(sky.GodRayIntensity > 0.001f) || !SkySystem.DrawGodRays || SurfaceWater.IsUnder(cameraData.camera.transform.position))
				{
					return false;
				}
				// Two-argument Mins: the three-argument one is the params float[] overload, an array a frame.
				float aspect = Mathf.Min(Mathf.Min(cameraData.camera.aspect, (float)screenWidth / Mathf.Max(1, screenHeight)),
					Mathf.Max(8, width / 2) / (float)Mathf.Max(8, height / 2));
				return GodRaysReachFrame(viewProjection, cameraData.worldSpaceCameraPos, sky.GodRayDirection, GodRayReach(sky), aspect);
			}

			private void DrawGodRays(RenderGraph renderGraph, UniversalResourceData resourceData, SkySystem sky, TextureHandle clouds, Matrix4x4 viewProjection, int width, int height)
			{
				material.SetMatrix(RayVPId, viewProjection);
				Vector3 direction = sky.GodRayDirection;
				material.SetVector(RayDirId, new Vector4(direction.x, direction.y, direction.z, 0f));
				float reach = GodRayReach(sky);
				float medium = sky.GodRayMedium;
				// Falloff per screen height, how near the world has to be to be left out of it, reach, taps.
				// Near things are left out on purpose: only cloud and distant terrain cast a shaft.
				material.SetVector(RayParamsId, new Vector4(1.6f, 400f, reach, 32f));
				material.SetVector(RayMaskId, new Vector4(0.25f, 0.2f, sky.GodRayEclipse, 0f));
				// The thicker the air, the less of it a shaft needs in front of a hillside to show.
				// The clouds are translucent: below 0.2 of the light they block, above 0.85 they pass.
				material.SetVector(RayAirId, new Vector4(medium, Mathf.Lerp(8000f, 1200f, medium), 0.2f, 0.85f));
				// The lanes answer to the same strength as the light: no shafts, no shadows of them.
				material.SetVector(RayLaneId, new Vector4(0.9f * Mathf.Clamp01(sky.GodRayIntensity), 0f, 0f, 0f));
				Color colour = sky.GodRayColor;
				colour.a = sky.GodRayIntensity * 3f;
				material.SetColor(RayColorId, colour);

				var rayDesc = new TextureDesc(Mathf.Max(8, width), Mathf.Max(8, height))
				{
					colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
					name = "FishGodRays",
					clearBuffer = false,
					filterMode = FilterMode.Bilinear,
					wrapMode = TextureWrapMode.Clamp,
				};
				TextureHandle rays = renderGraph.CreateTexture(rayDesc);

				using (var builder = renderGraph.AddRasterRenderPass<MarchData>(RayName, out MarchData data))
				{
					data.Material = material;
					data.Pass = 4;
					data.Source = resourceData.activeColorTexture;
					data.Clouds = clouds;
					builder.SetRenderAttachment(rays, 0);
					builder.UseTexture(resourceData.activeColorTexture, AccessFlags.Read);
					builder.UseTexture(clouds, AccessFlags.Read);
					// The depth texture has to be asked for here too: by this point in the frame its last
					// reader was the march, and without this it is gone and every pixel reads as solid.
					if (resourceData.cameraDepthTexture.IsValid())
					{
						builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
					}
					builder.UseAllGlobalTextures(true);
					builder.AllowPassCulling(false);
					builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
					{
						d.Material.SetTexture(RaySourceId, d.Source);
						d.Material.SetTexture(RayCloudsId, d.Clouds);
						Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
					});
				}

				using (var builder = renderGraph.AddRasterRenderPass<MarchData>(RayCompositeName, out MarchData data))
				{
					data.Material = material;
					data.Pass = 5;
					data.Source = rays;
					builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
					builder.UseTexture(rays, AccessFlags.Read);
					// This pass reads the depth too — how much air stands in front of each pixel, at the
					// screen's own resolution — and an undeclared depth reads as the near plane, which
					// would make every pixel "a wall at arm's length" and the shafts vanish without a word.
					builder.UseAllGlobalTextures(true);
					if (resourceData.cameraDepthTexture.IsValid())
					{
						builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
					}
					builder.AllowPassCulling(false);
					builder.SetRenderFunc((MarchData d, RasterGraphContext context) =>
					{
						d.Material.SetTexture(RayBufferId, d.Source);
						Blitter.BlitTexture(context.cmd, Vector2.one, d.Material, d.Pass);
					});
				}
			}

			/// <summary>
			/// One camera's clouds as the frames have built them up: two buffers of clouds and two of
			/// weights, read from one of each pair and written to the other, turn about.
			/// </summary>
			private sealed class CloudHistory
			{
				/// <summary>rgb scattered light, a transmittance, at the rebuilt size.</summary>
				public readonly RTHandle[] Clouds = new RTHandle[2];

				/// <summary>
				/// What each pixel of those is worth: the weight of the samples behind it, capped where
				/// the history settles. Half floats — a byte could not hold the small steps a pixel's
				/// weight grows by between samples, and would round them away.
				/// </summary>
				public readonly RTHandle[] Weight = new RTHandle[2];

				/// <summary>Which of each pair holds the latest.</summary>
				public int Index;
				public bool Valid;

				/// <summary>The far band's four slices (pass CloudFarBand) at the march's size: rgb, a transmittance; and x the
				/// slice's mean distance (km), y its wind gain, z where its ray ended (km), w 1 when real. One is written a
				/// frame, each with the view it was drawn with.</summary>
				public readonly RTHandle[] Far = new RTHandle[FarSlices];
				/// <summary>
				/// The far imposter: three panoramas, each three layers' light and their transmittance (FishClouds passes 11
				/// and 12) — the two newest whole ones, the newer faded in over the older on screen while the third is built.
				/// One panorama refreshed in place showed its refresh as a front of rows crossing the sky, and took most of a
				/// dozen sweeps to follow a change.
				/// </summary>
				public readonly RTHandle[][] Imposter = { new RTHandle[4], new RTHandle[4], new RTHandle[4] };
				/// <summary>The graph's handles to each panorama's layers and to the far slices, this frame's: kept, not made each frame.</summary>
				public readonly TextureHandle[][] ImposterHandles = { new TextureHandle[4], new TextureHandle[4], new TextureHandle[4] };
				public readonly TextureHandle[] FarHandles = new TextureHandle[FarSlices];
				public readonly TextureHandle[] FarInfoHandles = new TextureHandle[FarSlices];
				/// <summary>Each panorama's moment: where the camera stood and how far the low clouds had drifted when it was begun.</summary>
				public readonly Vector3[] ImposterCamera = new Vector3[3];
				public readonly Vector2[] ImposterDrift = new Vector2[3];
				public int ImposterSize;
				/// <summary>Where the camera stood last frame and how fast it has been going (m/s, eased), for hurrying the refresh (FarImposterMoveMetres).</summary>
				public Vector3 ImposterLastPosition;
				public bool ImposterPositionKnown;
				public float ImposterSpeed;
				/// <summary>The layout the panoramas were marched for: where the imposter begins, its layers' splits, the hand-over's width.</summary>
				public Vector4 ImposterLayout;
				/// <summary>The next row of the panorama being built, and the fraction of a row owed to it (a refresh by time).</summary>
				public int ImposterRow;
				public float ImposterRowCarry;
				/// <summary>Which panorama is being built, which is the newest whole one, and which the one before it (−1: none yet).</summary>
				public int ImposterBuild;
				public int ImposterNewest = -1;
				public int ImposterOlder = -1;
				/// <summary>Whether there is a whole panorama to draw.</summary>
				public bool ImposterFilled => ImposterNewest >= 0;

				/// <summary>Nothing whole: the next panorama is built from scratch, all of it marched.</summary>
				public void ResetImposter()
				{
					ImposterNewest = -1;
					ImposterOlder = -1;
					ImposterRow = 0;
					ImposterRowCarry = 0f;
				}

				/// <summary>The panorama being built is whole: it is the newest, the newest before it the older, and the third is built next.</summary>
				public void CompleteImposter()
				{
					ImposterOlder = ImposterNewest;
					ImposterNewest = ImposterBuild;
					for (int i = 0; i < Imposter.Length; i++)
					{
						if (i != ImposterNewest && i != ImposterOlder)
						{
							ImposterBuild = i;
							break;
						}
					}
				}
				/// <summary>The near march kept for the next frame at a quarter rate (NearMarchEvery 4): this frame's and last.</summary>
				public readonly RTHandle[] NearMarch = new RTHandle[2];
				public readonly RTHandle[] NearMarchMotion = new RTHandle[2];
				public int NearIndex;
				public bool NearValid;
				public Matrix4x4 NearPrevVP = Matrix4x4.identity;
				public Vector2 NearPrevJitter;

				public bool NearFits(int width, int height) => NearMarch[0] != null && NearMarch[0].rt != null && NearMarch[0].rt.width == width && NearMarch[0].rt.height == height;

				public void AllocateNear(int width, int height)
				{
					ReleaseNear();
					for (int i = 0; i < 2; i++)
					{
						NearMarch[i] = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
							filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: $"FishCloudsNear{i}");
						NearMarchMotion[i] = RTHandles.Alloc(width, height, colorFormat: MotionFormat(),
							filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: $"FishCloudsNearMotion{i}");
					}
					NearValid = false;
				}

				public void ReleaseNear()
				{
					for (int i = 0; i < 2; i++)
					{
						NearMarch[i]?.Release();
						NearMarch[i] = null;
						NearMarchMotion[i]?.Release();
						NearMarchMotion[i] = null;
					}
					NearValid = false;
				}

				/// <summary>
				/// The march's last distances when the near march's own kept target is not the last (a far band, or the near
				/// march at full rate): written by the last march pass and published for the water after the composite.
				/// </summary>
				public RTHandle Distance;

				public bool DistanceFits(int width, int height) => Distance != null && Distance.rt != null && Distance.rt.width == width && Distance.rt.height == height;

				public void AllocateDistance(int width, int height)
				{
					ReleaseDistance();
					Distance = RTHandles.Alloc(width, height, colorFormat: MotionFormat(),
						filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: "FishCloudsDistance");
				}

				public void ReleaseDistance()
				{
					Distance?.Release();
					Distance = null;
				}

				/// <summary>Whether the far band's slices were last laid out to end at the imposter's start.</summary>
				public bool FarBeforeImposter;
				public int ImposterCycle;

				public void AllocateImposter(int size)
				{
					ReleaseImposter();
					// Packed: light in 11/11/10-bit floats (no alpha is read: the panorama is not blended in place any more)
					// and the transmittances in 10-bit fixed point — three panoramas in half again the memory of the one at
					// half floats (48 MB at 1024, against 32), where the platform can render to them.
					GraphicsFormat lightFormat = ImposterFormat(GraphicsFormat.B10G11R11_UFloatPack32);
					GraphicsFormat throughFormat = ImposterFormat(GraphicsFormat.A2B10G10R10_UNormPack32);
					var clear = new CommandBuffer { name = "Fish Clouds (far imposter clear)" };
					for (int set = 0; set < Imposter.Length; set++)
					{
						for (int i = 0; i < Imposter[set].Length; i++)
						{
							Imposter[set][i] = RTHandles.Alloc(size, size, colorFormat: i == 3 ? throughFormat : lightFormat,
								filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: $"FishCloudsImposter{set}_{i}");
							// Cleared once: a new texture may hold anything, and the build blends with it — a NaN carried into a
							// panorama would be carried on in every one after it.
							clear.SetRenderTarget(Imposter[set][i]);
							clear.ClearRenderTarget(false, true, i == 3 ? Color.white : Color.clear);
						}
					}
					Graphics.ExecuteCommandBuffer(clear);
					clear.Release();
					ImposterSize = size;
					ImposterBuild = 0;
					ResetImposter();
				}

				/// <summary>The packed format where it can be rendered to and filtered, half floats where not.</summary>
				private static GraphicsFormat ImposterFormat(GraphicsFormat packed) =>
					SystemInfo.IsFormatSupported(packed, GraphicsFormatUsage.Render) && SystemInfo.IsFormatSupported(packed, GraphicsFormatUsage.Linear)
						? packed
						: GraphicsFormat.R16G16B16A16_SFloat;

				public void ReleaseImposter()
				{
					for (int set = 0; set < Imposter.Length; set++)
					{
						for (int i = 0; i < Imposter[set].Length; i++)
						{
							Imposter[set][i]?.Release();
							Imposter[set][i] = null;
						}
					}
					ImposterSize = 0;
					ImposterBuild = 0;
					ResetImposter();
				}
				public readonly RTHandle[] FarInfo = new RTHandle[FarSlices];
				public readonly Matrix4x4[] FarViewProjection = new Matrix4x4[FarSlices];
				public Vector4 FarValid;

				public bool FarFits(int width, int height)
				{
					for (int i = 0; i < FarSlices; i++)
					{
						if (Far[i] == null || Far[i].rt == null || FarInfo[i] == null || FarInfo[i].rt == null
							|| Far[i].rt.width != width || Far[i].rt.height != height)
						{
							return false;
						}
					}
					return true;
				}

				public void AllocateFar(int width, int height)
				{
					ReleaseFar();
					for (int i = 0; i < FarSlices; i++)
					{
						Far[i] = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
							filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: $"FishCloudsFar{i}");
						FarInfo[i] = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
							filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: $"FishCloudsFarInfo{i}");
					}
					FarValid = Vector4.zero;
				}

				public void ReleaseFar()
				{
					for (int i = 0; i < FarSlices; i++)
					{
						Far[i]?.Release();
						Far[i] = null;
						FarInfo[i]?.Release();
						FarInfo[i] = null;
					}
					FarValid = Vector4.zero;
				}
				public Matrix4x4 PreviousViewProjection = Matrix4x4.identity;
				public Vector3 PreviousPosition;
				public Vector2 PreviousDrift;
				public int Frame;
				public float LastDrawn;
				/// <summary>The <see cref="WeatherClient.Snaps"/> this history was last drawn under.</summary>
				public uint Snaps;
				/// <summary>Whether the buffers were made for the kernel to write.</summary>
				public bool RandomWrite;

				public Texture Latest => Clouds[Index] != null ? Clouds[Index].rt : null;

				public bool Fits(int width, int height, bool randomWrite)
				{
					if (randomWrite != RandomWrite)
					{
						return false;
					}
					for (int i = 0; i < 2; i++)
					{
						if (Clouds[i] == null || Clouds[i].rt == null || Weight[i] == null || Weight[i].rt == null
							|| Clouds[i].rt.width != width || Clouds[i].rt.height != height)
						{
							return false;
						}
					}
					return true;
				}

				/// <param name="randomWrite">
				/// Made so the kernel can write them as well as the pass draw into them: decided by what
				/// the machine can do, not by which of the two runs this frame, so a frame that falls back
				/// to the pass keeps its history.
				/// </param>
				public void Allocate(int width, int height, bool randomWrite)
				{
					Release();
					GraphicsFormat weightFormat = WeightFormat(randomWrite);
					if (weightFormat == GraphicsFormat.None)
					{
						randomWrite = false;
						weightFormat = WeightFormat(false);
					}
					for (int i = 0; i < 2; i++)
					{
						Clouds[i] = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
							filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, enableRandomWrite: randomWrite, name: $"FishCloudsHistory{i}");
						Weight[i] = RTHandles.Alloc(width, height, colorFormat: weightFormat,
							filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, enableRandomWrite: randomWrite, name: $"FishCloudsHistoryWeight{i}");
					}
					RandomWrite = randomWrite;
					Index = 0;
					Valid = false;
				}

				public void Release()
				{
					for (int i = 0; i < 2; i++)
					{
						Clouds[i]?.Release();
						Clouds[i] = null;
						Weight[i]?.Release();
						Weight[i] = null;
					}
					Valid = false;
					ReleaseFar();
					ReleaseImposter();
					ReleaseNear();
					ReleaseDistance();
				}
			}
		}
	}

	/// <summary>
	/// The cloud reconstruction options under trial (issue #238), each independent, each off by default,
	/// and off is the rendering exactly as it was. Asked for: "Towers from 12 km and Above the deck look very
	/// spotty … can we add some blending/smoothing without major costs?" — rendered one at a time and
	/// together so the most realistic can be chosen.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Two artefacts were seen in full-resolution crops of the probe stills (Balanced, a marched texel
	/// four pixels across): flat rectangular patches a texel or a few wide, and speckle inside the
	/// clouds, each pixel its own ray's answer.
	/// </para>
	/// <list type="bullet">
	/// <item><b>A, smooth kernel</b> — the steadying's current estimate reads the nine texels round a
	/// pixel through the quadratic B-spline (never negative, continuous where the nearest texel changes)
	/// in place of the tent over the nearest four: smoother still, a little wider. Since the temporal
	/// upsampler (FishCloudResolve.hlsl) this is the only thing A changes.</item>
	/// <item><b>B, confidence blur</b> — belonged to the steadying the temporal upsampler replaced (a halo
	/// lent to a pixel with few samples of its own); the steadying no longer reads it. Kept only so
	/// the probes' lists still parse: delete it (and <see cref="BlurSigma2"/>) once no probe asks for it.</item>
	/// <item><b>C, footprint-limited detail</b> — the eddies' octaves and the edge's ramp are drawn no
	/// finer than <see cref="FootprintTexels"/> marched texels (2 by default: the finest a single frame's
	/// grid can carry, Nyquist), where the share has been half a texel.</item>
	/// <item><b>D, low-discrepancy jitter</b> — the rays' phase keeps its spatial pattern and moves on
	/// in time stratified over a cycle and by the golden ratio between cycles (<see cref="JitterPhase"/>).
	/// Always on; the letter is only printed. Delete it with B.</item>
	/// </list>
	/// <para>
	/// E (more rays: <c>FISHMMO_WEATHER_VARIANT=res=…</c>) and F (a longer probe settle:
	/// <c>FISHMMO_CAPTURE_WARM_FRAMES</c>) are the probes' own, not options here.
	/// </para>
	/// </remarks>
	public struct CloudOptions
	{
		/// <summary>A: the smooth fill.</summary>
		public bool SmoothFill;
		/// <summary>B: the confidence blur.</summary>
		public bool ConfidenceBlur;
		/// <summary>C: the finest the eddies and the edge are drawn, in marched texels; 0 is off.</summary>
		public float FootprintTexels;
		/// <summary>D: the rays' low-discrepancy phase.</summary>
		public bool LowDiscrepancyJitter;

		/// <summary>
		/// Option C's floor when it is asked for without a number: two marched texels. One frame's march
		/// is a grid of samples a texel apart, and a pattern finer than twice that spacing cannot be told
		/// from a coarser one by it (Nyquist): drawn anyway it comes back as a different answer from each
		/// frame's grid — speckle — and the three-by-three of samples the steadying holds its history to
		/// no longer brackets what the pixel is. An octave is drawn in full while its cell is twice the
		/// floor and gone by the floor (FishCloudDetailResolved), so at 2 nothing finer than two texels
		/// is drawn and everything from four is.
		/// </summary>
		public const float DefaultFootprintTexels = 2f;

		/// <summary>The most option C may be set to: past eight texels it would erase the clouds' eddies at any distance.</summary>
		public const float MaxFootprintTexels = 8f;

		/// <summary>(√5 − 1) / 2: the step that leaves a sequence of phases most evenly spread however many are taken (Roberts 2018).</summary>
		public const double GoldenRatioConjugate = 0.6180339887498949;

		/// <summary>Whether any of the options is on.</summary>
		public bool Any => SmoothFill || ConfidenceBlur || FootprintTexels > 0f || LowDiscrepancyJitter;

		/// <summary>
		/// The options named in <paramref name="list"/>: letters A–D separated by commas, semicolons or
		/// spaces, any case; C may carry its floor as <c>C=1.5</c> (a bare C is
		/// <see cref="DefaultFootprintTexels"/>, <c>C=0</c> is off). Anything else is ignored and handed
		/// back in <paramref name="ignored"/>, so the probe can say it did not understand it rather than
		/// render something other than what was asked. Null or empty is every option off.
		/// </summary>
		public static CloudOptions Parse(string list, out string ignored)
		{
			var options = new CloudOptions();
			ignored = string.Empty;
			if (string.IsNullOrWhiteSpace(list))
			{
				return options;
			}
			foreach (string raw in list.Split(new[] { ',', ';', ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
			{
				string token = raw.Trim();
				string name = token;
				string value = null;
				int equals = token.IndexOf('=');
				if (equals >= 0)
				{
					name = token.Substring(0, equals).Trim();
					value = token.Substring(equals + 1).Trim();
				}
				bool understood = true;
				switch (name.ToUpperInvariant())
				{
					case "A":
						options.SmoothFill = value == null;
						understood = value == null;
						break;
					case "B":
						options.ConfidenceBlur = value == null;
						understood = value == null;
						break;
					case "C":
						if (value == null)
						{
							options.FootprintTexels = DefaultFootprintTexels;
						}
						else if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float texels)
							&& !float.IsNaN(texels) && !float.IsInfinity(texels))
						{
							options.FootprintTexels = Mathf.Clamp(texels, 0f, MaxFootprintTexels);
						}
						else
						{
							understood = false;
						}
						break;
					case "D":
						options.LowDiscrepancyJitter = value == null;
						understood = value == null;
						break;
					default:
						understood = false;
						break;
				}
				if (!understood)
				{
					ignored = ignored.Length == 0 ? token : ignored + "," + token;
				}
			}
			return options;
		}

		/// <summary><see cref="Parse(string, out string)"/>, dropping what it did not understand.</summary>
		public static CloudOptions Parse(string list) => Parse(list, out _);

		/// <summary>The options as the probes name them, e.g. <c>A,C=2,D</c>; <c>none</c> when all are off.</summary>
		public override string ToString()
		{
			var parts = new List<string>(4);
			if (SmoothFill)
			{
				parts.Add("A");
			}
			if (ConfidenceBlur)
			{
				parts.Add("B");
			}
			if (FootprintTexels > 0f)
			{
				parts.Add("C=" + FootprintTexels.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
			}
			if (LowDiscrepancyJitter)
			{
				parts.Add("D");
			}
			return parts.Count == 0 ? "none" : string.Join(",", parts);
		}

		/// <summary>
		/// How much of a ray's cone the finest detail is drawn down to (SkySystem's
		/// <c>_FishCloudShapeParams.x</c>): <paramref name="share"/> as it is, or with option C on, never
		/// under its floor. The one number reaches both things C limits — which octaves of the eddies are
		/// drawn (FishCloudDetailResolved) and how narrow an edge's ramp may be (FishCloudEdgeRampWidth) —
		/// since both already scale with it, so C needs no shader of its own.
		/// </summary>
		/// <remarks>
		/// The cone is a rebuilt pixel's (FishCloudsFeature's spread: each ray answers for one
		/// pixel), and C's floor is in marched texels, so the floor is taken across by
		/// <see cref="FishCloudsFeature.PixelsPerMarchedTexel"/>. Without C the share is untouched.
		/// </remarks>
		public float DetailConeShare(float share) => DetailConeShare(share, FishCloudsFeature.PixelsPerMarchedTexel);

		/// <summary><see cref="DetailConeShare(float)"/> with <paramref name="pixelsPerTexel"/> rebuilt pixels to a marched texel.</summary>
		public float DetailConeShare(float share, float pixelsPerTexel) =>
			FootprintTexels > 0f ? Mathf.Max(share, FootprintTexels * Mathf.Max(1f, pixelsPerTexel)) : share;

		/// <summary>
		/// The options as the cloud shader reads them (<c>_FishCloudOptions</c>): x A (the B-spline kernel),
		/// y B, z D, each 1 on and 0 off — y and z are no longer read, only kept so the probes still print
		/// what was asked; w the light march's phase on <paramref name="frame"/> (<see cref="JitterPhase"/>),
		/// whatever the options: D's phase became the march's own.
		/// </summary>
		public Vector4 ShaderVector(int frame)
		{
			return new Vector4(SmoothFill ? 1f : 0f, ConfidenceBlur ? 1f : 0f, LowDiscrepancyJitter ? 1f : 0f, JitterPhase(frame));
		}

		/// <summary>
		/// The frame's phase for <paramref name="frame"/>, 0..1: what turns the rays' phase and the light march's
		/// samples. The rays' per-texel part is blue noise (FishCloudRayPhase, FishCloudPhase.hlsl); over
		/// interleaved gradient noise this same phase drew a lattice over every cloud base.
		/// </summary>
		/// <remarks>
		/// <para>
		/// On one frame every texel is looked through at the same place (<see cref="FishCloudsFeature.SubPixelSlot"/>),
		/// so the frame's phase is also that place's. What averages a rebuilt pixel's noise away is the phases
		/// of the samples that land near it — its own place and its neighbours', which the steadying's tent
		/// weighs most — so those must be as different as possible.
		/// </para>
		/// <para>
		/// The phase is the place's Bayer value over sixteen plus the golden ratio times the cycle. Within a
		/// cycle the sixteen places take the sixteen sixteenths once each, so a texel's rays cover the step
		/// evenly; neighbouring places differ by three to eight sixteenths, because the Bayer matrix puts
		/// its far-apart values side by side; and each place's own phases, a cycle apart, are the
		/// golden-ratio sequence, which stays evenly spread however many have been taken.
		/// </para>
		/// <para>
		/// It was the place's value BIT-REVERSED over sixteen (formerly), chosen so consecutive frames
		/// were half a step apart. Bit-reversing the Bayer matrix gives a Morton ramp: 0 1 4 5 / 3 2 7 6 /
		/// 12 13 8 9 / 15 14 11 10 — neighbouring places a sixteenth apart. Each pixel was then steadied from
		/// samples of nearly one phase, its own, and the step error that phase leaves ramped smoothly across
		/// the texel's four pixels and jumped at its edge, where the next texel's noise began: a scale
		/// pattern four pixels across, re-rolled every sixteen frames, that no amount of averaging removed.
		/// The diagnostics' Decorrelated Ray Phase off brings it back (<see cref="JitterPhaseLegacy"/>).
		/// </para>
		/// </remarks>
		public static float JitterPhase(int frame)
		{
			frame = Mathf.Max(0, frame);
			int slot = FishCloudsFeature.SubPixelSlot(frame);
			int cycle = frame / FishCloudsFeature.SubPixelPlaces;
			double phase = cycle * GoldenRatioConjugate + slot / 16.0;
			return (float)(phase - System.Math.Floor(phase));
		}

		/// <summary>
		/// The rays' phase as it was formerly: the place's value bit-reversed, so neighbouring places
		/// took nearly the same phase (see <see cref="JitterPhase"/>). For the diagnostics only.
		/// </summary>
		public static float JitterPhaseLegacy(int frame)
		{
			frame = Mathf.Max(0, frame);
			int slot = FishCloudsFeature.SubPixelSlot(frame);
			int cycle = frame / FishCloudsFeature.SubPixelPlaces;
			double phase = cycle * GoldenRatioConjugate + BitReversed(slot, 4) / 16.0;
			return (float)(phase - System.Math.Floor(phase));
		}

		/// <summary>The low <paramref name="bits"/> bits of <paramref name="value"/> in reverse order.</summary>
		private static int BitReversed(int value, int bits)
		{
			int result = 0;
			for (int i = 0; i < bits; i++)
			{
				result = (result << 1) | ((value >> i) & 1);
			}
			return result;
		}

		/// <summary>
		/// Option A's kernel along one axis, <paramref name="x"/> texels from a sample: the quadratic
		/// B-spline, ¾ − x² to |x| = ½ and ½(3/2 − |x|)² to 3/2 (de Boor 1978). Twin of FishResolveKernel's
		/// option-A branch (FishCloudResolve.hlsl).
		/// </summary>
		public static float BSpline(float x)
		{
			float a = Mathf.Abs(x);
			if (a <= 0.5f)
			{
				return 0.75f - a * a;
			}
			float tail = Mathf.Clamp01(1.5f - a);
			return 0.5f * tail * tail;
		}

		/// <summary>
		/// Option B's halo width, as a variance in pixels², for a pixel with <paramref name="confidence"/>
		/// behind it when a marched texel spans <paramref name="perTexel"/> pixels: σ₀² plus the rest of the
		/// way to perTexel²/2π — the width that gathers one sample's worth a frame — over 1 + confidence.
		/// No longer read by the steadying (option B is inert since the temporal upsampler).
		/// </summary>
		public static float BlurSigma2(float confidence, float perTexel)
		{
			float sharp = FishCloudsFeature.SampleSigmaPixels * FishCloudsFeature.SampleSigmaPixels;
			float wide = perTexel * perTexel / (2f * Mathf.PI);
			return sharp + Mathf.Max(0f, wide - sharp) / (1f + Mathf.Max(0f, confidence));
		}

		/// <summary>
		/// How many of the sixteen places a cycle land in each pixel, never less than one: sixteen over
		/// perTexel² pixels. It was what option A faded its fill out over, before the temporal upsampler of
		/// the steadying no longer reads it.
		/// </summary>
		public static float FillCycleWeight(float perTexel)
		{
			return Mathf.Max(1f, FishCloudsFeature.SubPixelPlaces / Mathf.Max(1f, perTexel * perTexel));
		}
	}

	/// <summary>
	/// The steadying's per-pixel arithmetic (FishCloudResolve in FishCloudResolve.hlsl) in C#, so its shape
	/// can be tested without a GPU: the current estimate's kernel, the reprojection of a cloud carried by
	/// its own band's drift, the variance clip, and the moving average.
	/// </summary>
	/// <remarks>
	/// Twin of the shader, constant for constant; change both together. What it leaves out is what the
	/// shader does with surfaces (the depth test that keeps a post from the sky's texels) and the
	/// platform's UV flip, which the tests do not need.
	/// </remarks>
	public static class CloudResolveTwin
	{
		/// <summary>Standard deviations of this frame's texels a history may stand from their mean (FISH_RESOLVE_GAMMA).</summary>
		public const float Gamma = 1.25f;
		/// <summary>The least a standard deviation is taken to be, of full scale (FISH_RESOLVE_SIGMA_FLOOR).</summary>
		public const float SigmaFloor = 0.002f;
		/// <summary>Opacity below which the texels round a pixel saw no cloud to reproject by (FISH_RESOLVE_CLOUD_SEEN).</summary>
		public const float CloudSeen = 0.0005f;
		/// <summary>How big a change a hard clip must be before it lets go (<c>_FishCloudUpsample.z</c>, the diagnostics' default).</summary>
		public const float ResetChange = VolumetricCloudDiagnostics.DefaultHistoryResetChange;
		/// <summary>The brightness a change is measured against at the least (FISH_RESOLVE_CHANGE_FLOOR).</summary>
		public const float ChangeFloor = 0.005f;

		/// <summary>The tent, max(0, 1 − |x|): the current estimate's kernel along one axis, x texels from a sample.</summary>
		public static float Tent(float x) => Mathf.Max(0f, 1f - Mathf.Abs(x));

		/// <summary>FishResolveKernel: the tent per axis, or option A's quadratic B-spline (<see cref="CloudOptions.BSpline"/>).</summary>
		public static float Kernel(Vector2 apart, bool bSpline) => bSpline
			? CloudOptions.BSpline(apart.x) * CloudOptions.BSpline(apart.y)
			: Tent(apart.x) * Tent(apart.y);

		/// <summary>HLSL's smoothstep(edge0, edge1, x) — not Mathf.SmoothStep, whose arguments mean something else.</summary>
		public static float SmoothStep(float edge0, float edge1, float x)
		{
			float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
			return t * t * (3f - 2f * t);
		}

		/// <summary>FishResolveToYCoCg: premultiplied light to luma and two chroma axes, transmittance as it is.</summary>
		public static Vector4 ToYCoCg(Vector4 value) => new Vector4(
			0.25f * value.x + 0.5f * value.y + 0.25f * value.z,
			0.5f * value.x - 0.5f * value.z,
			-0.25f * value.x + 0.5f * value.y - 0.25f * value.z,
			value.w);

		/// <summary>FishResolveFromYCoCg, the exact inverse of <see cref="ToYCoCg"/>.</summary>
		public static Vector4 FromYCoCg(Vector4 value) => new Vector4(
			value.x + value.y - value.z,
			value.x + value.z,
			value.x - value.y - value.z,
			value.w);

		/// <summary>
		/// FishResolveClip: <paramref name="history"/> clipped toward <paramref name="mean"/> onto the box
		/// mean ± <paramref name="extent"/>, along the line between them; <paramref name="units"/> is how far
		/// out it stood, in box half-widths (≤ 1 inside, where it is returned untouched).
		/// </summary>
		public static Vector4 Clip(Vector4 history, Vector4 mean, Vector4 extent, out float units)
		{
			Vector4 offset = history - mean;
			units = 0f;
			for (int i = 0; i < 4; i++)
			{
				units = Mathf.Max(units, Mathf.Abs(offset[i]) / Mathf.Max(extent[i], 1e-6f));
			}
			return units > 1f ? mean + offset / units : history;
		}

		/// <summary>
		/// Step 3 for a whole pixel: <paramref name="history"/> clipped to the mean ± γσ of
		/// <paramref name="neighbours"/> (this frame's three-by-three texels) in YCoCg and transmittance.
		/// </summary>
		public static Vector4 Rectify(Vector4 history, IList<Vector4> neighbours, out float units)
		{
			Vector4 sum = Vector4.zero, squares = Vector4.zero;
			foreach (Vector4 value in neighbours)
			{
				Vector4 y = ToYCoCg(value);
				sum += y;
				squares += Vector4.Scale(y, y);
			}
			float n = Mathf.Max(1, neighbours.Count);
			Vector4 mean = sum / n;
			var extent = new Vector4();
			for (int i = 0; i < 4; i++)
			{
				extent[i] = Gamma * (Mathf.Sqrt(Mathf.Max(0f, squares[i] / n - mean[i] * mean[i])) + SigmaFloor);
			}
			return FromYCoCg(Clip(ToYCoCg(history), mean, extent, out units));
		}

		/// <summary>How much of its frames a history keeps after the clip pulled it <paramref name="units"/> box half-widths.</summary>
		public static float Keeps(float units) => 1f - SmoothStep(1f, 3f, units);

		/// <summary>
		/// How real a change of <paramref name="change"/> (a share of the brightness, or of the opacity) is,
		/// 0..1, against <paramref name="threshold"/>: none under half of it, all of it over one and a half.
		/// A threshold of 0 takes every change as real (the old way).
		/// </summary>
		public static float Real(float change, float threshold = ResetChange) =>
			threshold > 0f ? SmoothStep(0.5f * threshold, 1.5f * threshold, change) : 1f;

		/// <summary>
		/// The frames a history of <paramref name="frames"/> keeps after the clip pulled it
		/// <paramref name="units"/> box half-widths, when it stood <paramref name="change"/> off (a share):
		/// let go of by how far out it stood, but only as far as the change is real.
		/// </summary>
		public static float FramesAfterClip(float frames, float units, float change, float threshold = ResetChange) =>
			frames * (1f - SmoothStep(1f, 3f, units) * Real(change, threshold));

		/// <summary>
		/// Step 4: the moving average. <paramref name="frames"/> behind the history (0 for none), capped at
		/// <paramref name="settled"/>: this frame counts for one part in (frames + 1).
		/// </summary>
		public static Vector4 Blend(Vector4 history, float frames, Vector4 current, float settled, out float framesAfter)
		{
			framesAfter = Mathf.Min(frames + 1f, Mathf.Max(1f, settled));
			return Vector4.Lerp(history, current, 1f / framesAfter);
		}

		/// <summary>
		/// Steps 3 and 4 for one channel of one pixel: the history clipped to <paramref name="mean"/> ±
		/// γ(<paramref name="sigma"/> + floor), let go of by how far — as far as the change is real
		/// (<paramref name="resetChange"/>) — and averaged with <paramref name="current"/>.
		/// <paramref name="usable"/> false is a pixel with no history (α = 1).
		/// </summary>
		public static float Step(float history, float frames, bool usable, float current, float mean, float sigma,
			float settled, out float framesAfter, float resetChange = ResetChange)
		{
			if (!usable)
			{
				history = current;
				frames = 0f;
			}
			else
			{
				float extent = Gamma * (sigma + SigmaFloor);
				float units = Mathf.Abs(history - mean) / Mathf.Max(extent, 1e-6f);
				// How far off the history stood, as a share of the brighter of the two: taken before the clip.
				float change = Mathf.Abs(history - mean) / Mathf.Max(Mathf.Max(history, mean), ChangeFloor);
				if (units > 1f)
				{
					history = mean + (history - mean) / units;
				}
				frames = FramesAfterClip(frames, units, change, resetChange);
			}
			framesAfter = Mathf.Min(frames + 1f, Mathf.Max(1f, settled));
			return Mathf.Lerp(history, current, 1f / framesAfter);
		}

		/// <summary>
		/// Step 2: where the cloud a pixel sees at <paramref name="distance"/> down its ray stood last frame —
		/// carried back by its own bands' drift, the low clouds' <paramref name="lowDriftStep"/> (m, world x
		/// and z) times their mean wind <paramref name="gain"/>.
		/// </summary>
		public static Vector3 CloudWas(Vector3 camera, Vector3 direction, float distance, float gain, Vector2 lowDriftStep) =>
			camera + direction * distance - gain * new Vector3(lowDriftStep.x, 0f, lowDriftStep.y);

		/// <summary>
		/// A point (w 1) or a direction at the far plane (w 0) through <paramref name="viewProjection"/>, as a
		/// screen uv (0..1, no platform flip); false behind the camera.
		/// </summary>
		public static bool ScreenOf(Matrix4x4 viewProjection, Vector4 point, out Vector2 uv)
		{
			Vector4 clip = viewProjection * point;
			float w = Mathf.Max(1e-5f, clip.w);
			uv = new Vector2(clip.x / w * 0.5f + 0.5f, clip.y / w * 0.5f + 0.5f);
			return clip.w > 1e-5f;
		}

		/// <summary>FishResolveRay without the platform flip: the world ray through screen <paramref name="uv"/>.</summary>
		public static Vector3 RayFor(Matrix4x4 inverseViewProjection, Vector2 uv, Vector3 camera)
		{
			Vector4 world = inverseViewProjection * new Vector4(uv.x * 2f - 1f, uv.y * 2f - 1f, 1f, 1f);
			return (new Vector3(world.x, world.y, world.z) / world.w - camera).normalized;
		}
	}
}
