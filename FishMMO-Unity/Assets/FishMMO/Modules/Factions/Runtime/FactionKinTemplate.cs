using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A kin group: the family a faction belongs to (the realms of men, the goblin warrens, the undead, the lawless...). It
	/// gives its factions a home in affinity space, a colour and heading in the Factions window, and the lore bonds between
	/// whole families, so a relation between two of the hundreds of race factions is never set by hand.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Groups are also what a kill moves (<see cref="FactionGroupStanding"/>): the killer's name with the victim's group and
	/// its allies falls, with its enemies rises, and every faction's standing follows its group's. How two groups stand is
	/// the average relation between their factions; the Dashboard's Faction Groups page shows and edits it.
	/// </para>
	/// <para>
	/// A faction references its kin directly, so a kin asset travels as a dependency of the factions that use it and needs
	/// no Addressables entry of its own.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New Kin Group", menuName = "FishMMO/Character/Faction/Kin Group", order = 2)]
	public class FactionKinTemplate : ScriptableObject
	{
		/// <summary>The display name (the asset's name).</summary>
		public string Name => name;

		[NonSerialized]
		private int id;

		/// <summary>
		/// What a character's number with this group is stored under: a hash of the type and the asset's name, as a cached
		/// template's is. Renaming the asset loses every character's number with it.
		/// </summary>
		public int ID => id != 0 ? id : id = IdOf(name);

		/// <summary>The <see cref="ID"/> of the group named <paramref name="name"/>.</summary>
		public static int IdOf(string name) => (nameof(FactionKinTemplate) + name).GetDeterministicHashCode();

		private void OnValidate() => id = 0;

		/// <summary>What the group is, for the Factions window.</summary>
		[TextArea]
		public string Description;

		/// <summary>The group's colour in the Factions window.</summary>
		public Color Color = new Color(0.66f, 0.69f, 0.73f, 1f);

		/// <summary>Where the group sits in the Factions window's list, lowest first.</summary>
		public int DisplayOrder;

		/// <summary>
		/// The group's centre in affinity space (x Order..Chaos, y Civilised..Wild, z Light..Dark; each -100..100). A new
		/// faction of this kin starts here; the roster builder spreads races a little around it.
		/// </summary>
		public Vector3Int Centre;

		/// <summary>
		/// Added to every relation between a faction of this kin and a faction of ANOTHER kin, in standing units: the lawless
		/// sit at about -4000, so they are hostile to nearly everyone; within one kin it does not apply, so outlaws close in
		/// affinity stand together.
		/// </summary>
		[Range(-10000, 10000)]
		public int Disposition;

		/// <summary>
		/// Keeps every relation with a faction of another kin inside the neutral band, whatever distance and bonds say
		/// (the Sanctuary's constructs keep no quarrels and no friendships).
		/// </summary>
		public bool NeutralToOthers;

		/// <summary>Lore between whole families (Seelie and Unseelie, dwarves and dragons), added to their factions' relations.</summary>
		public List<FactionKinBond> Bonds = new List<FactionKinBond>();
	}

	/// <summary>A lore bond from one kin group to another: added to the relation of every pair of their factions.</summary>
	[Serializable]
	public struct FactionKinBond
	{
		public FactionKinTemplate Kin;

		[Tooltip("Added to the relation, in standing units (-20000..20000).")]
		[Range(-20000, 20000)]
		public int Shift;

		public FactionKinBond(FactionKinTemplate kin, int shift)
		{
			Kin = kin;
			Shift = shift;
		}
	}

	/// <summary>
	/// A lore bond from a faction to another faction, or to every faction of a kin group (the cults and the Infernal Pact),
	/// added to their relation. A bond naming a faction wins over one naming its kin.
	/// </summary>
	[Serializable]
	public struct FactionBond
	{
		[Tooltip("The faction the bond is with (leave empty to bond with a whole kin group).")]
		public FactionTemplate Faction;

		[Tooltip("Every faction of this kin group (used when Faction is empty).")]
		public FactionKinTemplate Kin;

		[Tooltip("Added to the relation, in standing units (-20000..20000).")]
		[Range(-20000, 20000)]
		public int Shift;

		public FactionBond(FactionTemplate faction, int shift)
		{
			Faction = faction;
			Kin = null;
			Shift = shift;
		}

		public FactionBond(FactionKinTemplate kin, int shift)
		{
			Faction = null;
			Kin = kin;
			Shift = shift;
		}
	}

	/// <summary>Whether a faction is a race's own, or a banner members of any race can fight under.</summary>
	public enum FactionKind : byte
	{
		/// <summary>A race's own faction: every member of the race starts with its standings.</summary>
		Race = 0,

		/// <summary>
		/// A faction of no one race (brigands, corsairs, cults...). An NPC sworn to one fights for it instead of its race:
		/// killing it costs standing with this faction and earns standing with its enemies.
		/// </summary>
		NonRace = 1,
	}
}
