using System;
using System.Collections.Generic;
#if !UNITY_SERVER || UNITY_EDITOR
using UnityEngine;
#endif

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Pieces of a texture that has no copy in the machine's own memory: gathered beside one another in a small texture and laid
	/// over the large one on the graphics card. A door that opens changes some hundred cells of a hundred thousand.
	/// </summary>
	public sealed class DungeonLightPatch
	{
		public readonly struct Part
		{
			/// <summary>Where it belongs, where it lies here, and its size, in texels.</summary>
			public readonly int ToX, ToY, X, Y, Width, Height;

			public Part(int toX, int toY, int x, int y, int width, int height)
			{
				ToX = toX;
				ToY = toY;
				X = x;
				Y = y;
				Width = width;
				Height = height;
			}
		}

		public readonly List<Part> Pieces = new List<Part>();
		public byte[] Texels { get; private set; } = Array.Empty<byte>();
		public int Width { get; private set; }
		/// <summary>How many rows are in use.</summary>
		public int Height { get; private set; }
		private int bytes, row, column;

		/// <summary>Starts over, for a texture so wide of so many bytes a texel.</summary>
		public void Begin(int width, int bytesATexel)
		{
			Pieces.Clear();
			Width = width;
			bytes = bytesATexel;
			row = column = Height = 0;
		}

		/// <summary>Room for a piece, from its first texel on: its rows are the whole width apart. Good until the next is asked for. The pieces of one patch are equally high.</summary>
		public Span<byte> Piece(int toX, int toY, int width, int height)
		{
			if (column + width > Width)
			{
				column = 0;
				row = Height;
			}
			Height = row + height;
			if (Texels.Length < Width * Height * bytes)
			{
				byte[] more = new byte[Width * Up(Height) * bytes];
				Array.Copy(Texels, more, Texels.Length);
				Texels = more;
			}
			Pieces.Add(new Part(toX, toY, column, row, width, height));
			int first = (row * Width + column) * bytes;
			column += width;
			return Texels.AsSpan(first);
		}

		/// <summary>The next power of two, from 16 up.</summary>
		private static int Up(int v)
		{
			int up = 16;
			while (up < v)
			{
				up *= 2;
			}
			return up;
		}

#if !UNITY_SERVER || UNITY_EDITOR
		private Texture2D held;

		/// <summary>Whether this machine can lay one texture over a part of another.</summary>
		public static bool Works => (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) != 0;

		/// <summary>Lays the pieces over a texture of the same format. Once a frame at most: the small texture is used again.</summary>
		public void Onto(Texture2D texture)
		{
			if (Pieces.Count == 0)
			{
				return;
			}
			int rows = Texels.Length / (Width * bytes);
			if (held == null || held.height != rows || held.width != Width || held.format != texture.format)
			{
				Drop();
				held = new Texture2D(Width, rows, texture.format, false, true) { name = "Dungeon Patch", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
			}
			held.SetPixelData(Texels, 0);
			held.Apply(false, false);
			foreach (Part part in Pieces)
			{
				Graphics.CopyTexture(held, 0, 0, part.X, part.Y, part.Width, part.Height, texture, 0, 0, part.ToX, part.ToY);
			}
		}

		public void Drop()
		{
			if (held == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(held);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(held);
			}
			held = null;
		}
#endif
	}
}
