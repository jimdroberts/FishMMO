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
	}
}
