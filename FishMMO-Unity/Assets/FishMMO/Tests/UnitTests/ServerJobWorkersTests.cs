using System;
using FishMMO.Server.Implementation;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The scene server's JobWorkerCount setting: unset keeps Unity's default; a number is clamped to what the platform allows.</summary>
	[TestFixture]
	public class ServerJobWorkersTests
	{
		[TestCase(null)]
		[TestCase("")]
		[TestCase("  ")]
		[TestCase("many")]
		public void Unset_OrNotANumber_KeepsTheDefault(string value)
		{
			Assert.IsFalse(ServerJobWorkers.TryParse(value, 11, out _));
		}

		[TestCase("0", 0)]
		[TestCase(" 2 ", 2)]
		[TestCase("11", 11)]
		[TestCase("64", 11)]
		[TestCase("-3", 0)]
		public void ANumber_IsClampedToWhatThePlatformAllows(string value, int expected)
		{
			Assert.IsTrue(ServerJobWorkers.TryParse(value, 11, out int count));
			Assert.AreEqual(expected, count);
		}

		[Test]
		public void OneWorker_WhileThereIsLittleToDo_AndNeverWithASceneOnItsWay()
		{
			double between = (ServerJobWorkers.QuietLoad + ServerJobWorkers.WakeLoad) / 2.0;
			Assert.IsTrue(ServerJobWorkers.NextQuiet(false, 0.05, false));
			Assert.IsFalse(ServerJobWorkers.NextQuiet(false, between, false), "not quiet enough to start");
			Assert.IsTrue(ServerJobWorkers.NextQuiet(true, between, false), "a small rise does not switch back and forth");
			Assert.IsFalse(ServerJobWorkers.NextQuiet(true, ServerJobWorkers.WakeLoad, false));
			Assert.IsFalse(ServerJobWorkers.NextQuiet(true, 0.0, true), "a scene is opening");
		}

		[Test]
		public void Quiet_TakesOneWorker_AndGivesTheRestBack()
		{
			int before = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
			try
			{
				ServerJobWorkers.Configure("3");
				int all = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
				ServerJobWorkers.SetQuiet(true);
				Assert.AreEqual(all > 1, ServerJobWorkers.Quiet);
				Assert.AreEqual(Math.Min(1, all), Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount);
				Assert.AreEqual(ServerJobWorkers.Quiet, FishMMO.Shared.UnityJobRunner.AlwaysInline);
				ServerJobWorkers.SetQuiet(false);
				Assert.AreEqual(all, Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount);
				Assert.IsFalse(FishMMO.Shared.UnityJobRunner.AlwaysInline);
			}
			finally
			{
				ServerJobWorkers.SetQuiet(false);
				ServerJobWorkers.Configure(before.ToString());
			}
		}
	}
}
