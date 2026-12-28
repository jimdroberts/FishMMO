using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	public static partial class BuiltinPieces
	{
		private const float High = StructureMeasures.Storey;
		private const float Half = StructureMeasures.WallHalf;

		/// <summary>A hole in a wall. A rounded one keeps its full height in the middle and drops towards the sides.</summary>
		private struct Hole
		{
			public float Left, Right, Bottom, Top;

			/// <summary>How far the head drops at the sides; 0 is square.</summary>
			public float Arch;

			public bool Pointed;

			public static Hole Centred(float width, float bottom, float top, float arch = 0f, bool pointed = false)
			{
				return new Hole { Left = -width * 0.5f, Right = width * 0.5f, Bottom = bottom, Top = top, Arch = arch, Pointed = pointed };
			}

			public float HeadAt(float x)
			{
				if (Arch <= 0f) return Top;
				float t = Math.Min(1f, Math.Abs((x - (Left + Right) * 0.5f) / ((Right - Left) * 0.5f)));
				float rise = Pointed ? 1f - (float)Math.Pow(t, 1.5) : (float)Math.Sqrt(Math.Max(0f, 1f - t * t));
				return Top - Arch * (1f - rise);
			}
		}

		// ── The skin of a wall with a hole cut in it ──

		/// <summary>One face of a wall at depth <paramref name="z"/>, with a hole and the hole's inside edges back to <paramref name="depth"/>.</summary>
		private static void Skin(PieceBuilder b, float z, float depth, float x0, float x1, float y0, float y1, Hole? hole)
		{
			bool front = z > depth;
			void Rect(float l, float bottom, float r, float top)
			{
				if (r - l < 1e-4f || top - bottom < 1e-4f) return;
				if (front) b.Quad(new Vector3(r, bottom, z), new Vector3(r, top, z), new Vector3(l, top, z), new Vector3(l, bottom, z));
				else b.Quad(new Vector3(l, bottom, z), new Vector3(l, top, z), new Vector3(r, top, z), new Vector3(r, bottom, z));
			}
			if (hole == null)
			{
				Rect(x0, y0, x1, y1);
				return;
			}
			Hole h = hole.Value;
			Rect(x0, y0, h.Left, y1);
			Rect(h.Right, y0, x1, y1);
			Rect(h.Left, y0, h.Right, h.Bottom);
			int steps = h.Arch > 0f ? (b.Fine ? 10 : b.Middling ? 6 : 4) : 1;
			for (int i = 0; i < steps; i++)
			{
				float l = h.Left + (h.Right - h.Left) * i / steps, r = h.Left + (h.Right - h.Left) * (i + 1) / steps;
				float hl = h.HeadAt(l), hr = h.HeadAt(r);
				if (front) b.Quad(new Vector3(r, hr, z), new Vector3(r, y1, z), new Vector3(l, y1, z), new Vector3(l, hl, z));
				else b.Quad(new Vector3(l, hl, z), new Vector3(l, y1, z), new Vector3(r, y1, z), new Vector3(r, hr, z));
				// The head of the hole.
				if (front) b.Quad(new Vector3(r, hr, depth), new Vector3(r, hr, z), new Vector3(l, hl, z), new Vector3(l, hl, depth));
				else b.Quad(new Vector3(l, hl, depth), new Vector3(l, hl, z), new Vector3(r, hr, z), new Vector3(r, hr, depth));
			}
			float side = h.HeadAt(h.Left);
			float lo = Math.Min(z, depth), hi = Math.Max(z, depth);
			b.Quad(new Vector3(h.Left, h.Bottom, lo), new Vector3(h.Left, side, lo), new Vector3(h.Left, side, hi), new Vector3(h.Left, h.Bottom, hi));
			b.Quad(new Vector3(h.Right, h.Bottom, hi), new Vector3(h.Right, side, hi), new Vector3(h.Right, side, lo), new Vector3(h.Right, h.Bottom, lo));
			if (h.Bottom > y0 + 1e-3f)
			{
				b.Quad(new Vector3(h.Left, h.Bottom, lo), new Vector3(h.Left, h.Bottom, hi), new Vector3(h.Right, h.Bottom, hi), new Vector3(h.Right, h.Bottom, lo));
			}
		}

		private static Surface OuterSurface(Facing facing)
		{
			switch (facing)
			{
				case Facing.Stone: return Surface.Stone;
				case Facing.Brick: return Surface.Brick;
				case Facing.Log: return Surface.Log;
				case Facing.Board: return Surface.Board;
				case Facing.Adobe: return Surface.Adobe;
				case Facing.Bamboo: return Surface.Bamboo;
				default: return Surface.Plaster;
			}
		}

		private static float OuterDepth(Facing facing) => facing == Facing.Timber ? 0.09f : facing == Facing.Log ? 0.04f : facing == Facing.Board ? 0.1f : facing == Facing.Bamboo ? 0.07f : Half;

		/// <summary>The solid boxes of a wall round a hole a player walks through, or one box when nothing passes.</summary>
		private static void WallSolid(PieceBuilder b, Hole? passage, float halfWidth, float height, float half)
		{
			if (passage == null)
			{
				b.SolidBetween(-halfWidth, 0f, -half, halfWidth, height, half);
				return;
			}
			Hole h = passage.Value;
			b.SolidBetween(-halfWidth, 0f, -half, h.Left, height, half);
			b.SolidBetween(h.Right, 0f, -half, halfWidth, height, half);
			b.SolidBetween(h.Left, h.Top, -half, h.Right, height, half);
			b.Opening(h.Left, h.Bottom, h.Right, h.Top);
		}

		/// <summary>A length of outside wall with its inside face, skirting and the dressing its facing calls for.</summary>
		private static void OuterWall(PieceBuilder b, Facing facing, int look, Hole? hole, bool passage, float halfWidth = 1f)
		{
			float outer = OuterDepth(facing);
			b.Use(OuterSurface(facing));
			Skin(b, outer, 0f, -halfWidth, halfWidth, 0f, High, hole);
			b.Use(facing == Facing.Log || facing == Facing.Board ? Surface.Planks : facing == Facing.Bamboo ? Surface.Reed : Surface.Plaster);
			Skin(b, -Half, 0f, -halfWidth, halfWidth, 0f, High, hole);
			WallSolid(b, passage ? hole : null, halfWidth, High, Half);

			if (b.Middling && facing != Facing.Adobe)
			{
				// Skirting inside, broken by a doorway.
				b.Use(Surface.Timber);
				if (hole != null && hole.Value.Bottom < 0.15f)
				{
					b.Box(-halfWidth, 0f, -Half - 0.03f, hole.Value.Left - 0.1f, 0.16f, -Half, 0.01f, 0, Faces.Sides | Faces.Bottom | Faces.Front);
					b.Box(hole.Value.Right + 0.1f, 0f, -Half - 0.03f, halfWidth, 0.16f, -Half, 0.01f, 0, Faces.Sides | Faces.Bottom | Faces.Front);
				}
				else
				{
					b.Box(-halfWidth, 0f, -Half - 0.03f, halfWidth, 0.16f, -Half, 0.01f, 0, Faces.Sides | Faces.Bottom | Faces.Front);
				}
			}

			switch (facing)
			{
				case Facing.Timber: TimberFrame(b, look, hole, halfWidth); break;
				case Facing.Stone:
				case Facing.Brick: Masonry(b, facing, look, hole, halfWidth); break;
				case Facing.Log: Logs(b, hole, halfWidth); break;
				case Facing.Board: Boards(b, hole, halfWidth, 0f, High); break;
				case Facing.Adobe: Clay(b, look, hole, halfWidth); break;
				case Facing.Bamboo: Canes(b, hole, halfWidth); break;
			}
		}

		/// <summary>A clay wall: thicker at the foot, the ends of the ceiling's beams showing, bricks where the coat came off.</summary>
		private static void Clay(PieceBuilder b, int look, Hole? hole, float w)
		{
			if (b.Level > 1) return;
			b.Use(Surface.Adobe);
			const float foot = 0.62f, thick = Half + 0.09f;
			void Foot(float x0, float x1, bool endLeft, bool endRight)
			{
				b.Quad(new Vector3(x1, 0f, thick), new Vector3(x1, foot, Half), new Vector3(x0, foot, Half), new Vector3(x0, 0f, thick));
				if (endLeft) b.Triangle(new Vector3(x0, 0f, thick), new Vector3(x0, foot, Half), new Vector3(x0, 0f, Half));
				if (endRight) b.Triangle(new Vector3(x1, 0f, Half), new Vector3(x1, foot, Half), new Vector3(x1, 0f, thick));
			}
			if (hole != null && hole.Value.Bottom < 0.1f)
			{
				Foot(-w, hole.Value.Left - 0.04f, false, true);
				Foot(hole.Value.Right + 0.04f, w, true, false);
			}
			else Foot(-w, w, false, false);

			b.Use(Surface.Timber);
			if (hole != null)
			{
				Hole h = hole.Value;
				// A straight head needs a beam over it; an arch carries itself.
				if (h.Arch <= 0f) b.Box(h.Left - 0.2f, h.Top, Half - 0.04f, h.Right + 0.2f, h.Top + 0.15f, Half + 0.035f, 0.02f, 0, Faces.Back, true);
				b.Use(Surface.Adobe);
				if (h.Bottom > 0.1f) b.Box(h.Left - 0.12f, h.Bottom - 0.1f, Half - 0.03f, h.Right + 0.12f, h.Bottom, Half + 0.09f, 0.035f, 0, Faces.Back, true);
				b.Use(Surface.Timber);
			}
			StructureRandom random = b.Random;
			int beams = (int)Math.Round(w * 2f);
			for (int i = 0; i < beams; i++)
			{
				float x = -w + (i + 0.5f) * 2f * w / beams, y = High - 0.3f, reach = random.Between(0.24f, 0.38f);
				if (hole != null && hole.Value.Top > y - 0.22f && x > hole.Value.Left - 0.1f && x < hole.Value.Right + 0.1f) continue;
				b.Round(new Vector3(x, y, Half - 0.03f), new Vector3(x + random.Between(-0.02f, 0.02f), y - random.Between(0f, 0.03f), Half + reach), 0.075f, 0.068f, b.Sides(8), false);
			}
			if (hole != null || look == 0 || !b.Fine) return;
			b.Use(Surface.Brick);
			float left = random.Between(-0.6f, 0.1f), low = random.Between(0.8f, 1.7f);
			for (int row = 0; row < 3 + look; row++)
			{
				float from = left + random.Between(-0.12f, 0.12f), to = left + 0.5f + random.Between(-0.14f, 0.2f);
				b.Box(from, low + row * 0.09f, Half - 0.02f, to, low + row * 0.09f + 0.08f, Half + 0.012f, 0.008f, 0, Faces.Back, true);
			}
		}

		/// <summary>Upright canes bound to rails with cord.</summary>
		private static void Canes(PieceBuilder b, Hole? hole, float w)
		{
			if (b.Level > 1) return;
			const float r = 0.055f, z = 0.05f;
			StructureRandom random = b.Random;
			b.Use(Surface.Bamboo);
			if (b.Fine)
			{
				int canes = (int)Math.Round(w * 9f);
				for (int i = 0; i < canes; i++)
				{
					float x = -w + (i + 0.5f) * 2f * w / canes, shift = random.Range(16) * 0.125f;
					void Cane(float y0, float y1)
					{
						if (y1 - y0 < 0.08f) return;
						Vector3 last = default;
						for (int k = 0; k <= 3; k++)
						{
							double a = Math.PI * k / 3;
							var p = new Vector3(x - (float)Math.Cos(a) * r, 0f, z + (float)Math.Sin(a) * r);
							if (k > 0)
							{
								b.Quad(new Vector3(p.x, y0, p.z), new Vector3(p.x, y1, p.z), new Vector3(last.x, y1, last.z), new Vector3(last.x, y0, last.z),
									new Vector2(k * 0.06f + shift, y0 + shift), new Vector2(k * 0.06f + shift, y1 + shift), new Vector2((k - 1) * 0.06f + shift, y1 + shift), new Vector2((k - 1) * 0.06f + shift, y0 + shift));
							}
							last = p;
						}
					}
					if (hole != null && x > hole.Value.Left - 0.08f && x < hole.Value.Right + 0.08f)
					{
						Cane(0f, hole.Value.Bottom - 0.08f);
						Cane(hole.Value.Top + 0.08f, High);
					}
					else Cane(0f, High);
				}
			}
			void Rail(float y, float x0, float x1) => b.Round(new Vector3(x0, y, 0.12f), new Vector3(x1, y, 0.12f), 0.05f, 0.05f, b.Sides(7), false, false);
			foreach (float y in new[] { 0.16f, 1.72f, High - 0.14f })
			{
				if (hole != null && y > hole.Value.Bottom && y < hole.Value.Top)
				{
					Rail(y, -w, hole.Value.Left - 0.08f);
					Rail(y, hole.Value.Right + 0.08f, w);
				}
				else Rail(y, -w, w);
			}
			if (hole == null) return;
			Hole h = hole.Value;
			for (int side = -1; side <= 1; side += 2)
			{
				float x = side < 0 ? h.Left - 0.06f : h.Right + 0.06f;
				b.Round(new Vector3(x, h.Bottom < 0.1f ? 0f : h.Bottom - 0.16f, 0.13f), new Vector3(x, h.Top + 0.16f, 0.13f), 0.065f, 0.065f, b.Sides(8), h.Bottom > 0.1f);
			}
			b.Round(new Vector3(h.Left - 0.2f, h.Top + 0.06f, 0.15f), new Vector3(h.Right + 0.2f, h.Top + 0.06f, 0.15f), 0.06f, 0.06f, b.Sides(8));
			if (h.Bottom > 0.1f) b.Round(new Vector3(h.Left - 0.2f, h.Bottom - 0.06f, 0.15f), new Vector3(h.Right + 0.2f, h.Bottom - 0.06f, 0.15f), 0.06f, 0.06f, b.Sides(8));
			if (!b.Fine) return;
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1; side += 2)
			{
				float x = side < 0 ? h.Left - 0.06f : h.Right + 0.06f;
				b.Box(x - 0.085f, h.Top - 0.02f, 0.05f, x + 0.085f, h.Top + 0.14f, 0.225f, 0.02f, 0, Faces.Back);
				if (h.Bottom > 0.1f) b.Box(x - 0.085f, h.Bottom - 0.14f, 0.05f, x + 0.085f, h.Bottom + 0.02f, 0.225f, 0.02f, 0, Faces.Back);
			}
		}

		/// <summary>The beams of a timber-framed wall: sill, head, studs beside the hole, and a brace by look.</summary>
		private static void TimberFrame(PieceBuilder b, int look, Hole? hole, float w)
		{
			const float back = 0.02f, front = 0.17f, bevel = 0.022f;
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			bool door = hole != null && hole.Value.Bottom < 0.1f;
			void Horizontal(float y0, float y1, float from, float to, float z = front)
			{
				b.Box(from, y0, back, to, y1, z, bevel, 0, Faces.Back | Faces.Sides, true);
			}
			void Upright(float x, float y0, float y1, float width = 0.18f)
			{
				b.Box(x - width * 0.5f, y0, back, x + width * 0.5f, y1, front - 0.012f, bevel, 1, Faces.Back | Faces.Ends, true);
			}
			void Brace(float xa, float ya, float xb, float yb)
			{
				b.Beam(new Vector3(xa, ya, 0.085f), new Vector3(xb, yb, 0.085f), 0.14f, 0.15f, new Vector3(0f, 0f, 1f), bevel, Faces.Front | Faces.Back | Faces.Bottom);
			}

			if (door)
			{
				Horizontal(0f, 0.22f, -w, hole.Value.Left - 0.08f);
				Horizontal(0f, 0.22f, hole.Value.Right + 0.08f, w);
			}
			else
			{
				Horizontal(0f, 0.22f, -w, w);
			}
			Horizontal(High - 0.24f, High, -w, w, front + 0.02f);

			if (hole != null)
			{
				Hole h = hole.Value;
				Upright(h.Left - 0.08f, door ? 0f : 0.2f, High - 0.22f, 0.16f);
				Upright(h.Right + 0.08f, door ? 0f : 0.2f, High - 0.22f, 0.16f);
				Horizontal(h.Top, h.Top + 0.16f, h.Left, h.Right);
				if (!door) Horizontal(h.Bottom - 0.14f, h.Bottom, h.Left - 0.04f, h.Right + 0.04f, front + 0.05f);
				if (!door && look % 2 == 1)
				{
					Brace(h.Left, 0.2f, 0f, h.Bottom - 0.14f);
					Brace(h.Right, 0.2f, 0f, h.Bottom - 0.14f);
				}
				return;
			}
			switch (look)
			{
				case 0: // Rail and stud.
					Horizontal(1.5f, 1.66f, -w, w);
					Upright(0f, 0.2f, 1.5f);
					Upright(0f, 1.66f, High - 0.22f);
					break;
				case 1: // A long brace leaning right.
					Brace(-w + 0.12f, 0.2f, w - 0.12f, High - 0.22f);
					Upright(0f, 1.75f, High - 0.22f);
					break;
				case 2: // The same, leaning left.
					Brace(w - 0.12f, 0.2f, -w + 0.12f, High - 0.22f);
					Upright(0f, 1.75f, High - 0.22f);
					break;
				case 3: // A cross under a rail.
					Horizontal(1.5f, 1.66f, -w, w);
					Brace(-w + 0.12f, 0.2f, w - 0.12f, 1.5f);
					Brace(w - 0.12f, 0.2f, -w + 0.12f, 1.5f);
					Upright(0f, 1.66f, High - 0.22f);
					break;
				default: // Knee braces.
					Upright(0f, 0.2f, High - 0.22f);
					Brace(-w + 0.1f, 2.1f, -0.08f, High - 0.22f);
					Brace(w - 0.1f, 2.1f, 0.08f, High - 0.22f);
					break;
			}
		}

		/// <summary>Stones that stand proud of a masonry wall, a band at the top, and dressed stones round the hole.</summary>
		private static void Masonry(PieceBuilder b, Facing facing, int look, Hole? hole, float w)
		{
			if (b.Level > 1) return;
			b.Use(Surface.StoneTrim);
			b.Box(-w, High - 0.2f, Half - 0.02f, w, High, Half + 0.05f, 0.02f, 0, Faces.Back | Faces.Sides);
			if (hole != null)
			{
				Hole h = hole.Value;
				bool door = h.Bottom < 0.1f;
				float z0 = Half - 0.03f, z1 = Half + 0.045f;
				if (h.Arch > 0f && b.Fine)
				{
					// Wedge stones round the arch.
					int stones = 7;
					for (int i = 0; i < stones; i++)
					{
						float t = (i + 0.5f) / stones;
						float x = h.Left + (h.Right - h.Left) * t;
						float slope = (h.HeadAt(x + 0.04f) - h.HeadAt(x - 0.04f)) / 0.08f;
						float length = (float)Math.Sqrt(1f + slope * slope);
						Vector3 along = new Vector3(1f / length, slope / length, 0f);
						Vector3 outward = new Vector3(-along.y, along.x, 0f);
						float half = (h.Right - h.Left) / stones * 0.5f * Math.Min(1.7f, length) + 0.015f;
						float reach = i == stones / 2 ? 0.17f : 0.13f;
						b.Block(new Vector3(x, h.HeadAt(x), (z0 + z1) * 0.5f) + outward * (reach - 0.01f), along * half, outward * reach, new Vector3(0f, 0f, (z1 - z0) * 0.5f + 0.01f), 0.02f, 0, Faces.Back, true);
					}
				}
				else
				{
					b.Box(h.Left - 0.2f, h.Top, z0, h.Right + 0.2f, h.Top + 0.26f, z1 + 0.02f, 0.025f, 0, Faces.Back, true);
				}
				float head = h.HeadAt(h.Left);
				int rows = Math.Max(2, (int)Math.Round((head - h.Bottom) / 0.34f));
				if (!b.Fine) rows = 1;
				for (int i = 0; i < rows; i++)
				{
					float y0 = h.Bottom + (head - h.Bottom) * i / rows, y1 = h.Bottom + (head - h.Bottom) * (i + 1) / rows;
					float wide = i % 2 == 0 ? 0.24f : 0.15f;
					b.Box(h.Left - wide, y0 + 0.008f, z0, h.Left, y1 - 0.008f, z1, 0.02f, 0, Faces.Back, true);
					b.Box(h.Right, y0 + 0.008f, z0, h.Right + wide, y1 - 0.008f, z1, 0.02f, 0, Faces.Back, true);
				}
				if (!door) b.Box(h.Left - 0.16f, h.Bottom - 0.12f, z0, h.Right + 0.16f, h.Bottom, z1 + 0.06f, 0.02f, 0, Faces.Back, true);
			}
			if (!b.Fine || facing != Facing.Stone) return;
			b.Use(Surface.Stone);
			// A few bold stones; they keep clear of the hole.
			StructureRandom random = b.Random;
			for (int i = 0; i < 4 + look; i++)
			{
				float sx = random.Between(0.13f, 0.22f), sy = random.Between(0.08f, 0.13f);
				float x = random.Between(-w + 0.4f, w - 0.4f), y = random.Between(0.2f, High - 0.5f);
				if (hole != null && x + sx > hole.Value.Left - 0.28f && x - sx < hole.Value.Right + 0.28f && y + sy > hole.Value.Bottom - 0.2f && y - sy < hole.Value.Top + 0.3f) continue;
				b.Box(x - sx, y - sy, Half - 0.04f, x + sx, y + sy, Half + 0.035f, 0.03f, -1, Faces.Back, true);
			}
		}

		private const float LogStep = 0.4f;

		/// <summary>Round logs laid on one another, cut short beside the hole.</summary>
		private static void Logs(PieceBuilder b, Hole? hole, float w)
		{
			if (b.Level > 1) return;
			b.Use(Surface.Log);
			int rows = (int)Math.Round(High / LogStep);
			for (int i = 0; i < rows; i++)
			{
				float y = (i + 0.5f) * LogStep;
				if (hole != null && y + 0.12f > hole.Value.Bottom && y - 0.12f < hole.Value.Top)
				{
					Log(b, -w, hole.Value.Left - 0.1f, y);
					Log(b, hole.Value.Right + 0.1f, w, y);
				}
				else
				{
					Log(b, -w, w, y);
				}
			}
			if (hole != null)
			{
				Hole h = hole.Value;
				b.Use(Surface.Timber);
				b.Box(h.Left - 0.14f, h.Bottom, 0f, h.Left, h.Top + 0.14f, 0.27f, 0.02f, 1, Faces.Back, true);
				b.Box(h.Right, h.Bottom, 0f, h.Right + 0.14f, h.Top + 0.14f, 0.27f, 0.02f, 1, Faces.Back, true);
				b.Box(h.Left - 0.2f, h.Top, 0f, h.Right + 0.2f, h.Top + 0.17f, 0.29f, 0.02f, 0, Faces.Back, true);
				if (h.Bottom > 0.1f) b.Box(h.Left - 0.2f, h.Bottom - 0.14f, 0f, h.Right + 0.2f, h.Bottom, 0.32f, 0.02f, 0, Faces.Back, true);
			}
		}

		/// <summary>The outward half of a log lying along x.</summary>
		private static void Log(PieceBuilder b, float x0, float x1, float y)
		{
			if (x1 - x0 < 0.03f) return;
			const float r = 0.215f;
			int sides = b.Fine ? 6 : 3;
			float shift = b.Random.Range(16) * 0.125f;
			Vector3 last = default;
			for (int i = 0; i <= sides; i++)
			{
				double a = -Math.PI * 0.5 + Math.PI * i / sides;
				var p = new Vector3(0f, y + (float)Math.Sin(a) * r, 0.02f + (float)Math.Cos(a) * r);
				if (i > 0)
				{
					float v0 = (i - 1) * 0.11f + shift, v1 = i * 0.11f + shift;
					b.Quad(new Vector3(x1, last.y, last.z), new Vector3(x1, p.y, p.z), new Vector3(x0, p.y, p.z), new Vector3(x0, last.y, last.z),
						new Vector2(x1 + shift, v0), new Vector2(x1 + shift, v1), new Vector2(x0 + shift, v1), new Vector2(x0 + shift, v0));
				}
				last = p;
			}
		}

		/// <summary>Upright boards with cover strips over the joints.</summary>
		private static void Boards(PieceBuilder b, Hole? hole, float w, float y0, float y1)
		{
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			int strips = b.Fine ? (int)Math.Round(w * 4f) : (int)Math.Round(w * 2f);
			for (int i = 0; i < strips; i++)
			{
				float x = -w + (i + 0.5f) * 2f * w / strips;
				void Strip(float from, float to)
				{
					if (to - from > 0.06f) b.Box(x - 0.035f, from, 0.08f, x + 0.035f, to, 0.135f, 0.01f, 1, Faces.Back | Faces.Ends, true);
				}
				if (hole != null && x > hole.Value.Left - 0.12f && x < hole.Value.Right + 0.12f)
				{
					Strip(y0, hole.Value.Bottom - 0.1f);
					Strip(hole.Value.Top + 0.1f, y1);
				}
				else
				{
					Strip(y0, y1);
				}
			}
			bool door = hole != null && hole.Value.Bottom < 0.1f;
			void Rail(float at, float to, float from, float until) => b.Box(from, at, 0.06f, until, to, 0.17f, 0.02f, 0, Faces.Back | Faces.Sides, true);
			if (door)
			{
				Rail(y0, y0 + 0.2f, -w, hole.Value.Left - 0.1f);
				Rail(y0, y0 + 0.2f, hole.Value.Right + 0.1f, w);
			}
			else
			{
				Rail(y0, y0 + 0.2f, -w, w);
			}
			Rail(y1 - 0.2f, y1, -w, w);
			if (hole != null)
			{
				Hole h = hole.Value;
				b.Box(h.Left - 0.14f, h.Bottom, 0.04f, h.Left, h.Top, 0.18f, 0.02f, 1, Faces.Back, true);
				b.Box(h.Right, h.Bottom, 0.04f, h.Right + 0.14f, h.Top, 0.18f, 0.02f, 1, Faces.Back, true);
				b.Box(h.Left - 0.14f, h.Top, 0.04f, h.Right + 0.14f, h.Top + 0.15f, 0.19f, 0.02f, 0, Faces.Back, true);
				if (!door) b.Box(h.Left - 0.18f, h.Bottom - 0.12f, 0.04f, h.Right + 0.18f, h.Bottom, 0.22f, 0.02f, 0, Faces.Back, true);
			}
		}

		// ── What fills a hole ──

		/// <summary>A window's frame, glazing bars and glass, set in the middle of the wall.</summary>
		private static void Glazing(PieceBuilder b, Hole h, int bars, int rows)
		{
			float side = h.HeadAt(h.Left);
			if (h.Right - h.Left > 0.5f) b.Mark(MarkKind.Window, new Vector3((h.Left + h.Right) * 0.5f, (h.Bottom + side) * 0.5f, 0f), (h.Right - h.Left) * (side - h.Bottom) / 1.2f);
			b.Use(Surface.Glass);
			int steps = h.Arch > 0f ? (b.Middling ? 6 : 3) : 1;
			for (int i = 0; i < steps; i++)
			{
				float l = h.Left + (h.Right - h.Left) * i / steps, r = h.Left + (h.Right - h.Left) * (i + 1) / steps;
				float hl = h.HeadAt(l), hr = h.HeadAt(r);
				b.Quad(new Vector3(r, h.Bottom, 0f), new Vector3(r, hr, 0f), new Vector3(l, hl, 0f), new Vector3(l, h.Bottom, 0f));
				b.Quad(new Vector3(l, h.Bottom, 0f), new Vector3(l, hl, 0f), new Vector3(r, hr, 0f), new Vector3(r, h.Bottom, 0f));
			}
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			const float f = 0.055f, z = 0.045f;
			b.Box(h.Left, h.Bottom, -z, h.Left + f, side, z, 0.008f, 1, Faces.Ends, true);
			b.Box(h.Right - f, h.Bottom, -z, h.Right, side, z, 0.008f, 1, Faces.Ends, true);
			b.Box(h.Left, h.Bottom, -z, h.Right, h.Bottom + f, z, 0.008f, 0, Faces.Sides, true);
			if (h.Arch <= 0f) b.Box(h.Left, h.Top - f, -z, h.Right, h.Top, z, 0.008f, 0, Faces.Sides, true);
			for (int i = 1; i < bars; i++)
			{
				float x = h.Left + (h.Right - h.Left) * i / bars;
				b.Box(x - 0.02f, h.Bottom, -0.028f, x + 0.02f, h.HeadAt(x), 0.028f, 0f, 1, Faces.Ends, true);
			}
			for (int i = 1; i < rows; i++)
			{
				float y = h.Bottom + (side - h.Bottom) * i / rows;
				b.Box(h.Left, y - 0.02f, -0.028f, h.Right, y + 0.02f, 0.028f, 0f, 0, Faces.Sides, true);
			}
		}

		/// <summary>The board under a window inside, and its casing.</summary>
		private static void Casing(PieceBuilder b, Hole h, bool door)
		{
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			const float z0 = -Half - 0.035f, z1 = -Half + 0.01f;
			float side = h.HeadAt(h.Left);
			b.Box(h.Left - 0.1f, h.Bottom, z0, h.Left, side + (h.Arch > 0f ? 0f : 0.1f), z1, 0.01f, 1, Faces.Front, true);
			b.Box(h.Right, h.Bottom, z0, h.Right + 0.1f, side + (h.Arch > 0f ? 0f : 0.1f), z1, 0.01f, 1, Faces.Front, true);
			if (h.Arch <= 0f) b.Box(h.Left - 0.1f, h.Top, z0, h.Right + 0.1f, h.Top + 0.12f, z1, 0.01f, 0, Faces.Front, true);
			if (!door) b.Box(h.Left - 0.14f, h.Bottom - 0.05f, z0 - 0.08f, h.Right + 0.14f, h.Bottom, z1, 0.012f, 0, Faces.Front, true);
		}

		private static void Shutters(PieceBuilder b, Hole h, float outer)
		{
			if (b.Level > 1) return;
			for (int k = -1; k <= 1; k += 2)
			{
				float inner = k < 0 ? h.Left - 0.03f : h.Right + 0.03f;
				float outside = inner + k * 0.36f;
				float x0 = Math.Min(inner, outside), x1 = Math.Max(inner, outside);
				b.Use(Surface.Paint);
				b.Box(x0, h.Bottom - 0.02f, outer, x1, h.Top + 0.02f, outer + 0.045f, 0.012f, 1, Faces.Back, true);
				if (!b.Fine) continue;
				b.Box(x0 + 0.02f, h.Bottom + 0.14f, outer + 0.04f, x1 - 0.02f, h.Bottom + 0.24f, outer + 0.07f, 0.01f, 0, Faces.Back, true);
				b.Box(x0 + 0.02f, h.Top - 0.24f, outer + 0.04f, x1 - 0.02f, h.Top - 0.14f, outer + 0.07f, 0.01f, 0, Faces.Back, true);
				b.Use(Swatch.Iron);
				float hinge = k < 0 ? x1 : x0;
				b.Box(hinge - 0.06f, h.Bottom + 0.17f, outer + 0.06f, hinge + 0.06f, h.Bottom + 0.21f, outer + 0.082f, 0f, -1, Faces.Back);
				b.Box(hinge - 0.06f, h.Top - 0.21f, outer + 0.06f, hinge + 0.06f, h.Top - 0.17f, outer + 0.082f, 0f, -1, Faces.Back);
			}
		}

		// ── The list ──

		private static readonly Facing[] WallFacings = { Facing.Timber, Facing.Stone, Facing.Log, Facing.Board, Facing.Brick, Facing.Adobe, Facing.Bamboo };

		private static void Shell(List<BuiltinPiece> list)
		{
			Add(list, PieceRole.Foundation, Facing.Stone, "Foundation", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, -1f, -0.2f, 1f, 0f, 0.2f, 0f, -1, Faces.Sides | Faces.Bottom | Faces.Back);
				b.SolidBetween(-1f, -1f, -0.2f, 1f, 0f, 0.24f);
				if (b.Level > 1) return;
				float[] cuts = { -1f, -0.35f, 0.2f, 1f };
				for (int i = 0; i < 3; i++)
				{
					b.Box(cuts[i] + 0.008f, -0.95f, 0.1f, cuts[i + 1] - 0.008f, -0.06f - 0.02f * (i % 2), 0.245f, 0.035f, -1, Faces.Back | Faces.Bottom, true);
				}
				b.Use(Surface.StoneTrim);
				b.Box(-1f, -0.1f, 0f, 1f, 0f, 0.27f, 0.025f, 0, Faces.Back | Faces.Sides | Faces.Bottom);
			});
			Add(list, PieceRole.Sill, Facing.Any, "Sill", 1f, b =>
			{
				b.Use(Surface.Board);
				b.Box(-1f, -0.4f, -0.14f, 1f, -0.16f, 0.17f, 0f, -1, Faces.Sides | Faces.Top);
				b.Use(Surface.Timber);
				b.Box(-1f, -0.17f, -0.16f, 1f, 0f, 0.23f, 0.025f, 0, Faces.Sides, true);
				b.SolidBetween(-1f, -0.4f, -0.2f, 1f, 0f, 0.22f);
			});
			Add(list, PieceRole.SillPost, Facing.Any, "Sill Post", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.25f, -0.4f, -0.25f, 0.25f, 0f, 0.25f, 0.03f, 1, Faces.Bottom, true);
			});
			Add(list, PieceRole.FoundationPost, Facing.Stone, "Foundation Post", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.27f, -1f, -0.27f, 0.27f, 0f, 0.27f, 0.035f, -1, Faces.Bottom);
			});
			Add(list, PieceRole.Floor, Facing.Board, "Floor Boards", 1f, b => FloorPiece(b, Surface.Planks));
			Add(list, PieceRole.Floor, Facing.Stone, "Floor Flagstones", 1f, b => FloorPiece(b, Surface.Flagstone));
			Add(list, PieceRole.Ceiling, Facing.Any, "Ceiling", 1f, b =>
			{
				b.Use(Surface.Planks);
				b.Quad(new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f));
				CeilingUnderside(b);
				b.SolidBetween(-1f, -0.2f, -1f, 1f, 0f, 1f);
			});

			foreach (Facing facing in WallFacings)
			{
				Facing f = facing;
				string name = facing.ToString();
				int looks = facing == Facing.Timber ? 5 : facing == Facing.Stone || facing == Facing.Adobe ? 3 : 1;
				for (int i = 0; i < looks; i++)
				{
					int look = i;
					Add(list, PieceRole.Wall, f, looks == 1 ? $"Wall {name}" : $"Wall {name} {i + 1}", i == 0 ? 1.4f : 1f, b => OuterWall(b, f, look, null, false));
				}

				bool massive = f == Facing.Stone || f == Facing.Brick || f == Facing.Adobe;
				float arch = massive ? 0.16f : 0f;
				Hole window = Hole.Centred(0.98f, 1f, 2.3f, arch);
				float shutterDepth = f == Facing.Log ? 0.2f : f == Facing.Timber ? 0.16f : f == Facing.Bamboo ? 0.17f : Half;
				Add(list, PieceRole.WallWindow, f, $"Wall {name} Window", 1f, b =>
				{
					OuterWall(b, f, 0, window, false);
					Glazing(b, window, 2, 3);
					Casing(b, window, false);
				});
				Add(list, PieceRole.WallWindow, f, $"Wall {name} Window Shutters", 1.4f, b =>
				{
					Hole square = Hole.Centred(0.98f, 1f, 2.3f);
					OuterWall(b, f, 1, square, false);
					Glazing(b, square, 2, 3);
					Casing(b, square, false);
					Shutters(b, square, shutterDepth);
				});

				float doorArch = massive ? 0.35f : 0f;
				Hole door = Hole.Centred(StructureMeasures.DoorWidth, 0f, StructureMeasures.DoorHeight, doorArch);
				Add(list, PieceRole.WallDoor, f, $"Wall {name} Door", 1f, b =>
				{
					OuterWall(b, f, 0, door, true);
					Casing(b, door, true);
					if (b.Level > 1) return;
					b.Use(Surface.StoneTrim);
					b.Box(door.Left, -0.02f, -Half, door.Right, 0.012f, 0.26f, 0.006f, 0, Faces.Bottom);
				});

				Hole wide = Hole.Centred(2.8f, 0f, 2.75f, massive ? 0.5f : 0f);
				Add(list, PieceRole.WallWideDoor, f, $"Wall {name} Wide Door", 1f, b =>
				{
					OuterWall(b, f, 0, wide, true, 2f);
				});

				Hole shop = Hole.Centred(1.5f, 0.75f, 2.35f, massive ? 0.2f : 0f);
				Add(list, PieceRole.WallShopWindow, f, $"Wall {name} Shop Window", 1f, b =>
				{
					OuterWall(b, f, 0, shop, false);
					Glazing(b, shop, 4, 3);
					Casing(b, shop, false);
				});

				Hole slit = Hole.Centred(0.26f, 1.1f, 2.3f, massive ? 0.13f : 0f);
				Add(list, PieceRole.WallSlit, f, $"Wall {name} Slit", 1f, b =>
				{
					OuterWall(b, f, 2, slit, false);
					Glazing(b, slit, 1, 1);
				});

				Hole lookout = Hole.Centred(1.44f, 1.05f, 2.75f, massive ? 0.45f : 0f);
				Add(list, PieceRole.WallLookout, f, $"Wall {name} Lookout", 1f, b =>
				{
					OuterWall(b, f, 0, lookout, false);
					b.Opening(lookout.Left, lookout.Bottom, lookout.Right, lookout.Top);
				});

				Hole tall = Hole.Centred(0.8f, 0.85f, 2.85f, 0.7f, true);
				if (!massive) tall = Hole.Centred(0.8f, 0.85f, 2.7f);
				Add(list, PieceRole.WallTallWindow, f, $"Wall {name} Tall Window", 1f, b =>
				{
					OuterWall(b, f, 0, tall, false);
					Glazing(b, tall, 2, 4);
				});

				Add(list, PieceRole.WallPost, f, $"Wall Post {name}", 1f, b => Post(b, f, 0));
				Add(list, PieceRole.CornerPost, f, $"Corner Post {name}", 1f, b => Post(b, f, 1));
				Add(list, PieceRole.InnerCornerPost, f, $"Inner Corner Post {name}", 1f, b => Post(b, f, 2));
			}
		}

		private static void FloorPiece(PieceBuilder b, Surface surface)
		{
			b.Use(surface);
			b.Quad(new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f));
			CeilingUnderside(b);
			b.SolidBetween(-1f, -0.2f, -1f, 1f, 0f, 1f);
		}

		/// <summary>What the room below sees: boards and two beams.</summary>
		private static void CeilingUnderside(PieceBuilder b)
		{
			const float y = -StructureMeasures.Slab;
			b.Use(Surface.Planks);
			b.Quad(new Vector3(-1f, y, 1f), new Vector3(-1f, y, -1f), new Vector3(1f, y, -1f), new Vector3(1f, y, 1f));
			// The sides show round a stairwell.
			b.Use(Surface.Timber);
			b.Box(-1f, y, -1f, 1f, 0f, 1f, 0f, 0, Faces.Ends);
			if (b.Level > 1) return;
			b.Box(-1f, y - 0.16f, -0.57f, 1f, y, -0.43f, 0.015f, 0, Faces.Top | Faces.Sides, true);
			b.Box(-1f, y - 0.16f, 0.43f, 1f, y, 0.57f, 0.015f, 0, Faces.Top | Faces.Sides, true);
		}

		/// <summary>Where two walls meet: 0 in a straight run, 1 at a corner pointing out (+x, +z), 2 at one pointing in.</summary>
		private static void Post(PieceBuilder b, Facing facing, int kind)
		{
			bool corner = kind == 1;
			switch (facing)
			{
				case Facing.Timber:
				{
					b.Use(Surface.Timber);
					float r = kind == 0 ? 0.13f : 0.19f;
					float back = kind == 0 ? -0.05f : -r;
					b.Box(-r, 0f, back, r, High, kind == 0 ? 0.185f : r + 0.01f, 0.03f, 1, Faces.Ends, true);
					break;
				}
				case Facing.Stone:
				case Facing.Brick:
				{
					if (kind == 0)
					{
						// Nothing to hide in a run of masonry but the joint in the band.
						b.Use(facing == Facing.Stone ? Surface.Stone : Surface.Brick);
						b.Box(-0.06f, 0f, Half - 0.04f, 0.06f, High, Half + 0.002f, 0f, -1, Faces.Back | Faces.Ends | Faces.Sides);
						break;
					}
					b.Use(facing == Facing.Stone ? Surface.Stone : Surface.Brick);
					b.Box(-Half, 0f, -Half, Half, High, Half, 0f, -1, Faces.Ends);
					if (b.Level > 1 || !corner) break;
					b.Use(Surface.StoneTrim);
					int rows = b.Fine ? 8 : 4;
					for (int i = 0; i < rows; i++)
					{
						float y0 = High * i / rows, y1 = High * (i + 1) / rows;
						float x = i % 2 == 0 ? 0.42f : 0.24f, z = i % 2 == 0 ? 0.24f : 0.42f;
						b.Box(Half + 0.045f - x, y0 + 0.008f, Half + 0.045f - z, Half + 0.045f, y1 - 0.008f, Half + 0.045f, 0.025f, -1, Faces.None, true);
					}
					break;
				}
				case Facing.Log:
				{
					if (kind == 0)
					{
						b.Use(Surface.Timber);
						b.Box(-0.1f, 0f, 0f, 0.1f, High, 0.29f, 0.03f, 1, Faces.Ends | Faces.Back, true);
						break;
					}
					b.Use(Surface.Log);
					b.Box(-Half, 0f, -Half, Half, High, Half, 0f, 1, Faces.Ends);
					if (!corner) break;
					b.SolidBetween(0f, 0f, -0.18f, 0.48f, High, 0.2f);
					b.SolidBetween(-0.18f, 0f, 0f, 0.2f, High, 0.48f);
					if (b.Level > 1) break;
					int rows = (int)Math.Round(High / LogStep);
					for (int i = 0; i < rows; i++)
					{
						float y = (i + 0.5f) * LogStep;
						// The two walls' logs ride over one another past the corner.
						b.Round(new Vector3(-0.1f, y, 0.02f), new Vector3(0.52f, y, 0.02f), 0.205f, 0.2f, 10, false);
						b.Round(new Vector3(0.02f, y - LogStep * 0.5f + 0.02f, -0.1f), new Vector3(0.02f, y - LogStep * 0.5f + 0.02f, 0.52f), 0.2f, 0.195f, 10, false);
					}
					break;
				}
				case Facing.Adobe:
				{
					b.Use(Surface.Adobe);
					if (kind == 0)
					{
						b.Box(-0.06f, 0f, Half - 0.04f, 0.06f, High, Half + 0.002f, 0f, -1, Faces.Back | Faces.Ends | Faces.Sides);
						break;
					}
					b.Box(-Half, 0f, -Half, Half, High, Half, 0f, -1, Faces.Ends);
					// Hands and rain rounded the corner; its foot is as thick as the walls'.
					if (!corner) break;
					b.SolidBetween(-Half, 0f, -Half, 0.23f, High, 0.23f);
					b.Round(new Vector3(0.02f, 0f, 0.02f), new Vector3(0f, High, 0f), 0.31f, 0.19f, b.Sides(12), false, false);
					break;
				}
				case Facing.Bamboo:
				{
					b.Use(Surface.Bamboo);
					float r = kind == 0 ? 0.075f : 0.15f, z = kind == 0 ? 0.12f : 0.02f;
					b.Round(new Vector3(kind == 0 ? 0f : z, 0f, z), new Vector3(kind == 0 ? 0f : z, High, z), r, r * 0.94f, b.Sides(10), false, false);
					if (kind != 0) b.Box(-0.1f, 0f, -0.1f, 0.1f, High, 0.1f, 0f, 1, Faces.Ends);
					if (!b.Fine) break;
					b.Use(Surface.Rope);
					foreach (float y in new[] { 0.16f, 1.72f, High - 0.14f }) b.Round(new Vector3(kind == 0 ? 0f : z, y - 0.09f, z), new Vector3(kind == 0 ? 0f : z, y + 0.09f, z), r + 0.02f, r + 0.02f, b.Sides(10), true, true);
					break;
				}
				default:
				{
					b.Use(Surface.Timber);
					float r = kind == 0 ? 0.09f : 0.17f;
					b.Box(-r, 0f, kind == 0 ? 0f : -r, r, High, kind == 0 ? 0.17f : r + 0.01f, 0.02f, 1, Faces.Ends, true);
					break;
				}
			}
		}
	}
}
