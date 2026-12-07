using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Selects the nearest <see cref="GameObject"/> to the context within a given radius and layer mask.
	/// Useful for targeting the closest enemy, ally, or object.
	/// </summary>
	[Serializable]
	public class NearestTargetSelector : TargetSelector
	{
		/// <summary>
		/// Radius to search for targets.
		/// </summary>
		[Tooltip("Radius to search for targets.")]
		[Min(0f)]
		public float Radius = 10f;

		/// <summary>
		/// Layer mask to filter targets.
		/// </summary>
		[Tooltip("Layer mask to filter targets.")]
		public LayerMask TargetLayer = ~0;

		/// <summary>
		/// Starting size of the overlap buffer. <b>Not a cap on the result.</b>
		/// </summary>
		/// <remarks>
		/// This selector emits exactly one target — the nearest candidate — so there is nothing for a
		/// cap to truncate. The value only chooses the buffer's starting size through
		/// <see cref="TargetSelector.QueryBufferSize"/>, and
		/// <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> grows past it whenever a query comes
		/// back full, so setting it low costs a reallocation in a crowd and never a lost candidate.
		/// <para>
		/// It was called <c>MaxHits</c> and tooltipped "maximum number of hits to process" — a name
		/// and a description a designer reads as a cap, on a selector that has none. Renamed rather
		/// than re-documented, because the inspector shows the name.
		/// </para>
		/// </remarks>
		[Tooltip("Starting size of the overlap buffer. This selector returns one target; the value only affects allocation.")]
		[Min(1)]
		/* Renamed from MaxHits. The name was the last thing still claiming a cap after the
		 * tooltip and the remarks were corrected — and a name is what a designer reads in the
		 * inspector. FormerlySerializedAs keeps any value already authored against the old
		 * name; without it a rename silently drops the authored value and uses the C# default. */
		[FormerlySerializedAs("MaxHits")]
		public int QueryBufferHint = 16;



		/// <summary>
		/// Returns the nearest <see cref="GameObject"/> to the context within <see cref="Radius"/>.
		/// </summary>
		/// <param name="eventData">The event driving the selection.</param>
		/// <returns>An enumerable containing the nearest <see cref="GameObject"/>, or empty if none found.</returns>
		public override IEnumerable<GameObject> SelectTargets(EventData eventData)
		{
			List<GameObject> results = new List<GameObject>();
			TryFillTargets(eventData, results);
			for (int i = 0; i < results.Count; ++i)
			{
				yield return results[i];
			}
		}

		/// <inheritdoc/>
		/// <remarks>The whole selection is worked out before anything is yielded, so filling a list is the same answer.</remarks>
		public override bool TryFillTargets(EventData eventData, List<GameObject> into)
		{
			if (!ResolvesTargetsLocally(eventData))
			{
				return true;
			}

			GameObject context = GetContext(eventData);
			if (context == null) return true;

			GatherRewound(eventData, context, into, gather ??= Gather);
			return true;
		}

		/// <summary><see cref="Gather"/> as a delegate, made once rather than per selection.</summary>
		[System.NonSerialized]
		private GatherTargets gather;

		/// <summary>
		/// Queries and ranks inside the caller's rewind scope.
		/// </summary>
		/// <remarks>
		/// The ranking is the part that moved. It used to happen after
		/// <see cref="LagCompensatedQuery"/> had already closed its scope, so the candidate set came
		/// from where the caster saw those characters and the distances came from where they are now —
		/// two different worlds, differing by the peer's speed times its latency. At 300&#160;ms that
		/// is metres, which is enough to pick a different character as "nearest" than the one the
		/// caster was looking at.
		/// </remarks>
		private void Gather(EventData eventData, GameObject context, List<GameObject> results)
		{
			Collider[] hits = NewHitBuffer();
			List<GameObject> candidates = Scratch<GameObject>.RentList();
			List<TargetRank> ranks = Scratch<TargetRank>.RentList();
			try
			{
				Vector3 origin = context.transform.position;
				/* The caster's own body, keyed the same way a hit is, so the exclusion below asks "is this
				 * the caster" rather than "is this the caster's root transform" — see
				 * TargetOrdering.ResolveObjectKey. */
				GameObject contextKey = TargetOrdering.ResolveObjectKey(context);
				PhysicsScene physicsScene = context.scene.GetPhysicsScene();
				/* Re-queried until the buffer stops coming back full. A non-allocating query returns
				 * at most buffer.Length results and says nothing about how many it discarded, and the
				 * ones it discarded were chosen by the broadphase — so the nearest-candidate choice below would be
				 * choosing from an arbitrary subset. This selector applies no cap at all; the
				 * starting size is only a hint, and this covers the crowd that outgrows it. */
				int hitCount;
				while (true)
				{
					hitCount = RewoundBodies.OverlapSphere(context.scene, physicsScene, origin, Radius, hits, TargetLayer, QueryTriggerInteraction.UseGlobal);
					if (!TargetOrdering.TryGrowQueryBuffer(ref hits, hitCount))
					{
						break;
					}
				}

				for (int i = 0; i < hitCount; i++)
				{
					Collider hit = hits[i];
					if (hit == null)
					{
						continue;
					}
					/* Compared on the resolved body, not on the collider. This read
					 * `hit.gameObject == context`, which is false for a caster's own child hitbox — so a
					 * caster rigged that way was a candidate for its own nearest-target selection.
					 *
					 * No dedupe pass here: this selector emits exactly one winner, and the nearest
					 * collider of a body is the only winning entry that body could have contributed. */
					if (ReferenceEquals(TargetOrdering.ResolveHitKey(hit, out ICharacter _), contextKey) ||
						!AreConditionsMet(hit.gameObject, eventData))
					{
						continue;
					}
					candidates.Add(hit.gameObject);
					ranks.Add(TargetOrdering.Rank(candidates.Count - 1, hit.gameObject, Vector3.Distance(origin, hit.transform.position)));
				}

				int nearest = TargetOrdering.NearestIndex(ranks);
				if (nearest >= 0)
				{
					results.Add(candidates[ranks[nearest].Index]);
				}
			}
			finally
			{
				// Rented for this gather (see TargetSelector.Scratch): a selection runs on every hit.
				Scratch<Collider>.Return(hits);
				Scratch<GameObject>.Return(candidates);
				Scratch<TargetRank>.Return(ranks);
			}
		}

		/// <summary>
		/// A query buffer wide enough that the broadphase is not the thing deciding which candidates
		/// this selector gets to see.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Rented for one gather (TargetSelector.Scratch), not a field.</b> Selectors are serialized inline on shared assets,
		/// so one instance serves every character that casts the ability — and a candidate's authored
		/// conditions can fire nested triggers that reach this same instance again. A re-entrant gather
		/// re-ran the query into the shared array while the outer loop was still walking it, so the
		/// outer cast resolved against another cast's colliders. The scratch LISTS were made local for
		/// exactly this reason; the buffer was missed.
		/// </para>
		/// <para>
		/// <b>This selector applies no cap</b> — see the remarks on <c>QueryBufferHint</c>, which is only a
		/// sizing hint here. The width still matters: a buffer the query fills is truncated by the
		/// broadphase in its own order, so a candidate that should have won could simply never be
		/// offered. <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> is what covers the crowd that
		/// outgrows the starting size.
		/// </para>
		/// </remarks>
		private Collider[] NewHitBuffer() => Scratch<Collider>.RentArray(QueryBufferSize(QueryBufferHint));
	}
}
