using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	/// <summary>A family of structure types: its name, the numbers of its parts, and where both are listed.</summary>
	public sealed class StructureFamily
	{
		public readonly string Name, Description;

		/// <summary>The first and last number of its parts; 0 for a family that uses the shared ones only.</summary>
		public readonly int From, To;

		public readonly Action<List<StructureType>> AddTypes;
		public readonly Action<List<BuiltinPiece>> AddParts;

		public StructureFamily(string name, int from, int to, string description, Action<List<StructureType>> types, Action<List<BuiltinPiece>> parts)
		{
			Name = name;
			From = from;
			To = to;
			Description = description;
			AddTypes = types;
			AddParts = parts;
		}
	}

	/// <summary>
	/// Every family there is. A family's types live in Generators/&lt;Family&gt;Types.cs and its parts in
	/// Pieces/Parts/&lt;Family&gt;Parts.cs; nothing else has to be touched to add one.
	/// </summary>
	public static class StructureFamilies
	{
		public static readonly StructureFamily[] All =
		{
			new StructureFamily("Houses", 0, 0, "Homes and halls: cottages, farmhouses, manors, inns, shops.", HousesTypes.Add, null),
			new StructureFamily("Fortress", 200, 259, "Castles, keeps, gatehouses, barracks and what defends them.", FortressTypes.Add, FortressParts.Add),
			new StructureFamily("Towers", 260, 319, "Watchtowers, bell towers, lighthouses, mage towers.", TowersTypes.Add, TowersParts.Add),
			new StructureFamily("Walls", 320, 379, "What is laid along a line: town walls, palisades, fences, hedges of stakes, gates.", WallsTypes.Add, WallsParts.Add),
			new StructureFamily("Bridges", 380, 439, "Stone, timber, rope and covered bridges, causeways and boardwalks.", BridgesTypes.Add, BridgesParts.Add),
			new StructureFamily("Harbour", 440, 479, "Piers, slipways, cranes, boat sheds.", HarbourTypes.Add, HarbourParts.Add),
			new StructureFamily("Ships", 480, 559, "Boats and ships, afloat, beached and wrecked.", ShipsTypes.Add, ShipsParts.Add),
			new StructureFamily("Sky", 560, 599, "Airships, sky docks and floating things.", SkyTypes.Add, SkyParts.Add),
			new StructureFamily("Monuments", 600, 679, "Statues, pillars, obelisks, arches.", MonumentsTypes.Add, MonumentsParts.Add),
			new StructureFamily("Sacred", 680, 739, "Shrines, temples, churches, altars, standing stones.", SacredTypes.Add, SacredParts.Add),
			new StructureFamily("Tombs", 740, 779, "Graves, crypts, mausoleums, barrows.", TombsTypes.Add, TombsParts.Add),
			new StructureFamily("Farm", 780, 839, "Barns, coops, sheds, ricks, pens.", FarmTypes.Add, FarmParts.Add),
			new StructureFamily("Works", 840, 919, "Mills, forges, mines, kilns and trades.", WorksTypes.Add, WorksParts.Add),
			new StructureFamily("Camp", 920, 959, "Tents, camp fires, lean-tos, digs.", CampTypes.Add, CampParts.Add),
			new StructureFamily("Market", 960, 999, "Stalls, market halls, carts, signs.", MarketTypes.Add, MarketParts.Add),
			new StructureFamily("Lights", 1000, 1059, "Lamps, lanterns, torches, beacons, fires.", LightsTypes.Add, LightsParts.Add),
			new StructureFamily("Furniture", 1060, 1159, "What stands in a room.", FurnitureTypes.Add, FurnitureParts.Add),
			new StructureFamily("Fantasy", 1160, 1259, "Wizard, elven, dark, ice and coral buildings.", FantasyTypes.Add, FantasyParts.Add),
			new StructureFamily("Cave", 1260, 1319, "Cave dwellings, mine props, webs, formations.", CaveTypes.Add, CaveParts.Add),
			new StructureFamily("Portals", 1320, 1359, "Gates to elsewhere.", PortalsTypes.Add, PortalsParts.Add),
			new StructureFamily("Ruins", 1360, 1399, "What is left of the others.", RuinsTypes.Add, RuinsParts.Add),
			new StructureFamily("Entrances", 1400, 1479, "The ways into dungeons, each made of what lies behind it.", EntrancesTypes.Add, EntrancesParts.Add),
		};

		/// <summary>The second block of numbers of the Bridges, whose first one is full.</summary>
		private const int MoreBridges = 1480, MoreBridgesEnd = 1499;

		/// <summary>The family a part number belongs to; null for a shared part.</summary>
		public static StructureFamily OfPart(int part)
		{
			part %= BuiltinPiece.Broken;
			if (part >= MoreBridges && part <= MoreBridgesEnd) return Array.Find(All, family => family.Name == "Bridges");
			foreach (StructureFamily family in All)
			{
				if (family.From > 0 && part >= family.From && part <= family.To) return family;
			}
			return null;
		}
	}
}
