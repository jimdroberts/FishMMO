using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a place is shown as now, when that is not what the scene was cut with (<see cref="PlaceNameOverrides"/>).
	/// </summary>
	public struct PlaceNameOverride
	{
		/// <summary>The text with the place's present name in it: for a region toast, a waypoint, a map tooltip.</summary>
		public string Name;

		/// <summary>The world map's label for the place's own entry ("Ashford (ruined)"); <see cref="Name"/> otherwise.</summary>
		public string MapLabel;

		/// <summary>A line to show above the place's own description ("Held by the Orcs"), or null.</summary>
		public string Note;
	}

	/// <summary>
	/// The seam through which a module renames places the scenes were cut with: the map's point-of-interest labels, the
	/// waypoints' names and the region name toast ask it before they show a baked name. The core sets no source and every
	/// name shows as baked; the Settlements module sets one, for towns that changed hands.
	/// </summary>
	/// <remarks>
	/// A place is named by where it is (its scene and a position in it) and the baked text, because the things that show
	/// names carry no shared id: a map entry, a waypoint record and a region know their position and their text, nothing
	/// more. Asked several times a second by the maps; a source must answer "no" cheaply.
	/// </remarks>
	public static class PlaceNameOverrides
	{
		/// <summary>Answers whether the baked <paramref name="text"/> shown at <paramref name="position"/> in a scene reads differently now.</summary>
		public delegate bool Resolver(string sceneName, Vector3 position, string text, out PlaceNameOverride result);

		/// <summary>The module's resolver, or null when no module renames places.</summary>
		public static Resolver Source { get; set; }

		/// <summary>What a baked place name reads as now; false when it reads as baked.</summary>
		public static bool TryResolve(string sceneName, Vector3 position, string text, out PlaceNameOverride result)
		{
			result = default;
			Resolver source = Source;
			return source != null && !string.IsNullOrEmpty(sceneName) && !string.IsNullOrEmpty(text) && source(sceneName, position, text, out result);
		}

		/// <summary>The text with the place's present name in it, or <paramref name="text"/> as baked.</summary>
		public static string NameOr(string sceneName, Vector3 position, string text)
			=> TryResolve(sceneName, position, text, out PlaceNameOverride result) && !string.IsNullOrEmpty(result.Name) ? result.Name : text;
	}
}
