using UnityEngine;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// How steep the ground can be and still hold snow standing on it: the C# twin of FishSnowSlope.hlsl, which the terrain,
	/// the ground-contact band and the grass share. Whole on ground a person can walk up, gone soon after.
	/// </summary>
	public static class SnowSlopeShape
	{
		/// <summary>The upward part of the ground's normal down to which snow keeps its whole height (26°). FISH_SNOW_LIFT_FULL mirrors it.</summary>
		public const float LiftFull = 0.90f;

		/// <summary>The upward part of the ground's normal at which none stands (50°). FISH_SNOW_LIFT_BARE mirrors it.</summary>
		public const float LiftBare = 0.64f;

		/// <summary>The share of its height the snow keeps on ground whose normal points this far up, 0..1. FishSnowLiftHold mirrors it.</summary>
		public static float LiftHold(float up)
		{
			float t = Mathf.Clamp01((up - LiftBare) / (LiftFull - LiftBare));
			return t * t * (3f - 2f * t);
		}

		/// <summary>The slope up to which ground painted as snow keeps it, and the one past which none of it is left, degrees.</summary>
		public const float PaintFull = 36f, PaintBare = 50f;

		/// <summary>The share of painted snow the ground keeps on this slope, 0..1: what is painted lets go where what falls does.</summary>
		public static float PaintHold(float slopeDegrees)
		{
			float t = Mathf.Clamp01((PaintBare - slopeDegrees) / (PaintBare - PaintFull));
			return t * t * (3f - 2f * t);
		}

		/// <summary>Whether a ground of this name is loose snow or frost, which slides off a steep face; ice clings and is not.</summary>
		public static bool Sheds(string ground) => ground != null
			&& (ground.StartsWith("Ground_Snow", System.StringComparison.Ordinal) || ground.StartsWith("Ground_Frost", System.StringComparison.Ordinal));
	}
}
