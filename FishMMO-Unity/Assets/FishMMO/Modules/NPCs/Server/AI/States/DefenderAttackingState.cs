using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Defender / tank archetype. Fights in melee, keeps its taunts on cooldown to hold threat,
	/// and physically interposes itself between the enemy and whoever it is protecting.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This needs code rather than tuning for two reasons: taunts have to be prioritised over raw
	/// damage regardless of what the scoring picker thinks, and body-blocking means walking to a
	/// position derived from a <em>third</em> character rather than from the target.
	/// </para>
	/// <para>
	/// As a pet this is the "defender" stance made concrete — the pet plants itself between its
	/// owner and whatever is trying to reach them.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="DefenderAttackLogic"/>, run by <see cref="AttackingStateLogic"/> for this asset's
	/// <see cref="BaseAIState.StateVariant"/> (states as data, see the AI README). Nothing per NPC is kept on this asset.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Defender Attacking State", menuName = "FishMMO/Character/NPC/AI/Defender Attacking State", order = 5)]
	public class DefenderAttackingState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.Defender;

		/// <summary>
		/// Optional escape hatch: template IDs to treat as taunts in addition to whatever
		/// <see cref="AIAbilityClassifier"/> identifies.
		/// </summary>
		/// <remarks>
		/// Normally empty. A taunt is recognised by the threat-manipulating action in its own ECA
		/// graph — <see cref="ApplyTauntAction"/> or <see cref="ApplyThreatAction"/> — so a defender
		/// asset works for any creature whose spellbook contains one, and picks up a taunt added
		/// later without being edited.
		/// </remarks>
		[Header("Defender Behavior")]
		[Tooltip("Optional. Extra AbilityTemplate IDs to force-treat as taunts. Normally empty — taunts are detected from the ability's ECA actions.")]
		public List<int> TauntAbilityTemplateIDs = new List<int>();

		/// <summary>
		/// When true the defender positions itself on the line between the enemy and the
		/// character it is protecting, rather than simply closing on the enemy.
		/// </summary>
		[Tooltip("Stand between the enemy and the protected character.")]
		public bool BodyBlock = true;

		/// <summary>
		/// How far in front of the protected character the defender plants itself, in world units.
		/// </summary>
		[Tooltip("Distance in front of the protected character to hold the line.")]
		public float BlockStandoffDistance = 2.5f;

		/// <summary>
		/// The defender only bothers repositioning when it is further than this from its ideal
		/// blocking spot. Prevents jitter.
		/// </summary>
		[Tooltip("Only reposition when further than this from the ideal blocking spot.")]
		public float BlockRepositionTolerance = 1.5f;

		/// <summary>
		/// Seeds tank-appropriate defaults when the asset is first created or reset.
		/// </summary>
		private void Reset()
		{
			PreferredDistance = 0f;
			MinComfortDistance = 0f;
			AttackCooldown = 1.4f;
			TargetReevaluationRate = 2.0f;
			// A tank that swaps targets on a small threat lead is a tank that loses the pull.
			AggressionSwitchThreshold = 150f;
		}
	}
}
