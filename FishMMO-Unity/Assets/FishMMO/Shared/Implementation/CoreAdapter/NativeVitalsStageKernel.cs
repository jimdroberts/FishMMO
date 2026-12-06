using System.Threading;
using FishMMO.Core;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace FishMMO.Shared
{
	/// <summary>
	/// <see cref="VitalsStageSystem"/>'s loop as a Burst job over the pinned <see cref="CharacterVitals"/> and
	/// <see cref="PlayerStep"/> stores: the same rule per entity (<see cref="VitalsStageRules.TryStep"/>), the same entities.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The system's loop walks every vitals component, finds the entity's step, and steps it when the step is this tick's
	/// batched one; the job does exactly that per range of 64 (the system's batch). Each index writes only its own
	/// entity's vitals, and the step store is only read. The stepped count is summed per range and added to the system's
	/// counter once the job is complete.
	/// </para>
	/// <para>
	/// Whatever the rules do per entity, the job calls the very same method, so a change to the rules changes both paths.
	/// The job is compiled with strict float semantics: no fused multiply-add, no reordering, so any float arithmetic the
	/// rules do (a regeneration beat) rounds exactly as the managed loop's does. The EditMode test compares every field.
	/// </para>
	/// <para>
	/// The loop shape is the system's: if <see cref="VitalsStageSystem"/> changes which entities it visits or which step it
	/// reads (for instance, the NPC-state stage through <see cref="StateStepRules"/>), this job must change with it.
	/// </para>
	/// </remarks>
	public sealed class NativeVitalsStageKernel : INativeKernel
	{
		/// <summary>Entities per range: the system's own batch.</summary>
		private const int BatchSize = 64;

		/// <summary>Ticks this kernel did the system's work.</summary>
		public long Runs;

		/// <summary>True when the last run's job ran Burst compiled code (false when the job ran as managed code).</summary>
		public bool LastRunUsedBurst { get; private set; }

		/// <inheritdoc />
		public unsafe bool TryRun(GameSystem system, World world, in TickContext tick)
		{
			if (!(system is VitalsStageSystem vitalsSystem))
			{
				return false;
			}
			ComponentStore<CharacterVitals> vitals = world.Store<CharacterVitals>();
			ComponentStore<PlayerStep> steps = world.Store<PlayerStep>();
			NativeRunPlan plan = CoreBurst.Plan(vitals.Count, BatchSize);
			if (plan == NativeRunPlan.Managed)
			{
				return false;
			}
			Runs++;
			if (vitals.Count == 0 || steps.Count == 0)
			{
				// The system's own loop does nothing here either.
				return true;
			}

			long stepped = 0;
			byte ranManaged = 0;
			int count = vitals.Count;
			int ranges = CoreBurst.Ranges(count, BatchSize);
			using (PinnedStore<CharacterVitals> pinnedVitals = PinnedStore<CharacterVitals>.Pin(vitals))
			using (PinnedStore<PlayerStep> pinnedSteps = PinnedStore<PlayerStep>.Pin(steps))
			{
				var job = new VitalsStageJob
				{
					Vitals = pinnedVitals.View,
					Steps = pinnedSteps.View,
					ServerTick = tick.Tick,
					Count = count,
					Batch = BatchSize,
					// The calling thread waits in Complete (or runs the job itself), so its locals outlive the job.
					Stepped = &stepped,
					RanManaged = &ranManaged,
				};
				if (plan == NativeRunPlan.Workers)
				{
					job.Schedule(ranges, 1).Complete();
				}
				else
				{
					job.Run(ranges);
				}
			}
			LastRunUsedBurst = ranManaged == 0;
			if (stepped != 0)
			{
				Interlocked.Add(ref vitalsSystem.Stepped, stepped);
			}
			return true;
		}
	}

	/// <summary>One range of <see cref="VitalsStageSystem"/>'s loop per index (<see cref="NativeVitalsStageKernel"/>).</summary>
	[BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
	internal unsafe struct VitalsStageJob : IJobParallelFor
	{
		public StoreView<CharacterVitals> Vitals;
		public StoreView<PlayerStep> Steps;
		public uint ServerTick;
		public int Count;
		public int Batch;
		[NativeDisableUnsafePtrRestriction] public long* Stepped;
		[NativeDisableUnsafePtrRestriction] public byte* RanManaged;

		public void Execute(int range)
		{
			NoteManaged(RanManaged);
			int start = range * Batch;
			int end = start + Batch;
			if (end > Count)
			{
				end = Count;
			}
			long stepped = 0;
			for (int i = start; i < end; i++)
			{
				int stepIndex = Steps.IndexOf(Vitals.Entities[i]);
				if (stepIndex < 0)
				{
					continue;
				}
				if (VitalsStageRules.TryStep(ref Vitals.Components[i], in Steps.Components[stepIndex], ServerTick))
				{
					stepped++;
				}
			}
			if (stepped != 0)
			{
				Interlocked.Add(ref UnsafeUtility.AsRef<long>(Stepped), stepped);
			}
		}

		/// <summary>Stripped from the Burst compiled job: marks a run that executed as managed code.</summary>
		[BurstDiscard]
		private static void NoteManaged(byte* flag)
		{
			*flag = 1;
		}
	}
}
