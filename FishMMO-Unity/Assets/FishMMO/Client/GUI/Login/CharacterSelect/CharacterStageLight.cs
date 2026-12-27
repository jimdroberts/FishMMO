using FishMMO.Shared;
using FishMMO.Shared.Celestial;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// The light the torches of the character select and creation screens throw on whoever stands between them, from dusk to
	/// dawn, over the sky's own.
	/// </summary>
	/// <remarks>
	/// The torches burn as every torch in the world does (<see cref="PlacedFires"/>), and light the ground and the walls
	/// where the quality level draws lamps' light. The lowest one, which the web client starts on, draws none, and at night
	/// a character there was a dark shape. So the characters are given the torches' light directly, as light probe
	/// coefficients: every level draws those, and no shader or pipeline is added for it.
	/// </remarks>
	internal static class CharacterStageLight
	{
		private static readonly int NightLightsId = Shader.PropertyToID("_FishNightLights");

		/// <summary>A pitch torch's colour, linear, and a softer one for what the lit ground gives back.</summary>
		private static readonly Color Flame = new Color(1f, 0.62f, 0.33f), Bounce = new Color(1f, 0.74f, 0.52f);

		/// <summary>How strongly a torch a metre away lights, and the front light every character has however long the row is.</summary>
		private const float TorchStrength = 1.0f, FrontStrength = 0.36f, BounceStrength = 0.06f;

		/// <summary>The height of a face over the feet, and of a flame over the foot of its post.</summary>
		private const float FaceHeight = 1.5f, FlameHeight = 1.97f;

		/// <summary>The light on a character standing at <paramref name="feet"/>, or null by day, when the sky's is enough.</summary>
		/// <param name="feet">Where it stands.</param>
		/// <param name="toViewer">The way the stand faces.</param>
		/// <param name="torches">The torches' posts.</param>
		public static SphericalHarmonicsL2? At(Vector3 feet, Vector3 toViewer, Transform[] torches)
		{
			float night = Mathf.Clamp01(Shader.GetGlobalFloat(NightLightsId));
			if (night <= 0f)
			{
				return null;
			}
			LightProbes.GetInterpolatedProbe(feet, null, out SphericalHarmonicsL2 light);
			return Add(light, feet, toViewer, torches, night, WorldMotion.Wrapped(WorldMotion.ShaderWrapSeconds));
		}

		/// <summary><paramref name="light"/> with the torches' added, <paramref name="night"/> of it (0 to 1).</summary>
		public static SphericalHarmonicsL2 Add(SphericalHarmonicsL2 light, Vector3 feet, Vector3 toViewer, Transform[] torches, float night, float time)
		{
			Vector3 face = feet + Vector3.up * FaceHeight;
			for (int i = 0; i < torches.Length; i++)
			{
				if (torches[i] == null)
				{
					continue;
				}
				Vector3 way = torches[i].position + Vector3.up * FlameHeight - face;
				// The torches' own flicker (SiteLightPool), each on its own beat.
				float phase = i * 2.3f;
				float flicker = 0.88f + 0.08f * Mathf.Sin(time * 9.7f + phase) + 0.04f * Mathf.Sin(time * 15.3f + phase * 1.9f);
				light.AddDirectionalLight(way.normalized, Flame, TorchStrength * night * flicker / Mathf.Max(1f, way.sqrMagnitude));
			}
			light.AddDirectionalLight((toViewer.normalized + Vector3.up * 0.35f).normalized, Flame, FrontStrength * night);
			light.AddAmbientLight(Bounce * (BounceStrength * night));
			return light;
		}
	}
}
