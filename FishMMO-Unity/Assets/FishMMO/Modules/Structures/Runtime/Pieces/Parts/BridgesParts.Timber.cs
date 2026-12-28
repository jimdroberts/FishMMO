using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Bridges of timber and bamboo. The road runs along x; y = 0 is what a player walks on at the ends.</summary>
	internal static partial class BridgesParts
	{
		/// <summary>How far below the road the caps of the bents lie.</summary>
		internal const float TrestleCap = -0.42f, BoardwalkCap = -0.2f, BambooCap = -0.24f;

		internal static readonly Func<float, float> Flat = x => 0f;

		private static void AddTimber(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 2; i++)
			{
				int kind = i;
				list.Add(BridgesPart.TrestleSpan, Facing.Any, "Trestle Span " + (i + 1), b => TrestleSpan(b, kind)).Joins = true;
				list.Add(BridgesPart.BoardwalkSpan, Facing.Any, "Boardwalk Span " + (i + 1), b => BoardwalkSpan(b, kind)).Joins = true;
				list[list.Count - 1].Ruin = b => BoardwalkRuin(b, kind);
			}
			list.Add(BridgesPart.TrestleBent, Facing.Any, "Trestle Bent", TrestleBent);
			BuiltinPiece covered = list.Add(BridgesPart.CoveredSpan, Facing.Any, "Covered Span", b => CoveredSpan(b, false));
			covered.Joins = true;
			covered.Ruin = b => CoveredSpan(b, true);
			list.Add(BridgesPart.CoveredPortal, Facing.Any, "Covered Portal", CoveredPortal);
			list.Add(BridgesPart.LogSpan, Facing.Any, "Log Span", LogSpan).Ruin = b => LogHalves(b);
			list.Add(BridgesPart.PlankSpan, Facing.Any, "Plank Span", PlankSpan);
			list.Add(BridgesPart.CantileverArm, Facing.Any, "Cantilever Arm", CantileverArm);
			list.Add(BridgesPart.CantileverGate, Facing.Any, "Cantilever Gate", CantileverGate);
			list.Add(BridgesPart.DrawLeaf, Facing.Any, "Draw Leaf", b => DrawLeaf(b, false));
			list.Add(BridgesPart.DrawLeafUp, Facing.Any, "Draw Leaf Up", b => DrawLeaf(b, true));
			list.Add(BridgesPart.DrawFrame, Facing.Any, "Draw Frame", b => DrawFrame(b, false));
			list.Add(BridgesPart.DrawFrameUp, Facing.Any, "Draw Frame Up", b => DrawFrame(b, true));
			list.Add(BridgesPart.BoardwalkBent, Facing.Any, "Boardwalk Bent", BoardwalkBent);
			list.Add(BridgesPart.BambooSpan, Facing.Any, "Bamboo Span", BambooSpan).Joins = true;
			list.Add(BridgesPart.BambooBent, Facing.Any, "Bamboo Bent", BambooBent);
			list.Add(BridgesPart.BambooTier, Facing.Any, "Bamboo Tier", BambooTier);
			list.Add(BridgesPart.Stake, Facing.Any, "Boardwalk Stake", Stake).Ruin = StakeRuin;
			list.Add(BridgesPart.MoonBridge, Facing.Any, "Moon Bridge", MoonBridge);
			list.Add(BridgesPart.PontoonBoat, Facing.Any, "Pontoon Boat", PontoonBoat);
			list.Add(BridgesPart.PontoonSpan, Facing.Any, "Pontoon Span", PontoonSpan).Joins = true;
			list.Add(BridgesPart.TreeTrunk, Facing.Any, "Stair Trunk", TreeTrunk);
			list.Add(BridgesPart.TreeStep, Facing.Any, "Tree Step", TreeStep);
			list.Add(BridgesPart.TreeDeck, Facing.Any, "Tree Deck", TreeDeck);
		}

		/// <summary>Boards laid across a way, each a little different; from afar one strip.</summary>
		internal static void Boards(PieceBuilder b, Func<float, float> height, float x0, float x1, float half, float each, float thick, float uneven = 0.04f, Surface surface = Surface.Planks, float gap = 0.012f)
		{
			b.Use(surface);
			if (b.Level > 1)
			{
				Strip(b, Line(height, x0, x1, Math.Max(1, (int)((x1 - x0) / 2.5f))), -half, half, -thick, 0f);
				return;
			}
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / (b.Fine ? each : each * 2.2f)));
			for (int i = 0; i < count; i++)
			{
				float a = Mix(x0, x1, i / (float)count) + (i == 0 ? 0f : gap * 0.5f), c = Mix(x0, x1, (i + 1f) / count) - (i == count - 1 ? 0f : gap * 0.5f), ya = height(a), yc = height(c);
				float l = -half - b.Random.Between(-0.2f, 1f) * uneven, r = half + b.Random.Between(-0.2f, 1f) * uneven, up = b.Fine ? b.Random.Between(-0.006f, 0.006f) : 0f;
				b.Hexa(new[] { V(a, ya - thick, l), V(c, yc - thick, l), V(a, ya + up, l), V(c, yc + up, l), V(a, ya - thick, r), V(c, yc - thick, r), V(a, ya + up, r), V(c, yc + up, r) }, b.Fine ? 0.008f : 0f, 2, PieceBuilder.Faces.None, true);
			}
		}

		/// <summary>Posts, a hand rail and a lower rail along one side of a way, with their solid.</summary>
		private static void SideRail(PieceBuilder b, Func<float, float> height, float x0, float x1, float z, float high, float spacing, float stout = 0.1f, bool brace = false, float foot = -0.3f)
		{
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / spacing));
			b.Use(Surface.Timber);
			for (int i = 0; i <= count; i++)
			{
				float x = Mix(x0 + stout * 0.5f, x1 - stout * 0.5f, i / (float)count), y = height(x);
				b.Box(x - stout * 0.5f, y + foot, z - stout * 0.5f, x + stout * 0.5f, y + high + 0.06f, z + stout * 0.5f, 0.012f, 1);
				if (i == count) break;
				float n = Mix(x0 + stout * 0.5f, x1 - stout * 0.5f, (i + 1f) / count), yn = height(n);
				float ra = i == 0 ? x0 : x, rn = i == count - 1 ? x1 : n;
				b.Beam(V(ra, height(ra) + high - 0.05f, z), V(rn, height(rn) + high - 0.05f, z), stout * 0.8f, 0.09f, Up, 0.012f);
				if (!b.Middling) continue;
				if (brace) b.Beam(V(x, y + 0.08f, z), V(n, yn + high - 0.12f, z), stout * 0.5f, 0.07f, Up, 0.008f);
				else b.Beam(V(ra, height(ra) + high * 0.5f, z), V(rn, height(rn) + high * 0.5f, z), stout * 0.55f, 0.08f, Up, 0.01f);
			}
			Way(b, height, x0, x1, 0.06f, high + 0.2f, 2f, z, high);
		}

		/// <summary>4 m of plank road, 2.6 m wide between its rails, on three bearers.</summary>
		private static void TrestleSpan(PieceBuilder b, int kind)
		{
			Boards(b, Flat, -2f, 2f, 1.42f, 0.25f, 0.07f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(-2f, -0.42f, k * 1.12f - 0.12f, 2f, -0.07f, k * 1.12f + 0.12f, 0.02f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Timber);
				if (b.Middling) b.Box(-2f, 0f, side * 1.24f - 0.07f, 2f, 0.13f, side * 1.24f + 0.07f, 0.015f, 0);
				SideRail(b, Flat, -2f, 2f, side * 1.42f, 1.02f, 2f, 0.12f, kind == 1);
				if (!b.Fine) continue;
				for (int i = 0; i < 2; i++) b.Beam(V(-1.94f + i * 3.88f, -0.32f, side * 1.86f), V(-1.94f + i * 3.88f, 0.62f, side * 1.46f), 0.08f, 0.08f, V(1f, 0f, 0f), 0.012f);
			}
			b.SolidBetween(-2f, -0.42f, -1.44f, 2f, 0f, 1.44f);
		}

		/// <summary>3 m of a bent below the pivot: a cap, two raking legs, a post between them, crossed braces.</summary>
		private static void TrestleBent(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Box(-0.16f, -0.3f, -1.85f, 0.16f, 0f, 1.85f, 0.025f, 2);
			b.Beam(V(0f, -0.28f), V(0f, -3.05f), 0.26f, 0.26f, V(1f, 0f, 0f), 0.03f);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Beam(V(0f, -0.28f, side * 1.25f), V(0f, -3.05f, side * 1.95f), 0.26f, 0.28f, V(1f, 0f, 0f), 0.03f);
				if (b.Middling) b.Beam(V(side * 0.17f, -0.55f, -1.45f * side), V(side * 0.17f, -2.6f, 1.95f * side), 0.07f, 0.2f, V(1f, 0f, 0f), 0.015f);
				if (b.Fine)
				{
					b.Use(Swatch.Iron);
					b.Round(V(side * 0.2f, -0.62f, -1.36f * side), V(side * 0.235f, -0.62f, -1.36f * side), 0.04f, 0.035f, 6);
					b.Round(V(side * 0.2f, -2.52f, 1.83f * side), V(side * 0.235f, -2.52f, 1.83f * side), 0.04f, 0.035f, 6);
					b.Use(Surface.Timber);
				}
			}
			b.Box(-0.13f, -2.75f, -2.02f, 0.13f, -2.5f, 2.02f, 0.02f, 2);
			b.SolidBetween(-0.2f, -3f, -1.7f, 0.2f, 0f, 1.7f);
		}

		/// <summary>
		/// 4 m of a covered bridge: road, lattice sides boarded up to the light gap, tie beams and roof; 2.9 m wide inside. In
		/// ruin the frame still stands, without its cover and with half of its boards.
		/// </summary>
		private static void CoveredSpan(PieceBuilder b, bool ruin)
		{
			const float half = 1.62f, plate = 2.95f, ridge = 4.35f;
			Boards(b, Flat, -2f, 2f, half - 0.08f, 0.3f, 0.07f, 0f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(-2f, -0.42f, k * 1.35f - 0.13f, 2f, -0.07f, k * 1.35f + 0.13f, 0.02f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * half;
				b.Use(Surface.Timber);
				b.Box(-2f, -0.4f, z - 0.1f, 2f, 0.16f, z + 0.1f, 0.02f, 0);
				b.Box(-2f, plate - 0.24f, z - 0.1f, 2f, plate, z + 0.1f, 0.02f, 0);
				b.Box(-2f, 1.62f, z - 0.06f, 2f, 1.76f, z + 0.13f, 0.012f, 0);
				for (int i = 0; i < 2; i++)
				{
					float x = -1f + i * 2f;
					b.Box(x - 0.1f, 0.1f, z - 0.11f, x + 0.1f, plate - 0.2f, z + 0.09f, 0.015f, 1);
				}
				// The lattice: planks crossed at the same angle from end to end, so that spans run on into one another.
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					if (ruin && (i * 3 + side) % 4 == 0) continue;
					float x = -2f + i;
					Diagonal(b, x, 0.15f, x + 1f, plate - 0.22f, z - side * 0.03f);
					Diagonal(b, x + 1f, 0.15f, x, plate - 0.22f, z - side * 0.085f);
				}
				b.Use(Surface.Planks);
				int boards = b.Fine ? 16 : 1;
				for (int i = 0; i < boards; i++)
				{
					float a = -2f + 4f * i / boards, c = -2f + 4f * (i + 1) / boards, low = -0.5f - (b.Fine ? b.Random.Between(0f, 0.08f) : 0f);
					if (ruin && (!b.Fine || PieceBuilder.Noise(V(i * 0.45f, side * 3f), 5) < 0.52f)) continue;
					b.Box(a, low, side > 0 ? z + 0.09f : z - 0.12f, c - (i == boards - 1 ? 0f : 0.008f), 1.68f, side > 0 ? z + 0.12f : z - 0.09f, 0f, 1);
				}
				b.SolidBetween(-2f, -0.4f, z - 0.13f, 2f, plate, z + 0.13f);
				// The roof: rafters, then the cover a hand's breadth beyond the wall.
				float run = half + 0.55f, slope = (ridge - plate) / half, eave = ridge - run * slope;
				b.Use(Surface.Timber);
				for (int i = 0; i < 4 && b.Middling; i++) if (!ruin || (i + side) % 3 != 0) b.Beam(V(-1.5f + i, eave - 0.02f, side * run), V(-1.5f + i, ridge - 0.06f, 0f), 0.1f, 0.14f, Up, 0.012f);
				if (ruin) continue;
				b.Use(Surface.Shingle);
				Vector3 lo = V(-2f, eave + 0.05f, side * run), hi = V(-2f, ridge + 0.06f, 0f), along = V(4f, 0f);
				int courses = b.Fine ? 7 : 1;
				for (int i = 0; i < courses; i++)
				{
					Vector3 a = lo + (hi - lo) * (i / (float)courses), c = lo + (hi - lo) * ((i + 1f) / courses);
					a.y += b.Fine ? 0.045f : 0f;
					if (side > 0) b.Quad(a + along, c + along, c, a, 0);
					else b.Quad(a, c, c + along, a + along, 0);
					if (!b.Fine) continue;
					Vector3 d = V(0f, -0.045f);
					if (side > 0) b.Quad(a + along + d, a + along, a, a + d, 0);
					else b.Quad(a + d, a, a + along, a + along + d, 0);
				}
				b.Use(Surface.Planks);
				if (side > 0) b.Quad(lo, hi, hi + along, lo + along, 0);
				else b.Quad(lo + along, hi + along, hi, lo, 0);
			}
			b.Use(Surface.Timber);
			b.Box(-2f, ridge - 0.02f, -0.1f, 2f, ridge + 0.12f, 0.1f, 0.03f, 0);
			for (int i = 0; i < 2; i++)
			{
				float x = -1f + i * 2f;
				b.Box(x - 0.09f, plate - 0.2f, -half, x + 0.09f, plate, half, 0.015f, 2);
				if (!b.Middling) continue;
				b.Box(x - 0.07f, plate, -0.07f, x + 0.07f, ridge - 0.05f, 0.07f, 0.012f, 1);
				for (int side = -1; side <= 1; side += 2) b.Beam(V(x, 2.25f, side * (half - 0.08f)), V(x, plate - 0.14f, side * (half - 0.62f)), 0.09f, 0.1f, V(1f, 0f, 0f), 0.012f);
			}
			b.SolidBetween(-2f, -0.42f, -half, 2f, 0f, half);
		}

		private static void Diagonal(PieceBuilder b, float x0, float y0, float x1, float y1, float z) => b.Beam(V(x0, y0, z), V(x1, y1, z), 0.05f, 0.17f, Up, 0f);

		/// <summary>The front of a covered bridge at its end: a boarded gable over an arched way, 2.6 m high; the outside towards +x.</summary>
		private static void CoveredPortal(PieceBuilder b)
		{
			const float half = 1.95f, plate = 2.95f, ridge = 4.62f;
			var outline = new List<Vector2> { V2(-half, -0.45f), V2(-half, plate - 0.2f), V2(0f, ridge), V2(half, plate - 0.2f), V2(half, -0.45f), V2(1.32f, -0.45f), V2(1.32f, 2.0f) };
			int bend = b.Fine ? 10 : 5;
			for (int i = 1; i < bend; i++)
			{
				double a = Math.PI * i / bend;
				outline.Add(V2((float)Math.Cos(a) * 1.32f, 2.0f + (float)Math.Sin(a) * 0.85f));
			}
			outline.Add(V2(-1.32f, 2.0f));
			outline.Add(V2(-1.32f, -0.45f));
			b.Push(Vector3.zero, V(0f, 90f, 0f));
			b.Use(Surface.Planks);
			b.Extrude(outline, -0.05f, 0.08f, 0f, 1);
			b.Use(Surface.Timber);
			// The frame of the way, and bargeboards along both slopes.
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 1.32f - 0.08f, -0.45f, -0.08f, side * 1.32f + 0.08f, 2.02f, 0.14f, 0.015f, 1);
				b.Box(side * (half - 0.06f) - 0.09f, -0.45f, -0.08f, side * (half - 0.06f) + 0.09f, plate - 0.25f, 0.12f, 0.015f, 1);
				b.Beam(V(side * (half + 0.3f), plate - 0.42f, 0.1f), V(0f, ridge + 0.08f, 0.1f), 0.12f, 0.24f, Up, 0.02f);
				b.SolidBetween(side > 0 ? 1.26f : -half, -0.4f, -0.1f, side > 0 ? half : -1.26f, plate, 0.14f);
			}
			var rim = new List<Vector3>();
			for (int i = 0; i <= bend; i++)
			{
				double a = Math.PI * i / bend;
				rim.Add(V((float)Math.Cos(a) * 1.34f, 2.0f + (float)Math.Sin(a) * 0.88f, 0.03f));
			}
			b.Sweep(rim, new[] { V2(-0.1f, -0.06f), V2(-0.1f, 0.06f), V2(0.1f, 0.06f), V2(0.1f, -0.06f) }, V(0f, 0f, 1f));
			if (b.Middling)
			{
				b.Box(-0.34f, 3.35f, 0.06f, 0.34f, 3.42f, 0.14f, 0.01f, 0);
				b.Use(Swatch.Soot);
				b.Box(-0.26f, 3.42f, 0.07f, 0.26f, 3.85f, 0.095f, 0f, 1);
				b.Use(Surface.Timber);
				b.Box(-0.30f, 3.42f, 0.07f, -0.24f, 3.88f, 0.14f, 0.01f, 1);
				b.Box(0.24f, 3.42f, 0.07f, 0.30f, 3.88f, 0.14f, 0.01f, 1);
				b.Box(-0.34f, 3.86f, 0.06f, 0.34f, 3.94f, 0.16f, 0.01f, 0);
				for (int i = 0; i < 4 && b.Fine; i++) b.Box(-0.25f, 3.46f + i * 0.1f, 0.09f, 0.25f, 3.5f + i * 0.1f, 0.125f, 0.004f, 0);
			}
			b.SolidBetween(-1.4f, 2.7f, -0.1f, 1.4f, ridge - 0.4f, 0.14f);
			b.Pop();
		}

		/// <summary>One felled tree from bank to bank, 8 m, its top hewn flat to walk on and a hand rope on stakes.</summary>
		private static void LogSpan(PieceBuilder b)
		{
			Trunk(b, -4.3f, 4.3f, false, false);
			HandRope(b, -3.9f, 3.9f, 0.46f, 4);
			HandRope(b, -3.9f, 3.9f, -0.46f, 4);
			b.SolidBetween(-4.3f, -0.8f, -0.42f, 4.3f, 0f, 0.42f);
		}

		private static void LogHalves(PieceBuilder b)
		{
			b.Push(V(0f, -0.1f), V(0f, 0f, -9f));
			Trunk(b, -4.3f, -0.6f, false, true);
			b.Pop();
			b.Push(V(0f, -0.4f), V(0f, 4f, 13f));
			Trunk(b, 0.5f, 4.3f, true, false);
			b.Pop();
		}

		private static void Trunk(PieceBuilder b, float x0, float x1, bool tornLeft, bool tornRight)
		{
			int sides = b.Sides(14), rings = b.Fine ? 14 : 6;
			var net = new Vector3[rings + 1, sides + 1];
			var hewn = new Vector3[rings + 1, 3];
			for (int i = 0; i <= rings; i++)
			{
				float x = Mix(x0, x1, i / (float)rings), r = 0.56f - 0.012f * x;
				bool torn = i == 0 && tornLeft || i == rings && tornRight;
				float cut = 0.42f, from = (float)Math.Asin(cut / r);
				for (int j = 0; j <= sides; j++)
				{
					double a = from + (Tau - 2 * from) * j / sides;
					float bump = 1f + 0.10f * (PieceBuilder.Noise(V(x * 0.9f, (float)Math.Sin(a) * 1.6f, (float)Math.Cos(a) * 1.6f), 4) - 0.5f) * (j == 0 || j == sides ? 0f : 1f);
					float shag = torn ? (PieceBuilder.Noise(V((float)Math.Sin(a) * 6f, (float)Math.Cos(a) * 6f), 2) - 0.5f) * 1.1f : 0f;
					net[i, sides - j] = V(x + shag, ((float)Math.Cos(a) * bump - (float)Math.Cos(from)) * r, (float)Math.Sin(a) * bump * r);
				}
				hewn[i, 0] = net[i, sides];
				hewn[i, 1] = V(net[i, 0].x, 0.012f * (PieceBuilder.Noise(V(x * 2.3f, 0f), 8) - 0.5f), 0f);
				hewn[i, 2] = net[i, 0];
			}
			b.Use(Surface.Log);
			b.Net(net, 55f);
			b.Use(Surface.Planks);
			b.Net(hewn, 60f);
			b.Use(Surface.Timber);
			for (int e = 0; e < 2; e++)
			{
				int i = e == 0 ? 0 : rings;
				Vector3 mid = V(net[i, 0].x, -0.45f, 0f);
				for (int j = 0; j < sides; j++)
				{
					if (e == 0) b.Triangle(mid, net[i, j], net[i, j + 1]);
					else b.Triangle(mid, net[i, j + 1], net[i, j]);
				}
				if (e == 0) b.Triangle(mid, net[i, sides], net[i, 0]);
				else b.Triangle(mid, net[i, 0], net[i, sides]);
			}
			// Stubs of branches.
			b.Use(Surface.Log);
			for (int i = 0; i < 4 && b.Middling; i++)
			{
				float x = -3.1f + i * 2.05f, side = i % 2 == 0 ? 1f : -1f;
				if (x < x0 + 0.3f || x > x1 - 0.3f) continue;
				b.Round(V(x, -0.5f, side * 0.42f), V(x + 0.12f, -0.28f - 0.12f * i, side * (0.72f + 0.05f * i)), 0.10f, 0.075f, 7);
			}
		}

		/// <summary>Stakes along one side with a rope slung from one to the next.</summary>
		private static void HandRope(PieceBuilder b, float x0, float x1, float z, int bays, Func<float, float> height = null)
		{
			height = height ?? Flat;
			b.Use(Surface.Timber);
			for (int i = 0; i <= bays; i++)
			{
				float x = Mix(x0, x1, i / (float)bays);
				b.Round(V(x, height(x) - 0.25f, z), V(x, height(x) + 1.0f, z * 1.06f), 0.045f, 0.035f, b.Sides(7));
			}
			b.Use(Surface.Rope);
			for (int i = 0; i < bays; i++)
			{
				float x = Mix(x0, x1, i / (float)bays), n = Mix(x0, x1, (i + 1f) / bays);
				b.RopeLine(V(x, height(x) + 0.92f, z * 1.06f), V(n, height(n) + 0.92f, z * 1.06f), 0.13f, 0.022f, b.Fine ? 7 : 3);
			}
			Way(b, height, x0, x1, 0.05f, 1.1f, 2f, z * 1.03f, 0.95f);
		}

		/// <summary>A light footbridge over a ditch or a channel, 6 m, slightly bowed, 1.3 m wide.</summary>
		private static void PlankSpan(PieceBuilder b)
		{
			Func<float, float> bow = x => 0.26f * (1f - x * x / 9f);
			Boards(b, bow, -3f, 3f, 0.72f, 0.22f, 0.05f);
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				Strip(b, Line(bow, -3.15f, 3.15f, b.Fine ? 10 : 4), side * 0.55f - 0.08f, side * 0.55f + 0.08f, -0.3f, -0.05f);
				SideRail(b, bow, -2.9f, 2.9f, side * 0.74f, 0.95f, 1.45f, 0.08f, false, -0.24f);
				b.Use(Surface.Timber);
			}
			for (int k = -1; k <= 1; k += 2) b.Box(k * 2.95f - 0.16f, -0.45f, -0.95f, k * 2.95f + 0.16f, -0.24f, 0.95f, 0.02f, 2);
			Way(b, bow, -3f, 3f, 0.74f, 0.25f, 1f);
		}

		/// <summary>Beams that reach out from the bank at the pivot towards +x, tier over tier, 5 m at the top; a crib of logs and stones holds them down behind it.</summary>
		private static void CantileverArm(PieceBuilder b)
		{
			const int tiers = 5;
			for (int i = 0; i < tiers; i++)
			{
				float top = -0.42f - i * 0.4f, reach = 5f - i * 0.98f;
				b.Use(Surface.Log);
				int logs = b.Middling ? 4 : 2;
				for (int k = 0; k < logs; k++)
				{
					float z = Mix(-1.05f, 1.05f, k / (logs - 1f)), r = 0.13f;
					b.Round(V(-1.8f, top - r, z), V(reach + 0.05f * (k % 2), top - r, z), r * 1.08f, r, b.Sides(9));
				}
				// A cross log under the tips of the tier above.
				b.Use(Surface.Timber);
				b.Box(reach - 0.32f, top - 0.40f, -1.35f, reach - 0.12f, top - 0.24f, 1.35f, 0.02f, 2);
				if (!b.Fine) continue;
				b.Use(Surface.Rope);
				for (int k = -1; k <= 1; k += 2) b.Round(V(reach - 0.22f, top - 0.32f, k * 1.05f - 0.09f), V(reach - 0.22f, top - 0.32f, k * 1.05f + 0.09f), 0.16f, 0.16f, 7);
			}
			b.Use(Surface.Stone);
			b.Box(-2.4f, -3.4f, -1.6f, 0f, -0.42f, 1.6f, 0.03f, 0);
			b.Use(Surface.Log);
			for (int i = 0; i < 6 && b.Middling; i++)
			{
				float y = -0.6f - i * 0.5f;
				for (int side = -1; side <= 1; side += 2) b.Round(V(-2.6f, y, side * 1.62f), V(0.2f, y, side * 1.62f), 0.13f, 0.12f, b.Sides(8));
				b.Round(V(0.02f, y - 0.24f, -1.85f), V(0.02f, y - 0.24f, 1.85f), 0.12f, 0.13f, b.Sides(8));
			}
			b.SolidBetween(-2.5f, -3.4f, -1.7f, 0.1f, -0.42f, 1.7f);
			b.SolidBetween(0f, -1.2f, -1.2f, 3.6f, -0.42f, 1.2f);
			b.SolidBetween(0f, -2.4f, -1.2f, 1.6f, -1.2f, 1.2f);
			b.SolidBetween(3.6f, -0.8f, -1.2f, 5f, -0.42f, 1.2f);
		}

		/// <summary>A gate house at a bridge head: four carved posts and a two-tiered roof over the road along x.</summary>
		private static void CantileverGate(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int i = 0; i < 4; i++)
			{
				float x = i % 2 == 0 ? -1.05f : 1.05f, z = i < 2 ? -1.72f : 1.72f;
				b.Box(x - 0.15f, -0.45f, z - 0.15f, x + 0.15f, 3.0f, z + 0.15f, 0.03f, 1);
				b.Box(x - 0.2f, -0.45f, z - 0.2f, x + 0.2f, 0.18f, z + 0.2f, 0.03f, 1);
				b.SolidBetween(x - 0.17f, -0.45f, z - 0.17f, x + 0.17f, 3f, z + 0.17f);
				if (!b.Middling) continue;
				b.Beam(V(x, 2.2f, z), V(x, 2.86f, z * 0.62f), 0.13f, 0.14f, V(1f, 0f, 0f), 0.02f);
				b.Beam(V(x, 2.25f, z), V(x * 0.35f, 2.86f, z), 0.12f, 0.13f, V(0f, 0f, 1f), 0.02f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(-1.45f, 2.84f, side * 1.72f - 0.13f, 1.45f, 3.1f, side * 1.72f + 0.13f, 0.02f, 0);
				b.Box(side * 1.05f - 0.12f, 2.9f, -2.1f, side * 1.05f + 0.12f, 3.16f, 2.1f, 0.02f, 2);
				// Low walls between the posts carry a bench.
				b.Use(Surface.Planks);
				b.Box(-1.0f, -0.05f, side * 1.72f - 0.05f, 1.0f, 0.85f, side * 1.72f + 0.05f, 0.01f, 0);
				b.Use(Surface.Timber);
				b.Box(-1.0f, 0.83f, side * 1.72f - 0.09f, 1.0f, 0.93f, side * 1.72f + 0.09f, 0.015f, 0);
				b.SolidBetween(-1f, 0f, side * 1.72f - 0.08f, 1f, 0.95f, side * 1.72f + 0.08f);
			}
			Pyramid(b, 3.05f, 3.95f, 1.75f, 2.55f, 0.75f, 1.35f);
			b.Use(Surface.Planks);
			b.Box(-0.7f, 3.85f, -1.3f, 0.7f, 4.35f, 1.3f, 0.02f, 1);
			Pyramid(b, 4.3f, 5.3f, 1.3f, 1.9f, 0.05f, 0.75f);
			b.Use(Surface.Timber);
			b.Box(-0.11f, 5.24f, -0.92f, 0.11f, 5.42f, 0.92f, 0.03f, 2);
			for (int side = -1; side <= 1; side += 2) b.Hexa(new[] { V(-0.08f, 5.3f, side * 0.80f - 0.08f), V(0.08f, 5.3f, side * 0.80f - 0.08f), V(-0.03f, 5.85f, side * 1.02f - 0.04f), V(0.03f, 5.85f, side * 1.02f - 0.04f), V(-0.08f, 5.3f, side * 0.80f + 0.08f), V(0.08f, 5.3f, side * 0.80f + 0.08f), V(-0.03f, 5.85f, side * 1.02f + 0.04f), V(0.03f, 5.85f, side * 1.02f + 0.04f) }, 0.015f, 1);
			b.SolidBetween(-1.5f, 3.1f, -2.2f, 1.5f, 4.3f, 2.2f);
		}

		/// <summary>A hipped roof that flares at the eaves, from half sizes at the eaves to half sizes at the top.</summary>
		private static void Pyramid(PieceBuilder b, float y0, float y1, float x0, float z0, float x1, float z1)
		{
			int steps = b.Fine ? 5 : 2;
			Vector3 Corner(int i, float t, float drop)
			{
				float flare = (float)Math.Pow(t, 0.72), x = Mix(x0, x1, flare), z = Mix(z0, z1, flare), y = Mix(y0, y1, t) - drop;
				// The corners lift.
				y += t < 0.02f ? 0.10f : 0f;
				return V(i == 0 || i == 3 ? -x : x, y, i < 2 ? -z : z);
			}
			for (int face = 0; face < 4; face++)
			{
				var top = new Vector3[2, steps + 1];
				var under = new Vector3[2, steps + 1];
				for (int k = 0; k <= steps; k++)
				{
					top[0, k] = Corner((face + 1) % 4, k / (float)steps, 0f);
					top[1, k] = Corner(face, k / (float)steps, 0f);
					under[0, k] = Corner(face, k / (float)steps, 0.09f);
					under[1, k] = Corner((face + 1) % 4, k / (float)steps, 0.09f);
				}
				b.Use(Surface.Shingle);
				b.Net(top, 30f);
				b.Use(Surface.Planks);
				b.Net(under, 30f);
				b.Quad(under[0, 0], top[1, 0], top[0, 0], under[1, 0], 0);
			}
		}

		/// <summary>The leaf of a drawbridge, 7 m from its hinge at the pivot towards +x; raised it stands 72 degrees up.</summary>
		private static void DrawLeaf(PieceBuilder b, bool up)
		{
			b.Push(V(0f, up ? 0.1f : 0f), V(0f, 0f, up ? 72f : 0f));
			Boards(b, Flat, 0.05f, 7f, 1.42f, 0.27f, 0.08f, 0f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(0f, -0.36f, k * 1.2f - 0.11f, 6.9f, -0.08f, k * 1.2f + 0.11f, 0.02f, 0);
			b.Box(6.72f, -0.38f, -1.5f, 6.98f, -0.08f, 1.5f, 0.02f, 2);
			b.Use(Swatch.Iron);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Round(V(0f, -0.2f, k * 1.62f), V(0f, -0.2f, k * 1.2f), 0.07f, 0.07f, b.Sides(9));
				b.Round(V(5.6f, -0.02f, k * 1.52f), V(5.6f, 0.16f, k * 1.52f), 0.05f, 0.05f, 6);
				if (b.Middling) b.Box(5.45f, -0.3f, k * 1.44f - 0.03f, 5.75f, 0.03f, k * 1.44f + 0.03f, 0.01f, 1);
			}
			for (int side = -1; side <= 1; side += 2) SideRail(b, Flat, 0.6f, 6.9f, side * 1.42f, 0.95f, 1.6f, 0.09f);
			b.SolidBetween(0f, -0.36f, -1.44f, 7f, 0f, 1.44f);
			b.Pop();
		}

		/// <summary>The gallows of a drawbridge over the hinge at the pivot: two posts, a head beam, two long balance beams on it with chains to the leaf.</summary>
		private static void DrawFrame(PieceBuilder b, bool up)
		{
			const float high = 4.7f, z = 1.75f;
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(-0.17f, -0.6f, side * z - 0.17f, 0.17f, high, side * z + 0.17f, 0.03f, 1);
				b.Beam(V(-2.1f, -0.1f, side * z), V(-0.1f, 2.9f, side * z), 0.2f, 0.2f, V(0f, 0f, 1f), 0.03f);
				b.Box(-2.4f, -0.3f, side * z - 0.15f, 0.3f, 0f, side * z + 0.15f, 0.03f, 0);
				if (b.Middling) b.Beam(V(0f, 3.7f, side * z), V(0f, 4.6f, side * 0.95f), 0.15f, 0.16f, V(1f, 0f, 0f), 0.02f);
				b.SolidBetween(-0.18f, -0.6f, side * z - 0.18f, 0.18f, high, side * z + 0.18f);
				b.SolidBetween(-2.2f, -0.3f, side * z - 0.12f, -0.18f, 1.6f, side * z + 0.12f);
			}
			b.Box(-0.2f, high - 0.05f, -z - 0.5f, 0.2f, high + 0.32f, z + 0.5f, 0.03f, 2);
			b.SolidBetween(-0.2f, high - 0.05f, -z - 0.5f, 0.2f, high + 0.32f, z + 0.5f);
			// The beams rock with the leaf: chains and beams keep a parallelogram.
			float turn = up ? 72f : 0f;
			double a = turn * Math.PI / 180.0;
			Vector3 axle = V(0f, high + 0.5f), d = V((float)Math.Cos(a), (float)Math.Sin(a)), n = V(-d.y, d.x);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 at = axle + V(0f, 0f, side * 1.52f), tip = at + d * 5.6f, tail = at - d * 3.3f;
				b.Use(Surface.Timber);
				b.Beam(tail, tip, 0.2f, 0.28f, n, 0.03f);
				b.Use(Swatch.Iron);
				b.Chain(tip - n * 0.1f, V(0f, up ? 0.1f : 0f) + d * 5.6f + n * 0.12f + V(0f, 0f, side * 1.52f), 0f, b.Fine ? 0.16f : 0.5f);
				b.Round(at + V(0f, 0f, -0.16f), at + V(0f, 0f, 0.16f), 0.08f, 0.08f, b.Sides(9));
			}
			// The weight that balances the leaf: a box of stones between the tails.
			Vector3 box = axle - d * 2.95f - n * 0.42f;
			b.Push(box, V(0f, 0f, turn));
			b.Use(Surface.Planks);
			b.Box(-0.42f, -0.32f, -1.5f, 0.42f, 0.28f, 1.5f, 0.02f, 2);
			b.Use(Swatch.Iron);
			for (int k = -1; k <= 1 && b.Middling; k++) b.Box(-0.44f, -0.34f, k * 1.2f - 0.05f, 0.44f, 0.36f, k * 1.2f + 0.05f, 0.01f, 1);
			b.Pop();
		}

		/// <summary>What years without a hammer leave of it: the poles hold, boards are snapped or gone, a rope lies where it fell.</summary>
		private static void BoardwalkRuin(PieceBuilder b, int kind)
		{
			const float half = 0.8f;
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2) b.Round(V(-2f, -0.125f, side * 0.55f), V(2f, -0.125f, side * 0.55f), 0.08f, 0.08f, b.Sides(8));
			b.Use(Surface.Planks);
			int boards = b.Fine ? 20 : 10;
			float each = 4f / boards;
			for (int i = 0; i < boards; i++)
			{
				float at = -2f + each * (i + 0.5f), dice = PieceBuilder.Noise(V(at * 1.9f, kind * 7f + 1f), 23), turn = b.Random.Between(-5f, 5f);
				// Gaps lie together where the damp sits; beside them boards have only one half left.
				if (dice < 0.36f && i > 0 && i < boards - 1) continue;
				bool snapped = dice < 0.47f;
				float side = i % 2 == 0 ? 1f : -1f, z0 = snapped ? (side > 0f ? 0.42f : -half) : -half - b.Random.Between(-0.04f, 0.08f), z1 = snapped ? (side > 0f ? half + 0.05f : -0.42f) : half + b.Random.Between(-0.04f, 0.08f);
				b.Push(V(at, 0f), V(snapped ? side * 9f : b.Random.Between(-1.5f, 1.5f), turn, 0f));
				b.Box(-each * 0.44f, -0.045f, z0, each * 0.44f, 0f, z1, 0.008f, 2);
				b.Pop();
			}
			// One that came loose hangs down into the wet.
			b.Beam(V(kind == 0 ? 0.9f : -0.7f, -0.04f, 0.5f), V(kind == 0 ? 1.15f : -1.0f, -0.42f, 1.25f), 0.17f, 0.04f, Up, 0f);
			b.Use(Surface.Rope);
			float lies = kind == 0 ? 1f : -1f;
			b.Tube(PieceBuilder.Smooth(new[] { V(-1.9f, 0.02f, lies * 0.5f), V(-1.2f, 0.02f, lies * 0.74f), V(-0.5f, -0.1f, lies * 0.9f), V(0.3f, -0.12f, lies * 0.92f), V(1.0f, 0.02f, lies * 0.7f), V(1.7f, 0.02f, lies * 0.62f) }, b.Fine ? 3 : 1), 0.02f, 5);
			b.SolidBetween(-2f, -0.2f, -0.86f, 2f, 0f, 0.86f);
		}

		/// <summary>4 m of a low walk over wet ground, 1.5 m wide, a rope along each side.</summary>
		private static void BoardwalkSpan(PieceBuilder b, int kind)
		{
			Boards(b, Flat, -2f, 2f, 0.80f, 0.2f, 0.045f, 0.09f);
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2) b.Round(V(-2f, -0.125f, side * 0.55f), V(2f, -0.125f, side * 0.55f), 0.08f, 0.08f, b.Sides(8));
			if (kind == 1 && b.Fine)
			{
				// Two boards have been mended.
				b.Use(Surface.Planks);
				b.Box(-1.1f, 0f, -0.5f, 0.35f, 0.022f, -0.26f, 0.006f, 0);
				b.Use(Swatch.Iron);
				foreach (float x in new[] { -1.02f, 0.27f }) b.Round(V(x, 0.02f, -0.38f), V(x, 0.03f, -0.38f), 0.014f, 0.01f, 5);
			}
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1; side += 2) b.RopeLine(V(-2f, 0.9f, side * 0.92f), V(2f, 0.9f, side * 0.92f), 0.2f, 0.02f, b.Fine ? 9 : 4);
			for (int side = -1; side <= 1; side += 2) b.SolidBetween(-2f, 0f, side * 0.92f - 0.05f, 2f, 0.9f, side * 0.92f + 0.05f);
			b.SolidBetween(-2f, -0.2f, -0.86f, 2f, 0f, 0.86f);
		}

		/// <summary>Two stakes driven into the mud, 2 m below the pivot, with a cross beam; their heads stand up over the walk and hold its ropes.</summary>
		private static void BoardwalkBent(PieceBuilder b)
		{
			b.Use(Surface.Log);
			for (int side = -1; side <= 1; side += 2)
			{
				float lean = b.Random.Between(-0.05f, 0.05f);
				b.Round(V(lean, -2.05f, side * 1.02f), V(0f, 1.22f, side * 0.92f), 0.095f, 0.075f, b.Sides(8));
				b.Use(Surface.Rope);
				if (b.Middling) b.Round(V(0f, 1.0f, side * 0.92f), V(0f, 1.16f, side * 0.92f), 0.10f, 0.10f, b.Sides(7));
				if (b.Fine) b.Round(V(0.02f, -0.12f, side * 0.95f), V(0.02f, 0.1f, side * 0.95f), 0.115f, 0.115f, 7);
				b.Use(Surface.Log);
				b.SolidBetween(-0.09f, -2f, side * 0.95f - 0.09f, 0.09f, 1.2f, side * 0.95f + 0.09f);
			}
			b.Round(V(0f, -0.09f, -1.2f), V(0f, -0.09f, 1.2f), 0.085f, 0.08f, b.Sides(8));
			if (b.Middling) b.Beam(V(0.1f, -0.35f, -0.98f), V(0.1f, -1.4f, 1.0f), 0.05f, 0.1f, V(1f, 0f, 0f), 0.01f);
		}

		/// <summary>One bamboo cane with its knuckles.</summary>
		private static void Cane(PieceBuilder b, Vector3 from, Vector3 to, float r, float phase = 0f)
		{
			b.Use(Surface.Bamboo);
			b.Round(from, to, r, r * 0.92f, b.Sides(7));
			if (!b.Fine) return;
			Vector3 d = to - from;
			float length = StructureMath.Length(d);
			d *= 1f / length;
			for (float s = 0.2f + phase * 0.3f; s < length - 0.05f; s += 0.46f) b.Round(from + d * (s - 0.012f), from + d * (s + 0.012f), r * 1.14f, r * 1.14f, 7);
		}

		/// <summary>4 m of a bamboo way: canes side by side under a woven mat, rails of cane with crossed stays.</summary>
		private static void BambooSpan(PieceBuilder b)
		{
			int canes = b.Fine ? 9 : b.Middling ? 5 : 2;
			for (int i = 0; i < canes; i++) Cane(b, V(-2f, -0.09f, Mix(-0.72f, 0.72f, i / (canes - 1f))), V(2f, -0.09f, Mix(-0.72f, 0.72f, i / (canes - 1f))), 0.055f, i * 0.37f % 1f);
			b.Use(Surface.Wattle);
			b.Box(-2f, -0.04f, -0.74f, 2f, 0f, 0.74f, 0f, 0, PieceBuilder.Faces.Bottom);
			for (int k = 0; k < 4 && b.Middling; k++) Cane(b, V(-1.5f + k, -0.18f, -0.98f), V(-1.5f + k, -0.18f, 0.98f), 0.045f);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 0.88f;
				Cane(b, V(-2f, 0.95f, z), V(2f, 0.95f, z), 0.05f, 0.4f);
				Cane(b, V(-2f, 0.10f, z), V(2f, 0.10f, z), 0.04f, 0.8f);
				for (int k = 0; k < 4 && b.Middling; k++)
				{
					Cane(b, V(-2f + k, 0.10f, z), V(-1f + k, 0.95f, z), 0.026f);
					if (b.Fine) Cane(b, V(-1f + k, 0.10f, z + 0.045f), V(-2f + k, 0.95f, z + 0.045f), 0.026f);
				}
				if (b.Fine)
				{
					b.Use(Surface.Rope);
					for (int k = 0; k < 4; k++) b.Round(V(-1.5f + k, 0.50f, z + 0.02f), V(-1.5f + k, 0.56f, z + 0.02f), 0.05f, 0.05f, 6);
				}
				b.SolidBetween(-2f, 0f, z - 0.06f, 2f, 0.98f, z + 0.06f);
			}
			b.SolidBetween(-2f, -0.22f, -0.84f, 2f, 0f, 0.84f);
		}

		/// <summary>Two pairs of crossed canes, 3 m below the pivot; their upper ends cradle the way and stand up beside the rails.</summary>
		private static void BambooBent(PieceBuilder b)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					Cane(b, V(k * 0.28f, -3.05f, side * 1.55f), V(k * 0.10f, 1.45f, side * 0.96f), 0.075f, 0.3f);
					Cane(b, V(k * 0.2f, -3.05f, side * 1.3f), V(k * 0.16f, 0.02f, -side * 0.98f), 0.06f, 0.6f);
				}
			}
			Cane(b, V(0f, -0.06f, -1.35f), V(0f, -0.06f, 1.35f), 0.07f);
			if (b.Middling) Cane(b, V(0f, -1.8f, -1.6f), V(0f, -1.8f, 1.6f), 0.055f);
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1 && b.Middling; side += 2)
			{
				b.Round(V(0f, -0.18f, side * 1.14f), V(0f, 0.08f, side * 1.14f), 0.15f, 0.15f, 7);
				b.Round(V(0f, 0.86f, side * 1.02f), V(0f, 1.0f, side * 1.02f), 0.15f, 0.15f, 7);
				b.SolidBetween(-0.2f, -3f, side * 1.2f - 0.2f, 0.2f, 1.4f, side * 1.2f + 0.2f);
			}
			if (!b.Middling) for (int side = -1; side <= 1; side += 2) b.SolidBetween(-0.2f, -3f, side * 1.2f - 0.2f, 0.2f, 1.4f, side * 1.2f + 0.2f);
		}

		private static void BambooTier(PieceBuilder b)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					Cane(b, V(k * 0.28f, -3.05f, side * 1.6f), V(k * 0.28f, 0.3f, side * 1.52f), 0.075f, 0.3f);
					Cane(b, V(k * 0.2f, -3.0f, side * 1.5f), V(k * 0.2f, 0.05f, -side * 1.45f), 0.05f, 0.6f);
					b.SolidBetween(k * 0.28f - 0.1f, -3f, side * 1.56f - 0.12f, k * 0.28f + 0.1f, 0f, side * 1.56f + 0.12f);
				}
				Cane(b, V(k * 0.36f, -0.05f, -1.75f), V(k * 0.36f, -0.05f, 1.75f), 0.06f);
			}
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1 && b.Middling; side += 2) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.31f, -0.14f, side * 1.52f), V(k * 0.31f, 0.05f, side * 1.52f), 0.13f, 0.13f, 7);
		}

		private static void Stake(PieceBuilder b)
		{
			b.Use(Surface.Log);
			b.Round(V(0.03f, -2.05f, 0.02f), V(0f, 1.2f, 0f), 0.1f, 0.08f, b.Sides(8));
			b.Use(Surface.Rope);
			if (b.Middling) b.Round(V(0f, 0.98f, 0f), V(0f, 1.12f, 0f), 0.105f, 0.105f, b.Sides(7));
			if (b.Fine) b.Round(V(0f, -0.14f, 0f), V(0f, 0.06f, 0f), 0.12f, 0.12f, 7);
			b.SolidBetween(-0.1f, -2f, -0.1f, 0.1f, 1.2f, 0.1f);
		}

		/// <summary>An old stake is split and grey, but it stands: the ropes of the walk beside it may still hang from it.</summary>
		private static void StakeRuin(PieceBuilder b)
		{
			b.Use(Surface.Log);
			b.Round(V(0.03f, -2.05f, 0.02f), V(0f, 1f, 0f), 0.1f, 0.082f, b.Sides(8));
			b.Beam(V(-0.03f, 0.9f, 0.01f), V(-0.055f, 1.17f, 0.02f), 0.05f, 0.09f, V(0f, 0f, 1f), 0.008f);
			b.Use(Surface.Rope);
			if (b.Middling) b.Round(V(0f, 0.84f, 0f), V(0f, 0.95f, 0f), 0.105f, 0.105f, b.Sides(7));
			b.SolidBetween(-0.1f, -2f, -0.1f, 0.1f, 1.1f, 0.1f);
		}

		/// <summary>A garden bridge that stands up like half a moon over the water: 9 m, 2.3 m high, shallow steps, painted rails.</summary>
		private static void MoonBridge(PieceBuilder b)
		{
			// Steep at its feet and round at its crown.
			Func<float, float> moon = x => 2.3f * (float)Math.Cos(Math.Min(1.0, Math.Abs(x) / 4.5) * Math.PI * 0.5);
			const int treads = 26;
			int steps = b.Fine ? 20 : 8;
			b.Use(Surface.Planks);
			if (b.Middling)
			{
				for (int i = 0; i < treads; i++)
				{
					float a = Mix(-4.5f, 4.5f, i / (float)treads), c = Mix(-4.5f, 4.5f, (i + 1f) / treads), y = Math.Max(moon(a), moon(c));
					b.Box(a, y - 0.24f, -1.05f, c, y - (y > 2.25f ? 0f : 0.03f), 1.05f, b.Fine ? 0.01f : 0f, 2);
				}
			}
			else Strip(b, Line(moon, -4.5f, 4.5f, steps), -1.05f, 1.05f, -0.2f, 0f);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.12f;
				b.Use(Surface.Paint);
				Strip(b, Line(moon, -4.62f, 4.62f, steps), z - 0.09f, z + 0.09f, -0.42f, 0.10f);
				Strip(b, Line(moon, -4.3f, 4.3f, steps), z - 0.05f, z + 0.05f, 0.88f, 0.98f);
				Strip(b, Line(moon, -4.3f, 4.3f, steps), z - 0.03f, z + 0.03f, 0.50f, 0.56f);
				int posts = b.Middling ? 8 : 4;
				for (int i = 0; i <= posts; i++)
				{
					float x = Mix(-4.3f, 4.3f, i / (float)posts), y = moon(x);
					bool end = i == 0 || i == posts || i == posts / 2;
					float r = end ? 0.085f : 0.055f;
					b.Use(Surface.Paint);
					b.Box(x - r, y - 0.3f, z - r, x + r, y + (end ? 1.16f : 0.92f), z + r, 0.012f, 1);
					if (!end || !b.Middling) continue;
					b.Use(Surface.Gilded);
					b.Lathe(V(x, y + 1.16f, z), new[] { V2(0.10f, 0f), V2(0.115f, 0.05f), V2(0.05f, 0.09f), V2(0.095f, 0.17f), V2(0.08f, 0.26f), V2(0f, 0.38f) }, b.Sides(10));
				}
				Way(b, moon, -4.4f, 4.4f, 0.07f, 1.25f, 0.75f, z, 0.98f);
			}
			b.Use(Surface.Timber);
			// Beneath: posts in the water with a tie, and beams between the bows.
			foreach (float x in new[] { -2.1f, 2.1f })
			{
				for (int side = -1; side <= 1; side += 2) b.Box(x - 0.1f, -1.6f, side * 0.95f - 0.1f, x + 0.1f, moon(x) - 0.3f, side * 0.95f + 0.1f, 0.015f, 1);
				b.Box(x - 0.07f, moon(x) - 0.72f, -1.35f, x + 0.07f, moon(x) - 0.52f, 1.35f, 0.012f, 2);
				b.SolidBetween(x - 0.1f, -1.6f, -1.05f, x + 0.1f, moon(x) - 0.3f, 1.05f);
			}
			Way(b, moon, -4.5f, 4.5f, 1.1f, 0.3f, 0.75f);
		}

		/// <summary>A scow moored across the stream under a floating road; its deck is 0.35 m below the pivot, the water 0.75 m.</summary>
		private static void PontoonBoat(PieceBuilder b)
		{
			b.Push(Vector3.zero, V(0f, 90f, 0f));
			b.Use(Surface.Tarred);
			b.Extrude(new[] { V2(-2.75f, -0.38f), V2(2.75f, -0.38f), V2(2.1f, -1.15f), V2(-2.1f, -1.15f) }, -0.62f, 0.62f, 0.02f, 0);
			b.Use(Surface.Planks);
			int boards = b.Fine ? 18 : 4;
			for (int i = 0; i < boards; i++) b.Box(-2.7f + 5.4f * i / boards, -0.39f, -0.6f, -2.7f + 5.4f * (i + 1) / boards - 0.01f, -0.35f, 0.6f, 0f, 2);
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(-2.85f, -0.5f, side * 0.65f - 0.05f, 2.85f, -0.32f, side * 0.65f + 0.05f, 0.015f, 0);
				b.Box(side * 2.78f - 0.08f, -0.52f, -0.72f, side * 2.78f + 0.08f, -0.28f, 0.72f, 0.02f, 2);
				b.Round(V(side * 2.35f, -0.4f, 0f), V(side * 2.35f, 0.02f, 0f), 0.08f, 0.09f, b.Sides(9));
				if (!b.Middling) continue;
				b.Use(Surface.Rope);
				b.Round(V(side * 2.35f, -0.24f, 0f), V(side * 2.35f, -0.12f, 0f), 0.115f, 0.115f, 8);
				b.RopeLine(V(side * 2.38f, -0.16f, 0f), V(side * 3.6f, -1.3f, 0.3f), 0.1f, 0.022f, 5);
				b.Use(Surface.Timber);
			}
			b.SolidBetween(-2.4f, -1.1f, -0.6f, 2.4f, -0.35f, 0.6f);
			b.Pop();
			b.Use(Surface.Timber);
			// The bearers that lie on its deck.
			for (int k = -1; k <= 1; k += 2) b.Box(k * 0.36f - 0.1f, -0.36f, -1.6f, k * 0.36f + 0.1f, -0.2f, 1.6f, 0.015f, 2);
		}

		/// <summary>3 m of the road over the boats: long bearers, boards, a low kerb and a rope on stakes.</summary>
		private static void PontoonSpan(PieceBuilder b)
		{
			Boards(b, Flat, -1.5f, 1.5f, 1.35f, 0.24f, 0.05f, 0.05f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(-1.5f, -0.2f, k * 1.0f - 0.09f, 1.5f, -0.05f, k * 1.0f + 0.09f, 0.012f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.27f;
				b.Use(Surface.Timber);
				b.Box(-1.5f, 0f, z - 0.06f, 1.5f, 0.11f, z + 0.06f, 0.015f, 0);
				b.Round(V(0f, -0.2f, z), V(0f, 0.98f, z), 0.045f, 0.04f, b.Sides(7));
				b.Use(Surface.Rope);
				for (int k = -1; k <= 1; k += 2) b.RopeLine(V(0f, 0.92f, z), V(k * 1.5f, 0.80f, z), 0.03f, 0.022f, b.Fine ? 5 : 2);
				b.SolidBetween(-1.5f, 0f, z - 0.05f, 1.5f, 0.95f, z + 0.05f);
			}
			b.SolidBetween(-1.5f, -0.2f, -1.38f, 1.5f, 0f, 1.38f);
		}

		/// <summary>The radius of the trunk the tree stair winds round, how wide its treads reach, and the turn and rise from one to the next.</summary>
		internal const float StairTrunk = 1.05f, StairReach = 2.6f, StairTurn = 15f, StairRise = 0.2f;

		/// <summary>4 m of a great trunk from the pivot up, furrowed bark; sections stand on one another.</summary>
		private static void TreeTrunk(PieceBuilder b)
		{
			int sides = b.Fine ? 28 : b.Middling ? 16 : 9, rings = b.Fine ? 10 : 4;
			var net = new Vector3[rings + 1, sides + 1];
			for (int i = 0; i <= sides; i++)
			{
				double a = Tau * (i % sides) / sides;
				float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a), furrow = b.Fine ? 0.05f * (i % 2 == 0 ? 1f : -1f) : 0f;
				for (int j = 0; j <= rings; j++)
				{
					float y = 4f * j / rings;
					// The ends of a section are alike, so that the next one fits.
					float wave = (float)Math.Sin(Math.PI * j / rings), r = 0.98f + furrow + 0.10f * wave * (PieceBuilder.Noise(V(sin * 1.7f, y * 0.7f, cos * 1.7f), 6) - 0.5f);
					net[j, sides - i] = V(sin * r, y, cos * r);
				}
			}
			b.Use(Surface.Log);
			b.Net(net, 60f);
			for (int i = 0; i < 3 && b.Middling; i++)
			{
				double a = i * 2.3;
				float y = 0.7f + i * 1.15f;
				b.Ball(V((float)Math.Sin(a) * 0.96f, y, (float)Math.Cos(a) * 0.96f), V(0.2f, 0.26f, 0.2f), 8);
			}
			b.SolidBetween(-0.72f, 0f, -0.72f, 0.72f, 4f, 0.72f);
			b.Solid(V(0f, 2f, 0f), V(1.44f, 4f, 1.44f), 0f, 45f);
		}

		/// <summary>A tread that grows out of the trunk towards +z, a shelf of split log on a crooked branch; a stake at its end with a rope to the next, higher one at −x.</summary>
		private static void TreeStep(PieceBuilder b)
		{
			float half = (float)Math.Tan(StairTurn * Math.PI / 360.0);
			b.Use(Surface.Planks);
			const float inner = 0.85f, outer = StairReach;
			// It laps over the one below.
			float li = inner * half * 1.7f, lo = outer * half * 1.25f;
			b.Hexa(new[] { V(-li, -0.11f, inner), V(li, -0.11f, inner), V(-li, 0f, inner), V(li, 0f, inner), V(-lo, -0.09f, outer), V(lo, -0.09f, outer), V(-lo, 0f, outer), V(lo, 0f, outer) }, 0.02f, 2);
			b.Use(Surface.Log);
			Bough(b, PieceBuilder.Smooth(new[] { V(0f, -0.95f, 0.88f), V(0.03f, -0.62f, 1.35f), V(-0.02f, -0.28f, 1.75f), V(0f, -0.08f, 2.1f) }, b.Fine ? 3 : 1), 1f, b.Sides(7), new[] { 0.13f, 0.12f, 0.11f, 0.10f, 0.09f, 0.085f, 0.08f, 0.07f, 0.06f, 0.05f });
			b.Use(Surface.Timber);
			Vector3 post = V(0f, 0f, outer - 0.1f), next = StructureMath.Turn(post, -StairTurn) + V(0f, StairRise);
			b.Round(post + V(0f, -0.1f), post + V(0f, 1.02f), 0.035f, 0.03f, b.Sides(6));
			b.Use(Surface.Rope);
			b.RopeLine(post + V(0f, 0.95f), next + V(0f, 0.95f), 0.05f, 0.02f, 3);
			b.SolidBetween(-0.3f, -0.12f, inner, 0.3f, 0f, outer);
			b.SolidBetween(-0.33f, 0f, outer - 0.14f, 0.33f, 1.1f, outer - 0.04f);
		}

		/// <summary>
		/// The landing at the head of the tree stair: a sector of 125 degrees from angle 0 on towards −x, 3.4 m out; the stair comes up at
		/// angle 0 and a bridge may go off at 75 degrees. Any wider and the tallest would knock their heads on it a turn below.
		/// </summary>
		private static void TreeDeck(PieceBuilder b)
		{
			const float outer = 3.5f, inner = 0.95f;
			int parts = b.Fine ? 20 : b.Middling ? 10 : 5;
			Vector3 On(float degrees, float r, float y = 0f) => StructureMath.Turn(V(0f, y, r), -degrees);
			for (int i = 0; i < parts; i++)
			{
				float a = 125f * i / parts, c = 125f * (i + 1) / parts - (b.Fine ? 0.25f : 0f);
				b.Use(Surface.Planks);
				Vector3 d = V(0f, -0.08f);
				Vector3 ai = On(a, inner), ao = On(a, outer), ci = On(c, inner), co = On(c, outer);
				b.Hexa(new[] { ci + d, ai + d, ci, ai, co + d, ao + d, co, ao }, b.Fine ? 0.01f : 0f, 2, PieceBuilder.Faces.None, true);
			}
			b.Use(Surface.Log);
			for (int i = 0; i < 4; i++)
			{
				float a = 10f + i * 35f;
				Bough(b, new List<Vector3> { On(a, 0.9f, -1.35f), On(a, 1.9f, -0.8f), On(a, 3.1f, -0.16f) }, 1f, b.Sides(8), new[] { 0.17f, 0.14f, 0.1f });
				b.Round(On(a, 0.8f, -0.17f), On(a, 3.5f, -0.17f), 0.1f, 0.08f, b.Sides(7));
			}
			// The rail leaves a gap of 1.7 m for a bridge at 75 degrees.
			void Fence(float from, float to, int bays)
			{
				for (int i = 0; i <= bays; i++)
				{
					Vector3 p = On(Mix(from, to, i / (float)bays), outer - 0.1f), n = On(Mix(from, to, Math.Min(1f, (i + 1f) / bays)), outer - 0.1f);
					b.Use(Surface.Timber);
					b.Round(p + V(0f, -0.2f), p + V(0f, 1.08f), 0.05f, 0.042f, b.Sides(7));
					if (i == bays) break;
					Vector3 mid = (p + n) * 0.5f;
					b.Beam(p + V(0f, 0.95f), n + V(0f, 0.95f), 0.07f, 0.07f, Up, 0.012f);
					if (b.Middling) b.Beam(p + V(0f, 0.5f), n + V(0f, 0.5f), 0.05f, 0.05f, Up, 0.01f);
					b.Solid(mid + V(0f, 0.5f), V(StructureMath.Length(n - p) + 0.05f, 1.1f, 0.1f), 0f, StructureMath.YawAlong(n - p));
				}
			}
			Fence(2f, 60f, 3);
			Fence(90f, 124f, 2);
			Vector3 e0 = On(124f, outer - 0.1f), e1 = On(124f, 1.2f);
			b.Use(Surface.Timber);
			b.Beam(e0 + V(0f, 0.95f), e1 + V(0f, 0.95f), 0.07f, 0.07f, Up, 0.012f);
			b.Beam(e0 + V(0f, 0.5f), e1 + V(0f, 0.5f), 0.05f, 0.05f, Up, 0.01f);
			b.Solid((e0 + e1) * 0.5f + V(0f, 0.5f), V(StructureMath.Length(e1 - e0), 1.1f, 0.1f), 0f, StructureMath.YawAlong(e1 - e0));
			for (int i = 0; i < 5; i++)
			{
				float a = 12.5f + 25f * i;
				Vector3 mid = On(a, (inner + outer) * 0.5f, -0.05f);
				b.Solid(mid, V(1.48f, 0.1f, outer - inner), 0f, -a);
			}
		}
	}
}
