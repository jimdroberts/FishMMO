using System.Collections.Generic;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Stand-in bodies for a small lag-compensated query: capsules placed where the characters near it WERE, in a physics
	/// scene of their own, so the query reads the past without anybody being moved in the live one.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> <see cref="LagCompensationRegistry.Rewind(Scene, RewindTarget, ICharacter, Vector3, float)"/> moves the
	/// characters' transforms, and a moved transform reaches a query only through <c>Physics.SyncTransforms</c>, which
	/// looks over every transform of every scene in the process. A projectile's step did that twice, to test a path
	/// a few decimetres long: in a fight it was about half of the server's main thread.
	/// </para>
	/// <para>
	/// <b>The same answer.</b> A character here is one capsule on its root. Its stand-in is the same capsule (its size in the
	/// world, its layer) at the pose <see cref="CharacterPositionHistory.TryResolve(RewindTarget, out CharacterPositionHistory.Snapshot)"/>
	/// gives, which is the pose the rewind would have put it at, asked by the same engine query. The caller asks the live
	/// scene as well and drops from it whoever the rewind would have moved (<see cref="IsRewoundAway"/>); everything else
	/// there (scenery, a character with nothing recorded) counts as it stood at the last physics sync, which the server makes
	/// every tick and moving scenery makes as it moves; the rewind's own sync is what is saved. The caster moves within the
	/// tick, before its abilities run, so it has a stand-in too: at the pose it has now. A stand-in is placed through its
	/// Rigidbody, which the next query sees without a sync (<c>KinematicPoseQueryTests</c>).
	/// </para>
	/// <para>
	/// <b>Who is placed.</b> Only those whose recorded positions can bring their body to the query: a rewound pose always lies
	/// between two recorded ones, so inside the box round all of them. The rule for who a rewind moves at all
	/// (<see cref="LagCompensationRegistry.RewindReach"/>) is kept as it was.
	/// </para>
	/// <para>
	/// <b>Two ways to ask.</b> One query: <see cref="TryPlace"/> or <see cref="TryPlaceAlongRay"/>, then its answer. A whole
	/// selection (its query, its ranking, its conditions, the selections inside those): <see cref="OpenView"/>, under which
	/// <see cref="OverlapSphere"/>, <see cref="Raycast(Scene, PhysicsScene, Vector3, Vector3, SceneRayHit[], float, int, QueryTriggerInteraction)"/>
	/// and <see cref="IsBlocked"/> answer from the past, and every character they return or a condition is asked about
	/// (<see cref="PoseInView"/>) has its transform there until the view closes.
	/// </para>
	/// <para>
	/// <b>When it declines</b> (<see cref="TryPlace"/> false) the caller rewinds as before: inside an open rewind, for a
	/// character built of anything but one capsule on its root, or where no scene can be made for the stand-ins.
	/// </para>
	/// <para>Main thread only, as every physics query here is. One query at a time: placing starts the next one.</para>
	/// </remarks>
	public static class RewoundBodies
	{
		private const string SceneName = "RewoundBodies";

		/// <summary>Added to every reach compared, metres: above any rounding in the comparisons.</summary>
		private const float Margin = 0.05f;

		private struct StandIn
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

		private static Scene scene;
		private static bool sceneGiven;
		private static PhysicsScene physicsScene;
		private static readonly List<StandIn> standIns = new List<StandIn>(16);
		/// <summary>Who each of the first stand-ins is, for the query placed last.</summary>
		private static readonly List<CharacterPositionHistory> placed = new List<CharacterPositionHistory>(16);
		/// <summary>The characters whose transforms are posed in the past now (<see cref="Pose"/>).</summary>
		private static readonly List<CharacterPositionHistory> posed = new List<CharacterPositionHistory>(8);

		private static LagCompensationRegistry.RecordedGrid queryGrid;
		private static RewindTarget queryTarget;
		private static Transform queryExclude;
		/// <summary>The caster of the query, when its own stand-in speaks for it (<see cref="PlaceCaster"/>); else null.</summary>
		private static CharacterPositionHistory casterBody;
		private static Vector3 queryCenter;
		private static float queryReach;

		/// <summary>False rewinds every query as before (tests compare the two).</summary>
		public static bool Enabled = true;

		/// <summary>Queries answered by stand-ins, stand-ins placed for them, and queries that had to rewind instead.</summary>
		public static long Queries { get; private set; }
		/// <inheritdoc cref="Queries"/>
		public static long Placements { get; private set; }
		/// <inheritdoc cref="Queries"/>
		public static long Declined { get; private set; }

		/// <summary>The stand-ins' physics, for the query placed last.</summary>
		public static PhysicsScene Physics => physicsScene;

		/// <summary>Stand-ins placed for the last query: none means nobody's past touches it, and only the live scene need be asked.</summary>
		public static int Count => placed.Count;

		/// <summary>
		/// Places stand-ins for a query within <paramref name="radius"/> of <paramref name="center"/> (the whole of its shape,
		/// everywhere it goes) against the world at <paramref name="target"/>. False when the caller must rewind instead.
		/// </summary>
		/// <param name="liveScene">The scene queried.</param>
		/// <param name="target">The moment the caster saw.</param>
		/// <param name="exclude">Not rewound: the caster, asked where it stands now.</param>
		/// <param name="center">The middle of the query.</param>
		/// <param name="radius">How far from there the query can touch anything.</param>
		/// <param name="rewindRadius">The radius the rewind this replaces was given: it decides who is rewound at all.</param>
		public static bool TryPlace(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 center, float radius, float rewindRadius)
			=> TryPlace(liveScene, target, exclude, center, radius, rewindRadius, default, 0f);

		/// <summary>The stand-ins of a query round a centre, or (with <paramref name="rayLength"/> above zero) along a ray from it.</summary>
		private static bool TryPlace(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 center, float radius, float rewindRadius,
			Vector3 rayDirection, float rayLength)
		{
			placed.Clear();
			queryGrid = null;
			casterBody = null;
			if (viewOpen)
			{
				// As a rewind inside a rewind: the outer one is the world everything in it sees.
				target = viewTarget;
				exclude = viewExclude;
				rewindRadius = float.PositiveInfinity;
			}
			if (!Enabled || LagCompensationRegistry.ScopeOpen || !EnsureScene())
			{
				Declined++;
				return false;
			}
			LagCompensationRegistry.RecordedGrid grid = viewOpen && liveScene != viewScene ? null : LagCompensationRegistry.GridOf(liveScene);
			queryGrid = grid;
			queryTarget = target;
			queryExclude = exclude?.Transform;
			queryCenter = center;
			queryReach = rewindRadius + LagCompensationRegistry.RewindReach;
			PlaceCaster(liveScene, radius, rayDirection, rayLength);
			if (grid == null)
			{
				// Nothing recorded: the rewind would have moved nobody.
				Queries++;
				Placements += placed.Count;
				return true;
			}
			grid.EnsureReaches();
			bool alongRay = rayLength > 0f;
			for (int i = 0; i < grid.Count; i++)
			{
				if (alongRay)
				{
					if (!grid.ReachTouchesRay(i, center, rayDirection, rayLength, Margin))
					{
						continue;
					}
				}
				else if ((i = grid.NextTouched(i, center, radius + Margin)) >= grid.Count)
				{
					break;
				}
				CharacterPositionHistory history = grid.HistoryAt(i);
				if (!Rewinds(history, grid.PositionAt(i), out CharacterPositionHistory.Snapshot snapshot))
				{
					continue;
				}
				CapsuleCollider capsule = history.SoleCapsule;
				// A trigger is found by some queries and not by others: the rewind knows which.
				if (!StandsIn(capsule))
				{
					placed.Clear();
					casterBody = null;
					Declined++;
					return false;
				}
				if (capsule == null || !capsule.enabled || !capsule.gameObject.activeInHierarchy)
				{
					// Not there for a query, then or now.
					continue;
				}
				Place(placed.Count, capsule, snapshot.Position, snapshot.Rotation);
				placed.Add(history);
			}
			Queries++;
			Placements += placed.Count;
			return true;
		}

		/// <summary>Whether a stand-in can speak for a character whose body is <paramref name="soleCapsule"/> (<see cref="CharacterPositionHistory.SoleCapsule"/>).</summary>
		internal static bool StandsIn(CapsuleCollider soleCapsule) =>
			!ReferenceEquals(soleCapsule, null) && (soleCapsule == null || !soleCapsule.isTrigger);

		/// <summary>
		/// The caster's stand-in, at the pose it has now: its motor stepped earlier in this tick and its collider follows only at
		/// the next sync. One that is not a single capsule, or not in this scene, is left to the live scene.
		/// </summary>
		private static void PlaceCaster(Scene liveScene, float radius, Vector3 rayDirection, float rayLength)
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
				Place(placed.Count, capsule, position, rotation);
				placed.Add(history);
			}
		}

		/// <summary>The history on each caster's object once found: a component search per query, and it stays where it is.</summary>
		private static readonly System.Collections.Generic.Dictionary<Transform, CharacterPositionHistory> casterHistories =
			new System.Collections.Generic.Dictionary<Transform, CharacterPositionHistory>(FishMMO.Core.KeyComparers.For<Transform>());
		private const int CasterHistoryLimit = 8192;

		/// <summary>
		/// Forgets a caster being destroyed: kept, the entry would hold the whole character in memory until the limit is reached.
		/// </summary>
		internal static void Forget(Transform caster) => casterHistories.Remove(caster);

		/// <summary>Casters remembered, for tests.</summary>
		internal static int RememberedCasters => casterHistories.Count;

		internal static bool TryGetHistory(Transform caster, out CharacterPositionHistory history)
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
			return true;
		}

		private static RaycastHit[] rayBuffer = new RaycastHit[32];

		/// <summary>
		/// Places stand-ins for rays from <paramref name="origin"/> along <paramref name="direction"/> against the whole scene at
		/// <paramref name="target"/>; <see cref="Raycast"/> then asks any part of that line. False when the caller must rewind.
		/// </summary>
		public static bool TryPlaceAlongRay(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 origin, Vector3 direction, float distance)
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

		/// <summary>
		/// The first thing a ray meets in the world <see cref="TryPlaceAlongRay"/> placed: the live scene without whoever was
		/// moved away from it, and their stand-ins. The answer of <c>PhysicsScene.Raycast</c> inside the rewind.
		/// </summary>
		/// <param name="collider">What was met: a character's own collider when its stand-in was.</param>
		public static bool Raycast(PhysicsScene live, Vector3 origin, Vector3 direction, float distance, int mask, out Collider collider, out Vector3 point, out float along)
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
			count = placed.Count > 0 ? CastAll(physicsScene, origin, direction, distance, mask, QueryTriggerInteraction.UseGlobal) : 0;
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

		private static int CastAll(PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
		{
			int count;
			do
			{
				count = physics.Raycast(origin, direction, rayBuffer, distance, mask, triggers);
			}
			while (TargetOrdering.TryGrowQueryBuffer(ref rayBuffer, count));
			return count;
		}

		private static bool viewOpen;
		private static Scene viewScene;
		private static RewindTarget viewTarget;
		private static ICharacter viewExclude;
		private static LagCompensationRegistry.RecordedGrid viewGrid;

		/// <summary>True while a view of the past is open: a rewind asked for inside it is refused, as inside another rewind.</summary>
		internal static bool ViewOpen => viewOpen;

		/// <summary>Holds a view of the past open for the duration of a <see langword="using"/> block.</summary>
		public readonly struct View : System.IDisposable
		{
			private readonly bool open;
			private readonly LagCompensationRegistry.RewindScope rewind;

			internal View(bool open, LagCompensationRegistry.RewindScope rewind)
			{
				this.open = open;
				this.rewind = rewind;
			}

			/// <summary>Puts back everyone posed in the past.</summary>
			public void Dispose()
			{
				if (open)
				{
					CloseView();
				}
				rewind.Dispose();
			}
		}

		/// <summary>
		/// Opens the world at <paramref name="target"/> for a whole selection, in place of
		/// <see cref="LagCompensationRegistry.Rewind(Scene, RewindTarget, ICharacter)"/>: nobody's collider is moved. Inside
		/// another view or rewind it opens nothing, and what is asked in it sees the outer one. Rewinds as before when a
		/// character in the scene cannot be stood in for.
		/// </summary>
		/// <param name="scene">The scene asked about.</param>
		/// <param name="target">The moment the caster saw.</param>
		/// <param name="exclude">Not rewound: the caster.</param>
		/// <param name="context">What the selection is made from, posed at once; null when it reads no transform of its own.</param>
		public static View OpenView(Scene scene, RewindTarget target, ICharacter exclude, GameObject context)
		{
			if (viewOpen)
			{
				PoseInView(context);
				return default;
			}
			if (LagCompensationRegistry.ScopeOpen)
			{
				return default;
			}
			LagCompensationRegistry.RecordedGrid grid = LagCompensationRegistry.GridOf(scene);
			if (grid != null)
			{
				grid.EnsureReaches();
			}
			if (!Enabled || !EnsureScene() || (grid != null && !grid.EveryBodyStandsIn))
			{
				Declined++;
				return new View(false, LagCompensationRegistry.Rewind(scene, target, exclude));
			}
			viewOpen = true;
			viewScene = scene;
			viewTarget = target;
			viewExclude = exclude;
			viewGrid = grid;
			try
			{
				PoseInView(context);
			}
			catch
			{
				CloseView();
				throw;
			}
			return new View(true, default);
		}

		private static void CloseView()
		{
			viewOpen = false;
			viewScene = default;
			viewExclude = null;
			viewGrid = null;
			Unpose();
		}

		/// <summary>
		/// In an open view, puts the character <paramref name="target"/> belongs to where it was, so that whoever reads its
		/// transform (a condition, a ranking) reads the world the query did. Nothing otherwise, and nothing for the caster.
		/// </summary>
		public static void PoseInView(GameObject target)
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

		private static Collider[] overlapBuffer = new Collider[32];
		private static Collider[] liveBuffer = new Collider[256];

		/// <summary>
		/// <c>PhysicsScene.OverlapSphere</c>, in the open view's past when there is one; the live scene otherwise. As there, a
		/// full <paramref name="results"/> may have left some out: grow it and ask again. In a view, what is left out is never a
		/// rewound character while there is room for them all.
		/// </summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static int OverlapSphere(Scene scene, PhysicsScene physics, Vector3 center, float radius, Collider[] results, int mask, QueryTriggerInteraction triggers)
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
			if (overlapBuffer.Length < standIns.Count)
			{
				// One collider each: never full.
				overlapBuffer = new Collider[standIns.Count * 2];
			}
			int kept = 0;
			int count = placed.Count > 0 ? physicsScene.OverlapSphere(center, radius, overlapBuffer, mask, triggers) : 0;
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

		/// <summary>
		/// Everything on a ray, unordered, in the open view's past when there is one; the live scene otherwise. A full
		/// <paramref name="results"/> may have left some out: grow it and ask again.
		/// </summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static int Raycast(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, SceneRayHit[] results, float distance, int mask, QueryTriggerInteraction triggers)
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
			count = CastAll(physicsScene, origin, direction, distance, mask, triggers);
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

		/// <summary>Whether anything on <paramref name="mask"/> stands on a ray, in the open view's past when there is one.</summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static bool IsBlocked(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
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
			count = placed.Count > 0 ? CastAll(physicsScene, origin, direction, distance, mask, triggers) : 0;
			for (int i = 0; i < count; i++)
			{
				if (BodyOf(rayBuffer[i].collider, out _) != null)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The bounds of something the view's last query returned: its stand-in's, for a character that has one.</summary>
		public static Bounds BoundsOf(Collider body)
		{
			for (int i = 0; viewOpen && i < placed.Count; i++)
			{
				if (ReferenceEquals(placed[i].SoleCapsule, body))
				{
					return standIns[i].Capsule.bounds;
				}
			}
			return body.bounds;
		}

		/// <summary>Whether the rewind would have moved <paramref name="history"/> for this query, and to where.</summary>
		private static bool Rewinds(CharacterPositionHistory history, Vector3 recorded, out CharacterPositionHistory.Snapshot snapshot)
		{
			snapshot = default;
			float recordedReach = queryReach + LagCompensationRegistry.RecordedSlack;
			if ((recorded - queryCenter).sqrMagnitude > recordedReach * recordedReach || history == null)
			{
				return false;
			}
			Transform body = history.Body;
			return !ReferenceEquals(body, queryExclude) && (body.position - queryCenter).sqrMagnitude <= queryReach * queryReach &&
				history.TryResolve(queryTarget, out snapshot);
		}

		/// <summary>
		/// For something the live scene answered with: true when it is the body of a character the rewind would have moved, so
		/// its place now does not count (its stand-in speaks for it).
		/// </summary>
		public static bool IsRewoundAway(Collider live)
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

		/// <summary>The character's own collider for a stand-in a query of <see cref="Physics"/> answered with; null for one left from an earlier query.</summary>
		public static Collider BodyOf(Collider standIn, out CharacterPositionHistory history)
		{
			for (int i = 0; i < placed.Count; i++)
			{
				if (ReferenceEquals(standIns[i].Capsule, standIn))
				{
					history = placed[i];
					return history.SoleCapsule;
				}
			}
			history = null;
			return null;
		}

		/// <summary>
		/// Puts a character that was hit at its past pose, for what is read from its transform (the point in its own space, its
		/// bones, its order among the hits). Its collider does not follow: nothing is synced. <see cref="Unpose"/> puts it back. The
		/// caster stays as it is.
		/// </summary>
		public static void Pose(CharacterPositionHistory history) => PoseAt(history, queryTarget, queryExclude);

		private static void PoseAt(CharacterPositionHistory history, RewindTarget target, Transform exclude)
		{
			if (history.transform != exclude && history.Rewind(target))
			{
				posed.Add(history);
			}
		}

		/// <summary>Puts back everyone <see cref="Pose"/> moved; in an open view, left to its end.</summary>
		public static void Unpose()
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

		private static void Place(int index, CapsuleCollider source, Vector3 position, Quaternion rotation)
		{
			Vector3 scale = ScaleOf(source.transform);
			CapsuleInWorld(source, scale, out Vector3 center, out float radius, out float height);
			if (index == standIns.Count)
			{
				standIns.Add(Make());
			}
			StandIn standIn = standIns[index];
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

		/// <summary>A body's scale in the world, the same whichever way it faces.</summary>
		/// <remarks>
		/// <c>lossyScale</c> is worked out from the rotated matrix, so a character of scale 1 reads 1.0000001 at some headings
		/// and its stand-in was built again for that. A character has no parent: its own scale is the exact answer.
		/// </remarks>
		internal static Vector3 ScaleOf(Transform body) => body.parent == null ? body.localScale : body.lossyScale;

		/// <summary>A capsule collider's size as the engine builds it under <paramref name="scale"/>, in unscaled units.</summary>
		internal static void CapsuleInWorld(CapsuleCollider capsule, Vector3 scale, out Vector3 center, out float radius, out float height)
		{
			center = Vector3.Scale(capsule.center, scale);
			float x = Mathf.Abs(scale.x), y = Mathf.Abs(scale.y), z = Mathf.Abs(scale.z);
			float across, along;
			switch (capsule.direction)
			{
				case 0: across = Mathf.Max(y, z); along = x; break;
				case 1: across = Mathf.Max(x, z); along = y; break;
				default: across = Mathf.Max(x, y); along = z; break;
			}
			radius = capsule.radius * across;
			height = capsule.height * along;
		}

		private static StandIn Make()
		{
			// No DontSave: that would keep it after play mode, without the physics scene its collider is in, and the editor
			// crashes on closing.
			var go = new GameObject("StandIn");
			SceneManager.MoveGameObjectToScene(go, scene);
			var body = go.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.useGravity = false;
			body.interpolation = RigidbodyInterpolation.None;
			return new StandIn { Object = go, Body = body, Capsule = go.AddComponent<CapsuleCollider>(), Layer = -1 };
		}

		/// <summary>The stand-ins' scene, made on first use (and again if it was unloaded). Only a running game makes one.</summary>
		private static bool EnsureScene()
		{
			if (scene.IsValid() && scene.isLoaded)
			{
				return true;
			}
			standIns.Clear();
			if (sceneGiven || !Application.isPlaying)
			{
				return false;
			}
			scene = SceneManager.CreateScene(SceneName, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
			physicsScene = scene.GetPhysicsScene();
			return scene.IsValid();
		}

		/// <summary>Tests: the scene to place stand-ins in (edit mode cannot make one this way); default to forget it.</summary>
		internal static void UseScene(Scene given)
		{
			standIns.Clear();
			placed.Clear();
			posed.Clear();
			queryGrid = null;
			queryExclude = null;
			casterBody = null;
			viewOpen = false;
			viewScene = default;
			viewExclude = null;
			viewGrid = null;
			scene = given;
			sceneGiven = given.IsValid();
			physicsScene = sceneGiven ? given.GetPhysicsScene() : default;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnLoad() => UseScene(default);
	}
}
