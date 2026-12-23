using Nucleus.Components;
using Nucleus.Connections;
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls the archetype state for a character. Handles archetype assignment, network state
	/// (<see cref="ArchetypeControllerComponent"/>), and event invocation when the archetype changes. The archetype determines
	/// which abilities, items, buffs, titles, and attributes a character has access to.
	/// </summary>
	public class ArchetypeController : CharacterPart<ArchetypeControllerComponent>, IArchetypeController
	{
		/// <summary>
		/// Event triggered when the character's archetype changes. Provides the old and new archetype templates.
		/// The old template may be null if no archetype was previously assigned.
		/// </summary>
		public event Action<ArchetypeTemplate, ArchetypeTemplate> OnArchetypeChanged;

		[Header("ECA - Archetype")]
		[Tooltip("Triggers invoked when the character's archetype changes.")]
		[SerializeField]
		private List<Trigger> onArchetypeChangeTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnArchetypeChangeTriggers => onArchetypeChangeTriggers;

		/// <summary>
		/// The archetype template currently assigned to this character.
		/// </summary>
		public ArchetypeTemplate Template { get; private set; }

		/// <summary>
		/// Persistence version of the character's archetype row. Advanced on every change and by
		/// the save snapshot; compared by <see cref="MarkPersisted"/>. Loaded from the row on login.
		/// </summary>
		public long Version { get; set; }

		/// <summary>Whether the archetype has changed since the database last confirmed it.</summary>
		public bool PersistenceDirty { get; private set; }

		/// <summary>Clears the dirty mark if nothing has changed since the confirmed snapshot was taken.</summary>
		public void MarkPersisted(long persistedVersion)
		{
			if (Version == persistedVersion)
			{
				PersistenceDirty = false;
			}
		}

		/// <summary>
		/// Installs a persisted archetype without events, requirement checks or dirtying — the
		/// load path.
		/// </summary>
		public void Restore(int templateID, long version)
		{
			Template = ArchetypeTemplate.Get<ArchetypeTemplate>(templateID);
			if (Template == null)
			{
				Log.Warning("ArchetypeController", $"Restore: no ArchetypeTemplate is registered for ID {templateID}; the character loads without an archetype.");
			}
			Version = version;
			PersistenceDirty = false;
			WriteTemplate();
		}

		/// <summary>What the server writes to the component for a character that has no archetype.</summary>
		private const int NoArchetypeID = -1;

		/// <summary>What the component holds until the server's first write reaches it: a member's default.</summary>
		private const int UnwrittenID = 0;

		/// <summary>
		/// Server: the opening value of the archetype's state, which the spawn payload carried. The character forwards its
		/// server start, after this part's own system has started.
		/// </summary>
		public override void OnStartServer()
		{
			WriteTemplate();
		}

		/// <summary>
		/// Server: writes the template ID for the currently assigned archetype, or <see cref="NoArchetypeID"/> if no archetype is
		/// assigned, to the component every peer that observes the character receives.
		/// </summary>
		/// <remarks>
		/// Written whole, not packed: template ids are a deterministic 32-bit hash (CachedScriptableObject.AddToCache), so
		/// they span the whole range.
		/// </remarks>
		private void WriteTemplate()
		{
			ArchetypeControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.TemplateID.Value = Template != null ? Template.ID : NoArchetypeID;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also installs the value the spawn carried at once: its
		/// values arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadTemplate(isChange: false);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reacts to the archetype's state arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a
		/// change the server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the
		/// server's own writes are raised as <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadTemplate(isChange: memberFlags != ulong.MaxValue);
		}

		/// <summary>
		/// Installs the template ID the component carries. A change on the owner's client is announced
		/// (<see cref="SetArchetype(int)"/>), as the owner's update message was; everything else — a spawn, and a change on an
		/// observer's client — is restored (<see cref="RestoreArchetype"/>), as the spawn payload and the observer message were.
		/// </summary>
		/// <param name="isChange">True for a change the server made after the spawn.</param>
		private void ReadTemplate(bool isChange)
		{
			ArchetypeControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			int templateID = component.TemplateID.Value;
			// Compared with the two markers exactly, never by sign: template IDs are hashes, and about half of them are
			// negative. An unwritten value is not an archetype that is missing; the server's write is read when it arrives.
			if (templateID == NoArchetypeID || templateID == UnwrittenID)
			{
				return;
			}
			if (isChange && base.IsOwner)
			{
				SetArchetype(templateID);
				return;
			}
			/* The restore path: install the value, raise nothing.
			 *
			 * This runs on every peer for every character that comes into observer range, and
			 * the default non-skipping path ends in Trigger.InvokeAll(onArchetypeChangeTriggers).
			 * Trigger.InvokeAll has no authority gate and only a minority of action types
			 * gate themselves with EcaAuthority, so a stranger walking past used to run that
			 * stranger's archetype-change triggers on the onlooker's machine. This is exactly
			 * the defect FactionController.ReadPayload documents having fixed for factions. */
			RestoreArchetype(templateID);
		}

		/// <summary>
		/// Resets the archetype controller's state, clearing the current archetype template.
		/// </summary>
		/// <param name="asServer">Whether the reset is performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			Template = null;
			Version = 0;
			PersistenceDirty = false;
		}

		/// <summary>
		/// Sets the character's archetype by template ID. Looks up the template from the
		/// <see cref="CachedScriptableObject{T}"/> cache and assigns it.
		/// </summary>
		/// <param name="templateID">The cached ID of the archetype template to assign.</param>
		public void SetArchetype(int templateID)
		{
			ApplyArchetype(templateID, skipEvent: false);
		}

		/// <summary>
		/// Installs an archetype this peer was TOLD about — the spawn state and an observer's
		/// change — raising nothing.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The counterpart of <c>FactionController.ApplyFactionValue</c>, and it exists for the same
		/// reason: both of those paths run on every peer for every character that comes into
		/// observer range, and <see cref="SetArchetype(int)"/> ends in
		/// <c>Trigger.InvokeAll(onArchetypeChangeTriggers)</c>. <c>Trigger.InvokeAll</c> has no
		/// authority gate and only a minority of action types gate themselves with
		/// <c>EcaAuthority</c>, so a stranger walking past would run that stranger's
		/// archetype-change triggers on the onlooker's machine.
		/// </para>
		/// <para>
		/// A separate method rather than a <c>skipEvent</c> parameter on <see cref="SetArchetype(int)"/>
		/// because <see cref="IArchetypeController"/> declares the two-argument-free signatures, and
		/// an implementation with an extra optional parameter does not satisfy an interface member.
		/// Adding the flag to the interface — matching
		/// <c>IFactionController.SetFaction(int, int, bool)</c> — would be the tidier shape.
		/// </para>
		/// </remarks>
		/// <param name="templateID">The cached ID of the archetype template to install.</param>
		public void RestoreArchetype(int templateID)
		{
			ApplyArchetype(templateID, skipEvent: true);
		}

		/// <summary>Resolves <paramref name="templateID"/> and hands it to the single apply core.</summary>
		private void ApplyArchetype(int templateID, bool skipEvent)
		{
			ArchetypeTemplate template = ArchetypeTemplate.Get<ArchetypeTemplate>(templateID);
			if (template == null)
			{
				Log.Warning("ArchetypeController", $"Failed to find ArchetypeTemplate with ID {templateID}.");
				return;
			}
			ApplyArchetype(template, skipEvent);
		}

		/// <summary>
		/// Sets the character's archetype by template reference. Invokes <see cref="OnArchetypeChanged"/>
		/// if the archetype actually changes.
		/// </summary>
		/// <param name="template">The archetype template to assign.</param>
		public void SetArchetype(ArchetypeTemplate template)
		{
			ApplyArchetype(template, skipEvent: false);
		}

		/// <summary>
		/// The single apply core. Validates, assigns, persists and announces — the last of those
		/// only when <paramref name="skipEvent"/> is false. See <see cref="RestoreArchetype"/> for
		/// who passes true and why.
		/// </summary>
		/// <param name="template">The archetype template to assign.</param>
		/// <param name="skipEvent">True to install without raising anything.</param>
		private void ApplyArchetype(ArchetypeTemplate template, bool skipEvent)
		{
			if (template == null)
			{
				Log.Warning("ArchetypeController", "Attempted to set a null ArchetypeTemplate.");
				return;
			}

			// Skip if the archetype is already assigned.
			if (Template != null && Template.ID == template.ID)
			{
				return;
			}

			/* Server-authoritative requirements validation, decided at runtime rather than by a
			 * build define. UNITY_SERVER is a build-target define that is absent in the editor
			 * the scene server is developed in, so a define-gated check (and the write below)
			 * silently did nothing there. Not because a client's state reaches this: the server
			 * never reads the component (it rejects client writes). It is here because every other caller — archetype selection, admin
			 * tooling, content scripts — reaches SetArchetype with an id the server has not
			 * checked, and the rewards (abilities, items, buffs, titles, attributes) are granted
			 * below. */
			bool isServer = base.IsServerStarted;
			if (isServer)
			{
				if (!template.MeetsRequirements(PlayerCharacter))
				{
					Log.Warning("ArchetypeController", $"Character {Character?.ID} does not meet requirements for archetype {template.Name} ({template.ID}).");
					return;
				}
			}

			ArchetypeTemplate oldTemplate = Template;
			Template = template;

			if (isServer)
			{
				PersistenceDirty = true;
				++Version;
				WriteTemplate();
			}

			if (skipEvent)
			{
				return;
			}

			// UI-facing, and stays on every peer that actually changed its own archetype.
			OnArchetypeChanged?.Invoke(oldTemplate, Template);

			/* ECA triggers only on the authoritative peer, the same rule BuffController.ApplyResolved
			 * follows. Actions are free to damage, grant items or move a character and only a
			 * minority of the action types gate themselves with EcaAuthority, so dispatching on a
			 * client ran the rest of them a second time, locally. */
			if (isServer)
			{
				Trigger.InvokeAll(onArchetypeChangeTriggers, new ArchetypeEventData(Character, Template, oldTemplate));
			}
		}
	}

	/// <summary>
	/// A character's archetype state (<see cref="ArchetypeController"/>): what its spawn payload, the owner's update message and
	/// the observers' update message carried, the template ID, or -1 for none. The server writes it; every peer that observes
	/// the character receives it, the owner included.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One layer for the owner and the observers.</b> The owner's and the observers' messages carried the same value, so
	/// the owner layer has nothing of its own: the owner differs only in how it reacts to a change (it announces it, an
	/// observer restores it; see <see cref="ArchetypeController"/>). A part with owner-only state adds an
	/// <c>[Audience(ComponentAudience.ControllerOnly)]</c> base layer, as <see cref="CharacterOwnerComponent"/> does.
	/// </para>
	/// <para>
	/// <b>Why observers get it.</b> No client code reads
	/// <see cref="IArchetypeController"/> today, so the observers' copy looks write-only on the receiving side.
	/// It is not: a shared
	/// ECA condition reads it. <c>IsArchetypeCondition</c> evaluates
	/// <c>eventData.TargetCharacter ?? initiator</c>, so a predicted ability whose condition
	/// names the TARGET's archetype is evaluated on the caster's client against a peer's
	/// controller. Strip the archetype from that peer's copy and the condition answers
	/// differently on the client than on the server — a mispredict, not a blank label. One
	/// id per change is cheap, and the value is not private progression data the way a
	/// reputation integer is (an archetype is legible from a character's gear and abilities).
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	public partial class ArchetypeControllerComponent : NetworkComponent, IMemberWriteValidator<int>
	{
		/// <summary>The archetype's template ID, or -1 for none.</summary>
		public readonly NetworkMember<int> TemplateID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}