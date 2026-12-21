using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Converts party vitals between the values the game holds and the quantised wire form.
	/// </summary>
	/// <remarks>
	/// Pure functions, unit tested for round-trip error. A fraction survives the byte with at
	/// most half a step (1/510) of error, which is below a pixel on any party bar; a rate is
	/// rounded to the unit and clamped, which is exactly what the meter readout does anyway.
	/// </remarks>
	public static class PartyVitalsQuantiser
	{
		/// <summary>Quantises a 0..1 fraction to 0..255. Out-of-range input is clamped.</summary>
		public static byte FractionToByte(float fraction)
		{
			if (float.IsNaN(fraction) || fraction <= 0.0f)
			{
				return 0;
			}
			if (fraction >= 1.0f)
			{
				return 255;
			}
			return (byte)Mathf.RoundToInt(fraction * 255.0f);
		}

		/// <summary>Restores a fraction from its byte form.</summary>
		public static float ByteToFraction(byte value)
		{
			return value / 255.0f;
		}

		/// <summary>Rounds a per-second rate to the unit and clamps it to what a ushort holds.</summary>
		public static ushort RateToUInt16(float rate)
		{
			if (float.IsNaN(rate) || rate <= 0.0f)
			{
				return 0;
			}
			if (rate >= ushort.MaxValue)
			{
				return ushort.MaxValue;
			}
			return (ushort)Mathf.RoundToInt(rate);
		}
	}
}
