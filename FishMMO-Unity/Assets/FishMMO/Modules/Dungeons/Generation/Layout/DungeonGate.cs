using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How much room an entrance takes outside the start room, in the grid's own metres, measured from the wall it is in.</summary>
	public struct DungeonGateShape
	{
		/// <summary>Half its width, how far out its threshold lies, and how far its forecourt goes on past that.</summary>
		public float Half, Threshold, Front;
		/// <summary>How high the ground outside lies over the floor inside: above 0 for an entrance at the foot of a stair.</summary>
		public float Ground;
		/// <summary>The pit it is sunk in: half its width, and how far out it begins and ends. No width, no pit.</summary>
		public float PitHalf, PitFrom, PitTo;

		/// <summary>A plain one on level ground, for a dungeon whose entrance is not known.</summary>
		public static readonly DungeonGateShape Usual = new DungeonGateShape { Half = 7f, Threshold = 7f, Front = 6f };

		public bool Sunk => PitHalf > 0f;
	}

	/// <summary>
	/// The place in the start room's outer wall where the way in comes through: whoever stands inside sees the land the
	/// entrance is in.
	/// </summary>
	/// <remarks>
	/// It is no more than an arch with nothing behind it: whatever builds, lights and checks a plan already knows arches, and
	/// nobody can walk into a cell that is not there. A plan has one only once <see cref="Open"/> was asked for it, since a
	/// dungeon made while the game runs stands in no land.
	/// </remarks>
	public readonly struct DungeonGate : IEquatable<DungeonGate>
	{
		/// <summary>How far out nothing may stand up in front of it, cells.</summary>
		private const int Ahead = 9;
		/// <summary>How far past its forecourt the ground takes to become the land's own, metres.</summary>
		public const float Apron = 6f;
		/// <summary>Half the width of the first stretch of the way in, and its height, metres: a cell's.</summary>
		public const float WayHalf = DungeonPlan.CellSize * 0.5f, WayHigh = DungeonPlan.StoreyHeight;

		/// <summary>The floor cell inside, and the side of it that is open.</summary>
		public readonly Cell Cell;
		public readonly int Side;

		public DungeonGate(Cell cell, int side)
		{
			Cell = cell;
			Side = side;
		}

		public bool Equals(DungeonGate other) => Cell == other.Cell && Side == other.Side;
		public override bool Equals(object other) => other is DungeonGate gate && Equals(gate);
		public override int GetHashCode() => Cell.GetHashCode() * 4 + Side;

		/// <summary>The middle of its sill, in the grid's own metres.</summary>
		public Vector3 Sill => DungeonPlan.World(Cell) + Sides.Out(Side) * (DungeonPlan.CellSize * 0.5f);

		/// <summary>A point as metres out from the wall and metres along it, 0 in front of the middle.</summary>
		public Vector2 Local(float x, float z)
		{
			Vector3 sill = Sill, outward = Sides.Out(Side), right = Sides.Right(Side);
			return new Vector2((x - sill.x) * outward.x + (z - sill.z) * outward.z, (x - sill.x) * right.x + (z - sill.z) * right.z);
		}

		/// <summary>The one a plan has, or null: the arch of its start room that leads into nothing.</summary>
		public static DungeonGate? Of(DungeonPlan plan)
		{
			if (plan.StartSpace < 0)
			{
				return null;
			}
			foreach (Cell c in plan.Spaces[plan.StartSpace].Floors)
			{
				for (int side = 0; side < 4; side++)
				{
					if (plan[c][side] == EdgeKind.Arch && plan[c.Step(side)].Use == CellUse.Empty)
					{
						return new DungeonGate(c, side);
					}
				}
			}
			return null;
		}

		/// <summary>
		/// Opens the best place there is for one, unless the plan has one. False when it has no room for it. A view that would
		/// look at the ground in front of it is walled up again, and the plan's notes say so.
		/// </summary>
		public static bool Open(DungeonPlan plan, DungeonGateShape shape)
		{
			if (Of(plan) != null)
			{
				return true;
			}
			DungeonGate? found = Find(plan, shape);
			if (found == null)
			{
				return false;
			}
			DungeonGate gate = found.Value;
			int closed = 0;
			for (int i = plan.Vistas.Count - 1; i >= 0; i--)
			{
				DungeonVista vista = plan.Vistas[i];
				if (!gate.StandsIn(plan, shape, vista))
				{
					continue;
				}
				foreach (Cell c in vista.Cells)
				{
					for (Cell up = c; plan[up].Space == vista.Space && plan[up][vista.Side] == EdgeKind.Vista; up = up.Up())
					{
						plan.SetEdge(up, vista.Side, EdgeKind.Wall);
					}
				}
				plan.Vistas.RemoveAt(i);
				closed++;
			}
			if (closed > 0)
			{
				plan.Notes.Add(closed == 1 ? "One view looked at the ground of the entrance itself and was left out." : $"{closed} views looked at the ground of the entrance itself and were left out.");
			}
			plan.SetEdge(gate.Cell, gate.Side, EdgeKind.Arch);
			return true;
		}

		/// <summary>
		/// The best place in a plan's start room, or null when it has none: an outer wall with nothing in front of it, over it
		/// or under it there, and with as few views as can be that look at the same ground.
		/// </summary>
		public static DungeonGate? Find(DungeonPlan plan, DungeonGateShape shape)
		{
			if (plan.StartSpace < 0)
			{
				return null;
			}
			DungeonGate? best = null;
			int most = int.MinValue;
			foreach (Cell c in plan.Spaces[plan.StartSpace].Floors)
			{
				for (int side = 0; side < 4; side++)
				{
					var gate = new DungeonGate(c, side);
					if (gate.Fits(plan, shape, out int score) && score > most)
					{
						most = score;
						best = gate;
					}
				}
			}
			return best;
		}

		/// <summary>Whether there is room for the entrance outside a wall, and how good a place it is.</summary>
		private bool Fits(DungeonPlan plan, DungeonGateShape shape, out int score)
		{
			score = 0;
			if (plan[Cell].Use != CellUse.Floor || plan[Cell][Side] != EdgeKind.Wall || plan[Cell].Rise != 0 || plan[Cell].Cut != CellCut.None)
			{
				return false;
			}
			int half = Mathf.CeilToInt((shape.Half - DungeonPlan.CellSize * 0.5f) / DungeonPlan.CellSize), deep = Mathf.CeilToInt((shape.Threshold + shape.Front + Apron) / DungeonPlan.CellSize);
			for (int out_ = 1; out_ <= deep; out_++)
			{
				for (int across = -half; across <= half; across++)
				{
					// The ground there comes up from the foot of the rock, and is open to the sky.
					if (Used(plan, out_, across, 0))
					{
						return false;
					}
				}
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				if (landmark.Cell == Cell)
				{
					return false;
				}
			}
			// The way it looks counts most; then the views it costs, and a wall with no doors beside it.
			int clear = 0;
			while (clear < Ahead && !Used(plan, deep + clear + 1, -1, Cell.Y) && !Used(plan, deep + clear + 1, 0, Cell.Y) && !Used(plan, deep + clear + 1, 1, Cell.Y))
			{
				clear++;
			}
			score = clear * 4;
			foreach (DungeonVista vista in plan.Vistas)
			{
				score -= StandsIn(plan, shape, vista) ? 12 : 0;
			}
			for (int side = 0; side < 4; side++)
			{
				EdgeKind kind = plan[Cell][side];
				score -= kind != EdgeKind.Wall && kind != EdgeKind.Open ? 1 : 0;
			}
			return true;
		}

		/// <summary>Whether anything of the dungeon is in a column outside, from a storey up.</summary>
		private bool Used(DungeonPlan plan, int ahead, int across, int from)
		{
			Cell at = Cell.Step(Side, ahead).Step((Side + 1) & 3, across);
			for (int y = from; y < plan.SizeY; y++)
			{
				if (plan[new Cell(at.X, y, at.Z)].Use != CellUse.Empty)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether the ground the entrance needs would stand in a view.</summary>
		private bool StandsIn(DungeonPlan plan, DungeonGateShape shape, DungeonVista vista)
		{
			float ground = DungeonPlan.World(Cell).y + shape.Ground;
			Vector3 sill = Sill, outward = Sides.Out(Side), along = Sides.Right(Side);
			for (float ahead = 0f; ahead <= shape.Threshold + shape.Front + Apron; ahead += 2.5f)
			{
				for (int across = -1; across <= 1; across++)
				{
					Vector3 at = sill + outward * ahead + along * (across * shape.Half);
					if (DungeonOutlook.UnderView(vista, at.x, at.z) < ground)
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
