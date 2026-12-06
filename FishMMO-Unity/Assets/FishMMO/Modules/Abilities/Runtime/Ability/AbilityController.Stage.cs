using FishMMO.Core;
using AbilityActivation = FishMMO.Abilities.AbilityActivation;
using AbilityActivationRules = FishMMO.Abilities.AbilityActivationRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// The ability controller on the server's batched player step: it sleeps (<see cref="PlayerStateWake"/>) while nothing is
	/// being cast and nothing is waiting to be reported, and publishes its activation state to the character's Core entity.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>When it sleeps.</b> After a batched step whose replicate left the activation quiet
	/// (<see cref="AbilityActivationRules.IsQuietUntilInput"/>): no cast, no denial or no-spawn report waiting for or riding
	/// the reconciles, no count of ticks without input running. In that state the replicate of a tick whose input asks for
	/// nothing (no activation flag besides <c>IsActualData</c>, no queued ability, no hit claim) changes nothing any later
	/// read sees, so the prediction controller need not call it at all until an input asks for something
	/// (<see cref="PlayerStateInputWake.Activation"/>, <see cref="PlayerStateInputWake.HitClaim"/>).
	/// </para>
	/// <para>
	/// <b>What it wakes on besides input.</b> Every change made from outside the replicate (<see cref="NoteActivationChanged"/>):
	/// a cancel, an interrupt, a reset, a reconcile, a spawn payload, a cast or consumable queued by the server. On a server
	/// a player's cast only starts in its replicate, so none of these can start one while it sleeps; they wake it anyway, so
	/// the proof is taken again on the next step rather than trusted across the change.
	/// </para>
	/// <para>
	/// <b>Bookkeeping after a sleep.</b> The ticks it slept through were each a tick its quiet path would have run, and the
	/// only thing that path writes is whether the tick had input (<c>serverTickWasBlank</c>), which nothing reads while no
	/// report is pending (<see cref="AdvanceReconcileReports"/>), and which the first step after waking writes before the
	/// reconcile reads it. The owner's predicted history is never kept on a server.
	/// </para>
	/// </remarks>
	public partial class AbilityController : IPlayerStateStaged
	{
		/// <summary>This controller's sleep handle on the batched player step; null until the prediction controller binds it.</summary>
		private PlayerStateWake stageWake;

		/// <summary>The replicate tick the last <see cref="HandOffToStage"/> was asked for, and whether its step is still to run.</summary>
		private uint stageTick;
		private bool stagePending;

		/// <summary>The entity whose <see cref="AbilityActivation"/> was last found, and its store, so publishing skips the character.</summary>
		private EntityLink activationLink;
		private ComponentStore<AbilityActivation> activationStore;

		/// <summary>The inputs that wake a sleeping ability controller.</summary>
		internal const PlayerStateInputWake WakesOn = PlayerStateInputWake.Activation | PlayerStateInputWake.HitClaim;

		/// <summary>True while the controller sleeps on the batched step (tests).</summary>
		internal bool IsAsleepOnStage => stageWake is not null && stageWake.IsAsleep;

		/// <summary>A copy of the activation state (tests).</summary>
		internal AbilityActivation ActivationState => activation;

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			stageWake = wake;
			stagePending = false;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Nothing of a cast is stepped by the stage: the step runs through <see cref="OnReplicate"/> as before. This only
		/// notes that the step about to run is a batched one, so the replicate may put the controller to sleep after it.
		/// </remarks>
		public bool HandOffToStage(uint tick, bool created)
		{
			stageTick = tick;
			stagePending = true;
			return false;
		}

		/// <summary>
		/// After a replicate: on a batched step that left the activation quiet, sleeps until an input asks for something;
		/// otherwise stays awake. Every other replicate (a client's, a replay, a step that was not batched) wakes it, so a
		/// step the prediction controller ran outside the batch cannot leave it asleep over a change it made.
		/// </summary>
		internal void SettleStageSleep(uint tick)
		{
			bool batched = stagePending && tick == stageTick;
			stagePending = false;
			if (stageWake is null)
			{
				return;
			}
			if (batched && AbilityActivationRules.IsQuietUntilInput(in activation))
			{
				stageWake.SleepUntil(PlayerStateWake.NoDueTick, WakesOn);
			}
			else
			{
				stageWake.Wake();
			}
			if (batched)
			{
				PublishActivation();
			}
		}

		/// <summary>
		/// Something outside the replicate changed (or may have changed) the activation: wakes the controller for the next
		/// batched step and, on the server, publishes the state.
		/// </summary>
		internal void NoteActivationChanged()
		{
			stageWake?.Wake();
			if (IsServerStartedOnTick)
			{
				PublishActivation();
			}
		}

		/// <summary>Copies the activation state onto the character's Core entity, when it has one. Main thread.</summary>
		private void PublishActivation()
		{
			ComponentStore<AbilityActivation> store = activationStore;
			if (store is not null && activationLink.World.IsAlive(activationLink.Entity) &&
				store.TryGetIndex(activationLink.Entity, out int index))
			{
				store.At(index) = activation;
				return;
			}
			activationStore = null;
			activationLink = EntityLink.None;
			BaseCharacter host = Host;
			if (host is null)
			{
				return;
			}
			EntityLink link = host.CoreLink;
			if (!link.IsValid)
			{
				return;
			}
			store = link.World.Store<AbilityActivation>();
			if (store.TryGetIndex(link.Entity, out index))
			{
				activationLink = link;
				activationStore = store;
				store.At(index) = activation;
			}
		}
	}
}
