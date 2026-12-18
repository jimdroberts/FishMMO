using System.Collections.Generic;
using System;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>How one kind of precipitation looks.</summary>
	[Serializable]
	public class PrecipitationLook
	{
		[Tooltip("Atlas row: 0 streak, 1 flake, 2 hail, 3 ember/ash, 4 grit.")]
		[Range(0, 7)] public int AtlasRow;
		[Tooltip("Particle width in metres at drop size 0 and 1. Snow: the smallest and the largest flake, m — each flake's size between them is the snowfall's own, from how hard it snows and how warm the air is (SnowflakeSize).")]
		public Vector2 Size = new Vector2(0.02f, 0.04f);
		[Tooltip("Length ÷ width. Above 1 draws a streak along the fall.")]
		[Min(1f)] public float Stretch = 1f;
		[Tooltip("How fast its typical particle falls on a world like ours, in m/s, at drop size 0 and 1: its terminal speed. Snow: at a 1 mm flake, and the fastest flake — between them speed goes as the flake's size to the 0.16. Another world's gravity and air are applied on top, and the wind carries it sideways as it carries the air.")]
		public Vector2 FallSpeed = new Vector2(1f, 1.5f);
		[Tooltip("How far the particle sways, in metres.")]
		[Min(0f)] public float Sway;
		[Tooltip("Sway speed.")]
		[Min(0f)] public float SwayFrequency = 1f;
		public Color Tint = Color.white;
		[Range(0f, 1f)] public float Alpha = 0.6f;
		[Min(0f)] public float Brightness = 1f;
		[Tooltip("Fog colour this kind of weather pushes toward.")]
		public Color FogColor = new Color(0.6f, 0.65f, 0.7f, 1f);

		/// <summary>
		/// This look as the substance makes it: the kind still decides how it falls, the substance
		/// what it is.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A copy, never an edit in place. The looks live on the render profile, which is a shared
		/// asset — tinting one would tint water snow everywhere the moment a nitrogen flurry blew
		/// through, and it would stay tinted.
		/// </para>
		/// <para>
		/// The substance SCALES rather than replaces the motion: nitrogen snow falling in thin air
		/// is faster than water snow in thick air, but it is still a flake drifting and not a
		/// raindrop. Keeping the kind's numbers as the base is what stops a substance quietly
		/// turning one kind of weather into another.
		/// </para>
		/// </remarks>
		public PrecipitationLook As(WeatherSubstance substance)
		{
			if (substance == null)
			{
				return this;
			}
			return new PrecipitationLook
			{
				AtlasRow = AtlasRow,
				Size = Size,
				Stretch = Mathf.Max(1f, Stretch * Mathf.Max(0f, substance.StretchScale)),
				FallSpeed = FallSpeed * Mathf.Max(0.01f, substance.FallSpeedScale),
				Sway = Sway,
				SwayFrequency = SwayFrequency,
				// The substance's own colour outright: this is the one thing it IS rather than scales.
				Tint = substance.Tint,
				Alpha = Alpha,
				// Something that glows lights itself; the rest keep the kind's brightness.
				Brightness = Brightness + substance.Emission * 2f,
				FogColor = substance.FogColor,
			};
		}

		// Rain and hail are water and ice, which colour nothing they pass or scatter: white. The
		// shader lights them with the scene's own sky and sun, which carry the sky's hue. Rain was a
		// painted blue (0.78, 0.83, 0.92) and hail a paler one, on top of that.
		public static PrecipitationLook Rain() => new PrecipitationLook { AtlasRow = 0, Size = new Vector2(0.018f, 0.045f), Stretch = 34f, FallSpeed = new Vector2(4f, 7f), Tint = Color.white, Alpha = 0.7f, FogColor = new Color(0.55f, 0.6f, 0.66f, 1f) };
		// Snow's Size is its smallest and largest flake, as measured (SnowflakeSize): it was 3–8 cm,
		// swollen by rain's growth law to forty centimetres in a blizzard. Its FallSpeed is Locatelli and
		// Hobbs' 0.8 m/s at a millimetre, up to the 1.4 of a three-centimetre aggregate.
		public static PrecipitationLook Snow() => new PrecipitationLook { AtlasRow = 1, Size = new Vector2(SnowflakeSize.SmallestMillimetres * 0.001f, SnowflakeSize.LargestAggregateMillimetres * 0.001f), Stretch = 1f, FallSpeed = new Vector2(0.8f, 1.4f), Sway = 0.35f, SwayFrequency = 0.8f, Tint = Color.white, Alpha = 0.9f, FogColor = new Color(0.82f, 0.85f, 0.9f, 1f) };
		public static PrecipitationLook Hail() => new PrecipitationLook { AtlasRow = 2, Size = new Vector2(0.03f, 0.06f), Stretch = 1f, FallSpeed = new Vector2(10f, 16f), Tint = Color.white, Alpha = 0.95f, FogColor = new Color(0.6f, 0.64f, 0.7f, 1f) };
		// Ash and sand are grains, sized as grains. The ash sprite's blob fills about 0.44 of its
		// quad and the grit's specks 0.06–0.16, so these draw ash as 1–4 mm flakes and aggregates
		// (what an ashfall is seen as; single shards are under 2 mm) and blown sand as 1–5 mm grit.
		// They were 8–14 and 10–18 cm, a size no grain of either reaches.
		public static PrecipitationLook Ash() => new PrecipitationLook { AtlasRow = 3, Size = new Vector2(0.003f, 0.01f), Stretch = 1f, FallSpeed = new Vector2(0.4f, 0.8f), Sway = 0.5f, SwayFrequency = 0.5f, Tint = new Color(0.55f, 0.53f, 0.5f, 1f), Alpha = 0.95f, FogColor = new Color(0.42f, 0.4f, 0.38f, 1f) };
		public static PrecipitationLook Sand() => new PrecipitationLook { AtlasRow = 4, Size = new Vector2(0.012f, 0.03f), Stretch = 3f, FallSpeed = new Vector2(0.5f, 1f), Sway = 0.2f, SwayFrequency = 2f, Tint = new Color(0.9f, 0.78f, 0.58f, 1f), Alpha = 0.9f, FogColor = new Color(0.78f, 0.66f, 0.46f, 1f) };
	}

	/// <summary>What a quality level spends on weather.</summary>
	[Serializable]
	public class WeatherTierSettings
	{
		[Tooltip("Particles in the precipitation field.")]
		[Range(500, 20000)] public int Particles = 8000;
		[Tooltip("Size of the box of particles around the camera, in metres.")]
		[Min(4f)] public float BoxSize = 24f;
		[Tooltip("Sky occlusion map resolution (texels per side).")]
		[Range(16, 128)] public int OcclusionResolution = 64;
		[Tooltip("Metres per sky occlusion texel.")]
		[Min(0.25f)] public float OcclusionTexelMeters = 1.5f;
		[Tooltip("Raycasts per frame while the occlusion map is rebuilt.")]
		[Range(16, 4096)] public int OcclusionRaysPerFrame = 512;
		[Header("Sky")]
		[Tooltip("Star field cubemap size per face.")]
		[Range(128, 2048)] public int StarCubemapSize = 512;
		[Tooltip("Meteors that can be alight at once.")]
		[Range(0, 512)] public int MeteorBudget = 64;
		[Tooltip("Draw asteroid belts as points.")]
		public bool Asteroids = true;
		[Tooltip("Sky reflection resolution; 0 turns the reflection off.")]
		[Range(0, 512)] public int ReflectionResolution = 128;
		[Tooltip("Distant rain curtains under the nearest storm cells.")]
		[Range(0, 16)] public int Curtains = 8;
		[Tooltip("Tornadoes and dust devils drawn at once, nearest first.")]
		[Range(0, 8)] public int Vortices = 3;
		[Tooltip("Debris particles whirling round a tornado; a dust devil takes half.")]
		[Range(0, 8192)] public int VortexParticles = 2000;
		[Tooltip("Cloud shadows on the ground: the volume marched from the sun into a cookie.")]
		public bool CloudShadows = true;
		[Header("Volumetric clouds")]
		[Tooltip("Share of the screen the clouds are marched at, across, before the steadying rebuilds them (at four times this, every pixel re-marched once in sixteen frames). The rays are the cost: at 2560x1440 on an RTX 4070 SUPER, 0.2 cost 10.7 ms over open land and 0.0625 about 2 ms (ScenePerfProbe); shipped skies march about one pixel in 256 a frame.")]
		[Range(0.04f, 1f)] public float CloudResolution = 0.07f;
		[Tooltip("The march's quality: 32 walks the cloud at its finest steps, fewer lengthens them in proportion (24 by a third, 16 twice), and the step length is what the march's cost follows.")]
		[Range(8, 160)] public int CloudSteps = 24;
		[Tooltip("How much of the eddies' pattern is drawn at a cloud's edge, 0..1. Their average effect is kept at any setting (the edge's water, CloudClimate.ExpectedEdgeWater), so this changes how frayed an edge looks, not how much cloud there is; above 0 it costs one detail read per sample inside cloud.")]
		[Range(0f, 1f)] public float CloudDetail = 1f;
		[Tooltip("Steady the clouds against the last frame. Off means more steps are needed for the same calm.")]
		public bool CloudTemporal = true;
		/// <summary>
		/// Share of the screen the steadied clouds are rebuilt at; 0 lets the renderer choose
		/// (<see cref="CloudTierSettings.HistoryScaleFor"/>: no more than 4 pixels a marched texel
		/// across, so every pixel is marched again once in sixteen frames).
		/// </summary>
		/// <remarks>
		/// A cost, not a look: nothing about the clouds depends on it. The steadying costs the same
		/// for every pixel it rebuilds whatever the march cost, so a tier marching a sixteenth of the
		/// screen paid as much to steady it as to march it; rebuilt at less than the screen, the
		/// composite scales it the rest of the way. 0 is also what a profile saved before this field
		/// existed reads, which gives every tier of it exactly the numbers below.
		/// </remarks>
		[Tooltip("Share of the screen the steadied clouds are rebuilt at. 0: no more than 4 pixels a marched texel across (a sixteen-frame refresh) — about three quarters of the screen on High (0.72), a quarter on Balanced and a fifth on Performant. Never coarser than the march.")]
		[Range(0f, 1f)] public float CloudHistoryScale = 0f;
		[Tooltip("Light shafts through the clouds, and around a body during an eclipse.")]
		public bool GodRays = true;

		[Tooltip("Deep snow lifts the terrain it lies on. High Fidelity only.")]
		public bool TerrainSnowDisplacement = false;

		// Balanced's CloudDetail was 0.6. The erosion's average is now kept at any setting, so 0.6 only
		// drew the eddies at 60 % contrast for the same texture read: it is 1. Performant stays 0, which
		// skips the read and keeps the average (smooth-edged clouds of the same size).
		public static WeatherTierSettings Performant() => new WeatherTierSettings { Particles = 3000, BoxSize = 18f, OcclusionResolution = 48, OcclusionTexelMeters = 2f, OcclusionRaysPerFrame = 256, StarCubemapSize = 256, MeteorBudget = 16, Asteroids = false, ReflectionResolution = 64, Curtains = 3, Vortices = 2, VortexParticles = 600, CloudShadows = false, CloudResolution = 0.05f, CloudSteps = 16, CloudDetail = 0f, CloudTemporal = true, CloudHistoryScale = 0f, GodRays = false, TerrainSnowDisplacement = false };
		public static WeatherTierSettings Balanced() => new WeatherTierSettings { Particles = 8000, BoxSize = 24f, OcclusionResolution = 64, OcclusionTexelMeters = 1.5f, OcclusionRaysPerFrame = 512, StarCubemapSize = 512, MeteorBudget = 64, Asteroids = true, ReflectionResolution = 128, Curtains = 6, Vortices = 3, VortexParticles = 1500, CloudShadows = true, CloudResolution = 0.06f, CloudSteps = 21, CloudDetail = 1f, CloudTemporal = true, CloudHistoryScale = 0f, GodRays = true, TerrainSnowDisplacement = false };
		public static WeatherTierSettings High() => new WeatherTierSettings { Particles = 16000, BoxSize = 30f, OcclusionResolution = 96, OcclusionTexelMeters = 1f, OcclusionRaysPerFrame = 1024, StarCubemapSize = 1024, MeteorBudget = 256, Asteroids = true, ReflectionResolution = 256, Curtains = 8, Vortices = 4, VortexParticles = 3000, CloudShadows = true, CloudResolution = 0.18f, CloudSteps = 24, CloudDetail = 1f, CloudTemporal = true, CloudHistoryScale = 0f, GodRays = true, TerrainSnowDisplacement = true };
	}

	/// <summary>
	/// What the clouds may cost to draw. Nothing about the clouds themselves: where they sit, how
	/// much of them there is, what shape and how opaque, all come from the air (see
	/// <see cref="FishMMO.Shared.Weather.CloudClimate"/>). These are how far and how finely the
	/// renderer is allowed to look at them.
	/// </summary>
	[System.Serializable]
	public class VolumetricCloudSettings
	{
		// DetailFadeStart / DetailFadeRange (2.5 km, 9 km) are gone: the detail's octaves are each drawn
		// while the screen can resolve them and fade to their mean after (CloudClimate.DetailResolved),
		// so how far detail reaches follows the resolution rather than a fixed distance — which was
		// nearer than most of the clouds in view, and took the edges' erosion away with it.
		[Tooltip("Steps toward the sun when lighting a point in the cloud.")]
		[Range(1, 12)] public int LightSteps = 6;
		[Tooltip("How far the clouds are drawn, in metres. They dissolve over the last quarter of it, and the haze is full by four fifths of it, so the sky ends in the colour of the horizon and not on an edge.")]
		[Min(1000f)] public float MaxDistance = 44000f;
		[Tooltip("How far a cloud ray is marched in full, in metres; past it the far tail's few steps reach the end of the ray, and the far band's last slice ends here. It was the camera's far plane, which the scene backdrop raises to 20 km to draw the horizon ring: now the clouds keep their own distance whatever the camera's. Measured in Flo Monolith (1440p): 13 km against 20 km saves about 1 ms in a fair sky, and the horizon's thinnest cloud between 13 and 20 km thins a little, with a few sparkles on far edges (13 km was chosen for the frames). Never nearer than 1 km past the far band's second slice.")]
		[Min(1000f)] public float FullMarchMetres = 13000f;
		[Tooltip("Draw the clouds past the far band's start from an imposter: a panorama round the camera, marched a band of rows a frame with the same march and light as the clouds near by, and read by direction every frame — so turning the camera costs nothing and only the near band is marched live. Off: the far band marches its slices on the screen as before.")]
		public bool FarImposter = true;
		[Tooltip("The imposter panorama's size, texels a side (octahedral, the whole sphere: the sky is its inner half). 1024 is about the angular detail the far band had at 1440p.")]
		[Range(128, 4096)] public int FarImposterSize = 1024;
		[Tooltip("Frames to refresh the whole imposter once. More is cheaper; the far clouds then follow the weather that much later (at the game's pace a cloud past 5 km moves a pixel or two in that time).")]
		[Range(4, 512)] public int FarImposterRefreshFrames = 48;
		[Tooltip("Seconds to refresh the whole imposter once, whatever the frame rate (0: by frames, FarImposterRefreshFrames). By frames, a fast frame rate refreshed it far more often than the far clouds change: 48 frames is a whole panorama every 0.16 s at 300 fps, each texel three marches, for clouds past 5 km that move a pixel or two in a second.")]
		[Range(0f, 10f)] public float FarImposterRefreshSeconds = 1.5f;
		[Tooltip("How much of each refresh replaces what a texel held (1: all of it). Lower averages more refreshes' ray phases — smoother far cloud — and follows changes more slowly.")]
		[Range(0.05f, 1f)] public float FarImposterKeep = 0.4f;
		[Tooltip("Where the imposter takes over, in metres (0: where the far band begins). Further out, the far band marches the clouds between its start and here on the screen, at full detail, and the imposter — softer, at about 8 screen pixels a texel at 1440p — only has the clouds that are small and hazy anyway.")]
		[Min(0f)] public float FarImposterStartMetres = 0f;
		[Tooltip("How wide the soft hand-over from the near clouds to the imposter is, in metres past where the imposter begins (0: a hard hand-over at that distance). Across it the near march's cloud thins to nothing as the imposter's thickens from nothing, so a cloud the hand-over cuts through is drawn half by each there rather than by one up to a line and the other past it — the line showing wherever the imposter is softer or a little behind the camera. Only where the imposter begins at the far band's start (Far Imposter Start Metres 0 or no further). The near march runs this much further, so it costs about as much more as that stretch of sky does.")]
		[Min(0f)] public float FarImposterBlendMetres = 0f;
		[Tooltip("The imposter's march steps as a multiple of the tier's (1: the same). Each of its texels is marched once a sweep and kept for seconds, so it can afford finer steps than the screen's march; and the grain a ray's phase leaves in it is not averaged away by the steadying as the screen's is, only by the blend of sweeps (Far Imposter Keep). Its cost follows the steps: 2 is about twice the refresh's time.")]
		[Range(0.5f, 4f)] public float FarImposterStepScale = 1f;
		[Tooltip("How far, in metres, the camera may move while the imposter refreshes once before the refresh is hurried (0: never). What the imposter shows is reprojected from where the camera stood when its panorama was begun, at one distance a layer, so its error grows with how far the camera has gone since, and the nearer the imposter begins the faster. A sweep is shortened so the camera goes no further than this in one (to a quarter of Far Imposter Refresh Seconds at most), and a moving camera keeps less of what a texel held. Costs as much more refresh as it hurries, and only while the camera moves.")]
		[Min(0f)] public float FarImposterMoveMetres = 0f;
		[Tooltip("How often each texel of the near clouds is marched: 1 every frame, 4 one texel in each two-by-two block a frame, the other three carried on from last frame's march (fetched from where their cloud stood then, by its distance, with the wind's drift undone). About three quarters of the near march saved; a texel's view of the cloud is up to three frames old, which shows as smear on near clouds while the camera moves fast or the weather is run quickly.")]
		[Range(1, 4)] public int NearMarchEvery = 1;
		[Tooltip("Steps a ray may take past Full March Metres, each as long as it must be to reach the end of the ray (0: no limit). The march costs as long as its longest rays, and in a storm those are the low ones that cross a hundred kilometres of deck toward the horizon; past the far plane a cloud is a few pixels of haze, and this keeps the horizon clouded without paying for it.")]
		[Range(0, 64)] public int FarTailSteps = 24;
		[Tooltip("Where the far band begins, in metres from the camera (0: one band). Cloud past it is marched a quarter of the screen a frame and carried on between from the frame before: two thirds of a fair sky's cost was past ten kilometres, where a cloud barely moves on the screen. The far clouds are a little softer for it.")]
		[Min(0f)] public float FarBandMetres = 5000f;
		[Tooltip("How much the last frame is kept when the clouds are steadied.")]
		[Range(0f, 0.98f)] public float TemporalBlend = 0.9f;
		[Tooltip("Metres across that the cloud shadow cookie covers.")]
		[Min(200f)] public float ShadowAreaMeters = 4000f;
		[Tooltip("Switches for taking the clouds' rendering apart, to find where a fault comes from. Read live every frame; every default is the rendering as it ships.")]
		public VolumetricCloudDiagnostics Diagnostics = new VolumetricCloudDiagnostics();
	}

	/// <summary>Whether the clouds are steadied against the last frame, over what the quality tier says.</summary>
	public enum CloudTemporalOverride
	{
		/// <summary>As the tier says (<see cref="WeatherTierSettings.CloudTemporal"/>).</summary>
		Default,
		On,
		Off,
	}

	/// <summary>The kernel the steadying rebuilds each pixel from the marched texels around it with.</summary>
	public enum CloudReconstructionKernel
	{
		/// <summary>The bilinear tent, one texel each way: what ships.</summary>
		Tent,
		/// <summary>The quadratic B-spline, a texel and a half each way: smoother, softer (option A).</summary>
		BSpline,
	}

	/// <summary>Where along its segments the light march toward the sun samples.</summary>
	public enum CloudLightMarchPhase
	{
		/// <summary>A new place in each segment for every ray and frame, averaged away by the steadying: what ships.</summary>
		Stratified,
		/// <summary>Every sample at the middle of its segment and on the same spoke, every frame.</summary>
		Fixed,
	}

	/// <summary>What the cloud march draws in place of the clouds.</summary>
	public enum CloudDebugView
	{
		/// <summary>The clouds.</summary>
		Normal,
		/// <summary>How opaque each ray found the clouds: black clear, white opaque.</summary>
		Transmittance,
		/// <summary>How many steps each ray took, blue few to red the whole budget.</summary>
		StepCount,
		/// <summary>How much light reaches the cloud each ray saw, from the light march alone: white lit, black shadowed.</summary>
		LightDepth,
		/// <summary>How much of each octave of the eddies is drawn where each ray saw cloud: red coarse, green middle, blue fine.</summary>
		DetailLod,
		/// <summary>How long the ray's steps were where it saw cloud, blue 18 m to red 1 km (logarithmic).</summary>
		StepLength,
		/// <summary>
		/// What the terrain does to the clouds along each ray: red where cloud is kept off rock, green where
		/// it is moved round the mountains (full at 500 m), blue once the scene's flow is built (dim while
		/// only its rock is).
		/// </summary>
		Terrain,
		/// <summary>The samples each ray took, a 256th each: red in cloud, green in the haze or fog under it, blue in empty air.</summary>
		SampleSplit,
		/// <summary>The work besides the samples, a 256th each: red the light marches, green the edge searches' density reads.</summary>
		SampleWork,
		/// <summary>Which band lit what each ray saw, by its share of the light: red the first band, green the second, blue the third, yellow any other, white the haze under a base.</summary>
		Band,
		/// <summary>What the weather map and the tower lattice put where each ray saw cloud: red a storm's own cloud, green its anvil, blue a tower.</summary>
		Storm,
		/// <summary>How far off the cloud each ray saw stood: 200 m blue to 60 km red (logarithmic).</summary>
		Distance,
	}

	/// <summary>
	/// Switches for taking the volumetric clouds' rendering apart in the inspector, to find where a fault
	/// comes from — graininess, a change of detail that follows the camera round in a sphere, flicker —
	/// by turning one stage off or exaggerating it and watching what goes with it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Read live every frame (SkySystem publishes the march's as <c>_FishCloudDiag</c>,
	/// <c>_FishCloudDiagLight</c> and <c>_FishCloudDiagScale</c>; FishCloudsFeature folds the
	/// reconstruction's into the steadying's own parameters), so an edit in play mode shows on the next
	/// frame. Every default is the rendering exactly as it ships, and the shader reads each switch so
	/// that an unset global (all zeros) is the default too: the flags are "off" flags and the scales are
	/// sent as their difference from the default.
	/// </para>
	/// <para>
	/// None of them is a quality setting. Several cost a great deal more than the default (the finer
	/// steps, the unscaled step), and some are meant to look wrong: fixed ray phases turn whatever noise
	/// comes from the phase into bands, which is how it is told from noise that does not (with the
	/// march's steps laid out from the clouds' own edges there should be next to none of either).
	/// </para>
	/// <para>
	/// Unity keeps a field's initialiser when the asset has nothing saved for it, so a profile saved
	/// before these existed reads every default below.
	/// </para>
	/// </remarks>
	[Serializable]
	public class VolumetricCloudDiagnostics
	{
		/// <summary>The steadying's variance-clip width today, in standard deviations (FISH_RESOLVE_GAMMA).</summary>
		public const float DefaultClipGamma = 1.25f;
		/// <summary>
		/// The sky's light on the clouds as the physics has it (1): SkySystem already takes the clear sky's
		/// real share of the scene's ambient (CloudClimate.SkyShareOfAmbient), so this is a strength on top.
		/// </summary>
		public const float DefaultSkyAmbient = 1f;
		/// <summary>The ray march's early exit today: a ray stops once this little light gets through.</summary>
		public const float DefaultEarlyExit = 0.05f;
		public const float DefaultMaxStepOpticalDepth = 0.35f;
		public const float DefaultMaxInCloudGrowth = 2f;
		/// <summary>The share of the step's optical-depth limit a cloud's front is walked at.</summary>
		public const float DefaultFrontStepShare = 0.12f;
		/// <summary>The share of its step a cloud is walked at until about two thirds of the light is gone.</summary>
		public const float DefaultInCloudStepShare = 0.5f;
		/// <summary>The same in rain and storms (see Wet In-Cloud Step Share).</summary>
		public const float DefaultWetInCloudStepShare = 0.25f;
		/// <summary>
		/// How big a change the steadying must see before a hard clip lets go of a pixel's frames
		/// (FishCloudResolve.hlsl): a tenth of the cloud's brightness, or of its opacity. 0 was the old way:
		/// any hard clip let go.
		/// </summary>
		public const float DefaultHistoryResetChange = 0.1f;
		/// <summary>
		/// The softening the composite gives the clouds, in screen pixels, as shipped: an edge-aware
		/// Gaussian over the rebuilt buffer (0 turns it off). A march a quarter of the screen across
		/// rebuilds finer than it can hold steady, and what is left of its noise — the per-ray grain and
		/// the tufts finer than a march texel — reads as a scaly texture on the cloud; the depth test keeps
		/// the blur off the world. At one pixel it was too small to see against a texture four to eight
		/// pixels across; 5 is the Gaussian's σ, read as five by five taps three quarters of it apart. Applies
		/// at any buffer size. (It was FishCloudsFeature.BlurPixels.)
		/// </summary>
		public const float DefaultBlurPixels = 5f;

		[Header("Reconstruction (the steadying: FishCloudResolve, composite)")]
		[Tooltip("Steady the clouds against the last frame, over the quality tier's own choice. Off isolates the march: each frame's rays upscaled alone, so any grain left is the march's and not the history's, and any smear or ghost that goes with it was the history's.")]
		public CloudTemporalOverride Temporal = CloudTemporalOverride.Default;
		[Tooltip("How many frames a settled pixel averages over (16). Fewer shows each frame's noise more plainly, more averages it longer at the cost of smearing moving cloud. The profile's Temporal Blend may ask for longer (a blend b is b / (1 − b) frames), never shorter. Isolates how much of the grain is the average being too short.")]
		[Range(1, 64)] public int HistoryFrames = 16;
		[Tooltip("How far the history may stray from this frame's neighbourhood before it is clipped back, in standard deviations (1.25). Tighter lets less history through: grain that appears as it tightens is this frame's noise getting through the clip.")]
		[Range(0.25f, 4f)] public float ClipGamma = DefaultClipGamma;
		[Tooltip("Clip the history to this frame's neighbourhood. Off trusts the history wholly: grain that goes away is the clip resetting pixels (and anything that moves will ghost).")]
		public bool HistoryClip = true;
		[Tooltip("The kernel each pixel is rebuilt from the marched texels around it with: the tent (as shipped) or the smoother quadratic B-spline. Isolates blockiness and per-texel speckle in the upscale.")]
		public CloudReconstructionKernel Kernel = CloudReconstructionKernel.Tent;
		[Tooltip("The composite's edge-aware softening, in screen pixels (5, the Gaussian's σ). 0 turns it off and shows the rebuilt buffer as it is. It used to run only on a buffer the screen's own size, which no tier draws, so it never ran; run after the upscale, at 5 a storm's deck at night flickers half as much as at the 0.55 the profile held, for no measurable cost.")]
		[Range(0f, 8f)] public float BlurPixels = DefaultBlurPixels;

		[Header("March (FishCloudMarch)")]
		[Tooltip("A hard cap on how far any cloud ray marches, in metres (0: off, the clouds as shipped). For testing what the clouds cost by distance: at 1 km only the cloud overhead is drawn, at 20 km about what the camera's far plane sees. Live in play mode. A test control, not a look: the sky past it is simply left empty.")]
		[Range(0f, 50000f)] public float MaxMarchDistance = 0f;
		[Tooltip("Sample each step of the march at a random place in it, new for every ray and frame (stratified, unbiased). Off samples every step at its middle. The steps are laid out from each band's edge and each cloud's own edge, not from the camera, so the clouds should stay smooth with this off: rings or terraces that appear are undersampling along the ray (try Step Scale), and grain that goes with it was the phases.")]
		public bool RayJitter = true;
		[Tooltip("Multiplies the march's step (the near step, 18–90 m, and every step grown from it: through a band's empty air, up to six times, and deep inside cloud). The limits on how far a step may climb through a thin layer and how much light it may take out of a dense cloud still apply. Under 1 is finer and slower. Grain or banding that shrinks with it is undersampling along the ray.")]
		[Range(0.25f, 4f)] public float StepScale = 1f;
		[Tooltip("Step Scale for cloud near the camera, eased back to Step Scale beyond Near Step Distance (0: the same as Step Scale everywhere). Near cloud is where the march's grain is big enough to see; refining the whole sky cost about 1.3 ms at 1440p for nothing visible far off. Under a raining storm, 0.35 near against 0.5 took the base's grain from 1.3 % to 0.8 % of its brightness at the World Sim bed's 180x clock.")]
		[Range(0f, 4f)] public float NearStepScale = 0f;
		[Tooltip("How far along the ray (m) the cloud is walked at Near Step Scale; it eases to Step Scale over as far again.")]
		[Range(500f, 20000f)] public float NearStepDistance = 4000f;
		[Tooltip("Let the step grow with distance (0.6 % of the distance, 0.4 % far off). Off keeps the near step all the way (slow; the budget of steps is raised to match). The prime suspect for a change of look in a sphere round the camera: if the sphere goes, it was the step.")]
		public bool DistanceStepGrowth = true;
		[Tooltip("The most optical depth one step may take inside cloud (0.35: about 30 % of the light left). Higher is cheaper and grainier — one sample decides more of the pixel, so the ray's jitter swings it further; lower is smoother and costs more only where the cloud is dense.")]
		[Range(0.05f, 2f)] public float MaxStepOpticalDepth = DefaultMaxStepOpticalDepth;
		[Tooltip("The share of Max Step Optical Depth a cloud's front is walked at, eased to all of it by the time two thirds of the light is gone (0 or 1: the same limit throughout). Nearly all that is seen of a dense cloud is its first optical depth, and with a low sun its light falls away as fast there: at the full limit two or three samples drew it, and dots bubbled over a storm's deck at dusk. Costs about 0.15 ms in a storm.")]
		[Range(0f, 1f)] public float FrontStepShare = DefaultFrontStepShare;
		[Tooltip("The share of its step a cloud is walked at while more than about a third of the light still gets through, eased back to the whole step by the time a twentieth is left (0 or 1: the whole step throughout). Front Step Share only shortens the steps where a cloud is dense; through the thin edge of a dark cloud the light still falls away fast, and steps of tens of metres drew it in a few samples, wherever the ray's jitter put them: dots along every dark edge against a brighter cloud behind, worst in a storm at night, and thin bands along the edge with the jitter off. At 0.5, in a storm at night at 1080p, the dots more than a tenth off went from 0.74 % to 0.26 % of the sky, for about 0.1 ms more march there; under fair-weather cumulus at noon, which has the most lit thin cloud, the picture is the same and the march costs 0.1 to 0.4 ms more; under a rain deck at noon the dots more than a tenth off fall from about 7 % to 5 % of the sky. In rain the share eases to Wet In-Cloud Step Share.")]
		[Range(0f, 1f)] public float InCloudStepShare = DefaultInCloudStepShare;
		[Tooltip("In-Cloud Step Share while it rains, eased to from the dry share as the rain comes in (all of it from a quarter of the weather's precipitation: rain at noon is 0.4, a storm 1). With the fog's shell no longer walked at the fog's fine steps (Fog Leaps), which had been smoothing a storm's deck by accident, a storm's deck at night showed the jitter's own grain; at 0.25 it is about a third calmer than at 0.5 (1080p), for about 0.15 ms more march in a storm and 0.1 to 0.4 ms in rain at noon, whose grain falls about a fifth too. Not in fair weather: under cumulus at noon it cost 0.35 ms and changed nothing to be seen.")]
		[Range(0f, 1f)] public float WetInCloudStepShare = DefaultWetInCloudStepShare;
		[Tooltip("How far a step may grow inside cloud, as a multiple of its base step (2). It was 3.5.")]
		[Range(1f, 4f)] public float MaxInCloudGrowth = DefaultMaxInCloudGrowth;
		[Tooltip("A ray stops once this little light gets through it (0.05). Lower marches deeper into dense cloud; a hard line inside thick cloud that moves with this is the exit.")]
		[Range(0.001f, 0.5f)] public float EarlyExit = DefaultEarlyExit;
		[Tooltip("March toward the light to shade each point (self-shadowing). Off lights every point as if nothing stood between it and the sun: any grain left is not the light march's.")]
		public bool LightMarch = true;
		[Tooltip("Where the light march samples: a new place in each segment for every ray and frame (as shipped), or fixed. Fixed isolates the light march's own noise.")]
		public CloudLightMarchPhase LightMarchPhase = CloudLightMarchPhase.Stratified;

		[Header("Detail / shape")]
		[Tooltip("Multiplies how strongly the eddies carve the edges, on top of the tier's Cloud Detail (1). 0 draws the edges' average without their pattern. Isolates grain that is the eddies themselves (wisps).")]
		[Range(0f, 2f)] public float DetailStrength = 1f;
		[Tooltip("Multiplies how much of a pixel's cone the finest eddies are drawn down to (SkySystem.CloudDetailConeShare, 0.5). Usually does NOTHING: the eddies are drawn no finer than the larger of this cone and the step along the ray (Detail Step Footprint), and at any ordinary distance the step — tens of metres — is far wider than a pixel's cone — a metre or two. Use Detail Step Footprint to change how fine the eddies are drawn.")]
		[Range(0.25f, 8f)] public float DetailLodScale = 1f;
		[Tooltip("Multiplies the width of the mixing shell round every cloud's edge (half the detail tile, about 100 m). Wider softens every edge; isolates edges that fizz because they are narrower than the step.")]
		[Range(0.25f, 4f)] public float EdgeShellScale = 1f;
		[Tooltip("Draw no eddy finer than the march's step can resolve along the ray, nor an edge sharper than it (1: the step itself; 0: the old way, the pixel's cone only). A ray samples once a step, so eddies finer than two steps and an edge sharper than one came out as a coin toss per sample — grain the frames could not average away, which is what a finer Step Scale was curing. Those octaves are drawn as their average instead, so the clouds keep their size; a finer Step Scale brings them back. Lower draws finer eddies than the step can hold, and grainier.")]
		[Range(0f, 2f)] public float DetailStepFootprint = 1f;
		[Tooltip("How much of the eddies and the cauliflower a cloud's BASE keeps (0.35). A cumulus's base is flat and smooth — it is where the rising air reaches its condensation level, one height across the whole cloud — and the turrets and ragged edges are its upper parts. Only the pattern is eased: the cloud keeps its size. 1 is the same pattern all the way up, as it was.")]
		[Range(0f, 1f)] public float BaseDetail = 0.35f;
		[Tooltip("How far up a cloud its base's smoothing reaches, as a share of the cloud's height (0.3): the pattern comes back in full over this much of it.")]
		[Range(0.05f, 1f)] public float BaseSmoothHeight = 0.3f;
		[Tooltip("The most metres over its floor a cloud takes to fill in (80; 0: a share of its height, as it was). Where the fill-in was a tenth of a deep cloud, each cloud's base sat wherever its noise first crossed the cut inside that rise, so bases were bumpy by a hundred metres and more; a real base is the condensation level, one height under the whole cloud, as a storm's already is (60 m).")]
		[Range(0f, 400f)] public float BaseRiseMetres = 80f;

		[Header("Lighting")]
		[Tooltip("How strong the sun's light diffused through the cloud is (1 is the physics: the white of a cumulus's lit side, and the 10–20 % that gets through to a thick cloud's base). 0 leaves single scattering, the sky and the ground. See Far Side Follows Light (Fixes under trial) for where it flows; turn this down if the clouds still look lit from within.")]
		[Range(0f, 2f)] public float MultipleScattering = 1f;
		[Tooltip("The droplets' diffraction spike round the sun (the silver lining). Off draws the drops' body lobe alone: sparkle toward the sun that goes with it was the spike.")]
		public bool DropletSpike = true;
		[Tooltip("How strong the sky's light on the clouds is (1: the physics). The scene's ambient is about half the sun's light by day, so a wall in shade is not black; a real clear sky gives 15–20 % at noon, rising to all of the light as the sun sets. The clouds now take only the sky's real share of the ambient (about a third of it at noon, all of it at sunset) — taken whole, as it was, their shaded sides and bases were lit two to three times over and thin cloud took the colour of the sky behind it. This multiplies that share, and the sky's part of the light the ground sends up.")]
		[Range(0f, 2f)] public float SkyAmbient = DefaultSkyAmbient;
		[Tooltip("How strong the ground's light on the clouds' bases is (1: what the ground's albedo sends back of the sun and sky on it).")]
		[Range(0f, 2f)] public float GroundBounce = 1f;

		[Header("Fixes under trial — each on as shipped; off brings back the old behaviour")]
		[Tooltip("Give neighbouring places inside a march texel far-apart ray phases (their Bayer values). Off: the old bit-reversed order, which gave neighbouring places nearly the same phase, so each pixel was steadied from samples of about one phase and the step error ramped across every texel — the scale pattern four pixels across.")]
		public bool DecorrelatedRayPhase = true;
		[Tooltip("Integrate the extinction and the light linearly between consecutive samples (the trapezoid). Off: each sample's extinction held over its whole step, so where in the step the sample fell (the ray jitter) shifted the whole cloud along the ray by up to half a step — the main source of the grain. Measured on the march's twin: a lit cumulus face's grain 0.024 → 0.011, a thin sheet's 0.012 → 0.003, no bias.")]
		public bool LinearIntegration = true;
		[Tooltip("Give each pixel its own light-march phase. Off: one phase for the whole screen each frame, so the whole image's self-shadow error moved together — and a noise all neighbouring texels share moves the steadying's clip box with it, so it comes through the clip nearly whole (measured on its twin: 0.019 of a 0.02 shared noise left, against 0.002 of the same noise texel by texel). Flicker and sparkle on bright, smooth cloud.")]
		public bool PerPixelLightPhase = true;
		[Tooltip("Ease the mid-scale carve (the cauliflower) by whether the march can resolve its billows (300 m to 1 km across): only past about 80 km. Off: eased at a fixed 25–45 m footprint, which the step crosses between 8 and 15 km, so every cloud changed shape on a sphere round the camera.")]
		public bool ResolvedCarve = true;
		[Tooltip("When the light march takes fewer steps (past 8 km, and deep in cloud) keep its reach and dither the change. Off: it stopped at 792 m instead of 2880 m past 8 km — far cloud brighter on a sphere round the camera — and changed at a hard line at 30 % transmittance.")]
		public bool EvenLightReach = true;
		[Tooltip("How big a change (a share of the cloud's brightness, or of its opacity) a hard clip must be before the pixel's history is let go of (0.1). 0 is the old way: any hard clip reset the pixel, which then showed one frame's raw noise and re-converged from scratch. The box is narrowest on bright, smooth cloud, where a few per cent of noise was enough. A small help (about a tenth less noise where some of it is shared by neighbouring texels); the large one is Per Pixel Light Phase.")]
		[Range(0f, 0.5f)] public float HistoryResetChange = DefaultHistoryResetChange;
		[Tooltip("Light a heap or a tower's diffused sunlight toward the side AWAY from the sun, measured by a short march along the light (two more density reads a lit sample, about a tenth more cost where there is cloud). Off: the far side is every cloud's base, and its depth thins to nothing at every rim, so a sunlit rim reflected almost nothing and the cloud brightened from its base up, lit from within, instead of toward the sun. Decks keep their base either way: light in a sheet can only leave through the bottom.")]
		public bool FarSideFollowsLight = true;
		[Tooltip("Walk dense cloud and the rain haze under it cheaply: the haze by its optical depth, to the base and never past it; the in-cloud optical-depth limit loosened as the ray dims (1/√T), and every step limit grown once under a fifth of the light is left; deep in, most samples reuse the last light depth. Measured on the march's twin at Step Scale 0.25 and Early Exit 0.001: a storm from below 60 samples a ray → 19, an overcast deck 73 → 26, a 3 km sheet seen along its length 48 lit samples → 32, all within the twin's noise of a fine reference. The haze under a base was most of a storm's samples. Off: as it was.")]
		public bool DenseCloudEconomy = true;
		[Tooltip("Read the light march's long segments (384 m out to the end of its reach) as one optical depth off the light volume, worked out when the volume is built, instead of walking them: two texture reads a lit sample for what was four segments, and no halving of the march far off or deep in (nor its dither) where it is used. The two near segments, which light a cloud's edge, are walked either way. Off: every segment walked as before, each reading the volume's density or the whole field. Where to look for a difference: a cloud's shading toward the sun past its first few hundred metres, and anything that moves when the sun has turned more than a few degrees since the volume was last built (the march falls back to walking then).")]
		public bool LightDepthVolume = true;
		[Tooltip("Light a cloud's edge where the march finds it (from clear air, and from the rain haze under a base): one more sample just inside the edge, lit as any sample is, so the cloud's first stretch runs from the edge's light to the first sample's. Off: that stretch took the first sample's light throughout, and the first sample lies a share of a step past the edge by the ray's phase, so where the light changes over the first hundred metres above a base — a rain deck at noon — the whole deck went by where it fell: a fine grain, new every frame. Costs one sample and one light march for each cloud a ray comes into.")]
		public bool LitCloudEdges = true;
		[Tooltip("Cross empty air in one go where a coarse grid round the camera vouches no cloud can be (CloudDistanceGrid): two grids of boxes, fine near and coarse far, each cell marked from the field and the shape volume's largest values over it, so no cloud, edge, eddy or rain haze is ever inside a box the march leaps. The ray goes to where it leaves the box with no density read, and finds the next cloud's edge from there as before. Off as shipped until it is measured; off builds no grid.")]
		public bool DistanceGrid = false;
		[Tooltip("Leap the air over the fog's top inside its shell. The shell reaches up to the highest a fog's top can stand anywhere in view — over the highest ground — so a fog a few metres deep in a valley was walked at its fine steps through a kilometre of empty air under a mountain's height: in a storm at night that was most of the cloud march. With this on, the march knows how far the ray can go before it could meet the fog (the ground under it, the fog's depth, and the steepest the terrain map rises) and goes that far as the clouds would, reading no fog on the way.")]
		public bool FogLeaps = true;

		[Header("View")]
		[Tooltip("Draw one of the march's own quantities in place of the clouds (turn Temporal off to see single frames). Step Count and Step Length show a distance LOD as a ring or sphere of colour; Detail LOD shows where each octave of the eddies fades.")]
		public CloudDebugView DebugView = CloudDebugView.Normal;

		/// <summary>
		/// The march's switches (<c>_FishCloudDiag</c>): x 1 samples every step at its middle, y 1 stops the step growing
		/// with distance, z the light march (0 stratified, 1 fixed phase, 2 off), w the debug view.
		/// </summary>
		public Vector4 MarchVector => new Vector4(RayJitter ? 0f : 1f, DistanceStepGrowth ? 0f : 1f,
			!LightMarch ? 2f : LightMarchPhase == CloudLightMarchPhase.Fixed ? 1f : 0f, (float)DebugView);

		/// <summary>
		/// The lighting (<c>_FishCloudDiagLight</c>): x 1 draws the drops without their spike; y, z and w are
		/// one minus the strengths of multiple scattering, the sky and the ground, so all zeros is each at 1.
		/// </summary>
		public Vector4 LightVector => new Vector4(DropletSpike ? 0f : 1f, 1f - Mathf.Clamp(MultipleScattering, 0f, 2f), 1f - Mathf.Clamp(SkyAmbient, 0f, 2f), 1f - Mathf.Clamp(GroundBounce, 0f, 2f));

		/// <summary>
		/// The scales (<c>_FishCloudDiagScale</c>), each as its difference from the default so all zeros is
		/// the default: x detail strength − 1, y edge shell − 1, z step − 1, w early exit − 0.05.
		/// </summary>
		public Vector4 ScaleVector => new Vector4(Mathf.Clamp(DetailStrength, 0f, 2f) - 1f, Mathf.Clamp(EdgeShellScale, 0.25f, 4f) - 1f,
			Mathf.Clamp(StepScale, 0.25f, 4f) - 1f, Mathf.Clamp(EarlyExit, 0.001f, 0.5f) - DefaultEarlyExit);

		/// <summary>
		/// The in-cloud step limits (<c>_FishCloudStepTau</c>): x the most optical depth a step takes, y the most
		/// it grows, z the eddies' and the edge's footprint along the ray, in steps (0: none, the old way), w the test cap on
		/// how far a ray marches (m; 0 none).
		/// </summary>
		/// <summary>
		/// The near-field step (<c>_FishCloudNearStep</c>): x Near Step Scale over Step Scale (1: no change), y the distance
		/// it holds to (m), z how far it then eases back over (m), w Front Step Share.
		/// </summary>
		public Vector4 NearStepVector => new Vector4(
			NearStepScale > 0f ? Mathf.Clamp(NearStepScale, 0.25f, 4f) / Mathf.Clamp(StepScale, 0.25f, 4f) : 1f,
			Mathf.Max(0f, NearStepDistance), Mathf.Max(1f, NearStepDistance), Mathf.Clamp01(FrontStepShare));

		/// <summary>
		/// The in-cloud step's share (<c>_FishCloudInStep</c>): x In-Cloud Step Share (1: the whole step throughout).
		/// </summary>
		public Vector4 InStepVector => new Vector4(InCloudStepShare > 0f ? Mathf.Clamp01(InCloudStepShare) : 1f, WetInCloudStepShare > 0f ? Mathf.Clamp01(WetInCloudStepShare) : 1f, 0f, 0f);

		public Vector4 StepVector => new Vector4(Mathf.Clamp(MaxStepOpticalDepth, 0.05f, 2f), Mathf.Clamp(MaxInCloudGrowth, 1f, 4f), Mathf.Clamp(DetailStepFootprint, 0f, 2f), Mathf.Max(0f, MaxMarchDistance));

		/// <summary>
		/// The audit's fixes (<c>_FishCloudFix</c>), each 1 to go back to the old behaviour so all zeros is as
		/// shipped: x the step integration, y one light phase a frame, z the carve eased by the step, w the
		/// light march's shorter reach. The ray phase's order and the change that resets a history are the
		/// feature's (<see cref="DecorrelatedRayPhase"/>, <see cref="HistoryResetChange"/>).
		/// </summary>
		public Vector4 FixVector => new Vector4(LinearIntegration ? 0f : 1f, PerPixelLightPhase ? 0f : 1f, ResolvedCarve ? 0f : 1f, EvenLightReach ? 0f : 1f);

		/// <summary>
		/// More of them (<c>_FishCloudFixB</c>), 1 to go back: x the diffused sun's far side at every cloud's
		/// base, y dense cloud and its haze walked as they were, z every light segment walked instead of the
		/// long ones' depth read off the light volume, w a cloud's edge left unlit.
		/// </summary>
		public Vector4 FixVectorB => new Vector4(FarSideFollowsLight ? 0f : 1f, DenseCloudEconomy ? 0f : 1f, LightDepthVolume ? 0f : 1f, LitCloudEdges ? 0f : 1f);

		/// <summary>
		/// The distance grid under trial (<c>_FishCloudFixC</c>): x 1 crosses the empty air the grid vouches for in one go
		/// (<see cref="DistanceGrid"/>), 0 walks it.
		/// </summary>
		public Vector4 FixVectorC => new Vector4(DistanceGrid ? 1f : 0f, 0f, 0f, 0f);

		/// <summary>A cloud's smooth base (<c>_FishCloudBase</c>): x 1 − Base Detail, y Base Smooth Height.</summary>
		public Vector4 BaseVector => new Vector4(1f - Mathf.Clamp01(BaseDetail), Mathf.Clamp(BaseSmoothHeight, 0.05f, 1f), Mathf.Max(0f, BaseRiseMetres), 0f);

		/// <summary>Whether the clouds are steadied, given what the tier says.</summary>
		public bool TemporalFor(bool tier) => Temporal == CloudTemporalOverride.Default ? tier : Temporal == CloudTemporalOverride.On;
	}

	/// <summary>
	/// The client's weather look: materials, textures, per-kind looks and per-tier budgets.
	/// Client-only; loaded with the client's static assets.
	/// </summary>
	[CreateAssetMenu(fileName = "Weather Render Profile", menuName = "FishMMO/Weather/Render Profile", order = 20)]
	public class WeatherRenderProfile : CachedScriptableObject<WeatherRenderProfile>, ICachedObject
	{
		[Header("Precipitation")]
		public Material PrecipitationMaterial;

		[Tooltip("Rings bursting where the rain lands. Empty: no splashes.")]
		public Material SplashMaterial;
		public Texture2D PrecipitationAtlas;
		public Texture2D Noise;
		public PrecipitationLook Rain = PrecipitationLook.Rain();
		public PrecipitationLook Snow = PrecipitationLook.Snow();
		public PrecipitationLook Hail = PrecipitationLook.Hail();
		public PrecipitationLook Ash = PrecipitationLook.Ash();
		public PrecipitationLook Sand = PrecipitationLook.Sand();

		[Header("Sky")]
		public Material SkyMaterial;
		public Material CloudMaterial;
		public Material SkyBodyMaterial;
		public Material CurtainMaterial;
		public Material BoltMaterial;
		[Tooltip("A tornado's condensation funnel (FishMMO/Weather/Vortex).")]
		public Material VortexMaterial;
		[Tooltip("What a tornado or a dust devil whirls up (FishMMO/Weather/Vortex Debris).")]
		public Material VortexDebrisMaterial;
		[Tooltip("Volcanic plumes: eruption columns, umbrellas and their fall where there is air, ballistic fountains where there is none (FishMMO/Weather/Volcanic Plume).")]
		public Material PlumeMaterial;
		public Material CloudCookieMaterial;

		[Header("Volumetric clouds")]
		[Tooltip("The shape and detail volumes the clouds are carved from (Weather Tools → Bake cloud noise).")]
		public Texture3D CloudShape;
		public Texture3D CloudDetail;
		public VolumetricCloudSettings Clouds = new VolumetricCloudSettings();

		[Header("Budgets per quality level (Performant, Balanced, High Fidelity)")]
		public WeatherTierSettings Performant = WeatherTierSettings.Performant();
		public WeatherTierSettings Balanced = WeatherTierSettings.Balanced();
		public WeatherTierSettings HighFidelity = WeatherTierSettings.High();

		[Header("Sky occlusion")]
		[Tooltip("What counts as a roof.")]
		public LayerMask OcclusionLayers = 1 | (1 << 7);

		[Header("Audio")]
		public WeatherAudioProfile Audio;

		[Header("Deep snow")]
		[Tooltip("How deep snow can lie past the white blanket the cover stands for, metres. It builds once the ground is white and melts when the blanket does (WeatherCover.AdvanceDeepSnow); only the quality tier that lifts the ground under snow (TerrainSnowDisplacement) shows it as height.")]
		[Range(0f, 3f)] public float DeepSnowMetres = 1f;
		[Tooltip("World hours of the heaviest snowfall to build deep snow from nothing to its deepest.")]
		[Min(0.1f)] public float DeepSnowHours = 4f;

		[Header("Render features (drawn by the renderers' Fish Module Passes)")]
		[Tooltip("The volumetric clouds, their steadying and the god rays (moved off the renderers).")]
		public FishCloudsFeature CloudsFeature = new FishCloudsFeature();
		[Tooltip("The fog's layer where the cloud march does not draw it.")]
		public FishHeightFogFeature HeightFog = new FishHeightFogFeature();
		[Tooltip("The froxel fog volume (the Performant renderer leaves the falls' mist out).")]
		public FishVolumetricFogFeature VolumetricFog = new FishVolumetricFogFeature();
		[Tooltip("The heat shimmer and mirages (not drawn by the Performant renderer).")]
		public FishHeatShimmerFeature HeatShimmer = new FishHeatShimmerFeature();

#if UNITY_EDITOR
		/// <summary>An edit to the features' settings reaches the renderers: their hosts make the features again.</summary>
		private void OnValidate()
		{
			ModuleRenderFeatures.Changed();
		}
#endif
		/// <summary>
		/// The loaded profile, if any. In the editor, a world scene played straight from its own file never runs the
		/// client boot that loads the profile into the cache: the weather still ran (the scene's controller hands its
		/// presentation the profile directly), but everything that asks here (sea life, the blade grass, the GPU detail
		/// scatter, terrain instancing) saw nothing, and sea life stayed idle. There the project's profile asset is
		/// loaded once instead. Builds always have it cached.
		/// </summary>
		public static WeatherRenderProfile Active
		{
			get
			{
				WeatherRenderProfile cached = GetFirst<WeatherRenderProfile>();
#if UNITY_EDITOR
				if (cached == null)
				{
					if (editorFallback == null && !editorFallbackTried)
					{
						editorFallbackTried = true;
						editorFallback = UnityEditor.AssetDatabase.LoadAssetAtPath<WeatherRenderProfile>(EditorProfilePath);
					}
					return editorFallback;
				}
#endif
				return cached;
			}
		}

#if UNITY_EDITOR
		/// <summary>The project's profile asset (WeatherRenderAssets.ProfilePath), for <see cref="Active"/>'s editor fallback.</summary>
		public const string EditorProfilePath = "Assets/FishMMO/Modules/WorldSimulation/Settings/Weather Render Profile.asset";
		private static WeatherRenderProfile editorFallback;
		private static bool editorFallbackTried;

		[UnityEditor.InitializeOnEnterPlayMode]
		private static void ResetEditorFallback()
		{
			editorFallback = null;
			editorFallbackTried = false;
		}
#endif

		/// <summary>The budget for a quality level index (0 Performant, 1 Balanced, 2+ High Fidelity).</summary>
		public WeatherTierSettings TierFor(int qualityLevel)
		{
			return qualityLevel <= 0 ? Performant : qualityLevel == 1 ? Balanced : HighFidelity;
		}

		public PrecipitationLook LookOf(WeatherChannel typeChannel)
		{
			switch (typeChannel)
			{
				case WeatherChannel.SnowWeight: return Snow;
				case WeatherChannel.HailWeight: return Hail;
				case WeatherChannel.AshWeight: return Ash;
				case WeatherChannel.SandWeight: return Sand;
				default: return Rain;
			}
		}
	}
}
