#if UNITY_EDITOR
using System.Collections.Generic;
using FishMMO.Shared.NameGeneration;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// The outlaw faction a hostile camp's people fight for, by the site's kind: bandits are Brigands, pirates Corsairs and so
	/// on. The camp's race stays the site's (the model and the name); the allegiance only decides whose side they are on, so a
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
		};

		/// <summary>Factions already reported missing, so a cut of many camps warns once per faction.</summary>
		private static readonly HashSet<string> reported = new HashSet<string>();

		/// <summary>The faction name a kind's camp fights for, or null for none.</summary>
		public static string FactionNameFor(POIType kind)
		{
			return factionOfKind.TryGetValue(kind, out string name) ? name : null;
		}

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
			string name = FactionNameFor(context.Record.Kind);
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
