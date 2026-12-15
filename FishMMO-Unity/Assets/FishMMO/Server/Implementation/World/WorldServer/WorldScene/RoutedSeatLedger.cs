using System;
using System.Collections.Generic;

namespace FishMMO.Server.Implementation.World.WorldServer
{
	/// <summary>
	/// The seats held for players this world server has sent to a scene server and who have not arrived there yet, beside the
	/// seats the scene servers' claims show as taken.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A scene's reported character count is as old as its scene server's last pulse, and a player only counts once their
	/// character starts to load. Routing by that count alone, every pass of a login rush saw the same free seats and gave
	/// them out again, so a scene was filled well past its limit before its count caught up.
	/// </para>
	/// <para>
	/// A held seat ends in one of three ways: the player arrives, and is counted by their claim instead; they come back to
	/// this world server (<see cref="ReleaseAccount"/>); or the hold runs out, which frees the seat of a player who never
	/// got there. A player who did arrive but never finishes loading is the scene server's to disconnect, which hands back
	/// the claim and with it the seat.
	/// </para>
	/// <para>
	/// Thread safe: the passes for different scenes run at the same time and share their servers' room.
	/// </para>
	/// </remarks>
	public sealed class RoutedSeatLedger
	{
		/// <summary>One player sent on.</summary>
		private struct Seat
		{
			public string Account;
			/// <summary>The open-world scene row, or 0 for a private instance.</summary>
			public long SceneID;
			public long SceneServerID;
			public double SentAt;
		}

		private readonly object gate = new object();
		private readonly Dictionary<long, Seat> seatByCharacter = new Dictionary<long, Seat>();
		private readonly Dictionary<string, long> characterByAccount = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<long, int> heldByScene = new Dictionary<long, int>();
		private readonly Dictionary<long, int> heldByServer = new Dictionary<long, int>();
		private readonly Dictionary<long, int> claimedByScene = new Dictionary<long, int>();
		private readonly Dictionary<long, int> claimedByServer = new Dictionary<long, int>();
		private bool claimsKnown;

		/// <summary>Seats held now.</summary>
		public int Count
		{
			get
			{
				lock (gate)
				{
					return seatByCharacter.Count;
				}
			}
		}

		/// <summary>The characters with a held seat, to be listed one by one in the next read of the claims.</summary>
		public long[] HeldCharacters()
		{
			lock (gate)
			{
				var ids = new long[seatByCharacter.Count];
				seatByCharacter.Keys.CopyTo(ids, 0);
				return ids;
			}
		}

		/// <summary>
		/// Takes in a read of the claims: who is in the world now. Ends the seats of those who have arrived and of those whose
		/// hold has run out.
		/// </summary>
		/// <param name="claims">
		/// The claims by scene server and open-world scene (0 for a private instance): <c>CharacterID</c> 0 for a count of
		/// characters nobody asked about, otherwise one listed character.
		/// </param>
		/// <param name="now">The current monotonic reading.</param>
		/// <param name="holdSeconds">How long a seat is held for a player who does not arrive.</param>
		/// <returns>How many holds ran out.</returns>
		public int Settle(IReadOnlyList<(long SceneServerID, long SceneID, long CharacterID, int Count)> claims, double now, double holdSeconds)
		{
			lock (gate)
			{
				int expired = 0;
				List<long> ended = null;
				foreach (KeyValuePair<long, Seat> held in seatByCharacter)
				{
					if (now - held.Value.SentAt >= holdSeconds)
					{
						(ended ??= new List<long>()).Add(held.Key);
						++expired;
					}
				}
				for (int i = 0; ended != null && i < ended.Count; ++i)
				{
					RemoveHeld(ended[i]);
				}

				claimedByScene.Clear();
				claimedByServer.Clear();
				for (int i = 0; i < claims.Count; ++i)
				{
					var claim = claims[i];
					if (claim.CharacterID != 0 && seatByCharacter.TryGetValue(claim.CharacterID, out Seat seat))
					{
						if (seat.SceneServerID != claim.SceneServerID || seat.SceneID != claim.SceneID)
						{
							// Still claimed where it came from: its one seat is the one held for it.
							continue;
						}
						RemoveHeld(claim.CharacterID);
					}
					Add(claimedByServer, claim.SceneServerID, claim.Count);
					if (claim.SceneID != 0)
					{
						Add(claimedByScene, claim.SceneID, claim.Count);
					}
				}
				claimsKnown = true;
				return expired;
			}
		}

		/// <summary>The claims could not be read: until they are, the held seats are counted on top of what was reported.</summary>
		public void ForgetClaims()
		{
			lock (gate)
			{
				claimedByScene.Clear();
				claimedByServer.Clear();
				claimsKnown = false;
			}
		}

