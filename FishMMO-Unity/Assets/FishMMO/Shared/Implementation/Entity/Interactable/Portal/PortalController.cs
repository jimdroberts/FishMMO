using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using FishMMO.Shared.Core;

[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.PortalController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The portals open for one character alone (<see cref="PortalActivationScope.PerCharacter"/>) in the scene it stands in,
	/// carried from the server to its owner.
	/// </summary>
	public interface IPortalController : ICharacterBehaviour
	{
		/// <summary>
		/// Server: writes the per-character portals open for the character in <paramref name="sceneName"/>, replacing the ones
		/// written before.
		/// </summary>
		/// <param name="sceneName">The scene the character stands in.</param>
		/// <param name="openIndices">The open portals' indices.</param>
		void Write(string sceneName, IReadOnlyList<ushort> openIndices);
	}

	/// <summary>
	/// Carries the portals open for this character alone in the scene it stands in (<see cref="PortalControllerComponent"/>,
	/// owner only), for <see cref="PortalClientStates"/> and so for how each portal looks.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The server's interactable system writes it when the character spawns in a scene, when its activation record finishes
	/// loading, and when it opens a portal for itself. It replaces the per-character half of the two portal messages: the full
	/// set sent to the owner entering a scene, and the change sent to the owner when it opened a portal. The portals open for
	/// the world travel with the scene (<see cref="PortalSceneState"/>).
	/// </para>
	/// <para>
	/// Nothing here is trusted: every use of a portal is decided on the server (<see cref="PortalGate"/>). Owner only, since
	/// which portals a stranger has opened is nobody's business.
	/// </para>
	/// </remarks>
	public class PortalController : CharacterPart<PortalControllerComponent>, IPortalController
	{
		/// <summary>The indices the member holds that the new set drops, or the indices read; main thread only.</summary>
		private static readonly List<ushort> indexScratch = new List<ushort>();

		/// <inheritdoc />
		public void Write(string sceneName, IReadOnlyList<ushort> openIndices)
		{
			PortalControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.SceneName.Value = sceneName ?? string.Empty;
			indexScratch.Clear();
			foreach (ushort index in component.Indices)
			{
				if (!Contains(openIndices, index))
				{
					indexScratch.Add(index);
				}
			}
			for (int i = 0; i < indexScratch.Count; ++i)
			{
				component.Indices.Remove(indexScratch[i]);
			}
			indexScratch.Clear();
			if (openIndices != null)
			{
				for (int i = 0; i < openIndices.Count; ++i)
				{
					component.Indices.Add(openIndices[i]);
				}
			}
		}

		/// <summary>Whether <paramref name="indices"/> holds <paramref name="index"/>.</summary>
		private static bool Contains(IReadOnlyList<ushort> indices, ushort index)
		{
			if (indices == null)
			{
				return false;
			}
			for (int i = 0; i < indices.Count; ++i)
			{
				if (indices[i] == index)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Subscribes to the component's changes. The owner's client also reads the set the spawn carried at once: it arrives
		/// before the link.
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
		/// The owner's client reads what arrived from the wire (<see cref="MemberChangeDirection.Read"/>): the spawn's set or a
		/// change the server made. A host's server store is the record.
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
		/// Replaces the character's portals in <see cref="PortalClientStates"/> with the set the component carries. Nothing
		/// until the server has named a scene: an observer never receives this character's members, and must not clear the
		/// owner's portals with its empty copy.
		/// </summary>
		private void Read()
		{
			PortalControllerComponent component = base.Component;
			if (component == null || string.IsNullOrEmpty(component.SceneName.Value))
			{
				return;
			}
			indexScratch.Clear();
			foreach (ushort index in component.Indices)
			{
				indexScratch.Add(index);
			}
			PortalClientStates.ApplyCharacter(component.SceneName.Value, indexScratch);
			indexScratch.Clear();
		}
	}

	/// <summary>
	/// The portals open for one character in the scene it stands in (<see cref="PortalController"/>): owner only, and only the
	/// server writes them.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class PortalControllerComponent : NetworkComponent,
		IMemberWriteValidator<string>,
		ICollectionWriteValidator<NetworkHashSetMember<ushort>, HashSet<ushort>>
	{
		/// <summary>The scene the character stands in, which <see cref="Indices"/> are of.</summary>
		public readonly NetworkMember<string> SceneName = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The indices of the per-character portals open for the character there.</summary>
		public readonly NetworkHashSetMember<ushort> Indices = new();

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<string> networkMember, string proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkHashSetMember<ushort> networkMember, HashSet<ushort> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
