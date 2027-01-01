#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Paints the surfaces kits are built of. Every one is shaped first, as a relief in metres: blocks that sit a little proud or
	/// askew, broken corners, cracks, tool marks, pits. Bumps, hollows, gloss and colour are then all read off that one relief, so
	/// dirt lies where dirt would and only what stands out is worn. Nothing of any light or shadow is in the colour.
	/// Repeats on both sides, and is the same for the same name on every machine.
	/// </summary>
	public sealed partial class KitPaint
	{
		public readonly int Side;
		/// <summary>Metres one repeat covers.</summary>
		public readonly float Metres;
		/// <summary>The relief in metres, a row after another from the foot up.</summary>
		public readonly float[] Relief;
		/// <summary>The colour as light, and how smooth.</summary>
		public readonly Vector3[] Colour;
		public readonly float[] Gloss;
		/// <summary>Stands for "which stone": a number of its own for each, 0..1.</summary>
		private readonly float[] stone;
		/// <summary>How much of what one sees is bare metal; null for what is none.</summary>
		private float[] metal;
		private readonly int seed;
		/// <summary>Rubbed smooth: no strokes and no pits.</summary>
		private bool polished;

		private KitPaint(int side, float metres, int seed)
		{
			Side = side;
			Metres = metres;
			this.seed = seed;
			Relief = new float[side * side];
			Colour = new Vector3[side * side];
			Gloss = new float[side * side];
			stone = new float[side * side];
		}

		// ── Chance that repeats ───────────────────────────────────────

		private static uint Mix(uint h)
		{
			h ^= h >> 16;
			h *= 0x7feb352du;
			h ^= h >> 15;
			h *= 0x846ca68bu;
			return h ^ h >> 16;
		}

		private static uint Hash(int x, int y, int s) => Mix(unchecked((uint)x * 0x9e3779b1u ^ Mix((uint)y * 0x85ebca77u ^ Mix((uint)s * 0xc2b2ae3du + 0x27d4eb2fu))));

		private static float Unit(uint h) => (h >> 8) * (1f / 16777216f);

		/// <summary>One of several even numbers that belong to the same thing.</summary>
		private static float Unit(uint h, int which) => Unit(Mix(h + (uint)which * 0x9e3779b9u));

		private static int Wrap(int i, int n) => (i % n + n) % n;

		private static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

		private static float Slope(uint h, float x, float y)
		{
			float a = Unit(h) * (Mathf.PI * 2f);
			return Mathf.Cos(a) * x + Mathf.Sin(a) * y;
		}

		/// <summary>Smooth chance, about -1..1, that repeats after so many cells each way.</summary>
		private static float Noise(float u, float v, int across, int up, int s)
		{
			float x = u * across, y = v * up;
			int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
			float fx = x - i, fy = y - j, ex = Ease(fx), ey = Ease(fy);
			int i0 = Wrap(i, across), i1 = Wrap(i + 1, across), j0 = Wrap(j, up), j1 = Wrap(j + 1, up);
			float low = Mathf.Lerp(Slope(Hash(i0, j0, s), fx, fy), Slope(Hash(i1, j0, s), fx - 1f, fy), ex);
			float high = Mathf.Lerp(Slope(Hash(i0, j1, s), fx, fy - 1f), Slope(Hash(i1, j1, s), fx - 1f, fy - 1f), ex);
			return Mathf.Lerp(low, high, ey) * 1.5f;
		}

		private static float Rough(float u, float v, int across, int up, int octaves, float keep, int s)
		{
			float sum = 0f, size = 1f, all = 0f;
			// Never just twice as many: cells that lie on one another would show as a weave.
			for (int o = 0; o < octaves; o++, across = across * 2 + 1, up = up * 2 + 1, size *= keep)
			{
				sum += Noise(u, v, across, up, s + o * 131) * size;
				all += size;
			}
			return sum / all;
		}

		private static float Rough(float u, float v, int cells, int octaves, float keep, int s) => Rough(u, v, cells, cells, octaves, keep, s);

		/// <summary>Sharp crests, 0..1: what a break in stone looks like.</summary>
		private static float Crests(float u, float v, int cells, int octaves, float keep, int s)
		{
			float sum = 0f, size = 1f, all = 0f;
			for (int o = 0; o < octaves; o++, cells = cells * 2 + 1, size *= keep)
			{
				float r = 1f - Mathf.Abs(Noise(u, v, cells, cells, s + o * 131));
				sum += r * r * size;
				all += size;
			}
			return sum / all;
		}

		/// <summary>The nearest of many scattered points: how far it is and how far the border with the next one, in cells, and which.</summary>
		private static void Cells(float u, float v, int across, int up, float stray, int s, out float near, out float border, out uint which)
		{
			float x = u * across, y = v * up;
			int ci = Mathf.FloorToInt(x), cj = Mathf.FloorToInt(y);
			float best = float.MaxValue, bx = 0f, by = 0f;
			which = 0u;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					uint h = Hash(Wrap(ci + i, across), Wrap(cj + j, up), s);
					float px = ci + i + 0.5f + (Unit(h, 1) - 0.5f) * stray - x, py = cj + j + 0.5f + (Unit(h, 2) - 0.5f) * stray - y, d = px * px + py * py;
					if (d < best)
					{
						best = d;
						bx = px;
						by = py;
						which = h;
					}
				}
			}
			border = float.MaxValue;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					uint h = Hash(Wrap(ci + i, across), Wrap(cj + j, up), s);
					float px = ci + i + 0.5f + (Unit(h, 1) - 0.5f) * stray - x, py = cj + j + 0.5f + (Unit(h, 2) - 0.5f) * stray - y;
					float ox = px - bx, oy = py - by, l = Mathf.Sqrt(ox * ox + oy * oy);
					if (l > 1e-4f)
					{
						border = Mathf.Min(border, ((bx + px) * 0.5f * ox + (by + py) * 0.5f * oy) / l);
					}
				}
			}
			near = Mathf.Sqrt(best);
		}

		private static float Step(float from, float to, float x)
		{
			float t = Mathf.Clamp01((x - from) / (to - from));
			return t * t * (3f - 2f * t);
		}

		private static float Light(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

		private static Vector3 Hex(int rgb) => new Vector3(Light((rgb >> 16 & 255) / 255f), Light((rgb >> 8 & 255) / 255f), Light((rgb & 255) / 255f));

		private void Each(Action<int, float, float> of)
		{
			Parallel.For(0, Side, y =>
			{
				float v = (y + 0.5f) / Side;
				for (int x = 0; x < Side; x++)
				{
					of(y * Side + x, (x + 0.5f) / Side, v);
				}
			});
		}

		// ── The relief ────────────────────────────────────────────────

		/// <summary>How far inside a rounded oblong a point is, in the same measure as its sizes; below 0 outside.</summary>
		private static float Within(float x, float y, float halfX, float halfY, float round)
		{
			float qx = Mathf.Abs(x) - halfX + round, qy = Mathf.Abs(y) - halfY + round;
			float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
			return round - Mathf.Sqrt(ox * ox + oy * oy) - Mathf.Min(Mathf.Max(qx, qy), 0f);
		}

		/// <summary>How a stone's face looks from near: broken grain, pits, the strokes of the chisel.</summary>
		private float Dressed(float u, float v, uint h, float strokes)
		{
			if (polished)
			{
				return Rough(u, v, 40, 3, 0.6f, seed + 11) * 0.0003f;
			}
			if (cleft)
			{
				// Sheets: each a little lower than the last, their edges ragged.
				float at = Rough(u, v, 3, 6, 0.55f, seed + 18 + (int)(Unit(h, 9) * 7.99f) * 5) * 6f, sheet = Mathf.Floor(at);
				return (sheet + Step(0.8f, 1f, at - sheet)) * 0.0032f + Rough(u, v, 40, 4, 0.65f, seed + 11) * 0.0012f + (Crests(u, v, 17, 4, 0.6f, seed + 12) - 0.5f) * 0.0018f;
			}
			float grain = (Crests(u, v, 24, 5, 0.68f, seed + 11) - 0.55f) * 0.0042f + Rough(u, v, 110, 2, 0.7f, seed + 17) * 0.0011f + Rough(u, v, 7, 3, 0.5f, seed + 12) * 0.0035f;
			float where = 0.16f * Rough(u, v, 5, 2, 0.5f, seed + 18), pit = Step(0.36f, 0.6f, Rough(u, v, 34, 3, 0.65f, seed + 13) + where) + 0.45f * Step(0.3f, 0.5f, Rough(u, v, 85, 2, 0.6f, seed + 19) + where);
			// The chisel went across the stone, on each its own way.
			float lean = Mathf.Round((Unit(h, 9) - 0.5f) * 4f), across = (u * 56f + v * (24f + lean * 8f)) + 0.6f * Rough(u, v, 9, 2, 0.5f, seed + 14);
			float stroke = Mathf.Abs(across - Mathf.Floor(across) - 0.5f) * 2f;
			return grain - pit * 0.0035f - stroke * stroke * 0.0016f * strokes * Step(-0.25f, 0.35f, Rough(u, v, 5, 2, 0.5f, seed + 15));
		}

		/// <summary>Cracks that run through some stones and not through others.</summary>
		private float Cracked(float u, float v, float often, float wide)
		{
			float wu = u + 0.03f * Rough(u, v, 7, 6, 0.6f, seed + 21), wv = v + 0.03f * Rough(u, v, 7, 6, 0.6f, seed + 22);
			Cells(wu, wv, 4, 4, 0.95f, seed + 23, out _, out float border, out _);
			float there = Step(0.12f - often, 0.42f - often, Rough(u, v, 3, 2, 0.5f, seed + 24));
			float open = wide * there * there * (0.1f + 1.15f * Step(-0.25f, 0.45f, Rough(u, v, 14, 4, 0.65f, seed + 25)));
			return open < 1e-4f ? 0f : (1f - Step(0f, open, border * (Metres / 4f))) * Mathf.Sqrt(there);
		}

		/// <summary>
		/// Courses of blocks. <paramref name="deep"/> is how far back the joints lie, <paramref name="worn"/> how much of the corners
		/// is gone, both in metres.
		/// </summary>
		private void Courses(int rows, int least, int most, float joint, float deep, float worn, float askew, float strokes)
		{
			float uneven = polished ? 0f : 0.3f;
			Each((i, u, v) =>
			{
				// The edges themselves are broken, not just drawn.
				float su = u + (0.006f * Rough(u, v, 14, 4, 0.6f, seed + 1) + 0.0016f * Rough(u, v, 70, 2, 0.5f, seed + 3)) / Metres;
				float sv = v + (0.006f * Rough(u, v, 14, 4, 0.6f, seed + 2) + 0.0016f * Rough(u, v, 70, 2, 0.5f, seed + 4)) / Metres;
				// No two courses are as high as each other: the mason took the stones as they came.
				float Bed(int k) => k + (Unit(Hash(Wrap(k, rows), 11, seed + 7)) - 0.5f) * uneven;
				int row = Mathf.FloorToInt(sv * rows);
				if (sv * rows < Bed(row))
				{
					row--;
				}
				else if (sv * rows >= Bed(row + 1))
				{
					row++;
				}
				float foot = Bed(row), tall = Bed(row + 1) - foot, high = tall * Metres / rows, y = ((sv * rows - foot) / tall - 0.5f) * high;
				row = Wrap(row, rows);
				uint rh = Hash(row, 7, seed);
				int count = least + (int)(Unit(rh, 1) * (most - least + 0.999f));
				float at = su * count + Unit(rh, 2);
				int block = Mathf.FloorToInt(at);
				// No two of a course are as long as each other: the joints are moved, each by its own.
				float Joint(int k) => k + (Unit(Hash(Wrap(k, count), row, seed + 5)) - 0.5f) * 0.45f;
				if (at < Joint(block))
				{
					block--;
				}
				else if (at >= Joint(block + 1))
				{
					block++;
				}
				float left = Joint(block), right = Joint(block + 1), wide = (right - left) * Metres / count, x = ((at - left) / (right - left) - 0.5f) * wide;
				uint h = Hash(Wrap(block, count), row, seed + 6);
				float inside = Within(x, y, wide * 0.5f - joint * 0.5f, high * 0.5f - joint * 0.5f, worn * (0.5f + Unit(h, 3)));
				// Here and there a piece has come off the edge: a flat, slanting break.
				float gone = Step(0.24f, 0.5f, Rough(u, v, 6, 2, 0.5f, seed + 8)) * (0.35f + 0.65f * Unit(h, 4)), chip = gone * worn * 2.6f * (0.6f + 0.8f * Crests(u, v, 11, 3, 0.6f, seed + 9));
				float face = Mathf.Sqrt(Mathf.Clamp01(inside / worn)), broken = Mathf.Clamp01((chip - inside) / worn) * worn * 0.7f;
				float proud = (Unit(h, 5) - 0.5f) * askew + (Unit(h, 6) - 0.5f) * askew * 1.4f * x / wide + (Unit(h, 7) - 0.5f) * askew * 1.4f * y / high;
				float mortar = -deep + 0.0035f * Rough(u, v, 60, 3, 0.7f, seed + 10) + 0.004f * Rough(u, v, 9, 2, 0.5f, seed + 16);
				// Here it was filled to the face, there the rain has washed it out.
				mortar += polished ? 0f : deep * 0.75f * Step(-0.3f, 0.45f, Rough(u, v, 4, 4, 0.55f, seed + 31));
				float block_ = Mathf.Lerp(-deep, proud, face) - broken + Dressed(u, v, h, strokes) * face;
				Relief[i] = inside > 0f ? Mathf.Max(block_, mortar) : mortar;
				stone[i] = inside > 0f && block_ > mortar ? Unit(h, 8) : -1f;
				Relief[i] -= 0.006f * Cracked(u, v, polished ? 0f : 0.02f, polished ? 0.003f : 0.006f) * (inside > 0f ? 1f : 0f);
			});
		}

		/// <summary>Stones as they were found, fitted together: each a shallow dome with its own lean.</summary>
		private void Found(int cells, float joint, float deep, float dome)
		{
			float cell = Metres / cells;
			Each((i, u, v) =>
			{
				float su = u + 0.02f * Rough(u, v, 7, 4, 0.55f, seed + 1), sv = v + 0.02f * Rough(u, v, 7, 4, 0.55f, seed + 2);
				Cells(su, sv, cells, cells, 0.85f, seed + 3, out float near, out float border, out uint h);
				float inside = border * cell - joint * (0.6f + 0.8f * Unit(h, 3)), soft = 0.05f + 0.05f * Unit(h, 4);
				float face = Mathf.Sqrt(Mathf.Clamp01(inside / soft));
				float facets = Crests(u, v, 8, 4, 0.55f, seed + 6);
				float mortar = -deep + deep * 0.6f * Step(-0.35f, 0.4f, Rough(u, v, 4, 4, 0.55f, seed + 31)) + 0.0045f * Rough(u, v, 48, 3, 0.7f, seed + 7) + 0.006f * Rough(u, v, 8, 2, 0.5f, seed + 8);
				float body = Mathf.Lerp(-deep, (Unit(h, 5) - 0.6f) * dome, face) + dome * (1f - near * near) * 0.5f * face + (facets - 0.5f) * 0.016f * face + Dressed(u, v, h, 0f) * 1.5f * face;
				bool on = inside > 0f && body > mortar;
				Relief[i] = on ? body - 0.007f * Cracked(u, v, 0f, 0.007f) : mortar;
				stone[i] = on ? Unit(h, 8) : -1f;
			});
		}

		/// <summary>One stone without a joint: worked, pitted, cracked, and hollowed where it is soft.</summary>
		private void Whole(float strokes, float cracks)
		{
			Each((i, u, v) =>
			{
				float hollow = Step(0.12f, 0.6f, Rough(u, v, 5, 4, 0.55f, seed + 1));
				Relief[i] = Dressed(u, v, 77u, strokes) * 1.3f + 0.006f * Rough(u, v, 3, 3, 0.5f, seed + 2) - 0.009f * hollow * (0.5f + 0.5f * Crests(u, v, 10, 3, 0.55f, seed + 3)) - 0.007f * Cracked(u, v, cracks * 0.5f, 0.007f);
				stone[i] = 0.5f + 0.35f * Rough(u, v, 2, 2, 0.5f, seed + 4);
			});
		}

		/// <summary>Boards, their grain along U: cupped, split at the ends, nailed.</summary>
		private void Boards(int boards, float gap)
		{
			float wide = Metres / boards;
			Each((i, u, v) =>
			{
				float sv = v + 0.0011f * Rough(u, v, 10, 60, 2, 0.5f, seed + 1);
				int board = Mathf.FloorToInt(sv * boards);
				float y = (sv * boards - board - 0.5f) * wide;
				board = Wrap(board, boards);
				uint h = Hash(board, 3, seed);
				float end = u - Unit(h, 1);
				end = (end - Mathf.Round(end)) * Metres;
				float inside = Mathf.Min(wide * 0.5f - gap * (0.5f + Unit(h, 2)) - Mathf.Abs(y), Mathf.Abs(end) - gap * 0.6f);
				// Growth rings: long lines that bend round the knots.
				float ku = u - Unit(h, 4), kv = y - (Unit(h, 5) - 0.5f) * wide * 0.5f;
				ku = (ku - Mathf.Round(ku)) * Metres;
				float knot = Unit(h, 6) < 0.6f ? Mathf.Exp(-(ku * ku * 70f + kv * kv * 900f)) : 0f;
				float bend = Rough(u, v, 3, boards, 3, 0.5f, seed + 20 + board) * 0.6f + knot * 1.8f, line = (y / wide + bend * 0.35f) * (15f + 9f * Unit(h, 7));
				float ring = Mathf.Abs(line - Mathf.Floor(line) - 0.5f) * 2f, fibre = Rough(u, v, 7, 190, 3, 0.6f, seed + 40);
				float split = (1f - Step(0f, 0.0022f, Mathf.Abs(y - (Unit(h, 8) - 0.5f) * wide * 0.6f - 0.004f * Rough(u, v, 12, 12, 2, 0.5f, seed + 41)))) * (1f - Step(0.05f, 0.35f + 0.3f * Unit(h, 9), Mathf.Abs(end)));
				float nail = 0f;
				for (int side = -1; side <= 1; side += 2)
				{
					float nx = Mathf.Abs(end) - 0.045f, ny = y - side * wide * 0.27f;
					nail = Mathf.Max(nail, 1f - Step(0.007f, 0.0095f, Mathf.Sqrt(nx * nx + ny * ny)));
				}
				float face = Mathf.Sqrt(Mathf.Clamp01(inside / 0.007f));
				Relief[i] = Mathf.Lerp(-0.022f, (Unit(h, 10) - 0.5f) * 0.007f - 0.5f * y * y / wide * 0.25f, face) + (ring * ring * -0.0017f + fibre * 0.0013f - knot * 0.0015f - split * 0.009f) * face;
				Relief[i] = Mathf.Lerp(Relief[i], 0.001f + (Unit(h, 10) - 0.5f) * 0.007f, nail);
				stone[i] = inside <= 0f ? -1f : nail > 0.5f ? 2f : Unit(h, 11);
				// Kept for the colour: how dark the grain is here.
				Gloss[i] = Mathf.Clamp01(0.55f * ring * ring + 0.35f * (0.5f - fibre) + 0.9f * knot + split);
			});
		}

		/// <summary>Beaten iron: the hammer's flats, eaten where it rusts.</summary>
		private void Beaten()
		{
			Each((i, u, v) =>
			{
				Cells(u + 0.01f * Rough(u, v, 9, 2, 0.5f, seed + 1), v + 0.01f * Rough(u, v, 9, 2, 0.5f, seed + 2), 30, 30, 0.9f, seed + 3, out float near, out _, out uint h);
				float rust = Step(-0.02f, 0.4f, Rough(u, v, 4, 6, 0.58f, seed + 4)), scale = Rough(u, v, 40, 4, 0.65f, seed + 5);
				float dent = Rough(u, v, 13, 3, 0.55f, seed + 7) * 0.0022f - Mathf.Exp(-near * near * 7f) * 0.0011f * Unit(h, 1);
				Relief[i] = dent + Rough(u, v, 120, 2, 0.6f, seed + 8) * 0.00022f + rust * (scale * 0.0022f + 0.0006f) - Step(0.3f, 0.6f, Rough(u, v, 26, 3, 0.55f, seed + 6)) * 0.0022f * rust;
				stone[i] = rust;
			});
		}
	}
}
#endif
