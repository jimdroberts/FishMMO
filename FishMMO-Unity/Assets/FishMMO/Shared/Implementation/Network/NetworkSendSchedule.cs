using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.Transports;
using Nucleus.Transports;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// How often each side sends, while the simulation keeps ticking at the full tick rate: at an interval of 2 that side
	/// groups its packets (Nucleus <see cref="TransportManager.PacketGroupingTicks"/>), holding eligible traffic one tick so two
	/// ticks leave in one packet to each peer. That halves the packets and the per-packet transport cost (IP, UDP and QUIC
	/// headers, about 58 B a packet, over half of a player's traffic at every-tick sends). At 1 only what is sent within one
	/// tick shares a packet, which delays nothing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Nothing is dropped or merged, only delayed.</b> Each tick's data is written exactly as before and leaves with the
	/// next send, in order, so every peer simulates the same data as at an interval of 1. A held tick arrives at most one tick
	/// later. Nucleus never holds authentication or the round trip probes, so the measured round trip, and the lead the
	/// clients run at from it, stay the wire's.
	/// </para>
	/// <para>
	/// <b>Agreement.</b> The server decides both intervals (its configuration) and tells each client on entry
	/// (<see cref="NetworkScheduleBroadcast"/>). A client that has not been told (the login server, an older server) sends
	/// with the default grouping (<see cref="EnableDefaultGrouping"/>).
	/// </para>
	/// <para>
	/// <b>At the buffers used here</b> (<see cref="StateBufferTicks"/>) Nucleus has room for one tick a packet whatever the
	/// intervals say, so the pairing is the transport's: Nucleus-Quic holds alternate ticks and sends two in a packet. Buffers
	/// of 3 on both peers would let Nucleus pair them itself, for a tick more on every pose drawn and two on every input run.
	/// </para>
	/// </remarks>
	public static class NetworkSendSchedule
	{
		/// <summary>The largest interval allowed: the observer interpolation buffer is sized for 2-tick delivery.</summary>
		public const byte MaximumInterval = 2;

		/// <summary>
		/// The largest idle interval (a player not in a fight, including one watching someone else's). Observed characters are
		/// drawn on the playback clock, whose adaptive delay (up to 8 ticks) absorbs the extra ticks (NetworkTransform timed
		/// playback), and lag compensation uses the exact view tick the client claims, so the extra delay costs no accuracy;
		/// at 4 a watched fight arrives every 133 ms instead of 67 ms at 30 ticks a second
		/// (200 ms instead of 100 ms at 20). The player is back on the server's interval the tick it
		/// deals or takes damage.
		/// </summary>
		public const byte MaximumIdleInterval = 4;

		/// <summary>How long a player stays at the full rate after its last sign of a fight, in seconds.</summary>
		public const float EngagedHoldSeconds = 3f;

		/// <summary><see cref="EngagedHoldSeconds"/> as whole ticks of <paramref name="tickDelta"/> (rounded up).</summary>
		public static uint EngagedHoldTicks(double tickDelta) => TickTime.SecondsToTicksUnsigned(EngagedHoldSeconds, (float)tickDelta);

		/// <summary>The idle interval: 0 (off) unless it is above the server's own interval, at most <see cref="MaximumIdleInterval"/>.</summary>
		public static byte ClampIdle(int idleInterval, byte serverInterval)
		{
			if (idleInterval <= serverInterval)
			{
				return 0;
			}
			return (byte)(idleInterval > MaximumIdleInterval ? MaximumIdleInterval : idleInterval);
		}

		/// <summary>
		/// A player is engaged while it is in combat (it dealt or took damage: set on that very tick) or the observer streaming
		/// found it near a fight (a target selected, someone fighting it, a character in combat within its engagement range).
		/// </summary>
		public static bool IsEngaged(bool inCombat, bool nearCombat) => inCombat || nearCombat;

		/// <summary>
		/// The connection's own interval: 0 (the server's) while engaged or within <paramref name="holdTicks"/> of it (the
		/// hold, <see cref="EngagedHoldTicks"/>), else <paramref name="idleInterval"/>.
		/// </summary>
		public static byte ResolveConnectionInterval(byte idleInterval, uint tick, uint lastEngagedTick, uint holdTicks)
		{
			if (idleInterval == 0)
			{
				return 0;
			}
			return tick - lastEngagedTick < holdTicks ? (byte)0 : idleInterval;
		}

		/// <summary>
		/// True when both tick rates are known (non-zero; zero means a peer that did not say) and differ. A client stepping at
		/// another rate than its scene server would mispredict every tick, so the client leaves instead (<see cref="NetworkScheduleBroadcast.ServerTickRate"/>).
		/// </summary>
		public static bool IsTickRateMismatch(ushort serverTickRate, ushort clientTickRate)
		{
			return serverTickRate != 0 && clientTickRate != 0 && serverTickRate != clientTickRate;
		}

		/// <summary>The log line for a tick rate mismatch (both peers word it the same).</summary>
		public static string DescribeTickRateMismatch(ushort serverTickRate, ushort clientTickRate)
		{
			return $"Tick rate mismatch: the scene server runs at {serverTickRate} Hz, the client at {clientTickRate} Hz. " +
				"Client and server must be built with the same tick rate; the client leaves the scene server.";
		}

		/// <summary>An interval within 1..<see cref="MaximumInterval"/>.</summary>
		public static byte Clamp(int interval)
		{
			return (byte)(interval < 1 ? 1 : interval > MaximumInterval ? MaximumInterval : interval);
		}

		/// <summary>
		/// Applies a schedule to this process: the server puts as many ticks in a packet as its interval says, a client as
		/// many as the client interval says; at 1 that side sends every tick.
		/// </summary>
		public static void Apply(CoreManager coreManager, byte serverSendInterval, byte clientSendInterval, bool asServer)
		{
			if (coreManager == null || coreManager.TransportManager == null)
			{
				return;
			}
			byte stateInterpolationTicks = coreManager.SystemManager != null
				? coreManager.SystemManager.StateInterpolationTicks
				: StateBufferTicks(asServer);
			byte ticks = BatchTicksFor(serverSendInterval, clientSendInterval, asServer, stateInterpolationTicks);
			coreManager.TransportManager.PacketGroupingTicks = ticks;
			coreManager.TransportManager.PacketGroupingTypes = GroupedTypesFor(ticks);
		}

		/// <summary>
		/// The traffic Nucleus groups. State is left out unless it groups several ticks: grouped within one frame it leaves with the
		/// messages, where a transport that pairs ticks itself cannot tell it from a round trip probe, which must never wait.
		/// </summary>
		public static PacketGroupingTypes GroupedTypesFor(byte ticksInPacket)
		{
			return ticksInPacket > 1 ? PacketGroupingTypes.All : PacketGroupingTypes.Messages | PacketGroupingTypes.Rpcs;
		}

		/// <summary>
		/// The ticks this process puts in a packet: its own side's interval, but never more than the state interpolation has
		/// room for (<see cref="TransportManager.GetMaximumPacketGroupingTicks"/>: a two-tick batch needs three ticks of it).
		/// </summary>
		public static byte BatchTicksFor(byte serverSendInterval, byte clientSendInterval, bool asServer, byte stateInterpolationTicks)
		{
			byte interval = Clamp(asServer ? serverSendInterval : clientSendInterval);
			byte most = TransportManager.GetMaximumPacketGroupingTicks(stateInterpolationTicks);
			return interval < most ? interval : most;
		}

		/// <summary>
		/// The ticks of received state this side buffers: a client's of the server's state, the server's of a client's input
		/// (<see cref="LagCompensationTick.ClientStateBufferTicks"/>, <see cref="LagCompensationTick.ServerInputBufferTicks"/>).
		/// </summary>
		public static byte StateBufferTicks(bool asServer)
		{
			return (byte)(asServer ? LagCompensationTick.ServerInputBufferTicks : LagCompensationTick.ClientStateBufferTicks);
		}

		/// <summary>
		/// The grouping every process starts with, before any schedule is applied: its own sends grouped (Nucleus
		/// <see cref="TransportManager.PacketGrouping"/>, what <see cref="GroupedTypesFor"/> says), so the login and world links group too. A scene
		/// server's schedule then sets the ticks in a packet for its own side and its clients' (<see cref="Apply"/>).
		/// </summary>
		/// <remarks>
		/// Also sets the state interpolation (<see cref="StateBufferTicks"/>). Nucleus requires it to be the same on both peers
		/// when either puts several ticks in a batch, which neither does at these values.
		/// </remarks>
		public static void EnableDefaultGrouping(CoreManager coreManager, bool asServer)
		{
			if (coreManager == null || coreManager.TransportManager == null)
			{
				return;
			}
			coreManager.TransportManager.PacketGrouping = asServer ? PacketGrouping.Server : PacketGrouping.Client;
			if (coreManager.SystemManager != null)
			{
				coreManager.SystemManager.StateInterpolationTicks = StateBufferTicks(asServer);
			}
			Apply(coreManager, MaximumInterval, MaximumInterval, asServer);
		}

		/// <summary>Back to the default grouping (<see cref="EnableDefaultGrouping"/>), e.g. when the client leaves a scene server.</summary>
		public static void Reset(CoreManager coreManager, bool asServer)
		{
			EnableDefaultGrouping(coreManager, asServer);
		}

		/// <summary>The grouping in force (for logs).</summary>
		public static string CurrentGrouping(CoreManager coreManager)
		{
			return coreManager != null && coreManager.TransportManager != null
				? $"{coreManager.TransportManager.PacketGrouping}, {coreManager.TransportManager.PacketGroupingTicks} tick(s) a packet"
				: "unknown";
		}

		/// <summary>
		/// Redundant resends a client adds to what it sends the server (Nucleus's <c>SystemManager.AdditionalClientRedundancy</c>):
		/// each tick's state goes out this many more times, on the following ticks.
		/// </summary>
		/// <remarks>
		/// 0: each tick's state travels once, and Nucleus repairs a lost tick from the server's side. Resends ride in the
		/// following ticks' packets, so each step up adds bytes to every packet a client sends, not packets.
		/// The scene server can set it (<c>ClientRedundancy</c>) and tells each client on arrival
		/// (<see cref="NetworkScheduleBroadcast.ClientRedundancy"/>).
		/// </remarks>
		public const byte DefaultClientRedundancy = 0;

		/// <summary>The most resends a client may be told to add.</summary>
		public const byte MaximumClientRedundancy = 3;

		/// <summary>A client redundancy within 0..<see cref="MaximumClientRedundancy"/>.</summary>
		public static byte ClampRedundancy(int redundancy)
		{
			return (byte)(redundancy < 0 ? 0 : redundancy > MaximumClientRedundancy ? MaximumClientRedundancy : redundancy);
		}

		/// <summary>
		/// Sets the resends this process adds to what it sends as a client (<see cref="DefaultClientRedundancy"/>). Read by a
		/// client only; a server or host sends nothing upstream.
		/// </summary>
		public static void ApplyClientRedundancy(CoreManager coreManager, byte redundancy)
		{
			if (coreManager != null && coreManager.SystemManager != null)
			{
				coreManager.SystemManager.AdditionalClientRedundancy = ClampRedundancy(redundancy);
			}
		}

		/// <summary>The resends a client adds in force (for logs); -1, unknown.</summary>
		public static int CurrentClientRedundancy(CoreManager coreManager)
		{
			return coreManager != null && coreManager.SystemManager != null ? coreManager.SystemManager.AdditionalClientRedundancy : -1;
		}
	}

	/// <summary>
	/// Server to client, on entering a scene server: the send intervals it runs, so the client groups its packets as the
	/// server says (<see cref="NetworkSendSchedule"/>).
	/// </summary>
	[NetworkType]
	public struct NetworkScheduleBroadcast : IMessage
	{
		/// <summary>The server's flush interval, in ticks.</summary>
		public byte ServerSendInterval;
		/// <summary>The interval the client must flush at, in ticks.</summary>
		public byte ClientSendInterval;
		/// <summary>
		/// The server's tick rate, in ticks a second (0 = not sent). The client compares its own and leaves on a
		/// mismatch (<see cref="NetworkSendSchedule.IsTickRateMismatch"/>).
		/// </summary>
		public ushort ServerTickRate;
		/// <summary>The redundant resends the client adds to what it sends (<see cref="NetworkSendSchedule.DefaultClientRedundancy"/>).</summary>
		public byte ClientRedundancy;
	}
}
