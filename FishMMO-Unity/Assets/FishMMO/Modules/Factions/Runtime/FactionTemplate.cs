using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace FishMMO.Shared
{
	/// <summary>
	/// A faction: a race's own (every race has one) or a non-race banner such as the brigands. Its relations with every
	/// other faction are not stored: they follow from where the two sit in affinity space and the lore bonds between them
	/// and their kin (<see cref="FactionRelations"/>), so adding a faction is adding one asset.
	/// </summary>
	[CreateAssetMenu(fileName = "New Faction", menuName = "FishMMO/Character/Faction/Faction", order = 1)]
	public class FactionTemplate : CachedScriptableObject<FactionTemplate>, ICachedObject
	{
		/// <summary>
		/// Addressable reference to the icon sprite for this faction.
		/// </summary>
		public AssetReferenceSprite IconReference;

		/// <summary>
		/// The loaded icon sprite. Only available on the client after OnLoad completes.
		/// </summary>
		[NonSerialized]
		private Sprite loadedIcon;

		/// <summary>
		/// The icon for this faction (loaded at runtime on client).
		/// </summary>
		public Sprite Icon { get { return this.loadedIcon; } }

		/// <summary>
		/// The minimum possible value for faction reputation or standing.
		/// </summary>
		public const int Minimum = -10000;

		/// <summary>
		/// The maximum possible value for faction reputation or standing.
		/// </summary>
		public const int Maximum = FishMMO.Shared.Core.FactionStandingBands.Maximum;

		/// <summary>
		/// How far a standing may sit from zero and still be neutral: from <c>-NeutralBand</c> to <c>+NeutralBand</c>
		/// inclusive. Above it is allied, below it hostile.
		/// </summary>
		/// <remarks>
		/// Neutral used to be exactly zero, so a character could only ever be neutral to a faction by holding a standing of
		/// 0: any kill moved it off, and winning a hostile faction round to neutral meant landing on one exact number.
		/// </remarks>
		public const int NeutralBand = FishMMO.Shared.Core.FactionStandingBands.NeutralBand;

		/// <summary>
		/// Description of the faction, used for tooltips and UI.
		/// </summary>
		[TextArea]
		public string Description;

		/// <summary>A race's own faction, or a banner members of any race can fight under (see <see cref="FactionKind"/>).</summary>
		public FactionKind Kind = FactionKind.Race;

		/// <summary>The family the faction belongs to: its colour and heading in the Factions window, and its lore bonds.</summary>
		public FactionKinTemplate Kin;

		/// <summary>
		/// Where the faction sits in affinity space: x Order (+) .. Chaos (-), y Civilised (+) .. Wild (-), z Light (+) ..
		/// Dark (-), each -100..100. Two factions' relation falls off with the distance between them
		/// (<see cref="FactionRelations"/>).
		/// </summary>
		public Vector3Int Affinity;

		/// <summary>Added to this faction's relation with every faction of another kin (on top of the kin's own), in standing units.</summary>
		[Range(-10000, 10000)]
		public int Disposition;

		/// <summary>Lore bonds with particular factions, added to the relation (either side may declare one).</summary>
		public List<FactionBond> Bonds = new List<FactionBond>();

		/// <summary>
		/// The race whose own faction this is (a <see cref="FactionKind.Race"/> faction lists exactly one): its members start
		/// with this faction's relations as their standings, and its NPCs fight for it. A list so a race (core) names nothing
		/// of the Factions module.
		/// </summary>
		[Tooltip("The race whose own faction this is (one race; empty for a non-race faction).")]
		public List<RaceTemplate> StartingRaces = new List<RaceTemplate>();

		private static Dictionary<int, FactionTemplate> initialByRace;
		private static int initialByRaceSourceCount = -1;
		private static readonly object initialByRaceLock = new object();

		/// <summary>Forgets the race lookup <see cref="InitialFor"/> keeps; it is rebuilt on the next question.</summary>
		public static void InvalidateStartingRaces()
		{
			lock (initialByRaceLock)
			{
				initialByRace = null;
				initialByRaceSourceCount = -1;
			}
		}

		/// <summary>The race's own faction (the first that lists it), or null.</summary>
		public static FactionTemplate InitialFor(RaceTemplate race)
		{
			if (race == null)
			{
				return null;
			}
			Dictionary<int, FactionTemplate> all = GetCache<FactionTemplate>();
			int count = all != null ? all.Count : 0;
			Dictionary<int, FactionTemplate> lookup = initialByRace;
			if (lookup == null || count != initialByRaceSourceCount)
			{
				lock (initialByRaceLock)
				{
					lookup = new Dictionary<int, FactionTemplate>(FishMMO.Core.KeyComparers.Int);
					if (all != null)
					{
						foreach (FactionTemplate faction in all.Values)
						{
							if (faction?.StartingRaces == null)
							{
								continue;
							}
							foreach (RaceTemplate starting in faction.StartingRaces)
							{
								if (starting != null && !lookup.ContainsKey(starting.ID))
								{
									lookup[starting.ID] = faction;
								}
							}
						}
					}
					initialByRace = lookup;
					initialByRaceSourceCount = count;
				}
			}
			return lookup.TryGetValue(race.ID, out FactionTemplate initial) ? initial : null;
		}

		/// <summary>
		/// The display name of the faction (from the ScriptableObject's name).
		/// </summary>
		public string Name { get { return this.name; } }

		/// <summary>
		/// Called when the faction template is loaded into cache. Loads the icon on the client.
		/// </summary>
		public override void OnLoad(string typeName, string resourceName, int resourceID)
		{
			InvalidateStartingRaces();
			FactionRelations.Invalidate();
			base.OnLoad(typeName, resourceName, resourceID);

			if (typeName != nameof(FactionTemplate))
				return;

#if !UNITY_SERVER
			if (IconReference != null && IconReference.RuntimeKeyIsValid())
			{
				TemplateAssets.Load<Sprite>(IconReference, asset => loadedIcon = asset);
			}
#endif
		}

		/// <summary>
		/// Called when the faction template is unloaded from cache. Releases the icon on the client.
		/// </summary>
		public override void OnUnload(string typeName, string resourceName, int resourceID)
		{
			InvalidateStartingRaces();
			FactionRelations.Invalidate();
			if (typeName == nameof(FactionTemplate))
			{
#if !UNITY_SERVER
				if (IconReference != null && IconReference.IsValid())
				{
					IconReference.ReleaseAsset();
				}
				loadedIcon = null;
#endif
			}

			base.OnUnload(typeName, resourceName, resourceID);
		}
	}
}
