using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Server.Core;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Transports;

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
	/// <b>All connections together.</b> The report is by type, not by recipient, so it has no rows per connection or player (the
	/// FishNet version had); a per-player figure is the total over the average number of connected clients. It has no split by
	/// channel either, so the reliable share is gone too.
	/// </para>
	/// <para>
	/// <b>Cost when on.</b> The recording, and once a second the ticks that ended since are added up here, on the network loop
	/// thread. <see cref="TrafficStatistics.HistorySeconds"/> of ticks are kept, so a harvest a second never misses one. Off,
	/// nothing is registered.
	/// </para>
	/// </remarks>
	public sealed class ServerTrafficBreakdown : INetworkLoopStepCallback
	{
		private const string LogCategory = "TrafficBreakdown";
		private const string ConfigKey = "TrafficBreakdownSeconds";
		private const int TopRows = 14;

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

		private readonly CoreManager networkManager;
		private readonly TrafficStatistics trafficStatistics;
		private readonly float intervalSeconds;
		/// <summary>True when this breakdown started the recording, so it is the one to stop it.</summary>
		private readonly bool startedRecording;
		private readonly Dictionary<Category, Tally> byCategory = new Dictionary<Category, Tally>(FishMMO.Core.KeyComparers.For<Category>());
		private readonly List<TrafficTick> ticks = new List<TrafficTick>();
		private readonly List<TrafficEntry> entries = new List<TrafficEntry>();
		private readonly StringBuilder text = new StringBuilder(2048);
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
			trafficStatistics = networkManager.TransportManager.TrafficStatistics;
			this.intervalSeconds = intervalSeconds;
			this.startedRecording = startedRecording;
			// The tick in progress began before the window: only the ticks after it are counted.
			harvestedThroughTick = networkManager.NetworkLoopManager.Tick;
			nextHarvestTick = harvestedThroughTick + networkManager.NetworkLoopManager.TickRate;
			windowStart = MonotonicClock.NowSeconds;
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
			TrafficStatistics statistics = networkManager.TransportManager.TrafficStatistics;
			bool startedRecording = !statistics.IsRecording;
			if (startedRecording)
			{
				statistics.StartRecording();
				if (!statistics.IsRecording)
				{
					_ = Log.Warning(LogCategory, "Traffic breakdown asked for, but the traffic recording did not start; it is off.");
					return null;
				}
			}
			ServerTrafficBreakdown breakdown = new ServerTrafficBreakdown(networkManager, intervalSeconds, startedRecording);
			networkManager.NetworkLoopManager.RegisterNetworkLoopStepCallbacks(breakdown);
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
			networkManager.NetworkLoopManager.UnregisterNetworkLoopStepCallbacks(this);
			if (startedRecording)
			{
				trafficStatistics.StopRecording();
				trafficStatistics.Clear();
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
			harvestedThroughTick = newest;
			connectionSamples += networkManager.TransportManager.ActiveConnections.Count;
			harvests++;
		}

		/// <summary>Begins the counts again from nothing.</summary>
		private void ClearCounts()
		{
			byCategory.Clear();
			totalBytes = 0;
			namedBits = 0;
			connectionSamples = 0;
			harvests = 0;
		}

		/// <summary>Connected clients on average over the harvests, at least one.</summary>
		private double AverageConnections()
		{
			return harvests > 0 ? Math.Max(1.0, (double)connectionSamples / harvests) : Math.Max(1, networkManager.TransportManager.ActiveConnections.Count);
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
			return text.ToString();
		}

		/// <summary>A row's name: what was counted (component, client state, message or call) and the type.</summary>
		private static string Name(Category category)
		{
			return $"{category.Kind} {(category.Type != null ? category.Type.Name : "(unknown type)")}";
		}
	}
}
