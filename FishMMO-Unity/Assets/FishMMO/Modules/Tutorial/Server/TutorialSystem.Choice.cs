using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Transports;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	public partial class TutorialSystem
	{
		/// <summary>
		/// The starting ability picked: in the tutorial once its step has come, or on arrival by a player who skipped it, who
		/// gets the weapon with it. One is ever given.
		/// </summary>
		private void OnChooseAbility(Connection conn, TutorialChooseAbilityBroadcast msg, Channel channel)
		{
			if (!TryGetCharacter(conn, out IPlayerCharacter character))
			{
				return;
			}
			TutorialTemplate tutorial = TutorialTemplate.ForRace(character.RaceID);
			TutorialProgress progress = character.Component<TutorialProgress>();
			runs.TryGetValue(character.ID, out Run run);
			bool atStep = run != null && !run.Leaving && progress.State == TutorialState.Playing && TutorialRules.MayChooseAt(run.Tutorial, run.Step);
			AbilityTemplate template = tutorial != null && tutorial.IsStartingAbility(msg.AbilityTemplateID)
				? AbilityTemplate.Get<AbilityTemplate>(msg.AbilityTemplateID)
				: null;
			if (template == null || !(atStep || progress.State == TutorialState.ChoiceOwed) || !CharacterStateValidation.CanAct(character) ||
				!Server.BehaviourRegistry.TryGet(out IAbilitySystem abilitySystem))
			{
				SendState(conn, character);
				return;
			}
			if (progress.Has(TutorialGrants.Ability))
			{
				// Has its ability, and only the weapon is still owed.
				SettleOwed(conn, character, tutorial);
				return;
			}
			// One at a time: a second pick while the first is being recorded is dropped.
			long characterID = character.ID;
			if (!choosing.Add(characterID))
			{
				return;
			}
			bool accepted = abilitySystem.TryGrantAbility(character, template, null,
				settle: null,
				releaseGuard: () => choosing.Remove(characterID),
				onGranted: (granted, _) =>
				{
					ref TutorialProgress now = ref granted.Component<TutorialProgress>();
					now.Granted |= TutorialGrants.Ability;
					now.Dirty = true;
					SettleOwed(conn, granted, tutorial);
				},
				onFailed: failed =>
				{
					Log.Warning(LOG, $"The starting ability of {characterID} could not be recorded; it can be picked again.");
					if (failed != null)
					{
						SendState(conn, failed);
					}
				});
			if (!accepted)
			{
				SendState(conn, character);
			}
		}

		/// <summary>Outside a tutorial, hands over the weapon that is still owed with the ability, and closes the account.</summary>
		private void SettleOwed(Connection conn, IPlayerCharacter character, TutorialTemplate tutorial)
		{
			ref TutorialProgress progress = ref character.Component<TutorialProgress>();
			if (progress.State == TutorialState.ChoiceOwed)
			{
				if (!progress.Has(TutorialGrants.Weapon) && tutorial.Weapon != null && !Holds(character, tutorial.Weapon))
				{
					if (!Server.BehaviourRegistry.TryGet(out ICharacterInventorySystem inventorySystem) ||
						!inventorySystem.TryGrantItem(character, new Item(tutorial.Weapon, 1), InventoryType.Inventory))
					{
						// No room: still owed. The window stays and says so.
						SendState(conn, character);
						return;
					}
				}
				progress.Granted |= TutorialGrants.Weapon;
				progress.State = TutorialRules.StateOnLeaving(progress.Granted);
				progress.Dirty = true;
			}
			SendState(conn, character);
		}
	}
}
