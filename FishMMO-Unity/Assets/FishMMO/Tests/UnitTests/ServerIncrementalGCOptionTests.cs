using NUnit.Framework;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server build's garbage collector switch: incremental unless the variable says "off", so an unset or
	/// mistyped value never builds a server that freezes while it collects.
	/// </summary>
	public class ServerIncrementalGCOptionTests
	{
		[TestCase(null, true)]
		[TestCase("", true)]
		[TestCase("on", true)]
		[TestCase("offf", true)]
		[TestCase("off", false)]
		[TestCase(" OFF ", false)]
		[TestCase("Off", false)]
		public void OnlyOff_TurnsIncrementalOff(string value, bool incremental)
		{
			Assert.AreEqual(incremental, BuildEnvironmentOptions.ServerIncrementalGC(value));
		}
	}
}
