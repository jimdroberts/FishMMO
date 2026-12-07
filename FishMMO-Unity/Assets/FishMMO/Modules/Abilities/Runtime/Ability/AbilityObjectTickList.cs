using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;

namespace FishMMO.Shared
{
	/// <summary>
	/// The ability objects in flight on one <see cref="TimeManager"/>, stepped from a single subscription
	/// (<see cref="TimeManager.OnLateTick"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each object used to subscribe to OnTick itself. With hundreds in flight, every spawn and every end copied the whole
	/// subscriber list, a cost and an amount of garbage that grew with the square of the fight. Joining and leaving this list
	/// allocate nothing once it has grown.
	/// </para>
	/// <para>
	/// When an object is stepped has not changed: after every character has run its tick, in the order the objects were made.
	/// One made while the characters run theirs, or by another object's step, is first stepped on the next tick, as a handler
	/// added to an event while it is being raised is; the owner's copy and the server's count their steps from the same input
	/// only because of that. One made earlier in the tick (a message just read) is stepped on it.
	/// </para>
	/// </remarks>
	internal sealed class AbilityObjectTickList
	{
		private struct Entry
		{
			public AbilityObject Object;
			/// <summary>Made during this tick's OnTick: the walk that follows passes it by.</summary>
			public bool WaitOneWalk;
		}

		private static readonly Dictionary<TimeManager, AbilityObjectTickList> byTimeManager = new Dictionary<TimeManager, AbilityObjectTickList>();

		private readonly List<Entry> entries = new List<Entry>();
		private readonly TimeManager timeManager;
		private readonly Action walk;
		private int live;
		private bool walking;
		private bool subscribed;

		/// <summary>Objects on the list.</summary>
		internal int Count => live;

		internal AbilityObjectTickList(TimeManager timeManager)
		{
			this.timeManager = timeManager;
			walk = Walk;
		}

		/// <summary>Puts an object at the end of its clock's list; one already on a list leaves that first.</summary>
		internal static void Join(TimeManager timeManager, AbilityObject abilityObject)
		{
			if (!byTimeManager.TryGetValue(timeManager, out AbilityObjectTickList list))
			{
				byTimeManager[timeManager] = list = new AbilityObjectTickList(timeManager);
			}
			list.Add(abilityObject, timeManager.IsInvokingOnTick);
		}

		internal void Add(AbilityObject abilityObject, bool duringOnTick)
		{
			abilityObject.TickList?.Leave(abilityObject);
			abilityObject.TickList = this;
			abilityObject.TickSlot = entries.Count;
			entries.Add(new Entry { Object = abilityObject, WaitOneWalk = duringOnTick });
			live++;
			if (!subscribed && !ReferenceEquals(timeManager, null))
			{
				subscribed = true;
				timeManager.OnLateTick += walk;
			}
		}

		/// <summary>Takes an object off the list; it is not stepped again, even by a walk under way.</summary>
		internal void Leave(AbilityObject abilityObject)
		{
			if (!ReferenceEquals(abilityObject.TickList, this))
			{
				return;
			}
			entries[abilityObject.TickSlot] = default;
			abilityObject.TickList = null;
			abilityObject.TickSlot = -1;
			live--;
			if (live == 0 && !walking)
			{
				Retire();
			}
		}

		/// <summary>Steps every object that was on the list when the walk began.</summary>
		internal void Walk()
		{
			walking = true;
			Exception failure = null;
			try
			{
				int count = entries.Count;
				for (int i = 0; i < count; i++)
				{
					Entry entry = entries[i];
					if (ReferenceEquals(entry.Object, null))
					{
						continue;
					}
					if (entry.Object == null)
					{
						// Destroyed without its OnDestroy: Unity runs none for an object that was never active.
						Leave(entry.Object);
						continue;
					}
					if (entry.WaitOneWalk)
					{
						entry.WaitOneWalk = false;
						entries[i] = entry;
						continue;
					}
					try
					{
						entry.Object.OnTick();
					}
					catch (Exception ex)
					{
						// One object's fault is its own: the others still step, and the clock reports it after.
						failure ??= ex;
					}
				}
			}
			finally
			{
				walking = false;
				Compact();
			}
			if (failure != null)
			{
				throw new InvalidOperationException("An ability object's tick failed.", failure);
			}
		}

		private void Compact()
		{
			if (live == 0)
			{
				Retire();
				return;
			}
			if (live == entries.Count)
			{
				return;
			}
			int to = 0;
			for (int i = 0; i < entries.Count; i++)
			{
				Entry entry = entries[i];
				if (ReferenceEquals(entry.Object, null))
				{
					continue;
				}
				if (to != i)
				{
					entries[to] = entry;
					entry.Object.TickSlot = to;
				}
				to++;
			}
			entries.RemoveRange(to, entries.Count - to);
		}

		/// <summary>Nothing in flight: off the clock, and forgotten with it once it is gone.</summary>
		private void Retire()
		{
			entries.Clear();
			if (!subscribed)
			{
				return;
			}
			subscribed = false;
			timeManager.OnLateTick -= walk;
			if (timeManager == null)
			{
				byTimeManager.Remove(timeManager);
			}
		}
	}
}
