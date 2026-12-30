#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The structure kit's furniture as every dungeon kit uses it: a copy of each piece with one mesh near and one far, wearing
	/// surfaces of the base kit, so a kit can dress it in moss or soot and a whole room of it is drawn at once.
	/// </summary>
	internal static class KitFurniture
	{
		private static readonly int Cull = Shader.PropertyToID("_Cull");

		/// <summary>What the pieces are made from: the structure kit's prefabs as they are now.</summary>
		public static string Print(string[] cloth)
		{
			// How they are written: raise it with the code below.
			var text = new System.Text.StringBuilder("3 ").Append(string.Join(",", cloth));
			foreach (string id in DungeonDressing.Pieces)
			{
				StructurePiece piece = StructureKit.Get(id);
				for (int v = 0; piece != null && v < piece.Variants; v++)
				{
					text.Append('|').Append(id).Append(' ').Append(v).Append(' ').Append(AssetDatabase.GetAssetDependencyHash(StructureKit.PrefabPath(id, v)));
				}
			}
			return Hash128.Compute(text.ToString()).ToString();
		}

		/// <summary>Writes every piece and variant, over the ones that were there; null when it was stopped.</summary>
		public static List<DungeonFurnishing> Write(KitFiles files, Func<string, Material> wear, List<string> notes, Func<string, float, bool> progress)
		{
			var made = new List<DungeonFurnishing>();
			var paths = new List<string>();
			var missing = new List<string>();
			IReadOnlyList<string> names = DungeonDressing.Pieces;
			for (int n = 0; n < names.Count; n++)
			{
				string id = names[n];
				if (progress != null && !progress($"making the furniture ({ObjectNames.NicifyVariableName(id).ToLowerInvariant()})", n / (float)names.Count))
				{
					return null;
				}
				StructurePiece piece = StructureKit.Get(id);
				int found = 0;
				for (int v = 0; piece != null && v < piece.Variants; v++)
				{
					GameObject source = StructureKit.Prefab(id, v);
					if (source != null)
					{
						found++;
						made.Add(Write(source, piece, v, files, wear, DungeonSwaps.Of(DungeonSwaps.IdOf(PathOf(id, v))), null, out string path));
						SwapWriter.Made(files, DungeonSwaps.IdOf(path));
						paths.Add(path);
					}
				}
				if (found == 0)
				{
					missing.Add(id);
				}
			}
			files.Flush();
			for (int i = 0; i < made.Count; i++)
			{
				made[i].Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
				if (made[i].Prefab == null)
				{
					throw new InvalidOperationException($"{paths[i]} could not be written. {string.Join(" ", files.Problems)}");
				}
			}
			if (missing.Count > 0)
			{
				notes?.Add($"The structure kit has no {string.Join(", ", missing)}: rooms do without.");
			}
			return made;
		}

		public static string PathOf(string id, int variant) => $"{KitFiles.Furniture}/{id} {variant + 1}.prefab";

		/// <summary>Writes one piece again, with a mesh in its place or as it was; false when the structure kit does not have it.</summary>
		public static bool Write(string id, int variant, MeshSwap swap, string into, KitFiles files, Func<string, Material> wear)
		{
			StructurePiece piece = StructureKit.Get(id);
			GameObject source = piece != null && variant < piece.Variants ? StructureKit.Prefab(id, variant) : null;
			if (source == null)
			{
				return false;
			}
			Write(source, piece, variant, files, wear, swap, into, out _);
			files.Flush();
			return true;
		}

		private static DungeonFurnishing Write(GameObject source, StructurePiece piece, int variant, KitFiles files, Func<string, Material> wear, MeshSwap swap, string into, out string path)
		{
			string name = $"{piece.Id} {variant + 1}";
			path = into ?? PathOf(piece.Id, variant);
			string folder = Path.GetDirectoryName(path).Replace('\\', '/');
			LODGroup graded = source.GetComponentInChildren<LODGroup>(true);
			LOD[] levels = graded != null ? graded.GetLODs() : null;
			IReadOnlyList<Renderer> near = levels != null && levels.Length > 0 ? levels[0].renderers : source.GetComponentsInChildren<Renderer>(true);
			Bounds size = default;
			bool any = false;
			Vector3 shift = Middle(piece.Id, source, near);
			(List<DungeonMeshPart> parts, List<Material> worn) = Gather(source, near, shift, wear);
			(List<DungeonMeshPart> parts, List<Material> worn) rough = default;
			if (levels != null && levels.Length > 1)
			{
				// Its next level, not its last: that one is for a camp across a valley, where a rack shows none of its spears.
				rough = Gather(source, levels[1].renderers, shift, wear);
			}
			if (parts.Count > 0)
			{
				size = SwapShape.BoundsOf(parts);
				any = true;
			}
			if (swap != null && any)
			{
				(KitPiece given, IReadOnlyList<Material> own) = SwapWriter.Shown(name, parts, worn, rough.parts, swap, files);
				if (given != null)
				{
					// It stops people, and stands in rooms, as the old one did.
					(parts, worn) = Worn(given, own);
					rough = given.Far != given ? Worn(given.Far, own) : default;
				}
			}
			var root = new GameObject(name);
			files.Add(root, path);
			var shown = new List<Renderer> { Level(root, "Near", parts, worn, folder, files) };
			if (rough.parts != null)
			{
				shown.Add(Level(root, "Far", rough.parts, rough.worn, folder, files));
			}
			shown.RemoveAll(r => r == null);
			if (shown.Count > 1)
			{
				LODGroup group = root.AddComponent<LODGroup>();
				group.SetLODs(new[] { new LOD(0.14f, new[] { shown[0] }), new LOD(0f, new[] { shown[1] }) });
				group.RecalculateBounds();
			}
			// Across and deep from its foot, which is what it is stood by.
			float x = Mathf.Max(Mathf.Abs(size.min.x), Mathf.Abs(size.max.x)), z = Mathf.Max(Mathf.Abs(size.min.z), Mathf.Abs(size.max.z)), y = size.max.y;
			if (piece.Collides && any)
			{
				if (piece.Id == "PortalArch")
				{
					// One walks through between its feet.
					float foot = Mathf.Max(0.2f, x - 1.4f);
					Box(root, new Vector3(-x + foot * 0.5f, 1.5f, 0f), new Vector3(foot, 3f, z * 2f));
					Box(root, new Vector3(x - foot * 0.5f, 1.5f, 0f), new Vector3(foot, 3f, z * 2f));
				}
				else
				{
					Box(root, new Vector3(0f, y * 0.5f, 0f), new Vector3(x * 2f, y, z * 2f));
				}
			}
			return new DungeonFurnishing
			{
				Piece = piece.Id, Variant = variant, Size = new Vector3(x * 2f, z * 2f, y), Collides = piece.Collides,
			};
		}

		/// <summary>
		/// What puts a piece over its own middle: many are made to stand beside something, and one measured from a foot at its
		/// back would keep as far from its wall as it is deep. One that hangs on a wall stays as it is.
		/// </summary>
		private static Vector3 Middle(string id, GameObject source, IReadOnlyList<Renderer> renderers)
		{
			if (id == "WallTorch" || id == "PortalArch")
			{
				return Vector3.zero;
			}
			Matrix4x4 home = source.transform.worldToLocalMatrix;
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
				{
					continue;
				}
				Matrix4x4 at = home * renderer.transform.localToWorldMatrix;
				foreach (Vector3 p in filter.sharedMesh.vertices)
				{
					Vector3 q = at.MultiplyPoint3x4(p);
					low = Vector3.Min(low, q);
					high = Vector3.Max(high, q);
				}
			}
			return low.x > high.x ? Vector3.zero : new Vector3(-(low.x + high.x) * 0.5f, 0f, -(low.z + high.z) * 0.5f);
		}

		private static void Box(GameObject root, Vector3 centre, Vector3 size)
		{
			BoxCollider box = root.AddComponent<BoxCollider>();
			box.center = centre;
			box.size = size;
		}

		private static (List<DungeonMeshPart> parts, List<Material> worn) Worn(KitPiece piece, IReadOnlyList<Material> own)
		{
			List<DungeonMeshPart> parts = piece.Parts.FindAll(p => p.Triangles.Count > 0);
			return (parts, parts.ConvertAll(p => own[p.Variant - SwapShape.OwnFrom]));
		}

		private static (List<DungeonMeshPart> parts, List<Material> worn) Gather(GameObject source, IReadOnlyList<Renderer> renderers, Vector3 shift, Func<string, Material> wear)
		{
			Matrix4x4 home = Matrix4x4.Translate(shift) * source.transform.worldToLocalMatrix;
			var parts = new List<DungeonMeshPart>();
			var worn = new List<Material>();
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
				{
					continue;
				}
				Mesh mesh = filter.sharedMesh;
				Matrix4x4 at = home * renderer.transform.localToWorldMatrix;
				Vector3[] positions = mesh.vertices, normals = mesh.normals;
				Vector4[] tangents = mesh.tangents;
				Vector2[] uv = mesh.uv;
				Material[] materials = renderer.sharedMaterials;
				for (int sub = 0; sub < mesh.subMeshCount && materials.Length > 0; sub++)
				{
					Material original = materials[Mathf.Min(sub, materials.Length - 1)];
					// A sheet cut out of its texture has no place in one draw with solid things, and is little to miss.
					if (original == null || original.IsKeywordEnabled("_ALPHATEST_ON"))
					{
						continue;
					}
					Material material = wear(original.name);
					int into = worn.IndexOf(material);
					if (into < 0)
					{
						into = worn.Count;
						worn.Add(material);
						parts.Add(new DungeonMeshPart());
					}
					DungeonMeshPart part = parts[into];
					bool twoSided = original.HasProperty(Cull) && original.GetFloat(Cull) < 0.5f;
					int[] triangles = mesh.GetTriangles(sub);
					for (int side = 0; side < (twoSided ? 2 : 1); side++)
					{
						var map = new Dictionary<int, int>();
						int V(int from)
						{
							if (map.TryGetValue(from, out int known))
							{
								return known;
							}
							int index = part.Positions.Count;
							map.Add(from, index);
							part.Positions.Add(at.MultiplyPoint3x4(positions[from]));
							part.Normals.Add(at.MultiplyVector(normals[from]).normalized * (side == 0 ? 1f : -1f));
							Vector4 t = tangents.Length > from ? tangents[from] : new Vector4(1f, 0f, 0f, 1f);
							Vector3 along = at.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
							part.Tangents.Add(new Vector4(along.x, along.y, along.z, side == 0 ? t.w : -t.w));
							part.Uv.Add(uv.Length > from ? uv[from] : Vector2.zero);
							return index;
						}
						for (int i = 0; i < triangles.Length; i += 3)
						{
							int a = V(triangles[i]), b = V(triangles[i + 1]), c = V(triangles[i + 2]);
							part.Triangles.Add(a);
							part.Triangles.Add(side == 0 ? b : c);
							part.Triangles.Add(side == 0 ? c : b);
						}
					}
				}
			}
			for (int i = parts.Count - 1; i >= 0; i--)
			{
				if (parts[i].Triangles.Count == 0)
				{
					parts.RemoveAt(i);
					worn.RemoveAt(i);
				}
			}
			return (parts, worn);
		}

		private static Renderer Level(GameObject root, string level, List<DungeonMeshPart> parts, List<Material> worn, string folder, KitFiles files)
		{
			if (parts.Count == 0)
			{
				return null;
			}
			Mesh merged = KitPrefabs.MeshOf(parts);
			var child = new GameObject(level);
			child.transform.SetParent(root.transform, false);
			files.Add(merged, $"{folder}/Meshes/{root.name} {level}.asset", child.AddComponent<MeshFilter>());
			MeshRenderer drawn = child.AddComponent<MeshRenderer>();
			drawn.sharedMaterials = worn.ToArray();
			drawn.lightProbeUsage = LightProbeUsage.Off;
			drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return drawn;
		}
	}
}
#endif
