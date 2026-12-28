using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The farthest look of a piece with all its surfaces in one: from there a wall is a few pixels of one colour, and a castle
	/// that wears twenty materials would be drawn a hundred and fifty times for it.
	/// </summary>
	public static class PieceFar
	{
		/// <summary>The picture is a sheet of plain colours: the surfaces by number, then the small things' own colours.</summary>
		public const int Columns = 16, Rows = 8;

		private const int Swatches = 64, SwatchCount = 32;

		/// <summary>What glows at night, or is looked through, stays by itself.</summary>
		public static bool Joins(Surface surface) => surface != Surface.Glass && surface != Surface.StainedGlass && surface != Surface.Crystal && surface != Surface.Glow;

		/// <summary>The same faces, wearing <see cref="Surface.Far"/>.</summary>
		public static PieceModel Of(PieceModel model)
		{
			var made = new PieceModel();
			var all = new MeshPart();
			foreach (KeyValuePair<Surface, MeshPart> pair in model.Parts)
			{
				if (!Joins(pair.Key))
				{
					made.Parts[pair.Key] = pair.Value;
					continue;
				}
				MeshPart part = pair.Value, fire = null;
				bool props = pair.Key == Surface.Props;
				for (int i = 0; i < part.Triangles.Count; i += 3)
				{
					int swatch = props ? SwatchAt(part.Uvs[part.Triangles[i]]) : 0;
					bool burns = props && (swatch == (int)Swatch.Flame || swatch == (int)Swatch.Ember);
					if (burns && fire == null) made.Parts[Surface.Props] = fire = new MeshPart();
					MeshPart into = burns ? fire : all;
					for (int k = 0; k < 3; k++)
					{
						int from = part.Triangles[i + k];
						into.Triangles.Add(into.Positions.Count);
						into.Positions.Add(part.Positions[from]);
						into.Normals.Add(part.Normals[from]);
						into.Uvs.Add(burns ? part.Uvs[from] : At(props ? Swatches + swatch : (int)pair.Key));
					}
				}
			}
			if (all.Triangles.Count > 0) made.Parts[Surface.Far] = all;
			return made;
		}

		/// <summary>The colours of the sheet, its lowest row first.</summary>
		/// <param name="worn">What is worn in place of a surface, and the colour laid over it.</param>
		public static Color32[] Sheet(Func<Surface, (Surface to, Color tint)> worn)
		{
			var sheet = new Color32[Columns * Rows];
			for (int i = 0; i < sheet.Length; i++) sheet[i] = new Color32(128, 128, 128, 255);
			for (int i = 0; i < Means.Length; i++)
			{
				(Surface to, Color tint) = worn((Surface)i);
				sheet[i] = Over((int)to < Means.Length ? Means[(int)to] : Means[i], tint);
			}
			Color small = worn(Surface.Props).tint;
			for (int i = 0; i < SwatchCount; i++) sheet[Swatches + i] = Over(SwatchMeans[i], small);
			return sheet;
		}

		private static Vector2 At(int cell) => new Vector2((cell % Columns + 0.5f) / Columns, (cell / Columns + 0.5f) / Rows);

		private static int SwatchAt(Vector2 uv)
		{
			int x = Math.Min(7, Math.Max(0, (int)(uv.x * 8f))), y = Math.Min(3, Math.Max(0, (int)((1f - uv.y) * 4f)));
			return y * 8 + x;
		}

		/// <summary>A colour laid over another as the shader does it: light is multiplied, not the numbers in a picture.</summary>
		private static Color32 Over(uint colour, Color tint)
		{
			return new Color32(Lay(colour >> 16 & 255, tint.r), Lay(colour >> 8 & 255, tint.g), Lay(colour & 255, tint.b), 255);

			static byte Lay(uint value, float by) => (byte)Math.Min(255.0, Math.Round(255.0 * Shown(Light(value / 255.0) * Light(by))));
		}

		internal static double Light(double shown) => shown <= 0.04045 ? shown / 12.92 : Math.Pow((shown + 0.055) / 1.055, 2.4);
		internal static double Shown(double light) => light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1.0 / 2.4) - 0.055;

		/// <summary>The mean colour of each surface's picture, and of each colour in the props picture. A test holds them to the painter.</summary>
		internal static readonly uint[] Means = { 0xDBC9A9, 0x5B4532, 0x876749, 0x9C8163, 0x867F74, 0xAA9F8D, 0x887F72, 0x976F5D, 0x725343, 0x9B7F52, 0x8A6240, 0xD9D8D7, 0x8B9B91, 0xA6896D, 0x9A6C45, 0xD5D1C9, 0xB08E67, 0x585760, 0xABC9DA, 0xC29467, 0xA99459, 0x9B875B, 0xC9BA98, 0x454040, 0xCDA049, 0xE2DFD7, 0xE2DFD7, 0xA58A60, 0x57662F, 0xCED3DC, 0xDC8971, 0x1C191D, 0x423E3D, 0xAD6D4B, 0xC0CBDB, 0x745C44, 0x6DA58E, 0x7D766B, 0xD0CECB, 0x79605D, 0x9A8A58, 0x473F37, 0x8C7152, 0x8E6948, 0xC3B494, 0xB2AA99, 0x94C4DD, 0x978F51, 0x5C6E37, 0xA0876F };
		internal static readonly uint[] SwatchMeans = { 0x38373B, 0xB48744, 0x97352D, 0x3A557E, 0x47693F, 0xD7C5A1, 0xC3A15C, 0xDD622D, 0xFFC256, 0x1D1A19, 0x4F7535, 0xD56E88, 0xE7E2D5, 0xECC344, 0x6F482F, 0xA96544, 0x7B2D2A, 0x3A4F71, 0x3C5A41, 0xDACBA8, 0x623B70, 0xE6D9B6, 0xA68A63, 0xD4CAB6, 0x9D7F53, 0x5B8290, 0xBC8146, 0xA83728, 0x9CA0A5, 0xCFA242, 0x4F3B2B, 0x617139 };
	}
}
