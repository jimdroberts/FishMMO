using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;
using UnityEngine.SceneManagement;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server-side registry of <see cref="CharacterPositionHistory"/>, and the scoped rewind that
	/// resolves a hit against where characters were rather than where they are.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>How to use it.</b> Wrap a spatial query in a <see langword="using"/> block. The scope
	/// displaces every eligible character in the scene, keeps them displaced for the body, and puts
	/// them back on dispose — including when the body throws, which is the whole reason it is a
	/// scope rather than a pair of calls.
	/// </para>
	/// <code>
	/// using (LagCompensationRegistry.Rewind(scene, target, caster))
	/// {
	///     hitCount = physicsScene.OverlapSphere(center, radius, hits, mask, QueryTriggerInteraction.UseGlobal);
	/// }
	/// </code>
	/// <para>
	/// <b>Scene-scoped on purpose.</b> Characters are indexed by scene handle because each scene runs
	/// its own <see cref="PhysicsScene"/>. Rewinding every character on the server for a query that
	/// can only hit one scene would be both wasteful and wrong.
	/// </para>
	/// <para>
	/// <b>The caster is never rewound.</b> A shooter aims from where it is now, not where it was, so
	/// displacing it would move the origin of its own query.
	/// </para>
	/// </remarks>
	public static class LagCompensationRegistry
	{
		private static readonly Dictionary<SceneHandle, List<CharacterPositionHistory>> byScene
			= new Dictionary<SceneHandle, List<CharacterPositionHistory>>(FishMMO.Core.KeyComparers.For<SceneHandle>());

		/* The open rewind, for the process and not for a thread: it moves the characters themselves and syncs every copy's
		 * colliders, so it runs on the main thread with nothing beside it. */

		/// <summary>Whom the open rewind moved; kept across rewinds so a hit resolution does not allocate.</summary>
		private static readonly List<CharacterPositionHistory> rewound = new List<CharacterPositionHistory>(64);

		/// <summary>True while a rewind scope is open. Nested rewinds are refused, not stacked.</summary>
		private static bool scopeOpen;

		/// <summary>
		/// What is open on one thread: a view lasts for a block of the code that opened it, so whatever that block
		/// calls finds it here, and another thread's work never does.
		/// </summary>
		internal sealed class OnThread
		{
			/// <summary>The copy's side whose view is open; null when none is.</summary>
			public RewoundWorld View;

			/// <summary>The copy's side asked last.</summary>
			public RewoundWorld Asked;

			/// <summary>For a ray cast in the present (<see cref="RewoundBodies"/>).</summary>
			public RaycastHit[] Rays = new RaycastHit[32];

			public void ForgetViews()
			{
				View = null;
				Asked = null;
			}
		}

		[ThreadStatic] private static OnThread here;

		/// <summary>This thread's <see cref="OnThread"/>. A thread-static read: take it once at the top of an operation.</summary>
		internal static OnThread Here => here ??= new OnThread();

		/// <summary>Rewinds that moved somebody (and synced all physics twice) since the process started, for the simulate report.</summary>
		public static long RewindsOpened { get; private set; }

		/// <summary>True while a rewind scope is open: the characters in it stand in the past.</summary>
		internal static bool ScopeOpen => scopeOpen;

		/// <summary>Adds a character's history to the registry for its current scene.</summary>
		internal static void Register(CharacterPositionHistory history)
		{
			if (history == null)
			{
				return;
			}

			SceneHandle handle = history.gameObject.scene.handle;
			if (!byScene.TryGetValue(handle, out List<CharacterPositionHistory> list))
			{
				ListenForUnloads();
				list = new List<CharacterPositionHistory>();
				byScene[handle] = list;
			}
			if (!list.Contains(history))
			{
				list.Add(history);
			}
			CharacterContacts.Registered(history);
		}

		/// <summary>Removes a character's history from every scene bucket it may be in.</summary>
		/// <remarks>
		/// Scans all buckets rather than the character's current scene: a character that moved
		/// between scenes would otherwise be removed from the wrong bucket and leak a destroyed
		/// reference into rewinds forever.
		/// </remarks>
		internal static void Unregister(CharacterPositionHistory history)
		{
			if (history == null)
			{
				return;
			}
			foreach (KeyValuePair<SceneHandle, List<CharacterPositionHistory>> pair in byScene)
			{
				pair.Value.Remove(history);
			}
			CharacterContacts.Unregistered(history);
		}

		/// <summary>Calls <paramref name="action"/> for every registered character, scene by scene. Main thread; the action must not register or unregister.</summary>
		internal static void ForEachRegistered(Action<CharacterPositionHistory> action)
		{
			foreach (KeyValuePair<SceneHandle, List<CharacterPositionHistory>> pair in byScene)
			{
				List<CharacterPositionHistory> list = pair.Value;
				for (int i = 0; i < list.Count; i++)
				{
					action(list[i]);
				}
			}
		}

		private static bool listeningForUnloads;

		private static void ListenForUnloads()
		{
			if (!listeningForUnloads)
			{
				listeningForUnloads = true;
				SceneManager.sceneUnloaded += scene => Forget(scene.handle);
			}
		}

		/// <summary>
		/// Forgets a scene that has closed. Its handle is never used again, so without this every copy ever opened kept its list
		/// and its grid, and every recording pass emptied them all.
		/// </summary>
		internal static void Forget(SceneHandle scene)
		{
			byScene.Remove(scene);
			if (gridByScene.Remove(scene, out RecordedGrid grid))
			{
				// A pooled character may still hold it.
				grid.Clear();
			}
		}

		/// <summary>Scenes with a list of characters, and with a grid of recorded ones (tests).</summary>
		internal static (int lists, int grids) ScenesHeld => (byScene.Count, gridByScene.Count);

		/// <summary>Number of characters registered in a scene. For diagnostics and tests.</summary>
		public static int RegisteredIn(Scene scene)
			=> byScene.TryGetValue(scene.handle, out List<CharacterPositionHistory> list) ? list.Count : 0;

		#region Recorded grid

		/// <summary>
		/// How far a recorded character may have moved since the last recording pass, metres: the grid is one tick old when a
		/// ship, a region or a bounded rewind reads it, and this covers a tick's travel at any speed a character runs, rides or
		/// flies with room to spare.
		/// </summary>
		public const float RecordedSlack = 4f;

		/// <summary>Each scene's recorded characters, as of the last recording pass.</summary>
		private static readonly Dictionary<SceneHandle, RecordedGrid> gridByScene = new Dictionary<SceneHandle, RecordedGrid>(FishMMO.Core.KeyComparers.For<SceneHandle>());

		/// <summary>Rises when <see cref="Clear"/> drops every grid, so a history holding one finds its scene's grid again.</summary>
		internal static int GridGeneration { get; private set; }

		/// <summary>
		/// Where the characters of one scene stood at the last recording pass, bucketed across the ground: a ship asking whether
		/// anyone is near reads a few cells instead of every character's transform (it read thousands, per ship, per tick).
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Indexed when first asked, not as it fills.</b> A recording pass only appends (three array writes per character);
		/// the cells are built in one walk the first time a query needs them, and not at all in a pass nobody asks a small
		/// area of. The cells sit in a Core <see cref="FishMMO.Core.CellMap{T}"/> (open addressing, flat arrays) instead of a
		/// dictionary.
		/// </para>
		/// <para>
		/// <b>A cell's key may name more than one cell</b> (two cells' coordinates folded into one int collide only a thousand
		/// kilometres apart): a shared chain only costs a few more candidates, since every candidate is still tested against
		/// the query's own bounds, and a character inside those bounds always lies in one of the cells walked.
		/// </para>
		/// </remarks>
		internal sealed class RecordedGrid
		{
			/// <summary>Cell edge, metres: a ship's reach (~100 m) spans a handful, a region or a rewind one to four.</summary>
			public const float CellSize = 32f;

			/// <summary>Each cell's newest character in the packed arrays, by <see cref="Key"/>; built by <see cref="EnsureIndexed"/>.</summary>
			private readonly FishMMO.Core.CellMap<int> heads = new FishMMO.Core.CellMap<int>(64);
			private Vector3[] positions = new Vector3[64];
			private CharacterPositionHistory[] histories = new CharacterPositionHistory[64];
			private bool[] players = new bool[64];
			private int[] next = new int[64];

			/// <summary>The box round each character's recorded positions, and how far its body reaches from them (<see cref="EnsureReaches"/>).</summary>
			private Vector3[] reachMin = new Vector3[64];
			private Vector3[] reachMax = new Vector3[64];
			private float[] bodyReach = new float[64];
			/// <summary>True while the three above cover every character added.</summary>
			private bool reachesKnown;

			/// <summary>
			/// True when a stand-in can speak for every character here (<see cref="RewoundBodies"/>): every character
			/// <see cref="EnsureReaches"/> found a recording for.
			/// </summary>
			/// <remarks>
			/// Worked out when first asked in a pass, not by <see cref="EnsureReaches"/>: only a view or the sweep pretest asks, and the
			/// answer reads every character's collider (an engine read each), which a pass with neither spent for nothing. A
			/// character's collider is made a trigger by nothing that runs in a fight, so the answer is the same whenever it is read.
			/// </remarks>
			public bool EveryBodyStandsIn
			{
				get
				{
					EnsureReaches();
					if (!standsInKnown)
					{
						everyBodyStandsIn = true;
						for (int i = 0; i < Count; i++)
						{
							CharacterPositionHistory history = histories[i];
							// Those EnsureReaches found no recording for are never reached, so never stood in for.
							if (bodyReach[i] == float.NegativeInfinity || history == null)
							{
								continue;
							}
							everyBodyStandsIn &= RewoundBodies.StandsIn(history.SoleCapsule);
						}
						standsInKnown = true;
					}
					return everyBodyStandsIn;
				}
			}

			private bool everyBodyStandsIn;
			/// <summary>True while <see cref="everyBodyStandsIn"/> covers every character added; cleared with <see cref="reachesKnown"/>.</summary>
			private bool standsInKnown;

			/// <summary>True while <see cref="heads"/> and <see cref="next"/> index every character added.</summary>
			private bool indexed;

			/// <summary>Characters in the grid.</summary>
			public int Count { get; private set; }

			/// <summary>How many of them are players.</summary>
			public int PlayerCount { get; private set; }

			/// <summary>The recorded character at <paramref name="index"/>.</summary>
			public CharacterPositionHistory HistoryAt(int index) => histories[index];

			/// <summary>Where the character at <paramref name="index"/> was recorded.</summary>
			public Vector3 PositionAt(int index) => positions[index];

			public void Clear()
			{
				if (Count == 0)
				{
					return;
				}
				System.Array.Clear(histories, 0, Count);
				Count = 0;
				PlayerCount = 0;
				indexed = false;
				reachesKnown = false;
			}

			/// <summary>The place of <paramref name="history"/> in this grid; -1 when it was not recorded in the last pass.</summary>
			public int IndexOf(CharacterPositionHistory history)
			{
				// Where it was put last, when that still holds; a history noted twice in a pass keeps its first place.
				if (!(history is null) && (uint)history.RecordedGridIndex < (uint)Count && ReferenceEquals(histories[history.RecordedGridIndex], history))
				{
					return history.RecordedGridIndex;
				}
				for (int i = 0; i < Count; i++)
				{
					if (ReferenceEquals(histories[i], history))
					{
						return i;
					}
				}
				return -1;
			}

			/// <summary>
			/// Works out where each character's body can have been over its whole recording, when a query first needs it since
			/// the last pass. Not at all in a tick nobody aims at anything.
			/// </summary>
			public void EnsureReaches()
			{
				if (reachesKnown)
				{
					return;
				}
				using CombatPartClock.Scope timing = CombatPartClock.Time(CombatPartClock.Part.PlaceReaches);
				if (reachMin.Length < positions.Length)
				{
					reachMin = new Vector3[positions.Length];
					reachMax = new Vector3[positions.Length];
					bodyReach = new float[positions.Length];
				}
				standsInKnown = false;
				for (int i = 0; i < Count; i++)
				{
					CharacterPositionHistory history = histories[i];
					if (history == null || !history.TryGetRecordedBox(out reachMin[i], out reachMax[i]))
					{
						// Nothing to rewind to: never reached.
						bodyReach[i] = float.NegativeInfinity;
						continue;
					}
					bodyReach[i] = history.BodyReach();
				}
				reachesKnown = true;
			}

			/// <summary>Whether the body at <paramref name="index"/> can have touched a ray at any recorded moment (never false for one that did).</summary>
			public bool ReachTouchesRay(int index, Vector3 origin, Vector3 direction, float distance, float margin)
			{
				float reach = bodyReach[index] + margin;
				if (!(reach > 0f))
				{
					return false;
				}
				float enter = 0f, leave = distance;
				for (int axis = 0; axis < 3; axis++)
				{
					float from = origin[axis], along = direction[axis];
					float low = reachMin[index][axis] - reach, high = reachMax[index][axis] + reach;
					if (Mathf.Abs(along) < 1e-7f)
					{
						if (from < low || from > high)
						{
							return false;
						}
						continue;
					}
					float a = (low - from) / along, b = (high - from) / along;
					enter = Mathf.Max(enter, Mathf.Min(a, b));
					leave = Mathf.Min(leave, Mathf.Max(a, b));
					if (enter > leave)
					{
						return false;
					}
				}
				return true;
			}

			/// <summary>
			/// Slack on the box round a ray in <see cref="NextTouchedByRay"/>, metres: far more than the rounding of
			/// <see cref="ReachTouchesRay"/> at any world coordinate, so the box never passes a body that test says yes to.
			/// </summary>
			internal const float RayBoxSlack = 0.05f;

			/// <summary>
			/// The first body from <paramref name="index"/> on that <see cref="ReachTouchesRay"/> says yes to; <see cref="Count"/>
			/// when none is left. A body whose reach box misses the box round the ray (with <see cref="RayBoxSlack"/>) cannot
			/// touch the ray, and is passed without the full test.
			/// </summary>
			public int NextTouchedByRay(int index, Vector3 origin, Vector3 direction, float distance, float margin)
			{
				Vector3 end = origin + direction * distance;
				float minX = Mathf.Min(origin.x, end.x) - RayBoxSlack, maxX = Mathf.Max(origin.x, end.x) + RayBoxSlack;
				float minY = Mathf.Min(origin.y, end.y) - RayBoxSlack, maxY = Mathf.Max(origin.y, end.y) + RayBoxSlack;
				float minZ = Mathf.Min(origin.z, end.z) - RayBoxSlack, maxZ = Mathf.Max(origin.z, end.z) + RayBoxSlack;
				Vector3[] low = reachMin, high = reachMax;
				float[] bodies = bodyReach;
				int count = Count;
				for (; index < count; index++)
				{
					float reach = bodies[index] + margin;
					if (!(reach > 0f))
					{
						continue;
					}
					Vector3 a = low[index], b = high[index];
					if (a.x - reach > maxX || b.x + reach < minX || a.z - reach > maxZ || b.z + reach < minZ || a.y - reach > maxY || b.y + reach < minY)
					{
						continue;
					}
					if (ReachTouchesRay(index, origin, direction, distance, margin))
					{
						break;
					}
				}
				return index;
			}

			/// <summary>Whether the body at <paramref name="index"/> can have been within <paramref name="radius"/> of <paramref name="center"/> at any recorded moment.</summary>
			public bool ReachTouches(int index, Vector3 center, float radius)
			{
				float reach = bodyReach[index] + radius;
				if (!(reach > 0f))
				{
					return false;
				}
				Vector3 min = reachMin[index], max = reachMax[index];
				float x = center.x < min.x ? min.x - center.x : center.x > max.x ? center.x - max.x : 0f;
				float y = center.y < min.y ? min.y - center.y : center.y > max.y ? center.y - max.y : 0f;
				float z = center.z < min.z ? min.z - center.z : center.z > max.z ? center.z - max.z : 0f;
				return x * x + y * y + z * z <= reach * reach;
			}

			/// <summary>
			/// The first body from <paramref name="index"/> on that <see cref="ReachTouches"/> says yes to; <see cref="Count"/>
			/// when none is left. Most bodies are out of reach along one axis already, and are passed on that alone.
			/// </summary>
			public int NextTouched(int index, Vector3 center, float radius)
			{
				Vector3[] low = reachMin, high = reachMax;
				float[] bodies = bodyReach;
				int count = Count;
				float cx = center.x, cz = center.z;
				for (; index < count; index++)
				{
					float reach = bodies[index] + radius;
					float lowX = low[index].x, highX = high[index].x;
					float x = cx < lowX ? lowX - cx : cx > highX ? cx - highX : 0f;
					if (x * x > reach * reach)
					{
						continue;
					}
					float lowZ = low[index].z, highZ = high[index].z;
					float z = cz < lowZ ? lowZ - cz : cz > highZ ? cz - highZ : 0f;
					if (z * z > reach * reach)
					{
						continue;
					}
					if (ReachTouches(index, center, radius))
					{
						break;
					}
				}
				return index;
			}

			public void Add(CharacterPositionHistory history, Vector3 position, bool player)
			{
				if (Count == positions.Length)
				{
					int size = Count * 2;
					System.Array.Resize(ref positions, size);
					System.Array.Resize(ref histories, size);
					System.Array.Resize(ref players, size);
					System.Array.Resize(ref next, size);
				}
				int index = Count++;
				if (!(history is null) && !((uint)history.RecordedGridIndex < (uint)index && ReferenceEquals(histories[history.RecordedGridIndex], history)))
				{
					history.RecordedGridIndex = index;
				}
				positions[index] = position;
				histories[index] = history;
				players[index] = player;
				PlayerCount += player ? 1 : 0;
				indexed = false;
				reachesKnown = false;
			}

			/// <summary>Builds the cells over every character added, when a query first needs them since the last change.</summary>
			private void EnsureIndexed()
			{
				if (indexed)
				{
					return;
				}
				heads.Clear();
				heads.EnsureCapacity(Count);
				for (int i = 0; i < Count; i++)
				{
					Vector3 p = positions[i];
					int slot = heads.GetOrAdd(Key(Cell(p.x), Cell(p.z)), out bool added);
					next[i] = added ? -1 : heads.At(slot);
					heads.At(slot) = i;
				}
				indexed = true;
			}

			private static int Cell(float value) => Mathf.FloorToInt(value / CellSize);

			/// <summary>
			/// A cell's key: its two coordinates folded into one int (16 bits each, so cells a 65,536-cell span apart share a
			/// key, which only lengthens a chain), never the map's empty key.
			/// </summary>
			private static int Key(int x, int z)
			{
				int key = (x << 16) | (z & 0xFFFF);
				return key == FishMMO.Core.CellMap<int>.EmptyKey ? key + 1 : key;
			}

			/// <summary>
			/// True when a recorded character (a player, when <paramref name="playersOnly"/>) lies inside the box
			/// [<paramref name="min"/>, <paramref name="max"/>]; with <paramref name="radius"/> above zero, only one within that
			/// distance of <paramref name="center"/> across the ground counts as well.
			/// </summary>
			public bool Any(Vector3 min, Vector3 max, bool playersOnly, Vector3 center, float radius)
			{
				if (Count == 0)
				{
					return false;
				}
				float radiusSquared = radius * radius;
				int x0 = Cell(min.x), x1 = Cell(max.x), z0 = Cell(min.z), z1 = Cell(max.z);
				long cells = (long)(x1 - x0 + 1) * (z1 - z0 + 1);
				if (cells > Count)
				{
					// A query wider than the crowd: the packed list is cheaper than its cells.
					for (int i = 0; i < Count; i++)
					{
						if (Matches(i, min, max, playersOnly, center, radiusSquared))
						{
							return true;
						}
					}
					return false;
				}
				EnsureIndexed();
				for (int x = x0; x <= x1; x++)
				{
					for (int z = z0; z <= z1; z++)
					{
						int slot = heads.IndexOf(Key(x, z));
						if (slot < 0)
						{
							continue;
						}
						for (int i = heads.At(slot); i >= 0; i = next[i])
						{
							if (Matches(i, min, max, playersOnly, center, radiusSquared))
							{
								return true;
							}
						}
					}
				}
				return false;
			}

			/// <summary>
			/// Adds the places of the players recorded inside the box [<paramref name="min"/>, <paramref name="max"/>] to
			/// <paramref name="into"/>, in the order they were recorded.
			/// </summary>
			public void CollectPlayers(Vector3 min, Vector3 max, List<int> into)
			{
				Vector3[] at = positions;
				bool[] isPlayer = players;
				for (int i = 0; i < Count; i++)
				{
					Vector3 p = at[i];
					if (isPlayer[i] && p.x >= min.x && p.x <= max.x && p.z >= min.z && p.z <= max.z && p.y >= min.y && p.y <= max.y)
					{
						into.Add(i);
					}
				}
			}

			/// <summary>Adds every recorded player's position to <paramref name="into"/>.</summary>
			public int CopyPlayers(List<Vector3> into)
			{
				int added = 0;
				for (int i = 0; i < Count; i++)
				{
					if (players[i])
					{
						into.Add(positions[i]);
						added++;
					}
				}
				return added;
			}

			private bool Matches(int i, Vector3 min, Vector3 max, bool playersOnly, Vector3 center, float radiusSquared)
			{
				if (playersOnly && !players[i])
				{
					return false;
				}
				Vector3 p = positions[i];
				if (p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y || p.z < min.z || p.z > max.z)
				{
					return false;
				}
				if (radiusSquared > 0f)
				{
					float dx = p.x - center.x, dz = p.z - center.z;
					return dx * dx + dz * dz <= radiusSquared;
				}
				return true;
			}
		}

		/// <summary>Empties every scene's grid: the start of a recording pass.</summary>
		internal static void BeginRecordingPass()
		{
			foreach (KeyValuePair<SceneHandle, RecordedGrid> pair in gridByScene)
			{
				pair.Value.Clear();
			}
		}

		/// <summary>Puts a character just recorded into its scene's grid.</summary>
		internal static void NoteRecorded(CharacterPositionHistory history, SceneHandle scene, Vector3 position)
		{
			GridFor(scene).Add(history, position, history.IsPlayer);
		}

		/// <summary>
		/// The scene's grid, made when it has none: a history keeps the one it was given and asks again only when its scene or
		/// <see cref="GridGeneration"/> changes (a grid is dropped only with its scene, or with all the others by <see cref="Clear"/>).
		/// </summary>
		internal static RecordedGrid GridFor(SceneHandle scene)
		{
			if (!gridByScene.TryGetValue(scene, out RecordedGrid grid))
			{
				ListenForUnloads();
				grid = new RecordedGrid();
				gridByScene[scene] = grid;
			}
			return grid;
		}

		/// <summary>The scene's grid, or null when nothing has been recorded there.</summary>
		internal static RecordedGrid GridOf(Scene scene)
			=> gridByScene.TryGetValue(scene.handle, out RecordedGrid grid) && grid.Count > 0 ? grid : null;

		/// <summary>
		/// The shared recording pass of one network loop: every character a client can aim at (observed, and every player) has
		/// its tick recorded and its place noted in its scene's grid, in one walk on a LateSerialize loop callback.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why LateSerialize, and not the character's own late fixed step.</b> By then the tick's state has been written, and
		/// <see cref="NetworkLoopManager.Tick"/> still names it, so the sample recorded for tick N is the pose tick N's state
		/// carried: exactly what a client drawing tick N saw.
		/// Every move of the tick has landed by then (inputs, platforms, the late fixed step, teleports), a
		/// napping NPC that takes no step of its own is still recorded, and one walk keeps the hit-pose batch and the scene
		/// grids that a per-character step could not.
		/// </para>
		/// <para>
		/// The hit poses the pass starts on the workers are finished at the next tick's EarlyStateUpdate.
		/// </para>
		/// </remarks>
		internal sealed class Recorder : INetworkLoopStepCallback
		{
			private static readonly Dictionary<NetworkLoopManager, Recorder> byNetworkLoopManager = new Dictionary<NetworkLoopManager, Recorder>();

			/// <summary>A recorder whose pass has not run for this long (its loop stopped) no longer answers for this process.</summary>
			private const double RunningSeconds = 1.0;

			/* One that leaves only empties its place, and the gaps are closed in order before the next pass: the last one is
			 * never moved into the gap. These lists hold every scene copy's characters, and the order a copy's are recorded in is
			 * the order its queries meet them in, so a character leaving one copy would reorder another's. */

			/// <summary>Every registered history: walked instead of <see cref="recorded"/> while a synthetic claim aims at anything.</summary>
			private readonly List<CharacterPositionHistory> all = new List<CharacterPositionHistory>();

			/// <summary>Empty places in <see cref="all"/> and in <see cref="recorded"/>.</summary>
			private int allGaps, recordedGaps;

			/// <summary>The histories a client can aim at: observed characters, and every player.</summary>
			private readonly List<CharacterPositionHistory> recorded = new List<CharacterPositionHistory>();

			/// <summary>
			/// True while a recorder runs for a live loop on this process: one whose pass ran within <see cref="RunningSeconds"/>.
			/// A loop is a plain object with no destroyed state, so a recorder left by a stopped server (a finished play-mode
			/// run) is told apart by its pass no longer running.
			/// </summary>
			public static bool AnyRunning
			{
				get
				{
					long now = Stopwatch.GetTimestamp();
					foreach (Recorder recorder in byNetworkLoopManager.Values)
					{
						if (recorder.IsRunning(now))
						{
							return true;
						}
					}
					return false;
				}
			}

			public static Recorder For(NetworkLoopManager networkLoopManager)
			{
				networkLoopManager = NetworkLanes.Clock(networkLoopManager);
				if (!byNetworkLoopManager.TryGetValue(networkLoopManager, out Recorder recorder))
				{
					// A stopped loop (a finished play-mode run) leaves its recorder behind; drop the empty ones that no longer run first.
					long now = Stopwatch.GetTimestamp();
					List<NetworkLoopManager> dead = null;
					foreach (KeyValuePair<NetworkLoopManager, Recorder> pair in byNetworkLoopManager)
					{
						if (!pair.Value.IsRunning(now) && pair.Value.all.Count == pair.Value.allGaps)
						{
							(dead ??= new List<NetworkLoopManager>()).Add(pair.Key);
						}
					}
					if (dead != null)
					{
						foreach (NetworkLoopManager key in dead)
						{
							NetworkLanes.Unregister(key, byNetworkLoopManager[key]);
							byNetworkLoopManager.Remove(key);
						}
					}
					recorder = new Recorder { networkLoopManager = networkLoopManager };
					byNetworkLoopManager[networkLoopManager] = recorder;
					NetworkLanes.Register(networkLoopManager, recorder);
					if (!NetworkLanes.IsSplit)
					{
						ObserverStreamingRegistry.SetCompanion(networkLoopManager, recorder.RecordOnce, HitPoseBatch.FinishProbes);
					}
				}
				return recorder;
			}

			/// <summary>The loop whose ticks this recorder records; every history in it shares it.</summary>
			private NetworkLoopManager networkLoopManager;

			/// <summary>The <see cref="Stopwatch"/> time of the last pass, or 0 before the first.</summary>
			private long lastPassAt;

			/// <summary>Whether this recorder's pass ran within <see cref="RunningSeconds"/> of <paramref name="now"/>.</summary>
			private bool IsRunning(long now) => lastPassAt != 0 && now - lastPassAt <= (long)(RunningSeconds * Stopwatch.Frequency);

			/// <inheritdoc/>
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate | NetworkLoopSteps.LateSerialize;

			/// <summary>
			/// EarlyStateUpdate: the last pass's hit poses, stepped on the workers into this tick's start, are finished before
			/// anything simulates. LateSerialize: the recorder's turn after the state flush.
			/// </summary>
			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
			{
				if (networkLoopStep == NetworkLoopSteps.EarlyStateUpdate)
				{
					HitPoseBatch.Complete();
					return;
				}
				PostTick();
			}

			public void Add(CharacterPositionHistory history)
			{
				if (history.RecorderAllIndex >= 0)
				{
					return;
				}
				history.RecorderAllIndex = all.Count;
				all.Add(history);
			}

			public void Remove(CharacterPositionHistory history)
			{
				SetRecorded(history, false);
				int index = history.RecorderAllIndex;
				if (index < 0)
				{
					return;
				}
				all[index] = null;
				allGaps++;
				history.RecorderAllIndex = -1;
			}

			public void SetRecorded(CharacterPositionHistory history, bool recordedNow)
			{
				int index = history.RecorderRecordedIndex;
				if (recordedNow)
				{
					if (index < 0)
					{
						history.RecorderRecordedIndex = recorded.Count;
						recorded.Add(history);
					}
					return;
				}
				if (index < 0)
				{
					return;
				}
				recorded[index] = null;
				recordedGaps++;
				history.RecorderRecordedIndex = -1;
			}

			/// <summary>Closes the gaps left since the last pass; those left keep their order. Never during a pass.</summary>
			internal void CloseGaps()
			{
				if (allGaps > 0)
				{
					int kept = 0;
					for (int i = 0; i < all.Count; i++)
					{
						CharacterPositionHistory history = all[i];
						if (history is null)
						{
							continue;
						}
						all[kept] = history;
						history.RecorderAllIndex = kept++;
					}
					all.RemoveRange(kept, all.Count - kept);
					allGaps = 0;
				}
				if (recordedGaps > 0)
				{
					int kept = 0;
					for (int i = 0; i < recorded.Count; i++)
					{
						CharacterPositionHistory history = recorded[i];
						if (history is null)
						{
							continue;
						}
						recorded[kept] = history;
						history.RecorderRecordedIndex = kept++;
					}
					recorded.RemoveRange(kept, recorded.Count - kept);
					recordedGaps = 0;
				}
			}

			/// <summary>The histories a pass would record, in its order, for tests.</summary>
			internal IReadOnlyList<CharacterPositionHistory> Recorded => recorded;

			/// <summary>Every history here, in order, for tests.</summary>
			internal IReadOnlyList<CharacterPositionHistory> All => all;

			/// <summary>
			/// The recorder's turn in LateSerialize. When the visibility ranking still has its own turn to come (callbacks of one
			/// step run in registration order), the pass is left to run beside it, while the workers rank
			/// (<see cref="ObserverStreamingRegistry.SetCompanion"/>); the ranking's turn always runs it. Nothing between the two
			/// turns reads what the pass records. On a server split into lanes the pass runs beside the lanes' writing instead,
			/// which reads nothing it records and moves nothing it reads.
			/// </summary>
			private void PostTick()
			{
				if (NetworkLanes.Beside(recordNow ??= RecordNow))
				{
					return;
				}
				if (!ObserverStreamingRegistry.RunsCompanionLater(networkLoopManager))
				{
					RecordNow();
				}
			}

			private Action recordNow;

			private void RecordNow()
			{
				try
				{
					RecordOnce();
				}
				finally
				{
					// Whatever comes next in the step may move colliders.
					HitPoseBatch.FinishProbes();
				}
			}

			private uint recordedOn;
			private bool hasRecorded;

			/// <summary>Records this tick, unless it has been recorded already.</summary>
			private void RecordOnce()
			{
				if (networkLoopManager is null)
				{
					return;
				}
				uint tick = LagCompensationTick.ServerTickDomain(networkLoopManager);
				if (hasRecorded && recordedOn == tick)
				{
					return;
				}
				hasRecorded = true;
				recordedOn = tick;
				lastPassAt = Stopwatch.GetTimestamp();
				// Timed as the lag-compensation spot of the tick (TickPhaseClock; inert while it is off).
				TickPhaseClock.Stamp recordStart = TickPhaseClock.Now();
				try
				{
					RecordPass();
				}
				finally
				{
					TickPhaseClock.AddSpot(TickPhaseClock.Spot.LagCompensation, recordStart);
				}
			}

			/// <summary>
			/// True while a recording pass runs with <see cref="HitPoseBatch.Parallel"/> on: each history queues its hit pose
			/// for the batch instead of stepping it.
			/// </summary>
			internal static bool BatchingPoses;

			private void RecordPass()
			{
				// The last pass's poses are finished before this one records over them (EarlyStateUpdate normally has).
				HitPoseBatch.Complete();
				CloseGaps();
				BeginRecordingPass();
				BatchingPoses = HitPoseBatch.Parallel;
				try
				{
					RecordEach();
				}
				finally
				{
					BatchingPoses = false;
					HitPoseBatch.Schedule();
				}
			}

			private void RecordEach()
			{
				NetworkLoopManager clock = networkLoopManager;
				if (clock == null)
				{
					return;
				}
				// Read once for the pass: every history here shares this loop, and the getters cost a call each per character.
				uint tick = LagCompensationTick.ServerTickDomain(clock);
				float tickDelta = (float)clock.TickDelta();
				// The hit poses' tick, length, easing factors and probe settings, once for every character the pass prepares.
				HitPoseBatch.Begin(tick, tickDelta);
				List<CharacterPositionHistory> list = LagCompensationTick.ClaimOverride != null ? all : recorded;
				for (int i = 0; i < list.Count; i++)
				{
					CharacterPositionHistory history = list[i];
					// A plain reference check: the engine's destroyed-object check cost a call per character, and a history
					// leaves the lists when its server stops (OnStopServer), before it is destroyed.
					if (history is null)
					{
						continue;
					}
					try
					{
						history.RecordPassTick(tick, tickDelta);
					}
					catch (Exception ex)
					{
						if (history == null)
						{
							// Destroyed without its server stopping: it leaves the lists.
							Remove(history);
							continue;
						}
						Log.Error("LagCompensationRegistry", $"Recording a character's tick failed. {ex}");
					}
				}
			}
		}

		#endregion

		/// <summary>
		/// True when any recorded character in <paramref name="scene"/> stood within <paramref name="reach"/> metres of
		/// <paramref name="point"/> across the ground (x and z) at the last recording pass: what lets something that only
		/// matters to a character near it (a ship's hull collider, FloatingBoats) stand down where none is. Recorded means a
		/// character a client can see (observed, or a player): one nobody observes moves for nobody, and is met again, as
		/// before, the tick a player comes near enough to see it. The grid is a tick old, which the caller's own reach covers.
		/// </summary>
		public static bool AnyWithin(Scene scene, Vector3 point, float reach)
		{
			RecordedGrid grid = GridOf(scene);
			if (grid == null || !(reach >= 0f))
			{
				return false;
			}
			Vector3 extent = new Vector3(reach, float.PositiveInfinity, reach);
			return grid.Any(point - extent, point + extent, false, point, Mathf.Max(reach, 1e-3f));
		}

		/// <summary>
		/// Whether a player stood within <paramref name="reach"/> metres of <paramref name="point"/> across the ground (x and z)
		/// at the last recording pass, as an answer that can be trusted: false when nothing is recording on this process, so no
		/// answer exists. Every player is recorded every tick while a recorder runs, so an empty grid then means no player.
		/// </summary>
		/// <param name="scene">The scene instance to look in.</param>
		/// <param name="point">The centre of the circle.</param>
		/// <param name="reach">The circle's radius, in metres.</param>
		/// <param name="any">True when a player is inside the circle; meaningful only when the method returns true.</param>
		/// <returns>True when the question has an answer.</returns>
		public static bool TryAnyPlayerWithin(Scene scene, Vector3 point, float reach, out bool any)
			=> TryAnyPlayerWithin(scene, point, reach, Recorder.AnyRunning, out any);

		/// <summary>
		/// Adds the position of every player recorded in <paramref name="scene"/> at the last recording pass to
		/// <paramref name="into"/>, and says whether that is an answer: false when nothing is recording on this process.
		/// </summary>
		/// <param name="scene">The scene instance.</param>
		/// <param name="into">Where the positions go; not cleared first.</param>
		/// <returns>True when the list is an answer (possibly empty).</returns>
		public static bool TryCopyPlayerPositions(Scene scene, List<Vector3> into)
		{
			if (!Recorder.AnyRunning)
			{
				return false;
			}
			GridOf(scene)?.CopyPlayers(into);
			return true;
		}

		/// <summary>The rule behind <see cref="TryAnyPlayerWithin(Scene, Vector3, float, out bool)"/>, with whether anything is
		/// recording passed in, so it can be tested without a running loop.</summary>
		internal static bool TryAnyPlayerWithin(Scene scene, Vector3 point, float reach, bool recording, out bool any)
		{
			any = false;
			if (!recording || !(reach >= 0f))
			{
				return false;
			}
			RecordedGrid grid = GridOf(scene);
			if (grid != null)
			{
				Vector3 extent = new Vector3(reach, float.PositiveInfinity, reach);
				any = grid.Any(point - extent, point + extent, true, point, Mathf.Max(reach, 1e-3f));
			}
			return true;
		}

		/// <summary>
		/// True when a player stood within <paramref name="bounds"/> grown by <paramref name="margin"/> at the last recording
		/// pass: what lets a region's trigger skip its physics overlap while no player can be inside it.
		/// </summary>
		public static bool AnyPlayerWithin(Scene scene, Bounds bounds, float margin)
		{
			RecordedGrid grid = GridOf(scene);
			if (grid == null)
			{
				return false;
			}
			Vector3 grow = new Vector3(margin, margin, margin);
			return grid.Any(bounds.min - grow, bounds.max + grow, true, default, 0f);
		}

		/// <summary>True when a player was recorded in <paramref name="scene"/> at all at the last recording pass.</summary>
		public static bool AnyPlayerIn(Scene scene)
		{
			RecordedGrid grid = GridOf(scene);
			return grid != null && grid.PlayerCount > 0;
		}

		/// <summary>Clears the registry. For test teardown.</summary>
		internal static void Clear()
		{
			byScene.Clear();
			CharacterContacts.Clear();
			gridByScene.Clear();
			GridGeneration++;
			rewound.Clear();
			scopeOpen = false;
		}

		/// <summary>
		/// Displaces every character in <paramref name="scene"/> to where it was at
		/// <paramref name="tick"/>, until the returned scope is disposed.
		/// </summary>
		/// <param name="scene">Scene whose characters should be rewound.</param>
		/// <param name="tick">Server tick to resolve against.</param>
		/// <param name="exclude">Character to leave in place — normally the caster.</param>
		public static RewindScope Rewind(Scene scene, RewindTarget target, ICharacter exclude = null)
		{
			return Rewind(scene, target, exclude, default, float.PositiveInfinity);
		}

		/// <summary>
		/// How far a character can have been from where it stands now at any moment a rewind may reach back to, metres:
		/// the margin a bounded rewind adds round its query so nobody who could have been in it is left out.
		/// </summary>
		public const float RewindReach = 20f;

		/// <summary>
		/// <see cref="Rewind(Scene, RewindTarget, ICharacter)"/>, for a query that only looks within
		/// <paramref name="radius"/> of <paramref name="center"/>: only the characters standing within that radius plus
		/// <see cref="RewindReach"/> are moved.
		/// </summary>
		/// <remarks>
		/// Every step of every player-cast object rewound EVERY character in the scene and synced physics twice, to test a
		/// segment a few decimetres long. A character farther away than it could have travelled in the rewind window
		/// cannot be in the query at either position, so it is left where it stands; and when nobody is near, nothing is
		/// moved and nothing is synced at all.
		/// </remarks>
		public static RewindScope Rewind(Scene scene, RewindTarget target, ICharacter exclude, Vector3 center, float radius)
		{
			if (scopeOpen || Here.View != null)
			{
				/* A nested rewind would capture already-displaced positions as the restore target
				 * and strand every character in the past when the inner scope closed. Returning an
				 * inactive scope means the inner query runs against the outer rewind, which is the
				 * only sane interpretation. */
				return default;
			}

			/* Only the characters recorded at the last pass: they are the ones with a live ring (an unobserved NPC's ring is
			 * stale, and rewinding it would stand it where it was when last seen). The grid holds them packed with the place
			 * they were recorded, so a bounded rewind discards the far ones without reading a transform. */
			RecordedGrid grid = GridOf(scene);
			if (grid == null)
			{
				return default;
			}

			Transform excludeTransform = exclude?.Transform;
			rewound.Clear();
			bool bounded = !float.IsInfinity(radius) && !float.IsNaN(radius);
			float reach = bounded ? radius + RewindReach : 0f;
			float reachSqr = reach * reach;
			float recordedReach = reach + RecordedSlack;
			float recordedReachSqr = recordedReach * recordedReach;

			/* A throw part-way through leaves everything displaced SO FAR stranded in the past with no
			 * scope to restore it — the characters simply stay where they were half a second ago, for
			 * good. Putting them back before the exception escapes is the only correct handling; the
			 * caller still sees the throw. */
			try
			{
				for (int i = 0; i < grid.Count; i++)
				{
					if (bounded && (grid.PositionAt(i) - center).sqrMagnitude > recordedReachSqr)
					{
						continue;
					}
					CharacterPositionHistory history = grid.HistoryAt(i);
					if (history == null || history.transform == excludeTransform)
					{
						continue;
					}
					if (bounded && (history.transform.position - center).sqrMagnitude > reachSqr)
					{
						continue;
					}
					if (history.Rewind(target))
					{
						rewound.Add(history);
					}
				}
			}
			catch
			{
				RestoreAll();
				throw;
			}

			if (rewound.Count == 0)
			{
				return default;
			}

			// Colliders follow transforms only at a sync point. Without this the query runs against
			// the pre-rewind collider positions and the whole scope silently does nothing.
			Physics.SyncTransforms();
			RewindsOpened++;
			scopeOpen = true;
			return new RewindScope(true);
		}

		/// <summary>Returns every displaced character to its live position.</summary>
		/// <remarks>
		/// <para>
		/// <b>Every character is restored even if one of them cannot be.</b> A single throw part-way
		/// through this loop used to abandon the rest of the list, so the characters after the failure
		/// stayed displaced permanently. Each restore is therefore isolated: one bad entry costs that
		/// one character's position, not everybody's.
		/// </para>
		/// <para>
		/// <b>And the scope is closed whatever happens.</b> Without the <c>finally</c>,
		/// <see cref="scopeOpen"/> stayed true after a throw, every subsequent
		/// <see cref="Rewind(Scene, RewindTarget, ICharacter)"/> took the nested-scope branch and
		/// returned an inactive scope, and from that moment on every hit in the process resolved
		/// against live positions — silently, with no log and no way to recover short of a restart.
		/// A mechanism whose failure mode is "quietly stop working forever" has to be the one that
		/// cannot fail.
		/// </para>
		/// </remarks>
		private static void RestoreAll()
		{
			try
			{
				for (int i = 0; i < rewound.Count; i++)
				{
					try
					{
						rewound[i]?.Restore();
					}
					catch (Exception ex)
					{
						Log.Error("LagCompensationRegistry",
							$"Failed to restore a rewound character; it may be left displaced. {ex}");
					}
				}
			}
			finally
			{
				rewound.Clear();
				Physics.SyncTransforms();
				scopeOpen = false;
			}
		}

		/// <summary>
		/// Holds characters displaced for the duration of a <see langword="using"/> block.
		/// </summary>
		public readonly struct RewindScope : IDisposable
		{
			private readonly bool active;

			internal RewindScope(bool active) => this.active = active;

			/// <summary>True when characters were actually displaced.</summary>
			public bool Active => active;

			/// <summary>Restores every displaced character.</summary>
			public void Dispose()
			{
				if (active)
				{
					RestoreAll();
				}
			}
		}
	}
}
