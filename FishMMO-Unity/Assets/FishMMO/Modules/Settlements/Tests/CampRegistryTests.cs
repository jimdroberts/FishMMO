using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="CampRegistry"/>: which sites of a scene are camps (every hostile kind, no settlement), what is read from
	/// each, and finding them by scene name, id and name.
	/// </summary>
	[TestFixture]
	public class CampRegistryTests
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
		public void OnlyHostileKindsAreRead()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", new Vector3(0, 0, 0), 40f);
			scene.Site(2, POIType.BanditCamp, "human", "Redhand Camp", new Vector3(200, 0, 0), 20f);
			scene.Site(3, POIType.Shrine, "", "Old Shrine", new Vector3(400, 0, 0), 5f);
			scene.Site(4, POIType.GoblinWarren, "goblin", "Snag Warren", new Vector3(600, 0, 0), 30f);
			scene.Site(5, POIType.MonsterDen, "wolf", "Wolf Den", new Vector3(800, 0, 0), 15f);
			scene.RegisterCamps();

			IReadOnlyList<CampSite> camps = CampRegistry.Sites(SettlementTestScene.Handle);
			Assert.AreEqual(3, camps.Count, "the bandit camp, the warren and the den; not the town or the shrine");
			Assert.AreEqual(2, camps[0].SiteId);
			Assert.AreEqual(4, camps[1].SiteId);
			Assert.AreEqual(5, camps[2].SiteId, "a den is a camp here; whether it raids is the server's call");
			Assert.IsFalse(CampRegistry.IsCampKind(POIType.Town));
			Assert.IsTrue(CampRegistry.IsCampKind(POIType.BanditCamp));
		}

		[Test]
		public void ACampCarriesWhatItWasCutWith()
		{
			scene.Site(7, POIType.BanditCamp, "human", "Redhand Camp", new Vector3(10, 5, 20), 25f);
			scene.RegisterCamps();

			Assert.IsTrue(CampRegistry.TryGet(SettlementTestScene.Handle, 7, out CampSite camp));
			Assert.AreEqual(POIType.BanditCamp, camp.Kind);
			Assert.AreEqual("human", camp.RaceKey);
			Assert.AreEqual("Redhand Camp", camp.Name);
			Assert.AreEqual(new Vector3(10, 5, 20), camp.Centre);
			Assert.AreEqual(25f, camp.Radius);
			Assert.IsTrue(camp.Contains(new Vector3(20, 100, 30)), "the footprint is measured across the ground");
			Assert.IsFalse(CampRegistry.TryGet(SettlementTestScene.Handle, 8, out _));
		}

		[Test]
		public void OnlyThePointsOfInterestRootIsSearchedAndARepeatedIdIsReadOnce()
		{
			GameObject elsewhere = scene.MakeRoot("Props");
			scene.Site(1, POIType.BanditCamp, "human", "First", Vector3.zero, 20f);
			scene.Site(1, POIType.BanditCamp, "human", "Second", new Vector3(100, 0, 0), 20f); // warns
			scene.Site(2, POIType.BanditCamp, "human", "Stray Camp", new Vector3(300, 0, 0), 20f, elsewhere);
			scene.RegisterCamps();

			IReadOnlyList<CampSite> camps = CampRegistry.Sites(SettlementTestScene.Handle);
			Assert.AreEqual(1, camps.Count);
			Assert.AreEqual("First", camps[0].Name);
		}

		[Test]
		public void CampsAreFoundByNameAndForgottenOnUnregister()
		{
			scene.Site(1, POIType.BanditCamp, "human", "Redhand Camp", Vector3.zero, 20f);
			scene.RegisterCamps();
			scene.RegisterCamps(SettlementTestScene.Handle + 1); // a stacked copy of the same scene

			Assert.AreEqual(SettlementTestScene.Name, CampRegistry.SceneNameOf(SettlementTestScene.Handle));
			Assert.IsTrue(CampRegistry.TryGetSites(SettlementTestScene.Name, out IReadOnlyList<CampSite> camps));
			Assert.AreEqual(1, camps.Count);
			Assert.IsTrue(CampRegistry.TryGet(SettlementTestScene.Name, 1, out _));
			Assert.IsTrue(CampRegistry.TryFindByName(SettlementTestScene.Name, " redhand camp ", out CampSite byName), "case and spaces ignored");
			Assert.AreEqual(1, byName.SiteId);
			Assert.IsFalse(CampRegistry.TryFindByName(SettlementTestScene.Name, "Nowhere", out _));

			CampRegistry.Unregister(SettlementTestScene.Handle);
			Assert.IsFalse(CampRegistry.IsRegistered(SettlementTestScene.Handle));
			Assert.AreEqual(0, CampRegistry.Sites(SettlementTestScene.Handle).Count);
			Assert.IsTrue(CampRegistry.TryGetSites(SettlementTestScene.Name, out _), "the other copy is still loaded");

			CampRegistry.Unregister(SettlementTestScene.Handle + 1);
			Assert.IsFalse(CampRegistry.TryGetSites(SettlementTestScene.Name, out _));
		}

		[Test]
		public void SettlementsAndCampsOfOneSceneAreReadApart()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Site(2, POIType.BanditCamp, "human", "Redhand Camp", new Vector3(300, 0, 0), 20f);
			scene.Register();
			scene.RegisterCamps();

			Assert.AreEqual(1, SettlementRegistry.Sites(SettlementTestScene.Handle).Count);
			Assert.AreEqual(1, CampRegistry.Sites(SettlementTestScene.Handle).Count);
			Assert.IsFalse(CampRegistry.TryGet(SettlementTestScene.Handle, 1, out _), "a town is not a camp");
			Assert.IsFalse(SettlementRegistry.TryGet(SettlementTestScene.Handle, 2, out _), "a camp is not a town");
		}
	}
}
