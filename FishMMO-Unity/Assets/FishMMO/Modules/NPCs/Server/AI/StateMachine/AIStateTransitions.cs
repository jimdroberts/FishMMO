using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The transition rules, as pure functions over plain values, so they can be pinned without a scene.
	/// </summary>
	public static class AIStateTransitions
	{
		/// <summary>
		/// Whether a transition into the state already running is churn to skip. Re-entering runs Exit then Enter (for
		/// idle, a resume immediately followed by a stop) and changes nothing; an attacking state is the exception,
		/// because re-entering with a fresh candidate list is how an NPC re-targets.
		/// </summary>
		/// <param name="sameState">True when the new state is the current one.</param>
		/// <param name="attacking">True when the new state is an attacking state.</param>
		/// <returns>True to skip the transition.</returns>
		public static bool IsChurn(bool sameState, bool attacking)
		{
			return sameState && !attacking;
		}

		/// <summary>
		/// Whether a row must move to another state table: its table's kind is not its state's kind. A row whose state
		/// changed and changed back before the host's flush stays where it is.
		/// </summary>
		/// <param name="tableKind">The kind of the table the row is in.</param>
		/// <param name="stateKind">The row's <see cref="BrainState.Kind"/>.</param>
		/// <returns>True when a move is owed.</returns>
		public static bool NeedsMove(AIStateKind tableKind, AIStateKind stateKind)
		{
			return tableKind != stateKind;
		}

		/// <summary>
		/// The calm movement states, in the order <see cref="AIController.TransitionToRandomMovementState"/> rolls over them:
		/// wander, patrol, return home, idle, each only when the archetype has it.
		/// </summary>
		/// <param name="into">Cleared, then filled.</param>
		/// <param name="wander">The archetype's wander state, or null.</param>
		/// <param name="patrol">Its patrol state, or null.</param>
		/// <param name="returnHome">Its return-home state, or null.</param>
		/// <param name="idle">Its idle state, or null.</param>
		public static void FillMovementPool(List<BaseAIState> into, BaseAIState wander, BaseAIState patrol, BaseAIState returnHome, BaseAIState idle)
		{
			into.Clear();
			if (wander != null) into.Add(wander);
			if (patrol != null) into.Add(patrol);
			if (returnHome != null) into.Add(returnHome);
			if (idle != null) into.Add(idle);
		}
	}

	/// <summary>
	/// Random picks drawn from the NPC's own seeded stream, so what a brain chooses depends on its seed and its own
	/// history, never on how many other NPCs drew from a shared generator first.
	/// </summary>
	/// <remarks>
	/// Random state picks used <c>IList.GetRandom</c>, whose generator is a thread-static <see cref="System.Random"/> seeded
	/// from the operating system: no run could be replayed. Destinations around home drew from
	/// <see cref="DeterministicRNG.Shared"/>, which every NPC on the server shares. An NPC with no stream of its own (a
	/// character that is not an NPC) still falls back on the shared one.
	/// </remarks>
	public static class AIRandom
	{
		/// <summary>An index below <paramref name="count"/>, uniformly; 0 when <paramref name="count"/> is 1 or less.</summary>
		/// <param name="rng">The NPC's stream, or null for the shared one.</param>
		/// <param name="count">How many to pick from.</param>
		/// <returns>The index.</returns>
		public static int Index(DeterministicRNG rng, int count)
		{
			if (count <= 1)
			{
				return 0;
			}
			int index = (rng ?? DeterministicRNG.Shared).Next(count);
			// Guarded so a generator that ever returned its bound cannot index past the list.
			return index < 0 ? 0 : (index >= count ? count - 1 : index);
		}

		/// <summary>An element of <paramref name="list"/> picked with <see cref="Index"/>, or null when it is empty.</summary>
		/// <typeparam name="T">The element type.</typeparam>
		/// <param name="rng">The NPC's stream, or null for the shared one.</param>
		/// <param name="list">The candidates.</param>
		/// <returns>The pick.</returns>
		public static T Pick<T>(DeterministicRNG rng, List<T> list) where T : class
		{
			if (list == null || list.Count == 0)
			{
				return null;
			}
			return list[Index(rng, list.Count)];
		}

		/// <summary>
		/// A point within <paramref name="radius"/> of <paramref name="center"/> on the horizontal plane, by the same draws
		/// as <c>Vector3Extensions.RandomPositionWithinRadius</c> (an angle, then a distance) from the NPC's stream.
		/// </summary>
		/// <param name="rng">The NPC's stream, or null for the shared one.</param>
		/// <param name="center">The centre.</param>
		/// <param name="radius">The radius.</param>
		/// <returns>The point, at the centre's height.</returns>
		public static Vector3 PointWithinRadius(DeterministicRNG rng, Vector3 center, float radius)
		{
			DeterministicRNG stream = rng ?? DeterministicRNG.Shared;
			float angle = stream.Range(0f, 2f * Mathf.PI);
			float distance = stream.Range(0f, radius);
			return new Vector3(center.x + distance * Mathf.Cos(angle), center.y, center.z + distance * Mathf.Sin(angle));
		}
	}
}
