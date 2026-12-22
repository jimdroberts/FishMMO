using System;
using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Transports;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The scene server's network send schedule (<see cref="NetworkSendSchedule"/>): how often it flushes, how often its
	/// clients must, and the replicate queue depth that keeps two-tick input delivery from ever leaving the queue empty.
	/// </summary>
	/// <remarks>
	/// Configuration: <c>NetworkSendInterval</c> (this server's flush interval) and <c>ClientNetworkSendInterval</c> (its
	/// clients'), each 1 or 2, default 1 (every tick). The queue depth follows the CLIENT interval and
	/// is applied before any client connects, so a client that has not yet been told (it is told on arrival, before anything
	/// else) only ever sends more often than the depth assumes, never less.
	/// <para>
	/// <c>ClientRedundancy</c> (0..<see cref="NetworkSendSchedule.MaximumClientRedundancy"/>, default
	/// <see cref="NetworkSendSchedule.DefaultClientRedundancy"/>): the resends each client adds to what it sends, told on arrival.
	/// </para>
	/// <para>
	/// <c>IdleNetworkSendInterval</c> (0 = off, up to <see cref="NetworkSendSchedule.MaximumIdleInterval"/>): a player who is
	/// nowhere near a fight has its unreliable data flushed this often instead (fewer packets, one tick later), while
	/// reliable data still leaves on the normal interval so replies are never slower. See <see cref="NetworkSendSchedule.IsEngaged"/>.
	/// </para>
	/// <para>
	/// The idle interval is decided and counted per player but not applied: every player is flushed on every tick.
	/// The <c>TransformFrames</c>, <c>ReconcileAcknowledgements</c>,
	/// <c>IdleIntervalHoldsReliable</c> and <c>NetworkTransformRotationSensitivity</c> keys are no longer read.
	/// </para>
	/// </remarks>
	public partial class SceneServerSystem : INetworkLoopStepCallback
	{
		private byte networkSendInterval = 1;
		private byte clientNetworkSendInterval = 1;
		private byte idleNetworkSendInterval;
		private byte clientRedundancy = NetworkSendSchedule.DefaultClientRedundancy;
		private ICharacterSystem<Connection, Scene> scheduleCharacterSystem;
		private NetworkLoopManager scheduleNetworkLoopManager;
		/// <summary>Players on this server and the last tick each was engaged, for the idle send interval.</summary>
		/// <remarks>
		/// Keyed by the connection OBJECT, not its value, so nothing rests on a connection's value equality once it disconnects.
		/// Keyed by value, a disconnected entry once could no longer be found by its own key — not read, not removed — and
		/// every tick threw KeyNotFoundException from then on (live, after a client closed its session). Identity keeps the
		/// entry reachable until it is removed.
		/// </remarks>
		private readonly Dictionary<Connection, (IPlayerCharacter Character, uint EngagedTick)> scheduledPlayers =
			new Dictionary<Connection, (IPlayerCharacter, uint)>(ConnectionIdentityComparer.Instance);
		private readonly List<Connection> scheduledPlayerScratch = new List<Connection>();
		/// <summary>Player-ticks scheduled, and those spent on the idle interval (for the simulate report).</summary>
		private long scheduledPlayerTicks, idleIntervalPlayerTicks;

		/// <summary>Ticks between a scheduled player's sends, as this server runs them (the simulation tools report it).</summary>
		public long ScheduledPlayerTicks => scheduledPlayerTicks;

		/// <summary>Ticks between an idle player's sends (the simulation tools report it).</summary>
		public long IdleIntervalPlayerTicks => idleIntervalPlayerTicks;

		private void ApplyNetworkScheduleConfiguration()
		{
			if (Server?.Configuration != null)
			{
				if (Server.Configuration.TryGetInt("NetworkSendInterval", out int serverInterval))
				{
					networkSendInterval = NetworkSendSchedule.Clamp(serverInterval);
				}
				if (Server.Configuration.TryGetInt("ClientNetworkSendInterval", out int clientInterval))
				{
					clientNetworkSendInterval = NetworkSendSchedule.Clamp(clientInterval);
				}
				if (Server.Configuration.TryGetInt("IdleNetworkSendInterval", out int idleInterval))
				{
					idleNetworkSendInterval = NetworkSendSchedule.ClampIdle(idleInterval, networkSendInterval);
				}
				if (Server.Configuration.TryGetInt("ClientRedundancy", out int redundancy))
				{
					clientRedundancy = NetworkSendSchedule.ClampRedundancy(redundancy);
				}
			}
			NetworkSendSchedule.Apply(Server?.NetworkWrapper?.NetworkManager, networkSendInterval, clientNetworkSendInterval, asServer: true);
			_ = Log.Info("SceneServerSystem",
				$"Network schedule: this server flushes every {networkSendInterval} tick(s), clients every {clientNetworkSendInterval}; " +
				$"replicate queue depth {NetworkSendSchedule.CurrentStateInterpolation(Server?.NetworkWrapper?.NetworkManager)}; " +
				$"players away from any fight {(idleNetworkSendInterval > 0 ? $"every {idleNetworkSendInterval} (counted only, not applied)" : "off")}; " +
				$"clients add {clientRedundancy} redundant resend(s).");
		}

		private void InitializeNetworkSchedule(ICharacterSystem<Connection, Scene> characterSystem)
		{
			scheduleCharacterSystem = characterSystem;
			if (scheduleCharacterSystem != null)
			{
				scheduleCharacterSystem.OnSpawnCharacter += CharacterSystem_OnScheduleCharacterSpawned;
				scheduleCharacterSystem.OnDespawnCharacter += CharacterSystem_OnScheduleCharacterDespawned;
			}
			scheduleNetworkLoopManager = Server?.NetworkWrapper?.NetworkManager != null ? Server.NetworkWrapper.NetworkManager.NetworkLoopManager : null;
			if (scheduleNetworkLoopManager != null && idleNetworkSendInterval > 0)
			{
				scheduleNetworkLoopManager.RegisterNetworkLoopStepCallbacks(this);
			}
		}

		private void DeinitializeNetworkSchedule()
		{
			if (scheduleCharacterSystem != null)
			{
				scheduleCharacterSystem.OnSpawnCharacter -= CharacterSystem_OnScheduleCharacterSpawned;
				scheduleCharacterSystem.OnDespawnCharacter -= CharacterSystem_OnScheduleCharacterDespawned;
				scheduleCharacterSystem = null;
			}
			if (scheduleNetworkLoopManager != null)
			{
				scheduleNetworkLoopManager.UnregisterNetworkLoopStepCallbacks(this);
				scheduleNetworkLoopManager = null;
			}
			scheduledPlayers.Clear();
		}

		/// <inheritdoc/>
		NetworkLoopSteps INetworkLoopStepCallback.GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

		/// <inheritdoc/>
		void INetworkLoopStepCallback.OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => TimeManager_OnSchedulePreTick();

		/// <summary>A leaving player leaves the schedule (the connection may stay, e.g. a hop).</summary>
		private void CharacterSystem_OnScheduleCharacterDespawned(Connection connection, IPlayerCharacter character)
		{
			if (connection != null)
			{
				scheduledPlayers.Remove(connection);
			}
		}

		/// <summary>
		/// At the start of each tick: each player near a fight (or within the hold after one) belongs on the server's interval,
		/// every other player on the idle interval. Decided and counted only (see the type's remarks).
		/// </summary>
		private void TimeManager_OnSchedulePreTick()
		{
			if (scheduledPlayers.Count == 0 || scheduleNetworkLoopManager == null)
			{
				return;
			}
			uint tick = scheduleNetworkLoopManager.Tick;
			uint holdTicks = NetworkSendSchedule.EngagedHoldTicks(scheduleNetworkLoopManager.TickDelta());
			scheduledPlayerScratch.Clear();
			scheduledPlayerScratch.AddRange(scheduledPlayers.Keys);
			for (int i = 0; i < scheduledPlayerScratch.Count; ++i)
			{
				Connection connection = scheduledPlayerScratch[i];
				if (!scheduledPlayers.TryGetValue(connection, out (IPlayerCharacter Character, uint EngagedTick) entry))
				{
					continue;
				}
				(IPlayerCharacter character, uint engagedTick) = entry;
				if (connection == null || !connection.IsUsable || character == null)
				{
					scheduledPlayers.Remove(connection);
					continue;
				}
				if (NetworkSendSchedule.IsEngaged(character.IsFlagged(CharacterFlags.IsInCombat),
						ObserverStreamingRegistry.IsViewerNearCombat(connection.Id)))
				{
					engagedTick = tick;
					scheduledPlayers[connection] = (character, engagedTick);
				}
				byte interval = NetworkSendSchedule.ResolveConnectionInterval(idleNetworkSendInterval, tick, engagedTick, holdTicks);
				scheduledPlayerTicks++;
				idleIntervalPlayerTicks += interval != 0 ? 1 : 0;
			}
		}

		/// <summary>An arriving character's client learns the schedule first, so it flushes at the interval this server buffers for.</summary>
		private void CharacterSystem_OnScheduleCharacterSpawned(Connection connection, IPlayerCharacter character, Scene scene)
		{
			if (connection == null || !connection.IsUsable)
			{
				return;
			}
			Server.NetworkWrapper.Broadcast(connection, new NetworkScheduleBroadcast
			{
				ServerSendInterval = networkSendInterval,
				ClientSendInterval = clientNetworkSendInterval,
				ServerTickRate = Server.NetworkWrapper.NetworkManager != null ? (ushort)Server.NetworkWrapper.NetworkManager.NetworkLoopManager.TickRate : (ushort)0,
				ClientRedundancy = clientRedundancy,
			}, Channel.Reliable);
			if (idleNetworkSendInterval > 0 && character != null && scheduleNetworkLoopManager != null)
			{
				// Starts engaged: the arrival burst (spawns, sheets) goes out at the full rate.
				scheduledPlayers[connection] = (character, scheduleNetworkLoopManager.Tick);
			}
		}
	}

	/// <summary>
	/// Compares connections by reference, so a dictionary keyed by connection keeps finding a connection that disconnects
	/// while it is a key.
	/// </summary>
	internal sealed class ConnectionIdentityComparer : IEqualityComparer<Connection>
	{
		public static readonly ConnectionIdentityComparer Instance = new ConnectionIdentityComparer();

		public bool Equals(Connection x, Connection y) => ReferenceEquals(x, y);

		public int GetHashCode(Connection connection) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(connection);
	}
}
