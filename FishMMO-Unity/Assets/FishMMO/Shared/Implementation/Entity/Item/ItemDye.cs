using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The colour an item is dyed, as one number: what the item, the wire and the database hold. Zero is not dyed, so a
	/// colour always has its top byte set and black is a dye like any other.
	/// </summary>
	public static class ItemDye
	{
		/// <summary>Not dyed: the item has its own colours.</summary>
		public const int None = 0;

		private const uint Dyed = 0xFF000000u;

		/// <summary>The dye of a colour. Its alpha is not used: a dye covers.</summary>
		public static int Pack(Color32 color)
		{
			uint red = color.r;
			uint green = color.g;
			uint blue = color.b;
			return unchecked((int)(Dyed | (red << 16) | (green << 8) | blue));
		}

		/// <summary>True when <paramref name="dye"/> is a colour or <see cref="None"/>; anything else was not made here.</summary>
		public static bool IsValid(int dye)
		{
			return dye == None || (unchecked((uint)dye) & Dyed) == Dyed;
		}

		/// <summary>The colour of a dye. False, and white, when it is not dyed.</summary>
		public static bool TryGetColor(int dye, out Color32 color)
		{
			uint bits = unchecked((uint)dye);
			if ((bits & Dyed) != Dyed)
			{
				color = new Color32(255, 255, 255, 255);
				return false;
			}
			color = new Color32((byte)((bits >> 16) & 0xFFu), (byte)((bits >> 8) & 0xFFu), (byte)(bits & 0xFFu), 255);
			return true;
		}
	}
}
