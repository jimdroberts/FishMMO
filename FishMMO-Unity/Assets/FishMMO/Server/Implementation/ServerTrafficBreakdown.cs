using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using GameKit.Dependencies.Utilities;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Each connection's outbound game traffic broken down by message type, logged once per interval: which broadcast, which
	/// behaviour's RPCs or sync types, the prediction state updates (reconcile), spawns, and so on, with bytes and messages per
	/// second. A measuring tool for the bandwidth budget, off unless <c>TrafficBreakdownSeconds</c> is set in the server's
	/// configuration.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it counts.</b> Every message FishNet queues for a client (<see cref="TransportManager.OnServerMessageQueued"/>),
	/// per recipient, at the size FishNet wrote it, before bundling. So the totals are the game data: the transport's own cost
	/// on top (FishNet's bundle header, QUIC, UDP, IP) is what the wire counters measure, and the difference between the two
	/// is the overhead.
	/// </para>
	/// <para>
	/// <b>How a message is named.</b> From its header alone, never its body: the PacketId (two bytes, first); for a broadcast,
	/// its type, from the two-byte key FishNet derives from the type's name; for a message about one behaviour (RPCs, sync
	/// types), the behaviour's class, from the object id and component index that follow the PacketId. An RPC sent through
	/// an RPC link has no PacketId: its first two bytes are the link index FishNet gave that one behaviour's RPC (allocated
	/// down from 65535), so it is resolved through the spawned behaviours' link tables and counted as the RPC type and
	/// behaviour it stands for. A header that does not read cleanly is counted under its PacketId alone.
	/// </para>
	/// <para>
	/// <b>Cost when on.</b> Two array reads per message per recipient on the main thread once a connection's kinds of message
	/// have been seen, no allocation in steady state.
	/// Off, the hook is null and FishNet pays one branch per message.
	/// </para>
	/// </remarks>
	public sealed class ServerTrafficBreakdown
	{
		private const string LogCategory = "TrafficBreakdown";
		private const string ConfigKey = "TrafficBreakdownSeconds";
		private const int TopRowsPerConnection = 14;
		/// <summary>
		/// Connections a report lists one by one; the rest are only in its totals. A thousand of them made a report of 15,000
		/// lines, and writing it froze the server for over 100 ms.
		/// </summary>
		internal const int MaximumListedConnections = 16;

		private readonly struct Category : IEquatable<Category>
		{
			public readonly ushort PacketId;
			public readonly ushort BroadcastKey;
			public readonly Type Behaviour;

			public Category(ushort packetId, ushort broadcastKey, Type behaviour)
			{
				PacketId = packetId;
				BroadcastKey = broadcastKey;
				Behaviour = behaviour;
			}

			/// <summary>Tells behaviours apart for <see cref="ConnectionTallies.Of"/>.</summary>
			public int BehaviourSlot
			{
				get
				{
					int hash = Behaviour != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Behaviour) : 0;
					return hash ^ (hash >> 5) ^ (hash >> 10);
				}
			}

			public bool Equals(Category other) => PacketId == other.PacketId && BroadcastKey == other.BroadcastKey && Behaviour == other.Behaviour;
			public override bool Equals(object obj) => obj is Category other && Equals(other);
			public override int GetHashCode() => (PacketId * 397) ^ (BroadcastKey * 31) ^ (Behaviour != null ? Behaviour.GetHashCode() : 0);
		}

		/// <summary>
		/// One connection's counts. <see cref="Of"/> finds most of them without the dictionary: a tick queues one message of
		/// the same few kinds for every connection in turn, so "the last one counted" is hardly ever the next one.
		/// </summary>
		private sealed class ConnectionTallies
		{
			private const int Slots = 32;

			public NetworkConnection Connection;
			public readonly Dictionary<Category, Tally> ByCategory = new Dictionary<Category, Tally>(FishMMO.Core.KeyComparers.For<Category>());
			private readonly Category[] recentCategories = new Category[Slots];
			private readonly Tally[] recent = new Tally[Slots];

			/// <summary>The tally of <paramref name="category"/>, made when this is its first message.</summary>
			public Tally Of(in Category category)
			{
				int slot = (category.PacketId ^ category.BroadcastKey ^ (category.BroadcastKey >> 5) ^ category.BehaviourSlot) & (Slots - 1);
				Tally tally = recent[slot];
				if (tally != null && recentCategories[slot].Equals(category))
				{
					return tally;
				}
				if (!ByCategory.TryGetValue(category, out tally))
				{
					ByCategory[category] = tally = new Tally();
				}
				recentCategories[slot] = category;
				recent[slot] = tally;
				return tally;
			}
		}

		private sealed class Tally
		{
			public long Bytes;
			public long Messages;
			public long ReliableBytes;
		}

		private readonly NetworkManager networkManager;
		private readonly IPeriodicUpdateSystem periodic;
		private readonly float intervalSeconds;
		private readonly Dictionary<NetworkConnection, ConnectionTallies> byConnection = new Dictionary<NetworkConnection, ConnectionTallies>(FishMMO.Core.KeyComparers.For<NetworkConnection>());
		/// <summary><see cref="byConnection"/> by client id, for the ids a server gives out first (<see cref="OnMessageQueued"/>).</summary>
		private ConnectionTallies[] byClientId = new ConnectionTallies[256];
		private const int MaximumIndexedClientId = 1 << 16;
		private readonly Dictionary<ushort, string> broadcastNames = new Dictionary<ushort, string>(FishMMO.Core.KeyComparers.For<ushort>());
		/// <summary>FishNet allocates RPC link indices above its highest PacketId (NetworkManager.StartingRpcLinkIndex).</summary>
		private static readonly ushort HighestPacketId = HighestPacketIdValue();

		private static ushort HighestPacketIdValue()
		{
			ushort highest = 0;
			foreach (PacketId id in (PacketId[])Enum.GetValues(typeof(PacketId)))
			{
				highest = Math.Max(highest, (ushort)id);
			}
			return highest;
		}

		/// <summary>Marks traffic through an RPC link whose owner could not be found (it despawned, or the table was unreadable).</summary>
		private sealed class UnresolvedRpcLink { }
		private readonly StringBuilder text = new StringBuilder(2048);
		private double windowStart;
		private bool stopped;

		private ServerTrafficBreakdown(NetworkManager networkManager, IPeriodicUpdateSystem periodic, float intervalSeconds)
		{
			this.networkManager = networkManager;
			this.periodic = periodic;
			this.intervalSeconds = intervalSeconds;
			IndexBroadcasts();
		}

		/// <summary>
		/// Starts the breakdown when the configuration asks for it (<c>TrafficBreakdownSeconds</c> above 0), else returns null.
		/// </summary>
		public static ServerTrafficBreakdown TryStart(IServer<INetworkManagerWrapper, NetworkConnection, IServerBehaviour> server)
		{
			if (server?.Configuration == null || !server.Configuration.TryGetInt(ConfigKey, out int seconds) || seconds <= 0)
			{
				return null;
			}
			NetworkManager nm = server.NetworkWrapper?.NetworkManager;
			if (nm == null || !(server is IPeriodicUpdateSystem periodic))
			{
				_ = Log.Warning(LogCategory, "Traffic breakdown asked for, but the server has no network manager or periodic system.");
				return null;
			}
			var breakdown = new ServerTrafficBreakdown(nm, periodic, Math.Max(10, seconds));
			breakdown.windowStart = MonotonicClock.NowSeconds;
			TransportManager.OnServerMessageQueued += breakdown.OnMessageQueued;
			periodic.RegisterPeriodicCallback(breakdown.intervalSeconds, breakdown.OnInterval);
			_ = Log.Info(LogCategory, $"Logging each connection's outbound traffic by message type every {breakdown.intervalSeconds:0} s ({ConfigKey}).");
			return breakdown;
		}

		/// <summary>
		/// Starts a one-off measurement window, whatever the configuration says (the timed <c>/admin simulate</c> uses it).
		/// Counts until <see cref="FinishWindow"/>.
		/// </summary>
		public static ServerTrafficBreakdown BeginWindow(NetworkManager networkManager)
		{
			if (networkManager == null)
			{
				return null;
			}
			var breakdown = new ServerTrafficBreakdown(networkManager, null, 0f);
			breakdown.windowStart = MonotonicClock.NowSeconds;
			TransportManager.OnServerMessageQueued += breakdown.OnMessageQueued;
			return breakdown;
		}

		/// <summary>
		/// Ends a window from <see cref="BeginWindow"/>: the full report (every connection's top message types) and a short
		/// summary, one line per real player plus the top kinds across all of them, each line short enough for chat.
		/// </summary>
		public string FinishWindow(int topKinds, List<string> summary)
		{
			double seconds = Math.Max(1.0, MonotonicClock.NowSeconds - windowStart);
			string full = BuildReport(seconds);
			if (summary != null)
			{
				var all = new Dictionary<Category, Tally>();
				foreach (KeyValuePair<NetworkConnection, ConnectionTallies> pair in byConnection)
				{
					long total = 0, messages = 0;
					foreach (KeyValuePair<Category, Tally> t in pair.Value.ByCategory)
					{
						total += t.Value.Bytes;
						messages += t.Value.Messages;
						if (!all.TryGetValue(t.Key, out Tally sum))
						{
							all[t.Key] = sum = new Tally();
						}
						sum.Bytes += t.Value.Bytes;
						sum.Messages += t.Value.Messages;
					}
					if (summary.Count < MaximumListedConnections)
					{
						summary.Add($"  {Who(pair.Key)}: {total / seconds:0} B/s game data, {messages / seconds:0.0} msg/s");
					}
				}
				var rows = new List<KeyValuePair<Category, Tally>>(all);
				rows.Sort((a, b) => b.Value.Bytes.CompareTo(a.Value.Bytes));
				int connections = Math.Max(1, byConnection.Count);
				for (int i = 0; i < rows.Count && i < topKinds; ++i)
				{
					Tally t = rows[i].Value;
					summary.Add($"  {t.Bytes / seconds / connections,6:0} B/s/player  avg {t.Bytes / Math.Max(1, t.Messages),4} B  {Truncate(Name(rows[i].Key), 70)}");
				}
			}
			Stop();
			return full;
		}

		private static string Truncate(string text, int length) => text.Length <= length ? text : text.Substring(0, length - 1) + "…";

		/// <summary>Stops counting.</summary>
		public void Stop()
		{
			if (stopped)
			{
				return;
			}
			stopped = true;
			TransportManager.OnServerMessageQueued -= OnMessageQueued;
			periodic?.UnregisterPeriodicCallback(OnInterval);
			ClearCounts();
		}

		private void OnMessageQueued(byte channel, ArraySegment<byte> segment, NetworkConnection connection)
		{
			if (connection == null || segment.Array == null || segment.Count < 2)
			{
				return;
			}
			Category category = Classify(segment);
			Tally tally = TalliesOf(connection).Of(category);
			tally.Bytes += segment.Count;
			tally.Messages++;
			if (channel == (byte)Channel.Reliable)
			{
				tally.ReliableBytes += segment.Count;
			}
		}

		/// <summary>The counts of <paramref name="connection"/>, begun when this is its first message of the window.</summary>
		private ConnectionTallies TalliesOf(NetworkConnection connection)
		{
			int id = connection.ClientId;
			bool indexed = (uint)id < MaximumIndexedClientId;
			if (indexed && id < byClientId.Length)
			{
				ConnectionTallies known = byClientId[id];
				// A client id is given out again after its connection leaves.
				if (known != null && ReferenceEquals(known.Connection, connection))
				{
					return known;
				}
			}
			if (!byConnection.TryGetValue(connection, out ConnectionTallies tallies))
			{
				byConnection[connection] = tallies = new ConnectionTallies { Connection = connection };
			}
			if (indexed)
			{
				if (id >= byClientId.Length)
				{
					Array.Resize(ref byClientId, Math.Max(id + 1, byClientId.Length * 2));
				}
				byClientId[id] = tallies;
			}
			return tallies;
		}

		/// <summary>Begins the counts again from nothing.</summary>
		private void ClearCounts()
		{
			byConnection.Clear();
			Array.Clear(byClientId, 0, byClientId.Length);
		}

		/// <summary>The message's category from its header: PacketId, then the broadcast type or the behaviour it is about.</summary>
		private Category Classify(ArraySegment<byte> segment)
		{
			byte[] data = segment.Array;
			int at = segment.Offset;
			int end = segment.Offset + segment.Count;
			ushort packetId = (ushort)(data[at] | (data[at + 1] << 8));
			at += 2;
			switch ((PacketId)packetId)
			{
				case PacketId.Broadcast:
					if (at + 2 <= end)
					{
						return new Category(packetId, (ushort)(data[at] | (data[at + 1] << 8)), null);
					}
					break;
				case PacketId.ObserversRpc:
				case PacketId.TargetRpc:
				case PacketId.SyncType:
					if (TryReadBehaviour(data, at, end, out Type behaviour))
					{
						return new Category(packetId, 0, behaviour);
					}
					break;
				default:
					if (packetId > HighestPacketId)
					{
						return ClassifyRpcLink(packetId);
					}
					break;
			}
			return new Category(packetId, 0, null);
		}

		/// <summary>
		/// A linked RPC: the RPC type and behaviour its link index was given to, from the server's own record of the links it
		/// gave out (ServerManager.TryGetRpcLinkOwner, a tagged FishNet edit). One lookup a message. It replaces an index of
		/// every spawned behaviour's links read by reflection, whose rebuilds were the scene server's worst frames (16-48 ms).
		/// A link no longer given out (its object despawned while the RPC was still queued) is counted as unresolved.
		/// </summary>
		private Category ClassifyRpcLink(ushort linkIndex)
		{
			FishNet.Managing.Server.ServerManager serverManager = networkManager != null ? networkManager.ServerManager : null;
			if (serverManager != null && serverManager.TryGetRpcLinkOwner(linkIndex, out NetworkBehaviour owner, out PacketId rpcPacketId) && owner != null)
			{
				return new Category((ushort)rpcPacketId, 0, owner.GetType());
			}
			return new Category(0, 0, typeof(UnresolvedRpcLink));
		}

		/// <summary>The behaviour a message is about: object id (signed packed whole, zigzag), then its component index.</summary>
		private bool TryReadBehaviour(byte[] data, int at, int end, out Type behaviour)
		{
			behaviour = null;
			ulong value = 0;
			int shift = 0;
			while (true)
			{
				if (at >= end || shift > 63)
				{
					return false;
				}
				byte b = data[at++];
				value |= (ulong)(b & 0x7F) << shift;
				if ((b & 0x80) == 0)
				{
					break;
				}
				shift += 7;
			}
			long objectId = (long)(value >> 1) ^ -(long)(value & 1);
			if (at >= end)
			{
				return false;
			}
			byte componentIndex = data[at];
			if (!networkManager.ServerManager.Objects.Spawned.TryGetValue((int)objectId, out NetworkObject nob) || nob == null)
			{
				return false;
			}
			if (componentIndex >= nob.NetworkBehaviours.Count || nob.NetworkBehaviours[componentIndex] == null)
			{
				return false;
			}
			behaviour = nob.NetworkBehaviours[componentIndex].GetType();
			return true;
		}

		private void OnInterval(float elapsed)
		{
			double now = MonotonicClock.NowSeconds;
			double seconds = Math.Max(1.0, now - windowStart);
			windowStart = now;
			if (byConnection.Count == 0)
			{
				return;
			}
			_ = Log.Info(LogCategory, BuildReport(seconds));
			ClearCounts();
		}

		/// <summary>The full report for the counts so far: each connection's top message types, then all together.</summary>
		private string BuildReport(double seconds)
		{
			var all = new Dictionary<Category, Tally>();
			int listed = 0;
			text.Clear();
			text.Append($"Outbound game data by message type over {seconds:0} s (before bundling and transport headers):");
			foreach (KeyValuePair<NetworkConnection, ConnectionTallies> pair in byConnection)
			{
				if (listed < MaximumListedConnections)
				{
					listed++;
					AppendConnection(pair.Key, pair.Value.ByCategory, seconds);
				}
				foreach (KeyValuePair<Category, Tally> t in pair.Value.ByCategory)
				{
					if (!all.TryGetValue(t.Key, out Tally sum))
					{
						all[t.Key] = sum = new Tally();
					}
					sum.Bytes += t.Value.Bytes;
					sum.Messages += t.Value.Messages;
					sum.ReliableBytes += t.Value.ReliableBytes;
				}
			}
			if (byConnection.Count > listed)
			{
				text.Append($"\n  ({byConnection.Count - listed} more connections, counted in the totals)");
			}
			if (byConnection.Count > 1)
			{
				text.Append($"\n  ALL {byConnection.Count} connections:");
				AppendRows(all, seconds);
			}
			return text.ToString();
		}

		private static string Who(NetworkConnection connection)
		{
			if (connection.FirstObject != null && connection.FirstObject.TryGetComponent(out IPlayerCharacter character) && !string.IsNullOrEmpty(character.CharacterName))
			{
				return character.CharacterName;
			}
			return $"connection {connection.ClientId}";
		}

		private void AppendConnection(NetworkConnection connection, Dictionary<Category, Tally> tallies, double seconds)
		{
			string who = $"connection {connection.ClientId}";
			if (connection.FirstObject != null && connection.FirstObject.TryGetComponent(out IPlayerCharacter character) && !string.IsNullOrEmpty(character.CharacterName))
			{
				who = $"{character.CharacterName} (connection {connection.ClientId})";
			}
			long total = 0, messages = 0;
			foreach (Tally t in tallies.Values)
			{
				total += t.Bytes;
				messages += t.Messages;
			}
			text.Append($"\n  {who}: {total / seconds:0} B/s in {messages / seconds:0.0} messages/s");
			AppendRows(tallies, seconds);
		}

		private void AppendRows(Dictionary<Category, Tally> tallies, double seconds)
		{
			var rows = new List<KeyValuePair<Category, Tally>>(tallies);
			rows.Sort((a, b) => b.Value.Bytes.CompareTo(a.Value.Bytes));
			long total = 0;
			foreach (KeyValuePair<Category, Tally> r in rows)
			{
				total += r.Value.Bytes;
			}
			int shown = 0;
			long rest = 0;
			foreach (KeyValuePair<Category, Tally> r in rows)
			{
				if (shown >= TopRowsPerConnection)
				{
					rest += r.Value.Bytes;
					continue;
				}
				shown++;
				Tally t = r.Value;
				double share = total > 0 ? 100.0 * t.Bytes / total : 0.0;
				string reliable = t.ReliableBytes > 0 ? $", {100.0 * t.ReliableBytes / Math.Max(1, t.Bytes):0}% reliable" : string.Empty;
				text.Append($"\n    {t.Bytes / seconds,7:0} B/s {share,3:0}%  {t.Messages / seconds,6:0.0}/s  avg {t.Bytes / Math.Max(1, t.Messages),4} B  {Name(r.Key)}{reliable}");
			}
			if (rest > 0)
			{
				text.Append($"\n    {rest / seconds,7:0} B/s       (other kinds)");
			}
		}

		private string Name(Category category)
		{
			string packet = Enum.IsDefined(typeof(PacketId), category.PacketId) ? ((PacketId)category.PacketId).ToString() : $"PacketId {category.PacketId}";
			if ((PacketId)category.PacketId == PacketId.Broadcast)
			{
				return broadcastNames.TryGetValue(category.BroadcastKey, out string name) ? $"Broadcast {name}" : $"Broadcast key {category.BroadcastKey}";
			}
			if ((PacketId)category.PacketId == PacketId.StateUpdate)
			{
				return "StateUpdate (prediction: reconcile)";
			}
			if (category.Behaviour == typeof(UnresolvedRpcLink))
			{
				return "RPC via link (owner not found)";
			}
			return category.Behaviour != null ? $"{packet} {category.Behaviour.Name}" : packet;
		}

		/// <summary>Every broadcast type's key, as FishNet derives it (its full name's stable 16-bit hash).</summary>
		private void IndexBroadcasts()
		{
			foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type[] types;
				try
				{
					types = assembly.GetTypes();
				}
				catch (System.Reflection.ReflectionTypeLoadException ex)
				{
					types = ex.Types;
				}
				foreach (Type type in types)
				{
					if (type == null || !type.IsValueType || !typeof(IBroadcast).IsAssignableFrom(type) || type.FullName == null)
					{
						continue;
					}
					ushort key = type.FullName.GetStableHashU16();
					broadcastNames[key] = broadcastNames.TryGetValue(key, out string existing) ? $"{existing}|{type.Name}" : type.Name;
				}
			}
		}
	}
}
