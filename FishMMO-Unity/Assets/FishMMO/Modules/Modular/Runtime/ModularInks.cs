using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// Every ink in use, once, in a small texture all shaders can read (_ModularInks: a row each, the colour, the layers, the
	/// settings), so that a point carries two bytes that say which is its own. Kept as long as the game runs: a city has a few dozen.
	/// Main thread only.
	/// </summary>
	public static class ModularInks
	{
		/// <summary>How many there can be.</summary>
		public const int Most = 4096;

		private const int Columns = 3;
		private static readonly int Name = Shader.PropertyToID("_ModularInks");
		private static readonly Dictionary<ModularInk, int> rows = new Dictionary<ModularInk, int>();
		private static readonly List<ModularInk> inks = new List<ModularInk>();
		private static Texture2D table;

		public static int Count => inks.Count;

		/// <summary>The row of an ink; a new one the first time. Below zero when there is no more room, which wants the ink written out.</summary>
		public static int RowOf(in ModularInk ink)
		{
			if (rows.TryGetValue(ink, out int row) && table != null)
			{
				return row;
			}
			if (table != null && inks.Count >= Most)
			{
				return -1;
			}
			if (!rows.TryGetValue(ink, out row))
			{
				rows.Add(ink, row = inks.Count);
				inks.Add(ink);
			}
			if (table == null || table.height < inks.Count)
			{
				int height = Mathf.NextPowerOfTwo(Mathf.Max(64, inks.Count));
				Texture2D before = table;
				table = new Texture2D(Columns, height, TextureFormat.RGBAHalf, false, true) { name = "Modular Inks", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
				table.SetPixels(new Color[Columns * height]);
				for (int i = 0; i < inks.Count; i++)
				{
					Write(i);
				}
				if (before != null)
				{
					ModularShape.Destroy(before);
				}
			}
			else
			{
				Write(row);
			}
			table.Apply(false, false);
			Shader.SetGlobalTexture(Name, table);
			return row;
		}

		public static ModularInk At(int row) => inks[row];

		private static void Write(int row)
		{
			ModularInk ink = inks[row];
			table.SetPixel(0, row, new Color(ink.Colour.r / 255f, ink.Colour.g / 255f, ink.Colour.b / 255f, ink.Colour.a / 255f));
			table.SetPixel(1, row, new Color(ink.Layers.r, ink.Layers.g, ink.Layers.b, ink.Layers.a));
			table.SetPixel(2, row, new Color(ink.Settings.x, ink.Settings.y, ink.Settings.z, ink.Settings.w));
		}
	}
}
