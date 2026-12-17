using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>Where a character travelling to a plot is set down: in front of its deed post, outside the land.</summary>
	/// <remarks>
	/// Outside, because a traveller may hold no key, and an owner's guests hold none that works while the house is being built on:
	/// the trespass sweep would put them out again a moment after they arrived.
	/// </remarks>
	public static class PlotArrival
	{
		/// <summary>
		/// How far past the plot's edge, metres. A party arriving through a gate spreads 1.6 m round the point
		/// (<c>GateRules.ArrivalSpot</c>) and all of it must stay off the land; a district's lane is 6 m wide.
		/// </summary>
		public const float ClearanceMetres = 2.5f;

		/// <summary>The arrival point, level with the post, and the facing (degrees about up) back toward it.</summary>
		/// <param name="land">The plot's volume.</param>
		/// <param name="post">Where the deed post stands.</param>
		/// <param name="postForward">The way the post faces: the street.</param>
		public static Vector3 InFrontOf(Bounds land, Vector3 post, Vector3 postForward, out float yaw)
		{
			var street = new Vector3(postForward.x, 0f, postForward.z);
			street = street.sqrMagnitude > 1e-6f ? street.normalized : Vector3.forward;
			float alongX = ToEdge(post.x, street.x, land.min.x, land.max.x);
			float alongZ = ToEdge(post.z, street.z, land.min.z, land.max.z);
			float toEdge = Mathf.Max(0f, Mathf.Min(alongX, alongZ));
			yaw = Mathf.Repeat(Mathf.Atan2(-street.x, -street.z) * Mathf.Rad2Deg, 360f);
			return post + street * (toEdge + ClearanceMetres);
		}

		/// <summary>How far along a direction's component the land's edge is, metres; endless when it does not move on this axis.</summary>
		private static float ToEdge(float from, float direction, float min, float max)
		{
			if (Mathf.Abs(direction) < 1e-5f)
			{
				return float.MaxValue;
			}
			return ((direction > 0f ? max : min) - from) / direction;
		}
	}
}
