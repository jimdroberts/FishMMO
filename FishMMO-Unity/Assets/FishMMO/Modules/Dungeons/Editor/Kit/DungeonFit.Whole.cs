#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	// The check of a whole dungeon, as it stands together.
	public static partial class DungeonFit
	{
		private const int Ways = 96, Threads = 6;
		/// <summary>Farther than any hall is long.</summary>
		private const float Sight = 1500f;
		/// <summary>Nearer than this no piece of a cell's size is drawn as it is from afar.</summary>
		private const float FarFrom = 20f;
		/// <summary>Tags of what is not a piece.</summary>
		private const int Sky = -1, Way = -2;

		/// <summary>
		/// Looks round from every cell of a placed dungeon: wherever one looks there has to be the face of something, except out
		/// of a broken wall and up from an open place, and nothing solid may be missing where something is seen. Then
		/// <see cref="DungeonProof"/>: that it can be finished.
		/// </summary>
		/// <param name="most">The most gaps to name.</param>
		/// <param name="nearest">From how near these versions are ever seen: what is smaller than a dot from there is no gap.</param>
		public static List<string> Whole(DungeonBuild build, Func<ModularPiece, KitPiece> piece, int most = 20, float nearest = 0f)
		{
			List<string> problems = DungeonProof.Check(build);
			DungeonPlan plan = build.Plan;
			KitRays seen = new KitRays(), solid = new KitRays();
			var shapes = new KitPiece[build.Pieces.Count];
			for (int i = 0; i < build.Pieces.Count; i++)
			{
				ModularPiece placed = build.Pieces[i];
				if (placed.Slot == (int)DungeonRole.Furnishing)
				{
					continue;
				}
				KitPiece shape = shapes[i] = piece(placed);
				if (shape == null)
				{
					problems.Add($"There is nothing in slot {(DungeonRole)placed.Slot}, variant {placed.Variant}, of kit {placed.Kit}, and a piece at {placed.Position} asks for it.");
					continue;
				}
				Stand(seen, solid, placed, shape, i);
			}
			foreach (DungeonLeaf leaf in build.Leaves)
			{
				// Shut: what is seen past an open door has been looked at from the other side.
				Vector3 a = leaf.Hinge, b = leaf.Hinge + leaf.Across * leaf.Width + Vector3.up * leaf.Height, thick = leaf.Outward * 0.03f;
				Vector3 low = Vector3.Min(a - thick, Vector3.Min(a + thick, Vector3.Min(b - thick, b + thick))), high = Vector3.Max(a - thick, Vector3.Max(a + thick, Vector3.Max(b - thick, b + thick)));
				seen.AddBox(low, high, Way);
				solid.AddBox(low, high, Way);
			}
			Outlets(plan, seen, solid);
			foreach (DungeonBarrier barrier in build.Barriers)
			{
				solid.AddBox(barrier.Centre - barrier.Size * 0.5f, barrier.Centre + barrier.Size * 0.5f, Way);
			}

			var eyes = new List<(Cell Cell, Vector3 At)>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				foreach (Cell c in space.Floors)
				{
					if (plan[c].Use != CellUse.Floor)
					{
						continue;
					}
					Vector3 foot = plan.Stand(c);
					eyes.Add((c, foot + new Vector3(0.07f, 1.7f, -0.05f)));
					if (plan[c].Cut != CellCut.None)
					{
						continue;
					}
					// Out of the middle, where one looks along the walls.
					int k = (c.X * 7 + c.Z * 13 + c.Y * 5) & 3;
					eyes.Add((c, foot + new Vector3((k & 1) == 0 ? -1.4f : 1.4f, 0.9f, k < 2 ? -1.4f : 1.4f)));
				}
			}
			var found = new List<string>[eyes.Count];
			Parallel.For(0, eyes.Count, new ParallelOptions { MaxDegreeOfParallelism = Threads }, e => found[e] = Around(eyes[e].Cell, eyes[e].At, e, seen, solid, plan, build, shapes, nearest));
			var said = new HashSet<string>();
			int gaps = 0;
			foreach (List<string> list in found)
			{
				foreach (string gap in list ?? new List<string>())
				{
					// The same two pieces leave the same gap everywhere: named once.
					if (!said.Add(gap.Substring(gap.IndexOf('|') + 1)))
					{
						continue;
					}
					if (++gaps <= most)
					{
						problems.Add(gap.Replace("|", string.Empty));
					}
				}
			}
			if (gaps > most)
			{
				problems.Add($"And {gaps - most} more gaps.");
			}
			return problems;
		}

		public static List<string> Whole(DungeonBuild build, KitPieceSet set, bool far = false, int most = 20)
		{
			return Whole(build, p =>
			{
				IReadOnlyList<KitPiece> list = set.Kit(p.Kit).Of((DungeonRole)p.Slot);
				return p.Variant >= list.Count ? null : far ? list[p.Variant].Far : list[p.Variant];
			}, most, far ? FarFrom : 0f);
		}

		/// <summary>The same with every other room as it is seen from far away: the two versions stand side by side while one walks towards a room.</summary>
		public static List<string> WholeHalfFar(DungeonBuild build, KitPieceSet set, int most = 20)
		{
			return Whole(build, p =>
			{
				IReadOnlyList<KitPiece> list = set.Kit(p.Kit).Of((DungeonRole)p.Slot);
				return p.Variant >= list.Count ? null : (p.Group & 1) == 0 ? list[p.Variant].Far : list[p.Variant];
			}, most);
		}

		private static void Stand(KitRays seen, KitRays solid, in ModularPiece placed, KitPiece shape, int tag)
		{
			int quarters = Mathf.RoundToInt(placed.Yaw / 90f);
			Vector3 at = placed.Position, scale = placed.Scale;
			Vector3 P(Vector3 v) => at + DungeonJoin.Turn(Vector3.Scale(v, scale), quarters);
			foreach (DungeonMeshPart part in shape.Parts)
			{
				for (int i = 0; i + 2 < part.Triangles.Count; i += 3)
				{
					seen.Add(P(part.Positions[part.Triangles[i]]), P(part.Positions[part.Triangles[i + 1]]), P(part.Positions[part.Triangles[i + 2]]), tag);
				}
			}
			foreach ((Vector3 low, Vector3 high) in shape.Boxes)
			{
				Vector3 a = P(low), b = P(high);
				solid.AddBox(Vector3.Min(a, b), Vector3.Max(a, b), tag);
			}
			for (int i = 0; i + 2 < shape.Shell.Triangles.Count; i += 3)
			{
				solid.Add(P(shape.Shell.Positions[shape.Shell.Triangles[i]]), P(shape.Shell.Positions[shape.Shell.Triangles[i + 1]]), P(shape.Shell.Positions[shape.Shell.Triangles[i + 2]]), tag);
			}
		}

		/// <summary>Panes where one may look out: across broken walls, and over open places.</summary>
		private static void Outlets(DungeonPlan plan, KitRays seen, KitRays solid)
		{
			void Pane(KitRays into, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
			{
				into.Add(new[] { a, b, c, d }, new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, Sky);
			}
			foreach (DungeonVista vista in plan.Vistas)
			{
				Vector3 outward = Sides.Out(vista.Side), along = Sides.Right(vista.Side) * Half;
				bool Gone(Cell c) => plan[c].Space == vista.Space && plan[c][vista.Side] == EdgeKind.Vista;
				foreach (Cell c in vista.Cells)
				{
					for (Cell at = c; Gone(at); at = at.Up())
					{
						// A bay in front of it, as deep as what is left of the wall: whoever looks along the wall looks out as well.
						Vector3 near = DungeonPlan.World(at) + outward * Half, far = near + outward * 0.62f, over = Vector3.up * Storey;
						Pane(seen, far - along, far + along, far + along + over, far - along + over);
						if (at.Y == c.Y)
						{
							Pane(seen, near - along, near + along, far + along, far - along);
						}
						if (!Gone(at.Up()))
						{
							// Under the floor that may lie over it, and the feet of the walls on that.
							Vector3 top = over + Vector3.down * 0.27f;
							Pane(seen, near - along + top, near + along + top, far + along + top, far - along + top);
							for (int s = -1; s <= 1; s += 2)
							{
								// And up its sides from there, where the bay beside it goes on higher.
								Pane(seen, near + along * s + top, far + along * s + top, far + along * s + over, near + along * s + over);
							}
						}
						for (int s = -1; s <= 1; s += 2)
						{
							if (!Gone(at.Step(vista.Side + 1 & 3, s)))
							{
								Pane(seen, near + along * s, far + along * s, far + along * s + over, near + along * s + over);
							}
						}
					}
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				// Over every column of it once: over flights and holes one looks up as well.
				if (plan[c].Use == CellUse.Empty || plan.FormAt(c) != SpaceForm.Open || plan[c.Up()].Use != CellUse.Empty && plan[c.Up()].Space == plan[c].Space)
				{
					continue;
				}
				DungeonSpace space = plan.Spaces[plan[c].Space];
				// As wide as the rims: one looks up past them.
				Vector3 at = DungeonPlan.World(c);
				at.y = Mathf.Max(c.Y + 1, space.Level + space.Height) * Storey - 0.02f;
				Vector3 x = Vector3.right * Half, z = Vector3.forward * Half;
				Pane(seen, at - x - z, at + x - z, at + x + z, at - x + z);
				Pane(solid, at - x - z, at + x - z, at + x + z, at - x + z);
			}
		}

		/// <summary>What is wrong round one pair of eyes. The text before the bar is where from, the rest is what.</summary>
		private static List<string> Around(Cell cell, Vector3 eye, int seed, KitRays seen, KitRays solid, DungeonPlan plan, DungeonBuild build, KitPiece[] shapes, float nearest)
		{
			List<string> problems = null;
			void Say(string what) => (problems ??= new List<string>()).Add($"From {cell}|{what}");
			float turn = seed * 2.39996f;
			for (int i = 0; i < Ways; i++)
			{
				float y = 1f - 2f * (i + 0.5f) / Ways, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996323f + turn;
				var way = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
				KitRays.Hit hit = seen.Look(eye, way, Sight, true);
				if (Bad(hit) && Sure(seen, eye, way, Mathf.Max(nearest, hit.Any ? hit.Distance : 0f)))
				{
					Say(Gap(hit, eye, way, build, shapes, "one looks"));
				}
				hit = solid.Look(eye, way, Sight, true);
				if (Bad(hit) && Sure(solid, eye, way, Mathf.Max(nearest, hit.Any ? hit.Distance : 0f)))
				{
					Say(Gap(hit, eye, way, build, shapes, "a body gets"));
				}
			}
			return problems;
		}

		/// <summary>Nothing there, or something seen from behind, which is not drawn.</summary>
		private static bool Bad(KitRays.Hit hit) => !hit.Any || !hit.Front && hit.Tag >= 0;

		/// <summary>Whether a gap is one: wider than the hair's breadth that rounding leaves between two faces, and than a dot on the screen from where one looks.</summary>
		private static bool Sure(KitRays rays, Vector3 eye, Vector3 way, float distance = 0f)
		{
			Vector3 side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized, over = Vector3.Cross(side, way);
			float aside = Mathf.Max(0.004f, distance * 0.001f);
			for (int k = 0; k < 4; k++)
			{
				if (!Bad(rays.Look(eye + ((k & 1) == 0 ? side : over) * (k < 2 ? aside : -aside), way, Sight, true)))
				{
					return false;
				}
			}
			return true;
		}

		private static string Gap(KitRays.Hit hit, Vector3 eye, Vector3 way, DungeonBuild build, KitPiece[] shapes, string who)
		{
			if (!hit.Any)
			{
				// The side it leaves the dungeon by.
				return $" {who} out into nothing, {Compass(way)}, through a gap near {Leaves(eye, way, build.Plan)}.";
			}
			ModularPiece piece = build.Pieces[hit.Tag];
			Vector3 at = eye + way * hit.Distance;
			return $" {who} behind '{shapes[hit.Tag].Name}' ({(DungeonRole)piece.Slot} at {piece.Position.x:0.0}, {piece.Position.y:0.0}, {piece.Position.z:0.0}) near {at.x:0.0}, {at.y:0.0}, {at.z:0.0}: something beside it leaves a gap.";
		}

		private static string Compass(Vector3 way)
		{
			if (Mathf.Abs(way.y) > 0.7f)
			{
				return way.y > 0f ? "upwards" : "downwards";
			}
			return Mathf.Abs(way.x) > Mathf.Abs(way.z) ? way.x > 0f ? "to the east" : "to the west" : way.z > 0f ? "to the north" : "to the south";
		}

		private static string Leaves(Vector3 eye, Vector3 way, DungeonPlan plan)
		{
			Vector3 at = eye;
			for (float d = 0.2f; d < 200f; d += 0.2f)
			{
				Vector3 next = eye + way * d;
				var c = new Cell(Mathf.FloorToInt(next.x / DungeonPlan.CellSize), Mathf.FloorToInt(next.y / Storey), Mathf.FloorToInt(next.z / DungeonPlan.CellSize));
				if (!plan.Inside(c) || plan[c].Use == CellUse.Empty)
				{
					break;
				}
				at = next;
			}
			return $"{at.x:0.0}, {at.y:0.0}, {at.z:0.0}";
		}
	}
}
#endif
