#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Putting models in place of what is carved in great caverns out of numbers: statues, urns, tombs, landmarks.</summary>
	public sealed partial class DungeonKitView
	{
		private ScrollView carved;
		private string statue;
		private bool great;

		private void FillCarved()
		{
			carved.Clear();
			bool? last = null;
			foreach ((string each, bool large) in AreaWorks.Carvings())
			{
				(string name, bool isGreat) = (each, large);
				if (last != isGreat)
				{
					Text(carved, isGreat ? "Landmarks: one stands in the middle of a cavern" : "Smaller things: many stand along the walks", "dungeons-step");
					last = isGreat;
				}
				MeshSwap swap = DungeonSwaps.Of(DungeonSwaps.CarvedPrefix + name);
				VisualElement row = Box(carved, "dungeons-surface");
				row.EnableInClassList("dungeons-surface--on", statue == name);
				row.EnableInClassList("dungeons-surface--mine", swap != null);
				var picture = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
				row.Add(picture);
				var prefab = swap != null ? AssetDatabase.LoadAssetAtPath<GameObject>(DungeonSwaps.PathOf(swap.Piece)) : null;
				if (prefab != null)
				{
					shots.Show(picture, Kit, prefab);
				}
				VisualElement words = Box(row, "dungeons-slot__words");
				Text(words, DungeonKitBook.Spaced(name), "dungeons-item__name");
				Text(words, swap != null ? $"Your {swap.Model.name}, in every dungeon." : "As it is carved.", "dungeons-slot__about");
				Text(row, "Drop a model here", "dungeons-tile__new").pickingMode = PickingMode.Ignore;
				row.RegisterCallback<ClickEvent>(_ => Look(name, isGreat));
				Takes(row, DungeonSwapDesk.IsModel, DungeonSwapDesk.IsModelFile, dropped => Given(name, isGreat, dropped));
			}
		}

		private void Look(string name, bool isGreat)
		{
			(statue, great) = (name, isGreat);
			FillCarved();
			RefreshDetail();
		}

		private void Given(string name, bool isGreat, List<Object> dropped)
		{
			if (dropped.Count == 0)
			{
				return;
			}
			(statue, great) = (name, isGreat);
			MeshSwap old = DungeonSwaps.Of(DungeonSwaps.CarvedPrefix + name), swap = old != null ? old.Copy() : DungeonSwapDesk.SuggestCarved(name, isGreat, dropped[0]);
			swap.Model = dropped[0];
			swap.Turns = default;
			Carve(swap, $"{swap.Model.name} stands in the place of {DungeonKitBook.Spaced(name)} in every dungeon.");
		}

		private void Carve(MeshSwap swap, string said)
		{
			Work("Fitting it in", notes => DungeonSwapDesk.Put(swap, notes), said);
			FillCarved();
			RefreshDetail();
		}

		private void CarvedControls()
		{
			if (statue == null)
			{
				Text(detail, "These stand in the great caverns. They are carved while a dungeon is laid out, each a little different.\n\nDrop a model on one to show it instead: it is made as large as the carved one was, wherever that stood, and faces the same way. Where players are stopped stays as it is.\n\nFlames, light and magic round them stay too.", "dungeons-help");
				return;
			}
			(string name, bool isGreat) = (statue, great);
			MeshSwap swap = DungeonSwaps.Of(DungeonSwaps.CarvedPrefix + name);
			VisualElement section = Section(detail, DungeonKitBook.Spaced(name));
			VisualElement drop = Box(section, "dungeons-dropzone");
			Text(drop, swap == null ? "Drop your model here" : "Drop another model here", "dungeons-dropzone__title").pickingMode = PickingMode.Ignore;
			Text(drop, "From the project or straight from a folder: FBX, OBJ, prefab or mesh. Its front is where it looks along +Z.", "dungeons-small").pickingMode = PickingMode.Ignore;
			Takes(drop, DungeonSwapDesk.IsModel, DungeonSwapDesk.IsModelFile, dropped => Given(name, isGreat, dropped));
			var field = new ObjectField("Or pick it") { objectType = typeof(Object), allowSceneObjects = false, value = swap?.Model };
			field.RegisterValueChangedCallback(evt =>
			{
				if (DungeonSwapDesk.IsModel(evt.newValue))
				{
					Given(name, isGreat, new List<Object> { evt.newValue });
				}
				else if (evt.newValue != null)
				{
					field.SetValueWithoutNotify(evt.previousValue);
					page.Say("dungeons-notice--bad", $"{evt.newValue.name} has no mesh to show. Pick a model, a prefab or a mesh.", null);
				}
			});
			section.Add(field);
			if (swap == null)
			{
				return;
			}
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DungeonSwaps.PathOf(swap.Piece));
			if (prefab != null)
			{
				var picture = new Image { scaleMode = ScaleMode.ScaleToFit };
				picture.AddToClassList("dungeons-big");
				section.Add(picture);
				shots.Show(picture, Kit, prefab);
				Text(section, Counts(prefab), "dungeons-small");
			}
			Knobs(section, swap, DungeonKitBook.Spaced(name), () => DungeonSwapDesk.SuggestCarved(name, isGreat, swap.Model), Carve);
			Press(section, "Put the old one back", "Shows the carved one again. Your model stays in the project.", () =>
			{
				later?.Pause();
				Work("Putting the old one back", notes => DungeonSwapDesk.Undo(swap, notes), "The carved one is back.");
				FillCarved();
				RefreshDetail();
			});
		}
	}
}
#endif
