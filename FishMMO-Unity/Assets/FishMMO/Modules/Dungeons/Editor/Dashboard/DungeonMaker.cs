#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Celestial;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Makes the design of a new dungeon from a <see cref="DungeonWish"/>. Its scene is built as any other design's is.</summary>
	public static class DungeonMaker
	{
		/// <summary>Degrees between the points of a planet that are asked for their land.</summary>
		private const int Grid = 12;

		/// <summary>"A small Cavern dungeon in the Karst, 6 rooms to the boss on 2 floors, made for Hill Giant."</summary>
		public static string Words(DungeonWish wish)
		{
			DungeonSettings s = wish.Settings();
			string style = wish.Style == DungeonStyle.Any ? string.Empty : DungeonStyles.Name(wish.Style) + " ";
			return $"A {DungeonKitBook.SizeWords(wish.Size).ToLowerInvariant()} {style}dungeon, {DungeonKitBook.Spaced(wish.Biome)}: {s.MainRooms} rooms to the boss on {s.Floors} {DungeonFacts.Plural(s.Floors, "floor")}"
				+ (wish.Race != null ? $", made for {DungeonWho.Of(wish.Race).Words}." : ".");
		}

		/// <summary>
		/// The entrance a new dungeon gets when nobody picked one: the first in the world that leads nowhere and stands in that
		/// land, else a free spot of that land on a planet, the home world before the others.
		/// </summary>
		/// <param name="why">What was found, in a sentence.</param>
		public static DungeonPlace FindPlace(string biome, DungeonPageServices services, IEnumerable<DungeonPlace> entrances, out string why)
		{
			foreach (DungeonPlace one in entrances)
			{
				if (one.IsOpen && services.Choose(one)?.Biome == biome)
				{
					why = $"Its entrance is {one.Name} in {one.HostScene}.";
					return one;
				}
			}
			WorldBody home = FishMMO.Shared.WorldDesign.SceneWorldSystems.HomeWorld();
			List<WorldBody> bodies = services.Bodies();
			if (home != null && bodies.Remove(home))
			{
				bodies.Insert(0, home);
			}
			List<DungeonDesign> designs = DungeonDesignLibrary.All();
			foreach (WorldBody body in bodies)
			{
				// From the middle outwards: a pole is a poor place for an entrance.
				for (int ring = 0; ring <= 72; ring = ring > 0 ? -ring : -ring + Grid)
				{
					for (int longitude = 0; longitude < 360; longitude += Grid)
					{
						int east = longitude > 180 ? longitude - 360 : longitude, north = ring;
						if (designs.Exists(d => d.Body == body && Math.Abs(d.Latitude - north) < 1.0 && Math.Abs(d.Longitude - east) < 1.0))
						{
							continue;
						}
						DungeonPlace spot = services.Free(body, north, east, 0f);
						if (spot?.Biome != null && BiomeSuites.Find(spot.Biome.name)?.Biome == biome)
						{
							why = $"It has a place of its own on {body.ResolvedName}, as no open entrance stands in that land.";
							return spot;
						}
					}
				}
			}
			if (bodies.Count == 0)
			{
				why = "There is no planet to put it on.";
				return null;
			}
			why = $"No planet has that land, so it looks out on {bodies[0].ResolvedName}.";
			return services.Free(bodies[0], 0.0, 0.0, 0f);
		}

		/// <summary>The design of a new dungeon, saved, named and linked to its place; nothing of it is built yet.</summary>
		public static DungeonDesign Make(DungeonWish wish, DungeonPageServices services, List<string> notes, string folder = DungeonDesignLibrary.Folder)
		{
			DungeonDesign design = DungeonDesignLibrary.Create(wish.Preset, folder);
			services.Settle(design, wish.Preset, notes);
			design.Settings.Style = wish.Style;
			DungeonWish.Resize(design.Settings, wish.Preset.Size, wish.Size);
			if (wish.Race != null)
			{
				design.Races = new List<RaceTemplate> { wish.Race };
				design.BossRace = null;
				design.Enemies.Clear();
				design.StrongEnemies.Clear();
				design.Boss = null;
				DungeonSizes.FitAll(design.Settings, new[] { DungeonWho.Of(wish.Race) }, DungeonWho.Of(wish.Race));
			}
			if (wish.Place != null)
			{
				DungeonLandChoice belongs = services.Choose(wish.Place);
				if (belongs != null && belongs.Seed != 0 && belongs.Preset?.Name == wish.Preset.Name)
				{
					// The world's cut draws the entrance for this very dungeon.
					design.Seed = (long)belongs.Seed;
				}
				DungeonPlaces.Assign(design, wish.Place);
				DungeonWayIn.FindSeed(design);
				string name = services.SuggestName(wish.Place);
				if (!string.IsNullOrEmpty(name))
				{
					DungeonDesignLibrary.Name(design, name);
					DungeonDesignLibrary.MatchFile(design);
				}
			}
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssetIfDirty(design);
			return design;
		}
	}
}
#endif
