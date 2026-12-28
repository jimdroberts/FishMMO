#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Modular;
using FishMMO.Shared.Structures;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The lists of pieces, kits and materials that entrances standing unsaved are made of. Nothing else holds them, and Unity
	/// keeps such objects until it is told otherwise: each entrance's are destroyed once the entrance is.
	/// </summary>
	internal static class DungeonEntranceLoans
	{
		private static readonly List<(GameObject Root, List<UnityEngine.Object> Parts)> lent = new List<(GameObject, List<UnityEngine.Object>)>();

		/// <summary>How many entrances stand whose parts are still held.</summary>
		public static int Count => lent.Count;

		[InitializeOnLoadMethod]
		private static void Start()
		{
			EditorApplication.update += Sweep;
			// What stood when the scripts were loaded anew is still there, but this list is not.
			EditorApplication.delayCall += Find;
		}

		public static void Lend(GameObject root, List<UnityEngine.Object> parts) => lent.Add((root, parts));

		/// <summary>Destroys what belonged to entrances that are gone.</summary>
		public static void Sweep()
		{
			for (int i = lent.Count - 1; i >= 0; i--)
			{
				if (lent[i].Root == null)
				{
					Destroy(lent[i].Parts);
					lent.RemoveAt(i);
				}
			}
		}

		public static void Destroy(List<UnityEngine.Object> parts)
		{
			foreach (UnityEngine.Object part in parts)
			{
				// Never anything that is an asset by now.
				if (part != null && !EditorUtility.IsPersistent(part))
				{
					UnityEngine.Object.DestroyImmediate(part);
				}
			}
			parts.Clear();
		}

		private static void Find()
		{
			foreach (StructureBuilding face in Resources.FindObjectsOfTypeAll<StructureBuilding>())
			{
				Transform threshold = face.transform.parent, root = threshold != null ? threshold.parent : null;
				if (root == null || threshold.name != WorldDesign.DungeonEntranceArt.RootName || face.Design == null || EditorUtility.IsPersistent(face.Design) || EditorUtility.IsPersistent(face)
					|| lent.Exists(l => l.Root == root.gameObject))
				{
					continue;
				}
				var parts = new List<UnityEngine.Object>();
				foreach (UnityEngine.Object part in EditorUtility.CollectDependencies(new UnityEngine.Object[] { threshold.gameObject }))
				{
					// Other materials may be shared with buildings that stay.
					if (part != null && !EditorUtility.IsPersistent(part) && (part is ModularDesign || part is ModularKit || part is Material && DungeonEntranceClothes.IsOurs(part.name)))
					{
						parts.Add(part);
					}
				}
				Lend(root.gameObject, parts);
			}
		}
	}
}
#endif
