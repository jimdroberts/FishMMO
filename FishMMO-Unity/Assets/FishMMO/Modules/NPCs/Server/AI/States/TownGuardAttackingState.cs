using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A town guard's fight: a melee defender that rescues. Against a creature chasing somebody else — a player who ran to
	/// the guard, a townsperson — it leads with its taunt (Provoke) so the creature turns on the guard, and stands between
	/// the creature and its victim; against anyone else it simply fights.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The taunt is cast through the ordinary NPC ability path (<see cref="DefenderAttackingState"/> picks it, the ability
	/// controller activates it), so every observer sees the guard bellow its challenge and the creature turn. It needs the
	/// taunt in the guard's kit: the Town Guard archetype grants Provoke (<see cref="AIArchetypeTemplate.KitAbilities"/>).
	/// </para>
	/// <para>
	/// Not leading with the taunt against a player is deliberate: a player has no threat table, so Provoke on one is a
	/// wasted cast (<see cref="ApplyTauntAction"/> does nothing to players by design).
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="DefenderAttackLogic"/>, run by <see cref="AttackingStateLogic"/> for this asset's
	/// <see cref="BaseAIState.StateVariant"/> (states as data, see the AI README). Nothing per NPC is kept on this asset.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Town Guard Attacking State", menuName = "FishMMO/Character/NPC/AI/Town Guard Attacking State", order = 6)]
	public class TownGuardAttackingState : DefenderAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.TownGuard;
	}
}
