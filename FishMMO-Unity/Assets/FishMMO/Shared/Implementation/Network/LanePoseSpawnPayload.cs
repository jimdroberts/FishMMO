using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Serializers;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where a spawned object stands, written without reading its Transform: what a server split into lanes
	/// (<see cref="NetworkLanes"/>) sends in place of Nucleus's own <see cref="UnityTransformSpawnPayload"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The lanes write their players' spawns at once, on several threads, and Unity gives a Transform to the main thread alone.
	/// An object the observer streaming knows is written where that has it now. Any other is written where it stood when it
	/// started, which is right for what is left: things placed in a scene.
	/// </para>
	/// <para>
	/// A client reads it as the payload it replaces: the same values in the same order.
	/// </para>
	/// </remarks>
	public sealed class LanePoseSpawnPayload : UnityTransformSpawnPayload
	{
		private NetworkSystemObject networkObject;
		private Vector3 startPosition;
		private Quaternion startRotation = Quaternion.identity;
		private Vector3 startScale = Vector3.one;

		/// <inheritdoc/>
		public override void WriteSpawnPayload(Writer writer, NetworkSystem networkSystem)
		{
			if (!NetworkLanes.InParallelStep || networkObject is null)
			{
				base.WriteSpawnPayload(writer, networkSystem);
				return;
			}
			if (ObserverStreamingRegistry.Get(networkObject) is ObserverStreamingEntry entry)
			{
				entry.GetPoseNow(out Position, out Rotation, out Scale);
			}
			else
			{
				Position = startPosition;
				Rotation = startRotation;
				Scale = startScale;
			}
			ParentId = networkSystem.ParentId;

			writer.WriteUInt32(ParentId, Nucleus.Serializers.CompressionLevel.Tight);
			writer.Write(Position);
			writer.Write(Rotation);
			writer.Write(Scale);
		}

		/// <inheritdoc/>
		public override void OnReturn()
		{
			base.OnReturn();
			networkObject = null;
			startPosition = Vector3.zero;
			startRotation = Quaternion.identity;
			startScale = Vector3.one;
		}

		#region Giving it to what starts

		/// <summary>Systems that started since the lanes last wrote. Nucleus links a server's system to its object only after this.</summary>
		private static readonly List<NetworkSystem> started = new List<NetworkSystem>();

		private static readonly BeforeWriting beforeWriting = new BeforeWriting();

		/// <summary>Runs on the main thread, just before the lanes write.</summary>
		private sealed class BeforeWriting : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateSerialize;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => ReplaceStarted();
		}

		/// <summary>Has every object that starts on a lane from here on carry this payload where it would carry Nucleus's own.</summary>
		internal static void Install(IReadOnlyList<NetworkLanes.Lane> lanes)
		{
			started.Clear();
			foreach (NetworkLanes.Lane lane in lanes)
			{
				lane.CoreManager.SystemManager.SystemStarted += OnSystemStarted;
			}
			NetworkLanes.Register(lanes[0].CoreManager.NetworkLoopManager, beforeWriting);
		}

		private static void OnSystemStarted(NetworkSystem networkSystem)
		{
			if (networkSystem != null && networkSystem.IsServerStarted)
			{
				started.Add(networkSystem);
			}
		}

		private static void ReplaceStarted()
		{
			if (started.Count == 0)
			{
				return;
			}
			foreach (NetworkSystem networkSystem in started)
			{
				// Nucleus's own, or one of these from an earlier life of the object. Anything else was chosen by the object itself.
				if (networkSystem.IsServerStarted &&
					(networkSystem.SpawnPayload is LanePoseSpawnPayload || networkSystem.SpawnPayload?.GetType() == typeof(UnityTransformSpawnPayload)) &&
					NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject))
				{
					networkSystem.SetSpawnPayload(For(networkObject));
				}
			}
			started.Clear();
		}

		/// <summary>A payload for an object, holding where it stands now. Main thread only.</summary>
		internal static LanePoseSpawnPayload For(NetworkSystemObject networkObject)
		{
			Transform transform = networkObject.transform;
			return new LanePoseSpawnPayload
			{
				networkObject = networkObject,
				startPosition = transform.position,
				startRotation = transform.rotation,
				startScale = transform.localScale,
			};
		}

		#endregion
	}
}
