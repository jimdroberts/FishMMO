using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What lives, or did.
	public static partial class AreaPieces
	{
		private static readonly Color Silk = new Color(0.55f, 0.56f, 0.55f), Flesh = new Color(0.36f, 0.09f, 0.08f), Amber = new Color(1f, 0.58f, 0.14f);

		/// <summary>A web from cliff to cliff, as broad as a street.</summary>
		public static readonly AreaPiece Webs = new AreaPiece("Webs", PiecePlace.Span, (s, w, r) =>
		{
			Vector3 way = (s.To - s.At).normalized, side = Vector3.Cross(Vector3.up, way).normalized, middle = Vector3.Lerp(s.At, s.To, r.Range(0.35f, 0.65f)) + Vector3.down * (s.High * 0.06f);
			bool flat = s.Seed % 3 == 0;
			Vector3 up = flat ? side : Vector3.up, across = way;
			float wide = Mathf.Min(s.High * 0.42f, 9f * s.Wide);
			const int Spokes = 11;
			var reach = new float[Spokes];
			w.Dye(Silk, 0.9f, 0.03f);
			for (int k = 0; k < Spokes; k++)
			{
				float a = Mathf.PI * 2f * (k + r.Range(-0.2f, 0.2f)) / Spokes;
				reach[k] = wide * r.Range(0.6f, 1f);
				Vector3 end = middle + (across * Mathf.Cos(a) + up * Mathf.Sin(a)) * reach[k];
				w.Paint.Rod(AreaWorks.Sagging(middle, end, 0.12f, 4), new[] { 0.03f, 0.026f, 0.024f, 0.022f, 0.03f }, 3);
			}
			// What holds it.
			w.Paint.Rod(AreaWorks.Sagging(s.At, middle, s.High * 0.02f, 7), AreaWorks.Even(8, 0.045f), 4);
			w.Paint.Rod(AreaWorks.Sagging(middle, s.To, s.High * 0.02f, 7), AreaWorks.Even(8, 0.045f), 4);
			for (int ring = 1; ring < 9; ring++)
			{
				for (int k = 0; k < Spokes; k++)
				{
					if (AreaWorks.Noise(ring, k, 1, s.Seed) < 0.16f)
					{
						continue;
					}
					int next = (k + 1) % Spokes;
					float a = Mathf.PI * 2f * k / Spokes, b = Mathf.PI * 2f * (k + 1) / Spokes, t = ring / 9f;
					Vector3 from = middle + (across * Mathf.Cos(a) + up * Mathf.Sin(a)) * (reach[k] * t), to = middle + (across * Mathf.Cos(b) + up * Mathf.Sin(b)) * (reach[next] * t);
					w.Paint.Rod(AreaWorks.Sagging(from, to, 0.03f + 0.05f * t, 2), AreaWorks.Even(3, 0.014f), 3);
				}
			}
		}) { Stone = false, Shines = true, Share = 0.10f, Apart = 8f };

		/// <summary>What the web's owner put by for later.</summary>
		public static readonly AreaPiece Cocoons = new AreaPiece("Cocoons", PiecePlace.Roof, (s, w, r) =>
		{
			float size = r.Range(0.5f, 1.2f) * s.Wide;
			Vector3 top = s.At, at = s.At + Vector3.down * s.High;
			top.y = w.RoofAt(s.At);
			w.Dye(Silk, 0.9f, 0f);
			w.Paint.Rod(new[] { top, at }, new[] { 0.05f, 0.03f }, 4);
			w.Paint.Rod(new[] { at + Vector3.up * 0.1f, at + Vector3.down * (size * 0.4f), at + Vector3.down * (size * 1.1f), at + Vector3.down * (size * 1.9f), at + Vector3.down * (size * 2.5f), at + Vector3.down * (size * 2.75f) }, new[] { 0.04f, size * 0.32f, size * 0.5f, size * 0.46f, size * 0.26f, 0.03f }, 11);
			w.Dye(Silk, 0.6f, 0f);
			for (int i = 0; i < 6; i++)
			{
				float y = size * (0.35f + 0.34f * i), wide = size * (0.36f + 0.17f * Mathf.Sin(i * 0.6f));
				w.Paint.Hoop(at + Vector3.down * y, Quaternion.Euler(r.Range(-22f, 22f), 0f, r.Range(-22f, 22f)), wide, 0.04f, 0.05f, 12);
			}
		}) { Stone = false, Shines = true, Share = 0.10f, Apart = 5f, Storeys = 3, Least = 2f, Most = 16f };

		/// <summary>Six-sided cells up a wall, some of them full.</summary>
		public static readonly AreaPiece Comb = new AreaPiece("Comb", PiecePlace.Wall, (s, w, r) =>
		{
			float size = 0.62f * s.Wide, step = size * 1.76f, foot = s.Walked ? 3.1f + s.Lift : 0.2f, back = Mathf.Min(1.6f, w.Depth(s, foot, Mathf.Min(s.High, foot + 12f), true));
			int row = 0;
			for (float up = foot + size; up < s.High - size && row < 24; up += size * 1.53f, row++)
			{
				for (float along = -2.5f + ((row & 1) == 0 ? step * 0.5f : 0f); along < 2.5f; along += step)
				{
					int seed = (int)(along * 10f) + row * 57;
					float kind = AreaWorks.Noise(seed, 3, 1, s.Seed), out_ = back + 0.25f + 0.5f * AreaWorks.Noise(seed, 1, 1, s.Seed);
					if (kind < 0.12f)
					{
						continue;
					}
					Vector3 At(int k, float wide, float deep)
					{
						float a = (30f + 60f * k) * Mathf.Deg2Rad;
						return w.OnCliff(s, along + Mathf.Cos(a) * wide, up + Mathf.Sin(a) * wide, deep);
					}
					Vector3 inside = w.OnCliff(s, along, up, out_ - 0.5f);
					bool full = kind > 0.72f;
					for (int k = 0; k < 6; k++)
					{
						w.Dye(new Color(0.42f, 0.24f, 0.07f), 1f);
						w.Paint.Four(At(k, size, out_), At(k + 1, size, out_), At(k + 1, size * 0.84f, out_ + 0.03f), At(k, size * 0.84f, out_ + 0.03f), inside, 1.1f, 1f);
						w.Paint.Four(At(k, size * 0.84f, out_ + 0.03f), At(k + 1, size * 0.84f, out_ + 0.03f), At(k + 1, size * 0.7f, out_ - 0.45f), At(k, size * 0.7f, out_ - 0.45f), At(k, size * 2f, out_), 0.9f, 0.3f);
						if (row == 0 || AreaWorks.Noise(seed, k, 5, s.Seed) < 0.3f)
						{
							w.Paint.Four(At(k, size, out_), At(k + 1, size, out_), At(k + 1, size, back - 0.3f), At(k, size, back - 0.3f), inside, 0.7f, 0.5f);
						}
					}
					var glow = full ? AreaWorks.Of(Amber, 0.85f) : AreaWorks.Of(Amber, 0.05f);
					w.Lit.Colour = glow;
					int hub = w.Lit.Point(w.OnCliff(s, along, up, out_ - (full ? 0.02f : 0.4f)), s.Way, Vector2.zero, 1.2f);
					for (int k = 0; k <= 6; k++)
					{
						w.Lit.Point(At(k, size * 0.76f, out_ - (full ? 0.12f : 0.42f)), s.Way, Vector2.zero, 0.7f);
						if (k > 0)
						{
							w.Lit.Three(hub, hub + k, hub + k + 1);
						}
					}
				}
			}
		}) { Stone = false, Shines = true, Share = 0.62f, Groves = true, Cliff = 2, Apart = 2f, Light = (s, w, add) =>
		{
			if (s.Seed % 4 == 0)
			{
				add(w.OnCliff(s, 0f, Mathf.Min(s.High * 0.5f, 7f), 4.5f), Amber * 0.8f, 15f);
			}
		} };

		/// <summary>Eggs in a heap, with something in them that shines through.</summary>
		public static readonly AreaPiece Eggs = new AreaPiece("Eggs", PiecePlace.Corner, (s, w, r) =>
		{
			for (int i = r.Range(3, 6); i > 0; i--)
			{
				float size = r.Range(0.28f, 0.55f) * s.Wide;
				Vector3 at = w.Lies(s.At + Round(r.Value(), i == 1 ? 0f : r.Range(0.45f, 0.95f) * s.Wide)), lean = new Vector3(r.Range(-0.25f, 0.25f), 1f, r.Range(-0.25f, 0.25f)).normalized;
				w.Clear.Colour = AreaWorks.Of(w.Magic, r.Range(0.6f, 1.2f), 2f);
				w.Clear.Rod(new[] { at - lean * 0.05f, at + lean * (size * 0.3f), at + lean * (size * 0.8f), at + lean * (size * 1.35f), at + lean * (size * 1.7f), at + lean * (size * 1.82f) }, new[] { size * 0.35f, size * 0.62f, size * 0.7f, size * 0.52f, size * 0.24f, 0.01f }, 12);
			}
			w.Stone.Stop(w.Lies(s.At), 0.8f * s.Wide, 0.6f * s.Wide);
		}) { Stone = false, Shines = true, Stops = true, Share = 0.08f, Apart = 8f, Light = (s, w, add) => add(s.At + Vector3.up * 1.2f, w.Magic * 0.5f, 8f) };

		/// <summary>A nest of whole trees.</summary>
		public static readonly AreaPiece Nests = new AreaPiece("Nests", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At - s.Way * 0.2f);
			float wide = 1.05f * s.Wide;
			for (int i = w.Stone.Far ? 14 : 34; i > 0; i--)
			{
				float a = r.Value(), up = r.Range(0f, 0.5f) * s.Wide, off = wide * (0.75f + 0.35f * up / s.Wide);
				Vector3 on = at + Round(a, off, up), way = (Round(a + 0.25f) + new Vector3(r.Range(-0.4f, 0.4f), r.Range(-0.3f, 0.3f), r.Range(-0.4f, 0.4f))).normalized;
				float half = r.Range(0.4f, 0.8f) * s.Wide, thin = r.Range(0.025f, 0.055f) * s.Wide;
				w.Stone.Turned(W.Wood, new[] { on - way * half, on, on + way * half }, new[] { thin * 0.6f, thin, thin * 0.4f }, 5);
			}
			for (int i = 0; i < 3; i++)
			{
				float size = 0.24f * s.Wide;
				Vector3 egg = at + Round(i / 3f + 0.1f, 0.3f * s.Wide, 0.02f);
				w.Dye(Color.Lerp(AreaWorks.Ivory, w.Magic * 0.6f, 0.35f), 1f);
				w.Paint.Rod(new[] { egg, egg + Vector3.up * size * 0.4f, egg + Vector3.up * size, egg + Vector3.up * size * 1.6f, egg + Vector3.up * size * 1.9f }, new[] { size * 0.4f, size * 0.7f, size * 0.74f, size * 0.42f, 0.01f }, 10);
			}
			w.Stone.Stop(at, 0.55f * s.Wide, wide, 8);
		}) { Shines = true, Stops = true, Share = 0.035f, Apart = 18f };

		/// <summary>Coral in fans and branches.</summary>
		public static readonly AreaPiece Coral = new AreaPiece("Coral", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 at = w.Lies(s.At);
			float hue = r.Value();
			Color own = hue < 0.35f ? new Color(0.55f, 0.13f, 0.12f) : hue < 0.6f ? new Color(0.50f, 0.28f, 0.08f) : hue < 0.8f ? new Color(0.36f, 0.14f, 0.38f) : new Color(0.12f, 0.36f, 0.34f);
			void Grow(Vector3 from, Vector3 way, float long_, float thick, int left)
			{
				Vector3 to = from + way * long_;
				w.Dye(own, 0.65f + 0.12f * (4 - left), 0f);
				w.Paint.Rod(new[] { from, Vector3.Lerp(from, to, 0.5f) + Vector3.up * long_ * 0.06f, to }, new[] { thick, thick * 0.85f, thick * 0.8f }, 6);
				if (left == 0)
				{
					w.Dye(own * 1.6f, 1f, 0f);
					w.Paint.Ball(to, thick * 1.1f, 6);
					return;
				}
				for (int k = r.Range(2, 3); k > 0; k--)
				{
					Grow(to, (way + new Vector3(r.Range(-0.8f, 0.8f), r.Range(0f, 0.5f), r.Range(-0.8f, 0.8f))).normalized, long_ * r.Range(0.6f, 0.85f), thick * 0.72f, left - 1);
				}
			}
			for (int i = 0; i < 3; i++)
			{
				Grow(at + Round(i / 3f + r.Value() * 0.2f, i == 0 ? 0f : 0.35f * s.Wide, -0.05f), new Vector3(r.Range(-0.4f, 0.4f), 1f, r.Range(-0.4f, 0.4f)).normalized, r.Range(0.35f, 0.6f) * s.Wide, 0.075f * s.Wide, 3);
			}
			w.Stone.Stop(at, 1.1f * s.Wide, 0.45f * s.Wide);
		}) { Stone = false, Shines = true, Stops = true, Share = 0.10f, Apart = 6f };

		/// <summary>Trees that turned to stone standing up.</summary>
		public static readonly AreaPiece StoneTrees = new AreaPiece("Stone trees", PiecePlace.Open, (s, w, r) =>
		{
			float high = s.High, wide = Mathf.Clamp(high * 0.045f, 0.5f, 1.7f) * s.Wide;
			int seed = s.Seed;
			var line = new Vector3[8];
			var widths = new float[8];
			var lean = new Vector3(r.Range(-0.07f, 0.07f), 0f, r.Range(-0.07f, 0.07f));
			for (int k = 0; k < 8; k++)
			{
				float t = k / 7f;
				line[k] = s.At + lean * (high * t * t) + Vector3.up * (high * 0.72f * t - 0.8f) + new Vector3(Mathf.Sin(t * 5f + seed), 0f, Mathf.Cos(t * 4f + seed)) * (wide * 0.3f * t);
				widths[k] = wide * (1f - 0.55f * t + 1.1f * Mathf.Pow(1f - t, 6f));
			}
			w.Stone.Turned(W.Rock, line, widths, 14, (t, a) => 1f + 0.12f * Mathf.Sin(a * 6.283f * 6f + t * 4f) + 0.08f * AreaWorks.Noise((int)(a * 14f), (int)(t * 7f), 2, seed), 0.6f);
			for (int k = 0; k < (w.Stone.Far ? 5 : 8); k++)
			{
				float t = r.Range(0.45f, 1f);
				w.Branch(W.Rock, Vector3.Lerp(line[3], line[7], (t - 0.45f) / 0.55f), (Round(k * 0.382f) + Vector3.up * r.Range(0.3f, 1.1f)).normalized, high * r.Range(0.18f, 0.34f), wide * 0.42f, r, 1, Vector3.up * 0.5f, 0.15f);
			}
			if (s.Seed % 3 == 0)
			{
				// Where it broke it is opal inside.
				w.Cluster(line[2] + Round(r.Value(), wide * 0.8f), Round(r.Value()) + Vector3.up, 1.4f * s.Wide, 1.5f, r, 6);
			}
		}) { Shines = true, Share = 0.030f, Storeys = 4, Least = 14f, Most = 42f };

		/// <summary>Flowers in drifts, in the colour of the design's cloth.</summary>
		public static readonly AreaPiece Flowers = new AreaPiece("Flowers", PiecePlace.Walk, (s, w, r) =>
		{
			for (int i = r.Range(9, 16); i > 0; i--)
			{
				Vector3 at = w.Lies(s.At + new Vector3(r.Range(-2.2f, 2.2f), 0f, r.Range(-2.2f, 2.2f)));
				float high = r.Range(0.22f, 0.6f) * s.Wide, size = r.Range(0.055f, 0.11f) * s.Wide;
				Vector3 lean = new Vector3(r.Range(-0.25f, 0.25f), 1f, r.Range(-0.25f, 0.25f)).normalized, head = at + lean * high;
				w.Dye(w.Design.Leaf, 1f, 0.04f);
				w.Paint.Leaf(at, lean, high, 0.03f * s.Wide, 0.05f, 0.03f, 2);
				w.Paint.Leaf(at, (lean + Round(r.Value(), 0.7f)).normalized, high * 0.7f, 0.05f * s.Wide, 0.7f, 0.04f, 3);
				Color own = Color.Lerp(w.Design.Cloth, w.Design.Cloth * 1.7f + new Color(0.08f, 0.06f, 0.06f), r.Value());
				w.Dye(own, 1f, 0.03f);
				float turn = r.Value();
				for (int k = 0; k < 5; k++)
				{
					w.Paint.Leaf(head, (Round(turn + k * 0.2f) + Vector3.up * 0.55f).normalized, size * 1.5f, size * 1.3f, 0.35f, 0.03f, 2);
				}
				w.Dye(AreaWorks.Golden, 0.8f, 0.03f);
				w.Paint.Ball(head + Vector3.up * size * 0.12f, size * 0.3f, 6);
			}
		}) { Stone = false, Shines = true, Share = 0.9f, Groves = true, Apart = 1f };

		/// <summary>Tall stalks with a heavy head: reeds, or grain.</summary>
		public static readonly AreaPiece Stalks = new AreaPiece("Stalks", PiecePlace.Walk, (s, w, r) =>
		{
			for (int i = r.Range(16, 26); i > 0; i--)
			{
				// The middle, where one walks, is trodden.
				float a = r.Value(), off = r.Range(1.15f, 2.4f);
				Vector3 at = w.Lies(s.At + Round(a, off)), lean = new Vector3(r.Range(-0.12f, 0.12f), 1f, r.Range(-0.12f, 0.12f)).normalized;
				float high = r.Range(0.7f, 1.25f) * s.Wide;
				w.Dye(w.Design.Leaf, r.Range(0.8f, 1.2f), 0f);
				w.Paint.Leaf(at, lean, high, 0.028f, 0.12f, 0.12f, 3);
				w.Paint.Leaf(at + lean * (high * 0.3f), (lean + Round(a + 0.3f, 0.6f)).normalized, high * 0.4f, 0.035f, 0.9f, 0.08f, 2);
				w.Dye(AreaWorks.Golden, r.Range(0.55f, 0.85f), 0f);
				w.Paint.Leaf(at + lean * (high * 0.86f), (lean + Round(a, 0.3f)).normalized, 0.2f * s.Wide, 0.07f, 0.5f, 0.12f, 2);
			}
		}) { Stone = false, Shines = true, Share = 1.1f, Groves = true, Apart = 1f };

		/// <summary>Strings of something that was alive, or still is, from wall to wall.</summary>
		public static readonly AreaPiece Sinews = new AreaPiece("Sinews", PiecePlace.Span, (s, w, r) =>
		{
			for (int i = r.Range(2, 4); i > 0; i--)
			{
				Vector3 a = s.At + new Vector3(0f, r.Range(-1.2f, 1.2f), 0f) + s.Right * r.Range(-1.5f, 1.5f), b = s.To + new Vector3(0f, r.Range(-1.2f, 1.2f), 0f) + s.Right * r.Range(-1.5f, 1.5f);
				int parts = Mathf.Clamp((int)(s.High / 2.5f), 6, 18);
				Vector3[] line = AreaWorks.Sagging(a, b, s.High * r.Range(0.01f, 0.05f), parts);
				var widths = new float[parts + 1];
				float thick = r.Range(0.12f, 0.36f) * s.Wide;
				for (int k = 0; k <= parts; k++)
				{
					float t = k / (float)parts * 2f - 1f;
					widths[k] = thick * (0.45f + 1.5f * t * t * t * t + 0.1f * Mathf.Sin(k * 2.1f + i));
				}
				w.Dye(Flesh, r.Range(0.8f, 1.3f), 0.05f);
				w.Paint.Rod(line, widths, 8);
			}
		}) { Stone = false, Shines = true, Share = 0.12f, Apart = 6f };

		/// <summary>Bladders on the walls that swell and shine.</summary>
		public static readonly AreaPiece Pods = new AreaPiece("Pods", PiecePlace.Wall, (s, w, r) =>
		{
			for (int i = r.Range(3, 6); i > 0; i--)
			{
				float along = r.Range(-2f, 2f), up = r.Range(s.Walked ? 3.2f + s.Lift : 0.5f, Mathf.Max(3.4f + s.Lift, Mathf.Min(s.High - 1f, 16f))), size = r.Range(0.3f, 0.85f) * s.Wide;
				Vector3 at = w.OnCliff(s, along, up, w.Depth(s, along, up) + size * 0.45f);
				w.Clear.Pivot = new Vector4(at.x, at.y, at.z, 0f);
				w.Clear.Axis = new Vector4(0f, 1f, 0f, 0.04f);
				w.Clear.Colour = AreaWorks.Of(w.Magic, r.Range(0.6f, 1.2f), 2f);
				w.Clear.Ball(at, size, 14);
			}
			w.Clear.Still();
		}) { Stone = false, Shines = true, Share = 0.16f, Apart = 5f, Light = (s, w, add) => add(w.OnCliff(s, 0f, Mathf.Min(s.High * 0.5f, 7f), 4f), w.Magic * 0.5f, 11f) };
	}
}
