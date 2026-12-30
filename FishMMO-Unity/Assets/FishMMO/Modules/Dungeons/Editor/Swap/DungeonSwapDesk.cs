#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Exchanging meshes and pictures, one call each: it is listed, written and shown, or taken back. What the Dungeons page does
	/// when something is dropped, and what a script can do as well.
	/// </summary>
	public static class DungeonSwapDesk
	{
		/// <summary>Whether something can take a piece's place: a model, a prefab or a mesh of the project, and not one of the made pieces.</summary>
		public static bool IsModel(Object given)
		{
			return given != null && EditorUtility.IsPersistent(given)
				&& (given is Mesh || given is GameObject prefab && !DungeonKitBuilder.IsMade(prefab) && (prefab.GetComponentInChildren<MeshFilter>(true) != null || prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null));
		}

		public static bool IsPicture(Object given)
		{
			return given is Texture2D || given is Material || given is TerrainLayer || given is DefaultAsset && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(given));
		}

		/// <summary>What a prefab in a kit's slot is: the made piece it is or stands in place of, and what was put there if anything was.</summary>
		public static string PieceOf(GameObject prefab, out MeshSwap swap)
		{
			swap = null;
			string path = prefab != null ? AssetDatabase.GetAssetPath(prefab) : null, id = DungeonSwaps.IdOf(path);
			if (id != null)
			{
				swap = DungeonSwaps.Of(id);
				return id;
			}
			swap = path != null ? DungeonSwaps.Current?.Meshes.Find(s => !string.IsNullOrEmpty(s.Kit) && DungeonSwaps.PathOf(s) == path) : null;
			return swap?.Piece;
		}

		/// <summary>A swap with nothing chosen by hand: it is fitted by itself, as suits the piece.</summary>
		public static MeshSwap Suggest(string piece, DungeonRole role, Object model, string kit = null)
		{
			return new MeshSwap { Piece = piece, Kit = kit ?? string.Empty, Model = model, Fit = SwapShape.Usual(role), Most = SwapShape.UsualMost(role) };
		}

		/// <summary>The same for something carved in great caverns (<see cref="AreaWorks.Carvings"/>).</summary>
		public static MeshSwap SuggestCarved(string name, bool great, Object model)
		{
			return new MeshSwap { Piece = DungeonSwaps.CarvedPrefix + name, Kit = string.Empty, Model = model, Fit = SwapFit.Keep, Most = SwapShape.MostCarved(great) };
		}

		/// <summary>Puts a model in a piece's place, or changes how it stands there, and returns the prefab that shows it.</summary>
		public static GameObject Put(MeshSwap swap, List<string> notes = null)
		{
			DungeonSwaps swaps = DungeonSwaps.Ensure();
			int at = swaps.Meshes.FindIndex(s => s.Piece == swap.Piece && (s.Kit ?? string.Empty) == (swap.Kit ?? string.Empty));
			if (at < 0)
			{
				swaps.Meshes.Add(swap);
			}
			else
			{
				swaps.Meshes[at] = swap;
			}
			Save(swaps);
			return Shown(DungeonKitBuilder.Swap(swap.Piece, swap.Kit, notes));
		}

		/// <summary>Brings the made piece back, and returns it.</summary>
		public static GameObject Undo(MeshSwap swap, List<string> notes = null)
		{
			DungeonSwaps swaps = DungeonSwaps.Ensure();
			swaps.Meshes.RemoveAll(s => s.Piece == swap.Piece && (s.Kit ?? string.Empty) == (swap.Kit ?? string.Empty));
			Save(swaps);
			return string.IsNullOrEmpty(swap.Kit) ? Shown(DungeonKitBuilder.Swap(swap.Piece, null, notes)) : AssetDatabase.LoadAssetAtPath<GameObject>(DungeonSwaps.PathOf(swap.Piece));
		}

		/// <summary>Puts a model in a piece's place in one kit alone.</summary>
		public static GameObject PutInKit(DungeonKit kit, DungeonRole role, int variant, MeshSwap swap, List<string> notes = null)
		{
			swap.Kit = DungeonKitBuilder.NameOf(kit);
			GameObject prefab = Put(swap, notes);
			InKit(kit, role, variant, prefab);
			return prefab;
		}

		/// <summary>Brings the made piece back in one kit.</summary>
		public static void UndoInKit(DungeonKit kit, DungeonRole role, int variant, MeshSwap swap)
		{
			InKit(kit, role, variant, Undo(swap));
			AssetDatabase.DeleteAsset(DungeonSwaps.PathOf(swap));
		}

		private static void InKit(DungeonKit kit, DungeonRole role, int variant, GameObject prefab)
		{
			Vector3 size = role == DungeonRole.Furnishing ? DungeonKitSlots.Furnishings(kit)[variant].Size : default;
			DungeonKitSlots.Exchange(kit, role, variant, prefab);
			if (role == DungeonRole.Furnishing)
			{
				// It takes the room the old one took.
				kit.Furnishings[variant].Size = size;
			}
			EditorUtility.SetDirty(kit);
			AssetDatabase.SaveAssetIfDirty(kit);
			Shown(prefab);
		}

		private static void Save(DungeonSwaps swaps)
		{
			EditorUtility.SetDirty(swaps);
			AssetDatabase.SaveAssetIfDirty(swaps);
		}

		/// <summary>What stands in the open scenes is raised again, with the new piece.</summary>
		private static GameObject Shown(GameObject prefab)
		{
			ModularPrefab.Forget();
			if (!Application.isBatchMode)
			{
				foreach (ModularBuilding building in Object.FindObjectsByType<ModularBuilding>(FindObjectsInactive.Exclude))
				{
					building.Refresh();
				}
			}
			return prefab;
		}

		// ── Pictures ──────────────────────────────────────────────────

		/// <summary>Lists pictures for a surface; the kits show them when they are made next.</summary>
		public static void Put(PictureSwap swap)
		{
			DungeonSwaps swaps = DungeonSwaps.Ensure();
			swaps.Pictures.RemoveAll(s => s.Body == swap.Body);
			swaps.Pictures.Add(swap);
			Save(swaps);
			KitLook.Forget();
		}

		public static void Undo(PictureSwap swap)
		{
			DungeonSwaps swaps = DungeonSwaps.Ensure();
			swaps.Pictures.RemoveAll(s => s.Body == swap.Body);
			Save(swaps);
			KitLook.Forget();
		}

		/// <summary>The painter's name for what a kit's surface shows, or null for one with art of its own (crystals, glass).</summary>
		public static string BodyOf(KitRecipe recipe, DungeonSurface surface)
		{
			foreach (KitSurface each in DungeonKitBuilder.SurfacesOf(recipe))
			{
				if (each.Surface == surface)
				{
					if (each.Look.StartsWith("Kit ", StringComparison.Ordinal))
					{
						return null;
					}
					KitTile shown = KitLook.Of(each.Look, null).Colour;
					return KitPaintStore.Is(shown.Path) ? KitPaintStore.BodyOf(shown.Path) : null;
				}
			}
			return null;
		}

		// ── Files from outside the project ────────────────────────────

		private static readonly string[] Models = { ".fbx", ".obj", ".glb", ".gltf", ".blend", ".dae", ".3ds" }, Images = { ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".psd", ".exr", ".bmp" };

		public static bool IsModelFile(string path) => Array.IndexOf(Models, Path.GetExtension(path ?? string.Empty).ToLowerInvariant()) >= 0;

		public static bool IsImageFile(string path) => Array.IndexOf(Images, Path.GetExtension(path ?? string.Empty).ToLowerInvariant()) >= 0;

		/// <summary>Where files dropped from outside are put: with what is private to this game when there is such a folder.</summary>
		public static string Inbox => (AssetDatabase.IsValidFolder("Assets/LOCAL/Dungeons") ? "Assets/LOCAL/Dungeons" : "Assets/Prefabs/Shared/Dungeons") + "/Swaps";

		/// <summary>
		/// Copies files into the project, those dropped together into one folder, and returns them imported. A file of that name that
		/// is there already is written over: a model brought in again is a newer one.
		/// </summary>
		public static List<Object> Bring(IReadOnlyList<string> files, string folder = null)
		{
			var wanted = new List<string>();
			foreach (string file in files)
			{
				if (File.Exists(file) && (IsModelFile(file) || IsImageFile(file)))
				{
					wanted.Add(file);
				}
			}
			var brought = new List<Object>();
			if (wanted.Count == 0)
			{
				return brought;
			}
			string first = wanted.Find(IsModelFile) ?? wanted[0];
			folder ??= $"{Inbox}/{WorldEditorAssets.Sanitize(Path.GetFileNameWithoutExtension(first))}";
			WorldEditorAssets.EnsureFolder(folder);
			// Pictures first, so that a model finds them.
			wanted.Sort((a, b) => IsModelFile(a).CompareTo(IsModelFile(b)));
			foreach (string file in wanted)
			{
				string to = $"{folder}/{Path.GetFileName(file)}";
				File.Copy(file, to, true);
				AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
				Object made = AssetDatabase.LoadMainAssetAtPath(to);
				if (made != null)
				{
					brought.Add(made);
				}
			}
			return brought;
		}
	}
}
#endif
