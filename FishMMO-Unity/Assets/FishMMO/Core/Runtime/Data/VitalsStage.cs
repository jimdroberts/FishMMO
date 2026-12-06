namespace FishMMO.Core
{
	/// <summary>What the controller finds when it takes the stage's step (<see cref="VitalsStageRules.Take"/>).</summary>
	public enum VitalsStageTake : byte
	{
		/// <summary>The stage did not step the vitals since the controller last looked: the controller steps them itself.</summary>
		None = 0,

		/// <summary>
		/// The stage stepped another tick (one the controller never took: it slept through it, or stepped another): the
		/// clock is the stage's, but this tick is still the controller's to step.
		/// </summary>
		Stale = 1,

		/// <summary>
		/// The stage stepped this very tick: the controller adopts the clock, stores and announces what the step regenerated
		/// (<see cref="VitalsStageMark.Changed"/>), and does not step the vitals again.
		/// </summary>
		ThisStep = 2,

		/// <summary>
		/// The stage stepped this very tick, but a value or an input changed after it (<see cref="VitalsStageMark.Touched"/>):
		/// the step is undone (the vitals are as they were before it, with the values as they are now) and the controller
		/// steps the tick itself, as it would have with the change already made.
		/// </summary>
		Undone = 3,
	}

	/// <summary>
	/// The player-state stage's share of regeneration: on a batched player's live server step, the whole of
	/// <see cref="VitalsRules.Regenerate"/> (each pool sampled for spending, the clock moved on, and on a beat each pool
	/// regenerated), on the workers. Pure.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Inputs.</b> Each pool's presence and value, which the controller keeps current as they change; the clock and the
	/// acceptance flag, which the controller stores at the end of each of its own steps (<see cref="Arm(ref CharacterVitals, uint, uint, bool, uint, bool, bool, bool)"/>)
	/// and the stage moves on from then; and for a beat the ceilings, rates, lockout, beat length and loaded clamp, which the
	/// controller copies when it arms on a batched step (<see cref="VitalsStageMark.PulseArmed"/>). Anything that changes one
	/// of these other than through the pools' values disarms the vitals (<see cref="Disarm"/>) and the controller steps the
	/// next tick itself.
	/// </para>
	/// <para>
	/// <b>Outputs.</b> The vitals themselves (samples, spends, clock) and, on a beat, the regenerated values, which only the
	/// controller can store and announce: the stage stores a regenerated value only on a tick the controller will be called
	/// for (<see cref="VitalsStageMark.SleepUntil"/>), and leaves any other such tick unstepped
	/// (<see cref="VitalsStageMark.NeedsController"/>). The controller takes the step on the main thread in its own place in
	/// the tick, so what a beat stores is stored and announced where and in the order it always was.
	/// </para>
	/// <para>
	/// <b>A change between the stage and the controller.</b> The stage runs before any player's controllers from the attributes
	/// on; another player's ability can change this character's values in between. When the controller is called for the
	/// tick it undoes the step and steps itself (<see cref="VitalsStageTake.Undone"/>), so the tick ends as the controller's
	/// own step would. When it sleeps through the tick, the change is sampled on the next one.
	/// </para>
	/// </remarks>
	public static class VitalsStageRules
	{
		/// <summary>The sleep mirror of a controller that is called (<see cref="VitalsStageMark.SleepUntil"/>).</summary>
		public const uint Awake = 0u;

		/// <summary>The sleep mirror of a controller that sleeps until something wakes it.</summary>
		public const uint NoDueTick = uint.MaxValue;

		/// <summary>
		/// True when the stage may step <paramref name="vitals"/> at the replicate tick <paramref name="tick"/>: the
		/// controller vouches for the inputs, would accept the tick, knows its beat interval and schedule, and, on a beat, has
		/// armed the beat's inputs.
		/// </summary>
		/// <param name="vitals">The character's vitals.</param>
		/// <param name="tick">The replicate tick.</param>
		/// <param name="created">Whether the step carried real input.</param>
		public static bool CanStep(in CharacterVitals vitals, uint tick, bool created) =>
			vitals.Stage.Ready != 0 &&
			(created || vitals.Stage.HasSeenCreated != 0) &&
			vitals.RegenInterval != 0u &&
			vitals.HasNextRegenTick != 0 &&
			(vitals.Stage.PulseArmed != 0 || !VitalsRules.IsPulseDue(in vitals, tick));

		/// <summary>
		/// True when the controller's sleep mirror says it is not called for the replicate tick <paramref name="tick"/>
		/// (the same rule as its sleep handle: ticks compare with wrap-around, <see cref="NoDueTick"/> never comes due).
		/// </summary>
		public static bool ControllerSleepsThrough(in VitalsStageMark mark, uint tick)
		{
			uint until = mark.SleepUntil;
			if (until == Awake)
			{
				return false;
			}
			return until == NoDueTick || (int)(until - tick) > 0;
		}

		/// <summary>
		/// The stage's step of one character: when <paramref name="step"/> is batched on <paramref name="serverTick"/> and
		/// <see cref="CanStep"/> allows it, runs <see cref="VitalsRules.Regenerate"/> at the step's tick and marks the step
		/// for the controller to take. Touches only <paramref name="vitals"/>; allocates nothing. At most one step per server tick.
		/// </summary>
		/// <returns>True when it stepped.</returns>
		public static bool TryStep(ref CharacterVitals vitals, in PlayerStep step, uint serverTick)
		{
			if (!PlayerStepRules.IsBatched(in step, serverTick))
			{
				return false;
			}
			if (vitals.Stage.Stepped != 0 && vitals.Stage.StepServerTick == serverTick)
			{
				return false;
			}
			bool created = step.Created != 0;
			uint tick = step.Tick;
			if (!CanStep(in vitals, tick, created))
			{
				return false;
			}

			VitalsStageUndo undo = Capture(in vitals);
			// The controller's acceptance rule: the first replicate with real input opens the gate for good.
			if (created)
			{
				vitals.Stage.HasSeenCreated = 1;
			}
			VitalChanges changed = VitalsRules.Regenerate(ref vitals, tick);
			if (changed != VitalChanges.None && ControllerSleepsThrough(in vitals.Stage, tick))
			{
				// Only the controller can store a regenerated value, and it sleeps through this tick: leave the tick to it.
				Restore(ref vitals, in undo, keepValues: false);
				vitals.Stage.NeedsController = 1;
				return false;
			}

			if (vitals.Stage.Stepped != 0)
			{
				// The previous step was never taken: its tick is one the controller slept through (or stepped another of).
				NoteSlept(ref vitals.Stage, vitals.Stage.StepTick);
				vitals.Stage.EarlierChanged |= vitals.Stage.Changed;
			}
			vitals.Undo = undo;
			vitals.Stage.Changed = (byte)changed;
			vitals.Stage.Touched = 0;
			vitals.Stage.Stepped = 1;
			vitals.Stage.StepServerTick = serverTick;
			vitals.Stage.StepTick = tick;
			return true;
		}

		/// <summary>
		/// The controller's side, on the main thread as it steps the replicate tick <paramref name="tick"/> on
		/// <paramref name="serverTick"/>: takes any step the stage made (clearing the mark) and says whose step this tick is.
		/// On anything but <see cref="VitalsStageTake.None"/> the controller adopts the vitals' clock and acceptance flag;
		/// on <see cref="VitalsStageTake.ThisStep"/> it stores and announces <see cref="VitalsStageMark.Changed"/>, on
		/// <see cref="VitalsStageTake.Undone"/> it steps the tick itself.
		/// </summary>
		public static VitalsStageTake Take(ref CharacterVitals vitals, uint serverTick, uint tick)
		{
			if (vitals.Stage.Stepped == 0)
			{
				return VitalsStageTake.None;
			}
			vitals.Stage.Stepped = 0;
			if (vitals.Stage.StepServerTick != serverTick || vitals.Stage.StepTick != tick)
			{
				NoteSlept(ref vitals.Stage, vitals.Stage.StepTick);
				vitals.Stage.EarlierChanged |= vitals.Stage.Changed;
				vitals.Stage.Changed = 0;
				return VitalsStageTake.Stale;
			}
			if (vitals.Stage.Touched != 0)
			{
				Restore(ref vitals, in vitals.Undo, keepValues: true);
				vitals.Stage.Touched = 0;
				vitals.Stage.Changed = 0;
				return VitalsStageTake.Undone;
			}
			return VitalsStageTake.ThisStep;
		}

		/// <summary>
		/// The end of the controller's own step: stores the clock, the beat interval and the acceptance flag it steps from,
		/// and vouches for the inputs until something changes one without keeping the vitals in step. The beat's inputs are
		/// not vouched for (the stage leaves beats to the controller).
		/// </summary>
		/// <remarks>Each pool's presence and value are not stored here: the controller keeps those current as they change.</remarks>
		public static void Arm(ref CharacterVitals vitals, uint regenInterval, uint nextRegenTick, bool hasNextRegenTick,
			uint lastProcessedRegenTick, bool hasLastProcessedRegenTick, bool hasSeenCreated)
		{
			Arm(ref vitals, regenInterval, nextRegenTick, hasNextRegenTick, lastProcessedRegenTick, hasLastProcessedRegenTick,
				hasSeenCreated, pulseArmed: false);
		}

		/// <summary>
		/// <see cref="Arm(ref CharacterVitals, uint, uint, bool, uint, bool, bool)"/>, saying whether the controller has
		/// copied the beat's inputs into the vitals (<see cref="VitalsStageMark.PulseArmed"/>): each pool's
		/// <see cref="VitalPool.Max"/>, <see cref="VitalPool.Regen"/> and <see cref="VitalPool.RegenPresent"/>, and
		/// <see cref="CharacterVitals.LockoutTicks"/>, <see cref="CharacterVitals.RegenTickRate"/> and
		/// <see cref="CharacterVitals.ClampToMax"/>. Clears every record of earlier stage steps and the sleep mirror (the
		/// controller is running).
		/// </summary>
		public static void Arm(ref CharacterVitals vitals, uint regenInterval, uint nextRegenTick, bool hasNextRegenTick,
			uint lastProcessedRegenTick, bool hasLastProcessedRegenTick, bool hasSeenCreated, bool pulseArmed)
		{
			vitals.RegenInterval = regenInterval;
			vitals.NextRegenTick = nextRegenTick;
			vitals.HasNextRegenTick = hasNextRegenTick ? (byte)1 : (byte)0;
			vitals.LastProcessedRegenTick = lastProcessedRegenTick;
			vitals.HasLastProcessedRegenTick = hasLastProcessedRegenTick ? (byte)1 : (byte)0;
			vitals.Stage.HasSeenCreated = hasSeenCreated ? (byte)1 : (byte)0;
			vitals.Stage.Stepped = 0;
			vitals.Stage.Touched = 0;
			vitals.Stage.Changed = 0;
			vitals.Stage.EarlierChanged = 0;
			vitals.Stage.NeedsController = 0;
			vitals.Stage.HasSlept = 0;
			vitals.Stage.SleptTick = 0u;
			vitals.Stage.SleepUntil = Awake;
			vitals.Stage.PulseArmed = pulseArmed ? (byte)1 : (byte)0;
			vitals.Stage.Ready = 1;
		}

		/// <summary>
		/// Withdraws the controller's word: the next stage leaves the vitals to the controller, and a step the stage made that
		/// the controller has not yet taken is undone if the controller takes it on its own tick (<see cref="VitalsStageMark.Touched"/>).
		/// </summary>
		public static void Disarm(ref CharacterVitals vitals)
		{
			vitals.Stage.Ready = 0;
			NoteTouched(ref vitals);
		}

		/// <summary>A value changed outside the controller's step: a stage step not yet taken no longer stands for this tick.</summary>
		public static void NoteTouched(ref CharacterVitals vitals)
		{
			if (vitals.Stage.Stepped != 0)
			{
				vitals.Stage.Touched = 1;
			}
		}

		/// <summary>
		/// The controller wrote its beat schedule outside a step (a restore): a step the stage made that the controller has not
		/// yet taken carries the new schedule too, so taking it (adopted, or undone) keeps the schedule the controller wrote
		/// and the rest of the clock the step's. Nothing when there is no such step.
		/// </summary>
		public static void NoteScheduleWritten(ref CharacterVitals vitals, uint nextRegenTick, bool hasNextRegenTick)
		{
			if (vitals.Stage.Stepped == 0)
			{
				return;
			}
			byte has = hasNextRegenTick ? (byte)1 : (byte)0;
			vitals.NextRegenTick = nextRegenTick;
			vitals.HasNextRegenTick = has;
			vitals.Undo.NextRegenTick = nextRegenTick;
			vitals.Undo.HasNextRegenTick = has;
		}

		/// <summary>The controller's sleep, mirrored for the stage (<see cref="VitalsStageMark.SleepUntil"/>).</summary>
		public static void NoteSleep(ref CharacterVitals vitals, uint sleepUntil)
		{
			vitals.Stage.SleepUntil = sleepUntil;
		}

		private static void NoteSlept(ref VitalsStageMark mark, uint tick)
		{
			if (mark.HasSlept == 0 || (int)(tick - mark.SleptTick) > 0)
			{
				mark.SleptTick = tick;
				mark.HasSlept = 1;
			}
		}

		private static VitalsStageUndo Capture(in CharacterVitals vitals) => new VitalsStageUndo
		{
			Health = vitals.Health,
			Mana = vitals.Mana,
			Stamina = vitals.Stamina,
			NextRegenTick = vitals.NextRegenTick,
			HasNextRegenTick = vitals.HasNextRegenTick,
			LastProcessedRegenTick = vitals.LastProcessedRegenTick,
			HasLastProcessedRegenTick = vitals.HasLastProcessedRegenTick,
			HasSeenCreated = vitals.Stage.HasSeenCreated,
		};

		/// <summary>Puts the vitals back as <paramref name="undo"/> holds them; with <paramref name="keepValues"/>, each pool keeps the value it holds now.</summary>
		private static void Restore(ref CharacterVitals vitals, in VitalsStageUndo undo, bool keepValues)
		{
			float health = vitals.Health.Current, mana = vitals.Mana.Current, stamina = vitals.Stamina.Current;
			vitals.Health = undo.Health;
			vitals.Mana = undo.Mana;
			vitals.Stamina = undo.Stamina;
			if (keepValues)
			{
				vitals.Health.Current = health;
				vitals.Mana.Current = mana;
				vitals.Stamina.Current = stamina;
			}
			vitals.NextRegenTick = undo.NextRegenTick;
			vitals.HasNextRegenTick = undo.HasNextRegenTick;
			vitals.LastProcessedRegenTick = undo.LastProcessedRegenTick;
			vitals.HasLastProcessedRegenTick = undo.HasLastProcessedRegenTick;
			vitals.Stage.HasSeenCreated = undo.HasSeenCreated;
		}
	}

	/// <summary>
	/// Steps every batched player's vitals in the player-state stage (<see cref="PlayerStepRules.Stage"/>), split across
	/// the job workers: the per-character regeneration step the attribute controller runs everywhere else, beats included
	/// (<see cref="VitalsStageRules"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only entities whose <see cref="PlayerStep"/> marks this tick's batched step are touched, each by one worker, and only
	/// its own <see cref="CharacterVitals"/>; nothing allocates. The controller takes the step on the main thread when it
	/// runs (attributes, after the stage), adopting the clock and storing what a beat regenerated instead of stepping again;
	/// a controller asleep for the tick takes it later (it adopts the clock when it next runs); a tick left here is its own.
	/// </para>
	/// <para>
	/// Last in the stage (<see cref="Order"/>): a value another of the stage's systems changes for a player this tick, as a
	/// controller ordered before the attributes did, has to be in the pool before it is sampled.
	/// </para>
	/// </remarks>
	public sealed class VitalsStageSystem : GameSystem
	{
		/// <summary>Entities per worker range.</summary>
		private const int BatchSize = 64;

		private readonly RangeJob step;
		private ComponentStore<CharacterVitals> vitals;
		private ComponentStore<PlayerStep> steps;
		private uint serverTick;

		/// <summary>Creates the system; the range job is made once.</summary>
		public VitalsStageSystem()
		{
			step = Step;
		}

		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Stats;

		/// <inheritdoc />
		public override int Stage => PlayerStepRules.Stage;

		/// <summary>After the stage's other systems: see the type's remarks.</summary>
		public override int Order => 1000;

		/// <summary>Players' vitals the stage stepped, all ticks.</summary>
		public long Stepped;

		/// <inheritdoc />
		public override void Update(World world, in TickContext tick)
		{
			// The Burst kernel, when one is attached and the plan says it pays: the same rule over the same entities.
			if (TryRunNative(world, in tick))
			{
				return;
			}
			vitals = world.Store<CharacterVitals>();
			steps = world.Store<PlayerStep>();
			if (vitals.Count == 0 || steps.Count == 0)
			{
				vitals = null;
				steps = null;
				return;
			}
			serverTick = tick.Tick;
			world.Jobs.For(vitals.Count, BatchSize, step);
			vitals = null;
			steps = null;
		}

		private void Step(int start, int end)
		{
			ComponentStore<CharacterVitals> vitalStore = vitals;
			ComponentStore<PlayerStep> stepStore = steps;
			int stepped = 0;
			for (int i = start; i < end; i++)
			{
				if (!stepStore.TryGetIndex(vitalStore.EntityAt(i), out int stepIndex))
				{
					continue;
				}
				if (VitalsStageRules.TryStep(ref vitalStore.At(i), in stepStore.At(stepIndex), serverTick))
				{
					stepped++;
				}
			}
			if (stepped != 0)
			{
				System.Threading.Interlocked.Add(ref Stepped, stepped);
			}
		}
	}
}
