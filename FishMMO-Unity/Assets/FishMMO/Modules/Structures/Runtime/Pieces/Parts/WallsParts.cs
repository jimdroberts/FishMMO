using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The parts of the Walls family, 320 to 379. Numbers are stored in designs: append, never renumber. Everything that is laid
	/// along a line is 2 m long, stands on z = 0 with its outside towards +z, and meets the next one exactly.
	/// </summary>
	public enum WallsPart
	{
		DrystoneWall = 320,
		/// <summary>A squared stack of flat stones: an end, a corner.</summary>
		DrystoneCheek = 321,
		MortaredWall = 322,
		MortaredPier = 323,
		BrickWall = 324,
		BrickPier = 325,
		SlabWall = 326,
		SlabFence = 327,
		SlabFencePost = 328,
		Wattle = 329,
		WattlePost = 330,
		Pickets = 331,
		PicketPost = 332,
		PoleFence = 333,
		PolePost = 334,
		IronFence = 335,
		IronPier = 336,
		/// <summary>Half of an iron gate, hung at the pivot, 1.35 m wide.</summary>
		IronGateLeaf = 337,
		Bamboo = 338,
		BambooPost = 339,
		PalmRib = 340,
		SnowWall = 341,
		SnowPost = 342,
		/// <summary>Sharpened stakes that cross through a log.</summary>
		StakeHedge = 343,
		RopePost = 344,
		/// <summary>Two ropes that hang from post to post.</summary>
		RopeSpan = 345,
		BoneFence = 346,
		BonePost = 347,
		Hedge = 348,
		/// <summary>A clipped ball or block of the same bush: ends and corners of a hedge.</summary>
		HedgePost = 349,
		ClearanceRow = 350,
		EarthBank = 351,
		/// <summary>A round mound of the bank's own profile: closes an end, turns a corner.</summary>
		EarthMound = 352,
		StoneStile = 353,
		Palisade = 354,
		PalisadePost = 355,
		/// <summary>A walk of planks behind a palisade, from z = −0.2 to −1.7, its top at the pivot.</summary>
		PalisadeWalk = 356,
		/// <summary>A gateway of logs, 4 m wide, 2.8 m clear and 3 m high.</summary>
		PalisadeGate = 357,
		/// <summary>Half of its gate, hung at the pivot, 1.4 m wide.</summary>
		PalisadeGateLeaf = 358,
		TimberStile = 359,

		// Curtain walls are 2 m thick: the outer face at z = 1, the inner one at z = −1, 3.2 m to a storey.
		CurtainWall = 360,
		CurtainSlit = 361,
		CurtainBatter = 362,
		CurtainBand = 363,
		/// <summary>Carries the parapet half a metre out; its top at the pivot.</summary>
		CurtainCorbels = 364,
		/// <summary>The paving of the wall walk, 2 m by 2 m, its top at the pivot.</summary>
		CurtainWalk = 365,
		/// <summary>4 m of wall with a vaulted way through, 2.8 m wide and 2.9 m high.</summary>
		CurtainGate = 366,
		/// <summary>The dressed end of a wall, at the pivot, facing +x.</summary>
		CurtainEnd = 367,
		/// <summary>A corner block, 2 m by 2 m, its own corner towards (+x, +z).</summary>
		CurtainCorner = 368,
		/// <summary>Half of a town gate, hung at the pivot, 1.4 m wide and 2.9 m high.</summary>
		TownGateLeaf = 369,
		MudWall = 370,
		MudPier = 371,
		/// <summary>A plastered wall under a little tiled roof of its own.</summary>
		RoofedWall = 372,
		RoofedPost = 373,
		GatePier = 374,
		/// <summary>A gate of five bars, hung at the pivot, 1.45 m wide.</summary>
		FieldGateLeaf = 375,
		PicketGateLeaf = 376,
		/// <summary>Carts, planks, barrels and doors thrown across a street.</summary>
		Barricade = 377,
		/// <summary>A screen of planks on props, to shoot from behind.</summary>
		Mantlet = 378,
		CurtainBatterCorner = 379,
	}

	internal static partial class WallsParts
	{
		private const float High = StructureMeasures.Storey;

		internal static void Add(List<BuiltinPiece> list)
		{
			Stone(list);
			Light(list);
			Timber(list);
			Strong(list);
		}

		/// <summary>Something that is laid end to end and falls to ruin.</summary>
		private static BuiltinPiece Panel(List<BuiltinPiece> list, WallsPart part, string name, Action<PieceBuilder> build, float weight = 1f)
		{
			BuiltinPiece piece = list.Add(part, Facing.Any, name, build, weight);
			piece.Joins = true;
			piece.Breaks = true;
			return piece;
		}

		private static void Face(PieceBuilder b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 to, int grain = -1)
		{
			if (Vector3.Dot(Vector3.Cross(q - p, r - p) + Vector3.Cross(r - p, s - p), to) >= 0f) b.Quad(p, q, r, s, grain);
			else b.Quad(s, r, q, p, grain);
		}

		private static Vector3 On(float degrees, float r, float y)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * r, y, c * r);
		}

		/// <summary>A block between two heights that is narrower at the top than at the foot.</summary>
		private static void Battered(PieceBuilder b, float x0, float x1, float y0, float y1, float foot, float head, float bevel = 0f, Faces skip = Faces.None, float endFoot = 0f)
		{
			b.Hexa(new[]
			{
				new Vector3(x0 - endFoot, y0, -foot), new Vector3(x1 + endFoot, y0, -foot), new Vector3(x0, y1, -head), new Vector3(x1, y1, -head),
				new Vector3(x0 - endFoot, y0, foot), new Vector3(x1 + endFoot, y0, foot), new Vector3(x0, y1, head), new Vector3(x1, y1, head),
			}, bevel, 0, skip);
		}

		/// <summary>
		/// Both faces of a wall of single stones, no two alike, from x0 to x1: rows from y0 to y1, the wall as thick as
		/// <paramref name="foot"/> and <paramref name="head"/> say. Stones above <paramref name="top"/> have fallen.
		/// </summary>
		private static void Stones(PieceBuilder b, float x0, float x1, float y0, float y1, float foot, float head, int rows, float least, float most, Surface surface, Func<float, float> top = null)
		{
			float At(float y) => foot + (head - foot) * (y - y0) / (y1 - y0);
			b.Use(Surface.Rock);
			if (top == null) Battered(b, x0, x1, y0, y1 - 0.02f, foot - 0.05f, head - 0.05f, 0f, Faces.Bottom);
			b.Use(surface);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, new Vector3(0f, side * 180f, 0f));
				float y = y0;
				for (int row = 0; row < rows; row++)
				{
					// Heavy ones below.
					float next = row == rows - 1 ? y1 : y0 + (y1 - y0) * (float)Math.Pow((row + 1f) / rows, 0.9) + b.Random.Between(-0.015f, 0.015f);
					float x = x0;
					while (x < x1 - 0.01f)
					{
						float w = b.Random.Between(least, most) * (1f + 0.35f * (1f - row / (float)rows)), to = x1 - x - w < least ? x1 : x + w;
						float middle = side == 0 ? (x + to) * 0.5f : -(x + to) * 0.5f;
						if (top == null || (y + next) * 0.5f < top(middle))
						{
							float g = 0.006f, l = x <= x0 ? x : x + g, r = to >= x1 ? to : to - g, out0 = b.Random.Between(-0.005f, 0.03f), out1 = b.Random.Between(-0.012f, 0.03f), deep = top == null ? 0.12f : At(y) + 0.06f;
							float j() => b.Random.Between(0f, 0.02f);
							float ends(float at) => at <= x0 || at >= x1 ? 0f : b.Random.Between(-0.02f, 0.02f);
							float el = ends(l), er = ends(r);
							b.Hexa(new[]
							{
								new Vector3(l, y + g, At(y) - deep), new Vector3(r, y + g, At(y) - deep), new Vector3(l, next - g, At(next) - deep), new Vector3(r, next - g, At(next) - deep),
								new Vector3(l + el, y + g + j(), At(y) + out0), new Vector3(r + er, y + g + j(), At(y) + out1), new Vector3(l - el, next - g - j(), At(next) + out0), new Vector3(r - er, next - g - j(), At(next) + out1),
							}, 0.022f, 0, top == null ? Faces.Back : Faces.None);
						}
						x = to;
					}
					y = next;
				}
				b.Pop();
			}
		}

		/// <summary>Stones that lie where they fell, before and behind.</summary>
		private static void Fallen(PieceBuilder b, int count, Surface surface, float reach = 0.9f, float size = 0.17f)
		{
			b.Use(surface);
			for (int i = 0; i < (b.Fine ? count : count / 2); i++)
			{
				float s = size * b.Random.Between(0.6f, 1.25f), z = b.Random.Between(0.35f, reach) * (b.Random.Chance(0.6f) ? 1f : -1f);
				b.Boulder(new Vector3(b.Random.Between(-0.85f, 0.85f), s * 0.35f, z), new Vector3(s * 1.2f, s * 0.7f, s), 0.4f, 3, -0.05f);
			}
		}
	}
}
