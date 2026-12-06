using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>Why an NPC did not get on its mount (<see cref="NpcRiding.TryMountUp"/>); <see cref="None"/> when it rides.</summary>
	public enum NpcRideRefusal
	{
		/// <summary>It rides (now, or already did).</summary>
		None,
		/// <summary>Its spawn entry names no mount.</summary>
		NoMount,
		/// <summary>It has no buff controller to hold the mount buff.</summary>
		NoBuffs,
		/// <summary>The dead do not ride.</summary>
		Dead,
		/// <summary>It is fighting, or still flagged in combat from a fight that just ended.</summary>
		InCombat,
		/// <summary>It swims or climbs.</summary>
		MovementBlocked,
		/// <summary>Nothing on the character draws or moves a mount (the Mounts module is not installed).</summary>
		NoMountPart,
		/// <summary>A roof, a ceiling or a cave's rock is overhead.</summary>
		Sheltered,
		/// <summary>The buff controller would not take it (an NPC's full buff pool refused it).</summary>
		NotApplied,
	}

	/// <summary>
	/// An NPC getting on and off its mount: the rules the brain's riding members (<c>AIController.Mount</c>) run, apart from
	/// the brain so the tests can drive them on a bare character.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Riding is the mount buff</b>, exactly as for a player: applied by the server through the NPC's buff controller, it
	/// reaches every observer in the buff list they already receive, and every client draws it (the Mounts module's
	/// part, which every NPC carries). The brain never names the Mounts module (that module's editor depends on this one):
	/// it holds the mount as a <see cref="BaseBuffTemplate"/> and asks the core's <see cref="ICharacterMount"/> for the rest
	/// (how fast it goes, whether a roof is overhead).
	/// </para>
	/// <para>
	/// The same refusals as the Mount ability's (dead, in combat, swimming or climbing, indoors), but no saddle: an NPC's
	/// spawn entry names its mount. The roof is asked last, as it is the one that costs a physics query.
	/// </para>
	/// </remarks>
	public static class NpcRiding
	{
		/// <summary>How far from where a roof last refused it an NPC must be before it asks again, metres.</summary>
		public const float ShelterMemoMetres = 3f;

		/// <summary>Whether <paramref name="character"/> holds <paramref name="mount"/>'s buff now. Allocation-free.</summary>
		public static bool Holds(ICharacter character, BaseBuffTemplate mount)
		{
			return mount != null && character != null && character.TryGet(out IBuffController buffs) &&
				BuffController.ReadBuffs(buffs) != null && BuffController.ReadBuffs(buffs).ContainsKey(mount.ID);
		}

		/// <summary>How much faster than on foot <paramref name="character"/> moves: its mount's ground speed factor, or 1.</summary>
		/// <remarks>Whatever mount buff it holds, as for a player's motor (a game master may put it on another). Allocation-free.</remarks>
		public static float SpeedMultiplier(ICharacter character)
		{
			if (character == null || !character.TryGet(out ICharacterMount mount) || !mount.TryGetMotion(out MountMotion motion))
			{
				return 1f;
			}
			return motion.GroundSpeedMultiplier > 0f ? motion.GroundSpeedMultiplier : 1f;
		}

		/// <summary>The cheap refusals, in the order they are asked: everything but the buff set and the roof.</summary>
		public static NpcRideRefusal Refusal(bool hasMount, bool dead, bool inCombat, bool movementBlocked)
		{
			if (!hasMount)
			{
				return NpcRideRefusal.NoMount;
			}
			if (dead)
			{
				return NpcRideRefusal.Dead;
			}
			if (inCombat)
			{
				return NpcRideRefusal.InCombat;
			}
			if (movementBlocked)
			{
				return NpcRideRefusal.MovementBlocked;
			}
			return NpcRideRefusal.None;
		}

		/// <summary>Whether a roof that refused the NPC at <paramref name="refusedAt"/> still stands for it at <paramref name="now"/>.</summary>
		/// <remarks>So a brain that asks again on every patrol step under the same roof asks the physics once.</remarks>
		public static bool ShelterRefusalHolds(bool refused, Vector3 refusedAt, Vector3 now)
		{
			return refused && (now - refusedAt).sqrMagnitude < ShelterMemoMetres * ShelterMemoMetres;
		}

		/// <summary>
		/// Puts <paramref name="character"/> on <paramref name="mount"/> when it may ride: the server applies the mount buff.
		/// Idempotent: already riding it, it does nothing and answers <see cref="NpcRideRefusal.None"/>.
		/// </summary>
		/// <param name="character">The NPC.</param>
		/// <param name="mount">The mount buff its spawn entry names.</param>
		/// <param name="fighting">True while its brain is in a fighting state.</param>
		/// <param name="movementBlocked">True while it swims or climbs.</param>
		/// <param name="knownSheltered">True when a roof refused it here a moment ago (<see cref="ShelterRefusalHolds"/>).</param>
		public static NpcRideRefusal TryMountUp(ICharacter character, BaseBuffTemplate mount, bool fighting, bool movementBlocked, bool knownSheltered = false)
		{
			if (character == null || mount == null)
			{
				return NpcRideRefusal.NoMount;
			}
			if (!character.TryGet(out IBuffController buffs) || BuffController.ReadBuffs(buffs) == null)
			{
				return NpcRideRefusal.NoBuffs;
			}
			if (BuffController.ReadBuffs(buffs).ContainsKey(mount.ID))
			{
				return NpcRideRefusal.None;
			}
			NpcRideRefusal refusal = Refusal(true, character.IsFlagged(CharacterFlags.IsDead),
				fighting || character.IsFlagged(CharacterFlags.IsInCombat), movementBlocked);
			if (refusal != NpcRideRefusal.None)
			{
				return refusal;
			}
			// The part draws the mount and answers its speed and the roof: without the Mounts module there is nothing to ride.
			if (!character.TryGet(out ICharacterMount part))
			{
				return NpcRideRefusal.NoMountPart;
			}
			if (knownSheltered || part.IsSheltered())
			{
				return NpcRideRefusal.Sheltered;
			}
			buffs.ApplyAuthoritative(mount, character.GetLocalTick(), character);
			return BuffController.ReadBuffs(buffs).ContainsKey(mount.ID) ? NpcRideRefusal.None : NpcRideRefusal.NotApplied;
		}

		/// <summary>Takes <paramref name="mount"/>'s buff off <paramref name="character"/>, if it holds it.</summary>
		/// <returns>True when it was riding it.</returns>
		public static bool Dismount(ICharacter character, BaseBuffTemplate mount)
		{
			if (mount == null || character == null || !character.TryGet(out IBuffController buffs) ||
				BuffController.ReadBuffs(buffs) == null || !BuffController.ReadBuffs(buffs).ContainsKey(mount.ID))
			{
				return false;
			}
			buffs.Remove(mount.ID);
			return true;
		}

		/// <summary>
		/// The agent's pace re-set for a mount change: whatever pace a state set it to (a walk, a run, a kite), scaled from the
		/// old ground speed multiplier to the new one, so getting on or off mid-state keeps the state's gait at the new speed.
		/// </summary>
		public static float RescaledSpeed(float speed, float fromSpeedMultiplier, float toSpeedMultiplier)
		{
			if (fromSpeedMultiplier <= 0f || toSpeedMultiplier <= 0f)
			{
				return speed;
			}
			return speed * (toSpeedMultiplier / fromSpeedMultiplier);
		}
	}
}
