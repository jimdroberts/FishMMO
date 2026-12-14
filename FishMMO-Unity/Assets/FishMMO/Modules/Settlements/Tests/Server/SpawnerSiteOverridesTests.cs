using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SpawnerSiteOverrides"/>: the site id read from the names the cut gives a site's spawners, and which
	/// spawners are a settlement's own people (and so take its holder's override).
	/// </summary>
	[TestFixture]
	public class SpawnerSiteOverridesTests
	{
		/// <summary>A name as PointOfInterestFeatureKit.UniqueName forms it: "&lt;site&gt; &lt;what&gt; [&lt;id as x8&gt;]".</summary>
		private static string CutName(string site, string what, int id) => $"{site} {what} [{(uint)id:x8}]";

		[TestCase("Ashford Guard Spawner [0000002a]", 42)]
		[TestCase("Ashford Townsfolk Spawner [0000002a]", 42)]
		[TestCase("Ashford Perimeter Patrol Spawner [0000002a]", 42)]
		[TestCase("Ashford Banker Spawner [0000002a]", 42)]
		[TestCase("Iron Hill Iron Ore Spawner 3 [00000102]", 258)]
		[TestCase("Old [Ruin] Merchant Spawner [7fffffff]", int.MaxValue)]
		[TestCase("Ashford Guard Spawner [ffffffd6]", -42)]
		[TestCase("Ashford Guard Spawner [0000002A]  ", 42)]
		[TestCase("Ashford Guard Spawner [0]", 0)]
		public void ReadsTheSiteIdFromACutName(string name, int expected)
		{
			Assert.IsTrue(SpawnerSiteOverrides.TryParseSiteId(name, out int siteId), name);
			Assert.AreEqual(expected, siteId);
		}

		[Test]
		public void ReadsBackWhatTheCutWrites()
		{
			foreach (int id in new[] { 0, 1, 42, 9_999_999, int.MaxValue, -1, int.MinValue })
			{
				string name = CutName("Ash Ford", "Guard Spawner", id);
				Assert.IsTrue(SpawnerSiteOverrides.TryParseSiteId(name, out int siteId), name);
				Assert.AreEqual(id, siteId, name);
			}
		}

		[TestCase(null)]
		[TestCase("")]
		[TestCase("Guard Spawner")]
		[TestCase("Ashford Guard Spawner [0000002a] copy")]
		[TestCase("Ashford Guard Spawner []")]
		[TestCase("Ashford Guard Spawner [00000002a]")]
		[TestCase("Ashford Guard Spawner [00g0002a]")]
		[TestCase("Ashford Guard Spawner 0000002a]")]
		public void RefusesANameWithoutABracketedHexId(string name)
		{
			Assert.IsFalse(SpawnerSiteOverrides.TryParseSiteId(name, out int siteId));
			Assert.AreEqual(-1, siteId);
		}

		private static SpawnerDefinition Spawner(string name, bool wardEnabled, NPCWardDuty duty)
		{
			return new SpawnerDefinition
			{
				Name = name,
				Ward = new NPCWardSettings { Enabled = wardEnabled, WardId = 7, WardName = "Ashford", Duty = duty },
			};
		}

		[TestCase(NPCWardDuty.Civilian)]
		[TestCase(NPCWardDuty.Guard)]
		[TestCase(NPCWardDuty.Patrol)]
		public void ASettlementsWardedSpawnersAreItsPeople(NPCWardDuty duty)
		{
			SpawnerDefinition definition = Spawner(CutName("Ashford", $"{duty} Spawner", 42), true, duty);
			Assert.IsTrue(SpawnerSiteOverrides.IsTownPeople(definition));
			Assert.AreEqual(42, SpawnerSiteOverrides.SiteIdOf(definition));
		}

		[Test]
		public void ACampsPackWildlifeAndNodesAreNot()
		{
			// The cut writes no ward on a hostile site's pack, elite or boss, on beasts, or on a gathering node.
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(Spawner(CutName("Wolf Den", "MonsterPack Spawner", 9), false, NPCWardDuty.None)));
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(Spawner(CutName("Bandit Camp", "Elite Spawner", 9), false, NPCWardDuty.None)));
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(Spawner(CutName("Iron Hill", "Iron Ore Spawner 1", 9), false, NPCWardDuty.None)));
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(new SpawnerDefinition { Name = CutName("Ashford", "Guard Spawner", 9) }),
				"a table baked before wards deserializes a disabled ward");
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(Spawner(CutName("Ashford", "Guard Spawner", 9), true, NPCWardDuty.None)),
				"enabled with no duty is nobody's people");
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(null));
		}

		[Test]
		public void AWardedSpawnerWithoutAnIdTakesNoOverride()
		{
			// A hand-placed spawner a designer gave a ward but no cut name.
			Assert.AreEqual(-1, SpawnerSiteOverrides.SiteIdOf(Spawner("Town Guards", true, NPCWardDuty.Guard)));
		}

		[Test]
		public void SettingTheResolverInvalidatesCachedAnswers()
		{
			var before = SpawnerSiteOverrides.Resolver;
			try
			{
				int version = SpawnerSiteOverrides.Version;
				SpawnerSiteOverrides.Resolver = (scene, site) => new SiteSpawnOverride { Suppressed = true };
				Assert.AreNotEqual(version, SpawnerSiteOverrides.Version);
				Assert.IsTrue(SpawnerSiteOverrides.Resolve(default, 1).Suppressed);

				SpawnerSiteOverrides.Resolver = (scene, site) => throw new System.InvalidOperationException("test");
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
				Assert.IsTrue(SpawnerSiteOverrides.Resolve(default, 1).IsNone, "a throwing resolver changes nothing");
			}
			finally
			{
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
				SpawnerSiteOverrides.Resolver = before;
			}
		}

		[Test]
		public void ASuppressedSpawnSpendsItsTimer()
		{
			// A sacked town's spawners hold no work in the schedule.
			Assert.IsTrue(SpawnerRuntime.ConsumesTimer(SpawnOutcome.Suppressed));
		}
	}
}
