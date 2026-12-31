using System;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>A picture worked out from a rule: its colours, what glows of it, and how high its surface stands.</summary>
	internal sealed class BoughPicture
	{
		public int Wide, High;
		public Color[] Colour, Glow;
		public float[] Height;

		/// <summary>The height's slopes as a normal map's colours.</summary>
		public Color[] Normals(float strength, bool wraps)
		{
			var normals = new Color[Wide * High];
			int At(int x, int y) => wraps ? (y + High) % High * Wide + (x + Wide) % Wide : Math.Min(High - 1, Math.Max(0, y)) * Wide + Math.Min(Wide - 1, Math.Max(0, x));
			for (int y = 0; y < High; y++)
			{
				for (int x = 0; x < Wide; x++)
				{
					Vector3 n = new Vector3((Height[At(x - 1, y)] - Height[At(x + 1, y)]) * strength, (Height[At(x, y - 1)] - Height[At(x, y + 1)]) * strength, 1f).normalized;
					normals[y * Wide + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
				}
			}
			return normals;
		}
	}

	/// <summary>The pictures of the Lantern Boughs that no other place has: its leaves, its lights, the blight and its fog.</summary>
	internal static class LanternBoughsPictures
	{
		private static float Smooth(float from, float to, float value) => LanternBoughsLand.Smooth((value - from) / (to - from));

		/// <summary>Noise in −1 to 1 that repeats after <paramref name="period"/>.</summary>
		private static float Tiled(float x, float y, int period, float seed)
		{
			float u = x - (float)Math.Floor(x / period) * period, v = y - (float)Math.Floor(y / period) * period;
			int i = (int)u % period, j = (int)v % period;
			float s = LanternBoughsLand.Smooth(u - (int)u), t = LanternBoughsLand.Smooth(v - (int)v);
			float At(int a, int b) => BoughDice.Noise(a % period, b % period, seed);
			return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), s), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), s), t);
		}

		private static float Cloudy(float x, float y, int period, float seed, int octaves = 5)
		{
			float sum = 0f, share = 0.5f;
			for (int o = 0; o < octaves; o++)
			{
				sum += share * Tiled(x * period, y * period, period, seed + o * 17f);
				share *= 0.52f;
				period *= 2;
			}
			return sum;
		}

		private static BoughPicture Make(int wide, int high, bool glows, Func<float, float, (Color Colour, Color Glow, float Height)> at)
		{
			var picture = new BoughPicture { Wide = wide, High = high, Colour = new Color[wide * high], Glow = glows ? new Color[wide * high] : null, Height = new float[wide * high] };
			for (int y = 0; y < high; y++)
			{
				for (int x = 0; x < wide; x++)
				{
					(Color colour, Color glow, float height) = at((x + 0.5f) / wide, (y + 0.5f) / high);
					picture.Colour[y * wide + x] = colour;
					if (glows) picture.Glow[y * wide + x] = glow;
					picture.Height[y * wide + x] = height;
				}
			}
			return picture;
		}

		/// <summary>Four sprays of leaves: three as twigs carry them, the fourth a long string of them.</summary>
		public static BoughPicture Leaves(int size)
		{
			var picture = new BoughPicture { Wide = size, High = size, Colour = new Color[size * size], Height = new float[size * size] };
			var back = new Color(0.16f, 0.3f, 0.27f, 0f);
			for (int i = 0; i < picture.Colour.Length; i++) picture.Colour[i] = back;
			var dice = new BoughDice(5);
			float half = size * 0.5f;
			void Leaf(Vector2 cell, Vector2 foot, Vector2 on, float length, float wide, float tone)
			{
				Vector2 side = new Vector2(-on.y, on.x), middle = foot + on * length * 0.5f;
				float reach = length * 0.5f + wide;
				int x0 = Mathf.Max(0, (int)((middle.x - reach) * half)), x1 = Mathf.Min((int)half - 1, (int)((middle.x + reach) * half)), y0 = Mathf.Max(0, (int)((middle.y - reach) * half)), y1 = Mathf.Min((int)half - 1, (int)((middle.y + reach) * half));
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						Vector2 p = new Vector2((x + 0.5f) / half, (y + 0.5f) / half) - foot;
						float t = Vector2.Dot(p, on) / length, s = Vector2.Dot(p, side);
						if (t < 0f || t > 1f) continue;
						float edge = wide * Mathf.Pow(Mathf.Sin(Mathf.Pow(t, 0.75f) * 3.14159f), 0.85f), off = Mathf.Abs(s) / Mathf.Max(1e-4f, edge);
						if (off > 1f) continue;
						int i = (y + (int)(cell.y * half)) * size + x + (int)(cell.x * half);
						float vein = Smooth(0.1f, 0f, Mathf.Abs(s) / wide), ribs = 0.5f + 0.5f * Mathf.Cos((t * 11f - off * 1.6f) * 6.28318f), light = tone * (0.82f + 0.25f * off) + 0.32f * vein + 0.07f * ribs;
						picture.Colour[i] = new Color(0.17f * light + 0.04f * vein, 0.33f * light, 0.29f * light, 1f);
						picture.Height[i] = 0.55f * (1f - off * off) - 0.4f * vein + 0.12f * ribs + tone * 0.6f;
					}
				}
			}
			void Stem(Vector2 cell, Vector2 from, Vector2 to, float wide)
			{
				for (int k = 0; k < half; k++)
				{
					Vector2 p = Vector2.Lerp(from, to, k / half);
					int w = Mathf.Max(1, (int)(wide * half * (1.2f - k / half)));
					for (int a = -w; a <= w; a++)
					{
						for (int b = -w; b <= w; b++)
						{
							int x = (int)(p.x * half) + a, y = (int)(p.y * half) + b;
							if (x < 0 || y < 0 || x >= half || y >= half) continue;
							int i = (y + (int)(cell.y * half)) * size + x + (int)(cell.x * half);
							picture.Colour[i] = new Color(0.27f, 0.26f, 0.22f, 1f);
							picture.Height[i] = 1f;
						}
					}
				}
			}
			for (int spray = 0; spray < 3; spray++)
			{
				var cell = new Vector2(spray & 1, spray >> 1);
				for (int arm = 0; arm < 6; arm++)
				{
					float a = 1.5708f + (arm - 2.5f) * 0.52f + dice.Next(-0.12f, 0.12f), length = dice.Next(0.62f, 0.86f) * (1f - 0.08f * Mathf.Abs(arm - 2.5f));
					Vector2 from = new Vector2(0.5f, 0.05f), on = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), to = from + on * length;
					to = new Vector2(Mathf.Clamp(to.x, 0.09f, 0.91f), Mathf.Clamp(to.y, 0.05f, 0.9f));
					Stem(cell, from, to, 0.004f);
					for (int k = 0; k < 15; k++)
					{
						float t = 0.18f + k * 0.056f, turn = (k % 2 == 0 ? 0.85f : -0.85f) + dice.Next(-0.25f, 0.25f), b = Mathf.Atan2(to.y - from.y, to.x - from.x) + turn;
						if (k == 14) b = a;
						Leaf(cell, Vector2.Lerp(from, to, t), new Vector2(Mathf.Cos(b), Mathf.Sin(b)), dice.Next(0.12f, 0.17f), dice.Next(0.026f, 0.04f), dice.Next(0.65f, 1.25f));
					}
				}
			}
			var last = new Vector2(1f, 1f);
			Stem(last, new Vector2(0.5f, 0.99f), new Vector2(0.5f, 0.03f), 0.006f);
			for (int k = 0; k < 40; k++)
			{
				float y = 0.98f - k * 0.0238f, side = k % 2 == 0 ? 1f : -1f, long_ = 0.42f * Mathf.Pow(Mathf.Clamp01((y + 0.06f) * 1.6f), 0.6f);
				float b = -1.5708f + side * dice.Next(0.75f, 1.15f);
				Leaf(last, new Vector2(0.5f, y), new Vector2(Mathf.Cos(b), Mathf.Sin(b)), long_ * dice.Next(0.85f, 1.1f), dice.Next(0.026f, 0.038f), dice.Next(0.65f, 1.25f));
			}
			// Clear pixels take a leaf's colour, so that no pale rim shows from afar.
			return picture;
		}

		/// <summary>What each light's cell glows with, brightest in the middle of its height.</summary>
		private static readonly Color[] glows =
		{
			new Color(1f, 0.28f, 0.12f), new Color(1f, 0.38f, 0.16f), new Color(1f, 0.22f, 0.2f), new Color(1f, 0.46f, 0.2f),
			new Color(1f, 0.55f, 0.08f), new Color(0.12f, 0.45f, 1f), new Color(0.62f, 0.72f, 0.16f), new Color(0.55f, 1f, 0.9f),
			new Color(0.62f, 0.2f, 1f), new Color(1f, 0.62f, 0.24f), new Color(0.62f, 0.86f, 1f), new Color(0.6f, 0.12f, 1f),
			new Color(1f, 0.6f, 0.26f), new Color(0.16f, 0.85f, 0.75f), new Color(0.05f, 0.07f, 0.09f), new Color(0.9f, 0.95f, 1f),
		};

		public static Color GlowOf(BoughGlow glow) => glows[(int)glow];

		/// <summary>The lights' picture: a cell each, veined like the skin of a lit seed.</summary>
		public static BoughPicture Glow(int size) => Make(size, size, true, (u, v) =>
		{
			int i = Mathf.Min(3, (int)(u * 4f)), j = Mathf.Min(3, (int)(v * 4f));
			Color hue = glows[j * 4 + i];
			bool plain = j * 4 + i == (int)BoughGlow.Window || j * 4 + i == (int)BoughGlow.Moon || j * 4 + i == (int)BoughGlow.Dim;
			float x = u * 4f - i, y = v * 4f - j;
			float rib = plain ? 1f : 0.55f + 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 6f * 3.14159f)), 0.6f), skin = plain ? 1f - 0.25f * ((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f)) * 4f : 0.35f + 0.65f * Mathf.Sin(Mathf.Clamp01(y * 0.9f + 0.05f) * 3.14159f);
			// A window's bars.
			if (j * 4 + i == (int)BoughGlow.Window && (Mathf.Abs(x - 0.5f) < 0.035f || Mathf.Abs(y - 0.5f) < 0.035f)) skin *= 0.12f;
			float veins = plain ? 1f : 0.85f + 0.15f * Tiled(x * 14f, y * 14f, 14, 3f + i + j * 4f), light = rib * skin * veins, core = plain ? 0f : Mathf.Pow(light, 3f) * 0.35f;
			var glow = new Color(Mathf.Clamp01(hue.r * light + core), Mathf.Clamp01(hue.g * light + core * 0.8f), Mathf.Clamp01(hue.b * light + core * 0.6f), 1f);
			return (new Color(hue.r * 0.35f + 0.05f, hue.g * 0.35f + 0.05f, hue.b * 0.35f + 0.05f, 1f), glow, rib * 0.7f + veins * 0.3f);
		});

		/// <summary>The blight's skin: dark and wet, cracked, with light in the cracks.</summary>
		public static BoughPicture Blight(int size) => Make(size, size, true, (u, v) =>
		{
			float warp = Cloudy(u, v, 4, 11f, 3) * 0.12f, a = Mathf.Abs(Cloudy(u + warp, v + warp * 0.7f, 4, 23f, 3)), b = Mathf.Abs(Cloudy(u - warp, v + warp, 7, 41f, 2)), grain = Cloudy(u, v, 16, 5f, 3);
			float crack = Mathf.Max(Smooth(0.05f, 0.005f, a), 0.6f * Smooth(0.04f, 0.004f, b)), body = 0.5f + 0.5f * grain;
			var colour = new Color(0.075f + 0.05f * body, 0.045f + 0.03f * body, 0.1f + 0.07f * body, 1f);
			return (colour, new Color(0.62f, 0.16f, 1f, 1f) * crack, 0.6f * body + Smooth(0f, 0.2f, a) - crack * 0.5f);
		});

		/// <summary>Woven cloth and rope, undyed with a teal thread.</summary>
		public static BoughPicture Cloth(int size) => Make(size, size, false, (u, v) =>
		{
			const float threads = 24f;
			float x = u * threads, y = v * threads;
			bool over = ((int)x + (int)y) % 2 == 0;
			float weft = Mathf.Sin((x - (int)x) * 3.14159f), warp = Mathf.Sin((y - (int)y) * 3.14159f), high = over ? weft * (0.6f + 0.4f * warp) : warp * (0.6f + 0.4f * weft), worn = 0.9f + 0.25f * Cloudy(u, v, 4, 9f, 3);
			bool dyed = (int)x % 8 == 3 || (int)y % 12 == 5;
			Color yarn = dyed ? new Color(0.16f, 0.36f, 0.38f) : new Color(0.46f, 0.44f, 0.38f);
			float light = (0.55f + 0.45f * high) * worn;
			return (new Color(yarn.r * light, yarn.g * light, yarn.b * light, 1f), Color.clear, high);
		});

		/// <summary>The fog's top: banks and gaps, more and less of it.</summary>
		public static BoughPicture Fog(int size) => Make(size, size, false, (u, v) =>
		{
			float warp = Cloudy(u, v, 3, 71f, 3) * 0.16f, bank = Cloudy(u + warp, v - warp, 4, 87f), light = Mathf.Clamp01(0.5f + bank * 1.1f);
			var colour = Color.Lerp(FogDark, FogLight, light * light);
			colour.a = Mathf.Clamp01(0.62f + bank * 1.15f);
			return (colour, Color.clear, bank);
		});

		/// <summary>The fog's skirt: as thick as the sheet at its foot, in wisps above, nothing at its hem.</summary>
		public static BoughPicture Skirt(int wide, int high) => Make(wide, high, false, (u, v) =>
		{
			float wisp = Cloudy(u, v * 0.5f, 5, 53f, 4), light = Mathf.Clamp01(0.45f + wisp);
			var colour = Color.Lerp(FogDark, FogLight, light * 0.7f);
			colour.a = Mathf.Pow(Mathf.Clamp01(1f - v * (1.12f - 0.55f * wisp)), 1.7f) * Smooth(1f, 0.8f, v);
			return (colour, Color.clear, 0f);
		});

		/// <summary>Bark as smooth and pale as a birch's: fine grain, faint rings, a few long scars.</summary>
		public static BoughPicture Silver(int size) => Make(size, size, false, (u, v) =>
		{
			float warp = 0.05f * Cloudy(u, v, 3, 7f, 3), grain = Cloudy(u + warp, v * 0.125f, 32, 19f, 3), broad = Cloudy(u + warp, v * 0.5f, 4, 29f, 4), scar = Smooth(0.03f, 0f, Mathf.Abs(Cloudy(u * 1f + warp, v * 0.25f, 8, 37f, 2) - 0.12f));
			float light = 0.6f + 0.16f * broad + 0.14f * grain - 0.09f * scar;
			return (new Color(light * 0.94f, light, light * 0.99f, 1f), Color.clear, 0.5f + 0.4f * grain + 0.3f * broad - 0.6f * scar);
		});

		private static readonly Color FogDark = new Color(0.14f, 0.065f, 0.24f), FogLight = new Color(0.44f, 0.25f, 0.63f);

		/// <summary>One puff of it, soft all round.</summary>
		public static BoughPicture Puff(int size) => Make(size, size, false, (u, v) =>
		{
			float x = u * 2f - 1f, y = v * 2f - 1f, n = Cloudy(u, v, 4, 97f), round = Mathf.Sqrt(x * x + y * y) + 0.3f * n;
			return (new Color(0.9f + 0.1f * n, 0.9f + 0.1f * n, 1f, Smooth(0.95f, 0.1f, round) * Smooth(1f, 0.8f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)))), Color.clear, 0f);
		});

		/// <summary>
		/// What stands round the horizon, once about: great trees behind each other in the haze, violet at their feet, gone
		/// into the sky at their crowns.
		/// </summary>
		public static BoughPicture Horizon(int wide, int high) => Make(wide, high, false, (u, v) =>
		{
			var haze = Color.Lerp(new Color(0.24f, 0.12f, 0.4f), new Color(0.07f, 0.17f, 0.21f), Smooth(0.08f, 0.4f, v));
			float air = Smooth(0.98f, 0.45f, v);
			Color colour = haze;
			float solid = air;
			for (int row = 0; row < 3; row++)
			{
				int count = 40 + row * 11;
				float cell = u * count + row * 0.37f, tree = 0f, edge = 0.25f * Cloudy(u * 1f, v * 0.25f, 48, row * 5f + 1f, 3);
				for (int n = -1; n <= 1; n++)
				{
					int k = ((int)Math.Floor(cell) + n) % count;
					if (k < 0) k += count;
					float seed = 0.5f + 0.5f * BoughDice.Noise(k * 3.1f, row * 7.7f, 2f), seed2 = 0.5f + 0.5f * BoughDice.Noise(k * 5.3f, row * 3.1f, 9f), middle = (float)Math.Floor(cell) + n + 0.25f + 0.5f * seed, top = 0.5f + 0.34f * seed2 - (2 - row) * 0.05f;
					float off = Mathf.Abs(cell - middle), trunk = (0.05f + 0.05f * seed) * (1f + 0.9f * Mathf.Exp(-v * 14f));
					// No crowns: the trunks thin and go up into the haze.
					tree = Mathf.Max(tree, Smooth(trunk * 1.35f, trunk * 0.75f, off + edge * 0.04f) * Smooth(top, top - 0.34f, v));
				}
				float near = (row + 1) / 3f;
				Color dark = Color.Lerp(haze, new Color(0.03f, 0.085f, 0.105f), near * 0.8f * Smooth(0.02f, 0.35f, v));
				colour = Color.Lerp(colour, dark, tree);
				solid = Mathf.Max(solid, tree * Smooth(1f, 0.86f, v));
			}
			colour.a = solid;
			return (colour, Color.clear, 0f);
		});

		/// <summary>A shaft of the moon's light, bright within, thinning to its edges and toward its foot.</summary>
		public static BoughPicture Shaft(int wide, int high) => Make(wide, high, false, (u, v) =>
		{
			float across = Mathf.Sin(u * 3.14159f), streaks = 0.75f + 0.25f * Tiled(u * 16f, 0.5f + v * 2f, 16, 13f);
			return (new Color(0.62f, 0.85f, 1f, Mathf.Pow(across, 1.6f) * streaks * Smooth(0f, 0.12f, v) * Smooth(1f, 0.72f, v)), Color.clear, 0f);
		});

		/// <summary>The light that fills the moon gate: turning slowly inward, white at its heart.</summary>
		public static BoughPicture Gate(int size) => Make(size, size, false, (u, v) =>
		{
			float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x), turn = a + 2.6f * (1f - r);
			float arms = 0.5f + 0.5f * Mathf.Sin(turn * 5f), fine = 0.5f + 0.5f * Tiled((turn / 6.28318f + 1f) * 24f, r * 9f, 24, 31f), light = Mathf.Lerp(0.12f + 0.55f * arms * (0.55f + 0.45f * fine) + 0.12f * fine, 0.95f, Mathf.Pow(Mathf.Clamp01(1f - r), 2.6f));
			var colour = Color.Lerp(new Color(0.07f, 0.27f, 0.42f), new Color(0.78f, 0.95f, 1f), Mathf.Pow(light, 1.5f));
			colour.a = Smooth(1f, 0.94f, r) * Mathf.Lerp(0.86f, 1f, light);
			return (colour, Color.clear, 0f);
		});
	}
}
