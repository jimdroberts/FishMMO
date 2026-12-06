using FishNet.Connection;
using FishNet.Observing;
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
	/// with it. That is why it must be the LAST condition — everything cheaper should have rejected
	/// first — and why it is rank-hysteretic: two characters of near-identical score either side of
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
	/// <b>Unclassified objects are admitted untouched.</b> Scene objects and anything whose distance
	/// condition is a plain FishNet one have no budget to be measured against, so this is safe to
	/// install as a default condition on every object.
	/// </para>
	/// <para>
	/// Party members within the ability ceiling and the viewer's current target are pinned by the
	/// registry and can never be evicted, however dense the crowd gets.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(menuName = "FishMMO/Observers/Observer Budget Condition", fileName = "ObserverBudgetCondition")]
	public class ObserverBudgetCondition : ObserverCondition
	{
		/// <summary>
		/// Whether <paramref name="connection"/> may observe this object under its visibility budget.
		/// </summary>
		/// <param name="connection">The connection being tested.</param>
		/// <param name="currentlyAdded">True when the connection already observes this object.</param>
		/// <param name="notProcessed">
		/// True when this condition could not decide, which tells FishNet to keep the previous
		/// result. Used while a viewer has no ranking yet: the alternative — answering "false" —
		/// would hide the world from every client that connects between two scheduler passes.
		/// </param>
		/// <returns>True when the object is inside the budget.</returns>
		/// <summary>This object's companion check; see <see cref="CompanionVisibility"/>.</summary>
		private CompanionVisibility companion;

		/// <summary>This object's streaming entry, as of <see cref="ObserverStreamingRegistry.EntriesVersion"/> (looked up once, not per observer).</summary>
		private ObserverStreamingEntry entry;
		private uint entryVersion;

		/// <summary>
		/// Takes the object's streaming entry with it when it leaves the network: despawned, returned to the pool or
		/// destroyed.
		/// </summary>
		/// <remarks>
		/// Characters unregister from their own stop callback; the budgeted statics this condition adopts (dropped items,
		/// waypoints) have none, and a pass over a scene with no player in it never prunes. Left registered, a pooled item
		/// spawned again in another scene would find its old entry, still filed under the scene it left.
		/// </remarks>
		public override void Deinitialize(bool destroyed)
		{
			if (!ReferenceEquals(NetworkObject, null))
			{
				ObserverStreamingRegistry.Unregister(NetworkObject);
			}
			entry = null;
			entryVersion = 0u;
			base.Deinitialize(destroyed);
		}

		public override bool ConditionMet(NetworkConnection connection, bool currentlyAdded, out bool notProcessed)
		{
			notProcessed = false;

			if (connection == null || NetworkObject == null)
			{
				return true;
			}

			/* /gm invis: a hidden game master is withheld from everyone but its own client and staff, whatever the budget
			 * says. Ahead of the budget, which would otherwise admit it. One empty-set test when nobody is hidden. */
			if (!GameMasterInvisibility.IsEmpty && GameMasterInvisibility.HidesFrom(NetworkObject, connection))
			{
				return false;
			}

			/* A pet's owner always observes it, whatever the budget or the crowd (see CompanionVisibility). */
			if (companion.OwnerSees(NetworkObject, connection))
			{
				return true;
			}

			/* Characters register themselves from OnStartServer. Everything else that carries a
			 * classification — a dropped item, a waypoint — has no such hook, so it is picked up
			 * here on first evaluation; RegisterObject ignores anything unclassified. Either way an
			 * object with no entry is admitted: during the spawn window a character's entry does not
			 * exist yet, and an unclassified object never will. */
			if (entryVersion != ObserverStreamingRegistry.EntriesVersion)
			{
				entry = ObserverStreamingRegistry.Get(NetworkObject) ?? ObserverStreamingRegistry.RegisterObject(NetworkObject);
				// Read after registering, which files the entry and moves the version.
				entryVersion = ObserverStreamingRegistry.EntriesVersion;
			}
			if (entry == null)
			{
				return true;
			}

			bool withinBudget = ObserverStreamingRegistry.IsWithinVisibilityBudget(
				connection, NetworkObject.ObjectId, currentlyAdded, out bool hasRanking);

			if (!hasRanking)
			{
				/* No pass has ranked this viewer yet — it has just connected, or the scheduler has
				 * not reached it. Defer rather than reject, so the first seconds of a session are
				 * not spent with an empty world that pops in all at once. */
				notProcessed = true;
				return currentlyAdded;
			}

			return withinBudget;
		}

		/// <summary>
		/// Timed: the ranking changes as characters move and fight, so this has to be re-evaluated
		/// on the observer sweep rather than only when something structural happens.
		/// </summary>
		public override ObserverConditionType GetConditionType() => ObserverConditionType.Timed;
	}
}
