using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// Converts a prediction replicate's tick into the tick the weather timeline is evaluated at.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Two clocks, and they are not the same one.</b> The weather timeline is anchored in the
	/// server's tick (<see cref="NetworkLoopManager.Tick"/> on the server): <see cref="WeatherTimeline.WorldSecondsAt"/>
	/// measures from <c>WorldSecondsTick</c>, which the scene server stamps from its own
	/// <see cref="NetworkLoopManager.Tick"/> and broadcasts. A replicate's <c>input.GetTick()</c>, however, is the
	/// OWNING CLIENT's own tick — a counter of its own loop — so on the server the two differ by an
	/// arbitrary per-connection constant. Feeding an input tick straight to the weather would read the
	/// forecast for some other hour entirely, and would read a DIFFERENT wrong hour on the client than
	/// on the server, so the reconcile would fight the prediction for ever.
	/// </para>
	/// <para>
	/// <b>The mapping.</b> The character's <see cref="CharacterPredictionController"/> records the
	/// pairing of its last replayed step: <c>ClientStateTick</c> is that step's client tick and
	/// <c>ServerStateTick</c> the server tick it was paired with. The difference between them is
	/// the constant, so
	/// </para>
	/// <code>weatherTick = ServerStateTick + (inputTick − ClientStateTick)</code>
	/// <para>
	/// and this one line is correct both live and in replay. The pairing stays standing between
	/// replays (it is recorded on every replayed step and cleared only when the character stops), so
	/// live prediction and replay read the same numbers. In replay it is provably so: the replayed
	/// steps walk the client and server ticks forward together, so for the replicate being replayed at
	/// client tick <c>t</c> the server's tick is exactly what the formula returns. That identity is
	/// what <see cref="ReplayAgrees"/> asserts, and what the closed-loop tests pin.
	/// </para>
	/// <para>
	/// <b>On the server the input tick is not used at all.</b> The server IS the authority on when
	/// "now" is; its own <see cref="NetworkLoopManager.Tick"/> is the weather's tick, and the client's counter is
	/// only a label for matching inputs to reconciles.
	/// </para>
	/// <para>
	/// Pure arithmetic on purpose: everything here takes plain numbers, so the whole mapping can be
	/// tested without a network, a connection or a running scene.
	/// </para>
	/// </remarks>
	public static class WeatherExposureTick
	{
		/// <summary>Nucleus's "no tick" sentinel, repeated so callers need not reference NetworkLoopManager.</summary>
		public const uint Unset = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// The synchronised tick to evaluate the weather at for one replicate step.
		/// </summary>
		/// <param name="isServer">True when this peer is the server, which owns the clock.</param>
		/// <param name="serverTick">The server's own <see cref="NetworkLoopManager.Tick"/>. Used only when <paramref name="isServer"/>.</param>
		/// <param name="clientSyncTick">
		/// The client's best estimate of the server's tick (the controller's <c>CurrentRemoteTick</c>), used only before
		/// a first reconcile has established the pairing.
		/// </param>
		/// <param name="clientStateTick">The last replayed step's client tick (<see cref="ReconcilePairing"/>), or <see cref="Unset"/>.</param>
		/// <param name="serverStateTick">The last replayed step's server tick (<see cref="ReconcilePairing"/>), or <see cref="Unset"/>.</param>
		/// <param name="inputTick">The replicate's own tick, in the owning client's domain.</param>
		/// <returns>
		/// A tick in the weather timeline's (server) domain. Zero is a real answer — it is the
		/// first tick of the timeline, which is where a mapping that would fall below it is clamped —
		/// and is also what <see cref="Unset"/> happens to be, since Nucleus's sentinel is literally
		/// zero. Nothing downstream needs to tell the two apart: both mean "read the oldest weather".
		/// </returns>
		public static uint Resolve(
			bool isServer,
			uint serverTick,
			uint clientSyncTick,
			uint clientStateTick,
			uint serverStateTick,
			uint inputTick)
		{
			if (isServer)
			{
				// The server's replicate runs during its own tick; the queued input's label is the
				// owner's counter and means nothing here.
				return serverTick == Unset ? 0u : serverTick;
			}

			// No reconcile yet (the first seconds after spawn), or a replicate with no real input:
			// the client's own synchronised estimate is the best available answer, and it is the
			// same quantity the server will be using.
			if (clientStateTick == Unset || serverStateTick == Unset || inputTick == Unset)
			{
				return clientSyncTick == Unset ? 0u : clientSyncTick;
			}

			/* The pairing, extrapolated.
			 *
			 * The difference is taken in WRAPPED 32-bit arithmetic and then read as signed, which is
			 * the standard way to difference sequence numbers and is not the same as subtracting two
			 * longs. It has to be, for two reasons. An input tick may be either side of the
			 * reconciled one — behind it while replaying, ahead of it while predicting forward — so
			 * the result must be able to go negative. And a counter that has wrapped past
			 * uint.MaxValue is only a few ticks after one that has not, yet a plain subtraction of
			 * the two calls it four billion ticks BEFORE: at thirty ticks a second that is a reading
			 * of the weather four years out, or, once clamped, of the world's first moment. Wrapped,
			 * the same subtraction gives the few ticks it really is. */
			int elapsed = unchecked((int)(inputTick - clientStateTick));
			long mapped = (long)serverStateTick + elapsed;
			return mapped <= 0L ? 0u : (uint)mapped;
		}

		/// <summary>
		/// <see cref="Resolve(bool, uint, uint, uint, uint, uint)"/> for a predicted character, reading the clocks off its own
		/// loop and prediction controller. Every predicted thing that reads the weather goes through this, so there is one
		/// place the two tick domains are reconciled and one place to get it wrong.
		/// </summary>
		/// <param name="character">The character being replicated.</param>
		/// <param name="inputTick">The replicate's own tick, in the owning client's domain.</param>
		/// <remarks>
		/// Reference checks, not the engine's destroyed-object check: the character is the caller itself (or a part's host),
		/// and its loop is the one whose tick is running. Characters ask several times a tick (movement, exposure), and
		/// the engine check cost a call each time.
		/// </remarks>
		public static uint Resolve(BaseCharacter character, uint inputTick)
		{
			if (character is null)
			{
				return 0u;
			}

			return Resolve(character, character.NetworkLoopManager, character.IsServerStarted, inputTick);
		}

		/// <summary>
		/// <see cref="Resolve(BaseCharacter, uint)"/> with the character's loop and role already read: for a caller that
		/// reads them anyway, or that resolves several times in one tick. The same answer whenever
		/// <paramref name="networkLoopManager"/> is the character's <see cref="BaseCharacter.NetworkLoopManager"/> and
		/// <paramref name="isServer"/> its <see cref="BaseCharacter.IsServerStarted"/>.
		/// </summary>
		/// <remarks>
		/// The same arithmetic as <c>KCCPlayer.ResolveWaterTick</c>: the server's own tick on the server, and on a client the
		/// controller's reconcile pairing (<see cref="ReconcilePairing"/>), with its <c>CurrentRemoteTick</c> as the estimate
		/// before the first pairing.
		/// </remarks>
		/// <param name="character">The character being replicated; read only off the server, for the reconcile pairing.</param>
		/// <param name="networkLoopManager">The character's loop, or null.</param>
		/// <param name="isServer">The character's <see cref="BaseCharacter.IsServerStarted"/>.</param>
		/// <param name="inputTick">The replicate's own tick, in the owning client's domain.</param>
		public static uint Resolve(BaseCharacter character, NetworkLoopManager networkLoopManager, bool isServer, uint inputTick)
		{
			uint serverTick = networkLoopManager is not null ? networkLoopManager.Tick : Unset;
			uint clientSyncTick = Unset;
			uint clientStateTick = Unset;
			uint serverStateTick = Unset;

			if (!isServer && character is not null)
			{
				CharacterPredictionController controller = character.PredictionController;
				if (controller is not null)
				{
					// The server tick of the state last applied: the client's estimate before a first pairing.
					clientSyncTick = controller.CurrentRemoteTick;
					ReconcilePairing.Get(controller, out clientStateTick, out serverStateTick);
				}
			}

			return Resolve(isServer, serverTick, clientSyncTick, clientStateTick, serverStateTick, inputTick);
		}

		/// <summary>
		/// What <see cref="Resolve(bool, uint, uint, uint, uint, uint)"/> must return while replaying, from the replayed
		/// step's own server tick. Equal to the formula by construction — see the remarks on this class —
		/// so it exists to be asserted against rather than to be used in its place.
		/// </summary>
		/// <remarks>
		/// Not used by the controller. Taking the replay counter directly would work, but it is only
		/// valid inside a replay, so the controller would need two code paths where one will do —
		/// and a second path is a second thing to get wrong.
		/// </remarks>
		public static uint FromReplayCounters(uint serverReplayTick) => serverReplayTick;

		/// <summary>
		/// True when the formula and the replayed step's server tick agree for one replayed step. The
		/// closed-loop check, in one place, for tests and for a debug assertion.
		/// </summary>
		public static bool ReplayAgrees(
			uint clientStateTick,
			uint serverStateTick,
			uint clientReplayTick,
			uint serverReplayTick)
		{
			if (clientStateTick == Unset || serverStateTick == Unset ||
				clientReplayTick == Unset || serverReplayTick == Unset)
			{
				return true;
			}

			uint predicted = Resolve(false, Unset, Unset, clientStateTick, serverStateTick, clientReplayTick);
			return predicted == serverReplayTick;
		}

		/// <summary>
		/// The (client, server) tick pairing of the last replayed step, off a <see cref="CharacterPredictionController"/>.
		/// </summary>
		/// <remarks>
		/// The controller records the pairing on every replayed step and keeps it standing until the next, so the live tick
		/// maps through the same offset the replay used; it is cleared when the character stops, whose next start counts
		/// from a new loop. Nothing is tracked here. Client only: the server never asks.
		/// </remarks>
		internal static class ReconcilePairing
		{
			/// <summary>The pairing to map a client input tick through, or <see cref="Unset"/> twice.</summary>
			/// <param name="controller">The local player's prediction controller, or null.</param>
			/// <param name="clientStateTick">The last replayed step's client tick, or <see cref="Unset"/>.</param>
			/// <param name="serverStateTick">The server tick that step was paired with, or <see cref="Unset"/>.</param>
			public static void Get(CharacterPredictionController controller, out uint clientStateTick, out uint serverStateTick)
			{
				if (controller is null)
				{
					clientStateTick = Unset;
					serverStateTick = Unset;
					return;
				}
				clientStateTick = controller.ClientStateTick;
				serverStateTick = controller.ServerStateTick;
			}
		}
	}
}
