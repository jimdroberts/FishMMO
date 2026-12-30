#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Brings a model into the place of a piece: finds which way round it goes, makes it as large, puts its face where the old
	/// one's was, and draws up the coarse version that is seen from afar.
	/// </summary>
	internal static class SwapShape
	{
		/// <summary>The first number, among a piece's props, of a model's own materials.</summary>
		public const int OwnFrom = 5000;
		/// <summary>How much deeper than the old piece a model may be where the old one was all but flat, in metres.</summary>
		private const float Deeper = 0.25f;
		/// <summary>An extent under this share of the largest is a thickness and no size.</summary>
		private const float Thin = 0.12f;

		/// <summary>The place to be filled.</summary>
		public sealed class Place
		{
			public DungeonRole Role;
			public Bounds Bounds;
			/// <summary>Which way most of it looks, larger faces counting more, over its whole surface: 0 for what is closed all round.</summary>
			public Vector3 Faces;
			/// <summary>What most of it is made of: a surface, or for furniture a material.</summary>
			public DungeonSurface Surface;
			public int Variant;
			/// <summary>It is furniture: what it is made of is the first of its own materials.</summary>
			public bool Furniture;
			public int Triangles, FarTriangles;
			/// <summary>The most triangles there may be from afar.</summary>
			public int MostFar = 700;
		}

		/// <summary>The place of something carved in a great cavern: one metre each way, as each of them is of another size and it is fitted where it stands.</summary>
		public static Place Carved(bool great) => new Place
		{
			Role = DungeonRole.Furnishing, Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one), Surface = DungeonSurface.Wall, FarTriangles = great ? 2000 : 200, MostFar = great ? 3000 : 700,
		};

		/// <summary>The most triangles of a carved thing's model when nobody says otherwise: a landmark stands once, an urn a hundred times.</summary>
		public static int MostCarved(bool great) => great ? 20000 : 2500;

		public static Place Of(KitPiece piece)
		{
			var place = new Place { Role = piece.Role, Triangles = piece.Triangles, FarTriangles = piece.Far.Triangles };
			place.Bounds = BoundsOf(piece.Parts);
			float all = 0f, most = -1f;
			foreach (DungeonMeshPart part in piece.Parts)
			{
				float own = 0f;
				Vector3 faces = Faces(part, Matrix4x4.identity, ref own);
				place.Faces += faces;
				all += own;
				if (own > most && part.Surface != DungeonSurface.Sign)
				{
					most = own;
					place.Surface = part.Surface;
					place.Variant = part.Variant;
				}
			}
			place.Faces /= Mathf.Max(all, 1e-6f);
			return place;
		}

		public static Bounds BoundsOf(IEnumerable<DungeonMeshPart> parts, Matrix4x4? turned = null)
		{
			Matrix4x4 at = turned ?? Matrix4x4.identity;
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (DungeonMeshPart part in parts)
			{
				foreach (Vector3 p in part.Positions)
				{
					Vector3 q = at.MultiplyPoint3x4(p);
					low = Vector3.Min(low, q);
					high = Vector3.Max(high, q);
				}
			}
			var bounds = new Bounds();
			if (low.x <= high.x)
			{
				bounds.SetMinMax(low, high);
			}
			return bounds;
		}

		private static Vector3 Faces(DungeonMeshPart part, Matrix4x4 at, ref float area)
		{
			Vector3 sum = Vector3.zero;
			for (int i = 0; i + 2 < part.Triangles.Count; i += 3)
			{
				Vector3 a = part.Positions[part.Triangles[i]];
				Vector3 cross = Vector3.Cross(part.Positions[part.Triangles[i + 1]] - a, part.Positions[part.Triangles[i + 2]] - a) * 0.5f;
				sum += cross;
				area += cross.magnitude;
			}
			return at.MultiplyVector(sum);
		}

		// ── The model ─────────────────────────────────────────────────

		/// <summary>A model's finest version as plain parts, one for each of its materials, in the model's own space.</summary>
		public static List<DungeonMeshPart> Read(UnityEngine.Object model, List<Material> materials, List<string> notes)
		{
			var parts = new List<DungeonMeshPart>();
			if (model is Mesh alone)
			{
				Read(alone, Matrix4x4.identity, Array.Empty<Material>(), parts, materials, notes);
				return parts;
			}
			if (!(model is GameObject root))
			{
				notes?.Add("Drop a model, a prefab or a mesh.");
				return parts;
			}
			Matrix4x4 home = root.transform.worldToLocalMatrix;
			var coarse = new HashSet<Renderer>();
			foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] levels = group.GetLODs();
				for (int i = 1; i < levels.Length; i++)
				{
					foreach (Renderer renderer in levels[i].renderers)
					{
						coarse.Add(renderer);
					}
				}
				foreach (Renderer renderer in levels.Length > 0 ? levels[0].renderers : Array.Empty<Renderer>())
				{
					coarse.Remove(renderer);
				}
			}
			// A model's own size is on its root: the prefab is stood by a place of its own.
			home = Matrix4x4.TRS(Vector3.zero, root.transform.localRotation, root.transform.localScale) * home;
			foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
			{
				if (coarse.Contains(renderer) || !renderer.enabled || renderer.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
				if (mesh != null)
				{
					Read(mesh, home * renderer.transform.localToWorldMatrix, renderer.sharedMaterials, parts, materials, notes);
				}
			}
			return parts;
		}

		private static void Read(Mesh mesh, Matrix4x4 at, Material[] worn, List<DungeonMeshPart> parts, List<Material> materials, List<string> notes)
		{
			Mesh source = null;
			try
			{
				// Read past the import settings: nobody should have to tick a box for this.
				using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mesh))
				{
					Mesh.MeshData from = data[0];
					int count = from.vertexCount;
					using var positions = new Unity.Collections.NativeArray<Vector3>(count, Unity.Collections.Allocator.Temp);
					from.GetVertices(positions);
					source = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
					source.SetVertices(positions);
					if (from.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal))
					{
						using var normals = new Unity.Collections.NativeArray<Vector3>(count, Unity.Collections.Allocator.Temp);
						from.GetNormals(normals);
						source.SetNormals(normals);
					}
					if (from.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
					{
						using var uv = new Unity.Collections.NativeArray<Vector2>(count, Unity.Collections.Allocator.Temp);
						from.GetUVs(0, uv);
						source.SetUVs(0, uv);
					}
					if (from.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent))
					{
						using var tangents = new Unity.Collections.NativeArray<Vector4>(count, Unity.Collections.Allocator.Temp);
						from.GetTangents(tangents);
						source.SetTangents(tangents);
					}
					source.subMeshCount = from.subMeshCount;
					for (int sub = 0; sub < from.subMeshCount; sub++)
					{
						UnityEngine.Rendering.SubMeshDescriptor of = from.GetSubMesh(sub);
						if (of.topology != MeshTopology.Triangles)
						{
							continue;
						}
						using var indices = new Unity.Collections.NativeArray<int>(from.lodCount > 1 ? (int)from.GetLod(sub, 0).indexCount : of.indexCount, Unity.Collections.Allocator.Temp);
						if (from.lodCount > 1)
						{
							from.GetIndices(indices, sub, 0);
						}
						else
						{
							from.GetIndices(indices, sub);
						}
						source.SetIndices(indices, MeshTopology.Triangles, sub, false);
					}
				}
				if (source.normals.Length == 0)
				{
					source.RecalculateNormals();
				}
				if (source.tangents.Length == 0 && source.uv.Length > 0)
				{
					source.RecalculateTangents();
				}
				Vector3[] p = source.vertices, n = source.normals;
				Vector4[] t = source.tangents;
				Vector2[] u = source.uv;
				bool mirrored = at.determinant < 0f;
				Matrix4x4 lit = at.inverse.transpose;
				for (int sub = 0; sub < source.subMeshCount; sub++)
				{
					int[] triangles = source.GetTriangles(sub);
					if (triangles.Length == 0)
					{
						continue;
					}
					Material material = worn.Length > 0 ? worn[Mathf.Min(sub, worn.Length - 1)] : null;
					if (material != null && material.IsKeywordEnabled("_ALPHATEST_ON"))
					{
						notes?.Add($"'{material.name}' is cut out of its picture (leaves, cloth with holes). Dungeons draw it whole.");
					}
					int into = materials.IndexOf(material);
					if (into < 0)
					{
						into = materials.Count;
						materials.Add(material);
						parts.Add(new DungeonMeshPart { Surface = DungeonSurface.Prop, Variant = OwnFrom + into });
					}
					DungeonMeshPart part = parts[into];
					var known = new Dictionary<int, int>();
					int V(int i)
					{
						if (known.TryGetValue(i, out int there))
						{
							return there;
						}
						known.Add(i, there = part.Positions.Count);
						Vector4 along = t.Length > i ? t[i] : new Vector4(1f, 0f, 0f, 1f);
						Vector3 way = at.MultiplyVector(along).normalized;
						Add(part, at.MultiplyPoint3x4(p[i]), lit.MultiplyVector(n[i]).normalized, new Vector4(way.x, way.y, way.z, mirrored ? -along.w : along.w), u.Length > i ? u[i] : Vector2.zero);
						return there;
					}
					for (int i = 0; i + 2 < triangles.Length; i += 3)
					{
						int a = V(triangles[i]), b = V(triangles[i + 1]), c = V(triangles[i + 2]);
						part.Triangles.Add(a);
						part.Triangles.Add(mirrored ? c : b);
						part.Triangles.Add(mirrored ? b : c);
					}
				}
			}
			finally
			{
				if (source != null)
				{
					UnityEngine.Object.DestroyImmediate(source);
				}
			}
		}

		private static int Add(DungeonMeshPart part, Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv)
		{
			part.Positions.Add(position);
			part.Normals.Add(normal);
			part.Tangents.Add(tangent);
			part.Uv.Add(uv);
			part.Light.Add(Color.black);
			part.LightFrom.Add(Vector3.zero);
			return part.Positions.Count - 1;
		}

		// ── Fitting it ────────────────────────────────────────────────

		/// <summary>How a slot's models are fitted when nobody says otherwise.</summary>
		public static SwapFit Usual(DungeonRole role)
		{
			switch (role)
			{
				case DungeonRole.Furnishing:
				case DungeonRole.Rubble:
				case DungeonRole.PillarBroken:
				case DungeonRole.WallDressing:
				case DungeonRole.FloorDressing:
				case DungeonRole.CeilingDressing:
				case DungeonRole.Seal:
				case DungeonRole.Lever:
				case DungeonRole.LockSign:
					return SwapFit.Keep;
				default:
					return SwapFit.Fill;
			}
		}

		/// <summary>The most triangles a slot's models are drawn with when nobody says otherwise: what stands a thousand times has to be lighter.</summary>
		public static int UsualMost(DungeonRole role) => role == DungeonRole.Furnishing ? 8000 : Usual(role) == SwapFit.Keep ? 3000 : 4000;

		private static bool Hangs(DungeonRole role) => role == DungeonRole.Ceiling || role == DungeonRole.BrokenCeiling || role == DungeonRole.Beam || role == DungeonRole.BeamBracket || role == DungeonRole.CeilingDressing;

		/// <summary>Where a model goes: from its own space into the piece's.</summary>
		public static Matrix4x4 PlaceOf(Place place, IReadOnlyList<DungeonMeshPart> model, MeshSwap swap)
		{
			Quaternion own = Quaternion.Euler(swap.Turns.x * 90f, swap.Turns.y * 90f, swap.Turns.z * 90f);
			Quaternion turn = own * Upright(place, model);
			Bounds from = BoundsOf(model, Matrix4x4.Rotate(turn)), to = place.Bounds;
			Vector3 had = from.size, want = to.size, scale = Vector3.one;
			float largest = Mathf.Max(want.x, Mathf.Max(want.y, want.z));
			bool IsThin(int i) => want[i] < largest * Thin;
			float even = float.MaxValue, mean = 0f;
			int counted = 0;
			for (int i = 0; i < 3; i++)
			{
				if (!IsThin(i) && had[i] > 1e-4f)
				{
					even = Mathf.Min(even, want[i] / had[i]);
					mean += want[i] / had[i];
					counted++;
				}
			}
			even = counted > 0 ? even : 1f;
			mean = counted > 0 ? mean / counted : 1f;
			if (swap.Fit != SwapFit.AsMade)
			{
				for (int i = 0; i < 3; i++)
				{
					float s = swap.Fit == SwapFit.Keep || had[i] < 1e-4f ? even : IsThin(i) ? mean : want[i] / had[i];
					// A wall's back is another room's front: it may stand out farther than the old one, but not through.
					scale[i] = IsThin(i) && swap.Fit == SwapFit.Fill ? Mathf.Min(s, (want[i] + Deeper) / Mathf.Max(had[i], 1e-4f)) : s;
				}
			}
			scale *= swap.Size > 0f ? swap.Size : 1f;
			Vector3 low = Vector3.Scale(from.min, scale), high = Vector3.Scale(from.max, scale), shift = Vector3.zero;
			for (int i = 0; i < 3; i++)
			{
				int side;
				if (Mathf.Abs(place.Faces[i]) > 0.35f && (IsThin(i) || i != 1))
				{
					// Seen from one side: that side stays where it was.
					side = place.Faces[i] > 0f ? 1 : -1;
				}
				else if (i == 1)
				{
					side = Hangs(place.Role) ? 1 : -1;
				}
				else
				{
					// What is fixed by one end is fixed by it still.
					float reach = Mathf.Max(want[i], 1e-3f);
					side = Mathf.Abs(to.min[i]) < reach * 0.08f && to.max[i] > reach * 0.5f ? -1 : Mathf.Abs(to.max[i]) < reach * 0.08f && to.min[i] < -reach * 0.5f ? 1 : 0;
				}
				shift[i] = side > 0 ? to.max[i] - high[i] : side < 0 ? to.min[i] - low[i] : (to.min[i] + to.max[i] - low[i] - high[i]) * 0.5f;
			}
			Vector3 away = Vector3.up;
			if (place.Faces.magnitude > 0.35f)
			{
				int axis = Mathf.Abs(place.Faces.x) > Mathf.Abs(place.Faces.y) ? Mathf.Abs(place.Faces.x) > Mathf.Abs(place.Faces.z) ? 0 : 2 : Mathf.Abs(place.Faces.y) > Mathf.Abs(place.Faces.z) ? 1 : 2;
				away = Vector3.zero;
				away[axis] = Mathf.Sign(place.Faces[axis]);
			}
			return Matrix4x4.Translate(shift + away * swap.Out) * Matrix4x4.Scale(scale) * Matrix4x4.Rotate(turn);
		}

		/// <summary>The turn that brings a model's proportions nearest the piece's: as it was made when that is about as good as any.</summary>
		private static Quaternion Upright(Place place, IReadOnlyList<DungeonMeshPart> model)
		{
			Vector3 size = BoundsOf(model).size, want = place.Bounds.size;
			float largest = Mathf.Max(want.x, Mathf.Max(want.y, want.z));
			float Off(Quaternion turn)
			{
				Vector3 had = turn * size;
				float least = float.MaxValue, most = 0f;
				for (int i = 0; i < 3; i++)
				{
					// What is thin only has to stay thin.
					float w = Mathf.Max(want[i], largest * Thin), h = Mathf.Max(Mathf.Abs(had[i]), Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * Thin);
					least = Mathf.Min(least, w / h);
					most = Mathf.Max(most, w / h);
				}
				return most / Mathf.Max(least, 1e-5f);
			}
			Quaternion best = Quaternion.identity;
			float off = Off(best);
			Quaternion quarter = Quaternion.Euler(0f, 90f, 0f);
			if (Off(quarter) * 1.15f < off)
			{
				best = quarter;
				off = Off(quarter);
			}
			// What stands free is as tall or as wide as it is: only what has to fill a wall or a floor can be told to lie wrong.
			bool flat = Mathf.Min(want.x, Mathf.Min(want.y, want.z)) < largest * Thin || place.Faces.magnitude > 0.35f;
			if (off > 2.5f && flat && !place.Furniture)
			{
				// Made lying down, or with another axis up.
				foreach (Quaternion tipped in new[] { Quaternion.Euler(-90f, 0f, 0f), quarter * Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), quarter * Quaternion.Euler(0f, 0f, 90f) })
				{
					if (Off(tipped) * 1.6f < off)
					{
						best = tipped;
						off = Off(tipped) * 1.4f;
					}
				}
			}
			float area = 0f;
			Vector3 faces = Vector3.zero;
			foreach (DungeonMeshPart part in model)
			{
				faces += Faces(part, Matrix4x4.Rotate(best), ref area);
			}
			faces /= Mathf.Max(area, 1e-6f);
			if (place.Faces.magnitude > 0.35f && faces.magnitude > 0.1f && Vector3.Dot(faces, place.Faces) < 0f)
			{
				// Open behind, and its back to the room.
				best = (Mathf.Abs(place.Faces.y) > 0.35f ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.Euler(0f, 180f, 0f)) * best;
			}
			return best;
		}

		/// <summary>The model as a piece in the old one's place: seen as the model, solid as the old piece.</summary>
		/// <param name="worn">What the model's own materials were; numbered from <see cref="OwnFrom"/> in the parts.</param>
		public static KitPiece Make(string name, Place place, MeshSwap swap, List<Material> worn, List<string> notes)
		{
			List<DungeonMeshPart> model = Read(swap.Model, worn, notes);
			if (model.TrueForAll(part => part.Triangles.Count == 0))
			{
				throw new InvalidOperationException($"'{swap.Model.name}' has no mesh to show.");
			}
			return Make(name, place, swap, model, notes);
		}

		public static KitPiece Make(string name, Place place, MeshSwap swap, List<DungeonMeshPart> model, List<string> notes)
		{
			Matrix4x4 at = PlaceOf(place, model, swap), lit = at.inverse.transpose;
			bool mirrored = at.determinant < 0f;
			var piece = new KitPiece { Name = name, Role = place.Role };
			foreach (DungeonMeshPart from in model)
			{
				if (from.Triangles.Count == 0)
				{
					continue;
				}
				var part = new DungeonMeshPart { Surface = from.Surface, Variant = from.Variant };
				for (int i = 0; i < from.Positions.Count; i++)
				{
					Vector4 t = from.Tangents[i];
					Vector3 along = at.MultiplyVector(t).normalized;
					Add(part, at.MultiplyPoint3x4(from.Positions[i]), lit.MultiplyVector(from.Normals[i]).normalized, new Vector4(along.x, along.y, along.z, mirrored ? -t.w : t.w), from.Uv[i]);
				}
				for (int i = 0; i < from.Triangles.Count; i += 3)
				{
					part.Triangles.Add(from.Triangles[i]);
					part.Triangles.Add(from.Triangles[mirrored ? i + 2 : i + 1]);
					part.Triangles.Add(from.Triangles[mirrored ? i + 1 : i + 2]);
				}
				piece.Parts.Add(part);
			}
			int had = piece.Triangles;
			if (swap.Most > 0 && had > swap.Most)
			{
				piece = Reduce(piece, swap.Most);
				notes?.Add($"It has {had:N0} triangles; it is drawn with {piece.Triangles:N0} near by.");
			}
			// What the old piece was drawn with from afar, a little more for a finer one.
			int far = Mathf.Max(24, Mathf.Min(Mathf.Max(place.FarTriangles * 3 / 2, piece.Triangles / 12), place.MostFar));
			if (piece.Triangles > far * 5 / 4)
			{
				piece.Far = Reduce(piece, far);
			}
			if (swap.Wear == SwapWear.Dungeon)
			{
				Lay(piece, place);
				if (piece.Far != piece)
				{
					Lay(piece.Far, place);
				}
			}
			return piece;
		}

		/// <summary>The same with no more than about so many triangles, as Unity's own mesh levels cut it down.</summary>
		private static KitPiece Reduce(KitPiece piece, int most)
		{
			Mesh mesh = KitPrefabs.MeshOf(piece.Parts);
			try
			{
				MeshLodUtility.GenerateMeshLods(mesh, -1);
				int level = 0, count = int.MaxValue;
				for (int i = 0; i < mesh.lodCount && count > most; i++)
				{
					int here = 0;
					for (int sub = 0; sub < mesh.subMeshCount; sub++)
					{
						here += (int)mesh.GetLod(sub, i).indexCount / 3;
					}
					if (here < count && here > 0)
					{
						count = here;
						level = i;
					}
				}
				var made = new KitPiece { Name = piece.Name, Role = piece.Role, Form = piece.Form, Shape = piece.Shape };
				for (int sub = 0, first = 0; sub < piece.Parts.Count; first += piece.Parts[sub++].Positions.Count)
				{
					DungeonMeshPart from = piece.Parts[sub];
					var part = new DungeonMeshPart { Surface = from.Surface, Variant = from.Variant };
					var known = new Dictionary<int, int>();
					foreach (int index in mesh.GetTriangles(sub, level, true))
					{
						if (!known.TryGetValue(index, out int there))
						{
							int i = index - first;
							known.Add(index, there = Add(part, from.Positions[i], from.Normals[i], from.Tangents[i], from.Uv[i]));
						}
						part.Triangles.Add(there);
					}
					if (part.Triangles.Count > 0)
					{
						made.Parts.Add(part);
					}
				}
				return made;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(mesh);
			}
		}

		/// <summary>Lays the dungeon's own surface on a model in metres, from the side each face looks to.</summary>
		private static void Lay(KitPiece piece, Place place)
		{
			var one = new DungeonMeshPart { Surface = place.Furniture ? DungeonSurface.Prop : place.Surface, Variant = place.Furniture ? OwnFrom : place.Variant };
			foreach (DungeonMeshPart from in piece.Parts)
			{
				var known = new Dictionary<(int, int), int>();
				for (int i = 0; i + 2 < from.Triangles.Count; i += 3)
				{
					Vector3 a = from.Positions[from.Triangles[i]], face = Vector3.Cross(from.Positions[from.Triangles[i + 1]] - a, from.Positions[from.Triangles[i + 2]] - a);
					float x = Mathf.Abs(face.x), y = Mathf.Abs(face.y), z = Mathf.Abs(face.z);
					int side = y >= x && y >= z ? face.y > 0f ? 0 : 1 : x >= z ? face.x > 0f ? 2 : 3 : face.z > 0f ? 4 : 5;
					// Along it to the right as it is looked at, and up it.
					Vector3 along = side < 2 ? Vector3.right : side == 2 ? Vector3.back : side == 3 ? Vector3.forward : side == 4 ? Vector3.right : Vector3.left;
					Vector3 up = side < 2 ? (side == 0 ? Vector3.forward : Vector3.back) : Vector3.up;
					for (int k = 0; k < 3; k++)
					{
						int v = from.Triangles[i + k];
						if (!known.TryGetValue((v, side), out int there))
						{
							Vector3 n = from.Normals[v], flat = (along - n * Vector3.Dot(along, n)).normalized;
							known.Add((v, side), there = Add(one, from.Positions[v], n, new Vector4(flat.x, flat.y, flat.z, Vector3.Dot(Vector3.Cross(n, flat), up) < 0f ? -1f : 1f),
								new Vector2(Vector3.Dot(from.Positions[v], along), Vector3.Dot(from.Positions[v], up))));
						}
						one.Triangles.Add(there);
					}
				}
			}
			piece.Parts.Clear();
			piece.Parts.Add(one);
		}
	}
}
#endif
