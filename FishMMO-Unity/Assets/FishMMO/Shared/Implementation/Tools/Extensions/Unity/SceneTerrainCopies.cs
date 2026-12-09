using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Frees the terrain objects a build wrote into a scene's own file when that scene (or a copy of it) closes: the server's
	/// terrain data (ServerTerrainStripper), and the client's terrain data, its texture-less terrain layers and the detail bake
	/// that names them (ClientTerrainLayerStripper).
	/// </summary>
	/// <remarks>
	/// What is written into a scene's file is made again for every copy opened, but closing the copy destroys only its objects:
	/// Unity keeps the rest until everything loaded is searched for what is unused, which stops the game and so is never done.
	/// Each closed copy left its terrains' heights (and on a client their alphamaps, detail layers and the bake's index maps)
	/// behind for good: on the server one set per scene copy closed, on a client one per zone left. Terrain data, layers and
	/// bakes that are assets of their own are shared by every scene that uses them and are never touched: only objects named
	/// as a build's copy are.
	/// </remarks>
	public static class SceneTerrainCopies
	{
		/// <summary>Ends the name of terrain data a server build made for one scene.</summary>
		public const string ServerSuffix = " (server)";

		/// <summary>Ends the name of terrain data, terrain layers and a detail bake a client build made for one scene.</summary>
		public const string ClientSuffix = " (client)";

		private static readonly List<GameObject> roots = new List<GameObject>();
		private static readonly List<Terrain> terrains = new List<Terrain>();
		private static readonly List<SceneTerrainBake> bakes = new List<SceneTerrainBake>();

		/// <summary>True for the name of an object a build made for one scene alone.</summary>
		public static bool IsCopyName(string name) =>
			name != null && (name.EndsWith(ServerSuffix, StringComparison.Ordinal) || name.EndsWith(ClientSuffix, StringComparison.Ordinal));

		/// <summary>
		/// The terrain objects that belong to <paramref name="scene"/> alone, or null when there are none. Ask before it closes.
		/// Inactive terrains count: a client may have switched some off.
		/// </summary>
		public static List<UnityEngine.Object> OwnedBy(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return null;
			}
			List<UnityEngine.Object> owned = null;
			scene.GetRootGameObjects(roots);
			for (int r = 0; r < roots.Count; r++)
			{
				GameObject root = roots[r];
				if (root == null)
				{
					continue;
				}
				root.GetComponentsInChildren(true, terrains);
				for (int i = 0; i < terrains.Count; i++)
				{
					TerrainData data = terrains[i] != null ? terrains[i].terrainData : null;
					if (data == null || !IsCopyName(data.name))
					{
						continue;
					}
					Add(ref owned, data);
					TerrainLayer[] layers = data.terrainLayers;
					for (int l = 0; layers != null && l < layers.Length; l++)
					{
						if (layers[l] != null && IsCopyName(layers[l].name))
						{
							Add(ref owned, layers[l]);
						}
					}
				}
				root.GetComponentsInChildren(true, bakes);
				for (int i = 0; i < bakes.Count; i++)
				{
					TerrainDetailBake bake = bakes[i] != null ? bakes[i].Bake : null;
					if (bake != null && IsCopyName(bake.name))
					{
						Add(ref owned, bake);
					}
				}
			}
			roots.Clear();
			terrains.Clear();
			bakes.Clear();
			return owned;
		}

		private static void Add(ref List<UnityEngine.Object> owned, UnityEngine.Object one)
		{
			owned ??= new List<UnityEngine.Object>();
			if (!owned.Contains(one))
			{
				owned.Add(one);
			}
		}

		/// <summary>Frees what <see cref="OwnedBy"/> found, once the scene has closed.</summary>
		public static void Free(List<UnityEngine.Object> owned)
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
