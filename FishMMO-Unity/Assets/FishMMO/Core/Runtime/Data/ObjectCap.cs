using System;
using System.Text;

namespace FishMMO.Core
{
	/// <summary>
	/// A count of one kind of live object against a hard cap, with the totals a periodic summary reports: how many
	/// started and stopped, how many were refused at the cap, evicted to make room, or let in over it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The counter does not decide what happens at the cap; its owner does. A kind that may be refused asks
	/// <see cref="TryAdmit"/> before it creates anything, and a kind that must never be refused (its creation is
	/// already promised to a client) starts anyway and lets its owner evict something older or record
	/// <see cref="CountAdmittedOverCap"/>.
	/// </para>
	/// <para>
	/// Fixed size and allocation-free: every call is arithmetic on fields. Only <see cref="AppendSummary"/> touches a
	/// string, and it is meant for a once-a-minute log line.
	/// </para>
	/// </remarks>
	public sealed class ObjectCap
	{
		private int lastLive;
		private long lastStarted;
		private long lastStopped;
		private long lastRefused;
		private long lastEvicted;
		private long lastOverCap;

		/// <summary>Makes a counter named <paramref name="name"/> capped at <paramref name="cap"/> (at least one).</summary>
		/// <param name="name">What the summary calls this kind of object.</param>
		/// <param name="cap">The most that may be live at once.</param>
		public ObjectCap(string name, int cap)
		{
			Name = name ?? string.Empty;
			Cap = Math.Max(1, cap);
		}

		/// <summary>What the summary calls this kind of object.</summary>
		public string Name { get; }

		/// <summary>The most that may be live at once. Never below one.</summary>
		public int Cap { get; private set; }

		/// <summary>How many are live now.</summary>
		public int Live { get; private set; }

		/// <summary>The most that were live at once since the counter was made or reset.</summary>
		public int Peak { get; private set; }

		/// <summary>Starts counted since the counter was made or reset.</summary>
		public long Started { get; private set; }

		/// <summary>Stops counted since the counter was made or reset.</summary>
		public long Stopped { get; private set; }

		/// <summary>Admissions refused at the cap.</summary>
		public long Refused { get; private set; }

		/// <summary>Objects removed early to make room for a new one.</summary>
		public long Evicted { get; private set; }

		/// <summary>Objects let in at or past the cap because nothing could be refused or evicted.</summary>
		public long AdmittedOverCap { get; private set; }

		/// <summary>True while one more may start without passing the cap.</summary>
		public bool HasRoom => Live < Cap;

		/// <summary>True when anything moved since the last <see cref="MarkSummarised"/>.</summary>
		public bool ChangedSinceSummary =>
			Live != lastLive || Started != lastStarted || Stopped != lastStopped ||
			Refused != lastRefused || Evicted != lastEvicted || AdmittedOverCap != lastOverCap;

		/// <summary>Sets the cap. Values below one become one; the live count is not touched.</summary>
		/// <param name="cap">The most that may be live at once.</param>
		public void SetCap(int cap)
		{
			Cap = Math.Max(1, cap);
		}

		/// <summary>
		/// Asks for room for one more. True while below the cap; at the cap the refusal is counted and false returned.
		/// Admitting reserves nothing: the object is counted when it actually starts (<see cref="Start(ref CapMembership)"/>).
		/// </summary>
		/// <returns>True when one more may start.</returns>
		public bool TryAdmit()
		{
			if (Live < Cap)
			{
				return true;
			}
			Refused++;
			return false;
		}

		/// <summary>Counts one object starting.</summary>
		public void Start()
		{
			Live++;
			Started++;
			if (Live > Peak)
			{
				Peak = Live;
			}
		}

		/// <summary>Counts one object stopping. The live count never goes below zero.</summary>
		public void Stop()
		{
			if (Live > 0)
			{
				Live--;
			}
			Stopped++;
		}

		/// <summary>
		/// Counts the object holding <paramref name="membership"/> as started, once: a second start before its stop is
		/// ignored.
		/// </summary>
		/// <param name="membership">The object's own record of whether it is counted.</param>
		public void Start(ref CapMembership membership)
		{
			if (membership.Counted)
			{
				return;
			}
			membership.Counted = true;
			Start();
		}

