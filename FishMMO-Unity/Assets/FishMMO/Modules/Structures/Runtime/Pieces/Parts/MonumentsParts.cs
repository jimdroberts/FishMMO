using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Monuments family, 600 to 679. Numbers are stored in designs: append, never renumber.</summary>
	public enum MonumentsPart
	{
		ColumnFoot = 600, ShaftPlain = 601, ShaftFluted = 602, ShaftTwisted = 603, ShaftEight = 604, ShaftCarved = 605, ShaftSerpent = 606, ShaftSpiral = 607,
		HeadPlain = 608, HeadScroll = 609, HeadLeaf = 610, HeadLotus = 611,
		Entablature = 612, Architrave = 613, EntablatureEnd = 614, PlatformEdge = 615, PlatformCorner = 616, Pediment = 617, FallenShaft = 618, FallenHead = 619,

		PlinthSquare = 620, PlinthRound = 621, PlinthRough = 622, PlinthLong = 623,
		StatueWarrior = 624, StatueKnight = 625, StatueMage = 626, StatueKing = 627, StatueQueen = 628, StatueGod = 629, StatueGoddess = 630, StatueSaint = 631, StatueMourner = 632,
		StatueAngel = 633, StatueRider = 634, StatueEnthroned = 635, StatueLion = 636, StatueLionSitting = 637, StatueGriffin = 638, StatueDragon = 639, StatueHorse = 640, StatueStag = 641,

		Bust = 642, Colossus = 643, ColossusFeet = 644, GiantHead = 645, GiantHeadTall = 646, SphinxKing = 647, SphinxHawk = 648, Obelisk = 649, Stele = 650, ReliefKing = 651, FrozenSoldier = 652, IceDragon = 653,

		Sundial = 654, MaypolePole = 655, MaypoleRibbon = 656, TurfRing = 657, BannerPole = 658, LongBanner = 659, CrescentPole = 660, KolaSpike = 661, TotemFace = 662, TotemTop = 663,
		FountainBasin = 664, FountainBowl = 665, FountainJet = 666, FountainWall = 667, PyramidSide = 668, PyramidCasing = 669, TierWall = 670, TierCorner = 671,
		ArchBay = 672, ArchSide = 673, ArchPier = 674, ArchAttic = 675, BeaconBasket = 676, Emblem = 677, StepSquare = 678, StepRound = 679,
	}

	internal static partial class MonumentsParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Columns(list);
			Persons(list);
			Creatures(list);
			Great(list);
			Works(list);
			Snapped.Twins(list, first,
				new Enum[] { MonumentsPart.FallenShaft, MonumentsPart.FallenHead, MonumentsPart.PlinthRough, MonumentsPart.IceDragon, MonumentsPart.FrozenSoldier, MonumentsPart.ColossusFeet, MonumentsPart.TurfRing, MonumentsPart.FountainBasin, MonumentsPart.StepSquare, MonumentsPart.StepRound, MonumentsPart.PlatformEdge, MonumentsPart.PlatformCorner },
				new Enum[] { MonumentsPart.PyramidCasing, MonumentsPart.TierCorner },
				new Enum[] { MonumentsPart.MaypoleRibbon, MonumentsPart.LongBanner, MonumentsPart.FountainJet });
		}
	}
}
