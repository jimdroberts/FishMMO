using System.IO;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Keeps the removed runtime prediction-mode switch from coming back unnoticed.
	/// </summary>
	[TestFixture]
	public class PrefabNetworkAuthoringTests
	{
		[Test]
		public void PredictionModeController_IsGone()
		{
			/* The runtime interpolated/forwarded switch was deleted: it lived on no prefab, it
			 * could not actually stop a NetworkTransform (the component sends from a TimeManager
			 * subscription and receives through an RPC, neither of which checks `enabled`), and the
			 * project policy is that forwarding stays off. Anything reviving it should do so
			 * deliberately, not by leaving the old file around. */
			string path = Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/PredictionModeController.cs");
			LogAssert.IsTrue(!ProjectFiles.Exists(path),
				"PredictionModeController.cs is back. State forwarding stays off everywhere; see " +
				"NetworkObject.SetStateForwarding's FISHMMO EDIT comment before reintroducing a switch.");
		}
	}
}
