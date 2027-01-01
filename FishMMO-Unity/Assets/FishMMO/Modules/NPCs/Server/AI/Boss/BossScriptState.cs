using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Server;
using Nucleus.Transports;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Per-NPC runtime state for a <see cref="BossScript"/>. Tracks the current phase index,
	/// timed mechanic timers, and handles phase transitions and mechanic activations.
	/// <para>
	/// This is a plain C# class (not a ScriptableObject) because it holds mutable state
	/// that differs per NPC instance — the same <see cref="BossScript"/> asset may be
	/// shared across multiple boss spawns.
	/// </para>
	/// </summary>
	public class BossScriptState
	{
		/// <summary>
		/// The asset defining phases and mechanics.
		/// </summary>
		public BossScript Script { get; private set; }

		/// <summary>
		/// Current phase index into <see cref="BossScript.Phases"/>.
		/// </summary>
		public int CurrentPhaseIndex { get; private set; }

		/// <summary>
		/// Returns the current <see cref="BossPhase"/>, or null if no phases are configured.
		/// </summary>
		public BossPhase CurrentPhase
		{
			get
			{
				if (Script == null || Script.Phases == null || CurrentPhaseIndex >= Script.Phases.Count)
					return null;
				return Script.Phases[CurrentPhaseIndex];
			}
		}

		/// <summary>
		/// Per-mechanic countdown timers. Index matches <see cref="BossScript.TimedMechanics"/>.
		/// </summary>
		private float[] mechanicTimers;

		/// <summary>
		/// True if this state has been initialized.
		/// </summary>
		public bool Initialized { get; private set; }

		/// <summary>
		/// The adds this boss called in that are still alive, in the order they arrived.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Its own list rather than the boss's pack. The pack is often the boss's spawner's, with
		/// NPCs in it that were never the boss's to call in or send away, so "every member but the
		/// boss" is not "the boss's adds". Only what <see cref="SpawnAdds"/> spawned is entered here.
		/// </para>
		/// <para>
		/// <b>Membership is the living adds, kept from both ends</b>, as a pack's is. An add holds
		/// its boss (<see cref="AIController.Summoner"/>) and leaves this list on death, on despawn
		/// and pool reset, and when it is destroyed with its scene
		/// (<see cref="AIController.LeaveSummoner"/>). A brain is pooled and reissued, so a
		/// reference kept past any of those would, on the next leash, despawn whatever NPC the pool
		/// had since made of it — a spawner's, or another boss's.
		/// </para>
		/// </remarks>
		private readonly List<AIController> liveAdds = new List<AIController>();

		/// <summary>How many of this boss's adds are alive.</summary>
		public int LiveAddCount => liveAdds.Count;

		public BossScriptState(BossScript script)
		{
			Script = script;
			CurrentPhaseIndex = 0;
			Initialized = false;

			if (script != null && script.TimedMechanics != null)
			{
				mechanicTimers = new float[script.TimedMechanics.Count];
				for (int i = 0; i < mechanicTimers.Length; i++)
				{
					mechanicTimers[i] = script.TimedMechanics[i].Interval;
				}
			}
			else
			{
				mechanicTimers = System.Array.Empty<float>();
			}

			Initialized = true;
		}

		/// <summary>How often a boss's standing buffs are looked over, seconds. Under the time an unseen target is given up after
		/// (<see cref="TownWatchRules.InvisibleGiveUpSeconds"/>), so a lapsed See Invisible costs a boss nothing.</summary>
		public const float StandingBuffSeconds = 1f;

		/// <summary>Seconds until the standing buffs are looked over again; 0 at the start of every life.</summary>
		private float standingBuffTimer;

		/// <summary>
		/// Puts on each of the script's <see cref="BossScript.StandingBuffs"/> the boss does not hold: all of them on its first
		/// tick, then whichever has run out.
		/// </summary>
		/// <returns>How many it put on.</returns>
		public int TickStandingBuffs(ICharacter boss, float deltaTime)
		{
			standingBuffTimer -= deltaTime;
			bool enrageBuffs = Enraged && Script != null && Script.EnrageBuffs != null && Script.EnrageBuffs.Count > 0;
			if (standingBuffTimer > 0f || boss == null || Script == null ||
				((Script.StandingBuffs == null || Script.StandingBuffs.Count == 0) && !enrageBuffs))
			{
				return 0;
			}
			standingBuffTimer = StandingBuffSeconds;
			if (boss.IsFlagged(CharacterFlags.IsDead) || !boss.TryGet(out IBuffController buffs) || BuffController.ReadBuffs(buffs) == null)
			{
				return 0;
			}
			int applied = ApplyMissing(boss, buffs, Script.StandingBuffs);
			if (enrageBuffs)
			{
				applied += ApplyMissing(boss, buffs, Script.EnrageBuffs);
			}
			return applied;
		}

		/// <summary>Puts on each buff of <paramref name="list"/> the boss does not hold.</summary>
		private static int ApplyMissing(ICharacter boss, IBuffController buffs, List<BaseBuffTemplate> list)
		{
			int applied = 0;
			if (list == null)
			{
				return applied;
			}
			for (int i = 0; i < list.Count; i++)
			{
				BaseBuffTemplate buff = list[i];
				if (buff != null && !BuffController.ReadBuffs(buffs).ContainsKey(buff.ID))
				{
					buffs.ApplyAuthoritative(buff, boss.GetLocalTick(), boss);
					applied++;
				}
			}
			return applied;
		}

		/// <summary>Seconds the current fight has lasted, counted only while the boss fights; 0 before a pull.</summary>
		public float FightSeconds { get; private set; }

		/// <summary>Whether the boss has enraged this fight (<see cref="BossScript.EnrageSeconds"/>).</summary>
		public bool Enraged { get; private set; }

		/// <summary>Seconds the started fight has been quiet: the boss out of its fighting states.</summary>
		public float CalmSeconds { get; private set; }

		/// <summary>Whether a fight has started since the last reset.</summary>
		public bool FightStarted => FightSeconds > 0f;

		/// <summary>Whether a fight that has lasted <paramref name="fightSeconds"/> has reached the enrage time. 0 never enrages.</summary>
		public static bool ShouldEnrage(float fightSeconds, float enrageSeconds)
		{
			return enrageSeconds > 0f && fightSeconds >= enrageSeconds;
		}

		/// <summary>Whether a started fight, quiet for <paramref name="calmSeconds"/>, is over. 0 never ends one.</summary>
		public static bool ShouldCalmReset(bool fightStarted, float calmSeconds, float calmResetSeconds)
		{
			return fightStarted && calmResetSeconds > 0f && calmSeconds >= calmResetSeconds;
		}

		/// <summary>The time the timed mechanics advance by in one tick: sped up by the enrage rate once enraged.</summary>
		public static float MechanicDelta(float deltaTime, bool enraged, float enrageRate)
		{
			return enraged ? deltaTime * Mathf.Max(1f, enrageRate) : deltaTime;
		}

		/// <summary>
		/// The encounter's clock, once per AI tick. Fighting: the fight's time runs, the boss enrages when it is due, and the
		/// timed mechanics tick (only then: an idle boss with a player near used to slam the air and call its adds in before
		/// anyone pulled it). Not fighting: a started fight's quiet time runs.
		/// </summary>
		/// <param name="controller">The boss's AI controller.</param>
		/// <param name="fighting">Whether the boss is in a fighting state (<see cref="AIController.IsInCombatState"/>).</param>
		/// <param name="deltaTime">Seconds since the last tick.</param>
		/// <returns>True when the fight has been quiet for <see cref="BossScript.CalmResetSeconds"/>: the caller resets the encounter.</returns>
		public bool TickFight(AIController controller, bool fighting, float deltaTime)
		{
			if (Script == null)
			{
				return false;
			}
			if (!fighting)
			{
				if (FightStarted)
				{
					CalmSeconds += deltaTime;
				}
				return ShouldCalmReset(FightStarted, CalmSeconds, Script.CalmResetSeconds);
			}

			if (!FightStarted)
			{
				Announce(controller, Script.PullAnnouncement);
			}
			CalmSeconds = 0f;
			FightSeconds += Mathf.Max(deltaTime, 0.0001f);
			if (!Enraged && ShouldEnrage(FightSeconds, Script.EnrageSeconds))
			{
				Enraged = true;
				// The enrage buffs go on at once rather than at the next look-over.
				standingBuffTimer = 0f;
				Announce(controller, Script.EnrageAnnouncement);
			}
			TickMechanics(controller, MechanicDelta(deltaTime, Enraged, Script.EnrageMechanicRate));
			return false;
		}

		/// <summary>Says the script's defeat line to the boss's observers. Called once, when the boss dies.</summary>
		public void AnnounceDefeat(AIController controller)
		{
			if (Script != null)
			{
				Announce(controller, Script.DefeatAnnouncement);
			}
		}

		/// <summary>An announcement with <c>{boss}</c> replaced by the boss's name, its first letter raised; null for none.</summary>
		public static string FormatAnnouncement(string text, string bossName)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			// A server's NPC keeps the "(Clone)" of the prefab it was made from: only the client takes it off.
			string name = string.IsNullOrWhiteSpace(bossName) ? "The boss" : bossName.Replace("(Clone)", string.Empty).Trim();
			string said = text.Replace("{boss}", name).Trim();
			return said.Length > 0 ? char.ToUpperInvariant(said[0]) + said.Substring(1) : null;
		}

		/// <summary>
		/// Says <paramref name="text"/> to the boss's observers on the System channel. One write for the whole observer set, not
		/// one per observer: the set overload serialises the message once and reuses it for every recipient.
		/// </summary>
		private static void Announce(AIController controller, string text)
		{
			if (controller == null || controller.Character == null)
			{
				return;
			}
			string said = FormatAnnouncement(text, controller.Character.Name);
			ServerManager serverManager = controller.Character.NetworkSystem?.CoreManager?.ServerManager;
			if (said == null || serverManager == null || !controller.Character.IsSpawned)
			{
				return;
			}
			Log.Info("BossScriptState", $"[BOSS] {controller.gameObject.name}: {said}");
			serverManager.SendMessage(Channel.Reliable, new ChatBroadcast()
			{
				Channel = ChatChannel.System,
				Text = said,
			}, controller.Character.Observers);
		}

		/// <summary>
		/// Whether one more add may be called in, with <paramref name="liveAdds"/> of the boss's
		/// adds already alive.
		/// </summary>
		/// <remarks>
		/// A phase's adds always arrive: a phase is entered at most once per pull, so they are
		/// bounded by what was authored. A timed mechanic's arrive only below the cap, since it fires
		/// for as long as the fight lasts. See <see cref="BossScript.MaxLiveAdds"/>.
		/// </remarks>
		/// <param name="phaseAdd">True for a phase's <see cref="BossPhase.SpawnOnEnter"/>, false for a timed mechanic's.</param>
		/// <param name="liveAdds">The boss's adds alive now, including any called in earlier in the same call.</param>
		/// <param name="maxLiveAdds">The boss script's cap; anything below one is treated as one.</param>
		public static bool MayCallInAdd(bool phaseAdd, int liveAdds, int maxLiveAdds)
		{
			return phaseAdd || liveAdds < Mathf.Max(1, maxLiveAdds);
		}

		/// <summary>
		/// Records <paramref name="add"/> as one of this boss's live adds.
		/// </summary>
		/// <remarks>
		/// An add is one boss's at a time; one already held by another is taken from it first.
		/// </remarks>
		internal void AdoptAdd(AIController add)
		{
			if (add == null || ReferenceEquals(add.Summoner, this))
			{
				return;
			}

			add.LeaveSummoner();
			add.Summoner = this;
			liveAdds.Add(add);
		}

		/// <summary>
		/// Drops <paramref name="add"/> from this boss's live adds. Called by the add as it leaves:
		/// see <see cref="AIController.LeaveSummoner"/>.
		/// </summary>
		internal void ForgetAdd(AIController add)
		{
			liveAdds.Remove(add);
		}

		/// <summary>
		/// Sends every live add this boss called in back to the pool, for a leash reset.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A reset boss is back at full health in its first phase, and phase adds only arrive on a
		/// phase transition — so adds left standing met the next pull beside a boss that would call
		/// the same adds in again, and a boss pulled and dropped a few times filled its room with
		/// them. What a leash reset promises is the encounter as it was before the pull.
		/// </para>
		/// <para>
		/// Only this list is touched, never the boss's pack: members a spawner put there are not
		/// the boss's adds and stay. A dead add left the list when it died, so its corpse keeps its
		/// loot and decays as any other. Each add is taken off the list and unlinked before its
		/// despawn, whose pool reset would otherwise come back here mid-walk; and each despawn is
		/// isolated, so one that throws does not leave the rest standing.
		/// </para>
		/// </remarks>
		/// <param name="networkManager">The network manager the boss and its adds are spawned under.</param>
		/// <returns>How many adds were despawned.</returns>
		internal int DismissAdds(CoreManager networkManager)
		{
			int dismissed = 0;
			for (int i = liveAdds.Count - 1; i >= 0; --i)
			{
				AIController add = liveAdds[i];
				liveAdds.RemoveAt(i);

				// Destroyed with its scene: nothing is left to despawn.
				if (add == null)
				{
					continue;
				}
				add.Summoner = null;

				try
				{
					if (PersistentPool.Despawn(networkManager, add.NetworkObject))
					{
						++dismissed;
					}
				}
				catch (System.Exception ex)
				{
					Log.Error("BossScriptState", $"Could not despawn add {add.name} on a leash reset: {ex}");
				}
			}
			return dismissed;
		}

		/// <summary>
		/// Stops counting any add as this boss's, leaving every one of them where it is.
		/// </summary>
		/// <remarks>
		/// For a boss that dies, despawns, is destroyed or is given another script. Its adds fight
		/// on exactly as they did before this list existed; they are simply no longer the boss's to
		/// send away, and no later occupant of the boss's pooled brain inherits them.
		/// </remarks>
		internal void ReleaseAdds()
		{
			for (int i = 0; i < liveAdds.Count; ++i)
			{
				AIController add = liveAdds[i];
				if (!ReferenceEquals(add, null) && ReferenceEquals(add.Summoner, this))
				{
					add.Summoner = null;
				}
			}
			liveAdds.Clear();
		}

		/// <summary>
		/// Resets the boss to phase 0 and resets all mechanic timers.
		/// Called on leash or despawn.
		/// </summary>
		/// <remarks>
		/// The adds are not touched here: a leash dismisses them (<see cref="DismissAdds"/>) and a
		/// despawn releases them (<see cref="ReleaseAdds"/>), and <see cref="AIController"/> says
		/// which.
		/// </remarks>
		public void Reset()
		{
			CurrentPhaseIndex = 0;
			standingBuffTimer = 0f;
			FightSeconds = 0f;
			CalmSeconds = 0f;
			Enraged = false;
			if (Script != null && Script.TimedMechanics != null)
			{
				for (int i = 0; i < mechanicTimers.Length; i++)
				{
					mechanicTimers[i] = Script.TimedMechanics[i].Interval;
				}
			}
		}

		/// <summary>
		/// Evaluates phase transitions based on current HP. Returns true if a phase change occurred.
		/// Call once per AI tick.
		/// </summary>
		/// <param name="controller">The boss NPC's AI controller.</param>
		/// <returns>True if a phase transition happened this tick.</returns>
		public bool EvaluatePhases(AIController controller)
		{
			if (Script == null || Script.Phases == null || Script.Phases.Count == 0)
				return false;

			if (!controller.Character.TryGet(out ICharacterDamageController dmg))
				return false;

			float hpPercent = dmg.ResourceInstance != null && dmg.ResourceInstance.FinalValue > 0
				? dmg.ResourceInstance.CurrentValue / dmg.ResourceInstance.FinalValue
				: 1f;

			// Check if we should advance to a later phase.
			// Phases are ordered highest threshold → lowest, so scan forward.
			int newPhase = CurrentPhaseIndex;
			for (int i = CurrentPhaseIndex + 1; i < Script.Phases.Count; i++)
			{
				if (hpPercent <= Script.Phases[i].HealthThreshold)
				{
					newPhase = i;
				}
				else
				{
					break;
				}
			}

			if (newPhase != CurrentPhaseIndex)
			{
				TransitionToPhase(controller, newPhase);
				return true;
			}

			return false;
		}

		/// <summary>
		/// Ticks all active timed mechanics for the current phase.
		/// Call once per AI tick with the delta time.
		/// </summary>
		/// <param name="controller">The boss NPC's AI controller.</param>
		/// <param name="deltaTime">Time since last tick.</param>
		public void TickMechanics(AIController controller, float deltaTime)
		{
			if (Script == null || Script.TimedMechanics == null) return;

			for (int i = 0; i < Script.TimedMechanics.Count; i++)
			{
				BossTimedMechanic mechanic = Script.TimedMechanics[i];
				if (mechanic == null) continue;

				// Check if this mechanic is active in the current phase.
				if (mechanic.ActivePhases != null && mechanic.ActivePhases.Count > 0 &&
					!mechanic.ActivePhases.Contains(CurrentPhaseIndex))
				{
					continue;
				}

				mechanicTimers[i] -= deltaTime;
				if (mechanicTimers[i] <= 0f)
				{
					mechanicTimers[i] = mechanic.Interval;
					ExecuteMechanic(controller, mechanic);
				}
			}
		}

		/// <summary>
		/// Transitions to a new phase, applying overrides and spawning adds.
		/// </summary>
		private void TransitionToPhase(AIController controller, int phaseIndex)
		{
			int oldPhase = CurrentPhaseIndex;
			CurrentPhaseIndex = phaseIndex;
			BossPhase phase = CurrentPhase;

			if (phase == null) return;

			Log.Debug("BossScriptState", $"Boss {controller.gameObject.name} transitioning from Phase {oldPhase} to Phase {phaseIndex} (HP threshold {phase.HealthThreshold:P0})");

			/* Phase overrides sit in front of the archetype's slots on the controller rather than
			 * overwriting them: the archetype is a shared asset, and the controller drops the
			 * overrides again when the script resets or the instance is pooled. A slot the phase
			 * leaves null keeps whatever an earlier phase installed. */
			controller.SetPhaseOverrides(phase.AttackingStateOverride, phase.BehaviorTreeOverride, phase.AbilityRotationOverride);

			// Spawn adds. A phase's always arrive; see MayCallInAdd.
			SpawnAdds(controller, phase.SpawnOnEnter, phase.SpawnOffsets, phaseAdds: true);

			// Phase announcement (a boss yell).
			Announce(controller, phase.PhaseAnnouncement);
		}

		/// <summary>
		/// Executes a timed mechanic: force-activates an ability and/or spawns prefabs.
		/// </summary>
		private void ExecuteMechanic(AIController controller, BossTimedMechanic mechanic)
		{
			/* Force-activate the ability. != 0, not > 0: template ids are signed hashes, so a
			 * mechanic naming an ability whose id happens to be negative never fired. */
			if (mechanic.AbilityTemplateID != 0)
			{
				if (controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
				{
					Ability ability = AIUtility.FindAbilityByTemplate(abilityController, mechanic.AbilityTemplateID);
					if (ability != null)
					{
						bool held = abilityController.RequiresHeld(ability.ID);
						abilityController.Activate(ability.ID, held);
					}
				}
			}

			// Spawn mechanic prefabs, up to the boss's cap of live adds.
			SpawnAdds(controller, mechanic.SpawnPrefabs, mechanic.SpawnOffsets, phaseAdds: false);
		}

		/// <summary>
		/// Calls in a boss's adds at offsets around it: drawn from the pool, into the boss's own
		/// scene instance, with their brains prepared where they stand, and joined to the boss's pack.
		/// </summary>
		/// <remarks>
		/// <para>
		/// It used to <c>Object.Instantiate</c> each prefab and spawn it with no scene. The adds
		/// landed in whichever scene was active rather than the boss's instance — outside its
		/// physics scene, its NavMesh and its scene's observers, on a scene server that stacks
		/// instances of one dungeon — and every add was a fresh instantiation the pool never
		/// supplied, although its corpse was then pooled like any other. Now they come out of the
		/// pool and go into the boss's scene as a spawner's NPCs do, and an interrupted spawn goes
		/// back into the pool.
		/// </para>
		/// <para>
		/// <b>Adds are the boss's pack.</b> They join the boss's pack as DPS — the pack its spawner
		/// put it in, or a new one the boss founds with itself as a member of no role, so its own
		/// targeting is untouched — and, when they arrive mid-fight, are alerted onto the boss's
		/// target at once rather than standing about until something hits them.
		/// </para>
		/// <para>
		/// <b>Adds are the boss's to send away, and there is a ceiling on them.</b> Each one is
		/// recorded as the boss's own (<see cref="AdoptAdd"/>), so a leash reset despawns exactly
		/// these and nothing else in the pack. A timed mechanic calls one in only while the boss has
		/// fewer than <see cref="BossScript.MaxLiveAdds"/> alive (<see cref="MayCallInAdd"/>); a
		/// phase's adds always arrive.
		/// </para>
		/// </remarks>
		/// <param name="phaseAdds">True for a phase's adds, which the cap does not hold back.</param>
		private void SpawnAdds(AIController controller, List<GameObject> prefabs, List<Vector3> offsets, bool phaseAdds)
		{
			if (prefabs == null || prefabs.Count == 0) return;

			CoreManager networkManager = controller.NetworkManager;
			if (networkManager == null || controller.Character == null) return;

			Scene scene = controller.Character.GameObject.scene;
			if (!scene.IsValid() || !scene.isLoaded) return;

			Vector3 bossPos = controller.Character.Transform.position;
			Quaternion bossRot = controller.Character.Transform.rotation;

			AIBrainHost.TryGet(networkManager, out AIBrainHost host);
			NPCGroup pack = null;

			int maxLiveAdds = Script != null ? Script.MaxLiveAdds : 1;

			for (int i = 0; i < prefabs.Count; i++)
			{
				GameObject prefab = prefabs[i];
				if (prefab == null) continue;

				// Counted per add, so a mechanic naming several tops the boss up to its cap.
				if (!MayCallInAdd(phaseAdds, liveAdds.Count, maxLiveAdds)) break;

				NetworkSystemObject prefabObject = prefab.GetComponent<NetworkSystemObject>();
				if (prefabObject == null)
				{
					Log.Warning("BossScriptState", $"Boss {controller.gameObject.name} cannot call in add '{prefab.name}': it has no NetworkSystemObject.");
					continue;
				}

				Vector3 offset = (offsets != null && i < offsets.Count) ? offsets[i] : Vector3.zero;
				Vector3 spawnPos = bossPos + bossRot * offset;

				AIController add = SpawnAdd(networkManager, host, prefabObject, AddSettings(controller.Character, prefabObject), scene, spawnPos, bossRot);
				if (add == null) continue;

				AdoptAdd(add);

				if (pack == null)
				{
					pack = ResolveAddPack(controller);
				}
				pack.AddMember(add, NPCGroupRole.DPS);
			}

			// Adds called in mid-fight join it at once, against whoever the boss is fighting.
			if (pack != null && controller.IsInCombatState)
			{
				ICharacter enemy = controller.TargetCharacter;
				if (enemy != null)
				{
					pack.AlertGroup(enemy);
				}
			}
		}

		/// <summary>
		/// How an add of <paramref name="prefab"/> is set up: as the prefab made it, but of the boss's race and on the boss's side.
		/// </summary>
		internal static NPCSpawnableSettings AddSettings(ICharacter boss, NetworkSystemObject prefab)
		{
			CachedScriptableObject allegiance = boss != null && boss.TryGet(out IFactionController faction) ? faction.AllegianceTemplate : null;
			return new NPCSpawnableSettings
			{
				NetworkObject = prefab,
				FactionOverride = (boss as NPC)?.RaceTemplate,
				Allegiance = allegiance,
				MinimumScale = 1f,
				MaximumScale = 1f,
			};
		}

		/// <summary>
		/// Spawns one add from the pool into <paramref name="scene"/>, its brain prepared before the
		/// network spawn, or puts it back in the pool if anything interrupts that.
		/// </summary>
		/// <returns>The add's brain, or null when nothing was spawned or it has none.</returns>
		private static AIController SpawnAdd(CoreManager networkManager, AIBrainHost host, NetworkSystemObject prefab, NPCSpawnableSettings settings, Scene scene, Vector3 position, Quaternion rotation)
		{
			NetworkSystemObject instance = PersistentPool.GetPooledInstantiated(prefab, position, rotation, scene);
			if (instance == null)
			{
				Log.Warning("BossScriptState", $"The pool produced no instance of add '{prefab.name}'; is it in the network prefab collection?");
				return null;
			}

			NPC npc = instance.GetComponent<NPC>();
			AIController brain = null;
			bool completed = false;
			try
			{
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance.gameObject, scene);

				/* Set up as a spawner sets up its NPC, before the brain is prepared: the add comes back to the prefab's own
				 * loot, abilities and scale rather than whatever its pooled instance last carried, and fights as the boss's
				 * race and for the boss's side (a treefolk warlord calls treefolk, not the human its prefab was made as). */
				settings?.OnSpawned(instance, null);

				/* Prepared after the scene move and before the spawn, as a spawner's NPC is: the
				 * agent is warped onto the boss's NavMesh at the add's own spot, which becomes its
				 * home. Without a host the spawn hook has nothing to prepare it with either. */
				if (npc != null && host != null)
				{
					brain = host.Prepare(npc, position);
				}

				completed = PersistentPool.Spawn(instance, null, scene);
			}
			finally
			{
				if (!completed)
				{
					RollBackAdd(networkManager, instance);
				}
			}
			return completed ? brain : null;
		}

		/// <summary>
		/// Puts an add whose spawn was interrupted back into the pool, out of the world scenes.
		/// Runs while an exception is on its way out, so it must not throw one of its own.
		/// </summary>
		private static void RollBackAdd(CoreManager networkManager, NetworkSystemObject instance)
		{
			try
			{
				if (instance.FirstSystem == null || !instance.FirstSystem.IsStarted)
				{
					// Never spawned, so no despawn will reset the brain prepared for it.
					AIBrainHost.RetireBrainOf(networkManager, instance);
				}
				// Despawns a spawned instance; one never spawned is destroyed, releasing its held systems.
				PersistentPool.StorePooledInstantiated(instance);
			}
			catch (System.Exception ex)
			{
				Log.Error("BossScriptState", $"Could not roll back an interrupted add spawn of {instance.name}: {ex}");
			}
		}

		/// <summary>
		/// The pack a boss's adds join: the boss's own, or a new one with the boss in it.
		/// </summary>
		/// <remarks>
		/// The boss joins a pack it founds with no role, so its targeting stays its personality's;
		/// its adds focus whoever the pack is alerted onto.
		/// </remarks>
		private static NPCGroup ResolveAddPack(AIController boss)
		{
			if (boss.Group != null && !boss.Group.Released)
			{
				return boss.Group;
			}

			NPCGroup pack = new NPCGroup(PackTactic.None, true, NPCGroup.DEFAULT_ORBIT_RADIUS, NPCGroup.DEFAULT_KITE_ROTATION_SPEED);
			pack.AddMember(boss, NPCGroupRole.None);
			return pack;
		}

	}
}