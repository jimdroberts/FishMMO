using System;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Action that generates threat on nearby hostile NPCs without dealing damage.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The designer-facing hook for "this cast drew attention". Two uses:
	/// </para>
	/// <list type="bullet">
	///   <item>
	///     <b>Flat</b> — a high-threat ability adds a fixed number of points.
	///   </item>
	///   <item>
	///     <b>Resource-weighted</b> — the cost of the cast is fed through each NPC's
	///     the NPC's resource weight, so a caster burning mana near a
	///     pack draws proportionally more attention than one chipping away.
	///   </item>
	/// </list>
	/// <para>
	/// The resource-weighted path is what finally gives the NPC's resource weight
	/// and <c>RecordResourceSpent</c> a caller. Both existed, were serialized, and were documented
	/// as "points per resource point spent casting near the NPC" — but nothing in the project ever
	/// invoked them, so tuning that weight had no effect at all.
	/// </para>
	/// <para>
	/// Only NPCs already in combat are affected: the brain's resource-spent record
	/// ignores an NPC with an empty threat table, so casting near an unaware mob does not pull it.
	/// Server-only in effect — threat tables are not replicated.
	/// </para>
	/// </remarks>
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	[Serializable]
	public class ApplyThreatAction : BaseAction
	{
		/// <summary>
		/// Radius around the initiator within which hostile NPCs notice the cast.
		/// </summary>
		[Tooltip("Radius around the caster within which hostile NPCs gain threat.")]
		public float Radius = 20f;

		/// <summary>
		/// Physics layers to search for NPCs.
		/// </summary>
		[Tooltip("Physics layers to search for NPCs.")]
		public LayerMask NPCLayers;

		/// <summary>
		/// Flat threat points added to every affected NPC. Applied in addition to
		/// <see cref="ResourceSpent"/>.
		/// </summary>
		[Tooltip("Flat threat added to each affected NPC.")]
		public float ThreatPoints = 0f;

		/// <summary>
		/// Amount of resource this cast is treated as having spent. Each NPC scales it by its own
		/// the NPC's resource weight.
		/// </summary>
		[Tooltip("Resource spent by this cast, weighted per-NPC by its ResourceWeight.")]
		public int ResourceSpent = 0;

		/// <summary>
		/// Reusable overlap buffer, grown when a query fills it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// One for each thread, and no more than that: the sweep is fully consumed inside a single synchronous
		/// <see cref="Execute"/> call, and nothing in the loop below re-enters this action — it only
		/// reads faction and writes threat.
		/// </para>
		/// <para>
		/// It grows because a saturated overlap buffer is silently truncated by the broadphase, in
		/// its own order. At a fixed 32 that meant a pull larger than 32 NPCs gave threat to an
		/// arbitrary subset of them and the rest never noticed the cast — the failure being invisible
		/// and load-dependent, which is the worst combination for a threat mechanic.
		/// </para>
		/// <para>
		/// <b>Grown through <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/>, not by hand.</b> The
		/// loop was duplicated here with a local ceiling of 512, against
		/// <see cref="TargetOrdering.MaximumQueryBufferSize"/> of 256 — so this was the one query in
		/// the project that truncated somewhere else, and it did so SILENTLY: the shared helper's
		/// once-per-session saturation warning is the only thing that reports the case no ordering
		/// downstream can repair, and a hand-rolled loop never reaches it.
		/// </para>
		/// <para>
		/// The initializer fills it for the first thread only; <see cref="Execute"/> makes the others' on first use.
		/// </para>
		/// </remarks>
		[ThreadStatic]
		private static Collider[] hits = new Collider[TargetOrdering.QueryBufferSize(0)];

		/// <summary>
		/// Bodies already granted threat this sweep, so a multi-collider NPC is credited once.
		/// </summary>
		/// <remarks>
		/// One for each thread, for the same reason <see cref="hits"/> is: it is filled and consumed inside one
		/// synchronous <see cref="Execute"/> call, and the loop that uses it only reads faction and
		/// writes threat — nothing in it can re-enter this action.
		/// </remarks>
		[ThreadStatic]
		private static System.Collections.Generic.List<GameObject> threatKeys;

		/// <summary>
		/// Applies threat to hostile NPCs around the initiator.
		/// </summary>
		/// <param name="initiator">The casting character.</param>
		/// <param name="eventData">Unused; threat is applied by proximity, not to a named target.</param>
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			/* Server only. State forwarding is off, so an observer never simulates another
			 * character and has nothing to predict here; the outcome reaches every peer through the
			 * authoritative paths (reconcile, observer broadcast). Running it locally as well would
			 * apply the effect twice on the peer that also happens to be the server, and produce a
			 * value on a client that the server never agreed to. */
			if (!EcaAuthority.IsServer(initiator, eventData))
			{
				return;
			}

			if (initiator == null || Radius <= 0f)
			{
				return;
			}

			if (ThreatPoints <= 0f && ResourceSpent <= 0)
			{
				return;
			}

			if (!initiator.TryGet(out IFactionController initiatorFaction))
			{
				return;
			}

			PhysicsScene physicsScene = initiator.GameObject.scene.GetPhysicsScene();

			/* Live positions, no rewind, deliberately. This is an aggro radius rather than a hit
			 * decision: nothing here resolves whether a shot connected, the radius is authored in
			 * tens of metres against a sub-metre error, and every candidate found is processed, so
			 * neither the ordering nor a metre of staleness can change who ends up with threat. */
			Collider[] buffer = hits ?? new Collider[TargetOrdering.QueryBufferSize(0)];
			int count;
			while (true)
			{
				count = physicsScene.OverlapSphere(
					initiator.Transform.position,
					Radius,
					buffer,
					NPCLayers,
					QueryTriggerInteraction.Ignore);

				if (!TargetOrdering.TryGrowQueryBuffer(ref buffer, count))
				{
					break;
				}
			}

			// Kept at whatever size it grew to.
			hits = buffer;

			/* Keyed per BODY, through the same resolver every other hit-resolving path uses.
			 *
			 * A bare GetComponent on the collider gets two things wrong at once, and this call site
			 * was the last one still doing it: it drops an NPC whose hitbox hangs off a child
			 * transform — that NPC never notices the cast at all — and it counts an NPC rigged with
			 * two colliders twice, so the threat it gains depends on how it happens to be rigged
			 * rather than on what the caster did. TargetOrdering.ResolveHitKey walks to the
			 * rigidbody (then the parents) and collapses both cases. See its remarks. */
			System.Collections.Generic.List<GameObject> keys = threatKeys ??= new System.Collections.Generic.List<GameObject>(16);
			keys.Clear();
			for (int i = 0; i < count && i < buffer.Length; ++i)
			{
				Collider collider = buffer[i];
				if (collider == null)
				{
					continue;
				}

				GameObject key = TargetOrdering.ResolveHitKey(collider, out ICharacter candidate);
				if (key == null || candidate == null || candidate == initiator)
				{
					continue;
				}

				// One body, one grant. The buffer reports every collider the body owns.
				if (TargetOrdering.ContainsBody(keys, key))
				{
					continue;
				}
				keys.Add(key);

				// Only hostiles care. An ally noticing your mana bar is not a threat mechanic.
				if (!candidate.TryGet(out IFactionController candidateFaction) ||
					candidateFaction.GetAllianceLevel(initiatorFaction) != FactionAllianceLevel.Enemy)
				{
					continue;
				}

				if (!candidate.TryGet(out INPCBrain brain))
				{
					continue;
				}

				brain.ApplyAreaThreat(initiator, ThreatPoints, ResourceSpent);
			}
		}
	}
}
