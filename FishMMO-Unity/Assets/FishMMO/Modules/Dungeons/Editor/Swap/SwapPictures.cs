#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Reads pictures of any kind, however they are imported, and packs them the way dungeons are drawn: colour, bumps, and one of
	/// how open and how smooth a place is. The packed ones are working files of the project and are made again when they are gone.
	/// </summary>
	internal static class SwapPictures
	{
		private const string Folder = "Library/FishMMO/KitOwn";
		/// <summary>Raise it with how pictures are packed.</summary>
		private const int Version = 1;
		private const int ColourSide = 1024, MaskSide = 512, MostRead = 2048;

		// ── Reading ───────────────────────────────────────────────────

		/// <summary>A picture's bytes as they were painted, <paramref name="side"/> square, from the foot up; null when it cannot be read.</summary>
		public static Color32[] Pixels(Texture texture, int side)
		{
			if (texture == null)
			{
				return null;
			}
			Color[] read = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null ? Drawn(texture, out int wide, out int high) : FromFile(texture, out wide, out high);
			return read != null ? KitTextures.Resize(read, wide, high, side) : null;
		}

		private static Color[] Drawn(Texture texture, out int wide, out int high)
		{
			wide = Mathf.Min(texture.width, MostRead);
			high = Mathf.Min(texture.height, MostRead);
			bool encoded = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
			RenderTexture was = RenderTexture.active, on = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, encoded ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
			var copy = new Texture2D(wide, high, TextureFormat.RGBA32, false, true);
			try
			{
				Graphics.Blit(texture, on);
				RenderTexture.active = on;
				copy.ReadPixels(new Rect(0f, 0f, wide, high), 0, 0);
				return copy.GetPixels();
			}
			finally
			{
				RenderTexture.active = was;
				RenderTexture.ReleaseTemporary(on);
				Object.DestroyImmediate(copy);
			}
		}

		/// <summary>Without a graphics card only what lies in the project as a picture file can be read.</summary>
		private static Color[] FromFile(Texture texture, out int wide, out int high)
		{
			wide = high = 0;
			string path = AssetDatabase.GetAssetPath(texture), kind = Path.GetExtension(path).ToLowerInvariant();
			if ((kind != ".png" && kind != ".jpg" && kind != ".jpeg") || !File.Exists(path))
			{
				return null;
			}
			var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
			try
			{
				if (!copy.LoadImage(File.ReadAllBytes(path)))
				{
					return null;
				}
				wide = copy.width;
				high = copy.height;
				return copy.GetPixels();
			}
			finally
			{
				Object.DestroyImmediate(copy);
			}
		}

		/// <summary>A picture of bumps as directions, whichever way it is stored.</summary>
		public static Vector3[] Bumps(Texture texture, int side, bool turned)
		{
			Color32[] read = Pixels(texture, side);
			if (read == null)
			{
				return null;
			}
			// One imported as bumps may keep its first number in alpha.
			bool split = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null
				&& !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap);
			var bumps = new Vector3[read.Length];
			Parallel.For(0, read.Length, i =>
			{
				Color32 c = read[i];
				float x = (split ? c.r * c.a / 255f : c.r) / 127.5f - 1f, y = (c.g / 127.5f - 1f) * (turned ? -1f : 1f);
				bumps[i] = new Vector3(x, y, Mathf.Sqrt(Mathf.Max(0.01f, 1f - x * x - y * y))).normalized;
			});
			return bumps;
		}

		// ── A model's own materials ───────────────────────────────────

		private static readonly string[] ColourNames = { "_BaseMap", "_MainTex", "_BaseColorMap", "baseColorTexture", "_BaseColorTexture", "_Albedo" },
			BumpNames = { "_BumpMap", "_NormalMap", "normalTexture", "_NormalTexture" }, OpenNames = { "_OcclusionMap", "occlusionTexture", "_OcclusionTexture" },
			GlowNames = { "_EmissionMap", "emissiveTexture", "_EmissiveColorMap", "_EmissionTexture" }, TintNames = { "_BaseColor", "_Color", "baseColorFactor" }, GlowTints = { "_EmissionColor", "emissiveFactor", "_EmissiveColor" };

		private static string Has(Material material, string[] names, bool picture)
		{
			foreach (string name in names)
			{
				if (material.HasProperty(name) && (!picture || material.GetTexture(name) != null))
				{
					return name;
				}
			}
			return null;
		}

		private static Texture Map(Material material, params string[] names)
		{
			string name = Has(material, names, true);
			return name != null ? material.GetTexture(name) : null;
		}

		private static float Number(Material material, float otherwise, params string[] names)
		{
			foreach (string name in names)
			{
				if (material.HasProperty(name))
				{
					return material.GetFloat(name);
				}
			}
			return otherwise;
		}

		/// <summary>
		/// The pictures that lie beside a model and are called as its material or the model itself is, or are the only ones there;
		/// null when there are none, or when nobody could say which are meant.
		/// </summary>
		private static PictureSwap Beside(Material material)
		{
			string path = AssetDatabase.GetAssetPath(material);
			if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
			{
				return null;
			}
			string Plain(string name) => name.Trim(' ', '_', '-', '.').ToLowerInvariant();
			var sets = new Dictionary<string, List<Object>>();
			foreach (Texture2D picture in In(Path.GetDirectoryName(path).Replace('\\', '/')))
			{
				string stem = Plain(Stem(picture.name));
				if (!sets.TryGetValue(stem, out List<Object> set))
				{
					sets.Add(stem, set = new List<Object>());
				}
				set.Add(picture);
			}
			if (!sets.TryGetValue(Plain(material.name), out List<Object> own) && !sets.TryGetValue(Plain(Path.GetFileNameWithoutExtension(path)), out own) && sets.Count == 1)
			{
				own = new List<List<Object>>(sets.Values)[0];
			}
			var found = new PictureSwap();
			return own != null && Gather(own, found) ? found : null;
		}

		/// <summary>What a material shows, as a look dungeons can draw.</summary>
		public static KitLook Look(Material material, List<string> notes)
		{
			if (material == null)
			{
				return new KitLook { Name = "Plain", Tint = new Color(0.6f, 0.6f, 0.6f), Tiling = Vector2.one, Smoothness = 0.25f };
			}
			if (material.IsKeywordEnabled(WorldDesign.ProceduralArtLookArrays.Keyword))
			{
				// One of the project's own: its pictures are cut already.
				KitLook ours = KitLook.Read(material);
				ours.Name = material.name;
				if (material.HasProperty("_DungeonTiling"))
				{
					ours.Tiling = material.GetVector("_DungeonTiling");
				}
				return ours;
			}
			string shown = Has(material, ColourNames, true), tint = Has(material, TintNames, false), glowTint = Has(material, GlowTints, false);
			Texture colour = shown != null ? material.GetTexture(shown) : null, bumps = Map(material, BumpNames), open = Map(material, OpenNames), glow = Map(material, GlowNames);
			Texture packed = Map(material, "_MaskMap"), gltf = Map(material, "metallicRoughnessTexture", "_MetallicRoughnessTexture"), metal = Map(material, "_MetallicGlossMap");
			float smooth = Number(material, 0.3f, "_Smoothness", "_Glossiness"), rough = Number(material, 1f, "roughnessFactor", "_Roughness");
			bool inColour = material.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
			Texture gloss = packed ?? gltf ?? (inColour ? colour : metal);
			bool roughness = packed == null && gltf != null;
			PictureSwap beside = colour == null ? Beside(material) : null;
			bool own = false;
			if (beside != null)
			{
				// Its file names no picture, as many do not: those that lie beside it are its own.
				colour = beside.Colour;
				bumps = bumps != null ? bumps : beside.Normal;
				open = open != null ? open : beside.Occlusion;
				if (gloss == null && (beside.Packed != null || beside.Smoothness != null))
				{
					gloss = beside.Packed != null ? beside.Packed : beside.Smoothness;
					roughness = beside.Packed != null || beside.Rough;
					rough = smooth = 1f;
					own = true;
				}
			}
			if (gloss == null && material.HasProperty("roughnessFactor"))
			{
				smooth = 1f - rough;
			}
			Color glowing = glowTint != null && (material.IsKeywordEnabled("_EMISSION") || glowTint != "_EmissionColor") ? material.GetColor(glowTint) : Color.black;
			string stamp = Stamp(material.name, new[] { colour, bumps, open, glow, gloss, packed }, $"{roughness} {(gloss != null ? roughness ? rough : packed != null ? 1f : smooth : 0f):R}");
			var look = new KitLook
			{
				Name = material.name,
				Colour = Keep(stamp, "Colour", ColourSide, side => Opaque(Pixels(colour, side)), colour, notes),
				Normal = Keep(stamp, "Bumps", ColourSide, side => Stored(Bumps(bumps, side, beside != null && beside.Turned && bumps == beside.Normal)), bumps, notes),
				Mask = Keep(stamp, "Mask", MaskSide, side => own ? Mask(Pixels(open, side) ?? Channel(Pixels(beside.Packed, side), 0), Spread(Pixels(gloss, side), roughness), true, 1f) : Mask(Pixels(open ?? packed, side), Pixels(gloss, side), roughness, roughness ? rough : packed != null ? 1f : smooth), (Texture)open ?? gloss, notes),
				Tint = tint != null && beside == null ? material.GetColor(tint) : Color.white,
				Tiling = shown != null && !shown.EndsWith("Texture", StringComparison.Ordinal) ? material.GetTextureScale(shown) : Vector2.one,
				Smoothness = gloss != null ? 1f : smooth,
				Bump = Number(material, 1f, "_BumpScale", "_NormalScale"),
				Emission = glowing.maxColorComponent > 0.001f ? glowing : Color.black,
			};
			look.Tint.a = 1f;
			look.Emission.a = 1f;
			if (look.Glows && glow != null)
			{
				look.Glow = Keep(stamp, "Glow", ColourSide, side => Opaque(Pixels(glow, side)), glow, notes);
			}
			return look;
		}

		/// <summary>What pictures of one's own show in place of a kit's surface.</summary>
		public static KitLook Look(string name, PictureSwap swap, float metres)
		{
			string stamp = Stamp(name, new Texture[] { swap.Colour, swap.Normal, swap.Occlusion, swap.Smoothness, swap.Packed }, $"{swap.Rough} {swap.Turned}");
			return new KitLook
			{
				Name = name,
				Colour = Keep(stamp, "Colour", ColourSide, side => Opaque(Pixels(swap.Colour, side)), swap.Colour, null),
				Normal = Keep(stamp, "Bumps", ColourSide, side => Stored(Bumps(swap.Normal, side, swap.Turned)), swap.Normal, null),
				Mask = Keep(stamp, "Mask", MaskSide, side =>
				{
					Color32[] packed = Pixels(swap.Packed, side), open = Pixels(swap.Occlusion, side) ?? Channel(packed, 0), gloss = Pixels(swap.Smoothness, side);
					return Mask(open, Spread(gloss) ?? packed, gloss != null ? swap.Rough : true, 1f);
				}, (Texture)swap.Packed ?? (Texture)swap.Occlusion ?? swap.Smoothness, null),
				Tiling = Vector2.one / Mathf.Max(0.1f, metres),
				Smoothness = swap.Packed != null || swap.Smoothness != null ? 1f : 0.3f,
				Bump = 1f,
			};
		}

		// ── Packing ───────────────────────────────────────────────────

		private static string Stamp(string name, Texture[] pictures, string more)
		{
			string print = $"{Version} {name} {more}";
			foreach (Texture picture in pictures)
			{
				string path = picture != null ? AssetDatabase.GetAssetPath(picture) : string.Empty;
				print += $"|{path} {(picture != null ? picture.name : string.Empty)} {(path.Length > 0 ? AssetDatabase.GetAssetDependencyHash(path).ToString() : string.Empty)}";
			}
			return Hash128.Compute(print).ToString();
		}

		private static KitTile Keep(string stamp, string what, int side, Func<int, Color32[]> make, Texture from, List<string> notes)
		{
			if (from == null)
			{
				return default;
			}
			string path = $"{Folder}/{stamp} {what}.png";
			if (!File.Exists(path))
			{
				Color32[] made = make(side);
				if (made == null)
				{
					notes?.Add($"The picture '{from.name}' could not be read; a plain one is used.");
					return default;
				}
				var image = new Texture2D(side, side, TextureFormat.RGBA32, false, true);
				try
				{
					image.SetPixels32(made);
					Directory.CreateDirectory(Folder);
					File.WriteAllBytes(path, image.EncodeToPNG());
				}
				finally
				{
					Object.DestroyImmediate(image);
				}
			}
			return new KitTile(path, -1);
		}

		private static Color32[] Opaque(Color32[] map)
		{
			for (int i = 0; map != null && i < map.Length; i++)
			{
				map[i].a = 255;
			}
			return map;
		}

		private static Color32[] Stored(Vector3[] bumps) => bumps != null ? Array.ConvertAll(bumps, n => new Color32(Byte(n.x * 0.5f + 0.5f), Byte(n.y * 0.5f + 0.5f), Byte(n.z * 0.5f + 0.5f), 255)) : null;

		private static byte Byte(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x * 255f), 0, 255);

		/// <summary>One channel put where occlusion is read, the green.</summary>
		private static Color32[] Channel(Color32[] map, int channel) => map != null ? Array.ConvertAll(map, c => new Color32(0, channel == 0 ? c.r : c.g, 0, 255)) : null;

		/// <summary>A grey picture as how smooth it is, or how rough: in green for rough and alpha for smooth.</summary>
		private static Color32[] Spread(Color32[] map) => map != null ? Array.ConvertAll(map, c => new Color32(0, c.g, 0, c.a < 255 ? c.a : c.g)) : null;

		/// <summary>How rough each place is, from a picture of that or of how smooth it is.</summary>
		private static Color32[] Spread(Color32[] map, bool rough)
		{
			for (int i = 0; map != null && !rough && i < map.Length; i++)
			{
				byte turned = (byte)(255 - map[i].g);
				map[i] = new Color32(turned, turned, turned, 255);
			}
			return map;
		}

		private static Color32[] Mask(Color32[] open, Color32[] gloss, bool rough, float times)
		{
			if (open == null && gloss == null)
			{
				return null;
			}
			var map = new Color32[(open ?? gloss).Length];
			for (int i = 0; i < map.Length; i++)
			{
				float smooth = gloss == null ? 1f : rough ? 1f - gloss[i].g / 255f * times : gloss[i].a / 255f * times;
				map[i] = new Color32(0, open != null ? open[i].g : (byte)255, 128, Byte(smooth));
			}
			return map;
		}

		/// <summary>A surface painted from pictures of one's own, for moss or soot to be laid on and a land to give its colour to.</summary>
		public static KitPaint Paint(PictureSwap swap, string body, string finish, int side)
		{
			Color32[] colour = Pixels(swap.Colour, side) ?? throw new InvalidOperationException($"The picture '{swap.Colour.name}' for {body} cannot be read here.");
			Color32[] packed = Pixels(swap.Packed, side), open = Pixels(swap.Occlusion, side) ?? Channel(packed, 0), gloss = Pixels(swap.Smoothness, side);
			float[] smooth = null;
			if (gloss != null || packed != null)
			{
				bool rough = gloss == null || swap.Rough;
				smooth = Array.ConvertAll(gloss ?? packed, c => rough ? 1f - c.g / 255f : c.g / 255f);
			}
			return KitPaint.From(body, finish, side, DungeonSwaps.MetresOf(body), colour, Bumps(swap.Normal, side, swap.Turned), open != null ? Array.ConvertAll(open, c => c.g / 255f) : null, smooth);
		}

		// ── Finding what belongs together ─────────────────────────────

		/// <summary>A name's ending: whole words anywhere, but letters like N or AO only where they stand apart (Wall_n, WallAO), or "Color" would end in a roughness.</summary>
		private static Regex Ends(string words, string letters) =>
			new Regex($@"([ _\-.]?({words})|[ _\-.]({letters})|(?-i:(?<=[a-z0-9])({letters.ToUpperInvariant()})))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		private static readonly Regex OfColour = Ends(@"base[ _-]?colou?r|albedo|diffuse|colou?r|basemap", "diff|col|d"), OfBumps = Ends(@"normal([ _-]?(gl|dx|ogl|opengl|directx))?|normalmap|bump", @"nor([ _-]?(gl|dx))?|nrm|norm|n"),
			OfOpen = Ends(@"ambient[ _-]?occlusion|occlusion", "ao"), OfRough = Ends("roughness", "rough|r"), OfSmooth = Ends("smoothness|glossiness", "smooth|gloss"), OfPacked = Ends("occlusionroughnessmetallic", "orm|arm"),
			Sizes = new Regex(@"[ _\-.]?([1248]k|512|1024|2048|4096)(?![0-9a-z])", RegexOptions.IgnoreCase);

		/// <summary>
		/// Fills in a swap from whatever was dropped: a material, a folder, or pictures, of which one is enough: those that lie
		/// beside it under the same name are found by how they are called.
		/// </summary>
		public static bool Gather(IReadOnlyList<Object> dropped, PictureSwap into)
		{
			var given = new List<Texture2D>();
			foreach (Object each in dropped)
			{
				if (each is Material material)
				{
					into.Colour = Map(material, ColourNames) as Texture2D;
					into.Normal = Map(material, BumpNames) as Texture2D;
					into.Occlusion = Map(material, OpenNames) as Texture2D;
					into.Packed = Map(material, "metallicRoughnessTexture", "_MetallicRoughnessTexture") as Texture2D;
					into.Smoothness = null;
					into.Turned = false;
					return into.Colour != null;
				}
				if (each is TerrainLayer ground)
				{
					into.Colour = ground.diffuseTexture;
					into.Normal = ground.normalMapTexture;
					into.Occlusion = into.Smoothness = into.Packed = null;
					into.Turned = false;
					return into.Colour != null;
				}
				if (each is Texture2D picture)
				{
					given.Add(picture);
				}
				else if (each is DefaultAsset && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(each)))
				{
					given.AddRange(In(AssetDatabase.GetAssetPath(each)));
				}
			}
			if (given.Count == 0)
			{
				return false;
			}
			if (given.Count == 1)
			{
				string stem = Stem(given[0].name);
				foreach (Texture2D beside in In(Path.GetDirectoryName(AssetDatabase.GetAssetPath(given[0])).Replace('\\', '/')))
				{
					if (beside != given[0] && stem.Length > 0 && string.Equals(Stem(beside.name), stem, StringComparison.OrdinalIgnoreCase))
					{
						given.Add(beside);
					}
				}
			}
			into.Colour = into.Normal = into.Occlusion = into.Smoothness = into.Packed = null;
			into.Turned = false;
			foreach (Texture2D picture in given)
			{
				string name = Sizes.Replace(picture.name, string.Empty);
				if (OfPacked.IsMatch(name))
				{
					into.Packed = into.Packed != null ? into.Packed : picture;
				}
				else if (OfOpen.IsMatch(name))
				{
					into.Occlusion = into.Occlusion != null ? into.Occlusion : picture;
				}
				else if (OfSmooth.IsMatch(name) || OfRough.IsMatch(name))
				{
					into.Rough = into.Smoothness != null ? into.Rough : !OfSmooth.IsMatch(name);
					into.Smoothness = into.Smoothness != null ? into.Smoothness : picture;
				}
				else if (OfBumps.IsMatch(name))
				{
					bool turned = name.EndsWith("dx", StringComparison.OrdinalIgnoreCase) || name.EndsWith("directx", StringComparison.OrdinalIgnoreCase);
					// Of the two ways bumps are written, Unity's.
					if (into.Normal == null || into.Turned && !turned)
					{
						into.Normal = picture;
						into.Turned = turned;
					}
				}
				else if (OfColour.IsMatch(name) && into.Colour == null)
				{
					into.Colour = picture;
				}
			}
			// One picture by itself is its colour, whatever it is called.
			into.Colour = into.Colour != null ? into.Colour : given.Find(p => p != into.Normal && p != into.Occlusion && p != into.Smoothness && p != into.Packed) ?? (given.Count == 1 ? given[0] : null);
			if (into.Colour == into.Normal)
			{
				into.Normal = null;
			}
			return into.Colour != null;
		}

		private static string Stem(string name)
		{
			name = Sizes.Replace(name, string.Empty);
			foreach (Regex kind in new[] { OfPacked, OfOpen, OfRough, OfSmooth, OfBumps, OfColour })
			{
				if (kind.IsMatch(name))
				{
					return kind.Replace(name, string.Empty);
				}
			}
			return name;
		}

		private static List<Texture2D> In(string folder)
		{
			var found = new List<Texture2D>();
			foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (Path.GetDirectoryName(path).Replace('\\', '/') == folder && AssetDatabase.LoadAssetAtPath<Texture2D>(path) is Texture2D picture)
				{
					found.Add(picture);
				}
			}
			return found;
		}
	}
}
#endif
