using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Settlements module's answer to <see cref="PlaceNameOverrides"/>: a baked name that holds a settlement's original
	/// name, shown inside that settlement's footprint, reads with its present name (<see cref="SettlementStates.NameOf"/>).
	/// The settlement's own entry (the text IS the original name) also takes the map label "(ruined)" when sacked and the
	/// note "Held by the ..." when occupied.
	/// </summary>
	/// <remarks>
	/// Matched by footprint AND name, so a well or a shrine inside a town keeps its own name, and a place named after the
	/// town ("Ashford Graveyard") follows the town's. Nothing is looked up for a scene without overrides, which is nearly
	/// every scene nearly always.
	/// </remarks>
	public static class SettlementPlaceNames
	{
		/// <summary>A <see cref="PlaceNameOverrides.Resolver"/>.</summary>
		public static bool TryResolve(string sceneName, Vector3 position, string text, out PlaceNameOverride result)
		{
			result = default;
			if (string.IsNullOrEmpty(text) || !SettlementStates.HasOverrides(sceneName))
			{
				return false;
			}
			if (!SettlementRegistry.TryFindContaining(sceneName, position, out SettlementSite site) ||
				!SettlementStates.TryGetOverride(sceneName, site.SiteId, out SettlementState state) || state.IsRestore)
			{
				return false;
			}
			string original = site.OriginalName;
			if (string.IsNullOrEmpty(original) || text.IndexOf(original, StringComparison.Ordinal) < 0)
			{
				return false;
			}
			string present = SettlementStates.NameOf(sceneName, site);
			bool itself = string.Equals(text, original, StringComparison.Ordinal);
			string name = itself ? present : text.Replace(original, present);
			string label = itself ? SettlementNaming.MapLabel(name, state.Condition) : name;
			string note = itself && state.Condition == SettlementCondition.Occupied
				? SettlementNaming.HeldByLine(SettlementStates.HolderRace(sceneName, site))
				: null;
			if (name == text && label == text && note == null)
			{
				return false;
			}
			result = new PlaceNameOverride { Name = name, MapLabel = label, Note = note };
			return true;
		}
	}
}
