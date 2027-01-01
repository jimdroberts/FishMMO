using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Structures;
using FishMMO.Shared.WorldDesign;
using FishMMO.Water;

namespace FishMMO.Tutorials
{
	/// <summary>Turns the quarry's rocks and its lava into meshes and materials beside the scene, and stands them in it.</summary>
	internal static class BlackQuarryMeshes
	{
		public const string Folder = BlackQuarryBuilder.Folder + "/" + BlackQuarryPlan.SceneName + " Rocks";
		private const string RocksRoot = "Rocks", LavaRoot = "Lava";
		private const string Surfaces = "Assets/Prefabs/Shared/Biomes/Generated/Structures/Textures/";

		/// <summary>The quarry's own pictures of basalt, without the coloured flecks of the common ones, which shone like confetti in the fire's light.</summary>
		private const string Own = Folder + "/";
		private static readonly string[] pictures = { "Quarry Column", "Quarry Top", "Quarry Stone" };

		/// <summary>The grey stone the terrain's faces wear.</summary>
		internal const string StoneLayer = Folder + "/Quarry Stone.terrainlayer";
		private const string Model = "Assets/Prefabs/Shared/Biomes/Generated/Structures/Materials/Rock.mat";
		private const string InlandLava = "Assets/FishMMO/Modules/Water/Materials/InlandLava.mat";

		/// <summary>Of how many metres a picture is wide that the pieces' own mapping lays over two.</summary>
		private static readonly Dictionary<Surface, (string Colour, string Normal, Color Tint, float Metres, float Smooth, float Bump)> looks = new Dictionary<Surface, (string, string, Color, float, float, float)>
		{
			// The pictures of basalt are nearly black by themselves: lifted, so that fire and the red sky show on them.
			// Columns: jointed across, as basalt breaks. Their tops and the lumps between are the same stone, worn.
			[Surface.Basalt] = (Own + "Quarry Column.png", Own + "Quarry Column Normal.png", new Color(1.55f, 1.36f, 1.34f), 5f, 0.26f, 0.9f),
			[Surface.Flagstone] = (Own + "Quarry Top.png", Own + "Quarry Top Normal.png", new Color(1.95f, 1.9f, 2.0f), 3f, 0.2f, 0.8f),
			[Surface.Rock] = (Own + "Quarry Stone.png", Own + "Quarry Stone Normal.png", new Color(1.22f, 1.16f, 1.17f), 6f, 0.2f, 1.2f),
			[Surface.Obsidian] = (Surfaces + "Obsidian.png", Surfaces + "Obsidian Normal.png", new Color(0.9f, 0.85f, 0.95f), 2f, 0.62f, 0.6f),
			[Surface.Carved] = (Surfaces + "Carved.png", Surfaces + "Carved Normal.png", new Color(0.70f, 0.65f, 0.66f), 2f, 0.24f, 1f),
			[Surface.Metal] = (Surfaces + "Metal.png", Surfaces + "Metal Normal.png", new Color(1.25f, 1.15f, 1.1f), 2f, 0.38f, 1f),
			[Surface.Bone] = (Surfaces + "Bone.png", Surfaces + "Bone Normal.png", new Color(0.86f, 0.80f, 0.70f), 2f, 0.3f, 1f),
			[Surface.Log] = (Surfaces + "Log.png", Surfaces + "Log Normal.png", new Color(0.72f, 0.66f, 0.66f), 2f, 0.12f, 1f),
			[Surface.Timber] = (Surfaces + "Timber.png", Surfaces + "Timber Normal.png", new Color(1.0f, 0.92f, 0.9f), 2f, 0.12f, 1f),
			[Surface.Hide] = (Surfaces + "Hide.png", Surfaces + "Hide Normal.png", new Color(0.8f, 0.68f, 0.6f), 2f, 0.16f, 1f),
		};

		/// <summary>Everything written beside the scene for them.</summary>
		public static readonly HashSet<string> Files = new HashSet<string>();

		private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

