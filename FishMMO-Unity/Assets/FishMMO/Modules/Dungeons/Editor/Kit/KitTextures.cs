#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Cuts the textures kits need out of the project's art: three arrays for each set, holding only what its kits show. Kits
	/// of one biome name the same set, so a dungeon of several of them loads it once.
	/// </summary>
	internal sealed class KitTextures
	{
		/// <summary>One set to be made.</summary>
		public sealed class Order
		{
			public string Name;
			public readonly List<KitLook> Looks = new List<KitLook>();
			public KitTextureSet Set;
			internal readonly List<string> Keys = new List<string>();
			internal readonly List<KitTile>[] Tiles = { new List<KitTile>(), new List<KitTile>(), new List<KitTile>() };
			internal string Wanted;
			private Color[] means;

			public Order()
			{
				Add(KitLook.Grain);
			}

			public void Add(KitLook look)
			{
				if (!Keys.Contains(look.Key))
				{
					Keys.Add(look.Key);
					Looks.Add(look);
				}
			}

			/// <summary>The layer of a look in all three arrays.</summary>
			public int Layer(KitLook look) => Keys.IndexOf(look.Key);

			/// <summary>The average colour of a look's picture, as light. Once the set is made.</summary>
			public Color Mean(KitLook look)
			{
				if (means == null)
				{
					ProceduralArtLookArrays.Grid(Tiles[0].Count, ColourSide, out int columns, out int rows);
					means = Means(PathOf(KitFiles.Textures, Name, ProceduralArtLookArrays.Kind.Colour), columns, rows);
				}
				return means[Layer(look)];
			}

			/// <summary>The layer of a look's glow among the colours, or -1.</summary>
			public int GlowLayer(KitLook look)
			{
				return look.Glow.Path == null ? -1 : Tiles[0].FindLastIndex(t => t.Path == look.Glow.Path && t.Slice == look.Glow.Slice);
			}
		}

		/// <summary>A browser is given no more than this of any prop's texture either; how smooth and how hollow a place is needs less.</summary>
		private const int ColourSide = 1024, NormalSide = 512, MaskSide = 256;
		private const int Version = 2;
		/// <summary>Most cut squares held at once: a quarter of a gigabyte.</summary>
		private const int MostHeld = 64;

		private static readonly ProceduralArtLookArrays.Kind[] Kinds = ProceduralArtLookArrays.Kinds;

		public static string PathOf(string folder, string set, ProceduralArtLookArrays.Kind kind) => $"{folder}/{set}/{SceneLookArrayBaker.CompactPrefix}{set} {kind}.png";

		private static int Side(ProceduralArtLookArrays.Kind kind) => kind == ProceduralArtLookArrays.Kind.Colour ? ColourSide : kind == ProceduralArtLookArrays.Kind.Normal ? NormalSide : MaskSide;

		/// <summary>Makes the sets that are not up to date, and gives every order its <see cref="Order.Set"/>. False when it was stopped.</summary>
		public static bool Make(IReadOnlyList<Order> orders, KitFiles files, Func<string, float, bool> progress)
		{
			const string folder = KitFiles.Textures;
			var stamps = new Dictionary<string, string>();
			var stale = new List<Order>();
			foreach (Order order in orders)
			{
				foreach (KitLook look in order.Looks)
				{
					order.Tiles[0].Add(look.Colour);
					order.Tiles[1].Add(look.Normal);
					order.Tiles[2].Add(look.Mask);
				}
				foreach (KitLook look in order.Looks)
				{
					if (look.Glow.Path != null && !order.Tiles[0].Exists(t => t.Path == look.Glow.Path && t.Slice == look.Glow.Slice))
					{
						order.Tiles[0].Add(look.Glow);
					}
				}
				order.Wanted = Print(order, stamps);
				WorldEditorAssets.EnsureFolder($"{folder}/{order.Name}");
				order.Set = Load(folder, order.Name);
				if (!files.Same("textures " + order.Name, order.Wanted) || !order.Set.Whole)
				{
					stale.Add(order);
				}
			}
			// As many sets at a time as their squares can be held for: the art's own images are read once for all of them.
			for (int from = 0; from < stale.Count;)
			{
				int to = from, held = 0;
				while (to < stale.Count && (to == from || held + stale[to].Tiles[0].Count <= MostHeld))
				{
					held += stale[to++].Tiles[0].Count;
				}
				foreach (ProceduralArtLookArrays.Kind kind in Kinds)
				{
					if (progress != null && !progress($"cutting textures ({stale[from].Name})", (from + (int)kind / 3f * (to - from)) / stale.Count))
					{
						return false;
					}
					Write(stale.GetRange(from, to - from), kind, folder, files.Problems);
				}
				for (int i = from; i < to; i++)
				{
					Order order = stale[i];
					order.Set = Load(folder, order.Name);
					if (!order.Set.Whole)
					{
						throw new InvalidOperationException($"The textures of '{order.Name}' could not be read back as layers.");
					}
					files.Made("textures " + order.Name, order.Wanted);
				}
				from = to;
			}
			return true;
		}

		private static KitTextureSet Load(string folder, string set)
		{
			Texture2DArray Of(ProceduralArtLookArrays.Kind kind) => AssetDatabase.LoadAssetAtPath<Texture2DArray>(PathOf(folder, set, kind));
			return new KitTextureSet { Colour = Of(ProceduralArtLookArrays.Kind.Colour), Normal = Of(ProceduralArtLookArrays.Kind.Normal), Mask = Of(ProceduralArtLookArrays.Kind.Mask) };
		}

		/// <summary>The average of every square of a set's image; a sixteenth of the pixels tell it.</summary>
		private static Color[] Means(string path, int columns, int rows)
		{
			var means = new Color[columns * rows];
			var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
			try
			{
				if (!File.Exists(path) || !image.LoadImage(File.ReadAllBytes(path)))
				{
					throw new InvalidOperationException($"{path} cannot be read.");
				}
				Color32[] pixels = image.GetPixels32();
				int wide = image.width / columns, high = image.height / rows;
				for (int i = 0; i < means.Length; i++)
				{
					Color sum = Color.clear;
					int taken = 0;
					for (int y = 0; y < high; y += 4)
					{
						for (int x = 0; x < wide; x += 4, taken++)
						{
							sum += ((Color)pixels[(image.height - (i / columns + 1) * high + y) * image.width + i % columns * wide + x]).linear;
						}
					}
					means[i] = sum / taken;
				}
			}
			finally
			{
				Object.DestroyImmediate(image);
			}
			return means;
		}

		private static readonly Dictionary<string, Color[]> whole = new Dictionary<string, Color[]>();

		public static void Forget() => whole.Clear();

		/// <summary>The average colour, as light, of a picture of the project's art or of one of its squares.</summary>
		public static Color MeanOf(KitTile tile)
		{
			if (tile.Path == null)
			{
				return Color.white;
			}
			if (!whole.TryGetValue(tile.Path, out Color[] means))
			{
				int columns = 1, rows = 1;
				if (tile.Slice >= 0 && AssetImporter.GetAtPath(tile.Path) is TextureImporter importer)
				{
					var settings = new TextureImporterSettings();
					importer.ReadTextureSettings(settings);
					columns = Mathf.Max(1, settings.flipbookColumns);
					rows = Mathf.Max(1, settings.flipbookRows);
				}
				// All of them at once: the picture is large, and a kit asks for more than one.
				whole.Add(tile.Path, means = Means(tile.Path, columns, rows));
			}
			return means[Mathf.Clamp(tile.Slice, 0, means.Length - 1)];
		}

		/// <summary>Everything the arrays depend on: which squares in which order, and how old the images they are cut from are.</summary>
		private static string Print(Order order, Dictionary<string, string> stamps)
		{
			var text = new StringBuilder().Append(Version).Append('.').Append(KitPaintStore.Version).Append(' ').Append(ColourSide).Append(' ').Append(NormalSide).Append(' ').Append(MaskSide);
			foreach (List<KitTile> tiles in order.Tiles)
			{
				foreach (KitTile tile in tiles)
				{
					string stamp = string.Empty;
					if (tile.Path != null && !stamps.TryGetValue(tile.Path, out stamp))
					{
						var file = new FileInfo(tile.Path);
						stamps.Add(tile.Path, stamp = KitPaintStore.Is(tile.Path) ? $"{KitPaintStore.GivenPrint(tile.Path) ?? "gone"}{PaintStamp(tile.Path)}" : file.Exists ? $"{file.Length}" : "gone");
					}
					text.Append('\n').Append(tile).Append(' ').Append(stamp);
				}
			}
			return Hash128.Compute(text.ToString()).ToString();
		}

		/// <summary>Nothing for a surface painted as it was when the version was last raised: its sets are as they were.</summary>
		private static string PaintStamp(string path)
		{
			string version = KitPaintStore.VersionOf(path);
			return version == KitPaintStore.Version.ToString() ? string.Empty : " " + version;
		}

		private static void Write(List<Order> orders, ProceduralArtLookArrays.Kind kind, string folder, List<string> problems)
		{
			int side = Side(kind);
			var wanted = new Dictionary<string, HashSet<int>>();
			foreach (Order order in orders)
			{
				foreach (KitTile tile in order.Tiles[(int)kind])
				{
					if (tile.Path == null)
					{
						continue;
					}
					if (!wanted.TryGetValue(tile.Path, out HashSet<int> slices))
					{
						wanted.Add(tile.Path, slices = new HashSet<int>());
					}
					slices.Add(tile.Slice);
				}
			}
			var cut = new Dictionary<(string, int), Color32[]>();
			foreach (KeyValuePair<string, HashSet<int>> image in wanted)
			{
				if (KitPaintStore.Is(image.Key))
				{
					cut.Add((image.Key, 0), KitPaintStore.Map(image.Key, kind, side));
					continue;
				}
				Cut(image.Key, image.Value, side, cut);
			}
			var plain = new Color32[side * side];
			Color32 even = kind == ProceduralArtLookArrays.Kind.Colour ? new Color32(255, 255, 255, 255) : kind == ProceduralArtLookArrays.Kind.Normal ? new Color32(128, 128, 255, 255) : new Color32(0, 255, 128, 255);
			for (int i = 0; i < plain.Length; i++)
			{
				plain[i] = even;
			}
			string likePath = ProceduralArtLookArrays.ArrayPath(ProceduralArtLookArrays.StructureSetName, kind, 0);
			if (!(AssetImporter.GetAtPath(likePath) is TextureImporter like))
			{
				throw new InvalidOperationException($"{likePath} is not there: author the biome art first.");
			}
			foreach (Order order in orders)
			{
				List<KitTile> tiles = order.Tiles[(int)kind];
				if (!ProceduralArtLookArrays.Grid(tiles.Count, side, out int columns, out int rows))
				{
					throw new InvalidOperationException($"The kits of '{order.Name}' use {tiles.Count} different textures: too many for one set.");
				}
				var packed = new Texture2D(columns * side, rows * side, TextureFormat.RGBA32, false, true);
				try
				{
					packed.SetPixels32(new Color32[packed.width * packed.height]);
					for (int i = 0; i < tiles.Count; i++)
					{
						Color32[] square = tiles[i].Path == null ? plain : cut[(tiles[i].Path, tiles[i].Slice)];
						packed.SetPixels32(i % columns * side, packed.height - (i / columns + 1) * side, side, side, square);
					}
					string path = PathOf(folder, order.Name, kind);
					ProceduralArtPayload.WriteBytes(path, packed.EncodeToPNG(), problems);
					SceneLookArrayBaker.Import(path, like, columns, rows);
				}
				finally
				{
					Object.DestroyImmediate(packed);
				}
			}
		}

		/// <summary>Reads an image once and keeps the squares asked for, brought to <paramref name="side"/> pixels.</summary>
		private static void Cut(string path, HashSet<int> slices, int side, Dictionary<(string, int), Color32[]> cut)
		{
			int columns = 1, rows = 1;
			if (!slices.Contains(-1) && AssetImporter.GetAtPath(path) is TextureImporter importer)
			{
				var settings = new TextureImporterSettings();
				importer.ReadTextureSettings(settings);
				columns = Mathf.Max(1, settings.flipbookColumns);
				rows = Mathf.Max(1, settings.flipbookRows);
			}
			var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
			try
			{
				if (!File.Exists(path) || !source.LoadImage(File.ReadAllBytes(path)))
				{
					throw new InvalidOperationException($"{path} cannot be read.");
				}
				int wide = source.width / columns, high = source.height / rows;
				foreach (int slice in slices)
				{
					int at = Mathf.Max(0, slice);
					if (at >= columns * rows)
					{
						throw new InvalidOperationException($"{path} has no slice {at}.");
					}
					Color[] pixels = source.GetPixels(at % columns * wide, source.height - (at / columns + 1) * high, wide, high);
					cut.Add((path, slice), Resize(pixels, wide, high, side));
				}
			}
			finally
			{
				Object.DestroyImmediate(source);
			}
		}

		/// <summary>Averages down over whole pixels, or repeats them up.</summary>
		internal static Color32[] Resize(Color[] from, int wide, int high, int side)
		{
			var to = new Color32[side * side];
			Parallel.For(0, side, new ParallelOptions { MaxDegreeOfParallelism = 4 }, y =>
			{
				int y0 = y * high / side, y1 = Mathf.Max(y0 + 1, (y + 1) * high / side);
				for (int x = 0; x < side; x++)
				{
					int x0 = x * wide / side, x1 = Mathf.Max(x0 + 1, (x + 1) * wide / side);
					Color sum = default;
					for (int j = y0; j < y1; j++)
					{
						for (int i = x0; i < x1; i++)
						{
							sum += from[j * wide + i];
						}
					}
					to[y * side + x] = sum / ((x1 - x0) * (y1 - y0));
				}
			});
			return to;
		}
	}
}
#endif
