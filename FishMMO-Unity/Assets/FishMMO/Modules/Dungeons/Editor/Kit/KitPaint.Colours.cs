#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What the shaped surfaces are coloured, and the maps read off them.
	public sealed partial class KitPaint
	{
		/// <summary>The bodies this can paint, as the structure kit names them.</summary>
		public static readonly string[] Bodies = { "Stone", "Fieldstone", "Monolith", "Sandstone", "Marble", "Slate", "Timber", "Log", "Bark", "Flesh", "Cap", "Iron", "Adobe", "Plaster", "Earth", "IceBlock", "Bone", "BoneWork" };
		/// <summary>The kinds of living rock, for whatever rock or ice a land is of.</summary>
		public const string CragBody = "Crag", BedsBody = "Beds", RubbleBody = "Rubble", GlacierBody = "Glacier";

		/// <summary>Metres one picture of a body covers.</summary>
		public static float MetresOf(string body) => body == "Grain" ? 0.45f : body == "Iron" ? 1.5f : body == "Timber" ? 2f : body == "Monolith" ? 2.5f : body == "Fieldstone" ? 3f :
			body == CragBody || body == BedsBody || body == GlacierBody ? 3.6f : body == RubbleBody ? 3f : body == "Slate" ? 3f : body == "Bone" ? 1.2f : body == "BoneWork" ? 1.6f : body == "Cap" ? 6f : body == PavingBody || body == TroddenBody || body == MireBody || body == SandBody || body == DriftBody || body == DustBody || body == SwardBody ? GroundMetres(body) : 2.4f;

		public static bool Knows(string body) => Array.IndexOf(Bodies, body) >= 0;

		private static int SeedOf(string body)
		{
			int seed = 17;
			foreach (char c in body)
			{
				seed = unchecked(seed * 31 + c);
			}
			return seed & 0xffff;
		}

		/// <summary>Paints a body, with moss, char or algae on it when a finish is named.</summary>
		public static KitPaint Of(string body, string finish, int side)
		{
			int seed = SeedOf(body);
			KitPaint p = Ground(body, side, seed);
			if (p != null)
			{
				p.Finish(finish);
				return p;
			}
			switch (body)
			{
				case "Stone":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Courses(6, 3, 4, 0.012f, 0.022f, 0.02f, 0.014f, 1f);
					p.Stony(0x57514a, 0x9a917f, 0x3a342b, 0.24f);
					break;
				case "Sandstone":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Courses(5, 2, 4, 0.008f, 0.016f, 0.026f, 0.01f, 0.5f);
					p.Stony(0x86613b, 0xc6a26d, 0x553d25, 0.16f);
					break;
				case "Fieldstone":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Found(7, 0.012f, 0.045f, 0.03f);
					p.Stony(0x46423b, 0x8f8675, 0x2f2a21, 0.24f);
					break;
				case "Marble":
					p = new KitPaint(side, MetresOf(body), seed);
					p.polished = true;
					p.Courses(3, 2, 2, 0.004f, 0.007f, 0.007f, 0.003f, 0f);
					p.Veined();
					break;
				case "Timber":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Boards(8, 0.004f);
					p.Wooden();
					break;
				case "Slate":
					p = new KitPaint(side, MetresOf(body), seed) { cleft = true };
					p.Courses(4, 2, 4, 0.01f, 0.014f, 0.012f, 0.008f, 0f);
					p.Stony(0x3f454d, 0x737a80, 0x2b2a27, 0.36f);
					break;
				case "Log":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Logs(7);
					p.Wooden();
					break;
				case "Bark":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Furrowed();
					p.Barked();
					break;
				case "Flesh":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Fibrous();
					p.Fleshed();
					break;
				case "Cap":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Scaled();
					p.Skinned();
					break;
				case "Adobe":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Courses(12, 4, 5, 0.014f, 0.012f, 0.02f, 0.008f, 0f);
					p.Coat(0.016f, 0.46f, 0.12f);
					p.Plastered(0xa8825a, 0x7d5a3a, 0x6b4c31, 0xa27c52, 0x3f2d1e, 0.55f);
					break;
				case "Plaster":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Courses(12, 4, 5, 0.012f, 0.012f, 0.012f, 0.008f, 0f);
					p.Coat(0.014f, 0.49f, 0.05f);
					p.Plastered(0xcfc4ac, 0x9c8a6b, 0x6e5140, 0x9b7660, 0x453727, 0f);
					break;
				case "Earth":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Dug();
					p.Soiled();
					break;
				case "IceBlock":
					p = new KitPaint(side, MetresOf(body), seed);
					p.IceBlocks();
					p.Icy(true);
					break;
				case "Bone":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Ivory();
					p.Boned();
					break;
				case "BoneWork":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Bones();
					p.Boned();
					break;
				case CragBody:
					p = new KitPaint(side, MetresOf(body), seed);
					p.Crag();
					p.Stony(0x55504a, 0x9b9486, 0x37312a, 0.22f);
					break;
				case BedsBody:
					p = new KitPaint(side, MetresOf(body), seed);
					p.Beds(7);
					p.Stony(0x55504a, 0x9b9486, 0x37312a, 0.2f);
					break;
				case RubbleBody:
					p = new KitPaint(side, MetresOf(body), seed);
					p.Rubbly();
					p.Stony(0x4d473f, 0x9b9486, 0x37312a, 0.18f);
					break;
				case GlacierBody:
					p = new KitPaint(side, MetresOf(body), seed);
					p.Glacier();
					p.Icy(false);
					break;
				case "Grain":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Grained();
					break;
				case "Iron":
					p = new KitPaint(side, MetresOf(body), seed);
					p.Beaten();
					p.Rusty();
					break;
				default:
					p = new KitPaint(side, MetresOf(body), seed);
					p.Whole(0.8f, 0.05f);
					p.Stony(0x5c564d, 0x9c9484, 0x3d372e, 0.24f, true);
					break;
			}
			p.Finish(finish);
			return p;
		}

		// ── What lies low and what stands out ─────────────────────────

		/// <summary>The relief less what is round it within so many metres: below 0 in hollows, above on edges.</summary>
		private float[] Against(float[] relief, float metres)
		{
			int reach = Mathf.Max(1, Mathf.RoundToInt(metres / Metres * Side));
			var from = (float[])relief.Clone();
			var to = new float[from.Length];
			// Three plain averages are as good as a bell curve.
			for (int pass = 0; pass < 3; pass++)
			{
				for (int way = 0; way < 2; way++)
				{
					int step = way == 0 ? 1 : Side, line = way == 0 ? Side : 1;
					float[] a = from, b = to;
					Parallel.For(0, Side, l =>
					{
						double sum = 0;
						for (int k = -reach; k <= reach; k++)
						{
							sum += a[l * line + Wrap(k, Side) * step];
						}
						for (int k = 0; k < Side; k++)
						{
							b[l * line + k * step] = (float)(sum / (reach * 2 + 1));
							sum += a[l * line + Wrap(k + reach + 1, Side) * step] - a[l * line + Wrap(k - reach, Side) * step];
						}
					});
					(from, to) = (to, from);
				}
			}
			for (int i = 0; i < from.Length; i++)
			{
				from[i] = relief[i] - from[i];
			}
			return from;
		}

		private void Stony(int dark, int light, int dirt, float gloss, bool one = false)
		{
			Vector3 low = Hex(dark), high = Hex(light), soil = Hex(dirt), lime = Vector3.Lerp(soil, high, 0.5f);
			float[] fine = Against(Relief, 0.008f), broad = Against(Relief, 0.05f);
			Each((i, u, v) =>
			{
				float which = stone[i], cloud = Rough(u, v, 3, 5, 0.6f, seed + 51), mineral = Rough(u, v, 60, 3, 0.7f, seed + 52);
				float tone = 0.48f + (which < 0f ? -0.25f : (which - 0.5f) * 0.75f) + 0.4f * cloud + 0.22f * mineral;
				Vector3 c = Vector3.LerpUnclamped(low, high, Mathf.Clamp(tone, -0.15f, 1.2f));
				// Some stones are warmer, some colder: they came from different beds.
				float warm = 0.06f + (which < 0f || one ? 0f : (Mathf.Repeat(which * 7.31f, 1f) - 0.5f) * 0.2f) + 0.16f * Rough(u, v, 5, 4, 0.55f, seed + 53);
				c = Vector3.Scale(c, new Vector3(1f + warm * 0.55f, 1f + warm * 0.08f, 1f - warm * 0.6f));
				// Water has run down it for a long time.
				float run = Step(0.1f, 0.55f, Rough(u, v, 26, 3, 3, 0.55f, seed + 54)) * Step(-0.2f, 0.3f, Rough(u, v, 3, 2, 0.5f, seed + 55));
				c *= 1f - 0.24f * run;
				float iron = Step(0.3f, 0.62f, Rough(u, v, 7, 5, 0.6f, seed + 56));
				c = Vector3.Lerp(c, Vector3.Scale(c, new Vector3(1.22f, 0.92f, 0.62f)), iron * 0.7f);
				float hollow = Mathf.Clamp01(-broad[i] / 0.012f), pit = Mathf.Clamp01(-fine[i] / 0.0035f), edge = Mathf.Clamp01(fine[i] / 0.003f);
				if (which < 0f)
				{
					// What the joints are filled with is sand and lime, foul where the damp has stood in it.
					float grit = Rough(u, v, 95, 3, 0.75f, seed + 60), foul = Step(-0.1f, 0.45f, Rough(u, v, 5, 5, 0.6f, seed + 61));
					c = Vector3.Lerp(lime * (1f + 0.35f * grit), soil * (1f + 0.25f * grit), foul * 0.7f);
				}
				c = Vector3.Lerp(c, soil, Mathf.Clamp01(hollow * (which < 0f ? 0.22f : 0.42f) + pit * 0.4f));
				c *= 1f + 0.17f * edge;
				// Lichen, in small round crusts.
				Cells(u, v, 26, 26, 1f, seed + 57, out float near, out _, out uint h);
				float crust = Step(0.02f, 0.12f, 0.3f * Unit(h, 1) + 0.1f * Rough(u, v, 40, 2, 0.5f, seed + 58) - near) * Step(0.12f, 0.42f, Rough(u, v, 4, 3, 0.5f, seed + 59)) * (which < 0f ? 0f : 1f);
				c = Vector3.Lerp(c, Unit(h, 2) < 0.7f ? Hex(0xa9a88f) : Hex(0xa07a3a), crust * 0.5f);
				Colour[i] = c;
				Gloss[i] = Mathf.Clamp01(gloss + 0.13f * edge - 0.12f * hollow + 0.05f * mineral);
			});
		}

		private void Veined()
		{
			float[] fine = Against(Relief, 0.006f), broad = Against(Relief, 0.02f);
			Vector3 white = Hex(0xdcd6ca), cloudy = Hex(0xb0a99c), vein = Hex(0x5d5a56), gold = Hex(0x9a7440), soil = Hex(0x5c4f3c);
			Each((i, u, v) =>
			{
				// Each slab was cut elsewhere in the bed.
				float which = Mathf.Max(0f, stone[i]);
				int own = seed + 60 + (int)(which * 5.99f) * 17;
				float wu = u + 0.11f * Rough(u, v, 3, 5, 0.55f, own), wv = v + 0.11f * Rough(u, v, 3, 5, 0.55f, own + 1);
				float cloud = Step(-0.35f, 0.5f, Rough(wu, wv, 3, 6, 0.6f, own + 2));
				float broadVein = 1f - Mathf.Abs(Noise(wu, wv, 3, 2, own + 3)) * 9f / (0.35f + 0.9f * cloud), hair = 1f - Mathf.Abs(Noise(wu + 0.3f, wv, 7, 5, own + 4)) * 26f;
				Vector3 c = Vector3.Lerp(white, cloudy, cloud * 0.8f + (which - 0.5f) * 0.25f) * (1f + 0.05f * Rough(u, v, 90, 2, 0.6f, seed + 61));
				c = Vector3.Lerp(c, vein, Mathf.Clamp01(broadVein) * 0.62f);
				c = Vector3.Lerp(c, Rough(u, v, 3, 2, 0.5f, own + 5) > 0f ? gold : vein, Mathf.Clamp01(hair) * 0.42f);
				float hollow = Mathf.Clamp01(-broad[i] / 0.004f), pit = Mathf.Clamp01(-fine[i] / 0.002f), foot = Step(0.05f, 0.5f, Rough(u, v, 6, 4, 0.6f, seed + 62));
				c = Vector3.Lerp(c, soil, Mathf.Clamp01(hollow * 0.75f + pit * 0.3f + foot * 0.16f));
				Colour[i] = c;
				Gloss[i] = Mathf.Clamp01(0.74f - 0.45f * hollow - 0.32f * foot - 0.1f * Mathf.Clamp01(broadVein));
			});
		}

		private void Wooden()
		{
			float[] fine = Against(Relief, 0.004f), broad = Against(Relief, 0.02f);
			Vector3 pale = Hex(0x7c5730), deep = Hex(0x2a180a), grey = Hex(0x6d6354), rust = Hex(0x4a2a18), soil = Hex(0x1e150c);
			Each((i, u, v) =>
			{
				float which = stone[i], grain = Gloss[i];
				if (which > 1.5f)
				{
					Colour[i] = Vector3.Lerp(Hex(0x2b2826), rust, 0.5f + 0.5f * Rough(u, v, 90, 2, 0.5f, seed + 70));
					Gloss[i] = 0.4f;
					return;
				}
				float tone = Mathf.Clamp01(0.18f + 0.62f * grain + (0.5f - which) * 0.42f - 0.22f * Rough(u, v, 4, 24, 4, 0.55f, seed + 71));
				Vector3 c = Vector3.Lerp(pale, deep, tone);
				// Where feet and weather reach it, wood goes grey.
				c = Vector3.Lerp(c, grey * (0.8f + 0.35f * (1f - grain)), 0.42f * Step(-0.15f, 0.45f, Rough(u, v, 3, 6, 4, 0.55f, seed + 72)));
				c = Vector3.Lerp(c, soil, Mathf.Clamp01(Mathf.Clamp01(-broad[i] / 0.008f) * 0.8f + Mathf.Clamp01(-fine[i] / 0.003f) * 0.5f));
				float edge = Mathf.Clamp01(fine[i] / 0.0022f);
				c *= 1f + 0.4f * edge;
				Colour[i] = c;
				Gloss[i] = Mathf.Clamp01(0.24f + 0.14f * edge + 0.1f * (1f - grain));
			});
		}

		private void Barked()
		{
			float[] fine = Against(Relief, 0.006f), broad = Against(Relief, 0.04f);
			Vector3 deep = Hex(0x1f1610), brown = Hex(0x54402c), pale = Hex(0x86735a), inner = Hex(0x6b3f22), lichen = Hex(0x7f8464);
			Each((i, u, v) =>
			{
				float which = stone[i], low = Mathf.Clamp01(-broad[i] / 0.02f), high = Mathf.Clamp01(broad[i] / 0.018f);
				Vector3 c = Vector3.Lerp(brown, pale, Mathf.Clamp01(0.25f + 0.5f * high + (which - 0.5f) * 0.4f + 0.35f * Rough(u, v, 5, 3, 4, 0.55f, seed + 71)));
				// Where a plate has come off, the bark under it is red.
				c = Vector3.Lerp(c, inner, 0.45f * Step(0.72f, 0.95f, which));
				c = Vector3.Lerp(c, deep, Mathf.Clamp01(low * 0.95f + Mathf.Clamp01(-fine[i] / 0.004f) * 0.35f));
				float grows = Step(0.22f, 0.5f, Rough(u, v, 6, 4, 0.6f, seed + 72)) * high;
				Colour[i] = Vector3.Lerp(c, lichen, grows * 0.4f) * (1f + 0.25f * Mathf.Clamp01(fine[i] / 0.003f));
				Gloss[i] = 0.12f + 0.1f * high;
			});
		}

		private void Fleshed()
		{
			float[] fine = Against(Relief, 0.005f), broad = Against(Relief, 0.04f);
			Vector3 pale = Hex(0xcfc2a8), warm = Hex(0xa58a6c), bruise = Hex(0x6f5a68), deep = Hex(0x4a382c);
			Each((i, u, v) =>
			{
				float cloud = Rough(u, v, 3, 2, 4, 0.55f, seed + 71), low = Mathf.Clamp01(-broad[i] / 0.014f);
				Vector3 c = Vector3.Lerp(pale, warm, Mathf.Clamp01(0.32f + 0.55f * cloud + (stone[i] - 0.5f) * 0.35f));
				c = Vector3.Lerp(c, bruise, 0.5f * Step(0.18f, 0.6f, Rough(u, v, 4, 4, 0.55f, seed + 72)));
				c = Vector3.Lerp(c, deep, Mathf.Clamp01(low * 0.75f + Mathf.Clamp01(-fine[i] / 0.003f) * 0.35f));
				Colour[i] = c * (1f + 0.18f * Mathf.Clamp01(fine[i] / 0.0025f));
				Gloss[i] = 0.3f - 0.12f * low;
			});
		}

		private void Skinned()
		{
			float[] fine = Against(Relief, 0.005f);
			Vector3 skin = Hex(0x4e1f2c), bright = Hex(0x843a34), dark = Hex(0x2a1220), scale = Hex(0xb8a283), worn = Hex(0x7c6750);
			Each((i, u, v) =>
			{
				float cloud = Rough(u, v, 3, 5, 0.58f, seed + 71), streak = Rough(u, v, 60, 6, 3, 0.6f, seed + 72);
				Vector3 c = Vector3.Lerp(Vector3.Lerp(skin, bright, Mathf.Clamp01(0.4f + 0.7f * cloud)), dark, Mathf.Clamp01(0.2f - 0.5f * streak));
				float on = Mathf.Clamp01(stone[i]) * 0.45f;
				c = Vector3.Lerp(c, Vector3.Lerp(scale, worn, Mathf.Clamp01(0.5f + 0.8f * Rough(u, v, 24, 3, 0.6f, seed + 73))), on);
				c = Vector3.Lerp(c, dark, 0.7f * Mathf.Clamp01(-fine[i] / 0.004f));
				Colour[i] = c * (1f + 0.2f * Mathf.Clamp01(fine[i] / 0.003f));
				Gloss[i] = Mathf.Lerp(0.52f + 0.1f * cloud, 0.18f, on);
			});
		}

		private void Rusty()
		{
			float[] fine = Against(Relief, 0.005f);
			// Bare iron is seen by what it mirrors, so its own grey is a light one; rust and what lies in the pits is no metal.
			metal = new float[Colour.Length];
			Vector3 iron = Hex(0x6a6764), worn = Hex(0xa9a59d), brown = Hex(0x4d2c1a), orange = Hex(0x74401f), black = Hex(0x1f1b19);
			Each((i, u, v) =>
			{
				float rust = stone[i], cloud = Rough(u, v, 9, 5, 0.65f, seed + 80), edge = Mathf.Clamp01(fine[i] / 0.0012f), pit = Mathf.Clamp01(-fine[i] / 0.0012f);
				Vector3 bare = Vector3.Lerp(iron * (0.85f + 0.3f * cloud), worn, edge * 0.5f), eaten = Vector3.Lerp(brown, orange, Mathf.Clamp01(0.42f + 0.8f * cloud));
				Vector3 c = Vector3.Lerp(bare, eaten, rust * 0.8f);
				Colour[i] = Vector3.Lerp(c, black, pit * 0.55f);
				metal[i] = (1f - Step(0.1f, 0.6f, rust)) * (1f - 0.6f * pit) * (0.72f + 0.2f * edge);
				Gloss[i] = Mathf.Clamp01(Mathf.Lerp(0.6f, 0.16f, rust) + 0.12f * edge - 0.1f * pit);
			});
		}

		/// <summary>What is seen of stone, wood and iron alike from a hand's breadth: grit, pores and scratches.</summary>
		private void Grained()
		{
			Each((i, u, v) =>
			{
				float pore = Step(0.3f, 0.55f, Rough(u, v, 26, 3, 0.6f, seed + 1)), scratch = 1f - Step(0f, 0.035f, Mathf.Abs(Noise(u + 0.05f * Rough(u, v, 4, 2, 0.5f, seed + 2), v, 5, 4, seed + 3)));
				Relief[i] = (Crests(u, v, 14, 5, 0.72f, seed + 4) - 0.5f) * 0.0021f - pore * 0.0011f - scratch * 0.0004f * Step(0f, 0.3f, Rough(u, v, 6, 2, 0.5f, seed + 5));
				float tone = 0.5f + 0.22f * Rough(u, v, 40, 4, 0.75f, seed + 6) - 0.14f * pore;
				Colour[i] = new Vector3(tone, tone, tone);
				Gloss[i] = 0.5f;
			});
		}

		/// <summary>Takes the body's own colour out and leaves what varies in it, about a middling grey.</summary>
		public void Fade(float to)
		{
			Vector3 sum = Vector3.zero;
			foreach (Vector3 c in Colour)
			{
				sum += c;
			}
			sum /= Colour.Length;
			for (int i = 0; i < Colour.Length; i++)
			{
				Vector3 c = Colour[i];
				Colour[i] = new Vector3(c.x / sum.x, c.y / sum.y, c.z / sum.z) * to;
			}
		}

		/// <summary>What has settled on it since. Moss and algae are a relief of their own over the stone's.</summary>
		private void Finish(string finish)
		{
			if (string.IsNullOrEmpty(finish))
			{
				return;
			}
			float[] broad = Against(Relief, 0.03f);
			bool moss = finish == "Mossy", algae = finish == "Algae";
			Each((i, u, v) =>
			{
				float low = Mathf.Clamp01(-broad[i] / 0.012f), patch = Rough(u, v, 4, 5, 0.55f, seed + 90);
				if (moss)
				{
					float grows = Step(0.08f, 0.42f, patch * 0.9f + low * 0.55f), tuft = Rough(u, v, 90, 3, 0.65f, seed + 91), clump = Rough(u, v, 22, 3, 0.55f, seed + 92);
					Vector3 green = Vector3.Lerp(Hex(0x2c3514), Hex(0x6f7a33), Mathf.Clamp01(0.45f + 0.5f * tuft + 0.45f * clump));
					Colour[i] = Vector3.Lerp(Colour[i], green, grows * 0.95f);
					Relief[i] += grows * (0.007f + 0.0045f * clump + 0.0028f * tuft);
					Gloss[i] = Mathf.Lerp(Gloss[i], 0.08f, grows);
					Covered(i, grows);
				}
				else if (algae)
				{
					float hangs = Step(-0.15f, 0.45f, Rough(u, v, 18, 3, 4, 0.55f, seed + 93) + patch * 0.5f + low * 0.4f);
					Colour[i] = Vector3.Lerp(Colour[i], Vector3.Scale(Colour[i], new Vector3(0.3f, 0.46f, 0.3f)) + Hex(0x161f0f), hangs * 0.85f);
					Gloss[i] = Mathf.Lerp(Gloss[i], 0.72f, hangs);
					Covered(i, hangs);
				}
				else
				{
					float burnt = Step(-0.5f, 0.15f, patch + low * 0.3f), flake = Crests(u, v, 26, 3, 0.55f, seed + 94);
					Colour[i] = Vector3.Lerp(Colour[i], Vector3.Lerp(Hex(0x16130f), Hex(0x3a332c), flake * 0.6f), burnt * 0.92f);
					Relief[i] -= burnt * (1f - flake) * 0.002f;
					Gloss[i] = Mathf.Lerp(Gloss[i], 0.2f, burnt);
					Covered(i, burnt);
				}
			});
		}

		/// <summary>What lies on metal hides it.</summary>
		private void Covered(int i, float share)
		{
			if (metal != null)
			{
				metal[i] *= 1f - share;
			}
		}

		// ── The maps ──────────────────────────────────────────────────

		private static byte Byte(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x * 255f), 0, 255);

		private static float Shown(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;

		public Color32[] ColourMap()
		{
			var map = new Color32[Side * Side];
			Each((i, u, v) => map[i] = new Color32(Byte(Shown(Mathf.Max(0f, Colour[i].x))), Byte(Shown(Mathf.Max(0f, Colour[i].y))), Byte(Shown(Mathf.Max(0f, Colour[i].z))), 255));
			return map;
		}

		/// <summary>The bumps, as steep as the relief really is.</summary>
		public Color32[] NormalMap()
		{
			var map = new Color32[Side * Side];
			float per = Side / (2f * Metres);
			Parallel.For(0, Side, y =>
			{
				int over = Wrap(y + 1, Side) * Side, under = Wrap(y - 1, Side) * Side;
				for (int x = 0; x < Side; x++)
				{
					int next = Wrap(x + 1, Side), last = Wrap(x - 1, Side), row = y * Side;
					Vector3 n;
					if (bumps != null)
					{
						// As given, and over them the slope of what has settled since.
						Vector3 given = bumps[row + x];
						n = new Vector3(given.x / given.z + (Relief[row + last] - bare[row + last] - Relief[row + next] + bare[row + next]) * per, given.y / given.z + (Relief[under + x] - bare[under + x] - Relief[over + x] + bare[over + x]) * per, 1f).normalized;
					}
					else
					{
						n = new Vector3((Relief[row + last] - Relief[row + next]) * per, (Relief[under + x] - Relief[over + x]) * per, 1f).normalized;
					}
					map[row + x] = new Color32(Byte(n.x * 0.5f + 0.5f), Byte(n.y * 0.5f + 0.5f), Byte(n.z * 0.5f + 0.5f), 255);
				}
			});
			return map;
		}

		/// <summary>How much relief full red stands for, metres (FishDungeonLit.hlsl). Never over half red: more is metal, in other art.</summary>
		private const float Deepest = 0.5f;

		/// <summary>
		/// Red how deep the whole relief is, or, from a half up, how much of a metal is bare (FishDungeonLit.hlsl); green how open a
		/// place is, blue the relief, alpha how smooth.
		/// </summary>
		public Color32[] MaskMap()
		{
			float[] near = Against(Relief, 0.006f), wide = Against(Relief, 0.03f), told = this.open;
			float low = float.MaxValue, high = float.MinValue;
			foreach (float r in Relief)
			{
				low = Mathf.Min(low, r);
				high = Mathf.Max(high, r);
			}
			var map = new Color32[Side * Side];
			byte deep = Byte(Mathf.Min(0.49f, (high - low) / Deepest));
			Each((i, u, v) =>
			{
				float open = told != null ? told[i] : Mathf.Clamp(1f - 0.4f * Mathf.Clamp01(-near[i] / 0.005f) - 0.45f * Mathf.Clamp01(-wide[i] / 0.022f), 0.3f, 1f);
				// Never under a half anywhere on a metal: between two texels it would read as deep.
				map[i] = new Color32(metal != null ? Byte(0.51f + 0.25f * metal[i]) : deep, Byte(open), Byte((Relief[i] - low) / Mathf.Max(1e-5f, high - low)), Byte(Gloss[i]));
			});
			return map;
		}
	}
}
#endif
