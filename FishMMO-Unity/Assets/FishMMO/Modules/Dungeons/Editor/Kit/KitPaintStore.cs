#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The painted surfaces by name, each painted once and kept with the project's other working files. A name is
	/// <c>paint:Stone+Mossy</c>; with <c>~</c> before the body it is the same in a middling grey, for a palette to colour.
	/// </summary>
	internal static class KitPaintStore
	{
		public const string Prefix = "paint:";
		/// <summary>To be raised with every change of what the painter paints.</summary>
		public const int Version = 4;
		/// <summary>The bodies painted anew since <see cref="Version"/> was last raised, and how often: the others are kept. To be emptied when it is raised.</summary>
		private static readonly Dictionary<string, int> repainted = new Dictionary<string, int> { { "Iron", 1 } };
		/// <summary>What is laid over every surface near by. Always the first square of a set (FishDungeonLit.hlsl).</summary>
		public const string Grain = Prefix + "Grain";
		/// <summary>How light the middling grey is.</summary>
		public const float Pale = 0.42f;
		private const string Folder = "Library/FishMMO/KitPaint";
		private static readonly string[] Finishes = { "Mossy", "Charred", "Algae" };

		/// <summary>What the rocks and ices of the biomes are like to build in, by name; any other is broken rock.</summary>
		private static readonly Dictionary<string, string> kinds = Kinds();
		/// <summary>Their own art is what they are known by: glass, crystals and what glows in its cracks.</summary>
		private static readonly string[] Own = { "Obsidian", "Halite", "Hyaloclastite", "Pyrite" };

		private static Dictionary<string, string> Kinds()
		{
			var of = new Dictionary<string, string>();
			void Add(string body, string names)
			{
				foreach (string name in names.Split(' '))
				{
					of.Add(name, body);
				}
			}
			Add(KitPaint.BedsBody, "Limestone Gneiss Sandstone Dolomite Slate Schist Shale Redbed Flysch Greywacke Mudstone Marl Chalk Gypsum Anhydrite Alunite Caliche Travertine Sinter Molasse Furrow Platebasalt Duneslab Flagrock Chert Radiolarite Phosphorite Strand Striated Duststone Laterite Loess Beachrock Carstone Hazestone Tessera Sarsen Saltrock Rhine");
			Add(KitPaint.RubbleBody, "Till Moraine Breccia Conglomerate Suevite Rubble Cobble BlockFall Imbricated Nodule CoralRag CoralRubble Oysterbank Permafrost DarkLag Moundstone Mangancrust");
			Add(KitPaint.GlacierBody, "Ice IceCobble BrineIce MarineIce MethaneIce NitrogenIce RaftIce SableIce SulcusIce WaterIce Firn Cryokarst Cryolava Leadfrost");
			return of;
		}

		/// <summary>The painted surface for one of the biomes' own rocks (<c>Rock_Basalt</c>, <c>Ice_Sea</c>), always grey, for the rock's colour to be laid on.</summary>
		public static bool ForRock(string material, out string path, out float metres)
		{
			path = null;
			metres = 0f;
			bool ice = material.StartsWith("Ice_", StringComparison.Ordinal);
			if (!ice && !material.StartsWith("Rock_", StringComparison.Ordinal))
			{
				return false;
			}
			string name = material.Substring(ice ? 4 : 5);
			if (Array.IndexOf(Own, name) >= 0)
			{
				return false;
			}
			string body = ice ? KitPaint.GlacierBody : kinds.TryGetValue(name, out string known) ? known : KitPaint.CragBody;
			path = Prefix + "~" + body;
			metres = DungeonSwaps.MetresOf(body);
			return true;
		}

		/// <summary>What the grounds of the biomes are like to walk on, by how their names begin; the first that fits is taken.</summary>
		private static readonly (string body, string names)[] grounds =
		{
			(null, "FlagstoneMoppen FlagstoneBitumen"),
			("Fieldstone", "FlagstoneBollenstein FlagstoneErratic FlagstoneHella BasaltRhenish"),
			(KitPaint.PavingBody, "Flagstone PathTobiishi PathSlab PathBasalt PathFortress PathKarren PathTuff"),
			(KitPaint.CragBody, "Rock_ RockFell RockPhonolite RockSkerry Basalt Pahoehoe Limestone Cliff Tuff Mudstone Caliche Greywacke Dolerite Peridotite Rag Redbed Reef Chalk"),
			(KitPaint.BedsBody, "Sandstone"),
			(KitPaint.RubbleBody, "Rock Gravel Pebbles Cinder"),
			(KitPaint.MireBody, "PathMud Mud Silt Peat Sphagnum Clay"),
			(KitPaint.DriftBody, "PathSnow Snow Frost"),
			(KitPaint.DustBody, "PathAsh Ash Regolith Dust Tholin Sulphur Salt Sinter"),
			(KitPaint.SandBody, "PathSand PathSwept PathDune PathStrand Sand Marl"),
			(KitPaint.SwardBody, "Moss Lichen"),
			(KitPaint.GlacierBody, "Ice Lineae"),
			(KitPaint.TroddenBody, "Path Soil Loess ForestFloor JungleFloor NeedleLitter"),
		};

		/// <summary>The painted surface for one of the biomes' own grounds (<c>Ground_PathGrit</c>), always grey, for the ground's colour to be laid on. False for grass and whatever else is best left.</summary>
		public static bool ForGround(string layer, out string path, out float metres)
		{
			path = null;
			metres = 0f;
			const string Start = "Ground_";
			if (!layer.StartsWith(Start, StringComparison.Ordinal))
			{
				return false;
			}
			// So that a name can be asked for whole: "Sand_" is not "Sandstone_".
			string name = layer.Substring(Start.Length) + "_";
			foreach ((string body, string names) in grounds)
			{
				foreach (string begins in names.Split(' '))
				{
					if (name.StartsWith(begins, StringComparison.Ordinal))
					{
						if (body == null)
						{
							return false;
						}
						path = Prefix + "~" + body;
						metres = DungeonSwaps.MetresOf(body);
						return true;
					}
				}
			}
			return false;
		}

		public static bool Is(string path) => path != null && path.StartsWith(Prefix, StringComparison.Ordinal);

		/// <summary>
		/// The painted surface for a material of the structure kit (<c>Structure_Stone_8E8A80FF_Mossy</c>) with the colour a palette
		/// gave it, if it did. False for one the painter does not know.
		/// </summary>
		public static bool For(string material, out string path, out Color? colour, out float metres)
		{
			path = null;
			colour = null;
			metres = 0f;
			string[] parts = material.Split('_');
			if (parts.Length < 2 || parts[0] != "Structure" || !KitPaint.Knows(parts[1]))
			{
				return false;
			}
			string finish = string.Empty;
			for (int i = 2; i < parts.Length; i++)
			{
				if (parts[i].Length == 8 && ColorUtility.TryParseHtmlString("#" + parts[i], out Color own))
				{
					colour = own;
				}
				else if (Array.IndexOf(Finishes, parts[i]) >= 0)
				{
					finish = "+" + parts[i];
				}
				else
				{
					return false;
				}
			}
			if (colour.HasValue && DungeonSwaps.PictureOf(parts[1])?.KeepsColour == true)
			{
				// Somebody's own pictures, to be seen as they are.
				colour = null;
			}
			path = Prefix + (colour.HasValue ? "~" : string.Empty) + parts[1] + finish;
			metres = DungeonSwaps.MetresOf(parts[1]);
			return true;
		}

		/// <summary>What a painted surface is called by the painter: <c>paint:~Stone+Mossy</c> is Stone.</summary>
		public static string BodyOf(string path) => path.Substring(Prefix.Length).TrimStart('~').Split('+')[0];

		/// <summary>Changes with every change of how a surface is painted.</summary>
		public static string VersionOf(string path) => repainted.TryGetValue(BodyOf(path), out int times) ? $"{Version}.{times}" : Version.ToString();

		/// <summary>What somebody's own pictures in place of a painted surface are made from; null when it is painted.</summary>
		public static string GivenPrint(string path) => DungeonSwaps.PicturePrint(BodyOf(path));

		/// <summary>One map of a painted surface, <paramref name="side"/> pixels square.</summary>
		public static Color32[] Map(string path, ProceduralArtLookArrays.Kind kind, int side)
		{
			string name = path.Substring(Prefix.Length), given = GivenPrint(path), file = $"{Folder}/{name.Replace('~', '-')} {kind} {side} v{VersionOf(path)}{(given != null ? " " + Hash128.Compute(given) : string.Empty)}.bin";
			if (File.Exists(file))
			{
				byte[] kept = File.ReadAllBytes(file);
				if (kept.Length == side * side * 4)
				{
					var map = new Color32[side * side];
					for (int i = 0; i < map.Length; i++)
					{
						map[i] = new Color32(kept[i * 4], kept[i * 4 + 1], kept[i * 4 + 2], kept[i * 4 + 3]);
					}
					return map;
				}
			}
			bool pale = name[0] == '~';
			string[] parts = name.Substring(pale ? 1 : 0).Split('+');
			PictureSwap swap = DungeonSwaps.PictureOf(parts[0]);
			string finish = parts.Length > 1 ? parts[1] : null;
			KitPaint paint = swap != null ? SwapPictures.Paint(swap, parts[0], finish, side) : KitPaint.Of(parts[0], finish, side);
			if (pale)
			{
				paint.Fade(Pale);
			}
			Color32[] made = kind == ProceduralArtLookArrays.Kind.Colour ? paint.ColourMap() : kind == ProceduralArtLookArrays.Kind.Normal ? paint.NormalMap() : paint.MaskMap();
			var bytes = new byte[made.Length * 4];
			for (int i = 0; i < made.Length; i++)
			{
				bytes[i * 4] = made[i].r;
				bytes[i * 4 + 1] = made[i].g;
				bytes[i * 4 + 2] = made[i].b;
				bytes[i * 4 + 3] = made[i].a;
			}
			Directory.CreateDirectory(Folder);
			File.WriteAllBytes(file, bytes);
			return made;
		}
	}
}
#endif
