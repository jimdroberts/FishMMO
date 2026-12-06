using NUnit.Framework;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server build's garbage collector switch: stop-the-world unless the variable says "on", so an unset or
	/// mistyped value always builds the measured default.
	/// </summary>
	public class ServerIncrementalGCOptionTests
	{
		[TestCase(null, false)]
		[TestCase("", false)]
		[TestCase("off", false)]
		[TestCase("onn", false)]
		[TestCase("on", true)]
		[TestCase(" ON ", true)]
		[TestCase("On", true)]
		public void OnlyOn_TurnsIncrementalOn(string value, bool incremental)
		{
			Assert.AreEqual(incremental, BuildEnvironmentOptions.ServerIncrementalGC(value));
		}
	}
}
