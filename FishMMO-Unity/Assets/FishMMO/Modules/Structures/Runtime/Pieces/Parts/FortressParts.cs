using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Fortress family, 200 to 259. Numbers are stored in designs: append, never renumber.</summary>
	/// <remarks>Walls and towers of castles come from the families of those names; here is what fills and defends them.</remarks>
	public enum FortressPart
	{
		// ── Ways in ──

		/// <summary>A lattice 3 m wide and 3.5 m high, its spikes at the pivot when it is down.</summary>
		Portcullis = 200,
		GrooveGate = 201,
		Windlass = 202,

		/// <summary>Hinged at the pivot, 5 m out towards +z, 3.4 m wide, its top at the pivot's height.</summary>
		DrawbridgeDeck = 203,

		/// <summary>From the outer end of the deck to the wall 4.4 m over its hinge.</summary>
		DrawbridgeChain = 204,
		Brattice = 205,

		// ── Earth and brick ──

		/// <summary>A twelfth of a mound: level to 8 m from the middle, 4.8 m high, 14 m out at its foot.</summary>
		MotteSide = 206,

		/// <summary>The sloping face of an earth rampart, 2 m of it: the parapet's line at z = 0, the foot at z = 0.8.</summary>
		ScarpWall = 207,
		ScarpQuoin = 208,
		SentryBox = 209,

		// ── Engines ──
		TrebuchetFrame = 210,
		TrebuchetArm = 211,
		Ballista = 212,
		Mangonel = 213,
		RamShed = 214,
		RamLog = 215,
		SiegeWheel = 216,
		HidePanel = 217,
		SiegeBridge = 218,
		StoneShot = 219,

		// ── Yards and rooms ──
		Pell = 220,
		QuintainPost = 221,
		QuintainArm = 222,
		ArcheryTarget = 223,
		ArrowBin = 224,
		ShieldRow = 225,
		SpearRack = 226,
		CellBars = 227,
		CellFront = 228,
		CellGate = 229,
		Kennel = 230,
		Standard = 231,

		/// <summary>A bar across a road, 4.2 m from the post at the pivot towards +x; Facing.Board has it raised.</summary>
		RoadBar = 232,

		// ── The palace ──
		PalaceWall = 235,
		PalaceWindow = 236,
		PalaceDoor = 237,
		PalaceCorner = 238,

		/// <summary>Cornice and balustrade over 2 m of palace wall, its foot at the pivot.</summary>
		PalaceCornice = 239,
		PalaceCorniceCorner = 240,

		/// <summary>An open arch 2 m wide between half columns, 3.2 m high.</summary>
		Arcade = 241,
		ArcadeCorner = 242,
		Fountain = 243,
		FountainJet = 244,
		Urn = 245,
		Parterre = 246,
		Topiary = 247,
		Balustrade = 248,
		BalustradePier = 249,
		PalaceDome = 250,

		// ── The kasbah ──
		KasbahWall = 252,
		KasbahWindow = 253,
		KasbahDoor = 254,
		KasbahCorner = 255,
		KasbahCrown = 256,
		KasbahHorn = 257,

		/// <summary>Two metres square of turf on a rampart, its top at the pivot.</summary>
		RampartTop = 258,
	}

	internal static partial class FortressParts
	{
		private const float High = StructureMeasures.Storey;

		internal static void Add(List<BuiltinPiece> list)
		{
			Gates(list);
			Engines(list);
			Yard(list);
			Palace(list);
			Kasbah(list);
		}

		private static BuiltinPiece Panel(List<BuiltinPiece> list, FortressPart part, string name, Action<PieceBuilder> build)
		{
			BuiltinPiece piece = list.Add(part, Facing.Any, name, build);
			piece.Joins = true;
			piece.Breaks = true;
			return piece;
		}

		private static void Face(PieceBuilder b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 to, int grain = -1)
		{
			if (Vector3.Dot(Vector3.Cross(q - p, r - p) + Vector3.Cross(r - p, s - p), to) >= 0f) b.Quad(p, q, r, s, grain);
			else b.Quad(s, r, q, p, grain);
		}

		private static Vector3 On(float degrees, float r, float y)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * r, y, c * r);
		}

		private static Vector2 P(float x, float y) => new Vector2(x, y);
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
	}
}
