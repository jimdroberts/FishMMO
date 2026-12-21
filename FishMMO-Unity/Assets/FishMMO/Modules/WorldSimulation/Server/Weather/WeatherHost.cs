using System;
using System.Collections.Generic;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;

namespace FishMMO.Server.Implementation.World.SceneServer.Weather
{
	/// <summary>
	/// The scene server's weather: one timeline per hosted world scene, its own storms
	/// (<see cref="StormSchedule"/>), surface cover and climate offsets, and the state that keeps
	/// clients in step (<see cref="WeatherTimelineState"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Clients evaluate the same timeline against the same tick, so the only traffic is the scene's
	/// timeline object: its spawn carries the whole timeline to every client in the scene, one who
	/// arrives later too, and each edit is written to it as it is made. Edits in one frame are
	/// batched into one revision.
	/// </para>
	/// <para>
	/// <b>Nothing of the scene's own weather is sent.</b> Its storms and its ground are pure functions
	/// of the world's seed, the scene and the world clock (<see cref="StormSchedule"/>,
	/// <see cref="GroundCover"/>), worked out by the server and by each client alike; a restart, a
	/// join or a set of the clock lands every side on the same storms and the same ground. Only what
	/// a person did — an admin's storm, the air an admin added, the director's switch — is sent.
	/// </para>
	/// <para>
	/// <b>One scene per frame.</b> Each scene's pass — prune, climate, cover, director — runs about
	/// once a second as before, but the scenes take turns across the frames of that second instead
	/// of all landing on one (see <see cref="ScenePassesThisFrame"/>). A pass samples the weather
	/// and the biomes at a dozen or more points, so the one-frame version cost that many times the
	/// scene count on a single frame. Each pass is also isolated: one scene that throws is
	/// reported to its own fault log and cannot skip the scenes after it or the frame's flush.
	/// Nothing reads one scene's weather against another's, so no consumer depends on them
	/// updating together: every timeline, climate offset and cover value is per scene, and the
	/// timeline events have no subscribers that compare scenes.
	/// </para>
	/// </remarks>
	public sealed class WeatherHost : IWeatherService
	{
		/// <summary>How often each scene's pass runs.</summary>
		public const float ScenePassSeconds = 1f;
		/// <summary>
		/// The frame rate the scene rotation is sized for: at or above it every scene gets its pass
		/// once per <see cref="ScenePassSeconds"/>; below it passes slow in proportion, never burst.
		/// </summary>
		public const int MinimumFramesPerScenePass = 30;

		private sealed class SceneWeather
		{
			public Scene Scene;
			public WorldSceneSettings Settings;
			public WeatherTimeline Timeline;
			/// <summary>The dice for the size of a storm an admin starts without saying (sent, so it need not be pure).</summary>
			public DeterministicRNG Rng;
			/// <summary>The next id for a storm an admin or a script starts: always below <see cref="StormSchedule.FirstID"/>.</summary>
			public ushort NextCellID = 1;
			/// <summary>The scene's ground, worked out from the world time.</summary>
			public readonly SceneCover Cover = new SceneCover();
			/// <summary>The scene's timeline object, which carries it to the clients; null until it has spawned.</summary>
			public WeatherTimelineState State;
			/// <summary>Set when the scene's timeline object could not be spawned: it is not tried again every pass.</summary>
			public bool StateRefused;
			/// <summary>Edits are waiting for this frame's flush to move the revision.</summary>
			public bool HasPending;
			/// <summary>The scene's storms and ground being worked out for the first time (<see cref="PrepareScenes"/>); null before and after.</summary>
			public IEnumerator<bool> Preparing;
			public bool Prepared;
			/// <summary>When, on the host's clock, this scene's pass last ran (or it was added).</summary>
			public double LastPassAt;
			/// <summary>Set when the scene unloads, so a flush already queued for it is dropped.</summary>
			public bool Removed;
			/// <summary>Fault logs for this scene's pass and flush, created on the first failure.</summary>
			public RepeatingFaultLog PassFaults;
			public RepeatingFaultLog FlushFaults;
		}

		private readonly CoreManager networkManager;
		private readonly Dictionary<SceneHandle, SceneWeather> scenes = new Dictionary<SceneHandle, SceneWeather>();

		/// <summary>The scenes in the order their passes take turns.</summary>
		private readonly List<SceneWeather> rotation = new List<SceneWeather>();

