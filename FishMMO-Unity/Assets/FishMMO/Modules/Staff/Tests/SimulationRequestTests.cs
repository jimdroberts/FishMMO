using System.IO;
using FishMMO.Server.Implementation.World.SceneServer;
using NUnit.Framework;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>
	/// A simulate run requested by a file beside the server executable, so a bot load test measures itself with nobody
	/// logged in and no account holding admin rights for it.
	/// </summary>
	[TestFixture]
	public class SimulationRequestTests
	{
		private string folder;

		[SetUp]
		public void SetUp()
		{
			folder = Path.Combine(Path.GetTempPath(), "fishmmo-simulate-request-" + System.Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(folder))
			{
				Directory.Delete(folder, true);
			}
		}

		[Test]
		public void ARequest_IsReadOnce_ThenGone()
		{
			string path = Path.Combine(folder, StaffSystem.SimulationRequestFileName);
			File.WriteAllText(path, "  0 300\n");

			Assert.IsTrue(StaffSystem.TryTakeSimulationRequest(path, out string arguments));
			Assert.AreEqual("0 300", arguments, "the /admin simulate arguments, trimmed");
			Assert.IsFalse(File.Exists(path), "taken: a request runs once");
			Assert.IsFalse(StaffSystem.TryTakeSimulationRequest(path, out _), "nothing left for the next look");
		}

		[Test]
		public void NoFile_IsNoRequest()
		{
			Assert.IsFalse(StaffSystem.TryTakeSimulationRequest(Path.Combine(folder, "missing"), out string arguments));
			Assert.IsNull(arguments);
		}

		[Test]
		public void TheFileSitsBesideTheExecutable_AndIsPolledEveryUpdate()
		{
			StringAssert.EndsWith(StaffSystem.SimulationRequestFileName, StaffSystem.SimulationRequestPath());
			string staff = File.ReadAllText("Assets/FishMMO/Modules/Staff/Server/StaffSystem.cs");
			StringAssert.Contains("PollSimulationRequest(deltaTime);", staff);
			string simulation = File.ReadAllText("Assets/FishMMO/Modules/Staff/Server/StaffSystem.AdminCommands.Simulation.cs");
			StringAssert.Contains("StartSimulation(character, arguments, character.GameObject.scene, character.Transform.position, character.CharacterName);", simulation,
				"the chat command and the request file run the same simulation");
		}
	}
}
