using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Structures;
using NUnit.Framework;
using UnityEditor;

namespace FishMMO.UnitTests
{
	/// <summary>What the biomes are told of the structure types: a role and lands for each, and something for every biome.</summary>
	public class StructureRoleTests
	{
		/// <summary>What a biome has to have a type of its own for, without borrowing another land's.</summary>
		private static readonly BiomeBuildingRole[] needed =
		{
			BiomeBuildingRole.Home, BiomeBuildingRole.Tower, BiomeBuildingRole.Wall, BiomeBuildingRole.Gate, BiomeBuildingRole.Bridge, BiomeBuildingRole.Harbour, BiomeBuildingRole.Monument,
			BiomeBuildingRole.Sacred, BiomeBuildingRole.Tomb, BiomeBuildingRole.Camp, BiomeBuildingRole.Ruin,
			BiomeBuildingRole.Portal, BiomeBuildingRole.Entrance, BiomeBuildingRole.Lair, BiomeBuildingRole.Indoors,
		};

		[Test]
		public void TheBiomesKnowEveryType()
		{
			CollectionAssert.AreEqual(StructureTypes.All.Select(t => t.Id), BiomeBuildings.KnownTypes.Select(o => o.Id));
		}

		[Test]
		public void EveryFamilyHasARole_AndNobodyIsNamedWhoIsNot()
		{
			Assert.That(StructureFamilies.All.Where(f => !StructureRoles.Knows(f)).Select(f => f.Name), Is.Empty, "families without a role");
			Assert.That(StructureRoles.Named.Where(id => StructureTypes.Find(id) == null), Is.Empty, "names of no type");
		}

		[Test]
		public void EveryRoleHasATypeAtLeast()
		{
			foreach (BiomeBuildingRole role in Enum.GetValues(typeof(BiomeBuildingRole)))
			{
				Assert.That(BiomeBuildings.KnownTypes.Any(o => o.Role == role), Is.True, role.ToString());
			}
		}

		/// <summary>The biomes' assets keep the numbers, so a role may only ever be added at the end.</summary>
		[Test]
		public void TheRolesKeepTheirNumbers()
		{
			Assert.That((int)BiomeBuildingRole.Furniture, Is.EqualTo(20));
			Assert.That((int)BiomeBuildingRole.Portal, Is.EqualTo(21));
			Assert.That((int)BiomeBuildingRole.Entrance, Is.EqualTo(22));
			Assert.That((int)BiomeBuildingRole.Lair, Is.EqualTo(23));
			Assert.That((int)BiomeBuildingRole.Indoors, Is.EqualTo(24));
		}

		[Test]
		public void EveryLandAskedForIsOneTheBiomesKnow()
		{
			var known = new HashSet<string>(BiomeBuildings.Lands.SelectMany(l => l.Words.Concat(l.NamedBy).Concat(l.Styles.Select(s => s.Style))));
			foreach (BiomeTypeOffer offer in BiomeBuildings.KnownTypes)
			{
				Assert.That(offer.Lands.Where(l => !known.Contains(l)), Is.Empty, offer.Id);
			}
		}

		[Test]
		public void EveryBiomeOfTheProject_HasWhatAPlaceNeeds()
		{
			List<BiomeTemplate> biomes = AssetDatabase.FindAssets("t:" + nameof(BiomeTemplate)).Select(g => AssetDatabase.LoadAssetAtPath<BiomeTemplate>(AssetDatabase.GUIDToAssetPath(g)))
				.Where(b => b != null).ToList();
			Assert.That(biomes, Is.Not.Empty);
			var missing = new List<string>();
			foreach (BiomeTemplate biome in biomes)
			{
				foreach (BiomeBuildingRole role in needed)
				{
					if (!BiomeBuildings.KnownTypes.Any(o => o.Role == role && BiomeBuildings.Suits(biome, o.Lands))) missing.Add($"{biome.name}: {role}");
					else if (StructureTypes.Find(BiomeBuildings.TypeFor(biome, role, 7)) == null) missing.Add($"{biome.name}: {role} picks a type that does not exist");
				}
			}
			Assert.That(missing, Is.Empty);
		}
	}
}
