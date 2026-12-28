#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A small drawing of a kit: a hall, a cavern or a hollow under the sky, in the kit's own colours and by the light of its
	/// fires. Drawn from the recipe, so it is there before the kit is made.
	/// </summary>
	public sealed class DungeonKitPicture : VisualElement
	{
		private static readonly Color Dark = new Color(0.05f, 0.05f, 0.06f);
		private KitRecipe recipe;

		public DungeonKitPicture()
		{
			AddToClassList("dungeons-picture");
			pickingMode = PickingMode.Ignore;
			generateVisualContent += Draw;
		}

		public void Show(KitRecipe shown)
		{
			recipe = shown;
			MarkDirtyRepaint();
		}

		private void Draw(MeshGenerationContext context)
		{
			float w = contentRect.width, h = contentRect.height;
			if (recipe == null || !(w > 4f) || !(h > 4f))
			{
				return;
			}
			Color floor = Of(DungeonSurface.Floor), wall = Of(DungeonSurface.Wall), ceiling = Of(DungeonSurface.Ceiling), trim = Of(DungeonSurface.Trim), rock = Of(DungeonSurface.Rock);
			Color fire = Opaque(new Color(1f, 0.72f, 0.4f) * recipe.Fire);
			Painter2D p = context.painter2D;
			Vector2 At(float x, float y) => new Vector2(x * w, y * h);
			// The far wall is lit by the fire on it, the near edges lie in the dark.
			Color lit = Opaque(Color.Lerp(wall, wall * fire * 1.25f, 0.6f)), dark = Shade(wall, 0.5f);
			if (recipe.Form == SpaceForm.Built)
			{
				Fill(p, Shade(ceiling, 0.55f), At(0f, 0f), At(1f, 0f), At(0.76f, 0.24f), At(0.24f, 0.24f));
				Fill(p, Shade(floor, 0.8f), At(0f, 1f), At(1f, 1f), At(0.76f, 0.7f), At(0.24f, 0.7f));
				Fill(p, dark, At(0f, 0f), At(0.24f, 0.24f), At(0.24f, 0.7f), At(0f, 1f));
				Fill(p, dark, At(1f, 0f), At(0.76f, 0.24f), At(0.76f, 0.7f), At(1f, 1f));
				Fill(p, lit, At(0.24f, 0.24f), At(0.76f, 0.24f), At(0.76f, 0.7f), At(0.24f, 0.7f));
				Color stone = Shade(trim, 0.85f);
				Fill(p, stone, At(0.1f, 0.1f), At(0.16f, 0.16f), At(0.16f, 0.8f), At(0.1f, 0.87f));
				Fill(p, stone, At(0.9f, 0.1f), At(0.84f, 0.16f), At(0.84f, 0.8f), At(0.9f, 0.87f));
				Fill(p, stone, At(0.42f, 0.7f), At(0.42f, 0.46f), At(0.46f, 0.38f), At(0.5f, 0.36f), At(0.54f, 0.38f), At(0.58f, 0.46f), At(0.58f, 0.7f));
				Fill(p, Dark, At(0.445f, 0.7f), At(0.445f, 0.47f), At(0.475f, 0.41f), At(0.5f, 0.395f), At(0.525f, 0.41f), At(0.555f, 0.47f), At(0.555f, 0.7f));
			}
			else if (recipe.Form == SpaceForm.Cave)
			{
				Fill(p, Shade(rock, 0.3f), At(0f, 0f), At(1f, 0f), At(1f, 1f), At(0f, 1f));
				Fill(p, lit, At(0.12f, 0.8f), At(0.08f, 0.5f), At(0.2f, 0.26f), At(0.36f, 0.2f), At(0.42f, 0.3f), At(0.48f, 0.17f), At(0.62f, 0.15f), At(0.68f, 0.27f), At(0.78f, 0.22f),
					At(0.92f, 0.46f), At(0.9f, 0.8f));
				Fill(p, Shade(floor, 0.85f), At(0.05f, 1f), At(0.12f, 0.78f), At(0.34f, 0.7f), At(0.66f, 0.72f), At(0.9f, 0.78f), At(0.96f, 1f));
				Fill(p, Shade(trim, 0.7f), At(0.2f, 0.84f), At(0.24f, 0.6f), At(0.28f, 0.84f));
				Fill(p, Shade(trim, 0.6f), At(0.72f, 0.88f), At(0.78f, 0.56f), At(0.84f, 0.88f));
				Fill(p, Dark, At(0.46f, 0.72f), At(0.44f, 0.58f), At(0.52f, 0.5f), At(0.6f, 0.58f), At(0.59f, 0.73f));
			}
			else
			{
				Fill(p, new Color(0.45f, 0.56f, 0.68f), At(0f, 0f), At(1f, 0f), At(1f, 0.6f), At(0f, 0.6f));
				Fill(p, Shade(wall, 0.95f), At(0f, 0.12f), At(0.14f, 0.16f), At(0.24f, 0.36f), At(0.4f, 0.4f), At(0.5f, 0.46f), At(0.62f, 0.4f), At(0.74f, 0.34f), At(0.86f, 0.14f), At(1f, 0.1f),
					At(1f, 0.72f), At(0f, 0.72f));
				Fill(p, Shade(wall, 0.7f), At(0f, 0.12f), At(0.14f, 0.16f), At(0.2f, 0.72f), At(0f, 0.8f));
				Fill(p, Shade(wall, 0.75f), At(1f, 0.1f), At(0.86f, 0.14f), At(0.8f, 0.72f), At(1f, 0.8f));
				Fill(p, floor, At(0f, 1f), At(0f, 0.76f), At(0.24f, 0.66f), At(0.76f, 0.66f), At(1f, 0.76f), At(1f, 1f));
				Fill(p, Of(DungeonSurface.Steps), At(0.36f, 1f), At(0.46f, 0.67f), At(0.56f, 0.67f), At(0.68f, 1f));
				return;
			}
			Flame(p, At(0.35f, 0.42f), h, fire);
			Flame(p, At(0.65f, 0.42f), h, fire);
		}

		private static void Flame(Painter2D painter, Vector2 at, float height, Color fire)
		{
			painter.fillColor = new Color(fire.r, fire.g, fire.b, 0.22f);
			painter.BeginPath();
			painter.Arc(at, height * 0.15f, 0f, 360f);
			painter.Fill();
			painter.fillColor = fire;
			painter.BeginPath();
			painter.Arc(at, height * 0.035f, 0f, 360f);
			painter.Fill();
		}

		private Color Of(DungeonSurface surface) => DungeonKitBook.Colour(recipe, surface, DungeonLookColours.Of);

		private static Color Opaque(Color colour) => new Color(Mathf.Clamp01(colour.r), Mathf.Clamp01(colour.g), Mathf.Clamp01(colour.b), 1f);

		private static Color Shade(Color colour, float light) => Opaque(colour * light);

		private static void Fill(Painter2D painter, Color colour, params Vector2[] corners)
		{
			painter.fillColor = colour;
			painter.BeginPath();
			painter.MoveTo(corners[0]);
			for (int i = 1; i < corners.Length; i++)
			{
				painter.LineTo(corners[i]);
			}
			painter.ClosePath();
			painter.Fill();
		}
	}

	/// <summary>What colour the generated art's materials and ground layers are, all in all. Each is read once.</summary>
	public static class DungeonLookColours
	{
		private const string Materials = FishMMO.Shared.WorldDesign.ProceduralArtCatalogue.MaterialsFolder + "/";
		private static readonly Dictionary<string, Color?> known = new Dictionary<string, Color?>(StringComparer.Ordinal);
		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap");

		/// <summary>The file of a look as a recipe names it.</summary>
		public static string PathOf(string look) => look.StartsWith("Assets/", StringComparison.Ordinal) ? look : Materials + look + ".mat";

		/// <summary>The colour of a look, or null when its art is not there.</summary>
		public static Color? Of(string look)
		{
			if (string.IsNullOrEmpty(look))
			{
				return null;
			}
			if (known.TryGetValue(look, out Color? colour))
			{
				return colour;
			}
			UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(PathOf(look));
			colour = asset is Material material ? Of(material) : asset is TerrainLayer layer ? Average(layer.diffuseTexture) : null;
			if (colour != null)
			{
				// What is not there yet is looked for again.
				known[look] = colour;
			}
			return colour;
		}

		private static Color Of(Material material)
		{
			Color colour = material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Color.white;
			Color? painted = material.HasProperty(BaseMap) ? Average(material.GetTexture(BaseMap)) : null;
			return painted.HasValue ? colour * painted.Value : colour;
		}

		/// <summary>A texture's colour as a whole: its smallest mip, drawn on one pixel.</summary>
		private static Color? Average(Texture texture)
		{
			if (texture == null || texture.dimension != UnityEngine.Rendering.TextureDimension.Tex2D)
			{
				return null;
			}
			RenderTexture before = RenderTexture.active, one = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
			Graphics.Blit(texture, one);
			RenderTexture.active = one;
			var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
			read.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
			Color colour = read.GetPixel(0, 0);
			RenderTexture.active = before;
			RenderTexture.ReleaseTemporary(one);
			UnityEngine.Object.DestroyImmediate(read);
			colour.a = 1f;
			return colour;
		}
	}
}
#endif
