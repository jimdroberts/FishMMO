using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Healer archetype. Keeps caster spacing from the enemy, but interrupts its damage rotation
	/// to top up the most wounded nearby ally.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is one of the three archetypes that genuinely needs code rather than tuning: it has
	/// to scan for a second, friendly target that the shared combat decision knows nothing about.
	/// Everything after "no ally needs healing" falls through to
	/// <see cref="BaseAttackingState"/>'s shared logic.
	/// </para>
	/// <para>
	/// <b>Heals identify themselves.</b> An ability counts as a heal when
	/// <see cref="AIAbilityClassifier"/> finds a healing action in its ECA graph — no list of
	/// template IDs on the archetype, no naming convention. That matters because the list version
	/// was a second copy of a fact the ability asset already stated, and the two drifted silently:
	/// a designer adding a third heal got a healer that went on casting only the two it had been
	/// told about, with nothing logged and nothing to notice. It also stopped one healer asset
	/// being shared by creatures with different spellbooks, which is most of them.
	/// </para>
	/// <para>
	/// <see cref="HealAbilityTemplateIDs"/> survives as an override for abilities the classifier
	/// reads wrongly. Leave it empty in the normal case.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="HealerAttackLogic"/>, run by <see cref="AttackingStateLogic"/> for this asset's
	/// <see cref="BaseAIState.StateVariant"/> (states as data, see the AI README). Nothing per NPC is kept on this asset.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Healer Attacking State", menuName = "FishMMO/Character/NPC/AI/Healer Attacking State", order = 4)]
	public class HealerAttackingState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.Healer;

		/// <summary>
		/// The physics layers to check when scanning for allies. Should include the layers
		/// that allied characters (other NPCs, pets, players) are on.
		/// </summary>
		[Header("Healer Behavior")]
		[Tooltip("Physics layers to scan for allies.")]
		public LayerMask AllyLayers;

		/// <summary>
		/// Radius within which to scan for injured allies.
		/// </summary>
		[Tooltip("Radius within which to scan for allies.")]
		public float AllyScanRadius = 20f;

		/// <summary>
		/// Health percentage (0-1) below which an ally is considered injured and eligible
		/// for healing. E.g., 0.8 means heal allies below 80% health.
		/// </summary>
		[Range(0f, 1f)]
		[Tooltip("Heal allies whose health is below this fraction of max.")]
		public float HealThreshold = 0.75f;

		/// <summary>
		/// Optional escape hatch: template IDs to treat as heals in addition to whatever
		/// <see cref="AIAbilityClassifier"/> identifies.
		/// </summary>
		/// <remarks>
		/// Normally empty. Heals are recognised from the ability's own ECA actions; this is only
		/// for an ability that heals by some route the classifier cannot see, such as a project
		/// specific action type.
		/// </remarks>
		[Tooltip("Optional. Extra AbilityTemplate IDs to force-treat as heals. Normally empty — heals are detected from the ability's ECA actions.")]
		public List<int> HealAbilityTemplateIDs = new List<int>();

		/// <summary>
		/// Whether the healer counts itself as a heal candidate when it is the most wounded
		/// character in range.
		/// </summary>
		[Tooltip("Allow the healer to heal itself when it is the most wounded character in range.")]
		public bool CanHealSelf = true;

		/// <summary>
		/// Seconds between ally scans.
		/// </summary>
		/// <remarks>
		/// The ally scan is an <c>OverlapSphere</c> plus an interface component lookup per hit, and
		/// it used to run on every single combat tick — so a healer cost roughly twice what any
		/// other archetype cost, purely to re-answer a question whose answer barely changes between
		/// ticks. Health does not move fast enough for a fifth of a second of staleness to matter,
		/// and the result is cached in between.
		/// </remarks>
		[Tooltip("Seconds between ally scans. Higher is cheaper; health changes slowly enough that this can be coarse.")]
		public float AllyScanInterval = 0.5f;

		/// <summary>
		/// Seeds healer-appropriate defaults when the asset is first created or reset.
		/// </summary>
		private void Reset()
		{
			PreferredDistance = 18f;
			MinComfortDistance = 8f;
			AllyScanInterval = 0.5f;
			EmergencyRetreatThreshold = 0.5f;
			AttackCooldown = 2.0f;
		}
	}
}
