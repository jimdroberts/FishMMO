using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// A companion (a pet) is always visible to its owner: no distance, budget or crowd takes it off the owner's client.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A player's pet is always visible to them: flying away with /gm fly carried the owner out of
	/// the pet's DistanceCondition range, and the budget's own-pet pin is bounded by the engagement ceiling, so the pet was
	/// despawned on the owner's client. The owner commands it and reads it on the pet panel wherever it is.
	/// </para>
	/// <para>
	/// Asked by <see cref="ClassifiedDistanceInterestCondition"/> and <see cref="ObserverBudgetInterestCondition"/> before
	/// their own rule. The distance condition is built per object system, and the budget condition reads the copy on the
	/// object's <see cref="ObserverStreamingEntry"/>, so each caches its object's <see cref="NPC"/> once; the owner and its
	/// connection are read live (a pet changes hands only by being re-summoned, but an NPC object is pooled).
	/// </para>
	/// </remarks>
	public struct CompanionVisibility
	{
		private NPC npc;
		private bool resolved;

		/// <summary>The check for an object whose character is known: <paramref name="npc"/> is null for one that is no NPC.</summary>
		public CompanionVisibility(NPC npc)
		{
			this.npc = npc;
			resolved = true;
		}

		/// <summary>Whether <paramref name="connection"/> owns the character whose companion <paramref name="networkObject"/> is.</summary>
		public bool OwnerSees(NetworkSystemObject networkObject, Connection connection)
		{
			if (networkObject == null || connection == null)
			{
				return false;
			}
			return IsOwner(OwnerOf(networkObject), connection);
		}

		/// <summary>Whether <paramref name="networkObject"/> is the kind of thing that can be a companion, now or later.</summary>
		public bool MayHaveOwner(NetworkSystemObject networkObject)
		{
			if (networkObject == null)
			{
				return false;
			}
			OwnerOf(networkObject);
			return npc != null;
		}

		/// <summary>Whether <paramref name="networkObject"/> is somebody's companion now.</summary>
		public bool HasOwner(NetworkSystemObject networkObject) => networkObject != null && OwnerOf(networkObject) != null;

		/// <summary>The character whose companion <paramref name="networkObject"/> is, or null.</summary>
		private ICharacter OwnerOf(NetworkSystemObject networkObject)
		{
			if (!resolved)
			{
				npc = networkObject.GetComponent<NPC>();
				resolved = true;
			}
			return npc != null ? npc.CompanionOwner : null;
		}

		/// <summary>The rule itself, as a pure function: the companion's owner is this connection's character.</summary>
		public static bool IsOwner(ICharacter companionOwner, Connection connection)
		{
			if (companionOwner == null || connection == null || IsGone(companionOwner))
			{
				return false;
			}
			Connection ownerConnection = companionOwner.Owner;
			return ownerConnection != null && !ownerConnection.IsIdUnset && ReferenceEquals(ownerConnection, connection);
		}

		/// <summary>Whether the character's object was destroyed.</summary>
		private static bool IsGone(ICharacter character) => character is UnityEngine.Object component ? component == null : character.GameObject == null;
	}
}
