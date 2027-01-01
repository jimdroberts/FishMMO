using System.Collections.Generic;
using FishMMO.Auth.Core;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server-side set of characters hidden by <c>/gm invis</c>. A hidden character is not observed by any connection except
	/// its own and staff (game masters and above), so it is despawned on every other client: no model, nameplate, sound or
	/// broadcast reaches them. NPCs do not target it either (the NPC brain's <c>AIConcealment</c>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Enforced by <see cref="ObserverBudgetInterestCondition"/>, the world interest condition
	/// (<see cref="AuthoredObserverBudgetCondition"/> on the scene server's interest manager), so it covers every character
	/// without a per-prefab condition. Staff keep seeing a hidden colleague so two game masters working the same scene do not
	/// lose each other.
	/// </para>
	/// <para>
	/// Keyed by the object, and cleared when the character despawns (the caller's job): characters are pooled, and a pooled
	/// object reused by another player must not arrive hidden. The character itself remembers it
	/// (<see cref="CharacterFlags.IsStaffHidden"/>) and is hidden again before it is spawned in its next scene.
	/// </para>
	/// </remarks>
	public static class GameMasterInvisibility
	{
		private static readonly HashSet<NetworkSystemObject> hidden = new HashSet<NetworkSystemObject>();

		/// <summary>True when no character is hidden: the interest condition's fast path.</summary>
		public static bool IsEmpty => hidden.Count == 0;

		/// <summary>Whether <paramref name="nob"/> is hidden.</summary>
		public static bool IsHidden(NetworkSystemObject nob) => hidden.Count != 0 && nob != null && hidden.Contains(nob);

		/// <summary>Hides or shows a character. Returns true when that changed anything.</summary>
		public static bool SetHidden(NetworkSystemObject nob, bool value)
		{
			if (nob == null)
			{
				return false;
			}
			return value ? hidden.Add(nob) : hidden.Remove(nob);
		}

		/// <summary>Forgets every hidden character (server stop).</summary>
		public static void Clear() => hidden.Clear();

		/// <summary>
		/// Whether <paramref name="nob"/> must be withheld from <paramref name="viewer"/>: it is hidden, and the viewer is
		/// neither its owner (the connection controlling it) nor staff.
		/// </summary>
		public static bool HidesFrom(NetworkSystemObject nob, Connection viewer)
		{
			if (hidden.Count == 0 || nob == null || viewer == null || !hidden.Contains(nob))
			{
				return false;
			}
			NetworkSystem networkSystem = nob.FirstSystem;
			if (networkSystem != null && ReferenceEquals(viewer, networkSystem.ControllerConnection))
			{
				return false;
			}
			return !(NetworkLanes.InParallelStep ? InterestViewers.Prepared(viewer).IsStaff : IsStaff(viewer));
		}

		/// <summary>Whether the connection's character is a game master or above.</summary>
		internal static bool IsStaff(Connection viewer)
		{
			NetworkSystemObject first = viewer.FirstObject();
			return first != null &&
				first.TryGetComponent(out IPlayerCharacter character) &&
				character.AccessLevel >= AccessLevel.GameMaster;
		}
	}
}
