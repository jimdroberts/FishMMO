#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Makes the texture that says how a model's surface takes the light, out of the picture beside it: the file
	/// <c>&lt;Name&gt;.surface</c> next to <c>&lt;Name&gt;_BaseColor.jpg</c> holds nothing, its settings are these, shown when it is selected.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The texture is worked out when it is imported and kept with Unity's other imported files, so the project holds no picture
	/// for it. Changing the picture, the model or a setting makes it again.
	/// </para>
	/// <para>
	/// A map made by hand is used in place of what is worked out when it lies beside the picture: <c>&lt;Name&gt;_Normal.png</c>,
	/// <c>_Roughness.png</c> or <c>_Smoothness.png</c>, <c>_Metallic.png</c>, <c>_Occlusion.png</c>.
	/// </para>
	/// </remarks>
	[ScriptedImporter(5, Extension)]
	internal sealed class ModelSurfaceImporter : ScriptedImporter
	{
		public const string Extension = "surface";
		private const string NormalEnd = "_Normal.png", RoughnessEnd = "_Roughness.png", SmoothnessEnd = "_Smoothness.png",
			MetallicEnd = "_Metallic.png", OcclusionEnd = "_Occlusion.png";

		[Tooltip("What most of the model is made of.")]
		public ModelMatter Kind = ModelMatter.Cloth;
		[Tooltip("What a character's picture shows where its skin mask is black.")]
		public ModelMatter NotSkin = ModelMatter.Cloth;
		[Tooltip("Bare grey in the picture is metal.")]
		public bool FindMetal;
		[Tooltip("Dark brown in the picture is leather.")]
		public bool FindLeather;
		[Tooltip("Parts made of something else, by where they are in the picture or by their colour. A later one lies over an earlier one.")]
		public ModelSurfaceArea[] Areas = Array.Empty<ModelSurfaceArea>();
		[Range(0f, 3f), Tooltip("How strong the relief the picture shows is made.")]
		public float Relief = 1f;
		[Range(0f, 3f), Tooltip("How strong its own grain is made: pores, hairs, threads.")]
		public float Grain = 1f;
		[Range(-0.4f, 0.4f), Tooltip("Makes all of it smoother or rougher.")]
		public float Smoother;
		[Tooltip("The width it is made at, at most. No larger than the picture.")]
		public int MaxSize = 2048;
		[Tooltip("The meshes that wear the picture, when their model holds others too: a name, or ! and the name that does not. Empty: all.")]
		public string Mesh = "";

		/// <summary>Whether a part of it can be metal, which the picture then carries in its alpha (<see cref="SkinPictureImporter"/>).</summary>
		public bool MayHoldMetal => Kind == ModelMatter.Metal || FindMetal || Areas.Any(area => area.Kind == ModelMatter.Metal) || File.Exists(Beside(assetPath, MetallicEnd));

		private static string Beside(string path, string end) => path.Substring(0, path.Length - Extension.Length - 1) + end;

		/// <summary>The picture beside a surface file, or null.</summary>
		private static string PicturePath(string path)
		{
			return ModelSurface.PictureEnds.Select(end => Beside(path, end)).FirstOrDefault(File.Exists);
		}

		public override void OnImportAsset(AssetImportContext ctx)
		{
			foreach (string end in ModelSurface.PictureEnds)
			{
				ctx.DependsOnSourceAsset(Beside(ctx.assetPath, end));
			}
			string picturePath = PicturePath(ctx.assetPath);
			if (picturePath == null)
			{
				ctx.LogImportError($"{ctx.assetPath}: there is no picture beside it ({string.Join(" or ", ModelSurface.PictureEnds.Select(end => Path.GetFileName(Beside(ctx.assetPath, end))))}).");
				return;
			}
			Color32[] picture = ModelSurface.Read(picturePath, MaxSize, out int width, out int height);
			string maskPath = SkinPictureImporter.MaskPath(picturePath);
			Color32[] skin = null;
			if (maskPath != null)
			{
				ctx.DependsOnSourceAsset(maskPath);
				skin = File.Exists(maskPath) ? ModelSurface.ReadAs(maskPath, width, height) : null;
			}
			ModelSurfaceRecipe recipe = Recipe(ctx, ctx.assetPath, width, height);
			Color32[] made = ModelSurfaceMaker.Make(picture, skin, Layout(ctx, picturePath, width, height), recipe);

			var settings = new TextureGenerationSettings(TextureImporterType.Default)
			{
				assetPath = ctx.assetPath,
				enablePostProcessor = false,
				sourceTextureInformation = new SourceTextureInformation { containsAlpha = true, hdr = false, width = width, height = height },
				platformSettings = new TextureImporterPlatformSettings
				{
					name = BuildPipeline.GetBuildTargetGroup(ctx.selectedBuildTarget).ToString(),
					maxTextureSize = Mathf.Max(width, height),
					format = Format(ctx.selectedBuildTarget),
					textureCompression = TextureImporterCompression.CompressedHQ,
				},
			};
			settings.textureImporterSettings.alphaSource = TextureImporterAlphaSource.FromInput;
			settings.textureImporterSettings.alphaIsTransparency = false;
			settings.textureImporterSettings.sRGBTexture = false;
			settings.textureImporterSettings.mipmapEnabled = true;
			settings.textureImporterSettings.readable = false;
			// Drawn as the picture is: these settings begin with hard texels.
			settings.textureImporterSettings.filterMode = FilterMode.Bilinear;
			settings.textureImporterSettings.wrapMode = TextureWrapMode.Repeat;
			settings.textureImporterSettings.aniso = 1;
			using var buffer = new NativeArray<Color32>(made, Allocator.Temp);
			TextureGenerationOutput output = TextureGenerator.GenerateTexture(settings, buffer);
			if (output.texture == null)
			{
				ctx.LogImportError($"{ctx.assetPath}: {output.importInspectorWarnings}");
				return;
			}
			output.texture.name = Path.GetFileNameWithoutExtension(ctx.assetPath) + "_Surface";
			ctx.AddObjectToAsset("Surface", output.texture, output.thumbNail);
			ctx.SetMainObject(output.texture);
		}

		/// <summary>
		/// Four numbers that have nothing to do with each other: BC7 holds them, and DXT5, as large, smears three of them into
		/// squares that show in the light. Where there is no BC7, the platform's own best.
		/// </summary>
		private static TextureImporterFormat Format(BuildTarget target)
		{
			return TextureImporter.IsPlatformTextureFormatValid(TextureImporterType.Default, target, TextureImporterFormat.BC7)
				? TextureImporterFormat.BC7 : TextureImporterFormat.Automatic;
		}

		/// <summary>These settings and the maps made by hand, for a picture this large.</summary>
		public ModelSurfaceRecipe Recipe(AssetImportContext ctx, string path, int width, int height)
		{
			Color32[] Hand(string end)
			{
				string file = Beside(path, end);
				ctx.DependsOnSourceAsset(file);
				return File.Exists(file) ? ModelSurface.ReadAs(file, width, height) : null;
			}
			return new ModelSurfaceRecipe
			{
				Kind = Kind, NotSkin = NotSkin, FindMetal = FindMetal, FindLeather = FindLeather, Areas = Areas,
				Relief = Relief, Grain = Grain, Smoother = Smoother,
				Normal = Hand(NormalEnd), Roughness = Hand(RoughnessEnd), Smoothness = Hand(SmoothnessEnd),
				Metallic = Hand(MetallicEnd), Occlusion = Hand(OcclusionEnd),
			};
		}

		private ModelSurfaceLayout Layout(AssetImportContext ctx, string picturePath, int width, int height)
		{
			var layout = new ModelSurfaceLayout(width, height);
			foreach (string model in ModelSurface.ModelsOf(picturePath))
			{
				ctx.DependsOnArtifact(model);
				var root = AssetDatabase.LoadAssetAtPath<GameObject>(model);
				if (root == null)
				{
					continue;
				}
				foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
				{
					bool not = Mesh.StartsWith("!");
					bool lesser = part.name.Length > 5 && part.name.Substring(part.name.Length - 5).StartsWith("_LOD") && !part.name.EndsWith("0");
					if (lesser || (Mesh.Length > 0 && (part.name == Mesh.TrimStart('!')) == not))
					{
						continue;
					}
					if (part is SkinnedMeshRenderer worn && worn.sharedMesh != null)
					{
						// At rest every bone puts the mesh in the same place.
						bool bound = worn.bones.Length > 0 && worn.bones[0] != null && worn.sharedMesh.bindposes.Length > 0;
						layout.Add(worn.sharedMesh, bound ? worn.bones[0].localToWorldMatrix * worn.sharedMesh.bindposes[0] : worn.transform.localToWorldMatrix);
					}
					else if (part.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
					{
						layout.Add(filter.sharedMesh, part.transform.localToWorldMatrix);
					}
				}
			}
			return layout.Islands > 0 ? layout : ModelSurfaceLayout.Flat(width, height);
		}
	}
}
#endif
