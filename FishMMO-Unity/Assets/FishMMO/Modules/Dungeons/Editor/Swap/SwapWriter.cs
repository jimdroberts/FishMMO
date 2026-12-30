#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What stands between a list of swaps and the prefabs: which are out of date, and what one shows.</summary>
	internal static class SwapWriter
	{
		private static string What(string id) => "swap " + id;

		/// <summary>Whether a piece's prefab shows what the list says it should.</summary>
		public static bool Same(KitFiles files, string id)
		{
			string print = DungeonSwaps.PrintOf(id);
			return print != null ? files.Same(What(id), print) : !files.Knows(What(id));
		}

		/// <summary>Remembers that a piece's prefab is about to be written as the list says.</summary>
		public static void Made(KitFiles files, string id)
		{
			string print = DungeonSwaps.PrintOf(id);
			if (print != null)
			{
				files.Made(What(id), print);
			}
			else
			{
				files.Forget(What(id));
			}
		}

		/// <summary>What a piece shows, with the materials of its own its parts are numbered by: the piece itself while nothing is in its place.</summary>
		public static (KitPiece piece, IReadOnlyList<Material> own) Shown(KitPiece piece, MeshSwap swap, KitFiles files)
		{
			if (swap == null)
			{
				return (piece, null);
			}
			(KitPiece made, IReadOnlyList<Material> own) = Shown(piece.Name, SwapShape.Of(piece), swap, files);
			if (made == null)
			{
				return (piece, null);
			}
			made.Form = piece.Form;
			made.Shape = piece.Shape;
			made.Flat = piece.Flat;
			// What stops a body stays: the server and every layout know the old piece.
			made.Boxes.AddRange(piece.Boxes);
			made.Shell.Positions.AddRange(piece.Shell.Positions);
			made.Shell.Triangles.AddRange(piece.Shell.Triangles);
			return (made, own);
		}

		/// <summary>The same for furniture, which is known by its parts and what they wear.</summary>
		public static (KitPiece piece, IReadOnlyList<Material> own) Shown(string name, List<DungeonMeshPart> parts, List<Material> worn, List<DungeonMeshPart> far, MeshSwap swap, KitFiles files)
		{
			var old = new KitPiece { Name = name, Role = DungeonRole.Furnishing };
			for (int i = 0; i < parts.Count; i++)
			{
				old.Parts.Add(parts[i]);
				(parts[i].Surface, parts[i].Variant) = (DungeonSurface.Prop, i);
			}
			if (far != null)
			{
				var light = new KitPiece { Name = name, Role = DungeonRole.Furnishing };
				light.Parts.AddRange(far);
				old.Far = light;
			}
			SwapShape.Place place = SwapShape.Of(old);
			place.Furniture = true;
			(KitPiece made, IReadOnlyList<Material> own) = Shown(name, place, swap, files);
			return (made, made != null && swap.Wear == SwapWear.Dungeon ? new[] { worn[place.Variant] } : own);
		}

		internal static (KitPiece, IReadOnlyList<Material>) Shown(string name, SwapShape.Place place, MeshSwap swap, KitFiles files)
		{
			try
			{
				var materials = new List<Material>();
				KitPiece made = SwapShape.Make(name, place, swap, materials, null);
				return (made, swap.Wear == SwapWear.Own ? DungeonKitBuilder.OwnMaterials(swap.Model, materials, files) : null);
			}
			catch (Exception problem) when (problem is InvalidOperationException || problem is ArgumentException)
			{
				// One bad model must not stop the kits: the old piece is shown, and the reason told.
				files.Problems.Add($"{name}: {problem.Message} The old piece is shown.");
				return (null, null);
			}
		}
	}
}
#endif
