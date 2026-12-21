using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Systems;
using Nucleus.Transports;

namespace FishMMO.Shared
{
	/// <summary>
	/// Sends a message to everyone observing a character (<see cref="ICharacter.Observers"/>) except its owner.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every observer-facing message in this project has the same shape: the owner already knows,
	/// because it either predicted the change or received a reliable acknowledgement addressed to it,
	/// so sending it the observer copy costs bytes and is then discarded on arrival.
	/// </para>
	/// <para>
	/// <b>Why this exists rather than a direct send to the observer set.</b>
	/// <c>ServerManager.SendMessage(Channel, T, HashSet)</c> sends to every connection in the set, the
	/// owner included, and the character's set must not be changed to leave the owner out: it is the
	/// character's record of who observes it. The copy below leaves the owner out for one message.
	/// </para>
	/// <para>
	/// The scratch set is static and reused, which is safe because only the main thread sends and the set is fully consumed
	/// inside the call.
	/// </para>
	/// <para>
	/// While a <see cref="CopyPass"/> works the character's scene copy, the send is posted to the copy's outbox and made on the
	/// main thread after the pass, in the order asked for. Who observes the object does not change during a pass. An array the
	/// message carries must then keep its contents until the outbox is emptied.
	/// </para>
	/// </remarks>
	public static class ObserverBroadcastScope
	{
		/// <summary>Scratch recipient set. See the type remarks for why the copy is mandatory.</summary>
		private static readonly HashSet<Connection> recipients = new HashSet<Connection>();

		/// <summary>
		/// Copies <paramref name="observers"/> into <paramref name="into"/>, dropping
		/// <paramref name="excluded"/> and any null entries.
		/// </summary>
		/// <remarks>
		/// Exposed for tests, which assert the owner is absent and that the source set is untouched.
		/// </remarks>
		/// <returns>The number of recipients collected.</returns>
		public static int CollectRecipients(IEnumerable<Connection> observers, Connection excluded, HashSet<Connection> into)
		{
			into.Clear();
			if (observers == null)
			{
				return 0;
			}
			foreach (Connection conn in observers)
			{
				if (conn == null || ReferenceEquals(conn, excluded))
				{
					continue;
				}
				into.Add(conn);
			}
			return into.Count;
		}

		/// <summary>
		/// <see cref="CollectRecipients(IEnumerable{Connection}, Connection, HashSet{Connection})"/>
		/// for a <see cref="HashSet{T}"/> source, which is what <see cref="ICharacter.Observers"/> is.
		/// </summary>
		/// <remarks>
		/// Separate so the set is walked with its struct enumerator: through the
		/// <see cref="IEnumerable{T}"/> overload the enumerator is boxed, one allocation per observer
		/// broadcast, and attribute, cast and combat-effect broadcasts run many times a second.
		/// </remarks>
		/// <returns>The number of recipients collected.</returns>
		public static int CollectRecipients(HashSet<Connection> observers, Connection excluded, HashSet<Connection> into)
		{
			into.Clear();
			if (observers == null)
			{
				return 0;
			}
			foreach (Connection conn in observers)
			{
				if (conn == null || ReferenceEquals(conn, excluded))
				{
					continue;
				}
				into.Add(conn);
			}
			return into.Count;
		}

		/// <summary>
		/// Sends <paramref name="message"/> to <paramref name="character"/>'s observers,
		/// excluding its owner.
		/// </summary>
		/// <remarks>
		/// Silently does nothing when the character is not spawned or its server is not running: a
		/// caller that fires during startup or teardown has no observers to reach anyway, and the
		/// spawn state (the character's components) is what carries state to anyone who arrives later.
		/// </remarks>
		/// <returns>True when the message was handed to at least one connection, or posted for after the pass.</returns>
		public static bool BroadcastToObserversExceptOwner<T>(ICharacter character, T message, Channel channel = Channel.Reliable) where T : struct, IMessage
		{
			SceneCopy copy = SceneCopy.Current;
			if (copy != null)
			{
				copy.Outbox.Add(Posted<T>.Send, new Posted<T> { Character = character, Message = message, Channel = channel });
				return true;
			}

			NetworkSystem networkSystem = character?.NetworkSystem;
			if (networkSystem == null || !networkSystem.IsStarted)
			{
				return false;
			}

			CoreManager coreManager = networkSystem.CoreManager;
			if (coreManager == null || !coreManager.TransportManager.IsServerStarted)
			{
				return false;
			}

			if (CollectRecipients(character.Observers, character.Owner, recipients) < 1)
			{
				return false;
			}

			coreManager.ServerManager.SendMessage(channel, message, recipients);
			recipients.Clear();
			return true;
		}

		/// <summary>A send waiting in an outbox.</summary>
		private struct Posted<T> where T : struct, IMessage
		{
			public ICharacter Character;
			public T Message;
			public Channel Channel;

			public static readonly Action<Posted<T>> Send = posted => BroadcastToObserversExceptOwner(posted.Character, posted.Message, posted.Channel);
		}
	}
}
