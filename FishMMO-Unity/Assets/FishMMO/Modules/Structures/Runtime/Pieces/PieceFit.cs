using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Compares a part somebody made with the built-in part of the same place: the same size and pivot, the edges that meet
	/// its neighbours within a centimetre, doorways as clear, and the same height to walk on.
	/// </summary>
	public static class PieceFit
	{
		/// <summary>How far an edge that meets a neighbour may be off, metres.</summary>
		public const float Join = 0.01f;

		/// <summary>True for parts that close against others; the rest only have to be about as big.</summary>
		public static bool Closes(BuiltinPiece slot)
		{
			int role = (int)slot.Role % BuiltinPiece.Broken;
			if (slot.Joins) return true;
			return role >= (int)PieceRole.Foundation && role <= (int)PieceRole.LandingSolid && role != (int)PieceRole.Rail || role >= (int)PieceRole.RoofSlope && role <= (int)PieceRole.GableWindow
				|| role == (int)PieceRole.ChimneyBase || role == (int)PieceRole.ChimneyShaft || role >= (int)PieceRole.RoundWall && role <= (int)PieceRole.Coping || role == (int)PieceRole.RoundFloorCore;
		}

		/// <summary>Judges a part for a role by whichever built-in part of that role it comes nearest to.</summary>
		public static List<string> Check(PieceModel made, PieceRole role)
		{
			List<string> best = null;
			foreach (BuiltinPiece slot in BuiltinPieces.All)
			{
				if (slot.Role != role) continue;
				List<string> wrong = Check(made, slot);
				if (best == null || wrong.Count < best.Count) best = wrong;
				if (best.Count == 0) break;
			}
			return best ?? new List<string>();
		}

		/// <summary>What is wrong with a part, in plain sentences; empty when it fits.</summary>
		/// <param name="made">The part to judge: its faces and solids about its own pivot.</param>
		public static List<string> Check(PieceModel made, BuiltinPiece slot)
		{
			var wrong = new List<string>();
			PieceModel model = slot.Make(0);
			if (made.Empty)
			{
				wrong.Add("There is nothing to see: no mesh.");
				return wrong;
			}
			bool closes = Closes(slot);
			made.Extent(out Vector3 low, out Vector3 high);
			model.Extent(out Vector3 wantLow, out Vector3 wantHigh);
			for (int axis = 0; axis < 3; axis++)
			{
				float size = wantHigh[axis] - wantLow[axis];
				float loose = closes ? Math.Max(0.25f, size * 0.12f) : Math.Max(0.2f, size * 0.35f);
				string way = axis == 0 ? "wide" : axis == 1 ? "high" : "deep";
				float has = high[axis] - low[axis];
				if (has < size - 2f * loose || has > size + 2f * loose) wrong.Add($"It is {has:0.00} m {way}; the place is {size:0.00} m.");
				else if (Math.Abs(low[axis] - wantLow[axis]) > loose || Math.Abs(high[axis] - wantHigh[axis]) > loose)
				{
					wrong.Add($"Its pivot is off: along {(axis == 0 ? "x" : axis == 1 ? "y" : "z")} it reaches from {low[axis]:0.00} to {high[axis]:0.00} m, and should from {wantLow[axis]:0.00} to {wantHigh[axis]:0.00}.");
				}
			}
			if (closes) Edges(made, model, wrong);
			Openings(made, model, wrong);
			Walked(made, model, closes, wrong);
			int allowed = Math.Max(1500, model.TriangleCount * 4);
			if (made.TriangleCount > allowed) wrong.Add($"It has {made.TriangleCount} triangles; {allowed} are plenty here.");
			return wrong;
		}

		/// <summary>
		/// Where the built-in part ends in an open cut (the ends of a wall, the sides of a floor), the made one has to reach
		/// the same plane, over the same length, and must not run on into its neighbour. How thick it is there is its own
		/// business: posts cover the joints.
		/// </summary>
		private static void Edges(PieceModel made, PieceModel model, List<string> wrong)
		{
			model.Extent(out Vector3 wantLow, out Vector3 wantHigh);
			made.Extent(out Vector3 low, out Vector3 high);
			Vector3 size = wantHigh - wantLow;
			for (int axis = 0; axis < 3; axis++)
			{
				// Across its thin side a part meets nobody.
				if (size[axis] <= Math.Min(size[(axis + 1) % 3], size[(axis + 2) % 3])) continue;
				for (int end = 0; end < 2; end++)
				{
					float at = end == 0 ? wantLow[axis] : wantHigh[axis];
					if (!Cut(model, axis, at, Join, out Vector2 a, out Vector2 b, out bool open) || !open) continue;
					int u = (axis + 1) % 3, v = (axis + 2) % 3;
					// A cut through most of the part, not the tip of a sill.
					if (b.x - a.x < 0.6f * (wantHigh[u] - wantLow[u]) || b.y - a.y < 0.6f * (wantHigh[v] - wantLow[v])) continue;
					string side = axis == 0 ? end == 0 ? "left" : "right" : axis == 1 ? end == 0 ? "lower" : "upper" : end == 0 ? "back" : "front";
					float past = end == 0 ? wantLow[axis] - low[axis] : high[axis] - wantHigh[axis];
					if (past < -Join)
					{
						wrong.Add($"Its {side} edge stops {-past * 100f:0.#} cm short of the next part.");
						continue;
					}
					if (past > 0.06f) wrong.Add($"Its {side} edge stands {past * 100f:0.#} cm into the next part.");
					if (!Cut(made, axis, at, past > 0f ? past + Join : Join, out Vector2 c, out Vector2 d, out _)) continue;
					bool longer = b.x - a.x > b.y - a.y;
					float missing = longer ? Math.Max(c.x - a.x, b.x - d.x) : Math.Max(c.y - a.y, b.y - d.y);
					if (missing > 0.08f) wrong.Add($"Its {side} edge leaves {missing * 100f:0.#} cm open.");
				}
			}
		}

		/// <summary>The outline of what lies on a plane, and whether the part is open there: faces end on it and none closes it.</summary>
		private static bool Cut(PieceModel model, int axis, float at, float near, out Vector2 low, out Vector2 high, out bool open)
		{
			low = new Vector2(1e9f, 1e9f);
			high = new Vector2(-1e9f, -1e9f);
			float closed = 0f;
			foreach (MeshPart part in model.Parts.Values)
			{
				for (int t = 0; t < part.Triangles.Count; t += 3)
				{
					int on = 0;
					Vector3 a = part.Positions[part.Triangles[t]], b = part.Positions[part.Triangles[t + 1]], c = part.Positions[part.Triangles[t + 2]];
					foreach (Vector3 p in new[] { a, b, c })
					{
						if (Math.Abs(p[axis] - at) > near) continue;
						on++;
						var q = new Vector2(p[(axis + 1) % 3], p[(axis + 2) % 3]);
						low = new Vector2(Math.Min(low.x, q.x), Math.Min(low.y, q.y));
						high = new Vector2(Math.Max(high.x, q.x), Math.Max(high.y, q.y));
					}
					if (on == 3) closed += StructureMath.Length(Vector3.Cross(b - a, c - a)) * 0.5f;
				}
			}
			bool any = high.x >= low.x;
			float area = any ? (high.x - low.x) * (high.y - low.y) : 0f;
			open = any && area > 0.02f && closed < area * 0.5f;
			return any;
		}

		private static void Openings(PieceModel made, PieceModel model, List<string> wrong)
		{
			foreach (SolidBox opening in model.Openings)
			{
				Rotation turn = opening.Turn;
				Vector3 half = opening.Size * 0.5f;
				bool blocked = false;
				for (float x = -half.x + 0.06f; x <= half.x - 0.05f && !blocked; x += 0.1f)
				{
					for (float y = -half.y + 0.28f; y <= half.y - 0.05f && !blocked; y += 0.1f)
					{
						for (float z = -0.4f; z <= 0.41f && !blocked; z += 0.1f)
						{
							Vector3 p = opening.Centre + turn.Apply(new Vector3(x, y, z));
							// What stands in the built-in one's way too, such as a wall beside a slanted reveal, is not held against it.
							blocked = Inside(made, p) && !Inside(model, p);
						}
					}
				}
				if (blocked) wrong.Add($"Something solid stands in its opening of {opening.Size.x:0.00} × {opening.Size.y:0.00} m.");
			}
		}

		private static bool Inside(PieceModel model, Vector3 p)
		{
			foreach (SolidBox box in model.Solids)
			{
				Vector3 q = box.Turn.Undo(p - box.Centre), h = box.Size * 0.5f;
				if (Math.Abs(q.x) < h.x && Math.Abs(q.y) < h.y && Math.Abs(q.z) < h.z) return true;
			}
			return false;
		}

		/// <summary>Whoever walks over the built-in part has to walk over this one at the same height.</summary>
		private static void Walked(PieceModel made, PieceModel model, bool closes, List<string> wrong)
		{
			if (model.Solids.Count == 0) return;
			if (made.Solids.Count == 0)
			{
				wrong.Add("It has no collider; players would walk through it.");
				return;
			}
			if (!closes) return;
			var there = new StructurePiece(PieceRole.None, Facing.Any, Vector3.zero, 0f, 0);
			var pieces = new[] { there };
			var a = new StructureProbe(pieces, _ => model, (x, z) => float.NegativeInfinity);
			var b = new StructureProbe(pieces, _ => made, (x, z) => float.NegativeInfinity);
			model.Extent(out Vector3 low, out Vector3 high);
			float worst = 0f;
			for (float x = low.x + 0.1f; x < high.x; x += 0.2f)
			{
				for (float z = low.z + 0.1f; z < high.z; z += 0.2f)
				{
					float want = a.Ground(x, z, high.y + 1f), has = b.Ground(x, z, high.y + 1f);
					// Only what somebody walks on: not the top of a wall.
					if (float.IsNegativeInfinity(want) || want > low.y + 0.1f && high.y - low.y > 1.2f && want > high.y - 0.05f && high.z - low.z < 1.2f) continue;
					worst = Math.Max(worst, float.IsNegativeInfinity(has) ? 9f : Math.Abs(want - has));
				}
			}
			if (worst > 5f) wrong.Add("There is a hole in its colliders where players walk.");
			else if (worst > 0.03f) wrong.Add($"Players would stand {worst * 100f:0} cm off the height of what is next to it.");
		}
	}
}
