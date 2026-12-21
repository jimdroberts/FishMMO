using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// One crafted event of a known ability: an element of <see cref="AbilityControllerComponent.AbilityEvents"/>, what the
	/// event ids of the ability messages and the spawn payload carried.
	/// </summary>
	/// <remarks>
	/// The ability's <c>TypeOverride</c> is one of its events here too, as it was in the payload. An ability's events are
	/// read back into a set, so their order means nothing.
	/// </remarks>
	[NetworkType]
	public struct AbilityEventEntry
	{
		/// <summary>The ability instance the event belongs to.</summary>
		public long AbilityID;
		/// <summary>The event's template ID.</summary>
		public int EventID;
	}

	/// <summary>
	/// Client → server. The player asked to forget one of their crafted abilities.
	/// </summary>
	/// <remarks>
	/// Names the ability's row identity, never its template. The delete matches
	/// <c>WHERE id = ?</c>, and a template id would either match nothing while reporting success or,
	/// on a table holding several rows for one template, remove the wrong one.
	/// </remarks>
	[NetworkType]
	public struct AbilityForgetBroadcast : IMessage
	{
		/// <summary>Unique instance ID of the ability to forget.</summary>
		public long AbilityID;
	}

	/// <summary>
	/// Why a forget request was refused.
	/// </summary>
	public enum AbilityForgetFailure : byte
	{
		/// <summary>The ability was forgotten.</summary>
		None = 0,
		/// <summary>The character does not know an ability with that instance ID.</summary>
		Unknown = 1,
		/// <summary>The database write failed; the ability is still known.</summary>
		PersistFailed = 2,
		/// <summary>A forget for this connection is already in flight.</summary>
		Busy = 3,
	}

	/// <summary>
	/// Server → owner. The answer to <see cref="AbilityForgetBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// The confirmation, not just the refusal. The panel removes the row on this message rather than
	/// on the click, so a forget that was refused leaves the ability where it was and the player is
	/// told why — the same contract the craft panel keeps with
	/// <c>AbilityCraftResultBroadcast</c>.
	/// </remarks>
	[NetworkType]
	public struct AbilityForgetResultBroadcast : IMessage
	{
		/// <summary>Unique instance ID the request named.</summary>
		public long AbilityID;
		/// <summary>True when the ability was forgotten.</summary>
		public bool Success;
		/// <summary>Why it was refused, or <see cref="AbilityForgetFailure.None"/>.</summary>
		public AbilityForgetFailure Failure;
	}

	/// <summary>
	/// One character started or stopped an activation, as an observer sees it: what the cast members of
	/// <see cref="AbilityControllerObserverComponent"/> say, raised by <see cref="AbilityController.OnObservedCast"/> and
	/// <see cref="AbilityController.OnObservedActivationCatchUp"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>State, not a message.</b> It was a server → observers broadcast. The cast running is something an observer keeps
	/// showing (a cast bar, the caster's pose) and a late joiner needs, so the server writes it into the caster's
	/// <see cref="AbilityControllerObserverComponent"/> and Nucleus applies it in step with the caster's observed pose; this
	/// struct is what a change of those members is handed on as.
	/// </para>
	/// <para>
	/// <b>What observers could see before this.</b> Only the ability OBJECT: a projectile appeared
	/// and flew, reproduced from <c>AbilityActivatedBroadcast</c>. An ability that spawns no world
	/// object — a self-buff, a pet summon, anything without an object prefab — told observers
	/// nothing at all, and a consumable told them nothing ever. There was no way to look at another
	/// character and see that it was doing something.
	/// </para>
	/// <para>
	/// This is sent from the activation state machine rather than from the spawn path, which is
	/// what makes it cover every activation there is, object or no object, ability or consumable.
	/// </para>
	/// <para>
	/// <b>Only what the receiver cannot already know.</b> Duration and ability type are NOT sent:
	/// both live on the template, templates are immutable and loaded identically on every peer,
	/// and the receiver resolves the ability from the caster's own <c>KnownAbilities</c>. Sending
	/// them would be paying, per cast per observer, for two numbers already in memory. An
	/// observer-side animation hook reads the type from the same template, so adding one later
	/// still does not change this message.
	/// </para>
	/// </remarks>
	public struct CharacterCastBroadcast
	{
		/// <summary>The casting character's main <c>NetworkSystem.Id</c>.</summary>
		public uint CasterObjectID;

		/// <summary>
		/// The ability INSTANCE id, or the item template id when <see cref="IsConsumable"/>.
		/// </summary>
		/// <remarks>
		/// An instance id rather than a template id, for the same reason
		/// <c>AbilityActivatedBroadcast</c> carries one: an observer holds the caster's
		/// <c>KnownAbilities</c> — kept from <see cref="AbilityControllerComponent.Abilities"/> — so it can resolve the instance and name the
		/// crafted ability the player actually built, rather than the base template it was built
		/// from. <c>TryGetAbilityForVisuals</c> is the same lookup the activation handler uses.
		/// </remarks>
		public long ReferenceID;

		/// <summary>True when this is an item being used rather than an ability.</summary>
		public bool IsConsumable;

		/// <summary>
		/// The server tick the activation started on.
		/// </summary>
		/// <remarks>
		/// The message spends a network delay in flight, during which the cast has been running.
		/// The receiver measures that delay from this and starts the bar partway, rather than
		/// restarting it — which would leave every observed cast finishing late by one trip.
		/// </remarks>
		public uint ServerTick;

		/// <summary>True when the activation began; false when it ended, however it ended.</summary>
		public bool Started;
	}
}
