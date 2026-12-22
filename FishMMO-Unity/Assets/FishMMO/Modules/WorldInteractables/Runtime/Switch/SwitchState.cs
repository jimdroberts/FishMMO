using System;
using FishMMO.Shared.Core;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Carries a <see cref="Switch"/>'s target state to everyone who can see the switch (<see cref="SwitchComponent"/>): whether
	/// it is activated and, for a target that plays its change out (<see cref="ITimedSwitchTarget"/>), when the change began,
	/// how far it had travelled and when its resting pose turned solid.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A sibling of the switch, because an <see cref="Interactable"/>'s component is fixed
	/// (<see cref="InteractableComponent"/>). The target keeps the state; this writes it on the server and drives the target
	/// with it on a client.
	/// </para>
	/// <para>
	/// It joins its object's first system (<see cref="SystemLink.First"/>, the project default) beside the switch's
	/// component, chosen by the inspector rather than in <c>Awake</c>: the first script on the object to wake builds that system
	/// from every script's choice as it stands then, so a choice made in this script's own <c>Awake</c> came too late on one peer
	/// and not on another. The server then spawned a second system that clients never expected and discarded.
	/// </para>
	/// <para>
	/// It carries both what a client reads on arrival (a client arriving later reads the values the spawn
	/// carried, so a door opened an hour ago is open on its screen too) and every later change (an observer reads
	/// each change as the server writes it, <see cref="Switch.BroadcastState"/>).
	/// </para>
	/// <para>
	/// A door placed in a world scene parks with its switch (<see cref="IParkableSceneBehaviour"/>): its system stays started
	/// while the object is parked, so the component keeps its values, and the switch carries the copy in the parked row.
	/// </para>
	/// </remarks>
	public class SwitchState : NucleusBehaviour<SwitchComponent>, IParkableSceneBehaviour
	{
		/// <summary>The switch whose target state this carries.</summary>
		private Switch switchInteractable;

		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// rents a switch's prefab, so the opening values written before <see cref="PersistentPool.Spawn"/> ride the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Finds the switch.
		/// </summary>
		/// <remarks>
		/// <c>base.Awake</c> runs last, so the start hooks find the switch set.
		/// </remarks>
		protected override void Awake()
		{
			switchInteractable = GetComponent<Switch>();
			base.Awake();
		}

		/// <summary>
		/// Server: the opening values, the target's as the system starts (a parked switch's restored state included).
		/// </summary>
		protected override void OnServerStarted()
		{
			Write();
		}

		/// <summary>
		/// Server: writes the target's state to the component. Called whenever it changes (<see cref="Switch.BroadcastState"/>).
		/// </summary>
		public void Write()
		{
			SwitchComponent component = base.Component;
			if (component == null || switchInteractable == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ISwitchTarget target = switchInteractable.SwitchTarget;
			// And when it changed, for a target that plays a change out: a player arriving mid-swing sees it mid-swing, and
			// one arriving later sees it settled. And whether the server has made its resting pose solid yet (held passable
			// while someone stands in it).
			ITimedSwitchTarget timed = target as ITimedSwitchTarget;
			component.Activated.Value = target != null && target.IsActivated;
			component.ChangeTick.Value = timed != null ? timed.ChangeTick : 0u;
			component.ChangeTravel.Value = timed != null ? timed.ChangeTravel : 0f;
			component.SolidTick.Value = timed != null ? timed.SolidTick : 0u;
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
				Read(true);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <inheritdoc />
		/// <remarks>Always: it holds nothing under way, and its component keeps its values while the object is parked.</remarks>
		bool IParkableSceneBehaviour.CanPark => true;

		/// <inheritdoc />
		/// <remarks>None here: the switch carries its target's state in the parked row (<see cref="SwitchParkedState"/>).</remarks>
		bool IParkableSceneBehaviour.TryCaptureParkedState(out ParkedSceneState state)
		{
			state = default;
			return false;
		}

		/// <inheritdoc />
		/// <remarks>None here: the switch restores its target and writes the result through <see cref="Write"/>.</remarks>
		bool IParkableSceneBehaviour.RestoreParkedState(in ParkedSceneState state) => false;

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
			Read(memberFlags == ulong.MaxValue);
		}

		/// <summary>
		/// Drives the switch's target to the state the component carries.
		/// </summary>
		/// <param name="isOpening">True for the state a spawn carried, false for a change the server made since.</param>
		private void Read(bool isOpening)
		{
			SwitchComponent component = base.Component;
			ISwitchTarget target = switchInteractable != null ? switchInteractable.SwitchTarget : null;
			if (component == null || target == null)
			{
				return;
			}
			bool activated = component.Activated.Value;
			// Played out from the server's tick: settled if the change began long ago, partway if not, so the door stands where
			// it does for everyone else.
			if (target is ITimedSwitchTarget timed)
			{
				timed.SetState(activated, component.ChangeTick.Value, component.ChangeTravel.Value, component.SolidTick.Value);
				return;
			}
			if (isOpening)
			{
				/* Snapped, not activated. This state is history: it describes a switch that was thrown before this client
				 * could see it, so the transition must not be replayed, or walking into a room would set every door in it
				 * swinging as though someone had just pulled the lever. */
				target.SnapTo(activated);
				return;
			}
			// Activate and Deactivate are safe for a state the target is already in: both shipped targets are idempotent.
			if (activated)
			{
				target.Activate(null);
			}
			else
			{
				target.Deactivate(null);
			}
		}
	}

	/// <summary>
	/// A <see cref="Switch"/>'s replicated target state (<see cref="SwitchState"/>): every observer receives it, and only the
	/// server writes it.
	/// </summary>
	public partial class SwitchComponent : NetworkComponent, IMemberWriteValidator<bool>, IMemberWriteValidator<uint>, IMemberWriteValidator<float>
	{
		/// <summary>Whether the target is activated (<see cref="ISwitchTarget.IsActivated"/>).</summary>
		public readonly NetworkMember<bool> Activated = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server tick the target's last change began at (<see cref="ITimedSwitchTarget.ChangeTick"/>); 0 for an untimed target.</summary>
		public readonly NetworkMember<uint> ChangeTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>How far through its travel the target was when that change began (<see cref="ITimedSwitchTarget.ChangeTravel"/>).</summary>
		public readonly NetworkMember<float> ChangeTravel = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server tick the target's resting pose turned solid (<see cref="ITimedSwitchTarget.SolidTick"/>); 0 while not yet.</summary>
		public readonly NetworkMember<uint> SolidTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
