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
	/// there (scenery, the caster, a character with nothing recorded) counts as it stood at the last physics sync, which the
	/// server makes every tick and moving scenery makes as it moves; the rewind's own sync is what is saved. A stand-in is placed through its
	/// Rigidbody, which the next query sees without a sync (<c>KinematicPoseQueryTests</c>).
	/// </para>
	/// <para>
	/// <b>Who is placed.</b> Only those whose recorded positions can bring their body to the query: a rewound pose always lies
	/// between two recorded ones, so inside the box round all of them. The rule for who a rewind moves at all
	/// (<see cref="LagCompensationRegistry.RewindReach"/>) is kept as it was.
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
		/// <param name="exclude">Left where it stands: the caster.</param>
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
			if (!Enabled || LagCompensationRegistry.ScopeOpen || !EnsureScene())
			{
				Declined++;
				return false;
			}
			LagCompensationRegistry.RecordedGrid grid = LagCompensationRegistry.GridOf(liveScene);
			queryGrid = grid;
			queryTarget = target;
			queryExclude = exclude?.Transform;
			queryCenter = center;
			queryReach = rewindRadius + LagCompensationRegistry.RewindReach;
			if (grid == null)
			{
				// Nothing recorded: the rewind would have moved nobody.
				Queries++;
				return true;
			}
			grid.EnsureReaches();
			for (int i = 0; i < grid.Count; i++)
			{
				if (rayLength > 0f ? !grid.ReachTouchesRay(i, center, rayDirection, rayLength, Margin) : !grid.ReachTouches(i, center, radius + Margin))
				{
					continue;
				}
				CharacterPositionHistory history = grid.HistoryAt(i);
				if (!Rewinds(history, grid.PositionAt(i), out CharacterPositionHistory.Snapshot snapshot))
				{
					continue;
				}
				CapsuleCollider capsule = history.SoleCapsule;
				// A trigger is found by some queries and not by others: the rewind knows which.
				if (ReferenceEquals(capsule, null) || (capsule != null && capsule.isTrigger))
				{
					placed.Clear();
					Declined++;
					return false;
				}
				if (capsule == null || !capsule.enabled || !capsule.gameObject.activeInHierarchy)
				{
					// Not there for a query, then or now.
					continue;
				}
				Place(placed.Count, capsule, in snapshot);
				placed.Add(history);
			}
			Queries++;
			Placements += placed.Count;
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
			int count = CastAll(live, origin, direction, distance, mask);
			for (int i = 0; i < count; i++)
			{
				if (rayBuffer[i].distance < along && !IsRewoundAway(rayBuffer[i].collider))
				{
					collider = rayBuffer[i].collider;
					point = rayBuffer[i].point;
					along = rayBuffer[i].distance;
				}
			}
			count = placed.Count > 0 ? CastAll(physicsScene, origin, direction, distance, mask) : 0;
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

		private static int CastAll(PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask)
		{
			int count;
			do
			{
				count = physics.Raycast(origin, direction, rayBuffer, distance, mask, QueryTriggerInteraction.UseGlobal);
			}
			while (TargetOrdering.TryGrowQueryBuffer(ref rayBuffer, count));
			return count;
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
			Transform body = history.transform;
			return body != queryExclude && (body.position - queryCenter).sqrMagnitude <= queryReach * queryReach &&
				history.TryResolve(queryTarget, out snapshot);
		}

		/// <summary>
		/// For something the live scene answered with: true when it is the body of a character the rewind would have moved, so
		/// its place now does not count (its stand-in speaks for it).
		/// </summary>
		public static bool IsRewoundAway(Collider live)
		{
			if (queryGrid == null || live == null)
			{
				return false;
			}
			CharacterPositionHistory history = live.GetComponentInParent<CharacterPositionHistory>();
			if (history == null)
			{
				return false;
			}
			int index = queryGrid.IndexOf(history);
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
		/// bones, its order among the hits). Its collider does not follow: nothing is synced. <see cref="Unpose"/> puts it back.
		/// </summary>
		public static void Pose(CharacterPositionHistory history)
		{
			if (history.Rewind(queryTarget))
			{
				posed.Add(history);
			}
		}

		/// <summary>Puts back everyone <see cref="Pose"/> moved.</summary>
		public static void Unpose()
		{
			for (int i = 0; i < posed.Count; i++)
			{
				if (posed[i] != null)
				{
					posed[i].Restore();
				}
			}
			posed.Clear();
		}

		private static void Place(int index, CapsuleCollider source, in CharacterPositionHistory.Snapshot snapshot)
		{
			Vector3 scale = source.transform.lossyScale;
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
			standIn.Body.position = snapshot.Position;
			standIn.Body.rotation = snapshot.Rotation;
		}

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
			var go = new GameObject("StandIn") { hideFlags = HideFlags.DontSave };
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
			scene = given;
			sceneGiven = given.IsValid();
			physicsScene = sceneGiven ? given.GetPhysicsScene() : default;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnLoad() => UseScene(default);
	}
}
