using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// Writes the pose observers draw for every NPC on the server, from one loop callback on the late fixed step.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why not each NPC's own late step.</b> A behaviour with a fixed update has its system stepped by the network layer
	/// twice a tick: found, asked who controls it, given a simulation context, its callbacks walked. An NPC does nothing there
	/// but hand over its pose, since the server steps it from <see cref="ServerStepSchedule"/>. So on the server an NPC leaves
	/// that simulation at its first late step (<see cref="CharacterPredictionController"/>) and is walked here, one read of its
	/// transform a tick.
	/// </para>
	/// <para>
	/// <b>When.</b> The late fixed step, after every NPC has moved (the brains and the schedule run on the early one) and
	/// before the tick's state is written.
	/// </para>
	/// </remarks>
	internal sealed class ServerPosePass : INetworkLoopStepCallback
	{
		/// <summary>The place of an NPC in no pass.</summary>
		internal const int Outside = -1;

		private static readonly Dictionary<NetworkLoopManager, ServerPosePass> passes = new Dictionary<NetworkLoopManager, ServerPosePass>();

		private readonly List<CharacterPredictionController> members = new List<CharacterPredictionController>(256);

		/// <summary>NPCs whose pose this pass writes.</summary>
		public int Count => members.Count;

		/// <summary>The pass of <paramref name="networkLoopManager"/>, registered on its late fixed step on first use.</summary>
		public static ServerPosePass For(NetworkLoopManager networkLoopManager)
		{
			networkLoopManager = NetworkLanes.Clock(networkLoopManager);
			if (networkLoopManager == null)
			{
				return null;
			}
			if (!passes.TryGetValue(networkLoopManager, out ServerPosePass pass))
			{
				pass = new ServerPosePass();
				passes[networkLoopManager] = pass;
				NetworkLanes.Register(networkLoopManager, pass);
			}
			return pass;
		}

		public void Add(CharacterPredictionController member)
		{
			if (member.PosePassIndex == Outside)
			{
				member.PosePassIndex = members.Count;
				members.Add(member);
			}
		}

		/// <summary>Removes a member; the last one takes its place. Each only writes itself, so their order means nothing.</summary>
		public void Remove(CharacterPredictionController member)
		{
			int index = member.PosePassIndex;
			member.PosePassIndex = Outside;
			if (index < 0 || index >= members.Count || !ReferenceEquals(members[index], member))
			{
				return;
			}
			int last = members.Count - 1;
			CharacterPredictionController moved = members[last];
			members.RemoveAt(last);
			if (index != last)
			{
				members[index] = moved;
				moved.PosePassIndex = index;
			}
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateFixedUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			for (int i = 0; i < members.Count; i++)
			{
				try
				{
					members[i].WriteServerPose();
				}
				catch (Exception ex)
				{
					FishMMO.Logging.Log.Error("ServerPosePass", $"Writing an NPC's pose failed. {ex}");
				}
			}
		}
	}

	/// <summary>
	/// Which ticks a pose is given to the network layer: every tick it changes, and a few after it stops.
	/// </summary>
	/// <remarks>
	/// A member assigned the value it holds sends nothing, and costs a history slot and a comparison all the same. The few
	/// ticks after the last change are for the stop itself: a receiver carries a moving pose on until it is told, and the
	/// sender tells it by meeting the same value again.
	/// </remarks>
	internal struct PoseWriteGate
	{
		/// <summary>Ticks a pose at rest is still written.</summary>
		internal const int SettleTicks = 4;

		private UnityEngine.Vector3 position;
		private UnityEngine.Quaternion rotation;
		private int left;
		private bool known;

		/// <summary>Whether to write this tick's pose; what it answers yes to counts as written.</summary>
		public bool Take(UnityEngine.Vector3 nextPosition, UnityEngine.Quaternion nextRotation)
		{
			if (known && nextPosition.Equals(position) && nextRotation.Equals(rotation))
			{
				if (left == 0)
				{
					return false;
				}
				left--;
				return true;
			}
			position = nextPosition;
			rotation = nextRotation;
			known = true;
			left = SettleTicks;
			return true;
		}

		/// <summary>The next pose is written whatever it is.</summary>
		public void Forget() => known = false;
	}
}
