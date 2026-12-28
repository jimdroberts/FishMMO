#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What grows on the rock of a cave: spikes of ice and dripstone, blades of crystal, and what lives on a reef. None of it
	/// draws a random number of its own, so the light version of a piece grows the same things in the same places.
	/// </summary>
	internal static class CaveGrowth
	{
		/// <summary>From this radius on a thing is still there in the light version.</summary>
		private const float Seen = 0.1f;

		/// <summary>Two ways square to a third.</summary>
		private static void Square(Vector3 way, out Vector3 side, out Vector3 over)
		{
			side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			over = Vector3.Cross(side, way);
		}

		/// <summary>A round spike drawn out by dripping: wide where it hangs, thin for most of its length.</summary>
		public static void Spike(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float length, float r, float slim = 0.5f)
		{
			if (m.Far && r < Seen)
			{
				return;
			}
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			int sides = m.Far ? 3 : r > 0.12f ? 5 : r > 0.065f ? 4 : 3;
			// Its root lies in the rock, which is never as even as the root is.
			Vector3 foot = root - way * (r * 0.6f + (m.Far ? 0.15f : 0f)), knee = root + way * (length * 0.32f), tip = root + way * length;
			Vector3 Ring(int i)
			{
				float a = i * Mathf.PI * 2f / sides;
				return side * Mathf.Cos(a) + over * Mathf.Sin(a);
			}
			if (way.y > 0.5f || m.Far && surface != DungeonSurface.Ceiling)
			{
				// One that stands on the ground may stand over a hole in it, and a light wall may lie back from the root of one that hangs off it.
				var sole = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					sole[i] = foot + Ring(i) * r;
				}
				m.Facet(surface, -way, side, sole);
			}
			for (int i = 0; i < sides; i++)
			{
				Vector3 p = Ring(i), q = Ring(i + 1), np = p + way * (r / length), nq = q + way * (r / length);
				if (m.Far)
				{
					m.Round(surface, p + q, way, new[] { foot + p * r, foot + q * r, tip }, new[] { np, nq, p + q });
					continue;
				}
				m.Round(surface, p + q, way, new[] { foot + p * r, foot + q * r, knee + q * (r * slim), knee + p * (r * slim) }, new[] { p + way * 0.8f, q + way * 0.8f, nq, np });
				m.Round(surface, p + q, way, new[] { knee + p * (r * slim), knee + q * (r * slim), tip }, new[] { np, nq, p + q });
			}
		}

		/// <summary>A six-sided blade with a point.</summary>
		public static void Blade(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float length, float r, float turn = 0f)
		{
			r = Mathf.Min(r, length * 0.15f);
			if (m.Far && r < Seen)
			{
				return;
			}
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			int sides = m.Far ? 3 : r > 0.13f ? 6 : r > 0.062f ? 4 : 3;
			// Long and even, with a short point: one that tapers all the way looks like a leaf.
			float shoulder = Mathf.Max(length * 0.72f, length - r * 1.9f);
			Vector3 Ring(int i)
			{
				float a = turn + i * Mathf.PI * 2f / sides;
				return side * Mathf.Cos(a) + over * (Mathf.Sin(a) * 0.8f);
			}
			// The point does not stand over the middle: one side of it is always longer.
			Vector3 tip = root + way * length + Ring(0) * (r * 0.35f);
			for (int i = 0; i < sides; i++)
			{
				Vector3 p = Ring(i), q = Ring(i + 1);
				if (m.Far)
				{
					m.Facet(surface, p + q, way, root + p * (r * 1.3f), root + q * (r * 1.3f), tip);
					continue;
				}
				m.Facet(surface, p + q, way, root + p * (r * 0.95f), root + q * (r * 0.95f), root + way * shoulder + q * r, root + way * shoulder + p * r);
				m.Facet(surface, p + q + way, way, root + way * shoulder + p * r, root + way * shoulder + q * r, tip);
			}
		}

		/// <summary>Blades out of one root, the longest in the middle. <paramref name="spread"/> is how far they lean from <paramref name="way"/>.</summary>
		public static void Cluster(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float length, float r, int count, float spread, float turn)
		{
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			for (int i = 0; i < count; i++)
			{
				float a = turn + i * 2.4f, off = i == 0 ? 0.1f : 0.55f + 0.45f * (i / (float)count), size = i == 0 ? 1f : 0.86f - 0.55f * (i / (float)count);
				Vector3 out_ = side * Mathf.Cos(a) + over * Mathf.Sin(a);
				Blade(m, surface, root + out_ * (r * off * 1.5f) - way * (r * 0.8f), way + out_ * (spread * off), length * size, r * (0.55f + 0.45f * size), a);
			}
		}

		/// <summary>
		/// A curtain of dripstone hanging along a line: in folds, each of its lower corners as long as chance had it. Seen from
		/// both its sides. <paramref name="along"/> gives the places it hangs from by 0 to 1.
		/// </summary>
		public static void Drape(Mason m, DungeonSurface surface, System.Func<float, Vector3> along, float length, float fold, float lowest, int seed)
		{
			int n = m.Far ? 4 : 9;
			Vector3 run = along(1f) - along(0f), way = new Vector3(run.x, 0f, run.z).normalized, off = new Vector3(-way.z, 0f, way.x);
			Vector3 Top(int i) => along(i / (float)n) + off * (fold * 0.4f * Mathf.Sin(i * 2.1f + seed)) + Vector3.up * 0.12f;
			Vector3 Low(int i)
			{
				Vector3 top = Top(i);
				float t = i / (float)n, long_ = length * Mathf.Sqrt(Mathf.Sin(t * Mathf.PI) + 0.02f) * (0.62f + 0.38f * CaveRock.Hash(i, 1, seed)) + 0.12f;
				return new Vector3(top.x, Mathf.Max(lowest, top.y - long_), top.z) + off * (fold * Mathf.Sin(i * 2.1f + seed));
			}
			Vector3 Out(int i) => (off + way * (0.7f * Mathf.Cos(i * 2.1f + seed))).normalized;
			m.Facet(surface, -way, Vector3.up, Top(0) - off * 0.02f, Top(0) + off * 0.02f, Low(0));
			m.Facet(surface, way, Vector3.up, Top(n) - off * 0.02f, Top(n) + off * 0.02f, Low(n));
			for (int i = 0; i < n; i++)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					// A little thick above, so that each side covers the back of the other.
					var face = new[] { Top(i) + off * (0.02f * side), Top(i + 1) + off * (0.02f * side), Low(i + 1), Low(i) };
					Vector3 a = Out(i) * side, b = Out(i + 1) * side;
					// Not quite flat: each half has its own.
					m.Round(surface, a + b, Vector3.up, new[] { face[0], face[1], face[2] }, new[] { a, b, b });
					m.Round(surface, a + b, Vector3.up, new[] { face[0], face[2], face[3] }, new[] { a, b, a });
				}
				if (m.Far)
				{
					// The light rock it hangs from may lie farther back than its root.
					m.Facet(surface, Vector3.up, way, Top(i) - off * 0.02f, Top(i + 1) - off * 0.02f, Top(i + 1) + off * 0.02f, Top(i) + off * 0.02f);
				}
			}
		}

		/// <summary>A plate of coral growing level out of something, thick at its root and thin at its rim.</summary>
		public static void Plate(Mason m, DungeonSurface surface, Vector3 middle, float r, float turn)
		{
			if (m.Far && r < 0.55f)
			{
				return;
			}
			int n = m.Far ? 5 : 6;
			Vector3 Rim(int i)
			{
				float a = turn + i % n * Mathf.PI * 2f / n, w = r * (0.8f + 0.2f * Mathf.Sin(a * 3f + turn * 5f));
				return middle + new Vector3(Mathf.Cos(a) * w, 0.05f * r * Mathf.Sin(a * 2f + turn), Mathf.Sin(a) * w);
			}
			Vector3 top = middle + Vector3.down * (0.1f * r), foot = middle + Vector3.down * (0.42f * r);
			for (int i = 0; i < n; i++)
			{
				Vector3 p = Rim(i), q = Rim(i + 1), np = (p - middle).normalized, nq = (q - middle).normalized;
				m.Round(surface, Vector3.up, Vector3.right, new[] { top, p, q }, new[] { Vector3.up, Vector3.up - np * 0.25f, Vector3.up - nq * 0.25f });
				m.Round(surface, Vector3.down + np, Vector3.right, new[] { foot, p, q }, new[] { Vector3.down, Vector3.down + np * 0.5f, Vector3.down + nq * 0.5f });
			}
		}

		/// <summary>A head of coral: the round half of a ball, lying on something that looks along <paramref name="way"/>.</summary>
		public static void Dome(Mason m, DungeonSurface surface, Vector3 middle, Vector3 way, float r, float high, float turn)
		{
			if (m.Far && r < 0.5f)
			{
				return;
			}
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			int n = m.Far ? 5 : 6;
			Vector3 P(int i, float up, out Vector3 normal)
			{
				float a = turn + i % n * Mathf.PI * 2f / n, w = r * (0.9f + 0.12f * Mathf.Sin(a * 2f + turn * 3f)), c = Mathf.Cos(up), s = Mathf.Sin(up);
				Vector3 out_ = side * Mathf.Cos(a) + over * Mathf.Sin(a);
				normal = (out_ * (c / r) + way * (s / high)).normalized;
				return middle + out_ * (w * c) + way * (high * s);
			}
			for (int i = 0; i < n; i++)
			{
				Vector3 a = P(i, -0.2f, out Vector3 na), b = P(i + 1, -0.2f, out Vector3 nb), c = P(i + 1, 0.7f, out Vector3 nc), d = P(i, 0.7f, out Vector3 nd);
				m.Round(surface, na + nb, side, new[] { a, b, c, d }, new[] { na, nb, nc, nd });
				m.Round(surface, way, side, new[] { d, c, middle + way * high }, new[] { nd, nc, way });
			}
		}

		/// <summary>A sponge like a vase, open at its end.</summary>
		public static void Tube(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float length, float r)
		{
			if (m.Far && r < 0.14f)
			{
				return;
			}
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			int sides = m.Far || r < 0.125f ? 4 : 5;
			Vector3 end = root + way * length;
			Vector3 Ring(int i)
			{
				float a = i * Mathf.PI * 2f / sides;
				return side * Mathf.Cos(a) + over * Mathf.Sin(a);
			}
			for (int i = 0; i < sides; i++)
			{
				Vector3 p = Ring(i), q = Ring(i + 1);
				m.Round(surface, p + q, way, new[] { root + p * (r * 0.55f), root + q * (r * 0.55f), end + q * r, end + p * r }, new[] { p, q, q, p });
				m.Round(surface, way - p - q, way, new[] { end + p * r, end + q * r, end - way * (r * 2.2f) }, new[] { way - p, way - q, way });
			}
		}

		/// <summary>A sea fan: flat, and seen from both its sides.</summary>
		public static void Fan(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, Vector3 across, float size)
		{
			if (m.Far && size < 1f)
			{
				return;
			}
			way = way.normalized;
			across = (across - way * Vector3.Dot(across, way)).normalized;
			Vector3 normal = Vector3.Cross(way, across);
			int n = m.Far ? 3 : 6;
			var rim = new Vector3[n + 2];
			rim[0] = root;
			for (int i = 0; i <= n; i++)
			{
				float a = Mathf.Lerp(-1.15f, 1.15f, i / (float)n), w = size * (i % 2 == 0 ? 1f : 0.88f);
				rim[i + 1] = root + way * (Mathf.Cos(a) * w) + across * (Mathf.Sin(a) * w * 0.8f) + normal * (0.08f * size * Mathf.Sin(a * 2f));
			}
			// Thick at its root and closed at its edges, so that nobody sees the back of either side.
			m.Facet(surface, rim[1] - rim[n + 1], way, root - normal * 0.03f, root + normal * 0.03f, rim[1]);
			m.Facet(surface, rim[n + 1] - rim[1], way, root - normal * 0.03f, root + normal * 0.03f, rim[n + 1]);
			for (int i = 1; i <= n; i++)
			{
				m.Facet(surface, normal, way, root + normal * 0.03f, rim[i], rim[i + 1]);
				m.Facet(surface, -normal, way, root - normal * 0.03f, rim[i], rim[i + 1]);
			}
		}

		/// <summary>Coral like antlers.</summary>
		public static void Antlers(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float size, int count, float turn)
		{
			if (m.Far)
			{
				return;
			}
			way = way.normalized;
			Square(way, out Vector3 side, out Vector3 over);
			for (int i = 0; i < count; i++)
			{
				float a = turn + i * 2.4f;
				Vector3 out_ = side * Mathf.Cos(a) + over * Mathf.Sin(a), main = (way + out_ * 0.7f).normalized;
				Horn(m, surface, root, main, size, size * 0.13f, way.y < 0.95f);
				Horn(m, surface, root + main * (size * 0.4f), (main + way * 0.9f - out_ * 0.2f).normalized, size * 0.55f, size * 0.085f);
			}
		}

		private static void Horn(Mason m, DungeonSurface surface, Vector3 root, Vector3 way, float length, float r, bool sole = false)
		{
			Square(way, out Vector3 side, out Vector3 over);
			const int sides = 3;
			Vector3 end = root + way * length;
			for (int i = 0; i < sides; i++)
			{
				float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
				Vector3 p = side * Mathf.Cos(a) + over * Mathf.Sin(a), q = side * Mathf.Cos(b) + over * Mathf.Sin(b);
				m.Round(surface, p + q, way, new[] { root + p * r, root + q * r, end }, new[] { p, q, way + p + q });
			}
			if (sole)
			{
				// What it grows on may lie back from its root: one would look in from below.
				Vector3 half = side * (-0.5f * r), wide = over * (0.866f * r);
				m.Facet(surface, -way, side, root + side * r, root + half + wide, root + half - wide);
			}
		}
	}
}
#endif
