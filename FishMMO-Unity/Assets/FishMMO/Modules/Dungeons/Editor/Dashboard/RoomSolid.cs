#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// One room by itself as a plan, so that it can be put together from a kit's pieces and looked at as a whole dungeon is. It
	/// has no doors and nothing round it.
	/// </summary>
	public static class RoomSolid
	{
		/// <summary>The plan of a room as it is drawn, with a cell of nothing round it.</summary>
		public static DungeonPlan Plan(RoomPreset preset, SpaceForm form, string kit)
		{
			RoomLayout layout = preset.Lay(0, 0, 0);
			// Under the open sky it needs air over it for its cliffs.
			int height = layout.Levels + (form == SpaceForm.Open ? 1 : 0);
			var settings = new DungeonSettings { Presets = 1f, Ruin = 0.2f };
			settings.Mix.Kits.Add(new DungeonMixKit(kit, 1f, MixPlace.Anywhere, form));
			var plan = new DungeonPlan(layout.SizeX + 2, height + 1, layout.SizeZ + 2) { Seed = 7, Settings = settings.Clamped(), StartSpace = 0, BossSpace = 0 };
			var room = new DungeonSpace
			{
				Id = 0, IsRoom = true, Role = preset.Roles.Count > 0 ? preset.Roles[0] : RoomRole.Normal, Shape = RoomShape.Preset, MainIndex = 0, Level = 0, Height = height,
				MinX = 1, MinZ = 1, SizeX = layout.SizeX, SizeZ = layout.SizeZ, Preset = preset.Id, Label = preset.Id, Form = form,
			};
			plan.Spaces.Add(room);
			Cell In(Cell c) => new Cell(c.X + 1, c.Y, c.Z + 1);

			var open = new List<Cell>();
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						RoomCell from = layout.At(x, y, z);
						if (from.Use == CellUse.Empty)
						{
							continue;
						}
						Cell c = In(new Cell(x, y, z));
						ref CellState to = ref plan.At(c);
						// What a hole would lead to is not here, so it is shown whole.
						to.Use = from.Use == CellUse.Hole ? CellUse.Floor : from.Use;
						to.Space = 0;
						to.Rise = from.Rise;
						to.Climb = from.Climb;
						to.StepSide = from.StepSide;
						to.Cut = from.Cut;
						to.Wet = from.Wet;
						to.Rubble = from.Rubble;
						to.Made = from.Made;
						if (to.Use == CellUse.Floor)
						{
							room.Floors.Add(c);
						}
						if (from.Open)
						{
							open.Add(c);
						}
					}
				}
			}
			if (form == SpaceForm.Open)
			{
				Sky(plan);
			}
			foreach (RoomStair stair in layout.Stairs)
			{
				var flight = new DungeonStair { Id = plan.Stairs.Count, Space = 0, Foot = In(stair.Foot), Side = stair.Side };
				plan.Stairs.Add(flight);
				for (int i = 0; i < 2; i++)
				{
					plan.At(flight.Run(i)).Use = CellUse.Stair;
					plan.At(flight.Run(i)).Stair = flight.Id;
					plan.At(flight.Run(i).Up()).Use = CellUse.StairAir;
					plan.At(flight.Run(i).Up()).Stair = flight.Id;
					plan.At(flight.Run(i).Up()).Space = 0;
				}
			}
			foreach (DungeonArc arc in layout.Arcs)
			{
				DungeonArc own = arc;
				own.Inner = In(arc.Inner);
				plan.Arcs.Add(own);
			}
			foreach (DungeonLandmark landmark in layout.Landmarks)
			{
				plan.Landmarks.Add(new DungeonLandmark { Space = 0, Cell = In(landmark.Cell), Side = landmark.Side, Piece = landmark.Piece, Scale = landmark.Scale });
			}
			foreach (RoomMark mark in layout.Marks)
			{
				plan.RoomMarks.Add(new DungeonRoomMark { Space = 0, Cell = In(mark.Cell), Kind = mark.Kind });
			}
			foreach (DungeonPier pier in layout.Piers)
			{
				Cell corner = In(pier.Corner);
				bool stands = true;
				for (int i = 0; i < 4 && stands; i++)
				{
					CellState beside = plan[new Cell(corner.X - (i & 1), corner.Y, corner.Z - (i >> 1))];
					stands = beside.Space == 0 && beside.Use != CellUse.Stair && beside.Use != CellUse.StairAir;
				}
				if (stands)
				{
					plan.Piers.Add(new DungeonPier { Corner = corner, Space = 0, Low = pier.Low });
				}
			}
			foreach (RoomLow low in layout.Lows)
			{
				plan.SetEdge(In(low.Cell), low.Side, EdgeKind.Low);
			}
			foreach (DungeonHole hole in layout.Holes)
			{
				if (hole.Landing.Y >= 0)
				{
					plan.At(In(hole.Top)).Use = CellUse.Hole;
					room.Floors.Remove(In(hole.Top));
					plan.Holes.Add(new DungeonHole { Top = In(hole.Top), Landing = In(hole.Landing) });
				}
			}
			foreach (Cell c in open)
			{
				for (int side = 0; side < 4; side++)
				{
					Cell n = c.Step(side);
					if (plan[c][side] == EdgeKind.Undecided && plan[n].Use == CellUse.Air && !plan.Over(c, side, out _) && plan.Under(n, out Cell landing) && plan[landing].Use != CellUse.Step)
					{
						plan.SetEdge(c, side, EdgeKind.Ledge);
					}
				}
			}
			plan.Resolve();
			return plan;
		}

		/// <summary>Fills whatever lies over a room under the open sky with air, up to the top.</summary>
		private static void Sky(DungeonPlan plan)
		{
			foreach (Cell c in new List<Cell>(plan.AllCells()))
			{
				CellState under = plan[c.Up(-1)];
				if (c.Y > 0 && c.Y < plan.SizeY - 1 && plan[c].Use == CellUse.Empty && under.Space == 0)
				{
					ref CellState air = ref plan.At(c);
					air.Use = CellUse.Air;
					air.Space = 0;
					air.Cut = under.Cut;
				}
			}
		}

	}
}
#endif
