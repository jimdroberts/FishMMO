using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Where in a great area a piece is put.</summary>
	public enum PiecePlace : byte
	{
		/// <summary>In the middle, as its landmark.</summary>
		Middle,
		/// <summary>On its cliffs.</summary>
		Wall,
		/// <summary>In the corners of its walks, where nobody has to pass.</summary>
		Corner,
		/// <summary>Anywhere on its walks: small enough to be walked over.</summary>
		Walk,
		/// <summary>Under its roof.</summary>
		Roof,
		/// <summary>In the open, from the bottom up.</summary>
		Open,
		/// <summary>In the open, in the air.</summary>
		Air,
		/// <summary>From cliff to cliff.</summary>
		Span,
	}

	/// <summary>One piece's place.</summary>
	public readonly struct PieceSpot
	{
		/// <summary>Its foot, or where it hangs from.</summary>
		public readonly Vector3 At;
		/// <summary>The other end of what goes across.</summary>
		public readonly Vector3 To;
		/// <summary>Which way it faces: out of its cliff, off its corner, towards the way in.</summary>
		public readonly Vector3 Way;
		/// <summary>How high it may be in metres, and how large it is wanted.</summary>
		public readonly float High, Wide;
		public readonly int Seed;
		internal readonly AreaSites.Wall Wall;

		internal PieceSpot(Vector3 at, Vector3 to, Vector3 way, float high, float wide, int seed, in AreaSites.Wall wall)
		{
			At = at;
			To = to;
			Way = way;
			High = high;
			Wide = wide;
			Seed = seed;
			Wall = wall;
		}

		/// <summary>Turned to where it faces, upright.</summary>
		public Quaternion Turn => Quaternion.LookRotation(new Vector3(Way.x, 0f, Way.z).sqrMagnitude > 1e-4f ? new Vector3(Way.x, 0f, Way.z) : Vector3.forward, Vector3.up);
		public Vector3 Right => Turn * Vector3.right;
		/// <summary>Whether one walks along the foot of its cliff.</summary>
		public bool Walked => Wall.Walk;
		/// <summary>How far the ground there lies over its storey.</summary>
		public float Lift => Wall.Lift;
	}

	/// <summary>
	/// One kind of thing a great area can be filled with, described by itself: where it goes, how much of it, and what it looks
	/// like. A project has as many of its own as it wants, from any assembly, and names them in its designs.
	/// </summary>
	/// <remarks>
	/// It is made from its place and the random numbers it is given, and nothing else: on every machine the same. A server only
	/// makes what stops a body, always as from afar (<see cref="WorkMesh.Far"/>), so that must not depend on what is left out there.
	/// </remarks>
	public sealed class AreaPiece
	{
		public delegate void Maker(PieceSpot spot, AreaWorks works, DungeonRandom random);
		public delegate void Lighter(PieceSpot spot, AreaWorks works, Action<Vector3, Color, float> add);

		public readonly string Name;
		public readonly PiecePlace Place;
		public readonly Maker Make;
		/// <summary>Adds the light it gives: where, its colour, how many metres it reaches.</summary>
		public Lighter Light;

		/// <summary>
		/// How likely it is at each place there is; in the open, how many there are to each cell of the area's floor plan.
		/// </summary>
		public float Share = 0.1f;
		/// <summary>How many metres two of them are apart at least.</summary>
		public float Apart = 9f;
		/// <summary>In the open: how many storeys of air it needs, and how many cells to each side of its own.</summary>
		public int Storeys = 3, Round;
		/// <summary>How high it is, metres, at the least and at the most, before its size.</summary>
		public float Least = 2f, Most = 5f;
		/// <summary>In the air: between which shares of the height there is.</summary>
		public float From = 0.25f, To = 0.8f;
		/// <summary>On cliffs: over walks, over the depth; and whether whole stretches are covered with it.</summary>
		public bool Walks = true, Depths = true, Groves;
		/// <summary>On cliffs: how many storeys high they have to be.</summary>
		public int Cliff = 1;
		/// <summary>Whether it may hang over the middle place when there is no room beside it.</summary>
		public bool Hangs;
		/// <summary>Whether any of it is of the kit's stone, wood or iron; whether any shines or is painted; whether it stops a body.</summary>
		public bool Stone = true, Shines, Stops;
		/// <summary>In the open: whether nobody is stopped by it, as it lies along an edge or hangs overhead. Anything else there stops a body as wide as its foot is.</summary>
		public bool Passes;

		public AreaPiece(string name, PiecePlace place, Maker make)
		{
			Name = name;
			Place = place;
			Make = make;
		}

		public override string ToString() => Name;
	}
}
