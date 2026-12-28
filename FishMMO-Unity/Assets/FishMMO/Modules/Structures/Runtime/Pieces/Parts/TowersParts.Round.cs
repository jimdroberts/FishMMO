using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Round walls that lean in as they rise, domes, galleries and lamps.</summary>
	internal static partial class TowersParts
	{
		/// <summary>A storey of a tapering tower is this much narrower at its top: the next one is scaled by it and fits exactly.</summary>
		internal const float Taper = 0.93f;

		private static void Round(List<BuiltinPiece> list)
		{
			Leaning(list, TowersPart.TaperWall, Facing.Any, "Taper Wall", b => TaperWall(b, null, false));
			Leaning(list, TowersPart.TaperWindow, Facing.Any, "Taper Window", b => TaperWall(b, new Hole(0.34f, 1.0f, 1.95f, 0.34f), false));
			Leaning(list, TowersPart.TaperDoor, Facing.Any, "Taper Door", b => TaperWall(b, new Hole(StructureMeasures.DoorWidth * 0.5f, 0f, StructureMeasures.DoorHeight, 0f), false));
			Leaning(list, TowersPart.TaperWall, Facing.Adobe, "Banded Wall", b => TaperWall(b, null, true));
			Leaning(list, TowersPart.TaperWindow, Facing.Adobe, "Banded Window", b => TaperWall(b, new Hole(0.34f, 1.0f, 1.95f, 0.34f), true));
			Leaning(list, TowersPart.TaperDoor, Facing.Adobe, "Banded Door", b => TaperWall(b, new Hole(StructureMeasures.DoorWidth * 0.5f, 0f, StructureMeasures.DoorHeight, 0f), true));

			list.Add(TowersPart.Gallery, Facing.Any, "Gallery", b =>
			{
				b.Use(Surface.StoneTrim);
				b.RingSlab(3.7f, 2.42f, -15f, 15f, -0.18f, 0f, 4, 0.03f);
				b.Solid(new Vector3(0f, -0.09f, 3.06f), new Vector3(1.9f, 0.18f, 1.18f));
				if (b.Middling)
				{
					b.Push(new Vector3(0f, 0f, 2.76f));
					Corbel(b, 0f, -0.18f, 0.82f, 0.2f);
					b.Pop();
				}
				b.Use(Surface.Metal);
				b.RingSlab(3.63f, 3.57f, -15f, 15f, 1.0f, 1.05f, 3, 0f);
				if (b.Middling) b.RingSlab(3.62f, 3.58f, -15f, 15f, 0.12f, 0.15f, 3, 0f);
				int bars = b.Fine ? 9 : b.Middling ? 4 : 1;
				for (int i = 0; i < bars; i++)
				{
					StructureMath.SinCos(-15f + 30f * (i + 0.5f) / bars, out float s, out float c);
					float r = i == bars / 2 ? 0.026f : 0.012f;
					b.Round(new Vector3(s * 3.6f, 0f, c * 3.6f), new Vector3(s * 3.6f, i == bars / 2 ? 1.12f : 1f, c * 3.6f), r, r, 5, false, i == bars / 2);
				}
				b.SolidBetween(-0.97f, 0f, 3.52f, 0.97f, 1.05f, 3.62f);
			});
			list.Add(TowersPart.LampPanes, Facing.Any, "Lamp Panes", b =>
			{
				const float half = 0.402f, z = 1.5f, foot = 0.5f, head = 2.4f;
				b.Use(Surface.Metal);
				b.Box(-half, 0f, z - 0.03f, half, foot, z, 0f, -1, Faces.Sides);
				b.Box(-half, foot, z - 0.05f, half, foot + 0.05f, z + 0.03f, 0.008f, 0, Faces.Sides);
				b.Box(-half, head - 0.06f, z - 0.05f, half, head, z + 0.03f, 0.008f, 0, Faces.Sides);
				b.Box(half - 0.03f, 0f, z - 0.04f, half + 0.03f, head, z + 0.03f, 0.01f, 1);
				if (b.Fine)
				{
					// Bars that cross, as the great lamps had to stand up to storms.
					for (int k = -1; k <= 1; k += 2) b.Beam(new Vector3(-half * k, foot + 0.04f, z - 0.01f), new Vector3(half * k, head - 0.04f, z - 0.01f), 0.025f, 0.02f, new Vector3(0f, 0f, 1f), 0f);
				}
				b.Use(Surface.Glass);
				Face(b, new Vector3(-half, foot, z - 0.012f), new Vector3(-half, head, z - 0.012f), new Vector3(half, head, z - 0.012f), new Vector3(half, foot, z - 0.012f), new Vector3(0f, 0f, 1f));
				Face(b, new Vector3(-half, foot, z - 0.018f), new Vector3(-half, head, z - 0.018f), new Vector3(half, head, z - 0.018f), new Vector3(half, foot, z - 0.018f), new Vector3(0f, 0f, -1f));
				b.SolidBetween(-half, 0f, z - 0.06f, half, head, z + 0.02f);
			});
			list.Add(TowersPart.LampLens, Facing.Any, "Lamp Lens", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.34f, 0f), new Vector2(0.30f, 0.12f), new Vector2(0.10f, 0.20f), new Vector2(0.09f, 0.62f), new Vector2(0.5f, 0.70f), new Vector2(0.52f, 0.78f), new Vector2(0f, 0.78f) }, 14);
				b.Lathe(new Vector3(0f, 1.86f, 0f), new[] { new Vector2(0.52f, 0f), new Vector2(0.50f, 0.08f), new Vector2(0.16f, 0.24f), new Vector2(0f, 0.30f) }, 14);
				for (int i = 0; i < (b.Middling ? 4 : 0); i++)
				{
					StructureMath.SinCos(i * 90f + 45f, out float s, out float c);
					b.Beam(new Vector3(s * 0.5f, 0.76f, c * 0.5f), new Vector3(s * 0.5f, 1.88f, c * 0.5f), 0.05f, 0.05f, new Vector3(0f, 0f, 1f), 0.01f);
				}
				BuiltinPieces.Flame(b, new Vector3(0f, 0.84f, 0f), 0.14f, 0.62f);
				b.Use(Surface.Glass);
				// Rings of prisms round a bull's eye.
				var profile = new List<Vector2>();
				int rings = b.Fine ? 9 : 3;
				for (int i = 0; i <= rings * 2; i++)
				{
					float t = i / (rings * 2f), belly = 0.40f + 0.12f * (float)Math.Sin(t * Math.PI);
					profile.Add(new Vector2(belly + (i % 2 == 0 ? 0f : 0.035f), 0.78f + t * 1.08f));
				}
				b.Lathe(Vector3.zero, profile.ToArray(), 16, 0f, 360f, 10f);
				b.Mark(MarkKind.Lantern, new Vector3(0f, 1.3f, 0f), 4f);
			});

			list.Add(TowersPart.Dome, Facing.Any, "Dome", b => DomePiece(b, false));
			list.Add(TowersPart.DomeSlit, Facing.Any, "Dome Slit", b => DomePiece(b, true));
			list.Add(TowersPart.OnionDome, Facing.Any, "Onion Dome", b =>
			{
				b.Use(Surface.Copper);
				var through = new[] { new Vector3(1.2f, 0f, 0f), new Vector3(1.52f, 0.45f, 0f), new Vector3(1.6f, 0.95f, 0f), new Vector3(1.38f, 1.6f, 0f), new Vector3(0.85f, 2.2f, 0f), new Vector3(0.34f, 2.75f, 0f), new Vector3(0.10f, 3.25f, 0f), new Vector3(0.02f, 3.6f, 0f) };
				List<Vector3> curve = Smooth(through, b.Fine ? 3 : 1);
				var profile = new Vector2[curve.Count];
				var rib = new List<Vector3>();
				var sizes = new List<float>();
				StructureMath.SinCos(15f, out float s, out float c);
				for (int i = 0; i < curve.Count; i++)
				{
					profile[i] = new Vector2(Math.Max(0f, curve[i].x), curve[i].y);
					rib.Add(new Vector3(s * curve[i].x, curve[i].y, c * curve[i].x));
					sizes.Add(Math.Max(0.25f, Math.Min(1f, curve[i].x)));
				}
				b.Lathe(Vector3.zero, profile, 4, -15f, 15f, 60f);
				if (!b.Middling) return;
				b.Tube(rib, 0.045f, 5, sizes, false);
			});

			list.Add(TowersPart.BrochWall, Facing.Any, "Broch Wall 1", b => BrochWall(b, null)).Breaks = true;
			list.Add(TowersPart.BrochWall, Facing.Any, "Broch Wall 2", b => BrochWall(b, null)).Breaks = true;
			list.Add(TowersPart.BrochDoor, Facing.Any, "Broch Door", b => BrochWall(b, new Hole(0.58f, 0f, 2.32f, 0f)));

			list.Add(TowersPart.Bartizan, Facing.Any, "Bartizan", b =>
			{
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[]
				{
					new Vector2(0f, -1.75f), new Vector2(0.16f, -1.70f), new Vector2(0.38f, -1.40f), new Vector2(0.38f, -1.22f), new Vector2(0.60f, -1.04f), new Vector2(0.60f, -0.84f), new Vector2(0.82f, -0.66f), new Vector2(0.82f, -0.46f), new Vector2(1f, -0.28f), new Vector2(1f, 1.35f),
				}, 20, 0f, 360f, 30f);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.72f, 1.35f), new Vector2(0.72f, 0f), new Vector2(0f, 0f) }, 16, 0f, 360f, 30f);
				int merlons = 5;
				for (int i = 0; i < merlons; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 72f, 0f));
					b.Use(Surface.Stone);
					b.Box(-0.33f, 1.33f, 0.70f, 0.33f, 2.0f, 0.97f, 0.02f, -1, Faces.Bottom);
					b.Use(Surface.StoneTrim);
					b.Box(-0.38f, 2.0f, 0.66f, 0.38f, 2.1f, 1.02f, 0.025f, 0, Faces.None, true);
					if (b.Fine)
					{
						b.Use(Swatch.Soot);
						b.Box(-0.035f, 0.55f, 0.95f, 0.035f, 1.1f, 1.004f, 0f, -1, Faces.Back);
					}
					b.Pop();
				}
				b.Use(Surface.StoneTrim);
				b.RingSlab(1.05f, 0.68f, 0f, 360f, 1.33f, 1.40f, 20, 0.015f);
				b.RingSlab(1.07f, 0.9f, 0f, 360f, -0.10f, 0.03f, 20, 0.02f);
				for (int i = 0; i < 2; i++) b.Solid(new Vector3(0f, 0.7f, 0f), new Vector3(1.5f, 2.6f, 1.5f), 0f, i * 45f);
			}).Ruin = b =>
			{
				// Only the corbels it grew from are left, and a stub of the wall.
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[]
				{
					new Vector2(0f, -1.75f), new Vector2(0.16f, -1.70f), new Vector2(0.38f, -1.40f), new Vector2(0.38f, -1.22f), new Vector2(0.60f, -1.04f), new Vector2(0.60f, -0.84f), new Vector2(0.82f, -0.66f), new Vector2(0.82f, -0.46f), new Vector2(1f, -0.28f), new Vector2(1f, 0.05f), new Vector2(0f, 0.05f),
				}, 20, 0f, 360f, 30f);
				for (int i = 0; i < (b.Middling ? 6 : 3); i++)
				{
					float h = b.Random.Between(0.2f, 0.7f);
					b.Push(Vector3.zero, new Vector3(0f, i * 38f, 0f));
					b.Worn(-0.3f, 0f, 0.68f, 0.3f, h, 0.98f, 0.07f, 0.03f);
					b.Pop();
				}
				b.SolidBetween(-0.7f, -0.6f, -0.7f, 0.7f, 0.1f, 0.7f);
			};
			foreach (Facing cover in new[] { Facing.Shingle, Facing.Thatch })
			{
				Surface surface = cover == Facing.Thatch ? Surface.Thatch : Surface.Shingle;
				list.Add(TowersPart.BartizanRoof, cover, "Bartizan Roof " + cover, b => Hat(b, surface, 1.3f, 2.6f, 16, 0f));
				list.Add(TowersPart.WitchHat, cover, "Witch Hat " + cover, b => Hat(b, surface, 3.4f, 6f, 24, 0.9f));
			}
		}

		/// <summary>A piece of a tapering wall. It breaks in ruins.</summary>
		private static void Leaning(List<BuiltinPiece> list, TowersPart part, Facing facing, string name, Action<PieceBuilder> build) => list.Add(part, facing, name, build).Breaks = true;

		private static Vector3 On(float degrees, float r, float y)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * r, y, c * r);
		}

		private static void TaperWall(PieceBuilder b, Hole? hole, bool banded)
		{
			const float outer = 3f, inner = 2.5f;
			// What stops a player leans with the wall, for no ledge to hang over the storey below.
			const float WallLean = -3.4f;
			float Lean(float y) => 1f - (1f - Taper) * y / High;
			float Turned(float metres) => (float)(metres / outer * 180.0 / Math.PI);
			// A patch between two angles and two heights, its light running round smoothly.
			void Patch(float a0, float a1, Func<float, float> low, Func<float, float> top, bool outside)
			{
				if (a1 - a0 < 0.01f) return;
				int steps = Math.Max(1, (int)Math.Ceiling((a1 - a0) / (b.Fine ? 7.6f : 15f)));
				var net = new Vector3[steps + 1, 2];
				for (int i = 0; i <= steps; i++)
				{
					float a = a0 + (a1 - a0) * (outside ? i : steps - i) / steps, y0 = low(a), y1 = top(a);
					float r = outside ? outer : inner;
					net[i, 0] = On(a, r * Lean(y0), y0);
					net[i, 1] = On(a, r * Lean(y1), y1);
				}
				b.Net(net);
			}
			float half = hole == null ? 0f : Turned(hole.Value.Half);
			Hole h = hole ?? default;
			float Head(float a)
			{
				float t = half <= 0f ? 1f : Math.Min(1f, Math.Abs(a) / half);
				return h.Spring + h.Rise * (float)Math.Sqrt(Math.Max(0f, 1f - t * t));
			}
			int bands = banded ? 2 : 1;
			for (int side = 0; side < 2; side++)
			{
				bool outside = side == 0;
				for (int band = 0; band < (outside ? bands : 1); band++)
				{
					float y0 = outside && banded ? band * High * 0.5f : 0f, y1 = outside && banded ? (band + 1) * High * 0.5f : High;
					b.Use(banded ? band == 1 ? Surface.Paint : Surface.Plaster : Surface.Stone);
					if (hole == null)
					{
						Patch(-15f, 15f, _ => y0, _ => y1, outside);
						continue;
					}
					Patch(-15f, -half, _ => y0, _ => y1, outside);
					Patch(half, 15f, _ => y0, _ => y1, outside);
					if (h.Foot > y0) Patch(-half, half, _ => y0, _ => Math.Min(h.Foot, y1), outside);
					if (h.Spring + h.Rise >= y1) continue;
					int cuts = h.Rise > 0f ? b.Sides(6) : 1;
					for (int i = 0; i < cuts; i++) Patch(-half + 2f * half * i / cuts, -half + 2f * half * (i + 1) / cuts, a => Math.Max(y0, Head(a)), _ => y1, outside);
				}
			}
			Surface dressed = banded ? Surface.Plaster : Surface.StoneTrim;
			if (hole != null)
			{
				b.Use(banded ? Surface.Plaster : Surface.Stone);
				Vector3 R(float a, float y, bool out0) => On(a, (out0 ? outer : inner) * Lean(y), y);
				for (int k = -1; k <= 1; k += 2) Face(b, R(k * half, h.Foot, true), R(k * half, h.Spring, true), R(k * half, h.Spring, false), R(k * half, h.Foot, false), new Vector3(-k, 0f, 0f));
				if (h.Foot > 0f) Face(b, R(-half, h.Foot, true), R(half, h.Foot, true), R(half, h.Foot, false), R(-half, h.Foot, false), new Vector3(0f, 1f, 0f));
				int cuts = h.Rise > 0f ? b.Sides(6) : 1;
				for (int i = 0; i < cuts; i++)
				{
					float a0 = -half + 2f * half * i / cuts, a1 = -half + 2f * half * (i + 1) / cuts;
					Face(b, R(a0, Head(a0), true), R(a1, Head(a1), true), R(a1, Head(a1), false), R(a0, Head(a0), false), new Vector3(-(a0 + a1) * 0.05f, -1f, 0f));
				}
				bool door = h.Foot <= 0f;
				if (door)
				{
					b.Solid(new Vector3(-0.735f, High * 0.5f, 2.61f), new Vector3(0.17f, High, 0.42f), WallLean);
					b.Solid(new Vector3(0.735f, High * 0.5f, 2.61f), new Vector3(0.17f, High, 0.42f), WallLean);
					b.Solid(new Vector3(0f, (High + h.Spring) * 0.5f, 2.55f), new Vector3(1.3f, High - h.Spring, 0.4f));
				}
				else b.Solid(new Vector3(0f, High * 0.5f, 2.61f), new Vector3(1.62f, High, 0.36f), WallLean);
				float mid = 2.72f;
				b.Push(new Vector3(0f, 0f, mid));
				b.Opening(-h.Half, h.Foot, h.Half, h.Spring + h.Rise);
				b.Pop();
				if (b.Middling)
				{
					b.Use(dressed);
					float front = outer * Lean(1.5f);
					if (door)
					{
						int rows = b.Fine ? 6 : 2;
						for (int k = -1; k <= 1; k += 2)
						{
							for (int i = 0; i < rows; i++)
							{
								float y0 = h.Spring * i / rows, y1 = h.Spring * (i + 1) / rows, w = i % 2 == 0 ? 0.26f : 0.16f, z = outer * Lean((y0 + y1) * 0.5f);
								b.Box(k > 0 ? h.Half : -h.Half - w, y0 + 0.006f, z - 0.2f, k > 0 ? h.Half + w : -h.Half, y1 - 0.006f, z + 0.04f, 0.02f, 0, Faces.Back, true);
							}
						}
						float top = outer * Lean(2.6f);
						b.Box(-h.Half - 0.26f, h.Spring, top - 0.2f, h.Half + 0.26f, h.Spring + 0.30f, top + 0.08f, 0.03f, 0, Faces.Back, true);
					}
					else
					{
						b.ArchStones(h.Half, h.Spring, h.Rise, 0.15f, front - 0.14f, front + 0.05f, 7);
						for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? h.Half : -h.Half - 0.14f, h.Foot, front - 0.12f, k > 0 ? h.Half + 0.14f : -h.Half, h.Spring, front + 0.05f, 0.02f, 1, Faces.Back, true);
						b.Box(-h.Half - 0.2f, h.Foot - 0.14f, front - 0.1f, h.Half + 0.2f, h.Foot, front + 0.12f, 0.025f, 0, Faces.Back, true);
					}
				}
				if (!door)
				{
					b.Use(Surface.Glass);
					float z = 2.6f, top = h.Spring + h.Rise;
					for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(-h.Half, h.Foot, z + k * 0.004f), new Vector3(-h.Half, top, z + k * 0.004f), new Vector3(h.Half, top, z + k * 0.004f), new Vector3(h.Half, h.Foot, z + k * 0.004f), new Vector3(0f, 0f, k));
					b.Use(Surface.Timber);
					if (b.Middling) b.Box(-0.025f, h.Foot, z - 0.03f, 0.025f, top - 0.01f, z + 0.03f, 0.008f, 1);
					b.Mark(MarkKind.Window, new Vector3(0f, 1.6f, z), 0.8f);
				}
			}
			else b.Solid(new Vector3(0f, High * 0.5f, 2.61f), new Vector3(1.62f, High, 0.36f), WallLean);
			if (banded || !b.Fine || hole != null) return;
			b.Use(Surface.Stone);
			for (int i = 0; i < 4; i++)
			{
				float turn = b.Random.Between(-11f, 11f), y = b.Random.Between(0.25f, High - 0.3f), sx = b.Random.Between(0.13f, 0.21f), sy = b.Random.Between(0.08f, 0.12f), r = outer * Lean(y);
				b.Push(Vector3.zero, new Vector3(0f, turn, 0f));
				b.Box(-sx, y - sy, r - 0.06f, sx, y + sy, r + 0.03f, 0.03f, -1, Faces.Back, true);
				b.Pop();
			}
		}

		private static void DomePiece(PieceBuilder b, bool open)
		{
			const float r = 3f;
			int courses = b.Fine ? 8 : b.Middling ? 5 : 3;
			var outside = new Vector2[courses + 1];
			var inside = new Vector2[courses + 1];
			for (int i = 0; i <= courses; i++)
			{
				StructureMath.SinCos(90f * i / courses, out float s, out float c);
				outside[i] = new Vector2(c * r, s * r);
				inside[courses - i] = new Vector2(c * (r - 0.12f), s * (r - 0.12f));
			}
			// An open one keeps the side strips and a cap over the top.
			float strip = open ? 4.5f : 15f;
			for (int k = -1; k <= (open ? 1 : -1); k += 2)
			{
				float a0 = k < 0 ? -15f : 15f - (15f - strip), a1 = k < 0 ? open ? -strip : 15f : 15f;
				b.Use(Surface.Copper);
				b.Lathe(Vector3.zero, outside, open ? 2 : 4, a0, a1, 60f);
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, inside, open ? 2 : 4, a0, a1, 60f);
			}
			b.Use(Surface.Copper);
			b.RingSlab(r + 0.08f, r - 0.16f, -15f, 15f, -0.12f, 0.10f, 4, 0.02f);
			if (!b.Middling) return;
			// Standing seams between the sheets.
			var seam = new List<Vector3>();
			for (int i = 0; i <= courses; i++) seam.Add(On(15f, outside[i].x + 0.01f, outside[i].y));
			b.Tube(seam, 0.05f, 5, null, false);
			if (!open)
			{
				if (!b.Fine) return;
				seam.Clear();
				for (int i = 0; i <= courses; i++) seam.Add(On(0f, outside[i].x + 0.005f, outside[i].y));
				b.Tube(seam, 0.022f, 4, null, false);
				return;
			}
			b.Use(Swatch.Brass);
			for (int k = -1; k <= 1; k += 2)
			{
				seam.Clear();
				for (int i = 0; i <= courses; i++) seam.Add(On(k * strip, outside[i].x + 0.03f, outside[i].y));
				b.Tube(seam, 0.06f, 5, null, false);
			}
		}

		/// <summary>A pointed roof in one piece with overlapping courses; its tip may lean over.</summary>
		private static void Hat(PieceBuilder b, Surface cover, float outer, float high, int sides, float crooked)
		{
			bool thatch = cover == Surface.Thatch;
			int around = b.Sides(sides), courses = b.Fine ? Math.Max(7, (int)(high * (thatch ? 1.4f : 3f))) : b.Middling ? 6 : 3;
			float lip = b.Level > 1 ? 0f : outer * (thatch ? 0.03f : 0.014f);
			// The middle wanders off as it rises.
			Vector3 Middle(float t)
			{
				float bend = crooked * t * t;
				return new Vector3((float)Math.Sin(t * 2.4f) * bend, high * t - bend * 0.12f, bend * 0.55f * (float)Math.Sin(t * 5f));
			}
			float Out(float t) => outer * ((1f - t) * 0.80f + 0.20f * (1f - t) * (1f - t) * (1f - t)) * (1f + 0.02f * (float)Math.Sin(t * 19f) * crooked);
			b.Use(cover);
			for (int i = 0; i < courses; i++)
			{
				float t0 = i / (float)courses, t1 = (i + 1f) / courses;
				Vector3 m0 = Middle(t0), m1 = Middle(t1);
				var net = new Vector3[around + 1, 3];
				for (int k = 0; k <= around; k++)
				{
					Vector3 way = On(360f * k / around, 1f, 0f);
					net[k, 0] = m0 + way * Out(t0);
					net[k, 1] = m0 + way * (Out(t0) + lip * 2f * (1f - t0) + lip) - new Vector3(0f, lip, 0f);
					net[k, 2] = m1 + way * Math.Max(0.015f, Out(t1));
				}
				b.Net(net, 40f, true);
			}
			for (int i = 0; i < 2; i++) b.Solid(new Vector3(0f, high * (0.12f + i * 0.24f), 0f), new Vector3(outer * (1.35f - i * 0.5f), high * 0.24f, outer * (1.35f - i * 0.5f)));
			b.Use(Surface.Planks);
			b.Lathe(new Vector3(0f, -0.04f, 0f), new[] { new Vector2(0f, high * 0.4f), new Vector2(outer * 0.98f, 0f) }, sides);
			b.Use(Surface.Metal);
			Vector3 tip = Middle(1f);
			float scale = outer < 2f ? 0.5f : 1f;
			b.Lathe(tip - new Vector3(0f, 0.25f * scale, 0f), new[] { new Vector2(0.14f * scale, 0f), new Vector2(0.05f * scale, 0.3f * scale), new Vector2(0.11f * scale, 0.42f * scale), new Vector2(0.11f * scale, 0.5f * scale), new Vector2(0.02f, 0.62f * scale), new Vector2(0f, 1.1f * scale) }, 8);
		}

		/// <summary>Thin slabs laid dry, course on course, the wall leaning in as it rises.</summary>
		private static void BrochWall(PieceBuilder b, Hole? hole)
		{
			const float outer = 6f, inner = 4.7f, lean = 0.045f;
			float Lean(float y) => 1f - lean * y / High;
			float half = hole == null ? 0f : (float)(hole.Value.Half / outer * 180.0 / Math.PI);
			b.Use(Surface.Stone);
			void Patch(float a0, float a1, float y0, float y1, bool outside)
			{
				float r = outside ? outer : inner;
				var net = new Vector3[2, 2];
				for (int i = 0; i < 2; i++)
				{
					float a = outside == (i == 0) ? a0 : a1;
					net[i, 0] = On(a, r * Lean(y0), y0);
					net[i, 1] = On(a, r * Lean(y1), y1);
				}
				b.Net(net);
			}
			foreach (bool outside in new[] { true, false })
			{
				if (hole == null)
				{
					Patch(-7.5f, 0f, 0f, High, outside);
					Patch(0f, 7.5f, 0f, High, outside);
					continue;
				}
				Patch(-7.5f, -half, 0f, High, outside);
				Patch(half, 7.5f, 0f, High, outside);
				Patch(-half, half, hole.Value.Spring, High, outside);
			}
			b.Use(Surface.Stone);
			b.RingSlab(outer * Lean(High), inner * Lean(High), -7.5f, 7.5f, High - 0.05f, High, 2, 0f);
			if (hole != null)
			{
				Hole h = hole.Value;
				Vector3 R(float a, float y, bool front) => On(a, (front ? outer : inner) * Lean(y), y);
				for (int k = -1; k <= 1; k += 2) Face(b, R(k * half, 0f, true), R(k * half, h.Spring, true), R(k * half, h.Spring, false), R(k * half, 0f, false), new Vector3(-k, 0f, 0f));
				Face(b, R(-half, h.Spring, true), R(half, h.Spring, true), R(half, h.Spring, false), R(-half, h.Spring, false), new Vector3(0f, -1f, 0f));
				b.Use(Surface.StoneTrim);
				// One great stone over the way in, and a smaller one that takes the weight above it.
				b.Worn(-0.95f, h.Spring, outer - 0.6f, 0.95f, h.Spring + 0.34f, outer + 0.06f, 0.05f, 0.04f, 0);
				b.Hexa(new[]
				{
					new Vector3(-0.42f, h.Spring + 0.34f, outer - 0.4f), new Vector3(0.42f, h.Spring + 0.34f, outer - 0.4f), new Vector3(-0.05f, h.Spring + 0.85f, outer - 0.4f), new Vector3(0.05f, h.Spring + 0.85f, outer - 0.4f),
					new Vector3(-0.42f, h.Spring + 0.34f, outer + 0.02f), new Vector3(0.42f, h.Spring + 0.34f, outer + 0.02f), new Vector3(-0.05f, h.Spring + 0.85f, outer - 0.02f), new Vector3(0.05f, h.Spring + 0.85f, outer - 0.02f),
				}, 0.03f);
				b.SolidBetween(-0.8f, 0f, inner - 0.1f, -h.Half, High, outer - 0.05f);
				b.SolidBetween(h.Half, 0f, inner - 0.1f, 0.8f, High, outer - 0.05f);
				b.SolidBetween(-h.Half, h.Spring, inner - 0.1f, h.Half, High, outer - 0.05f);
				b.Push(new Vector3(0f, 0f, 5.4f));
				b.Opening(-h.Half - 0.05f, 0f, h.Half + 0.05f, h.Spring);
				b.Pop();
			}
			else b.Solid(new Vector3(0f, High * 0.5f, 5.26f), new Vector3(1.58f, High, 1.25f));
			if (!b.Middling) return;
			b.Use(Surface.Stone);
			int courses = b.Fine ? 14 : 6;
			for (int i = 0; i < courses; i++)
			{
				float y = High * (i + 0.5f) / courses;
				int stones = b.Fine ? 2 : 1;
				for (int k = 0; k < stones; k++)
				{
					float turn = -7.5f + 15f * (k + b.Random.Between(0.25f, 0.75f)) / stones, half1 = b.Random.Between(0.24f, 0.42f), tall = b.Random.Between(0.05f, 0.10f), r = outer * Lean(y);
					if (hole != null && y < hole.Value.Spring + 0.95f && Math.Abs(turn) < half + 4f) continue;
					b.Push(Vector3.zero, new Vector3(0f, turn, 0f));
					b.Worn(-half1, y - tall, r - 0.1f, half1, y + tall, r + b.Random.Between(0.03f, 0.08f), 0.02f, 0.02f, 0, Faces.Back);
					b.Pop();
				}
			}
		}
	}
}
