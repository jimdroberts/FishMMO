using FishNet.Connection;
using FishNet.Managing.Timing;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the players' schedule (<see cref="PlayerTickSchedule"/>) reads and calls on a player when it walks them from its
	/// own rows (<see cref="PlayerWalk.Rows"/>): the pre-tick's answer worked out from the schedule's row, direct entry points
	/// for each phase, and whether a phase has anything to do for this player.
	/// </summary>
	public partial class CharacterPredictionController
	{
		/// <summary>
		/// The owner's replicate tick as the pre-tick reads it: true with the tick when the owner is a live connection whose
		/// replicate tick is known. Shared by the player's own pre-tick and the schedule's rows, so both ask the same thing.
		/// </summary>
		internal static bool TryOwnerReplicateTick(NetworkConnection owner, TimeManager timeManager, out uint tick)
		{
			if (owner.IsValid && !owner.ReplicateTick.IsUnset)
			{
				tick = owner.ReplicateTick.Value(timeManager);
				if (tick != TimeManager.UNSET_TICK)
				{
					return true;
				}
			}
			tick = TimeManager.UNSET_TICK;
			return false;
		}

		/// <summary>The tick after <paramref name="previous"/>, or unset when that is unset: the pre-tick's last resort.</summary>
		internal static uint NextReplicateTick(uint previous)
		{
			return previous != TimeManager.UNSET_TICK ? unchecked(previous + 1u) : TimeManager.UNSET_TICK;
		}

		/// <summary>
		/// The pending replicate tick a player's pre-tick works out on a dedicated server, from what the schedule keeps of it:
		/// its owner and the server's tick. The same answer as <see cref="ResolvePendingReplicateTick"/> there, except that
		/// false says the answer is <see cref="NextReplicateTick"/> of the player's previous replicate tick, which only the
		/// player holds.
		/// </summary>
		/// <remarks>
		/// <para>
		/// On a dedicated server a player's object is never the server's own client's, so <c>IsOwner</c> is false, and it is
		/// server-initialised for as long as it is in the schedule; it is not server-driven (an NPC steps from its own schedule).
		/// <c>IsController</c> (<c>IsOwner || (IsServerInitialized &amp;&amp; !Owner.IsValid)</c>) is then exactly "the owner is not a
		/// live connection", and the rest of the rule reads only the owner and, last, the previous replicate tick.
		/// </para>
		/// <para>
		/// The usual answer (a live owner whose replicate tick is known) is found without the player, so the schedule's pre-tick
		/// does not reach the player before it writes the answer.
		/// </para>
		/// </remarks>
		internal static bool TryResolveServerPlayerPendingTick(NetworkConnection owner, TimeManager timeManager, uint localTick, out uint pending)
		{
			if (!owner.IsValid)
			{
				pending = localTick;
				return true;
			}
			return TryOwnerReplicateTick(owner, timeManager, out pending);
		}

		/// <summary>
		/// Writes what the pre-tick writes (<see cref="TimeManager_OnPreTick"/>), the pending tick worked out by the schedule
		/// (<see cref="TryResolveServerPlayerPendingTick"/>).
		/// </summary>
		internal void ApplyScheduledPreTick(uint localTick, uint pending)
		{
			CurrentLocalTickSnapshot = localTick;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			PendingReplicateTickSnapshot = pending;
		}

		/// <summary>The owner the schedule keeps for this player (<see cref="PlayerTickSchedule.NoteOwner"/>).</summary>
		internal NetworkConnection ScheduleOwner => base.Owner;

		/// <summary>True while a tick of this player holds its motor back for the batch: its finishing pass has work.</summary>
		internal bool HasHeldMotor => deferredController >= 0;

		/// <inheritdoc cref="IPlayerStepped.HasTickToFinish"/>
		bool IPlayerStepped.HasTickToFinish => deferredController >= 0;

		/// <inheritdoc cref="IPlayerStepped.HasTickToResume"/>
		bool IPlayerStepped.HasTickToResume => resumePending;

		/// <summary>
		/// The <see cref="PlayerStep"/> the held tick was marked on (<see cref="NoteBatchedStep"/>), and its store's
		/// <see cref="FishMMO.Core.ComponentStore{T}.StructureVersion"/> then: the same step for as long as that does not change.
		/// </summary>
		/// <remarks>
		/// The store changes shape whenever a step is added or removed (an entity made or destroyed: a character's link only
		/// moves to another entity by destroying the one it had), so while the version holds the position still names this
		/// character's step. Clearing the mark then needs neither the character's link nor the store's index.
		/// </remarks>
		private FishMMO.Core.ComponentStore<FishMMO.Core.PlayerStep> rememberedStepStore;
		private int rememberedStepIndex;
		private int rememberedStepVersion;

		/// <summary>Keeps the step just found, for the clear at the end of the held tick (rows on or checked).</summary>
		private void RememberPlayerStep(FishMMO.Core.ComponentStore<FishMMO.Core.PlayerStep> store, int index)
		{
			if (PlayerWalk.Rows == PlayerTickRowsMode.Off)
			{
				rememberedStepStore = null;
				return;
			}
			rememberedStepStore = store;
			rememberedStepIndex = index;
			rememberedStepVersion = store.StructureVersion;
		}

		/// <summary>
		/// The step remembered at the mark, once, when the rows are on and its store has kept its shape. Checked: the step is
		/// looked up as before, compared with the remembered one, and false is returned so the lookup's answer is used.
		/// </summary>
		private bool TryRememberedPlayerStep(out FishMMO.Core.ComponentStore<FishMMO.Core.PlayerStep> store, out int index)
		{
			store = rememberedStepStore;
			index = rememberedStepIndex;
			rememberedStepStore = null;
			if (store is null)
			{
				return false;
			}
			bool kept = store.StructureVersion == rememberedStepVersion;
			if (PlayerWalk.Rows == PlayerTickRowsMode.Check)
			{
				bool found = TryGetPlayerStep(out FishMMO.Core.ComponentStore<FishMMO.Core.PlayerStep> looked, out int lookedIndex);
				PlayerWalk.RowsChecked++;
				if (kept && (!found || !ReferenceEquals(looked, store) || lookedIndex != index))
				{
					PlayerWalk.RowsDisagreed++;
				}
				return false;
			}
			return kept && PlayerWalk.Rows == PlayerTickRowsMode.On;
		}

		/// <summary>The schedule's direct calls, one per phase: the same work as the <see cref="IPlayerStepped"/> methods.</summary>
		internal void StepScheduledPreTick() => TimeManager_OnPreTick();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledTick() => TickCharacter();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledFinish() => FinishHeldTick();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledResume() => ResumeHeldTick();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledSend() => SendHeldReconcile();
	}
}
