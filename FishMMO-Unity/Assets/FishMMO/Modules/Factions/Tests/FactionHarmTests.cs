using System.IO;
using System.Reflection;
using Nucleus.Components;
using NUnit.Framework;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins three combat and client fixes to their source, where a regression would be silent in play.
	/// </summary>
	public class FactionHarmTests
	{
		private static string Read(string relative) =>
			ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO", relative));

		private static string ReadModule(string relative) =>
			ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO/Modules/Factions", relative));

		/// <summary>
		/// None of the shipped damage events carried an alliance condition, so every hit landed on neutrals, allies, party
		/// and guild. The rule now lives where every damage source passes.
		/// </summary>
		[Test]
		public void AggressiveNpcsOfOneFactionAreOneSide()
		{
			// elf raiders (aggressive, to attack every player) fought each other, because aggression made everyone an
			// enemy before the factions were asked. Two NPCs of one faction are allies; aggression widens only past it.
			string controller = ReadModule("Runtime/FactionController.cs");
			int sameFaction = controller.IndexOf("if (AreOneNpcSide(mine?.OwnFaction, theirs?.OwnFaction, RaceTemplate, otherRace))", System.StringComparison.Ordinal);
			int aggression = controller.IndexOf("if (includeAggression && AggressionMakesEnemies(npcPair, IsAggressive, otherFactionController.IsAggressive))", System.StringComparison.Ordinal);
			LogAssert.IsTrue(sameFaction > 0, "the same-side rule is there");
			LogAssert.IsTrue(aggression > sameFaction, "and it is asked before aggression makes anyone an enemy");
		}

		/// <summary>
		/// One side is one faction: the allegiance if sworn to one, else the race's own. An NPC of a race no faction lists was
		/// one side with nobody, so an aggressive pack of them fought itself: of one race they are one side, and a faction
		/// decides when either has one.
		/// </summary>
		[Test]
		public void NpcsOfOneRaceWithoutAFactionAreOneSide()
		{
			var goblin = UnityEngine.ScriptableObject.CreateInstance<RaceTemplate>();
			var skeleton = UnityEngine.ScriptableObject.CreateInstance<RaceTemplate>();
			var human = UnityEngine.ScriptableObject.CreateInstance<RaceTemplate>();
			var humans = UnityEngine.ScriptableObject.CreateInstance<FactionTemplate>();
			var brigands = UnityEngine.ScriptableObject.CreateInstance<FactionTemplate>();
			try
			{
				LogAssert.IsTrue(FactionController.AreOneNpcSide(null, null, goblin, goblin), "two goblins (no faction) are one pack");
				LogAssert.IsFalse(FactionController.AreOneNpcSide(null, null, goblin, skeleton), "a goblin and a skeleton are not");
				LogAssert.IsFalse(FactionController.AreOneNpcSide(null, null, null, null), "two NPCs with no race are not");
				LogAssert.IsTrue(FactionController.AreOneNpcSide(brigands, brigands, human, goblin), "one faction is one side, whatever the race (a sworn band of several races)");
				LogAssert.IsFalse(FactionController.AreOneNpcSide(humans, brigands, human, human), "two factions are two sides, even of one race (a human sworn to the brigands)");
				LogAssert.IsFalse(FactionController.AreOneNpcSide(humans, null, human, human), "a faction and none are two sides");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(goblin);
				UnityEngine.Object.DestroyImmediate(skeleton);
				UnityEngine.Object.DestroyImmediate(human);
				UnityEngine.Object.DestroyImmediate(humans);
				UnityEngine.Object.DestroyImmediate(brigands);
			}
		}

		/// <summary>
		/// Aggression made an aggressive NPC the enemy of every NPC outside its side, other monsters and deer included, so
		/// neighbouring camps fought. Against a player's side either side's aggression still counts; between two NPCs only
		/// when exactly one is aggressive (a monster still goes for townsfolk and guards, and their blows land on it).
		/// </summary>
		[Test]
		public void AggressionBetweenNpcsCountsOnlyAgainstThePeaceful()
		{
			LogAssert.IsTrue(FactionController.AggressionMakesEnemies(false, true, false), "an aggressive monster is a player's enemy");
			LogAssert.IsTrue(FactionController.AggressionMakesEnemies(false, false, true), "whichever side asks");
			LogAssert.IsFalse(FactionController.AggressionMakesEnemies(false, false, false), "a peaceful NPC is not");
			LogAssert.IsFalse(FactionController.AggressionMakesEnemies(true, true, true), "two aggressive NPCs leave each other alone");
			LogAssert.IsTrue(FactionController.AggressionMakesEnemies(true, true, false), "an aggressive NPC goes for a peaceful one");
			LogAssert.IsTrue(FactionController.AggressionMakesEnemies(true, false, true), "and the peaceful one may strike back");
			LogAssert.IsFalse(FactionController.AggressionMakesEnemies(true, false, false), "two peaceful NPCs never fight by aggression");

			// Wildlife: an aggressive monster does not hunt deer.
			string controller = ReadModule("Runtime/FactionController.cs");
			LogAssert.IsTrue(controller.Contains("return includeAggression && !npcPair && (IsAggressive || otherFactionController.IsAggressive)"),
				"wildlife is widened to an enemy only against a player's side");
		}

		[Test]
		public void EveryDamageSourceAsksWhoMayBeHarmed()
		{
			string damage = Read("Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterDamageController.cs");
			LogAssert.IsTrue(damage.Contains("if (!HarmRule.Allows(attacker, Character))"),
				"CharacterDamageController.Damage refuses harm the rule does not allow");

			/* The rule is Core (HarmRule); features supply relations, asked in order until one decides: the arena's sides
			 * first (whatever anyone's toggle says), then wildlife, then companions (never friendly fire), then factions and
			 * the toggles. */
			var order = new System.Collections.Generic.List<System.Type>();
			foreach (IHarmRelation relation in HarmRule.Relations)
			{
				order.Add(relation.GetType());
			}
			// The arena's relation is the Matchmaking module's; by name, and only when that module is installed.
			int arena = order.FindIndex(t => t.Name == "ArenaHarmRelation");
			int wildlife = order.IndexOf(typeof(WildlifeHarmRelation));
			int companions = order.IndexOf(typeof(CompanionHarmRelation));
			int factions = order.IndexOf(typeof(FactionHarmRelation));
			LogAssert.IsTrue(wildlife >= 0 && companions >= 0 && factions >= 0, "the shipped relations are discovered");
			LogAssert.IsTrue((arena < 0 || arena < wildlife) && wildlife < companions && companions < factions,
				"arena, then wildlife, then companions, then factions: aggression is never friendly fire");

			string rule = Read("Shared/Implementation/Entity/Relations/HarmRule.cs");
			// Through the core companion seam (a pet answers NPC.CompanionOwner).
			LogAssert.IsTrue(rule.Contains("character is NPC npc && npc.CompanionOwner != null ? npc.CompanionOwner : character"),
				"a pet answers as its owner, attacking and attacked");
			LogAssert.IsTrue(rule.Contains("party.ID != 0 && party.ID == otherParty.ID") && rule.Contains("guild.ID != 0 && guild.ID == otherGuild.ID"),
				"companions are the same non-zero party or guild");
			const string ArenaRelationPath = "Assets/FishMMO/Modules/Matchmaking/Runtime/ArenaHarmRelation.cs";
			if (ProjectFiles.Exists(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), ArenaRelationPath)))
			{
				LogAssert.IsTrue(ProjectFiles.ReadAllText(ArenaRelationPath).Contains("ArenaTeamRegistry.TryResolveAlliance(attackerSide, defenderSide, out FactionAllianceLevel arenaLevel)"),
					"inside an arena the match's sides decide");
			}
			string faction = ReadModule("Runtime/FactionHarmRelation.cs");
			LogAssert.IsTrue(faction.Contains("defenderFaction.AggressionEnabled") && faction.Contains("attackerFaction.AggressionEnabled"),
				"either side's aggression opens neutrals (the defender's is how a struck neutral fights back)");
		}

		/// <summary>With a feature's relation removed (its module deleted), the rule still answers, without that feature's say.</summary>
		[Test]
		public void TheRuleAnswersWithAnyRelationRemoved()
		{
			try
			{
				LogAssert.IsTrue(HarmRule.Uninstall(typeof(FactionHarmRelation)), "the faction relation was installed");
				foreach (IHarmRelation relation in HarmRule.Relations)
				{
					LogAssert.IsFalse(relation is FactionHarmRelation, "and is gone");
				}
				LogAssert.IsTrue(HarmRule.MayHarm(null, null, out FishMMO.Shared.Core.ICharacter aggressor) && aggressor == null, "the world harms freely");
			}
			finally
			{
				HarmRule.Rediscover();
			}
		}

		/// <summary>
		/// Nameplates carry a standing mark (swords, lozenge, shield) tinted by the viewer's standing colour; the player's
		/// own plate shows the swords only while their aggression is on.
		/// </summary>
		[Test]
		public void NameplateMarksFollowStanding()
		{
			string display = Read("Client/World/ClientNameplateDisplay.cs");
			LogAssert.IsTrue(display.Contains("NameplateMark mark = Standing(localCharacter, character, out Color tint);") &&
				display.Contains("plate.SetMark(mark, tint);") && display.Contains("plate.AllianceTint = tint;"),
				"every plate the sweep draws is marked and coloured by the one standing rule");
			LogAssert.IsTrue(display.Contains("tint = aggressive ? ColorVision.Hostile : ColorVision.Neutral;") &&
				display.Contains("return aggressive ? NameplateMark.Hostile : NameplateMark.None;"),
				"the player's own plate is red with crossed swords while aggression is on, neutral and unmarked while off");
			LogAssert.IsTrue(display.Contains("tint = aggressive ? ColorVision.Hostile : ColorVision.Friendly;") &&
				display.Contains("return aggressive ? NameplateMark.Hostile : NameplateMark.Friendly;"),
				"the player's own pet is red with crossed swords while their aggression is on, a friendly shield while off");
			LogAssert.IsTrue(display.Contains("				if (visible)\n				{"),
				"the sweep marks every visible plate, the player's own pet included");
			LogAssert.IsTrue(display.Contains("if (SameGuild(instance?.localCharacter, character))") &&
				display.Contains("plate.SetLine(NameplateSlot.GuildName, guildLine.Text, ColorVision.Friendly);") &&
				display.Contains("plate.SetLine(NameplateSlot.GuildName, guildLine.Text);"),
				"guild rows are green for the local player's guild, own row included, and grey for every other guild");
			LogAssert.IsTrue(Read("Client/Client.cs").Contains("ClientNameplateDisplay.ApplyGuildRowColor(c);"),
				"a guild row is coloured the moment it is written, not a sweep later");

			string target = Read("Client/GUI/World/Target/UITKTarget.cs");
			LogAssert.IsTrue(target.Contains("mark = ClientNameplateDisplay.Standing(Character, card.Character, out color);"),
				"both target cards take their colour and mark from the plates' rule");
			LogAssert.IsTrue(target.Contains("RefreshStanding(pinnedCard)") && target.Contains("RefreshStanding(hoverCard)"),
				"a card's standing is re-read while it is up, so a pin follows an aggression toggle");
			string targetUxml = Read("Client/GUI/World/Target/UITarget.uxml");
			LogAssert.IsTrue(System.Text.RegularExpressions.Regex.Matches(targetUxml, "name=\"target-mark\"").Count == 2,
				"the pinned and the hover card each carry a mark element");
			LogAssert.IsTrue(System.Text.RegularExpressions.Regex.Matches(targetUxml, "name=\"target-reason\"").Count == 2,
				"and each carries the line saying why the target stands as it does");
			string targetUss = Read("Client/GUI/World/Target/UITarget.uss");

			string controller = ReadModule("Runtime/FactionController.cs");
			LogAssert.IsTrue(controller.Contains("FactionAllianceLevel allianceLevel = GetDisplayedAllianceLevel(otherFactionController);"),
				"the nameplate colour and the mark follow one standing rule");

			string uss = Read("Client/GUI/Nameplates/UINameplates.uss");
			foreach (string art in new[] { "NameplateHostile.png", "NameplateNeutral.png", "NameplateFriendly.png" })
			{
				LogAssert.IsTrue(uss.Contains($"url(\"Icons/{art}\")"), $"UINameplates.uss draws {art}");
				LogAssert.IsTrue(targetUss.Contains($"url(\"../../Nameplates/Icons/{art}\")"), $"UITarget.uss draws {art}");
				LogAssert.IsTrue(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO/Client/GUI/Nameplates/Icons", art)),
					$"{art} ships beside the stylesheet");
			}
		}

		/// <summary>The toggle is the server's to write, and everyone reads it.</summary>
		[Test]
		public void AggressionIsServerWrittenAndObserved()
		{
			string controller = ReadModule("Runtime/FactionController.cs");
			/* The toggle is a member of the layer every reader receives, written by the server only, and every client write
			 * of it is rejected. */
			LogAssert.IsTrue(controller.Contains("component.AggressionEnabled.Value = enabled;") &&
				controller.Contains("component.AggressionEnabled.Value = aggressionEnabled;"),
				"each change and the opening value are written to the component");
			LogAssert.IsNull(typeof(FactionControllerComponent).GetCustomAttribute<AudienceAttribute>(false),
				"the toggle's layer reaches the owner and every observer");
			LogAssert.IsTrue(typeof(IMemberWriteValidator<bool>).IsAssignableFrom(typeof(FactionControllerComponent)),
				"a client's write of the toggle is refused");
			LogAssert.IsTrue(controller.Contains("if (component != null && base.IsStarted(NetworkRole.Server))"),
				"only the server writes a change");
			LogAssert.IsTrue(FactionController.AggressionLockSeconds > 0f,
				"turning aggression off is locked for a while after a hit that needed it");
		}

		/// <summary>
		/// The lock: 5 minutes, restarted by any hit or kill made with aggression on and by any hit taken with it on; the owner
		/// learns the server's lock (hits taken are seen only there) through the owner-only layer of its faction state.
		/// </summary>
		[Test]
		public void AggressionLockIsFiveMinutesRestartedByHitsMadeOrTaken()
		{
			LogAssert.AreEqual(300f, FactionController.AggressionLockSeconds, "the lock is five minutes");
			string rule = Read("Shared/Implementation/Entity/Relations/HarmRule.cs");
			int allows = rule.IndexOf("public static bool Allows(", System.StringComparison.Ordinal);
			int end = rule.IndexOf("private static bool IsUnrestricted", allows, System.StringComparison.Ordinal);
			string body = rule.Substring(allows, end - allows);
			LogAssert.IsTrue(body.Contains("relation.OnAllowed(attackerSide, defenderSide)"), "an allowed hit is told to every relation");
			LogAssert.IsTrue(body.Contains("NoteRefusal(attacker, defender, refusedBy)"), "a refused hit is offered to the auto-aggression count");
			string faction = ReadModule("Runtime/FactionHarmRelation.cs");
			int onAllowed = faction.IndexOf("public void OnAllowed(", System.StringComparison.Ordinal);
			string allowedBody = faction.Substring(onAllowed, faction.IndexOf("private static void RefreshLockIfAggressive", onAllowed, System.StringComparison.Ordinal) - onAllowed);
			LogAssert.IsTrue(allowedBody.Contains("RefreshLockIfAggressive(attackerSide)") && allowedBody.Contains("RefreshLockIfAggressive(defenderSide)"),
				"an allowed hit restarts the lock of each side whose aggression is on, attacker and defender");
			string controller = ReadModule("Runtime/FactionController.cs");
			LogAssert.IsTrue(controller.Contains("component.AggressionLockedUntilTick.Value = aggressionLockedUntilTick;") &&
				typeof(FactionControllerOwnerComponent).GetField("AggressionLockedUntilTick") != null &&
				typeof(FactionControllerOwnerComponent).GetCustomAttribute<AudienceAttribute>(false)?.Audience == ComponentAudience.ControllerOnly,
				"the lock end is sent to the owner only");
		}

		/// <summary>Three different casts at the same character within 10 s turn aggression on; projectiles of one cast count once.</summary>
		[Test]
		public void ThreeRefusedCastsAtOneTargetWithinTheWindowProvoke()
		{
			AggressionProvocation p = default;
			LogAssert.IsFalse(p.Note(7, 100, 0f, 3, 10f), "first cast");
			LogAssert.IsFalse(p.Note(7, 100, 0.1f, 3, 10f), "a second projectile of the same cast does not count");
			LogAssert.IsFalse(p.Note(7, 200, 4f, 3, 10f), "second cast");
			LogAssert.IsTrue(p.Note(7, 300, 9f, 3, 10f), "third cast within 10 s provokes");
			LogAssert.IsFalse(p.Note(7, 400, 9.5f, 3, 10f), "the count starts again after provoking");
		}

		[Test]
		public void RefusedCastsOutsideTheWindowOrAtAnotherTargetDoNotProvoke()
		{
			AggressionProvocation p = default;
			p.Note(7, 1, 0f, 3, 10f);
			p.Note(7, 2, 5f, 3, 10f);
			LogAssert.IsFalse(p.Note(7, 3, 11f, 3, 10f), "the oldest of the three is 11 s old");
			LogAssert.IsTrue(p.Note(7, 4, 14f, 3, 10f), "the window slides: casts at 5, 11 and 14 s provoke");

			AggressionProvocation q = default;
			q.Note(7, 1, 0f, 3, 10f);
			q.Note(7, 2, 1f, 3, 10f);
			LogAssert.IsFalse(q.Note(8, 3, 2f, 3, 10f), "a different target starts the count again");
			LogAssert.IsFalse(q.Note(7, 4, 3f, 3, 10f), "and returning to the first starts again too");
		}

		/// <summary>Only the struck character of a cast counts (never area splash), and only for want of aggression.</summary>
		[Test]
		public void OnlyAStruckNonCompanionCountsTowardAutoAggression()
		{
			string rule = Read("Shared/Implementation/Entity/Relations/HarmRule.cs");
			int start = rule.IndexOf("private static void NoteRefusal(", System.StringComparison.Ordinal);
			string body = rule.Substring(start, rule.IndexOf("public static bool AreCompanions", start, System.StringComparison.Ordinal) - start);
			LogAssert.IsTrue(body.Contains("attack.Splash") && body.Contains("ReferenceEquals(defender, attack.Target)"),
				"splash victims and characters other than the one struck are not counted");
			string faction = ReadModule("Runtime/FactionHarmRelation.cs");
			LogAssert.IsTrue(faction.Contains("!ReferenceEquals(refusedBy, this)"),
				"only a refusal the faction relation made counts: companions and arena matches refuse whatever the toggle says");
			LogAssert.IsTrue(Read("Shared/Implementation/Entity/ECA/Actions/Character/Ability/AbilityApplyAreaAction.cs").Contains("collisionEvent.IsSplash = true"),
				"area blasts mark their victims as splash");
			LogAssert.IsTrue(Read("Shared/Implementation/Entity/Prediction/Ability/Template/Events/AbilityOnHitEvent.cs").Contains("HarmRule.BeginAttack("),
				"every ability hit runs inside an attack scope");
		}

	}
}
