using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Fortress masonry: walls a metre thick with what stands on them and under them, and the spires over them.</summary>
	internal static partial class TowersParts
	{
		/// <summary>The outside and the inside of fortress walls, metres before their line.</summary>
		internal const float KeepOut = 0.86f, KeepIn = -0.14f;

		private const float High = StructureMeasures.Storey;

		private static void Masonry(List<BuiltinPiece> list)
		{
			Keep(list, TowersPart.KeepWall, "Keep Wall 1", b => KeepWall(b, 4));
			Keep(list, TowersPart.KeepWall, "Keep Wall 2", b => KeepWall(b, 7));
			Keep(list, TowersPart.KeepWall, "Keep Wall Putlogs", b =>
			{
				KeepWall(b, 3);
				if (!b.Fine) return;
				// The holes the builders' scaffold stood in.
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.52f - 0.06f, 2.46f, KeepOut - 0.05f, k * 0.52f + 0.06f, 2.59f, KeepOut + 0.004f, 0f, -1, Faces.Back);
			}, 0.6f);
			Keep(list, TowersPart.KeepSlit, "Keep Slit", b => KeepSlit(b, false));
			Keep(list, TowersPart.KeepSlit, "Keep Slit Crossed", b => KeepSlit(b, true), 0.6f);
			Keep(list, TowersPart.KeepWindow, "Keep Window", KeepWindow);
			Keep(list, TowersPart.KeepDoor, "Keep Door", KeepDoor);
			Keep(list, TowersPart.KeepGate, "Keep Gate", KeepGate);
			list.Add(TowersPart.KeepCorner, Facing.Any, "Keep Corner", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.02f, 0f, -0.02f, KeepOut, High, KeepOut, 0f, -1, Faces.Ends | Faces.Left | Faces.Back);
				b.SolidBetween(0f, 0f, 0f, KeepOut, High, KeepOut);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				int rows = b.Fine ? 8 : 4;
				for (int i = 0; i < rows; i++)
				{
					// Long and short work: every quoin turns the corner the other way.
					float y0 = High * i / rows + 0.008f, y1 = High * (i + 1) / rows - 0.008f, x = i % 2 == 0 ? 0.62f : 0.36f, z = i % 2 == 0 ? 0.36f : 0.62f, proud = KeepOut + 0.03f;
					b.Box(proud - x, y0, proud - z, proud, y1, proud, 0.025f, -1, Faces.Left | Faces.Back, true);
				}
			}).Breaks = true;
			list.Add(TowersPart.KeepOctCorner, Facing.Any, "Keep Blunt Corner", b =>
			{
				const float reach = 0.356f;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(Vector3.zero, new Vector3(0f, k * 22.5f, 0f));
					float x0 = k < 0 ? 0f : -reach, x1 = k < 0 ? reach : 0f;
					b.Use(Surface.Stone);
					b.Quad(new Vector3(x1, 0f, KeepOut), new Vector3(x1, High, KeepOut), new Vector3(x0, High, KeepOut), new Vector3(x0, 0f, KeepOut));
					b.Use(Surface.StoneTrim);
					int rows = b.Fine ? 8 : b.Middling ? 4 : 0;
					for (int i = 0; i < rows; i++)
					{
						float y0 = High * i / rows + 0.008f, y1 = High * (i + 1) / rows - 0.008f, far = i % 2 == 0 == k < 0 ? 0.05f : 0.28f, tip = reach + 0.012f;
						b.Box(k < 0 ? -far : -tip, y0, KeepOut - 0.05f, k < 0 ? tip : far, y1, KeepOut + 0.03f, 0.02f, -1, Faces.Back | (k < 0 ? Faces.Right : Faces.Left), true);
					}
					b.Pop();
				}
				b.Solid(new Vector3(0f, High * 0.5f, 0.45f), new Vector3(0.55f, High, 0.9f));
			}).Breaks = true;

			const float lip = KeepOut + 0.24f;
			list.Add(TowersPart.KeepFoot, Facing.Any, "Keep Foot", b =>
			{
				b.Use(Surface.Stone);
				b.Quad(new Vector3(1f, -1f, lip + 0.12f), new Vector3(1f, -0.10f, lip + 0.03f), new Vector3(-1f, -0.10f, lip + 0.03f), new Vector3(-1f, -1f, lip + 0.12f));
				b.Quad(new Vector3(-1f, -1f, KeepIn), new Vector3(-1f, 0f, KeepIn), new Vector3(1f, 0f, KeepIn), new Vector3(1f, -1f, KeepIn));
				b.Use(Surface.StoneTrim);
				int stones = b.Fine ? 3 : 1;
				for (int i = 0; i < stones; i++) b.Box(-1f + 2f * i / stones, -0.12f, KeepIn, -1f + 2f * (i + 1) / stones, 0f, lip + 0.05f, 0.02f, 0, Faces.Back | Faces.Bottom | (i == 0 ? Faces.Left : Faces.None) | (i == stones - 1 ? Faces.Right : Faces.None), true);
				b.SolidBetween(-1f, -1f, KeepIn, 1f, 0f, lip);
			}).Joins = true;
			list.Add(TowersPart.KeepFootCorner, Facing.Any, "Keep Foot Corner", b =>
			{
				b.Use(Surface.Stone);
				b.Hexa(new[]
				{
					new Vector3(0f, -1f, 0f), new Vector3(lip + 0.12f, -1f, 0f), new Vector3(0f, -0.1f, 0f), new Vector3(lip + 0.03f, -0.1f, 0f),
					new Vector3(0f, -1f, lip + 0.12f), new Vector3(lip + 0.12f, -1f, lip + 0.12f), new Vector3(0f, -0.1f, lip + 0.03f), new Vector3(lip + 0.03f, -0.1f, lip + 0.03f),
				}, 0f, -1, Faces.Back | Faces.Left | Faces.Ends, false);
				b.Use(Surface.StoneTrim);
				b.Box(0f, -0.12f, 0f, lip + 0.06f, 0f, lip + 0.06f, 0.02f, 0, Faces.Back | Faces.Left | Faces.Bottom, true);
				b.SolidBetween(0f, -1f, 0f, lip, 0f, lip);
			});
			list.Add(TowersPart.KeepOctFoot, Facing.Any, "Keep Blunt Foot", b =>
			{
				const float reach = lip * 0.4142f;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(Vector3.zero, new Vector3(0f, k * 22.5f, 0f));
					float x0 = k < 0 ? 0f : -reach - 0.05f, x1 = k < 0 ? reach + 0.05f : 0f;
					b.Use(Surface.Stone);
					b.Quad(new Vector3(x1, -1f, lip + 0.12f), new Vector3(x1, -0.10f, lip + 0.03f), new Vector3(x0, -0.10f, lip + 0.03f), new Vector3(x0, -1f, lip + 0.12f));
					b.Use(Surface.StoneTrim);
					Vector3 a = new Vector3(x0, 0f, lip + 0.05f), c = new Vector3(x1, 0f, lip + 0.05f), down = new Vector3(0f, -0.12f, 0f);
					Face(b, a, c, c + down, a + down, new Vector3(0f, 0f, 1f), 0);
					b.Triangle(Vector3.zero, a, c, 0);
					b.Pop();
				}
				b.Solid(new Vector3(0f, -0.5f, 0.58f), new Vector3(0.8f, 1f, 1.1f));
			});
			list.Add(TowersPart.KeepBatter, Facing.Any, "Keep Batter", b =>
			{
				b.Use(Surface.Stone);
				const float z = KeepOut + 0.34f;
				b.Quad(new Vector3(1f, 0f, z), new Vector3(1f, 1.55f, KeepOut), new Vector3(-1f, 1.55f, KeepOut), new Vector3(-1f, 0f, z));
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 a = new Vector3(k, 0f, KeepOut), c = new Vector3(k, 0f, z), d = new Vector3(k, 1.55f, KeepOut);
					if (k > 0) b.Triangle(a, d, c);
					else b.Triangle(a, c, d);
				}
				b.SolidBetween(-1f, 0f, KeepOut, 1f, 1.1f, z - 0.1f);
				if (!b.Fine) return;
				for (int i = 0; i < 4; i++)
				{
					float x = b.Random.Between(-0.75f, 0.75f), y = b.Random.Between(0.2f, 1.2f), at = z - 0.34f * y / 1.55f;
					b.Box(x - 0.18f, y - 0.09f, at - 0.1f, x + 0.18f, y + 0.09f, at + 0.03f, 0.03f, -1, Faces.Back, true);
				}
			}).Joins = true;
			list.Add(TowersPart.KeepBatterCorner, Facing.Any, "Keep Batter Corner", b =>
			{
				b.Use(Surface.Stone);
				const float o = KeepOut, z = KeepOut + 0.34f;
				Face(b, new Vector3(z, 0f, z), new Vector3(o, 1.55f, o), new Vector3(0f, 1.55f, o), new Vector3(0f, 0f, z), new Vector3(0f, 0f, 1f));
				Face(b, new Vector3(z, 0f, 0f), new Vector3(o, 1.55f, 0f), new Vector3(o, 1.55f, o), new Vector3(z, 0f, z), new Vector3(1f, 0f, 0f));
				b.SolidBetween(0f, 0f, 0f, z - 0.1f, 1.1f, z - 0.1f);
			});

			list.Add(TowersPart.KeepCap, Facing.Any, "Keep Wall Top", b => KeepTop(b, KeepOut, false)).Joins = true;
			list.Add(TowersPart.KeepCapCorner, Facing.Any, "Keep Wall Top Corner", b => KeepTopCorner(b, KeepOut));
			list.Add(TowersPart.KeepCorbels, Facing.Any, "Keep Corbels", b => KeepTop(b, KeepOut + 0.5f, true)).Joins = true;
			list.Add(TowersPart.KeepCorbelsCorner, Facing.Any, "Keep Corbels Corner", b =>
			{
				KeepTopCorner(b, KeepOut + 0.5f);
				if (b.Level > 1) return;
				b.Push(new Vector3(KeepOut, 0f, KeepOut), new Vector3(0f, 45f, 0f));
				Corbel(b, 0f, -0.2f, 0.62f, 0.30f);
				b.Pop();
			});
			list.Add(TowersPart.KeepBand, Facing.Any, "Keep Band", b =>
			{
				b.Use(Surface.StoneTrim);
				Weathered(b, -1f, 1f, KeepOut - 0.05f, KeepOut + 0.10f, -0.10f, 0.10f);
			}).Joins = true;
			list.Add(TowersPart.KeepBandCorner, Facing.Any, "Keep Band Corner", b =>
			{
				b.Use(Surface.StoneTrim);
				const float o = KeepOut + 0.10f, i = KeepOut;
				b.Box(-0.02f, -0.10f, -0.02f, o, 0.03f, o, 0.012f, 0, Faces.Left | Faces.Back | Faces.Top, true);
				b.Hexa(new[]
				{
					new Vector3(-0.02f, 0.03f, -0.02f), new Vector3(o, 0.03f, -0.02f), new Vector3(-0.02f, 0.10f, -0.02f), new Vector3(i, 0.10f, -0.02f),
					new Vector3(-0.02f, 0.03f, o), new Vector3(o, 0.03f, o), new Vector3(-0.02f, 0.10f, i), new Vector3(i, 0.10f, i),
				}, 0f, 0, Faces.Left | Faces.Back | Faces.Bottom);
			});

			list.Add(TowersPart.FloorPatch, Facing.Board, "Floor Patch Boards", b => FloorPatch(b, Surface.Planks));
			list.Add(TowersPart.FloorPatch, Facing.Stone, "Floor Patch Flags", b => FloorPatch(b, Surface.Flagstone));

			foreach (Facing cover in new[] { Facing.Shingle, Facing.Thatch })
			{
				Surface surface = cover == Facing.Thatch ? Surface.Thatch : Surface.Shingle;
				list.Add(TowersPart.OctSpire, cover, "Eight Sided Spire " + cover, b => SpireSide(b, 8, surface));
				list.Add(TowersPart.SquareSpire, cover, "Four Sided Spire " + cover, b => SpireSide(b, 4, surface));
			}
			list.Add(TowersPart.SpireTip, Facing.Any, "Spire Weathercock", b =>
			{
				b.Use(Surface.Metal);
				b.Lathe(new Vector3(0f, -0.3f, 0f), new[] { new Vector2(0.22f, 0f), new Vector2(0.10f, 0.3f), new Vector2(0.03f, 0.5f), new Vector2(0.025f, 1.7f), new Vector2(0f, 1.8f) }, 8);
				b.Use(Surface.Gilded);
				b.Ball(new Vector3(0f, 0.36f, 0f), new Vector3(0.12f, 0.12f, 0.12f), 10);
				if (!b.Middling) return;
				// A cock cut from one sheet: tail, back, neck, comb and beak.
				b.Extrude(new[]
				{
					new Vector2(-0.48f, 1.32f), new Vector2(-0.52f, 1.62f), new Vector2(-0.36f, 1.78f), new Vector2(-0.24f, 1.60f), new Vector2(-0.10f, 1.46f), new Vector2(0.10f, 1.50f), new Vector2(0.18f, 1.76f), new Vector2(0.22f, 1.88f),
					new Vector2(0.30f, 1.86f), new Vector2(0.34f, 1.76f), new Vector2(0.44f, 1.71f), new Vector2(0.33f, 1.66f), new Vector2(0.30f, 1.46f), new Vector2(0.18f, 1.28f), new Vector2(0.03f, 1.22f), new Vector2(-0.16f, 1.24f), new Vector2(-0.30f, 1.40f),
				}, -0.012f, 0.012f);
				b.Use(Surface.Metal);
				b.Box(-0.34f, 0.84f, -0.012f, 0.34f, 0.865f, 0.012f);
				b.Box(-0.012f, 0.84f, -0.34f, 0.012f, 0.865f, 0.34f);
			});
		}

		/// <summary>A piece of a fortress wall: laid end to end, and broken off where the building is a ruin.</summary>
		private static void Keep(List<BuiltinPiece> list, TowersPart part, string name, Action<PieceBuilder> build, float weight = 1f)
		{
			BuiltinPiece piece = list.Add(part, Facing.Any, name, build, weight);
			piece.Joins = true;
			piece.Breaks = true;
		}

		/// <summary>A face whose lit side is the one <paramref name="to"/> points to, whichever way round its corners come.</summary>
		internal static void Face(PieceBuilder b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 to, int grain = -1)
		{
			if (Vector3.Dot(Vector3.Cross(q - p, r - p) + Vector3.Cross(r - p, s - p), to) >= 0f) b.Quad(p, q, r, s, grain);
			else b.Quad(s, r, q, p, grain);
		}

		/// <summary>What a hole in a wall looks like from one side: half its width, its foot, where its head starts and how high that is.</summary>
		internal struct Hole
		{
			public float Half, Foot, Spring, Rise;

			public Hole(float half, float foot, float spring, float rise)
			{
				Half = half;
				Foot = foot;
				Spring = spring;
				Rise = rise;
			}
		}

		/// <summary>
		/// A wall facing +z with a hole that may be wider inside than outside, as an embrasure is: both faces and the splayed
		/// sides between them.
		/// </summary>
		internal static void Pierced(PieceBuilder b, float x0, float x1, float y0, float y1, float back, float front, Hole outside, Hole inside, bool pointed = false, int steps = 10)
		{
			steps = outside.Rise > 0f || inside.Rise > 0f ? b.Sides(steps) : 1;
			var rims = new Vector3[2][];
			for (int side = 0; side < 2; side++)
			{
				Hole hole = side == 0 ? inside : outside;
				float z = side == 0 ? back : front;
				var to = new Vector3(0f, 0f, side == 0 ? -1f : 1f);
				var rim = rims[side] = new Vector3[steps + 1];
				for (int i = 0; i <= steps; i++)
				{
					Vector2 p = hole.Rise > 0f ? OnArch(i / (float)steps, hole.Half, hole.Spring, hole.Rise, pointed, out _) : new Vector2(-hole.Half + 2f * hole.Half * i / steps, hole.Spring);
					rim[i] = new Vector3(p.x, p.y, z);
				}
				Vector3 P(float x, float y) => new Vector3(x, y, z);
				Face(b, P(x0, y0), P(x0, y1), P(-hole.Half, y1), P(-hole.Half, y0), to);
				Face(b, P(hole.Half, y0), P(hole.Half, y1), P(x1, y1), P(x1, y0), to);
				if (hole.Foot > y0 + 1e-3f) Face(b, P(-hole.Half, y0), P(-hole.Half, hole.Foot), P(hole.Half, hole.Foot), P(hole.Half, y0), to);
				for (int i = 0; i < steps; i++) Face(b, rim[i], P(rim[i].x, y1), P(rim[i + 1].x, y1), rim[i + 1], to);
			}
			Vector3 I(float x, float y) => new Vector3(x, y, back);
			Vector3 O(float x, float y) => new Vector3(x, y, front);
			Face(b, I(-inside.Half, inside.Foot), I(-inside.Half, inside.Spring), O(-outside.Half, outside.Spring), O(-outside.Half, outside.Foot), new Vector3(1f, 0f, 0f));
			Face(b, I(inside.Half, inside.Foot), I(inside.Half, inside.Spring), O(outside.Half, outside.Spring), O(outside.Half, outside.Foot), new Vector3(-1f, 0f, 0f));
			if (outside.Foot > y0 + 1e-3f) Face(b, I(-inside.Half, inside.Foot), I(inside.Half, inside.Foot), O(outside.Half, outside.Foot), O(-outside.Half, outside.Foot), new Vector3(0f, 1f, 0f));
			for (int i = 0; i < steps; i++) Face(b, rims[0][i], rims[0][i + 1], rims[1][i + 1], rims[1][i], new Vector3(-(rims[1][i].x + rims[1][i + 1].x), -1f, 0f));
		}

		/// <summary>Stones that stand out of a wall's face a little, for the light to catch.</summary>
		internal static void Proud(PieceBuilder b, int count, float x0, float x1, float y0, float y1, float z, Hole? clear = null)
		{
			if (!b.Fine) return;
			b.Use(Surface.Stone);
			for (int i = 0; i < count; i++)
			{
				float sx = b.Random.Between(0.13f, 0.24f), sy = b.Random.Between(0.08f, 0.12f), x = b.Random.Between(x0 + 0.26f, x1 - 0.26f), y = b.Random.Between(y0 + 0.15f, y1 - 0.15f);
				if (clear != null && Math.Abs(x) < clear.Value.Half + 0.55f && y > clear.Value.Foot - 0.4f && y < clear.Value.Spring + clear.Value.Rise + 0.5f) continue;
				b.Box(x - sx, y - sy, z - 0.05f, x + sx, y + sy, z + b.Random.Between(0.02f, 0.045f), 0.03f, -1, Faces.Back, true);
			}
		}

		private static void KeepWall(PieceBuilder b, int proud)
		{
			b.Use(Surface.Stone);
			b.Box(-1f, 0f, KeepIn, 1f, High, KeepOut, 0f, -1, Faces.Sides | Faces.Ends);
			b.SolidBetween(-1f, 0f, KeepIn, 1f, High, KeepOut);
			Proud(b, proud, -1f, 1f, 0f, High, KeepOut);
		}

		private static void KeepSlit(PieceBuilder b, bool crossed)
		{
			b.Use(Surface.Stone);
			var hole = new Hole(0.075f, 0.95f, 2.25f, 0f);
			Pierced(b, -1f, 1f, 0f, High, KeepIn, KeepOut, hole, new Hole(0.48f, 0.75f, 2.35f, 0f));
			b.SolidBetween(-1f, 0f, KeepIn, 1f, High, KeepOut);
			b.Opening(-0.48f, 0.75f, 0.48f, 2.35f);
			Proud(b, 4, -1f, 1f, 0f, High, KeepOut, hole);
			if (b.Level > 1) return;
			b.Use(Surface.StoneTrim);
			const float z0 = KeepOut - 0.06f, z1 = KeepOut + 0.05f;
			b.Box(-0.34f, 0.76f, z0, 0.34f, 0.93f, z1 + 0.03f, 0.02f, 0, Faces.Back, true);
			b.Box(-0.34f, 2.27f, z0, 0.34f, 2.48f, z1, 0.02f, 0, Faces.Back, true);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < 3; i++)
				{
					float y0 = 0.93f + i * 0.447f, w = i == 1 ? 0.17f : 0.26f;
					b.Box(k > 0 ? 0.078f : -0.078f - w, y0 + 0.005f, z0, k > 0 ? 0.078f + w : -0.078f, y0 + 0.44f, z1, 0.018f, 0, Faces.Back, true);
				}
			}
			if (!crossed) return;
			b.Use(Swatch.Soot);
			b.Box(-0.26f, 1.58f, z1 - 0.01f, 0.26f, 1.68f, z1 + 0.004f, 0f, -1, Faces.Back);
		}

		private static void KeepWindow(PieceBuilder b)
		{
			var hole = new Hole(0.52f, 1.0f, 1.95f, 0.52f);
			b.Use(Surface.Stone);
			Pierced(b, -1f, 1f, 0f, High, KeepIn, KeepOut, hole, new Hole(0.78f, 0.5f, 1.95f, 0.70f));
			b.SolidBetween(-1f, 0f, KeepIn, 1f, High, KeepOut);
			b.Opening(-0.78f, 0.5f, 0.78f, 2.66f);
			Proud(b, 4, -1f, 1f, 0f, High, KeepOut, hole);
			const float pane = 0.52f;
			b.Use(Surface.Glass);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = pane + side * 0.004f;
				Face(b, new Vector3(-0.60f, 0.8f, z), new Vector3(-0.60f, 2.56f, z), new Vector3(0.60f, 2.56f, z), new Vector3(0.60f, 0.8f, z), new Vector3(0f, 0f, side));
			}
			b.Mark(MarkKind.Window, new Vector3(0f, 1.7f, pane));
			if (b.Level > 1) return;
			b.Use(Surface.StoneTrim);
			b.ArchStones(0.52f, 1.95f, 0.52f, 0.20f, KeepOut - 0.08f, KeepOut + 0.05f, 9);
			b.Box(-0.74f, 0.84f, KeepOut - 0.10f, 0.74f, 1.0f, KeepOut + 0.10f, 0.025f, 0, Faces.Back, true);
			// Two lights under one arch, a shaft between them.
			b.Round(new Vector3(0f, 1.0f, pane + 0.12f), new Vector3(0f, 1.86f, pane + 0.12f), 0.05f, 0.045f, 8, false, false);
			b.Box(-0.09f, 1.84f, pane + 0.02f, 0.09f, 1.96f, pane + 0.22f, 0.02f, 0, Faces.None, true);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Push(new Vector3(k * 0.26f, 0f, 0f));
				b.ArchStones(0.19f, 1.94f, 0.20f, 0.09f, pane + 0.03f, pane + 0.19f, 5, false, 0.01f);
				b.Pop();
			}
			// A seat in the thickness of the wall.
			if (b.Fine) b.Box(-0.74f, 0.38f, KeepIn - 0.03f, 0.74f, 0.52f, 0.44f, 0.02f, 0, Faces.None, true);
		}

		private static void KeepDoor(PieceBuilder b)
		{
			const float half = StructureMeasures.DoorWidth * 0.5f, high = StructureMeasures.DoorHeight;
			b.Use(Surface.Stone);
			Pierced(b, -1f, 1f, 0f, High, KeepIn, KeepOut, new Hole(half, 0f, high, 0f), new Hole(half + 0.26f, 0f, high + 0.1f, 0f));
			b.SolidBetween(-1f, 0f, KeepIn, -half, High, KeepOut);
			b.SolidBetween(half, 0f, KeepIn, 1f, High, KeepOut);
			b.SolidBetween(-half, high, KeepIn, half, High, KeepOut);
			b.Opening(-half - 0.26f, 0f, half + 0.26f, high + 0.1f);
			b.Use(Surface.StoneTrim);
			int rows = b.Fine ? 6 : b.Middling ? 3 : 0;
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float w = i % 2 == 0 ? 0.32f : 0.2f;
					b.Box(k > 0 ? half - 0.02f : -half - w, high * i / rows + 0.006f, KeepOut - 0.34f, k > 0 ? half + w : -half + 0.02f, high * (i + 1) / rows - 0.006f, KeepOut + 0.04f, 0.025f, 0, Faces.Back, true);
				}
			}
			// The lintel, and an arch above that takes the weight off it.
			b.Box(-half - 0.3f, high, KeepOut - 0.34f, half + 0.3f, high + 0.26f, KeepOut + 0.06f, 0.03f, 0, Faces.Back, true);
			if (b.Middling) b.ArchStones(half + 0.14f, high + 0.24f, 0.24f, 0.16f, KeepOut - 0.06f, KeepOut + 0.05f, 9);
			b.Box(-half - 0.2f, -0.02f, KeepIn, half + 0.2f, 0.012f, KeepOut + 0.02f, 0f, 0, Faces.Bottom);
		}

		private static void KeepGate(PieceBuilder b)
		{
			const float half = 1.4f, spring = 1.7f, rise = 1.2f;
			var hole = new Hole(half, 0f, spring, rise);
			b.Use(Surface.Stone);
			Pierced(b, -2f, 2f, 0f, High, KeepIn, KeepOut, hole, hole, false, 14);
			b.SolidBetween(-2f, 0f, KeepIn, -half, High, KeepOut);
			b.SolidBetween(half, 0f, KeepIn, 2f, High, KeepOut);
			b.SolidBetween(-half, 2.62f, KeepIn, half, High, KeepOut);
			b.Opening(-half, 0f, half, spring + rise);
			b.Use(Surface.StoneTrim);
			if (b.Level > 1) return;
			b.ArchStones(half, spring, rise, 0.30f, KeepOut - 0.24f, KeepOut + 0.05f, 13);
			int rows = b.Fine ? 4 : 2;
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float w = i % 2 == 0 ? 0.42f : 0.28f;
					b.Box(k > 0 ? half - 0.03f : -half - w, spring * i / rows + 0.006f, KeepOut - 0.36f, k > 0 ? half + w : -half + 0.03f, spring * (i + 1) / rows - 0.006f, KeepOut + 0.05f, 0.025f, 0, Faces.Back, true);
				}
				b.Box(k > 0 ? half - 0.08f : -half - 0.42f, spring - 0.1f, KeepOut - 0.38f, k > 0 ? half + 0.42f : -half + 0.08f, spring + 0.06f, KeepOut + 0.08f, 0.02f, 0, Faces.Back, true);
			}
		}

		/// <summary>A ledge with a slope on it, so no water stands there.</summary>
		private static void Weathered(PieceBuilder b, float x0, float x1, float z0, float z1, float y0, float y1)
		{
			float y = y0 + (y1 - y0) * 0.62f;
			// The rounding of the edges would leave a gap to the next one.
			x0 -= 0.012f;
			x1 += 0.012f;
			b.Hexa(new[]
			{
				new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0),
				new Vector3(x0, y0 + 0.02f, z1), new Vector3(x1, y0 + 0.02f, z1), new Vector3(x0, y, z1), new Vector3(x1, y, z1),
			}, 0.012f, 0, Faces.Back | Faces.Sides);
		}

		/// <summary>Three stones, each reaching out over the one below; their back on z = 0, their top at a height.</summary>
		private static void Corbel(PieceBuilder b, float x, float top, float reach, float width)
		{
			b.Use(Surface.StoneTrim);
			int stones = b.Fine ? 3 : 1;
			for (int i = 0; i < stones; i++)
			{
				float y1 = top - i * 0.24f, y0 = i == stones - 1 ? top - 0.78f : y1 - 0.235f, z = reach * (1f - i / 3f), under = i == stones - 1 ? 0.06f : z - reach * 0.22f, half = width * 0.5f - i * 0.012f;
				b.Hexa(new[]
				{
					new Vector3(x - half, y0, -0.05f), new Vector3(x + half, y0, -0.05f), new Vector3(x - half, y1, -0.05f), new Vector3(x + half, y1, -0.05f),
					new Vector3(x - half, y0, under), new Vector3(x + half, y0, under), new Vector3(x - half, y1, z), new Vector3(x + half, y1, z),
				}, 0.02f, 0, Faces.Back);
			}
		}

		private static void KeepTop(PieceBuilder b, float reach, bool corbels)
		{
			b.Use(Surface.Flagstone);
			b.Quad(new Vector3(-1f, 0f, KeepIn), new Vector3(-1f, 0f, reach), new Vector3(1f, 0f, reach), new Vector3(1f, 0f, KeepIn));
			b.Use(Surface.StoneTrim);
			b.Box(-1f, -0.2f, KeepIn, 1f, 0f, reach + 0.03f, 0f, 0, Faces.Top | Faces.Sides, true);
			b.SolidBetween(-1f, -0.2f, KeepIn, 1f, 0f, reach);
			if (!corbels || b.Level > 1) return;
			b.Push(new Vector3(0f, 0f, KeepOut));
			for (int i = 0; i < 3; i++) Corbel(b, -0.667f + i * 0.667f, -0.2f, 0.5f, 0.24f);
			b.Pop();
		}

		private static void KeepTopCorner(PieceBuilder b, float reach)
		{
			b.Use(Surface.Flagstone);
			b.Quad(new Vector3(-0.02f, 0f, -0.02f), new Vector3(-0.02f, 0f, reach), new Vector3(reach, 0f, reach), new Vector3(reach, 0f, -0.02f));
			b.Use(Surface.StoneTrim);
			b.Box(-0.02f, -0.2f, -0.02f, reach + 0.03f, 0f, reach + 0.03f, 0f, 0, Faces.Top | Faces.Left | Faces.Back, true);
			b.SolidBetween(0f, -0.2f, 0f, reach, 0f, reach);
		}

		private static void FloorPatch(PieceBuilder b, Surface top)
		{
			b.Use(top);
			b.Box(-0.5f, -0.2f, -0.5f, 0.5f, 0f, 0.5f, 0f, top == Surface.Planks ? 0 : -1);
			b.SolidBetween(-0.5f, -0.2f, -0.5f, 0.5f, 0f, 0.5f);
		}

		/// <summary>One side of a spire: courses that each lie over the one below, and the timber under them. The eaves kick out a little.</summary>
		private static void SpireSide(PieceBuilder b, int sides, Surface cover)
		{
			const float outer = 3f, high = 4f;
			float slope = (float)Math.Tan(Math.PI / sides);
			bool thatch = cover == Surface.Thatch;
			int courses = b.Fine ? thatch ? 6 : 14 : b.Middling ? 5 : 1;
			float lip = b.Level > 1 ? 0f : thatch ? 0.11f : 0.045f;
			// Out from the middle at a height, t from the eaves to the tip: a broad foot under a steep spire.
			float Out(float t) => outer * ((1f - t) * 0.86f + 0.14f * (1f - t) * (1f - t) * (1f - t));
			b.Use(cover);
			for (int i = 0; i < courses; i++)
			{
				float t0 = i / (float)courses, t1 = (i + 1f) / courses, r0 = Out(t0) + lip * (1f - t0), r1 = Math.Max(0.01f, Out(t1)), y0 = high * t0 - (i > 0 ? 0.03f : 0f), y1 = high * t1;
				Face(b, new Vector3(r0 * slope, y0, r0), new Vector3(r1 * slope, y1, r1), new Vector3(-r1 * slope, y1, r1), new Vector3(-r0 * slope, y0, r0), new Vector3(0f, 1f, 1f));
				if (b.Level > 1) continue;
				float under = Out(t0);
				Face(b, new Vector3(-r0 * slope, y0, r0), new Vector3(r0 * slope, y0, r0), new Vector3(under * slope, y0 + 0.01f, under), new Vector3(-under * slope, y0 + 0.01f, under), new Vector3(0f, -1f, 0f));
			}
			b.Use(Surface.Planks);
			const float inside = outer - 0.02f;
			float rim = outer + lip;
			Face(b, new Vector3(-inside * slope, -0.16f, inside), new Vector3(inside * slope, -0.16f, inside), new Vector3(0.01f, high - 0.3f, 0.02f), new Vector3(-0.01f, high - 0.3f, 0.02f), new Vector3(0f, -1f, -0.5f));
			Face(b, new Vector3(rim * slope, -0.16f, rim), new Vector3(rim * slope, 0.01f, rim), new Vector3(-rim * slope, 0.01f, rim), new Vector3(-rim * slope, -0.16f, rim), new Vector3(0f, 0f, 1f), 0);
			Face(b, new Vector3(-inside * slope, -0.16f, inside), new Vector3(inside * slope, -0.16f, inside), new Vector3(rim * slope, -0.16f, rim), new Vector3(-rim * slope, -0.16f, rim), new Vector3(0f, -1f, 0f), 0);
			if (!b.Middling) return;
			// A roll of lead or straw along the edge between two sides.
			var ridge = new List<Vector3>();
			var sizes = new List<float>();
			int steps = b.Fine ? 5 : 2;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps * 0.97f, r = Out(t) + lip * 0.6f;
				ridge.Add(new Vector3(r * slope, high * t + 0.02f, r));
				sizes.Add(1f - 0.5f * t);
			}
			b.Use(thatch ? Surface.Thatch : Surface.Metal);
			b.Tube(ridge, thatch ? 0.12f : 0.06f, 6, sizes);
		}
	}
}
