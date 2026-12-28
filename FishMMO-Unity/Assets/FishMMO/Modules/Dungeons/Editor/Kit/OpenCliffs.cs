#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The edges of open ground: cliffs two storeys high, the banks under terraces, their corners and the ways in through them.
	/// </summary>
	/// <remarks>
	/// Ground lies on every ledge, against the foot and over the head, so rock and country are one. The outside's own rim
	/// (DungeonCrag) reaches in over the head, and a terrace's floor begins at the back of a bank's: a head ends on its cell's
	/// side, at exactly its storey's height.
	/// </remarks>
	internal static partial class OpenCliffs
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Ground = DungeonSurface.Floor, Trim = DungeonSurface.Trim, Rubble = DungeonSurface.Rubble, Wood = DungeonSurface.Wood, Iron = DungeonSurface.Iron;
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Step = RockProfile.Step;
		/// <summary>Where a body is stopped, whatever stands out farther up.</summary>
		private const float Stop = 0.55f;
		private const Mason.Faces All = Mason.Faces.All;
		/// <summary>How low what lies against a foot runs out: under the hollows of any ground before it.</summary>
		private const float Buried = -0.07f;

		/// <summary>The shapes open country has cliffs of its own for.</summary>
		private static readonly KitShape[] Shapes =
		{
			KitShape.Usual, KitShape.Basalt, KitShape.Ice, KitShape.Wood, KitShape.Karst, KitShape.LavaTube, KitShape.Salt, KitShape.Coral, KitShape.Crystal, KitShape.Regolith, KitShape.Metal,
		};

		public static IEnumerable<KitPiece> Everything(bool far)
		{
			foreach (KitShape shape in Shapes)
			{
				bool usual = shape == KitShape.Usual;
				for (int v = 0; v < (usual ? 6 : 3); v++)
				{
					yield return Cliff(far, shape, v, false);
				}
				for (int v = 0; v < (usual ? 3 : 2); v++)
				{
					yield return Cliff(far, shape, v, true);
				}
				foreach (bool bank in new[] { false, true })
				{
					yield return Mouth(far, shape, 0, false, bank);
					yield return Mouth(far, shape, 1, false, bank);
					yield return Mouth(far, shape, 0, true, bank);
				}
				for (int v = 0; v < 2; v++)
				{
					yield return Corner(far, shape, v, false);
				}
				yield return Corner(far, shape, 0, true);
			}
		}

		private static Mason Begin(bool far, DungeonRole role, KitShape shape, string name, float weight = 1f, float worn = 0f)
		{
			var m = new Mason(role, shape == KitShape.Usual ? "Open " + name : $"Open {shape} {name}", far, shape);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			return m;
		}

		/// <summary>A piece's own numbers, the same for its whole and its light version whatever either leaves out.</summary>
		internal static ulong SeedOf(string name)
		{
			ulong seed = 1469598103934665603UL;
			foreach (char c in name)
			{
				seed = unchecked((seed ^ c) * 1099511628211UL);
			}
			return seed;
		}

		// ── The face ──────────────────────────────────────────────────

		/// <summary>Whether ground lies on a shape's ledges.</summary>
		private static bool Bears(KitShape shape) => shape != KitShape.Metal && shape != KitShape.Crystal;

		private static float Crease(KitShape shape)
		{
			switch (shape)
			{
				case KitShape.Usual: return 26f;
				case KitShape.Salt:
				case KitShape.Metal: return 20f;
				case KitShape.Crystal: return 12f;
				case KitShape.Karst: return 48f;
				case KitShape.LavaTube: return 60f;
				default: return 180f;
			}
		}

		/// <summary>
		/// Lays the net out as rock, and as ground wherever it is level enough to hold any. A square of it that
		/// <paramref name="hole"/> names is left out.
		/// </summary>
		private static void Lay(Mason m, OpenRelief relief, KitShape shape, Func<int, int, bool> hole = null, int across = 0)
		{
			int by = m.Far ? 2 : 1, every = across > 0 ? across : by, nu = OpenRelief.Columns / every, nv = relief.Rows / by, wide = nu + 1;
			var points = new Vector3[wide * (nv + 1)];
			for (int j = 0; j <= nv; j++)
			{
				for (int i = 0; i <= nu; i++)
				{
					Vector3 p = relief.At[i * every, j * by];
					bool end = i == 0 || i == nu || j == 0 || j == nv;
					// The light one keeps to its own squares: what is drawn together for a crack would fold them.
					points[j * wide + i] = m.Far && !end ? new Vector3(i * every * Step - Half, j * by * Step, p.z) : p;
				}
			}
			var face = new List<Vector3Int>();
			var ledge = new List<Vector3Int>();
			var under = new List<Vector3Int>();
			var over = new List<Vector3Int>();
			var side = new[] { new List<Vector3Int>(), new List<Vector3Int>() };
			float Up(int a, int b, int c) => Vector3.Cross(points[c] - points[a], points[b] - points[a]).normalized.y;
			void Put(int a, int b, int c, bool bears)
			{
				Vector3 n = Vector3.Cross(points[c] - points[a], points[b] - points[a]).normalized;
				(bears ? ledge : n.y > 0.75f ? over : n.y < -0.75f ? under : n.x < -0.8f ? side[0] : n.x > 0.8f ? side[1] : face).Add(new Vector3Int(a, c, b));
			}
			for (int j = 0; j < nv; j++)
			{
				for (int i = 0; i < nu; i++)
				{
					if (hole != null && hole(i * every, j * by))
					{
						continue;
					}
					int a = j * wide + i, b = a + 1, c = b + wide, d = a + wide;
					if ((points[a] - points[c]).sqrMagnitude <= (points[b] - points[d]).sqrMagnitude)
					{
						// Ground lies on a whole ledge only: on half a square it would look like a scrap of cloth.
						bool bears = Bears(shape) && Up(a, b, c) > 0.62f && Up(a, c, d) > 0.62f;
						Put(a, b, c, bears);
						Put(a, c, d, bears);
					}
					else
					{
						bool bears = Bears(shape) && Up(a, b, d) > 0.62f && Up(b, c, d) > 0.62f;
						Put(a, b, d, bears);
						Put(b, c, d, bears);
					}
				}
			}
			Vector3 Light(int k) => relief.Light(k % wide * every, k / wide * by);
			float crease = Crease(shape);
			m.Skin(Wall, points, face, k => new Vector2(points[k].x, points[k].y), Vector3.back, Light, crease);
			m.Skin(Wall, points, side[0], k => new Vector2(-points[k].z, points[k].y), Vector3.left, Light, crease);
			m.Skin(Wall, points, side[1], k => new Vector2(points[k].z, points[k].y), Vector3.right, Light, crease);
			m.Skin(Ground, points, ledge, k => new Vector2(points[k].x, points[k].z), Vector3.up, Light, 60f);
			m.Skin(Wall, points, over, k => new Vector2(points[k].x, points[k].z), Vector3.up, Light, crease);
			m.Skin(Wall, points, under, k => new Vector2(points[k].x, points[k].z), Vector3.down, Light, crease);
		}

		/// <summary>The top of a cliff from its face back to its cell's side.</summary>
		private static void Head(Mason m, OpenRelief relief, int across = 0)
		{
			int by = across > 0 ? across : m.Far ? 2 : 1, nu = OpenRelief.Columns / by, last = relief.Rows;
			m.Sheet(Ground, nu, 1, (i, j) => j == 0 ? relief.At[i * by, last] : new Vector3(i * by * Step - Half, relief.Top, 0f), (i, j) => new Vector2(i * by * Step - Half, j == 0 ? relief.At[i * by, last].z : 0f), Vector3.up, (i, j) => Vector3.up);
		}

		/// <summary>Ground hanging over an edge like a lip: thick in its middle and gone at both ends.</summary>
		private static void Brow(Mason m, DungeonRandom random, OpenRelief relief, float from, float to, float y, float proud, float thick, float room)
		{
			int n = m.Far ? 2 : Mathf.Max(3, Mathf.RoundToInt((to - from) / 0.55f));
			var fat = new float[n + 1];
			for (int i = 0; i <= n; i++)
			{
				fat[i] = Mathf.Sin(Mathf.PI * i / n) * random.Range(0.7f, 1.15f);
			}
			// From the ground on top, over the round of it, and back in under.
			m.Sheet(Ground, n, 4, (i, j) =>
			{
				float x = Mathf.Lerp(from, to, i / (float)n), f = fat[i], d = relief.Depth(x, y - thick * 0.6f);
				switch (j)
				{
					case 0: return new Vector3(x, y + 0.02f * f, -Mathf.Max(0.05f, d - 0.3f));
					case 1: return new Vector3(x, y + 0.10f * f, -Mathf.Min(room, d + (0.02f + proud * 0.35f) * f));
					case 2: return new Vector3(x, y - thick * 0.35f * f, -Mathf.Min(room, d + proud * f));
					case 3: return new Vector3(x, y - thick * 0.85f * f, -Mathf.Min(room, d + proud * 0.8f * f));
					default: return new Vector3(x, y - thick * f, -(d - 0.06f));
				}
			}, (i, j) => new Vector2(Mathf.Lerp(from, to, i / (float)n), j * 0.2f), new Vector3(0f, 0.6f, -1f), crease: 70f);
		}

		/// <summary>Ground lying up against the foot: nothing at both ends, so it runs into any neighbour.</summary>
		private static void Drift(Mason m, DungeonRandom random, OpenRelief relief, DungeonSurface surface, float high, float wide, float room, Func<float, bool> keep = null)
		{
			int n = m.Far ? 4 : 8, rows = m.Far ? 1 : 2, outer = rows * (n + 1);
			var tall = new float[n + 1];
			for (int i = 0; i <= n; i++)
			{
				float x = Mathf.Lerp(-2.3f, 2.3f, i / (float)n);
				tall[i] = i == 0 || i == n || keep != null && !keep(x) ? 0f : random.Range(0.45f, 1f);
			}
			var points = new Vector3[(n + 1) * (rows + 1)];
			for (int j = 0; j <= rows; j++)
			{
				for (int i = 0; i <= n; i++)
				{
					float x = Mathf.Lerp(-2.3f, 2.3f, i / (float)n), h = tall[i] * high, d = relief.Depth(x, h);
					points[j * (n + 1) + i] = j == 0 ? new Vector3(x, h, -(d - 0.12f)) : j < rows ? new Vector3(x, h * 0.42f, -Mathf.Min(room - 0.06f, d + wide * 0.38f * tall[i])) : new Vector3(x, Buried, -Mathf.Min(room, d + wide * tall[i] + 0.02f));
				}
			}
			var faces = new List<Vector3Int>();
			for (int j = 0; j < rows; j++)
			{
				for (int i = 0; i < n; i++)
				{
					int a = j * (n + 1) + i, b = a + 1, c = b + n + 1, d = a + n + 1;
					faces.Add(new Vector3Int(a, b, c));
					faces.Add(new Vector3Int(a, c, d));
				}
			}
			// Its outer edge has the light of the ground it runs out into.
			m.Skin(surface, points, faces, k => new Vector2(points[k].x, points[k].z), Vector3.up, k => k >= outer ? Vector3.up : Vector3.zero);
			// A bank may stand on a cliff's edge, and either beside a hole in the ground, where one looks up at what lies over it.
			for (int i = 0; i < n; i++)
			{
				Vector3 a = points[outer + i], b = points[outer + i + 1];
				if (keep == null || tall[i] + tall[i + 1] > 0f)
				{
					m.Face(surface, Vector3.down, Vector3.right, a, b, new Vector3(b.x, a.y, -0.4f), new Vector3(a.x, a.y, -0.4f));
				}
			}
		}

		/// <summary>Stones on the head, seen against the sky; from afar only so many of them.</summary>
		private static void Crest(Mason m, DungeonRandom random, float y, int count, float least, float most, int light = 1)
		{
			for (int i = 0; i < count; i++)
			{
				float size = random.Range(least, most);
				var at = new Vector3(random.Range(-1.9f, 1.9f), y + size * 0.12f, -0.02f - random.Range(0f, 0.12f));
				if (i < light || !m.Far)
				{
					m.Lump(Rubble, at, size, 0.8f);
				}
			}
		}

		// ── Cliffs and banks ──────────────────────────────────────────

		/// <summary>The first two of a shape are flat, and the last of plain rock, so things can stand and hang against them.</summary>
		private static KitPiece Cliff(bool far, KitShape shape, int variant, bool bank)
		{
			string[] names = { "Face", "Broken Face", "Crag", "Chimney", "Old Wall", "Fallen Face" };
			bool flat = (variant < 2 || variant == 5) && !bank || bank && variant == 0;
			float top = bank ? Storey : Storey * 2f;
			Mason m = Begin(far, bank ? DungeonRole.OpenBank : DungeonRole.OpenWall, shape, (bank ? "Bank " : "Cliff ") + names[variant], variant < 2 ? 1.2f : variant == 4 ? 0.45f : 0.9f, variant == 4 ? 0.8f : 0f);
			m.Piece.Flat = flat;
			ulong seed = SeedOf(m.Piece.Name);
			var random = new DungeonRandom(seed);
			var relief = new OpenRelief(shape, variant, top, flat, seed);
			// What stands before it hides the rock of these from afar, or it is all but flat: half the points will do. Coral,
			// roots and ribs hide it from anywhere.
			bool covered = shape == KitShape.Coral || shape == KitShape.Metal || shape == KitShape.Wood;
			int across = !far ? covered ? 2 : 0 : covered || shape == KitShape.Basalt || shape == KitShape.Crystal || shape == KitShape.Salt ? 4 : 0;
			if (covered)
			{
				relief.Halve();
			}
			Lay(m, relief, shape, null, across);
			Head(m, relief, across);
			Dress(m, random, relief, shape, variant, flat);
			m.Solid(-Half, Half, 0f, top, -Stop, 0f);
			return m.Piece;
		}

		/// <summary>What stands and lies on a face besides itself.</summary>
		private static void Dress(Mason m, DungeonRandom random, OpenRelief relief, KitShape shape, int variant, bool flat)
		{
			float room = flat ? 0.82f : 1.2f;
			Drift(m, random, relief, variant == 3 ? Rubble : Ground, 0.3f, 0.5f, room);
			float a = random.Range(-2.3f, -1.6f), b = random.Range(0.2f, 2.3f);
			Brow(m, random, relief, a, b, relief.Top, 0.3f, random.Range(0.35f, 0.6f), room);
			Crest(m, random, relief.Top, 2, 0.45f, 0.85f, shape == KitShape.Usual ? 1 : 0);
			Shape(new Face { M = m, Random = random, Relief = relief, Shape = shape, Variant = variant, Flat = flat, Room = room, Over = x => 0f });
		}
	}
}
#endif
