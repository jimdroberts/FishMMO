using System;
using System.Collections.Generic;
using FishMMO.Server.Core;
using FishMMO.Logging;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Base runtime data container providing a thread-safe main-thread action queue.
	/// Async worker threads enqueue actions via Enqueue(), and the main thread
	/// drains them via Drain() each frame (typically in OnLateUpdate).
	/// 
	/// Each system that needs main-thread marshalling should have its own concrete
	/// subclass so the DataContainerRegistry creates separate instances per system.
	/// </summary>
	public abstract class MainThreadQueueData : RuntimeDataContainer, IMainThreadQueueData
	{
		private readonly Queue<Action> queue = new Queue<Action>();
		private readonly object lockObj = new object();
		/// <summary>The queue's count, written under the lock and read without it.</summary>
		private volatile int pending;

		/// <summary>Actions queued in all queues of the process together.</summary>
		private static int pendingInAll;

		/// <inheritdoc/>
		public bool HasPending => pending != 0;

		/// <summary>True while any queue of the process holds an action: the next frame has something to do.</summary>
		public static bool AnyPending => PendingInAll != 0;

		/// <summary>Actions waiting in all queues of the process together.</summary>
		internal static int PendingInAll => System.Threading.Volatile.Read(ref pendingInAll);

		/// <summary>Sets this queue's count, and with it the sum over all queues. Called under the lock.</summary>
		private void SetPending(int count)
		{
			System.Threading.Interlocked.Add(ref pendingInAll, count - pending);
			pending = count;
		}

		/// <summary>
		/// Reusable scratch list for draining actions, avoiding per-call allocation.
		/// Only accessed from the main thread via Drain(), so no synchronization needed.
		/// </summary>
		private readonly List<Action> drainBuffer = new List<Action>();

		/// <summary>
		/// No additional initialization needed — queue is ready at construction.
		/// </summary>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <summary>
		/// Clears any pending actions without executing them.
		/// Called during server data reset.
		/// </summary>
		public override void Clear()
		{
			lock (lockObj)
			{
				queue.Clear();
				SetPending(0);
			}
		}

		/// <summary>
		/// Drains remaining actions and releases resources.
		/// </summary>
		protected override void OnDeinitialize()
		{
			Drain();
		}

		/// <summary>
		/// Defense-in-depth: maximum pending actions before new enqueues are rejected.
		/// </summary>
		private const int MaxQueueCapacity = 10000;

		/// <inheritdoc/>
		public bool TryEnqueue(Action action)
		{
			lock (lockObj)
			{
				if (queue.Count >= MaxQueueCapacity)
				{
					return false;
				}
				queue.Enqueue(action);
				SetPending(queue.Count);
				return true;
			}
		}

		/// <inheritdoc/>
		public void Drain()
		{
			Drain(int.MaxValue);
		}

		/// <inheritdoc/>
		public int Drain(int maxActions)
		{
			if (maxActions <= 0)
			{
				return 0;
			}

			drainBuffer.Clear();
			lock (lockObj)
			{
				if (queue.Count == 0)
				{
					return 0;
				}

				int count = Math.Min(maxActions, queue.Count);
				for (int i = 0; i < count; ++i)
				{
					drainBuffer.Add(queue.Dequeue());
				}
				SetPending(queue.Count);
			}

			int drained = drainBuffer.Count;

			try
			{
				/* Each action runs in isolation.
				 *
				 * These actions are how every async worker gets back to the main thread, and
				 * for a request/response handler the action *is* the reply to a waiting client.
				 * A single `Invoke` loop abandoned the whole remainder of the batch on the first
				 * exception — and because the actions had already been dequeued, they were gone:
				 * every client whose reply happened to sit behind the throwing one waited for a
				 * message that no longer existed, with its UI locked, until it disconnected.
				 *
				 * One handler's bug must cost only that handler. Nothing here can assume the
				 * actions are related; they belong to unrelated connections.
				 */
				for (int i = 0; i < drainBuffer.Count; i++)
				{
					try
					{
						drainBuffer[i].Invoke();
					}
					catch (Exception ex)
					{
						Log.Error("MainThreadQueue", $"A queued main-thread action threw; the rest of the batch is unaffected. {ex}");
					}
				}
			}
			finally
			{
				// Cleared here rather than after the loop: an exception escaping the loop used
				// to leave the buffer populated, and the next Drain cleared it on entry —
				// silently discarding actions that had been dequeued but never run.
				drainBuffer.Clear();
			}

			return drained;
		}
	}
}