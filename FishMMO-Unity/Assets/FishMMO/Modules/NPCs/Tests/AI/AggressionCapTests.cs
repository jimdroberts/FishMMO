using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The threat-table cap (<see cref="AggressionController.MaxEntries"/>, <see cref="NpcStorageCaps.DefaultMaxThreatEntries"/>,
	/// <see cref="AIArchetypeTemplate.MaxThreatEntries"/>): a full table takes a newcomer only in place of its lowest-threat
	/// entry, only when the newcomer's threat is higher, and never in place of the current target.
	/// </summary>
	[TestFixture]
	public class AggressionCapTests
	{
		private const long TARGET = 9000L;
		private const long NEWCOMER = 9999L;

		private AggressionController controller;
		private readonly List<long> removed = new List<long>();

		[SetUp]
		public void SetUp()
		{
			AggressionDispatcher.Clear();
			removed.Clear();
			// One point per damage, no flat bonus and no decay: a hit of N gives N threat.
			controller = new AggressionController
			{
				DamageWeight = 1f,
				HitBonusPoints = 0f,
				DecayRate = 0f,
				TargetVarietyChance = 0f,
			};
			controller.EntryRemoved = id => removed.Add(id);
		}

		[TearDown]
		public void TearDown() => AggressionDispatcher.Clear();

		/// <summary>Fills the table to its cap: character 1 holds 10 threat, 2 holds 20, and so on.</summary>
		private void Fill(int count)
		{
			for (int i = 1; i <= count; ++i)
			{
				Assert.IsTrue(controller.RecordDamage(i, i * 10));
			}
		}

		[Test]
		public void TheDefaultCap_IsSixteen()
		{
			Assert.AreEqual(16, NpcStorageCaps.DefaultMaxThreatEntries);
			Assert.AreEqual(NpcStorageCaps.DefaultMaxThreatEntries, new AggressionController().MaxEntries);

			AIArchetypeTemplate archetype = ScriptableObject.CreateInstance<AIArchetypeTemplate>();
			try
			{
				Assert.AreEqual(NpcStorageCaps.DefaultMaxThreatEntries, archetype.MaxThreatEntries);
			}
			finally
			{
				Object.DestroyImmediate(archetype);
			}
		}

		[Test]
		public void AFullTable_TakesNoOneMore_UnlessSomeoneMakesWay()
		{
			Fill(controller.MaxEntries);
			Assert.AreEqual(16, controller.Count);

			Assert.IsTrue(controller.RecordDamage(NEWCOMER, 500));
			Assert.AreEqual(16, controller.Count, "The table never grows past its cap.");
		}

		[Test]
		public void AHigherThreatNewcomer_ReplacesTheLowestEntry()
		{
			Fill(16);

			Assert.IsTrue(controller.RecordDamage(NEWCOMER, 15));
			Assert.AreEqual(0f, controller.GetPoints(1), "Character 1 (10 threat, the lowest) made way.");
			Assert.IsNull(controller.GetEntry(1));
			Assert.AreEqual(15f, controller.GetPoints(NEWCOMER), 0.001f);
			CollectionAssert.AreEqual(new[] { 1L }, removed, "It leaves through the usual removal, so the reverse index hears of it.");
		}

		[Test]
		public void ANewcomerNoHigherThanTheLowest_IsRefused()
		{
			Fill(16);

			Assert.IsFalse(controller.RecordDamage(NEWCOMER, 10), "Equal to the lowest is not higher.");
			Assert.IsFalse(controller.RecordDamage(NEWCOMER, 3));
			Assert.IsNull(controller.GetEntry(NEWCOMER), "Nothing is recorded for a refused newcomer.");
			Assert.AreEqual(10f, controller.GetPoints(1), 0.001f, "The lowest entry keeps its place.");
			Assert.IsEmpty(removed);

			Assert.IsFalse(controller.AddPoints(NEWCOMER, -50f), "A de-aggro brings no threat, so it never gets in.");
			Assert.IsFalse(controller.RecordHealing(NEWCOMER, 0));
			Assert.IsFalse(controller.RecordResourceSpent(NEWCOMER, 0));
		}

		[Test]
		public void AnExistingEntry_IsAlwaysUpdated_WhenTheTableIsFull()
		{
			Fill(16);

			Assert.IsTrue(controller.RecordDamage(1, 1));
			Assert.AreEqual(11f, controller.GetPoints(1), 0.001f);
			Assert.AreEqual(16, controller.Count);
		}

		[Test]
		public void TheCurrentTarget_IsNeverReplaced_EvenWhenItIsTheLowest()
		{
			controller.CurrentTargetId = () => TARGET;
			Assert.IsTrue(controller.RecordDamage(TARGET, 1));
			for (int i = 1; i < 16; ++i)
			{
				Assert.IsTrue(controller.RecordDamage(i, i * 10));
			}

			Assert.IsTrue(controller.RecordDamage(NEWCOMER, 500));
			Assert.AreEqual(1f, controller.GetPoints(TARGET), 0.001f, "The target is the lowest, and stays.");
			CollectionAssert.AreEqual(new[] { 1L }, removed, "The lowest entry that is not the target goes instead.");
		}

		[Test]
		public void ATableHoldingOnlyTheTarget_RefusesEveryone()
		{
			controller.MaxEntries = 1;
			controller.CurrentTargetId = () => TARGET;
			Assert.IsTrue(controller.RecordDamage(TARGET, 1));

			Assert.IsFalse(controller.RecordDamage(NEWCOMER, 1000));
			Assert.AreEqual(1f, controller.GetPoints(TARGET), 0.001f);
			Assert.IsNull(controller.GetEntry(NEWCOMER));
		}

		[Test]
		public void Replacement_TieGoesToTheLowestCharacterId()
		{
			Dictionary<long, AggressionEntry> table = new Dictionary<long, AggressionEntry>
			{
				[7] = new AggressionEntry { Points = 5f },
				[3] = new AggressionEntry { Points = 5f },
				[9] = new AggressionEntry { Points = 8f },
			};
			Assert.IsTrue(AggressionController.TryChooseReplacement(table, 0L, 6f, out long replaced));
			Assert.AreEqual(3L, replaced);
			Assert.IsTrue(AggressionController.TryChooseReplacement(table, 3L, 6f, out replaced));
			Assert.AreEqual(7L, replaced, "With 3 protected, the other 5-point entry.");
			Assert.IsFalse(AggressionController.TryChooseReplacement(table, 0L, 5f, out replaced));
			Assert.AreEqual(0L, replaced);
		}

		[Test]
		public void AnArchetype_MayRaiseTheCap_ForABoss()
		{
			AIArchetypeTemplate boss = ScriptableObject.CreateInstance<AIArchetypeTemplate>();
			try
			{
				boss.MaxThreatEntries = 64;
				Assert.AreEqual(64, AggressionState.ResolveMaxEntries(boss));
				Assert.AreEqual(NpcStorageCaps.DefaultMaxThreatEntries, AggressionState.ResolveMaxEntries(null),
					"No archetype: the default.");
				boss.MaxThreatEntries = 0;
				Assert.AreEqual(1, AggressionState.ResolveMaxEntries(boss), "Never below one entry.");

				List<string> problems = new List<string>();
				boss.Validate(problems);
				Assert.IsTrue(problems.Exists(p => p.Contains("MaxThreatEntries")), "An archetype below one entry is reported.");
			}
			finally
			{
				Object.DestroyImmediate(boss);
			}

			controller.MaxEntries = 64;
			Fill(64);
			Assert.AreEqual(64, controller.Count, "A raised cap holds a raid.");
			Assert.IsFalse(controller.RecordDamage(NEWCOMER, 5));
			Assert.AreEqual(64, controller.Count);
		}

		[Test]
		public void AStateWithNoBrain_HasTheDefaultCap_AndProtectsNobody()
		{
			AggressionState state = new AggressionState(new StubCharacter { ID = 1 });
			state.ConfigureDefaults();
			Assert.AreEqual(NpcStorageCaps.DefaultMaxThreatEntries, state.Controller.MaxEntries);
			Assert.IsNotNull(state.Controller.CurrentTargetId, "The state wires the target lookup.");
			Assert.AreEqual(0L, state.Controller.CurrentTargetId());

			state.Configure(1f, 0.6f, 5f, 3f, 30f, 0.15f);
			Assert.AreEqual(NpcStorageCaps.DefaultMaxThreatEntries, state.Controller.MaxEntries);
			state.Destroy();
		}
	}
}
