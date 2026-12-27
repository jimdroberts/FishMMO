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
	/// tints the skin and leaves painted eyes, teeth and cloth alone (<c>_FishSkin</c>, FishWeatherLit).
	/// </summary>
	/// <remarks>
	/// Two files because the pair is a tenth of the size of a picture that can hold both, one texture because the web client's
	/// shaders have no slot left for another. Chosen for each picture (<see cref="Use"/>), which costs no other a new import,
	/// as an AssetPostprocessor would. Without a mask the whole picture is skin.
	/// </remarks>
	[ScriptedImporter(1, new string[0], new[] { "jpg" })]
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

		public override void OnImportAsset(AssetImportContext ctx)
		{
			string maskPath = MaskPath(ctx.assetPath);
			Texture2D picture = Read(ctx.assetPath), mask = null;
			if (maskPath != null)
			{
				ctx.DependsOnSourceAsset(maskPath);
				mask = File.Exists(maskPath) ? Read(maskPath) : null;
			}
			int width = picture.width, height = picture.height;
			Color32[] colours = picture.GetPixels32();
			if (mask != null)
			{
				Color32[] skin = mask.GetPixels32();
				int across = mask.width, up = mask.height;
				for (int y = 0; y < height; y++)
				{
					float v = Mathf.Clamp((y + 0.5f) * up / height - 0.5f, 0f, up - 1);
					int y0 = (int)v, y1 = Mathf.Min(y0 + 1, up - 1);
					for (int x = 0; x < width; x++)
					{
						float u = Mathf.Clamp((x + 0.5f) * across / width - 0.5f, 0f, across - 1);
						int x0 = (int)u, x1 = Mathf.Min(x0 + 1, across - 1);
						float low = Mathf.Lerp(skin[y0 * across + x0].r, skin[y0 * across + x1].r, u - x0);
						float high = Mathf.Lerp(skin[y1 * across + x0].r, skin[y1 * across + x1].r, u - x0);
						colours[y * width + x].a = (byte)Mathf.RoundToInt(Mathf.Lerp(low, high, v - y0));
					}
				}
			}
			DestroyImmediate(picture);
			DestroyImmediate(mask);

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

		private static Texture2D Read(string path)
		{
			var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			texture.LoadImage(File.ReadAllBytes(path));
			return texture;
		}
	}
}
#endif
