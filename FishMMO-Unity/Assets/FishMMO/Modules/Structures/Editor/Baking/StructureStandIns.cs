using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;
using StructureMark = FishMMO.Shared.Structures.StructureMark;
using KitDoor = FishMMO.Shared.WorldDesign.StructureDoor;
using KitPart = FishMMO.Shared.WorldDesign.StructurePiece;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Lets the module's structures stand where the points of interest lay their older pieces: a source of pieces above the
	/// older kit's (<see cref="StructureKitPieceSource"/>) and below every hand-made one.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Off, unless somebody turns it on</b> (<see cref="On"/>), and off again when the editor is closed: a scene cut with it
	/// has other art than one cut without.
	/// </para>
	/// <para>
	/// Which type stands in for which piece is said by the types themselves (<see cref="StructureType.Replaces"/>). A piece is
	/// left as it is when the site takes more from it than a structure can give (<see cref="Hindrance"/>). Doors, rooms, fires
	/// and lamps it gives (<see cref="TryFittings"/>); what turns and what other pieces are joined to it does not.
	/// </para>
	/// </remarks>
	public sealed partial class StructureStandIns : IStructurePieceRequestSource, IStructureFittingsSource
	{
		/// <summary>Above the older kit; a hand-made piece still wins.</summary>
		public const int StandInPriority = StructureKitPieceSource.KitPriority + 100;

		/// <summary>How many different ones of a type a world gets in one style. Each is a prefab with meshes of its own.</summary>
		public const int Looks = 3;

		/// <summary>How much more ground than the older piece it may take, each way. A site is laid out for the older sizes.</summary>
		public const float Roomier = 1.35f;

		public const string Folder = ProceduralArtCatalogue.Root + "/StructureStandIns";

		public static readonly StructureStandIns Instance = new StructureStandIns();

		private const string OnKey = "FishMMO.Structures.StandIns";

		private static Dictionary<string, List<StructureType>> byPiece;
		private static readonly Dictionary<string, string> hindrances = new Dictionary<string, string>();
		private readonly Dictionary<(string, int, string), Bounds> sizes = new Dictionary<(string, int, string), Bounds>();
		private readonly Dictionary<string, BiomeBuildingsOf> biomes = new Dictionary<string, BiomeBuildingsOf>();
		private readonly HashSet<string> failed = new HashSet<string>();
		private readonly Dictionary<string, GameObject> ready = new Dictionary<string, GameObject>();

		private StructureStandIns()
		{
		}

		[InitializeOnLoadMethod]
		private static void Restore()
		{
			if (On) PointOfInterestPieces.Register(Instance);
		}

		/// <summary>Whether sites are laid with the module's structures from now on, until the editor is closed.</summary>
		public static bool On
		{
			get => SessionState.GetBool(OnKey, false);
			set
			{
				SessionState.SetBool(OnKey, value);
				if (value) PointOfInterestPieces.Register(Instance);
				else PointOfInterestPieces.Unregister(Instance);
				Instance.failed.Clear();
				Instance.ready.Clear();
				Instance.laid.Clear();
				Instance.biomes.Clear();
			}
		}

		public int Priority => StandInPriority;

		// ── What stands in for what ──

		/// <summary>The types that name an older piece as the one they stand in for, in the registry's order.</summary>
		public static IReadOnlyList<StructureType> TypesFor(string piece)
		{
			if (byPiece == null)
			{
				var read = new Dictionary<string, List<StructureType>>(StringComparer.Ordinal);
				foreach (StructureType type in StructureTypes.All)
				{
					foreach (string id in type.Replaces)
					{
						if (!read.TryGetValue(id, out List<StructureType> types)) read.Add(id, types = new List<StructureType>());
						types.Add(type);
					}
				}
				byPiece = read;
			}
			return byPiece.TryGetValue(piece ?? "", out List<StructureType> found) ? found : (IReadOnlyList<StructureType>)Array.Empty<StructureType>();
		}

		/// <summary>Why a piece keeps its older art, in a few words; null when a structure may stand in for it.</summary>
		public static string Hindrance(KitPart piece)
		{
			if (hindrances.TryGetValue(piece.Id, out string known)) return known;
			return hindrances[piece.Id] = Read(piece);
		}

		private static string Read(KitPart piece)
		{
			if (TypesFor(piece.Id).Count == 0) return "no type";
			if (piece.HasTag("linear") || piece.HasTag("boardwalk") || piece.HasTag("crossing") || piece.HasTag("dungeon")) return "laid by code";
			if (piece.ModuleLength > 0f) return "laid end to end";
			if (piece.Anchor == StructureAnchor.Roof) return "hangs";
			if (piece.Anchor == StructureAnchor.Deck) return "a deck";
			if (piece.WaterFront) return "on the bank";
			for (int variant = 0; variant < piece.Variants; variant++)
			{
				if (StructurePieces.RotorsOf(piece, variant).Count > 0) return "turns";
				if (StructurePieces.MarksOf(piece, variant).Count > 0) return "joints";
				// A gate that lifts or a bridge that lowers is no leaf on hinges, and ours open like that or not at all.
				foreach (KitDoor door in StructurePieces.DoorsOf(piece, variant))
				{
					if (door.Motion != StructureDoorMotion.Swing) return "a gate that lifts";
				}
				if (StructurePieces.TryCrystalSocket(piece, variant, out _, out _)) return "a crystal";
			}
			return null;
		}

		// ── What a site asks ──

		public GameObject Resolve(string tag, string style, int seed) => Resolve(new PointOfInterestPieceRequest(tag, style, seed));

		public GameObject Resolve(in PointOfInterestPieceRequest request)
		{
			if (!Choose(request, out StructureSpec spec, out _, out KitPart stoodFor)) return null;
			string name = NameOf(spec);
			if (failed.Contains(name)) return null;
			if (ready.TryGetValue(name, out GameObject known) && known != null) return known;
			try
			{
				GameObject made = ready[name] = Prefab(spec, name);
				laid[made] = new Laid { Spec = spec, Piece = stoodFor };
				return made;
			}
			catch (Exception problem) when (!(problem is OutOfMemoryException))
			{
				// The older piece stands there instead; the site is not lost over it.
				failed.Add(name);
				Debug.LogWarning($"Structures: {name} could not stand in, so the older piece is laid. {problem}");
				return null;
			}
		}

		public bool TryMeasure(in PointOfInterestPieceRequest request, out PointOfInterestPieceMetrics metrics)
		{
			metrics = default;
			if (!Choose(request, out _, out Bounds size, out _)) return false;
			metrics = new PointOfInterestPieceMetrics { Footprint = new Vector2(size.size.x, size.size.z), Depth = Mathf.Max(0f, -size.min.y), Height = size.max.y };
			return true;
		}

		/// <summary>The building a request is answered with. The same request always gives the same one, before any art is made.</summary>
		private bool Choose(in PointOfInterestPieceRequest request, out StructureSpec spec, out Bounds size, out KitPart piece)
		{
			spec = null;
			size = default;
			piece = null;
			// Burnt and drowned pieces have textures of their own; ours have none.
			if (!On || request.Finish == StructureFinish.Charred || request.Finish == StructureFinish.Algae) return false;
			piece = StructureKitPieceSource.PieceFor(request.Tag, request.Style, request.Seed, request.Decay);
			if (piece == null || Hindrance(piece) != null) return false;
			if (request.AllowLocal && AssetDatabase.LoadAssetAtPath<GameObject>(WorldDesign.StructureKit.LocalPrefabPath(piece.Id, StructureKitPieceSource.VariantFor(piece, request.Tag, request.Seed))) != null) return false;

			BiomeBuildingsOf lands = LandsOf(request.Palette);
			var types = new List<StructureType>();
			foreach (StructureType type in TypesFor(piece.Id))
			{
				if (lands.Biome == null || BiomeBuildings.Suits(lands.Biome, StructureRoles.LandsOf(type))) types.Add(type);
			}
			if (types.Count == 0) types.AddRange(TypesFor(piece.Id));
			uint roll = StructureRandom.Mix((uint)request.Seed ^ 0x51ED270Bu);
			int first = (int)(roll % (uint)types.Count), look = (int)(roll / 97u % Looks);
			for (int i = 0; i < types.Count; i++)
			{
				var asked = new StructureSpec { Type = types[(first + i) % types.Count].Id, Seed = look + 1, Style = lands.Style };
				asked.Lot = StructureTypes.Find(asked.Type).Lot;
				Bounds takes = SizeOf(asked);
				if (takes.size.x > piece.Footprint.x * Roomier + 0.5f || takes.size.z > piece.Footprint.y * Roomier + 0.5f) continue;
				spec = asked;
				size = takes;
				return true;
			}
			return false;
		}

		/// <summary>The biome a site's palette belongs to and the style it builds in.</summary>
		private struct BiomeBuildingsOf
		{
			public BiomeTemplate Biome;
			public string Style;
		}

		/// <summary>A site hands over its biome's own palette and not the biome, so the palette says which one it is.</summary>
		private BiomeBuildingsOf LandsOf(BiomeStructurePalette palette)
		{
			if (palette == null) return default;
			foreach (BiomeBuildingsOf known in biomes.Values)
			{
				if (known.Biome != null) continue;
				// Another scene was opened, and the editor let go of them.
				biomes.Clear();
				break;
			}
			if (biomes.Count == 0)
			{
				foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(BiomeTemplate)))
				{
					var biome = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(AssetDatabase.GUIDToAssetPath(guid));
					// One style for a biome: with one of its own for every piece no two would share a mesh.
					if (biome != null) biomes[guid] = new BiomeBuildingsOf { Biome = biome, Style = BiomeBuildings.StyleFor(biome, 0, id => StructureStyles.Find(id) != null) };
				}
			}
			foreach (BiomeBuildingsOf known in biomes.Values)
			{
				if (known.Biome != null && ReferenceEquals(known.Biome.StructurePalette, palette)) return known;
			}
			return default;
		}

		private Bounds SizeOf(StructureSpec spec)
		{
			var key = (spec.Type, spec.Seed, spec.Style ?? "");
			if (!sizes.TryGetValue(key, out Bounds size)) sizes.Add(key, size = Centred(StructureLayout.Measure(StructureGenerator.Make(spec), StructureGenerator.Builtin)));
			return size;
		}

		/// <summary>The older pieces have the middle of their ground at the origin.</summary>
		private static Bounds Centred(Bounds size) => new Bounds(new Vector3(0f, size.center.y, 0f), size.size);

		private static string NameOf(StructureSpec spec) => $"{spec.Type.Replace('.', ' ')} {(string.IsNullOrEmpty(spec.Style) ? "own" : spec.Style)} {spec.Seed}";

		// ── The prefab ──

		/// <summary>
		/// A structure as one prefab of joined meshes in the older pieces' pose: sites draw their pieces by the thousand from the
		/// meshes of a prefab, and a <see cref="StructureBuilding"/> has none until it stands. What moves stands still, but for the doors:
		/// the site hangs its own.
		/// </summary>
		private static GameObject Prefab(StructureSpec spec, string name)
		{
			string path = $"{Folder}/{name}.prefab";
			// The kits first: making them writes the same record.
			StructureKitSet kits = KitGenerator.Ensure();
			var files = new StructureFiles();
			string print = KitGenerator.Stamp();
			var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			if (made != null && files.Same("stand-in " + name, print)) return made;

			var models = new KitModels(kits);
			StructureBuilt built = StructureGenerator.Make(spec, kits, models.Model);
			Turn(built);
			Bounds size = StructureLayout.Measure(built, models.Model);
			built.Moving.Clear();
			StructureLayout layout = StructureLayout.Of(built, kits, new Vector3(size.center.x, 0f, size.center.z), models.Model);
			var shape = new ModularShape(layout);
			var problems = new List<string>();
			try
			{
				shape.BuildSolid();
				for (IEnumerator<int> work = shape.BuildLook(); work.MoveNext();) { }
				Dictionary<string, Mesh> meshes = SaveMeshes(shape, $"{Folder}/Meshes/{name}.asset", files);
				GameObject root = Root(name, shape, layout, meshes, files, print, problems);
				try
				{
					WorldEditorAssets.EnsureFolder(Folder);
					made = ProceduralArtPayload.SavePrefab(root, path, problems);
				}
				finally
				{
					Object.DestroyImmediate(root);
				}
			}
			finally
			{
				shape.Release();
				Object.DestroyImmediate(layout);
				ModularPrefab.Forget();
			}
			problems.AddRange(files.Problems);
			if (made == null || problems.Count > 0) throw new InvalidOperationException(string.Join(" ", problems));
			files.Made("stand-in " + name, print);
			files.SaveRecord();
			return made;
		}

		/// <summary>Ours look towards +z, the older pieces towards −z; and what would move is laid with the rest, but for the doors.</summary>
		private static void Turn(StructureBuilt built)
		{
			for (int i = built.Moving.Count - 1; i >= 0; i--)
			{
				if (built.Moving[i].Kind == MotionKind.Door) continue;
				built.Pieces.Add(built.Moving[i].Piece);
				built.Moving.RemoveAt(i);
			}
			for (int i = 0; i < built.Pieces.Count; i++) built.Pieces[i] = About(built.Pieces[i]);
			for (int i = 0; i < built.Moving.Count; i++)
			{
				MovingPiece door = built.Moving[i];
				door.Piece = About(door.Piece);
				built.Moving[i] = door;
			}
			// The lamps are where they were made: they turn with the rest.
			for (int i = 0; i < built.Marks.Count; i++) built.Marks[i] = About(built.Marks[i]);
			for (int i = 0; i < built.Closed.Count; i++) built.Closed[i] = About(built.Closed[i]);
		}

		private static Vector3 About(Vector3 at) => new Vector3(-at.x, at.y, -at.z);

		private static StructurePiece About(StructurePiece piece)
		{
			piece.Position = About(piece.Position);
			piece.Yaw += 180f;
			return piece;
		}

		private static StructureMark About(StructureMark mark) => new StructureMark(mark.Kind, About(mark.Position), mark.Size, mark.Colour);

		private static Dictionary<string, Mesh> SaveMeshes(ModularShape shape, string path, StructureFiles files)
		{
			files.Stage(new[] { path }, (_, at) =>
			{
				var holder = ScriptableObject.CreateInstance<StructureMeshes>();
				AssetDatabase.CreateAsset(holder, at);
				foreach (ModularShape.Drawn drawn in shape.Meshes) Add(drawn.Mesh, LookName(drawn));
				for (int i = 0; i < shape.Shells.Count; i++) Add(shape.Shells[i], $"Shell {i}");
				EditorUtility.SetDirty(holder);
				AssetDatabase.SaveAssetIfDirty(holder);

				void Add(Mesh mesh, string called)
				{
					// The shape keeps its own and throws it away.
					Mesh copy = Object.Instantiate(mesh);
					copy.name = called;
					copy.hideFlags = HideFlags.None;
					AssetDatabase.AddObjectToAsset(copy, holder);
				}
			}, guid => ProceduralArtPayload.MetaText(guid, KitGenerator.MeshesFileId), null, false);
			var saved = new Dictionary<string, Mesh>();
			foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
			{
				if (asset is Mesh mesh) saved[mesh.name] = mesh;
			}
			return saved;
		}

		private static string LookName(ModularShape.Drawn drawn) => $"Look {drawn.Group} {drawn.Level}";

		private static GameObject Root(string name, ModularShape shape, StructureLayout layout, Dictionary<string, Mesh> meshes, StructureFiles files, string print, List<string> problems)
		{
			var root = new GameObject(name);
			var groups = new SortedDictionary<int, List<Renderer>[]>();
			foreach (ModularShape.Drawn drawn in shape.Meshes)
			{
				var host = new GameObject(LookName(drawn));
				host.transform.SetParent(root.transform, false);
				host.AddComponent<MeshFilter>().sharedMesh = meshes[LookName(drawn)];
				var renderer = host.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = Array.ConvertAll(drawn.Materials, material => Kept(material, files, print, problems));
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				if (!groups.TryGetValue(drawn.Group, out List<Renderer>[] levels)) groups.Add(drawn.Group, levels = new List<Renderer>[shape.LevelCount]);
				(levels[drawn.Level] ?? (levels[drawn.Level] = new List<Renderer>())).Add(renderer);
			}
			float[] heights = layout.LevelHeights;
			foreach (KeyValuePair<int, List<Renderer>[]> group in groups)
			{
				var lods = new LOD[shape.LevelCount];
				for (int i = 0; i < lods.Length; i++) lods[i] = new LOD(heights[i], group.Value[i]?.ToArray() ?? Array.Empty<Renderer>());
				var host = new GameObject($"Levels {group.Key}");
				host.transform.SetParent(root.transform, false);
				var graded = host.AddComponent<LODGroup>();
				graded.SetLODs(lods);
				graded.RecalculateBounds();
			}
			var solid = new GameObject("Solid");
			solid.transform.SetParent(root.transform, false);
			foreach (ModularShape.Block block in shape.Blocks)
			{
				var box = solid.AddComponent<BoxCollider>();
				box.center = (block.Low + block.High) * 0.5f;
				box.size = block.High - block.Low;
			}
			for (int i = 0; i < shape.Slopes.Count; i++)
			{
				ModularShape.Slope slope = shape.Slopes[i];
				var ramp = new GameObject($"Ramp {i}");
				ramp.transform.SetParent(solid.transform, false);
				ramp.transform.localPosition = slope.Centre;
				ramp.transform.localRotation = slope.Turn;
				ramp.AddComponent<BoxCollider>().size = slope.Size;
			}
			for (int i = 0; i < shape.Shells.Count; i++) solid.AddComponent<MeshCollider>().sharedMesh = meshes[$"Shell {i}"];
			return root;
		}

		/// <summary>A material a prefab may name: the colours a building wears are made at run time and are in no file, so each is saved once.</summary>
		private static Material Kept(Material material, StructureFiles files, string print, List<string> problems)
		{
			if (material == null || AssetDatabase.Contains(material)) return material;
			int moss = Shader.PropertyToID("_FishMoss");
			// By numbers: a name in letters stops at white, and some colours are brighter.
			Color tint = material.color;
			string look = $"{Mathf.RoundToInt(tint.r * 100f)} {Mathf.RoundToInt(tint.g * 100f)} {Mathf.RoundToInt(tint.b * 100f)} {(material.HasProperty(moss) ? Mathf.RoundToInt(material.GetFloat(moss) * 100f) : 0)}";
			string path = $"{Folder}/Materials/{StructureAssets.FileName(material.name)} {look}.mat", record = $"stand-in material {material.name} {look}";
			var kept = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (kept != null && files.Same(record, print))
			{
				if (!kept.enableInstancing)
				{
					// Saved before props needed it: the client would not draw what wears it.
					kept.enableInstancing = true;
					EditorUtility.SetDirty(kept);
					AssetDatabase.SaveAssetIfDirty(kept);
				}
				return kept;
			}
			WorldEditorAssets.EnsureFolder($"{Folder}/Materials");
			var copy = new Material(material) { hideFlags = HideFlags.None, enableInstancing = true };
			if (copy.GetTexture("_BaseMap") is Texture2D picture && !AssetDatabase.Contains(picture))
			{
				Texture2D saved = Object.Instantiate(picture);
				saved.name = picture.name;
				saved.hideFlags = HideFlags.None;
				copy.SetTexture("_BaseMap", ProceduralArtPayload.CreateNative(saved, Path.ChangeExtension(path, ".asset"), ProceduralArtPayload.TextureFileId, problems));
			}
			kept = ProceduralArtPayload.CreateNative(copy, path, ProceduralArtPayload.MaterialFileId, problems);
			if (kept != null) files.Made(record, print);
			return kept;
		}
	}
}
