using System;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The colours of a building: each is laid over the painted surface, so white leaves it as it was painted. One pair of
	/// asset sets per palette is all a baked house needs.
	/// </summary>
	[Serializable]
	public sealed class StructurePalette
	{
		[Tooltip("Plaster between the beams and on the walls inside.")]
		public Color Plaster = Color.white;

		[Tooltip("Beams, posts, stairs and rails.")]
		public Color Timber = Color.white;

		[Tooltip("Walls, foundation and chimney of rough stone.")]
		public Color Stone = Color.white;

		[Tooltip("Raw rock: cliffs, boulders, caves.")]
		public Color Rock = Color.white;

		[Tooltip("Dressed stone: corners, sills, steps.")]
		public Color Trim = Color.white;

		[Tooltip("Shingles or thatch.")]
		public Color Roof = Color.white;

		[Tooltip("Doors and shutters.")]
		public Color Paint = new Color(0.30f, 0.45f, 0.50f);

		[Tooltip("Boards on the walls.")]
		public Color Board = Color.white;

		[Tooltip("Sails, banners, awnings, tents.")]
		public Color Cloth = new Color(0.62f, 0.20f, 0.17f);

		[Tooltip("Borders, stripes and emblems on the cloth.")]
		public Color ClothTrim = new Color(0.88f, 0.78f, 0.55f);

		[Tooltip("Bare ground, sand or ash that belongs to the building.")]
		public Color Earth = Color.white;

		[Tooltip("Vines, vegetable rows and brushwood.")]
		public Color Leaf = Color.white;

		[Tooltip("What shines by itself: crystals, runes, portals.")]
		public Color Glow = new Color(0.45f, 0.80f, 1f);

		public StructurePalette Clone() => (StructurePalette)MemberwiseClone();

		/// <summary>The colour laid over a surface.</summary>
		public Color Of(Surface surface)
		{
			switch (surface)
			{
				case Surface.Plaster: return Plaster;
				case Surface.Timber:
				case Surface.Log: return Timber;
				case Surface.Stone:
				case Surface.Brick: return Stone;
				case Surface.Rock: return Rock;
				case Surface.StoneTrim:
				case Surface.Carved: return Trim;
				case Surface.Shingle:
				case Surface.Thatch: return Roof;
				case Surface.Paint: return Paint;
				case Surface.Board: return Board;
				case Surface.Cloth: return Cloth;
				case Surface.ClothTrim: return ClothTrim;
				case Surface.Earth: return Earth;
				case Surface.Leaves: return Leaf;
				case Surface.Crystal:
				case Surface.Glow: return Glow;
				default: return Color.white;
			}
		}
	}

	/// <summary>A building to start from: what to ask the planner for, and the colours it wears.</summary>
	[Serializable]
	public sealed class StructurePresetData
	{
		public string Name = "House";

		[TextArea]
		public string Description = "";

		public StructureSpec Spec = new StructureSpec();
		public StructurePalette Palette = new StructurePalette();

		[Tooltip("Its walls make it what it is: it keeps them in every style whose people build such walls.")]
		public bool KeepsWalls;

		[Tooltip("Wear the colours above; otherwise the style's.")]
		public bool OwnColours = true;

		public StructurePresetData Clone() => new StructurePresetData { Name = Name, Description = Description, Spec = Spec.Clone(), Palette = Palette.Clone(), OwnColours = OwnColours, KeepsWalls = KeepsWalls };
	}

	/// <summary>The presets the module comes with.</summary>
	public static class BuiltinPresets
	{
		private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

		private static StructurePresetData Make(string name, string description, StructurePurpose purpose, float lot, Facing ground, Facing upper, Facing roof, float pitch, StructurePalette palette)
		{
			return new StructurePresetData
			{
				Name = name,
				Description = description,
				Palette = palette,
				Spec = new StructureSpec { Purpose = purpose, Lot = new Vector2(lot, lot), GroundWalls = ground, UpperWalls = upper, RoofCover = roof, RoofPitch = pitch },
			};
		}

		public static StructurePresetData[] All()
		{
			var clay = Rgb(1f, 0.92f, 0.86f);
			var slate = Rgb(0.66f, 0.76f, 0.92f);
			var dark = Rgb(0.72f, 0.68f, 0.66f);
			var presets = new[]
			{
				Make("Village Cottage", "A small timber-framed home under thatch: one warm room with a hearth, a bedroom and a pantry.", StructurePurpose.Cottage, 16f, Facing.Timber, Facing.Timber, Facing.Thatch, 1.05f,
					new StructurePalette { Paint = Rgb(0.33f, 0.47f, 0.34f), Timber = dark }),
				Make("Stone Cottage", "Thick rubble walls and a slate roof.", StructurePurpose.Cottage, 16f, Facing.Stone, Facing.Stone, Facing.Shingle, 0.95f,
					new StructurePalette { Paint = Rgb(0.62f, 0.27f, 0.22f), Roof = slate }),
				Make("Log Cabin", "Round logs, a big chimney and a veranda to sit on.", StructurePurpose.Cottage, 16f, Facing.Log, Facing.Board, Facing.Shingle, 0.8f,
					new StructurePalette { Paint = Rgb(0.42f, 0.33f, 0.24f), Roof = Rgb(0.80f, 0.84f, 0.70f), Timber = Rgb(0.90f, 0.84f, 0.76f), Board = Rgb(0.80f, 0.68f, 0.56f) }),
				Make("Family House", "Two floors: hall, living room and kitchen below, bedrooms off the landing above.", StructurePurpose.House, 16f, Facing.Stone, Facing.Timber, Facing.Shingle, 0.9f,
					new StructurePalette { Paint = Rgb(0.30f, 0.44f, 0.52f), Roof = clay }),
				Make("Farmhouse", "Weatherboards, white trim and a long veranda.", StructurePurpose.House, 16f, Facing.Board, Facing.Board, Facing.Shingle, 0.85f,
					new StructurePalette { Paint = Rgb(0.48f, 0.24f, 0.20f), Roof = Rgb(0.78f, 0.74f, 0.74f), Board = Rgb(1.10f, 1.08f, 1.02f), Timber = Rgb(0.86f, 0.80f, 0.74f) }),
				Make("Town House", "Brick below and beams above, for a street of neighbours.", StructurePurpose.House, 16f, Facing.Brick, Facing.Timber, Facing.Shingle, 1f,
					new StructurePalette { Paint = Rgb(0.24f, 0.32f, 0.30f), Roof = Rgb(0.74f, 0.72f, 0.78f), Timber = Rgb(0.62f, 0.56f, 0.54f) }),
				Make("Manor", "A wide house with wings, a turning staircase and rooms to spare.", StructurePurpose.Manor, 24f, Facing.Stone, Facing.Timber, Facing.Shingle, 0.95f,
					new StructurePalette { Paint = Rgb(0.45f, 0.20f, 0.20f), Roof = clay, Timber = dark }),
				Make("Stone Manor", "Stone to the eaves under a slate roof, for somebody who has arrived.", StructurePurpose.Manor, 32f, Facing.Stone, Facing.Stone, Facing.Shingle, 0.95f,
					new StructurePalette { Paint = Rgb(0.24f, 0.32f, 0.46f), Roof = slate, Stone = Rgb(1.08f, 1.04f, 0.96f) }),
				Make("Shop", "A shop floor with wide windows on the street; the keeper lives above.", StructurePurpose.Shop, 16f, Facing.Stone, Facing.Timber, Facing.Shingle, 1f,
					new StructurePalette { Paint = Rgb(0.28f, 0.42f, 0.34f), Roof = clay }),
				Make("Inn", "A taproom, a kitchen and bedrooms along the landing.", StructurePurpose.Inn, 24f, Facing.Stone, Facing.Timber, Facing.Shingle, 0.85f,
					new StructurePalette { Paint = Rgb(0.60f, 0.42f, 0.20f), Roof = Rgb(0.92f, 0.80f, 0.74f), Plaster = Rgb(1f, 0.95f, 0.82f) }),
				Make("Watchtower", "Three floors of stone with a lookout all round.", StructurePurpose.Tower, 16f, Facing.Stone, Facing.Stone, Facing.Shingle, 0.8f,
					new StructurePalette { Paint = Rgb(0.40f, 0.33f, 0.26f), Roof = slate }),
				Make("Barn", "One tall room with cart doors, stalls and hay.", StructurePurpose.Barn, 24f, Facing.Board, Facing.Board, Facing.Shingle, 0.85f,
					new StructurePalette { Paint = Rgb(0.50f, 0.36f, 0.24f), Board = Rgb(0.86f, 0.46f, 0.38f), Roof = Rgb(0.78f, 0.74f, 0.72f) }),
				Make("Chapel", "A nave with tall windows behind a bell tower.", StructurePurpose.Chapel, 24f, Facing.Stone, Facing.Stone, Facing.Shingle, 1.1f,
					new StructurePalette { Paint = Rgb(0.36f, 0.26f, 0.20f), Roof = slate, Stone = Rgb(1.08f, 1.06f, 1f) }),
				Make("Longhouse", "A great hall round an open fire, logs below and thatch above.", StructurePurpose.Longhouse, 24f, Facing.Log, Facing.Board, Facing.Thatch, 1.15f,
					new StructurePalette { Paint = Rgb(0.46f, 0.28f, 0.18f), Timber = Rgb(0.80f, 0.72f, 0.66f), Board = Rgb(0.72f, 0.58f, 0.46f), Roof = Rgb(0.92f, 0.88f, 0.80f) }),
			};
			presets[2].Spec.Entry = EntryForm.Veranda;
			presets[2].Spec.Dormers = false;
			presets[4].Spec.Entry = EntryForm.Veranda;
			presets[5].Spec.Entry = EntryForm.Canopy;
			foreach (int own in new[] { 1, 2, 4, 5, 7, 11, 13 }) presets[own].KeepsWalls = true;
			return presets;
		}

		/// <summary>The preset of a name, or null.</summary>
		public static StructurePresetData Find(string name)
		{
			foreach (StructurePresetData preset in All())
			{
				if (preset.Name == name) return preset;
			}
			return null;
		}
	}
}
