#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// A Gate Stone at the site (issue #241): a <see cref="Waypoint"/> of kind <see cref="WaypointKind.GateStone"/>, the Gate
	/// spell's destination and its travellers' way home. Indexed by the site's unlock index like a waypoint, so a re-cut keeps
	/// every character's discovery of it.
	/// </summary>
	/// <remarks>
	/// An instance of the shipped <c>Waypoint.prefab</c> set to the Gate Stone kind and named after the site, with a
	/// deterministic SceneObjectId. It takes the site's one unlock index, so a site has a waypoint or a Gate Stone, never both: a
	/// site that already has one skips this. Given by default to the old stone sites (stone circles, henges, ley nexuses,
	/// elf waystones, rune stones).
	/// <para>It stands at <see cref="Offset"/> unless a piece laid at the site is in the way (a ley nexus's obelisk fills the
	/// middle), and then at the nearest clear spot round the site (<see cref="GateStoneSpot"/>), so it is never hidden inside
	/// a piece. The feature runs after the site's props, so every piece is laid by then.</para>
	/// </remarks>
	[Serializable]
	public class GateStoneFeature : PointOfInterestFeature, IPointOfInterestUnlockFeature
	{
		[Tooltip("Where the Gate Stone stands in the site's frame, metres (x right, y ahead), when no piece laid at the site is in the way; else the nearest clear spot round the site.")]
		public Vector2 Offset = new Vector2(0.0f, 0.0f);

		public override void Build(PointOfInterestSiteContext context)
		{
			if (context.Root.GetComponentInChildren<Waypoint>(true) != null)
			{
				PointOfInterestFeatureKit.Note(context, "already has a waypoint or Gate Stone; the Gate Stone feature was skipped.");
				return;
			}
			int index = PointOfInterestFeatureKit.UnlockIndex(context, "Gate Stone");
			if (index < 0)
			{
				return;
			}
			GameObject prefab = PointOfInterestFeatureKit.Load<GameObject>(context, PointOfInterestFeatureKit.WaypointPrefabPath);
			if (prefab == null)
			{
				return;
			}

			var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, context.Scene);
			instance.name = PointOfInterestFeatureKit.UniqueName(context, "Gate Stone");
			instance.transform.SetParent(context.Root, false);
			instance.transform.SetPositionAndRotation(context.OnGround(Spot(context, Offset)), Quaternion.Euler(0.0f, context.Record.Yaw, 0.0f));

			Waypoint waypoint = instance.GetComponent<Waypoint>();
			waypoint.WaypointName = PointOfInterestFeatureKit.SiteName(context);
			var serialized = new SerializedObject(waypoint);
			serialized.FindProperty("waypointIndex").intValue = index;
			serialized.FindProperty("kind").enumValueIndex = (int)WaypointKind.GateStone;
			serialized.ApplyModifiedPropertiesWithoutUndo();

			PointOfInterestFeatureKit.AssignSceneId(instance.GetComponent<NetworkSystemObject>(), context, 0x6A7E);
		}

		/// <summary>
		/// Where the site's Gate Stone stands, in the site's frame: <paramref name="preferred"/> unless a piece laid at the site
		/// (<see cref="PointOfInterestSiteContext.Laid"/>) is in the way, else the nearest clear spot within the site.
		/// </summary>
		public static Vector2 Spot(PointOfInterestSiteContext context, Vector2 preferred)
		{
			var obstacles = new List<GateStoneSpot.Obstacle>();
			foreach (PointOfInterestSiteContext.PlacedProp prop in context.Laid)
			{
				if (GateStoneSpot.TryObstacle(prop.Prefab, prop.Position, prop.Scale, context.Record.Position, context.Record.Yaw, out GateStoneSpot.Obstacle obstacle))
				{
					obstacles.Add(obstacle);
				}
			}
			float reach = Mathf.Max(context.Record.Radius, 4.0f);
			Vector2 spot = GateStoneSpot.Choose(preferred, obstacles, reach, out bool found);
			if (!found)
			{
				PointOfInterestFeatureKit.Note(context, $"no spot within {reach:0.#} m is clear of the site's pieces; the Gate Stone stands at its template spot.");
			}
			else if (spot != preferred)
			{
				PointOfInterestFeatureKit.Note(context, $"a piece stands at the Gate Stone's spot; moved to ({spot.x:0.#}, {spot.y:0.#}).");
			}
			return spot;
		}
	}
}
#endif
