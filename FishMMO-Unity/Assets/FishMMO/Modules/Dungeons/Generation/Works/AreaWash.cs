using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The light that goes through the whole of a great area: up from what shines at its bottom and down from the breaks in its
	/// roof. A lake of fire is no lamp: however high one stands over it, it lights whatever sees it. Every storey takes its light
	/// from the one before it, a little from all round, so that it goes past an isle, thins out in its shade and closes again
	/// behind it; the roof throws a part of what comes up down again.
	/// </summary>
	public sealed class AreaWash
	{
		/// <summary>The part that a roof or a floor throws back, and a cliff.</summary>
		private const float Back = 0.42f, Aside = 0.6f;
		/// <summary>What of it is left a storey on: the air takes the rest, so a high place is bright at one end and dark at the other.</summary>
		private const float On = 0.955f;
		/// <summary>The most a cell can hold, in parts of the light right over the surface.</summary>
		private const float Most = 4f;

		public readonly AreaSurface Surface;
		/// <summary>The light from below and that from above, where there is all of it.</summary>
		public readonly Vector3 Under, Over;
		private readonly int sizeX, sizeY, sizeZ;
		private readonly byte[] up, down;

		public AreaWash(AreaSurface surface, AreaWorks works)
		{
			Surface = surface;
			AreaDesign design = surface.Design;
			Under = design.BelowShines || AreaWorks.FallOf(design) == FallKind.Lava ? new Vector3(design.Air.Under.r, design.Air.Under.g, design.Air.Under.b) : Vector3.zero;
			Over = new Vector3(design.Air.Over.r, design.Air.Over.g, design.Air.Over.b);
			sizeX = surface.CountX;
			sizeZ = surface.CountZ;
			sizeY = Math.Max(1, surface.Top - surface.Bottom + 1);
			int count = sizeX * sizeY * sizeZ;
			up = new byte[count];
			down = new byte[count];
			if (count == 0)
			{
				return;
			}
			var pours = new byte[count];
			var falls = new byte[count];
			works.Shines((at, much, day) =>
			{
				int x = Mathf.FloorToInt(at.x / DungeonPlan.CellSize) - surface.FromX, y = Mathf.FloorToInt(at.y / DungeonPlan.StoreyHeight) - surface.Bottom, z = Mathf.FloorToInt(at.z / DungeonPlan.CellSize) - surface.FromZ;
				if (x >= 0 && y >= 0 && z >= 0 && x < sizeX && y < sizeY && z < sizeZ)
				{
					byte[] into = day ? falls : pours;
					int i = (y * sizeZ + z) * sizeX + x;
					into[i] = Held(Loose(into[i]) + much);
				}
			});
			Go(true, pours, falls);
			Go(false, pours, falls);
		}

		/// <summary>How much light goes up and how much down in a cell, in parts of <see cref="Under"/> and <see cref="Over"/>. What came up and was thrown back counts as going down.</summary>
		public void At(Cell c, out float rises, out float sinks, out float returns)
		{
			int x = c.X - Surface.FromX, y = c.Y - Surface.Bottom, z = c.Z - Surface.FromZ;
			rises = sinks = returns = 0f;
			if (x < 0 || y < 0 || z < 0 || x >= sizeX || y >= sizeY || z >= sizeZ)
			{
				return;
			}
			int i = (y * sizeZ + z) * sizeX + x;
			rises = Loose(up[i]);
			sinks = Loose(down[i]);
			returns = back != null ? Loose(back[i]) : 0f;
		}

		private byte[] back;

		private static byte Held(float much) => (byte)Math.Min(255, (int)(Math.Sqrt(Math.Min(Most, Math.Max(0f, much)) / Most) * 255.0 + 0.5));

		private static float Loose(byte held) => held * held * (Most / (255f * 255f));

		private CellState State(int x, int y, int z) => Surface.Plan[new Cell(x + Surface.FromX, y + Surface.Bottom, z + Surface.FromZ)];

		private bool Mine(in CellState s) => s.Space == Surface.Space.Id && s.Use != CellUse.Empty;

		/// <summary>Whether nothing lies between a cell and the one under it: that one goes on upward.</summary>
		private static bool Through(in CellState over) => over.Use == CellUse.Air || over.Use == CellUse.StairAir || over.Use == CellUse.Hole;

		private void Go(bool rising, byte[] pours, byte[] falls)
		{
			int floor = sizeX * sizeZ;
			bool shines = Under.x + Under.y + Under.z > 0f;
			// Two that go the same way at once: the light itself, and on the way down what the roof and the isles throw back of the light from below.
			var mine = new bool[floor];
			var open = new bool[floor];
			var mineBefore = new bool[floor];
			var light = new float[floor];
			var before = new float[floor];
			var other = new float[floor];
			var otherBefore = new float[floor];
			if (!rising)
			{
				back = new byte[floor * sizeY];
			}
			for (int step = 0; step < sizeY; step++)
			{
				int y = rising ? step : sizeY - 1 - step;
				for (int i = 0; i < floor; i++)
				{
					CellState s = State(i % sizeX, y, i / sizeX);
					mine[i] = Mine(s);
					// Whether one can go from here to the storey before: down through this cell's own floor, or up through the next one's.
					if (rising)
					{
						open[i] = mine[i] && Through(s);
					}
					else
					{
						bool on = y + 1 < sizeY;
						CellState above = on ? State(i % sizeX, y + 1, i / sizeX) : default;
						open[i] = mine[i] && on && Mine(above) && Through(above);
					}
				}
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						int i = z * sizeX + x, at = (y * sizeZ + z) * sizeX + x;
						if (!mine[i])
						{
							light[i] = other[i] = 0f;
							continue;
						}
						float sum = 0f, second = 0f, weight = 0f;
						for (int oz = -1; oz <= 1 && step > 0; oz++)
						{
							for (int ox = -1; ox <= 1; ox++)
							{
								float share = ox == 0 && oz == 0 ? 0.28f : ox == 0 || oz == 0 ? 0.12f : 0.06f;
								int nx = x + ox, nz = z + oz;
								if (nx < 0 || nz < 0 || nx >= sizeX || nz >= sizeZ)
								{
									continue;
								}
								int n = nz * sizeX + nx;
								if (!mineBefore[n] && !mine[n])
								{
									continue;
								}
								// First straight and then aside, or aside and then straight.
								bool passes = mineBefore[n] && (open[n] && mine[n] || open[i] && mineBefore[i]);
								weight += share;
								if (passes)
								{
									sum += before[n] * share;
									second += otherBefore[n] * share;
								}
							}
						}
						// A cliff takes some of what falls on it and throws the rest on.
						float lost = 1f - weight, mean = weight > 0f ? 1f / weight : 0f;
						sum = (sum + sum * mean * lost * Aside) * On;
						second = (second + second * mean * lost * Aside) * On;
						if (rising)
						{
							if (y == 0 && shines && Surface.Design.BelowShines && Surface.Open(x + Surface.FromX, z + Surface.FromZ))
							{
								sum = 1f;
							}
							sum += Loose(pours[at]);
							up[at] = Held(sum);
						}
						else
						{
							sum += Loose(falls[at]);
							second += Loose(pours[at]);
							if (!open[i])
							{
								// Under a roof, or under an isle.
								second += Loose(up[at]) * Back;
							}
							down[at] = Held(sum);
							back[at] = Held(second);
						}
						light[i] = sum;
						other[i] = second;
					}
				}
				(light, before) = (before, light);
				(other, otherBefore) = (otherBefore, other);
				(mine, mineBefore) = (mineBefore, mine);
			}
		}
	}
}
