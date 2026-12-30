using System.Collections.Generic;
using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The pieces any great area can use. What is in the rock and what is made is here; what lives is in AreaPieces.Living.cs, landmarks in AreaPieces.Marks.cs.</summary>
	public static partial class AreaPieces
	{
		private static readonly Color Fire = new Color(1f, 0.52f, 0.17f), Lamplight = new Color(1f, 0.66f, 0.32f), Hemp = new Color(0.30f, 0.21f, 0.11f), Plank = new Color(0.20f, 0.12f, 0.065f), Brass = new Color(0.62f, 0.40f, 0.14f), Rust = new Color(0.24f, 0.11f, 0.06f), Paper = new Color(0.66f, 0.58f, 0.42f);

		private static Vector3 Round(float turns, float out_ = 1f, float up = 0f) => new Vector3(Mathf.Cos(turns * Mathf.PI * 2f) * out_, up, Mathf.Sin(turns * Mathf.PI * 2f) * out_);

		// ── Machines ──────────────────────────────────────────────────

		/// <summary>A shaft from the depth to the roof with wheels on it that turn against each other.</summary>
		public static readonly AreaPiece Gears = new AreaPiece("Gears", PiecePlace.Open, (s, w, r) =>
		{
			float wide = r.Range(2.2f, 3.4f) * s.Wide;
			w.Stone.Post(W.Iron, s.At - Vector3.up, s.High + 1f, wide * 0.13f, 10, 0f, 1f, 0f, 0.7f);
			int speed = r.Range(2, 5);
			for (float y = r.Range(3f, 6f); y < s.High; y += r.Range(5f, 9f) * s.Wide)
			{
				float size = wide * r.Range(0.6f, 1.15f), thick = r.Range(0.4f, 0.8f) * s.Wide;
				Vector3 at = s.At + Vector3.up * y;
				w.Gear(at, Quaternion.identity, size, thick, Mathf.RoundToInt(size * 7f), r.Chance(0.5f) ? Brass : Rust * 1.5f, speed);
				w.Stone.Lathe(W.Iron, at - Vector3.up * (thick * 1.1f), 10, new[] { new Vector2(0f, wide * 0.16f), new Vector2(thick * 0.2f, wide * 0.22f), new Vector2(thick * 2f, wide * 0.22f), new Vector2(thick * 2.2f, wide * 0.16f) });
				if (r.Chance(0.75f))
				{
					// The next one, whose teeth sit between its own, on a short axle of its own.
					float other = size * r.Range(0.4f, 0.7f);
					Vector3 beside = at + Round(r.Value(), size + other * 0.98f);
					w.Gear(beside, Quaternion.Euler(0f, 9f, 0f), other, thick * 0.9f, Mathf.RoundToInt(other * 7f), Brass, -Mathf.RoundToInt(speed * size / other));
					w.Stone.Post(W.Iron, beside - Vector3.up * thick * 2.2f, thick * 4.4f, other * 0.12f, 8, 0f);
				}
				speed = -speed;
			}
		}) { Shines = true, Share = 0.016f, Storeys = 4, Round = 1, Least = 14f, Most = 60f };

		/// <summary>Pipes up a cliff, as of an organ, some of them breathing out.</summary>
		public static readonly AreaPiece Pipes = new AreaPiece("Pipes", PiecePlace.Wall, (s, w, r) =>
		{
			float top = s.High * r.Range(0.5f, 0.95f);
			int count = w.Stone.Far ? 4 : 7;
			for (int i = 0; i < count; i++)
			{
				float along = Mathf.Lerp(-2.1f, 2.1f, i / (count - 1f)), wide = (0.22f + 0.13f * AreaWorks.Noise(i, 1, 0, s.Seed)) * s.Wide, up = s.Walked ? 3.4f + s.Lift : -0.4f, high = top * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(i * 0.8f + s.Seed % 7)));
				if (high - up < 2f)
				{
					continue;
				}
				Vector3 foot = w.OnCliff(s, along, up, Mathf.Max(w.Depth(s, along, Mathf.Max(1f, up)), w.Depth(s, along, high)) + wide * 0.7f);
				w.Stone.Lathe((i & 1) == 0 ? W.Trim : W.Iron, foot, 10, new[] { new Vector2(0f, wide * 0.7f), new Vector2(0.5f, wide), new Vector2(high - up - 0.6f, wide), new Vector2(high - up - 0.5f, wide * 1.2f), new Vector2(high - up, wide * 1.2f), new Vector2(high - up, wide * 0.8f), new Vector2(high - up - 0.4f, wide * 0.7f) });
				for (float y = 2.5f; y < high - up - 1f && !w.Stone.Far; y += 3.2f)
				{
					w.Stone.Lathe(W.Iron, foot + Vector3.up * y, 10, new[] { new Vector2(0f, wide), new Vector2(0.03f, wide * 1.14f), new Vector2(0.18f, wide * 1.14f), new Vector2(0.21f, wide) });
				}
				if (r.Chance(0.12f))
				{
					w.Air.Colour = AreaWorks.Of(Color.Lerp(new Color(0.6f, 0.63f, 0.66f), w.Design.Air.Haze, 0.5f), 0.6f, 0.3f);
					w.Air.Beam(foot + Vector3.up * (high - up), foot + Vector3.up * (high - up + r.Range(3f, 7f)) + s.Way * 0.8f, wide * 0.8f, wide * 3.4f, 4);
				}
			}
		}) { Shines = true, Share = 0.5f, Groves = true, Cliff = 2, Apart = 2f };

		/// <summary>A wind that carries one up: rings of mist that turn in it, and what it has picked up.</summary>
		public static readonly AreaPiece Updraft = new AreaPiece("Updraft", PiecePlace.Open, (s, w, r) =>
		{
			Color pale = Color.Lerp(new Color(0.82f, 0.88f, 0.94f), w.Magic, 0.3f);
			w.Air.Colour = AreaWorks.Of(pale, 0.6f, 0.11f);
			w.Air.Beam(s.At - Vector3.up * 2f, s.At + Vector3.up * (s.High + 2f), s.Wide * 0.7f, s.Wide * 1.05f, 6);
			// Strands that wind round it, some one way and some the other.
			int strands = w.Stone.Far ? 3 : 6;
			for (int i = 0; i < strands; i++)
			{
				float off = s.Wide * r.Range(0.55f, 0.95f), from = r.Range(0f, 0.25f) * s.High, to = s.High * r.Range(0.75f, 1f), turns = (to - from) / r.Range(7f, 11f), start = r.Range(0f, 6.28f);
				int steps = Mathf.Clamp((int)((to - from) / 1.4f), 6, 40);
				w.Air.Pivot = new Vector4(s.At.x, s.At.y, s.At.z, r.Range(14, 24));
				w.Air.Axis = new Vector4(0f, 1f, 0f, 0f);
				w.Air.Colour = AreaWorks.Of(pale, 0.95f, r.Range(0.16f, 0.3f));
				Vector3 last = default;
				for (int k = 0; k <= steps; k++)
				{
					float t = k / (float)steps, a = start + t * turns * 6.28f;
					Vector3 at = s.At + new Vector3(Mathf.Cos(a) * off, Mathf.Lerp(from, to, t), Mathf.Sin(a) * off);
					if (k > 0)
					{
						w.Air.Beam(last, at, 0.09f + 0.16f * Mathf.Sin((t - 0.5f / steps) * Mathf.PI), 0.09f + 0.16f * Mathf.Sin(t * Mathf.PI), 2);
					}
					last = at;
				}
			}
			w.Air.Still();
			// Leaves, or whatever lies about, on their way up.
			w.Dye(w.Design.Leaf);
			for (int i = w.Stone.Far ? 0 : (int)(s.High * 1.6f); i > 0; i--)
			{
				float a = r.Range(0f, 6.28f), off = s.Wide * r.Range(0.2f, 0.95f), size = r.Range(0.04f, 0.1f);
				Vector3 at = s.At + new Vector3(Mathf.Cos(a) * off, r.Range(0f, s.High), Mathf.Sin(a) * off);
				w.Paint.Pivot = new Vector4(s.At.x, s.At.y, s.At.z, r.Range(16, 26));
				w.Paint.Axis = new Vector4(0f, 1f, 0f, r.Range(0.4f, 1.6f));
				w.Paint.Rod(new[] { at, at + new Vector3(size, size * 0.6f, 0f), at + new Vector3(size * 2f, 0f, size) }, new[] { 0.004f, size * 0.4f, 0.004f }, 3);
			}
			w.Paint.Still();
		}) { Stone = false, Shines = true, Passes = true };

		/// <summary>Steam that rises out of what lies below.</summary>
		public static readonly AreaPiece Vents = new AreaPiece("Vents", PiecePlace.Open, (s, w, r) =>
		{
			float wide = r.Range(0.8f, 1.5f) * s.Wide, high = r.Range(1.6f, 3.4f) * s.Wide + w.Design.Surface;
			w.Stone.Lathe(W.Rock, s.At - Vector3.up * 0.5f, 12, new[] { new Vector2(0f, wide * 2.3f), new Vector2(high * 0.3f, wide * 1.6f), new Vector2(high * 0.8f, wide), new Vector2(high, wide * 0.85f), new Vector2(high - 0.1f, wide * 0.55f), new Vector2(high - 1.2f, wide * 0.4f) }, (t, a) => 0.84f + 0.32f * AreaWorks.Noise((int)(a * 12f), (int)(t * 5f), 1, s.Seed));
			Vector3 lip = s.At + Vector3.up * (high - 0.6f);
			w.Air.Colour = AreaWorks.Of(Color.Lerp(new Color(0.8f, 0.85f, 0.9f), w.Design.Air.Mist, 0.5f), 0.65f, 0.36f);
			w.Air.Beam(lip, lip + Vector3.up * Mathf.Min(s.High, r.Range(9f, 22f)), wide * 0.6f, wide * r.Range(2.2f, 3.4f), 6);
		}) { Shines = true, Share = 0.03f, Storeys = 2, Least = 8f, Most = 30f };

		// ── People's things ───────────────────────────────────────────

		/// <summary>A line of lanterns from cliff to cliff.</summary>
		public static readonly AreaPiece Lanterns = new AreaPiece("Lanterns", PiecePlace.Span, (s, w, r) =>
		{
			Vector3[] line = AreaWorks.Sagging(s.At, s.To, s.High * 0.055f, Mathf.Clamp((int)(s.High / 2.2f), 6, 26));
			w.Dye(Hemp);
			w.Paint.Rod(line, AreaWorks.Even(line.Length, 0.028f), 4);
			for (int i = 1; i < line.Length - 1; i++)
			{
				float size = r.Range(0.17f, 0.30f) * s.Wide, hue = r.Value();
				Color own = hue < 0.55f ? Lamplight : hue < 0.75f ? new Color(1f, 0.30f, 0.16f) : hue < 0.9f ? new Color(0.45f, 0.9f, 0.55f) : new Color(0.5f, 0.7f, 1f);
				Vector3 at = line[i] + Vector3.down * (size * 1.5f + 0.1f);
				w.Dye(Hemp);
				w.Paint.Rod(new[] { line[i], at + Vector3.up * size }, new[] { 0.012f, 0.012f }, 3);
				w.Lit.Colour = AreaWorks.Of(own, 1.9f);
				w.Lit.Rod(new[] { at + Vector3.up * size, at + Vector3.up * (size * 0.7f), at, at - Vector3.up * (size * 0.7f), at - Vector3.up * size }, new[] { size * 0.35f, size * 0.8f, size, size * 0.8f, size * 0.35f }, 8);
				w.Dye(Rust, 1.2f, -1f);
				w.Paint.Rod(new[] { at + Vector3.up * size * 1.12f, at + Vector3.up * size * 0.97f }, new[] { size * 0.2f, size * 0.42f }, 8);
			}
		}) { Stone = false, Shines = true, Share = 0.07f, Apart = 11f, Light = (s, w, add) =>
		{
			for (int i = 1; i < 4; i++)
			{
				add(Vector3.Lerp(s.At, s.To, i * 0.25f) + Vector3.down * (s.High * 0.05f + 1f), Lamplight * 0.9f, 15f);
			}
		} };

		/// <summary>Small cloths on a line from cliff to cliff.</summary>
		public static readonly AreaPiece Pennants = new AreaPiece("Pennants", PiecePlace.Span, (s, w, r) =>
		{
			Vector3[] line = AreaWorks.Sagging(s.At, s.To, s.High * 0.045f, Mathf.Clamp((int)(s.High / 1.1f), 8, 50));
			w.Dye(Hemp);
			w.Paint.Rod(line, AreaWorks.Even(line.Length, 0.022f), 3);
			Vector3 way = (s.To - s.At).normalized, side = Vector3.Cross(Vector3.up, way).normalized;
			for (int i = 1; i < line.Length - 1; i++)
			{
				float hue = r.Value(), size = 0.42f * s.Wide;
				Color own = hue < 0.4f ? w.Design.Cloth : hue < 0.7f ? AreaWorks.Golden : hue < 0.85f ? Paper : new Color(w.Design.Cloth.b, w.Design.Cloth.r, w.Design.Cloth.g);
				Vector3 a = line[i] - way * (size * 0.5f), b = line[i] + way * (size * 0.5f), tip = line[i] + Vector3.down * (size * r.Range(1.3f, 1.9f));
				w.Dye(own, 1f, 0f);
				int first = w.Paint.Point(a, side, Vector2.zero);
				w.Paint.Point(b, side, Vector2.right);
				w.Dye(own, 0.8f, 0.16f);
				w.Paint.Point(tip, side, Vector2.up);
				w.Paint.Three(first, first + 1, first + 2);
			}
		}) { Stone = false, Shines = true, Share = 0.06f, Apart = 9f };

		/// <summary>A stall under an awning, with what is sold there.</summary>
		public static readonly AreaPiece Stalls = new AreaPiece("Stalls", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At - s.Way * 0.25f);
			Quaternion turn = Quaternion.LookRotation(-s.Way);
			float size = s.Wide;
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
			w.Stone.Block(W.Wood, P(0f, 0.92f, 0.1f), new Vector3(1.05f, 0.05f, 0.4f) * size, turn, 0.02f);
			w.Stone.Block(W.Wood, P(0f, 0.46f, 0.42f), new Vector3(1f, 0.42f, 0.03f) * size, turn, 0.01f);
			for (int k = 0; k < 4; k++)
			{
				float x = (k & 1) == 0 ? -1f : 1f, z = k < 2 ? -0.45f : 0.45f;
				w.Stone.Post(W.Wood, P(x, 0f, z), (k < 2 ? 2.45f : 2.0f) * size, 0.045f * size, 6, 0f);
			}
			w.Stone.Stop(P(0f, 0.5f, 0.1f), new Vector3(1.05f, 0.5f, 0.42f) * size, turn.eulerAngles.y);
			// Its awning, in stripes.
			for (int i = 0; i < 8; i++)
			{
				float x0 = Mathf.Lerp(-1.15f, 1.15f, i / 8f), x1 = Mathf.Lerp(-1.15f, 1.15f, (i + 1) / 8f);
				w.Dye((i & 1) == 0 ? w.Design.Cloth : Paper, 0.9f);
				w.Paint.Four(P(x0, 2.5f, -0.6f), P(x1, 2.5f, -0.6f), P(x1, 1.95f, 0.75f), P(x0, 1.95f, 0.75f), P(0f, 0f, 0f), 1f, 0.8f);
				w.Paint.Four(P(x0, 1.95f, 0.75f), P(x1, 1.95f, 0.75f), P(x1, 1.75f, 0.78f), P(x0, 1.75f, 0.78f), P(0f, 1.9f, 0f), 0.9f, 0.9f);
			}
			for (int i = r.Range(5, 9); i > 0; i--)
			{
				Vector3 on = P(r.Range(-0.9f, 0.9f), 0.97f, r.Range(-0.18f, 0.35f));
				float hue = r.Value(), wide = r.Range(0.05f, 0.1f) * size;
				w.Dye(hue < 0.3f ? new Color(0.5f, 0.1f, 0.05f) : hue < 0.55f ? new Color(0.45f, 0.36f, 0.07f) : hue < 0.8f ? new Color(0.13f, 0.28f, 0.11f) : Brass, 1f);
				w.Paint.Rod(new[] { on, on + Vector3.up * wide * 0.7f, on + Vector3.up * wide * 1.8f, on + Vector3.up * wide * 2.4f }, new[] { wide * 0.6f, wide, wide * 0.6f, wide * 0.25f }, 7);
			}
			w.Lit.Colour = AreaWorks.Of(Lamplight, 2.2f);
			w.Lit.Ball(P(-0.7f, 1.8f, 0.4f), 0.09f * size, 8);
			w.Lit.Ball(P(0.7f, 1.8f, 0.4f), 0.09f * size, 8);
		}) { Shines = true, Stops = true, Share = 0.07f, Apart = 8f, Light = (s, w, add) => add(s.At + Vector3.up * 1.7f - s.Way * 0.5f, Lamplight, 11f) };

		/// <summary>Scaffolding up a cliff.</summary>
		public static readonly AreaPiece Scaffolds = new AreaPiece("Scaffolds", PiecePlace.Wall, (s, w, r) =>
		{
			float top = Mathf.Min(s.High - 1f, r.Range(7f, 24f)), foot = s.Walked ? 3.2f + s.Lift : -1f;
			if (top - foot < 2f)
			{
				return;
			}
			float back = w.Depth(s, foot, top, true) + 0.1f, front = back + 1.3f;
			for (int k = -1; k <= 1; k++)
			{
				w.Stone.Post(W.Wood, w.OnCliff(s, k * 2.1f, foot, front), top - foot + r.Range(0.3f, 1.4f), 0.09f, 6, r.Range(0f, 60f));
				w.Stone.Post(W.Wood, w.OnCliff(s, k * 2.1f, foot, back + 0.12f), top - foot + 0.4f, 0.08f, 6, r.Range(0f, 60f));
			}
			for (float y = foot + 1f; y <= top; y += 2.4f)
			{
				for (int plank = 0; plank < 3; plank++)
				{
					if (!r.Chance(0.12f))
					{
						w.Stone.Block(W.Wood, w.OnCliff(s, r.Range(-0.12f, 0.12f), y, back + 0.25f + plank * 0.4f), new Vector3(2.35f, 0.035f, 0.18f), s.Turn * Quaternion.Euler(0f, 0f, r.Range(-1f, 1f)), 0f);
					}
				}
				w.Stone.Block(W.Wood, w.OnCliff(s, 0f, y - 0.12f, front), new Vector3(2.3f, 0.07f, 0.06f), s.Turn, 0f);
				if (r.Chance(0.6f) && y + 2.4f <= top)
				{
					w.Stone.Block(W.Wood, w.OnCliff(s, r.Chance(0.5f) ? 1.05f : -1.05f, y + 1.2f, front + 0.08f), new Vector3(1.55f, 0.05f, 0.03f), s.Turn * Quaternion.Euler(0f, 0f, r.Chance(0.5f) ? 48f : -48f), 0f);
				}
			}
		}) { Share = 0.08f, Cliff = 2, Apart = 11f };

		/// <summary>A crane on an edge with a crate on its rope.</summary>
		public static readonly AreaPiece Cranes = new AreaPiece("Cranes", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At);
			Quaternion turn = Quaternion.LookRotation(s.Way);
			float size = s.Wide;
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
			w.Stone.Block(W.Wood, P(0f, 0.12f, 0f), new Vector3(0.62f, 0.12f, 0.62f) * size, turn, 0.03f);
			w.Stone.Block(W.Wood, P(0f, 2.3f, 0f), new Vector3(0.15f, 2.2f, 0.15f) * size, turn, 0.03f);
			w.Stone.Stop(at, 4.4f * size, 0.45f * size, 4, turn.eulerAngles.y + 45f);
			Quaternion arm = turn * Quaternion.Euler(-28f, 0f, 0f);
			w.Stone.Block(W.Wood, P(0f, 4.4f, 1.5f), new Vector3(0.11f, 0.12f, 2.5f) * size, arm, 0.02f);
			w.Stone.Block(W.Wood, P(0f, 3.1f, 0.75f), new Vector3(0.07f, 0.07f, 1.05f) * size, turn * Quaternion.Euler(-52f, 0f, 0f), 0.02f);
			Vector3 tip = P(0f, 4.4f, 1.5f) + arm * Vector3.forward * (2.4f * size);
			float down = r.Range(3f, 9f) * size;
			w.Dye(Hemp);
			w.Paint.Rod(new[] { tip, tip + Vector3.down * down }, new[] { 0.03f, 0.03f }, 5);
			w.Paint.Rod(new[] { tip, P(0f, 1.2f, -0.2f) }, new[] { 0.025f, 0.025f }, 4);
			w.Paint.Rod(new[] { P(-0.36f, 1.2f, -0.2f), P(0.36f, 1.2f, -0.2f) }, new[] { 0.14f * size, 0.14f * size }, 10);
			w.Stone.Block(W.Wood, tip + Vector3.down * (down + 0.5f * size), new Vector3(0.5f, 0.5f, 0.5f) * size, Quaternion.Euler(0f, r.Range(0f, 90f), 0f), 0.05f);
		}) { Shines = true, Stops = true, Share = 0.025f, Apart = 22f };

		/// <summary>A cart full of ore.</summary>
		public static readonly AreaPiece Carts = new AreaPiece("Carts", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At - s.Way * 0.3f);
			Quaternion turn = Quaternion.Euler(0f, r.Range(0f, 360f), 0f);
			float size = s.Wide;
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
			w.Stone.Block(W.Iron, P(0f, 0.36f, 0f), new Vector3(0.42f, 0.06f, 0.72f) * size, turn, 0.02f);
			for (int k = 0; k < 2; k++)
			{
				float hand = k == 0 ? -1f : 1f;
				w.Stone.Block(W.Wood, P(hand * 0.46f, 0.72f, 0f), new Vector3(0.035f, 0.34f, 0.78f) * size, turn * Quaternion.Euler(0f, 0f, hand * -9f), 0.01f);
				w.Stone.Block(W.Wood, P(0f, 0.72f, hand * 0.76f), new Vector3(0.46f, 0.34f, 0.035f) * size, turn * Quaternion.Euler(hand * 7f, 0f, 0f), 0.01f);
				for (int z = -1; z <= 1; z += 2)
				{
					w.Stone.Turned(W.Iron, new[] { P(hand * 0.40f, 0.19f, z * 0.46f), P(hand * 0.48f, 0.19f, z * 0.46f) }, new[] { 0.19f * size, 0.19f * size }, 12);
				}
			}
			for (int i = w.Stone.Far ? 3 : 9; i > 0; i--)
			{
				float half = r.Range(0.12f, 0.22f) * size;
				w.Stone.Stone(W.Rock, P(r.Range(-0.26f, 0.26f), r.Range(0.85f, 1.05f), r.Range(-0.52f, 0.52f)), new Vector3(half, half, half), r.Range(0f, 360f), s.Seed + i, 0.35f, false, true);
			}
			if (s.Seed % 2 == 0)
			{
				w.Cluster(P(0.05f, 0.95f, 0.1f), Vector3.up, 0.4f * size, 1.5f, r, 5);
			}
			w.Stone.Stop(P(0f, 0.5f, 0f), new Vector3(0.52f, 0.5f, 0.82f) * size, turn.eulerAngles.y);
		}) { Shines = true, Stops = true, Share = 0.03f, Apart = 14f };

		/// <summary>Barrels, sacks and crates.</summary>
		public static readonly AreaPiece Stores = new AreaPiece("Stores", PiecePlace.Corner, (s, w, r) =>
		{
			for (int i = 0; i < 3; i++)
			{
				float size = r.Range(0.8f, 1.1f) * s.Wide, turn = r.Range(0f, 360f);
				bool crate = r.Chance(0.45f);
				Vector3 at = w.Lies(s.At + (i == 0 ? Vector3.zero : Round(i * 0.37f + s.Seed % 10 * 0.1f, 0.85f * s.Wide)));
				if (crate)
				{
					float half = 0.36f * size;
					w.Stone.Block(W.Wood, at + Vector3.up * half, new Vector3(half, half, half), turn, 0.03f);
					for (int side = -1; side <= 1; side += 2)
					{
						w.Stone.Block(W.Wood, at + Vector3.up * (half + side * half * 0.82f), new Vector3(half * 1.06f, half * 0.14f, half * 1.06f), turn, 0.01f);
					}
				}
				else
				{
					w.Stone.Lathe(W.Wood, at, 12, new[] { new Vector2(0f, 0.27f * size), new Vector2(0.22f * size, 0.33f * size), new Vector2(0.45f * size, 0.36f * size), new Vector2(0.68f * size, 0.33f * size), new Vector2(0.9f * size, 0.27f * size) });
					foreach (float up in new[] { 0.14f, 0.7f })
					{
						w.Stone.Lathe(W.Iron, at + Vector3.up * (up * size), 12, new[] { new Vector2(0f, 0.325f * size), new Vector2(0.01f, 0.345f * size), new Vector2(0.06f * size, 0.35f * size), new Vector2(0.065f * size, 0.325f * size) });
					}
				}
				if (i == 0)
				{
					w.Stone.Stop(at, 0.9f * size, 0.38f * size);
				}
			}
		}) { Stops = true, Share = 0.07f, Apart = 7f };

		/// <summary>A ship that never got out: ribs, planks, a mast with what is left of its sail.</summary>
		public static readonly AreaPiece Wrecks = new AreaPiece("Wrecks", PiecePlace.Open, (s, w, r) => Hull(s, w, r, s.At + Vector3.up * (w.Design.Surface - 0.6f), r.Range(7f, 10f) * s.Wide, r.Range(-24f, 24f), true))
		{ Shines = true, Share = 0.007f, Storeys = 3, Round = 1, Least = 10f, Most = 16f };

		/// <summary>A small boat on the water with a lantern on its bow.</summary>
		public static readonly AreaPiece Boats = new AreaPiece("Boats", PiecePlace.Open, (s, w, r) =>
		{
			Vector3 at = s.At + Vector3.up * (w.Design.Surface - 0.05f);
			Hull(s, w, r, at, 2.4f * s.Wide, 0f, false);
			Vector3 bow = at + s.Turn * new Vector3(0f, 1.9f, 1.9f) * s.Wide;
			w.Dye(Rust, 1f, -1f);
			w.Paint.Rod(new[] { bow - Vector3.up * 1.6f * s.Wide, bow + Vector3.up * 0.25f }, new[] { 0.04f, 0.03f }, 5);
			w.Lit.Colour = AreaWorks.Of(Lamplight, 2.4f);
			w.Lit.Ball(bow, 0.17f * s.Wide, 10);
		}) { Shines = true, Share = 0.012f, Storeys = 1, Least = 3f, Most = 4f, Light = (s, w, add) => add(s.At + Vector3.up * (w.Design.Surface + 2f) + s.Turn * Vector3.forward * 1.9f * s.Wide, Lamplight * 1.1f, 17f) };

		private static void Hull(PieceSpot s, AreaWorks w, DungeonRandom r, Vector3 at, float half, float heel, bool wrecked)
		{
			Quaternion turn = s.Turn * Quaternion.Euler(wrecked ? r.Range(-9f, 9f) : 0f, 0f, heel);
			int frames = wrecked ? 11 : 7, rows = wrecked ? 7 : 4;
			float beam = half * 0.30f, deep = half * 0.24f;
			// Where its skin is, along it and up round it.
			Vector3 Skin(float t, float u, float hand)
			{
				float full = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 2.6f)), 0.7f), sheer = 0.35f * t * t;
				return at + turn * new Vector3(hand * beam * full * Mathf.Pow(u, 0.5f), deep * (u * (1f + sheer) * 1.5f + sheer * 0.6f), t * half);
			}
			w.Stone.Turned(W.Wood, new[] { Skin(-1f, 1f, 0f), Skin(-0.96f, 0.1f, 0f), Skin(-0.5f, 0f, 0f), Skin(0f, 0f, 0f), Skin(0.5f, 0f, 0f), Skin(0.96f, 0.1f, 0f), Skin(1f, 1.25f, 0f) }, AreaWorks.Even(7, half * 0.024f), 6);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				for (int f = 1; f < frames; f++)
				{
					float t = -1f + 2f * f / frames;
					w.Stone.Turned(W.Wood, new[] { Skin(t, 0f, hand), Skin(t, 0.15f, hand), Skin(t, 0.5f, hand), Skin(t, r.Range(0.9f, 1.1f), hand) }, new[] { half * 0.017f, half * 0.016f, half * 0.014f, half * 0.01f }, 5);
				}
				for (int row = 0; row < rows; row++)
				{
					float u0 = (row + 0.04f) / rows, u1 = (row + 0.96f) / rows;
					for (int f = 0; f < frames; f++)
					{
						if (wrecked && AreaWorks.Noise(row / 2, f, hand, s.Seed) < 0.36f + 0.1f * row / rows)
						{
							continue;
						}
						float t0 = -1f + 2f * f / frames, t1 = -1f + 2f * (f + 1) / frames;
						Vector3 inside = at + turn * new Vector3(0f, deep, (t0 + t1) * 0.5f * half);
						w.Stone.Four(W.Wood, Skin(t0, u0, hand), Skin(t1, u0, hand), Skin(t1, u1, hand), Skin(t0, u1, hand), inside, 0.8f);
						w.Stone.Four(W.Wood, Skin(t0, u0, hand), Skin(t1, u0, hand), Skin(t1, u1, hand), Skin(t0, u1, hand), inside + turn * new Vector3(hand * half * 3f, 0f, 0f), 0.45f, 0.6f);
					}
				}
			}
			if (!wrecked)
			{
				w.Stone.Block(W.Wood, at + turn * new Vector3(0f, deep * 0.9f, -half * 0.2f), new Vector3(beam * 0.7f, 0.04f, 0.16f), turn, 0f);
				return;
			}
			Vector3 step = at + turn * new Vector3(0f, 0f, half * 0.12f), up = turn * Vector3.up;
			float tall = half * 1.15f;
			w.Stone.Turned(W.Wood, new[] { step, step + up * (tall * 0.5f), step + up * tall }, new[] { half * 0.032f, half * 0.027f, half * 0.02f }, 8);
			Vector3 yard = step + up * (tall * 0.82f), right = turn * Vector3.right;
			w.Stone.Turned(W.Wood, new[] { yard - right * (half * 0.42f), yard, yard + right * (half * 0.42f) }, new[] { half * 0.01f, half * 0.016f, half * 0.01f }, 6);
			w.Cloth(yard, right, turn * Vector3.forward, tall * 0.55f, half * 0.38f, Paper * 0.8f, Paper * 0.5f, s.Seed, 0.3f);
		}

		/// <summary>Pots, ladles and hooks from the roof, for hands far larger than ours.</summary>
		public static readonly AreaPiece Utensils = new AreaPiece("Utensils", PiecePlace.Roof, (s, w, r) =>
		{
			float size = r.Range(1.3f, 2.1f) * s.Wide;
			w.Chain(s.At, s.High, 0.5f, true);
			Vector3 at = s.At + Vector3.down * (s.High + 0.1f);
			switch (s.Seed % 4)
			{
				case 0:
					w.Stone.Lathe(W.Iron, at + Vector3.down * (size * 1.7f), 18, new[] { new Vector2(0f, size * 0.5f), new Vector2(size * 0.12f, size * 0.85f), new Vector2(size * 0.7f, size), new Vector2(size * 1.05f, size * 0.95f), new Vector2(size * 1.1f, size * 1.05f), new Vector2(size * 1.18f, size * 1.05f), new Vector2(size * 1.16f, size * 0.9f), new Vector2(size * 0.7f, size * 0.88f) });
					w.Stone.Turned(W.Iron, new[] { at + new Vector3(-size, -size * 0.55f, 0f), at + new Vector3(-size * 0.7f, -size * 0.1f, 0f), at, at + new Vector3(size * 0.7f, -size * 0.1f, 0f), at + new Vector3(size, -size * 0.55f, 0f) }, AreaWorks.Even(5, size * 0.05f), 6);
					break;
				case 1:
					w.Stone.Turned(W.Iron, new[] { at, at + Vector3.down * (size * 1.5f), at + Vector3.down * (size * 2.8f) }, new[] { size * 0.07f, size * 0.06f, size * 0.08f }, 8);
					w.Stone.Lathe(W.Iron, at + Vector3.down * (size * 3.35f), 16, new[] { new Vector2(0f, size * 0.2f), new Vector2(size * 0.15f, size * 0.48f), new Vector2(size * 0.5f, size * 0.62f), new Vector2(size * 0.52f, size * 0.55f), new Vector2(size * 0.2f, size * 0.4f) });
					break;
				case 2:
					w.Stone.Turned(W.Wood, new[] { at, at + Vector3.down * (size * 1.1f) }, new[] { size * 0.09f, size * 0.11f }, 8);
					w.Stone.Block(W.Iron, at + Vector3.down * (size * 2f), new Vector3(size * 0.55f, size * 0.95f, size * 0.03f), s.Turn, 0.02f);
					break;
				default:
					w.Stone.Turned(W.Iron, new[] { at, at + Vector3.down * size, at + new Vector3(size * 0.2f, -size * 1.45f, 0f), at + new Vector3(size * 0.55f, -size * 1.35f, 0f), at + new Vector3(size * 0.6f, -size * 0.95f, 0f) }, new[] { size * 0.07f, size * 0.07f, size * 0.07f, size * 0.05f, size * 0.01f }, 8);
					// A ham.
					w.Dye(new Color(0.34f, 0.12f, 0.07f));
					w.Paint.Rod(new[] { at + new Vector3(size * 0.3f, -size * 1.4f, 0f), at + new Vector3(size * 0.3f, -size * 1.9f, 0f), at + new Vector3(size * 0.3f, -size * 2.5f, 0f), at + new Vector3(size * 0.3f, -size * 2.8f, 0f) }, new[] { size * 0.1f, size * 0.3f, size * 0.42f, size * 0.12f }, 12);
					break;
			}
		}) { Shines = true, Share = 0.05f, Apart = 9f, Storeys = 3, Least = 3f, Most = 11f };

		/// <summary>Bells on ropes, no two of a size.</summary>
		public static readonly AreaPiece Bells = new AreaPiece("Bells", PiecePlace.Roof, (s, w, r) =>
		{
			float size = r.Range(0.5f, 1.9f) * s.Wide;
			w.Chain(s.At, s.High, 0.3f, true);
			Vector3 foot = s.At + Vector3.down * (s.High + size * 1.5f);
			w.Stone.Lathe(W.Iron, foot, 20, new[] { new Vector2(0f, 0.94f), new Vector2(0.05f, 1f), new Vector2(0.16f, 0.93f), new Vector2(0.4f, 0.74f), new Vector2(0.8f, 0.62f), new Vector2(1.15f, 0.55f), new Vector2(1.35f, 0.42f), new Vector2(1.47f, 0.05f) }.Scaled(size), null, 0.7f);
			w.Stone.Lathe(W.Iron, foot + Vector3.up * (size * 0.3f), 20, new[] { new Vector2(0f, 0.80f), new Vector2(0.03f, 0.86f), new Vector2(0.09f, 0.85f), new Vector2(0.12f, 0.76f) }.Scaled(size));
			w.Stone.Turned(W.Iron, new[] { foot + Vector3.up * (size * 0.9f), foot, foot - Vector3.up * (size * 0.18f) }, new[] { size * 0.04f, size * 0.14f, size * 0.06f }, 8);
		}) { Share = 0.07f, Apart = 7f, Storeys = 3, Least = 2f, Most = 22f };

		/// <summary>Turrets that hang from the roof, lit from within.</summary>
		public static readonly AreaPiece Turrets = new AreaPiece("Turrets", PiecePlace.Roof, (s, w, r) =>
		{
			float wide = r.Range(1.3f, 2.1f) * s.Wide, high = s.High;
			Vector3 top = s.At;
			top.y = w.RoofAt(s.At) + 0.8f;
			Vector3 foot = top + Vector3.down * high;
			w.Stone.Lathe(W.Rock, foot, 10, new[] { new Vector2(0f, 0.05f), new Vector2(wide * 0.9f, wide * 0.5f), new Vector2(wide * 1.5f, wide * 1.05f), new Vector2(wide * 1.7f, wide * 1.1f), new Vector2(wide * 1.75f, wide * 0.92f), new Vector2(high * 0.8f, wide * 0.92f), new Vector2(high, wide * 1.35f) }, null, 0.55f);
			w.Stone.Lathe(W.Trim, foot + Vector3.up * (wide * 1.65f), 10, new[] { new Vector2(0f, wide * 1.1f), new Vector2(0.05f, wide * 1.18f), new Vector2(0.4f, wide * 1.18f), new Vector2(0.45f, wide * 0.95f) });
			for (float y = wide * 2f + 1f; y < high - 2f; y += 3.4f)
			{
				for (int k = 0; k < 5; k++)
				{
					if (AreaWorks.Noise(k, (int)y, 2, s.Seed) < 0.45f)
					{
						continue;
					}
					Quaternion round = Quaternion.Euler(0f, 72f * k + s.Seed % 72, 0f);
					Vector3 at = foot + Vector3.up * y + round * Vector3.forward * (wide * 0.9f);
					w.Stone.Block(W.Trim, at, new Vector3(0.36f, 0.75f, 0.12f), round, 0.02f);
					w.Lit.Colour = AreaWorks.Of(Lamplight, 1.8f);
					w.Lit.Block(at + round * Vector3.forward * 0.05f, new Vector3(0.23f, 0.6f, 0.09f), round);
				}
			}
		}) { Shines = true, Share = 0.03f, Apart = 13f, Storeys = 5, Least = 9f, Most = 26f, Light = (s, w, add) => add(s.At + Vector3.down * (s.High * 0.6f) + s.Way * 3.4f * s.Wide, Lamplight * 0.8f, 16f) };

		// ── Ice, glass and light ──────────────────────────────────────

		/// <summary>Ice that hangs: icicles as long as spears and as long as masts.</summary>
		public static readonly AreaPiece Icicles = new AreaPiece("Icicles", PiecePlace.Roof, (s, w, r) =>
		{
			float top = w.RoofAt(s.At) + 0.4f;
			for (int i = r.Range(4, 8); i > 0; i--)
			{
				Vector3 at = s.At + Round(r.Value(), r.Range(0f, 1.9f));
				at.y = top;
				float high = s.High * (i == 1 ? 1f : r.Range(0.2f, 0.7f)), wide = (0.09f + high * 0.032f) * s.Wide;
				w.Clear.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, 0.35f), r.Range(0.55f, 0.95f), 2f);
				w.Clear.Rod(new[] { at, at + Vector3.down * (high * 0.12f), at + Vector3.down * (high * 0.4f), at + Vector3.down * (high * 0.72f), at + Vector3.down * high }, new[] { wide * 1.7f, wide, wide * 0.72f, wide * 0.36f, 0.006f }, 7);
			}
		}) { Stone = false, Shines = true, Share = 0.4f, Apart = 3f, Storeys = 2, Least = 1.5f, Most = 8f };

		/// <summary>What fell down a cliff and stood still: ice, or glass. Its colour is the design's glow.</summary>
		public static readonly AreaPiece StillFalls = new AreaPiece("Still falls", PiecePlace.Wall, (s, w, r) =>
		{
			float foot = s.Walked ? 3f + s.Lift : -0.3f, top = s.High * r.Range(0.75f, 1f);
			for (int i = 0; i < 9 && top - foot > 1f; i++)
			{
				// Of its place on the plan, not of its own chance: falls that hang one under another run on as one.
				int x = Mathf.RoundToInt(s.At.x * 2f), z = Mathf.RoundToInt(s.At.z * 2f) * 16 + i;
				float along = Mathf.Lerp(-2.4f, 2.4f, i / 8f) + 0.24f * AreaWorks.Noise(x, 1, z, 5) - 0.12f, wide = (0.28f + 0.24f * AreaWorks.Noise(x, 2, z, 5)) * s.Wide, low = foot + (r.Chance(0.35f) ? (top - foot) * r.Range(0.1f, 0.6f) : 0f);
				int rings = Mathf.Clamp((int)((top - low) / 1.6f), 4, 16);
				var line = new Vector3[rings];
				var widths = new float[rings];
				for (int k = 0; k < rings; k++)
				{
					float t = k / (rings - 1f), up = Mathf.Lerp(top, low, t);
					line[k] = w.OnCliff(s, along + 0.1f * Mathf.Sin(t * 9f + i), up, w.Depth(s, along, up) + wide * (0.25f + 0.45f * t));
					widths[k] = Mathf.Max(0.02f, wide * (0.6f + 0.5f * t + 0.3f * Mathf.Sin(t * 14f + i * 2f)) * (low > foot && k == rings - 1 ? 0.03f : 1f));
				}
				// What was molten set black.
				float bright = (0.5f + 0.35f * AreaWorks.Noise(x, 3, z, 5)) * (w.Design.Under == AreaBelow.Lava ? 0.5f : 1f);
				w.Clear.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, w.Design.Under == AreaBelow.Lava ? 0f : 0.2f * AreaWorks.Noise(x, 4, z, 5)), bright, 2f);
				w.Clear.Rod(line, widths, 7);
			}
		}) { Stone = false, Shines = true, Share = 0.5f, Groves = true, Cliff = 2, Apart = 2f, Light = (s, w, add) =>
		{
			if (s.Seed % 3 == 0)
			{
				add(w.OnCliff(s, 0f, s.High * 0.5f, 5.5f), w.Magic * 0.7f, 17f);
			}
		} };

		/// <summary>Curtains of light in the air, as over the far north.</summary>
		public static readonly AreaPiece Aurora = new AreaPiece("Aurora", PiecePlace.Air, (s, w, r) =>
		{
			const int Parts = 22;
			float long_ = r.Range(14f, 26f) * s.Wide, bend = r.Range(0f, 6f), turned = r.Range(0f, 6.28f);
			var way = new Vector3(Mathf.Cos(turned), 0f, Mathf.Sin(turned));
			var side = new Vector3(-way.z, 0f, way.x);
			int first = 0;
			for (int i = 0; i <= Parts; i++)
			{
				float t = i / (float)Parts * 2f - 1f, edge = 1f - t * t * t * t;
				Vector3 at = s.At + way * (t * long_ * 0.5f) + side * (Mathf.Sin(t * 5f + bend) * 2.6f + Mathf.Sin(t * 11f + bend) * 0.8f);
				float low = Mathf.Sin(t * 7f + bend) * 0.8f;
				w.Air.Pivot = new Vector4(s.At.x, s.At.y, s.At.z, 0f);
				w.Air.Axis = new Vector4(0f, 1f, 0f, 0.8f);
				w.Air.Colour = AreaWorks.Of(Color.Lerp(w.Magic, new Color(0.3f, 1f, 0.6f), 0.5f + 0.5f * Mathf.Sin(t * 3f)), 1.3f, 0.55f * edge);
				int a = w.Air.Point(at + Vector3.up * low, side, new Vector2(0.5f, 0.1f));
				w.Air.Colour = AreaWorks.Of(Color.Lerp(w.Magic, new Color(0.7f, 0.3f, 1f), 0.6f), 0.8f, 0f);
				w.Air.Point(at + Vector3.up * (low + s.High), side, new Vector2(0.5f, 0.9f));
				if (i == 0)
				{
					first = a;
					continue;
				}
				w.Air.Three(a - 2, a, a + 1);
				w.Air.Three(a - 2, a + 1, a - 1);
			}
			w.Air.Still();
		}) { Stone = false, Shines = true, Share = 0.02f, Storeys = 5, Round = 0, Least = 9f, Most = 22f, From = 0.35f, To = 0.9f, Light = (s, w, add) => add(s.At + Vector3.up * 2f, w.Magic * 0.9f, 24f) };

		/// <summary>Cubes that grew one into another, as salt does.</summary>
		public static readonly AreaPiece Salt = new AreaPiece("Salt", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At);
			for (int i = r.Range(4, 8); i > 0; i--)
			{
				float half = r.Range(0.10f, 0.42f) * s.Wide;
				Vector3 on = at + Round(r.Value(), r.Range(0f, 0.7f) * s.Wide, half * r.Range(0.4f, 0.95f));
				Quaternion turn = Quaternion.Euler(r.Range(-28f, 28f), r.Range(0f, 90f), r.Range(-28f, 28f));
				w.Clear.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, 0.6f), r.Range(0.3f, 0.5f), 1f);
				w.Clear.Block(on, new Vector3(half, half * r.Range(0.7f, 1.2f), half), turn);
			}
			w.Stone.Stop(at, 0.6f * s.Wide, 0.55f * s.Wide);
		}) { Stone = false, Shines = true, Stops = true, Share = 0.14f, Apart = 6f };

		/// <summary>Someone the ice took in the middle of a step.</summary>
		public static readonly AreaPiece Caught = new AreaPiece("Caught", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At);
			Quaternion turn = Quaternion.Euler(0f, r.Range(0f, 360f), 0f);
			float size = s.Wide;
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
			w.Dye(new Color(0.33f, 0.42f, 0.52f), 1f, 0f);
			// Legs in a stride, a body in mail, a helmet, a shield, an arm with a sword raised.
			w.Paint.Rod(new[] { P(-0.12f, 0f, -0.35f), P(-0.12f, 0.5f, -0.12f), P(-0.1f, 0.95f, 0f) }, new[] { 0.08f * size, 0.085f * size, 0.11f * size }, 7);
			w.Paint.Rod(new[] { P(0.12f, 0f, 0.35f), P(0.12f, 0.5f, 0.24f), P(0.1f, 0.95f, 0.02f) }, new[] { 0.08f * size, 0.085f * size, 0.11f * size }, 7);
			w.Paint.Rod(new[] { P(0f, 0.85f, 0f), P(0f, 1.1f, 0.02f), P(0f, 1.4f, 0.08f), P(0f, 1.55f, 0.1f) }, new[] { 0.2f * size, 0.19f * size, 0.25f * size, 0.1f * size }, 9);
			w.Paint.Ball(P(0f, 1.7f, 0.13f), 0.14f * size, 10);
			w.Paint.Rod(new[] { P(0.24f, 1.42f, 0.08f), P(0.42f, 1.6f, 0.2f), P(0.4f, 1.92f, 0.3f) }, new[] { 0.08f * size, 0.065f * size, 0.055f * size }, 6);
			w.Paint.Block(P(0.4f, 2.32f, 0.38f), new Vector3(0.03f, 0.42f, 0.007f) * size, turn * Quaternion.Euler(12f, 0f, 0f));
			w.Dye(w.Design.Cloth, 1f);
			w.Paint.Rod(new[] { P(-0.42f, 1.2f, 0.2f), P(-0.47f, 1.2f, 0.24f) }, new[] { 0.34f * size, 0.3f * size }, 14);
			w.Clear.Colour = AreaWorks.Of(Color.Lerp(w.Magic, Color.white, 0.3f), 0.26f, 1f);
			for (int i = 0; i < 6; i++)
			{
				Vector3 on = at + Round(i / 6f + 0.05f, 0.62f * size, -0.15f);
				w.Clear.Crystal(on, new Vector3(on.x - at.x, 2.4f, on.z - at.z).normalized, r.Range(0.7f, 1.7f) * size, r.Range(0.13f, 0.24f) * size, r.Range(0f, 60f));
			}
			w.Stone.Stop(at, 1.9f * size, 0.7f * size, 8);
		}) { Stone = false, Shines = true, Stops = true, Share = 0.11f, Apart = 5f };
	}
}
