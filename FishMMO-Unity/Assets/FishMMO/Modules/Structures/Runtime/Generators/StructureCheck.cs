using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a building costs to draw close by.</summary>
	public struct StructureCost
	{
		public int Pieces, Kinds, Triangles, Surfaces, Lights;

		public override string ToString() => $"{Pieces} pieces of {Kinds} kinds, {Triangles} triangles, {Surfaces} materials, {Lights} lights";
	}

	/// <summary>
	/// Judges a finished building of any type the way a player finds its faults: whether it fits its ground, whether a body
	/// can walk to every goal and back, whether anything hangs in the air, stands twice or gapes, whether a closed room lets
	/// daylight in, and what it costs.
	/// </summary>
	public static class StructureCheck
	{
		/// <param name="models">The nearest level's geometry of a piece; null for one that has none.</param>
		/// <param name="daylight">False skips the slowest look.</param>
		public static StructureReport Run(StructureBuilt built, Func<StructurePiece, PieceModel> models, bool daylight = true)
		{
			var report = new StructureReport();
			var pieces = new List<StructurePiece>(built.Everything());
			if (pieces.Count == 0)
			{
				report.Say("There is nothing here.");
				return report;
			}
			foreach (StructurePiece piece in pieces)
			{
				if (models(piece) == null) report.Say($"No kit has a part {Name(piece.Role)}.", piece.Position);
			}
			var probe = new StructureProbe(pieces, models, (x, z) => Land(built, x, z), built.Pieces.Count);
			Size(built, probe, report);
			Walk(built, probe, report);
			foreach (int i in probe.Hanging(at => Anchor(built, at)))
			{
				StructureProbe.Bounds(models(pieces[i]), pieces[i], out Vector3 low, out Vector3 high);
				report.Say($"A piece hangs in the air: {Name(pieces[i].Role)}.", (low + high) * 0.5f);
			}
			Twice(pieces, report);
			Joints(built, models, report);
			if (daylight && built.Spec.Decay <= 0f)
			{
				probe.Daylight(built.Closed, (i, holes, worst) => report.Say($"Daylight comes through a gap at a closed room ({holes} of 180 looks from {built.Closed[i].x:0.0}, {built.Closed[i].y:0.0}, {built.Closed[i].z:0.0}).", worst));
			}
			Cost(built, models, report);
			return report;
		}

		/// <summary>A part's name in its own family's words.</summary>
		public static string Name(PieceRole role)
		{
			int number = (int)role % BuiltinPiece.Broken;
			string broken = (int)role >= BuiltinPiece.Broken ? "broken " : "";
			foreach (BuiltinPiece piece in BuiltinPieces.All)
			{
				if ((int)piece.Role == number) return broken + (number < 200 ? ((PieceRole)number).ToString() : piece.Name);
			}
			return broken + (PieceRole)number;
		}

		// ── Ground ──

		/// <summary>Bare ground, where there is any to stand on: not on water and not in the sky.</summary>
		internal static float Land(StructureBuilt built, float x, float z)
		{
			if (built.Afloat) return float.NegativeInfinity;
			float ground = 0f;
			foreach (LoweredGround low in built.Lowered)
			{
				if (low.Covers(x, z)) ground = Math.Min(ground, -low.Depth);
			}
			// Nobody walks on the bottom of anything deeper than their knees.
			return built.Water != null && ground < built.Water.Value - 0.5f ? float.NegativeInfinity : ground;
		}

		/// <summary>What reaches down to this height stands, or swims, by itself.</summary>
		internal static float Anchor(StructureBuilt built, Vector3 at)
		{
			if (built.Afloat) return built.Water ?? float.PositiveInfinity;
			float ground = 0f;
			foreach (LoweredGround low in built.Lowered)
			{
				if (low.Covers(at.x, at.z)) ground = Math.Min(ground, -low.Depth);
			}
			return built.Water != null && built.Water.Value > ground ? built.Water.Value : ground;
		}

		private static void Size(StructureBuilt built, StructureProbe probe, StructureReport report)
		{
			probe.Size(out Vector3 low, out Vector3 high);
			report.Low = low;
			report.High = high;
			if (high.y > built.Height + 0.01f) report.Say($"It is {high.y:0.0} m tall; {built.Height:0.#} m are allowed.");
			float wide = high.x - low.x, deep = high.z - low.z;
			if (wide > built.Lot.x + 0.01f || deep > built.Lot.y + 0.01f) report.Say($"It takes {wide:0.0} × {deep:0.0} m; its ground is {built.Lot.x:0.#} × {built.Lot.y:0.#} m.");
		}

		// ── Walking ──

		private static void Walk(StructureBuilt built, StructureProbe probe, StructureReport report)
		{
			if (built.Type != null && built.Type.Walkable && built.Goals.Count == 0 && built.Spec.Decay <= 0f) report.Say("Players should be able to walk in, but the build names no goal.");
			if (built.Goals.Count == 0) return;
			Tour(built, probe, report.Low, report.High);
			foreach (StructureProbe.Spot spot in probe.Walked) report.Walked.Add(spot.At);
			if (probe.Walked.Count == 0)
			{
				report.Say("There is no way in from the street.", built.Streets.Count > 0 ? built.Streets[0] : (Vector3?)null);
				return;
			}
			foreach (StructureGoal goal in built.Goals)
			{
				report.Rooms++;
				int reached = probe.Reached(goal.Point, goal.Reach > 0f ? goal.Reach : 0.6f);
				if (reached == 2)
				{
					if (Stuck(probe, goal, report)) continue;
					report.RoomsReached++;
				}
				else report.Say(reached == 0 ? $"Nobody can walk to {goal.Name}." : $"Nobody can walk back from {goal.Name}.", goal.Point + new Vector3(0f, 1.2f, 0f));
			}
			// What is left of a ruin sticks out anyhow.
			if (built.Spec.Decay > 0f) return;
			var told = new HashSet<PieceRole>();
			probe.Ghosts((i, at) =>
			{
				if (told.Add(built.Pieces[i].Role)) report.Say($"A player walks right through something that looks solid: {Name(built.Pieces[i].Role)}, at {at.x:0.00}, {at.y:0.00}, {at.z:0.00}.", at);
			});
		}

		/// <summary>Walks to a goal and back in a player's own body, the usual one and the largest, the one
		/// along the tightest way, the other keeping to the open floor where there is any.</summary>
		internal static bool Stuck(StructureProbe probe, StructureGoal goal, StructureReport report)
		{
			var way = new List<Vector3>();
			var home = new List<Vector3>();
			for (int i = 0; i < StructureMotor.Bodies.Length; i++)
			{
				probe.Way(goal.Point, goal.Reach > 0f ? goal.Reach : 0.6f, 0.3f, way, i > 0);
				if (way.Count == 0) return false;
				home.Clear();
				home.AddRange(way);
				home.Reverse();
				string who = i == 0 ? "A player" : "The tallest player";
				probe.Motor.Place(StructureMotor.Bodies[i], way[0]);
				bool arrived = probe.Motor.Go(way, out _);
				if (arrived && probe.Motor.Go(home, out _)) continue;
				Vector3 at = probe.Motor.At;
				report?.Say($"{who} gets stuck on the way {(arrived ? "back from" : "to")} {goal.Name}, at {at.x:0.00}, {at.y:0.00}, {at.z:0.00}.", at + new Vector3(0f, 1f, 0f));
				return true;
			}
			return false;
		}

		/// <summary>Sends the body round from where players arrive.</summary>
		internal static void Tour(StructureBuilt built, StructureProbe probe, Vector3 low, Vector3 high)
		{
			const float margin = 1.5f;
			var from = new List<Vector3>(built.Streets);
			if (from.Count == 0)
			{
				// Anywhere along the front, outside everything.
				for (float x = low.x; x <= high.x; x += StructureProbe.Step * 2f) from.Add(new Vector3(x, 0f, high.z + 1f));
			}
			float x0 = low.x, x1 = high.x, z0 = low.z, z1 = high.z;
			foreach (Vector3 street in from)
			{
				x0 = Math.Min(x0, street.x);
				x1 = Math.Max(x1, street.x);
				z0 = Math.Min(z0, street.z);
				z1 = Math.Max(z1, street.z);
			}
			probe.Walk(from, x0 - margin, z0 - margin, x1 + margin, z1 + margin);
		}

		// ── How pieces stand to one another ──

		private static void Twice(List<StructurePiece> pieces, StructureReport report)
		{
			var seen = new HashSet<(int, int, int, int, int)>();
			foreach (StructurePiece piece in pieces)
			{
				var key = ((int)piece.Role, (int)Math.Round(piece.Position.x * 50f), (int)Math.Round(piece.Position.y * 50f), (int)Math.Round(piece.Position.z * 50f), (int)Math.Round(piece.Yaw));
				if (!seen.Add(key)) report.Say($"Two of the same stand in one place: {Name(piece.Role)}.", piece.Position);
			}
		}

		/// <summary>
		/// Parts of one kind that are made to join, standing in line, have to meet: a gap a finger wide between two walls is
		/// a mistake in the measures.
		/// </summary>
		private static void Joints(StructureBuilt built, Func<StructurePiece, PieceModel> models, StructureReport report)
		{
			var lines = new Dictionary<(int, int, int, int, int), List<(float From, float To, StructurePiece Piece)>>();
			foreach (StructurePiece piece in built.Pieces)
			{
				PieceModel model = models(piece);
				if (model == null || model.Empty || !JoinsAlong(piece.Role)) continue;
				model.Extent(out Vector3 low, out Vector3 high);
				Vector3 own = StructureMath.Turn(piece.Position, -piece.Yaw);
				var key = ((int)piece.Role, (int)Math.Round(piece.Yaw * 10f), (int)Math.Round(own.y * 50f), (int)Math.Round(own.z * 50f), 0);
				if (!lines.TryGetValue(key, out var line)) lines[key] = line = new List<(float, float, StructurePiece)>();
				line.Add((own.x + low.x * piece.Scale.x, own.x + high.x * piece.Scale.x, piece));
			}
			foreach (var line in lines.Values)
			{
				line.Sort((a, b) => a.From.CompareTo(b.From));
				for (int i = 1; i < line.Count; i++)
				{
					float gap = line[i].From - line[i - 1].To;
					if (gap > 0.011f && gap < 0.25f) report.Say($"Two pieces in line do not meet: {Name(line[i].Piece.Role)}, {gap * 100f:0} cm apart.", line[i].Piece.Position);
				}
			}
		}

		private static bool JoinsAlong(PieceRole role)
		{
			switch (role)
			{
				case PieceRole.Wall:
				case PieceRole.Foundation:
				case PieceRole.Parapet:
				case PieceRole.Battlement:
				case PieceRole.Coping: return true;
				default: return (int)role >= 200 && BuiltinKit.Instance.Joins(role);
			}
		}

		// ── What it costs ──

		private static void Cost(StructureBuilt built, Func<StructurePiece, PieceModel> models, StructureReport report)
		{
			StructureCost cost = Price(built, models);
			report.Cost = cost;
			if (built.Type == null) return;
			// A broken edge has more faces than a straight one.
			int allowed = built.Cold ? built.Type.Triangles * 6 / 5 : built.Type.Triangles;
			if (cost.Triangles > allowed) report.Say($"It has {cost.Triangles} triangles close by; {allowed} are allowed.");
			if (cost.Surfaces > built.Type.Surfaces) report.Say($"It wears {cost.Surfaces} materials; {built.Type.Surfaces} are allowed.");
		}

		public static StructureCost Price(StructureBuilt built, Func<StructurePiece, PieceModel> models)
		{
			var kinds = new HashSet<(PieceRole, int)>();
			var surfaces = new HashSet<Surface>();
			var cost = new StructureCost { Lights = built.Marks.Count };
			foreach (StructurePiece piece in built.Everything())
			{
				PieceModel model = models(piece);
				if (model == null) continue;
				cost.Pieces++;
				cost.Triangles += model.TriangleCount;
				kinds.Add((piece.Role, piece.Variant));
				foreach (KeyValuePair<Surface, MeshPart> part in model.Parts)
				{
					if (part.Value.Triangles.Count > 0) surfaces.Add(built.Style != null ? built.Style.Wear(part.Key) : part.Key);
				}
			}
			cost.Kinds = kinds.Count;
			cost.Surfaces = surfaces.Count;
			return cost;
		}
	}
}
