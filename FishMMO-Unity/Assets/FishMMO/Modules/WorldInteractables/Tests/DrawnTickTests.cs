using FishMMO.Shared;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What is drawn from the shared tick (a swinging door, the sky, another player's projectile) moves on with every frame by
	/// that frame's own time, and never back.
	/// </summary>
	[TestFixture]
	public class DrawnTickTests
	{
		private const uint TickRate = 20u;

		/// <summary>The network's own frame driver, in the two halves a game frame has: the game draws between them.</summary>
		private sealed class Loop : INetworkLoopStepProvider
		{
			private readonly NetworkLoopStepDriver driver = new NetworkLoopStepDriver();
			public bool IsStarted { get; private set; }
			public bool IsTickFrame => driver.IsTickFrame;
			public void Initialize(NetworkLoopManager manager) => driver.Initialize(manager, 1000f / manager.TickRate);
			public void OnTickRateChanged(NetworkLoopManager manager) => Initialize(manager);
			public void Start() => IsStarted = true;
			public void Stop() => IsStarted = false;
			public void Return() { }
			public void Early(float milliseconds) => driver.AdvanceEarly(milliseconds, true);
			public void Late(float milliseconds) => driver.AdvanceLate(milliseconds, true);
		}

		[Test]
		public void TheDrawnTick_MovesOnByEachFramesTime([Values(5f, 7.3f, 16.6f, 33f, 50f, 70f)] float frame)
		{
			var loop = new Loop();
			var coreManager = new CoreManager(TickRate, loop);
			try
			{
				NetworkLoopManager time = coreManager.NetworkLoopManager;
				double passes = frame * TickRate / 1000.0;
				double last = 0.0;
				int jumpsOfTheOldSum = 0;
				double lastOldSum = 0.0;
				// Until the loop has run its first tick, the tick on screen reads as the one it starts at: there is nothing before it.
				uint start = time.Tick;
				int compared = 0;
				for (int i = 0; i < 200; i++)
				{
					loop.Early(frame);
					bool running = compared > 0 || time.Tick != start;
					double drawn = time.DrawnTick();
					double oldSum = time.Tick + (double)time.SubtickPercentage;
					loop.Late(frame);
					if (running)
					{
						compared++;
						Assert.AreEqual(passes, drawn - last, 1e-3, $"frame {i}, tick {time.Tick}");
						jumpsOfTheOldSum += System.Math.Abs(oldSum - lastOldSum - passes) > 0.5 ? 1 : 0;
					}
					last = drawn;
					lastOldSum = oldSum;
				}
				Assert.Greater(compared, 180, "nearly every frame was compared");
				if (passes < 0.5)
				{
					Assert.Greater(jumpsOfTheOldSum, 10, "tick plus fraction is a tick early on every frame that runs one");
				}
			}
			finally
			{
				coreManager.Deinitialize();
			}
		}

		[Test]
		public void AnEstimateThatStepsATick_IsDrawnWithoutAJerk([Values(-1.0, 1.0)] double step)
		{
			const double Passes = 1.0 / 3.0;
			DrawnTickClock clock = default;
			double shared = 100.0;
			clock.Advance(shared, Passes);
			Assert.AreEqual(100.0, clock.Tick, "it starts where the shared tick is");
			for (int i = 0; i < 60; i++)
			{
				shared += Passes + (i == 10 ? step : 0.0);
				double before = clock.Tick;
				clock.Advance(shared, Passes);
				double moved = clock.Tick - before;
				Assert.GreaterOrEqual(moved, Passes * 0.75 - 1e-9, "never back, never still");
				Assert.LessOrEqual(moved, Passes * 1.25 + 1e-9, "never a jump");
			}
			Assert.AreEqual(shared, clock.Tick, 1e-6, "and it has caught up");
		}

		[Test]
		public void FarOff_ItGoesStraightThere()
		{
			DrawnTickClock clock = default;
			clock.Advance(100.0, 0.3);
			clock.Advance(500.0, 0.3);
			Assert.AreEqual(500.0, clock.Tick);
		}
	}
}
