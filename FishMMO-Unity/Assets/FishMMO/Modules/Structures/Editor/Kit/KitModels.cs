using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>One mesh of a kit prefab, ready to draw or merge.</summary>
	public struct KitMesh
	{
		public Mesh Mesh;
		public Material[] Materials;

		/// <summary>From the mesh to the prefab's root.</summary>
		public Matrix4x4 Place;
	}

	/// <summary>
	/// Reads a kit's prefabs: their meshes at each level of detail for drawing and baking, and their faces and colliders for
	/// the check, so a prefab somebody dropped in is judged like the module's own.
	/// </summary>
	public sealed class KitModels
	{
		private readonly StructureKitSet kits;
		private readonly Dictionary<(GameObject, int), List<KitMesh>> meshes = new Dictionary<(GameObject, int), List<KitMesh>>();
		private readonly Dictionary<GameObject, PieceModel> models = new Dictionary<GameObject, PieceModel>();

		private readonly string mainPath;
		private readonly List<string> paths = new List<string>();

		public KitModels(StructureKitSet kits)
		{
			this.kits = kits;
			mainPath = AssetDatabase.GetAssetPath(kits.Main);
			foreach (StructureKit kit in kits.Kits) paths.Add(AssetDatabase.GetAssetPath(kit));
		}

		/// <summary>
		/// True when the editor let go of a kit. It does so with every asset that only code still holds whenever another scene is
		/// opened, and then every slot looks empty.
		/// </summary>
		public bool Gone
		{
			get
			{
				if (kits.Main == null) return true;
				foreach (StructureKit kit in kits.Kits)
				{
					if (kit == null) return true;
				}
				return false;
			}
		}

		/// <summary>The same kits read from their files again; null when there is no file for the first of them any more.</summary>
		public KitModels Again()
		{
			var main = AssetDatabase.LoadAssetAtPath<StructureKit>(mainPath);
			if (main == null) return null;
			var more = new List<StructureKit>();
			foreach (string path in paths)
			{
				var kit = AssetDatabase.LoadAssetAtPath<StructureKit>(path);
				if (kit != null) more.Add(kit);
			}
			return new KitModels(new StructureKitSet(main, more));
		}

		/// <summary>Where pieces are picked from.</summary>
		public StructureKitSet Kits => kits;

		/// <summary>The kit whose materials every piece wears.</summary>
		public StructureKit Kit => kits.Main;

		/// <summary>Where a placed piece stands, as a matrix.</summary>
		public static Matrix4x4 Place(StructurePiece piece) => Matrix4x4.TRS(piece.Position, Quaternion.Euler(0f, piece.Yaw, 0f), piece.Scale);

		/// <summary>The meshes of a piece at a level of detail; empty when its slot is empty.</summary>
		public List<KitMesh> Meshes(StructurePiece piece, int level)
		{
			GameObject prefab = kits.Prefab(piece);
			return prefab == null ? none : Meshes(prefab, level);
		}

		private List<KitMesh> Meshes(GameObject prefab, int level)
		{
			if (!meshes.TryGetValue((prefab, level), out List<KitMesh> list)) meshes[(prefab, level)] = list = Read(prefab, level);
			return list;
		}

		private static readonly List<KitMesh> none = new List<KitMesh>();

		private static List<KitMesh> Read(GameObject prefab, int level)
		{
			var list = new List<KitMesh>();
			var group = prefab.GetComponentInChildren<LODGroup>(true);
			var renderers = new List<Renderer>();
			var inGroup = new HashSet<Renderer>();
			if (group != null)
			{
				LOD[] lods = group.GetLODs();
				for (int i = 0; i < lods.Length; i++)
				{
					foreach (Renderer renderer in lods[i].renderers)
					{
						if (renderer == null) continue;
						inGroup.Add(renderer);
						if (i == Math.Min(level, lods.Length - 1)) renderers.Add(renderer);
					}
				}
			}
			foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(false))
			{
				if (!inGroup.Contains(renderer)) renderers.Add(renderer);
			}
			Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
			foreach (Renderer renderer in renderers)
			{
				var filter = renderer.GetComponent<MeshFilter>();
				if (filter == null || filter.sharedMesh == null) continue;
				list.Add(new KitMesh { Mesh = filter.sharedMesh, Materials = renderer.sharedMaterials, Place = toRoot * renderer.transform.localToWorldMatrix });
			}
			return list;
		}

		/// <summary>An angle between −180 and 180, exactly 0 when it is next to nothing.</summary>
		private static float Near(float degrees)
		{
			degrees = Mathf.DeltaAngle(0f, degrees);
			return Mathf.Abs(degrees) < 0.02f ? 0f : degrees;
		}

		/// <summary>The faces, solids and openings of a piece; null when its slot is empty.</summary>
		public PieceModel Model(StructurePiece piece)
		{
			GameObject prefab = kits.Prefab(piece);
			return prefab == null ? null : Model(prefab);
		}

		/// <summary>The faces, solids and openings of a prefab.</summary>
		public PieceModel Model(GameObject prefab)
		{
			if (models.TryGetValue(prefab, out PieceModel model)) return model;
			model = new PieceModel();
			// The finest level: the coarser ones leave out hooks and give a round wall fewer sides, and then lamps hang on nothing.
			foreach (KitMesh part in Meshes(prefab, 0))
			{
				Vector3[] positions = part.Mesh.vertices, normals = part.Mesh.normals;
				for (int s = 0; s < part.Mesh.subMeshCount; s++)
				{
					Material material = part.Materials.Length > 0 ? part.Materials[Math.Min(s, part.Materials.Length - 1)] : null;
					Surface surface = kits.TryGetSurface(material, out Surface known) ? known : material != null && material.renderQueue >= 2900 ? Surface.Glass : Surface.Furniture;
					if (!model.Parts.TryGetValue(surface, out MeshPart faces)) model.Parts[surface] = faces = new MeshPart();
					// Only the corners this surface uses: they lie one surface after another in the kit's meshes.
					var moved = new int[positions.Length];
					foreach (int i in part.Mesh.GetTriangles(s))
					{
						if (moved[i] == 0)
						{
							faces.Positions.Add(part.Place.MultiplyPoint3x4(positions[i]));
							faces.Normals.Add(normals.Length > i ? part.Place.MultiplyVector(normals[i]) : Vector3.up);
							faces.Uvs.Add(Vector2.zero);
							moved[i] = faces.Positions.Count;
						}
						faces.Triangles.Add(moved[i] - 1);
					}
				}
			}
			model.Solids.AddRange(Solids(prefab));
			var shape = prefab.GetComponent<StructurePieceShape>();
			if (shape != null)
			{
				model.Openings.AddRange(shape.Openings);
				model.Marks.AddRange(shape.Marks);
			}
			models[prefab] = model;
			return model;
		}

		/// <summary>What of a prefab stops a player, about its own pivot.</summary>
		public static List<SolidBox> Solids(GameObject prefab)
		{
			var solids = new List<SolidBox>();
			Transform root = prefab.transform;
			foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(false))
			{
				if (collider.isTrigger || collider.name == KitGenerator.SkinName) continue;
				Vector3 centre, size;
				if (collider is BoxCollider box)
				{
					centre = box.center;
					size = box.size;
				}
				else if (collider is MeshCollider mesh && mesh.sharedMesh != null)
				{
					// Good enough for a table, not for stairs: those want box colliders, as the README says.
					centre = mesh.sharedMesh.bounds.center;
					size = mesh.sharedMesh.bounds.size;
				}
				else continue;
				Vector3 at = root.InverseTransformPoint(collider.transform.TransformPoint(centre));
				Quaternion turn = Quaternion.Inverse(root.rotation) * collider.transform.rotation;
				Vector3 scale = collider.transform.lossyScale;
				size = new Vector3(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z));
				Vector3 angles = turn.eulerAngles;
				solids.Add(new SolidBox(at, size, Near(angles.x), Near(angles.y), Near(angles.z)));
			}
			return solids;
		}
	}
}
