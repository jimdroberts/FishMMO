using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Knows where the steps are drawn of a flight that is walked as a smooth slope: a dungeon's stairs.
	/// </summary>
	public interface ISteppedGround
	{
		/// <summary>The step drawn at a point of the slope.</summary>
		/// <param name="point">Where the slope was met.</param>
		/// <param name="normal">Which way the slope faces there.</param>
		/// <param name="tread">The height a foot stands at, in the world.</param>
		/// <param name="nose">The height of the line over the steps' front edges, which a foot carried forward passes over.</param>
		/// <returns>False where no steps are drawn.</returns>
		bool TryTread(Vector3 point, Vector3 normal, out float tread, out float nose);
	}

	/// <summary>
	/// The flights whose steps are drawn but not solid. Presentation only: bodies walk the slope through the middle of the
	/// steps, which neither slows nor shakes them, and the figure's feet are set on the steps themselves (<see cref="FeetPose"/>).
	/// </summary>
	public static class SteppedGround
	{
		private static readonly List<ISteppedGround> known = new List<ISteppedGround>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => known.Clear();

		public static void Add(ISteppedGround ground)
		{
			if (ground != null && !known.Contains(ground))
			{
				known.Add(ground);
			}
		}

		public static void Remove(ISteppedGround ground) => known.Remove(ground);

		/// <summary>See <see cref="ISteppedGround.TryTread"/>.</summary>
		public static bool TryTread(Vector3 point, Vector3 normal, out float tread, out float nose)
		{
			for (int i = 0; i < known.Count; i++)
			{
				if (known[i].TryTread(point, normal, out tread, out nose))
				{
					return true;
				}
			}
			tread = nose = point.y;
			return false;
		}
	}
}
