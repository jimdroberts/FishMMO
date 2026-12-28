#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The small pieces every part of the Dungeons page is put together from.</summary>
	internal static class DungeonUi
	{
		public static VisualElement Box(VisualElement parent, string look)
		{
			var box = new VisualElement();
			if (look != null)
			{
				box.AddToClassList(look);
			}
			parent.Add(box);
			return box;
		}

		public static Label Text(VisualElement parent, string words, string look)
		{
			var label = new Label(words);
			if (look != null)
			{
				label.AddToClassList(look);
			}
			parent.Add(label);
			return label;
		}

		public static Button Press(VisualElement parent, string words, string tip, Action pressed)
		{
			var button = new Button(pressed) { text = words, tooltip = tip };
			parent.Add(button);
			return button;
		}

		public static void Hide(VisualElement element) => element.style.display = DisplayStyle.None;

		public static void Show(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

		public static VisualElement Section(VisualElement parent, string words)
		{
			VisualElement section = Box(parent, "dungeons-section");
			Text(section, words, "dungeons-section__title");
			return section;
		}

		public static ScrollView Scroll(VisualElement parent, string look)
		{
			var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
			scroll.AddToClassList(look);
			parent.Add(scroll);
			return scroll;
		}

		/// <summary>A list that only makes the rows in sight, however long it is.</summary>
		public static ListView Rows(VisualElement parent, float height, Func<VisualElement> make, Action<VisualElement, int> bind, SelectionType selection = SelectionType.Single)
		{
			var list = new ListView
			{
				fixedItemHeight = height,
				virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
				selectionType = selection,
				makeItem = make,
				bindItem = bind,
				itemsSource = Array.Empty<object>(),
				// What an empty list means is said beside it.
				makeNoneElement = () => new VisualElement(),
			};
			list.AddToClassList("dungeons-list");
			parent.Add(list);
			return list;
		}

		/// <summary>Gives a list its rows and marks one of them, telling nobody.</summary>
		public static void Fill(ListView list, IList rows, int selected)
		{
			list.itemsSource = rows;
			list.RefreshItems();
			list.SetSelectionWithoutNotify(selected >= 0 ? new[] { selected } : Array.Empty<int>());
		}

		public static VisualElement Chip(VisualElement parent, Color colour, string tip = null)
		{
			VisualElement chip = Box(parent, "dungeons-chip");
			chip.style.backgroundColor = colour;
			chip.tooltip = tip;
			return chip;
		}

		/// <summary>A bar of coloured parts, each as long as its number.</summary>
		public static VisualElement Bar(VisualElement parent, IReadOnlyList<Color> colours, IReadOnlyList<int> parts)
		{
			VisualElement bar = Box(parent, "dungeons-share");
			for (int i = 0; i < parts.Count; i++)
			{
				if (parts[i] > 0)
				{
					VisualElement part = Box(bar, null);
					part.style.flexGrow = parts[i];
					part.style.flexBasis = 0f;
					part.style.backgroundColor = colours[i];
				}
			}
			return bar;
		}

		/// <summary>Takes a prefab dropped on an element; anything else is turned away.</summary>
		public static void TakesPrefabs(VisualElement element, Action<GameObject> drop)
		{
			GameObject Dragged()
			{
				foreach (UnityEngine.Object dragged in UnityEditor.DragAndDrop.objectReferences)
				{
					if (dragged is GameObject prefab && UnityEditor.EditorUtility.IsPersistent(prefab))
					{
						return prefab;
					}
				}
				return null;
			}
			void Mark(bool on) => element.EnableInClassList("dungeons-drop--over", on);
			element.RegisterCallback<DragUpdatedEvent>(evt =>
			{
				bool takes = Dragged() != null;
				UnityEditor.DragAndDrop.visualMode = takes ? UnityEditor.DragAndDropVisualMode.Copy : UnityEditor.DragAndDropVisualMode.Rejected;
				Mark(takes);
				evt.StopPropagation();
			});
			element.RegisterCallback<DragLeaveEvent>(_ => Mark(false));
			element.RegisterCallback<DragPerformEvent>(evt =>
			{
				Mark(false);
				GameObject prefab = Dragged();
				if (prefab != null)
				{
					UnityEditor.DragAndDrop.AcceptDrag();
					drop(prefab);
				}
				evt.StopPropagation();
			});
		}
	}
}
#endif
