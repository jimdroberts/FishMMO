using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Transports;
using Nucleus.Transports;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// This server's outbound game traffic broken down by type, logged once per interval: which component's replicated state,
	/// which message, which remote call, with bytes and sends per second. A measuring tool for the bandwidth budget, off unless
	/// <c>TrafficBreakdownSeconds</c> is set in the server's configuration.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it counts.</b> The transport manager's record of what this peer sent (<see cref="TrafficStatistics"/>), kept per
	/// tick while recording: every component type's replicated members, client state, message type and remote call type, counted
	/// once per recipient, so a value sent to ten observers counts ten times. A tick's total also holds what no type names: packet
	/// headers, acknowledgements and resends, reported as the engine's overhead. The transport's own cost below that (QUIC, UDP,
	/// IP) is not counted.
	/// </para>
	/// <para>
	/// <b>Types for all connections together, totals per connection.</b> The type rows are summed over every recipient. The
	/// per-connection rows come from <see cref="GamePacketTransform"/>, which sees every packet with the connection it is for:
	/// each connection's packets and bytes each way, as the engine built them and after compression as the transport carries
	/// them, the reliable share of its packets, and the round trip and loss on its link. A connection that leaves during the
	/// window is counted in the totals of the departed. Without the transform (an engine edition without packet transforms)
	/// the report has no per-connection rows.
	/// </para>
	/// <para>
	/// <b>Cost when on.</b> The recording, and once a second the ticks that ended since are added up here, on the network loop
	/// thread; per packet, one dictionary lookup on its connection. <see cref="TrafficStatistics.HistorySeconds"/> of ticks are
	/// kept, so a harvest a second never misses one. Off, nothing is registered.
	/// </para>
	/// </remarks>
	public sealed class ServerTrafficBreakdown : INetworkLoopStepCallback, IPacketObserver
	{
		private const string LogCategory = "TrafficBreakdown";
		private const string ConfigKey = "TrafficBreakdownSeconds";
		private const int TopRows = 14;
		/// <summary>
		/// Connections a report or summary lists one by one, busiest first; the rest are only in its totals. A report listing a
		/// thousand connections would take long enough to write to stall the server.
		/// </summary>
		internal const int MaximumListedConnections = 16;

		/// <summary>One row of the report: what was counted, and its type.</summary>
		private readonly struct Category : IEquatable<Category>
		{
			public readonly TrafficKind Kind;
			public readonly Type Type;

			public Category(TrafficKind kind, Type type)
			{
				Kind = kind;
				Type = type;
			}

			public bool Equals(Category other) => Kind == other.Kind && Type == other.Type;
			public override bool Equals(object obj) => obj is Category other && Equals(other);
			public override int GetHashCode() => ((int)Kind * 397) ^ (Type != null ? Type.GetHashCode() : 0);
		}

		private sealed class Tally
		{
			public long Bits;
			public long Count;
		}

		/// <summary>One connection's packets over the window, as <see cref="GamePacketTransform"/> passed them.</summary>
		private sealed class ConnectionTally
		{
			/// <summary>Who it is, as the report names it; set when the tally is made and when the connection leaves.</summary>
			public string Name;
			public long SentPackets;
			public long SentReliablePackets;
			public long SentGameBytes;
			public long SentTransportBytes;
			public long ReceivedPackets;
			public long ReceivedGameBytes;
			public long ReceivedTransportBytes;

			public void Add(ConnectionTally other)
			{
				SentPackets += other.SentPackets;
				SentReliablePackets += other.SentReliablePackets;
				SentGameBytes += other.SentGameBytes;
				SentTransportBytes += other.SentTransportBytes;
				ReceivedPackets += other.ReceivedPackets;
				ReceivedGameBytes += other.ReceivedGameBytes;
				ReceivedTransportBytes += other.ReceivedTransportBytes;
			}
		}

		private readonly CoreManager networkManager;
		/// <summary>The CoreManagers counted: one, or every lane of a split server (<see cref="NetworkLanes"/>).</summary>
		private readonly IReadOnlyList<CoreManager> coreManagers;
		/// <summary>Held while a packet is counted.</summary>
		private readonly object packetGate = new object();
		private readonly float intervalSeconds;
		/// <summary>True when this breakdown started the recording, so it is the one to stop it.</summary>
		private readonly bool startedRecording;
		private readonly Dictionary<Category, Tally> byCategory = new Dictionary<Category, Tally>(FishMMO.Core.KeyComparers.For<Category>());
		private readonly List<TrafficTick> ticks = new List<TrafficTick>();
		private readonly List<TrafficEntry> entries = new List<TrafficEntry>();
		private readonly StringBuilder text = new StringBuilder(2048);
		/// <summary>The packet transforms whose packets are counted per connection; empty until there is one.</summary>
		private readonly List<(CoreManager CoreManager, GamePacketTransform Transform)> watched = new List<(CoreManager, GamePacketTransform)>();
		/// <summary>Each connected client's packets over the window. A server's connections are its own, one object per client.</summary>
		private readonly Dictionary<Connection, ConnectionTally> byConnection = new Dictionary<Connection, ConnectionTally>(FishMMO.Core.KeyComparers.For<Connection>());
		/// <summary>The packets of the connections that left during the window, together.</summary>
		private readonly ConnectionTally departed = new ConnectionTally();
		private int departedConnections;
		/// <summary>The connection the last packet was for, and its tally: a tick sends each connection its packets in a run.</summary>
		private Connection lastConnection;
		private ConnectionTally lastTally;
		/// <summary>The newest tick already added up: no tick up to it is counted again.</summary>
		private uint harvestedThroughTick;
		/// <summary>The tick the next harvest is due on.</summary>
		private uint nextHarvestTick;
		/// <summary>Bytes the transports were handed over the counted ticks, every header and resend included.</summary>
		private long totalBytes;
		/// <summary>The bits of <see cref="totalBytes"/> that a type names.</summary>
		private long namedBits;
		/// <summary>Connected clients summed over the harvests, and the harvests, for the average.</summary>
		private long connectionSamples, harvests;
		private double windowStart;
		private bool stopped;

		private ServerTrafficBreakdown(CoreManager networkManager, float intervalSeconds, bool startedRecording)
		{
			this.networkManager = networkManager;
			coreManagers = NetworkLanes.Managers(networkManager);
			this.intervalSeconds = intervalSeconds;
			this.startedRecording = startedRecording;
			// The tick in progress began before the window: only the ticks after it are counted.
			harvestedThroughTick = networkManager.NetworkLoopManager.Tick;
			nextHarvestTick = harvestedThroughTick + networkManager.NetworkLoopManager.TickRate;
			windowStart = MonotonicClock.NowSeconds;
			TryWatchPackets();
		}

		/// <summary>
		/// Starts counting packets per connection once the server's packet transform is installed: a breakdown started from
		/// the configuration can begin before the server listens, so this is tried again at every harvest until it holds.
		/// </summary>
		private void TryWatchPackets()
		{
			if (watched.Count > 0 || stopped)
			{
				return;
			}
			foreach (CoreManager coreManager in coreManagers)
			{
				if (GamePacketTransform.TryGet(coreManager.TransportManager, out GamePacketTransform transform) && transform.AddObserver(this))
				{
					watched.Add((coreManager, transform));
					coreManager.ServerManager.ClientDisconnecting += OnClientDisconnecting;
				}
			}
		}

		/// <summary>
		/// Starts the breakdown when the configuration asks for it (<c>TrafficBreakdownSeconds</c> above 0), else returns null.
		/// </summary>
		public static ServerTrafficBreakdown TryStart(IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server)
		{
			if (server?.Configuration == null || !server.Configuration.TryGetInt(ConfigKey, out int seconds) || seconds <= 0)
			{
				return null;
			}
			CoreManager networkManager = server.NetworkWrapper?.NetworkManager;
			if (networkManager == null)
			{
				_ = Log.Warning(LogCategory, "Traffic breakdown asked for, but the server has no network manager.");
				return null;
			}
			ServerTrafficBreakdown breakdown = Begin(networkManager, Math.Max(10, seconds));
			if (breakdown != null)
			{
				_ = Log.Info(LogCategory, $"Logging this server's outbound traffic by type every {breakdown.intervalSeconds:0} s ({ConfigKey}).");
			}
			return breakdown;
		}

		/// <summary>
		/// Starts a one-off measurement window, whatever the configuration says (the timed <c>/admin simulate</c> uses it).
		/// Counts until <see cref="FinishWindow"/>. Null without a network manager, or when the recording does not start.
		/// </summary>
		public static ServerTrafficBreakdown BeginWindow(CoreManager networkManager)
		{
			return networkManager != null ? Begin(networkManager, 0f) : null;
		}

		/// <summary>
		/// Starts the recording, unless it is already on, and a breakdown over it; null, having logged why, when the recording
		/// does not start.
		/// </summary>
		/// <param name="networkManager">The server's network manager.</param>
		/// <param name="intervalSeconds">Seconds between logged reports, or 0 for none (a window).</param>
		private static ServerTrafficBreakdown Begin(CoreManager networkManager, float intervalSeconds)
		{
			bool startedRecording = !networkManager.TransportManager.TrafficStatistics.IsRecording;
			if (startedRecording)
			{
				foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
				{
					coreManager.TransportManager.TrafficStatistics.StartRecording();
				}
				if (!networkManager.TransportManager.TrafficStatistics.IsRecording)
				{
					_ = Log.Warning(LogCategory, "Traffic breakdown asked for, but the traffic recording did not start; it is off.");
					return null;
				}
			}
			ServerTrafficBreakdown breakdown = new ServerTrafficBreakdown(networkManager, intervalSeconds, startedRecording);
			NetworkLanes.Register(networkManager.NetworkLoopManager, breakdown);
			return breakdown;
		}

		/// <summary>
		/// Ends a window from <see cref="BeginWindow"/>: the full report and a short summary, one line for all the connections
		/// plus the top kinds across them, each line short enough for chat.
		/// </summary>
		public string FinishWindow(int topKinds, List<string> summary)
		{
			Harvest();
			double seconds = Math.Max(1.0, MonotonicClock.NowSeconds - windowStart);
			string full = BuildReport(seconds);
			if (summary != null)
			{
				double players = AverageConnections();
				summary.Add($"  All {players:0.#} connection(s): {totalBytes / seconds:0} B/s game data, {totalBytes / seconds / players:0} B/s per player, {OverheadPercent():0}% of it engine overhead.");
				List<KeyValuePair<Connection, ConnectionTally>> connections = SortedConnections();
				for (int i = 0; i < connections.Count && i < MaximumListedConnections; ++i)
				{
					ConnectionTally t = connections[i].Value;
					summary.Add($"  {Truncate(t.Name, 40)}: {t.SentGameBytes / seconds:0} B/s game data, {t.SentPackets / seconds:0.0} packets/s{AfterCompression(t.SentGameBytes, t.SentTransportBytes, seconds)}");
				}
				List<KeyValuePair<Category, Tally>> rows = SortedRows();
				for (int i = 0; i < rows.Count && i < topKinds; ++i)
				{
					Tally t = rows[i].Value;
					summary.Add($"  {t.Bits / 8.0 / seconds / players,6:0} B/s/player  avg {t.Bits / 8.0 / Math.Max(1, t.Count),4:0} B  {Truncate(Name(rows[i].Key), 70)}");
				}
			}
			Stop();
			return full;
		}

		private static string Truncate(string text, int length) => text.Length <= length ? text : text.Substring(0, length - 1) + "…";

		/// <summary>Stops counting, and the recording when this breakdown started it.</summary>
		public void Stop()
		{
			if (stopped)
			{
				return;
			}
			stopped = true;
			NetworkLanes.Unregister(networkManager.NetworkLoopManager, this);
			foreach ((CoreManager coreManager, GamePacketTransform transform) in watched)
			{
				transform.RemoveObserver(this);
				if (!coreManager.IsDeinitialized)
				{
					coreManager.ServerManager.ClientDisconnecting -= OnClientDisconnecting;
				}
			}
			watched.Clear();
			if (startedRecording)
			{
				foreach (CoreManager coreManager in coreManagers)
				{
					coreManager.TransportManager.TrafficStatistics.StopRecording();
					coreManager.TransportManager.TrafficStatistics.Clear();
				}
			}
			ClearCounts();
		}

		/// <inheritdoc/>
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.TickAdvance;

		/// <summary>
		/// Once a second, adds up the ticks that ended since the last harvest; with an interval set, logs the
		/// report each time one has passed.
		/// </summary>
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			if (stopped || stepDelta.Tick < nextHarvestTick)
			{
				return;
			}
			nextHarvestTick = stepDelta.Tick + networkManager.NetworkLoopManager.TickRate;
			TryWatchPackets();
			Harvest();
			if (intervalSeconds <= 0f)
			{
				return;
			}
			double now = MonotonicClock.NowSeconds;
			if (now - windowStart < intervalSeconds)
			{
				return;
			}
			if (totalBytes > 0)
			{
				_ = Log.Info(LogCategory, BuildReport(Math.Max(1.0, now - windowStart)));
			}
			ClearCounts();
			windowStart = now;
		}

		/// <summary>Adds up every tick that ended since the last harvest, and samples the connections.</summary>
		/// <remarks>Only ended ticks are read, so a tick is never counted while traffic can still join it.</remarks>
		private void Harvest()
		{
			// Every lane is on the same tick, so one mark serves them all.
			uint newest = harvestedThroughTick;
			foreach (CoreManager coreManager in coreManagers)
			{
				newest = Math.Max(newest, Harvest(coreManager.TransportManager.TrafficStatistics));
			}
			harvestedThroughTick = newest;
			connectionSamples += NetworkLanes.ConnectionCount(networkManager);
			harvests++;
		}

		/// <summary>Adds up one CoreManager's ticks after <see cref="harvestedThroughTick"/> and returns the newest of them.</summary>
		private uint Harvest(TrafficStatistics trafficStatistics)
		{
			trafficStatistics.GetTicks(TrafficDirection.Sent, ticks);
			uint newest = harvestedThroughTick;
			for (int i = 0; i < ticks.Count; ++i)
			{
				TrafficTick tick = ticks[i];
				if (tick.Tick <= harvestedThroughTick)
				{
					continue;
				}
				totalBytes += tick.TotalBytes;
				namedBits += tick.NamedBits;
				newest = Math.Max(newest, tick.Tick);
				if (!trafficStatistics.TryGetEntries(TrafficDirection.Sent, tick.Tick, entries))
				{
					continue;
				}
				for (int e = 0; e < entries.Count; ++e)
				{
					TrafficEntry entry = entries[e];
					// The kinds whose bits add up to the tick's named bits; members and objects are parts of a component's.
					if (entry.Kind != TrafficKind.Component && entry.Kind != TrafficKind.ClientState && entry.Kind != TrafficKind.Message && entry.Kind != TrafficKind.Rpc)
					{
						continue;
					}
					Category category = new Category(entry.Kind, entry.Type);
					if (!byCategory.TryGetValue(category, out Tally tally))
					{
						byCategory[category] = tally = new Tally();
					}
					tally.Bits += entry.Bits;
					tally.Count += entry.Count;
				}
			}
			return newest;
		}

		/// <summary>Counts one packet against its connection.</summary>
		void IPacketObserver.OnPacket(Connection connection, Channel channel, bool outbound, ReadOnlySpan<byte> gameBytes, int transportByteCount)
		{
			if (stopped || connection == null)
			{
				return;
			}
			// The lanes of a split server send at once.
			lock (packetGate)
			{
				Count(connection, channel, outbound, gameBytes.Length, transportByteCount);
			}
		}

		private void Count(Connection connection, Channel channel, bool outbound, int gameByteCount, int transportByteCount)
		{
			ConnectionTally tally;
			if (connection == lastConnection)
			{
				tally = lastTally;
			}
			else
			{
				if (!byConnection.TryGetValue(connection, out tally))
				{
					byConnection[connection] = tally = new ConnectionTally { Name = $"connection {connection.Key()}" };
				}
				lastConnection = connection;
				lastTally = tally;
			}
			if (outbound)
			{
				tally.SentPackets++;
				if (channel == Channel.Reliable)
				{
					tally.SentReliablePackets++;
				}
				tally.SentGameBytes += gameByteCount;
				tally.SentTransportBytes += transportByteCount;
			}
			else
			{
				tally.ReceivedPackets++;
				tally.ReceivedGameBytes += gameByteCount;
				tally.ReceivedTransportBytes += transportByteCount;
			}
		}

		/// <summary>
		/// Moves a leaving connection's counts to the departed: the engine hands its connection object to the next client to
		/// arrive, which must start from nothing.
		/// </summary>
		private void OnClientDisconnecting(Connection connection)
		{
			if (connection == lastConnection)
			{
				lastConnection = null;
				lastTally = null;
			}
			if (connection != null && byConnection.TryGetValue(connection, out ConnectionTally tally))
			{
				byConnection.Remove(connection);
				departed.Add(tally);
				departedConnections++;
			}
		}

		/// <summary>Begins the counts again from nothing.</summary>
		private void ClearCounts()
		{
			byConnection.Clear();
			lastConnection = null;
			lastTally = null;
			departed.SentPackets = departed.SentReliablePackets = departed.SentGameBytes = departed.SentTransportBytes = 0;
			departed.ReceivedPackets = departed.ReceivedGameBytes = departed.ReceivedTransportBytes = 0;
			departedConnections = 0;
			byCategory.Clear();
			totalBytes = 0;
			namedBits = 0;
			connectionSamples = 0;
			harvests = 0;
		}

		/// <summary>Connected clients on average over the harvests, at least one.</summary>
		private double AverageConnections()
		{
			return harvests > 0 ? Math.Max(1.0, (double)connectionSamples / harvests) : Math.Max(1, NetworkLanes.ConnectionCount(networkManager));
		}

		/// <summary>The share of the bytes sent that no type names: packet headers, acknowledgements and resends.</summary>
		private double OverheadPercent()
		{
			long bits = totalBytes * 8;
			return bits > 0 ? Math.Max(0.0, 100.0 * (bits - namedBits) / bits) : 0.0;
		}

		/// <summary>Every row counted, most bits first.</summary>
		private List<KeyValuePair<Category, Tally>> SortedRows()
		{
			List<KeyValuePair<Category, Tally>> rows = new List<KeyValuePair<Category, Tally>>(byCategory);
			rows.Sort((a, b) => b.Value.Bits.CompareTo(a.Value.Bits));
			return rows;
		}

		/// <summary>The full report for the counts so far: the totals over every connection, then the top types.</summary>
		private string BuildReport(double seconds)
		{
			double players = AverageConnections();
			text.Clear();
			text.Append($"Outbound game data by type over {seconds:0} s, every connection together (the network manager's count, before the transport's QUIC, UDP and IP headers):");
			text.Append($"\n  {totalBytes / seconds:0} B/s to {players:0.#} connection(s) on average, {totalBytes / seconds / players:0} B/s per player; {OverheadPercent():0}% of it is engine overhead (packet headers, acknowledgements, resends).");
			List<KeyValuePair<Category, Tally>> rows = SortedRows();
			long bits = totalBytes * 8;
			long rest = 0;
			for (int i = 0; i < rows.Count; ++i)
			{
				Tally t = rows[i].Value;
				if (i >= TopRows)
				{
					rest += t.Bits;
					continue;
				}
				double share = bits > 0 ? 100.0 * t.Bits / bits : 0.0;
				text.Append($"\n    {t.Bits / 8.0 / seconds,7:0} B/s {share,3:0}%  {t.Count / seconds,6:0.0}/s  avg {t.Bits / 8.0 / Math.Max(1, t.Count),4:0} B  {Name(rows[i].Key)}");
			}
			if (rest > 0)
			{
				text.Append($"\n    {rest / 8.0 / seconds,7:0} B/s       (other kinds)");
			}
			AppendConnections(seconds);
			return text.ToString();
		}

		/// <summary>
		/// The per-connection part of the report: each listed connection's packets each way, busiest first, then the rest and
		/// the departed together.
		/// </summary>
		private void AppendConnections(double seconds)
		{
			if (watched.Count == 0)
			{
				text.Append("\n  No per-connection rows: the server runs no packet transform.");
				return;
			}
			List<KeyValuePair<Connection, ConnectionTally>> connections = SortedConnections();
			text.Append($"\n  Per connection ({connections.Count} counted; packets as the engine built them, then as the transport carries them{(watched[0].Transform.Compressing ? " after compression" : string.Empty)}):");
			ConnectionTally rest = null;
			for (int i = 0; i < connections.Count; ++i)
			{
				ConnectionTally t = connections[i].Value;
				if (i >= MaximumListedConnections)
				{
					rest ??= new ConnectionTally();
					rest.Add(t);
					continue;
				}
				AppendConnection(t.Name + LinkText(connections[i].Key), t, seconds);
			}
			if (rest != null)
			{
				AppendConnection($"{connections.Count - MaximumListedConnections} more connection(s), together", rest, seconds);
			}
			if (departedConnections > 0)
			{
				AppendConnection($"{departedConnections} connection(s) that left during the window, together", departed, seconds);
			}
		}

		private void AppendConnection(string who, ConnectionTally t, double seconds)
		{
			double reliable = t.SentPackets > 0 ? 100.0 * t.SentReliablePackets / t.SentPackets : 0.0;
			text.Append($"\n    {who}: sends {t.SentGameBytes / seconds:0} B/s in {t.SentPackets / seconds:0.0} packets/s ({reliable:0}% reliable, avg {t.SentGameBytes / (double)Math.Max(1, t.SentPackets):0} B)");
			text.Append(AfterCompression(t.SentGameBytes, t.SentTransportBytes, seconds));
			text.Append($"; receives {t.ReceivedGameBytes / seconds:0} B/s in {t.ReceivedPackets / seconds:0.0} packets/s");
			text.Append(AfterCompression(t.ReceivedGameBytes, t.ReceivedTransportBytes, seconds));
		}

		/// <summary>", {n} B/s after compression" when compression changed the count, else nothing.</summary>
		private static string AfterCompression(long gameBytes, long transportBytes, double seconds)
		{
			return transportBytes != gameBytes ? $", {transportBytes / seconds:0} B/s after compression" : string.Empty;
		}

		/// <summary>" (round trip 42 ms, jitter 3 ms, loss 0%)" for a connection whose round trip is measured, else nothing.</summary>
		/// <remarks>A server holds the round trip each client reports for its own link, so these are the client's figures.</remarks>
		private static string LinkText(Connection connection)
		{
			if (connection == null || connection.IsRoundTripTimeUnset)
			{
				return string.Empty;
			}
			return $" (round trip {connection.RoundTripTimeMilliseconds} ms, jitter {connection.RoundTripTimeDeviationMilliseconds} ms, loss {connection.PacketLossPercentage:0.#}%)";
		}

		/// <summary>Every connection counted, named, most bytes sent first.</summary>
		private List<KeyValuePair<Connection, ConnectionTally>> SortedConnections()
		{
			List<KeyValuePair<Connection, ConnectionTally>> rows = new List<KeyValuePair<Connection, ConnectionTally>>(byConnection);
			for (int i = 0; i < rows.Count; ++i)
			{
				rows[i].Value.Name = Who(rows[i].Key);
			}
			rows.Sort((a, b) => b.Value.SentGameBytes.CompareTo(a.Value.SentGameBytes));
			return rows;
		}

		/// <summary>The connection's character name and id, or its id alone before it has a character.</summary>
		private static string Who(Connection connection)
		{
			IPlayerCharacter character = connection.FirstObject()?.GetComponent<IPlayerCharacter>();
			return character != null && !string.IsNullOrEmpty(character.CharacterName)
				? $"{character.CharacterName} (connection {connection.Key()})"
				: $"connection {connection.Key()}";
		}

		/// <summary>A row's name: what was counted (component, client state, message or call) and the type.</summary>
		private static string Name(Category category)
		{
			return $"{category.Kind} {(category.Type != null ? category.Type.Name : "(unknown type)")}";
		}
	}
}
