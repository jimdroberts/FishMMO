using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// What a hollow is seen from above, and how it changes with the height: the outline is a few simple pieces (lines and rounds
	// with a width) put together, turned, mirrored and shifted by the seed.
	internal sealed partial class AreaPlanner
	{
		/// <summary>
		/// One piece of an outline: a line from A to B, as wide at each end as it says, or a round when both are one point. In 256ths
		/// of half the area, from its middle.
		/// </summary>
		private struct Piece
		{
			public int AX, AZ, BX, BZ, WideA, WideB;
			/// <summary>Rock instead of air.</summary>
			public bool Rock;
		}

		private readonly List<Piece> pieces = new List<Piece>();
		private bool both;
		/// <summary>How the plan is laid on the area: which of its sides is the long one, and which are mirrored.</summary>
		private bool swapped, flipX, flipZ;
		/// <summary>The narrowest a piece may be, so that there is a wall, a way and the open beside one another in it.</summary>
		private int narrowest;
		private int leanX, leanZ, waist, stairs;

		/// <summary>The sixteen ways to look, in 256ths.</summary>
		private static readonly int[] round16 = { 256, 237, 181, 98, 0, -98, -181, -237, -256, -237, -181, -98, 0, 98, 181, 237 };

		private void Line(int ax, int az, int bx, int bz, int wideA, int wideB, bool rock = false)
		{
			int least = rock ? narrowest * 2 / 3 : narrowest;
			pieces.Add(new Piece { AX = ax, AZ = az, BX = bx, BZ = bz, WideA = Math.Max(least, wideA), WideB = Math.Max(least, wideB), Rock = rock });
		}

		private void Round(int x, int z, int wide, bool rock = false) => Line(x, z, x, z, wide, wide, rock);

		/// <summary>Draws the outline. Z is the long side.</summary>
		private void Draw(DungeonRandom random)
		{
			int R(int from, int to) => random.Range(from, to);
			narrowest = 1500 / Math.Min(sizeX, sizeZ);
			swapped = sizeX > sizeZ || sizeX == sizeZ && random.Chance(0.5f);
			flipX = random.Chance(0.5f);
			flipZ = random.Chance(0.5f);
			int lean = random.Range(0, 15);
			leanX = round16[lean];
			leanZ = round16[lean + 12 & 15];
			waist = R(38, 58);
			stairs = R(3, 5);
			switch (design.Plan)
			{
				case AreaPlan.Cross:
				{
					int x = R(-40, 40), z = R(-70, 30);
					Line(x, -256, x, 256, R(72, 96), R(72, 96));
					Line(-256, z, 256, z, R(66, 92), R(66, 92));
					Round(x, z, R(110, 136));
					break;
				}
				case AreaPlan.Star:
				{
					int arms = R(5, 7), first = R(0, 15);
					Round(0, 0, R(104, 130));
					for (int i = 0; i < arms; i++)
					{
						int way = first + i * 16 / arms & 15, far = R(210, 262);
						Line(0, 0, round16[way] * far >> 8, round16[way + 12 & 15] * far >> 8, R(70, 84), R(30, 44));
					}
					break;
				}
				case AreaPlan.Horseshoe:
				{
					int arm = R(150, 172), wide = R(74, 90), one = R(130, 200), other = R(130, 200);
					Line(-arm, one, -arm, -40, wide, wide);
					Line(-arm, -40, -80, -156, wide, wide + 12);
					Line(-80, -156, 80, -156, wide + 12, wide + 12);
					Line(80, -156, arm, -40, wide + 12, wide);
					Line(arm, -40, arm, other, wide, wide);
					break;
				}
				case AreaPlan.Twins:
				{
					int off = R(-46, 46), a = R(118, 136), b = R(100, 128);
					Round(-off, -256 + a, a + 12);
					Round(off, 256 - b, b + 12);
					Line(-off, -256 + a, off, 256 - b, R(40, 58), R(40, 58));
					break;
				}
				case AreaPlan.Trefoil:
				{
					int first = R(0, 15);
					Round(0, 0, R(70, 96));
					for (int i = 0; i < 3; i++)
					{
						int way = first + i * 16 / 3 & 15, wide = R(98, 126), far = 256 - wide;
						Round(round16[way] * far >> 8, round16[way + 12 & 15] * far >> 8, wide);
						Line(0, 0, round16[way] * far >> 8, round16[way + 12 & 15] * far >> 8, 70, 70);
					}
					break;
				}
				case AreaPlan.Ell:
				{
					int a = R(88, 112), b = R(80, 108);
					Line(-256 + a, -256, -256 + a, 256 - b, a, a);
					Line(-256 + a, 256 - b, 256, 256 - b, b, b);
					break;
				}
				case AreaPlan.Nave:
				{
					int wide = R(92, 112), chapels = R(2, 4);
					Line(0, -256, 0, 150, wide, wide);
					Round(0, 150, R(118, 140));
					for (int i = 0; i < chapels; i++)
					{
						int z = -200 + (2 * i + 1) * 150 / chapels + R(-10, 10);
						Line(-R(190, 250), z, R(190, 250), z, 40, 40);
					}
					break;
				}
				case AreaPlan.Fan:
					Line(R(-40, 40), -256, 0, 190, R(44, 64), R(240, 262));
					break;
				case AreaPlan.Snake:
				{
					int bends = R(3, 4), side = 160, wide = R(66, 82), x = -side + R(0, 60), z = -230;
					for (int i = 1; i <= bends; i++)
					{
						int nx = ((i & 1) == 0 ? -side : side) + R(-30, 20), nz = -230 + 460 * i / bends;
						Line(x, z, nx, nz, wide, wide = R(62, 86));
						x = nx;
						z = nz;
					}
					break;
				}
				case AreaPlan.Beads:
				{
					int count = R(3, 5), x = R(-80, 80), z = -170;
					for (int i = 0; i < count; i++)
					{
						int nx = i == 0 ? x : (x > 0 ? -1 : 1) * R(40, 150), nz = i == 0 ? z : -170 + 340 * i / (count - 1);
						Round(nx, nz, R(76, 116));
						if (i > 0)
						{
							Line(x, z, nx, nz, 46, 46);
						}
						x = nx;
						z = nz;
					}
					break;
				}
				case AreaPlan.Eight:
					// Its corners are cut off, wherever it is: see Far.
					Round(0, 0, 256);
					break;
				case AreaPlan.Coil:
				{
					int first = R(0, 15), steps = R(20, 24), wide = R(46, 54), x = 0, z = 0;
					Round(0, 0, R(76, 92));
					for (int i = 0; i <= steps; i++)
					{
						int way = first + i & 15, far = 40 + 172 * i / steps, nx = round16[way] * far >> 8, nz = round16[way + 12 & 15] * far >> 8;
						Line(x, z, nx, nz, wide, wide);
						x = nx;
						z = nz;
					}
					break;
				}
				case AreaPlan.Court:
				{
					Round(0, 0, 256);
					int x = R(-30, 30), z = R(-40, 40), wide = R(84, 108), more = R(20, 70);
					Line(x, z - more, x, z + more, wide, wide, true);
					break;
				}
				case AreaPlan.Columns:
				{
					Round(0, 0, 256);
					int count = R(4, 6), first = R(0, 15);
					for (int i = 0; i < count; i++)
					{
						int way = first + i * 16 / count & 15, far = R(120, 160);
						Round(round16[way] * far >> 8, round16[way + 12 & 15] * far >> 8, R(30, 48), true);
					}
					break;
				}
				case AreaPlan.Crescent:
				{
					Round(0, 0, 256);
					int far = R(120, 170);
					Round(far, R(-40, 40), R(140, 170), true);
					Round(far + 90, 0, 170, true);
					break;
				}
				case AreaPlan.Keyhole:
				{
					int wide = R(150, 176);
					Round(0, 256 - wide, wide);
					Line(0, 0, 0, -256, R(56, 74), R(64, 100));
					break;
				}
				case AreaPlan.Hourglass:
				{
					int z = R(-50, 50), neck = R(50, 66);
					Line(0, z, R(-40, 40), -215, neck, R(180, 250));
					Line(0, z, R(-40, 40), 215, neck, R(180, 250));
					break;
				}
				case AreaPlan.Fork:
				{
					int z = R(-40, 20), spread = R(120, 170), wide = R(70, 88);
					Line(R(-60, 60), -256, 0, z, wide, wide);
					Line(0, z, -spread, 230, wide, R(66, 90));
					Line(0, z, spread, 230, wide, R(66, 90));
					break;
				}
				case AreaPlan.Eye:
				{
					// What two rounds have in common.
					both = true;
					int off = R(120, 150);
					Round(-off, 0, 256 + off / 4);
					Round(off, 0, 256 + off / 4);
					break;
				}
			}
		}

		/// <summary>How far out a cell is in the outline, squared: 65536 is on its edge. <paramref name="wide"/> is how wide it is at this height, of 256.</summary>
		private bool Drawn(int x, int z, long wide, long uneven, bool straight)
		{
			long u = (2 * x - (sizeX - 1)) * 256L / (sizeX - 1), v = (2 * z - (sizeZ - 1)) * 256L / (sizeZ - 1);
			(u, v) = swapped ? (v, u) : (u, v);
			u = flipX ? -u : u;
			v = flipZ ? -v : v;
			bool open = both;
			foreach (Piece piece in pieces)
			{
				// The nearest of the line, in 1024ths of its length.
				long lx = piece.BX - piece.AX, lz = piece.BZ - piece.AZ, long2 = lx * lx + lz * lz, t = 0;
				if (long2 > 0)
				{
					t = Math.Max(0, Math.Min(1024, ((u - piece.AX) * lx + (v - piece.AZ) * lz) * 1024 / long2));
				}
				long du = u - piece.AX - lx * t / 1024, dv = v - piece.AZ - lz * t / 1024, w = piece.WideA + (piece.WideB - piece.WideA) * t / 1024, far;
				if (straight || design.Plan == AreaPlan.Eight)
				{
					du = Math.Abs(du);
					dv = Math.Abs(dv);
					// Straight walls with the corners cut; a long hall's ends are square.
					long most = Math.Max(Math.Max(du, dv), (du + dv) * (long2 > 0 ? 170 : 184) / 256);
					far = most * most * 65536 / (w * w);
				}
				else
				{
					far = (du * du + dv * dv) * 65536 / (w * w);
				}
				if (piece.Rock)
				{
					// Rock grows as the air round it shrinks, though only half as much.
					long thick = 256 + (256 - wide) / 2;
					open &= far > thick * thick * uneven / 65536;
				}
				else if (both)
				{
					open &= far < wide * wide * uneven / 65536;
				}
				else
				{
					open |= far < wide * wide * uneven / 65536;
				}
			}
			return open;
		}

		/// <summary>How wide it is at a height besides what its hollow says, in 256ths.</summary>
		private long Swell(int y)
		{
			int at = y * 100 / Math.Max(1, Top);
			// Over two storeys at least from narrow to wide, and never at a gate's own.
			long Between(int from, int to, long low, long high) => at <= from ? low : at >= to ? high : low + (high - low) * (at - from) / Math.Max(1, to - from);
			switch (design.Rise)
			{
				case AreaRise.Funnel:
					return Between(waist - 12, waist, 128, 256);
				case AreaRise.Chimney:
					return Between(waist, waist + 14, 256, 150);
				case AreaRise.Waist:
					return at < waist ? Between(waist - 30, waist, 256, 140) : Between(waist, waist + 30, 140, 256);
				case AreaRise.Leaning:
					return 214;
				default:
					return 256;
			}
		}

		/// <summary>How far a cell on a height is from where it would be if the hollow stood upright, in cells.</summary>
		private (int x, int z) Lean(int y)
		{
			if (design.Rise != AreaRise.Leaning)
			{
				return (0, 0);
			}
			// From one side to the other between the bottom and the roof.
			int part = (2 * y - (levels - 1)) * 256 / (levels - 1);
			return ((int)((long)leanX * part * sizeX / (256 * 256 * 12)), (int)((long)leanZ * part * sizeZ / (256 * 256 * 12)));
		}

		/// <summary>The lowest storey there is air in, where the floor goes down in great stairs from one end to the other.</summary>
		private int Bottom(int x, int z)
		{
			if (design.Rise != AreaRise.Cascade)
			{
				return 0;
			}
			int v = swapped ? flipZ ? sizeX - 1 - x : x : flipZ ? sizeZ - 1 - z : z, all = swapped ? sizeX : sizeZ, u = swapped ? z : x;
			int crooked = (SculptNoise.Whole(u * 16, v * 8, 90, seed + 7) - 32768) * all / 65536 / 5;
			int stair = Math.Max(0, Math.Min(stairs - 1, (v + crooked) * stairs / all));
			return Top * 62 / 100 * (stairs - 1 - stair) / (stairs - 1);
		}
	}
}
