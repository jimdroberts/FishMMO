#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The walls that make a room something else than a box: across a cell's corner, and round one of two or three cells. Each
	/// is bent from the straight walls and posts of its own style, so courses, plinth and crown run on into the walls beside it.
	/// </summary>
	/// <remarks>
	/// Both ends lie on a cell's edge, looked at square on, with exactly the outline every straight wall and post has there.
	/// These walls cross the middle of cells, where a ceiling may rise over the walls' heads and a floor dip under their feet:
	/// so their crowns and plinths go on a little, up and down, behind what is seen.
	/// </remarks>
	internal static class RoomWalls
	{
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, D = DungeonMesher.HalfPost, Face = DungeonMesher.HalfWall;
		/// <summary>Over the highest ceiling of any kit, and still under the lowest floor laid over it; and under the lowest floor.</summary>
		private const float Over = 4.885f;
		internal const float Under = -0.1f;

		/// <summary>From the pieces of a form, all shapes together, those of the walls that slant or are round.</summary>
		public static IEnumerable<KitPiece> All(SpaceForm form, IReadOnlyList<KitPiece> cut, bool far)
		{
			foreach (KitShape shape in RoomParts.Shapes(cut, DungeonRole.Wall))
			{
				for (int h = 0; h < 4; h++)
				{
					var height = new BuiltWalls.Height(h);
					List<KitPiece> walls = Even(RoomParts.Of(cut, shape, DungeonRole.Wall + h)), posts = form == SpaceForm.Built ? RoomParts.Of(cut, shape, DungeonRole.Post + h) : null;
					KitPiece a = walls[0], b = walls[Mathf.Min(1, walls.Count - 1)], c = walls[Mathf.Min(2, walls.Count - 1)], post = posts?[0];
					// A cell has many corners to cut; a round wall is several walls long and has its changes in itself.
					for (int v = 0; v < 2; v++)
					{
						yield return Bent(Begin(form, shape, far, DungeonRole.CutWall, height, $"Cut Wall {v + 1}"), height, new[] { v == 0 ? a : b }, post, form == SpaceForm.Built ? Slant : RockSlant, true);
					}
					yield return Bent(Begin(form, shape, far, DungeonRole.RoundWall2, height, "Round Wall"), height, new[] { a, b, a }, post, Round(2, far), false);
					yield return Bent(Begin(form, shape, far, DungeonRole.RoundWall3, height, "Round Wall Wide"), height, new[] { a, b, c, b, a }, post, Round(3, far), false);
				}
			}
		}

		private static Mason Begin(SpaceForm form, KitShape shape, bool far, DungeonRole role, BuiltWalls.Height height, string name)
		{
			return RoomParts.Begin(form, shape, far, role + height.Index, $"{name} {height.Name}");
		}

		/// <summary>The walls that keep near their line come first: a hollow or a buttress would be bent out of shape.</summary>
		internal static List<KitPiece> Even(List<KitPiece> walls)
		{
			var even = walls.FindAll(w => w.Flat && w.Worn < 0.5f);
			return even.Count > 0 ? even : walls;
		}

		// ── Their lines ───────────────────────────────────────────────

		/// <summary>From the middle of a cell to its cut corner's wall lies half a diagonal of it to either side.</summary>
		private const float Diagonal = Half * 1.41421356f;
		/// <summary>How far the post at either end of a slanting wall reaches along it.</summary>
		private const float Post = 0.85f;
		private const float Reach = Diagonal - Post + D;

		private static Vector3 On(float along)
		{
			const float r = 0.70710678f;
			return new Vector3(along * r, 0f, -along * r);
		}

		/// <summary>
		/// Across the corner of a cell. At its ends it still faces as the walls beside it do, and turns within its posts: so it
		/// meets the post and the wall of the next cell on the very outline they have.
		/// </summary>
		private static readonly KitLine Slant = new KitLine()
			.To(-Reach, new Vector3(-Half, 0f, Half), 0f).To(D - Reach, On(Post - Diagonal), 45f)
			.To(Reach - D, On(Diagonal - Post), 45f).To(Reach, new Vector3(Half, 0f, -Half), 90f);

		/// <summary>The same in rock, which has no posts there and turns more gently.</summary>
		private static readonly KitLine RockSlant = new KitLine()
			.To(-Half, new Vector3(-Half, 0f, Half), 0f).To(-1.875f, On(-0.75f * Diagonal), 30f).To(-1.25f, On(-0.5f * Diagonal), 45f)
			.To(1.25f, On(0.5f * Diagonal), 45f).To(1.875f, On(0.75f * Diagonal), 60f).To(Half, new Vector3(Half, 0f, -Half), 90f);

		/// <summary>
		/// A quarter of a circle so many cells in radius, about its middle. Walls of a cell's length lie along it, pressed
		/// together a little so that a whole number of them fills it.
		/// </summary>
		private static KitLine Round(int cells, bool far)
		{
			int walls = cells * 2 - 1, each = far ? 2 : cells == 2 ? 4 : 3, n = walls * each;
			var line = new KitLine();
			for (int i = 0; i <= n; i++)
			{
				float yaw = i * 90f / n, a = yaw * Mathf.Deg2Rad, r = cells * DungeonPlan.CellSize;
				line.To((i / (float)n - 0.5f) * walls * DungeonPlan.CellSize, i == 0 ? new Vector3(0f, 0f, r) : i == n ? new Vector3(r, 0f, 0f) : new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), yaw);
			}
			return line;
		}

		// ── Putting them together ─────────────────────────────────────

		/// <param name="row">The walls along it, each a cell long, about its middle.</param>
		/// <param name="post">A quarter of a post for its ends and for every joint between two walls; none in rock, which runs on.</param>
		private static KitPiece Bent(Mason m, BuiltWalls.Height height, KitPiece[] row, KitPiece post, KitLine line, bool facets)
		{
			var all = new KitCast();
			float from = line.X(0), to = line.X(line.Count - 1), proud = post != null ? Face + 0.01f : 0f;
			// A slanting wall is a little longer than a cell's: the ends of two more of the same show beside its posts.
			int more = row.Length == 1 && to > Half + 0.01f ? 1 : 0;
			for (int i = -more; i < row.Length + more; i++)
			{
				float middle = (i - (row.Length - 1) * 0.5f) * DungeonPlan.CellSize;
				KitCast wall = KitCast.Of(row[Mathf.Clamp(i, 0, row.Length - 1)]).Drop(p => p.z > -0.001f);
				// Where one ends the next goes on: nothing solid is wanted between.
				wall.Solid.RemoveAll(s => s.All(p => p.x < 0.001f - Half) || s.All(p => p.x > Half - 0.001f));
				Tall(wall, height, proud);
				wall.Move(p => new Vector3(p.x + middle, p.y, p.z));
				if (more > 0)
				{
					wall.Keep(Vector3.right, to).Keep(Vector3.left, -from);
				}
				all.Add(wall);
			}
			if (post != null)
			{
				KitCast quarter = KitCast.Of(post).Drop(p => p.z > 0.01f - Face), other = KitCast.Of(post).Turn(3).Drop(p => p.z > 0.01f - Face);
				Tall(quarter, height, proud);
				Tall(other, height, proud);
				KitCast inner = quarter.Copy().Drop(p => Mathf.Abs(p.x) < 0.001f), next = other.Copy().Drop(p => Mathf.Abs(p.x) < 0.001f);
				all.Add(other.Move(p => new Vector3(p.x + from, p.y, p.z)));
				all.Add(quarter.Move(p => new Vector3(p.x + to, p.y, p.z)));
				for (int i = 1; i < row.Length; i++)
				{
					float at = from + i * DungeonPlan.CellSize;
					all.Add(inner.Copy().Move(p => new Vector3(p.x + at, p.y, p.z)));
					all.Add(next.Copy().Move(p => new Vector3(p.x + at, p.y, p.z)));
				}
			}
			all.Bend(line, facets).Put(m);
			return m.Piece;
		}

		/// <summary>Up behind a ceiling and down behind a floor.</summary>
		private static void Tall(KitCast cast, BuiltWalls.Height height, float proud)
		{
			if (height.Crown)
			{
				cast.Stretch(height.Top, Over, proud);
			}
			if (height.Foot)
			{
				Rooted(cast, proud);
				// Rock goes down farther, which is well where a wall stands on a wall; these cross the middle of a cell, and under
				// it the ceiling of another is near.
				cast.Move(p => p.y < Under ? new Vector3(p.x, Under, p.z) : p);
			}
		}

		/// <summary>Draws the feet of a cast down under the lowest a floor lies.</summary>
		internal static void Rooted(KitCast cast, float proud)
		{
			float foot = cast.Foot();
			if (foot > Under + 0.001f && foot < 0.01f)
			{
				cast.Stretch(foot, Under, proud);
				if (foot < -0.001f)
				{
					// What stands at the floor's own level beside what goes under it.
					cast.Stretch(0f, Under, proud);
				}
			}
		}
	}
}
#endif
