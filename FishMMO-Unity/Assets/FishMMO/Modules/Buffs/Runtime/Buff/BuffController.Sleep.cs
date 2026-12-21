using FishMMO.Core;
using Nucleus.Managers.NetworkLoop;
using BuffDue = FishMMO.Buffs.BuffDue;
using BuffDueRules = FishMMO.Buffs.BuffDueRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// The batched server step (<see cref="IPlayerStateStaged"/>): a quiet tick handed off with a few reads
	/// (<see cref="HandOffToStage"/>), and the sleep that skips the controller altogether (<see cref="PlayerStateWake"/>) until
	/// a buff comes due or something changes the buffs.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Sleep.</b> At the end of each server tick (<see cref="OnServerTick"/>, after the player-state stage has proved the
	/// timers a batched step wrote), a controller whose proof covers the next tick, with every buff already holding a live
	/// server step's bookkeeping, sleeps until the first tick the proof does not cover (<see cref="TrySleep"/>). The prediction
	/// controller then does not call it on batched steps before that tick. Each tick it skips is a tick whose step would have
	/// written nothing (no buff due, bookkeeping in place, no listener, no announcement owed), except the replicate tick it
	/// latches, which <see cref="CatchUpSleptTicks"/> brings up to the player's last batched tick whenever it is read.
	/// </para>
	/// <para>
	/// <b>Wake.</b> Every change to the buffs wakes it: each rise of the change count (<see cref="NoteSetChanged"/>,
	/// <see cref="NoteBuffChanged"/>: adds, removals, renewals, stacks that move timers, ticks, expiries, the dictionary handed
	/// out, any held buff's timers written from anywhere), and every mutation entry point besides (applies, removals, the
	/// reconcile restore, the spawn payload, a reset, a charge spent). Only a batched step sleeps: a client, a replay, an NPC,
	/// a host's own player and every step that was not batched call the controller as before.
	/// </para>
	/// </remarks>
	public partial class BuffController : IPlayerStateStaged
	{
		/// <summary>This controller's sleep handle on the batched player step (<see cref="PlayerStateWake"/>).</summary>
		private PlayerStateWake stageWake;

		/// <summary>True from <see cref="TrySleep"/> until the controller is woken or called again.</summary>
		private bool sleeping;

		/// <summary>
		/// True from <see cref="TrySleep"/> until the controller is called again: <see cref="lastReplicateTick"/> may be behind
		/// the batched steps it was not called for (<see cref="CatchUpSleptTicks"/>).
		/// </summary>
		private bool slept;

		/// <summary>The replicate tick of a batched step this controller declined to hand off, for its <see cref="OnReplicate"/>.</summary>
		private uint declinedHandOffTick;

		/// <summary>True between a declined hand-off and the <see cref="OnReplicate"/> that runs the step.</summary>
		private bool handOffDeclined;

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			stageWake = wake;
			sleeping = false;
		}

		/// <summary>True while the controller sleeps through batched steps (<see cref="TrySleep"/>). For tests and diagnostics.</summary>
		internal bool IsSleeping => sleeping;

		/// <summary>Calls the controller on the next batched step: something changed what its step would do.</summary>
		private void WakeStage()
		{
			sleeping = false;
			stageWake?.Wake();
		}

		/// <summary>
		/// A batched server step (<see cref="CharacterPredictionController"/>, order 85, before the player-state stage): true,
		/// and <see cref="OnReplicate"/> is not called, only when the tick is quiet for this character; then this is everything
		/// <see cref="OnReplicate"/> would have done.
		/// </summary>
		/// <remarks>
		/// <para>
		/// On a live server step whose tick is quiet, <see cref="OnReplicate"/> latches the replicate tick, notes the first
		/// replicate, announces a correction's changes (none are pending on a server: only the owner defers them), skips the
		/// attribute suppression (a replay's), runs <see cref="Tick"/>, which on a quiet tick is <see cref="IsQuietTick"/>, and
		/// skips the owner's local strip refresh (a client's). This does the same in the same place in the tick, with the
		/// same <see cref="IsQuietTick"/>.
		/// </para>
		/// <para>
		/// False (and <see cref="OnReplicate"/> runs as before) before the first replicate (it translates buffs added before
		/// it), when announcements are pending, inside a replay, and whenever anything is due; that step then writes the
		/// buffs' timers for the stage to prove (<see cref="WriteTimersForStage"/>).
		/// </para>
		/// </remarks>
		public bool HandOffToStage(uint tick, bool created)
		{
			// Called: whatever it slept through ends here, and the tick latched below is this one.
			sleeping = false;
			slept = false;
			if (lastReplicateTick == NetworkLoopManager.UnsetTick || tick == NetworkLoopManager.UnsetTick ||
				isReplayingTick || announcementsPending || !IsQuietTick(tick))
			{
				declinedHandOffTick = tick;
				handOffDeclined = true;
				return false;
			}
			lastReplicateTick = tick;
			hasSeenFirstReplicate = true;
			return true;
		}

		/// <summary>
		/// Puts the controller to sleep on batched steps when its proof covers the tick after its last step and every buff
		/// already holds a live server step's bookkeeping: it is not called again before the first tick the proof does not
		/// cover (forever, when no buff has a timer), unless something wakes it. Main thread, once a server tick
		/// (<see cref="OnServerTick"/>), after the player-state stage.
		/// </summary>
		/// <remarks>
		/// Only for a player (its entity has a <c>PlayerStep</c>; an NPC steps from its own schedule) with a sleep handle, past
		/// its first replicate, with no one listening to the per-tick event and nothing to announce: the step it would skip
		/// must be one whose quiet path writes nothing but the replicate tick.
		/// </remarks>
		internal void TrySleep()
		{
			if (sleeping || stageWake is null || announcementsPending || isReplayingTick ||
				FishMMO.Shared.Core.IBuffController.OnBuffTick != null)
			{
				return;
			}
			if (!TryLink(out World _, out Entity _) || !dueLinkSteps)
			{
				return;
			}
			CatchUpSleptTicks();
			uint last = lastReplicateTick;
			if (last == NetworkLoopManager.UnsetTick || !hasSeenFirstReplicate ||
				preReplicatePayloadReferenceTick != NetworkLoopManager.UnsetTick)
			{
				return;
			}
			ref BuffDue due = ref Due;
			uint next = unchecked(last + 1u);
			if (!BuffDueRules.IsQuiet(in due, DueVersion, buffs.Count, next) ||
				!BuffDueRules.IsSettled(in due, BuffDueRules.Step(false, IsAuthoritativePeer), tickDelta))
			{
				return;
			}
			uint until = PlayerStateWake.NoDueTick;
			if (BuffDueRules.TryGetWakeTick(in due, out uint wakeTick))
			{
				if (wakeTick == PlayerStateWake.Awake || wakeTick == next)
				{
					// Due on the very next step (or the tick that means "awake"): nothing to skip.
					return;
				}
				// The tick that means "until woken" is woken one tick early instead: an early call is always exact.
				until = wakeTick == PlayerStateWake.NoDueTick ? unchecked(wakeTick - 1u) : wakeTick;
			}
			stageWake.SleepUntil(until);
			sleeping = true;
			slept = true;
		}

		/// <summary>
		/// Brings <see cref="lastReplicateTick"/> up to the player's last batched step after a sleep: the tick each skipped
		/// step's quiet path would have latched. Nothing else a skipped step writes is left undone (the proof said so).
		/// </summary>
		/// <remarks>
		/// The player's <c>PlayerStep</c> is marked before its controllers run, so inside a batched step this already reads
		/// that step's tick while the controller's own turn may still be ahead; every reader in that window takes the
		/// prediction controller's replicate snapshot first (<see cref="ResolveAuthoritativeTick"/>), which holds the same tick.
		/// </remarks>
		private void CatchUpSleptTicks()
		{
			// No test for an unset tick: it was set when the sleep began, and is 0 again only as the counter passes 0.
			if (!slept || !TryGetLastBatchedTick(out uint batchedTick))
			{
				return;
			}
			if ((int)(batchedTick - lastReplicateTick) > 0)
			{
				lastReplicateTick = batchedTick;
			}
		}

		/// <summary>The replicate tick of the player's newest batched step, when it has had one.</summary>
		private bool TryGetLastBatchedTick(out uint tick)
		{
			if (dueLinkSteps && TryLink(out World world, out Entity entity))
			{
				ComponentStore<PlayerStep> steps = world.Store<PlayerStep>();
				if (steps.TryGetIndex(entity, out int index))
				{
					ref PlayerStep step = ref steps.At(index);
					if (step.HasBatchedTick != 0)
					{
						tick = step.LastBatchedTick;
						return true;
					}
				}
			}
			tick = NetworkLoopManager.UnsetTick;
			return false;
		}
	}
}
