using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FishMMO.Shared.Biomes
{
	/// <summary>What a structure is there for: the part it plays in a place, whatever it looks like.</summary>
	/// <remarks>Append-only: the values are serialized.</remarks>
	public enum BiomeBuildingRole : byte
	{
		/// <summary>Where people live.</summary>
		Home,
		/// <summary>Barns, sheds, granaries, pens: what a farm needs besides its house.</summary>
		Farm,
		/// <summary>Smithies, mills, kilns, sawmills: where things are made.</summary>
		Workshop,
		/// <summary>Shops, inns, market halls, warehouses.</summary>
		Trade,
		/// <summary>Town halls, libraries, barracks, guard houses.</summary>
		Civic,
		/// <summary>Keeps, castles, palaces, forts.</summary>
		Stronghold,
		/// <summary>Watchtowers, wizards' towers, lighthouses.</summary>
		Tower,
		/// <summary>Curtain walls, palisades, barriers.</summary>
		Wall,
		/// <summary>Gatehouses and gates.</summary>
		Gate,
		Bridge,
		/// <summary>Piers, slipways, dockyards.</summary>
		Harbour,
		/// <summary>Anything that floats, sails or flies.</summary>
		Ship,
		/// <summary>Statues, pillars, obelisks, standing stones.</summary>
		Monument,
		/// <summary>Shrines, temples, churches, altars.</summary>
		Sacred,
		/// <summary>Graves, barrows, crypts, mausoleums.</summary>
		Tomb,
		/// <summary>Tents, lean-tos, huts for a season.</summary>
		Camp,
		/// <summary>Lamp posts, braziers, beacons.</summary>
		Light,
		/// <summary>Wells, fountains, troughs, channels.</summary>
		Water,
		/// <summary>Mine mouths, headframes, quarries.</summary>
		Mine,
		/// <summary>What is left of any of them.</summary>
		Ruin,
		/// <summary>Fences, signs, carts, stalls: what stands about.</summary>
		Furniture,
		/// <summary>Gates and rings that lead somewhere else.</summary>
		Portal,
		/// <summary>The way into a dungeon, as it looks from outside.</summary>
		Entrance,
		/// <summary>Where beasts and monsters live.</summary>
		Lair,
		/// <summary>Beds, tables, shelves: what stands in a room.</summary>
		Indoors,
	}

	/// <summary>Where in a dungeon a kit is used.</summary>
	/// <remarks>
	/// The dungeon generator's own list of places, member for member and in the same order: this module is loaded where that
	/// one is not. Append-only: the values are serialized.
	/// </remarks>
	public enum BiomeKitPlace : byte
	{
		Anywhere,
		/// <summary>By the entrance.</summary>
		Start,
		Middle,
		/// <summary>Round the boss.</summary>
		End,
		/// <summary>On the lowest floors.</summary>
		Deep,
		/// <summary>On the highest floors.</summary>
		High,
		/// <summary>Behind the false walls.</summary>
		Secret,
	}

	/// <summary>A style a biome's houses and structures are built in, and how often.</summary>
	[Serializable]
	public struct BiomeBuildingStyle
	{
		[Tooltip("The structure style's id: temperate, northern, desert…")]
		public string Style;
		[Tooltip("How often it is picked next to the biome's other styles. 0: never.")]
		[Min(0f)] public float Weight;

		public BiomeBuildingStyle(string style, float weight)
		{
			Style = style;
			Weight = weight;
		}

		/// <summary>As the authoring marks and reports it: "northern×0.5".</summary>
		public override string ToString() => (Style ?? "<none>") + "×" + Weight.ToString("R", CultureInfo.InvariantCulture);
	}

	/// <summary>A type of structure a biome uses for a role, and how often.</summary>
	[Serializable]
	public struct BiomeStructureType
	{
		public BiomeBuildingRole Role;
		[Tooltip("The structure type's id, as the Structures page lists it.")]
		public string Type;
		[Tooltip("How often it is picked next to the role's other types. 0: never.")]
		[Min(0f)] public float Weight;

		public BiomeStructureType(BiomeBuildingRole role, string type, float weight)
		{
			Role = role;
			Type = type;
			Weight = weight;
		}

		public override string ToString() => Role + "/" + (Type ?? "<none>") + "×" + Weight.ToString("R", CultureInfo.InvariantCulture);
	}

	/// <summary>A kit a biome's dungeons are built from.</summary>
	[Serializable]
	public struct BiomeDungeonKit
	{
		[Tooltip("The dungeon kit's id: its name on the Dungeons page.")]
		public string Kit;
		[Tooltip("How often a dungeon here uses it, next to the biome's other kits. 0: never.")]
		[Min(0f)] public float Weight;
		[Tooltip("How much of a dungeon that uses it is built of it, next to the dungeon's other kits.")]
		[Min(0f)] public float Share;
		[Tooltip("The part of the dungeon it is used in. A dungeon's main kit is always one that may stand anywhere.")]
		public BiomeKitPlace Where;

		public BiomeDungeonKit(string kit, float weight, BiomeKitPlace where = BiomeKitPlace.Anywhere, float share = 1f)
		{
			Kit = kit;
			Weight = weight;
			Share = share;
			Where = where;
		}

		public override string ToString() => (Kit ?? "<none>") + "×" + Weight.ToString("R", CultureInfo.InvariantCulture) + "×" + Where + "×"
			+ Share.ToString("R", CultureInfo.InvariantCulture);
	}

	/// <summary>The kits of one dungeon: the first is its main one, and the shares add up to 1.</summary>
	public sealed class BiomeDungeonMix
	{
		public readonly List<BiomeDungeonKit> Kits = new List<BiomeDungeonKit>();
		/// <summary>How often the dungeon changes from one kit to another.</summary>
		public int Changes;

		public override string ToString() => string.Join(" + ", Kits.ConvertAll(k => k.Where == BiomeKitPlace.Anywhere ? k.Kit : $"{k.Kit} ({k.Where})"));
	}

	/// <summary>A structure type as the structures module makes it known here (<see cref="BiomeBuildings.KnownTypes"/>).</summary>
	public sealed class BiomeTypeOffer
	{
		public readonly string Id;
		public readonly BiomeBuildingRole Role;
		/// <summary>Words of the lands it belongs to (<see cref="BiomeBuildings.Suits"/>); none: every land.</summary>
		public readonly IReadOnlyList<string> Lands;

		public BiomeTypeOffer(string id, BiomeBuildingRole role, params string[] lands)
		{
			Id = id;
			Role = role;
			Lands = lands ?? Array.Empty<string>();
		}
	}

	/// <summary>
	/// What is built in a biome: the style of its houses, the types of structure it uses and the kits of its dungeons.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The biome's own lists decide. Where one is empty the answer comes from the kind of land the biome is
	/// (<see cref="LandOf"/>: by the words of its name, else by its climate, else temperate grassland), so a biome somebody made
	/// this minute has houses and dungeons too. The biome art authoring writes those same answers into the templates, where they
	/// can be edited.
	/// </para>
	/// <para>
	/// Everything is named by id. Every client loads every biome, and a reference would load every kit with it.
	/// </para>
	/// <para>
	/// A seed always gives the same answer, on every platform: server and clients each build a random dungeon for themselves.
	/// Choices are therefore made in whole numbers.
	/// </para>
	/// </remarks>
	public static partial class BiomeBuildings
	{
		/// <summary>The style ids the lands name. A style's id is what the structures module registers it under.</summary>
		public static class Styles
		{
			public const string Temperate = "temperate", Northern = "northern", Desert = "desert", Mediterranean = "mediterranean", Jungle = "jungle", Swamp = "swamp",
				Mountain = "mountain", Steppe = "steppe", Coastal = "coastal", Volcanic = "volcanic", Ice = "ice", Elven = "elven", Blight = "blight";

			public static readonly IReadOnlyList<string> All = new[] { Temperate, Northern, Desert, Mediterranean, Jungle, Swamp, Mountain, Steppe, Coastal, Volcanic, Ice, Elven, Blight };
		}

		/// <summary>The dungeon kit ids the lands name: the kits that belong to no biome in particular.</summary>
		public static class Kits
		{
			public const string Crypt = "Crypt", FallenKeep = "Fallen Keep", MountainHold = "Mountain Hold", SunkenTemple = "Sunken Temple", OvergrownRuin = "Overgrown Ruin",
				DrownedHalls = "Drowned Halls", FrozenVault = "Frozen Vault", EmberForge = "Ember Forge", OldMine = "Old Mine", BoneCathedral = "Bone Cathedral";
			public const string RockCave = "Rock Cave", IceCave = "Ice Cave", MossCave = "Moss Cave", LavaCave = "Lava Cave", SandCave = "Sand Cave", CrystalCave = "Crystal Cave",
				FloodedCave = "Flooded Cave";
			public const string Snowfield = "Snowfield", ForestFloor = "Forest Floor", DesertHollow = "Desert Hollow", AshField = "Ash Field", Bog = "Bog", MeadowRuins = "Meadow Ruins",
				Courtyard = "Courtyard";

			/// <summary>Halls built by somebody.</summary>
			public static readonly IReadOnlyList<string> Built = new[] { Crypt, FallenKeep, MountainHold, SunkenTemple, OvergrownRuin, DrownedHalls, FrozenVault, EmberForge, OldMine, BoneCathedral };
			public static readonly IReadOnlyList<string> Caves = new[] { RockCave, IceCave, MossCave, LavaCave, SandCave, CrystalCave, FloodedCave };
			/// <summary>Places under the sky.</summary>
			public static readonly IReadOnlyList<string> Open = new[] { Snowfield, ForestFloor, DesertHollow, AshField, Bog, MeadowRuins, Courtyard };
		}

		/// <summary>The most kits one dungeon is built from.</summary>
		public const int MaximumKits = 4;

		// A different number for each question, so a seed's style says nothing about its dungeon.
		private const ulong StyleSalt = 0x5354594C45UL, TypeSalt = 0x54595045UL, KitSalt = 0x4B495453UL;

		private static IReadOnlyList<BiomeTypeOffer> knownTypes = Array.Empty<BiomeTypeOffer>();

		/// <summary>
		/// Every structure type there is, set by the structures module when it starts: this module cannot see that one. Until
		/// then only the types a biome names itself are known.
		/// </summary>
		public static IReadOnlyList<BiomeTypeOffer> KnownTypes
		{
			get => knownTypes;
			set => knownTypes = value ?? Array.Empty<BiomeTypeOffer>();
		}

		/// <summary>
		/// The kits of the dungeon suite made for a biome, by the biome's asset name; null or empty when it has none. Set in the
		/// editor by the dungeons module, so that the authoring writes them into the templates; the game reads them there.
		/// </summary>
		public static Func<string, IReadOnlyList<BiomeDungeonKit>> SuiteKits;

		// ── Styles ────────────────────────────────────────────────────

		/// <summary>The styles of a biome's buildings: its own, else its land's. Never empty.</summary>
		public static IReadOnlyList<BiomeBuildingStyle> StylesOf(BiomeTemplate biome)
		{
			List<BiomeBuildingStyle> own = biome != null ? biome.BuildingStyles : null;
			return own != null && own.Exists(s => Usable(s.Style, s.Weight)) ? own : UsualStyles(biome);
		}

		/// <summary>
		/// The style a building is built in. <paramref name="exists"/> says which styles there are (null: all); a biome none of
		/// whose styles exists is built in the temperate one.
		/// </summary>
		public static string StyleFor(BiomeTemplate biome, long seed, Func<string, bool> exists = null)
		{
			IReadOnlyList<BiomeBuildingStyle> styles = StylesOf(biome);
			var weights = new long[styles.Count];
			for (int i = 0; i < weights.Length; i++)
			{
				weights[i] = Usable(styles[i].Style, styles[i].Weight) && (exists == null || exists(styles[i].Style)) ? Thousandths(styles[i].Weight) : 0;
			}
			int picked = Pick(weights, Mix(seed, StyleSalt));
			return picked >= 0 ? styles[picked].Style : Styles.Temperate;
		}

		// ── Structure types ───────────────────────────────────────────

		/// <summary>
		/// The types of structure a biome uses for a role, with their weights: the ones it names; else every known type whose
		/// lands suit it; else, so that a place always gets its bridge, every known type of the role. Empty only when there is no
		/// type of that role at all.
		/// </summary>
		public static List<BiomeStructureType> TypesFor(BiomeTemplate biome, BiomeBuildingRole role)
		{
			var types = new List<BiomeStructureType>();
			if (biome != null)
			{
				foreach (BiomeStructureType own in biome.StructureTypes)
				{
					if (own.Role == role && Usable(own.Type, own.Weight))
					{
						types.Add(own);
					}
				}
			}
			for (int pass = 0; pass < 2 && types.Count == 0; pass++)
			{
				foreach (BiomeTypeOffer offer in knownTypes)
				{
					if (offer.Role == role && (pass == 1 || Suits(biome, offer.Lands)))
					{
						types.Add(new BiomeStructureType(role, offer.Id, 1f));
					}
				}
			}
			return types;
		}

		/// <summary>One of a role's types (<see cref="TypesFor"/>), or null when there is none.</summary>
		public static string TypeFor(BiomeTemplate biome, BiomeBuildingRole role, long seed)
		{
			List<BiomeStructureType> types = TypesFor(biome, role);
			var weights = new long[types.Count];
			for (int i = 0; i < weights.Length; i++)
			{
				weights[i] = Thousandths(types[i].Weight);
			}
			int picked = Pick(weights, Mix(seed, TypeSalt + (ulong)role));
			return picked >= 0 ? types[picked].Type : null;
		}

		/// <summary>
		/// Whether something made for these lands belongs in a biome. A land is a word of the biome's name ("fen" does for
		/// "Fenland"), one of the words of <see cref="WordsOf"/> (cold, wet, forest, coast…) or the id of a style the biome often
		/// builds in. "any", or no land at all, suits every biome.
		/// </summary>
		public static bool Suits(BiomeTemplate biome, IReadOnlyList<string> lands)
		{
			if (lands == null || lands.Count == 0)
			{
				return true;
			}
			List<string> words = WordsOf(biome);
			List<string> name = NameWords(biome != null ? biome.name : null);
			foreach (string land in lands)
			{
				if (string.IsNullOrWhiteSpace(land))
				{
					continue;
				}
				string wanted = land.Trim().ToLowerInvariant();
				if (wanted == "any" || words.Contains(wanted) || Names(name, wanted))
				{
					return true;
				}
			}
			return false;
		}

		// ── Dungeons ──────────────────────────────────────────────────

		/// <summary>The kits of a biome's dungeons: its own, else its suite's, else its land's. Never empty.</summary>
		public static IReadOnlyList<BiomeDungeonKit> DungeonKitsOf(BiomeTemplate biome)
		{
			List<BiomeDungeonKit> own = biome != null ? biome.DungeonKits : null;
			return own != null && own.Exists(k => Usable(k.Kit, k.Weight)) ? own : UsualKits(biome);
		}

		/// <summary>
		/// The kits one dungeon is built from: a main one, and up to three that join it, each in its own part of the dungeon.
		/// <paramref name="exists"/> says which kits there are (null: all). Never empty: a biome none of whose kits exists gets a
		/// fallen keep.
		/// </summary>
		public static BiomeDungeonMix DungeonMixFor(BiomeTemplate biome, long seed, Func<string, bool> exists = null)
		{
			IReadOnlyList<BiomeDungeonKit> kits = DungeonKitsOf(biome);
			ulong random = Mix(seed, KitSalt);
			var weights = new long[kits.Count];
			bool main = false;
			int usable = 0;
			for (int i = 0; i < weights.Length; i++)
			{
				if (Usable(kits[i].Kit, kits[i].Weight) && (exists == null || exists(kits[i].Kit)))
				{
					weights[i] = Thousandths(kits[i].Weight);
					main |= kits[i].Where == BiomeKitPlace.Anywhere;
					usable++;
				}
			}
			var mix = new BiomeDungeonMix();
			if (usable == 0)
			{
				mix.Kits.Add(new BiomeDungeonKit(Kits.FallenKeep, 1f));
				return mix;
			}

			var first = (long[])weights.Clone();
			for (int i = 0; main && i < first.Length; i++)
			{
				if (kits[i].Where != BiomeKitPlace.Anywhere)
				{
					first[i] = 0;
				}
			}
			ulong roll = Next(ref random) % 100UL;
			int count = roll < 15UL ? 1 : roll < 50UL ? 2 : roll < 85UL ? 3 : MaximumKits;
			for (int n = 0; n < count; n++)
			{
				int picked = Pick(n == 0 ? first : weights, Next(ref random));
				if (picked < 0)
				{
					break;
				}
				BiomeDungeonKit kit = kits[picked];
				if (n == 0)
				{
					kit.Where = BiomeKitPlace.Anywhere;
				}
				mix.Kits.Add(kit);
				// One kit to a place, and none twice: two kits at the start would fight over the same few rooms.
				for (int i = 0; i < weights.Length; i++)
				{
					if (kits[i].Kit == kit.Kit || kit.Where != BiomeKitPlace.Anywhere && kits[i].Where == kit.Where)
					{
						weights[i] = 0;
					}
				}
			}

			// Shares in thousandths; what rounding leaves over is the main kit's.
			long total = 0, given = 0;
			foreach (BiomeDungeonKit kit in mix.Kits)
			{
				total += Math.Max(1, Thousandths(kit.Share));
			}
			for (int i = mix.Kits.Count - 1; i >= 0; i--)
			{
				BiomeDungeonKit kit = mix.Kits[i];
				long share = i > 0 ? Math.Max(1, Thousandths(kit.Share)) * 1000 / total : 1000 - given;
				given += share;
				kit.Share = share / 1000f;
				mix.Kits[i] = kit;
			}
			mix.Changes = mix.Kits.Count > 1 ? mix.Kits.Count - 1 + (int)(Next(ref random) % 3UL) : 0;
			return mix;
		}

		// ── Seeds ─────────────────────────────────────────────────────

		private static bool Usable(string id, float weight) => weight > 0f && !string.IsNullOrWhiteSpace(id);

		/// <summary>A weight as a whole number; a weight above 0 never becomes 0.</summary>
		private static long Thousandths(float weight) => weight > 0f ? Math.Max(1L, (long)Math.Round(Math.Min(weight, 1000f) * 1000.0)) : 0L;

		/// <summary>The index a random number falls on among weights, or -1 when all are 0.</summary>
		private static int Pick(long[] weights, ulong random)
		{
			long total = 0;
			foreach (long weight in weights)
			{
				total += weight;
			}
			if (total <= 0)
			{
				return -1;
			}
			long at = (long)(random % (ulong)total);
			for (int i = 0; i < weights.Length; i++)
			{
				at -= weights[i];
				if (at < 0)
				{
					return i;
				}
			}
			return -1;
		}

		private static ulong Mix(long seed, ulong salt)
		{
			ulong state = unchecked((ulong)seed + salt * 0x9E3779B97F4A7C15UL);
			return Next(ref state);
		}

		/// <summary>The next of a row of random numbers (splitmix64): whole-number steps only, the same everywhere.</summary>
		private static ulong Next(ref ulong state)
		{
			unchecked
			{
				state += 0x9E3779B97F4A7C15UL;
				ulong z = state;
				z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
				z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
				return z ^ (z >> 31);
			}
		}
	}
}
