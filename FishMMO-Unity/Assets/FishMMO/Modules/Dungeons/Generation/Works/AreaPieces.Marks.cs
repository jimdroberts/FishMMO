using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// Landmarks: each is to be seen from everywhere in its area, and nobody can reach most of them.
	public static partial class AreaPieces
	{
		/// <summary>A lighthouse whose beam goes round.</summary>
		public static readonly AreaPiece Lighthouse = new AreaPiece("Lighthouse", PiecePlace.Middle, (s, w, r) =>
		{
			float tall = Mathf.Min(s.High * 0.72f, 58f), wide = Mathf.Min(s.Wide * 0.5f, tall * 0.13f);
			Vector3 foot = s.At - Vector3.up;
			w.Stone.Lathe(W.Rock, foot, 12, new[] { new Vector2(0f, s.Wide * 1.05f), new Vector2(w.Design.Surface + 1.5f, s.Wide * 0.95f), new Vector2(w.Design.Surface + 2.6f, s.Wide * 0.72f), new Vector2(w.Design.Surface + 2.9f, 0.1f) }, (t, a) => 0.82f + 0.36f * AreaWorks.Noise((int)(a * 12f), (int)(t * 3f), 1, s.Seed));
			w.Stone.Lathe(W.Trim, foot, 20, new[] { new Vector2(0f, wide * 1.4f), new Vector2(tall * 0.08f, wide * 1.25f), new Vector2(tall * 0.4f, wide), new Vector2(tall * 0.82f, wide * 0.78f), new Vector2(tall * 0.85f, wide * 1.15f), new Vector2(tall * 0.87f, wide * 1.15f), new Vector2(tall * 0.875f, wide * 0.6f) });
			for (int band = 0; band < 3; band++)
			{
				w.Stone.Lathe(W.Rock, foot + Vector3.up * (tall * (0.22f + 0.2f * band)), 20, new[] { new Vector2(0f, wide * (1.1f - 0.1f * band)), new Vector2(0.1f, wide * (1.17f - 0.1f * band)), new Vector2(0.9f, wide * (1.16f - 0.1f * band)), new Vector2(1f, wide * (1.08f - 0.1f * band)) });
			}
			Vector3 lamp = foot + Vector3.up * (tall * 0.925f);
			for (int k = 0; k < 8; k++)
			{
				w.Stone.Post(W.Iron, foot + Round(k / 8f, wide * 0.62f, tall * 0.87f), tall * 0.1f, 0.09f, 5, 0f);
			}
			w.Stone.Lathe(W.Roof, foot + Vector3.up * (tall * 0.97f), 12, new[] { new Vector2(0f, wide * 0.95f), new Vector2(wide * 0.35f, wide * 0.6f), new Vector2(wide * 0.9f, 0.05f) });
			w.Lit.Colour = AreaWorks.Of(new Color(1f, 0.86f, 0.55f), 3.4f);
			w.Lit.Ball(lamp, wide * 0.36f, 14);
			w.Air.Pivot = new Vector4(lamp.x, lamp.y, lamp.z, 5f);
			w.Air.Axis = new Vector4(0f, 1f, 0f, 0f);
			w.Air.Colour = AreaWorks.Of(new Color(1f, 0.86f, 0.55f), 1.3f, 0.5f);
			w.Air.Beam(lamp, lamp + new Vector3(70f, -9f, 0f), wide * 0.3f, 6.5f, 3);
			w.Air.Beam(lamp, lamp + new Vector3(-70f, -9f, 0f), wide * 0.3f, 6.5f, 3);
			w.Air.Still();
		}) { Shines = true, Light = (s, w, add) =>
		{
			float tall = Mathf.Min(s.High * 0.72f, 58f);
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f, 4f, tall * 0.9f), new Color(1f, 0.82f, 0.5f) * 1.6f, 42f);
			}
		} };

		/// <summary>A heart as large as a house, hung in its own vessels.</summary>
		public static readonly AreaPiece Heart = new AreaPiece("Heart", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 0.8f, s.High * 0.22f);
			Vector3 middle = s.At + Vector3.up * (s.High * 0.48f);
			Quaternion turn = s.Turn;
			// It rises and sinks a little, as if it beat.
			void Lobe(Vector3 off, Vector3 half, Color colour, float bright)
			{
				Vector3 at = middle + turn * (off * size);
				int first = w.Paint.Positions.Count;
				w.Dye(colour, bright, 0f);
				w.Paint.Pivot = new Vector4(middle.x, middle.y, middle.z, 0f);
				w.Paint.Axis = new Vector4(0f, 1f, 0f, size * 0.025f);
				w.Paint.Ball(at, 1f, 30);
				for (int i = first; i < w.Paint.Positions.Count; i++)
				{
					Vector3 v = w.Paint.Positions[i] - at;
					float knot = 1f + 0.07f * Mathf.Sin(v.x * 9f + v.y * 4f) * Mathf.Sin(v.z * 7f - v.y * 6f);
					w.Paint.Positions[i] = at + turn * Quaternion.Euler(0f, 0f, 18f) * (Vector3.Scale(v, half) * (size * knot));
				}
				w.Paint.Still();
			}
			Lobe(new Vector3(0f, -0.15f, 0f), new Vector3(0.78f, 1.1f, 0.7f), Flesh, 1f);
			Lobe(new Vector3(-0.42f, 0.55f, 0.1f), new Vector3(0.5f, 0.52f, 0.5f), Flesh, 1.25f);
			Lobe(new Vector3(0.42f, 0.6f, 0f), new Vector3(0.46f, 0.48f, 0.46f), Flesh, 1.15f);
			for (int k = 0; k < 9; k++)
			{
				float a = k / 9f;
				bool up = k % 3 != 0;
				Vector3 from = middle + Round(a, size * 0.45f, size * (up ? 0.85f : -0.7f)), to = up ? new Vector3(s.At.x, s.At.y + s.High + 2f, s.At.z) + Round(a, s.Wide * 1.5f) : s.At + Round(a, s.Wide * 1.1f);
				var line = new Vector3[8];
				var widths = new float[8];
				for (int i = 0; i < 8; i++)
				{
					float t = i / 7f;
					line[i] = Vector3.Lerp(from, to, t) + Round(a + t * 0.6f, size * 0.5f * Mathf.Sin(t * 3.14f));
					widths[i] = size * (0.17f - 0.08f * t);
				}
				w.Dye(k % 2 == 0 ? Flesh : new Color(0.14f, 0.08f, 0.20f), 1.1f, 0f);
				w.Paint.Rod(line, widths, 10);
				w.Lit.Colour = AreaWorks.Of(w.Magic, 1.1f);
				w.Lit.Rod(new[] { middle + Round(a + 0.05f, size * 0.62f, size * 0.5f), middle + Round(a + 0.07f, size * 0.77f, 0f), middle + Round(a + 0.02f, size * 0.62f, -size * 0.6f) }, new[] { size * 0.012f, size * 0.02f, size * 0.008f }, 4);
			}
		}) { Stone = false, Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 3; k++)
			{
				add(s.At + Round(k / 3f, s.Wide * 1.3f, s.High * 0.48f), w.Magic * 1.2f, 26f);
			}
		} };

		/// <summary>A hill of gold with what was too large to bury in it.</summary>
		public static readonly AreaPiece Hoard = new AreaPiece("Hoard", PiecePlace.Middle, (s, w, r) =>
		{
			float wide = s.Wide * 1.05f, high = Mathf.Min(s.High * 0.5f, wide * 0.85f) + w.Design.Surface;
			const int Parts = 40, Rings = 13;
			int first = w.Paint.Positions.Count;
			for (int ring = 0; ring <= Rings; ring++)
			{
				float t = ring / (float)Rings;
				for (int i = 0; i < Parts; i++)
				{
					float lump = AreaWorks.Noise(i / 3, ring / 2, 1, s.Seed) * 0.16f + AreaWorks.Noise(i, ring, 2, s.Seed) * 0.07f;
					Vector3 at = s.At + Round(i / (float)Parts, wide * t * (0.9f + lump), high * Mathf.Pow(1f - t, 1.25f) * (0.86f + lump));
					w.Dye(AreaWorks.Golden, 0.7f + 0.6f * AreaWorks.Noise(i, ring, 4, s.Seed), -1f);
					Vector3 out_ = Round(i / (float)Parts, 0.7f, 1f) + new Vector3(AreaWorks.Noise(i, ring, 5, s.Seed) - 0.5f, 0f, AreaWorks.Noise(i, ring, 6, s.Seed) - 0.5f);
					w.Paint.Point(at, out_.normalized, new Vector2(i, ring));
				}
			}
			for (int ring = 0; ring < Rings; ring++)
			{
				for (int i = 0; i < Parts; i++)
				{
					int a = first + ring * Parts + i, b = first + ring * Parts + (i + 1) % Parts;
					w.Paint.Three(a, b, b + Parts);
					w.Paint.Three(a, b + Parts, a + Parts);
				}
			}
			for (int i = 0; i < 260; i++)
			{
				float t = Mathf.Sqrt(r.Value()), a = r.Value(), coin = r.Range(0.06f, 0.13f);
				Vector3 at = s.At + Round(a, wide * t, high * Mathf.Pow(1f - t, 1.25f) * 0.98f + 0.05f);
				Quaternion turn = Quaternion.Euler(r.Range(-40f, 40f), r.Range(0f, 360f), r.Range(-40f, 40f));
				w.Dye(AreaWorks.Golden, r.Range(0.9f, 1.5f), -1f);
				w.Paint.Rod(new[] { at, at + turn * Vector3.up * 0.02f, at + turn * Vector3.up * 0.021f }, new[] { coin, coin, 0.001f }, 7);
			}
			// Crowned heads, shields, swords, a cup as tall as a man.
			for (int i = 0; i < 9; i++)
			{
				float a = i / 9f + r.Range(-0.03f, 0.03f), t = r.Range(0.35f, 0.8f);
				Vector3 at = s.At + Round(a, wide * t, high * Mathf.Pow(1f - t, 1.25f));
				Quaternion turn = Quaternion.LookRotation(Round(a)) * Quaternion.Euler(r.Range(-35f, 10f), r.Range(-30f, 30f), r.Range(-30f, 30f));
				if (i % 3 == 0)
				{
					w.Dye(AreaWorks.Steel, 1.2f, -1f);
					w.Paint.Block(at + turn * new Vector3(0f, 0.9f, 0f), new Vector3(0.09f, 1.3f, 0.02f), turn);
					w.Dye(AreaWorks.Golden, 1f, -1f);
					w.Paint.Block(at + turn * new Vector3(0f, 2.2f, 0f), new Vector3(0.42f, 0.05f, 0.06f), turn);
				}
				else if (i % 3 == 1)
				{
					w.Dye(w.Design.Cloth, 1f, 0f);
					w.Paint.Rod(new[] { at + turn * new Vector3(0f, 0.6f, 0f), at + turn * new Vector3(0f, 0.6f, 0.1f), at + turn * new Vector3(0f, 0.6f, 0.22f) }, new[] { 0.95f, 0.9f, 0.05f }, 18);
				}
				else
				{
					w.Dye(AreaWorks.Golden, 1.3f, -1f);
					Vector3 up = turn * Vector3.up;
					w.Paint.Rod(new[] { at, at + up * 0.08f, at + up * 0.6f, at + up * 0.75f, at + up * 1.05f, at + up * 1.5f }, new[] { 0.32f, 0.28f, 0.06f, 0.16f, 0.38f, 0.42f }, 14);
				}
				w.Clear.Colour = AreaWorks.Of(i % 2 == 0 ? new Color(1f, 0.2f, 0.25f) : new Color(0.25f, 0.9f, 0.5f), 0.7f);
				w.Clear.Crystal(at + Vector3.up * 0.12f, new Vector3(r.Range(-1f, 1f), 1f, r.Range(-1f, 1f)), 0.45f, 0.16f, 0f, 5);
			}
		}) { Stone = false, Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f + 0.1f, s.Wide * 0.8f, Mathf.Min(s.High * 0.5f, s.Wide) + 3f), new Color(1f, 0.72f, 0.3f) * 1.1f, 22f);
			}
		} };

		/// <summary>A pot in which a village could be boiled, over coals.</summary>
		public static readonly AreaPiece Cauldron = new AreaPiece("Cauldron", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 0.85f, s.High * 0.3f), up = w.Design.Surface + size * 0.5f;
			Vector3 foot = s.At + Vector3.up * up;
			w.Stone.Lathe(W.Iron, foot, 30, new[] { new Vector2(0f, size * 0.35f), new Vector2(size * 0.1f, size * 0.66f), new Vector2(size * 0.45f, size * 0.98f), new Vector2(size * 0.8f, size), new Vector2(size * 1.1f, size * 0.84f), new Vector2(size * 1.16f, size * 0.98f), new Vector2(size * 1.24f, size * 0.98f), new Vector2(size * 1.24f, size * 0.82f), new Vector2(size * 1.05f, size * 0.78f) });
			for (int k = 0; k < 3; k++)
			{
				Vector3 leg = s.At + Round(k / 3f, size * 0.72f);
				w.Stone.Turned(W.Iron, new[] { leg - Vector3.up, leg + Vector3.up * up, foot + Round(k / 3f, size * 0.62f, size * 0.2f) }, new[] { size * 0.1f, size * 0.08f, size * 0.12f }, 8);
				Vector3 ear = foot + Round(k / 3f + 0.16f, size * 0.97f, size * 1.05f);
				w.Chain(new Vector3(ear.x, s.At.y + s.High, ear.z), s.At.y + s.High - ear.y, 1.1f, true);
			}
			// What is in it, and what is under it.
			w.Lit.Colour = AreaWorks.Of(w.Magic, 1.2f);
			Vector3 brew = foot + Vector3.up * (size * 1.07f);
			int hub = w.Lit.Point(brew, Vector3.up, Vector2.zero, 1.3f);
			for (int i = 0; i <= 24; i++)
			{
				w.Lit.Point(brew + Round(i / 24f, size * 0.8f), Vector3.up, Vector2.zero, 0.6f);
				if (i > 0)
				{
					w.Lit.Three(hub, hub + i, hub + i + 1);
				}
			}
			for (int i = 0; i < 9; i++)
			{
				Vector3 on = brew + Round(r.Value(), size * r.Range(0.1f, 0.66f));
				w.Lit.Pivot = new Vector4(on.x, on.y, on.z, 0f);
				w.Lit.Axis = new Vector4(0f, 1f, 0f, size * 0.03f);
				w.Lit.Ball(on, size * r.Range(0.03f, 0.09f), 10);
			}
			w.Lit.Still();
			w.Air.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, 0.55f), 0.8f, 0.42f);
			w.Air.Beam(brew, brew + Vector3.up * Mathf.Min(s.High * 0.5f, size * 3.5f), size * 0.7f, size * 1.5f, 6);
			for (int i = 0; i < 16; i++)
			{
				Vector3 coal = s.At + Round(i / 16f, size * r.Range(0.15f, 0.6f), w.Design.Surface * 0.8f);
				w.Lit.Colour = AreaWorks.Of(Fire, r.Range(0.8f, 2.6f));
				w.Lit.Block(coal, new Vector3(size * 0.09f, size * 0.06f, size * 0.07f), Quaternion.Euler(r.Range(0f, 90f), r.Range(0f, 90f), 0f));
			}
			for (int i = 0; i < 6; i++)
			{
				w.Flame(s.At + Round(i / 6f, size * 0.36f, w.Design.Surface * 0.8f), size * 0.5f, Fire, 0.8f);
			}
		}) { Shines = true, Light = (s, w, add) =>
		{
			float size = Mathf.Min(s.Wide * 0.85f, s.High * 0.3f);
			add(s.At + Vector3.up * (size * 2.4f), w.Magic * 1.2f, 26f);
			for (int k = 0; k < 3; k++)
			{
				add(s.At + Round(k / 3f, size * 1.4f, w.Design.Surface + 1.5f), Fire * 1.4f, 26f);
			}
		} };

		/// <summary>One wheel larger than all the others, standing, with smaller ones at work round it.</summary>
		public static readonly AreaPiece GreatGear = new AreaPiece("Great gear", PiecePlace.Middle, (s, w, r) =>
		{
			float wide = Mathf.Min(s.Wide * 1.05f, s.High * 0.36f), up = s.High * 0.5f;
			Vector3 middle = s.At + Vector3.up * up;
			Quaternion stands = s.Turn * Quaternion.Euler(90f, 0f, 0f);
			w.Gear(middle, stands, wide, wide * 0.14f, Mathf.RoundToInt(wide * 6f), Brass, 2);
			w.Gear(middle + s.Turn * new Vector3(0f, 0f, wide * 0.3f), stands, wide * 0.55f, wide * 0.12f, Mathf.RoundToInt(wide * 4f), Rust * 1.7f, 2);
			w.Gear(middle + s.Turn * new Vector3(wide * 0.9f, wide * 0.95f, 0f), stands, wide * 0.32f, wide * 0.12f, Mathf.RoundToInt(wide * 2f), Brass, -6);
			w.Gear(middle + s.Turn * new Vector3(-wide * 1.0f, -wide * 0.86f, 0f), stands, wide * 0.32f, wide * 0.12f, Mathf.RoundToInt(wide * 2f), Brass, -6);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 post = s.At + s.Turn * new Vector3(0f, -1f, side * wide * 0.42f);
				w.Stone.Block(W.Rock, post + Vector3.up * (up * 0.5f), new Vector3(wide * 0.16f, up * 0.5f + wide * 0.12f, wide * 0.09f), s.Turn, 0.1f);
				w.Stone.Block(W.Trim, post + Vector3.up * (up + 0.6f), new Vector3(wide * 0.22f, wide * 0.18f, wide * 0.12f), s.Turn, 0.1f);
			}
			w.Stone.Turned(W.Iron, new[] { middle - s.Turn * Vector3.forward * (wide * 0.62f), middle + s.Turn * Vector3.forward * (wide * 0.62f) }, new[] { wide * 0.08f, wide * 0.08f }, 14);
			w.Lit.Colour = AreaWorks.Of(w.Magic, 2f);
			w.Lit.Hoop(middle + s.Turn * new Vector3(0f, 0f, wide * 0.38f), stands, wide * 0.36f, wide * 0.05f, 0.06f, 40);
		}) { Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * (s.High * 0.5f) + s.Way * s.Wide * 1.3f, w.Magic * 1.3f, 28f) };

		/// <summary>Something that poured from the roof and froze as it fell.</summary>
		public static readonly AreaPiece StillColumn = new AreaPiece("Still column", PiecePlace.Middle, (s, w, r) =>
		{
			float top = s.High + 3f;
			for (int i = 0; i < 16; i++)
			{
				float a = i / 16f, off = s.Wide * (i % 2 == 0 ? 0.36f : 0.5f), wide = s.Wide * r.Range(0.13f, 0.24f);
				var line = new Vector3[14];
				var widths = new float[14];
				float low = i % 4 == 3 ? top * r.Range(0.15f, 0.5f) : 0f;
				for (int k = 0; k < 14; k++)
				{
					float t = k / 13f, y = Mathf.Lerp(top, low, t), waist = 0.62f + 0.75f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.4f);
					line[k] = s.At + Round(a + 0.03f * Mathf.Sin(t * 8f + i), off * waist, y);
					widths[k] = Mathf.Max(0.03f, wide * waist * (1f + 0.22f * Mathf.Sin(t * 17f + i * 1.7f)) * (low > 0f && k == 13 ? 0.05f : 1f));
				}
				w.Clear.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, 0.25f * r.Value()), r.Range(0.6f, 1f), 2f);
				w.Clear.Rod(line, widths, 9);
			}
			w.Lit.Colour = AreaWorks.Of(w.Magic, 1.5f);
			w.Lit.Rod(new[] { s.At, s.At + Vector3.up * top * 0.5f, s.At + Vector3.up * top }, new[] { s.Wide * 0.2f, s.Wide * 0.1f, s.Wide * 0.24f }, 8);
		}) { Stone = false, Shines = true, Light = (s, w, add) =>
		{
			for (float y = 4f; y < s.High; y += 14f)
			{
				add(s.At + Round(y * 0.07f, s.Wide * 1.15f, y), w.Magic * 1.2f, 26f);
			}
		} };

		/// <summary>The queen's own comb: a hanging city of cells round a light.</summary>
		public static readonly AreaPiece Hive = new AreaPiece("Hive", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 0.95f, s.High * 0.26f);
			Vector3 middle = s.At + Vector3.up * (s.High * 0.55f);
			w.Stone.Turned(W.Roof, new[] { new Vector3(middle.x, s.At.y + s.High + 2f, middle.z), middle + Vector3.up * (size * 1.7f), middle + Vector3.up * (size * 0.8f) }, new[] { size * 0.7f, size * 0.24f, size * 0.5f }, 14);
			for (int row = -7; row <= 7; row++)
			{
				float y = row / 7.6f, wide = size * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)) * (y < 0f ? 1f : 0.92f), cell = size * 0.115f;
				int count = Mathf.Max(5, Mathf.RoundToInt(6.283f * wide / (cell * 1.8f)));
				for (int i = 0; i < count; i++)
				{
					float a = (i + (row & 1) * 0.5f) / count;
					Vector3 out_ = (Round(a, Mathf.Sqrt(Mathf.Max(0.02f, 1f - y * y))) + Vector3.up * y).normalized, at = middle + Round(a, wide, y * size * 1.35f);
					float kind = AreaWorks.Noise(i, row + 9, 1, s.Seed);
					w.Dye(new Color(0.44f, 0.25f, 0.07f), 0.7f + 0.5f * kind);
					w.Paint.Rod(new[] { at - out_ * cell, at + out_ * (cell * 0.55f), at + out_ * (cell * 0.6f), at + out_ * (cell * 0.1f) }, new[] { cell * 0.98f, cell * 0.98f, cell * 0.8f, cell * 0.7f }, 6);
					w.Lit.Colour = AreaWorks.Of(Amber, kind > 0.4f ? 1.5f * kind : 0.08f);
					w.Lit.Rod(new[] { at, at + out_ * (cell * 0.25f), at + out_ * (cell * 0.26f) }, new[] { cell * 0.72f, cell * 0.72f, 0.01f }, 6);
				}
			}
			for (int i = 0; i < 12; i++)
			{
				// Honey that drips.
				Vector3 at = middle + Round(i / 12f, size * r.Range(0.2f, 0.7f), -size * r.Range(1.0f, 1.25f));
				float down = r.Range(0.4f, 2.4f) * size * 0.4f;
				w.Clear.Colour = AreaWorks.Of(Amber, 1.4f, 2f);
				w.Clear.Rod(new[] { at, at + Vector3.down * down * 0.7f, at + Vector3.down * down, at + Vector3.down * (down * 1.12f) }, new[] { size * 0.05f, size * 0.014f, size * 0.035f, 0.01f }, 8);
			}
		}) { Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f, s.Wide * 1.35f, s.High * 0.52f), Amber * 1.4f, 28f);
			}
		} };

		/// <summary>A whole keep that hangs from the roof on its own rock.</summary>
		public static readonly AreaPiece Keep = new AreaPiece("Keep", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide, s.High * 0.24f), top = s.High + 1f, down = Mathf.Min(s.High * 0.62f, size * 4.2f);
			Vector3 foot = s.At + Vector3.up * (top - down);
			void Tower(Vector3 at, float wide, float high, float hang)
			{
				w.Stone.Lathe(W.Rock, at - Vector3.up * hang, 10, new[] { new Vector2(0f, 0.05f), new Vector2(hang * 0.5f, wide * 0.55f), new Vector2(hang * 0.92f, wide * 1.15f), new Vector2(hang, wide * 1.15f), new Vector2(hang + 0.3f, wide), new Vector2(hang + high, wide * 0.94f) }, null, 0.55f);
				w.Stone.Lathe(W.Trim, at, 10, new[] { new Vector2(0f, wide * 1.1f), new Vector2(0.2f, wide * 1.24f), new Vector2(0.9f, wide * 1.24f), new Vector2(1f, wide) });
				for (float y = 2.4f; y < high - 1.5f; y += 3.6f)
				{
					for (int k = 0; k < 6; k++)
					{
						if (AreaWorks.Noise(k, (int)y, (int)(at.x * 3f), s.Seed) < 0.4f)
						{
							continue;
						}
						Quaternion round = Quaternion.Euler(0f, 60f * k + 20f, 0f);
						Vector3 on = at + Vector3.up * y + round * Vector3.forward * (wide * 0.95f);
						w.Stone.Block(W.Trim, on, new Vector3(0.42f, 0.9f, 0.14f), round, 0.02f);
						w.Lit.Colour = AreaWorks.Of(Lamplight, 1.9f);
						w.Lit.Block(on + round * Vector3.forward * 0.06f, new Vector3(0.27f, 0.72f, 0.1f), round);
					}
				}
			}
			Tower(foot + Vector3.up * size, size * 0.5f, down - size, size * 1.3f);
			for (int k = 0; k < 5; k++)
			{
				float a = k / 5f + 0.06f, raise = size * r.Range(0.9f, 2f);
				Vector3 at = foot + Round(a, size * 0.92f, raise), next = foot + Round(a + 0.2f, size * 0.92f, raise);
				Tower(at, size * r.Range(0.18f, 0.26f), Mathf.Max(3f, down - raise), size * r.Range(0.4f, 0.8f));
				// The wall between two of them.
				Vector3 way = next - at;
				Quaternion turn = Quaternion.LookRotation(Vector3.Cross(way.normalized, Vector3.up));
				float wall = Mathf.Max(3f, (down - raise) * 0.5f);
				w.Stone.Block(W.Rock, (at + next) * 0.5f + Vector3.up * wall, new Vector3(way.magnitude * 0.5f, wall, size * 0.07f), turn, 0.05f);
				for (int i = -2; i <= 2; i++)
				{
					w.Stone.Block(W.Trim, (at + next) * 0.5f + way.normalized * (way.magnitude * 0.18f * i), new Vector3(way.magnitude * 0.05f, 0.7f, size * 0.09f), turn, 0.03f);
				}
			}
		}) { Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f + 0.1f, s.Wide * 1.6f, s.High * 0.6f), Lamplight * 1.2f, 26f);
			}
		} };
	}
}
