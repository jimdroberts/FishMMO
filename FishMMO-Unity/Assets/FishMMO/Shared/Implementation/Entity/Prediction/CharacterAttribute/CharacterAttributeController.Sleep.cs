using Nucleus.Managers.NetworkLoop;
using FishMMO.Shared.Core;
using CharacterAttributeSheet = FishMMO.Core.CharacterAttributeSheet;
using CharacterVitals = FishMMO.Core.CharacterVitals;
using EntityLink = FishMMO.Core.EntityLink;
using VitalChanges = FishMMO.Core.VitalChanges;
using VitalsRules = FishMMO.Core.VitalsRules;
using VitalsStageRules = FishMMO.Core.VitalsStageRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// The attribute controller's sleep on a dedicated server's batched player step (<see cref="PlayerStateWake"/>), and its
	/// flat attribute graph (<see cref="CharacterAttributeGraph"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why it can sleep.</b> On a batched step the player-state stage steps the vitals (every tick, beats included:
	/// <see cref="FishMMO.Core.VitalsStageSystem"/>), so the only per-tick work left here is breath, which does nothing while
	/// the character is out of the water with a full breath. After a batched step that leaves it so, the controller sleeps:
	/// until the next beat when a beat could change a value (the beat's values are stored and announced here, in this
	/// controller's place in the tick), or until woken when no beat can (<see cref="VitalsRules.BeatCanChange"/>).
	/// </para>
	/// <para>
	/// <b>What wakes it</b> (<see cref="WakeStage"/>): any change to the graph's numbers (every propagation begins at
	/// <see cref="BeginPropagation"/>: a buff's or an item's modifier, a level, a reconcile, a payload), anything that disarms the
	/// vitals (a schedule restore, resources handed out or added), a moved resource value while it sleeps on the proof that no
	/// beat changes anything, a breath restore, the water (<see cref="NoteWaterChanged"/>, and the once-a-tick check in
	/// <see cref="OnServerTick"/>), the loaded flag (checked there too), a stage tick only this controller could finish
	/// (<see cref="FishMMO.Core.VitalsStageMark.NeedsController"/>), and a reset. Being called (its due tick, a non-batched
	/// step) wakes it as well.
	/// </para>
	/// <para>
	/// <b>Bookkeeping on waking.</b> The clock is the stage's (adopted on the next take, and before anything reads it while
	/// asleep: the reconcile, the observer pushes); breath is counted for every tick the stage stepped
	/// (<see cref="CatchUpSleptTicks"/>); the breath itself was full and stayed full.
	/// </para>
	/// </remarks>
	public partial class CharacterAttributeController : IPlayerStateStaged
	{
		/// <summary>How a batched step of this controller ended: asleep, or what kept it awake.</summary>
		public enum StageSleepOutcome
		{
			UntilWoken,
			UntilBeat,
			NotArmed,
			Breath,
			NoClock,
			Announcing,
			StageNotReady,
			NotLoaded,
			Count,
		}

		/// <summary>Batched steps since the process started, by <see cref="StageSleepOutcome"/> (the simulate report).</summary>
		public static readonly long[] StageSleepOutcomes = new long[(int)StageSleepOutcome.Count];

		/// <summary>Counts an outcome. Atomic: steps of several scene copies may end at once.</summary>
		private static void CountSleepOutcome(StageSleepOutcome outcome)
		{
			System.Threading.Interlocked.Increment(ref StageSleepOutcomes[(int)outcome]);
		}

		/// <summary>This controller's sleep handle on its character's prediction controller; null until bound.</summary>
		private PlayerStateWake stageWake;

		/// <summary>True while asleep on batched steps.</summary>
		private bool stageAsleep;

		/// <summary>True while asleep with no due tick (no beat can change a value): a moved value wakes it.</summary>
		private bool stageSleepsIndefinitely;

		/// <summary>True while the vitals may hold a newer clock than this controller's fields (it has not run since it armed them for a sleep).</summary>
		private bool clockAdoptPending;

		/// <summary>True while the vitals are armed by this controller's last step (cleared when it disarms them).</summary>
		private bool vitalsArmed;

		/// <summary>The replicate tick <see cref="HandOffToStage"/> was asked for: the next replicate of that tick is a batched step.</summary>
		private uint batchedCallTick;
		private bool hasBatchedCall;

		/// <summary>True when the last breath step left nothing that changes per tick: out of the water, breath full.</summary>
		private bool breathQuiet;

		/// <summary>The flat graph of this controller's attributes, while it is live.</summary>
		private CharacterAttributeGraph attributeGraph;

		/// <summary>True when a rewiring ended the graph since it was built: built again at the next start.</summary>
		private bool attributeGraphStale;

		/// <summary>Why the last build left the attributes on their own walk; null when it built.</summary>
		public string AttributeGraphFailure { get; private set; }

		/// <summary>The flat attribute graph, while live; null while the attributes walk themselves.</summary>
		public CharacterAttributeGraph AttributeGraph => attributeGraph;

		/// <summary>True while this controller sleeps on batched steps.</summary>
		public bool IsStageAsleep => stageAsleep;

		/// <inheritdoc/>
		public bool HandOffToStage(uint tick, bool created)
		{
			// The step runs here (regeneration is taken from the stage inside it); noted so it may end in a sleep.
			batchedCallTick = tick;
			hasBatchedCall = true;
			return false;
		}

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			// A fresh handle comes with every controller awake (the prediction controller clears its sleeps as it binds).
			stageWake = wake;
			stageAsleep = false;
			stageSleepsIndefinitely = false;
		}

		/// <summary>
		/// The water reaches the character (its head is under, or it stands in lava): breath steps every tick there, so a
		/// sleeping controller wakes. For the movement to call after a step that ends so.
		/// </summary>
		public void NoteWaterChanged()
		{
			WakeStage();
		}

		/// <summary>
		/// The character's loaded flag changed (the clamp a beat reads): the stage leaves beats to this controller until it
		/// arms them again, and a sleeping controller wakes. For the character to call as the flag moves; until it does, a
		/// sleeping controller sees the change at the end of the tick (<see cref="StageSleepHousekeeping"/>).
		/// </summary>
		public void NoteLoadedChanged()
		{
			DisarmVitalsStage();
		}

		/// <summary>Wakes the controller for the next batched step, if it sleeps.</summary>
		public void WakeStage()
		{
			if (!stageAsleep)
			{
				return;
			}
			stageAsleep = false;
			stageSleepsIndefinitely = false;
			stageWake?.Wake();
			VitalsStageRules.NoteSleep(ref Vitals, VitalsStageRules.Awake);
		}

		/// <summary>Called for a step: awake from here on. The sleep mirror is cleared as the step arms the vitals.</summary>
		private void ResumeFromStageSleep()
		{
			if (!stageAsleep)
			{
				return;
			}
			stageAsleep = false;
			stageSleepsIndefinitely = false;
			stageWake?.Wake();
		}

		/// <summary>Forgets every sleep: the object is reset (the prediction controller wakes its controllers as it stops).</summary>
		private void ResetStageSleep()
		{
			stageAsleep = false;
			stageSleepsIndefinitely = false;
			clockAdoptPending = false;
			hasBatchedCall = false;
			stagedChanges = VitalChanges.None;
			stageWake?.Wake();
		}

		/// <summary>
		/// The graph's numbers are about to change (<see cref="BeginPropagation"/>): a beat the stage would step reads ceilings
		/// and rates that may move, so the stage leaves beats to this controller until it arms them again (a step the stage made
		/// and this controller has not taken no longer stands for its tick), and a sleeping controller wakes.
		/// </summary>
		private void NoteAttributeChange()
		{
			if (vitalsArmed)
			{
				ref CharacterVitals vitals = ref Vitals;
				vitals.Stage.PulseArmed = 0;
				VitalsStageRules.NoteTouched(ref vitals);
			}
			WakeStage();
		}

		/// <summary>
		/// The end of a batched step: sleeps until the next tick that needs this controller when nothing else does. Breath is
		/// dry and full; the vitals are armed with the beat's inputs (the stage steps every tick, beats included); nothing is
		/// waiting to be announced. Until the next beat when a beat could change a value, else until woken.
		/// </summary>
		private void SleepIfQuiet(uint tick)
		{
			PlayerStateWake wake = stageWake;
			if (wake is null || !vitalsArmed)
			{
				CountSleepOutcome(StageSleepOutcome.NotArmed);
				return;
			}
			if (!breathQuiet)
			{
				CountSleepOutcome(StageSleepOutcome.Breath);
				return;
			}
			if (!hasSeenCreatedReplicate || !hasCreatedBreathTick || !hasLastBreathTick || regenTickInterval == 0u ||
				!hasNextRegenTick || !hasLastProcessedRegenTick)
			{
				CountSleepOutcome(StageSleepOutcome.NoClock);
				return;
			}
			if (propagationDepth != 0 || suppressNotifications || pendingNotifications.Count != 0 || unannouncedChanges.Count != 0 ||
				stagedChanges != VitalChanges.None)
			{
				CountSleepOutcome(StageSleepOutcome.Announcing);
				return;
			}
			ref CharacterVitals vitals = ref Vitals;
			if (vitals.Stage.Ready == 0 || vitals.Stage.PulseArmed == 0)
			{
				CountSleepOutcome(StageSleepOutcome.StageNotReady);
				return;
			}
			// Only a loaded character: loading ends with values held to their ceilings, which a sleeping controller would
			// not see until its next tick (the loaded flag tells no one; see StageSleepHousekeeping).
			if (vitals.ClampToMax == 0 || !IsCharacterLoaded())
			{
				CountSleepOutcome(StageSleepOutcome.NotLoaded);
				return;
			}
			bool indefinitely = !VitalsRules.BeatCanChange(in vitals);
			uint until = indefinitely
				? PlayerStateWake.NoDueTick
				: (nextRegenTick == PlayerStateWake.Awake ? 1u : nextRegenTick);
			// The two copies of the sleep (the prediction controller's and the stage's mirror) say the same tick.
			wake.SleepUntil(until);
			VitalsStageRules.NoteSleep(ref vitals, until);
			stageAsleep = true;
			stageSleepsIndefinitely = indefinitely;
			clockAdoptPending = true;
			CountSleepOutcome(indefinitely ? StageSleepOutcome.UntilWoken : StageSleepOutcome.UntilBeat);
		}

		/// <summary>
		/// Once a server tick while asleep (<see cref="OnServerTick"/>, after the step): the clock is adopted for the pushes,
		/// and a tick the stage left to this controller, which nothing else reports, wakes it.
		/// </summary>
		private void StageSleepHousekeeping()
		{
			ref CharacterVitals vitals = ref Vitals;
			if (clockAdoptPending)
			{
				AdoptClock(in vitals);
			}
			if (!stageAsleep)
			{
				return;
			}
			if (vitals.Stage.NeedsController != 0 || vitals.Stage.Ready == 0)
			{
				WakeStage();
			}
		}

		/// <summary>
		/// Every few ticks while asleep (with the observer pushes): the loaded flag (the clamp the beats read) and the water
		/// under the character are checked against what the controller fell asleep on. Both are reported as they change
		/// (<see cref="NoteLoadedChanged"/>, <see cref="NoteWaterChanged"/>); this is for a change made past those.
		/// </summary>
		private void CheckStageSleepInputs()
		{
			if (!stageAsleep)
			{
				return;
			}
			if ((Vitals.ClampToMax != 0) != IsCharacterLoaded())
			{
				DisarmVitalsStage();
				return;
			}
			KCCController kcc = breathKccSettled ? breathKcc : null;
			if (kcc is not null && kcc.Motor is not null && kcc.WaterReachesBreath)
			{
				WakeStage();
			}
		}

		/// <summary>Takes the clock the stage moved on while this controller slept, before anything reads this controller's copy.</summary>
		private void AdoptStagedClock()
		{
			if (!clockAdoptPending)
			{
				return;
			}
			AdoptClock(in Vitals);
		}

		private void AdoptClock(in CharacterVitals vitals)
		{
			if (vitals.Stage.Stepped == 0 && vitals.Stage.HasSlept == 0)
			{
				// Nothing stepped since this controller armed the vitals: its fields are the clock.
				return;
			}
			nextRegenTick = vitals.NextRegenTick;
			hasNextRegenTick = vitals.HasNextRegenTick != 0;
			lastProcessedRegenTick = vitals.LastProcessedRegenTick;
			hasLastProcessedRegenTick = vitals.HasLastProcessedRegenTick != 0;
			if (vitals.Stage.HasSeenCreated != 0)
			{
				hasSeenCreatedReplicate = true;
			}
		}

		/// <summary>
		/// The per-tick bookkeeping of the ticks the stage stepped while this controller was not called, up to
		/// <paramref name="sleptTick"/>: each would have counted breath for its tick number (breath was full and dry, so only
		/// the count moves), and when the stage stepped an earlier input of this very server tick
		/// (<paramref name="pulseThisServerTick"/>), that step would have taken this second's environmental pulse.
		/// </summary>
		private void CatchUpSleptTicks(uint sleptTick, bool pulseThisServerTick, uint serverTick)
		{
			if (hasCreatedBreathTick && (!hasLastBreathTick || (int)(sleptTick - lastBreathTick) > 0))
			{
				lastBreathTick = sleptTick;
				hasLastBreathTick = true;
			}
			if (pulseThisServerTick && IsServerStarted)
			{
				// As StepBreath records it: a pulse tick, a living character (a dry pulse deals nothing, it only takes the tick).
				NetworkLoopManager networkLoopManager = NetworkLoopManager;
				ICharacter character = Character;
				if (networkLoopManager is not null && BreathRules.IsPulseTick(serverTick, networkLoopManager.TickDelta()) &&
					character != null && character.TryGet(out ICharacterDamageController damage) && damage.IsAlive)
				{
					lastPulseTick = serverTick;
					hasLastPulseTick = true;
				}
			}
		}

		/// <summary>
		/// Builds the flat graph of the attributes as they are wired now and binds them to it (<see cref="CharacterAttributeGraph"/>),
		/// or leaves them on their own walk when it cannot (<see cref="AttributeGraphFailure"/> says why). Allocates; only when
		/// the wiring is set up or changed.
		/// </summary>
		internal void RebuildAttributeGraph()
		{
			CharacterAttributeGraph old = attributeGraph;
			attributeGraph = null;
			old?.Invalidate();
			CharacterAttributeGraph graph = CharacterAttributeGraph.TryBuild(this, attributes, resourceAttributes, out string reason);
			AttributeGraphFailure = reason;
			graph?.Bind();
			attributeGraph = graph;
			attributeGraphStale = false;
			PublishAttributeSheet(vitalsLink);
		}

		/// <summary>A graph ended (a rewiring): the attributes walk themselves until it is built again.</summary>
		internal void OnAttributeGraphEnded(CharacterAttributeGraph graph)
		{
			if (!ReferenceEquals(attributeGraph, graph))
			{
				return;
			}
			attributeGraph = null;
			attributeGraphStale = true;
			PublishAttributeSheet(vitalsLink);
		}

		/// <summary>The character's entity gets the flat graph as its <see cref="CharacterAttributeSheet"/> (or none while there is none).</summary>
		private void PublishAttributeSheet(EntityLink link)
		{
			if (!link.IsValid)
			{
				return;
			}
			FishMMO.Core.ComponentStore<CharacterAttributeSheet> store = link.World.Store<CharacterAttributeSheet>();
			if (!store.TryGetIndex(link.Entity, out int index))
			{
				return;
			}
			ref CharacterAttributeSheet sheet = ref store.At(index);
			CharacterAttributeGraph graph = attributeGraph;
			sheet.Layout = graph?.Layout;
			sheet.Values = graph?.Values;
		}
	}
}
