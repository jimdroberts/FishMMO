using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// How often each side flushes its outgoing network data, while the simulation keeps ticking at the full tick rate:
	/// with an interval of 2, every packet carries two ticks of messages, so there are half as many packets and half the
	/// per-packet transport cost (IP, UDP and QUIC headers, which at ~58 B a packet were over half of a player's traffic).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Nothing is dropped or merged, only delayed.</b> Every message a tick writes is queued exactly as before and leaves
	/// with the next flush, in order, so every peer simulates the same data as at an interval of 1. What changes is arrival
	/// timing, and each place that depends on timing is covered:
	/// </para>
	/// <list type="bullet">
	/// <item><b>The server's input queue.</b> At a client interval of 2, inputs arrive two at a time. An empty replicate
	/// queue runs DEFAULT input (a misprediction the reconcile must undo), so the queue is kept one tick deeper per extra tick
	/// of interval (<see cref="StateInterpolationFor"/>: base + (client interval − 1)). Lag compensation measures a
	/// client's wait rather than assuming it, so hits stay exact.</item>
	/// <item><b>Observed characters.</b> Their transform updates arrive two ticks' worth at a time: the same pattern as the
	/// observer streaming's 2-tick interval, which the interpolation buffer was sized for. The interval is therefore capped
	/// at <see cref="MaximumInterval"/>, never above what has been tested.</item>
	/// <item><b>Lag compensation's view offset.</b> The client adds the measured round trip; pings are batched like
	/// everything else, so the measured round trip carries the batching delay on average.</item>
	/// <item><b>Agreement.</b> The server decides both intervals (its configuration) and tells each client on entry
	/// (<see cref="NetworkScheduleBroadcast"/>), so a client and the server can never run different depths. A client that
	/// has not been told (the login server, an older server) runs at 1.</item>
	/// </list>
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

		/// <summary>The replicate queue depth for a client send interval: one more tick per extra tick of interval.</summary>
		public static byte StateInterpolationFor(byte baseInterpolation, byte clientSendInterval)
		{
			int depth = baseInterpolation + (Clamp(clientSendInterval) - 1);
			return (byte)(depth > byte.MaxValue ? byte.MaxValue : depth);
		}

		/// <summary>
		/// Applies a schedule to this process: the server's or the client's own flush interval, and the matching replicate
		/// queue depth.
		/// </summary>
		/// <remarks>
		/// Does nothing: no flush interval or queue depth is set, so every side runs the
		/// interval-1 schedule at the authored depth. The schedule is still agreed (<see cref="NetworkScheduleBroadcast"/>), so
		/// the tick-rate check keeps working.
		/// </remarks>
		public static void Apply(CoreManager coreManager, byte serverSendInterval, byte clientSendInterval, bool asServer)
		{
		}

		/// <summary>Back to the interval-1 schedule (the authored depth), e.g. when the client leaves a scene server.</summary>
		/// <remarks>Nothing to undo: <see cref="Apply"/> changes nothing.</remarks>
		public static void Reset(CoreManager coreManager, bool asServer)
		{
		}

		/// <summary>
		/// Redundant resends a client adds to what it sends the server (Nucleus's <c>SystemManager.AdditionalClientRedundancy</c>):
		/// each tick's state goes out this many more times, on the following ticks.
		/// </summary>
		/// <remarks>
		/// 1 matches the loss tolerance clients had before: at a send interval of 2, each input travelled in two packets. Each
		/// resend is a packet of its own, with its own transport header, so every step up adds a packet per tick per client.
		/// The scene server can set it (<c>ClientRedundancy</c>) and tells each client on arrival
		/// (<see cref="NetworkScheduleBroadcast.ClientRedundancy"/>).
		/// </remarks>
		public const byte DefaultClientRedundancy = 1;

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

		/// <summary>The replicate queue depth in force (for logs); -1, unknown.</summary>
		public static int CurrentStateInterpolation(CoreManager coreManager)
		{
			return -1;
		}
	}

	/// <summary>
	/// Server to client, on entering a scene server: the send intervals it runs, so the client flushes at the interval the
	/// server buffers for and keeps the same replicate queue depth (<see cref="NetworkSendSchedule"/>).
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
