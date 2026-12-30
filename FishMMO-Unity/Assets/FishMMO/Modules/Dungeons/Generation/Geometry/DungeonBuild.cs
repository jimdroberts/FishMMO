using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The slots of a dungeon kit. Stored in kits and layouts by number: append, never renumber.
	/// </summary>
	/// <remarks>
	/// The four heights of a wall, an opening and a post: Whole has a foot on a floor and a crown under a ceiling, Low a foot
	/// only, High a crown only, Mid neither. Whole and High are 4.5 m tall, Low and Mid 5 m.
	/// </remarks>
	public enum DungeonRole
	{
		Floor = 1,
		BrokenFloor = 2,
		Ceiling = 3,

		Wall = 10, WallLow = 11, WallMid = 12, WallHigh = 13,
		Arch = 14, ArchLow = 15, ArchMid = 16, ArchHigh = 17,
		Door = 18, DoorLow = 19, DoorMid = 20, DoorHigh = 21,
		Secret = 22, SecretLow = 23, SecretMid = 24, SecretHigh = 25,
		ArchReveal = 26,
		DoorReveal = 27,
		/// <summary>The sign over a locked door; the variant is the lock's number.</summary>
		LockSign = 28,
		/// <summary>The broken end of one kit's stonework where another's begins.</summary>
		Seam = 29,

		/// <summary>A quarter of the post on a cell's corner: the part that stands in the cell.</summary>
		Post = 30, PostLow = 31, PostMid = 32, PostHigh = 33,
		Pillar = 34, PillarLow = 35, PillarMid = 36, PillarHigh = 37,
		PillarBroken = 38,
		Beam = 39,
		BeamBracket = 40,
		Railing = 41,
		SlabEdge = 42,
		/// <summary>The underside of a wall that starts a storey up, over an opening as wide as the cell.</summary>
		WallHem = 43,
		/// <summary>The ceiling round a hole in the floor over it.</summary>
		BrokenCeiling = 44,

		Stair = 50,
		StairFlankLeft = 51,
		StairFlankRight = 52,
		StairBack = 53,
		StairRailLeft = 54,
		StairRailRight = 55,
		/// <summary>The same flight with people's steps cut into it, for a dungeon built that many times larger: up to 1.8, to 2.4 and to 3.</summary>
		StairPeople18 = 56, StairPeople24 = 57, StairPeople30 = 58,

		/// <summary>A broken outer wall, a cell at a time: what is left standing at its foot and hanging from its ceiling.</summary>
		VistaFoot = 60,
		VistaCrown = 61,
		VistaEndLeft = 62,
		VistaEndRight = 63,
		VistaEndLeftMid = 64,
		VistaEndRightMid = 65,
		Rubble = 66,

		/// <summary>The edges of a space under the open sky: cliff, bank or ruined wall, two storeys high.</summary>
		OpenWall = 70,
		OpenArch = 71,
		OpenDoor = 72,
		OpenPost = 73,
		/// <summary>The same a single storey high: the front of a terrace, and the third storey of a deep hollow.</summary>
		OpenBank = 74,
		OpenBankPost = 75,
		/// <summary>The ways through a bank, with the openings of the tall ones; a kit without them gets the tall ones.</summary>
		OpenBankArch = 76,
		OpenBankDoor = 77,

		TrapFrame = 80,
		TrapSpikes = 81,
		TrapDarts = 82,
		TrapFire = 83,
		TrapFalling = 84,
		TrapDartMouths = 85,

		/// <summary>Growths and litter: against a wall, on the floor, under the ceiling. Their weight is the chance of one at each place.</summary>
		WallDressing = 90,
		FloorDressing = 91,
		CeilingDressing = 92,

		/// <summary>The leaf of a door about the middle of its opening; for a locked one the variant is the lock's number.</summary>
		LeafLocked = 93,
		LeafBarred = 94,
		LeafSecret = 95,
		/// <summary>The light in a way out.</summary>
		WayOut = 96,
		/// <summary>What opens a locked door; the variant is the lock's number.</summary>
		Seal = 97,
		Lever = 98,

		/// <summary>Furniture and everything else that only stands there: the variant counts the kit's furnishings.</summary>
		Furnishing = 100,

		/// <summary>
		/// A wall that cuts a cell's corner off, in the four heights: from the cell's north-west corner to its south-east one, the
		/// cut-off corner at +X and +Z. Origin at the middle of the cell's floor. Its ends carry their share of the posts there.
		/// </summary>
		CutWall = 110, CutWallLow = 111, CutWallMid = 112, CutWallHigh = 113,
		/// <summary>A quarter of a round wall two cells in radius, bulging to +X and +Z, in the four heights. Origin at the circle's middle, at floor level; both ends meet the straight wall beside them and carry their share of the post there, as a slanting one's do.</summary>
		RoundWall2 = 114, RoundWall2Low = 115, RoundWall2Mid = 116, RoundWall2High = 117,
		/// <summary>The same three cells in radius.</summary>
		RoundWall3 = 118, RoundWall3Low = 119, RoundWall3Mid = 120, RoundWall3High = 121,

		/// <summary>The front of a raised floor, one, two or three quarters of a storey high. Origin at the middle of the raised cell's side at the raised floor's height, Z out over the drop.</summary>
		Riser1 = 122, Riser2 = 123, Riser3 = 124,
		/// <summary>A short flight a cell long that climbs one or two quarters. Origin where its first step rises, Z ahead.</summary>
		Step1 = 125, Step2 = 126,
		/// <summary>The sides of those, from the low end's height up.</summary>
		StepFlankLeft1 = 127, StepFlankRight1 = 128, StepFlankLeft2 = 129, StepFlankRight2 = 130,

		/// <summary>A thick pier to stand behind, on a corner of the grid, in the four heights; and one that is chest high.</summary>
		Pier = 131, PierLow = 132, PierMid = 133, PierHigh = 134, PierShort = 135,
		/// <summary>A wall as high as one's waist along a cell's side.</summary>
		LowWall = 136,
		/// <summary>A floor a little lower than the rest with water on it, and its rim along a side with none.</summary>
		Pool = 137, PoolRim = 138,
		/// <summary>A cell's width of wall with a barred opening from the waist up (<see cref="EdgeKind.Window"/>), the same from both sides.</summary>
		Window = 139,
		/// <summary>What a low wall ends in and turns its corners round, on a corner of the grid where no wall, post or pier stands.</summary>
		LowWallPost = 140,
		/// <summary>
		/// A wall broken through round an open doorway, in the four heights, with the thickness of the wall in it: what leads from a
		/// hall out to the ways along a great area's rock. Its back is the doorway's own line. A kit without it gets the doorway.
		/// </summary>
		Breach = 141, BreachLow = 142, BreachMid = 143, BreachHigh = 144,

		/// <summary>One more than the highest.</summary>
		Count = 145,
	}

	/// <summary>What the placer needs to know of a dungeon's kits, free of any asset. Read from several threads at once: it must not change.</summary>
	public interface IDungeonPieceSet
	{
		/// <summary>How many variants a kit has for a role; 0 leaves the piece out.</summary>
		int Variants(int kit, DungeonRole role);
		/// <summary>How often a variant is picked next to the others.</summary>
		float Weight(int kit, DungeonRole role, int variant);
		/// <summary>Whether things can hang on a wall's variant and stand against it: it comes no further into the cell than <see cref="DungeonMesher.StandDepth"/>.</summary>
		bool Flat(int kit, DungeonRole role, int variant);
		/// <summary>How a kit's roofed rooms are made. What a cell of a plan is, the plan says (<see cref="DungeonPlan.FormAt"/>).</summary>
		SpaceForm Form(int kit);
		/// <summary>The size of a furnishing by the structure kit's name for it, with the kit's variants that show it; null when there is none.</summary>
		DungeonDressing.Measure? Furnishing(int kit, string piece);
		/// <summary>The variant of <see cref="DungeonRole.Furnishing"/> that is a piece's own variant.</summary>
		int FurnishingVariant(int kit, string piece, int variant);
		/// <summary>What the kit's rooms were for (<see cref="DungeonDressing.RoomNames"/>).</summary>
		IReadOnlyList<string> Uses(int kit);
		/// <summary>The colour of the kit's fires over an ordinary flame's.</summary>
		Color Fire(int kit);
	}

	/// <summary>
	/// A set that also says which of its kits' caves and open country are sculpted into one skin instead of built from pieces.
	/// A set that does not has none.
	/// </summary>
	public interface IDungeonSculptSet
	{
		bool Sculpted(int kit);
	}

	/// <summary>A dungeon ready to stand: every piece, and where everything goes that is not one. Metres from the grid's corner.</summary>
	public sealed class DungeonBuild
	{
		public DungeonPlan Plan;
		/// <summary>Group is the space, Kit the dungeon's kit, Slot the <see cref="DungeonRole"/>.</summary>
		public readonly List<ModularPiece> Pieces = new List<ModularPiece>();
		public readonly List<DungeonFlame> Flames = new List<DungeonFlame>();
		public readonly List<DungeonProp> Props = new List<DungeonProp>();
		public readonly List<DungeonMark> Marks = new List<DungeonMark>();
		public readonly List<DungeonBarrier> Barriers = new List<DungeonBarrier>();
		public readonly List<DungeonLeaf> Leaves = new List<DungeonLeaf>();
		public readonly List<Vector3> Pillars = new List<Vector3>();
	}
}
