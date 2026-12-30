#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Meshes and pictures of one's own in place of the generated ones: one at a time, in a moment, and all of them whenever the kits are made.</summary>
	public static partial class DungeonKitBuilder
	{
		private static Func<DungeonSurface, int, Material> PlainWear(List<DungeonKitSurface> surfaces) => (surface, variant) =>
		{
			int number = surface == DungeonSurface.Sign ? DungeonKit.SignSurface + variant : surface == DungeonSurface.Prop ? DungeonKit.FurnitureSurface + variant : (int)surface;
			Material worn = surfaces.Find(s => (int)s.Surface == number).Material;
			return worn != null ? worn : throw new InvalidOperationException($"No plain material for {surface} {variant}.");
		};

		/// <summary>The kit asset's name a swap for it alone is listed under.</summary>
		public static string NameOf(DungeonKit kit) => kit != null ? kit.name : string.Empty;

		/// <summary>
		/// Writes one piece as the list of swaps now says, for every dungeon or for the one kit it names: another mesh in its place,
		/// or as it was when it is no longer listed. Returns its prefab; what a person should know goes in the notes.
		/// </summary>
		public static GameObject Swap(string piece, string kit = null, List<string> notes = null)
		{
			Shader shader = Shader.Find(ShaderName);
			DungeonKit built = BaseOf(SpaceForm.Built);
			if (shader == null || built == null || built.Surfaces.Count == 0)
			{
				throw new InvalidOperationException("The kits are not made yet: open \"Set up\" and press \"Make the kits\".");
			}
			var maker = new Maker { Shader = shader, Notes = notes };
			var one = new MeshSwap { Piece = piece, Kit = kit };
			string path = DungeonSwaps.PathOf(one);
			try
			{
				if (!maker.Swap(piece, DungeonSwaps.Of(piece, kit), string.IsNullOrEmpty(kit) ? null : path, PlainWear(built.Surfaces)))
				{
					throw new InvalidOperationException($"There is no piece '{piece}'.");
				}
			}
			finally
			{
				if (DungeonSwaps.IsCarved(piece, out _))
				{
					Carve(built);
				}
				maker.Files.SaveRecord();
				notes?.AddRange(maker.Files.Problems);
				ModularPrefab.Forget();
			}
			return AssetDatabase.LoadAssetAtPath<GameObject>(path);
		}

		/// <summary>Lists the models of carved things in the kit all others rest on, so that every dungeon shows them.</summary>
		private static void Carve(DungeonKit built)
		{
			var carvings = new List<DungeonCarving>();
			foreach (MeshSwap swap in DungeonSwaps.Current != null ? DungeonSwaps.Current.Meshes : new List<MeshSwap>())
			{
				if (DungeonSwaps.IsCarved(swap.Piece, out string name) && swap.Model != null)
				{
					var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DungeonSwaps.PathOf(swap.Piece));
					if (prefab != null)
					{
						carvings.Add(new DungeonCarving { Name = name, Prefab = prefab, Fills = swap.Fit == SwapFit.Fill, AsMade = swap.Fit == SwapFit.AsMade, Plain = swap.Wear == SwapWear.Dungeon, Size = swap.Size, Up = swap.Out });
					}
				}
			}
			built.Carvings = carvings;
			EditorUtility.SetDirty(built);
			AssetDatabase.SaveAssetIfDirty(built);
		}

		/// <summary>The piece of the shelf a made prefab is of, or null.</summary>
		internal static KitPiece PieceOf(string id)
		{
			foreach (SpaceForm form in KitShelf.Forms)
			{
				foreach (KitPiece piece in KitShelf.Of(form))
				{
					if (DungeonSwaps.IdOf(KitPrefabs.PathOf(KitPrefabs.FolderOf(KitFiles.Pieces, piece), piece)) == id)
					{
						return piece;
					}
				}
			}
			return null;
		}

		/// <summary>The materials a model shows, as dungeons draw them; the same model always has the same ones.</summary>
		internal static IReadOnlyList<Material> OwnMaterials(UnityEngine.Object model, List<Material> materials, KitFiles files)
		{
			string path = AssetDatabase.GetAssetPath(model), name = $"Own {WorldEditorAssets.Sanitize(model.name)} {AssetDatabase.AssetPathToGUID(path)}";
			return new Maker { Shader = Shader.Find(ShaderName), Files = files }.Own(name.Substring(0, Mathf.Min(name.Length, 60)), materials);
		}

		private sealed partial class Maker
		{
			/// <summary>Writes one piece, into a path of its own when it is for one kit alone.</summary>
			public bool Swap(string id, MeshSwap swap, string into, Func<DungeonSurface, int, Material> wear)
			{
				if (DungeonSwaps.IsCarved(id, out string carved))
				{
					string at = DungeonSwaps.PathOf(id);
					if (swap == null)
					{
						AssetDatabase.DeleteAsset(at);
						SwapWriter.Made(Files, id);
						return true;
					}
					// Turned and thinned here; how large, how high up and in what is settled where each one stands.
					MeshSwap plain = swap.Copy();
					(plain.Size, plain.Out) = (1f, 0f);
					plain.Fit = swap.Fit == SwapFit.AsMade ? SwapFit.AsMade : SwapFit.Keep;
					bool great = AreaWorks.Carvings().Exists(c => c.Name == carved && c.Great);
					(KitPiece model, IReadOnlyList<Material> its) = SwapWriter.Shown(carved, SwapShape.Carved(great), plain, Files);
					if (model == null)
					{
						return true;
					}
					KitPrefabs.Write(model, its, at, Path.GetDirectoryName(at).Replace('\\', '/'), wear, Files);
					Files.Flush();
					SwapWriter.Made(Files, id);
					return true;
				}
				if (id.StartsWith("Furniture/", StringComparison.Ordinal))
				{
					string name = id.Substring(10);
					int at = name.LastIndexOf(' ');
					if (at < 0 || !int.TryParse(name.Substring(at + 1), out int number) || !KitFurniture.Write(name.Substring(0, at), number - 1, swap, into, Files, cloth => wear(DungeonSurface.Prop, ClothOf(cloth))))
					{
						return false;
					}
				}
				else
				{
					KitPiece piece = PieceOf(id);
					if (piece == null)
					{
						return false;
					}
					(KitPiece shown, IReadOnlyList<Material> own) = SwapWriter.Shown(piece, swap, Files);
					string path = into ?? DungeonSwaps.PathOf(id);
					KitPrefabs.Write(shown, own, path, Path.GetDirectoryName(path).Replace('\\', '/'), wear, Files);
					Files.Flush();
				}
				if (into == null)
				{
					SwapWriter.Made(Files, id);
				}
				else if (swap != null)
				{
					Files.Made("swap " + into, DungeonSwaps.PrintOf(swap));
				}
				return true;
			}

			/// <summary>Furniture and what is for one kit alone, where the list has changed; the shelf's own pieces see to themselves.</summary>
			private void Swaps(DungeonKit built, Func<DungeonSurface, int, Material> wear)
			{
				foreach (DungeonFurnishing piece in built.Furnishings)
				{
					string id = DungeonSwaps.IdOf(KitFurniture.PathOf(piece.Piece, piece.Variant));
					if (!SwapWriter.Same(Files, id))
					{
						Swap(id, DungeonSwaps.Of(id), null, wear);
					}
				}
				foreach (MeshSwap swap in DungeonSwaps.Current != null ? DungeonSwaps.Current.Meshes : new List<MeshSwap>())
				{
					if (string.IsNullOrEmpty(swap.Kit) || swap.Model == null)
					{
						continue;
					}
					string path = DungeonSwaps.PathOf(swap);
					if (DungeonSwaps.IsCarved(swap.Piece, out _))
					{
						continue;
					}
					if ((!Files.Same("swap " + path, DungeonSwaps.PrintOf(swap)) || !File.Exists(path)) && !Swap(swap.Piece, swap, path, wear))
					{
						Notes?.Add($"There is no piece '{swap.Piece}' any more for the mesh in {swap.Kit}.");
					}
				}
			}

			/// <summary>The models of carved things, where the list has changed.</summary>
			private void Carvings(DungeonKit built, Func<DungeonSurface, int, Material> wear)
			{
				foreach (MeshSwap swap in DungeonSwaps.Current != null ? DungeonSwaps.Current.Meshes : new List<MeshSwap>())
				{
					if (DungeonSwaps.IsCarved(swap.Piece, out _) && swap.Model != null && (!SwapWriter.Same(Files, swap.Piece) || !File.Exists(DungeonSwaps.PathOf(swap.Piece))))
					{
						Swap(swap.Piece, swap, null, wear);
					}
				}
				Carve(built);
			}

			/// <summary>One set of textures for a model, and a material for each of its own.</summary>
			public IReadOnlyList<Material> Own(string name, List<Material> materials)
			{
				var order = new KitTextures.Order { Name = name };
				var looks = new List<KitLook>();
				foreach (Material material in materials)
				{
					KitLook look = SwapPictures.Look(material, Files.Problems);
					looks.Add(look);
					order.Add(look);
				}
				KitTextures.Make(new[] { order }, Files, null);
				var sheets = new Sheets();
				var paths = new List<string>();
				for (int i = 0; i < looks.Count; i++)
				{
					string path = $"{KitFiles.Textures}/{name}/{name} {i + 1}.mat";
					paths.Add(path);
					Paint(sheets, path, order, looks[i], new KitSurface(DungeonSurface.Prop, looks[i].Name));
				}
				sheets.Write(Files, "materials " + name);
				Files.Flush();
				return paths.ConvertAll(Load);
			}
		}
	}
}
#endif
