using System;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// Whether the volumetric clouds are drawn, and how far they are softened: the player's controls, in the options'
	/// graphics rows.
	/// </summary>
	/// <remarks>
	/// A performance control. Off, the cloud march, its steadying and composite, the god rays, the cloud shadows on the
	/// ground and the light volume all stop (FishCloudsFeature, SkySystem); the sky, the weather's light, rain and fog
	/// go on as they are. The clouds were most of a fair sky's frame (ScenePerfProbe).
	/// </remarks>
	public static class ClientCloudSettings
	{
		/// <summary>Raised when the switch changes.</summary>
		public static event Action OnChanged;

		/// <summary>Whether the clouds are drawn; on for a fresh install.</summary>
		public static bool Enabled => ClientSettings.GetBool(ClientSettings.CloudsEnabledKey, true);

		/// <summary>The softening a fresh install draws the clouds with, screen pixels.</summary>
		public const float DefaultBlur = 5f;
		/// <summary>The least softening: none, the clouds as they are rebuilt.</summary>
		public const float MinimumBlur = 0f;
		/// <summary>The most softening the composite takes (FishClouds.shader: five by five taps, three quarters of it apart).</summary>
		public const float MaximumBlur = 8f;

		private static float blur = float.NaN;

		/// <summary>
		/// How far the clouds are softened, screen pixels: the σ of the composite's edge-aware Gaussian over the rebuilt
		/// clouds (FishCloudsFeature). Wider hides more of the march's grain and smooths a dark sky's gradients, and softens
		/// the finest edges of a fair-weather cloud with them; 0 draws the clouds as they are rebuilt. Read every frame, so
		/// held here and not parsed from the store each time.
		/// </summary>
		public static float Blur
		{
			get
			{
				if (float.IsNaN(blur))
				{
					blur = ClientSettings.GetFloat(ClientSettings.CloudBlurKey, DefaultBlur, MinimumBlur, MaximumBlur);
				}
				return blur;
			}
		}

		/// <summary>Writes the switch and tells whoever listens.</summary>
		public static void SetEnabled(bool value)
		{
			ClientSettings.Set(ClientSettings.CloudsEnabledKey, value);
			Changed();
		}

		/// <summary>Writes the softening and tells whoever listens.</summary>
		public static void SetBlur(float value)
		{
			blur = float.IsNaN(value) || float.IsInfinity(value) ? DefaultBlur : Mathf.Clamp(value, MinimumBlur, MaximumBlur);
			ClientSettings.Set(ClientSettings.CloudBlurKey, blur);
			Changed();
		}

		private static void Changed()
		{
			try
			{
				OnChanged?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Error("ClientCloudSettings", "A cloud-settings subscriber threw.", ex);
			}
		}
	}
}
