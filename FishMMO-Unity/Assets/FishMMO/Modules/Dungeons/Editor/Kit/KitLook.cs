#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One square of a texture: a slice of a generated flipbook, or a whole image.</summary>
	internal readonly struct KitTile
	{
		/// <summary>The image; null for a plain one that changes nothing.</summary>
		public readonly string Path;
		/// <summary>Its slice, -1 for the whole image.</summary>
		public readonly int Slice;

		public KitTile(string path, int slice)
		{
			Path = path;
			Slice = slice;
		}

		public override string ToString() => Path == null ? "plain" : $"{Path}:{Slice}";
	}

	/// <summary>
	/// What a surface of a kit is made of, read out of the project's generated art: where its maps are and the numbers that go
	/// with them. Maps a look has none of are plain, so that every look of a kit can be drawn by the same material.
	/// </summary>
	internal sealed class KitLook
	{
		/// <summary>Metres a texture covers where nothing says otherwise: a wall's courses are cut for it.</summary>
		private const float Metres = 2.5f;
		/// <summary>The most a ground's texture covers in a kit: one made for a hillside shows a single pebble as large as a table in a room.</summary>
		private const float MostGround = 5f;
		private const string Materials = "Assets/Prefabs/Shared/Biomes/Generated/Materials/";
		private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor"), EmissionColor = Shader.PropertyToID("_EmissionColor"),
			SmoothnessId = Shader.PropertyToID("_Smoothness"), BumpScale = Shader.PropertyToID("_BumpScale");

		public string Name;
		public KitTile Colour, Normal, Mask, Glow;
		public Color Tint = Color.white, Emission = Color.black;
		/// <summary>Repeats a metre.</summary>
		public Vector2 Tiling = Vector2.one / Metres;
		public float Smoothness = 0.5f, Bump = 1f;

		public bool Glows => Emission.maxColorComponent > 0.001f;

		/// <summary>What tells it from every other in a set of textures.</summary>
		public string Key => $"{Colour}|{Normal}|{Mask}|{Glow}";

		/// <summary>What every surface shows from a hand's breadth.</summary>
		public static readonly KitLook Grain = new KitLook
		{
			Name = "Grain", Colour = new KitTile(KitPaintStore.Grain, 0), Normal = new KitTile(KitPaintStore.Grain, 0), Mask = new KitTile(KitPaintStore.Grain, 0),
		};

		private static readonly Dictionary<string, KitLook> known = new Dictionary<string, KitLook>();

		public static void Forget()
		{
			known.Clear();
			KitTextures.Forget();
		}

		/// <summary>The path of a look's asset (<see cref="KitSurface.Look"/>).</summary>
		public static string PathOf(string look) => look.StartsWith("Assets/", System.StringComparison.Ordinal) ? look : $"{Materials}{look}.mat";

		/// <summary>Reads a look; plain stone, with a note, for one the project does not have.</summary>
		public static KitLook Of(string look, List<string> notes) => Of(look, notes, true);

		/// <summary>Reads a look with the biome's own pictures, as whatever stands out on the land shows it: nothing painted anew.</summary>
		public static KitLook Outside(string look, List<string> notes) => Of(look, notes, false);

		private static KitLook Of(string look, List<string> notes, bool painted)
		{
			string key = painted ? look : "Outside " + look;
			if (known.TryGetValue(key, out KitLook made))
			{
				return made;
			}
			if (DungeonSwaps.PictureOf(look) is PictureSwap swap && painted)
			{
				made = SwapPictures.Look(look, swap, swap.Metres > 0f ? swap.Metres : Metres);
				known.Add(key, made);
				return made;
			}
			string path = PathOf(look);
			Object asset = AssetDatabase.LoadMainAssetAtPath(path);
			if (asset is TerrainLayer ground)
			{
				made = Of(ground);
				if (painted && KitPaintStore.ForGround(ground.name, out string floor, out float across))
				{
					made.InItsColour(floor, across);
					if (floor.EndsWith(KitPaint.SwardBody, System.StringComparison.Ordinal))
					{
						// Moss under open sky is a bright green; in lamplight it is a deep one.
						float grey = (made.Tint.r + made.Tint.g + made.Tint.b) / 3f;
						made.Tint = Color.Lerp(made.Tint, new Color(grey, grey, grey * 0.8f, 1f), 0.3f) * 0.72f;
						made.Tint.a = 1f;
					}
				}
			}
			else if (asset is Material material)
			{
				made = Read(material);
				if (painted)
				{
					made.Painted(material.name);
				}
				if (material.name.StartsWith("Cave_", System.StringComparison.Ordinal))
				{
					made.Tile(material.name.StartsWith("Cave_Magma", System.StringComparison.Ordinal), notes, painted);
				}
				else if (material.name.StartsWith("Structure_Fieldstone", System.StringComparison.Ordinal) && !KitPaintStore.Is(made.Colour.Path))
				{
					// Laid for the walls of a town, seen from the road: from inside a room its stones were taller than people.
					made.Tiling *= 2f;
				}
			}
			else if (painted && KitPaintStore.For(look, out _, out _, out _))
			{
				// Only dungeons have it: there is no material of it to read.
				made = new KitLook();
				made.Painted(look);
			}
			else
			{
				notes?.Add($"There is no look '{look}' (author the biome art first); plain stone is used.");
				made = look == "Structure_Stone" ? new KitLook() : Of("Structure_Stone", null, painted);
			}
			made.Name = look;
			known.Add(key, made);
			return made;
		}

		/// <summary>
		/// A crystal's or a mushroom's art is one gradient along its own shape: on anything else it is a row of stripes. It gives
		/// its colour, and a mineral that repeats gives the grain; what glows does so faintly all over, lava in its cracks.
		/// </summary>
		private void Tile(bool magma, List<string> notes, bool painted)
		{
			KitLook grain = Of(magma ? "Rock_Hyaloclastite" : "Rock_Halite", notes, painted);
			Colour = grain.Colour;
			Normal = grain.Normal;
			Mask = grain.Mask;
			Glow = magma ? grain.Colour : default;
			Tiling = grain.Tiling;
			Tint = magma ? grain.Tint : new Color(Tint.r * 0.85f, Tint.g * 0.85f, Tint.b * 0.85f, 1f);
			Emission *= magma ? 3f : 0.06f;
			Smoothness = Mathf.Min(1f, 0.4f + Smoothness);
			Bump = grain.Bump;
		}

		/// <summary>Painted anew in the colour it has on the land over the dungeon: how it is broken or trodden shows from a step away.</summary>
		private void InItsColour(string painted, float metres)
		{
			Color own = KitTextures.MeanOf(Colour) * Tint.linear * (1f / KitPaintStore.Pale);
			float light = Mathf.Max(1f, own.maxColorComponent);
			Tint = new Color(own.r / light, own.g / light, own.b / light, 1f).gamma;
			Colour = Normal = Mask = new KitTile(painted, 0);
			Glow = default;
			Tiling = Vector2.one / metres;
			Smoothness = Bump = 1f;
		}

		/// <summary>The structure kit's bodies as a dungeon shows them, from a step away: painted anew, in the palette's own colour.</summary>
		private void Painted(string material)
		{
			if (KitPaintStore.ForRock(material, out string rock, out float laid))
			{
				InItsColour(rock, laid);
				return;
			}
			if (!KitPaintStore.For(material, out string path, out Color? colour, out float metres))
			{
				return;
			}
			Colour = Normal = Mask = new KitTile(path, 0);
			Tiling = Vector2.one / metres;
			Smoothness = Bump = 1f;
			if (colour.HasValue)
			{
				// So that the surface as a whole is of the palette's colour.
				Color light = colour.Value.linear * (0.9f / KitPaintStore.Pale);
				float most = Mathf.Max(1f, light.maxColorComponent);
				Tint = new Color(light.r / most, light.g / most, light.b / most, 1f).gamma;
				Tint.a = 1f;
			}
		}

		private static KitLook Of(TerrainLayer ground)
		{
			Texture mask = ground.maskMapTexture;
			return new KitLook
			{
				Colour = Whole(ground.diffuseTexture),
				Normal = Whole(ground.normalMapTexture),
				Mask = Whole(mask),
				Tiling = new Vector2(1f / Mathf.Clamp(ground.tileSize.x, 0.1f, MostGround), 1f / Mathf.Clamp(ground.tileSize.y, 0.1f, MostGround)),
				Smoothness = mask != null ? Mathf.Max(0.05f, ground.maskMapRemapMax.w) : ground.smoothness,
				Bump = ground.normalScale,
			};
		}

		internal static KitLook Read(Material material)
		{
			var look = new KitLook();
			if (material.IsKeywordEnabled(ProceduralArtLookArrays.Keyword))
			{
				Vector4 slices = material.GetVector(ProceduralArtLookArrays.SlicesProperty);
				look.Colour = Slice(material, ProceduralArtLookArrays.Kind.Colour, slices.x);
				look.Normal = Slice(material, ProceduralArtLookArrays.Kind.Normal, slices.y);
				look.Mask = Slice(material, ProceduralArtLookArrays.Kind.Mask, slices.z);
				look.Glow = Slice(material, ProceduralArtLookArrays.Kind.Colour, material.GetFloat(ProceduralArtLookArrays.EmissionSliceProperty));
			}
			else
			{
				look.Colour = Whole(Map(material, "_BaseMap"));
				look.Normal = Whole(Map(material, "_BumpMap"));
				look.Mask = Whole(Map(material, "_MetallicGlossMap"));
				look.Glow = Whole(Map(material, "_EmissionMap"));
			}
			look.Tint = material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Color.white;
			look.Tint.a = 1f;
			look.Emission = material.HasProperty(EmissionColor) ? material.GetColor(EmissionColor) : Color.black;
			Vector2 scale = material.HasProperty(BaseMap) ? material.GetTextureScale(BaseMap) : Vector2.one;
			// The structure kit's are painted in metres; a rock's or a crystal's material leaves the size to its mesh.
			look.Tiling = scale == Vector2.one ? Vector2.one / Metres : scale;
			look.Smoothness = material.HasProperty(SmoothnessId) ? material.GetFloat(SmoothnessId) : 0.5f;
			look.Bump = material.HasProperty(BumpScale) ? material.GetFloat(BumpScale) : 1f;
			return look;
		}

		private static Texture Map(Material material, string property) => material.HasProperty(property) ? material.GetTexture(property) : null;

		private static KitTile Whole(Texture texture)
		{
			string path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
			return new KitTile(string.IsNullOrEmpty(path) ? null : path, -1);
		}

		private static KitTile Slice(Material material, ProceduralArtLookArrays.Kind kind, float slice)
		{
			Texture array = material.GetTexture(ProceduralArtLookArrays.ArrayProperty(kind));
			return array == null || slice < -0.5f ? default : new KitTile(AssetDatabase.GetAssetPath(array), Mathf.RoundToInt(slice));
		}
	}
}
#endif
