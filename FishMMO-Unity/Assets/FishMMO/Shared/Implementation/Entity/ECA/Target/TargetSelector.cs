using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Abstract base class for selecting targets in an ability or event context.
	/// Implementations consume the current <see cref="EventData"/> (its <see cref="EventData.Target"/>
	/// or <see cref="EventData.Initiator"/> serve as the spatial / contextual reference)
	/// and yield one or more <see cref="GameObject"/>s for triggers, conditions or actions to operate on.
	/// <para>
	/// <b>Asset safety:</b> selectors are serialized inline on Trigger ScriptableObjects via
	/// <c>[SerializeReference]</c>. Unity cannot serialize references to scene GameObjects from
	/// asset files, so selectors intentionally hold no direct scene references. To "pick a
	/// specific scene object" from an asset-based Trigger, use
	/// <see cref="NamedSceneObjectTargetSelector"/> or <see cref="TaggedSceneObjectTargetSelector"/>
	/// — they resolve scene objects at runtime by name or tag. For inline (MonoBehaviour-hosted)
	/// triggers in a scene, prefer setting <see cref="EventData.Target"/> at the invocation
	/// site so the trigger receives the picked GameObject through standard event flow.
	/// </para>
	/// </summary>
	[Serializable]
	public abstract class TargetSelector
	{
		/// <summary>
		/// Conditions that must be met for a target to be valid. Evaluated per-candidate
		/// inside <see cref="AreConditionsMet"/>. Honors the ambient
		/// <see cref="EventData.ConditionFilter"/> via <see cref="TriggerExecution.AreConditionsMet"/>.
		/// </summary>
		[Tooltip("Conditions that must be met for a target to be valid.")]
		[SerializeReference, SubclassSelector]
		public List<BaseCondition> Conditions = new List<BaseCondition>();

		/// <summary>
		/// True when this selector can only ever pick the event's own target (the character a hit struck), so an action aimed
		/// by it lands where it would with no selector at all. Read by AbilityObject's friendly-hit rule (BaseAction.HarmsOnly).
		/// </summary>
		public virtual bool SelectsEventTargetOnly => false;

		/// <summary>
		/// Selects targets based on the supplied event context.
		/// </summary>
		/// <param name="eventData">The event data driving the selection. <see cref="EventData.Target"/>
		/// (when set) or <see cref="EventData.Initiator"/> typically serves as the spatial origin.</param>
		/// <returns>The selected GameObjects.</returns>
		public abstract IEnumerable<GameObject> SelectTargets(EventData eventData);

		/// <summary>
		/// Returns a short, designer-facing tooltip line describing this selector's targeting
		/// (e.g. "Nearest enemy within 10m"), or <c>null</c> when the selector has nothing
		/// to contribute. Override on selectors that have player-visible targeting semantics.
		/// </summary>
		public virtual string GetTooltipContribution() => null;

		/// <summary>
		/// Returns the spatial origin for this selector — preferring <see cref="EventData.Target"/>,
		/// falling back to <see cref="EventData.Initiator"/>'s GameObject.
		/// </summary>
		/// <param name="eventData">The current event data.</param>
		/// <returns>A GameObject to use as a spatial reference, or null.</returns>

		/// <summary>
		/// True when this peer is the SERVER.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>No current callers, and that is not an oversight.</b> Every spatial selector now gates
		/// on <see cref="ResolvesTargetsLocally"/> instead, so the caster's own client predicts its
		/// selections. This is kept for a future selector whose consumer is genuinely
		/// server-authoritative and has nothing to predict — one that resolves loot rights, or picks
		/// a persistence target. Reach for it only when you can say why a client must see NOTHING;
		/// if the answer is "the effect is authoritative", that is already handled a level down by
		/// the action's own <see cref="EcaAuthority.IsServer"/> gate, and this one would merely also
		/// delete the caster's feedback.
		/// </para>
		/// <para>
		/// <b>Server only, and not "not a replicate tick".</b> Every physics selector used to open
		/// with <c>if (tickData.IsReplicateTick) yield break;</c>, on the theory that a replicate tick
		/// means a client replay. It does not. <c>AbilityObject</c>'s self-target dispatch and its
		/// OnPreSpawn/OnSpawn dispatches, and <c>AbilityController</c>'s activation triggers, all
		/// attach a <c>TickEventData</c> built from the replicate <c>PredictionTick</c> — on the
		/// server as well. So the guard fired on the server too, and a point-blank area ability
		/// selected nothing and dealt no damage on any peer. <c>AbilityApplyAreaAction</c> was
		/// corrected for exactly this and gates on the peer instead; this is the same rule, applied
		/// at the selector.
		/// </para>
		/// <para>
		/// The tick payload is left on the event untouched. It still carries real information for the
		/// tick-domain consumers downstream (buff stamping, cooldowns) — it just never meant what the
		/// old guard read it as.
		/// </para>
		/// </remarks>
		protected static bool IsAuthoritativePeer(EventData eventData) => EcaAuthority.IsServer(eventData);

		/// <summary>
		/// True when this peer may resolve a spatial selection for ITSELF — the server, or the
		/// client that owns the initiator.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>This is the gate every spatial selector uses, and it is deliberately wider than
		/// <see cref="IsAuthoritativePeer"/>.</b> Selection used to be server-only, which made the
		/// cap trivially agreed — the client computed nothing, so it could not compute something
		/// different. The cost was that an area, cone, line or chain ability produced NO client-side
		/// prediction at all: the selector yielded an empty set on the caster's own machine, so no
		/// action downstream ever ran, and the entire "hit what you see" path (predicted numbers,
		/// immediate resource movement, impact FX at the predicted tick) applied only to projectiles,
		/// whose hits are resolved by <c>AbilityObject</c>'s sweep rather than by a selector.
		/// </para>
		/// <para>
		/// <b>Why widening it is safe: selection is not authority.</b> A selector answers "which
		/// bodies are in this volume", never "what may be done to them". Every action re-asks that
		/// question for itself one level down — <c>ApplyDamageAction</c>, <c>ApplyHealAction</c> and
		/// <c>ApplyBuffAction</c> gate on <see cref="EcaAuthority.MayPredict"/> and predict
		/// feedback, while <c>ApplyThreatAction</c>, <c>ApplyTauntAction</c>, <c>ApplyReviveAction</c>,
		/// <c>ApplyDispelAction</c>, the equip actions and the achievement action gate on
		/// <see cref="EcaAuthority.IsServer"/> and stay server-only. So opening the selector grants a
		/// client exactly the predictions it was already trusted to make for a projectile hit, and
		/// nothing else: no kill, no combat report, no loot rights, no threat.
		/// </para>
		/// <para>
		/// <b>What makes the two peers agree.</b> The same thing that already makes the projectile
		/// sweep agree, and it is not reproducible float arithmetic. The server runs its gather
		/// inside <see cref="GatherRewound"/>, rewound to the caster's view; the client runs the
		/// identical gather against its live world, which IS that view — this is precisely why
		/// <c>LagCompensationTick.TryResolve</c> answers false off-server rather than trying to
		/// rewind a second time. Both therefore query the same world, rank it with the same
		/// distance-then-identity order, and cap the same list. The residual disagreement is
		/// interpolation error at the volume boundary, exactly the bound a swept projectile hit has
		/// always carried.
		/// </para>
		/// <para>
		/// <b>And when they do disagree, it self-corrects.</b> A body the client picked and the
		/// server did not gets its predicted damage undone by the next authoritative resource push,
		/// and its predicted number greys out unconfirmed
		/// (<c>PredictedCombatEvents</c>); a predicted buff the server never applies is dropped by
		/// the confirmation deadline in <c>BuffController</c>. A body the server picked and the
		/// client did not simply arrives as an ordinary combat report. Both are bounded to about a
		/// round trip and neither can accumulate.
		/// </para>
		/// <para>
		/// An OBSERVER still answers false, and that part has not moved. It holds every character
		/// interpolated against its own latency, has no input stream for the caster, and is going to
		/// be told what happened — a third party resolving somebody else's area ability for itself
		/// is the failure this whole gate exists to prevent.
		/// </para>
		/// <para>
		/// <b>The DETACHED-object case is why this is not simply <see cref="EcaAuthority.MayPredict"/>.</b>
		/// When a caster despawns — including merely leaving an observer's streaming range — its
		/// in-flight ability objects are detached and their caster replaced by a
		/// <c>SnapshotCharacter</c> phantom, which has no <c>NetworkObject</c>. Both
		/// <c>MayPredict</c> and <c>IsServer</c> treat "nothing networked to ask" as permission
		/// (the undecidable case that keeps scene-authored triggers and edit-mode tests working), so
		/// a phantom's OnTick trigger would pass the peer gate on EVERY client and let a third party
		/// resolve selections — and, one level down, run the server-only actions too. Deferring to
		/// the ability object closes it: <c>ResolvesHitsLocally</c> reads the caster's NetworkObject
		/// and so answers server-only for a phantom, which is exactly the treatment
		/// <c>AbilityApplyAreaAction</c>, <c>AbilityApplyHitscanAction</c> and
		/// <c>AbilityApplyTargetAction</c> already take. Selections with no ability object in the
		/// event (a buff tick, a region trigger) keep the plain <c>MayPredict</c> answer.
		/// </para>
		/// </remarks>
		protected static bool ResolvesTargetsLocally(EventData eventData) => ResolvesSelectionsLocally(eventData);

		/// <summary>
		/// <see cref="ResolvesTargetsLocally"/>, reachable from outside the selector hierarchy.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The fan-out in <see cref="TriggerExecution"/> has to ask the same question the selectors
		/// ask, for the opposite reason: a selector asks it to decide whether to resolve, and the
		/// fan-out asks it to tell an EMPTY SELECTION apart from a DECLINED one. Those two had the
		/// same shape and very different meanings — "nobody was standing there" must run nothing,
		/// while "this peer is not allowed to look" must still let the authored presentation play,
		/// or a chain, area, cone or line ability is silent on every screen but the caster's. One
		/// implementation, because two copies of this predicate drifting apart is how an observer
		/// starts resolving somebody else's hits.
		/// </para>
		/// <para>
		/// Public rather than internal: the answer is a peer fact, not a selector implementation
		/// detail, and the fan-out lives in a different namespace.
		/// </para>
		/// </remarks>
		/// <param name="eventData">The event driving the selection.</param>
		/// <returns>True when this peer may resolve a spatial selection for itself.</returns>
		public static bool ResolvesSelectionsLocally(EventData eventData)
		{
			/* An ability-driven selection is judged by the OBJECT, not by the event's initiator —
			 * see the detached-object note above. */
			if (AbilityObjects.TryResolveFrom(eventData, out IAbilityObject abilityObject))
			{
				return abilityObject.ResolvesHitsLocally;
			}
			return EcaAuthority.MayPredict(eventData);
		}

		/// <summary>
		/// Delegate for the body of a rewound gather.
		/// </summary>
		protected delegate void GatherTargets(EventData eventData, GameObject context, List<GameObject> results);

		/// <summary>
		/// Collects candidates inside a single rewind scope and returns them once it has closed.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is <see cref="ChainTargetSelector"/>'s pattern, generalised, and it exists for two
		/// reasons the chain learned first.
		/// </para>
		/// <para>
		/// <b>Ranking must read the same world the query did.</b> <see cref="LagCompensatedQuery"/>
		/// closes its rewind before returning, so a selector that queried through it and then measured
		/// distances was selecting from the rewound world and ranking by live positions — the nearest
		/// candidate by one measure and a different one by the other, differing by the peer's speed
		/// times its latency. Conditions are evaluated inside the scope for the same reason: a range
		/// condition that disagrees with the query that produced the candidate is not a filter, it is
		/// a coin toss.
		/// </para>
		/// <para>
		/// <b>Nothing is yielded while the world is displaced.</b> Selectors are iterators and the
		/// consumer between two yields is the damage and ECA pipeline. Materialising the whole result
		/// first means the scope has closed before any of that runs.
		/// </para>
		/// </remarks>
		/// <param name="eventData">The event driving the selection.</param>
		/// <param name="context">The spatial origin object; its scene is the one rewound.</param>
		/// <param name="results">Receives the selected objects, in the gather's order.</param>
		/// <param name="gather">The query and ranking to run under the scope.</param>
		protected static void GatherRewound(EventData eventData, GameObject context, List<GameObject> results, GatherTargets gather)
		{
			if (LagCompensatedQuery.TryResolveRewind(eventData, out ICharacter caster, out RewindTarget target))
			{
				/* A nested view is refused rather than stacked, so a selector invoked from inside
				 * somebody else's (a condition with a selector of its own) runs against that outer past
				 * instead of corrupting it. No collider is moved: the gathers ask through RewoundBodies,
				 * never the physics scene directly, or they would be asking the present. */
				using (RewoundBodies.OpenView(context.scene, target, caster, context))
				{
					gather(eventData, context, results);
				}
			}
			else
			{
				gather(eventData, context, results);
			}
		}

		/// <summary>
		/// Query buffer size for a selector whose authored cap is <paramref name="maxHits"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Deliberately larger than the cap. Sizing the buffer at exactly <c>MaxHits</c> makes the
		/// physics broadphase perform the truncation, in its own order, before the selector ever sees
		/// the candidates — so a cap of 5 in a crowd of 20 picked five arbitrary characters and the
		/// deterministic sort that follows had nothing to work with. Querying wide and capping after
		/// the sort is what makes the cap mean "the first five in a defined order".
		/// </para>
		/// <para>
		/// <b>A starting size, not a limit.</b> It only moves the truncation point from <c>MaxHits</c>
		/// up to <c>MaxHits * 4</c>; every caller must still grow the buffer through
		/// <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> when a query comes back full.
		/// </para>
		/// <para>
		/// The rule itself lives on <see cref="TargetOrdering"/> now, because the ability actions
		/// resolve hits without a selector and need the identical arithmetic — it was duplicated
		/// inline in <c>AbilityApplyAreaAction</c> for exactly as long as it lived somewhere only
		/// selectors could reach. This forwarder stays so the selectors read naturally.
		/// </para>
		/// </remarks>
		protected static int QueryBufferSize(int maxHits) => TargetOrdering.QueryBufferSize(maxHits);

		/* RewoundOverlapSphere and RewoundRaycast were removed rather than left unused.
		 *
		 * They wrapped LagCompensatedQuery, which closes its rewind scope before it returns — correct
		 * for a caller that only wants the hit set, and a trap for a selector, which then ranks and
		 * filters those hits by LIVE positions. Every selector that used them selected out of the
		 * caster's view of the world and then decided between the candidates using the server's,
		 * which at 300 ms is a different answer. The replacement is GatherRewound: one scope, held
		 * open across the query, the ranking and the conditions, closed before anything is yielded.
		 * Leaving the old helpers in place as a shorter-looking option is how the next selector
		 * reintroduces the bug. */

		protected static GameObject GetContext(EventData eventData)
		{
			if (eventData == null) return null;
			if (eventData.Target != null) return eventData.Target;
			return eventData.Initiator?.GameObject;
		}

		/// <summary>
		/// Whether <paramref name="candidate"/> is a character <paramref name="initiator"/> may not harm (<see cref="HarmRule"/>).
		/// Scenery, a candidate with no character and the initiator itself are never spared.
		/// </summary>
		internal static bool IsSparedFrom(GameObject candidate, ICharacter initiator)
		{
			if (candidate == null || initiator == null)
			{
				return false;
			}
			if (!candidate.TryGetComponent(out ICharacter character))
			{
				character = candidate.GetComponentInParent<ICharacter>();
			}
			return character != null && !HarmRule.MayHarm(initiator, character, out _);
		}

		/// <summary>
		/// Evaluates this selector's per-target <see cref="Conditions"/> against the candidate target.
		/// Builds a forked <see cref="EventData"/> scoped to the candidate so conditions see the right
		/// <see cref="EventData.Target"/> / <see cref="EventData.TargetCharacter"/>, then delegates to
		/// <see cref="TriggerExecution.AreConditionsMet"/> so nested conditions' own
		/// <see cref="BaseCondition.TargetSelector"/> and <see cref="BaseCondition.Combine"/> settings
		/// are honored uniformly with top-level Trigger conditions.
		/// </summary>
		/// <param name="target">The candidate target GameObject.</param>
		/// <param name="eventData">The parent event data, or null.</param>
		/// <returns>True when no conditions exist, or all conditions pass.</returns>
		protected bool AreConditionsMet(GameObject target, EventData eventData)
		{
			// Whoever is asked about stands where the caster saw it, however the selector came by it (nothing outside a rewound gather).
			RewoundBodies.PoseInView(target);
			// Before the conditions and before any cap the selector applies: see EventData.SelectingForHarmOnly.
			if (eventData != null && eventData.SelectingForHarmOnly && IsSparedFrom(target, eventData.Initiator))
			{
				return false;
			}
			if (Conditions == null || Conditions.Count == 0)
			{
				return true;
			}

			if (target == null)
			{
				return false;
			}

			EventData scoped = ForkForCandidate(target, eventData);
			try
			{
				return TriggerExecution.AreConditionsMet(Conditions, scoped);
			}
			finally
			{
				// A rented fork (see EventData.RentFork): this runs for every candidate a query returns.
				EventData.ReturnFork(scoped);
			}
		}

		/// <summary>
		/// Builds a per-candidate event data clone scoped to <paramref name="target"/>.
		/// </summary>
		/// <param name="target">The candidate target GameObject.</param>
		/// <param name="eventData">The parent event data.</param>
		/// <returns>A new event data scoped to the candidate.</returns>
		private EventData ForkForCandidate(GameObject target, EventData eventData)
		{
			if (eventData != null)
			{
				return eventData.RentFork(target);
			}

			// No parent event data — synthesize a minimal scope.
			EventData fallback = new EventData(null);
			fallback.SetTarget(target);
			return fallback;
		}

		/// <summary>
		/// Fills <paramref name="into"/> with exactly what <see cref="SelectTargets(EventData)"/> would yield, in the same
		/// order, without the iterator: for a selector that works out its whole selection before yielding any of it.
		/// </summary>
		/// <remarks>
		/// False, leaving <paramref name="into"/> empty, for a selector that decides target by target as it is iterated
		/// (its conditions for a later target are tested after the actions on an earlier one have run); those are walked
		/// through <see cref="SelectTargets(EventData)"/> as before. The triggers take this path first, so a hit's fan-out
		/// does not allocate an iterator and a result list every time.
		/// </remarks>
		/// <returns>True when the selection is in <paramref name="into"/>.</returns>
		public virtual bool TryFillTargets(EventData eventData, List<GameObject> into) => false;

		/// <summary>
		/// Reusable scratch for the selectors' gathers: lists, sets and query buffers rented for one gather and handed
		/// back at its end. Nested selections (a candidate's conditions running a selector of their own) each rent their
		/// own, and each thread has its own spares (<see cref="ThreadSpares{T}"/>).
		/// </summary>
		protected static class Scratch<T>
		{
			/// <summary>An empty list.</summary>
			public static List<T> RentList()
			{
				Stack<List<T>> lists = ThreadSpares<List<T>>.Here;
				return lists.Count > 0 ? lists.Pop() : new List<T>();
			}

			/// <summary>Empties and keeps <paramref name="list"/>.</summary>
			public static void Return(List<T> list)
			{
				if (list != null)
				{
					list.Clear();
					ThreadSpares<List<T>>.Here.Push(list);
				}
			}

			/// <summary>An empty set.</summary>
			public static HashSet<T> RentSet()
			{
				Stack<HashSet<T>> sets = ThreadSpares<HashSet<T>>.Here;
				return sets.Count > 0 ? sets.Pop() : new HashSet<T>();
			}

			/// <summary>Empties and keeps <paramref name="set"/>.</summary>
			public static void Return(HashSet<T> set)
			{
				if (set != null)
				{
					set.Clear();
					ThreadSpares<HashSet<T>>.Here.Push(set);
				}
			}

			/// <summary>
			/// A query buffer of at least <paramref name="minimumLength"/>. A longer one finds the same hits a fresh one of
			/// the minimum would after its growth (<see cref="TargetOrdering.TryGrowQueryBuffer{T}"/>): a query is re-run
			/// until its buffer is not full, so the starting size never decides what is found.
			/// </summary>
			public static T[] RentArray(int minimumLength)
			{
				Stack<T[]> arrays = ThreadSpares<T[]>.Here;
				while (arrays.Count > 0)
				{
					T[] spare = arrays.Pop();
					if (spare.Length >= minimumLength)
					{
						return spare;
					}
				}
				return new T[minimumLength];
			}

			/// <summary>Clears and keeps <paramref name="array"/> (the buffer a gather ended with, grown or not).</summary>
			public static void Return(T[] array)
			{
				if (array != null)
				{
					Array.Clear(array, 0, array.Length);
					ThreadSpares<T[]>.Here.Push(array);
				}
			}
		}
	}
}