		/// <summary>The timelines of each scene file's copies (<see cref="WeatherTimeline.Copies"/>), by its path.</summary>
		private readonly Dictionary<string, List<WeatherTimeline>> copies = new Dictionary<string, List<WeatherTimeline>>(FishMMO.Core.KeyComparers.For<string>());

		/// <summary>The most a frame spends on <see cref="PrepareScenes"/>, milliseconds.</summary>
		public const double PrepareMilliseconds = 2.0;

		/// <summary>The next scene in <see cref="rotation"/> to run its pass.</summary>
		private int rotationCursor;

		/// <summary>Scene passes owed; see <see cref="ScenePassesThisFrame"/>.</summary>
		private float passCredits;

		/// <summary>Seconds of game time since this host started, advanced by each tick.</summary>
		private double clock;

		/// <summary>Scenes with edits waiting for this frame's flush, in the order they queued.</summary>
		private readonly List<SceneWeather> flushList = new List<SceneWeather>();

		/// <summary>The schedule's storms born on a pass, to announce.</summary>
		private readonly List<StormCell> born = new List<StormCell>();

		public WeatherHost(INetworkManagerWrapper network)
		{
			if (network == null)
			{
				throw new ArgumentNullException(nameof(network));
			}
			networkManager = network.NetworkManager;
		}

		private uint NowTick => networkManager.NetworkLoopManager.Tick;

		/// <summary>World seconds now, by a scene's timeline (the world clock, at the pace an admin set).</summary>
		private double NowSeconds(SceneWeather sw) => sw.Timeline.WorldSecondsAt(NowTick);

		// ── Lifecycle ─────────────────────────────────────────────────

		public void Start()
		{
			WeatherTimelines.Clear();
			NetworkScenes.SceneOpened += SceneManager_OnLoadEnd;
			NetworkScenes.SceneClosed += SceneManager_OnUnloadEnd;
			for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
			{
				TryAddScene(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i));
			}
		}

		public void Stop()
		{
			NetworkScenes.SceneOpened -= SceneManager_OnLoadEnd;
			NetworkScenes.SceneClosed -= SceneManager_OnUnloadEnd;
			foreach (SceneWeather sw in scenes.Values)
			{
				SceneStateObjects.Despawn(sw.State);
				sw.State = null;
			}
			scenes.Clear();
			copies.Clear();
			rotation.Clear();
			rotationCursor = 0;
			passCredits = 0f;
			flushList.Clear();
			WeatherTimelines.Clear();
		}

		/// <summary>A scene this server opened has loaded (<see cref="NetworkScenes.SceneOpened"/>, FishNet's <c>OnLoadEnd</c>).</summary>
		private void SceneManager_OnLoadEnd(Scene scene, uint sceneHandle)
		{
			TryAddScene(scene);
		}

		/// <summary>
		/// A scene this server opened has unloaded (<see cref="NetworkScenes.SceneClosed"/>, FishNet's <c>OnUnloadEnd</c>). The
		/// scene is gone: only its handle is read. Its timeline object went with it.
		/// </summary>
		private void SceneManager_OnUnloadEnd(Scene scene, uint sceneHandle)
		{
			if (scenes.TryGetValue(scene.handle, out SceneWeather sw))
			{
				WeatherTimelines.Unregister(sw.Scene);
				scenes.Remove(scene.handle);
				RemoveFromRotation(sw);
				RemoveCopy(sw.Timeline);
				sw.Removed = true;
				sw.State = null;
				flushList.Remove(sw);
			}
		}

