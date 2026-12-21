using System;
using FishMMO.Logging;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

namespace FishMMO.Shared.Celestial
{
	/// <summary>
	/// Carries the world clock's anchor (<see cref="WorldClock"/>) from a scene server to every client connected to it
	/// (<see cref="WorldClockComponent"/>): the anchor, the one it is easing away from, and how long the easing takes.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One per scene server, spawned by its <c>WorldClockHost</c>. The prefab is Global with Exclude World Conditions on: the
	/// object belongs to no scene, every client receives it as it connects, whatever scene it is in and wherever it stands,
	/// and the next scene server of a hop spawns its own (the anchor names a tick of the server it came from).
	/// </para>
	/// <para>
	/// Written only when the anchor changes (<see cref="WorldClock.OnAnchorChanged"/>), never per tick: a client carries the
	/// time forward from the anchor with the server tick. It replaces <c>WorldClockBroadcast</c>, which was sent to each
	/// arriving character and to everyone on a change; a client now reads the anchor its spawn carried, and each change as
	/// the server writes it.
	/// </para>
	/// </remarks>
	public class WorldClockState : NucleusBehaviour<WorldClockComponent>
	{
		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// rents the prefab, so the anchor written before <see cref="PersistentPool.Spawn"/> rides the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>Links this behaviour's own system, before its base <c>Awake</c>, so every peer chooses alike.</summary>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
		}

		/// <summary>
		/// Server: writes the clock's anchor. Called on the rent, for the opening values, and whenever the anchor changes.
		/// </summary>
		/// <param name="clock">The server's clock.</param>
		public void Write(WorldClock clock)
		{
			WorldClockComponent component = base.Component;
			if (component == null || clock == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Anchor.Value = clock.Current;
			component.Previous.Value = clock.Previous;
			component.HasPrevious.Value = clock.HasPrevious;
			component.SlewTicks.Value = clock.SlewTicks;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also adopts the anchor the spawn carried at once: it
		/// arrives before the link.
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
		/// A client adopts the anchor as it arrives: the spawn's (<see cref="ulong.MaxValue"/>) or a change the server made.
		/// Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the server's clock is the clock.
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
		/// Adopts the anchor the component carries (<see cref="WorldClock.Adopt"/>). The four members are written together, so
		/// every change is read whole. Once per connection the clock it runs on is reported.
		/// </summary>
		private void Read()
		{
			WorldClockComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			WorldClock clock = WorldClock.Shared;
			if (base.CoreManager != null)
			{
				clock.TickDelta = base.CoreManager.NetworkLoopManager.TickDelta();
			}
			bool first = !clock.HasAnchor;
			WorldClockAnchor anchor = component.Anchor.Value;
			clock.Adopt(anchor, component.Previous.Value, component.HasPrevious.Value, component.SlewTicks.Value);
			if (first)
			{
				// Once per connection: what every viewer's sky and weather now run on, and at what pace.
				Log.Info("WorldClockState", $"World clock from the server: {WorldTimeText.Write(anchor.WorldSeconds, WorldEpoch.UnixSeconds)}, {WorldTimeText.Pace(anchor.Rate)}{(anchor.Verified ? string.Empty : " (unverified)")}.");
			}
		}
	}

	/// <summary>
	/// The world clock's replicated anchor (<see cref="WorldClockState"/>): every client receives it, and only the server
	/// writes it.
	/// </summary>
	public partial class WorldClockComponent : NetworkComponent, IMemberWriteValidator<WorldClockAnchor>, IMemberWriteValidator<bool>, IMemberWriteValidator<uint>
	{
		/// <summary>The anchor in force (<see cref="WorldClock.Current"/>).</summary>
		public readonly NetworkMember<WorldClockAnchor> Anchor = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The anchor the clock is easing away from (<see cref="WorldClock.Previous"/>).</summary>
		public readonly NetworkMember<WorldClockAnchor> Previous = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Whether <see cref="Previous"/> is eased from (<see cref="WorldClock.HasPrevious"/>).</summary>
		public readonly NetworkMember<bool> HasPrevious = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>How many ticks the easing takes (<see cref="WorldClock.SlewTicks"/>).</summary>
		public readonly NetworkMember<uint> SlewTicks = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<WorldClockAnchor> networkMember, WorldClockAnchor proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
