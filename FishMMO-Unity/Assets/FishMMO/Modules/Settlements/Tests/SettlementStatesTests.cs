using System.Collections.Generic;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.NameGeneration.Editor;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementStates"/>: overrides applied in revision order, cleared, replaced as a scene's full set, and the
	/// effective condition, holder and name read through them.
	/// </summary>
	[TestFixture]
	public class SettlementStatesTests
	{
		private const string Scene = "Settlement States Scene";

		private readonly List<(string scene, int site)> changes = new List<(string, int)>();

		[SetUp]
		public void SetUp()
		{
			SettlementStates.ResetAll();
			changes.Clear();
			SettlementStates.OnChanged += Record;
		}

		[TearDown]
		public void TearDown()
		{
			SettlementStates.OnChanged -= Record;
			SettlementStates.ResetAll();
		}

		private void Record(string scene, int site) => changes.Add((scene, site));

		private static SettlementSite Site(int id = 1, string race = "dwarf", string name = "Kharum")
			=> new SettlementSite(id, POIType.Town, race, name, Vector3.zero, 40f);

		private static SettlementState State(int site, SettlementCondition condition, int revision, int race = 0, string name = null, int faction = 0)
			=> new SettlementState { SiteId = site, Condition = condition, HolderRaceID = race, Name = name, Revision = revision, HolderFactionID = faction };

		[Test]
		public void ANewerRevisionIsStoredAndAnnounced()
		{
			Assert.IsTrue(SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1)));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState state));
			Assert.AreEqual(SettlementCondition.Sacked, state.Condition);
			CollectionAssert.AreEqual(new[] { (Scene, 1) }, changes);

			Assert.IsTrue(SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 2, 99, "Gorzag")));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out state));
			Assert.AreEqual(2, state.Revision);
			Assert.AreEqual(2, changes.Count);
		}

		[Test]
		public void AnOlderOrEqualRevisionIsIgnored()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 5, 99, "Gorzag"));
			changes.Clear();

			Assert.IsFalse(SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 4)), "older");
			Assert.IsFalse(SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 5)), "the same revision");
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState state));
			Assert.AreEqual(SettlementCondition.Occupied, state.Condition);
			Assert.AreEqual(0, changes.Count, "nothing announced");
		}

		[Test]
		public void ScenesAndSitesAreKeptApart()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1));
			Assert.IsFalse(SettlementStates.TryGetOverride(Scene, 2, out _));
			Assert.IsFalse(SettlementStates.TryGetOverride("Another Scene", 1, out _));
			Assert.IsTrue(SettlementStates.HasOverrides(Scene));
			Assert.IsFalse(SettlementStates.HasOverrides("Another Scene"));
		}

		[Test]
		public void ASackedStateKeepsItsSquattersButHasNoHolder()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1, race: 1234, faction: 5678));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState state));
			Assert.AreEqual(1234, state.HolderRaceID, "the squatters' race is kept");
			Assert.AreEqual(5678, state.HolderFactionID, "and their sworn faction");
			Assert.IsNull(SettlementStates.HolderRace(Scene, Site()), "squatters are not holders");
		}

		[Test]
		public void OnlyASackedStateNamesAFaction()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 1, 99, "Gorzag", faction: 5678));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState state));
			Assert.AreEqual(0, state.HolderFactionID, "an occupier fights for its race's own faction");
			Assert.AreEqual(99, state.HolderRaceID);

			SettlementStates.Apply(Scene, State(2, SettlementCondition.Held, 1, faction: 5678));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 2, out state));
			Assert.IsTrue(state.IsRestore, "a restore with a stray faction is still a restore once stored");
		}

		[Test]
		public void TheFactionIsPartOfTheState()
		{
			SettlementState a = State(1, SettlementCondition.Sacked, 1, race: 7, faction: 3);
			SettlementState b = State(1, SettlementCondition.Sacked, 1, race: 7, faction: 4);
			Assert.IsFalse(a.SameAs(b));
			Assert.IsTrue(a.SameAs(State(1, SettlementCondition.Sacked, 1, race: 7, faction: 3)));
			Assert.IsFalse(State(1, SettlementCondition.Held, 1, faction: 3).IsRestore, "a faction named is a change");
			StringAssert.Contains("faction 3", a.ToString());
		}

		[Test]
		public void SquattersAreReadOnlyFromARuin()
		{
			NamingTemplateEditorLoader.EnsureLoaded();
			RaceTemplate orc = RaceRegistry.Get("orc");
			Assume.That(orc != null, "the orc race is loaded");
			SettlementSite site = Site(race: "dwarf");
			int orcID = RaceRegistry.IDOf(orc);

			Assert.IsNull(SettlementStates.SquatterRace(Scene, site), "held as cut: no squatters");
			Assert.IsNull(SettlementStates.SquatterFaction(Scene, site));

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 1, orcID, "Gorzag"));
			Assert.IsNull(SettlementStates.SquatterRace(Scene, site), "occupiers are holders, not squatters");
			Assert.IsNull(SettlementStates.SquatterFaction(Scene, site));

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 2, orcID));
			Assert.AreSame(orc, SettlementStates.SquatterRace(Scene, site));
			Assert.IsNull(SettlementStates.HolderRace(Scene, site));
			Assert.AreSame(FactionTemplate.InitialFor(orc), SettlementStates.SquatterFaction(Scene, site),
				"no sworn faction: the squatter race's own (null when the factions are not loaded)");

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 3));
			Assert.IsNull(SettlementStates.SquatterRace(Scene, site), "a ruin nobody holds");
			Assert.IsNull(SettlementStates.SquatterFaction(Scene, site));
		}

		[Test]
		public void ClearGoesBackToHeld()
		{
			SettlementSite site = Site();
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 3, 99, "Gorzag"));
			changes.Clear();

			SettlementStates.Clear(Scene, 1);
			Assert.IsFalse(SettlementStates.TryGetOverride(Scene, 1, out _));
			Assert.AreEqual(SettlementCondition.Held, SettlementStates.ConditionOf(Scene, site));
			Assert.AreEqual("Kharum", SettlementStates.NameOf(Scene, site));
			CollectionAssert.AreEqual(new[] { (Scene, 1) }, changes);

			SettlementStates.Clear(Scene, 1);
			Assert.AreEqual(1, changes.Count, "clearing a site with no override announces nothing");
			Assert.IsFalse(SettlementStates.HasOverrides(Scene));
		}

		[Test]
		public void WithoutAnOverrideASiteIsHeldAsCut()
		{
			SettlementSite site = Site();
			Assert.AreEqual(SettlementCondition.Held, SettlementStates.ConditionOf(Scene, site));
			Assert.AreEqual("Kharum", SettlementStates.NameOf(Scene, site));
		}

		[Test]
		public void AnOverrideWithoutANameKeepsTheOriginalName()
		{
			SettlementSite site = Site();
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1));
			Assert.AreEqual(SettlementCondition.Sacked, SettlementStates.ConditionOf(Scene, site));
			Assert.AreEqual("Kharum", SettlementStates.NameOf(Scene, site));

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 2, 99, "Gorzag"));
			Assert.AreEqual("Gorzag", SettlementStates.NameOf(Scene, site));
		}

		[Test]
		public void ARestoreReadsAsHeld()
		{
			SettlementSite site = Site();
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 1, 99, "Gorzag"));
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Held, 2));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState state));
			Assert.IsTrue(state.IsRestore);
			Assert.AreEqual(SettlementCondition.Held, SettlementStates.ConditionOf(Scene, site));
			Assert.AreEqual("Kharum", SettlementStates.NameOf(Scene, site));
			Assert.IsFalse(SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 1, 99, "Gorzag")),
				"the restore's revision still rules out the older occupation arriving late");
		}

		[Test]
		public void TheHolderIsTheOverridesRaceElseTheOriginal()
		{
			NamingTemplateEditorLoader.EnsureLoaded();
			RaceTemplate dwarf = RaceRegistry.Get("dwarf");
			RaceTemplate orc = RaceRegistry.Get("orc");
			Assume.That(dwarf != null && orc != null, "the dwarf and orc races are loaded");
			SettlementSite site = Site(race: "dwarf");

			Assert.AreSame(dwarf, SettlementStates.HolderRace(Scene, site), "held as cut");
			Assert.AreEqual(RaceRegistry.IDOf(dwarf), SettlementStates.HolderRaceID(Scene, site));

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Occupied, 1, RaceRegistry.IDOf(orc), "Gorzag"));
			Assert.AreSame(orc, SettlementStates.HolderRace(Scene, site), "occupied");

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 2));
			Assert.IsNull(SettlementStates.HolderRace(Scene, site), "sacked: nobody");

			SettlementStates.Apply(Scene, State(1, SettlementCondition.Held, 3));
			Assert.AreSame(dwarf, SettlementStates.HolderRace(Scene, site), "restored");

			Assert.IsNull(SettlementStates.HolderRace(Scene, Site(2, race: "")), "a site cut for no race is held by none");
		}

		[Test]
		public void ReplaceMakesTheSceneExactlyTheSet()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 4));
			SettlementStates.Apply(Scene, State(2, SettlementCondition.Sacked, 1));
			changes.Clear();

			SettlementStates.ReplaceScene(Scene, new List<SettlementState>
			{
				State(2, SettlementCondition.Sacked, 1),               // unchanged
				State(3, SettlementCondition.Occupied, 2, 99, "New"),  // new
			});

			Assert.IsFalse(SettlementStates.TryGetOverride(Scene, 1, out _), "not listed: back to held");
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 2, out _));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 3, out _));
			CollectionAssert.AreEquivalent(new[] { (Scene, 1), (Scene, 3) }, changes, "only what changed is announced");

			SettlementStates.ReplaceScene(Scene, new List<SettlementState> { State(3, SettlementCondition.Sacked, 1) });
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 3, out SettlementState state));
			Assert.AreEqual(SettlementCondition.Sacked, state.Condition, "the full set wins whatever its revisions");

			SettlementStates.ReplaceScene(Scene, null);
			Assert.IsFalse(SettlementStates.HasOverrides(Scene));
		}

		[Test]
		public void CopyToListsTheScenesOverrides()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1));
			SettlementStates.Apply(Scene, State(2, SettlementCondition.Occupied, 1, 99, "New"));
			SettlementStates.Apply("Another Scene", State(1, SettlementCondition.Sacked, 1));
			var into = new List<SettlementState>();
			SettlementStates.CopyTo(Scene, into);
			Assert.AreEqual(2, into.Count);
		}

		[Test]
		public void ResetAllForgetsEverything()
		{
			SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1));
			SettlementStates.ResetAll();
			Assert.IsFalse(SettlementStates.HasOverrides(Scene));
			Assert.IsTrue(SettlementStates.Apply(Scene, State(1, SettlementCondition.Sacked, 1)), "the old revision is forgotten too");
		}

		[Test]
		public void TheClientAppliesTheBroadcast()
		{
			SettlementsClient.OnSettlementStates(new SettlementStatesBroadcast
			{
				SceneName = Scene,
				Replace = true,
				States = new List<SettlementState> { State(1, SettlementCondition.Sacked, 3), State(2, SettlementCondition.Sacked, 1) },
			}, Channel.Reliable);
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out _));
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 2, out _));

			SettlementsClient.OnSettlementStates(new SettlementStatesBroadcast
			{
				SceneName = Scene,
				States = new List<SettlementState> { State(1, SettlementCondition.Held, 4), State(2, SettlementCondition.Occupied, 1, 99, "Stale") },
			}, Channel.Reliable);
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 1, out SettlementState restored));
			Assert.IsTrue(restored.IsRestore, "a change list applies by revision");
			Assert.IsTrue(SettlementStates.TryGetOverride(Scene, 2, out SettlementState kept));
			Assert.AreEqual(SettlementCondition.Sacked, kept.Condition, "a stale revision is ignored");

			SettlementsClient.OnSettlementStates(new SettlementStatesBroadcast { SceneName = Scene, Replace = true }, Channel.Reliable);
			Assert.IsFalse(SettlementStates.HasOverrides(Scene), "an empty full set: every site held");
		}
	}
}