		private void TryAddScene(Scene scene)
		{
			if (!scene.IsValid() || scenes.ContainsKey(scene.handle) || !WorldSceneSettings.TryGetForScene(scene, out WorldSceneSettings settings))
			{
				return;
			}
			WeatherSceneMode mode = WeatherField.ResolveMode(settings, scene.name);
			// The scene's own seed, and nothing else. It used to mix in the scene handle and
			// Environment.TickCount, which meant the weather was different after every restart and
			// could not be worked out from the clock — the opposite of what the driver needs. The
			// name is stable, and the world seed on the solar system is what varies a world's
			// climate history.
			uint seed = unchecked((uint)scene.name.GetDeterministicHashCode() ^ WeatherDriver.WorldSeed);
			var timeline = new WeatherTimeline
			{
				SceneName = scene.name,
				Seed = seed,
				SceneMode = mode,
				TickDelta = networkManager.NetworkLoopManager.TickDelta(),
			};
			// The rectangle the scene's own storms are born in and its cover is read over: measured here, and carried to the
			// clients, so a client works its storms out over the same ground whatever of the scene it has loaded.
			timeline.Area = SceneCoverSampling.TryGetArea(settings, scene, out Rect area) ? area : default;
			timeline.Director = settings.WeatherDirector() && mode == WeatherSceneMode.Own;
			timeline.LatitudeDegrees = settings.Latitude();
			timeline.LongitudeDegrees = settings.Longitude();
			var sw = new SceneWeather
			{
				Scene = scene,
				Settings = settings,
				Timeline = timeline,
				Rng = new DeterministicRNG(unchecked((int)seed)),
			};
			sw.LastPassAt = clock;
			if (!string.IsNullOrEmpty(scene.path))
			{
				if (!copies.TryGetValue(scene.path, out List<WeatherTimeline> sameFile))
				{
					copies[scene.path] = sameFile = new List<WeatherTimeline>();
				}
				sameFile.Add(timeline);
				timeline.Copies = sameFile;
			}
			scenes[scene.handle] = sw;
			rotation.Add(sw);
			WeatherTimelines.Register(scene, timeline);
			_ = Log.Debug("WeatherHost", $"Weather for {scene.name} (handle {scene.handle}): {mode}, director {(timeline.Director ? "on" : "off")}.");
			EnsureState(sw);
		}

		private void RemoveCopy(WeatherTimeline timeline)
		{
			foreach (KeyValuePair<string, List<WeatherTimeline>> file in copies)
			{
				if (file.Value.Remove(timeline))
				{
					if (file.Value.Count == 0)
					{
						copies.Remove(file.Key);
					}
					return;
				}
			}
		}

		// ── Clients ───────────────────────────────────────────────────

		/// <summary>
		/// Spawns a scene's timeline object, with the whole timeline as its opening values, once the server runs and the
		/// scene is one Nucleus opened. Tried as the scene is added and again on each of its passes until it has spawned
		/// (the scenes found at start may be added before the server starts).
		/// </summary>
		/// <remarks>
		/// Where and when the scene is goes with the spawn and is not written again: worked out here first, from the world
		/// clock, so a client that has no anchor yet still drives the server's weather.
		/// </remarks>
		private void EnsureState(SceneWeather sw)
		{
			if (sw.State != null || sw.StateRefused || sw.Removed || networkManager == null ||
				!networkManager.TransportManager.IsServerStarted || !NetworkScenes.TryGetSceneHandle(sw.Scene, out _))
			{
				return;
			}
			if (!SceneStateObjects.TryRent(out WeatherTimelineState state))
			{
				// No prefab carries it (reported once): the scene's weather runs here, and its clients see none of it.
				sw.StateRefused = true;
				return;
			}
			if (sw.Settings != null && WorldClock.Shared.HasAnchor)
			{
				uint now = NowTick;
				DriveWeather(sw, now, WorldClock.Shared.WorldHoursAt(now));
			}
			state.Write(sw.Timeline);
			if (SceneStateObjects.Spawn(state, sw.Scene))
			{
				sw.State = state;
			}
			else
			{
				sw.StateRefused = true;
			}
		}

		/// <summary>Notes a scene's edits for this frame's flush, which moves its revision once for all of them.</summary>
		private void MarkPending(SceneWeather sw)
		{
			if (!sw.HasPending)
			{
				sw.HasPending = true;
				flushList.Add(sw);
			}
		}

		private void QueueCell(SceneWeather sw, StormCell cell, bool isNew)
		{
			sw.Timeline.UpsertCell(cell);
			if (sw.State != null)
			{
				sw.State.WriteCell(cell);
			}
			MarkPending(sw);
			if (isNew)
			{
				WeatherEvents.RaiseCellSpawned(sw.Scene, cell);
			}
		}

		private void QueueAir(SceneWeather sw, AirOffsetEntry air)
		{
			sw.Timeline.ReplaceAir(air);
			if (sw.State != null)
			{
				sw.State.WriteAir(sw.Timeline);
			}
			MarkPending(sw);
		}

