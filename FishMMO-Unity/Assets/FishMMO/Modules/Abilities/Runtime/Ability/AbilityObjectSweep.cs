using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One collider the swept query found, with the impact information a hit needs.
	/// </summary>
	public readonly struct AbilitySweepHit
	{
		/// <summary>The collider that was hit.</summary>
		public readonly Collider Collider;

		/// <summary>World point of impact, for effects that need one.</summary>
		public readonly Vector3 Point;

		/// <summary>Surface normal at <see cref="Point"/>, or the reverse of travel for an overlap.</summary>
		public readonly Vector3 Normal;

		/// <summary>Distance along the swept segment, zero for a collider already overlapping at the start.</summary>
		public readonly float Distance;

		/// <summary>
		/// <see cref="Point"/> expressed in the hit BODY's own space, captured while the query's world
		/// was still standing.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The only impact position that survives leaving the rewind scope.</b>
		/// <c>AbilityObject.ResolveSweptHits</c> queries inside a rewind to the caster's view and then
		/// dispatches the results after it has closed — deliberately, so no damage or authored action
		/// ever runs against a displaced world. <see cref="Point"/> therefore describes a world that no
		/// longer exists by the time anything reads it, and comparing it against anything read from a
		/// live transform mixes the two. At 200&#160;ms that is metres.
		/// </para>
		/// <para>
		/// A LOCAL point has no such problem, because the body and everything defined relative to it
		/// were displaced together: the relationship is identical in the rewound world and the live
		/// one. That is what lets <see cref="ShieldVolume"/> be tested against a hit long after the
		/// scope has closed. Zero when the hit resolved to no body.
		/// </para>
		/// </remarks>
		public readonly Vector3 LocalPoint;

		public AbilitySweepHit(Collider collider, Vector3 point, Vector3 normal, float distance, Vector3 localPoint)
		{
			Collider = collider;
			Point = point;
			Normal = normal;
			Distance = distance;
			LocalPoint = localPoint;
		}
	}

	/// <summary>Whether a server step is first asked if it can touch anything at all (<see cref="AbilityObjectSweep.Pretest"/>).</summary>
	public enum AbilitySweepPretest
	{
		/// <summary>Every step runs its full sweep.</summary>
		Off = 0,
		/// <summary>A step that certainly touches nothing that counts runs no sweep.</summary>
		On = 1,
		/// <summary>Every step runs its full sweep, and one the test would have passed over that hit something is counted and logged.</summary>
		Check = 2,
	}

	/// <summary>
	/// The swept shape query an <see cref="AbilityObject"/> resolves its hits with, in place of
	/// Unity's collision callbacks.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why an explicit query at all.</b> An ability object moves by a closed-form position
	/// evaluated once per tick (<see cref="AbilityMoveTransformAction"/>) on a kinematic body, so
	/// <c>OnCollisionEnter</c> had two defects that cannot be fixed where it fires. It is not lag
	/// compensated — the physics step resolves against present positions while the caster's client
	/// rendered its peers in the past, and you cannot open a rewind scope around a step that has
	/// already run; and a body teleported once per tick tunnels straight through any target thinner
	/// than its per-tick step. Rewinding once for every projectile at once is not an option either,
	/// because each has a different caster with a different view offset. Hence one query per object,
	/// swept along the segment it just travelled, run inside that caster's own rewind.
	/// </para>
	/// <para>
	/// <b>Two queries, not one.</b> A shape cast is documented not to register a collider it starts
	/// inside of. Measured against this editor it does report one for spheres and capsules — with a
	/// zero distance and a zero normal — but not dependably enough to build on, and a box cast is
	/// explicitly excluded. That blind spot is exactly the case a target which moved onto the object
	/// between ticks falls into, which is the case lag compensation exists to resolve correctly, so
	/// an overlap anchored at the segment start covers it outright. The same overlap is what lets a
	/// stationary object — one with no move action, whose segment has zero length and so admits no
	/// cast at all — resolve hits. Colliders both queries find are reported once.
	/// </para>
	/// <para>
	/// <b>Results are ordered before they are returned.</b> A cast buffer is filled in broadphase
	/// order, which is neither reproducible across runs nor agreed between peers, and the caller
	/// caps the set by decrementing <c>HitCount</c> as it walks it — so the cap would otherwise
	/// choose arbitrary victims. Ordering is distance along the sweep, then the identity keys in
	/// <see cref="TargetOrdering"/>; never the Unity instance id, which is per-process.
	/// </para>
	/// </remarks>
	public static class AbilityObjectSweep
	{
		/// <summary>
		/// Segment length below which the sweep degenerates to a stationary overlap, in metres.
		/// </summary>
		/// <remarks>
		/// A cast needs a direction, and normalising a segment shorter than this produces noise
		/// rather than a heading. Well under a millimetre, so nothing that actually moves takes the
		/// overlap path.
		/// </remarks>
		public const float MinimumSweepDistance = 1e-4f;

		/// <summary>
		/// Whether the server asks <see cref="TouchesNothing"/> before a step's sweep. Off: every step sweeps, as always.
		/// </summary>
		public static AbilitySweepPretest Pretest = AbilitySweepPretest.Off;

		/// <summary>
		/// Added to the shape's reach in <see cref="TouchesNothing"/>, metres: far above any rounding in the engine's queries or
		/// in the comparisons, and small beside the space round an object in flight.
		/// </summary>
		private const float PretestMargin = 0.05f;

		/// <summary>
		/// What one sweep works in, one per thread: copies' sweeps may run beside each other, and one never runs inside another
		/// (nothing a sweep calls is game content).
		/// </summary>
		private sealed class Scratch
		{
			public RaycastHit[] Cast = new RaycastHit[32];
			public Collider[] Overlap = new Collider[32];

			/// <summary>Reused rank column so ordering a hit set allocates nothing.</summary>
			public readonly List<TargetRank> Ranks = new List<TargetRank>(64);

			/// <summary>Unordered hits, gathered from both queries before they are ranked.</summary>
			public readonly List<AbilitySweepHit> Gathered = new List<AbilitySweepHit>(64);

			/// <summary>Which physics the gather running now reads.</summary>
			public Source Source;

			/// <summary>The copy's stand-ins, while <see cref="Source"/> is one side of a rewound query.</summary>
			public RewoundWorld Past;
		}

		/// <summary>Collision-matrix row per layer, built on first use or by <see cref="EnsureLayerMasks"/>.</summary>
		private static readonly int[] layerMasks = new int[32];
		private static bool layerMasksBuilt;

		/// <summary>
		/// The layers a collider on <paramref name="layer"/> collides with, read from the project's
		/// collision matrix.
		/// </summary>
		/// <remarks>
		/// The matrix is what decided which contacts <c>OnCollisionEnter</c> ever saw, so deriving
		/// the query mask from it is what keeps the swept query hitting the same set of things the
		/// callback did. It is a project setting, identical on every peer, and global rather than
		/// per physics scene — so one cached row per layer is correct for every scene a server hosts.
		/// </remarks>
		public static int CollisionMaskForLayer(int layer)
		{
			if (layer < 0 || layer > 31)
			{
				return 0;
			}
			EnsureLayerMasks();
			return layerMasks[layer];
		}

		/// <summary>Reads the collision matrix now, when it is not held: afterwards a mask is a plain read on any thread. Main thread only.</summary>
		public static void EnsureLayerMasks()
		{
			if (!layerMasksBuilt)
			{
				BuildLayerMasks();
			}
		}

		private static void BuildLayerMasks()
		{
			for (int a = 0; a < 32; ++a)
			{
				int mask = 0;
				for (int b = 0; b < 32; ++b)
				{
					if (!Physics.GetIgnoreLayerCollision(a, b))
					{
						mask |= 1 << b;
					}
				}
				layerMasks[a] = mask;
			}
			layerMasksBuilt = true;
		}

		/// <summary>
		/// Drops the cached collision matrix so the next query re-reads it.
		/// </summary>
		/// <remarks>
		/// The matrix is a project setting that can be edited between play sessions, and the cache is
		/// static so it survives a domain reload that did not recompile. Also the hook a test uses
		/// after changing <c>Physics.IgnoreLayerCollision</c>.
		/// </remarks>
		public static void ResetLayerMasks() => layerMasksBuilt = false;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnDomainReload() => ResetLayerMasks();

		/// <summary>
		/// Resolves everything the object's shape touched moving from <paramref name="from"/> to
		/// <paramref name="to"/>, in a deterministic order.
		/// </summary>
		/// <param name="physicsScene">
		/// The scene's own physics world. Never the global <see cref="Physics"/> API: a scene server
		/// hosts many scenes and the default one holds none of the relevant colliders.
		/// </param>
		/// <param name="shape">
		/// The collider whose dimensions the sweep uses. A sphere, capsule or box is swept as itself;
		/// anything else (including null) degrades to a ray, which is thinner than the real shape but
		/// still swept and still compensated.
		/// </param>
		/// <param name="shapeTransform">
		/// The live transform the shape's local centre, rotation and scale are resolved through —
		/// the ability object's own, which is already at <paramref name="to"/>.
		/// </param>
		/// <param name="from">Where the object was when it last resolved hits.</param>
		/// <param name="to">Where the object is now.</param>
		/// <param name="mask">Layers to query, normally from <see cref="CollisionMaskForLayer"/>.</param>
		/// <param name="results">Receives the ordered hits. Cleared first.</param>
		/// <returns>The number of hits written to <paramref name="results"/>.</returns>
		public static int Sweep(
			PhysicsScene physicsScene,
			Collider shape,
			Transform shapeTransform,
			Vector3 from,
			Vector3 to,
			LayerMask mask,
			List<AbilitySweepHit> results)
		{
			if (results == null)
			{
				return 0;
			}
			results.Clear();

			if (shapeTransform == null || mask.value == 0)
			{
				return 0;
			}

			Scratch work = CopyScratch<Scratch>.Value;
			work.Gathered.Clear();

			Vector3 delta = to - from;
			float distance = delta.magnitude;
			Vector3 direction = distance >= MinimumSweepDistance ? delta / distance : Vector3.zero;

			/* The overlap comes first because the cast cannot see what it starts inside of. Both are
			 * anchored at `from`: the cast covers the segment travelled, and the overlap covers the
			 * point the cast is blind at. Anything sitting at `to` and nowhere else is reached by the
			 * cast; if it arrived there after the object did, the next tick's overlap catches it. */
			GatherOverlap(work, physicsScene, shape, shapeTransform, from, direction, mask);

			if (distance >= MinimumSweepDistance)
			{
				GatherCast(work, physicsScene, shape, shapeTransform, from, direction, distance, mask);
			}

			return Order(work, results);
		}

		/// <summary>Which physics a gather reads: the world as it is, the live side of a rewound query, or its stand-ins.</summary>
		private enum Source { World, LiveOfRewound, StandIns }

		/// <summary>
		/// <see cref="Sweep"/> then <see cref="RefineByHitboxes"/> against the world at <paramref name="target"/>, without moving
		/// anybody in the live scene (<see cref="RewoundBodies"/>): the same hits, in the same order, as both inside
		/// <see cref="LagCompensationRegistry.Rewind(UnityEngine.SceneManagement.Scene, RewindTarget, FishMMO.Shared.Core.ICharacter, Vector3, float)"/>.
		/// </summary>
		/// <param name="rewindCenter">The middle of the rewind this stands for.</param>
		/// <param name="rewindRadius">Its radius.</param>
		/// <param name="shapeRadius">The shape's radius for the bone test.</param>
		/// <param name="count">The number of hits written to <paramref name="results"/>.</param>
		/// <returns>False when it cannot be answered this way: nothing is written, and the caller rewinds.</returns>
		public static bool TrySweepRewound(
			UnityEngine.SceneManagement.Scene scene,
			PhysicsScene physicsScene,
			Collider shape,
			Transform shapeTransform,
			Vector3 from,
			Vector3 to,
			LayerMask mask,
			RewindTarget target,
			FishMMO.Shared.Core.ICharacter caster,
			Vector3 rewindCenter,
			float rewindRadius,
			float shapeRadius,
			List<AbilitySweepHit> results,
			out int count)
		{
			count = 0;
			if (results == null)
			{
				return true;
			}
			results.Clear();
			if (shapeTransform == null || mask.value == 0)
			{
				return true;
			}
			Vector3 delta = to - from;
			float distance = delta.magnitude;
			// Everything the shape can touch from one end of the step to the other, however it is turned.
			float shapeReach = ShapeReach(shape, shapeTransform);
			Vector3 centerOffset = CenterOffset(shape, shapeTransform);
			float touch = distance * 0.5f + shapeReach + centerOffset.magnitude;
			RewoundWorld past = RewoundBodies.Of(scene);
			long placeStart = CombatPartClock.Start();
			SweepStandInMode standIns = RewoundBodies.SweepStandIns;
			// The line both queries' shape travels: the overlap sits at its start, and the cast runs its length.
			bool placed = standIns == SweepStandInMode.All
				? past.TryPlace(scene, target, caster, rewindCenter, touch, rewindRadius)
				: past.TryPlaceForSweep(scene, target, caster, rewindCenter, touch, rewindRadius, from + centerOffset, to + centerOffset, shapeReach, standIns);
			CombatPartClock.Stop(CombatPartClock.Part.ObjectPlace, placeStart);
			if (!placed)
			{
				return false;
			}

			Scratch work = CopyScratch<Scratch>.Value;
			work.Gathered.Clear();
			work.Past = past;
			Vector3 direction = distance >= MinimumSweepDistance ? delta / distance : Vector3.zero;
			try
			{
				long partStart = CombatPartClock.Start();
				work.Source = Source.LiveOfRewound;
				GatherOverlap(work, physicsScene, shape, shapeTransform, from, direction, mask);
				if (distance >= MinimumSweepDistance)
				{
					GatherCast(work, physicsScene, shape, shapeTransform, from, direction, distance, mask);
				}
				CombatPartClock.Stop(CombatPartClock.Part.ObjectLiveQueries, partStart);
				if (past.Count > 0)
				{
					partStart = CombatPartClock.Start();
					work.Source = Source.StandIns;
					GatherOverlap(work, past.Physics, shape, shapeTransform, from, direction, mask);
					if (distance >= MinimumSweepDistance)
					{
						GatherCast(work, past.Physics, shape, shapeTransform, from, direction, distance, mask);
					}
					CombatPartClock.Stop(CombatPartClock.Part.ObjectStandInQueries, partStart);
				}
				// The characters hit are still posed in the past, as the order and the bones read them.
				partStart = CombatPartClock.Start();
				Order(work, results);
				count = RefineByHitboxes(results, shape, shapeTransform, from, to, shapeRadius, target);
				CombatPartClock.Stop(CombatPartClock.Part.ObjectOrder, partStart);
				return true;
			}
			finally
			{
				work.Source = Source.World;
				work.Past = null;
				work.Gathered.Clear();
				work.Ranks.Clear();
				long unposeStart = CombatPartClock.Start();
				past.Unpose();
				CombatPartClock.Stop(CombatPartClock.Part.ObjectUnpose, unposeStart);
			}
		}

		/// <summary>
		/// Whether a step's full sweep would certainly find nothing that counts. False says only that it has to be run.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why.</b> Most steps of a projectile touch nothing, and the sweep finds that out by placing a stand-in for everybody
		/// whose last half second passed near and asking two physics scenes two questions each. Here the recorded poses are
		/// compared as plain numbers, and the live scene is asked one question.
		/// </para>
		/// <para>
		/// <b>Why it is safe.</b> Both tests are of a capsule round the whole step, wider than the shape however it is turned
		/// (<see cref="PretestMargin"/> more), so whatever either query of the sweep can touch is inside it. It is asked at the
		/// object's own turn, immediately before the sweep it stands for: there is no moment between the two in which somebody can be
		/// knocked back, teleported, spawned or revived. What it sets aside is what a hit on changes nothing:
		/// the object itself, its caster, a body it has hit already, scenery for an object that passes through it, and a live body the
		/// rewind would have moved away. Anything else, or any doubt, runs the sweep, which alone decides who is hit.
		/// </para>
		/// <para>
		/// <b>Not a past body already hit.</b> Its stand-in counts for nothing either, but the sweep that meets it poses the character
		/// in the past and back (<see cref="RewoundWorld.Pose"/>): two writes to its transform, which the next physics sync takes up
		/// again and which are exact only for a body with no parent. A step passed over would leave them out. So any past body
		/// near the step but the caster's runs the sweep (<see cref="RewoundWorld.PastIsClear"/>).
		/// </para>
		/// <para>
		/// <b>Not asked for all objects at once before the walk.</b> An object's hit moves, ends and makes others' colliders, and a
		/// single sync of transforms moves every copy's, so answers gathered beforehand would hold only until the first object
		/// that did anything; the one query left costs less than keeping track of that.
		/// </para>
		/// </remarks>
		/// <param name="scene">The object's scene.</param>
		/// <param name="caster">The caster, hits on whom are dropped.</param>
		/// <param name="rewound">True when the step is swept against the world at <paramref name="target"/>; false for the present.</param>
		/// <param name="spent">What the object has hit already; may be null.</param>
		/// <param name="charactersOnly">True for an object that passes through everything that is not a character.</param>
		internal static bool TouchesNothing(
			UnityEngine.SceneManagement.Scene scene,
			PhysicsScene physicsScene,
			Collider shape,
			Transform shapeTransform,
			Vector3 from,
			Vector3 to,
			LayerMask mask,
			FishMMO.Shared.Core.ICharacter caster,
			bool rewound,
			RewindTarget target,
			Vector3 rewindCenter,
			float rewindRadius,
			HashSet<GameObject> spent,
			bool charactersOnly)
		{
			if (shapeTransform == null || mask.value == 0)
			{
				return true;
			}
			Vector3 offset = CenterOffset(shape, shapeTransform);
			float shapeReach = ShapeReach(shape, shapeTransform);
			float length = (to - from).magnitude;
			float reach = shapeReach + PretestMargin;
			Vector3 start = from + offset, end = to + offset;
			if (!(start.sqrMagnitude + end.sqrMagnitude < 1e10f) || !(reach < 1e3f))
			{
				// So far out, or so large, that rounding is no longer small beside the margin; or not a number.
				return false;
			}

			RewoundWorld past = null;
			if (rewound)
			{
				past = RewoundBodies.Of(scene);
				// The same reach TrySweepRewound places by, so the same bodies are looked at.
				float touch = length * 0.5f + shapeReach + offset.magnitude;
				if (!past.PastIsClear(scene, target, caster, rewindCenter, touch, rewindRadius, start, end, reach))
				{
					return false;
				}
			}

			Scratch work = CopyScratch<Scratch>.Value;
			Collider[] near = work.Overlap;
			int count = length < MinimumSweepDistance
				? physicsScene.OverlapSphere(start, reach + length, near, mask, QueryTriggerInteraction.Ignore)
				: physicsScene.OverlapCapsule(start, end, reach, near, mask, QueryTriggerInteraction.Ignore);
			if (count >= near.Length)
			{
				// There may be more that did not fit.
				return false;
			}
			for (int i = 0; i < count; ++i)
			{
				Collider hit = near[i];
				if (hit == null || hit.transform.IsChildOf(shapeTransform))
				{
					continue;
				}
				GameObject root = TargetOrdering.ResolveHitRoot(hit, out FishMMO.Shared.Core.ICharacter character);
				if (character == null)
				{
					if (charactersOnly || (spent != null && spent.Contains(root)))
					{
						continue;
					}
				}
				else if (ReferenceEquals(character, caster) || (spent != null && spent.Contains(character.GameObject)))
				{
					continue;
				}
				if (past == null || !past.IsRewoundAway(hit))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Whether anything a sweep found counts: the rule <see cref="TouchesNothing"/> sets bodies aside by, for checking it.
		/// </summary>
		internal static bool AnyCounts(List<AbilitySweepHit> hits, FishMMO.Shared.Core.ICharacter caster, HashSet<GameObject> spent, bool charactersOnly)
		{
			for (int i = 0; i < hits.Count; ++i)
			{
				GameObject root = TargetOrdering.ResolveHitRoot(hits[i].Collider, out FishMMO.Shared.Core.ICharacter character);
				GameObject key = character != null ? character.GameObject : root;
				bool ignored = character == null ? charactersOnly : ReferenceEquals(character, caster);
				if (!ignored && key != null && (spent == null || !spent.Contains(key)))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// The collider a raw answer stands for under <see cref="Scratch.Source"/>, or null when it does not count: a live character the
		/// rewind would have moved, or a stand-in left from an earlier query. A character hit through its stand-in is posed in
		/// the past from here until the query ends.
		/// </summary>
		private static Collider Resolve(Scratch work, Collider hit, Transform shapeTransform)
		{
			using CombatPartClock.Scope timing = CombatPartClock.Time(CombatPartClock.Part.QueryResolve);
			switch (work.Source)
			{
				case Source.LiveOfRewound:
					return Accept(work.Gathered, hit, shapeTransform) && !work.Past.IsRewoundAway(hit) ? hit : null;
				case Source.StandIns:
					Collider body = work.Past.BodyOf(hit, out CharacterPositionHistory history);
					if (body == null || !Accept(work.Gathered, body, shapeTransform))
					{
						return null;
					}
					work.Past.Pose(history);
					return body;
				default:
					return Accept(work.Gathered, hit, shapeTransform) ? hit : null;
			}
		}

		/// <summary>Fills <see cref="Scratch.Gathered"/> with colliders overlapping the shape at the segment start.</summary>
		private static void GatherOverlap(
			Scratch work, PhysicsScene physicsScene, Collider shape, Transform t, Vector3 from, Vector3 direction, LayerMask mask)
		{
			Vector3 origin = from + CenterOffset(shape, t);
			int count;

			while (true)
			{
				switch (shape)
				{
					case SphereCollider sphere:
						count = physicsScene.OverlapSphere(origin, WorldRadius(sphere, t), work.Overlap, mask, QueryTriggerInteraction.Ignore);
						break;
					case CapsuleCollider capsule:
						{
							ResolveCapsule(capsule, t, origin, out Vector3 point0, out Vector3 point1, out float radius);
							count = physicsScene.OverlapCapsule(point0, point1, radius, work.Overlap, mask, QueryTriggerInteraction.Ignore);
						}
						break;
					case BoxCollider box:
						count = physicsScene.OverlapBox(origin, WorldHalfExtents(box, t), work.Overlap, t.rotation, mask, QueryTriggerInteraction.Ignore);
						break;
					default:
						/* A ray has no volume, so there is no overlap test that corresponds to it.
						 * The cast alone covers the ray case; a shapeless object simply has no start
						 * overlap to miss. */
						return;
				}

				/* The shared grow-on-full helper, not a private copy of it. Behaviourally the same
				 * doubling against the same ceiling, but it is also the one place that REPORTS a
				 * saturated query — TargetOrdering.WarnQueryBufferSaturated. A sweep that filled its
				 * buffer used to truncate in broadphase order and say nothing, while every other
				 * spatial query in the project said so once per session. */
				if (!TargetOrdering.TryGrowQueryBuffer(ref work.Overlap, count))
				{
					break;
				}
			}

			// The reverse of travel is the only normal an overlap can honestly report: the shape is
			// already inside, so there is no surface crossing to take one from.
			Vector3 normal = direction == Vector3.zero ? Vector3.up : -direction;
			Collider[] overlapped = work.Overlap;

			for (int i = 0; i < count; ++i)
			{
				Collider hit = overlapped[i];
				Collider body = Resolve(work, hit, t);
				if (body is null)
				{
					continue;
				}
				/* Bounds.ClosestPoint, not Collider.ClosestPoint: the latter logs an error for a
				 * non-convex mesh collider rather than answering, and this is only ever an effect
				 * position. */
				Vector3 overlapPoint = hit.bounds.ClosestPoint(origin);
				work.Gathered.Add(new AbilitySweepHit(body, overlapPoint, normal, 0f, ToBodyLocal(body, overlapPoint)));
			}
		}

		/// <summary>Fills <see cref="Scratch.Gathered"/> with colliders the shape crossed along the segment.</summary>
		private static void GatherCast(
			Scratch work, PhysicsScene physicsScene, Collider shape, Transform t, Vector3 from, Vector3 direction, float distance, LayerMask mask)
		{
			Vector3 origin = from + CenterOffset(shape, t);
			int count;

			while (true)
			{
				switch (shape)
				{
					case SphereCollider sphere:
						count = physicsScene.SphereCast(origin, WorldRadius(sphere, t), direction, work.Cast, distance, mask, QueryTriggerInteraction.Ignore);
						break;
					case CapsuleCollider capsule:
						{
							ResolveCapsule(capsule, t, origin, out Vector3 point0, out Vector3 point1, out float radius);
							count = physicsScene.CapsuleCast(point0, point1, radius, direction, work.Cast, distance, mask, QueryTriggerInteraction.Ignore);
						}
						break;
					case BoxCollider box:
						count = physicsScene.BoxCast(origin, WorldHalfExtents(box, t), direction, work.Cast, t.rotation, distance, mask, QueryTriggerInteraction.Ignore);
						break;
					default:
						count = physicsScene.Raycast(origin, direction, work.Cast, distance, mask, QueryTriggerInteraction.Ignore);
						break;
				}

				// The shared grow-on-full helper, for the same reason as the overlap above.
				if (!TargetOrdering.TryGrowQueryBuffer(ref work.Cast, count))
				{
					break;
				}
			}
			RaycastHit[] crossed = work.Cast;

			for (int i = 0; i < count; ++i)
			{
				RaycastHit hit = crossed[i];
				Collider body = Resolve(work, hit.collider, t);
				if (body is null)
				{
					continue;
				}
				work.Gathered.Add(new AbilitySweepHit(body, hit.point, hit.normal, hit.distance,
					ToBodyLocal(body, hit.point)));
			}
		}

		/// <summary>
		/// Whether a raw query result belongs in the hit set.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The object never hits itself.</b> A collision callback could not report a body against
		/// itself; a query has no such notion, and the shape sits exactly where the sweep begins, so
		/// its own collider comes back from the overlap every single tick. Children are excluded with
		/// it — a prefab is free to hang its hitbox off a child, and both would otherwise appear.
		/// </para>
		/// <para>
		/// <b>And never twice.</b> The overlap and the cast can both report the same collider, and
		/// the overlap's record is the one kept: where a cast reports something it started inside it
		/// does so with a zero distance and a zero normal, which is strictly less information than
		/// the overlap already gathered.
		/// </para>
		/// </remarks>
		private static bool Accept(List<AbilitySweepHit> gathered, Collider hit, Transform shapeTransform)
		{
			if (hit == null || hit.transform.IsChildOf(shapeTransform))
			{
				return false;
			}

			for (int i = 0; i < gathered.Count; ++i)
			{
				if (gathered[i].Collider == hit)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Expresses a world impact point in the hit body's own space, while the query's world is
		/// still standing.
		/// </summary>
		/// <remarks>
		/// Resolved through <see cref="TargetOrdering.ResolveHitRoot"/> — the same walk every other
		/// hit-resolving path uses — so a character rigged with a child hitbox produces a point
		/// relative to the CHARACTER rather than to the bone that happened to be struck, and an
		/// authored shield volume means one thing whatever the rig.
		/// </remarks>
		private static Vector3 ToBodyLocal(Collider hit, Vector3 worldPoint)
		{
			using CombatPartClock.Scope timing = CombatPartClock.Time(CombatPartClock.Part.QueryBodyLocal);
			GameObject root = TargetOrdering.ResolveHitRoot(hit, out FishMMO.Shared.Core.ICharacter _);
			return root != null ? root.transform.InverseTransformPoint(worldPoint) : Vector3.zero;
		}

		/// <summary>
		/// Refines a swept query's character hits by their baked per-bone hitboxes (<see cref="HitboxQuery"/>), inside the
		/// same rewind scope the sweep ran in: a character the shape crossed whole but no bone of is dropped, one whose bone
		/// it crossed has its hit moved onto that bone. Characters without tracks, scenery, and everything while per-bone
		/// hits are off are left exactly as the sweep found them.
		/// </summary>
		/// <remarks>
		/// The shape is taken as a sphere of <paramref name="radius"/> swept along the segment (its largest half extent): a
		/// capsule's or a box's own orientation is not carried into the bone test, which errs toward the hit.
		/// </remarks>
		/// <param name="results">The sweep's ordered hits; rewritten in place, still in sweep order.</param>
		/// <param name="shape">The object's collider, for its centre.</param>
		/// <param name="shapeTransform">The object's transform.</param>
		/// <param name="from">Where the segment starts.</param>
		/// <param name="to">Where the segment ends.</param>
		/// <param name="radius">The shape's radius for the bone test.</param>
		/// <param name="target">The tick the surrounding scope rewound to.</param>
		/// <returns>The number of hits kept.</returns>
		public static int RefineByHitboxes(List<AbilitySweepHit> results, Collider shape, Transform shapeTransform,
			Vector3 from, Vector3 to, float radius, RewindTarget target)
		{
			if (results == null || results.Count == 0 || !HitboxQuery.PerBoneHits)
			{
				return results != null ? results.Count : 0;
			}
			Vector3 origin = from + (shape != null && shapeTransform != null ? CenterOffset(shape, shapeTransform) : Vector3.zero);
			Vector3 delta = to - from;
			float distance = delta.magnitude;
			Vector3 direction = distance >= MinimumSweepDistance ? delta / distance : Vector3.zero;
			bool moved = false;
			int kept = 0;
			for (int i = 0; i < results.Count; ++i)
			{
				AbilitySweepHit hit = results[i];
				TargetOrdering.ResolveHitRoot(hit.Collider, out FishMMO.Shared.Core.ICharacter character);
				if (character != null)
				{
					HitboxTestResult bones = HitboxQuery.Raycast(character, target, origin, direction, distance, Mathf.Max(0f, radius), out HitboxHit bone);
					if (bones == HitboxTestResult.Miss)
					{
						continue;
					}
					if (bones == HitboxTestResult.Hit)
					{
						hit = new AbilitySweepHit(hit.Collider, bone.Point, bone.Normal, bone.Distance, ToBodyLocal(hit.Collider, bone.Point));
						moved = true;
					}
				}
				results[kept++] = hit;
			}
			if (kept < results.Count)
			{
				results.RemoveRange(kept, results.Count - kept);
			}
			if (moved)
			{
				// Insertion sort by distance: a handful of hits, nearly in order already, and no allocation.
				for (int i = 1; i < results.Count; ++i)
				{
					AbilitySweepHit current = results[i];
					int j = i - 1;
					while (j >= 0 && results[j].Distance > current.Distance)
					{
						results[j + 1] = results[j];
						--j;
					}
					results[j + 1] = current;
				}
			}
			return results.Count;
		}

		/// <summary>Writes <see cref="Scratch.Gathered"/> into <paramref name="results"/> in sweep order.</summary>
		private static int Order(Scratch work, List<AbilitySweepHit> results)
		{
			List<AbilitySweepHit> gathered = work.Gathered;
			List<TargetRank> ranks = work.Ranks;
			int count = gathered.Count;
			if (count == 0)
			{
				return 0;
			}
			if (count == 1)
			{
				// Nothing to order: no rank is made, which for scenery reads its name (a new string each time).
				results.Add(gathered[0]);
				gathered.Clear();
				return results.Count;
			}

			ranks.Clear();
			for (int i = 0; i < count; ++i)
			{
				AbilitySweepHit hit = gathered[i];
				ranks.Add(TargetOrdering.Rank(i, hit.Collider.gameObject, hit.Distance));
			}

			/* Distance first — what the object reached first is what it hits first, and that is the
			 * only reading a pierce can act on. Ties fall through to TargetOrdering's identity keys,
			 * which every peer computes to the same value; the buffer order they replace does not
			 * survive between two runs, let alone between two peers. */
			TargetOrdering.SortByDistance(ranks);

			for (int i = 0; i < ranks.Count; ++i)
			{
				results.Add(gathered[ranks[i].Index]);
			}

			gathered.Clear();
			ranks.Clear();
			return results.Count;
		}

		/// <summary>
		/// The shape's centre, expressed as a world offset from its transform's own position.
		/// </summary>
		/// <remarks>
		/// The transform is already at the end of the segment, so the sweep cannot read the centre
		/// off it directly — it needs the offset to re-apply at the start position.
		/// </remarks>
		public static Vector3 CenterOffset(Collider shape, Transform t)
		{
			switch (shape)
			{
				case SphereCollider sphere:
					return t.TransformPoint(sphere.center) - t.position;
				case CapsuleCollider capsule:
					return t.TransformPoint(capsule.center) - t.position;
				case BoxCollider box:
					return t.TransformPoint(box.center) - t.position;
				default:
					return Vector3.zero;
			}
		}

		/// <summary>
		/// A sphere collider's world radius, scaled the way Unity scales one: by the largest
		/// component of the lossy scale, so a non-uniformly scaled sphere stays a sphere.
		/// </summary>
		public static float WorldRadius(SphereCollider sphere, Transform t)
		{
			Vector3 scale = Abs(t.lossyScale);
			return sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
		}

		/// <summary>How far the shape a sweep uses reaches from its own centre, however it is turned: nothing for a ray.</summary>
		internal static float ShapeReach(Collider shape, Transform t)
		{
			switch (shape)
			{
				case SphereCollider sphere:
					return WorldRadius(sphere, t);
				case CapsuleCollider capsule:
					ResolveCapsule(capsule, t, Vector3.zero, out Vector3 point0, out _, out float radius);
					return point0.magnitude + radius;
				case BoxCollider box:
					return WorldHalfExtents(box, t).magnitude;
				default:
					return 0f;
			}
		}

		/// <summary>A box collider's world half extents.</summary>
		public static Vector3 WorldHalfExtents(BoxCollider box, Transform t)
		{
			return Vector3.Scale(box.size * 0.5f, Abs(t.lossyScale));
		}

		/// <summary>
		/// The two sphere centres and the radius that describe a capsule collider in world space,
		/// centred on <paramref name="center"/>.
		/// </summary>
		/// <remarks>
		/// Radius scales by the larger of the two axes across the capsule and height by the axis
		/// along it, which is what Unity does; and the height is floored at a full diameter, because
		/// a capsule authored shorter than that is a sphere and a negative half-segment would put the
		/// two centres the wrong way round.
		/// </remarks>
		public static void ResolveCapsule(
			CapsuleCollider capsule, Transform t, Vector3 center,
			out Vector3 point0, out Vector3 point1, out float radius)
		{
			Vector3 scale = Abs(t.lossyScale);
			Vector3 axis;
			float radiusScale;
			float heightScale;

			switch (capsule.direction)
			{
				case 0:
					axis = t.right;
					radiusScale = Mathf.Max(scale.y, scale.z);
					heightScale = scale.x;
					break;
				case 1:
					axis = t.up;
					radiusScale = Mathf.Max(scale.x, scale.z);
					heightScale = scale.y;
					break;
				default:
					axis = t.forward;
					radiusScale = Mathf.Max(scale.x, scale.y);
					heightScale = scale.z;
					break;
			}

			radius = capsule.radius * radiusScale;
			float height = Mathf.Max(capsule.height * heightScale, radius * 2f);
			float halfSegment = height * 0.5f - radius;

			point0 = center + axis * halfSegment;
			point1 = center - axis * halfSegment;
		}

		private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
	}
}
