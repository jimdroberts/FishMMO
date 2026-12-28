using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Ships family, 480 to 559. Numbers are stored in designs: append, never renumber.</summary>
	public enum ShipsPart
	{
		/// <summary>10 m tall; stretch it.</summary>
		Mast = 480,
		/// <summary>6 m along x.</summary>
		Yard = 481,
		/// <summary>6 × 5 m under a yard, filled towards +z.</summary>
		SquareSail = 482,
		StripedSail = 483,
		FurledSail = 484,
		LateenSail = 485,
		LateenFurled = 486,
		JunkSail = 487,
		JunkSailDown = 488,
		JibSail = 489,
		/// <summary>From 8 m up the mast at the pivot to 2 m out on +z.</summary>
		Shrouds = 490,
		/// <summary>A rope from the pivot to (8, 8, 0).</summary>
		Stay = 491,
		CrowsNest = 492,
		Pennant = 493,
		Anchor = 494,
		Oar = 495,
		SteeringOar = 496,
		Rudder = 497,
		Wheel = 498,
		Capstan = 499,
		RopeCoil = 500,
		Shield = 501,
		SternLantern = 502,
		/// <summary>3 m towards −z and 1 m up.</summary>
		Gangplank = 503,
		/// <summary>1 m up in 1.1 m towards −z.</summary>
		ShipStair = 504,
		Shore = 505,
		KeelBlock = 506,
		DragonHead = 507,
		SpiralHead = 508,
		SwanHead = 509,
		Ballista = 510,
		HatchCover = 511,
		HeapedNet = 512,
		OarPair = 513,
		/// <summary>What hangs from a crane's hook, its block at the pivot: a crate in slings, sacks in a net, a barrel.</summary>
		SlingCrate = 514,
		SlingSacks = 515,
		SlingBarrel = 516,

		// Hulls: the bow to +x, the waterline at y = 0.
		LongshipHull = 520,
		RowboatHull = 521,
		CanoeHull = 522,
		DugoutHull = 523,
		Outrigger = 524,
		CoracleHull = 525,
		PuntHull = 526,
		RaftHull = 527,
		ReedHull = 528,
		FishingHull = 529,
		BargeHull = 530,
		FerryHull = 531,
		KnarrHull = 532,
		CogHull = 533,
		/// <summary>A fighting platform on posts, 4.2 m along x and 5 m wide, its floor 2.4 m up.</summary>
		ShipCastle = 534,
		CarrackHull = 535,
		GalleonHull = 536,
		GalleyHull = 537,
		DhowHull = 538,
		JunkHull = 539,
		SwanHull = 540,
		SledgeHull = 541,
		GhostHull = 542,
		WreckBow = 543,
		WreckRibs = 544,
		WreckStern = 545,
		BoneHull = 546,
		DeckHouse = 547,
		Paddle = 548,
		TiltFrame = 549,
	}

	internal static partial class ShipsParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			AddRigging(list);
			AddGear(list);
			AddBoats(list);
			AddHulls(list);
		}
	}
}
