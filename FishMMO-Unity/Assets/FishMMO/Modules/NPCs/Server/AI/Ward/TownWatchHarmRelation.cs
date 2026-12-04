using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

[assembly: FishMMO.Shared.HarmRelation(typeof(FishMMO.Server.Implementation.World.SceneServer.AI.TownWatchHarmRelation))]

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The town watch's say in the harm rule: a ward's guards may fight whoever that ward wants, and the wanted may fight
	/// back against those guards, whatever faction standing or aggression toggles say.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Without it the watch could not enforce anything once the offender turned their aggression toggle off: a neutral
	/// player is out of every NPC's reach by the faction relation, so the guards would chase a target every blow was
	/// refused on. With it, being wanted is what opens the player to the watch, and nothing else — townsfolk stay as
	/// protected as before, and other towns' guards are not involved.
	/// </para>
	/// <para>
	/// Ordered after companions (a guard is nobody's companion) and before factions (400), whose refusal it overrides.
	/// Server only in effect: wards live on the server's brains, which is where every hit is decided.
	/// </para>
	/// </remarks>
	public sealed class TownWatchHarmRelation : IHarmRelation
	{
		/// <summary>Where this relation is asked: after companions (300), before factions (400).</summary>
		public const int RelationOrder = 350;

		/// <inheritdoc />
		public int Order => RelationOrder;

		/// <inheritdoc />
		public HarmJudgement Judge(ICharacter attackerSide, ICharacter defenderSide)
		{
			// Nearly always nobody is wanted anywhere: one integer read, no lookups, on every hit in the game.
			if (TownWatch.LiveWanted <= 0)
			{
				return HarmJudgement.Undecided;
			}
			if (GuardWants(attackerSide, defenderSide.ID) || GuardWants(defenderSide, attackerSide.ID))
			{
				return HarmJudgement.Allow;
			}
			return HarmJudgement.Undecided;
		}

		/// <summary>Whether <paramref name="side"/> is a guard (or patrol) whose ward wants <paramref name="otherId"/>.</summary>
		private static bool GuardWants(ICharacter side, long otherId)
		{
			if (!(side is NPC) || !side.TryGet(out IAIController ai) || !(ai is AIController brain))
			{
				return false;
			}
			return brain.IsWardGuard && brain.Ward.IsWanted(otherId);
		}

		/// <inheritdoc />
		public void OnAllowed(ICharacter attackerSide, ICharacter defenderSide) { }

		/// <inheritdoc />
		public void OnRefusedAttack(ICharacter attackerSide, ICharacter defenderSide, long castKey, IHarmRelation refusedBy) { }
	}
}
