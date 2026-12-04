using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A townsperson's "attacking" state: it never fights, it runs for the watch. Slotted as the townsfolk archetype's
	/// AttackingState, so being hit (<see cref="AIController.OnThreatReceived"/>) sends a merchant or a villager running to
	/// the nearest guard of its ward — or, with no guard about, toward the middle of town or simply away — and when the
	/// trouble has passed it calms down and walks home.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The same trick prey uses (<c>WildlifeFleeState</c>): everything that would start a fight starts a flight instead,
	/// for free. Unlike prey it never goes looking for trouble — its sweep finds nothing — so a townsperson only runs when
	/// somebody actually hurts it, never from a passing player of the wrong faction.
	/// </para>
	/// <para>
	/// The hit has already raised its ward's alarm (<see cref="AIController.NoteWardHarm"/>); reaching the guard sounds it
	/// again, which sends more guards if the attacker is still under-answered. Once beside a guard it stays there
	/// (<see cref="AIController.FleeSheltered"/>) rather than following the guard into the fight.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="TownsfolkFleeLogic"/>, run by <see cref="AttackingStateLogic"/> for this asset's
	/// <see cref="BaseAIState.StateVariant"/> (states as data, see the AI README). Nothing per NPC is kept on this asset.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New Townsfolk Flee State", menuName = "FishMMO/Character/NPC/AI/Townsfolk Flee State", order = 0)]
	public class TownsfolkFleeState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.TownsfolkFlee;

		/// <summary>Metres from its attacker at which a townsperson feels safe.</summary>
		[Header("Flight")]
		[Tooltip("Metres from the attacker at which the townsperson feels safe and calms down.")]
		public float SafeMetres = 35f;

		/// <summary>Seconds it runs at least, so an archer's first arrow from range does not calm it on the spot.</summary>
		[Tooltip("Seconds it runs at least before it may calm down.")]
		public float MinFleeSeconds = 4f;

		/// <summary>Seconds after which it calms down whatever is going on.</summary>
		[Tooltip("Seconds after which it calms down and goes home regardless.")]
		public float MaxFleeSeconds = 30f;

		/// <summary>How close to a guard counts as reaching it.</summary>
		[Tooltip("Metres from a guard that count as reaching it.")]
		public float ShelterMetres = 4f;

		/// <summary>How far one leg away from the attacker goes, with no guard to run to.</summary>
		[Tooltip("Metres per leg when running straight away from the attacker.")]
		public float LegMetres = 14f;
	}
}
