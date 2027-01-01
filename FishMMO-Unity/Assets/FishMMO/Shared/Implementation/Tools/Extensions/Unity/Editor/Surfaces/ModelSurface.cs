#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Gives a model's material the surface its picture shows (<see cref="ModelSurfaceImporter"/>). Every importer of a model calls
	/// <see cref="Dress"/>, so a new one has it with nothing to set by hand.
	/// </summary>
	public static class ModelSurface
	{
		/// <summary>Where every model's picture is.</summary>
		public const string Folder = "Assets/Prefabs/Client/Models";
		/// <summary>The keyword of a material that reads a surface map, and the map's name in it (FishWeatherLit).</summary>
		public const string Keyword = "_FISH_SURFACE_MAP", Property = "_FishSurfaceMap";
		/// <summary>How smooth a material is that has no such map: almost matt. Glossier, anything reads as plastic.</summary>
		public const float MattSmoothness = 0.15f;

		internal static readonly string[] PictureEnds = { "_BaseColor.jpg", "_BaseColor.png" };

		/// <summary>The surface file of a picture, or null for a file that is not named as one.</summary>
		public static string PathOf(string picturePath)
		{
			string end = PictureEnds.FirstOrDefault(picturePath.EndsWith);
			return end == null ? null : picturePath.Substring(0, picturePath.Length - end.Length) + "." + ModelSurfaceImporter.Extension;
		}

		[DashboardTool(DashboardToolAttribute.Maintenance, "Refresh Model Surfaces", Section = "Characters", Order = 5, Tooltip = "Gives every character, creature, armour and held model's material the relief, smoothness, metal and shade its picture shows. The importers above do it for the models they import; this does it for all without importing them again.")]
		public static void Run()
		{
			int dressed = 0;
			var pictures = new Dictionary<string, string>();
			foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (PathOf(path) != null)
				{
					pictures[guid] = path;
				}
			}
			foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
			{
				var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
				string picture = material.HasProperty("_BaseMap") ? AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap")) : null;
				if (!string.IsNullOrEmpty(picture) && pictures.ContainsValue(picture) && Dress(material, picture))
				{
					dressed++;
				}
			}
			AssetDatabase.SaveAssets();
			Debug.Log($"[Model surfaces] {dressed} material(s) wear their surface, from {pictures.Count} picture(s).");
		}

		/// <summary>
		/// Gives a material the surface map of the picture it draws, made when there is none yet. Its settings are guessed then, and
		/// kept when they are there.
		/// </summary>
		/// <param name="kind">What most of the model is made of; null to go by where its files are and what they are called.</param>
		/// <returns>False when the picture is not named as one, or the material's shader reads no such map.</returns>
		public static bool Dress(Material material, string picturePath, ModelMatter? kind = null)
		{
			string path = picturePath != null ? PathOf(picturePath) : null;
			if (path == null || !material.HasProperty(Property))
			{
				return false;
			}
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "The settings are in this file's Inspector.\n");
				AssetDatabase.ImportAsset(path);
				var made = (ModelSurfaceImporter)AssetImporter.GetAtPath(path);
				Guess(made, picturePath, kind);
				EditorUtility.SetDirty(made);
				made.SaveAndReimport();
			}
			var importer = AssetImporter.GetAtPath(path) as ModelSurfaceImporter;
			var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
			if (importer == null || map == null)
			{
				return false;
			}
			bool skin = material.HasProperty("_FishSkin") && material.GetFloat("_FishSkin") > 0.5f;
			bool metal = !skin && importer.MayHoldMetal;
			Texture2D picture = metal ? SkinPictureImporter.UseMetal(picturePath) : null;

			bool changed = false;
			void Texture(string name, Texture value)
			{
				if (material.GetTexture(name) != value)
				{
					material.SetTexture(name, value);
					changed = true;
				}
			}
			void Number(string name, float value)
			{
				if (!Mathf.Approximately(material.GetFloat(name), value))
				{
					material.SetFloat(name, value);
					changed = true;
				}
			}
			if (picture != null)
			{
				Texture("_BaseMap", picture);
				Texture("_MainTex", picture);
			}
			Texture(Property, map);
			// The picture's alpha says where the metal is; without one it reads as metal all over.
			Number("_Metallic", metal ? 1f : 0f);
			Number("_Smoothness", MattSmoothness);
			if (!material.IsKeywordEnabled(Keyword))
			{
				material.EnableKeyword(Keyword);
				changed = true;
			}
			if (changed)
			{
				EditorUtility.SetDirty(material);
			}
			return true;
		}

		/// <summary>What a model is made of, by where its files are and what they are called.</summary>
		private static void Guess(ModelSurfaceImporter to, string picturePath, ModelMatter? kind)
		{
			string name = Name(picturePath);
			bool head = name.EndsWith("_Head"), held = picturePath.StartsWith(Folder + "/Held/"), armour = picturePath.StartsWith(Folder + "/Armor/");
			bool Called(params string[] words) => words.Any(word => name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0);
			string mask = SkinPictureImporter.MaskPath(picturePath);
			if (mask != null && File.Exists(mask))
			{
				to.Kind = ModelMatter.Skin;
				to.NotSkin = head ? ModelMatter.Eye : ModelMatter.Cloth;
				// A body's picture is large for its underclothes' sake; its skin has nothing finer to show.
				to.MaxSize = 1024;
				string body = Path.GetDirectoryName(picturePath).Replace('\\', '/') + "/" + name;
				to.Mesh = !head ? "!" + SkeletonBones.BodyHead : File.Exists(body + ".fbx") ? "" : SkeletonBones.BodyHead;
			}
			else if (armour)
			{
				bool metal = Called("Plate", "Mail", "Chain", "Scale", "Brass", "Iron", "Steel", "Bronze"), leather = Called("Leather", "Hide", "Fur");
				to.Kind = kind ?? (metal ? ModelMatter.Metal : leather ? ModelMatter.Leather : ModelMatter.Cloth);
				to.FindLeather = to.Kind == ModelMatter.Cloth;
				if (metal)
				{
					// Mostly metal is still found by its colour: the straps and the lining are not.
					to.Kind = ModelMatter.Leather;
					to.FindMetal = true;
				}
				else
				{
					to.FindMetal = leather;
				}
			}
			else if (held)
			{
				to.Kind = kind ?? ModelMatter.Wood;
				to.FindMetal = !Called("Torch", "Staff", "Wand", "Bow");
			}
			else
			{
				to.Kind = kind ?? ModelMatter.Fur;
			}
		}

		private static string Name(string picturePath)
		{
			string file = Path.GetFileName(picturePath);
			return file.Substring(0, file.Length - PictureEnds.First(file.EndsWith).Length);
		}

		/// <summary>The models beside a picture that wear it: its own, a set's pieces, or the body a head's is part of.</summary>
		internal static IEnumerable<string> ModelsOf(string picturePath)
		{
			string name = Name(picturePath);
			string[] models = Directory.GetFiles(Path.GetDirectoryName(picturePath), "*.fbx").Select(path => path.Replace('\\', '/')).OrderBy(path => path, System.StringComparer.Ordinal).ToArray();
			string own = models.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == name);
			if (own != null)
			{
				return new[] { own };
			}
			string[] pieces = models.Where(path => Path.GetFileName(path).StartsWith(name + "_")).ToArray();
			return pieces.Length > 0 ? pieces : models.Where(path => name.StartsWith(Path.GetFileNameWithoutExtension(path) + "_"));
		}

		/// <summary>A picture's texels, halved until it is no wider than asked.</summary>
		internal static Color32[] Read(string path, int widest, out int width, out int height)
		{
			var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			texture.LoadImage(File.ReadAllBytes(path));
			Color32[] texels = texture.GetPixels32();
			width = texture.width;
			height = texture.height;
			Object.DestroyImmediate(texture);
			while (Mathf.Max(width, height) > Mathf.Max(widest, 4))
			{
				int across = width / 2, up = height / 2, wide = width;
				Color32[] from = texels;
				var half = new Color32[across * up];
				System.Threading.Tasks.Parallel.For(0, up, y =>
				{
					for (int x = 0; x < across; x++)
					{
						int at = y * 2 * wide + x * 2;
						Color32 a = from[at], b = from[at + 1], c = from[at + wide], d = from[at + wide + 1];
						half[y * across + x] = new Color32((byte)((a.r + b.r + c.r + d.r + 2) / 4), (byte)((a.g + b.g + c.g + d.g + 2) / 4), (byte)((a.b + b.b + c.b + d.b + 2) / 4), (byte)((a.a + b.a + c.a + d.a + 2) / 4));
					}
				});
				texels = half;
				width = across;
				height = up;
			}
			return texels;
		}

		/// <summary>A mask or a map's texels, as many as the picture has.</summary>
		internal static Color32[] ReadAs(string path, int width, int height)
		{
			Color32[] from = Read(path, int.MaxValue, out int across, out int up);
			if (across == width && up == height)
			{
				return from;
			}
			var to = new Color32[width * height];
			System.Threading.Tasks.Parallel.For(0, height, y =>
			{
				float v = Mathf.Clamp((y + 0.5f) * up / height - 0.5f, 0f, up - 1);
				int y0 = (int)v, y1 = Mathf.Min(y0 + 1, up - 1);
				for (int x = 0; x < width; x++)
				{
					float u = Mathf.Clamp((x + 0.5f) * across / width - 0.5f, 0f, across - 1);
					int x0 = (int)u, x1 = Mathf.Min(x0 + 1, across - 1);
					to[y * width + x] = Color32.Lerp(Color32.Lerp(from[y0 * across + x0], from[y0 * across + x1], u - x0), Color32.Lerp(from[y1 * across + x0], from[y1 * across + x1], u - x0), v - y0);
				}
			});
			return to;
		}
	}
}
#endif
