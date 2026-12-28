using System;
using System.Collections;
using System.Collections.Generic;
using FishMMO.Shared.Biomes;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What every structure type is there for, and in which lands: how the biomes come to know the types
	/// (<see cref="BiomeBuildings.KnownTypes"/>).
	/// </summary>
	/// <remarks>
	/// A family has one role, and the types that play another one are listed by it. A new type of a family needs nothing
	/// here unless it is one of those. The lands are the type's own words, said in the biomes' words.
	/// </remarks>
	public static class StructureRoles
	{
		private static readonly Dictionary<string, BiomeBuildingRole> families = new Dictionary<string, BiomeBuildingRole>
		{
			{ "Houses", BiomeBuildingRole.Home },
			{ "Fortress", BiomeBuildingRole.Stronghold },
			{ "Towers", BiomeBuildingRole.Tower },
			{ "Walls", BiomeBuildingRole.Wall },
			{ "Bridges", BiomeBuildingRole.Bridge },
			{ "Harbour", BiomeBuildingRole.Harbour },
			{ "Ships", BiomeBuildingRole.Ship },
			{ "Sky", BiomeBuildingRole.Ship },
			{ "Monuments", BiomeBuildingRole.Monument },
			{ "Sacred", BiomeBuildingRole.Sacred },
			{ "Tombs", BiomeBuildingRole.Tomb },
			{ "Farm", BiomeBuildingRole.Farm },
			{ "Works", BiomeBuildingRole.Workshop },
			{ "Camp", BiomeBuildingRole.Camp },
			{ "Market", BiomeBuildingRole.Trade },
			{ "Lights", BiomeBuildingRole.Light },
			{ "Furniture", BiomeBuildingRole.Indoors },
			{ "Fantasy", BiomeBuildingRole.Monument },
			{ "Cave", BiomeBuildingRole.Furniture },
			{ "Portals", BiomeBuildingRole.Portal },
			{ "Ruins", BiomeBuildingRole.Ruin },
			{ "Entrances", BiomeBuildingRole.Entrance },
		};

		/// <summary>The types that are there for something else than the rest of their family.</summary>
		private static readonly Dictionary<BiomeBuildingRole, string> others = new Dictionary<BiomeBuildingRole, string>
		{
			{ BiomeBuildingRole.Home, "tower.house harbour.stilt-hut cave.dwelling cave.hermit fantasy.hill-house fantasy.mushroom-house fantasy.elven-tree-hall fantasy.witch-hut" },
			{ BiomeBuildingRole.Farm, "house.barn" },
			{ BiomeBuildingRole.Workshop, "fantasy.golem-forge" },
			{ BiomeBuildingRole.Trade, "house.shop house.inn harbour.warehouse works.warehouse" },
			{ BiomeBuildingRole.Civic, "fort.training-yard fort.archery-range fort.kennels fort.barracks fort.guard-house fort.armoury fort.great-hall fort.prison fort.war-room fort.palace-garden fort.maze "
				+ "tower.library tower.observatory market.weigh-house fantasy.elven-hall fantasy.mage-academy" },
			{ BiomeBuildingRole.Stronghold, "wall.border-fort fantasy.ice-block-hall fantasy.ice-spire-hall fantasy.basalt-hall fantasy.bone-hall fantasy.orc-hall fantasy.giant-hall fantasy.dwarf-hall fantasy.coral-palace "
				+ "fantasy.vampire-manor fantasy.necromancer-keep" },
			{ BiomeBuildingRole.Tower, "house.watchtower camp.lookout fantasy.elven-spire fantasy.dark-spire fantasy.lich-spire fantasy.ice-tower fantasy.crystal-tower fantasy.coral-tower" },
			{ BiomeBuildingRole.Wall, "camp.palisade" },
			{ BiomeBuildingRole.Gate, "fort.checkpoint fort.portcullis fort.drawbridge fort.gatehouse-small fort.gatehouse fort.barbican wall.gate wall.palisade-gate wall.town-gate wall.moon-gate wall.bone-gate "
				+ "camp.palisade-gate fantasy.dwarf-gate fantasy.tusk-arch" },
			{ BiomeBuildingRole.Bridge, "fantasy.root-bridge fantasy.goblin-slab" },
			{ BiomeBuildingRole.Harbour, "sky.dock sky.mast sky.rocks" },
			{ BiomeBuildingRole.Monument, "sky.isle sacred.market-cross sacred.standing-stone sacred.stone-circle sacred.dolmen sacred.rune-stone camp.totem cave.carving cave.rock-arch cave.crystal-cave" },
			{ BiomeBuildingRole.Sacred, "house.chapel fantasy.beast-maw fantasy.floating-shrine fantasy.arcane-sanctum" },
			{ BiomeBuildingRole.Tomb, "fantasy.coffins" },
			{ BiomeBuildingRole.Camp, "market.caravan market.wagon-camp cave.smugglers" },
			{ BiomeBuildingRole.Light, "tower.signal-pyre monument.beacon monument.kola-spike works.beacon-row camp.fire camp.hearth-ring camp.splinter-light" },
			{ BiomeBuildingRole.Water, "tower.water bridge.aqueduct monument.fountain monument.fountain-statue monument.fountain-wall farm.well farm.pump farm.trough farm.water-butt farm.water-buckets farm.noria "
				+ "works.flume works.cliff-flume works.sluice works.weir works.qanat-shaft works.qanat-gallery cave.hot-pool" },
			{ BiomeBuildingRole.Mine, "works.quarry works.mine works.mine-shaft cave.mine-portal cave.mine-yard cave.headframe cave.shaft" },
			{ BiomeBuildingRole.Ruin, "wall.ruined monument.colossus-feet monument.giant-head ship.wreck" },
			{ BiomeBuildingRole.Furniture, "fort.trebuchet fort.mangonel fort.ballista fort.ram fort.siege-tower "
				+ "wall.drystone wall.mortared wall.brick wall.slabs wall.slab-fence wall.wattle wall.pickets wall.pole-fence wall.field-fence wall.iron wall.bamboo wall.palm wall.hedge wall.bones wall.hand-rope "
				+ "wall.posts wall.clearance wall.roofed wall.stakes wall.barricade wall.mantlets wall.stile wall.stair "
				+ "harbour.net-racks harbour.fish-racks harbour.pots harbour.buoy harbour.moorings sky.vane "
				+ "furniture.bench furniture.barrels furniture.crates furniture.sacks furniture.baskets furniture.pots furniture.buckets furniture.stores furniture.planter furniture.grindstone furniture.pillory furniture.gallows "
				+ "furniture.cage furniture.ladder furniture.rope-ladder furniture.climbing-rope furniture.hammock farm.wood-pile farm.log-pile farm.privy farm.washing-line farm.scarecrow farm.plough "
				+ "camp.cooking-fire camp.cooking-tripod camp.kazan-fire camp.hide-rack camp.drying-rack camp.bedroll camp.cage camp.supply-dump camp.archery-butts "
				+ "market.stall market.goods market.trade-sign market.fish-stall market.spice-stall market.blankets market.flower-seller market.money-changer market.cart market.wagon market.covered-wagon "
				+ "market.hand-cart market.sled market.notice-board market.signpost market.milestone market.cairn market.marker-pole market.marker-post market.marker-wand market.splinter-basket market.stage market.puppets "
				+ "market.bath-booth market.auction-block fantasy.skull-spikes fantasy.tenamaztli fantasy.giant-mushrooms" },
			{ BiomeBuildingRole.Lair, "cave.den cave.spider-lair fantasy.goblin-shanty fantasy.troll-den fantasy.dragon-roost" },
			{ BiomeBuildingRole.Indoors, "sacred.mirror sacred.lectern sacred.pew sacred.font sacred.confessional sacred.prayer-desk market.trade-shelf" },
		};

		/// <summary>Lands for types whose own words say less than they should: where one is out of place, whatever style it wears.</summary>
		private static readonly Dictionary<string, string> lands = new Dictionary<string, string>
		{
			{ "house.log-cabin", "cold forest mountain" },
			{ "house.longhouse", "cold northern steppe" },
			{ "fort.kasbah", "desert mediterranean savanna" },
			{ "fort.mountain-hold", "mountain" },
			// A house on legs and a house in a mushroom are no village's.
			{ "fantasy.witch-hut", "swamp blight" },
			{ "fantasy.mushroom-house", "elven" },
			{ "tower.lighthouse", "coast coastal sea lake" },
			{ "sacred.sea-shrine", "coast coastal sea" },
			{ "sacred.mountain-shrine", "mountain" },
			{ "sacred.stave-church", "cold northern" },
			{ "ruin.sunken-temple", "coast coastal sea swamp river lake" },
			{ "ship.wreck", "coast coastal sea river lake" },
			{ "harbour.net-racks", "coast coastal sea river lake" },
			{ "harbour.buoy", "coast coastal sea river lake" },
			{ "harbour.moorings", "coast coastal sea river lake" },
			// A bear digs its den wherever it lives: without this most lands had no lair at all.
			{ "cave.den", "any" },
			{ "cave.rock-arch", "rock desert mountain coast" },
			{ "cave.hot-pool", "spring volcanic cave" },
			{ "cave.dwelling", "rock mountain cave" },
			{ "cave.hermit", "rock mountain cave" },
			{ "portal.sunken-ring", "coast coastal sea swamp" },
			{ "portal.living-gate", "forest jungle elven" },
			{ "portal.fairy-ring", "forest elven" },
		};

		/// <summary>The lands of what belongs under the ground, where a type does not say otherwise.</summary>
		private const string Underground = "cave underground";

		/// <summary>The families' words the biomes have another word for. A word that says nothing about the land is left out.</summary>
		private static readonly Dictionary<string, string> words = new Dictionary<string, string>
		{
			{ "meadow", "grass" }, { "highland", "mountain" }, { "tundra", "snow" }, { "arid", "dry" }, { "deep", "underground" },
			{ "magic", "elven" }, { "enchanted", "elven" }, { "death", "dead" }, { "cursed", "dead" }, { "wasteland", "dead" },
		};

		private static Dictionary<string, BiomeBuildingRole> roles;
		private static readonly object reading = new object();

		/// <summary>What a type is there for.</summary>
		public static BiomeBuildingRole Of(StructureType type)
		{
			if (Others.TryGetValue(type.Id, out BiomeBuildingRole role)) return role;
			if (families.TryGetValue(type.Family ?? "", out role)) return role;
			throw new InvalidOperationException($"The family {type.Family} of {type.Id} has no role: give it one in {nameof(StructureRoles)}.");
		}

		/// <summary>Whether a family has a role.</summary>
		public static bool Knows(StructureFamily family) => families.ContainsKey(family.Name);

		/// <summary>Every type that is named here by its id: each has to exist.</summary>
		internal static IEnumerable<string> Named
		{
			get
			{
				foreach (string id in Others.Keys) yield return id;
				foreach (string id in lands.Keys) yield return id;
			}
		}

		private static Dictionary<string, BiomeBuildingRole> Others
		{
			get
			{
				lock (reading)
				{
					if (roles != null) return roles;
					var read = new Dictionary<string, BiomeBuildingRole>();
					foreach (KeyValuePair<BiomeBuildingRole, string> role in others)
					{
						foreach (string id in role.Value.Split(' ')) read.Add(id, role.Key);
					}
					return roles = read;
				}
			}
		}

		/// <summary>The lands a type belongs to, in the words biomes are asked by (<see cref="BiomeBuildings.Suits"/>). None: every land.</summary>
		public static string[] LandsOf(StructureType type)
		{
			string[] own = type.Lands ?? Array.Empty<string>();
			if (lands.TryGetValue(type.Id, out string told)) own = told.Split(' ');
			else if (type.Family == "Cave" && own.Length == 0 && Of(type) != BiomeBuildingRole.Mine) own = Underground.Split(' ');
			var said = new List<string>();
			foreach (string word in own)
			{
				if (word == "any") return Array.Empty<string>();
				string land = words.TryGetValue(word, out string other) ? other : word;
				if (!said.Contains(land)) said.Add(land);
			}
			return said.ToArray();
		}

		/// <summary>Makes the types known to the biomes. They are read the first time somebody asks, so this costs a start nothing.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		public static void Offer()
		{
			if (!(BiomeBuildings.KnownTypes is Offers)) BiomeBuildings.KnownTypes = new Offers();
		}

		/// <summary>Every type of the registry as a biome sees it.</summary>
		private sealed class Offers : IReadOnlyList<BiomeTypeOffer>
		{
			private readonly Lazy<BiomeTypeOffer[]> all = new Lazy<BiomeTypeOffer[]>(Read);

			public int Count => all.Value.Length;
			public BiomeTypeOffer this[int index] => all.Value[index];

			public IEnumerator<BiomeTypeOffer> GetEnumerator() => ((IEnumerable<BiomeTypeOffer>)all.Value).GetEnumerator();
			IEnumerator IEnumerable.GetEnumerator() => all.Value.GetEnumerator();

			private static BiomeTypeOffer[] Read()
			{
				var offers = new BiomeTypeOffer[StructureTypes.All.Count];
				for (int i = 0; i < offers.Length; i++)
				{
					StructureType type = StructureTypes.All[i];
					offers[i] = new BiomeTypeOffer(type.Id, Of(type), LandsOf(type));
				}
				return offers;
			}
		}
	}
}
