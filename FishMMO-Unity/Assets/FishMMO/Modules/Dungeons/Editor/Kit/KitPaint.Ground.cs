#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What is walked on: paving worn by feet, trodden earth, mud, sand, snow, ash and moss.
	public sealed partial class KitPaint
	{
		/// <summary>The kinds of ground, for whatever ground a land is of.</summary>
		public const string PavingBody = "Paving", TroddenBody = "Trodden", MireBody = "Mire", SandBody = "Dune", DriftBody = "Drift", DustBody = "Dust", SwardBody = "Sward";

		private static float GroundMetres(string body) => body == PavingBody ? 3.6f : body == DriftBody || body == SandBody ? 3.2f : 2.8f;

		/// <summary>Paints a kind of ground; null for a body that is none.</summary>
		private static KitPaint Ground(string body, int side, int seed)
		{
			var p = new KitPaint(side, GroundMetres(body), seed);
			switch (body)
			{
				case PavingBody:
					p.Courses(5, 2, 4, 0.013f, 0.015f, 0.03f, 0.013f, 0.25f);
					p.Worn();
					p.Stony(0x534d45, 0x978d7b, 0x35302a, 0.26f);
					return p;
				case TroddenBody:
					p.Trodden();
					p.Earthen(0x6f5a43, 0x3d2f22, 0x8b8375, 0.12f);
					return p;
				case MireBody:
					p.Mire();
					p.Muddy();
					return p;
				case SandBody:
					p.Rippled();
					p.Powdered(0.1f, 0.16f);
					return p;
				case DriftBody:
					p.Drifted();
					p.Powdered(0.05f, 0.34f);
					return p;
				case DustBody:
					p.Dusted();
					p.Powdered(0.2f, 0.12f);
					return p;
				case SwardBody:
					p.Tufted();
					p.Mossed();
					return p;
				default:
					return null;
			}
		}

		/// <summary>Feet have gone over the middle of every slab for a long time: it is dished and smooth, dirt lies in the joints.</summary>
		private void Worn()
		{
			float[] round = Against(Relief, 0.09f);
			Each((i, u, v) =>
			{
				float trod = Step(-0.3f, 0.35f, Rough(u, v, 2, 3, 0.5f, seed + 200));
				Relief[i] -= (stone[i] < 0f ? 0f : 0.35f * trod * Mathf.Max(0f, round[i])) + 0.004f * trod * Step(0f, 0.5f, Rough(u, v, 6, 3, 0.5f, seed + 201));
			});
		}

		/// <summary>Stones pressed into the ground, from the size of a fist down to grit. The most of a cell's width they take is <paramref name="most"/>.</summary>
		private float Pressed(float u, float v, int cells, int sizes, float often, float proud, int s, ref float which)
		{
			float top = float.MinValue;
			for (int size = 0; size < sizes; size++, cells = cells * 2 + 3)
			{
				float cell = Metres / cells;
				Cells(u, v, cells, cells, 0.9f, s + size, out float near, out float border, out uint h);
				// None is quite round.
				near += 0.085f * Rough(u, v, cells * 2 + 1, 2, 0.6f, s + 50 + size);
				float inside = Mathf.Min(border * cell - 0.002f, (0.2f + 0.24f * Unit(h, 4) - near) * cell);
				if (Unit(h, 3) > often || inside <= 0f)
				{
					continue;
				}
				float body = cell * (proud * (0.3f + Unit(h, 5)) + 0.2f * (Mathf.Sqrt(Mathf.Clamp01(inside / (cell * 0.2f))) - 0.6f));
				if (body > top)
				{
					top = body;
					which = 2f + Unit(h, 8);
				}
			}
			return top;
		}

		private void Trodden()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.01f * Rough(u, v, 9, 4, 0.6f, seed + 1), sv = v + 0.01f * Rough(u, v, 9, 4, 0.6f, seed + 2), which = 0.5f;
				float r = 0.03f * Rough(u, v, 3, 4, 0.5f, seed + 3) + 0.006f * (Crests(u, v, 19, 5, 0.65f, seed + 4) - 0.5f) + 0.0022f * Rough(u, v, 120, 2, 0.7f, seed + 5);
				float dry = Step(0.05f, 0.4f, Rough(u, v, 3, 3, 0.5f, seed + 6));
				r -= 0.006f * dry * Cracked(u, v, 0.12f, 0.01f);
				float there = Pressed(su, sv, 13, 4, 0.3f + 0.35f * Step(-0.2f, 0.4f, Rough(u, v, 4, 3, 0.55f, seed + 7)), 0.07f, seed + 10, ref which);
				float stoneTop = 0.03f * Rough(u, v, 3, 4, 0.5f, seed + 3) + there + (Crests(u, v, 40, 3, 0.6f, seed + 8) - 0.5f) * 0.002f;
				bool on = there > -1f && stoneTop > r;
				Relief[i] = on ? stoneTop : r;
				stone[i] = on ? which : 0.5f;
			});
		}

		private void Earthen(int dryEarth, int wetEarth, int grit, float gloss)
		{
			float[] fine = Against(Relief, 0.005f), broad = Against(Relief, 0.05f);
			Vector3 dry = Hex(dryEarth), wet = Hex(wetEarth), pebble = Hex(grit);
			Each((i, u, v) =>
			{
				float which = stone[i], tone = Mathf.Clamp01(0.55f + 0.6f * Rough(u, v, 3, 6, 0.62f, seed + 20) + 0.18f * Rough(u, v, 70, 3, 0.7f, seed + 21));
				Vector3 earth = Vector3.Lerp(wet, dry, tone), c = earth;
				if (which >= 2f)
				{
					float own = which - 2f;
					c = Vector3.Scale(pebble * (0.55f + 0.7f * own), new Vector3(1f + 0.12f * (Mathf.Repeat(own * 7.3f, 1f) - 0.5f), 1f, 1f - 0.14f * (Mathf.Repeat(own * 7.3f, 1f) - 0.5f)));
					// Earth is trodden into them as well.
					c = Vector3.Lerp(c, earth, 0.35f + 0.3f * Rough(u, v, 14, 4, 0.6f, seed + 22));
				}
				c = Vector3.Lerp(c, wet * 0.75f, Mathf.Clamp01(Mathf.Clamp01(-broad[i] / 0.02f) * 0.5f + Mathf.Clamp01(-fine[i] / 0.003f) * 0.5f));
				Colour[i] = c * (1f + 0.22f * Mathf.Clamp01(fine[i] / 0.003f));
				Gloss[i] = gloss + (which >= 2f ? 0.12f : 0f) + 0.1f * (1f - tone);
			});
		}

		/// <summary>Mud, trodden soft and part dried: water stands in its lowest places.</summary>
		private void Mire()
		{
			Each((i, u, v) =>
			{
				float wu = u + 0.03f * Rough(u, v, 5, 4, 0.55f, seed + 1), wv = v + 0.03f * Rough(u, v, 5, 4, 0.55f, seed + 2);
				float r = 0.05f * Rough(wu, wv, 4, 4, 0.52f, seed + 3) + 0.013f * Rough(wu, wv, 13, 3, 0.5f, seed + 4) + 0.005f * (Crests(u, v, 21, 4, 0.6f, seed + 5) - 0.5f);
				float which = 0f, there = Pressed(wu, wv, 17, 3, 0.16f, 0.03f, seed + 10, ref which), water = -0.019f;
				r = Mathf.Max(r, there > -1f ? r + Mathf.Max(0f, there) : r);
				stone[i] = r < water ? 3f : which >= 2f && there > 0f ? which - 2f : -1f;
				Relief[i] = Mathf.Max(r, water) + (r < water ? 0f : 0.0014f * Rough(u, v, 110, 2, 0.7f, seed + 6));
			});
		}

		private void Muddy()
		{
			float[] fine = Against(Relief, 0.006f), broad = Against(Relief, 0.05f);
			Vector3 dry = Hex(0x65503a), wet = Hex(0x2c2118), pebble = Hex(0x7a7162);
			Each((i, u, v) =>
			{
				float which = stone[i];
				if (which >= 3f)
				{
					Colour[i] = wet * (0.62f + 0.15f * Rough(u, v, 5, 4, 0.6f, seed + 23));
					Gloss[i] = 0.9f;
					return;
				}
				float high = Mathf.Clamp01(0.5f + broad[i] / 0.03f + 0.4f * Rough(u, v, 4, 5, 0.6f, seed + 20));
				Vector3 c = Vector3.Lerp(wet, which >= 0f ? pebble * (0.7f + 0.5f * which) : dry, high);
				Colour[i] = Vector3.Lerp(c, wet * 0.7f, 0.4f * Mathf.Clamp01(-fine[i] / 0.004f)) * (1f + 0.1f * Rough(u, v, 60, 3, 0.7f, seed + 21));
				Gloss[i] = Mathf.Lerp(0.72f, 0.16f, high);
			});
		}

		/// <summary>Sand as the wind left it, a few stones out of it.</summary>
		private void Rippled()
		{
			Each((i, u, v) =>
			{
				float bend = 0.55f * Rough(u, v, 2, 3, 0.5f, seed + 1) + 0.1f * Rough(u, v, 9, 3, 0.5f, seed + 2), at = (v + 0f) * 24f + u * 3f + bend * 3.4f, f = at - Mathf.Floor(at);
				float wave = f < 0.68f ? Ease(f / 0.68f) : 1f - Ease((f - 0.68f) / 0.32f), blown = Step(-0.45f, 0.2f, Rough(u, v, 3, 3, 0.5f, seed + 3)), which = 0f;
				float r = 0.03f * Rough(u, v, 2, 3, 0.5f, seed + 4) + wave * 0.013f * blown + 0.0016f * Rough(u, v, 150, 2, 0.7f, seed + 5);
				float there = Pressed(u, v, 15, 2, 0.05f, 0.1f, seed + 10, ref which);
				stone[i] = there > 0.004f ? which : 0.5f;
				Relief[i] = r + (there > 0.004f ? there : 0f);
			});
		}

		/// <summary>Snow: drifted, crusted where it thawed, grains on it.</summary>
		private void Drifted()
		{
			Each((i, u, v) =>
			{
				float wu = u + 0.05f * Rough(u, v, 3, 3, 0.5f, seed + 1), crust = Step(0.02f, 0.16f, Rough(wu, v, 3, 5, 5, 0.6f, seed + 2));
				Relief[i] = 0.055f * Rough(wu, v, 2, 3, 3, 0.5f, seed + 3) + 0.01f * crust + 0.004f * crust * (Crests(u, v, 23, 4, 0.6f, seed + 4) - 0.5f) + 0.0035f * Rough(u, v, 34, 4, 0.65f, seed + 5)
					- 0.012f * Step(0.42f, 0.6f, Rough(u, v, 9, 3, 0.5f, seed + 6));
				stone[i] = 0.5f + 0.3f * crust;
			});
		}

		/// <summary>Ash and fine dust, soft underfoot, clinker in it.</summary>
		private void Dusted()
		{
			Each((i, u, v) =>
			{
				float which = 0f, r = 0.03f * Rough(u, v, 3, 5, 0.52f, seed + 1) + 0.0055f * Rough(u, v, 26, 4, 0.66f, seed + 2) + 0.0018f * Rough(u, v, 130, 2, 0.7f, seed + 3);
				Cells(u, v, 13, 13, 1f, seed + 4, out float near, out _, out uint h);
				float hole = 0.12f + 0.24f * Unit(h, 1), rim = near / hole;
				r += Unit(h, 2) < 0.35f && rim < 1.7f ? hole * 0.035f * (rim < 1f ? 1.6f * rim * rim - 1f : 0.6f * (1.7f - rim) / 0.7f) : 0f;
				float there = Pressed(u, v, 19, 4, 0.2f, 0.1f, seed + 10, ref which);
				bool on = there > 0f;
				Relief[i] = r + (on ? there : 0f);
				stone[i] = on ? which : 0.5f;
			});
		}

		/// <summary>Sand, snow and ash: one colour that barely changes, darker in the hollows; the numbers are how much and how smooth.</summary>
		private void Powdered(float vary, float gloss)
		{
			float[] fine = Against(Relief, 0.006f), broad = Against(Relief, 0.06f);
			Each((i, u, v) =>
			{
				float which = stone[i], tone = 0.6f * (1f + vary * (1.3f * Rough(u, v, 3, 6, 0.6f, seed + 20) + 0.9f * Rough(u, v, 90, 3, 0.75f, seed + 21)));
				tone *= 1f - vary * 1.6f * Mathf.Clamp01(-broad[i] / 0.02f) + vary * 0.9f * Mathf.Clamp01(fine[i] / 0.004f);
				if (which >= 2f)
				{
					tone *= Mathf.Lerp(1f, 0.45f + 0.7f * (which - 2f), 0.75f);
				}
				float warm = vary * 0.35f * Rough(u, v, 4, 4, 0.55f, seed + 22);
				Colour[i] = new Vector3(tone * (1f + warm), tone, tone * (1f - warm));
				Gloss[i] = Mathf.Clamp01(gloss + 0.12f * Rough(u, v, 12, 4, 0.7f, seed + 23));
			});
		}

		/// <summary>Moss in cushions, bare earth between them.</summary>
		private void Tufted()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.02f * Rough(u, v, 11, 4, 0.6f, seed + 1), sv = v + 0.02f * Rough(u, v, 11, 4, 0.6f, seed + 2), top = 0f, which = 0.5f;
				int cells = 7;
				for (int size = 0; size < 3; size++, cells = cells * 2 + 1)
				{
					Cells(su, sv, cells, cells, 0.95f, seed + 10 + size, out float near, out float border, out uint h);
					// Each ends where the next one begins.
					float dome = Mathf.Min(1f - near * near / (0.3f + 0.35f * Unit(h, 1)), border * 3.2f), high = Metres / cells * 0.17f * (0.5f + Unit(h, 2)) * Mathf.Sqrt(Mathf.Max(0f, dome));
					if (high > top)
					{
						top = high;
						which = Unit(h, 8);
					}
				}
				float bare = Step(0.3f, 0.5f, Rough(u, v, 4, 5, 0.6f, seed + 3)), leaf = Rough(u, v, 95, 3, 0.75f, seed + 4);
				Relief[i] = (1f - bare) * (top + 0.007f * leaf + 0.004f * (Crests(u, v, 60, 3, 0.7f, seed + 5) - 0.5f)) + bare * (0.006f * Rough(u, v, 20, 4, 0.65f, seed + 6) - 0.004f);
				stone[i] = bare > 0.5f ? -1f : which;
				Gloss[i] = leaf;
			});
		}

		private void Mossed()
		{
			float[] fine = Against(Relief, 0.004f), broad = Against(Relief, 0.03f);
			Vector3 deep = Hex(0x1f2410), green = Hex(0x474f24), tip = Hex(0x7d7c3e), old = Hex(0x5f4b26), earth = Hex(0x33271b);
			Each((i, u, v) =>
			{
				float which = stone[i], leaf = Gloss[i], tone = Mathf.Clamp01(0.45f + 0.55f * leaf + broad[i] / 0.03f);
				Vector3 c = tone < 0.5f ? Vector3.Lerp(deep, green, tone * 2f) : Vector3.Lerp(green, tip, tone * 2f - 1f);
				c = Vector3.Lerp(c, old * (0.6f + 0.8f * tone), 0.75f * Step(0.1f, 0.5f, Rough(u, v, 5, 5, 0.6f, seed + 20) + (which - 0.5f) * 0.35f));
				c = which < 0f ? earth * (1f + 0.4f * Rough(u, v, 50, 3, 0.7f, seed + 21)) : c;
				Colour[i] = Vector3.Lerp(c, deep * 0.6f, 0.6f * Mathf.Clamp01(-fine[i] / 0.004f));
				Gloss[i] = 0.12f;
			});
		}
	}
}
#endif
