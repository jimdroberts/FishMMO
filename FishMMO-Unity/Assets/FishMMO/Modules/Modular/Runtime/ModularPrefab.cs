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
			/// <summary>For every vertex the first as good as it where there is no pattern along it; null until somebody asks (<see cref="ModularShape"/>).</summary>
			internal int[] Same;
		}

		/// <summary>The meshes of each level, nearest first. At least one level, which may be empty.</summary>
		public readonly List<List<Look>> Levels = new List<List<Look>>();
		public readonly List<Box> Boxes = new List<Box>();
		public readonly List<Shell> Shells = new List<Shell>();

		private static readonly Dictionary<GameObject, ModularPrefab> read = new Dictionary<GameObject, ModularPrefab>();
		private static readonly Dictionary<Mesh, Faces> faces = new Dictionary<Mesh, Faces>();
		private static readonly Dictionary<Mesh, Faces> distant = new Dictionary<Mesh, Faces>();

		/// <summary>Forgets every prefab and mesh read: after a kit's assets changed, or when a scene's buildings are done.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Forget()
		{
			read.Clear();
			faces.Clear();
			distant.Clear();
		}

		private Vector2? size;
		private float? prism;
		private float foot;

		private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

		/// <summary>The longest side of what is seen of it and the middle one of the three, in metres; no end to them when it shines, which is seen from any distance.</summary>
		public Vector2 Size => size ??= Measure();

		/// <summary>
		/// How high it is as seen from very far away if it is the same all the way up, so that one drawn taller is as good as several on
		/// one another; else 0.
		/// </summary>
		public float Prism => prism ??= Rise();

		/// <summary>Draws one of them as high as so many.</summary>
		public Matrix4x4 Tall(int times) => Matrix4x4.Translate(new Vector3(0f, foot, 0f)) * Matrix4x4.Scale(new Vector3(1f, times, 1f)) * Matrix4x4.Translate(new Vector3(0f, -foot, 0f));

		private float Rise()
		{
			float low = float.MaxValue, high = float.MinValue;
			var heights = new List<float>();
			if (float.IsInfinity(Size.x))
			{
				return 0f;
			}
			foreach (Look look in Levels[Levels.Count - 1])
			{
				Faces faces = DistantOf(look.Mesh);
				if (faces == null)
				{
					return 0f;
				}
				foreach (int[] triangles in faces.Triangles)
				{
					foreach (int corner in triangles)
					{
						float y = look.Place.MultiplyPoint3x4(faces.Positions[corner]).y;
						heights.Add(y);
						low = Mathf.Min(low, y);
						high = Mathf.Max(high, y);
					}
				}
			}
			foot = low;
			return heights.Count > 0 && high - low > 0.5f && heights.TrueForAll(y => y - low < 0.005f || high - y < 0.005f) ? high - low : 0f;
		}

		/// <summary>The least a loose part of a piece measures to be seen from very far away: its longest side, or its middle one.</summary>
		private const float LeastLong = 1.6f, LeastWide = 0.32f;

		/// <summary>
		/// A mesh for the view from very far away: without the parts of it that hang together by themselves and are too thin and short to be
		/// seen from there, such as the balusters under a rail.
		/// </summary>
		public static Faces DistantOf(Mesh mesh)
		{
			if (distant.TryGetValue(mesh, out Faces known))
			{
				return known;
			}
			Faces whole = Of(mesh);
			if (whole != null)
			{
				// Corners in one place hang together, whatever their normals.
				var root = new int[whole.Positions.Length];
				var at = new Dictionary<Vector3Int, int>();
				int Root(int i)
				{
					while (root[i] != i)
					{
						i = root[i] = root[root[i]];
					}
					return i;
				}
				for (int i = 0; i < root.Length; i++)
				{
					Vector3Int place = Vector3Int.RoundToInt(whole.Positions[i] * 500f);
					root[i] = i;
					if (at.TryGetValue(place, out int first))
					{
						root[i] = first;
					}
					else
					{
						at.Add(place, i);
					}
				}
				foreach (int[] triangles in whole.Triangles)
				{
					for (int i = 0; i < triangles.Length; i += 3)
					{
						root[Root(triangles[i + 1])] = Root(triangles[i]);
						root[Root(triangles[i + 2])] = Root(triangles[i]);
					}
				}
				var boxes = new Dictionary<int, Bounds>();
				for (int i = 0; i < root.Length; i++)
				{
					int its = Root(i);
					if (boxes.TryGetValue(its, out Bounds box))
					{
						box.Encapsulate(whole.Positions[i]);
						boxes[its] = box;
					}
					else
					{
						boxes.Add(its, new Bounds(whole.Positions[i], Vector3.zero));
					}
				}
				known = new Faces { Positions = whole.Positions, Normals = whole.Normals, Tangents = whole.Tangents, Uv = whole.Uv, Shade = whole.Shade, Triangles = new int[whole.Triangles.Length][] };
				for (int sub = 0; sub < known.Triangles.Length; sub++)
				{
					var kept = new List<int>();
					int[] triangles = whole.Triangles[sub];
					for (int i = 0; i < triangles.Length; i += 3)
					{
						Vector3 size = boxes[Root(triangles[i])].size;
						float most = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), least = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
						if (most >= LeastLong || size.x + size.y + size.z - most - least >= LeastWide)
						{
							kept.Add(triangles[i]);
							kept.Add(triangles[i + 1]);
							kept.Add(triangles[i + 2]);
						}
					}
					known.Triangles[sub] = kept.ToArray();
				}
			}
			distant.Add(mesh, known);
			return known;
		}

		private Vector2 Measure()
		{
			Vector3 whole = Vector3.zero;
			foreach (Look look in Levels[0])
			{
				Vector3 one = Vector3.Scale(look.Mesh.bounds.size, look.Place.lossyScale);
				whole = Vector3.Max(whole, new Vector3(Mathf.Abs(one.x), Mathf.Abs(one.y), Mathf.Abs(one.z)));
				foreach (Material material in look.Materials)
				{
					if (material != null && material.HasProperty(Emission) && material.GetColor(Emission).maxColorComponent > 0.001f)
					{
						return Vector2.positiveInfinity;
					}
				}
			}
			float most = Mathf.Max(whole.x, Mathf.Max(whole.y, whole.z)), least = Mathf.Min(whole.x, Mathf.Min(whole.y, whole.z));
			return new Vector2(most, whole.x + whole.y + whole.z - most - least);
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
