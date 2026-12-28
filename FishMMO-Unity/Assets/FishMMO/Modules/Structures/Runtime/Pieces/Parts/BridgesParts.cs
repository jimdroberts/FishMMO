using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Bridges family, 380 to 439 and on from 1480 to 1499. Numbers are stored in designs: append, never renumber.</summary>
	public enum BridgesPart
	{
		/// <summary>Humped stone bridges in one piece, 8, 14, 20 and 28 m long; both ends at the road's level.</summary>
		Hump8 = 380,
		Hump14 = 381,
		Hump20 = 382,
		Hump28 = 383,
		/// <summary>8 m of level road over one arch.</summary>
		ArchSpan = 384,
		/// <summary>8 m that climb 1 m towards +x over one arch.</summary>
		ArchRamp = 385,
		/// <summary>A pier 2 m high with cutwaters, 1.8 m along the road.</summary>
		ArchPier = 386,
		/// <summary>8 m of level road without parapets, to build on.</summary>
		ArchBare = 387,
		/// <summary>A second row of arches to stand under a high bridge: 8 m long, 6 m high, its top at the pivot.</summary>
		ArchTier = 388,
		Packhorse = 389,
		ClapperSlab = 390,
		ClapperPier = 391,
		AqueductSpan = 392,
		Causeway = 393,
		StepStone = 394,
		DwarfSpan = 395,
		DwarfPier = 396,
		DwarfGate = 397,
		/// <summary>A stone post 1.1 m high.</summary>
		Bollard = 398,
		/// <summary>A post with a lantern on an arm towards +z, 2.7 m high.</summary>
		LampPost = 399,

		TrestleSpan = 400,
		TrestleBent = 401,
		CoveredSpan = 402,
		CoveredPortal = 403,
		LogSpan = 404,
		PlankSpan = 405,
		CantileverArm = 406,
		CantileverGate = 407,
		DrawLeaf = 408,
		DrawLeafUp = 409,
		DrawFrame = 410,
		DrawFrameUp = 411,
		BoardwalkSpan = 412,
		BoardwalkBent = 413,
		BambooSpan = 414,
		BambooBent = 415,
		MoonBridge = 416,
		PontoonBoat = 417,
		PontoonSpan = 418,
		TreeTrunk = 419,
		TreeStep = 420,
		TreeDeck = 421,
		/// <summary>What holds the end of a light bridge: a wall of field stone towards the gap (−x), its top just under the way.</summary>
		Abutment = 422,
		/// <summary>3 m of crossed canes to stand under a bamboo bent.</summary>
		BambooTier = 423,

		RopeSpan12 = 424,
		RopeSpan22 = 425,
		RopeSpan36 = 426,
		RopePosts = 427,
		LianaSpan = 428,
		LianaRoot = 429,
		RootBridge = 430,
		ChainSpan16 = 431,
		ChainSpan28 = 432,
		ChainTower = 433,
		SnowBridge = 434,
		ElvenSpan = 435,
		ElvenPost = 436,
		BoneSpan = 437,
		BoneEnd = 438,
		/// <summary>One stake of a boardwalk, 2 m below the pivot and 1.2 m above it.</summary>
		Stake = 439,
		/// <summary>An arch of 8 m under a paved street 13.3 m wide, to build houses along; no parapets.</summary>
		ArchStreet = 1480,
	}

	internal static partial class BridgesParts
	{
		private const double Tau = Math.PI * 2.0;
		private static readonly Vector3 Up = new Vector3(0f, 1f, 0f);

		internal static void Add(List<BuiltinPiece> list)
		{
			AddStone(list);
			AddTimber(list);
			AddRope(list);
			AddStrange(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);
		private static Vector2 V2(float x, float y) => new Vector2(x, y);
		private static float Mix(float a, float b, float t) => a + (b - a) * t;

		/// <summary>A timber or a course of stone bent along a path in x and y, its grain running along it; z0 to z1 across.</summary>
		internal static void Strip(PieceBuilder b, IList<Vector2> path, float z0, float z1, float low, float high, float crease = 30f)
		{
			int count = path.Count;
			var net = new Vector3[count, 5];
			for (int k = 0; k < count; k++)
			{
				float x = path[k].x, y = path[k].y;
				net[k, 0] = V(x, y + low, z0);
				net[k, 1] = V(x, y + low, z1);
				net[k, 2] = V(x, y + high, z1);
				net[k, 3] = V(x, y + high, z0);
				net[k, 4] = net[k, 0];
			}
			b.Net(net, crease);
			b.Quad(net[0, 0], net[0, 1], net[0, 2], net[0, 3]);
			b.Quad(net[count - 1, 0], net[count - 1, 3], net[count - 1, 2], net[count - 1, 1]);
		}

		/// <summary>The solid of a sloping way along x from one point up or down to the other, <paramref name="half"/> to each side of z.</summary>
		private static void Slope(PieceBuilder b, float x0, float y0, float x1, float y1, float half, float thick, float z = 0f)
		{
			if (Math.Abs(y1 - y0) < 0.002f)
			{
				b.SolidBetween(x0, y0 - thick, z - half, x1, y0, z + half);
				return;
			}
			b.Push(V(0f, 0f, z), V(0f, y1 > y0 ? -90f : 90f, 0f));
			if (y1 > y0) b.Ramp(half, -x0, y0, -x1, y1, thick);
			else b.Ramp(half, x1, y1, x0, y0, thick);
			b.Pop();
		}

		/// <summary>The solids of a curved way: chords of its height.</summary>
		private static void Way(PieceBuilder b, Func<float, float> height, float x0, float x1, float half, float thick, float each = 1.6f, float z = 0f, float lift = 0f)
		{
			int count = Math.Max(1, (int)Math.Ceiling((x1 - x0) / each));
			for (int i = 0; i < count; i++)
			{
				float a = Mix(x0, x1, i / (float)count), c = Mix(x0, x1, (i + 1f) / count);
				Slope(b, a, height(a) + lift, c, height(c) + lift, half, thick, z);
			}
		}

		/// <summary>Points of a height along x.</summary>
		private static List<Vector2> Line(Func<float, float> height, float x0, float x1, int steps)
		{
			var points = new List<Vector2>();
			for (int i = 0; i <= steps; i++)
			{
				float x = Mix(x0, x1, i / (float)steps);
				points.Add(V2(x, height(x)));
			}
			return points;
		}

		/// <summary>A root or bough through points, its bark running along it.</summary>
		internal static void Bough(PieceBuilder b, IList<Vector3> path, float radius, int sides, IList<float> sizes = null)
		{
			int count = path.Count;
			var net = new Vector3[count, sides + 1];
			Vector3 side = Vector3.zero;
			for (int k = 0; k < count; k++)
			{
				Vector3 along = StructureMath.Unit(path[Math.Min(k + 1, count - 1)] - path[Math.Max(k - 1, 0)]);
				if (k == 0) side = Math.Abs(along.y) > 0.9f ? V(1f, 0f) : V(0f, 1f);
				// What is left of the last ring's side, square to the new way: so it never twists.
				side = StructureMath.Unit(side - along * Vector3.Dot(side, along));
				Vector3 other = Vector3.Cross(along, side);
				float r = radius * (sizes != null ? sizes[Math.Min(k, sizes.Count - 1)] : 1f);
				for (int i = 0; i <= sides; i++)
				{
					double a = -Tau * (i % sides) / sides;
					net[k, i] = path[k] + side * ((float)Math.Cos(a) * r) + other * ((float)Math.Sin(a) * r);
				}
			}
			b.Net(net, 60f);
			for (int i = 1; i < sides - 1; i++)
			{
				b.Triangle(net[0, 0], net[0, i + 1], net[0, i]);
				b.Triangle(net[count - 1, 0], net[count - 1, i], net[count - 1, i + 1]);
			}
		}

		private static List<Vector3> Along(IList<Vector2> path, float z, float lift = 0f)
		{
			var points = new List<Vector3>();
			foreach (Vector2 p in path) points.Add(V(p.x, p.y + lift, z));
			return points;
		}
	}
}
