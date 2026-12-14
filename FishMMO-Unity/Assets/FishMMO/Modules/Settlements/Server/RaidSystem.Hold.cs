using System;
using System.Collections.Generic;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The hold and the end of a raid: every <see cref="RaidRules.HoldTickSeconds"/> the raiders and defenders in the town's
	/// centre are counted, the hold advanced or paused, and the raid ended when it is won, repelled or out of time.
	/// </summary>
	public partial class RaidSystem
	{
		private readonly List<IPlayerCharacter> holdPlayers = new List<IPlayerCharacter>();

		/// <summary>One hold tick for every raid, then the retreats and the aftermath.</summary>
		private void HoldTick(float dt)
		{
			double now = Time.realtimeSinceStartupAsDouble;
			for (int i = raids.Count - 1; i >= 0; --i)
			{
				if (i >= raids.Count)
				{
					continue;
				}
				ActiveRaid raid = raids[i];
				if (raid.ID <= 0 || raid.Ending || raid.Phase == RaidPhase.Mustering)
				{
					continue;
				}
				try
				{
					TickRaid(raid, dt, now);
				}
				catch (Exception ex)
				{
					Log.Error("RaidSystem", $"Raid {raid.ID} tick failed; abandoning it: {ex}");
					if (!raid.Ending)
					{
						EndQuietly(raid, RaidOutcome.Abandoned, "the raid failed", false);
					}
				}
			}
			TickRetreats(now);
			TickAftermath(dt, now);
		}

		private void TickRaid(ActiveRaid raid, float dt, double now)
		{
			for (int r = raid.Raiders.Count - 1; r >= 0; --r)
			{
				if (!raid.Raiders[r].IsAlive)
				{
					raid.Raiders.RemoveAt(r);
				}
			}
			if (raid.Raiders.Count == 0)
			{
				EndRetreat(raid, RaidOutcome.Repelled);
				return;
			}
			if (RaidRules.IsPastDeadline((float)(now - raid.MusteredAt)))
			{
				EndRetreat(raid, RaidOutcome.TimedOut);
				return;
			}

			Vector3 centre = raid.Target.Centre;
			float hold2 = raid.HoldRadius * raid.HoldRadius;
			int raidersIn = 0;
			IFactionController raiderSide = null;
			for (int r = 0; r < raid.Raiders.Count; ++r)
			{
				NPC npc = raid.Raiders[r].Npc;
				if (raiderSide == null)
				{
					npc.TryGet(out raiderSide);
				}
				if (GroundDistanceSquared(npc.Transform.position, centre) <= hold2)
				{
					++raidersIn;
				}
			}

			if (raid.Phase == RaidPhase.Marching)
			{
				if (raidersIn == 0)
				{
					return;
				}
				raid.Phase = RaidPhase.Holding;
				Notify(raid);
			}

			int defendersIn = TownPeopleIn(raid.Copy, raid.Target.SiteId, centre, hold2, null);
			float near2 = RaidRules.ParticipantRadius(raid.Target);
			near2 *= near2;
			GatherPlayers(raid.Copy.Scene, holdPlayers);
			for (int p = 0; p < holdPlayers.Count; ++p)
			{
				IPlayerCharacter player = holdPlayers[p];
				if (!IsAlive(player))
				{
					continue;
				}
				float d2 = GroundDistanceSquared(player.Transform.position, centre);
				if (d2 > near2)
				{
					continue;
				}
				raid.Near.Add(player.ID);
				if (d2 <= hold2 && RaidServerRules.IsDefender(true, TowardHolders(player, raid), TowardRaiders(player, raid, raiderSide)))
				{
					++defendersIn;
				}
			}
			holdPlayers.Clear();

			raid.Held = RaidRules.HoldStep(raidersIn, defendersIn, raid.Held, dt, out bool won);
			if (won)
			{
				EndWon(raid);
				return;
			}
			byte percent = RaidRules.HoldPercent(raid.Held);
			if (percent != raid.LastNoticePercent && now - raid.LastNoticeAt >= RaidRules.ProgressNoticeSeconds)
			{
				Notify(raid);
			}
		}

		/// <summary>The squared distance across the ground between two points.</summary>
		internal static float GroundDistanceSquared(Vector3 a, Vector3 b)
		{
			float dx = a.x - b.x, dz = a.z - b.z;
			return dx * dx + dz * dz;
		}

		/// <summary>
		/// How many of a site's own people (its town-people spawners' living NPCs) stand within a radius of a point in a copy,
		/// those of <paramref name="exceptRace"/> left out.
		/// </summary>
		private int TownPeopleIn(SettlementCopy copy, int siteId, Vector3 point, float radiusSquared, RaceTemplate exceptRace)
		{
			SpawnerHost host = SpawnerHostOrNull();
			spawnerScratch.Clear();
			if (host == null || copy == null || !host.TryGetSiteSpawners(copy.Scene, siteId, true, spawnerScratch))
			{
				spawnerScratch.Clear();
				return 0;
			}
			int count = 0;
			for (int s = 0; s < spawnerScratch.Count; ++s)
			{
				npcScratch.Clear();
				AddLivingNpcs(spawnerScratch[s], npcScratch);
				for (int n = 0; n < npcScratch.Count; ++n)
				{
					NPC npc = npcScratch[n];
					if ((exceptRace == null || npc.RaceTemplate == null || npc.RaceTemplate.ID != exceptRace.ID) &&
						GroundDistanceSquared(npc.Transform.position, point) <= radiusSquared)
					{
						++count;
					}
				}
			}
			npcScratch.Clear();
			spawnerScratch.Clear();
			return count;
		}

		/// <summary>A player's side toward the town's holders (by standing); Neutral when the town has none.</summary>
		private static FactionAllianceLevel TowardHolders(IPlayerCharacter player, ActiveRaid raid)
		{
			return raid.HolderFaction != null && player.TryGet(out IFactionStandings standings)
				? RaidServerRules.LevelForStanding(standings.GetStanding(raid.HolderFaction))
				: FactionAllianceLevel.Neutral;
		}

		/// <summary>A player's side toward the raiders: as the faction rules see them against a raider, else by standing.</summary>
		private static FactionAllianceLevel TowardRaiders(IPlayerCharacter player, ActiveRaid raid, IFactionController raiderSide)
		{
			if (raiderSide != null && player.TryGet(out IFactionController side))
			{
				return side.GetAllianceLevel(raiderSide);
			}
			return raid.RaiderFaction != null && player.TryGet(out IFactionStandings standings)
				? RaidServerRules.LevelForStanding(standings.GetStanding(raid.RaiderFaction))
				: FactionAllianceLevel.Neutral;
		}

		// ── Ends ────────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Won: the town's new state is written (cause "raid"); once it lands, the aftermath plays out in the fighting copy,
		/// the raiders vanish (the town's new people respawn in their place) and the change is applied everywhere.
		/// </summary>
		private void EndWon(ActiveRaid raid)
		{
			if (Settlements == null || !settlements.TryGetSettlementService(out ISettlementService service))
			{
				EndQuietly(raid, RaidOutcome.Abandoned, "the settlement records are unavailable", false);
				return;
			}
			raid.Ending = true;
			raid.Outcome = RaidOutcome.Won;

			RaceTemplate original = SettlementStates.RaceByKey(raid.Target.OriginalRaceKey);
			int originalRaceID = original != null ? original.ID : 0;
			RaidServerRules.WinChange change = RaidServerRules.ChangeForWin(raid.Kind, raid.Settles,
				raid.RaiderRace != null ? raid.RaiderRace.ID : 0, raid.RaiderFaction != null ? raid.RaiderFaction.ID : 0,
				RaidRules.IsOutlaw(raid.RaiderFaction), originalRaceID);
			string name = null;
			if (change.Renames)
			{
				int nextRevision = settlements.AppliedRevision(raid.Copy.WorldServerID, raid.Copy.Name, raid.Target.SiteId) + 1;
				name = SettlementNaming.NameFor(raid.Target, raid.RaiderRace, nextRevision);
			}
			else if (change.Condition == SettlementCondition.Sacked &&
				SettlementStates.TryGetOverride(raid.Copy.Name, raid.Target.SiteId, out SettlementState current))
			{
				// A ruin keeps the name it had.
				name = current.Name;
			}

			long world = raid.Copy.WorldServerID;
			string scene = raid.Copy.Name;
			int site = raid.Target.SiteId;
			string actor = raid.RaiderName;
			bool queued = TryEnqueueAsyncWork(async () =>
			{
				SettlementStore.Read<int> read;
				try
				{
					read = await SettlementStore.SetAsync(service, world, scene, site, change.Condition, change.HolderRaceID, name, actor,
						originalRaceID, SettlementStore.RaidCause, change.HolderFactionID);
				}
				catch (Exception ex)
				{
					read = new SettlementStore.Read<int>(false, 0, ex.Message);
				}
				Post(() => FinishWon(raid, change, name, actor, read));
			});
			if (!queued)
			{
				raid.Ending = false;
				EndQuietly(raid, RaidOutcome.Abandoned, "the server was too busy to write the town", false);
			}
		}

		private void FinishWon(ActiveRaid raid, RaidServerRules.WinChange change, string name, string actor, SettlementStore.Read<int> read)
		{
			if (!read.Ok)
			{
				Log.Error("RaidSystem", $"Raid {raid.ID} was won but {raid.TownName} could not be written; abandoned: {read.Error}");
				DespawnRaiders(raid);
				Complete(raid, RaidOutcome.Abandoned, "won, but the town could not be written", false);
				return;
			}
			bool copyLoaded = Settlements != null && settlements.TryGetCopy(raid.Copy.Scene, out SettlementCopy copy) &&
				ReferenceEquals(copy, raid.Copy) && raid.Copy.Scene.isLoaded;
			if (copyLoaded)
			{
				// Before the change is applied: the refresh must find the old townsfolk already taken out.
				Aftermath(raid);
			}
			DespawnRaiders(raid);
			settlements?.EnqueueApply(SettlementStore.RowFor(raid.Copy.WorldServerID, raid.Copy.Name, raid.Target.SiteId, change.Condition,
				change.HolderRaceID, name, actor, read.Data, DateTime.UtcNow, change.HolderFactionID));
			Log.Info("RaidSystem", $"Raid {raid.ID}: {raid.RaiderName} took {raid.TownName} in {raid.Copy.Name}: now {change.Condition}" +
				(change.HolderRaceID != 0 && raid.RaiderRace != null ? $" ({raid.RaiderRace.Name})" : string.Empty) +
				(string.IsNullOrEmpty(name) ? "." : $" as {name}."));
			Complete(raid, RaidOutcome.Won, null, false);
		}

		/// <summary>Repelled or out of time: the survivors walk back to the muster point and vanish there (or after a while).</summary>
		private void EndRetreat(ActiveRaid raid, RaidOutcome outcome)
		{
			raid.Ending = true;
			if (raid.Raiders.Count > 0)
			{
				double until = Time.realtimeSinceStartupAsDouble + RaidRules.RetreatSeconds;
				for (int i = 0; i < raid.Raiders.Count; ++i)
				{
					RaidNpc raider = raid.Raiders[i];
					if (!raider.IsAlive)
					{
						continue;
					}
					// The march's own route: the brain walks it backwards to its first point (the muster).
					raider.Brain?.BeginRetreat(raid.Route);
					retreating.Add(new Retreater { Npc = raider, Copy = raid.Copy, CampSiteId = raid.CampSiteId, Until = until });
				}
				raid.Raiders.Clear();
			}
			Complete(raid, outcome, null, false);
		}

		/// <summary>Cancelled or abandoned: the raiders vanish (no loot, no credit) and the raid is logged.</summary>
		internal void EndQuietly(ActiveRaid raid, RaidOutcome outcome, string note, bool persistence)
		{
			if (raid == null)
			{
				return;
			}
			raid.Outcome = outcome;
			if (raid.ID <= 0)
			{
				// The claim is still out: FinishClaim closes the row if it lands.
				Drop(raid, note != null ? $"The raid on {raid.TownName} ended before it mustered: {note}." : null);
				return;
			}
			raid.Ending = true;
			DespawnRaiders(raid);
			Complete(raid, outcome, note, persistence);
		}

		/// <summary>Takes every raider still in the world out quietly.</summary>
		private static void DespawnRaiders(ActiveRaid raid)
		{
			for (int i = 0; i < raid.Raiders.Count; ++i)
			{
				RaidNpc raider = raid.Raiders[i];
				if (raider.IsCurrent)
				{
					// The despawn resets the brain, its raid order with it.
					RuntimeNpcSpawner.DespawnQuietly(raider.Npc);
				}
			}
			raid.Raiders.Clear();
		}

		/// <summary>
		/// Every end: rewards, the log row closed, the camp's strength spent (a raid from a camp), the clients told, and the
		/// raid forgotten.
		/// </summary>
		private void Complete(ActiveRaid raid, RaidOutcome outcome, string note, bool persistence)
		{
			raid.Ending = true;
			raid.Outcome = outcome;
			raid.Phase = RaidPhase.Ended;
			int players = RewardParticipants(raid);
			if (raid.Group != null)
			{
				raid.Group.Dissolve();
				raid.Group = null;
			}
			raids.Remove(raid);
			if (raid.Kind == RaidKind.Raid && raid.Camp != null && raid.Copy != null)
			{
				SetStrength(raid.Copy.WorldServerID, raid.Copy.Name, raid.Camp.SiteId, 0);
			}
			FinishInLog(raid, outcome, players, note, persistence);
			if (!persistence)
			{
				Notify(raid);
			}
			string text = $"The raid on {raid.TownName} by {raid.RaiderName} ended: {RaidServerRules.OutcomeName(outcome)}" +
				(string.IsNullOrEmpty(note) ? "." : $" ({note}).");
			raid.Report?.Invoke(text);
			Log.Info("RaidSystem", $"Raid {raid.ID} in {raid.Copy?.Name}: {text} {raid.RaidersMustered} mustered, {raid.RaidersKilled} killed, " +
				$"{raid.DefendersKilled} defenders lost, {players} player(s).");
		}

		/// <summary>Closes the raid's log row (worker; at shutdown through the persistence queue, which runs it whatever its load).</summary>
		private void FinishInLog(ActiveRaid raid, RaidOutcome outcome, int players, string note, bool persistence)
		{
			if (raid.ID <= 0 || !TryGetRaidService(out IRaidService service))
			{
				return;
			}
			long id = raid.ID;
			int mustered = raid.RaidersMustered;
			int killed = raid.RaidersKilled;
			int lost = raid.DefendersKilled;
			Func<System.Threading.Tasks.Task> work = async () =>
			{
				try
				{
					SettlementStore.Read<bool> read = await RaidStore.FinishAsync(service, id, outcome, mustered, killed, lost, players, note);
					if (!read.Ok)
					{
						await Log.Warning("RaidSystem", $"Closing raid {id} as {outcome} failed (a later claim closes it as abandoned): {read.Error}");
					}
				}
				catch (Exception ex)
				{
					await Log.Warning("RaidSystem", $"Closing raid {id} as {outcome} failed: {ex.Message}");
				}
			};
			if (persistence)
			{
				EnqueuePersistence(work);
			}
			else if (!TryEnqueueAsyncWork(work))
			{
				EnqueuePersistence(work);
			}
		}
	}
}
