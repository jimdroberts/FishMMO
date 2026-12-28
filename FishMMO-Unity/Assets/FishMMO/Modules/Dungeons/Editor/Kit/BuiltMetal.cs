#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Built kits of metal: walls of riveted plates between ribs, of ridged sheet and with pipes along them, girders, gratings
	/// and rails of pipe. What has no better shape in metal comes from the stone pieces.
	/// </summary>
	internal static class BuiltMetal
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Iron = DungeonSurface.Iron, Floor = DungeonSurface.Floor, Rubble = DungeonSurface.Rubble;
		private const KitShape Shape = KitShape.Metal;
		/// <summary>Where the ribs beside a wall's middle stand: a hidden door fits between them, so every plated wall could have one.</summary>
		private const float Rib = 1.4f, Proud = 0.12f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new BuiltWalls.Height(h);
				yield return Plated(far, height, 0);
				yield return Plated(far, height, 1);
				yield return Ridged(far, height);
				yield return Torn(far, height);
				yield return Opening(far, height, false);
				yield return Opening(far, height, true);
				yield return Secret(far, height);
				yield return Post(far, height, false);
				yield return Post(far, height, true);
				yield return Pillar(far, height, false);
				yield return Pillar(far, height, true);
			}
			yield return Stump(far);
			yield return Laid(far, "Floor Plates", 1.3f, 0f, 0);
			yield return Laid(far, "Floor Plates Grated", 0.8f, 0f, 1);
			yield return Laid(far, "Floor Plates Buckled", 0.6f, 0.9f, 2);
			yield return Roof(far, false);
			yield return Roof(far, true);
			yield return Beam(far);
			yield return Bracket(far);
			yield return Railing(far, 0);
			yield return Railing(far, 1);
			yield return Stair(Begin(far, Shape, DungeonRole.Stair, "Stair Plates"), DungeonSurface.Steps, Iron, 0.04f);
			for (int s = -1; s <= 1; s += 2)
			{
				Mason m = Begin(far, Shape, s < 0 ? DungeonRole.StairFlankLeft : DungeonRole.StairFlankRight, s < 0 ? "Flank Left" : "Flank Right");
				yield return Flank(m, Wall, Iron, s, (a, b, toward) =>
				{
					for (int i = 0; i < 14; i++)
					{
						Rivet(m, Iron, Vector3.Lerp(a, b, (i + 0.5f) / 14f) + toward * 0.07f, toward);
					}
				});
				yield return StairRail(far, s);
			}
		}

		// ── Walls ─────────────────────────────────────────────────────

		private static void On(Mason m, DungeonSurface surface, float x0, float y0, float x1, float y1, float wide, float proud, Mason.Faces seen = Bar)
		{
			Rail(m, surface, new Vector3(x0, y0, Z), new Vector3(x1, y1, Z), Vector3.back, wide, 0f, proud, seen, proud > 0.03f ? 0.012f : 0f);
		}

		/// <summary>Rivets in a line on the wall, so far out of it.</summary>
		private static void Row(Mason m, float x0, float y0, float x1, float y1, float proud, float apart = 0.5f)
		{
			var from = new Vector3(x0, y0, Z - proud);
			var to = new Vector3(x1, y1, Z - proud);
			int n = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / apart));
			for (int i = 0; i < n; i++)
			{
				Rivet(m, Iron, Vector3.Lerp(from, to, (i + 0.5f) / n), Vector3.back);
			}
		}

		/// <summary>The kick plate, the head band and the ribs of every plated wall. A rib is a girder: a web, and a flange before it.</summary>
		private static void Skeleton(Mason m, BuiltWalls.Height height, float gap = 0f)
		{
			float foot = height.Foot ? 0.34f : 0f, head = height.Top - (height.Crown ? 0.28f : 0f);
			if (height.Foot && m.Far)
			{
				Strip(m, Iron, gap, 0f, 0.34f);
			}
			else if (height.Foot)
			{
				foreach ((float a, float b) in gap > 0f ? new[] { (-Half, -gap), (gap, Half) } : new[] { (-Half, Half) })
				{
					On(m, Iron, a, 0.17f, b, 0.17f, 0.34f, 0.05f, gap > 0f ? BarEnds : Bar);
				}
			}
			if (height.Crown)
			{
				On(m, Iron, -Half, head + 0.14f, Half, head + 0.14f, 0.28f, Proud + 0.02f);
				Row(m, -2f, head + 0.14f, 2f, head + 0.14f, Proud + 0.02f, 0.8f);
			}
			for (int s = -1; s <= 1; s += 2)
			{
				float x = s * Rib;
				if (!m.Far)
				{
					On(m, Iron, x, 0f, x, head, 0.07f, Proud - 0.03f, Upright(height) & ~Mason.Faces.Front);
				}
				Rail(m, Iron, new Vector3(x, 0f, Z), new Vector3(x, head, Z), Vector3.back, 0.26f, m.Far ? 0f : Proud - 0.03f, Proud, m.Far ? Upright(height) : Upright(height), 0f);
				Row(m, x, foot, x, head, Proud, 1.3f);
			}
		}

		/// <summary>From afar, what is painted on the wall's face is enough of a plate as thin as these.</summary>
		private static void Strip(Mason m, DungeonSurface surface, float gap, float y0, float y1)
		{
			for (int s = -1; s <= 1; s += 2)
			{
				if (gap > 0f || s < 0)
				{
					m.Plane(surface, s < 0 ? -Half : gap, s < 0 && gap > 0f ? -gap : Half, y0, y1, Z - 0.004f);
				}
			}
		}

		/// <summary>Plates lapped over each other between two ribs, and on some a pair of pipes over head height.</summary>
		private static KitPiece Plated(bool far, BuiltWalls.Height height, int kind)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, kind == 0 ? "Wall Plated" : "Wall Piped", kind == 0 ? 1.3f : 0.8f);
			m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
			Skeleton(m, height);
			// The seams: a strap over each, riveted on both its sides.
			float y = kind == 0 ? 2.9f : 1.0f;
			if (m.Far)
			{
				Strip(m, Trim, 0f, y - 0.08f, y + 0.08f);
			}
			foreach ((float a, float b) in m.Far ? new (float, float)[0] : new[] { (-Half + 0.4f, -Rib - 0.13f), (-Rib + 0.13f, Rib - 0.13f), (Rib + 0.13f, Half - 0.4f) })
			{
				On(m, Trim, a, y, b, y, 0.16f, 0.022f);
				Row(m, a, y, b, y, 0.022f, 0.8f);
			}
			if (kind == 0)
			{
				if (!m.Far)
				{
					On(m, Trim, 0.45f, y + 0.08f, 0.45f, height.Top - (height.Crown ? 0.28f : 0f), 0.14f, 0.022f);
					Row(m, 0.45f, y + 0.2f, 0.45f, height.Top - 0.4f, 0.022f, 0.8f);
				}
			}
			else
			{
				foreach ((float at, float r) in new[] { (3.25f, 0.07f), (3.5f, 0.05f) })
				{
					Pipe(m, new Vector3(-Half, at, Z + 0.01f - r), new Vector3(Half, at, Z + 0.01f - r), r, m.Far ? 4 : 6, true);
				}
				foreach (float x in m.Far ? new float[0] : new[] { -0.7f, 0.75f })
				{
					On(m, Iron, x, 3.12f, x, 3.64f, 0.08f, 0.146f, BarEnds);
				}
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>A length of pipe.</summary>
		private static void Pipe(Mason m, Vector3 from, Vector3 to, float r, int sides = 6, bool ended = false)
		{
			OpenRoots.Along(m, Iron, new[] { from, to }, new[] { r, r }, sides, ended);
		}

		/// <summary>Ridged sheet from the kick plate to the head.</summary>
		private static KitPiece Ridged(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, "Wall Ridged", 0.8f);
			float foot = height.Foot ? 0.34f : 0f, head = height.Top - (height.Crown ? 0.28f : 0f);
			if (m.Far)
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z - 0.015f);
			}
			else
			{
				// Flat, slope, ridge, slope; the outermost flats run on into the next cell.
				const int ridges = 10;
				const float step = 5f / ridges, slope = 0.05f, high = 0.036f;
				var line = new List<Vector2>();
				for (int i = 0; i < ridges; i++)
				{
					float x = -Half + i * step;
					line.Add(new Vector2(x + step * 0.25f, Z));
					line.Add(new Vector2(x + step * 0.25f + slope, Z - high));
					line.Add(new Vector2(x + step * 0.75f - slope, Z - high));
					line.Add(new Vector2(x + step * 0.75f, Z));
				}
				line.Insert(0, new Vector2(-Half, Z));
				line.Add(new Vector2(Half, Z));
				for (int i = 0; i + 1 < line.Count; i++)
				{
					Vector2 p = line[i], q = line[i + 1];
					m.Face(Wall, new Vector3(q.y - p.y, 0f, p.x - q.x), Vector3.right, new Vector3(p.x, 0f, p.y), new Vector3(q.x, 0f, q.y), new Vector3(q.x, height.Top, q.y), new Vector3(p.x, height.Top, p.y));
				}
				if (!height.Foot)
				{
					// What stands out of it, from below.
					m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-Half, 0f, Z - high), new Vector3(Half, 0f, Z - high), new Vector3(Half, 0f, Z), new Vector3(-Half, 0f, Z));
					// And from above, between the ridges.
					m.Face(Trim, Vector3.up, Vector3.right, new Vector3(-Half, 0.002f, Z - high), new Vector3(Half, 0.002f, Z - high), new Vector3(Half, 0.002f, Z), new Vector3(-Half, 0.002f, Z));
				}
			}
			if (height.Foot)
			{
				On(m, Iron, -Half, foot * 0.5f, Half, foot * 0.5f, foot, 0.07f);
				Row(m, -2f, foot * 0.5f, 2f, foot * 0.5f, 0.07f, 0.8f);
			}
			if (height.Crown)
			{
				On(m, Iron, -Half, head + 0.14f, Half, head + 0.14f, 0.28f, Proud);
				Row(m, -2f, head + 0.14f, 2f, head + 0.14f, Proud, 0.8f);
			}
			On(m, Iron, -Half, 2.95f, Half, 2.95f, 0.14f, 0.06f);
			Row(m, -2f, 2.95f, 2f, 2.95f, 0.06f, 0.8f);
			Back(m, height, m.Far ? 0.015f : 0f);
			return m.Piece;
		}

		/// <summary>A plate torn off: the frame behind it, and the plate hanging by its last rivets.</summary>
		private static KitPiece Torn(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, "Wall Torn", 0.6f, 0.9f);
			m.Piece.Flat = false;
			var hole = Rect.MinMaxRect(-1.05f, 0.95f, 0.95f, 2.6f);
			if (m.Far)
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
				m.Plane(Rubble, hole.xMin, hole.xMax, hole.yMin, hole.yMax, Z - 0.004f);
			}
			else
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z, new List<Rect> { hole });
				m.Pocket(Iron, Rubble, hole, Z, 0.2f);
				// What carried it, crossing the hole.
				Rail(m, Iron, new Vector3(-0.1f, hole.yMin, Z + 0.2f), new Vector3(-0.1f, hole.yMax, Z + 0.2f), Vector3.back, 0.1f, 0f, 0.12f, Bar);
				Rail(m, Iron, new Vector3(hole.xMin, 1.7f, Z + 0.2f), new Vector3(hole.xMax, 1.7f, Z + 0.2f), Vector3.back, 0.08f, 0f, 0.1f, Bar);
				// Bent out over the foot, still fast on its left.
				Vector3 a = new Vector3(hole.xMin, 1.05f, Z - 0.012f), b = new Vector3(hole.xMin, 2.45f, Z - 0.012f), c = new Vector3(0.1f, 2.05f, Z - 0.24f), d = new Vector3(-0.05f, 0.75f, Z - 0.2f), e = new Vector3(0.55f, 1.55f, Z - 0.46f), f = new Vector3(0.38f, 0.62f, Z - 0.4f);
				foreach (Vector3 way in new[] { Vector3.back, Vector3.forward })
				{
					// The sheet has a thickness: two faces in one place would fight for it.
					Vector3 thick = way * 0.008f;
					m.Facet(Iron, way, Vector3.right, a + thick, b + thick, c + thick);
					m.Facet(Iron, way, Vector3.right, a + thick, c + thick, d + thick);
					m.Facet(Iron, way, Vector3.right, d + thick, c + thick, e + thick);
					m.Facet(Iron, way, Vector3.right, d + thick, e + thick, f + thick);
				}
				Vector3[] rim = { b, c, e, f, d, a, b };
				for (int i = 0; i + 1 < rim.Length; i++)
				{
					Vector3 p = rim[i], q = rim[i + 1], half = Vector3.back * 0.008f;
					m.Facet(Iron, (p + q) * 0.5f - (c + d) * 0.5f, q - p, p + half, q + half, q - half, p - half);
				}
			}
			Skeleton(m, height);
			Back(m, height);
			return m.Piece;
		}

		/// <summary>An opening in a ring of plate, a bead of rivets round it.</summary>
		private static KitPiece Opening(bool far, BuiltWalls.Height height, bool door)
		{
			(float half, float spring, float rise) = Way(door);
			Mason m = Begin(far, Shape, door ? DungeonRole.Door : DungeonRole.Arch, height, door ? "Door Ringed" : "Arch Ringed");
			Pierced(m, height, half, spring, rise);
			const float wide = 0.34f, proud = 0.1f, w = Z - proud;
			var inner = new List<Vector2> { new Vector2(-half, 0f) };
			var outer = new List<Vector2> { new Vector2(-half - wide, 0f) };
			for (int i = 0; i <= KitShapes.ArchSides; i++)
			{
				float a = Mathf.PI - i * Mathf.PI / KitShapes.ArchSides;
				inner.Add(KitShapes.Arch(i, half, spring, rise));
				outer.Add(new Vector2(Mathf.Cos(a) * (half + wide), spring + Mathf.Sin(a) * (rise + wide)));
			}
			inner.Add(new Vector2(half, 0f));
			outer.Add(new Vector2(half + wide, 0f));
			for (int i = 0; i + 1 < inner.Count; i++)
			{
				Vector2 p = inner[i], q = inner[i + 1], r = outer[i + 1], s = outer[i];
				Vector3 along = new Vector3(q.x - p.x, q.y - p.y, 0f), away = new Vector3(r.x + s.x - p.x - q.x, r.y + s.y - p.y - q.y, 0f);
				Vector3 V(Vector2 v, float z) => new Vector3(v.x, v.y, z);
				m.Facet(Iron, Vector3.back, along, V(p, w), V(q, w), V(r, w), V(s, w));
				m.Facet(Iron, away, along, V(s, w), V(r, w), V(r, Z), V(s, Z));
				m.Facet(Iron, -away, along, V(p, w), V(q, w), V(q, Z), V(p, Z));
				int n = i == 0 || i == inner.Count - 2 ? 5 : 1;
				for (int k = 0; k < n; k++)
				{
					float t = (k + 0.5f) / n;
					Vector2 at = (Vector2.Lerp(p, q, t) + Vector2.Lerp(s, r, t)) * 0.5f;
					Rivet(m, Iron, V(at, w), Vector3.back, 0.045f, 0.03f);
				}
			}
			if (height.Crown)
			{
				float head = height.Top - 0.28f;
				On(m, Iron, -Half, head + 0.14f, Half, head + 0.14f, 0.28f, Proud + 0.02f);
				Row(m, -2f, head + 0.14f, 2f, head + 0.14f, Proud + 0.02f, 0.4f);
			}
			return m.Piece;
		}

		/// <summary>A plated wall whose middle opens.</summary>
		private static KitPiece Secret(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Secret, height, "Secret Plated");
			Pierced(m, height, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			Skeleton(m, height, DungeonMesher.DoorHalfWidth + 0.02f);
			return m.Piece;
		}

		// ── Posts and pillars ─────────────────────────────────────────

		private static KitPiece Post(bool far, BuiltWalls.Height height, bool banded)
		{
			Mason m = Begin(far, Shape, DungeonRole.Post, height, banded ? "Post Banded" : "Post Plated", banded ? 0.7f : 1f);
			Quarter(m, banded ? Wall : Iron, D, 0f, height.Top, 0.03f);
			void Band(float y0, float y1, float proud)
			{
				// Of the light one only its head is left, and one looks up under that.
				Quarter(m, Iron, D + proud, y0, y1, 0.03f, true, true, !m.Far);
				float y = (y0 + y1) * 0.5f;
				if (proud > 0.03f)
				{
					return;
				}
				Rivet(m, Iron, new Vector3(-0.23f, y, -D - proud), Vector3.back);
				Rivet(m, Iron, new Vector3(-D - proud, y, -0.23f), Vector3.left);
			}
			if (height.Foot && !m.Far)
			{
				Band(0f, 0.36f, 0.05f);
			}
			if (height.Crown)
			{
				Band(height.Top - 0.3f, height.Top, 0.06f);
			}
			foreach (float y in banded && !m.Far ? new[] { 1.4f, 2.5f, 3.6f } : new float[0])
			{
				Band(y, y + 0.16f, 0.022f);
			}
			for (float y = 0.75f; y < height.Top - 0.4f && !banded; y += 1.8f)
			{
				Rivet(m, Iron, new Vector3(-0.36f, y, -D), Vector3.back);
				Rivet(m, Iron, new Vector3(-D, y, -0.36f), Vector3.left);
			}
			if (!height.Crown)
			{
				Lid(m, 0.03f);
			}
			if (!height.Foot)
			{
				Sole(m, banded ? Wall : Iron, 0.03f);
			}
			m.Solid(-D, 0f, 0f, height.Top, -D, 0f);
			return m.Piece;
		}

		/// <summary>A girder on end, or a pipe with flanges bolted through.</summary>
		private static KitPiece Pillar(bool far, BuiltWalls.Height height, bool pipe)
		{
			Mason m = Begin(far, Shape, DungeonRole.Pillar, height, pipe ? "Pillar Pipe" : "Pillar Girder", pipe ? 0.8f : 1f);
			float top = height.Top;
			const Mason.Faces upright = Mason.Faces.Sides | Mason.Faces.Front | Mason.Faces.Back;
			if (pipe)
			{
				m.Turn(Iron, Vector3.zero, new[] { new Vector2(0.33f, 0f), new Vector2(0.33f, top) }, m.Far ? 6 : 10, smooth: !m.Far);
				foreach (float y in m.Far ? new float[0] : new[] { 1.6f, 3.4f })
				{
					m.Turn(Iron, Vector3.zero, new[] { new Vector2(0.43f, y - 0.07f), new Vector2(0.43f, y + 0.07f) }, 10, true, true);
				}
			}
			else
			{
				m.Block(Iron, new Vector3(-0.045f, 0f, -0.3f), new Vector3(0.045f, top, 0.3f), 0f, Mason.Faces.Sides);
				for (int s = -1; s <= 1; s += 2)
				{
					m.Block(Iron, new Vector3(-0.34f, 0f, s < 0 ? -0.37f : 0.3f), new Vector3(0.34f, top, s < 0 ? -0.3f : 0.37f), 0f, upright);
					for (float y = 0.7f; y < top - 0.4f; y += 0.6f)
					{
						Rivet(m, Iron, new Vector3(-0.22f, y, s * 0.37f), Vector3.forward * s);
						Rivet(m, Iron, new Vector3(0.22f, y, s * 0.37f), Vector3.forward * s);
					}
				}
			}
			foreach ((bool on, float y0, float y1) in new[] { (height.Foot, 0f, 0.14f), (height.Crown, top - 0.16f, top) })
			{
				if (!on)
				{
					continue;
				}
				m.Block(Iron, new Vector3(-0.52f, y0, -0.52f), new Vector3(0.52f, y1, 0.52f), 0.02f, Mason.Faces.All & ~(y0 > 0f ? Mason.Faces.Over : Mason.Faces.Below));
				for (int i = 0; i < 4; i++)
				{
					Rivet(m, Iron, new Vector3((i & 1) == 0 ? -0.43f : 0.43f, y0 > 0f ? y0 : y1, i < 2 ? -0.43f : 0.43f), y0 > 0f ? Vector3.down : Vector3.up, 0.05f, 0.04f);
				}
				m.Solid(-0.52f, 0.52f, y0, y1, -0.52f, 0.52f);
			}
			m.Solid(-0.36f, 0.36f, 0f, top, -0.38f, 0.38f);
			return m.Piece;
		}

		/// <summary>A pipe sheared off over its lower flange, its rim torn and bent out.</summary>
		private static KitPiece Stump(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.PillarBroken, "Pillar Sheared");
			const int sides = 10;
			const float r = 0.33f, high = 1.1f;
			m.Block(Iron, new Vector3(-0.52f, 0f, -0.52f), new Vector3(0.52f, 0.14f, 0.52f), 0.02f, Mason.Faces.All & ~Mason.Faces.Below);
			Shaft(m, Iron, sides, r, 0.14f, high);
			var rim = new Vector3[sides];
			for (int i = 0; i < sides; i++)
			{
				float a = (i + 0.5f) * Mathf.PI * 2f / sides, out_ = r + m.Random.Range(-0.06f, 0.14f);
				rim[i] = new Vector3(Mathf.Cos(a) * out_, high + m.Random.Range(0.08f, 0.5f), Mathf.Sin(a) * out_);
			}
			for (int i = 0; i < sides; i++)
			{
				float a = (i + 0.5f) * Mathf.PI * 2f / sides, b = (i + 1.5f) * Mathf.PI * 2f / sides;
				Vector3 p = new Vector3(Mathf.Cos(a) * r, high, Mathf.Sin(a) * r), q = new Vector3(Mathf.Cos(b) * r, high, Mathf.Sin(b) * r), way = new Vector3(p.x + q.x, 0f, p.z + q.z), down = Vector3.down * 0.7f, thin = new Vector3(p.x, 0f, p.z) * -0.04f, thinner = new Vector3(q.x, 0f, q.z) * -0.04f, tip = rim[i], next = rim[(i + 1) % sides];
				// Outside and inside of the thin sheet, its torn edge, and the dark down in it.
				m.Facet(Iron, way, q - p, p, q, next);
				m.Facet(Iron, way, q - p, p, next, tip);
				m.Facet(Iron, -way, q - p, p + thin, q + thinner, next + thinner);
				m.Facet(Iron, -way, q - p, p + thin, next + thinner, tip + thin);
				m.Facet(Iron, Vector3.up, q - p, tip, next, next + thinner, tip + thin);
				m.Facet(Iron, -way, q - p, p + down + thin, q + down + thinner, q + thinner, p + thin);
				m.Facet(Rubble, Vector3.up, Vector3.right, p + down, q + down, Vector3.up * (high - 0.7f));
			}
			OpenRoots.Along(m, Iron, new[] { new Vector3(-0.95f, r, 1.0f), new Vector3(1.0f, r, 0.86f) }, new[] { r, r }, sides, true);
			m.Solid(-0.52f, 0.52f, 0f, 0.14f, -0.52f, 0.52f);
			m.Solid(-0.36f, 0.36f, 0f, high + 0.2f, -0.36f, 0.36f);
			return m.Piece;
		}

		// ── Floors and ceilings ───────────────────────────────────────

		/// <summary>Plates bolted down; the grated one has bars over a dark drain, the buckled one a plate that gave way.</summary>
		private static KitPiece Laid(bool far, string name, float weight, float worn, int kind)
		{
			Mason m = Begin(far, Shape, DungeonRole.Floor, name, weight, worn);
			const float edge = -BuiltFloors.Joint, cut = 0.02f, deep = -0.085f;
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			if (m.Far)
			{
				m.Face(Floor, Vector3.up, Vector3.right, new Vector3(-Half, 0f, -Half), new Vector3(Half, 0f, -Half), new Vector3(Half, 0f, Half), new Vector3(-Half, 0f, Half));
				return m.Piece;
			}
			Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
			void Plate(float x0, float x1, float z0, float z1, float sag)
			{
				Vector3 middle = V((x0 + x1) * 0.5f, -sag, (z0 + z1) * 0.5f);
				var rim = new[] { V(x0 + cut, 0f, z0 + cut), V(x1 - cut, 0f, z0 + cut), V(x1 - cut, 0f, z1 - cut), V(x0 + cut, 0f, z1 - cut) };
				var foot = new[] { V(x0, edge, z0), V(x1, edge, z0), V(x1, edge, z1), V(x0, edge, z1) };
				if (sag <= 0f)
				{
					m.Face(Floor, Vector3.up, Vector3.right, rim);
				}
				for (int i = 0; i < 4; i++)
				{
					int j = (i + 1) % 4;
					if (sag > 0f)
					{
						m.Facet(Floor, Vector3.up, Vector3.right, rim[i], rim[j], middle);
					}
					Vector3 away = (foot[i] + foot[j]) * 0.5f - middle;
					m.Facet(Floor, new Vector3(away.x, 1f, away.z), Vector3.right, foot[i], foot[j], rim[j], rim[i]);
					if ((i & 1) != 0)
					{
						continue;
					}
					Vector3 corner = rim[i] + V(i == 0 || i == 3 ? 0.12f : -0.12f, 0f, i < 2 ? 0.12f : -0.12f);
					Rivet(m, Iron, corner, Vector3.up, 0.045f, 0.016f);
				}
			}
			if (kind == 0)
			{
				Plate(-Half, Half, -Half, 0f, 0f);
				Plate(-Half, Half, 0f, Half, 0f);
				return m.Piece;
			}
			for (int k = 0; k < 4; k++)
			{
				float x0 = (k & 1) == 0 ? -Half : 0f, z0 = k < 2 ? -Half : 0f;
				if (kind == 1 && k == 1)
				{
					// A strip of plate round the drain, so the cell's edge is as any other's.
					const float a = 0.5f, b = 2f;
					Plate(0f, Half, -Half, -b, 0f);
					Plate(0f, Half, -a, 0f, 0f);
					Plate(0f, a, -b, -a, 0f);
					Plate(b, Half, -b, -a, 0f);
					m.Face(Rubble, Vector3.up, Vector3.right, V(a, deep, -b), V(b, deep, -b), V(b, deep, -a), V(a, deep, -a));
					m.Face(Iron, Vector3.forward, Vector3.right, V(a, deep, -b), V(b, deep, -b), V(b, edge, -b), V(a, edge, -b));
					m.Face(Iron, Vector3.back, Vector3.right, V(a, deep, -a), V(b, deep, -a), V(b, edge, -a), V(a, edge, -a));
					m.Face(Iron, Vector3.right, Vector3.forward, V(a, deep, -b), V(a, deep, -a), V(a, edge, -a), V(a, edge, -b));
					m.Face(Iron, Vector3.left, Vector3.forward, V(b, deep, -b), V(b, deep, -a), V(b, edge, -a), V(b, edge, -b));
					for (int i = 0; i < 9; i++)
					{
						float x = a + (i + 0.5f) * (b - a) / 9f;
						m.Block(Iron, V(x - 0.028f, -0.05f, -b), V(x + 0.028f, -0.004f, -a), 0f, Mason.Faces.Over | Mason.Faces.Sides);
					}
					continue;
				}
				Plate(x0, x0 + Half, z0, z0 + Half, kind == 2 && k == 2 ? 0.07f : 0f);
			}
			return m.Piece;
		}

		/// <summary>Plates over girders, or a ridged roof with pipes under it.</summary>
		private static KitPiece Roof(bool far, bool piped)
		{
			Mason m = Begin(far, Shape, DungeonRole.Ceiling, piped ? "Ceiling Piped" : "Ceiling Girders", piped ? 0.8f : 1.2f);
			m.Face(DungeonSurface.Ceiling, Vector3.down, Vector3.right, new Vector3(-Half, Under, -Half), new Vector3(Half, Under, -Half), new Vector3(Half, Under, Half), new Vector3(-Half, Under, Half));
			float a = -Half + 0.006f, b = Half - 0.006f;
			foreach (float z in piped ? new[] { 0f } : new[] { -1.25f, 1.25f })
			{
				if (m.Far)
				{
					Rail(m, Iron, new Vector3(a, Under, z), new Vector3(b, Under, z), Vector3.down, 0.2f, 0f, 0.22f, BarEnds, 0f);
					continue;
				}
				Rail(m, Iron, new Vector3(a, Under, z), new Vector3(b, Under, z), Vector3.down, 0.07f, 0f, 0.2f, Mason.Faces.Below | Mason.Faces.Over | Mason.Faces.Sides, 0f);
				// Its upper side too: a ceiling over a shaft is seen from the storey above.
				Rail(m, Iron, new Vector3(a, Under, z), new Vector3(b, Under, z), Vector3.down, 0.24f, 0.18f, 0.22f, BarEnds | Mason.Faces.Back, 0f);
				for (int i = 0; i < 2; i++)
				{
					Rivet(m, Iron, new Vector3(-1.25f + i * 2.5f, Under - 0.22f, z), Vector3.down);
				}
			}
			if (piped)
			{
				foreach ((float z, float r) in new[] { (-1.7f, 0.13f), (-1.35f, 0.08f), (1.5f, 0.1f) })
				{
					Pipe(m, new Vector3(a, Under - 0.05f - r, z), new Vector3(b, Under - 0.05f - r, z), r, m.Far ? 4 : 6, true);
					if (m.Far)
					{
						continue;
					}
					Rail(m, Iron, new Vector3(0.6f, Under, z), new Vector3(0.66f, Under, z), Vector3.down, r * 2f + 0.05f, 0f, r * 2f + 0.07f, BarEnds, 0f);
				}
			}
			else if (!m.Far)
			{
				Rail(m, Trim, new Vector3(0f, Under, a), new Vector3(0f, Under, b), Vector3.down, 0.16f, 0f, 0.02f, Bar, 0f);
			}
			m.Solid(-Half, Half, Under, Under + 0.25f, -Half, Half);
			return m.Piece;
		}

		private static KitPiece Beam(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.Beam, "Beam Girder");
			const float low = Under - 0.42f, w = 0.2f;
			Vector3 a = new Vector3(-Half, Under, 0f), b = new Vector3(Half, Under, 0f);
			m.Solid(-Half, Half, low, Under, -w, w);
			if (m.Far)
			{
				Rail(m, Iron, a, b, Vector3.down, w * 2f, -0.05f, 0.42f, BarEnds, 0f);
				return m.Piece;
			}
			Rail(m, Iron, a, b, Vector3.down, 0.08f, -0.05f, 0.4f, Mason.Faces.Below | Mason.Faces.Over | Mason.Faces.Sides, 0f);
			Rail(m, Iron, a, b, Vector3.down, w * 2f, 0.36f, 0.42f, BarEnds | Mason.Faces.Back, 0f);
			Rail(m, Iron, a, b, Vector3.down, w * 2f, -0.05f, 0.04f, BarEnds, 0f);
			for (int i = 0; i < 2; i++)
			{
				float x = -1.25f + i * 2.5f;
				// Stiffeners from flange to flange.
				m.Block(Iron, new Vector3(x - 0.025f, low + 0.06f, -w + 0.02f), new Vector3(x + 0.025f, Under - 0.04f, w - 0.02f), 0f, Mason.Faces.Sides | Mason.Faces.Front | Mason.Faces.Back);
				Rivet(m, Iron, new Vector3(x - 0.1f, low, -0.1f), Vector3.down);
				Rivet(m, Iron, new Vector3(x + 0.1f, low, 0.1f), Vector3.down);
			}
			return m.Piece;
		}

		/// <summary>A gusset plate between a post and the girder on it.</summary>
		private static KitPiece Bracket(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.BeamBracket, "Beam Gusset");
			const float y1 = Under - 0.4f, y0 = y1 - 0.75f, z0 = 0.4f, z1 = 1.15f, w = 0.03f;
			for (int s = -1; s <= 1; s += 2)
			{
				m.Facet(Iron, Vector3.right * s, Vector3.forward, new Vector3(s * w, y0, z0), new Vector3(s * w, y1, z0), new Vector3(s * w, y1, z1));
				Rivet(m, Iron, new Vector3(s * w, y1 - 0.12f, z0 + 0.15f), Vector3.right * s);
				Rivet(m, Iron, new Vector3(s * w, y1 - 0.12f, z0 + 0.45f), Vector3.right * s);
				Rivet(m, Iron, new Vector3(s * w, y0 + 0.3f, z0 + 0.12f), Vector3.right * s);
			}
			Rail(m, Iron, new Vector3(0f, y0, z0), new Vector3(0f, y1, z1), new Vector3(0f, -1f, 1f), 0.2f, -0.02f, 0.02f, BarEnds | Mason.Faces.Back, 0f);
			return m.Piece;
		}

		// ── Railings ──────────────────────────────────────────────────

		private static KitPiece Railing(bool far, int variant)
		{
			Mason m = Begin(far, Shape, DungeonRole.Railing, variant == 0 ? "Railing Pipes" : "Railing Plates", variant == 0 ? 1f : 0.7f);
			const float z = -0.14f, top = DungeonMesher.RailHeight;
			Pipe(m, new Vector3(-Half, top - 0.04f, z), new Vector3(Half, top - 0.04f, z), 0.045f, 6, true);
			foreach (float x in new[] { -Half + 0.06f, -0.83f, 0.83f, Half - 0.06f })
			{
				Pipe(m, new Vector3(x, -0.02f, z), new Vector3(x, top - 0.05f, z), 0.035f, 5);
			}
			if (variant == 0)
			{
				Pipe(m, new Vector3(-Half, 0.4f, z), new Vector3(Half, 0.4f, z), 0.025f, 4);
				Pipe(m, new Vector3(-Half, 0.7f, z), new Vector3(Half, 0.7f, z), 0.025f, 4);
			}
			else
			{
				foreach ((float a, float b) in new[] { (-Half + 0.12f, -0.89f), (-0.77f, 0.77f), (0.89f, Half - 0.12f) })
				{
					m.Block(Trim, new Vector3(a, 0.16f, z - 0.015f), new Vector3(b, 0.86f, z + 0.015f), 0f);
				}
			}
			m.Block(Iron, new Vector3(-Half, -BuiltFloors.Joint, z - 0.02f), new Vector3(Half, 0.1f, z + 0.02f), 0f, Mason.Faces.All & ~Mason.Faces.Below);
			m.Solid(-Half, Half, 0f, top, z - 0.09f, z + 0.09f);
			return m.Piece;
		}

		private static KitPiece StairRail(bool far, int s)
		{
			Mason m = Begin(far, Shape, s < 0 ? DungeonRole.StairRailLeft : DungeonRole.StairRailRight, s < 0 ? "Stair Rail Left" : "Stair Rail Right");
			float x = s * (Half - 0.13f), top = DungeonMesher.RailHeight;
			Vector3 L(float y, float z) => new Vector3(x, y + (z + Half) * Slope + Rise * 0.5f, z);
			Pipe(m, L(top, -Half), L(top, Half), 0.045f, 6, true);
			Pipe(m, L(0.7f, -Half), L(0.7f, Half), 0.025f, 4);
			Pipe(m, L(0.4f, -Half), L(0.4f, Half), 0.025f, 4);
			foreach (float z in new[] { -Half + 0.08f, -0.83f, 0.83f, Half - 0.08f })
			{
				Pipe(m, L(-0.25f, z), L(top, z), 0.035f, 5);
			}
			LeaningSolid(m, x, 0.09f, top + 0.04f);
			return m.Piece;
		}
	}
}
#endif
