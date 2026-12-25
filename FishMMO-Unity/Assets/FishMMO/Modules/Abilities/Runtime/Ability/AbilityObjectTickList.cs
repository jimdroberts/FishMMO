using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// The ability objects in flight on one <see cref="NetworkLoopManager"/>, stepped from a single step callback
	/// (<see cref="NetworkLoopSteps.LateFixedUpdate"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each object used to subscribe to the tick itself. With hundreds in flight, every spawn and every end copied the whole
	/// subscriber list, a cost and an amount of garbage that grew with the square of the fight. Joining and leaving this list
	/// allocate nothing once it has grown.
	/// </para>
	/// <para>
	/// When an object is stepped has not changed: after every character has run its tick, in the order the objects of its scene
	/// copy were made. One made while the characters run theirs, or by another object's step, is first stepped on the next
	/// tick, as a handler added to an event while it is being raised is; the owner's copy and the server's count their steps
	/// from the same input only because of that. One made earlier in the tick (a message just read) is stepped on it.
	/// </para>
	/// <para>
	/// <b>One scene copy after another.</b> Each copy's objects are a <see cref="Lane"/> of their own, walked whole before the
	/// next copy's, so what one copy has in flight never decides the order of another's, and a lane can be handed to the
	/// thread that works its copy (<see cref="Lane.Step"/>). Objects in different copies never meet.
	/// </para>
	/// </remarks>
	internal sealed class AbilityObjectTickList : INetworkLoopStepCallback
	{
		private struct Entry
		{
			public AbilityObject Object;
			/// <summary>Made during this tick's OnTick: the walk that follows passes it by.</summary>
			public bool WaitOneWalk;
		}

		/// <summary>One scene copy's objects, in the order they were made.</summary>
		internal sealed class Lane
		{
			/// <summary>The copy; null for objects in no loaded scene.</summary>
			internal SceneCopy Copy;
			private readonly List<Entry> entries = new List<Entry>();
			private int live;
			/// <summary>How many places the walk under way covers: one joining during it waits for the next.</summary>
			private int due;
			private Exception failure;

			internal int Live => live;
			internal int Order => Copy != null ? Copy.Number : -1;

			internal void Add(AbilityObject abilityObject, bool waitOneWalk)
			{
				abilityObject.TickLane = this;
				abilityObject.TickSlot = entries.Count;
				entries.Add(new Entry { Object = abilityObject, WaitOneWalk = waitOneWalk });
				live++;
			}

			internal void Remove(AbilityObject abilityObject)
			{
				entries[abilityObject.TickSlot] = default;
				abilityObject.TickList = null;
				abilityObject.TickLane = null;
				abilityObject.TickSlot = -1;
				live--;
			}

			internal void BeginWalk() => due = entries.Count;

			/// <summary>Steps every object that was here when the walk began. Touches nothing of any other lane.</summary>
			internal void Step()
			{
				int count = due;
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
						Remove(entry.Object);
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

			/// <summary>Closes the places left empty, in order. Returns the first fault of the walk, or null.</summary>
			internal Exception EndWalk()
			{
				Exception fault = failure;
				failure = null;
				if (live == entries.Count)
				{
					return fault;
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
				return fault;
			}

			internal void Empty()
			{
				Copy = null;
				entries.Clear();
			}
		}

		private static readonly Dictionary<NetworkLoopManager, AbilityObjectTickList> byNetworkLoopManager =
			new Dictionary<NetworkLoopManager, AbilityObjectTickList>(FishMMO.Core.KeyComparers.For<NetworkLoopManager>());

		/// <summary>The copies with anything in flight, in <see cref="SceneCopy.Number"/> order between walks.</summary>
		private readonly List<Lane> lanes = new List<Lane>();
		private readonly Stack<Lane> spareLanes = new Stack<Lane>();
		private readonly NetworkLoopManager networkLoopManager;
		private bool walking;
		private bool subscribed;

		/// <summary>Objects on the list.</summary>
		internal int Count
		{
			get
			{
				int live = 0;
				for (int i = 0; i < lanes.Count; i++)
				{
					live += lanes[i].Live;
				}
				return live;
			}
		}

		/// <summary>Copies with anything in flight, for tests.</summary>
		internal int LaneCount => lanes.Count;

		internal AbilityObjectTickList(NetworkLoopManager networkLoopManager)
		{
			this.networkLoopManager = networkLoopManager;
		}

		/// <summary>Puts an object at the end of its copy's lane on its clock's list; one already on a list leaves that first.</summary>
		/// <remarks>
		/// One joining while systems run their fixed updates (<see cref="NetworkLoopManager.SimulationType"/> is not
		/// <see cref="SimulationType.None"/>: the characters running their tick) waits one walk.
		/// </remarks>
		internal static void Join(NetworkLoopManager networkLoopManager, AbilityObject abilityObject)
		{
			// Asked of its caster's own loop, which is the one running its systems now.
			bool duringOnTick = networkLoopManager.SimulationType != SimulationType.None;
			networkLoopManager = NetworkLanes.Clock(networkLoopManager);
			if (!byNetworkLoopManager.TryGetValue(networkLoopManager, out AbilityObjectTickList list))
			{
				byNetworkLoopManager[networkLoopManager] = list = new AbilityObjectTickList(networkLoopManager);
			}
			list.Add(abilityObject, duringOnTick);
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateFixedUpdate;

		/// <summary>Steps every object on the list once the tick's fixed updates have run.</summary>
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Walk();

		internal void Add(AbilityObject abilityObject, bool duringOnTick)
		{
			abilityObject.TickList?.Leave(abilityObject);
			abilityObject.TickList = this;
			Scene scene = abilityObject.gameObject.scene;
			LaneOf(scene.IsValid() ? SceneCopy.For(scene) : null).Add(abilityObject, duringOnTick);
			if (!subscribed && networkLoopManager != null)
			{
				subscribed = true;
				NetworkLanes.Register(networkLoopManager, this);
			}
		}

		private Lane LaneOf(SceneCopy copy)
		{
			for (int i = 0; i < lanes.Count; i++)
			{
				if (ReferenceEquals(lanes[i].Copy, copy))
				{
					return lanes[i];
				}
			}
			Lane lane = spareLanes.Count > 0 ? spareLanes.Pop() : new Lane();
			lane.Copy = copy;
			lanes.Add(lane);
			if (!walking)
			{
				MoveLastToItsPlace(lanes.Count - 1);
			}
			return lane;
		}

		/// <summary>Moves the lane at <paramref name="index"/> back to its place among those before it, which are in order.</summary>
		private void MoveLastToItsPlace(int index)
		{
			Lane lane = lanes[index];
			while (index > 0 && lanes[index - 1].Order > lane.Order)
			{
				lanes[index] = lanes[index - 1];
				index--;
			}
			lanes[index] = lane;
		}

		/// <summary>Takes an object off the list; it is not stepped again, even by a walk under way.</summary>
		internal void Leave(AbilityObject abilityObject)
		{
			if (!ReferenceEquals(abilityObject.TickList, this))
			{
				return;
			}
			Lane lane = abilityObject.TickLane;
			lane.Remove(abilityObject);
			if (lane.Live == 0 && !walking)
			{
				Drop(lanes.IndexOf(lane));
				RetireIfEmpty();
			}
		}

		/// <summary>Steps every object that was on the list when the walk began.</summary>
		internal void Walk()
		{
			walking = true;
			Exception failure = null;
			int count = lanes.Count;
			try
			{
				for (int i = 0; i < count; i++)
				{
					lanes[i].BeginWalk();
				}
				for (int i = 0; i < count; i++)
				{
					lanes[i].Step();
				}
			}
			finally
			{
				walking = false;
				// The copies that had nothing in flight until this walk go to their places; those with nothing left go.
				for (int i = count; i < lanes.Count; i++)
				{
					MoveLastToItsPlace(i);
				}
				for (int i = lanes.Count - 1; i >= 0; i--)
				{
					// Backwards, so the fault kept is the first copy's.
					failure = lanes[i].EndWalk() ?? failure;
					if (lanes[i].Live == 0)
					{
						Drop(i);
					}
				}
				RetireIfEmpty();
			}
			if (failure != null)
			{
				throw new InvalidOperationException("An ability object's tick failed.", failure);
			}
		}

		private void Drop(int index)
		{
			Lane lane = lanes[index];
			lanes.RemoveAt(index);
			lane.Empty();
			spareLanes.Push(lane);
		}

		/// <summary>Nothing in flight: off the clock.</summary>
		/// <remarks>
		/// Kept for the clock's next object. A <see cref="NetworkLoopManager"/> is not an engine object, so it has no destroyed state
		/// to forget the list on; an empty list holds no object.
		/// </remarks>
		private void RetireIfEmpty()
		{
			if (lanes.Count > 0 || !subscribed)
			{
				return;
			}
			subscribed = false;
			NetworkLanes.Unregister(networkLoopManager, this);
		}
	}
}
