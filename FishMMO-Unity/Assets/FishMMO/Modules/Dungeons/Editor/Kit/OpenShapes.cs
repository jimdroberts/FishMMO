#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What makes a cliff of one kind of rock unlike the others: what stands out of its face, hangs from it and grows on it.</summary>
	/// <remarks>
	/// The net behind only bears the light on the ends. Everything here stays off its cell's sides, off the place in the middle
	/// where a torch hangs on a flat one, and above the way in of a pierced one.
	/// </remarks>
	internal static partial class OpenCliffs
	{
		/// <summary>One cliff being dressed.</summary>
		private sealed class Face
		{
			public Mason M;
			public DungeonRandom Random;
			public OpenRelief Relief;
			public KitShape Shape;
			public int Variant;
			public bool Flat;
			/// <summary>The lowest something may hang at a place along it.</summary>
			public Func<float, float> Over;
			/// <summary>How far into the cell anything may reach.</summary>
			public float Room;

			public float Top => Relief.Top;

			/// <summary>Whether a thing so wide may stand there without covering where a torch hangs.</summary>
			public bool Free(float x, float y, float wide, float tall) => (!Flat || Mathf.Abs(x) - wide > 0.4f || y - tall > 2.5f || y + tall < 1.2f) && y - tall >= Over(x) - 0.01f;
		}

		private static void Shape(Face f)
		{
			switch (f.Shape)
			{
				case KitShape.Basalt:
					Columns(f);
					break;
				case KitShape.Ice:
					Icicles(f);
					break;
				case KitShape.Wood:
					Roots(f);
					break;
				case KitShape.Karst:
					Blades(f);
					break;
				case KitShape.Crystal:
					Crystals(f);
					break;
				case KitShape.Salt:
					Cubes(f);
					break;
				case KitShape.Coral:
					Coral(f);
					break;
				case KitShape.Metal:
					Plates(f);
					break;
				case KitShape.LavaTube:
				case KitShape.Regolith:
					Boulders(f);
					break;
				default:
					if (f.Variant == 4)
					{
						Remnant(f);
					}
					else if (f.Variant == 3)
					{
						Boulders(f);
					}
					else if (f.Variant == 5 && f.Flat)
					{
						Fallen(f);
					}
					break;
			}
		}

		// ── Basalt ────────────────────────────────────────────────────

		/// <summary>
		/// A column of six sides standing or hanging before the face, a flat side to the room. The sides nobody sees are left
		/// out. Its top is broken off a little aslant, and ground lies on it.
		/// </summary>
		/// <param name="free">It stands by itself, not against a face.</param>
		/// <param name="over">The height one may see its back from, where it stands up over a terrace's edge.</param>
		private static void Column(Mason m, DungeonRandom random, Vector3 foot, float r, float top, float turn, bool hangs, bool corner = false, bool free = false, float over = float.MaxValue)
		{
			// How far back its sides run, whatever its own size: into the rock behind it, or one looks in past them.
			const float backing = -0.26f;
			bool cut = !corner && !free;
			var way = new Vector2[6];
			for (int i = 0; i < 6; i++)
			{
				float a = i * Mathf.PI / 3f + turn;
				way[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
			}
			float leanX = random.Range(-0.14f, 0.14f), leanZ = random.Range(-0.05f, 0.14f), y0 = foot.y;
			int joint = 0;
			while (y0 < top - 0.01f)
			{
				// All its pieces are as wide as each other, or one looks in at the joints: the paint is what shows where one ends.
				m.Paint = new Vector2(random.Range(0f, 2f), random.Range(0f, 2f));
				float y1 = y0 + (joint == 0 ? random.Range(0.8f, 2.6f) : random.Range(1.3f, 2.8f));
				y1 = m.Far || y1 > top - 0.6f ? top : y1;
				bool last = y1 >= top;
				Vector3 P(int i, float y, float at)
				{
					Vector2 w = way[(i % 6 + 6) % 6];
					float z = foot.z + w.y * at;
					if (cut && w.y > -0.1f)
					{
						z = over < top ? Mathf.Clamp(foot.z, backing, -0.04f) : Mathf.Max(z, backing);
					}
					return new Vector3(foot.x + w.x * at, y + (last && y > y0 ? leanX * w.x + leanZ * (z - foot.z) / at : 0f), z);
				}
				for (int i = 0; i < 6; i++)
				{
					Vector2 n = (way[i] + way[(i + 1) % 6]).normalized;
					if (corner ? n.x + n.y < 1.4f : free || n.y < -0.2f)
					{
						m.Facet(Wall, new Vector3(n.x, 0f, n.y), new Vector3(-n.y, 0f, n.x), P(i, y0, r), P(i + 1, y0, r), P(i + 1, y1, r), P(i, y1, r));
					}
				}
				void Cap(float y, Vector3 toward, DungeonSurface surface)
				{
					if (m.Far && !corner)
					{
						// The half before the face.
						m.Facet(surface, toward, Vector3.right, P(3, y, r), P(4, y, r), P(5, y, r), P(0, y, r));
						return;
					}
					m.Facet(surface, toward, Vector3.right, P(0, y, r), P(1, y, r), P(2, y, r), P(3, y, r), P(4, y, r), P(5, y, r));
				}
				if (last)
				{
					Cap(y1, Vector3.up, top > RockProfile.Storey * 0.3f ? Ground : Wall);
					if (cut && over < y1)
					{
						Vector3 a = P(3, y1, r), b = P(0, y1, r);
						m.Facet(Wall, Vector3.forward, Vector3.right, new Vector3(a.x, over - 0.1f, a.z), new Vector3(b.x, over - 0.1f, b.z), b, a);
					}
				}
				if (hangs && joint == 0)
				{
					Cap(y0, Vector3.down, Wall);
				}
				y0 = y1;
				joint++;
			}
			m.Paint = Vector2.zero;
		}

		/// <summary>Three columns where two cliffs of them meet: they stay behind the planes the cliffs end on.</summary>
		private static void CornerColumns(Mason m, DungeonRandom random, float top)
		{
			Column(m, random, new Vector3(-0.42f, -0.06f, -0.42f), 0.38f, top + random.Range(-0.6f, 0.3f), Mathf.PI / 12f, top <= RockProfile.Storey, true);
			if (m.Far)
			{
				return;
			}
			Column(m, random, new Vector3(-0.27f, -0.06f, -0.66f), 0.23f, top * random.Range(0.4f, 0.95f), 0f, top <= RockProfile.Storey, true);
			Column(m, random, new Vector3(-0.66f, -0.06f, -0.27f), 0.23f, top * random.Range(0.3f, 0.8f), Mathf.PI / 6f, top <= RockProfile.Storey, true);
		}

		private static void Columns(Face f)
		{
			DungeonRandom random = f.Random;
			// Only a bank's head has anybody behind it.
			float over = f.Top <= RockProfile.Storey ? f.Top : float.MaxValue;
			void Stand(float x, float r, float front)
			{
				float low = f.Over(x), deep = r * 0.866f;
				if (f.Top - low < 1f)
				{
					// Over the way in of a bank there is no room for one to hang.
					return;
				}
				bool whole = random.Chance(f.Variant == 2 ? 0.35f : 0.6f);
				float high = whole ? f.Top + random.Range(-0.1f, 0.35f) : Mathf.Max(low + 1f, f.Top * random.Range(0.35f, 0.92f));
				// A bank may stand on a cliff's edge: closed below as well.
				bool hangs = low > 0f, under = hangs || f.Top <= RockProfile.Storey;
				// One that stands has bodies going by it: no farther out than they can come.
				front = hangs ? front : Mathf.Min(front, 0.84f);
				Column(f.M, random, new Vector3(x, hangs ? low + random.Range(0f, 0.9f) : -0.06f, deep - front), r, high, 0f, under, over: over);
			}
			// The one things hang on is wide and stands where every wall's middle does.
			float from = 0f;
			if (f.Flat)
			{
				Column(f.M, random, new Vector3(0f, -0.06f, 0.75f * 0.866f - 0.5f), 0.75f, f.Top + 0.15f, 0f, f.Top <= RockProfile.Storey, over: over);
				from = 0.62f;
			}
			for (int s = -1; s <= 1; s += 2)
			{
				for (float x = from; x < 2.3f;)
				{
					float r = Mathf.Min(random.Range(0.32f, 0.46f), (2.44f - x) * 0.5f + 0.06f);
					if (r < 0.2f)
					{
						break;
					}
					float at = Mathf.Min(x + r * 0.8f, 2.44f - r);
					Stand(s * at, r, random.Range(0.56f, f.Room - 0.04f));
					x = at + r * 0.74f;
				}
			}
			// Broken pieces of columns lie at the foot.
			for (int i = 0; i < 2 && f.Over(0f) <= 0f && f.Top > RockProfile.Storey && !f.M.Far; i++)
			{
				float x = random.Range(-2f, 2f), r = random.Range(0.14f, 0.2f);
				Column(f.M, random, new Vector3(x, -0.06f, -(f.Room - r)), r, random.Range(0.14f, 0.4f), random.Range(0f, 1f), false, free: true);
			}
		}

		// ── Ice ───────────────────────────────────────────────────────

		/// <summary>Rows of icicles under what stands out, the longest in the middle of each.</summary>
		private static void Icicles(Face f)
		{
			DungeonRandom random = f.Random;
			int rows = f.Top > RockProfile.Storey ? 3 : 2;
			for (int row = 0; row < rows; row++)
			{
				float y = f.Top * (row + 1f) / rows - (row == rows - 1 ? 0.3f : random.Range(0.3f, 0.9f)), middle = random.Range(-1.3f, 1.3f), wide = random.Range(0.7f, 1.15f);
				if (y < f.Over(middle) + 0.9f || !f.Free(middle, y, wide + 0.15f, 0.25f))
				{
					continue;
				}
				// The lip they hang from.
				Shelf(f, middle, wide + 0.15f, y);
				int count = f.M.Far ? 2 : 8;
				for (int i = 0; i < count; i++)
				{
					float u = (i + 0.5f + random.Range(-0.25f, 0.25f)) / count * 2f - 1f, x = Mathf.Clamp(middle + u * wide, -2.3f, 2.3f);
					float length = (1.15f - Mathf.Abs(u)) * random.Range(0.35f, 1.35f), r = (f.M.Far ? 0.15f : 0.035f) + length * 0.05f;
					length = Mathf.Min(length, y - f.Over(x) - 0.2f);
					float z = -Mathf.Min(f.Relief.Depth(x, y) + 0.1f, f.Room - r);
					if (length < 0.15f || !f.Free(x, y - length * 0.5f, r, length * 0.5f + 0.1f))
					{
						continue;
					}
					f.M.Turn(Trim, new Vector3(x, y + 0.03f, z), f.M.Far ? new[] { new Vector2(0f, -length), new Vector2(r, 0f) } : new[] { new Vector2(0f, -length), new Vector2(r * 0.55f, -length * 0.6f), new Vector2(r, 0f) }, f.M.Far ? 3 : 5, smooth: true, twist: random.Value());
				}
			}
		}

		/// <summary>A lip of rock or ice across the face with ground on it, nothing at both its ends.</summary>
		private static void Shelf(Face f, float middle, float wide, float y)
		{
			int n = f.M.Far ? 2 : 5, rows = f.M.Far ? 2 : 3;
			float a = Mathf.Max(-2.4f, middle - wide), b = Mathf.Min(2.4f, middle + wide);
			f.M.Sheet(Trim, n, rows, (i, j) =>
			{
				// The light one goes straight from its edge back into the rock.
				j = j == rows ? 3 : j;
				float x = Mathf.Lerp(a, b, i / (float)n), fat = Mathf.Sin(Mathf.PI * i / n), d = f.Relief.Depth(x, y);
				float front = Mathf.Min(f.Room, d + 0.03f + 0.24f * fat);
				return j == 0 ? new Vector3(x, y - 0.16f * fat, -(d - 0.1f)) : j == 1 ? new Vector3(x, y - 0.03f * fat, -front) : j == 2 ? new Vector3(x, y + 0.12f * fat, -(front - 0.05f)) : new Vector3(x, y + 0.24f * fat + 0.01f, -(d - 0.12f));
			}, (i, j) => new Vector2(Mathf.Lerp(a, b, i / (float)n), j * 0.2f), new Vector3(0f, 0.3f, -1f), crease: 50f);
		}

		// ── Roots and boughs ──────────────────────────────────────────

		/// <summary>Roots come over the head and feel their way down the face, and part.</summary>
		private static void Roots(Face f)
		{
			DungeonRandom random = f.Random;
			int count = f.M.Far ? 2 : 3;
			for (int k = 0; k < count; k++)
			{
				float x = -2f + 4f * (k + random.Range(0.2f, 0.8f)) / count, end = Mathf.Max(f.Over(x) + 0.2f, random.Chance(0.5f) ? -0.1f : f.Top * random.Range(0.1f, 0.55f)), r = random.Range(0.09f, 0.17f), drift = random.Range(-0.12f, 0.12f), sway = random.Range(0f, 6f);
				int n = f.M.Far ? 3 : Mathf.Max(5, Mathf.RoundToInt((f.Top - end) / 1.05f) + 2);
				var points = new Vector3[n + 1];
				var thick = new float[n + 1];
				Vector3 On(float px, float py, float t) => new Vector3(px, py, -Mathf.Min(f.Room - t, f.Relief.Depth(px, Mathf.Max(0f, py)) + t * 0.45f));
				for (int i = 0; i <= n; i++)
				{
					float t = Mathf.Max(0f, (i - 1f) / (n - 1f)), y = Mathf.Lerp(f.Top - 0.02f, end, t);
					float px = Mathf.Clamp(x + drift * (f.Top - y) + 0.22f * Mathf.Sin(sway + y * 1.35f), -2.25f, 2.25f);
					thick[i] = Mathf.Lerp(r, end <= 0f ? r * 0.55f : 0.012f, t);
					// Clear of where a torch hangs.
					if (f.Flat && y > 0.2f && y < 3.9f && Mathf.Abs(px) < 0.6f || f.Flat && y < 3.9f && px * x < 0f)
					{
						px = x < 0f ? -0.6f : 0.6f;
					}
					points[i] = i == 0 ? new Vector3(px, f.Top - 0.02f, -0.05f) : On(px, y, thick[i]);
				}
				OpenRoots.Along(f.M, Wood, points, thick, f.M.Far ? 3 : 4);
				// One leaves it halfway down.
				int at = n / 2;
				if (f.M.Far || points[at].y < f.Over(points[at].x) + 1f)
				{
					continue;
				}
				float to = random.Chance(0.5f) ? -1f : 1f, fall = random.Range(0.6f, 1.6f), fork = Mathf.Clamp(points[at].x + to * random.Range(0.4f, 0.8f), -2.2f, 2.2f);
				Vector3 a = points[at], c = On(fork, Mathf.Max(f.Over(fork) + 0.1f, a.y - fall), 0.02f), b = On((a.x + c.x) * 0.5f + to * 0.1f, (a.y + c.y) * 0.5f + 0.1f, 0.05f);
				if (f.Free(b.x, b.y, 0.1f, fall * 0.5f) && f.Free(c.x, c.y, 0.1f, 0.1f))
				{
					OpenRoots.Along(f.M, Wood, new[] { a, b, c }, new[] { thick[at] * 0.7f, 0.045f, 0.008f }, 4);
				}
			}
			// A trunk lies along the edge above, and its broken bough stands up.
			float left = random.Range(-2.35f, -1.6f), right = random.Range(1.2f, 2.35f), y0 = f.Top + 0.08f;
			OpenRoots.Along(f.M, Wood, new[] { new Vector3(left, y0, -0.3f), new Vector3((left + right) * 0.5f, y0 + 0.07f, -0.42f), new Vector3(right, y0 + 0.02f, -0.24f) }, new[] { 0.2f, 0.17f, 0.12f }, f.M.Far ? 3 : 5, true);
			if (!f.M.Far)
			{
				float x = Mathf.Lerp(left, right, random.Range(0.3f, 0.7f));
				OpenRoots.Along(f.M, Wood, new[] { new Vector3(x, y0 + 0.05f, -0.38f), new Vector3(x + 0.14f, y0 + 0.3f, -0.5f), new Vector3(x + 0.1f, y0 + 0.46f, -0.62f) }, new[] { 0.07f, 0.045f, 0.02f }, 4, true);
			}
		}

		// ── Limestone, crystal and salt ───────────────────────────────

		/// <summary>Blades of rock left standing along the head.</summary>
		private static void Blades(Face f)
		{
			DungeonRandom random = f.Random;
			for (int i = 0; i < 6; i++)
			{
				float x = -2.05f + i * 0.82f + random.Range(-0.12f, 0.12f), r = random.Range(0.18f, 0.27f), h = random.Range(0.36f, 0.62f), turn = random.Value();
				x = Mathf.Clamp(x, r - 2.45f, 2.45f - r);
				// Its foot stays on the head: one looks up at it from below.
				float z = r + 0.02f - Mathf.Min(f.Relief.Depth(x - r, f.Top), f.Relief.Depth(x + r, f.Top));
				f.M.Turn(Wall, new Vector3(x, f.Top - 0.06f, z), f.M.Far ? new[] { new Vector2(r, 0f), new Vector2(0f, h) } : new[] { new Vector2(r, 0f), new Vector2(r * 0.55f, h * 0.55f), new Vector2(0f, h) }, f.M.Far ? 3 : 4, twist: turn);
			}
		}

		/// <summary>A crystal: six sides and a point, leaning any way out of the rock.</summary>
		private static void Crystal(Mason m, DungeonRandom random, Vector3 at, Vector3 way, float r, float length, bool grounded = false)
		{
			Vector3 y = way.normalized, x = Vector3.Cross(y, Vector3.forward).normalized, z = Vector3.Cross(x, y);
			m.Stand(at, x, y, z);
			float neck = length * random.Range(0.68f, 0.84f);
			// One that stands in the ground needs no end there.
			var outline = m.Far ? new[] { new Vector2(0f, -r), new Vector2(r, neck), new Vector2(0f, length) } : grounded ? new[] { new Vector2(r * 0.86f, -r), new Vector2(r, neck), new Vector2(0f, length) } : new[] { new Vector2(0f, -r * 1.3f), new Vector2(r * 0.86f, -r * 0.7f), new Vector2(r, neck), new Vector2(0f, length) };
			m.Turn(Trim, Vector3.zero, outline, m.Far ? 3 : 6, twist: random.Value());
			m.Home();
		}

		private static void Crystals(Face f)
		{
			DungeonRandom random = f.Random;
			int nests = f.Top > RockProfile.Storey ? 5 : 3;
			for (int k = 0; k < nests; k++)
			{
				bool low = k < 2 && f.Over(0f) <= 0f;
				float x = low ? (k == 0 ? -1f : 1f) * random.Range(1.2f, 1.9f) : random.Range(-1.8f, 1.8f), y = low ? -0.02f : k == nests - 1 ? f.Top - 0.1f : f.Top * random.Range(0.4f, 0.9f);
				if (!low && y < f.Over(x) + 0.6f)
				{
					continue;
				}
				float d = f.Relief.Depth(x, Mathf.Max(0f, y)), size = random.Range(0.6f, 1.1f);
				int count = f.M.Far ? 2 : low ? 5 : 4;
				for (int i = 0; i < count; i++)
				{
					float a = (i + random.Range(0.1f, 0.9f)) / count * 2f - 1f, length = size * (1.25f - Mathf.Abs(a) * 0.7f) * random.Range(0.7f, 1f), r = length * random.Range(0.1f, 0.17f);
					// Up along the rock, or out of it as far as there is room.
					var way = new Vector3(a * 0.9f, 1f, -random.Range(0f, 0.3f));
					float reach = -way.normalized.z * length + r, z = Mathf.Min(d, f.Room - reach);
					if (k == nests - 1)
					{
						length = Mathf.Min(length, 0.62f);
					}
					if (f.Free(x + a * length * 0.8f, y + length * 0.5f, 0.2f, length * 0.5f + 0.1f) || low && Mathf.Abs(x) > 1.3f)
					{
						Crystal(f.M, random, new Vector3(x + a * 0.16f, y, -z), way, r, length, y < 0f && f.Top > RockProfile.Storey || k == nests - 1);
					}
				}
			}
		}

		/// <summary>Cubes grown out of the face and into each other.</summary>
		private static void Cubes(Face f)
		{
			DungeonRandom random = f.Random;
			int nests = f.Top > RockProfile.Storey ? 6 : 4;
			for (int k = 0; k < nests; k++)
			{
				float x = random.Range(-1.85f, 1.85f), y = k == 0 ? 0.2f : f.Top * random.Range(0.08f, 0.97f);
				for (int i = 0; i < (f.M.Far ? 1 : 3); i++)
				{
					float size = i == 0 ? random.Range(0.3f, 0.52f) : random.Range(0.13f, 0.28f), cx = x + (i == 0 ? 0f : random.Range(-0.45f, 0.45f)), cy = y + (i == 0 ? 0f : random.Range(-0.4f, 0.4f));
					cy = Mathf.Max(cy, k == 0 ? 0f : f.Over(cx) + size);
					if (!f.Free(cx, cy, size * 0.75f, size * 0.75f) || Mathf.Abs(cx) + size * 0.75f > 2.4f)
					{
						continue;
					}
					float d = Mathf.Min(f.Room, f.Relief.Depth(cx, Mathf.Clamp(cy, 0f, f.Top)) + size * random.Range(0.25f, 0.55f));
					f.M.Turned(new Vector3(cx, cy, -d), random.Range(-14f, 14f));
					f.M.Block(Trim, new Vector3(-size * 0.5f, -size * 0.5f, 0.05f), new Vector3(size * 0.5f, size * 0.5f, size), 0.02f, All & ~Mason.Faces.Back);
					f.M.Home();
				}
			}
		}

		// ── Coral ─────────────────────────────────────────────────────

		/// <summary>Coral grows in gardens: on every spot a dome, and shelves, pipes or a fan crowded round it.</summary>
		private static void Coral(Face f)
		{
			DungeonRandom random = f.Random;
			bool far = f.M.Far;
			int spots = f.Top > RockProfile.Storey ? 4 : 3;
			for (int k = 0; k < spots; k++)
			{
				// Two at the foot, one on the head, the others where they like on the face.
				float x = k < 2 ? (k == 0 ? -1f : 1f) * random.Range(1.05f, 1.8f) : random.Range(-1.6f, 1.6f), y = k < 2 ? 0f : k == spots - 1 ? f.Top - 0.15f : f.Top * random.Range(0.36f, 0.82f), size = k < 2 ? random.Range(1f, 1.4f) : k == spots - 1 ? 0.6f : random.Range(0.8f, 1.2f), hand = random.Chance(0.5f) ? -1f : 1f;
				if (y < f.Over(x) + (k < 2 ? 0f : 0.3f))
				{
					continue;
				}
				Dome(x, y, size * 0.38f);
				if (!far)
				{
					Dome(x + hand * size * 0.42f, y - (k < 2 ? 0f : 0.12f), size * 0.22f);
				}
				float beside = x - hand * size * 0.5f;
				switch (k % 3)
				{
					case 0:
						Fan(beside, y, size);
						if (!far)
						{
							Shelves(x + hand * 0.1f, y + size * 0.5f, size * 0.4f);
						}
						break;
					case 1:
						Pipes(beside, y, size);
						Fan(x + hand * 0.2f, y + size * 0.3f, size * 0.8f);
						break;
					default:
						Shelves(beside, y + 0.1f, size * 0.46f);
						if (!far)
						{
							Pipes(x + hand * size * 0.3f, y + size * 0.1f, size * 0.7f);
						}
						break;
				}
			}
			float On(float x, float y, float reach) => -Mathf.Min(f.Room - reach, f.Relief.Depth(x, Mathf.Clamp(y, 0f, f.Top)) + 0.02f);
			bool Fits(float x, float y, float wide, float high) => Mathf.Abs(x) + wide < 2.4f && y + high < f.Top + 0.55f && f.Free(x, y + high * 0.5f, wide, high * 0.5f);
			void Dome(float x, float y, float r)
			{
				if (Fits(x, y, r, r * 1.2f))
				{
					// Round below as well: one looks up at the ones on the face.
					f.M.Turn(Trim, new Vector3(x, y, On(x, y, r)), far ? new[] { new Vector2(0f, -r * 0.5f), new Vector2(r, r * 0.35f), new Vector2(0f, r * 1.15f) } : r < 0.3f ? new[] { new Vector2(0f, -r * 0.5f), new Vector2(r, r * 0.35f), new Vector2(0f, r * 1.15f) } : new[] { new Vector2(0f, -r * 0.5f), new Vector2(r, r * 0.2f), new Vector2(r * 0.72f, r * 0.9f), new Vector2(0f, r * 1.15f) }, far ? 4 : r < 0.3f ? 5 : 7, smooth: true, twist: random.Value());
				}
			}
			void Shelves(float x, float y, float r)
			{
				for (int i = 0; i < (far ? 1 : y > 1f ? 2 : 3); i++)
				{
					float cx = x + (i - 1f) * r * 0.5f, cy = y + i * r * 0.55f, own = r * random.Range(0.75f, 1.05f);
					if (Fits(cx, cy, own, 0.1f))
					{
						f.M.Turn(Trim, new Vector3(cx, cy, On(cx, cy, own)), new[] { new Vector2(0f, -own * 0.45f), new Vector2(own, 0f), new Vector2(0f, 0.03f) }, far ? 4 : 7, smooth: false, twist: random.Value());
					}
				}
			}
			void Pipes(float x, float y, float size)
			{
				for (int i = 0; i < (far ? 1 : 3); i++)
				{
					float r = random.Range(0.07f, 0.12f), h = size * random.Range(0.5f, 1f), px = x + (i - 1f) * 0.2f;
					if (Fits(px, y, r * 1.3f, h))
					{
						// Its mouth turns in, so one sees a hollow pipe.
						f.M.Turn(Trim, new Vector3(px, y, On(px, y, r * 1.35f)), far ? new[] { new Vector2(0f, -r), new Vector2(r * 1.3f, h) } : new[] { new Vector2(0f, -r * 1.5f), new Vector2(r * 1.3f, h), new Vector2(r * 0.7f, h - 0.05f) }, far ? 3 : 4, head: true, smooth: true);
					}
				}
			}
			void Fan(float x, float y, float size)
			{
				int arms = far ? 2 : 5;
				for (int i = 0; i < arms; i++)
				{
					float a = (i + 0.5f) / arms * 2f - 1f, h = size * (1.15f - Mathf.Abs(a) * 0.5f);
					var tip = new Vector2(x + a * size * 0.62f, y + h);
					if (Fits((x + tip.x) * 0.5f, y, Mathf.Abs(a) * size * 0.31f + 0.05f, h))
					{
						float z = On(x, y, 0.12f);
						OpenRoots.Along(f.M, Trim, new[] { new Vector3(x, y - 0.05f, z + 0.08f), new Vector3(x + a * size * 0.2f, y + h * 0.36f, z - 0.05f), new Vector3(tip.x, tip.y, z - 0.02f) }, new[] { 0f, far ? 0.09f : 0.07f, 0f }, 3);
					}
				}
			}
		}

		// ── Metal ─────────────────────────────────────────────────────

		/// <summary>Ribs up the face and bands across it, and the rivets that hold them.</summary>
		private static void Plates(Face f)
		{
			DungeonRandom random = f.Random;
			float front = Mathf.Min(f.Room - 0.05f, 0.76f);
			void Rivet(float x, float y, float z)
			{
				if (!f.M.Far)
				{
					BuiltFrames.Rivet(f.M, Iron, new Vector3(x, y, z), Vector3.back, 0.058f, 0.034f);
				}
			}
			for (int s = -1; s <= 1; s += 2)
			{
				float x = s * (f.Flat ? 1.35f : random.Range(1.2f, 1.7f)), low = Mathf.Max(0f, f.Over(x));
				f.M.Block(Iron, new Vector3(x - 0.16f, low, -front), new Vector3(x + 0.16f, f.Top + 0.12f, -0.3f), 0f, All & ~Mason.Faces.Back & ~(low > 0f || f.Top <= RockProfile.Storey ? 0 : Mason.Faces.Below));
				float beside = 0.09f;
				for (float y = low + 0.35f; y < f.Top; y += 0.72f, beside = -beside)
				{
					Rivet(x + beside, y, -front);
				}
			}
			for (int k = 0; k < (f.Top > RockProfile.Storey ? 3 : 2); k++)
			{
				float y = k == 0 ? 0.45f : k * 3.6f + random.Range(-0.3f, 0.3f);
				y = Mathf.Min(y, f.Top - 0.3f);
				if (y < f.Over(0f) + 0.15f)
				{
					continue;
				}
				f.M.Block(Iron, new Vector3(-2.47f, y - 0.13f, -(front - 0.06f)), new Vector3(2.47f, y + 0.13f, -0.3f), 0f, All & ~Mason.Faces.Back);
				for (float x = -2.2f; x < 2.3f; x += 0.88f)
				{
					Rivet(x, y, -(front - 0.06f));
				}
			}
		}

		// ── Loose stone and old walls ─────────────────────────────────

		/// <summary>What fell off the face lies along its foot, half in the ground.</summary>
		private static void Boulders(Face f)
		{
			DungeonRandom random = f.Random;
			// None on a bank: it may stand on a cliff's edge, and they would hang in the air.
			for (int i = 0; i < 6 && f.Top > RockProfile.Storey; i++)
			{
				float x = random.Range(-2.1f, 2.1f), size = random.Range(0.36f, 0.85f), reach = size * 0.75f;
				if (f.Over(x) <= 0f && ((i & 1) == 0 || !f.M.Far))
				{
					f.M.Lump(Rubble, new Vector3(x, size * 0.2f, -Mathf.Min(f.Relief.Depth(x, 0.2f) + size * 0.1f, f.Room - reach)), size, 0.85f);
				}
			}
		}

		/// <summary>Blocks that broke out of the face, where they came down: one leans on the other.</summary>
		private static void Fallen(Face f)
		{
			DungeonRandom random = f.Random;
			for (int i = 0; i < 3; i++)
			{
				float x = i == 0 ? 1.45f : i == 1 ? 0.75f : -1.7f, wide = i == 0 ? random.Range(0.45f, 0.55f) : random.Range(0.22f, 0.34f), high = i == 0 ? random.Range(0.5f, 0.7f) : random.Range(0.22f, 0.36f), tilt = random.Range(0.12f, 0.3f) * (i == 0 ? -1f : 1f);
				var at = new Vector3(x, high * 0.35f, 0f);
				float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
				OpenGround.Stone(f.M, random, Wall, new Vector3(-wide, -high * 0.5f, -f.Room + 0.02f), new Vector3(wide, high * 0.5f, -0.4f), 0.16f, p => at + new Vector3(p.x * c - p.y * s, p.x * s + p.y * c, p.z), true);
			}
		}

		/// <summary>The courses that are left of a wall somebody once built against the cliff.</summary>
		private static void Remnant(Face f)
		{
			DungeonRandom random = f.Random;
			const float z = 0.42f;
			float course = f.M.Far ? 1.26f : 0.42f;
			float a = random.Range(-2.35f, -2.1f), b = random.Range(1.5f, 2.35f), peak = random.Range(-1f, 1f), high = random.Range(2.6f, 3.6f);
			float Left(float x) => high * (1f - 0.24f * Mathf.Abs(x - peak)) + 0.35f * Mathf.Sin(x * 5f);
			for (int row = 0; row * course < high + 0.4f; row++)
			{
				float x = a + ((row & 1) == 0 ? 0f : 0.3f);
				while (x < b)
				{
					float w = f.M.Far ? 4.7f : random.Range(0.6f, 1.05f), to = Mathf.Min(b, x + w), y = row * course;
					if (to - x > 0.2f && y + course * 0.5f < Left((x + to) * 0.5f))
					{
						float proud = random.Range(0.36f, 0.42f);
						f.M.Paint = new Vector2(random.Range(0f, 2f), 0f);
						f.M.Block(Trim, new Vector3(x + 0.008f, y + 0.006f, -z - proud), new Vector3(to - 0.008f, y + course - 0.006f, -z + 0.2f), 0f, Mason.Faces.Front | Mason.Faces.Sides | Mason.Faces.Over | (row > 0 ? Mason.Faces.Below : 0));
					}
					x = to;
				}
			}
			f.M.Paint = Vector2.zero;
		}
	}
}
#endif
