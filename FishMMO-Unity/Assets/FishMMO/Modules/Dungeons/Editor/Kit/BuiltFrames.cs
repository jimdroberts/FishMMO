#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What the timber and the metal pieces are put together from: bars, boards, rivets, and the solids both share with the stone ones.</summary>
	internal static class BuiltFrames
	{
		internal const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Under = Storey - DungeonMesher.Slab, Z = -DungeonMesher.HalfWall, D = DungeonMesher.HalfPost;
		internal const Mason.Faces Bar = Mason.Faces.Front | Mason.Faces.Below | Mason.Faces.Over, BarEnds = Mason.Faces.All & ~Mason.Faces.Back;

		internal static Mason Begin(bool far, KitShape shape, DungeonRole role, string name, float weight = 1f, float worn = 0f)
		{
			var m = new Mason(role, shape + " " + name, far, shape);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			return m;
		}

		internal static Mason Begin(bool far, KitShape shape, DungeonRole role, BuiltWalls.Height height, string name, float weight = 1f, float worn = 0f)
		{
			return Begin(far, shape, role + height.Index, $"{name} {height.Name}", weight, worn);
		}

		/// <summary>
		/// A straight bar from one point to another, so wide, standing out towards <paramref name="toward"/> from
		/// <paramref name="low"/> to <paramref name="high"/>. Its grain runs along it, whichever way it lies. In its faces, front
		/// is the way it stands out, below and over its long sides, left and right its ends.
		/// </summary>
		internal static void Rail(Mason m, DungeonSurface surface, Vector3 from, Vector3 to, Vector3 toward, float wide, float low, float high, Mason.Faces seen = BarEnds, float bevel = 0.018f)
		{
			Vector3 x = (to - from).normalized, z = -(toward - x * Vector3.Dot(toward, x)).normalized, y = Vector3.Cross(z, x);
			y = y.y < -0.01f ? -y : y;
			m.Stand(from, x, y, z);
			m.Block(surface, new Vector3(0f, -wide * 0.5f, -high), new Vector3((to - from).magnitude, wide * 0.5f, -low), bevel, seen);
			m.Home();
		}

		/// <summary>The head of a bolt or a rivet: a low point on three sides, as small as it is.</summary>
		internal static void Rivet(Mason m, DungeonSurface surface, Vector3 at, Vector3 toward, float r = 0.04f, float high = 0.026f)
		{
			if (m.Far)
			{
				return;
			}
			Vector3 z = toward.normalized, x = Vector3.Cross(z, Mathf.Abs(z.y) > 0.8f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(z, x);
			Vector3 tip = at + z * high;
			for (int i = 0; i < 3; i++)
			{
				Vector3 a = at + (i == 0 ? y : i == 1 ? x * 0.87f - y * 0.5f : x * -0.87f - y * 0.5f) * r, b = at + (i == 0 ? x * 0.87f - y * 0.5f : i == 1 ? x * -0.87f - y * 0.5f : y) * r;
				m.Facet(surface, (a + b) * 0.5f - at + z * 0.05f, b - a, a, b, tip);
			}
		}

		/// <summary>Upright faces round a shaft with so many sides, the grain up it.</summary>
		internal static void Shaft(Mason m, DungeonSurface surface, int sides, float r, float y0, float y1, float twist = 0.5f)
		{
			for (int i = 0; i < sides; i++)
			{
				float a = (i + twist) * Mathf.PI * 2f / sides, b = (i + 1f + twist) * Mathf.PI * 2f / sides;
				var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
				var q = new Vector3(Mathf.Cos(b) * r, 0f, Mathf.Sin(b) * r);
				m.Facet(surface, p + q, Vector3.up, p + Vector3.up * y0, q + Vector3.up * y0, q + Vector3.up * y1, p + Vector3.up * y1);
			}
		}

		/// <summary>The two faces of a post's quarter and the cut corner between, the grain up it.</summary>
		internal static void Quarter(Mason m, DungeonSurface surface, float deep, float y0, float y1, float cut, bool lids = false, bool under = true, bool over = true)
		{
			cut = m.Far ? 0f : cut;
			m.Face(surface, Vector3.back, Vector3.up, new Vector3(-deep + cut, y0, -deep), new Vector3(0f, y0, -deep), new Vector3(0f, y1, -deep), new Vector3(-deep + cut, y1, -deep));
			m.Face(surface, Vector3.left, Vector3.up, new Vector3(-deep, y0, -deep + cut), new Vector3(-deep, y0, 0f), new Vector3(-deep, y1, 0f), new Vector3(-deep, y1, -deep + cut));
			if (cut > 0f)
			{
				m.Face(surface, new Vector3(-1f, 0f, -1f), Vector3.up, new Vector3(-deep + cut, y0, -deep), new Vector3(-deep, y0, -deep + cut), new Vector3(-deep, y1, -deep + cut), new Vector3(-deep + cut, y1, -deep));
			}
			if (lids && deep > D + 0.03f)
			{
				// A foot or a head stands out farther than the post beside it may, which may have none: its ends, as far as they do.
				m.Face(surface, Vector3.forward, Vector3.right, new Vector3(-deep, y0, 0f), new Vector3(-D, y0, 0f), new Vector3(-D, y1, 0f), new Vector3(-deep, y1, 0f));
				m.Face(surface, Vector3.right, Vector3.forward, new Vector3(0f, y0, -deep), new Vector3(0f, y0, -D), new Vector3(0f, y1, -D), new Vector3(0f, y1, -deep));
			}
			for (int end = 0; end < 2 && lids; end++)
			{
				float y = end == 0 ? y0 : y1;
				if (!(end == 0 ? under : over))
				{
					continue;
				}
				m.Face(surface, end == 0 ? Vector3.down : Vector3.up, Vector3.right, new Vector3(-deep + cut, y, -deep), new Vector3(0f, y, -deep), new Vector3(0f, y, 0f), new Vector3(-deep, y, 0f), new Vector3(-deep, y, -deep + cut));
			}
		}

		/// <summary>What closes a post of one storey on top, where the next may leave it open: as its corner is cut.</summary>
		internal static void Lid(Mason m, float cut)
		{
			const float y = Storey - 0.01f;
			cut = m.Far ? 0f : cut;
			m.Face(DungeonSurface.Trim, Vector3.up, Vector3.right, new Vector3(-D + cut, y, -D), new Vector3(0f, y, -D), new Vector3(0f, y, 0f), new Vector3(-D, y, 0f), new Vector3(-D, y, -D + cut));
		}

		/// <summary>What closes a post that begins a storey up underneath: the storey under it may be open.</summary>
		internal static void Sole(Mason m, DungeonSurface surface, float cut)
		{
			cut = m.Far ? 0f : cut;
			m.Face(surface, Vector3.down, Vector3.right, new Vector3(-D + cut, 0f, -D), new Vector3(0f, 0f, -D), new Vector3(0f, 0f, 0f), new Vector3(-D, 0f, 0f), new Vector3(-D, 0f, -D + cut));
		}

		/// <summary>
		/// The solid of a whole wall, and what shows of one from over it and from under it: the storey it goes on in may be
		/// open, or have a door there.
		/// </summary>
		/// <param name="proud">How far its face stands out over all its width.</param>
		/// <param name="lip">How far behind the wall's plane the head of its face lies.</param>
		internal static void Back(Mason m, BuiltWalls.Height height, float proud = 0f, float lip = 0f)
		{
			m.Solid(-Half, Half, 0f, height.Top, Z, 0f);
			Lids(m, height, proud, 0f, lip);
		}

		private static void Lids(Mason m, BuiltWalls.Height height, float proud = 0f, float gap = 0f, float lip = 0f)
		{
			if (!height.Crown)
			{
				const float y = Storey - 0.02f;
				m.Face(DungeonSurface.Trim, Vector3.up, Vector3.right, new Vector3(-Half, y, Z - proud), new Vector3(Half, y, Z - proud), new Vector3(Half, y, 0f), new Vector3(-Half, y, 0f));
				// The face goes on over the lid: its last strip from behind.
				m.Face(DungeonSurface.Trim, Vector3.forward, Vector3.right, new Vector3(-Half, y, Z + lip + 0.002f), new Vector3(Half, y, Z + lip + 0.002f), new Vector3(Half, Storey, Z + lip + 0.002f), new Vector3(-Half, Storey, Z + lip + 0.002f));
			}
			for (int s = -1; s <= 1 && !height.Foot; s += 2)
			{
				float a = s < 0 ? -Half : gap, b = s < 0 ? -gap : Half;
				m.Face(DungeonSurface.Trim, Vector3.down, Vector3.right, new Vector3(a, 0f, Z - proud), new Vector3(b, 0f, Z - proud), new Vector3(b, 0f, 0f), new Vector3(a, 0f, 0f));
			}
		}

		/// <summary>The sides of an upright that show: its ends too wherever the storey it goes on in may be open.</summary>
		internal static Mason.Faces Upright(BuiltWalls.Height height) => height.Foot && height.Crown ? Bar : BarEnds;

		/// <summary>The face over and beside an opening, exactly round its line, and its solid.</summary>
		internal static void Pierced(Mason m, BuiltWalls.Height height, float half, float spring, float rise)
		{
			float top = height.Top;
			m.Plane(DungeonSurface.Wall, -Half, -half, 0f, top, Z);
			m.Plane(DungeonSurface.Wall, half, Half, 0f, top, Z);
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				m.Face(DungeonSurface.Wall, Vector3.back, Vector3.right, new Vector3(p.x, p.y, Z), new Vector3(q.x, q.y, Z), new Vector3(q.x, top, Z), new Vector3(p.x, top, Z));
			}
			BuiltWalls.PiercedSolid(m, top, half, spring, rise);
			Lids(m, height, 0f, half);
		}

		/// <summary>The strips of the arch filled up to a straight head, standing out so far, and their edge along the opening's line.</summary>
		internal static void Spandrel(Mason m, DungeonSurface surface, float half, float spring, float rise, float head, float proud)
		{
			float w = Z - proud;
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				m.Face(surface, Vector3.back, Vector3.right, new Vector3(p.x, p.y, w), new Vector3(q.x, q.y, w), new Vector3(q.x, head, w), new Vector3(p.x, head, w));
				m.Facet(surface, new Vector3(-(p.x + q.x), -1f, 0f), new Vector3(q.x - p.x, q.y - p.y, 0f), new Vector3(p.x, p.y, w), new Vector3(q.x, q.y, w), new Vector3(q.x, q.y, Z), new Vector3(p.x, p.y, Z));
			}
		}

		/// <summary>Closes a beam at both its ends, by the line of its one side: past a stair or a broken wall the next one is missing.</summary>
		internal static void Ends(Mason m, DungeonSurface surface, IReadOnlyList<Vector2> line)
		{
			for (int e = -1; e <= 1; e += 2)
			{
				for (int i = 0; i + 1 < line.Count; i++)
				{
					float a = Mathf.Abs(line[i].x), b = Mathf.Abs(line[i + 1].x);
					if (line[i + 1].y - line[i].y > 0.001f)
					{
						m.Face(surface, Vector3.right * e, Vector3.up, new Vector3(e * Half, line[i].y, -a), new Vector3(e * Half, line[i].y, a), new Vector3(e * Half, line[i + 1].y, b), new Vector3(e * Half, line[i + 1].y, -b));
					}
				}
			}
		}

		/// <summary>The size of an opening: half its width, its spring and its rise.</summary>
		internal static (float Half, float Spring, float Rise) Way(bool door) => door
			? (DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise)
			: (DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);

		/// <summary>How far what stands on a floor goes down past its level, so nobody looks through under it along the floor.</summary>
		internal const float Sunk = -0.08f;

		// ── Flights ───────────────────────────────────────────────────

		internal const int Steps = DungeonMesher.StepsPerFlight;
		internal const float Length = DungeonPlan.CellSize * 2f, Run = Length / Steps, Rise = Storey / Steps, Slope = Storey / Length;

		/// <summary>How far a tread stands out over the step before, and the thickest a tread is.</summary>
		private const float Nose = 0.045f, NoseDeep = 0.055f;

		/// <summary>Treads of a thin plate or board over risers set back under them.</summary>
		internal static KitPiece Stair(Mason m, DungeonSurface tread, DungeonSurface riser, float thick)
		{
			for (int i = 0; i < Steps; i++)
			{
				float z0 = i * Run, z1 = z0 + Run + (i < Steps - 1 ? 0.01f : 0f), y = (i + 1) * Rise, nose = m.Far ? 0f : Nose, low = m.Far ? 0f : thick, sag = m.Far || i == Steps - 1 ? 0f : m.Random.Range(0f, 0.008f);
				m.Face(tread, Vector3.up, Vector3.right, new Vector3(-Half, y - sag, z0 - nose), new Vector3(Half, y - sag, z0 - nose), new Vector3(Half, y - sag, z1), new Vector3(-Half, y - sag, z1));
				m.Face(riser, Vector3.back, Vector3.right, new Vector3(-Half, y - Rise - 0.012f, z0), new Vector3(Half, y - Rise - 0.012f, z0), new Vector3(Half, y - low, z0), new Vector3(-Half, y - low, z0));
				if (!m.Far)
				{
					m.Face(tread, Vector3.back, Vector3.right, new Vector3(-Half, y - thick, z0 - nose), new Vector3(Half, y - thick, z0 - nose), new Vector3(Half, y - sag, z0 - nose), new Vector3(-Half, y - sag, z0 - nose));
					m.Face(tread, Vector3.down, Vector3.right, new Vector3(-Half, y - thick, z0 - nose), new Vector3(Half, y - thick, z0 - nose), new Vector3(Half, y - thick, z0), new Vector3(-Half, y - thick, z0));
				}
			}
			// Down behind the last tread: the floor's own edge there is cut off a little.
			m.Face(tread, Vector3.forward, Vector3.right, new Vector3(-Half, Storey - 0.06f, Length), new Vector3(Half, Storey - 0.06f, Length), new Vector3(Half, Storey, Length), new Vector3(-Half, Storey, Length));
			BuiltPosts.Ramp(m);
			return m.Piece;
		}

		/// <summary>The side of a flight: a strip under every step, and a string along the slope before their ends.</summary>
		internal static KitPiece Flank(Mason m, DungeonSurface surface, DungeonSurface stringer, float s, Action<Vector3, Vector3, Vector3> more = null)
		{
			float x = s * Half;
			for (int i = 0; i < Steps; i++)
			{
				float z0 = i * Run, y = (i + 1) * Rise;
				m.Face(surface, Vector3.right * s, Vector3.up, new Vector3(x, Sunk, z0), new Vector3(x, Sunk, z0 + Run), new Vector3(x, y, z0 + Run), new Vector3(x, y, z0));
				if (!m.Far)
				{
					// The end of the tread's nose, which stands out over the step before: one would look into it from the side.
					m.Face(surface, Vector3.right * s, Vector3.up, new Vector3(x, y - NoseDeep, z0 - Nose), new Vector3(x, y - NoseDeep, z0), new Vector3(x, y, z0), new Vector3(x, y, z0 - Nose));
				}
			}
			Vector3 a = new Vector3(x, 0.02f, 0.02f), b = new Vector3(x, Storey - 0.28f, Length - 0.5f), toward = Vector3.right * s;
			// It stands a little over the backs of the treads, so it is seen from the flight as well.
			Rail(m, stringer, a, b, toward, 0.34f, 0f, 0.07f, Mason.Faces.All);
			more?.Invoke(a, b, toward);
			return m.Piece;
		}

		/// <summary>The solid of a rail along a flight, leaning with it.</summary>
		internal static void LeaningSolid(Mason m, float x, float w, float top)
		{
			Vector3 L(float px, float y, float z) => new Vector3(px, y + (z + Half) * Slope + Rise * 0.5f, z);
			for (int e = -1; e <= 1; e += 2)
			{
				m.SolidFace(L(x + e * w, -0.3f, -Half), L(x + e * w, -0.3f, Half), L(x + e * w, top, Half), L(x + e * w, top, -Half), Vector3.right * e);
				float z = e * Half;
				m.SolidFace(L(x - w, -0.3f, z), L(x + w, -0.3f, z), L(x + w, top, z), L(x - w, top, z), Vector3.forward * e);
			}
			m.SolidFace(L(x - w, top, -Half), L(x + w, top, -Half), L(x + w, top, Half), L(x - w, top, Half), Vector3.up);
		}
	}
}
#endif