		private void QueueDirector(SceneWeather sw, bool enabled)
		{
			sw.Timeline.Director = enabled;
			if (sw.State != null)
			{
				sw.State.WriteDirector(enabled);
			}
			MarkPending(sw);
		}

		/// <summary>
		/// Moves each scene's revision once for the frame's batch of edits, which were written to its timeline object as they
		/// were made, and tells the scene's listeners.
		/// </summary>
		/// <remarks>
		/// Each scene is isolated, like its pass. The batch is taken off the scene first, so a listener that throws is not
		/// called again every frame under a fresh revision. Anything queued while flushing — a timeline listener making an
		/// edit — waits for the next frame.
		/// </remarks>
		private void Flush()
		{
			int count = flushList.Count;
			if (count < 1)
			{
				return;
			}
			for (int i = 0; i < count; i++)
			{
				SceneWeather sw = flushList[i];
				if (sw.Removed || !sw.HasPending)
				{
					continue;
				}
				sw.HasPending = false;
				sw.Timeline.Revision++;
				try
				{
					if (sw.State != null)
					{
						sw.State.WriteRevision(sw.Timeline.Revision);
					}
					WeatherEvents.RaiseTimelineChanged(sw.Scene, sw.Timeline);
					sw.FlushFaults?.ReportSuccess();
				}
				catch (Exception ex)
				{
					sw.FlushFaults ??= new RepeatingFaultLog("WeatherHost", $"Weather flush for {sw.Timeline.SceneName} (handle {sw.Scene.handle})");
					sw.FlushFaults.Report(ex, Time.realtimeSinceStartupAsDouble);
				}
			}
			flushList.RemoveRange(0, count);
		}

		// ── Tick ──────────────────────────────────────────────────────

		public void Tick(float deltaTime)
		{
			clock += deltaTime;
			PrepareScenes();

			int passes = ScenePassesThisFrame(ref passCredits, rotation.Count, deltaTime);
			for (int i = 0; i < passes && rotation.Count > 0; i++)
			{
				if (rotationCursor >= rotation.Count)
				{
					rotationCursor = 0;
				}
				RunScenePass(rotation[rotationCursor++]);
			}

			Flush();
		}

		/// <summary>
		/// How many scene passes to run this frame, so that every scene gets one about once per
		/// <see cref="ScenePassSeconds"/>, spread across the frames rather than all on one.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A token bucket: each frame earns passes in proportion to the scene count and the time
		/// that passed, and at most a whole round of them is ever owed, so a hitch does not bank a
		/// second pass for any scene. The passes run are capped at
		/// <c>ceil(scenes / <see cref="MinimumFramesPerScenePass"/>)</c> a frame — one, for thirty
		/// scenes or fewer — so the backlog after a hitch drains over the following frames instead
		/// of bursting on one.
		/// </para>
		/// <para>
		/// <b>No scene is starved.</b> The rotation takes scenes strictly in turn, and at or above
		/// <see cref="MinimumFramesPerScenePass"/> frames a second the cap allows at least a whole
		/// round a second; below it every scene still gets its turn, only less often, and its pass
		/// is handed the real time since its last one.
		/// </para>
		/// </remarks>
		/// <param name="credits">Passes owed and not yet run; carried from frame to frame.</param>
		/// <param name="sceneCount">Scenes in the rotation.</param>
		/// <param name="deltaTime">Seconds since the last frame.</param>
		/// <returns>The passes to run this frame.</returns>
		internal static int ScenePassesThisFrame(ref float credits, int sceneCount, float deltaTime)
		{
			if (sceneCount < 1)
			{
				credits = 0f;
				return 0;
			}

			credits += sceneCount * Mathf.Max(0f, deltaTime) / ScenePassSeconds;
			if (credits > sceneCount)
			{
				credits = sceneCount;
			}

			int cap = Mathf.Max(1, (sceneCount + MinimumFramesPerScenePass - 1) / MinimumFramesPerScenePass);
			int passes = Mathf.Min((int)credits, cap);
			credits -= passes;
			return passes;
		}

