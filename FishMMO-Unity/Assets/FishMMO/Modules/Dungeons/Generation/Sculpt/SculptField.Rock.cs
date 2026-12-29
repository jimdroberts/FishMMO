using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// How the rock itself is: what each style does with its walls, roofs and ledges.
	public sealed partial class SculptField
	{
		/// <summary>What the rock does at a place, whichever wall it is part of.</summary>
		private struct Rock
		{
			/// <summary>How far it stands out of the wall's line, metres.</summary>
			public float Out;
		}

		private float bend, bendEvery, stand, swell, round, vault, bank, unrest, rough;

		private void Tune()
		{
			SculptStyle style = Look.Style;
			float tight = Mathf.Clamp01(Look.Tight);
			rough = Look.Rough;
			// Long and winding in a passage, wide and slow in a room.
			bend = room ? 0.75f : 0.62f;
			bendEvery = room ? 0.13f : 0.17f;
			stand = Mathf.Lerp(0.42f, 0.95f, tight);
			swell = Mathf.Lerp(0.6f, 1.15f, tight);
			round = room ? 3.4f : 1.6f;
			vault = room ? 2.6f : 2.1f;
			bank = 0.9f;
			unrest = Look.Ground;
			switch (style)
			{
				case SculptStyle.Ice:
					rough *= 0.6f;
					vault += 0.6f;
					bank = 1.5f;
					break;
				case SculptStyle.LavaTube:
					rough *= 0.7f;
					round += 0.6f;
					vault += 1f;
					bank = 1.1f;
					break;
				case SculptStyle.Basalt:
				case SculptStyle.Crystal:
					bank = 0.4f;
					break;
				case SculptStyle.Sand:
				case SculptStyle.Regolith:
					bank = 1.7f;
					unrest *= 1.15f;
					break;
				case SculptStyle.Salt:
					bank = 0.5f;
					unrest *= 0.8f;
					break;
			}
			if (Sky)
			{
				bank += 0.5f;
				unrest *= 1.2f;
			}
		}

		/// <summary>The slow swelling of a wall, 0 to about 1: the same all through one place, so walls that meet there swell together.</summary>
		private float Lean(float x, float y, float z, float over, bool sky)
		{
			return SculptNoise.Solid(x * 0.19f + 5f, y * 0.13f, z * 0.19f, seed + 5);
		}

		/// <summary>The breaks of the rock.</summary>
		private Rock Cut(in Post p, float y, float over, bool sky)
		{
			float x = p.X, z = p.Z, out_;
			switch (Look.Style)
			{
				case SculptStyle.Karst:
				{
					// Flutes the water ran down, deeper the farther down, and pockets.
					float flute = SculptNoise.Solid(x * 0.95f, y * 0.12f, z * 0.95f, seed + 11), pocket = SculptNoise.Solid(x * 0.5f, y * 0.55f, z * 0.5f, seed + 12);
					flute = 1f - Mathf.Abs(flute * 2f - 1f);
					out_ = 0.75f * flute * flute - 0.75f * SculptNoise.Smooth(0.6f, 0.85f, pocket) + 0.1f;
					break;
				}
				case SculptStyle.Basalt:
				{
					// Every column stands out as far as it likes, and is broken off at a height of its own.
					float high = SculptNoise.Blocks(x * 0.8f, z * 0.8f, seed + 13, out _), broken = SculptNoise.Hash((int)(high * 4000f), 0, 0, seed + 14);
					float top = broken < 0.4f ? 0.8f + broken * 6f : 99f;
					out_ = high * 1.25f - 0.3f - (over > top ? 0.7f : 0f);
					break;
				}
				case SculptStyle.Ice:
				{
					float wave = SculptNoise.Solid(x * 0.33f, y * 0.4f, z * 0.33f, seed + 15), scoop = SculptNoise.Solid(x * 0.7f, y * 0.75f, z * 0.7f, seed + 16);
					out_ = (wave - 0.5f) * 1.3f + (scoop - 0.5f) * 0.45f;
					break;
				}
				case SculptStyle.LavaTube:
				{
					// A shelf where the lava stood, and the drip of what was thrown up over it.
					float line = 1.15f + 0.5f * SculptNoise.Flat(x * 0.1f, z * 0.1f, seed + 17), rib = SculptNoise.Solid(x * 0.75f, y * 0.35f, z * 0.75f, seed + 18);
					out_ = 0.55f * SculptNoise.Smooth(line + 0.12f, line - 0.08f, over) + 0.5f * (rib - 0.5f) - 0.1f;
					break;
				}
				case SculptStyle.Crystal:
				{
					float u = x * 0.5f + y * 0.35f, v = z * 0.5f - y * 0.25f, face = SculptNoise.Blocks(u, v, seed + 19, out _), tilt = SculptNoise.Solid(x * 0.4f, y * 0.4f, z * 0.4f, seed + 20);
					out_ = face * 1.1f + tilt * 0.5f - 0.75f;
					break;
				}
				case SculptStyle.Coral:
				{
					float knob = SculptNoise.Solid(x * 0.85f, y * 0.85f, z * 0.85f, seed + 21), shelf = SculptNoise.Solid(x * 0.3f, y * 1.05f, z * 0.3f, seed + 22);
					out_ = 0.95f * SculptNoise.Smooth(0.35f, 0.75f, knob) + 0.7f * SculptNoise.Smooth(0.45f, 0.7f, shelf) - 0.6f;
					break;
				}
				case SculptStyle.Salt:
				{
					float bed = y / 0.95f + 1.4f * SculptNoise.Flat(x * 0.12f, z * 0.12f, seed + 23);
					int k = Mathf.FloorToInt(bed);
					float t = bed - k, here = SculptNoise.Flat(x * 0.3f + k * 7.3f, z * 0.3f, seed + 24), next = SculptNoise.Flat(x * 0.3f + (k + 1) * 7.3f, z * 0.3f, seed + 24);
					out_ = (here + (next - here) * SculptNoise.Smooth(0.75f, 1f, t)) * 1.3f - 0.65f;
					break;
				}
				case SculptStyle.Sand:
				{
					out_ = (SculptNoise.Solid(x * 0.3f, y * 0.3f, z * 0.3f, seed + 25) - 0.5f) * 0.9f + 0.5f * SculptNoise.Smooth(1.8f, 0f, over);
					break;
				}
				case SculptStyle.Regolith:
				{
					float lump = SculptNoise.Solid(x * 0.6f, y * 0.6f, z * 0.6f, seed + 26);
					out_ = 0.8f * SculptNoise.Smooth(0.4f, 0.8f, lump) - 0.35f + 0.4f * SculptNoise.Smooth(1.4f, 0f, over);
					break;
				}
				default:
				{
					// Beds of rock over one another, each a little farther out or back, and broken along joints.
					float dip = 0.18f * (x + 0.6f * z), bed = (y + dip) / 1.35f + 1.5f * SculptNoise.Flat(x * 0.16f, z * 0.16f, seed + 27);
					int k = Mathf.FloorToInt(bed);
					float t = bed - k, here = SculptNoise.Flat(x * 0.36f + k * 5.1f, z * 0.36f, seed + 28), next = SculptNoise.Flat(x * 0.36f + (k + 1) * 5.1f, z * 0.36f, seed + 28);
					float beds = here + (next - here) * SculptNoise.Smooth(0.7f, 1f, t), blocks = SculptNoise.Solid(x * 0.8f, y * 0.7f, z * 0.8f, seed + 29);
					out_ = beds * 1.15f + (blocks - 0.5f) * 0.75f - 0.58f;
					break;
				}
			}
			return new Rock { Out = out_ * rough };
		}

		/// <summary>How far rock stands into its cell from a side that lies in a direction.</summary>
		private float Deep(in Post p, in Rock rock, float east, float north, float over, float lean, bool thin)
		{
			float winds = p.BendX * east + p.BendZ * north;
			float deep = stand + (lean - 0.4f) * swell + winds + rock.Out;
			// A cliff leans back, from a broad foot.
			deep += Sky ? 0.55f - 0.09f * over : 0f;
			float least = thin ? 0.7f : 0.14f;
			if (area != null && !thin)
			{
				// A cliff of the height of a tower breaks in larger pieces, and out over the walk at its foot.
				float large = SculptNoise.Solid(p.X * 0.085f, over * 0.05f, p.Z * 0.085f, seed + 56), buttress = SculptNoise.Flat(p.X * 0.23f, p.Z * 0.23f, seed + 57);
				deep += rock.Out * 0.5f + (1.9f * (large - 0.35f) + 1.5f * buttress * buttress) * (0.45f + 0.55f * SculptNoise.Smooth(2.4f, 5f, over));
				return deep < 0.2f ? 0.2f : deep > 3.5f ? 3.5f : deep;
			}
			return deep < least ? least : deep > 2.3f ? 2.3f : deep;
		}

		/// <summary>How far the rock under a higher floor stands out under its edge.</summary>
		private float Brow(in Post p, float way, float y, float high, float brink)
		{
			float n = SculptNoise.Solid(p.X * 0.6f, y * 0.8f, p.Z * 0.6f, seed + 31), broad = SculptNoise.Flat(p.X * 0.27f, p.Z * 0.27f, seed + 32);
			// Next to nothing where the step is low: a short flight comes up to it there.
			float out_ = 0.02f + (0.04f + (0.5f * n + 0.45f * broad) * rough) * SculptNoise.Smooth(0.3f, 1.2f, high);
			out_ = out_ > 0.85f ? 0.85f : out_;
			// Nothing to speak of where one goes over it.
			out_ *= 0.1f + 0.9f * SculptNoise.Smooth(0.3f, -0.9f, way);
			// From a sharp edge down to a broad foot, so that whoever steps off it falls.
			return 0.03f + out_ * SculptNoise.Smooth(0.3f, 1.8f, brink - y);
		}

		/// <summary>How far the roof hangs down under the highest it may be.</summary>
		private float Hang(float x, float z, int storeys)
		{
			float broad = SculptNoise.Flat(x * 0.15f + 4f, z * 0.15f, seed + 33), fine = SculptNoise.Flat(x * 0.5f, z * 0.5f, seed + 34), hang;
			switch (Look.Style)
			{
				case SculptStyle.Basalt:
				case SculptStyle.Crystal:
					hang = 0.6f * broad + 0.7f * SculptNoise.Blocks(x * 0.6f, z * 0.6f, seed + 35, out _);
					break;
				case SculptStyle.LavaTube:
				case SculptStyle.Ice:
					hang = 0.8f * broad + 0.15f * fine;
					break;
				default:
					hang = 0.85f * broad + 0.55f * fine * rough;
					break;
			}
			return storeys == 1 ? hang * 0.95f : hang * 1.4f + 0.9f * broad;
		}

		/// <summary>How far under the storey's top a cliff's upper edge is: broken, and lower the farther it stands into the cell.</summary>
		private float Crest(in Post p, int side, float e)
		{
			float broken = SculptNoise.Flat(p.X * 0.3f, p.Z * 0.3f, seed + 36), fine = SculptNoise.Flat(p.X * 0.9f, p.Z * 0.9f, seed + 37);
			return 1.5f * SculptNoise.Flat(p.X * 0.17f, p.Z * 0.17f, seed + 41) * (0.4f + 0.6f * broken) + SculptNoise.Smooth(0f, 1.6f, e) * (0.4f + 1.6f * broken * broken + 0.5f * fine);
		}
	}
}
