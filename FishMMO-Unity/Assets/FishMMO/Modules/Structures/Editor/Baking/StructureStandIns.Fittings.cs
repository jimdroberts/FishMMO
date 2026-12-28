using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.WorldDesign;
using KitDoor = FishMMO.Shared.WorldDesign.StructureDoor;
using KitPart = FishMMO.Shared.WorldDesign.StructurePiece;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>What a site is told of a stand-in: its doors, its rooms and what burns in it.</summary>
	public sealed partial class StructureStandIns
	{
		private struct Laid
		{
			public StructureSpec Spec;
			public KitPart Piece;
		}

		/// <summary>The prefabs handed out, and what each was built from.</summary>
		private readonly Dictionary<GameObject, Laid> laid = new Dictionary<GameObject, Laid>();
		private readonly Dictionary<GameObject, StructureFittings> fitted = new Dictionary<GameObject, StructureFittings>();

		public bool TryFittings(GameObject prefab, out StructureFittings fittings)
		{
			fittings = null;
			if (prefab == null || !laid.TryGetValue(prefab, out Laid known)) return false;
			if (!fitted.TryGetValue(prefab, out fittings)) fitted.Add(prefab, fittings = Fittings(known.Spec, known.Piece));
			return true;
		}

		/// <summary>Reads the doors, rooms and fires out of a structure, in the pose its prefab has.</summary>
		internal static StructureFittings Fittings(StructureSpec spec, KitPart stoodFor)
		{
			StructureBuilt built = StructureGenerator.Make(spec);
			Turn(built);
			Bounds size = StructureLayout.Measure(built, StructureGenerator.Builtin);
			var centre = new Vector3(size.center.x, 0f, size.center.z);
			var fittings = new StructureFittings { Building = stoodFor.Id, Furnished = true };

			var doors = new List<KitDoor>();
			foreach (MovingPiece moving in built.Moving)
			{
				PieceModel leaf = StructureGenerator.Builtin(moving.Piece);
				if (moving.Kind == MotionKind.Door && leaf != null) doors.Add(DoorOf(moving, leaf, centre));
			}
			fittings.Doors = doors;

			var emitters = new List<(Vector3, SceneEmitterKind)>();
			foreach (SceneEmitter light in StructureLights.Of(built, centre, StructureGenerator.Builtin))
			{
				emitters.Add((light.Position, light.Kind));
				if (light.Kind == SceneEmitterKind.Glow && fittings.Glow == null) fittings.Glow = SceneGlow.HueOf(light.Seed);
			}
			fittings.Emitters = emitters;

			StructureRoomKind kind = StructureRoomKind.Dwelling;
			for (int variant = 0; variant < stoodFor.Variants; variant++)
			{
				IReadOnlyList<StructureRoom> older = StructurePieces.RoomsOf(stoodFor, variant);
				if (older.Count == 0) continue;
				kind = older[0].Kind;
				break;
			}
			fittings.Rooms = RoomsOf(built, size, kind);
			return fittings;
		}

		/// <summary>A leaf of ours hangs by its pivot and lies along its x; the site wants the hinge, the way across and the way in.</summary>
		private static KitDoor DoorOf(in MovingPiece moving, PieceModel leaf, Vector3 centre)
		{
			leaf.Extent(out Vector3 low, out Vector3 high);
			float side = high.x > -low.x ? 1f : -1f, turn = moving.Piece.Yaw;
			// A turn to the right takes what lies along +x towards −z.
			float swings = -side * Math.Sign(moving.Angle == 0f ? 1f : moving.Angle);
			float wide = Math.Max(high.x, -low.x) * Math.Abs(moving.Piece.Scale.x), tall = (high.y - low.y) * Math.Abs(moving.Piece.Scale.y);
			return new KitDoor
			{
				Hinge = moving.Piece.ToBuilding(new Vector3(0f, low.y, (low.z + high.z) * 0.5f)) - centre,
				Across = StructureMath.Turn(new Vector3(side * Math.Sign(moving.Piece.Scale.x), 0f, 0f), turn),
				Inward = StructureMath.Turn(new Vector3(0f, 0f, swings), turn),
				Width = wide,
				Height = tall,
				Kind = wide > 1.2f ? StructureDoorKind.Studded : StructureDoorKind.Planks,
				Motion = StructureDoorMotion.Swing,
			};
		}

		/// <summary>
		/// A box for every closed room, measured from the point in it the builder names: as far as the walls, the floor and the
		/// ceiling are, and never past the building. A chair is in the way of one look or two, so the middle one of five counts;
		/// a shut door is a wall.
		/// </summary>
		private static List<StructureRoom> RoomsOf(StructureBuilt built, Bounds size, StructureRoomKind kind)
		{
			var centre = new Vector3(size.center.x, 0f, size.center.z);
			var rooms = new List<StructureRoom>();
			if (built.Closed.Count == 0) return rooms;
			var soup = new TriangleSoup();
			for (int i = 0; i < built.Pieces.Count; i++)
			{
				PieceModel model = StructureGenerator.Builtin(built.Pieces[i]);
				if (model != null) soup.Add(model, built.Pieces[i], i);
			}
			for (int i = 0; i < built.Moving.Count; i++)
			{
				PieceModel leaf = StructureGenerator.Builtin(built.Moving[i].Piece);
				if (leaf != null) soup.Add(leaf, built.Moving[i].Piece, built.Pieces.Count + i);
			}
			float[] looks = new float[5];
			float Far(Vector3 eye, Vector3 way, float limit)
			{
				Vector3 aside = way.y != 0f ? new Vector3(1f, 0f, 0f) : new Vector3(-way.z, 0f, way.x);
				for (int i = 0; i < looks.Length; i++) soup.Cast(eye + aside * ((i - 2) * 0.27f), way, limit, false, out looks[i]);
				Array.Sort(looks);
				return looks[2];
			}
			foreach (Vector3 eye in built.Closed)
			{
				const float limit = 15f;
				float right = Far(eye, new Vector3(1f, 0f, 0f), Mathf.Min(limit, size.max.x - eye.x)), left = Far(eye, new Vector3(-1f, 0f, 0f), Mathf.Min(limit, eye.x - size.min.x));
				float back = Far(eye, new Vector3(0f, 0f, 1f), Mathf.Min(limit, size.max.z - eye.z)), front = Far(eye, new Vector3(0f, 0f, -1f), Mathf.Min(limit, eye.z - size.min.z));
				float down = Far(eye, new Vector3(0f, -1f, 0f), 3f), up = Far(eye, new Vector3(0f, 1f, 0f), limit);
				var room = new StructureRoom
				{
					Centre = new Vector3(eye.x + (right - left) * 0.5f, eye.y - down, eye.z + (back - front) * 0.5f) - centre,
					Size = new Vector2(right + left, back + front),
					Height = up + down,
					Kind = kind,
				};
				if (room.Size.x > 1f && room.Size.y > 1f && room.Height > 1.8f) rooms.Add(room);
			}
			return rooms;
		}
	}
}
