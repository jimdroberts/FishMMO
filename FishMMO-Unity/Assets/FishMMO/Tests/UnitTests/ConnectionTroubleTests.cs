using FishMMO.Client;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Proofs for explaining a sign-in connection that failed before the login server answered.
	/// </summary>
	/// <remarks>
	/// The game connects only over QUIC. A blocked network, or security software that refuses the server's certificate,
	/// never opens the connection at all; a connection that opens and then hears nothing from the server is the other
	/// shape. Each gets its own explanation and its own section of the help page.
	/// </remarks>
	public class ConnectionTroubleTests
	{
		private static ClientConnectDiagnosis Diagnosis(bool opened, double openMs = -1.0, bool serverData = false, bool attempted = true)
		{
			return new ClientConnectDiagnosis
			{
				Attempted = attempted,
				Opened = opened,
				OpenMilliseconds = openMs,
				ServerDataReceived = serverData,
			};
		}

		[Test]
		public void NoAttempt_IsNothingToExplain()
		{
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(default));
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(Diagnosis(false, attempted: false)));
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(Diagnosis(true, 12.0, attempted: false)),
				"an open with no attempt behind it is not this client's attempt");
		}

		[Test]
		public void AnyServerData_IsNothingToExplain()
		{
			// The server spoke, so whatever followed is its own explanation, even a fast open on a LAN.
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(Diagnosis(true, 0.4, serverData: true)));
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(Diagnosis(true, 40, serverData: true)));
			Assert.AreEqual(ConnectionTroubleKind.None, ConnectionTrouble.Classify(Diagnosis(false, serverData: true)),
				"data from the server means it answered, whatever the open said");
		}

		[Test]
		public void NeverOpened_IsBlocked()
		{
			Assert.AreEqual(ConnectionTroubleKind.NeverOpened, ConnectionTrouble.Classify(Diagnosis(false)));
		}

		[Test]
		public void OpenedWithSilence_IsNoAnswer_HoweverFastItOpened()
		{
			// The transport does not say who answered the open, so a fast one and a normal one read the same.
			Assert.AreEqual(ConnectionTroubleKind.NoAnswer, ConnectionTrouble.Classify(Diagnosis(true, 1.0)));
			Assert.AreEqual(ConnectionTroubleKind.NoAnswer, ConnectionTrouble.Classify(Diagnosis(true, 85)));
		}

		[Test]
		public void TheDiagnosis_ReadsWellInTheLog()
		{
			StringAssert.Contains("attempted=True, opened=True after 85 ms, server data=False", Diagnosis(true, 85).ToString());
			StringAssert.Contains("attempted=True, opened=False, server data=False", Diagnosis(false).ToString());
		}

		[Test]
		public void Products_MatchSecurityCenterNames()
		{
			AssertProduct("ESET Security", "eset", "ESET");
			AssertProduct("ESET NOD32 Antivirus", "eset", "ESET");
			AssertProduct("Kaspersky Premium", "kaspersky", "Kaspersky");
			AssertProduct("Bitdefender Antivirus", "bitdefender", "Bitdefender");
			AssertProduct("Norton 360", "norton", "Norton");
			AssertProduct("Avast Antivirus", "avast-avg", "Avast");
			AssertProduct("AVG Antivirus", "avast-avg", "AVG");
			AssertProduct("McAfee VirusScan", "mcafee", "McAfee");
			AssertProduct("Malwarebytes", "malwarebytes", "Malwarebytes");
		}

		[Test]
		public void Defender_AndUnknownProducts_AreNotNamed()
		{
			Assert.IsFalse(ConnectionTrouble.TryMatchProduct(new[] { "Windows Defender" }, out _, out _));
			Assert.IsFalse(ConnectionTrouble.TryMatchProduct(new[] { "Microsoft Defender Antivirus" }, out _, out _));
			Assert.IsFalse(ConnectionTrouble.TryMatchProduct(new[] { "Some Other Shield" }, out _, out _));
			Assert.IsFalse(ConnectionTrouble.TryMatchProduct(new string[] { null, string.Empty }, out _, out _));
			Assert.IsFalse(ConnectionTrouble.TryMatchProduct(null, out _, out _));

			// Defender listed first does not hide the product that matters.
			Assert.IsTrue(ConnectionTrouble.TryMatchProduct(new[] { "Windows Defender", "ESET Security" }, out string anchor, out _));
			Assert.AreEqual("eset", anchor);
		}

		[Test]
		public void HelpUrl_PicksTheSection()
		{
			Assert.AreEqual("https://play.example.com/help/connection.html#eset",
				ConnectionTrouble.HelpUrl("play.example.com", ConnectionTroubleKind.NoAnswer, "eset"));
			Assert.AreEqual("https://play.example.com/help/connection.html#eset",
				ConnectionTrouble.HelpUrl("play.example.com", ConnectionTroubleKind.NeverOpened, "eset"));
			Assert.AreEqual("https://play.example.com/help/connection.html#blocked",
				ConnectionTrouble.HelpUrl("play.example.com", ConnectionTroubleKind.NeverOpened, null));
			Assert.AreEqual("https://play.example.com/help/connection.html#security-software",
				ConnectionTrouble.HelpUrl("play.example.com", ConnectionTroubleKind.NoAnswer, null));
		}

		[Test]
		public void Message_MentionsTheButtonOnlyWhenThereIsOne()
		{
			foreach (ConnectionTroubleKind kind in new[] { ConnectionTroubleKind.NeverOpened, ConnectionTroubleKind.NoAnswer })
			{
				StringAssert.Contains(ConnectionTrouble.HelpButtonLabel, ConnectionTrouble.Message(kind, null), kind.ToString());
				StringAssert.Contains("ESET", ConnectionTrouble.Message(kind, "ESET"), kind.ToString());
				StringAssert.Contains(ConnectionTrouble.HelpButtonLabel, ConnectionTrouble.Message(kind, "ESET"), kind.ToString());
				StringAssert.DoesNotContain(ConnectionTrouble.HelpButtonLabel,
					ConnectionTrouble.Message(kind, "ESET", helpLink: false), kind.ToString());
				StringAssert.DoesNotContain(ConnectionTrouble.HelpButtonLabel,
					ConnectionTrouble.Message(kind, null, helpLink: false), kind.ToString());
			}
			StringAssert.Contains("QUIC", ConnectionTrouble.Message(ConnectionTroubleKind.NeverOpened, null), "a blocked connection names what is blocked");
			StringAssert.Contains("never answered", ConnectionTrouble.Message(ConnectionTroubleKind.NoAnswer, null));
			Assert.IsNull(ConnectionTrouble.Message(ConnectionTroubleKind.None, null));
		}

		private static void AssertProduct(string reported, string anchor, string display)
		{
			Assert.IsTrue(ConnectionTrouble.TryMatchProduct(new[] { reported }, out string a, out string d), reported);
			Assert.AreEqual(anchor, a, reported);
			Assert.AreEqual(display, d, reported);
		}
	}
}