		/// <summary>
		/// Works a new scene's storms and ground out a little each frame, before its passes ask for them.
		/// </summary>
		/// <remarks>
		/// Both look hours back, and the first pass worked all of it out at once: some twenty milliseconds on one frame, with
		/// other scenes' players waiting. A further copy of a scene finds the first one's work (<see cref="WeatherTimeline.Copies"/>).
		/// Until it is done the scene has no storms and bare ground, as it had until its first pass.
		/// </remarks>
		private void PrepareScenes()
		{
			if (!WorldClock.Shared.HasAnchor)
			{
				// No world time to work anything out for yet.
				return;
			}
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			long until = started + (long)(PrepareMilliseconds / 1000.0 * System.Diagnostics.Stopwatch.Frequency);
			for (int i = 0; i < rotation.Count; i++)
			{
				SceneWeather sw = rotation[i];
				if (sw.Prepared)
				{
					continue;
				}
				try
				{
					if (sw.Preparing == null)
					{
						if (sw.Settings == null)
						{
							sw.Prepared = true;
							continue;
						}
						uint now = NowTick;
						DriveWeather(sw, now, WorldClock.Shared.WorldHoursAt(now));
						sw.Preparing = GroundCover.Prepare(sw.Timeline, sw.Settings, sw.Scene, sw.Timeline.WorldSecondsAt(now));
					}
					// Every new scene is begun, so that no pass runs ahead of this; they are worked on in turn.
					while (System.Diagnostics.Stopwatch.GetTimestamp() < until)
					{
						if (!sw.Preparing.MoveNext())
						{
							sw.Preparing = null;
							sw.Prepared = true;
							break;
						}
					}
				}
				catch (Exception ex)
				{
					// Its passes work it out themselves, and report what is wrong if it still is.
					sw.Preparing = null;
					sw.Prepared = true;
					_ = Log.Warning("WeatherHost", $"Preparing the weather of {sw.Timeline.SceneName} (handle {sw.Scene.handle}) failed: {ex}");
				}
			}
		}

		/// <summary>
		/// One scene's pass: prune, climate, driver, its own storms and its cover, at the world's
		/// time now. A throw is reported to the scene's own fault log.
		/// </summary>
		private void RunScenePass(SceneWeather sw)
		{
			sw.LastPassAt = clock;
			if (sw.Settings == null)
			{
				return;
			}
			try
			{
				EnsureState(sw);
				uint now = NowTick;
				double worldHours = WorldClock.Shared.HasAnchor ? WorldClock.Shared.WorldHoursAt(now) : 0;
				double nowSeconds = sw.Timeline.WorldSecondsAt(now);
				sw.Timeline.Prune(now);
				if (sw.State != null)
				{
					// What the prune let go of is not handed to a client entering later; those here prune it themselves.
					sw.State.RemoveCells(sw.Timeline);
				}
				SceneClimate.Apply(sw.Settings, sw.Timeline, nowSeconds);
				DriveWeather(sw, now, worldHours);
				if (sw.Preparing != null)
				{
					return;
				}
				if (sw.Timeline.SceneMode != WeatherSceneMode.None)
				{
					// The scene's own storms of this moment, as every client works them out: nothing is sent.
					born.Clear();
					if (StormSchedule.Present(sw.Timeline, sw.Settings, sw.Scene, nowSeconds, born))
					{
						foreach (StormCell cell in born)
						{
							WeatherEvents.RaiseCellSpawned(sw.Scene, cell);
						}
						WeatherEvents.RaiseTimelineChanged(sw.Scene, sw.Timeline);
					}
					// The ground of this moment over the scene's cover points: the figure gameplay reads.
					sw.Cover.Update(sw.Timeline, sw.Settings, sw.Scene, nowSeconds);
					RetireSentFromTheFuture(sw, now);
				}
				sw.PassFaults?.ReportSuccess();
			}
			catch (Exception ex)
			{
				sw.PassFaults ??= new RepeatingFaultLog("WeatherHost", $"Weather pass for {sw.Timeline.SceneName} (handle {sw.Scene.handle})");
				sw.PassFaults.Report(ex, Time.realtimeSinceStartupAsDouble);
			}
		}

		/// <summary>Takes a scene out of the pass rotation, keeping the cursor on the scene it was on.</summary>
		private void RemoveFromRotation(SceneWeather sw)
		{
			int index = rotation.IndexOf(sw);
			if (index < 0)
			{
				return;
			}
			rotation.RemoveAt(index);
			if (index < rotationCursor)
			{
				rotationCursor--;
			}
		}

