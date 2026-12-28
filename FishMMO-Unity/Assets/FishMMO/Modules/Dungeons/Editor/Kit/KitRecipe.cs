#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The shapes a kit's walls, ceilings, floors and pillars can have. <see cref="Usual"/> is the form's own: dressed stone for
	/// a built kit, broken rock for a cave, cliff and bank for an open one. Every other is a set of pieces shared by all the
	/// kits that ask for it, whatever they are coloured.
	/// </summary>
	public enum KitShape
	{
		Usual = 0,
		/// <summary>Tall six-sided columns.</summary>
		Basalt = 1,
		/// <summary>Smooth scallops, icicles and flowstone of ice.</summary>
		Ice = 2,
		/// <summary>Roots down the walls and boughs across the ceiling; in a built kit, timber frames and boards.</summary>
		Wood = 3,
		/// <summary>Dripstone: curtains, stalactites and stalagmites.</summary>
		Karst = 4,
		/// <summary>Ribbed tunnels with ledges where the lava stood.</summary>
		LavaTube = 5,
		/// <summary>Beds of cubes and crusts.</summary>
		Salt = 6,
		/// <summary>Knobs, fans and tubes.</summary>
		Coral = 7,
		/// <summary>Clusters of blades.</summary>
		Crystal = 8,
		/// <summary>Soft packed dust and craters, for airless ground.</summary>
		Regolith = 9,
		/// <summary>Riveted plates and ribs.</summary>
		Metal = 10,
		/// <summary>Plastered earth with every edge rounded, on round poles.</summary>
		Adobe = 11,
		/// <summary>Boulders and split stone, laid as they were found.</summary>
		Rough = 12,
		/// <summary>Great smooth blocks, leaning walls and flaring cornices.</summary>
		Temple = 13,
		/// <summary>Fluted columns, panelled walls and gilded mouldings.</summary>
		Palace = 14,
		/// <summary>For floors: laid flat, for a look that has its own stones painted on it.</summary>
		Painted = 15,
		/// <summary>Standing walls of laid stone round open ground, whole or in ruins; only open kits have pieces of it.</summary>
		Masonry = 16,
	}

	/// <summary>What one surface of a kit is made of.</summary>
	[Serializable]
	public struct KitSurface
	{
		public DungeonSurface Surface;
		/// <summary>
		/// A material of the generated art by its name (<c>Structure_Stone</c>, <c>Rock_Basalt</c>, <c>Ice_GlacialBlue</c>), or the
		/// asset path of a material or of a terrain layer.
		/// </summary>
		public string Look;
		/// <summary>Over the look's own colour.</summary>
		public Color Tint;
		/// <summary>Metres one repeat of the texture covers; 0 takes the look's own.</summary>
		public float Metres;
		/// <summary>Over the look's own smoothness: more for what is wet or polished. 0 is taken as 1.</summary>
		public float Shine;

		public KitSurface(DungeonSurface surface, string look, Color? tint = null, float metres = 0f, float shine = 1f)
		{
			Surface = surface;
			Look = look;
			Tint = tint ?? Color.white;
			Metres = metres;
			Shine = shine;
		}
	}

	/// <summary>
	/// The masonry looks as one cut stone. A wall shows its courses in its paint; on a pillar, a beam, a slab or a splinter,
	/// whose joints are cut into the piece, the same paint is brickwork that runs across them.
	/// </summary>
	public static class KitMasonry
	{
		/// <summary>Bodies with painted joints, and their colour over the smooth one's.</summary>
		private static readonly (string Body, Color Over)[] Coursed =
		{
			("Structure_Stone", new Color(0.94f, 0.94f, 0.94f)),
			("Structure_Sandstone", new Color(1.14f, 0.94f, 0.71f)),
			("Structure_Fieldstone", new Color(0.75f, 0.757f, 0.757f)),
		};

		/// <summary>The same surface in stone without joints; the surface itself where its look has none.</summary>
		public static KitSurface Dressed(KitSurface surface)
		{
			foreach ((string body, Color over) in Coursed)
			{
				if (surface.Look != body && !surface.Look.StartsWith(body + "_", StringComparison.Ordinal))
				{
					continue;
				}
				Color tint = surface.Tint * over;
				string finish = string.Empty;
				foreach (string part in surface.Look.Substring(body.Length).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries))
				{
					if (part.Length == 8)
					{
						tint *= SuiteLooks.Colour(part.Substring(0, 6));
					}
					else
					{
						finish = "_" + part;
					}
				}
				float most = Mathf.Max(1f, tint.maxColorComponent);
				surface.Look = "Structure_Monolith" + finish;
				surface.Tint = new Color(tint.r / most, tint.g / most, tint.b / most, 1f);
				break;
			}
			return surface;
		}

		/// <summary>Whether a built kit cuts this surface's joints itself.</summary>
		public static bool Cut(DungeonSurface surface)
		{
			return surface == DungeonSurface.Floor || surface == DungeonSurface.Steps || surface == DungeonSurface.Trim || surface == DungeonSurface.Ceiling || surface == DungeonSurface.Rubble || surface == DungeonSurface.Rock;
		}
	}

	/// <summary>
	/// A dungeon kit as data: which shapes, what they are made of, who used it. DungeonKitBuilder makes the kit's assets from
	/// it. A recipe never brings meshes of its own, so another kit costs its materials and a list.
	/// </summary>
	[Serializable]
	public sealed class KitRecipe
	{
		/// <summary>Unique, stable and fit for a file name: the kit's asset and its address (<see cref="Address"/>).</summary>
		public string Id;
		/// <summary>What people read; the id when empty.</summary>
		public string Name;
		public string About;
		public SpaceForm Form = SpaceForm.Built;
		/// <summary>The kit whose slots and surfaces fill whatever this one leaves out: another recipe's id, or empty for the form's own base.</summary>
		public string Base;
		/// <summary>
		/// Kits that name the same group share one set of texture arrays, so a dungeon of several of them loads it once. Give a
		/// biome's kits its name; empty is a set of the kit's own.
		/// </summary>
		public string Textures;

		public List<KitSurface> Surfaces = new List<KitSurface>();
		public KitShape Walls, Ceilings, Floors, Pillars;
		/// <summary>How worn it is, 0 to 1: how often cracked and broken pieces are picked over whole ones.</summary>
		public float Wear = 0.4f;
		/// <summary>Growths and litter scattered over it (<see cref="KitDressings"/>); one named twice is thicker.</summary>
		public List<string> Dressing = new List<string>();

		/// <summary>What its rooms were for (<see cref="DungeonDressing.RoomNames"/>); one named twice is likelier.</summary>
		public List<string> Uses = new List<string>();
		/// <summary>Naming keys of the races that live there, the likeliest first.</summary>
		public List<string> Races = new List<string>();
		/// <summary>Words of the biomes' names it suits.</summary>
		public List<string> Lands = new List<string>();
		/// <summary>The finish its furniture wears: a name of the structure kit's StructureFinish (None, Mossy, Charred, Algae).</summary>
		public string Finish = "None";

		/// <summary>Over an ordinary flame's colour.</summary>
		public Color Fire = Color.white;
		/// <summary>What floats in its rooms, how far one sees, and the light where no fire reaches.</summary>
		public DungeonAir Air = DungeonAir.Still;

		/// <summary>The kit's address: what designs, mixes and biomes name it by.</summary>
		public string Address => AddressOf(Id);

		public static string AddressOf(string id) => "Dungeons/Kit/" + id;

		public string Title => string.IsNullOrEmpty(Name) ? Id : Name;

		public KitRecipe With(DungeonSurface surface, string look, Color? tint = null, float metres = 0f, float shine = 1f)
		{
			Surfaces.RemoveAll(s => s.Surface == surface);
			Surfaces.Add(new KitSurface(surface, look, tint, metres, shine));
			return this;
		}

		/// <summary>What is wrong with the recipe itself, in plain words; empty when it can be built.</summary>
		public List<string> Problems()
		{
			var problems = new List<string>();
			if (string.IsNullOrWhiteSpace(Id) || Id.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|', '.' }) >= 0)
			{
				problems.Add($"The kit id '{Id}' cannot be a file name.");
			}
			foreach (KitSurface surface in Surfaces)
			{
				if (string.IsNullOrEmpty(surface.Look))
				{
					problems.Add($"{Title}: its {surface.Surface} names no look.");
				}
			}
			foreach (string use in Uses)
			{
				if (!new List<string>(DungeonDressing.RoomNames).Contains(use))
				{
					problems.Add($"{Title}: no room is used as '{use}'.");
				}
			}
			foreach (string growth in Dressing)
			{
				if (Array.IndexOf(KitDressings.All, growth) < 0)
				{
					problems.Add($"{Title}: there is no dressing '{growth}'.");
				}
			}
			if (Base == Id && !string.IsNullOrEmpty(Id))
			{
				problems.Add($"{Title} is its own base.");
			}
			return problems;
		}
	}

	/// <summary>The growths and litter a recipe can scatter.</summary>
	public static class KitDressings
	{
		public const string Stones = "Stones", Bones = "Bones", Roots = "Roots", Mushrooms = "Mushrooms", Crystals = "Crystals", Icicles = "Icicles", Dripstone = "Dripstone",
			SnowDrift = "SnowDrift", SandDrift = "SandDrift", AshHeap = "AshHeap", Moss = "Moss", Coral = "Coral", Salt = "Salt", Driftwood = "Driftwood";

		public static readonly string[] All = { Stones, Bones, Roots, Mushrooms, Crystals, Icicles, Dripstone, SnowDrift, SandDrift, AshHeap, Moss, Coral, Salt, Driftwood };
	}
}
#endif
