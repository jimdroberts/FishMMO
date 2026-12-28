using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Shared.Structures;
using UnityEngine;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Paints the pictures the built-in kit's materials use: matte, brushed and a little uneven, with the light already worn
	/// into the edges. Pure arithmetic, every picture repeats without a seam, and the same call always paints the same one.
	/// </summary>
	public static class SurfacePainter
	{
		/// <summary>A surface's colour (alpha is cover) and the height its normals come from.</summary>
		public sealed class Picture
		{
			public int Width, Height;
			public Color32[] Colour;
			public float[] Relief;

			/// <summary>How deep the relief is, in picture widths: what the normals are scaled by.</summary>
			public float Depth;
		}

		private struct Dab
		{
			public Vector3 Colour;
			public float Height;
			public float Alpha;
		}

		private delegate Dab Brush(float u, float v);

		private static readonly Dictionary<Surface, Picture> painted = new Dictionary<Surface, Picture>();

		public static Picture Paint(Surface surface)
		{
			lock (painted)
			{
				if (painted.TryGetValue(surface, out Picture done)) return done;
				Picture picture = Make(surface);
				painted[surface] = picture;
				return picture;
			}
		}

		private static Picture Make(Surface surface)
		{
			switch (surface)
			{
				case Surface.Plaster: return Cover(512, 0.006f, Plaster);
				case Surface.Timber: return Cover(512, 0.008f, (u, v) => Wood(u, v, 11, new Vector3(0.34f, 0.245f, 0.17f), 0.26f));
				case Surface.Furniture: return Cover(512, 0.006f, (u, v) => Wood(u, v, 23, new Vector3(0.60f, 0.41f, 0.25f), 0.20f));
				case Surface.Planks: return Cover(512, 0.012f, (u, v) => Boards(u, v, 31, 8, new Vector3(0.53f, 0.38f, 0.25f), 0.16f));
				case Surface.Board: return Cover(512, 0.014f, (u, v) => Boards(u, v, 47, 8, new Vector3(0.62f, 0.50f, 0.37f), 0.13f));
				case Surface.Log: return Cover(512, 0.012f, (u, v) => Wood(u, v, 59, new Vector3(0.53f, 0.36f, 0.22f), 0.34f));
				case Surface.Paint: return Cover(256, 0.006f, PaintedWood);
				case Surface.Stone: return Cover(512, 0.03f, (u, v) => Masonry(u, v, 71, stoneRows, 0.015f, stoneTones, new Vector3(0.49f, 0.46f, 0.41f)));
				case Surface.Flagstone: return Cover(512, 0.016f, (u, v) => Masonry(u, v, 83, flagRows, 0.014f, flagTones, new Vector3(0.36f, 0.34f, 0.31f)));
				case Surface.Brick: return Cover(512, 0.016f, (u, v) => Masonry(u, v, 97, brickRows, 0.008f, brickTones, new Vector3(0.70f, 0.64f, 0.56f)));
				case Surface.StoneTrim: return Cover(512, 0.01f, Dressed);
				case Surface.Shingle: return Cover(512, 0.03f, Shingles);
				case Surface.Thatch: return Cover(512, 0.025f, Straw);
				case Surface.Glass: return Cover(256, 0.012f, Lattice);
				case Surface.Marble: return Cover(512, 0.004f, Marble);
				case Surface.Sandstone: return Cover(512, 0.018f, Sandstone);
				case Surface.Slate: return Cover(512, 0.02f, SlateTiles);
				case Surface.Ice: return Cover(512, 0.012f, IceBlocks);
				case Surface.Adobe: return Cover(512, 0.012f, Adobe);
				case Surface.Bamboo: return Cover(512, 0.03f, Canes);
				case Surface.Reed: return Cover(512, 0.022f, Reeds);
				case Surface.Bone: return Cover(256, 0.01f, Bone);
				case Surface.Metal: return Cover(256, 0.008f, (u, v) => Forged(u, v, 811, new Vector3(0.235f, 0.235f, 0.25f), new Vector3(0.36f, 0.22f, 0.14f), 0.30f));
				case Surface.Gilded: return Cover(256, 0.005f, (u, v) => Forged(u, v, 823, new Vector3(0.83f, 0.64f, 0.27f), new Vector3(0.52f, 0.36f, 0.15f), 0.5f));
				case Surface.Copper: return Cover(512, 0.01f, CopperSheets);
				case Surface.Cloth:
				case Surface.ClothTrim: return Cover(256, 0.006f, Woven);
				case Surface.Rope: return Cover(256, 0.04f, Laid);
				case Surface.Moss: return Cover(256, 0.03f, Mossy);
				case Surface.Crystal: return Cover(256, 0.012f, Facets);
				case Surface.Coral: return Cover(256, 0.03f, Polyps);
				case Surface.Obsidian: return Cover(256, 0.014f, VolcanicGlass);
				case Surface.Basalt: return Cover(512, 0.03f, (u, v) => Masonry(u, v, 877, stoneRows, 0.012f, basaltTones, new Vector3(0.13f, 0.12f, 0.12f)));
				case Surface.RoofTile: return Cover(512, 0.05f, RoundTiles);
				case Surface.Snow: return Cover(256, 0.045f, Snowy);
				case Surface.Earth: return Cover(512, 0.02f, Trodden);
				case Surface.Rock: return Cover(512, 0.04f, Rocky);
				case Surface.Glow: return Cover(256, 0.004f, Shining);
				case Surface.StainedGlass: return Cover(256, 0.012f, Stained);
				case Surface.Palm: return Cover(512, 0.03f, Fronds);
				case Surface.Tarred: return Cover(512, 0.012f, (u, v) => Boards(u, v, 907, 8, new Vector3(0.20f, 0.165f, 0.14f), 0.30f));
				case Surface.Wattle: return Cover(512, 0.03f, Wattle);
				case Surface.Hide: return Cover(512, 0.012f, Hides);
				case Surface.Canvas: return Cover(512, 0.010f, Sailcloth);
				case Surface.Carved: return Cover(512, 0.005f, Carved);
				case Surface.ClearIce: return Cover(512, 0.006f, ClearIce);
				case Surface.Hay: return Cover(512, 0.025f, Hay);
				case Surface.Leaves: return Cover(512, 0.04f, Leafy);
				case Surface.PropsCold: return Swatches(true);
				case Surface.Far: return Far();
				default: return Swatches(false);
			}
		}

		private static Picture Cover(int size, float depth, Brush brush)
		{
			var picture = new Picture { Width = size, Height = size, Colour = new Color32[size * size], Relief = new float[size * size], Depth = depth };
			Parallel.For(0, size, y =>
			{
				for (int x = 0; x < size; x++)
				{
					// Four dabs a pixel: seams and straws are finer than one.
					Vector3 colour = Vector3.zero;
					float height = 0f, alpha = 0f;
					for (int k = 0; k < 4; k++)
					{
						Dab dab = brush((x + 0.25f + 0.5f * (k & 1)) / size, (y + 0.25f + 0.5f * (k >> 1)) / size);
						colour += dab.Colour;
						height += dab.Height;
						alpha += dab.Alpha;
					}
					colour *= 0.25f;
					picture.Colour[y * size + x] = new Color32(Byte(colour.x), Byte(colour.y), Byte(colour.z), Byte(alpha * 0.25f));
					picture.Relief[y * size + x] = height * 0.25f;
				}
			});
			return picture;
		}

		private static byte Byte(float value) => (byte)(Clamp(value) * 255f + 0.5f);

		// ── Noise that repeats ──

		private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
		private static float Step(float a, float b, float v)
		{
			float t = Clamp((v - a) / (b - a));
			return t * t * (3f - 2f * t);
		}

		private static float Hash(int x, int y, int seed)
		{
			return (StructureRandom.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791)) >> 8) / 16777216f;
		}

		private static int Wrap(int v, int n) => ((v % n) + n) % n;

		/// <summary>Smooth noise, 0 to 1, repeating after <paramref name="nx"/> by <paramref name="ny"/> cells.</summary>
		private static float Noise(float u, float v, int nx, int ny, int seed)
		{
			float x = u * nx, y = v * ny;
			int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
			float fx = x - ix, fy = y - iy;
			fx = fx * fx * (3f - 2f * fx);
			fy = fy * fy * (3f - 2f * fy);
			float a = Hash(Wrap(ix, nx), Wrap(iy, ny), seed), b = Hash(Wrap(ix + 1, nx), Wrap(iy, ny), seed);
			float c = Hash(Wrap(ix, nx), Wrap(iy + 1, ny), seed), d = Hash(Wrap(ix + 1, nx), Wrap(iy + 1, ny), seed);
			return (a + (b - a) * fx) * (1f - fy) + (c + (d - c) * fx) * fy;
		}

		private static float Layers(float u, float v, int nx, int ny, int seed, int octaves)
		{
			float sum = 0f, scale = 0.5f, total = 0f;
			for (int i = 0; i < octaves; i++)
			{
				sum += Noise(u, v, nx, ny, seed + i * 17) * scale;
				total += scale;
				scale *= 0.5f;
				nx *= 2;
				ny *= 2;
			}
			return sum / total;
		}

		private static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * Clamp(t);

		/// <summary>Lighter towards a warm white, darker towards a cool brown: how a painter shades, not how a dimmer does.</summary>
		private static Vector3 Shade(Vector3 c, float amount)
		{
			return amount >= 0f
				? Mix(c, new Vector3(1f, 0.95f, 0.84f), amount)
				: Mix(c, new Vector3(c.x * 0.22f, c.y * 0.20f, c.z * 0.24f), -amount);
		}

		// ── The brushes ──

		private static Dab Plaster(float u, float v)
		{
			float blotch = Layers(u, v, 3, 3, 5, 3);
			float strokes = Noise(u + 0.02f * blotch, v, 12, 60, 6) * 0.6f + Noise(u, v, 40, 14, 7) * 0.4f;
			float fine = Noise(u, v, 128, 128, 8);
			var colour = new Vector3(0.88f, 0.81f, 0.68f);
			colour = Shade(colour, (blotch - 0.5f) * 0.42f + (strokes - 0.5f) * 0.12f);
			colour = Mix(colour, new Vector3(0.78f, 0.66f, 0.47f), Step(0.58f, 0.85f, blotch) * 0.35f);
			return new Dab { Colour = colour, Height = strokes * 0.5f + blotch * 0.8f + fine * 0.15f, Alpha = 1f };
		}

		/// <summary>One beam's worth of grain along u.</summary>
		private static Dab Wood(float u, float v, int seed, Vector3 tone, float contrast)
		{
			float sway = (Noise(u, v, 4, 6, seed) - 0.5f) * 0.05f;
			float broad = Noise(u, v + sway, 3, 24, seed + 1);
			float grain = Noise(u, v + sway, 6, 90, seed + 2);
			float fine = Noise(u, v + sway, 12, 220, seed + 3);
			float crack = Step(0.80f, 0.95f, Noise(u, v + sway, 5, 64, seed + 4));
			float value = (broad - 0.5f) * 0.9f + (grain - 0.5f) * 0.8f + (fine - 0.5f) * 0.4f;
			Vector3 colour = Shade(tone, value * contrast);
			colour = Mix(colour, Shade(tone, -0.72f), crack * 0.75f);
			// A worn, dusty patch here and there keeps long beams from looking dipped.
			colour = Mix(colour, Shade(tone, 0.28f), Step(0.55f, 0.9f, Noise(u, v, 5, 5, seed + 5)) * 0.35f);
			return new Dab { Colour = colour, Height = grain * 0.6f + broad * 0.6f - crack * 0.9f, Alpha = 1f };
		}

		private static Dab Boards(float u, float v, int seed, int rows, Vector3 tone, float contrast)
		{
			float y = v * rows;
			int row = (int)Math.Floor(y);
			float fy = y - row;
			int r = Wrap(row, rows);
			// Each row of boards ends somewhere else.
			float joint = Hash(r, 3, seed);
			float x = u - joint;
			x -= (float)Math.Floor(x);
			int board = x < 0.55f ? 0 : 1;
			float along = board == 0 ? x : x - 0.55f, length = board == 0 ? 0.55f : 0.45f;
			float edge = Math.Min(Math.Min(fy, 1f - fy) / rows, Math.Min(along, length - along));
			float shift = Hash(r * 2 + board, 9, seed);
			Dab wood = Wood(u, v + shift, seed + 100, Shade(tone, (Hash(r * 2 + board, 5, seed) - 0.5f) * 0.34f), contrast);
			float gap = 1f - Step(0.0018f, 0.0052f, edge);
			float rim = Step(0.004f, 0.007f, edge) * (1f - Step(0.007f, 0.016f, edge));
			wood.Colour = Mix(wood.Colour, Shade(tone, -0.88f), gap * 0.92f);
			wood.Colour = Shade(wood.Colour, rim * 0.13f);
			// A nail at each end of each board.
			float nx = Math.Min(along, length - along) - 0.018f;
			foreach (float ny in nails)
			{
				float dy = (fy - ny) / rows;
				float d = (float)Math.Sqrt(nx * nx + dy * dy);
				wood.Colour = Mix(wood.Colour, new Vector3(0.14f, 0.12f, 0.11f), 1f - Step(0.003f, 0.0055f, d));
			}
			wood.Height = wood.Height * 0.25f + Step(0f, 0.012f, edge);
			return wood;
		}

		private static readonly float[] nails = { 0.24f, 0.76f };

		private static Dab PaintedWood(float u, float v)
		{
			float grain = Noise(u, v, 5, 80, 201), broad = Layers(u, v, 4, 8, 202, 3);
			float chip = Step(0.79f, 0.84f, Layers(u, v, 14, 30, 204, 3));
			Vector3 colour = Shade(new Vector3(0.86f, 0.86f, 0.86f), (broad - 0.5f) * 0.3f + (grain - 0.5f) * 0.16f);
			colour = Mix(colour, new Vector3(0.66f, 0.60f, 0.54f), chip * 0.7f);
			return new Dab { Colour = colour, Height = grain * 0.5f + broad * 0.4f - chip * 0.6f, Alpha = 1f };
		}

		private static readonly float[] stoneRows = { 0.125f, 0.105f, 0.14f, 0.11f, 0.135f, 0.12f, 0.15f, 0.115f };
		private static readonly float[] flagRows = { 0.22f, 0.27f, 0.24f, 0.27f };
		private static readonly float[] brickRows = MakeRows(20);
		private static readonly Vector3[] stoneTones =
		{
			new Vector3(0.60f, 0.57f, 0.51f), new Vector3(0.53f, 0.52f, 0.50f), new Vector3(0.66f, 0.60f, 0.49f),
			new Vector3(0.50f, 0.50f, 0.51f), new Vector3(0.57f, 0.53f, 0.46f), new Vector3(0.63f, 0.60f, 0.55f),
		};
		private static readonly Vector3[] flagTones =
		{
			new Vector3(0.55f, 0.52f, 0.47f), new Vector3(0.50f, 0.49f, 0.47f), new Vector3(0.59f, 0.54f, 0.46f), new Vector3(0.52f, 0.50f, 0.46f),
		};
		private static readonly Vector3[] brickTones =
		{
			new Vector3(0.62f, 0.33f, 0.24f), new Vector3(0.56f, 0.28f, 0.21f), new Vector3(0.67f, 0.39f, 0.28f), new Vector3(0.50f, 0.27f, 0.22f), new Vector3(0.60f, 0.36f, 0.27f),
		};

		private static float[] MakeRows(int count)
		{
			var rows = new float[count];
			for (int i = 0; i < count; i++) rows[i] = 1f / count;
			return rows;
		}

		/// <summary>Laid stones or bricks: rows of uneven lengths, corners rounded, each its own tone.</summary>
		private static Dab Masonry(float u, float v, int seed, float[] rows, float joint, Vector3[] tones, Vector3 mortar)
		{
			// Hands lay it, not a ruler.
			float ragged = joint > 0.02f ? 0.012f : 0.003f;
			u += (Noise(u, v, 9, 9, seed + 31) - 0.5f) * ragged;
			v += (Noise(u, v, 9, 9, seed + 32) - 0.5f) * ragged;
			v -= (float)Math.Floor(v);
			int row = 0;
			float bottom = 0f;
			while (row < rows.Length - 1 && v >= bottom + rows[row])
			{
				bottom += rows[row];
				row++;
			}
			float tall = rows[row], y = v - bottom;
			bool bricks = rows.Length > 12;
			int count = bricks ? 8 : Math.Max(3, (int)Math.Round(0.62f / tall) - 1 + (int)(Hash(row, 1, seed) * 2.2f));
			float offset = bricks ? (row & 1) * 0.0625f : Hash(row, 2, seed);
			float x = u - offset;
			x -= (float)Math.Floor(x);
			int stone = 0;
			float left = 0f, wide = 0f, sum = 0f;
			for (int i = 0; i < count; i++) sum += bricks ? 1f : 0.55f + Hash(row * 31 + i, 4, seed);
			for (int i = 0; i < count; i++)
			{
				wide = (bricks ? 1f : 0.55f + Hash(row * 31 + i, 4, seed)) / sum;
				if (x < left + wide || i == count - 1)
				{
					stone = i;
					break;
				}
				left += wide;
			}
			float dx = Math.Min(x - left, left + wide - x), dy = Math.Min(y, tall - y);
			// The distance to a rounded corner.
			float round = bricks ? 0.006f : 0.022f, half = joint * 0.5f;
			float ex = Math.Max(0f, round + half - dx), ey = Math.Max(0f, round + half - dy);
			float inside = round - (float)Math.Sqrt(ex * ex + ey * ey);
			if (ex <= 0f || ey <= 0f) inside = Math.Min(dx, dy) - half;
			int id = row * 31 + stone;
			Vector3 tone = tones[(int)(Hash(id, 6, seed) * tones.Length) % tones.Length];
			float grit = Layers(u, v, 24, 24, seed + 40, 3), face = Noise(u, v, 10, 10, seed + 41);
			float up = Clamp(y / tall);
			Vector3 colour = Shade(tone, (Hash(id, 7, seed) - 0.5f) * 0.20f + (grit - 0.5f) * 0.26f + (face - 0.5f) * 0.18f + (up - 0.5f) * 0.12f);
			float body = Step(0f, bricks ? 0.006f : 0.010f, inside);
			float rim = Step(0.002f, 0.010f, inside) * (1f - Step(0.012f, 0.028f, inside));
			colour = Shade(colour, rim * (up > 0.5f ? 0.16f : -0.14f));
			Vector3 seam = Shade(mortar, (grit - 0.5f) * 0.3f - 0.22f);
			return new Dab { Colour = Mix(seam, colour, body), Height = Step(0f, bricks ? 0.010f : 0.028f, inside) * (0.8f + 0.2f * Hash(id, 8, seed)) + grit * 0.18f, Alpha = 1f };
		}

		private static Dab Dressed(float u, float v)
		{
			float broad = Layers(u, v, 5, 5, 301, 3), grit = Layers(u, v, 40, 40, 302, 2), chisel = Noise(u + v * 0.5f, v, 60, 12, 303);
			float pit = Step(0.80f, 0.92f, Noise(u, v, 48, 48, 304));
			Vector3 colour = Shade(new Vector3(0.66f, 0.62f, 0.55f), (broad - 0.5f) * 0.4f + (grit - 0.5f) * 0.2f + (chisel - 0.5f) * 0.08f);
			colour = Mix(colour, new Vector3(0.40f, 0.37f, 0.33f), pit * 0.4f);
			return new Dab { Colour = colour, Height = broad * 0.8f + grit * 0.4f - pit * 0.6f, Alpha = 1f };
		}

		/// <summary>Eight courses to the picture, the lower end of each towards v = 0.</summary>
		private static Dab Shingles(float u, float v)
		{
			const int rows = 8, columns = 9;
			float y = v * rows;
			int row = (int)Math.Floor(y);
			// A shingle hangs over the one below by an amount of its own.
			Dab best = default;
			for (int pass = 0; pass < 2; pass++)
			{
				int r = row + 1 - pass;
				float x = u * columns + (Wrap(r, 2) * 0.5f) + Hash(Wrap(r, rows), 11, 401) * 0.3f;
				int column = (int)Math.Floor(x);
				float fx = x - column;
				int id = Wrap(r, rows) * 37 + Wrap(column, columns);
				float hang = 0.05f + Hash(id, 12, 401) * 0.17f;
				float low = y - (r - hang);
				if (low < 0f && pass == 0) continue;
				float side = Math.Min(fx, 1f - fx);
				// Rounded lower corners.
				float corner = Math.Max(0f, 0.16f - low) / 0.16f;
				if (pass == 0 && side < 0.10f * corner * corner) continue;
				float gap = 1f - Step(0.012f, 0.05f, side);
				Vector3 tone = shingleTones[(int)(Hash(id, 13, 401) * shingleTones.Length) % shingleTones.Length];
				float grain = Noise(u, v, 90, 6, 402), blotch = Layers(u, v, 6, 6, 403, 3);
				float t = Clamp(low);
				Vector3 colour = Shade(tone, (grain - 0.5f) * 0.24f + (blotch - 0.5f) * 0.34f + (Hash(id, 14, 401) - 0.5f) * 0.2f + 0.10f * (1f - Step(0f, 0.18f, low)) * Step(0f, 0.05f, low) - 0.50f * Step(0.62f, 1.08f, t));
				colour = Mix(colour, new Vector3(0.12f, 0.10f, 0.10f), Math.Max(gap * 0.8f, (1f - Step(0f, 0.045f, low)) * 0.55f));
				best = new Dab { Colour = colour, Height = 1f - 0.8f * t - gap * 0.6f, Alpha = 1f };
				break;
			}
			return best;
		}

		private static readonly Vector3[] shingleTones =
		{
			new Vector3(0.45f, 0.31f, 0.25f), new Vector3(0.51f, 0.35f, 0.27f), new Vector3(0.40f, 0.29f, 0.25f), new Vector3(0.47f, 0.36f, 0.30f), new Vector3(0.54f, 0.38f, 0.28f),
		};

		/// <summary>Straw running along v.</summary>
		private static Dab Straw(float u, float v)
		{
			float sway = (Noise(u, v, 7, 5, 501) - 0.5f) * 0.05f;
			float straws = Noise(u + sway, v, 150, 9, 502), bundles = Noise(u + sway, v, 34, 4, 503), broad = Layers(u, v, 4, 4, 504, 2);
			float ends = Noise(u + sway, v, 80, 16, 505);
			// Four layers of bundles, ragged where each ends.
			float y = v * 4f + (Noise(u, v, 24, 4, 506) - 0.5f) * 0.34f;
			float layer = y - (float)Math.Floor(y);
			float shade = -0.42f * Step(0.72f, 1f, layer) + 0.10f * (1f - Step(0f, 0.25f, layer));
			Vector3 colour = Mix(new Vector3(0.70f, 0.56f, 0.33f), new Vector3(0.54f, 0.43f, 0.27f), broad);
			colour = Shade(colour, (straws - 0.5f) * 0.62f + (bundles - 0.5f) * 0.32f + shade);
			colour = Mix(colour, new Vector3(0.88f, 0.76f, 0.50f), Step(0.8f, 0.95f, ends) * 0.4f);
			return new Dab { Colour = colour, Height = straws * 0.5f + bundles * 0.5f + (1f - layer) * 0.7f, Alpha = 1f };
		}

		/// <summary>Leaded panes: diamonds of old glass, which let the light through, and dark lead, which does not.</summary>
		private static Dab Lattice(float u, float v)
		{
			const float across = 8f, tall = 6f;
			float a = u * across + v * tall, b = u * across - v * tall;
			// Whole numbers of diamonds each way keep it seamless.
			float da = Math.Abs(a - (float)Math.Round(a)), db = Math.Abs(b - (float)Math.Round(b));
			float lead = 1f - Step(0.045f, 0.085f, Math.Min(da, db));
			int pa = (int)Math.Floor(a), pb = (int)Math.Floor(b);
			float tone = Hash(Wrap(pa, 21), Wrap(pb, 21), 601);
			Vector3 pane = Mix(new Vector3(0.52f, 0.64f, 0.66f), new Vector3(0.74f, 0.78f, 0.66f), tone);
			pane = Shade(pane, (Noise(u, v, 6, 6, 602) - 0.5f) * 0.3f);
			return new Dab { Colour = Mix(pane, new Vector3(0.12f, 0.12f, 0.13f), lead), Height = lead, Alpha = 0.42f + 0.16f * tone + (1f - 0.42f - 0.16f * tone) * lead };
		}

		// ── Stone, clay, ice ──

		private static readonly Vector3[] basaltTones =
		{
			new Vector3(0.24f, 0.235f, 0.245f), new Vector3(0.28f, 0.265f, 0.265f), new Vector3(0.21f, 0.21f, 0.225f), new Vector3(0.31f, 0.285f, 0.275f), new Vector3(0.25f, 0.23f, 0.235f),
		};
		private static readonly Vector3[] sandTones =
		{
			new Vector3(0.78f, 0.63f, 0.43f), new Vector3(0.73f, 0.57f, 0.38f), new Vector3(0.82f, 0.68f, 0.48f), new Vector3(0.76f, 0.58f, 0.40f), new Vector3(0.70f, 0.56f, 0.40f),
		};
		private static readonly Vector3[] iceTones =
		{
			new Vector3(0.62f, 0.79f, 0.88f), new Vector3(0.70f, 0.85f, 0.92f), new Vector3(0.56f, 0.74f, 0.85f), new Vector3(0.66f, 0.82f, 0.90f),
		};
		private static readonly float[] ashlarRows = { 0.16f, 0.18f, 0.15f, 0.17f, 0.18f, 0.16f };

		/// <summary>Thin wandering lines, 0 to 1: where two layers of noise cross their middle.</summary>
		private static float Veins(float u, float v, int cells, int seed, float width)
		{
			float bend = Layers(u, v, cells, cells, seed, 4);
			return 1f - Step(0f, width, Math.Abs(bend - 0.5f));
		}

		private static Dab Marble(float u, float v)
		{
			float cloud = Layers(u, v, 3, 3, 751, 4), grit = Noise(u, v, 90, 90, 752);
			float vein = Veins(u, v, 3, 753, 0.018f) * (0.35f + 0.65f * Noise(u, v, 5, 5, 754)), fine = Veins(u, v, 6, 755, 0.012f) * 0.4f;
			Vector3 colour = Shade(new Vector3(0.86f, 0.85f, 0.82f), (cloud - 0.5f) * 0.34f + (grit - 0.5f) * 0.05f);
			colour = Mix(colour, new Vector3(0.52f, 0.52f, 0.54f), Math.Max(vein * 0.62f, fine * 0.5f));
			colour = Mix(colour, new Vector3(0.80f, 0.72f, 0.56f), Step(0.62f, 0.82f, Noise(u, v, 4, 4, 756)) * 0.22f);
			return new Dab { Colour = colour, Height = cloud * 0.5f - vein * 0.3f + grit * 0.1f, Alpha = 1f };
		}

		/// <summary>Freestone a mason would pick for a statue: close grain, a few veins, small pits where weather got in.</summary>
		private static Dab Carved(float u, float v)
		{
			float broad = Layers(u, v, 3, 3, 1001, 4), grit = Noise(u, v, 120, 120, 1002), fine = Layers(u, v, 30, 30, 1003, 2);
			float vein = Veins(u, v, 3, 1004, 0.010f) * (0.3f + 0.7f * Noise(u, v, 5, 5, 1005)), pit = Step(0.90f, 0.97f, Noise(u, v, 56, 56, 1006));
			Vector3 colour = Shade(new Vector3(0.70f, 0.67f, 0.60f), (broad - 0.5f) * 0.26f + (fine - 0.5f) * 0.10f + (grit - 0.5f) * 0.06f);
			colour = Mix(colour, new Vector3(0.56f, 0.53f, 0.47f), vein * 0.30f);
			colour = Mix(colour, new Vector3(0.48f, 0.45f, 0.40f), pit * 0.30f);
			return new Dab { Colour = colour, Height = broad * 0.6f + fine * 0.25f - pit * 0.45f - vein * 0.1f, Alpha = 1f };
		}

		private static Dab ClearIce(float u, float v)
		{
			float deep = Layers(u, v, 3, 3, 1011, 4), frost = Layers(u, v, 7, 7, 1012, 3), bubbles = Step(0.86f, 0.95f, Noise(u, v, 70, 70, 1013));
			float crack = Veins(u, v, 3, 1014, 0.007f) * Step(0.42f, 0.60f, Noise(u, v, 4, 4, 1015)), hair = Veins(u, v, 6, 1016, 0.006f) * Step(0.55f, 0.70f, Noise(u, v, 5, 5, 1017));
			Vector3 colour = Mix(new Vector3(0.40f, 0.64f, 0.78f), new Vector3(0.66f, 0.83f, 0.91f), Step(0.25f, 0.75f, deep));
			colour = Mix(colour, new Vector3(0.86f, 0.93f, 0.97f), Step(0.56f, 0.80f, frost) * 0.45f + bubbles * 0.25f);
			colour = Mix(colour, new Vector3(0.95f, 0.98f, 1f), Math.Max(crack * 0.85f, hair * 0.5f));
			return new Dab { Colour = colour, Height = deep * 0.5f + frost * 0.3f - crack * 0.3f, Alpha = 1f };
		}

		private static Dab Sandstone(float u, float v)
		{
			Dab dab = Masonry(u, v, 761, ashlarRows, 0.007f, sandTones, new Vector3(0.56f, 0.44f, 0.30f));
			// Beds of sand laid down one on another.
			float bed = Noise(u, v + (Noise(u, v, 3, 3, 762) - 0.5f) * 0.05f, 2, 60, 763);
			dab.Colour = Shade(dab.Colour, (bed - 0.5f) * 0.22f);
			dab.Height += bed * 0.12f;
			return dab;
		}

		/// <summary>Split slates in courses, the lower end of each towards v = 0.</summary>
		private static Dab SlateTiles(float u, float v)
		{
			const int rows = 9, columns = 8;
			float y = v * rows;
			int row = (int)Math.Floor(y);
			float fy = y - row, x = u * columns + Wrap(row, 2) * 0.5f + (Hash(Wrap(row, rows), 1, 771) - 0.5f) * 0.2f;
			int column = (int)Math.Floor(x), id = Wrap(row, rows) * 41 + Wrap(column, columns);
			float fx = x - column, side = Math.Min(fx, 1f - fx), low = fy - Hash(id, 2, 771) * 0.07f;
			float gap = Math.Max(1f - Step(0.01f, 0.04f, side), 1f - Step(0.0f, 0.05f, low));
			float flake = Layers(u, v, 14, 14, 772, 3), split = Noise(u, v, 40, 14, 773);
			Vector3 tone = Mix(new Vector3(0.30f, 0.33f, 0.39f), new Vector3(0.40f, 0.41f, 0.44f), Hash(id, 3, 771));
			tone = Mix(tone, new Vector3(0.36f, 0.31f, 0.36f), Hash(id, 4, 771) * 0.5f);
			Vector3 colour = Shade(tone, (flake - 0.5f) * 0.34f + (split - 0.5f) * 0.14f + (Hash(id, 5, 771) - 0.5f) * 0.2f - 0.22f * Step(0.65f, 1f, fy) + 0.12f * Step(0.05f, 0.09f, low) * (1f - Step(0.09f, 0.2f, low)));
			colour = Mix(colour, new Vector3(0.09f, 0.09f, 0.11f), gap * 0.8f);
			return new Dab { Colour = colour, Height = 1f - 0.6f * fy - gap * 0.7f + flake * 0.15f, Alpha = 1f };
		}

		private static Dab IceBlocks(float u, float v)
		{
			Dab dab = Masonry(u, v, 781, ashlarRows, 0.010f, iceTones, new Vector3(0.86f, 0.93f, 0.97f));
			float frost = Layers(u, v, 6, 6, 782, 4), crack = Veins(u, v, 5, 783, 0.010f);
			dab.Colour = Mix(dab.Colour, new Vector3(0.92f, 0.96f, 0.98f), Step(0.52f, 0.78f, frost) * 0.75f);
			dab.Colour = Mix(dab.Colour, new Vector3(0.95f, 0.98f, 1f), crack * 0.6f);
			dab.Colour = Mix(dab.Colour, new Vector3(0.34f, 0.58f, 0.74f), Step(0.60f, 0.85f, Noise(u, v, 5, 5, 784)) * 0.35f);
			dab.Height = dab.Height * 0.7f + frost * 0.3f;
			return dab;
		}

		private static Dab Adobe(float u, float v)
		{
			float broad = Layers(u, v, 3, 3, 791, 3), hand = Noise(u + 0.03f * broad, v, 9, 16, 792), grit = Noise(u, v, 110, 110, 793);
			float straw = Step(0.86f, 0.95f, Noise(u + 0.02f * hand, v, 60, 14, 794)), crack = Veins(u, v, 5, 795, 0.008f) * Step(0.5f, 0.7f, Noise(u, v, 3, 3, 796));
			Vector3 colour = Shade(new Vector3(0.76f, 0.57f, 0.39f), (broad - 0.5f) * 0.36f + (hand - 0.5f) * 0.22f + (grit - 0.5f) * 0.12f);
			colour = Mix(colour, new Vector3(0.86f, 0.73f, 0.48f), straw * 0.5f);
			colour = Mix(colour, new Vector3(0.40f, 0.28f, 0.19f), crack * 0.7f);
			return new Dab { Colour = colour, Height = broad * 0.8f + hand * 0.5f + grit * 0.1f - crack * 0.6f, Alpha = 1f };
		}

		private static Dab Rocky(float u, float v)
		{
			float bend = Layers(u, v, 3, 3, 801, 3), folds = Layers(u, v + bend * 0.25f, 4, 9, 802, 4), grit = Layers(u, v, 40, 40, 803, 2), crack = Veins(u, v + bend * 0.1f, 4, 804, 0.022f);
			Vector3 colour = Mix(new Vector3(0.42f, 0.40f, 0.37f), new Vector3(0.58f, 0.55f, 0.49f), folds);
			colour = Shade(colour, (grit - 0.5f) * 0.3f + (bend - 0.5f) * 0.3f);
			colour = Mix(colour, new Vector3(0.17f, 0.16f, 0.15f), crack * 0.65f);
			return new Dab { Colour = colour, Height = folds + bend * 0.6f + grit * 0.15f - crack * 0.6f, Alpha = 1f };
		}

		private static Dab Trodden(float u, float v)
		{
			float broad = Layers(u, v, 4, 4, 951, 4), grit = Noise(u, v, 120, 120, 952), stone = Step(0.80f, 0.88f, Noise(u, v, 34, 34, 953));
			Vector3 colour = Shade(new Vector3(0.44f, 0.34f, 0.24f), (broad - 0.5f) * 0.5f + (grit - 0.5f) * 0.24f);
			colour = Mix(colour, new Vector3(0.58f, 0.52f, 0.44f), stone * 0.55f);
			return new Dab { Colour = colour, Height = broad + stone * 0.35f + grit * 0.1f, Alpha = 1f };
		}

		private static Dab VolcanicGlass(float u, float v)
		{
			float swirl = Layers(u, v, 3, 3, 851, 3), shell = Noise(u + swirl * 0.4f, v + swirl * 0.3f, 7, 7, 852);
			float ring = shell * 9f - (float)Math.Floor(shell * 9f), edge = 1f - Step(0f, 0.12f, Math.Min(ring, 1f - ring));
			Vector3 colour = Shade(new Vector3(0.075f, 0.065f, 0.085f), (swirl - 0.4f) * 0.22f + edge * 0.10f);
			return new Dab { Colour = Mix(colour, new Vector3(0.30f, 0.26f, 0.36f), Step(0.72f, 0.9f, Noise(u, v, 9, 9, 853)) * 0.3f), Height = shell + edge * 0.2f, Alpha = 1f };
		}

		private static Dab Facets(float u, float v)
		{
			float a = Noise(u, v, 5, 7, 861), b = Noise(u + a * 0.2f, v, 9, 5, 862), edge = Veins(u, v, 4, 863, 0.03f);
			Vector3 colour = Mix(new Vector3(0.62f, 0.66f, 0.72f), new Vector3(0.98f, 0.98f, 1f), (float)Math.Floor(b * 5f) / 5f * 0.7f + a * 0.3f);
			return new Dab { Colour = Mix(colour, new Vector3(1f, 1f, 1f), edge * 0.7f), Height = (float)Math.Floor(b * 5f) / 5f + edge * 0.2f, Alpha = 1f };
		}

		private static Dab Polyps(float u, float v)
		{
			// The nearest of a scatter of cups.
			const int cells = 20;
			float x = u * cells, y = v * cells, near = 9f;
			int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y);
			for (int i = -1; i <= 1; i++)
			{
				for (int k = -1; k <= 1; k++)
				{
					int px = Wrap(cx + i, cells), py = Wrap(cy + k, cells);
					float dx = cx + i + 0.2f + 0.6f * Hash(px, py, 871) - x, dy = cy + k + 0.2f + 0.6f * Hash(px, py, 872) - y;
					near = Math.Min(near, (float)Math.Sqrt(dx * dx + dy * dy));
				}
			}
			float cup = Step(0.10f, 0.26f, near) * (1f - Step(0.34f, 0.62f, near)), hole = 1f - Step(0.06f, 0.20f, near), broad = Layers(u, v, 4, 4, 873, 3);
			Vector3 colour = Mix(new Vector3(0.80f, 0.36f, 0.32f), new Vector3(0.92f, 0.56f, 0.42f), broad);
			colour = Shade(colour, cup * 0.30f - hole * 0.45f - 0.18f * Step(0.5f, 0.8f, near));
			return new Dab { Colour = colour, Height = cup - hole * 0.6f + broad * 0.4f, Alpha = 1f };
		}

		private static Dab Bone(float u, float v)
		{
			float grain = Noise(u, v, 6, 70, 881), broad = Layers(u, v, 4, 6, 882, 3), pit = Step(0.80f, 0.92f, Noise(u, v, 40, 26, 883)), crack = Veins(u, v, 3, 884, 0.010f);
			Vector3 colour = Shade(new Vector3(0.82f, 0.76f, 0.62f), (broad - 0.5f) * 0.4f + (grain - 0.5f) * 0.16f);
			colour = Mix(colour, new Vector3(0.44f, 0.35f, 0.24f), Math.Max(pit * 0.45f, crack * 0.6f));
			return new Dab { Colour = colour, Height = broad * 0.6f + grain * 0.3f - pit * 0.5f - crack * 0.5f, Alpha = 1f };
		}

		private static Dab Snowy(float u, float v)
		{
			// Not white: the noon sun and the sky together would burn it out to one flat patch, and the drifts would be gone.
			float broad = Layers(u, v, 3, 3, 891, 3), drift = Layers(u, v, 8, 8, 893, 2), grain = Noise(u, v, 100, 100, 892);
			Vector3 colour = Mix(new Vector3(0.66f, 0.74f, 0.84f), new Vector3(0.83f, 0.85f, 0.88f), broad * 0.55f + drift * 0.3f + 0.15f);
			return new Dab { Colour = Shade(colour, (grain - 0.5f) * 0.07f), Height = broad * 0.7f + drift * 0.3f + grain * 0.05f, Alpha = 1f };
		}

		private static Dab Mossy(float u, float v)
		{
			float broad = Layers(u, v, 5, 5, 901, 3), tuft = Noise(u, v, 60, 60, 902), fine = Noise(u, v, 120, 120, 903);
			Vector3 colour = Mix(new Vector3(0.21f, 0.28f, 0.11f), new Vector3(0.42f, 0.48f, 0.20f), broad * 0.6f + tuft * 0.4f);
			return new Dab { Colour = Shade(colour, (fine - 0.5f) * 0.4f), Height = broad * 0.7f + tuft * 0.4f + fine * 0.2f, Alpha = 1f };
		}

		// ── Plants, cloth, hide ──

		/// <summary>Canes along u, a dozen to the picture, with a knot every forearm.</summary>
		private static Dab Canes(float u, float v)
		{
			const int count = 22;
			float y = v * count;
			int cane = (int)Math.Floor(y);
			float fy = y - cane, round = (float)Math.Sqrt(Math.Max(0f, 1f - (fy * 2f - 1f) * (fy * 2f - 1f)));
			int id = Wrap(cane, count);
			float x = u * 4f + Hash(id, 1, 911), knot = Math.Abs(x - (float)Math.Round(x)) / 4f, streak = Noise(u, v, 8, 160, 912), old = Noise(u, v, 4, count, 913);
			Vector3 tone = Mix(new Vector3(0.74f, 0.60f, 0.32f), new Vector3(0.56f, 0.52f, 0.26f), Hash(id, 2, 911));
			Vector3 colour = Shade(tone, (round - 0.72f) * 0.75f + (streak - 0.5f) * 0.2f + (old - 0.5f) * 0.3f);
			colour = Mix(colour, new Vector3(0.32f, 0.23f, 0.12f), (1f - Step(0.003f, 0.006f, knot)) * 0.75f);
			colour = Shade(colour, Step(0.004f, 0.007f, knot) * (1f - Step(0.008f, 0.016f, knot)) * 0.25f);
			return new Dab { Colour = colour, Height = round + (1f - Step(0.004f, 0.010f, knot)) * 0.25f, Alpha = 1f };
		}

		/// <summary>Reeds along v, tied across in bands.</summary>
		private static Dab Reeds(float u, float v)
		{
			float sway = (Noise(u, v, 5, 4, 921) - 0.5f) * 0.012f, x = (u + sway) * 64f;
			int reed = (int)Math.Floor(x);
			float fx = x - reed, round = (float)Math.Sqrt(Math.Max(0f, 1f - (fx * 2f - 1f) * (fx * 2f - 1f)));
			int id = Wrap(reed, 64);
			float broad = Layers(u, v, 4, 4, 922, 3), band = v * 4f - (float)Math.Floor(v * 4f), tie = Step(0.0f, 0.02f, band) * (1f - Step(0.07f, 0.09f, band));
			Vector3 tone = Mix(new Vector3(0.66f, 0.55f, 0.33f), new Vector3(0.50f, 0.44f, 0.27f), Hash(id, 1, 921));
			Vector3 colour = Shade(tone, (round - 0.7f) * 0.7f + (broad - 0.5f) * 0.36f + (Noise(u, v, 64, 10, 923) - 0.5f) * 0.2f);
			float twist = (u * 40f + v * 60f) - (float)Math.Floor(u * 40f + v * 60f);
			colour = Mix(colour, Shade(new Vector3(0.42f, 0.32f, 0.19f), (twist - 0.5f) * 0.6f), tie * 0.9f);
			return new Dab { Colour = colour, Height = round * 0.7f + tie * 0.7f, Alpha = 1f };
		}

		/// <summary>Palm leaves laid in layers, their tips towards v = 0.</summary>
		private static Dab Fronds(float u, float v)
		{
			float y = v * 4f + (Noise(u, v, 16, 4, 931) - 0.5f) * 0.4f, layer = y - (float)Math.Floor(y);
			int row = Wrap((int)Math.Floor(y), 4);
			float x = u * 9f + Hash(row, 1, 932) * 3f;
			int leaf = (int)Math.Floor(x);
			float fx = x - leaf - 0.5f, id = Hash(Wrap(leaf, 9) + row * 17, 2, 932);
			// Fingers run out from the rib at a slant.
			float finger = (layer * 7f - Math.Abs(fx) * 9f + v * 8f) * 1.6f;
			finger -= (float)Math.Floor(finger);
			float rib = 1f - Step(0.02f, 0.06f, Math.Abs(fx)), shade = Step(0f, 0.25f, layer) * 0.2f - 0.45f * Step(0.75f, 1f, layer);
			Vector3 tone = Mix(new Vector3(0.60f, 0.50f, 0.28f), new Vector3(0.44f, 0.42f, 0.20f), id);
			Vector3 colour = Shade(tone, (finger - 0.5f) * 0.5f + shade + (Noise(u, v, 30, 30, 933) - 0.5f) * 0.25f);
			return new Dab { Colour = Mix(colour, new Vector3(0.72f, 0.62f, 0.38f), rib * 0.6f), Height = finger * 0.5f + rib * 0.4f + (1f - layer) * 0.8f, Alpha = 1f };
		}

		/// <summary>Rods woven round stakes, with clay in the gaps.</summary>
		private static Dab Wattle(float u, float v)
		{
			const int rods = 26, stakes = 8;
			float y = v * rods;
			int rod = (int)Math.Floor(y);
			float fy = y - rod, round = (float)Math.Sqrt(Math.Max(0f, 1f - (fy * 2f - 1f) * (fy * 2f - 1f)));
			float wave = (float)Math.Sin((u * stakes + Wrap(rod, 2)) * Math.PI) * 0.5f + 0.5f, grain = Noise(u, v, 10, 200, 941);
			Vector3 tone = Mix(new Vector3(0.44f, 0.33f, 0.21f), new Vector3(0.56f, 0.43f, 0.28f), Hash(Wrap(rod, rods), 1, 942));
			Vector3 colour = Shade(tone, (round - 0.7f) * 0.8f + (wave - 0.6f) * 0.5f + (grain - 0.5f) * 0.25f);
			float daub = Step(0.58f, 0.66f, Layers(u, v, 4, 4, 943, 3));
			float mud = Noise(u, v, 30, 30, 944);
			colour = Mix(colour, Shade(new Vector3(0.60f, 0.48f, 0.34f), (mud - 0.5f) * 0.3f), daub);
			return new Dab { Colour = colour, Height = (round * 0.6f + wave * 0.6f) * (1f - daub) + daub * (1f + mud * 0.15f), Alpha = 1f };
		}

		/// <summary>Skins of several beasts sewn together.</summary>
		private static Dab Hides(float u, float v)
		{
			const int cells = 3;
			float x = u * cells + (Noise(u, v, 6, 6, 961) - 0.5f) * 0.35f, y = v * cells + (Noise(u, v, 6, 6, 962) - 0.5f) * 0.35f;
			int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y), id = Wrap(cx, cells) * 7 + Wrap(cy, cells);
			float fx = x - cx, fy = y - cy, edge = Math.Min(Math.Min(fx, 1f - fx), Math.Min(fy, 1f - fy));
			float broad = Layers(u, v, 5, 5, 963, 3), hair = Noise(u, v, 40, 120, 964), along = Math.Min(fx, 1f - fx) < Math.Min(fy, 1f - fy) ? fy : fx;
			float stitch = along * 14f - (float)Math.Floor(along * 14f), sewn = (1f - Step(0.022f, 0.034f, edge)) * Step(0.25f, 0.4f, stitch) * (1f - Step(0.6f, 0.75f, stitch));
			Vector3 tone = Mix(new Vector3(0.62f, 0.45f, 0.29f), new Vector3(0.46f, 0.32f, 0.21f), Hash(id, 1, 965));
			Vector3 colour = Shade(tone, (broad - 0.5f) * 0.5f + (hair - 0.5f) * 0.16f - 0.35f * (1f - Step(0f, 0.02f, edge)));
			colour = Mix(colour, new Vector3(0.80f, 0.70f, 0.52f), sewn * 0.8f);
			return new Dab { Colour = colour, Height = Step(0f, 0.05f, edge) * 0.6f + broad * 0.5f + sewn * 0.3f, Alpha = 1f };
		}

		/// <summary>Cloth without a dye: the palette lays one over it.</summary>
		private static Dab Woven(float u, float v)
		{
			float warp = (float)Math.Sin(u * 2.0 * Math.PI * 64.0) * 0.5f + 0.5f, weft = (float)Math.Sin(v * 2.0 * Math.PI * 64.0) * 0.5f + 0.5f, broad = Layers(u, v, 4, 4, 971, 3), slub = Noise(u, v, 12, 90, 972);
			Vector3 colour = Shade(new Vector3(0.90f, 0.89f, 0.86f), (broad - 0.5f) * 0.34f + (slub - 0.5f) * 0.16f + (warp + weft - 1f) * 0.10f);
			return new Dab { Colour = colour, Height = (warp + weft) * 0.4f + broad * 0.6f, Alpha = 1f };
		}

		/// <summary>Heavy undyed cloth in panels two thirds of a metre wide, their edges lapped and sewn twice.</summary>
		private static Dab Sailcloth(float u, float v)
		{
			const int panels = 3;
			float x = u * panels;
			int panel = (int)Math.Floor(x);
			float fx = x - panel, weave = Noise(u, v, 128, 128, 991), slub = Noise(u, v, 90, 10, 992), broad = Layers(u, v, 3, 3, 993, 3);
			// The lap covers the last centimetres of each panel; a line of stitches runs along both its edges.
			float lap = Step(0.930f, 0.940f, fx), stitch = v * 90f - (float)Math.Floor(v * 90f);
			float thread = Math.Max(1f - Step(0.003f, 0.008f, Math.Abs(fx - 0.945f)), 1f - Step(0.003f, 0.008f, Math.Abs(fx - 0.985f))) * Step(0.12f, 0.25f, stitch) * (1f - Step(0.7f, 0.85f, stitch));
			// Folded away wet more than once: soft creases, and tide marks where water dried.
			float crease = 1f - Step(0f, 0.022f, Math.Abs(Layers(u, v, 3, 5, 994, 2) - 0.5f));
			float damp = Layers(u, v, 4, 3, 995, 4), stain = Step(0.52f, 0.64f, damp), tide = stain * (1f - Step(0.64f, 0.70f, damp));
			Vector3 colour = Shade(new Vector3(0.80f, 0.74f, 0.61f), (Hash(Wrap(panel, panels), 3, 996) - 0.5f) * 0.12f + (broad - 0.5f) * 0.20f + (weave - 0.5f) * 0.10f + (slub - 0.5f) * 0.08f - crease * 0.07f + lap * 0.05f);
			colour = Mix(colour, new Vector3(0.62f, 0.54f, 0.40f), stain * 0.22f + tide * 0.24f);
			colour = Mix(colour, new Vector3(0.50f, 0.42f, 0.30f), Math.Min(1f, thread * 0.65f + (1f - Step(0f, 0.012f, Math.Abs(fx - 0.932f))) * 0.45f));
			return new Dab { Colour = colour, Height = lap * 0.45f + weave * 0.12f + slub * 0.08f + broad * 0.5f - crease * 0.16f - thread * 0.12f, Alpha = 1f };
		}

		/// <summary>
		/// The topmost of many small long things strewn at random: how far across it a point lies (−1 to 1), how far along
		/// (−1 to 1), its number and how high it lies. Nothing there gives a height below 0.
		/// </summary>
		private static void Strewn(float u, float v, int cells, int each, float half, float wide, int seed, out float across, out float along, out int id, out float high)
		{
			across = along = 0f;
			id = 0;
			high = -1f;
			float x = u * cells, y = v * cells;
			int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y), reach = (int)Math.Ceiling(half);
			for (int i = cx - reach; i <= cx + reach; i++)
			{
				for (int j = cy - reach; j <= cy + reach; j++)
				{
					int cell = Wrap(i, cells) * cells + Wrap(j, cells);
					for (int k = 0; k < each; k++)
					{
						float lies = Hash(cell, k * 5 + 1, seed);
						if (lies <= high) continue;
						float dx = x - i - Hash(cell, k * 5 + 2, seed), dy = y - j - Hash(cell, k * 5 + 3, seed);
						double turn = Hash(cell, k * 5 + 4, seed) * Math.PI * 2.0;
						float c = (float)Math.Cos(turn), s = (float)Math.Sin(turn), length = half * (0.6f + 0.4f * Hash(cell, k * 5 + 5, seed));
						float a = (dx * c + dy * s) / length, b = (dy * c - dx * s) / wide;
						if (Math.Abs(a) > 1f || Math.Abs(b) > 1f) continue;
						across = b;
						along = a;
						id = cell * each + k;
						high = lies;
					}
				}
			}
		}

		/// <summary>Dried grass: long stalks thrown over a mat of others too deep to tell apart.</summary>
		private static Dab Hay(float u, float v)
		{
			float mat = Layers(u, v, 26, 26, 1021, 3), broad = Layers(u, v, 3, 3, 1022, 3);
			Vector3 colour = Shade(new Vector3(0.50f, 0.46f, 0.24f), (mat - 0.5f) * 0.7f + (broad - 0.5f) * 0.2f - 0.12f);
			Strewn(u, v, 16, 4, 2.6f, 0.050f, 1023, out float across, out _, out int id, out float high);
			if (high >= 0f)
			{
				Vector3 stalk = Mix(new Vector3(0.74f, 0.67f, 0.38f), new Vector3(0.56f, 0.57f, 0.29f), Hash(id, 1, 1024));
				colour = Shade(stalk, (high - 0.6f) * 0.55f - across * across * 0.25f + (broad - 0.5f) * 0.25f);
			}
			return new Dab { Colour = colour, Height = high >= 0f ? 0.3f + high * 0.6f - across * across * 0.15f : mat * 0.3f, Alpha = 1f };
		}

		/// <summary>Leaves the length of a thumb, one over another, dark where one sees between them.</summary>
		private static Dab Leafy(float u, float v)
		{
			float broad = Layers(u, v, 4, 4, 1031, 3);
			Strewn(u, v, 20, 3, 0.95f, 0.46f, 1032, out float across, out float along, out int id, out float high);
			// Pointed at both ends: a leaf is narrower the farther from its middle.
			float edge = 1f - along * along - Math.Abs(across);
			if (high < 0f || edge < 0f) return new Dab { Colour = Shade(new Vector3(0.10f, 0.14f, 0.06f), (broad - 0.5f) * 0.5f), Height = 0f, Alpha = 1f };
			float rib = 1f - Step(0.03f, 0.10f, Math.Abs(across)), vein = 0.5f + 0.5f * (float)Math.Sin((along * 5f + Math.Abs(across) * 3f) * Math.PI * 2.0);
			Vector3 leaf = Mix(new Vector3(0.24f, 0.38f, 0.13f), new Vector3(0.42f, 0.52f, 0.20f), Hash(id, 1, 1033));
			leaf = Mix(leaf, new Vector3(0.58f, 0.52f, 0.22f), Step(0.90f, 0.98f, Hash(id, 2, 1033)) * 0.8f);
			leaf = Shade(leaf, (high - 0.62f) * 0.7f + (broad - 0.5f) * 0.3f + across * 0.10f + (vein - 0.5f) * 0.06f - (1f - Step(0f, 0.12f, edge)) * 0.18f);
			return new Dab { Colour = Mix(leaf, new Vector3(0.62f, 0.68f, 0.38f), rib * 0.35f), Height = 0.25f + high * 0.65f + (1f - Math.Abs(across)) * 0.10f, Alpha = 1f };
		}

		/// <summary>Three strands laid round each other, along u.</summary>
		private static Dab Laid(float u, float v)
		{
			float s = u * 16f + v * 8f;
			s -= (float)Math.Floor(s);
			float round = (float)Math.Sqrt(Math.Max(0f, 1f - (s * 2f - 1f) * (s * 2f - 1f))), hemp = Noise(u + v * 0.5f, v, 40, 80, 981);
			return new Dab { Colour = Shade(new Vector3(0.62f, 0.50f, 0.32f), (round - 0.7f) * 0.8f + (hemp - 0.5f) * 0.3f), Height = round + hemp * 0.1f, Alpha = 1f };
		}

		// ── Metal, glass, light ──

		private static Dab Forged(float u, float v, int seed, Vector3 tone, Vector3 tarnish, float bright)
		{
			float hammer = Noise(u, v, 26, 26, seed), broad = Layers(u, v, 4, 4, seed + 1, 3), rust = Step(0.56f, 0.76f, Layers(u, v, 6, 6, seed + 2, 4)), scratch = Step(0.90f, 0.97f, Noise(u, v, 8, 120, seed + 3));
			Vector3 colour = Shade(tone, (hammer - 0.5f) * 0.26f + (broad - 0.5f) * 0.3f + scratch * bright * 0.5f);
			return new Dab { Colour = Mix(colour, Shade(tarnish, (hammer - 0.5f) * 0.4f), rust * 0.6f), Height = hammer * 0.7f + broad * 0.3f - scratch * 0.2f, Alpha = 1f };
		}

		/// <summary>Sheets of copper with standing seams along v, gone green.</summary>
		private static Dab CopperSheets(float u, float v)
		{
			float x = u * 5f, fx = Math.Abs(x - (float)Math.Round(x)) / 5f, seam = 1f - Step(0.005f, 0.010f, fx);
			float across = v * 2f + Wrap((int)Math.Floor(x), 2) * 0.5f, joint = 1f - Step(0.002f, 0.005f, Math.Abs(across - (float)Math.Round(across)) / 2f);
			float broad = Layers(u, v, 4, 3, 991, 4), run = Noise(u, v, 50, 4, 992);
			Vector3 colour = Mix(new Vector3(0.36f, 0.62f, 0.54f), new Vector3(0.50f, 0.74f, 0.64f), broad * 0.6f + run * 0.4f);
			colour = Mix(colour, new Vector3(0.42f, 0.30f, 0.20f), Step(0.60f, 0.80f, Noise(u, v, 7, 5, 993)) * 0.4f);
			colour = Shade(colour, seam * 0.18f - joint * 0.35f - Step(0.010f, 0.012f, fx) * (1f - Step(0.012f, 0.022f, fx)) * 0.3f);
			return new Dab { Colour = colour, Height = seam - joint * 0.3f + broad * 0.12f, Alpha = 1f };
		}

		/// <summary>Round clay tiles, five courses to the picture, the lower end of each towards v = 0.</summary>
		private static Dab RoundTiles(float u, float v)
		{
			const int rows = 5, columns = 10;
			float y = v * rows, x = u * columns;
			int row = (int)Math.Floor(y), column = (int)Math.Floor(x);
			float fx = x - column, fy = y - row + (Hash(Wrap(column, columns), Wrap(row, rows), 1001) - 0.5f) * 0.05f;
			// Ridge and trough by turns across the slope.
			float wave = (float)Math.Cos((fx - 0.5f) * 2.0 * Math.PI) * 0.5f + 0.5f;
			int id = Wrap(row, rows) * 23 + Wrap(column, columns);
			float blotch = Layers(u, v, 8, 8, 1002, 3), lip = 1f - Step(0f, 0.07f, fy);
			Vector3 tone = Mix(new Vector3(0.70f, 0.36f, 0.22f), new Vector3(0.80f, 0.50f, 0.32f), Hash(id, 2, 1001));
			Vector3 colour = Shade(tone, (wave - 0.6f) * 0.7f + (blotch - 0.5f) * 0.36f - 0.30f * Step(0.78f, 1f, fy) + (Step(0.03f, 0.08f, fy) - Step(0.08f, 0.2f, fy)) * 0.15f);
			colour = Mix(colour, new Vector3(0.18f, 0.10f, 0.08f), lip * 0.6f);
			return new Dab { Colour = colour, Height = wave * 0.8f + (1f - fy) * 0.3f - lip * 0.3f, Alpha = 1f };
		}

		private static Dab Shining(float u, float v)
		{
			float broad = Layers(u, v, 3, 3, 1011, 4), thread = Veins(u, v, 4, 1012, 0.05f);
			return new Dab { Colour = Shade(new Vector3(0.80f, 0.80f, 0.80f), (broad - 0.5f) * 0.4f + thread * 0.6f), Height = broad, Alpha = 1f };
		}

		private static readonly Vector3[] panes =
		{
			new Vector3(0.62f, 0.12f, 0.12f), new Vector3(0.14f, 0.26f, 0.62f), new Vector3(0.86f, 0.62f, 0.16f), new Vector3(0.14f, 0.46f, 0.28f), new Vector3(0.44f, 0.18f, 0.52f), new Vector3(0.80f, 0.84f, 0.80f),
		};

		private static Dab Stained(float u, float v)
		{
			// Rings and rays of leaded panes, a window a metre wide to each.
			float x = u * 2f - (float)Math.Floor(u * 2f) - 0.5f, y = v * 2f - (float)Math.Floor(v * 2f) - 0.5f;
			float r = (float)Math.Sqrt(x * x + y * y) * 2f, a = (float)(Math.Atan2(y, x) / Math.PI * 0.5) + 0.5f;
			int ring = (int)Math.Floor(r * 4f), rays = ring < 1 ? 1 : ring < 2 ? 6 : 12;
			float fr = r * 4f - ring, fa = a * rays - (float)Math.Floor(a * rays);
			float lead = 1f - Step(0.05f, 0.10f, Math.Min(Math.Min(fr, 1f - fr), rays == 1 ? 1f : Math.Min(fa, 1f - fa) * r * 26f / rays));
			int pane = ring * 13 + (int)Math.Floor(a * rays);
			Vector3 colour = Shade(panes[(ring * 2 + (int)Math.Floor(a * rays) % 2 * 3 + (ring > 3 ? 1 : 0)) % panes.Length], (Hash(pane, 1, 1021) - 0.5f) * 0.4f + (Noise(u, v, 20, 20, 1022) - 0.5f) * 0.3f);
			return new Dab { Colour = Mix(colour, new Vector3(0.10f, 0.10f, 0.11f), lead), Height = lead, Alpha = 1f };
		}

		private static readonly Vector3[] swatches =
		{
			new Vector3(0.20f, 0.20f, 0.22f), new Vector3(0.70f, 0.52f, 0.25f), new Vector3(0.58f, 0.18f, 0.15f), new Vector3(0.22f, 0.33f, 0.50f),
			new Vector3(0.27f, 0.41f, 0.24f), new Vector3(0.87f, 0.80f, 0.65f), new Vector3(0.78f, 0.64f, 0.36f), new Vector3(0.85f, 0.32f, 0.10f),
			new Vector3(1.00f, 0.74f, 0.28f), new Vector3(0.09f, 0.08f, 0.08f), new Vector3(0.30f, 0.46f, 0.20f), new Vector3(0.84f, 0.42f, 0.53f),
			new Vector3(0.93f, 0.91f, 0.86f), new Vector3(0.94f, 0.77f, 0.25f), new Vector3(0.43f, 0.27f, 0.17f), new Vector3(0.66f, 0.38f, 0.25f),
			new Vector3(0.48f, 0.16f, 0.15f), new Vector3(0.18f, 0.27f, 0.42f), new Vector3(0.21f, 0.34f, 0.24f), new Vector3(0.86f, 0.80f, 0.66f),
			new Vector3(0.38f, 0.22f, 0.44f), new Vector3(0.91f, 0.86f, 0.72f), new Vector3(0.66f, 0.55f, 0.39f), new Vector3(0.84f, 0.80f, 0.72f),
			new Vector3(0.62f, 0.50f, 0.32f), new Vector3(0.36f, 0.52f, 0.58f), new Vector3(0.74f, 0.50f, 0.26f), new Vector3(0.66f, 0.20f, 0.14f),
			new Vector3(0.62f, 0.64f, 0.66f), new Vector3(0.83f, 0.65f, 0.26f), new Vector3(0.28f, 0.20f, 0.14f), new Vector3(0.38f, 0.45f, 0.22f),
		};

		/// <param name="cold">Leaves holes where fire is painted, so what wears it burns no more.</param>
		private static Picture Swatches(bool cold)
		{
			const int size = 64;
			var picture = new Picture { Width = size * 8, Height = size * 4, Depth = 0.004f };
			picture.Colour = new Color32[picture.Width * picture.Height];
			picture.Relief = new float[picture.Width * picture.Height];
			for (int i = 0; i < swatches.Length; i++)
			{
				bool fire = i == (int)Swatch.Flame || i == (int)Swatch.Ember;
				byte there = (byte)(cold && fire ? 0 : 255);
				int x0 = i % 8 * size, y0 = (3 - i / 8) * size;
				for (int y = 0; y < size; y++)
				{
					for (int x = 0; x < size; x++)
					{
						float u = x / (float)size, v = y / (float)size;
						float blotch = Layers(u, v, 3, 3, 700 + i, 3), weave = Noise(u, v, 24, 24, 740 + i);
						float value = (blotch - 0.5f) * 0.34f + (weave - 0.5f) * 0.10f + (v - 0.5f) * 0.08f;
						Vector3 colour = Shade(swatches[i], fire ? value * 0.6f + 0.1f : value);
						int at = (y0 + y) * picture.Width + x0 + x;
						picture.Colour[at] = new Color32(Byte(colour.x), Byte(colour.y), Byte(colour.z), there);
						picture.Relief[at] = blotch * 0.6f + weave * 0.4f;
					}
				}
			}
			return picture;
		}

		/// <summary>Flat colours, one for each surface: what a prefab shows from far off before a building gives it its own.</summary>
		private static Picture Far()
		{
			const int cell = 8;
			Color32[] sheet = PieceFar.Sheet(surface => (surface, Color.white));
			var picture = new Picture { Width = PieceFar.Columns * cell, Height = PieceFar.Rows * cell, Depth = 0f };
			picture.Colour = new Color32[picture.Width * picture.Height];
			picture.Relief = new float[picture.Colour.Length];
			for (int i = 0; i < picture.Colour.Length; i++) picture.Colour[i] = sheet[i / picture.Width / cell * PieceFar.Columns + i % picture.Width / cell];
			return picture;
		}

		/// <summary>The normals of a picture's relief, packed as colours the way an imported normal map is.</summary>
		public static Color32[] Normals(Picture picture)
		{
			int w = picture.Width, h = picture.Height;
			var normals = new Color32[w * h];
			float scale = picture.Depth * w;
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					float dx = (picture.Relief[y * w + Wrap(x + 1, w)] - picture.Relief[y * w + Wrap(x - 1, w)]) * 0.5f * scale;
					float dy = (picture.Relief[Wrap(y + 1, h) * w + x] - picture.Relief[Wrap(y - 1, h) * w + x]) * 0.5f * scale;
					float length = (float)Math.Sqrt(dx * dx + dy * dy + 1f);
					normals[y * w + x] = new Color32(Byte(0.5f - 0.5f * dx / length), Byte(0.5f - 0.5f * dy / length), Byte(0.5f + 0.5f / length), 255);
				}
			}
			return normals;
		}
	}
}
