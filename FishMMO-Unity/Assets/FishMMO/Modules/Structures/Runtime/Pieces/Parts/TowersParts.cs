using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Towers family, 260 to 319. Numbers are stored in designs: append, never renumber.</summary>
	public enum TowersPart
	{
		/// <summary>Leans on a wall at z = 0 and reaches 0.9 m out at the foot; 3.2 m high, 0.9 m wide.</summary>
		Buttress = 260,
		/// <summary>A leaning strut under something that stands out: from the wall at z = 0, 1 m down, to 1 m out under y = 0.</summary>
		Strut = 261,

		// Fortress masonry: walls a metre thick, 2 m wide and 3.2 m high. Their inside lies where a shared wall's does, 0.14 m
		// behind the line, so floors, stairs and inside walls of 2 m cells fit; their outside stands 0.86 m before it.
		KeepWall = 262,
		KeepSlit = 263,
		KeepWindow = 264,
		KeepDoor = 265,
		/// <summary>4 m wide with an arched way 2.8 m wide and 2.9 m high.</summary>
		KeepGate = 266,
		/// <summary>Fills the outer corner between two such walls; its own corner points to (+x, +z).</summary>
		KeepCorner = 267,
		/// <summary>The same where two walls meet at 45°, its edge towards +z.</summary>
		KeepOctCorner = 268,
		/// <summary>What the wall stands on: its top at the pivot, 0.24 m wider than the wall.</summary>
		KeepFoot = 269,
		KeepFootCorner = 270,
		KeepOctFoot = 271,
		/// <summary>A sloping skirt before the wall, 1.6 m high.</summary>
		KeepBatter = 272,
		KeepBatterCorner = 273,
		/// <summary>The top of the wall as a floor, carried 0.5 m out on corbels.</summary>
		KeepCorbels = 274,
		KeepCorbelsCorner = 275,
		/// <summary>The top of the wall as a floor, flush with its face.</summary>
		KeepCap = 276,
		KeepCapCorner = 277,
		KeepBand = 278,
		KeepBandCorner = 279,
		/// <summary>One square metre of floor.</summary>
		FloorPatch = 280,
		/// <summary>A side of an eight-sided spire, 3 m from the middle to the eaves and 4 m high.</summary>
		OctSpire = 281,
		/// <summary>A side of a four-sided spire, 3 m from the middle to the eaves and 4 m high.</summary>
		SquareSpire = 282,
		SpireTip = 283,

		// Tapering round walls, twelve to a ring: 3 m out at the foot, 2.79 m at the top, 3.2 m high. Of
		// stone, or with the facing Adobe of plaster with a painted band.
		TaperWall = 284,
		TaperWindow = 285,
		TaperDoor = 286,
		/// <summary>A side of a roof that runs round between two storeys: 4.7 m from the middle at the eaves, 3.05 m at the wall, 0.95 m high.</summary>
		PagodaSkirt = 287,
		/// <summary>A split log for a step, 1 m wide, its top at the pivot, pegged into what stands at its -x end.</summary>
		PlankStep = 288,
		/// <summary>A bowl of bronze two metres across with a great fire in it, on three feet.</summary>
		FireBowl = 289,
		/// <summary>A round gallery with its railing, twelve to a ring, 3.7 m out; its floor at the pivot.</summary>
		Gallery = 290,
		/// <summary>Panes in an iron frame, twelve to a ring, 1.5 m out and 2.4 m high.</summary>
		LampPanes = 291,
		/// <summary>The great lamp of a lighthouse: lenses about a flame. Turns.</summary>
		LampLens = 292,
		/// <summary>A twelfth of a round dome, 3 m out and 3 m high.</summary>
		Dome = 293,
		/// <summary>The twelfth of an observatory's dome that stands open.</summary>
		DomeSlit = 294,
		/// <summary>A twelfth of an onion dome, 1.2 m out at its foot, 1.6 m at the belly, 3.6 m high.</summary>
		OnionDome = 295,
		/// <summary>An open arch of a belfry, 2 m wide and 3.2 m high, flush with a fortress wall.</summary>
		BelfryArch = 296,
		/// <summary>A bell with its yoke, hung at the pivot. Sways.</summary>
		GreatBell = 297,
		/// <summary>The trestles a great bell hangs in, 1.9 m high.</summary>
		BellFrame = 298,
		ClockFace = 299,
		/// <summary>A hand of a clock that points up from the pivot. Turns.</summary>
		ClockHand = 300,
		Telescope = 301,
		/// <summary>A quarter of a sweeping roof with lifted corners, 3 m from the middle to the eaves and 1.85 m high.</summary>
		PagodaRoof = 302,
		PagodaBracket = 303,
		/// <summary>A heap of rock one storey high to build on, its top at the pivot, 3.6 m out.</summary>
		SeaRock = 304,
		/// <summary>One side of a timber tower's storey, drawn in by a tenth at its top; 2 m from the middle at its foot, 3.2 m high.</summary>
		TimberFrame = 305,
		/// <summary>The trunk of a great tree, 3.2 m of it.</summary>
		GreatTrunk = 306,
		GreatTrunkFoot = 307,
		GreatCrown = 308,
		/// <summary>A round water tank of staves with its hoops and lid, 2 m out and 3.6 m high.</summary>
		WaterTank = 309,
		/// <summary>Logs stacked crosswise for a signal fire, 2.4 m across.</summary>
		PyreStack = 310,
		/// <summary>A floating ring of stones about a spire, 3 m out. Turns.</summary>
		RuneRing = 311,
		SpireCrystal = 312,
		/// <summary>A small round turret that grows out of a corner on corbels, 1 m out; its floor at the pivot.</summary>
		Bartizan = 313,
		BartizanRoof = 314,
		/// <summary>A drystone round wall, twenty-four to a ring, 6 m out at the foot and leaning in; 3.2 m high.</summary>
		BrochWall = 315,
		BrochDoor = 316,
		/// <summary>A small bay with a lit window that hangs out of a wall at z = 0.</summary>
		HangingBay = 317,
		/// <summary>One step of a gable's stepped edge.</summary>
		CrowStep = 318,
		/// <summary>A roof of twelve tapering sides with a crooked tip, 3.4 m out and 6 m high, in one piece.</summary>
		WitchHat = 319,
	}

	internal static partial class TowersParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			list.Add(TowersPart.Buttress, Facing.Any, "Buttress", Buttress);
			Masonry(list);
			Round(list);
			Tops(list);
			Timber(list);
		}

		/// <summary>Three stages of rough stone, each set back from the one below and weathered with a sloped cap.</summary>
		private static void Buttress(PieceBuilder b)
		{
			float[] reach = { 0.90f, 0.66f, 0.42f }, foot = { -0.4f, 1.15f, 2.25f }, head = { 1.15f, 2.25f, 3.0f };
			for (int i = 0; i < 3; i++)
			{
				float half = 0.45f - i * 0.05f, next = i < 2 ? reach[i + 1] : 0.02f;
				b.Use(Surface.Stone);
				b.Box(-half, foot[i], -0.1f, half, head[i], reach[i], 0.03f, -1, Faces.Back | Faces.Bottom | Faces.Top);
				// The cap throws the rain off: a wedge from the front of this stage to the front of the next.
				b.Use(Surface.StoneTrim);
				float rise = (reach[i] - next) * 0.9f, lip = 0.05f;
				b.Hexa(new[]
				{
					new Vector3(-half - lip, head[i], -0.1f), new Vector3(half + lip, head[i], -0.1f), new Vector3(-half - lip, head[i] + rise + 0.06f, -0.1f), new Vector3(half + lip, head[i] + rise + 0.06f, -0.1f),
					new Vector3(-half - lip, head[i], reach[i] + lip), new Vector3(half + lip, head[i], reach[i] + lip), new Vector3(-half - lip, head[i] + 0.06f, reach[i] + lip), new Vector3(half + lip, head[i] + 0.06f, reach[i] + lip),
				}, 0.02f, 0, Faces.Back);
				b.SolidBetween(-half, foot[i], -0.1f, half, head[i], reach[i]);
			}
		}
	}
}
