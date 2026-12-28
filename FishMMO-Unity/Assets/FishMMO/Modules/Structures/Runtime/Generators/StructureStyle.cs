using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>One surface worn in place of another: the shape stays, the material changes.</summary>
	[Serializable]
	public struct SurfaceSwap
	{
		public Surface From, To;

		public SurfaceSwap(Surface from, Surface to)
		{
			From = from;
			To = to;
		}
	}

	/// <summary>A material worn on one surface in place of the kit's own.</summary>
	[Serializable]
	public struct SurfaceMaterial
	{
		public Surface Surface;
		public Material Material;
	}

	/// <summary>
	/// How buildings look in one climate: what the walls and roofs are made of, how steep the roofs are, the colours, and what
	/// the weather left on them.
	/// </summary>
	[Serializable]
	public sealed class StructureStyleData
	{
		/// <summary>Stored in designs and biomes: never change it.</summary>
		public string Id = "";

		public string Name = "";
		public string[] Lands = Array.Empty<string>();

		[Tooltip("Other walls people build here, for a log cabin or a brick house.")]
		public Facing[] Walls = Array.Empty<Facing>();

		public Facing Ground = Facing.Stone, Upper = Facing.Timber, Roof = Facing.Shingle;
		public RoofForm RoofForm = RoofForm.Any;

		[Tooltip("How steep roofs are: metres up for each metre in.")]
		public float Pitch = 0.9f;

		public StructurePalette Palette = new StructurePalette();

		[Tooltip("Homes stand on a wooden platform on poles.")]
		public bool Platform;

		[Tooltip("Surfaces worn in place of the ones the pieces were made with.")]
		public List<SurfaceSwap> Swaps = new List<SurfaceSwap>();

		[Tooltip("Materials worn in place of the kit's own: for a building that has to match something else exactly.")]
		public List<SurfaceMaterial> Materials = new List<SurfaceMaterial>();

		[Tooltip("How much lies on what faces up, 0 to 1.")]
		public float Snow, Moss, Sand, Soot;

		/// <summary>What a roof shows: its own cover, or the snow that hides it.</summary>
		public Facing Covered(Facing cover) => Snow >= 0.6f && (cover == Facing.Shingle || cover == Facing.Thatch) ? Facing.Ice : cover;

		/// <summary>The surface worn where a piece has another.</summary>
		public Surface Wear(Surface surface)
		{
			foreach (SurfaceSwap swap in Swaps)
			{
				if (swap.From == surface) return swap.To;
			}
			return surface;
		}

		/// <summary>The material worn on a surface in place of the kit's own, or null. Ask with the surface <see cref="Wear"/> gives.</summary>
		public Material MaterialOf(Surface surface)
		{
			foreach (SurfaceMaterial own in Materials)
			{
				if (own.Surface == surface) return own.Material;
			}
			return null;
		}
	}

	/// <summary>The climate styles the module comes with.</summary>
	public static class StructureStyles
	{
		private static StructureStyleData[] all;

		public static StructureStyleData[] All => all ?? (all = Make());

		/// <summary>The style of an identity, or null.</summary>
		public static StructureStyleData Find(string id)
		{
			foreach (StructureStyleData style in All)
			{
				if (style.Id == id) return style;
			}
			return null;
		}

		/// <summary>The first style for a word about the land; the temperate one when none knows it.</summary>
		public static StructureStyleData For(string land)
		{
			foreach (StructureStyleData style in All)
			{
				if (Array.IndexOf(style.Lands, land) >= 0) return style;
			}
			return All[0];
		}

		private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

		private static List<SurfaceSwap> Swap(params (Surface From, Surface To)[] swaps)
		{
			var list = new List<SurfaceSwap>();
			foreach ((Surface from, Surface to) in swaps) list.Add(new SurfaceSwap(from, to));
			return list;
		}

		private static StructureStyleData[] Make()
		{
			return new[]
			{
				new StructureStyleData
				{
					Id = "temperate", Walls = new[] { Facing.Stone, Facing.Timber, Facing.Log, Facing.Board, Facing.Brick }, Name = "Timber and stone", Lands = new[] { "temperate", "forest", "meadow", "any" }, Ground = Facing.Stone, Upper = Facing.Timber, Roof = Facing.Shingle, Pitch = 0.95f, Moss = 0.15f,
					Palette = new StructurePalette { Paint = Rgb(0.30f, 0.44f, 0.52f), Roof = Rgb(1f, 0.92f, 0.86f), Cloth = Rgb(0.62f, 0.20f, 0.17f) },
				},
				new StructureStyleData
				{
					Id = "northern", Walls = new[] { Facing.Stone, Facing.Log, Facing.Board, Facing.Timber }, Name = "Northern logs", Lands = new[] { "cold", "taiga", "tundra", "snow" }, Ground = Facing.Log, Upper = Facing.Board, Roof = Facing.Shingle, RoofForm = RoofForm.Gable, Pitch = 1.2f, Snow = 0.7f,
					Palette = new StructurePalette { Leaf = Rgb(0.78f, 0.92f, 0.94f), Paint = Rgb(0.46f, 0.24f, 0.18f), Timber = Rgb(0.80f, 0.72f, 0.66f), Board = Rgb(0.72f, 0.58f, 0.46f), Roof = Rgb(0.80f, 0.80f, 0.78f), Cloth = Rgb(0.24f, 0.34f, 0.52f), ClothTrim = Rgb(0.86f, 0.84f, 0.78f) },
				},
				new StructureStyleData
				{
					Id = "desert", Walls = new[] { Facing.Stone }, Name = "Desert clay", Lands = new[] { "desert", "arid", "dunes" }, Ground = Facing.Adobe, Upper = Facing.Adobe, Roof = Facing.Adobe, RoofForm = RoofForm.Flat, Pitch = 0.5f, Sand = 0.6f,
					Palette = new StructurePalette { Leaf = Rgb(1.20f, 1.02f, 0.70f), Rock = Rgb(1.62f, 1.28f, 0.84f), Paint = Rgb(0.20f, 0.46f, 0.52f), Timber = Rgb(0.96f, 0.86f, 0.74f), Trim = Rgb(1.12f, 1f, 0.82f), Earth = Rgb(1.35f, 1.15f, 0.85f), Cloth = Rgb(0.74f, 0.42f, 0.16f), ClothTrim = Rgb(0.92f, 0.84f, 0.66f) },
					Swaps = Swap((Surface.Stone, Surface.Sandstone), (Surface.StoneTrim, Surface.Sandstone), (Surface.Brick, Surface.Sandstone), (Surface.Plaster, Surface.Adobe), (Surface.Thatch, Surface.Palm), (Surface.Shingle, Surface.RoofTile)),
				},
				new StructureStyleData
				{
					Id = "mediterranean", Walls = new[] { Facing.Stone, Facing.Brick }, Name = "White walls and clay tiles", Lands = new[] { "mediterranean", "scrub", "olive" }, Ground = Facing.Stone, Upper = Facing.Adobe, Roof = Facing.Shingle, RoofForm = RoofForm.Hip, Pitch = 0.5f,
					Palette = new StructurePalette { Leaf = Rgb(1.02f, 1f, 0.86f), Rock = Rgb(1.16f, 1.10f, 0.98f), Paint = Rgb(0.22f, 0.42f, 0.62f), Plaster = Rgb(1.12f, 1.12f, 1.10f), Stone = Rgb(1.16f, 1.10f, 0.98f), Trim = Rgb(1.14f, 1.10f, 1.02f), Timber = Rgb(0.92f, 0.80f, 0.68f), Cloth = Rgb(0.24f, 0.40f, 0.62f) },
					Swaps = Swap((Surface.Shingle, Surface.RoofTile), (Surface.Adobe, Surface.Plaster)),
				},
				new StructureStyleData
				{
					Id = "jungle", Walls = new[] { Facing.Board }, Name = "Bamboo and palm", Lands = new[] { "jungle", "rainforest", "tropical" }, Ground = Facing.Bamboo, Upper = Facing.Bamboo, Roof = Facing.Thatch, RoofForm = RoofForm.Hip, Pitch = 1.1f, Moss = 0.45f, Platform = true,
					Palette = new StructurePalette { Leaf = Rgb(0.80f, 1.10f, 0.72f), Rock = Rgb(0.82f, 0.88f, 0.76f), Paint = Rgb(0.58f, 0.30f, 0.16f), Stone = Rgb(0.82f, 0.88f, 0.76f), Trim = Rgb(0.82f, 0.88f, 0.76f), Cloth = Rgb(0.76f, 0.34f, 0.14f), ClothTrim = Rgb(0.94f, 0.80f, 0.36f) },
					Swaps = Swap((Surface.Thatch, Surface.Palm), (Surface.Board, Surface.Bamboo), (Surface.Plaster, Surface.Reed)),
				},
				new StructureStyleData
				{
					Id = "swamp", Walls = new[] { Facing.Timber }, Name = "Tarred boards and reed", Lands = new[] { "swamp", "bog", "marsh", "wetland" }, Ground = Facing.Board, Upper = Facing.Board, Roof = Facing.Thatch, Pitch = 1.15f, Moss = 0.7f, Platform = true,
					Palette = new StructurePalette { Leaf = Rgb(0.86f, 0.84f, 0.62f), Rock = Rgb(0.72f, 0.78f, 0.68f), Paint = Rgb(0.30f, 0.36f, 0.24f), Timber = Rgb(0.66f, 0.64f, 0.56f), Board = Rgb(0.62f, 0.60f, 0.52f), Stone = Rgb(0.72f, 0.78f, 0.68f), Trim = Rgb(0.74f, 0.78f, 0.68f), Roof = Rgb(0.70f, 0.70f, 0.56f), Earth = Rgb(0.62f, 0.60f, 0.48f), Cloth = Rgb(0.36f, 0.42f, 0.26f) },
					Swaps = Swap((Surface.Plaster, Surface.Wattle), (Surface.Thatch, Surface.Reed)),
				},
				new StructureStyleData
				{
					Id = "mountain", Walls = new[] { Facing.Stone, Facing.Timber, Facing.Log, Facing.Board }, Name = "Mountain slate", Lands = new[] { "mountain", "alpine", "highland", "rock" }, Ground = Facing.Stone, Upper = Facing.Stone, Roof = Facing.Shingle, RoofForm = RoofForm.Gable, Pitch = 1f, Snow = 0.2f,
					Palette = new StructurePalette { Rock = Rgb(0.88f, 0.90f, 0.96f), Paint = Rgb(0.52f, 0.22f, 0.18f), Stone = Rgb(0.88f, 0.90f, 0.96f), Trim = Rgb(0.90f, 0.92f, 0.96f), Timber = Rgb(0.76f, 0.70f, 0.66f), Cloth = Rgb(0.20f, 0.34f, 0.30f) },
					Swaps = Swap((Surface.Shingle, Surface.Slate)),
				},
				new StructureStyleData
				{
					Id = "steppe", Walls = new[] { Facing.Board }, Name = "Hides and dry grass", Lands = new[] { "steppe", "savanna", "grassland", "prairie" }, Ground = Facing.Adobe, Upper = Facing.Board, Roof = Facing.Thatch, RoofForm = RoofForm.Hip, Pitch = 0.85f, Sand = 0.2f,
					Palette = new StructurePalette { Leaf = Rgb(1.22f, 1.06f, 0.62f), Rock = Rgb(1.08f, 0.96f, 0.80f), Paint = Rgb(0.60f, 0.30f, 0.14f), Timber = Rgb(1.02f, 0.88f, 0.70f), Board = Rgb(1.02f, 0.88f, 0.70f), Roof = Rgb(0.98f, 0.92f, 0.78f), Stone = Rgb(1.08f, 0.96f, 0.80f), Trim = Rgb(1.08f, 0.96f, 0.80f), Earth = Rgb(1.15f, 0.95f, 0.70f), Cloth = Rgb(0.66f, 0.24f, 0.12f), ClothTrim = Rgb(0.90f, 0.74f, 0.42f) },
				},
				new StructureStyleData
				{
					Id = "coastal", Walls = new[] { Facing.Stone, Facing.Timber, Facing.Brick }, Name = "Bleached boards", Lands = new[] { "coast", "beach", "island", "sea" }, Ground = Facing.Stone, Upper = Facing.Board, Roof = Facing.Shingle, Pitch = 0.9f, Sand = 0.2f,
					Palette = new StructurePalette { Leaf = Rgb(0.96f, 1f, 0.92f), Rock = Rgb(1.02f, 1.02f, 1.02f), Paint = Rgb(0.22f, 0.42f, 0.54f), Timber = Rgb(1.10f, 1.08f, 1.04f), Board = Rgb(1.16f, 1.14f, 1.10f), Roof = Rgb(0.80f, 0.84f, 0.88f), Stone = Rgb(1.02f, 1.02f, 1.02f), Earth = Rgb(1.45f, 1.30f, 1.02f), Cloth = Rgb(0.88f, 0.86f, 0.78f), ClothTrim = Rgb(0.20f, 0.36f, 0.54f) },
				},
				new StructureStyleData
				{
					Id = "volcanic", Walls = new[] { Facing.Stone, Facing.Brick }, Name = "Black basalt", Lands = new[] { "volcanic", "lava", "ash" }, Ground = Facing.Stone, Upper = Facing.Stone, Roof = Facing.Shingle, RoofForm = RoofForm.Hip, Pitch = 0.75f, Soot = 0.6f,
					Palette = new StructurePalette { Leaf = Rgb(0.72f, 0.62f, 0.50f), Rock = Rgb(0.36f, 0.33f, 0.34f), Paint = Rgb(0.44f, 0.16f, 0.10f), Trim = Rgb(0.42f, 0.38f, 0.38f), Timber = Rgb(0.52f, 0.44f, 0.40f), Earth = Rgb(0.42f, 0.38f, 0.38f), Cloth = Rgb(0.54f, 0.12f, 0.06f), ClothTrim = Rgb(0.92f, 0.52f, 0.14f), Glow = Rgb(1f, 0.42f, 0.10f) },
					Swaps = Swap((Surface.Stone, Surface.Basalt), (Surface.Shingle, Surface.Slate), (Surface.Flagstone, Surface.Basalt)),
				},
				new StructureStyleData
				{
					Id = "ice", Name = "Packed ice", Lands = new[] { "ice", "glacier", "frozen" }, Ground = Facing.Stone, Upper = Facing.Stone, Roof = Facing.Shingle, RoofForm = RoofForm.Hip, Pitch = 1.1f, Snow = 1f,
					Palette = new StructurePalette { Leaf = Rgb(0.90f, 1.06f, 1.16f), Rock = Rgb(1.28f, 1.50f, 1.68f), Paint = Rgb(0.30f, 0.44f, 0.62f), Timber = Rgb(0.86f, 0.90f, 0.96f), Cloth = Rgb(0.22f, 0.38f, 0.62f), ClothTrim = Rgb(0.88f, 0.92f, 0.96f), Glow = Rgb(0.50f, 0.85f, 1f) },
					Swaps = Swap((Surface.Stone, Surface.Ice), (Surface.StoneTrim, Surface.Ice), (Surface.Carved, Surface.ClearIce), (Surface.Plaster, Surface.Snow), (Surface.Shingle, Surface.Snow), (Surface.Thatch, Surface.Snow), (Surface.Flagstone, Surface.Ice)),
				},
				new StructureStyleData
				{
					Id = "elven", Walls = new[] { Facing.Stone, Facing.Timber }, Name = "Elven marble", Lands = new[] { "elven", "fey", "enchanted" }, Ground = Facing.Stone, Upper = Facing.Stone, Roof = Facing.Shingle, RoofForm = RoofForm.Hip, Pitch = 1.3f, Moss = 0.2f,
					Palette = new StructurePalette { Leaf = Rgb(0.92f, 1.14f, 0.96f), Paint = Rgb(0.28f, 0.50f, 0.44f), Timber = Rgb(1.10f, 1.02f, 0.88f), Cloth = Rgb(0.26f, 0.50f, 0.44f), ClothTrim = Rgb(0.92f, 0.84f, 0.56f), Glow = Rgb(0.62f, 1f, 0.82f) },
					Swaps = Swap((Surface.Stone, Surface.Marble), (Surface.StoneTrim, Surface.Marble), (Surface.Carved, Surface.Marble), (Surface.Flagstone, Surface.Marble), (Surface.Shingle, Surface.Copper), (Surface.Metal, Surface.Gilded)),
				},
				new StructureStyleData
				{
					Id = "blight", Walls = new[] { Facing.Stone, Facing.Log, Facing.Board, Facing.Timber }, Name = "Bone and rot", Lands = new[] { "blight", "dead", "cursed", "wasteland" }, Ground = Facing.Stone, Upper = Facing.Board, Roof = Facing.Thatch, Pitch = 1.3f, Soot = 0.4f, Moss = 0.2f,
					Palette = new StructurePalette { Leaf = Rgb(0.78f, 0.60f, 0.62f), Rock = Rgb(0.64f, 0.60f, 0.64f), Paint = Rgb(0.30f, 0.22f, 0.28f), Stone = Rgb(0.64f, 0.60f, 0.64f), Timber = Rgb(0.56f, 0.52f, 0.52f), Board = Rgb(0.56f, 0.52f, 0.52f), Roof = Rgb(0.58f, 0.54f, 0.54f), Earth = Rgb(0.62f, 0.54f, 0.56f), Cloth = Rgb(0.28f, 0.16f, 0.30f), ClothTrim = Rgb(0.60f, 0.62f, 0.40f), Glow = Rgb(0.62f, 1f, 0.30f) },
					Swaps = Swap((Surface.StoneTrim, Surface.Bone), (Surface.Plaster, Surface.Wattle)),
				},
			};
		}
	}
}
