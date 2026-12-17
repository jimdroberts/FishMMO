using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>Who an NPC cannot see, whatever the distance and line of sight.</summary>
	/// <remarks>
	/// Two different things hide a character. A game master hidden by <c>/gm invis</c> (<see cref="GameMasterInvisibility"/>)
	/// is not there at all for an NPC: never noticed, never answered, dropped at once by one already fighting it, and
	/// <see cref="CharacterFlags.SeesInvisible"/> does not reveal it. An invisible character
	/// (<see cref="CharacterFlags.IsInvisible"/>, a buff) is not noticed, and is given up a moment after an NPC fighting it
	/// loses sight of it; striking an NPC ends the buff, and a struck NPC answers.
	/// </remarks>
	public static class AIConcealment
	{
		/// <summary>Whether a character is hidden by <c>/gm invis</c>: no NPC may target it.</summary>
		public static bool IsHiddenGameMaster(ICharacter character)
		{
			return !GameMasterInvisibility.IsEmpty && character != null && GameMasterInvisibility.IsHidden(character.NetworkObject);
		}

		/// <summary>Whether <paramref name="target"/> is invisible to <paramref name="viewer"/>: the buff, against a viewer that does not see invisible.</summary>
		public static bool IsInvisibleTo(ICharacter viewer, ICharacter target)
		{
			return target != null && target.IsFlagged(CharacterFlags.IsInvisible) &&
				(viewer == null || !viewer.IsFlagged(CharacterFlags.SeesInvisible));
		}

		/// <summary>
		/// Advances how long a fighting NPC's target has been invisible to it, and says whether it gives the target up: after
		/// <see cref="TownWatchRules.InvisibleGiveUpSeconds"/>, as a town guard does. Any sight of it starts the count again.
		/// </summary>
		/// <param name="unseenSeconds">The count so far; updated.</param>
		/// <param name="invisible">Whether the target is invisible to the NPC now.</param>
		/// <param name="deltaTime">Seconds since the last call.</param>
		public static bool GivesUp(ref float unseenSeconds, bool invisible, float deltaTime)
		{
			unseenSeconds = TownWatchRules.AdvanceUnseen(unseenSeconds, !invisible, deltaTime);
			return invisible && TownWatchRules.PursuitGivesUp(unseenSeconds, true);
		}
	}
}
