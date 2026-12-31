using System;
using FishMMO.Shared;
using FishMMO.Shared.Core;

[assembly: HarmRelation(typeof(FishMMO.Server.Implementation.World.SceneServer.TutorialHarmRelation))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Nobody dies to a tutorial's enemy: the blow that would kill leaves the player on the last point of health, and the
	/// enemy backs off (<see cref="TutorialSystem"/> hears it here). Server side only, as the enemies' blows are.
	/// </summary>
	public sealed class TutorialHarmRelation : IHarmRelation
	{
		/// <summary>After the private things' own rule, before everything else.</summary>
		public const int RelationOrder = 20;

		/// <summary>An enemy's blow was spared: the enemy, then the player.</summary>
		internal static Action<ICharacter, ICharacter> Spared;

		/// <inheritdoc />
		public int Order => RelationOrder;

		/// <inheritdoc />
		public HarmJudgement Judge(ICharacter attacker, ICharacter defender) => HarmJudgement.Undecided;

		/// <inheritdoc />
		public bool Spares(ICharacter attacker, ICharacter defender)
		{
			return !PrivateObjects.IsEmpty && defender is IPlayerCharacter && !(attacker is IPlayerCharacter) &&
				PrivateObjects.OwnerOf(attacker.NetworkObject) != null;
		}

		/// <inheritdoc />
		public void OnSpared(ICharacter attacker, ICharacter defender) => Spared?.Invoke(attacker, defender);

		/// <inheritdoc />
		public void OnAllowed(ICharacter attacker, ICharacter defender) { }

		/// <inheritdoc />
		public void OnRefusedAttack(ICharacter attacker, ICharacter defender, long castKey, IHarmRelation refusedBy) { }
	}
}
