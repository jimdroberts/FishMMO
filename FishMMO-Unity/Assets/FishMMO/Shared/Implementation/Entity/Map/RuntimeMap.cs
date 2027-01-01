using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A map that is drawn while the game runs, for a place that has floors over one another and no baked picture: a dungeon.
	/// Whoever stands the place up makes one and lists it (<see cref="RuntimeMaps"/>); the map windows show it while the
	/// character is inside, one floor at a time, and free every picture when they leave.
	/// </summary>
	/// <remarks>
	/// It is divided into squares, the same on every floor; a square is what is explored at once, and
	/// <see cref="Across"/> by <see cref="Along"/> of them cover <see cref="Area"/> exactly.
	/// </remarks>
	public abstract class RuntimeMap
	{
		/// <summary>What the place is called, or null for its scene's name.</summary>
		public abstract string Name { get; }

		/// <summary>The rectangle of the world it covers, on the XZ plane.</summary>
		public abstract Rect Area { get; }

		/// <summary>How many squares it has along x and along z.</summary>
		public abstract int Across { get; }
		public abstract int Along { get; }

		/// <summary>A square's side in the world, metres.</summary>
		public float Square => Area.width / Across;

		public abstract int Floors { get; }

		/// <summary>The place is the same whenever one comes back, so notes pinned in it are worth keeping.</summary>
		public abstract bool Lasting { get; }

		public abstract bool Holds(Vector3 world);

		/// <summary>The floor a point is on. Near the line between two it stays the one it was, so that a slope does not make it flicker.</summary>
		/// <param name="was">The floor it was on, or -1.</param>
		public abstract int FloorAt(Vector3 world, int was);

		/// <summary>How high a floor lies in the world.</summary>
		public abstract float HeightOf(int floor);

		/// <summary>What a floor is called: "Entrance floor", "2 floors down".</summary>
		public abstract string FloorName(int floor);

		/// <summary>What the room a point is in is called, or null for one with no name of its own.</summary>
		public abstract string PlaceAt(Vector3 world);

		/// <summary>Whether there is anything to explore in a square.</summary>
		public abstract bool Used(int floor, int x, int z);

		/// <summary>
		/// The squares of a floor that are seen from a point on it. True when something came to light that the pictures did not
		/// show before, so that they have to be drawn again.
		/// </summary>
		public abstract bool See(Vector3 world, int floor, List<Vector2Int> squares);

		/// <summary>A picture's size in pixels, the same for every floor. Its lowest row is the area's least z.</summary>
		public abstract Vector2Int Picture { get; }

		/// <summary>Draws a floor, a little at every step, so that no frame has to draw all of it.</summary>
		public abstract IEnumerator Paint(int floor, Color32[] into);
	}

	/// <summary>The maps of the places that stand just now.</summary>
	public static class RuntimeMaps
	{
		private static readonly List<RuntimeMap> maps = new List<RuntimeMap>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => maps.Clear();

		public static void Add(RuntimeMap map)
		{
			if (map != null && !maps.Contains(map))
			{
				maps.Add(map);
			}
		}

		public static void Remove(RuntimeMap map) => maps.Remove(map);

		/// <summary>The one a point is in, the latest first, or null.</summary>
		public static RuntimeMap At(Vector3 world)
		{
			for (int i = maps.Count - 1; i >= 0; i--)
			{
				if (maps[i].Holds(world))
				{
					return maps[i];
				}
			}
			return null;
		}
	}
}
