using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Turns a plan into the list of pieces that build it.</summary>
	public sealed partial class StructureAssembler
	{
		private const float Cell = StructureMeasures.Cell;

		private readonly StructurePlan plan;
		private readonly StructureSpec spec;
		private readonly StructureRandom random;
		private readonly List<StructurePiece> pieces = new List<StructurePiece>(1024);

		private StructureAssembler(StructurePlan plan)
		{
			this.plan = plan;
			spec = plan.Spec;
			random = new StructureRandom(spec.Seed, 7001u);
		}

		/// <summary>Every piece of the building, floor by floor and then the roof. The kit has not picked variants yet.</summary>
		public static List<StructurePiece> Assemble(StructurePlan plan)
		{
			var assembler = new StructureAssembler(plan);
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				assembler.Floors(s);
				assembler.Walls(s);
				assembler.Posts(s);
			}
			assembler.StairFlights();
			assembler.Entrance();
			assembler.Roofs();
			assembler.Chimneys();
			assembler.Trimmings();
			assembler.RoofStair();
			if (plan.Spec.Furnished)
			{
				StructureFurnisher.Furnish(plan, assembler.pieces);
			}
			return assembler.pieces;
		}

		/// <summary>Just the roofs over a plan's wings, for building something that is no house.</summary>
		internal static List<StructurePiece> RoofOnly(StructurePlan plan)
		{
			var assembler = new StructureAssembler(plan);
			assembler.Roofs();
			return assembler.pieces;
		}

		private void Add(PieceRole role, Facing facing, Vector3 position, float yaw, int storey)
		{
			pieces.Add(new StructurePiece(role, facing, position, yaw, storey));
		}

		private void Add(PieceRole role, Facing facing, Vector3 position, float yaw, int storey, Vector3 scale)
		{
			pieces.Add(new StructurePiece(role, facing, position, yaw, storey) { Scale = scale });
		}

		private Vector3 At(Vector3 flat, float height) => new Vector3(flat.x, height, flat.z);

		private Facing WallFacing(int storey, PlanCell cell)
		{
			WingPlan wing = plan.WingAt(cell.X, cell.Z);
			if (storey < plan.Ground) return Facing.Stone;
			if (wing != null && wing.Walls != Facing.Any) return wing.Walls;
			return storey == plan.Ground ? spec.GroundWalls : spec.UpperWalls;
		}

		// ── Floors and ceilings ──

		private void Floors(int s)
		{
			float height = plan.FloorHeight(s);
			for (int x = 0; x < plan.Width; x++)
			{
				for (int z = 0; z < plan.Depth; z++)
				{
					var cell = new PlanCell(x, z);
					RoomPlan room = plan.RoomAt(s, cell);
					if (room == null) continue;
					Vector3 centre = plan.CellCentre(cell);
					if (room.Kind != RoomKind.Void && !plan.IsWell(s, cell))
					{
						Add(PieceRole.Floor, FloorFacing(s, room.Kind), At(centre, height), 0f, s);
					}
					WingPlan wing = plan.WingAt(x, z);
					bool top = s == plan.Ground + wing.Storeys - 1;
					if (top && !wing.OpenRafters && wing.Roof != RoofForm.Flat)
					{
						Add(PieceRole.Ceiling, Facing.Any, At(centre, height + StructureMeasures.Storey), 0f, s + 1);
					}
				}
			}
		}

		private Facing FloorFacing(int storey, RoomKind kind)
		{
			if (storey > plan.Ground) return Facing.Board;
			switch (kind)
			{
				case RoomKind.Kitchen:
				case RoomKind.Pantry:
				case RoomKind.Cellar:
				case RoomKind.GuardRoom:
				case RoomKind.Barn:
				case RoomKind.Nave:
				case RoomKind.Porch:
				case RoomKind.GreatHall:
				case RoomKind.Workshop: return Facing.Stone;
				default: return Facing.Board;
			}
		}

		// ── Walls ──

		private void Walls(int s)
		{
			float height = plan.FloorHeight(s);
			for (int x = 0; x < plan.Width; x++)
			{
				for (int z = 0; z < plan.Depth; z++)
				{
					var cell = new PlanCell(x, z);
					if (!plan.Inside(s, cell)) continue;
					Facing facing = WallFacing(s, cell);
					for (int i = 0; i < 4; i++)
					{
						var side = (Side)i;
						EdgeKind kind = plan.Edge(s, cell, side);
						if (kind == EdgeKind.None) continue;
						Vector3 at = At(plan.EdgeCentre(cell, side), height);
						float yaw = StructureMath.Yaw(side);
						if (StructurePlan.IsOuter(kind))
						{
							if (s == plan.Ground) Add(spec.Platform ? PieceRole.Sill : PieceRole.Foundation, spec.Platform ? Facing.Any : Facing.Stone, at, yaw, s);
							OuterWall(s, cell, side, kind, facing, at, yaw);
							if (s > plan.Ground && !StructurePlan.IsOuter(plan.Edge(s - 1, cell, side)) && OpenAbove(cell, cell.Next(side)))
							{
								// It stands over an opening, and no ceiling hides its underside: a beam carries it.
								Add(PieceRole.Sill, Facing.Any, at, yaw, s - 1);
							}
						}
						else if (side == Side.Front || side == Side.Right)
						{
							InnerWall(s, kind, at, yaw);
						}
					}
				}
			}
		}

		private bool OpenAbove(PlanCell inside, PlanCell beyond)
		{
			WingPlan wing = plan.WingAt(inside.X, inside.Z), lower = plan.WingAt(beyond.X, beyond.Z);
			return wing.Tall || lower != null && (lower.OpenRafters || lower.Roof == RoofForm.Flat);
		}

		private void OuterWall(int s, PlanCell cell, Side side, EdgeKind kind, Facing facing, Vector3 at, float yaw)
		{
			switch (kind)
			{
				case EdgeKind.Wall: Add(PieceRole.Wall, facing, at, yaw, s); break;
				case EdgeKind.Window:
					Add(PieceRole.WallWindow, facing, at, yaw, s);
					if ((side == Side.Front || side == Side.Right) && spec.Purpose != StructurePurpose.Barn && random.Chance(0.4f) && spec.RoofCover != Facing.Ice)
					{
						Add(PieceRole.FlowerBox, Facing.Any, at, yaw, s);
					}
					break;
				case EdgeKind.ShopWindow:
					Add(PieceRole.WallShopWindow, facing, at, yaw, s);
					Add(PieceRole.Awning, Facing.Any, at, yaw, s);
					break;
				case EdgeKind.Slit: Add(PieceRole.WallSlit, facing, at, yaw, s); break;
				case EdgeKind.Lookout: Add(PieceRole.WallLookout, facing, at, yaw, s); break;
				case EdgeKind.TallWindow: Add(PieceRole.WallTallWindow, facing, at, yaw, s); break;
				case EdgeKind.Door:
				case EdgeKind.BalconyDoor:
					Add(PieceRole.WallDoor, facing, at, yaw, s);
					Add(PieceRole.DoorLeaf, Facing.Any, at + StructureMath.Turn(new Vector3(-StructureMeasures.DoorWidth * 0.5f, 0f, 0f), yaw), yaw, s);
					break;
				case EdgeKind.WideDoor:
					if (cell.Equals(plan.Entry.Cell))
					{
						Vector3 middle = at + StructureMath.Turn(new Vector3(Cell * 0.5f, 0f, 0f), yaw);
						Add(PieceRole.WallWideDoor, facing, middle, yaw, s);
						Add(PieceRole.WideDoorLeaf, Facing.Any, middle + StructureMath.Turn(new Vector3(-1.4f, 0f, 0f), yaw), yaw, s);
						Add(PieceRole.WideDoorLeaf, Facing.Any, middle + StructureMath.Turn(new Vector3(1.4f, 0f, 0f), yaw), yaw + 180f, s);
					}
					break;
			}
		}

		private void InnerWall(int s, EdgeKind kind, Vector3 at, float yaw)
		{
			switch (kind)
			{
				case EdgeKind.Inner: Add(PieceRole.InnerWall, Facing.Any, at, yaw, s); break;
				case EdgeKind.InnerArch: Add(PieceRole.InnerArch, Facing.Any, at, yaw, s); break;
				case EdgeKind.InnerDoor:
					Add(PieceRole.InnerDoor, Facing.Any, at, yaw, s);
					Add(PieceRole.InnerDoorLeaf, Facing.Any, at + StructureMath.Turn(new Vector3(-StructureMeasures.InnerDoorWidth * 0.5f, 0f, 0f), yaw), yaw, s);
					break;
			}
		}

		/// <summary>The posts where walls meet: they cover the joints between wall pieces.</summary>
		private void Posts(int s)
		{
			float height = plan.FloorHeight(s);
			for (int x = 0; x <= plan.Width; x++)
			{
				for (int z = 0; z <= plan.Depth; z++)
				{
					// The four lines meeting at this corner: towards +z, +x, −z, −x.
					var kinds = new EdgeKind[4];
					StoreyPlan storey = plan.Storeys[s];
					kinds[0] = z < plan.Depth ? storey.AcrossX[x, z] : EdgeKind.None;
					kinds[1] = x < plan.Width ? storey.AcrossZ[x, z] : EdgeKind.None;
					kinds[2] = z > 0 ? storey.AcrossX[x, z - 1] : EdgeKind.None;
					kinds[3] = x > 0 ? storey.AcrossZ[x - 1, z] : EdgeKind.None;
					int outer = 0, inner = 0;
					foreach (EdgeKind kind in kinds)
					{
						if (StructurePlan.IsOuter(kind)) outer++;
						else if (kind != EdgeKind.None) inner++;
					}
					if (outer + inner == 0) continue;
					var at = new Vector3(x * Cell - plan.Width, height, z * Cell - plan.Depth);
					// The doorway two cells wide has no post in its middle.
					if (kinds[1] == EdgeKind.WideDoor && kinds[3] == EdgeKind.WideDoor) continue;

					if (outer > 0 && s == plan.Ground) Add(spec.Platform ? PieceRole.SillPost : PieceRole.FoundationPost, spec.Platform ? Facing.Any : Facing.Stone, at, 0f, s);
					if (outer == 0)
					{
						bool straight = inner == 2 && ((kinds[0] != EdgeKind.None && kinds[2] != EdgeKind.None) || (kinds[1] != EdgeKind.None && kinds[3] != EdgeKind.None));
						if (!straight) Add(PieceRole.InnerPost, Facing.Any, at, 0f, s);
						continue;
					}

					bool in0 = plan.Inside(s, x, z), in1 = plan.Inside(s, x, z - 1), in2 = plan.Inside(s, x - 1, z - 1), in3 = plan.Inside(s, x - 1, z);
					int inside = (in0 ? 1 : 0) + (in1 ? 1 : 0) + (in2 ? 1 : 0) + (in3 ? 1 : 0);
					PlanCell owner = in0 ? new PlanCell(x, z) : in1 ? new PlanCell(x, z - 1) : in2 ? new PlanCell(x - 1, z - 1) : new PlanCell(x - 1, z);
					Facing facing = WallFacing(s, owner);
					if (inside == 2 && (in0 && in1 || in1 && in2 || in2 && in3 || in3 && in0))
					{
						Side face = in0 && in1 ? Side.Left : in1 && in2 ? Side.Front : in2 && in3 ? Side.Right : Side.Back;
						Add(PieceRole.WallPost, facing, at, StructureMath.Yaw(face), s);
					}
					else if (inside == 1)
					{
						// Turned so the piece's (+x, +z) corner points out.
						float yaw = in2 ? 0f : in3 ? 90f : in0 ? 180f : 270f;
						Add(PieceRole.CornerPost, facing, at, yaw, s);
					}
					else
					{
						float yaw = !in0 ? 0f : !in1 ? 90f : !in2 ? 180f : 270f;
						Add(PieceRole.InnerCornerPost, facing, at, yaw, s);
					}
				}
			}
		}

		// ── Stairs ──

		private void StairFlights()
		{
			for (int i = 0; i < plan.Stairs.Count; i++)
			{
				StairPlan stair = plan.Stairs[i];
				int s = stair.Storey;
				float height = plan.FloorHeight(s);
				bool solid = i == 0;
				float yaw = StructureMath.Yaw(StructureMath.Opposite(stair.Up));
				Vector3 foot = At(plan.EdgeCentre(stair.Foot, StructureMath.Opposite(stair.Up)), height);
				if (!stair.Turns)
				{
					Add(solid ? PieceRole.StairSolid : PieceRole.StairOpen, Facing.Any, foot, yaw, s);
					FlightRails(s, stair.Foot, stair.Up, 2, foot, yaw, PieceRole.StairRail);
				}
				else
				{
					float half = StructureMeasures.Storey * 0.5f;
					Vector3 up = new Vector3(0f, half, 0f);
					PlanCell upper = stair.Foot.Next(stair.TurnTo);
					Add(solid ? PieceRole.HalfStairSolid : PieceRole.HalfStairOpen, Facing.Any, foot, yaw, s);
					PieceRole landing = solid ? PieceRole.LandingSolid : PieceRole.Landing;
					Add(landing, Facing.Any, At(plan.CellCentre(stair.Foot.Next(stair.Up)), height + half), yaw, s);
					Add(landing, Facing.Any, At(plan.CellCentre(upper.Next(stair.Up)), height + half), yaw, s);
					Vector3 turn = At(plan.EdgeCentre(upper, stair.Up), height) + up;
					Add(solid ? PieceRole.UpperHalfStairSolid : PieceRole.HalfStairOpen, Facing.Any, turn, yaw + 180f, s);
					FlightRails(s, stair.Foot, stair.Up, 1, foot, yaw, PieceRole.HalfStairRail);
					FlightRails(s, upper, StructureMath.Opposite(stair.Up), 1, turn, yaw + 180f, PieceRole.HalfStairRail);
				}
				WellRails(stair);
			}
		}

		/// <summary>A banister along each side of a flight that has no wall beside it.</summary>
		private void FlightRails(int s, PlanCell cell, Side up, int cells, Vector3 foot, float yaw, PieceRole role)
		{
			for (int k = 0; k < 2; k++)
			{
				Side side = k == 0 ? StructureMath.Clockwise(up) : StructureMath.Opposite(StructureMath.Clockwise(up));
				bool open = false;
				for (int i = 0; i < cells; i++)
				{
					open |= plan.Edge(s, cell.Next(up, i), side) == EdgeKind.None;
				}
				if (open) Add(role, Facing.Any, foot + StructureMath.Direction(side) * 0.92f, yaw, s);
			}
		}

		private void WellRails(StairPlan stair)
		{
			int s = stair.Storey + 1;
			float height = plan.FloorHeight(s);
			StairPlan next = plan.StairFrom(s);
			foreach (PlanCell cell in stair.Cells)
			{
				for (int i = 0; i < 4; i++)
				{
					var side = (Side)i;
					if (plan.Edge(s, cell, side) != EdgeKind.None) continue;
					PlanCell beyond = cell.Next(side);
					if (stair.Covers(beyond)) continue;
					bool top = stair.Turns ? cell.Equals(stair.Foot.Next(stair.TurnTo)) && side == StructureMath.Opposite(stair.Up) : cell.Equals(stair.Foot.Next(stair.Up)) && side == stair.Up;
					if (top) continue;
					if (next != null && cell.Equals(next.Foot) && beyond.Equals(next.Entry)) continue;
					Add(PieceRole.Rail, Facing.Any, At(plan.EdgeCentre(cell, side), height), StructureMath.Yaw(side), s);
				}
			}
		}

		// ── The entrance and what hangs on the walls ──

		private void Entrance()
		{
			int g = plan.Ground;
			float floor = plan.FloorHeight(g);
			PlanCell cell = plan.Entry.Cell;
			Vector3 door = At(plan.EdgeCentre(cell, Side.Front), floor);
			bool wide = plan.Edge(plan.Entry) == EdgeKind.WideDoor;
			if (wide) door += new Vector3(Cell * 0.5f, 0f, 0f);

			switch (plan.EntryForm)
			{
				case EntryForm.Porch:
				{
					Vector3 deck = At(plan.CellCentre(cell.Next(Side.Front)), floor);
					Add(PieceRole.Deck, Facing.Any, deck, 0f, g);
					Add(PieceRole.PorchRoof, spec.RoofCover, door, 0f, g + 1);
					for (int k = -1; k <= 1; k += 2)
					{
						Add(PieceRole.DeckPost, Facing.Any, deck + new Vector3(k * 0.9f, 0f, 0.88f), 0f, g);
						if (plan.WingAt(cell.X + k, cell.Z + 1) == null)
						{
							Add(PieceRole.DeckRail, Facing.Any, deck + new Vector3(k * 0.92f, 0f, 0f), 90f, g);
						}
					}
					Add(Doorstep, spec.Platform ? Facing.Any : Facing.Stone, deck + new Vector3(0f, 0f, 1f - 0.22f), 0f, g);
					break;
				}
				case EntryForm.Veranda:
				{
					for (int x = plan.VerandaFrom; x <= plan.VerandaTo; x++)
					{
						Vector3 deck = At(plan.CellCentre(new PlanCell(x, cell.Z + 1)), floor);
						Add(PieceRole.Deck, Facing.Any, deck, 0f, g);
						Add(PieceRole.VerandaRoof, spec.RoofCover, deck - new Vector3(0f, 0f, 1f), 0f, g + 1);
						Add(PieceRole.DeckPost, Facing.Any, deck + new Vector3(x == plan.VerandaFrom ? -0.9f : -1f, 0f, 0.88f), 0f, g);
						if (x == plan.VerandaTo) Add(PieceRole.DeckPost, Facing.Any, deck + new Vector3(0.9f, 0f, 0.88f), 0f, g);
						if (x != cell.X) Add(PieceRole.DeckRail, Facing.Any, deck + new Vector3(0f, 0f, 0.92f), 0f, g);
						if (x == plan.VerandaFrom && plan.WingAt(x - 1, cell.Z + 1) == null) Add(PieceRole.DeckRail, Facing.Any, deck + new Vector3(-0.92f, 0f, 0f), 90f, g);
						if (x == plan.VerandaTo && plan.WingAt(x + 1, cell.Z + 1) == null) Add(PieceRole.DeckRail, Facing.Any, deck + new Vector3(0.92f, 0f, 0f), 90f, g);
					}
					Add(Doorstep, spec.Platform ? Facing.Any : Facing.Stone, door + new Vector3(0f, 0f, 2f - 0.22f), 0f, g);
					break;
				}
				default:
					if (plan.EntryForm == EntryForm.Canopy) Add(PieceRole.Canopy, spec.RoofCover, door, 0f, g + 1);
					Add(Doorstep, spec.Platform ? Facing.Any : Facing.Stone, door, 0f, g, wide ? new Vector3(1.6f, 1f, 1f) : Vector3.one);
					break;
			}
			if (plan.EntryForm != EntryForm.Porch && plan.EntryForm != EntryForm.Veranda && !wide)
			{
				Add(PieceRole.WallLantern, Facing.Any, door + new Vector3(0.92f, 2.05f, StructureMeasures.WallHalf + 0.04f), 0f, g);
			}
			if (spec.Purpose == StructurePurpose.Shop || spec.Purpose == StructurePurpose.Inn)
			{
				Add(PieceRole.HangingSign, Facing.Any, door + new Vector3(-1f, 2.75f, StructureMeasures.WallHalf), 0f, g);
			}
			if (plan.BackDoor != null)
			{
				PlanEdge back = plan.BackDoor.Value;
				Add(Doorstep, spec.Platform ? Facing.Any : Facing.Stone, At(plan.EdgeCentre(back.Cell, back.Side), floor), StructureMath.Yaw(back.Side), g);
			}
			if (plan.Balcony != null)
			{
				PlanEdge balcony = plan.Balcony.Value;
				Add(PieceRole.Balcony, Facing.Any, At(plan.EdgeCentre(balcony.Cell, balcony.Side), plan.FloorHeight(balcony.Storey)), StructureMath.Yaw(balcony.Side), balcony.Storey);
			}
		}

		// ── The yard, the bell and the roof timbers ──

		private void Trimmings()
		{
			foreach (WingPlan wing in plan.Wings)
			{
				int top = plan.Ground + wing.Storeys;
				float eave = plan.FloorHeight(top);
				if (wing.OpenRafters && wing.Roof != RoofForm.Flat)
				{
					int length = wing.RidgeAlongX ? wing.Width : wing.Depth;
					int span = wing.RidgeAlongX ? wing.Depth : wing.Width;
					for (int i = 1; i < length; i++)
					{
						for (int k = 0; k < span; k++)
						{
							PlanCell cell = wing.RidgeAlongX ? new PlanCell(wing.X + i, wing.Z + k) : new PlanCell(wing.X + k, wing.Z + i);
							Vector3 at = wing.RidgeAlongX ? plan.EdgeCentre(cell, Side.Left) : plan.EdgeCentre(cell, Side.Back);
							Add(PieceRole.Truss, Facing.Any, At(at, eave), wing.RidgeAlongX ? 90f : 0f, top);
						}
					}
				}
				if (wing.Tall)
				{
					var middle = new Vector3((wing.X + wing.Width * 0.5f) * Cell - plan.Width, eave - StructureMeasures.Slab, (wing.Z + wing.Depth * 0.5f) * Cell - plan.Depth);
					Add(PieceRole.Bell, Facing.Any, middle, 0f, top - 1);
				}
			}
			if (spec.Platform) Platform();
			else if (spec.Yard) Yard();
		}

		private PieceRole Doorstep => spec.Platform ? PieceRole.WoodSteps : PieceRole.Steps;

		/// <summary>The boards the house stands on, its street level: poles under them, a rail round them, a stair up to them.</summary>
		private void Platform()
		{
			int g = plan.Ground;
			List<float> across = plan.PlatformLines(true), along = plan.PlatformLines(false);
			int last = along.Count - 1, end = across.Count - 1;
			float front = along[last], stairX = plan.EdgeCentre(plan.Entry.Cell, Side.Front).x;
			if (plan.Edge(plan.Entry) == EdgeKind.WideDoor) stairX += Cell * 0.5f;
			for (int i = 0; i < end; i++)
			{
				float wide = (across[i + 1] - across[i]) / Cell, x = (across[i] + across[i + 1]) * 0.5f;
				for (int k = 0; k < last; k++)
				{
					float deep = (along[k + 1] - along[k]) / Cell;
					Add(PieceRole.FlatRoof, Facing.Board, new Vector3(x, 0f, (along[k] + along[k + 1]) * 0.5f), 0f, g, new Vector3(wide, 1f, deep));
				}
				bool stair = Math.Abs(x - stairX) < 0.5f;
				if (!stair) Add(PieceRole.DeckRail, Facing.Any, new Vector3(x, 0f, front - 0.06f), 0f, g, new Vector3(wide, 1f, 1f));
				Add(PieceRole.DeckRail, Facing.Any, new Vector3(x, 0f, along[0] + 0.06f), 0f, g, new Vector3(wide, 1f, 1f));
			}
			for (int k = 0; k < last; k++)
			{
				float deep = (along[k + 1] - along[k]) / Cell, z = (along[k] + along[k + 1]) * 0.5f;
				Add(PieceRole.DeckRail, Facing.Any, new Vector3(across[0] + 0.06f, 0f, z), 90f, g, new Vector3(deep, 1f, 1f));
				Add(PieceRole.DeckRail, Facing.Any, new Vector3(across[end] - 0.06f, 0f, z), 90f, g, new Vector3(deep, 1f, 1f));
			}
			for (int i = 0; i <= end; i++)
			{
				for (int k = 0; k <= last; k++)
				{
					// All round the rim, and every other one where nobody sees them.
					bool rim = i == 0 || k == 0 || i == end || k == last;
					if (!rim && (i + k) % 2 == 0) continue;
					float x = Math.Max(across[0] + 0.2f, Math.Min(across[end] - 0.2f, across[i])), z = Math.Max(along[0] + 0.2f, Math.Min(front - 0.2f, along[k]));
					if (rim) Add(PieceRole.RailPost, Facing.Any, new Vector3(Math.Max(across[0] + 0.06f, Math.Min(across[end] - 0.06f, across[i])), 0f, Math.Max(along[0] + 0.06f, Math.Min(front - 0.06f, along[k]))), 0f, g);
					Add(PieceRole.Stilt, Facing.Any, new Vector3(x, -0.2f, z), rim && (i == 0 || i == end) ? 90f : 0f, g);
				}
			}
			var foot = new Vector3(stairX, -StructurePlan.PlatformHeight, front + Cell);
			Add(PieceRole.HalfStairOpen, Facing.Any, foot, 0f, g);
			for (int side = -1; side <= 1; side += 2) Add(PieceRole.HalfStairRail, Facing.Any, foot + new Vector3(0.92f * side, 0f, 0f), 0f, g);
		}

		private void Yard()
		{
			int g = plan.Ground;
			// The fence stands round the lot's middle, which is not the outline's when a porch reaches out.
			Vector3 c = plan.Middle;
			float hx = (float)Math.Floor((spec.Lot.x - 0.5f) / Cell) * Cell * 0.5f;
			float hz = (float)Math.Floor((spec.Lot.y - 0.5f) / Cell) * Cell * 0.5f;
			float doorX = plan.EdgeCentre(plan.Entry.Cell, Side.Front).x;
			if (plan.Edge(plan.Entry) == EdgeKind.WideDoor) doorX += Cell * 0.5f;
			int nx = (int)Math.Round(hx * 2f / Cell);
			int nz = (int)Math.Round(hz * 2f / Cell);
			int gate = Math.Max(0, Math.Min(nx - 1, (int)Math.Floor((doorX - c.x + hx) / Cell)));
			for (int i = 0; i < nx; i++)
			{
				float x = c.x - hx + (i + 0.5f) * Cell;
				Add(i == gate ? PieceRole.FenceGate : PieceRole.Fence, Facing.Any, new Vector3(x, 0f, c.z + hz), 0f, g);
				Add(PieceRole.Fence, Facing.Any, new Vector3(x, 0f, c.z - hz), 180f, g);
				Add(PieceRole.FencePost, Facing.Any, new Vector3(x - 1f, 0f, c.z + hz), 0f, g);
				Add(PieceRole.FencePost, Facing.Any, new Vector3(x + 1f, 0f, c.z - hz), 0f, g);
			}
			for (int i = 0; i < nz; i++)
			{
				float z = c.z - hz + (i + 0.5f) * Cell;
				Add(PieceRole.Fence, Facing.Any, new Vector3(c.x + hx, 0f, z), 90f, g);
				Add(PieceRole.Fence, Facing.Any, new Vector3(c.x - hx, 0f, z), 270f, g);
				Add(PieceRole.FencePost, Facing.Any, new Vector3(c.x + hx, 0f, z + 1f), 0f, g);
				Add(PieceRole.FencePost, Facing.Any, new Vector3(c.x - hx, 0f, z - 1f), 0f, g);
			}
			// Stepping stones from the gate to the steps.
			float from = c.z + hz - 0.4f;
			float to = plan.EdgeCentre(plan.Entry.Cell, Side.Front).z + (plan.EntryForm == EntryForm.Porch || plan.EntryForm == EntryForm.Veranda ? 3.2f : 1.4f);
			float gateX = c.x - hx + (gate + 0.5f) * Cell;
			int stones = (int)((from - to) / 0.8f);
			for (int i = 0; i <= stones; i++)
			{
				float t = stones == 0 ? 0f : i / (float)stones;
				Add(PieceRole.PathStone, Facing.Stone, new Vector3(gateX + (doorX - gateX) * t + random.Between(-0.08f, 0.08f), 0f, from + (to - from) * t), random.Range(8) * 45f, g);
			}
		}
	}
}
