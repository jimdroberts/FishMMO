using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Saves the built-in pieces as ordinary kits: painted textures, materials on the game's weather shader, meshes in three
	/// levels of detail, and a prefab for every piece. The common kit has the materials and the parts all buildings share;
	/// every family gets a kit of its own that starts from it. Making them again refreshes them in place, and whatever was
	/// dropped into their slots by hand stays.
	/// </summary>
	/// <remarks>
	/// Only the kits are kept with the project. What they are made of is generated art (<see cref="StructureFiles"/>): each
	/// machine makes its own, and a piece is written again only when its shape changed.
	/// </remarks>
	public static class KitGenerator
	{
		private const string WeatherShader = "FishMMO/Weather Lit";
		private const string PlainShader = "Universal Render Pipeline/Lit";
		private const string GroupName = "Structures";
		private const string Module = "Assets/FishMMO/Modules/Structures/";
		private const string AllName = "everything", CountName = "files", SurfacesName = "surfaces", LookName = "import settings";

		/// <summary>How pieces and textures are written: raise one when the code below writes the same thing another way.</summary>
		private const string PieceFormat = "2", LookFormat = "3";

		/// <summary>The number of the one object a mesh file is named by.</summary>
		internal const long MeshesFileId = 11400000;

		public const int Levels = 3;

		// ── What there is ──

		/// <summary>The pieces of one kit.</summary>
		private sealed class Shelf
		{
			public string Name, Kit;
			public readonly List<BuiltinPiece> Pieces = new List<BuiltinPiece>();
			public string MeshPath => $"{StructureFiles.Meshes}/{Name}.asset";
			public string PrefabPath(BuiltinPiece piece) => $"{StructureFiles.Prefabs}/{Name}/{StructureAssets.FileName(piece.Name)}.prefab";
			public string Record(BuiltinPiece piece) => $"{Start}{piece.Name}";
			public string Start => $"piece {Name}/";
		}

		/// <summary>The common kit first, then one for each family that has parts.</summary>
		private static List<Shelf> Shelves()
		{
			var common = new Shelf { Name = "Common", Kit = StructureAssets.CommonKitName };
			var own = new Dictionary<StructureFamily, Shelf>();
			var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (BuiltinPiece piece in BuiltinPieces.All)
			{
				StructureFamily family = StructureFamilies.OfPart((int)piece.Role);
				Shelf shelf = common;
				if (family != null && !own.TryGetValue(family, out shelf)) own[family] = shelf = new Shelf { Name = family.Name, Kit = StructureAssets.FamilyKitName(family.Name) };
				if (!names.Add($"{shelf.Name}/{StructureAssets.FileName(piece.Name)}")) throw new InvalidOperationException($"Two pieces are called {piece.Name}.");
				shelf.Pieces.Add(piece);
			}
			var all = new List<Shelf> { common };
			foreach (StructureFamily family in StructureFamilies.All)
			{
				if (own.TryGetValue(family, out Shelf shelf)) all.Add(shelf);
			}
			return all;
		}

		/// <summary>
		/// The names of the kits in the project whose pieces were never made on this machine: they are not kept with the kit.
		/// Making the kits brings them. Cheap enough for a page to ask when it opens.
		/// </summary>
		public static List<string> Missing()
		{
			var missing = new List<string>();
			foreach (Shelf shelf in Shelves())
			{
				if (File.Exists($"{StructureAssets.KitFolder}/{shelf.Kit}.asset") && !File.Exists(shelf.MeshPath)) missing.Add(shelf.Name);
			}
			return missing;
		}

		/// <summary>True when the project has the module's kits, and with them something that needs their pieces.</summary>
		public static bool Present => File.Exists(StructureAssets.KitPath);

		/// <summary>Whether the kits are there and nothing they come from changed since they were made, read from files alone.</summary>
		public static bool UpToDate()
		{
			foreach (Shelf shelf in Shelves())
			{
				if (!File.Exists($"{StructureAssets.KitFolder}/{shelf.Kit}.asset")) return false;
			}
			var files = new StructureFiles();
			return files.Same(CountName, StructureFiles.Count().ToString()) && files.Same(AllName, Stamp());
		}

		/// <summary>The module's kits, made or brought up to date first when they are not.</summary>
		public static StructureKitSet Ensure(Action<float, string> progress = null)
		{
			return (UpToDate() ? StructureAssets.DefaultSet() : null) ?? Build(progress);
		}

		/// <summary>What everything comes from: the code that shapes, paints and writes it.</summary>
		internal static string Stamp()
		{
			var sources = new List<string>();
			foreach (string folder in new[] { "Runtime", "Editor/Kit" }) sources.AddRange(Directory.GetFiles(Module + folder, "*.cs", SearchOption.AllDirectories));
			sources.Sort(StringComparer.Ordinal);
			var hash = new Hash128();
			foreach (string source in sources) hash.Append(File.ReadAllText(source).Replace("\r\n", "\n"));
			hash.Append(Application.unityVersion);
			return hash.ToString();
		}

		// ── Making them ──

		/// <summary>
		/// Makes or refreshes the kits in <paramref name="folder"/>, the module's own when none is given. Their pieces are the
		/// same wherever the kits are.
		/// </summary>
		/// <param name="families">The families to make kits for; null makes all.</param>
		public static StructureKitSet Build(Action<float, string> progress = null, string folder = StructureAssets.KitFolder, ICollection<string> families = null)
		{
			List<Shelf> shelves = Shelves();
			if (families != null) shelves.RemoveAll(shelf => shelf.Name != "Common" && !families.Contains(shelf.Name));
			var files = new StructureFiles();
			string stamp = Stamp();
			// With a file gone or added nothing that was remembered for a whole kit counts; each piece is looked at again.
			bool sound = files.Same(CountName, StructureFiles.Count().ToString());
			if (!sound || !files.Same(AllName, stamp))
			{
				try
				{
					progress?.Invoke(0f, "Painting textures");
					if (!sound || !files.Same(SurfacesName, stamp))
					{
						Paint(files);
						files.Made(SurfacesName, stamp);
					}
					Pieces(files, shelves.FindAll(shelf => !sound || !files.Same("kit " + shelf.Name, stamp)), stamp, progress);
					if (families == null && files.Problems.Count == 0) files.Made(AllName, stamp);
				}
				finally
				{
					// What was finished before a failure need not be made again.
					files.Made(CountName, StructureFiles.Count().ToString());
					files.SaveRecord();
					ModularPrefab.Forget();
				}
				if (files.Problems.Count > 0) throw new InvalidOperationException($"The structure kits could not be made: {string.Join(" ", files.Problems.GetRange(0, Math.Min(8, files.Problems.Count)))}");
			}
			progress?.Invoke(0.95f, "Filling the kits");
			var kits = new List<StructureKit>();
			StructureKit common = null;
			foreach (Shelf shelf in shelves)
			{
				StructureKit kit = MakeKit(shelf, folder, common);
				if (common == null) common = kit;
				else kits.Add(kit);
			}
			return new StructureKitSet(common, kits);
		}

		private static StructureKit MakeKit(Shelf shelf, string folder, StructureKit start)
		{
			string path = $"{folder}/{shelf.Kit}.asset";
			var kit = AssetDatabase.LoadAssetAtPath<StructureKit>(path);
			if (kit == null)
			{
				StructureAssets.EnsureFolder(folder);
				kit = ScriptableObject.CreateInstance<StructureKit>();
				AssetDatabase.CreateAsset(kit, path);
			}
			else if (kit.Slots.Exists(slot => slot.Pieces.Exists(piece => piece.Prefab == null)) || kit.Surfaces.Exists(surface => surface.Material == null))
			{
				// It was read before its pieces were there: read again it finds them.
				AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
				kit = AssetDatabase.LoadAssetAtPath<StructureKit>(path);
			}
			string before = EditorJsonUtility.ToJson(kit);
			kit.Base = start;
			kit.Surfaces.Clear();
			if (start == null)
			{
				foreach (Surface surface in Surfaces) kit.Surfaces.Add(new KitSurface { Surface = surface, Material = Load<Material>(MaterialPath(surface)) });
			}
			var slots = new Dictionary<PieceRole, KitSlot>();
			foreach (KitSlot slot in kit.Slots) slots[slot.Role] = slot;
			foreach (BuiltinPiece piece in shelf.Pieces)
			{
				var prefab = Load<GameObject>(shelf.PrefabPath(piece));
				if (!slots.TryGetValue(piece.Role, out KitSlot slot)) kit.Slots.Add(slots[piece.Role] = slot = new KitSlot { Role = piece.Role });
				// Already there: its weight and rules may have been set by hand.
				if (slot.Pieces.Exists(p => p.Prefab == prefab)) continue;
				slot.Pieces.Add(new KitPiece { Prefab = prefab, Facing = piece.Facing, Weight = piece.Weight });
			}
			kit.Slots.Sort((a, b) => a.Role.CompareTo(b.Role));
			kit.Changed();
			if (EditorJsonUtility.ToJson(kit) != before)
			{
				EditorUtility.SetDirty(kit);
				AssetDatabase.SaveAssetIfDirty(kit);
			}
			return kit;
		}

		private static T Load<T>(string path) where T : Object
		{
			var asset = AssetDatabase.LoadAssetAtPath<T>(path);
			return asset != null ? asset : throw new InvalidOperationException($"{path} could not be read back.");
		}

		/// <summary>
		/// Gives every kit a bundle of its own. A building's prefab then only points at the kits it uses; without this each
		/// scene and each building would pack another copy of their meshes and textures.
		/// </summary>
		public static void Register(StructureKitSet kits)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null) throw new InvalidOperationException("The project has no Addressables settings, so the kits cannot be added to them.");
			AddressableAssetGroup group = settings.FindGroup(GroupName);
			if (group == null)
			{
				group = settings.CreateGroup(GroupName, false, false, false, null, settings.DefaultGroup.Schemas.ConvertAll(schema => schema.GetType()).ToArray());
			}
			var bundled = group.GetSchema<BundledAssetGroupSchema>();
			if (bundled != null) bundled.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
			foreach (StructureKit kit in kits.Kits)
			{
				AddressableAssetEntry entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(kit)), group);
				entry.address = "Structures/" + kit.name;
			}
		}

		// ── Textures and materials ──

		private static readonly Surface[] Surfaces = (Surface[])Enum.GetValues(typeof(Surface));
		private const string GlowPath = StructureFiles.Textures + "/Props Glow.png";

		private static string TexturePath(Surface surface, bool normal) => $"{StructureFiles.Textures}/{surface}{(normal ? " Normal" : "")}.png";
		private static string MaterialPath(Surface surface) => $"{StructureFiles.Materials}/{surface}.mat";

		private static void Paint(StructureFiles files)
		{
			bool settings = !files.Same(LookName, LookFormat);
			files.Folder(StructureFiles.Textures);
			files.Folder(StructureFiles.Materials);
			foreach (Surface surface in Surfaces)
			{
				SurfacePainter.Picture picture = SurfacePainter.Paint(surface);
				bool clear = surface == Surface.Glass;
				files.Write(TexturePath(surface, false), Png(picture, picture.Colour), guid => TextureMeta(guid, false, clear), settings);
				files.Write(TexturePath(surface, true), Png(picture, SurfacePainter.Normals(picture)), guid => TextureMeta(guid, true, false), settings);
				if (surface == Surface.Props) files.Write(GlowPath, Png(picture, Glow(picture)), guid => TextureMeta(guid, false, false), settings);
			}
			files.Import();
			files.Made(LookName, LookFormat);
			var made = new Material[Surfaces.Length];
			files.Stage(Array.ConvertAll(Surfaces, MaterialPath), (i, at) =>
			{
				if (made[i] == null) made[i] = MakeMaterial(Surfaces[i]);
				AssetDatabase.CreateAsset(made[i], at);
				AssetDatabase.SaveAssetIfDirty(made[i]);
			}, guid => ProceduralArtPayload.MetaText(guid, ProceduralArtPayload.MaterialFileId));
		}

		private static byte[] Png(SurfacePainter.Picture picture, Color32[] pixels)
		{
			// Without a see-through pixel the picture needs no fourth channel, and half the room on the graphics card.
			bool solid = Array.TrueForAll(pixels, pixel => pixel.a == 255);
			var texture = new Texture2D(picture.Width, picture.Height, solid ? TextureFormat.RGB24 : TextureFormat.RGBA32, false);
			texture.SetPixels32(pixels);
			byte[] png = texture.EncodeToPNG();
			Object.DestroyImmediate(texture);
			return png;
		}

		/// <summary>
		/// A texture's import settings, written before Unity first sees it: setting them afterwards would import each twice.
		/// </summary>
		private static string TextureMeta(string guid, bool normal, bool clear)
		{
			return "fileFormatVersion: 2\n" +
				$"guid: {guid}\n" +
				ProceduralArtPayload.LabelsText +
				"TextureImporter:\n" +
				"  externalObjects: {}\n" +
				"  serializedVersion: 13\n" +
				"  mipmaps:\n" +
				"    mipMapMode: 0\n" +
				"    enableMipMap: 1\n" +
				$"    sRGBTexture: {(normal ? 0 : 1)}\n" +
				"  isReadable: 0\n" +
				"  maxTextureSize: 512\n" +
				"  textureSettings:\n" +
				"    serializedVersion: 2\n" +
				"    filterMode: 1\n" +
				"    aniso: 4\n" +
				"    mipBias: 0\n" +
				"    wrapU: 0\n" +
				"    wrapV: 0\n" +
				"    wrapW: 0\n" +
				"  nPOTScale: 1\n" +
				"  alphaUsage: 1\n" +
				$"  alphaIsTransparency: {(clear ? 1 : 0)}\n" +
				$"  textureType: {(normal ? 1 : 0)}\n" +
				"  textureShape: 1\n" +
				"  platformSettings:\n" +
				"  - serializedVersion: 4\n" +
				"    buildTarget: DefaultTexturePlatform\n" +
				"    maxTextureSize: 512\n" +
				"    resizeAlgorithm: 0\n" +
				"    textureFormat: -1\n" +
				"    textureCompression: 1\n" +
				"    compressionQuality: 50\n" +
				"    crunchedCompression: 0\n" +
				"    allowsAlphaSplitting: 0\n" +
				"    overridden: 0\n" +
				"  userData: \n" +
				"  assetBundleName: \n" +
				"  assetBundleVariant: \n";
		}

		/// <summary>The props picture with everything black but the flames and embers.</summary>
		private static Color32[] Glow(SurfacePainter.Picture picture)
		{
			var glow = new Color32[picture.Colour.Length];
			for (int i = 0; i < glow.Length; i++)
			{
				int x = i % picture.Width * 8 / picture.Width, y = 3 - i / picture.Width * 4 / picture.Height;
				int swatch = y * 8 + x;
				glow[i] = swatch == (int)Swatch.Flame || swatch == (int)Swatch.Ember ? picture.Colour[i] : new Color32(0, 0, 0, 255);
			}
			return glow;
		}

		private static Material MakeMaterial(Surface surface)
		{
			bool glass = surface == Surface.Glass;
			bool shines = surface == Surface.Crystal || surface == Surface.Glow;
			var material = new Material(Shader.Find(WeatherShader) ?? Shader.Find(PlainShader)) { name = surface.ToString() };
			material.SetTexture("_BaseMap", Load<Texture2D>(TexturePath(surface, false)));
			material.SetTexture("_BumpMap", Load<Texture2D>(TexturePath(surface, true)));
			material.EnableKeyword("_NORMALMAP");
			material.SetFloat("_BumpScale", 1f);
			material.SetFloat("_Metallic", 0f);
			// Matte: a painted look has no gloss to give away.
			material.SetFloat("_Smoothness", glass ? 0.7f : surface == Surface.Paint ? 0.22f : 0.12f);
			material.SetColor("_BaseColor", Color.white);
			// 1 weathers as the world's own buildings do, 2 is a pane that is lit after dark, −2 shines steadily by itself.
			if (material.HasProperty("_FishStructure")) material.SetFloat("_FishStructure", glass || surface == Surface.StainedGlass ? 2f : shines ? -2f : Outside(surface) ? 1f : 0f);
			if (material.HasProperty("_FishWeatherAmount")) material.SetFloat("_FishWeatherAmount", Outside(surface) && !shines ? 1f : 0f);
			if (glass) SeeThrough(material);
			if (surface == Surface.PropsCold)
			{
				material.SetFloat("_AlphaClip", 1f);
				material.SetFloat("_Cutoff", 0.5f);
				material.EnableKeyword("_ALPHATEST_ON");
				material.renderQueue = (int)RenderQueue.AlphaTest;
				material.SetOverrideTag("RenderType", "TransparentCutout");
			}
			if (surface == Surface.Props)
			{
				material.SetTexture("_EmissionMap", Load<Texture2D>(GlowPath));
				material.SetColor("_EmissionColor", new Color(2.2f, 2f, 1.8f));
				material.EnableKeyword("_EMISSION");
				material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
			if (shines)
			{
				// The colour is the palette's, laid over it with the tint.
				material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
				material.SetColor("_EmissionColor", Color.white * (surface == Surface.Glow ? 2.4f : 0.9f));
				material.EnableKeyword("_EMISSION");
				material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
			// A town's houses and stalls are props, and the client draws a prop only when its materials are instanced.
			material.enableInstancing = true;
			return material;
		}

		/// <summary>Rain and snow are for what stands outside; planks and furniture are mostly under a roof.</summary>
		private static bool Outside(Surface surface)
		{
			return surface != Surface.Planks && surface != Surface.Props && surface != Surface.PropsCold && surface != Surface.Furniture && surface != Surface.Flagstone && surface != Surface.Glass;
		}

		private static void SeeThrough(Material material)
		{
			material.SetFloat("_Surface", 1f);
			material.SetFloat("_Blend", 0f);
			material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
			material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
			material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
			material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
			material.SetFloat("_ZWrite", 0f);
			material.SetFloat("_Cull", (float)CullMode.Back);
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			material.renderQueue = (int)RenderQueue.Transparent;
			material.SetOverrideTag("RenderType", "Transparent");
			material.SetShaderPassEnabled("ShadowCaster", false);
			material.SetShaderPassEnabled("DepthOnly", false);
			material.SetShaderPassEnabled("DepthNormals", false);
		}

		// ── Pieces ──

		/// <summary>What the prefab of a piece is made from.</summary>
		private sealed class Shape
		{
			public Shelf Shelf;
			public BuiltinPiece Piece;
			public readonly PackedMesh[] Meshes = new PackedMesh[Levels];
			public SolidBox[] Solids, Openings;
			public StructureMark[] Marks;

			/// <summary>What keeps the weather out of a roof (<see cref="PieceShelter"/>); null for anything else.</summary>
			public Vector3[] SkinCorners;
			public int[] SkinFaces;
			public string Key;
		}

		private static string MeshName(BuiltinPiece piece, int level) => MeshName(piece.Name, level);

		/// <summary>A piece's meshes are its levels of detail and, as one more, its skin.</summary>
		private static string MeshName(string piece, int level) => level == Skin ? piece + " skin" : $"{piece} {level}";

		private const int Skin = Levels;

		/// <summary>The part of a prefab that only keeps the weather out: a player's way is judged by its boxes.</summary>
		internal const string SkinName = "Skin";

		private static Mesh ToMesh(Shape shape, int level)
		{
			if (level < Levels) return shape.Meshes[level] == null ? null : ToMesh(shape.Meshes[level]);
			if (shape.SkinFaces == null) return null;
			var mesh = new Mesh { name = MeshName(shape.Piece, Skin), vertices = shape.SkinCorners, triangles = shape.SkinFaces };
			mesh.RecalculateBounds();
			return mesh;
		}

		/// <summary>Works a piece out. Only numbers, so many can be made at once.</summary>
		private static Shape Work(Shelf shelf, BuiltinPiece piece)
		{
			var shape = new Shape { Shelf = shelf, Piece = piece };
			var digest = new Digest();
			digest.Add(PieceFormat);
			PieceModel plainest = null;
			for (int level = 0; level < Levels; level++)
			{
				PieceModel model = plainest = piece.Make(level);
				shape.Meshes[level] = PackedMesh.Of(level == Levels - 1 ? PieceFar.Of(model) : model, MeshName(piece, level), PieceFit.Closes(piece));
				digest.Add(level);
				shape.Meshes[level]?.Print(ref digest);
				if (level > 0) continue;
				shape.Solids = model.Solids.ToArray();
				shape.Openings = model.Openings.ToArray();
				shape.Marks = model.Marks.ToArray();
				foreach (SolidBox box in shape.Solids) Print(ref digest, box);
				digest.Add(shape.Openings.Length);
				foreach (SolidBox box in shape.Openings) Print(ref digest, box);
				digest.Add(shape.Marks.Length);
				foreach (StructureMark mark in shape.Marks)
				{
					digest.Add((int)mark.Kind);
					digest.Add(mark.Position);
					digest.Add(mark.Size);
					digest.Add(mark.Colour.r | mark.Colour.g << 8 | mark.Colour.b << 16 | mark.Colour.a << 24);
				}
			}
			var corners = new List<Vector3>();
			var faces = new List<int>();
			if (PieceShelter.Of(plainest, corners, faces))
			{
				shape.SkinCorners = corners.ToArray();
				shape.SkinFaces = faces.ToArray();
			}
			digest.Add(faces.Count);
			foreach (Vector3 corner in corners) digest.Add(corner);
			foreach (int face in faces) digest.Add(face);
			shape.Key = digest.ToString();
			return shape;
		}

		private static void Print(ref Digest digest, SolidBox box)
		{
			digest.Add(box.Centre);
			digest.Add(box.Size);
			digest.Add(new Vector3(box.Tilt, box.Yaw, box.Roll));
		}

		/// <summary>Brings the meshes and prefabs of some kits up to date: what is as it was made last time is left alone.</summary>
		private static void Pieces(StructureFiles files, List<Shelf> shelves, string stamp, Action<float, string> progress)
		{
			if (shelves.Count == 0) return;
			int all = 0, done = 0;
			foreach (Shelf shelf in shelves) all += shelf.Pieces.Count;
			var stale = new List<Shape>();
			var fresh = new List<Shelf>();
			foreach (Shelf shelf in shelves)
			{
				progress?.Invoke(0.1f + 0.4f * done / all, $"Shaping {shelf.Name}");
				done += shelf.Pieces.Count;
				// Prefabs name a mesh by its number in the file: a new file has new numbers, and every prefab is written again.
				bool whole = ProceduralArtPayload.HasExpectedGuid(shelf.MeshPath) && AssetDatabase.LoadAssetAtPath<StructureMeshes>(shelf.MeshPath) != null;
				if (!whole) fresh.Add(shelf);
				var shapes = new Shape[shelf.Pieces.Count];
				Parallel.For(0, shapes.Length, i =>
				{
					Shape shape = Work(shelf, shelf.Pieces[i]);
					if (!whole || !files.Same(shelf.Record(shape.Piece), shape.Key) || !ProceduralArtPayload.HasExpectedGuid(shelf.PrefabPath(shape.Piece))) shapes[i] = shape;
				});
				stale.AddRange(Array.FindAll(shapes, shape => shape != null));
			}
			progress?.Invoke(0.5f, "Saving meshes");
			SaveMeshes(files, shelves, fresh, stale);
			SavePrefabs(files, stale, progress);
			if (files.Problems.Count > 0) return;
			foreach (Shelf shelf in shelves) files.Made("kit " + shelf.Name, stamp);
		}

		private static void SaveMeshes(StructureFiles files, List<Shelf> shelves, List<Shelf> fresh, List<Shape> stale)
		{
			files.Stage(fresh.ConvertAll(shelf => shelf.MeshPath), (i, at) =>
			{
				var holder = ScriptableObject.CreateInstance<StructureMeshes>();
				AssetDatabase.CreateAsset(holder, at);
				foreach (Shape shape in stale)
				{
					if (shape.Shelf != fresh[i]) continue;
					for (int level = 0; level <= Skin; level++)
					{
						Mesh mesh = ToMesh(shape, level);
						if (mesh != null) AssetDatabase.AddObjectToAsset(mesh, holder);
					}
				}
				EditorUtility.SetDirty(holder);
				AssetDatabase.SaveAssetIfDirty(holder);
			}, guid => ProceduralArtPayload.MetaText(guid, MeshesFileId), null, false);

			foreach (Shelf shelf in shelves)
			{
				if (fresh.Contains(shelf)) continue;
				List<Shape> changed = stale.FindAll(shape => shape.Shelf == shelf);
				var gone = new HashSet<string>(files.Known(shelf.Start), StringComparer.Ordinal);
				foreach (BuiltinPiece piece in shelf.Pieces) gone.Remove(shelf.Record(piece));
				if (changed.Count == 0 && gone.Count == 0) continue;
				Dictionary<string, Mesh> saved = Meshes(shelf);
				var holder = AssetDatabase.LoadAssetAtPath<StructureMeshes>(shelf.MeshPath);
				foreach (Shape shape in changed)
				{
					for (int level = 0; level <= Skin; level++)
					{
						bool there = saved.TryGetValue(MeshName(shape.Piece, level), out Mesh old);
						Mesh mesh = ToMesh(shape, level);
						if (mesh == null)
						{
							if (there) Object.DestroyImmediate(old, true);
							continue;
						}
						if (!there)
						{
							AssetDatabase.AddObjectToAsset(mesh, holder);
							continue;
						}
						EditorUtility.CopySerialized(mesh, old);
						EditorUtility.SetDirty(old);
						Object.DestroyImmediate(mesh);
					}
				}
				foreach (string record in gone)
				{
					string name = record.Substring(shelf.Start.Length);
					for (int level = 0; level <= Skin; level++)
					{
						if (saved.TryGetValue(MeshName(name, level), out Mesh old)) Object.DestroyImmediate(old, true);
					}
					AssetDatabase.DeleteAsset($"{StructureFiles.Prefabs}/{shelf.Name}/{StructureAssets.FileName(name)}.prefab");
					files.Forget(record);
				}
				EditorUtility.SetDirty(holder);
				AssetDatabase.SaveAssetIfDirty(holder);
			}
		}

		private static Dictionary<string, Mesh> Meshes(Shelf shelf)
		{
			var meshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
			foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(shelf.MeshPath))
			{
				if (asset is Mesh mesh) meshes[mesh.name] = mesh;
			}
			return meshes;
		}

		private static void SavePrefabs(StructureFiles files, List<Shape> stale, Action<float, string> progress)
		{
			if (stale.Count == 0) return;
			var meshes = new Dictionary<Shelf, Dictionary<string, Mesh>>();
			var materials = new Dictionary<Surface, Material>();
			foreach (Surface surface in Surfaces) materials[surface] = Load<Material>(MaterialPath(surface));
			foreach (Shape shape in stale)
			{
				if (!meshes.ContainsKey(shape.Shelf)) meshes.Add(shape.Shelf, Meshes(shape.Shelf));
			}
			// In a scene of its own, so whichever is open is not touched.
			Scene workshop = EditorSceneManager.NewPreviewScene();
			try
			{
				files.Stage(stale.ConvertAll(shape => shape.Shelf.PrefabPath(shape.Piece)), (i, at) =>
				{
					if (i % 50 == 0) progress?.Invoke(0.6f + 0.35f * i / stale.Count, stale[i].Piece.Name);
					GameObject root = MakePrefab(stale[i], meshes[stale[i].Shelf], materials);
					try
					{
						SceneManager.MoveGameObjectToScene(root, workshop);
						PrefabUtility.SaveAsPrefabAsset(root, at, out _);
					}
					finally
					{
						Object.DestroyImmediate(root);
					}
				}, ProceduralArtPayload.PrefabMetaText, i => files.Made(stale[i].Shelf.Record(stale[i].Piece), stale[i].Key));
			}
			finally
			{
				EditorSceneManager.ClosePreviewScene(workshop);
			}
		}

		private static GameObject MakePrefab(Shape made, Dictionary<string, Mesh> meshes, Dictionary<Surface, Material> materials)
		{
			var root = new GameObject(made.Piece.Name);
			var lods = new List<LOD>();
			for (int level = 0; level < Levels; level++)
			{
				var renderers = new List<Renderer>();
				if (made.Meshes[level] != null)
				{
					if (!meshes.TryGetValue(MeshName(made.Piece, level), out Mesh mesh)) throw new InvalidOperationException($"The mesh {MeshName(made.Piece, level)} was not saved.");
					var child = new GameObject($"Level {level}");
					child.transform.SetParent(root.transform, false);
					child.AddComponent<MeshFilter>().sharedMesh = mesh;
					var renderer = child.AddComponent<MeshRenderer>();
					renderer.sharedMaterials = made.Meshes[level].Parts.ConvertAll(part => materials[part.surface]).ToArray();
					renderers.Add(renderer);
				}
				lods.Add(new LOD(level == 0 ? 0.12f : level == 1 ? 0.04f : 0.005f, renderers.ToArray()));
			}
			int slopes = 0;
			foreach (SolidBox box in made.Solids)
			{
				GameObject at = root;
				if (!box.Upright)
				{
					at = new GameObject($"Slope {++slopes}");
					at.transform.SetParent(root.transform, false);
					at.transform.localPosition = box.Centre;
					at.transform.localRotation = Quaternion.Euler(box.Tilt, box.Yaw, box.Roll);
				}
				var solid = at.AddComponent<BoxCollider>();
				solid.center = box.Upright ? box.Centre : Vector3.zero;
				solid.size = box.Size;
			}
			if (made.SkinFaces != null)
			{
				var skin = new GameObject(SkinName);
				skin.transform.SetParent(root.transform, false);
				skin.AddComponent<MeshCollider>().sharedMesh = meshes[MeshName(made.Piece, Skin)];
			}
			if (made.Openings.Length > 0 || made.Marks.Length > 0)
			{
				var shape = root.AddComponent<StructurePieceShape>();
				shape.Openings = made.Openings;
				shape.Marks = made.Marks;
			}
			root.AddComponent<LODGroup>().SetLODs(lods.ToArray());
			return root;
		}

		// ── Meshes ──

		private static readonly VertexAttributeDescriptor[] fine =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
		};

		private static readonly VertexAttributeDescriptor[] small =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
		};

		/// <summary>A piece's faces as a mesh with a part per surface; null when it has none.</summary>
		public static Mesh ToMesh(PieceModel model, string name, out List<Surface> surfaces)
		{
			PackedMesh packed = PackedMesh.Of(model, name, true);
			surfaces = packed == null ? new List<Surface>() : packed.Parts.ConvertAll(part => part.surface);
			return packed == null ? null : ToMesh(packed);
		}

		private static Mesh ToMesh(PackedMesh packed)
		{
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;
			var mesh = new Mesh { name = packed.Name };
			mesh.SetVertexBufferParams(packed.Count, packed.Fine ? fine : small);
			mesh.SetVertexBufferData(packed.Vertices, 0, 0, packed.Vertices.Length, 0, quiet);
			if (packed.Count > ushort.MaxValue)
			{
				mesh.SetIndexBufferParams(packed.Triangles.Length, IndexFormat.UInt32);
				mesh.SetIndexBufferData(packed.Triangles, 0, 0, packed.Triangles.Length, quiet);
			}
			else
			{
				mesh.SetIndexBufferParams(packed.Triangles.Length, IndexFormat.UInt16);
				mesh.SetIndexBufferData(Array.ConvertAll(packed.Triangles, i => (ushort)i), 0, 0, packed.Triangles.Length, quiet);
			}
			var size = new Bounds((packed.Low + packed.High) * 0.5f, packed.High - packed.Low);
			// All at once: subMeshCount measures the mesh, which Unity cannot in these small formats.
			var parts = new SubMeshDescriptor[packed.Parts.Count];
			for (int i = 0; i < parts.Length; i++)
			{
				var part = packed.Parts[i];
				parts[i] = new SubMeshDescriptor(part.index, part.indices) { firstVertex = part.corner, vertexCount = part.corners, bounds = size };
			}
			mesh.SetSubMeshes(parts, quiet);
			mesh.bounds = size;
			return mesh;
		}
	}
}
