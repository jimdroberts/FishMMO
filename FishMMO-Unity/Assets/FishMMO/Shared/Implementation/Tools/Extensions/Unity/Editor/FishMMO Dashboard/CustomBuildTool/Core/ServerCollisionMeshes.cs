#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.CustomBuildTool.Core
{
	/// <summary>
	/// Which generated meshes the dedicated server needs: the ones something collides with.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The biome templates name thousands of flora, rock and structure prefabs for the client to draw, and the server loads
	/// every template, so every mesh behind them came along (about 270 MB of render LODs). No server code draws or spawns
	/// those prefabs. What the server does need is collision: a prop collision set's prototype meshes and every
	/// <see cref="MeshCollider"/>'s mesh (rocks and structures collide with a render LOD, trees with a dedicated collision
	/// mesh). Everything else under <see cref="PayloadMeshFolder"/> is stripped from server content.
	/// </para>
	/// <para>
	/// The pieces that dungeons and buildings are put together from (<see cref="KitFolders"/>) carry their solid shape as boxes or
	/// as a mesh of its own beside the drawn ones, several to a file: there the rule goes by the mesh and not only by the file.
	/// </para>
	/// <para>
	/// The keep-set errs towards keeping: a prefab override of a mesh field is kept whether it belongs to a collider or a
	/// renderer, because a stripped collision mesh would let a body walk through a rock, while a kept render mesh only
	/// costs memory.
	/// </para>
	/// </remarks>
	public static class ServerCollisionMeshes
	{
		/// <summary>The folder of generated biome meshes the rule applies to; besides it only <see cref="KitFolders"/>.</summary>
		public const string PayloadMeshFolder = "Assets/Prefabs/Shared/Biomes/Generated/Payload/Meshes/";

		/// <summary>The generated pieces of dungeons and buildings, whose files hold drawn and solid meshes side by side.</summary>
		public static readonly string[] KitFolders =
		{
			"Assets/Prefabs/Shared/Biomes/Generated/Dungeons/",
			"Assets/Prefabs/Shared/Biomes/Generated/Structures/",
			"Assets/Prefabs/Shared/Biomes/Generated/StructureStandIns/",
		};

		private static bool IsKit(string assetPath)
		{
			foreach (string folder in KitFolders)
			{
				if (assetPath.StartsWith(folder, System.StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>One mesh of a file in the keep-set, beside the file's own GUID.</summary>
		public static string KeyOf(string guid, long localId) => guid + ":" + localId;

		private static HashSet<string> cached;

		/// <summary>The keep-set for the build in progress, collected on first use.</summary>
		public static HashSet<string> Keep => cached ??= Collect();

		/// <summary>Forgets the keep-set, so the next build collects it again.</summary>
		public static void Reset() => cached = null;

		/// <summary>True when a server build drops the mesh at <paramref name="assetPath"/>: a generated biome mesh nothing collides with.</summary>
		/// <param name="assetPath">The mesh asset's path.</param>
		/// <param name="keep">The collision keep-set (asset GUIDs).</param>
		/// <returns>Whether it is stripped.</returns>
		public static bool IsStripped(string assetPath, HashSet<string> keep)
		{
			if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith(PayloadMeshFolder, System.StringComparison.Ordinal) && !IsKit(assetPath))
			{
				return false;
			}
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			return !string.IsNullOrEmpty(guid) && keep != null && !keep.Contains(guid);
		}

		/// <summary>The same for one mesh of a file: of a kit's file that something collides with, the meshes nothing collides with go too.</summary>
		/// <param name="assetPath">The mesh asset's path.</param>
		/// <param name="localId">The mesh's number in that file.</param>
		/// <param name="keep">The collision keep-set.</param>
		public static bool IsStripped(string assetPath, long localId, HashSet<string> keep)
		{
			return IsStripped(assetPath, keep)
				|| !string.IsNullOrEmpty(assetPath) && keep != null && IsKit(assetPath) && !keep.Contains(KeyOf(AssetDatabase.AssetPathToGUID(assetPath), localId));
		}

		/// <summary>Collects every mesh GUID that something in the project collides with.</summary>
		public static HashSet<string> Collect()
		{
			var keep = new HashSet<string>();

			// Prop collision sets (binary assets): their prototype meshes become the server's prop colliders.
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ScenePropCollisionSet)))
			{
				var set = AssetDatabase.LoadAssetAtPath<ScenePropCollisionSet>(AssetDatabase.GUIDToAssetPath(guid));
				if (set == null || set.Prototypes == null)
				{
					continue;
				}
				for (int i = 0; i < set.Prototypes.Length; i++)
				{
					Mesh mesh = set.Prototypes[i].Mesh;
					if (mesh != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string meshGuid, out long meshId))
					{
						keep.Add(meshGuid);
						keep.Add(KeyOf(meshGuid, meshId));
					}
				}
			}

			// Prefabs and scenes (text): MeshCollider meshes, and any overridden mesh field.
			foreach (string path in Directory.EnumerateFiles("Assets", "*.prefab", SearchOption.AllDirectories))
			{
				CollectFromYaml(File.ReadAllText(path), keep);
			}
			foreach (string path in Directory.EnumerateFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories))
			{
				CollectFromYaml(File.ReadAllText(path), keep);
			}
			return keep;
		}

		private static readonly Regex DocumentHeader = new Regex(@"^--- !u!(\d+) ", RegexOptions.Multiline | RegexOptions.Compiled);
		private static readonly Regex MeshField = new Regex(@"^\s+m_Mesh: \{fileID: (-?\d+), guid: ([0-9a-f]{32})", RegexOptions.Multiline | RegexOptions.Compiled);
		private static readonly Regex MeshOverride = new Regex(@"propertyPath: m_Mesh\s*\n\s*value:[^\n]*\n\s*objectReference: \{fileID: (-?\d+), guid: ([0-9a-f]{32})", RegexOptions.Compiled);

		/// <summary>The Unity class id of <see cref="MeshCollider"/> in YAML documents.</summary>
		public const int MeshColliderClassId = 64;

		/// <summary>
		/// Adds to <paramref name="keep"/> the mesh GUIDs, and each mesh by its number in its file, that a text prefab or scene collides with: each MeshCollider document's
		/// mesh, and every prefab-instance override of a mesh field (kept whatever component it belongs to).
		/// </summary>
		/// <param name="yaml">The file's text.</param>
		/// <param name="keep">Where the GUIDs go.</param>
		public static void CollectFromYaml(string yaml, HashSet<string> keep)
		{
			if (string.IsNullOrEmpty(yaml) || yaml.IndexOf("m_Mesh", System.StringComparison.Ordinal) < 0)
			{
				return;
			}
			MatchCollection headers = DocumentHeader.Matches(yaml);
			for (int i = 0; i < headers.Count; i++)
			{
				if (int.Parse(headers[i].Groups[1].Value) != MeshColliderClassId)
				{
					continue;
				}
				int start = headers[i].Index;
				int end = i + 1 < headers.Count ? headers[i + 1].Index : yaml.Length;
				Match mesh = MeshField.Match(yaml.Substring(start, end - start));
				if (mesh.Success)
				{
					Add(mesh, keep);
				}
			}
			foreach (Match over in MeshOverride.Matches(yaml))
			{
				Add(over, keep);
			}
		}

		private static void Add(Match mesh, HashSet<string> keep)
		{
			string guid = mesh.Groups[2].Value;
			keep.Add(guid);
			keep.Add(guid + ":" + mesh.Groups[1].Value);
		}
	}
}
#endif
