#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Structures;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a dungeon's entrance wears: for every surface of its face the material the dungeon's first kit has there, drawn with
	/// the world's own shader.
	/// </summary>
	internal sealed class DungeonEntranceClothes
	{
		/// <summary>A tile of the structure kit's covers this much, metres; a dungeon's pieces are painted by the metre.</summary>
		private const float FaceTile = 2f;

		private const string Plain = "Structure_Stone", DarkName = "Entrance Dark", FacePrefix = "Entrance Face ", Paving = "Flagstone", WayPrefix = "Entrance Way In ";
		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smoothness = Shader.PropertyToID("_Smoothness"), Bump = Shader.PropertyToID("_BumpScale"),
			Emission = Shader.PropertyToID("_EmissionColor"), Structure = Shader.PropertyToID("_FishStructure"), Moss = Shader.PropertyToID("_FishMoss"), Tiling = Shader.PropertyToID("_DungeonTiling");

		/// <summary>What banks, mounds and drifts are made of.</summary>
		private static readonly Surface[] Banked = { Surface.Moss, Surface.Earth };

		private readonly DungeonKit kit;
		private readonly bool built;
		private readonly float scale;
		private readonly List<string> notes;
		private readonly Dictionary<DungeonSurface, KitSurface> worn = new Dictionary<DungeonSurface, KitSurface>();
		private readonly Dictionary<(DungeonSurface, bool), Material> made = new Dictionary<(DungeonSurface, bool), Material>();

		private readonly List<UnityEngine.Object> all;

		/// <param name="all">Takes every material and kit made here: they belong to the entrance and are saved or destroyed with it.</param>
		public DungeonEntranceClothes(DungeonKit kit, KitRecipe recipe, float scale, List<string> notes, List<UnityEngine.Object> all)
		{
			this.all = all;
			this.kit = kit;
			this.scale = scale;
			this.notes = notes;
			built = kit.Forms.Count == 0 || kit.Forms[0] == SpaceForm.Built;
			if (recipe != null)
			{
				foreach (KitSurface surface in DungeonKitBuilder.SurfacesOf(recipe))
				{
					worn[surface.Surface] = surface;
				}
			}
		}

		/// <summary>Whether a material of this name was made here.</summary>
		public static bool IsOurs(string name) => name == DarkName || name.StartsWith(FacePrefix, StringComparison.Ordinal) || name.StartsWith(WayPrefix, StringComparison.Ordinal);

		/// <summary>
		/// The dungeon's surface a face shows where its parts have one of theirs. None for what a land leaves on anything (snow,
		/// leaves) and for its own ground (moss and earth: <see cref="Turf"/>), for cloth, gold and crystal, and for small things: those are the structure kit's own.
		/// </summary>
		public static DungeonSurface? Of(Surface surface, bool built)
		{
			switch (surface)
			{
				case Surface.Stone:
				case Surface.Brick:
				case Surface.Marble:
				case Surface.Sandstone:
				case Surface.Slate:
				case Surface.Basalt:
				case Surface.Adobe:
				case Surface.Plaster:
				case Surface.Ice:
				case Surface.Obsidian: return DungeonSurface.Wall;
				case Surface.StoneTrim:
				case Surface.Carved: return DungeonSurface.Trim;
				case Surface.ClearIce: return built ? DungeonSurface.Trim : DungeonSurface.Wall;
				case Surface.Flagstone: return DungeonSurface.Floor;
				// Caves and gorges have their rock for walls.
				case Surface.Rock: return built ? DungeonSurface.Rock : DungeonSurface.Wall;
				case Surface.Timber:
				case Surface.Planks:
				case Surface.Board:
				case Surface.Log:
				case Surface.Shingle: return DungeonSurface.Wood;
				case Surface.Metal: return DungeonSurface.Iron;
				default: return null;
			}
		}

		/// <summary>The style of a land with the dungeon's materials on everything <see cref="Of"/> knows.</summary>
		public StructureStyleData Style(string biome)
		{
			StructureStyleData land = StyleOf(biome);
			var style = new StructureStyleData
			{
				Id = land.Id, Name = land.Name, Lands = land.Lands, Ground = land.Ground, Upper = land.Upper, Roof = land.Roof, RoofForm = land.RoofForm, Pitch = land.Pitch,
				Palette = land.Palette, Snow = land.Snow, Moss = land.Moss, Sand = land.Sand, Soot = land.Soot,
			};
			foreach (Surface surface in (Surface[])Enum.GetValues(typeof(Surface)))
			{
				DungeonSurface? inside = Of(surface, built);
				if (inside.HasValue)
				{
					style.Materials.Add(new SurfaceMaterial { Surface = surface, Material = Material(inside.Value, true) });
				}
			}
			// A bank thrown up round the way in is the ground it stands on: the structure kit's one green, or the rubble of the first
			// room, would lie on mud like a carpet.
			Material turf = Turf(biome);
			for (int i = 0; turf != null && i < Banked.Length; i++)
			{
				style.Materials.Add(new SurfaceMaterial { Surface = Banked[i], Material = turf });
			}
			// What the land swaps for something else is worn as the dungeon has it; only the rest is the land's.
			foreach (SurfaceSwap swap in land.Swaps)
			{
				if (!Of(swap.From, built).HasValue && (turf == null || Array.IndexOf(Banked, swap.From) < 0))
				{
					style.Swaps.Add(swap);
				}
			}
			return style;
		}

		/// <summary>The kit with the world's materials, for the pieces behind the opening.</summary>
		public DungeonKit Outside()
		{
			var outside = ScriptableObject.CreateInstance<DungeonKit>();
			outside.name = "Outside";
			all.Add(outside);
			outside.Base = kit;
			outside.Forms = new List<SpaceForm>(kit.Forms);
			foreach (DungeonSurface surface in (DungeonSurface[])Enum.GetValues(typeof(DungeonSurface)))
			{
				// A sign or a thing keeps its own.
				if (surface != DungeonSurface.Sign && surface != DungeonSurface.Prop && (worn.ContainsKey(surface) || kit.MaterialOf((int)surface) != null))
				{
					outside.Surfaces.Add(new DungeonKitSurface { Surface = surface, Material = Material(surface, false) });
				}
			}
			return outside;
		}

		/// <summary>Black that takes no light.</summary>
		public Material Dark()
		{
			var dark = new Material(Source(Plain)) { name = DarkName };
			Bare(dark);
			dark.SetColor(BaseColor, Color.black);
			dark.SetFloat(Smoothness, 0f);
			dark.SetFloat(Structure, 0f);
			dark.SetFloat(Moss, 0f);
			dark.SetFloat("_SpecularHighlights", 0f);
			dark.SetFloat("_EnvironmentReflections", 0f);
			dark.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
			dark.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
			all.Add(dark);
			return dark;
		}

		// ── One material ─────────────────────────────────────────────

		/// <summary>The biome's ground as a material for the banks of a face; null where the biome has none.</summary>
		private Material Turf(string biome)
		{
			TerrainLayer ground = GroundOf(biome);
			if (ground == null)
			{
				return null;
			}
			KitLook look = KitLook.Outside(AssetDatabase.GetAssetPath(ground), notes);
			var turf = new Material(Source(Plain)) { name = FacePrefix + "Ground" };
			Bare(turf);
			Paint(turf, ground.diffuseTexture, ground.normalMapTexture, ground.maskMapTexture);
			turf.SetColor(BaseColor, look.Tint);
			turf.SetFloat(Smoothness, Mathf.Clamp01(look.Smoothness));
			turf.SetFloat(Bump, look.Bump);
			turf.SetFloat(Structure, 1f);
			Repeat(turf, look.Tiling * (Mathf.Max(1, Mathf.RoundToInt(scale)) * FaceTile));
			all.Add(turf);
			return turf;
		}

		/// <summary>
		/// The ground a biome's hills are made of: its main one, or the first of the others where the main one is paving somebody
		/// laid, which nobody heaps on a mound.
		/// </summary>
		internal static TerrainLayer GroundOf(string biome)
		{
			BiomeTemplate template = string.IsNullOrEmpty(biome) ? null : AssetDatabase.LoadAssetAtPath<BiomeTemplate>($"{BiomeSpecTable.Folder}/{biome}.asset");
			TerrainLayer main = template != null && template.MainTextureLayer != null ? template.MainTextureLayer.terrainLayer : null;
			if (main == null || main.name.IndexOf(Paving, StringComparison.OrdinalIgnoreCase) < 0 || template.DetailTextureLayers == null)
			{
				return main;
			}
			foreach (TerrainTextureLayer other in template.DetailTextureLayers)
			{
				if (other != null && other.terrainLayer != null)
				{
					return other.terrainLayer;
				}
			}
			return main;
		}

		private Material Material(DungeonSurface surface, bool face)
		{
			if (made.TryGetValue((surface, face), out Material known))
			{
				return known;
			}
			Material material;
			Vector2 repeats;
			if (worn.TryGetValue(surface, out KitSurface own))
			{
				KitLook look = KitLook.Outside(own.Look, notes);
				UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(KitLook.PathOf(Drawn(own.Look)));
				if (asset is TerrainLayer ground)
				{
					material = new Material(Source(Plain));
					Bare(material);
					Paint(material, ground.diffuseTexture, ground.normalMapTexture, ground.maskMapTexture);
				}
				else
				{
					material = new Material(asset as Material ?? Source(Plain));
				}
				material.SetColor(BaseColor, look.Tint * own.Tint);
				material.SetFloat(Smoothness, Mathf.Clamp01(look.Smoothness * (own.Shine > 0f ? own.Shine : 1f)));
				material.SetFloat(Bump, look.Bump);
				repeats = own.Metres > 0f ? Vector2.one / own.Metres : look.Tiling;
			}
			else
			{
				// A kit somebody made by hand has no recipe: what it wears inside is copied.
				Material inside = kit.MaterialOf((int)surface) ?? kit.MaterialOf((int)DungeonSurface.Wall);
				material = new Material(Source(Plain));
				repeats = Vector2.one / 2.5f;
				if (inside != null && inside.HasProperty(ProceduralArtLookArrays.SlicesProperty))
				{
					foreach (ProceduralArtLookArrays.Kind kind in ProceduralArtLookArrays.Kinds)
					{
						string array = ProceduralArtLookArrays.ArrayProperty(kind);
						material.SetTexture(array, inside.GetTexture(array));
					}
					material.SetVector(ProceduralArtLookArrays.SlicesProperty, inside.GetVector(ProceduralArtLookArrays.SlicesProperty));
					material.SetFloat(ProceduralArtLookArrays.EmissionSliceProperty, inside.GetFloat(ProceduralArtLookArrays.EmissionSliceProperty));
					Copy(inside, material);
					if (inside.HasProperty(Tiling))
					{
						Vector4 tiling = inside.GetVector(Tiling);
						repeats = new Vector2(tiling.x, tiling.y);
					}
				}
				else if (inside != null)
				{
					Bare(material);
					Paint(material, Map(inside, "_BaseMap"), Map(inside, "_BumpMap"), Map(inside, "_MetallicGlossMap"));
					Copy(inside, material);
					repeats = inside.HasProperty("_BaseMap") ? inside.GetTextureScale("_BaseMap") : repeats;
				}
			}
			material.name = (face ? FacePrefix : WayPrefix) + surface;
			// Rock out on the ground takes the ground's paint round its foot; what somebody built, or a dungeon is, has its own.
			if (material.HasProperty(Structure) && material.GetFloat(Structure) == 0f)
			{
				material.SetFloat(Structure, 1f);
			}
			// Moss follows the damp of the land outside. The rooms behind have none, and the way in leads up to them.
			if (!face && material.HasProperty(Moss))
			{
				material.SetFloat(Moss, 0f);
			}
			// Built larger, courses are cut from larger stones; ground, rock and wood would only look blurred and repeat instead.
			bool coursed = built && (surface == DungeonSurface.Wall || surface == DungeonSurface.Trim || surface == DungeonSurface.Steps);
			repeats *= (coursed ? 1 : Mathf.Max(1, Mathf.RoundToInt(scale))) * (face ? FaceTile : 1f);
			Repeat(material, repeats);
			made.Add((surface, face), material);
			all.Add(material);
			return material;
		}

		/// <summary>
		/// The look whose picture is drawn for one a kit names. A crystal's or a mushroom's own is a gradient along its shape and
		/// makes stripes of a pillar: the dungeon draws those with a mineral's grain (<see cref="KitLook"/>), and so does its entrance.
		/// </summary>
		internal static string Drawn(string look)
		{
			return !look.StartsWith("Cave_", StringComparison.Ordinal) ? look : look.StartsWith("Cave_Magma", StringComparison.Ordinal) ? "Rock_Hyaloclastite" : "Rock_Halite";
		}

		private static void Repeat(Material material, Vector2 repeats)
		{
			material.SetTextureScale("_BaseMap", repeats);
			if (material.HasProperty("_MainTex"))
			{
				material.SetTextureScale("_MainTex", repeats);
			}
		}

		private static Material Source(string look) => AssetDatabase.LoadAssetAtPath<Material>(KitLook.PathOf(look));

		private static void Copy(Material from, Material to)
		{
			foreach (int property in new[] { BaseColor, Emission })
			{
				if (from.HasProperty(property))
				{
					to.SetColor(property, from.GetColor(property));
				}
			}
			foreach (int property in new[] { Smoothness, Bump })
			{
				if (from.HasProperty(property))
				{
					to.SetFloat(property, from.GetFloat(property));
				}
			}
		}

		private static Texture Map(Material material, string property) => material.HasProperty(property) ? material.GetTexture(property) : null;

		/// <summary>Takes the maps off a material of the structure kit.</summary>
		private static void Bare(Material material)
		{
			material.DisableKeyword(ProceduralArtLookArrays.Keyword);
			foreach (ProceduralArtLookArrays.Kind kind in ProceduralArtLookArrays.Kinds)
			{
				material.SetTexture(ProceduralArtLookArrays.ArrayProperty(kind), null);
			}
			material.SetVector(ProceduralArtLookArrays.SlicesProperty, -Vector4.one);
			material.SetFloat(ProceduralArtLookArrays.EmissionSliceProperty, -1f);
		}

		/// <summary>Whole images in place of an array's slices. A mask holds metal, shade and shine as the shader reads them.</summary>
		private static void Paint(Material material, Texture colour, Texture normal, Texture mask)
		{
			material.SetTexture("_BaseMap", colour);
			Put("_BumpMap", normal, "_NORMALMAP");
			Put("_MetallicGlossMap", mask, "_METALLICSPECGLOSSMAP");
			Put("_OcclusionMap", mask, "_OCCLUSIONMAP");

			void Put(string property, Texture map, string keyword)
			{
				material.SetTexture(property, map);
				if (map != null)
				{
					material.EnableKeyword(keyword);
				}
				else
				{
					material.DisableKeyword(keyword);
				}
			}
		}

		// ── The land ─────────────────────────────────────────────────

		/// <summary>Words in the names of biomes and the land whose style is built there. The first that is found counts.</summary>
		private static readonly (string Word, string Land)[] Lands =
		{
			("Volcan", "volcanic"), ("Lava", "volcanic"), ("Molten", "volcanic"), ("Sulph", "volcanic"), ("Greenhouse", "volcanic"), ("Geyser Basin", "volcanic"),
			("Dust", "desert"), ("Methane", "ice"), ("Nitrogen", "ice"), ("Cryo", "ice"), ("Tidal Fracture", "ice"), ("Ice", "ice"), ("Glacier", "ice"),
			("Snow", "snow"), ("Tundra", "tundra"), ("Taiga", "taiga"),
			("Swamp", "swamp"), ("Bog", "bog"), ("Mangrove", "swamp"), ("Wetland", "wetland"), ("Jungle", "jungle"), ("Bamboo", "jungle"),
			("Desert", "desert"), ("Oasis", "desert"), ("Salt", "desert"), ("Badland", "desert"), ("Tholin", "desert"), ("Savanna", "savanna"), ("Steppe", "steppe"), ("Scrub", "scrub"),
			("Alpine", "alpine"), ("Mountain", "mountain"), ("Scree", "rock"), ("Rocky Terrain", "rock"), ("Karst", "rock"),
			("Crater", "rock"), ("Impact", "rock"), ("Regolith", "rock"), ("Rille", "rock"), ("Radiation", "wasteland"), ("Wasteland", "wasteland"),
			("Coast", "coast"), ("Beach", "beach"), ("Estuary", "coast"), ("Ocean", "sea"), ("Abyss", "sea"), ("Reef", "sea"), ("Seamount", "sea"), ("Underwater", "sea"),
		};

		/// <summary>Lands at the bottom of a sea or without air.</summary>
		private static readonly string[] Fireless = { "Ocean", "Abyss", "Coastal Water", "Reef", "Seamount", "Underwater", "Regolith", "Rille", "Impact Basin", "Radiation Plain", "Tidal Fracture", "Ice Geyser", "Cryovolcanic", "Nitrogen", "Methane", "Tholin" };

		/// <summary>Whether a fire burns before an entrance there.</summary>
		internal static bool Burns(string biome) => !Array.Exists(Fireless, word => (biome ?? string.Empty).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

		internal static StructureStyleData StyleOf(string biome)
		{
			foreach ((string word, string land) in Lands)
			{
				if ((biome ?? string.Empty).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return StructureStyles.For(land);
				}
			}
			return StructureStyles.For("temperate");
		}
	}
}
#endif
