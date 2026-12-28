using System;
using System.Collections.Generic;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Core;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Steps the <see cref="SwitchTargetMover"/>s that have something under way, once a frame, and none of the others.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A world has thousands of doors and nearly all of them stand still. Each had its own <c>Update</c>, which worked out
	/// from the shared tick, every frame, that it was where it already stood. A mover now joins this list when something
	/// changes (<see cref="Wake"/>) and leaves it on the frame it finds itself at rest (<see cref="SwitchTargetMover.IsAtRest"/>),
	/// so a still door costs a frame nothing.
	/// </para>
	/// <para>
	/// The colliders are not this list's business: <see cref="TickPoser"/> still poses every mover on every live and replayed
	/// tick. A replay can draw a settled door back to an earlier pose; the mover wakes when that happens, and the next frame
	/// puts it right.
	/// </para>
	/// </remarks>
	public static class SwitchMoverFrames
	{
		private static readonly List<SwitchTargetMover> awake = new List<SwitchTargetMover>();
		private static Driver driver;

		/// <summary>The server tick this frame draws the movers at.</summary>
		private static DrawnTickClock clock;

		/// <summary>The server tick this frame draws the movers at; false without a running network.</summary>
		internal static bool TryGetDrawnTick(out double tick)
		{
			tick = clock.Tick;
			return clock.IsRunning;
		}

		/// <summary>Moves the clock on to this frame.</summary>
		private static void AdvanceClock()
		{
			CoreManager coreManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
			if (coreManager == null || !coreManager.TryGetDrawnServerTick(out double shared))
			{
				clock = default;
				return;
			}
			clock.Advance(shared, Time.unscaledDeltaTime / coreManager.NetworkLoopManager.TickDelta());
		}

		/// <summary>How many movers the next frame steps.</summary>
		public static int AwakeCount => awake.Count;

		/// <summary>Puts a mover on the list; nothing if it is there already.</summary>
		internal static void Wake(SwitchTargetMover mover)
		{
			if (mover.FrameSlot >= 0)
			{
				return;
			}
			mover.FrameSlot = awake.Count;
			awake.Add(mover);
			if (driver == null && Application.isPlaying)
			{
				var host = new GameObject("Switch Mover Frames") { hideFlags = HideFlags.HideAndDontSave };
				UnityEngine.Object.DontDestroyOnLoad(host);
				driver = host.AddComponent<Driver>();
			}
		}

		/// <summary>Takes a mover off the list; the last one takes its slot.</summary>
		internal static void Sleep(SwitchTargetMover mover)
		{
			int slot = mover.FrameSlot;
			if (slot < 0)
			{
				return;
			}
			mover.FrameSlot = -1;
			int last = awake.Count - 1;
			if (slot != last)
			{
				SwitchTargetMover moved = awake[last];
				awake[slot] = moved;
				moved.FrameSlot = slot;
			}
			awake.RemoveAt(last);
		}

		/// <summary>One frame: steps every mover on the list and takes off the ones that came to rest.</summary>
		internal static void StepAll()
		{
			// Backwards: a mover that leaves is replaced by one already stepped. One that wakes during the pass waits a frame.
			for (int i = awake.Count - 1; i >= 0; i--)
			{
				if (i >= awake.Count)
				{
					continue;
				}
				SwitchTargetMover mover = awake[i];
				try
				{
					if (mover.StepFrame())
					{
						Sleep(mover);
					}
				}
				catch (Exception exception)
				{
					// As separate Updates would have it: one mover's fault stops no other.
					Debug.LogException(exception, mover);
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			awake.Clear();
			clock = default;
			driver = null;
		}

		/// <summary>The one <c>Update</c> behind every mover.</summary>
		private sealed class Driver : MonoBehaviour
		{
			private void Update()
			{
				// The network may start, or be replaced, while every mover rests: each mover's Update used to look.
				TickPoser.Ensure();
				AdvanceClock();
				StepAll();
			}
		}
	}
}
