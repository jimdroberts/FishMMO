#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>A part of a picture made of something else than the rest of it, found by where it is, in the picture or on the model, or by its colour.</summary>
	[Serializable]
	public struct ModelSurfaceArea
	{
		public ModelMatter Kind;
		[Tooltip("Where in the picture, as shares of its width and height from the lower left. No size: anywhere.")]
		public Rect Within;
		[Tooltip("The colour it has. Used only with a Tolerance over 0.")]
		public Color Colour;
		[Tooltip("How far a colour may be from Colour and still be this, 0 to 1. 0: any colour.")]
		[Range(0f, 1f)]
		public float Tolerance;
		[Tooltip("Where on the model at rest, metres from its origin, and as much on its other side: an eye. Used only with a Radius over 0, and not for metal.")]
		public Vector3 Place;
		[Tooltip("How far from Place it reaches, metres. 0: anywhere.")]
		public float Radius;
	}

	/// <summary>What a surface map is made from, besides the picture.</summary>
	internal sealed class ModelSurfaceRecipe
	{
		/// <summary>What most of the model is made of, and what a character's picture shows where it does not show skin.</summary>
		public ModelMatter Kind = ModelMatter.Cloth, NotSkin = ModelMatter.Cloth;
		/// <summary>Whether bare grey is metal, and dark brown on cloth leather.</summary>
		public bool FindMetal, FindLeather;
		public ModelSurfaceArea[] Areas = Array.Empty<ModelSurfaceArea>();
		/// <summary>How strong the picture's relief and the grain are made, 1 as the kind says.</summary>
		public float Relief = 1f, Grain = 1f;
		/// <summary>Added to how smooth all of it is.</summary>
		public float Smoother;
		/// <summary>Made by hand, laid in place of what is worked out; null for none. As large as the picture.</summary>
		public Color32[] Normal, Roughness, Smoothness, Metallic, Occlusion;
	}

	/// <summary>
	/// Works out from a model's picture how its surface takes the light: a normal map with the relief the picture shows, how smooth
	/// each part is and how much of the sky its hollows see, in one texture (<c>_FishSurfaceMap</c>, FishWeatherLit).
	/// </summary>
	/// <remarks>
	/// Only the picture's fine detail becomes relief: a weave, a crease, a pore. What is broad in it is colour, or light painted
	/// into it, and would be lit twice. Skin and a horse's coat are painted almost flat, so they get a grain of their own, a few
	/// millimetres wide wherever it is on the model.
	/// </remarks>
	internal static class ModelSurfaceMaker
	{
		/// <summary>The widths of the detail that becomes relief, texels: each is what a blur of one leaves out of the next.</summary>
		private static readonly int[] Widths = { 1, 2, 5, 11 };
		/// <summary>A contrast this small is the picture's compression.</summary>
		private const float Noise = 0.006f;
		/// <summary>A contrast this large is an edge between two colours, no deeper than others.</summary>
		private const float Edge = 0.10f;

		/// <summary>Normal x and y, smoothness and occlusion in the four channels, bottom row first.</summary>
		public static Color32[] Make(Color32[] picture, Color32[] skin, ModelSurfaceLayout layout, ModelSurfaceRecipe recipe)
		{
			int width = layout.Width, height = layout.Height, size = width * height;
			int[] island = layout.Island;
			var light = new float[size];
			Parallel.For(0, size, i => light[i] = Lightness(picture[i]));
			float[] shares = Shares(picture, skin, layout, width, height, recipe, out ModelMatter[] kinds);

			// The picture's relief: each width of detail as deep as it is wide, so all are as steep as they are contrasty.
			var relief = new float[size];
			var hollow = new float[size];
			float[] finer = light;
			foreach (int across in Widths)
			{
				float[] broader = Blur(finer, island, width, height, across);
				float[] from = finer;
				Parallel.For(0, size, i =>
				{
					float d = from[i] - broader[i];
					d = Mathf.Sign(d) * Mathf.Max(0f, Mathf.Abs(d) - Noise);
					d = Edge * (float)Math.Tanh(d / Edge);
					relief[i] += d * (across + 0.5f) * 2.4f;
					hollow[i] += across >= 2 ? d : 0f;
				});
				finer = broader;
			}

			var grain = new float[size];
			var patches = new float[size];
			Parallel.For(0, height, y =>
			{
				for (int i = y * width; i < (y + 1) * width; i++)
				{
					if (island[i] == 0)
					{
						continue;
					}
					ModelMatterLook look = Mixed(shares, kinds, i, out ModelMatter kind);
					grain[i] = Grain(kind, look, layout.Place[i], layout.Facing[i], layout.Texel[i]) * recipe.Grain;
					patches[i] = ModelSpaceNoise.Value(layout.Place[i] * 9f) * 0.65f + ModelSpaceNoise.Value(layout.Place[i] * 31f) * 0.35f - 0.5f;
				}
			});

			var made = new Color[size];
			Parallel.For(0, height, y =>
			{
				for (int x = 0; x < width; x++)
				{
					int i = y * width + x;
					if (island[i] == 0)
					{
						continue;
					}
					ModelMatterLook look = Mixed(shares, kinds, i, out _);
					Vector2 slope = Slope(relief, island, x, y, width, height) * (look.Relief * recipe.Relief);
					Vector2 fine = Slope(grain, island, x, y, width, height);
					slope.x += fine.x / layout.Texel[i].x;
					slope.y += fine.y / layout.Texel[i].y;
					float steep = slope.magnitude;
					// Never past fifty degrees or so: a slope that steep is an edge of the paint.
					slope *= 1.2f / Mathf.Max(1.2f, steep + 0.25f * steep * steep);
					Vector3 normal = new Vector3(-slope.x, -slope.y, 1f).normalized;
					float raised = Mathf.Clamp(hollow[i] / 0.08f, -1f, 1f);
					float smooth = look.Smooth + recipe.Smoother + look.Rubbed * (raised + patches[i] * 1.2f);
					float open = 1f - look.Hollows * Mathf.Clamp01(-raised);
					made[i] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, Mathf.Clamp(smooth, 0.02f, 0.95f), open);
				}
			});
			Override(made, recipe);
			return Fill(made, island, width, height);
		}

		/// <summary>Where the picture shows metal, 0 to 1; null when it shows none.</summary>
		public static float[] Metal(Color32[] picture, Color32[] skin, int width, int height, ModelSurfaceRecipe recipe)
		{
			if (recipe.Metallic != null)
			{
				return Array.ConvertAll(recipe.Metallic, colour => colour.r / 255f);
			}
			if (skin != null)
			{
				return null;
			}
			float[] shares = Shares(picture, null, null, width, height, recipe, out ModelMatter[] kinds);
			int metal = Array.IndexOf(kinds, ModelMatter.Metal), count = kinds.Length;
			if (metal < 0)
			{
				return null;
			}
			var found = new float[width * height];
			bool any = false;
			for (int i = 0; i < found.Length; i++)
			{
				found[i] = shares[i * count + metal];
				any |= found[i] > 0.5f;
			}
			return any ? found : null;
		}

		private static float Lightness(Color32 c)
		{
			// The picture's own steps, which are about as even to the eye as light is not.
			return (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f;
		}

		/// <summary>How much of each kind each texel is: <paramref name="kinds"/> long for each texel, adding up to one.</summary>
		private static float[] Shares(Color32[] picture, Color32[] skin, ModelSurfaceLayout layout, int width, int height, ModelSurfaceRecipe recipe, out ModelMatter[] kinds)
		{
			var list = new List<ModelMatter> { recipe.Kind };
			int At(ModelMatter kind)
			{
				int at = list.IndexOf(kind);
				if (at < 0)
				{
					at = list.Count;
					list.Add(kind);
				}
				return at;
			}
			int notSkin = skin != null ? At(recipe.NotSkin) : -1, metal = recipe.FindMetal ? At(ModelMatter.Metal) : -1, leather = recipe.FindLeather ? At(ModelMatter.Leather) : -1;
			int[] areas = Array.ConvertAll(recipe.Areas, area => At(area.Kind));
			kinds = list.ToArray();
			int count = kinds.Length, size = width * height;
			var shares = new float[size * count];

			// By the colour around it: a scratch on a blade is no less the blade.
			float[] r = null, g = null, b = null;
			bool byColour = metal >= 0 || leather >= 0 || Array.Exists(recipe.Areas, area => area.Tolerance > 0f);
			if (byColour)
			{
				var whole = new int[size];
				Array.Fill(whole, 1);
				int wide = Mathf.Max(1, width / 512);
				r = Blur(Array.ConvertAll(picture, c => c.r / 255f), whole, width, height, wide);
				g = Blur(Array.ConvertAll(picture, c => c.g / 255f), whole, width, height, wide);
				b = Blur(Array.ConvertAll(picture, c => c.b / 255f), whole, width, height, wide);
			}
			Parallel.For(0, height, y =>
			{
				for (int x = 0; x < width; x++)
				{
					int i = y * width + x, at = i * count;
					shares[at] = 1f;
					void Lay(int kind, float share)
					{
						for (int k = 0; k < count; k++)
						{
							shares[at + k] *= 1f - share;
						}
						shares[at + kind] += share;
					}
					if (notSkin >= 0)
					{
						Lay(notSkin, 1f - skin[i].r / 255f);
					}
					if (byColour)
					{
						Color.RGBToHSV(new Color(r[i], g[i], b[i]), out float hue, out float saturation, out float value);
						if (metal >= 0)
						{
							Lay(metal, (1f - Step(0.13f, 0.21f, saturation)) * Step(0.13f, 0.22f, value));
						}
						if (leather >= 0)
						{
							Lay(leather, Step(0.30f, 0.42f, saturation) * (1f - Step(0.36f, 0.48f, value)) * (hue < 0.12f || hue > 0.95f ? 1f : 0f));
						}
					}
					for (int a = 0; a < areas.Length; a++)
					{
						ModelSurfaceArea area = recipe.Areas[a];
						if (area.Within.width > 0f && !area.Within.Contains(new Vector2((x + 0.5f) / width, (y + 0.5f) / height)))
						{
							continue;
						}
						float share = 1f;
						if (area.Radius > 0f)
						{
							if (layout == null)
							{
								continue;
							}
							Vector3 place = layout.Place[i], there = area.Place;
							float away = Mathf.Min((place - there).magnitude, (place - new Vector3(-there.x, there.y, there.z)).magnitude);
							share = layout.Island[i] == 0 ? 0f : 1f - Step(area.Radius * 0.9f, area.Radius, away);
						}
						if (area.Tolerance > 0f)
						{
							float off = Mathf.Max(Mathf.Abs(area.Colour.r - r[i]), Mathf.Max(Mathf.Abs(area.Colour.g - g[i]), Mathf.Abs(area.Colour.b - b[i])));
							share *= 1f - Step(area.Tolerance * 0.8f, area.Tolerance * 1.2f, off);
						}
						Lay(areas[a], share);
					}
				}
			});
			return shares;
		}

		private static float Step(float from, float to, float value)
		{
			float t = Mathf.Clamp01((value - from) / (to - from));
			return t * t * (3f - 2f * t);
		}

		/// <summary>The look of a texel's kinds by their shares, and the kind it is most of.</summary>
		private static ModelMatterLook Mixed(float[] shares, ModelMatter[] kinds, int texel, out ModelMatter most)
		{
			int count = kinds.Length, best = 0;
			for (int k = 1; k < count; k++)
			{
				best = shares[texel * count + k] > shares[texel * count + best] ? k : best;
			}
			most = kinds[best];
			if (shares[texel * count + best] > 0.995f)
			{
				return ModelMatterLook.Of(most);
			}
			ModelMatterLook mix = default;
			for (int k = 0; k < count; k++)
			{
				mix = mix.Plus(ModelMatterLook.Of(kinds[k]), shares[texel * count + k]);
			}
			return mix;
		}

		/// <summary>How high the grain stands at a place, metres.</summary>
		private static float Grain(ModelMatter kind, ModelMatterLook look, Vector3 place, Vector3 facing, Vector2 texel)
		{
			// Finer than two texels it cannot be drawn: a coarser one then, and fainter.
			float drawn = Mathf.Max(texel.x, texel.y) * 2.2f, wide = Mathf.Max(look.GrainSize, drawn);
			float steep = look.Grain * Mathf.Clamp01(1.6f * look.GrainSize / wide);
			if (steep <= 0.002f)
			{
				return 0f;
			}
			Vector3 p = place / wide;
			float high;
			switch (kind)
			{
				case ModelMatter.Fur:
					// Hair by hair along the way it lies, back and down: the same noise followed along it.
					Vector3 lies = Vector3.ProjectOnPlane(new Vector3(0f, -0.55f, -1f), facing);
					lies = lies.sqrMagnitude > 1e-4f ? lies.normalized : Vector3.down;
					high = 0f;
					for (int k = -4; k <= 4; k++)
					{
						high += ModelSpaceNoise.Value(p + lies * (k * 0.8f));
					}
					// Strands clump: a second, broader comb of them.
					Vector3 q = p * 0.31f;
					float clumps = 0f;
					for (int k = -2; k <= 2; k++)
					{
						clumps += ModelSpaceNoise.Value(q + lies * (k * 0.8f));
					}
					high = (high / 9f - 0.5f) * 2.4f + (clumps / 5f - 0.5f) * 3.2f;
					break;
				case ModelMatter.Skin:
				case ModelMatter.Leather:
				case ModelMatter.WetSkin:
				case ModelMatter.Scales:
					high = ModelSpaceNoise.Pebbles(p) * 0.8f + ModelSpaceNoise.Value(p * 0.37f) * 1.1f;
					break;
				default:
					high = ModelSpaceNoise.Value(p) + ModelSpaceNoise.Value(p * 0.43f) * 1.2f;
					break;
			}
			return high * steep * wide * 0.5f;
		}

		/// <summary>How a height rises across and up, for each texel, within its island.</summary>
		private static Vector2 Slope(float[] high, int[] island, int x, int y, int width, int height)
		{
			int i = y * width + x, own = island[i];
			bool left = x > 0 && island[i - 1] == own, right = x < width - 1 && island[i + 1] == own;
			bool down = y > 0 && island[i - width] == own, up = y < height - 1 && island[i + width] == own;
			float across = (right ? high[i + 1] : high[i]) - (left ? high[i - 1] : high[i]);
			float along = (up ? high[i + width] : high[i]) - (down ? high[i - width] : high[i]);
			return new Vector2(left && right ? across * 0.5f : across, up && down ? along * 0.5f : along);
		}

		/// <summary>A soft blur that stays within each island: three passes of a flat one, which come out round.</summary>
		private static float[] Blur(float[] from, int[] island, int width, int height, int reach)
		{
			float[] a = (float[])from.Clone(), b = new float[from.Length];
			for (int pass = 0; pass < 2; pass++)
			{
				float[] read = a, write = b;
				Parallel.For(0, height, y => Run(read, write, island, y * width, 1, width, reach));
				Parallel.For(0, width, x => Run(write, read, island, x, width, height, reach));
			}
			return a;
		}

		private static void Run(float[] from, float[] to, int[] island, int start, int step, int count, int reach)
		{
			int at = 0;
			while (at < count)
			{
				int own = island[start + at * step], end = at + 1;
				while (end < count && island[start + end * step] == own)
				{
					end++;
				}
				float sum = 0f;
				int low = at, high = at;
				for (int i = at; i < end; i++)
				{
					while (high < end && high <= i + reach)
					{
						sum += from[start + high++ * step];
					}
					while (low < i - reach)
					{
						sum -= from[start + low++ * step];
					}
					to[start + i * step] = sum / (high - low);
				}
				at = end;
			}
		}

		private static void Override(Color[] made, ModelSurfaceRecipe recipe)
		{
			for (int i = 0; i < made.Length; i++)
			{
				Color c = made[i];
				if (recipe.Normal != null)
				{
					c.r = recipe.Normal[i].r / 255f;
					c.g = recipe.Normal[i].g / 255f;
				}
				if (recipe.Smoothness != null)
				{
					c.b = recipe.Smoothness[i].r / 255f;
				}
				if (recipe.Roughness != null)
				{
					c.b = 1f - recipe.Roughness[i].r / 255f;
				}
				if (recipe.Occlusion != null)
				{
					c.a = recipe.Occlusion[i].r / 255f;
				}
				made[i] = c;
			}
		}

		/// <summary>
		/// Carries the islands' edges out over what no part of the model wears, near first: the smaller copies a far model is drawn
		/// from mix both.
		/// </summary>
		private static Color32[] Fill(Color[] made, int[] island, int width, int height)
		{
			var levels = new List<(Color[] colours, int width, int height)>();
			var first = new Color[made.Length];
			var known = new List<float[]>();
			var weight = new float[made.Length];
			Parallel.For(0, made.Length, i =>
			{
				weight[i] = island[i] != 0 ? 1f : 0f;
				first[i] = made[i] * weight[i];
			});
			levels.Add((first, width, height));
			known.Add(weight);
			while (levels[levels.Count - 1].width > 1 && levels[levels.Count - 1].height > 1)
			{
				(Color[] from, int w, int h) = levels[levels.Count - 1];
				float[] fromKnown = known[known.Count - 1];
				int half = w / 2, low = h / 2;
				var to = new Color[half * low];
				var toKnown = new float[half * low];
				Parallel.For(0, low, y =>
				{
					for (int x = 0; x < half; x++)
					{
						int a = y * 2 * w + x * 2;
						Color sum = from[a] + from[a + 1] + from[a + w] + from[a + w + 1];
						float all = fromKnown[a] + fromKnown[a + 1] + fromKnown[a + w] + fromKnown[a + w + 1];
						to[y * half + x] = all > 0f ? sum / all : default;
						toKnown[y * half + x] = all > 0f ? 1f : 0f;
					}
				});
				levels.Add((to, half, low));
				known.Add(toKnown);
			}
			for (int level = levels.Count - 2; level >= 0; level--)
			{
				(Color[] to, int w, int h) = levels[level];
				(Color[] from, int half, int low) = levels[level + 1];
				float[] toKnown = known[level];
				Parallel.For(0, h, y =>
				{
					for (int x = 0; x < w; x++)
					{
						if (toKnown[y * w + x] <= 0f)
						{
							to[y * w + x] = from[Mathf.Min(y / 2, low - 1) * half + Mathf.Min(x / 2, half - 1)];
						}
					}
				});
			}
			var filled = new Color32[made.Length];
			Parallel.For(0, filled.Length, i => filled[i] = first[i]);
			return filled;
		}
	}
}
#endif
