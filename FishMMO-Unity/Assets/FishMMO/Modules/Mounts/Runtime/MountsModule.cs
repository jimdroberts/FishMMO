using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Shared.Core;
using UnityEngine;

[assembly: GameModule(typeof(FishMMO.Shared.MountsModule))]
// Every player can ride: the mount part is added as the character wakes, no prefab authors it.
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.MountController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]
// And every NPC (a town guard on patrol): the part draws the mount on the clients and looks after a rider on the server. On
// foot it costs nothing per tick (the server hooks it only while it rides) and a buff lookup per frame on a client.
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.MountController), typeof(FishMMO.Shared.NPC))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The Mounts module (issue #109): the Mount Saddle socket's saddles, the Mount ability that puts a player on
	/// the saddle's mount (a buff), how each mount moves (read by the core's motor through <see cref="ICharacterMount"/>), the
	/// drawn mount, the Dismount effect and the Stablemaster who sells them. See the module's README.
	/// </summary>
	public sealed class MountsModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "mounts";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
		}

		private static bool hooked;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetHooks()
		{
			if (hooked)
			{
				ICharacterDamageController.OnDamaged -= OnDamaged;
				IBuffController.OnAddBuff -= OnBuffAdded;
				IBuffController.OnRemoveBuff -= OnBuffRemoved;
				AbilityPressOverrides.Unregister(MountPressOverride.Instance);
			}
			hooked = false;
		}

		/// <summary>
		/// The module's process-wide hooks, once: a damaging hit gets its target off its mount, pressing Mount while
		/// mounted gets off (<see cref="MountPressOverride"/>), and an NPC's mount coming or going is told to its part and its
		/// brain (<see cref="OnBuffAdded"/>). Called by every <see cref="MountController"/> as it starts, and by tests.
		/// </summary>
		public static void EnsureHooks()
		{
			if (hooked)
			{
				return;
			}
			hooked = true;
			ICharacterDamageController.OnDamaged += OnDamaged;
			IBuffController.OnAddBuff += OnBuffAdded;
			IBuffController.OnRemoveBuff += OnBuffRemoved;
			AbilityPressOverrides.Register(MountPressOverride.Instance);
		}

		/// <summary>
		/// A buff came onto a character: a mount on an NPC arms its part's server check and re-paces its brain. Every peer
		/// raises it for every buff it applies, so the first test is the cheap one (is it a mount at all).
		/// </summary>
		/// <remarks>
		/// <para>
		/// Not for players: their motor reads the mount on every step and their part is checked always. An NPC's mount is
		/// applied and removed only where it is simulated (the server), and by every path a buff can take (the brain mounting,
		/// a hit, a cast, a roof, a pool making room, a death, a game master), so this is the one place that hears all of
		/// them; an observer's copy is materialised from the server's message without these events.
		/// </para>
		/// <para>The buff is in the set when this is raised: the set before the change is the set without it.</para>
		/// </remarks>
		internal static void OnBuffAdded(IBuffController owner, Buff buff)
		{
			if (!(buff?.Template is MountBuffTemplate mount) || owner == null || owner.Character == null ||
				owner.Character is IPlayerCharacter)
			{
				return;
			}
			SortedDictionary<int, Buff> buffs = BuffController.ReadBuffs(owner);
			TellRider(owner.Character,
				MountRules.GroundSpeedMultiplier(MountRules.ActiveMount(buffs, true, mount.ID, null)),
				MountRules.GroundSpeedMultiplier(MountRules.ActiveMount(buffs)));
		}

		/// <summary>A buff left a character: see <see cref="OnBuffAdded"/>. The set no longer holds it, so before = with it.</summary>
		internal static void OnBuffRemoved(IBuffController owner, Buff buff)
		{
			if (!(buff?.Template is MountBuffTemplate mount) || owner == null || owner.Character == null ||
				owner.Character is IPlayerCharacter)
			{
				return;
			}
			SortedDictionary<int, Buff> buffs = BuffController.ReadBuffs(owner);
			TellRider(owner.Character,
				MountRules.GroundSpeedMultiplier(MountRules.ActiveMount(buffs, false, 0, mount)),
				MountRules.GroundSpeedMultiplier(MountRules.ActiveMount(buffs)));
		}

		/// <summary>Tells an NPC's mount part (arm or disarm its server check) and its brain (re-pace) that its mount changed.</summary>
		private static void TellRider(ICharacter character, float fromSpeedMultiplier, float toSpeedMultiplier)
		{
			if (character.TryGet(out ICharacterMount part) && part is MountController controller)
			{
				controller.OnRideChanged();
			}
			if (!Mathf.Approximately(fromSpeedMultiplier, toSpeedMultiplier) && character.TryGet(out IMountRider rider))
			{
				rider.OnMountChanged(fromSpeedMultiplier, toSpeedMultiplier);
			}
		}

		/// <summary>A hit that did damage takes its target off its mount (where buffs are simulated; the owner hears by reconcile).</summary>
		internal static void OnDamaged(ICharacter attacker, ICharacter defender, int amount, DamageAttributeTemplate damageType)
		{
			if (amount <= 0 || defender == null || !defender.TryGet(out ICharacterMount mount) || !mount.IsMounted)
			{
				return;
			}
			mount.Dismount();
		}
	}
}
