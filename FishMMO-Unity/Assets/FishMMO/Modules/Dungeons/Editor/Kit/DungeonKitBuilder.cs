#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Makes the kits' assets from their recipes. The shapes are written once, as prefabs in plain materials that all kits
	/// share (<see cref="KitShelf"/>); a kit is a list of them with its own materials, and one set of textures for the kits
	/// of a biome.
	/// </summary>
	/// <remarks>
	/// Made again, every asset is written over where it lies, so designs, scenes and hand-made kits that name it still do. A
	/// prefab that somebody put in a slot stays, and so does a weight somebody changed; a prefab keeps its number in its slot
	/// for good, because built dungeons remember it by that. The kits themselves are small and may be committed; what they are
	/// made of is generated art (<see cref="KitFiles"/>) and never is.
	/// </remarks>
	public static partial class DungeonKitBuilder
	{
		public const string Folder = "Assets/FishMMO/Modules/Dungeons/Templates/Kits";
		/// <summary>The Addressables group of the kits that dungeons use.</summary>
		public const string GroupName = "Dungeon_Kits";
		private const string ShaderName = "FishMMO/Dungeon Lit", InkKeyword = "_DUNGEON_INK", TogetherName = "Together", SignsName = "Signs";

		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor"), Smoothness = Shader.PropertyToID("_Smoothness"), Bump = Shader.PropertyToID("_BumpScale"),
			Tiling = Shader.PropertyToID("_DungeonTiling"), Ink = Shader.PropertyToID("_DungeonInk"), WorldUv = Shader.PropertyToID("_WorldUv"), Snow = Shader.PropertyToID("_DungeonSnow"), Wet = Shader.PropertyToID("_DungeonWet"),
			Pulse = Shader.PropertyToID("_DungeonPulse");

		/// <summary>The surfaces every kit has a material for.</summary>
		private static readonly DungeonSurface[] Stone =
		{
			DungeonSurface.Floor, DungeonSurface.Steps, DungeonSurface.Wall, DungeonSurface.Trim, DungeonSurface.Ceiling, DungeonSurface.Wood, DungeonSurface.Iron, DungeonSurface.Rubble, DungeonSurface.Rock, DungeonSurface.Water,
		};

		/// <summary>The materials the structure kit's furniture wears, in the order of their surfaces: append, never move.</summary>
		private static readonly string[] Cloth =
		{
			"Timber", "Iron", "Canvas", "Dyed", "Monolith", "Fieldstone", "Stone", "Ash", "Earth", "Bone", "Lamplight", "Thatch", "Glass", "Runelight", "Plaster", "Sandstone", "Marble", "Slate", "Log", "Adobe", "Bark", "Flesh", "Cap",
		};

		/// <summary>Those of them that the buildings of a great area are made of.</summary>
		private static readonly string[] Walls = { "Monolith", "Stone", "Sandstone", "Marble", "Slate", "Bark", "Flesh", "Cap" };

		public static string PathOf(KitRecipe recipe) => $"{Folder}/{(string.IsNullOrEmpty(recipe.Textures) ? "Any" : WorldEditorAssets.Sanitize(recipe.Textures))}/{recipe.Id}.asset";

		private static string BasePath(SpaceForm form) => $"{Folder}/Base {form}.asset";

		/// <summary>The kit a kind of space falls back on: every shape in plain materials.</summary>
		public static DungeonKit BaseOf(SpaceForm form) => AssetDatabase.LoadAssetAtPath<DungeonKit>(BasePath(form));

		/// <summary>Whether a prefab is one of the made ones, and not somebody's own.</summary>
		public static bool IsMade(GameObject prefab)
		{
			string path = prefab != null ? AssetDatabase.GetAssetPath(prefab) : string.Empty;
			return path.StartsWith(KitFiles.Pieces + "/", StringComparison.Ordinal) || path.StartsWith(KitFiles.Furniture + "/", StringComparison.Ordinal);
		}

		/// <summary>The kit at an address, made first when the project knows its recipe. Null when there is neither.</summary>
		public static DungeonKit Ensure(string address, List<string> notes = null)
		{
			DungeonKit kit = DungeonKitLibrary.Kit(address);
			KitRecipe recipe = kit == null ? KitRecipes.Find(address) : null;
			if (recipe != null)
			{
				Build(new[] { recipe }, null, notes);
				kit = AssetDatabase.LoadAssetAtPath<DungeonKit>(PathOf(recipe));
			}
			return kit;
		}

		/// <summary>Whether what a kit is made of is there: its materials and the shapes it shares with the others.</summary>
		public static bool Whole(DungeonKit kit)
		{
			int left = 8;
			for (ModularKit at = kit; at != null && left-- > 0; at = at.Base)
			{
				if (!(at is DungeonKit part))
				{
					continue;
				}
				foreach (DungeonKitSurface surface in part.Surfaces)
				{
					if (surface.Material == null)
					{
						return false;
					}
				}
			}
			return kit.Prefab((int)DungeonRole.Floor, 0) != null && kit.Prefab((int)DungeonRole.Wall, 0) != null;
		}

		/// <summary>Every surface of a recipe with what it is made of, those it leaves out filled in as its kit has them: for whoever builds something to match.</summary>
		internal static List<KitSurface> SurfacesOf(KitRecipe recipe) => Maker.Dressed(recipe);

		/// <summary>Every kit whose looks share the texture sets of those wanted, in the order that tells each look's layer.</summary>
		internal static IEnumerable<KitRecipe> InOrder(IReadOnlyList<KitRecipe> wanted) => Maker.Known(wanted);

		/// <summary>What does not fit about a prefab in a slot of a kit, a plain sentence each; empty when it fits.</summary>
		public static List<string> Fit(DungeonKit kit, DungeonRole role, GameObject prefab)
		{
			var problems = new List<string>();
			if (prefab == null)
			{
				problems.Add("There is no prefab.");
				return problems;
			}
			SpaceForm form = kit != null && kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built;
			KitPiece piece = KitPrefabs.Read(prefab, role, form, material => kit != null ? kit.SurfaceOf(material) : -1, problems);
			if (problems.Count == 0 && role != DungeonRole.Furnishing)
			{
				problems.AddRange(DungeonFit.Check(piece, form));
			}
			return problems;
		}

		/// <summary>
		/// Makes kits, or brings them up to date, with everything they need. Returns how many; fewer than asked for when
		/// <paramref name="progress"/> answered false or a recipe has something wrong with it, which is then in the notes.
		/// </summary>
		public static int Build(IReadOnlyList<KitRecipe> recipes, Func<string, float, bool> progress = null, List<string> notes = null)
		{
			Shader shader = Shader.Find(ShaderName);
			if (shader == null)
			{
				throw new InvalidOperationException($"The shader '{ShaderName}' is missing or does not compile.");
			}
			var wanted = new List<KitRecipe>();
			foreach (KitRecipe recipe in recipes)
			{
				List<string> problems = recipe.Problems();
				notes?.AddRange(problems);
				if (problems.Count == 0)
				{
					wanted.Add(recipe);
				}
			}
			KitLook.Forget();
			var maker = new Maker { Shader = shader, Notes = notes, Progress = progress };
			try
			{
				return maker.Bases() ? maker.Kits(wanted) : 0;
			}
			finally
			{
				// What was finished before a stop need not be made again.
				maker.Files.SaveRecord();
				notes?.AddRange(maker.Files.Problems);
				AssetDatabase.SaveAssets();
				DungeonKitLibrary.Forget();
			}
		}

		/// <summary>The recipes of the kits there are in the project: what has to have its art before a build.</summary>
		internal static List<KitRecipe> Present()
		{
			var present = new List<KitRecipe>();
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				if (File.Exists(PathOf(recipe)))
				{
					present.Add(recipe);
				}
			}
			return present;
		}

		/// <summary>
		/// The names of the kits in the project whose pieces were never made on this machine: they are not committed with the kit.
		/// Making the kits brings them. Cheap enough for a page to ask when it opens.
		/// </summary>
		public static List<string> Missing()
		{
			var missing = new List<string>();
			if (!Directory.Exists(Folder))
			{
				return missing;
			}
			var files = new KitFiles();
			foreach (string path in Directory.EnumerateFiles(Folder, "*.asset", SearchOption.AllDirectories))
			{
				string name = Path.GetFileNameWithoutExtension(path);
				if (!name.StartsWith("Base ", StringComparison.Ordinal) && !files.Knows("kit " + name) && KitRecipes.Find(KitRecipe.AddressOf(name)) != null)
				{
					missing.Add(name);
				}
			}
			missing.Sort(StringComparer.Ordinal);
			return missing;
		}

		private const string AllName = "everything", CountName = "files";

		/// <summary>What all kits come from: the code that shapes and lists them, the art they are cut from, and which there are.</summary>
		private static string Stamp(List<KitRecipe> present)
		{
			var hash = new Hash128();
			const string module = "Assets/FishMMO/Modules/Dungeons/";
			var sources = new List<string> { module + "Editor/DungeonThemes.cs" };
			foreach (string folder in new[] { "Editor/Kit", "Editor/Swap", "Editor/Suites", "Generation/Geometry" })
			{
				sources.AddRange(Directory.GetFiles(module + folder, "*.cs", SearchOption.AllDirectories));
			}
			sources.Sort(StringComparer.Ordinal);
			foreach (string source in sources)
			{
				hash.Append(File.ReadAllText(source));
			}
			hash.Append(ProceduralArtPayload.RecordedFingerprint(out int seed) ?? string.Empty);
			hash.Append(seed);
			foreach (KitRecipe recipe in present)
			{
				hash.Append(recipe.Id);
			}
			hash.Append(DungeonSwaps.Print());
			return hash.ToString();
		}

		private static int FileCount() => Directory.Exists(KitFiles.Root) ? Directory.GetFiles(KitFiles.Root, "*", SearchOption.AllDirectories).Length : 0;

		/// <summary>Whether nothing changed since <see cref="Remember"/>, read from files alone: no asset is loaded.</summary>
		internal static bool UpToDate(List<KitRecipe> present)
		{
			var files = new KitFiles();
			return files.Same(AllName, Stamp(present)) && files.Same(CountName, FileCount().ToString());
		}

		internal static void Remember(List<KitRecipe> present)
		{
			var files = new KitFiles();
			files.Made(AllName, Stamp(present));
			files.Made(CountName, FileCount().ToString());
			files.SaveRecord();
		}

		/// <summary>Materials painted for one purpose, written together when they are not as they were.</summary>
		private sealed class Sheets
		{
			// How they are painted: raise it with Paint.
			public readonly StringBuilder Print = new StringBuilder("1");
			public readonly List<(Material made, string path)> All = new List<(Material, string)>();

			public void Write(KitFiles files, string what)
			{
				string print = Hash128.Compute(Print.ToString()).ToString();
				if (files.Same(what, print) && All.TrueForAll(m => System.IO.File.Exists(m.path)))
				{
					All.ForEach(m => UnityEngine.Object.DestroyImmediate(m.made));
					return;
				}
				All.ForEach(m => files.Add(m.made, m.path));
				files.Made(what, print);
			}
		}

		private static Material Load(string path)
		{
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			return material != null ? material : throw new InvalidOperationException($"{path} could not be written.");
		}

		/// <summary>One run of the builder.</summary>
		private sealed partial class Maker
		{
			public Shader Shader;
			public List<string> Notes;
			public Func<string, float, bool> Progress;
			public KitFiles Files = new KitFiles();
			private Dictionary<KitPiece, GameObject> prefabs;
			private readonly Dictionary<SpaceForm, KitPieces> plain = new Dictionary<SpaceForm, KitPieces>();
			private readonly Dictionary<StructureFinish, KitTextures.Order> finishes = new Dictionary<StructureFinish, KitTextures.Order>();

			private bool Say(string what, float from, float to, float done) => Progress == null || Progress(what, Mathf.Lerp(from, to, done));

			// ── What all kits share ───────────────────────────────────

			private static string PlainPath(string name) => $"{KitFiles.Materials}/{name}.mat";

			private static string SignPath(int sign) => $"{KitFiles.Textures}/{SignsName}/Sign {(sign == DungeonThemes.Seals.Length ? "Way Out" : DungeonThemes.Seals[sign].Name)}.mat";

			public bool Bases()
			{
				var sheets = new Sheets();
				if (!Signs(sheets))
				{
					return false;
				}
				foreach (DungeonSurface surface in Stone)
				{
					Plain(sheets, surface.ToString(), Hue(surface));
				}
				foreach (string cloth in Cloth)
				{
					Plain(sheets, "Furniture " + cloth, KitLook.Of("Structure_" + cloth, null).Tint * 0.7f);
				}
				sheets.Write(Files, "plain materials");
				Files.Flush();
				var surfaces = new List<DungeonKitSurface>();
				foreach (DungeonSurface surface in Stone)
				{
					surfaces.Add(new DungeonKitSurface { Surface = surface, Material = Load(PlainPath(surface.ToString())) });
				}
				for (int i = 0; i < Cloth.Length; i++)
				{
					surfaces.Add(new DungeonKitSurface { Surface = (DungeonSurface)(DungeonKit.FurnitureSurface + i), Material = Load(PlainPath("Furniture " + Cloth[i])) });
				}
				for (int i = 0; i <= DungeonThemes.Seals.Length; i++)
				{
					surfaces.Add(new DungeonKitSurface { Surface = (DungeonSurface)(DungeonKit.SignSurface + (i < DungeonThemes.Seals.Length ? i : DungeonKit.WayOutSign)), Material = Load(SignPath(i)) });
				}
				WorldEditorAssets.EnsureFolder(Folder);
				DungeonKit built = Kit(BasePath(SpaceForm.Built));
				built.Surfaces = surfaces;
				Func<DungeonSurface, int, Material> Wear = PlainWear(surfaces);
				var shelves = new List<KitPiece>();
				foreach (SpaceForm form in KitShelf.Forms)
				{
					shelves.AddRange(KitShelf.Of(form));
				}
				prefabs = KitPrefabs.Write(shelves, KitFiles.Pieces, Files, Wear, (what, done) => Say(what, 0.02f, 0.2f, done));
				if (prefabs == null)
				{
					return false;
				}
				string print = KitFurniture.Print(Cloth);
				if (!Files.Same("furniture", print) || built.Furnishings.Count == 0 || built.Furnishings.Exists(f => f.Prefab == null))
				{
					List<DungeonFurnishing> pieces = KitFurniture.Write(Files, name => Wear(DungeonSurface.Prop, ClothOf(name)), Notes, (what, done) => Say(what, 0.2f, 0.3f, done));
					if (pieces == null)
					{
						return false;
					}
					Merge(built.Furnishings, pieces);
					Files.Made("furniture", print);
				}
				Swaps(built, Wear);
				Carvings(built, Wear);
				DungeonKit below = null;
				foreach (SpaceForm form in KitShelf.Forms)
				{
					DungeonKit kit = form == SpaceForm.Built ? built : Kit(BasePath(form));
					kit.Base = below;
					kit.Forms = new List<SpaceForm> { form };
					kit.About = "The shapes every kit of this kind shares, in plain materials.";
					Slots(kit, plain[form] = KitShelf.Own(new KitRecipe { Id = kit.name, Form = form }), null);
					EditorUtility.SetDirty(kit);
					below = kit;
				}
				AssetDatabase.SaveAssets();
				return true;
			}

			/// <summary>Furnishings in place: the numbers dungeons remember them by stay.</summary>
			private static void Merge(List<DungeonFurnishing> into, List<DungeonFurnishing> made)
			{
				foreach (DungeonFurnishing piece in made)
				{
					int at = into.FindIndex(f => f.Piece == piece.Piece && f.Variant == piece.Variant);
					if (at < 0)
					{
						into.Add(piece);
					}
					else
					{
						if (!string.IsNullOrEmpty(into[at].Instead))
						{
							// Somebody's own stands in its place.
							(piece.Prefab, piece.Size, piece.Instead) = (into[at].Prefab, into[at].Size, into[at].Instead);
						}
						into[at] = piece;
					}
				}
			}

			private static Color Hue(DungeonSurface surface)
			{
				switch (surface)
				{
					case DungeonSurface.Wood: return new Color(0.42f, 0.32f, 0.22f);
					case DungeonSurface.Iron: return new Color(0.28f, 0.28f, 0.3f);
					case DungeonSurface.Trim: return new Color(0.68f, 0.66f, 0.62f);
					case DungeonSurface.Ceiling: return new Color(0.45f, 0.45f, 0.45f);
					case DungeonSurface.Water: return new Color(0.2f, 0.3f, 0.34f);
					default: return new Color(0.58f, 0.57f, 0.55f);
				}
			}

			private void Plain(Sheets sheets, string name, Color colour)
			{
				colour.a = 1f;
				Material material = Sheet(sheets, PlainPath(name));
				material.SetColor(BaseColor, colour);
				material.SetFloat(Smoothness, 0.2f);
				sheets.Print.Append(colour);
			}

			private Material Sheet(Sheets sheets, string path)
			{
				var material = new Material(Shader) { name = Path.GetFileNameWithoutExtension(path) };
				sheets.All.Add((material, path));
				sheets.Print.Append('\n').Append(path);
				return material;
			}

			/// <summary>The colours of the locks and, last, of the ways out.</summary>
			private bool Signs(Sheets sheets)
			{
				KitLook look = KitLook.Of("Structure_Runelight", Notes);
				var order = new KitTextures.Order { Name = SignsName };
				order.Add(look);
				if (!KitTextures.Make(new[] { order }, Files, null))
				{
					return false;
				}
				for (int i = 0; i <= DungeonThemes.Seals.Length; i++)
				{
					bool way = i == DungeonThemes.Seals.Length;
					Color colour = way ? new Color(0.45f, 0.75f, 1f) : DungeonThemes.Seals[i].Colour;
					Material material = Paint(sheets, SignPath(i), order, look, new KitSurface(DungeonSurface.Sign, look.Name));
					material.SetColor(BaseColor, Color.Lerp(colour, Color.white, 0.2f) * 0.8f);
					material.SetColor(Emission, colour * (way ? 1.5f : 2.2f));
					sheets.Print.Append(colour);
				}
				return true;
			}

			private int ClothOf(string material)
			{
				string name = material.StartsWith("Structure_", StringComparison.Ordinal) ? material.Substring(10) : material;
				int at = Array.IndexOf(Cloth, name);
				if (at < 0)
				{
					// A tint of one of them.
					at = Array.IndexOf(Cloth, name.Split('_')[0]);
				}
				if (at < 0)
				{
					Notes?.Add($"Furniture wears '{material}', which the kits do not know; stone is used.");
					at = Array.IndexOf(Cloth, "Stone");
				}
				return at;
			}

			// ── Kits ──────────────────────────────────────────────────

			private static string SetOf(KitRecipe recipe) => WorldEditorAssets.Sanitize(string.IsNullOrEmpty(recipe.Textures) ? recipe.Id : recipe.Textures);

			private static StructureFinish FinishOf(KitRecipe recipe) => Enum.TryParse(recipe.Finish, true, out StructureFinish finish) ? finish : StructureFinish.None;

			public int Kits(List<KitRecipe> wanted)
			{
				// A set holds what all kits that name it show, so making one of them leaves the others right.
				var orders = new List<KitTextures.Order>();
				var bySet = new Dictionary<string, KitTextures.Order>();
				foreach (KitRecipe recipe in wanted)
				{
					string set = SetOf(recipe);
					if (!bySet.ContainsKey(set))
					{
						var order = new KitTextures.Order { Name = set };
						bySet.Add(set, order);
						orders.Add(order);
					}
				}
				foreach (KitRecipe recipe in Known(wanted))
				{
					if (bySet.TryGetValue(SetOf(recipe), out KitTextures.Order order))
					{
						foreach (KitSurface surface in Dressed(recipe))
						{
							order.Add(KitLook.Of(surface.Look, Notes));
						}
					}
				}
				foreach (KitRecipe recipe in wanted)
				{
					StructureFinish finish = FinishOf(recipe);
					if (!finishes.ContainsKey(finish))
					{
						var order = new KitTextures.Order { Name = finish == StructureFinish.None ? "Furniture" : $"Furniture {finish}" };
						foreach (string cloth in Cloth)
						{
							order.Add(ClothLook(cloth, finish));
						}
						finishes.Add(finish, order);
						orders.Add(order);
					}
				}
				if (!KitTextures.Make(orders, Files, (what, done) => Say(what, 0.3f, 0.85f, done)))
				{
					return 0;
				}
				foreach (KeyValuePair<StructureFinish, KitTextures.Order> finish in finishes)
				{
					Furniture(finish.Key, finish.Value);
				}
				foreach (KitRecipe recipe in wanted)
				{
					Dress(recipe, bySet[SetOf(recipe)]);
				}
				// A set that has been cut anew may hold its looks elsewhere: the other kits that are dressed in it follow.
				var asked = new HashSet<string>();
				wanted.ForEach(recipe => asked.Add(recipe.Id));
				foreach (KitRecipe recipe in Known(wanted))
				{
					if (!asked.Contains(recipe.Id) && bySet.TryGetValue(SetOf(recipe), out KitTextures.Order order) && System.IO.File.Exists(WornPath(recipe, TogetherName)))
					{
						Dress(recipe, order);
					}
				}
				if (!Say($"writing the materials of {wanted.Count} kit(s)", 0.85f, 0.95f, 0f))
				{
					return 0;
				}
				Files.Flush();
				var worn = new Dictionary<StructureFinish, List<DungeonKitSurface>>();
				foreach (KeyValuePair<StructureFinish, KitTextures.Order> finish in finishes)
				{
					Material together = Load(ClothPath(finish.Value, TogetherName));
					var list = new List<DungeonKitSurface>();
					for (int i = 0; i < Cloth.Length; i++)
					{
						list.Add(new DungeonKitSurface { Surface = (DungeonSurface)(DungeonKit.FurnitureSurface + i), Material = Load(ClothPath(finish.Value, Cloth[i])), Together = together });
					}
					worn.Add(finish.Key, list);
				}
				int made = 0;
				foreach (KitRecipe recipe in wanted)
				{
					if (!Say($"making {recipe.Title}", 0.95f, 1f, made / (float)wanted.Count))
					{
						break;
					}
					Make(recipe, worn[FinishOf(recipe)]);
					made++;
				}
				return made;
			}

			/// <summary>
			/// Every kit there is, and those wanted that are not among them, always in the same order: a look's layer in its set
			/// is told by it, and the materials of kits made earlier hold that layer.
			/// </summary>
			internal static IEnumerable<KitRecipe> Known(IReadOnlyList<KitRecipe> wanted)
			{
				var asked = new Dictionary<string, KitRecipe>();
				foreach (KitRecipe recipe in wanted)
				{
					asked.TryAdd(recipe.Id, recipe);
				}
				foreach (KitRecipe recipe in KitRecipes.All)
				{
					if (asked.Remove(recipe.Id, out KitRecipe own))
					{
						yield return own;
					}
					else if (recipe.Problems().Count == 0)
					{
						yield return recipe;
					}
				}
				foreach (KitRecipe recipe in wanted)
				{
					if (asked.Remove(recipe.Id))
					{
						yield return recipe;
					}
				}
			}

			/// <summary>Every surface of a recipe: its own, those of the recipe it starts from, and what follows from the rest.</summary>
			internal static List<KitSurface> Dressed(KitRecipe recipe)
			{
				var made = new List<KitSurface>();
				var from = new List<KitRecipe> { recipe };
				for (int i = 0; i < 8 && !string.IsNullOrEmpty(from[from.Count - 1].Base); i++)
				{
					KitRecipe next = KitRecipes.Find(KitRecipe.AddressOf(from[from.Count - 1].Base));
					if (next == null)
					{
						break;
					}
					from.Add(next);
				}
				foreach (DungeonSurface surface in Stone)
				{
					KitSurface own = Of(surface, 1f);
					string given = DungeonSwaps.KitBody(recipe.Id, surface);
					// Pictures somebody chose for this kit alone are shown as they are.
					made.Add(DungeonSwaps.PictureOf(given) != null ? new KitSurface(surface, given) : own);
				}
				return made;

				KitSurface Of(DungeonSurface surface, float shade)
				{
					foreach (KitRecipe at in from)
					{
						foreach (KitSurface own in at.Surfaces)
						{
							if (own.Surface == surface && !string.IsNullOrEmpty(own.Look))
							{
								return Shaded(own, shade);
							}
						}
					}
					switch (surface)
					{
						case DungeonSurface.Wood: return new KitSurface(surface, "Structure_Timber", new Color(0.6f, 0.52f, 0.45f));
						case DungeonSurface.Iron: return new KitSurface(surface, "Structure_Iron", new Color(0.5f, 0.5f, 0.52f));
						case DungeonSurface.Steps: return Named(surface, Of(DungeonSurface.Floor, shade * 0.9f));
						case DungeonSurface.Floor: return new KitSurface(surface, "Structure_Stone", new Color(shade, shade, shade));
						case DungeonSurface.Wall: return Named(surface, Of(DungeonSurface.Floor, shade));
						case DungeonSurface.Ceiling: return Named(surface, Of(DungeonSurface.Wall, shade * 0.7f));
						case DungeonSurface.Rock: return Named(surface, Of(DungeonSurface.Rubble, shade));
						case DungeonSurface.Water: return Deep(Of(DungeonSurface.Floor, shade));
						default: return Named(surface, Of(DungeonSurface.Wall, shade));
					}
				}
			}

			/// <summary>Still water a hand deep: the floor under it, darker and bluer, in broad soft patches.</summary>
			private static KitSurface Deep(KitSurface floor)
			{
				floor.Surface = DungeonSurface.Water;
				floor.Tint = new Color(floor.Tint.r * 0.42f, floor.Tint.g * 0.56f, floor.Tint.b * 0.62f, 1f);
				return floor;
			}

			private static KitSurface Named(DungeonSurface surface, KitSurface like)
			{
				like.Surface = surface;
				return like;
			}

			private static KitSurface Shaded(KitSurface surface, float shade)
			{
				surface.Tint = new Color(surface.Tint.r * shade, surface.Tint.g * shade, surface.Tint.b * shade, 1f);
				return surface;
			}

			private KitLook ClothLook(string cloth, StructureFinish finish)
			{
				if (finish is StructureFinish.Charred or StructureFinish.Algae && Array.IndexOf(Walls, cloth) >= 0)
				{
					// Whole buildings are made of these: soot from floor to spire is no soot. Theirs is laid on by the shader.
					finish = StructureFinish.None;
				}
				string look = $"Structure_{cloth}_{finish}";
				return finish != StructureFinish.None && System.IO.File.Exists(KitLook.PathOf(look)) ? KitLook.Of(look, Notes) : KitLook.Of("Structure_" + cloth, Notes);
			}

			private static string ClothPath(KitTextures.Order order, string cloth) => $"{KitFiles.Textures}/{order.Name}/{order.Name} {cloth}.mat";

			private static string WornPath(KitRecipe recipe, string surface) => $"{KitFiles.Textures}/{SetOf(recipe)}/{recipe.Id} {surface}.mat";

			/// <summary>The furniture's materials in one finish, and the one that draws them all.</summary>
			private void Furniture(StructureFinish finish, KitTextures.Order order)
			{
				var sheets = new Sheets();
				Paint(sheets, ClothPath(order, TogetherName), order, order.Looks[0], new KitSurface(DungeonSurface.Prop, order.Looks[0].Name), together: true);
				foreach (string cloth in Cloth)
				{
					KitLook look = ClothLook(cloth, finish);
					Paint(sheets, ClothPath(order, cloth), order, look, new KitSurface(DungeonSurface.Prop, look.Name));
				}
				sheets.Write(Files, "materials " + order.Name);
			}

			/// <summary>A kit's own materials.</summary>
			private void Dress(KitRecipe recipe, KitTextures.Order order)
			{
				var sheets = new Sheets();
				float snow = recipe.Form != SpaceForm.Built && recipe.Dressing.Contains(KitDressings.SnowDrift) ? 0.55f : 0f;
				float wet = Mathf.Clamp01(recipe.Air.Drips * 0.6f + (FinishOf(recipe) == StructureFinish.Algae ? 0.2f : 0f));
				foreach (KitSurface surface in Dressed(recipe))
				{
					Material material = Paint(sheets, WornPath(recipe, surface.Surface.ToString()), order, KitLook.Of(surface.Look, null), surface, snow, wet);
					// The rock outside is one mesh made for each dungeon, painted by where it lies; water runs on from cell to cell.
					material.SetFloat(WorldUv, surface.Surface is DungeonSurface.Rock or DungeonSurface.Water ? 1f : 0f);
					if (surface.Surface == DungeonSurface.Water)
					{
						// Wet through and all but flat, so it mirrors the fires. The faintest glow keeps it out of the one draw
						// of all the stone, whose wetness is the kit's.
						material.SetFloat(Wet, 1f);
						material.SetFloat(Snow, 0f);
						material.SetFloat(Smoothness, 0.94f);
						material.SetFloat(Bump, 0.12f);
						if (material.GetColor(Emission).maxColorComponent < 0.002f)
						{
							material.SetColor(Emission, new Color(0.002f, 0.003f, 0.0035f));
						}
						sheets.Print.Append(" still water 1");
					}
				}
				Paint(sheets, WornPath(recipe, TogetherName), order, order.Looks[0], new KitSurface(DungeonSurface.Wall, order.Looks[0].Name), snow, wet, true);
				sheets.Write(Files, "kit " + recipe.Id);
			}

			private void Make(KitRecipe recipe, List<DungeonKitSurface> furniture)
			{
				string path = PathOf(recipe);
				WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
				DungeonKit kit = Kit(path);
				var surfaces = new List<DungeonKitSurface>();
				foreach (DungeonSurface surface in Stone)
				{
					surfaces.Add(new DungeonKitSurface { Surface = surface, Material = Load(WornPath(recipe, surface.ToString())) });
				}
				surfaces.AddRange(furniture);
				DungeonKit from = string.IsNullOrEmpty(recipe.Base) ? null : AssetDatabase.LoadAssetAtPath<DungeonKit>(PathOf(KitRecipes.Find(KitRecipe.AddressOf(recipe.Base)) ?? recipe));
				kit.Base = from != null && from != kit ? from : BaseOf(recipe.Form);
				kit.About = recipe.About;
				kit.Forms = new List<SpaceForm> { recipe.Form };
				kit.Uses = new List<string>(recipe.Uses);
				kit.Races = new List<string>(recipe.Races);
				kit.Lands = new List<string>(recipe.Lands);
				kit.Fire = recipe.Fire;
				kit.Air = recipe.Air;
				kit.Sculpt = KitSculpts.Of(recipe);
				kit.Shared = Load(WornPath(recipe, TogetherName));
				kit.Surfaces = surfaces;
				Slots(kit, KitShelf.Own(recipe), plain[recipe.Form]);
				EditorUtility.SetDirty(kit);
			}

			private static DungeonKit Kit(string path)
			{
				var kit = AssetDatabase.LoadAssetAtPath<DungeonKit>(path);
				if (kit == null)
				{
					kit = ScriptableObject.CreateInstance<DungeonKit>();
					AssetDatabase.CreateAsset(kit, path);
				}
				return kit;
			}

			/// <summary>
			/// Puts pieces in a kit's slots. A slot whose pieces are those of the kit below is left to it. What was put in or
			/// weighed by hand stays, and nothing ever changes its place in the list.
			/// </summary>
			private void Slots(DungeonKit kit, KitPieces pieces, KitPieces below)
			{
				for (int r = 0; r < (int)DungeonRole.Count; r++)
				{
					var role = (DungeonRole)r;
					IReadOnlyList<KitPiece> own = pieces.Of(role);
					DungeonKitSlot slot = kit.Slot(role);
					if (slot == null)
					{
						if (own.Count == 0 || Same(role, pieces, below))
						{
							continue;
						}
						kit.Slots.Add(slot = new DungeonKitSlot { Role = role });
					}
					var kept = new HashSet<DungeonKitPiece>();
					for (int i = 0; i < own.Count; i++)
					{
						GameObject prefab = prefabs[own[i]];
						float weight = pieces.Weight(role, i);
						string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
						// The line it is in, or the one somebody put their own in instead of it.
						DungeonKitPiece entry = slot.Pieces.Find(p => p.Prefab == prefab) ?? slot.Pieces.Find(p => p.Instead == guid);
						if (entry == null)
						{
							slot.Pieces.Add(entry = new DungeonKitPiece { Prefab = prefab, Weight = weight, Made = weight, Flat = own[i].Flat });
						}
						else if (entry.Made >= 0f)
						{
							entry.Weight = Mathf.Approximately(entry.Weight, entry.Made) ? weight : entry.Weight;
							entry.Made = weight;
							entry.Flat = own[i].Flat;
						}
						kept.Add(entry);
					}
					foreach (DungeonKitPiece entry in slot.Pieces)
					{
						if (!kept.Contains(entry) && entry.Made >= 0f && IsMade(entry.Prefab))
						{
							// No longer asked for: it stays in its place, for the dungeons that have it, and is not picked again.
							entry.Weight = Mathf.Approximately(entry.Weight, entry.Made) ? 0f : entry.Weight;
							entry.Made = 0f;
						}
					}
				}
			}

			private static bool Same(DungeonRole role, KitPieces a, KitPieces b)
			{
				if (b == null || a.Of(role).Count != b.Of(role).Count)
				{
					return false;
				}
				for (int i = 0; i < a.Of(role).Count; i++)
				{
					if (a.Of(role)[i] != b.Of(role)[i] || !Mathf.Approximately(a.Weight(role, i), b.Weight(role, i)))
					{
						return false;
					}
				}
				return true;
			}

			/// <summary>
			/// The least a surface throws back of the light on it, taken over all of it: as much as charcoal. A palette colours art that
			/// has a colour of its own, so a dark tint on dark wood came out ten times blacker, and its rooms were black by any light.
			/// </summary>
			private const float Blackest = 0.05f;

			/// <summary>
			/// A surface's tint, raised where its picture would come out blacker than anything is. Raised as it is, brown on brown comes
			/// out orange; so it goes half the way from the picture's colour to the palette's.
			/// </summary>
			private static Color Seen(Color tint, Color picture)
			{
				Color light = tint.linear;
				float shown = light.r * picture.r * 0.2126f + light.g * picture.g * 0.7152f + light.b * picture.b * 0.0722f;
				if (shown >= Blackest)
				{
					return tint;
				}
				var raised = new Color(light.r / Mathf.Sqrt(Mathf.Max(picture.r, 1e-3f)), light.g / Mathf.Sqrt(Mathf.Max(picture.g, 1e-3f)), light.b / Mathf.Sqrt(Mathf.Max(picture.b, 1e-3f)));
				shown = raised.r * picture.r * 0.2126f + raised.g * picture.g * 0.7152f + raised.b * picture.b * 0.0722f;
				// No tint is more than white: art that is black by itself is shown as it is.
				raised *= Mathf.Min(Blackest / Mathf.Max(shown, 1e-5f), 1f / Mathf.Max(raised.maxColorComponent, 1e-5f));
				raised = raised.gamma;
				raised.a = tint.a;
				return raised;
			}

			/// <summary>The nearest number of pictures a metre that comes out whole over a cell.</summary>
			private static float Whole(float tiling) => Mathf.Max(1f, Mathf.Round(tiling * DungeonPlan.CellSize)) / DungeonPlan.CellSize;

			private Material Paint(Sheets sheets, string path, KitTextures.Order order, KitLook look, KitSurface surface, float snow = 0f, float wet = 0f, bool together = false)
			{
				Material material = Sheet(sheets, path);
				int layer = order.Layer(look);
				material.EnableKeyword(ProceduralArtLookArrays.Keyword);
				material.SetTexture(ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.Kind.Colour), order.Set.Colour);
				material.SetTexture(ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.Kind.Normal), order.Set.Normal);
				material.SetTexture(ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.Kind.Mask), order.Set.Mask);
				material.SetVector(ProceduralArtLookArrays.SlicesProperty, new Vector4(layer, layer, layer, layer));
				bool glows = look.Glows && !together;
				material.SetFloat(ProceduralArtLookArrays.EmissionSliceProperty, glows ? order.GlowLayer(look) : -1f);
				material.SetColor(Emission, glows ? look.Emission : Color.black);
				Color tint = together ? Color.white : Seen(look.Tint * surface.Tint, order.Mean(look));
				material.SetColor(BaseColor, tint);
				Vector2 tiling = surface.Metres > 0f ? Vector2.one / surface.Metres : look.Tiling;
				if (surface.Surface is DungeonSurface.Floor or DungeonSurface.Ceiling)
				{
					// The picture ends with the cell, so a floor's stones run on into the next one's.
					tiling = new Vector2(Whole(tiling.x), Whole(tiling.y));
				}
				material.SetVector(Tiling, new Vector4(tiling.x, tiling.y, 0f, 0f));
				material.SetFloat(Smoothness, Mathf.Clamp01(look.Smoothness * (surface.Shine > 0f ? surface.Shine : 1f)));
				material.SetFloat(Bump, look.Bump);
				material.SetFloat(Snow, snow);
				material.SetFloat(Wet, wet);
				material.SetFloat(Pulse, glows && look.Name.Contains("Magma") ? 1f : 0f);
				material.SetFloat(Ink, together ? 1f : 0f);
				if (together)
				{
					material.EnableKeyword(InkKeyword);
				}
				sheets.Print.Append(' ').Append(layer).Append(' ').Append(glows ? order.GlowLayer(look) : -1).Append(' ').Append(tint).Append(look.Emission).Append(tiling.x.ToString("R")).Append(' ')
					.Append(tiling.y.ToString("R")).Append(' ').Append(look.Smoothness).Append(' ').Append(surface.Shine).Append(' ').Append(look.Bump).Append(' ').Append(snow).Append(' ').Append(wet);
				return material;
			}
		}

		// ── Addressables ──────────────────────────────────────────────

		/// <summary>
		/// Lists the kits a random dungeon uses in Addressables, each to be loaded by itself. What they are made of is not listed:
		/// it goes with the kit that shows it, or by itself where several do, as all generated art does. A dungeon with a scene of
		/// its own needs none of this: its kits come with the scene.
		/// </summary>
		public static int Register(IEnumerable<DungeonKit> kits)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				return 0;
			}
			AddressableAssetGroup group = settings.FindGroup(GroupName) ?? settings.CreateGroup(GroupName, false, false, false, null, settings.DefaultGroup.Schemas.ConvertAll(schema => schema.GetType()).ToArray());
			BundledAssetGroupSchema bundled = group.GetSchema<BundledAssetGroupSchema>();
			if (bundled != null && bundled.BundleMode != BundledAssetGroupSchema.BundlePackingMode.PackSeparately)
			{
				bundled.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
				EditorUtility.SetDirty(bundled);
			}
			int listed = 0;
			foreach (DungeonKit kit in kits)
			{
				string path = kit != null ? AssetDatabase.GetAssetPath(kit) : string.Empty, guid = AssetDatabase.AssetPathToGUID(path), address = KitRecipe.AddressOf(Path.GetFileNameWithoutExtension(path));
				if (string.IsNullOrEmpty(guid))
				{
					continue;
				}
				AddressableAssetEntry entry = settings.FindAssetEntry(guid);
				if (entry != null && entry.parentGroup == group && entry.address == address)
				{
					continue;
				}
				entry = settings.CreateOrMoveEntry(guid, group, false, false);
				entry?.SetAddress(address, false);
				listed++;
			}
			if (listed > 0)
			{
				settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
			}
			return listed;
		}
	}
}
#endif
