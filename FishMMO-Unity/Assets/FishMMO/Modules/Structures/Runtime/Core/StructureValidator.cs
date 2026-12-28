using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What the check found: nothing, or a list of plain sentences.</summary>
	public sealed class StructureReport
	{
		public readonly List<string> Problems = new List<string>();

		/// <summary>Places to show in the preview, one per problem that has one.</summary>
		public readonly List<Vector3> Spots = new List<Vector3>();

		/// <summary>Where a player can walk, for the preview.</summary>
		public readonly List<Vector3> Walked = new List<Vector3>();

		public Vector3 Low, High;
		public int RoomsReached, Rooms;
		public StructureCost Cost;

		public bool Good => Problems.Count == 0;

		internal void Say(string problem, Vector3? spot = null)
		{
			if (Problems.Count < 40)
			{
				Problems.Add(problem);
				if (spot != null) Spots.Add(spot.Value);
			}
		}

		public override string ToString() => Good ? "Everything holds." : string.Join("\n", Problems);
	}

	/// <summary>
	/// Checks a finished building the way a player would find its faults: walks a body from the street through the front door
	/// to every room, looks for daylight through the walls and roof, and for pieces that hang in the air.
	/// </summary>
	/// <remarks>It reads the pieces, not the plan, so it judges a building changed by hand as well.</remarks>
	public sealed class StructureValidator
	{
		private readonly StructurePlan plan;
		private readonly IList<StructurePiece> pieces;
		private readonly Func<StructurePiece, PieceModel> models;
		private readonly StructureReport report = new StructureReport();
		private StructureProbe probe;

		private StructureValidator(StructurePlan plan, IList<StructurePiece> pieces, Func<StructurePiece, PieceModel> models)
		{
			this.plan = plan;
			this.pieces = pieces;
			this.models = models;
		}

		/// <summary>Runs every check.</summary>
		/// <param name="plan">The plan, for the rooms' names and places.</param>
		/// <param name="pieces">The pieces as they stand.</param>
		/// <param name="models">The geometry of a piece; null for one that has none.</param>
		/// <param name="daylight">False skips the slowest check.</param>
		public static StructureReport Check(StructurePlan plan, IList<StructurePiece> pieces, Func<StructurePiece, PieceModel> models, bool daylight = true)
		{
			var validator = new StructureValidator(plan, pieces, models);
			validator.Paper();
			validator.probe = new StructureProbe(pieces, models, validator.Land);
			validator.Size();
			validator.Walk();
			validator.Hanging();
			if (daylight) validator.Daylight();
			return validator.report;
		}

		// ── The plan itself ──

		private void Paper()
		{
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				for (int x = 0; x < plan.Width; x++)
				{
					for (int z = 0; z < plan.Depth; z++)
					{
						var cell = new PlanCell(x, z);
						if (!plan.Inside(s, cell)) continue;
						for (int i = 0; i < 4; i++)
						{
							var side = (Side)i;
							EdgeKind kind = plan.Edge(s, cell, side);
							bool outside = !plan.Inside(s, cell.Next(side));
							if (outside && !StructurePlan.IsOuter(kind)) report.Say($"There is no outside wall at {plan.RoomAt(s, cell).Kind}.", Spot(s, cell));
							if (!outside && StructurePlan.IsOuter(kind)) report.Say($"An outside wall stands inside at {plan.RoomAt(s, cell).Kind}.", Spot(s, cell));
							bool pane = kind == EdgeKind.Window || kind == EdgeKind.ShopWindow || kind == EdgeKind.TallWindow || kind == EdgeKind.Lookout;
							if (pane && plan.IsStair(s, cell)) report.Say($"A window on floor {s - plan.Ground + 1} is behind the stairs.", Spot(s, cell));
							if (pane)
							{
								foreach (PlanEdge chimney in plan.Chimneys)
								{
									if (chimney.Cell.Equals(cell) && chimney.Side == side && s >= chimney.Storey) report.Say("A window is behind the chimney.", Spot(s, cell));
								}
							}
						}
					}
				}
			}
		}

		private Vector3 Spot(int storey, PlanCell cell)
		{
			Vector3 c = plan.CellCentre(cell);
			return new Vector3(c.x, plan.FloorHeight(storey) + 1.2f, c.z);
		}

		private void Size()
		{
			probe.Size(out Vector3 low, out Vector3 high);
			report.Low = low;
			report.High = high;
			if (pieces.Count == 0)
			{
				report.Say("There is nothing here.");
				return;
			}
			if (high.y > StructureMeasures.MaxHeight + 0.01f) report.Say($"It is {high.y:0.0} m tall; a plot allows {StructureMeasures.MaxHeight:0} m.");
			Vector2 lot = plan.Spec.Lot;
			float wide = high.x - low.x, deep = high.z - low.z;
			if (wide > lot.x + 0.01f || deep > lot.y + 0.01f) report.Say($"It takes {wide:0.0} × {deep:0.0} m; the lot is {lot.x:0} × {lot.y:0} m.");
		}

		/// <summary>The lawn lies at 0, and a cellar has been dug out of it.</summary>
		private float Land(float x, float z)
		{
			bool dug = plan.Ground > 0 && plan.Inside(0, new PlanCell((int)Math.Floor((x + plan.Width) * 0.5f), (int)Math.Floor((z + plan.Depth) * 0.5f)));
			return dug ? float.NegativeInfinity : 0f;
		}

		// ── Walking ──

		/// <summary>True for leaves that swing out of the way.</summary>
		public static bool IsDoorLeaf(PieceRole role) => StructureProbe.IsDoorLeaf(role);

		private void Walk()
		{
			const float step = StructureProbe.Step;
			Vector2 lot = plan.Spec.Lot;
			float mx = (report.Low.x + report.High.x) * 0.5f, mz = (report.Low.z + report.High.z) * 0.5f;
			// In from the street, in front of the door.
			float doorX = plan.EdgeCentre(plan.Entry.Cell, Side.Front).x + (plan.Edge(plan.Entry) == EdgeKind.WideDoor ? 1f : 0f);
			var from = new List<Vector3>();
			for (int i = 0; i < 12; i++) from.Add(new Vector3(doorX + (i + 1) / 2 * ((i & 1) == 0 ? step : -step), 0f, mz + lot.y * 0.5f - step));
			if (!probe.Walk(from, mx - lot.x * 0.5f, mz - lot.y * 0.5f, mx + lot.x * 0.5f, mz + lot.y * 0.5f))
			{
				report.Say("There is no way in from the street.");
				return;
			}
			var cells = new HashSet<(int, int, int)>();
			foreach (StructureProbe.Spot spot in probe.Walked)
			{
				Vector3 at = spot.At;
				report.Walked.Add(at);
				int storey = (int)Math.Round((at.y - StructureMeasures.Plinth) / StructureMeasures.Storey) + plan.Ground;
				if (spot.Returns && storey >= 0 && storey < plan.Storeys.Count && Math.Abs(plan.FloorHeight(storey) - at.y) < 0.12f)
				{
					cells.Add((storey, (int)Math.Floor((at.x + plan.Width) * 0.5f), (int)Math.Floor((at.z + plan.Depth) * 0.5f)));
				}
			}
			foreach (RoomPlan room in plan.Rooms)
			{
				if (room.Kind == RoomKind.Void) continue;
				report.Rooms++;
				int floors = 0, reached = 0;
				PlanCell missed = room.Cells[0];
				foreach (PlanCell cell in room.Cells)
				{
					if (!plan.IsFloor(room.Storey, cell)) continue;
					floors++;
					if (cells.Contains((room.Storey, cell.X, cell.Z))) reached++;
					else if (Standing(room.Storey, cell) < 4) floors--;
					else missed = cell;
				}
				if (reached == 0 && floors > 0) report.Say($"Nobody can walk to the {Name(room.Kind)} on floor {room.Storey - plan.Ground + 1}.", Spot(room.Storey, missed));
				else if (reached < floors) report.Say($"A corner of the {Name(room.Kind)} on floor {room.Storey - plan.Ground + 1} is walled off by what stands there.", Spot(room.Storey, missed));
				else report.RoomsReached++;
			}
		}

		/// <summary>How many spots of a cell a body could stand on: a cell filled by a bed has none worth reaching.</summary>
		private int Standing(int storey, PlanCell cell)
		{
			Vector3 c = plan.CellCentre(cell);
			float y = plan.FloorHeight(storey);
			int count = 0;
			for (float x = -0.8f; x < 0.9f; x += StructureProbe.Step)
			{
				for (float z = -0.8f; z < 0.9f; z += StructureProbe.Step)
				{
					if (probe.Fits(c.x + x, c.z + z, y)) count++;
				}
			}
			return count;
		}

		/// <summary>A room's name in plain words.</summary>
		public static string Name(RoomKind kind)
		{
			switch (kind)
			{
				case RoomKind.MasterBedroom: return "main bedroom";
				case RoomKind.Living: return "living room";
				case RoomKind.Dining: return "dining room";
				case RoomKind.ShopFloor: return "shop floor";
				case RoomKind.GuardRoom: return "guard room";
				case RoomKind.GreatHall: return "great hall";
				default: return kind.ToString().ToLowerInvariant();
			}
		}

		// ── Pieces that touch nothing ──

		private void Hanging()
		{
			foreach (int i in probe.Hanging(at => 0f))
			{
				StructureProbe.Bounds(models(pieces[i]), pieces[i], out Vector3 low, out Vector3 high);
				report.Say($"A piece hangs in the air: {pieces[i].Role}.", (low + high) * 0.5f);
			}
		}

		// ── Holes ──

		private void Daylight()
		{
			var eyes = new List<Vector3>();
			var cells = new List<(int Storey, PlanCell Cell)>();
			for (int s = plan.Ground; s < plan.Storeys.Count; s++)
			{
				for (int x = 0; x < plan.Width; x++)
				{
					for (int z = 0; z < plan.Depth; z++)
					{
						var cell = new PlanCell(x, z);
						if (!plan.IsFloor(s, cell)) continue;
						cells.Add((s, cell));
						eyes.Add(Spot(s, cell) + new Vector3(0.13f, 0.45f, 0.17f));
					}
				}
			}
			probe.Daylight(eyes, (i, holes, worst) => report.Say($"Daylight comes through a gap at the {Name(plan.RoomAt(cells[i].Storey, cells[i].Cell).Kind)} on floor {cells[i].Storey - plan.Ground + 1} ({holes} of 180 looks).", worst));
		}
	}
}
