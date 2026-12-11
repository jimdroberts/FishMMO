using System.Text;
using System.Threading;
using KinematicCharacterController;
using Unity.Jobs;

namespace FishMMO.Shared
{
	/// <summary>How the server's parallel motor pass steps its players' motors (<see cref="MotorKernelBatch.Mode"/>).</summary>
	public enum MotorKernelMode
	{
		/// <summary>Every motor steps as managed code on the job workers (<see cref="MotorStepMode.Parallel"/> as it always was).</summary>
		Off = 0,
		/// <summary>
		/// A plain walking, running, jumping or falling step runs as compiled code over plain data, all the pass's motors in
		/// one job; every other step (swimming, climbing, a rush, a carry, a rigidbody met) steps as managed code as before.
		/// </summary>
		On = 1,
		/// <summary>
		/// As <see cref="On"/>, then the managed step from the same start, which is the one kept: the two answers are compared
		/// field by field and every difference counted (<see cref="MotorKernelBatch.Disagreed"/>). Costs both steps.
		/// </summary>
		Check = 2,
	}

	/// <summary>
	/// A held motor step the compiled motor step can take apart (<see cref="MotorKernelBatch"/>): the character's motor and
	/// controller, the step's length, and the three parts the pass runs it in.
	/// </summary>
	public interface IKernelMotorStep
	{
		KinematicCharacterMotor KernelMotor { get; }
		KCCController KernelController { get; }
		float KernelDeltaTime { get; }

		/// <summary>The step's input applied and the motor's step head run (<see cref="KCCMotorKernel.Begin"/>); false when it threw (kept for the finish).</summary>
		bool KernelBegin();

		/// <summary>The rest of the step as managed code (<see cref="KCCMotorKernel.Finish"/>), after <see cref="KernelBegin"/>; marks it stepped.</summary>
		void KernelFinishManaged();

		/// <summary>The compiled step's answer has been taken back into the motor and controller: marks the step stepped.</summary>
		void KernelDone();
	}

	/// <summary>Steps a run of a parallel pass's motors with the compiled motor step (the collision assembly's, which can reach the worlds).</summary>
	public interface IMotorKernelRunner
	{
		/// <summary>Room for a pass of <paramref name="count"/> motors (main thread, before the pass schedules anything).</summary>
		void EnsureCapacity(int count);

		/// <summary>Schedules <see cref="MotorKernelBatch.Pass"/>[<paramref name="first"/>, +<paramref name="count"/>) (main thread).</summary>
		JobHandle Schedule(int first, int count, int batchSize);
	}

	/// <summary>
	/// The server's switch between the managed motor step and the compiled one (<see cref="Mode"/>, a server switch), the
	/// motors of the pass under way, and what the compiled step did: steps it took, steps it left to the managed code and why,
	/// and in <see cref="MotorKernelMode.Check"/> how often and where the two disagreed.
	/// </summary>
	/// <remarks>
	/// Server only, and only in <see cref="MotorStepMode.Parallel"/>: a client and every replay step the managed motor as
	/// they always did.
	/// </remarks>
	public static class MotorKernelBatch
	{
		/// <summary>Which step the parallel pass uses; <see cref="MotorKernelMode.Off"/> unless the server says otherwise.</summary>
		public static MotorKernelMode Mode = MotorKernelMode.Off;

		/// <summary>The compiled step, set when the motors go onto Unity Physics (FishMMO.Collision.MotorCollisionWorlds.Enable); null leaves every step managed.</summary>
		public static IMotorKernelRunner Runner;

		/// <summary>True when the parallel pass hands its motors to <see cref="Runner"/>.</summary>
		public static bool Active => Mode != MotorKernelMode.Off && Runner != null;

		/// <summary>The motors of the pass under way, read by the runner's jobs by index (they hold no references themselves).</summary>
		public static IKernelMotorStep[] Pass = new IKernelMotorStep[256];

		/// <summary>Steps the compiled step took, steps it gave back to the managed code after it began (a rigidbody met), and steps left managed from the start.</summary>
		public static long KernelSteps, Bails, ManagedSteps;

		/// <summary>Managed steps by reason, indexed by the bit of <see cref="MotorKernelRefusal"/>.</summary>
		public static readonly long[] Refusals = new long[16];

		/// <summary>Check mode: steps compared, and steps where any field differed.</summary>
		public static long Checked, Disagreed;

		/// <summary>The fields a check compares, and how many times each differed.</summary>
		public static readonly string[] FieldNames =
		{
			"TransientPosition", "TransientRotation", "CharacterUp", "CharacterForward", "CharacterRight", "BaseVelocity",
			"AttachedRigidbodyVelocity", "Grounding", "GroundBody", "GroundPoint", "LastGrounding", "LastMovementIterationFoundAnyGround",
			"MustUnground", "MustUngroundTimeCounter", "Overlaps", "InitialSimulation", "JumpRequested", "JumpTimers", "GravityAfterMove",
			"HeldStamina", "ClimbTicks", "Animation", "Platform",
		};

		public static readonly long[] FieldDifferences = new long[FieldNames.Length];

		/// <summary>Counts one managed step for every reason in <paramref name="refusal"/>.</summary>
		public static void CountRefusal(MotorKernelRefusal refusal)
		{
			Interlocked.Increment(ref ManagedSteps);
			int bits = (int)refusal;
			for (int bit = 0; bits != 0 && bit < Refusals.Length; ++bit, bits >>= 1)
			{
				if ((bits & 1) != 0)
				{
					Interlocked.Increment(ref Refusals[bit]);
				}
			}
		}

		/// <summary>One report line: what the compiled step did since start.</summary>
		public static string Describe()
		{
			var text = new StringBuilder();
			text.Append($"Motor kernel {Mode}: {KernelSteps:N0} compiled steps, {Bails:N0} given back, {ManagedSteps:N0} managed");
			bool any = false;
			for (int bit = 0; bit < Refusals.Length; ++bit)
			{
				long count = Interlocked.Read(ref Refusals[bit]);
				if (count == 0)
				{
					continue;
				}
				text.Append(any ? ", " : " (");
				text.Append($"{(MotorKernelRefusal)(1 << bit)} {count:N0}");
				any = true;
			}
			text.Append(any ? ")." : ".");
			if (Checked > 0)
			{
				text.Append($" Checked {Checked:N0}, differed {Disagreed:N0}");
				for (int i = 0; i < FieldNames.Length; ++i)
				{
					long count = Interlocked.Read(ref FieldDifferences[i]);
					if (count != 0)
					{
						text.Append($", {FieldNames[i]} {count:N0}");
					}
				}
				text.Append('.');
			}
			return text.ToString();
		}

		/// <summary>Clears the counts (tests).</summary>
		public static void ResetCounts()
		{
			KernelSteps = Bails = ManagedSteps = Checked = Disagreed = 0;
			System.Array.Clear(Refusals, 0, Refusals.Length);
			System.Array.Clear(FieldDifferences, 0, FieldDifferences.Length);
		}
	}
}
