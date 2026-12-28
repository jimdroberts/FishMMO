#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Stands a dungeon's outside in its scene: the rock it is cut into and the rims of its open ground
	/// (<see cref="DungeonCrag"/>), made here once and saved beside the scene. In the stone and the ground of the biome it is
	/// in, and round open ground in those of that ground's kit.
	/// </summary>
	/// <remarks>
	/// A root of its own beside the building, which hides what is under it room by room. Only seen: a client-only object with
	/// no colliders. All its materials read one small set of texture arrays, made of just the looks it wears. Like the
	/// building it is made in the grid's metres and stood in the world at the dungeon's scale; its textures keep their real size.
	/// </remarks>
	public static class DungeonOutside
	{
		public const string RootName = "Dungeon Outside";
		/// <summary>The unseen walls on the rims of open ground.</summary>
		public const string FencesName = "Rims";

		/// <summary>The side of a slice of the outside's texture arrays: a rock's own; the grounds' are twice that and seen from farther off.</summary>
		private const int TextureSize = 512;
		/// <summary>How many metres of the outside a stone's texture covers at least: at a wall's own scale it would show its repeat across a cliff.</summary>
		private const float RockMetres = 5f;
		/// <summary>How far off the first and the second level of detail give way to the next, metres.</summary>
		private const float NearMetres = 90f, MiddleMetres = 240f;
		private const string MaterialFolder = "Assets/Prefabs/Shared/Biomes/Generated/Materials/";

		private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor"), Tiling = Shader.PropertyToID("_DungeonTiling"),
			Smoothness = Shader.PropertyToID("_Smoothness"), Bump = Shader.PropertyToID("_BumpScale");

		// ── What it is made of ───────────────────────────────────────

		/// <summary>One look: three pictures, each a file or a slice of a flipbook, and how they are laid on.</summary>
		private sealed class Look
		{
			public readonly (string path, int slice)[] Maps = { (null, 0), (null, 0), (null, 0) };
			public Color Tint = Color.white;
			public float Metres = 4f, Gloss = 1f, Bumps = 1f;

			/// <summary>Two looks of one print are one material.</summary>
			public string Print => $"{Maps[0]} {Maps[1]} {Maps[2]} {ColorUtility.ToHtmlStringRGB(Tint)} {Metres:0.###} {Gloss:0.###} {Bumps:0.###}";
			public string Pictures => $"{Maps[0]} {Maps[1]} {Maps[2]}";
		}

		/// <summary>What a kit's ground and cliffs are made of, or null for a kit that is no recipe's.</summary>
		private static Look LookOf(KitRecipe recipe, DungeonSurface surface)
		{
			int at = recipe != null ? recipe.Surfaces.FindIndex(s => s.Surface == surface) : -1;
			if (at < 0)
			{
				return null;
			}
			KitSurface worn = recipe.Surfaces[at];
			Look look = Read(worn.Look);
			if (look == null)
			{
				return null;
			}
			look.Tint *= worn.Tint;
			look.Gloss *= worn.Shine > 0f ? worn.Shine : 1f;
			look.Metres = worn.Metres > 0f ? worn.Metres : look.Metres;
			return look;
		}

		/// <summary>A look by the name kits give it: a generated material, or the asset path of a material or a terrain layer. Null when there is none.</summary>
		private static Look Read(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			if (name.EndsWith(".terrainlayer", StringComparison.OrdinalIgnoreCase))
			{
				return Read(AssetDatabase.LoadAssetAtPath<TerrainLayer>(name));
			}
			bool path = name.IndexOf('/') >= 0;
			var material = AssetDatabase.LoadAssetAtPath<Material>(path ? name : MaterialFolder + name + ".mat");
			if (material == null)
			{
				return null;
			}
			var look = new Look
			{
				Tint = material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Color.white,
				Gloss = material.HasProperty(Smoothness) ? material.GetFloat(Smoothness) : 1f,
				Bumps = material.HasProperty(Bump) ? material.GetFloat(Bump) : 1f,
			};
			look.Tint.a = 1f;
			// The structure kit's materials are laid on in metres, the rocks' by RockMeshes.TextureMetres.
			float scale = Mathf.Max(0.01f, material.HasProperty(BaseMap) ? material.GetTextureScale(BaseMap).x : 1f);
			look.Metres = (Path.GetFileName(name).StartsWith("Structure_", StringComparison.Ordinal) ? 1f : RockMeshes.TextureMetres) / scale;
			bool arrays = material.IsKeywordEnabled(ProceduralArtLookArrays.Keyword);
			Vector4 slices = arrays ? material.GetVector(ProceduralArtLookArrays.SlicesProperty) : Vector4.zero;
			for (int slot = 0; slot < look.Maps.Length; slot++)
			{
				string property = arrays ? ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.KindOfSlot(slot)) : ProceduralArtLookArrays.Slots[slot];
				Texture map = material.HasProperty(property) ? material.GetTexture(property) : null;
				int slice = arrays ? Mathf.RoundToInt(slices[slot]) : 0;
				look.Maps[slot] = map != null && slice >= 0 ? (AssetDatabase.GetAssetPath(map), slice) : (null, 0);
			}
			return look;
		}

		private static Look Read(TerrainLayer layer)
		{
			if (layer == null || layer.diffuseTexture == null)
			{
				return null;
			}
			var look = new Look { Metres = Mathf.Max(0.5f, layer.tileSize.x), Bumps = layer.normalScale, Gloss = layer.maskMapTexture != null ? 1f : 0.5f };
			look.Maps[0] = (AssetDatabase.GetAssetPath(layer.diffuseTexture), 0);
			look.Maps[1] = (AssetDatabase.GetAssetPath(layer.normalMapTexture), 0);
			look.Maps[2] = (AssetDatabase.GetAssetPath(layer.maskMapTexture), 0);
			return look;
		}

		/// <summary>The ground of a biome as its terrain lays it.</summary>
		private static Look GroundOf(BiomeTemplate biome)
		{
			TerrainLayer layer = biome != null ? BiomeTerrainLayers.Resolve(biome.MainTextureLayer) : null;
			return Read(layer != null ? layer : BiomeTerrainLayers.Placeholder(biome));
		}

		/// <summary>The stone the biome's cliffs are of at that place.</summary>
		private static Look RockOf(DungeonDesign design, BiomeTemplate biome)
		{
			string type = design.Body != null ? PointOfInterestRock.At(DungeonLand.Ground(design), biome, Vector3.zero) : BiomeTemplateArt.OwnRock(biome);
			return Read(CliffRocks.MaterialName(type)) ?? Read(CliffRocks.MaterialName(BiomeTemplateArt.OwnRock(null)));
		}

		// ── Building it ──────────────────────────────────────────────

		/// <summary>
		/// Builds the outside of a dungeon into its scene and saves its meshes, materials and textures in
		/// <paramref name="folder"/>. Null for a dungeon nobody can see out of.
		/// </summary>
		/// <param name="kits">The kits' addresses as the plan counts them.</param>
		/// <param name="ground">The ground round it in world metres, or null when there is no land.</param>
		public static GameObject Build(Scene scene, DungeonDesign design, DungeonOutlook outlook, BiomeTemplate biome, IReadOnlyList<string> kits, Func<float, float, float> ground,
			string folder, List<string> wrote, List<string> notes)
		{
			Vector3 origin = outlook.Origin;
			float scale = outlook.Scale;
			List<DungeonCrag.Part> parts = DungeonCrag.Build(outlook.Plan, ground == null ? null : (x, z) => (ground(x * scale + origin.x, z * scale + origin.z) - origin.y) / scale, outlook.GateShape);
			if (parts.Count == 0)
			{
				return null;
			}
			var made = new SortedSet<int>();
			foreach (DungeonCrag.Part part in parts)
			{
				made.UnionWith(part.Triangles.Keys);
			}
			Dictionary<int, Material> materials = Materials(made, design, biome, kits, scale, folder, wrote, notes);

			var root = new GameObject(RootName);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.transform.position = origin;
			root.transform.localScale = Vector3.one * scale;
			root.AddComponent<ClientOnlyObject>();
			string path = $"{folder}/{RootName}.asset";
			Object holder = null;
			var pieces = new SortedDictionary<int, SortedDictionary<int, DungeonCrag.Part>>();
			foreach (DungeonCrag.Part part in parts)
			{
				if (!pieces.TryGetValue(part.Key, out SortedDictionary<int, DungeonCrag.Part> levels))
				{
					pieces.Add(part.Key, levels = new SortedDictionary<int, DungeonCrag.Part>());
				}
				levels.Add(part.Level, part);
			}
			var triangles = new int[DungeonCrag.Levels];
			foreach (KeyValuePair<int, SortedDictionary<int, DungeonCrag.Part>> piece in pieces)
			{
				var host = new GameObject($"Rock {piece.Key}");
				host.transform.SetParent(root.transform, false);
				var renderers = new Renderer[DungeonCrag.Levels];
				foreach (KeyValuePair<int, DungeonCrag.Part> level in piece.Value)
				{
					Mesh mesh = MeshOf(level.Value, materials, $"Rock {piece.Key} level {level.Key}", out Material[] worn);
					DungeonAssembler.Save(mesh, ref holder, path, wrote);
					triangles[level.Key] += (int)(Indices(mesh) / 3);
					MeshRenderer renderer = DungeonAssembler.Drawn($"Level {level.Key}", host.transform, mesh, worn).GetComponent<MeshRenderer>();
					// Open below and behind: the sun must not come in from where there is no face.
					renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
					renderers[level.Key] = renderer;
				}
				Grade(host, renderers, scale);
			}
			notes?.Add($"Outside: {pieces.Count} piece(s) of rock and ground in {new HashSet<Material>(materials.Values).Count} material(s), {triangles[0]:N0} triangles near, {triangles[1]:N0} farther off, {triangles[2]:N0} far.");
			return root;
		}

		private static long Indices(Mesh mesh)
		{
			long all = 0;
			for (int i = 0; i < mesh.subMeshCount; i++)
			{
				all += mesh.GetIndexCount(i);
			}
			return all;
		}

		/// <summary>Gives a piece its levels of detail. It is never left out for being small: behind it there is only the dungeon.</summary>
		private static void Grade(GameObject host, Renderer[] renderers, float scale)
		{
			LODGroup group = host.AddComponent<LODGroup>();
			var levels = new LOD[renderers.Length];
			Renderer last = null;
			foreach (Renderer renderer in renderers)
			{
				last = last != null ? last : renderer;
			}
			for (int i = 0; i < renderers.Length; i++)
			{
				// A sliver a coarse level has nothing of is drawn as the finer one has it.
				last = renderers[i] != null ? renderers[i] : last;
				levels[i] = new LOD(0f, new[] { last });
			}
			levels[0].screenRelativeTransitionHeight = 0.9f;
			levels[1].screenRelativeTransitionHeight = 0.5f;
			group.SetLODs(levels);
			group.RecalculateBounds();
			// How much of a picture 60 degrees high the piece fills at those distances.
			float near = Mathf.Min(0.95f, group.size * scale / (NearMetres * 1.1547f));
			levels[0].screenRelativeTransitionHeight = near;
			levels[1].screenRelativeTransitionHeight = Mathf.Min(near * 0.8f, group.size * scale / (MiddleMetres * 1.1547f));
			group.SetLODs(levels);
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct Vertex
		{
			public Vector3 Position;
			public uint Normal, Tangent;
			public Vector2 Uv;
		}

		/// <summary>A part as a mesh with a submesh for each material it wears, however many looks share it.</summary>
		private static Mesh MeshOf(DungeonCrag.Part part, Dictionary<int, Material> materials, string name, out Material[] worn)
		{
			var order = new List<Material>();
			var sets = new List<List<int>>();
			foreach (KeyValuePair<int, List<int>> set in part.Triangles)
			{
				int at = order.IndexOf(materials[set.Key]);
				if (at < 0)
				{
					at = order.Count;
					order.Add(materials[set.Key]);
					sets.Add(new List<int>());
				}
				sets[at].AddRange(set.Value);
			}
			var data = new Vertex[part.Points.Count];
			for (int i = 0; i < data.Length; i++)
			{
				Vector3 n = part.Normals[i];
				Vector4 t = part.Tangents[i];
				data[i] = new Vertex { Position = part.Points[i], Normal = Signed(n.x, n.y, n.z, 0f), Tangent = Signed(t.x, t.y, t.z, t.w), Uv = part.Uv[i] };
			}
			var mesh = new Mesh { name = name, indexFormat = data.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			mesh.SetVertexBufferParams(data.Length,
				new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
			mesh.SetVertexBufferData(data, 0, 0, data.Length);
			mesh.subMeshCount = sets.Count;
			for (int i = 0; i < sets.Count; i++)
			{
				mesh.SetTriangles(sets[i], i, false);
			}
			mesh.RecalculateBounds();
			mesh.Optimize();
			mesh.UploadMeshData(false);
			worn = order.ToArray();
			return mesh;
		}

		private static uint Signed(float x, float y, float z, float w)
		{
			return Byte(x) | Byte(y) << 8 | Byte(z) << 16 | Byte(w) << 24;

			static uint Byte(float value) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 127f);
		}

		// ── Its materials ────────────────────────────────────────────

		private static Dictionary<int, Material> Materials(SortedSet<int> made, DungeonDesign design, BiomeTemplate biome, IReadOnlyList<string> kits, float scale, string folder, List<string> wrote, List<string> notes)
		{
			Shader shader = Shader.Find(DungeonMaterials.ShaderName);
			if (shader == null)
			{
				throw new InvalidOperationException($"The shader '{DungeonMaterials.ShaderName}' is missing or does not compile.");
			}
			var looks = new SortedDictionary<int, Look>();
			foreach (int of in made)
			{
				bool rock = of == DungeonCrag.LandRock || of >= DungeonCrag.KitRock && of < DungeonCrag.KitGround;
				Look look = null;
				if (of >= DungeonCrag.KitRock)
				{
					int kit = of - (rock ? DungeonCrag.KitRock : DungeonCrag.KitGround);
					// Its cliffs are its walls.
					look = LookOf(kit < kits.Count ? DungeonKitBook.Recipe(kits[kit]) : null, rock ? DungeonSurface.Wall : DungeonSurface.Floor);
				}
				look ??= rock ? RockOf(design, biome) : GroundOf(biome);
				if (look == null)
				{
					notes?.Add($"The outside has no picture for its {(rock ? "rock" : "ground")} (generate the biome art); it is left plain.");
					look = new Look { Tint = rock ? new Color(0.45f, 0.42f, 0.38f) : new Color(0.36f, 0.38f, 0.27f) };
				}
				if (rock)
				{
					look.Metres = Mathf.Max(look.Metres, RockMetres);
				}
				looks.Add(of, look);
			}

			var pictures = new List<Look>();
			var slices = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (Look look in looks.Values)
			{
				if (!slices.ContainsKey(look.Pictures))
				{
					slices.Add(look.Pictures, pictures.Count);
					pictures.Add(look);
				}
			}
			var arrays = new Texture2DArray[3];
			foreach (ProceduralArtLookArrays.Kind kind in ProceduralArtLookArrays.Kinds)
			{
				arrays[(int)kind] = WriteArray(pictures, kind, folder, wrote, notes);
			}

			var byPrint = new Dictionary<string, Material>(StringComparer.Ordinal);
			var materials = new Dictionary<int, Material>();
			foreach (KeyValuePair<int, Look> pair in looks)
			{
				Look look = pair.Value;
				if (!byPrint.TryGetValue(look.Print, out Material material))
				{
					string name = pair.Key == DungeonCrag.LandRock ? "Rock" : pair.Key == DungeonCrag.LandGround ? "Ground"
						: pair.Key < DungeonCrag.KitGround ? $"Cliff {pair.Key - DungeonCrag.KitRock}" : $"Rim {pair.Key - DungeonCrag.KitGround}";
					material = new Material(shader) { name = $"{RootName} {name}" };
					// Named as every look array material's is, or whatever looks for those would pass it by.
					material.EnableKeyword(ProceduralArtLookArrays.Keyword);
					foreach (ProceduralArtLookArrays.Kind kind in ProceduralArtLookArrays.Kinds)
					{
						material.SetTexture(ProceduralArtLookArrays.ArrayProperty(kind), arrays[(int)kind]);
					}
					int slice = slices[look.Pictures];
					material.SetVector(ProceduralArtLookArrays.SlicesProperty, new Vector4(slice, slice, slice, slice));
					material.SetFloat(ProceduralArtLookArrays.EmissionSliceProperty, -1f);
					material.SetColor(BaseColor, look.Tint);
					material.SetFloat(Smoothness, look.Gloss);
					material.SetFloat(Bump, look.Bumps);
					// Its texture coordinates are metres of the grid, the same in every piece. Taken from the place in the world
					// along the tangent instead, they would swirl wherever the rock is round. A stone is as large in the world
					// round a large dungeon as round a small one, and as sharp.
					float repeats = scale / look.Metres;
					material.SetVector(Tiling, new Vector4(repeats, repeats, 0f, 0f));
					string path = $"{folder}/{material.name}.mat";
					AssetDatabase.CreateAsset(material, path);
					wrote?.Add(path);
					byPrint.Add(look.Print, material);
				}
				materials.Add(pair.Key, material);
			}
			return materials;
		}

		/// <summary>
		/// Packs the looks' pictures of one kind into a texture array, a slice each, and imports it as the rocks' own array is.
		/// Null, and a note, when the biome art has not been generated.
		/// </summary>
		private static Texture2DArray WriteArray(List<Look> looks, ProceduralArtLookArrays.Kind kind, string folder, List<string> wrote, List<string> notes)
		{
			var like = AssetImporter.GetAtPath(ProceduralArtLookArrays.ArrayPath(ProceduralArtLookArrays.RockSetName, kind, 0)) as TextureImporter;
			if (like == null || !ProceduralArtLookArrays.Grid(looks.Count, TextureSize, out int columns, out int rows))
			{
				notes?.Add($"The outside has no {kind.ToString().ToLowerInvariant()} pictures: generate the biome art.");
				return null;
			}
			var packed = new Texture2D(columns * TextureSize, rows * TextureSize, TextureFormat.RGBA32, false, true);
			var read = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
			try
			{
				packed.SetPixels32(new Color32[packed.width * packed.height]);
				for (int i = 0; i < looks.Count; i++)
				{
					Color32[] cell = Cell(looks[i].Maps[(int)kind], kind, read, notes);
					packed.SetPixels32(i % columns * TextureSize, packed.height - (i / columns + 1) * TextureSize, TextureSize, TextureSize, cell);
				}
				string path = $"{folder}/{SceneLookArrayBaker.CompactPrefix}{RootName} {kind}.png";
				File.WriteAllBytes(path, packed.EncodeToPNG());
				Texture2DArray array = SceneLookArrayBaker.Import(path, like, columns, rows);
				wrote?.Add(path);
				return array != null ? array : throw new InvalidOperationException("Could not import " + path);
			}
			finally
			{
				Object.DestroyImmediate(packed);
				foreach (Texture2D texture in read.Values)
				{
					Object.DestroyImmediate(texture);
				}
			}
		}

		/// <summary>One picture at the arrays' size, read from its file so that nothing the import did to it is done twice.</summary>
		private static Color32[] Cell((string path, int slice) map, ProceduralArtLookArrays.Kind kind, Dictionary<string, Texture2D> read, List<string> notes)
		{
			var cell = new Color32[TextureSize * TextureSize];
			// A flat face, rough and unshaded, where a look has no such picture.
			var none = kind == ProceduralArtLookArrays.Kind.Normal ? new Color32(128, 128, 255, 255) : kind == ProceduralArtLookArrays.Kind.Mask ? new Color32(0, 255, 128, 40) : new Color32(255, 255, 255, 40);
			Texture2D source = null;
			if (!string.IsNullOrEmpty(map.path) && !read.TryGetValue(map.path, out source))
			{
				source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Repeat };
				bool picture = File.Exists(map.path) && (map.path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || map.path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
				if (!picture || !source.LoadImage(File.ReadAllBytes(map.path)))
				{
					notes?.Add($"The outside leaves out '{map.path}': only .png and .jpg pictures can be packed.");
					Object.DestroyImmediate(source);
					source = null;
				}
				read.Add(map.path, source);
			}
			if (source == null)
			{
				Array.Fill(cell, none);
				return cell;
			}
			int across = 1, down = 1;
			if (AssetImporter.GetAtPath(map.path) is TextureImporter importer)
			{
				var settings = new TextureImporterSettings();
				importer.ReadTextureSettings(settings);
				if (settings.textureShape == TextureImporterShape.Texture2DArray)
				{
					across = Mathf.Max(1, settings.flipbookColumns);
					down = Mathf.Max(1, settings.flipbookRows);
				}
			}
			int wide = source.width / across, high = source.height / down;
			Color32[] from = source.GetPixels32();
			int left = map.slice % across * wide, bottom = source.height - (map.slice / across + 1) * high;
			for (int y = 0; y < TextureSize; y++)
			{
				int y0 = y * high / TextureSize, y1 = Mathf.Max(y0 + 1, (y + 1) * high / TextureSize);
				for (int x = 0; x < TextureSize; x++)
				{
					int x0 = x * wide / TextureSize, x1 = Mathf.Max(x0 + 1, (x + 1) * wide / TextureSize);
					int r = 0, g = 0, b = 0, a = 0, n = (x1 - x0) * (y1 - y0);
					for (int v = y0; v < y1; v++)
					{
						for (int u = x0; u < x1; u++)
						{
							Color32 c = from[(bottom + v) * source.width + left + u];
							r += c.r;
							g += c.g;
							b += c.b;
							a += c.a;
						}
					}
					cell[y * TextureSize + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
				}
			}
			return cell;
		}

		// ── Round open ground ────────────────────────────────────────

		/// <summary>
		/// Stands the unseen walls on the rims of open ground, up to <paramref name="topY"/> in the world. Once the NavMesh is
		/// baked: nobody walks there, and they need not be looked at.
		/// </summary>
		public static GameObject AddFences(Scene scene, DungeonOutlook outlook, float topY)
		{
			List<Bounds> fences = DungeonCrag.Fences(outlook.Plan, (topY - outlook.Origin.y) / outlook.Scale);
			if (fences.Count == 0)
			{
				return null;
			}
			int layer = Mathf.Max(0, LayerMask.NameToLayer("Ground"));
			var root = new GameObject(FencesName) { layer = layer };
			SceneManager.MoveGameObjectToScene(root, scene);
			root.transform.position = outlook.Origin;
			root.transform.localScale = Vector3.one * outlook.Scale;
			foreach (Bounds fence in fences)
			{
				BoxCollider box = root.AddComponent<BoxCollider>();
				box.center = fence.center;
				box.size = fence.size;
			}
			return root;
		}

		/// <summary>
		/// Writes where the dungeon keeps the rain off, for a dungeon with open ground, whose weather is the land's. Null for
		/// one that is indoors from end to end, which has no weather.
		/// </summary>
		public static SceneShelterMap WriteShelter(DungeonOutlook outlook, string path, List<string> wrote)
		{
			DungeonPlan plan = outlook.Plan;
			if (!HasOpenGround(plan))
			{
				return null;
			}
			(int[] keys, ushort[] heights) = Shelter(outlook);
			var map = AssetDatabase.LoadAssetAtPath<SceneShelterMap>(path);
			if (map == null)
			{
				map = ScriptableObject.CreateInstance<SceneShelterMap>();
				AssetDatabase.CreateAsset(map, path);
				wrote?.Add(path);
			}
			map.Set(keys, heights);
			EditorUtility.SetDirty(map);
			return map;
		}

		public static bool HasOpenGround(DungeonPlan plan) => plan.Spaces.Exists(s => s.Form == SpaceForm.Open);

		/// <summary>The roofs over every metre of the dungeon, as <see cref="SceneShelterMap.Set"/> takes them.</summary>
		internal static (int[] keys, ushort[] heights) Shelter(DungeonOutlook outlook)
		{
			DungeonPlan plan = outlook.Plan;
			const int n = SceneShelterMap.ChunkCells;
			var chunks = new SortedDictionary<int, ushort[]>();
			Bounds area = outlook.Bounds;
			for (int z = Mathf.FloorToInt(area.min.z); z < area.max.z; z++)
			{
				for (int x = Mathf.FloorToInt(area.min.x); x < area.max.x; x++)
				{
					float wx = x + 0.5f, wz = z + 0.5f;
					Vector2Int c = outlook.ColumnAt(wx, wz);
					float roof = c.x < 0 || c.y < 0 || c.x >= plan.SizeX || c.y >= plan.SizeZ ? float.NaN : DungeonCrag.RoofOver(plan, c.x, c.y);
					if (float.IsNaN(roof))
					{
						continue;
					}
					SceneShelterMap.Locate(wx, wz, out int chunkX, out int chunkZ, out int cell);
					int key = SceneShelterMap.KeyOf(chunkX, chunkZ);
					if (!chunks.TryGetValue(key, out ushort[] heights))
					{
						chunks.Add(key, heights = new ushort[n * n]);
						Array.Fill(heights, SceneShelterMap.Open);
					}
					heights[cell] = PlanetClimateTableData.ToHalf(outlook.Origin.y + roof * outlook.Scale);
				}
			}
			var all = new List<ushort>();
			foreach (ushort[] heights in chunks.Values)
			{
				all.AddRange(heights);
			}
			return (new List<int>(chunks.Keys).ToArray(), all.ToArray());
		}
	}
}
#endif
