using System.Diagnostics;
using System.Text;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// What the brain host spends its main-thread time on, written to the server log once a minute so a live test can read
	/// the cost of NPC bodies and brains without a profiler attached.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Cheap enough to leave on.</b> The host's whole tick, the tier walk, the self-scheduled brains and the packs are
	/// timed as blocks: a handful of clock reads a tick whatever the NPC count. Single body steps and brain runs are timed
	/// one by one only on one tick in <see cref="SampleEvery"/>, so at 30,000 brains the clock reads stay off the other
	/// ticks entirely. The per-call figures are therefore averages over the sampled ticks.
	/// </para>
	/// <para>
	/// <b>Movement.</b> With the batched movement system (<see cref="NpcMovementSystem"/>) the whole of NPC movement is in
	/// the line: its tick is timed as a block, with how many bodies it stepped and moved. On the NavMeshAgent fallback,
	/// Unity's own crowd update (every enabled agent, each frame, in native code) is not: the line reports how many agents
	/// are parked (out of the crowd), and a native profile or the sampler measures the crowd itself.
	/// </para>
	/// </remarks>
	internal sealed class AIBrainHostTimings
	{
		/// <summary>One tick in this many times single body steps and brain runs. A power of two.</summary>
		public const int SampleEvery = 32;

		/// <summary>Seconds between summary lines.</summary>
		public const float SummarySeconds = 60f;

		private static readonly double MillisecondsPerTick = 1000.0 / Stopwatch.Frequency;

		private readonly StringBuilder line = new StringBuilder(256);

		private float elapsed;
		private int hostCalls;
		private long hostTicks;
		private long hostWorstTicks;
		private long walkTicks;
		private long selfScheduledTicks;
		private long packTicks;
		private long movementTicks;
		private long movementStepped;
		private long movementMoved;

		private long bodySteps;
		private long thinks;
		private long selfScheduledSteps;

		private int sampledBodySteps;
		private long sampledBodyTicks;
		private int sampledThinks;
		private long sampledThinkTicks;

		/// <summary>Agents found parked (out of the crowd) on the last tier walk.</summary>
		public int AgentsParked;

		/// <summary>Active brains the last LOD pass ran at the Nearby rate because of the Active cap.</summary>
		public int ActiveCapped;

		/// <summary>Whether <paramref name="tick"/> times single body steps and brain runs.</summary>
		public static bool IsSampleTick(int tick) => (tick & (SampleEvery - 1)) == 0;

		/// <summary>The clock, in <see cref="Stopwatch"/> ticks.</summary>
		public static long Now => Stopwatch.GetTimestamp();

		/// <summary>Adds one host tick's whole time.</summary>
		public void AddHostTick(long ticks)
		{
			hostCalls++;
			hostTicks += ticks;
			if (ticks > hostWorstTicks)
			{
				hostWorstTicks = ticks;
			}
		}

		/// <summary>Adds the time of one tier walk.</summary>
		public void AddWalk(long ticks) => walkTicks += ticks;

		/// <summary>Adds the time of one pass over the self-scheduled brains, and how many it ran.</summary>
		public void AddSelfScheduled(long ticks, int brains)
		{
			selfScheduledTicks += ticks;
			selfScheduledSteps += brains;
		}

		/// <summary>Adds the time of one movement system tick, and how many bodies it stepped and moved.</summary>
		public void AddMovement(long ticks, int stepped, int moved)
		{
			movementTicks += ticks;
			movementStepped += stepped;
			movementMoved += moved;
		}

		/// <summary>The path searches of the interval, set before <see cref="Summarize"/>.</summary>
		public NpcMovementSystem.PathCounts Paths;

		/// <summary>Adds the time of one pack tick.</summary>
		public void AddPacks(long ticks) => packTicks += ticks;

		/// <summary>Counts one body step; <paramref name="ticks"/> is its time on a sample tick, otherwise ignored.</summary>
		public void CountBody(bool sampled, long ticks)
		{
			bodySteps++;
			if (sampled)
			{
				sampledBodySteps++;
				sampledBodyTicks += ticks;
			}
		}

		/// <summary>Counts one brain run; <paramref name="ticks"/> is its time on a sample tick, otherwise ignored.</summary>
		public void CountThink(bool sampled, long ticks)
		{
			thinks++;
			if (sampled)
			{
				sampledThinks++;
				sampledThinkTicks += ticks;
			}
		}

		/// <summary>
		/// Counts <paramref name="runs"/> brain runs made together by the phase systems; <paramref name="ticks"/> is their
		/// whole time on a sample tick, otherwise ignored. The phases interleave brains, so a run's time is the share.
		/// </summary>
		public void CountThinks(int runs, bool sampled, long ticks)
		{
			thinks += runs;
			if (sampled && runs > 0)
			{
				sampledThinks += runs;
				sampledThinkTicks += ticks;
			}
		}

		/// <summary>Advances the summary clock by one tick; true when a summary line is due.</summary>
		public bool Advance(float tickDelta)
		{
			elapsed += tickDelta;
			return elapsed >= SummarySeconds;
		}

		/// <summary>
		/// Writes the summary line for the interval and starts the next one, or returns null when there was nothing to
		/// report (no brains).
		/// </summary>
		/// <param name="tiers">Rows in each tier table (Active, Nearby, Far, Dormant), or null when brains are not on tables.</param>
		/// <param name="selfScheduled">Brains scheduling themselves.</param>
		public string Summarize(int[] tiers, int selfScheduled)
		{
			float seconds = elapsed > 0f ? elapsed : 1f;
			int brains = selfScheduled;
			if (tiers != null)
			{
				for (int i = 0; i < tiers.Length; i++)
				{
					brains += tiers[i];
				}
			}
			string result = null;
			if (brains > 0)
			{
				line.Clear();
				line.Append("AI brains: ").Append(brains);
				if (tiers != null && tiers.Length >= 4)
				{
					line.Append(" (active ").Append(tiers[0]).Append(", nearby ").Append(tiers[1])
						.Append(", far ").Append(tiers[2]).Append(", dormant ").Append(tiers[3]).Append(')');
				}
				line.Append(", self-scheduled ").Append(selfScheduled)
					.Append(", agents parked ").Append(AgentsParked);
				if (ActiveCapped > 0)
				{
					line.Append(", over the active cap ").Append(ActiveCapped);
				}
				line
					.Append(" | last ").Append(seconds.ToString("F0")).Append(" s: body steps ")
					.Append((bodySteps / seconds).ToString("F0")).Append("/s");
				AppendEach(sampledBodySteps, sampledBodyTicks);
				line.Append(", brain runs ").Append((thinks / seconds).ToString("F0")).Append("/s");
				AppendEach(sampledThinks, sampledThinkTicks);
				line.Append(", self-scheduled runs ").Append((selfScheduledSteps / seconds).ToString("F0")).Append("/s")
					.Append(" | per tick: walk ").Append(PerCall(walkTicks)).Append(" ms, self-scheduled ")
					.Append(PerCall(selfScheduledTicks)).Append(" ms, movement ").Append(PerCall(movementTicks))
					.Append(" ms (").Append(PerTick(movementStepped)).Append(" stepped, ").Append(PerTick(movementMoved))
					.Append(" moved), packs ").Append(PerCall(packTicks))
					.Append(" ms, host ").Append(PerCall(hostTicks)).Append(" ms avg, ")
					.Append((hostWorstTicks * MillisecondsPerTick).ToString("F2")).Append(" ms worst")
					.Append(" | paths: ").Append(((Paths.Complete + Paths.Partial + Paths.Failed) / seconds).ToString("F1")).Append("/s (")
					.Append(Paths.Partial).Append(" part way, ").Append(Paths.Failed).Append(" failed, ").Append(Paths.Long)
					.Append(" long), nodes per tick ").Append(PerTick(Paths.NodesInTick)).Append(" in the tick, ")
					.Append(PerTick(Paths.NodesBetweenTicks)).Append(" between ticks, ").Append(PerTick(Paths.NodesUnreached))
					.Append(" for goals not reached");
				if (Paths.Longest != null)
				{
					line.Append(" | dearest paths: ").Append(Paths.Longest);
				}
				result = line.ToString();
			}

			elapsed = 0f;
			hostCalls = 0;
			hostTicks = hostWorstTicks = walkTicks = selfScheduledTicks = packTicks = movementTicks = 0;
			movementStepped = movementMoved = 0;
			bodySteps = thinks = selfScheduledSteps = 0;
			sampledBodySteps = sampledThinks = 0;
			sampledBodyTicks = sampledThinkTicks = 0;
			return result;
		}

		private void AppendEach(int sampled, long ticks)
		{
			if (sampled > 0)
			{
				line.Append(" (").Append((ticks * MillisecondsPerTick * 1000.0 / sampled).ToString("F1")).Append(" µs each)");
			}
		}

		private string PerCall(long ticks) =>
			(hostCalls > 0 ? ticks * MillisecondsPerTick / hostCalls : 0.0).ToString("F3");

		/// <summary>A count averaged over the host ticks of the interval.</summary>
		private string PerTick(long count) =>
			(hostCalls > 0 ? (double)count / hostCalls : 0.0).ToString("F0");
	}
}
