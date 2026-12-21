using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the players' schedule (<see cref="PlayerTickSchedule"/>) reads and calls on a player when it walks them from its
	/// own rows (<see cref="PlayerWalk.Rows"/>): the pre-tick's answer worked out from the player's last replicate tick, direct
	/// entry points for each phase, and whether a phase has anything to do for this player.
	/// </summary>
	public partial class CharacterPredictionController
	{
		/// <summary>
		/// The tick after <paramref name="previous"/>, or unset when that is unset: the pending replicate tick of a player a
		/// remote client drives, whose tick is only known at its step (<see cref="SimulationContext.RemoteTick"/>).
		/// </summary>
		internal static uint NextReplicateTick(uint previous)
		{
			return previous != NetworkLoopManager.UnsetTick ? unchecked(previous + 1u) : NetworkLoopManager.UnsetTick;
		}

		/// <summary>
		/// Writes what the pre-tick writes (<see cref="PreTick"/>), with the pending tick worked out by the schedule
		/// (<see cref="NextReplicateTick"/> of this player's last replicate tick: on a dedicated server every player is driven
		/// by a remote client, or by none, whose step then runs on the server's own tick).
		/// </summary>
		internal void ApplyScheduledPreTick(uint localTick, uint pending)
		{
			CurrentLocalTickSnapshot = localTick;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			PendingReplicateTickSnapshot = pending;
		}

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
		internal void StepScheduledPreTick() => PreTick();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledFinish() => FinishHeldTick();

		/// <inheritdoc cref="StepScheduledPreTick"/>
		internal void StepScheduledResume() => ResumeHeldTick();
	}
}
