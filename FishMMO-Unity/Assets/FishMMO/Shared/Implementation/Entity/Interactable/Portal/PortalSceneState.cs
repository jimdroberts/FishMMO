using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Carries a scene's world-wide portal openings (<see cref="PortalActivationScope.WorldTimed"/> and
	/// <see cref="PortalActivationScope.WorldPermanent"/>) to every client in it (<see cref="PortalSceneComponent"/>), for
	/// <see cref="PortalClientStates"/> and so for how each portal looks.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One per loaded copy of a scene with a world-scoped portal, spawned by the server's interactable system and gone with
	/// the scene. Every client in the copy receives it wherever it stands (the prefab has no interest object of its own: only
	/// the scene decides), and a client entering later reads every opening its spawn carries. An opening is the server tick
	/// it closes at, so it reads the same to a client whenever it arrives; the client turns it into seconds as it reads it.
	/// </para>
	/// <para>
	/// It replaces the world half of the two portal messages: the full set sent to each player entering the scene, and the
	/// change sent to every player standing in it when a portal opened for the world. The portals that open for one
	/// character alone travel on that character (<see cref="PortalController"/>). Nothing here is trusted: every use of a
	/// portal is decided on the server (<see cref="PortalGate"/>).
	/// </para>
	/// </remarks>
	public class PortalSceneState : NucleusBehaviour<PortalSceneComponent>
	{
		/// <summary>The closing tick of an opening that never closes.</summary>
		public const uint NoExpiryTick = uint.MaxValue;

		/// <summary>The open portals' indices, gathered to read them; main thread only.</summary>
		private static readonly List<ushort> indexScratch = new List<ushort>();

		/// <summary>The seconds each open portal has left, by the same position as <see cref="indexScratch"/>.</summary>
		private static readonly List<int> secondsScratch = new List<int>();

		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// rents the prefab, so the openings written before <see cref="PersistentPool.Spawn"/> ride the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>Links this behaviour's own system, before its base <c>Awake</c>, so every peer chooses alike.</summary>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
		}

		/// <summary>
		/// The server tick a world opening closes at: <see cref="NoExpiryTick"/> when permanent, the tick its remaining time
		/// reaches (rounded up) when timed, 0 when it is closed.
		/// </summary>
		/// <param name="world">The opening.</param>
		/// <param name="nowUnixMs">The time now, as the opening's deadline counts it.</param>
		/// <param name="nowTick">The server's tick now.</param>
		/// <param name="tickDelta">The length of a tick, seconds.</param>
		public static uint ClosesAtTick(in PortalWorldState world, long nowUnixMs, uint nowTick, double tickDelta)
		{
			if (world.Permanent)
			{
				return NoExpiryTick;
			}
			long remainingMs = world.ActiveUntilUnixMs - nowUnixMs;
			if (remainingMs <= 0L || tickDelta <= 0.0)
			{
				return 0u;
			}
			ulong ticks = (ulong)Math.Ceiling(remainingMs / 1000.0 / tickDelta);
			ulong closesAt = nowTick + Math.Max(1UL, ticks);
			return closesAt >= NoExpiryTick ? NoExpiryTick - 1u : (uint)closesAt;
		}

		#region Server

		/// <summary>Server: writes a portal open for the world until <paramref name="closesAtTick"/> (<see cref="ClosesAtTick"/>).</summary>
		/// <param name="portalIndex">The portal's index in its scene.</param>
		/// <param name="closesAtTick">The server tick it closes at; <see cref="NoExpiryTick"/> for never.</param>
		public void WriteOpening(int portalIndex, uint closesAtTick)
		{
			PortalSceneComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Openings[(ushort)portalIndex] = closesAtTick;
		}

		/// <summary>Server: drops a portal that is no longer open for the world.</summary>
		/// <param name="portalIndex">The portal's index in its scene.</param>
		public void RemoveOpening(int portalIndex)
		{
			PortalSceneComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Openings.Remove((ushort)portalIndex);
		}

		#endregion

		#region Client

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the openings the spawn carried at once: they
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				Read();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reads what arrived from the wire (<see cref="MemberChangeDirection.Read"/>): the spawn's openings or a change
		/// the server made. The server's own store is the record.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			Read();
		}

		/// <summary>
		/// Replaces the scene's world openings in <see cref="PortalClientStates"/> with the ones the component carries, each as
		/// the seconds it has left by this client's estimate of the server tick. The set is small, so every change is read whole.
		/// </summary>
		private void Read()
		{
			PortalSceneComponent component = base.Component;
			if (component == null || base.NetworkSystem == null || base.CoreManager == null ||
				!NetworkScenes.TryGetScene(base.CoreManager, base.NetworkSystem.SceneHandle, out Scene scene))
			{
				return;
			}
			uint now = base.CoreManager.TryGetServerTick(out uint serverTick) ? serverTick : base.CoreManager.NetworkLoopManager.Tick;
			double tickDelta = base.CoreManager.NetworkLoopManager.TickDelta();
			indexScratch.Clear();
			secondsScratch.Clear();
			foreach (KeyValuePair<ushort, uint> opening in component.Openings)
			{
				int seconds;
				if (opening.Value == NoExpiryTick)
				{
					seconds = PortalActivationRules.NoExpiry;
				}
				else if (opening.Value > now)
				{
					seconds = (int)Math.Min(int.MaxValue, Math.Ceiling((opening.Value - now) * tickDelta));
				}
				else
				{
					continue;
				}
				indexScratch.Add(opening.Key);
				secondsScratch.Add(seconds);
			}
			PortalClientStates.ApplyScene(scene.name, indexScratch, secondsScratch);
			indexScratch.Clear();
			secondsScratch.Clear();
		}

		#endregion
	}

	/// <summary>
	/// A scene's replicated world portal openings (<see cref="PortalSceneState"/>): every client in the scene receives them,
	/// and only the server writes them.
	/// </summary>
	public partial class PortalSceneComponent : NetworkComponent, ICollectionWriteValidator<NetworkDictionaryMember<ushort, uint>, Dictionary<ushort, uint>>
	{
		/// <summary>
		/// The portals open for the world, by index, each with the server tick it closes at
		/// (<see cref="PortalSceneState.NoExpiryTick"/> for never). A portal not listed is closed to the world.
		/// </summary>
		public readonly NetworkDictionaryMember<ushort, uint> Openings = new();

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<ushort, uint> networkMember, Dictionary<ushort, uint> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
