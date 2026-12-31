using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The night over the Lantern Boughs. The village is turned on the globe, and its moment chosen, so that the largest moon
	/// stands full where the scenery was made for it: ahead of the runner and to the left, over the hollow's rim.
	/// </summary>
	internal static class LanternBoughsSky
	{
		public const string ProfilePath = LanternBoughsArt.Folder + "/Lantern Boughs Sky.asset";

		/// <summary>How bright the moon falls on the ground, whatever its size and phase make of it.</summary>
		private const float Moonlight = 2.1f;

		/// <summary>What was found: the world hour, the local time of day it is, the way the scene is turned, and the moon's own share.</summary>
		public struct Night
		{
			public double Hours;
			public float Time01, Heading, Share;
		}

		public static Night Find(WorldAtlasScene beside, List<string> notes)
		{
			SolarSystemProfile system = SolarSystemProfile.Resolve(beside.Body);
			if (system == null) throw new InvalidOperationException("The body stands in no solar system.");
			Vector3 wanted = LanternBoughsScenery.Moon.normalized;
			float high = Mathf.Asin(wanted.y) * Mathf.Rad2Deg;
			var state = new CelestialState();
			var best = new Night();
			float score = float.MinValue, found = 0f;
			for (double hours = 1000.0; hours < 9000.0; hours += 0.1)
			{
				state.Compute(system, beside.Body, hours, beside.Latitude, beside.Longitude, 0f);
				if (state.SunAltitude > -19f || state.Moon < 0) continue;
				SkyBodyState moon = state.Bodies[state.Moon];
				float off = Mathf.Abs(moon.AltitudeDegrees - high);
				if (off > 4f || moon.Shadowed > 0.01f) continue;
				float others = 0f;
				for (int i = 0; i < state.Bodies.Count; i++) if (i != state.Moon && state.Bodies[i].Kind == SkyBodyKind.Moon && state.Bodies[i].AltitudeDegrees > 0f) others += state.Bodies[i].Illumination;
				float fits = moon.Illumination * 10f - off - others * 2f;
				if (fits <= score) continue;
				score = fits;
				found = moon.AltitudeDegrees;
				float azimuth = Mathf.Atan2(moon.Direction.x, moon.Direction.z) - Mathf.Atan2(wanted.x, wanted.z), size = Mathf.Clamp(moon.AngularRadius / 0.0045f, 0f, 1.75f);
				best = new Night
				{
					Hours = hours, Time01 = (float)CelestialMath.LocalTime01(system, beside.Body, hours, beside.Longitude), Heading = Mathf.Repeat(azimuth * Mathf.Rad2Deg + 180f, 360f) - 180f,
					Share = moon.Illumination * Mathf.Clamp01(moon.AltitudeDegrees / 10f + 0.3f) * size * size,
				};
			}
			if (score == float.MinValue) throw new InvalidOperationException("The moon never stands where it is wanted at night.");
			notes.Add($"Moon: at world hour {best.Hours:0.0}, {best.Time01 * 24f:0.0} o'clock, {found:0.0} degrees high, {best.Share:0.00} of a reference moon; heading {best.Heading:0}.");
			return best;
		}

		public static SkyProfile Paint(Night night)
		{
			var sky = AssetDatabase.LoadAssetAtPath<SkyProfile>(ProfilePath);
			if (sky == null)
			{
				sky = ScriptableObject.CreateInstance<SkyProfile>();
				AssetDatabase.CreateAsset(sky, ProfilePath);
			}
			Gradient Always(float r, float g, float b)
			{
				var colour = new Color(r, g, b);
				return SkyProfile.Make(colour, colour, colour, colour, colour);
			}
			sky.UseAuthoredColours = true;
			sky.Zenith = Always(0.018f, 0.050f, 0.080f);
			sky.Horizon = Always(0.060f, 0.165f, 0.195f);
			sky.Ground = Always(0.020f, 0.030f, 0.045f);
			sky.Fog = Always(0.070f, 0.125f, 0.160f);
			sky.AmbientSky = Always(0.330f, 0.460f, 0.530f);
			sky.AmbientEquator = Always(0.240f, 0.340f, 0.410f);
			sky.AmbientGround = Always(0.180f, 0.165f, 0.245f);
			sky.CloudLit = Always(0.16f, 0.24f, 0.29f);
			sky.CloudShadow = Always(0.03f, 0.05f, 0.07f);
			sky.MoonLight = new Color(0.64f, 0.84f, 1f);
			sky.MoonIntensity = AnimationCurve.Constant(-90f, 90f, Moonlight / Mathf.Max(0.05f, night.Share));
			sky.LargerThanLife = true;
			sky.BodyDiscScale = 5f;
			sky.StarBrightness = 1.5f;
			sky.MilkyWay = 0.9f;
			EditorUtility.SetDirty(sky);
			AssetDatabase.SaveAssets();
			return sky;
		}
	}
}
