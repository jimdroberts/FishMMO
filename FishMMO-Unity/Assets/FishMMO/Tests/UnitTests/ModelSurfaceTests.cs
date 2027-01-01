using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What a model is made of can be seen: each model's material reads the relief, smoothness, metal and shade worked out from its
	/// picture, within what a browser can bind, and the working out makes relief of fine detail only.
	/// </summary>
	[TestFixture]
	public class ModelSurfaceTests
	{
		private const int Size = 64;
		private const string Scratch = "Assets/ModelSurfaceTestScratch";

		[TearDown]
		public void TearDown() => AssetDatabase.DeleteAsset(Scratch);

		private static IEnumerable<string> Materials()
		{
			return AssetDatabase.FindAssets("t:Material", new[] { ModelSurface.Folder })
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => AssetDatabase.LoadAssetAtPath<Material>(path).shader.name == "FishMMO/Weather Lit");
		}

		[TestCaseSource(nameof(Materials))]
		public void AModelsMaterialWearsTheSurfaceOfItsPicture(string path)
		{
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			string picture = AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap"));
			var map = material.GetTexture(ModelSurface.Property) as Texture2D;
			Assert.That(map, Is.Not.Null, "a material without a surface map is one flat gloss, which reads as plastic");
			Assert.That(AssetDatabase.GetAssetPath(map), Is.EqualTo(ModelSurface.PathOf(picture)), "its own picture's");
			Assert.That(material.IsKeywordEnabled(ModelSurface.Keyword), Is.True);
			Assert.That(material.GetFloat("_Smoothness"), Is.LessThanOrEqualTo(0.2f), "matt where the map is not read");
			bool skin = material.GetFloat("_FishSkin") > 0.5f, metal = material.GetFloat("_Metallic") > 0f;
			Assert.That(metal && (skin || !(AssetImporter.GetAtPath(picture) is SkinPictureImporter)), Is.False,
				"metal is where the picture's alpha says: a picture imported without one is metal all over");
			Assert.That(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(map.graphicsFormat), Is.False, "numbers, not colours");
			Assert.That(map.format, Is.EqualTo(TextureFormat.BC7), "four numbers of their own: DXT5 smears three of them into squares");
			Assert.That(map.mipmapCount, Is.GreaterThan(1));
			Assert.That(map.filterMode, Is.Not.EqualTo(FilterMode.Point), "hard texels show as squares in the light");
			Assert.That(map.wrapMode, Is.EqualTo(material.GetTexture("_BaseMap").wrapMode), "a picture that repeats past its edge");
			Assert.That(map.width, Is.LessThanOrEqualTo(2048));
		}

		[Test]
		public void TheBrowserBindsOnePictureAndOneSurface()
		{
			var shader = Shader.Find("FishMMO/Weather Lit");
			var data = ShaderUtil.GetShaderData(shader).GetSubshader(0);
			var keywords = new[]
			{
				ModelSurface.Keyword, "_CLUSTER_LIGHT_LOOP", "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT",
				"_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS", "_SCREEN_SPACE_OCCLUSION", "_LIGHT_LAYERS", "_LIGHT_COOKIES",
			};
			int lit = 0;
			for (int i = 0; i < data.PassCount; i++)
			{
				ShaderData.Pass pass = data.GetPass(i);
				if (pass.Name == "Meta" || pass.Name == "Universal2D")
				{
					continue;
				}
				ShaderData.VariantCompileInfo made = pass.CompileVariant(ShaderType.Vertex, keywords, ShaderCompilerPlatform.WebGPU, BuildTarget.WebGL);
				Assert.That(made.Success, Is.True, pass.Name + ": " + string.Join("\n", made.Messages.Select(message => message.message)));
				string[] textures = made.TextureBindings.Select(texture => texture.Name).ToArray();
				Debug.Log($"[Model surface] {pass.Name}: {textures.Length} textures: {string.Join(", ", textures)}");
				Assert.That(textures.Length, Is.LessThanOrEqualTo(32), pass.Name + ": the browser loses the whole shader past 32");
				if (pass.Name == "ForwardLit")
				{
					lit++;
					Assert.That(textures, Does.Contain("_BaseMap").And.Contain(ModelSurface.Property));
					Assert.That(textures, Has.None.EqualTo("_BumpMap").And.None.EqualTo("_MetallicGlossMap").And.None.EqualTo("_OcclusionMap"));
				}
			}
			Assert.That(lit, Is.EqualTo(1));
		}

		private static Color32[] Picture(Func<int, int, float> grey)
		{
			var texels = new Color32[Size * Size];
			for (int i = 0; i < texels.Length; i++)
			{
				byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(grey(i % Size, i / Size)) * 255f);
				texels[i] = new Color32(v, v, v, 255);
			}
			return texels;
		}

		private static ModelSurfaceRecipe Plain(ModelMatter kind = ModelMatter.Cloth) => new ModelSurfaceRecipe { Kind = kind, Grain = 0f };

		private static float Lean(Color32 texel) => Mathf.Max(Mathf.Abs(texel.r - 127.5f), Mathf.Abs(texel.g - 127.5f)) / 127.5f;

		[Test]
		public void LightPaintedAcrossAPictureIsNotRelief()
		{
			Color32[] made = ModelSurfaceMaker.Make(Picture((x, y) => 0.2f + 0.6f * x / Size), null, ModelSurfaceLayout.Flat(Size, Size), Plain());
			// Not at its rim, where a blur has only one side to go by.
			for (int y = 24; y < 40; y++)
			{
				for (int x = 24; x < 40; x++)
				{
					Assert.That(Lean(made[y * Size + x]), Is.LessThan(0.04f), $"at {x}, {y}");
				}
			}
		}

		[Test]
		public void ACreaseIsAHollow()
		{
			Color32[] made = ModelSurfaceMaker.Make(Picture((x, y) => Mathf.Abs(x - 32) <= 1 ? 0.3f : 0.6f), null, ModelSurfaceLayout.Flat(Size, Size), Plain());
			Color32 left = made[32 * Size + 30], right = made[32 * Size + 34], bottom = made[32 * Size + 32], away = made[32 * Size + 8];
			Assert.That(left.r, Is.GreaterThan(140), "the left bank leans to the right, into the crease");
			Assert.That(right.r, Is.LessThan(115), "the right bank leans to the left");
			Assert.That(bottom.a, Is.LessThan(away.a), "it sees less of the sky");
			Assert.That(bottom.b, Is.LessThan(away.b), "nothing rubs it smooth");
		}

		[Test]
		public void ReliefStopsAtAnIslandsEdge()
		{
			ModelSurfaceLayout layout = ModelSurfaceLayout.Flat(Size, Size);
			for (int i = 0; i < layout.Island.Length; i++)
			{
				layout.Island[i] = i % Size < 32 ? 1 : 2;
			}
			Color32[] made = ModelSurfaceMaker.Make(Picture((x, y) => x < 32 ? 0.2f : 0.8f), null, layout, Plain());
			Assert.That(made.Max(Lean), Is.LessThan(0.03f), "two parts of a model side by side in its picture are not a step");
		}

		[Test]
		public void KindsTakeTheLightApart()
		{
			Color32[] picture = Picture((x, y) => 0.5f);
			for (int i = 0; i < picture.Length; i++)
			{
				if (i % Size >= 32)
				{
					picture[i] = new Color32(120, 70, 30, 255);
				}
			}
			var recipe = new ModelSurfaceRecipe { Kind = ModelMatter.Wood, Grain = 0f, FindMetal = true };
			Color32[] made = ModelSurfaceMaker.Make(picture, null, ModelSurfaceLayout.Flat(Size, Size), recipe);
			float[] metal = ModelSurfaceMaker.Metal(picture, null, Size, Size, recipe);
			Assert.That(metal[32 * Size + 8], Is.EqualTo(1f).Within(0.01f), "bare grey is metal");
			Assert.That(metal[32 * Size + 56], Is.EqualTo(0f).Within(0.01f), "brown is not");
			Assert.That(made[32 * Size + 8].b, Is.GreaterThan(made[32 * Size + 56].b + 40), "and smoother than wood");
			Assert.That(ModelSurfaceMaker.Metal(picture, null, Size, Size, Plain()), Is.Null, "nothing is metal where none was asked for");
		}

		[Test]
		public void AMapMadeByHandIsUsedAsItIs()
		{
			var hand = new Color32[Size * Size];
			Array.Fill(hand, new Color32(200, 90, 0, 255));
			ModelSurfaceRecipe recipe = Plain();
			recipe.Normal = hand;
			recipe.Roughness = hand;
			Color32 made = ModelSurfaceMaker.Make(Picture((x, y) => (x + y) % 7 / 7f), null, ModelSurfaceLayout.Flat(Size, Size), recipe)[1000];
			Assert.That(made.r, Is.EqualTo(200).Within(1));
			Assert.That(made.g, Is.EqualTo(90).Within(1));
			Assert.That(made.b, Is.EqualTo(55).Within(1));
		}

		[Test]
		public void ANewModelsMaterialNeedsNothingSetByHand()
		{
			AssetDatabase.CreateFolder("Assets", Path.GetFileName(Scratch));
			string picture = Scratch + "/New Thing_BaseColor.jpg";
			var texture = new Texture2D(Size, Size);
			texture.SetPixels32(Picture((x, y) => 0.4f + (x + y) % 5 * 0.05f));
			File.WriteAllBytes(picture, texture.EncodeToJPG());
			Object.DestroyImmediate(texture);
			AssetDatabase.ImportAsset(picture);
			var material = new Material(Shader.Find("FishMMO/Weather Lit"));
			AssetDatabase.CreateAsset(material, Scratch + "/New Thing.mat");
			Assert.That(ModelSurface.Dress(material, picture, ModelMatter.Leather), Is.True);
			Assert.That(material.GetTexture(ModelSurface.Property), Is.Not.Null);
			Assert.That(material.IsKeywordEnabled(ModelSurface.Keyword), Is.True);
			var made = (ModelSurfaceImporter)AssetImporter.GetAtPath(ModelSurface.PathOf(picture));
			Assert.That(made.Kind, Is.EqualTo(ModelMatter.Leather));

			// What an author sets stays.
			made.Relief = 2f;
			EditorUtility.SetDirty(made);
			made.SaveAndReimport();
			ModelSurface.Dress(material, picture, ModelMatter.Fur);
			made = (ModelSurfaceImporter)AssetImporter.GetAtPath(ModelSurface.PathOf(picture));
			Assert.That(made.Relief, Is.EqualTo(2f));
			Assert.That(made.Kind, Is.EqualTo(ModelMatter.Leather));
		}
	}
}
