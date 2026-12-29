using System.Collections.Generic;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>Something a character collides with whose pose or solidity is a function of the synced tick.</summary>
	public interface ITickPosed
	{
		/// <summary>
		/// Puts this object where (and as solid as) it is at server tick <paramref name="syncTick"/>. True when a transform or
		/// collider changed, so the caller syncs transforms once for all.
		/// </summary>
		bool PoseForTick(uint syncTick, double tickDelta);
	}

	/// <summary>
	/// A <see cref="ITickPosed"/> that can stand still: a door. While it rests a server leaves it out of the ticks, until it
	/// calls <see cref="TickPoser.Add"/> again because its state changed.
	/// </summary>
	public interface IRestingTickPosed : ITickPosed
	{
		/// <summary>
		/// True when posing this object, just posed for <paramref name="syncTick"/>, would change nothing at any later tick
		/// unless its state changes first.
		/// </summary>
		bool IsRestingFrom(uint syncTick, double tickDelta);
	}

	/// <summary>
	/// Poses every <see cref="ITickPosed"/> before each tick a character is simulated at, then Physics.SyncTransforms once:
	/// on the server at its tick's start (an EarlyStateUpdate loop callback, ahead of the client inputs); on a client
	/// before each predicted step, live or replayed
	/// (<see cref="CharacterPredictionController.OnPreReplicate"/>), at the server tick that step runs at, mapped exactly as
	/// the ships are (<see cref="FloatingBoats"/>, <see cref="Weather.WeatherExposureTick"/>).
	/// </summary>
	/// <remarks>
	/// Anything a predicted character collides with has to be where it was on the tick the character is simulated at, on
	/// the server, on the owner's live tick and on every tick the owner replays; otherwise the owner predicts against a
	/// world the server did not have and is corrected. Posing from a frame (Update, LateUpdate) does neither: a frame's
	/// idea of the tick is not the owner's tick, and a replay never rewinds it. One subscription per process, however
	/// many scenes and objects (a scene server hosts several scenes).
	/// <para>
	/// A server only ever goes forward a tick, so an object at rest (<see cref="IRestingTickPosed"/>) needs no pose until its
	/// state changes: ten copies of a town are hundreds of shut doors. A client replays earlier ticks and keeps them all.
	/// </para>
	/// </remarks>
	public static class TickPoser
	{
		/// <summary>The objects posed every tick.</summary>
		private static readonly List<ITickPosed> all = new List<ITickPosed>();
		/// <summary>The same objects, to ask whether one is among them: a loading scene registers hundreds of doors in one frame.</summary>
		private static readonly HashSet<ITickPosed> posing = new HashSet<ITickPosed>();
		/// <summary>The objects a server has left out because they rest.</summary>
		private static readonly HashSet<ITickPosed> resting = new HashSet<ITickPosed>();

		/// <summary>How many objects are posed every tick (tests).</summary>
		internal static int PosedCount => all.Count;
		private static CoreManager network;
		private static NetworkLoopManager time;
		private static readonly TickStart tickStart = new TickStart();
		private static bool attached;

		/// <summary>The (own, server) tick pair of the last predicted step this client posed for: what its drawn objects are mapped by.</summary>
		private static uint pairedClientTick, pairedServerTick;
		private static bool paired;

		private static int drawnFrame = -1;
		private static double drawnTick, drawnOffset;
		private static bool drawnOffsetSet;

		/// <summary>The server's pose at its tick's start.</summary>
		private sealed class TickStart : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => OnPreTick();
		}

		/// <summary>Registers an object (OnEnable), or has one at rest posed again (its state changed).</summary>
		public static void Add(ITickPosed posed)
		{
			if (posed != null && posing.Add(posed))
			{
				resting.Remove(posed);
				all.Add(posed);
			}
			Ensure();
		}

		/// <summary>Unregisters an object (OnDisable).</summary>
		public static void Remove(ITickPosed posed)
		{
			if (posing.Remove(posed))
			{
				all.Remove(posed);
			}
			else
			{
				resting.Remove(posed);
			}
			if (all.Count == 0 && resting.Count == 0)
			{
				Detach();
			}
		}

		/// <summary>Registers on the network's loop if it has not yet (the network may start after the objects).</summary>
		public static void Ensure()
		{
			CoreManager coreManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
			if (attached && ReferenceEquals(network, coreManager))
			{
				return;
			}
			Detach();
			if (all.Count == 0 || coreManager == null || coreManager.NetworkLoopManager == null)
			{
				return;
			}
			network = coreManager;
			time = coreManager.NetworkLoopManager;
			NetworkLanes.Register(time, tickStart);
			CharacterPredictionController.OnPreReplicate += OnPreReplicate;
			attached = true;
		}

		private static void Detach()
		{
			if (!ReferenceEquals(time, null))
			{
				NetworkLanes.Unregister(time, tickStart);
			}
			CharacterPredictionController.OnPreReplicate -= OnPreReplicate;
			network = null;
			time = null;
			attached = false;
			paired = false;
			drawnOffsetSet = false;
			drawnFrame = -1;
		}

		/// <summary>The server's live tick, before anything simulates it. A client poses from its predicted steps instead.</summary>
		private static void OnPreTick()
		{
			if (network != null && network.TransportManager.IsServerStarted)
			{
				PoseAll(time.Tick);
			}
		}

		/// <summary>A client's predicted step, live or replayed: the objects where they stood on the server tick it runs at.</summary>
		private static void OnPreReplicate(uint clientTick, uint serverTick)
		{
			if (network != null && !network.TransportManager.IsServerStarted)
			{
				pairedClientTick = clientTick;
				pairedServerTick = serverTick;
				paired = true;
				PoseAll(serverTick);
			}
		}

		/// <summary>
		/// The fractional server tick something ridden is drawn at this frame on a client: the last simulated tick, mapped, less
		/// the tick the owner's own character is drawn behind (<see cref="FloatingBoats.VisualInterpolationTicks"/>), plus how
		/// far the clock is into the next. A rider and the platform under them are then drawn at the same moment. The mapping is
		/// eased, as a correction can move it a tick. False on a server with no client, and before anything was simulated.
		/// </summary>
		public static bool TryGetDrawnTick(out double tick, out double tickDelta)
		{
			tick = 0.0;
			tickDelta = 0.0;
			Ensure();
			if (!attached || network == null || !network.TransportManager.IsClientStarted)
			{
				return false;
			}
			tickDelta = time.TickDelta();
			if (Time.frameCount != drawnFrame)
			{
				uint last = time.PresentedTick;
				uint synced;
				if (network.TransportManager.IsServerStarted)
				{
					synced = last;
				}
				else if (paired)
				{
					synced = FloatingBoats.SyncTick(false, Weather.WeatherExposureTick.Unset, Weather.WeatherExposureTick.Unset, pairedClientTick, pairedServerTick, last);
				}
				else if (!network.TryGetServerTick(out synced))
				{
					return false;
				}
				drawnFrame = Time.frameCount;
				double offset = (double)synced - last;
				if (!drawnOffsetSet || System.Math.Abs(offset - drawnOffset) > 8.0)
				{
					drawnOffset = offset;
					drawnOffsetSet = true;
				}
				else
				{
					double step = Time.unscaledDeltaTime / tickDelta * 0.25;
					drawnOffset = offset > drawnOffset ? System.Math.Min(offset, drawnOffset + step) : System.Math.Max(offset, drawnOffset - step);
				}
				drawnTick = last + drawnOffset - FloatingBoats.VisualInterpolationTicks + time.SubtickPercentage;
			}
			tick = drawnTick;
			return true;
		}

		private static void PoseAll(uint tick)
		{
			if (network == null)
			{
				attached = false;
				return;
			}
			bool changed = PoseAll(tick, time.TickDelta(), network.TransportManager.IsServerStarted);
			// Automatic transform sync is off: without this the character controller would test last tick's poses.
			if (changed)
			{
				Physics.SyncTransforms();
				if (!network.TransportManager.IsServerStarted)
				{
					// Several ticks are replayed in one frame: the motors' copy of the moving colliders is read again for each.
					KinematicCharacterController.MotorCollisionTick.Current++;
				}
			}
		}

		/// <summary>Poses the objects for <paramref name="tick"/>; true when one changed. <paramref name="forwardOnly"/>: no earlier tick will be asked for (a server).</summary>
		internal static bool PoseAll(uint tick, double tickDelta, bool forwardOnly)
		{
			if (!forwardOnly && resting.Count > 0)
			{
				// This process was a server and is now a client.
				all.AddRange(resting);
				posing.UnionWith(resting);
				resting.Clear();
			}
			bool changed = false;
			for (int i = all.Count - 1; i >= 0; i--)
			{
				ITickPosed posed = all[i];
				if (posed == null || (posed is Object unityObject && unityObject == null))
				{
					all.RemoveAt(i);
					posing.Remove(posed);
					continue;
				}
				changed |= posed.PoseForTick(tick, tickDelta);
				if (forwardOnly && posed is IRestingTickPosed rests && rests.IsRestingFrom(tick, tickDelta))
				{
					all.RemoveAt(i);
					posing.Remove(posed);
					resting.Add(posed);
				}
			}
			return changed;
		}
	}
}
