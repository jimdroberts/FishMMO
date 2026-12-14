using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: FishMMO.Server.Implementation.ModuleServerSystem(typeof(FishMMO.Server.Implementation.World.SceneServer.RaidSystem),
	FishMMO.Server.Implementation.ModuleServerSystemAttribute.SceneServer)]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// One raid this server runs: a camp's party (or a town's settlers, for a ruin) marching on a settlement in one copy.
	/// </summary>
	internal sealed class ActiveRaid
	{
		/// <summary>The raid log row's id; 0 while the claim is out.</summary>
		public long ID;

		/// <summary>A raid from a camp, or a resettlement of a ruin from a town.</summary>
		public RaidKind Kind;

		/// <summary>The copy it is fought in.</summary>
		public SettlementCopy Copy;

		/// <summary>The town raided.</summary>
		public SettlementSite Target;

		/// <summary>The camp that sent the raiders (a raid); null for a resettlement.</summary>
		public CampSite Camp;

		/// <summary>The town that sent the settlers (a resettlement); null for a raid.</summary>
		public SettlementSite Source;

		/// <summary>The camp's or source town's name, for notices and the log.</summary>
		public string RaiderName;

		/// <summary>The town's name when the raid began.</summary>
		public string TownName;

		/// <summary>The faction the raiders fight for.</summary>
		public FactionTemplate RaiderFaction;

		/// <summary>The raiders' race (the camp's, or the source town's holders').</summary>
		public RaceTemplate RaiderRace;

		/// <summary>Whether the winners occupy (true) or sack (false).</summary>
		public bool Settles;

		/// <summary>The faction the town's people fought for when the raid began; null for none (a ruin nobody squats in).</summary>
		public FactionTemplate HolderFaction;

		/// <summary>The NPC entries the party is mustered from, round robin.</summary>
		public readonly List<NPCSpawnableSettings> Entries = new List<NPCSpawnableSettings>();

		/// <summary>The race the party spawns as when it is not the entries' own (settlers of an occupied town); null keeps theirs.</summary>
		public RaceTemplate SpawnRace;

		/// <summary>The camp's strength when the raid was triggered (the party's size).</summary>
		public int Strength;

		/// <summary>Whether staff started it (strength and watch ignored).</summary>
		public bool ByStaff;

		/// <summary>Staff who started or stopped it, told how it went; null for none.</summary>
		public Action<string> Report;

		/// <summary>The raiders still standing (as far as this server knows).</summary>
		public readonly List<RaidNpc> Raiders = new List<RaidNpc>();

		/// <summary>The party's group, while it stands.</summary>
		public NPCGroup Group;

		/// <summary>The route from the muster point to the town's centre.</summary>
		public List<Vector3> Route;

		/// <summary>Radius of the centre the raiders must hold.</summary>
		public float HoldRadius;

		/// <summary>The phase.</summary>
		public RaidPhase Phase = RaidPhase.Mustering;

		/// <summary>Seconds of the hold won so far (pauses, never resets).</summary>
		public float Held;

		/// <summary>When the party mustered (<see cref="Time.realtimeSinceStartupAsDouble"/>).</summary>
		public double MusteredAt;

		/// <summary>How many raiders were mustered.</summary>
		public int RaidersMustered;

		/// <summary>Raiders killed.</summary>
		public int RaidersKilled;

		/// <summary>The town's own people killed while it ran.</summary>
		public int DefendersKilled;

		/// <summary>Characters who killed a raider.</summary>
		public readonly HashSet<long> Killers = new HashSet<long>();

		/// <summary>Characters who stood near the centre during a hold tick.</summary>
		public readonly HashSet<long> Near = new HashSet<long>();

		/// <summary>True once its end is under way: no more ticks.</summary>
		public bool Ending;

		/// <summary>How it ended.</summary>
		public RaidOutcome Outcome = RaidOutcome.Active;

		/// <summary>When the last progress notice went (<see cref="Time.realtimeSinceStartupAsDouble"/>).</summary>
		public double LastNoticeAt;

		/// <summary>The hold percentage the last notice carried.</summary>
		public byte LastNoticePercent;

		/// <summary>The site the raiders' camp strength belongs to (the camp), or -1 for a resettlement.</summary>
		public int CampSiteId => Camp != null ? Camp.SiteId : -1;

		/// <summary>The site the log records as the source.</summary>
		public int SourceSiteId => Camp != null ? Camp.SiteId : Source != null ? Source.SiteId : -1;

		/// <summary>Seconds left before the deadline.</summary>
		public float SecondsLeft(double now) => Phase == RaidPhase.Mustering ? RaidRules.DeadlineSeconds
			: Mathf.Max(0f, RaidRules.DeadlineSeconds - (float)(now - MusteredAt));
	}

	/// <summary>An NPC the raid director moves (a raider, a captive, a fleeing townsman), with the id it had when taken.</summary>
	internal struct RaidNpc
	{
		/// <summary>The NPC.</summary>
		public NPC Npc;

		/// <summary>Its brain.</summary>
		public AIController Brain;

		/// <summary>Its id when taken: a pooled body reused for another NPC carries another.</summary>
		public long ID;

		/// <summary>Takes an NPC.</summary>
		public RaidNpc(NPC npc)
		{
			Npc = npc;
			Brain = npc != null ? npc.GetComponent<AIController>() : null;
			ID = npc != null ? npc.ID : 0;
		}

		/// <summary>Whether it is still the NPC taken and in the world (alive or a corpse).</summary>
		public bool IsCurrent => Npc != null && Npc.IsSpawned && Npc.ID == ID;

		/// <summary>Whether it is still the NPC taken and alive.</summary>
		public bool IsAlive => IsCurrent && RaidSystem.IsAlive(Npc);
	}

	/// <summary>
	/// The raid director on the scene server: hostile camps grow stronger, and a full one whose nearest enemy town is watched
	/// by players marches on it; a ruin left long enough is taken back by its nearest settling town. A raid is won by
	/// holding the town's centre, and the town then changes hands for every copy of the scene on every server.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Pressure.</b> Camp strength lives in the database (<see cref="RaidStore"/>), read when a scene is first loaded
	/// and every <see cref="PressureRefreshSeconds"/> after; kills of a camp's people are summed here and written every
	/// <see cref="RaidRules.PressureFlushSeconds"/> as one additive call per camp (<c>RaidSystem.Camps.cs</c>).
	/// </para>
	/// <para>
	/// <b>Checks</b> run every <see cref="RaidRules.CheckSeconds"/>: a full camp with an enemy town in reach that players
	/// watch is re-read from the database and, if still full, claims the town (the database refuses a second active raid
	/// on it), musters in the copy with the most watchers and marches (<c>RaidSystem.Party.cs</c>). The hold is ticked
	/// every <see cref="RaidRules.HoldTickSeconds"/> (<c>RaidSystem.Hold.cs</c>); a win writes the town's new state and
	/// leaves an aftermath of fleeing townsfolk and captives in the fighting copy (<c>RaidSystem.Aftermath.cs</c>); the
	/// players who took part are rewarded (<c>RaidSystem.Rewards.cs</c>).
	/// </para>
	/// <para>
	/// <b>Threads.</b> Every database call runs on the async worker; its result comes back through a queue drained here
	/// on the main thread, where all Unity work happens.
	/// </para>
	/// </remarks>
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public partial class RaidSystem : ServerBehaviour
	{
		/// <summary>Seconds between housekeeping passes (camps of new copies, pressure reads).</summary>
		public const float HousekeepingSeconds = 1f;

		/// <summary>Seconds between re-reads of a scene's camp strengths (changes made by other servers).</summary>
		public const float PressureRefreshSeconds = 60f;

		/// <summary>Seconds before a failed read of camp strengths is tried again.</summary>
		public const float PressureRetrySeconds = 30f;

		/// <summary>Most queued main-thread actions run per frame.</summary>
		private const int MaxMainThreadActionsPerFrame = 16;

		/// <summary>The running system, for the staff commands. Null when none runs.</summary>
		internal static RaidSystem Current { get; private set; }

		private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
		private readonly List<ActiveRaid> raids = new List<ActiveRaid>();
		private readonly List<SettlementCopy> copyScratch = new List<SettlementCopy>();
		private readonly List<IPlayerCharacter> playerScratch = new List<IPlayerCharacter>();

		private SettlementSystem settlements;
		private ICharacterSystem<NetworkConnection, Scene> characterSystem;
		private SpawnerSystem spawnerSystem;
		private float checkCountdown;
		private float holdCountdown;
		private float flushCountdown;
		private float housekeepingCountdown;
		private bool warnedNoService;

		/// <summary>The raids this server runs (claims out included).</summary>
		internal IReadOnlyList<ActiveRaid> Raids => raids;

		/// <inheritdoc />
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error("RaidSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindServer;
			}
			if (Server.BehaviourRegistry.TryGet(out characterSystem) && characterSystem != null)
			{
				characterSystem.OnSpawnCharacter += CharacterSystem_OnSpawnCharacter;
			}
			if (!TryGetDbService(out IRaidService _))
			{
				Log.Warning("RaidSystem", "IRaidService unavailable: no camp raids.");
			}

			// Static event; removed before added so a reload never doubles it.
			ICharacterDamageController.OnKilled -= CharacterDamageController_OnKilled;
			ICharacterDamageController.OnKilled += CharacterDamageController_OnKilled;

			// Random phases, so the world's scene servers do not all check in the same second.
			checkCountdown = UnityEngine.Random.Range(RaidRules.CheckSeconds * 0.5f, RaidRules.CheckSeconds);
			flushCountdown = UnityEngine.Random.Range(1f, RaidRules.PressureFlushSeconds);
			holdCountdown = RaidRules.HoldTickSeconds;
			housekeepingCountdown = HousekeepingSeconds;
			Current = this;
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <inheritdoc />
		protected override void OnShutdownFlush()
		{
			// Still every behaviour up and every NPC spawned: close the raids as abandoned and write the pressure owed.
			for (int i = raids.Count - 1; i >= 0; --i)
			{
				ActiveRaid raid = raids[i];
				if (!raid.Ending)
				{
					EndQuietly(raid, RaidOutcome.Abandoned, "the server stopped", persistence: true);
				}
			}
			FlushPressure(persistence: true);
		}

		/// <inheritdoc />
		public override void OnDeinitialize()
		{
			ICharacterDamageController.OnKilled -= CharacterDamageController_OnKilled;
			if (characterSystem != null)
			{
				characterSystem.OnSpawnCharacter -= CharacterSystem_OnSpawnCharacter;
				characterSystem = null;
			}
			if (settlements != null)
			{
				settlements.CopyRemoved -= Settlements_CopyRemoved;
				settlements = null;
			}
			raids.Clear();
			ClearCamps();
			ClearAftermath();
			while (mainThread.TryDequeue(out _))
			{
			}
			spawnerSystem = null;
			warnedNoService = false;
			if (ReferenceEquals(Current, this))
			{
				Current = null;
			}
		}

		/// <inheritdoc />
		protected override void OnUpdate(float deltaTime)
		{
			for (int i = 0; i < MaxMainThreadActionsPerFrame && mainThread.TryDequeue(out Action action); ++i)
			{
				try
				{
					action();
				}
				catch (Exception ex)
				{
					Log.Error("RaidSystem", $"Main-thread work failed: {ex}");
				}
			}

			housekeepingCountdown -= deltaTime;
			if (housekeepingCountdown <= 0f)
			{
				housekeepingCountdown = HousekeepingSeconds;
				Housekeeping();
			}

			holdCountdown -= deltaTime;
			if (holdCountdown <= 0f)
			{
				holdCountdown += RaidRules.HoldTickSeconds;
				if (holdCountdown <= 0f)
				{
					holdCountdown = RaidRules.HoldTickSeconds;
				}
				HoldTick(RaidRules.HoldTickSeconds);
			}

			checkCountdown -= deltaTime;
			if (checkCountdown <= 0f)
			{
				checkCountdown = RaidRules.CheckSeconds;
				CheckAll();
			}

			flushCountdown -= deltaTime;
			if (flushCountdown <= 0f)
			{
				flushCountdown = RaidRules.PressureFlushSeconds;
				FlushPressure(persistence: false);
			}
		}

		// ── Plumbing ────────────────────────────────────────────────────────────────────

		/// <summary>The settlement system, once it runs; subscribes to its copies going away on first sight.</summary>
		private SettlementSystem Settlements
		{
			get
			{
				if (settlements == null && SettlementSystem.Current != null)
				{
					settlements = SettlementSystem.Current;
					settlements.CopyRemoved += Settlements_CopyRemoved;
				}
				return settlements;
			}
		}

		/// <summary>The spawner host, once the spawner system runs.</summary>
		internal SpawnerHost SpawnerHostOrNull()
		{
			if (spawnerSystem == null && Server?.BehaviourRegistry != null)
			{
				Server.BehaviourRegistry.TryGet(out spawnerSystem);
			}
			return spawnerSystem != null ? spawnerSystem.Host : null;
		}

		/// <summary>The raid service, warning once when there is none.</summary>
		internal bool TryGetRaidService(out IRaidService service)
		{
			if (TryGetDbService(out service) && service != null)
			{
				return true;
			}
			if (!warnedNoService)
			{
				warnedNoService = true;
				Log.Warning("RaidSystem", "IRaidService unavailable: camp strength is not kept and no raid is claimed.");
			}
			return false;
		}

		/// <summary>Who claims a raid in the log: this scene server's database id.</summary>
		private string ClaimedBy()
		{
			if (Server?.DataContainerRegistry != null && Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out ISceneServerRuntimeData runtime) && runtime != null)
			{
				return $"scene server {runtime.ID}";
			}
			return "scene server";
		}

		/// <summary>Hands work done on a worker back to the main thread.</summary>
		private void Post(Action action)
		{
			mainThread.Enqueue(action);
		}

		/// <summary>Once a second: the settlement system's arrival, camps of newly loaded copies, camp strength reads.</summary>
		private void Housekeeping()
		{
			if (Settlements == null)
			{
				return;
			}
			copyScratch.Clear();
			settlements.CopiesWithWorld(copyScratch);
			for (int i = 0; i < copyScratch.Count; ++i)
			{
				SettlementCopy copy = copyScratch[i];
				EnsureCamps(copy);
				EnsurePressureRead(copy.WorldServerID, copy.Name);
			}
			copyScratch.Clear();
		}

		/// <summary>A copy went: the raids fought in it are abandoned, and what the aftermath left there is forgotten.</summary>
		private void Settlements_CopyRemoved(SettlementCopy copy)
		{
			for (int i = raids.Count - 1; i >= 0; --i)
			{
				ActiveRaid raid = raids[i];
				if (ReferenceEquals(raid.Copy, copy) && !raid.Ending)
				{
					EndQuietly(raid, RaidOutcome.Abandoned, "the scene copy unloaded", persistence: false);
				}
			}
			ForgetCopyCamps(copy);
			ForgetCopyAftermath(copy);
		}

		/// <summary>Whether a character is alive (a character without a damage controller counts as alive).</summary>
		internal static bool IsAlive(ICharacter character)
		{
			if (character == null)
			{
				return false;
			}
			return !character.TryGet(out ICharacterDamageController damage) || damage.IsAlive;
		}

		/// <summary>The players whose characters stand in a copy (alive or not), into <paramref name="into"/>.</summary>
		internal bool GatherPlayers(Scene scene, List<IPlayerCharacter> into)
		{
			into.Clear();
			if (Server?.NetworkWrapper == null || Server.DataContainerRegistry == null ||
				!Server.DataContainerRegistry.TryGet<ICharacterMappingData<NetworkConnection>>(out ICharacterMappingData<NetworkConnection> mapping) ||
				mapping.ConnectionCharacters == null ||
				!Server.NetworkWrapper.TryGetSceneConnections(scene, out HashSet<NetworkConnection> connections))
			{
				return false;
			}
			foreach (NetworkConnection conn in connections)
			{
				if (conn == null || !mapping.ConnectionCharacters.TryGetValue(conn, out IPlayerCharacter player) || player == null)
				{
					continue;
				}
				Transform transform = player.Transform;
				if (transform == null || transform.gameObject.scene.handle != scene.handle)
				{
					continue;
				}
				into.Add(player);
			}
			return into.Count > 0;
		}

		/// <summary>How many living players stand within <paramref name="radius"/> of a point (across the ground) in a copy.</summary>
		private int CountPlayersNear(Scene scene, Vector3 centre, float radius)
		{
			if (!GatherPlayers(scene, playerScratch))
			{
				return 0;
			}
			float r2 = radius * radius;
			int count = 0;
			for (int i = 0; i < playerScratch.Count; ++i)
			{
				IPlayerCharacter player = playerScratch[i];
				Vector3 p = player.Transform.position;
				float dx = p.x - centre.x, dz = p.z - centre.z;
				if (dx * dx + dz * dz <= r2 && IsAlive(player))
				{
					++count;
				}
			}
			playerScratch.Clear();
			return count;
		}

		/// <summary>A system line in a player's chat.</summary>
		internal void Tell(IPlayerCharacter player, string text)
		{
			NetworkConnection conn = player?.Owner;
			if (conn == null || !conn.IsActive || Server?.NetworkWrapper == null || string.IsNullOrEmpty(text))
			{
				return;
			}
			Server.NetworkWrapper.Broadcast(conn, new ChatBroadcast
			{
				Channel = ChatChannel.System,
				Text = text.Length <= ChatBroadcast.MaxTextLength ? text : text.Substring(0, ChatBroadcast.MaxTextLength),
			}, true, Channel.Reliable);
		}

		// ── Notices ─────────────────────────────────────────────────────────────────────

		/// <summary>The notice the clients are sent about a raid now.</summary>
		private static RaidNoticeBroadcast NoticeFor(ActiveRaid raid, double now)
		{
			return new RaidNoticeBroadcast
			{
				SceneName = raid.Copy != null ? raid.Copy.Name : string.Empty,
				TargetSiteId = raid.Target != null ? raid.Target.SiteId : 0,
				TownName = raid.TownName ?? string.Empty,
				RaiderName = raid.RaiderName ?? string.Empty,
				RaiderRaceID = raid.RaiderRace != null ? raid.RaiderRace.ID : 0,
				RaiderFactionID = raid.RaiderFaction != null ? raid.RaiderFaction.ID : 0,
				Phase = (byte)raid.Phase,
				Outcome = (byte)raid.Outcome,
				HoldPercent = RaidRules.HoldPercent(raid.Held),
				SecondsLeft = raid.SecondsLeft(now),
			};
		}

		/// <summary>Sends a raid's notice to every client in every copy of its scene on this server.</summary>
		private void Notify(ActiveRaid raid)
		{
			if (raid?.Copy == null || Settlements == null || Server?.NetworkWrapper == null)
			{
				return;
			}
			double now = Time.realtimeSinceStartupAsDouble;
			RaidNoticeBroadcast notice = NoticeFor(raid, now);
			raid.LastNoticeAt = now;
			raid.LastNoticePercent = notice.HoldPercent;
			copyScratch.Clear();
			settlements.CopiesWithWorld(copyScratch);
			for (int i = 0; i < copyScratch.Count; ++i)
			{
				SettlementCopy copy = copyScratch[i];
				if (copy.WorldServerID != raid.Copy.WorldServerID || !string.Equals(copy.Name, raid.Copy.Name, StringComparison.Ordinal) ||
					!Server.NetworkWrapper.TryGetSceneConnections(copy.Scene, out HashSet<NetworkConnection> connections))
				{
					continue;
				}
				foreach (NetworkConnection conn in connections)
				{
					if (conn != null && conn.IsActive)
					{
						Server.NetworkWrapper.Broadcast(conn, notice, true, Channel.Reliable);
					}
				}
			}
			copyScratch.Clear();
		}

		/// <summary>A client's character entered a copy: it is told of the raids running in that scene.</summary>
		private void CharacterSystem_OnSpawnCharacter(NetworkConnection conn, IPlayerCharacter character, Scene scene)
		{
			if (conn == null || !conn.IsActive || Server?.NetworkWrapper == null || raids.Count == 0)
			{
				return;
			}
			double now = Time.realtimeSinceStartupAsDouble;
			for (int i = 0; i < raids.Count; ++i)
			{
				ActiveRaid raid = raids[i];
				if (raid.ID > 0 && !raid.Ending && raid.Phase != RaidPhase.Mustering && raid.Copy != null &&
					string.Equals(raid.Copy.Name, scene.name, StringComparison.Ordinal))
				{
					Server.NetworkWrapper.Broadcast(conn, NoticeFor(raid, now), true, Channel.Reliable);
				}
			}
		}

		// ── Lookups for the commands ────────────────────────────────────────────────────

		/// <summary>The raid this server runs on a town of a scene, if any (claims out included).</summary>
		internal ActiveRaid RaidOn(long worldServerID, string sceneName, int targetSiteId)
		{
			for (int i = 0; i < raids.Count; ++i)
			{
				ActiveRaid raid = raids[i];
				if (raid.Copy != null && raid.Target != null && raid.Target.SiteId == targetSiteId &&
					raid.Copy.WorldServerID == worldServerID && string.Equals(raid.Copy.Name, sceneName, StringComparison.Ordinal))
				{
					return raid;
				}
			}
			return null;
		}

		/// <summary>The raid this server runs from a camp of a scene, if any.</summary>
		internal ActiveRaid RaidFrom(long worldServerID, string sceneName, int campSiteId)
		{
			for (int i = 0; i < raids.Count; ++i)
			{
				ActiveRaid raid = raids[i];
				if (raid.Copy != null && raid.Camp != null && raid.Camp.SiteId == campSiteId &&
					raid.Copy.WorldServerID == worldServerID && string.Equals(raid.Copy.Name, sceneName, StringComparison.Ordinal))
				{
					return raid;
				}
			}
			return null;
		}
	}
}
