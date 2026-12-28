using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Draws a building's plan from a spec: outline, stairs, rooms, doors, windows, hearths. The same spec always gives the
	/// same plan.
	/// </summary>
	/// <remarks>
	/// Rooms come from many quick random cuts of the floor, each judged like a person would: are the rooms the right
	/// size for their use, is the kitchen next to the pantry, does every bedroom open off the landing and not through another
	/// bedroom. The best cut wins. A plan that fails the rules is thrown away and drawn again from the next sub-seed, so what
	/// comes back always holds together.
	/// </remarks>
	public sealed partial class StructurePlanner
	{
		private const int Attempts = 40;

		private readonly StructureSpec spec;
		private StructureRandom random;
		private StructurePlan plan;
		private Programme programme;

		private StructurePlanner(StructureSpec spec)
		{
			this.spec = spec;
		}

		/// <summary>Draws the plan. Never null; throws only when the lot is too small for any building of the kind.</summary>
		public static StructurePlan Plan(StructureSpec spec)
		{
			if (spec == null) throw new ArgumentNullException(nameof(spec));
			var planner = new StructurePlanner(spec.Clone());
			string why = null;
			for (int attempt = 0; attempt < Attempts; attempt++)
			{
				planner.random = new StructureRandom(spec.Seed, (uint)attempt + 1u);
				if (planner.TryPlan(attempt, out why))
				{
					return planner.plan;
				}
			}
			throw new InvalidOperationException($"No {spec.Purpose} fits a lot of {spec.Lot.x:0} × {spec.Lot.y:0} m with these choices ({why}).");
		}

		/// <summary>The rooms and sizes a purpose asks for.</summary>
		private sealed class Programme
		{
			public int Width, Depth, Storeys;
			public bool RidgeAlongX = true;
			public bool TurningStairs, StraightStairs = true;
			public bool Tall, OpenRafters;
			public RoomKind Hub = RoomKind.Hall, UpperHub = RoomKind.Landing;
			public readonly List<RoomKind> Ground = new List<RoomKind>();
			public readonly List<List<RoomKind>> Upper = new List<List<RoomKind>>();
			public StructureShape Shape = StructureShape.Rectangle;
			public readonly List<RoomKind> WingGround = new List<RoomKind>();
			public readonly List<RoomKind> WingUpper = new List<RoomKind>();
			public int WingStoreys = 1;
			public int WingWidth = 2, WingDepth = 2;
			public bool WideDoor;
			public bool Bell;
			public int MaxHearths = 2;
		}

		private bool TryPlan(int attempt, out string why)
		{
			why = null;
			// Later attempts give up extras first: rooms that would not fit, then size.
			programme = Recipe(attempt);
			if (!Outline(out why)) return false;
			if (!Stairs(out why)) return false;
			if (!Rooms(out why)) return false;
			Walls();
			if (!Connect(out why)) return false;
			if (!FrontDoor(out why)) return false;
			if (plan.Reachable().Count != FloorCells())
			{
				why = "a room could not be reached";
				return false;
			}
			Hearths();
			Extras();
			plan.Measure();
			if (!FitsLot() && (plan.EntryForm == EntryForm.Porch || plan.EntryForm == EntryForm.Veranda))
			{
				plan.EntryForm = EntryForm.Canopy;
				plan.Measure();
			}
			if (!FitsLot())
			{
				why = "it is larger than the lot";
				return false;
			}
			Windows();
			return true;
		}

		private bool FitsLot()
		{
			// Inside a fence there has to be room to walk round the house.
			float margin = spec.Yard ? 3.2f : 0f;
			Vector2 size = plan.HighCorner - plan.LowCorner;
			return size.x <= spec.Lot.x - margin && size.y <= spec.Lot.y - margin;
		}

		private int FloorCells()
		{
			int count = 0;
			for (int s = 0; s < plan.Storeys.Count; s++)
			{
				for (int x = 0; x < plan.Width; x++)
				{
					for (int z = 0; z < plan.Depth; z++)
					{
						if (plan.IsFloor(s, new PlanCell(x, z))) count++;
					}
				}
			}
			return count;
		}

		// ── What each kind of building asks for ──

		private Programme Recipe(int attempt)
		{
			var p = new Programme();
			// How many extra rooms this attempt still insists on.
			int extras = attempt < 12 ? 2 : attempt < 24 ? 1 : 0;
			int maxWidth = Math.Max(3, (int)((spec.Lot.x - (spec.Platform ? 2.2f : spec.Yard ? 4.6f : 1.4f)) / StructureMeasures.Cell));
			int maxDepth = Math.Max(3, (int)((spec.Lot.y - (spec.Platform ? 5.2f : spec.Yard ? 5f : 2f)) / StructureMeasures.Cell));

			switch (spec.Purpose)
			{
				case StructurePurpose.Cottage:
					p.Width = random.Between(4, 5);
					p.Depth = random.Between(3, 4);
					p.Storeys = 1;
					p.Hub = RoomKind.Living;
					p.Ground.Add(RoomKind.Bedroom);
					if (extras > 0) p.Ground.Add(random.Chance(0.6f) ? RoomKind.Pantry : RoomKind.Kitchen);
					p.Shape = random.Chance(0.35f) ? StructureShape.L : StructureShape.Rectangle;
					p.WingGround.Add(random.Pick(RoomKind.Storage, RoomKind.Bedroom, RoomKind.Workshop));
					p.MaxHearths = 1;
					break;

				case StructurePurpose.House:
					p.Width = random.Between(4, 5);
					p.Depth = random.Between(4, 5);
					p.Storeys = 2;
					p.Ground.Add(RoomKind.Living);
					p.Ground.Add(RoomKind.Kitchen);
					if (extras > 1) p.Ground.Add(RoomKind.Pantry);
					p.Upper.Add(new List<RoomKind> { RoomKind.MasterBedroom, RoomKind.Bedroom });
					if (extras > 1 && random.Chance(0.5f)) p.Upper[0].Add(random.Pick(RoomKind.Study, RoomKind.Storage));
					p.Shape = random.Chance(0.55f) ? StructureShape.L : StructureShape.Rectangle;
					p.WingGround.Add(random.Pick(RoomKind.Workshop, RoomKind.Storage, RoomKind.Dining));
					break;

				case StructurePurpose.Manor:
					p.Width = random.Between(5, 7);
					p.Depth = random.Between(4, 5);
					p.Storeys = 2;
					p.TurningStairs = true;
					p.StraightStairs = true;
					p.Ground.Add(RoomKind.Living);
					p.Ground.Add(RoomKind.Kitchen);
					if (extras > 0) p.Ground.Add(RoomKind.Pantry);
					if (extras > 1) p.Ground.Add(RoomKind.Study);
					p.Upper.Add(new List<RoomKind> { RoomKind.MasterBedroom, RoomKind.Bedroom });
					if (extras > 0) p.Upper[0].Add(RoomKind.Bedroom);
					if (extras > 1) p.Upper[0].Add(RoomKind.Study);
					p.Shape = random.Pick(StructureShape.L, StructureShape.T, StructureShape.U);
					p.WingGround.Add(RoomKind.Dining);
					p.WingGround.Add(RoomKind.Study);
					p.WingUpper.Add(RoomKind.Bedroom);
					p.WingUpper.Add(RoomKind.Bedroom);
					p.WingStoreys = random.Chance(0.6f) ? 2 : 1;
					p.WingWidth = 3;
					p.WingDepth = random.Between(2, 3);
					p.MaxHearths = 3;
					break;

				case StructurePurpose.Shop:
					p.Width = random.Between(4, 5);
					p.Depth = random.Between(4, 5);
					p.Storeys = 2;
					p.Hub = RoomKind.ShopFloor;
					p.Ground.Add(RoomKind.Storage);
					if (extras > 1) p.Ground.Add(RoomKind.Workshop);
					p.Upper.Add(new List<RoomKind> { RoomKind.Living, RoomKind.Bedroom });
					p.RidgeAlongX = random.Chance(0.4f);
					p.MaxHearths = 1;
					break;

				case StructurePurpose.Tower:
					p.Width = p.Depth = random.Pick(3, 3, 4);
					p.Storeys = 3;
					p.TurningStairs = true;
					p.StraightStairs = false;
					p.Hub = RoomKind.GuardRoom;
					p.Upper.Add(new List<RoomKind> { RoomKind.Bedroom });
					p.Upper.Add(new List<RoomKind> { RoomKind.Lookout });
					p.MaxHearths = 0;
					break;

				case StructurePurpose.Barn:
					p.Width = random.Between(5, 6);
					p.Depth = 4;
					p.Storeys = 1;
					p.Hub = RoomKind.Barn;
					if (extras > 0) p.Ground.Add(RoomKind.Storage);
					p.OpenRafters = true;
					p.WideDoor = true;
					p.RidgeAlongX = random.Chance(0.5f);
					p.MaxHearths = 0;
					break;

				case StructurePurpose.Chapel:
					p.Width = 4;
					p.Depth = random.Between(5, 6);
					p.Storeys = 1;
					p.OpenRafters = true;
					p.WideDoor = true;
					p.RidgeAlongX = false;
					p.Hub = RoomKind.Nave;
					p.Bell = true;
					p.MaxHearths = 0;
					break;

				case StructurePurpose.Longhouse:
					p.Width = random.Pick(3, 4);
					p.Depth = random.Between(6, 7);
					p.Storeys = 1;
					p.OpenRafters = true;
					p.RidgeAlongX = false;
					p.Hub = RoomKind.GreatHall;
					p.Ground.Add(RoomKind.Bedroom);
					if (extras > 0) p.Ground.Add(RoomKind.Pantry);
					p.MaxHearths = 0;
					break;

				default: // Inn
					p.Width = random.Between(6, 7);
					p.Depth = random.Between(4, 5);
					p.Storeys = 2;
					p.TurningStairs = true;
					p.Hub = RoomKind.Taproom;
					p.Ground.Add(RoomKind.Kitchen);
					if (extras > 0) p.Ground.Add(RoomKind.Pantry);
					p.Upper.Add(new List<RoomKind> { RoomKind.Bedroom, RoomKind.Bedroom, RoomKind.Bedroom });
					if (extras > 1) p.Upper[0].Add(RoomKind.Bedroom);
					p.Shape = random.Chance(0.5f) ? StructureShape.L : StructureShape.Rectangle;
					p.WingGround.Add(RoomKind.Storage);
					p.WingWidth = 3;
					break;
			}

			if (spec.Width > 0) p.Width = Math.Max(3, spec.Width);
			if (spec.Depth > 0) p.Depth = Math.Max(3, spec.Depth);
			if (spec.Storeys > 0 && !p.Tall && !p.Bell) p.Storeys = Math.Max(1, Math.Min(3, spec.Storeys));
			if (spec.Shape != StructureShape.Any && !p.Bell) p.Shape = spec.Shape;
			if (spec.Roof == RoofForm.Flat && p.Storeys > 1 && p.WingGround.Count > 0)
			{
				// Under flat roofs people live on the lower one: a wing a floor below the rest, and a door out onto it.
				if (spec.Shape == StructureShape.Any && p.Shape == StructureShape.Rectangle) p.Shape = StructureShape.L;
				p.WingStoreys = Math.Min(p.WingStoreys, p.Storeys - 1);
			}

			// A lot too small for the wish: the wings go first, then the size.
			if (attempt >= 30) p.Shape = StructureShape.Rectangle;
			if (attempt >= 20 && spec.Depth <= 0) p.Depth = Math.Max(3, p.Depth - (attempt - 10) / 10);
			p.Width = Math.Min(p.Width, maxWidth);
			p.Depth = Math.Min(p.Depth, maxDepth);
			while (p.Upper.Count < p.Storeys - 1)
			{
				p.Upper.Add(p.Upper.Count > 0 ? new List<RoomKind>(p.Upper[p.Upper.Count - 1]) : new List<RoomKind> { RoomKind.Bedroom, RoomKind.Bedroom });
			}
			if (p.Storeys > 1 && !p.Tall && !p.TurningStairs && !p.StraightStairs) p.StraightStairs = true;
			// Straight flights cannot be stacked over one another in a small house; a third floor needs the turning kind.
			if (p.Storeys + (spec.Cellar ? 1 : 0) > 2)
			{
				p.TurningStairs = true;
				p.StraightStairs = false;
			}
			if (p.Shape != StructureShape.Rectangle)
			{
				int wings = p.Shape == StructureShape.U ? 2 : 1;
				p.WingDepth = Math.Min(p.WingDepth, maxDepth - p.Depth);
				if (p.WingDepth < 2)
				{
					p.WingDepth = 2;
					p.Depth = Math.Min(p.Depth, Math.Max(3, maxDepth - 2));
				}
				if (p.Depth + p.WingDepth > maxDepth || p.Width < p.WingWidth * wings + (wings == 2 ? 1 : 0))
				{
					p.Shape = StructureShape.Rectangle;
				}
			}
			return p;
		}

		// ── The outline and its wings ──

		private bool Outline(out string why)
		{
			why = null;
			Programme p = programme;
			plan = new StructurePlan { Spec = spec, Ground = spec.Cellar && !p.Tall && !p.Bell ? 1 : 0 };
			int towerDepth = p.Bell ? 2 : 0;
			bool wings = p.Shape != StructureShape.Rectangle;
			// Wings reach forward to the street or back into the yard.
			bool forward = wings && (p.Shape == StructureShape.U ? random.Chance(0.7f) : random.Chance(0.55f));
			if (p.Shape == StructureShape.T) forward = random.Chance(0.35f);
			plan.Width = p.Width;
			plan.Depth = p.Depth + towerDepth + (wings ? p.WingDepth : 0);
			if (plan.Width * 2f + 2f * StructureMeasures.Overhang > spec.Lot.x || plan.Depth * 2f + 2f * StructureMeasures.Overhang > spec.Lot.y)
			{
				why = "the outline is larger than the lot";
				return false;
			}
			int storeys = plan.Ground + p.Storeys;
			for (int s = 0; s < storeys; s++)
			{
				plan.Storeys.Add(new StoreyPlan(plan.Width, plan.Depth));
			}

			var main = new WingPlan
			{
				X = 0,
				Z = wings && !forward ? p.WingDepth : 0,
				Width = p.Width,
				Depth = p.Depth,
				Storeys = p.Storeys,
				Tall = p.Tall,
				OpenRafters = p.OpenRafters,
				RidgeAlongX = p.RidgeAlongX,
				Roof = MainRoof(),
			};
			plan.Wings.Add(main);

			if (p.Bell)
			{
				int side = (p.Width - 2) / 2;
				plan.Wings.Add(new WingPlan
				{
					X = side, Z = p.Depth, Width = 2, Depth = 2, Storeys = 3, Tall = true, Roof = main.Roof == RoofForm.Flat ? RoofForm.Flat : RoofForm.Hip, RidgeAlongX = true, Pitch = 1f,
				});
				while (plan.Storeys.Count < plan.Ground + 3) plan.Storeys.Add(new StoreyPlan(plan.Width, plan.Depth));
			}
			else if (wings)
			{
				int z = forward ? p.Depth : 0;
				int storeysOfWing = Math.Min(p.WingStoreys, p.Storeys);
				WingPlan Wing(int x) => new WingPlan
				{
					X = x, Z = z, Width = p.WingWidth, Depth = p.WingDepth, Storeys = storeysOfWing, RidgeAlongX = false, Roof = main.Roof,
				};
				switch (p.Shape)
				{
					case StructureShape.L:
						plan.Wings.Add(Wing(random.Chance(0.5f) ? 0 : p.Width - p.WingWidth));
						break;
					case StructureShape.T:
						plan.Wings.Add(Wing((p.Width - p.WingWidth) / 2));
						break;
					case StructureShape.U:
						plan.Wings.Add(Wing(0));
						plan.Wings.Add(Wing(p.Width - p.WingWidth));
						break;
				}
				// A ridge along the street is the only one wings can run into cleanly.
				main.RidgeAlongX = true;
			}

			foreach (WingPlan wing in plan.Wings)
			{
				wing.Pitch = PitchFor(wing);
			}
			return true;
		}

		private RoofForm MainRoof()
		{
			if (spec.Roof != RoofForm.Any && (!programme.Bell || spec.Roof == RoofForm.Flat)) return spec.Roof;
			switch (spec.Purpose)
			{
				case StructurePurpose.Tower: return RoofForm.Hip;
				case StructurePurpose.Manor: return random.Chance(0.45f) ? RoofForm.Hip : RoofForm.Gable;
				case StructurePurpose.House:
				case StructurePurpose.Inn: return random.Chance(0.15f) ? RoofForm.Hip : RoofForm.Gable;
				default: return RoofForm.Gable;
			}
		}

		/// <summary>The style's pitch, eased where the ridge would leave the plot's volume or run into a taller part's eaves.</summary>
		private float PitchFor(WingPlan wing)
		{
			if (wing.Roof == RoofForm.Flat) return 0f;
			float half = (wing.RidgeAlongX ? wing.Depth : wing.Width) * StructureMeasures.Cell * 0.5f;
			if (wing.Roof == RoofForm.Hip) half = Math.Min(wing.Depth, wing.Width) * StructureMeasures.Cell * 0.5f;
			float eave = StructureMeasures.Plinth + wing.Storeys * StructureMeasures.Storey;
			float pitch = wing.Pitch > 0f ? wing.Pitch : Math.Max(0.4f, Math.Min(1.4f, spec.RoofPitch));
			// Chimney pots stand above the ridge.
			float over = spec.Chimney && programme.MaxHearths > 0 ? 0.85f : 0.35f;
			float room = StructureMeasures.MaxHeight - over - eave - (spec.Platform ? StructurePlan.PlatformHeight : 0f);
			pitch = Math.Min(pitch, room / (half + StructureMeasures.RoofThickness + 0.1f));
			foreach (WingPlan other in plan.Wings)
			{
				if (other.Storeys > wing.Storeys)
				{
					float under = StructureMeasures.Plinth + other.Storeys * StructureMeasures.Storey - 0.7f - eave;
					pitch = Math.Min(pitch, under / (half + StructureMeasures.RoofThickness));
				}
			}
			return Math.Max(0.35f, pitch);
		}

		// ── Stairs ──

		private bool Stairs(out string why)
		{
			why = null;
			WingPlan main = plan.Wings[0];
			for (int s = 0; s < plan.Ground + main.Storeys - 1; s++)
			{
				if (s == 0)
				{
					if (!FirstStair(main, out why)) return false;
				}
				else
				{
					// Every flight stands over the one below, so one tall well runs up the house.
					StairPlan below = plan.Stairs[0];
					plan.Stairs.Add(new StairPlan { Storey = s, Foot = below.Foot, Up = below.Up, Turns = below.Turns, TurnTo = below.TurnTo });
				}
			}
			return true;
		}

		private bool FirstStair(WingPlan main, out string why)
		{
			why = null;
			var options = new List<(StairPlan Stair, float Score)>();
			for (int x = main.X; x < main.X + main.Width; x++)
			{
				for (int z = main.Z; z < main.Z + main.Depth; z++)
				{
					for (int i = 0; i < 4; i++)
					{
						if (programme.StraightStairs)
						{
							Offer(new StairPlan { Foot = new PlanCell(x, z), Up = (Side)i });
						}
						if (programme.TurningStairs)
						{
							Offer(new StairPlan { Foot = new PlanCell(x, z), Up = (Side)i, Turns = true, TurnTo = StructureMath.Clockwise((Side)i) });
							Offer(new StairPlan { Foot = new PlanCell(x, z), Up = (Side)i, Turns = true, TurnTo = StructureMath.Opposite(StructureMath.Clockwise((Side)i)) });
						}
					}
				}
			}

			void Offer(StairPlan stair)
			{
				if (!main.Contains(stair.Entry.X, stair.Entry.Z) || !main.Contains(stair.Exit.X, stair.Exit.Z)) return;
				int walls = 0;
				foreach (PlanCell cell in stair.Cells)
				{
					if (!main.Contains(cell.X, cell.Z)) return;
					// Against an outside wall, away from the front, is where stairs belong.
					if (cell.X == main.X || cell.X == main.X + main.Width - 1) walls++;
					if (cell.Z == main.Z) walls++;
					if (cell.Z == main.Z + main.Depth - 1) walls -= 1;
				}
				options.Add((stair, walls + random.Value() * 2.5f));
			}

			if (options.Count == 0)
			{
				why = "no room for the stairs";
				return false;
			}
			options.Sort((a, b) => b.Score.CompareTo(a.Score));
			plan.Stairs.Add(options[random.Range(Math.Min(4, options.Count))].Stair);
			return true;
		}
	}
}
