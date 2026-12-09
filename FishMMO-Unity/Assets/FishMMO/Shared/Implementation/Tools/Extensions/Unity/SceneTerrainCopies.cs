using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Frees the terrain data a server build wrote into a scene's own file (ServerTerrainStripper) when a copy of that scene
	/// closes.
	/// </summary>
	/// <remarks>
	/// What is written into a scene's file is made again for every copy opened, but closing the copy destroys only its objects:
	/// Unity keeps the rest until everything loaded is searched for what is unused, which stops the server and so is never
	/// done. Each closed copy left its terrains' heights, and the physics made from them, behind for good. Terrain data that is
	/// an asset of its own is shared by the copies and is never touched.
	/// </remarks>
	public static class SceneTerrainCopies
	{
		/// <summary>Ends the name of terrain data that belongs to one copy of a scene.</summary>
		public const string ServerSuffix = " (server)";

		private static readonly List<Terrain> active = new List<Terrain>();

		/// <summary>The terrain data that belongs to <paramref name="scene"/> alone, or null when there is none. Ask before it closes.</summary>
		public static List<TerrainData> OwnedBy(Scene scene)
		{
			List<TerrainData> owned = null;
			Terrain.GetActiveTerrains(active);
			for (int i = 0; i < active.Count; i++)
			{
				Terrain terrain = active[i];
				if (terrain == null || terrain.gameObject.scene != scene)
				{
					continue;
				}
				TerrainData data = terrain.terrainData;
				if (data == null || !data.name.EndsWith(ServerSuffix, StringComparison.Ordinal))
				{
					continue;
				}
				owned ??= new List<TerrainData>();
				if (!owned.Contains(data))
				{
					owned.Add(data);
				}
			}
			active.Clear();
			return owned;
		}

		/// <summary>Frees what <see cref="OwnedBy"/> found, once the scene has closed.</summary>
		public static void Free(List<TerrainData> owned)
		{
			if (owned == null)
			{
				return;
			}
			for (int i = 0; i < owned.Count; i++)
			{
				if (owned[i] == null)
				{
					continue;
				}
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(owned[i]);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(owned[i]);
				}
			}
			owned.Clear();
		}
	}
}
