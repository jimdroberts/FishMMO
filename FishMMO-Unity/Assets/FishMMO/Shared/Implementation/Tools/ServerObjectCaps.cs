using System.Diagnostics;
using System.Text;
using FishMMO.Core;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The scene server's hard caps on two kinds of FishNet object, process-wide: player-owned objects (pets and
	/// mercenaries), refused at the cap, and transient objects (ground loot and containers that no spawner owns), where
	/// the oldest loot is despawned to make room.
	/// </summary>
	/// <remarks>
	/// <para>
	/// FishNet object ids are one pool of 65,534 per process, and the budget under it is: 5,000 players, 10,000
	/// player-owned objects, 8,000 transient objects, the scene objects counted when a scene is baked, and 30,000 live
	/// NPCs. Players, scene objects and NPCs are bounded where they are admitted (a character's placement, a scene's
	/// bake, a spawn slot); these two kinds are made by players at will, so they are bounded here.
	/// </para>
	/// <para>
	/// Each object counts itself in its own server start and stop (<c>OnStartServer</c>, <c>OnStopServer</c>). FishNet
	/// calls the stop for every way an object leaves the server: a despawn to the pool, a destroy, the scene unloading
	/// under it, an object destroyed without a despawn, the server stopping. So a dismissal, a death, an owner's logout,
	/// a scene unload and a pool return all end the count in one place, and a path added later is counted without a
	/// hook of its own. Each object keeps a <see cref="CapMembership"/> so its stop undoes exactly its start.
	/// </para>
	/// <para>
	/// Not counted: ability objects and projectiles. They are plain GameObjects each peer simulates from the caster's
	/// replicated input (the owner predicts its own, an observer reproduces them from the server's broadcast), and hold no
	/// FishNet object id, so the id budget has nothing to protect from them; refusing one on the server would only make
	/// the server disagree with the client that already predicted it. Not counted either: loot or a container that a
	/// spawner owns (its slots are its bound) or that a scene placed (counted at bake).
	/// </para>
	/// <para>
	/// The caps are set from the scene server's configuration by <see cref="Configure"/> (keys
	/// <see cref="PlayerOwnedCapKey"/> and <see cref="TransientCapKey"/>). A line is logged at most once a
	/// <see cref="SummaryIntervalSeconds"/>, only when something moved or anything was refused; it is checked by
	/// <see cref="Update"/> and by every count, and allocates only when it writes.
	/// </para>
	/// </remarks>
	public static class ServerObjectCaps
	{
		/// <summary>Reads one integer setting; true when the key is set. Matches the server configuration's TryGetInt.</summary>
		/// <param name="key">The setting's key.</param>
		/// <param name="value">Its value when set.</param>
		/// <returns>True when the key is set.</returns>
		public delegate bool IntSetting(string key, out int value);

		/// <summary>Configuration key: the most player-owned objects (pets, mercenaries) live at once.</summary>
		public const string PlayerOwnedCapKey = "ObjectCapPlayerOwned";

		/// <summary>Configuration key: the most transient objects (spawner-less loot and containers) live at once.</summary>
		public const string TransientCapKey = "ObjectCapTransient";

		/// <summary>The player-owned cap when none is configured.</summary>
		public const int DefaultPlayerOwnedCap = 10000;

		/// <summary>The transient cap when none is configured.</summary>
		public const int DefaultTransientCap = 8000;

		/// <summary>The keys <see cref="Configure"/> reads.</summary>
		public static readonly string[] ConfigurationKeys = { PlayerOwnedCapKey, TransientCapKey };

		/// <summary>Seconds between summary lines (a line is only written when something changed).</summary>
		public static double SummaryIntervalSeconds = 60.0;

		/// <summary>Pets and mercenaries out: refused at the cap.</summary>
		public static readonly ObjectCap PlayerOwned = new ObjectCap("player-owned", DefaultPlayerOwnedCap);

		/// <summary>
		/// Loot and containers no spawner owns: the oldest loot goes at the cap. Made on first use, which is on a server:
		/// its eviction order is a few arrays the size of the cap, which a client has no use for.
		/// </summary>
		public static EvictingCap<Interactable> Transient =>
			transient ?? (transient = new EvictingCap<Interactable>(new ObjectCap("transient", DefaultTransientCap), EvictLoot));

		private static EvictingCap<Interactable> transient;

		private static readonly StringBuilder summary = new StringBuilder(256);
		private static long lastSummaryTimestamp = Stopwatch.GetTimestamp();
		private static int configuredPlayerOwned = -1;
		private static int configuredTransient = -1;

		/// <summary>
		/// Applies one setting. Unknown keys are ignored. Mirrors <c>SceneServerPlacementPolicy.ApplySetting</c>.
		/// </summary>
		/// <param name="key">Configuration key.</param>
		/// <param name="value">Value to apply; caps below one become one.</param>
		/// <returns>True when the key was recognised and applied.</returns>
		public static bool ApplySetting(string key, int value)
		{
			switch (key)
			{
				case PlayerOwnedCapKey:
					PlayerOwned.SetCap(value);
					return true;
				case TransientCapKey:
					Transient.SetCap(value);
					return true;
				default:
					return false;
			}
		}

		/// <summary>
		/// Reads both caps from the scene server's configuration (absent keys keep the defaults) and logs them the first
		/// time and whenever they change. Safe to call from every system that needs the caps; only the first call that
		/// finds different values says anything.
		/// </summary>
		/// <param name="read">The configuration's integer reader (<c>Server.Configuration.TryGetInt</c>); null keeps the defaults.</param>
		public static void Configure(IntSetting read)
		{
			if (read != null)
			{
				for (int i = 0; i < ConfigurationKeys.Length; ++i)
				{
					if (read(ConfigurationKeys[i], out int value))
					{
						ApplySetting(ConfigurationKeys[i], value);
					}
				}
			}
			if (configuredPlayerOwned != PlayerOwned.Cap || configuredTransient != Transient.Counter.Cap)
			{
				configuredPlayerOwned = PlayerOwned.Cap;
				configuredTransient = Transient.Counter.Cap;
				Log.Info("ServerObjectCaps",
					$"Object caps: {configuredPlayerOwned} player-owned (pets, mercenaries; refused at the cap), " +
					$"{configuredTransient} transient (spawner-less loot and containers; oldest loot despawned at the cap).");
			}
		}

		// ── Player-owned ──────────────────────────────────────────────────────────────────

		/// <summary>
		/// Asks for room for one more pet or mercenary, before anything is made. At the cap the refusal is counted and
		/// false returned; the caller tells the player.
		/// </summary>
		/// <returns>True when one more may come out.</returns>
		public static bool TryAdmitPlayerOwned()
		{
			bool admitted = PlayerOwned.TryAdmit();
			if (!admitted)
			{
				Update();
			}
			return admitted;
		}

		/// <summary>Counts a player-owned object starting on the server, once. Call from its <c>OnStartServer</c>.</summary>
		/// <param name="membership">The object's own record.</param>
		public static void PlayerOwnedStarted(ref CapMembership membership)
		{
			PlayerOwned.Start(ref membership);
			Update();
		}

		/// <summary>Counts a player-owned object stopping on the server, when it was counted. Call from its <c>OnStopServer</c>.</summary>
		/// <param name="membership">The object's own record.</param>
		public static void PlayerOwnedStopped(ref CapMembership membership)
		{
			PlayerOwned.Stop(ref membership);
		}

		// ── Transient ─────────────────────────────────────────────────────────────────────

		/// <summary>
		/// True for an interactable this cap counts: one on a running server, made at run time with no spawner owning it.
		/// A spawner's object is bounded by its slots and a scene's by its bake.
		/// </summary>
		/// <param name="interactable">The interactable starting on the server.</param>
		/// <returns>True when it is transient.</returns>
		public static bool IsTransient(Interactable interactable)
		{
			return interactable != null && interactable.Spawner == null &&
				interactable.NetworkObject != null && interactable.NetworkObject.IsServerStarted &&
				!interactable.NetworkObject.IsSceneObject;
		}

		/// <summary>
		/// Makes room for one more transient object before it is spawned: at the cap the oldest loot is despawned. A path
		/// that drops loot calls this before <c>ServerManager.Spawn</c>, so the eviction never runs inside the new
		/// object's own start; the start evicts anyway for a path that did not.
		/// </summary>
		/// <returns>True when there is room.</returns>
		public static bool MakeRoomForTransient()
		{
			return Transient.MakeRoom();
		}

		/// <summary>
		/// Counts a transient object starting on the server, once, listing it for eviction when it is
		/// <paramref name="evictable"/> loot. Past the cap the oldest other loot is despawned; with none, it is let in and
		/// counted over the cap. Does nothing for an interactable that is not transient (<see cref="IsTransient"/>).
		/// Call from its <c>OnStartServer</c>.
		/// </summary>
		/// <param name="interactable">The object starting.</param>
		/// <param name="evictable">True for loot that may be despawned early to make room.</param>
		/// <param name="membership">The object's own record.</param>
		public static void TransientStarted(Interactable interactable, bool evictable, ref CapMembership membership)
		{
			if (!IsTransient(interactable))
			{
				return;
			}
			Transient.Start(interactable, evictable, ref membership);
			Update();
		}

		/// <summary>Counts a transient object stopping on the server, when it was counted. Call from its <c>OnStopServer</c>.</summary>
		/// <param name="interactable">The object stopping.</param>
		/// <param name="membership">The object's own record.</param>
		public static void TransientStopped(Interactable interactable, ref CapMembership membership)
		{
			Transient.Stop(interactable, ref membership);
		}

		/// <summary>
		/// Ends loot early, the way any spawner-less loot ends (<see cref="Interactable.Despawn"/>): back to the pool, its
		/// contents dropped with it, as when it is emptied or taken. Nothing it held was ever anyone's, so nothing is
		/// owed or saved.
		/// </summary>
		private static bool EvictLoot(Interactable loot)
		{
			if (loot == null || loot.NetworkObject == null || !loot.NetworkObject.IsSpawned || !loot.IsServerStarted)
			{
				return false;
			}
			loot.Despawn();
			return true;
		}

		// ── Summary ───────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Writes the summary line when one is due and anything moved since the last (a start, a stop, a refusal, an
		/// eviction). Cheap when nothing is due; safe to call from several systems each frame.
		/// </summary>
		public static void Update()
		{
			long now = Stopwatch.GetTimestamp();
			if ((now - lastSummaryTimestamp) < (long)(SummaryIntervalSeconds * Stopwatch.Frequency))
			{
				return;
			}
			double seconds = (now - lastSummaryTimestamp) / (double)Stopwatch.Frequency;
			lastSummaryTimestamp = now;
			if (TryWriteSummary(seconds, summary))
			{
				Log.Info("ServerObjectCaps", summary.ToString());
			}
		}

		/// <summary>
		/// Builds "Object caps, last N s: player-owned live/cap, peak … || transient live/cap, peak …, loot listed n" into
		/// <paramref name="line"/> when anything moved since the last, and takes the totals as the next baseline.
		/// </summary>
		/// <param name="seconds">The time the line covers.</param>
		/// <param name="line">Cleared and filled.</param>
		/// <returns>True when there was anything to say.</returns>
		public static bool TryWriteSummary(double seconds, StringBuilder line)
		{
			ObjectCap transientCounter = Transient.Counter;
			if (!PlayerOwned.ChangedSinceSummary && !transientCounter.ChangedSinceSummary)
			{
				return false;
			}
			line.Clear();
			line.Append("Object caps, last ").Append((int)seconds).Append(" s: ");
			PlayerOwned.AppendSummary(line);
			line.Append(" || ");
			transientCounter.AppendSummary(line);
			line.Append(", loot listed ").Append(Transient.EvictableCount);
			PlayerOwned.MarkSummarised();
			transientCounter.MarkSummarised();
			return true;
		}

		/// <summary>Zeroes both counts (the caps are kept). For a server that starts again in one process, and tests.</summary>
		public static void Reset()
		{
			PlayerOwned.Reset();
			transient?.Reset();
			lastSummaryTimestamp = Stopwatch.GetTimestamp();
		}

		/// <summary>Play mode without a domain reload keeps statics: start each run from zero.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnLoad()
		{
			Reset();
			configuredPlayerOwned = -1;
			configuredTransient = -1;
		}
	}
}
