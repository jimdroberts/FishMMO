#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The rest of what a dungeon is made of: living rock, ice and earth, and what people make of clay, logs and bones.
	public sealed partial class KitPaint
	{
		/// <summary>Split along its bed: thin steps instead of the marks of a chisel.</summary>
		private bool cleft;

		// ── Living rock ───────────────────────────────────────────────

		/// <summary>One size of break: flat faces that each lean their own way, with sharp steps between them.</summary>
		private static float Facets(float u, float v, int across, int up, float lean, float step, int s)
		{
			float x = u * across, y = v * up, best = float.MaxValue, bx = 0f, by = 0f;
			int ci = Mathf.FloorToInt(x), cj = Mathf.FloorToInt(y);
			uint which = 0u;
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					uint h = Hash(Wrap(ci + i, across), Wrap(cj + j, up), s);
					float px = x - (ci + i + Unit(h, 1)), py = y - (cj + j + Unit(h, 2)), d = Mathf.Abs(px) + Mathf.Abs(py) + 0.4f * Mathf.Max(Mathf.Abs(px), Mathf.Abs(py));
					if (d < best)
					{
						best = d;
						bx = px;
						by = py;
						which = h;
					}
				}
			}
			float a = Unit(which, 5) * Mathf.PI * 2f;
			return (Unit(which, 6) - 0.5f) * step + (Mathf.Cos(a) * bx + Mathf.Sin(a) * by) * lean;
		}

		/// <summary>
		/// One size of break as a hammer or the frost leaves it: faces that each lean their own way and run into one another, so that
		/// they meet in edges that stand out and nowhere in a joint. In metres; <paramref name="lean"/> is how far one leans across itself.
		/// </summary>
		private static float Broken(float u, float v, int across, int up, float lean, int s)
		{
			float x = u * across, y = v * up, least = float.MaxValue;
			int ci = Mathf.FloorToInt(x), cj = Mathf.FloorToInt(y);
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					uint h = Hash(Wrap(ci + i, across), Wrap(cj + j, up), s);
					float px = x - (ci + i + Unit(h, 1)), py = y - (cj + j + Unit(h, 2)), a = Unit(h, 5) * Mathf.PI * 2f, own = 0.6f + 1.3f * Unit(h, 7);
					least = Mathf.Min(least, 0.9f * Unit(h, 6) + own * (Mathf.Cos(a) * px + Mathf.Sin(a) * py) + 0.95f * (px * px + py * py));
				}
			}
			return (least - 0.35f) * lean;
		}

		/// <summary>Rock as it broke: large faces, smaller ones on them, and the grain of the break over all.</summary>
		private void Crag()
		{
			Each((i, u, v) =>
			{
				float wu = u + 0.035f * Rough(u, v, 4, 7, 0.6f, seed + 1), wv = v + 0.035f * Rough(u, v, 4, 7, 0.6f, seed + 2);
				float sound = Step(-0.25f, 0.35f, Rough(u, v, 3, 3, 0.55f, seed + 38));
				float r = Broken(wu, wv, 3, 4, 0.09f, seed + 30) + Broken(wu, wv, 7, 9, 0.042f, seed + 31) + Broken(wu, wv, 18, 23, 0.0115f, seed + 32) * (1.2f - 0.6f * sound) + Broken(u, v, 47, 61, 0.0058f, seed + 36) * (1.3f - 0.8f * sound);
				r += Rough(u, v, 3, 5, 0.55f, seed + 34) * 0.04f + Rough(u, v, 41, 5, 0.72f, seed + 37) * 0.0045f + Rough(u, v, 130, 2, 0.7f, seed + 35) * 0.0016f;
				r -= 0.013f * Cracked(u, v, 0.02f, 0.008f) + 0.004f * Step(0.34f, 0.6f, Rough(u, v, 48, 3, 0.65f, seed + 36));
				Relief[i] = r;
				stone[i] = 0.5f + 0.2f * Rough(wu, wv, 5, 3, 0.5f, seed + 40);
			});
		}

		/// <summary>Rock laid down in beds: hard ones stand out as ledges, soft ones are eaten back, and all of it has broken.</summary>
		private void Beds(int beds)
		{
			Each((i, u, v) =>
			{
				float sv = v + 0.03f * Rough(u, v, 2, 4, 0.5f, seed + 1) + 0.012f * Rough(u, v, 11, 6, 0.66f, seed + 6), at = sv * beds + 0.35f * Rough(u, v, 3, 2, 2, 0.5f, seed + 3);
				int bed = Mathf.FloorToInt(at);
				float Seam(int k) => k + (Unit(Hash(Wrap(k, beds), 5, seed)) - 0.5f) * 0.9f;
				if (at < Seam(bed))
				{
					bed--;
				}
				else if (at >= Seam(bed + 1))
				{
					bed++;
				}
				float low = Seam(bed), thick = Seam(bed + 1) - low, up = (at - low) / thick, high = thick * Metres / beds;
				float Hard(int k) => Unit(Hash(Wrap(k, beds), 6, seed), 3);
				float hard = Hard(bed), under = Hard(bed - 1), over = Hard(bed + 1);
				// A ledge breaks off here and there; between two like beds nothing is to be seen of the seam.
				float worn = Step(-0.3f, 0.25f, Rough(u, v, 5, 4, 5, 0.6f, seed + 5 + Wrap(bed, beds))), stands = (hard - 0.5f) * (0.03f + 0.085f * worn);
				float foot = up * high, head = (1f - up) * high, edge = 0f;
				edge += Mathf.Max(0f, hard - under) * Mathf.Clamp01(1f - foot / 0.05f) * Mathf.Clamp01(1f - foot / 0.05f);
				edge += Mathf.Max(0f, hard - over) * Mathf.Clamp01(1f - head / 0.09f) * Mathf.Clamp01(1f - head / 0.09f);
				float wu = u + 0.03f * Rough(u, v, 4, 6, 0.6f, seed + 2), leaf = Rough(u, v, 5, 60, 3, 0.65f, seed + 40 + Wrap(bed, beds));
				float r = stands - edge * (0.015f + 0.05f * worn) + leaf * (0.0045f - 0.003f * hard);
				r += Broken(wu, sv, 4, 6, 0.06f, seed + 30) + Broken(wu, sv, 8, 15, 0.034f, seed + 31) + Broken(wu, sv, 19, 35, 0.0085f, seed + 32) + Broken(u, sv, 45, 79, 0.0036f, seed + 36) + Rough(u, v, 3, 5, 0.55f, seed + 34) * 0.03f;
				r += Rough(u, v, 41, 5, 0.72f, seed + 37) * 0.004f + Rough(u, v, 120, 2, 0.7f, seed + 35) * 0.0013f - 0.007f * Cracked(u, v, -0.05f, 0.006f);
				Relief[i] = r;
				stone[i] = 0.3f + 0.4f * hard + 0.1f * leaf + 0.12f * Rough(wu, sv, 5, 3, 0.5f, seed + 41);
			});
		}

		/// <summary>Stones of every size held in a fine ground.</summary>
		private void Rubbly()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.012f * Rough(u, v, 9, 4, 0.6f, seed + 1), sv = v + 0.012f * Rough(u, v, 9, 4, 0.6f, seed + 2);
				float ground = 0.012f * Rough(u, v, 6, 4, 0.55f, seed + 3) + 0.0045f * Rough(u, v, 60, 3, 0.7f, seed + 4), r = ground, which = 0.32f;
				int cells = 7;
				for (int size = 0; size < 3; size++, cells = cells * 2 + 3)
				{
					float cell = Metres / cells;
					Cells(su, sv, cells, cells, 0.9f, seed + 10 + size, out float near, out float border, out uint h);
					if (Unit(h, 3) < 0.28f)
					{
						continue;
					}
					float inside = Mathf.Min(border * cell - 0.004f, (0.24f + 0.26f * Unit(h, 4) - near) * cell);
					if (inside > 0f)
					{
						float body = cell * (0.02f + 0.1f * Unit(h, 5)) + cell * 0.34f * (Mathf.Sqrt(Mathf.Clamp01(inside / (cell * 0.24f))) - 0.5f) + (Crests(u, v, 21, 4, 0.6f, seed + 20) - 0.5f) * 0.007f;
						if (body > r)
						{
							r = body;
							which = Unit(h, 8);
						}
					}
				}
				Relief[i] = r;
				stone[i] = which;
			});
		}

		/// <summary>Ice that has melted and frozen again: shallow scoops, cracks healed white, air in it.</summary>
		private void Glacier()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.03f * Rough(u, v, 4, 3, 0.5f, seed + 1), sv = v + 0.03f * Rough(u, v, 4, 3, 0.5f, seed + 2);
				Cells(su, sv, 7, 9, 0.85f, seed + 3, out float near, out _, out uint h);
				Relief[i] = near * near * 0.03f + Rough(u, v, 3, 3, 0.5f, seed + 4) * 0.03f + Rough(u, v, 17, 3, 0.5f, seed + 5) * 0.004f + (Unit(h, 5) - 0.5f) * 0.004f - 0.01f * Cracked(u, v, 0.02f, 0.007f);
				stone[i] = Unit(h, 8);
			});
		}

		/// <summary>Cut blocks of it.</summary>
		private void IceBlocks()
		{
			polished = true;
			Courses(4, 2, 3, 0.012f, 0.02f, 0.035f, 0.012f, 0f);
			Each((i, u, v) => Relief[i] += stone[i] < 0f ? 0f : Rough(u, v, 6, 3, 0.5f, seed + 70) * 0.007f + Rough(u, v, 24, 2, 0.5f, seed + 71) * 0.0016f);
		}

		private void Icy(bool cut)
		{
			float[] fine = Against(Relief, 0.01f), broad = Against(Relief, 0.05f);
			Vector3 deep = Hex(0x3f7f9e), clear = Hex(0x8fc0d4), white = Hex(0xe6eff2);
			Each((i, u, v) =>
			{
				float which = Mathf.Max(0f, stone[i]);
				int own = seed + 60 + (cut ? (int)(which * 6.99f) * 13 : 0);
				float wu = u + 0.08f * Rough(u, v, 3, 4, 0.55f, own), wv = v + 0.08f * Rough(u, v, 3, 4, 0.55f, own + 1);
				float depth = Mathf.Clamp01(0.5f + 0.75f * Rough(wu, wv, 3, 5, 5, 0.55f, own + 2) + (cut ? (which - 0.5f) * 0.4f : 0f));
				Vector3 c = Vector3.Lerp(deep, clear, depth);
				// Sheets of old cracks, seen on edge and aslant.
				float sheet = Mathf.Clamp01(1f - Mathf.Abs(Noise(wu, wv, 4, 3, own + 3)) * 15f) * Step(-0.2f, 0.4f, Rough(u, v, 6, 3, 0.55f, own + 4)), hair = Mathf.Clamp01(1f - Mathf.Abs(Noise(wu + 0.4f, wv, 9, 8, own + 5)) * 24f);
				Cells(u, v, 70, 52, 1f, seed + 6, out float near, out _, out uint h);
				float bubble = Step(0.24f, 0.1f, near + 0.2f * Unit(h, 1)) * Step(0.05f, 0.4f, Rough(wu, wv, 4, 9, 3, 0.55f, own + 7));
				float edge = Mathf.Clamp01(fine[i] / 0.004f), hollow = Mathf.Clamp01(-broad[i] / 0.014f);
				float frost = Mathf.Clamp01(0.75f * edge + 0.85f * hollow + (stone[i] < 0f ? 1f : 0f) + 0.6f * Step(0.15f, 0.55f, Rough(u, v, 5, 6, 0.62f, seed + 8)));
				c = Vector3.Lerp(c, white, Mathf.Clamp01(sheet * 0.55f + hair * 0.3f + bubble * 0.6f));
				Colour[i] = Vector3.Lerp(c, white * (0.93f + 0.07f * Rough(u, v, 80, 2, 0.6f, seed + 9)), frost * 0.8f);
				Gloss[i] = Mathf.Lerp(0.86f, 0.34f, frost);
			});
		}

		// ── Clay, earth, logs and bones ───────────────────────────────

		/// <summary>A coat laid by hand over what the relief holds already, come away here and there.</summary>
		private void Coat(float thick, float bare, float cracks)
		{
			var under = (float[])Relief.Clone();
			Each((i, u, v) =>
			{
				float where = Rough(u, v, 3, 6, 0.58f, seed + 100), off = bare - where;
				float edge = Step(0f, 0.035f, off);
				// The sweep of a trowel, and what the hand left between two of them.
				float lean = Rough(u, v, 4, 2, 0.5f, seed + 101), sweep = Rough(u + 0.1f * lean, v + 0.05f * lean, 6, 34, 3, 0.55f, seed + 102);
				float coat = thick + Rough(u, v, 4, 3, 0.5f, seed + 103) * 0.01f + sweep * 0.0022f + (Crests(u, v, 30, 4, 0.66f, seed + 104) - 0.5f) * 0.0022f - 0.007f * Cracked(u, v, cracks, 0.007f);
				// Where it is about to go it stands off the wall.
				coat += 0.003f * Step(0.12f, 0f, off) * edge;
				Relief[i] = Mathf.Lerp(under[i], Mathf.Max(under[i], coat), edge);
				stone[i] = edge > 0.5f ? 2f + Mathf.Clamp01(off) : stone[i];
			});
		}

		/// <summary>Colours a coat and the courses under it.</summary>
		private void Plastered(int coat, int stain, int dark, int light, int dirt, float straw)
		{
			var which = (float[])stone.Clone();
			for (int i = 0; i < stone.Length; i++)
			{
				stone[i] = stone[i] >= 2f ? 0.5f : stone[i];
			}
			Stony(dark, light, dirt, 0.14f);
			Vector3 own = Hex(coat), foul = Hex(stain), soil = Hex(dirt);
			float[] fine = Against(Relief, 0.004f), broad = Against(Relief, 0.03f);
			Each((i, u, v) =>
			{
				if (which[i] < 2f)
				{
					return;
				}
				float cloud = Rough(u, v, 3, 6, 0.6f, seed + 110), run = Step(0.05f, 0.5f, Rough(u, v, 22, 2, 4, 0.55f, seed + 111)) * Step(-0.25f, 0.35f, Rough(u, v, 3, 3, 0.5f, seed + 112));
				Vector3 c = Vector3.Lerp(own, foul, Mathf.Clamp01(0.22f + 0.6f * cloud + 0.45f * run)) * (1f + 0.07f * Rough(u, v, 70, 3, 0.7f, seed + 113));
				if (straw > 0f)
				{
					// Chopped straw lies in it every way.
					float there = 0f;
					for (int k = 0; k < 9; k++)
					{
						int across = Mathf.FloorToInt(u * 34f) + k % 3 - 1, up = Mathf.FloorToInt(v * 34f) + k / 3 - 1;
						uint h = Hash(Wrap(across, 34), Wrap(up, 34), seed + 114);
						float a = Unit(h, 1) * Mathf.PI, x = u * 34f - across - Unit(h, 2), y = v * 34f - up - Unit(h, 3), size = 0.25f + 0.5f * Unit(h, 4);
						if (Unit(h, 5) < 0.55f)
						{
							there = Mathf.Max(there, Step(0.05f, 0.02f, Mathf.Abs(-Mathf.Sin(a) * x + Mathf.Cos(a) * y)) * Step(size, size - 0.1f, Mathf.Abs(Mathf.Cos(a) * x + Mathf.Sin(a) * y)) * (0.4f + 0.6f * Unit(h, 6)));
						}
					}
					c = Vector3.Lerp(c, Hex(0xc2a266), straw * there);
				}
				c = Vector3.Lerp(c, soil, Mathf.Clamp01(Mathf.Clamp01(-fine[i] / 0.0025f) * 0.6f + Mathf.Clamp01(-broad[i] / 0.012f) * 0.3f));
				Colour[i] = c * (1f + 0.16f * Mathf.Clamp01(fine[i] / 0.002f));
				Gloss[i] = 0.2f;
			});
		}

		/// <summary>A cut bank: clods, small stones and roots.</summary>
		private void Dug()
		{
			Each((i, u, v) =>
			{
				float r = Rough(u, v, 4, 3, 0.5f, seed + 1) * 0.045f + (Crests(u, v, 9, 6, 0.64f, seed + 2) - 0.5f) * 0.034f + Rough(u, v, 90, 3, 0.7f, seed + 3) * 0.0035f, which = 0.5f;
				Cells(u + 0.01f * Rough(u, v, 12, 3, 0.5f, seed + 4), v, 17, 17, 0.95f, seed + 5, out float near, out _, out uint h);
				float inside = (Unit(h, 1) - 0.62f) * 0.9f - near;
				if (inside > 0f)
				{
					r += 0.012f + 0.03f * Mathf.Sqrt(Mathf.Clamp01(inside / 0.16f));
					which = 2f + Unit(h, 2);
				}
				float wu = u + 0.05f * Rough(u, v, 5, 4, 0.55f, seed + 6), wv = v + 0.05f * Rough(u, v, 5, 4, 0.55f, seed + 7);
				float root = 1f - Mathf.Abs(Noise(wu, wv, 4, 2, seed + 8)) * 34f / (0.6f + 0.8f * Step(-0.4f, 0.5f, Rough(u, v, 3, 2, 0.5f, seed + 9)));
				root = root > 0f && Rough(u, v, 3, 2, 0.5f, seed + 10) > 0.02f ? root : 0f;
				if (root > 0f)
				{
					r += 0.018f * Mathf.Sqrt(root);
					which = 4f;
				}
				Relief[i] = r;
				stone[i] = which;
			});
		}

		private void Soiled()
		{
			float[] fine = Against(Relief, 0.006f), broad = Against(Relief, 0.05f);
			Vector3 dry = Hex(0x7a5c40), wet = Hex(0x33241a), pebble = Hex(0x8c8478), root = Hex(0x6b5138);
			Each((i, u, v) =>
			{
				float which = stone[i], tone = 0.5f + 0.5f * Rough(u, v, 3, 6, 0.62f, seed + 20) + 0.2f * Rough(u, v, 60, 3, 0.7f, seed + 21);
				Vector3 c = which >= 4f ? root * (0.8f + 0.3f * Rough(u, v, 40, 3, 0.6f, seed + 22)) : which >= 2f ? pebble * (0.6f + 0.6f * (which - 2f)) : Vector3.Lerp(wet, dry, Mathf.Clamp01(tone));
				c = Vector3.Lerp(c, wet * 0.7f, Mathf.Clamp01(Mathf.Clamp01(-broad[i] / 0.03f) * 0.65f + Mathf.Clamp01(-fine[i] / 0.005f) * 0.45f));
				Colour[i] = c * (1f + 0.25f * Mathf.Clamp01(fine[i] / 0.004f));
				Gloss[i] = which >= 2f ? 0.24f : 0.1f + 0.1f * (1f - Mathf.Clamp01(tone));
			});
		}

		/// <summary>Whole trunks laid on one another, peeled and split by the weather, clay and moss in the seams.</summary>
		private void Logs(int logs)
		{
			float wide = Metres / logs;
			Each((i, u, v) =>
			{
				float sv = v + (0.008f * Rough(u, v, 2, logs, 2, 0.5f, seed + 1) + 0.0016f * Rough(u, v, 14, 50, 2, 0.5f, seed + 2)) / Metres;
				int log = Mathf.FloorToInt(sv * logs);
				float y = (sv * logs - log - 0.5f) * wide;
				uint h = Hash(Wrap(log, logs), 3, seed);
				float half = wide * (0.5f - 0.03f - 0.03f * Unit(h, 1)), t = y / half, round = 1f - t * t;
				float ku = (u - Unit(h, 4)) - Mathf.Round(u - Unit(h, 4)), kv = y - (Unit(h, 5) - 0.5f) * wide * 0.4f;
				ku *= Metres;
				float knot = Mathf.Exp(-(ku * ku * 160f + kv * kv * 420f)), fibre = Rough(u, v, 6, 170, 3, 0.62f, seed + 40);
				float bend = Rough(u, v, 3, logs * 2, 3, 0.5f, seed + 20) * 0.5f + knot * 1.4f, line = (Mathf.Asin(Mathf.Clamp(t, -1f, 1f)) + bend * 0.3f) * (7f + 3f * Unit(h, 7));
				float ring = Mathf.Abs(line - Mathf.Floor(line) - 0.5f) * 2f;
				// Long splits from drying, never the whole length.
				float drift = 0.02f * Rough(u, v, 5, 3, 3, 0.55f, seed + 42), check = 0f;
				for (int k = 0; k < 2; k++)
				{
					float where = (Unit(h, 10 + k) - 0.5f) * wide * 0.62f, from = u - Unit(h, 12 + k);
					from = Mathf.Abs(from - Mathf.Round(from));
					check = Mathf.Max(check, (1f - Step(0f, 0.0055f, Mathf.Abs(y - where - drift))) * Step(0.36f, 0.12f, from));
				}
				float clay = -0.03f + 0.006f * Rough(u, v, 26, 4, 0.6f, seed + 43);
				float body = round <= 0f ? -1f : -0.055f + 0.075f * Mathf.Sqrt(round) - ring * ring * 0.0022f + fibre * 0.0022f + knot * 0.008f - check * 0.02f + 0.006f * Rough(u, v, 5, 14, 3, 0.5f, seed + 44);
				bool on = body > clay;
				Relief[i] = on ? body : clay;
				stone[i] = on ? Unit(h, 11) : -1f;
				Gloss[i] = Mathf.Clamp01(0.5f * ring * ring + 0.4f * (0.5f - fibre) + 0.7f * knot + check);
			});
		}

		/// <summary>The bark of a very old tree: long plates that run up it, split across here and there, with deep furrows between them.</summary>
		private void Furrowed()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.035f * Rough(u, v, 3, 4, 3, 0.55f, seed + 1) + 0.008f * Rough(u, v, 14, 9, 3, 0.55f, seed + 2), sv = v + 0.05f * Rough(u, v, 9, 3, 2, 0.5f, seed + 3);
				Cells(su, sv, 11, 3, 0.9f, seed + 4, out float near, out float border, out uint h);
				float inside = border - 0.07f - 0.05f * Unit(h, 1), plate = Mathf.Sqrt(Mathf.Clamp01(inside / 0.3f));
				// Each plate is made of flakes laid one over the other.
				Cells(su + 0.01f * Rough(u, v, 20, 14, 2, 0.5f, seed + 5), sv, 26, 13, 0.9f, seed + 6, out _, out float split, out uint flake);
				float leaf = Unit(flake, 2) * 0.009f - 0.006f * (1f - Mathf.Clamp01(split / 0.09f)), fibre = Rough(u, v, 110, 9, 3, 0.6f, seed + 7);
				Relief[i] = -0.05f + plate * (0.05f + 0.014f * Unit(h, 3)) + leaf * plate + 0.0028f * fibre + 0.006f * Rough(u, v, 7, 3, 3, 0.55f, seed + 8);
				stone[i] = Mathf.Lerp(Unit(h, 5), Unit(flake, 4), 0.55f);
			});
		}

		/// <summary>The stem of a mushroom: long fibres in bundles, parted here and there.</summary>
		private void Fibrous()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.02f * Rough(u, v, 3, 3, 3, 0.55f, seed + 1), sv = v + 0.04f * Rough(u, v, 7, 2, 2, 0.5f, seed + 2);
				Cells(su, sv, 15, 2, 0.95f, seed + 3, out _, out float border, out uint h);
				float bundle = Mathf.Sqrt(Mathf.Clamp01(border / 0.35f)), fibre = Rough(su, sv, 90, 4, 3, 0.62f, seed + 4);
				float split = Step(0.3f, 0.5f, Rough(su, sv, 26, 3, 3, 0.5f, seed + 5));
				Relief[i] = bundle * (0.012f + 0.01f * Unit(h, 1)) + 0.0032f * fibre - 0.014f * split + 0.01f * Rough(u, v, 4, 3, 3, 0.5f, seed + 6);
				stone[i] = Mathf.Lerp(Unit(h, 2), 0.5f + 0.5f * fibre, 0.4f);
			});
		}

		/// <summary>The skin of a cap: smooth, and on it what the veil left, in torn scales.</summary>
		private void Scaled()
		{
			Each((i, u, v) =>
			{
				float su = u + 0.02f * Rough(u, v, 9, 4, 0.6f, seed + 1), sv = v + 0.02f * Rough(u, v, 9, 4, 0.6f, seed + 2);
				Cells(su, sv, 8, 8, 1f, seed + 3, out float near, out _, out uint h);
				float inside = 0.1f + 0.3f * Unit(h, 1) * Unit(h, 2) - near, on = Step(0f, 0.03f, inside);
				Relief[i] = 0.008f * Rough(u, v, 4, 4, 0.55f, seed + 4) + 0.0016f * Rough(u, v, 60, 6, 3, 0.6f, seed + 5) + on * (0.006f + 0.012f * Mathf.Sqrt(Mathf.Clamp01(inside / 0.2f)) + 0.005f * Rough(u, v, 30, 3, 0.6f, seed + 6));
				stone[i] = on;
			});
		}

		/// <summary>Long bones laid close, some along and some across, dust between them.</summary>
		private void Bones()
		{
			float dust = -0.03f;
			Each((i, u, v) =>
			{
				float r = dust + 0.006f * Rough(u, v, 30, 3, 0.6f, seed + 1), which = -1f;
				for (int way = 0; way < 3; way++)
				{
					float a = way == 1 ? v : u, b = way == 1 ? u : v;
					if (way > 0 && Rough(u, v, 4, 2, 0.5f, seed + 2 + way) < 0.04f)
					{
						continue;
					}
					const int Rows = 19;
					float at = (b + 0.006f * Rough(a, b, 5, 3, 2, 0.5f, seed + 5 + way)) * Rows + way * 0.37f;
					int row = Mathf.FloorToInt(at);
					uint rh = Hash(Wrap(row, Rows), way, seed + 7);
					int many = 3 + (int)(Unit(rh, 1) * 1.99f);
					float along = a * many + Unit(rh, 2);
					int bone = Mathf.FloorToInt(along);
					uint h = Hash(Wrap(bone, many), Wrap(row, Rows), seed + 8 + way);
					if (way > 0 && Unit(h, 6) < 0.3f)
					{
						continue;
					}
					float length = Metres / many, x = (along - bone - 0.5f) * length, y = (at - row - 0.5f + (Unit(h, 3) - 0.5f) * 0.25f) * Metres / Rows;
					float half = length * (0.38f + 0.1f * Unit(h, 4)), end = Mathf.Abs(x) - half, thin = 0.013f + 0.007f * Unit(h, 5);
					// Two knuckles at each end.
					float knuckle = Mathf.Sqrt((end + 0.02f) * (end + 0.02f) + (Mathf.Abs(y) - 0.014f) * (Mathf.Abs(y) - 0.014f));
					float shaft = end < 0f ? thin * (1f + 0.7f * Step(0.1f, 0f, -end)) - Mathf.Abs(y) : -1f, ball = 0.021f - knuckle, deep = -1f;
					if (shaft > 0f)
					{
						deep = Mathf.Sqrt(shaft * (2f * thin - Mathf.Min(shaft, thin)));
					}
					if (ball > 0f)
					{
						deep = Mathf.Max(deep, Mathf.Sqrt(ball * (0.042f - ball)));
					}
					if (deep > 0f)
					{
						float body = dust + 0.004f + way * 0.011f + deep * 1.1f + Rough(a, b, 14, 90, 2, 0.6f, seed + 9) * 0.0012f - 0.003f * Step(0.3f, 0.55f, Rough(u, v, 60, 3, 0.65f, seed + 10));
						if (body > r)
						{
							r = body;
							which = Unit(h, 8);
						}
					}
				}
				Relief[i] = r;
				stone[i] = which;
			});
		}

		/// <summary>One bone, looked at closely: smooth, with pores and the fine cracks of age.</summary>
		private void Ivory()
		{
			polished = true;
			Each((i, u, v) =>
			{
				float pore = Step(0.28f, 0.5f, Rough(u, v, 30, 90, 2, 0.6f, seed + 1) + 0.25f * Rough(u, v, 4, 3, 0.5f, seed + 2));
				Relief[i] = Rough(u, v, 4, 9, 3, 0.5f, seed + 3) * 0.008f + Rough(u, v, 9, 70, 3, 0.6f, seed + 4) * 0.0016f - pore * 0.0028f - 0.005f * Cracked(u, v, 0.03f, 0.006f);
				stone[i] = 0.5f + 0.3f * Rough(u, v, 2, 2, 0.5f, seed + 5);
			});
		}

		private void Boned()
		{
			float[] fine = Against(Relief, 0.005f), broad = Against(Relief, 0.025f);
			Vector3 pale = Hex(0xd2c5a4), old = Hex(0x9a7f55), dust = Hex(0x3b2f22);
			Each((i, u, v) =>
			{
				float which = stone[i], stain = Mathf.Clamp01(0.35f + 0.7f * Rough(u, v, 5, 5, 0.6f, seed + 20) + (which < 0f ? 0f : (which - 0.5f) * 0.6f));
				Vector3 c = which < 0f ? dust * (0.8f + 0.5f * Rough(u, v, 40, 3, 0.7f, seed + 21)) : Vector3.Lerp(pale, old, stain);
				c = Vector3.Lerp(c, dust, Mathf.Clamp01(Mathf.Clamp01(-broad[i] / 0.012f) * 0.55f + Mathf.Clamp01(-fine[i] / 0.0025f) * 0.55f));
				Colour[i] = c * (1f + 0.14f * Mathf.Clamp01(fine[i] / 0.002f));
				Gloss[i] = which < 0f ? 0.08f : 0.42f - 0.2f * stain;
			});
		}
	}
}
#endif