		/// <summary>
		/// Hands the weather driver where and when this scene is.
		/// </summary>
		/// <remarks>
		/// The driver is a pure function of the world clock, the place and the season, so these five
		/// numbers are the whole of what it needs — and they are carried on the timeline precisely
		/// because the timeline is what the client already has. Given them, a client works out the
		/// same highs, lows and fronts the server does without a byte being sent for the weather
		/// itself, and a player who logs in tomorrow gets the weather that was always going to be
		/// there rather than whatever the server happened to roll.
		/// </remarks>
		private static void DriveWeather(SceneWeather sw, uint tick, double worldHours)
		{
			WeatherTimeline timeline = sw.Timeline;
			timeline.WorldSecondsAtTick = worldHours * 3600.0;
			timeline.WorldSecondsTick = tick;
			timeline.LatitudeDegrees = sw.Settings.Latitude();
			timeline.LongitudeDegrees = sw.Settings.Longitude();
			timeline.Driver = sw.Timeline.SceneMode == WeatherSceneMode.Own;
		}

		/// <summary>
		/// Lets go of a storm an admin started that is born after now: the world was set back past its birth. It would
		/// hang unseen until the clock caught up, and the retirement goes out to every client like any other edit.
		/// </summary>
		private void RetireSentFromTheFuture(SceneWeather sw, uint now)
		{
			WeatherTimeline timeline = sw.Timeline;
			double nowSeconds = timeline.WorldSecondsAt(now);
			for (int i = 0; i < timeline.Cells.Count; i++)
			{
				StormCell cell = timeline.Cells[i];
				if (StormSchedule.IsScheduled(cell.ID) || cell.DecaySeconds <= nowSeconds)
				{
					continue;
				}
				if (cell.BirthSeconds > nowSeconds + timeline.LeadWorldSeconds + 1.0)
				{
					Retire(sw, ref cell, now, 1f);
					timeline.Cells[i] = cell;
				}
			}
		}

		private ushort SpawnCellInternal(SceneWeather sw, StormKind kind, Vector3 at, float radius, float extent, Vector2 velocity, float lifetimeSeconds, uint now)
		{
			WeatherTimeline timeline = sw.Timeline;
			double birth = timeline.WorldSecondsAt(now) + timeline.LeadWorldSeconds;
			ushort id = NextCellID(sw);
			if (id == 0)
			{
				return 0;
			}
			StormCell cell = StormSchedule.NewCell(id, (uint)sw.Rng.Next(), kind, new Vector2(at.x, at.z), radius, extent, velocity, lifetimeSeconds, birth);
			QueueCell(sw, cell, isNew: true);
			return cell.ID;
		}

		private static ushort NextCellID(SceneWeather sw)
		{
			// Below the schedule's ids, so a storm someone started can never be taken for one of the world's own.
			for (int guard = 0; guard < StormSchedule.FirstID; guard++)
			{
				ushort id = sw.NextCellID++;
				if (sw.NextCellID == 0 || sw.NextCellID >= StormSchedule.FirstID) sw.NextCellID = 1;
				if (id != 0 && !sw.Timeline.TryGetCell(id, out _))
				{
					return id;
				}
			}
			return 0;
		}

		private void Retire(SceneWeather sw, ref StormCell cell, uint now, float fadeSeconds)
		{
			double start = sw.Timeline.WorldSecondsAt(now) + sw.Timeline.LeadWorldSeconds;
			if (!StormSchedule.Retire(ref cell, start, fadeSeconds))
			{
				return;
			}
			QueueCell(sw, cell, isNew: false);
			WeatherEvents.RaiseCellRetired(sw.Scene, cell.ID);
		}

		// ── IWeatherService ───────────────────────────────────────────

		private bool TryGet(Scene scene, out SceneWeather sw)
		{
			return scenes.TryGetValue(scene.handle, out sw) && sw.Timeline.SceneMode != WeatherSceneMode.None;
		}

		public bool TryGetTimeline(Scene scene, out WeatherTimeline timeline)
		{
			bool found = scenes.TryGetValue(scene.handle, out SceneWeather sw);
			timeline = found ? sw.Timeline : null;
			return found;
		}

		public bool IsDirectorEnabled(Scene scene) => scenes.TryGetValue(scene.handle, out SceneWeather sw) && sw.Timeline.Director;

