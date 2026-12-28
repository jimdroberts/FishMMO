using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Homes and halls: the planner's houses as types, one for each preset.</summary>
	internal static class HousesTypes
	{
		private static readonly string[] shapes = { "Rectangle", "L", "T", "U" };
		private static readonly string[] grounds = { "Stone base", "Platform on poles" };
		private static readonly string[] entries = { "Steps", "Canopy", "Porch", "Veranda" };

		internal static void Add(List<StructureType> list)
		{
			foreach (StructurePresetData preset in BuiltinPresets.All())
			{
				StructurePresetData source = preset;
				StructureSpec spec = source.Spec;
				bool home = spec.Purpose != StructurePurpose.Tower && spec.Purpose != StructurePurpose.Barn && spec.Purpose != StructurePurpose.Chapel;
				var type = new StructureType("house." + source.Name.ToLowerInvariant().Replace(' ', '-'), source.Name, source.Description, b => House(b, source))
					.Size(spec.Lot.x, spec.Lot.y, StructureMeasures.MaxHeight).Budget(260000, 16).Walked()
					.Whole("Width", 3, 12, 0, "How wide the main part is, in steps of 2 m. 0 lets the seed choose.")
					.Whole("Depth", 3, 8, 0, "How deep the main part is, in steps of 2 m. 0 lets the seed choose.")
					.Choice("Shape", shapes, -1, "The outline seen from above.")
					.Choice("Entry", entries, spec.Entry == EntryForm.Any ? -1 : (int)spec.Entry - 1, "What stands at the front door.")
					.Number("Windows", 0f, 1f, spec.Windows, "How many of the outside walls get a window.")
					.Tick("Furnished", spec.Furnished, "Beds, tables, shelves.")
					.Tick("Yard", spec.Yard, "A fence round the lot with a gate and a path to the door.");
				if (home) type.Whole("Storeys", 1, 3, 0, "Floors above ground. 0 lets the seed choose.").Tick("Cellar", spec.Cellar, "Needs a hole in the ground.");
				if (home) type.Choice("Ground", grounds, -1, "What it stands on: in jungle and swamp homes keep their feet dry.");
				type.Palette = source.Palette;
				type.InPlaceOf(Replaced(source.Name));
				list.Add(type);
			}
		}

		/// <summary>The older points of interest this home can take the place of.</summary>
		private static string[] Replaced(string preset) => preset switch
		{
			"Village Cottage" => new[] { "TimberHouseSmall" },
			"Stone Cottage" => new[] { "StoneHouse", "ShepherdHut", "Bothy" },
			"Family House" => new[] { "TimberHouseLarge" },
			"Shop" => new[] { "ShopHouse", "CountingHouse" },
			"Inn" => new[] { "Tavern" },
			"Longhouse" => new[] { "Longhouse" },
			_ => Array.Empty<string>(),
		};

		private static void House(StructureBuild b, StructurePresetData source)
		{
			StructureSpec spec = source.Spec.Clone();
			spec.Seed = b.Spec.Seed;
			spec.Lot = b.Type.Lot;
			// These the planner chooses itself when nobody asks: it knows which of them go together.
			spec.Width = Asked(b, "Width");
			spec.Depth = Asked(b, "Depth");
			spec.Storeys = b.Type.Setting("Storeys") != null ? Asked(b, "Storeys") : 0;
			spec.Shape = b.Spec.TryGet("Shape", out float shape) && shape >= 0f ? (StructureShape)((int)shape + 1) : StructureShape.Any;
			spec.Entry = b.Spec.TryGet("Entry", out float entry) && entry >= 0f ? (EntryForm)((int)entry + 1) : source.Spec.Entry;
			spec.Windows = b.Number("Windows");
			spec.Furnished = b.Tick("Furnished");
			spec.Yard = b.Tick("Yard");
			spec.Cellar = b.Type.Setting("Cellar") != null && b.Tick("Cellar");
			if (!string.IsNullOrEmpty(b.Spec.Style))
			{
				Facing ground = spec.GroundWalls, upper = spec.UpperWalls;
				bool Kept(Facing walls) => source.KeepsWalls && Array.IndexOf(b.Style.Walls, walls) >= 0;
				spec.GroundWalls = Kept(ground) ? ground : b.Style.Ground;
				spec.UpperWalls = Kept(upper) ? upper : b.Style.Upper;
				// Clay covers flat roofs only; over the porch lies what grows there.
				spec.RoofCover = b.Style.Covered(b.Style.Roof == Facing.Adobe ? Facing.Thatch : b.Style.Roof);
				spec.RoofPitch = b.Style.Pitch;
				spec.Roof = b.Style.RoofForm;
			}
			if (b.Type.Setting("Ground") != null)
			{
				bool asked = b.Spec.TryGet("Ground", out float stands) && stands >= 0f;
				spec.Platform = asked ? stands >= 1f : !string.IsNullOrEmpty(b.Spec.Style) && b.Style.Platform;
			}
			if (spec.Platform)
			{
				// No cellar, no fence, and no chimney of stone on boards.
				spec.Cellar = spec.Yard = spec.Chimney = false;
				if (spec.GroundWalls == Facing.Stone || spec.GroundWalls == Facing.Brick) spec.GroundWalls = spec.UpperWalls == Facing.Stone || spec.UpperWalls == Facing.Brick ? Facing.Board : spec.UpperWalls;
				if (spec.UpperWalls == Facing.Stone || spec.UpperWalls == Facing.Brick) spec.UpperWalls = Facing.Board;
			}
			b.Built.Plan = b.House(spec);
		}

		private static int Asked(StructureBuild b, string setting) => b.Spec.TryGet(setting, out float value) && value >= b.Type.Setting(setting).Min ? (int)value : 0;
	}
}
