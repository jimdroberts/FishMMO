namespace FishMMO.Core
{
	/// <summary>
	/// When in a tick a system runs. Phases run in this order; structural changes queued during a phase are
	/// applied when it ends, so every system in the next phase sees them.
	/// </summary>
	/// <remarks>The values leave room between phases for modules that need a phase of their own later.</remarks>
	public enum SystemPhase
	{
		/// <summary>Commands and input become intents.</summary>
		Input = 0,
		/// <summary>Movement and physics queries.</summary>
		Movement = 100,
		/// <summary>Abilities activate, travel and hit.</summary>
		Abilities = 200,
		/// <summary>Effects are applied: damage, healing, timed modifiers, items granted.</summary>
		Effects = 300,
		/// <summary>Stats are recalculated from their modifiers; resources regenerate.</summary>
		Stats = 400,
		/// <summary>What died this tick is handled; what has run its course is removed.</summary>
		Death = 500,
		/// <summary>Quests, achievements and other counters read the tick's events.</summary>
		Objectives = 600,
		/// <summary>Changed state is sent to observers.</summary>
		Replication = 700,
		/// <summary>Changed state is queued for saving.</summary>
		Persistence = 800,
	}

	/// <summary>What a system is told about the tick it runs in.</summary>
	public readonly struct TickContext
	{
		/// <summary>The simulation tick number.</summary>
		public readonly uint Tick;

		/// <summary>Simulation time at this tick, seconds.</summary>
		public readonly double Time;

		/// <summary>Seconds one tick covers.</summary>
		public readonly float DeltaTime;

		/// <summary>Whether this world is the server's (authoritative) one.</summary>
		public readonly bool IsServer;

		/// <summary>
		/// The stage being run (<see cref="SystemScheduler.RunStage"/>), or 0 in the phase walk: lets a system that runs at
		/// two stages (<see cref="GameSystem.SecondStage"/>) tell which one this is.
		/// </summary>
		public readonly int Stage;

		/// <summary>Builds a tick context.</summary>
		public TickContext(uint tick, double time, float deltaTime, bool isServer)
		{
			Tick = tick;
			Time = time;
			DeltaTime = deltaTime;
			IsServer = isServer;
			Stage = 0;
		}

		/// <summary>Builds a tick context for a stage run.</summary>
		public TickContext(uint tick, double time, float deltaTime, bool isServer, int stage)
		{
			Tick = tick;
			Time = time;
			DeltaTime = deltaTime;
			IsServer = isServer;
			Stage = stage;
		}

		/// <summary>This context, inside <paramref name="stage"/>.</summary>
		public TickContext AtStage(int stage) => new TickContext(Tick, Time, DeltaTime, IsServer, stage);
	}

	/// <summary>
	/// One behaviour, run over every entity holding the components it needs, once per tick: regeneration over
	/// everything with a resource and a regeneration rate, expiry over everything with a lifetime.
	/// </summary>
	/// <remarks>
	/// A system holds no per-entity state of its own (that is what components are for), so the same system
	/// serves one entity or ten thousand. It reads and writes components through the world's stores and asks for
	/// structural changes through <see cref="World.Commands"/>.
	/// </remarks>
	public abstract class GameSystem
	{
		/// <summary>When in the tick it runs.</summary>
		public abstract SystemPhase Phase { get; }

		/// <summary>Position within its phase (or its stage); lower runs first.</summary>
		public virtual int Order => 0;

		/// <summary>
		/// 0 (the default) to run in the tick's phase walk; any other value names a stage the host runs at a point of its
		/// own choosing (<see cref="SystemScheduler.RunStage"/>), such as between two halves of the characters' tick.
		/// </summary>
		/// <remarks>
		/// Stages exist for work that has to sit at a fixed point inside something the engine runs, where a phase cannot
		/// reach: a batch that steps every character's movement after each has gathered its input, for instance. Core gives
		/// stage numbers no meaning; the host that runs them defines them. A staged system's <see cref="Phase"/> is unused.
		/// </remarks>
		public virtual int Stage => 0;

		/// <summary>
		/// A second stage this system also runs at, or 0 for none: for a staged system that serves two points of the tick
		/// with the same rules, such as the players' state stage and the NPCs' (<see cref="NpcStepRules.Stage"/>). It runs
		/// there in its <see cref="Order"/> among that stage's systems. Unused when <see cref="Stage"/> is 0.
		/// </summary>
		public virtual int SecondStage => 0;

		/// <summary>True when the system runs at <paramref name="stage"/> (a number other than 0).</summary>
		/// <param name="stage">A stage number.</param>
		/// <returns>Whether <see cref="Stage"/> or <see cref="SecondStage"/> names it.</returns>
		public bool RunsAtStage(int stage) => stage != 0 && Stage != 0 && (Stage == stage || SecondStage == stage);

		/// <summary>
		/// A native version of this system's loop an engine adapter attached (a Burst job over the pinned stores), or null.
		/// A system that supports one asks it first (<see cref="TryRunNative"/>) and runs its own loop when it declines.
		/// </summary>
		public INativeKernel Native { get; set; }

		/// <summary>
		/// Runs <see cref="Native"/> in place of this tick's loop. False when there is none or it declined (no native
		/// support on this platform, or a nested call): the system then runs its own, managed loop.
		/// </summary>
		/// <param name="world">The world the system runs in.</param>
		/// <param name="tick">The tick.</param>
		/// <returns>True when the native loop did the tick's work.</returns>
		protected bool TryRunNative(World world, in TickContext tick)
		{
			INativeKernel native = Native;
			return native != null && native.TryRun(this, world, in tick);
		}

		/// <summary>The name used in profiling and logs.</summary>
		public virtual string Name => GetType().Name;

		/// <summary>Called once when the system is added to a scheduler with its world.</summary>
		public virtual void OnAdded(World world)
		{
		}

		/// <summary>Does this tick's work.</summary>
		public abstract void Update(World world, in TickContext tick);
	}

	/// <summary>Told when each system starts and ends, so an engine adapter can time it (profiler markers).</summary>
	public interface ISystemProfiler
	{
		/// <summary>A system is about to run.</summary>
		void Begin(GameSystem system);

		/// <summary>The system has finished.</summary>
		void End(GameSystem system);
	}
}
