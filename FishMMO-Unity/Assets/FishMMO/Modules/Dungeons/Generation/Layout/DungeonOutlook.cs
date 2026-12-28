using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where a dungeon stands in its scene, and how high the land round it may reach: never up into a room, and well below
	/// every broken wall, so each view looks out and down over open country. Pure: read by whatever lays the land, by the
	/// mesher and by the tests.
	/// </summary>
	/// <remarks>
	/// The way between the dungeon's own metres, the grid's, and the world's: a dungeon built larger for large creatures
	/// (<see cref="DungeonScale"/>) is the same grid stood in the world at that scale. The distances named here are the
	/// grid's, so the rock and the drop under a view grow with the rooms.
	/// </remarks>
	public sealed class DungeonOutlook
	{
		/// <summary>How thick the rock is between the rooms and the open air, metres.</summary>
		public const float ShellMetres = 3.5f;
		/// <summary>How far under a view's floor the land lies right outside it, metres.</summary>
		public const float DropMetres = 9f;
		/// <summary>How far the land may rise again with distance from a view: metres up per metre out.</summary>
		public const float ViewSlope = 0.12f;
		/// <summary>Half the width of a view, as a tangent: land outside this wedge does not stand in it.</summary>
		public const float ViewSpread = 1.1f;
		/// <summary>How far under the lowest floor the rock goes, metres.</summary>
		public const float FootMetres = 2f;

		public readonly DungeonPlan Plan;
		/// <summary>World position of the grid's corner: the low corner of cell (0, 0, 0)'s floor.</summary>
		public readonly Vector3 Origin;
		/// <summary>How many metres of the world a metre of the grid is.</summary>
		public readonly float Scale;
		/// <summary>The way in seen from within, and the room it takes; null when the plan has none.</summary>
		public readonly DungeonGate? Gate;
		public readonly DungeonGateShape GateShape;

		// Both in the grid's own metres.
		private readonly float[] lowestFloor;

		/// <param name="gate">The room the entrance takes, for a plan that shows its way in; the usual one when it is not known.</param>
		public DungeonOutlook(DungeonPlan plan, Vector3 origin, float scale = 1f, DungeonGateShape? gate = null)
		{
			Plan = plan ?? throw new ArgumentNullException(nameof(plan));
			Origin = origin;
			Scale = scale > 0f ? scale : throw new ArgumentOutOfRangeException(nameof(scale));
			Gate = DungeonGate.Of(plan);
			GateShape = gate ?? DungeonGateShape.Usual;
			lowestFloor = new float[plan.SizeX * plan.SizeZ];
			for (int i = 0; i < lowestFloor.Length; i++)
			{
				lowestFloor[i] = float.PositiveInfinity;
			}
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use != CellUse.Empty)
				{
					int i = c.Z * plan.SizeX + c.X;
					lowestFloor[i] = Mathf.Min(lowestFloor[i], DungeonPlan.World(c).y);
				}
			}
		}

		/// <summary>The corner a dungeon's grid stands on when its middle is at (0, 0) and its start room's floor at <paramref name="startY"/>.</summary>
		public static Vector3 CentredOrigin(DungeonPlan plan, float startY, float scale = 1f)
		{
			float start = plan.Spaces[plan.StartSpace].Level * DungeonPlan.StoreyHeight * scale, half = DungeonPlan.CellSize * scale * 0.5f;
			return new Vector3(-plan.SizeX * half, startY - start, -plan.SizeZ * half);
		}

		/// <summary>World position of the middle of a cell's floor.</summary>
		public Vector3 World(Cell c) => World(DungeonPlan.World(c));

		/// <summary>A point given in the grid's own metres, in the world.</summary>
		public Vector3 World(Vector3 grid) => Origin + grid * Scale;

		/// <summary>A point of the world in the grid's own metres.</summary>
		public Vector3 Grid(Vector3 world) => (world - Origin) / Scale;

		/// <summary>The side of a cell and the height of a storey as they stand in the world, metres.</summary>
		public float CellMetres => DungeonPlan.CellSize * Scale;
		public float StoreyMetres => DungeonPlan.StoreyHeight * Scale;

		/// <summary>The column of cells over a point of the ground; it may be beside the grid.</summary>
		public Vector2Int ColumnAt(float worldX, float worldZ) => new Vector2Int(Mathf.FloorToInt((worldX - Origin.x) / CellMetres), Mathf.FloorToInt((worldZ - Origin.z) / CellMetres));

		/// <summary>The box round every room, world space, without the rock round it.</summary>
		public Bounds Bounds
		{
			get
			{
				Vector3 size = new Vector3(Plan.SizeX * DungeonPlan.CellSize, Plan.SizeY * DungeonPlan.StoreyHeight, Plan.SizeZ * DungeonPlan.CellSize) * Scale;
				return new Bounds(Origin + size * 0.5f, size);
			}
		}

		/// <summary>The lowest floor over a column of cells in the grid's metres, or +infinity where the dungeon is not.</summary>
		private float FloorOver(int x, int z)
		{
			return x < 0 || z < 0 || x >= Plan.SizeX || z >= Plan.SizeZ ? float.PositiveInfinity : lowestFloor[z * Plan.SizeX + x];
		}

		/// <summary>
		/// The highest the land may stand at a point, world Y: under the rock's foot beneath the dungeon and close round it, and
		/// under the line of sight in front of every view. +infinity where nothing limits it.
		/// </summary>
		public float HighestLand(float worldX, float worldZ)
		{
			float highest = float.PositiveInfinity;
			// Worked out in the grid's metres, so the land lies round a large dungeon as it does round a small one.
			float x = (worldX - Origin.x) / Scale, z = (worldZ - Origin.z) / Scale;
			int cx = Mathf.FloorToInt(x / DungeonPlan.CellSize), cz = Mathf.FloorToInt(z / DungeonPlan.CellSize);
			for (int dz = -1; dz <= 1; dz++)
			{
				for (int dx = -1; dx <= 1; dx++)
				{
					float floor = FloorOver(cx + dx, cz + dz);
					if (floor < float.PositiveInfinity)
					{
						highest = Mathf.Min(highest, floor - FootMetres);
					}
				}
			}
			if (Gate != null)
			{
				Vector2 at = Gate.Value.Local(x, z);
				float ground = Gate.Value.Sill.y + GateShape.Ground, across = Mathf.Abs(at.y), front = GateShape.Threshold + GateShape.Front + DungeonGate.Apron;
				if (at.x > ShellMetres && at.x <= front && across <= GateShape.Half)
				{
					// There is nothing in the ground there: it may come up to the threshold.
					highest = GroundAtGate(at) ?? ground;
				}
				else if (at.x > front)
				{
					highest = Mathf.Min(highest, Below(ground, at.x - front, across, GateShape.Half));
				}
			}
			foreach (DungeonVista vista in Plan.Vistas)
			{
				highest = Mathf.Min(highest, UnderView(vista, x, z));
			}
			return Origin.y + highest * Scale;
		}

		/// <summary>The highest the land may stand under a view, in the grid's own metres. +infinity behind it.</summary>
		public static float UnderView(DungeonVista vista, float x, float z)
		{
			Vector3 outward = Sides.Out(vista.Side), right = Sides.Right(vista.Side);
			Vector3 at = (DungeonPlan.World(vista.Cells[0]) + DungeonPlan.World(vista.Cells[vista.Cells.Count - 1])) * 0.5f + outward * (DungeonPlan.CellSize * 0.5f);
			float ahead = (x - at.x) * outward.x + (z - at.z) * outward.z, across = Mathf.Abs((x - at.x) * right.x + (z - at.z) * right.z);
			return ahead < -DungeonPlan.CellSize ? float.PositiveInfinity : Below(at.y - DropMetres, Mathf.Max(0f, ahead), across, vista.Cells.Count * DungeonPlan.CellSize * 0.5f);
		}

		/// <summary>How high land may stand in front of an opening: outside its wedge it may rise, but not as a wall at its edge.</summary>
		private static float Below(float from, float ahead, float across, float half)
		{
			return from + ahead * ViewSlope + Mathf.Max(0f, across - half - 4f - ahead * ViewSpread) * 0.9f;
		}

		/// <summary>
		/// How far the ground of the way in is the land's as well, 0 to 1: all of it in the forecourt, none at its edges.
		/// </summary>
		public float GateShare(Vector2 at)
		{
			if (Gate == null)
			{
				return 0f;
			}
			float back = (at.x - ShellMetres) / 1.5f, front = (GateShape.Threshold + GateShape.Front + DungeonGate.Apron - at.x) / DungeonGate.Apron, side = (GateShape.Half - Mathf.Abs(at.y)) / 2.5f;
			return Mathf.SmoothStep(0f, 1f, Mathf.Min(back, Mathf.Min(front, side)));
		}

		/// <summary>
		/// How high the ground lies in the place of the way in, over the grid's corner in its own metres, for a point as
		/// <see cref="DungeonGate.Local"/> gives it: a hand under its floor and in its pit, level round them. Null outside it.
		/// </summary>
		public float? GroundAtGate(Vector2 at)
		{
			if (Gate == null || at.x < 0f || at.x > GateShape.Threshold + GateShape.Front + DungeonGate.Apron || Mathf.Abs(at.y) > GateShape.Half)
			{
				return null;
			}
			float sill = Gate.Value.Sill.y, out_ = GateShape.Threshold - at.x;
			bool way = out_ > GateShape.PitTo + 0.01f && Mathf.Abs(at.y) < DungeonGate.WayHalf + 0.5f, pit = GateShape.Sunk && out_ >= GateShape.PitFrom && out_ <= GateShape.PitTo && Mathf.Abs(at.y) < GateShape.PitHalf;
			return way || pit ? sill - 0.25f : sill + GateShape.Ground;
		}
	}
}
