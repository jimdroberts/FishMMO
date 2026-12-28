using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>What a kit prefab is made of, read once: its meshes by level of detail, and what stops a body.</summary>
	public sealed class ModularPrefab
	{
		public struct Look
		{
			public Mesh Mesh;
			public Material[] Materials;
			public Matrix4x4 Place;
		}

		public struct Box
		{
			public Vector3 Centre, Size;
			public Matrix4x4 Place;
		}

		public struct Shell
		{
			public Mesh Mesh;
			public Matrix4x4 Place;
		}

		/// <summary>A mesh's arrays, copied out of it once.</summary>
		public sealed class Faces
		{
			public Vector3[] Positions, Normals;
			public Vector4[] Tangents;
			public Vector2[] Uv;
			public int[][] Triangles;
			/// <summary>How light each vertex is, 0 to 255, over its material's colour; null for as it is.</summary>
			public byte[] Shade;
		}

		/// <summary>The meshes of each level, nearest first. At least one level, which may be empty.</summary>
		public readonly List<List<Look>> Levels = new List<List<Look>>();
		public readonly List<Box> Boxes = new List<Box>();
		public readonly List<Shell> Shells = new List<Shell>();

		private static readonly Dictionary<GameObject, ModularPrefab> read = new Dictionary<GameObject, ModularPrefab>();
		private static readonly Dictionary<Mesh, Faces> faces = new Dictionary<Mesh, Faces>();

		/// <summary>Forgets every prefab and mesh read: after a kit's assets changed, or when a scene's buildings are done.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Forget()
		{
			read.Clear();
			faces.Clear();
		}

		/// <summary>A level's meshes; the farthest there is when it has fewer.</summary>
		public List<Look> Level(int level) => Levels[Mathf.Clamp(level, 0, Levels.Count - 1)];

		public static ModularPrefab Of(GameObject prefab)
		{
			if (!read.TryGetValue(prefab, out ModularPrefab made))
			{
				read.Add(prefab, made = new ModularPrefab(prefab));
			}
			return made;
		}

		/// <summary>A mesh's arrays, or null (and an error, once) when it was imported without Read/Write.</summary>
		public static Faces Of(Mesh mesh)
		{
			if (faces.TryGetValue(mesh, out Faces known))
			{
				return known;
			}
			if (!mesh.isReadable)
			{
				Debug.LogError($"The mesh '{mesh.name}' of a kit piece cannot be read: turn on Read/Write in its import settings.");
				faces.Add(mesh, null);
				return null;
			}
			known = new Faces { Positions = mesh.vertices, Normals = mesh.normals, Tangents = mesh.tangents, Uv = mesh.uv, Triangles = new int[mesh.subMeshCount][] };
			for (int i = 0; i < known.Triangles.Length; i++)
			{
				known.Triangles[i] = mesh.GetTriangles(i);
			}
			faces.Add(mesh, known);
			return known;
		}

		private ModularPrefab(GameObject prefab)
		{
			Matrix4x4 home = prefab.transform.worldToLocalMatrix;
			LODGroup group = prefab.GetComponentInChildren<LODGroup>(true);
			var graded = new HashSet<Renderer>();
			if (group != null)
			{
				foreach (LOD level in group.GetLODs())
				{
					var looks = new List<Look>();
					foreach (Renderer renderer in level.renderers)
					{
						graded.Add(renderer);
						Add(looks, renderer, home);
					}
					Levels.Add(looks);
				}
			}
			if (Levels.Count == 0)
			{
				Levels.Add(new List<Look>());
			}
			foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (graded.Contains(renderer))
				{
					continue;
				}
				foreach (List<Look> looks in Levels)
				{
					Add(looks, renderer, home);
				}
			}
			foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(true))
			{
				if (collider.isTrigger || !collider.enabled)
				{
					continue;
				}
				Matrix4x4 place = home * collider.transform.localToWorldMatrix;
				if (collider is BoxCollider box)
				{
					Boxes.Add(new Box { Centre = box.center, Size = box.size, Place = place });
				}
				else if (collider is MeshCollider shell && shell.sharedMesh != null)
				{
					Shells.Add(new Shell { Mesh = shell.sharedMesh, Place = place });
				}
				else
				{
					Debug.LogError($"The kit piece '{prefab.name}' has a {collider.GetType().Name}; only box and mesh colliders are built.");
				}
			}
		}

		private static void Add(List<Look> looks, Renderer renderer, Matrix4x4 home)
		{
			if (renderer != null && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
			{
				looks.Add(new Look { Mesh = filter.sharedMesh, Materials = renderer.sharedMaterials, Place = home * renderer.transform.localToWorldMatrix });
			}
		}
	}
}
