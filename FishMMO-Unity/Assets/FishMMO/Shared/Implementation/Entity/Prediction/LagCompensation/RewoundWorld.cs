using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// One scene copy's side of <see cref="RewoundBodies"/>: the stand-ins of its queries, who they stand for, and the view of
	/// the past open over it. Every copy has its own, so one copy's query neither waits for nor sees another's.
	/// </summary>
	/// <remarks>
	/// Worked by one thread at a time (<see cref="SceneCopy"/>). One query at a time within a copy: placing starts the next
	/// one. What may run on a worker is decided by what a method calls: everything that places, asks or poses a body is an
	/// engine call, and needs the main thread.
	/// </remarks>
	internal sealed class RewoundWorld : IDisposable
	{
		/// <summary>Added to every reach compared, metres: above any rounding in the comparisons.</summary>
		private const float Margin = 0.05f;

		private StandInRoom room;
		/// <summary>Who each of the first stand-ins is, for the query placed last.</summary>
		private readonly List<CharacterPositionHistory> placed = new List<CharacterPositionHistory>(16);
		/// <summary>The characters whose transforms are posed in the past now (<see cref="Pose"/>).</summary>
		private readonly List<CharacterPositionHistory> posed = new List<CharacterPositionHistory>(8);

		private LagCompensationRegistry.RecordedGrid queryGrid;
		private RewindTarget queryTarget;
		private Transform queryExclude;
		/// <summary>The caster of the query, when its own stand-in speaks for it (<see cref="PlaceCaster"/>); else null.</summary>
		private CharacterPositionHistory casterBody;
		private Vector3 queryCenter;
		private float queryReach;

		private long queries, placements, declined;

		/// <summary>
		/// The step an ability object's query sweeps, while <see cref="TryPlaceForSweep"/> places for it: the line its shape's centre
		/// travels and how far the shape reaches from that line. <see cref="sweepMode"/> is All at every other time.
		/// </summary>
		private SweepStandInMode sweepMode;
		private Vector3 sweepStart, sweepEnd;
		private float sweepReach;

		/// <summary>With <see cref="SweepStandInMode.Check"/>: the stand-ins of the query placed last that the swept shape could not meet.</summary>
		private readonly List<int> farStandIns = new List<int>(8);
		private long farChecked, farMet;

		private RaycastHit[] rayBuffer = new RaycastHit[32];
		private Collider[] overlapBuffer = new Collider[32];
		private Collider[] liveBuffer = new Collider[256];

		private bool viewOpen;
		private Scene viewScene;
		private RewindTarget viewTarget;
		private ICharacter viewExclude;
		private LagCompensationRegistry.RecordedGrid viewGrid;

		public RewoundWorld() => RewoundBodies.Join(this);

		/// <inheritdoc cref="RewoundBodies.Queries"/>
		public long Queries => queries;
		/// <inheritdoc cref="RewoundBodies.Queries"/>
		public long Placements => placements;
		/// <inheritdoc cref="RewoundBodies.Queries"/>
		public long Declined => declined;

		/// <inheritdoc cref="RewoundBodies.SweepStandInsChecked"/>
		public long FarChecked => farChecked;

		/// <inheritdoc cref="RewoundBodies.SweepStandInsWrong"/>
		public long FarMet => farMet;

		/// <inheritdoc cref="RewoundBodies.Physics"/>
		public PhysicsScene Physics => room != null ? room.Physics : default;

		/// <inheritdoc cref="RewoundBodies.Count"/>
		public int Count => placed.Count;

		/// <summary>The copy is gone: its stand-ins' room goes to the next copy that needs one.</summary>
		public void Dispose()
		{
			StandInRoom left = Reset();
			casterHistories.Clear();
			RewoundBodies.Leave(this, left);
		}

		/// <summary>Forgets the query, the view and the room, without putting anybody back (nothing of them is left to read).</summary>
		internal StandInRoom Reset()
		{
			StandInRoom left = room;
			room = null;
			placed.Clear();
			posed.Clear();
			farStandIns.Clear();
			queryGrid = null;
			queryExclude = null;
			casterBody = null;
			viewOpen = false;
			viewScene = default;
			viewExclude = null;
			viewGrid = null;
			return left;
		}

		/// <summary>
		/// Makes the room for the stand-ins now rather than at the first query. False where none can be made. Main thread only.
		/// </summary>
		public bool Prepare()
		{
			if (room != null && room.IsLoaded)
			{
				return true;
			}
			room = RewoundBodies.TakeRoom();
			return room != null;
		}

		/// <summary>Candidates a query passed on their recorded capsule alone, without asking the engine about them.</summary>
		public long PassedFar => passedFar;
		private long passedFar;

		/// <summary>
		/// The stand-ins of a query round a centre, or (with <paramref name="rayLength"/> above zero) along a ray from it
		/// (<see cref="RewoundBodies.TryPlace"/>).
		/// </summary>
		public bool TryPlace(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 center, float radius, float rewindRadius,
			Vector3 rayDirection = default, float rayLength = 0f)
		{
			placed.Clear();
			farStandIns.Clear();
			queryGrid = null;
			casterBody = null;
			if (viewOpen)
			{
				// As a rewind inside a rewind: the outer one is the world everything in it sees.
				target = viewTarget;
				exclude = viewExclude;
				rewindRadius = float.PositiveInfinity;
			}
			if (!RewoundBodies.Enabled || LagCompensationRegistry.ScopeOpen || !Prepare())
			{
				declined++;
				return false;
			}
			LagCompensationRegistry.RecordedGrid grid = viewOpen && liveScene != viewScene ? null : LagCompensationRegistry.GridOf(liveScene);
			queryGrid = grid;
			queryTarget = target;
			queryExclude = exclude?.Transform;
			queryCenter = center;
			queryReach = rewindRadius + LagCompensationRegistry.RewindReach;
			long partStart = CombatPartClock.Start();
			PlaceCaster(liveScene, radius, rayDirection, rayLength);
			CombatPartClock.Stop(CombatPartClock.Part.PlaceCaster, partStart);
			if (grid == null)
			{
				// Nothing recorded: the rewind would have moved nobody.
				queries++;
				placements += placed.Count;
				return true;
			}
			// The search, moves included (PlaceMove is those alone); a ray's apart.
			long searchStart = CombatPartClock.Start();
			grid.EnsureReaches();
			bool alongRay = rayLength > 0f;
			/* Whoever the ray or the swept line passes by is told from the recording alone, before anything is asked of its
			 * collider: most of a crowd's candidates, and five engine calls each. It is rewound away from the live scene all the
			 * same, and one no stand-in can speak for (a trigger) declines nothing from out there: a line that cannot meet it
			 * gets the same answer whichever way it is rewound. */
			bool passesFar = alongRay || sweepMode == SweepStandInMode.MeetOnly;
			Vector3 lineStart = alongRay ? center : sweepStart;
			Vector3 lineEnd = alongRay ? center + rayDirection * rayLength : sweepEnd;
			float lineReach = (alongRay ? 0f : Mathf.Abs(sweepReach)) + RaySlack;
			for (int i = 0; i < grid.Count; i++)
			{
				if (alongRay)
				{
					if ((i = grid.NextTouchedByRay(i, center, rayDirection, rayLength, Margin)) >= grid.Count)
					{
						break;
					}
				}
				else if ((i = grid.NextTouched(i, center, radius + Margin)) >= grid.Count)
				{
					break;
				}
				CharacterPositionHistory history = grid.HistoryAt(i);
				long candidateStart = CombatPartClock.Start();
				bool rewinds = Rewinds(history, grid.PositionAt(i), out CharacterPositionHistory.Snapshot snapshot);
				CombatPartClock.Stop(CombatPartClock.Part.PlaceCandidate, candidateStart);
				if (!rewinds)
				{
					continue;
				}
				if (passesFar && history.TryGetCapsuleAt(snapshot, out Vector3 end0, out Vector3 end1, out float bodyRadius))
				{
					float near = lineReach + Mathf.Abs(bodyRadius);
					// This way round, so that a pose that is not a number counts as near.
					if (SegmentDistanceSquared(lineStart, lineEnd, end0, end1) > near * near)
					{
						passedFar++;
						continue;
					}
				}
				CapsuleCollider capsule = history.SoleCapsule;
				// A trigger is found by some queries and not by others: the rewind knows which.
				if (!RewoundBodies.StandsIn(capsule))
				{
					placed.Clear();
					casterBody = null;
					declined++;
					return false;
				}
				if (capsule == null || !capsule.enabled || !capsule.gameObject.activeInHierarchy)
				{
					// Not there for a query, then or now.
					continue;
				}
				long moveStart = CombatPartClock.Start();
				// A ray meets only the stand-ins on its line: the rest are rewound away from the live scene all the same
				// (IsRewoundAway asks Rewinds, not this list), and a stand-in left unplaced is one BodyOf never answers for.
				// A swept step likewise, when it is asked to (TryPlaceForSweep).
				bool placedHere = true;
				if (alongRay)
				{
					placedHere = PlaceIfOnRay(placed.Count, capsule, snapshot.Position, snapshot.Rotation, center, rayDirection, rayLength);
				}
				else if (sweepMode != SweepStandInMode.All)
				{
					placedHere = PlaceForSweep(placed.Count, capsule, snapshot.Position, snapshot.Rotation);
				}
				else
				{
					Place(placed.Count, capsule, snapshot.Position, snapshot.Rotation);
				}
				CombatPartClock.Stop(CombatPartClock.Part.PlaceMove, moveStart);
				if (placedHere)
				{
					placed.Add(history);
				}
			}
			CombatPartClock.Stop(alongRay ? CombatPartClock.Part.PlaceRaySearch : CombatPartClock.Part.PlaceSearch, searchStart);
			queries++;
			placements += placed.Count;
			return true;
		}

		/// <summary>
		/// <see cref="TryPlace"/> for an ability object's swept step: the shape's centre travels from <paramref name="sweepFrom"/> to
		/// <paramref name="sweepTo"/> and reaches <paramref name="shapeReach"/> from that line however it is turned. With
		/// <see cref="SweepStandInMode.MeetOnly"/> a stand-in the shape cannot meet where it is put is not placed
		/// (<see cref="SweepMayMeet"/>); everyone else is placed as by <see cref="TryPlace"/>, and who is rewound away is unchanged.
		/// </summary>
		/// <remarks>
		/// <b>The same hits.</b> A stand-in the shape cannot meet is hit by neither of the step's queries of the stand-ins, so leaving
		/// it out changes no answer; it is left where an earlier query put it, where <see cref="BodyOf"/> answers for nobody, as
		/// a ray's are. The characters a query hits are told apart by their own identities when ordered, never by the order
		/// the engine listed them in, so the stand-ins left where they were cannot reorder anything either.
		/// </remarks>
		public bool TryPlaceForSweep(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 center, float radius, float rewindRadius,
			Vector3 sweepFrom, Vector3 sweepTo, float shapeReach, SweepStandInMode mode)
		{
			sweepMode = mode;
			sweepStart = sweepFrom;
			sweepEnd = sweepTo;
			sweepReach = shapeReach;
			try
			{
				return TryPlace(liveScene, target, exclude, center, radius, rewindRadius);
			}
			finally
			{
				sweepMode = SweepStandInMode.All;
			}
		}

		/// <summary>
		/// Whether nobody's past comes near a small query, worked out from the recorded poses alone: nobody is placed and no
		/// physics is asked. Never true when a stand-in <see cref="TryPlace"/> would place for anyone but the caster could touch
		/// the query. False also whenever <see cref="TryPlace"/> might decline: its rewind moves colliders, which the rest of the
		/// tick sees. After a true answer <see cref="IsRewoundAway"/> speaks for this query.
		/// </summary>
		/// <remarks>
		/// <b>A body already hit is no exception.</b> A hit on its stand-in counts for nothing, but the query that meets it still
		/// poses the character in the past and puts it back (<see cref="Pose"/>): two writes to its transform, which the next
		/// physics sync takes up again and which are exact only for a body with no parent. A step that passed over it would leave
		/// them out.
		/// </remarks>
		/// <param name="from">One end of the line the query's shape travels.</param>
		/// <param name="to">The other end.</param>
		/// <param name="reach">How far the shape reaches from that line, with room for rounding.</param>
		public bool PastIsClear(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 center, float radius, float rewindRadius,
			Vector3 from, Vector3 to, float reach)
		{
			if (viewOpen || !RewoundBodies.Enabled || LagCompensationRegistry.ScopeOpen || !Prepare())
			{
				return false;
			}
			placed.Clear();
			casterBody = null;
			LagCompensationRegistry.RecordedGrid grid = LagCompensationRegistry.GridOf(liveScene);
			queryGrid = grid;
			queryTarget = target;
			queryExclude = exclude?.Transform;
			queryCenter = center;
			queryReach = rewindRadius + LagCompensationRegistry.RewindReach;
			if (grid == null)
			{
				return true;
			}
			grid.EnsureReaches();
			if (!grid.EveryBodyStandsIn)
			{
				return false;
			}
			// The bodies TryPlace would look at, by the same test.
			for (int i = grid.NextTouched(0, center, radius + Margin); i < grid.Count; i = grid.NextTouched(i + 1, center, radius + Margin))
			{
				CharacterPositionHistory history = grid.HistoryAt(i);
				if (ReferenceEquals(history.Body, queryExclude) || !history.TryResolve(target, out CharacterPositionHistory.Snapshot then))
				{
					continue;
				}
				if (history.TryGetCapsuleAt(then, out Vector3 end0, out Vector3 end1, out float bodyRadius))
				{
					float near = reach + bodyRadius;
					// The other way round, so that a pose that is not a number counts as near.
					if (SegmentDistanceSquared(from, to, end0, end1) > near * near)
					{
						continue;
					}
				}
				return false;
			}
			return true;
		}

		/// <summary>The square of the least distance between two line segments, either of which may be a point.</summary>
		internal static float SegmentDistanceSquared(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
		{
			Vector3 alongA = a1 - a0, alongB = b1 - b0, between = a0 - b0;
			float lengthA = Vector3.Dot(alongA, alongA), lengthB = Vector3.Dot(alongB, alongB);
			float offsetB = Vector3.Dot(alongB, between);
			float s, t;
			if (lengthA <= 1e-9f)
			{
				s = 0f;
				t = lengthB <= 1e-9f ? 0f : Mathf.Clamp01(offsetB / lengthB);
			}
			else
			{
				float offsetA = Vector3.Dot(alongA, between);
				if (lengthB <= 1e-9f)
				{
					t = 0f;
					s = Mathf.Clamp01(-offsetA / lengthA);
				}
				else
				{
					float both = Vector3.Dot(alongA, alongB);
					float apart = lengthA * lengthB - both * both;
					// As good as parallel: any point of one will do.
					s = apart > 1e-6f * lengthA * lengthB ? Mathf.Clamp01((both * offsetB - offsetA * lengthB) / apart) : 0f;
					t = (both * s + offsetB) / lengthB;
					if (t < 0f)
					{
						t = 0f;
						s = Mathf.Clamp01(-offsetA / lengthA);
					}
					else if (t > 1f)
					{
						t = 1f;
						s = Mathf.Clamp01((both - offsetA) / lengthA);
					}
				}
			}
			return (between + alongA * s - alongB * t).sqrMagnitude;
		}

		/// <summary>
		/// The caster's stand-in, at the pose it has now: its motor stepped earlier in this tick and its collider follows only at
		/// the next sync. One that is not a single capsule, or not in this scene, is left to the live scene.
		/// </summary>
		private void PlaceCaster(Scene liveScene, float radius, Vector3 rayDirection, float rayLength)
		{
			if (queryExclude == null || !TryGetHistory(queryExclude, out CharacterPositionHistory history))
			{
				return;
			}
			CapsuleCollider capsule = history.SoleCapsule;
			if (capsule == null || capsule.isTrigger || queryExclude.gameObject.scene != liveScene)
			{
				return;
			}
			casterBody = history;
			if (!capsule.enabled || !capsule.gameObject.activeInHierarchy)
			{
				return;
			}
			queryExclude.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
			Vector3 nearest = queryCenter;
			if (rayLength > 0f)
			{
				nearest += rayDirection * Mathf.Clamp(Vector3.Dot(position - queryCenter, rayDirection), 0f, rayLength);
			}
			float reach = radius + history.BodyReach() + Margin;
			if ((position - nearest).sqrMagnitude <= reach * reach)
			{
				// A swept step's own test as well, when it is asked to (TryPlaceForSweep): the caster is a body like any other there.
				if (sweepMode != SweepStandInMode.All && rayLength <= 0f)
				{
					if (PlaceForSweep(placed.Count, capsule, position, rotation))
					{
						placed.Add(history);
					}
					return;
				}
				Place(placed.Count, capsule, position, rotation);
				placed.Add(history);
			}
		}

		/// <summary>The history on each caster's object once found: a component search per query, and it stays where it is.</summary>
		private readonly Dictionary<Transform, CharacterPositionHistory> casterHistories =
			new Dictionary<Transform, CharacterPositionHistory>(FishMMO.Core.KeyComparers.For<Transform>());
		private const int CasterHistoryLimit = 8192;

		/// <summary>Forgets a caster being destroyed (<see cref="RewoundBodies.Forget"/>).</summary>
		public void Forget(Transform caster) => casterHistories.Remove(caster);

		/// <summary>Casters remembered.</summary>
		public int RememberedCasters => casterHistories.Count;

		internal bool TryGetHistory(Transform caster, out CharacterPositionHistory history)
		{
			if (casterHistories.TryGetValue(caster, out history) && history != null)
			{
				return true;
			}
			if (!caster.TryGetComponent(out history))
			{
				return false;
			}
			// Cleared whole when it grows large, which also drops the casters that are gone.
			if (casterHistories.Count >= CasterHistoryLimit)
			{
				casterHistories.Clear();
			}
			casterHistories[caster] = history;
			history.RememberedAsCaster = true;
			return true;
		}

		/// <inheritdoc cref="RewoundBodies.TryPlaceAlongRay"/>
		public bool TryPlaceAlongRay(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 origin, Vector3 direction, float distance)
		{
			Vector3 heading = direction.normalized;
			if (heading == Vector3.zero || !(distance > 0f))
			{
				placed.Clear();
				queryGrid = null;
				casterBody = null;
				return false;
			}
			return TryPlace(liveScene, target, exclude, origin, 0f, float.PositiveInfinity, heading, distance);
		}

		/// <summary>The first thing a ray meets in the world <see cref="TryPlaceAlongRay"/> placed.</summary>
		public bool Raycast(PhysicsScene live, Vector3 origin, Vector3 direction, float distance, int mask, out Collider collider, out Vector3 point, out float along)
		{
			collider = null;
			point = default;
			along = float.PositiveInfinity;
			int count = CastAll(live, origin, direction, distance, mask, QueryTriggerInteraction.UseGlobal);
			for (int i = 0; i < count; i++)
			{
				if (rayBuffer[i].distance < along && !IsRewoundAway(rayBuffer[i].collider))
				{
					collider = rayBuffer[i].collider;
					point = rayBuffer[i].point;
					along = rayBuffer[i].distance;
				}
			}
			count = placed.Count > 0 ? CastAll(room.Physics, origin, direction, distance, mask, QueryTriggerInteraction.UseGlobal) : 0;
			for (int i = 0; i < count; i++)
			{
				Collider body = rayBuffer[i].distance < along ? BodyOf(rayBuffer[i].collider, out _) : null;
				if (body != null)
				{
					collider = body;
					point = rayBuffer[i].point;
					along = rayBuffer[i].distance;
				}
			}
			return !ReferenceEquals(collider, null);
		}

		private int CastAll(PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
			=> CastAll(ref rayBuffer, physics, origin, direction, distance, mask, triggers);

		/// <summary>Everything on a ray, into a buffer that grows until it holds it all.</summary>
		internal static int CastAll(ref RaycastHit[] buffer, PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
		{
			int count;
			do
			{
				count = physics.Raycast(origin, direction, buffer, distance, mask, triggers);
			}
			while (TargetOrdering.TryGrowQueryBuffer(ref buffer, count));
			return count;
		}

		/// <summary>Opens the world at <paramref name="target"/> over this copy (<see cref="RewoundBodies.OpenView"/>). False when it cannot.</summary>
		public bool TryOpenView(Scene scene, RewindTarget target, ICharacter exclude)
		{
			LagCompensationRegistry.RecordedGrid grid = LagCompensationRegistry.GridOf(scene);
			if (grid != null)
			{
				grid.EnsureReaches();
			}
			if (!RewoundBodies.Enabled || !Prepare() || (grid != null && !grid.EveryBodyStandsIn))
			{
				declined++;
				return false;
			}
			viewOpen = true;
			viewScene = scene;
			viewTarget = target;
			viewExclude = exclude;
			viewGrid = grid;
			return true;
		}

		/// <summary>Closes the view and puts back everyone posed in the past.</summary>
		public void CloseView()
		{
			viewOpen = false;
			viewScene = default;
			viewExclude = null;
			viewGrid = null;
			Unpose();
		}

		/// <inheritdoc cref="RewoundBodies.PoseInView"/>
		public void PoseInView(GameObject target)
		{
			if (!viewOpen || viewGrid == null || target == null)
			{
				return;
			}
			CharacterPositionHistory history = target.GetComponentInParent<CharacterPositionHistory>(true);
			if (history != null && viewGrid.IndexOf(history) >= 0)
			{
				PoseAt(history, viewTarget, viewExclude?.Transform);
			}
		}

		/// <summary><see cref="RewoundBodies.OverlapSphere"/> in the open view.</summary>
		public int OverlapSphere(Scene scene, PhysicsScene physics, Vector3 center, float radius, Collider[] results, int mask, QueryTriggerInteraction triggers)
		{
			if (!viewOpen || !TryPlace(scene, viewTarget, viewExclude, center, radius, float.PositiveInfinity))
			{
				return physics.OverlapSphere(center, radius, results, mask, triggers);
			}
			/* Into a buffer with no limit of its own. The callers' stops growing at MaximumQueryBufferSize, and what
			 * the live scene fills it with there includes everybody who is about to be taken out again. */
			int live;
			while ((live = physics.OverlapSphere(center, radius, liveBuffer, mask, triggers)) >= liveBuffer.Length)
			{
				liveBuffer = new Collider[liveBuffer.Length * 2];
			}
			int staying = 0;
			for (int i = 0; i < live; i++)
			{
				if (!IsRewoundAway(liveBuffer[i]))
				{
					liveBuffer[staying++] = liveBuffer[i];
				}
			}
			if (overlapBuffer.Length < room.StandIns.Count)
			{
				// One collider each: never full.
				overlapBuffer = new Collider[room.StandIns.Count * 2];
			}
			int kept = 0;
			int count = placed.Count > 0 ? room.Physics.OverlapSphere(center, radius, overlapBuffer, mask, triggers) : 0;
			for (int i = 0; i < count; i++)
			{
				Collider body = BodyOf(overlapBuffer[i], out CharacterPositionHistory history);
				if (body == null)
				{
					continue;
				}
				if (kept == results.Length)
				{
					return kept;
				}
				Pose(history);
				results[kept++] = body;
			}
			for (int i = 0; i < staying && kept < results.Length; i++)
			{
				results[kept++] = liveBuffer[i];
			}
			return kept;
		}

		/// <summary>Everything on a ray in the open view, unordered; a full <paramref name="results"/> may have left some out.</summary>
		public int Raycast(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, SceneRayHit[] results, float distance, int mask, QueryTriggerInteraction triggers)
		{
			bool past = viewOpen && TryPlaceAlongRay(scene, viewTarget, viewExclude, origin, direction, distance);
			int kept = 0;
			int count = CastAll(physics, origin, direction, distance, mask, triggers);
			for (int i = 0; i < count; i++)
			{
				Collider collider = rayBuffer[i].collider;
				if (past && IsRewoundAway(collider))
				{
					continue;
				}
				if (kept == results.Length)
				{
					return kept;
				}
				results[kept++] = new SceneRayHit(collider, in rayBuffer[i]);
			}
			if (!past || placed.Count == 0)
			{
				return kept;
			}
			count = CastAll(room.Physics, origin, direction, distance, mask, triggers);
			for (int i = 0; i < count; i++)
			{
				Collider body = BodyOf(rayBuffer[i].collider, out CharacterPositionHistory history);
				if (body == null)
				{
					continue;
				}
				if (kept == results.Length)
				{
					return kept;
				}
				Pose(history);
				results[kept++] = new SceneRayHit(body, in rayBuffer[i]);
			}
			return kept;
		}

		/// <summary><see cref="RewoundBodies.IsBlocked"/> in the open view.</summary>
		public bool IsBlocked(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
		{
			if (!viewOpen || !TryPlaceAlongRay(scene, viewTarget, viewExclude, origin, direction, distance))
			{
				return physics.Raycast(origin, direction, out _, distance, mask, triggers);
			}
			int count = CastAll(physics, origin, direction, distance, mask, triggers);
			for (int i = 0; i < count; i++)
			{
				if (!IsRewoundAway(rayBuffer[i].collider))
				{
					return true;
				}
			}
			count = placed.Count > 0 ? CastAll(room.Physics, origin, direction, distance, mask, triggers) : 0;
			for (int i = 0; i < count; i++)
			{
				if (BodyOf(rayBuffer[i].collider, out _) != null)
				{
					return true;
				}
			}
			return false;
		}

		/// <inheritdoc cref="RewoundBodies.BoundsOf"/>
		public Bounds BoundsOf(Collider body)
		{
			for (int i = 0; viewOpen && i < placed.Count; i++)
			{
				if (ReferenceEquals(placed[i].SoleCapsule, body))
				{
					return room.StandIns[i].Capsule.bounds;
				}
			}
			return body.bounds;
		}

		/// <summary>Whether the rewind would have moved <paramref name="history"/> for this query, and to where.</summary>
		private bool Rewinds(CharacterPositionHistory history, Vector3 recorded, out CharacterPositionHistory.Snapshot snapshot)
		{
			snapshot = default;
			float recordedReach = queryReach + LagCompensationRegistry.RecordedSlack;
			if ((recorded - queryCenter).sqrMagnitude > recordedReach * recordedReach || history == null)
			{
				return false;
			}
			Transform body = history.Body;
			if (ReferenceEquals(body, queryExclude))
			{
				return false;
			}
			// Recorded further inside than a body can have moved since: it is within reach wherever it stands, and is not asked.
			float surelyWithin = queryReach - LagCompensationRegistry.RecordedSlack;
			bool within = surelyWithin > 0f && (recorded - queryCenter).sqrMagnitude <= surelyWithin * surelyWithin ||
				(body.position - queryCenter).sqrMagnitude <= queryReach * queryReach;
			return within && history.TryResolve(queryTarget, out snapshot);
		}

		/// <inheritdoc cref="RewoundBodies.IsRewoundAway"/>
		public bool IsRewoundAway(Collider live)
		{
			if ((queryGrid == null && casterBody is null) || live == null)
			{
				return false;
			}
			CharacterPositionHistory history = live.GetComponentInParent<CharacterPositionHistory>();
			if (history == null)
			{
				return false;
			}
			if (ReferenceEquals(history, casterBody))
			{
				return true;
			}
			int index = queryGrid == null ? -1 : queryGrid.IndexOf(history);
			return index >= 0 && Rewinds(history, queryGrid.PositionAt(index), out _);
		}

		/// <inheritdoc cref="RewoundBodies.BodyOf"/>
		public Collider BodyOf(Collider standIn, out CharacterPositionHistory history)
		{
			List<StandInRoom.StandIn> standIns = placed.Count > 0 ? room.StandIns : null;
			for (int i = 0; i < placed.Count; i++)
			{
				if (ReferenceEquals(standIns[i].Capsule, standIn))
				{
					history = placed[i];
					if (farStandIns.Count > 0 && farStandIns.Contains(i))
					{
						NoteFarMet(history);
					}
					return history.SoleCapsule;
				}
			}
			history = null;
			return null;
		}

		/// <summary>Checking: a query met a stand-in its swept shape could not meet by <see cref="SweepMayMeet"/>. The hit stands.</summary>
		private void NoteFarMet(CharacterPositionHistory history)
		{
			if (++farMet > 10)
			{
				// Counted from here on: ten say what is wrong, and a wrong test would fill the log.
				return;
			}
			FishMMO.Logging.Log.Error("RewoundBodies",
				$"A swept step met the stand-in of '{(history != null ? history.name : "?")}', which the test of who it can meet left out: {sweepStart:F4} to {sweepEnd:F4}, reach {sweepReach:F4}.");
		}

		/// <inheritdoc cref="RewoundBodies.Pose"/>
		public void Pose(CharacterPositionHistory history) => PoseAt(history, queryTarget, queryExclude);

		private void PoseAt(CharacterPositionHistory history, RewindTarget target, Transform exclude)
		{
			if (history.transform != exclude && history.Rewind(target))
			{
				posed.Add(history);
			}
		}

		/// <inheritdoc cref="RewoundBodies.Unpose"/>
		public void Unpose()
		{
			if (viewOpen)
			{
				return;
			}
			for (int i = 0; i < posed.Count; i++)
			{
				// Each on its own: one that cannot be put back must not leave the rest in the past.
				try
				{
					if (posed[i] != null)
					{
						posed[i].Restore();
					}
				}
				catch (System.Exception ex)
				{
					FishMMO.Logging.Log.Error("RewoundBodies", $"Failed to restore a posed character; it may be left displaced. {ex}");
				}
			}
			posed.Clear();
		}

		private void Place(int index, CapsuleCollider source, Vector3 position, Quaternion rotation)
		{
			Vector3 scale = RewoundBodies.ScaleOf(source.transform);
			RewoundBodies.CapsuleInWorld(source, scale, out Vector3 center, out float radius, out float height);
			PlaceShape(index, source, position, rotation, center, radius, height);
		}

		/// <summary>
		/// <see cref="Place"/> for a ray's query, when the stand-in can meet the ray: false, and nothing moved, when its capsule
		/// lies further from the ray than <see cref="RayMayMeet"/> allows. Its size is read as <see cref="Place"/> reads it.
		/// </summary>
		private bool PlaceIfOnRay(int index, CapsuleCollider source, Vector3 position, Quaternion rotation,
			Vector3 origin, Vector3 direction, float length)
		{
			Vector3 scale = RewoundBodies.ScaleOf(source.transform);
			RewoundBodies.CapsuleInWorld(source, scale, out Vector3 center, out float radius, out float height);
			if (!RayMayMeet(position, rotation, center, radius, height, source.direction, origin, direction, length))
			{
				return false;
			}
			PlaceShape(index, source, position, rotation, center, radius, height);
			return true;
		}

		/// <summary>
		/// <see cref="Place"/> for a swept step's query (<see cref="TryPlaceForSweep"/>): with <see cref="SweepStandInMode.MeetOnly"/>,
		/// false and nothing moved when the step's shape cannot meet the stand-in (<see cref="SweepMayMeet"/>); with
		/// <see cref="SweepStandInMode.Check"/> it is placed all the same and noted, for <see cref="BodyOf"/> to count a meeting.
		/// Its size is read as <see cref="Place"/> reads it.
		/// </summary>
		private bool PlaceForSweep(int index, CapsuleCollider source, Vector3 position, Quaternion rotation)
		{
			Vector3 scale = RewoundBodies.ScaleOf(source.transform);
			RewoundBodies.CapsuleInWorld(source, scale, out Vector3 center, out float radius, out float height);
			if (!SweepMayMeet(position, rotation, center, radius, height, source.direction, sweepStart, sweepEnd, sweepReach))
			{
				if (sweepMode == SweepStandInMode.MeetOnly)
				{
					return false;
				}
				farStandIns.Add(index);
				farChecked++;
			}
			PlaceShape(index, source, position, rotation, center, radius, height);
			return true;
		}

		/// <summary>
		/// False only when a capsule stand-in placed at <paramref name="position"/>, <paramref name="rotation"/> with the given
		/// shape (center, radius and height as <see cref="RewoundBodies.CapsuleInWorld"/> gives them) lies further from the line
		/// <paramref name="from"/> to <paramref name="to"/> than its radius, <paramref name="shapeReach"/> and <see cref="RaySlack"/>:
		/// a shape that reaches no further than that from any point of the line cannot meet it. True for any number that is not one.
		/// </summary>
		internal static bool SweepMayMeet(Vector3 position, Quaternion rotation, Vector3 center, float radius, float height, int direction,
			Vector3 from, Vector3 to, float shapeReach)
		{
			Vector3 middle = position + rotation * center;
			Vector3 axis = direction == 0 ? Vector3.right : direction == 1 ? Vector3.up : Vector3.forward;
			Vector3 half = rotation * axis * Mathf.Max(0f, height * 0.5f - radius);
			float reach = Mathf.Abs(radius) + Mathf.Abs(shapeReach) + RaySlack;
			float apart = SegmentDistanceSquared(from, to, middle - half, middle + half);
			// The other way round, so that a distance or reach that is not a number counts as near.
			return !(apart > reach * reach);
		}

		/// <summary>Slack on the test of <see cref="RayMayMeet"/>, metres: far above the rounding of either test along any ray.</summary>
		internal const float RaySlack = 0.25f;

		/// <summary>
		/// False only when a capsule stand-in placed at <paramref name="position"/>, <paramref name="rotation"/> with the given
		/// shape (center, radius and height as <see cref="RewoundBodies.CapsuleInWorld"/> gives them) lies further from the ray
		/// than its radius and <see cref="RaySlack"/>: a ray there cannot meet it. True for any number that is not one.
		/// </summary>
		internal static bool RayMayMeet(Vector3 position, Quaternion rotation, Vector3 center, float radius, float height, int direction,
			Vector3 origin, Vector3 rayDirection, float length)
		{
			Vector3 middle = position + rotation * center;
			Vector3 axis = direction == 0 ? Vector3.right : direction == 1 ? Vector3.up : Vector3.forward;
			Vector3 half = rotation * axis * Mathf.Max(0f, height * 0.5f - radius);
			float reach = Mathf.Abs(radius) + RaySlack;
			float apart = SegmentDistanceSquared(origin, origin + rayDirection * length, middle - half, middle + half);
			// The other way round, so that a distance or reach that is not a number counts as near.
			return !(apart > reach * reach);
		}

		private void PlaceShape(int index, CapsuleCollider source, Vector3 position, Quaternion rotation, Vector3 center, float radius, float height)
		{
			List<StandInRoom.StandIn> standIns = room.StandIns;
			if (index == standIns.Count)
			{
				standIns.Add(room.Make());
			}
			StandInRoom.StandIn standIn = standIns[index];
			int layer = source.gameObject.layer;
			int direction = source.direction;
			if (standIn.Layer != layer || standIn.Radius != radius || standIn.Height != height || standIn.Center != center || standIn.Direction != direction)
			{
				standIn.Object.layer = layer;
				standIn.Capsule.direction = direction;
				standIn.Capsule.radius = radius;
				standIn.Capsule.height = height;
				standIn.Capsule.center = center;
				standIn.Layer = layer;
				standIn.Radius = radius;
				standIn.Height = height;
				standIn.Center = center;
				standIn.Direction = direction;
				standIns[index] = standIn;
			}
			standIn.Body.position = position;
			standIn.Body.rotation = rotation;
		}
	}

	/// <summary>
	/// A physics scene holding nothing but stand-ins (<see cref="RewoundWorld"/>). Kept when its copy unloads and given to the
	/// next: scenes are never made and unloaded with the copies' coming and going, and there are never more than copies at once.
	/// </summary>
	internal sealed class StandInRoom
	{
		internal struct StandIn
		{
			public GameObject Object;
			public Rigidbody Body;
			public CapsuleCollider Capsule;
			public int Layer;
			public Vector3 Center;
			public float Radius;
			public float Height;
			public int Direction;
		}

		public readonly Scene Scene;
		public readonly PhysicsScene Physics;
		public readonly List<StandIn> StandIns = new List<StandIn>(16);

		/// <summary>True for a scene handed in by a test, which is not this code's to unload.</summary>
		public readonly bool Given;

		public StandInRoom(Scene scene, bool given)
		{
			Scene = scene;
			Physics = scene.GetPhysicsScene();
			Given = given;
		}

		public bool IsLoaded => Scene.IsValid() && Scene.isLoaded;

		public StandIn Make()
		{
			// No DontSave: that would keep it after play mode, without the physics scene its collider is in, and the editor
			// crashes on closing.
			var go = new GameObject("StandIn");
			SceneManager.MoveGameObjectToScene(go, Scene);
			var body = go.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.useGravity = false;
			body.interpolation = RigidbodyInterpolation.None;
			return new StandIn { Object = go, Body = body, Capsule = go.AddComponent<CapsuleCollider>(), Layer = -1 };
		}
	}
}
