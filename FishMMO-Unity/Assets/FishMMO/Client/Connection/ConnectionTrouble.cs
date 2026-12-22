using System;
using System.Collections.Generic;
using System.Diagnostics;
using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Transports;

namespace FishMMO.Client
{
	/// <summary>What went wrong with a connection that failed before the server said anything.</summary>
	public enum ConnectionTroubleKind
	{
		/// <summary>Nothing to explain: no attempt, or the server answered.</summary>
		None,
		/// <summary>The connection never opened: QUIC/UDP blocked, the certificate refused, or the server unreachable.</summary>
		NeverOpened,
		/// <summary>It opened, but the server never sent anything.</summary>
		NoAnswer,
	}

	/// <summary>How the client's last connection attempt went, as <see cref="ConnectionTrouble"/> watched it.</summary>
	public struct ClientConnectDiagnosis
	{
		/// <summary>True once the client has started a connection.</summary>
		public bool Attempted;
		/// <summary>True when the transport reported the connection open (the QUIC session and its WebTransport request done).</summary>
		public bool Opened;
		/// <summary>From the start of the attempt to the open, milliseconds, or -1 when it never opened.</summary>
		/// <remarks>Read on the network loop, so a frame's wait is in it; for the log, not for deciding anything.</remarks>
		public double OpenMilliseconds;
		/// <summary>True when the network manager received anything from the server during the attempt.</summary>
		public bool ServerDataReceived;

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"attempted={Attempted}, opened={Opened}" + (Opened ? $" after {OpenMilliseconds:0} ms" : string.Empty) + $", server data={ServerDataReceived}";
		}
	}

	/// <summary>
	/// Explains a sign-in connection that failed before the login server answered, and links the
	/// player to the connection help page.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The game connects only over QUIC (WebTransport), with no fallback. Players whose security
	/// software or network blocks it otherwise see a generic "could not sign in". This watches the
	/// client's own connection attempts (<see cref="Watch"/>) through the network manager: whether
	/// the transport reported the connection open, and whether the network manager received any
	/// packet from the server since the attempt began. It turns that into an explanation.
	/// </para>
	/// <para>
	/// The transport does not say why a connect failed, so a refused certificate (something
	/// between presenting its own) reads as a connection that never opened, and a connection
	/// answered on this machine reads as one the server never answered; the messages for those two
	/// name security software that scans encrypted traffic as a likely cause.
	/// </para>
	/// </remarks>
	public static class ConnectionTrouble
	{
		/// <summary>The help page, relative to the play host.</summary>
		public const string HelpPath = "/help/connection.html";

		/// <summary>The accept button's label on a trouble notice.</summary>
		public const string HelpButtonLabel = "Get help";

		private const string LogCategory = "ConnectionTrouble";

		/// <summary>Help-page sections by a fragment of the product name Security Center reports.</summary>
		private static readonly (string fragment, string anchor, string displayName)[] Products =
		{
			("ESET", "eset", "ESET"),
			("Kaspersky", "kaspersky", "Kaspersky"),
			("Bitdefender", "bitdefender", "Bitdefender"),
			("Norton", "norton", "Norton"),
			("Avast", "avast-avg", "Avast"),
			("AVG", "avast-avg", "AVG"),
			("McAfee", "mcafee", "McAfee"),
			("Malwarebytes", "malwarebytes", "Malwarebytes"),
		};

		/// <summary>The network manager whose client connection attempts are watched, or null.</summary>
		private static CoreManager watched;
		/// <summary>The attempt in progress or last made.</summary>
		private static ClientConnectDiagnosis attempt;
		/// <summary>The network manager's received-bytes total when the attempt began.</summary>
		private static long receivedAtAttempt;
		/// <summary>Times the attempt from its start to its open.</summary>
		private static readonly Stopwatch openTimer = new Stopwatch();

		/// <summary>
		/// Starts watching the client connection attempts of <paramref name="networkManager"/>, in place of any watched
		/// before. Call once the client's network manager exists, before its first connection.
		/// </summary>
		public static void Watch(CoreManager networkManager)
		{
			Unwatch();
			if (networkManager == null)
			{
				return;
			}
			watched = networkManager;
			watched.TransportManager.ConnectionLocalStateChanged += OnConnectionLocalStateChanged;
		}

		/// <summary>Stops watching. Safe to call when nothing is watched.</summary>
		public static void Unwatch()
		{
			if (watched != null && !watched.IsDeinitialized)
			{
				watched.TransportManager.ConnectionLocalStateChanged -= OnConnectionLocalStateChanged;
			}
			watched = null;
			attempt = default;
			openTimer.Reset();
		}

		/// <summary>Follows the client's own link: an attempt begins when it starts connecting and opens when it connects.</summary>
		private static void OnConnectionLocalStateChanged(ConnectionStateChange connectionStateChange)
		{
			if (connectionStateChange.NetworkRole != NetworkRole.Client || connectionStateChange.Connection == null || watched == null)
			{
				return;
			}
			switch (connectionStateChange.Connection.LocalState)
			{
				case LocalConnectionState.Connecting:
					attempt = new ClientConnectDiagnosis { Attempted = true, OpenMilliseconds = -1.0 };
					receivedAtAttempt = watched.TransportManager.TotalBytesReceived;
					openTimer.Restart();
					break;
				case LocalConnectionState.Connected:
					if (attempt.Attempted && !attempt.Opened)
					{
						attempt.Opened = true;
						attempt.OpenMilliseconds = openTimer.Elapsed.TotalMilliseconds;
					}
					break;
			}
		}

		/// <summary>How the last connection attempt went, read now.</summary>
		public static ClientConnectDiagnosis LastAttempt()
		{
			ClientConnectDiagnosis diagnosis = attempt;
			if (diagnosis.Attempted && watched != null)
			{
				diagnosis.ServerDataReceived = watched.TransportManager.TotalBytesReceived > receivedAtAttempt;
			}
			return diagnosis;
		}

		/// <summary>Classifies a diagnosis. Pure, for tests.</summary>
		public static ConnectionTroubleKind Classify(ClientConnectDiagnosis diagnosis)
		{
			if (!diagnosis.Attempted || diagnosis.ServerDataReceived)
			{
				return ConnectionTroubleKind.None;
			}
			return diagnosis.Opened ? ConnectionTroubleKind.NoAnswer : ConnectionTroubleKind.NeverOpened;
		}

		/// <summary>
		/// The first recognised antivirus product among <paramref name="names"/>, as its help-page anchor and display name.
		/// </summary>
		/// <remarks>
		/// Microsoft Defender is skipped: it registers alongside every other product and does not
		/// inspect connections. Pure, for tests.
		/// </remarks>
		public static bool TryMatchProduct(IReadOnlyList<string> names, out string anchor, out string displayName)
		{
			anchor = null;
			displayName = null;
			if (names == null)
			{
				return false;
			}
			foreach (string name in names)
			{
				if (string.IsNullOrEmpty(name))
				{
					continue;
				}
				foreach (var product in Products)
				{
					if (name.IndexOf(product.fragment, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						anchor = product.anchor;
						displayName = product.displayName;
						return true;
					}
				}
			}
			return false;
		}

		/// <summary>The help-page link for <paramref name="kind"/>, pointing at the product's section when one is known.</summary>
		public static string HelpUrl(string playHost, ConnectionTroubleKind kind, string productAnchor)
		{
			string anchor = !string.IsNullOrEmpty(productAnchor)
				? productAnchor
				: kind == ConnectionTroubleKind.NeverOpened ? "blocked" : "security-software";
			return "https://" + playHost + HelpPath + "#" + anchor;
		}

		/// <summary>The player-facing explanation. <paramref name="productName"/> is the detected antivirus, or null.</summary>
		/// <param name="kind">What went wrong.</param>
		/// <param name="productName">The detected antivirus, or null.</param>
		/// <param name="helpLink">Whether the notice carries the help button the text refers to.</param>
		public static string Message(ConnectionTroubleKind kind, string productName, bool helpLink = true)
		{
			string product = string.IsNullOrEmpty(productName)
				? string.Empty
				: $"\n\nWindows reports that {productName} is installed." +
					(helpLink ? $" Press {HelpButtonLabel} for steps to let the game through it." : string.Empty);
			string generic = string.IsNullOrEmpty(productName) && helpLink
				? $"\n\nPress {HelpButtonLabel} for steps to fix it."
				: string.Empty;

			switch (kind)
			{
				case ConnectionTroubleKind.NeverOpened:
					return "Could not reach the login server.\n\n" +
						"The game connects over QUIC (UDP), and something seems to be blocking it: " +
						"antivirus or firewall software on this computer, or a school, work or public network. " +
						"Security software that scans encrypted traffic can also refuse the server's certificate. " +
						"The server may also be down for a moment." + product + generic;
				case ConnectionTroubleKind.NoAnswer:
					return "Could not sign in.\n\n" +
						"The connection to the login server opened, but the server never answered. " +
						"Make sure your client is up to date. If it keeps happening, security software that scans " +
						"web or encrypted traffic may be intercepting the game." + product + generic;
				default:
					return null;
			}
		}

		/// <summary>
		/// Explains the client's last connection attempt if it failed before the server answered.
		/// </summary>
		/// <param name="kind">What went wrong, or <see cref="ConnectionTroubleKind.None"/>.</param>
		/// <returns>True when a notice with a help link was queued.</returns>
		public static bool TryNotify(out ConnectionTroubleKind kind)
		{
			ClientConnectDiagnosis diagnosis = LastAttempt();
			kind = Classify(diagnosis);
			if (kind == ConnectionTroubleKind.None)
			{
				return false;
			}

			TryMatchProduct(InstalledSecuritySoftware.AntivirusNames, out string anchor, out string productName);
			Log.Info(LogCategory, $"Sign-in connection failed before the server answered: {kind} ({diagnosis})" +
				(productName != null ? $"; antivirus {productName}" : string.Empty));

			string playHost = string.IsNullOrEmpty(HostConfig.PlayHost) ? HostConfig.RootDomain : HostConfig.PlayHost;
			if (string.IsNullOrEmpty(playHost))
			{
				LoginNotice.Show(Message(kind, productName, helpLink: false));
				return true;
			}
			LoginNotice.Show(Message(kind, productName), HelpUrl(playHost, kind, anchor), HelpButtonLabel);
			return true;
		}
	}
}
