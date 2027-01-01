namespace FishMMO.Shared
{
	/// <summary>
	/// Flags representing various character states and conditions.
	/// Used for bitwise state management and quick checks of character status.
	/// </summary>
	public enum CharacterFlags : int
	{
		/// <summary>
		/// Character is idle and not performing any actions.
		/// </summary>
		Idle = 0,
		/// <summary>
		/// Character is moving.
		/// </summary>
		IsMoving,
		/// <summary>
		/// Character is running.
		/// </summary>
		IsRunning,
		/// <summary>
		/// Character is crouching.
		/// </summary>
		IsCrouching,
		/// <summary>
		/// Character is swimming.
		/// </summary>
		IsSwimming,
		/// <summary>
		/// Character is teleporting.
		/// </summary>
		IsTeleporting,
		/// <summary>
		/// Character is frozen and cannot move.
		/// </summary>
		IsFrozen,
		/// <summary>
		/// Character is stunned and unable to act.
		/// </summary>
		IsStunned,
		/// <summary>
		/// Character is mesmerized and unable to act.
		/// </summary>
		IsMesmerized,
		/// <summary>
		/// Character is currently inside an instance.
		/// </summary>
		IsInInstance,
		/// <summary>
		/// Character is currently loaded in the scene and active.
		/// </summary>
		IsLoaded,
		/// <summary>
		/// Character is dead. Prevents movement, abilities, and interaction.
		/// Enables death dialog UI on client. Cleared on respawn or resurrect.
		/// </summary>
		IsDead,
		/// <summary>
		/// Character is in combat. Set when dealing damage, taking damage, or healing
		/// an in-combat ally. Managed by a tick-aligned timer that auto-clears after
		/// <see cref="CharacterDamageController.CombatDurationTicks"/> ticks of inactivity.
		/// Prevents teleportation and other combat-escape exploits.
		/// </summary>
		IsInCombat,
		/// <summary>
		/// Character left the world while in combat and its body is still present on a Scene
		/// Server, or was still present when the server last persisted it.
		/// <para>
		/// Unlike <see cref="IsInCombat"/> this flag IS persisted, because it is what lets the
		/// login path tell "this account is genuinely playing elsewhere" apart from "this
		/// account owns a body that is running out its combat-logout timer". The former must
		/// block a second login; the latter must not, or the player could never get back to the
		/// character they are being invited to rejoin.
		/// </para>
		/// Cleared when the body is despawned or the player reconnects to it.
		/// </summary>
		IsCombatLogged,
		/// <summary>
		/// Character is rooted: its feet are held. It cannot walk, run, jump or be carried by its own ability rush, but it
		/// can still turn, aim and cast (unlike <see cref="IsFrozen"/>, which takes everything). Set by a
		/// <see cref="StateBuffTemplate"/>; read through <see cref="CharacterIncapacitation.IsRooted"/>. Appended: the
		/// flags are a bit index, and earlier values are persisted.
		/// </summary>
		IsRooted,
		/// <summary>
		/// Character is invisible (an Invisibility buff, a <see cref="StateBuffTemplate"/>): NPCs do not see it in their enemy
		/// sweeps, though one it strikes still answers. How it looks (the model faded, the nameplate hidden) is the buff's
		/// effect (<see cref="FXConcealment"/>) on every client. Appended: the flags are a bit index.
		/// </summary>
		IsInvisible,
		/// <summary>
		/// Character sees invisible characters (a See Invisible buff, a <see cref="StateBuffTemplate"/>): an NPC with it finds
		/// <see cref="IsInvisible"/> characters in its sweeps; a player's client draws them (<see cref="ConcealmentView"/>).
		/// Never reveals <c>/gm invis</c>, which is observer culling, not this flag. Appended.
		/// </summary>
		SeesInvisible,
		/// <summary>
		/// A game master hid this character with <c>/gm invis</c>. What hides it is <see cref="GameMasterInvisibility"/>; this
		/// is saved with the character, so that it is still hidden in the next scene, on whichever server that runs. Appended.
		/// </summary>
		IsStaffHidden,
		/// <summary>
		/// A game master flies with this character (<c>/gm fly</c>). What flies is <see cref="KCCController.IsFlying"/>; this is
		/// saved with the character, so that it still flies in the next scene. Appended.
		/// </summary>
		IsStaffFlying,
	}
}