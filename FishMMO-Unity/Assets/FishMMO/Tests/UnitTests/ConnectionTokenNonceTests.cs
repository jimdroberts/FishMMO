using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using FishMMO.Server.Implementation;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Connection tokens carry a random nonce. A token used to be a pure function of the client's IP and its expiry second,
	/// so two clients behind one address signing in within the same second got the same token, and the game server (which
	/// accepts each token signature once) refused the second as a replay.
	/// </summary>
	[TestFixture]
	public class ConnectionTokenNonceTests
	{
		private static readonly byte[] Key = Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef");

		private FieldInfo keyMapField;
		private object savedKeyMap;

		[SetUp]
		public void SetUp()
		{
			keyMapField = typeof(BaseServerAuthenticator).GetField("s_dbConnectionTokenKeyMap", BindingFlags.NonPublic | BindingFlags.Static);
			Assert.IsNotNull(keyMapField, "the connection token key map field");
			savedKeyMap = keyMapField.GetValue(null);
			keyMapField.SetValue(null, new Dictionary<string, byte[]> { { "shared", Key } });
		}

		[TearDown]
		public void TearDown()
		{
			keyMapField.SetValue(null, savedKeyMap);
		}

		[Test]
		public void TwoTokens_ForOneIpInOneSecond_Differ()
		{
			long expiry = DateTimeOffset.UtcNow.AddSeconds(60).ToUnixTimeSeconds();
			string a = BaseServerAuthenticator.ConnectionTokenPayload("", "203.0.113.5", expiry, BaseServerAuthenticator.NewConnectionTokenNonce());
			string b = BaseServerAuthenticator.ConnectionTokenPayload("", "203.0.113.5", expiry, BaseServerAuthenticator.NewConnectionTokenNonce());
			Assert.AreNotEqual(a, b);
		}

		[Test]
		public void Nonce_IsBase64Url_WithoutTheSeparators()
		{
			for (int i = 0; i < 200; i++)
			{
				string nonce = BaseServerAuthenticator.NewConnectionTokenNonce();
				Assert.AreEqual(16, nonce.Length, "12 bytes, base64url, unpadded");
				StringAssert.DoesNotContain("|", nonce);
				StringAssert.DoesNotContain(".", nonce);
				StringAssert.DoesNotContain("=", nonce);
			}
		}

		[TestCase("203.0.113.5|1700000000|AbC-_x", 1700000000)]
		[TestCase("203.0.113.5|1700000000", 1700000000)]
		[TestCase("shared:2001:db8::1|1700000000|n", 1700000000)]
		public void Expiry_IsRead_WithOrWithoutANonce(string payload, long expected)
		{
			Assert.IsTrue(BaseServerAuthenticator.TryReadConnectionTokenExpiry(payload, payload.IndexOf('|'), out long expiry));
			Assert.AreEqual(expected, expiry);
		}

		[Test]
		public void Expiry_NotANumber_IsRefused()
		{
			const string payload = "203.0.113.5|soon|n";
			Assert.IsFalse(BaseServerAuthenticator.TryReadConnectionTokenExpiry(payload, payload.IndexOf('|'), out _));
		}

		[TestCase("203.0.113.5")]
		[TestCase("2001:db8::1")]
		public void ATokenWithANonce_VerifiesToItsIp(string ip)
		{
			long expiry = DateTimeOffset.UtcNow.AddSeconds(60).ToUnixTimeSeconds();
			string token = Sign(BaseServerAuthenticator.ConnectionTokenPayload("", ip, expiry, BaseServerAuthenticator.NewConnectionTokenNonce()));
			Assert.AreEqual(ip, Verify(token, out string reason), reason);
		}

		[Test]
		public void AnOlderTokenWithoutANonce_StillVerifies()
		{
			long expiry = DateTimeOffset.UtcNow.AddSeconds(60).ToUnixTimeSeconds();
			string token = Sign($"203.0.113.5|{expiry}");
			Assert.AreEqual("203.0.113.5", Verify(token, out string reason), reason);
		}

		[Test]
		public void AnExpiredTokenWithANonce_IsRefused()
		{
			long expiry = DateTimeOffset.UtcNow.AddSeconds(-5).ToUnixTimeSeconds();
			string token = Sign(BaseServerAuthenticator.ConnectionTokenPayload("", "203.0.113.5", expiry, "n"));
			Assert.IsNull(Verify(token, out _));
		}

		[Test]
		public void ATamperedNonce_IsRefused()
		{
			long expiry = DateTimeOffset.UtcNow.AddSeconds(60).ToUnixTimeSeconds();
			string signed = Sign(BaseServerAuthenticator.ConnectionTokenPayload("", "203.0.113.5", expiry, "aaaa"));
			string other = Sign(BaseServerAuthenticator.ConnectionTokenPayload("", "203.0.113.5", expiry, "bbbb"));
			string forged = other.Substring(0, other.LastIndexOf('.')) + signed.Substring(signed.LastIndexOf('.'));
			Assert.IsNull(Verify(forged, out _));
		}

		private static string Sign(string payloadText)
		{
			byte[] payload = Encoding.UTF8.GetBytes(payloadText);
			byte[] signature;
			using (var hmac = new HMACSHA256(Key))
			{
				signature = hmac.ComputeHash(payload);
			}
			return $"{Base64Url(payload)}.{Base64Url(signature)}";
		}

		private static string Base64Url(byte[] value) =>
			Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

		private static string Verify(string token, out string reason)
		{
			MethodInfo verify = typeof(BaseServerAuthenticator).GetMethod("TryVerifyStatelessConnectionToken", BindingFlags.NonPublic | BindingFlags.Static);
			Assert.IsNotNull(verify, "the token verifier");
			object[] args = { token, null };
			string ip = (string)verify.Invoke(null, args);
			reason = (string)args[1];
			return ip;
		}
	}
}
