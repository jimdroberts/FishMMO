using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Where the pieces go that are described by themselves (AreaPiece), and what whoever makes one can use.
	public sealed partial class AreaWorks
	{
		/// <summary>Like chance, but always the same for the same numbers: 0..1.</summary>
		public static float Noise(int x, int y, int z, int seed) => SculptNoise.Hash(x, y, z, seed);

		/// <summary>How high the area's lowest ground lies, and the surface of what is below.</summary>
		public float LowestGround => Bottom;
		public float BelowSurface => Bottom + Design.Surface;

		/// <summary>The roof's height over a place.</summary>
		public float RoofAt(Vector3 at)
		{
			float top = rock.Roof(at);
			return Mathf.Abs(top - at.y) < 9f ? top : at.y;
		}

		/// <summary>A place on a piece's cliff: metres to the right, up from its foot, and out of its line on the plan.</summary>
		public Vector3 OnCliff(PieceSpot spot, float along, float up, float out_) => new Face(spot.Wall).At(along, up, out_);

		/// <summary>How far its cliff really stands out there.</summary>
		public float Depth(PieceSpot spot, float along, float up) => rock.Depth(spot.Wall, along, Mathf.Max(0.4f, up));

		/// <summary>How far its cliff stands out at most between two heights.</summary>
		public float Depth(PieceSpot spot, float from, float to, bool most) => Farthest(new Thing { Wall = spot.Wall }, from, to);

		/// <summary>A flame with its light in the air round it.</summary>
		public void Flame(Vector3 foot, float high, Color colour, float bright = 1f)
		{
			for (int i = 0; i < 5; i++)
			{
				float a = i * 1.257f, off = i == 0 ? 0f : high * 0.13f, tall = high * (i == 0 ? 1f : 0.5f + 0.09f * i);
				Vector3 at = foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * off;
				Lit.Colour = new Vector4(colour.r * 3.2f * bright, colour.g * 3.2f * bright, colour.b * 3.2f * bright, 1f);
				Lit.Pivot = new Vector4(at.x, at.y, at.z, 9 + i * 4);
				Lit.Axis = new Vector4(0f, 1f, 0f, high * 0.02f);
				Lit.Rod(new[] { at, at + Vector3.up * (tall * 0.16f), at + new Vector3(high * 0.03f, tall * 0.45f, 0f), at + new Vector3(-high * 0.02f, tall * 0.78f, high * 0.03f), at + Vector3.up * tall }, new[] { high * 0.05f, high * 0.13f, high * 0.10f, high * 0.045f, 0.004f }, 7);
			}
			Lit.Still();
			Air.Colour = Of(colour, 0.9f, 0.3f);
			Air.Beam(foot, foot + Vector3.up * (high * 2.2f), high * 0.5f, high * 0.16f, 4);
		}

		/// <summary>A line that sags between two places.</summary>
		public static Vector3[] Sagging(Vector3 from, Vector3 to, float sag, int parts)
		{
			var line = new Vector3[parts + 1];
			for (int i = 0; i <= parts; i++)
			{
				float t = (float)i / parts;
				line[i] = Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
			}
			return line;
		}

		/// <summary>The same width all along.</summary>
		public static float[] Even(int count, float wide)
		{
			var widths = new float[count];
			Array.Fill(widths, wide);
			return widths;
		}

		/// <summary>A wheel with teeth, lying or standing, that turns; how fast in whole numbers, under 0 the other way round. Painted, not of the kit's.</summary>
		public void Gear(Vector3 middle, Quaternion turn, float wide, float thick, int teeth, Color colour, int speed)
		{
			Vector3 axis = turn * Vector3.up;
			Paint.Pivot = new Vector4(middle.x, middle.y, middle.z, speed);
			Paint.Axis = new Vector4(axis.x, axis.y, axis.z, 0f);
			Dye(colour, 1f, -1f);
			Paint.Hoop(middle, turn, wide * 0.82f, wide * 0.22f, thick, teeth);
			Paint.Hoop(middle, turn, wide * 0.24f, wide * 0.16f, thick * 1.5f, 10);
			for (int i = 0; i < teeth; i++)
			{
				Quaternion round = turn * Quaternion.Euler(0f, 360f * i / teeth, 0f);
				Paint.Block(middle + round * new Vector3(0f, 0f, wide * 0.985f), new Vector3(wide * 1.35f / teeth, thick * 0.42f, wide * 0.065f), round);
			}
			Dye(colour, 0.7f, -1f);
			for (int i = 0; i < 6; i++)
			{
				Quaternion round = turn * Quaternion.Euler(0f, 60f * i, 0f);
				Paint.Block(middle + round * new Vector3(0f, 0f, wide * 0.52f), new Vector3(wide * 0.05f, thick * 0.3f, wide * 0.24f), round);
			}
			Paint.Still();
		}

		private void Pieces(AreaWork work, DungeonRandom random)
		{
			AreaPiece piece = work.Piece;
			var last = new List<Vector3>();
			float apart = piece.Apart * piece.Apart;
			bool Close(Vector3 at)
			{
				foreach (Vector3 other in last)
				{
					if ((other - at).sqrMagnitude < apart)
					{
						return true;
					}
				}
				return false;
			}
			float High(float room, float size) => Mathf.Min(room, random.Range(piece.Least, piece.Most) * size);
			void Put(Vector3 at, Vector3 way, float high, Vector3 to = default, AreaSites.Wall wall = default, bool onWall = false)
			{
				last.Add(at);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = piece, At = at, To = to, Way = way, High = high, Wide = work.Size, Seed = random.Range(0, 99999), Wall = wall, OnWall = onWall });
			}
			switch (piece.Place)
			{
				case PiecePlace.Wall:
					foreach (AreaSites.Wall wall in sites.Walls)
					{
						int high = wall.High - wall.Low + 1;
						var at = new Vector3((wall.X + 0.5f + Sides.X[wall.Side] * 0.5f) * Size, wall.Low * Storey, (wall.Z + 0.5f + Sides.Z[wall.Side] * 0.5f) * Size);
						if (high < piece.Cliff || wall.Walk && (wall.Door || !piece.Walks) || !wall.Walk && !piece.Depths || !(piece.Groves ? Grove(at.x, at.z, work.Much * piece.Share, 40 + piece.Name.Length, 0.07f) : random.Chance(piece.Share * work.Much)) || Close(at))
						{
							continue;
						}
						Put(at, -Sides.Out(wall.Side), high * Storey, default, wall, true);
					}
					break;
				case PiecePlace.Corner:
					foreach (Cell deck in sites.Decks)
					{
						for (int corner = 0; corner < 4; corner++)
						{
							if (random.Chance(piece.Share * work.Much * Thinned) && sites.Corner(deck, corner, out Vector3 at, out Vector3 out_) && !Close(at))
							{
								Put(at, out_, High(4.4f, work.Size));
							}
						}
					}
					break;
				case PiecePlace.Walk:
					foreach (Cell deck in sites.Decks)
					{
						Vector3 at = DungeonPlan.World(deck) + Vector3.up * (plan[deck].Rise * DungeonPlan.Quarter);
						if (piece.Groves ? Grove(at.x, at.z, work.Much * piece.Share, 60 + piece.Name.Length, 0.1f) : random.Chance(piece.Share * work.Much * Thinned))
						{
							Put(at, Vector3.up, High(3f, 1f));
						}
					}
					break;
				case PiecePlace.Roof:
					foreach (AreaSites.Head head in sites.Heads)
					{
						var at = new Vector3((head.X + random.Range(0.2f, 0.8f)) * Size, (head.Storey + 1) * Storey, (head.Z + random.Range(0.2f, 0.8f)) * Size);
						if (head.Clear >= piece.Storeys && random.Chance(piece.Share * work.Much) && !Close(at))
						{
							Put(at, Quaternion.Euler(0f, Turn(random), 0f) * Vector3.forward, High(head.Clear * Storey - 4f, work.Size));
						}
					}
					break;
				case PiecePlace.Span:
					Across(piece, work, random, Close, (at, to, way) => Put(at, way, (to - at).magnitude, to));
					break;
				default:
					for (int i = Mathf.Max(1, Mathf.RoundToInt(sites.Heads.Count * piece.Share * work.Much)); i > 0; i--)
					{
						Vector3 near = sites.Middle + new Vector3(random.Range(-0.5f, 0.5f) * Surface.CountX * Size, 0f, random.Range(-0.5f, 0.5f) * Surface.CountZ * Size);
						if (!sites.Take(piece.Storeys, piece.Round, near, random, 12f, out Vector3 at, out int free, Dry && piece.Place == PiecePlace.Open && !piece.Passes))
						{
							break;
						}
						at.y = Bottom;
						float room = free * Storey - Design.Surface, high = High(room - 1.5f, work.Size);
						if (piece.Place == PiecePlace.Air)
						{
							at.y = BelowSurface + Mathf.Min(random.Range(piece.From, piece.To) * room, room - high - 1f);
						}
						Put(at, Toward(at), high);
					}
					break;
			}
		}

		/// <summary>Finds places where a line can go from one cliff to the one across, over whoever walks under it.</summary>
		private void Across(AreaPiece piece, in AreaWork work, DungeonRandom random, Predicate<Vector3> close, Action<Vector3, Vector3, Vector3> put)
		{
			const int Longest = 24;
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				if (!random.Chance(piece.Share * work.Much))
				{
					continue;
				}
				int storey = random.Range(wall.Low + (wall.Walk ? 1 : 0), wall.High), cells = 0;
				if (storey > wall.High)
				{
					continue;
				}
				var c = new Cell(wall.X, storey, wall.Z);
				while (cells <= Longest && sites.Mine(c) && plan[c].Use == CellUse.Air)
				{
					cells++;
					c = c.Step(wall.Side + 2 & 3);
				}
				if (cells < 3 || cells > Longest || sites.Mine(c))
				{
					continue;
				}
				Vector3 out_ = Sides.Out(wall.Side), at = new Vector3((wall.X + 0.5f) * Size, storey * Storey + random.Range(2.6f, 4.4f), (wall.Z + 0.5f) * Size) + out_ * (Half - 0.4f), to = at - out_ * (cells * Size - 0.8f);
				if (!close(at))
				{
					put(at, to, -out_);
				}
			}
		}
	}
}
