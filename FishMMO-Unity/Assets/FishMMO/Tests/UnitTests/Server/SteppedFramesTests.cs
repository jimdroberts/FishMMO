using System.Diagnostics;
using FishMMO.Server.Implementation;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>Frames of one tick each with a load test's clients between them (<see cref="SteppedFrames"/>).</summary>
	[TestFixture]
	public class SteppedFramesTests
	{
		[TearDown]
		public void TearDown() => SteppedFrames.Stop();

		[Test]
		public void AFrameIsOneTick_HoweverLongTheTurnAfterItTakes()
		{
			int turns = 0;
			SteppedFrames.Start(20u, () => { turns++; System.Threading.Thread.Sleep(80); });
			Assert.IsTrue(SteppedFrames.IsOn);
			Assert.AreEqual(0.05f, Time.captureDeltaTime, 1e-6f, "the game's own updates are told a tick too");
			double from = SteppedFrames.NowSeconds, held = SteppedFrames.HeldSeconds;
			for (int i = 0; i < 3; i++)
			{
				Assert.AreEqual(50f, SteppedFrames.FrameMilliseconds(), 1e-3f);
				SteppedFrames.EndFrame();
			}
			Assert.AreEqual(3, turns);
			Assert.AreEqual(0.15, SteppedFrames.NowSeconds - from, 1e-9, "the turns take none of the game's time");
			Assert.GreaterOrEqual(SteppedFrames.HeldSeconds - held, 0.24, "and what they took is told apart");
		}

		[Test]
		public void AShortFrame_WaitsOutItsTick_SoTheGameNeverRunsFast()
		{
			SteppedFrames.Start(20u, () => { });
			Stopwatch clock = Stopwatch.StartNew();
			SteppedFrames.EndFrame();
			SteppedFrames.EndFrame();
			Assert.GreaterOrEqual(clock.ElapsedMilliseconds, 90);
		}

		[Test]
		public void TheClock_RunsOn_AsItGoesBackToTheWallClock()
		{
			double before = SteppedFrames.NowSeconds;
			SteppedFrames.Start(20u, () => System.Threading.Thread.Sleep(120));
			SteppedFrames.EndFrame();
			double stepped = SteppedFrames.NowSeconds;
			SteppedFrames.Stop();
			Assert.IsFalse(SteppedFrames.IsOn);
			Assert.AreEqual(0f, Time.captureDeltaTime);
			Assert.GreaterOrEqual(stepped, before + 0.05);
			Assert.AreEqual(stepped, SteppedFrames.NowSeconds, 0.05, "no jump over what the turns took");
		}
	}
}
