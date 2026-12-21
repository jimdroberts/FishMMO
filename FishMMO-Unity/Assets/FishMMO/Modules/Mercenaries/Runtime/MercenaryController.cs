using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>A player's hired mercenary, as this peer knows it: which kit, its name, whether it is resting, its stance.</summary>
	public interface IMercenaryController : ICharacterBehaviour
	{
		/// <summary>True while the player has a mercenary, out or resting.</summary>
		bool HasMercenary { get; }

		/// <summary>The kit hired, or 0.</summary>
		int KitID { get; }

		/// <summary>The kit hired, or null.</summary>
		MercenaryKitTemplate Kit { get; }

		/// <summary>The mercenary's name.</summary>
		string MercenaryName { get; }

		/// <summary>True while it rests: dismissed for now, holding no party seat.</summary>
		bool Resting { get; }

		/// <summary>When it fights.</summary>
		PetStance Stance { get; }

		/// <summary>The live mercenary on this peer, or null (resting, none, or not observed here).</summary>
		Mercenary Live { get; }

		/// <summary>Raised whenever any of the above changes.</summary>
		event Action<IMercenaryController> OnChanged;

		/// <summary>Sets the state (the server's, or what the server sent the owner). Raises <see cref="OnChanged"/>.</summary>
		void SetState(int kitID, string mercenaryName, bool resting, PetStance stance);
	}

	/// <summary>
	/// The player's mercenary controller (a character part every player gets). The server holds the truth and the parts of
	/// it that are saved; the owner holds what <see cref="MercenaryControllerComponent"/> carries.
	/// </summary>
	public class MercenaryController : CharacterPart<MercenaryControllerComponent>, IMercenaryController
	{
		/// <inheritdoc />
		public int KitID { get; private set; }

		/// <inheritdoc />
		public bool HasMercenary => KitID != 0;

		/// <inheritdoc />
		public MercenaryKitTemplate Kit => KitID != 0 ? MercenaryKitTemplate.Get<MercenaryKitTemplate>(KitID) : null;

		/// <inheritdoc />
		public string MercenaryName { get; private set; } = string.Empty;

		/// <inheritdoc />
		public bool Resting { get; private set; }

		/// <inheritdoc />
		public PetStance Stance { get; private set; } = PetStance.Defensive;

		/// <inheritdoc />
		public Mercenary Live => Character != null ? Mercenary.GetByOwner(Character.ID) : null;

		/// <inheritdoc />
		public event Action<IMercenaryController> OnChanged;

		// ── Server-held state that is saved with the mercenary ─────────────────────────────

		/// <summary>Server: the seed its look is drawn from.</summary>
		public int AppearanceSeed { get; set; }

		/// <summary>Server: what its name is drawn from.</summary>
		public SceneObjectNamer.NameState NameState { get; set; }

		/// <summary>Server: the race of the one hired (its models and its name); 0 for the kit's own.</summary>
		public int RaceTemplateID { get; set; }

		/// <summary>Server: resource values to restore when it next comes out (a resting or arriving mercenary's).</summary>
		public List<MercenaryPersistedResource> SavedResources { get; set; }

		/// <summary>Server: buffs to restore when it next comes out.</summary>
		public List<MercenaryPersistedBuff> SavedBuffs { get; set; }

		/// <summary>Server: the party its seat is in while it is out; 0 when it holds none.</summary>
		public long SeatedPartyID { get; set; }

		/// <summary>Server: true while a hire, rest, return or release is being answered (one at a time).</summary>
		public bool RequestInFlight { get; set; }

		/// <summary>Server: the record changed since it was last written.</summary>
		public bool PersistenceDirty { get; set; }

		/// <summary>Server: counts changes, so a save that landed clears <see cref="PersistenceDirty"/> only if none came after it.</summary>
		public int ChangeCount { get; private set; }

		/// <summary>Server: records a change to be saved.</summary>
		public void MarkDirty()
		{
			PersistenceDirty = true;
			unchecked { ++ChangeCount; }
		}

		/// <inheritdoc />
		/// <remarks>The server's is also written to the component, which carries it to the owner.</remarks>
		public void SetState(int kitID, string mercenaryName, bool resting, PetStance stance)
		{
			KitID = kitID;
			MercenaryName = kitID != 0 ? (mercenaryName ?? string.Empty) : string.Empty;
			Resting = kitID != 0 && resting;
			Stance = stance;

			MercenaryControllerComponent component = base.Component;
			if (component != null && base.IsStarted(NetworkRole.Server))
			{
				component.KitID.Value = KitID;
				component.Name.Value = MercenaryName;
				component.Resting.Value = Resting;
				component.Stance.Value = Stance;
			}
			OnChanged?.Invoke(this);
		}

		/// <summary>
		/// Subscribes to the component's changes. The server writes the state it holds (a pooled character's component may
		/// carry a previous owner's); a receiving client reads the state the spawn carried at once: its values arrive before
		/// the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (base.IsStarted(NetworkRole.Server))
			{
				base.Component.KitID.Value = KitID;
				base.Component.Name.Value = MercenaryName;
				base.Component.Resting.Value = Resting;
				base.Component.Stance.Value = Stance;
				return;
			}
			ReadState();
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client takes the state as it arrives or changes (what the state broadcast did); only what was read from the wire is
		/// taken. A host's server already set it and raised <see cref="OnChanged"/> as it wrote it.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ReadState();
		}

		/// <summary>Client: sets the state from the component and raises <see cref="OnChanged"/>.</summary>
		private void ReadState()
		{
			MercenaryControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			KitID = component.KitID.Value;
			MercenaryName = KitID != 0 ? (component.Name.Value ?? string.Empty) : string.Empty;
			Resting = KitID != 0 && component.Resting.Value;
			Stance = component.Stance.Value;
			OnChanged?.Invoke(this);
		}

		/// <summary>Server: forgets the mercenary (released or died). Gear is not touched: it is the player's.</summary>
		public void Clear()
		{
			AppearanceSeed = 0;
			NameState = default;
			RaceTemplateID = 0;
			SavedResources = null;
			SavedBuffs = null;
			SeatedPartyID = 0;
			SetState(0, null, false, PetStance.Defensive);
		}

		/// <inheritdoc />
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			KitID = 0;
			MercenaryName = string.Empty;
			Resting = false;
			Stance = PetStance.Defensive;
			AppearanceSeed = 0;
			NameState = default;
			RaceTemplateID = 0;
			SavedResources = null;
			SavedBuffs = null;
			SeatedPartyID = 0;
			RequestInFlight = false;
			PersistenceDirty = false;
			ChangeCount = 0;
			OnChanged = null;
		}