		public bool SetAirOffsets(Scene scene, AirOffsets offsets, float transitionSeconds)
		{
			if (!scenes.TryGetValue(scene.handle, out SceneWeather sw))
			{
				return false;
			}
			double start = NowSeconds(sw) + sw.Timeline.LeadWorldSeconds;
			// Carrying on from the air as the old wind had carried it (AirOffsetEntry.Carried): worked out here once and
			// sent, so every client's clouds and weather go on from the same place.
			WorldSceneSettings.TryGetForScene(scene, out WorldSceneSettings settings);
			QueueAir(sw, WeatherField.NextAir(sw.Timeline, settings, offsets, start, start + Mathf.Max(0f, transitionSeconds)));
			return true;
		}

		public bool TryGetAirOffsets(Scene scene, out AirOffsets offsets)
		{
			offsets = default;
			if (!scenes.TryGetValue(scene.handle, out SceneWeather sw))
			{
				return false;
			}
			// Where it is heading, not where it is: a relative change stacks onto the settled value.
			offsets = sw.Timeline.Air.To;
			return true;
		}

		public ushort SpawnCell(Scene scene, StormKind kind, Vector3 at, float radiusMeters, Vector2 velocity, float lifetimeSeconds)
		{
			if (!TryGet(scene, out SceneWeather sw) || sw.Timeline.SceneMode != WeatherSceneMode.Own)
			{
				return 0;
			}
			uint now = NowTick;
			// What is not asked for, the air where it starts decides.
			WeatherSample sample = WeatherField.Sample(sw.Timeline, sw.Settings, sw.Scene, at, now);
			// And a world with no air has none to make any storm of: refused, not spawned as nothing.
			if (!StormPhysics.CanForm(sample.Planet))
			{
				return 0;
			}
			StormPhysics.Dimensions(kind, sample.OpenColumn, sw.Rng.Range(0f, 1f), sw.Rng.Range(0f, 1f),
				out float radius, out float extent, out float lifetime);
			if (radiusMeters > 0f)
			{
				// Asked for a size: keep the kind's own proportions.
				extent *= radiusMeters / Mathf.Max(1f, radius);
				radius = radiusMeters;
			}
			if (lifetimeSeconds > 0f)
			{
				lifetime = lifetimeSeconds;
			}
			return SpawnCellInternal(sw, kind, at, radius, extent, velocity, Mathf.Max(30f, lifetime), now);
		}

		public bool SteerCell(Scene scene, ushort id, Vector3 towards, float speed)
		{
			// The world's own storms are the world clock's (StormSchedule): every side works them out, so none can be edited.
			if (StormSchedule.IsScheduled(id) || !TryGet(scene, out SceneWeather sw) || !sw.Timeline.TryGetCell(id, out int index))
			{
				return false;
			}
			StormCell cell = sw.Timeline.Cells[index];
			double start = NowSeconds(sw) + sw.Timeline.LeadWorldSeconds;
			// Re-base the motion where the cell will be when the change lands; the meander restarts from there.
			Vector2 from = cell.CentreAtSeconds(start);
			Vector2 direction = new Vector2(towards.x, towards.z) - from;
			Vector2 velocity = direction.sqrMagnitude > 1f ? direction.normalized * Mathf.Max(0f, speed) : Vector2.zero;
			cell.OriginX = from.x;
			cell.OriginZ = from.y;
			cell.VelocityX = velocity.x;
			cell.VelocityZ = velocity.y;
			cell.MotionSeconds = start;
			cell.MeanderMeters = 0f;
			QueueCell(sw, cell, isNew: false);
			return true;
		}

		public bool RetireCell(Scene scene, ushort id, float fadeSeconds)
		{
			if (StormSchedule.IsScheduled(id) || !TryGet(scene, out SceneWeather sw) || !sw.Timeline.TryGetCell(id, out int index))
			{
				return false;
			}
			StormCell cell = sw.Timeline.Cells[index];
			Retire(sw, ref cell, NowTick, fadeSeconds);
			return true;
		}

		public bool SetDirector(Scene scene, bool enabled)
		{
			if (!scenes.TryGetValue(scene.handle, out SceneWeather sw))
			{
				return false;
			}
			bool director = enabled && sw.Timeline.SceneMode == WeatherSceneMode.Own;
			if (director != sw.Timeline.Director)
			{
				// Sent: the scene's own storms start or stop on every side at once.
				QueueDirector(sw, director);
			}
			return director == enabled;
		}
	}
}