		/// <summary>
		/// Counts the object holding <paramref name="membership"/> as stopped when it was counted, and clears the record,
		/// so every way an object leaves may call this without counting it twice.
		/// </summary>
		/// <param name="membership">The object's own record of whether it is counted.</param>
		public void Stop(ref CapMembership membership)
		{
			if (!membership.Counted)
			{
				return;
			}
			membership.Counted = false;
			Stop();
		}

		/// <summary>Counts one object removed early to make room.</summary>
		public void CountEvicted()
		{
			Evicted++;
		}

		/// <summary>Counts one object let in at or past the cap.</summary>
		public void CountAdmittedOverCap()
		{
			AdmittedOverCap++;
		}

		/// <summary>
		/// Appends "name live/cap, peak p | +started -stopped, refused r, evicted e, over cap o", the movement being since the
		/// last <see cref="MarkSummarised"/>.
		/// </summary>
		/// <param name="summary">The line being built.</param>
		public void AppendSummary(StringBuilder summary)
		{
			summary.Append(Name).Append(' ').Append(Live).Append('/').Append(Cap)
				.Append(", peak ").Append(Peak)
				.Append(" | +").Append(Started - lastStarted)
				.Append(" -").Append(Stopped - lastStopped)
				.Append(", refused ").Append(Refused - lastRefused)
				.Append(", evicted ").Append(Evicted - lastEvicted)
				.Append(", over cap ").Append(AdmittedOverCap - lastOverCap);
		}

		/// <summary>Takes the current totals as the baseline the next summary measures from.</summary>
		public void MarkSummarised()
		{
			lastLive = Live;
			lastStarted = Started;
			lastStopped = Stopped;
			lastRefused = Refused;
			lastEvicted = Evicted;
			lastOverCap = AdmittedOverCap;
		}

		/// <summary>Zeroes every count and total; the cap is kept.</summary>
		public void Reset()
		{
			Live = 0;
			Peak = 0;
			Started = 0;
			Stopped = 0;
			Refused = 0;
			Evicted = 0;
			AdmittedOverCap = 0;
			MarkSummarised();
		}
	}

	/// <summary>
	/// What one object holds to say whether a cap counts it, and where an <see cref="EvictingCap{T}"/> lists it, so its
	/// stop undoes exactly its start. Kept on the object itself; a <c>default</c> membership is counted nowhere.
	/// </summary>
	public struct CapMembership
	{
		internal bool Counted;

		/// <summary>One more than the object's handle in its cap's eviction order; zero when it is not listed.</summary>
		internal int ListedAt;

		/// <summary>True while a cap counts the object as live.</summary>
		public bool IsCounted => Counted;

		/// <summary>True while the object may be evicted to make room.</summary>
		public bool IsEvictable => ListedAt > 0;
	}

	/// <summary>
	/// A cap whose new objects are never refused: at the cap the oldest object that may be removed early is evicted to
	/// make room, and when none may be, the new one is let in over the cap and counted as such.
	/// </summary>
	/// <remarks>
	/// <para>
	/// For objects whose creation cannot be refused once it is asked for, and some of which are cheap to lose: ground
	/// loot nobody has picked up is the oldest-first victim, and something that may not be evicted (a container placed by
	/// a script, say) is only counted.
	/// </para>
	/// <para>
	/// The eviction is a callback, the owner's own way of ending the object, which normally stops it at once and so
	/// calls <see cref="Stop"/> from inside the eviction. The evicted object is unlisted before the callback runs, so a
	/// callback that does not end it cannot make it the victim twice. One start evicts at most one object: a cap lowered
	/// under a full list drains as new objects arrive and old ones end, never in a burst.
	/// </para>
	/// <para>Fixed size and allocation-free once made (the callback included, which is made once by the owner).</para>
	/// </remarks>
	/// <typeparam name="T">The capped object.</typeparam>
	public sealed class EvictingCap<T> where T : class
	{
		/// <summary>Listing room above the cap: the moment between a start past the cap and its eviction.</summary>
		public const int Slack = 16;

