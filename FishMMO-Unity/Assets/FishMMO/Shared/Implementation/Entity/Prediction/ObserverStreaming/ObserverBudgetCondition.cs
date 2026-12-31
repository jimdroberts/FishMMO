using System;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Interest;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Caps how many CHARACTERS one client observes at a time, keeping the most relevant.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Distance alone does not bound a client's cost: a hundred players can stand inside any radius
	/// you pick. This is the bound. <see cref="ObserverStreamingRegistry"/> already ranks every
	/// character a viewer could see by relevance — combat, party, guild, distance — and this
	/// condition simply admits the top <c>ObserverStreamingPolicy.VisibilityBudget</c> of them.
	/// </para>
	/// <para>
	/// <b>It gates existence, not fidelity.</b> A character outside the budget is not merely slowed
	/// down; it is despawned on that client, taking its audio, nameplate, buffs and every broadcast
	/// with it. That is why it must be the LAST condition, and why it is rank-hysteretic: two
	/// characters of near-identical score either side of
	/// the boundary would otherwise spawn and despawn each other every pass, which costs far more
	/// than any rate change and reads as flicker.
	/// </para>
	/// <para>
	/// <b>Every classification gets its own budget.</b> Players, Monsters, Interactables, World
	/// Items, Waypoints and Titans are ranked and capped separately, so a crowd of one kind can
	/// never squeeze out another — which it used to: forty players in a town square evicted the
	/// banker they were queueing for, because one shared budget ranked a stationary service NPC
	/// below every living thing near it. The budget for each kind is authored on its
	/// <see cref="ClassifiedDistanceCondition"/> asset, where 0 means unlimited.
	/// </para>
	/// <para>
	/// <b>Unclassified objects are admitted untouched.</b> Scene objects and anything with no
	/// registry entry have no budget to be measured against, so this is safe to install as a world
	/// condition over every object.
	/// </para>
	/// <para>
	/// Party members within the ability ceiling and the viewer's current target are pinned by the
	/// registry and can never be evicted, however dense the crowd gets.
	/// </para>
	/// <para>
	/// The asset is kept so existing references to it still resolve; it carries nothing now. The rule is
	/// <see cref="ObserverBudgetInterestCondition"/>, listed as an <see cref="AuthoredObserverBudgetCondition"/> on the scene
	/// server's interest manager, whose conditions Nucleus re-evaluates every evaluation
	/// interval.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(menuName = "FishMMO/Observers/Observer Budget Condition", fileName = "ObserverBudgetCondition")]
	public class ObserverBudgetCondition : ScriptableObject
	{
	}

	/// <summary>
	/// The entry the scene server's interest manager lists to run <see cref="ObserverBudgetInterestCondition"/> over every
	/// object: the world's default observer condition.
	/// </summary>
	/// <remarks>
	/// One instance serves the world, so it keeps nothing per object: what it needs per object (the entry, the companion
	/// check) is the object's <see cref="ObserverStreamingEntry"/>'s. Listing it on a prefab instead builds one per system,
	/// which answers the same.
	/// </remarks>
	[Serializable]
	public sealed class AuthoredObserverBudgetCondition : AuthoredInterestCondition
	{
		/// <inheritdoc/>
		public override IInterestCondition CreateCondition() => new ObserverBudgetInterestCondition();
	}

	/// <summary>
	/// Whether a connection may observe an object under its visibility budget: <c>/gm invis</c> first, then a pet's owner,
	/// then the registry's ranking.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only the object's first system answers (the one its <see cref="ObserverStreamingEntry"/> is filed under); every other
	/// member abstains. So does an object with a <see cref="ClassifiedDistanceInterestCondition"/>, whose own rule asks the
	/// budget once the viewer is in range: for almost everything in the world this rule is only <c>/gm invis</c>.
	/// </para>
	/// <para>
	/// A viewer no pass has ranked yet (it has just connected, or the scheduler has not reached it) keeps what it has: an
	/// object it observes stays, one it does not stays away. A pair never
	/// resolved reads as observed, so the first seconds of a session are not spent with an empty world that pops in all at
	/// once.
	/// </para>
	/// </remarks>
	public sealed class ObserverBudgetInterestCondition : IInterestCondition
	{
		/// <inheritdoc/>
		public InterestEffect Effects => InterestEffect.Spawn;

		/// <inheritdoc/>
		public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection)
		{
			if (networkSystem == null || connection == null)
			{
				return InterestResult.None;
			}

			/* /gm invis: a hidden game master is withheld from everyone but its own client and staff, whatever the budget
			 * says. Ahead of the budget, which would otherwise admit it, and asked of every member so the whole object goes.
			 * One empty-set test when nobody is hidden. */
			if (!GameMasterInvisibility.IsEmpty &&
				NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject) &&
				GameMasterInvisibility.HidesFrom(networkObject, connection))
			{
				return InterestResult.Spawn(false);
			}

			/* What is private to one player is withheld from every other, staff too: to them it is not there. */
			if (!PrivateObjects.IsEmpty &&
				NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject privateObject) &&
				PrivateObjects.HidesFrom(privateObject, connection))
			{
				return InterestResult.Spawn(false);
			}

			/* Characters register themselves from OnStartServer, and a classified object is filed by its own distance
			 * condition on first evaluation. Either way an object with no entry is admitted: during the spawn window a
			 * character's entry does not exist yet, and an unclassified object never will. */
			ObserverStreamingEntry entry = EntryOf(networkSystem);
			if (entry == null || entry.HasDistanceCondition)
			{
				return InterestResult.None;
			}

			/* A pet's owner always observes it, whatever the budget or the crowd (see CompanionVisibility). */
			if (entry.Companion.OwnerSees(entry.NetworkObject, connection))
			{
				return InterestResult.Spawn(true);
			}

			bool currentlyAdded = networkSystem.GetInterestMembership(connection) == InterestMembership.Streamed;
			bool withinBudget = ObserverStreamingRegistry.IsWithinVisibilityBudget(
				connection, entry.ObjectId, currentlyAdded, out bool hasRanking);

			return InterestResult.Spawn(hasRanking ? withinBudget : currentlyAdded);
		}

		/// <summary>The entry last looked up: an object is asked about once for every player near it, one after another.</summary>
		private NetworkSystem lastSystem;
		private ObserverStreamingEntry lastEntry;
		private uint lastVersion;

		private ObserverStreamingEntry EntryOf(NetworkSystem networkSystem)
		{
			if (!ReferenceEquals(lastSystem, networkSystem) || lastVersion != ObserverStreamingRegistry.EntriesVersion)
			{
				ObserverStreamingRegistry.TryGetEntry(networkSystem, out lastEntry);
				lastSystem = networkSystem;
				lastVersion = ObserverStreamingRegistry.EntriesVersion;
			}
			return lastEntry;
		}
	}
}
