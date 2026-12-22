using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Core
{
	/// <summary>
	/// Container for event-related data in the ECA trigger system.
	/// <para>
	/// Carries three first-class fields so triggers, conditions and actions never have to
	/// hunt through typed sub-payloads to find the basic identities involved in an event:
	/// </para>
	/// <list type="bullet">
	///   <item><description><see cref="Initiator"/> — the single character that started the trigger (immutable).</description></item>
	///   <item><description><see cref="Target"/> — the GameObject the trigger is acting on (mutable; set by selectors / collision dispatch).</description></item>
	///   <item><description><see cref="TargetCharacter"/> — the <see cref="ICharacter"/> on <see cref="Target"/>, when one exists.</description></item>
	///   <item><description><see cref="RNG"/> — optional deterministic RNG carried alongside hit events.</description></item>
	/// </list>
	/// <para>
	/// Phase-specific data (collision, tick, spawn, damage amount, …) is still stored as
	/// typed sub-payloads accessible via <see cref="TryGet{T}"/>.
	/// </para>
	/// </summary>
	public class EventData
	{
		/// <summary>
		/// The character that initiated the event. Immutable for the lifetime of the
		/// <see cref="EventData"/> — a single trigger has exactly one initiator. To rebind
		/// initiator (e.g. reflected damage, summon procs) construct a new <see cref="EventData"/>.
		/// </summary>
		public ICharacter Initiator { get; private set; }

		/// <summary>
		/// The GameObject the trigger is currently targeting. Mutable so target selectors can
		/// reuse a single <see cref="EventData"/> while iterating selected candidates.
		/// May be null for world-level events.
		/// </summary>
		public GameObject Target { get; set; }

		/// <summary>
		/// The character on <see cref="Target"/>, when the target GameObject implements
		/// <see cref="ICharacter"/>. May be null for non-character targets or world events.
		/// </summary>
		public ICharacter TargetCharacter { get; set; }

		/// <summary>Explicitly supplied generator, or the lazily derived one once it has been asked for.</summary>
		private DeterministicRNG rng;

		/// <summary>
		/// The event that owns this chain's independent streams — <c>this</c> for a root event, the
		/// original for anything <see cref="Fork"/> produced. Never null after construction.
		/// </summary>
		/// <remarks>
		/// A fan-out is one event, so the streams handed out by <see cref="IndependentRNG(int)"/>
		/// must be one set shared by the root and every fork of it. Routing to a root is what makes
		/// that work with LAZY allocation: sharing the dictionary by reference the way
		/// <see cref="Fork"/> shares <see cref="rng"/> would only share it when the parent happened
		/// to have allocated one before the fork was taken, and two forks of a parent that had not
		/// would each get their own — which is exactly the correlation this type exists to avoid.
		/// </remarks>
		private EventData streamRoot;

		/// <summary>
		/// Independent streams held by <see cref="streamRoot"/>, keyed by salt. Null until the first
		/// one is asked for, because most events never ask.
		/// </summary>
		private Dictionary<int, DeterministicRNG> independentStreams;

		/// <summary>
		/// The deterministic RNG for this event. An explicitly threaded generator (the ability
		/// object's, for a hit) is returned as-is; otherwise one is derived on first use from the
		/// event's own identity and cached.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Never null, and never the shared instance.</b> It used to be null for every event type
		/// that was not an ability collision — <c>AbilityEventData</c>, <c>RegionEventData</c>,
		/// <c>BuffEventData</c> — and every consumer coped by falling back to
		/// <see cref="DeterministicRNG.Shared"/>, a process-wide stream seeded from
		/// <c>Environment.TickCount</c>. That is not a fallback, it is a different answer on every
		/// peer and on every run: a random target selector picking out of the same five candidates
		/// picked a different one on the client than on the server, and a different one again the
		/// next time the same cast happened.
		/// </para>
		/// <para>
		/// The derived stream is a function of the initiator's network identity and the event's tick,
		/// both of which every peer agrees on, so the same event yields the same rolls everywhere.
		/// Two events in the same tick from the same initiator share a stream deliberately: they are
		/// the same event as far as reproduction is concerned. Where a caller needs an independent
		/// reproducible stream — a selector that must not consume the rolls a later action expects —
		/// it takes one from <see cref="IndependentRNG(int)"/> with its own salt.
		/// </para>
		/// </remarks>
		public DeterministicRNG RNG
		{
			get
			{
				if (rng == null)
				{
					rng = DeriveRNG(0);
				}
				return rng;
			}
			set => rng = value;
		}

		/// <summary>
		/// True when a generator was explicitly threaded onto this event rather than derived from it.
		/// </summary>
		/// <remarks>
		/// For diagnostics and for the few call sites that genuinely want to know whether an upstream
		/// system owns the stream. Reading it does not derive one.
		/// </remarks>
		public bool HasExplicitRNG => rng != null;

		/// <summary>
		/// The one independent stream this event chain holds for <paramref name="salt"/>, created on
		/// first use and shared by the root event and every <see cref="Fork"/> of it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>This is what a server-only consumer draws from, not <see cref="RNG"/>.</b> The shared
		/// generator is threaded onto an ability object's OnSpawn/OnTick/OnHit/OnDestroy payloads
		/// and is advanced by side effect, so a draw taken behind a peer gate advances it only on
		/// the peers that pass — and an ungated action later in the same chain
		/// (<c>AbilityRicochetHitAction</c>) then reads a different number. See <c>AbilityObject.RNG</c>
		/// for the rule and what it cost. An action can satisfy it by evaluating its providers
		/// above the gate; a server-only SELECTOR cannot, because the gate is the selector, so it
		/// takes a stream of its own instead.
		/// </para>
		/// <para>
		/// <b>Memoised, which is the whole difference from <see cref="DeriveRNG(int)"/>.</b> That
		/// method is a pure factory and hands back a FRESH generator every call, so two consumers
		/// sharing a salt — or one consumer called twice — would draw identical numbers rather than
		/// independent ones, and the sequence would not advance at all. Holding one generator per
		/// (event chain, salt) gives a stream that advances across draws exactly as
		/// <see cref="RNG"/> does, while touching nothing <see cref="RNG"/>'s consumers rely on.
		/// </para>
		/// <para>
		/// <b>Reproducible, not seedable.</b> The sequence is a function of the initiator's network
		/// identity, the event's tick and <paramref name="salt"/> — values every peer agrees on —
		/// so it is identical on every peer and on every run of the same cast. It deliberately does
		/// NOT depend on any generator a caller assigned to <see cref="RNG"/>; that independence is
		/// the point. Use a distinct constant salt per call site.
		/// </para>
		/// </remarks>
		/// <param name="salt">
		/// Distinguishes one consumer's stream from another's within one event. <b>Salt 0 is
		/// reserved</b>: the lazily-derived shared <see cref="RNG"/> is <c>DeriveRNG(0)</c>, so an
		/// independent stream taken with salt 0 would start at the identical sequence and walk in
		/// lockstep with it — exactly the correlation this method exists to avoid. Use a distinct
		/// non-zero constant per call site (existing: "RAND" 0x52414E44, "DSPL" 0x4453504C).
		/// </param>
		/// <returns>The shared-per-chain generator for <paramref name="salt"/>.</returns>
		public DeterministicRNG IndependentRNG(int salt)
		{
			/* Always the root's map, never this instance's. A fan-out is one event: a selector that
			 * draws on the parent and an action that draws on a per-candidate fork must be walking
			 * the same sequence, or the fork's first draw repeats the parent's. */
			EventData root = streamRoot ?? this;
			if (!ReferenceEquals(root, this))
			{
				return root.IndependentRNG(salt);
			}

			independentStreams ??= new Dictionary<int, DeterministicRNG>(1);
			if (!independentStreams.TryGetValue(salt, out DeterministicRNG stream))
			{
				stream = DeriveRNG(AugmentSaltWithTarget(salt));
				independentStreams[salt] = stream;
			}
			return stream;
		}

		/// <summary>
		/// Folds the chain root's TARGET identity into an independent stream's seed salt.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <see cref="DeriveRNG(int)"/> seeds from (initiator, tick, salt) alone, and a hit or a
		/// tick dispatch builds one chain root PER VICTIM — so without this, every sibling root in
		/// one tick walked a byte-identical sequence: a beam hitting three victims stripped
		/// correlated dispel slots, and two per-victim selections rolled the same index. The target
		/// identity is resolved by the same rule the initiator uses (its network system's id first,
		/// persistent character id as the unspawned fallback), so the augmented seed is exactly as
		/// peer-agreed and run-reproducible as the un-augmented one.
		/// </para>
		/// <para>
		/// Residual, accepted: two DIFFERENT triggers firing on the SAME victim in the same tick
		/// still share a per-salt sequence — distinguishing them would need a trigger identity the
		/// event chain does not carry. Use distinct salts per call site, which is already the rule.
		/// </para>
		/// <para>
		/// The memo key stays the caller's raw salt — the augment shapes only the seed — and an
		/// augment that lands on 0 falls back to the raw salt, because salt 0 is reserved for the
		/// shared <see cref="RNG"/> stream.
		/// </para>
		/// </remarks>
		private int AugmentSaltWithTarget(int salt)
		{
			ICharacter target = TargetCharacter;
			if (target == null)
			{
				return salt;
			}

			int targetIdentity = target.NetworkSystem != null
				? unchecked((int)target.NetworkSystem.Id)
				: (int)target.ID;
			if (targetIdentity == 0)
			{
				return salt;
			}

			int augmented = unchecked(salt ^ (targetIdentity * 397));
			return augmented != 0 ? augmented : salt;
		}

		/// <summary>
		/// Builds a reproducible generator for this event, independent of any other stream.
		/// </summary>
		/// <remarks>
		/// A pure factory: every call returns a NEW generator positioned at the start of the
		/// sequence for these inputs. That is what makes it testable, and what makes it the wrong
		/// thing for a consumer that draws more than once — see <see cref="IndependentRNG(int)"/>,
		/// which memoises one per (event chain, salt) so the sequence actually advances.
		/// </remarks>
		/// <param name="salt">
		/// Distinguishes one consumer from another within the same event. Use a constant per call
		/// site; anything derived from local state would defeat the point.
		/// </param>
		/// <returns>A generator whose sequence is identical on every peer for the same event.</returns>
		public DeterministicRNG DeriveRNG(int salt)
		{
			int identity = 0;
			if (Initiator != null)
			{
				/* The system's id first: the server assigns it and replicates it, so every peer holds the
				 * same value for the same character. The persistent character ID is the fallback for
				 * an initiator that is not (or not yet) a spawned network object — a scene trigger,
				 * an unspawned character — and 0 for one that is neither, which still yields a
				 * reproducible stream, just one shared by all such initiators. */
				identity = Initiator.NetworkSystem != null
					? unchecked((int)Initiator.NetworkSystem.Id)
					: (int)Initiator.ID;
			}

			uint tick = 0u;
			if (TryGet(out TickEventData tickData))
			{
				tick = tickData.Tick.Value;
			}

			return new DeterministicRNG(DeriveSeed(identity, tick, salt));
		}

		/// <summary>
		/// The seed mix behind <see cref="DeriveRNG(int)"/>, as a pure function.
		/// </summary>
		/// <remarks>
		/// FNV-1a over the three inputs. Separated out so the properties that matter — same inputs
		/// give the same seed, a different tick gives a different one — are testable without an
		/// event, a character or a network.
		/// </remarks>
		/// <param name="identity">The initiator's network object id, or its character id.</param>
		/// <param name="tick">The event's tick, or 0 when it carries none.</param>
		/// <param name="salt">Per-call-site constant.</param>
		public static int DeriveSeed(int identity, uint tick, int salt)
		{
			unchecked
			{
				uint hash = 2166136261u;
				hash = (hash ^ (uint)identity) * 16777619u;
				hash = (hash ^ tick) * 16777619u;
				hash = (hash ^ (uint)salt) * 16777619u;
				return (int)hash;
			}
		}

		/// <summary>
		/// Optional ambient filter applied to every condition evaluation occurring within
		/// this trigger fire. When non-null, returning <c>false</c> from the filter causes
		/// the condition to be skipped (treated as if not present) at every level —
		/// top-level <see cref="Core.Trigger.Conditions"/>, nested
		/// <see cref="CompositeCondition"/> children, and selector-scoped
		/// <see cref="TargetSelector.AreConditionsMet"/> calls. Carried across
		/// <see cref="Fork(GameObject, ICharacter)"/> so target fan-outs preserve the
		/// filter context.
		/// <para>
		/// Set by <see cref="Core.Trigger.Execute(EventData)"/> from
		/// <see cref="Core.Trigger.ShouldEvaluateCondition(BaseCondition)"/>. Designers
		/// and authors of new triggers/selectors generally do not need to touch this.
		/// </para>
		/// </summary>
		public System.Func<BaseCondition, bool> ConditionFilter { get; set; }

		/// <summary>
		/// True while a selector picks targets for effects that only harm (<see cref="BaseAction.HarmsOnly"/>): it then leaves
		/// out every character the initiator may not harm before any cap is applied, so a friend standing nearest does not
		/// take the place of an enemy it could not hurt anyway.
		/// </summary>
		/// <remarks>
		/// Set and put back by the fan-out around one selection (TriggerExecution.ExecuteActions, Trigger.Execute). Not
		/// carried into a fork: a nested trigger fired for one target makes its own selection and decides for itself.
		/// </remarks>
		public bool SelectingForHarmOnly { get; set; }

		/// <summary>
		/// Puts this instance back into the state its constructor leaves it in, for <paramref name="initiator"/>: no
		/// target, no RNG or derived streams, no condition filter, and no sub-payloads but itself. For an event a hot
		/// path fires again and again (a region's stay, an ability object's hit), so it is not allocated every time.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Safe because nothing in the ECA pipeline keeps event data past the call it was handed to.</b> Triggers,
		/// conditions, selectors and actions read it, fork it (<see cref="Fork"/> copies what it needs, and a fork is
		/// dropped when its target's run ends) and return; none stores it in a field or a collection, defers it to a
		/// coroutine, a task or a callback, or hands it to a spawned object. The listeners on
		/// <c>Trigger.OnExecuted</c> are diagnostics that read it on the spot.
		/// </para>
		/// <para>
		/// <b>Not re-entrant.</b> A reuse site must not reset an instance a call further up the stack is still running
		/// with: each one holds a flag while its instance is out and falls back to a new one when it is already out.
		/// </para>
		/// </remarks>
		/// <param name="initiator">The character that initiates the next use.</param>
		protected void ResetEventData(ICharacter initiator)
		{
			Initiator = initiator;
			Target = null;
			TargetCharacter = null;
			rng = null;
			streamRoot = this;
			forkSpares = null;
			independentStreams?.Clear();
			ConditionFilter = null;
			SelectingForHarmOnly = false;
			own = this;
			if (payloadCount > 0)
			{
				Array.Clear(payloads, 0, payloadCount);
				payloadCount = 0;
			}
		}

		/// <summary>
		/// Returns the type name of this event data instance.
		/// </summary>
		public override string ToString() => GetType().Name;

		/// <summary>
		/// What is held under this event's own concrete type: the event itself, or the event of the same type last merged in.
		/// </summary>
		private EventData own;

		/// <summary>
		/// The other sub-payloads, one per concrete type, in the order they were first added. An array, searched from the
		/// start: an event carries a handful at most and often none, and every one made used to cost a dictionary.
		/// </summary>
		private EventData[] payloads;
		private int payloadCount;

		/// <summary>Holds <paramref name="data"/> under its concrete type, in the place of what was held under it.</summary>
		private void Store(EventData data)
		{
			Type type = data.GetType();
			if (own.GetType() == type)
			{
				own = data;
				return;
			}
			for (int i = 0; i < payloadCount; ++i)
			{
				if (payloads[i].GetType() == type)
				{
					payloads[i] = data;
					return;
				}
			}
			if (payloads == null)
			{
				payloads = new EventData[4];
			}
			else if (payloadCount == payloads.Length)
			{
				Array.Resize(ref payloads, payloadCount * 2);
			}
			payloads[payloadCount++] = data;
		}

		/// <summary>
		/// Constructs a new EventData with no target, optionally seeded with extra payloads.
		/// </summary>
		/// <param name="initiator">The character that initiated the event.</param>
		/// <param name="initialData">Optional initial sub-payloads to add.</param>
		public EventData(ICharacter initiator, params EventData[] initialData)
		{
			Initiator = initiator;
			streamRoot = this;
			own = this;
			AddRange(initialData);
		}

		/// <summary>
		/// Constructs a new EventData targeting an <see cref="ICharacter"/>. The character's
		/// <see cref="ICharacter.GameObject"/> is also assigned to <see cref="Target"/> for
		/// consumers that want a GameObject reference.
		/// </summary>
		/// <param name="initiator">The character that initiated the event.</param>
		/// <param name="targetCharacter">The character being targeted.</param>
		/// <param name="rng">Optional deterministic RNG.</param>
		public EventData(ICharacter initiator, ICharacter targetCharacter, DeterministicRNG rng = null)
			: this(initiator)
		{
			TargetCharacter = targetCharacter;
			Target = targetCharacter?.GameObject;
			RNG = rng;
		}

		/// <summary>
		/// Constructs a new EventData targeting a <see cref="GameObject"/>. When the GameObject
		/// has an <see cref="ICharacter"/> component it is auto-assigned to <see cref="TargetCharacter"/>.
		/// </summary>
		/// <param name="initiator">The character that initiated the event.</param>
		/// <param name="target">The GameObject being targeted.</param>
		/// <param name="rng">Optional deterministic RNG.</param>
		public EventData(ICharacter initiator, GameObject target, DeterministicRNG rng = null)
			: this(initiator)
		{
			SetTarget(target);
			RNG = rng;
		}

		/// <summary>
		/// Sets <see cref="Target"/> and infers <see cref="TargetCharacter"/> from the
		/// GameObject's <see cref="ICharacter"/> component (if any).
		/// </summary>
		/// <param name="target">The GameObject being targeted, or null to clear.</param>
		public void SetTarget(GameObject target)
		{
			Target = target;
			/* GetComponentInParent, not TryGetComponent.
			 *
			 * A selector yields the GameObject a physics query hit, which is a COLLIDER — and
			 * TargetOrdering.Rank already resolves a hit to its owning NetworkSystemObject through the
			 * parents for exactly that reason. Resolving the character only on the hit object itself
			 * meant the two disagreed about what a candidate is: a character whose collider sits on a
			 * child (a hit zone, a ragdoll bone) ranked as the character and then arrived here with a
			 * null TargetCharacter, so every action that resolves through it silently did nothing.
			 * Benign on today's prefabs, where the capsule is on the root, and a trap for the first
			 * one that is not. */
			TargetCharacter = target != null && target.TryGetComponent(out ICharacter character)
				? character
				: target != null ? target.GetComponentInParent<ICharacter>() : null;
		}

		/// <summary>
		/// Sets both <see cref="Target"/> and <see cref="TargetCharacter"/> at once when both
		/// are already resolved by the caller (avoids a redundant <c>GetComponent</c>).
		/// </summary>
		/// <param name="target">The GameObject being targeted.</param>
		/// <param name="targetCharacter">The character on <paramref name="target"/>.</param>
		public void SetTarget(GameObject target, ICharacter targetCharacter)
		{
			Target = target;
			TargetCharacter = targetCharacter;
		}

		/// <summary>
		/// Creates a new <see cref="EventData"/> sharing this instance's <see cref="Initiator"/>
		/// and <see cref="RNG"/>, with all sub-payloads merged in, but with a new <see cref="Target"/>
		/// (and inferred <see cref="TargetCharacter"/>). Used by selectors to scope an event to one
		/// of several selected targets without losing the original phase-specific payloads.
		/// </summary>
		/// <param name="target">The new target GameObject. May be null.</param>
		/// <param name="targetCharacter">Optional pre-resolved character on <paramref name="target"/>.</param>
		/// <returns>A new event data scoped to the supplied target.</returns>
		public EventData Fork(GameObject target, ICharacter targetCharacter = null)
		{
			return ForkInto(new EventData(Initiator), target, targetCharacter);
		}

		/// <summary>
		/// For a fork from <see cref="RentFork"/>, the spares it goes back to: those of the thread that rented it. Null on every
		/// other event. Never kept on an event that outlives the call, which another thread may run next time.
		/// </summary>
		private Stack<EventData> forkSpares;

		/// <summary>
		/// <see cref="Fork"/>, into a reused instance: what it returns is exactly what <see cref="Fork"/> would. A trigger
		/// forks once per selected target and a selector once per candidate it tests, on every hit; hand it back with
		/// <see cref="ReturnFork"/> once the call it was made for has returned (see <see cref="ResetEventData"/> for why
		/// nothing holds one longer). Nested forks each get their own instance, and each thread reuses its own
		/// (<see cref="ThreadSpares{T}"/>).
		/// </summary>
		public EventData RentFork(GameObject target, ICharacter targetCharacter = null)
		{
			// A fork of a fork is made on the thread that rented the outer one, so its spares are already at hand.
			Stack<EventData> spares = forkSpares ?? ThreadSpares<EventData>.Here;
			EventData scoped = spares.Count > 0 ? spares.Pop() : new EventData(Initiator);
			scoped.ResetEventData(Initiator);
			scoped.forkSpares = spares;
			return ForkInto(scoped, target, targetCharacter);
		}

		/// <summary>Takes back a fork from <see cref="RentFork"/>, dropping everything it referred to.</summary>
		public static void ReturnFork(EventData fork)
		{
			if (fork == null || fork.GetType() != typeof(EventData))
			{
				return;
			}
			Stack<EventData> spares = fork.forkSpares ?? ThreadSpares<EventData>.Here;
			fork.ResetEventData(null);
			spares.Push(fork);
		}

		/// <summary>The body of <see cref="Fork"/>, filling <paramref name="scoped"/>: a base event data fresh for this initiator.</summary>
		private EventData ForkInto(EventData scoped, GameObject target, ICharacter targetCharacter)
		{
			if (targetCharacter != null)
			{
				scoped.SetTarget(target, targetCharacter);
			}
			else
			{
				scoped.SetTarget(target);
			}
			/* The raw field, not the property: a fork must not be the thing that decides the parent
			 * needs a generator. When the parent has one the fork shares it (a fan-out is one event);
			 * when it does not, the fork derives its own from the identity they both carry, which is
			 * the same seed the parent would have derived. */
			scoped.rng = rng;
			/* The chain's independent streams follow the fork, so a server-only consumer drawing on
			 * a per-candidate fork continues the sequence the parent started rather than restarting
			 * it. Routed rather than copied because the map is allocated lazily and may not exist
			 * yet — see the remarks on streamRoot. */
			scoped.streamRoot = streamRoot ?? this;
			scoped.ConditionFilter = ConditionFilter;
			scoped.Merge(this);
			return scoped;
		}

		/// <summary>
		/// Adds an event data sub-payload, keyed by its concrete type.
		/// Refuses to overwrite the self-registration that wires <c>this</c> into the dictionary.
		/// To copy sub-payloads from another <see cref="EventData"/>, use <see cref="Merge"/>.
		/// </summary>
		/// <param name="data">The event data sub-payload to add.</param>
		public void Add(EventData data)
		{
			if (data == null || data == this)
			{
				return;
			}
			Store(data);
		}

		/// <summary>
		/// Adds multiple sub-payloads, ignoring nulls.
		/// </summary>
		/// <param name="payloads">Sub-payloads to add.</param>
		public void AddRange(EventData[] payloads)
		{
			if (payloads == null) return;

			for (int i = 0; i < payloads.Length; ++i)
			{
				Add(payloads[i]);
			}
		}

		/// <summary>
		/// Copies every sub-payload from <paramref name="source"/> into this event data.
		/// Use when wrapping or re-targeting an existing event so downstream conditions/actions
		/// continue to see the original phase-specific payloads (e.g. <c>RegionEventData</c>,
		/// <c>QuestEventData</c>) carried on the source.
		/// </summary>
		/// <param name="source">The event data whose sub-payloads should be merged into this one.</param>
		public void Merge(EventData source)
		{
			if (source == null || source == this)
			{
				return;
			}

			// Not the source's own entry while that is the source itself: it is registered last, below.
			if (source.own != source)
			{
				Store(source.own);
			}
			for (int i = 0; i < source.payloadCount; ++i)
			{
				Store(source.payloads[i]);
			}

			// Source itself is the carrier of its own concrete type — register it so
			// downstream code can TryGet<SourceConcreteType> and find it.
			Store(source);
		}

		/// <summary>
		/// Attempts to retrieve a sub-payload of type <typeparamref name="T"/>. Performs an
		/// exact-type lookup first (the fast path); if no payload is registered under that
		/// exact key, falls back to a linear scan returning the first stored payload
		/// assignable to <typeparamref name="T"/>. This lets callers request a base type
		/// (e.g. <c>TryGet&lt;AbilityCollisionEventData&gt;()</c>) and still receive a
		/// designer-authored subclass payload.
		/// </summary>
		/// <typeparam name="T">The type of event data to retrieve.</typeparam>
		/// <param name="data">The retrieved sub-payload, or default if not found.</param>
		/// <returns>True if found; otherwise, false.</returns>
		public bool TryGet<T>(out T data) where T : EventData
		{
			// The payload of exactly this type wins; else the first one assignable to it, so requests for a
			// base type still match subclass payloads held under their concrete type.
			data = own as T;
			if (data != null && data.GetType() == typeof(T))
			{
				return true;
			}
			for (int i = 0; i < payloadCount; ++i)
			{
				if (payloads[i] is T match)
				{
					if (match.GetType() == typeof(T))
					{
						data = match;
						return true;
					}
					data ??= match;
				}
			}
			return data != null;
		}

		/// <summary>
		/// Checks if a sub-payload of type <typeparamref name="T"/> exists. Honors the same
		/// inheritance fallback as <see cref="TryGet{T}"/>.
		/// </summary>
		/// <typeparam name="T">The type of event data to check for.</typeparam>
		/// <returns>True if found; otherwise, false.</returns>
		public bool Contains<T>() where T : EventData
		{
			if (own is T)
			{
				return true;
			}
			for (int i = 0; i < payloadCount; ++i)
			{
				if (payloads[i] is T)
				{
					return true;
				}
			}
			return false;
		}
	}
}