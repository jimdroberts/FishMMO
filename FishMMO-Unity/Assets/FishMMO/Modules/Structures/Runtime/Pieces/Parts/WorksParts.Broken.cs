using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What is left of mills, kilns, tents and stalls: bare frames, torn cloth on the ground, stumps of round walls. The
	/// breaker that cuts walls would close these hollow things with a lid.
	/// </summary>
	internal static class WorksRuins
	{
		/// <summary>Gives the parts in the list that have one their broken twin.</summary>
		internal static void Give(List<BuiltinPiece> list)
		{
			foreach (BuiltinPiece piece in list)
			{
				string name = piece.Name;
				switch ((int)piece.Role)
				{
					case (int)WorksPart.PostMillBody: piece.Ruin = MillBody; break;
					case (int)WorksPart.MillTower:
						bool boards = piece.Facing == Facing.Board;
						piece.Breaks = false;
						piece.Ruin = b => Ring(b, 3f, 2.62f, 1f, 4.6f, boards ? Surface.Board : Surface.Stone, boards ? Surface.Planks : Surface.Plaster, boards ? 8 : 12);
						break;
					case (int)WorksPart.LimeKiln: piece.Ruin = b => Ring(b, 2.3f, 1.1f, 0.9f, 2.6f, Surface.Stone, Surface.Brick, 12, 22f, 338f); break;
					case (int)WorksPart.BottleKiln: piece.Ruin = b => Ring(b, 2.41f, 2.05f, 0.7f, 3.1f, Surface.Brick, Surface.Brick, 14, 16f, 344f); break;
					case (int)WorksPart.GlassFurnace: piece.Ruin = b => Ring(b, 1.5f, 1.05f, 0.4f, 1.3f, Surface.Brick, Surface.Brick, 10); break;
					case (int)WorksPart.PumpTower: piece.Ruin = b => Legs(b, 1.1f, 2.6f); break;
					case (int)FarmPart.StaveSilo: piece.Ruin = Silo; break;
					case (int)MarketPart.StallFrame: piece.Ruin = Stall; break;
					case (int)CampPart.TentSmall:
						piece.Ruin = b => Slump(b, 0.95f, 1.3f, 0.34f, 1.1f, () => Cover(b, name.StartsWith("Skin") ? Surface.Hide : name.EndsWith("2") ? Surface.Cloth : Surface.Canvas));
						break;
					case (int)CampPart.TentRidge: piece.Ruin = b => Slump(b, 1.75f, 2.1f, 0.6f, 2.1f, () => Cover(b, name.EndsWith("1") ? Surface.Canvas : Surface.Cloth)); break;
					case (int)CampPart.TentBell: piece.Ruin = b => Slump(b, 2.4f, 2.5f, 0.75f, 3f, () => Cover(b, Surface.Canvas)); break;
					case (int)CampPart.Pavilion: piece.Ruin = b => Slump(b, 2.7f, 2.7f, 0.8f, 3.4f, () => Cover(b, Surface.Cloth)); break;
					case (int)CampPart.Yurt: piece.Ruin = b => Slump(b, 2.7f, 2.8f, 0.7f, 1.6f, () => b.Use(Swatch.Cream)); break;
					case (int)CampPart.BlackTent: piece.Ruin = b => Slump(b, 3f, 2f, 0.55f, 2.2f, () => b.Use(Swatch.Soot)); break;
					case (int)CampPart.Tipi: piece.Ruin = b => { Cone(b, 2.2f, 5f, 9); Rag(b, 1.5f, 1.1f, 0.25f, () => b.Use(Surface.Hide)); }; break;
					case (int)CampPart.WarTent: piece.Ruin = b => { Cone(b, 2.8f, 4.6f, 9); Rag(b, 2f, 1.6f, 0.3f, () => b.Use(Surface.Hide)); }; break;
					case (int)CampPart.PoleHut: piece.Ruin = b => { Cone(b, 1.9f, 3.1f, 12); Mound(b, 1.95f, 0.5f); }; break;
					case (int)CampPart.GoblinHut: piece.Ruin = b => { Mound(b, 1.75f, 1f); Cone(b, 1.3f, 2.4f, 5); }; break;
					// Stones, logs and iron stay where they were.
					case (int)CampPart.FireRing: case (int)CampPart.HearthRing: case (int)CampPart.SpitFire: case (int)CampPart.Tripod: case (int)WorksPart.FatPyre:
					case (int)FarmPart.Bales: case (int)FarmPart.WoodStack: case (int)FarmPart.LogStack: case (int)WorksPart.PlankStack:
						Action<PieceBuilder> build = piece.Build;
						piece.Ruin = b => { build(b); Cold(b.Model); };
						break;
					case (int)MarketPart.Cairn: piece.Ruin = Cairn; break;
					case (int)MarketPart.Milestone: Topple(piece, -62f, 0f); break;
					case (int)CampPart.Totem: Topple(piece, 80f, 0f); break;
					// Wood on one foot falls over; what has wheels lies on its side, its load long gone.
					case (int)FarmPart.Scarecrow: Topple(piece, 84f, 8f); break;
					case (int)FarmPart.Butt: Topple(piece, 0f, 88f, Bare(list, piece)); break;
					case (int)CampPart.KazanFire: Topple(piece, 100f, 14f); break;
					case (int)CampPart.Svetets: Topple(piece, 82f, 0f); break;
					case (int)CampPart.HideFrame: Topple(piece, 82f, 3f); break;
					case (int)CampPart.Cage: Topple(piece, 0f, 92f); break;
					case (int)MarketPart.Cart: Topple(piece, 0f, 82f, Bare(list, piece)); break;
					case (int)MarketPart.Wagon: Topple(piece, 0f, -84f); break;
					case (int)MarketPart.HandCart: Topple(piece, 0f, 80f); break;
					case (int)MarketPart.Sled: Topple(piece, 0f, 112f); break;
					case (int)MarketPart.Signpost: Topple(piece, -83f, 6f); break;
					case (int)MarketPart.NoticeBoard: Topple(piece, -78f, 4f); break;
					case (int)MarketPart.MarkerPole: Topple(piece, 86f, 5f); break;
					case (int)MarketPart.MarkerPost: Topple(piece, 74f, 0f); break;
					case (int)MarketPart.MarkerWand: Topple(piece, 80f, 10f); break;
					case (int)MarketPart.PishaStake: Topple(piece, 80f, 0f); break;
					case (int)MarketPart.PuppetBooth: Topple(piece, -80f, 3f); break;
					case (int)MarketPart.Trestle: Topple(piece, 96f, 4f); break;
					case (int)MarketPart.TradeShelf: Topple(piece, -86f, 0f); break;
				}
			}
		}

		/// <summary>Puts a fire out: its flames go, its embers turn to soot.</summary>
		private static void Cold(PieceModel model)
		{
			if (!model.Parts.TryGetValue(Surface.Props, out MeshPart part)) return;
			// A swatch is a square on the sheet, eight to a row and four rows from the top.
			int Of(int vertex) => (int)(part.Uvs[vertex].x * 8f) + 8 * (int)((1f - part.Uvs[vertex].y) * 4f);
			var kept = new List<int>(part.Triangles.Count);
			for (int t = 0; t < part.Triangles.Count; t += 3)
			{
				if (Of(part.Triangles[t]) == (int)Swatch.Flame) continue;
				for (int k = 0; k < 3; k++) kept.Add(part.Triangles[t + k]);
			}
			part.Triangles.Clear();
			part.Triangles.AddRange(kept);
			var step = new Vector2(((int)Swatch.Soot % 8 - (int)Swatch.Ember % 8) / 8f, -((int)Swatch.Soot / 8 - (int)Swatch.Ember / 8) / 4f);
			for (int i = 0; i < part.Uvs.Count; i++) if (Of(i) == (int)Swatch.Ember) part.Uvs[i] += step;
			if (kept.Count == 0) model.Parts.Remove(Surface.Props);
		}

		/// <summary>A cairn that slid apart: a low heap, stones rolled off to all sides.</summary>
		private static void Cairn(PieceBuilder b)
		{
			int stones = b.Fine ? 26 : b.Middling ? 12 : 6;
			for (int k = 0; k < stones; k++)
			{
				float t = k / (float)stones, r = 1.3f * (float)Math.Sqrt(t), size = b.Random.Between(0.16f, 0.34f) * (1.1f - 0.5f * t);
				b.Stone(On(k * 137.5f, r, Math.Max(-0.04f, 0.42f - 0.5f * r)), size);
			}
			b.Solid(V(0f, 0.25f, 0f), V(1.5f, 0.6f, 1.5f));
		}

		/// <summary>How the plain one of a part is made: without a load, without what it hung on.</summary>
		private static Action<PieceBuilder> Bare(List<BuiltinPiece> list, BuiltinPiece piece) => (list.Find(p => (int)p.Role == (int)piece.Role && p.Facing == Facing.Any) ?? piece).Build;

		/// <summary>Its ruin is the whole thing, fallen over and settled into the ground.</summary>
		internal static void Topple(BuiltinPiece piece, float tilt, float roll, Action<PieceBuilder> build = null)
		{
			Action<PieceBuilder> whole = build ?? piece.Build;
			piece.Ruin = b =>
			{
				b.Push(Vector3.zero, V(tilt, 0f, roll));
				whole(b);
				b.Pop();
				PieceModel model = b.Model;
				Cold(model);
				Vector3 low = V(1e9f, 1e9f, 1e9f), high = V(-1e9f, -1e9f, -1e9f);
				foreach (MeshPart part in model.Parts.Values) foreach (Vector3 p in part.Positions) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
				if (low.x > high.x) return;
				// It lies where it stood, a little sunk in.
				Vector3 move = V(-(low.x + high.x) * 0.5f, -low.y - 0.05f, -(low.z + high.z) * 0.5f);
				foreach (MeshPart part in model.Parts.Values) for (int i = 0; i < part.Positions.Count; i++) part.Positions[i] += move;
				model.Solids.Clear();
				model.Openings.Clear();
				model.Marks.Clear();
				Vector3 size = high - low;
				if (size.y > 0.4f) b.Solid(V(0f, size.y * 0.5f - 0.05f, 0f), V(size.x * 0.96f, size.y, size.z * 0.96f));
			};
		}

		private static void Cover(PieceBuilder b, Surface surface) => b.Use(surface);

		/// <summary>The box of a post mill with its boards gone: posts, braces, a few rafters, and planks where they still hold.</summary>
		private static void MillBody(PieceBuilder b)
		{
			const float x = 1.4f, z = 1.8f, eave = 3.9f;
			b.Use(Surface.Planks);
			b.Box(-x, -0.22f, -z - 0.75f, x, 0f, z, 0.02f, 2);
			b.SolidBetween(-x, -0.2f, -z - 0.75f, x, 0f, z);
			foreach (float px in new[] { -x + 0.07f, x - 0.07f })
			{
				foreach (float pz in new[] { -z + 0.07f, 0f, z - 0.07f }) b.Wood(px - 0.07f, 0f, pz - 0.07f, px + 0.07f, pz < -1f ? 2.4f : eave, pz + 0.07f, 1, Surface.Timber);
				b.Use(Surface.Timber);
				b.Beam(V(px, eave - 0.06f, -0.1f), V(px, eave - 0.06f, z), 0.12f, 0.12f, Up, 0.015f);
				b.Beam(V(px, 0.1f, -0.1f), V(px, 2.2f, -z + 0.1f), 0.1f, 0.1f, V(1f, 0f, 0f), 0.015f);
				if (b.Middling) b.Beam(V(px, 0.1f, 0.1f), V(px, 2.6f, z - 0.1f), 0.1f, 0.1f, V(1f, 0f, 0f), 0.015f);
				b.SolidBetween(px - 0.12f, 0f, -z, px + 0.12f, 2f, z);
			}
			b.Wood(-x, 2.7f, -0.12f, x, 2.95f, 0.12f, 0, Surface.Timber, 0.02f);
			b.Wood(-x, eave - 0.12f, z - 0.14f, x, eave, z, 0, Surface.Timber, 0.02f);
			// Rafters without a roof.
			b.Use(Surface.Timber);
			foreach (float rz in new[] { 0f, z - 0.1f })
			{
				b.Beam(V(-x, eave, rz), V(0f, eave + 1.4f, rz), 0.09f, 0.11f, V(0f, 0f, 1f), 0.01f);
				if (rz > 0f) b.Beam(V(x, eave, rz), V(0f, eave + 1.4f, rz), 0.09f, 0.11f, V(0f, 0f, 1f), 0.01f);
				else b.Beam(V(x, eave, rz), V(0.6f, eave + 0.8f, rz), 0.09f, 0.11f, V(0f, 0f, 1f), 0.01f);
			}
			b.Beam(V(0f, eave + 1.4f, -0.4f), V(0f, eave + 1.4f, z + 0.2f), 0.1f, 0.12f, Up, 0.01f);
			b.Round(V(0f, 2.86f, -0.6f), V(0f, 3.5f, z + 0.55f), 0.17f, 0.15f, 10);
			// Boards that still hold: low down most of them, higher up one here and there.
			int rows = b.Fine ? 12 : 5;
			float each = 3.6f / rows;
			for (int r = 0; r < rows; r++)
			{
				float y = -0.25f + r * each, left = 1f - r / (float)rows;
				if (b.Random.Chance(0.25f + 0.75f * left)) b.Wood(-x, y, z, b.Random.Chance(0.5f) ? x : b.Random.Between(-0.4f, x), y + each * 0.94f, z + 0.05f, 0, Surface.Board, 0f);
				for (int s = -1; s <= 1; s += 2) if (b.Random.Chance(0.15f + 0.8f * left)) b.Wood(s > 0 ? x : -x - 0.05f, y, b.Random.Chance(0.5f) ? -z : b.Random.Between(-z, 0.4f), s > 0 ? x + 0.05f : -x, y + each * 0.94f, z, 2, Surface.Board, 0f);
			}
			b.Use(Surface.Timber);
			b.Beam(V(0f, -0.35f, -z), V(0f, -2.5f, -z - 5.2f), 0.14f, 0.18f, Up, 0.02f);
			b.Solid(V(0f, -1.45f, -z - 2.6f), V(0.16f, 0.24f, 5.7f), -22.5f);
		}

		/// <summary>A round wall broken down to stumps, higher on one side.</summary>
		private static void Ring(PieceBuilder b, float outer, float inner, float low, float high, Surface outside, Surface inside, int parts, float from = 0f, float to = 360f)
		{
			float each = (to - from) / parts, tall = b.Random.Between(0f, 360f), last = 0f, first = 0f;
			for (int k = 0; k <= parts; k++)
			{
				bool closed = to - from > 359f, end = k == parts;
				if (end && !closed) { Side(b, outer, inner, to, 0f, last, outside); break; }
				float a = from + k * each, t = 0.5f + 0.5f * (float)Math.Cos((a - tall) * Math.PI / 180.0);
				float h = end ? first : Math.Max(low * 0.7f, low + (high - low) * t + b.Random.Between(-0.16f, 0.16f) * (high - low));
				if (k == 0) { first = h; if (!closed) Side(b, outer, inner, a, h, 0f, outside); }
				else Side(b, outer, inner, a, h, last, outside);
				last = h;
				if (end) break;
				b.RoundWall(outer, inner, a, a + each, -0.3f, h, outside, inside, null, false, 2);
				b.Use(outside);
				b.RingSlab(outer, inner, a, a + each, h - 0.05f, h, 2, 0f);
				if (b.Fine && b.Random.Chance(0.6f)) b.Stone(On(a + each * 0.5f, (outer + inner) * 0.5f, h), b.Random.Between(0.1f, 0.17f));
			}
		}

		/// <summary>The upright face where one height of a broken ring meets the next.</summary>
		private static void Side(PieceBuilder b, float outer, float inner, float angle, float after, float before, Surface surface)
		{
			b.Use(surface);
			float y0 = Math.Min(after, before), y1 = Math.Max(after, before);
			Vector3 a = On(angle, inner, y0), c = On(angle, outer, y0), d = On(angle, outer, y1), e = On(angle, inner, y1);
			if (after > before) b.Quad(c, a, e, d); else b.Quad(a, c, d, e);
		}

		/// <summary>Cloth that came down: it lies over what was under it, and a pole still leans out.</summary>
		private static void Slump(PieceBuilder b, float x, float z, float high, float pole, Action cover)
		{
			Rag(b, x, z, high, cover);
			float lean = b.Random.Between(-0.35f, 0.35f);
			b.Pole(V(x * 0.1f, -0.1f, -z * 0.35f), V(x * 0.1f + lean * pole, pole, -z * 0.35f - 0.2f * pole), 0.045f, 0.035f, 0.3f, Surface.Timber, 7);
			b.Pole(V(-x * 1.05f, 0.06f, z * 0.2f), V(x * 0.8f, 0.1f, z * 1.05f), 0.04f, 0.032f, 0.4f, Surface.Timber, 7);
			if (!b.Middling) return;
			for (int k = 0; k < 4; k++) b.Pole(On(k * 90f + 40f, x + 0.55f, 0.16f), On(k * 90f + 40f, x + 0.42f, -0.1f), 0.02f, 0.014f, 0f, Surface.Timber, 5);
		}

		private static void Rag(PieceBuilder b, float x, float z, float high, Action cover)
		{
			cover();
			int n = b.Fine ? 12 : b.Middling ? 7 : 4, seed = b.Random.Range(9999);
			var net = new Vector3[n + 1, n + 1];
			for (int i = 0; i <= n; i++) for (int k = 0; k <= n; k++)
			{
				float u = i / (n * 0.5f) - 1f, v = 1f - k / (n * 0.5f), edge = Math.Max(Math.Abs(u), Math.Abs(v));
				float bump = Noise(V(u * 2.2f + 5f, 0.5f, v * 2.2f + 5f), seed), ragged = 1f - 0.24f * edge * Noise(V(u * 3f, 4f, v * 3f), seed + 5);
				float y = edge > 0.99f ? 0.01f : 0.03f + high * (1f - edge * edge) * (0.25f + 1.1f * bump);
				net[i, k] = V(u * x * ragged, y, v * z * ragged);
			}
			b.Net(net, 70f);
		}

		/// <summary>The poles of a tent or hut without their cover, some of them snapped.</summary>
		private static void Cone(PieceBuilder b, float r, float high, int poles)
		{
			for (int k = 0; k < poles; k++)
			{
				float a = 360f * k / poles + 8f, part = k % 3 == 2 ? b.Random.Between(0.25f, 0.6f) : 1f;
				if (b.Random.Chance(0.15f)) continue;
				Vector3 foot = On(a, r, -0.05f), top = On(a + 180f, 0.25f, high);
				b.Pole(foot, foot + (top - foot) * part, 0.045f, 0.025f, 0.4f, Surface.Timber, 6);
			}
		}

		private static void Mound(PieceBuilder b, float r, float high)
		{
			b.Use(Surface.Earth);
			b.Turned(Vector3.zero, new[] { new Vector2(r + 0.15f, -0.1f), new Vector2(r, high * 0.5f), new Vector2(r - 0.25f, high), new Vector2(r - 0.5f, high * 0.55f), new Vector2(r - 0.62f, -0.02f) }, 14, 0.16f, 34f, 326f);
		}

		/// <summary>Four legs of a lattice tower that broke off.</summary>
		private static void Legs(PieceBuilder b, float half, float high)
		{
			for (int k = 0; k < 4; k++)
			{
				float sx = k % 2 == 0 ? -1f : 1f, sz = k < 2 ? -1f : 1f, h = high * (k == 1 ? 1f : b.Random.Between(0.35f, 0.8f));
				b.Pole(V(sx * half, -0.2f, sz * half), V(sx * half * 0.8f, h, sz * half * 0.8f), 0.09f, 0.07f, 0f, Surface.Timber, 7);
			}
			b.Pole(V(-half, 0.5f, -half), V(half, 0.5f, -half), 0.05f, 0.05f, 0f, Surface.Timber, 6);
			if (b.Middling) b.Pole(V(half, 0.1f, half * 1.3f), V(-half * 0.6f, 0.12f, half * 2f), 0.08f, 0.06f, 0f, Surface.Timber, 7);
		}

		private static void Silo(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.62f, -0.3f), new Vector2(1.62f, 0.4f), new Vector2(0f, 0.4f) }, 20);
			b.Solid(V(0f, 0.2f, 0f), V(3f, 0.4f, 1.3f));
			b.Solid(V(0f, 0.2f, 0f), V(1.3f, 0.4f, 3f));
			b.Solid(V(0f, 0.2f, 0f), V(2.3f, 0.4f, 2.3f));
			int staves = b.Fine ? 28 : b.Middling ? 12 : 8;
			float wide = (float)Math.PI * 1.5f / staves * 0.96f;
			for (int k = 0; k < staves; k++)
			{
				float a = 360f * k / staves, t = 0.5f + 0.5f * (float)Math.Cos(a * Math.PI / 180.0);
				if (b.Random.Chance(0.12f)) continue;
				b.Push(On(a, 1.5f, 0.38f), V(b.Random.Between(-3f, 5f), a, b.Random.Between(-1.5f, 1.5f)));
				b.Wood(-wide, 0f, -0.03f, wide, 0.5f + 2.6f * t * b.Random.Between(0.6f, 1f), 0.03f, 1, Surface.Board, 0f);
				b.Pop();
			}
			for (int k = 0; k < 8; k++) b.Solid(On(k * 45f, 1.5f, 0.9f), V(1.2f, 1.1f, 0.1f), 0f, k * 45f);
		}

		/// <summary>A stall after a winter nobody came: posts, the counter, one strip of the cloth.</summary>
		private static void Stall(PieceBuilder b)
		{
			float[] tall = { 2.2f, b.Random.Between(0.8f, 1.7f), 2.2f, b.Random.Between(1.2f, 2.2f) };
			int n = 0;
			foreach (float x in new[] { -1.45f, 1.45f })
			{
				b.Pole(V(x, -0.05f, 0.62f), V(x, tall[n], 0.62f), 0.045f, 0.038f, 0.2f, Surface.Timber, 7);
				b.Pole(V(x, -0.05f, -0.85f), V(x + 0.08f, tall[n + 1], -0.85f), 0.045f, 0.038f, 0.2f, Surface.Timber, 7);
				n += 2;
			}
			b.Pole(V(-1.55f, 2.2f, 0.62f), V(1.55f, 2.2f, 0.62f), 0.032f, 0.03f, 0.2f, Surface.Timber, 6);
			b.Pole(V(-1.2f, 0.95f, -0.75f), V(1.3f, 0.03f, -1.1f), 0.03f, 0.028f, 0.2f, Surface.Timber, 6);
			// Two boards of the counter have gone.
			for (int k = 0; k < 4; k++) if (k != 2) b.Wood(-1.5f, 0.88f, k * 0.18f, k == 1 ? 0.7f : 1.5f, 0.92f, k * 0.18f + 0.17f, 0);
			foreach (float x in new[] { -1.4f, 0f, 1.4f }) b.Wood(x - 0.035f, 0f, 0.04f, x + 0.035f, 0.88f, 0.11f, 1);
			for (int k = 0; k < 2; k++) b.Wood(-1.48f, 0.12f + k * 0.34f, 0.66f, k == 0 ? 1.48f : 0.3f, 0.29f + k * 0.34f, 0.69f, 0, Surface.Board, 0.006f);
			b.Use(Surface.Cloth);
			b.Sheet((u, v) => V(-1.3f + u * (0.9f - 0.3f * v), 2.22f - v * 0.9f + 0.1f * (float)Math.Sin(u * 9f) * v, 0.66f + 0.05f * (float)Math.Sin(u * 14f + 1f) * v), 6, 4);
			b.SolidBetween(-1.5f, 0f, 0f, 1.5f, 0.92f, 0.72f);
		}
	}
}
