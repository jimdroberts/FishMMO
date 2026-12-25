using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// Wakes the server's sleeping exposure controllers on the ticks they sample the weather on: once per tick, before the
	/// players step, every controller listed under a sample interval the tick is a boundary of is woken
	/// (<see cref="PlayerStateWake.Wake"/>), so the batched step calls it on exactly that tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A controller lists itself when it goes to sleep (<see cref="WeatherExposureController.HandOffToStage"/>) and stays
	/// listed while it is spawned; it leaves on a reset or a stop. Controllers are grouped by sample interval, which is the
	/// prefab's setting over the tick rate, and by phase within it (<see cref="FishMMO.Core.WeatherExposureRules.SamplePhase"/>),
	/// so there is one group per phase in practice and each tick wakes the one whose turn it is: a tick costs one modulo per
	/// group, and one array write per controller woken.
	/// </para>
	/// <para>
	/// The tick is the server's own (<see cref="NetworkLoopManager.Tick"/>, the same during the pre-tick as during the tick:
	/// the tick advances last), which is the weather tick a server step samples on
	/// (<see cref="FishMMO.Core.WeatherExposureRules.ServerWeatherTick"/>). The pre-tick is
	/// <see cref="NetworkLoopSteps.EarlyStateUpdate"/>, the first step of a tick, so every listed controller is woken before
	/// the players' batch opens on <see cref="NetworkLoopSteps.EarlyFixedUpdate"/>. Main thread only.
	/// </para>
	/// </remarks>
	public sealed class WeatherExposureWakeSchedule : INetworkLoopStepCallback
	{
		/// <summary>Members listed under one sample interval.</summary>
		private sealed class Group
		{
			public uint Interval;
			public uint Phase;
			public WeatherExposureController[] Members = new WeatherExposureController[16];
			public int Count;
		}

		private static readonly Dictionary<NetworkLoopManager, WeatherExposureWakeSchedule> schedules = new Dictionary<NetworkLoopManager, WeatherExposureWakeSchedule>();

		private readonly List<Group> groups = new List<Group>();
		private NetworkLoopManager networkLoopManager;

		/// <summary>A schedule driven by hand (tests); <see cref="For"/> gives the network loop's.</summary>
		internal WeatherExposureWakeSchedule() { }

		/// <summary>Controllers listed, over every interval.</summary>
		public int Count
		{
			get
			{
				int count = 0;
				for (int i = 0; i < groups.Count; i++)
				{
					count += groups[i].Count;
				}
				return count;
			}
		}

		/// <summary>Controllers woken since the process started.</summary>
		public static long Wakes;

		/// <summary>
		/// The schedule for <paramref name="networkLoopManager"/>, registered on its pre-tick
		/// (<see cref="NetworkLoopSteps.EarlyStateUpdate"/>) on first use; null without one.
		/// </summary>
		public static WeatherExposureWakeSchedule For(NetworkLoopManager networkLoopManager)
		{
			networkLoopManager = NetworkLanes.Clock(networkLoopManager);
			if (networkLoopManager is null)
			{
				return null;
			}
			if (!schedules.TryGetValue(networkLoopManager, out WeatherExposureWakeSchedule schedule))
			{
				schedule = new WeatherExposureWakeSchedule { networkLoopManager = networkLoopManager };
				schedules[networkLoopManager] = schedule;
				NetworkLanes.Register(networkLoopManager, schedule);
			}
			return schedule;
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			if (networkLoopStep == NetworkLoopSteps.EarlyStateUpdate)
			{
				PreTick();
			}
		}

		/// <summary>Lists <paramref name="controller"/> under <paramref name="interval"/> (at least 1) with no phase.</summary>
		internal void Add(WeatherExposureController controller, uint interval) => Add(controller, interval, 0u);

		/// <summary>
		/// Lists <paramref name="controller"/> under <paramref name="interval"/> (at least 1) and <paramref name="phase"/> (taken
		/// within the interval); it must not be listed already.
		/// </summary>
		internal void Add(WeatherExposureController controller, uint interval, uint phase)
		{
			if (controller is null)
			{
				return;
			}
			if (interval == 0u)
			{
				interval = 1u;
			}
			phase %= interval;
			Group group = null;
			for (int i = 0; i < groups.Count; i++)
			{
				if (groups[i].Interval == interval && groups[i].Phase == phase)
				{
					group = groups[i];
					break;
				}
			}
			if (group is null)
			{
				group = new Group { Interval = interval, Phase = phase };
				groups.Add(group);
			}
			if (group.Count == group.Members.Length)
			{
				Array.Resize(ref group.Members, group.Members.Length * 2);
			}
			controller.WakeInterval = interval;
			controller.WakePhase = phase;
			controller.WakeIndex = group.Count;
			group.Members[group.Count++] = controller;
		}

		/// <summary>Takes <paramref name="controller"/> off the schedule; nothing when it is not listed here.</summary>
		internal void Remove(WeatherExposureController controller)
		{
			if (controller is null || controller.WakeIndex < 0)
			{
				return;
			}
			for (int i = 0; i < groups.Count; i++)
			{
				Group group = groups[i];
				int index = controller.WakeIndex;
				if (group.Interval != controller.WakeInterval || group.Phase != controller.WakePhase || index >= group.Count
					|| !ReferenceEquals(group.Members[index], controller))
				{
					continue;
				}
				// The last member takes the leaver's place; order does not matter, every member of a group wakes together.
				int last = group.Count - 1;
				WeatherExposureController moved = group.Members[last];
				group.Members[index] = moved;
				moved.WakeIndex = index;
				group.Members[last] = null;
				group.Count = last;
				break;
			}
			controller.WakeIndex = -1;
			controller.WakeInterval = 0u;
			controller.WakePhase = 0u;
		}

		/// <summary>The schedule of <paramref name="networkLoopManager"/> when one has been made, without making one.</summary>
		internal static WeatherExposureWakeSchedule Existing(NetworkLoopManager networkLoopManager)
		{
			return networkLoopManager is not null && schedules.TryGetValue(networkLoopManager, out WeatherExposureWakeSchedule schedule) ? schedule : null;
		}

		/// <summary>
		/// The members <see cref="WakeDue"/> wakes on <paramref name="serverTick"/>, written to the front of
		/// <paramref name="into"/> (grown when short), in the order it wakes them; how many.
		/// </summary>
		internal int CollectDue(uint serverTick, ref WeatherExposureController[] into)
		{
			uint weatherTick = FishMMO.Core.WeatherExposureRules.ServerWeatherTick(serverTick);
			int count = 0;
			for (int i = 0; i < groups.Count; i++)
			{
				Group group = groups[i];
				if (group.Count == 0 || !FishMMO.Core.WeatherExposureRules.IsSampleTick(weatherTick, group.Interval, group.Phase))
				{
					continue;
				}
				if (into.Length < count + group.Count)
				{
					Array.Resize(ref into, Math.Max(into.Length * 2, count + group.Count));
				}
				Array.Copy(group.Members, 0, into, count, group.Count);
				count += group.Count;
			}
			return count;
		}

		private void PreTick()
		{
			WakeDue(networkLoopManager.Tick);
		}

		/// <summary>Wakes every controller listed under an interval and phase <paramref name="serverTick"/> is a sample tick of.</summary>
		internal void WakeDue(uint serverTick)
		{
			uint weatherTick = FishMMO.Core.WeatherExposureRules.ServerWeatherTick(serverTick);
			for (int i = 0; i < groups.Count; i++)
			{
				Group group = groups[i];
				if (group.Count == 0 || !FishMMO.Core.WeatherExposureRules.IsSampleTick(weatherTick, group.Interval, group.Phase))
				{
					continue;
				}
				WeatherExposureController[] members = group.Members;
				for (int m = 0; m < group.Count; m++)
				{
					members[m].WakeForSample();
				}
				Wakes += group.Count;
			}
		}
	}
}
