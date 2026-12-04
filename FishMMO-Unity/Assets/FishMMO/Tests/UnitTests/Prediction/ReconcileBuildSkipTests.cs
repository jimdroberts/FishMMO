using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The server builds a player's reconcile only on a tick it sends one: a flush tick, or a tick a one-shot report
	/// (Denied, NoSpawn) rides. Building one every tick threw half of them away at a send interval of 2.
	/// </summary>
	[TestFixture]
	public class ReconcileBuildSkipTests
	{
		private const string ControllerPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs";
		private const string AbilitiesPath = "Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.cs";

		[Test]
		public void TheSendDecision_ComesBeforeAnyControllerBuilds()
		{
			string body = SourceScanPins.Body(SourceScanPins.ReadCode(ControllerPath), "public override void CreateReconcile()");
			int decide = body.IndexOf("ShouldSendReconcile(ReconcileReportFlags(), tick, sendInterval)", System.StringComparison.Ordinal);
			int build = body.IndexOf("controllers[i].OnCreateReconcile(ref data);", System.StringComparison.Ordinal);
			LogAssert.IsTrue(decide >= 0, "the reports are asked first");
			LogAssert.IsTrue(build > decide, "nothing is built before the decision");
			int skipped = body.IndexOf("ReconcileBuildsSkipped++", System.StringComparison.Ordinal);
			int hooksOnSkip = body.IndexOf("RunServerTickHooks();", decide, System.StringComparison.Ordinal);
			LogAssert.IsTrue(hooksOnSkip > decide && hooksOnSkip < skipped, "a skipped tick still runs the once-a-tick server hooks (observer pushes)");
			LogAssert.IsTrue(body.IndexOf("RunServerTickHooks();", build, System.StringComparison.Ordinal) > build, "and so does a built one");
		}

		/// <summary>
		/// The ability controller's report bookkeeping counts ticks, so it runs every tick, built or not, and only once in a
		/// tick: the reconcile built after asking reads the same flags.
		/// </summary>
		[Test]
		public void TheReportBookkeeping_RunsOncePerTick_FromBothPaths()
		{
			string source = SourceScanPins.ReadCode(AbilitiesPath);
			StringAssert.Contains("IPredictableController, IReconcileReportSource", source);
			string advance = SourceScanPins.Body(source, "public int AdvanceReconcileReports()");
			int guard = advance.IndexOf("now == reportsAdvancedTick", System.StringComparison.Ordinal);
			int sticky = advance.IndexOf("stickyBlankTicks", System.StringComparison.Ordinal);
			LogAssert.IsTrue(guard >= 0 && sticky > guard, "a second ask in the same tick does not advance it");
			LogAssert.IsTrue(advance.Contains("serverSpawnedNothingTick = TimeManager.UNSET_TICK;"), "the no-spawn report is consumed here, every tick");
			string build = SourceScanPins.Body(source, "public void OnCreateReconcile(ref CharacterReconcileData reconcileData)");
			LogAssert.IsTrue(build.Contains("int flags = AdvanceReconcileReports();"), "the build reads the same flags");
			LogAssert.IsFalse(build.Contains("stickyBlankTicks"), "and does not advance them itself");
		}
	}
}
