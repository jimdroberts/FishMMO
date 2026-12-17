#if UNITY_EDITOR
using System.Collections.Generic;
using FishMMO.Shared.NameGeneration;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// The outlaw faction a hostile camp's people fight for, by the site's kind (or, for a keep or tower held by outlaws, its
	/// template): bandits are Brigands, pirates Corsairs and so on. The camp's race stays the site's (the model and the name); the allegiance only decides whose side they are on, so a
	/// human bandit camp is not the Kingdom's and fights the town guard.
	/// </summary>
	/// <remarks>
	/// The faction is loaded by path as the core <see cref="CachedScriptableObject"/>, because World Design does not reference
	/// the Factions module; a missing asset is a warning and the camp keeps its race's side.
	/// </remarks>
	public static class PointOfInterestAllegiances
	{
		/// <summary>Where the non-race faction templates live.</summary>
		public const string Folder = "Assets/FishMMO/Modules/Factions/Templates/NonRace/";

		/// <summary>Each hostile camp kind's outlaw faction, by the faction asset's name. A kind not listed has none.</summary>
		private static readonly Dictionary<POIType, string> factionOfKind = new Dictionary<POIType, string>
		{
			{ POIType.BanditCamp, "Brigands" },
			{ POIType.PirateCove, "Corsairs" },
			{ POIType.SmugglersCove, "Smugglers' Ring" },
			{ POIType.SmugglersTunnel, "Smugglers' Ring" },
			{ POIType.CultistHideout, "Cults" },
			{ POIType.WarbandCamp, "Reavers" },
			{ POIType.Camp, "Brigands" },
			{ POIType.AmbushSite, "Brigands" },
			{ POIType.GreenwoodHideout, "Brigands" },
			{ POIType.RitualSite, "Cults" },
			{ POIType.CovenCircle, "Witch Covens" },
			{ POIType.HagsCauldron, "Witch Covens" },
			{ POIType.SeaWitchGrotto, "Witch Covens" },
			{ POIType.LongshipLanding, "Reavers" },
			{ POIType.WreckersBeacon, "Corsairs" },
		};

		/// <summary>The templates whose band is sworn though their kind is not: a keep is anyone's, an orc hold is the Brigands'.</summary>
		private static readonly Dictionary<(POIType, string), string> factionOfStyle = new Dictionary<(POIType, string), string>
		{
			{ (POIType.Keep, "Orc Hold"), "Brigands" },
			{ (POIType.Keep, "Dark Keep"), "Cults" },
			{ (POIType.Tower, "Dark Tower"), "Cults" },
		};

		/// <summary>
		/// The hostile kinds that are a people's own home, or its army in the field: sworn to nobody, on their race's side, and hostile
		/// only to whom that side is at war with. Every other unsworn hostile kind attacks on sight.
		/// </summary>
		private static readonly HashSet<POIType> homes = new HashSet<POIType>
		{
			POIType.GiantsSteading, POIType.FrostGiantSteading, POIType.FireGiantHall, POIType.GoblinWarren, POIType.KoboldDelving,
			POIType.LizardfolkHatchery, POIType.SiegeCamp,
		};

		/// <summary>Factions already reported missing, so a cut of many camps warns once per faction.</summary>
		private static readonly HashSet<string> reported = new HashSet<string>();

		/// <summary>The faction name a kind's camp fights for, or null for none.</summary>
		public static string FactionNameFor(POIType kind)
		{
			return factionOfKind.TryGetValue(kind, out string name) ? name : null;
		}

		/// <summary>The faction name a site's camp fights for, by its template's style first, then its kind; null for none.</summary>
		/// <param name="kind">The site's kind.</param>
		/// <param name="template">The template it was built from ("Keep - Dark Keep (Large)"); may be null.</param>
		public static string FactionNameFor(POIType kind, string template)
		{
			return factionOfStyle.TryGetValue((kind, PointOfInterestNaming.StyleOf(template)), out string name) ? name : FactionNameFor(kind);
		}

		/// <summary>Whether a hostile kind is a people's own home, whose fighters are hostile by faction alone.</summary>
		public static bool IsHome(POIType kind) => homes.Contains(kind);

		/// <summary>
		/// The faction a site's camp fights for, or null: none for its kind, or the asset is missing (warned, and noted on the
		/// site).
		/// </summary>
		public static CachedScriptableObject For(PointOfInterestSiteContext context)
		{
			if (context?.Record == null)
			{
				return null;
			}
			string name = FactionNameFor(context.Record.Kind, context.Record.Template);
			if (name == null)
			{
				return null;
			}
			string path = Folder + name + ".asset";
			CachedScriptableObject faction = AssetDatabase.LoadAssetAtPath<CachedScriptableObject>(path);
			if (faction == null)
			{
				PointOfInterestFeatureKit.Note(context, $"its camp has no allegiance: the faction '{path}' is missing, so it keeps its race's side.");
				if (reported.Add(name))
				{
					Debug.LogWarning($"[PointOfInterestAllegiances] Faction '{path}' is missing: {context.Record.Kind} camps keep their race's side until it exists.");
				}
			}
			return faction;
		}
	}
}
#endif
