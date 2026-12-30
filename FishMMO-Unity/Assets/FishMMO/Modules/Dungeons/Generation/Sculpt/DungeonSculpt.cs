using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Sculpts caves and open country out of a plan: one skin over a whole space, hollowed out of the rock round its cells, in
	/// place of a floor, walls and a roof for every cell. The plan stays the only truth: the same plan and look give the same
	/// skin everywhere, so nothing of it is ever sent.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The skin meets what is built exactly where a cave's pieces would: on the line of an arch or a door, on the shared lines
	/// of rock where a corridor changes its kit, on the round of a broken floor.
	/// </para>
	/// <para>Pure numbers: any thread may do it, several at once.</para>
	/// </remarks>
	public static class DungeonSculpt
	{
		/// <summary>Whether a cell of a space is sculpted, given whether its kit has a look for it.</summary>
		public static bool Covers(DungeonPlan plan, Cell c, bool sculpted)
		{
			return sculpted && plan[c].Use != CellUse.Empty && plan.FormAt(c) != SpaceForm.Built;
		}

		/// <summary>Whether a space's own cells are sculpted. A corridor may change its form: ask for its cells one by one.</summary>
		public static bool Covers(DungeonPlan plan, int space, bool sculpted)
		{
			return sculpted && space >= 0 && plan.Spaces[space].Form != SpaceForm.Built;
		}

		/// <summary>
		/// Whether the skin stands in for a piece: ground, roofs, walls with and without a way through, posts, risers, steps, low walls,
		/// slanting and round walls. Reveals, throats between kits, doors, signs, flights with their flanks and rails, railings, piers, broken
		/// outer walls, traps, growths and furniture stay pieces.
		/// </summary>
		public static bool Covers(DungeonRole role)
		{
			switch (role)
			{
				case DungeonRole.Floor:
				case DungeonRole.BrokenFloor:
				case DungeonRole.Ceiling:
				case DungeonRole.BrokenCeiling:
				case DungeonRole.SlabEdge:
				case DungeonRole.WallHem:
				case DungeonRole.Beam:
				case DungeonRole.BeamBracket:
				case DungeonRole.OpenWall:
				case DungeonRole.OpenArch:
				case DungeonRole.OpenDoor:
				case DungeonRole.OpenPost:
				case DungeonRole.OpenBank:
				case DungeonRole.OpenBankPost:
				case DungeonRole.OpenBankArch:
				case DungeonRole.OpenBankDoor:
				case DungeonRole.Pool:
				case DungeonRole.PoolRim:
				case DungeonRole.LowWall:
				case DungeonRole.LowWallPost:
					return true;
				default:
					return role >= DungeonRole.Wall && role <= DungeonRole.SecretHigh
						|| role >= DungeonRole.Post && role <= DungeonRole.PostHigh
						|| role >= DungeonRole.CutWall && role <= DungeonRole.StepFlankRight2;
			}
		}

		/// <summary>The kits a space's sculpted cells are of: one skin for each. Most spaces have one.</summary>
		public static List<int> Kits(DungeonPlan plan, int space, IReadOnlyList<bool> sculpted)
		{
			var kits = new List<int>();
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Space != space)
				{
					continue;
				}
				int kit = plan.KitAt(c);
				if (kit < sculpted.Count && Covers(plan, c, sculpted[kit]) && !kits.Contains(kit))
				{
					kits.Add(kit);
				}
			}
			kits.Sort();
			return kits;
		}

		/// <summary>The skin of a space in its own kit.</summary>
		public static SculptSkin Make(DungeonPlan plan, int space, in SculptLook look) => Make(plan, space, plan.Spaces[space].Kit, look);

		/// <summary>The skin of the cells of a space that are of one kit; null when there are none.</summary>
		/// <param name="seen">Off for a server: only what is walked on.</param>
		public static SculptSkin Make(DungeonPlan plan, int space, int kit, in SculptLook look, bool seen = true) => Make(plan, space, kit, look, seen ? SkinParts.All : SkinParts.Solid);

		/// <summary>Some parts of it.</summary>
		public static SculptSkin Make(DungeonPlan plan, int space, int kit, in SculptLook look, SkinParts parts)
		{
			SculptField field = Field(plan, space, kit, look);
			return field != null ? SculptNet.Skin(field, field.Low, field.High, parts) : null;
		}

		/// <summary>The skin of one block of a space, joining without a gap onto those of the blocks round it.</summary>
		public static SculptSkin Make(SculptField field, in DungeonSectors.Sector sector, SkinParts parts) => SculptNet.Skin(field, sector.From, sector.To, parts);

		/// <summary>
		/// The same in steps of a few milliseconds, for a browser, which has no other thread: <paramref name="done"/> is handed the
		/// skin by the last of them.
		/// </summary>
		public static IEnumerator<int> Steps(SculptField field, in DungeonSectors.Sector sector, SkinParts parts, Action<SculptSkin> done) => SculptNet.Steps(field, sector.From, sector.To, parts, done);

		/// <summary>
		/// A number for the ground of everything that is sculpted, for a server and its clients to compare: from whole numbers only,
		/// so two processors that round differently still agree. 0 when nothing is.
		/// </summary>
		public static ulong Hash(DungeonPlan plan, IReadOnlyList<SculptLook> looks)
		{
			ulong hash = 0;
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Space < 0)
				{
					continue;
				}
				int kit = plan.KitAt(c);
				if (kit < looks.Count && Covers(plan, c, looks[kit].On))
				{
					SculptLook look = looks[kit];
					int x = (c.X * 2 + 1) * SculptField.Units / 2 * (int)DungeonPlan.CellSize, z = (c.Z * 2 + 1) * SculptField.Units / 2 * (int)DungeonPlan.CellSize;
					hash = DungeonRandom.Mix(hash, (ulong)(uint)SculptField.Unrest(x, z, SculptField.SeedOf(plan, plan[c].Space, kit)));
					hash = DungeonRandom.Mix(hash, (ulong)look.Style << 32 | (uint)Mathf.RoundToInt(look.Ground * 1000f));
				}
			}
			return hash;
		}

		/// <summary>Adds what stops a body to a dungeon joined out of plain pieces, for the checks that walk it.</summary>
		/// <param name="looks">By the dungeon's numbers for its kits.</param>
		public static void AddSolid(DungeonMesh mesh, IReadOnlyList<SculptLook> looks)
		{
			var on = new List<bool>();
			foreach (SculptLook look in looks)
			{
				on.Add(look.On);
			}
			var sectors = new DungeonSectors(mesh.Plan);
			foreach (DungeonSpace space in mesh.Plan.Spaces)
			{
				foreach (int kit in Kits(mesh.Plan, space.Id, on))
				{
					SculptField field = Field(mesh.Plan, space.Id, kit, looks[kit]);
					DungeonCollision into = mesh.Solid(space.Id);
					(int from, int count) = sectors.Of(space.Id);
					for (int i = from; i < from + count; i++)
					{
						SculptSkin skin = Make(field, sectors[i], SkinParts.Solid);
						int first = into.Positions.Count;
						into.Positions.AddRange(skin.SolidPositions);
						foreach (int corner in skin.SolidTriangles)
						{
							into.Triangles.Add(first + corner);
						}
					}
				}
			}
		}

		/// <summary>The shape of a skin as numbers, for whoever has to stand something on it or hang something on its walls; null when there are no such cells.</summary>
		public static SculptField Field(DungeonPlan plan, int space, int kit, in SculptLook look)
		{
			var field = new SculptField(plan, space, kit, look);
			return field.Empty ? null : field;
		}
	}
}
