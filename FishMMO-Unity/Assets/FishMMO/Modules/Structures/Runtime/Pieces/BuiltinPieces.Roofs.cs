using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	public static partial class BuiltinPieces
	{
		private const float Thick = StructureMeasures.RoofThickness;
		private const int CoursesPerMetre = 4;
		private const float Lip = 0.055f;

		/// <summary>Ice stands for snow so deep that nothing else of the roof shows; it lies as thick and soft as thatch.</summary>
		private static readonly Facing[] RoofCovers = { Facing.Shingle, Facing.Thatch, Facing.Ice };

		private static Surface CoverSurface(Facing cover) => cover == Facing.Thatch ? Surface.Thatch : cover == Facing.Ice ? Surface.Snow : Surface.Shingle;

		private enum TileKind { Slope, Hip, Valley }

		private static void Roofs(List<BuiltinPiece> list)
		{
			foreach (Facing facing in RoofCovers)
			{
				Facing f = facing;
				string n = f == Facing.Ice ? "Snow" : facing.ToString();
				int looks = f == Facing.Shingle ? 3 : 2;
				for (int i = 0; i < looks; i++)
				{
					int look = i;
					Add(list, PieceRole.RoofSlope, f, $"Roof {n} {i + 1}", 1f, b => Tile(b, f, TileKind.Slope, 1f, 1f, false, 0, look + 1));
				}
				Add(list, PieceRole.RoofEave, f, $"Roof {n} Eave", 1f, b => Tile(b, f, TileKind.Slope, 1f, 0.5f, true, 0, 1));
				Add(list, PieceRole.RoofVergeLeft, f, $"Roof {n} Edge Left", 1f, b => Tile(b, f, TileKind.Slope, 0.5f, 1f, false, -1, 0));
				Add(list, PieceRole.RoofVergeRight, f, $"Roof {n} Edge Right", 1f, b => Tile(b, f, TileKind.Slope, 0.5f, 1f, false, 1, 0));
				Add(list, PieceRole.RoofVergeEaveLeft, f, $"Roof {n} Eave Corner Left", 1f, b => Tile(b, f, TileKind.Slope, 0.5f, 0.5f, true, -1, 0));
				Add(list, PieceRole.RoofVergeEaveRight, f, $"Roof {n} Eave Corner Right", 1f, b => Tile(b, f, TileKind.Slope, 0.5f, 0.5f, true, 1, 0));
				Add(list, PieceRole.RoofHip, f, $"Roof {n} Hip", 1f, b => Tile(b, f, TileKind.Hip, 1f, 1f, false, 0, 0));
				Add(list, PieceRole.RoofHipEave, f, $"Roof {n} Hip Eave", 1f, b => Tile(b, f, TileKind.Hip, 0.5f, 0.5f, true, 0, 0));
				Add(list, PieceRole.RoofValley, f, $"Roof {n} Valley", 1f, b => Tile(b, f, TileKind.Valley, 1f, 1f, false, 0, 0));
				Add(list, PieceRole.RoofValleyEave, f, $"Roof {n} Valley Eave", 1f, b => Tile(b, f, TileKind.Valley, 0.5f, 0.5f, true, 0, 0));
				Add(list, PieceRole.RoofRidge, f, $"Roof {n} Ridge", 1f, b => RidgeCap(b, f));
				Add(list, PieceRole.Dormer, f, $"Dormer {n}", 1f, b => DormerPiece(b, f));
			}
			Add(list, PieceRole.RoofFinial, Facing.Any, "Roof Finial", 1f, b =>
			{
				b.Use(Swatch.Iron);
				b.Round(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.22f, 0f), 0.16f, 0.07f, 8, false, false);
				b.Round(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.95f, 0f), 0.045f, 0.015f, 6);
				b.Use(Swatch.Brass);
				b.Round(new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0.46f, 0f), 0.05f, 0.12f, 8, false, false);
				b.Round(new Vector3(0f, 0.46f, 0f), new Vector3(0f, 0.56f, 0f), 0.12f, 0.04f, 8, false, false);
			});

			foreach (Facing facing in WallFacings)
			{
				Facing f = facing;
				string n = facing.ToString();
				Add(list, PieceRole.GableFill, f, $"Gable {n}", 1f, b => GablePart(b, f, 0));
				Add(list, PieceRole.GableSlopeLeft, f, $"Gable {n} Slope Left", 1f, b => GablePart(b, f, -1));
				Add(list, PieceRole.GableSlopeRight, f, $"Gable {n} Slope Right", 1f, b => GablePart(b, f, 1));
				Hole hole = Hole.Centred(0.86f, 0.55f, 1.75f);
				Add(list, PieceRole.GableWindow, f, $"Gable {n} Window", 1f, b =>
				{
					Facing made = f == Facing.Log ? Facing.Board : f;
					b.Use(OuterSurface(made));
					Skin(b, OuterDepth(made), 0f, -1f, 1f, 0f, 2f, hole);
					b.Use(Surface.Planks);
					Skin(b, -Half, 0f, -1f, 1f, 0f, 2f, hole);
					Glazing(b, hole, 2, 2);
					if (b.Level > 1) return;
					if (made == Facing.Board) { Boards(b, hole, 1f, -0.05f, 2.05f); return; }
					b.Use(made == Facing.Timber ? Surface.Timber : Surface.StoneTrim);
					float back = made == Facing.Timber ? 0.02f : Half - 0.03f, front = made == Facing.Timber ? 0.16f : Half + 0.045f;
					b.Box(hole.Left - 0.15f, 0f, back, hole.Left, 2f, front, 0.02f, 1, Faces.Back | Faces.Ends, true);
					b.Box(hole.Right, 0f, back, hole.Right + 0.15f, 2f, front, 0.02f, 1, Faces.Back | Faces.Ends, true);
					b.Box(hole.Left, hole.Top, back, hole.Right, hole.Top + 0.15f, front, 0.02f, 0, Faces.Back, true);
					b.Box(hole.Left - 0.05f, hole.Bottom - 0.13f, back, hole.Right + 0.05f, hole.Bottom, front + 0.05f, 0.02f, 0, Faces.Back, true);
				});
			}

			Add(list, PieceRole.Truss, Facing.Any, "Tie Beam", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-1f, -0.28f, -0.11f, 1f, -0.02f, 0.11f, 0.025f, 0, Faces.Sides, true);
			});
		}

		/// <summary>
		/// One tile of a roof: courses of shingles or a bed of thatch on boards and a rafter, low edge towards +z (and +x for
		/// a hip or valley, whose low corner is there). It rises 1 for each metre in; the roof's pitch stretches it.
		/// </summary>
		private static void Tile(PieceBuilder b, Facing cover, TileKind kind, float width, float run, bool eave, int verge, int look)
		{
			bool thatch = cover != Facing.Shingle;
			Surface top = CoverSurface(cover);
			float hw = width * 0.5f, hr = run * 0.5f;
			int courses = b.Middling && !thatch ? (int)Math.Round(run * CoursesPerMetre) : 1;
			float lip = thatch ? 0f : Lip;

			// Slopes down +z cover x from Left(r) to Right(r) at a run r in from the low edge.
			void Face(bool turned)
			{
				float Left(float r) => kind == TileKind.Valley ? hw - r : -hw;
				float Right(float r) => kind == TileKind.Hip ? hw - r : hw;
				Vector3 P(float x, float y, float r)
				{
					float z = hr - r;
					// The other half of a hip or valley is this one mirrored across the diagonal.
					return turned ? new Vector3(z, y, x) : new Vector3(x, y, z);
				}
				void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
				{
					if (turned) b.Quad(p3, p2, p1, p0, u3, u2, u1, u0);
					else b.Quad(p0, p1, p2, p3, u0, u1, u2, u3);
				}
				b.Use(top);
				float across = b.Random.Range(8) * 0.25f;
				for (int i = 0; i < courses; i++)
				{
					float r0 = run * i / courses, r1 = run * (i + 1) / courses;
					float y0 = r0 + lip, y1 = r1 + (lip > 0f ? 0.006f : 0f);
					Vector2 Uv(float x, float r) => new Vector2((turned ? -x : x) + across, r + (eave ? 0.5f : 0f));
					Quad(P(Right(r0), y0, r0), P(Right(r1), y1, r1), P(Left(r1), y1, r1), P(Left(r0), y0, r0),
						Uv(Right(r0), r0), Uv(Right(r1), r1), Uv(Left(r1), r1), Uv(Left(r0), r0));
					if (lip > 0f)
					{
						Quad(P(Right(r0), r0 - 0.01f, r0), P(Right(r0), y0, r0), P(Left(r0), y0, r0), P(Left(r0), r0 - 0.01f, r0),
							Uv(Right(r0), r0 - 0.05f), Uv(Right(r0), r0 + 0.01f), Uv(Left(r0), r0 + 0.01f), Uv(Left(r0), r0 - 0.05f));
					}
				}
				b.Use(Surface.Planks);
				Quad(P(Left(0f), -Thick, 0f), P(Left(run), run - Thick, run), P(Right(run), run - Thick, run), P(Right(0f), -Thick, 0f),
					new Vector2(Left(0f), 0f), new Vector2(Left(run), run * 1.4f), new Vector2(Right(run), run * 1.4f), new Vector2(Right(0f), 0f));
				if (!eave) return;
				// The board or the thick thatch along the low edge.
				float l = Left(0f), rr = Right(0f);
				float low = thatch ? -Thick - 0.14f : -Thick - 0.05f;
				b.Use(thatch ? top : Surface.Timber);
				Vector3 A(float x, float y, float r) => P(x, y, r);
				Quad(A(rr, low, 0f), A(rr, lip > 0f ? 0f : 0f, 0f), A(l, 0f, 0f), A(l, low, 0f),
					new Vector2(rr, 0f), new Vector2(rr, 0.27f), new Vector2(l, 0.27f), new Vector2(l, 0f));
				float inner = thatch ? 0.22f : 0.06f;
				Quad(A(l, low, 0f), A(l, low, inner), A(rr, low, inner), A(rr, low, 0f), new Vector2(l, 0f), new Vector2(l, inner), new Vector2(rr, inner), new Vector2(rr, 0f));
				Quad(A(l, low, inner), A(l, inner - Thick, inner), A(rr, inner - Thick, inner), A(rr, low, inner), new Vector2(l, 0f), new Vector2(l, 0.2f), new Vector2(rr, 0.2f), new Vector2(rr, 0f));
			}

			Face(false);
			if (kind != TileKind.Slope) Face(true);
			if (kind == TileKind.Hip && b.Middling)
			{
				// A roll of ridge tiles down the corner.
				b.Use(top);
				float r = thatch ? 0.16f : 0.1f;
				var from = new Vector3(hw, 0.02f, hr);
				var to = new Vector3(-hw, run + 0.02f, -hr);
				int rolls = b.Fine && !thatch ? (run > 0.9f ? 3 : 2) : 1;
				for (int i = 0; i < rolls; i++)
				{
					b.Round(from + (to - from) * (i / (float)rolls), from + (to - from) * ((i + 1f) / rolls), r * (thatch ? 1f : 1.15f), r * 0.9f, 8, true, false);
				}
			}
			if (verge != 0) Verge(b, cover, verge * hw, hr, run, eave, verge);
			if (b.Fine && look > 0 && !thatch) LooseShingles(b, width, hr, run, look);
			if (b.Fine && eave && cover == Facing.Ice && kind == TileKind.Slope)
			{
				b.Use(Surface.ClearIce);
				int drops = (int)Math.Round(width * 4f);
				for (int i = 0; i < drops; i++)
				{
					float x = -hw + (i + b.Random.Between(0.2f, 0.8f)) * width / drops;
					var root = new Vector3(x, -Thick - 0.1f, hr - b.Random.Between(0.04f, 0.14f));
					b.Round(root + new Vector3(0f, -b.Random.Between(0.1f, 0.34f), 0f), root, 0.004f, b.Random.Between(0.018f, 0.032f), 5, false, false);
				}
			}
			if (b.Middling && kind == TileKind.Slope && run > 0.9f && width > 0.9f)
			{
				b.Use(Surface.Timber);
				b.Beam(new Vector3(0f, -Thick - 0.06f, hr), new Vector3(0f, run - Thick - 0.06f, -hr), 0.12f, 0.13f, new Vector3(0f, 1f, 0f), 0.012f, Faces.Front | Faces.Back | Faces.Top);
			}
		}

		/// <summary>The board, or the thick rounded end of the thatch, up a gable's edge.</summary>
		private static void Verge(PieceBuilder b, Facing cover, float x, float hr, float run, bool eave, int side)
		{
			var from = new Vector3(x - side * 0.04f, 0f, hr);
			var to = new Vector3(x - side * 0.04f, run, -hr);
			if (cover != Facing.Shingle)
			{
				b.Use(CoverSurface(cover));
				Vector3 drop = new Vector3(0f, -Thick * 0.5f - 0.06f, 0f);
				b.Beam(from + drop, to + drop, 0.16f, Thick + 0.1f, new Vector3(0f, 1f, 0f), 0.05f, eave ? Faces.None : Faces.Front | Faces.Back);
				return;
			}
			b.Use(Surface.Timber);
			Vector3 down = new Vector3(0f, -Thick * 0.5f + 0.03f, 0f);
			b.Beam(from + down, to + down, 0.08f, Thick + 0.06f, new Vector3(0f, 1f, 0f), 0.018f, eave ? Faces.Front : Faces.Front | Faces.Back);
			// Shingles turn over the board's top edge.
			if (!b.Middling) return;
			b.Use(Surface.Shingle);
			Vector3 up = new Vector3(0f, Lip + 0.02f, 0f);
			b.Beam(from + up, to + up, 0.13f, 0.05f, new Vector3(0f, 1f, 0f), 0.012f, Faces.Front | Faces.Back);
		}

		/// <summary>A few shingles that have lifted, so a roof is never a perfect grid.</summary>
		private static void LooseShingles(PieceBuilder b, float width, float hr, float run, int look)
		{
			b.Use(Surface.Shingle);
			StructureRandom random = b.Random;
			int courses = (int)Math.Round(run * CoursesPerMetre);
			for (int i = 0; i < 1 + look; i++)
			{
				int course = random.Range(courses);
				float w = random.Between(0.1f, 0.15f);
				float x = random.Between(-width * 0.5f + w, width * 0.5f - w);
				float r0 = (course - 0.12f) / CoursesPerMetre, r1 = (course + 0.7f) / CoursesPerMetre;
				if (r0 < 0f) r0 = 0f;
				var from = new Vector3(x, r0 + Lip + 0.03f, hr - r0);
				var to = new Vector3(x, r1 + 0.045f, hr - r1);
				b.Beam(from, to, w * 2f, 0.035f, new Vector3(0f, 1f, 0f), 0.01f, Faces.Back | Faces.Bottom);
			}
		}

		/// <summary>Half a metre of ridge along x, sitting on the point where the slopes meet.</summary>
		private static void RidgeCap(PieceBuilder b, Facing cover)
		{
			if (cover == Facing.Ice)
			{
				// One soft roll: nothing under the snow shows where one length ends.
				b.Use(Surface.Snow);
				b.Round(new Vector3(-0.25f, -0.09f, 0f), new Vector3(0.25f, -0.09f, 0f), 0.2f, 0.2f, b.Sides(12), true, true);
				return;
			}
			if (cover != Facing.Shingle)
			{
				b.Use(CoverSurface(cover));
				float reach = 0.42f;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(0f, -reach * 0.5f + 0.05f, k * reach * 0.5f) + new Vector3(-0.25f, 0f, 0f), new Vector3(0.25f, -reach * 0.5f + 0.05f, k * reach * 0.5f), reach * 1.45f, 0.12f, new Vector3(0f, 1f, k), 0.03f, Faces.Front | Faces.Back);
				}
				b.Round(new Vector3(-0.25f, 0.06f, 0f), new Vector3(0.25f, 0.06f, 0f), 0.11f, 0.11f, 8, true, true);
				return;
			}
			b.Use(Surface.Shingle);
			if (!b.Middling)
			{
				b.Box(-0.25f, -0.1f, -0.1f, 0.25f, 0.1f, 0.1f, 0f, 0, Faces.Bottom);
				return;
			}
			b.Round(new Vector3(-0.25f, 0.015f, 0f), new Vector3(0.25f, 0.015f, 0f), 0.13f, 0.108f, 10, true, true);
		}

		/// <summary>A metre-wide column of the wall under a gable: a whole square, or the triangle that rises to one side.</summary>
		private static void GablePart(PieceBuilder b, Facing facing, int rises)
		{
			Facing made = facing == Facing.Log ? Facing.Board : facing;
			float z = OuterDepth(made);
			float reach = 0.05f;
			for (int k = 0; k < 2; k++)
			{
				float at = k == 0 ? z : -Half;
				b.Use(k == 0 ? OuterSurface(made) : Surface.Planks);
				if (rises == 0)
				{
					Skin(b, at, 0f, -0.5f, 0.5f, 0f, 1f, null);
					continue;
				}
				float left = rises < 0 ? 1f : 0f, right = rises < 0 ? 0f : 1f;
				var a = new Vector3(-0.5f, 0f, at);
				var c = new Vector3(-0.5f, left + reach, at);
				var d = new Vector3(0.5f, right + reach, at);
				var e = new Vector3(0.5f, 0f, at);
				if (k == 0) b.Quad(e, d, c, a);
				else b.Quad(a, c, d, e);
			}
			if (b.Level > 1) return;
			if (made == Facing.Timber || made == Facing.Board)
			{
				b.Use(Surface.Timber);
				float back = made == Facing.Timber ? 0.02f : 0.08f, front = made == Facing.Timber ? 0.155f : 0.135f, w = made == Facing.Timber ? 0.075f : 0.035f;
				if (rises == 0)
				{
					// Half a post at each side: two columns make a whole one.
					b.Box(-0.5f, 0f, back, -0.5f + w, 1f, front, 0f, 1, Faces.Back | Faces.Ends | Faces.Left);
					b.Box(0.5f - w, 0f, back, 0.5f, 1f, front, 0f, 1, Faces.Back | Faces.Ends | Faces.Right);
					if (made == Facing.Board) b.Box(-w, 0f, back, w, 1f, front, 0f, 1, Faces.Back | Faces.Ends);
				}
				else
				{
					float tall = rises < 0 ? -0.5f : 0.5f;
					b.Box(Math.Min(tall, tall + rises * -w), 0f, back, Math.Max(tall, tall + rises * -w), 1f, front, 0f, 1, Faces.Back | Faces.Ends);
					if (made == Facing.Board) b.Box(-w, 0f, back, w, 0.5f, front, 0f, 1, Faces.Back | Faces.Ends);
					if (made == Facing.Timber)
					{
						b.Beam(new Vector3(rises * -0.5f, -0.06f, 0.09f), new Vector3(rises * 0.5f, 0.94f, 0.09f), 0.15f, 0.15f, new Vector3(0f, 0f, 1f), 0f, Faces.Front | Faces.Back | Faces.Bottom);
					}
				}
			}
		}

		/// <summary>
		/// A window in the slope with a little roof of its own. Its front stands on the slope a metre in from the eaves; the
		/// slope climbs behind it, so its body is only as deep as it is high.
		/// </summary>
		private static void DormerPiece(PieceBuilder b, Facing cover)
		{
			const float w = 0.75f, wall = 1.15f, peak = 1.85f;
			Hole hole = Hole.Centred(0.8f, 0.25f, 1.05f);
			b.Use(Surface.Plaster);
			Skin(b, 0.02f, -0.06f, -w, w, -0.25f, wall, hole);
			b.Triangle(new Vector3(w, wall, 0.02f), new Vector3(0f, peak, 0.02f), new Vector3(-w, wall, 0.02f));
			// The cheeks run back until the slope covers them.
			for (int k = -1; k <= 1; k += 2)
			{
				var a = new Vector3(k * w, -0.3f, 0.02f);
				var c = new Vector3(k * w, wall, 0.02f);
				var d = new Vector3(k * w, wall, -wall - 0.2f);
				if (k > 0) b.Triangle(a, d, c);
				else b.Triangle(a, c, d);
			}
			b.Use(Surface.Glass);
			b.Quad(new Vector3(hole.Right, hole.Bottom, -0.04f), new Vector3(hole.Right, hole.Top, -0.04f), new Vector3(hole.Left, hole.Top, -0.04f), new Vector3(hole.Left, hole.Bottom, -0.04f));
			b.Use(Swatch.Soot);
			b.Quad(new Vector3(hole.Right, hole.Bottom, -0.05f), new Vector3(hole.Right, hole.Top, -0.05f), new Vector3(hole.Left, hole.Top, -0.05f), new Vector3(hole.Left, hole.Bottom, -0.05f));
			Surface top = CoverSurface(cover);
			for (int k = -1; k <= 1; k += 2)
			{
				// Each slope of the little roof, from past the cheek to the ridge.
				float eaveX = k * (w + 0.22f), eaveY = wall - 0.2f;
				b.Use(top);
				float t = cover != Facing.Shingle ? 0.16f : 0.09f;
				var hx = new Vector3(eaveX * 0.5f, (eaveY - peak - 0.05f) * 0.5f, 0f);
				float length = (float)Math.Sqrt(hx.x * hx.x + hx.y * hx.y);
				Vector3 up = new Vector3(-hx.y * k, hx.x * k, 0f) * (1f / length);
				float zFront = 0.3f, zBack = -peak - 0.35f;
				b.Block(new Vector3(eaveX * 0.5f, (eaveY + peak + 0.05f) * 0.5f, (zFront + zBack) * 0.5f) + up * (t * 0.5f), hx * k, up * (t * 0.5f), new Vector3(0f, 0f, (zFront - zBack) * 0.5f), 0.02f, 2, Faces.Back, true);
				if (b.Level > 1) continue;
				b.Use(Surface.Timber);
				b.Beam(new Vector3(eaveX, eaveY - 0.02f, zFront - 0.03f), new Vector3(0f, peak + 0.03f, zFront - 0.03f), 0.06f, 0.16f, new Vector3(0f, 1f, 0f), 0.012f);
				b.Box(k < 0 ? -w - 0.05f : w - 0.12f, -0.25f, -0.05f, k < 0 ? -w + 0.12f : w + 0.05f, wall, 0.08f, 0.015f, 1, Faces.Ends, true);
				b.Box(k < 0 ? hole.Left - 0.08f : hole.Right, hole.Bottom, -0.04f, k < 0 ? hole.Left : hole.Right + 0.08f, hole.Top, 0.07f, 0.01f, 1, Faces.Ends, true);
			}
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			b.Box(hole.Left - 0.08f, hole.Top, -0.04f, hole.Right + 0.08f, hole.Top + 0.12f, 0.08f, 0.01f, 0, Faces.Back, true);
			b.Box(hole.Left - 0.12f, hole.Bottom - 0.1f, -0.04f, hole.Right + 0.12f, hole.Bottom, 0.13f, 0.01f, 0, Faces.Back, true);
			b.Box(-0.02f, hole.Bottom, -0.05f, 0.02f, hole.Top, 0.01f, 0f, 1, Faces.Ends, true);
			b.Box(hole.Left, 0.63f, -0.05f, hole.Right, 0.67f, 0.01f, 0f, 0, Faces.Sides, true);
			b.Use(top);
			b.Round(new Vector3(0f, peak + 0.13f, 0.3f), new Vector3(0f, peak + 0.13f, -peak - 0.35f), 0.09f, 0.09f, 8);
		}
	}
}