		private readonly OldestFirst<T> order;
		private readonly Func<T, bool> evict;

		/// <summary>Makes the cap.</summary>
		/// <param name="counter">The count, cap and totals.</param>
		/// <param name="evict">Ends an object early; true when it did (normally stopping it before returning).</param>
		public EvictingCap(ObjectCap counter, Func<T, bool> evict)
		{
			Counter = counter ?? throw new ArgumentNullException(nameof(counter));
			this.evict = evict ?? throw new ArgumentNullException(nameof(evict));
			order = new OldestFirst<T>(counter.Cap + Slack);
		}

		/// <summary>The count, cap and totals.</summary>
		public ObjectCap Counter { get; }

		/// <summary>How many live objects may be evicted.</summary>
		public int EvictableCount => order.Count;

		/// <summary>Sets the cap and grows the eviction order to match (allocating only when it grows).</summary>
		/// <param name="cap">The most that may be live at once.</param>
		public void SetCap(int cap)
		{
			Counter.SetCap(cap);
			order.Grow(Counter.Cap + Slack);
		}

		/// <summary>
		/// Makes room for one more before it is created: at or past the cap, evicts the oldest evictable object. A
		/// creation path calls this first so the eviction never runs inside another object's start; <see cref="Start"/>
		/// evicts anyway for one that did not.
		/// </summary>
		/// <returns>True when there is room (already, or after an eviction).</returns>
		public bool MakeRoom()
		{
			if (Counter.HasRoom)
			{
				return true;
			}
			return EvictOldest(null) && Counter.HasRoom;
		}

		/// <summary>
		/// Counts <paramref name="item"/> as started, once, listing it as the newest evictable object when
		/// <paramref name="evictable"/>. Past the cap, the oldest other evictable object is evicted; with none, the start
		/// is counted as over the cap.
		/// </summary>
		/// <param name="item">The object starting.</param>
		/// <param name="evictable">True when it may be ended early to make room for a newer one.</param>
		/// <param name="membership">The object's own record.</param>
		public void Start(T item, bool evictable, ref CapMembership membership)
		{
			if (membership.Counted || item == null)
			{
				return;
			}
			membership.Counted = true;
			Counter.Start();
			membership.ListedAt = evictable ? order.Add(item) + 1 : 0;
			if (Counter.Live > Counter.Cap && !EvictOldest(item))
			{
				Counter.CountAdmittedOverCap();
			}
		}

		/// <summary>Counts <paramref name="item"/> as stopped when it was counted, and unlists it.</summary>
		/// <param name="item">The object stopping.</param>
		/// <param name="membership">The object's own record.</param>
		public void Stop(T item, ref CapMembership membership)
		{
			if (membership.ListedAt > 0)
			{
				order.Remove(membership.ListedAt - 1, item);
				membership.ListedAt = 0;
			}
			if (!membership.Counted)
			{
				return;
			}
			membership.Counted = false;
			Counter.Stop();
		}

		/// <summary>Unlists everything and zeroes the counts; for a server that starts again in one process.</summary>
		public void Reset()
		{
			order.Clear();
			Counter.Reset();
		}

		/// <summary>Evicts the oldest evictable object other than <paramref name="except"/>.</summary>
		/// <returns>True when one was ended.</returns>
		private bool EvictOldest(T except)
		{
			if (!order.TryPeekOldest(out T oldest, out int handle) || ReferenceEquals(oldest, except))
			{
				return false;
			}
			order.Remove(handle, oldest);
			if (!evict(oldest))
			{
				return false;
			}
			Counter.CountEvicted();
			return true;
		}
	}

	/// <summary>
	/// Live objects in the order they arrived, oldest first, in fixed arrays: adding, removing by handle and finding the
	/// oldest are constant time and allocate nothing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A doubly linked list threaded through parallel arrays, with a free list in the same <c>next</c> array. A handle
	/// is an index and stays valid until its item is removed; <see cref="Grow"/> keeps every handle, so an owner may
	/// store one on the object itself.
	/// </para>
	/// <para>
	/// <see cref="Remove"/> takes the item as well as the handle and does nothing unless they still match, so a stale
	/// handle (the item already removed, the slot since reused) cannot unlink someone else.
	/// </para>
	/// </remarks>
	/// <typeparam name="T">The tracked object.</typeparam>
	public sealed class OldestFirst<T> where T : class
	{
		private T[] items;
		private int[] previous;
		private int[] next;
		private int head = -1;
		private int tail = -1;
		private int free = -1;

