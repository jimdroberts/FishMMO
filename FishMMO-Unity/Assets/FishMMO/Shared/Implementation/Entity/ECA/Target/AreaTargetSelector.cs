using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Selects all <see cref="GameObject"/>s within a certain radius of the context object.
	/// Useful for area-of-effect abilities or detection.
	/// </summary>
	[Serializable]
	public class AreaTargetSelector : TargetSelector
	{
		/// <summary>
		/// Radius of the area effect.
		/// </summary>
		[Tooltip("Radius of the area effect.")]
		[Min(0f)]
		public float Radius = 5f;

		/// <summary>
		/// Maximum number of hits to process in the area.
		/// </summary>
		[Tooltip("Maximum number of distinct bodies to affect, nearest first. 0 or less means no cap.")]
		[Min(0)]
		public int MaxHits = 5;

		/// <summary>
		/// Layer mask to filter targets in the area.
		/// </summary>
		[Tooltip("Layer mask to filter targets in the area.")]
		public LayerMask TargetLayer = ~0; // All layers by default



		/// <summary>
		/// Returns all <see cref="GameObject"/>s within <see cref="Radius"/> of the context object, filtered by <see cref="TargetLayer"/>.
		/// </summary>
		/// <param name="eventData">The event driving the selection.</param>
		/// <returns>An enumerable of <see cref="GameObject"/>s within the area, or empty if context is null.</returns>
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

		/// <summary>Queries, filters, orders and caps — all inside the caller's rewind scope.</summary>
		private void Gather(EventData eventData, GameObject context, List<GameObject> results)
		{
			Collider[] hits = NewHitBuffer();
			/* Rented for this gather (TargetSelector.Scratch), not a shared field. A candidate's conditions can themselves carry selectors and
			 * fire nested triggers, so a shared scratch list is one authored composition away from
			 * being cleared out from under the gather that owns it. */
			List<GameObject> candidates = Scratch<GameObject>.RentList();
			/* One key per candidate, so the cap below counts BODIES rather than colliders — see
			 * TargetOrdering.DedupeByBody. The candidate itself stays the collider's GameObject:
			 * consumers that want the character resolve it through EventData.SetTarget, which walks
			 * the parents, and a selector is free to return scenery that has no character at all. */
			List<GameObject> keys = Scratch<GameObject>.RentList();
			List<TargetRank> ranks = Scratch<TargetRank>.RentList();
			try
			{
				Vector3 center = context.transform.position;
				PhysicsScene physicsScene = context.scene.GetPhysicsScene();
				// Direct query: the caller already holds the rewind scope, so going through
				// LagCompensatedQuery would only re-resolve the tick and be refused as a nested scope.
				/* Re-queried until the buffer stops coming back full. A non-allocating query returns
				 * at most buffer.Length results and says nothing about how many it discarded, and the
				 * ones it discarded were chosen by the broadphase — so the ranking and the MaxHits cap
				 * below would be ordering an arbitrary subset. The starting size is already wider than
				 * the cap; this covers the crowd that outgrows it. */
				int hitCount;
				while (true)
				{
					hitCount = physicsScene.OverlapSphere(center, Radius, hits, TargetLayer, QueryTriggerInteraction.UseGlobal);
					if (!TargetOrdering.TryGrowQueryBuffer(ref hits, hitCount))
					{
						break;
					}
				}

				for (int i = 0; i < hitCount; i++)
				{
					Collider hit = hits[i];
					if (hit == null || !AreConditionsMet(hit.gameObject, eventData))
					{
						continue;
					}
					candidates.Add(hit.gameObject);
					keys.Add(TargetOrdering.ResolveHitKey(hit, out ICharacter _));
					ranks.Add(TargetOrdering.Rank(candidates.Count - 1, hit.gameObject, Vector3.Distance(center, hit.transform.position)));
				}

				/* Nearest first, identity as the tiebreak, so a MaxHits cap keeps the closest candidates
				 * rather than the lowest ObjectIds (the previous SortStable ranked by identity alone and
				 * the distance passed to Rank was never consulted). */
				TargetOrdering.SortByDistance(ranks);
				/* Between the sort and the cap, never before the sort: the entry kept for a body is the
				 * first one met, which on a distance-ordered list is that body's nearest collider. Before
				 * this the cap counted colliders, so a target rigged with two hitboxes consumed two slots
				 * of MaxHits and an ability hit fewer characters than it was authored to. */
				TargetOrdering.DedupeByBody(ranks, keys);
				TargetOrdering.ApplyMaxHits(ranks, MaxHits);

				for (int i = 0; i < ranks.Count; ++i)
				{
					results.Add(candidates[ranks[i].Index]);
				}
			}
			finally
			{
				// Rented for this gather (see TargetSelector.Scratch): a selection runs on every hit.
				Scratch<Collider>.Return(hits);
				Scratch<GameObject>.Return(candidates);
				Scratch<GameObject>.Return(keys);
				Scratch<TargetRank>.Return(ranks);
			}
		}

		/// <summary>
		/// A query buffer wide enough that the cap is applied by this selector rather than by the
		/// broadphase.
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
		/// Deliberately wider than the cap: sizing it at exactly MaxHits makes the broadphase perform
		/// the truncation, in its own order, before the selector sees the candidates. The caller still
		/// grows it through <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> when a query comes back
		/// full.
		/// </para>
		/// </remarks>
		private Collider[] NewHitBuffer() => Scratch<Collider>.RentArray(QueryBufferSize(MaxHits));
	}
}
