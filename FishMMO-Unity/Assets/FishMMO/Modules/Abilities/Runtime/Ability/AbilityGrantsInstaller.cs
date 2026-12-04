using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishNet.Connection;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Installs the core's <see cref="AbilityGrants"/>: content that names abilities without referencing this
	/// module (a lore object's reward) teaches them here. Skips what the character already knows, learns the rest through
	/// its <see cref="IAbilityKnowledgeController"/>, and tells its client (<see cref="KnownAbilityAddBroadcast"/>,
	/// <see cref="KnownAbilityEventAddBroadcast"/>), as the lore action did itself.
	/// </summary>
	public static class AbilityGrantsInstaller
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		private static void Install()
		{
			AbilityGrants.Granter = Grant;
			AbilityGrants.Equipper = Equip;
		}

		/// <summary>Teaches the character what it does not know yet of <paramref name="abilities"/> and <paramref name="abilityEvents"/>.</summary>
		public static void Grant(ICharacter character, IReadOnlyList<CachedScriptableObject> abilities, IReadOnlyList<Trigger> abilityEvents)
		{
			if (character == null || !character.TryGet(out IAbilityKnowledgeController knowledge))
			{
				return;
			}
			NetworkConnection owner = character.Owner;
			bool tell = owner != null && owner.IsActive;

			if (abilities != null && abilities.Count > 0)
			{
				var toLearn = new List<BaseAbilityTemplate>();
				for (int i = 0; i < abilities.Count; i++)
				{
					if (abilities[i] is BaseAbilityTemplate ability && !knowledge.KnowsAbility(ability.ID))
					{
						toLearn.Add(ability);
					}
				}
				if (toLearn.Count > 0)
				{
					knowledge.LearnBaseAbilities(toLearn);
					for (int i = 0; tell && i < toLearn.Count; i++)
					{
						owner.Broadcast(new KnownAbilityAddBroadcast() { TemplateID = toLearn[i].ID });
					}
				}
			}

			if (abilityEvents != null && abilityEvents.Count > 0)
			{
				var toLearn = new List<AbilityEvent>();
				for (int i = 0; i < abilityEvents.Count; i++)
				{
					if (abilityEvents[i] is AbilityEvent abilityEvent && !knowledge.KnowsAbilityEvent(abilityEvent.ID))
					{
						toLearn.Add(abilityEvent);
					}
				}
				if (toLearn.Count > 0)
				{
					knowledge.LearnAbilityEvents(toLearn);
					for (int i = 0; tell && i < toLearn.Count; i++)
					{
						owner.Broadcast(new KnownAbilityEventAddBroadcast() { TemplateID = toLearn[i].ID });
					}
				}
			}
		}

		/// <summary>Kits already warned about for holding more than <see cref="NpcStorageCaps.MaxAbilities"/>, by name.</summary>
		private static readonly HashSet<string> overCapKitsWarned = new HashSet<string>();

		/// <summary>Reusable list for <see cref="Equip"/>'s kept kit (main thread; nothing it calls equips again).</summary>
		private static readonly List<AbilityTemplate> kitBuffer = new List<AbilityTemplate>(NpcStorageCaps.MaxAbilities);

		/// <summary>
		/// How many usable abilities a kit holds: its distinct <see cref="AbilityTemplate"/> entries, which is what
		/// <see cref="Equip"/> teaches. Nulls and anything that is not an ability template do not count. Pure.
		/// </summary>
		/// <param name="abilityTemplates">An NPC's authored kit.</param>
		public static int CountUsableAbilities(IReadOnlyList<CachedScriptableObject> abilityTemplates)
		{
			if (abilityTemplates == null)
			{
				return 0;
			}
			int count = 0;
			for (int i = 0; i < abilityTemplates.Count; i++)
			{
				if (abilityTemplates[i] is AbilityTemplate template && IndexOfTemplate(abilityTemplates, template) == i)
				{
					++count;
				}
			}
			return count;
		}

		/// <summary>
		/// The abilities of a kit an NPC is given: its usable templates in authored order, the first
		/// <paramref name="cap"/> of them. Pure.
		/// </summary>
		/// <param name="abilityTemplates">An NPC's authored kit.</param>
		/// <param name="cap">The most to keep (<see cref="NpcStorageCaps.MaxAbilities"/> for an NPC).</param>
		/// <param name="into">Receives the kept templates; cleared first.</param>
		/// <returns>True when the kit held more than <paramref name="cap"/> and the rest were left out.</returns>
		public static bool TakeKit(IReadOnlyList<CachedScriptableObject> abilityTemplates, int cap, List<AbilityTemplate> into)
		{
			into.Clear();
			if (abilityTemplates == null)
			{
				return false;
			}
			bool truncated = false;
			for (int i = 0; i < abilityTemplates.Count; i++)
			{
				if (!(abilityTemplates[i] is AbilityTemplate template) || into.Contains(template))
				{
					continue;
				}
				if (into.Count >= cap)
				{
					truncated = true;
					break;
				}
				into.Add(template);
			}
			return truncated;
		}

		private static int IndexOfTemplate(IReadOnlyList<CachedScriptableObject> list, AbilityTemplate template)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (ReferenceEquals(list[i], template))
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>
		/// Logs, once per kit name, that a kit exceeded <see cref="NpcStorageCaps.MaxAbilities"/>. Returns true the
		/// first time for <paramref name="kitName"/>.
		/// </summary>
		internal static bool WarnOverCapOnce(string kitName, int authored, int kept)
		{
			if (!overCapKitsWarned.Add(kitName ?? string.Empty))
			{
				return false;
			}
			FishMMO.Logging.Log.Warning("NPC", $"'{kitName}' is authored with {authored} abilities; an NPC keeps at most {kept} (NpcStorageCaps.MaxAbilities). Only the first {kept} are learned.");
			return true;
		}

		/// <summary>
		/// Gives the character a usable ability per template (an NPC's authored kit), keyed by the template's ID: NPCs do
		/// not craft, so there is no database ID. What the AI's ability picker chooses from.
		/// </summary>
		/// <remarks>
		/// At most <see cref="NpcStorageCaps.MaxAbilities"/> for a character that is not a player (the hard cap for
		/// fixed-size storage): the first ones in authored order are kept and a warning is logged once per kit. The NPC
		/// editor refuses such a kit when it is authored; this is the guard for one that got through.
		/// </remarks>
		public static void Equip(ICharacter character, IReadOnlyList<CachedScriptableObject> abilityTemplates)
		{
			if (character == null || abilityTemplates == null || !character.TryGet(out IAbilityKnowledgeController abilityController))
			{
				return;
			}
			int cap = NpcStorageCaps.AppliesTo(character) ? NpcStorageCaps.MaxAbilities : int.MaxValue;
			List<AbilityTemplate> kit = kitBuffer;
			if (TakeKit(abilityTemplates, cap, kit))
			{
				string kitName = character.GameObject != null ? character.GameObject.name : character.Name;
				WarnOverCapOnce(kitName, CountUsableAbilities(abilityTemplates), cap);
			}
			for (int i = 0; i < kit.Count; i++)
			{
				AbilityTemplate template = kit[i];
				abilityController.LearnAbility(new Ability((long)template.ID, template));

				/* What an NPC actually walks away knowing. An NPC that learns nothing here cannot attack whatever its
				 * archetype or rotation says, and that failure is otherwise invisible: the mob still aggroes, chases and
				 * repositions, it simply never swings. */
				FishMMO.Logging.Log.Debug("NPC", $"'{character.Name}' learned ability '{template.name}' (ID {template.ID}).");
			}
			kit.Clear();
		}
	}
}
