#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The sizes of the structure kit's furniture, for furnishing a dungeon whose own kits are not made yet
	/// (<see cref="DungeonDressing"/>). A made kit knows its furniture's.
	/// </summary>
	public sealed class DungeonPieces
	{
		private readonly Dictionary<string, DungeonDressing.Measure?> sizes = new Dictionary<string, DungeonDressing.Measure?>();

		/// <summary>The size of a piece's largest variant, or null when the kit has none of it.</summary>
		public DungeonDressing.Measure? Measure(string id)
		{
			if (sizes.TryGetValue(id, out DungeonDressing.Measure? known))
			{
				return known;
			}
			DungeonDressing.Measure? size = null;
			StructurePiece piece = StructureKit.Get(id);
			if (piece != null)
			{
				float x = 0f, z = 0f, y = 0f;
				int found = 0;
				for (int v = 0; v < piece.Variants; v++)
				{
					GameObject prefab = StructureKit.Prefab(id, v);
					if (prefab == null)
					{
						continue;
					}
					LODGroup levels = prefab.GetComponentInChildren<LODGroup>(true);
					IEnumerable<Renderer> renderers = levels != null && levels.lodCount > 0 ? levels.GetLODs()[0].renderers : prefab.GetComponentsInChildren<Renderer>(true);
					Matrix4x4 home = prefab.transform.worldToLocalMatrix;
					foreach (Renderer renderer in renderers)
					{
						if (renderer == null || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
						{
							continue;
						}
						found++;
						Bounds b = filter.sharedMesh.bounds;
						Matrix4x4 place = home * renderer.transform.localToWorldMatrix;
						for (int k = 0; k < 8; k++)
						{
							Vector3 p = place.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k >> 2) * 2 - 1)));
							x = Mathf.Max(x, Mathf.Abs(p.x));
							z = Mathf.Max(z, Mathf.Abs(p.z));
							y = Mathf.Max(y, p.y);
						}
					}
				}
				if (found > 0)
				{
					size = new DungeonDressing.Measure { Width = x * 2f, Depth = z * 2f, Height = y, Collides = piece.Collides, Variants = piece.Variants };
				}
			}
			sizes.Add(id, size);
			return size;
		}
	}
}
#endif
