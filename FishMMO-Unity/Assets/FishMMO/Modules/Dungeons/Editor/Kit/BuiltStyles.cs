#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What makes one people's building differ from another's: the line of a wall from its foot to its ceiling, the rim round an
	/// opening, the corner of a post. Walls, openings, hidden doors and posts of a style all follow the same lines, so they run
	/// on into each other; what a style has of its own (pillars, ceilings, carving) is in <see cref="BuiltStyleParts"/>.
	/// </summary>
	internal sealed class BuiltStyle
	{
		public KitShape Shape;
		/// <summary>From the floor up: (how far it stands out, how high).</summary>
		public Vector2[] Foot;
		/// <summary>Up to the ceiling: (how far it stands out, how far under it).</summary>
		public Vector2[] Head;
		/// <summary>From an opening's line outward: (how far from it, how far out of the wall).</summary>
		public Vector2[] Rim;
		public DungeonSurface FootOf = DungeonSurface.Trim, HeadOf = DungeonSurface.Trim, RimOf = DungeonSurface.Trim, PostOf = DungeonSurface.Wall;
		/// <summary>Lit as one bent surface; else every step of the line is an edge.</summary>
		public bool Soft;
		/// <summary>A round post; else a square one with its corner cut off so far.</summary>
		public bool Round;
		public float Cut = 0.05f;

		private Vector2[] Few(Vector2[] line, bool far) => far && line.Length > 2 ? new[] { line[0], line[line.Length - 1] } : line;
		public Vector2[] FootAt(bool far) => Few(Foot, far);
		public Vector2[] HeadAt(bool far) => Few(Head, far);
		public float RimWide => Rim[Rim.Length - 1].x;

		public Vector2[] RimAt(bool far)
		{
			if (!far)
			{
				return Rim;
			}
			float most = 0f;
			foreach (Vector2 p in Rim)
			{
				most = Mathf.Max(most, p.y);
			}
			return new[] { Vector2.zero, new Vector2(0f, most), new Vector2(RimWide, most), new Vector2(RimWide, 0f) };
		}

		private static Vector2 V(float x, float y) => new Vector2(x, y);

		public static readonly BuiltStyle[] All =
		{
			new BuiltStyle
			{
				Shape = KitShape.Adobe, Soft = true, Round = true, FootOf = DungeonSurface.Wall, HeadOf = DungeonSurface.Wall,
				Foot = new[] { V(0.1f, 0f), V(0.095f, 0.3f), V(0.045f, 0.75f), V(0f, 1.3f) },
				Head = new[] { V(0f, 0.45f), V(0.035f, 0.22f), V(0.1f, 0.07f), V(0.12f, 0f) },
				Rim = new[] { V(0f, 0f), V(0.02f, 0.06f), V(0.09f, 0.1f), V(0.24f, 0.09f), V(0.36f, 0f) },
			},
			new BuiltStyle
			{
				Shape = KitShape.Rough, Cut = 0.06f, PostOf = DungeonSurface.Trim,
				Foot = new[] { V(0.07f, 0f), V(0.05f, 0.5f), V(0f, 0.6f) },
				Head = new[] { V(0f, 0.4f), V(0.09f, 0.34f), V(0.1f, 0f) },
				Rim = new[] { V(0f, 0f), V(0f, 0.09f), V(0.4f, 0.09f), V(0.4f, 0f) },
			},
			new BuiltStyle
			{
				Shape = KitShape.Temple, Cut = 0.07f, FootOf = DungeonSurface.Wall, PostOf = DungeonSurface.Trim,
				Foot = new[] { V(0.12f, 0f), V(0.12f, 0.1f), V(0f, 1.6f) },
				Head = new[] { V(0f, 0.66f), V(0.045f, 0.64f), V(0.065f, 0.59f), V(0.045f, 0.54f), V(0f, 0.52f), V(0.02f, 0.36f), V(0.07f, 0.2f), V(0.17f, 0.09f), V(0.17f, 0f) },
				Rim = new[] { V(0f, 0f), V(0f, 0.1f), V(0.3f, 0.1f), V(0.3f, 0.05f), V(0.44f, 0.05f), V(0.44f, 0f) },
			},
			new BuiltStyle
			{
				Shape = KitShape.Palace, Cut = 0f, PostOf = DungeonSurface.Trim,
				Foot = new[] { V(0.12f, 0f), V(0.12f, 0.2f), V(0.08f, 0.26f), V(0.08f, 0.3f), V(0.03f, 0.37f), V(0f, 0.4f) },
				Head = new[] { V(0f, 0.6f), V(0.03f, 0.57f), V(0.03f, 0.4f), V(0.08f, 0.36f), V(0.08f, 0.23f), V(0.16f, 0.13f), V(0.18f, 0f) },
				Rim = new[] { V(0f, 0f), V(0f, 0.07f), V(0.1f, 0.07f), V(0.1f, 0.095f), V(0.23f, 0.095f), V(0.26f, 0.14f), V(0.34f, 0.14f), V(0.34f, 0f) },
			},
			Flowing(KitShape.Ice), Flowing(KitShape.Coral), Flowing(KitShape.LavaTube),
			Columned(KitShape.Basalt), Columned(KitShape.Crystal), Columned(KitShape.Salt),
			new BuiltStyle
			{
				// Laid down in ropes by something that went round and round.
				Shape = KitShape.Regolith, Soft = true, Round = true, FootOf = DungeonSurface.Wall, HeadOf = DungeonSurface.Wall,
				Foot = new[] { V(0.11f, 0f), V(0.12f, 0.12f), V(0.08f, 0.26f), V(0.095f, 0.38f), V(0.05f, 0.52f), V(0.06f, 0.64f), V(0.02f, 0.78f), V(0.03f, 0.9f), V(0f, 1.05f) },
				Head = new[] { V(0f, 0.8f), V(0.03f, 0.68f), V(0.015f, 0.55f), V(0.06f, 0.42f), V(0.045f, 0.29f), V(0.1f, 0.16f), V(0.1f, 0f) },
				Rim = new[] { V(0f, 0f), V(0.02f, 0.07f), V(0.1f, 0.09f), V(0.16f, 0.05f), V(0.22f, 0.09f), V(0.3f, 0.07f), V(0.34f, 0f) },
			},
		};

		/// <summary>Something that ran and set: it bellies at the foot, sags at the head and has no straight edge.</summary>
		private static BuiltStyle Flowing(KitShape shape) => new BuiltStyle
		{
			Shape = shape, Soft = true, Round = true, PostOf = DungeonSurface.Trim,
			Foot = new[] { V(0.12f, 0f), V(0.1f, 0.14f), V(0.04f, 0.32f), V(0f, 0.6f) },
			Head = new[] { V(0f, 0.7f), V(0.03f, 0.4f), V(0.09f, 0.16f), V(0.15f, 0f) },
			Rim = new[] { V(0f, 0f), V(0.01f, 0.06f), V(0.08f, 0.12f), V(0.22f, 0.12f), V(0.34f, 0.05f), V(0.42f, 0f) },
		};

		/// <summary>Grown stone set upright, cut only where it had to be.</summary>
		private static BuiltStyle Columned(KitShape shape) => new BuiltStyle
		{
			Shape = shape, Cut = 0.22f, PostOf = DungeonSurface.Trim,
			Foot = new[] { V(0.1f, 0f), V(0.1f, 0.22f), V(0f, 0.3f) },
			Head = new[] { V(0f, 0.3f), V(0.12f, 0.2f), V(0.12f, 0f) },
			Rim = new[] { V(0f, 0f), V(0f, 0.1f), V(0.16f, 0.12f), V(0.32f, 0.06f), V(0.36f, 0f) },
		};

		// ── Its lines, cut ────────────────────────────────────────────

		/// <summary>A strip along X whose outline is given from its foot up as (z, y), sharp or lit as one bent face.</summary>
		public static void Strip(Mason m, DungeonSurface surface, float x0, float x1, IReadOnlyList<Vector2> line, bool soft, bool ends = false)
		{
			if (x1 - x0 < 0.005f)
			{
				return;
			}
			if (!soft || m.Far)
			{
				m.Moulding(surface, x0, x1, line, ends, ends);
				return;
			}
			Vector3[] normals = Normals(line);
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vector2 p = line[i], q = line[i + 1];
				Vector3 a = normals[i], b = normals[i + 1];
				m.Round(surface, a + b, Vector3.right, new[] { new Vector3(x0, p.y, p.x), new Vector3(x1, p.y, p.x), new Vector3(x1, q.y, q.x), new Vector3(x0, q.y, q.x) }, new[] { a, a, b, b });
			}
		}

		private static Vector3[] Normals(IReadOnlyList<Vector2> line)
		{
			var normals = new Vector3[line.Count];
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vector2 d = (line[i + 1] - line[i]).normalized;
				var n = new Vector3(0f, d.x, -d.y);
				normals[i] += n;
				normals[i + 1] += n;
			}
			for (int i = 0; i < normals.Length; i++)
			{
				normals[i] = normals[i].normalized;
			}
			return normals;
		}

		private static Vector2[] Out(Vector2[] line, float top)
		{
			var made = new Vector2[line.Length];
			for (int i = 0; i < line.Length; i++)
			{
				made[i] = new Vector2(Z - line[i].x, top < 0f ? line[i].y : top - line[i].y);
			}
			return made;
		}

		/// <summary>The foot and the head of a wall between two places along it.</summary>
		public void Dress(Mason m, BuiltWalls.Height height, float x0 = -Half, float x1 = Half, bool foot = true, bool head = true)
		{
			if (foot && height.Foot)
			{
				Strip(m, FootOf, x0, x1, Out(FootAt(m.Far), -1f), Soft);
			}
			if (head && height.Crown)
			{
				Strip(m, HeadOf, x0, x1, Out(HeadAt(m.Far), height.Top), Soft);
			}
		}

		/// <summary>The rim round an opening, swept up one side, over it and down the other.</summary>
		public void Surround(Mason m, float half, float spring, float rise)
		{
			Vector2[] rim = RimAt(m.Far);
			const int arch = KitShapes.ArchSides;
			// Along the way: jamb, the corners of the arch, jamb. With each the way out from the opening there.
			Vector2 P(int i, float away)
			{
				if (i == 0 || i == arch + 2)
				{
					return new Vector2((i == 0 ? -1f : 1f) * (half + away), 0f);
				}
				return KitShapes.Arch(i - 1, half + away, spring, rise + away);
			}
			Vector3 Way(int i)
			{
				if (i <= 1 || i >= arch + 1)
				{
					return i <= 1 ? Vector3.left : Vector3.right;
				}
				float a = Mathf.PI * (i - 1) / arch;
				return new Vector3(-Mathf.Cos(a) * rise, Mathf.Sin(a) * half, 0f).normalized;
			}
			var tilt = new Vector2[rim.Length];
			for (int k = 0; k + 1 < rim.Length; k++)
			{
				Vector2 d = (rim[k + 1] - rim[k]).normalized;
				tilt[k] += new Vector2(-d.y, d.x);
				tilt[k + 1] += new Vector2(-d.y, d.x);
			}
			for (int i = 0; i < arch + 2; i++)
			{
				for (int k = 0; k + 1 < rim.Length; k++)
				{
					Vector2 a = P(i, rim[k].x), b = P(i + 1, rim[k].x), c = P(i + 1, rim[k + 1].x), d = P(i, rim[k + 1].x), e = (rim[k + 1] - rim[k]).normalized;
					Vector3 At(Vector2 p, float proud) => new Vector3(p.x, p.y, Z - proud);
					var corners = new[] { At(a, rim[k].y), At(b, rim[k].y), At(c, rim[k + 1].y), At(d, rim[k + 1].y) };
					Vector3 along = new Vector3(b.x - a.x, b.y - a.y, 0f), toward = (Way(i) + Way(i + 1)) * -e.y + Vector3.back * (e.x * 2f);
					if (Soft && !m.Far)
					{
						Vector3 N(int at, int q) => (Way(at) * tilt[q].x + Vector3.back * tilt[q].y).normalized;
						m.Round(RimOf, toward, along, corners, new[] { N(i, k), N(i + 1, k), N(i + 1, k + 1), N(i, k + 1) });
					}
					else
					{
						m.Facet(RimOf, toward, along, corners);
					}
				}
			}
		}

		// ── What every style has ──────────────────────────────────────

		public Mason Wall(bool far, BuiltWalls.Height height, string name, float weight, float worn = 0f, bool flat = true)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, name, weight, worn);
			m.Piece.Flat = flat;
			return m;
		}

		/// <summary>The bare face between the foot and the head.</summary>
		public void Face(Mason m, BuiltWalls.Height height, List<Rect> holes = null)
		{
			m.Plane(DungeonSurface.Wall, -Half, Half, 0f, height.Top, Z, m.Far ? null : holes);
		}

		public KitPiece Opening(bool far, BuiltWalls.Height height, bool door, System.Action<Mason, float, float> more)
		{
			(float half, float spring, float rise) = Way(door);
			Mason m = Begin(far, Shape, door ? DungeonRole.Door : DungeonRole.Arch, height, door ? "Door" : "Arch");
			Pierced(m, height, half, spring, rise);
			Surround(m, half, spring, rise);
			Dress(m, height, -Half, -half - RimWide + 0.02f, head: false);
			Dress(m, height, half + RimWide - 0.02f, Half, head: false);
			Dress(m, height, foot: false);
			more?.Invoke(m, half, spring + rise);
			return m.Piece;
		}

		/// <summary>A wall whose middle opens: bare there, as every hidden door is made to go with every wall.</summary>
		public KitPiece Secret(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Secret, height, "Secret");
			Pierced(m, height, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			Dress(m, height, -Half, -DungeonMesher.DoorHalfWidth, head: false);
			Dress(m, height, DungeonMesher.DoorHalfWidth, Half, head: false);
			Dress(m, height, foot: false);
			return m.Piece;
		}

		public KitPiece Post(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Post, height, "Post");
			int kind = Round && !far ? 1 : 0;
			float top = height.Top, cut = Round || far ? 0f : Cut;
			// Its foot and head follow the wall's, a hand farther out: a wall's own ends are inside it.
			var rings = new List<Vector2>();
			void Ring(float out_, float y)
			{
				if (rings.Count == 0 || y - rings[rings.Count - 1].y > 0.002f || Mathf.Abs(out_ + D - rings[rings.Count - 1].x) > 0.002f)
				{
					rings.Add(new Vector2(D + out_, y));
				}
			}
			if (height.Foot)
			{
				foreach (Vector2 p in FootAt(far))
				{
					Ring(p.x, p.y);
				}
			}
			else
			{
				Ring(0f, 0f);
			}
			if (Shape == KitShape.Rough && !far)
			{
				// Long and short stones by turns.
				float y = height.Foot ? 0.6f : 0f, end = top - (height.Crown ? 0.4f : 0f);
				for (bool long_ = true; y < end - 0.5f; long_ = !long_)
				{
					float next = Mathf.Min(end, y + m.Random.Range(0.42f, 0.7f)), out_ = long_ ? 0.045f : 0f;
					Ring(out_, y);
					Ring(out_, next - 0.02f);
					y = next;
				}
			}
			if (height.Crown)
			{
				foreach (Vector2 p in HeadAt(far))
				{
					Ring(p.x, top - p.y);
				}
			}
			else
			{
				Ring(0f, top);
			}
			BuiltPosts.Quarter(m, PostOf, kind, cut, rings);
			BuiltPosts.Flare(m, PostOf, rings);
			if (!height.Crown)
			{
				BuiltPosts.Dish(m, D, cut, kind);
			}
			if (!height.Foot)
			{
				BuiltPosts.Cap(m, 0f, D, Vector3.down, cut, kind);
			}
			m.Solid(-D, 0f, 0f, top, -D, 0f);
			return m.Piece;
		}
	}
}
#endif