#if !UNITY_SERVER
		/// <inheritdoc />
		/// <remarks>The state is raised again from the start, because this part's system may have linked, and its state been read, before the UI bound.</remarks>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();
			if (!base.IsOwner)
			{
				enabled = false;
				return;
			}
			Mercenary.OnClientMercenaryChanged += OnClientMercenaryChanged;
			if (base.IsStarted(NetworkRole.Server))
			{
				// A host's state is the server's own, already set.
				OnChanged?.Invoke(this);
				return;
			}
			ReadState();
		}

		/// <inheritdoc />
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();
			if (base.IsOwner)
			{
				Mercenary.OnClientMercenaryChanged -= OnClientMercenaryChanged;
			}
		}

		/// <summary>The owner's own mercenary came into view or left it: the window rebinds.</summary>
		private void OnClientMercenaryChanged(long ownerID, Mercenary mercenary)
		{
			if (Character != null && ownerID == Character.ID)
			{
				OnChanged?.Invoke(this);
			}
		}
#endif
	}

	/// <summary>
	/// A player's mercenary as its owner sees it (<see cref="MercenaryController"/>): what the mercenary state broadcast
	/// carried. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>
	/// On the owner's own character, not on the mercenary: a mercenary is server-controlled, so an owner-only layer on it would
	/// reach nobody. The controlling client could otherwise write a member of a system it controls, so every client write is
	/// rejected.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class MercenaryControllerComponent : NetworkComponent,
		IMemberWriteValidator<int>,
		IMemberWriteValidator<string>,
		IMemberWriteValidator<bool>,
		IMemberWriteValidator<PetStance>
	{
		/// <summary>The kit hired, or 0 for none.</summary>
		public readonly NetworkMember<int> KitID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Its name.</summary>
		public readonly NetworkMember<string> Name = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True while resting (not out, holding no seat).</summary>
		public readonly NetworkMember<bool> Resting = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>When it fights.</summary>
		public readonly NetworkMember<PetStance> Stance = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<string> networkMember, string proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<PetStance> networkMember, PetStance proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
