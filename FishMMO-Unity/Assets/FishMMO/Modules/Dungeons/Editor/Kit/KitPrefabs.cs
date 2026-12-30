#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.Modular;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Writes plain pieces as prefabs that every kit of their shape shares, and reads any prefab back into a plain piece for the checks.</summary>
	internal static class KitPrefabs
	{
		private const string NearName = "Near", FarName = "Far", SolidName = "Solid";

		/// <summary>Whether two pieces of a shelf go into the same folder, and so are loaded together.</summary>
		public static string FolderOf(string pieces, KitPiece piece) => $"{pieces}/{piece.Form} {piece.Shape}";

		/// <summary>
		/// Writes the pieces under <paramref name="folder"/>, over the ones that were there, and returns their prefabs; null when
		/// it was stopped. Nothing is written for a folder whose pieces are as they were.
		/// </summary>
		public static Dictionary<KitPiece, GameObject> Write(IReadOnlyList<KitPiece> pieces, string folder, KitFiles files, Func<DungeonSurface, int, Material> wear, Func<string, float, bool> progress = null)
		{
			var folders = new SortedDictionary<string, List<KitPiece>>(StringComparer.Ordinal);
			foreach (KitPiece piece in pieces)
			{
				string into = FolderOf(folder, piece);
				if (!folders.TryGetValue(into, out List<KitPiece> list))
				{
					folders.Add(into, list = new List<KitPiece>());
				}
				if (list.Exists(p => p.Name == piece.Name))
				{
					throw new InvalidOperationException($"Two pieces are called '{piece.Name}'.");
				}
				list.Add(piece);
			}
			var made = new Dictionary<KitPiece, GameObject>();
			int done = 0;
			foreach (KeyValuePair<string, List<KitPiece>> pair in folders)
			{
				string what = "pieces " + pair.Key.Substring(folder.Length + 1), print = Print(pair.Value);
				if (progress != null && !progress($"making the {what}", done++ / (float)folders.Count))
				{
					return null;
				}
				if (!files.Same(what, print) || pair.Value.Exists(p => AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(pair.Key, p)) == null))
				{
					Write(pair.Value, pair.Key, wear, files);
					files.Made(what, print);
				}
				else
				{
					// Somebody has put another mesh in its place since, or taken it out again.
					Write(pair.Value.FindAll(p => !SwapWriter.Same(files, DungeonSwaps.IdOf(PathOf(pair.Key, p)))), pair.Key, wear, files);
				}
				foreach (KitPiece piece in pair.Value)
				{
					GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(pair.Key, piece));
					if (prefab == null)
					{
						throw new InvalidOperationException($"{PathOf(pair.Key, piece)} could not be written. {string.Join(" ", files.Problems)}");
					}
					made[piece] = prefab;
				}
			}
			return made;
		}

		public static string PathOf(string folder, KitPiece piece) => $"{folder}/{piece.Name}.prefab";

		/// <summary>Writes some pieces of one folder, each with the mesh somebody put in its place if there is one.</summary>
		public static void Write(List<KitPiece> pieces, string folder, Func<DungeonSurface, int, Material> wear, KitFiles files)
		{
			var shown = new List<(KitPiece piece, IReadOnlyList<Material> own)>();
			// Their materials have to lie in the project before a prefab can name them.
			foreach (KitPiece piece in pieces)
			{
				string id = DungeonSwaps.IdOf(PathOf(folder, piece));
				shown.Add(SwapWriter.Shown(piece, DungeonSwaps.Of(id), files));
				SwapWriter.Made(files, id);
			}
			foreach ((KitPiece piece, IReadOnlyList<Material> own) in shown)
			{
				Write(piece, own, PathOf(folder, piece), folder, wear, files);
			}
			files.Flush();
		}

		/// <summary>Will write one piece with the next <see cref="KitFiles.Flush"/>, its meshes in a folder beside it.</summary>
		public static void Write(KitPiece piece, IReadOnlyList<Material> own, string path, string folder, Func<DungeonSurface, int, Material> wear, KitFiles files)
		{
			var root = new GameObject(piece.Name);
			files.Add(root, path);
			Fill(root, piece, (surface, variant) => own != null && surface == DungeonSurface.Prop && variant >= SwapShape.OwnFrom ? own[variant - SwapShape.OwnFrom] : wear(surface, variant), files, folder);
		}

		private static void Fill(GameObject root, KitPiece piece, Func<DungeonSurface, int, Material> wear, KitFiles files, string folder)
		{
			bool light = piece.Far != piece && piece.Far.Triangles < piece.Triangles;
			var levels = new List<Renderer>();
			for (int level = 0; level < (light ? 2 : 1); level++)
			{
				KitPiece shown = level == 0 ? piece : piece.Far;
				List<DungeonMeshPart> parts = shown.Parts.FindAll(p => p.Triangles.Count > 0);
				if (parts.Count == 0)
				{
					continue;
				}
				string name = level == 0 ? NearName : FarName;
				var child = new GameObject(name);
				child.transform.SetParent(root.transform, false);
				files.Add(MeshOf(parts), $"{folder}/Meshes/{piece.Name} {name}.asset", child.AddComponent<MeshFilter>());
				MeshRenderer renderer = child.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = parts.ConvertAll(p => wear(p.Surface, p.Variant)).ToArray();
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				levels.Add(renderer);
			}
			if (levels.Count > 1)
			{
				LODGroup group = root.AddComponent<LODGroup>();
				group.SetLODs(new[] { new LOD(0.2f, new[] { levels[0] }), new LOD(0f, new[] { levels[1] }) });
				group.RecalculateBounds();
			}
			foreach ((Vector3 low, Vector3 high) in piece.Boxes)
			{
				BoxCollider box = root.AddComponent<BoxCollider>();
				box.center = (low + high) * 0.5f;
				box.size = high - low;
			}
			if (piece.Shell.Triangles.Count > 0)
			{
				var shell = new Mesh();
				shell.SetVertices(piece.Shell.Positions);
				shell.SetTriangles(piece.Shell.Triangles, 0);
				shell.RecalculateBounds();
				var solid = new GameObject(SolidName);
				solid.transform.SetParent(root.transform, false);
				files.Add(shell, $"{folder}/Meshes/{piece.Name} {SolidName}.asset", solid.AddComponent<MeshCollider>());
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct KitPoint
		{
			internal Vector3 At;
			internal uint Normal, Tangent;
			internal ushort U, V;

			internal static readonly VertexAttributeDescriptor[] Layout =
			{
				new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
			};
		}

		private static uint Signed(float x, float y, float z, float w)
		{
			return Part(x) | Part(y) << 8 | Part(z) << 16 | Part(w) << 24;

			static uint Part(float v) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);
		}

		/// <summary>One mesh of some parts, a submesh each. Readable: buildings join them when they are loaded.</summary>
		public static Mesh MeshOf(IReadOnlyList<DungeonMeshPart> parts)
		{
			var positions = new List<Vector3>();
			var normals = new List<Vector3>();
			var tangents = new List<Vector4>();
			var uv = new List<Vector2>();
			var mesh = new Mesh { subMeshCount = parts.Count };
			foreach (DungeonMeshPart part in parts)
			{
				positions.AddRange(part.Positions);
				normals.AddRange(part.Normals);
				tangents.AddRange(part.Tangents);
				uv.AddRange(part.Uv);
			}
			// 24 bytes a point: a kit has hundreds of pieces, and each is there twice, to be drawn and to be read.
			var points = new KitPoint[positions.Count];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = new KitPoint
				{
					At = positions[i],
					Normal = Signed(normals[i].x, normals[i].y, normals[i].z, 0f),
					Tangent = Signed(tangents[i].x, tangents[i].y, tangents[i].z, tangents[i].w),
					U = Mathf.FloatToHalf(uv[i].x),
					V = Mathf.FloatToHalf(uv[i].y),
				};
			}
			mesh.indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
			mesh.SetVertexBufferParams(points.Length, KitPoint.Layout);
			mesh.SetVertexBufferData(points, 0, 0, points.Length);
			int first = 0;
			for (int i = 0; i < parts.Count; i++)
			{
				mesh.SetTriangles(parts[i].Triangles, i, false, first);
				first += parts[i].Positions.Count;
			}
			mesh.RecalculateBounds();
			return mesh;
		}

		/// <summary>A number for everything about some pieces, to know whether they have changed.</summary>
		private static string Print(List<KitPiece> pieces)
		{
			var hash = new Hash128();
			// How they are written: raise it with the code above.
			hash.Append(3);
			void Shape(KitPiece piece)
			{
				foreach (DungeonMeshPart part in piece.Parts)
				{
					hash.Append((int)part.Surface * 10000 + part.Variant);
					foreach (Vector3 p in part.Positions)
					{
						hash.Append(p.x);
						hash.Append(p.y);
						hash.Append(p.z);
					}
					foreach (Vector3 n in part.Normals)
					{
						hash.Append(n.x + n.y * 3f + n.z * 7f);
					}
					foreach (Vector2 t in part.Uv)
					{
						hash.Append(t.x);
						hash.Append(t.y);
					}
					foreach (int i in part.Triangles)
					{
						hash.Append(i);
					}
				}
			}
			foreach (KitPiece piece in pieces)
			{
				hash.Append(piece.Name);
				Shape(piece);
				if (piece.Far != piece)
				{
					Shape(piece.Far);
				}
				foreach ((Vector3 low, Vector3 high) in piece.Boxes)
				{
					hash.Append(low.x + low.y * 3f + low.z * 7f);
					hash.Append(high.x + high.y * 3f + high.z * 7f);
				}
				foreach (Vector3 p in piece.Shell.Positions)
				{
					hash.Append(p.x + p.y * 3f + p.z * 7f);
				}
			}
			return hash.ToString();
		}

		// ── Reading back ──────────────────────────────────────────────

		/// <summary>
		/// A prefab as a plain piece, whoever made it. What the game could not build from goes in <paramref name="problems"/>.
		/// </summary>
		/// <param name="surface">The number of the surface a material paints (<see cref="DungeonKit"/>), or -1.</param>
		public static KitPiece Read(GameObject prefab, DungeonRole role, SpaceForm form, Func<Material, int> surface, List<string> problems)
		{
			foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(true))
			{
				if (!(collider is BoxCollider) && !(collider is MeshCollider) && !collider.isTrigger)
				{
					problems.Add($"Its {ObjectNames.NicifyVariableName(collider.GetType().Name).ToLowerInvariant()} on '{collider.name}' stops nobody here: use box colliders, or a mesh collider.");
				}
				else if (collider is MeshCollider shell && shell.sharedMesh != null && !shell.sharedMesh.isReadable)
				{
					problems.Add($"The mesh '{shell.sharedMesh.name}' of its collider cannot be read: turn on Read/Write in the model's import settings.");
				}
			}
			var levels = new List<KitPiece>();
			// Read afresh: it may have been edited a moment ago.
			ModularPrefab.Forget();
			ModularPrefab parts;
			bool logged = Debug.unityLogger.logEnabled;
			try
			{
				// What it would complain of is said above, in the answer.
				Debug.unityLogger.logEnabled = false;
				parts = ModularPrefab.Of(prefab);
				for (int level = 0; level < parts.Levels.Count; level++)
				{
					levels.Add(Read(prefab.name, role, form, parts, level, surface, level == 0 ? problems : null));
				}
			}
			finally
			{
				Debug.unityLogger.logEnabled = logged;
			}
			for (int i = 1; i < levels.Count; i++)
			{
				levels[0].Far = levels[i];
			}
			return levels[0];
		}

		private static KitPiece Read(string name, DungeonRole role, SpaceForm form, ModularPrefab prefab, int level, Func<Material, int> surface, List<string> problems)
		{
			var piece = new KitPiece { Role = role, Form = form, Name = name };
			foreach (ModularPrefab.Look look in prefab.Levels[level])
			{
				ModularPrefab.Faces faces = ModularPrefab.Of(look.Mesh);
				if (faces == null)
				{
					problems?.Add($"The mesh '{look.Mesh.name}' cannot be read: turn on Read/Write in the model's import settings.");
					continue;
				}
				for (int sub = 0; sub < faces.Triangles.Length; sub++)
				{
					Material material = look.Materials.Length > 0 ? look.Materials[Mathf.Min(sub, look.Materials.Length - 1)] : null;
					if (material == null)
					{
						problems?.Add($"A part of '{look.Mesh.name}' has no material.");
					}
					int number = material != null ? surface(material) : -1;
					DungeonMeshPart part = number >= DungeonKit.SignSurface ? piece.Part(DungeonSurface.Sign, number - DungeonKit.SignSurface)
						: number >= DungeonKit.FurnitureSurface || number < 0 ? piece.Part(DungeonSurface.Prop, Mathf.Max(0, number)) : piece.Part((DungeonSurface)number);
					int first = part.Positions.Count;
					Matrix4x4 at = look.Place, turn = at.inverse.transpose;
					for (int i = 0; i < faces.Positions.Length; i++)
					{
						part.Positions.Add(at.MultiplyPoint3x4(faces.Positions[i]));
						part.Normals.Add(faces.Normals.Length > i ? turn.MultiplyVector(faces.Normals[i]).normalized : Vector3.up);
						Vector4 t = faces.Tangents.Length > i ? faces.Tangents[i] : new Vector4(1f, 0f, 0f, 1f);
						Vector3 along = at.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
						part.Tangents.Add(new Vector4(along.x, along.y, along.z, t.w));
						part.Uv.Add(faces.Uv.Length > i ? faces.Uv[i] : Vector2.zero);
						part.Light.Add(Color.black);
						part.LightFrom.Add(Vector3.zero);
					}
					bool mirrored = at.determinant < 0f;
					int[] triangles = faces.Triangles[sub];
					for (int i = 0; i < triangles.Length; i += 3)
					{
						part.Triangles.Add(first + triangles[i]);
						part.Triangles.Add(first + triangles[mirrored ? i + 2 : i + 1]);
						part.Triangles.Add(first + triangles[mirrored ? i + 1 : i + 2]);
					}
				}
			}
			foreach (ModularPrefab.Box box in prefab.Boxes)
			{
				Vector3 x = box.Place.MultiplyVector(Vector3.right * box.Size.x), y = box.Place.MultiplyVector(Vector3.up * box.Size.y), z = box.Place.MultiplyVector(Vector3.forward * box.Size.z), centre = box.Place.MultiplyPoint3x4(box.Centre);
				if (Straight(x) && Straight(y) && Straight(z))
				{
					Vector3 half = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 0.5f;
					piece.Boxes.Add((centre - half, centre + half));
					continue;
				}
				foreach (Vector3[] face in new[] { new[] { x, y, z }, new[] { y, z, x }, new[] { z, x, y } })
				{
					for (int s = -1; s <= 1; s += 2)
					{
						Vector3 middle = centre + face[0] * (0.5f * s), u = face[1] * 0.5f, v = face[2] * 0.5f;
						piece.Shell.Quad(middle - u - v, middle + u - v, middle + u + v, middle - u + v, face[0] * s);
					}
				}
			}
			foreach (ModularPrefab.Shell shell in prefab.Shells)
			{
				ModularPrefab.Faces faces = ModularPrefab.Of(shell.Mesh);
				if (faces == null)
				{
					continue;
				}
				int first = piece.Shell.Positions.Count;
				foreach (Vector3 p in faces.Positions)
				{
					piece.Shell.Positions.Add(shell.Place.MultiplyPoint3x4(p));
				}
				foreach (int[] triangles in faces.Triangles)
				{
					foreach (int index in triangles)
					{
						piece.Shell.Triangles.Add(first + index);
					}
				}
			}
			return piece;
		}

		private static bool Straight(Vector3 v)
		{
			float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z), slack = (x + y + z) * 1e-4f + 1e-6f;
			return (x < slack ? 1 : 0) + (y < slack ? 1 : 0) + (z < slack ? 1 : 0) >= 2;
		}
	}
}
#endif
