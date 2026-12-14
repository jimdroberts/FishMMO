using System;
using System.Collections.Generic;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// One hostile site of one loaded copy as the raid director sees it: its spawners there, the entries of theirs that can
	/// march on a town, and whom it raids for.
	/// </summary>
	internal sealed class RaidCamp
	{
		/// <summary>The site, as cut.</summary>
		public CampSite Site;

		/// <summary>The copy.</summary>
		public SettlementCopy Copy;

		/// <summary>The camp's spawners in the copy (not town people).</summary>
		public readonly List<SpawnerRuntime> Spawners = new List<SpawnerRuntime>();

		/// <summary>Its raider-capable NPC entries (<see cref="RaidRules.IsRaiderCapable"/>), in spawner and entry order.</summary>
		public readonly List<NPCSpawnableSettings> Entries = new List<NPCSpawnableSettings>();

		/// <summary>The faction it raids for (<see cref="RaidRules.RaidingFactionOf"/>); null when none.</summary>
		public FactionTemplate Faction;

		/// <summary>The raiders' race.</summary>
		public RaceTemplate Race;

		/// <summary>Whether its winners occupy (true) or sack (false).</summary>
		public bool Settles;

		/// <summary>Whether it raids at all: raider-capable people and a faction to raid for.</summary>
		public bool CanRaid => Entries.Count > 0 && Faction != null;
	}

	/// <summary>Camp strength as this server knows it, for one camp (world, scene, site).</summary>
	internal sealed class CampPressure
	{
		/// <summary>The strength stored at <see cref="AtUtc"/> (the database's last row, or a local set).</summary>
		public int Stored;

		/// <summary>When <see cref="Stored"/> was stored; growth runs from here.</summary>
		public DateTime AtUtc;

		/// <summary>Whether <see cref="Stored"/> is known (read, or set here).</summary>
		public bool Known;

		/// <summary>Kills summed since the last flush (negative), not yet written.</summary>
		public int PendingDelta;

		/// <summary>A strength set here and not yet written; -1 for none.</summary>
		public int PendingSetTo = -1;

		/// <summary>The camp has no row yet: the next flush writes one.</summary>
		public bool NeedsWrite;

		/// <summary>A write is out.</summary>
		public bool InFlight;
	}

	/// <summary>
	/// The camps: built per copy from the spawners once they run, their strength (pressure) shared through the database,
	/// and the kills that lower it.
	/// </summary>
	public partial class RaidSystem
	{
		private sealed class CopyCamps
		{
			public readonly List<RaidCamp> Camps = new List<RaidCamp>();
		}

		private readonly Dictionary<SettlementCopy, CopyCamps> campsByCopy = new Dictionary<SettlementCopy, CopyCamps>();
		private readonly Dictionary<SpawnerRuntime, RaidCamp> campBySpawner = new Dictionary<SpawnerRuntime, RaidCamp>();
		private readonly List<SpawnerRuntime> spawnerScratch = new List<SpawnerRuntime>();

		private readonly Dictionary<(long World, string Scene, int Site), CampPressure> pressure = new Dictionary<(long, string, int), CampPressure>();
		private readonly HashSet<(long World, string Scene)> pressureRead = new HashSet<(long, string)>();
		private readonly HashSet<(long World, string Scene)> pressureReading = new HashSet<(long, string)>();
		private readonly Dictionary<(long World, string Scene), double> pressureNextReadAt = new Dictionary<(long, string), double>();
		private readonly List<(long World, string Scene, int Site)> flushScratch = new List<(long, string, int)>();

		/// <summary>The camps of a copy, once built; null before.</summary>
		internal IReadOnlyList<RaidCamp> CampsOf(SettlementCopy copy)
		{
			return copy != null && campsByCopy.TryGetValue(copy, out CopyCamps camps) ? camps.Camps : null;
		}

		/// <summary>A camp of a copy by its site id, once built.</summary>
		internal bool TryGetCamp(SettlementCopy copy, int siteId, out RaidCamp camp)
		{
			camp = null;
			IReadOnlyList<RaidCamp> camps = CampsOf(copy);
			for (int i = 0; camps != null && i < camps.Count; ++i)
			{
				if (camps[i].Site.SiteId == siteId)
				{
					camp = camps[i];
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Builds a copy's camps from its spawners, once they run (spawners start a while after the scene loads). Cheap when
		/// built; a copy whose spawners are not up yet is tried again at the next housekeeping.
		/// </summary>
		private void EnsureCamps(SettlementCopy copy)
		{
			if (copy == null || campsByCopy.ContainsKey(copy))
			{
				return;
			}
			SpawnerHost host = SpawnerHostOrNull();
			if (host == null || !host.TryGetScene(copy.Scene.handle, out _))
			{
				return;
			}
			var built = new CopyCamps();
			IReadOnlyList<CampSite> sites = CampRegistry.Sites(SettlementRegistry.HandleOf(copy.Scene));
			for (int i = 0; sites != null && i < sites.Count; ++i)
			{
				CampSite site = sites[i];
				if (site == null)
				{
					continue;
				}
				spawnerScratch.Clear();
				if (!host.TryGetSiteSpawners(copy.Scene, site.SiteId, false, spawnerScratch) || spawnerScratch.Count == 0)
				{
					continue;
				}
				RaidCamp camp = BuildCamp(copy, site, spawnerScratch);
				built.Camps.Add(camp);
				for (int s = 0; s < camp.Spawners.Count; ++s)
				{
					campBySpawner[camp.Spawners[s]] = camp;
				}
			}
			spawnerScratch.Clear();
			campsByCopy[copy] = built;
			int raiding = 0;
			for (int i = 0; i < built.Camps.Count; ++i)
			{
				raiding += built.Camps[i].CanRaid ? 1 : 0;
			}
			if (built.Camps.Count > 0)
			{
				Log.Debug("RaidSystem", $"{copy.Name} (handle {copy.Scene.handle}): {built.Camps.Count} camp(s) with spawners, {raiding} able to raid.");
			}
		}

		/// <summary>
		/// A camp from its spawners: every NPC entry whose race (the entry's override, else the prefab's) can raid, or that is
		/// sworn to a faction. It raids for the first sworn entry's faction when any entry is sworn, else for its race's own.
		/// </summary>
		private static RaidCamp BuildCamp(SettlementCopy copy, CampSite site, List<SpawnerRuntime> spawners)
		{
			var camp = new RaidCamp { Site = site, Copy = copy };
			CachedScriptableObject allegiance = null;
			RaceTemplate allegianceRace = null;
			RaceTemplate firstRace = null;
			for (int s = 0; s < spawners.Count; ++s)
			{
				SpawnerRuntime spawner = spawners[s];
				if (spawner?.Definition == null)
				{
					continue;
				}
				camp.Spawners.Add(spawner);
				List<SpawnableSettings> entries = spawner.Definition.Spawnables;
				for (int e = 0; entries != null && e < entries.Count; ++e)
				{
					if (!(entries[e] is NPCSpawnableSettings entry))
					{
						continue;
					}
					RaceTemplate race = RaceOf(entry);
					if (!RaidRules.IsRaiderCapable(race, entry.Allegiance))
					{
						continue;
					}
					camp.Entries.Add(entry);
					if (firstRace == null)
					{
						firstRace = race;
					}
					if (allegiance == null && entry.Allegiance != null)
					{
						allegiance = entry.Allegiance;
						allegianceRace = race;
					}
				}
			}
			camp.Race = allegiance != null ? allegianceRace ?? firstRace : firstRace;
			camp.Faction = camp.Entries.Count > 0 ? RaidRules.RaidingFactionOf(allegiance, camp.Race) : null;
			camp.Settles = camp.Faction != null && RaidRules.Settles(camp.Faction, camp.Race);
			return camp;
		}

		/// <summary>The race an entry spawns as: its override, else its prefab's.</summary>
		internal static RaceTemplate RaceOf(NPCSpawnableSettings entry)
		{
			if (entry == null)
			{
				return null;
			}
			if (entry.FactionOverride != null)
			{
				return entry.FactionOverride;
			}
			NPC prefab = entry.NetworkObject != null ? entry.NetworkObject.GetComponent<NPC>() : null;
			return prefab != null ? prefab.RaceTemplate : null;
		}

		private void ForgetCopyCamps(SettlementCopy copy)
		{
			if (copy == null || !campsByCopy.Remove(copy, out CopyCamps camps))
			{
				return;
			}
			for (int i = 0; i < camps.Camps.Count; ++i)
			{
				List<SpawnerRuntime> spawners = camps.Camps[i].Spawners;
				for (int s = 0; s < spawners.Count; ++s)
				{
					campBySpawner.Remove(spawners[s]);
				}
			}
		}

		private void ClearCamps()
		{
			campsByCopy.Clear();
			campBySpawner.Clear();
			pressure.Clear();
			pressureRead.Clear();
			pressureReading.Clear();
			pressureNextReadAt.Clear();
		}

		// ── Pressure ────────────────────────────────────────────────────────────────────

		/// <summary>Reads a scene's camp strengths when none has been read, and again every <see cref="PressureRefreshSeconds"/>.</summary>
		private void EnsurePressureRead(long worldServerID, string sceneName)
		{
			var key = (worldServerID, sceneName);
			if (pressureReading.Contains(key))
			{
				return;
			}
			double now = Time.realtimeSinceStartupAsDouble;
			if (pressureNextReadAt.TryGetValue(key, out double at) && now < at)
			{
				return;
			}
			if (!TryGetRaidService(out IRaidService service))
			{
				pressureNextReadAt[key] = now + PressureRetrySeconds;
				return;
			}
			pressureReading.Add(key);
			pressureNextReadAt[key] = now + PressureRefreshSeconds;
			string[] names = { sceneName };
			bool queued = TryEnqueueAsyncWork(async () =>
			{
				SettlementStore.Read<IReadOnlyList<CampData>> read;
				try
				{
					read = await RaidStore.FetchCampsAsync(service, worldServerID, names);
				}
				catch (Exception ex)
				{
					read = new SettlementStore.Read<IReadOnlyList<CampData>>(false, Array.Empty<CampData>(), ex.Message);
				}
				Post(() => FinishPressureRead(worldServerID, sceneName, read));
			});
			if (!queued)
			{
				pressureReading.Remove(key);
				pressureNextReadAt[key] = now + HousekeepingSeconds * 5f;
			}
		}

		private void FinishPressureRead(long worldServerID, string sceneName, SettlementStore.Read<IReadOnlyList<CampData>> read)
		{
			var key = (worldServerID, sceneName);
			pressureReading.Remove(key);
			if (!read.Ok)
			{
				Log.Warning("RaidSystem", $"Reading the camps of {sceneName} (world {worldServerID}) failed; retrying in {PressureRetrySeconds:0} s: {read.Error}");
				pressureNextReadAt[key] = Time.realtimeSinceStartupAsDouble + PressureRetrySeconds;
				return;
			}
			pressureRead.Add(key);
			for (int i = 0; i < read.Data.Count; ++i)
			{
				CampData row = read.Data[i];
				CampPressure p = PressureOf(worldServerID, sceneName, row.SiteID);
				// A write out or a set not yet written is newer than this read.
				if (p.InFlight || p.PendingSetTo >= 0)
				{
					continue;
				}
				p.Stored = row.Strength;
				p.AtUtc = row.AtUtc;
				p.Known = true;
				p.NeedsWrite = false;
			}
		}

		private CampPressure PressureOf(long worldServerID, string sceneName, int siteId)
		{
			var key = (worldServerID, sceneName, siteId);
			if (!pressure.TryGetValue(key, out CampPressure p))
			{
				p = new CampPressure();
				pressure.Add(key, p);
			}
			return p;
		}

		/// <summary>
		/// A camp's strength now: stored plus growth plus the kills not yet written. False until its scene's strengths have
		/// been read; a camp the read found no row for starts at <see cref="RaidRules.InitialStrength"/> as of now, and its row
		/// is written at the next flush.
		/// </summary>
		internal bool TryCurrentStrength(long worldServerID, string sceneName, int siteId, out int strength)
		{
			strength = 0;
			if (!pressureRead.Contains((worldServerID, sceneName)))
			{
				return false;
			}
			CampPressure p = PressureOf(worldServerID, sceneName, siteId);
			if (!p.Known)
			{
				p.Stored = RaidRules.InitialStrength;
				p.AtUtc = DateTime.UtcNow;
				p.Known = true;
				p.NeedsWrite = true;
			}
			strength = RaidRules.ClampStrength(RaidRules.CurrentStrength(p.Stored, p.AtUtc, DateTime.UtcNow) + (long)p.PendingDelta);
			return true;
		}

		/// <summary>A kill of one of a camp's people (or of its raiders): its strength drops at the next flush.</summary>
		internal void AddKill(long worldServerID, string sceneName, int siteId)
		{
			if (worldServerID <= 0 || string.IsNullOrEmpty(sceneName) || siteId == -1)
			{
				return;
			}
			PressureOf(worldServerID, sceneName, siteId).PendingDelta -= RaidRules.StrengthPerKill;
		}

		/// <summary>Sets a camp's strength (cleared, spent on a raid, or a staff set); written at the next flush.</summary>
		internal void SetStrength(long worldServerID, string sceneName, int siteId, int strength)
		{
			if (worldServerID <= 0 || string.IsNullOrEmpty(sceneName))
			{
				return;
			}
			CampPressure p = PressureOf(worldServerID, sceneName, siteId);
			p.Stored = RaidRules.ClampStrength(strength);
			p.AtUtc = DateTime.UtcNow;
			p.Known = true;
			p.PendingDelta = 0;
			p.PendingSetTo = p.Stored;
		}

		/// <summary>
		/// Writes every camp with kills or a set owed: one additive call each, growth folded in on the database clock. A
		/// write that fails stays owed for the next flush.
		/// </summary>
		private void FlushPressure(bool persistence)
		{
			if (pressure.Count == 0)
			{
				return;
			}
			flushScratch.Clear();
			foreach (KeyValuePair<(long World, string Scene, int Site), CampPressure> pair in pressure)
			{
				CampPressure p = pair.Value;
				if (!p.InFlight && (p.PendingDelta != 0 || p.PendingSetTo >= 0 || p.NeedsWrite))
				{
					flushScratch.Add(pair.Key);
				}
			}
			if (flushScratch.Count == 0 || !TryGetRaidService(out IRaidService service))
			{
				flushScratch.Clear();
				return;
			}
			for (int i = 0; i < flushScratch.Count; ++i)
			{
				(long world, string scene, int site) = flushScratch[i];
				CampPressure p = pressure[flushScratch[i]];
				int setTo = p.PendingSetTo;
				// A set ignores the delta, so kills made after it wait for the next flush.
				int delta = setTo >= 0 ? 0 : p.PendingDelta;
				p.InFlight = true;
				Func<System.Threading.Tasks.Task> work = async () =>
				{
					SettlementStore.Read<CampData> read;
					try
					{
						read = await RaidStore.AdjustCampAsync(service, world, scene, site, delta, setTo, "raid director");
					}
					catch (Exception ex)
					{
						read = new SettlementStore.Read<CampData>(false, default, ex.Message);
					}
					Post(() => FinishFlush(world, scene, site, delta, setTo, read));
				};
				bool queued = true;
				if (persistence)
				{
					// At shutdown: the persistence queue runs it even when saturated.
					EnqueuePersistence(work);
				}
				else
				{
					queued = TryEnqueueAsyncWork(work);
				}
				if (!queued)
				{
					p.InFlight = false;
				}
			}
			flushScratch.Clear();
		}

		private void FinishFlush(long worldServerID, string sceneName, int siteId, int sentDelta, int sentSetTo, SettlementStore.Read<CampData> read)
		{
			if (!pressure.TryGetValue((worldServerID, sceneName, siteId), out CampPressure p))
			{
				return;
			}
			p.InFlight = false;
			if (!read.Ok)
			{
				Log.Warning("RaidSystem", $"Writing camp {siteId} of {sceneName} (world {worldServerID}) failed; kept for the next flush: {read.Error}");
				return;
			}
			p.PendingDelta -= sentDelta;
			p.NeedsWrite = false;
			if (sentSetTo >= 0 && p.PendingSetTo == sentSetTo)
			{
				p.PendingSetTo = -1;
			}
			if (p.PendingSetTo < 0)
			{
				p.Stored = read.Data.Strength;
				p.AtUtc = read.Data.AtUtc;
				p.Known = true;
			}
		}

		// ── Kills ───────────────────────────────────────────────────────────────────────

		/// <summary>
		/// A character died. A raider: counted against its raid, its killer credited, its camp weakened. One of a raided
		/// town's people: counted as a defender lost. One of a camp's own: the camp weakened, and cleared (strength 0) when
		/// none of its people is left standing.
		/// </summary>
		private void CharacterDamageController_OnKilled(ICharacter killer, ICharacter victim)
		{
			if (!(victim is NPC npc))
			{
				return;
			}
			IPlayerCharacter playerKiller = killer as IPlayerCharacter;

			for (int r = 0; r < raids.Count; ++r)
			{
				ActiveRaid raid = raids[r];
				int index = IndexOf(raid.Raiders, npc);
				if (index < 0)
				{
					continue;
				}
				raid.Raiders.RemoveAt(index);
				raid.RaidersKilled++;
				if (playerKiller != null)
				{
					raid.Killers.Add(playerKiller.ID);
				}
				if (raid.Camp != null)
				{
					AddKill(raid.Copy.WorldServerID, raid.Copy.Name, raid.Camp.SiteId);
				}
				return;
			}
			if (TryTakeRetreatingKill(npc))
			{
				return;
			}

			if (!(npc.Spawner is SpawnerRuntime spawner))
			{
				return;
			}
			if (spawner.SiteId >= 0)
			{
				for (int r = 0; r < raids.Count; ++r)
				{
					ActiveRaid raid = raids[r];
					if (!raid.Ending && raid.Target != null && raid.Target.SiteId == spawner.SiteId && raid.Copy != null &&
						raid.Copy.Scene.handle == spawner.Scene.handle)
					{
						raid.DefendersKilled++;
					}
				}
				return;
			}
			if (!campBySpawner.TryGetValue(spawner, out RaidCamp camp) || camp.Copy == null)
			{
				return;
			}
			AddKill(camp.Copy.WorldServerID, camp.Copy.Name, camp.Site.SiteId);
			if (RaidServerRules.IsCampCleared(LivingIn(camp, npc), ParkedIn(camp)))
			{
				SetStrength(camp.Copy.WorldServerID, camp.Copy.Name, camp.Site.SiteId, 0);
				Log.Debug("RaidSystem", $"Camp {camp.Site.Name} in {camp.Copy.Name} cleared: its strength is spent.");
			}
		}

		/// <summary>The camp's people standing in the world, the one just killed left out.</summary>
		private int LivingIn(RaidCamp camp, NPC killed)
		{
			int living = 0;
			for (int s = 0; s < camp.Spawners.Count; ++s)
			{
				npcScratch.Clear();
				AddLivingNpcs(camp.Spawners[s], npcScratch);
				for (int n = 0; n < npcScratch.Count; ++n)
				{
					if (!ReferenceEquals(npcScratch[n], killed))
					{
						++living;
					}
				}
				npcScratch.Clear();
			}
			return living;
		}

		/// <summary>The camp's people parked as data (alive, nobody near).</summary>
		private static int ParkedIn(RaidCamp camp)
		{
			int parked = 0;
			for (int s = 0; s < camp.Spawners.Count; ++s)
			{
				parked += camp.Spawners[s].ParkedCount;
			}
			return parked;
		}

		/// <summary>Scratch for NPCs read off spawners. Main thread only.</summary>
		private readonly List<NPC> npcScratch = new List<NPC>();

		/// <summary>
		/// Appends a spawner's living NPCs (in the world, not corpses) to <paramref name="into"/>, walking its live set without
		/// boxing an enumerator when it is the dictionary's own value collection.
		/// </summary>
		internal static void AddLivingNpcs(SpawnerRuntime spawner, List<NPC> into)
		{
			if (spawner == null)
			{
				return;
			}
			if (spawner.Spawned is Dictionary<long, ISpawnable>.ValueCollection values)
			{
				foreach (ISpawnable spawned in values)
				{
					if (spawned is NPC npc && npc.IsSpawned && IsAlive(npc))
					{
						into.Add(npc);
					}
				}
				return;
			}
			foreach (ISpawnable spawned in spawner.Spawned)
			{
				if (spawned is NPC npc && npc.IsSpawned && IsAlive(npc))
				{
					into.Add(npc);
				}
			}
		}

		/// <summary>Where an NPC is in a list of taken NPCs, or -1.</summary>
		internal static int IndexOf(List<RaidNpc> list, NPC npc)
		{
			for (int i = 0; i < list.Count; ++i)
			{
				if (ReferenceEquals(list[i].Npc, npc) && list[i].ID == npc.ID)
				{
					return i;
				}
			}
			return -1;
		}
	}
}
