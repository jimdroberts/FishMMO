#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The built kit's odd parts: broken outer walls, the broken end where another kit begins, doors, signs, seals, levers and
	/// traps.
	/// </summary>
	internal static class BuiltParts
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Rubble = DungeonSurface.Rubble, Iron = DungeonSurface.Iron, Wood = DungeonSurface.Wood, Sign = DungeonSurface.Sign;
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Under = Storey - DungeonMesher.Slab, Course = 0.3125f, W = DungeonMesher.HalfWall;
		private const Mason.Faces All = Mason.Faces.All, Both = Mason.Faces.Front | Mason.Faces.Back;

		public static IEnumerable<KitPiece> Everything(bool far)
		{
			for (int i = 0; i < 3; i++)
			{
				yield return VistaFoot(far, i);
				yield return VistaCrown(far, i);
			}
			for (int s = -1; s <= 1; s += 2)
			{
				for (int i = 0; i < 2; i++)
				{
					yield return VistaEnd(far, s < 0 ? DungeonRole.VistaEndLeft : DungeonRole.VistaEndRight, s, i, Under);
				}
				yield return VistaEnd(far, s < 0 ? DungeonRole.VistaEndLeftMid : DungeonRole.VistaEndRightMid, s, 0, Storey);
			}
			for (int i = 0; i < 3; i++)
			{
				yield return Heap(far, i);
			}
			yield return Seam(far, 0);
			yield return Seam(far, 1);
			for (int i = 0; i < 6; i++)
			{
				yield return LockSign(far, i);
				yield return Leaf(far, DungeonRole.LeafLocked, i);
				yield return Seal(far, i);
			}
			yield return Leaf(far, DungeonRole.LeafBarred, 0);
			yield return SecretLeaf(far);
			yield return WayOut(far);
			yield return Lever(far);
			yield return TrapFrame(far);
			yield return Spikes(far);
			yield return Plates(far);
			yield return Grate(far);
			yield return Fallen(far);
			yield return DartMouths(far);
		}

		// ── Broken outer walls ────────────────────────────────────────

		/// <summary>
		/// The line a wall broke along, as (metres along it, metres left standing): it steps from course to course where the
		/// mortar gave, by one or two at a time, over stones of any length, and where a stone broke itself it slopes. It begins
		/// and ends at <paramref name="ends"/> courses, where the next piece takes it up.
		/// </summary>
		private static List<Vector2> Torn(Mason m, float from, float to, int ends, int least, int most)
		{
			var line = new List<Vector2> { new Vector2(from, ends * Course) };
			float at = from + m.Random.Range(0.12f, 0.35f);
			int level = ends;
			while (at < to - 0.3f)
			{
				int left = Mathf.FloorToInt((to - at) / 0.3f), next = level + (m.Random.Chance(0.3f) ? 2 : 1) * (m.Random.Chance(0.5f) ? 1 : -1);
				next = Mathf.Clamp(Mathf.Clamp(next, ends - left, ends + left), least, most);
				if (next == level)
				{
					next = level > least ? level - 1 : level + 1;
				}
				// The face of a stone, seldom quite upright.
				float lean = m.Random.Range(0.015f, 0.11f), run = m.Random.Range(0.2f, 0.72f);
				line.Add(new Vector2(at, level * Course + m.Random.Range(-0.05f, 0.03f)));
				line.Add(new Vector2(at + lean, next * Course + m.Random.Range(-0.05f, 0.03f)));
				if (run > 0.45f && m.Random.Chance(0.55f))
				{
					// One with its corner gone.
					line.Add(new Vector2(at + lean + run * 0.6f, next * Course + m.Random.Range(-0.02f, 0.03f)));
				}
				level = next;
				at += lean + run;
			}
			if (level != ends)
			{
				line.Add(new Vector2(to - 0.16f, level * Course));
				line.Add(new Vector2(to - 0.1f, ends * Course));
			}
			line.Add(new Vector2(to, ends * Course));
			return line;
		}

		/// <summary>
		/// A wall standing in the frame's X and Y up to a torn line: its two faces, and the break between them, rough and never
		/// the same on both sides.
		/// </summary>
		private static void Break(Mason m, List<Vector2> line, float w, Vector3 along)
		{
			int n = line.Count - 1, rows = m.Far ? 1 : 3;
			var high = new float[n + 1, rows + 1];
			for (int i = 0; i <= n; i++)
			{
				for (int k = 0; k <= rows; k++)
				{
					bool end = i == 0 || i == n;
					high[i, k] = line[i].y + (end || k == 0 ? 0f : k == rows ? m.Random.Range(-0.06f, 0.04f) : m.Random.Range(-0.09f, 0.05f));
				}
			}
			float Z(int k) => -w + k * 2f * w / rows;
			for (int i = 0; i < n; i++)
			{
				float a = line[i].x, b = line[i + 1].x;
				for (int s = 0; s < 2; s++)
				{
					int k = s * rows;
					m.Face(Wall, s == 0 ? Vector3.back : Vector3.forward, along, new Vector3(a, 0f, Z(k)), new Vector3(b, 0f, Z(k)), new Vector3(b, high[i + 1, k], Z(k)), new Vector3(a, high[i, k], Z(k)));
				}
			}
			m.Sheet(Rubble, n, rows, (i, k) => new Vector3(line[i].x, high[i, k], Z(k)), (i, k) => new Vector2(line[i].x + high[i, k] * 0.7f, Z(k)), Vector3.up, crease: 24f);
			// Its two ends: what stands beside it may be lower, or nothing at all.
			for (int i = 0; i <= n; i += n)
			{
				m.Face(Rubble, i == 0 ? Vector3.left : Vector3.right, Vector3.forward, new Vector3(line[i].x, 0f, -w), new Vector3(line[i].x, 0f, w), new Vector3(line[i].x, line[i].y, w), new Vector3(line[i].x, line[i].y, -w));
			}
		}

		private static KitPiece VistaFoot(bool far, int variant)
		{
			var m = new Mason(DungeonRole.VistaFoot, "Vista Foot " + (variant + 1), far);
			List<Vector2> line = Torn(m, -Half, Half, 2, 1, 4);
			Break(m, line, W, Vector3.right);
			// What did not fall all the way.
			for (int i = 0, left = 2; i + 1 < line.Count && left > 0; i++)
			{
				float run = line[i + 1].x - line[i].x, size = m.Random.Range(0.16f, 0.3f);
				if (run > size * 1.3f && m.Random.Chance(0.6f))
				{
					m.Lump(Rubble, new Vector3((line[i].x + line[i + 1].x) * 0.5f, Mathf.Min(line[i].y, line[i + 1].y) + size * 0.2f, m.Random.Range(-0.12f, 0.12f)), size);
					left--;
				}
			}
			m.Solid(-Half, Half, 0f, Course * 2f, -W, W);
			return m.Piece;
		}

		private static KitPiece VistaCrown(bool far, int variant)
		{
			var m = new Mason(DungeonRole.VistaCrown, "Vista Crown " + (variant + 1), far);
			m.Stand(new Vector3(0f, Under, 0f), Vector3.right, Vector3.down, Vector3.forward);
			Break(m, Torn(m, -Half, Half, 1, 1, 3), W, Vector3.right);
			m.Home();
			m.Solid(-Half, Half, Under - Course, Under, -W, W);
			return m.Piece;
		}

		/// <summary>The torn edge of the wall that still stands beside the opening, out of its post.</summary>
		private static KitPiece VistaEnd(bool far, DungeonRole role, int s, int variant, float top)
		{
			var m = new Mason(role, $"{role} {variant + 1}", far);
			const float w = W + 0.02f;
			// The same line, stood on its end: along it is up, and what is left of the wall reaches into the opening.
			m.Stand(new Vector3(s * Half, 0f, 0f), Vector3.up, Vector3.right * -s, Vector3.forward);
			Break(m, Torn(m, 0f, top, 3, 2, 4), w, Vector3.up);
			m.Home();
			m.Solid(s < 0 ? -Half : Half - 0.5f, s < 0 ? -Half + 0.5f : Half, 0f, top, -w, w);
			return m.Piece;
		}

		private static KitPiece Heap(bool far, int variant)
		{
			var m = new Mason(DungeonRole.Rubble, "Rubble " + (variant + 1), far);
			for (int i = 0; i < 8; i++)
			{
				float a = m.Random.Range(0f, 6.28f), r = i < 2 ? 0.12f : m.Random.Range(0.25f, 0.62f), size = i < 2 ? m.Random.Range(0.42f, 0.55f) : m.Random.Range(0.14f, 0.32f);
				m.Lump(Rubble, new Vector3(Mathf.Cos(a) * r, size * 0.22f, Mathf.Sin(a) * r * 0.7f), size);
			}
			return m.Piece;
		}

		// ── Where another kit begins ──────────────────────────────────

		/// <summary>
		/// The last ring of dressed stone in a corridor, torn off on the far side. It stands over the ends of both kits' walls,
		/// so it hides how they meet whatever they are.
		/// </summary>
		private static KitPiece Seam(bool far, int variant)
		{
			var m = new Mason(DungeonRole.Seam, "Seam " + (variant + 1), far);
			const float inner = 1.85f, near = -0.5f, lintel = 4.0f;
			for (int s = -1; s <= 1; s += 2)
			{
				// Each course stands out by its own amount, so its underside shows wherever the one below is shorter, and its end
				// from the cell beside.
				for (float y = 0f; y < lintel - 0.01f; y += 0.4f)
				{
					float x = inner + m.Random.Range(0f, 0.07f), torn = m.Random.Range(0.42f, 0.95f);
					m.Block(torn > 0.75f ? Rubble : Trim, new Vector3(s < 0 ? -Half : x, y, near + m.Random.Range(0f, 0.03f)), new Vector3(s < 0 ? -x : Half, y + 0.4f, torn), 0.035f);
				}
				// The stone the flat arch leans against, up to the ceiling.
				m.Block(Trim, new Vector3(s < 0 ? -Half : inner + 0.1f, lintel - 0.02f, near + 0.01f), new Vector3(s < 0 ? -inner - 0.1f : Half, Under, 0.6f), 0.03f, All & ~Mason.Faces.Over);
				for (int i = 0; i < 4; i++)
				{
					float size = m.Random.Range(0.14f, 0.32f);
					m.Lump(Rubble, new Vector3(s * m.Random.Range(1.55f, 1.8f), size * 0.2f, m.Random.Range(0.55f, 1.3f)), size);
				}
				m.Solid(s < 0 ? -Half : inner, s < 0 ? -inner : Half, 0f, Under, near, 0.42f);
			}
			// A flat arch, its stones cut like a fan and some of them slipped.
			const int n = 9;
			for (int i = 0; i < n; i++)
			{
				float a = -inner - 0.1f + (inner * 2f + 0.2f) * i / n, b = -inner - 0.1f + (inner * 2f + 0.2f) * (i + 1) / n, torn = m.Random.Range(0.42f, 0.8f);
				float low = lintel + (variant == 1 && (i == 3 || i == 6) ? 0.14f : m.Random.Range(0f, 0.04f)) + (i == n / 2 ? 0f : 0.03f);
				m.Block(Trim, new Vector3(a, low, near + (i == n / 2 ? -0.05f : 0f)), new Vector3(b, Under, torn), 0.03f, All & ~Mason.Faces.Over);
			}
			m.Solid(-inner, inner, lintel, Under, near, 0.42f);
			return m.Piece;
		}

		// ── Doors ─────────────────────────────────────────────────────

		private static KitPiece LockSign(bool far, int variant)
		{
			var m = new Mason(DungeonRole.LockSign, "Lock Sign " + (variant + 1), far);
			const float z = -W, y = 3.86f;
			m.Block(Trim, new Vector3(-0.3f, y - 0.26f, z - 0.11f), new Vector3(0.3f, y + 0.26f, z + 0.02f), 0.05f, All & ~Mason.Faces.Back);
			Gem(m, new Vector3(0f, y, z - 0.11f), 0.17f, 0.09f, variant);
			for (int s = -1; s <= 1; s += 2)
			{
				m.Block(Iron, new Vector3(s * 0.27f - 0.02f, y - 0.2f, z - 0.135f), new Vector3(s * 0.27f + 0.02f, y + 0.2f, z - 0.1f), 0.008f, All & ~Mason.Faces.Back);
			}
			return m.Piece;
		}

		/// <summary>A cut stone set in an upright face that looks to -Z.</summary>
		internal static void Gem(Mason m, Vector3 at, float r, float proud, int variant)
		{
			DungeonMeshPart part = m.Piece.Part(Sign, variant);
			for (int i = 0; i < 6; i++)
			{
				float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
				Vector3 p = at + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), q = at + new Vector3(Mathf.Cos(b) * r, Mathf.Sin(b) * r, 0f);
				Vector3 p1 = Vector3.Lerp(p, at, 0.5f) + Vector3.back * proud, q1 = Vector3.Lerp(q, at, 0.5f) + Vector3.back * proud;
				Flat(m, part, Vector3.back + (p + q - at * 2f), p, q, q1, p1);
				Flat(m, part, Vector3.back, p1, q1, at + Vector3.back * proud);
			}
		}

		private static void Flat(Mason m, DungeonMeshPart part, Vector3 toward, params Vector3[] corners)
		{
			Vector3 n = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized, along = (corners[1] - corners[0]).normalized;
			n = Vector3.Dot(n, toward) < 0f ? -n : n;
			int first = part.Positions.Count;
			foreach (Vector3 corner in corners)
			{
				part.Vertex(m.At(corner), m.Way(n.x, n.y, n.z), m.Way(along.x, along.y, along.z), Vector3.Cross(m.Way(n.x, n.y, n.z), m.Way(along.x, along.y, along.z)));
			}
			for (int i = 2; i < corners.Length; i++)
			{
				part.Triangle(first, first + i - 1, first + i, m.Way(n.x, n.y, n.z));
			}
		}

		private const float LeafHalf = DungeonMesher.DoorHalfWidth - 0.03f, LeafMiddle = (DungeonMesher.DoorSpring + DungeonMesher.DoorRise) * 0.5f;

		private static float LeafTop(float x) => BuiltWalls.ArchHeight(x, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise) - 0.03f;

		/// <summary>Boards under iron bands, a lock of its colour on it or a bar across its far side.</summary>
		private static KitPiece Leaf(bool far, DungeonRole role, int variant)
		{
			var m = new Mason(role, role == DungeonRole.LeafLocked ? "Leaf Locked " + (variant + 1) : "Leaf Barred", far);
			m.Stand(Vector3.down * LeafMiddle);
			const int boards = 7;
			const float t = 0.055f, groove = 0.013f, foot = 0.02f;
			for (int i = 0; i < boards; i++)
			{
				float a = Mathf.Lerp(-LeafHalf, LeafHalf, i / (float)boards), b = Mathf.Lerp(-LeafHalf, LeafHalf, (i + 1f) / boards), c = (a + b) * 0.5f;
				for (int s = -1; s <= 1; s += 2)
				{
					float z = s * t, back = s * (t - groove);
					Vector3 o = Vector3.forward * s;
					m.Facet(Wood, o, Vector3.up, new Vector3(a + groove, foot, z), new Vector3(b - groove, foot, z), new Vector3(b - groove, LeafTop(b), z), new Vector3(c, LeafTop(c), z), new Vector3(a + groove, LeafTop(a), z));
					m.Facet(Wood, o + Vector3.left * 0.5f, Vector3.up, new Vector3(a, foot, back), new Vector3(a + groove, foot, z), new Vector3(a + groove, LeafTop(a), z), new Vector3(a, LeafTop(a), back));
					m.Facet(Wood, o + Vector3.right * 0.5f, Vector3.up, new Vector3(b, foot, back), new Vector3(b - groove, foot, z), new Vector3(b - groove, LeafTop(b), z), new Vector3(b, LeafTop(b), back));
				}
				m.Facet(Wood, Vector3.up, Vector3.right, new Vector3(a, LeafTop(a), -t), new Vector3(c, LeafTop(c), -t), new Vector3(c, LeafTop(c), t), new Vector3(a, LeafTop(a), t));
				m.Facet(Wood, Vector3.up, Vector3.right, new Vector3(c, LeafTop(c), -t), new Vector3(b, LeafTop(b), -t), new Vector3(b, LeafTop(b), t), new Vector3(c, LeafTop(c), t));
			}
			for (int s = -1; s <= 1; s += 2)
			{
				float x = s * LeafHalf;
				m.Face(Wood, Vector3.right * s, Vector3.up, new Vector3(x, foot, -t), new Vector3(x, foot, t), new Vector3(x, LeafTop(x), t), new Vector3(x, LeafTop(x), -t));
				foreach (float y in new[] { 0.42f, 1.42f, 2.28f })
				{
					float z0 = s < 0 ? -t - 0.022f : t, z1 = s < 0 ? -t : t + 0.022f;
					m.Block(Iron, new Vector3(-LeafHalf + 0.01f, y - 0.055f, z0), new Vector3(LeafHalf - 0.01f, y + 0.055f, z1), 0.01f, All & ~(s < 0 ? Mason.Faces.Back : Mason.Faces.Front));
					for (int i = 0; i < boards; i++)
					{
						float at = -LeafHalf + LeafHalf * 2f * (i + 0.5f) / boards;
						m.Turned(Vector3.down * LeafMiddle, s < 0 ? 0f : 180f);
						m.Boss(Iron, at - 0.026f, at + 0.026f, y - 0.026f, y + 0.026f, -t - 0.022f, 0.02f, 0.016f);
						m.Stand(Vector3.down * LeafMiddle);
					}
				}
				// The ring to pull it by.
				m.Turned(Vector3.down * LeafMiddle, s < 0 ? 0f : 180f);
				float ring = s < 0 ? 0.86f : -0.86f;
				if (role == DungeonRole.LeafLocked)
				{
					m.Block(Iron, new Vector3(ring - 0.17f, 1.0f, -t - 0.045f), new Vector3(ring + 0.17f, 1.36f, -t), 0.02f, All & ~Mason.Faces.Back);
					Gem(m, new Vector3(ring, 1.18f, -t - 0.045f), 0.1f, 0.05f, variant);
				}
				else
				{
					m.Block(Iron, new Vector3(ring - 0.05f, 1.12f, -t - 0.06f), new Vector3(ring + 0.05f, 1.22f, -t), 0.02f, All & ~Mason.Faces.Back);
					for (int i = 0; i < 6; i++)
					{
						float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f, r = 0.09f, z = -t - 0.05f;
						m.Facet(Iron, Vector3.back, Vector3.right, new Vector3(ring + Mathf.Sin(a) * r, 1.08f + Mathf.Cos(a) * r, z), new Vector3(ring + Mathf.Sin(b) * r, 1.08f + Mathf.Cos(b) * r, z), new Vector3(ring + Mathf.Sin(b) * (r - 0.022f), 1.08f + Mathf.Cos(b) * (r - 0.022f), z), new Vector3(ring + Mathf.Sin(a) * (r - 0.022f), 1.08f + Mathf.Cos(a) * (r - 0.022f), z));
					}
				}
				m.Stand(Vector3.down * LeafMiddle);
			}
			if (role == DungeonRole.LeafBarred)
			{
				m.Block(Wood, new Vector3(-LeafHalf + 0.02f, 1.6f, t + 0.03f), new Vector3(LeafHalf - 0.02f, 1.8f, t + 0.16f), 0.02f);
				for (int s = -1; s <= 1; s += 2)
				{
					m.Block(Iron, new Vector3(s * 0.7f - 0.04f, 1.52f, t), new Vector3(s * 0.7f + 0.04f, 1.6f, t + 0.2f), 0.01f, All & ~Mason.Faces.Front);
					m.Block(Iron, new Vector3(s * 0.7f - 0.04f, 1.6f, t + 0.17f), new Vector3(s * 0.7f + 0.04f, 1.72f, t + 0.2f), 0.01f);
				}
			}
			m.Home();
			m.Solid(-LeafHalf, LeafHalf, -LeafMiddle, LeafMiddle, -0.08f, 0.08f);
			return m.Piece;
		}

		/// <summary>A piece of wall that swings: the same courses run over it, and only its outline shows.</summary>
		private static KitPiece SecretLeaf(bool far)
		{
			var m = new Mason(DungeonRole.LeafSecret, "Leaf Secret", far);
			m.Stand(Vector3.down * LeafMiddle);
			const float z = W - 0.015f, foot = 0.015f;
			const int n = 10;
			for (int i = 0; i < n; i++)
			{
				float a = -LeafHalf * Mathf.Cos(i * Mathf.PI / n), b = -LeafHalf * Mathf.Cos((i + 1) * Mathf.PI / n);
				for (int s = -1; s <= 1; s += 2)
				{
					m.Face(Wall, Vector3.forward * s, Vector3.right, new Vector3(a, foot, s * z), new Vector3(b, foot, s * z), new Vector3(b, LeafTop(b), s * z), new Vector3(a, LeafTop(a), s * z));
				}
				m.Facet(Trim, new Vector3((a + b) * 0.5f, 1f, 0f), Vector3.right, new Vector3(a, LeafTop(a), -z), new Vector3(b, LeafTop(b), -z), new Vector3(b, LeafTop(b), z), new Vector3(a, LeafTop(a), z));
			}
			for (int s = -1; s <= 1; s += 2)
			{
				float x = s * LeafHalf;
				m.Face(Trim, Vector3.right * s, Vector3.forward, new Vector3(x, foot, -z), new Vector3(x, foot, z), new Vector3(x, LeafTop(x), z), new Vector3(x, LeafTop(x), -z));
				m.Turned(Vector3.down * LeafMiddle, s < 0 ? 0f : 180f);
				// Worn shiny by hands: the stone to push.
				m.Boss(Wall, 0.635f, 0.925f, Course * 4f + 0.01f, Course * 5f - 0.01f, -z, 0.02f, 0.02f);
				m.Boss(Wall, -0.6f, -0.17f, Course * 6f + 0.01f, Course * 7f - 0.01f, -z, 0.03f, 0.02f);
				m.Stand(Vector3.down * LeafMiddle);
			}
			m.Home();
			m.Solid(-LeafHalf, LeafHalf, -LeafMiddle, LeafMiddle, -0.25f, 0.25f);
			// Its courses are counted from the floor, as the wall's.
			m.Piece.CountFrom(Vector3.up * LeafMiddle);
			return m.Piece;
		}

		private static KitPiece Seal(bool far, int variant)
		{
			var m = new Mason(DungeonRole.Seal, "Seal " + (variant + 1), far);
			DungeonMeshPart part = m.Piece.Part(Sign, variant);
			const float r = 0.2f, h = 0.32f, belt = 0.07f;
			for (int i = 0; i < 6; i++)
			{
				float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
				Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r;
				Flat(m, part, p + q, p + Vector3.down * belt, q + Vector3.down * belt, q + Vector3.up * belt, p + Vector3.up * belt);
				for (int s = -1; s <= 1; s += 2)
				{
					Flat(m, part, p + q + Vector3.up * s * 0.1f, p + Vector3.up * s * belt, q + Vector3.up * s * belt, Vector3.up * s * h);
				}
			}
			// The claw that holds it.
			for (int i = 0; i < 3; i++)
			{
				m.Turned(Vector3.zero, i * 120f);
				m.Block(Iron, new Vector3(-0.018f, -0.37f, 0.03f), new Vector3(0.018f, -0.33f, 0.22f), 0.006f);
				m.Block(Iron, new Vector3(-0.018f, -0.37f, 0.2f), new Vector3(0.018f, 0.03f, 0.235f), 0.006f);
			}
			m.Home();
			return m.Piece;
		}

		private static KitPiece WayOut(bool far)
		{
			var m = new Mason(DungeonRole.WayOut, "Way Out", far);
			DungeonMeshPart part = m.Piece.Part(Sign, PortalSign);
			foreach (float side in new[] { 1f, -1f })
			{
				Vector3 normal = Vector3.forward * side, at = normal * 0.02f + Vector3.up * 1.25f;
				int middle = part.Vertex(at, normal, Vector3.right, Vector3.up), last = -1;
				for (int i = 0; i <= 20; i++)
				{
					// An upright oval.
					float a = i * Mathf.PI * 0.1f;
					int next = part.Vertex(at + new Vector3(Mathf.Cos(a) * 0.62f, Mathf.Sin(a) * 1.1f, 0f), normal, Vector3.right, Vector3.up);
					if (last >= 0)
					{
						part.Triangle(middle, last, next, normal);
					}
					last = next;
				}
			}
			return m.Piece;
		}

		/// <summary>The part of <see cref="DungeonSurface.Sign"/> that is no lock's: the light in a way out.</summary>
		internal const int PortalSign = 1000;

		/// <summary>On a wall behind it: its Z points into the room.</summary>
		private static KitPiece Lever(bool far)
		{
			var m = new Mason(DungeonRole.Lever, "Lever", far);
			m.Turned(Vector3.zero, 180f);
			m.Block(Iron, new Vector3(-0.12f, -0.26f, -0.05f), new Vector3(0.12f, 0.26f, 0.03f), 0.015f, All & ~Mason.Faces.Back);
			foreach (float y in new[] { -0.2f, 0.2f })
			{
				m.Boss(Iron, -0.03f, 0.03f, y - 0.03f, y + 0.03f, -0.05f, 0.025f, 0.018f);
			}
			m.Block(Iron, new Vector3(-0.06f, -0.09f, -0.12f), new Vector3(0.06f, 0.06f, -0.04f), 0.015f, All & ~Mason.Faces.Back);
			// The arm leans up and out of its slot.
			Vector3 arm = new Vector3(0f, 0.55f, -0.84f).normalized;
			m.Stand(new Vector3(0f, 0f, 0.09f), Vector3.left, arm.y * Vector3.up - arm.z * Vector3.forward, Vector3.Cross(Vector3.left, arm.y * Vector3.up - arm.z * Vector3.forward));
			m.Turn(Iron, Vector3.zero, new[] { new Vector2(0.026f, 0f), new Vector2(0.02f, 0.33f) }, 6, smooth: true);
			m.Turn(Wood, Vector3.up * 0.31f, new[] { new Vector2(0.022f, 0f), new Vector2(0.036f, 0.02f), new Vector2(0.042f, 0.09f), new Vector2(0.03f, 0.15f) }, 6, true, true, true);
			m.Home();
			return m.Piece;
		}

		// ── Traps ─────────────────────────────────────────────────────

		private const float Trap = DungeonTraps.HalfWidth;

		/// <summary>The edge of a trap in the floor: seen before it is stepped on.</summary>
		private static KitPiece TrapFrame(bool far)
		{
			var m = new Mason(DungeonRole.TrapFrame, "Trap Frame", far);
			for (int k = 0; k < 4; k++)
			{
				m.Turned(Vector3.zero, k * 90f);
				for (int i = 0; i < 2; i++)
				{
					float a = Mathf.Lerp(-Trap, Trap - 0.18f, i / 2f), b = Mathf.Lerp(-Trap, Trap - 0.18f, (i + 1) / 2f);
					m.Block(Trim, new Vector3(a, -0.03f, Trap - 0.18f), new Vector3(b, 0.035f, Trap), 0.015f, All & ~Mason.Faces.Below);
				}
			}
			m.Home();
			return m.Piece;
		}

		private const float Inside = Trap - 0.18f;

		private static void Bed(Mason m, DungeonSurface surface, float y) => m.Face(surface, Vector3.up, Vector3.right, new Vector3(-Inside, y, -Inside), new Vector3(Inside, y, -Inside), new Vector3(Inside, y, Inside), new Vector3(-Inside, y, Inside));

		private static KitPiece Spikes(bool far)
		{
			var m = new Mason(DungeonRole.TrapSpikes, "Trap Spikes", far);
			Bed(m, Iron, 0.012f);
			for (int j = 0; j < 4; j++)
			{
				for (int i = 0; i < 4; i++)
				{
					float x = -0.63f + i * 0.42f + ((j & 1) == 0 ? 0.05f : -0.05f), z = -0.63f + j * 0.42f, h = m.Random.Range(0.4f, 0.62f);
					m.Turn(Iron, new Vector3(x, 0.012f, z), new[] { new Vector2(0.085f, 0f), new Vector2(0.075f, 0.02f), new Vector2(0.034f, 0.05f), new Vector2(0.024f, h * 0.6f), new Vector2(0.002f, h) }, 5);
				}
			}
			return m.Piece;
		}

		private static KitPiece Plates(bool far)
		{
			var m = new Mason(DungeonRole.TrapDarts, "Trap Plates", far);
			for (int j = 0; j < 3; j++)
			{
				for (int i = 0; i < 3; i++)
				{
					float s = Inside * 2f / 3f, x = -Inside + i * s, z = -Inside + j * s, y = (i + j & 1) == 0 ? 0.045f : 0.028f;
					m.Block(Trim, new Vector3(x + 0.012f, -0.02f, z + 0.012f), new Vector3(x + s - 0.012f, y, z + s - 0.012f), 0.014f, All & ~Mason.Faces.Below);
				}
			}
			Bed(m, Iron, 0.006f);
			return m.Piece;
		}

		private static KitPiece Grate(bool far)
		{
			var m = new Mason(DungeonRole.TrapFire, "Trap Grate", far);
			Bed(m, Rubble, 0.008f);
			for (int i = 0; i < 9; i++)
			{
				float x = -Inside + Inside * 2f * (i + 0.5f) / 9f;
				m.Block(Iron, new Vector3(x - 0.03f, 0.01f, -Inside), new Vector3(x + 0.03f, 0.045f, Inside), 0.01f, All & ~Mason.Faces.Below);
			}
			for (int i = 0; i < 2; i++)
			{
				float z = (i - 0.5f) * 0.9f;
				m.Block(Iron, new Vector3(-Inside, 0.03f, z - 0.035f), new Vector3(Inside, 0.06f, z + 0.035f), 0.01f, All & ~Mason.Faces.Below);
			}
			return m.Piece;
		}

		private static KitPiece Fallen(bool far)
		{
			var m = new Mason(DungeonRole.TrapFalling, "Trap Fallen Stones", far);
			Bed(m, Rubble, 0.012f);
			for (int i = 0; i < 9; i++)
			{
				float size = i < 3 ? m.Random.Range(0.34f, 0.5f) : m.Random.Range(0.12f, 0.26f);
				m.Lump(Rubble, new Vector3(m.Random.Range(-0.68f, 0.68f), size * 0.2f, m.Random.Range(-0.68f, 0.68f)), size);
			}
			return m.Piece;
		}

		/// <summary>Three small stone faces that spit the darts, a hand above the knee.</summary>
		private static KitPiece DartMouths(bool far)
		{
			var m = new Mason(DungeonRole.TrapDartMouths, "Dart Mouths", far);
			for (int i = -1; i <= 1; i++)
			{
				float x = i * 0.62f, y = 1.05f + (i == 0 ? 0.18f : 0f);
				m.Block(Trim, new Vector3(x - 0.17f, y - 0.17f, -W - 0.1f), new Vector3(x + 0.17f, y + 0.17f, -W + 0.02f), 0.035f, All & ~Mason.Faces.Back);
				m.Boss(Iron, x - 0.075f, x + 0.075f, y - 0.075f, y + 0.075f, -W - 0.1f, 0.015f, 0.04f);
			}
			return m.Piece;
		}
	}
}
#endif
