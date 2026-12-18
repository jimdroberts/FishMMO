using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A region's fog: how thick and how deep it lies, and how fast it comes in. Drawn as the volumetric fog layer (low cloud
	/// along the ground), never as Unity's distance fog.
	/// </summary>
	[Serializable]
	public class FogSettings
	{
		/// <summary>
		/// Whether fog is enabled for the region.
		/// </summary>
		public bool Enabled = false;

		/// <summary>
		/// The rate at which fog settings change (e.g., for smooth transitions between regions).
		/// </summary>
		public float ChangeRate = 0.0f;

		/// <summary>
		/// The mode of the fog (Linear, Exponential, ExponentialSquared).
		/// </summary>
		public FogMode Mode = FogMode.Exponential;

		/// <summary>
		/// Not drawn: the fog is lit by the light it stands in, as any fog is (the volumetric fog layer). Kept for authored data.
		/// </summary>
		public Color Color = Color.gray;

		/// <summary>
		/// The density of the fog (used in exponential modes).
		/// </summary>
		public float Density = 0.0f;

		/// <summary>
		/// The starting distance from the camera where fog begins (used in linear mode).
		/// </summary>
		public float StartDistance = 0.0f;

		/// <summary>
		/// The ending distance from the camera where fog reaches full effect (used in linear mode).
		/// </summary>
		public float EndDistance = 0.0f;

		/// <summary>
		/// How deep the region's fog lies over the ground, in metres. The fog is drawn as a layer of the volumetric fog
		/// (the cloud march's ground fog), so it has a top: above it the air is clear. Its thickness comes from Density
		/// (exponential modes) or EndDistance (linear: the distance at which it hides everything).
		/// </summary>
		public float Depth = 40.0f;
	}
}