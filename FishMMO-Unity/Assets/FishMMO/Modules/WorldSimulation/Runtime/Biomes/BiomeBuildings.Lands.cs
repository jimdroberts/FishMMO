using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Biomes
{
	public static partial class BiomeBuildings
	{
		/// <summary>A kind of country: how people build there, and what lies under it.</summary>
		public sealed class Land
		{
			public string Name;
			/// <summary>Beginnings of words in a biome's name that mean this land; several words in a row have to follow each other in the name.</summary>
			public string[] NamedBy;
			/// <summary>What the land is like, in words a structure type can ask for.</summary>
			public string[] Words;
			public BiomeBuildingStyle[] Styles;
			/// <summary>The dungeon kits of a biome nobody has made a suite for.</summary>
			public BiomeDungeonKit[] Kits;
		}

		private static List<Land> lands;

		/// <summary>Every land, the most particular first: a biome is the first one its name asks for.</summary>
		public static IReadOnlyList<Land> Lands => lands ??= MakeLands();

		/// <summary>The land a biome is: by its name, else by its climate. Never null; no biome is grassland.</summary>
		public static Land LandOf(BiomeTemplate biome)
		{
			return biome == null ? Find("Grassland") : LandByName(biome.name) ?? LandByClimate(biome);
		}

		/// <summary>The first land a name asks for, or null.</summary>
		public static Land LandByName(string name)
		{
			List<string> words = NameWords(name);
			foreach (Land land in Lands)
			{
				foreach (string wanted in land.NamedBy)
				{
					if (Names(words, wanted))
					{
						return land;
					}
				}
			}
			return null;
		}

		/// <summary>The land a biome's world, height and climate make it, whatever it is called.</summary>
		public static Land LandByClimate(BiomeTemplate biome)
		{
			if (biome == null)
			{
				return Find("Grassland");
			}
			BiomeWorldRequirement needs = biome.Requires;
			const BiomeWorldRequirement frozen = BiomeWorldRequirement.IceWorld | BiomeWorldRequirement.Cryovolcanic | BiomeWorldRequirement.MethaneCycle
				| BiomeWorldRequirement.CryogenicAir | BiomeWorldRequirement.FrozenNitrogen;
			if ((needs & frozen) != 0) return Find("Frozen world");
			if ((needs & BiomeWorldRequirement.MoltenRock) != 0) return Find("Lava country");
			if ((needs & (BiomeWorldRequirement.RunawayGreenhouse | BiomeWorldRequirement.GiantMagnetosphere)) != 0) return Find("Baked world");
			if ((biome.Atmosphere & BiomeAtmosphereRequirement.Living) == 0) return Find("Airless rock");
			if (biome.ElevationTier <= 2 && biome.RequiresLiquidWater) return Find("Sea");
			if ((needs & BiomeWorldRequirement.Volcanic) != 0) return Find("Lava country");

			// The middle of the climate it is found in. A biome found in any climate reads as mild, which is what it has to suit.
			float warmth = (biome.MinTemperature + biome.MaxTemperature) * 0.5f, wet = (biome.MinHumidity + biome.MaxHumidity) * 0.5f;
			if (biome.ElevationTier == 8 || biome.ElevationTier == 9 && warmth < 0f || biome.MaxTemperature <= -0.4f) return Find("Ice and snow");
			if (biome.ElevationTier == 6 || biome.ElevationTier == 7) return Find("Bare mountain");
			if (biome.ElevationTier == 3) return Find(warmth > 0.3f ? "Beach" : "Rocky coast");
			if (warmth < -0.2f) return Find(wet > 0.2f ? "Northern forest" : "Tundra");
			if (warmth > 0.5f) return Find(wet > 0.35f ? "Jungle" : wet > -0.1f ? "Savanna" : "Desert");
			return Find(wet > 0.7f ? "Swamp" : wet > 0.25f ? "Forest" : wet > -0.3f ? "Grassland" : "Steppe");
		}

		/// <summary>
		/// The words a biome answers to: its land's, those of its climate and height (cold, mild, hot, dry, wet, lowland,
		/// highland, airless) and the styles it often builds in.
		/// </summary>
		public static List<string> WordsOf(BiomeTemplate biome)
		{
			var words = new List<string>(LandOf(biome).Words);
			void Add(string word)
			{
				if (!words.Contains(word))
				{
					words.Add(word);
				}
			}
			if (biome != null)
			{
				float warmth = (biome.MinTemperature + biome.MaxTemperature) * 0.5f, wet = (biome.MinHumidity + biome.MaxHumidity) * 0.5f;
				if (!words.Contains("cold") && !words.Contains("hot"))
				{
					Add(warmth < -0.2f ? "cold" : warmth > 0.5f ? "hot" : "mild");
				}
				if (!words.Contains("wet") && wet < -0.4f) Add("dry");
				if (!words.Contains("dry") && wet > 0.75f) Add("wet");
				if (biome.ElevationTier == 4) Add("lowland");
				if (biome.ElevationTier >= 5 && biome.ElevationTier <= 8) Add("highland");
				if ((biome.Atmosphere & BiomeAtmosphereRequirement.Living) == 0) Add("airless");
			}
			foreach (BiomeBuildingStyle style in StylesOf(biome))
			{
				if (style.Weight >= 0.5f && !string.IsNullOrWhiteSpace(style.Style))
				{
					Add(style.Style.Trim().ToLowerInvariant());
				}
			}
			return words;
		}

		/// <summary>
		/// The styles a biome builds in when nobody has said otherwise: its land's, and the one its structure palette speaks for
		/// when the land does not have it (log walls are northern, reed roofs belong to the marshes).
		/// </summary>
		public static List<BiomeBuildingStyle> UsualStyles(BiomeTemplate biome)
		{
			var styles = new List<BiomeBuildingStyle>(LandOf(biome).Styles);
			if (biome == null || biome.StructurePalette?.Surfaces == null)
			{
				return styles;
			}
			foreach (BiomeStructureSurface surface in biome.StructurePalette.Surfaces)
			{
				string told = StyleOf(surface, biome.MaxTemperature <= 0.3f);
				if (told != null && !styles.Exists(s => s.Style == told))
				{
					styles.Add(new BiomeBuildingStyle(told, 0.3f));
				}
			}
			return styles;
		}

		/// <summary>The kits a biome's dungeons use when nobody has said otherwise: its suite's, else its land's.</summary>
		public static List<BiomeDungeonKit> UsualKits(BiomeTemplate biome)
		{
			IReadOnlyList<BiomeDungeonKit> suite = biome != null && SuiteKits != null ? SuiteKits(biome.name) : null;
			return new List<BiomeDungeonKit>(suite != null && suite.Count > 0 ? suite : LandOf(biome).Kits);
		}

		/// <summary>The style a wall or roof of a palette speaks for, or null.</summary>
		private static string StyleOf(BiomeStructureSurface surface, bool cold)
		{
			if (surface.Style != BiomeStructureStyle.Timber && surface.Style != BiomeStructureStyle.Stone)
			{
				return null;
			}
			bool wall = surface.Role == BiomeStructureRole.Wall, roof = surface.Role == BiomeStructureRole.Roof || surface.Role == BiomeStructureRole.ShingleRoof;
			if (!wall && !roof)
			{
				return null;
			}
			switch (surface.Material)
			{
				// Mud brick under thatch is the steppe's; a flat mud roof only lasts where it hardly rains.
				case BiomeStructureMaterial.Adobe: return roof && !cold ? Styles.Desert : Styles.Steppe;
				case BiomeStructureMaterial.Reed: return Styles.Swamp;
				case BiomeStructureMaterial.Log: return Styles.Northern;
				case BiomeStructureMaterial.Earth: return roof ? cold ? Styles.Northern : Styles.Steppe : null;
				case BiomeStructureMaterial.Bamboo: return Styles.Jungle;
				case BiomeStructureMaterial.Marble: return Styles.Elven;
				case BiomeStructureMaterial.BoneWork: return Styles.Blight;
				// Salt is built in the ice's blocks too, in the heat.
				case BiomeStructureMaterial.IceBlock: return cold ? Styles.Ice : null;
				default: return null;
			}
		}

		private static Land Find(string name)
		{
			foreach (Land land in Lands)
			{
				if (land.Name == name)
				{
					return land;
				}
			}
			throw new ArgumentException($"No land is called '{name}'.");
		}

		/// <summary>A name's words in small letters.</summary>
		private static List<string> NameWords(string name)
		{
			var words = new List<string>();
			if (string.IsNullOrEmpty(name))
			{
				return words;
			}
			int from = -1;
			for (int i = 0; i <= name.Length; i++)
			{
				bool letter = i < name.Length && char.IsLetter(name[i]);
				if (from >= 0 && (!letter || char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])))
				{
					words.Add(name.Substring(from, i - from).ToLowerInvariant());
					from = -1;
				}
				if (letter && from < 0)
				{
					from = i;
				}
			}
			return words;
		}

		/// <summary>Whether the words hold, one after another, words that begin as the wanted ones do.</summary>
		private static bool Names(List<string> words, string wanted)
		{
			string[] parts = wanted.Split(' ');
			for (int at = 0; at + parts.Length <= words.Count; at++)
			{
				bool all = true;
				for (int p = 0; p < parts.Length && all; p++)
				{
					all = words[at + p].StartsWith(parts[p], StringComparison.Ordinal);
				}
				if (all)
				{
					return true;
				}
			}
			return false;
		}

		// ── The lands ─────────────────────────────────────────────────

		private static List<Land> MakeLands()
		{
			var list = new List<Land>();

			// Places whose name says more than their climate does.
			Add("Ice palace", "ice palace", "cold snow ice palace", S(Styles.Ice, 1f, Styles.Elven, 0.5f),
				K(Kits.FrozenVault, 1f), In(Kits.Courtyard, 0.6f, BiomeKitPlace.Middle), In(Kits.IceCave, 0.6f, BiomeKitPlace.Deep), In(Kits.Snowfield, 0.5f, BiomeKitPlace.Start), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Ice ruins", "ice ruin", "cold snow ice ruin", S(Styles.Ice, 1f, Styles.Northern, 0.5f, Styles.Blight, 0.2f),
				K(Kits.FrozenVault, 1f), K(Kits.Crypt, 0.3f), In(Kits.Snowfield, 0.8f, BiomeKitPlace.Middle), In(Kits.IceCave, 0.7f, BiomeKitPlace.Deep), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));
			Add("Ice caves", "ice cave", "cold ice cave underground", S(Styles.Ice, 1f, Styles.Northern, 0.4f),
				K(Kits.IceCave, 1f), In(Kits.FrozenVault, 0.8f, BiomeKitPlace.End), In(Kits.CrystalCave, 0.5f, BiomeKitPlace.Deep), In(Kits.Snowfield, 0.5f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.3f, BiomeKitPlace.Start));
			Add("Lava tubes", "lava tube", "rock cave underground volcanic", S(Styles.Volcanic, 1f, Styles.Mountain, 0.4f),
				K(Kits.RockCave, 1f), K(Kits.LavaCave, 0.8f), In(Kits.EmberForge, 0.4f, BiomeKitPlace.End), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Fire caves", "volcanic cave,volcanic cavern", "hot volcanic cave underground", S(Styles.Volcanic, 1f),
				K(Kits.LavaCave, 1f), In(Kits.EmberForge, 0.8f, BiomeKitPlace.End), In(Kits.RockCave, 0.5f, BiomeKitPlace.Start), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Fire temple", "volcanic temple,volcanic ruin", "hot volcanic temple ruin", S(Styles.Volcanic, 1f),
				K(Kits.EmberForge, 1f), In(Kits.LavaCave, 0.8f, BiomeKitPlace.Deep), In(Kits.AshField, 0.6f, BiomeKitPlace.Middle), In(Kits.BoneCathedral, 0.3f, BiomeKitPlace.End));
			Add("Swamp caves", "swamp cave", "wet swamp cave underground", S(Styles.Swamp, 1f),
				K(Kits.FloodedCave, 1f), K(Kits.MossCave, 0.8f), In(Kits.DrownedHalls, 0.7f, BiomeKitPlace.End), In(Kits.Bog, 0.6f, BiomeKitPlace.Middle), In(Kits.CrystalCave, 0.2f, BiomeKitPlace.Secret));
			Add("Swamp ruins", "swamp ruin,swamp temple", "wet swamp ruin temple", S(Styles.Swamp, 1f, Styles.Blight, 0.3f),
				K(Kits.DrownedHalls, 1f), K(Kits.OvergrownRuin, 0.4f), In(Kits.Bog, 0.9f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.7f, BiomeKitPlace.Deep), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));
			Add("Jungle ruins", "jungle ruin,jungle temple", "hot wet forest jungle ruin temple", S(Styles.Jungle, 1f),
				K(Kits.OvergrownRuin, 1f), K(Kits.SunkenTemple, 0.8f), In(Kits.ForestFloor, 0.9f, BiomeKitPlace.Middle), In(Kits.MossCave, 0.7f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.4f, BiomeKitPlace.High));
			Add("Forest ruins", "forest ruin,elven", "forest woodland ruin", S(Styles.Temperate, 1f, Styles.Elven, 0.8f),
				K(Kits.OvergrownRuin, 1f), In(Kits.ForestFloor, 0.9f, BiomeKitPlace.Middle), In(Kits.MossCave, 0.6f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.6f, BiomeKitPlace.High), In(Kits.Crypt, 0.4f, BiomeKitPlace.End));
			Add("Castle", "castle", "castle grass", S(Styles.Temperate, 1f, Styles.Mountain, 0.4f),
				K(Kits.FallenKeep, 1f), In(Kits.Courtyard, 1f, BiomeKitPlace.Middle), In(Kits.Crypt, 0.7f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.3f, BiomeKitPlace.Secret));
			Add("Fortress", "fortress", "castle rock mountain", S(Styles.Mountain, 1f, Styles.Temperate, 0.6f, Styles.Northern, 0.3f),
				K(Kits.FallenKeep, 1f), K(Kits.MountainHold, 0.8f), In(Kits.Courtyard, 0.9f, BiomeKitPlace.Middle), In(Kits.Crypt, 0.4f, BiomeKitPlace.Deep), In(Kits.OldMine, 0.3f, BiomeKitPlace.Secret));
			Add("Palace", "marble,palace", "palace grass", S(Styles.Mediterranean, 1f, Styles.Elven, 0.8f),
				K(Kits.SunkenTemple, 1f), In(Kits.Courtyard, 1f, BiomeKitPlace.Middle), In(Kits.Crypt, 0.6f, BiomeKitPlace.Deep), In(Kits.CrystalCave, 0.3f, BiomeKitPlace.Secret));

			// Worlds nobody can breathe on.
			Add("Sea under ice", "subsurface", "cold sea water ice underground", S(Styles.Ice, 1f, Styles.Volcanic, 0.3f),
				K(Kits.FloodedCave, 1f), In(Kits.IceCave, 0.9f, BiomeKitPlace.High), In(Kits.LavaCave, 0.6f, BiomeKitPlace.Deep), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Frozen world", "cryo,tholin,methane,nitrogen,ice geyser,tidal", "cold snow ice airless", S(Styles.Ice, 1f, Styles.Mountain, 0.3f),
				K(Kits.IceCave, 1f), K(Kits.RockCave, 0.4f), In(Kits.CrystalCave, 0.7f, BiomeKitPlace.Deep), In(Kits.FrozenVault, 0.6f, BiomeKitPlace.End), In(Kits.Snowfield, 0.6f, BiomeKitPlace.Middle));
			Add("Baked world", "runaway,radiation,sulphuric", "hot dry rock airless volcanic", S(Styles.Volcanic, 1f, Styles.Mountain, 0.4f),
				K(Kits.RockCave, 1f), K(Kits.EmberForge, 0.6f), In(Kits.LavaCave, 0.7f, BiomeKitPlace.Deep), In(Kits.AshField, 0.6f, BiomeKitPlace.Middle), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Dust sea", "dust", "dry dust sand rock airless", S(Styles.Mountain, 1f, Styles.Desert, 0.4f),
				K(Kits.SandCave, 1f), K(Kits.RockCave, 0.6f), In(Kits.MountainHold, 0.6f, BiomeKitPlace.End), In(Kits.DesertHollow, 0.6f, BiomeKitPlace.Middle), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Airless rock", "regolith,rille,impact,moon", "dry rock airless", S(Styles.Mountain, 1f),
				K(Kits.RockCave, 1f), K(Kits.MountainHold, 0.8f), In(Kits.CrystalCave, 0.6f, BiomeKitPlace.Deep), In(Kits.AshField, 0.3f, BiomeKitPlace.Middle));

			// Fire and ruin.
			Add("Lava country", "volcan,lava,magma,molten,sulphur,ash,basalt,ember,scorch", "hot dry rock ash volcanic", S(Styles.Volcanic, 1f, Styles.Mountain, 0.2f),
				K(Kits.EmberForge, 1f), K(Kits.LavaCave, 0.8f), In(Kits.AshField, 0.9f, BiomeKitPlace.Middle), In(Kits.OldMine, 0.3f, BiomeKitPlace.Start), In(Kits.CrystalCave, 0.3f, BiomeKitPlace.Secret));
			Add("Wasteland", "waste,blight,corrupt,wither,dead,bone,grave", "dry rock ash blight dead", S(Styles.Blight, 1f, Styles.Volcanic, 0.2f),
				K(Kits.BoneCathedral, 1f), K(Kits.Crypt, 0.6f), In(Kits.AshField, 0.9f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.5f, BiomeKitPlace.Deep), In(Kits.EmberForge, 0.3f, BiomeKitPlace.End));

			// Cold country.
			Add("Frozen sea", "ice shelf,sea ice,pack ice", "cold snow ice coast sea", S(Styles.Ice, 1f, Styles.Northern, 0.5f, Styles.Coastal, 0.3f),
				K(Kits.IceCave, 1f), K(Kits.FrozenVault, 0.8f), In(Kits.Snowfield, 0.9f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.6f, BiomeKitPlace.Deep));
			Add("Ice and snow", "ice,glacier,snow,permanent,frozen,frost,polar,arctic", "cold snow ice", S(Styles.Ice, 1f, Styles.Northern, 0.8f),
				K(Kits.FrozenVault, 1f), K(Kits.IceCave, 0.9f), In(Kits.Snowfield, 1f, BiomeKitPlace.Middle), In(Kits.CrystalCave, 0.3f, BiomeKitPlace.Secret), In(Kits.Crypt, 0.3f, BiomeKitPlace.Deep));
			Add("Tundra", "tundra", "cold snow grass", S(Styles.Northern, 1f, Styles.Ice, 0.2f),
				K(Kits.FrozenVault, 0.8f), K(Kits.Crypt, 0.8f), In(Kits.Snowfield, 0.9f, BiomeKitPlace.Middle), In(Kits.IceCave, 0.7f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.4f, BiomeKitPlace.Start));
			Add("Northern forest", "taiga,boreal", "cold snow forest pine", S(Styles.Northern, 1f, Styles.Temperate, 0.2f),
				K(Kits.OvergrownRuin, 1f), K(Kits.Crypt, 0.5f), K(Kits.OldMine, 0.5f), In(Kits.ForestFloor, 0.8f, BiomeKitPlace.Middle), In(Kits.MossCave, 0.5f, BiomeKitPlace.Deep), In(Kits.Snowfield, 0.5f, BiomeKitPlace.High));
			Add("Geysers", "geyser,hot spring", "cold rock spring", S(Styles.Northern, 1f, Styles.Mountain, 0.5f),
				K(Kits.MountainHold, 1f), K(Kits.RockCave, 0.7f), In(Kits.FloodedCave, 0.8f, BiomeKitPlace.Deep), In(Kits.MeadowRuins, 0.5f, BiomeKitPlace.Middle), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));

			// Wet country.
			Add("Mangrove", "mangrove", "hot wet swamp coast forest jungle", S(Styles.Jungle, 1f, Styles.Coastal, 0.5f, Styles.Swamp, 0.4f),
				K(Kits.DrownedHalls, 1f), K(Kits.OvergrownRuin, 0.6f), In(Kits.Bog, 0.8f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.8f, BiomeKitPlace.Deep));
			Add("Peat bog", "peat,moor,heath", "cold wet swamp moor", S(Styles.Northern, 1f, Styles.Swamp, 0.8f),
				K(Kits.DrownedHalls, 1f), K(Kits.Crypt, 0.8f), In(Kits.Bog, 1f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.5f, BiomeKitPlace.Deep), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));
			Add("Swamp", "swamp,marsh,bog,wetland,fen,mire", "wet swamp", S(Styles.Swamp, 1f, Styles.Temperate, 0.2f),
				K(Kits.DrownedHalls, 1f), K(Kits.OvergrownRuin, 0.4f), In(Kits.Bog, 1f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.7f, BiomeKitPlace.Deep), In(Kits.MossCave, 0.3f, BiomeKitPlace.Start));
			Add("Estuary", "estuary,delta", "wet swamp coast river", S(Styles.Coastal, 1f, Styles.Swamp, 0.6f, Styles.Temperate, 0.3f),
				K(Kits.DrownedHalls, 1f), K(Kits.FallenKeep, 0.5f), In(Kits.Bog, 0.8f, BiomeKitPlace.Middle), In(Kits.FloodedCave, 0.7f, BiomeKitPlace.Deep));

			// Water and its edges. The seas have no place under the sky: they lie under water.
			Add("Warm sea", "coral,reef,lagoon", "hot sea water coast reef", S(Styles.Coastal, 1f, Styles.Jungle, 0.5f),
				K(Kits.DrownedHalls, 1f), K(Kits.FloodedCave, 0.9f), In(Kits.CrystalCave, 0.6f, BiomeKitPlace.Deep), In(Kits.SunkenTemple, 0.6f, BiomeKitPlace.End));
			Add("Inland water", "lake,river", "wet water river lake", S(Styles.Temperate, 1f, Styles.Coastal, 0.6f),
				K(Kits.DrownedHalls, 1f), K(Kits.FloodedCave, 0.8f), In(Kits.OvergrownRuin, 0.4f, BiomeKitPlace.Start), In(Kits.MossCave, 0.4f, BiomeKitPlace.High));
			Add("Rocky coast", "rocky coast,coastal cliff", "rock coast", S(Styles.Coastal, 1f, Styles.Northern, 0.4f, Styles.Temperate, 0.2f),
				K(Kits.FloodedCave, 1f), K(Kits.FallenKeep, 0.8f), In(Kits.DrownedHalls, 0.7f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.5f, BiomeKitPlace.High), In(Kits.RockCave, 0.5f, BiomeKitPlace.Start));
			Add("Beach", "beach,shore,strand", "sand coast", S(Styles.Coastal, 1f, Styles.Mediterranean, 0.4f),
				K(Kits.FloodedCave, 1f), K(Kits.DrownedHalls, 0.8f), In(Kits.SandCave, 0.6f, BiomeKitPlace.Start), In(Kits.FallenKeep, 0.4f, BiomeKitPlace.High), In(Kits.CrystalCave, 0.2f, BiomeKitPlace.Secret));
			Add("Sea", "abyss,ocean,sea,coastal water,underwater,deep", "sea water", S(Styles.Coastal, 1f),
				K(Kits.DrownedHalls, 1f), K(Kits.FloodedCave, 0.9f), In(Kits.RockCave, 0.4f, BiomeKitPlace.High), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Deep), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));

			// Hot and dry country.
			Add("Salt", "salt", "hot dry salt desert", S(Styles.Desert, 1f),
				K(Kits.SunkenTemple, 1f), K(Kits.CrystalCave, 0.8f), In(Kits.DesertHollow, 0.8f, BiomeKitPlace.Middle), In(Kits.SandCave, 0.5f, BiomeKitPlace.Deep));
			Add("Oasis", "oasis", "hot desert sand palm water", S(Styles.Desert, 1f, Styles.Mediterranean, 0.4f),
				K(Kits.SunkenTemple, 1f), In(Kits.FloodedCave, 0.7f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.6f, BiomeKitPlace.High), In(Kits.DesertHollow, 0.6f, BiomeKitPlace.Middle), In(Kits.SandCave, 0.5f, BiomeKitPlace.Start));
			Add("High desert", "high desert", "dry desert sand rock mountain", S(Styles.Desert, 1f, Styles.Mountain, 0.5f, Styles.Steppe, 0.4f),
				K(Kits.SunkenTemple, 1f), K(Kits.MountainHold, 0.4f), In(Kits.DesertHollow, 0.9f, BiomeKitPlace.Middle), In(Kits.SandCave, 0.7f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.4f, BiomeKitPlace.Start));
			Add("Badlands", "badland,mesa,canyon", "hot dry desert rock", S(Styles.Desert, 1f, Styles.Steppe, 0.3f),
				K(Kits.SandCave, 1f), K(Kits.SunkenTemple, 0.8f), K(Kits.OldMine, 0.6f), In(Kits.DesertHollow, 0.9f, BiomeKitPlace.Middle), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));
			Add("Scrubland", "scrub,chaparral", "hot dry scrub", S(Styles.Desert, 1f, Styles.Mediterranean, 0.6f),
				K(Kits.SunkenTemple, 1f), K(Kits.OldMine, 0.6f), In(Kits.DesertHollow, 0.8f, BiomeKitPlace.Middle), In(Kits.SandCave, 0.6f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.3f, BiomeKitPlace.Start));
			Add("Desert", "desert,dune,sand,erg,arid", "hot dry desert sand", S(Styles.Desert, 1f),
				K(Kits.SunkenTemple, 1f), K(Kits.SandCave, 0.7f), In(Kits.DesertHollow, 1f, BiomeKitPlace.Middle), In(Kits.Crypt, 0.3f, BiomeKitPlace.Deep), In(Kits.CrystalCave, 0.2f, BiomeKitPlace.Secret));
			Add("Savanna", "savanna", "hot dry grass", S(Styles.Desert, 0.8f, Styles.Jungle, 0.8f, Styles.Steppe, 0.4f),
				K(Kits.SunkenTemple, 0.8f), K(Kits.RockCave, 0.7f), K(Kits.FallenKeep, 0.4f), In(Kits.MeadowRuins, 0.8f, BiomeKitPlace.Middle), In(Kits.SandCave, 0.4f, BiomeKitPlace.Deep));

			// Hot and wet country.
			Add("Bamboo forest", "bamboo", "hot wet forest bamboo", S(Styles.Jungle, 1f, Styles.Mountain, 0.5f, Styles.Elven, 0.4f),
				K(Kits.OvergrownRuin, 1f), K(Kits.MossCave, 0.4f), In(Kits.Courtyard, 0.8f, BiomeKitPlace.Middle), In(Kits.ForestFloor, 0.7f, BiomeKitPlace.Start), In(Kits.MountainHold, 0.3f, BiomeKitPlace.High));
			Add("Jungle", "jungle,rainforest,tropic", "hot wet forest jungle", S(Styles.Jungle, 1f),
				K(Kits.OvergrownRuin, 1f), K(Kits.MossCave, 0.6f), In(Kits.ForestFloor, 1f, BiomeKitPlace.Middle), In(Kits.SunkenTemple, 0.5f, BiomeKitPlace.End), In(Kits.FloodedCave, 0.5f, BiomeKitPlace.Deep));

			// High country.
			Add("Karst", "karst", "rock mountain cave", S(Styles.Mountain, 1f, Styles.Mediterranean, 0.5f),
				K(Kits.RockCave, 1f), K(Kits.MountainHold, 0.6f), In(Kits.FloodedCave, 0.9f, BiomeKitPlace.Deep), In(Kits.MossCave, 0.5f, BiomeKitPlace.High), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("High pasture", "alpine meadow", "cold mountain grass", S(Styles.Mountain, 1f, Styles.Northern, 0.4f),
				K(Kits.MountainHold, 1f), K(Kits.OldMine, 0.6f), In(Kits.MeadowRuins, 0.9f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.6f, BiomeKitPlace.Deep));
			Add("High mountain", "alpine,summit,peak", "cold snow rock mountain", S(Styles.Mountain, 1f, Styles.Northern, 0.6f),
				K(Kits.MountainHold, 1f), K(Kits.OldMine, 0.4f), In(Kits.Snowfield, 0.8f, BiomeKitPlace.High), In(Kits.IceCave, 0.6f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.5f, BiomeKitPlace.Start));
			Add("Mountainside", "mountain", "forest rock mountain", S(Styles.Mountain, 1f, Styles.Temperate, 0.3f),
				K(Kits.MountainHold, 1f), K(Kits.OldMine, 0.6f), In(Kits.ForestFloor, 0.6f, BiomeKitPlace.Start), In(Kits.RockCave, 0.7f, BiomeKitPlace.Deep), In(Kits.MossCave, 0.4f, BiomeKitPlace.Middle));
			Add("Bare mountain", "rocky,scree,crag,crater,barren", "dry rock mountain", S(Styles.Mountain, 1f, Styles.Steppe, 0.2f),
				K(Kits.MountainHold, 1f), K(Kits.RockCave, 0.8f), K(Kits.OldMine, 0.5f), In(Kits.Courtyard, 0.4f, BiomeKitPlace.High), In(Kits.CrystalCave, 0.4f, BiomeKitPlace.Secret));
			Add("Caves", "cave,cavern,tunnel,underground", "rock cave underground", S(Styles.Mountain, 1f),
				K(Kits.RockCave, 1f), K(Kits.OldMine, 0.7f), In(Kits.FloodedCave, 0.6f, BiomeKitPlace.Deep), In(Kits.MossCave, 0.4f, BiomeKitPlace.Start), In(Kits.CrystalCave, 0.5f, BiomeKitPlace.Secret));
			Add("Hills", "hill", "grass vineyard", S(Styles.Mediterranean, 1f, Styles.Mountain, 0.5f, Styles.Temperate, 0.5f),
				K(Kits.FallenKeep, 1f), K(Kits.OldMine, 0.5f), In(Kits.MeadowRuins, 0.8f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.6f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.3f, BiomeKitPlace.High));
			Add("Valley", "valley,dale", "grass forest river", S(Styles.Temperate, 1f, Styles.Mountain, 0.6f),
				K(Kits.FallenKeep, 1f), K(Kits.OldMine, 0.5f), In(Kits.MeadowRuins, 0.9f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.6f, BiomeKitPlace.Deep), In(Kits.Crypt, 0.4f, BiomeKitPlace.End));

			// Mild country.
			Add("Woodland", "woodland,grove", "forest woodland grass", S(Styles.Temperate, 1f, Styles.Elven, 0.2f),
				K(Kits.OvergrownRuin, 1f), K(Kits.FallenKeep, 0.6f), In(Kits.ForestFloor, 0.9f, BiomeKitPlace.Middle), In(Kits.MossCave, 0.5f, BiomeKitPlace.Deep), In(Kits.MeadowRuins, 0.4f, BiomeKitPlace.High));
			Add("Forest", "forest,wood", "forest woodland", S(Styles.Temperate, 1f, Styles.Elven, 0.3f),
				K(Kits.OvergrownRuin, 1f), K(Kits.Crypt, 0.3f), In(Kits.ForestFloor, 1f, BiomeKitPlace.Middle), In(Kits.MossCave, 0.7f, BiomeKitPlace.Deep), In(Kits.RockCave, 0.3f, BiomeKitPlace.Start));
			Add("Farmland", "farm,field", "grass farm", S(Styles.Temperate, 1f),
				K(Kits.Crypt, 1f), K(Kits.FallenKeep, 0.8f), In(Kits.MeadowRuins, 0.9f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.4f, BiomeKitPlace.Deep), In(Kits.OldMine, 0.3f, BiomeKitPlace.Start));
			Add("Steppe", "steppe", "dry grass steppe", S(Styles.Steppe, 1f, Styles.Northern, 0.2f),
				K(Kits.Crypt, 1f), K(Kits.FallenKeep, 0.5f), In(Kits.MeadowRuins, 0.8f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.5f, BiomeKitPlace.Deep), In(Kits.BoneCathedral, 0.2f, BiomeKitPlace.End));
			Add("Grassland", "grass,plain,meadow,prairie", "grass", S(Styles.Temperate, 1f, Styles.Steppe, 0.6f),
				K(Kits.FallenKeep, 1f), K(Kits.Crypt, 0.6f), In(Kits.MeadowRuins, 1f, BiomeKitPlace.Middle), In(Kits.RockCave, 0.4f, BiomeKitPlace.Deep), In(Kits.Courtyard, 0.3f, BiomeKitPlace.High));
			return list;

			void Add(string name, string namedBy, string words, BiomeBuildingStyle[] styles, params BiomeDungeonKit[] kits)
			{
				list.Add(new Land { Name = name, NamedBy = namedBy.Split(','), Words = words.Split(' '), Styles = styles, Kits = kits });
			}
		}

		private static BiomeBuildingStyle[] S(string a, float weightA, string b = null, float weightB = 0f, string c = null, float weightC = 0f)
		{
			var styles = new List<BiomeBuildingStyle> { new BiomeBuildingStyle(a, weightA) };
			if (b != null) styles.Add(new BiomeBuildingStyle(b, weightB));
			if (c != null) styles.Add(new BiomeBuildingStyle(c, weightC));
			return styles.ToArray();
		}

		/// <summary>A kit a whole dungeon can be built of.</summary>
		private static BiomeDungeonKit K(string kit, float weight) => new BiomeDungeonKit(kit, weight);

		/// <summary>A kit for one part of a dungeon: about half as much of it as the main one, and only a room or two behind a false wall.</summary>
		private static BiomeDungeonKit In(string kit, float weight, BiomeKitPlace where)
		{
			return new BiomeDungeonKit(kit, weight, where, where == BiomeKitPlace.Secret ? 0.15f : 0.5f);
		}
	}
}
