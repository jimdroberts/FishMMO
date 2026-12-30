using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How far the rock of a great area really stands out and hangs down where something is to be put on it.</summary>
	public sealed class AreaRock
	{
		private readonly DungeonPlan plan;
		private readonly Dictionary<int, SculptField> fields = new Dictionary<int, SculptField>();

		/// <param name="looks">By the dungeon's numbers for its kits; null when everything is built from pieces.</param>
		/// <param name="known">Gives the rock in one of the kits where that is known already, for this one alone to read.</param>
		public AreaRock(DungeonPlan plan, int space, IReadOnlyList<SculptLook> looks, Func<int, SculptField> known = null)
		{
			this.plan = plan;
			if (looks == null)
			{
				return;
			}
			var on = new bool[looks.Count];
			for (int i = 0; i < on.Length; i++)
			{
				on[i] = looks[i].On;
			}
			foreach (int kit in DungeonSculpt.Kits(plan, space, on))
			{
				SculptField field = known != null ? known(kit) : DungeonSculpt.Field(plan, space, kit, looks[kit]);
				if (field != null)
				{
					fields.Add(kit, field);
				}
			}
		}

		private SculptField FieldOf(Cell c) => plan.Inside(c) && fields.TryGetValue(plan.KitAt(c), out SculptField field) ? field : null;

		/// <summary>How far in from its line on the plan a cliff stands, at so many metres to its right and over a storey's floor.</summary>
		internal float Depth(in AreaSites.Wall wall, float along, float height)
		{
			int storey = Mathf.Clamp(Mathf.FloorToInt(height / DungeonPlan.StoreyHeight), 0, wall.High - wall.Low);
			var c = new Cell(wall.X, wall.Low + storey, wall.Z);
			SculptField field = FieldOf(c);
			if (field == null)
			{
				return DungeonMesher.MountDepth(SpaceForm.Built);
			}
			float own = height - storey * DungeonPlan.StoreyHeight - plan[c].Rise * DungeonPlan.Quarter;
			return field.WallAt(c, wall.Side, Mathf.Clamp(along, -2.4f, 2.4f), Mathf.Clamp(own, 0.4f, 4.7f));
		}

		/// <summary>The roof's height over a place that is about so high.</summary>
		internal float Roof(Vector3 at)
		{
			var c = new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y - 0.5f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
			return FieldOf(c)?.RoofAt(at.x, at.z, at.y) ?? at.y;
		}

		/// <summary>The ground's height at a place on a deck.</summary>
		internal float Ground(Vector3 at)
		{
			var c = new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.5f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
			SculptField field = FieldOf(c);
			return field != null && field.Owns(c) ? field.FloorAt(c, at.x, at.z) : at.y;
		}
	}
}
