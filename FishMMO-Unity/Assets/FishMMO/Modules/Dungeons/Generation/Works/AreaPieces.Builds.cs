using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// More landmarks: buildings, and what grew as large as one.
	public static partial class AreaPieces
	{
		/// <summary>A ring of pipes, each as wide as a room, that blow steam.</summary>
		public static readonly AreaPiece Organ = new AreaPiece("Organ", PiecePlace.Middle, (s, w, r) =>
		{
			const int Pipes = 15;
			for (int i = 0; i < Pipes; i++)
			{
				if (i == Pipes / 2 || i == Pipes / 2 + 1)
				{
					// Open at the back, where they are lowest: one can walk in between them.
					continue;
				}
				float a = i / (float)Pipes, wave = 0.5f + 0.5f * Mathf.Cos(a * Mathf.PI * 2f), tall = s.High * Mathf.Lerp(0.38f, 0.8f, wave), wide = s.Wide * Mathf.Lerp(0.12f, 0.17f, wave), up = w.Design.Surface;
				Vector3 foot = s.At + s.Turn * Round(a, s.Wide * 0.86f) - Vector3.up;
				w.Stone.Lathe(W.Trim, foot, 16, new[] { new Vector2(0f, wide * 1.5f), new Vector2(up + 1.5f, wide * 1.3f), new Vector2(up + 1.9f, wide * 0.7f), new Vector2(up + 3f, wide * 0.7f) }, (t, turn) => 0.92f + 0.16f * AreaWorks.Noise((int)(turn * 16f), (int)(t * 4f), 3, s.Seed + i));
				w.Dye(i % 3 == 0 ? Rust * 1.6f : Brass, 0.9f, -1f);
				w.Paint.Rod(new[] { foot + Vector3.up * (up + 2.4f), foot + Vector3.up * (up + 5f), foot + Vector3.up * (tall * 0.96f), foot + Vector3.up * (tall * 0.98f), foot + Vector3.up * tall, foot + Vector3.up * (tall - 0.4f) }, new[] { wide * 0.55f, wide, wide, wide * 1.14f, wide * 1.14f, wide * 0.7f }, 18);
				// Its mouth, with the glow of what is boiling inside.
				Vector3 out_ = s.Turn * Round(a), mouth = foot + Vector3.up * (up + 6.4f) + out_ * (wide * 0.9f);
				Quaternion turned = Quaternion.LookRotation(out_);
				w.Lit.Colour = AreaWorks.Of(Fire, 1.3f);
				w.Lit.Block(mouth, new Vector3(wide * 0.45f, 0.5f, wide * 0.16f), turned);
				w.Dye(Brass, 1.2f, -1f);
				w.Paint.Block(mouth + Vector3.up * 0.75f, new Vector3(wide * 0.6f, 0.16f, wide * 0.34f), turned * Quaternion.Euler(24f, 0f, 0f));
				for (int k = 1; k < 5; k++)
				{
					w.Paint.Hoop(foot + Vector3.up * Mathf.Lerp(up + 8f, tall, k / 5f), Quaternion.identity, wide * 1.05f, 0.3f, 0.35f, 18);
				}
				if (i % 2 == 0)
				{
					w.Air.Colour = AreaWorks.Of(new Color(0.85f, 0.9f, 0.92f), 0.7f, 0.4f);
					w.Air.Beam(foot + Vector3.up * tall, foot + Vector3.up * Mathf.Min(s.High + 2f, tall + 16f), wide * 0.7f, wide * 2.2f, 5);
				}
			}
			for (int k = 0; k < 3; k++)
			{
				w.Paint.Still();
				w.Dye(Rust * 1.4f, 1f, -1f);
				w.Paint.Hoop(s.At + Vector3.up * (w.Design.Surface + 4.5f + k * s.High * 0.1f), Quaternion.identity, s.Wide * 0.86f, 0.35f, 0.7f, 45);
			}
		}) { Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f, s.Wide * 1.35f, w.Design.Surface + 6f), Fire * 1.3f, 26f);
			}
		} };

		/// <summary>A round temple with a dome, lit from within, on steps.</summary>
		public static readonly AreaPiece Temple = new AreaPiece("Temple", PiecePlace.Middle, (s, w, r) =>
		{
			float wide = s.Wide * 0.86f, up = w.Design.Surface, tall = Mathf.Min(s.High * 0.46f, wide * 1.9f);
			Vector3 foot = s.At - Vector3.up;
			w.Stone.Lathe(W.Trim, foot, 28, new[] { new Vector2(0f, wide * 1.2f), new Vector2(up + 1.4f, wide * 1.2f), new Vector2(up + 1.4f, wide * 1.12f), new Vector2(up + 1.8f, wide * 1.12f), new Vector2(up + 1.8f, wide * 1.04f), new Vector2(up + 2.2f, wide * 1.04f), new Vector2(up + 2.2f, 0.05f) });
			Vector3 floor = foot + Vector3.up * (up + 2.2f);
			const int Posts = 14;
			for (int i = 0; i < Posts; i++)
			{
				Vector3 at = floor + Round(i / (float)Posts, wide * 0.88f);
				float post = wide * 0.062f;
				w.Stone.Lathe(W.Trim, at, 12, new[] { new Vector2(0f, post * 1.6f), new Vector2(post, post * 1.6f), new Vector2(post * 1.3f, post * 1.05f), new Vector2(tall * 0.5f, post), new Vector2(tall * 0.93f, post * 0.84f), new Vector2(tall * 0.96f, post * 1.5f), new Vector2(tall, post * 1.7f) }, (t, a) => t > 0.05f && t < 0.93f ? 0.96f + 0.05f * Mathf.Cos(a * Mathf.PI * 24f) : 1f);
			}
			w.Stone.Lathe(W.Trim, floor + Vector3.up * tall, 28, new[] { new Vector2(0f, wide * 0.74f), new Vector2(0f, wide), new Vector2(wide * 0.05f, wide), new Vector2(wide * 0.06f, wide * 0.95f), new Vector2(wide * 0.15f, wide * 0.95f), new Vector2(wide * 0.16f, wide * 1.05f), new Vector2(wide * 0.2f, wide * 1.05f), new Vector2(wide * 0.21f, wide * 0.8f) });
			var dome = new Vector2[10];
			for (int k = 0; k < 10; k++)
			{
				float a = k / 9f * Mathf.PI * 0.5f;
				dome[k] = new Vector2(wide * (0.2f + 0.66f * Mathf.Sin(a)), Mathf.Max(0.05f, wide * 0.82f * Mathf.Cos(a)));
			}
			w.Stone.Lathe(W.Roof, floor + Vector3.up * tall, 28, dome);
			// The room inside, and its light between the pillars.
			w.Stone.Lathe(W.Rock, floor, 20, new[] { new Vector2(0f, wide * 0.52f), new Vector2(tall, wide * 0.52f) });
			for (int k = 0; k < 7; k++)
			{
				Quaternion turn = Quaternion.Euler(0f, 360f * k / 7f, 0f);
				w.Lit.Colour = AreaWorks.Of(w.Magic, 1.6f);
				w.Lit.Block(floor + turn * new Vector3(0f, tall * 0.4f, wide * 0.51f), new Vector3(wide * 0.07f, tall * 0.34f, wide * 0.03f), turn);
			}
			Vector3 crown = floor + Vector3.up * (tall + wide * 0.86f);
			w.Lit.Colour = AreaWorks.Of(w.Magic, 2.6f);
			w.Lit.Ball(crown + Vector3.up * (wide * 0.1f), wide * 0.09f, 12);
			w.Air.Colour = AreaWorks.Of(w.Magic, 1f, 0.35f);
			w.Air.Beam(crown, crown + Vector3.up * Mathf.Max(6f, s.High - tall - wide), wide * 0.09f, wide * 0.3f, 4);
		}) { Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 5; k++)
			{
				add(s.At + Round(k * 0.2f, s.Wide * 0.72f, w.Design.Surface + 4f), w.Magic * 1.2f, 22f);
			}
		} };

		/// <summary>One paper lantern the size of a house, with small ones round it.</summary>
		public static readonly AreaPiece GreatLantern = new AreaPiece("Great lantern", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 0.72f, s.High * 0.17f);
			Vector3 middle = s.At + Vector3.up * (s.High * 0.52f), top = new Vector3(s.At.x, s.At.y + s.High + 2f, s.At.z);
			void Lamp(Vector3 at, float big, Color colour, float bright, int sides)
			{
				var line = new Vector3[11];
				var widths = new float[11];
				for (int k = 0; k < 11; k++)
				{
					float y = k / 5f - 1f;
					line[k] = at + Vector3.up * (y * big * 0.95f);
					widths[k] = big * (0.36f + 0.64f * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y))) * (k % 2 == 0 ? 0.965f : 1f);
				}
				w.Lit.Colour = AreaWorks.Of(colour, bright);
				w.Lit.Rod(line, widths, sides);
				w.Dye(Rust, 0.9f, 0f);
				for (int k = 1; k < 10; k += big > 1f ? 1 : 4)
				{
					w.Paint.Hoop(line[k], Quaternion.identity, widths[k] * 1.012f, big * 0.02f, big * 0.018f, sides);
				}
				w.Paint.Rod(new[] { line[10] - Vector3.up * big * 0.02f, line[10] + Vector3.up * big * 0.1f, line[10] + Vector3.up * big * 0.12f }, new[] { big * 0.4f, big * 0.4f, 0.02f }, sides);
				w.Paint.Rod(new[] { line[0] + Vector3.up * big * 0.02f, line[0] - Vector3.up * big * 0.08f, line[0] - Vector3.up * big * 0.8f }, new[] { big * 0.4f, big * 0.38f, 0.02f }, sides);
			}
			w.Chain(top, top.y - middle.y - size, 1.2f, true);
			Lamp(middle, size, new Color(1f, 0.42f, 0.13f), 1.25f, 26);
			for (int k = 0; k < 22; k++)
			{
				float a = k * 0.382f, off = size * r.Range(1.35f, 2.1f), y = size * r.Range(-1.6f, 1.6f);
				Vector3 at = middle + Round(a, off, y);
				w.Dye(Hemp, 1f, 0f);
				w.Paint.Rod(AreaWorks.Sagging(middle + Vector3.up * size * 1.1f, at + Vector3.up * size * 0.1f, size * 0.12f, 5), AreaWorks.Even(6, 0.03f), 3);
				Lamp(at, size * r.Range(0.07f, 0.13f), k % 3 == 0 ? new Color(1f, 0.25f, 0.12f) : Lamplight, 1.9f, 10);
			}
		}) { Stone = false, Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 5; k++)
			{
				add(s.At + Round(k * 0.2f, s.Wide * 1.3f, s.High * (0.36f + 0.08f * k)), Lamplight * 1.6f, 34f);
			}
		} };

		/// <summary>A ship wedged between the walls, high over the depth, iced in.</summary>
		public static readonly AreaPiece WedgedShip = new AreaPiece("Wedged ship", PiecePlace.Middle, (s, w, r) =>
		{
			float half = Mathf.Min(s.Wide * 1.35f, s.High * 0.3f);
			Vector3 at = s.At + Vector3.up * (s.High * 0.5f);
			Hull(s, w, r, at, half, 13f, true);
			for (int i = 0; i < 26; i++)
			{
				float along = r.Range(-0.9f, 0.9f), hand = r.Range(-1f, 1f), long_ = half * r.Range(0.08f, 0.38f);
				Vector3 on = at + s.Turn * new Vector3(hand * half * 0.27f, half * 0.1f * Mathf.Abs(hand), along * half);
				w.Clear.Colour = AreaWorks.Of(w.Magic, r.Range(0.4f, 0.8f), 2f);
				w.Clear.Rod(new[] { on + Vector3.up * 0.4f, on - Vector3.up * (long_ * 0.4f), on - Vector3.up * long_ }, new[] { half * 0.03f, half * 0.017f, 0.01f }, 6);
			}
			// The ice that holds it.
			for (int k = 0; k < 7; k++)
			{
				float a = k / 7f;
				w.Cluster(at + s.Turn * new Vector3(Mathf.Cos(a * 6.283f) * half * 0.3f, -half * 0.1f, Mathf.Sin(a * 6.283f) * half * 0.9f), s.Turn * Round(a, 1f, -0.5f), half * 0.35f, 1f, r, 5);
			}
		}) { Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 3; k++)
			{
				add(s.At + Round(k / 3f, s.Wide, s.High * 0.5f - 3f), w.Magic * 1.1f, 26f);
			}
		} };

		private static void Cap(AreaWorks w, DungeonRandom r, Vector3 foot, float high, float cap, Vector3 bend, int seed)
		{
			var line = new Vector3[9];
			var widths = new float[9];
			for (int k = 0; k < 9; k++)
			{
				float t = k / 8f;
				line[k] = foot + Vector3.up * (high * t) + bend * (t * t);
				widths[k] = cap * (0.15f + 0.14f * Mathf.Pow(1f - t, 5f) + 0.05f * Mathf.Pow(t, 6f));
			}
			w.Stone.Turned(W.Trim, line, widths, 18, (t, a) => 1f + 0.05f * Mathf.Sin(a * 6.283f * 9f + t * 3f));
			Vector3 head = line[8];
			w.Stone.Lathe(W.Trim, line[6], 18, new[] { new Vector2(0f, cap * 0.18f), new Vector2(-cap * 0.09f, cap * 0.34f), new Vector2(-cap * 0.08f, cap * 0.35f), new Vector2(cap * 0.02f, cap * 0.18f) });
			w.Stone.Lathe(W.Roof, head - Vector3.up * (cap * 0.2f), 34, new[] { new Vector2(0f, cap * 0.97f), new Vector2(cap * 0.05f, cap * 1.02f), new Vector2(cap * 0.16f, cap * 0.98f), new Vector2(cap * 0.32f, cap * 0.8f), new Vector2(cap * 0.46f, cap * 0.52f), new Vector2(cap * 0.53f, cap * 0.24f), new Vector2(cap * 0.545f, 0.02f) }, (t, a) => 0.96f + 0.08f * AreaWorks.Noise((int)(a * 17f), 1, 2, seed), 1f);
			w.Lit.Colour = AreaWorks.Of(w.Magic, 0.95f);
			int gills = cap > 6f ? 54 : 24;
			for (int g = 0; g < gills; g++)
			{
				Vector3 out_ = Round(g / (float)gills), side = new Vector3(-out_.z, 0f, out_.x) * (cap * 1.6f / gills);
				w.Lit.Four(head + out_ * (cap * 0.2f) - side * 0.3f, head + out_ * (cap * 0.95f) - side - Vector3.up * (cap * 0.2f), head + out_ * (cap * 0.95f) + side - Vector3.up * (cap * 0.2f), head + out_ * (cap * 0.2f) + side * 0.3f, head + Vector3.up * cap, 1.2f, 0.3f);
			}
			for (int k = 0; k < (cap > 6f ? 26 : 9); k++)
			{
				float a = r.Value(), t = r.Range(0.25f, 0.9f);
				w.Lit.Colour = AreaWorks.Of(w.Magic, r.Range(0.5f, 1.4f));
				w.Lit.Ball(head + Round(a, cap * t, cap * (0.33f - 0.34f * t * t)), cap * r.Range(0.015f, 0.05f), 8);
			}
		}

		/// <summary>Mushrooms as tall as towers, from the bottom up.</summary>
		public static readonly AreaPiece TallCaps = new AreaPiece("Tall caps", PiecePlace.Open, (s, w, r) =>
		{
			Cap(w, r, s.At - Vector3.up * 0.6f, s.High, Mathf.Min(s.High * r.Range(0.26f, 0.42f), 6.4f * s.Wide), Round(r.Value(), s.High * 0.09f), s.Seed);
			for (int k = r.Range(1, 3); k > 0; k--)
			{
				float part = r.Range(0.18f, 0.5f), a = r.Value();
				Cap(w, r, s.At + Round(a, 1.2f + s.High * 0.06f) - Vector3.up * 0.6f, s.High * part, s.High * part * r.Range(0.3f, 0.45f), Round(a, s.High * 0.08f), s.Seed + k);
			}
		}) { Shines = true, Share = 0.045f, Storeys = 2, Round = 0, Least = 9f, Most = 46f, Light = (s, w, add) => add(s.At + Vector3.up * (s.High * 0.82f) + s.Way * Mathf.Min(s.High * 0.3f, 6f), w.Magic * 1.2f, 24f) };

		/// <summary>Mushrooms at the corners of the walks, a house high.</summary>
		public static readonly AreaPiece Caps = new AreaPiece("Caps", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At);
			float high = r.Range(2.6f, 6.5f) * s.Wide;
			Cap(w, r, at - Vector3.up * 0.2f, high, high * r.Range(0.3f, 0.46f), s.Way * -high * 0.12f, s.Seed);
			for (int k = r.Range(1, 4); k > 0; k--)
			{
				float part = r.Range(0.14f, 0.4f), a = r.Value();
				Cap(w, r, w.Lies(at + Round(a, 0.5f + high * 0.07f)) - Vector3.up * 0.1f, high * part, high * part * r.Range(0.35f, 0.55f), Round(a, high * 0.05f), s.Seed + k);
			}
			w.Stone.Stop(at, high * 0.8f, high * 0.07f + 0.15f);
		}) { Shines = true, Stops = true, Share = 0.10f, Apart = 6f, Light = (s, w, add) => add(s.At + Vector3.up * 3.2f, w.Magic * 0.9f, 14f) };

		/// <summary>The oldest mushroom, as tall as a cathedral.</summary>
		public static readonly AreaPiece GreatCap = new AreaPiece("Great cap", PiecePlace.Middle, (s, w, r) =>
		{
			float tall = s.High * 0.74f, wide = Mathf.Min(s.Wide * 1.5f, tall * 0.42f);
			Cap(w, r, s.At - Vector3.up, tall, wide, Round(r.Value(), wide * 0.2f), s.Seed);
			for (int k = 0; k < 4; k++)
			{
				float part = r.Range(0.22f, 0.5f), a = k * 0.25f + r.Range(-0.05f, 0.05f);
				Cap(w, r, s.At + Round(a, s.Wide * 0.62f) - Vector3.up, tall * part, wide * part * 0.72f, Round(a, wide * 0.3f), s.Seed + k * 5);
			}
		}) { Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f + 0.1f, s.Wide * 1.1f, s.High * 0.6f), w.Magic * 1.3f, 34f);
			}
		} };

		/// <summary>The one who spun it all, at the hub of her web.</summary>
		public static readonly AreaPiece Weaver = new AreaPiece("Weaver", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 0.34f, s.High * 0.09f), reach = s.Wide * 1.9f;
			Vector3 hub = s.At + Vector3.up * (s.High * 0.5f), body = hub + Vector3.up * (size * 1.15f);
			const int Spokes = 18;
			w.Dye(Silk, 1f, 0.03f);
			for (int k = 0; k < Spokes; k++)
			{
				float a = k / (float)Spokes;
				w.Paint.Rod(AreaWorks.Sagging(hub, hub + Round(a, reach, size * r.Range(0.2f, 1.6f)), size * 0.35f, 6), AreaWorks.Even(7, 0.05f), 3);
			}
			for (int ring = 1; ring < 15; ring++)
			{
				float t = ring / 15f;
				for (int k = 0; k < Spokes; k++)
				{
					if (AreaWorks.Noise(ring, k, 2, s.Seed) < 0.1f)
					{
						continue;
					}
					Vector3 At(int n) => hub + Round(n / (float)Spokes, reach * t, -size * 1.4f * t * (1f - t) + size * 0.8f * t);
					w.Paint.Rod(AreaWorks.Sagging(At(k), At(k + 1), reach * t * 0.03f, 2), AreaWorks.Even(3, 0.025f), 3);
				}
			}
			Color dark = new Color(0.035f, 0.03f, 0.04f);
			Quaternion turn = s.Turn;
			w.Dye(dark, 1f, 0f);
			void Lump(Vector3 off, float big, float long_)
			{
				Vector3 at = body + turn * (off * size);
				w.Paint.Rod(new[] { at - turn * Vector3.forward * big * long_, at - turn * Vector3.forward * big * long_ * 0.7f, at - turn * Vector3.forward * big * long_ * 0.2f, at + turn * Vector3.forward * big * long_ * 0.35f, at + turn * Vector3.forward * big * long_ * 0.8f, at + turn * Vector3.forward * big * long_ }, new[] { 0.02f, big * 0.62f, big, big * 0.95f, big * 0.55f, 0.02f }, 18);
			}
			Lump(new Vector3(0f, 0.35f, -1.35f), size * 1.05f, 1.25f);
			Lump(new Vector3(0f, 0f, 0.35f), size * 0.62f, 1.1f);
			Lump(new Vector3(0f, -0.05f, 1.15f), size * 0.36f, 1.1f);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int k = 0; k < 4; k++)
				{
					float a = 38f + 36f * k;
					Vector3 way = turn * Quaternion.Euler(0f, side * a, 0f) * Vector3.forward, from = body + way * size * 0.5f;
					w.Dye(dark, 1.2f, 0f);
					w.Paint.Rod(new[] { from, from + way * size * 1.0f + Vector3.up * size * 0.95f, from + way * size * 2.2f + Vector3.up * size * 0.5f, new Vector3(from.x, hub.y, from.z) + way * size * 3.1f + Vector3.up * 0.1f }, new[] { size * 0.12f, size * 0.105f, size * 0.07f, size * 0.02f }, 7);
				}
				for (int k = 0; k < 3; k++)
				{
					w.Lit.Colour = AreaWorks.Of(new Color(1f, 0.12f, 0.07f), 2.4f);
					w.Lit.Ball(body + turn * new Vector3(side * (0.09f + 0.07f * k), 0.12f + 0.07f * k, 1.5f - 0.07f * k) * size, size * 0.045f, 8);
				}
				w.Dye(AreaWorks.Ivory, 0.4f, 0f);
				w.Paint.Rod(new[] { body + turn * new Vector3(side * 0.12f, -0.1f, 1.45f) * size, body + turn * new Vector3(side * 0.16f, -0.4f, 1.62f) * size, body + turn * new Vector3(side * 0.05f, -0.68f, 1.5f) * size }, new[] { size * 0.08f, size * 0.06f, 0.01f }, 7);
			}
			// Her mark.
			w.Lit.Colour = AreaWorks.Of(w.Magic, 1.2f);
			w.Lit.Crystal(body + turn * new Vector3(0f, 1.36f, -1.5f) * size, turn * new Vector3(0f, 0.1f, -1f), size * 0.8f, size * 0.17f, 0f, 4);
		}) { Stone = false, Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f, s.Wide * 1.3f, s.High * (k % 2 == 0 ? 0.58f : 0.42f)), w.Magic * 1.2f, 28f);
			}
		} };

		/// <summary>Rings of candles under a crown of salt.</summary>
		public static readonly AreaPiece Chandelier = new AreaPiece("Chandelier", PiecePlace.Middle, (s, w, r) =>
		{
			float size = Mathf.Min(s.Wide * 1.1f, s.High * 0.24f);
			Vector3 hub = s.At + Vector3.up * (s.High * 0.56f), top = new Vector3(s.At.x, s.At.y + s.High + 2f, s.At.z);
			w.Chain(top, top.y - hub.y - size * 0.8f, 1.1f, true);
			for (int tier = 0; tier < 4; tier++)
			{
				float wide = size * (1f - 0.24f * tier), y = size * (0.3f * tier - 0.25f);
				int arms = 20 - tier * 4;
				Vector3 middle = hub + Vector3.up * y;
				w.Dye(Brass, 0.8f, -1f);
				w.Paint.Hoop(middle, Quaternion.identity, wide, 0.22f, 0.3f, 48);
				for (int k = 0; k < arms; k++)
				{
					float a = (k + 0.5f * (tier & 1)) / arms;
					Vector3 at = middle + Round(a, wide);
					if (k % 4 == 0)
					{
						w.Dye(Rust, 1.3f, -1f);
						w.Paint.Rod(new[] { at, hub + Vector3.up * (size * 0.9f) }, new[] { 0.05f, 0.05f }, 4);
					}
					w.Dye(AreaWorks.Wax, 1f, 0f);
					w.Paint.Rod(new[] { at, at + Vector3.up * 0.9f, at + Vector3.up * 0.92f }, new[] { 0.14f, 0.11f, 0.01f }, 6);
					w.Lit.Colour = AreaWorks.Of(Fire, 3.4f);
					w.Lit.Rod(new[] { at + Vector3.up * 0.9f, at + Vector3.up * 1.05f, at + Vector3.up * 1.4f }, new[] { 0.03f, 0.09f, 0.005f }, 5);
					float drop = size * r.Range(0.1f, 0.3f);
					w.Clear.Colour = AreaWorks.Of(w.Magic, r.Range(0.3f, 0.6f), 1.2f);
					w.Clear.Crystal(at - Vector3.up * 0.15f, Vector3.down, drop, drop * 0.16f, a * 90f, 6);
				}
			}
			for (int k = 0; k < 9; k++)
			{
				float drop = size * r.Range(0.35f, 0.8f);
				w.Clear.Colour = AreaWorks.Of(w.Magic, r.Range(0.35f, 0.6f), 1.2f);
				w.Clear.Crystal(hub + Round(k / 8f, k == 8 ? 0f : size * 0.3f, -size * 0.1f), Vector3.down, k == 8 ? size : drop, size * 0.07f, k * 20f, 6);
			}
		}) { Stone = false, Shines = true, Hangs = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 5; k++)
			{
				add(s.At + Round(k * 0.2f, s.Wide, s.High * 0.52f), Fire * 1.5f, 34f);
			}
		} };

		/// <summary>The mother of a wood that turned to stone, opal where she broke.</summary>
		public static readonly AreaPiece StoneMother = new AreaPiece("Stone mother", PiecePlace.Middle, (s, w, r) =>
		{
			float high = s.High * 0.88f, wide = Mathf.Min(s.Wide * 0.42f, high * 0.13f);
			var line = new Vector3[10];
			var widths = new float[10];
			for (int k = 0; k < 10; k++)
			{
				float t = k / 9f;
				line[k] = s.At + Vector3.up * (high * 0.7f * t - 1f) + new Vector3(Mathf.Sin(t * 4f + s.Seed), 0f, Mathf.Cos(t * 3f + s.Seed)) * (wide * 0.5f * t);
				widths[k] = wide * (1f - 0.5f * t + 1.0f * Mathf.Pow(1f - t, 7f));
			}
			w.Stone.Turned(W.Rock, line, widths, 26, (t, a) => 1f + 0.13f * Mathf.Sin(a * 6.283f * 9f + t * 5f) + 0.07f * AreaWorks.Noise((int)(a * 26f), (int)(t * 12f), 2, s.Seed), 0.55f);
			for (int k = 0; k < 9; k++)
			{
				float a = k / 9f + r.Range(-0.03f, 0.03f);
				w.Branch(W.Rock, line[1], (Round(a) + Vector3.down * 0.25f).normalized, s.Wide * 1.1f, wide * 0.5f, r, 1, Vector3.down * 0.6f, 0.2f);
			}
			for (int k = 0; k < 13; k++)
			{
				float t = r.Range(0.5f, 1f);
				Vector3 from = Vector3.Lerp(line[4], line[9], (t - 0.5f) * 2f);
				w.Branch(W.Rock, from, (Round(k * 0.382f) + Vector3.up * r.Range(0.2f, 0.9f)).normalized, high * r.Range(0.22f, 0.36f), wide * 0.42f, r, 2, Vector3.up * 0.45f, 0.2f);
			}
			for (int k = 0; k < 6; k++)
			{
				float t = r.Range(0.1f, 0.8f), a = k / 6f;
				int at = Mathf.Clamp((int)(t * 9f), 0, 8);
				w.Cluster(line[at] + Round(a, widths[at] * 0.9f), Round(a, 1f, 0.5f), wide * 0.9f, 1.6f, r, 8);
			}
		}) { Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 4; k++)
			{
				add(s.At + Round(k * 0.25f, s.Wide * 0.95f, s.High * (0.15f + 0.14f * k)), w.Magic * 1.2f, 26f);
			}
		} };
	}
}
