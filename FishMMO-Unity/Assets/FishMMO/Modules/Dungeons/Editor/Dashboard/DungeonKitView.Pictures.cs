#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using static FishMMO.Shared.Dungeons.DungeonUi;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Putting other textures on a kit's surfaces, and the list of everything that was ever exchanged.</summary>
	public sealed partial class DungeonKitView
	{
		private enum Shows
		{
			Pieces,
			Carved,
			Textures,
			Mine,
		}

		private readonly Dictionary<Shows, Button> showTabs = new Dictionary<Shows, Button>();
		private readonly Dictionary<Material, Texture2D> swatches = new Dictionary<Material, Texture2D>();
		private ScrollView pictures, mine;
		private Shows shows;
		private DungeonSurface? surface;

		private static readonly DungeonSurface[] Surfaces =
		{
			DungeonSurface.Floor, DungeonSurface.Wall, DungeonSurface.Trim, DungeonSurface.Ceiling, DungeonSurface.Steps, DungeonSurface.Wood, DungeonSurface.Iron, DungeonSurface.Rubble, DungeonSurface.Rock,
		};

		private void ShowTabs(VisualElement parent)
		{
			foreach ((Shows each, string words, string tip) in new[]
			{
				(Shows.Pieces, "Meshes", "The pieces rooms are built from. Drop a model on one to put it in its place."),
				(Shows.Carved, "Statues and landmarks", "What is carved in the great caverns: statues, urns, tombs, the colossus in the middle. Drop a model on one to put it in its place in every dungeon."),
				(Shows.Textures, "Textures", "What floors, walls and the rest are made of. Drop a texture on one to use it instead."),
				(Shows.Mine, "What I changed", "Every mesh and texture you exchanged, with a button to take each back."),
			})
			{
				Shows one = each;
				Button tab = Press(parent, words, tip, () => ShowMiddle(one));
				tab.AddToClassList("dungeons-tab");
				showTabs.Add(one, tab);
			}
		}

		private void ShowMiddle(Shows now)
		{
			shows = now;
			RefreshMiddle();
			RefreshDetail();
		}

		private void RefreshMiddle()
		{
			foreach (KeyValuePair<Shows, Button> tab in showTabs)
			{
				tab.Value.EnableInClassList("dungeons-tab--on", tab.Key == shows);
			}
			bool made = Kit != null;
			Show(slotList, made && shows == Shows.Pieces);
			Show(slotSearch, shows == Shows.Pieces);
			Show(pictures, made && shows == Shows.Textures);
			Show(carved, made && shows == Shows.Carved);
			Show(mine, shows == Shows.Mine);
			Show(empty, !made && shows != Shows.Mine);
			if (shows == Shows.Textures && made)
			{
				FillPictures();
			}
			else if (shows == Shows.Carved)
			{
				FillCarved();
			}
			else if (shows == Shows.Mine)
			{
				FillMine();
			}
		}

		/// <summary>The recipe a kit's surfaces come from: its own, or that of the kit it started from.</summary>
		private KitRecipe Dressed()
		{
			for (ModularKit at = Kit; at != null; at = at.Base)
			{
				KitRecipe recipe = DungeonKitBook.Recipe(KitRecipe.AddressOf(at.name));
				if (recipe != null)
				{
					return recipe;
				}
			}
			return null;
		}

		// ── Textures ──────────────────────────────────────────────────

		private static string SurfaceName(DungeonSurface surface)
		{
			switch (surface)
			{
				case DungeonSurface.Trim: return "Edges and mouldings";
				case DungeonSurface.Rubble: return "Rubble and stones";
				case DungeonSurface.Rock: return "Rock outside";
				case DungeonSurface.Iron: return "Iron and grates";
				case DungeonSurface.Floor: return "Floors";
				case DungeonSurface.Wall: return "Walls";
				case DungeonSurface.Ceiling: return "Ceilings";
				default: return surface.ToString();
			}
		}

		private void FillPictures()
		{
			pictures.Clear();
			KitRecipe recipe = Dressed();
			if (recipe == null)
			{
				Text(pictures, "These are the plain shapes all kits share. Pick a kit on the left to see its textures.", "dungeons-help");
				return;
			}
			DungeonKit kit = Kit;
			foreach (DungeonSurface each in Surfaces)
			{
				DungeonSurface one = each;
				VisualElement row = Box(pictures, "dungeons-surface");
				row.EnableInClassList("dungeons-surface--on", surface == one);
				var picture = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
				Material material = MaterialOf(kit, one);
				picture.image = Swatch(material);
				picture.tintColor = material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
				row.Add(picture);
				VisualElement words = Box(row, "dungeons-slot__words");
				Text(words, SurfaceName(one), "dungeons-item__name");
				Text(words, MadeOf(recipe, one, out bool given), "dungeons-slot__about");
				row.EnableInClassList("dungeons-surface--mine", given);
				Text(row, "Drop a texture here", "dungeons-tile__new").pickingMode = PickingMode.Ignore;
				row.RegisterCallback<ClickEvent>(_ =>
				{
					surface = one;
					FillPictures();
					RefreshDetail();
				});
				Takes(row, DungeonSwapDesk.IsPicture, DungeonSwapDesk.IsImageFile, dropped => GivenPictures(one, dropped));
			}
		}

		private static string MadeOf(KitRecipe recipe, DungeonSurface surface, out bool given)
		{
			PictureSwap own = DungeonSwaps.PictureOf(DungeonSwaps.KitBody(recipe.Id, surface));
			string body = own == null ? DungeonSwapDesk.BodyOf(recipe, surface) : null;
			PictureSwap all = DungeonSwaps.PictureOf(body);
			given = own != null || all != null;
			return own != null ? $"Your {own.Colour.name}, in this kit only." : all != null ? $"Your {all.Colour.name}, wherever there is {DungeonKitBook.Spaced(body).ToLowerInvariant()}." : body != null ? DungeonKitBook.Spaced(body) + "." : "Has art of its own.";
		}

		private static Material MaterialOf(DungeonKit kit, DungeonSurface surface)
		{
			for (ModularKit at = kit; at != null; at = at.Base)
			{
				if (at is DungeonKit part && part.Surfaces.Exists(s => s.Surface == surface))
				{
					return part.Surfaces.Find(s => s.Surface == surface).Material;
				}
			}
			return null;
		}

		/// <summary>A small copy of what a material shows, cut from its set as it lies on the graphics card.</summary>
		private Texture2D Swatch(Material material)
		{
			if (material == null || !material.HasProperty(ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.Kind.Colour)))
			{
				return null;
			}
			if (swatches.TryGetValue(material, out Texture2D known) && known != null)
			{
				return known;
			}
			if (!(material.GetTexture(ProceduralArtLookArrays.ArrayProperty(ProceduralArtLookArrays.Kind.Colour)) is Texture2DArray set) || set.mipmapCount < 4)
			{
				return null;
			}
			int slice = Mathf.Clamp(Mathf.RoundToInt(material.GetVector(ProceduralArtLookArrays.SlicesProperty).x), 0, set.depth - 1);
			var copy = new Texture2D(set.width >> 2, set.height >> 2, set.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave };
			Graphics.CopyTexture(set, slice, 2, copy, 0, 0);
			return swatches[material] = copy;
		}

		private void ForgetSwatches()
		{
			foreach (Texture2D copy in swatches.Values)
			{
				if (copy != null)
				{
					Object.DestroyImmediate(copy);
				}
			}
			swatches.Clear();
		}

		private void GivenPictures(DungeonSurface where, List<Object> dropped)
		{
			KitRecipe recipe = Dressed();
			string own = DungeonSwaps.KitBody(recipe.Id, where), body = DungeonSwapDesk.BodyOf(recipe, where);
			bool here = DungeonSwaps.PictureOf(own) != null || OnlyHere || body == null;
			var swap = new PictureSwap { Body = here ? own : body };
			if (!SwapPictures.Gather(dropped, swap))
			{
				page.Say("dungeons-notice--bad", "There is no colour texture among those.", null);
				return;
			}
			surface = where;
			Pictured(recipe, swap, $"{SurfaceName(where)}: {swap.Colour.name} is on{(here ? " in this kit" : string.Empty)}.");
		}

		/// <summary>Lists pictures and makes the kit shown with them; the others follow when they are brought up to date.</summary>
		private void Pictured(KitRecipe recipe, PictureSwap swap, string said)
		{
			DungeonSwapDesk.Put(swap);
			Redress(recipe, said);
		}

		private void Redress(KitRecipe recipe, string said)
		{
			later?.Pause();
			Work("Dressing the kit", notes => page.Services.Tools.MakeKits?.Invoke(new[] { recipe }, (words, done) => !EditorUtility.DisplayCancelableProgressBar("Dungeons", words, done), notes), said);
			ForgetSwatches();
			RefreshMiddle();
			RefreshDetail();
		}

		private void PictureControls()
		{
			KitRecipe recipe = Dressed();
			if (surface == null || recipe == null)
			{
				Text(detail, "Drop a texture on a surface to use it there: one from the project, or files straight from a folder.\n\nIts normal map, roughness and occlusion are found by their names when they lie beside it. A material or a whole folder works too.", "dungeons-help");
				return;
			}
			DungeonSurface where = surface.Value;
			string own = DungeonSwaps.KitBody(recipe.Id, where), body = DungeonSwapDesk.BodyOf(recipe, where);
			PictureSwap swap = DungeonSwaps.PictureOf(own) ?? DungeonSwaps.PictureOf(body);
			bool here = swap != null ? swap.Body == own : OnlyHere || body == null;
			VisualElement section = Section(detail, SurfaceName(where));
			Text(section, MadeOf(recipe, where, out _), "dungeons-small");
			if (recipe.Address != address)
			{
				Text(section, $"This kit is dressed as {recipe.Title} is: what you change here changes there too.", "dungeons-small");
			}
			VisualElement drop = Box(section, "dungeons-dropzone");
			Text(drop, swap == null ? "Drop your texture here" : "Drop another texture here", "dungeons-dropzone__title").pickingMode = PickingMode.Ignore;
			Text(drop, "A colour texture, all its maps together, a material or a folder.", "dungeons-small").pickingMode = PickingMode.Ignore;
			Takes(drop, DungeonSwapDesk.IsPicture, DungeonSwapDesk.IsImageFile, dropped => GivenPictures(where, dropped));
			var scope = new DropdownField("Where", new List<string> { body != null ? $"Wherever there is {DungeonKitBook.Spaced(body).ToLowerInvariant()}" : "Only this kit has it", "Only in this kit" }, here ? 1 : 0);
			scope.SetEnabled(body != null);
			scope.RegisterValueChangedCallback(_ =>
			{
				OnlyHere = scope.index == 1;
				if (swap != null)
				{
					DungeonSwapDesk.Undo(swap);
					swap.Body = scope.index == 1 ? own : body;
					Pictured(recipe, swap, scope.index == 1 ? "Only this kit shows it now." : "Every kit shows it once it is brought up to date.");
				}
			});
			section.Add(scope);
			void Changed(Action change)
			{
				change();
				later?.Pause();
				later = schedule.Execute(() => Pictured(recipe, swap, "Changed."));
				later.ExecuteLater(700);
			}
			if (swap == null)
			{
				return;
			}
			void Map(string words, string tip, Func<Texture2D> read, Action<Texture2D> write)
			{
				var field = new ObjectField(words) { objectType = typeof(Texture2D), allowSceneObjects = false, value = read(), tooltip = tip };
				field.RegisterValueChangedCallback(evt => Changed(() => write(evt.newValue as Texture2D)));
				section.Add(field);
			}
			Map("Colour", "What it looks like.", () => swap.Colour, t => swap.Colour = t != null ? t : swap.Colour);
			Map("Normal map", "Its bumps.", () => swap.Normal, t => swap.Normal = t);
			Map("Roughness", "How rough it is, or how smooth.", () => swap.Smoothness, t => swap.Smoothness = t);
			Map("Occlusion", "Dark in cracks.", () => swap.Occlusion, t => swap.Occlusion = t);
			Map("Packed (ORM)", "Occlusion, roughness and metal in one texture.", () => swap.Packed, t => swap.Packed = t);
			var smooth = new Toggle("Bright is smooth") { value = !swap.Rough, tooltip = "On for a smoothness or gloss map, off for a roughness map." };
			smooth.RegisterValueChangedCallback(evt => Changed(() => swap.Rough = !evt.newValue));
			section.Add(smooth);
			var turned = new Toggle("Bumps upside down") { value = swap.Turned, tooltip = "For a normal map made for DirectX: turn it on when dents look like bumps." };
			turned.RegisterValueChangedCallback(evt => Changed(() => swap.Turned = evt.newValue));
			section.Add(turned);
			var metres = new Slider("Metres it covers", 0.5f, 10f) { value = swap.Metres > 0f ? swap.Metres : body != null ? KitPaint.MetresOf(body) : 2.5f, showInputField = true, tooltip = "One repeat of it. Smaller shows it finer." };
			metres.RegisterValueChangedCallback(evt => Changed(() => swap.Metres = Mathf.Round(evt.newValue * 10f) / 10f));
			section.Add(metres);
			if (!here)
			{
				var keeps = new Toggle("In each land's colour") { value = !swap.KeepsColour, tooltip = "On, a glacier's stone is blue and a desert's yellow, as with the painted ones. Off, it has its own colour everywhere." };
				keeps.RegisterValueChangedCallback(evt => Changed(() => swap.KeepsColour = !evt.newValue));
				section.Add(keeps);
				Press(section, "Show it in every kit", "Brings all kits up to date with your textures. Only those that show them are made again; with many it takes a while.", AllKits);
			}
			Press(section, "Put the old one back", "Shows the painted surface again. Your texture stays in the project.", () =>
			{
				DungeonSwapDesk.Undo(swap);
				Redress(recipe, "The old texture is back in this kit." + (here ? string.Empty : " Press \"Show it in every kit\" on a texture, or \"Make the kits\" in \"Set up\", for the others."));
			});
		}

		private void AllKits()
		{
			Work("Bringing the kits up to date", notes => page.Services.Tools.MakeKits?.Invoke(DungeonKitBuilder.Present(), (words, done) => !EditorUtility.DisplayCancelableProgressBar("Dungeons", words, done), notes), "Every kit is up to date.");
			ForgetSwatches();
			RefreshMiddle();
			RefreshDetail();
		}

		// ── What was changed ──────────────────────────────────────────

		private void FillMine()
		{
			mine.Clear();
			DungeonSwaps swaps = DungeonSwaps.Current;
			if (swaps == null || swaps.Meshes.Count + swaps.Pictures.Count == 0)
			{
				Text(mine, "Nothing is exchanged yet.\n\nDrop a model on a piece under \"Meshes\", or a texture on a surface under \"Textures\".", "dungeons-help");
				return;
			}
			foreach (MeshSwap swap in new List<MeshSwap>(swaps.Meshes))
			{
				MeshSwap one = swap;
				VisualElement row = Box(mine, "dungeons-surface");
				VisualElement words = Box(row, "dungeons-slot__words");
				Text(words, swap.Model != null ? swap.Model.name : "A model that is gone", "dungeons-item__name");
				Text(words, $"In the place of {swap.Piece.Substring(swap.Piece.LastIndexOf('/') + 1)}, {(string.IsNullOrEmpty(swap.Kit) ? "in every dungeon" : "only in " + DungeonKitBook.Name(KitRecipe.AddressOf(swap.Kit)))}.", "dungeons-slot__about");
				Box(row, "dungeons-tabs__space");
				Press(row, "Put the old one back", null, () => TakeBack(one));
			}
			foreach (PictureSwap swap in new List<PictureSwap>(swaps.Pictures))
			{
				PictureSwap one = swap;
				VisualElement row = Box(mine, "dungeons-surface");
				VisualElement words = Box(row, "dungeons-slot__words");
				Text(words, swap.Colour != null ? swap.Colour.name : "A texture that is gone", "dungeons-item__name");
				Text(words, swap.Body.StartsWith("Kit ", StringComparison.Ordinal) ? $"Only in {swap.Body.Substring(4)}." : $"Wherever there is {DungeonKitBook.Spaced(swap.Body).ToLowerInvariant()}.", "dungeons-slot__about");
				Box(row, "dungeons-tabs__space");
				Press(row, "Put the old one back", null, () =>
				{
					DungeonSwapDesk.Undo(one);
					AllKits();
				});
			}
			Press(mine, "Bring every kit up to date", "Makes again whatever shows something you changed.", AllKits);
		}

		private void TakeBack(MeshSwap swap)
		{
			Work("Putting the old one back", notes =>
			{
				DungeonKit kit = string.IsNullOrEmpty(swap.Kit) ? null : page.Services.Kit(KitRecipe.AddressOf(swap.Kit));
				if (kit == null)
				{
					DungeonSwapDesk.Undo(swap, notes);
					return;
				}
				string path = DungeonSwaps.PathOf(swap);
				foreach (DungeonKitSlot slot in new List<DungeonKitSlot>(kit.Slots))
				{
					int at = slot.Pieces.FindIndex(p => p.Prefab != null && AssetDatabase.GetAssetPath(p.Prefab) == path);
					if (at >= 0)
					{
						DungeonSwapDesk.UndoInKit(kit, slot.Role, at, swap);
						return;
					}
				}
				int stands = kit.Furnishings.FindIndex(f => f.Prefab != null && AssetDatabase.GetAssetPath(f.Prefab) == path);
				if (stands >= 0)
				{
					DungeonSwapDesk.UndoInKit(kit, DungeonRole.Furnishing, stands, swap);
				}
				else
				{
					DungeonSwapDesk.Undo(swap, notes);
				}
			}, "The old piece is back.");
			RefreshMiddle();
		}
	}
}
#endif
