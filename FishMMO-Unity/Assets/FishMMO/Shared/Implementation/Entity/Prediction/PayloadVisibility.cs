using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// Answers "is this payload being written for the character's owner?" for the
	/// controllers that filter what non-owners receive.
	/// </summary>
	/// <remarks>
	/// The owner is the connection that controls the character's main system (<see cref="BaseCharacter.Owner"/>, Nucleus's
	/// <c>NetworkSystem.ControllerConnection</c>), null for an NPC. A null receiver, or a character with no system yet (an
	/// unspawned controller, which only tests construct), answers false, the filtered direction.
	/// </remarks>
	public static class PayloadVisibility
	{
		/// <summary>True when <paramref name="conn"/> controls <paramref name="character"/> (a part asks with its <c>Host</c>).</summary>
		public static bool IsOwner(BaseCharacter character, Connection conn)
		{
			if (character is null || conn is null)
			{
				return false;
			}
			Connection owner = character.Owner;
			return owner is not null && ReferenceEquals(owner, conn);
		}
	}
}
