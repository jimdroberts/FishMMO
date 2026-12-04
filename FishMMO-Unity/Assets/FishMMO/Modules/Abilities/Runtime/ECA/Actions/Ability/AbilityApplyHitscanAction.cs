using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Action that resolves an instantaneous ray from the ability object and runs the ability's
	/// OnHit events for everything it passes through — the hitscan half of the ability system.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>This is what makes Bullet and Beam abilities possible, and they are the same action wired
	/// to different events.</b> Nothing else about the two differs: both resolve a ray from the
	/// ability object's pose, in ray order, capped at <see cref="MaxHitsValue"/>.
	/// </para>
	/// <list type="table">
	/// <item><term>Bullet</term><description>
	/// An instant ability with this action on its <b>OnSpawn</b> event. The object exists for one
	/// tick, fires once, and its lifetime expires. Nothing travels, so there is no projectile to
	/// dodge and no lead to aim — the shot lands on the tick it was fired.
	/// </description></item>
	/// <item><term>Beam</term><description>
	/// A <b>channelled</b> ability (one carrying <c>AbilityController.ChanneledTemplate</c>) with
	/// this action on its <b>OnSpawn</b> event. <c>SpawnChanneledAbility</c> already spawns one
	/// object per tick for the life of the channel, each at the caster's CURRENT aim, so the beam
	/// tracks where the player is looking and re-resolves its hits every tick. Damage per tick is
	/// the ability's damage; hold duration is the channel's.
	/// </description></item>
	/// </list>
	/// <para>
	/// <b>Why a per-tick respawn rather than one long-lived object with this on OnTick.</b> An
	/// ability object's pose is fixed at spawn and advanced by a closed form
	/// (<see cref="AbilityMoveTransformAction"/>), so a single object re-raycasting each tick would
	/// keep firing along the heading it was born with — a beam welded to the direction you were
	/// facing when you pressed the button. The channel path re-resolves the aim per tick because it
	/// genuinely re-spawns, which is also why every peer can reproduce it: each spawn is broadcast
	/// with its own pose. Putting this on OnTick is still legal and is the right choice for a fixed
	/// emplacement — a turret, a trap, a laser fence — where not tracking is the point.
	/// </para>
	/// <para>
	/// <b>Server only</b>, like every other hit-resolving action. A physics query is not
	/// reproducible across peers, so it must run exactly once, where hits are authoritative; clients
	/// learn the outcome through the usual paths (damage via the resource broadcast, the visual via
	/// <c>AbilityActivatedBroadcast</c> reproducing the spawn). The owner still sees its own damage
	/// immediately, because <c>ApplyDamageAction</c> predicts on the caster's client and
	/// <c>PredictedCombatEvents</c> greys out anything the server does not confirm.
	/// </para>
	/// <para>
	/// <b>Blocked by a raised shield.</b> A victim whose <c>ShieldVolume</c> covers the point the ray
	/// met them stops the shot there and takes nothing, and so does everyone behind them — the same
	/// gate a travelling projectile passes through, so the two shapes of attack meet one shield
	/// rather than two implementations of one.
	/// </para>
	/// <para>
	/// <b>Lag compensated, and it is the shape that needs it most.</b> A ray is infinitely thin, so
	/// unlike a blast radius it has no tolerance to absorb the gap between where the shooter saw a
	/// target and where the server holds it — at 300&#160;ms that gap is metres and the shot is
	/// simply a miss. <see cref="LagCompensatedQuery.RaycastNearest"/> rewinds every character in
	/// the scene to the tick the caster's client was rendering, runs the ray there, and orders and
	/// caps the result inside the same scope.
	/// </para>
	/// </remarks>
	[Serializable]
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class AbilityApplyHitscanAction : BaseAction
	{
		/// <summary>
		/// The value provider that determines how far the ray reaches, in metres.
		/// </summary>
		/// <remarks>
		/// Authored rather than taken from <c>Ability.Range</c>, which is <c>Speed * LifeTime</c> and
		/// therefore zero for anything that does not travel — every hitscan ability by definition.
		/// </remarks>
		[Tooltip("The value provider that determines how far the ray reaches, in metres.")]
		[SerializeReference, SubclassSelector]
		public IFloatValueProvider RangeValue;

		/// <summary>
		/// The value provider that determines how many distinct characters the ray may hit.
		/// </summary>
		/// <remarks>
		/// The pierce count. One is a shot that stops at the first target; zero or less is a beam
		/// that passes through everything on its line, matching
		/// <see cref="TargetOrdering.CappedCount"/> and every selector.
		/// </remarks>
		[Tooltip("How many distinct characters the ray may hit. 1 stops at the first; 0 or less pierces everything.")]
		[SerializeReference, SubclassSelector]
		public IIntValueProvider MaxHitsValue;

		/// <summary>
		/// Layers the ray tests against.
		/// </summary>
		[Tooltip("Layers the ray tests against.")]
		public LayerMask TargetLayerMask = ~0;

		/// <summary>
		/// Whether scenery stops the shot.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The one authored decision this action has that the area version does not, and it is a
		/// real gameplay choice rather than an implementation detail. <b>True</b> — the default —
		/// means the ray is blocked by the first thing it meets that is not a character, so a target
		/// behind a wall is safe and cover works. <b>False</b> means only characters are considered
		/// at all and the ray passes through the world, which is what a debug weapon or a
		/// deliberately wall-piercing ability wants.
		/// </para>
		/// <para>
		/// It is expressed as "does scenery count" rather than left to the layer mask because the
		/// mask defaults to every layer: an author who never touches it would otherwise get a shot
		/// that spends its entire pierce count on terrain and hits nobody.
		/// </para>
		/// </remarks>
		[Tooltip("When true the ray is blocked by scenery, so cover works. When false it passes through the world and only characters count.")]
		public bool BlockedByScenery = true;

		/// <summary>
		/// Reused result list, lent out for the duration of one <see cref="Execute"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Not static, because two different hitscan actions can be mid-fan-out at once. But an
		/// instance field is not enough on its own either: an OnHit trigger fired from the loop below
		/// is free to reach the SAME serialized action instance again — an ability whose hit event
		/// re-enters itself — and the re-entrant call would clear the list the outer loop is still
		/// walking. <see cref="inUse"/> is what closes that: the outer call owns the field, and any
		/// nested one allocates its own.
		/// </para>
		/// <para>
		/// The nested case is rare enough to be worth an allocation and common enough to be worth
		/// surviving; the ordinary path still allocates once for the life of the asset.
		/// </para>
		/// </remarks>
		[NonSerialized]
		private List<LagCompensatedQuery.CompensatedHit> hits;

		/// <summary>True while <see cref="hits"/> is lent to an <see cref="Execute"/> still running.</summary>
		[NonSerialized]
		private bool inUse;

		/// <summary>
		/// Resolves the ray and runs the ability's OnHit events for each character it found.
		/// </summary>
		/// <param name="initiator">The character that cast the ability.</param>
		/// <param name="eventData">Event data carrying the ability object.</param>
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (RangeValue == null || MaxHitsValue == null)
			{
				Log.Warning("AbilityApplyHitscanAction", "RangeValue or MaxHitsValue provider is null.");
				return;
			}

			if (!AbilityObject.TryResolveFrom(eventData, out AbilityObject abilityObject))
			{
				Log.Warning("AbilityApplyHitscanAction",
					"Expected an event carrying an AbilityObject — wire this to OnSpawn, OnTick or OnHit.");
				return;
			}

			/* Server only. See the remarks on this type: a physics query is not reproducible across
			 * peers, so it runs where hits are authoritative and nowhere else. Gating on the peer
			 * rather than on the attached tick being a replicate tick, because the server's own spawn
			 * dispatches carry replicate ticks too — the trap AbilityApplyAreaAction was corrected
			 * for, and the reason an area effect wired to OnSpawn used to run on no peer at all. */
			/* Drawn BEFORE the peer gate, never after — see AbilityObject.RNG. A provider may consume
			 * this object's generator, which every action in the event chain shares, so evaluating
			 * behind the gate advances it on the server alone. Both values are taken here even
			 * though the range check that reads one is further down: what has to match across peers
			 * is the number of DRAWS, so neither may sit behind a branch the other does not. */
			float range = RangeValue.GetValue(initiator, eventData);
			int maxHits = MaxHitsValue.GetValue(initiator, eventData);

			/* The server, or the client that owns the caster — see the matching note in
			 * AbilityApplyAreaAction and TargetSelector.ResolvesTargetsLocally. A hitscan shot is
			 * the case that suffers most from waiting for the echo: it has no projectile to watch
			 * in flight, so before this the caster saw literally nothing happen until the report
			 * arrived. */
			if (!abilityObject.ResolvesHitsLocally)
			{
				return;
			}

			Transform shooter = abilityObject.Transform;
			if (shooter == null)
			{
				return;
			}

			if (range <= 0f)
			{
				return;
			}

			AbilityOnHitEvent[] onHitEvents = abilityObject.OrderedOnHitEvents;
			if (onHitEvents == null)
			{
				Log.Warning("AbilityApplyHitscanAction", "No OnHitEvents available.");
				return;
			}

			/* Borrow the shared list, or allocate a private one when a nested execution already holds
			 * it. See the remarks on `hits`. */
			bool ownsSharedList = !inUse;
			List<LagCompensatedQuery.CompensatedHit> hitBuffer;
			if (ownsSharedList)
			{
				inUse = true;
				hitBuffer = hits ??= new List<LagCompensatedQuery.CompensatedHit>(8);
			}
			else
			{
				hitBuffer = new List<LagCompensatedQuery.CompensatedHit>(8);
			}

			/* try/finally around everything that touches the borrowed list: an OnHit trigger below
			 * runs arbitrary authored actions and may throw, which would otherwise leave `inUse`
			 * latched true for the life of the asset and make every later shot allocate. */
			try
			{
				/* The object's own pose IS the aim. AbilityObject.ResolveSpawnPose builds it from the
				 * replicated aim origin and direction, and carries it verbatim to observers, so every
				 * peer agrees on the ray without any of them re-deriving it from an interpolated
				 * caster. The object needs no lag compensation of its own for the same reason. */
				/* The shooter is excluded INSIDE the query, before the cap is charged.
				 *
				 * The object's own collider sits on the ray's origin, so with BlockedByScenery on it
				 * is a legitimate non-character hit — and skipping it out here, after the query had
				 * already spent one of maxHits on it, meant a MaxHits of 1 produced a shot that hit
				 * nothing at all. Same reasoning as charactersOnly, which the query has always
				 * applied before the cap for exactly this reason. Children go with it, since a
				 * prefab is free to hang the visual's collider off one.
				 *
				 * The CASTER is deliberately not excluded: whether a shot can hit its own owner is a
				 * gameplay question, and the OnHit triggers' own conditions are where it is
				 * answered — the same place friendly fire is. */
				int hitCount = LagCompensatedQuery.RaycastNearest(
					eventData, abilityObject.GameObject, shooter.position, shooter.forward, range,
					TargetLayerMask, maxHits, charactersOnly: !BlockedByScenery, hitBuffer,
					ignoreRoot: shooter);

				// Inherited once so each child collision event carries the same tick; without it a
				// downstream ApplyBuffAction falls back to TimeManager.LocalTick and loses alignment.
				eventData.TryGet(out TickEventData tickToPropagate);

				for (int i = 0; i < hitCount; i++)
				{
					LagCompensatedQuery.CompensatedHit hit = hitBuffer[i];

					/* Scenery ENDS the shot rather than being skipped, when it is in the set at all.
					 * Anything past it is behind cover, and the query already handed these back in ray
					 * order — so the first non-character is exactly where the shot stops. When
					 * BlockedByScenery is false the query filtered scenery out entirely and this never
					 * fires. */
					if (hit.Character == null)
					{
						break;
					}

					/* A raised shield stops the shot, exactly as a wall does.
					 *
					 * Tested in the victim's own space against the volume authored on their block
					 * buff — the same gate AbilityObject.ApplyHit applies to a projectile, so an
					 * arrow and a bullet meet the same shield. `break` rather than `continue`
					 * because a shield is solid: anything further along the ray is behind it.
					 *
					 * `mutate: IsServer`, matching the projectile's two calls in
					 * AbilityObject.ApplyHit. The caster's client SHOULD ask whether the shot was
					 * blocked — that is what makes its predicted damage and its stop-point honest —
					 * but it must never SPEND the charges, because the pool belongs to the victim
					 * and this peer only holds a copy of it. This was hardcoded true, which was
					 * inert while the action was server-only and became a real desync the moment
					 * the client started resolving hitscans: the caster's copy of the victim's
					 * shield drained locally, and once it hit zero the buff was removed from that
					 * client entirely, so the caster predicted damage straight through a shield the
					 * server was still blocking with. See DamageMitigation's note on owning a pool. */
					if (DamageMitigation.TryBlockAtVolume(hit.Character, hit.LocalPoint, mutate: abilityObject.IsServer))
					{
						break;
					}

					/* Published before the events, exactly as AbilityObject.ApplyHit publishes a
					 * swept hit before its own: an authored action is free to destroy this object
					 * while handling the impact, and an observer must be told about the impact
					 * either way. Server only, and to observers except the owner, which resolved
					 * this shot itself — see AbilityObject.PublishActionHit.
					 *
					 * Without this a hitscan was invisible to everyone but the shooter and the
					 * server. It has no projectile to watch in flight, so a third party saw the
					 * beam object appear and nothing whatsoever happen to the people it passed
					 * through: no impact effect, no decal, no sound. */
					abilityObject.PublishActionHit(hit.Character, hit.Point, hit.Normal);

					// Reused per impact rather than allocated (see AbilityObject.BeginActionHit).
					AbilityCollisionEventData collisionEvent = abilityObject.BeginActionHit(
						initiator, hit.Character, hit.Point, hit.Normal, out bool reusedEvent);
					if (tickToPropagate != null)
					{
						collisionEvent.Add(tickToPropagate);
					}

					try
					{
						for (int e = 0; e < onHitEvents.Length; ++e)
						{
							onHitEvents[e]?.Execute(collisionEvent);
						}
					}
					finally
					{
						abilityObject.EndActionHit(reusedEvent);
					}
				}
			}
			finally
			{
				// Nothing holds a reference into the query's reusable buffers past this point.
				hitBuffer.Clear();
				if (ownsSharedList)
				{
					inUse = false;
				}
			}
		}

	}
}
