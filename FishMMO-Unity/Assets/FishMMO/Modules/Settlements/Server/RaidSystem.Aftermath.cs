using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// What a raid leaves behind: retreating survivors, and in a fallen town's fighting copy its old people, who fade, flee
	/// or are taken captive until a player frees them.
	/// </summary>
	public partial class RaidSystem
	{
		/// <summary>A surviving raider walking back to the muster point.</summary>
		private struct Retreater
		{
			public RaidNpc Npc;
			public SettlementCopy Copy;
			public int CampSiteId;
			public double Until;
		}

		/// <summary>A townsman running from a fallen town (or a freed captive).</summary>
		private struct Fleer
		{
			public RaidNpc Npc;
			public SettlementCopy Copy;
			public double Until;
		}

		/// <summary>A townsman standing bound where the town fell.</summary>
		private struct Captive
		{
			public RaidNpc Npc;
			public SettlementCopy Copy;
			public SettlementSite Town;
			public FactionTemplate RaceFaction;
			public RaceTemplate Race;
			public double ExpiresAt;
			public long FreeingID;
			public float FreeingSeconds;
		}

		private readonly List<Retreater> retreating = new List<Retreater>();
		private readonly List<Fleer> fleeing = new List<Fleer>();
		private readonly List<Captive> captives = new List<Captive>();
		private readonly List<IPlayerCharacter> captivePlayers = new List<IPlayerCharacter>();
		private readonly List<(NPC Npc, SpawnerRuntime Spawner)> townScratch = new List<(NPC, SpawnerRuntime)>();

		private static readonly Comparison<(NPC Npc, SpawnerRuntime Spawner)> byNpcID = (a, b) => a.Npc.ID.CompareTo(b.Npc.ID);

		/// <summary>How many captives stand in a copy now, for the staff list.</summary>
		internal int CaptivesIn(SettlementCopy copy)
		{
			int count = 0;
			for (int i = 0; i < captives.Count; ++i)
			{
				count += ReferenceEquals(captives[i].Copy, copy) ? 1 : 0;
			}
			return count;
		}

		// ── The fall ────────────────────────────────────────────────────────────────────

		/// <summary>
		/// A town fell in its fighting copy: its living people are released from their spawners
		/// (<see cref="SpawnerRuntime.Release"/>, so the change's refresh does not touch them) in a fixed order (by id): guards and patrols fade, and civilians flee, are taken captive or fade
		/// by their index (<see cref="RaidServerRules.FateOf"/>). Corpses stay where they lie.
		/// </summary>
		private void Aftermath(ActiveRaid raid)
		{
			SpawnerHost host = SpawnerHostOrNull();
			spawnerScratch.Clear();
			if (host == null || !host.TryGetSiteSpawners(raid.Copy.Scene, raid.Target.SiteId, true, spawnerScratch))
			{
				spawnerScratch.Clear();
				return;
			}
			townScratch.Clear();
			for (int s = 0; s < spawnerScratch.Count; ++s)
			{
				SpawnerRuntime spawner = spawnerScratch[s];
				npcScratch.Clear();
				AddLivingNpcs(spawner, npcScratch);
				for (int n = 0; n < npcScratch.Count; ++n)
				{
					townScratch.Add((npcScratch[n], spawner));
				}
			}
			npcScratch.Clear();
			spawnerScratch.Clear();
			townScratch.Sort(byNpcID);

			double now = Time.realtimeSinceStartupAsDouble;
			int civilian = 0;
			int fled = 0, taken = 0, faded = 0;
			for (int i = 0; i < townScratch.Count; ++i)
			{
				(NPC npc, SpawnerRuntime spawner) = townScratch[i];
				NPCWardDuty duty = spawner.WardDuty;
				RaidCivilianFate fate = RaidServerRules.FateOf(duty, duty == NPCWardDuty.Civilian ? civilian++ : 0);
				/* Off its spawner's books (no respawn owed for it): a fading one goes straight to the pool, and the others are
				 * left alone by the refresh that follows the change. */
				spawner.Release(npc);
				if (fate == RaidCivilianFate.Fade)
				{
					RuntimeNpcSpawner.DespawnQuietly(npc);
					++faded;
					continue;
				}
				var taken1 = new RaidNpc(npc);
				if (fate == RaidCivilianFate.Flee)
				{
					taken1.Brain?.BeginFlee(FleeDestination(raid.Copy, raid.Target, npc));
					fleeing.Add(new Fleer { Npc = taken1, Copy = raid.Copy, Until = now + RaidRules.FleeSeconds });
					++fled;
				}
				else
				{
					taken1.Brain?.BeginCaptive();
					captives.Add(new Captive
					{
						Npc = taken1,
						Copy = raid.Copy,
						Town = raid.Target,
						Race = npc.RaceTemplate,
						RaceFaction = FactionTemplate.InitialFor(npc.RaceTemplate),
						ExpiresAt = now + RaidRules.CaptiveLifetimeSeconds,
					});
					++taken;
				}
			}
			townScratch.Clear();
			if (fled + taken + faded > 0)
			{
				FishMMO.Logging.Log.Debug("RaidSystem", $"{raid.TownName} fell: {fled} fled, {taken} taken captive, {faded} faded.");
			}
		}

		/// <summary>
		/// Where one of a fallen town's people runs: the nearest other settlement of the scene held by its own race or by an
		/// ally of its race's faction; else <see cref="RaidRules.FleeDistance"/> away from the town's centre.
		/// </summary>
		private static Vector3 FleeDestination(SettlementCopy copy, SettlementSite town, NPC npc)
		{
			Vector3 from = npc.Transform.position;
			RaceTemplate race = npc.RaceTemplate;
			FactionTemplate own = FactionTemplate.InitialFor(race);
			IReadOnlyList<SettlementSite> sites = SettlementSystem.SitesOf(copy);
			SettlementSite best = null;
			float bestDistance = float.PositiveInfinity;
			for (int i = 0; i < sites.Count; ++i)
			{
				SettlementSite site = sites[i];
				if (site == null || site.SiteId == town.SiteId || SettlementStates.ConditionOf(copy.Name, site) == SettlementCondition.Sacked)
				{
					continue;
				}
				float distance = site.GroundDistanceSquared(from);
				if (distance >= bestDistance)
				{
					continue;
				}
				RaceTemplate holder = SettlementStates.HolderRace(copy.Name, site);
				FactionTemplate holders = SettlementStates.HolderFaction(copy.Name, site);
				bool friendly = (race != null && holder != null && holder.ID == race.ID) ||
					(own != null && holders != null && FactionRelations.Level(own, holders) == FactionAllianceLevel.Ally);
				if (friendly)
				{
					best = site;
					bestDistance = distance;
				}
			}
			return best != null ? best.Centre : RaidServerRules.FleeAway(town.Centre, from);
		}

		// ── Ticks ───────────────────────────────────────────────────────────────────────

		/// <summary>Survivors that arrived (or walked long enough) vanish; the dead are left to their corpses.</summary>
		private void TickRetreats(double now)
		{
			for (int i = retreating.Count - 1; i >= 0; --i)
			{
				Retreater retreater = retreating[i];
				if (!retreater.Npc.IsAlive)
				{
					retreating.RemoveAt(i);
					continue;
				}
				if (now >= retreater.Until || (retreater.Npc.Brain != null && retreater.Npc.Brain.HasReachedRaidGoal))
				{
					RuntimeNpcSpawner.DespawnQuietly(retreater.Npc.Npc);
					retreating.RemoveAt(i);
				}
			}
		}

		/// <summary>A retreating raider was killed: its camp is weakened. False when the NPC is not one.</summary>
		private bool TryTakeRetreatingKill(NPC npc)
		{
			for (int i = 0; i < retreating.Count; ++i)
			{
				Retreater retreater = retreating[i];
				if (ReferenceEquals(retreater.Npc.Npc, npc) && retreater.Npc.ID == npc.ID)
				{
					retreating.RemoveAt(i);
					if (retreater.CampSiteId != -1 && retreater.Copy != null)
					{
						AddKill(retreater.Copy.WorldServerID, retreater.Copy.Name, retreater.CampSiteId);
					}
					return true;
				}
			}
			return false;
		}

		/// <summary>Fleeing townsfolk that arrived (or ran long enough) vanish; captives are freed or fade.</summary>
		private void TickAftermath(float dt, double now)
		{
			for (int i = fleeing.Count - 1; i >= 0; --i)
			{
				Fleer fleer = fleeing[i];
				if (!fleer.Npc.IsAlive)
				{
					fleeing.RemoveAt(i);
					continue;
				}
				if (now >= fleer.Until || (fleer.Npc.Brain != null && fleer.Npc.Brain.HasReachedRaidGoal))
				{
					RuntimeNpcSpawner.DespawnQuietly(fleer.Npc.Npc);
					fleeing.RemoveAt(i);
				}
			}

			if (captives.Count == 0)
			{
				return;
			}
			SettlementCopy gatheredFor = null;
			float free2 = RaidRules.FreeCaptiveRadius * RaidRules.FreeCaptiveRadius;
			for (int i = captives.Count - 1; i >= 0; --i)
			{
				Captive captive = captives[i];
				if (!captive.Npc.IsAlive)
				{
					captives.RemoveAt(i);
					continue;
				}
				if (now >= captive.ExpiresAt)
				{
					RuntimeNpcSpawner.DespawnQuietly(captive.Npc.Npc);
					captives.RemoveAt(i);
					continue;
				}
				if (!ReferenceEquals(gatheredFor, captive.Copy))
				{
					GatherPlayers(captive.Copy.Scene, captivePlayers);
					gatheredFor = captive.Copy;
				}

				Vector3 at = captive.Npc.Npc.Transform.position;
				IPlayerCharacter freer = null;
				for (int p = 0; p < captivePlayers.Count && freer == null; ++p)
				{
					IPlayerCharacter player = captivePlayers[p];
					if (!IsAlive(player) || (player.Transform.position - at).sqrMagnitude > free2)
					{
						continue;
					}
					if (captive.RaceFaction == null || !player.TryGet(out IFactionStandings standings) ||
						RaidServerRules.LevelForStanding(standings.GetStanding(captive.RaceFaction)) != FactionAllianceLevel.Enemy)
					{
						freer = player;
					}
				}
				if (freer != null && IsGuarded(captive, at))
				{
					freer = null;
				}
				if (freer == null)
				{
					captive.FreeingID = 0;
					captive.FreeingSeconds = 0f;
				}
				else if (captive.FreeingID == freer.ID)
				{
					captive.FreeingSeconds += dt;
				}
				else
				{
					captive.FreeingID = freer.ID;
					captive.FreeingSeconds = dt;
				}

				if (freer != null && captive.FreeingSeconds >= RaidRules.FreeCaptiveSeconds)
				{
					captives.RemoveAt(i);
					Free(captive, freer, now);
					continue;
				}
				captives[i] = captive;
			}
			captivePlayers.Clear();
		}

		/// <summary>
		/// Whether a living raider, or one of the town's new people (its squatters or occupiers: any of another race than the
		/// captive), stands within <see cref="RaidRules.FreeCaptiveClearRadius"/> of a captive.
		/// </summary>
		private bool IsGuarded(Captive captive, Vector3 at)
		{
			float clear2 = RaidRules.FreeCaptiveClearRadius * RaidRules.FreeCaptiveClearRadius;
			for (int r = 0; r < raids.Count; ++r)
			{
				ActiveRaid raid = raids[r];
				if (!ReferenceEquals(raid.Copy, captive.Copy))
				{
					continue;
				}
				for (int n = 0; n < raid.Raiders.Count; ++n)
				{
					RaidNpc raider = raid.Raiders[n];
					if (raider.IsAlive && (raider.Npc.Transform.position - at).sqrMagnitude <= clear2)
					{
						return true;
					}
				}
			}
			return TownPeopleIn(captive.Copy, captive.Town.SiteId, at, clear2, captive.Race) > 0;
		}

		/// <summary>A captive freed: it runs for safety, and its rescuer earns standing with its race and a few coins.</summary>
		private void Free(Captive captive, IPlayerCharacter freer, double now)
		{
			NPC npc = captive.Npc.Npc;
			captive.Npc.Brain?.BeginFlee(FleeDestination(captive.Copy, captive.Town, npc));
			fleeing.Add(new Fleer { Npc = captive.Npc, Copy = captive.Copy, Until = now + RaidRules.FleeSeconds });

			string reward = string.Empty;
			if (captive.RaceFaction != null && freer.TryGet(out IFactionStandings standings))
			{
				standings.Add(captive.RaceFaction, RaidRules.FreeCaptiveStanding);
				reward = $" +{RaidRules.FreeCaptiveStanding} standing with the {captive.RaceFaction.Name}";
			}
			int coins = RaidRules.FreeCaptiveCoins(0);
			if (GrantCoins(freer, coins))
			{
				reward += reward.Length > 0 ? $", {coins} coins" : $" {coins} coins";
			}
			string who = string.IsNullOrEmpty(npc.Name) ? "a captive" : npc.Name;
			Tell(freer, $"You freed {who}." + (reward.Length > 0 ? $" ({reward.TrimStart()})" : string.Empty));
		}

		// ── Forgetting ──────────────────────────────────────────────────────────────────

		/// <summary>A copy unloaded: whatever the aftermath left in it went with it.</summary>
		private void ForgetCopyAftermath(SettlementCopy copy)
		{
			for (int i = retreating.Count - 1; i >= 0; --i)
			{
				if (ReferenceEquals(retreating[i].Copy, copy))
				{
					retreating.RemoveAt(i);
				}
			}
			for (int i = fleeing.Count - 1; i >= 0; --i)
			{
				if (ReferenceEquals(fleeing[i].Copy, copy))
				{
					fleeing.RemoveAt(i);
				}
			}
			for (int i = captives.Count - 1; i >= 0; --i)
			{
				if (ReferenceEquals(captives[i].Copy, copy))
				{
					captives.RemoveAt(i);
				}
			}
		}

		private void ClearAftermath()
		{
			retreating.Clear();
			fleeing.Clear();
			captives.Clear();
			captivePlayers.Clear();
			townScratch.Clear();
		}
	}
}
