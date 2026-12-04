using FishMMO.Server.Implementation;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The key the initial-handshake gate uses before a connection's real IP is known. The WebTransport server reports
	/// addresses with their port ("127.0.0.1:45185"), which <see cref="System.Net.IPAddress.TryParse(string, out System.Net.IPAddress)"/>
	/// refuses: every client resolved to the key '' and all initial handshakes on a server shared one 100 ms window, so
	/// two clients connecting together had the second disconnected.
	/// </summary>
	[TestFixture]
	public class TransportRateLimitKeyTests
	{
		[TestCase("203.0.113.5:4000", "203.0.113.5")]
		[TestCase("[2001:db8::1]:4000", "2001:db8::1")]
		[TestCase("2001:db8::1", "2001:db8::1")]
		[TestCase("203.0.113.5", "203.0.113.5")]
		[TestCase("localhost:7770", "localhost")]
		[TestCase("", "")]
		public void StripPort_TakesThePortOff(string address, string expected)
		{
			Assert.AreEqual(expected, NetHelper.StripPort(address));
		}

		[Test]
		public void StripPort_Null_IsNull()
		{
			Assert.IsNull(NetHelper.StripPort(null));
		}

		[TestCase("127.0.0.1:45185")]
		[TestCase("[::1]:45185")]
		[TestCase("127.0.0.1")]
		public void Loopback_WithOrWithoutPort_IsKeyedByConnection(string address)
		{
			Assert.AreEqual("conn:7", BaseServerAuthenticator.TransportRateLimitKey(address, 7));
		}

		[Test]
		public void PublicAddress_WithPort_IsKeyedByIp()
		{
			Assert.AreEqual("203.0.113.5", BaseServerAuthenticator.TransportRateLimitKey("203.0.113.5:4000", 7));
			Assert.AreEqual("2001:db8::1", BaseServerAuthenticator.TransportRateLimitKey("[2001:db8::1]:4000", 7));
		}

		[TestCase("")]
		[TestCase(null)]
		[TestCase("unknown")]
		public void MissingOrUnreadableAddress_IsKeyedByConnection(string address)
		{
			Assert.AreEqual("conn:7", BaseServerAuthenticator.TransportRateLimitKey(address, 7));
		}

		[Test]
		public void TwoLoopbackClients_NeverShareAKey()
		{
			Assert.AreNotEqual(
				BaseServerAuthenticator.TransportRateLimitKey("127.0.0.1:45185", 1),
				BaseServerAuthenticator.TransportRateLimitKey("127.0.0.1:47755", 2));
		}
	}
}
