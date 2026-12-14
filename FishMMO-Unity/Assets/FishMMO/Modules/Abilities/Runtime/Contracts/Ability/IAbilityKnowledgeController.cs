using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Core
{
	/// <summary>
	/// Interface for ability knowledge management — tracking known abilities, base abilities, and ability events.
	/// Separated from IAbilityController to satisfy ISP: consumers that only need to query or modify
	/// known abilities can depend on this smaller contract instead of the full activation interface.
	/// </summary>
	public interface IAbilityKnowledgeController : IAbilityController
	{
		/// <summary>
		/// Event triggered when a new ability is added.
		/// </summary>
		event Action<Ability> OnAddAbility;
		/// <summary>
		/// Event triggered when a new base ability is added.
		/// </summary>
		event Action<BaseAbilityTemplate> OnAddKnownAbility;
		/// <summary>
		/// Event triggered when a new ability event is added.
		/// </summary>
		event Action<AbilityEvent> OnAddKnownAbilityEvent;
		/// <summary>
		/// Event triggered when a crafted ability is removed (forgotten / re-crafted).
		/// Carries the ability's reference ID; the instance is already gone by then.
		/// </summary>
		/// <remarks>
		/// The add half of this pair has always existed. Without the remove half every subscriber
		/// had to poll <see cref="KnownAbilities"/> to notice a forgotten ability — which is
		/// exactly what the hotkey bar was doing, on every frame, for all twelve slots.
		/// </remarks>
		event Action<long> OnRemoveAbility;

		/// <summary>
		/// Dictionary of known abilities by ID.
		/// </summary>
		SortedDictionary<long, Ability> KnownAbilities { get; }

		/// <summary>
		/// Rises with every change the controller makes to <see cref="KnownAbilities"/>: a learn, a removal, an ability put
		/// in place of another under the same id, a clear. A reader that keeps something drawn from the abilities checks it
		/// here; the count alone misses one ability swapped for another.
		/// </summary>
		uint KnownAbilitiesVersion { get; }
		/// <summary>
		/// Set of known base ability IDs.
		/// </summary>
		/// <summary>
		/// True when knowledge has been learned that the database has not been told about.
		/// The character save reads it and clears it once the write lands.
		/// </summary>
		bool KnowledgeDirty { get; set; }

		/// <summary>
		/// Moves each time something new is learned. A save records the value it captured and clears
		/// <see cref="KnowledgeDirty"/> only if it has not moved since, so knowledge learned while
		/// that save was in flight is not marked written by it.
		/// </summary>
		long KnowledgeVersion { get; }

		HashSet<int> KnownBaseAbilities { get; }
		/// <summary>
		/// Set of known ability event IDs.
		/// </summary>
		HashSet<int> KnownAbilityEvents { get; }
		/// <summary>
		/// Set of known OnTick event IDs.
		/// </summary>
		HashSet<int> KnownAbilityOnTickEvents { get; }
		/// <summary>
		/// Set of known OnHit event IDs.
		/// </summary>
		HashSet<int> KnownAbilityOnHitEvents { get; }
		/// <summary>
		/// Set of known OnPreSpawn event IDs.
		/// </summary>
		HashSet<int> KnownAbilityOnPreSpawnEvents { get; }
		/// <summary>
		/// Set of known OnSpawn event IDs.
		/// </summary>
		HashSet<int> KnownAbilityOnSpawnEvents { get; }
		/// <summary>
		/// Set of known OnDestroy event IDs.
		/// </summary>
		HashSet<int> KnownAbilityOnDestroyEvents { get; }

		/// <summary>
		/// Returns true if the controller knows the specified base ability.
		/// </summary>
		/// <param name="abilityID">The ability ID.</param>
		bool KnowsAbility(int abilityID);
		/// <summary>
		/// Learns the specified base abilities.
		/// </summary>
		/// <param name="abilityTemplates">The list of base ability templates.</param>
		bool LearnBaseAbilities(List<BaseAbilityTemplate> abilityTemplates = null);
		/// <summary>
		/// Learns a single base ability template without allocating a list.
		/// </summary>
		/// <param name="template">The base ability template to learn.</param>
		bool LearnBaseAbility(BaseAbilityTemplate template);
		/// <summary>
		/// Returns true if the controller knows the specified ability event.
		/// </summary>
		/// <param name="eventID">The event ID.</param>
		bool KnowsAbilityEvent(int eventID);
		/// <summary>
		/// Learns the specified ability events.
		/// </summary>
		/// <param name="abilityEvents">The list of ability events.</param>
		bool LearnAbilityEvents(List<AbilityEvent> abilityEvents = null);
		/// <summary>
		/// Learns a single ability event without allocating a list.
		/// </summary>
		/// <param name="abilityEvent">The ability event to learn.</param>
		bool LearnAbilityEvent(AbilityEvent abilityEvent);
		/// <summary>
		/// Returns true if the controller knows the specified learned ability.
		/// </summary>
		/// <param name="templateID">The template ID.</param>
		bool KnowsLearnedAbility(int templateID);
		/// <summary>
		/// Learns the specified ability, with optional cooldown.
		/// </summary>
		/// <param name="ability">The ability to learn.</param>
		/// <param name="remainingCooldown">The remaining cooldown time.</param>
		void LearnAbility(Ability ability, float remainingCooldown = 0.0f);
		/// <summary>
		/// Removes an ability by reference ID.
		/// </summary>
		/// <param name="referenceID">The ability reference ID.</param>
		void RemoveAbility(long referenceID);
	}
}