using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Client
{
	/// <summary>
	/// The rooms of a random dungeon for the client's indoor light: daylight that would fall on whoever walks in them is taken
	/// away. An authored dungeon has these written beside its scene. Spaces under the open sky have none.
	/// </summary>
	internal static class RandomDungeonRooms
	{
		/// <summary>The same boxes an authored dungeon has (<see cref="DungeonIndoors"/>), where this one stands.</summary>
		public static List<SceneRoom> Of(DungeonPlan plan, Vector3 origin)
		{
			float scale = DungeonScale.Of(plan.Settings);
			return DungeonIndoors.Boxes(plan).ConvertAll(box => new SceneRoom { Centre = origin + box.center * scale, HalfSize = box.extents * scale });
		}

		/// <summary>Offers the rooms to the client's indoor light for as long as the building stands.</summary>
		public static void Offer(RandomDungeonHost host)
		{
			var points = ScriptableObject.CreateInstance<ScenePointsOfInterest>();
			points.hideFlags = HideFlags.DontSave;
			points.SceneName = host.gameObject.scene.name;
			points.Rooms = Of(host.Dungeon.Plan, host.Origin);
			var made = new GameObject(SceneSiteEmitters.ObjectName);
			made.SetActive(false);
			made.transform.SetParent(host.Building.transform, false);
			made.AddComponent<ClientOnlyObject>();
			made.AddComponent<SceneSiteEmitters>().Points = points;
			made.AddComponent<Keeper>().Points = points;
			made.SetActive(true);
		}

		/// <summary>Frees the list with the object that offered it.</summary>
		private sealed class Keeper : MonoBehaviour
		{
			public ScenePointsOfInterest Points;

			private void OnDestroy() => Destroy(Points);
		}
	}
}
