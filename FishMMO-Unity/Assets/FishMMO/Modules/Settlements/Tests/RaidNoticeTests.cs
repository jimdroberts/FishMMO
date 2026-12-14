using System.Collections.Generic;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The client side of raids: <see cref="RaidStateCache"/> (what is new to tell, and when a raid leaves), the lines
	/// (<see cref="RaidNoticeText"/>, <see cref="RaidClient.LineFor"/>) and a raided town's map label
	/// (<see cref="RaidClient.ResolvePlaceName"/>).
	/// </summary>
	[TestFixture]
	public class RaidNoticeTests
	{
		private const string Scene = SettlementTestScene.Name;

		private readonly List<Object> created = new List<Object>();
		private SettlementTestScene scene;

		[SetUp]
		public void SetUp()
		{
			RaidStateCache.ResetAll();
			scene = new SettlementTestScene();
		}

		[TearDown]
		public void TearDown()
		{
			RaidStateCache.ResetAll();
			scene.Dispose();
			foreach (Object asset in created)
			{
				if (asset != null)
				{
					Object.DestroyImmediate(asset);
				}
			}
			created.Clear();
		}

		private static RaidNoticeBroadcast Notice(RaidPhase phase, int site = 1, RaidOutcome outcome = RaidOutcome.Active, string sceneName = Scene)
			=> new RaidNoticeBroadcast
			{
				SceneName = sceneName,
				TargetSiteId = site,
				TownName = "Kharum",
				RaiderName = "Redhand Camp",
				Phase = (byte)phase,
				Outcome = (byte)outcome,
			};

		[Test]
		public void EachPhaseIsToldOnceAndTheRaidLeavesWhenItEnds()
		{
			var changes = new List<(string, int)>();
			void Record(string s, int id) => changes.Add((s, id));
			RaidStateCache.OnChanged += Record;
			try
			{
				Assert.AreEqual(RaidAnnouncement.None, RaidStateCache.Apply(Notice(RaidPhase.Mustering)));
				Assert.IsTrue(RaidStateCache.IsUnderAttack(Scene, 1), "a mustering raid is on");
				Assert.AreEqual(RaidAnnouncement.Marching, RaidStateCache.Apply(Notice(RaidPhase.Marching)));
				Assert.AreEqual(RaidAnnouncement.None, RaidStateCache.Apply(Notice(RaidPhase.Marching)), "told once");
				Assert.AreEqual(RaidAnnouncement.UnderAttack, RaidStateCache.Apply(Notice(RaidPhase.Holding)));
				Assert.AreEqual(RaidAnnouncement.None, RaidStateCache.Apply(Notice(RaidPhase.Holding)), "progress is not told again");
				Assert.IsTrue(RaidStateCache.HasAny(Scene));
				Assert.IsFalse(RaidStateCache.IsUnderAttack(Scene, 2));
				Assert.IsFalse(RaidStateCache.IsUnderAttack("Another Scene", 1));

				Assert.AreEqual(RaidAnnouncement.Ended, RaidStateCache.Apply(Notice(RaidPhase.Ended, outcome: RaidOutcome.Repelled)));
				Assert.IsFalse(RaidStateCache.IsUnderAttack(Scene, 1));
				Assert.IsFalse(RaidStateCache.HasAny(Scene));
				Assert.AreEqual(6, changes.Count, "every stored notice and the end are announced");
			}
			finally
			{
				RaidStateCache.OnChanged -= Record;
			}
		}

		[Test]
		public void JoiningAtTheHoldTellsOnlyTheAttack()
		{
			Assert.AreEqual(RaidAnnouncement.UnderAttack, RaidStateCache.Apply(Notice(RaidPhase.Holding)));
			Assert.AreEqual(RaidAnnouncement.None, RaidStateCache.Apply(Notice(RaidPhase.Marching)), "a late march notice is not told");
			Assert.IsTrue(RaidStateCache.TryGet(Scene, 1, out RaidNoticeBroadcast latest));
			Assert.AreEqual((byte)RaidPhase.Marching, latest.Phase, "the latest notice is kept");
		}

		[Test]
		public void LeavingASceneOrTheWorldForgetsItsRaids()
		{
			RaidStateCache.Apply(Notice(RaidPhase.Holding, site: 1));
			RaidStateCache.Apply(Notice(RaidPhase.Holding, site: 2, sceneName: "Another Scene"));
			RaidStateCache.Clear(Scene);
			Assert.IsFalse(RaidStateCache.HasAny(Scene));
			Assert.IsTrue(RaidStateCache.HasAny("Another Scene"));
			RaidStateCache.ClearAll();
			Assert.IsFalse(RaidStateCache.HasAny("Another Scene"));
			Assert.AreEqual(RaidAnnouncement.None, RaidStateCache.Apply(new RaidNoticeBroadcast()), "a notice with no scene is ignored");
		}

		[Test]
		public void TheLinesSayWhatHappened()
		{
			var orc = ScriptableObject.CreateInstance<RaceTemplate>();
			orc.name = "Orc";
			orc.Category = "Humanoid";
			var ghoul = ScriptableObject.CreateInstance<RaceTemplate>();
			ghoul.name = "Ghoul";
			ghoul.Category = "Undead";
			var orcs = ScriptableObject.CreateInstance<FactionTemplate>();
			orcs.name = "Orcs";
			var brigands = ScriptableObject.CreateInstance<FactionTemplate>();
			brigands.name = "Brigands";
			brigands.Kind = FactionKind.NonRace;
			created.AddRange(new Object[] { orc, ghoul, orcs, brigands });

			Assert.AreEqual("Raiders from Redhand Camp march on Kharum!", RaidNoticeText.Marching("Redhand Camp", "Kharum"));
			Assert.AreEqual("Kharum is under attack!", RaidNoticeText.UnderAttack("Kharum"));
			Assert.AreEqual("Kharum has fallen to the " + RaceNaming.PluralOf(orc) + ".", RaidNoticeText.Ended(RaidOutcome.Won, "Kharum", orc, orcs));
			Assert.AreEqual("Kharum was sacked.", RaidNoticeText.Ended(RaidOutcome.Won, "Kharum", orc, brigands), "outlaws sack");
			Assert.AreEqual("Kharum was sacked.", RaidNoticeText.Ended(RaidOutcome.Won, "Kharum", ghoul, null), "so do those who do not settle");
			Assert.AreEqual("Kharum held against the raiders.", RaidNoticeText.Ended(RaidOutcome.Repelled, "Kharum", orc, orcs));
			Assert.AreEqual("Kharum held against the raiders.", RaidNoticeText.Ended(RaidOutcome.TimedOut, "Kharum", orc, orcs));
			Assert.IsNull(RaidNoticeText.Ended(RaidOutcome.Cancelled, "Kharum", orc, orcs), "a stopped raid is not told");
			Assert.IsNull(RaidNoticeText.Ended(RaidOutcome.Abandoned, "Kharum", orc, orcs));

			Assert.AreEqual("Raiders from Redhand Camp march on Kharum!",
				RaidClient.LineFor(RaidAnnouncement.Marching, Notice(RaidPhase.Marching), out ToastSeverity severity));
			Assert.AreEqual(ToastSeverity.Warning, severity);
			Assert.AreEqual("Kharum held against the raiders.",
				RaidClient.LineFor(RaidAnnouncement.Ended, Notice(RaidPhase.Ended, outcome: RaidOutcome.Repelled), out severity));
			Assert.AreEqual(ToastSeverity.Success, severity);
			Assert.IsNull(RaidClient.LineFor(RaidAnnouncement.None, Notice(RaidPhase.Holding), out _));
		}

		[Test]
		public void ARaidedTownsOwnMapLabelSaysSo()
		{
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Register();
			Vector3 inside = new Vector3(5f, 0f, 5f);

			Assert.IsFalse(RaidClient.ResolvePlaceName(Scene, inside, "Kharum", out _), "no raid, no override: as baked");

			RaidStateCache.Apply(Notice(RaidPhase.Holding));
			Assert.IsTrue(RaidClient.ResolvePlaceName(Scene, inside, "Kharum", out PlaceNameOverride result));
			Assert.AreEqual("Kharum", result.Name, "a toast or a waypoint keeps the town's name");
			Assert.AreEqual("Kharum" + RaidNoticeText.UnderAttackSuffix, result.MapLabel);
			Assert.IsFalse(RaidClient.ResolvePlaceName(Scene, inside, "Kharum Well", out _), "a place inside the town is not the town");
			Assert.IsFalse(RaidClient.ResolvePlaceName(Scene, new Vector3(500f, 0f, 0f), "Kharum", out _), "outside the town");

			SettlementStates.Apply(Scene, new SettlementState { SiteId = 1, Condition = SettlementCondition.Sacked, Revision = 1 });
			Assert.IsTrue(RaidClient.ResolvePlaceName(Scene, inside, "Kharum", out result));
			Assert.AreEqual("Kharum" + SettlementNaming.RuinedSuffix + RaidNoticeText.UnderAttackSuffix, result.MapLabel,
				"on top of the settlement's own label");

			RaidStateCache.Apply(Notice(RaidPhase.Ended, outcome: RaidOutcome.Repelled));
			Assert.IsTrue(RaidClient.ResolvePlaceName(Scene, inside, "Kharum", out result));
			Assert.AreEqual("Kharum" + SettlementNaming.RuinedSuffix, result.MapLabel, "the raid is over");
		}
	}
}
