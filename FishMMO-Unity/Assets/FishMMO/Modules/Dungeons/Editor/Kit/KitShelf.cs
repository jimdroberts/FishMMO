#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Every shape the generated kits are made from, once: a kit only chooses among them. DungeonKitBuilder writes each as a
	/// prefab that all kits share, and dresses it in a kit's own materials.
	/// </summary>
	public static class KitShelf
	{
		/// <summary>The forms, in the order one falls back on the next.</summary>
		internal static readonly SpaceForm[] Forms = { SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open };

		private static readonly Dictionary<SpaceForm, List<KitPiece>> known = new Dictionary<SpaceForm, List<KitPiece>>();

		/// <summary>The lists a form's pieces come from, whole or light: both in the same order. What a form has nothing for comes from the built kit.</summary>
		private static IEnumerable<KitPiece>[] Cut(SpaceForm form, bool far)
		{
			switch (form)
			{
				case SpaceForm.Built:
					return new[] { BuiltWalls.All(far), BuiltFloors.All(far), BuiltPosts.All(far), BuiltParts.Everything(far), BuiltGiantStairs.All(far), BuiltWood.All(far), BuiltMetal.All(far), BuiltStyleParts.All(far), BuiltPaving.All(far) };
				case SpaceForm.Cave:
					return new[] { CaveWalls.All(far), CaveFloors.All(far), CavePosts.All(far), CaveStairs.All(far), CaveParts.All(far), CaveShapes.All(far) };
				case SpaceForm.Open:
					return new[] { OpenGround.All(far), OpenCliffs.Everything(far), OpenCliffs.Walls(far) };
				default:
					return Array.Empty<IEnumerable<KitPiece>>();
			}
		}

		/// <summary>The pieces of a form, all its shapes together.</summary>
		public static IReadOnlyList<KitPiece> Of(SpaceForm form)
		{
			if (!known.TryGetValue(form, out List<KitPiece> pieces))
			{
				known.Add(form, pieces = Gather(form));
			}
			return pieces;
		}

		/// <summary>Cuts a form's pieces twice, whole and light, and puts the light ones behind the whole.</summary>
		private static List<KitPiece> Gather(SpaceForm form)
		{
			List<KitPiece> near = All(Cut(form, false)), far = All(Cut(form, true));
			Bend(form, near, false);
			Bend(form, far, true);
			System.Threading.Tasks.Parallel.ForEach(far, KitThin.Thin);
			for (int i = 0; i < near.Count; i++)
			{
				if (near[i].Name != far[i].Name)
				{
					throw new InvalidOperationException($"{near[i].Name} has no light version of its own: {far[i].Name} came in its place.");
				}
				near[i].Form = far[i].Form = form;
				near[i].Far = far[i].Triangles < near[i].Triangles ? far[i] : null;
			}
			return near;
		}

		/// <summary>Adds what is made out of a form's finished pieces: slanting and round walls, and what stands in rooms of several heights.</summary>
		private static void Bend(SpaceForm form, List<KitPiece> cut, bool far)
		{
			var more = new List<IEnumerable<KitPiece>> { RoomParts.All(form, cut, far) };
			if (form != SpaceForm.Open)
			{
				// Open country has none: its edges stand two storeys high and wander as they are.
				more.Insert(0, RoomWalls.All(form, cut, far));
			}
			if (form == SpaceForm.Built)
			{
				more.Add(RoomWindow.All(cut, far));
			}
			cut.AddRange(All(more.ToArray()));
		}

		private static List<KitPiece> All(IEnumerable<KitPiece>[] sets)
		{
			var all = new List<KitPiece>();
			foreach (IEnumerable<KitPiece> set in sets)
			{
				foreach (KitPiece piece in set)
				{
					piece.Weld();
					all.Add(piece);
				}
			}
			return all;
		}

		/// <summary>The shape a recipe asks for in a role.</summary>
		private static KitShape Shape(KitRecipe recipe, DungeonRole role)
		{
			switch (role)
			{
				case DungeonRole.Floor:
				case DungeonRole.BrokenFloor:
					// A ground has its flags and cobbles painted on it: slabs cut across them would be a second pavement.
					return recipe.Form == SpaceForm.Built && recipe.Surfaces.Exists(s => s.Surface == DungeonSurface.Floor && s.Look.EndsWith(".terrainlayer", StringComparison.Ordinal)) ? KitShape.Painted : recipe.Floors;
				case DungeonRole.Ceiling:
				case DungeonRole.BrokenCeiling:
				case DungeonRole.Beam:
				case DungeonRole.BeamBracket:
					return recipe.Ceilings;
				case DungeonRole.Pillar:
				case DungeonRole.PillarLow:
				case DungeonRole.PillarMid:
				case DungeonRole.PillarHigh:
				case DungeonRole.PillarBroken:
					return recipe.Pillars;
				default:
					return recipe.Walls;
			}
		}

		/// <summary>
		/// A recipe's pieces with how often each is picked. A role the asked shape has nothing for is filled with the form's
		/// usual one, and one the form has nothing for from the built kit.
		/// </summary>
		public static KitPieces Choose(KitRecipe recipe)
		{
			KitPieces kit = Choose(recipe, recipe.Form);
			if (recipe.Form != SpaceForm.Built)
			{
				kit.Over(Choose(recipe, SpaceForm.Built));
			}
			kit.Uses = recipe.Uses.ToArray();
			kit.Fire = recipe.Fire;
			return kit;
		}

		/// <summary>Only what the recipe's own form has for it.</summary>
		internal static KitPieces Own(KitRecipe recipe) => Choose(recipe, recipe.Form);

		private static KitPieces Choose(KitRecipe recipe, SpaceForm form)
		{
			var kit = new KitPieces(recipe.Title, form);
			IReadOnlyList<KitPiece> all = Of(form);
			var shaped = new HashSet<DungeonRole>();
			foreach (KitPiece piece in all)
			{
				if (piece.Shape != KitShape.Usual && piece.Shape == Shape(recipe, piece.Role))
				{
					shaped.Add(piece.Role);
				}
			}
			foreach (KitPiece piece in all)
			{
				if (piece.Growth != null)
				{
					// Named twice is thicker.
					int times = recipe.Dressing.FindAll(d => d == piece.Growth).Count;
					if (times > 0)
					{
						kit.Add(piece, piece.Weight * times);
					}
					continue;
				}
				if (piece.Shape == (shaped.Contains(piece.Role) ? Shape(recipe, piece.Role) : KitShape.Usual))
				{
					kit.Add(piece, piece.WeightAt(Mathf.Clamp01(recipe.Wear)));
				}
			}
			return kit;
		}
	}
}
#endif
