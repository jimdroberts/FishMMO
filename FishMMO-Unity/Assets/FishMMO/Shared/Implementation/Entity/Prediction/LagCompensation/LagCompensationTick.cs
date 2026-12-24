using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Works out which past tick a caster's client was actually looking at, so a hit can be resolved
	/// against that instead of against the server's present.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The exact claim.</b> The client sends the server tick it was drawing its peers at
	/// (<see cref="KCCPlayer.ResolveViewTick"/>: the server tick of the state it applied plus the frame's place inside the
	/// tick), as the low 16 bits of that absolute tick and a fraction. The server unwraps it against its own tick
	/// (<see cref="ResolveExactViewTick"/>). It already contains everything an estimate has to add up (round trip, the
	/// client's playback delay, how long the input waited on the server), because it names the moment rather than a
	/// distance from it.
	/// </para>
	/// <para>
	/// <b>The estimate, until the client has applied a state.</b> Two terms, both measured on the client:
	/// the full round trip (the state being looked at left the server one way ago, and the input built from it takes
	/// another one way to come back) and the interpolation buffer the client renders its peers behind
	/// (<see cref="SpectatorInterpolationTicks"/>). <see cref="KCCPlayer.ResolveViewOffset"/> adds them up from the
	/// connection's round trip time and stamps the sum into the input, to a 1/256 of a tick.
	/// </para>
	/// <para>
	/// <b>The anchor is a server tick.</b> This is the distinction the whole file turns on, so it lives in one place —
	/// <see cref="ServerTickDomain"/> — which both this type and <see cref="CharacterPositionHistory.RecordTick"/> call.
	/// The history is keyed by the server's <see cref="NetworkLoopManager.Tick"/>; a target built in any other domain lands
	/// outside the recorded window, every <c>Rewind</c> declines, and the query runs against live positions with nothing
	/// logged.
	/// </para>
	/// <para>
	/// <b>Server-driven characters compensate nothing.</b> An NPC's brain runs on the server against
	/// live positions, so there is no view offset to undo. Compensating one would rewind its targets
	/// away from where the brain actually aimed.
	/// </para>
	/// <para>
	/// <b>The claim is capped, and then the history clamps it.</b>
	/// <see cref="MaximumCompensationTicks"/> bounds it here as a first line, and
	/// <c>CharacterPositionHistory.TryResolve</c> resolves anything still older than its recording to
	/// the oldest sample it holds. The ceiling on how far into the past anybody can shoot is
	/// therefore the recording, sized from <c>CharacterPositionHistory.MaximumRoundTripMilliseconds</c>
	/// at the server's tick rate, which is the one number to weigh when deciding how long a victim
	/// may have been behind cover and still be hit. Clamping rather than refusing costs nothing in
	/// that ceiling — an attacker maximises rewind by claiming a value just INSIDE the window, which
	/// was always accepted — and it removes the cliff that gave a player just past the window no
	/// compensation at all while one just inside it got the lot.
	/// </para>
	/// </remarks>
	public static class LagCompensationTick
	{
		/// <summary>
		/// How far a non-owned character is rendered behind the server, in ticks, before its graphic's one-tick slide: the
		/// tick the transport may hold a state back to share a packet (<see cref="TransportHoldTicks"/>) and the ticks the
		/// client then buffers it (<see cref="ClientStateBufferTicks"/>). The estimate uses it directly; the exact claim
		/// reads the tick drawn.
		/// </summary>
		/// <remarks>
		/// A client's <c>SystemManager.StateInterpolationTicks</c> is derived from this value
		/// (<see cref="EnforceObservedPlaybackDelay"/>), so the playback delay and the delay the estimate assumes are one
		/// number rather than two kept in step by hand. Had they diverged, compensation would have been wrong by the
		/// difference — which shows up as hits landing consistently ahead of or behind where the shooter aimed, rather than
		/// as an obvious failure.
		/// </remarks>
		public const uint SpectatorInterpolationTicks = 2;

		/// <summary>
		/// Ticks the transport may hold a tick's packets back so two ticks leave in one packet (Nucleus-Quic's tick pairing,
		/// on both sides): half the packets, for one tick on every other tick.
		/// </summary>
		public const uint TransportHoldTicks = 1;

		/// <summary>
		/// A client's own buffer of received state (<c>SystemManager.StateInterpolationTicks</c>): what is left of
		/// <see cref="SpectatorInterpolationTicks"/> once the transport's held tick is taken off, so pairing the packets does
		/// not make what a player sees any older.
		/// </summary>
		public const uint ClientStateBufferTicks = SpectatorInterpolationTicks - TransportHoldTicks;

		/// <summary>
		/// The server's buffer of a client's input. One more than a client keeps of state: at 1, a client with 20-45 ms of
		/// jitter had one input in five arrive too late to run on its tick (corrected on its screen); at 2, one in a hundred.
		/// </summary>
		/// <remarks>
		/// The two may differ because Nucleus groups no more than one tick itself here (<see cref="NetworkSendSchedule"/>);
		/// grouping several ticks is what asks for one setting on both peers.
		/// </remarks>
		public const uint ServerInputBufferTicks = 2;

		/// <summary>
		/// Ticks between a client drawing a state and the server running the input made from it, beyond the round trip and
		/// <see cref="SpectatorInterpolationTicks"/>: what the recorded window has to add to cover its design round trip.
		/// </summary>
		/// <remarks>
		/// The server buffers an input (<see cref="ServerInputBufferTicks"/>); the transport may hold a tick back to share a
		/// packet with the next, on each way; the graphic trails the applied state by a tick; and each way of the trip is
		/// rounded up to a whole tick. Measured between two Nucleus peers at 20 Hz with two ticks in a packet: at 250 ms each
		/// way an input ran 14 ticks after the state it was made from, plus the graphic's one. Left out, a claim past about
		/// 400 ms was clamped to the oldest sample and missed a moving target it was aimed at.
		/// </remarks>
		public const uint InputHoldTicks = ServerInputBufferTicks + 4;

		/// <summary>
		/// Client: holds observed state <see cref="ClientStateBufferTicks"/> ticks before applying it
		/// (<c>SystemManager.StateInterpolationTicks</c>), whatever the scene's system manager was authored with.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The server rewinds a shot by the tick the shooter drew, and the shooter draws its peers this many ticks behind the
		/// newest state it has, so the setting is part of lag compensation rather than a free tuning knob: the estimate
		/// (<see cref="ResolveViewOffset"/>), the history's window (<c>CharacterPositionHistory</c>) and the observed
		/// ability objects' catch-up (<c>AbilityController.ComputeObserverCatchUpTicks</c>) all assume it.
		/// </para>
		/// <para>
		/// Not on a server or a host: a server applies no observed state, and the setting there is the wait on a client's
		/// own states, which the exact claim measures rather than assumes. Idempotent, so every character start on a client
		/// may call it.
		/// </para>
		/// </remarks>
		/// <param name="coreManager">This client's core manager.</param>
		public static void EnforceObservedPlaybackDelay(CoreManager coreManager)
		{
			if (coreManager == null || coreManager.SystemManager == null || coreManager.TransportManager == null ||
				coreManager.TransportManager.IsServerStarted)
			{
				return;
			}
			byte ticks = (byte)ClientStateBufferTicks;
			if (coreManager.SystemManager.StateInterpolationTicks != ticks)
			{
				coreManager.SystemManager.StateInterpolationTicks = ticks;
			}
		}

		/// <summary>
		/// Hard ceiling on the client-claimed view offset, in ticks.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The claim arrives in the replicate input, so it is attacker-controlled. This bounds it
		/// before it reaches the history, which independently clamps anything still older to the
		/// oldest sample it holds — two limits rather than one, because the history window comes from a
		/// serialized round trip somebody may widen for a legitimate reason.
		/// </para>
		/// <para>
		/// <b>Not the security ceiling.</b> That is
		/// the recorded window (<c>CharacterPositionHistory.MaximumRoundTripMilliseconds</c> at the
		/// server's tick rate), which is what actually bounds how far into the past a shot can reach;
		/// this constant sits above every honest claim (a 500&#160;ms round trip claims up to 23 ticks at
		/// 30&#160;Hz, 18 at 20&#160;Hz, 16 at 15&#160;Hz) and only stops an absurd claim reaching the
		/// history at all.
		/// </para>
		/// <para>
		/// <b>The gap between the two is deliberate and settled.</b> 500&#160;ms RTT is the worst case
		/// this game designs for, and the recording is sized to cover it at any tick rate; past that the
		/// history clamps to its oldest sample, which is the safe direction because it returns a pose
		/// that was actually recorded rather than falling through to a live one. Do not lower this
		/// constant to match the ring — a claim capped BELOW the recorded window would be the real
		/// defect. If the worst case moves, widen
		/// <c>CharacterPositionHistory.maximumRoundTripMilliseconds</c> on the prefab instead.
		/// </para>
		/// </remarks>
		public const uint MaximumCompensationTicks = 30;

		/// <summary>
		/// The one tick domain lag compensation works in: the server's own <see cref="NetworkLoopManager.Tick"/>.
		/// </summary>
		/// <remarks>
		/// Exists so the recording side and the rewinding side cannot drift apart. Every sample in
		/// <see cref="CharacterPositionHistory"/> is keyed by this, and every <see cref="RewindTarget"/> is measured back
		/// from it; expressing that as one function makes a mismatch impossible to introduce by editing one side. The history
		/// records after a tick's state flush, while <see cref="NetworkLoopManager.Tick"/> still names that tick, so the
		/// sample for tick N is the pose tick N's state carried: the one a client drawing tick N saw.
		/// </remarks>
		/// <param name="networkLoopManager">The server's network loop.</param>
		/// <returns>The current server tick, or <see cref="NetworkLoopManager.UnsetTick"/> when there is no loop.</returns>
		public static uint ServerTickDomain(NetworkLoopManager networkLoopManager)
		{
			return networkLoopManager != null ? networkLoopManager.Tick : NetworkLoopManager.UnsetTick;
		}

		/// <summary>The network loop <paramref name="caster"/> runs on, or null when it has none (not spawned).</summary>
		public static NetworkLoopManager NetworkLoopManagerOf(ICharacter caster)
		{
			if (caster is BaseCharacter character)
			{
				return character.NetworkLoopManager;
			}
			NetworkSystemObject nob = caster != null ? caster.NetworkObject : null;
			NetworkSystem system = nob != null ? nob.FirstSystem : null;
			return system != null && system.CoreManager != null ? system.CoreManager.NetworkLoopManager : null;
		}

		/// <summary>
		/// Test-only claim source, consulted before the owner/AI gates. Null in production —
		/// nothing in shipping code assigns it, and it must stay that way.
		/// </summary>
		/// <remarks>
		/// The gates below are correct for the live game: an ownerless or AI-driven caster has no
		/// late-rendering client, so nothing rewinds for it. But that also means a simulation
		/// harness (which drives casters server-side by construction) can never exercise the real
		/// rewind path. This hook lets the harness say "treat this caster as a client that claims
		/// this view offset" so <see cref="ResolveAnchor"/> and <c>CharacterPositionHistory</c>
		/// run for real, with synthetic 0–500ms claims. Internal, and visible only to
		/// the FishMMO.TestHarness assemblies via InternalsVisibleTo; delete alongside that folder.
		/// </remarks>
		internal static System.Func<ICharacter, (byte ticks, byte fraction)?> ClaimOverride;

		/// <summary>
		/// Resolves the tick <paramref name="caster"/>'s client was rendering its peers at.
		/// </summary>
		/// <param name="caster">The character whose view is being reconstructed.</param>
		/// <param name="networkLoopManager">The server's network loop.</param>
		/// <param name="target">The resolved past tick.</param>
		/// <returns>
		/// False when there is nothing to compensate — a server-driven character, an unowned one, or
		/// a connection whose tick bookkeeping is not yet established.
		/// </returns>
		public static bool TryResolve(ICharacter caster, NetworkLoopManager networkLoopManager, out RewindTarget target)
			=> TryResolve(caster, networkLoopManager, NetworkLoopManager.UnsetTick, out target);

		/// <summary>
		/// <see cref="TryResolve(ICharacter, NetworkLoopManager, out RewindTarget)"/> for a query that belongs to one of the
		/// caster's input ticks rather than to the input just run: an ability object's step (AbilityObject.StepInputTick).
		/// The view is the one the caster claimed with that input; until that input has been run, the latest claim moved on
		/// by the input ticks between them.
		/// </summary>
		public static bool TryResolve(ICharacter caster, NetworkLoopManager networkLoopManager, uint stepInputTick, out RewindTarget target)
			=> TryResolve(caster, networkLoopManager, stepInputTick, out target, NetworkLoopManager.UnsetTick);

		/// <summary>
		/// <see cref="TryResolve(ICharacter, NetworkLoopManager, uint, out RewindTarget)"/> for a moment that is already in
		/// the past: <paramref name="estimateAnchorTick"/> is the server tick the thing being checked happened on (a sweep a
		/// claim refers to). It only matters when the caster has no exact view claim and the rewind is counted back from an
		/// anchor: counted from NOW, the pose resolved was newer than the sweep by however long ago the sweep was.
		/// </summary>
		public static bool TryResolve(ICharacter caster, NetworkLoopManager networkLoopManager, uint stepInputTick, out RewindTarget target, uint estimateAnchorTick)
		{
			target = RewindTarget.None;

			if (caster == null || networkLoopManager == null)
			{
				return false;
			}

			NetworkSystemObject nob = caster.NetworkObject;
			if (nob == null)
			{
				return false;
			}
			// The character says whether its server started; only a stand-in for one (no component itself) asks its system.
			BaseCharacter character = caster as BaseCharacter;
			NetworkSystem system = nob.FirstSystem;
			if (character is not null ? !character.IsServerStarted : system == null || !system.IsStarted || !system.IsServerStarted)
			{
				return false;
			}

			if (ClaimOverride != null)
			{
				(byte ticks, byte fraction)? claim = ClaimOverride(caster);
				if (claim.HasValue)
				{
					uint overrideAnchor = ServerTickDomain(networkLoopManager);
					if (overrideAnchor == NetworkLoopManager.UnsetTick)
					{
						return false;
					}
					return ResolveAnchor(overrideAnchor, claim.Value.ticks, claim.Value.fraction, out target);
				}
			}

			if (caster.Owner == null)
			{
				// No controlling client means nothing rendered this character's view late.
				return false;
			}

			/* A server-driven character compensates nothing, and ownership alone does not identify
			 * one: a pet is owned by the connection that summoned it while a server-side brain
			 * writes its input. The owner check above lets monsters out because they are ownerless;
			 * this lets pets out for the real reason. Today a pet also carries no KCCPlayer, so
			 * nothing ever writes its ViewOffsetTicks and the zero check below would catch it — but
			 * that is a property of the current prefabs, not a rule, and rewinding an NPC's targets
			 * away from where its brain aimed is silent when it happens. */
			// The character says what it is; only a stand-in for one (no component itself) has to be looked up.
			if (character is not null ? character is NPC : nob.TryGetComponent(out NPC _))
			{
				return false;
			}

			/* The tick the CLIENT drew, not one derived server-side; see the remarks on this type. It is a claim, not a fact,
			 * so it is capped here and CharacterPositionHistory clamps anything outside its recorded window to its oldest
			 * sample. ALWAYS unwrapped against the server's own tick: the history is keyed by it. See ServerTickDomain. */
			uint anchorTick = ServerTickDomain(networkLoopManager);
			if (anchorTick == NetworkLoopManager.UnsetTick)
			{
				return false;
			}

			byte claimedTicks = (byte)SpectatorInterpolationTicks;
			byte claimedFraction = 0;
			CharacterPredictionController predictionController = character is not null ? character.PredictionController : nob.GetComponent<CharacterPredictionController>();
			if (predictionController != null)
			{
				/* The exact claim first: the server tick the client was drawing, low 16 bits. It already contains everything
				 * the estimate below has to add up (round trip, the client's playback delay, the wait on the server). */
				if (predictionController.CurrentViewTickFraction != 0)
				{
					ushort drawnWholeLow = predictionController.CurrentViewTickOffset;
					byte fraction = predictionController.CurrentViewTickFraction;
					if (stepInputTick != NetworkLoopManager.UnsetTick)
					{
						if (predictionController.TryGetViewClaim(stepInputTick, out ushort stepDrawnWholeLow, out byte stepFraction))
						{
							drawnWholeLow = stepDrawnWholeLow;
							fraction = stepFraction;
						}
						else
						{
							// That input has not been run: the latest claim, moved on by the input ticks between them.
							drawnWholeLow = unchecked((ushort)(drawnWholeLow + (stepInputTick - predictionController.CurrentViewInputTick)));
						}
					}
					return ResolveExactViewTick(anchorTick, drawnWholeLow, fraction, out target);
				}
				claimedTicks = predictionController.CurrentViewOffsetTicks;
				claimedFraction = predictionController.CurrentViewOffsetFraction;
			}

			return ResolveAnchor(estimateAnchorTick != NetworkLoopManager.UnsetTick ? estimateAnchorTick : anchorTick, claimedTicks, claimedFraction, out target);
		}

		/// <summary>
		/// Encodes the server tick a client draws its peers at for the wire: whole ticks as their low 16 bits, and the
		/// fraction as 1..255 for [0, 1) so that 0 can mean "none". The client half of <see cref="ResolveExactViewTick"/>.
		/// </summary>
		public static void EncodeViewTick(double drawnTick, out ushort wholeLow, out byte fraction)
		{
			double whole = System.Math.Floor(drawnTick);
			int code = 1 + (int)System.Math.Round((drawnTick - whole) * 254d);
			if (code > 255)
			{
				// A fraction that rounds up to a whole tick is the next whole tick.
				whole += 1d;
				code = 1;
			}
			wholeLow = unchecked((ushort)(long)whole);
			fraction = (byte)code;
		}

		/// <summary>
		/// The server half of the exact claim, as a pure function. The drawn tick carries only its low 16 bits, so it is
		/// unwrapped as the one nearest at or before <paramref name="anchorTick"/> (it is never 65536 ticks old). Capped like
		/// the estimate it replaces: never newer than the anchor, never further back than
		/// <see cref="MaximumCompensationTicks"/>.
		/// </summary>
		/// <param name="anchorTick">The server tick the query runs on (<see cref="ServerTickDomain"/>).</param>
		/// <param name="drawnWholeLow">The drawn server tick's whole ticks, low 16 bits.</param>
		/// <param name="fractionCode">The drawn tick's fraction, 1..255 for [0, 1).</param>
		/// <param name="target">The rewind target, or <see cref="RewindTarget.None"/>.</param>
		/// <returns>True when there is anything to compensate.</returns>
		internal static bool ResolveExactViewTick(uint anchorTick, ushort drawnWholeLow, byte fractionCode, out RewindTarget target)
		{
			target = RewindTarget.None;
			if (fractionCode == 0 || anchorTick == NetworkLoopManager.UnsetTick)
			{
				return false;
			}
			// How far before the anchor the drawn tick's low 16 bits land.
			uint behind = unchecked((ushort)((ushort)anchorTick - drawnWholeLow));
			if (behind >= 32768u)
			{
				// The unwrap landed in the second half: the claim is AHEAD of the anchor, not 30000 ticks behind it.
				return false;
			}
			float fraction = (fractionCode - 1) / 254f;

			// drawn = anchor - behind + fraction = (anchor - behind + 1) - (1 - fraction): RewindTarget counts its fraction back.
			uint cap = MaximumCompensationTicks;
			if (behind > cap + 1u)
			{
				behind = cap + 1u;
				fraction = 0f;
			}
			if (behind == 0u)
			{
				// At or after the anchor (a claim from the future): nothing to rewind.
				return false;
			}
			uint newerTick = anchorTick - behind + 1u;
			float back = fraction > 0f ? 1f - fraction : 0f;
			if (back <= 0f)
			{
				newerTick = anchorTick - behind;
			}
			if (newerTick >= anchorTick || newerTick == 0u)
			{
				return false;
			}
			target = new RewindTarget(newerTick, back);
			return true;
		}

		/// <summary>
		/// The whole server-side half of the rewind derivation, as a pure function.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Separated from <see cref="TryResolve(ICharacter, NetworkLoopManager, out RewindTarget)"/> so the arithmetic can be
		/// exercised directly against production rather than re-implemented in a test. <c>TryResolve</c> supplies the inputs
		/// from the live object and adds nothing of its own.
		/// </para>
		/// <para>
		/// <paramref name="claimedTicks"/>/<paramref name="claimedFraction"/> are the client's measured full round trip plus
		/// its interpolation buffer, capped at <see cref="MaximumCompensationTicks"/> because it is a claim rather than a
		/// fact; <paramref name="anchorTick"/> is the SERVER's tick.
		/// </para>
		/// </remarks>
		/// <param name="anchorTick">The server tick the input is run on.</param>
		/// <param name="claimedTicks">Whole ticks of view offset the client claimed.</param>
		/// <param name="claimedFraction">Sub-tick remainder of that claim, in 1/256ths of a tick.</param>
		/// <param name="target">The resolved rewind target, or <see cref="RewindTarget.None"/>.</param>
		/// <returns>True when there is anything to compensate.</returns>
		internal static bool ResolveAnchor(uint anchorTick, byte claimedTicks, byte claimedFraction, out RewindTarget target)
		{
			target = RewindTarget.None;

			uint wholeTicks = claimedTicks > MaximumCompensationTicks ? MaximumCompensationTicks : claimedTicks;
			float fraction = claimedFraction / 256f;

			if (wholeTicks == 0u && fraction <= 0f)
			{
				return false;
			}
			if (wholeTicks >= anchorTick)
			{
				return false;
			}

			target = new RewindTarget(anchorTick - wholeTicks, fraction);
			return true;
		}

		/// <summary>
		/// The whole client-side half of the derivation: how far behind server-present this client's
		/// rendered view of its peers will be BY THE TIME THE SERVER RUNS the input it is producing.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The FULL round trip plus the interpolation buffer, split into whole ticks and a 1/256
		/// tick remainder. Both halves of the trip are in play and they are different halves: the
		/// state being looked at left the server one way trip ago and is rendered
		/// <see cref="SpectatorInterpolationTicks"/> behind even that, and the input built from
		/// that view takes another one way trip to reach the server.
		/// </para>
		/// <para>
		/// Lives here rather than on <c>KCCPlayer</c> so both halves of the loop sit in one file and
		/// can be composed in a test without a live loop. <c>KCCPlayer</c> supplies
		/// the two measurements and adds nothing of its own.
		/// </para>
		/// </remarks>
		/// <param name="roundTripMilliseconds">The server connection's <c>Connection.RoundTripTimeMilliseconds</c>.</param>
		/// <param name="tickDelta">The loop's tick interval, in seconds (<c>NetworkLoopManagerExtensions.TickDelta</c>).</param>
		/// <param name="wholeTicks">Whole ticks of view offset.</param>
		/// <param name="fraction">Sub-tick remainder, in 1/256ths of a tick.</param>
		public static void ResolveViewOffset(double roundTripMilliseconds, double tickDelta,
			out byte wholeTicks, out byte fraction)
		{
			wholeTicks = (byte)SpectatorInterpolationTicks;
			fraction = 0;

			if (tickDelta <= 0d)
			{
				return;
			}

			/* The round trip is milliseconds, and BOTH halves of it are in play. Kept as a REAL
			 * number rather than rounded up to a whole tick: the fractional part is carried in its
			 * own byte, because the interpolated view this is describing does not sit on a tick
			 * boundary either. */
			double roundTripSeconds = roundTripMilliseconds / 1000d;
			double ticks = (roundTripSeconds / tickDelta) + SpectatorInterpolationTicks;

			if (ticks < 0d)
			{
				ticks = 0d;
			}
			if (ticks > byte.MaxValue)
			{
				ticks = byte.MaxValue;
			}

			double whole = System.Math.Floor(ticks);
			wholeTicks = (byte)whole;

			// 1/256 of a tick is 0.13 ms at tick rate 30 — far finer than the estimate feeding it.
			int scaled = (int)System.Math.Round((ticks - whole) * 256d);
			fraction = (byte)(scaled < 0 ? 0 : scaled > 255 ? 255 : scaled);
		}

		/* TryResolveClamped was removed, and stays removed — but not for the reason first given.
		 *
		 * It was deleted as contradicting a security stance the history was thought to enforce by
		 * REFUSING out-of-window ticks. That stance did not survive examination: the most rewind a
		 * claim can buy is the recorded window either way, and the way to buy it is to claim a value
		 * just inside that window, which refusal always accepted. Refusing only rejected claims that
		 * overshot — which buy strictly less — so it penalised honest high-latency clients and
		 * nobody else. The clamp now lives in CharacterPositionHistory.TryResolve itself, which is
		 * the one place that knows the window, rather than in a second entry point callers could
		 * pick between. */
	}
}
