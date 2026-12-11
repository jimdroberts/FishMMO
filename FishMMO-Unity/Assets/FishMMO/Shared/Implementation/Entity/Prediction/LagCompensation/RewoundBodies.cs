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
	/// <para>
	/// <b>Each scene copy has its own</b> stand-ins, query and view (<see cref="RewoundWorld"/>). This class finds the one a call
	/// is for: the copy of the scene asked about, or the one whose view is open on this thread, which everything asked inside it
	/// sees. A call that names no scene answers for the query this thread placed last.
	/// </para>
	/// <para>Main thread only, as every physics query here is. One query at a time in a copy: placing starts the next one.</para>
	/// </remarks>
	/// <summary>Which stand-ins an ability object's swept query places (<see cref="RewoundBodies.SweepStandIns"/>).</summary>
	public enum SweepStandInMode
	{
		/// <summary>Everybody whose recorded past comes near the step, as always.</summary>
		All = 0,
		/// <summary>Only those whose stand-in the swept shape can meet, at the pose it is placed at.</summary>
		MeetOnly = 1,
		/// <summary>Everybody, as <see cref="All"/>; a stand-in <see cref="MeetOnly"/> would have left out that is hit anyway is counted and logged.</summary>
		Check = 2,
	}

	public static class RewoundBodies
	{
		private const string SceneName = "RewoundBodies";

		/// <summary>The scene tests gave for the stand-ins; the copies' own are in their rooms (<see cref="StandInRoom"/>).</summary>
		private static Scene scene;
		private static readonly List<StandInRoom> given = new List<StandInRoom>();

		/// <summary>Every copy's side that is alive, and what those gone had counted. Locked: a copy's side may be made by the thread working it.</summary>
		private static readonly List<RewoundWorld> worlds = new List<RewoundWorld>();
		private static long goneQueries, gonePlacements, goneDeclined, goneFarChecked, goneFarMet;

		/// <summary>Rooms whose copy unloaded, for the next copy.</summary>
		private static readonly Stack<StandInRoom> spareRooms = new Stack<StandInRoom>();
		private static int roomsMade;

		/// <summary>For a scene that is not loaded: there is no copy to keep its side in.</summary>
		private static RewoundWorld nowhere;

		/// <summary>False rewinds every query as before (tests compare the two).</summary>
		public static bool Enabled = true;

		/// <summary>
		/// Which stand-ins an ability object's step places (<see cref="RewoundWorld.TryPlaceForSweep"/>). All, as always: everybody
		/// whose recorded past comes near the step. MeetOnly leaves out those the swept shape cannot meet where they are put, as a
		/// target ray already does: the same hits, fewer bodies moved, and no query of the stand-ins at all when none is left.
		/// </summary>
		public static SweepStandInMode SweepStandIns = SweepStandInMode.All;

		/// <summary>With <see cref="SweepStandInMode.Check"/>: stand-ins placed that <see cref="SweepStandInMode.MeetOnly"/> would have left out.</summary>
		public static long SweepStandInsChecked => Total(goneFarChecked, world => world.FarChecked);

		/// <summary>With <see cref="SweepStandInMode.Check"/>: of <see cref="SweepStandInsChecked"/>, those a query met all the same. Must stay zero.</summary>
		public static long SweepStandInsWrong => Total(goneFarMet, world => world.FarMet);

		/// <summary>Queries answered by stand-ins, stand-ins placed for them, and queries that had to rewind instead.</summary>
		public static long Queries => Total(goneQueries, world => world.Queries);
		/// <inheritdoc cref="Queries"/>
		public static long Placements => Total(gonePlacements, world => world.Placements);
		/// <inheritdoc cref="Queries"/>
		public static long Declined => Total(goneDeclined, world => world.Declined);

		private static long Total(long gone, System.Func<RewoundWorld, long> of)
		{
			lock (worlds)
			{
				for (int i = 0; i < worlds.Count; i++)
				{
					gone += of(worlds[i]);
				}
			}
			return gone;
		}

		/// <summary>The stand-ins' physics, for the query placed last.</summary>
		public static PhysicsScene Physics => LagCompensationRegistry.Here.Asked?.Physics ?? default;

		/// <summary>Stand-ins placed for the last query: none means nobody's past touches it, and only the live scene need be asked.</summary>
		public static int Count => LagCompensationRegistry.Here.Asked?.Count ?? 0;

		/// <summary>
		/// The side a query of <paramref name="scene"/> goes to: the one whose view is open on this thread, else the scene's own.
		/// A thread-static read and a lookup: take it once for a query and ask it directly.
		/// </summary>
		internal static RewoundWorld Of(Scene scene)
		{
			LagCompensationRegistry.OnThread here = LagCompensationRegistry.Here;
			return here.Asked = here.View ?? OwnOf(scene);
		}

		/// <summary>The side whose view is open on this thread; null when none is.</summary>
		internal static RewoundWorld OpenNow => LagCompensationRegistry.Here.View;

		private static RewoundWorld OwnOf(Scene scene)
		{
			if (SceneCopy.TryGet(scene.handle, out SceneCopy copy))
			{
				return copy.Part<RewoundWorld>();
			}
			return scene.IsValid() ? SceneCopy.For(scene).Part<RewoundWorld>() : nowhere ??= new RewoundWorld();
		}

		/// <summary>
		/// Makes a copy's side and its stand-ins' scene now rather than at its first query, so no later query of it makes a
		/// scene. False where none can be made. Main thread only.
		/// </summary>
		internal static bool Prepare(SceneCopy copy) => copy.Part<RewoundWorld>().Prepare();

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
			=> Of(liveScene).TryPlace(liveScene, target, exclude, center, radius, rewindRadius);

		/// <summary>
		/// Forgets a caster being destroyed: kept, the entry would hold the whole character in memory until the limit is reached.
		/// Every copy is asked, since a character may have cast in more than one.
		/// </summary>
		internal static void Forget(Transform caster)
		{
			lock (worlds)
			{
				for (int i = 0; i < worlds.Count; i++)
				{
					worlds[i].Forget(caster);
				}
			}
		}

		/// <summary>Casters remembered, for tests.</summary>
		internal static int RememberedCasters => (int)Total(0, world => world.RememberedCasters);

		internal static bool TryGetHistory(Transform caster, out CharacterPositionHistory history) =>
			OwnOf(caster.gameObject.scene).TryGetHistory(caster, out history);

		/// <summary>
		/// Places stand-ins for rays from <paramref name="origin"/> along <paramref name="direction"/> against the whole scene at
		/// <paramref name="target"/>; <see cref="Raycast"/> then asks any part of that line. False when the caller must rewind.
		/// </summary>
		public static bool TryPlaceAlongRay(Scene liveScene, RewindTarget target, ICharacter exclude, Vector3 origin, Vector3 direction, float distance)
			=> Of(liveScene).TryPlaceAlongRay(liveScene, target, exclude, origin, direction, distance);

		/// <summary>
		/// The first thing a ray meets in the world <see cref="TryPlaceAlongRay"/> placed: the live scene without whoever was
		/// moved away from it, and their stand-ins. The answer of <c>PhysicsScene.Raycast</c> inside the rewind.
		/// </summary>
		/// <param name="collider">What was met: a character's own collider when its stand-in was.</param>
		public static bool Raycast(PhysicsScene live, Vector3 origin, Vector3 direction, float distance, int mask, out Collider collider, out Vector3 point, out float along)
			=> (LagCompensationRegistry.Here.Asked ?? (nowhere ??= new RewoundWorld())).Raycast(live, origin, direction, distance, mask, out collider, out point, out along);

		/// <summary>True while a view of the past is open: a rewind asked for inside it is refused, as inside another rewind.</summary>
		internal static bool ViewOpen => LagCompensationRegistry.Here.View != null;

		/// <summary>Holds a view of the past open for the duration of a <see langword="using"/> block.</summary>
		public readonly struct View : System.IDisposable
		{
			private readonly RewoundWorld world;
			private readonly LagCompensationRegistry.RewindScope rewind;

			internal View(RewoundWorld world, LagCompensationRegistry.RewindScope rewind)
			{
				this.world = world;
				this.rewind = rewind;
			}

			/// <summary>Puts back everyone posed in the past.</summary>
			public void Dispose()
			{
				if (world != null)
				{
					Close(world);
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
			LagCompensationRegistry.OnThread here = LagCompensationRegistry.Here;
			if (here.View != null)
			{
				here.View.PoseInView(context);
				return default;
			}
			if (LagCompensationRegistry.ScopeOpen)
			{
				return default;
			}
			RewoundWorld world = OwnOf(scene);
			here.Asked = world;
			if (!world.TryOpenView(scene, target, exclude))
			{
				return new View(null, LagCompensationRegistry.Rewind(scene, target, exclude));
			}
			here.View = world;
			try
			{
				world.PoseInView(context);
			}
			catch
			{
				Close(world);
				throw;
			}
			return new View(world, default);
		}

		private static void Close(RewoundWorld world)
		{
			LagCompensationRegistry.Here.View = null;
			world.CloseView();
		}

		/// <summary>
		/// In an open view, puts the character <paramref name="target"/> belongs to where it was, so that whoever reads its
		/// transform (a condition, a ranking) reads the world the query did. Nothing otherwise, and nothing for the caster.
		/// </summary>
		public static void PoseInView(GameObject target) => LagCompensationRegistry.Here.View?.PoseInView(target);

		/// <summary>
		/// <c>PhysicsScene.OverlapSphere</c>, in the open view's past when there is one; the live scene otherwise. As there, a
		/// full <paramref name="results"/> may have left some out: grow it and ask again. In a view, what is left out is never a
		/// rewound character while there is room for them all.
		/// </summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static int OverlapSphere(Scene scene, PhysicsScene physics, Vector3 center, float radius, Collider[] results, int mask, QueryTriggerInteraction triggers)
		{
			RewoundWorld view = LagCompensationRegistry.Here.View;
			return view != null
				? view.OverlapSphere(scene, physics, center, radius, results, mask, triggers)
				: physics.OverlapSphere(center, radius, results, mask, triggers);
		}

		/// <summary>
		/// Everything on a ray, unordered, in the open view's past when there is one; the live scene otherwise. A full
		/// <paramref name="results"/> may have left some out: grow it and ask again.
		/// </summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static int Raycast(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, SceneRayHit[] results, float distance, int mask, QueryTriggerInteraction triggers)
		{
			LagCompensationRegistry.OnThread here = LagCompensationRegistry.Here;
			if (here.View != null)
			{
				return here.View.Raycast(scene, physics, origin, direction, results, distance, mask, triggers);
			}
			int count = Mathf.Min(RewoundWorld.CastAll(ref here.Rays, physics, origin, direction, distance, mask, triggers), results.Length);
			for (int i = 0; i < count; i++)
			{
				results[i] = new SceneRayHit(here.Rays[i].collider, in here.Rays[i]);
			}
			return count;
		}

		/// <summary>Whether anything on <paramref name="mask"/> stands on a ray, in the open view's past when there is one.</summary>
		/// <param name="scene">The scene <paramref name="physics"/> belongs to.</param>
		public static bool IsBlocked(Scene scene, PhysicsScene physics, Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers)
		{
			RewoundWorld view = LagCompensationRegistry.Here.View;
			return view != null
				? view.IsBlocked(scene, physics, origin, direction, distance, mask, triggers)
				: physics.Raycast(origin, direction, out _, distance, mask, triggers);
		}

		/// <summary>The bounds of something the view's last query returned: its stand-in's, for a character that has one.</summary>
		public static Bounds BoundsOf(Collider body)
		{
			RewoundWorld view = LagCompensationRegistry.Here.View;
			return view != null ? view.BoundsOf(body) : body.bounds;
		}

		/// <summary>
		/// For something the live scene answered with: true when it is the body of a character the rewind would have moved, so
		/// its place now does not count (its stand-in speaks for it).
		/// </summary>
		public static bool IsRewoundAway(Collider live)
		{
			RewoundWorld asked = LagCompensationRegistry.Here.Asked;
			return asked != null && asked.IsRewoundAway(live);
		}

		/// <summary>The character's own collider for a stand-in a query of <see cref="Physics"/> answered with; null for one left from an earlier query.</summary>
		public static Collider BodyOf(Collider standIn, out CharacterPositionHistory history)
		{
			history = null;
			return LagCompensationRegistry.Here.Asked?.BodyOf(standIn, out history);
		}

		/// <summary>
		/// Puts a character that was hit at its past pose, for what is read from its transform (the point in its own space, its
		/// bones, its order among the hits). Its collider does not follow: nothing is synced. <see cref="Unpose"/> puts it back. The
		/// caster stays as it is.
		/// </summary>
		public static void Pose(CharacterPositionHistory history) => LagCompensationRegistry.Here.Asked?.Pose(history);

		/// <summary>Puts back everyone <see cref="Pose"/> moved; in an open view, left to its end.</summary>
		public static void Unpose() => LagCompensationRegistry.Here.Asked?.Unpose();

		/// <summary>Whether a stand-in can speak for a character whose body is <paramref name="soleCapsule"/> (<see cref="CharacterPositionHistory.SoleCapsule"/>).</summary>
		internal static bool StandsIn(CapsuleCollider soleCapsule) =>
			!ReferenceEquals(soleCapsule, null) && (soleCapsule == null || !soleCapsule.isTrigger);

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

		/// <summary>Adds a copy's side to the counts.</summary>
		internal static void Join(RewoundWorld world)
		{
			lock (worlds)
			{
				worlds.Add(world);
			}
		}

		/// <summary>Takes a copy's side out, keeping what it counted and the room it leaves.</summary>
		internal static void Leave(RewoundWorld world, StandInRoom room)
		{
			lock (worlds)
			{
				if (!worlds.Remove(world))
				{
					return;
				}
				goneQueries += world.Queries;
				gonePlacements += world.Placements;
				goneDeclined += world.Declined;
				goneFarChecked += world.FarChecked;
				goneFarMet += world.FarMet;
			}
			if (room != null && !room.Given && room.IsLoaded)
			{
				spareRooms.Push(room);
			}
		}

		/// <summary>A scene for a copy's stand-ins: one a copy left behind, or a new one. Only a running game makes one; null elsewhere.</summary>
		internal static StandInRoom TakeRoom()
		{
			if (given.Count > 0)
			{
				StandInRoom next = given[0];
				if (given.Count > 1)
				{
					given.RemoveAt(0);
				}
				return next.IsLoaded ? next : null;
			}
			if (!Application.isPlaying)
			{
				return null;
			}
			while (spareRooms.Count > 0)
			{
				StandInRoom spare = spareRooms.Pop();
				if (spare.IsLoaded)
				{
					return spare;
				}
			}
			// A name of its own each: the engine refuses one in use.
			Scene made = SceneManager.CreateScene(SceneName + roomsMade++, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
			return made.IsValid() ? new StandInRoom(made, false) : null;
		}

		/// <summary>Tests: the scene to place stand-ins in (edit mode cannot make one this way); default to forget it.</summary>
		internal static void UseScene(Scene given) => UseScenes(given);

		/// <summary>Tests: a scene for each copy's stand-ins, in the order the copies first ask; the last serves every copy after it.</summary>
		internal static void UseScenes(params Scene[] scenes)
		{
			lock (worlds)
			{
				for (int i = 0; i < worlds.Count; i++)
				{
					Unload(worlds[i].Reset());
				}
			}
			while (spareRooms.Count > 0)
			{
				Unload(spareRooms.Pop());
			}
			LagCompensationRegistry.Here.ForgetViews();
			given.Clear();
			for (int i = 0; i < scenes.Length; i++)
			{
				if (scenes[i].IsValid())
				{
					given.Add(new StandInRoom(scenes[i], true));
				}
			}
			scene = given.Count > 0 ? given[0].Scene : default;
		}

		private static void Unload(StandInRoom room)
		{
			if (room != null && !room.Given && Application.isPlaying && room.IsLoaded)
			{
				SceneManager.UnloadSceneAsync(room.Scene);
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnLoad() => UseScene(default);
	}
}
