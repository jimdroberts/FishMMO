#if UNITY_EDITOR
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Imports a character's picture (<c>&lt;Name&gt;_BaseColor.jpg</c>) together with the mask beside it that says where it shows
	/// skin (<c>&lt;Name&gt;_SkinMask.png</c>, white for skin), as one texture with the mask in its alpha: a material's colour then
	/// tints the skin and leaves painted eyes, teeth and cloth alone (<c>_FishSkin</c>, FishWeatherLit). A picture that shows
	/// metal and no skin has where the metal is there instead (<see cref="UseMetal"/>).
	/// </summary>
	/// <remarks>
	/// Two files because the pair is a tenth of the size of a picture that can hold both, one texture because the web client's
	/// shaders have no slot left for another. Chosen for each picture (<see cref="Use"/>), which costs no other a new import,
	/// as an AssetPostprocessor would. Without a mask or a surface file the whole picture is skin.
	/// </remarks>
	[ScriptedImporter(2, new string[0], new[] { "jpg", "png" })]
	internal sealed class SkinPictureImporter : ScriptedImporter
	{
		private const string PictureEnd = "_BaseColor.jpg", MaskEnd = "_SkinMask.png";

		public static string MaskPath(string picture) => picture.EndsWith(PictureEnd) ? picture.Substring(0, picture.Length - PictureEnd.Length) + MaskEnd : null;

		/// <summary>Imports the picture at <paramref name="path"/> this way when it has a mask, and gives the texture.</summary>
		public static Texture2D Use(string path)
		{
			string mask = MaskPath(path);
			if (mask != null && File.Exists(mask) && !(AssetImporter.GetAtPath(path) is SkinPictureImporter))
			{
				AssetDatabase.SetImporterOverride<SkinPictureImporter>(path);
			}
			return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		}

		/// <summary>
		/// Imports the picture at <paramref name="path"/> with its metal in the alpha, as its surface file says
		/// (<see cref="ModelSurfaceImporter"/>), and gives the texture.
		/// </summary>
		public static Texture2D UseMetal(string path)
		{
			if (!(AssetImporter.GetAtPath(path) is SkinPictureImporter))
			{
				AssetDatabase.SetImporterOverride<SkinPictureImporter>(path);
			}
			return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		}

		public override void OnImportAsset(AssetImportContext ctx)
		{
			Color32[] colours = ModelSurface.Read(ctx.assetPath, int.MaxValue, out int width, out int height);
			string maskPath = MaskPath(ctx.assetPath), surfacePath = ModelSurface.PathOf(ctx.assetPath);
			if (maskPath != null)
			{
				ctx.DependsOnSourceAsset(maskPath);
			}
			if (maskPath != null && File.Exists(maskPath))
			{
				Color32[] skin = ModelSurface.ReadAs(maskPath, width, height);
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i].a = skin[i].r;
				}
			}
			else if (surfacePath != null && File.Exists(surfacePath))
			{
				ctx.DependsOnArtifact(surfacePath);
				float[] metal = AssetImporter.GetAtPath(surfacePath) is ModelSurfaceImporter surface
					? ModelSurfaceMaker.Metal(colours, null, width, height, surface.Recipe(ctx, surfacePath, width, height))
					: null;
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i].a = metal != null ? (byte)Mathf.RoundToInt(metal[i] * 255f) : (byte)0;
				}
			}

			var settings = new TextureGenerationSettings(TextureImporterType.Default)
			{
				assetPath = ctx.assetPath,
				enablePostProcessor = false,
				sourceTextureInformation = new SourceTextureInformation { containsAlpha = true, hdr = false, width = width, height = height },
				platformSettings = new TextureImporterPlatformSettings
				{
					name = BuildPipeline.GetBuildTargetGroup(ctx.selectedBuildTarget).ToString(),
					maxTextureSize = 2048,
					format = TextureImporterFormat.Automatic,
					textureCompression = TextureImporterCompression.Compressed,
				},
			};
			settings.textureImporterSettings.alphaSource = TextureImporterAlphaSource.FromInput;
			settings.textureImporterSettings.alphaIsTransparency = false;
			settings.textureImporterSettings.sRGBTexture = true;
			settings.textureImporterSettings.mipmapEnabled = true;
			settings.textureImporterSettings.readable = false;
			// As any picture is drawn: these settings begin with hard texels.
			settings.textureImporterSettings.filterMode = FilterMode.Bilinear;
			settings.textureImporterSettings.wrapMode = TextureWrapMode.Repeat;
			settings.textureImporterSettings.aniso = 1;
			using var buffer = new NativeArray<Color32>(colours, Allocator.Temp);
			TextureGenerationOutput made = TextureGenerator.GenerateTexture(settings, buffer);
			if (made.texture == null)
			{
				ctx.LogImportError($"{ctx.assetPath}: {made.importInspectorWarnings}");
				return;
			}
			made.texture.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
			ctx.AddObjectToAsset("Picture", made.texture, made.thumbNail);
			ctx.SetMainObject(made.texture);
		}
	}
}
#endif
