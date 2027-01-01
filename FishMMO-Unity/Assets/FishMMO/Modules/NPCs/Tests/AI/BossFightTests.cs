using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// A boss fight's clock: the timed mechanics run only while the boss fights, it enrages after its time, a fight that goes quiet
	/// resets the encounter, and its lines name the boss. Also the built lair boss (BossNpcBuilder) and its fight.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What was wrong.</b> The boss think step ticked the timed mechanics whatever the boss was doing, so a boss standing idle
	/// with a player near (its think running) slammed the air and called its adds in before anyone pulled it. Nothing ended a fight
	/// whose party died at the boss's feet: it stood there hurt, in its last phase, among its adds, for the next party.
	/// </para>
	/// <para>
	/// The clock runs on a script and no brain (<c>TickFight(null, ...)</c>): with no mechanics to fire and nobody to hear the
	/// lines, it needs none. The wiring into the brain is pinned by source scan, each with its control run.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class BossFightTests
	{
		private const string AI_ROOT = "Assets/FishMMO/Server/Implementation/World/SceneServer/AI/";

		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void DestroyCreated()
		{
			foreach (Object o in created)
			{
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			created.Clear();
		}

		private BossScript Script(float enrage, float calm)
		{
			BossScript script = ScriptableObject.CreateInstance<BossScript>();
			created.Add(script);
			script.EnrageSeconds = enrage;
			script.CalmResetSeconds = calm;
			return script;
		}

		// --- The rules -----------------------------------------------------------------------------------

		[Test]
		public void Enrage_ComesAtItsTime_AndNeverWhenUnset()
		{
			Assert.IsFalse(BossScriptState.ShouldEnrage(239.9f, 240f));
			Assert.IsTrue(BossScriptState.ShouldEnrage(240f, 240f));
			Assert.IsFalse(BossScriptState.ShouldEnrage(100000f, 0f), "0 never enrages");
		}

		[Test]
		public void AQuietFight_EndsAfterItsTime_OnlyOnceStarted_AndNeverWhenUnset()
		{
			Assert.IsFalse(BossScriptState.ShouldCalmReset(true, 19.9f, 20f));
			Assert.IsTrue(BossScriptState.ShouldCalmReset(true, 20f, 20f));
			Assert.IsFalse(BossScriptState.ShouldCalmReset(false, 1000f, 20f), "no fight, nothing to end");
			Assert.IsFalse(BossScriptState.ShouldCalmReset(true, 1000f, 0f), "0 never ends one");
		}

		[Test]
		public void Enraged_TheMechanicsRunFaster_NeverSlower()
		{
			Assert.AreEqual(0.05f, BossScriptState.MechanicDelta(0.05f, false, 3f), 1e-6f);
			Assert.AreEqual(0.1f, BossScriptState.MechanicDelta(0.05f, true, 2f), 1e-6f);
			Assert.AreEqual(0.05f, BossScriptState.MechanicDelta(0.05f, true, 0.5f), 1e-6f, "a rate under 1 cannot slow a boss down");
		}

		[Test]
		public void ALine_NamesTheBoss_FromACapital()
		{
			Assert.AreEqual("A treefolk warlord has fallen.", BossScriptState.FormatAnnouncement("{boss} has fallen.", "a treefolk warlord"));
			Assert.AreEqual("A treefolk warlord shouts.", BossScriptState.FormatAnnouncement("{boss} shouts.", "a treefolk warlord(Clone)"));
			Assert.AreEqual("Kneel!", BossScriptState.FormatAnnouncement("kneel!", "a warlord"));
			Assert.AreEqual("The boss roars.", BossScriptState.FormatAnnouncement("{boss} roars.", null));
			Assert.IsNull(BossScriptState.FormatAnnouncement("  ", "a warlord"), "no line, nothing said");
			Assert.IsNull(BossScriptState.FormatAnnouncement(null, "a warlord"));
		}

		// --- The clock -----------------------------------------------------------------------------------

		[Test]
		public void TheClock_RunsOnlyWhileFighting_AndEnragesOnTime()
		{
			var state = new BossScriptState(Script(enrage: 10f, calm: 20f));
			Assert.IsFalse(state.TickFight(null, false, 30f), "an unpulled boss has no fight to end");
			Assert.IsFalse(state.FightStarted, "standing about is not a fight");
			Assert.AreEqual(0f, state.CalmSeconds);

			state.TickFight(null, true, 6f);
			Assert.IsTrue(state.FightStarted);
			Assert.IsFalse(state.Enraged);
			state.TickFight(null, false, 5f);
			Assert.IsFalse(state.Enraged, "a lull does not count towards the enrage");
			state.TickFight(null, true, 4f);
			Assert.IsTrue(state.Enraged, "ten seconds of fighting");
			Assert.AreEqual(0f, state.CalmSeconds, "fighting again ends the lull");
		}

		[Test]
		public void AFightThatGoesQuiet_Resets_AndTheResetStartsAfresh()
		{
			var state = new BossScriptState(Script(enrage: 5f, calm: 20f));
			state.TickFight(null, true, 6f);
			Assert.IsTrue(state.Enraged);

			Assert.IsFalse(state.TickFight(null, false, 19f), "not yet quiet long enough");
			Assert.IsTrue(state.TickFight(null, false, 1f), "twenty quiet seconds end it");

			state.Reset();
			Assert.IsFalse(state.FightStarted);
			Assert.IsFalse(state.Enraged);
			Assert.AreEqual(0f, state.CalmSeconds);
			Assert.AreEqual(0, state.CurrentPhaseIndex);
			Assert.IsFalse(state.TickFight(null, false, 60f), "after the reset there is no fight to end");
		}

		[Test]
		public void AScriptWithNoClock_NeverEnrages_NorResets()
		{
			var state = new BossScriptState(Script(enrage: 0f, calm: 0f));
			state.TickFight(null, true, 10000f);
			Assert.IsFalse(state.Enraged);
			Assert.IsFalse(state.TickFight(null, false, 10000f));
		}

		// --- The wiring, by source scan ------------------------------------------------------------------

		[Test]
		public void TheBrain_TicksTheMechanicsOnlyThroughTheFightsClock_AndResetsAQuietFight()
		{
			string brain = SourceScanPins.ReadCode(AI_ROOT + "AIController.cs");
			SourceScanPins.HoldsAndFires("boss think", brain,
				code => code.Contains("BossState.TickMechanics(")
					? "the think ticks the mechanics outside the fight's clock"
					: SourceScanPins.InOrder(code, "if (BossState.TickFight(this, IsInCombatState, dt))", "ResetBossFight();"),
				SourceScanPins.Replace("if (BossState.TickFight(this, IsInCombatState, dt))", "BossState.TickMechanics(this, dt); if (false)"),
				"the mechanics fire while the boss stands idle");
			SourceScanPins.HoldsAndFires("ResetBossFight", brain,
				code => SourceScanPins.InOrder(SourceScanPins.Body(code, "private void ResetBossFight()"),
					"damageController.CompleteHeal();", "AggressionState?.Clear();", "ResetBossScriptForLeash();"),
				SourceScanPins.Replace("damageController.CompleteHeal();", string.Empty),
				"a quiet fight resets the phases and leaves the boss hurt");

			string state = SourceScanPins.ReadCode(AI_ROOT + "Boss/BossScriptState.cs");
			SourceScanPins.HoldsAndFires("TickFight", state,
				code => SourceScanPins.InOrder(SourceScanPins.Body(code, "public bool TickFight("),
					"if (!fighting)", "return ShouldCalmReset(", "TickMechanics(controller, MechanicDelta("),
				SourceScanPins.Replace("if (!fighting)", "if (false)"),
				"the clock runs, and the mechanics fire, whether or not the boss is fighting");
		}

		[Test]
		public void ADeadBoss_IsAnnounced_ByTheAIsKillSubscriber()
		{
			string dispatcher = SourceScanPins.ReadCode(AI_ROOT + "AggressionDispatcher.cs");
			SourceScanPins.HoldsAndFires("OnCharacterKilled", dispatcher,
				code => SourceScanPins.InOrder(SourceScanPins.Body(code, "private static void OnCharacterKilled("),
					"dispatch[i].HandleKilled(victim);", "AIController.NoteKilled(victim);"),
				SourceScanPins.Replace("AIController.NoteKilled(victim);", string.Empty),
				"a boss dies without a word");
		}

		[Test]
		public void AnAdd_FightsAsItsBossesRaceAndSide_SetUpBeforeItsBrain()
		{
			string state = SourceScanPins.ReadCode(AI_ROOT + "Boss/BossScriptState.cs");
			SourceScanPins.HoldsAndFires("SpawnAdd settings", state,
				code => SourceScanPins.InOrder(SourceScanPins.Body(code, "private static AIController SpawnAdd("),
					"MoveGameObjectToScene(instance.gameObject, scene);", "settings?.OnSpawned(instance, null);", "host.Prepare(npc, position);"),
				SourceScanPins.Replace("settings?.OnSpawned(instance, null);", string.Empty),
				"an add spawns as its prefab's race, with whatever its pooled instance last carried");
			SourceScanPins.HoldsAndFires("AddSettings", state,
				code => SourceScanPins.InOrder(SourceScanPins.Body(code, "internal static NPCSpawnableSettings AddSettings("),
					"FactionOverride = (boss as NPC)?.RaceTemplate,", "Allegiance = allegiance,"),
				SourceScanPins.Replace("FactionOverride = (boss as NPC)?.RaceTemplate,", string.Empty),
				"an add keeps its prefab's race");
		}

		// --- The resource maximums ------------------------------------------------------------------------

		[Test]
		public void HealthManaAndStamina_HaveNoCeiling_SoABossOrGearCanRaiseThem()
		{
			/* They were clamped at 100, the starting value: no bonus, gear or boss could take any of them past it (a boss's
			 * attribute bonus of 1500% read 100). They are balanced by what raises them, not by a ceiling. The clamp itself
			 * stays, for the floor of 0. */
			foreach (string name in new[] { "Health", "Mana", "Stamina" })
			{
				CharacterAttributeTemplate template = AssetDatabase.LoadAssetAtPath<CharacterAttributeTemplate>(
					$"Assets/FishMMO/Templates/Entity/CharacterAttributes/Resource/{name}.asset");
				Assert.IsNotNull(template, name);
				Assert.AreEqual(int.MaxValue, template.MaxValue, $"{name} has no ceiling");
				Assert.AreEqual(0, template.MinValue, $"{name} still cannot fall under 0");
				Assert.AreEqual(100, template.InitialValue, $"{name} still starts at 100");
			}
		}

		// --- The built boss ------------------------------------------------------------------------------

		[Test]
		public void TheWarlord_IsABoss_WithAWholeFight()
		{
			GameObject warlord = AssetDatabase.LoadAssetAtPath<GameObject>(BossNpcBuilder.WarlordPath);
			Assert.IsNotNull(warlord, "the warlord is built (Build boss NPCs)");
			Assert.AreEqual(NPCPrefabFactory.KIND_BOSS, NPCPrefabFactory.Classify(warlord));
			BossScript script = AIBrainCatalogueEditorUtility.GetBossScript(warlord);
			Assert.IsNotNull(script);
			Assert.AreSame(AssetDatabase.LoadAssetAtPath<BossScript>(BossNpcBuilder.ScriptPath), script);

			NPC npc = warlord.GetComponent<NPC>();
			Assert.IsNotNull(npc.LootTable, "a boss drops loot");
			Assert.Greater(npc.LootTable.MaximumCurrency, 0, "and coin");
			Assert.IsNotNull(npc.AttributeBonuses);
			Assert.IsTrue(npc.AttributeBonuses.TryGetNPCAttribute("Health", out NPCAttribute health), "the warlord's health is its own");
			Assert.IsTrue(health.IsScalar);
			Assert.Greater(health.Min, 100, "a boss has more health than a player");

			Assert.AreEqual(3, script.Phases.Count);
			for (int i = 1; i < script.Phases.Count; i++)
			{
				Assert.Less(script.Phases[i].HealthThreshold, script.Phases[i - 1].HealthThreshold, "phases run from full health down");
				Assert.IsNotEmpty(script.Phases[i].SpawnOnEnter, $"phase {i} calls its raiders");
				Assert.AreEqual(script.Phases[i].SpawnOnEnter.Count, script.Phases[i].SpawnOffsets.Count, $"phase {i}: a spot for every add");
				Assert.IsFalse(string.IsNullOrWhiteSpace(script.Phases[i].PhaseAnnouncement));
			}
			Assert.LessOrEqual(script.Phases[1].SpawnOnEnter.Count + script.Phases[2].SpawnOnEnter.Count, script.MaxLiveAdds,
				"the phase adds fit under the cap");
			Assert.Greater(script.EnrageSeconds, 0f);
			Assert.Greater(script.CalmResetSeconds, 0f);
			Assert.IsNotEmpty(script.EnrageBuffs);
			Assert.IsTrue(script.StandingBuffs.Exists(b => b != null && b.name == "See Invisible"), "it sees the invisible");
			Assert.IsTrue(script.ResetOnLeash);

			// Every mechanic names an ability the warlord knows, or it never fires (AIUtility.FindAbilityByTemplate).
			var known = new HashSet<int>();
			foreach (CachedScriptableObject ability in npc.Abilities)
			{
				known.Add(NPCPrefabFactory.ComputeTemplateID(ability));
			}
			Assert.IsNotEmpty(script.TimedMechanics);
			foreach (BossTimedMechanic mechanic in script.TimedMechanics)
			{
				Assert.Contains(mechanic.AbilityTemplateID, new List<int>(known), "a timed ability the warlord knows");
				Assert.Greater(mechanic.Interval, 0f);
			}

			// Said in chat: the built-in font's plain characters only.
			foreach (string line in new[] { script.PullAnnouncement, script.EnrageAnnouncement, script.DefeatAnnouncement,
				script.Phases[1].PhaseAnnouncement, script.Phases[2].PhaseAnnouncement })
			{
				Assert.IsFalse(string.IsNullOrWhiteSpace(line));
				foreach (char c in line)
				{
					Assert.IsTrue(c >= ' ' && c <= '~', $"'{line}' uses '{c}', which the built-in font may not draw");
				}
			}
		}
	}
}