		public static void Raise(Scene scene, List<string> notes)
		{
			Files.Clear();
			materials.Clear();
			WorldEditorAssets.EnsureFolder(Folder);
			Transform root = BlackQuarryBuilder.Root(scene, RocksRoot);
			var made = new Dictionary<string, (Mesh[] Levels, Surface[][] Skins)>();
			int triangles = 0;
			foreach (QuarryRock rock in BlackQuarrySite.Rocks)
			{
				if (!made.TryGetValue(rock.File, out (Mesh[] Levels, Surface[][] Skins) meshes)) made.Add(rock.File, meshes = Meshes(rock.File, rock.Make, rock.Seed, Folder));
				GameObject host = Stand(rock.Name, meshes.Levels, meshes.Skins, rock.Glow, root);
				host.transform.SetPositionAndRotation(rock.At, Quaternion.Euler(0f, rock.Yaw, 0f));
				host.transform.localScale = rock.Scale;
				host.layer = BlackQuarryBuilder.SolidLayer;
				if (rock.Solid) host.AddComponent<MeshCollider>().sharedMesh = meshes.Levels[meshes.Levels.Length - 1];
				triangles += (int)Triangles(meshes.Levels[0]);
			}
			Lava(scene, notes);
			Files.Add($"{Folder}/Quarry Sea.mat");
			Files.Add(StoneLayer);
			foreach (string picture in pictures) foreach (string part in new[] { "", " Normal", " Mask" }) Files.Add($"{Own}{picture}{part}.png");
			// Meshes the plan no longer has.
			foreach (string guid in AssetDatabase.FindAssets("", new[] { Folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (!Files.Contains(path)) AssetDatabase.DeleteAsset(path);
			}
			AssetDatabase.SaveAssets();
			notes.Add($"Rocks: {BlackQuarrySite.Rocks.Count} of {made.Count} files, {triangles:N0} triangles if all were near.");
		}

		private static long Triangles(Mesh mesh)
		{
			long count = 0;
			for (int i = 0; i < mesh.subMeshCount; i++) count += mesh.GetIndexCount(i) / 3;
			return count;
		}

		/// <summary>A rock's meshes, near and far, kept in one file; an old file is filled anew, for something may point at it.</summary>
		internal static (Mesh[] Levels, Surface[][] Skins) Meshes(string file, Action<PieceBuilder> make, int seed, string folder)
		{
			string path = folder + "/" + file + ".asset";
			Files.Add(path);
			var levels = new Mesh[2];
			var skins = new Surface[2][];
			Mesh[] old = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
			for (int level = 0; level < 2; level++)
			{
				var builder = new PieceBuilder(level, seed);
				make(builder);
				string name = level == 0 ? file : file + " Far";
				Mesh mesh = old.FirstOrDefault(m => m.name == name);
				bool fresh = mesh == null;
				if (fresh) mesh = new Mesh { name = name };
				skins[level] = Fill(mesh, builder.Model);
				if (fresh && level == 0) AssetDatabase.CreateAsset(mesh, path);
				else if (fresh) AssetDatabase.AddObjectToAsset(mesh, path);
				EditorUtility.SetDirty(mesh);
				levels[level] = mesh;
			}
			return (levels, skins);
		}

		private static Surface[] Fill(Mesh mesh, PieceModel model)
		{
			var points = new List<Vector3>();
			var normals = new List<Vector3>();
			var uvs = new List<Vector2>();
			var parts = model.Parts.Where(p => p.Value.Triangles.Count > 0).ToList();
			mesh.Clear();
			foreach (KeyValuePair<Surface, MeshPart> part in parts)
			{
				points.AddRange(part.Value.Positions);
				normals.AddRange(part.Value.Normals);
				// Two metres to a picture as the pieces have it; each skin here has its own measure.
				float scale = looks.TryGetValue(part.Key, out (string, string, Color, float Metres, float, float) look) ? PieceBuilder.TileSize(part.Key) / look.Metres : 1f;
				foreach (Vector2 uv in part.Value.Uvs) uvs.Add(uv * scale);
			}
			mesh.indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
			mesh.SetVertices(points);
			mesh.SetNormals(normals);
			mesh.SetUVs(0, uvs);
			mesh.subMeshCount = parts.Count;
			int from = 0;
			for (int i = 0; i < parts.Count; i++)
			{
				// Each part counts its corners from its own first one; the mesh holds them all in one row.
				int first = from;
				mesh.SetTriangles(parts[i].Value.Triangles.ConvertAll(corner => corner + first), i, false);
				from += parts[i].Value.Positions.Count;
			}
			mesh.RecalculateBounds();
			mesh.RecalculateTangents();
			return parts.Select(p => p.Key).ToArray();
		}

		/// <summary>An object that draws the meshes, the far one from afar.</summary>
		internal static GameObject Stand(string name, Mesh[] levels, Surface[][] skins, Color glow, Transform parent, string folder = Folder)
		{
			var host = new GameObject(name);
			if (parent != null) host.transform.SetParent(parent, false);
			var drawn = new Renderer[levels.Length];
			for (int level = 0; level < levels.Length; level++)
			{
				GameObject on = host;
				if (level > 0)
				{
					on = new GameObject("Far");
					on.transform.SetParent(host.transform, false);
				}
				on.AddComponent<MeshFilter>().sharedMesh = levels[level];
				var renderer = on.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = skins[level].Select(s => Skin(s, glow, folder)).ToArray();
				renderer.shadowCastingMode = ShadowCastingMode.On;
				drawn[level] = renderer;
			}
			var far = host.AddComponent<LODGroup>();
			far.SetLODs(new[] { new LOD(0.2f, new[] { drawn[0] }), new LOD(0.006f, new[] { drawn[1] }) });
			far.RecalculateBounds();
			return host;
		}

		/// <summary>The material of a surface; what glows has one for each colour.</summary>
		internal static Material Skin(Surface surface, Color glow, string folder = Folder)
		{
			bool shines = surface == Surface.Glow;
			string name = "Quarry " + (shines ? "Glow " + ColorUtility.ToHtmlStringRGB(glow) : surface.ToString());
			string path = $"{folder}/{name}.mat";
			if (materials.TryGetValue(path, out Material material) && material != null) return material;
			Files.Add(path);
			var model = AssetDatabase.LoadAssetAtPath<Material>(Model);
			if (model == null) throw new FileNotFoundException($"There is no rock material at '{Model}'.");
			material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = new Material(model);
				AssetDatabase.CreateAsset(material, path);
			}
			material.shader = model.shader;
			// Not the kit's: no palette and no soot are laid over these.
			material.DisableKeyword("_FISHSTRUCTURE_ON");
			material.SetFloat("_FishStructure", 0f);
			material.SetFloat("_FishMoss", 0f);
			// The kit's rock brings its own surface with it.
			material.SetTexture(ModelSurface.Property, null);
			material.DisableKeyword(ModelSurface.Keyword);
			material.enableInstancing = true;
			if (shines)
			{
				material.SetTexture("_BaseMap", null);
				material.SetTexture("_BumpMap", null);
				material.DisableKeyword("_NORMALMAP");
				material.SetColor("_BaseColor", glow * 0.35f + new Color(0f, 0f, 0f, 1f));
				material.SetColor("_EmissionColor", glow.linear * 5f);
				material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
				material.EnableKeyword("_EMISSION");
				material.SetFloat("_Smoothness", 0.2f);
			}
			else
			{
				if (!looks.TryGetValue(surface, out (string Colour, string Normal, Color Tint, float Metres, float Smooth, float Bump) look)) throw new InvalidOperationException($"Nothing says what {surface} looks like in the quarry.");
				Texture2D colour = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Colour), normal = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Normal);
				if (colour == null || normal == null) throw new FileNotFoundException($"There is no picture at '{(colour == null ? look.Colour : look.Normal)}'.");
				material.SetTexture("_BaseMap", colour);
				material.SetTexture("_BumpMap", normal);
				material.SetFloat("_BumpScale", look.Bump);
				material.EnableKeyword("_NORMALMAP");
				material.SetColor("_BaseColor", look.Tint);
				material.SetFloat("_Smoothness", look.Smooth);
				material.SetFloat("_Metallic", surface == Surface.Metal ? 0.6f : 0f);
				// Where a picture has its surface beside it, that says how smooth each part is, and the picture's alpha where it is metal.
				var parts = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Normal.Replace(" Normal.png", " Surface.png"));
				// Metal whose picture has no alpha would be bare metal all over, and black under a dim sky: it stays as it is.
				bool told = surface != Surface.Metal || AssetImporter.GetAtPath(look.Colour) is TextureImporter picture && picture.DoesSourceTextureHaveAlpha();
				if (parts != null && told)
				{
					material.SetTexture(ModelSurface.Property, parts);
					material.EnableKeyword(ModelSurface.Keyword);
					material.SetFloat("_Metallic", surface == Surface.Metal ? 1f : 0f);
					material.SetTexture("_BumpMap", null);
					material.DisableKeyword("_NORMALMAP");
				}
			}
			EditorUtility.SetDirty(material);
			AssetDatabase.SaveAssetIfDirty(material);
			materials[path] = material;
			return material;
		}

		/// <summary>The terrain's own grey stone, made like the common one but with the quarry's picture.</summary>
		internal static TerrainLayer Stone(TerrainLayer like)
		{
			var stone = AssetDatabase.LoadAssetAtPath<TerrainLayer>(StoneLayer);
			if (stone == null)
			{
				stone = new TerrainLayer();
				EditorUtility.CopySerialized(like, stone);
				stone.name = "Quarry Stone";
				AssetDatabase.CreateAsset(stone, StoneLayer);
			}
			Texture2D Picture(string part) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Own}Quarry Stone{part}.png") ?? throw new FileNotFoundException($"There is no picture '{Own}Quarry Stone{part}.png'.");
			stone.diffuseTexture = Picture("");
			stone.normalMapTexture = Picture(" Normal");
			stone.maskMapTexture = Picture(" Mask");
			EditorUtility.SetDirty(stone);
			AssetDatabase.SaveAssetIfDirty(stone);
			return stone;
		}

		/// <summary>The sea's own material here, dark and red where light gets into it.</summary>
		internal static Material Sea(Material model)
		{
			string path = $"{Folder}/Quarry Sea.mat";
			Files.Add(path);
			var sea = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (sea == null)
			{
				sea = new Material(model);
				AssetDatabase.CreateAsset(sea, path);
			}
			else if (model != sea) sea.CopyPropertiesFromMaterial(model);
			sea.SetColor("_ShallowColor", new Color(0.20f, 0.13f, 0.11f));
			sea.SetColor("_DeepColor", new Color(0.075f, 0.045f, 0.045f));
			sea.SetColor("_ScatterColor", new Color(0.24f, 0.09f, 0.05f));
			sea.SetColor("_ShoreColor", new Color(0.30f, 0.22f, 0.18f));
			sea.SetVector("_WaterDensity", new Vector4(0.5f, 0.62f, 0.7f, 0f));
			sea.SetFloat("_ReflectionStrength", 1f);
			EditorUtility.SetDirty(sea);
			AssetDatabase.SaveAssetIfDirty(sea);
			return sea;
		}

		// ── The lava ──

		private static void Lava(Scene scene, List<string> notes)
		{
			Transform root = BlackQuarryBuilder.Root(scene, LavaRoot);
			root.gameObject.AddComponent<ClientOnlyObject>();
			var model = AssetDatabase.LoadAssetAtPath<Material>(InlandLava);
			if (model == null) throw new FileNotFoundException($"There is no lava at '{InlandLava}'.");
			string path = $"{Folder}/Quarry Lava.mat";
			Files.Add(path);
			var lava = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (lava == null)
			{
				lava = new Material(model);
				AssetDatabase.CreateAsset(lava, path);
			}
			lava.CopyPropertiesFromMaterial(model);
			// Broad plates and wide seams: a lake that has just broken in, seen from ten metres up.
			lava.SetFloat("_PlateSize", 2.6f);
			lava.SetFloat("_CrackWidth", 0.22f);
			lava.SetFloat("_DayResponse", 0.45f);
			EditorUtility.SetDirty(lava);
			int triangles = 0;
			foreach (LavaSheet sheet in BlackQuarryLava.Pieces())
			{
				string file = $"{Folder}/{sheet.Name}.asset";
				Files.Add(file);
				var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
				if (mesh == null)
				{
					mesh = new Mesh { name = sheet.Name };
					AssetDatabase.CreateAsset(mesh, file);
				}
				mesh.Clear();
				mesh.SetVertices(sheet.Points);
				mesh.SetNormals(sheet.Normals);
				mesh.SetColors(Enumerable.Repeat(Color.white, sheet.Points.Count).ToList());
				mesh.SetUVs(0, sheet.Frames);
				mesh.SetUVs(1, sheet.Currents);
				mesh.SetUVs(6, sheet.Skies);
				mesh.SetUVs(7, sheet.Kinds);
				mesh.SetTriangles(sheet.Triangles, 0);
				mesh.RecalculateBounds();
				EditorUtility.SetDirty(mesh);
				var host = new GameObject(sheet.Name);
				host.transform.SetParent(root, false);
				host.AddComponent<MeshFilter>().sharedMesh = mesh;
				var drawn = host.AddComponent<MeshRenderer>();
				drawn.sharedMaterial = lava;
				drawn.shadowCastingMode = ShadowCastingMode.Off;
				triangles += sheet.Triangles.Count / 3;
			}
			// The lava moves by the inland water's clock, which only that keeps.
			if (!HarrowsEndBuilder.Of<InlandWaterRenderer>(scene).Any()) root.gameObject.AddComponent<InlandWaterRenderer>();
			notes.Add($"Lava: {triangles:N0} triangles, seen only.");
		}
	}
}
