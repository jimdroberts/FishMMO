using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	public partial class TutorialSystem
	{
		/// <summary>One look at a player: back on the way if they fell, enemies back where they are due, and on if the step is done.</summary>
		private void Check(Run run, double now)
		{
			IPlayerCharacter character = run.Character;
			if (character == null || character.GameObject == null || character.Motor == null)
			{
				EndRun(run);
				return;
			}
			if (run.Leaving)
			{
				SendOff(run, now);
				return;
			}
			if (character.TryGet(out ICharacterDamageController damage) && !damage.IsAlive)
			{
				return;
			}

			TutorialStep step = run.Tutorial.StepAt(run.Step);
			if (step == null)
			{
				Finish(run);
				return;
			}

			Vector3 position = character.Motor.TransientPosition;
			if (step.Phase == 1)
			{
				run.Ledge = run.Stage.LedgeReached(run.Ledge, position);
				if (run.Stage.HasFallen(run.Ledge, position))
				{
					SetDown(run, run.Stage.Ledges[run.Ledge].Place);
					return;
				}
			}

			BackOff(run);
			StandAgain(run, now);

			if (IsDone(run, step, position, now))
			{
				Enter(run, run.Step + 1);
			}
		}

		/// <summary>Whether the player has done the step, by what they are and have now.</summary>
		private bool IsDone(Run run, TutorialStep step, Vector3 position, double now)
		{
			IPlayerCharacter character = run.Character;
			switch (step.Goal)
			{
				case TutorialGoal.WatchFilm:
				case TutorialGoal.OpenWindows:
				case TutorialGoal.ReadCards:
					return run.Reported;
				case TutorialGoal.Leave:
					return run.Reported || now - run.StepSince >= leaveAfterSeconds;
				case TutorialGoal.Reach:
					return TutorialStage.IsAt(run.Stage.Find(step.Marker), position) && character.Motor.GroundingStatus.IsStableOnGround;
				case TutorialGoal.HaveItem:
					return Holds(character, step.Subject as BaseItemTemplate);
				case TutorialGoal.WearItem:
					return Wears(character, step.Subject as BaseItemTemplate);
				case TutorialGoal.SellItem:
					return !Holds(character, step.Subject as BaseItemTemplate);
				case TutorialGoal.ItemOnBar:
					return HasItemOnBar(character, step.Subject as BaseItemTemplate);
				case TutorialGoal.ChooseAbility:
					return KnowsStartingAbility(run, out _);
				case TutorialGoal.AbilityOnBar:
					return KnowsStartingAbility(run, out long abilityID) && IsOnBar(character, HotkeyAbility, abilityID);
				case TutorialGoal.Hit:
					return run.Progress >= step.Count;
				case TutorialGoal.Defeat:
					return run.Beaten.Contains(step.Encounter);
				case TutorialGoal.KnowTemplate:
					return step.Subject is BaseAbilityTemplate template &&
						character.TryGet(out IAbilityKnowledgeController knowledge) && knowledge.KnowsAbility(template.ID);
				case TutorialGoal.KnowEffect:
					return step.Subject is AbilityEvent effect &&
						character.TryGet(out IAbilityKnowledgeController effects) && effects.KnowsAbilityEvent(effect.ID);
				case TutorialGoal.CraftAbility:
					return step.Subject is BaseAbilityTemplate crafted &&
						character.TryGet(out IAbilityKnowledgeController learned) && learned.KnowsLearnedAbility(crafted.ID);
				default:
					return false;
			}
		}

		/// <summary>Puts the player at a step: what it brings is there, what it needs is lent, and the client is told.</summary>
		private void Enter(Run run, int index)
		{
			TutorialStep left = run.Tutorial.StepAt(run.Step);
			ref TutorialProgress progress = ref run.Character.Component<TutorialProgress>();
			if (index > run.Step && left != null)
			{
				NoteDone(run, left, ref progress);
			}

			run.Step = index;
			run.Progress = 0;
			run.Reported = false;
			run.StepSince = Now;
			progress.Step = (short)Mathf.Min(index, run.Tutorial.Steps.Count - 1);
			progress.Dirty = true;

			TutorialStep step = run.Tutorial.StepAt(index);
			if (step == null)
			{
				Finish(run);
				return;
			}

			TutorialRules.EnemiesAt(run.Tutorial, index, wanted);
			foreach (string id in wanted)
			{
				if (!run.Enemies.ContainsKey(id) && !run.Beaten.Contains(id) && !run.StandAgainAt.ContainsKey(id))
				{
					Bring(run, id);
				}
			}

			switch (step.Goal)
			{
				// With a marker and nobody who carries it, the item lies on the ground there.
				case TutorialGoal.HaveItem when string.IsNullOrEmpty(step.Encounter) && run.Stage.Find(step.Marker) != null && step.Subject is BaseItemTemplate lying:
					if (!Holds(run.Character, lying))
					{
						LayDown(run, lying, run.Stage.Find(step.Marker));
					}
					break;
				case TutorialGoal.ItemOnBar when step.Subject is BaseItemTemplate bought && !Holds(run.Character, bought):
					Lend(run, bought.Price, TutorialGrants.PotionMoney);
					break;
				case TutorialGoal.KnowEffect when step.Subject is AbilityEvent effect:
					Lend(run, effect.Price, TutorialGrants.EffectMoney);
					break;
				case TutorialGoal.CraftAbility when step.Subject is AbilityTemplate crafted:
					Lend(run, crafted.Price + EffectPrices(run.Tutorial), TutorialGrants.CraftMoney);
					break;
			}
			SendState(run.Connection, run.Character);
		}

		/// <summary>What a finished step leaves behind in the record.</summary>
		private void NoteDone(Run run, TutorialStep step, ref TutorialProgress progress)
		{
			if ((step.Goal == TutorialGoal.HaveItem || step.Goal == TutorialGoal.WearItem) && step.Subject == run.Tutorial.Weapon)
			{
				progress.Granted |= TutorialGrants.Weapon;
				ClearGroundItem(run);
			}
			else if (step.Goal == TutorialGoal.HaveItem && !string.IsNullOrEmpty(step.Encounter))
			{
				progress.Granted |= TutorialGrants.Loot;
			}
		}

		/// <summary>The crafting price of the effects this tutorial teaches: crafting charges for each effect used.</summary>
		private static long EffectPrices(TutorialTemplate tutorial)
		{
			long sum = 0;
			foreach (TutorialStep step in tutorial.Steps)
			{
				if (step != null && step.Goal == TutorialGoal.KnowEffect && step.Subject is AbilityEvent effect)
				{
					sum += effect.Price;
				}
			}
			return sum;
		}

		private void Lend(Run run, long price, TutorialGrants loan)
		{
			if (currencyTemplate == null || !CharacterCurrency.TryGetBalance(run.Character, currencyTemplate, out long balance))
			{
				return;
			}
			ref TutorialProgress progress = ref run.Character.Component<TutorialProgress>();
			long lent = TutorialRules.Loan(balance, price, progress.Granted, loan);
			if (lent > 0 && CharacterCurrency.TryAdd(run.Character, currencyTemplate, lent))
			{
				progress.Granted |= loan;
				progress.Dirty = true;
			}
		}

		// ── The way out ───────────────────────────────────────────────────────────────────

		/// <summary>The tutorial is over, finished or left: on to the starting location picked at creation.</summary>
		private void Finish(Run run)
		{
			if (run.Leaving)
			{
				return;
			}
			ref TutorialProgress progress = ref run.Character.Component<TutorialProgress>();
			progress.State = TutorialRules.StateOnLeaving(progress.Granted);
			progress.Dirty = true;
			run.Leaving = true;
			run.LeaveRetryAt = 0d;
			Log.Debug(LOG, $"{run.Character.CharacterName} leaves '{run.Tutorial.Title}' at step {run.Step}; state {progress.State}.");
		}

		private void SendOff(Run run, double now)
		{
			if (now < run.LeaveRetryAt)
			{
				return;
			}
			run.LeaveRetryAt = now + 1d;
			if (CharacterTransfer.TransferToBindPoint(run.Character, out TransferRefusal refusal) == TransferOutcome.Refused &&
				refusal != TransferRefusal.NotReady)
			{
				Log.Warning(LOG, $"Sending {run.Character.CharacterName} on to {run.Character.BindScene} was refused: {refusal}. Trying again.");
				run.LeaveRetryAt = now + 5d;
			}
		}

		// ── Places ────────────────────────────────────────────────────────────────────────

		private static Transform CheckpointPlace(Run run, int step)
		{
			TutorialMarker marker = run.Stage.Find(run.Tutorial.StepAt(step)?.ReturnTo) ?? run.Stage.Find(TutorialStage.StartMarker);
			return marker?.Place;
		}

		private static void SetDown(Run run, Transform place)
		{
			if (place != null)
			{
				run.Character.Motor.SetPositionAndRotationAndVelocity(place.position, Quaternion.Euler(0f, place.eulerAngles.y, 0f), Vector3.zero);
			}
		}

		/// <summary>A player who died in a tutorial gets up at its last checkpoint, not at the bind point.</summary>
		private bool RespawnAtCheckpoint(IPlayerCharacter player, WorldSceneDetailsCache scenes, out RespawnRedirect redirect)
		{
			redirect = default;
			if (player == null || !runs.TryGetValue(player.ID, out Run run) || run.Leaving || run.Stage == null)
			{
				return false;
			}
			Transform place = CheckpointPlace(run, run.Tutorial.CheckpointFor(run.Step));
			if (place == null)
			{
				return false;
			}
			redirect = new RespawnRedirect
			{
				SceneName = run.Tutorial.SceneName,
				Position = place.position,
				Rotation = Quaternion.Euler(0f, place.eulerAngles.y, 0f),
			};
			return true;
		}

		// ── What a character has ──────────────────────────────────────────────────────────

		/// <summary>The kinds of a hotkey slot, as the hotkey bar stores them.</summary>
		private const byte HotkeyInventory = 1;
		private const byte HotkeyAbility = 4;

		private static bool Holds(IPlayerCharacter character, BaseItemTemplate item)
		{
			return item != null &&
				((character.TryGet(out IInventoryController inventory) && inventory.ContainsItem(item)) || Wears(character, item));
		}

		private static bool Wears(IPlayerCharacter character, BaseItemTemplate item)
		{
			return item != null && character.TryGet(out IEquipmentController equipment) && equipment.ContainsItem(item);
		}

		private static bool KnowsStartingAbility(Run run, out long abilityID)
		{
			abilityID = 0;
			if (!run.Character.TryGet(out IAbilityKnowledgeController knowledge) || knowledge.KnownAbilities == null)
			{
				return false;
			}
			foreach (KeyValuePair<long, Ability> known in knowledge.KnownAbilities)
			{
				if (known.Value?.Template != null && run.Tutorial.IsStartingAbility(known.Value.Template.ID))
				{
					abilityID = known.Key;
					return true;
				}
			}
			return false;
		}

		private static bool IsOnBar(IPlayerCharacter character, byte type, long reference)
		{
			List<HotkeyData> slots = character.Component<HotkeyBar>().Slots;
			return slots != null && slots.Exists(slot => slot.Type == type && slot.ReferenceID == reference);
		}

		private static bool HasItemOnBar(IPlayerCharacter character, BaseItemTemplate item)
		{
			List<HotkeyData> slots = character.Component<HotkeyBar>().Slots;
			return item != null && slots != null && character.TryGet(out IInventoryController inventory) &&
				slots.Exists(slot => slot.Type == HotkeyInventory && slot.ReferenceID >= 0 &&
					inventory.TryGetItem((int)slot.ReferenceID, out Item held) && held?.Template == item);
		}
	}
}
