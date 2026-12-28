using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Sails, caps, towers, stones and cogs.</summary>
	internal static partial class WorksParts
	{
		private static void Mills(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.Sails, Facing.Any, "Mill Sails", b => Sails(b, false));
			list.Add(WorksPart.Sails, Facing.Cloth, "Mill Sails Rolled", b => Sails(b, true));
			list.Add(WorksPart.PostMillBody, Facing.Any, "Post Mill Body", b =>
			{
				const float x = 1.4f, z = 1.8f, eave = 3.9f;
				b.Use(Surface.Planks);
				b.Box(-x, -0.22f, -z, x, 0f, z, 0.02f, 2);
				b.SolidBetween(-x, -0.2f, -z - 0.75f, x, 0f, z);
				// Boards overlap downwards on three sides; the back has a door and a porch.
				int rows = b.Fine ? 14 : b.Middling ? 5 : 1;
				float each = (eave + 0.3f) / rows;
				for (int r = 0; r < rows; r++)
				{
					float y0 = -0.3f + r * each, y1 = y0 + each + (b.Fine ? 0.03f : 0f), lap = b.Fine ? 0.018f : 0f;
					b.Use(Surface.Board);
					b.Hexa(new[] { V(-x, y0, z), V(x, y0, z), V(-x, y1, z), V(x, y1, z), V(-x, y0, z + 0.06f + lap), V(x, y0, z + 0.06f + lap), V(-x, y1, z + 0.06f), V(x, y1, z + 0.06f) }, 0f, 0, Faces.Back);
					b.Hexa(new[] { V(-x - 0.06f - lap, y0, -z), V(-x, y0, -z), V(-x - 0.06f, y1, -z), V(-x, y1, -z), V(-x - 0.06f - lap, y0, z + 0.06f), V(-x, y0, z + 0.06f), V(-x - 0.06f, y1, z + 0.06f), V(-x, y1, z + 0.06f) }, 0f, 2, Faces.Right);
					b.Hexa(new[] { V(x, y0, -z), V(x + 0.06f + lap, y0, -z), V(x, y1, -z), V(x + 0.06f, y1, -z), V(x, y0, z + 0.06f), V(x + 0.06f + lap, y0, z + 0.06f), V(x, y1, z + 0.06f), V(x + 0.06f, y1, z + 0.06f) }, 0f, 2, Faces.Left);
				}
				// Inside: planks and the frame that holds the box together.
				b.Use(Surface.Planks);
				b.Quad(V(-x, 0f, z), V(-x, eave, z), V(x, eave, z), V(x, 0f, z));
				b.Quad(V(-x, 0f, -z), V(-x, eave, -z), V(-x, eave, z), V(-x, 0f, z));
				b.Quad(V(x, 0f, z), V(x, eave, z), V(x, eave, -z), V(x, 0f, -z));
				b.Box(-x, 0f, -z - 0.06f, -0.55f, eave, -z + 0.04f, 0f, 1);
				b.Box(0.55f, 0f, -z - 0.06f, x, eave, -z + 0.04f, 0f, 1);
				b.Box(-0.55f, 2.15f, -z - 0.06f, 0.55f, eave, -z + 0.04f, 0f, 0);
				b.Opening(-0.55f, 0f, 0.55f, 2.15f);
				foreach (float px in new[] { -x + 0.07f, x - 0.07f }) foreach (float pz in new[] { -z + 0.07f, 0f, z - 0.07f }) b.Wood(px - 0.07f, 0f, pz - 0.07f, px + 0.07f, eave, pz + 0.07f, 1, Surface.Timber);
				b.Wood(-x, 2.7f, -0.12f, x, 2.95f, 0.12f, 0, Surface.Timber, 0.02f);
				b.SolidBetween(-x - 0.07f, 0f, -z, -x + 0.12f, eave, z);
				b.SolidBetween(x - 0.12f, 0f, -z, x + 0.07f, eave, z);
				b.SolidBetween(-x, 0f, z - 0.12f, x, eave, z + 0.07f);
				b.SolidBetween(-x, 0f, -z - 0.06f, -0.55f, eave, -z + 0.06f);
				b.SolidBetween(0.55f, 0f, -z - 0.06f, x, eave, -z + 0.06f);
				// The roof's ridge runs with the shaft.
				b.Push(V(0f, 0f, 0f), V(0f, 90f, 0f));
				b.Gabled(-z - 0.75f, z + 0.3f, x + 0.28f, eave - 0.05f, 1.45f, Surface.Shingle, 0f, true);
				b.Pop();
				// The porch over the steps, on two brackets.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Timber);
					b.Beam(V(k * 1.2f, 0f, -z - 0.7f), V(k * 1.2f, eave - 0.1f, -z - 0.7f), 0.1f, 0.1f, V(1f, 0f, 0f), 0.015f);
					b.Beam(V(k * 1.2f, -0.1f, -z), V(k * 1.2f, -0.1f, -z - 0.75f), 0.1f, 0.14f, Up, 0.015f);
				}
				b.Use(Surface.Planks);
				b.Box(-1.25f, -0.06f, -z - 0.75f, 1.25f, 0f, -z, 0.01f, 0);
				// The shaft comes out at the front, higher than it goes in.
				b.Use(Surface.Timber);
				b.Round(V(0f, 3.4f, -1.2f), V(0f, 3.5f, z + 0.55f), 0.17f, 0.15f, 10);
				if (b.Fine)
				{
					b.Wood(-0.35f, 1.5f, z + 0.06f, 0.35f, 2.2f, z + 0.1f, 1, Surface.Paint);
					b.Wood(x + 0.05f, 1.35f, -0.35f, x + 0.1f, 2.05f, 0.35f, 1, Surface.Paint);
				}
				// The tail pole that turns the whole mill into the wind.
				b.Beam(V(0f, -0.35f, -z), V(0f, -2.5f, -z - 5.2f), 0.14f, 0.18f, Up, 0.02f);
				b.Solid(V(0f, -1.45f, -z - 2.6f), V(0.16f, 0.24f, 5.7f), -22.5f);
			});
			list.Add(WorksPart.PostMillTrestle, Facing.Any, "Post Mill Trestle", b =>
			{
				for (int k = 0; k < 4; k++)
				{
					b.Push(Vector3.zero, V(0f, 45f + k * 90f, 0f));
					b.Use(Surface.Stone);
					b.Hexa(new[] { V(-0.38f, -0.3f, 1.55f), V(0.38f, -0.3f, 1.55f), V(-0.32f, 0.62f, 1.6f), V(0.32f, 0.62f, 1.6f), V(-0.38f, -0.3f, 2.35f), V(0.38f, -0.3f, 2.35f), V(-0.32f, 0.62f, 2.28f), V(0.32f, 0.62f, 2.28f) }, 0.03f, 0, Faces.Bottom);
					b.Use(Surface.Timber);
					b.Beam(V(0f, 1f, 1.95f), V(0f, 2.5f, 0.24f), 0.2f, 0.24f, V(1f, 0f, 0f), 0.02f);
					b.SolidBetween(-0.36f, 0f, 1.55f, 0.36f, 0.9f, 2.32f);
					b.SolidBetween(-0.15f, 0.5f, 0f, 0.15f, 0.94f, 2.2f);
					b.SolidBetween(-0.13f, 0.9f, 0.2f, 0.13f, 1.7f, 1.7f);
					b.Pop();
				}
				for (int k = 0; k < 2; k++)
				{
					b.Push(Vector3.zero, V(0f, 45f + k * 90f, 0f));
					b.Wood(-0.14f, 0.6f + k * 0.02f, -2.2f, 0.14f, 0.9f + k * 0.02f, 2.2f, 2, Surface.Timber, 0.025f);
					b.Pop();
				}
				b.Use(Surface.Timber);
				b.Round(V(0f, 0.75f, 0f), V(0f, 3.02f, 0f), 0.34f, 0.3f, 10);
				b.Wood(-1.3f, 2.6f, -0.18f, 1.3f, 2.99f, 0.18f, 0, Surface.Timber, 0.03f);
				b.Solid(V(0f, 1.6f, 0f), V(0.7f, 3f, 0.7f));
			});
			list.Add(WorksPart.MillTower, Facing.Any, "Mill Tower", b => Tower(b, 12, Surface.Stone)).Breaks = true;
			list.Add(WorksPart.MillTower, Facing.Board, "Smock Tower", b => Tower(b, 8, Surface.Board)).Breaks = true;
			list.Add(WorksPart.MillCap, Facing.Any, "Mill Cap", b =>
			{
				// The curb it turns on, then a boat turned keel up, high at the front.
				b.Use(Surface.Timber);
				b.Lathe(Vector3.zero, new[] { new Vector2(2.05f, -0.12f), new Vector2(2.3f, -0.02f), new Vector2(2.3f, 0.16f), new Vector2(1.9f, 0.2f) }, 16);
				int along = b.Fine ? 10 : b.Middling ? 6 : 4, round = b.Fine ? 8 : 5;
				var rings = new List<Vector3[]>();
				for (int i = 0; i <= along; i++)
				{
					float t = i / (float)along, z = -2.55f + 4.85f * t;
					double bulge = Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(Math.Abs(t * 2f - 1.08f) / 1.1f, 2.6)), 0.5);
					float half = 2.28f * (float)bulge, high = (1.2f + 0.75f * t) * (0.35f + 0.65f * (float)bulge);
					var ring = new Vector3[round + 1];
					for (int k = 0; k <= round; k++)
					{
						double a = Math.PI * (k / (double)round);
						ring[k] = V((float)Math.Cos(a) * half * -1f, 0.12f + (float)Math.Pow(Math.Sin(a), 0.8) * high, z);
					}
					rings.Add(ring);
				}
				var net = new Vector3[along + 1, round + 1];
				for (int i = 0; i <= along; i++) for (int k = 0; k <= round; k++) net[i, k] = rings[i][round - k];
				b.Use(Surface.Shingle);
				b.TwoSided(net, 70f, 0.05f);
				// Front and back boards close it.
				foreach (bool front in new[] { true, false })
				{
					Vector3[] ring = rings[front ? along : 0];
					b.Use(Surface.Board);
					for (int k = 0; k < round; k++)
					{
						Vector3 mid = V(0f, 0.12f, ring[0].z);
						if (front) b.Triangle(mid, ring[k], ring[k + 1]);
						else b.Triangle(mid, ring[k + 1], ring[k]);
					}
				}
				b.Use(Surface.Timber);
				b.Round(V(0f, 0.86f, -1.5f), V(0f, 1f, 3.05f), 0.2f, 0.17f, 10);
				b.Wood(-0.5f, 0.12f, 2.24f, 0.5f, 0.85f, 2.42f, 0, Surface.Timber, 0.02f);
				if (!b.Middling) return;
				// The braces and the winch at its tail.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Timber);
					b.Beam(V(k * 1.4f, 0.1f, -1.6f), V(0f, -3.4f, -4.1f), 0.1f, 0.13f, Up, 0.015f);
					b.Beam(V(k * 2.1f, 0.05f, 0.4f), V(0f, -3.3f, -4.05f), 0.08f, 0.1f, Up, 0.012f);
				}
				b.Beam(V(0f, 0.4f, -2.35f), V(0f, -3.9f, -4.4f), 0.13f, 0.16f, Up, 0.02f);
				if (!b.Fine) return;
				b.Use(Swatch.Red);
				b.Extrude(new[] { new Vector2(-0.9f, 1.25f), new Vector2(0.9f, 1.25f), new Vector2(0.7f, 1.45f), new Vector2(0f, 1.62f), new Vector2(-0.7f, 1.45f) }, 2.3f, 2.36f, 0.01f);
			});
			list.Add(WorksPart.MillStones, Facing.Any, "Mill Stones", b =>
			{
				for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) b.Wood(x * 0.66f - 0.08f, 0f, z * 0.6f - 0.08f, x * 0.66f + 0.08f, 0.62f, z * 0.6f + 0.08f, 1, Surface.Timber, 0.02f);
				b.Wood(-0.8f, 0.55f, -0.75f, 0.8f, 0.7f, 0.75f, 0, Surface.Timber, 0.02f);
				b.Use(Surface.StoneTrim);
				b.Lathe(V(0f, 0.7f, 0f), new[] { new Vector2(0.7f, 0f), new Vector2(0.7f, 0.18f), new Vector2(0.4f, 0.18f) }, 18);
				b.Tub(V(0f, 0.86f, 0f), 0.72f, 0.70f, 0.34f, Swatch.Straw, 0.2f, 0.03f, Surface.Furniture, 18);
				b.Use(Surface.Furniture);
				b.Lathe(V(0f, 1.18f, 0f), new[] { new Vector2(0.69f, 0f), new Vector2(0.69f, 0.04f), new Vector2(0.14f, 0.04f), new Vector2(0.14f, -0.1f) }, 18);
				// The horse over the case holds the hopper; grain slides down a shoe that the turning shaft shakes.
				for (int x = -1; x <= 1; x += 2)
				{
					b.Wood(x * 0.42f - 0.03f, 1.2f, -0.4f, x * 0.42f + 0.03f, 1.62f, -0.34f, 1);
					b.Wood(x * 0.42f - 0.03f, 1.2f, 0.34f, x * 0.42f + 0.03f, 1.62f, 0.4f, 1);
					b.Wood(x * 0.42f - 0.03f, 1.6f, -0.42f, x * 0.42f + 0.03f, 1.66f, 0.42f, 2);
				}
				b.Use(Surface.Furniture);
				Vector3[] top = { V(-0.42f, 2.05f, 0.42f), V(0.42f, 2.05f, 0.42f), V(0.42f, 2.05f, -0.42f), V(-0.42f, 2.05f, -0.42f) }, low = { V(-0.1f, 1.5f, 0.1f), V(0.1f, 1.5f, 0.1f), V(0.1f, 1.5f, -0.1f), V(-0.1f, 1.5f, -0.1f) };
				for (int k = 0; k < 4; k++)
				{
					int n = (k + 1) % 4;
					b.Quad(low[n], top[n], top[k], low[k]);
					b.Quad(low[k], top[k], top[n], low[n]);
				}
				b.Use(Swatch.Straw);
				b.Quad(V(-0.36f, 1.97f, -0.36f), V(-0.36f, 1.97f, 0.36f), V(0.36f, 1.97f, 0.36f), V(0.36f, 1.97f, -0.36f));
				b.Use(Swatch.Iron);
				b.Round(V(0f, 1.15f, 0f), V(0f, 1.5f, 0f), 0.03f, 0.03f, 6);
				b.Use(Surface.Furniture);
				b.Beam(V(0f, 0.95f, 0.66f), V(0f, 0.72f, 0.98f), 0.16f, 0.1f, Up, 0.012f);
				b.Sack(V(0f, 0f, 1.0f), 1f, 0f, 0f, true, Swatch.Cream);
				b.Sack(V(0.42f, 0f, 1.05f), 0.95f, 30f, 6f);
				b.SolidBetween(-0.8f, 0f, -0.75f, 0.8f, 1.9f, 0.75f);
			});
			list.Add(WorksPart.Cog, Facing.Timber, "Cog Wheel Flat", b =>
			{
				Cog(b);
				// Its shaft goes down to the stones it drives.
				b.Use(Surface.Timber);
				b.Round(V(0f, -1.45f, 0f), V(0f, 0.45f, 0f), 0.11f, 0.11f, 8);
			});
			list.Add(WorksPart.Cog, Facing.Any, "Cog Wheel Upright", b =>
			{
				b.Push(Vector3.zero, V(0f, 0f, 90f));
				Cog(b);
				b.Use(Surface.Timber);
				b.Round(V(0f, -0.78f, 0f), V(0f, 0.78f, 0f), 0.1f, 0.1f, 8);
				b.Pop();
			});
			list.Add(WorksPart.WindWheel, Facing.Any, "Wind Wheel", b =>
			{
				const float r = 2.1f;
				b.Use(Surface.Timber);
				b.Round(V(0f, 0f, -0.35f), V(0f, 0f, 0.5f), 0.1f, 0.08f, 9);
				int arms = 8;
				for (int k = 0; k < arms; k++)
				{
					b.Push(Vector3.zero, V(0f, 0f, k * 360f / arms));
					b.Use(Surface.Timber);
					b.Round(V(0f, 0.05f, 0f), V(0f, r, 0f), 0.035f, 0.022f, 6);
					// A three-cornered sail sheeted to the next arm.
					b.Use(k % 2 == 0 ? Surface.Canvas : Surface.Cloth);
					double a = Math.PI * 2.0 / arms;
					Vector3 tip = V(0f, r * 0.97f, 0.02f), foot = V(0f, 0.32f, 0.02f), sheet = V((float)Math.Sin(a) * r * 0.86f, (float)Math.Cos(a) * r * 0.86f, -0.12f);
					b.Sheet((u, v) => foot + (tip - foot) * u + (sheet - tip) * (v * u * 0.92f) + V(0f, 0f, 0.14f * v * (1f - v) * 4f * u), 5, 4);
					b.Pop();
				}
				b.Use(Swatch.Rope);
				if (b.Middling) for (int k = 0; k < arms; k++) b.Round(StructureMathPoint(k * 360f / arms, r), StructureMathPoint((k + 1) * 360f / arms, r), 0.01f, 0.01f, 3, false, false);
				b.Round(V(0f, 0f, 0.48f), V(0f, 0f, 0.8f), 0.05f, 0.02f, 6);
			});
		}

		private static Vector3 StructureMathPoint(float degrees, float r) => V((float)Math.Sin(degrees * Math.PI / 180.0) * r, (float)Math.Cos(degrees * Math.PI / 180.0) * r, 0f);

		/// <summary>Four arms with a ladder of bars on one side of each, canvas woven over them or rolled up along the arm.</summary>
		private static void Sails(PieceBuilder b, bool rolled)
		{
			const float r = 5.6f, inner = 1.25f, wide = 1.35f;
			b.Use(Surface.Timber);
			b.Round(V(0f, 0f, -0.3f), V(0f, 0f, 0.3f), 0.24f, 0.24f, 10);
			b.Use(Swatch.Iron);
			b.Round(V(0f, 0f, 0.3f), V(0f, 0f, 0.42f), 0.16f, 0.1f, 8);
			for (int k = 0; k < 4; k++)
			{
				b.Push(V(0f, 0f, k % 2 == 0 ? 0.12f : -0.1f), V(0f, 0f, k * 90f));
				b.Use(Surface.Timber);
				b.Hexa(new[] { V(-0.11f, 0f, -0.09f), V(0.11f, 0f, -0.09f), V(-0.045f, r, -0.045f), V(0.045f, r, -0.045f), V(-0.11f, 0f, 0.09f), V(0.11f, 0f, 0.09f), V(-0.045f, r, 0.045f), V(0.045f, r, 0.045f) }, 0.015f, 1);
				// The bars lie flatter towards the tip, as a sail must.
				Vector3 At(float t, float across) => V(across * wide, inner + (r - 0.15f - inner) * t, -across * wide * (0.42f - 0.32f * t));
				int bars = b.Fine ? 12 : b.Middling ? 6 : 0;
				b.Use(Surface.Furniture);
				for (int i = 0; i <= bars && bars > 0; i++) b.Beam(At(i / (float)bars, -0.12f), At(i / (float)bars, 1f), 0.03f, 0.05f, V(0f, 0f, 1f), 0f);
				if (b.Middling) foreach (float across in new[] { 0.5f, 1f }) for (int i = 0; i < 3; i++) b.Beam(At(i / 3f, across), At((i + 1f) / 3f, across), 0.045f, 0.035f, V(0f, 0f, 1f), 0f);
				b.Use(Surface.Canvas);
				if (rolled)
				{
					var roll = new List<Vector3>();
					for (int i = 0; i <= 10; i++) roll.Add(At(i / 10f * 0.98f + 0.01f, 0.13f + 0.02f * (float)Math.Sin(i * 2.4f)) + V(0f, 0f, 0.09f));
					b.Tube(roll, 0.075f, 6);
					if (b.Fine)
					{
						b.Use(Swatch.Rope);
						for (int i = 1; i < 10; i += 2) b.Round(roll[i] - V(0f, 0.03f, 0f), roll[i] + V(0f, 0.03f, 0f), 0.085f, 0.085f, 6, false, false);
					}
				}
				else b.Sheet((u, v) => At(1f - v * 0.985f, 0.02f + 0.96f * u) + V(0f, 0f, 0.045f + 0.05f * (float)Math.Sin(u * Math.PI) * (float)Math.Abs(Math.Sin(v * Math.PI * 4.0))), 4, 12);
				b.Pop();
			}
		}

		private static void Tower(PieceBuilder b, int sides, Surface wall)
		{
			const float tall = 6.4f, foot = 3.04f, top = 2.1f;
			float turn = sides == 8 ? 22.5f : 15f;
			bool boards = wall == Surface.Board;
			b.Use(wall);
			if (boards)
			{
				int rows = b.Fine ? 16 : b.Middling ? 6 : 1;
				for (int r = 0; r < rows; r++)
				{
					float t0 = r / (float)rows, t1 = (r + 1f) / rows, lap = b.Fine ? 0.03f : 0f;
					b.Lathe(Vector3.zero, new[] { new Vector2(foot + 0.12f + (top - foot) * t0 + lap, tall * t0), new Vector2(foot + 0.12f + (top - foot) * t1, tall * t1) }, 8, turn, turn + 360f, 20f);
				}
				b.Lathe(Vector3.zero, new[] { new Vector2(foot - 0.35f, 0f), new Vector2(foot + 0.15f, 0f) }, 8, turn, turn + 360f, 20f);
			}
			else
			{
				int rows = b.Fine ? 8 : 2;
				var profile = new Vector2[rows + 1];
				for (int r = 0; r <= rows; r++) profile[r] = new Vector2(foot + (top - foot) * r / rows, tall * r / rows);
				b.Turned(Vector3.zero, profile, b.Fine ? 24 : 12, 0.015f);
			}
			b.Use(boards ? Surface.Planks : Surface.Plaster);
			b.Lathe(Vector3.zero, new[] { new Vector2(top - 0.4f, tall), new Vector2(foot - 0.4f, 0f) }, boards ? 8 : 12, turn, turn + 360f, 60f);
			b.Use(boards ? Surface.Timber : Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { new Vector2(top - 0.4f, tall), new Vector2(top - 0.4f, tall - 0.01f) }, 12);
			b.Lathe(V(0f, tall - 0.26f, 0f), new[] { new Vector2(top + 0.02f, 0f), new Vector2(top + 0.2f, 0.1f), new Vector2(top + 0.2f, 0.26f), new Vector2(top - 0.4f, 0.26f) }, boards ? 8 : 16, turn, turn + 360f, 30f);
			if (boards && b.Middling)
			{
				for (int k = 0; k < 8; k++)
				{
					float a = turn + k * 45f;
					b.Beam(On(a, foot + 0.15f, 0f), On(a, top + 0.15f, tall), 0.16f, 0.1f, On(a, 1f), 0.012f);
				}
			}
			// Small windows, turned a little from storey to storey.
			for (int k = 0; k < 4; k++)
			{
				float y = 1f + k % 2 * 2.7f + (k > 1 ? 0.2f : 0f), a = boards ? k * 90f : 40f + k * 95f, r = foot + (top - foot) * (y + 0.45f) / tall + (boards ? 0.02f : 0f);
				if (boards) r = (r + 0.1f) * (float)Math.Cos(Math.PI / 8.0);
				b.Push(On(a, r, y), V(0f, a, 0f));
				b.Push(Vector3.zero, V(-8.3f, 0f, 0f));
				b.Use(Surface.Glass);
				b.Quad(V(0.3f, 0f, 0.07f), V(0.3f, 0.9f, 0.07f), V(-0.3f, 0.9f, 0.07f), V(-0.3f, 0f, 0.07f));
				foreach (float x in new[] { -0.36f, 0.28f }) b.Wood(x, -0.06f, -0.08f, x + 0.08f, 0.96f, 0.12f, 1, Surface.Paint);
				b.Wood(-0.42f, 0.9f, -0.08f, 0.42f, 1f, 0.15f, 0, Surface.Paint);
				b.Wood(-0.42f, -0.1f, -0.08f, 0.42f, 0f, 0.17f, 0, Surface.Paint);
				if (b.Fine) b.Wood(-0.02f, 0f, 0.05f, 0.02f, 0.9f, 0.09f, 1, Surface.Paint);
				b.Mark(MarkKind.Window, V(0f, 0.45f, 0.15f), 0.6f);
				b.Pop();
				b.Pop();
			}
			for (int k = 0; k < 4; k++) b.Solid(V(0f, tall * 0.5f, 0f), V(foot * 1.75f, tall, 2.1f), 0f, k * 45f);
		}

		/// <summary>A wheel with pegs for teeth, lying in the plane of the ground.</summary>
		private static void Cog(PieceBuilder b)
		{
			const float r = 1f;
			b.Use(Surface.Timber);
			b.Lathe(Vector3.zero, new[] { new Vector2(r - 0.2f, -0.07f), new Vector2(r, -0.07f), new Vector2(r, 0.07f), new Vector2(r - 0.2f, 0.07f), new Vector2(r - 0.2f, -0.07f) }, 24);
			for (int k = 0; k < 2; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				foreach (float x in new[] { -0.16f, 0.16f }) b.Wood(x - 0.05f, -0.05f + k * 0.01f, -r + 0.1f, x + 0.05f, 0.05f + k * 0.01f, r - 0.1f, 2, Surface.Timber);
				b.Pop();
			}
			b.Round(V(0f, -0.2f, 0f), V(0f, 0.2f, 0f), 0.17f, 0.17f, 10);
			b.Use(Surface.Furniture);
			int teeth = b.Fine ? 30 : b.Middling ? 15 : 0;
			for (int k = 0; k < teeth; k++)
			{
				float a = k * 360f / teeth;
				b.Push(Vector3.zero, V(0f, a, 0f));
				b.Box(-0.035f, -0.045f, r - 0.02f, 0.035f, 0.045f, r + 0.13f, 0.01f);
				b.Pop();
			}
		}
	}
}
