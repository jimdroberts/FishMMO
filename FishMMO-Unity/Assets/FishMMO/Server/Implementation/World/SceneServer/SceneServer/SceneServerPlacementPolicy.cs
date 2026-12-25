using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Decides how much new scene-load work a scene server takes on, given what it is already
	/// hosting.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why this exists.</b> Scene placement is a PULL: the world server enqueues a pending scene
	/// row and every scene server races to claim it through <c>ISceneService.DequeueAsync</c>, which
	/// is a <c>FOR UPDATE SKIP LOCKED</c> take-the-oldest. Nothing in that path considers load, so
	/// whichever server's pulse timer happens to fire first wins — and it wins every race in that
	/// window, including the ones it should lose. A server that came up first, or pulses slightly
	/// out of phase with its peers, accumulates scenes while an idle peer takes none.
	/// </para>
	/// <para>
	/// <b>How this fixes it without cluster coordination.</b> Each server scales its own per-pulse
	/// dequeue budget down as its load rises. A lightly loaded server keeps claiming several scenes
	/// per pulse; a heavily loaded one claims one; a full one claims none and leaves the row for
	/// somebody with room. No server needs to see its peers, so there is no extra query on the pulse
	/// path and no way for a stale view of the cluster to make the decision wrong.
	/// </para>
	/// <para>
	/// <b>What it deliberately is not.</b> This is statistical balancing, not exact least-loaded
	/// placement. Exact placement needs every server to see every peer's live load — a per-pulse
	/// cluster query, and a decision made on data that is already out of date by the time the race
	/// is run. At a handful of scene servers hosting scenes that live for minutes to hours, the
	/// difference does not survive first contact with the stale-scene reaper, which retires idle
	/// scenes and lets placement re-level on its own.
	/// </para>
	/// <para>
	/// Pure and static so the whole decision is unit tested without a database, a pulse, or a
	/// cluster — the same shape as <c>ObserverStreamingPolicy</c>.
	/// </para>
	/// </remarks>
	public static class SceneServerPlacementPolicy
	{
		/// <summary>
		/// Scenes hosted at or below which a server keeps its full per-pulse dequeue budget.
		/// </summary>
		public static int SoftCapScenes { get; set; } = 4;

		/// <summary>
		/// Scenes hosted at or above which a server claims nothing and leaves rows for its peers.
		/// </summary>
		/// <remarks>
		/// A real capacity limit, not a balancing hint. Refusing here is correct: the row stays
		/// queued and the next server with room takes it. It cannot starve the cluster unless every
		/// server is genuinely full, which is a provisioning problem rather than a placement one —
		/// and the alternative (taking it anyway) turns that into an overloaded server instead of a
		/// visible queue.
		/// </remarks>
		public static int HardCapScenes { get; set; } = 12;

		/// <summary>
		/// Characters hosted at or below which a server keeps its full per-pulse dequeue budget.
		/// </summary>
		public static int SoftCapCharacters { get; set; } = 200;

		/// <summary>
		/// Characters hosted at or above which a server claims no new scenes.
		/// </summary>
		/// <remarks>
		/// Scene count alone is a poor proxy for load: one busy town and one empty dungeon are both
		/// "a scene". Population is what actually costs CPU and bandwidth, so both are measured and
		/// the more loaded of the two decides.
		/// </remarks>
		public static int HardCapCharacters { get; set; } = 600;

		/// <summary>Default <see cref="SoftLoad"/>, as a share of the tick budget.</summary>
		public const float DefaultSoftLoad = 0.6f;

		/// <summary>Default <see cref="HardLoad"/>, as a share of the tick budget.</summary>
		public const float DefaultHardLoad = 0.8f;

		/// <summary>Default <see cref="LoadReleaseSeconds"/>.</summary>
		public const float DefaultLoadReleaseSeconds = 30f;

		/// <summary>
		/// The load from which the server spares its main thread (<see cref="NextBusy"/>), under the brake's: the savings come
		/// before players are turned away.
		/// </summary>
		public const float BusyLoad = 0.5f;

		/// <summary>The load under which a busy server goes back to its usual pace. Lower than what the savings bring it down to.</summary>
		public const float CalmLoad = 0.35f;

		/// <summary>Whether a server that was <paramref name="busy"/> is so at <paramref name="load"/>.</summary>
		public static bool NextBusy(bool busy, double load) => busy ? load > CalmLoad : load >= BusyLoad;

		/// <summary>Default <see cref="LoadSmoothingSeconds"/>.</summary>
		public const float DefaultLoadSmoothingSeconds = 10f;

		/// <summary>
		/// Measured load (the share of the tick budget the main thread uses, see <see cref="SceneServerLoadMeter"/>) at or
		/// below which a server keeps its full per-pulse dequeue budget.
		/// </summary>
		/// <remarks>
		/// The third pressure beside scenes and characters. Counts alone cannot see what a character costs: the same number
		/// can be idle and nearly free or fighting and the whole core, so a process can sit well under its character cap and
		/// still be one more busy scene away from falling behind its ticks.
		/// </remarks>
		public static float SoftLoad { get; set; } = DefaultSoftLoad;

		/// <summary>
		/// Measured load at or above which a server is braked: it claims no new scenes and reports no room for new players
		/// (see <see cref="SceneServerLoadBrake"/>). 0 turns load placement and the brake off.
		/// </summary>
		/// <remarks>
		/// Below the point where a process spirals with room to spare: players already inside keep playing and may still
		/// start fights, so the load can rise after the brake engages, and the rest of the budget is that margin.
		/// </remarks>
		public static float HardLoad { get; set; } = DefaultHardLoad;

		/// <summary>
		/// Seconds the measured load must stay below <see cref="SoftLoad"/> (and the ticks on time) before a braked server
		/// takes work again: the hysteresis that keeps a server near the threshold from opening and closing every pulse.
		/// </summary>
		public static float LoadReleaseSeconds { get; set; } = DefaultLoadReleaseSeconds;

		/// <summary>The time constant, in seconds, the measured load is smoothed over (see <see cref="SceneServerLoadMeter"/>).</summary>
		public static float LoadSmoothingSeconds { get; set; } = DefaultLoadSmoothingSeconds;

		/// <summary>Whether measured load takes part in placement and admission at all (<see cref="HardLoad"/> above 0).</summary>
		public static bool LoadBrakeEnabled => HardLoad > 0f;

		/// <summary>Puts every setting back to its default (tests, and a configuration reload that starts over).</summary>
		public static void ResetToDefaults()
		{
			SoftCapScenes = 4;
			HardCapScenes = 12;
			SoftCapCharacters = 200;
			HardCapCharacters = 600;
			SoftLoad = DefaultSoftLoad;
			HardLoad = DefaultHardLoad;
			LoadReleaseSeconds = DefaultLoadReleaseSeconds;
			LoadSmoothingSeconds = DefaultLoadSmoothingSeconds;
		}

		/// <summary>
		/// Applies a named configuration value. Unknown keys are ignored.
		/// </summary>
		/// <remarks>
		/// Mirrors <c>ObserverStreamingPolicy.ApplySetting</c> so the scene server can push its
		/// configuration in without this type knowing what a configuration file is.
		/// </remarks>
		/// <param name="key">Configuration key.</param>
		/// <param name="value">Value to apply.</param>
		/// <returns>True when the key was recognised and applied.</returns>
		public static bool ApplySetting(string key, int value)
		{
			switch (key)
			{
				case "PlacementSoftCapScenes":
					SoftCapScenes = Mathf.Max(0, value);
					return true;
				case "PlacementHardCapScenes":
					HardCapScenes = Mathf.Max(1, value);
					return true;
				case "PlacementSoftCapCharacters":
					SoftCapCharacters = Mathf.Max(0, value);
					return true;
				case "PlacementHardCapCharacters":
					HardCapCharacters = Mathf.Max(1, value);
					return true;
				// Load thresholds are whole percents of the tick budget, so they read like the minute "Tick phases" line.
				case "PlacementSoftLoadPercent":
					SoftLoad = Mathf.Clamp(value, 0, 100) / 100f;
					return true;
				case "PlacementHardLoadPercent":
					HardLoad = Mathf.Clamp(value, 0, 100) / 100f;
					return true;
				case "PlacementLoadReleaseSeconds":
					LoadReleaseSeconds = Mathf.Max(0, value);
					return true;
				case "PlacementLoadSmoothingSeconds":
					LoadSmoothingSeconds = Mathf.Max(1, value);
					return true;
				default:
					return false;
			}
		}

		/// <summary>
		/// How many pending scenes this server should try to claim on this pulse.
		/// </summary>
		/// <param name="loadedScenes">Scenes this server currently hosts.</param>
		/// <param name="characterCount">Characters this server currently hosts.</param>
		/// <param name="maxScenesPerPulse">The configured ceiling, used when the server is idle.</param>
		/// <returns>A budget in <c>[0, maxScenesPerPulse]</c>.</returns>
		public static int ResolveDequeueBudget(int loadedScenes, int characterCount, int maxScenesPerPulse)
		{
			return ResolveDequeueBudget(loadedScenes, characterCount, 0f, false, maxScenesPerPulse);
		}

		/// <summary>
		/// How many pending scenes this server should try to claim on this pulse, its measured load included.
		/// </summary>
		/// <param name="loadedScenes">Scenes this server currently hosts.</param>
		/// <param name="characterCount">Characters this server currently hosts.</param>
		/// <param name="load">The smoothed share of the tick budget the main thread uses (<see cref="SceneServerLoadMeter.Load"/>).</param>
		/// <param name="loadBraked">Whether the load brake is engaged (<see cref="SceneServerLoadBrake.Engaged"/>): it holds
		/// the budget at 0 until the load has stayed low long enough, even after the load itself has dipped under the hard
		/// threshold.</param>
		/// <param name="maxScenesPerPulse">The configured ceiling, used when the server is idle.</param>
		/// <returns>A budget in <c>[0, maxScenesPerPulse]</c>. Under every soft threshold, the full ceiling: the load
		/// changes nothing for a server that is not loaded.</returns>
		public static int ResolveDequeueBudget(int loadedScenes, int characterCount, float load, bool loadBraked, int maxScenesPerPulse)
		{
			if (maxScenesPerPulse < 1)
			{
				return 0;
			}

			if (loadedScenes >= HardCapScenes || characterCount >= HardCapCharacters)
			{
				return 0;
			}

			if (LoadBrakeEnabled && (loadBraked || load >= HardLoad))
			{
				return 0;
			}

			/* The most loaded of the measures decides. Taking the average would let a server
			 * with one enormously populated scene keep claiming more, because its scene count is
			 * low — which is the exact case this is meant to stop; and a server whose few players
			 * are all fighting is loaded however low both counts are. */
			float pressure = Mathf.Max(
				Mathf.Max(
					ResolvePressure(loadedScenes, SoftCapScenes, HardCapScenes),
					ResolvePressure(characterCount, SoftCapCharacters, HardCapCharacters)),
				ResolveLoadPressure(load));

			if (pressure <= 0f)
			{
				return maxScenesPerPulse;
			}

			/* Linear taper from the full budget down to one. Never to zero: that is the hard cap's
			 * job, and a soft cap that could reach zero would be indistinguishable from being full
			 * while the server still had room. */
			int budget = Mathf.RoundToInt(Mathf.Lerp(maxScenesPerPulse, 1f, pressure));
			return Mathf.Clamp(budget, 1, maxScenesPerPulse);
		}

		/// <summary>
		/// Where <paramref name="value"/> sits between its soft and hard cap, as 0 to 1.
		/// </summary>
		/// <remarks>
		/// 0 at or below the soft cap, 1 at or above the hard cap. A hard cap that is not above the
		/// soft cap would divide by zero, so it answers "fully loaded" instead — a misconfiguration
		/// should throttle placement, never crash the pulse or silently disable the policy.
		/// </remarks>
		/// <summary>
		/// Where <paramref name="load"/> sits between <see cref="SoftLoad"/> and <see cref="HardLoad"/>, as 0 to 1; always 0
		/// with the brake off.
		/// </summary>
		/// <remarks>The same shape as the count pressures: 0 at or below the soft threshold, 1 at or above the hard one, and
		/// "fully loaded" when the hard threshold is not above the soft one.</remarks>
		public static float ResolveLoadPressure(float load)
		{
			if (!LoadBrakeEnabled || !(load > SoftLoad))
			{
				return 0f;
			}
			if (HardLoad <= SoftLoad)
			{
				return 1f;
			}
			return Mathf.Clamp01((load - SoftLoad) / (HardLoad - SoftLoad));
		}

		/// <summary>
		/// How much more a server must carry than a peer before it leaves a fresh scene to that peer, in soft caps.
		/// </summary>
		/// <remarks>
		/// Above what one scene weighs (a quarter at the default soft cap), so a quiet world with one scene more on one server
		/// loads the next one without the extra wait.
		/// </remarks>
		public const float PeerMargin = 0.3f;

		/// <summary>
		/// Whether a pending scene is better left for another scene server: one that has room and clearly less to do.
		/// </summary>
		/// <remarks>
		/// Pending scenes go to whichever server pulses first, so a busy server took new copies past an empty one. Leaving a
		/// fresh row alone for one pulse gives the other the chance; after that anyone with room takes it, so a peer that does
		/// not claim only costs that one pulse.
		/// </remarks>
		/// <param name="scenes">Scenes this server hosts or is loading.</param>
		/// <param name="characters">Characters this server hosts.</param>
		/// <param name="peers">What the other servers able to take a scene carry.</param>
		public static bool ShouldLeaveForPeer(int scenes, int characters, System.Collections.Generic.IReadOnlyList<(long ServerID, int Scenes, int Characters)> peers)
		{
			if (peers == null)
			{
				return false;
			}
			float own = Carried(scenes, characters);
			for (int i = 0; i < peers.Count; ++i)
			{
				(_, int peerScenes, int peerCharacters) = peers[i];
				if (peerScenes < HardCapScenes && peerCharacters < HardCapCharacters &&
					own - Carried(peerScenes, peerCharacters) > PeerMargin)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>What a server carries, in soft caps of scenes and of characters together.</summary>
		private static float Carried(int scenes, int characters)
		{
			return scenes / (float)Mathf.Max(1, SoftCapScenes) + characters / (float)Mathf.Max(1, SoftCapCharacters);
		}

		private static float ResolvePressure(int value, int softCap, int hardCap)
		{
			if (value <= softCap)
			{
				return 0f;
			}
			if (hardCap <= softCap)
			{
				return 1f;
			}
			return Mathf.Clamp01((value - softCap) / (float)(hardCap - softCap));
		}
	}
}
