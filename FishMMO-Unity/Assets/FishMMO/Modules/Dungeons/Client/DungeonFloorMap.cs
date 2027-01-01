using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Client.Dungeons
{
	/// <summary>
	/// A dungeon's map, drawn from its plan while it stands: a picture a storey. What lies under an open edge or a broken floor
	/// shows through, darker the deeper it is. A hidden room and its false wall are drawn as rock until somebody has been in.
	/// </summary>
	public sealed class DungeonFloorMap : RuntimeMap
	{
		/// <summary>The most pixels a cell is drawn with, and the most a picture is wide.</summary>
		private const int CellPixels = 12, Widest = 1024;
		/// <summary>How far one sees, in cells: in a room, and in a corridor.</summary>
		private const int RoomSight = 5, CorridorSight = 3;

		internal static readonly Color32 Rock = new Color32(16, 17, 20, 255), Void = new Color32(5, 5, 8, 255), Wall = new Color32(206, 198, 178, 255);
		private static readonly Color32 Room = new Color32(112, 102, 86, 255), Corridor = new Color32(88, 81, 70, 255), Cave = new Color32(92, 90, 88, 255), Water = new Color32(52, 112, 160, 255),
			Rail = new Color32(158, 148, 128, 255), Drop = new Color32(44, 40, 36, 255), OneWay = new Color32(245, 245, 245, 255), Way = new Color32(112, 226, 160, 255);
		/// <summary>As the doors themselves are: crimson, azure, emerald, golden.</summary>
		private static readonly Color32[] Locks = { new Color32(226, 58, 48, 255), new Color32(66, 138, 255, 255), new Color32(52, 214, 92, 255), new Color32(255, 196, 52, 255) };

		private readonly DungeonPlan plan;
		private readonly Vector3 origin;
		private readonly float scale;
		private readonly int minX, minZ, pixels, start;
		private readonly Dictionary<(int, int), List<DungeonArc>> arcs = new Dictionary<(int, int), List<DungeonArc>>();
		private readonly Dictionary<(Cell, int), int> locks = new Dictionary<(Cell, int), int>();
		private readonly HashSet<int> found = new HashSet<int>();
		private readonly Bounds box;

		public DungeonFloorMap(DungeonPlan plan, string name, Vector3 origin, float scale, bool lasting)
		{
			this.plan = plan;
			this.origin = origin;
			this.scale = scale;
			Name = name;
			Lasting = lasting;
			int maxX = 0, maxZ = 0;
			minX = plan.SizeX;
			minZ = plan.SizeZ;
			foreach (Cell cell in plan.AllCells())
			{
				if (plan[cell].Use != CellUse.Empty)
				{
					minX = Math.Min(minX, cell.X);
					minZ = Math.Min(minZ, cell.Z);
					maxX = Math.Max(maxX, cell.X);
					maxZ = Math.Max(maxZ, cell.Z);
				}
			}
			// A cell of rock all round.
			minX--;
			minZ--;
			Across = Math.Max(1, maxX + 2 - minX);
			Along = Math.Max(1, maxZ + 2 - minZ);
			pixels = Mathf.Clamp(Widest / Math.Max(Across, Along), 4, CellPixels);
			float cellSize = DungeonPlan.CellSize * scale;
			Area = new Rect(origin.x + minX * cellSize, origin.z + minZ * cellSize, Across * cellSize, Along * cellSize);
			start = plan.StartSpace >= 0 ? plan.Spaces[plan.StartSpace].Level : 0;
			box.SetMinMax(new Vector3(Area.xMin, origin.y - 60f, Area.yMin), new Vector3(Area.xMax, origin.y + plan.SizeY * DungeonPlan.StoreyHeight * scale, Area.yMax));
			foreach (DungeonArc arc in plan.Arcs)
			{
				for (int x = 0; x < arc.Radius; x++)
				{
					for (int z = 0; z < arc.Radius; z++)
					{
						Cell at = arc.At(x, z);
						if (!arcs.TryGetValue((at.X, at.Z), out List<DungeonArc> there))
						{
							arcs.Add((at.X, at.Z), there = new List<DungeonArc>());
						}
						there.Add(arc);
					}
				}
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				if (door.Lock >= 0)
				{
					locks[(door.From, door.Side)] = door.Lock;
					locks[(door.To, Sides.Back(door.Side))] = door.Lock;
				}
			}
		}

		public override string Name { get; }
		public override Rect Area { get; }
		public override int Across { get; }
		public override int Along { get; }
		public override int Floors => plan.SizeY;
		public override bool Lasting { get; }
		public override Vector2Int Picture => new Vector2Int(Across * pixels, Along * pixels);

		/// <summary>Pixels to a cell.</summary>
		internal int Grain => pixels;

		public override bool Holds(Vector3 world) => box.Contains(world);

		public override int FloorAt(Vector3 world, int was)
		{
			float height = (world.y - origin.y) / scale, storey = DungeonPlan.StoreyHeight;
			if (was >= 0 && was < plan.SizeY && height > was * storey - 1.5f && height < (was + 1) * storey - 0.4f)
			{
				return was;
			}
			// A floor inside a room may lie three quarters of a storey over its own.
			return Mathf.Clamp(Mathf.FloorToInt((height + 0.9f) / storey), 0, plan.SizeY - 1);
		}

		public override float HeightOf(int floor) => origin.y + floor * DungeonPlan.StoreyHeight * scale;

		public override string FloorName(int floor)
		{
			int down = start - floor;
			return down == 0 ? "Entrance floor" : $"{Math.Abs(down)} {(Math.Abs(down) == 1 ? "floor" : "floors")} {(down > 0 ? "down" : "up")}";
		}

		private Cell CellAt(Vector3 world, int floor)
		{
			Vector3 at = (world - origin) / (scale * DungeonPlan.CellSize);
			return new Cell(Mathf.FloorToInt(at.x), floor, Mathf.FloorToInt(at.z));
		}

		public override string PlaceAt(Vector3 world)
		{
			DungeonSpace space = plan.SpaceAt(CellAt(world, FloorAt(world, -1)));
			if (space == null || !space.IsRoom || string.IsNullOrEmpty(space.Label))
			{
				return null;
			}
			if (AreaDesign.OfPreset(space.Preset) != null)
			{
				return space.Label;
			}
			// "Room 7" tells nobody anything; the number is the author's.
			return space.Role == RoomRole.Normal || space.Role == RoomRole.Passage ? null : space.Label.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
		}

		private bool Hidden(int space) => space >= 0 && plan.Spaces[space].Role == RoomRole.Secret && !found.Contains(space);

		public override bool Used(int floor, int x, int z)
		{
			CellUse use = plan[new Cell(minX + x, floor, minZ + z)].Use;
			return use != CellUse.Empty && use != CellUse.Clipped;
		}

		public override bool See(Vector3 world, int floor, List<Vector2Int> squares)
		{
			Cell stands = CellAt(world, floor);
			int space = plan[stands].Space;
			if (space < 0)
			{
				return false;
			}
			bool news = Hidden(space) && found.Add(space);
			int sight = plan.Spaces[space].IsRoom ? RoomSight : CorridorSight;
			for (int z = -sight; z <= sight; z++)
			{
				for (int x = -sight; x <= sight; x++)
				{
					Cell cell = stands.Offset(x, 0, z);
					if (x * x + z * z <= sight * sight + 1 && plan[cell].Use != CellUse.Empty && plan[cell].Space == space)
					{
						squares.Add(new Vector2Int(cell.X - minX, cell.Z - minZ));
					}
				}
			}
			return news;
		}

		public override IEnumerator Paint(int floor, Color32[] into)
		{
			for (int z = 0; z < Along; z++)
			{
				for (int x = 0; x < Across; x++)
				{
					PaintCell(into, x, z, floor);
				}
				yield return null;
			}
			if (floor == start && plan.StartSpace >= 0)
			{
				PaintWayIn(into);
			}
		}

		private void PaintCell(Color32[] into, int x, int z, int floor)
		{
			var cell = new Cell(minX + x, floor, minZ + z);
			CellState state = plan[cell];
			int left = x * pixels, low = z * pixels;
			if (state.Use == CellUse.Empty || state.Use == CellUse.Clipped || Hidden(state.Space))
			{
				Fill(into, left, low, 0, 0, pixels, pixels, Rock);
				return;
			}
			Fill(into, left, low, 0, 0, pixels, pixels, Ground(cell, state));
			Steps(into, left, low, state);
			for (int side = 0; side < 4; side++)
			{
				PaintEdge(into, left, low, cell, state, side);
			}
			if (state.Cut != CellCut.None)
			{
				Cut(into, left, low, cell, state.Cut);
			}
		}

		/// <summary>What is seen looking straight down into a cell.</summary>
		private Color32 Ground(Cell cell, in CellState state)
		{
			if (Stands(state.Use))
			{
				return Floor(state);
			}
			for (int down = 1; cell.Y - down >= 0; down++)
			{
				CellState under = plan[cell.Up(-down)];
				if (under.Use == CellUse.Empty || under.Use == CellUse.Clipped || Hidden(under.Space))
				{
					break;
				}
				if (Stands(under.Use))
				{
					return Color32.Lerp(Floor(under), Void, Mathf.Min(0.86f, 0.34f + 0.07f * down));
				}
			}
			return Void;
		}

		private static bool Stands(CellUse use) => use == CellUse.Floor || use == CellUse.Step || use == CellUse.Stair;

		private Color32 Floor(in CellState state)
		{
			DungeonSpace space = plan.Spaces[state.Space];
			Color32 colour = space.Form == SpaceForm.Cave ? Cave : space.IsRoom ? Room : Corridor;
			colour = Color32.Lerp(colour, Wall, 0.07f * (state.Rise + state.Climb * 0.5f));
			return state.Wet ? Color32.Lerp(colour, Water, 0.6f) : colour;
		}

		/// <summary>Lines across a flight, whichever way it climbs.</summary>
		private void Steps(Color32[] into, int left, int low, in CellState state)
		{
			bool flight = (state.Use == CellUse.Stair || state.Use == CellUse.StairAir) && state.Stair >= 0;
			if (!flight && state.Use != CellUse.Step)
			{
				return;
			}
			int side = flight ? plan.Stairs[state.Stair].Side : state.StepSide;
			for (int along = 1; along < pixels; along += 3)
			{
				bool level = Sides.X[side] == 0;
				Fill(into, left, low, level ? 0 : along, level ? along : 0, level ? pixels : 1, level ? 1 : pixels, state.Use == CellUse.StairAir ? Drop : Rail);
			}
		}

		private void PaintEdge(Color32[] into, int left, int low, Cell cell, in CellState state, int side)
		{
			EdgeKind kind = state[side];
			int thick = Math.Max(1, pixels / 6), thin = Math.Max(1, pixels / 12);
			switch (kind)
			{
				case EdgeKind.Wall:
				case EdgeKind.Window:
					Strip(into, left, low, side, 0, pixels, thick, Wall);
					return;
				case EdgeKind.Secret:
					int beyond = plan[cell.Step(side)].Space;
					bool known = found.Contains(state.Space) || found.Contains(beyond);
					Strip(into, left, low, side, 0, pixels, thick, Wall);
					if (known)
					{
						Strip(into, left, low, side, pixels / 4, pixels - pixels / 4, thick, Corridor);
					}
					return;
				case EdgeKind.Arch:
				case EdgeKind.Locked:
				case EdgeKind.OneWay:
					Strip(into, left, low, side, 0, pixels / 4, thick, Wall);
					Strip(into, left, low, side, pixels - pixels / 4, pixels, thick, Wall);
					if (kind == EdgeKind.Locked)
					{
						Strip(into, left, low, side, pixels / 4, pixels - pixels / 4, thick, locks.TryGetValue((cell, side), out int key) ? Locks[key % Locks.Length] : OneWay);
					}
					else if (kind == EdgeKind.OneWay)
					{
						Strip(into, left, low, side, pixels / 4, pixels - pixels / 4, thin, OneWay);
					}
					return;
				case EdgeKind.Rail:
				case EdgeKind.Low:
				case EdgeKind.Vista:
				case EdgeKind.Ledge:
					if (Stands(state.Use))
					{
						Strip(into, left, low, side, 0, pixels, thin, kind == EdgeKind.Ledge ? Drop : Rail);
					}
					return;
			}
		}

		/// <summary>A strip along one side of a cell, inside it.</summary>
		private void Strip(Color32[] into, int left, int low, int side, int from, int to, int thick, Color32 colour)
		{
			switch (side)
			{
				case 0: Fill(into, left, low, from, pixels - thick, to - from, thick, colour); break;
				case 1: Fill(into, left, low, pixels - thick, from, thick, to - from, colour); break;
				case 2: Fill(into, left, low, from, 0, to - from, thick, colour); break;
				default: Fill(into, left, low, 0, from, thick, to - from, colour); break;
			}
		}

		private void Fill(Color32[] into, int left, int low, int x, int z, int wide, int high, Color32 colour)
		{
			for (int row = low + z; row < low + z + high; row++)
			{
				Array.Fill(into, colour, row * Across * pixels + left + x, wide);
			}
		}

		/// <summary>The corner a slanting or a round wall takes off a cell.</summary>
		private void Cut(Color32[] into, int left, int low, Cell cell, CellCut cut)
		{
			DungeonArc round = default;
			if (cut == CellCut.Arc)
			{
				if (!arcs.TryGetValue((cell.X, cell.Z), out List<DungeonArc> there))
				{
					return;
				}
				int which = there.FindIndex(arc => cell.Y >= arc.Inner.Y && cell.Y < arc.Inner.Y + arc.Storeys);
				if (which < 0)
				{
					return;
				}
				round = there[which];
				cut = round.Corner;
			}
			bool east = cut == CellCut.NorthEast || cut == CellCut.SouthEast, north = cut == CellCut.NorthEast || cut == CellCut.NorthWest;
			float thick = Math.Max(1f, pixels / 6f) / pixels;
			for (int z = 0; z < pixels; z++)
			{
				for (int x = 0; x < pixels; x++)
				{
					// Towards the corner that is cut off, in cells.
					float u = (x + 0.5f) / pixels, v = (z + 0.5f) / pixels, past;
					if (round.Radius > 0)
					{
						float outX = east ? cell.X + u - round.Inner.X : round.Inner.X + 1 - cell.X - u, outZ = north ? cell.Z + v - round.Inner.Z : round.Inner.Z + 1 - cell.Z - v;
						past = Mathf.Sqrt(outX * outX + outZ * outZ) - round.Radius;
					}
					else
					{
						past = ((east ? u : 1f - u) + (north ? v : 1f - v) - 1f) * 0.7071f;
					}
					if (past > -thick)
					{
						into[(low + z) * Across * pixels + left + x] = past > 0f ? Rock : Wall;
					}
				}
			}
		}

		/// <summary>A lozenge where one comes in.</summary>
		private void PaintWayIn(Color32[] into)
		{
			DungeonSpace space = plan.Spaces[plan.StartSpace];
			int middleX = Mathf.RoundToInt((space.MinX + space.SizeX * 0.5f - minX) * pixels), middleZ = Mathf.RoundToInt((space.MinZ + space.SizeZ * 0.5f - minZ) * pixels), size = Math.Max(3, pixels / 2);
			for (int z = -size; z <= size; z++)
			{
				for (int x = -size; x <= size; x++)
				{
					int off = Math.Abs(x) + Math.Abs(z), column = middleX + x, row = middleZ + z;
					if (off <= size && column >= 0 && row >= 0 && column < Across * pixels && row < Along * pixels)
					{
						into[row * Across * pixels + column] = off == size ? Void : Way;
					}
				}
			}
		}
	}

	/// <summary>Makes a map for every dungeon that stands on this client, and takes it away with it.</summary>
	internal static class DungeonFloorMaps
	{
		private static readonly Dictionary<DungeonBuilding, DungeonFloorMap> maps = new Dictionary<DungeonBuilding, DungeonFloorMap>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Install()
		{
			maps.Clear();
			DungeonBuilding.Stood -= OnStood;
			DungeonBuilding.Stood += OnStood;
			DungeonBuilding.Fell -= OnFell;
			DungeonBuilding.Fell += OnFell;
		}

		private static void OnStood(DungeonBuilding building)
		{
			OnFell(building);
			DungeonPlan plan = building.Layout != null ? building.Layout.Plan : null;
			if (plan == null)
			{
				return;
			}
			RandomDungeonHost host = RandomDungeonHost.In(building.gameObject.scene);
			bool random = host != null && host.Building == building;
			var map = new DungeonFloorMap(plan, random ? host.Design.DisplayName : null, building.transform.position, building.transform.lossyScale.x, !random);
			maps.Add(building, map);
			RuntimeMaps.Add(map);
		}

		private static void OnFell(DungeonBuilding building)
		{
			if (maps.TryGetValue(building, out DungeonFloorMap map))
			{
				RuntimeMaps.Remove(map);
				maps.Remove(building);
			}
		}
	}
}
