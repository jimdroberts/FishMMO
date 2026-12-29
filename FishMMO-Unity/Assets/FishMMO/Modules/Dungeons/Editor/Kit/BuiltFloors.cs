#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The built kit's floors, ceilings and what goes along their edges.</summary>
	/// <remarks>
	/// Floors are slabs on a grid of 1.25 m whose joints run along the cells' borders, <see cref="Joint"/> deep, so any two
	/// lie together. Ceilings meet at 4.5 m exactly and may only rise between.
	/// </remarks>
	internal static class BuiltFloors
	{
		private const DungeonSurface Floor = DungeonSurface.Floor, Ceiling = DungeonSurface.Ceiling, Trim = DungeonSurface.Trim, Rubble = DungeonSurface.Rubble, Wood = DungeonSurface.Wood, Iron = DungeonSurface.Iron;
		private const float Half = DungeonPlan.CellSize * 0.5f, Under = DungeonPlan.StoreyHeight - DungeonMesher.Slab, Slab = 1.25f;

		/// <summary>How far under the walked level the joints between slabs lie.</summary>
		internal const float Joint = 0.024f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			yield return Paved(far, "Floor Slabs", 1.4f, -0.3f, 0);
			yield return Paved(far, "Floor Mixed Slabs", 1.2f, 0f, 1);
			yield return Paved(far, "Floor Woven Slabs", 0.7f, 0f, 2);
			yield return Paved(far, "Floor Cracked", 0.8f, 0.9f, 3);
			yield return Paved(far, "Floor Sunken", 0.5f, 0.9f, 4);
			yield return Inlay(far);
			yield return Broken(far, 0);
			yield return Broken(far, 1);
			yield return Coffers(far);
			yield return Vault(far);
			yield return Blocks(far, false);
			yield return Blocks(far, true);
			yield return BrokenCeiling(far);
			yield return Beam(far, 0);
			yield return Beam(far, 1);
			yield return Bracket(far);
			yield return Railing(far, 0);
			yield return Railing(far, 1);
			yield return Edge(far, 0);
			yield return Edge(far, 1);
			yield return Hem(far);
		}

		private static Mason Begin(bool far, DungeonRole role, string name, float weight = 1f, float worn = 0f)
		{
			var m = new Mason(role, name, far);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			return m;
		}

		// ── Floors ────────────────────────────────────────────────────

		/// <summary>A slab lying in its joints, its edge cut and its face a hair up or down, or tipped.</summary>
		private static void Lay(Mason m, DungeonSurface surface, float x0, float x1, float z0, float z1, float sink = 0f, float tip = 0f)
		{
			float cut = Mathf.Min(0.03f, (x1 - x0) * 0.2f);
			m.Paint = new Vector2(m.Random.Range(0f, 2.4f), m.Random.Range(0f, 2.4f));
			// Sunk slabs show the sides of their neighbours; at the cell's border nothing sinks.
			float tx = m.Random.Range(-tip, tip), tz = m.Random.Range(-tip, tip);
			float Y(float x, float z) => -sink + tx * (x - x0) / (x1 - x0) + tz * (z - z0) / (z1 - z0) - Mathf.Max(0f, tx) - Mathf.Max(0f, tz);
			Vector3 a = new Vector3(x0, -Joint, z0), b = new Vector3(x1, -Joint, z0), c = new Vector3(x1, -Joint, z1), d = new Vector3(x0, -Joint, z1);
			Vector3 e = new Vector3(x0 + cut, Y(x0, z0), z0 + cut), f = new Vector3(x1 - cut, Y(x1, z0), z0 + cut), g = new Vector3(x1 - cut, Y(x1, z1), z1 - cut), h = new Vector3(x0 + cut, Y(x0, z1), z1 - cut);
			m.Facet(surface, Vector3.up, Vector3.right, e, f, g, h);
			Vector3 middle = (e + g) * 0.5f;
			void Side(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
			{
				Vector3 away = (p + q) * 0.5f - middle;
				away.y = 0f;
				bool sunk = r.y + s.y < p.y + q.y;
				m.Facet(surface, (sunk ? -away.normalized : away.normalized) + Vector3.up, Vector3.right, p, q, r, s);
			}
			Side(a, b, f, e);
			Side(b, c, g, f);
			Side(c, d, h, g);
			Side(d, a, e, h);
			m.Paint = Vector2.zero;
		}

		private static KitPiece Paved(bool far, string name, float weight, float worn, int kind)
		{
			Mason m = Begin(far, DungeonRole.Floor, name, weight, worn);
			// Which slab covers which quarter of a slab.
			const int n = 8;
			var used = new bool[n, n];
			var slabs = new List<RectInt>();
			for (int z = 0; z < n; z++)
			{
				for (int x = 0; x < n; x++)
				{
					if (used[x, z])
					{
						continue;
					}
					bool even = (x & 1) == 0 && (z & 1) == 0;
					int w = 2, d = 2;
					if (kind == 0)
					{
						// Long slabs, half a length over in every other row.
						w = (z / 2 & 1) == 1 && (x == 0 || x == 6) ? 2 : 4;
					}
					else if (kind == 1 && even)
					{
						int pick = m.Random.Range(0, 4);
						w = pick == 1 || pick == 3 ? 4 : 2;
						d = pick == 2 || pick == 3 ? 4 : 2;
					}
					else if (kind == 2)
					{
						// Laid across each other like a woven mat.
						bool along = (x / 4 + z / 4 & 1) == 0;
						w = along ? 4 : 2;
						d = along ? 2 : 4;
					}
					else if (kind > 2)
					{
						w = z == 0 || z == 6 ? 4 : 2;
					}
					w = Mathf.Min(w, n - x);
					d = Mathf.Min(d, n - z);
					bool free = true;
					for (int j = 0; j < d; j++)
					{
						for (int i = 0; i < w; i++)
						{
							free &= !used[x + i, z + j];
						}
					}
					if (!free)
					{
						w = d = 2;
					}
					for (int j = 0; j < d; j++)
					{
						for (int i = 0; i < w; i++)
						{
							used[x + i, z + j] = true;
						}
					}
					slabs.Add(new RectInt(x, z, w, d));
				}
			}
			const float unit = Slab * 0.5f;
			if (m.Far)
			{
				m.Face(Floor, Vector3.up, Vector3.right, new Vector3(-Half, 0f, -Half), new Vector3(Half, 0f, -Half), new Vector3(Half, 0f, Half), new Vector3(-Half, 0f, Half));
				slabs.Clear();
			}
			else
			{
				Bed(m);
			}
			foreach (RectInt slab in slabs)
			{
				float x0 = -Half + slab.xMin * unit, x1 = -Half + slab.xMax * unit, z0 = -Half + slab.yMin * unit, z1 = -Half + slab.yMax * unit;
				bool inner = slab.xMin > 0 && slab.yMin > 0 && slab.xMax < n && slab.yMax < n;
				bool heart = slab.xMin == 2 && slab.yMin == 4 || slab.xMin == 4 && slab.yMin == 2;
				if (kind == 4 && heart)
				{
					// One in shards, one gone down at a corner.
					if (slab.xMin == 2)
					{
						Crack(m, x0, x1, z0, z1);
						for (int i = 0; i < 3; i++)
						{
							m.Lump(Floor, new Vector3(m.Random.Range(x0 + 0.2f, x1 - 0.2f), 0f, m.Random.Range(z0 + 0.2f, z1 - 0.2f)), m.Random.Range(0.08f, 0.15f), 0.5f);
						}
					}
					else
					{
						Lay(m, Floor, x0, x1, z0, z1, 0.004f, 0.018f);
					}
				}
				else if (kind == 3 && (slab.xMin == 2 && slab.yMin == 2 || slab.xMin == 4 && slab.yMin == 6))
				{
					Crack(m, x0, x1, z0, z1);
				}
				else
				{
					Lay(m, Floor, x0, x1, z0, z1, m.Random.Range(0f, 0.006f), inner ? 0.012f : 0.006f);
				}
			}
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			return m.Piece;
		}

		/// <summary>
		/// What shows down the joints. It runs a finger under the neighbours, so no light comes up where two cells' slabs meet
		/// corner to edge.
		/// </summary>
		private static void Bed(Mason m)
		{
			const float r = Half + 0.01f, y = -Joint + 0.002f;
			m.Face(Floor, Vector3.up, Vector3.right, new Vector3(-r, y, -r), new Vector3(r, y, -r), new Vector3(r, y, r), new Vector3(-r, y, r));
		}

		/// <summary>A slab in three pieces, drawn a little apart.</summary>
		private static void Crack(Mason m, float x0, float x1, float z0, float z1)
		{
			float px = Mathf.Lerp(x0, x1, m.Random.Range(0.4f, 0.6f)), pz = Mathf.Lerp(z0, z1, m.Random.Range(0.4f, 0.6f));
			float a = Mathf.Lerp(x0, x1, m.Random.Range(0.15f, 0.4f)), b = Mathf.Lerp(z0, z1, m.Random.Range(0.6f, 0.85f)), c = Mathf.Lerp(x0, x1, m.Random.Range(0.6f, 0.9f));
			var heart = new Vector2(px, pz);
			Vector2 south = new Vector2(a, z0), east = new Vector2(x1, b), north = new Vector2(c, z1);
			if (m.Random.Chance(0.5f))
			{
				north = new Vector2(x0, b);
				Shard(m, heart, south, new Vector2(x1, z0), east);
				Shard(m, heart, east, new Vector2(x1, z1), new Vector2(x0, z1), north);
				Shard(m, heart, north, new Vector2(x0, z0), south);
				return;
			}
			Shard(m, heart, south, new Vector2(x1, z0), east);
			Shard(m, heart, east, new Vector2(x1, z1), north);
			Shard(m, heart, north, new Vector2(x0, z1), new Vector2(x0, z0), south);
		}

		/// <summary>A piece of a slab with its edges cut down to the joint.</summary>
		private static void Shard(Mason m, params Vector2[] outline)
		{
			Vector2 middle = Vector2.zero;
			foreach (Vector2 p in outline)
			{
				middle += p / outline.Length;
			}
			float sink = m.Random.Range(0f, 0.012f);
			var top = new Vector3[outline.Length];
			for (int i = 0; i < top.Length; i++)
			{
				Vector2 q = outline[i] + (middle - outline[i]).normalized * 0.045f;
				top[i] = new Vector3(q.x, -sink, q.y);
			}
			m.Paint = new Vector2(m.Random.Range(0f, 2.4f), m.Random.Range(0f, 2.4f));
			m.Face(Floor, Vector3.up, Vector3.right, top);
			for (int i = 0; i < top.Length; i++)
			{
				int j = (i + 1) % top.Length;
				Vector2 away = (outline[i] + outline[j]) * 0.5f - middle;
				m.Facet(Floor, new Vector3(away.x, 0.5f, away.y), Vector3.right, new Vector3(outline[i].x, -Joint, outline[i].y), new Vector3(outline[j].x, -Joint, outline[j].y), top[j], top[i]);
			}
			m.Paint = Vector2.zero;
		}

		/// <summary>Slabs about a square of dressed stone set on its corner.</summary>
		private static KitPiece Inlay(bool far)
		{
			Mason m = Begin(far, DungeonRole.Floor, "Floor Inlay", 0.35f, -0.7f);
			const float r = 1.25f, band = 0.22f;
			if (m.Far)
			{
				Vector3 P(float x, float z) => new Vector3(x, 0f, z);
				for (int i = 0; i < 4; i++)
				{
					// A quarter of it: the slabs outside, the band's side, the heart.
					int sx = i == 0 || i == 3 ? 1 : -1, sz = i < 2 ? 1 : -1;
					m.Face(Floor, Vector3.up, Vector3.right, P(sx * r, 0f), P(sx * Half, 0f), P(sx * Half, sz * Half));
					m.Face(Floor, Vector3.up, Vector3.right, P(0f, sz * r), P(sx * r, 0f), P(sx * Half, sz * Half), P(0f, sz * Half));
					m.Face(Trim, Vector3.up, Vector3.right, P(sx * r, 0f), P(0f, sz * r), P(0f, sz * (r - band)), P(sx * (r - band), 0f));
					m.Face(Floor, Vector3.up, Vector3.right, P(0f, 0f), P(sx * (r - band), 0f), P(0f, sz * (r - band)));
				}
				m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
				return m.Piece;
			}
			Bed(m);
			for (int i = 0; i < 4; i++)
			{
				// The outer corners, two slabs each, and the four sides of the square's band.
				int sx = i == 0 || i == 3 ? 1 : -1, sz = i < 2 ? 1 : -1;
				Shard(m, new Vector2(sx * r, 0f), new Vector2(sx * Half, 0f), new Vector2(sx * Half, sz * Half), new Vector2(sx * r, sz * Half), new Vector2(sx * r, sz * r));
				Shard(m, new Vector2(0f, sz * r), new Vector2(sx * r, sz * r), new Vector2(sx * r, sz * Half), new Vector2(0f, sz * Half));
				Shard(m, new Vector2(sx * r, 0f), new Vector2(sx * r, sz * r), new Vector2(0f, sz * r));
				Vector2 a = new Vector2(sx * r, 0f), b = new Vector2(0f, sz * r);
				Vector2 c = b * ((r - band) / r), d = a * ((r - band) / r);
				Strip(m, a, b, c, d);
				Shard(m, Vector2.zero, d, c);
			}
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			return m.Piece;
		}

		private static void Strip(Mason m, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
		{
			Vector2 way = (b - a).normalized, over = (d - a).normalized;
			Vector2 cross = new Vector2(-way.y, way.x);
			cross = Vector2.Dot(cross, over) < 0f ? -cross : cross;
			// Cut off along its long sides; its mitred ends lie against the next one's.
			const float cut = 0.018f;
			Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
			Vector2 e = a + cross * cut + way * cut, f = b + cross * cut - way * cut, g = c - cross * cut + way * cut, h = d - cross * cut - way * cut;
			m.Face(Trim, Vector3.up, V(way, 0f), V(e, 0f), V(f, 0f), V(g, 0f), V(h, 0f));
			m.Facet(Trim, Vector3.up, V(way, 0f), V(a, -Joint), V(b, -Joint), V(f, 0f), V(e, 0f));
			m.Facet(Trim, Vector3.up, V(way, 0f), V(d, -Joint), V(c, -Joint), V(g, 0f), V(h, 0f));
		}

		/// <summary>A floor fallen in: slabs up to a ragged rim, and the thickness of the floor under it.</summary>
		private static KitPiece Broken(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.BrokenFloor, "Broken Floor " + (variant + 1));
			const int n = KitShapes.HoleSides;
			for (int i = 0; i < n; i += variant == 0 || m.Far ? 2 : 1)
			{
				int next = i + (variant == 0 || m.Far ? 2 : 1);
				Vector2 a = KitShapes.Hole(i), b = KitShapes.Hole(next), c = KitShapes.Rim(next), d = KitShapes.Rim(i);
				if (m.Far)
				{
					Vector2 e = KitShapes.Hole(i + 1), f = KitShapes.Rim(i + 1);
					m.Face(Floor, Vector3.up, Vector3.right, new Vector3(e.x, 0f, e.y), new Vector3(b.x, 0f, b.y), new Vector3(c.x, 0f, c.y), new Vector3(f.x, 0f, f.y), new Vector3(d.x, 0f, d.y), new Vector3(a.x, 0f, a.y));
				}
				else if (variant == 0)
				{
					// The shared corner between belongs to both rims.
					Vector2 e = KitShapes.Hole(i + 1), f = KitShapes.Rim(i + 1);
					// From the corner between, which the hole pushes in: a fan from any other would cover part of the hole.
					Shard(m, e, b, c, f, d, a);
				}
				else
				{
					Shard(m, a, b, c, d);
				}
			}
			for (int i = 0; i < n; i++)
			{
				Vector2 a = KitShapes.Hole(i), b = KitShapes.Hole(i + 1);
				float Bulge(int k) => 1f + ((k * 7 % n * 5 + variant * 3) % 7 - 3) * 0.018f;
				Vector2 a1 = a * Bulge(i), b1 = b * Bulge((i + 1) % n);
				var toward = new Vector3(-a.x - b.x, 0f, -a.y - b.y);
				var along = new Vector3(b.x - a.x, 0f, b.y - a.y);
				if (m.Far)
				{
					m.Facet(Rubble, toward, along, new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y), new Vector3(b.x, -DungeonMesher.Slab, b.y), new Vector3(a.x, -DungeonMesher.Slab, a.y));
					continue;
				}
				m.Facet(Rubble, toward, along, new Vector3(a.x, -Joint, a.y), new Vector3(b.x, -Joint, b.y), new Vector3(b1.x, -0.2f, b1.y), new Vector3(a1.x, -0.2f, a1.y));
				m.Facet(Rubble, toward, along, new Vector3(a1.x, -0.2f, a1.y), new Vector3(b1.x, -0.2f, b1.y), new Vector3(b.x, -DungeonMesher.Slab, b.y), new Vector3(a.x, -DungeonMesher.Slab, a.y));
			}
			// Broken beams' ends out of the rim.
			for (int i = 0; i < 3; i++)
			{
				float a = (i * 137f + variant * 40f) % 360f;
				m.Turned(Vector3.zero, a);
				m.Block(Iron, new Vector3(-0.02f, -0.3f, 1.5f), new Vector3(0.02f, -0.26f, 2.2f), 0.008f, Mason.Faces.All & ~Mason.Faces.Back);
			}
			m.Home();
			KitShapes.HoleSolid(m, 0f, -DungeonMesher.Slab, false);
			return m.Piece;
		}

		// ── Ceilings ──────────────────────────────────────────────────

		private static void Lid(Mason m) => m.Solid(-Half, Half, Under, Under + 0.25f, -Half, Half);

		private static KitPiece Coffers(bool far)
		{
			Mason m = Begin(far, DungeonRole.Ceiling, "Ceiling Coffers", 0.6f, -0.5f);
			// Looked at from below: the frame's X stays, its Y runs along Z and its -Z is down.
			m.Stand(new Vector3(0f, Under, 0f), Vector3.right, Vector3.forward, Vector3.up);
			var holes = new List<Rect>();
			for (int k = 0; k < 4; k++)
			{
				holes.Add(new Rect((k & 1) == 0 ? -2.15f : 0.25f, k < 2 ? -2.15f : 0.25f, 1.9f, 1.9f));
			}
			if (m.Far)
			{
				m.Plane(Trim, -Half, Half, -Half, Half, 0f);
				foreach (Rect hole in holes)
				{
					m.Plane(Ceiling, hole.xMin, hole.xMax, hole.yMin, hole.yMax, -0.004f);
				}
			}
			else
			{
				m.Plane(Trim, -Half, Half, -Half, Half, 0f, holes);
				foreach (Rect hole in holes)
				{
					m.Pocket(Trim, Ceiling, hole, 0f, 0.13f);
					m.Boss(Trim, hole.center.x - 0.2f, hole.center.x + 0.2f, hole.center.y - 0.2f, hole.center.y + 0.2f, 0.13f, 0.11f, 0.13f);
				}
			}
			m.Home();
			Lid(m);
			return m.Piece;
		}

		private static float Swell(float x, float z)
		{
			float u = 1f - x * x / (Half * Half), v = 1f - z * z / (Half * Half);
			return 0.36f * Mathf.Sqrt(Mathf.Max(0f, u * v)) * (0.6f + 0.4f * Mathf.Min(1f, u * v * 2f));
		}

		/// <summary>A shallow vault with two ribs crossing under a boss.</summary>
		private static KitPiece Vault(bool far)
		{
			Mason m = Begin(far, DungeonRole.Ceiling, "Ceiling Vault", 1.2f, -0.2f);
			int n = m.Far ? 2 : 4;
			float X(int i) => -Half + i * DungeonPlan.CellSize / n;
			m.Sheet(Ceiling, n, n, (i, j) => new Vector3(X(i), Under + Swell(X(i), X(j)), X(j)), (i, j) => new Vector2(X(i), X(j)), Vector3.down, rising: (i, j) => i < n / 2 == j < n / 2);
			const float w = 0.12f, drop = 0.15f;
			for (int k = 0; k < 2; k++)
			{
				Vector3 way = new Vector3(1f, 0f, k == 0 ? 1f : -1f).normalized, side = new Vector3(-way.z, 0f, way.x);
				for (int i = 0; i < n; i++)
				{
					Vector3 P(int step, float across, float down)
					{
						// Its corners stand over the vault's own, so they bend together.
						float t = Mathf.Clamp(X(step), -Half + 0.02f, Half - 0.02f);
						Vector3 p = new Vector3(t, 0f, k == 0 ? t : -t) + side * across;
						p.x = Mathf.Clamp(p.x, -Half, Half);
						p.z = Mathf.Clamp(p.z, -Half, Half);
						p.y = Under + Swell(t, t) - down;
						return p;
					}
					float foot = m.Far ? 0f : w * 0.55f;
					if (!m.Far)
					{
						m.Facet(Trim, Vector3.down, way, P(i, -foot, drop), P(i, foot, drop), P(i + 1, foot, drop), P(i + 1, -foot, drop));
					}
					for (int e = -1; e <= 1; e += 2)
					{
						m.Facet(Trim, side * e + Vector3.down * 0.7f, way, P(i, e * foot, drop), P(i + 1, e * foot, drop), P(i + 1, e * w, -0.03f), P(i, e * w, -0.03f));
					}
					for (int e = -1; e <= 1; e += 2)
					{
						// Its ends, seen where a higher ceiling lies beside this one's corner.
						if (e < 0 ? i > 0 : i < n - 1)
						{
							continue;
						}
						int at = e < 0 ? 0 : n;
						if (m.Far)
						{
							m.Facet(Trim, way * e, side, P(at, -w, -0.03f), P(at, 0f, drop), P(at, w, -0.03f));
						}
						else
						{
							m.Facet(Trim, way * e, side, P(at, -w, -0.03f), P(at, -foot, drop), P(at, foot, drop), P(at, w, -0.03f));
						}
					}
				}
			}
			if (!m.Far)
			{
				float top = Under + Swell(0f, 0f);
				m.Turn(Trim, new Vector3(0f, top - 0.25f, 0f), new[] { new Vector2(0.1f, 0f), new Vector2(0.23f, 0.09f), new Vector2(0.23f, 0.25f) }, 6, true);
			}
			Lid(m);
			return m.Piece;
		}

		/// <summary>Flat blocks; some of them gone when it is worn.</summary>
		private static KitPiece Blocks(bool far, bool worn)
		{
			Mason m = Begin(far, DungeonRole.Ceiling, worn ? "Ceiling Cracked" : "Ceiling Blocks", worn ? 0.8f : 0.9f, worn ? 0.9f : -0.2f);
			m.Stand(new Vector3(0f, Under, 0f), Vector3.right, Vector3.forward, Vector3.up);
			// Clear of the cell's edges, where its neighbour's blocks lie whole.
			var gap = Rect.MinMaxRect(-1.2f, 0f, 1.3f, Slab);
			if (m.Far)
			{
				m.Plane(Ceiling, -Half, Half, -Half, Half, 0f);
			}
			const float cut = 0.03f, joint = 0.02f;
			// Behind the joints, where the rows' ends do not meet each other.
			if (!m.Far)
			{
				m.Plane(Ceiling, -Half, Half, -Half, Half, joint + 0.01f, worn ? new List<Rect> { gap } : null);
			}
			for (int j = 0; j < 4 && !m.Far; j++)
			{
				float z0 = -Half + j * Slab, z1 = z0 + Slab;
				// Rows of two blocks, and of one that bears from wall to wall.
				float[] cuts = worn && j == 2 ? new[] { -Half, gap.xMin, gap.xMax, Half } : (j & 1) == 0 ? new[] { -Half, 0f, Half } : new[] { -Half, Half };
				for (int i = 0; i + 1 < cuts.Length; i++)
				{
					float x0 = cuts[i], x1 = cuts[i + 1];
					if (worn && j == 2 && i == 1)
					{
						Broken(m, gap, joint);
						continue;
					}
					// Joints rise into the slab: a block's face is the ceiling's level and never under it.
					m.Face(Ceiling, Vector3.back, Vector3.right, new Vector3(x0 + cut, z0 + cut, 0f), new Vector3(x1 - cut, z0 + cut, 0f), new Vector3(x1 - cut, z1 - cut, 0f), new Vector3(x0 + cut, z1 - cut, 0f));
					float dx0 = x0 <= -Half ? 0f : joint, dx1 = x1 >= Half ? 0f : joint, dz0 = z0 <= -Half ? 0f : joint, dz1 = z1 >= Half ? 0f : joint;
					Vector3 a = new Vector3(x0, z0, Mathf.Min(dx0, dz0)), b = new Vector3(x1, z0, Mathf.Min(dx1, dz0)), c = new Vector3(x1, z1, Mathf.Min(dx1, dz1)), d = new Vector3(x0, z1, Mathf.Min(dx0, dz1));
					Vector3 e = new Vector3(x0 + cut, z0 + cut, 0f), f = new Vector3(x1 - cut, z0 + cut, 0f), g = new Vector3(x1 - cut, z1 - cut, 0f), h = new Vector3(x0 + cut, z1 - cut, 0f);
					m.Facet(Ceiling, Vector3.back, Vector3.right, a, b, f, e);
					m.Facet(Ceiling, Vector3.back, Vector3.right, b, c, g, f);
					m.Facet(Ceiling, Vector3.back, Vector3.right, c, d, h, g);
					m.Facet(Ceiling, Vector3.back, Vector3.right, d, a, e, h);
				}
			}
			m.Home();
			Lid(m);
			return m.Piece;
		}

		/// <summary>
		/// A block that has lost its face: a ragged hollow, deepest in its middle, with its rim in the joints its neighbours' edges end in. Of the
		/// ceiling's own stone: any other shows as a patch.
		/// </summary>
		private static void Broken(Mason m, Rect gap, float joint)
		{
			const int n = 5, k = 3;
			var points = new Vector3[(n + 1) * (k + 1)];
			for (int j = 0; j <= k; j++)
			{
				for (int i = 0; i <= n; i++)
				{
					bool rim = i == 0 || j == 0 || i == n || j == k;
					float x = Mathf.Lerp(gap.xMin, gap.xMax, i / (float)n), y = Mathf.Lerp(gap.yMin, gap.yMax, j / (float)k);
					points[j * (n + 1) + i] = rim ? new Vector3(x, y, joint) : new Vector3(x + m.Random.Range(-0.15f, 0.15f), y + m.Random.Range(-0.12f, 0.12f), m.Random.Range(0.05f, 0.17f));
				}
			}
			m.Sheet(Ceiling, n, k, (i, j) => points[j * (n + 1) + i], (i, j) => new Vector2(points[j * (n + 1) + i].x, points[j * (n + 1) + i].y), Vector3.back, crease: 16f);
		}

		/// <summary>What is left of a ceiling round the hole over it.</summary>
		private static KitPiece BrokenCeiling(bool far)
		{
			Mason m = Begin(far, DungeonRole.BrokenCeiling, "Broken Ceiling");
			for (int i = 0; i < KitShapes.HoleSides; i++)
			{
				Vector2 a = KitShapes.Hole(i), b = KitShapes.Hole(i + 1), c = KitShapes.Rim(i + 1), d = KitShapes.Rim(i);
				Vector2 e = Vector2.Lerp(a, d, 0.35f), f = Vector2.Lerp(b, c, 0.35f);
				if (m.Far)
				{
					m.Face(Ceiling, Vector3.down, Vector3.right, V(a), V(b), V(c), V(d));
					continue;
				}
				m.Face(Ceiling, Vector3.down, Vector3.right, V(e), V(f), V(c), V(d));
				m.Face(Rubble, Vector3.down, Vector3.right, V(a), V(b), V(f), V(e));
			}
			KitShapes.HoleSolid(m, Under + 0.25f, Under, true);
			return m.Piece;

			Vector3 V(Vector2 p) => new Vector3(p.x, Under, p.y);
		}

		// ── Edges ─────────────────────────────────────────────────────

		private static KitPiece Beam(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.Beam, variant == 0 ? "Beam Moulded" : "Beam Plain", 1f, variant == 0 ? -0.3f : 0.3f);
			const float w = 0.24f, low = Under - 0.4f;
			var outline = m.Far
				? new[] { new Vector2(-w + 0.03f, low), new Vector2(-w, Under) }
				: variant == 0
				? new[] { new Vector2(-w + 0.09f, low), new Vector2(-w + 0.03f, low + 0.1f), new Vector2(-w + 0.03f, low + 0.27f), new Vector2(-w, low + 0.31f), new Vector2(-w, Under) }
				: new[] { new Vector2(-w + 0.05f, low), new Vector2(-w, low + 0.05f), new Vector2(-w, Under) };
			for (int s = 0; s < 2; s++)
			{
				m.Turned(Vector3.zero, s * 180f);
				m.Moulding(Trim, -Half, Half, outline);
			}
			m.Home();
			float half = -outline[0].x;
			BuiltFrames.Ends(m, Trim, outline);
			m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-Half, low, -half), new Vector3(Half, low, -half), new Vector3(Half, low, half), new Vector3(-Half, low, half));
			m.Solid(-Half, Half, low, Under, -w, w);
			return m.Piece;
		}

		private static KitPiece Bracket(bool far)
		{
			Mason m = Begin(far, DungeonRole.BeamBracket, "Beam Bracket");
			const float w = 0.15f, z0 = 0.42f, z1 = 1.02f, y1 = Under - 0.4f, y0 = y1 - 0.62f;
			// The curve under it, foot to head, and its two cheeks.
			int n = m.Far ? 1 : 2;
			Vector2 last = Vector2.zero;
			for (int i = 0; i <= n; i++)
			{
				float a = i * Mathf.PI * 0.5f / n;
				var p = new Vector2(z0 + 0.06f + (z1 - z0 - 0.06f) * (1f - Mathf.Cos(a)), y0 + (y1 - 0.09f - y0) * Mathf.Sin(a));
				if (i > 0)
				{
					m.Facet(Trim, new Vector3(0f, -1f, 0.6f), Vector3.right, new Vector3(-w, last.y, last.x), new Vector3(w, last.y, last.x), new Vector3(w, p.y, p.x), new Vector3(-w, p.y, p.x));
					for (int s = -1; s <= 1; s += 2)
					{
						m.Facet(Trim, Vector3.right * s, Vector3.forward, new Vector3(s * w, last.y, z0), new Vector3(s * w, last.y, last.x), new Vector3(s * w, p.y, p.x), new Vector3(s * w, p.y, z0));
					}
				}
				last = p;
			}
			// Its foot and its back: a chipped post does not hide them.
			m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-w, y0, z0), new Vector3(w, y0, z0), new Vector3(w, y0, z0 + 0.06f), new Vector3(-w, y0, z0 + 0.06f));
			m.Block(Trim, new Vector3(-w, y0, z0), new Vector3(w, y1, z1), 0f, Mason.Faces.Front);
			m.Block(Trim, new Vector3(-w - 0.03f, y1 - 0.09f, z0), new Vector3(w + 0.03f, y1, z1 + 0.05f), 0f, Mason.Faces.All & ~Mason.Faces.Over);
			return m.Piece;
		}

		/// <summary>A square one with a belly: two or three faces of it are ever seen.</summary>
		internal static void Baluster(Mason m, Vector3 foot, float high)
		{
			const float d = 1.414f;
			m.Turn(DungeonSurface.Trim, foot, m.Far
				? new[] { new Vector2(0.06f * d, 0f), new Vector2(0.06f * d, high) }
				: new[] { new Vector2(0.052f * d, 0f), new Vector2(0.085f * d, high * 0.36f), new Vector2(0.05f * d, high) }, 4);
		}

		private static KitPiece Railing(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.Railing, variant == 0 ? "Railing Balusters" : "Railing Broken", variant == 0 ? 1f : 0.6f, variant == 0 ? -0.4f : 0.9f);
			const float z0 = -0.26f, z1 = -0.04f, top = DungeonMesher.RailHeight;
			// Beside a short flight one stands over another: its underside is seen there.
			m.Block(Trim, new Vector3(-Half, -Joint, z0), new Vector3(Half, 0.12f, z1), 0.02f, Mason.Faces.All & ~Mason.Faces.Sides);
			m.Block(Trim, new Vector3(-Half, top - 0.13f, z0 - 0.02f), new Vector3(Half, top, z1 + 0.02f), 0.03f, Mason.Faces.All & ~Mason.Faces.Sides);
			// The uprights stand out past the rails, so from the storey below one looks up at their undersides.
			m.Block(Trim, new Vector3(-0.17f, 0.12f, z0 - 0.03f), new Vector3(0.17f, top - 0.13f, z1 + 0.03f), 0.025f);
			for (int s = -1; s <= 1; s += 2)
			{
				// Closed where a railing ends; where it runs on they stand inside each other.
				float x = s * (Half - 0.09f);
				m.Block(Trim, new Vector3(x - 0.09f, 0.12f, z0 - 0.02f), new Vector3(x + 0.09f, top - 0.13f, z1 + 0.02f), 0.02f);
				foreach ((float y0, float y1, float more, float bevel) in new[] { (-Joint, 0.12f, 0f, 0.02f), (top - 0.13f, top, 0.02f, 0.03f) })
				{
					// The rail's own outline, its cut edges too.
					float x1 = s * Half, a = z0 - more, b = z1 + more, c = m.Far ? 0f : bevel, low = more > 0f ? c : 0f;
					m.Face(Trim, Vector3.right * s, Vector3.forward, new Vector3(x1, y0 + low, a), new Vector3(x1, y0, a + low), new Vector3(x1, y0, b - low), new Vector3(x1, y0 + low, b), new Vector3(x1, y1 - c, b), new Vector3(x1, y1, b - c), new Vector3(x1, y1, a + c), new Vector3(x1, y1 - c, a));
				}
				for (int i = 0; i < 4; i++)
				{
					if (variant == 1 && (s < 0 && (i == 1 || i == 2) || s > 0 && i == 3))
					{
						continue;
					}
					Baluster(m, new Vector3(s * (0.48f + i * 0.46f), 0.12f, (z0 + z1) * 0.5f), top - 0.25f);
				}
			}
			m.Solid(-Half, Half, 0f, top, z0, z1);
			return m.Piece;
		}

		/// <summary>The thickness of a floor where it ends over a drop, seen from out there.</summary>
		private static KitPiece Edge(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.SlabEdge, variant == 0 ? "Floor Edge" : "Floor Edge Worn", 1f, variant == 0 ? -0.2f : 0.8f);
			m.Turned(Vector3.zero, 180f);
			float low = -DungeonMesher.Slab;
			// From afar a floor has no joints and lies level to its border: the edge rises to meet it there.
			var line = m.Far
				? new[] { new Vector2(0f, low), new Vector2(0f, -0.2f), new Vector2(-0.07f, -0.13f), new Vector2(-0.07f, -Joint), new Vector2(0f, 0f) }
				: new[] { new Vector2(0f, low), new Vector2(-0.04f, low), new Vector2(-0.04f, low + 0.1f), new Vector2(0f, low + 0.14f), new Vector2(0f, -0.2f), new Vector2(-0.07f, -0.13f), new Vector2(-0.07f, -Joint), new Vector2(0f, -Joint) };
			if (variant == 0)
			{
				m.Moulding(Trim, -Half, Half, line);
			}
			else
			{
				// Before the joints of the floor's own stones, which end at the edge.
				const float proud = 0.012f;
				m.Moulding(Trim, -Half, 0.4f, line, false, true);
				m.Moulding(Trim, 1.1f, Half, line, true);
				m.Moulding(Rubble, 0.4f, 1.1f, new[] { new Vector2(0f, low), new Vector2(-proud, low), new Vector2(-proud, m.Far ? 0f : -0.004f), new Vector2(0f, m.Far ? 0f : -0.004f) }, true, true);
				if (!m.Far)
				{
					// It stands higher than the joint behind it, and is seen from the floor as well.
					m.Face(Rubble, Vector3.forward, Vector3.right, new Vector3(0.4f, -Joint - 0.01f, 0f), new Vector3(1.1f, -Joint - 0.01f, 0f), new Vector3(1.1f, -0.004f, 0f), new Vector3(0.4f, -0.004f, 0f));
				}
			}
			for (int s = -1; s <= 1; s += 2)
			{
				// Round the corner of a floor there is another edge, not the rest of this one: its mouldings are closed there.
				float x = s * Half;
				m.Facet(Trim, Vector3.right * s, Vector3.forward, new Vector3(x, -0.2f, 0f), new Vector3(x, -0.13f, -0.07f), new Vector3(x, -Joint, -0.07f), new Vector3(x, m.Far ? 0f : -Joint, 0f));
				if (!m.Far)
				{
					m.Facet(Trim, Vector3.right * s, Vector3.forward, new Vector3(x, low, 0f), new Vector3(x, low, -0.04f), new Vector3(x, low + 0.1f, -0.04f), new Vector3(x, low + 0.14f, 0f));
				}
			}
			m.Home();
			m.Solid(-Half, Half, low, 0f, -0.25f, 0f);
			return m.Piece;
		}

		private static KitPiece Hem(bool far)
		{
			Mason m = Begin(far, DungeonRole.WallHem, "Wall Hem");
			const float z = -DungeonMesher.HalfWall, low = -DungeonMesher.Slab;
			m.Moulding(Trim, -Half, Half, new[] { new Vector2(z - 0.06f, low), new Vector2(z - 0.06f, low + 0.16f), new Vector2(z, low + 0.24f), new Vector2(z, 0f) }, true, true);
			m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-Half, low, z - 0.06f), new Vector3(Half, low, z - 0.06f), new Vector3(Half, low, 0f), new Vector3(-Half, low, 0f));
			for (int s = -1; s <= 1; s += 2)
			{
				// Where two of them stand round a corner from each other their ends are seen past the post.
				m.Face(Trim, Vector3.right * s, Vector3.forward, new Vector3(s * Half, low, z), new Vector3(s * Half, low, 0f), new Vector3(s * Half, 0f, 0f), new Vector3(s * Half, 0f, z));
			}
			m.Solid(-Half, Half, low, 0f, z, 0f);
			return m.Piece;
		}
	}
}
#endif
