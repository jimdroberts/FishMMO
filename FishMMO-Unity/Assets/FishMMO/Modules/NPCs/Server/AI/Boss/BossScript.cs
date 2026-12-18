using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// ScriptableObject that defines a boss encounter's phases and timed mechanics.
	/// Assign to <see cref="AIController.BossScript"/> to make an NPC a scripted boss.
	/// <para>
	/// The <see cref="AIController"/> evaluates the boss script every tick:
	/// <list type="number">
	///   <item>Checks health against phase thresholds.</item>
	///   <item>On phase change, applies overrides (behavior tree, attacking state, ability rotation) and spawns adds.</item>
	///   <item>While the boss is fighting, ticks all active timed mechanics and force-activates abilities or spawns when timers fire.</item>
	///   <item>Keeps the fight's clock: the boss enrages after <see cref="EnrageSeconds"/>, and a fight that has gone quiet for
	///   <see cref="CalmResetSeconds"/> (everyone who pulled it dead or gone, the boss still at home) resets the encounter.</item>
	/// </list>
	/// </para>
	/// <para>
	/// Announcements (<see cref="PullAnnouncement"/>, <see cref="BossPhase.PhaseAnnouncement"/>, <see cref="EnrageAnnouncement"/>,
	/// <see cref="DefeatAnnouncement"/>) go to the boss's observers on the System channel. <c>{boss}</c> in one is replaced by the
	/// boss's name, so one script serves every race's copy of a boss.
	/// </para>
	/// <para>
	/// <b>Example setup:</b>
	/// <code>
	/// Phases:
	///   [0] HP ≥ 70%  — default behavior
	///   [1] HP &lt; 70%  — spawn 2 adds, switch to Phase2 behavior tree
	///   [2] HP &lt; 40%  — enrage: switch to melee attacking state
	///
	/// Timed Mechanics:
	///   Meteor — every 30s, force-cast AbilityTemplate #5
	///   Summon — every 60s, spawn skeleton prefab (only in phase 1)
	/// </code>
	/// </para>
	/// </summary>
	[CreateAssetMenu(fileName = "New Boss Script", menuName = "FishMMO/Character/NPC/AI/Boss Script")]
	public class BossScript : ScriptableObject
	{
		/// <summary>
		/// Ordered boss phases. Must be sorted from highest health threshold to lowest.
		/// Phase 0 is the opening phase.
		/// </summary>
		[Tooltip("Ordered phases (highest HP threshold first).")]
		public List<BossPhase> Phases = new List<BossPhase>();

		/// <summary>
		/// Timed mechanics that fire at regular intervals during the encounter.
		/// </summary>
		[Tooltip("Timed abilities / spawns that fire at regular intervals.")]
		public List<BossTimedMechanic> TimedMechanics = new List<BossTimedMechanic>();

		/// <summary>
		/// Buffs the boss holds for as long as it lives: put on when it spawns and renewed as they run out.
		/// </summary>
		/// <remarks>
		/// A new script starts with See Invisible (<see cref="FillDefaults"/>): without it a boss loses sight of a player who turns
		/// invisible and gives them up, as any NPC does. Take it off a boss that should be fooled.
		/// </remarks>
		[Tooltip("Buffs the boss holds for as long as it lives, renewed as they run out. See Invisible is there from the start: remove it for a boss an invisible player can slip away from.")]
		public List<BaseBuffTemplate> StandingBuffs = new List<BaseBuffTemplate>();

		/// <summary>
		/// When true, the boss fully heals and resets phases when leashing back home.
		/// </summary>
		[Tooltip("Heal and reset phases when the boss leashes.")]
		public bool ResetOnLeash = true;

		/// <summary>
		/// The most of this boss's adds that may be alive at once before its timed mechanics stop
		/// calling in more.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A timed mechanic fires every <see cref="BossTimedMechanic.Interval"/> for as long as the
		/// fight lasts, so a party that tanks the boss and ignores its adds used to meet one more
		/// every interval without end: a 30-second summon left forty NPCs in the instance after
		/// twenty minutes, each on the AI tick and each a spawn every observer is sent. A mechanic
		/// that fires with the boss at its cap calls in nothing, and tops the adds back up to the
		/// cap as they die.
		/// </para>
		/// <para>
		/// A phase's <see cref="BossPhase.SpawnOnEnter"/> adds always arrive: a phase is entered
		/// at most once per pull, so they are bounded by what was authored, and a phase that
		/// silently came up short of the adds it names would be a different encounter. They count
		/// towards the cap all the same, so the timed mechanics hold off while they live.
		/// </para>
		/// <para>
		/// Twelve because it is the most attackers <c>AICombatSlots</c> seats on one ring around a
		/// target, which makes it about the largest crowd a timed summon can mean: past it, adds
		/// stand on an outer ring waiting for a place. No shipped boss script exists yet (every
		/// catalogue entry's is empty), so no authored encounter changes; one written against the
		/// old behaviour reaches the cap only if its adds are left alive for twelve intervals.
		/// </para>
		/// </remarks>
		[Tooltip("Most of this boss's adds alive at once before timed mechanics stop calling more. Phase adds always arrive, and count towards it.")]
		[Min(1)]
		public int MaxLiveAdds = 12;

		/// <summary>Seconds of fighting before the boss enrages; 0 never.</summary>
		/// <remarks>
		/// Enraged, its timed mechanics run <see cref="EnrageMechanicRate"/> times as often and it holds
		/// <see cref="EnrageBuffs"/> until the fight ends. Counted only while the boss is fighting, from the pull.
		/// </remarks>
		[Header("Fight")]
		[Tooltip("Seconds of fighting before the boss enrages. 0: it never does.")]
		[Min(0f)]
		public float EnrageSeconds;

		/// <summary>How many times as often the timed mechanics fire once the boss is enraged.</summary>
		[Tooltip("Enraged, the timed mechanics fire this many times as often.")]
		[Min(1f)]
		public float EnrageMechanicRate = 2f;

		/// <summary>Buffs the boss holds while enraged, renewed as they run out; they lapse after the fight.</summary>
		[Tooltip("Buffs held while enraged, renewed as they run out. Give them a short duration: they lapse once the fight is over.")]
		public List<BaseBuffTemplate> EnrageBuffs = new List<BaseBuffTemplate>();

		/// <summary>
		/// Seconds a started fight may stay quiet (the boss out of its fighting states) before the encounter resets: healed,
		/// adds dismissed, back to its first phase. 0 never.
		/// </summary>
		/// <remarks>
		/// A leash resets a boss that is dragged away (<see cref="ResetOnLeash"/>). This is the other way a pull ends: the party
		/// dies, or runs and is lost, and the boss stands at home hurt, in a late phase, its adds about it. Without it the next
		/// party met that boss half dead.
		/// </remarks>
		[Tooltip("Seconds a started fight may stay quiet before the boss heals, dismisses its adds and returns to its first phase. 0: never.")]
		[Min(0f)]
		public float CalmResetSeconds;

		/// <summary>Said when the fight starts. <c>{boss}</c> is the boss's name.</summary>
		[Tooltip("Said when a fight starts. {boss} is the boss's name.")]
		public string PullAnnouncement;

		/// <summary>Said when the boss enrages. <c>{boss}</c> is the boss's name.</summary>
		[Tooltip("Said when the boss enrages. {boss} is the boss's name.")]
		public string EnrageAnnouncement;

		/// <summary>Said when the boss dies. <c>{boss}</c> is the boss's name.</summary>
		[Tooltip("Said when the boss dies. {boss} is the boss's name.")]
		public string DefeatAnnouncement;

#if UNITY_EDITOR
		/// <summary>The buff every new boss script starts with.</summary>
		public const string SeeInvisiblePath = "Assets/FishMMO/Modules/Buffs/Templates/See Invisible.asset";

		/// <summary>Unity calls this when the asset is created, and from the inspector's Reset.</summary>
		private void Reset() => FillDefaults();

		/// <summary>Gives the script See Invisible, unless it has it.</summary>
		public void FillDefaults()
		{
			BaseBuffTemplate sight = UnityEditor.AssetDatabase.LoadAssetAtPath<BaseBuffTemplate>(SeeInvisiblePath);
			if (sight == null)
			{
				Log.Warning("BossScript", $"No buff at '{SeeInvisiblePath}': {name} will not see invisible characters.");
				return;
			}
			if (!StandingBuffs.Contains(sight))
			{
				StandingBuffs.Add(sight);
			}
		}
#endif
	}
}