		/// <summary>Seats taken in an open-world scene.</summary>
		/// <param name="sceneID">The scene row.</param>
		/// <param name="reported">What its scene server last reported.</param>
		public int TakenInScene(long sceneID, int reported)
		{
			lock (gate)
			{
				return WorldSceneRoutingRules.SeatsTaken(reported, claimsKnown, Get(claimedByScene, sceneID), Get(heldByScene, sceneID));
			}
		}

		/// <summary>Players a scene server has or has been sent.</summary>
		/// <param name="sceneServerID">The scene server.</param>
		/// <param name="reported">What it last reported.</param>
		public int TakenOnServer(long sceneServerID, int reported)
		{
			lock (gate)
			{
				return WorldSceneRoutingRules.SeatsTaken(reported, claimsKnown, Get(claimedByServer, sceneServerID), Get(heldByServer, sceneServerID));
			}
		}

		/// <summary>
		/// Holds a seat for a player about to be sent to an open-world scene, if its server still has room: the pass for
		/// another scene on the same server may have used it since this one looked.
		/// </summary>
		/// <returns>False when the server is full, and nothing is held.</returns>
		public bool TryHold(long characterID, string account, long sceneID, long sceneServerID, int serverReported, int serverCap, double now)
		{
			lock (gate)
			{
				RemoveHeld(characterID);
				if (WorldSceneRoutingRules.SeatsTaken(serverReported, claimsKnown, Get(claimedByServer, sceneServerID), Get(heldByServer, sceneServerID)) >= serverCap)
				{
					return false;
				}
				AddHeld(characterID, account, sceneID, sceneServerID, now);
				return true;
			}
		}

		/// <summary>
		/// Holds a seat for a player going where they already belong whatever the room: a private instance (scene 0), or the
		/// body they left in combat.
		/// </summary>
		public void Hold(long characterID, string account, long sceneID, long sceneServerID, double now)
		{
			lock (gate)
			{
				RemoveHeld(characterID);
				AddHeld(characterID, account, sceneID, sceneServerID, now);
			}
		}

		/// <summary>The player is back on this world server, or was never sent: their seat is free.</summary>
		public void ReleaseAccount(string account)
		{
			if (string.IsNullOrEmpty(account))
			{
				return;
			}
			lock (gate)
			{
				if (characterByAccount.TryGetValue(account, out long characterID))
				{
					RemoveHeld(characterID);
				}
			}
		}

		/// <summary>Frees a character's seat, if one is held.</summary>
		public void ReleaseCharacter(long characterID)
		{
			lock (gate)
			{
				RemoveHeld(characterID);
			}
		}

		/// <summary>Forgets everything.</summary>
		public void Clear()
		{
			lock (gate)
			{
				seatByCharacter.Clear();
				characterByAccount.Clear();
				heldByScene.Clear();
				heldByServer.Clear();
				claimedByScene.Clear();
				claimedByServer.Clear();
				claimsKnown = false;
			}
		}

		private void AddHeld(long characterID, string account, long sceneID, long sceneServerID, double now)
		{
			account ??= string.Empty;
			if (account.Length > 0)
			{
				// One character of an account is in the world at a time: choosing another frees the first one's seat.
				if (characterByAccount.TryGetValue(account, out long other))
				{
					RemoveHeld(other);
				}
				characterByAccount[account] = characterID;
			}
			seatByCharacter[characterID] = new Seat { Account = account, SceneID = sceneID, SceneServerID = sceneServerID, SentAt = now };
			Add(heldByServer, sceneServerID, 1);
			if (sceneID != 0)
			{
				Add(heldByScene, sceneID, 1);
			}
		}

		private void RemoveHeld(long characterID)
		{
			if (!seatByCharacter.TryGetValue(characterID, out Seat seat))
			{
				return;
			}
			seatByCharacter.Remove(characterID);
			if (seat.Account.Length > 0)
			{
				characterByAccount.Remove(seat.Account);
			}
			Add(heldByServer, seat.SceneServerID, -1);
			if (seat.SceneID != 0)
			{
				Add(heldByScene, seat.SceneID, -1);
			}
		}

		private static int Get(Dictionary<long, int> counts, long key) => counts.TryGetValue(key, out int count) ? count : 0;

		private static void Add(Dictionary<long, int> counts, long key, int change)
		{
			int count = Get(counts, key) + change;
			if (count > 0)
			{
				counts[key] = count;
			}
			else
			{
				counts.Remove(key);
			}
		}
	}
}
