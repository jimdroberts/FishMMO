using System;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Carries a <see cref="CapturePoint"/>'s ownership, objective state and capture progress to everyone who can see it
	/// (<see cref="CapturePointComponent"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// A sibling of the capture point, because an <see cref="Interactable"/>'s component is fixed
	/// (<see cref="InteractableComponent"/>). It links a system of its own (<see cref="SystemLink.Self"/>, set before its base
	/// <c>Awake</c>, so every peer chooses alike). The capture point keeps the values, so the server's capture rules read them
	/// whatever this is doing; this writes them on the server and hands them back to the capture point on a client.
	/// </para>
	/// <para>
	/// It replaces both FishNet paths: the point's spawn payload (progress included, so a client that starts observing a
	/// point mid-capture does not draw it at zero while its state says Capturing) and <c>CapturePointUpdateBroadcast</c>.
	/// </para>
	/// </remarks>
	public class CapturePointState : NucleusBehaviour<CapturePointComponent>
	{
		/// <summary>The capture point whose state this carries.</summary>
		private CapturePoint capturePoint;

		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// rents a capture point's prefab, so the opening values written before <see cref="PersistentPool.Spawn"/> ride the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Finds the capture point and links this behaviour's own system.
		/// </summary>
		/// <remarks>
		/// <c>base.Awake</c> runs last, so the start hooks find the capture point set.
		/// </remarks>
		protected override void Awake()
		{
			capturePoint = GetComponent<CapturePoint>();
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
		}

		/// <summary>
		/// Server: the opening values, the capture point's as the system starts.
		/// </summary>
		protected override void OnServerStarted()
		{
			Write();
		}

		/// <summary>
		/// Server: writes the capture point's ownership, state and progress to the component. Called whenever any of them
		/// changes (<c>CapturePoint.BroadcastCaptureState</c>).
		/// </summary>
		public void Write()
		{
			CapturePointComponent component = base.Component;
			if (component == null || capturePoint == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.OwnerCharacterID.Value = capturePoint.OwnerCharacterID;
			component.State.Value = (int)capturePoint.State;
			component.CaptureProgress.Value = capturePoint.CaptureProgress;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the values the spawn carried at once: they
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				Read(false);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reacts to the state arriving: the whole component on a spawn, or a change the server made. Only what
		/// arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the server's own writes are raised as
		/// <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			Read(memberFlags != ulong.MaxValue);
		}

		/// <summary>
		/// Hands the state the component carries to the capture point (<see cref="CapturePoint.ReadState"/>).
		/// </summary>
		/// <param name="isChange">True for a change the server made, false for the state a spawn carried.</param>
		private void Read(bool isChange)
		{
			CapturePointComponent component = base.Component;
			if (component == null || capturePoint == null)
			{
				return;
			}
			capturePoint.ReadState(component.OwnerCharacterID.Value, (ObjectiveState)component.State.Value, component.CaptureProgress.Value, isChange);
		}
	}

	/// <summary>
	/// A <see cref="CapturePoint"/>'s replicated state (<see cref="CapturePointState"/>): every observer receives it, and only
	/// the server writes it. The captor's ID stays on the server.
	/// </summary>
	public partial class CapturePointComponent : NetworkComponent, IMemberWriteValidator<long>, IMemberWriteValidator<int>
	{
		/// <summary>The owner's character ID, 0 for neutral (<see cref="CapturePoint.OwnerCharacterID"/>).</summary>
		public readonly NetworkMember<long> OwnerCharacterID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The objective state (<see cref="CapturePoint.State"/>), as its number.</summary>
		public readonly NetworkMember<int> State = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The capture interactions counted toward the current attempt (<see cref="CapturePoint.CaptureProgress"/>).</summary>
		public readonly NetworkMember<int> CaptureProgress = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
