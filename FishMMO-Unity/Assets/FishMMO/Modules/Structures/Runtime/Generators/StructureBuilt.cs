using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>How something that is not fixed moves.</summary>
	public enum MotionKind : byte
	{
		/// <summary>Round and round: sails, wheels, vanes.</summary>
		Turning = 0,
		/// <summary>To and fro: signs, banners, lanterns, a ship's bell.</summary>
		Swaying = 1,
		/// <summary>Opens and shuts when somebody uses it.</summary>
		Door = 2,
	}

	/// <summary>A piece that moves about its pivot. It is drawn by itself, not joined to the others.</summary>
	[Serializable]
	public struct MovingPiece
	{
		public StructurePiece Piece;
		public MotionKind Kind;

		/// <summary>The axis it moves about, in the piece's own space.</summary>
		public Vector3 Axis;

		/// <summary>Degrees a second when turning; swings a second when swaying.</summary>
		public float Speed;

		/// <summary>How far it swings or opens, degrees.</summary>
		public float Angle;

		/// <summary>True for sails: the wind turns them, no faster than <see cref="Speed"/>, and stops them in a calm.</summary>
		public bool Wind;
	}

	/// <summary>A place a player has to be able to walk to.</summary>
	public struct StructureGoal
	{
		public string Name;

		/// <summary>Where the feet stand.</summary>
		public Vector3 Point;

		/// <summary>How near is near enough, metres; 0 is an arm's length.</summary>
		public float Reach;
	}

	/// <summary>A stretch of ground that lies lower than the lot: a cellar, a moat, the river under a bridge.</summary>
	public struct LoweredGround
	{
		public float X0, Z0, X1, Z1;
		public float Depth;

		public bool Covers(float x, float z) => x > X0 && x < X1 && z > Z0 && z < Z1;
	}

	/// <summary>A finished building: pieces, what moves, what burns, and what a check needs to judge it.</summary>
	public sealed class StructureBuilt
	{
		public StructureSpec Spec;

		/// <summary>Null when a house was planned straight from the spec.</summary>
		public StructureType Type;

		public StructureStyleData Style;
		public StructurePalette Palette;
		public readonly List<StructurePiece> Pieces = new List<StructurePiece>();
		public readonly List<MovingPiece> Moving = new List<MovingPiece>();

		/// <summary>Flames, lamps and smoke, in the building's space: the build's own and those its parts bring.</summary>
		public readonly List<StructureMark> Marks = new List<StructureMark>();

		/// <summary>How many of <see cref="Marks"/>, from the first, are the build's own; the rest came with the parts.</summary>
		public int OwnMarks;

		public readonly List<StructureGoal> Goals = new List<StructureGoal>();

		/// <summary>Where players come from: feet on the ground or on a quay. Empty is anywhere at the front of the lot.</summary>
		public readonly List<Vector3> Streets = new List<Vector3>();

		/// <summary>Eye points inside rooms that must let no daylight in but through openings.</summary>
		public readonly List<Vector3> Closed = new List<Vector3>();

		public readonly List<LoweredGround> Lowered = new List<LoweredGround>();

		/// <summary>The height of the water it stands in, when it does.</summary>
		public float? Water;

		/// <summary>Nobody lives here to light a fire: lamps and hearths are out. Magic burns on.</summary>
		public bool Cold;

		/// <summary>True when there is no ground under it at all: ships at sea, things in the sky.</summary>
		public bool Afloat;

		/// <summary>The plan of the house it is, when it is just one.</summary>
		public StructurePlan Plan;

		/// <summary>The middle of the ground it takes, metres from its origin.</summary>
		public Vector3 Middle;

		/// <summary>The ground it may take and how high it may reach.</summary>
		public Vector2 Lot;
		public float Height;

		/// <summary>Every piece, the moving ones too.</summary>
		public IEnumerable<StructurePiece> Everything()
		{
			foreach (StructurePiece piece in Pieces) yield return piece;
			foreach (MovingPiece moving in Moving) yield return moving.Piece;
		}
	}
}
