#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How a model is brought to the size of the piece whose place it takes.</summary>
	public enum SwapFit
	{
		/// <summary>Exactly as large, each way by itself: walls, floors and whatever else has to meet its neighbours.</summary>
		Fill = 0,
		/// <summary>As large as fits, its own shape kept: furniture, stones, growths.</summary>
		Keep = 1,
		/// <summary>As large as it was made.</summary>
		AsMade = 2,
	}

	/// <summary>What a model is drawn in.</summary>
	public enum SwapWear
	{
		/// <summary>Its own pictures.</summary>
		Own = 0,
		/// <summary>The stone, rock or wood of the dungeon it stands in, another in every land.</summary>
		Dungeon = 1,
	}

	/// <summary>A model in place of one of the made pieces.</summary>
	[Serializable]
	public sealed class MeshSwap
	{
		/// <summary>The piece: where its prefab lies among the made ones (<see cref="DungeonSwaps.IdOf(string)"/>).</summary>
		public string Piece;
		/// <summary>The one kit it is for, by its asset's name; empty for every dungeon.</summary>
		public string Kit;
		[Tooltip("A model, a prefab or a mesh.")]
		public UnityEngine.Object Model;
		public SwapFit Fit;
		public SwapWear Wear;
		[Tooltip("Quarter turns: tipped forward, turned round, rolled over.")]
		public Vector3Int Turns;
		[Tooltip("Over the size it is fitted to.")]
		public float Size = 1f;
		[Tooltip("Metres out of its wall, or up from its floor.")]
		public float Out;
		[Tooltip("The most triangles it is drawn with near by; 0 for all it has.")]
		public int Most;

		public MeshSwap Copy() => (MeshSwap)MemberwiseClone();
	}

	/// <summary>Pictures in place of one of the painted surfaces.</summary>
	[Serializable]
	public sealed class PictureSwap
	{
		/// <summary>The surface, by the painter's name for it (Stone, Timber, Crag), or one kit's by <see cref="DungeonSwaps.KitBody"/>.</summary>
		public string Body;
		public Texture2D Colour, Normal;
		[Tooltip("How open a place is: dark in cracks.")]
		public Texture2D Occlusion;
		[Tooltip("How smooth it is, or how rough.")]
		public Texture2D Smoothness;
		public bool Rough = true;
		[Tooltip("Occlusion, roughness and metal in the red, green and blue of one picture.")]
		public Texture2D Packed;
		[Tooltip("Metres one repeat covers; 0 for as many as the painted one.")]
		public float Metres;
		[Tooltip("Bumps written for DirectX: up and down exchanged.")]
		public bool Turned;
		[Tooltip("Seen in its own colours everywhere, and not in each land's.")]
		public bool KeepsColour;
	}

	/// <summary>
	/// The meshes and pictures people have put in place of the generated ones, for every dungeon at once. A made piece is written
	/// with the other mesh under its own name and number, so every kit, scene and random dungeon that has it shows the new one, and
	/// making the kits again keeps it. What stops a body, and how a dungeon is laid out, stay the old piece's.
	/// </summary>
	public sealed class DungeonSwaps : ScriptableObject
	{
		private const string FileName = "Dungeon Swaps.asset", Private = "Assets/LOCAL/Dungeons", Public = "Assets/FishMMO/Modules/Dungeons/Templates";

		public List<MeshSwap> Meshes = new List<MeshSwap>();
		public List<PictureSwap> Pictures = new List<PictureSwap>();

		/// <summary>Raise it with how a swapped piece or picture is made.</summary>
		private const int Version = 1;

		/// <summary>What is carved in great caverns out of numbers is listed under this and its name.</summary>
		public const string CarvedPrefix = "Carved/";

		private static DungeonSwaps current;
		private static bool looked;

		/// <summary>In place of the project's, for tests.</summary>
		internal static DungeonSwaps Instead;

		/// <summary>Where the list is kept: with what is private to this game when there is such a folder, else with the module.</summary>
		public static string Path => $"{(AssetDatabase.IsValidFolder(Private) ? Private : Public)}/{FileName}";

		/// <summary>The project's list, or null while nothing was ever swapped.</summary>
		public static DungeonSwaps Current
		{
			get
			{
				if (Instead != null)
				{
					return Instead;
				}
				if (current == null && !looked)
				{
					current = AssetDatabase.LoadAssetAtPath<DungeonSwaps>(Path);
					looked = current != null || !File.Exists(Path);
				}
				return current;
			}
		}

		/// <summary>The project's list, made when there is none.</summary>
		public static DungeonSwaps Ensure()
		{
			DungeonSwaps swaps = Current;
			if (swaps == null)
			{
				WorldEditorAssets.EnsureFolder(System.IO.Path.GetDirectoryName(Path).Replace('\\', '/'));
				current = swaps = CreateInstance<DungeonSwaps>();
				AssetDatabase.CreateAsset(swaps, Path);
			}
			return swaps;
		}

		public static void Forget()
		{
			current = null;
			looked = false;
		}

		// ── Meshes ────────────────────────────────────────────────────

		/// <summary>What a made prefab is listed under, or null for one that is not made.</summary>
		public static string IdOf(string prefabPath)
		{
			return prefabPath != null && prefabPath.EndsWith(".prefab", StringComparison.Ordinal)
				&& (prefabPath.StartsWith(KitFiles.Pieces + "/", StringComparison.Ordinal) || prefabPath.StartsWith(KitFiles.Furniture + "/", StringComparison.Ordinal))
				? prefabPath.Substring(KitFiles.Root.Length + 1, prefabPath.Length - KitFiles.Root.Length - 1 - ".prefab".Length) : null;
		}

		public static string IdOf(GameObject prefab) => prefab != null ? IdOf(AssetDatabase.GetAssetPath(prefab)) : null;

		public static string PathOf(string id) => $"{KitFiles.Root}/{id}.prefab";

		/// <summary>Where a piece made for one kit alone lies.</summary>
		public static string PathOf(MeshSwap swap) => string.IsNullOrEmpty(swap.Kit) ? PathOf(swap.Piece) : $"{KitFiles.Own}/{swap.Kit}/{swap.Piece.Substring(swap.Piece.IndexOf('/') + 1)}.prefab";

		/// <summary>Whether what is listed is something carved, and its name.</summary>
		public static bool IsCarved(string id, out string name)
		{
			bool carved = id != null && id.StartsWith(CarvedPrefix, StringComparison.Ordinal);
			name = carved ? id.Substring(CarvedPrefix.Length) : null;
			return carved;
		}

		/// <summary>What stands in place of a piece, everywhere or in one kit, or null.</summary>
		public static MeshSwap Of(string id, string kit = null)
		{
			DungeonSwaps swaps = Current;
			return id != null && swaps != null ? swaps.Meshes.Find(s => s.Piece == id && s.Model != null && (s.Kit ?? string.Empty) == (kit ?? string.Empty)) : null;
		}

		/// <summary>Everything a swapped piece depends on; null for one that is not.</summary>
		public static string PrintOf(string id) => PrintOf(Of(id));

		public static string PrintOf(MeshSwap swap)
		{
			if (swap == null || swap.Model == null)
			{
				return null;
			}
			string path = AssetDatabase.GetAssetPath(swap.Model);
			return $"swap {Version} {path} {swap.Model.name} {AssetDatabase.GetAssetDependencyHash(path)} {swap.Fit} {swap.Wear} {swap.Turns} {swap.Size:R} {swap.Out:R} {swap.Most}";
		}

		// ── Pictures ──────────────────────────────────────────────────

		/// <summary>What one kit's surface is listed under when only it is to be changed.</summary>
		public static string KitBody(string recipe, DungeonSurface surface) => $"Kit {recipe} {surface}";

		/// <summary>The pictures in place of a painted surface, or null.</summary>
		public static PictureSwap PictureOf(string body)
		{
			DungeonSwaps swaps = Current;
			return body != null && swaps != null ? swaps.Pictures.Find(s => s.Body == body && s.Colour != null) : null;
		}

		/// <summary>Everything a swapped surface depends on; null for one that is painted.</summary>
		public static string PicturePrint(string body)
		{
			PictureSwap swap = PictureOf(body);
			if (swap == null)
			{
				return null;
			}
			string print = $"pictures {Version} {swap.Rough} {swap.Turned} {swap.KeepsColour} {swap.Metres:R}";
			foreach (Texture2D each in new[] { swap.Colour, swap.Normal, swap.Occlusion, swap.Smoothness, swap.Packed })
			{
				string path = each != null ? AssetDatabase.GetAssetPath(each) : string.Empty;
				print += $" {path} {(path.Length > 0 ? AssetDatabase.GetAssetDependencyHash(path).ToString() : string.Empty)}";
			}
			return print;
		}

		/// <summary>Metres one picture of a surface covers: the swapped one's, or the painter's.</summary>
		public static float MetresOf(string body)
		{
			PictureSwap swap = PictureOf(body);
			return swap != null && swap.Metres > 0f ? swap.Metres : KitPaint.MetresOf(body);
		}

		/// <summary>All of it in a line, to know whether anything changed; empty when nothing is swapped.</summary>
		public static string Print()
		{
			DungeonSwaps swaps = Current;
			if (swaps == null)
			{
				return string.Empty;
			}
			var text = new System.Text.StringBuilder();
			foreach (MeshSwap swap in swaps.Meshes)
			{
				text.Append(swap.Kit).Append(' ').Append(swap.Piece).Append(PrintOf(swap)).Append('\n');
			}
			foreach (PictureSwap swap in swaps.Pictures)
			{
				text.Append(swap.Body).Append(PicturePrint(swap.Body)).Append(swap.Metres.ToString("R")).Append('\n');
			}
			return text.ToString();
		}
	}
}
#endif
