using System.Collections;
using System.Collections.Generic;
using FishMMO.Server.Core;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Several scene servers started from one build folder: each names its own files, and the environment replaces the keys
	/// that must differ between them without touching the shared configuration file.
	/// </summary>
	public class ServerInstanceTests
	{
		[Test]
		public void FileName_Unnamed_IsUnchanged()
		{
			Assert.AreEqual("simulate.request", ServerInstance.FileName("simulate.request", null));
			Assert.AreEqual("simulate.request", ServerInstance.FileName("simulate.request", "  "));
		}

		[Test]
		public void FileName_Named_GoesBeforeTheExtension()
		{
			Assert.AreEqual("simulate-2.request", ServerInstance.FileName("simulate.request", "2"));
			Assert.AreEqual("heap-report-1-b.txt", ServerInstance.FileName("heap-report-1.txt", "b"));
			Assert.AreEqual("noextension-2", ServerInstance.FileName("noextension", "2"));
			Assert.AreEqual(".hidden-2", ServerInstance.FileName(".hidden", "2"));
		}

		[Test]
		public void FileName_KeepsOnlyCharactersSafeInAFileName()
		{
			Assert.AreEqual("simulate-two_2.request", ServerInstance.FileName("simulate.request", " t/w\\o_2 "));
			Assert.AreEqual("simulate.request", ServerInstance.FileName("simulate.request", "../"));
		}

		[Test]
		public void Overrides_TakeOnlyPrefixedVariables_InKeyOrder()
		{
			Hashtable environment = new Hashtable
			{
				["FISHMMO_CFG_Port"] = "7791",
				["FISHMMO_CFG_ServerName"] = " Scene Server 2 ",
				["FISHMMO_CFG_"] = "no key",
				["FISHMMO_CFG_Empty"] = "",
				["FISHMMO_SERVER_INSTANCE"] = "2",
				["PATH"] = "/usr/bin",
			};
			List<KeyValuePair<string, string>> overrides = ServerInstance.Overrides(environment);
			CollectionAssert.AreEqual(new[]
			{
				new KeyValuePair<string, string>("Empty", ""),
				new KeyValuePair<string, string>("Port", "7791"),
				new KeyValuePair<string, string>("ServerName", "Scene Server 2"),
			}, overrides);
		}

		[Test]
		public void Overrides_NoEnvironment_IsEmpty()
		{
			Assert.IsEmpty(ServerInstance.Overrides(null));
		}
	}
}
