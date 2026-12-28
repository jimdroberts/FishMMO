using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Biomes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.Biomes
{
	/// <summary>What stands in a biome: every biome answers, a seed always answers the same, and what somebody wrote by hand wins.</summary>
	public class BiomeBuildingsTests
	{
		private readonly List<BiomeTemplate> made = new List<BiomeTemplate>();
		private IReadOnlyList<BiomeTypeOffer> knownTypes;
		private Func<string, IReadOnlyList<BiomeDungeonKit>> suiteKits;

		[SetUp]
		public void Remember()
		{
			knownTypes = BiomeBuildings.KnownTypes;
			suiteKits = BiomeBuildings.SuiteKits;
			BiomeBuildings.SuiteKits = null;
		}

		[TearDown]
		public void Restore()
		{
			BiomeBuildings.KnownTypes = knownTypes;
			BiomeBuildings.SuiteKits = suiteKits;
			foreach (BiomeTemplate biome in made)
			{
				UnityEngine.Object.DestroyImmediate(biome);
			}
			made.Clear();
		}

		private BiomeTemplate Make(string name, float cold = -1f, float hot = 1f, float dry = -1f, float wet = 1f, int tier = 4)
		{
			var biome = ScriptableObject.CreateInstance<BiomeTemplate>();
			biome.name = name;
			biome.MinTemperature = cold;
			biome.MaxTemperature = hot;
			biome.MinHumidity = dry;
			biome.MaxHumidity = wet;
			biome.ElevationTier = tier;
			biome.Atmosphere = BiomeAtmosphereRequirement.Living;
			made.Add(biome);
			return biome;
		}

		private static List<BiomeTemplate> Project()
		{
			return AssetDatabase.FindAssets("t:" + nameof(BiomeTemplate)).Select(g => AssetDatabase.LoadAssetAtPath<BiomeTemplate>(AssetDatabase.GUIDToAssetPath(g)))
				.Where(b => b != null).ToList();
		}

		[Test]
		public void EveryBiomeOfTheProject_IsKnownByName()
		{
			List<BiomeTemplate> biomes = Project();
			Assert.That(biomes.Count, Is.GreaterThan(80));
			foreach (BiomeTemplate biome in biomes)
			{
				Assert.That(BiomeBuildings.LandByName(biome.name), Is.Not.Null, $"{biome.name}: no land is named by any of its words");
			}
		}

		[Test]
		public void EveryBiome_HasAStyleAndADungeon()
		{
			foreach (BiomeTemplate biome in Project().Append(null))
			{
				string who = biome != null ? biome.name : "no biome";
				for (long seed = 0; seed < 50; seed++)
				{
					Assert.That(BiomeBuildings.Styles.All, Does.Contain(BiomeBuildings.StyleFor(biome, seed)), who);
					BiomeDungeonMix mix = BiomeBuildings.DungeonMixFor(biome, seed);
					Assert.That(mix.Kits.Count, Is.InRange(1, BiomeBuildings.MaximumKits), who);
					Assert.That(mix.Kits[0].Where, Is.EqualTo(BiomeKitPlace.Anywhere), who);
					Assert.That(mix.Kits.Sum(k => k.Share), Is.EqualTo(1f).Within(0.0001f), who);
					Assert.That(mix.Kits.Select(k => k.Kit).Distinct().Count(), Is.EqualTo(mix.Kits.Count), who);
					List<BiomeKitPlace> places = mix.Kits.Select(k => k.Where).Where(w => w != BiomeKitPlace.Anywhere).ToList();
					Assert.That(places.Distinct().Count(), Is.EqualTo(places.Count), $"{who}: two kits want the same place in {mix}");
				}
			}
		}

		[Test]
		public void LandsNameOnlyStylesAndKitsThereAre()
		{
			List<string> kits = BiomeBuildings.Kits.Built.Concat(BiomeBuildings.Kits.Caves).Concat(BiomeBuildings.Kits.Open).ToList();
			foreach (BiomeBuildings.Land land in BiomeBuildings.Lands)
			{
				Assert.That(land.Styles.Select(s => s.Style), Is.SubsetOf(BiomeBuildings.Styles.All), land.Name);
				Assert.That(land.Kits.Select(k => k.Kit), Is.SubsetOf(kits), land.Name);
				Assert.That(land.Kits.Any(k => k.Where == BiomeKitPlace.Anywhere), land.Name + ": a dungeon needs a main kit");
				Assert.That(BiomeBuildings.LandByName(land.NamedBy[0]).Name, Is.EqualTo(land.Name), land.Name + ": a land before it takes its own first word");
			}
		}

		[Test]
		public void AnUnknownName_GoesByItsClimate()
		{
			Assert.That(BiomeBuildings.LandOf(Make("Qwerty", -1f, -0.5f)).Name, Is.EqualTo("Ice and snow"));
			Assert.That(BiomeBuildings.LandOf(Make("Qwerty", 0.6f, 1f, 0.4f, 1f)).Name, Is.EqualTo("Jungle"));
			Assert.That(BiomeBuildings.LandOf(Make("Qwerty", 0.4f, 1f, -1f, -0.5f)).Name, Is.EqualTo("Desert"));
			Assert.That(BiomeBuildings.LandOf(Make("Qwerty", 0f, 0.5f, 0.3f, 0.9f)).Name, Is.EqualTo("Forest"));
			Assert.That(BiomeBuildings.LandOf(Make("Qwerty")).Name, Is.EqualTo("Grassland"));
			Assert.That(BiomeBuildings.LandOf(null).Name, Is.EqualTo("Grassland"));
		}

		/// <summary>Server and clients pick for themselves, so the picks are pinned: a change here changes dungeons already in the world.</summary>
		[Test]
		public void PicksAreTheSameEverywhere()
		{
			BiomeTemplate forest = Make("Forest", 0f, 0.5f, 0.35f, 1f);
			string styles = string.Join(" ", Enumerable.Range(0, 12).Select(s => BiomeBuildings.StyleFor(forest, s)));
			Assert.That(styles, Is.EqualTo("elven temperate elven temperate elven temperate temperate temperate elven temperate temperate temperate"));
			Assert.That(string.Join("; ", Enumerable.Range(0, 4).Select(s => BiomeBuildings.DungeonMixFor(forest, s).ToString())), Is.EqualTo("Overgrown Ruin + Forest Floor (Middle); Crypt + Moss Cave (Deep) + Forest Floor (Middle) + Rock Cave (Start); Overgrown Ruin + Rock Cave (Start); Crypt + Overgrown Ruin + Forest Floor (Middle)"));
		}

		[Test]
		public void WhatIsWrittenByHand_Wins()
		{
			BiomeTemplate forest = Make("Forest", 0f, 0.5f, 0.35f, 1f);
			forest.BuildingStyles.Add(new BiomeBuildingStyle("mushroom", 1f));
			forest.DungeonKits.Add(new BiomeDungeonKit("My Kit", 1f, BiomeKitPlace.End));
			for (long seed = 0; seed < 20; seed++)
			{
				Assert.That(BiomeBuildings.StyleFor(forest, seed), Is.EqualTo("mushroom"));
				BiomeDungeonMix mix = BiomeBuildings.DungeonMixFor(forest, seed);
				Assert.That(mix.Kits.Single().Kit, Is.EqualTo("My Kit"));
				Assert.That(mix.Kits[0].Where, Is.EqualTo(BiomeKitPlace.Anywhere), "a dungeon of one kit is that kit throughout");
			}
			// Nothing left to pick: the land answers again.
			forest.BuildingStyles[0] = new BiomeBuildingStyle("mushroom", 0f);
			Assert.That(BiomeBuildings.StyleFor(forest, 1), Is.Not.EqualTo("mushroom"));
		}

		[Test]
		public void WhatDoesNotExist_IsNeverPicked()
		{
			BiomeTemplate forest = Make("Forest", 0f, 0.5f, 0.35f, 1f);
			for (long seed = 0; seed < 50; seed++)
			{
				Assert.That(BiomeBuildings.StyleFor(forest, seed, s => s == "elven"), Is.EqualTo("elven"));
				Assert.That(BiomeBuildings.StyleFor(forest, seed, s => false), Is.EqualTo(BiomeBuildings.Styles.Temperate));
				Assert.That(BiomeBuildings.DungeonMixFor(forest, seed, k => k == BiomeBuildings.Kits.MossCave).Kits.Single().Kit, Is.EqualTo(BiomeBuildings.Kits.MossCave));
				Assert.That(BiomeBuildings.DungeonMixFor(forest, seed, k => false).Kits.Count, Is.EqualTo(1));
			}
		}

		[Test]
		public void TheSuitesKits_ComeBeforeTheLands()
		{
			BiomeBuildings.SuiteKits = name => name == "Forest" ? new[] { new BiomeDungeonKit("Rootbound Halls", 1f) } : null;
			Assert.That(BiomeBuildings.DungeonMixFor(Make("Forest"), 3).Kits.Single().Kit, Is.EqualTo("Rootbound Halls"));
			Assert.That(BiomeBuildings.DungeonKitsOf(Make("Jungle")).Count, Is.GreaterThan(1));
		}

		[Test]
		public void Types_AreTheBiomesOwn_ElseThoseThatSuitIt_ElseAny()
		{
			BiomeBuildings.KnownTypes = new[]
			{
				new BiomeTypeOffer("igloo", BiomeBuildingRole.Home, "ice"),
				new BiomeTypeOffer("cottage", BiomeBuildingRole.Home, "grass", "forest"),
				new BiomeTypeOffer("stilt house", BiomeBuildingRole.Home, "wet"),
				new BiomeTypeOffer("stone arch", BiomeBuildingRole.Bridge, "mountain"),
				new BiomeTypeOffer("milestone", BiomeBuildingRole.Furniture),
			};
			BiomeTemplate forest = Make("Forest", 0f, 0.5f, 0.35f, 1f);
			Assert.That(BiomeBuildings.TypesFor(forest, BiomeBuildingRole.Home).Select(t => t.Type), Is.EqualTo(new[] { "cottage" }));
			Assert.That(BiomeBuildings.TypesFor(Make("Snow", -1f, -0.7f), BiomeBuildingRole.Home).Select(t => t.Type), Is.EqualTo(new[] { "igloo" }));
			Assert.That(BiomeBuildings.TypeFor(forest, BiomeBuildingRole.Bridge, 5), Is.EqualTo("stone arch"), "nothing suits: any bridge is better than none");
			Assert.That(BiomeBuildings.TypeFor(forest, BiomeBuildingRole.Furniture, 5), Is.EqualTo("milestone"));
			Assert.That(BiomeBuildings.TypeFor(forest, BiomeBuildingRole.Ship, 5), Is.Null);
			forest.StructureTypes.Add(new BiomeStructureType(BiomeBuildingRole.Home, "tree house", 1f));
			Assert.That(BiomeBuildings.TypesFor(forest, BiomeBuildingRole.Home).Select(t => t.Type), Is.EqualTo(new[] { "tree house" }));
		}
	}
}
