using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Who is told about a cast or an ability object's flight: the caster's observers within
	/// <see cref="ObserverStreamingPolicy.CombatEffectRange"/>, and for everything that follows a start, every player the
	/// start reached as well.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why the follow-ups remember the start's audience.</b> An observer that was told an object was activated and is
	/// never told it ended flies it for its whole lifetime and sets it off in empty air (see the activation broadcast in
	/// AbilityController.Activation). Filtering each message by distance on its own would do exactly that to a viewer that
	/// walked out of range mid-flight. So the start's recipients are kept, per activation (caster, ability, spawn tick), and
	/// every hit, redirect and destruction of that activation goes to them plus whoever is now within range. A follow-up
	/// whose start is no longer remembered goes to every observer, as before: an observer that never saw the start drops it.
	/// </para>
	/// <para>
	/// Range 0 turns the filter off: every message goes to every observer, exactly as before.
	/// </para>
	/// <para>
	/// <b>Each scene copy remembers its own.</b> A caster's observers are all in its copy, so nothing here is shared between
	/// copies, and forgetting the old ones follows the copy's own activations.
	/// </para>
	/// <para>
	/// <b>Decided now, sent through the copy's outbox.</b> Who is told (the observers, their distance, the audience remembered)
	/// is worked out when a message is asked for; only the send itself waits for the end of a pass
	/// (<see cref="CopyOutbox.Post{T}"/>), which outside one is at once. Nothing in a copy's tick reads a send back.
	/// </para>
	/// </remarks>
	public static class CombatEffectAudience
	{
		private readonly struct ActivationKey : System.IEquatable<ActivationKey>
		{
			public readonly int Caster;
			public readonly long Ability;
			public readonly uint SpawnTick;

			public ActivationKey(int caster, long ability, uint spawnTick)
			{
				Caster = caster;
				Ability = ability;
				SpawnTick = spawnTick;
			}

			public bool Equals(ActivationKey other) => Caster == other.Caster && Ability == other.Ability && SpawnTick == other.SpawnTick;
			public override bool Equals(object obj) => obj is ActivationKey other && Equals(other);
			public override int GetHashCode() => (Caster * 397 ^ Ability.GetHashCode()) * 397 ^ (int)SpawnTick;
		}

		private sealed class Audience
		{
			public readonly HashSet<NetworkConnection> Connections = new HashSet<NetworkConnection>();
			public uint RememberedAt;
		}

		/// <summary>How long a start's audience is remembered, in ticks: 30 s at 30 Hz, longer than any ability object flies.</summary>
		public const uint RememberTicks = 900;

		/// <summary>One scene copy's remembered starts, and the sets its messages' recipients are gathered in.</summary>
		private sealed class CopyAudiences : System.IDisposable
		{
			public readonly Dictionary<ActivationKey, Audience> Remembered = new Dictionary<ActivationKey, Audience>(FishMMO.Core.KeyComparers.For<ActivationKey>());
			public readonly Stack<Audience> Pool = new Stack<Audience>();
			public readonly List<ActivationKey> Expired = new List<ActivationKey>();
			public uint NextSweepTick;
			public long FilteredOut;

			/// <summary>Recipient sets not waiting for a send. More than one is made only while sends wait for a pass to end.</summary>
			private readonly Stack<HashSet<NetworkConnection>> sets = new Stack<HashSet<NetworkConnection>>();

			public CopyAudiences()
			{
				lock (all)
				{
					all.Add(this);
				}
			}

			public HashSet<NetworkConnection> RentSet() => sets.Count > 0 ? sets.Pop() : new HashSet<NetworkConnection>();

			public void ReturnSet(HashSet<NetworkConnection> set)
			{
				set.Clear();
				sets.Push(set);
			}

			public void Forget()
			{
				foreach (Audience audience in Remembered.Values)
				{
					audience.Connections.Clear();
					Pool.Push(audience);
				}
				Remembered.Clear();
				NextSweepTick = 0u;
			}

			public void Dispose()
			{
				lock (all)
				{
					if (all.Remove(this))
					{
						goneFilteredOut += FilteredOut;
					}
				}
			}
		}

		/// <summary>Takes each message at the moment it would be sent, in place of the network. Null outside tests.</summary>
		internal static System.Action<HashSet<NetworkConnection>, IBroadcast> SentInstead;

		/// <summary>One message and whom it goes to, as decided when it was asked for.</summary>
		private struct Outgoing<T> where T : struct, IBroadcast
		{
			public CopyAudiences Copy;
			public NetworkManager NetworkManager;
			public HashSet<NetworkConnection> Recipients;
			public T Message;
			public Channel Channel;
		}

		/// <summary>Sends one kind of message: one delegate per kind, so posting allocates nothing.</summary>
		private static class Sender<T> where T : struct, IBroadcast
		{
			public static readonly System.Action<Outgoing<T>> Send = Run;

			private static void Run(Outgoing<T> outgoing)
			{
				try
				{
					if (SentInstead != null)
					{
						SentInstead(outgoing.Recipients, outgoing.Message);
						return;
					}
					outgoing.NetworkManager.ServerManager.Broadcast(outgoing.Recipients, outgoing.Message, true, outgoing.Channel);
				}
				finally
				{
					outgoing.Copy.ReturnSet(outgoing.Recipients);
				}
			}
		}

		/// <summary>Every copy's, for <see cref="Clear"/> and <see cref="FilteredOut"/>. Locked: one may be made by the thread working its copy.</summary>
		private static readonly List<CopyAudiences> all = new List<CopyAudiences>();
		private static long goneFilteredOut;
		private static CopyAudiences nowhere;

		/// <summary>Messages a filter kept from observers beyond the range (a diagnostic for the simulate report).</summary>
		public static long FilteredOut
		{
			get
			{
				lock (all)
				{
					long total = goneFilteredOut;
					for (int i = 0; i < all.Count; ++i)
					{
						total += all[i].FilteredOut;
					}
					return total;
				}
			}
		}

		/// <summary>The audiences of the copy a caster is in: the one this thread works during a pass.</summary>
		private static CopyAudiences Of(NetworkObject caster)
		{
			SceneCopy copy = SceneCopy.Current;
			if (copy == null)
			{
				UnityEngine.SceneManagement.Scene scene = caster.SceneThisTick;
				if (!SceneCopy.TryGet(scene.handle, out copy))
				{
					if (!scene.IsValid())
					{
						return nowhere ??= new CopyAudiences();
					}
					copy = SceneCopy.For(scene);
				}
			}
			return copy.Part<CopyAudiences>();
		}

		/// <summary>True when <paramref name="connection"/>'s character is within the range of <paramref name="origin"/>, or unknown.</summary>
		public static bool IsWithinRange(NetworkConnection connection, Vector3 origin)
		{
			float range = ObserverStreamingPolicy.CombatEffectRange;
			if (range <= 0f || connection == null)
			{
				return true;
			}
			NetworkObject viewer = connection.FirstObject;
			if (viewer == null)
			{
				return true;
			}
			return (viewer.CachedTransform.position - origin).sqrMagnitude <= range * range;
		}

		/// <summary>
		/// Sends an ability activation to the caster's observers within range, except its owner, and remembers who it reached.
		/// </summary>
		public static void SendActivation<T>(NetworkObject caster, long abilityId, uint spawnTick, T message, Channel channel) where T : struct, IBroadcast
		{
			if (!TryGetServer(caster, out NetworkManager networkManager))
			{
				return;
			}
			CopyAudiences copy = Of(caster);
			if (ObserverStreamingPolicy.CombatEffectRange <= 0f)
			{
				// Everybody, and nobody to remember: the follow-ups go to everybody too.
				SendToObservers(copy, caster, networkManager, message, channel, false, null);
				return;
			}
			uint now = networkManager.TimeManager != null ? networkManager.TimeManager.LocalTick : 0u;
			Sweep(copy, now);

			ActivationKey key = new ActivationKey(caster.ObjectId, abilityId, spawnTick);
			if (!copy.Remembered.TryGetValue(key, out Audience audience))
			{
				audience = copy.Pool.Count > 0 ? copy.Pool.Pop() : new Audience();
				copy.Remembered[key] = audience;
			}
			audience.Connections.Clear();
			audience.RememberedAt = now;

			Vector3 origin = caster.transform.position;
			foreach (NetworkConnection connection in caster.Observers)
			{
				if (connection == null || ReferenceEquals(connection, caster.Owner))
				{
					continue;
				}
				if (IsWithinRange(connection, origin))
				{
					audience.Connections.Add(connection);
				}
				else
				{
					copy.FilteredOut++;
				}
			}
			if (audience.Connections.Count > 0)
			{
				HashSet<NetworkConnection> recipients = copy.RentSet();
				// One by one: UnionWith reads the other set through its interface, which boxes an enumerator.
				foreach (NetworkConnection connection in audience.Connections)
				{
					recipients.Add(connection);
				}
				Post(copy, networkManager, recipients, message, channel);
			}
		}

		/// <summary>
		/// Sends a hit, redirect or destruction of an activation to everyone its start reached and every observer now within
		/// range; to every observer when the start is not remembered. The owner gets it only when <paramref name="includeOwner"/>.
		/// </summary>
		public static void SendFollowUp<T>(NetworkObject caster, long abilityId, uint spawnTick, T message, Channel channel, bool includeOwner) where T : struct, IBroadcast
		{
			if (!TryGetServer(caster, out NetworkManager networkManager))
			{
				return;
			}
			CopyAudiences copy = Of(caster);
			if (ObserverStreamingPolicy.CombatEffectRange <= 0f ||
				!copy.Remembered.TryGetValue(new ActivationKey(caster.ObjectId, abilityId, spawnTick), out Audience audience))
			{
				SendToObservers(copy, caster, networkManager, message, channel, includeOwner, null);
				return;
			}
			SendToObservers(copy, caster, networkManager, message, channel, includeOwner, audience.Connections);
		}

		/// <summary>
		/// Sends the start of a cast to the caster's observers within range, except its owner. Its end is not filtered (send it
		/// with <see cref="ObserverBroadcastScope.BroadcastToObserversExceptOwner"/>): a player that starts observing the caster
		/// mid-cast learns the cast from the spawn payload, wherever it stands, and must hear it end.
		/// </summary>
		public static void SendCastStart<T>(NetworkObject caster, T message, Channel channel) where T : struct, IBroadcast
		{
			if (TryGetServer(caster, out NetworkManager networkManager))
			{
				// With the filter off, everybody is within range.
				SendToObservers(Of(caster), caster, networkManager, message, channel, false, NobodyRemembered);
			}
		}

		/// <summary>
		/// Adds <paramref name="connection"/> to a remembered activation's audience: it is being handed the object in flight by
		/// a spawn payload, wherever it stands, so it must hear how the object ends. Nothing is remembered for an activation
		/// whose start is not: its follow-ups already go to every observer.
		/// </summary>
		public static void Remember(NetworkObject caster, long abilityId, uint spawnTick, NetworkConnection connection)
		{
			if (caster == null || connection == null ||
				!Of(caster).Remembered.TryGetValue(new ActivationKey(caster.ObjectId, abilityId, spawnTick), out Audience audience))
			{
				return;
			}
			audience.Connections.Add(connection);
		}

		/// <summary>Drops every remembered audience. For tests and server shutdown.</summary>
		public static void Clear()
		{
			lock (all)
			{
				for (int i = 0; i < all.Count; ++i)
				{
					all[i].Forget();
				}
			}
		}

		/// <summary>For a message with no start to follow: only those within range.</summary>
		private static readonly HashSet<NetworkConnection> NobodyRemembered = new HashSet<NetworkConnection>();

		/// <summary>Hands a message to the copy's outbox. <paramref name="recipients"/> is the copy's again once it has gone.</summary>
		private static void Post<T>(CopyAudiences copy, NetworkManager networkManager, HashSet<NetworkConnection> recipients, T message, Channel channel) where T : struct, IBroadcast
		{
			CopyOutbox.Post(Sender<T>.Send, new Outgoing<T>
			{
				Copy = copy,
				NetworkManager = networkManager,
				Recipients = recipients,
				Message = message,
				Channel = channel,
			});
		}

		/// <summary>
		/// To the observers within range, those of <paramref name="remembered"/> still observing, and the owner if asked; to every
		/// observer when <paramref name="remembered"/> is null.
		/// </summary>
		private static void SendToObservers<T>(CopyAudiences copy, NetworkObject caster, NetworkManager networkManager, T message, Channel channel, bool includeOwner, HashSet<NetworkConnection> remembered) where T : struct, IBroadcast
		{
			HashSet<NetworkConnection> recipients = copy.RentSet();
			Vector3 origin = caster.transform.position;
			foreach (NetworkConnection connection in caster.Observers)
			{
				if (connection == null)
				{
					continue;
				}
				bool owner = ReferenceEquals(connection, caster.Owner);
				if (owner)
				{
					if (includeOwner)
					{
						recipients.Add(connection);
					}
					continue;
				}
				if (remembered == null || remembered.Contains(connection) || IsWithinRange(connection, origin))
				{
					recipients.Add(connection);
				}
				else
				{
					copy.FilteredOut++;
				}
			}
			if (recipients.Count > 0)
			{
				Post(copy, networkManager, recipients, message, channel);
			}
			else
			{
				copy.ReturnSet(recipients);
			}
		}

		private static bool TryGetServer(NetworkObject caster, out NetworkManager networkManager)
		{
			networkManager = caster != null && caster.IsSpawned ? caster.NetworkManager : null;
			return networkManager != null && networkManager.IsServerStarted;
		}

		/// <summary>Forgets audiences older than <see cref="RememberTicks"/>, at most once a second.</summary>
		private static void Sweep(CopyAudiences copy, uint now)
		{
			if ((int)(now - copy.NextSweepTick) < 0)
			{
				return;
			}
			copy.NextSweepTick = now + 30u;
			List<ActivationKey> expired = copy.Expired;
			expired.Clear();
			foreach (KeyValuePair<ActivationKey, Audience> entry in copy.Remembered)
			{
				if (now - entry.Value.RememberedAt > RememberTicks)
				{
					expired.Add(entry.Key);
				}
			}
			for (int i = 0; i < expired.Count; ++i)
			{
				Audience audience = copy.Remembered[expired[i]];
				copy.Remembered.Remove(expired[i]);
				audience.Connections.Clear();
				copy.Pool.Push(audience);
			}
			expired.Clear();
		}
	}
}
