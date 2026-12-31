using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

[assembly: FishMMO.Shared.HarmRelation(typeof(FishMMO.Shared.PrivateObjectHarmRelation))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Server-side list of what belongs to one player alone, in a place many players share: that player's connection
	/// observes it, no other ever hears of it. The tutorials use it to give every player their own copy of a scene that is
	/// loaded once: their body, their enemies, the sword on the ground.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Not seeing is not enough</b>, so three rules ask here. The world interest condition
	/// (<see cref="ObserverBudgetInterestCondition"/>) withholds a private object from everybody else.
	/// <see cref="PrivateObjectHarmRelation"/> keeps two players' things from harming or noticing each other, which covers
	/// abilities, area effects and whom an NPC attacks. <see cref="Interactable.CanInteract"/> refuses the use of somebody
	/// else's item, body or person.
	/// </para>
	/// <para>
	/// An object nobody owns is everybody's, private players included: a shopkeeper serves them all.
	/// </para>
	/// <para>
	/// Set before the object is spawned and taken back when it despawns (the caller's job): objects and connections are
	/// pooled, and one used again must not arrive as somebody's. Written between the parallel steps, on the main thread.
	/// </para>
	/// </remarks>
	public static class PrivateObjects
	{
		private static readonly Dictionary<NetworkSystemObject, Connection> owners = new Dictionary<NetworkSystemObject, Connection>();

		/// <summary>True when nothing is private: every rule's fast path.</summary>
		public static bool IsEmpty => owners.Count == 0;

		/// <summary>How many objects are private now.</summary>
		public static int Count => owners.Count;

		/// <summary>Makes <paramref name="nob"/> private to <paramref name="owner"/>; null makes it everybody's again.</summary>
		public static void SetOwner(NetworkSystemObject nob, Connection owner)
		{
			if (nob == null)
			{
				return;
			}
			if (owner == null)
			{
				owners.Remove(nob);
			}
			else
			{
				owners[nob] = owner;
			}
		}

		/// <summary>Whose <paramref name="nob"/> is; null when it is everybody's.</summary>
		public static Connection OwnerOf(NetworkSystemObject nob)
		{
			return owners.Count != 0 && nob != null && owners.TryGetValue(nob, out Connection owner) ? owner : null;
		}

		/// <summary>Whether <paramref name="nob"/> must be withheld from <paramref name="viewer"/>: it is somebody else's.</summary>
		public static bool HidesFrom(NetworkSystemObject nob, Connection viewer)
		{
			Connection owner = OwnerOf(nob);
			return owner != null && viewer != null && !ReferenceEquals(owner, viewer);
		}

		/// <summary>Whether two objects are two different players': neither may touch the other. An object nobody owns is apart from none.</summary>
		public static bool AreApart(NetworkSystemObject a, NetworkSystemObject b)
		{
			Connection first = OwnerOf(a);
			Connection second = first != null ? OwnerOf(b) : null;
			return second != null && !ReferenceEquals(first, second);
		}

		/// <summary>Forgets every private object (server stop).</summary>
		public static void Clear() => owners.Clear();
	}

	/// <summary>Two players' private things never harm each other and are nobody's enemy, whatever anything else says.</summary>
	public sealed class PrivateObjectHarmRelation : IHarmRelation
	{
		/// <summary>Before every other relation.</summary>
		public const int RelationOrder = 10;

		/// <inheritdoc />
		public int Order => RelationOrder;

		/// <inheritdoc />
		public HarmJudgement Judge(ICharacter attacker, ICharacter defender)
		{
			return AreApart(attacker, defender) ? HarmJudgement.Refuse : HarmJudgement.Undecided;
		}

		/// <inheritdoc />
		public bool TryResolveAlliance(ICharacter a, ICharacter b, out FactionAllianceLevel level)
		{
			level = FactionAllianceLevel.Neutral;
			return AreApart(a, b);
		}

		/// <inheritdoc />
		public void OnAllowed(ICharacter attacker, ICharacter defender) { }

		/// <inheritdoc />
		public void OnRefusedAttack(ICharacter attacker, ICharacter defender, long castKey, IHarmRelation refusedBy) { }

		private static bool AreApart(ICharacter a, ICharacter b)
		{
			return !PrivateObjects.IsEmpty && PrivateObjects.AreApart(a?.NetworkObject, b?.NetworkObject);
		}
	}
}
