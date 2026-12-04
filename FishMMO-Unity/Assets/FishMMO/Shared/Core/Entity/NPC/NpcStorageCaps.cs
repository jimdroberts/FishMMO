namespace FishMMO.Shared.Core
{
	/// <summary>
	/// The hard per-NPC caps on gameplay state: buffs, debuffs, threat entries and abilities.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>These are storage limits, not tuning.</b> An NPC's state is to be held in fixed-size slices, so every
	/// collection an NPC carries needs a bound known ahead of time. Raising one of these grows every NPC's slice;
	/// lowering one below what content uses truncates that content. The rules for what happens at the cap live with
	/// each collection: <c>BuffController</c> (pools, first-applied or least-time-left replacement),
	/// <c>AggressionController</c> (lowest threat replaced, the current target never) and the ability kit
	/// (<c>AbilityGrantsInstaller</c>, the NPC editor's validation).
	/// </para>
	/// <para>
	/// <b>Who is capped.</b> Every character that is not a player (<see cref="AppliesTo"/>): NPCs, pets, mercenaries,
	/// wildlife. Players are predicted, persisted per character and keep their uncapped collections.
	/// </para>
	/// </remarks>
	public static class NpcStorageCaps
	{
		/// <summary>
		/// Hard cap on beneficial buffs one NPC holds at once, for fixed-size storage. Its own pool: debuffs never
		/// take one of these slots.
		/// </summary>
		public const int MaxBuffs = 16;

		/// <summary>
		/// Hard cap on harmful debuffs one NPC holds at once, for fixed-size storage. Its own pool: buffs never take
		/// one of these slots, so a crowd of attackers cannot strip an NPC's own buffs by debuffing it.
		/// </summary>
		public const int MaxDebuffs = 16;

		/// <summary>
		/// Default hard cap on threat-table entries per NPC, for fixed-size storage. An AI archetype may raise it for
		/// its own NPCs (a boss fought by a raid), through its MaxThreatEntries field.
		/// </summary>
		public const int DefaultMaxThreatEntries = 16;

		/// <summary>
		/// Hard cap on usable abilities one NPC knows (and so on its cooldowns), for fixed-size storage. Enforced when
		/// a kit is authored (the NPC editor's validation) and again when it is granted (only the first this many are
		/// kept).
		/// </summary>
		public const int MaxAbilities = 16;

		/// <summary>The pool cap for a buff of the given kind: <see cref="MaxDebuffs"/> or <see cref="MaxBuffs"/>.</summary>
		/// <param name="isDebuff">True for a harmful debuff.</param>
		public static int MaxInPool(bool isDebuff) => isDebuff ? MaxDebuffs : MaxBuffs;

		/// <summary>
		/// True when <paramref name="character"/> is held to these caps: any character that is not a player.
		/// </summary>
		/// <param name="character">The character, or null (not capped).</param>
		public static bool AppliesTo(ICharacter character) => character != null && !(character is IPlayerCharacter);
	}
}
