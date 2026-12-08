using System;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;

namespace FishMMO.Shared
{
	/// <summary>
	/// Sends to one connection from effects and casting, which may run while a scene copy is being worked on its own thread:
	/// the send then waits in the copy's outbox (<see cref="CopyOutbox"/>) and is made on the main thread, in the order asked for.
	/// </summary>
	/// <remarks>
	/// Everywhere else it is made at once. The message is taken as it is when asked for; an array it carries must not be
	/// changed afterwards. Nothing in a tick reads back that a message was sent, which is what allows it to wait.
	/// </remarks>
	public static class OwnerSends
	{
		private struct Waiting<T> where T : struct, IBroadcast
		{
			public NetworkConnection To;
			public T Message;

			public static readonly Action<Waiting<T>> Send = waiting =>
			{
				// Gone between the asking and the sending: nobody to tell.
				if (waiting.To.IsActive)
				{
					waiting.To.Broadcast(waiting.Message, true, Channel.Reliable);
				}
			};
		}

		/// <summary>Sends <paramref name="message"/> reliably to <paramref name="to"/>; nothing when it is no longer connected.</summary>
		public static void Send<T>(NetworkConnection to, T message) where T : struct, IBroadcast
		{
			if (to == null || !to.IsActive)
			{
				return;
			}
			CopyOutbox.Post(Waiting<T>.Send, new Waiting<T> { To = to, Message = message });
		}
	}
}
