using System;
using System.Collections.Generic;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using Nucleus.Managers.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The checks that start raids, the claim, and the muster: which camp marches on which town, in which copy, and the
	/// party spawned and sent on its way.
	/// </summary>
	public partial class RaidSystem
	{
		private readonly List<SettlementCopy> checkCopies = new List<SettlementCopy>();
		private readonly HashSet<(long World, string Scene)> checkedScenes = new HashSet<(long, string)>();

		// ── Checks ──────────────────────────────────────────────────────────────────────

		/// <summary>Every <see cref="RaidRules.CheckSeconds"/>: each scene name of each world on this server, once.</summary>
		private void CheckAll()
		{
			if (Settlements == null)
			{
				return;
			}
			checkCopies.Clear();
			checkedScenes.Clear();
			settlements.CopiesWithWorld(checkCopies);
			for (int i = 0; i < checkCopies.Count; ++i)
			{
				SettlementCopy copy = checkCopies[i];
				if (checkedScenes.Add((copy.WorldServerID, copy.Name)))
				{
					try
					{
						CheckScene(copy.WorldServerID, copy.Name);
					}
					catch (Exception ex)
					{
						Log.Error("RaidSystem", $"Raid check of {copy.Name} failed: {ex}");
					}
				}
			}
			checkCopies.Clear();
			checkedScenes.Clear();
		}

		/// <summary>
		/// One scene name: a full camp with an enemy town in reach that players watch claims it; a ruin left long enough is
		/// taken back by the nearest settling town, if watched.
		/// </summary>
		private void CheckScene(long worldServerID, string sceneName)
		{
			SettlementCopy built = null;
			for (int i = 0; i < checkCopies.Count && built == null; ++i)
			{
				SettlementCopy copy = checkCopies[i];
				if (copy.WorldServerID == worldServerID && string.Equals(copy.Name, sceneName, StringComparison.Ordinal) && CampsOf(copy) != null)
				{
					built = copy;
				}
			}
			if (built == null)
			{
				return;
			}
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(built);
			if (sites.Count == 0)
			{
				return;
			}
			Func<SettlementSite, SettlementCondition> conditionOf = site => SettlementStates.ConditionOf(sceneName, site);
			Func<SettlementSite, FactionTemplate> holderFactionOf = site => SettlementStates.HolderFaction(sceneName, site);

			// Raids.
			IReadOnlyList<RaidCamp> camps = CampsOf(built);
			for (int c = 0; c < camps.Count; ++c)
			{
				RaidCamp camp = camps[c];
				if (!camp.CanRaid || RaidFrom(worldServerID, sceneName, camp.Site.SiteId) != null ||
					!TryCurrentStrength(worldServerID, sceneName, camp.Site.SiteId, out int strength) || !RaidRules.IsReadyToRaid(strength) ||
					!RaidRules.TryPickTarget(camp.Site, camp.Faction, sites, conditionOf, holderFactionOf, out SettlementSite target) ||
					RaidOn(worldServerID, sceneName, target.SiteId) != null)
				{
					continue;
				}
				SettlementCopy fight = MostWatched(worldServerID, sceneName, target);
				if (fight == null)
				{
					continue;
				}
				// The camp as the fighting copy has it (its spawners there); its entries are the same in every copy.
				RaidCamp fightCamp = TryGetCamp(fight, camp.Site.SiteId, out RaidCamp there) ? there : camp;
				BeginRaid(fight, fightCamp, target, strength, false, null);
			}

			// Resettlement of ruins.
			Func<SettlementSite, RaceTemplate> holderRaceOf = site => SettlementStates.HolderRace(sceneName, site);
			DateTime now = DateTime.UtcNow;
			for (int s = 0; s < sites.Count; ++s)
			{
				SettlementSite ruin = sites[s];
				if (ruin == null || conditionOf(ruin) != SettlementCondition.Sacked || RaidOn(worldServerID, sceneName, ruin.SiteId) != null ||
					!settlements.TryGetUpdatedAt(worldServerID, sceneName, ruin.SiteId, out DateTime sackedAt) || !RaidRules.IsResettleDue(sackedAt, now) ||
					!RaidRules.TryPickResettler(ruin, SettlementStates.SquatterFaction(sceneName, ruin), sites, conditionOf, holderRaceOf, holderFactionOf, out SettlementSite source))
				{
					continue;
				}
				SettlementCopy fight = MostWatched(worldServerID, sceneName, ruin);
				if (fight != null)
				{
					BeginResettle(fight, ruin, source, false, null);
				}
			}
		}

		/// <summary>
		/// Of this server's copies of a scene, the one with the most living players watching a town (within its radius plus
		/// <see cref="RaidRules.WatchMargin"/>); null when none has <see cref="RaidRules.MinWatchers"/>.
		/// </summary>
		private SettlementCopy MostWatched(long worldServerID, string sceneName, SettlementSite town)
		{
			SettlementCopy best = null;
			int most = RaidRules.MinWatchers - 1;
			float radius = RaidRules.WatchRadius(town);
			for (int i = 0; i < checkCopies.Count; ++i)
			{
				SettlementCopy copy = checkCopies[i];
				if (copy.WorldServerID != worldServerID || !string.Equals(copy.Name, sceneName, StringComparison.Ordinal))
				{
					continue;
				}
				int watchers = CountPlayersNear(copy.Scene, town.Centre, radius);
				if (watchers > most)
				{
					most = watchers;
					best = copy;
				}
			}
			return best;
		}

		// ── Starting ────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Starts a raid from a camp on a town in a copy: the camp's strength is read again from the database (unless staff
		/// started it) and, still full, the town is claimed; the party musters once the claim lands.
		/// </summary>
		private void BeginRaid(SettlementCopy copy, RaidCamp camp, SettlementSite target, int strength, bool byStaff, Action<string> report)
		{
			var raid = new ActiveRaid
			{
				Kind = RaidKind.Raid,
				Copy = copy,
				Target = target,
				Camp = camp.Site,
				RaiderName = camp.Site.Name,
				TownName = SettlementStates.NameOf(copy.Name, target),
				RaiderFaction = camp.Faction,
				RaiderRace = camp.Race,
				Settles = camp.Settles,
				HolderFaction = SettlementStates.HolderFaction(copy.Name, target),
				Strength = strength,
				ByStaff = byStaff,
				Report = report,
			};
			raid.Entries.AddRange(camp.Entries);
			raids.Add(raid);
			if (byStaff)
			{
				Claim(raid, null);
			}
			else
			{
				Recheck(raid);
			}
		}

		/// <summary>
		/// Starts the resettlement of a ruin by a town's guards and patrols, spawned as the town's holders; claimed like a
		/// raid, with no camp strength involved.
		/// </summary>
		private void BeginResettle(SettlementCopy copy, SettlementSite ruin, SettlementSite source, bool byStaff, Action<string> report)
		{
			RaceTemplate settlers = SettlementStates.HolderRace(copy.Name, source);
			var raid = new ActiveRaid
			{
				Kind = RaidKind.Resettle,
				Copy = copy,
				Target = ruin,
				Source = source,
				RaiderName = SettlementStates.NameOf(copy.Name, source),
				TownName = SettlementStates.NameOf(copy.Name, ruin),
				RaiderFaction = SettlementStates.HolderFaction(copy.Name, source),
				RaiderRace = settlers,
				SpawnRace = settlers,
				Settles = true,
				HolderFaction = SettlementStates.SquatterFaction(copy.Name, ruin),
				Strength = 0,
				ByStaff = byStaff,
				Report = report,
			};
			raids.Add(raid);
			Claim(raid, byStaff ? "started by staff" : null);
		}

		/// <summary>Reads the camp's strength afresh (another server may have spent or cleared it), then claims if still full.</summary>
		private void Recheck(ActiveRaid raid)
		{
			if (!TryGetRaidService(out IRaidService service))
			{
				Drop(raid, "The raid records are unavailable.");
				return;
			}
			long world = raid.Copy.WorldServerID;
			string scene = raid.Copy.Name;
			int site = raid.Camp.SiteId;
			bool queued = TryEnqueueAsyncWork(async () =>
			{
				SettlementStore.Read<CampData> read;
				try
				{
					read = await RaidStore.AdjustCampAsync(service, world, scene, site, 0, -1, "raid check");
				}
				catch (Exception ex)
				{
					read = new SettlementStore.Read<CampData>(false, default, ex.Message);
				}
				Post(() => FinishRecheck(raid, read));
			});
			if (!queued)
			{
				Drop(raid, "The server is busy; try again.");
			}
		}

		private void FinishRecheck(ActiveRaid raid, SettlementStore.Read<CampData> read)
		{
			if (raid.Ending || !raids.Contains(raid))
			{
				return;
			}
			if (!read.Ok)
			{
				Drop(raid, null);
				Log.Warning("RaidSystem", $"Re-reading camp {raid.RaiderName} in {raid.Copy.Name} failed; no raid: {read.Error}");
				return;
			}
			if (pressure.TryGetValue((raid.Copy.WorldServerID, raid.Copy.Name, raid.Camp.SiteId), out CampPressure p) && !p.InFlight && p.PendingSetTo < 0)
			{
				p.Stored = read.Data.Strength;
				p.AtUtc = read.Data.AtUtc;
				p.Known = true;
				p.NeedsWrite = false;
			}
			if (!TryCurrentStrength(raid.Copy.WorldServerID, raid.Copy.Name, raid.Camp.SiteId, out int strength) || !RaidRules.IsReadyToRaid(strength))
			{
				Drop(raid, null);
				return;
			}
			raid.Strength = strength;
			Claim(raid, null);
		}

		/// <summary>Claims the town in the raid log; the database refuses a second active raid on it.</summary>
		private void Claim(ActiveRaid raid, string note)
		{
			if (!TryGetRaidService(out IRaidService service))
			{
				Drop(raid, "The raid records are unavailable.");
				return;
			}
			long world = raid.Copy.WorldServerID;
			string scene = raid.Copy.Name;
			int target = raid.Target.SiteId;
			int source = raid.SourceSiteId;
			RaidKind kind = raid.Kind;
			int factionID = raid.RaiderFaction != null ? raid.RaiderFaction.ID : 0;
			int raceID = raid.RaiderRace != null ? raid.RaiderRace.ID : 0;
			string claimedBy = ClaimedBy();
			string claimNote = note ?? (raid.ByStaff ? "started by staff" : null);
			bool queued = TryEnqueueAsyncWork(async () =>
			{
				SettlementStore.Read<long> read;
				try
				{
					read = await RaidStore.TryClaimAsync(service, world, scene, target, source, kind, factionID, raceID, claimedBy, claimNote);
				}
				catch (Exception ex)
				{
					read = new SettlementStore.Read<long>(false, 0, ex.Message);
				}
				Post(() => FinishClaim(raid, read));
			});
			if (!queued)
			{
				Drop(raid, "The server is busy; try again.");
			}
		}

		private void FinishClaim(ActiveRaid raid, SettlementStore.Read<long> read)
		{
			if (raid.Ending || !raids.Contains(raid))
			{
				// Stopped or abandoned while the claim was out: a claim that landed is closed at once.
				if (read.Ok && read.Data > 0)
				{
					raid.ID = read.Data;
					FinishInLog(raid, raid.Outcome == RaidOutcome.Active ? RaidOutcome.Abandoned : raid.Outcome, 0, "ended before the muster", false);
				}
				return;
			}
			if (!read.Ok)
			{
				Log.Warning("RaidSystem", $"Claiming {raid.TownName} in {raid.Copy.Name} failed: {read.Error}");
				Drop(raid, "The claim could not be written.");
				return;
			}
			if (read.Data <= 0)
			{
				Drop(raid, $"{raid.TownName} is already being raided (claimed elsewhere).");
				return;
			}
			raid.ID = read.Data;

			string invalid = WhyNotMuster(raid);
			if (invalid == null && !Muster(raid, out invalid))
			{
				invalid = invalid ?? "no raider could be mustered";
			}
			if (invalid != null)
			{
				EndQuietly(raid, RaidOutcome.Abandoned, invalid, false);
				return;
			}
			raid.Phase = RaidPhase.Marching;
			raid.MusteredAt = Time.realtimeSinceStartupAsDouble;
			Notify(raid);
			string what = raid.Kind == RaidKind.Resettle ? "settlers" : "raiders";
			raid.Report?.Invoke($"{raid.RaidersMustered} {what} from {raid.RaiderName} march on {raid.TownName} (raid {raid.ID}).");
			Log.Info("RaidSystem", $"Raid {raid.ID}: {raid.RaidersMustered} {what} from {raid.RaiderName} march on {raid.TownName} in {raid.Copy.Name} (handle {raid.Copy.Scene.handle}).");
		}

		/// <summary>Why a claimed raid can no longer muster (its copy gone, its town changed meanwhile); null when it can.</summary>
		private string WhyNotMuster(ActiveRaid raid)
		{
			if (Settlements == null || !settlements.TryGetCopy(raid.Copy.Scene, out SettlementCopy copy) || !ReferenceEquals(copy, raid.Copy) ||
				!raid.Copy.Scene.isLoaded)
			{
				return "the scene copy unloaded";
			}
			SettlementCondition condition = SettlementStates.ConditionOf(raid.Copy.Name, raid.Target);
			if (raid.Kind == RaidKind.Raid)
			{
				return RaidRules.IsRaidable(raid.Target, condition) ? null : "the town changed hands before the muster";
			}
			if (condition != SettlementCondition.Sacked)
			{
				return "the ruin was taken before the muster";
			}
			SettlementCondition source = SettlementStates.ConditionOf(raid.Copy.Name, raid.Source);
			return source == SettlementCondition.Held || source == SettlementCondition.Occupied ? null : "the settlers' town fell before the muster";
		}

		/// <summary>Forgets a raid that never claimed its town, telling staff why when they started it.</summary>
		private void Drop(ActiveRaid raid, string why)
		{
			raid.Ending = true;
			raids.Remove(raid);
			if (!string.IsNullOrEmpty(why))
			{
				raid.Report?.Invoke(why);
			}
		}

		// ── Muster ──────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Spawns the party at the muster point (snapped to the navmesh by the route) as one group and sends it marching on
		/// the town's centre. False, with the reason, when there is no route or no raider could be spawned.
		/// </summary>
		private bool Muster(ActiveRaid raid, out string why)
		{
			why = null;
			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			if (networkManager == null)
			{
				why = "no network manager";
				return false;
			}
			if (raid.Kind == RaidKind.Resettle && !GatherSettlers(raid))
			{
				why = "the settlers' town has no guards to send";
				return false;
			}
			if (raid.Entries.Count == 0)
			{
				why = "the camp has no raiders";
				return false;
			}

			Vector3 from = RaidRules.MusterPoint(raid.Kind == RaidKind.Raid ? raid.Camp.Centre : raid.Source.Centre, raid.Target);
			var route = new List<Vector3>();
			if (!RaidRoute.TryBuild(raid.Copy.Scene, from, raid.Target.Centre, RaidRules.RouteStep, route) || route.Count == 0)
			{
				why = "no route from the muster point to the town";
				return false;
			}
			raid.Route = route;
			raid.HoldRadius = RaidRules.HoldRadius(raid.Target);

			int size = raid.Kind == RaidKind.Resettle ? RaidRules.ResettlePartySize : RaidRules.PartySize(raid.Strength);
			size = Mathf.Clamp(size, 1, RaidRules.MaxPartySize);
			Vector3 muster = route[0];
			Vector3 facing = raid.Target.Centre - muster;
			facing.y = 0f;
			Quaternion rotation = facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity;

			raid.Group = new NPCGroup(PackTactic.None, true, NPCGroup.DEFAULT_ORBIT_RADIUS, NPCGroup.DEFAULT_KITE_ROTATION_SPEED);
			for (int i = 0; i < size; ++i)
			{
				NPCSpawnableSettings entry = raid.Entries[RaidServerRules.EntryFor(i, raid.Entries.Count)];
				Vector3 position = RaidServerRules.MusterSlot(muster, i, size);
				if (!RuntimeNpcSpawner.TrySpawn(networkManager, raid.Copy.Scene, entry, position, rotation, raid.SpawnRace, null, out NPC npc) || npc == null)
				{
					continue;
				}
				var raider = new RaidNpc(npc);
				raid.Raiders.Add(raider);
				if (raider.Brain != null)
				{
					raid.Group.AddMember(raider.Brain, entry.PackRole);
				}
			}
			raid.RaidersMustered = raid.Raiders.Count;
			if (raid.Raiders.Count == 0)
			{
				raid.Group.Dissolve();
				raid.Group = null;
				why = "no raider could be spawned";
				return false;
			}
			for (int i = 0; i < raid.Raiders.Count; ++i)
			{
				raid.Raiders[i].Brain?.BeginMarch(route, raid.Target.Centre, raid.HoldRadius);
			}
			return true;
		}

		/// <summary>A resettlement's party: the guard and patrol entries of the source town's spawners in the fighting copy.</summary>
		private bool GatherSettlers(ActiveRaid raid)
		{
			raid.Entries.Clear();
			SpawnerHost host = SpawnerHostOrNull();
			spawnerScratch.Clear();
			if (host == null || !host.TryGetSiteSpawners(raid.Copy.Scene, raid.Source.SiteId, true, spawnerScratch))
			{
				spawnerScratch.Clear();
				return false;
			}
			for (int s = 0; s < spawnerScratch.Count; ++s)
			{
				SpawnerDefinition definition = spawnerScratch[s]?.Definition;
				NPCWardDuty duty = definition?.Ward != null && definition.Ward.Enabled ? definition.Ward.Duty : NPCWardDuty.None;
				if (duty != NPCWardDuty.Guard && duty != NPCWardDuty.Patrol)
				{
					continue;
				}
				for (int e = 0; definition.Spawnables != null && e < definition.Spawnables.Count; ++e)
				{
					if (definition.Spawnables[e] is NPCSpawnableSettings entry && !raid.Entries.Contains(entry))
					{
						raid.Entries.Add(entry);
					}
				}
			}
			spawnerScratch.Clear();
			return raid.Entries.Count > 0;
		}

		// ── Staff ───────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Staff start a raid on a town (or, for a ruin, its resettlement) in their copy, whatever the camp's strength and
		/// whoever watches. Without a camp named, the nearest camp that can raid and is an enemy of the town's holders sends
		/// it. Returns why not, or null when the claim is under way (<paramref name="report"/> hears how it went).
		/// </summary>
		internal string StartByStaff(SettlementCopy copy, SettlementSite town, CampSite named, Action<string> report)
		{
			if (copy == null || town == null)
			{
				return "No such town.";
			}
			string townName = SettlementStates.NameOf(copy.Name, town);
			if (RaidOn(copy.WorldServerID, copy.Name, town.SiteId) != null)
			{
				return $"{townName} is already being raided from this server.";
			}
			SettlementCondition condition = SettlementStates.ConditionOf(copy.Name, town);
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			string sceneName = copy.Name;
			if (condition == SettlementCondition.Sacked)
			{
				if (named != null)
				{
					return $"{townName} is a ruin: only a settling town takes it back. Leave the camp out.";
				}
				if (!RaidRules.TryPickResettler(town, SettlementStates.SquatterFaction(sceneName, town), sites,
					site => SettlementStates.ConditionOf(sceneName, site), site => SettlementStates.HolderRace(sceneName, site),
					site => SettlementStates.HolderFaction(sceneName, site), out SettlementSite source))
				{
					return $"No settling town in this scene can take {townName} back.";
				}
				BeginResettle(copy, town, source, true, report);
				return null;
			}
			if (!RaidRules.IsRaidable(town, condition))
			{
				return $"{townName} is a capital; capitals are never raided.";
			}
			IReadOnlyList<RaidCamp> camps = CampsOf(copy);
			if (camps == null)
			{
				return "This copy's camps are not known yet (its spawners are still starting); try again shortly.";
			}
			RaidCamp camp = null;
			if (named != null)
			{
				if (!TryGetCamp(copy, named.SiteId, out camp) || !camp.CanRaid)
				{
					return $"{named.Name} has nobody who can raid.";
				}
			}
			else
			{
				FactionTemplate holders = SettlementStates.HolderFaction(sceneName, town);
				float best = float.PositiveInfinity;
				for (int i = 0; i < camps.Count; ++i)
				{
					RaidCamp candidate = camps[i];
					if (!candidate.CanRaid || holders == null || FactionRelations.Level(candidate.Faction, holders) != FactionAllianceLevel.Enemy)
					{
						continue;
					}
					float distance = town.GroundDistanceSquared(candidate.Site.Centre);
					if (distance < best)
					{
						best = distance;
						camp = candidate;
					}
				}
				if (camp == null)
				{
					return $"No camp in this scene that can raid is an enemy of {townName}'s holders. Name one.";
				}
			}
			if (RaidFrom(copy.WorldServerID, sceneName, camp.Site.SiteId) != null)
			{
				return $"{camp.Site.Name} is already raiding.";
			}
			int strength = TryCurrentStrength(copy.WorldServerID, sceneName, camp.Site.SiteId, out int known) ? known : RaidRules.InitialStrength;
			BeginRaid(copy, camp, town, strength, true, report);
			return null;
		}

		/// <summary>Staff stop a raid this server runs on a town: its raiders vanish and it is logged as cancelled. Returns why not, or null.</summary>
		internal string StopByStaff(SettlementCopy copy, SettlementSite town, Action<string> report)
		{
			ActiveRaid raid = copy != null && town != null ? RaidOn(copy.WorldServerID, copy.Name, town.SiteId) : null;
			string townName = copy != null && town != null ? SettlementStates.NameOf(copy.Name, town) : "That town";
			if (raid == null || raid.Ending)
			{
				return $"{townName} is not being raided from this server.";
			}
			raid.Report = report;
			raid.Outcome = RaidOutcome.Cancelled;
			EndQuietly(raid, RaidOutcome.Cancelled, "stopped by staff", false);
			return null;
		}
	}
}
