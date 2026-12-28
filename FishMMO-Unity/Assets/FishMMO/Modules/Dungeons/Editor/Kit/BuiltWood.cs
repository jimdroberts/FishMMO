#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Built kits of timber: frames filled in with whatever the kit's walls are, walls of boards and of trunks, boarded floors
	/// and ceilings on joists. What a carpenter would not make otherwise comes from the stone pieces.
	/// </summary>
	internal static class BuiltWood
	{
		private const DungeonSurface Wood = DungeonSurface.Wood, Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Iron = DungeonSurface.Iron, Floor = DungeonSurface.Floor, Rubble = DungeonSurface.Rubble;
		private const KitShape Shape = KitShape.Wood;
		/// <summary>Where the studs beside a wall's middle stand: a hidden door fits between them, so every framed wall could have one.</summary>
		private const float Stud = 1.38f, Proud = 0.11f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new BuiltWalls.Height(h);
				yield return Frame(far, height, false);
				yield return Frame(far, height, true);
				yield return Boards(far, height, false);
				yield return Boards(far, height, true);
				yield return Trunks(far, height);
				yield return Opening(far, height, false);
				yield return Opening(far, height, true);
				yield return Secret(far, height);
				yield return Post(far, height, false);
				yield return Post(far, height, true);
				yield return Pillar(far, height, false);
				yield return Pillar(far, height, true);
			}
			yield return Stump(far);
			yield return Laid(far, "Floor Boards", 1.4f, 0f, 0);
			yield return Laid(far, "Floor Boards Across", 1f, 0f, 1);
			yield return Laid(far, "Floor Boards Broken", 0.6f, 0.9f, 2);
			yield return Joists(far, false);
			yield return Joists(far, true);
			yield return Beam(far);
			yield return Bracket(far);
			yield return Railing(far, 0);
			yield return Railing(far, 1);
			yield return Stair(Begin(far, Shape, DungeonRole.Stair, "Stair Boards"), Wood, Wood, 0.055f);
			for (int s = -1; s <= 1; s += 2)
			{
				yield return Flank(Begin(far, Shape, s < 0 ? DungeonRole.StairFlankLeft : DungeonRole.StairFlankRight, s < 0 ? "Flank Left" : "Flank Right"), Wood, Wood, s);
				yield return StairRail(far, s);
			}
		}

		// ── Walls ─────────────────────────────────────────────────────

		/// <summary>A timber lying on the wall's face, by its two ends.</summary>
		private static void On(Mason m, float x0, float y0, float x1, float y1, float wide, float proud = Proud, Mason.Faces seen = Bar)
		{
			Rail(m, Wood, new Vector3(x0, y0, Z), new Vector3(x1, y1, Z), Vector3.back, wide, 0f, proud, seen);
		}

		/// <summary>The sill, the head and the studs every framed wall has.</summary>
		private static void Skeleton(Mason m, BuiltWalls.Height height, float gap = 0f)
		{
			float foot = height.Foot ? 0.3f : 0f, head = height.Top - (height.Crown ? 0.3f : 0f);
			if (height.Foot && m.Far)
			{
				// Painted on the wall, and the studs go down to the floor: enough of a sill from afar.
				foot = 0f;
				m.Plane(Wood, -Half, gap > 0f ? -gap : Half, 0f, 0.3f, Z - 0.004f);
				if (gap > 0f)
				{
					m.Plane(Wood, gap, Half, 0f, 0.3f, Z - 0.004f);
				}
			}
			else if (height.Foot)
			{
				foreach ((float a, float b) in gap > 0f ? new[] { (-Half, -gap), (gap, Half) } : new[] { (-Half, Half) })
				{
					On(m, a, 0.15f, b, 0.15f, 0.3f, Proud + 0.03f, gap > 0f ? BarEnds : Bar);
				}
			}
			if (height.Crown)
			{
				On(m, -Half, head + 0.15f, Half, head + 0.15f, 0.3f, Proud + 0.03f);
			}
			for (int s = -1; s <= 1; s += 2)
			{
				On(m, s * Stud, foot, s * Stud, head, 0.26f, Proud, Upright(height));
				if (!m.Far)
				{
					// Pegs where they are let into each other.
					Rivet(m, Wood, new Vector3(s * Stud, foot + 0.14f, Z - Proud), Vector3.back, 0.032f, 0.03f);
					Rivet(m, Wood, new Vector3(s * Stud, head - 0.14f, Z - Proud), Vector3.back, 0.032f, 0.03f);
				}
			}
		}

		/// <summary>Studs, rails and braces with the kit's own wall between them.</summary>
		private static KitPiece Frame(bool far, BuiltWalls.Height height, bool braced)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, braced ? "Wall Braced" : "Wall Framed", braced ? 1f : 1.2f);
			m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
			Skeleton(m, height);
			float foot = height.Foot ? 0.3f : 0f, head = height.Top - (height.Crown ? 0.3f : 0f), rail = 3.3f, inner = Stud - 0.13f, outer = Half - 0.42f;
			On(m, -inner, rail, inner, rail, 0.2f, Proud - 0.02f);
			for (int s = -1; s <= 1; s += 2)
			{
				if (braced)
				{
					On(m, s * (inner + 0.24f), head - 0.05f, s * outer, foot + 1.2f, 0.18f, Proud - 0.03f, BarEnds);
					if (m.Far)
					{
						continue;
					}
					On(m, s * outer, foot + 1.3f, s * (inner + 0.24f), foot + 0.05f, 0.18f, Proud - 0.035f, BarEnds);
				}
				else
				{
					foreach (float y in m.Far ? new[] { 2.7f } : new[] { 1.15f, 2.7f })
					{
						On(m, s * (inner + 0.26f), y, s * outer, y, 0.18f, Proud - 0.02f, BarEnds);
					}
				}
			}
			if (braced && !m.Far)
			{
				On(m, -inner * 0.5f, rail + 0.05f, -inner * 0.95f, head, 0.15f, Proud - 0.035f, Upright(height));
				On(m, inner * 0.5f, rail + 0.05f, inner * 0.95f, head, 0.15f, Proud - 0.035f, Upright(height));
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>Upright boards nailed on two rails; in an old wall some are gone or have slipped.</summary>
		private static KitPiece Boards(bool far, BuiltWalls.Height height, bool worn)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, worn ? "Wall Boards Broken" : "Wall Boards", worn ? 0.7f : 0.9f, worn ? 0.9f : -0.2f);
			float top = height.Top;
			var random = new DungeonRandom(OpenCliffs.SeedOf(m.Piece.Name));
			if (m.Far)
			{
				m.Face(Wood, Vector3.back, Vector3.up, new Vector3(-Half, 0f, Z - 0.02f), new Vector3(Half, 0f, Z - 0.02f), new Vector3(Half, top, Z - 0.02f), new Vector3(-Half, top, Z - 0.02f));
			}
			else
			{
				// What is seen where a board is gone.
				if (worn)
				{
					m.Plane(Rubble, -Half, Half, 0f, top, Z + 0.09f);
				}
				float x = -Half, last = 0f;
				while (x < Half - 0.01f)
				{
					float w = random.Range(0.27f, 0.42f), to = x + w > Half - 0.2f ? Half : x + w, d = random.Range(0.004f, 0.034f), mid = (x + to) * 0.5f;
					bool gone = worn && Mathf.Abs(mid) > 0.6f && Mathf.Abs(mid) < 1.9f && random.Chance(0.35f);
					// Snapped off: a stump stands and the rest hangs.
					float cutLow = gone ? random.Range(0.4f, 1.2f) : top, cutHigh = gone ? random.Range(2.2f, 3.4f) : top, skew = random.Range(-0.14f, 0.14f);
					m.Paint = new Vector2(random.Range(0f, 2f), random.Range(0f, 2f));
					Board(x, to, 0f, cutLow, gone ? skew : 0f, 0f, d);
					if (gone)
					{
						Board(x, to, cutHigh, top, 0f, skew, d);
					}
					void Board(float a, float b, float y0, float y1, float skewTop, float skewLow, float deep)
					{
						float z = Z - deep, back = worn ? Z + 0.09f : Z;
						m.Face(Wood, Vector3.back, Vector3.up, new Vector3(a, y0 + skewLow, z), new Vector3(b, y0 - skewLow, z), new Vector3(b, y1 - skewTop, z), new Vector3(a, y1 + skewTop, z));
						if (deep > last + 0.004f || worn)
						{
							m.Face(Wood, Vector3.left, Vector3.up, new Vector3(a, y0 + skewLow, z), new Vector3(a, y0 + skewLow, back), new Vector3(a, y1 + skewTop, back), new Vector3(a, y1 + skewTop, z));
						}
						m.Face(Wood, Vector3.right, Vector3.up, new Vector3(b, y0 - skewLow, z), new Vector3(b, y0 - skewLow, back), new Vector3(b, y1 - skewTop, back), new Vector3(b, y1 - skewTop, z));
						if (y1 < top)
						{
							m.Facet(Wood, Vector3.up, Vector3.right, new Vector3(a, y1 + skewTop, z), new Vector3(b, y1 - skewTop, z), new Vector3(b, y1 - skewTop, back), new Vector3(a, y1 + skewTop, back));
						}
						else if (!height.Crown)
						{
							// What stands over the lid, from behind.
							m.Face(Wood, Vector3.forward, Vector3.up, new Vector3(a, top - 0.021f, z + 0.002f), new Vector3(b, top - 0.021f, z + 0.002f), new Vector3(b, top, z + 0.002f), new Vector3(a, top, z + 0.002f));
							// The lid as far as this board stands out and no farther, or one sees it from below.
							m.Face(Wood, Vector3.up, Vector3.right, new Vector3(a, top - 0.02f, z), new Vector3(b, top - 0.02f, z), new Vector3(b, top - 0.02f, Z), new Vector3(a, top - 0.02f, Z));
						}
						if (y0 > 0f || !height.Foot)
						{
							m.Facet(Wood, Vector3.down, Vector3.right, new Vector3(a, y0 + skewLow, z), new Vector3(b, y0 - skewLow, z), new Vector3(b, y0 - skewLow, back), new Vector3(a, y0 + skewLow, back));
						}
					}
					last = d;
					x = to;
				}
				m.Paint = Vector2.zero;
			}
			foreach (float y in new[] { 0.62f, 3.2f })
			{
				if (m.Far && y < 1f)
				{
					// Painted: nobody sees from afar how far the lower one stands out.
					m.Plane(Wood, -Half, Half, y - 0.1f, y + 0.1f, Z - 0.024f);
					continue;
				}
				On(m, -Half, y, Half, y, 0.2f, 0.1f);
				for (int i = 0; i < 6; i++)
				{
					Rivet(m, Iron, new Vector3(-1.9f + i * 0.76f, y, Z - 0.1f), Vector3.back, 0.028f, 0.018f);
				}
			}
			if (height.Crown)
			{
				On(m, -Half, top - 0.13f, Half, top - 0.13f, 0.26f, 0.13f);
			}
			Back(m, height, m.Far ? 0.02f : 0f);
			return m.Piece;
		}

		/// <summary>Trunks laid on each other, round enough to throw a shadow into every seam.</summary>
		private static KitPiece Trunks(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Wall, height, "Wall Trunks", 0.8f);
			const float high = 0.5f;
			int n = m.Far ? 2 : 4, rows = Mathf.RoundToInt(height.Top / high);
			for (int row = 0; row < rows; row++)
			{
				float middle = (row + 0.5f) * high;
				m.Paint = new Vector2(m.Random.Range(0f, 2f), m.Random.Range(0f, 1f));
				for (int i = 0; i < n; i++)
				{
					float a = -1f + 2f * i / n, b = -1f + 2f * (i + 1f) / n;
					// Flatter than its light says, so things hang on it as on any wall.
					float Out(float t) => Z + 0.035f - 0.072f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
					Vector3 N(float t) => new Vector3(0f, t * 0.95f, -Mathf.Sqrt(Mathf.Max(0.08f, 1f - t * t))).normalized;
					var corners = new[] { new Vector3(-Half, middle + a * high * 0.5f, Out(a)), new Vector3(Half, middle + a * high * 0.5f, Out(a)), new Vector3(Half, middle + b * high * 0.5f, Out(b)), new Vector3(-Half, middle + b * high * 0.5f, Out(b)) };
					m.Round(Wood, Vector3.back, Vector3.right, corners, new[] { N(a), N(a), N(b), N(b) });
				}
			}
			m.Paint = Vector2.zero;
			// The lid ends in the seam the last trunk ends in.
			Back(m, height, -0.035f, 0.036f);
			return m.Piece;
		}

		/// <summary>An opening between two stout posts under a lintel, its round head cut from boards.</summary>
		private static KitPiece Opening(bool far, BuiltWalls.Height height, bool door)
		{
			(float half, float spring, float rise) = Way(door);
			Mason m = Begin(far, Shape, door ? DungeonRole.Door : DungeonRole.Arch, height, door ? "Door Framed" : "Arch Framed");
			Pierced(m, height, half, spring, rise);
			const float jamb = 0.3f, proud = 0.14f;
			float head = spring + rise + 0.08f, foot = height.Foot ? 0.3f : 0f, top = height.Top - (height.Crown ? 0.3f : 0f);
			Spandrel(m, Wood, half, spring, rise, head, 0.05f);
			On(m, -half - jamb - 0.14f, head + 0.16f, half + jamb + 0.14f, head + 0.16f, 0.32f, proud + 0.03f, BarEnds);
			for (int s = -1; s <= 1; s += 2)
			{
				On(m, s * (half + jamb * 0.5f), 0f, s * (half + jamb * 0.5f), head, jamb, proud, Upright(height));
				Rivet(m, Wood, new Vector3(s * (half + jamb * 0.5f), head + 0.16f, Z - proud - 0.03f), Vector3.back, 0.04f, 0.03f);
				// The brace beside it, and what stands on the lintel.
				On(m, s * (half + jamb * 0.5f), head + 0.32f, s * (half + jamb * 0.5f), top, 0.24f, Proud, Upright(height));
				if (!door)
				{
					continue;
				}
				On(m, s * (half + jamb), 1.4f, s * (Half - 0.42f), 1.4f, 0.18f, Proud - 0.02f, BarEnds);
			}
			if (height.Foot)
			{
				On(m, -Half, foot * 0.5f, -half - jamb, foot * 0.5f, foot, Proud + 0.03f, BarEnds);
				On(m, half + jamb, foot * 0.5f, Half, foot * 0.5f, foot, Proud + 0.03f, BarEnds);
			}
			if (height.Crown)
			{
				On(m, -Half, top + 0.15f, Half, top + 0.15f, 0.3f, Proud + 0.03f);
			}
			return m.Piece;
		}

		/// <summary>A framed wall whose middle opens: nothing of it differs from the others but a thin line.</summary>
		private static KitPiece Secret(bool far, BuiltWalls.Height height)
		{
			Mason m = Begin(far, Shape, DungeonRole.Secret, height, "Secret Framed");
			Pierced(m, height, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			Skeleton(m, height, DungeonMesher.DoorHalfWidth + 0.02f);
			On(m, -Stud + 0.13f, 3.3f, Stud - 0.13f, 3.3f, 0.2f, Proud - 0.02f);
			for (int s = -1; s <= 1; s += 2)
			{
				foreach (float y in new[] { 1.15f, 2.7f })
				{
					On(m, s * (Stud + 0.13f), y, s * (Half - 0.42f), y, 0.18f, Proud - 0.02f, BarEnds);
				}
			}
			return m.Piece;
		}

		// ── Posts and pillars ─────────────────────────────────────────

		private static KitPiece Post(bool far, BuiltWalls.Height height, bool bound)
		{
			Mason m = Begin(far, Shape, DungeonRole.Post, height, bound ? "Post Bound" : "Post Hewn", bound ? 0.6f : 1f);
			Quarter(m, Wood, D, 0f, height.Top, 0.06f);
			if (height.Foot && !m.Far)
			{
				Quarter(m, Trim, D + 0.06f, 0f, 0.22f, 0.03f, true);
			}
			if (height.Crown)
			{
				Quarter(m, Wood, D + 0.07f, height.Top - 0.3f, height.Top, 0.04f, true);
			}
			foreach (float y in bound && !m.Far ? new[] { 1.2f, 3.1f } : new float[0])
			{
				Quarter(m, Iron, D + 0.014f, y, y + 0.12f, 0.06f, true);
				Rivet(m, Iron, new Vector3(-0.22f, y + 0.06f, -D - 0.014f), Vector3.back);
				Rivet(m, Iron, new Vector3(-D - 0.014f, y + 0.06f, -0.22f), Vector3.left);
			}
			if (!height.Crown)
			{
				Lid(m, 0.06f);
			}
			if (!height.Foot)
			{
				Sole(m, Wood, 0.06f);
			}
			m.Solid(-D, 0f, 0f, height.Top, -D, 0f);
			return m.Piece;
		}

		private static KitPiece Pillar(bool far, BuiltWalls.Height height, bool round)
		{
			Mason m = Begin(far, Shape, DungeonRole.Pillar, height, round ? "Pillar Trunk" : "Pillar Hewn", round ? 0.7f : 1f);
			float r = round ? 0.34f : 0.4f, foot = height.Foot ? 0.26f : 0f;
			Shaft(m, Wood, m.Far ? 4 : 8, m.Far ? r * 1.1f : r, foot, height.Top, round || m.Far ? 0.5f : 0.5f);
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, foot, 0.5f), 0.04f, Mason.Faces.All & ~Mason.Faces.Below);
				m.Solid(-0.5f, 0.5f, 0f, foot, -0.5f, 0.5f);
			}
			if (height.Crown)
			{
				// Four braces out to what it carries, high enough to walk under.
				for (int i = 0; i < 4; i++)
				{
					Vector3 way = i == 0 ? Vector3.right : i == 1 ? Vector3.forward : i == 2 ? Vector3.left : Vector3.back;
					Rail(m, Wood, way * (r * 0.6f) + Vector3.up * (height.Top - 0.95f), way * 0.86f + Vector3.up * (height.Top - 0.12f), way + Vector3.down, 0.17f, -0.09f, 0.08f, Bar | Mason.Faces.Back);
				}
				m.Block(Wood, new Vector3(-0.92f, height.Top - 0.17f, -0.14f), new Vector3(0.92f, height.Top, 0.14f), 0.02f, Mason.Faces.All & ~Mason.Faces.Over);
				m.Block(Wood, new Vector3(-0.14f, height.Top - 0.165f, -0.92f), new Vector3(0.14f, height.Top, 0.92f), 0.02f, Mason.Faces.All & ~Mason.Faces.Over);
			}
			if (!round && !m.Far)
			{
				foreach (float y in new[] { 0.9f, 2.9f })
				{
					Shaft(m, Iron, 8, r + 0.014f, y, y + 0.1f);
				}
			}
			m.Solid(-0.36f, 0.36f, 0f, height.Top, -0.36f, 0.36f);
			return m.Piece;
		}

		/// <summary>A pillar that snapped: splinters on the stump, and the rest of it on the floor.</summary>
		private static KitPiece Stump(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.PillarBroken, "Pillar Snapped");
			const float r = 0.36f, high = 1.25f;
			m.Block(Trim, new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.26f, 0.5f), 0.04f, Mason.Faces.All & ~Mason.Faces.Below);
			Shaft(m, Wood, 8, r, 0.26f, high);
			for (int i = 0; i < 8; i++)
			{
				// Every side of it ends in a splinter of its own, leaning in to the heart.
				float a = (i + 0.5f) * Mathf.PI * 0.25f, b = (i + 1.5f) * Mathf.PI * 0.25f, up = m.Random.Range(0.1f, 0.6f), mid = (a + b) * 0.5f;
				Vector3 p = new Vector3(Mathf.Cos(a) * r, high, Mathf.Sin(a) * r), q = new Vector3(Mathf.Cos(b) * r, high, Mathf.Sin(b) * r), tip = new Vector3(Mathf.Cos(mid) * r * 0.8f, high + up, Mathf.Sin(mid) * r * 0.8f), heart = new Vector3(0f, high + 0.12f, 0f);
				m.Facet(Wood, p + q - Vector3.up * high * 2f, Vector3.up, p, q, tip);
				m.Facet(Wood, Vector3.up - (p + q - Vector3.up * high * 2f), Vector3.up, p, tip, heart);
				m.Facet(Wood, Vector3.up - (p + q - Vector3.up * high * 2f), Vector3.up, q, tip, heart);
			}
			OpenRoots.Along(m, Wood, new[] { new Vector3(-1.2f, 0.27f, 0.75f), new Vector3(0.9f, 0.27f, 1.1f) }, new[] { 0.29f, 0.29f }, 8, true);
			m.Solid(-0.5f, 0.5f, 0f, 0.26f, -0.5f, 0.5f);
			m.Solid(-0.36f, 0.36f, 0f, high + 0.2f, -0.36f, 0.36f);
			return m.Piece;
		}

		// ── Floors and ceilings ───────────────────────────────────────

		/// <summary>Boards in rows, their ends never side by side; in a broken one a board is gone.</summary>
		private static KitPiece Laid(bool far, string name, float weight, float worn, int kind)
		{
			Mason m = Begin(far, Shape, DungeonRole.Floor, name, weight, worn);
			const float edge = -BuiltFloors.Joint, deep = -0.075f;
			if (m.Far)
			{
				m.Face(Wood, Vector3.up, kind == 1 ? Vector3.forward : Vector3.right, new Vector3(-Half, -0.004f, -Half), new Vector3(Half, -0.004f, -Half), new Vector3(Half, -0.004f, Half), new Vector3(-Half, -0.004f, Half));
				m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
				return m.Piece;
			}
			if (kind == 1)
			{
				m.Stand(Vector3.zero, Vector3.forward, Vector3.up, Vector3.right);
			}
			const int rows = 11;
			for (int j = 0; j < rows; j++)
			{
				float z0 = -Half + j * 5f / rows, z1 = z0 + 5f / rows, cut = 0.014f, at = ((j * 5) % 7 - 3) * 0.55f;
				foreach ((float x0, float x1) in j % 3 == 2 ? new[] { (-Half, Half) } : new[] { (-Half, at), (at, Half) })
				{
					bool gone = kind == 2 && (j == 3 && x0 > -Half || j == 7 && x0 <= -Half) && x1 - x0 < 4.5f;
					m.Paint = new Vector2(m.Random.Range(0f, 2f), m.Random.Range(0f, 2f));
					Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
					if (gone)
					{
						// Between the joists: earth, and the sides of the boards that are left. It ends before the cell does.
						float a = Mathf.Max(x0, -Half + 0.45f), b = Mathf.Min(x1, Half - 0.45f);
						m.Face(Rubble, Vector3.up, Vector3.right, V(a, deep, z0), V(b, deep, z0), V(b, deep, z1), V(a, deep, z1));
						m.Face(Wood, Vector3.forward, Vector3.right, V(a, deep, z0), V(b, deep, z0), V(b, edge, z0), V(a, edge, z0));
						m.Face(Wood, Vector3.back, Vector3.right, V(a, deep, z1), V(b, deep, z1), V(b, edge, z1), V(a, edge, z1));
						m.Face(Wood, Vector3.right, Vector3.forward, V(a, deep, z0), V(a, deep, z1), V(a, edge, z1), V(a, edge, z0));
						m.Face(Wood, Vector3.left, Vector3.forward, V(b, deep, z0), V(b, deep, z1), V(b, edge, z1), V(b, edge, z0));
						Top(x0, a);
						Top(b, x1);
					}
					else
					{
						Top(x0, x1);
					}
					void Top(float a, float b)
					{
						if (b - a < 0.06f)
						{
							return;
						}
						float y = -m.Random.Range(0f, 0.009f), tilt = m.Random.Range(-0.005f, 0.005f);
						m.Facet(Wood, Vector3.up, Vector3.right, V(a + cut, y + tilt, z0 + cut), V(b - cut, y + tilt, z0 + cut), V(b - cut, y - tilt, z1 - cut), V(a + cut, y - tilt, z1 - cut));
						m.Facet(Wood, new Vector3(0f, 1f, -1f), Vector3.right, V(a, edge, z0), V(b, edge, z0), V(b - cut, y + tilt, z0 + cut), V(a + cut, y + tilt, z0 + cut));
						m.Facet(Wood, new Vector3(0f, 1f, 1f), Vector3.right, V(a, edge, z1), V(b, edge, z1), V(b - cut, y - tilt, z1 - cut), V(a + cut, y - tilt, z1 - cut));
						m.Facet(Wood, new Vector3(-1f, 1f, 0f), Vector3.right, V(a, edge, z0), V(a, edge, z1), V(a + cut, y - tilt, z1 - cut), V(a + cut, y + tilt, z0 + cut));
						m.Facet(Wood, new Vector3(1f, 1f, 0f), Vector3.right, V(b, edge, z0), V(b, edge, z1), V(b - cut, y - tilt, z1 - cut), V(b - cut, y + tilt, z0 + cut));
					}
				}
			}
			m.Paint = Vector2.zero;
			m.Home();
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			return m.Piece;
		}

		/// <summary>Boards over joists. They run on from cell to cell; whatever carries them comes between.</summary>
		private static KitPiece Joists(bool far, bool heavy)
		{
			Mason m = Begin(far, Shape, DungeonRole.Ceiling, heavy ? "Ceiling Heavy Joists" : "Ceiling Joists", heavy ? 0.8f : 1.2f);
			int boards = m.Far ? 1 : 10;
			float[] lifts = new float[boards + 2];
			for (int i = 0; i < boards; i++)
			{
				lifts[i + 1] = m.Far ? 0f : m.Random.Range(0.004f, 0.03f);
			}
			for (int i = 0; i < boards; i++)
			{
				float x0 = -Half + i * 5f / boards, x1 = x0 + 5f / boards, y = Under + lifts[i + 1];
				m.Paint = new Vector2(m.Random.Range(0f, 2f), 0f);
				m.Face(DungeonSurface.Ceiling, Vector3.down, Vector3.forward, new Vector3(x0, y, -Half), new Vector3(x1, y, -Half), new Vector3(x1, y, Half), new Vector3(x0, y, Half));
				if (i > 0)
				{
					float other = Under + lifts[i];
					m.Face(DungeonSurface.Ceiling, other > y ? Vector3.left : Vector3.right, Vector3.forward, new Vector3(x0, y, -Half), new Vector3(x0, y, Half), new Vector3(x0, other, Half), new Vector3(x0, other, -Half));
				}
			}
			m.Paint = Vector2.zero;
			// The boards lie a little higher than what they meet: closed all round, from under them and from the hall beside them, or
			// one looks in over a beam.
			for (int s = -2; s <= 1 && !m.Far; s++)
			{
				float side = (s & 1) == 0 ? -1f : 1f, away = s < 0 ? 1f : -1f;
				// What looks in lies a little before what looks out.
				float end = side * (side == away ? Half : Half - 0.003f);
				const float lip = 0.035f;
				m.Face(DungeonSurface.Ceiling, Vector3.forward * away, Vector3.right, new Vector3(-Half, Under, end), new Vector3(Half, Under, end), new Vector3(Half, Under + lip, end), new Vector3(-Half, Under + lip, end));
				m.Face(DungeonSurface.Ceiling, Vector3.right * away, Vector3.forward, new Vector3(end, Under, -Half), new Vector3(end, Under, Half), new Vector3(end, Under + lip, Half), new Vector3(end, Under + lip, -Half));
			}
			int count = heavy || m.Far ? 2 : 4;
			float wide = heavy || m.Far ? 0.3f : 0.17f, drop = heavy ? 0.26f : 0.2f;
			for (int i = 0; i < count; i++)
			{
				float z = -Half + (i + 0.5f) * 5f / count;
				Rail(m, Wood, new Vector3(-Half + 0.006f, Under, z), new Vector3(Half - 0.006f, Under, z), Vector3.down, wide, -0.02f, drop, BarEnds);
			}
			m.Solid(-Half, Half, Under, Under + 0.25f, -Half, Half);
			return m.Piece;
		}

		private static KitPiece Beam(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.Beam, "Beam Hewn");
			const float low = Under - 0.42f, w = 0.2f;
			Rail(m, Wood, new Vector3(-Half, Under, 0f), new Vector3(Half, Under, 0f), Vector3.down, w * 2f, -0.05f, 0.42f, BarEnds, 0.03f);
			for (int i = -1; i <= 1 && !m.Far; i += 2)
			{
				// An iron strap over a scarfed joint.
				m.Block(Iron, new Vector3(i * 0.3f - 0.05f, low - 0.012f, -w - 0.012f), new Vector3(i * 0.3f + 0.05f, Under, w + 0.012f), 0f, Mason.Faces.All & ~Mason.Faces.Over);
				Rivet(m, Iron, new Vector3(i * 0.3f, Under - 0.2f, -w - 0.012f), Vector3.back);
				Rivet(m, Iron, new Vector3(i * 0.3f, Under - 0.2f, w + 0.012f), Vector3.forward);
			}
			m.Solid(-Half, Half, low, Under, -w, w);
			return m.Piece;
		}

		private static KitPiece Bracket(bool far)
		{
			Mason m = Begin(far, Shape, DungeonRole.BeamBracket, "Beam Knee");
			Rail(m, Wood, new Vector3(0f, Under - 1.3f, 0.4f), new Vector3(0f, Under - 0.38f, 1.25f), new Vector3(0f, -1f, 1f), 0.2f, -0.12f, 0.1f, Mason.Faces.All);
			return m.Piece;
		}

		// ── Railings ──────────────────────────────────────────────────

		private static KitPiece Railing(bool far, int variant)
		{
			Mason m = Begin(far, Shape, DungeonRole.Railing, variant == 0 ? "Railing Crossed" : "Railing Boarded", variant == 0 ? 1f : 0.7f);
			const float z = -0.15f, top = DungeonMesher.RailHeight;
			void Along(float x0, float y0, float x1, float y1, float wide, float thick, Mason.Faces seen = Mason.Faces.All) => Rail(m, Wood, new Vector3(x0, y0, z), new Vector3(x1, y1, z), Vector3.back, wide, -thick, thick, seen);
			foreach (float x in new[] { -Half + 0.08f, 0f, Half - 0.08f })
			{
				Along(x, -BuiltFloors.Joint, x, top - 0.05f, 0.16f, 0.08f);
			}
			Along(-Half, top - 0.05f, Half, top - 0.05f, 0.11f, 0.11f);
			Along(-Half, 0.14f, Half, 0.14f, 0.1f, 0.04f);
			for (int s = -1; s <= 1; s += 2)
			{
				float a = s * 0.08f, b = s * (Half - 0.16f);
				if (variant == 0)
				{
					Along(a, 0.2f, b, top - 0.12f, 0.1f, 0.04f, Mason.Faces.All & ~Mason.Faces.Sides);
					Along(a, top - 0.12f, b, 0.2f, 0.1f, 0.035f, Mason.Faces.All & ~Mason.Faces.Sides);
				}
				else
				{
					Along(a, 0.42f, b, 0.42f, 0.24f, 0.025f, Mason.Faces.All & ~Mason.Faces.Sides);
					Along(a, 0.74f, b, 0.72f, 0.22f, 0.025f, Mason.Faces.All & ~Mason.Faces.Sides);
				}
			}
			m.Solid(-Half, Half, 0f, top, z - 0.11f, z + 0.11f);
			return m.Piece;
		}

		private static KitPiece StairRail(bool far, int s)
		{
			Mason m = Begin(far, Shape, s < 0 ? DungeonRole.StairRailLeft : DungeonRole.StairRailRight, s < 0 ? "Stair Rail Left" : "Stair Rail Right");
			float x = s * (Half - 0.13f), top = DungeonMesher.RailHeight + 0.05f;
			Vector3 L(float y, float z) => new Vector3(x, y + (z + Half) * Slope + Rise * 0.5f, z);
			var out_ = new Vector3(0f, 1f, -0.5f);
			Rail(m, Wood, L(top, -Half), L(top, Half), out_, 0.2f, -0.1f, 0f, Mason.Faces.All);
			Rail(m, Wood, L(0.55f, -Half), L(0.55f, Half), out_, 0.06f, -0.12f, 0.06f, Mason.Faces.All);
			foreach (float z in new[] { -Half + 0.1f, 0f, Half - 0.1f })
			{
				Rail(m, Wood, L(-0.25f, z), L(top - 0.06f, z), Vector3.back, 0.15f, -0.075f, 0.075f, Mason.Faces.All & ~Mason.Faces.Sides);
			}
			LeaningSolid(m, x, 0.11f, top);
			return m.Piece;
		}
	}
}
#endif
