using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A housing plot as harvested into the world scene details cache: what a server needs to send its owner home when the plot's
	/// scene is not loaded there.
	/// </summary>
	[Serializable]
	public class ScenePlotDetails
	{
		/// <summary>The plot's canonical key, unique within its scene.</summary>
		public string Key;

		/// <summary>Where the deed post stands, in world space.</summary>
		public Vector3 Position;

		/// <summary>The deed post's facing, degrees about up.</summary>
		public float Yaw;

		/// <summary>
		/// Where a traveller lands: in front of the deed post and outside the plot, so a traveller the plot is closed to is not put
		/// straight back out of it.
		/// </summary>
		public Vector3 ArrivalPosition;

		/// <summary>The traveller's facing on arrival, degrees about up: toward the deed post.</summary>
		public float ArrivalYaw;
	}

	/// <summary>A scene object the details cache harvests as a housing plot. The Housing module's foundation is one.</summary>
	public interface IScenePlot
	{
		/// <summary>The plot's details, or null when it has no usable key.</summary>
		ScenePlotDetails ToPlotDetails();
	}
}
