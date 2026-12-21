using System.Collections.Generic;
using UnityEngine;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;

namespace FishMMO.Shared.Core
{
	/// <summary>
	/// Interface for a character entity in the game world.
	/// Defines core properties, state management, and behaviour registration for all character types.
	/// </summary>
	public interface ICharacter
	{
		/// <summary>
		/// Unique identifier for the character.
		/// </summary>
		long ID { get; set; }
		/// <summary>
		/// The character's display name.
		/// </summary>
		string Name { get; }
		/// <summary>
		/// The transform of the character.
		/// </summary>
		Transform Transform { get; }
		/// <summary>
		/// The GameObject associated with the character.
		/// </summary>
		GameObject GameObject { get; }
		/// <summary>
		/// The collider for the character.
		/// </summary>
		Collider Collider { get; set; }
		/// <summary>
		/// The connection that controls this character: its main system's <see cref="NetworkSystem.ControllerConnection"/>.
		/// Null when the server controls it (every NPC), and on a client for a character it does not control.
		/// </summary>
		Connection Owner { get; }
		/// <summary>
		/// The marker of the networked object this character is.
		/// </summary>
		NetworkSystemObject NetworkObject { get; }
		/// <summary>
		/// The character's main system, the one carrying its own component; null while none is linked.
		/// </summary>
		NetworkSystem NetworkSystem { get; }
		/// <summary>
		/// The connections this character is streamed to. Kept on the server only; empty elsewhere.
		/// </summary>
		HashSet<Connection> Observers { get; }
		/// <summary>
		/// Whether the character is currently teleporting.
		/// </summary>
		bool IsTeleporting { get; }
		/// <summary>
		/// Whether the character is currently spawned in the world.
		/// </summary>
		bool IsSpawned { get; }
		/// <summary>
		/// Bitwise flags representing the character's state.
		/// </summary>
		int Flags { get; set; }
		/// <summary>
		/// Enables the specified flags for the character using bitwise operations.
		/// </summary>
		/// <param name="flags">Flags to enable.</param>
		void EnableFlags(CharacterFlags flags);
		/// <summary>
		/// Disables the specified flags for the character using bitwise operations.
		/// </summary>
		/// <param name="flags">Flags to disable.</param>
		void DisableFlags(CharacterFlags flags);
		/// <summary>
		/// Checks if the specified flags are enabled for the character.
		/// </summary>
		/// <param name="flags">Flags to check.</param>
		/// <returns>True if the flags are enabled; otherwise, false.</returns>
		bool IsFlagged(CharacterFlags flags);

		/// <summary>
		/// The overhead nameplate: name, guild, and whatever else the client stacks on it.
		/// </summary>
		/// <remarks>
		/// One plate per character rather than a label per row. See <see cref="Nameplate"/> for why
		/// the rows cannot be separate world labels: independently projected rows come apart as the
		/// camera rotates. Null on a character authored without a plate, which every caller must
		/// tolerate — the server never has one, and neither does a prefab that has no business
		/// showing a name.
		/// </remarks>
		Nameplate CharacterNameplate { get; set; }

		/// <summary>
		/// The root transform for the character's mesh/model hierarchy.
		/// </summary>
		Transform MeshRoot { get; }

#if !UNITY_SERVER
		/// <summary>
		/// Instantiates the character's race model prefab at the specified index and attaches it to the mesh root.
		/// </summary>
		/// <param name="raceTemplate">The race template containing model references.</param>
		/// <param name="modelIndex">The index of the model to instantiate.</param>
		void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex);
		/// <summary>
		/// Instantiates the character's race model prefab at the specified gender and index and attaches it to the mesh root.
		/// </summary>
		/// <param name="raceTemplate">The race template containing model references.</param>
		/// <param name="modelIndex">The index of the model to instantiate.</param>
		/// <param name="gender">The model gender to request.</param>
		void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender);
#endif

		/// <summary>
		/// Registers a character behaviour component for this character.
		/// Enables behaviour-based extension and modular logic.
		/// </summary>
		/// <param name="characterBehaviour">The behaviour to register.</param>
		void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour);
		/// <summary>
		/// Unregisters a character behaviour component from this character.
		/// </summary>
		/// <param name="characterBehaviour">The behaviour to unregister.</param>
		void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour);
		/// <summary>
		/// Attempts to get a registered character behaviour of type T.
		/// Returns true if found, with the behaviour in the out parameter.
		/// </summary>
		/// <typeparam name="T">The interface type to retrieve.</typeparam>
		/// <param name="control">The behaviour instance if found, otherwise null.</param>
		/// <returns>True if the behaviour is found; otherwise, false.</returns>
		bool TryGet<T>(out T control) where T : class, ICharacterBehaviour;
	}
}