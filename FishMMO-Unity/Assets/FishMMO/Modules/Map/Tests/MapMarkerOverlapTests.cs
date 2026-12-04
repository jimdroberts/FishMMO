using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Client;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A site's marker and the waypoint at its centre (a Gate Stone) stand on the same spot: the waypoint must stay clickable
	/// and its name must be drawn once.
	/// </summary>
	public class MapMarkerOverlapTests
	{
		private static MapMarkerSnapshot Place(string label, Vector3 at) => new MapMarkerSnapshot { Label = label, Position = at };

		private static MapMarkerSnapshot Waypoint(string label, Vector3 at, int index) =>
			new MapMarkerSnapshot { Label = label, Position = at, IsWaypoint = true, WaypointIndex = index };

		[Test]
		public void APlaceOnASameNamedWaypoint_IsDropped_TheWaypointStays()
		{
			var markers = new List<MapMarkerSnapshot>
			{
				Place("Confluence of the Mysterious Bell", new Vector3(1488f, 143f, -1792f)),
				Waypoint("Confluence of the Mysterious Bell", new Vector3(1489f, 144f, -1791f), 22),
			};
			UITKMapView.RemovePlacesUnderWaypoints(markers);
			Assert.AreEqual(1, markers.Count);
			Assert.IsTrue(markers[0].IsWaypoint);
		}

		[Test]
		public void APlaceElsewhere_OrNamedDifferently_IsKept()
		{
			var markers = new List<MapMarkerSnapshot>
			{
				Place("Confluence of the Mysterious Bell", new Vector3(1488f, 0f, -1792f + 40f)),
				Place("Ivy Strike", new Vector3(1488f, 0f, -1792f)),
				Waypoint("Confluence of the Mysterious Bell", new Vector3(1488f, 0f, -1792f), 22),
			};
			UITKMapView.RemovePlacesUnderWaypoints(markers);
			Assert.AreEqual(3, markers.Count);
		}

		[Test]
		public void AWaypointUnderThePointer_WinsOverAPlainMarkerDrawnAboveIt()
		{
			Assert.IsTrue(UITKMapView.PrefersSelectable(0f, 0f), "both under the pointer: the waypoint");
			Assert.IsTrue(UITKMapView.PrefersSelectable(5f, 0f), "a little farther still wins");
			Assert.IsFalse(UITKMapView.PrefersSelectable(20f, 0f), "a waypoint well away does not steal a click on a place");
			Assert.IsTrue(UITKMapView.IsSelectable(Waypoint("w", Vector3.zero, 1)));
			Assert.IsTrue(UITKMapView.IsSelectable(new MapMarkerSnapshot { NoteID = 7 }));
			Assert.IsFalse(UITKMapView.IsSelectable(Place("p", Vector3.zero)));
		}
	}
}
