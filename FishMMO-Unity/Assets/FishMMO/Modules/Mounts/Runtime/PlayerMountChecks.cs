using System;
using System.Collections.Generic;
using FishMMO.Logging;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// The server's periodic look at each player's mount (<see cref="MountController.ServerCheckPlayer"/>), from one tick
	/// subscription for all of them.
	/// </summary>
	/// <remarks>
	/// Every player used to hold its own subscription and count down to its check, on foot or riding: a call for every player
	/// on every tick to do nothing on seven of eight. Here a player stands in one of <see cref="MountController.ServerCheckTicks"/>
	/// buckets and a tick visits one bucket. Each player is checked on the same ticks as its own countdown gave: first
	/// <see cref="MountController.ServerStartGraceTicks"/> after it joined, then every <see cref="MountController.ServerCheckTicks"/>.
	/// The tick is <see cref="NetworkLoopSteps.EarlyFixedUpdate"/>.
	/// </remarks>
	internal sealed class PlayerMountChecks : INetworkLoopStepCallback
	{
		/// <summary>One player's place.</summary>
		internal sealed class Entry
		{
			public Action Check;
			/// <summary>Visits still to pass over before the first check.</summary>
			public int Skip;
			public int Bucket;
			public int Index;
			public PlayerMountChecks Owner;
		}

		private static readonly Dictionary<NetworkLoopManager, PlayerMountChecks> lists = new Dictionary<NetworkLoopManager, PlayerMountChecks>();

		private readonly List<Entry>[] buckets;
		private NetworkLoopManager networkLoopManager;
		private int cursor;
		private int count;

		internal PlayerMountChecks()
		{
			buckets = new List<Entry>[MountController.ServerCheckTicks];
			for (int i = 0; i < buckets.Length; i++)
			{
				buckets[i] = new List<Entry>();
			}
		}

		/// <summary>Adds a player's check to <paramref name="networkLoopManager"/>'s list.</summary>
		public static Entry Join(NetworkLoopManager networkLoopManager, Action check)
		{
			networkLoopManager = NetworkLanes.Clock(networkLoopManager);
			if (!lists.TryGetValue(networkLoopManager, out PlayerMountChecks list))
			{
				list = new PlayerMountChecks { networkLoopManager = networkLoopManager };
				lists[networkLoopManager] = list;
				NetworkLanes.Register(networkLoopManager, list);
			}
			return list.Add(check, MountController.ServerStartGraceTicks);
		}

		/// <summary>Adds a check that first runs on the <paramref name="firstAfter"/>th tick from now (1 = the next).</summary>
		internal Entry Add(Action check, int firstAfter)
		{
			int bucket = (cursor + firstAfter) % buckets.Length;
			var entry = new Entry
			{
				Check = check,
				Skip = (firstAfter - 1) / buckets.Length,
				Bucket = bucket,
				Index = buckets[bucket].Count,
				Owner = this,
			};
			buckets[bucket].Add(entry);
			count++;
			return entry;
		}

		/// <summary>Takes a check out; the list drops its tick subscription with its last one.</summary>
		public static void Leave(Entry entry)
		{
			PlayerMountChecks list = entry?.Owner;
			if (list == null)
			{
				return;
			}
			entry.Owner = null;
			List<Entry> bucket = list.buckets[entry.Bucket];
			int last = bucket.Count - 1;
			Entry moved = bucket[last];
			bucket[entry.Index] = moved;
			moved.Index = entry.Index;
			bucket.RemoveAt(last);
			if (--list.count == 0 && !ReferenceEquals(list.networkLoopManager, null))
			{
				NetworkLanes.Unregister(list.networkLoopManager, list);
				lists.Remove(list.networkLoopManager);
			}
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Tick();

		/// <summary>One tick: the checks of the bucket whose turn it is.</summary>
		internal void Tick()
		{
			cursor = (cursor + 1) % buckets.Length;
			List<Entry> bucket = buckets[cursor];
			// From the end: a check that takes its own player out moves only an entry already visited into its place.
			for (int i = bucket.Count - 1; i >= 0; i--)
			{
				if (i >= bucket.Count)
				{
					continue;
				}
				Entry entry = bucket[i];
				if (entry.Skip > 0)
				{
					entry.Skip--;
					continue;
				}
				try
				{
					entry.Check();
				}
				catch (Exception ex)
				{
					// One player's failure stays its own, as separate subscriptions kept it.
					Log.Error("PlayerMountChecks", "A player's mount check failed.", ex);
				}
			}
		}
	}
}
