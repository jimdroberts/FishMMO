using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementRegistry"/>: which sites of a scene are settlements, what is read from each, and finding the
	/// settlement a position lies in.
	/// </summary>
	[TestFixture]
	public class SettlementRegistryTests
	{
		private SettlementTestScene scene;

		[SetUp]
		public void SetUp()
		{
			scene = new SettlementTestScene();
		}

		[TearDown]
		public void TearDown()
		{
			scene.Dispose();
		}

		[Test]
		public void OnlySettlementKindsAreRead()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", new Vector3(0, 0, 0), 40f);
			scene.Site(2, POIType.Cave, "orc", "Cave of Orcs", new Vector3(200, 0, 0), 20f);
			scene.Site(3, POIType.Shrine, "", "Old Shrine", new Vector3(400, 0, 0), 5f);
			scene.Site(4, POIType.Monastery, "", "Brightwater Abbey", new Vector3(600, 0, 0), 30f);
			scene.Register();

			IReadOnlyList<SettlementSite> sites = SettlementRegistry.Sites(SettlementTestScene.Handle);
			Assert.AreEqual(2, sites.Count, "the town and the monastery (both carry the Settlement trait); not the cave or the shrine");
			Assert.AreEqual(1, sites[0].SiteId);
			Assert.AreEqual(4, sites[1].SiteId);
			Assert.AreEqual(string.Empty, sites[1].OriginalRaceKey, "a kind cut without a race reads an empty key");
		}

		[Test]
		public void ASiteCarriesWhatItWasCutWith()
		{
			scene.Site(7, POIType.Town, "dwarf", "Kharum", new Vector3(10, 5, 20), 40f);
			scene.Register();

			Assert.IsTrue(SettlementRegistry.TryGet(SettlementTestScene.Handle, 7, out SettlementSite site));
			Assert.AreEqual(POIType.Town, site.Kind);
			Assert.AreEqual("dwarf", site.OriginalRaceKey);
			Assert.AreEqual("Kharum", site.OriginalName);
			Assert.AreEqual(new Vector3(10, 5, 20), site.Centre);
			Assert.AreEqual(40f, site.Radius);
			Assert.IsFalse(site.IsCapital);
			Assert.IsFalse(SettlementRegistry.TryGet(SettlementTestScene.Handle, 8, out _));
		}

		[Test]
		public void OnlyTheCapitalKindIsACapital()
		{
			scene.Site(1, POIType.Capital, "human", "Highmarch", Vector3.zero, 80f);
			scene.Site(2, POIType.City, "human", "Lowmarch", new Vector3(500, 0, 0), 60f);
			scene.Register();

			Assert.IsTrue(SettlementRegistry.TryGet(SettlementTestScene.Handle, 1, out SettlementSite capital));
			Assert.IsTrue(capital.IsCapital);
			Assert.IsTrue(SettlementRegistry.TryGet(SettlementTestScene.Handle, 2, out SettlementSite city));
			Assert.IsFalse(city.IsCapital, "a city is not a capital");
		}

		[Test]
		public void OnlyThePointsOfInterestRootIsSearched()
		{
			GameObject elsewhere = scene.MakeRoot("Props");
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Site(2, POIType.Town, "elf", "Stray Town", new Vector3(300, 0, 0), 40f, elsewhere);
			scene.Register();

			IReadOnlyList<SettlementSite> sites = SettlementRegistry.Sites(SettlementTestScene.Handle);
			Assert.AreEqual(1, sites.Count);
			Assert.AreEqual(1, sites[0].SiteId);
		}

		[Test]
		public void ARepeatedIdIsReadOnce()
		{
			scene.Site(5, POIType.Town, "dwarf", "First", Vector3.zero, 40f);
			scene.Site(5, POIType.Village, "dwarf", "Second", new Vector3(300, 0, 0), 20f);
			scene.Register(); // warns about the second

			IReadOnlyList<SettlementSite> sites = SettlementRegistry.Sites(SettlementTestScene.Handle);
			Assert.AreEqual(1, sites.Count);
			Assert.AreEqual("First", sites[0].OriginalName);
		}

		[Test]
		public void FindsTheSettlementAPositionLiesIn()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Site(2, POIType.Village, "elf", "Lindale", new Vector3(200, 0, 0), 25f);
			scene.Register();

			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(30, 50, 0), out SettlementSite site));
			Assert.AreEqual(1, site.SiteId, "height plays no part: the footprint is measured across the ground");
			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(210, 0, 10), out site));
			Assert.AreEqual(2, site.SiteId);
			Assert.IsFalse(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(100, 0, 0), out _), "between the two");
			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(40, 0, 0), out site), "the edge is inside");
			Assert.IsFalse(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle + 1, Vector3.zero, out _), "an unknown scene holds none");
		}

		[Test]
		public void OverlappingFootprintsAnswerTheNearestAnchor()
		{
			scene.Site(1, POIType.City, "human", "Bigtown", Vector3.zero, 100f);
			scene.Site(2, POIType.Hamlet, "human", "Edgeham", new Vector3(80, 0, 0), 15f);
			scene.Register();

			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(75, 0, 0), out SettlementSite site));
			Assert.AreEqual(2, site.SiteId);
			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Handle, new Vector3(20, 0, 0), out site));
			Assert.AreEqual(1, site.SiteId);
		}

		[Test]
		public void ScenesAreFoundByNameAndForgottenOnUnregister()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Register();
			scene.Register(SettlementTestScene.Handle + 1); // a stacked copy of the same scene

			Assert.AreEqual(SettlementTestScene.Name, SettlementRegistry.SceneNameOf(SettlementTestScene.Handle));
			Assert.IsTrue(SettlementRegistry.TryGetSites(SettlementTestScene.Name, out IReadOnlyList<SettlementSite> sites));
			Assert.AreEqual(1, sites.Count);
			Assert.IsTrue(SettlementRegistry.TryFindContaining(SettlementTestScene.Name, new Vector3(5, 0, 5), out SettlementSite site));
			Assert.AreEqual(1, site.SiteId);
			Assert.IsTrue(SettlementRegistry.TryGet(SettlementTestScene.Name, 1, out _));

			SettlementRegistry.Unregister(SettlementTestScene.Handle);
			Assert.IsFalse(SettlementRegistry.IsRegistered(SettlementTestScene.Handle));
			Assert.AreEqual(0, SettlementRegistry.Sites(SettlementTestScene.Handle).Count);
			Assert.IsTrue(SettlementRegistry.TryGetSites(SettlementTestScene.Name, out _), "the other copy is still loaded");

			SettlementRegistry.Unregister(SettlementTestScene.Handle + 1);
			Assert.IsFalse(SettlementRegistry.TryGetSites(SettlementTestScene.Name, out _));
		}
	}
}
