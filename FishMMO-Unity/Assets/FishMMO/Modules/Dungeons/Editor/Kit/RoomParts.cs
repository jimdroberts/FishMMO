#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What stands and lies in a room of several heights: the fronts of raised floors, short flights and their sides, piers and
	/// waist-high walls to stand behind, pools. Cut from the walls, posts, pillars and long flights of each style, so a style
	/// made later has them without a line of its own.
	/// </summary>
	internal static class RoomParts
	{
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, D = DungeonMesher.HalfPost, Face = DungeonMesher.HalfWall, Quarter = Storey * 0.25f;

		public static IEnumerable<KitPiece> All(SpaceForm form, IReadOnlyList<KitPiece> cut, bool far)
		{
			// The front of a terrace is a wall of its own under the open sky.
			DungeonRole front = form == SpaceForm.Open ? DungeonRole.OpenBank : DungeonRole.WallLow;
			foreach (KitShape shape in Shapes(cut, front))
			{
				KitPiece wall = Of(cut, shape, front)[0];
				for (int n = 1; n <= 3; n++)
				{
					yield return form == SpaceForm.Built ? Riser(Begin(form, shape, far, DungeonRole.Riser1 + (n - 1), "Riser " + n), wall, n * Quarter) : RockRiser(Begin(form, shape, far, DungeonRole.Riser1 + (n - 1), "Riser " + n), wall, n * Quarter);
				}
				if (form == SpaceForm.Built)
				{
					yield return LowWall(Begin(form, shape, far, DungeonRole.LowWall, "Low Wall"), wall);
					yield return LowWallBroken(Begin(form, shape, far, DungeonRole.LowWall, "Low Wall Broken"), wall);
				}
			}
			foreach (KitShape shape in Shapes(cut, DungeonRole.Stair))
			{
				List<KitPiece> flights = Of(cut, shape, DungeonRole.Stair);
				for (int v = 0; v < Mathf.Min(2, flights.Count); v++)
				{
					for (int n = 1; n <= 2; n++)
					{
						Mason m = Begin(form, shape, far, DungeonRole.Step1 + (n - 1), $"Steps {n} {v + 1}");
						m.Piece.Weight = flights[v].Weight;
						m.Piece.Worn = flights[v].Worn;
						yield return Steps(m, flights[v], n, form == SpaceForm.Built);
					}
				}
			}
			for (int s = 0; s < 2; s++)
			{
				foreach (KitShape shape in Shapes(cut, DungeonRole.StairFlankLeft + s))
				{
					for (int n = 1; n <= 2; n++)
					{
						yield return StepFlank(Begin(form, shape, far, DungeonRole.StepFlankLeft1 + (n - 1) * 2 + s, $"Step Flank {(s == 0 ? "Left" : "Right")} {n}"), Of(cut, shape, DungeonRole.StairFlankLeft + s)[0], n, s == 0 ? -1f : 1f, form == SpaceForm.Built);
					}
				}
			}
			if (form == SpaceForm.Built)
			{
				foreach (KitShape shape in Shapes(cut, DungeonRole.Post))
				{
					for (int h = 0; h < 4; h++)
					{
						var height = new BuiltWalls.Height(h);
						List<KitPiece> posts = Of(cut, shape, DungeonRole.Post + h);
						for (int v = 0; v < Mathf.Min(2, posts.Count); v++)
						{
							yield return Pier(Begin(form, shape, far, DungeonRole.Pier + h, $"Pier {v + 1} {height.Name}"), posts[v], height);
						}
					}
					yield return PierShort(Begin(form, shape, far, DungeonRole.PierShort, "Pier Short"), Of(cut, shape, DungeonRole.PostLow)[0]);
					yield return LowPost(Begin(form, shape, far, DungeonRole.LowWallPost, "Low Wall Post"), Of(cut, shape, DungeonRole.PostLow)[0]);
				}
			}
			else
			{
				foreach (KitShape shape in Shapes(cut, DungeonRole.Pillar))
				{
					for (int h = 0; h < 4; h++)
					{
						var height = new BuiltWalls.Height(h);
						yield return RockPier(Begin(form, shape, far, DungeonRole.Pier + h, $"Pier {height.Name}"), Of(cut, shape, DungeonRole.Pillar + h)[0], height);
					}
					yield return RockPierShort(Begin(form, shape, far, DungeonRole.PierShort, "Pier Short"), Of(cut, shape, DungeonRole.PillarLow)[0]);
					yield return RockLowPost(Begin(form, shape, far, DungeonRole.LowWallPost, "Low Wall Post"), Of(cut, shape, DungeonRole.PillarLow)[0]);
				}
				foreach (KitPiece piece in cut)
				{
					// The lip of rock and the piled stones, thickened. Poles and earth banks are no cover.
					if (piece.Role == DungeonRole.Railing && (piece.Name.Contains("Rock Parapet") || piece.Name.Contains("Piled Stones")))
					{
						yield return RockLowWall(Begin(form, piece.Shape, far, DungeonRole.LowWall, "Low Wall"), piece);
					}
				}
			}
			yield return Pool(Begin(form, KitShape.Usual, far, DungeonRole.Pool, "Pool"));
			yield return form == SpaceForm.Built ? Rim(Begin(form, KitShape.Usual, far, DungeonRole.PoolRim, "Pool Rim")) : Shore(Begin(form, KitShape.Usual, far, DungeonRole.PoolRim, "Pool Rim"));
		}

		// ── What they are cut from ────────────────────────────────────

		/// <summary>The shapes that have a role, in the order they are cut.</summary>
		internal static List<KitShape> Shapes(IReadOnlyList<KitPiece> cut, DungeonRole role)
		{
			var shapes = new List<KitShape>();
			foreach (KitPiece piece in cut)
			{
				if (piece.Role == role && !shapes.Contains(piece.Shape))
				{
					shapes.Add(piece.Shape);
				}
			}
			return shapes;
		}

		internal static List<KitPiece> Of(IReadOnlyList<KitPiece> cut, KitShape shape, DungeonRole role)
		{
			var found = new List<KitPiece>();
			foreach (KitPiece piece in cut)
			{
				if (piece.Role == role && piece.Shape == shape)
				{
					found.Add(piece);
				}
			}
			return found;
		}

		internal static Mason Begin(SpaceForm form, KitShape shape, bool far, DungeonRole role, string name)
		{
			string of = shape != KitShape.Usual ? shape + " " : form == SpaceForm.Cave ? "Rock " : form == SpaceForm.Open ? "Open " : string.Empty;
			var m = new Mason(role, of + name, far, shape);
			m.Piece.Flat = false;
			return m;
		}

		/// <summary>What a style lays on top of a wall: the stuff its corners are made of.</summary>
		internal static DungeonSurface Cope(KitShape shape) => shape == KitShape.Wood ? DungeonSurface.Wood : shape == KitShape.Metal ? DungeonSurface.Iron : DungeonSurface.Trim;

		// ── Fronts of raised floors ───────────────────────────────────

		/// <summary>The foot of a style's wall with a kerb laid on it.</summary>
		private static KitPiece Riser(Mason m, KitPiece wall, float height)
		{
			const float kerb = 0.2f, forth = 0.02f, bite = 0.035f;
			KitCast cast = KitCast.Of(wall).Drop(p => p.z > -0.001f).Keep(Vector3.up, height - kerb + bite);
			cast.Solid.Clear();
			RoomWalls.Rooted(cast, 0f);
			// The kerb stands out as far as the studs, ribs and stones under it, and what stands out too far is laid flatter:
			// so all of them end inside it.
			float most = 0f;
			foreach (KitCast.Side side in cast.Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					most = Mathf.Max(most, -Face - side[k].At.z);
				}
			}
			float wide = Mathf.Clamp(most + forth + 0.006f, 0.07f, 0.12f), flat = Mathf.Min(1f, (wide - forth - 0.004f) / Mathf.Max(most, 0.001f));
			cast.Move(p => new Vector3(p.x, p.y - height, p.z > -Face ? p.z + Face - forth : (p.z + Face) * flat - forth));
			Ends(cast, 0f);
			// It stands out over the edge of the floor it rises from, and there may be nothing under that.
			cast.Close(Vector3.down, -cast.Foot(), Vector3.right, Vector3.back, 0f);
			cast.Turn(2).Put(m);
			m.Turned(Vector3.zero, 180f);
			// Near by the floor's stones have sides of their own down to their joints; from afar it is one sheet.
			float edge = m.Far ? -0.003f : -BuiltFloors.Joint;
			m.Moulding(Cope(m.Piece.Shape), -Half, Half, m.Far
				? new[] { new Vector2(-forth, -kerb), new Vector2(-wide, -kerb), new Vector2(-wide, edge), new Vector2(0f, edge) }
				: new[] { new Vector2(-forth, -kerb - 0.01f), new Vector2(-wide, -kerb + bite), new Vector2(-wide, edge - 0.03f), new Vector2(-wide + 0.025f, edge), new Vector2(0f, edge) }, true, true);
			m.Home();
			m.Solid(-Half, Half, -height, 0f, -0.25f, wide - 0.04f);
			return m.Piece;
		}

		/// <summary>The same in rock or earth: as much of a wall as is wanted, brought back to the floor's edge.</summary>
		private static KitPiece RockRiser(Mason m, KitPiece wall, float height)
		{
			// Hidden by the floor over it, and never level with it: one would shine through the other.
			const float top = -0.01f;
			KitCast cast = KitCast.Of(wall).Drop(p => p.z > -0.02f).Keep(Vector3.up, height + top);
			cast.Solid.Clear();
			// The middle of its face comes to lie a little before the floor's edge; what lies deeper is filled up.
			float sum = 0f;
			int count = 0;
			foreach (KitCast.Side side in cast.Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					if (side[k].At.y > 0.3f)
					{
						sum -= side[k].At.z;
						count++;
					}
				}
			}
			float line = sum / Mathf.Max(1, count) - 0.13f;
			cast.Move(p => new Vector3(p.x, p.y - height, -Mathf.Clamp(-p.z - line, 0.02f, 0.4f)));
			cast.Close(Vector3.up, top, Vector3.right, Vector3.back, 0f);
			Ends(cast, 0f);
			cast.Close(Vector3.down, -cast.Foot(), Vector3.right, Vector3.back, 0f);
			cast.Turn(2).Put(m);
			m.Solid(-Half, Half, -height, 0f, -0.25f, 0.08f);
			return m.Piece;
		}

		/// <summary>Closes both ends of what runs along a cell's side, back to a depth.</summary>
		private static void Ends(KitCast cast, float back)
		{
			cast.Close(Vector3.right, Half, Vector3.up, Vector3.back, back);
			cast.Close(Vector3.left, Half, Vector3.up, Vector3.back, back);
		}

		// ── Short flights ─────────────────────────────────────────────

		private const int Count = DungeonMesher.StepsPerFlight;
		private const float Length = DungeonPlan.CellSize, Run = Length * 2f / Count;

		/// <summary>The first steps of a style's long flight, those of the lower one twice as deep.</summary>
		private static KitPiece Steps(Mason m, KitPiece flight, int quarters, bool built)
		{
			float top = quarters * Quarter, longer = quarters == 1 ? 2f : 1f, end = Length / longer;
			// The flight's own steps do not end at this height: a sill does, over the last of their faces and all of what the saw left.
			const float deep = 0.012f;
			float sill = built ? 0.3f : 0.42f;
			KitCast cast = KitCast.Of(flight).Keep(Vector3.forward, end).Keep(Vector3.up, top - deep - 0.002f);
			cast.Solid.Clear();
			cast.Move(p => new Vector3(p.x, p.y, p.z * longer), true).Put(m);
			const DungeonSurface tread = DungeonSurface.Steps, wall = DungeonSurface.Wall;
			m.Face(tread, Vector3.up, Vector3.right, new Vector3(-Half, top - deep, Length - sill), new Vector3(Half, top - deep, Length - sill), new Vector3(Half, top - deep, Length), new Vector3(-Half, top - deep, Length));
			m.Face(tread, Vector3.back, Vector3.right, new Vector3(-Half, top - 0.12f, Length - sill), new Vector3(Half, top - 0.12f, Length - sill), new Vector3(Half, top - deep, Length - sill), new Vector3(-Half, top - deep, Length - sill));
			if (!built)
			{
				// A hewn step begins where it likes: ground before it.
				m.Face(tread, Vector3.up, Vector3.right, new Vector3(-Half, -deep, 0f), new Vector3(Half, -deep, 0f), new Vector3(Half, -deep, sill), new Vector3(-Half, -deep, sill));
			}
			// Its back and its underside, for a flight that begins on a raised floor or ends before a drop.
			m.Face(wall, Vector3.forward, Vector3.right, new Vector3(-Half, BuiltFrames.Sunk, Length), new Vector3(Half, BuiltFrames.Sunk, Length), new Vector3(Half, top - deep, Length), new Vector3(-Half, top - deep, Length));
			m.Face(wall, Vector3.down, Vector3.right, new Vector3(-Half, BuiltFrames.Sunk, 0f), new Vector3(Half, BuiltFrames.Sunk, 0f), new Vector3(Half, BuiltFrames.Sunk, Length), new Vector3(-Half, BuiltFrames.Sunk, Length));
			// Walked as a slope through the middle of its steps, which begins no farther before it than a long flight's does.
			float low = -Run * 0.5f, high = Length - Run * longer * 0.5f;
			Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
			m.SolidFace(P(-Half, 0f, low), P(Half, 0f, low), P(Half, top, high), P(-Half, top, high), new Vector3(0f, 2f, -1f));
			m.SolidFace(P(-Half, top, high), P(Half, top, high), P(Half, top, Length), P(-Half, top, Length), Vector3.up);
			m.SolidFace(P(-Half, 0f, Length), P(Half, 0f, Length), P(Half, top, Length), P(-Half, top, Length), Vector3.forward);
			m.SolidFace(P(-Half, 0f, low), P(Half, 0f, low), P(Half, 0f, Length), P(-Half, 0f, Length), Vector3.down);
			for (int s = -1; s <= 1; s += 2)
			{
				m.SolidFace(P(s * Half, 0f, low), P(s * Half, 0f, Length), P(s * Half, top, Length), P(s * Half, top, high), Vector3.right * s);
			}
			return m.Piece;
		}

		private static KitPiece StepFlank(Mason m, KitPiece flank, int quarters, float side, bool built)
		{
			float longer = quarters == 1 ? 2f : 1f, end = Length / longer;
			KitCast cast = KitCast.Of(flank).Keep(Vector3.forward, end);
			cast.Solid.Clear();
			// What closes the sides of the steps goes no higher than they do; the string before it may.
			var under = new KitCast();
			under.Seen = cast.Seen.FindAll(f => built && f.Facing.x * side > 0f && f.All(p => Mathf.Abs(p.x * side - Half) < 0.002f));
			cast.Seen.RemoveAll(f => built && f.Facing.x * side > 0f && f.All(p => Mathf.Abs(p.x * side - Half) < 0.002f));
			cast.Add(under.Keep(Vector3.up, quarters * Quarter - 0.012f));
			// A string or a kerb is sawn through at the upper end: closed there, in rock with the rim it has over the steps.
			cast.Close(Vector3.forward, end, Vector3.up, Vector3.right * side, built ? Half : Half - 0.12f, !built);
			cast.Move(p => new Vector3(p.x, p.y, p.z * longer), true);
			if (!built)
			{
				// The foot of rough rock bulges out, and would hang open over the front of the floor the flight begins on.
				const float foot = Half + 0.015f;
				cast.Move(p => p.y < 0.001f && p.x * side > foot ? new Vector3(foot * side, p.y, p.z) : p);
			}
			cast.Put(m);
			return m.Piece;
		}

		// ── Piers ─────────────────────────────────────────────────────

		/// <summary>How much thicker a pier is than a post, to every side. What stands out most of any stays 1.5 m clear of the next cell's middle.</summary>
		private const float Stout = 0.37f, Thick = D + Stout;

		/// <summary>Four quarters of a style's post, drawn apart, with its own foot and head.</summary>
		private static KitPiece Pier(Mason m, KitPiece post, BuiltWalls.Height height)
		{
			KitCast quarter = KitCast.Of(post);
			Four(m, quarter, height.Top, !height.Crown, Rounded(quarter));
			return m.Piece;
		}

		private static KitPiece PierShort(Mason m, KitPiece post)
		{
			const float top = Quarter, neck = top - 0.2f;
			KitCast quarter = KitCast.Of(post);
			bool round = Rounded(quarter);
			// Into the stone on it: some posts stand out a little farther than others, and would show their sawn end.
			quarter.Keep(Vector3.up, neck + 0.045f);
			// A stone laid on it, a hand wider.
			var cope = new Mason(m.Piece.Role, "Cope", m.Far);
			DungeonSurface surface = Cope(m.Piece.Shape);
			const float cut = 0.04f, wide = D + 0.09f;
			int kind = round && !m.Far ? 1 : 0;
			BuiltPosts.Quarter(cope, surface, kind, m.Far ? 0f : cut, m.Far
				? new[] { new Vector2(D, neck), new Vector2(wide, neck + 0.01f), new Vector2(wide, top) }
				: new[] { new Vector2(D, neck), new Vector2(wide, neck + 0.05f), new Vector2(wide, top - 0.04f), new Vector2(wide - 0.04f, top) });
			BuiltPosts.Cap(cope, top, m.Far ? wide : wide - 0.04f, Vector3.up, m.Far ? 0f : cut, kind);
			quarter.Add(KitCast.Of(cope.Piece));
			Four(m, quarter, top, true, round);
			return m.Piece;
		}

		private static void Four(Mason m, KitCast quarter, float top, bool lid, bool round)
		{
			quarter.Solid.Clear();
			quarter.Drop(p => Mathf.Abs(p.x) < 0.001f).Drop(p => Mathf.Abs(p.z) < 0.001f);
			RoomWalls.Rooted(quarter, 0f);
			float Apart(float v) => v - Stout * Mathf.Clamp01(-v / 0.15f);
			quarter.Move(p => new Vector3(Apart(p.x), p.y, Apart(p.z)), true);
			for (int i = 0; i < 4; i++)
			{
				quarter.Copy().Turn(i).Put(m);
			}
			if (!round)
			{
				m.Solid(-Thick, Thick, 0f, top, -Thick, Thick);
				return;
			}
			// Rounded at its corners as it is seen, so one slides round it.
			var line = new List<Vector3>();
			for (int i = 0; i < 4; i++)
			{
				for (int k = 0; k <= 2; k++)
				{
					float a = k * Mathf.PI * 0.25f;
					line.Add(DungeonJoin.Turn(new Vector3(-Stout - Mathf.Sin(a) * D, 0f, -Stout - Mathf.Cos(a) * D), i));
				}
			}
			Column(m, line, top, lid);
		}

		/// <summary>Whether a post's shaft is round: nothing of it stands where a square one has its corner.</summary>
		private static bool Rounded(KitCast post)
		{
			// Sawn off above its foot and under its head, so its faces have corners there.
			foreach (KitCast.Side side in post.Copy().Keep(Vector3.up, 3f).Keep(Vector3.down, -1.5f).Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					Vector3 p = side[k].At;
					if (p.x < -0.36f && p.z < -0.2f || p.z < -0.36f && p.x < -0.2f)
					{
						return false;
					}
				}
			}
			return true;
		}

		/// <summary>The solid of a column by its outline.</summary>
		private static void Column(Mason m, List<Vector3> line, float top, bool lid)
		{
			for (int i = 0; i < line.Count; i++)
			{
				Vector3 a = line[i], b = line[(i + 1) % line.Count], up = Vector3.up * top;
				if ((a - b).sqrMagnitude < 1e-6f)
				{
					continue;
				}
				m.SolidFace(a, b, b + up, a + up, a + b);
				m.SolidFace(a, b, Vector3.zero, Vector3.zero, Vector3.down);
				if (lid)
				{
					m.SolidFace(a + up, b + up, up, up, Vector3.up);
				}
			}
		}

		private static List<Vector3> Ring(float r)
		{
			var line = new List<Vector3>();
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI * 0.25f;
				line.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
			}
			return line;
		}

		/// <summary>How much farther from its axis a pier of rock stands than a pillar, and the farthest any of it may.</summary>
		private const float Broad = 0.32f, Broadest = 1.05f;

		private static KitCast.Corner Broaden(KitCast.Corner c)
		{
			float r = Mathf.Sqrt(c.At.x * c.At.x + c.At.z * c.At.z);
			if (r > 0.001f)
			{
				float wide = Mathf.Min(r + Broad * Mathf.Clamp01(r / 0.15f), Mathf.Max(Broadest, r)) / r;
				c.At = new Vector3(c.At.x * wide, c.At.y, c.At.z * wide);
			}
			// Twice as often round what is nearly twice as thick; whole times, so it still meets itself.
			c.Uv.x *= 2f;
			return c;
		}

		/// <summary>How thick one is where the next stands on it.</summary>
		private const float Joined = CavePosts.Neck + Broad;

		/// <summary>
		/// Whether one gets a shape of its own from afar: a pillar is only a few faces then, which cut deep into it, and made
		/// thicker it would still be too thin. Blades of crystal stand as they are.
		/// </summary>
		private static bool Coarse(Mason m) => m.Far && m.Piece.Shape != KitShape.Crystal;

		private static KitPiece RockPier(Mason m, KitPiece pillar, BuiltWalls.Height height)
		{
			KitCast cast = KitCast.Of(pillar).Change(Broaden);
			if (Coarse(m))
			{
				bool foot = height.Foot, crown = height.Crown;
				var rings = new List<Vector2> { new Vector2(foot ? 0.92f : Joined, foot ? CaveRock.Sunk : 0f), new Vector2(foot ? 0.8f : 0.76f, 1.1f), new Vector2(0.76f, 3.2f), new Vector2(crown ? 0.98f : Joined, height.Top) };
				cast.Seen.Clear();
				m.Turn(DungeonSurface.Wall, Vector3.zero, rings, 7, smooth: true);
			}
			cast.Put(m);
			return m.Piece;
		}

		/// <summary>What is left of one: worn round on top, chest high.</summary>
		private static KitPiece RockPierShort(Mason m, KitPiece pillar)
		{
			const float shoulder = 0.75f, sawn = 2f, top = Quarter;
			Column(m, Ring(0.8f), top - 0.1f, true);
			if (m.Far)
			{
				m.Turn(DungeonSurface.Wall, Vector3.zero, new[] { new Vector2(0.9f, CaveRock.Sunk), new Vector2(0.8f, shoulder), new Vector2(0.6f, top - 0.1f), new Vector2(0.02f, top) }, 7, smooth: true);
				return m.Piece;
			}
			KitCast cast = KitCast.Of(pillar).Keep(Vector3.up, sawn);
			cast.Solid.Clear();
			cast.Change(Broaden).Change(c =>
			{
				float t = (c.At.y - shoulder) / (sawn - shoulder);
				if (t <= 0f)
				{
					return c;
				}
				float a = t * Mathf.PI * 0.5f, cos = t >= 0.9999f ? 0f : Mathf.Cos(a), sin = Mathf.Sin(a);
				c.At = new Vector3(c.At.x * cos, shoulder + (top - shoulder) * sin, c.At.z * cos);
				Vector3 normal = c.Normal * cos + Vector3.up * sin;
				c.Normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;
				Vector3 along = c.Along - c.Normal * Vector3.Dot(c.Normal, c.Along);
				c.Along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right;
				return c;
			}).Put(m);
			return m.Piece;
		}

		// ── Waist-high walls ──────────────────────────────────────────

		private const float Waist = 1.1f, Thin = 0.2f;

		/// <summary>How far from the middle of a cell's side the two strips stand that part a low wall into bays, so that the bays of a row are all as wide.</summary>
		private const float Bay = Half * 0.5f, Strip = 0.17f;

		/// <summary>
		/// One side of a waist-high wall in a style's stuff, from its middle out to -Z: the lower part of the style's wall on a
		/// foot of its own, parted into bays, under a moulded stone. <paramref name="bare"/> is the wall alone, up to the stone.
		/// </summary>
		private static KitCast LowSide(Mason m, KitPiece wall, out KitCast bare)
		{
			const float bed = Waist - 0.17f;
			bare = KitCast.Of(wall).Drop(p => p.z > -0.001f).Keep(Vector3.up, bed);
			bare.Solid.Clear();
			RoomWalls.Rooted(bare, 0f);
			bare.Move(p => new Vector3(p.x, p.y, p.z + Face - Thin));
			// The stone on top covers whatever the saw cut: studs, ribs, the slope of a foot.
			float cut = Thin, deep = Thin;
			foreach (KitCast.Side s in bare.Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					deep = Mathf.Max(deep, -s[k].At.z);
					cut = Mathf.Abs(s[k].At.y - bed) < 0.001f ? Mathf.Max(cut, -s[k].At.z) : cut;
				}
			}
			float foot = deep + 0.014f, strip = foot + 0.02f, wide = Mathf.Max(cut + 0.045f, strip + 0.02f);
			// A style whose wall is all ribs and studs as it is has bays enough.
			bool parted = wide < 0.4f;
			wide = parted ? wide : cut + 0.045f;
			float lip = m.Far ? 0f : Mathf.Clamp(0.46f - wide, 0f, 0.035f), bevel = m.Far ? 0f : 0.03f;
			DungeonSurface stone = Cope(m.Piece.Shape);
			var top = new Mason(m.Piece.Role, "Cope", m.Far);
			if (m.Far)
			{
				top.Moulding(stone, -Half, Half, new[] { new Vector2(0f, bed), new Vector2(-wide, bed), new Vector2(-wide, Waist), new Vector2(0f, Waist) });
			}
			else
			{
				top.Moulding(stone, -Half, Half, new[]
				{
					new Vector2(0f, bed), new Vector2(-wide, bed), new Vector2(-wide, bed + 0.035f), new Vector2(-wide - lip, bed + 0.06f),
					new Vector2(-wide - lip, Waist - 0.035f - bevel), new Vector2(-wide - lip + bevel, Waist - 0.035f), new Vector2(-Thin * 0.6f, Waist), new Vector2(0f, Waist),
				});
			}
			if (parted)
			{
				top.Moulding(stone, -Half, Half, m.Far
					? new[] { new Vector2(-foot, BuiltFrames.Sunk), new Vector2(-foot, 0.15f), new Vector2(-Thin + 0.005f, 0.15f) }
					: new[] { new Vector2(-foot, BuiltFrames.Sunk), new Vector2(-foot, 0.13f), new Vector2(-Thin + 0.005f, 0.16f) });
				for (int s = -1; s <= 1; s += 2)
				{
					top.Paint = new Vector2(0.37f * s, 0.21f);
					top.Block(stone, new Vector3(s * Bay - Strip, BuiltFrames.Sunk, -strip), new Vector3(s * Bay + Strip, bed, 0f), 0.022f, Mason.Faces.Sides | Mason.Faces.Front);
				}
			}
			return bare.Copy().Add(KitCast.Of(top.Piece));
		}

		/// <summary>The lower part of a style's wall seen from both sides, about the middle of the line between two cells.</summary>
		private static KitPiece LowWall(Mason m, KitPiece wall)
		{
			KitCast side = LowSide(m, wall, out _);
			Ends(side, 0f);
			side.Copy().Turn(2).Put(m);
			side.Put(m);
			m.Solid(-Half, Half, 0f, Waist, -Thin, Thin);
			return m.Piece;
		}

		/// <summary>How high the wall still stands where it has fallen.</summary>
		private const float Fallen = 0.62f;

		/// <summary>The same with a part of it fallen: its core lies bare there, and the ends of its courses stand out in steps.</summary>
		private static KitPiece LowWallBroken(Mason m, KitPiece wall)
		{
			m.Piece.Weight = 0.5f;
			m.Piece.Worn = 0.9f;
			const float left = -0.95f, right = 0.6f, bed = Fallen - 0.06f, core = Thin - 0.025f;
			KitCast whole = LowSide(m, wall, out KitCast bare);
			// The gap is not in the middle: the half that is turned round is cut the other way about, so that both are open at one place.
			KitCast Side(float low, float high)
			{
				KitCast from = whole.Copy().Keep(Vector3.right, low).Close(Vector3.right, low, Vector3.up, Vector3.back, 0f);
				KitCast to = whole.Copy().Keep(Vector3.left, -high).Close(Vector3.left, -high, Vector3.up, Vector3.back, 0f);
				KitCast between = bare.Copy().Keep(Vector3.right, high).Keep(Vector3.left, -low).Keep(Vector3.up, bed);
				KitCast side = from.Add(to).Add(between);
				Ends(side, 0f);
				return side;
			}
			Side(-right, -left).Turn(2).Put(m);
			Side(left, right).Put(m);
			// What it is filled with, up to where it fell, and the courses that still stand out of the ends.
			m.Block(DungeonSurface.Rubble, new Vector3(left - 0.1f, bed - 0.2f, -core), new Vector3(right + 0.1f, bed + 0.03f, core), 0.02f, Mason.Faces.Front | Mason.Faces.Back | Mason.Faces.Over);
			DungeonSurface stone = m.Piece.Shape == KitShape.Wood || m.Piece.Shape == KitShape.Metal ? Cope(m.Piece.Shape) : DungeonSurface.Rubble;
			for (int s = -1; s <= 1; s += 2)
			{
				float end = s < 0 ? left : right, reach = 0.52f, y = bed + 0.01f;
				for (int i = 0; i < 3 && y < Waist - 0.12f; i++)
				{
					float high = Mathf.Min(y + m.Random.Range(0.13f, 0.18f), Waist - 0.05f), far = reach * m.Random.Range(0.8f, 1f), over = m.Far ? 0f : m.Random.Range(-0.02f, 0.02f);
					float a = end + s * 0.12f, b = end - s * far;
					m.Paint = new Vector2(m.Random.Range(0f, 1f), m.Random.Range(0f, 1f));
					m.Block(stone, new Vector3(Mathf.Min(a, b), y, -core + over), new Vector3(Mathf.Max(a, b), high, core + over), 0.03f, Mason.Faces.All & ~Mason.Faces.Below);
					y = high;
					reach *= 0.55f;
				}
			}
			m.Paint = Vector2.zero;
			// What fell of it, close by its foot.
			for (int i = 0; i < 7; i++)
			{
				float size = m.Random.Range(0.1f, 0.17f);
				m.Lump(DungeonSurface.Rubble, new Vector3(m.Random.Range(left - 0.3f, right + 0.3f), 0.02f, (i % 2 == 0 ? 1f : -1f) * m.Random.Range(0.3f, 0.36f)), size);
			}
			m.Solid(-Half, left, 0f, Waist, -Thin, Thin);
			m.Solid(left, right, 0f, Fallen, -Thin, Thin);
			m.Solid(right, Half, 0f, Waist, -Thin, Thin);
			return m.Piece;
		}

		/// <summary>Half of how wide the post is that ends a low wall and turns its corners.</summary>
		private const float Newel = 0.3f;

		/// <summary>A post of the style's own, slimmer, a hand higher than the walls it ends, with a stone laid on it.</summary>
		private static KitPiece LowPost(Mason m, KitPiece post)
		{
			const float top = Waist + 0.14f, neck = Waist - 0.045f, wide = D * 1.22f, cut = 0.04f;
			KitCast quarter = KitCast.Of(post);
			bool round = Rounded(quarter);
			quarter.Keep(Vector3.up, neck + 0.045f);
			quarter.Solid.Clear();
			quarter.Drop(p => Mathf.Abs(p.x) < 0.001f).Drop(p => Mathf.Abs(p.z) < 0.001f);
			RoomWalls.Rooted(quarter, 0f);
			var cope = new Mason(m.Piece.Role, "Cope", m.Far);
			DungeonSurface surface = Cope(m.Piece.Shape);
			int kind = round && !m.Far ? 1 : 0;
			BuiltPosts.Quarter(cope, surface, kind, m.Far ? 0f : cut, m.Far
				? new[] { new Vector2(D, neck), new Vector2(wide, neck + 0.01f), new Vector2(wide, top) }
				: new[] { new Vector2(D, neck), new Vector2(wide, neck + 0.05f), new Vector2(wide, top - 0.06f), new Vector2(wide - 0.05f, top) });
			BuiltPosts.Cap(cope, top, m.Far ? wide : wide - 0.05f, Vector3.up, m.Far ? 0f : cut, kind);
			quarter.Add(KitCast.Of(cope.Piece));
			const float slim = Newel / D;
			quarter.Move(p => new Vector3(p.x * slim, p.y, p.z * slim), true);
			for (int i = 0; i < 4; i++)
			{
				quarter.Copy().Turn(i).Put(m);
			}
			m.Solid(-Newel, Newel, 0f, top, -Newel, Newel);
			return m.Piece;
		}

		/// <summary>The same where nobody hewed one: a stump of rock the wall runs up to.</summary>
		private static KitPiece RockLowPost(Mason m, KitPiece pillar)
		{
			var stump = new Mason(m.Piece.Role, m.Piece.Name + " Stump", m.Far, m.Piece.Shape);
			KitCast cast = KitCast.Of(RockPierShort(stump, pillar));
			cast.Move(p => new Vector3(p.x * 0.48f, p.y, p.z * 0.48f), true).Put(m);
			return m.Piece;
		}

		private static KitPiece RockLowWall(Mason m, KitPiece rail)
		{
			float low = 0f, high = -1f;
			KitCast cast = KitCast.Of(rail);
			cast.Solid.Clear();
			foreach (KitCast.Side s in cast.Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					low = Mathf.Min(low, s[k].At.z);
					high = Mathf.Max(high, s[k].At.z);
				}
			}
			float middle = (low + high) * 0.5f, thick = Mathf.Max(1f, 0.52f / (high - low));
			cast.Move(p => new Vector3(p.x, p.y, (p.z - middle) * thick)).Painted().Put(m);
			if (rail.Name.Contains("Piled"))
			{
				// Smaller stuff between the stones, or one looks through their joints.
				m.Block(DungeonSurface.Rubble, new Vector3(-Half, -0.1f, -0.13f), new Vector3(Half, 0.84f, 0.13f), 0f, Mason.Faces.All & ~Mason.Faces.Below);
			}
			m.Solid(-Half, Half, 0f, Waist, -Thin, Thin);
			return m.Piece;
		}

		// ── Pools ─────────────────────────────────────────────────────

		/// <summary>How far a pool's floor lies under the others, its water, and how far its rim reaches in: under the walls and posts that stand on it.</summary>
		internal const float Deep = 0.2f, Level = -0.07f, Rimmed = 0.62f;

		private static KitPiece Pool(Mason m)
		{
			m.Face(DungeonSurface.Water, Vector3.up, Vector3.right, new Vector3(-Half, Level, -Half), new Vector3(Half, Level, -Half), new Vector3(Half, Level, Half), new Vector3(-Half, Level, Half));
			m.Solid(-Half, Half, -Deep - 0.25f, -Deep, -Half, Half);
			return m.Piece;
		}

		/// <summary>
		/// A kerb round the water. It falls towards it by a finger's breadth all the way, so two of them that meet in a corner
		/// cross on its bisector instead of lying in one place.
		/// </summary>
		private static KitPiece Rim(Mason m)
		{
			var line = m.Far
				? new[] { new Vector2(-Rimmed, -0.28f), new Vector2(-Rimmed, -0.018f), new Vector2(0f, -0.003f), new Vector2(0f, -0.06f) }
				: new[] { new Vector2(-Rimmed, -0.28f), new Vector2(-Rimmed, -0.05f), new Vector2(-Rimmed + 0.03f, -0.018f), new Vector2(0f, -0.003f), new Vector2(0f, -0.06f) };
			m.Moulding(DungeonSurface.Trim, -Half, Half, line);
			for (int s = -1; s <= 1; s += 2)
			{
				var end = new Vector3[line.Length + 1];
				for (int i = 0; i < line.Length; i++)
				{
					end[i] = new Vector3(s * Half, line[i].y, line[i].x);
				}
				end[line.Length] = new Vector3(s * Half, -0.28f, 0f);
				m.Face(DungeonSurface.Trim, Vector3.right * s, Vector3.forward, end);
			}
			// Seen from the storey under it, where the pool's own ground lies open to one side.
			Under(m, DungeonSurface.Trim, -0.28f);
			m.Face(DungeonSurface.Trim, Vector3.down, Vector3.right, new Vector3(-Half, -0.28f, -Rimmed), new Vector3(Half, -0.28f, -Rimmed), new Vector3(Half, -0.28f, 0f), new Vector3(-Half, -0.28f, 0f));
			Wade(m);
			return m.Piece;
		}

		/// <summary>The same where nobody laid a kerb: the ground runs down under the water.</summary>
		private static KitPiece Shore(Mason m)
		{
			int nu = m.Far ? 4 : 8;
			const int nv = 4;
			float[] at = { 0f, 0.34f, Rimmed, 0.86f, 1.1f }, lies = { -0.003f, -0.01f, -0.025f, -0.13f, -0.3f };
			Vector3 P(int i, int j)
			{
				float x = -Half + i * DungeonPlan.CellSize / nu, loose = i == 0 || i == nu ? 0f : 1f;
				float off = loose * (RockProfile.Noise(x * 1.3f + 4f, j * 0.4f, 87) - 0.5f);
				return new Vector3(x, lies[j] + (j == 1 ? 0.014f * off : 0f), -at[j] - (j < 2 ? 0f : 0.3f * off));
			}
			m.Sheet(DungeonSurface.Floor, nu, nv, P, (i, j) => new Vector2(P(i, j).x, P(i, j).z), Vector3.up, (i, j) => j == 0 ? Vector3.up : Vector3.zero);
			m.Face(DungeonSurface.Floor, Vector3.forward, Vector3.right, new Vector3(-Half, -0.06f, 0f), new Vector3(Half, -0.06f, 0f), new Vector3(Half, lies[0], 0f), new Vector3(-Half, lies[0], 0f));
			for (int s = -1; s <= 1; s += 2)
			{
				var end = new Vector3[nv + 2];
				for (int j = 0; j <= nv; j++)
				{
					end[j] = P(s < 0 ? 0 : nu, j);
				}
				end[nv + 1] = new Vector3(s * Half, lies[nv], 0f);
				// Not one convex face: a fan from the corner under its outer edge.
				for (int j = 0; j < nv; j++)
				{
					m.Facet(DungeonSurface.Floor, Vector3.right * s, Vector3.forward, end[nv + 1], end[j], end[j + 1]);
				}
			}
			Under(m, DungeonSurface.Floor, lies[nv]);
			for (int i = 0; i < nu; i++)
			{
				Vector3 a = P(i, nv), b = P(i + 1, nv);
				m.Facet(DungeonSurface.Floor, Vector3.down, Vector3.right, a, b, new Vector3(b.x, b.y, 0f), new Vector3(a.x, a.y, 0f));
			}
			Wade(m);
			return m.Piece;
		}

		/// <summary>The back of a rim, under the edge of the floor it joins.</summary>
		private static void Under(Mason m, DungeonSurface surface, float low)
		{
			m.Face(surface, Vector3.forward, Vector3.right, new Vector3(-Half, low, 0f), new Vector3(Half, low, 0f), new Vector3(Half, -0.06f, 0f), new Vector3(-Half, -0.06f, 0f));
		}

		/// <summary>Level where one stands on the rim, then a slope down into the water: no step to climb out over.</summary>
		private static void Wade(Mason m)
		{
			const float foot = Rimmed + 0.45f;
			Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);
			m.SolidFace(P(-Half, 0f, 0f), P(Half, 0f, 0f), P(Half, 0f, Rimmed), P(-Half, 0f, Rimmed), Vector3.up);
			m.SolidFace(P(-Half, 0f, Rimmed), P(Half, 0f, Rimmed), P(Half, -Deep, foot), P(-Half, -Deep, foot), new Vector3(0f, 1f, -0.4f));
			for (int s = -1; s <= 1; s += 2)
			{
				m.SolidFace(P(s * Half, 0f, 0f), P(s * Half, 0f, Rimmed), P(s * Half, -Deep, foot), P(s * Half, -Deep, 0f), Vector3.right * s);
			}
			m.SolidFace(P(-Half, 0f, 0f), P(Half, 0f, 0f), P(Half, -Deep, 0f), P(-Half, -Deep, 0f), Vector3.forward);
		}
	}
}
#endif
