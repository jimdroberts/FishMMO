#if UNITY_EDITOR
using System;
using System.Globalization;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The short way the suites write what a surface is made of, so that a biome's whole palette reads on two lines:
	/// <c>Stone</c> is the structure kit's plain stone, <c>Stone#8E8A80</c> the one a biome's palette coloured so,
	/// <c>Stone+Mossy</c> its mossy finish, <c>r:Basalt</c> a rock, <c>i:GlacialBlue</c> an ice, <c>c:Crystal_Violet</c> a
	/// cave's own art and <c>g:SandErg</c> a ground layer. <c>*C8C0B0</c> at the end tints any of them.
	/// </summary>
	public static class SuiteLooks
	{
		private const string GroundFolder = "Assets/Prefabs/Shared/Biomes/Generated/TerrainLayers/Ground_";

		/// <summary>The look as a kit names it, without its tint.</summary>
		public static string Look(string text)
		{
			text = Bare(text);
			if (text.StartsWith("g:", StringComparison.Ordinal))
			{
				return GroundFolder + text.Substring(2) + ".terrainlayer";
			}
			if (text.StartsWith("r:", StringComparison.Ordinal))
			{
				return "Rock_" + text.Substring(2);
			}
			if (text.StartsWith("i:", StringComparison.Ordinal))
			{
				return "Ice_" + text.Substring(2);
			}
			if (text.StartsWith("c:", StringComparison.Ordinal))
			{
				return "Cave_" + text.Substring(2);
			}
			int finish = text.IndexOf('+');
			string worn = finish < 0 ? string.Empty : "_" + text.Substring(finish + 1);
			string body = finish < 0 ? text : text.Substring(0, finish);
			int colour = body.IndexOf('#');
			return "Structure_" + (colour < 0 ? body : body.Substring(0, colour) + "_" + body.Substring(colour + 1) + "FF") + worn;
		}

		public static Color Tint(string text)
		{
			int star = text.IndexOf('*');
			return star < 0 ? Color.white : Colour(text.Substring(star + 1));
		}

		/// <summary>A surface of that look, its tint darkened to <paramref name="light"/> of itself.</summary>
		public static KitSurface Surface(DungeonSurface surface, string text, float light = 1f)
		{
			Color tint = Tint(text);
			return new KitSurface(surface, Look(text), new Color(tint.r * light, tint.g * light, tint.b * light, 1f));
		}

		/// <summary>A colour written as six hexadecimal digits.</summary>
		public static Color Colour(string hex)
		{
			if (hex == null || hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
			{
				throw new FormatException($"'{hex}' is not a colour of six hexadecimal digits.");
			}
			return new Color((value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f, 1f);
		}

		private static string Bare(string text)
		{
			int star = text.IndexOf('*');
			return star < 0 ? text : text.Substring(0, star);
		}
	}
}
#endif
