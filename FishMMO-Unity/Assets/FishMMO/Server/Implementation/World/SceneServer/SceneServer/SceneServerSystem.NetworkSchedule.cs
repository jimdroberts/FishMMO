using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing.Timing;
using FishNet.Transporting;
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
	/// clients'), each 1 or 2, default 1 (FishNet's own every-tick behaviour). The queue depth follows the CLIENT interval and
	/// is applied before any client connects, so a client that has not yet been told (it is told on arrival, before anything
	/// else) only ever sends more often than the depth assumes, never less.
	/// <para>
	/// <c>IdleNetworkSendInterval</c> (0 = off, up to <see cref="NetworkSendSchedule.MaximumIdleInterval"/>): a player who is
	/// nowhere near a fight has its unreliable data flushed this often instead (fewer packets, one tick later), while
	/// reliable data still leaves on the normal interval so replies are never slower. See <see cref="NetworkSendSchedule.IsEngaged"/>.
	/// </para>
	/// </remarks>
	public partial class SceneServerSystem
	{
		private byte networkSendInterval = 1;
		private byte clientNetworkSendInterval = 1;
		private byte idleNetworkSendInterval;
		private ICharacterSystem<NetworkConnection, Scene> scheduleCharacterSystem;
		private TimeManager scheduleTimeManager;
		/// <summary>Players on this server and the last tick each was engaged, for the idle send interval.</summary>
		/// <remarks>
		/// Keyed by the connection OBJECT, not its value: FishNet resets a connection's ClientId to -1 when it disconnects, and
		/// NetworkConnection's hash and equality follow the ClientId, so a disconnected entry could no longer be found by its
		/// own key — not read, not removed — and every tick threw KeyNotFoundException for 'Id [-1]' from then on (live,
		/// after a client closed its session). Identity keeps the entry reachable until it is removed.
		/// </remarks>
		private readonly Dictionary<NetworkConnection, (IPlayerCharacter Character, uint EngagedTick)> scheduledPlayers =
			new Dictionary<NetworkConnection, (IPlayerCharacter, uint)>(ConnectionIdentityComparer.Instance);
		private readonly List<NetworkConnection> scheduledPlayerScratch = new List<NetworkConnection>();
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
				/* A player on the idle interval gets its reliable data on that interval too (TransportManager.
				 * HoldReliableToConnectionInterval). Without it, the reliable casts, hits and settles of a fight nearby flushed
				 * a bystander on the server's interval anyway. Replies to the player wait one tick more at most. */
				if (Server.Configuration.TryGetInt("IdleIntervalHoldsReliable", out int idleHoldsReliable) &&
					Server.NetworkWrapper?.NetworkManager != null)
				{
					Server.NetworkWrapper.NetworkManager.TransportManager.HoldReliableToConnectionInterval = idleHoldsReliable != 0;
				}
				/* Movement updates in one frame per player per tick (NetworkTransformFrames) instead of one RPC each. Clients
				 * read both, so turning it off needs only a scene server restart. */
				if (Server.Configuration.TryGetInt("TransformFrames", out int transformFrames))
				{
					FishNet.Component.Transforming.NetworkTransform.FrameObserverUpdates = transformFrames != 0;
				}
				/* Owners acknowledge the reconciles they decode and the server writes deltas against those (ReconcileDeltas). 0
				 * falls back to deltas against a full reconcile sent every second; the wire is the same, so only a restart. */
				if (Server.Configuration.TryGetInt("ReconcileAcknowledgements", out int reconcileAcknowledgements))
				{
					FishNet.Object.NetworkBehaviour.UseReconcileAcknowledgements = reconcileAcknowledgements != 0;
				}
				/* Smallest turn, in degrees, a NetworkTransform sends (NetworkTransform.RotationSensitivity); 0 sends any change.
				 * Only the sender reads it, so it needs only a restart. */
				if (Server.Configuration.TryGetString("NetworkTransformRotationSensitivity", out string rotationSensitivityText) &&
					float.TryParse(rotationSensitivityText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rotationSensitivity))
				{
					FishNet.Component.Transforming.NetworkTransform.RotationSensitivity = Math.Max(0f, rotationSensitivity);
				}
			}
			NetworkSendSchedule.Apply(Server?.NetworkWrapper?.NetworkManager, networkSendInterval, clientNetworkSendInterval, asServer: true);
			_ = Log.Info("SceneServerSystem",
				$"Network schedule: this server flushes every {networkSendInterval} tick(s), clients every {clientNetworkSendInterval}; " +
				$"replicate queue depth {NetworkSendSchedule.CurrentStateInterpolation(Server?.NetworkWrapper?.NetworkManager)}; " +
				$"players away from any fight {(idleNetworkSendInterval > 0 ? $"every {idleNetworkSendInterval}" : "off")}" +
				$"{(Server?.NetworkWrapper?.NetworkManager != null && Server.NetworkWrapper.NetworkManager.TransportManager.HoldReliableToConnectionInterval ? " (reliable data too)" : "")}; " +
				$"movement updates {(FishNet.Component.Transforming.NetworkTransform.FrameObserverUpdates ? "in frames" : "as RPCs")}; " +
				$"reconciles {(FishNet.Object.NetworkBehaviour.UseReconcileAcknowledgements ? "against acknowledged baselines" : "against a full reconcile each second")}; " +
				$"rotation sent from {FishNet.Component.Transforming.NetworkTransform.RotationSensitivity:0.##} degree(s).");
		}

		private void InitializeNetworkSchedule(ICharacterSystem<NetworkConnection, Scene> characterSystem)
		{
			scheduleCharacterSystem = characterSystem;
			if (scheduleCharacterSystem != null)
			{
				scheduleCharacterSystem.OnSpawnCharacter += CharacterSystem_OnScheduleCharacterSpawned;
				scheduleCharacterSystem.OnDespawnCharacter += CharacterSystem_OnScheduleCharacterDespawned;
			}
			scheduleTimeManager = Server?.NetworkWrapper?.NetworkManager != null ? Server.NetworkWrapper.NetworkManager.TimeManager : null;
			if (scheduleTimeManager != null && idleNetworkSendInterval > 0)
			{
				scheduleTimeManager.OnPreTick += TimeManager_OnSchedulePreTick;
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
			if (scheduleTimeManager != null)
			{
				scheduleTimeManager.OnPreTick -= TimeManager_OnSchedulePreTick;
				scheduleTimeManager = null;
			}
			scheduledPlayers.Clear();
		}

		/// <summary>A leaving player's connection goes back to the server's interval (the connection may stay, e.g. a hop).</summary>
		private void CharacterSystem_OnScheduleCharacterDespawned(NetworkConnection connection, IPlayerCharacter character)
		{
			if (connection != null && scheduledPlayers.Remove(connection))
			{
				connection.SetSendInterval(0);
			}
		}

		/// <summary>
		/// Before each tick's data is written: each player near a fight (or within the hold after one) flushes on the
		/// server's interval, every other player on the idle interval.
		/// </summary>
		private void TimeManager_OnSchedulePreTick()
		{
			if (scheduledPlayers.Count == 0 || scheduleTimeManager == null)
			{
				return;
			}
			uint tick = scheduleTimeManager.LocalTick;
			uint holdTicks = NetworkSendSchedule.EngagedHoldTicks(scheduleTimeManager.TickDelta);
			scheduledPlayerScratch.Clear();
			scheduledPlayerScratch.AddRange(scheduledPlayers.Keys);
			for (int i = 0; i < scheduledPlayerScratch.Count; ++i)
			{
				NetworkConnection connection = scheduledPlayerScratch[i];
				if (!scheduledPlayers.TryGetValue(connection, out (IPlayerCharacter Character, uint EngagedTick) entry))
				{
					continue;
				}
				(IPlayerCharacter character, uint engagedTick) = entry;
				if (connection == null || !connection.IsActive || character == null)
				{
					scheduledPlayers.Remove(connection);
					continue;
				}
				if (NetworkSendSchedule.IsEngaged(character.IsFlagged(CharacterFlags.IsInCombat),
						ObserverStreamingRegistry.IsViewerNearCombat(connection.ClientId)))
				{
					engagedTick = tick;
					scheduledPlayers[connection] = (character, engagedTick);
				}
				byte interval = NetworkSendSchedule.ResolveConnectionInterval(idleNetworkSendInterval, tick, engagedTick, holdTicks);
				if (connection.SendInterval != interval)
				{
					connection.SetSendInterval(interval);
				}
				scheduledPlayerTicks++;
				idleIntervalPlayerTicks += interval != 0 ? 1 : 0;
			}
		}

		/// <summary>An arriving character's client learns the schedule first, so it flushes at the interval this server buffers for.</summary>
		/// <summary>
		/// Puts a load-harness player (a connection with no client, whose character never goes through the character
		/// system) on the send schedule a real player gets at spawn, so the harness measures the same per-player flushes.
		/// </summary>
		public void ScheduleHarnessPlayer(NetworkConnection connection, IPlayerCharacter character) =>
			CharacterSystem_OnScheduleCharacterSpawned(connection, character, default);

		/// <summary>Takes a load-harness player off the send schedule, as a real player's despawn does.</summary>
		public void UnscheduleHarnessPlayer(NetworkConnection connection) =>
			CharacterSystem_OnScheduleCharacterDespawned(connection, null);

		private void CharacterSystem_OnScheduleCharacterSpawned(NetworkConnection connection, IPlayerCharacter character, Scene scene)
		{
			if (connection == null || !connection.IsActive)
			{
				return;
			}
			Server.NetworkWrapper.Broadcast(connection, new NetworkScheduleBroadcast
			{
				ServerSendInterval = networkSendInterval,
				ClientSendInterval = clientNetworkSendInterval,
				ServerTickRate = Server.NetworkWrapper.NetworkManager != null ? Server.NetworkWrapper.NetworkManager.TimeManager.TickRate : (ushort)0,
			}, true, Channel.Reliable);
			if (idleNetworkSendInterval > 0 && character != null && scheduleTimeManager != null)
			{
				// Starts engaged: the arrival burst (spawns, sheets) goes out at the full rate.
				scheduledPlayers[connection] = (character, scheduleTimeManager.LocalTick);
			}
		}
	}

	/// <summary>
	/// Compares connections by reference. A NetworkConnection's own equality follows its ClientId, which FishNet resets to -1
	/// on disconnect, so a dictionary keyed by value loses a connection that disconnects while it is a key.
	/// </summary>
	internal sealed class ConnectionIdentityComparer : IEqualityComparer<NetworkConnection>
	{
		public static readonly ConnectionIdentityComparer Instance = new ConnectionIdentityComparer();

		public bool Equals(NetworkConnection x, NetworkConnection y) => ReferenceEquals(x, y);

		public int GetHashCode(NetworkConnection connection) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(connection);
	}
}
