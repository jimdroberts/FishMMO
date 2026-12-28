using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What a structure type builds with: its settings, its style, repeatable chance, and the ways to put pieces down. All
	/// places are metres from the middle of the lot at street level, +z towards the street, in the space of the innermost
	/// <see cref="At"/>.
	/// </summary>
	public sealed partial class StructureBuild
	{
		public const float Cell = StructureMeasures.Cell, High = StructureMeasures.Storey;

		public readonly StructureBuilt Built;
		public readonly StructureSpec Spec;
		public readonly StructureType Type;
		public readonly StructureStyleData Style;

		/// <summary>Chance that falls the same way for the same seed.</summary>
		public readonly StructureRandom Random;

		/// <summary>The storey pieces belong to from here on, for the cut-away view: 0 at street level.</summary>
		public int Storey;

		private readonly int depth;

		internal StructureBuild(StructureBuilt built, StructureSpec spec, StructureType type, StructureStyleData style, int depth = 0)
		{
			Built = built;
			Spec = spec;
			Type = type;
			Style = style;
			this.depth = depth;
			Random = new StructureRandom(spec.Seed, 8009u + (uint)depth * 31u);
			// What a setting falls back to is drawn before anything else, so asking for it earlier or later changes nothing.
			if (type == null) return;
			var draws = new StructureRandom(spec.Seed, 4451u);
			foreach (StructureSetting setting in type.Settings)
			{
				float roll = draws.Value();
				if (!spec.TryGet(setting.Name, out float value) || setting.Seeded && value < setting.Min)
				{
					value = !setting.Seeded ? setting.Default : setting.Whole ? setting.Min + (float)Math.Floor(roll * (setting.Max - setting.Min + 0.9999f)) : setting.Min + (setting.Max - setting.Min) * roll;
				}
				values[setting.Name] = Math.Min(setting.Max, Math.Max(setting.Min, setting.Whole ? (float)Math.Round(value) : value));
			}
		}

		// ── Settings ──

		private readonly Dictionary<string, float> values = new Dictionary<string, float>();

		public float Number(string setting) => values.TryGetValue(setting, out float value) ? value : throw new ArgumentException($"{Type?.Id} has no setting called {setting}.");
		public int Whole(string setting) => (int)Math.Round(Number(setting));
		public bool Tick(string setting) => Number(setting) > 0.5f;

		/// <summary>The name of the choice a setting is on.</summary>
		public string Choice(string setting) => Type.Setting(setting).Choices[Whole(setting)];

		// ── Style ──

		public Facing Ground => Style.Ground;
		public Facing Upper => Style.Upper;
		public Facing Cover => Style.Roof;
		public float Pitch => Style.Pitch;

		/// <summary>What the walls of a storey are faced with.</summary>
		public Facing Walling => Storey <= 0 ? Style.Ground : Style.Upper;

		/// <summary>True when the style belongs to one of these lands.</summary>
		public bool Is(params string[] lands)
		{
			foreach (string land in lands)
			{
				if (Style.Id == land || Array.IndexOf(Style.Lands, land) >= 0) return true;
			}
			return false;
		}

		// ── A space of its own ──

		private struct Frame
		{
			public Vector3 Position;
			public float Yaw, Scale;
		}

		private Frame frame = new Frame { Scale = 1f };

		/// <summary>Ends a space opened by <see cref="At"/>.</summary>
		public readonly struct Space : IDisposable
		{
			private readonly StructureBuild build;
			private readonly Vector3 position;
			private readonly float yaw, scale;

			internal Space(StructureBuild build, Vector3 position, float yaw, float scale)
			{
				this.build = build;
				this.position = position;
				this.yaw = yaw;
				this.scale = scale;
			}

			public void Dispose() => build.frame = new Frame { Position = position, Yaw = yaw, Scale = scale };
		}

		/// <summary>
		/// Moves, turns and sizes everything that follows: <c>using (b.At(place, 90f)) { … }</c>. The yaw turns +z towards +x
		/// first, as the engine does.
		/// </summary>
		public Space At(Vector3 position, float yaw = 0f, float scale = 1f)
		{
			var before = new Space(this, frame.Position, frame.Yaw, frame.Scale);
			frame = new Frame { Position = Point(position), Yaw = frame.Yaw + yaw, Scale = frame.Scale * scale };
			return before;
		}

		public Space At(float x, float y, float z, float yaw = 0f, float scale = 1f) => At(new Vector3(x, y, z), yaw, scale);

		/// <summary>A point of the present space in the building's own.</summary>
		public Vector3 Point(Vector3 local) => frame.Position + StructureMath.Turn(local * frame.Scale, frame.Yaw);

		// ── Pieces ──

		/// <summary>Puts down one piece.</summary>
		/// <param name="part">A shared part (PieceRole) or one of a family's own enum.</param>
		/// <param name="facing">What it should be faced with; Any lets the kit choose.</param>
		/// <param name="scale">Stretch along its own axes.</param>
		public void Add(Enum part, Vector3 at, float yaw = 0f, Facing facing = Facing.Any, Vector3? scale = null)
		{
			Built.Pieces.Add(Make(part, at, yaw, facing, scale));
		}

		public void Add(Enum part, float x, float y, float z, float yaw = 0f, Facing facing = Facing.Any, Vector3? scale = null) => Add(part, new Vector3(x, y, z), yaw, facing, scale);

		private StructurePiece Make(Enum part, Vector3 at, float yaw, Facing facing, Vector3? scale)
		{
			return new StructurePiece((PieceRole)Convert.ToInt32(part), facing, Point(at), Wrap(frame.Yaw + yaw), Storey) { Scale = (scale ?? new Vector3(1f, 1f, 1f)) * frame.Scale, Variant = -1 };
		}

		private static float Wrap(float yaw)
		{
			yaw %= 360f;
			return yaw < 0f ? yaw + 360f : yaw;
		}

		/// <summary>True this often.</summary>
		public bool Chance(float probability) => Random.Chance(probability);

		// ── What moves ──

		/// <summary>A piece that goes round and round about an axis of its own: sails, a mill wheel, a weather vane.</summary>
		/// <param name="wind">True for sails: the wind turns them, no faster than that, and a calm stops them.</param>
		public void Turning(Enum part, Vector3 at, float yaw, Vector3 axis, float degreesPerSecond, Facing facing = Facing.Any, Vector3? scale = null, bool wind = false)
		{
			Built.Moving.Add(new MovingPiece { Piece = Make(part, at, yaw, facing, scale), Kind = MotionKind.Turning, Axis = axis, Speed = degreesPerSecond, Wind = wind });
		}

		/// <summary>A piece the wind moves about its pivot: a sign, a banner, a hanging lamp.</summary>
		/// <param name="degrees">How far it swings to each side.</param>
		/// <param name="axis">What it swings about, in its own space; its x axis when left out.</param>
		public void Swaying(Enum part, Vector3 at, float yaw = 0f, float degrees = 5f, Vector3? axis = null, float swingsPerSecond = 0.3f, Facing facing = Facing.Any, Vector3? scale = null)
		{
			Built.Moving.Add(new MovingPiece { Piece = Make(part, at, yaw, facing, scale), Kind = MotionKind.Swaying, Axis = axis ?? new Vector3(1f, 0f, 0f), Speed = swingsPerSecond, Angle = degrees });
		}

		/// <summary>A leaf that opens about its pivot. Doors in <see cref="Walls"/> and <see cref="Room"/> bring theirs along.</summary>
		public void Door(Enum leaf, Vector3 at, float yaw, float opens = 100f, Vector3? scale = null)
		{
			Built.Moving.Add(new MovingPiece { Piece = Make(leaf, at, yaw, Facing.Any, scale), Kind = MotionKind.Door, Axis = new Vector3(0f, 1f, 0f), Angle = opens });
		}

		// ── Marks ──

		/// <summary>A light or flame. Parts that carry one (torch, brazier, lantern) bring it by themselves.</summary>
		public void Light(MarkKind kind, Vector3 at, float size = 1f, Color32 colour = default) => Built.Marks.Add(new StructureMark(kind, Point(at), size * frame.Scale, colour));

		/// <summary>Smoke that rises from a chimney, a vent, a kiln.</summary>
		public void Smoke(Vector3 at, float size = 1f) => Light(MarkKind.Smoke, at, size);

		// ── What the check should know ──

		/// <summary>A place players must be able to walk to and back from: where the feet stand.</summary>
		public void Goal(string name, Vector3 feet, float reach = 0.6f) => Built.Goals.Add(new StructureGoal { Name = name, Point = Point(feet), Reach = reach });

		/// <summary>Where players arrive, when it is not just the front of the lot.</summary>
		public void Street(Vector3 feet) => Built.Streets.Add(Point(feet));

		/// <summary>An eye point in a room that must let in no daylight but through its openings.</summary>
		public void Closed(Vector3 eye) => Built.Closed.Add(Point(eye));

		/// <summary>Ground dug away between two corners: a cellar, a moat, a river bed. Turned frames must stand square.</summary>
		public void Lower(float x0, float z0, float x1, float z1, float metres)
		{
			Vector3 a = Point(new Vector3(x0, 0f, z0)), b = Point(new Vector3(x1, 0f, z1));
			Built.Lowered.Add(new LoweredGround { X0 = Math.Min(a.x, b.x), X1 = Math.Max(a.x, b.x), Z0 = Math.Min(a.z, b.z), Z1 = Math.Max(a.z, b.z), Depth = metres });
		}

		/// <summary>It stands in water this high.</summary>
		public void Water(float level) => Built.Water = Point(new Vector3(0f, level, 0f)).y;

		/// <summary>There is no ground under it: it swims, or hangs in the sky. Say where players come aboard with <see cref="Street"/>.</summary>
		public void Afloat() => Built.Afloat = true;

		// ── One inside another ──

		/// <summary>Builds another type here: a castle's tower, a harbour's boat. It wears this one's style.</summary>
		/// <param name="set">Changes the settings of the inner one. With a Decay of its own only that one is a ruin.</param>
		/// <param name="goals">False when nobody needs to be able to walk into it.</param>
		public void Nest(string type, Vector3 at, float yaw = 0f, float scale = 1f, Action<StructureSpec> set = null, bool goals = true)
		{
			if (depth > 4) throw new InvalidOperationException($"{type} is nested too deep.");
			StructureType inner = StructureTypes.Find(type) ?? throw new ArgumentException($"There is no structure type called {type}.");
			var spec = new StructureSpec { Type = type, Style = Style.Id, Seed = (int)(Random.Next() >> 1) };
			set?.Invoke(spec);
			if (spec.Decay > 0f)
			{
				Fallen(spec, at, yaw, scale, goals);
				return;
			}
			int goalsBefore = Built.Goals.Count, streetsBefore = Built.Streets.Count, storey = Storey;
			float? water = Built.Water;
			bool afloat = Built.Afloat;
			using (At(at, yaw, scale))
			{
				var build = new StructureBuild(Built, spec, inner, Style, depth + 1) { frame = frame, Storey = Storey };
				inner.Build(build);
			}
			// The outer one says where players come from, and what it stands in.
			Built.Streets.RemoveRange(streetsBefore, Built.Streets.Count - streetsBefore);
			if (!goals) Built.Goals.RemoveRange(goalsBefore, Built.Goals.Count - goalsBefore);
			Built.Water = water;
			Built.Afloat = afloat;
			Storey = storey;
		}

		/// <summary>
		/// A nested one that is a ruin among whole ones. What falls depends on all of it, so it is finished by itself first and
		/// what still stands is laid here.
		/// </summary>
		private void Fallen(StructureSpec spec, Vector3 at, float yaw, float scale, bool goals)
		{
			StructureBuilt ruin = StructureGenerator.Make(spec, Style);
			int storey = Storey;
			using (At(at, yaw, scale))
			{
				foreach (StructurePiece piece in ruin.Pieces)
				{
					// Its fires are out, those round it are not: a hearth would burn again here.
					if (!ruin.Cold || !Burns(piece)) Built.Pieces.Add(Laid(piece));
				}
				foreach (MovingPiece moving in ruin.Moving)
				{
					if (ruin.Cold && Burns(moving.Piece)) continue;
					MovingPiece laid = moving;
					laid.Piece = Laid(moving.Piece);
					Built.Moving.Add(laid);
				}
				for (int i = 0; i < ruin.OwnMarks; i++) Light(ruin.Marks[i].Kind, ruin.Marks[i].Position, ruin.Marks[i].Size, ruin.Marks[i].Colour);
				foreach (LoweredGround dug in ruin.Lowered) Lower(dug.X0, dug.Z0, dug.X1, dug.Z1, dug.Depth);
				if (goals) foreach (StructureGoal goal in ruin.Goals) Goal(goal.Name, goal.Point, goal.Reach);
			}
			Storey = storey;

			StructurePiece Laid(StructurePiece piece)
			{
				Storey = storey + piece.Storey;
				// Picked again with all the others: the kit at hand may have more to pick from than the built-in one.
				return Make(piece.Role, piece.Position, piece.Yaw, piece.Facing, piece.Scale);
			}
		}

		private static bool Burns(StructurePiece piece)
		{
			PieceModel model = StructureGenerator.Builtin(piece);
			return model != null && model.Marks.Exists(mark => mark.Kind != MarkKind.Magic);
		}

		/// <summary>Plans a house and builds it here, its middle on the point and its door towards +z.</summary>
		public StructurePlan House(StructureSpec spec, Vector3 at = default, float yaw = 0f)
		{
			spec = spec.Clone();
			StructurePlan plan = StructurePlanner.Plan(spec);
			int storey = Storey;
			using (At(at, yaw))
			using (At(plan.Middle * -1f + new Vector3(0f, spec.Platform ? StructurePlan.PlatformHeight : 0f, 0f)))
			{
				List<StructurePiece> pieces = StructureAssembler.Assemble(plan);
				Place(pieces, plan.Ground);
				foreach (RoomPlan room in plan.Rooms)
				{
					if (room.Kind == RoomKind.Void) continue;
					foreach (PlanCell cell in room.Cells)
					{
						if (!plan.IsFloor(room.Storey, cell)) continue;
						Vector3 c = plan.CellCentre(cell);
						if (room.Storey >= plan.Ground) Closed(new Vector3(c.x + 0.13f, plan.FloorHeight(room.Storey) + 1.65f, c.z + 0.17f));
					}
					Goal("the " + StructureValidator.Name(room.Kind), RoomMiddle(plan, room, pieces), 0.9f);
				}
				if (plan.RoofStair != null) Goal("the roof", new Vector3(0f, plan.FloorHeight(plan.Ground + 1), 0f) + plan.CellCentre(plan.RoofStair.Top), 0.9f);
				if (plan.RoofDoor != null)
				{
					PlanEdge door = plan.RoofDoor.Value;
					Goal("the roof", new Vector3(0f, plan.FloorHeight(door.Storey), 0f) + plan.CellCentre(door.Cell.Next(door.Side)), 0.9f);
				}
				if (plan.Ground > 0) Lower(-plan.Width, -plan.Depth, plan.Width, plan.Depth, StructureMeasures.Storey);
			}
			Storey = storey;
			return plan;
		}

		/// <summary>The floor cell of a room with the least standing on it, nearest its middle.</summary>
		private static Vector3 RoomMiddle(StructurePlan plan, RoomPlan room, List<StructurePiece> pieces)
		{
			Vector3 sum = Vector3.zero;
			foreach (PlanCell cell in room.Cells) sum += plan.CellCentre(cell);
			sum *= 1f / room.Cells.Count;
			Vector3 best = sum;
			float nearest = float.MaxValue;
			foreach (PlanCell cell in room.Cells)
			{
				if (!plan.IsFloor(room.Storey, cell)) continue;
				Vector3 c = plan.CellCentre(cell), gap = c - sum;
				float d = gap.x * gap.x + gap.z * gap.z;
				foreach (StructurePiece piece in pieces)
				{
					bool stands = piece.Role >= PieceRole.Hearth && piece.Role <= PieceRole.KitchenBench && piece.Role != PieceRole.Rug && piece.Role != PieceRole.Candle && piece.Storey == room.Storey;
					if (stands && Math.Abs(piece.Position.x - c.x) < 1.1f && Math.Abs(piece.Position.z - c.z) < 1.1f) d += 40f;
				}
				if (d >= nearest) continue;
				nearest = d;
				best = c;
			}
			return new Vector3(best.x, plan.FloorHeight(room.Storey), best.z);
		}

		/// <summary>Takes over pieces made in the present space; door leaves become doors and signs sway.</summary>
		private void Place(List<StructurePiece> pieces, int ground)
		{
			int storey = Storey;
			foreach (StructurePiece piece in pieces)
			{
				Storey = storey + piece.Storey - ground;
				StructurePiece placed = Make(piece.Role, piece.Position, piece.Yaw, piece.Facing, piece.Scale);
				if (StructureProbe.IsDoorLeaf(piece.Role))
				{
					Built.Moving.Add(new MovingPiece { Piece = placed, Kind = MotionKind.Door, Axis = new Vector3(0f, 1f, 0f), Angle = 100f });
				}
				else Built.Pieces.Add(placed);
			}
			Storey = storey;
		}
	}
}
