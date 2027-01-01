using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>The files of the Lantern Boughs' own art: its pictures, its materials and its meshes, beside the scene.</summary>
	internal static class LanternBoughsArt
	{
		public const string Folder = LanternBoughsBuilder.Folder + "/" + LanternBoughsPlan.SceneName + " Art";
		private const string Biomes = "Assets/Prefabs/Shared/Biomes/Generated/Payload/Textures/";
		private const string LitShader = "FishMMO/Weather Lit";
		private const string ParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

		private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

		/// <summary>Everything written, for the scene's lists.</summary>
		public static IEnumerable<string> Files => AssetDatabase.FindAssets("", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).Where(path => !AssetDatabase.IsValidFolder(path)).Distinct();

		public static Material Of(BoughLook look) => materials[look.ToString()];

		/// <summary>The fog's closed top, the forest round the horizon, a puff, and a spark of light.</summary>
		public static Material Fog => materials["Fog"];
		public static Material Horizon => materials["Horizon"];
		public static Material Puff => materials["Puff"];
		public static Material Spark => materials["Spark"];

		public static void Make(List<string> notes)
		{
			WorldEditorAssets.EnsureFolder(Folder);
			materials.Clear();

			BoughPicture leaves = LanternBoughsPictures.Leaves(1024), silver = LanternBoughsPictures.Silver(512), glow = LanternBoughsPictures.Glow(512), blight = LanternBoughsPictures.Blight(512), cloth = LanternBoughsPictures.Cloth(512);
			Lit(BoughLook.Bark, Shared("Bark_CottonwoodRidge_Albedo"), Shared("Bark_CottonwoodRidge_Normal"), new Color(0.85f, 0.98f, 1.02f), 0.1f, 1.4f);
			Lit(BoughLook.Silver, Picture("Silver Bark", silver.Colour, silver, true), Normals("Silver Bark Normal", silver, 2.6f, true), new Color(0.9f, 1f, 1f), 0.2f);
			Lit(BoughLook.Moss, Shared("Ground_MossRavine_Albedo"), Shared("Ground_MossRavine_Normal"), new Color(0.85f, 0.85f, 1.05f), 0.06f, 1.5f);
			Lit(BoughLook.Wood, Shared("Bark_OleasterStrip_Albedo"), Shared("Bark_OleasterStrip_Normal"), new Color(0.95f, 0.86f, 0.74f), 0.14f, 1.2f);
			Lit(BoughLook.Stone, Shared("Ground_Limestone_Albedo"), Shared("Ground_Limestone_Normal"), new Color(0.42f, 0.52f, 0.57f), 0.18f, 1.2f);
			Lit(BoughLook.Cloth, Picture("Cloth", cloth.Colour, cloth, true), Normals("Cloth Normal", cloth, 2f, true), Color.white, 0.05f);
			Material leaf = Lit(BoughLook.Leaf, Picture("Leaves", leaves.Colour, leaves, false, true), Normals("Leaves Normal", leaves, 2.4f, false), new Color(1.15f, 1.25f, 1.25f), 0.16f);
			leaf.SetFloat("_AlphaClip", 1f);
			leaf.SetFloat("_Cutoff", 0.42f);
			leaf.EnableKeyword("_ALPHATEST_ON");
			leaf.SetFloat("_Cull", (float)CullMode.Off);
			leaf.doubleSidedGI = true;
			leaf.renderQueue = (int)RenderQueue.AlphaTest;
			leaf.SetOverrideTag("RenderType", "TransparentCutout");
			Shine(Lit(BoughLook.Glow, Picture("Seed Light", glow.Colour, glow, false), Normals("Seed Light Normal", glow, 1.4f, false), Color.white, 0.2f), Picture("Seed Light Glow", glow.Glow, glow, false), 2.6f);
			Shine(Lit(BoughLook.Blight, Picture("Blight", blight.Colour, blight, true), Normals("Blight Normal", blight, 3f, true), Color.white, 0.38f), Picture("Blight Glow", blight.Glow, blight, true), 2.4f);

			BoughPicture fog = LanternBoughsPictures.Fog(1024), horizon = LanternBoughsPictures.Horizon(2048, 512), skirt = LanternBoughsPictures.Skirt(512, 256), shaft = LanternBoughsPictures.Shaft(128, 256), gate = LanternBoughsPictures.Gate(512), puff = LanternBoughsPictures.Puff(256);
			Unlit("Fog", Picture("Fog", fog.Colour.Select(c => new Color(c.r, c.g, c.b, 1f)).ToArray(), fog, true), Color.white, false, false, 2450);
			Unlit("Horizon", Picture("Horizon", horizon.Colour, horizon, true, true), Color.white, true, false, 2960);
			Unlit(nameof(BoughLook.Haze), Picture("Fog Skirt", skirt.Colour, skirt, true, true, true), Color.white, true, false, 2990);
			Unlit(nameof(BoughLook.Shaft), Picture("Moon Shaft", shaft.Colour, shaft, false, true), new Color(0.5f, 0.62f, 0.7f, 0.22f), true, true, 3010);
			Unlit(nameof(BoughLook.Gate), Picture("Gate Light", gate.Colour, gate, false, true), new Color(0.85f, 0.9f, 0.95f, 1f), true, false, 3000);
			Unlit("Puff", Picture("Puff", puff.Colour, puff, false, true), Color.white, true, false, 3005);
			Unlit("Spark", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Puff.png"), new Color(3f, 3f, 3f, 1f), true, true, 3015);
			AssetDatabase.SaveAssets();
			notes.Add($"Art: {materials.Count} materials.");
		}

		// ── Meshes ──

		/// <summary>A mesh's file, filled anew when it is there, and the materials of its parts in their order.</summary>
		public static Mesh Save(string name, BoughMesh from, out Material[] looks, string folder = Folder)
		{
			WorldEditorAssets.EnsureFolder(folder);
			string path = $"{folder}/{name}.asset";
			var mesh = new Mesh();
			mesh.name = name;
			mesh.indexFormat = from.Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
			mesh.SetVertices(from.Points);
			mesh.SetNormals(from.Normals);
			mesh.SetUVs(0, from.Places);
			var used = new List<BoughLook>();
			for (int k = 0; k < BoughMesh.Looks; k++) if (from.Triangles[k].Count > 0) used.Add((BoughLook)k);
			// The particle shader reads a colour from every point.
			if (used.Any(look => look >= BoughLook.Haze)) mesh.SetColors(Enumerable.Repeat(new Color32(255, 255, 255, 255), from.Points.Count).ToList());
			mesh.subMeshCount = used.Count;
			for (int k = 0; k < used.Count; k++) mesh.SetTriangles(from.Triangles[(int)used[k]], k, false);
			mesh.RecalculateBounds();
			if (used.Any(look => look < BoughLook.Haze)) mesh.RecalculateTangents();
			MeshUtility.Optimize(mesh);
			var kept = AssetDatabase.LoadAssetAtPath<Mesh>(path);
			if (kept == null) AssetDatabase.CreateAsset(mesh, path);
			else
			{
				EditorUtility.CopySerialized(mesh, kept);
				UnityEngine.Object.DestroyImmediate(mesh);
				mesh = kept;
			}
			// Drawn only: no copy of it stays in memory.
			var file = new SerializedObject(mesh);
			file.FindProperty("m_IsReadable").boolValue = false;
			file.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(mesh);
			looks = used.ConvertAll(Of).ToArray();
			return mesh;
		}

		// ── Pictures ──

		private static Texture2D Shared(string name)
		{
			var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Biomes + name + ".png");
			if (picture == null) throw new FileNotFoundException($"There is no picture {name}.");
			return picture;
		}

		private static Texture2D Normals(string name, BoughPicture from, float strength, bool wraps) => Write(name, from.Normals(strength, wraps), from, wraps, false, true, false);

		private static Texture2D Picture(string name, Color[] colours, BoughPicture from, bool wraps, bool clear = false, bool across = false) => Write(name, colours, from, wraps, clear, false, across);

		private static Texture2D Write(string name, Color[] colours, BoughPicture from, bool wraps, bool clear, bool normal, bool across)
		{
			string path = $"{Folder}/{name}.png";
			var picture = new Texture2D(from.Wide, from.High, clear ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
			picture.SetPixels(colours);
			File.WriteAllBytes(path, picture.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(picture);
			AssetDatabase.ImportAsset(path);
			var importer = (TextureImporter)AssetImporter.GetAtPath(path);
			importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
			importer.sRGBTexture = !normal;
			importer.alphaIsTransparency = clear;
			importer.wrapModeU = wraps ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
			importer.wrapModeV = wraps && !across && name != "Horizon" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
			importer.anisoLevel = 4;
			importer.mipmapEnabled = true;
			importer.mipMapsPreserveCoverage = clear && name == "Leaves";
			importer.alphaTestReferenceValue = 0.42f;
			importer.SaveAndReimport();
			return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		}

		// ── The blighted boar ──

		public const string BoarPath = "Assets/FishMMO/Modules/Tutorial/Templates/Blighted Boar.prefab";
		private const string BoarFolder = "Assets/FishMMO/Modules/Tutorial/Templates/Blighted Boar", BoarFrom = "Assets/Prefabs/Client/Models/Boar/Boar";

		/// <summary>The boar as the blight leaves it: a variant of the boar itself in a hide of its own, so that whatever is done to the boar is done to both.</summary>
		public static void BlightedBoar(List<string> notes)
		{
			Texture2D Skin(string name, bool normal)
			{
				string path = $"{BoarFolder}/{name}.png";
				var importer = AssetImporter.GetAtPath(path) as TextureImporter;
				if (importer == null) throw new FileNotFoundException($"There is no picture at '{path}'.");
				TextureImporterType kind = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
				if (importer.textureType != kind)
				{
					importer.textureType = kind;
					importer.SaveAndReimport();
				}
				return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
			}
			var own = AssetDatabase.LoadAssetAtPath<Material>(BoarFrom + ".mat");
			var boar = AssetDatabase.LoadAssetAtPath<GameObject>(BoarFrom + ".prefab");
			if (own == null || boar == null) throw new FileNotFoundException("There is no boar to blight.");
			string at = BoarFolder + "/Blighted Boar.mat";
			var hide = AssetDatabase.LoadAssetAtPath<Material>(at);
			if (hide == null)
			{
				hide = new Material(own);
				AssetDatabase.CreateAsset(hide, at);
			}
			else hide.CopyPropertiesFromMaterial(own);
			Texture2D skin = Skin("Blighted Boar", false);
			hide.SetTexture("_BaseMap", skin);
			hide.SetTexture("_MainTex", skin);
			// The boar's own surface came with its material; this hide has another.
			hide.SetTexture(ModelSurface.Property, null);
			hide.DisableKeyword(ModelSurface.Keyword);
			hide.SetTexture("_BumpMap", Skin("Blighted Boar Normal", true));
			hide.EnableKeyword("_NORMALMAP");
			hide.SetFloat("_Smoothness", 0.16f);
			Shine(hide, Skin("Blighted Boar Glow", false), 2.4f);
			EditorUtility.SetDirty(hide);

			var stood = (GameObject)PrefabUtility.InstantiatePrefab(boar);
			try
			{
				stood.name = "Blighted Boar";
				int worn = 0;
				foreach (Renderer drawn in stood.GetComponentsInChildren<Renderer>(true))
				{
					Material[] all = drawn.sharedMaterials;
					for (int i = 0; i < all.Length; i++) if (all[i] == own) { all[i] = hide; worn++; }
					drawn.sharedMaterials = all;
				}
				GameObject variant = PrefabUtility.SaveAsPrefabAsset(stood, BoarPath);
				if (variant == null || PrefabUtility.GetPrefabAssetType(variant) != PrefabAssetType.Variant) throw new InvalidOperationException("The blighted boar is no variant of the boar.");
				LODGroup lods = variant.GetComponentInChildren<LODGroup>(true);
				notes.Add($"Blighted Boar: {worn} renderers in its hide, {(lods != null ? lods.lodCount : 0)} levels of detail, {(variant.GetComponentsInChildren<MonoBehaviour>(true).Any(part => part != null && part.GetType().Name == "WildlifeModel") ? "with" : "WITHOUT")} its wildlife model.");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(stood);
			}
		}

		// ── Materials ──

		private static Material File_(string name, Func<Material> make)
		{
			string path = $"{Folder}/{name}.mat";
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = make();
				AssetDatabase.CreateAsset(material, path);
			}
			materials[name] = material;
			EditorUtility.SetDirty(material);
			return material;
		}

		/// <summary>A matte material with its surface map. Its tint is given as light, not as a picture's colour.</summary>
		private static Material Lit(BoughLook look, Texture2D colour, Texture2D normal, Color tint, float smooth, float rough = 1f)
		{
			Shader shader = Shader.Find(LitShader);
			if (shader == null) throw new InvalidOperationException($"There is no shader '{LitShader}'.");
			Material material = File_(look.ToString(), () => new Material(shader));
			material.shader = shader;
			material.SetTexture("_BaseMap", colour);
			material.SetTexture("_BumpMap", normal);
			material.EnableKeyword("_NORMALMAP");
			material.SetFloat("_BumpScale", rough);
			material.SetFloat("_Metallic", 0f);
			material.SetFloat("_Smoothness", smooth);
			Color gamma = tint.gamma;
			gamma.a = 1f;
			material.SetColor("_BaseColor", gamma);
			material.SetFloat("_FishWeatherAmount", 0f);
			material.enableInstancing = true;
			return material;
		}

		private static void Shine(Material material, Texture2D glow, float bright)
		{
			material.SetTexture("_EmissionMap", glow);
			material.SetColor("_EmissionColor", new Color(bright, bright, bright, 1f));
			// Without this flag the pipeline takes the keyword away again when it looks the material over.
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
			material.EnableKeyword("_EMISSION");
			EditorUtility.SetDirty(material);
		}

		private static Material Unlit(string name, Texture2D picture, Color tint, bool clear, bool adds, int queue)
		{
			Material material = File_(name, () =>
			{
				var model = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterial);
				if (model == null) throw new FileNotFoundException($"There is no particle material at '{ParticleMaterial}'.");
				return new Material(model);
			});
			material.SetTexture("_BaseMap", picture);
			material.SetColor("_BaseColor", tint);
			material.SetFloat("_Surface", clear ? 1f : 0f);
			material.SetFloat("_Blend", adds ? 2f : 0f);
			material.SetFloat("_SrcBlend", (float)(clear ? BlendMode.SrcAlpha : BlendMode.One));
			material.SetFloat("_DstBlend", (float)(adds ? BlendMode.One : clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
			material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
			material.SetFloat("_DstBlendAlpha", (float)(adds ? BlendMode.One : clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
			material.SetFloat("_ZWrite", clear ? 0f : 1f);
			material.SetFloat("_Cull", (float)CullMode.Back);
			if (clear) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.SetOverrideTag("RenderType", clear ? "Transparent" : "Opaque");
			material.SetShaderPassEnabled("ShadowCaster", false);
			material.renderQueue = queue;
			return material;
		}
	}
}