		/// <summary>Makes an empty list with room for <paramref name="capacity"/> items (at least one).</summary>
		/// <param name="capacity">How many items fit before <see cref="Add"/> refuses.</param>
		public OldestFirst(int capacity)
		{
			Allocate(Math.Max(1, capacity));
		}

		/// <summary>How many items are listed.</summary>
		public int Count { get; private set; }

		/// <summary>How many items fit.</summary>
		public int Capacity => items.Length;

		/// <summary>Lists <paramref name="item"/> as the newest.</summary>
		/// <param name="item">The item; never null.</param>
		/// <returns>Its handle, or -1 when the list is full or the item is null.</returns>
		public int Add(T item)
		{
			if (item == null || free < 0)
			{
				return -1;
			}
			int slot = free;
			free = next[slot];
			items[slot] = item;
			previous[slot] = tail;
			next[slot] = -1;
			if (tail >= 0)
			{
				next[tail] = slot;
			}
			else
			{
				head = slot;
			}
			tail = slot;
			Count++;
			return slot;
		}

		/// <summary>Unlists the item under <paramref name="handle"/> when it is still <paramref name="item"/>.</summary>
		/// <param name="handle">The handle <see cref="Add"/> returned.</param>
		/// <param name="item">The item it was given for.</param>
		/// <returns>True when the item was listed there and is not any more.</returns>
		public bool Remove(int handle, T item)
		{
			if (handle < 0 || handle >= items.Length || item == null || !ReferenceEquals(items[handle], item))
			{
				return false;
			}
			int before = previous[handle];
			int after = next[handle];
			if (before >= 0)
			{
				next[before] = after;
			}
			else
			{
				head = after;
			}
			if (after >= 0)
			{
				previous[after] = before;
			}
			else
			{
				tail = before;
			}
			items[handle] = null;
			previous[handle] = -1;
			next[handle] = free;
			free = handle;
			Count--;
			return true;
		}

		/// <summary>The oldest listed item and its handle, without unlisting it.</summary>
		/// <param name="item">The oldest item, or null when the list is empty.</param>
		/// <param name="handle">Its handle, or -1.</param>
		/// <returns>True when the list holds anything.</returns>
		public bool TryPeekOldest(out T item, out int handle)
		{
			handle = head;
			item = head >= 0 ? items[head] : null;
			return head >= 0;
		}

		/// <summary>
		/// Makes room for <paramref name="capacity"/> items, keeping every handle. Never shrinks. Allocates, so it belongs
		/// with configuration, not with a tick.
		/// </summary>
		/// <param name="capacity">How many items should fit.</param>
		public void Grow(int capacity)
		{
			int old = items.Length;
			if (capacity <= old)
			{
				return;
			}
			Array.Resize(ref items, capacity);
			Array.Resize(ref previous, capacity);
			Array.Resize(ref next, capacity);
			// The new slots join the front of the free list, lowest first.
			for (int i = capacity - 1; i >= old; --i)
			{
				previous[i] = -1;
				next[i] = free;
				free = i;
			}
		}

		/// <summary>Unlists everything; the capacity is kept and every handle given out is stale.</summary>
		public void Clear()
		{
			Array.Clear(items, 0, items.Length);
			Relink();
		}

		private void Allocate(int capacity)
		{
			items = new T[capacity];
			previous = new int[capacity];
			next = new int[capacity];
			Relink();
		}

		/// <summary>Every slot free, in index order, and nothing listed.</summary>
		private void Relink()
		{
			int capacity = items.Length;
			for (int i = 0; i < capacity; ++i)
			{
				previous[i] = -1;
				next[i] = i + 1 < capacity ? i + 1 : -1;
			}
			free = 0;
			head = -1;
			tail = -1;
			Count = 0;
		}
	}
}
