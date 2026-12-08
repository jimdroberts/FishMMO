using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What one copy's work leaves for the main thread: sends, spawns, despawns, logs and anything that reaches outside the
	/// copy, kept in the order it was asked for and run once every copy's work is done (<see cref="CopyPass"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="Post{T}"/> outside a pass runs the action at once: code that posts behaves exactly as code that calls, until
	/// its work is moved into a pass.
	/// </para>
	/// <para>
	/// Only what nothing later in the same copy's work reads back may be posted. A despawn, a cast break or a buff removal that
	/// the rest of the copy's tick depends on must happen where it did; if that needs the main thread, the copy's work stops
	/// being parallel there.
	/// </para>
	/// <para>Posting allocates nothing once the queue has grown: pass a static delegate and a struct.</para>
	/// </remarks>
	public sealed class CopyOutbox
	{
		private abstract class Entry
		{
			public abstract void Run(CopyOutbox from);
		}

		private sealed class Entry<T> : Entry
		{
			public Action<T> Action;
			public T State;

			public override void Run(CopyOutbox from)
			{
				Action<T> action = Action;
				T state = State;
				Action = null;
				State = default;
				from.Spares<T>().Push(this);
				action(state);
			}
		}

		private static int kinds;

		private static class Kind<T>
		{
			public static readonly int Index = Interlocked.Increment(ref kinds) - 1;
		}

		private readonly List<Entry> entries = new List<Entry>(64);
		private object[] spares = Array.Empty<object>();

		/// <summary>Actions waiting.</summary>
		public int Count => entries.Count;

		/// <summary>
		/// Runs <paramref name="action"/> on the main thread after the pass under way, in the order posted; at once when no pass
		/// is working a copy on this thread.
		/// </summary>
		public static void Post<T>(Action<T> action, T state)
		{
			SceneCopy copy = SceneCopy.Current;
			if (copy == null)
			{
				action(state);
				return;
			}
			copy.Outbox.Add(action, state);
		}

		/// <summary>Queues an action whether or not a pass is running. For the thread working this copy.</summary>
		public void Add<T>(Action<T> action, T state)
		{
			if (action == null)
			{
				throw new ArgumentNullException(nameof(action));
			}
			Stack<Entry<T>> spare = Spares<T>();
			Entry<T> entry = spare.Count > 0 ? spare.Pop() : new Entry<T>();
			entry.Action = action;
			entry.State = state;
			entries.Add(entry);
		}

		private Stack<Entry<T>> Spares<T>()
		{
			int kind = Kind<T>.Index;
			if (kind >= spares.Length)
			{
				Array.Resize(ref spares, Math.Max(kind + 1, kinds));
			}
			return (Stack<Entry<T>>)(spares[kind] ??= new Stack<Entry<T>>());
		}

		/// <summary>Runs everything queued, in order, on the main thread. One that throws is logged and the rest still run.</summary>
		internal void Drain()
		{
			// By index: an action run here may add to this queue.
			for (int i = 0; i < entries.Count; i++)
			{
				try
				{
					entries[i].Run(this);
				}
				catch (Exception ex)
				{
					Debug.LogException(ex);
				}
			}
			entries.Clear();
		}
	}
}
