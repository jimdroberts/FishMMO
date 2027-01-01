using System;
using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Systems;
using UnityEngine.SceneManagement;
using FishMMO.Auth.Core;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/gm invis</c> and <c>/gm fly</c>: how a game master is present in the world. Hidden, the character is withheld from
	/// every client but its own and staff (<see cref="GameMasterInvisibility"/>), who draw it half see-through
	/// (<see cref="MovementModeBits.Hidden"/>). Flying, it moves the way the camera looks
	/// with no gravity, ground or collisions (<see cref="KCCController.SetFlying"/>), predicted by its own client like any
	/// other movement because the flag rides the reconcile. Both last until they are switched off: they are saved with the
	/// character (<see cref="CharacterFlags.IsStaffHidden"/>, <see cref="CharacterFlags.IsStaffFlying"/>) and taken up again in
	/// every scene it comes to.
	/// </summary>
	public partial class StaffSystem
	{
		private ICharacterSystem<Connection, Scene> presenceCharacterSystem;

		/// <summary>The presence rows of the <c>/gm</c> table.</summary>
		private IEnumerable<OperatorCommand> BuildGameMasterPresenceCommands()
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "invis", Aliases = new[] { "invisible", "hide" }, Category = "Presence",
					Summary = "Hides you from players and NPCs (staff still see you), or shows you again. on/off, or toggles.",
					Arguments = "state:Text?",
					Run = ToggleInvisibility,
				},
				new OperatorCommand
				{
					Name = "fly", Aliases = new[] { "noclip" }, Category = "Presence",
					Summary = "Flies through anything: look to steer, jump rises, crouch sinks, sprint for speed. on/off, or toggles.",
					Arguments = "state:Text?",
					Run = ToggleFlight,
				},
			};
		}

		private void InitializeGameMasterPresence(ICharacterSystem<Connection, Scene> characterSystem)
		{
			presenceCharacterSystem = characterSystem;
			if (presenceCharacterSystem != null)
			{
				presenceCharacterSystem.OnAfterLoadCharacter += CharacterSystem_OnPresenceCharacterLoaded;
				presenceCharacterSystem.OnSpawnCharacter += CharacterSystem_OnPresenceCharacterSpawned;
				presenceCharacterSystem.OnDespawnCharacter += CharacterSystem_OnPresenceCharacterDespawned;
			}
		}

		private void DeinitializeGameMasterPresence()
		{
			if (presenceCharacterSystem != null)
			{
				presenceCharacterSystem.OnAfterLoadCharacter -= CharacterSystem_OnPresenceCharacterLoaded;
				presenceCharacterSystem.OnSpawnCharacter -= CharacterSystem_OnPresenceCharacterSpawned;
				presenceCharacterSystem.OnDespawnCharacter -= CharacterSystem_OnPresenceCharacterDespawned;
				presenceCharacterSystem = null;
			}
			GameMasterInvisibility.Clear();
		}

		/// <summary>
		/// What a character brings along from the scene it was in last. Whoever is no game master any more brings nothing, and
		/// forgets it.
		/// </summary>
		internal static void PresenceOf(IPlayerCharacter character, out bool hidden, out bool flying)
		{
			if (character.AccessLevel < AccessLevel.GameMaster)
			{
				character.DisableFlags(CharacterFlags.IsStaffHidden);
				character.DisableFlags(CharacterFlags.IsStaffFlying);
			}
			hidden = character.IsFlagged(CharacterFlags.IsStaffHidden);
			flying = character.IsFlagged(CharacterFlags.IsStaffFlying);
		}

		/// <summary>
		/// Hidden before it is spawned, so that nobody in the new scene sees it for a moment. Said of everyone who loads: a
		/// pooled character whose last player never got as far as being spawned may still be known as hidden.
		/// </summary>
		private void CharacterSystem_OnPresenceCharacterLoaded(Connection connection, IPlayerCharacter character)
		{
			if (character?.NetworkObject != null)
			{
				PresenceOf(character, out bool hidden, out _);
				GameMasterInvisibility.SetHidden(InvisibilityKey(character), hidden);
			}
		}

		/// <summary>In the air again, and told what is still switched on.</summary>
		private void CharacterSystem_OnPresenceCharacterSpawned(Connection connection, IPlayerCharacter character, Scene scene)
		{
			if (character?.NetworkObject == null)
			{
				return;
			}
			PresenceOf(character, out bool hidden, out bool flying);
			if (character.NetworkObject.TryGetComponent(out KCCController controller))
			{
				controller.SetFlying(flying);
			}
			if (hidden || flying)
			{
				Reply(character, hidden && flying ? "You are still hidden and flying: /gm invis and /gm fly switch it off."
					: hidden ? "You are still hidden from players: /gm invis shows you again." : "You are still flying: /gm fly lands you.");
			}
		}

		/// <summary>A leaving character takes its hidden state and flight with it: pooled characters are reused by other players.</summary>
		private void CharacterSystem_OnPresenceCharacterDespawned(Connection connection, IPlayerCharacter character)
		{
			if (character?.NetworkObject != null)
			{
				GameMasterInvisibility.SetHidden(InvisibilityKey(character), false);
				if (character.NetworkObject.TryGetComponent(out KCCController controller))
				{
					controller.SetFlying(false);
				}
			}
		}

		/// <summary>
		/// What <see cref="GameMasterInvisibility"/> knows a character by: its <see cref="NetworkSystemObject"/>. Null when the
		/// character has none.
		/// </summary>
		private static NetworkSystemObject InvisibilityKey(IPlayerCharacter character)
		{
			return character?.NetworkObject;
		}

		/// <summary>Has the character keep a state for the next scene, or let go of it.</summary>
		private static void Remember(IPlayerCharacter character, CharacterFlags state, bool on)
		{
			if (on)
			{
				character.EnableFlags(state);
			}
			else
			{
				character.DisableFlags(state);
			}
		}

		/// <summary>Parses "on", "off" or nothing (toggle) against the current value. False when the word is neither.</summary>
		private static bool TryParseToggle(string arguments, bool current, out bool value)
		{
			string state = OperatorCommandParsing.SplitFirstWord(arguments, out _);
			if (string.IsNullOrEmpty(state))
			{
				value = !current;
				return true;
			}
			if (state.Equals("on", StringComparison.OrdinalIgnoreCase))
			{
				value = true;
				return true;
			}
			if (state.Equals("off", StringComparison.OrdinalIgnoreCase))
			{
				value = false;
				return true;
			}
			value = current;
			return false;
		}

		/// <summary>Starts or stops the caller's flight: "on", "off", or nothing to toggle.</summary>
		private void ToggleFlight(IPlayerCharacter character, string arguments)
		{
			NetworkSystemObject nob = character?.NetworkObject;
			if (nob == null || !character.IsSpawned || !nob.TryGetComponent(out KCCController controller))
			{
				Reply(character, "Your character cannot fly: it has no movement controller.");
				return;
			}
			if (!TryParseToggle(arguments, controller.IsFlying, out bool fly))
			{
				ReplyUsage(character, gameMasterCommands, "fly");
				return;
			}
			if (fly == controller.IsFlying)
			{
				Reply(character, fly ? "You are already flying." : "You are not flying.");
				return;
			}
			controller.SetFlying(fly);
			Remember(character, CharacterFlags.IsStaffFlying, fly);
			Reply(character, fly
				? "Flying: look to steer, jump rises, crouch sinks, sprint for speed; you pass through everything. /gm fly again to land."
				: $"Flight off: you fall from where you are. Inside terrain? /gm unstuck {character.CharacterName}");
			_ = Log.Info("SceneServerSystem", $"{character.CharacterName} {(fly ? "started" : "stopped")} flying.");
		}

		/// <summary>Hides or shows the caller: "on", "off", or nothing to toggle.</summary>
		private void ToggleInvisibility(IPlayerCharacter character, string arguments)
		{
			if (character?.NetworkObject == null || !character.IsSpawned)
			{
				return;
			}
			NetworkSystemObject hiddenKey = InvisibilityKey(character);
			if (hiddenKey == null)
			{
				Reply(character, "Your character cannot be hidden: it has nothing the observer rules know it by.");
				return;
			}
			if (!TryParseToggle(arguments, GameMasterInvisibility.IsHidden(hiddenKey), out bool hide))
			{
				ReplyUsage(character, gameMasterCommands, "invis");
				return;
			}

			if (!GameMasterInvisibility.SetHidden(hiddenKey, hide))
			{
				Reply(character, hide ? "You are already hidden from players." : "You are already visible.");
				return;
			}
			Remember(character, CharacterFlags.IsStaffHidden, hide);
			// Now rather than on the next timed sweep, so nobody sees the character for a moment longer than asked.
			CoreManager coreManager = Server?.NetworkWrapper?.NetworkManager;
			NetworkSystem networkSystem = character.NetworkSystem;
			if (coreManager != null && networkSystem != null)
			{
				coreManager.InterestManager.RefreshInterest(networkSystem);
			}
			Reply(character, hide
				? "You are hidden: players and NPCs no longer see you; staff still do, faded as you see yourself. /gm invis again to show yourself."
				: "You are visible to everyone again.");
			_ = Log.Info("SceneServerSystem", $"{character.CharacterName} is now {(hide ? "hidden from" : "visible to")} players.");
		}
	}
}
