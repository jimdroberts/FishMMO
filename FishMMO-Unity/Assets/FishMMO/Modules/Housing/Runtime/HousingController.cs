using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// The housing a player's own windows keep showing: the guest list of the plot they last asked about, and their house
	/// vault. The server writes them where it answers <see cref="HousingAccessListRequestBroadcast"/> and
	/// <see cref="HousingVaultRequestBroadcast"/>, and again after the actions that change them; the owner's client reads
	/// them (<see cref="HousingControllerComponent"/>).
	/// </summary>
	public class HousingController : CharacterPart<HousingControllerComponent>
	{
		/// <summary>
		/// Raised on the owner's client when the guest list or the vault arrived or changed: read them again.
		/// </summary>
		public event Action OnHousingChanged;

		/// <summary>The plot <see cref="AccessListEntries"/> is for, or zero before any list was asked for.</summary>
		public long AccessListPlotID
		{
			get
			{
				HousingControllerComponent component = base.Component;
				return component != null ? component.AccessListPlotID.Value : 0;
			}
		}

		/// <summary>Everybody let in on <see cref="AccessListPlotID"/>, as the server last wrote it. Never null.</summary>
		/// <remarks>The component's own list: read it, do not keep it.</remarks>
		public IReadOnlyList<HousingAccessEntry> AccessListEntries
		{
			get
			{
				HousingControllerComponent component = base.Component;
				return component != null ? component.AccessListEntries.Values : Array.Empty<HousingAccessEntry>();
			}
		}

		/// <summary>Everything the character is owed, with the fee against each entry, as the server last wrote it. Never null.</summary>
		/// <remarks>The component's own list: read it, do not keep it.</remarks>
		public IReadOnlyList<HousingVaultEntry> VaultEntries
		{
			get
			{
				HousingControllerComponent component = base.Component;
				return component != null ? component.VaultEntries.Values : Array.Empty<HousingVaultEntry>();
			}
		}

		/// <summary>
		/// Server: writes a plot's guest list.
		/// </summary>
		/// <param name="plotID">The plot the list is for.</param>
		/// <param name="entries">Everybody currently let in.</param>
		public void SetAccessList(long plotID, IReadOnlyList<HousingAccessEntry> entries)
		{
			HousingControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.AccessListPlotID.Value = plotID;
			Write(component.AccessListEntries, entries);
		}

		/// <summary>
		/// Server: writes the character's house vault.
		/// </summary>
		/// <param name="entries">Everything the character is owed, with today's fee against each entry.</param>
		public void SetVault(IReadOnlyList<HousingVaultEntry> entries)
		{
			HousingControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			Write(component.VaultEntries, entries);
		}

		/// <summary>
		/// Makes a list member hold <paramref name="entries"/>, element by element, so an unchanged entry sends nothing.
		/// </summary>
		private static void Write<T>(NetworkListMember<T> member, IReadOnlyList<T> entries)
		{
			int count = entries != null ? entries.Count : 0;
			while (member.Count > count)
			{
				member.RemoveAt(member.Count - 1);
			}
			for (int i = 0; i < count; i++)
			{
				if (i < member.Count)
				{
					member[i] = entries[i];
				}
				else
				{
					member.Add(entries[i]);
				}
			}
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also announces the values the spawn carried at once: they
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				OnHousingChanged?.Invoke();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client reacts to the lists arriving: the whole component on a spawn, or a change the server made. Only
		/// what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the server's own writes are raised as
		/// <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			OnHousingChanged?.Invoke();
		}
	}

	/// <summary>
	/// A player's guest list and house vault (<see cref="HousingController"/>). The owner alone receives it, and only the
	/// server writes it.
	/// </summary>
	/// <remarks>
	/// The owner's alone: a plot's access list is the owner's business, and sending it to observers would tell the street
	/// who has keys to which house.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class HousingControllerComponent : NetworkComponent, IMemberWriteValidator<long>,
		ICollectionWriteValidator<NetworkListMember<HousingAccessEntry>, List<HousingAccessEntry>>,
		ICollectionWriteValidator<NetworkListMember<HousingVaultEntry>, List<HousingVaultEntry>>
	{
		/// <summary>The plot <see cref="AccessListEntries"/> is for (<see cref="HousingController.AccessListPlotID"/>).</summary>
		public readonly NetworkMember<long> AccessListPlotID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Everybody let in on <see cref="AccessListPlotID"/>, names read from the database.</summary>
		public readonly NetworkListMember<HousingAccessEntry> AccessListEntries = new();

		/// <summary>Everything the character is owed, with the fee against each entry when the server read it.</summary>
		public readonly NetworkListMember<HousingVaultEntry> VaultEntries = new();

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<HousingAccessEntry> networkMember, List<HousingAccessEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<HousingVaultEntry> networkMember, List<HousingVaultEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
