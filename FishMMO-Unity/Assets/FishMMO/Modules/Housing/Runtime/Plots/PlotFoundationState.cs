using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Carries a <see cref="PlotFoundation"/>'s replicated state to everyone who can see it: where the plot is in its
	/// lifecycle, who is building on it and what stands on it (<see cref="PlotFoundationComponent"/>).
	/// </summary>
	/// <remarks>
	/// A sibling of the foundation, because an <see cref="Interactable"/>'s component is fixed
	/// (<see cref="InteractableComponent"/>). The foundation keeps the values, so the server's access rules read them
	/// whatever this is doing; this writes them on the server and hands them back to the foundation on a client.
	/// It joins its object's first system (<see cref="SystemLink.First"/>, the project default) beside the foundation's
	/// component, chosen by the inspector rather than in <c>Awake</c>: the first script on the object to wake builds that system
	/// from every script's choice as it stands then, so a choice made in this script's own <c>Awake</c> came too late on one peer
	/// and not on another. The server then spawned a second system that clients never expected and discarded.
	/// </remarks>
	public class PlotFoundationState : NucleusBehaviour<PlotFoundationComponent>
	{
		/// <summary>The foundation whose state this carries.</summary>
		private PlotFoundation foundation;

		/// <summary>The structures being read from the component, reused between reads.</summary>
		private readonly List<HousingPlacedStructure> readStructures = new List<HousingPlacedStructure>();

		/// <summary>
		/// Finds the foundation.
		/// </summary>
		/// <remarks>
		/// <c>base.Awake</c> runs last, so the start hooks find the foundation set.
		/// </remarks>
		protected override void Awake()
		{
			foundation = GetComponent<PlotFoundation>();
			base.Awake();
		}

		/// <summary>
		/// Server: the opening values, the foundation's as the system starts.
		/// </summary>
		protected override void OnServerStarted()
		{
			Write();
		}

		/// <summary>
		/// Server: writes the foundation's state, builder, row and structures to the component. Called whenever one changes; an
		/// unchanged value sends nothing.
		/// </summary>
		public void Write()
		{
			PlotFoundationComponent component = base.Component;
			if (component == null || foundation == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.PlotState.Value = (int)foundation.State;
			component.BuilderCharacterID.Value = foundation.BuilderCharacterID;
			component.PlotID.Value = foundation.PlotID;
			WriteStructures(component.Structures, foundation.Structures);
		}

		/// <summary>
		/// Makes the list member hold <paramref name="structures"/>, element by element, so a structure that has not changed
		/// is not sent again when another one is built beside it.
		/// </summary>
		private static void WriteStructures(NetworkListMember<HousingPlacedStructure> member, IReadOnlyList<HousingPlacedStructure> structures)
		{
			while (member.Count > structures.Count)
			{
				member.RemoveAt(member.Count - 1);
			}
			for (int i = 0; i < structures.Count; i++)
			{
				if (i >= member.Count)
				{
					member.Add(structures[i]);
				}
				else if (!PlotStructureStand.IsSame(member[i], structures[i]))
				{
					member[i] = structures[i];
				}
			}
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
				Read();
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
			Read();
		}

		/// <summary>
		/// Hands the state the component carries to the foundation (<see cref="PlotFoundation.ReadState"/>).
		/// </summary>
		private void Read()
		{
			PlotFoundationComponent component = base.Component;
			if (component == null || foundation == null)
			{
				return;
			}
			readStructures.Clear();
			for (int i = 0; i < component.Structures.Count; i++)
			{
				readStructures.Add(component.Structures[i]);
			}
			foundation.ReadState(PlotStateExtensions.FromStored(component.PlotState.Value), component.BuilderCharacterID.Value,
				component.PlotID.Value, readStructures);
		}
	}

	/// <summary>
	/// A <see cref="PlotFoundation"/>'s replicated state (<see cref="PlotFoundationState"/>): every observer receives it, and
	/// only the server writes it.
	/// </summary>
	public partial class PlotFoundationComponent : NetworkComponent, IMemberWriteValidator<int>, IMemberWriteValidator<long>,
		ICollectionWriteValidator<NetworkListMember<HousingPlacedStructure>, List<HousingPlacedStructure>>
	{
		/// <summary>
		/// Where the plot is in its lifecycle (<see cref="PlotFoundation.State"/>), as its number.
		/// </summary>
		/// <remarks>
		/// Replicated because it decides what the foundation looks like. A client has to draw an empty lot, a building site, a
		/// finished house and an abandoned one differently, and it cannot ask the database. Ownership stays server-side:
		/// nothing a client renders depends on <em>who</em> owns a plot, only on whether it is held.
		/// </remarks>
		public readonly NetworkMember<int> PlotState = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>
		/// The character currently editing the plot, or zero (<see cref="PlotFoundation.BuilderCharacterID"/>).
		/// </summary>
		/// <remarks>
		/// Replicated so every client can see that a plot is closed, not just the owner: a plot being edited has to look shut
		/// from the outside.
		/// </remarks>
		public readonly NetworkMember<long> BuilderCharacterID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>
		/// The plot's row (<see cref="PlotFoundation.PlotID"/>), or zero until the server has resolved it.
		/// </summary>
		/// <remarks>
		/// What a client names the plot by in every request, and how the build window finds the ground it is building on. It
		/// says nothing about who owns the plot.
		/// </remarks>
		public readonly NetworkMember<long> PlotID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>
		/// Everything standing on the plot (<see cref="PlotFoundation.Structures"/>).
		/// </summary>
		/// <remarks>
		/// State rather than a message for each building: somebody who walks up later receives the whole list with the plot.
		/// </remarks>
		public readonly NetworkListMember<HousingPlacedStructure> Structures = new();

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<HousingPlacedStructure> networkMember, List<HousingPlacedStructure> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
