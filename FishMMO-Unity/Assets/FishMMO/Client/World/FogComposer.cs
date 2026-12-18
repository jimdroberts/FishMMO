using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>Fog settings as values.</summary>
	public struct FogState
	{
		public bool Enabled;
		public FogMode Mode;
		public Color Color;
		public float Density;
		public float StartDistance;
		public float EndDistance;
		/// <summary>How deep a region's fog lies over the ground, m (FogSettings.Depth): it is drawn as a layer of the volumetric fog.</summary>
		public float Depth;

		/// <remarks>Exponential fog at no density fogs nothing: read as off (it is what <see cref="FogComposer"/> writes for none).</remarks>
		public static FogState FromRenderSettings() => new FogState
		{
			Enabled = RenderSettings.fog && !(RenderSettings.fogMode != FogMode.Linear && RenderSettings.fogDensity <= 0f),
			Mode = RenderSettings.fogMode,
			Color = RenderSettings.fogColor,
			Density = RenderSettings.fogDensity,
			StartDistance = RenderSettings.fogStartDistance,
			EndDistance = RenderSettings.fogEndDistance,
			// A scene's own fog says nothing of how deep it lies: the region default (FogSettings.Depth).
			Depth = 40f,
		};

		/// <summary>
		/// The fog's extinction at the ground, 1/m, as the volumetric fog layer takes it: the density of an exponential fog,
		/// and for a linear one the extinction whose visibility (2 % contrast, Koschmieder) is its end distance. 0 when off.
		/// </summary>
		public float Extinction
		{
			get
			{
				if (!Enabled)
				{
					return 0f;
				}
				if (Mode == FogMode.Linear)
				{
					return EndDistance > 1f ? 3.912f / EndDistance : 0f;
				}
				return Mathf.Max(0f, Density);
			}
		}

		public void WriteToRenderSettings()
		{
			RenderSettings.fog = Enabled;
			RenderSettings.fogMode = Mode;
			RenderSettings.fogColor = Color;
			RenderSettings.fogDensity = Density;
			RenderSettings.fogStartDistance = StartDistance;
			RenderSettings.fogEndDistance = EndDistance;
		}
	}

	/// <summary>
	/// The one writer of the scene's fog settings. Unity's built-in distance fog is never drawn: every fog is the
	/// volumetric one — the weather's fog layer and its rain, walked by the cloud march (FishCloudVolume.hlsl), or by the
	/// froxel and analytic passes where the march does not run. Region fog changes go to <see cref="Base"/>, which the
	/// fog layer reads (<see cref="RegionFog"/>, FogLayerView.Of); weather goes to <see cref="SetWeather"/>, which
	/// now carries nothing for the distance fog (WeatherFogPresenter.UniformExtinction).
	/// </summary>
	/// <remarks>
	/// The distance fog lit every surface by distance alone, in one flat colour, on top of the volumetric fog: in a storm
	/// at night it laid the rain's colour over the far land while the march laid the same rain, lit differently, over the
	/// sky and the cloud in front of it, so the far mountains stood out against their own weather.
	/// </remarks>
	public static class FogComposer
	{
		/// <summary>The editor's fog switch (Dashboard → Weather Tools → Fog): kept in EditorPrefs and set again after every domain
		/// reload. Always false in a build. Core so the fog's off switch reaches the region's fog without the weather.</summary>
		public static bool EditorFogOff;

		/// <summary>Whether any fog is drawn: off, the region's fog and the weather's all stop at once.</summary>
		public static bool DrawFog => !EditorFogOff;

		private static FogState baseFog;
		private static bool hasBase;
		private static bool regionColor;
		private static Color skyColor;
		private static bool hasSkyColor;
		private static Color weatherColor = Color.gray;
		private static float weatherAmount;
		private static float weatherDensity;
		private static float weatherEnd = 100f;

		/// <summary>
		/// Whether Unity's distance fog fogs anything: never (it is written on at no density, see <see cref="Apply"/>). Kept
		/// for what asked: the sky's horizon blend into it is nothing while it is false.
		/// </summary>
		public static bool Active { get; private set; }

		/// <summary>
		/// The region's fog as the volumetric fog layer takes it (FogLayerView.Of): the eased region fog, with nothing while
		/// the fog switch (<see cref="DrawFog"/>) is off.
		/// </summary>
		public static FogState RegionFog
		{
			get
			{
				FogState region = Base;
				region.Enabled &= DrawFog;
				return region;
			}
		}
		/// <summary>The region fog, before weather. Taken from the scene on first use.</summary>
		public static FogState Base
		{
			get
			{
				if (!hasBase)
				{
					baseFog = FogState.FromRenderSettings();
					hasBase = true;
				}
				return baseFog;
			}
			set
			{
				baseFog = value;
				hasBase = true;
				Apply();
			}
		}

		/// <summary>Sets the region fog, marking its colour as the region's own (it then beats the sky's).</summary>
		public static void SetRegionFog(FogState fog)
		{
			regionColor = true;
			Base = fog;
		}

		/// <summary>
		/// The sky's horizon colour. Fog takes it unless a region set its own colour, so distant
		/// ground and sky meet without a seam.
		/// </summary>
		public static void SetSkyColor(Color color)
		{
			skyColor = color;
			hasSkyColor = true;
			Apply();
		}

		/// <summary>
		/// The weather's share (0..1), its colour, the extinction it adds (1/m, exponential fog) and
		/// the visibility it pulls a linear fog's end to (m) — all of them the distance fog's part of the
		/// weather only (WeatherFogPresenter.UniformExtinction): what is falling, and the fog's drops only
		/// where nothing draws their layer. While the cloud march draws the fog, handed the drops here as
		/// well they would take their light twice, once in the layer and again as a flat wash over
		/// everything — and switch this fog on, which melts the sky's horizon into it.
		/// </summary>
		public static void SetWeather(float amount, Color color, float addedDensity, float endDistance)
		{
			weatherAmount = Mathf.Clamp01(amount);
			weatherColor = color;
			weatherDensity = Mathf.Max(0f, addedDensity);
			weatherEnd = Mathf.Max(1f, endDistance);
			Apply();
		}

		/// <summary>Forgets the base (a new scene brings its own) and the weather.</summary>
		public static void Reset()
		{
			hasBase = false;
			weatherAmount = 0f;
			regionColor = false;
			hasSkyColor = false;
		}

		/// <summary>The combined fog for a base and a weather contribution.</summary>
		public static FogState Compose(FogState region, float amount, Color color, float addedDensity, float endDistance)
		{
			amount = Mathf.Clamp01(amount);
			if (amount <= 0.001f)
			{
				return region;
			}
			FogState result = region;
			if (!region.Enabled)
			{
				// No region fog: the weather's own. Exponential, because light through a fog falls
				// off exponentially with distance; the extinction is already the physical one, so it
				// is used as it is and the share only decides the colour.
				result.Enabled = true;
				result.Mode = FogMode.Exponential;
				result.Color = color;
				result.Density = addedDensity;
				result.StartDistance = 0f;
				result.EndDistance = endDistance;
				return result;
			}
			result.Color = Color.Lerp(region.Color, color, amount);
			// Extinctions add: two things in the air each take their own share of the light.
			result.Density = region.Density + addedDensity;
			result.EndDistance = Mathf.Min(region.EndDistance, endDistance);
			result.StartDistance = Mathf.Min(region.StartDistance, result.EndDistance * 0.5f);
			return result;
		}

		public static void Apply()
		{
			FogState region = Base;
			if (hasSkyColor && !regionColor)
			{
				region.Color = skyColor;
			}
			// The weather's fog is lit by the same sky as everything else. Its colour comes from the
			// render profile as one pale daytime grey, and used as it stood that grey was the fog's
			// colour at midnight too — so a night mist glowed, on the ground and (since the sky's
			// own fog takes this colour) in a white band right round the horizon. Dimmed to the sky's
			// own brightness, which is the horizon colour the sky hands over every frame.
			Color weather = weatherColor;
			if (hasSkyColor)
			{
				float skyLight = skyColor.r * 0.2126f + skyColor.g * 0.7152f + skyColor.b * 0.0722f;
				float dim = Mathf.Clamp01(skyLight / 0.7f);
				weather = new Color(weatherColor.r * dim, weatherColor.g * dim, weatherColor.b * dim, weatherColor.a);
			}
			FogState composed = Compose(region, weatherAmount, weather, weatherDensity, weatherEnd);
			// Only the colour is kept, for what still reads it as the air's colour (the sky's _FishSkyFogColor). Unity's
			// distance fog itself is never drawn: the region's fog and the weather's are the volumetric fog's.
			Active = false;
			/* Written as exponential fog at no density, never as fog switched off: switched off, URP draws every lit shader
			 * without FOG_EXP, so each change flipped every material to another shader variant, which the editor compiled
			 * then and there in Play. Density 0 fogs nothing. */
			composed.Enabled = true;
			composed.Mode = FogMode.Exponential;
			composed.Density = 0f;
			composed.WriteToRenderSettings();
		}
	}
}
